"""One-off: gathers the images of the presentation deck into Logs/deck_assets as JPEGs under 10 MB (the Figma upload limit),
cropping two of them, and prints each one's size.

  C:/Users/romal/anaconda3/python.exe Tools/diag/deck_assets.py
"""
import os

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
W12 = os.path.dirname(os.path.dirname(ROOT))
OUT = os.path.join(ROOT, "Logs", "deck_assets")
D = os.path.join(W12, "05_deliverable")
G = os.path.join(W12, "01_source", "generated", "assets")

# name -> (source, crop box in fractions of the image or None, longest side)
ITEMS = [
    ("01_cover", os.path.join(D, "itch_promo", "lulu_cover.png"), None, 2000),
    ("02_char", os.path.join(D, "itch_promo", "lulu_character", "lulu_char_02_walk_front.png"), None, 1920),
    ("03_dawn", os.path.join(D, "itch_photos", "lulu_01_meadow_dawn.png"), None, 2560),
    ("04_flowers", os.path.join(D, "itch_photos", "lulu_02_meadow_flowers.png"), None, 2560),
    ("05_flower_sea", os.path.join(D, "itch_photos", "lulu_03_meadow_flower_sea.png"), None, 2560),
    ("06_leap", os.path.join(D, "itch_photos", "lulu_04_meadow_leap.png"), None, 2560),
    ("07_underwater", os.path.join(D, "itch_photos", "lulu_05_river_underwater.png"), None, 2560),
    ("08_rowing", os.path.join(D, "itch_photos", "lulu_06_river_rowing.png"), None, 2560),
    ("09_gorge_pool", os.path.join(D, "itch_photos", "lulu_07_gorge_pool.png"), None, 2560),
    ("10_gorge_mirror", os.path.join(D, "itch_photos", "lulu_08_gorge_mirror.png"), None, 2560),
    ("11_moon_dunes", os.path.join(D, "itch_photos", "lulu_09_gorge_moon_dunes.png"), None, 2560),
    ("12_lake", os.path.join(ROOT, "Logs", "run_20261201_eva4end1", "18_nd_end.png"), None, 1920),
    ("13_target_river", os.path.join(ROOT, "Docs", "art", "reference", "target_river_final.png"), None, 2560),
    ("14_lotus_sheet", os.path.join(G, "plant_lotus_flower", "sheet_b_cup.jpg"), None, 1024),
    # the Tripo viewer without the account bar and the side panels
    ("15_lotus_tripo", os.path.join(G, "plant_lotus_flower", "tripo_studio_viewer_front.jpg"), (0.30, 0.13, 0.76, 0.90), 1400),
    ("16_lotus_blender", os.path.join(ROOT, "Logs", "previews", "plant_lotus_flower_v2_sheet.png"), (0.0, 0.0, 0.3333, 1.0), 1200),
    # the autopilot's screenshots of one whole run: the first rows
    ("17_autopilot", os.path.join(ROOT, "Logs", "run_20261201_merged1", "sheet.jpg"), (0.0, 0.0463, 1.0, 0.36), 1920),
]


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, src, crop, side in ITEMS:
        if not os.path.exists(src):
            print("MISSING", name, src)
            continue
        im = Image.open(src)
        if im.mode in ("RGBA", "LA", "P"):
            im = im.convert("RGBA")
            bg = Image.new("RGBA", im.size, (244, 240, 232, 255))
            bg.alpha_composite(im)
            im = bg
        im = im.convert("RGB")
        if crop:
            w, h = im.size
            im = im.crop((int(crop[0] * w), int(crop[1] * h), int(crop[2] * w), int(crop[3] * h)))
        w, h = im.size
        k = side / max(w, h)
        if k < 1:
            im = im.resize((round(w * k), round(h * k)), Image.LANCZOS)
        dst = os.path.join(OUT, name + ".jpg")
        im.save(dst, quality=90)
        print(f"{name}.jpg {im.size[0]}x{im.size[1]} {os.path.getsize(dst) / 1e6:.2f} MB")


if __name__ == "__main__":
    main()
