"""Chapter 1 look shots for a set of cameras (Tools/alpine/cams/*.json), one exe run at a time.

  python Tools/alpine/run_lookshots.py <exe> <out dir> [--tune extra.json] [--only name,name] [--dawn name,name]

Each camera: <exe> -ch1-lookshot <out>/tmp/<cam> -alpine-tune <merged json> at 1920x1080 windowed; then the day picture is
copied to <out>/<cam>.png (and the dawn one to <cam>_dawn.png for the --dawn cameras), look.txt to <out>/<cam>_look.txt.
--tune: an extra tuning file merged under the camera (the camera's keys win). All paths absolute.
"""
import json
import os
import re
import shutil
import subprocess
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
CAMS = os.path.join(HERE, "cams")


def load(path):
    text = open(path, encoding="utf-8").read()
    text = "\n".join(l for l in text.splitlines() if not l.strip().startswith("//"))
    return json.loads(text)


def main():
    a = sys.argv[1:]
    exe, out = os.path.abspath(a[0]), os.path.abspath(a[1])
    extra, only, dawn = {}, None, set()
    if "--tune" in a:
        extra = load(a[a.index("--tune") + 1])
    if "--only" in a:
        only = set(a[a.index("--only") + 1].split(","))
    if "--dawn" in a:
        dawn = set(a[a.index("--dawn") + 1].split(","))
    os.makedirs(out, exist_ok=True)
    names = sorted(f[:-5] for f in os.listdir(CAMS) if f.endswith(".json"))
    for name in names:
        if only and name not in only:
            continue
        tmp = os.path.join(out, "tmp", name)
        os.makedirs(tmp, exist_ok=True)
        tune = dict(extra)
        tune.update(load(os.path.join(CAMS, name + ".json")))
        tp = os.path.join(tmp, "tune.json")
        json.dump(tune, open(tp, "w", encoding="utf-8"), indent=1)
        # (-ch1-end: chapter 1 skips its opening, whose camera override would replace the look shot's)
        cmd = [exe, "-ch1-end", "-ch1-lookshot", tmp, "-alpine-tune", tp, "-screen-width", "1920", "-screen-height", "1080",
               "-screen-fullscreen", "0", "-logFile", os.path.join(tmp, "player.log")]
        print(name, flush=True)
        try:
            subprocess.run(cmd, timeout=420)
        except subprocess.TimeoutExpired:
            print("  timed out", flush=True)
        day = os.path.join(tmp, "game_day_start.png")
        if os.path.exists(day):
            shutil.copyfile(day, os.path.join(out, name + ".png"))
        else:
            print("  no picture", flush=True)
        if name in dawn and os.path.exists(os.path.join(tmp, "game_dawn_start.png")):
            shutil.copyfile(os.path.join(tmp, "game_dawn_start.png"), os.path.join(out, name + "_dawn.png"))
        lt = os.path.join(tmp, "look.txt")
        if os.path.exists(lt):
            shutil.copyfile(lt, os.path.join(out, name + "_look.txt"))
            for line in open(lt, encoding="utf-8"):
                if line.startswith("cost day:") or "flora " in line and "density" in line:
                    print("  " + line.strip(), flush=True)


if __name__ == "__main__":
    main()
