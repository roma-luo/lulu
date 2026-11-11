"""Counts the statuses in Docs/COVERAGE.md, per chapter and in total.

Usage: python Tools/coverage_stats.py
"""
import collections
import pathlib
import re
import sys

sys.stdout.reconfigure(encoding="utf-8")

ROOT = pathlib.Path(__file__).resolve().parent.parent
STATES = ["已做", "部分", "没做", "不符", "音乐轮"]


def state_of(cell: str) -> str:
    cell = cell.replace("*", "").strip()
    for s in STATES:
        if cell.startswith(s):
            return s
    return "其他"


def main() -> None:
    text = (ROOT / "Docs" / "COVERAGE.md").read_text(encoding="utf-8")
    per = collections.defaultdict(collections.Counter)
    for line in text.splitlines():
        m = re.match(r"\|\s*([G1-5E])-(\d+)\s*\|", line)
        if not m:
            continue
        cells = [c.strip() for c in line.strip().strip("|").split("|")]
        per[m.group(1)][state_of(cells[4])] += 1
    total = collections.Counter()
    print("chapter  " + "  ".join(STATES) + "  其他  total")
    for key in ["G", "1", "2", "3", "4", "5", "E"]:
        c = per[key]
        if key != "G":
            total.update(c)
        print(f"{key:7}  " + "  ".join(f"{c[s]:4}" for s in STATES) + f"  {c['其他']:4}  {sum(c.values()):5}")
    print("▸ total  " + "  ".join(f"{total[s]:4}" for s in STATES) + f"  {total['其他']:4}  {sum(total.values()):5}")


if __name__ == "__main__":
    main()
