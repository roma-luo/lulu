"""Turn a matte painting into the textures scene_alpine.py FAR_MODE='matte' projects (far_matte.py).

    python Tools/blender/desert/matte_prep.py --view s --painting <matte_s.jpg> --src <canvas folder> --tex <out> [--plate]

In:  the painting (any size; resized to the canvas), canvas_<v>_mask.png (alpha = where the canvas had geometry).
Out: <tex>/matte_<v>.png   RGBA: the painting; alpha 0 where it shows sky (those surfaces turn transparent and the
                           sky plate shows), 1 elsewhere (mountains, clouds, cloud sea)
     <tex>/sky_<v>.png     (--plate) the sky plate: the painting, with the sky put back over whatever it painted on
                           the canvas's geometry (seen only where parallax opens a gap); clouds and anything painted
                           above the geometry stay
     <src>/prep_<v>.jpg    a check image: red = canvas geometry outline, blue tint = what counts as sky
How the sky is found: a smooth colour model of the sky (a low polynomial in x, y, fitted to the canvas's sky pixels
with the clouds trimmed away), and the pixels close to it, connected to the open sky (into the geometry only up to
--reach px: where the painter lowered an outline).
Uses PIL and numpy only (system Python).
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageFilter

ap = argparse.ArgumentParser()
ap.add_argument("--view", required=True)
ap.add_argument("--painting", required=True)
ap.add_argument("--src", required=True)
ap.add_argument("--tex", required=True)
ap.add_argument("--plate", action="store_true")
ap.add_argument("--thr", type=float, default=0.075, help="colour distance (0..1 RGB) still counted as sky")
ap.add_argument("--reach", type=int, default=120, help="px the sky may eat into the canvas's geometry")
ap.add_argument("--sky-blur", dest="sky_blur", type=float, default=30.0, help="px: how far the plate looks for real sky")
ap.add_argument("--grow", type=int, default=14, help="px past the canvas outline also given back to the sky on the plate")
ap.add_argument("--near", type=float, default=6000.0, help="m: the plate keeps what is painted over geometry farther than this")
ap.add_argument("--keep", type=float, default=0.55, help="share of sky samples kept per trim round")
a = ap.parse_args()

mask_im = Image.open(os.path.join(a.src, f"canvas_{a.view}_mask.png"))
W, H = mask_im.size
geo = np.asarray(mask_im.getchannel("A"), np.float32) / 255.0 > 0.5
pim = Image.open(a.painting).convert("RGB")
print(f"painting {pim.size} -> canvas {W}x{H} (aspect {pim.size[0] / pim.size[1]:.4f} vs {W / H:.4f})")
pim = pim.resize((W, H), Image.LANCZOS)
P = np.asarray(pim, np.float32) / 255.0
Pb = np.asarray(pim.filter(ImageFilter.GaussianBlur(2)), np.float32) / 255.0

yy, xx = np.mgrid[0:H, 0:W]
X = (xx / (W - 1)) * 2 - 1
Y = yy / (H - 1)


def feats(x, y):
    return np.stack([np.ones_like(x), x, y, x * x, x * y, y * y, y ** 3, x * x * y], -1)


sky0 = ~geo
rows_sky = np.where(sky0.any(axis=1))[0]
y_low = rows_sky.max() / (H - 1) if len(rows_sky) else 1.0
sel = sky0[::4, ::4]
Fs = feats(X[::4, ::4][sel], Y[::4, ::4][sel])
Cs = Pb[::4, ::4][sel]
keep = np.ones(len(Fs), bool)
for it in range(5):
    coef, *_ = np.linalg.lstsq(Fs[keep], Cs[keep], rcond=None)
    res = np.linalg.norm(Fs @ coef - Cs, axis=1)
    keep = res <= np.quantile(res, a.keep)
print(f"sky model: residual of the kept samples {res[keep].mean():.3f}, of all {res.mean():.3f}")
model = feats(X, np.minimum(Y, y_low)) @ coef
dist = np.linalg.norm(Pb - model, axis=-1)
cand = dist < a.thr


def dilate(m):
    o = m.copy()
    o[1:] |= m[:-1]
    o[:-1] |= m[1:]
    o[:, 1:] |= m[:, :-1]
    o[:, :-1] |= m[:, 1:]
    return o


# connected to the open sky: free inside the canvas's sky, at most `reach` px into its geometry (half resolution)
c2 = cand[::2, ::2]
g2 = geo[::2, ::2]
K = c2 & ~g2
K[0] |= c2[0]
for i in range(4000):
    nk = dilate(K) & c2
    if i >= a.reach // 2:
        nk &= ~g2 | K
    if (nk == K).all():
        break
    K = nk
K = np.asarray(Image.fromarray((K * 255).astype(np.uint8)).resize((W, H), Image.BILINEAR), np.float32) / 255.0
K = np.minimum(K, cand.astype(np.float32) * 0.5 + 0.5 * (dist < a.thr * 1.3))
K = np.asarray(Image.fromarray((K * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(1.2)), np.float32) / 255.0

# where the painting and the canvas disagree (a check of the registration)
ks = K > 0.5
print(f"canvas geometry {geo.mean():.3f} of the frame; painted as sky over it {(geo & ks).sum() / max(geo.sum(), 1):.3f}; "
      f"painted solid where the canvas had sky {(~geo & ~ks).sum() / max((~geo).sum(), 1):.3f} (clouds count here)")
# the skyline: first non-sky row per column (canvas vs painting), the median difference
top_c = np.argmax(geo, axis=0)
solid = ~ks
cols = np.where(geo.any(axis=0))[0]
diffs = []
for c in cols[::8]:
    r0 = top_c[c]
    lo = max(0, r0 - 200)
    seg = solid[lo:r0 + 200, c]
    # the solid run that reaches down to the canvas's geometry
    run = np.where(seg)[0]
    if len(run):
        j = len(seg) - 1
        while j > 0 and seg[j - 1]:
            j -= 1
        diffs.append(lo + j - r0)
if diffs:
    print(f"skyline: painting minus canvas, median {np.median(diffs):+.0f} px, quartiles {np.percentile(diffs, 25):+.0f} / {np.percentile(diffs, 75):+.0f}")

os.makedirs(a.tex, exist_ok=True)
alpha = np.clip(1.0 - K, 0.0, 1.0)
rgba = np.concatenate([P, alpha[..., None]], -1)
Image.fromarray((rgba * 255 + 0.5).astype(np.uint8), "RGBA").save(os.path.join(a.tex, f"matte_{a.view}.png"))
print("->", os.path.join(a.tex, f"matte_{a.view}.png"))
if a.plate:
    # put the sky back only over geometry nearer than --near m (farther things live on the plate: see plate_d)
    D = np.load(os.path.join(a.src, f"canvas_{a.view}_depth.npy"))
    Dn = np.asarray(Image.fromarray(D.astype(np.float32)).resize((W, H), Image.NEAREST))
    fill = geo & (K < 0.5) & (Dn < a.near)
    # also a band just outside the canvas's outline: there the painter's wall edge lies a few px beyond the
    # geometry; left on the plate it shows as a thin line in the sky once the camera moves (round two, follow)
    g2 = geo.copy()
    for _ in range(a.grow):
        g2 = dilate(g2)
    # (round three: the painter's dark edge stroke along the outline was partly classed as sky and stayed: now the
    # whole band, sky-like or not, gets the sky back)
    fill = (fill | g2).astype(np.float32)
    fill = np.asarray(Image.fromarray((fill * 255).astype(np.uint8)).filter(ImageFilter.GaussianBlur(3)), np.float32)[..., None] / 255.0
    # the colour put back: the painting's own sky nearby (a mask-normalised blur of the real sky pixels), not the
    # fitted model: a model colour a shade off the painted sky showed as a faint line once the camera moved
    skym = ((~g2) & (K > 0.5)).astype(np.float32)      # real sky only beyond the band
    rad = int(a.sky_blur)

    def box(A, r):
        """three separable box passes (about a Gaussian), numpy only (PIL does not blur float images)"""
        for _ in range(3):
            for ax in (0, 1):
                c = np.cumsum(np.pad(A, [(r + 1, r) if i == ax else (0, 0) for i in range(A.ndim)], mode="edge"), axis=ax)
                A = (np.take(c, np.arange(2 * r + 1, c.shape[ax]), axis=ax)
                     - np.take(c, np.arange(0, c.shape[ax] - 2 * r - 1), axis=ax)) / (2 * r + 1)
        return A

    num = box(P * skym[..., None], rad // 2)
    den = box(skym, rad // 2)[..., None]
    wsky = np.clip(den / 0.05, 0.0, 1.0)
    local = num / np.maximum(den, 1e-4)
    sky_fill = local * wsky + np.clip(model, 0, 1) * (1.0 - wsky)
    plate = P * (1 - fill) + sky_fill * fill
    Image.fromarray((np.concatenate([plate, np.ones((H, W, 1), np.float32)], -1) * 255 + 0.5).astype(np.uint8), "RGBA").save(
        os.path.join(a.tex, f"sky_{a.view}.png"))
    print("->", os.path.join(a.tex, f"sky_{a.view}.png"))
# the check image (half size)
chk = P.copy()
chk = chk * (1 - 0.55 * K[..., None]) + np.array([0.1, 0.3, 1.0]) * 0.55 * K[..., None]
edge = geo ^ dilate(geo)
chk[edge | dilate(edge)] = (1.0, 0.0, 0.0)
Image.fromarray((np.clip(chk, 0, 1) * 255).astype(np.uint8)).resize((W // 2, H // 2), Image.LANCZOS).save(
    os.path.join(a.src, f"prep_{a.view}.jpg"), quality=88)
print("->", os.path.join(a.src, f"prep_{a.view}.jpg"))
