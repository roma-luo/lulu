"""Lays screenshots out as one contact sheet, in file-name order, each with its name under it.

Usage:
  python Tools/contact_sheet.py <folder> <out.jpg> [--match TEXT] [--cols 4] [--width 480]

--match keeps only files whose name contains TEXT (for example "c3_" for chapter 3, or "ch"); several texts
separated by commas keep a file that contains any of them ("c4_,ch4,key4": everything shot in chapter 4).
Used for the per-chapter flow sheets in Docs/shots/<chapter>_flow.jpg (CLAUDE.md §10) and for looking at a
whole autopilot run at once.

Needs Pillow, which the python on PATH does not have here: run it with
    C:/Users/romal/anaconda3/python.exe Tools/contact_sheet.py ...
(no pip install).
"""
import argparse
import pathlib
import sys

try:
    from PIL import Image, ImageDraw
except ImportError:
    sys.exit("Pillow (PIL) is missing: run this with C:/Users/romal/anaconda3/python.exe Tools/contact_sheet.py ... (the python on PATH has no PIL; do not pip install)")


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("folder")
    ap.add_argument("out")
    ap.add_argument("--match", default="")
    ap.add_argument("--cols", type=int, default=4)
    ap.add_argument("--width", type=int, default=480)
    ap.add_argument("--square", action="store_true", help="square cells (asset sheets) instead of 16:9")
    a = ap.parse_args()

    wanted = [t for t in a.match.split(",") if t] or [""]       # "c4_,ch4,key4": any of these
    files = sorted(p for p in pathlib.Path(a.folder).iterdir()
                   if p.suffix.lower() in (".png", ".jpg") and not p.name.startswith("sheet") and any(t in p.name for t in wanted))
    if not files:
        print(f"no screenshots matching '{a.match}' in {a.folder}")
        return 1
    w = a.width
    h = w if a.square else round(w * 9 / 16)
    label = 18
    rows = (len(files) + a.cols - 1) // a.cols
    sheet = Image.new("RGB", (a.cols * w, rows * (h + label)), (20, 20, 20))
    draw = ImageDraw.Draw(sheet)
    for i, f in enumerate(files):
        with Image.open(f) as im:
            thumb = im.convert("RGB").resize((w, h), Image.LANCZOS)
        x, y = (i % a.cols) * w, (i // a.cols) * (h + label)
        sheet.paste(thumb, (x, y))
        draw.text((x + 4, y + h + 2), f.stem, fill=(220, 220, 220))
    out = pathlib.Path(a.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    sheet.save(out, quality=88)
    print(f"{len(files)} screenshots -> {out} ({sheet.width}x{sheet.height})")
    return 0


if __name__ == "__main__":
    sys.exit(main())
