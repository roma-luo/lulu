"""The cover image, composited: a plate (clouds and mountains, a game still), the title, and Lulu cut out of
another game still (shot with "matte": true, see Docs/FILM_TOOLS.md), in front.

    C:/Users/romal/anaconda3/python.exe Tools/film/cover_compose.py <layout.json>

layout.json (paths absolute, or relative to the json's folder; fractions are of the canvas):
  out, size [w,h]
  plate {file, crop [x0,y0,x1,y1] (of the still), blur (px at 2160 high), lift (0..1 towards white), flip}
  lulu  {solo, empty, t0, t1 (matte thresholds on the 0..255 difference), scale (1 = as shot, fitted to the canvas),
         dx, dy (shift), flip, shade (0..1: cool wash over her, to sit her in the plate's light)}
  title {image (dark letters on white) or font+text+weight+tracking, width (of the canvas), cx, cy, color [r,g,b],
         alpha, behind (true: Lulu and the flower in front of it)}
Writes <out> and, beside it, <out>_cutout.png (the cut-out over magenta, to check the matte).
"""
import json
import os
import sys

import numpy as np
from PIL import Image, ImageChops, ImageDraw, ImageFilter, ImageFont
from scipy import ndimage


def P(base, p):
    return p if os.path.isabs(p) else os.path.join(base, p)


def cutout(solo_file, empty_file, t0, t1, stem_tol=0, stem_open=10, stem_x=None, stem_fit=None):
    solo = Image.open(solo_file).convert("RGB")
    s = np.asarray(solo).astype(np.float32)
    e = np.asarray(Image.open(empty_file).convert("RGB")).astype(np.float32)
    d = np.abs(s - e).max(axis=2)
    soft = np.clip((d - t0) / (t1 - t0), 0, 1)
    hard = d > t1
    lab, n = ndimage.label(ndimage.binary_dilation(hard, iterations=4))
    if n > 1:   # drop specks far from her
        sizes = ndimage.sum(hard, lab, range(1, n + 1))
        keep = np.isin(lab, [i + 1 for i, sz in enumerate(sizes) if sz > 0.01 * sizes.max()])
        soft, hard = soft * keep, hard & keep
    if stem_tol > 0:
        # the stem where it crosses the grass (green on green: no difference to find): everything of the stem's own
        # flat colour, thick enough not to be a blade of grass, and joined to what was already found
        r, g, b = s[..., 0], s[..., 1], s[..., 2]
        green = hard & (g > 1.4 * r) & (g > 1.2 * b)
        if green.sum() > 500:
            col = np.median(s[green], axis=0)
            key = np.abs(s - col).max(axis=2) < stem_tol
            if stem_x:   # only in this band of the still (fractions of its width)
                key[:, :int(stem_x[0] * key.shape[1])] = False
                key[:, int(stem_x[1] * key.shape[1]):] = False
            key = ndimage.binary_opening(key, iterations=stem_open)
            lab, n = ndimage.label(key | hard)
            ids = np.unique(lab[hard])
            grown = ndimage.binary_closing(np.isin(lab, ids[ids > 0]) & key, iterations=10)
            print("stem colour", col.round(), "added px", int((grown & ~hard).sum()))
            hard = hard | grown
            soft = np.maximum(soft, ndimage.gaussian_filter(grown.astype(np.float32), 1.2))
    a = np.maximum(soft, ndimage.binary_fill_holes(hard).astype(np.float32))
    if stem_fit:
        # the stem's two edges as smooth curves (cubics fitted to the rows where its width is believable), and the
        # matte redrawn between them in the rows where the grass behind made the keyed edge ragged
        h, w = a.shape
        x0, x1 = int(stem_fit["x"][0] * w), int(stem_fit["x"][1] * w)
        ya, yb = int(stem_fit["y_fit"][0] * h), int(stem_fit["y_fit"][1] * h)
        band = a[ya:yb, x0:x1] > 0.5
        rows = np.where(band.any(axis=1))[0]
        le = np.array([np.argmax(band[r]) for r in rows]) + x0
        re = np.array([band.shape[1] - 1 - np.argmax(band[r][::-1]) for r in rows]) + x0
        wd = re - le
        ok = np.abs(wd - np.median(wd)) < 0.15 * np.median(wd)
        yy = rows[ok] + ya
        pl, pr = np.polyfit(yy, le[ok], 3), np.polyfit(yy, re[ok], 3)
        for _ in range(2):   # once more without the rows that sit off the curves
            good = (np.abs(np.polyval(pl, yy) - le[ok]) < 6) & (np.abs(np.polyval(pr, yy) - re[ok]) < 6)
            pl, pr = np.polyfit(yy[good], le[ok][good], 3), np.polyfit(yy[good], re[ok][good], 3)
            yy, le, re, ok = yy[good], le[ok][good], re[ok][good], np.ones(good.sum(), bool)
        print("stem fit: rows used", len(yy), "median width", float(np.median(wd)))
        xs = np.arange(x0, x1)[None, :]
        ys = np.arange(0, int(stem_fit["y_fix"] * h))[:, None]
        l, r = np.polyval(pl, ys), np.polyval(pr, ys)
        a[0:ys.shape[0], x0:x1] = np.clip(xs - l + 0.5, 0, 1) * np.clip(r - xs + 0.5, 0, 1)
    a_img = Image.fromarray((a * 255).astype(np.uint8)).filter(ImageFilter.MinFilter(3)).filter(ImageFilter.GaussianBlur(1.0))
    out = solo.convert("RGBA")
    out.putalpha(a_img)
    return out


