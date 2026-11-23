"""prop_oar: one of the boat's two oars (chapter 3; LULU-river.jpg shows them out on either side).

    bash Tools/cli/blender.sh --python Tools/blender/river/oar.py -- --out Assets/Art/Generated/prop/prop_oar_v1.fbx

2.1 m long for a 3 m boat: a square-ish shaft and a flat blade, in the gunwale's lighter wood, the blade's tip a
shade darker as if wet. Vertex colour only.

Unlike the other assets the pivot is not at the bottom: it is where the oar rests on the gunwale, because the
game turns it about that point. The blade points along -Y here (Unity's +Z) and stands on edge; the handle is the
short end behind the pivot.
"""
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb
from mathutils import Vector

OUT, IN = 1.6, 0.5            # metres outboard of the pivot (to the blade's tip) and inboard (the handle)
BLADE = 0.55                  # the blade's length


def box(name, size, at, colour):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(at)
    ob = lb.new_object(name, bm)
    lb.paint(ob, colour)
    return ob


def main():
    args = lb.args()
    lb.reset()
    wood = tuple(min(1.0, c * 1.12) for c in lb.PALETTE["boat_wood"])
    wet = tuple(c * 0.8 for c in lb.PALETTE["boat_wood"])
    shaft_len = IN + OUT - BLADE + 0.05
    parts = [
        box("shaft", (0.05, shaft_len, 0.05), (0, IN - shaft_len * 0.5, 0), wood),
        box("blade", (0.03, BLADE * 0.6, 0.17), (0, -(OUT - BLADE) - BLADE * 0.3, 0), wood),
        box("blade_tip", (0.031, BLADE * 0.4, 0.17), (0, -OUT + BLADE * 0.2, 0), wet),      # as wide as the blade: wider, it read as an arrowhead
    ]
    for p in parts:
        lb.finish(p, bevel=0.01, smooth=False)
    lb.join(parts, "prop_oar")
    lb.export(args.out)


if __name__ == "__main__":
    main()
