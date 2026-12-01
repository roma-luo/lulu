"""Zip the Windows build for players: Builds/Lulu_playtest_<YYYYMMDD>.zip.

    python Tools/package_playtest.py 20261201
    python Tools/package_playtest.py 20261201 --src "D:/.../Builds/Lulu" --out "D:/.../Builds/x.zip"

Takes Builds/Lulu/ as it is (run BuildTools.BuildGame first) and puts it in the zip under a top folder "Lulu/",
leaving out what players should not get: *_BurstDebugInformation_DoNotShip, any *DoNotShip folder, playtest_logs,
and *.pdb files. Standard library only. Never deletes or overwrites anything: if the zip already exists it stops.
"""
import argparse
import os
import re
import sys
import zipfile

ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))   # the Unity project (lulu/)

SKIP_DIRS = ("playtest_logs",)
SKIP_DIR_SUFFIX = ("DoNotShip",)
SKIP_FILE_SUFFIX = (".pdb",)


def main():
    ap = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    ap.add_argument("date", help="YYYYMMDD, e.g. 20261201")
    ap.add_argument("--src", default=os.path.join(ROOT, "Builds", "Lulu"), help="the build folder (default Builds/Lulu)")
    ap.add_argument("--out", default=None, help="the zip (default Builds/Lulu_playtest_<date>.zip)")
    a = ap.parse_args()

    if not re.fullmatch(r"\d{8}", a.date):
        sys.exit(f"date must be YYYYMMDD, got {a.date!r}")
    src = os.path.abspath(a.src)
    out = os.path.abspath(a.out or os.path.join(ROOT, "Builds", f"Lulu_playtest_{a.date}.zip"))
    exe = os.path.join(src, "Lulu.exe")
    if not os.path.isfile(exe):
        sys.exit(f"no Lulu.exe in {src}: build first (BuildTools.BuildGame)")
    if os.path.exists(out):
        sys.exit(f"{out} already exists: not overwriting. Pass --out for another name.")

    files, skipped, raw = 0, [], 0
    tmp = out + ".partial"
    if os.path.exists(tmp):
        sys.exit(f"{tmp} exists (an earlier run stopped half way): move it away first.")
    with zipfile.ZipFile(tmp, "w", compression=zipfile.ZIP_DEFLATED, compresslevel=6) as z:
        for d, dirs, names in os.walk(src):
            keep = []
            for x in sorted(dirs):
                if x in SKIP_DIRS or x.endswith(SKIP_DIR_SUFFIX):
                    skipped.append(os.path.relpath(os.path.join(d, x), src) + "/")
                else:
                    keep.append(x)
            dirs[:] = keep
            for n in sorted(names):
                p = os.path.join(d, n)
                rel = os.path.relpath(p, src)
                if n.lower().endswith(SKIP_FILE_SUFFIX):
                    skipped.append(rel)
                    continue
                z.write(p, os.path.join("Lulu", rel).replace(os.sep, "/"))
                files += 1
                raw += os.path.getsize(p)
    os.replace(tmp, out)

    size = os.path.getsize(out)
    print(f"zip:      {out}")
    print(f"files:    {files} ({raw / 1024 / 1024:.1f} MB unpacked)")
    print(f"size:     {size / 1024 / 1024:.1f} MB")
    print("left out: " + (", ".join(skipped) if skipped else "nothing"))


if __name__ == "__main__":
    main()
