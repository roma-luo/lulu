"""One-off: two pictures side by side at one height (keeps each one's own shape).
    python Tools/diag/side_by_side.py <left> <right> <out.jpg> [--height 720]
"""
import argparse

from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("left")
ap.add_argument("right")
ap.add_argument("out")
ap.add_argument("--height", type=int, default=720)
a = ap.parse_args()
ims = []
for p in (a.left, a.right):
    im = Image.open(p).convert("RGB")
    ims.append(im.resize((round(im.width * a.height / im.height), a.height), Image.LANCZOS))
gap = 8
sheet = Image.new("RGB", (sum(i.width for i in ims) + gap, a.height), (20, 20, 20))
sheet.paste(ims[0], (0, 0))
sheet.paste(ims[1], (ims[0].width + gap, 0))
sheet.save(a.out, quality=90)
print("wrote", a.out)
