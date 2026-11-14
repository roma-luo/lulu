"""Tripo3D client (API v3) for Lulu's generated assets: concept image -> 3D model -> FBX -> rig.

    python Tools/tripo.py balance
    python Tools/tripo.py image <png|jpg|webp> --out <name-without-extension> [--yes] [options]
    python Tools/tripo.py convert <task_id|local model> --out <file.fbx> [--format FBX] [--yes] [options]
    python Tools/tripo.py rig-check <task_id>
    python Tools/tripo.py rig <task_id> --out <file> [--yes]
    python Tools/tripo.py retarget <rig_task_id> --animation preset:walk --out <file> [--yes]
    python Tools/tripo.py status <task_id>
    python Tools/tripo.py fetch <task_id> --out <file>

Money rule (CLAUDE.md section 0.4): every command that spends credits first prints a QUOTE (the docs' price table,
the current balance) and stops unless --yes is given. After the task it prints the credits the API says it used
and the new balance. The API has no quote endpoint, so the quote is an estimate from the documented prices
(1 credit = 0.01 USD); the real number is `credits_consumed`.

The key is TRIPO_API_KEY, read from the environment or from the .env at the repository root. It is sent only in the
Authorization header and never printed or written. What goes to Tripo: the image or model you name, nothing else.
Keep names, e-mail addresses and local paths out of file names you upload.

Per task, <out>.task.json (or --record <file>) records the task id, the parameters and the credits used (no key), so ASSETS.md can cite it.
Output URLs are temporary, so results are downloaded as soon as a task succeeds.

Standard library only (no packages are installed for this). Written from https://developers.tripo3d.ai/en/docs
on 2026-11-12; fields marked "unconfirmed" in the comments were not verified against a live call.
"""
import argparse
import json
import mimetypes
import os
import pathlib
import sys
import time
import urllib.error
import urllib.parse
import urllib.request
import uuid

BASE = "https://openapi.tripo3d.ai/v3"
ROOT = pathlib.Path(__file__).resolve().parent.parent
DEFAULT_MODEL = "v3.1-20260211"
TERMINAL_BAD = {"failed", "cancelled", "banned", "expired"}


# ----------------------------------------------------------------------------- key and HTTP
def load_key():
    k = os.environ.get("TRIPO_API_KEY", "").strip()
    env = ROOT / ".env"
    if not k and env.exists():
        for line in env.read_text(encoding="utf-8").splitlines():
            line = line.strip()
            if line.startswith("TRIPO_API_KEY="):
                k = line.split("=", 1)[1].strip().strip('"').strip("'")
    if not k:
        sys.exit("TRIPO_API_KEY is empty. Put it in the .env at the repository root (see .env.example).")
    return k


def api(method, path, body=None, raw=None, content_type=None, retries=5):
    """One call to the API. Returns the `data` part of {"code":0,"data":...}. Retries on rate limits."""
    headers = {"Authorization": "Bearer " + load_key()}
    data = None
    if raw is not None:
        data, headers["Content-Type"] = raw, content_type
    elif body is not None:
        data, headers["Content-Type"] = json.dumps(body).encode(), "application/json"
    delay = 1.0
    for attempt in range(retries + 1):
        req = urllib.request.Request(BASE + path, data=data, method=method, headers=headers)
        try:
            with urllib.request.urlopen(req, timeout=120) as r:
                out = json.loads(r.read().decode())
        except urllib.error.HTTPError as e:
            txt = e.read().decode(errors="replace")
            try:
                out = json.loads(txt)
            except ValueError:
                out = {"code": e.code, "message": txt[:300]}
            code = out.get("code")
            if code in (1007, 2000) and attempt < retries:          # rate limit / concurrency limit
                wait = float(e.headers.get("Retry-After") or delay)
                print(f"  rate limited (code {code}); waiting {wait:.0f}s", file=sys.stderr)
                time.sleep(min(wait, 32))
                delay = min(delay * 2, 32)
                continue
            sys.exit(f"Tripo error {e.code}, code {code}: {out.get('message')} | {out.get('suggestion', '')} "
                     f"(request_id {out.get('request_id', '-')})")
        except urllib.error.URLError as e:
            sys.exit(f"Network error: {e.reason}")
        if out.get("code", 0) != 0:
            sys.exit(f"Tripo error code {out.get('code')}: {out.get('message')} | {out.get('suggestion', '')}")
        return out.get("data")


