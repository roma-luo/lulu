"""Lays screenshots out as one contact sheet, in file-name order, each with its name under it.

Usage:
  python Tools/contact_sheet.py <folder> <out.jpg> [--match TEXT] [--cols 4] [--width 480]

--match keeps only files whose name contains TEXT (for example "c3_" for chapter 3, or "ch").
Used for the per-chapter flow sheets in Docs/shots/<chapter>_flow.jpg (CLAUDE.md §10) and for looking at a
whole autopilot run at once.
"""
import argparse
import pathlib
import sys

from PIL import Image, ImageDraw


def main() -> int:
    ap = argparse.ArgumentParser()
    ap.add_argument("folder")
    ap.add_argument("out")
    ap.add_argument("--match", default="")
    ap.add_argument("--cols", type=int, default=4)
    ap.add_argument("--width", type=int, default=480)
    a = ap.parse_args()

    files = sorted(p for p in pathlib.Path(a.folder).glob("*.png") if a.match in p.name)
    if not files:
        print(f"no screenshots matching '{a.match}' in {a.folder}")
        return 1
    w = a.width
    h = round(w * 9 / 16)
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
