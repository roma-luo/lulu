"""Concept images from Google's Gemini image models ("nano banana"), for showing Roma a scene before it is modelled.

    python Tools/gemini_image.py --list                       the image-capable models this key can use
    python Tools/gemini_image.py --prompt-file <txt> --out <png> [--model NAME] [--ref <image> ...] [--aspect 16:9] [--size 1K]
    python Tools/gemini_image.py --batch <json> [--model NAME] [--only id,id]

The key is read from the environment variable GEMINI_API_KEY_SUB (Roma's, 2026-11-11: he asked for this). It is
sent only in the request header, never printed or written anywhere. What goes to Google: the prompt text and any
--ref images named on the command line, nothing else. Keep names, e-mail addresses and paths out of prompts.

--batch takes a JSON file: {"style": "text put in front of every prompt", "aspect": "16:9", "out": "folder",
"shots": [{"id": "c1_crest", "prompt": "...", "refs": ["path", ...]}]}; each shot is written to <out>/<id>.png and
its prompt to <out>/<id>.txt. A shot whose PNG already exists is skipped unless it is named in --only.

Uses only the standard library (no packages are installed for this).
"""
import argparse
import base64
import json
import mimetypes
import os
import pathlib
import sys
import time
import urllib.error
import urllib.request

BASE = "https://generativelanguage.googleapis.com/v1beta"


def key():
    k = os.environ.get("GEMINI_API_KEY_SUB")
    if not k:
        print("GEMINI_API_KEY_SUB is not set in this environment")
        sys.exit(2)
    return k


def call(method, path, body=None, timeout=300):
    req = urllib.request.Request(f"{BASE}/{path}", method=method, data=json.dumps(body).encode() if body is not None else None)
    req.add_header("x-goog-api-key", key())
    req.add_header("Content-Type", "application/json")
    try:
        with urllib.request.urlopen(req, timeout=timeout) as r:
            return json.loads(r.read().decode())
    except urllib.error.HTTPError as e:
        text = e.read().decode(errors="replace")
        return {"error": {"code": e.code, "message": text[:1500]}}
    except Exception as e:                                   # timeouts, connection resets
        return {"error": {"code": 0, "message": repr(e)}}


def list_models():
    token, found = None, []
    while True:
        r = call("GET", "models?pageSize=200" + (f"&pageToken={token}" if token else ""))
        if "error" in r:
            print("error:", r["error"])
            return 1
        found += r.get("models", [])
        token = r.get("nextPageToken")
        if not token:
            break
    for m in found:
        name = m["name"].split("/")[-1]
        if "image" in name or "banana" in name.lower() or "imagen" in name:
            print(f"{name:48s} {m.get('displayName', ''):40s} {','.join(m.get('supportedGenerationMethods', []))}")
    print(f"({len(found)} models in all)")
    return 0


def generate(model, prompt, out, refs=(), aspect="16:9", size=None, tries=3):
    parts = []
    for ref in refs:
        p = pathlib.Path(ref)
        mime = mimetypes.guess_type(p.name)[0] or "image/png"
        parts.append({"inlineData": {"mimeType": mime, "data": base64.b64encode(p.read_bytes()).decode()}})
    parts.append({"text": prompt})
    image_config = {"aspectRatio": aspect}
    if size:
        image_config["imageSize"] = size
    body = {"contents": [{"role": "user", "parts": parts}], "generationConfig": {"responseModalities": ["TEXT", "IMAGE"], "imageConfig": image_config}}
    for attempt in range(tries):
        r = call("POST", f"models/{model}:generateContent", body)
        if "error" in r:
            code = r["error"].get("code")
            print(f"  attempt {attempt + 1}: error {code}: {str(r['error'].get('message'))[:400]}")
            if code == 400 and size and "imageSize" in str(r["error"].get("message")):
                image_config.pop("imageSize", None)          # this model does not take a size
                continue
            if code in (0, 429, 500, 503):
                time.sleep(8 * (attempt + 1))
                continue
            return False
        for cand in r.get("candidates", []):
            for part in (cand.get("content") or {}).get("parts", []):
                data = part.get("inlineData") or part.get("inline_data")
                if data and data.get("data"):
                    out = pathlib.Path(out)
                    out.parent.mkdir(parents=True, exist_ok=True)
                    raw = base64.b64decode(data["data"])
                    mime = data.get("mimeType") or data.get("mime_type") or "image/png"
                    if "png" not in mime:                     # keep the bytes as they came, under the right name
                        out = out.with_suffix(".jpg" if "jpeg" in mime else out.suffix)
                    out.write_bytes(raw)
                    print(f"  wrote {out} ({len(raw) // 1024} KB, {mime})")
                    return True
        reason = [c.get("finishReason") for c in r.get("candidates", [])] or r.get("promptFeedback")
        print(f"  attempt {attempt + 1}: no image in the answer ({reason})")
    return False


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--list", action="store_true")
    ap.add_argument("--model", default=None)
    ap.add_argument("--prompt-file")
    ap.add_argument("--out")
    ap.add_argument("--ref", action="append", default=[])
    ap.add_argument("--aspect", default="16:9")
    # 1K unless asked: rounds for scoring are explored at 1K, and only the picture Roma picks is redone at 2K
    # (CLAUDE.md section 8.3 step 2, Docs/art/PROMPT_KIT.md section 6). A "size" in a batch file is used only
    # when --size is not given on the command line.
    ap.add_argument("--size", default=None, help="1K (default), 2K or 4K")
    ap.add_argument("--batch")
    ap.add_argument("--only", default="")
    a = ap.parse_args()
    if a.list:
        return list_models()
    if a.batch:
        spec = json.loads(pathlib.Path(a.batch).read_text(encoding="utf-8"))
        model = a.model or spec.get("model")
        out = pathlib.Path(spec["out"])
        only = [s for s in a.only.split(",") if s]
        ok = 0
        for shot in spec["shots"]:
            if only and shot["id"] not in only:
                continue
            target = out / f"{shot['id']}.png"
            if not only and (target.exists() or target.with_suffix(".jpg").exists()):
                print(f"{shot['id']}: already there, skipped")
                continue
            prompt = (spec.get("style", "") + "\n\n" + shot["prompt"]).strip()
            print(f"{shot['id']}: asking {model}")
            if generate(model, prompt, target, shot.get("refs", []), shot.get("aspect", spec.get("aspect", "16:9")), a.size or spec.get("size") or "1K"):
                (out / f"{shot['id']}.txt").write_text(prompt, encoding="utf-8")
                ok += 1
        print(f"{ok} image(s) made")
        return 0
    if not (a.model and a.prompt_file and a.out):
        ap.print_help()
        return 2
    prompt = pathlib.Path(a.prompt_file).read_text(encoding="utf-8")
    return 0 if generate(a.model, prompt, a.out, a.ref, a.aspect, a.size or "1K") else 1


if __name__ == "__main__":
    sys.exit(main())
