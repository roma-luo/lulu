"""Puts the clean-version preview sheets of the alpine assets on one page (no 16:9 stretch, unlike
Tools/contact_sheet.py). Each tile: the four views of one asset, labelled with its id, triangles and size.

    python Tools/blender/desert/models_sheet.py <previews dir> <out.jpg> [--cols 3] [--tile-w 1024]

Reads <previews dir>/<id>_clean_sheet.png and 01_source/generated/assets/<id>/prep.json.
"""
import argparse
import json
import pathlib

from PIL import Image, ImageDraw, ImageFont

HERE = pathlib.Path(__file__).resolve().parent
ASSETS = HERE.parents[3] / ".." / "01_source" / "generated" / "assets"
IDS = ["plant_alpine_flower_pink", "plant_alpine_flower_bud", "plant_alpine_flower_daisy",
       "plant_alpine_flower_yellow", "plant_alpine_flower_spike", "plant_alpine_grass_tuft",
       "plant_alpine_broadleaf", "plant_alpine_shrub", "env_alpine_boulder", "env_alpine_boulder_b",
       "env_alpine_stones"]


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("previews")
    ap.add_argument("out")
    ap.add_argument("--cols", type=int, default=3)
    ap.add_argument("--tile-w", type=int, default=1024)
    a = ap.parse_args()
    src = pathlib.Path(a.previews)
    tiles = []
    for aid in IDS:
        p = src / f"{aid}_clean_sheet.png"
        if not p.exists():
            print("missing", p)
            continue
        im = Image.open(p).convert("RGB")
        im = im.resize((a.tile_w, round(im.height * a.tile_w / im.width)), Image.LANCZOS)
        label = aid
        pj = ASSETS.resolve() / aid / "prep.json"
        if pj.exists():
            r = json.loads(pj.read_text(encoding="utf-8"))
            s = r["size_m"]
            label += f"   {r['clean_faces']} tris   {s['x']:.2f} x {s['y']:.2f} x {s['z']:.2f} m"
        tiles.append((label, im))
    th = tiles[0][1].height + 30
    rows = (len(tiles) + a.cols - 1) // a.cols
    sheet = Image.new("RGB", (a.cols * a.tile_w + (a.cols + 1) * 8, rows * th + (rows + 1) * 8), (40, 40, 44))
    d = ImageDraw.Draw(sheet)
    try:
        font = ImageFont.truetype("arial.ttf", 20)
    except OSError:
        font = ImageFont.load_default()
    for k, (label, im) in enumerate(tiles):
        x = 8 + (k % a.cols) * (a.tile_w + 8)
        y = 8 + (k // a.cols) * (th + 8)
        d.text((x + 4, y + 4), label, fill=(235, 235, 235), font=font)
        sheet.paste(im, (x, y + 30))
    pathlib.Path(a.out).parent.mkdir(parents=True, exist_ok=True)
    sheet.save(a.out, quality=90)
    print("wrote", a.out, sheet.size, len(tiles), "tiles")


if __name__ == "__main__":
    main()
