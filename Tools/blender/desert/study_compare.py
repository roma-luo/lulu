"""Compare the backlit study renders with the painting (system Python + PIL, not Blender).

    python Tools/blender/desert/study_compare.py --target <painting.png> --cycles <a.png> [--eevee <b.png>]
           --sheet <compare.jpg> --values <compare_values.txt>

Samples: the painting's colour at each named point vs the render at the same point, and vs the render pixel
in a +-RADIUS window that is closest to the painting's colour ("nearest", for when the flower is not in the
same place). Then the 8x5 grey-level grid of both.
"""
import argparse

import numpy as np
from PIL import Image, ImageDraw

W, H = 658, 370
RADIUS = 30
# name, x, y in the 658x370 painting (found by colour search; see the study report)
POINTS = [
    ("coral (one petal lit through)", 168, 31),
    ("coral far", 331, 191),
    ("tip (thinnest, near white)", 470, 20),
    ("stack (two petals / shadowed)", 563, 144),
    ("crimson (near, in shadow)", 46, 78),
    ("bud", 102, 120),
    ("bud dark", 75, 287),
    ("calyx", 276, 149),
    ("stem", 258, 232),
    ("stem bright", 350, 269),
    ("haze (the glow)", 299, 256),
    ("sky", 329, 20),
    ("leaf dark", 54, 267),
    ("leaf mid", 237, 305),
]


def load(p):
    return np.asarray(Image.open(p).convert("RGB").resize((W, H), Image.LANCZOS)).astype(float) / 255.0


def box(im, x, y, k=2):
    return im[max(0, y - k):y + k + 1, max(0, x - k):x + k + 1].reshape(-1, 3).mean(axis=0)


def nearest(im, x, y, c):
    x0, x1 = max(0, x - RADIUS), min(W, x + RADIUS + 1)
    y0, y1 = max(0, y - RADIUS), min(H, y + RADIUS + 1)
    win = im[y0:y1, x0:x1]
    d = np.abs(win - c).max(axis=2)
    iy, ix = np.unravel_index(np.argmin(d), d.shape)
    return win[iy, ix], (x0 + ix, y0 + iy)


def grid(im):
    g = im @ np.array([0.299, 0.587, 0.114])
    return [[int(round(g[r * H // 5:(r + 1) * H // 5, c * W // 8:(c + 1) * W // 8].mean() * 255)) for c in range(8)]
            for r in range(5)]


def fmt(c):
    return "(" + ",".join(f"{v:.2f}" for v in c) + ")"


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--target", required=True)
    ap.add_argument("--cycles", required=True)
    ap.add_argument("--eevee", default="")
    ap.add_argument("--sheet", required=True)
    ap.add_argument("--values", required=True)
    a = ap.parse_args()
    tgt = load(a.target)
    rens = [("cycles", load(a.cycles))]
    if a.eevee:
        rens.append(("eevee", load(a.eevee)))
    lines = []
    for nm, ren in rens:
        lines.append(f"== {nm}: painting vs render (screen colour 0..1); 'ok' = every channel within 0.08")
        lines.append(f"{'point':34s} {'painting':18s} {'same spot':18s} {'nearest in +-30px':28s}")
        for label, x, y in POINTS:
            t = box(tgt, x, y)
            s = box(ren, x, y)
            n, (nx, ny) = nearest(ren, x, y, t)
            ok_s = "ok" if np.abs(s - t).max() <= 0.08 else "  "
            ok_n = "ok" if np.abs(n - t).max() <= 0.08 else "  "
            lines.append(f"{label:34s} {fmt(t):18s} {fmt(s):16s}{ok_s} {fmt(n):16s}{ok_n} @({nx},{ny})")
        mx = ren.max(axis=2)
        tm = tgt.max(axis=2)
        lines.append(f"brightest 0.5% (max channel): render {np.percentile(mx, 99.5):.2f}, "
                     f"painting {np.percentile(tm, 99.5):.2f}; pixels >= 0.98: render "
                     f"{(mx >= 0.98).mean() * 100:.1f}%, painting {(tm >= 0.98).mean() * 100:.1f}%")
        pk_r = ren[..., 0][(ren[..., 0] - ren[..., 1]) > 0.2]
        pk_t = tgt[..., 0][(tgt[..., 0] - tgt[..., 1]) > 0.2]
        lines.append(f"brightest petal (pink pixels, red channel 99.5%): render {np.percentile(pk_r, 99.5):.2f}, "
                     f"painting {np.percentile(pk_t, 99.5):.2f}; pink pixels with red >= 0.95: render "
                     f"{(pk_r >= 0.95).mean() * 100:.1f}%, painting {(pk_t >= 0.95).mean() * 100:.1f}%")
        lines.append("")
    lines.append("== 8x5 grey levels (0..255)")
    gt = grid(tgt)
    for nm, ren in rens:
        gr = grid(ren)
        lines.append(f"{'painting':40s}   {nm}")
        for r in range(5):
            lines.append(" ".join(f"{v:3d}" for v in gt[r]) + "      " + " ".join(f"{v:3d}" for v in gr[r]))
        diff = np.abs(np.array(gt) - np.array(gr))
        lines.append(f"mean |diff| {diff.mean():.1f}, worst {diff.max()}")
        lines.append("")
    txt = "\n".join(lines)
    print(txt)
    with open(a.values, "w", encoding="utf-8") as f:
        f.write(txt + "\n")
    # side by side: painting | cycles | eevee
    tiles = [Image.open(a.target).convert("RGB").resize((W, H), Image.LANCZOS)]
    for _, path in [("c", a.cycles)] + ([("e", a.eevee)] if a.eevee else []):
        tiles.append(Image.open(path).convert("RGB").resize((W, H), Image.LANCZOS))
    sheet = Image.new("RGB", (W * len(tiles) + 8 * (len(tiles) - 1), H + 18), (20, 20, 20))
    dr = ImageDraw.Draw(sheet)
    names = ["painting", "cycles", "eevee"]
    for i, t in enumerate(tiles):
        sheet.paste(t, (i * (W + 8), 18))
        dr.text((i * (W + 8) + 4, 3), names[i], fill=(230, 230, 230))
    sheet.save(a.sheet, quality=92)


main()
