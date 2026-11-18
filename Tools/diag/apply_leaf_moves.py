"""One-off: put a moves file from Tools/diag/leaf_untangle.py into scene_layers.py's LOOK block (LEAF_MOVE, LEAF_SKIP).

    python Tools/diag/apply_leaf_moves.py <moves.py>
"""
import re
import sys

P = __file__.replace("\\", "/").rsplit("/Tools/", 1)[0] + "/Tools/blender/river/scene_layers.py"
moves = open(sys.argv[1], encoding="utf-8").read()
mv = moves[moves.index("LEAF_MOVE = {"):moves.index("LEAF_SKIP")].rstrip() + "\n"
sk = moves[moves.index("LEAF_SKIP"):].strip()
s = open(P, encoding="utf-8").read()
a = s.index("LEAF_MOVE = {")
# the dict ends at the first line that is just "}" or at "{}" on the same line
if s[a:a + 14].startswith("LEAF_MOVE = {}"):
    b = a + len("LEAF_MOVE = {}")
    tail = s[b:s.index("\n", b)]
else:
    b = s.index("\n}", a) + 2
    tail = ""
comment = "          # {leaf number: (dx, dy, dz, tilt change, heading change)}: from Tools/diag/leaf_untangle.py; see below"
s = s[:a] + mv.rstrip() + s[b:] if not tail else s[:a] + mv.rstrip() + tail + s[s.index("\n", b):]
c = s.index("LEAF_SKIP = [")
d = s.index("]", c) + 1
s = s[:c] + sk + s[d:]
open(P, "w", encoding="utf-8").write(s)
print("applied", sys.argv[1])
