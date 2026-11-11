"""Changes the status cell (and optionally the "how verified" cell) of rows in Docs/COVERAGE.md.

Usage:
  python Tools/coverage_set.py updates.txt

Each line of the file:  ID | new status text [| new "how verified" text]
Lines starting with # are skipped. Prints what changed and the new totals.
"""
import pathlib
import re
import subprocess
import sys

sys.stdout.reconfigure(encoding="utf-8")
ROOT = pathlib.Path(__file__).resolve().parent.parent


def main() -> int:
    updates = {}
    for raw in pathlib.Path(sys.argv[1]).read_text(encoding="utf-8").splitlines():
        if not raw.strip() or raw.lstrip().startswith("#"):
            continue
        parts = [p.strip() for p in raw.split("|")]
        updates[parts[0]] = parts[1:]
    path = ROOT / "Docs" / "COVERAGE.md"
    lines = path.read_text(encoding="utf-8").split("\n")
    done = set()
    for i, line in enumerate(lines):
        m = re.match(r"\|\s*([G1-5E]-\d+)\s*\|", line)
        if not m or m.group(1) not in updates:
            continue
        cells = line.strip().strip("|").split("|")
        new = updates[m.group(1)]
        cells[4] = " " + new[0] + " "
        if len(new) > 1 and new[1]:
            cells[6] = " " + new[1] + " "
        lines[i] = "|" + "|".join(cells) + "|"
        done.add(m.group(1))
        print(f"{m.group(1)}: {new[0][:60]}")
    missing = set(updates) - done
    if missing:
        print("NOT FOUND: " + ", ".join(sorted(missing)))
    path.write_text("\n".join(lines), encoding="utf-8")
    subprocess.run([sys.executable, str(ROOT / "Tools" / "coverage_stats.py")], check=False)
    return 1 if missing else 0


if __name__ == "__main__":
    sys.exit(main())
