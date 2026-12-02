"""One-off: downloads the tool logos for the presentation deck into Logs/deck_assets/logos (their own folder; the files
are only uploaded to Figma, never run). Tries each candidate URL in order and prints what it got.

  C:/Users/romal/anaconda3/python.exe Tools/diag/fetch_logos.py
"""
import os
import urllib.error
import urllib.request

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
OUT = os.path.join(ROOT, "Logs", "deck_assets", "logos")
SI = "https://cdn.simpleicons.org/"
JS = "https://cdn.jsdelivr.net/npm/simple-icons@{v}/icons/{n}.svg"

LOGOS = {
    "unity": [SI + "unity/000000"],
    "blender": [SI + "blender"],
    "claude": [SI + "claude"],
    "suno": [SI + "suno/000000"],
    "github": [SI + "github/000000"],
    "itchio": [SI + "itchdotio"],
    "chatgpt": [SI + "openai/000000", JS.format(v="13", n="openai"), JS.format(v="12", n="openai"), JS.format(v="11", n="openai")],
    "tripo": ["https://www.tripo3d.ai/favicon.svg", "https://www.tripo3d.ai/logo.svg", "https://studio.tripo3d.ai/favicon.svg",
              "https://www.tripo3d.ai/favicon.ico", "https://studio.tripo3d.ai/favicon.ico", "https://www.tripo3d.ai/favicon.png"],
}


def main():
    os.makedirs(OUT, exist_ok=True)
    for name, urls in LOGOS.items():
        got = False
        for u in urls:
            try:
                req = urllib.request.Request(u, headers={"User-Agent": "Mozilla/5.0 (logo fetch)"})
                with urllib.request.urlopen(req, timeout=30) as r:
                    data = r.read()
                    ctype = r.headers.get("Content-Type", "")
            except urllib.error.HTTPError as e:
                print(f"{name}: {e.code} {u}")
                continue
            except Exception as e:  # noqa: BLE001
                print(f"{name}: {type(e).__name__} {u}")
                continue
            head = data[:300].lstrip().lower()
            if b"<svg" in head or "svg" in ctype:
                ext = ".svg"
            elif data[:8] == b"\x89PNG\r\n\x1a\n":
                ext = ".png"
            elif data[:4] == b"\x00\x00\x01\x00":
                ext = ".ico"
            else:
                print(f"{name}: not an image ({ctype}, {len(data)} bytes) {u}")
                continue
            with open(os.path.join(OUT, name + ext), "wb") as f:
                f.write(data)
            print(f"{name}: ok {name}{ext} {len(data)} bytes from {u}")
            got = True
            break
        if not got:
            print(f"{name}: NOT FOUND")


if __name__ == "__main__":
    main()
