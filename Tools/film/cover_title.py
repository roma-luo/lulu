"""The cover image: the title set into a game still, behind the red glide flower (the petals are keyed
by colour and put back over the letters).

    C:/Users/romal/anaconda3/python.exe Tools/film/cover_title.py <base.png> <out.png> [--size 0.2] [--cy 0.2]
        [--cx 0.5] [--tracking 0.35] [--weight 400] [--color 58,62,96] [--alpha 0.92] [--text LULU] [--front]

size: font size as a fraction of the picture's height; cx, cy: the title's centre (0..1); tracking in em.
--front: the title over everything (no flower in front of it).
"""
import argparse
import os

import numpy as np
from PIL import Image, ImageDraw, ImageFilter, ImageFont

FONT = os.path.join(os.path.dirname(__file__), "..", "..", "Assets", "Lulu", "Resources", "Fonts", "Quicksand.ttf")


def tracked_text(text, font, tracking_px):
    widths = [font.getlength(c) for c in text]
    total = int(sum(widths) + tracking_px * (len(text) - 1))
    asc, desc = font.getmetrics()
    img = Image.new("L", (total + 16, asc + desc + 16), 0)
    dr = ImageDraw.Draw(img)
    x = 8.0
    for c, cw in zip(text, widths):
        dr.text((x, 8), c, font=font, fill=255)
        x += cw + tracking_px
    return img.crop(img.getbbox())


def petal_mask(img):
    a = np.asarray(img).astype(np.float32)
    r, g, b = a[..., 0], a[..., 1], a[..., 2]
    m = (r > 80) & (r > 1.9 * g) & (r > 1.5 * b)
    h, w = m.shape
    m[int(0.30 * h):, :] = False          # only the flower head, not anything red lower down
    m[:, :int(0.30 * w)] = False
    m[:, int(0.55 * w):] = False
    k = Image.fromarray((m * 255).astype(np.uint8))
    return k.filter(ImageFilter.MaxFilter(3)).filter(ImageFilter.GaussianBlur(1.2))


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("base"); ap.add_argument("out")
    ap.add_argument("--size", type=float, default=0.2)
    ap.add_argument("--cx", type=float, default=0.5)
    ap.add_argument("--cy", type=float, default=0.2)
    ap.add_argument("--tracking", type=float, default=0.35)
    ap.add_argument("--weight", type=int, default=400)
    ap.add_argument("--color", default="58,62,96")
    ap.add_argument("--alpha", type=float, default=0.92)
    ap.add_argument("--text", default="LULU")
    ap.add_argument("--front", action="store_true")
    o = ap.parse_args()

    base = Image.open(o.base).convert("RGB")
    W, H = base.size
    font = ImageFont.truetype(FONT, int(o.size * H))
    font.set_variation_by_axes([o.weight])
    mask = tracked_text(o.text, font, o.tracking * o.size * H)
    full = Image.new("L", (W, H), 0)
    tx, ty = int(o.cx * W - mask.width / 2), int(o.cy * H - mask.height / 2)
    full.paste(mask.point(lambda v: int(v * o.alpha)), (tx, ty))
    print("title box", tx, ty, tx + mask.width, ty + mask.height, "of", W, H)
    if not o.front:
        keep = np.asarray(petal_mask(base)).astype(np.float32) / 255
        full = Image.fromarray((np.asarray(full) * (1 - keep)).astype(np.uint8))
    ink = Image.new("RGB", (W, H), tuple(int(v) for v in o.color.split(",")))
    out = Image.composite(ink, base, full)
    os.makedirs(os.path.dirname(os.path.abspath(o.out)), exist_ok=True)
    out.save(o.out)
    print("saved", o.out)


if __name__ == "__main__":
    main()