def upload(path):
    """POST /files (multipart, field `file`) -> file_token. Images: jpeg/png/webp up to 20 MB. Models up to 150 MB."""
    p = pathlib.Path(path)
    if not p.is_file():
        sys.exit(f"Not a file: {path}")
    boundary = uuid.uuid4().hex
    ctype = mimetypes.guess_type(p.name)[0] or "application/octet-stream"
    head = (f'--{boundary}\r\nContent-Disposition: form-data; name="file"; filename="{p.name}"\r\n'
            f"Content-Type: {ctype}\r\n\r\n").encode()
    body = head + p.read_bytes() + f"\r\n--{boundary}--\r\n".encode()
    return api("POST", "/files", raw=body, content_type=f"multipart/form-data; boundary={boundary}")["file_token"]


def balance():
    d = api("GET", "/account/balance")
    return d["balance"], d.get("frozen", 0)


def wait_for(task_id, timeout):
    """Poll GET /tasks/{id} every 2 s until success. Returns the task data. Exits on failure or timeout."""
    t0, last = time.time(), None
    while True:
        d = api("GET", f"/tasks/{task_id}")
        st, pr = d.get("status"), d.get("progress")
        if (st, pr) != last:
            print(f"  {st} {pr if pr is not None else ''}%", file=sys.stderr)
            last = (st, pr)
        if st == "success":
            return d
        if st in TERMINAL_BAD:
            sys.exit(f"Task {task_id} {st}: error_code {d.get('error_code')} {d.get('error_message', '')}")
        if time.time() - t0 > timeout:
            sys.exit(f"Task {task_id} still {st} after {timeout}s. Check later with: python Tools/tripo.py status {task_id}")
        time.sleep(2)


def output_url(task):
    out = task.get("output") or {}
    if out.get("model_url"):
        return out["model_url"]
    for v in out.values():                                           # unconfirmed fallback: any model-looking URL
        if isinstance(v, str) and v.lower().split("?")[0].endswith((".glb", ".fbx", ".gltf", ".obj", ".usdz")):
            return v
    sys.exit("The task has no model URL in its output: " + json.dumps(out)[:300])


def download(url, out_path):
    out = pathlib.Path(out_path)
    out.parent.mkdir(parents=True, exist_ok=True)
    with urllib.request.urlopen(url, timeout=300) as r:               # signed URL, no Authorization header
        out.write_bytes(r.read())
    return out


def ext_of(url):
    e = pathlib.PurePosixPath(urllib.parse.urlparse(url).path).suffix
    return e if e else ".glb"


# ----------------------------------------------------------------------------- quote and record
def quote(label, credits, args, extra=""):
    bal, frozen = balance()
    print(f"QUOTE  {label}: about {credits} credits (about ${credits / 100:.2f}). Estimate from the docs' price table. {extra}")
    print(f"       balance {bal:g} credits (frozen {frozen:g}).")
    if credits > bal - frozen:
        sys.exit("Not enough credits for this task.")
    if not args.yes:
        print("       Nothing was sent. Run again with --yes to spend them.")
        sys.exit(0)


def settle(task, record_path, params, extra=None):
    bal, _ = balance()
    used = task.get("credits_consumed")
    print(f"DONE   task {task['task_id']} used {used} credits. Balance now {bal:g}.")
    rec = {"task_id": task["task_id"], "type": task.get("type"), "credits_consumed": used,
           "created_at": task.get("created_at"), "params": params}
    rec.update(extra or {})
    pathlib.Path(record_path).parent.mkdir(parents=True, exist_ok=True)
    pathlib.Path(record_path).write_text(json.dumps(rec, indent=2, ensure_ascii=False), encoding="utf-8")


# ----------------------------------------------------------------------------- commands
def cmd_balance(a):
    bal, frozen = balance()
    print(f"balance {bal:g} credits (about ${bal / 100:.2f}), frozen {frozen:g}")