def title_mask(T, base, W, H):
    if T.get("image"):
        g = Image.open(P(base, T["image"])).convert("L")
        m = ImageChops.invert(g).point(lambda v: 0 if v < 40 else min(255, int((v - 40) * 255 / 160)))
        m = m.crop(m.getbbox())
    else:
        size = 400
        font = ImageFont.truetype(P(base, T["font"]), size)
        if "weight" in T:
            font.set_variation_by_axes([T["weight"]])
        tr = T.get("tracking", 0) * size
        ws = [font.getlength(c) for c in T["text"]]
        m = Image.new("L", (int(sum(ws) + tr * len(ws)) + 40, size * 2), 0)
        dr, x = ImageDraw.Draw(m), 20.0
        for c, cw in zip(T["text"], ws):
            dr.text((x, 20), c, font=font, fill=255)
            x += cw + tr
        m = m.crop(m.getbbox())
    w = int(T["width"] * W)
    return m.resize((w, int(m.height * w / m.width)), Image.LANCZOS)


def main():
    lay = os.path.abspath(sys.argv[1])
    base = os.path.dirname(lay)
    with open(lay, encoding="utf-8") as f:
        L = json.load(f)
    W, H = L["size"]

    p = L["plate"]
    plate = Image.open(P(base, p["file"])).convert("RGB")
    c = p.get("crop", [0, 0, 1, 1])
    plate = plate.crop((int(c[0] * plate.width), int(c[1] * plate.height), int(c[2] * plate.width), int(c[3] * plate.height)))
    if p.get("flip"):
        plate = plate.transpose(Image.FLIP_LEFT_RIGHT)
    plate = plate.resize((W, H), Image.LANCZOS)
    if p.get("blur", 0) > 0:
        plate = plate.filter(ImageFilter.GaussianBlur(p["blur"] * H / 2160))
    if p.get("lift", 0) > 0:
        plate = Image.blend(plate, Image.new("RGB", (W, H), (255, 255, 255)), p["lift"])
    canvas = plate.convert("RGBA")

    T = L.get("title")
    tl = None
    if T:
        m = title_mask(T, base, W, H)
        ink = Image.new("RGBA", m.size, tuple(T.get("color", [40, 44, 70])) + (255,))
        ink.putalpha(m.point(lambda v: int(v * T.get("alpha", 1.0))))
        tl = Image.new("RGBA", (W, H), (0, 0, 0, 0))
        tx, ty = int(T["cx"] * W - m.width / 2), int(T["cy"] * H - m.height / 2)
        tl.paste(ink, (tx, ty))
        print("title box", tx, ty, tx + m.width, ty + m.height)

    U = L["lulu"]
    cut = cutout(P(base, U["solo"]), P(base, U["empty"]), U.get("t0", 8), U.get("t1", 24), U.get("stem_tol", 0), U.get("stem_open", 10), U.get("stem_x"), U.get("stem_fit"))
    out = P(base, L["out"])
    os.makedirs(os.path.dirname(out), exist_ok=True)
    Image.alpha_composite(Image.new("RGBA", cut.size, (255, 0, 255, 255)), cut).convert("RGB").save(os.path.splitext(out)[0] + "_cutout.png")
    if U.get("flip"):
        cut = cut.transpose(Image.FLIP_LEFT_RIGHT)
    k = U.get("scale", 1.0) * max(W / cut.width, H / cut.height)
    cut = cut.resize((int(cut.width * k), int(cut.height * k)), Image.LANCZOS)
    if U.get("shade", 0) > 0:
        a = cut.getchannel("A")
        cut = Image.blend(cut.convert("RGB"), Image.new("RGB", cut.size, (150, 170, 215)), U["shade"]).convert("RGBA")
        cut.putalpha(a)
    ul = Image.new("RGBA", (W, H), (0, 0, 0, 0))
    ul.paste(cut, (int((W - cut.width) / 2 + U.get("dx", 0) * W), int((H - cut.height) / 2 + U.get("dy", 0) * H)))

    layers = [ul] if tl is None else ([tl, ul] if T.get("behind", True) else [ul, tl])
    for layer in layers:
        canvas = Image.alpha_composite(canvas, layer)
    canvas.convert("RGB").save(out)
    print("saved", out)


if __name__ == "__main__":
    main()
