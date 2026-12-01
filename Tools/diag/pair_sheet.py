"""Rows of before / after picture pairs on one sheet.

  C:/Users/romal/anaconda3/python.exe Tools/diag/pair_sheet.py <out.jpg> <left label> <right label> <a1> <b1> [<a2> <b2> ...]
"""
import sys

from PIL import Image, ImageDraw


def main():
    out, ll, rl = sys.argv[1], sys.argv[2], sys.argv[3]
    files = sys.argv[4:]
    cw = 960
    rows = []
    for i in range(0, len(files) - 1, 2):
        a, b = Image.open(files[i]).convert("RGB"), Image.open(files[i + 1]).convert("RGB")
        ch = int(a.height * cw / a.width)
        rows.append((a.resize((cw, ch), Image.LANCZOS), b.resize((cw, ch), Image.LANCZOS), ch))
    h = sum(r[2] for r in rows) + 26
    sheet = Image.new("RGB", (cw * 2 + 6, h), (18, 18, 18))
    d = ImageDraw.Draw(sheet)
    d.text((8, 6), ll, fill=(235, 235, 235))
    d.text((cw + 14, 6), rl, fill=(235, 235, 235))
    y = 26
    for a, b, ch in rows:
        sheet.paste(a, (0, y)); sheet.paste(b, (cw + 6, y)); y += ch
    sheet.save(out, quality=88)
    print(out, sheet.size)


if __name__ == "__main__":
    main()