def cmd_image(a):
    body = {"model": a.model}
    if a.face_limit:
        body["face_limit"] = a.face_limit
    # PBR is off by default (Roma 2026-11-14): Lulu is painterly colour blocks, not realistic materials.
    # Tripo's own default is pbr=true, so it is sent explicitly. --pbr turns it back on.
    body["pbr"] = bool(a.pbr) and not a.no_texture
    if a.no_texture:
        body["texture"] = False
    if a.texture_quality:
        body["texture_quality"] = a.texture_quality
    if a.geometry_quality:
        body["geometry_quality"] = a.geometry_quality
    if a.quad:
        body["quad"] = True                                          # forces FBX output
    if a.smart_low_poly:
        body["smart_low_poly"] = True
    if a.auto_size:
        body["auto_size"] = True
    if a.seed is not None:
        body["model_seed"] = a.seed
    if a.autofix:
        body["enable_image_autofix"] = True
    # price table (docs, 2026-11-12): image to 3D 20 without texture, 30 with standard texture;
    # + HD texture 10, ultra texture 20, HD geometry 20, quad 5, smart low-poly 10
    credits = 20 if a.no_texture else 30
    credits += {"detailed": 10, "extreme": 20}.get(a.texture_quality, 0)
    credits += 20 if a.geometry_quality == "detailed" else 0
    credits += 5 if a.quad else 0
    credits += 10 if a.smart_low_poly else 0
    quote(f"image-to-model {pathlib.Path(a.image).name}", credits, a)
    body["input"] = upload(a.image)
    task_id = api("POST", "/generation/image-to-model", body=body)["task_id"]
    print(f"task {task_id}")
    task = wait_for(task_id, a.timeout)
    url = output_url(task)
    out = download(url, a.out + ext_of(url))
    print(f"saved  {out}")
    settle(task, a.record or a.out + ".task.json", {k: v for k, v in body.items() if k != "input"},
           {"source_image": pathlib.Path(a.image).name, "model_file": out.name})
    print("Next: convert to FBX with the Lulu conventions:  python Tools/tripo.py convert "
          f"{task_id} --pivot-bottom --out <Assets/Art/Generated/...fbx> --yes")


def cmd_convert(a):
    body = {"format": a.format.upper()}
    advanced = False
    if a.face_limit:
        body["face_limit"], advanced = a.face_limit, True
    if a.pivot_bottom:
        body["pivot_to_center_bottom"], advanced = True, True
    if a.texture_size:
        body["texture_size"], advanced = a.texture_size, True
    if a.scale_factor is not None:
        body["scale_factor"], advanced = a.scale_factor, True
    if a.quad:
        body["quad"], advanced = True, True
    if a.fbx_preset:
        body["fbx_preset"] = a.fbx_preset
    if a.texture_format:
        body["texture_format"], advanced = a.texture_format, True
    quote("convert_model", 10 if advanced else 5, a, "(5 basic, 10 with options such as face limit, pivot, texture size)")
    src = a.input
    body["input"] = upload(src) if pathlib.Path(src).is_file() else src
    task_id = api("POST", "/models/convert", body=body)["task_id"]
    print(f"task {task_id}")
    task = wait_for(task_id, a.timeout)
    out = download(output_url(task), a.out)
    print(f"saved  {out}")
    settle(task, a.record or str(out) + ".task.json", {k: v for k, v in body.items() if k != "input"}, {"source": a.input if not pathlib.Path(a.input).is_file() else pathlib.Path(a.input).name})


def cmd_rig_check(a):
    task_id = api("POST", "/animations/rig-check", body={"input": a.input})["task_id"]   # free
    task = wait_for(task_id, a.timeout)
    print("rig check:", json.dumps(task.get("output"), ensure_ascii=False))


def cmd_rig(a):
    body = {"input": a.input, "model": a.model, "rig_type": a.rig_type, "out_format": a.out_format}
    if a.spec:
        body["spec"] = a.spec
    quote("rig", 25, a)
    task_id = api("POST", "/animations/rig", body=body)["task_id"]
    print(f"task {task_id}")
    task = wait_for(task_id, a.timeout)
    out = download(output_url(task), a.out)
    print(f"saved  {out}")
    settle(task, a.record or str(out) + ".task.json", {k: v for k, v in body.items() if k != "input"}, {"source": a.input})


def cmd_retarget(a):
    body = {"input": a.input, "animation": a.animation, "out_format": a.out_format}
    if a.in_place:
        body["animate_in_place"] = True
    quote(f"retarget {a.animation}", 10, a)
    task_id = api("POST", "/animations/retarget", body=body)["task_id"]
    print(f"task {task_id}")
    task = wait_for(task_id, a.timeout)
    out = download(output_url(task), a.out)
    print(f"saved  {out}")
    settle(task, a.record or str(out) + ".task.json", {k: v for k, v in body.items() if k != "input"}, {"source": a.input})


def cmd_status(a):
    d = api("GET", f"/tasks/{a.task_id}")
    keep = {k: d.get(k) for k in ("task_id", "type", "status", "progress", "credits_consumed", "error_code", "error_message")}
    print(json.dumps(keep, ensure_ascii=False))


