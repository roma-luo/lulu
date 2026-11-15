"""One-off: print the median colour (sRGB 0..1) of a small square at given points, in several pictures side by side.

    python Tools/diag/px_samples.py --pt x,y [--pt ...] [--r 3] [--rel] a.png [b.png ...]

Points are pixels of each picture (or fractions with --rel). The median ignores a thin vein crossing the square.
"""
import argparse
import colorsys
import os

from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("images", nargs="+")
ap.add_argument("--pt", action="append", required=True)
ap.add_argument("--r", type=int, default=3)
ap.add_argument("--rel", action="store_true")
a = ap.parse_args()
ims = [(os.path.basename(p), Image.open(p).convert("RGB")) for p in a.images]


def med(im, x, y, r):
    px = [im.getpixel((i, j)) for i in range(x - r, x + r + 1) for j in range(y - r, y + r + 1)
          if 0 <= i < im.size[0] and 0 <= j < im.size[1]]
    out = []
    for k in range(3):
        v = sorted(p[k] for p in px)
        out.append(v[len(v) // 2] / 255.0)
    return out


print("point".ljust(14) + "".join(n[:30].ljust(34) for n, _ in ims))
for pt in a.pt:
    fx, fy = (float(v) for v in pt.split(","))
    row = pt.ljust(14)
    for _, im in ims:
        x, y = (int(fx * im.size[0]), int(fy * im.size[1])) if a.rel else (int(fx), int(fy))
        c = med(im, x, y, a.r)
        h, s, v = colorsys.rgb_to_hsv(*c)
        row += f"({c[0]:.2f},{c[1]:.2f},{c[2]:.2f}) h{h*360:3.0f} s{s:.2f}".ljust(34)
    print(row)
