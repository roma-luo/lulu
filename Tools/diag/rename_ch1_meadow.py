"""One-off (2026-11-21, Roma: rename chapter 1): in the narrative, 荒原 -> 草甸 and 绿痕 -> 花路 everywhere
before appendix C, and the A11 line. Run once on the original, then copy it to Docs/source.

    python Tools/diag/rename_ch1_meadow.py "<absolute path to Lulu_Final_Narrative.md>"
"""
import sys

path = sys.argv[1]
text = open(path, encoding="utf-8").read()
mark = "## 附录 C · 对原文的改动"
head, tail = text.split(mark, 1)
a11_old = "- 荒原是 Lulu 走过之后才变绿的，这个魔法只在第一章出现一次。图书馆和河本来就是绿的。"
a11_new = "- 草甸上合着的花是 Lulu 走过之后才开的，这个魔法只在第一章出现一次。花海、图书馆和河的花本来就开着。"
assert a11_old in head
head = head.replace(a11_old, a11_new)
n1, n2 = head.count("荒原"), head.count("绿痕")
head = head.replace("荒原", "草甸").replace("绿痕", "花路")
open(path, "w", encoding="utf-8", newline="").write(head + mark + tail)
print("荒原 -> 草甸:", n1, " 绿痕 -> 花路:", n2)
