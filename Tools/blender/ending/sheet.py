"""A contact sheet from the pictures named on the command line (PIL), each labelled with its file name.

    python Tools/blender/ending/sheet.py <out.jpg> <a.png> <b.png> ... [--cols 2] [--width 960]
"""
import argparse
import os

from PIL import Image, ImageDraw, ImageFont

ap = argparse.ArgumentParser()
ap.add_argument("out")
ap.add_argument("files", nargs="+")
ap.add_argument("--cols", type=int, default=2)
ap.add_argument("--width", type=int, default=960, help="width of each cell")
ap.add_argument("--gap", type=int, default=6)
a = ap.parse_args()

ims = [Image.open(f).convert("RGB") for f in a.files]
cw = a.width
ch = max(round(im.height * cw / im.width) for im in ims)
rows = (len(ims) + a.cols - 1) // a.cols
out = Image.new("RGB", (a.cols * cw + (a.cols - 1) * a.gap, rows * ch + (rows - 1) * a.gap), (0, 0, 0))
try:
    font = ImageFont.truetype("arial.ttf", 18)
except Exception:
    font = ImageFont.load_default()
d = ImageDraw.Draw(out)
for k, (f, im) in enumerate(zip(a.files, ims)):
    im = im.resize((cw, round(im.height * cw / im.width)), Image.LANCZOS)
    x, y = (k % a.cols) * (cw + a.gap), (k // a.cols) * (ch + a.gap)
    out.paste(im, (x, y))
    name = os.path.splitext(os.path.basename(f))[0]
    d.text((x + 9, y + 7), name, fill=(0, 0, 0), font=font)
    d.text((x + 8, y + 6), name, fill=(255, 220, 160), font=font)
out.save(a.out, quality=90)
print(f"[sheet] {a.out} ({out.width}x{out.height})")
