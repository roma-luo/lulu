#!/usr/bin/env python3
"""Generate one image with Gemini (Nano Banana) from a prompt file plus ordered reference images.

Standard library only. Reads the API key from the environment variable GEMINI_API_KEY_HMIND.

  python3 gen_nanobanana.py --list
  python3 gen_nanobanana.py --model MODEL --prompt prompt.txt --out out.png ref1.png ref2.png ...

Reference images are sent in the order given, before the prompt text, so the prompt can call them
Image 1, Image 2, ... in that order.
"""
import argparse, base64, json, mimetypes, os, sys, urllib.request, urllib.error

API = "https://generativelanguage.googleapis.com/v1beta"


def key():
    k = os.environ.get("GEMINI_API_KEY_HMIND")
    if not k:
        sys.exit("GEMINI_API_KEY_HMIND is not set in this shell")
    return k


def call(url, body=None):
    req = urllib.request.Request(url, headers={"x-goog-api-key": key(), "Content-Type": "application/json"})
    if body is not None:
        req.data = json.dumps(body).encode()
    try:
        with urllib.request.urlopen(req, timeout=300) as r:
            return json.load(r)
    except urllib.error.HTTPError as e:
        sys.exit(f"HTTP {e.code}: {e.read().decode()[:2000]}")


def list_models():
    url, rows = f"{API}/models?pageSize=1000", []
    data = call(url)
    for m in data.get("models", []):
        name = m["name"].split("/", 1)[1]
        if "image" in name or "banana" in m.get("displayName", "").lower():
            rows.append((name, m.get("displayName", "")))
    for r in sorted(rows):
        print(*r, sep="\t")


def generate(model, prompt_path, refs, out, size, ratio):
    parts = []
    for p in refs:
        mime = mimetypes.guess_type(p)[0] or "image/png"
        parts.append({"inline_data": {"mime_type": mime, "data": base64.b64encode(open(p, "rb").read()).decode()}})
    parts.append({"text": open(prompt_path, encoding="utf-8").read()})
    body = {
        "contents": [{"role": "user", "parts": parts}],
        "generationConfig": {
            "responseModalities": ["TEXT", "IMAGE"],
            "imageConfig": {"aspectRatio": ratio, "imageSize": size},
        },
    }
    data = call(f"{API}/models/{model}:generateContent", body)
    n = 0
    for cand in data.get("candidates", []):
        for part in cand.get("content", {}).get("parts", []):
            blob = part.get("inline_data") or part.get("inlineData")
            if blob:
                ext = ".jpg" if "jpeg" in blob.get("mime_type", blob.get("mimeType", "")) else ".png"
                stem = os.path.splitext(out)[0] + ("" if n == 0 else f"_{n}")
                path = stem + ext
                open(path, "wb").write(base64.b64decode(blob["data"]))
                print("saved", path)
                n += 1
            elif part.get("text") and not part.get("thought"):
                print("model text:", part["text"][:500])
    if n == 0:
        print(json.dumps(data, indent=1)[:3000])
        sys.exit("no image returned")


if __name__ == "__main__":
    ap = argparse.ArgumentParser()
    ap.add_argument("--list", action="store_true")
    ap.add_argument("--model")
    ap.add_argument("--prompt")
    ap.add_argument("--out")
    ap.add_argument("--size", default="1K")
    ap.add_argument("--ratio", default="16:9")
    ap.add_argument("refs", nargs="*")
    a = ap.parse_args()
    if a.list:
        list_models()
    else:
        generate(a.model, a.prompt, a.refs, a.out, a.size, a.ratio)
