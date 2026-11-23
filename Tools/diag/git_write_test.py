"""Can git on this machine write the scene files as loose objects without corrupting them? Tries it many times.

    python Tools/git_write_test.py [--rounds 100] [--keep-bad]

Four times git wrote a corrupt loose object for a scene file (Logs/git_corrupt/). This repeats exactly that step,
`git hash-object -w <scene>`, into a throwaway object directory inside the repo (Logs/git_write_test/, ignored by
git; the real object store is not touched), then reads each object back with zlib and compares it with the file.
A corrupt one is kept in Logs/git_write_test/bad/. Also prints the processor's name.
"""
import argparse
import hashlib
import os
import pathlib
import platform
import shutil
import subprocess
import time
import zlib


def clear(folder):
    """Removes the throwaway object folder (git marks its objects read-only, which Windows will not unlink)."""
    if not folder.exists():
        return
    for p in folder.rglob("*"):
        if p.is_file():
            os.chmod(p, 0o666)
    shutil.rmtree(folder)


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--rounds", type=int, default=100)
    ap.add_argument("--stdin", action="store_true", help="feed the file to git through a pipe instead of naming it")
    ap.add_argument("--level", type=int, default=None, help="core.compression for this test (0 = stored, no deflate)")
    ap.add_argument("--copy-to", default=None, help="test copies of the scene files in this folder instead")
    a = ap.parse_args()
    print("processor:", os.environ.get("PROCESSOR_IDENTIFIER", "?"), "|", platform.processor(), "| logical cores", os.cpu_count())
    root = pathlib.Path("Logs") / "git_write_test"
    objs, bad_dir = root / "objects", root / "bad"
    bad_dir.mkdir(parents=True, exist_ok=True)
    files = sorted(pathlib.Path("Assets/Lulu/Scenes").glob("*.unity"))
    env = dict(os.environ, GIT_OBJECT_DIRECTORY=str(objs.resolve()))
    writes = bad = 0
    t0 = time.time()
    for r in range(a.rounds):
        clear(objs)
        objs.mkdir(parents=True)
        for f in files:
            src = str(f)
            if a.copy_to:
                # the same bytes from another folder (another drive): is it where the file lives?
                pathlib.Path(a.copy_to).mkdir(parents=True, exist_ok=True)
                src = str(pathlib.Path(a.copy_to) / f.name)
                if r == 0:
                    shutil.copyfile(str(f), src)
            cmd = ["git"] + (["-c", f"core.compression={a.level}"] if a.level is not None else [])
            if a.stdin:
                # git reads the content from a pipe into its own memory: no memory-mapped file
                with open(src, "rb") as fh:
                    out = subprocess.run(cmd + ["hash-object", "-w", "--stdin"], stdin=fh, capture_output=True, text=True, env=env)
            else:
                out = subprocess.run(cmd + ["hash-object", "-w", "--no-filters", src], capture_output=True, text=True, env=env)
            sha = out.stdout.strip()
            writes += 1
            content = f.read_bytes()
            want = hashlib.sha1(b"blob %d\x00" % len(content) + content).hexdigest()
            obj = objs / sha[:2] / sha[2:]
            problem = None
            if out.returncode != 0 or not sha:
                problem = f"git failed (exit code {out.returncode}): " + out.stderr.strip()
            elif sha != want:
                problem = f"git named it {sha}, the file hashes to {want}"
            else:
                try:
                    text = zlib.decompress(obj.read_bytes())
                    if hashlib.sha1(text).hexdigest() != sha:
                        problem = "inflates, but to different content"
                except zlib.error as e:
                    problem = f"does not inflate: {e}"
            if problem:
                bad += 1
                print(f"round {r}: {f.name}: {problem}")
                if sha and obj.is_file():
                    (bad_dir / f"{int(t0)}_{r}_{sha}").write_bytes(obj.read_bytes())
    clear(objs)
    print(f"{writes} objects written by git in {time.time() - t0:.0f} s; corrupt: {bad}")


if __name__ == "__main__":
    main()
