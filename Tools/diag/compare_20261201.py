"""Before/after comparison sheets for 2026-12-01 (needs PIL; run with anaconda python)."""
import os
from PIL import Image, ImageDraw

P = "D:/harvard/ADV 9672/w12-lulu/04_script/lulu"
W = 960


def cell(path, label):
    im = Image.open(path).convert("RGB")
    h = round(im.height * W / im.width)
    im = im.resize((W, h), Image.LANCZOS)
    d = ImageDraw.Draw(im)
    d.rectangle([0, 0, 130, 30], fill=(0, 0, 0))
    d.text((8, 8), label, fill=(255, 255, 255))
    return im


def sheet(rows, out):
    rows_im = []
    for lp, rp in rows:
        l, r = cell(lp, "BEFORE"), cell(rp, "AFTER")
        h = max(l.height, r.height)
        row = Image.new("RGB", (W * 2, h), (0, 0, 0))
        row.paste(l, (0, 0))
        row.paste(r, (W, 0))
        rows_im.append(row)
    total = Image.new("RGB", (W * 2, sum(r.height for r in rows_im)))
    y = 0
    for r in rows_im:
        total.paste(r, (0, y))
        y += r.height
    os.makedirs(os.path.dirname(out), exist_ok=True)
    total.save(out, quality=88)
    print("wrote", out)


b = f"{P}/Logs/run_20261201_ch1look1/before"
a = f"{P}/Logs/run_20261201_ch1final"
sheet([(f"{b}/{k}.png", f"{a}/{k}.png") for k in
       ["edge_s060_left", "edge_s130_right", "edge_s200_right", "cliff_s300"]],
      f"{P}/Docs/shots/desert/compare_20261201_edge.jpg")
sheet([(f"{b}/{k}.png", f"{a}/{k}.png") for k in
       ["color_meadow_s100", "color_sea_s180", "color_sea_s240", "tip_flower"]],
      f"{P}/Docs/shots/desert/compare_20261201_color.jpg")
rb = f"{P}/Logs/run_20261201_rowbefore/boat"
ra = f"{P}/Logs/run_20261201_rowafter2/boat"
sheet([(f"{rb}/{k}.png", f"{ra}/{k}.png") for k in
       ["a_016", "a_018", "b_018", "c_012"]],
      f"{P}/Docs/shots/river/compare_20261201_ripple.jpg")
