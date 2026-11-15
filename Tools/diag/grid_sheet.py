"""One-off: lay pictures out in a grid, row by row, each cell marked in its top-left corner (for side-by-side versions).

    python Tools/diag/grid_sheet.py --out sheet.jpg --cols 3 --labels A,B,C [--width 640] [--rows "dock,dense,sky,end"] a1.png b1.png c1.png a2.png ...

--labels repeat along each row (column letters); --rows, if given, are written small after the letter.
"""
import argparse

from PIL import Image, ImageDraw, ImageFont

ap = argparse.ArgumentParser()
ap.add_argument("images", nargs="+")
ap.add_argument("--out", required=True)
ap.add_argument("--cols", type=int, default=3)
ap.add_argument("--labels", default="")
ap.add_argument("--rows", default="")
ap.add_argument("--width", type=int, default=640)
ap.add_argument("--crop", default="", help="x,y,w,h as fractions of each picture, cut before laying out")
a = ap.parse_args()

labels = [s for s in a.labels.split(",") if s]
rows = [s for s in a.rows.split(",") if s]
ims = [Image.open(p).convert("RGB") for p in a.images]
if a.crop:
    cx, cy, cw, ch = (float(v) for v in a.crop.split(","))
    ims = [im.crop((round(cx * im.width), round(cy * im.height),
                    round((cx + cw) * im.width), round((cy + ch) * im.height))) for im in ims]
w = a.width
h = round(ims[0].height * w / ims[0].width)
nrows = (len(ims) + a.cols - 1) // a.cols
gap = 4
sheet = Image.new("RGB", (a.cols * w + (a.cols - 1) * gap, nrows * h + (nrows - 1) * gap), (20, 20, 20))
try:
    font = ImageFont.truetype("arial.ttf", 40)
    small = ImageFont.truetype("arial.ttf", 20)
except OSError:
    font = small = ImageFont.load_default()
d = ImageDraw.Draw(sheet)
for i, im in enumerate(ims):
    r, c = divmod(i, a.cols)
    x, y = c * (w + gap), r * (h + gap)
    sheet.paste(im.resize((w, h), Image.LANCZOS), (x, y))
    text = labels[c] if c < len(labels) else ""
    if text:
        d.rectangle((x, y, x + 52, y + 52), fill=(0, 0, 0))
        d.text((x + 12, y + 4), text, fill=(255, 255, 255), font=font)
    if rows and r < len(rows) and c == 0:
        d.rectangle((x + 56, y, x + 56 + 12 * len(rows[r]) + 16, y + 30), fill=(0, 0, 0))
        d.text((x + 64, y + 4), rows[r], fill=(230, 230, 230), font=small)
sheet.save(a.out, quality=90)
print(f"{len(ims)} pictures -> {a.out} ({sheet.width}x{sheet.height})")
