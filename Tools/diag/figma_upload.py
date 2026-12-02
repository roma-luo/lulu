"""One-off: POSTs image files to the single-use upload URLs the Figma connector hands out (upload_assets).

  C:/Users/romal/anaconda3/python.exe Tools/diag/figma_upload.py <pairs.json>

pairs.json: [{"url": "...", "file": "<absolute path>"}, ...]. Prints one line per file; the URLs are not printed.
"""
import json
import mimetypes
import os
import sys
import urllib.error
import urllib.request


def main():
    pairs = json.load(open(sys.argv[1], encoding="utf-8"))
    for p in pairs:
        f = p["file"]
        ctype = mimetypes.guess_type(f)[0] or "application/octet-stream"
        if f.lower().endswith(".svg"):
            ctype = "image/svg+xml"
        data = open(f, "rb").read()
        req = urllib.request.Request(p["url"], data=data, method="POST", headers={"Content-Type": ctype})
        try:
            with urllib.request.urlopen(req, timeout=120) as r:
                body = r.read().decode("utf-8", "replace")[:300]
                print("ok", r.status, os.path.basename(f), body)
        except urllib.error.HTTPError as e:
            print("FAIL", e.code, os.path.basename(f), e.read().decode("utf-8", "replace")[:300])
        except Exception as e:  # noqa: BLE001
            print("FAIL", os.path.basename(f), repr(e)[:300])


if __name__ == "__main__":
    main()
