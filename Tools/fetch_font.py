"""Download the game's UI font (Quicksand, SIL Open Font License 1.1) and its licence from the Google Fonts repository.

    python Tools/fetch_font.py

Writes Assets/Lulu/Resources/Fonts/Quicksand.ttf and Quicksand_OFL.txt. Nothing about this machine or project is sent:
two plain GETs. Run once; the files are committed.
"""
import os
import sys
import urllib.request

BASE = "https://raw.githubusercontent.com/google/fonts/main/ofl/quicksand/"
FILES = [
    ("Quicksand%5Bwght%5D.ttf", "Quicksand.ttf"),
    ("OFL.txt", "Quicksand_OFL.txt"),
]


def main():
    root = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
    out = os.path.join(root, "Assets", "Lulu", "Resources", "Fonts")
    os.makedirs(out, exist_ok=True)
    for src, dst in FILES:
        req = urllib.request.Request(BASE + src, headers={"User-Agent": "font-fetch"})
        with urllib.request.urlopen(req, timeout=60) as r:
            data = r.read()
        if dst.endswith(".ttf") and data[:4] not in (b"\x00\x01\x00\x00", b"true", b"OTTO"):
            print("not a font file:", src, data[:16])
            return 1
        path = os.path.join(out, dst)
        with open(path, "wb") as f:
            f.write(data)
        print(dst, len(data), "bytes")
    return 0


if __name__ == "__main__":
    sys.exit(main())
