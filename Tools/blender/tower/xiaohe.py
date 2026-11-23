"""char_xiaohe: the girl who appears on the stair (chapter 5; narrative B07: about ten years old, old clothes,
made of the fireflies' light, dim and blurred).

    bash Tools/cli/blender.sh --python Tools/blender/tower/xiaohe.py -- --out Assets/Art/Generated/char/char_xiaohe_v1.fbx

1.25 m tall: a head taller than Lulu (1.1 m) is too much, she is a child too, a little bigger than him. Only a
silhouette is modelled: a round head with a short bob, a loose dress to the knee, thin legs, small shoes, her left
arm hanging. No face and no right arm: the game draws her eyes and the hand she holds out as points of light,
because they move. The game shows her in additive warm light, not shaded, so the shape is everything: it must
read as "a girl in a dress" from the side at ten metres.

Vertex colour: white (the game tints her). Pivot between the feet, facing -Y (Unity +Z).
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
from mathutils import Matrix, Vector
import lulu_bl as lb


def lathe(bm, profile, segments=14, centre=(0.0, 0.0), squash=1.0):
    """Revolves (radius, height) pairs round the vertical axis; `squash` flattens it front to back."""
    rows = []
    for r, z in profile:
        rows.append([bm.verts.new((centre[0] + math.cos(i / segments * math.tau) * r,
                                   centre[1] + math.sin(i / segments * math.tau) * r * squash, z)) for i in range(segments)])
    for k in range(len(rows) - 1):
        for i in range(segments):
            j = (i + 1) % segments
            bm.faces.new((rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]))
    bm.faces.new(list(reversed(rows[0])))
    bm.faces.new(rows[-1])


def limb(bm, a, b, r0, r1, sides=7):
    a, b = Vector(a), Vector(b)
    d = (b - a).normalized()
    u = d.orthogonal().normalized()
    v = d.cross(u)
    lo = [bm.verts.new(a + (u * math.cos(i / sides * math.tau) + v * math.sin(i / sides * math.tau)) * r0) for i in range(sides)]
    hi = [bm.verts.new(b + (u * math.cos(i / sides * math.tau) + v * math.sin(i / sides * math.tau)) * r1) for i in range(sides)]
    for i in range(sides):
        j = (i + 1) % sides
        bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
    bm.faces.new(list(reversed(lo)))
    bm.faces.new(hi)


def main():
    args = lb.args()
    lb.reset()
    bm = bmesh.new()
    # the dress: narrow at the shoulders, a soft waist, flaring to the knee; the hem dips a little at the back
    lathe(bm, [(0.02, 0.98), (0.10, 0.97), (0.125, 0.90), (0.115, 0.78), (0.13, 0.66), (0.19, 0.50), (0.235, 0.40), (0.24, 0.385)], squash=0.78)
    # neck and head; the head is big, a child's
    limb(bm, (0, 0, 0.95), (0, 0, 1.02), 0.035, 0.035)
    lathe(bm, [(0.02, 0.985), (0.09, 1.005), (0.125, 1.06), (0.135, 1.12), (0.125, 1.18), (0.09, 1.225), (0.03, 1.25)], squash=0.95)
    # the bob: a shell round the back and sides of the head, to the jaw, open at the face (-Y)
    hair_rows = []
    seg = 14
    for r, z in [(0.150, 1.035), (0.156, 1.10), (0.150, 1.17), (0.118, 1.235), (0.04, 1.268)]:
        row = []
        for i in range(seg + 1):
            a = math.radians(-35 + 250 * i / seg)                  # from one cheek round the back to the other
            row.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r * 0.98 + 0.012, z)))
        hair_rows.append(row)
    for k in range(len(hair_rows) - 1):
        for i in range(seg):
            bm.faces.new((hair_rows[k][i], hair_rows[k][i + 1], hair_rows[k + 1][i + 1], hair_rows[k + 1][i]))
    # the fringe: a low band across the brow
    fr = [bm.verts.new((x, -0.128 + abs(x) * 0.25, z)) for x in (-0.10, 0.0, 0.10) for z in (1.165, 1.235)]
    bm.faces.new((fr[0], fr[2], fr[3], fr[1]))
    bm.faces.new((fr[2], fr[4], fr[5], fr[3]))
    # legs and shoes
    for sx in (-0.065, 0.065):
        limb(bm, (sx, 0, 0.42), (sx, 0.005, 0.07), 0.038, 0.030)
        lathe(bm, [(0.045, 0.0), (0.05, 0.03), (0.04, 0.075), (0.015, 0.085)], segments=8, centre=(sx, -0.02), squash=1.5)
    # her left arm hangs by her side; a puffed sleeve at the shoulder
    limb(bm, (-0.135, 0.0, 0.93), (-0.175, 0.0, 0.60), 0.034, 0.026)
    lathe(bm, [(0.02, 0.86), (0.06, 0.875), (0.065, 0.915), (0.04, 0.955), (0.01, 0.965)], segments=8, centre=(-0.135, 0.0))
    # and a short sleeve on the right, where the game puts the arm she holds out
    lathe(bm, [(0.02, 0.86), (0.06, 0.875), (0.065, 0.915), (0.04, 0.955), (0.01, 0.965)], segments=8, centre=(0.135, 0.0))

    ob = lb.new_object("char_xiaohe", bm)
    lb.paint(ob, "white")
    import bpy
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    lb.finish(ob, bevel=0.0, smooth=True)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
