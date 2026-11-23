"""Clears Logs/ by the rule in CLAUDE.md ("文件放哪": Logs is scratch paper). Run at the end of every session.

    python Tools/clean_logs.py            lists what would be deleted, deletes nothing
    python Tools/clean_logs.py --yes      deletes it
    python Tools/clean_logs.py --keep 5   keep the newest 5 runs per scene instead of 3

What is kept:
  - per scene, the newest 3 autopilot folders (Logs/run_<date>_<scene><n>; the scene is the name with the date and
    the trailing number removed, so run_20261114_river3 and run_20261112_river12 are both "river")
  - the newest run that played the whole route (its autopilot.log has "chapter Wasteland" and "route complete")
  - in Logs/previews, the pictures of models that still exist under Assets/Art/Generated (<fbx name>_*.png)
  - every loose file directly in Logs/ (compile, build and test logs are small and get overwritten anyway)
  - every other folder in Logs/ (it only touches run_* and previews)

Nothing outside Logs/ is ever touched. Anything worth keeping must already have been copied to Docs/shots/.
"""
import argparse
import pathlib
import re
import shutil
import sys

ROOT = pathlib.Path(__file__).resolve().parent.parent
LOGS = ROOT / "Logs"
RUN = re.compile(r"^run_(\d{8})_(.+?)(\d*)$")


def size_mb(p):
    files = [p] if p.is_file() else [f for f in p.rglob("*") if f.is_file()]
    return sum(f.stat().st_size for f in files) / 1e6


def is_full_run(folder):
    log = folder / "autopilot.log"
    if not log.is_file():
        return False
    text = log.read_text(encoding="utf-8", errors="replace")
    return "chapter Wasteland" in text and "route complete" in text


def main():
    ap = argparse.ArgumentParser(description=__doc__.split("\n")[0])
    ap.add_argument("--yes", action="store_true", help="delete (without it this only lists)")
    ap.add_argument("--keep", type=int, default=3, help="autopilot folders kept per scene (default 3)")
    ap.add_argument("--older", type=float, default=0, help="also delete run folders and previews subfolders untouched for this many days")
    a = ap.parse_args()
    if not LOGS.is_dir():
        sys.exit("No Logs folder.")

    doomed = []

    # autopilot runs: newest first by date, then by modification time
    runs = [d for d in LOGS.iterdir() if d.is_dir() and RUN.match(d.name)]
    runs.sort(key=lambda d: (RUN.match(d.name).group(1), d.stat().st_mtime), reverse=True)
    kept, per_scene = set(), {}
    for d in runs:
        scene = RUN.match(d.name).group(2).rstrip("_")
        per_scene.setdefault(scene, [])
        if len(per_scene[scene]) < a.keep:
            per_scene[scene].append(d)
            kept.add(d)
    full = next((d for d in runs if is_full_run(d)), None)
    if full:
        kept.add(full)
    doomed += [d for d in runs if d not in kept]

    # model previews: keep those of models that still exist
    previews = LOGS / "previews"
    if previews.is_dir():
        stems = sorted((f.stem for f in (ROOT / "Assets" / "Art" / "Generated").rglob("*.fbx")), key=len, reverse=True)
        for f in previews.iterdir():
            if f.is_file() and not any(f.name.startswith(s + "_") for s in stems):
                doomed.append(f)

    # --older N: also every run folder and every previews subfolder nothing was written into for N days
    # (CLAUDE.md "磁盘负载": Logs must not pile up; the per-scene rule keeps one-off names like run_..._sky_abc forever)
    if a.older:
        import time
        limit = time.time() - a.older * 86400

        def newest(folder):
            return max((f.stat().st_mtime for f in folder.rglob("*") if f.is_file()), default=folder.stat().st_mtime)

        stale = [d for d in runs if d is not full and d not in doomed and newest(d) < limit]
        if previews.is_dir():
            stale += [d for d in previews.iterdir() if d.is_dir() and newest(d) < limit]
        doomed += stale

    for p in doomed:                                   # never leave Logs/, whatever the names look like
        if LOGS.resolve() not in p.resolve().parents:
            sys.exit(f"Refusing: {p} is not inside Logs/")

    total = sum(size_mb(p) for p in doomed)
    print(f"keeping {len(kept)} autopilot folders" + (f" (whole-route run: {full.name})" if full else " (no whole-route run found)"))
    for p in doomed:
        print(f"  {'delete' if a.yes else 'would delete'}  {p.relative_to(ROOT)}  {size_mb(p):.1f} MB")
    print(f"{len(doomed)} items, {total:.0f} MB" + ("" if a.yes else ". Nothing deleted; run again with --yes."))
    if a.yes:
        for p in doomed:
            shutil.rmtree(p) if p.is_dir() else p.unlink()


if __name__ == "__main__":
    main()
