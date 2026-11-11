"""Regenerates Lulu's models from their Blender scripts and renders a preview of each.

    python Tools/build_assets.py                 every asset in Tools/blender/assets.json
    python Tools/build_assets.py prop_boat ...   only the ones named
    python Tools/build_assets.py --no-preview    skip the preview renders

For each asset: runs its script headless, writing Assets/Art/Generated/<category>/<id>_v<N>.fbx, then renders
Logs/previews/<id>_v<N>_sheet.png (front, side, 45 degrees, with a 1.1 m figure for scale). Exits non-zero if any
asset fails. The scripts are the source; the FBX files are products (CLAUDE.md section 5).
"""
import json
import pathlib
import subprocess
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
BLENDER = pathlib.Path("D:/Blender 5.2/blender.exe")


def blender(*args) -> subprocess.CompletedProcess:
    cmd = [str(BLENDER), "--background", "--factory-startup", *args]
    return subprocess.run(cmd, cwd=ROOT, capture_output=True, text=True, encoding="utf-8", errors="replace")


def main() -> int:
    argv = [a for a in sys.argv[1:] if not a.startswith("--")]
    preview = "--no-preview" not in sys.argv
    manifest = json.loads((ROOT / "Tools" / "blender" / "assets.json").read_text(encoding="utf-8"))
    failed = []
    for a in manifest["assets"]:
        if argv and a["id"] not in argv:
            continue
        category = a["id"].split("_")[0]
        out = pathlib.Path("Assets/Art/Generated") / category / f"{a['id']}_v{a['version']}.fbx"
        r = blender("--python", str(pathlib.Path("Tools/blender") / a["script"]), "--", "--out", str(out), *a["args"])
        lines = [l for l in r.stdout.splitlines() if l.startswith("[lulu_bl]")]
        if r.returncode != 0 or not (ROOT / out).exists() or "Traceback" in r.stderr + r.stdout:
            failed.append(a["id"])
            print(f"FAILED {a['id']}\n{r.stdout[-1500:]}\n{r.stderr[-1500:]}")
            continue
        print(f"ok  {a['id']:24} {lines[0].split(': ', 1)[1] if lines else ''}  ->  {out}")
        if preview:
            p = blender("--python", "Tools/blender/render_preview.py", "--", "--fbx", str(out), "--out", "Logs/previews", "--size", "480")
            if p.returncode != 0 or "Traceback" in p.stderr + p.stdout:
                print(f"    preview failed:\n{p.stderr[-800:]}")
    if failed:
        print("FAILED: " + ", ".join(failed))
        return 1
    return 0


if __name__ == "__main__":
    sys.exit(main())