def cmd_fetch(a):
    task = wait_for(a.task_id, a.timeout)
    print("saved ", download(output_url(task), a.out))


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    sub = ap.add_subparsers(dest="cmd", required=True)

    def common(p, spends=True):
        p.add_argument("--timeout", type=int, default=900, help="seconds to wait for the task (default 900)")
        if spends:
            p.add_argument("--yes", action="store_true", help="spend the credits (without it only the quote is printed)")
            p.add_argument("--record", help="where to write the task record (default <out>.task.json). Keep it out of Assets/")

    sub.add_parser("balance").set_defaults(fn=cmd_balance)

    p = sub.add_parser("image", help="image -> 3D model (GLB unless --quad)")
    p.add_argument("image")
    p.add_argument("--out", required=True, help="path without extension; <out>.glb and <out>.task.json are written")
    p.add_argument("--model", default=DEFAULT_MODEL)
    p.add_argument("--face-limit", type=int)
    p.add_argument("--no-texture", action="store_true")
    p.add_argument("--pbr", action="store_true", help="ask for PBR maps (metallic, roughness, normal); off by default")
    p.add_argument("--no-pbr", action="store_true", help=argparse.SUPPRESS)  # kept so old command lines still work
    p.add_argument("--texture-quality", choices=["fast", "standard", "detailed", "extreme"])
    p.add_argument("--geometry-quality", choices=["standard", "detailed"])
    p.add_argument("--quad", action="store_true")
    p.add_argument("--smart-low-poly", action="store_true")
    p.add_argument("--auto-size", action="store_true")
    p.add_argument("--autofix", action="store_true", help="enable_image_autofix")
    p.add_argument("--seed", type=int, help="model_seed")
    common(p)
    p.set_defaults(fn=cmd_image)

    p = sub.add_parser("convert", help="task id or local model -> FBX/GLTF/OBJ/...")
    p.add_argument("input")
    p.add_argument("--out", required=True)
    p.add_argument("--format", default="FBX", choices=["FBX", "GLTF", "OBJ", "USDZ", "STL", "3MF"])
    p.add_argument("--face-limit", type=int)
    p.add_argument("--pivot-bottom", action="store_true", help="pivot_to_center_bottom (Lulu: pivot at the bottom centre)")
    p.add_argument("--texture-size", type=int)
    p.add_argument("--texture-format")
    p.add_argument("--scale-factor", type=float)
    p.add_argument("--quad", action="store_true")
    p.add_argument("--fbx-preset", choices=["blender", "3dsmax", "mixamo", "bake_scale"])
    common(p)
    p.set_defaults(fn=cmd_convert)

    p = sub.add_parser("rig-check", help="free: can this model be rigged?")
    p.add_argument("input")
    common(p, spends=False)
    p.set_defaults(fn=cmd_rig_check)

    p = sub.add_parser("rig", help="auto-rig a model")
    p.add_argument("input")
    p.add_argument("--out", required=True)
    p.add_argument("--model", default="v3.0-20260909")
    p.add_argument("--rig-type", default="biped",
                   choices=["biped", "quadruped", "hexapod", "octopod", "avian", "serpentine", "aquatic", "others"])
    p.add_argument("--spec", choices=["tripo", "mixamo", "actorcore", "unity", "unreal", "vrm"])
    p.add_argument("--out-format", default="fbx", choices=["glb", "fbx"])
    common(p)
    p.set_defaults(fn=cmd_rig)

    p = sub.add_parser("retarget", help="apply a preset animation to a rigged model")
    p.add_argument("input", help="task id of the rig task")
    p.add_argument("--animation", required=True, help="for example preset:walk, preset:idle, preset:quadruped:walk")
    p.add_argument("--out", required=True)
    p.add_argument("--out-format", default="fbx", choices=["glb", "fbx"])
    p.add_argument("--in-place", action="store_true")
    common(p)
    p.set_defaults(fn=cmd_retarget)

    p = sub.add_parser("status")
    p.add_argument("task_id")
    p.set_defaults(fn=cmd_status)

    p = sub.add_parser("fetch", help="download the result of a finished task")
    p.add_argument("task_id")
    p.add_argument("--out", required=True)
    common(p, spends=False)
    p.set_defaults(fn=cmd_fetch)

    a = ap.parse_args()
    a.fn(a)


if __name__ == "__main__":
    main()
