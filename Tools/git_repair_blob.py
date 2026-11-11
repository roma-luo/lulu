"""Repairs one corrupt loose blob in this repository from the file in the working tree.

    python Tools/git_repair_blob.py <sha> [--apply]

`git push` or `git fsck` names a corrupt loose object. If that object is a blob of a file that is still in the
working tree unchanged, the object can be written again from the file. This script:

  1. lists the paths in HEAD whose blob is <sha>;
  2. for each, hashes the working file the way git would (filters applied) and says whether it is the same blob;
  3. with --apply, and only if one of them matches: moves the corrupt object file to Logs/git_corrupt/ (kept, not
     deleted), writes the object again with `git hash-object -w`, and runs `git cat-file -t` on it to check.

Without --apply it changes nothing.
"""
import pathlib
import shutil
import subprocess
import sys


def git(*args):
    return subprocess.run(["git", *args], capture_output=True, text=True, encoding="utf-8", errors="replace")


def main():
    if len(sys.argv) < 2:
        print(__doc__)
        return 2
    sha, apply = sys.argv[1], "--apply" in sys.argv
    tree = git("ls-tree", "-r", "HEAD")
    if tree.returncode != 0:
        print(tree.stderr)
        return 1
    paths = []
    for line in tree.stdout.splitlines():
        meta, _, path = line.partition("\t")
        if sha in meta.split():
            paths.append(path.strip('"'))
    print(f"{sha} is the blob of {len(paths)} path(s) in HEAD:")
    for p in paths:
        print("  ", p)
    good = None
    for p in paths:
        h = git("hash-object", "--path", p, p)
        same = h.stdout.strip() == sha
        print(f"   working file hashes to {h.stdout.strip() or h.stderr.strip()}  ->  {'same blob' if same else 'DIFFERENT'}")
        if same and good is None:
            good = p
    if not apply:
        print("nothing changed (run again with --apply to repair)" if good else "no working file matches: cannot repair from the tree")
        return 0 if good else 1
    if good is None:
        print("no working file matches: nothing done")
        return 1
    obj = pathlib.Path(".git") / "objects" / sha[:2] / sha[2:]
    keep = pathlib.Path("Logs") / "git_corrupt"
    keep.mkdir(parents=True, exist_ok=True)
    if obj.exists():
        shutil.move(str(obj), str(keep / sha))
        print(f"moved the corrupt object to {keep / sha}")
    w = git("hash-object", "-w", "--path", good, good)
    print("wrote", w.stdout.strip() or w.stderr.strip())
    t = git("cat-file", "-t", sha)
    print("check:", t.stdout.strip() or t.stderr.strip())
    return 0 if t.stdout.strip() == "blob" else 1


if __name__ == "__main__":
    sys.exit(main())
