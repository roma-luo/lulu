"""Lays each of the five look-setting frames beside its reference image (Docs/art/STYLE.md section 7).

    python Tools/keyframes.py <autopilot run folder>

The autopilot saves key1_crest, key2_library_hall, key3_river_rowing, key4_tower_base and key5_climb at the same
moment of every run. This writes Docs/shots/keyframes/<n>_<name>.jpg: the game on the left, the reference (or
references) on the right, same height. Look at each pair and write down, in Docs/shots/keyframes/NOTES.md: is the
dominant colour right, can the three depths be told apart, where is the brightest place, is Lulu found at a glance,
what is too busy.
"""
import pathlib
import sys

from PIL import Image

ROOT = pathlib.Path(__file__).resolve().parent.parent
REF = ROOT / "Docs" / "art" / "reference"
PAIRS = {
    "key1_crest": ["605ffdf624914b387b405d5129591298.jpg", "57d8b251835ce20d41b69912c7ff1a94.jpg#2/3"],
    "key2_library_hall": ["57d8b251835ce20d41b69912c7ff1a94.jpg#1/3"],
    # Roma's own Blender scene first (rendered by Tools/blender/inspect_blend.py): it is the picture to match
    "key3_river_rowing": ["LULU-river-blend_camera.png", "LULU-river.jpg"],
    "key4_tower_base": ["LULU-tower.jpg"],
    "key5_climb": ["c9dbc5aed26724d0ca50307cebe0e121.jpg", "image-1794382364094.jpg"],
}
H = 540


def load_ref(spec: str) -> Image.Image:
    """`file.jpg` or `file.jpg#k/n`: the k-th (0-based) of n equal panels stacked top to bottom."""
    name, _, part = spec.partition("#")
    im = Image.open(REF / name).convert("RGB")
    if part:
        k, n = (int(x) for x in part.split("/"))
        h = im.height // n
        im = im.crop((0, k * h, im.width, (k + 1) * h))
    return im


def fit(im: Image.Image) -> Image.Image:
    return im.resize((round(im.width * H / im.height), H), Image.LANCZOS)


def main() -> int:
    run = pathlib.Path(sys.argv[1])
    out = ROOT / "Docs" / "shots" / "keyframes"
    out.mkdir(parents=True, exist_ok=True)
    made = 0
    for i, (key, refs) in enumerate(PAIRS.items(), start=1):
        shots = sorted(run.glob(f"*_{key}.png"))
        if not shots:
            print(f"missing {key} in {run}")
            continue
        tiles = [fit(Image.open(shots[0]).convert("RGB"))] + [fit(load_ref(r)) for r in refs]
        sheet = Image.new("RGB", (sum(t.width for t in tiles) + 8 * (len(tiles) - 1), H), (20, 20, 20))
        x = 0
        for t in tiles:
            sheet.paste(t, (x, 0))
            x += t.width + 8
        path = out / f"{i}_{key[5:]}.jpg"
        sheet.save(path, quality=88)
        print(f"{key} -> {path} ({sheet.width}x{sheet.height})")
        made += 1
    return 0 if made == len(PAIRS) else 1


if __name__ == "__main__":
    sys.exit(main())
