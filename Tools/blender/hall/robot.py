"""char_robot: the one white, smooth, faceless body (narrative 0.2, B09; STYLE §6).

    bash Tools/cli/blender.sh --python Tools/blender/hall/robot.py -- --out Assets/Art/Generated/char/char_robot_v1.fbx

Used for the librarian robot, the two old robots and the several hundred in the concert hall (drawn instanced, so it
is one mesh and light: a few hundred triangles). 1.5 m tall, taller than Lulu (1.1 m) and without anything of his
warmth: an egg of a head with no face, a body like a skittle, arms that hang straight down, two plain legs. White,
with a breath of blue-violet towards the feet so the form reads on the white disc. The pivot is between the feet.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb
from mathutils import Matrix, Vector


def lathe(name, profile, sides=12, at=(0, 0, 0), scale=(1, 1, 1)):
    """Spins a profile [(radius, height), ...] round the vertical axis. Radius 0 at either end closes it."""
    bm = bmesh.new()
    rings = []
    for r, z in profile:
        if r <= 1e-5:
            rings.append([bm.verts.new((0, 0, z))])
        else:
            rings.append([bm.verts.new((math.cos(i / sides * math.tau) * r, math.sin(i / sides * math.tau) * r, z)) for i in range(sides)])
    for a, b in zip(rings, rings[1:]):
        for i in range(sides):
            n = (i + 1) % sides
            if len(a) == 1 and len(b) > 1:
                bm.faces.new((a[0], b[i], b[n]))
            elif len(b) == 1 and len(a) > 1:
                bm.faces.new((a[i], b[0], a[n]))
            elif len(a) > 1 and len(b) > 1:
                bm.faces.new((a[i], b[i], b[n], a[n]))
    for v in bm.verts:
        v.co = Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2])) + Vector(at)
    bmesh.ops.recalc_face_normals(bm, faces=bm.faces)
    return lb.new_object(name, bm)


def main():
    args = lb.args()
    lb.reset()
    parts = []
    # legs: plain tapered posts
    for side in (-1, 1):
        parts.append(lathe("leg", [(0.0, 0.0), (0.055, 0.0), (0.06, 0.03), (0.05, 0.3), (0.065, 0.62), (0.0, 0.66)], sides=8, at=(side * 0.085, 0, 0)))
    # body: a skittle, widest at the hips, narrowing to the neck
    parts.append(lathe("body", [(0.0, 0.56), (0.13, 0.58), (0.17, 0.68), (0.165, 0.86), (0.13, 1.06), (0.115, 1.16), (0.06, 1.22), (0.045, 1.26)], sides=12, scale=(1, 0.82, 1)))
    # arms: they hang straight down, a little away from the body, and end in no hands
    for side in (-1, 1):
        parts.append(lathe("arm", [(0.0, 0.62), (0.03, 0.63), (0.034, 0.8), (0.04, 1.08), (0.045, 1.14), (0.0, 1.17)], sides=8, at=(side * 0.2, 0, 0)))
    # head: an egg, no face
    parts.append(lathe("head", [(0.0, 1.24), (0.07, 1.26), (0.115, 1.33), (0.12, 1.4), (0.095, 1.47), (0.0, 1.5)], sides=12, scale=(1, 0.95, 1)))
    for p in parts:
        lb.paint_gradient(p, "white_shade", "robot_white")
        lb.finish(p, smooth=True)
    lb.join(parts, "char_robot")
    lb.export(args.out)


if __name__ == "__main__":
    main()
