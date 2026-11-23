"""Draws the head numbers from scene_layers.py --label-heads onto a copy of the render.

    python Tools/diag/label_heads.py <render.png> <render>_heads.csv <out.png>

A circle round each head (its ball's size on screen) and its tag (F12, B7, S3; * = placed by hand). Red = it cuts
through a leaf (cuts_leaf > 0.3), yellow = something stands in front of its middle, white = clear.
"""
import csv
import sys

from PIL import Image, ImageDraw, ImageFont

src, table, out = sys.argv[1:4]
im = Image.open(src).convert("RGB")
dr = ImageDraw.Draw(im)
try:
    font = ImageFont.truetype("arial.ttf", max(14, im.width // 90))
except OSError:
    font = ImageFont.load_default()
for row in csv.DictReader(open(table)):
    x, y, rad = int(row["x"]), int(row["y"]), max(6, int(row["radius_px"]))
    cut = float(row["cuts_leaf"])
    col = (255, 40, 40) if cut > 0.3 else (255, 220, 40) if row["in_front"] else (255, 255, 255)
    dr.ellipse((x - rad, y - rad, x + rad, y + rad), outline=col, width=2)
    dr.text((x + rad * 0.7 + 2, y - rad * 0.7 - 2), row["head"], fill=col, font=font, stroke_width=2, stroke_fill=(0, 0, 0))
im.save(out)
print("[label] wrote", out)
