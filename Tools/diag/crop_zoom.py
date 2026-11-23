"""One-off: cut boxes out of one or more pictures and lay them side by side, enlarged (to look at edges).

    python Tools/diag/crop_zoom.py <out.png> --box x0,y0,x1,y1 [--box ...] [--zoom 3] [--rel] <a.png> [<b.png> ...]

Each --box is in pixels of the first picture (or, with --rel, as fractions 0..1 of the width and height, so the
same box works on renders of different sizes). Rows = pictures, columns = boxes. Nearest-neighbour enlargement, so
every pixel is seen as it is. A thin label strip on the left of each row gives the file name.
"""
import argparse
import os

from PIL import Image, ImageDraw

ap = argparse.ArgumentParser()
ap.add_argument("out")
ap.add_argument("images", nargs="+")
ap.add_argument("--box", action="append", required=True)
ap.add_argument("--zoom", type=float, default=3.0)
ap.add_argument("--rel", action="store_true")
ap.add_argument("--width", type=int, default=0, help="crop size in output pixels per box (overrides --zoom: each crop is scaled to this width)")
a = ap.parse_args()

boxes = [tuple(float(v) for v in b.split(",")) for b in a.box]
rows = []
for path in a.images:
    im = Image.open(path).convert("RGB")
    W, H = im.size
    tiles = []
    for b in boxes:
        if a.rel:
            box = (int(b[0] * W), int(b[1] * H), int(b[2] * W), int(b[3] * H))
        else:
            box = tuple(int(v) for v in b)
        c = im.crop(box)
        if a.width:
            s = a.width / c.size[0]
        else:
            s = a.zoom
        c = c.resize((max(1, int(c.size[0] * s)), max(1, int(c.size[1] * s))), Image.NEAREST)
        tiles.append(c)
    rows.append((os.path.basename(path), tiles))

gap = 6
label_h = 18
tw = [max(r[1][i].size[0] for r in rows) for i in range(len(boxes))]
th = max(t.size[1] for r in rows for t in r[1])
sheet = Image.new("RGB", (sum(tw) + gap * (len(boxes) + 1), len(rows) * (th + label_h + gap) + gap), (30, 30, 30))
d = ImageDraw.Draw(sheet)
y = gap
for name, tiles in rows:
    d.text((gap, y + 2), name, fill=(230, 230, 230))
    x = gap
    for i, t in enumerate(tiles):
        sheet.paste(t, (x, y + label_h))
        x += tw[i] + gap
    y += th + label_h + gap
os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)
sheet.save(a.out)
print("[crop_zoom] wrote", a.out, sheet.size)
