"""env_hall_steps: the concentric steps of the sunken concert hall (chapter 4; DECISIONS: a round hall 80 m
across, 15 m deep, its floor 16 m across).

    bash Tools/cli/blender.sh --python Tools/blender/hall/steps.py -- --out Assets/Art/Generated/env/env_hall_steps_v1.fbx

A bowl of one hundred low steps from the floor (radius 8 m) up to the rim (radius 40 m), 15 m higher: each riser
0.15 m, each tread 0.32 m. They are low on purpose: the game walks him on a smooth slope underneath (the collider
stays a slope, so nothing can catch his feet), and every tread lies on or just above that slope, never more than
one riser above it. What the steps are for is to be seen: treads in white, risers in the shadow white, so the bowl
reads as ring upon ring going down, whatever the light.

Only to look at; no collider. Pivot: the centre of the hall floor (the bottom centre), y = 0 at the floor.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb

R_FLOOR, R_RIM, DEPTH = 8.0, 40.0, 15.0


def main():
    def extra(ap):
        ap.add_argument("--steps", type=int, default=100)
        ap.add_argument("--segments", type=int, default=96)
    args = lb.args(extra)
    lb.reset()
    n, seg = args.steps, args.segments
    riser, tread = DEPTH / n, (R_RIM - R_FLOOR) / n
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    white, shade = lb.col_bmesh("white"), lb.col_bmesh("white_shade")
    # every eighth riser a little darker: the eight rings the robots stand on can be counted from across the hall
    deep = tuple(c * 0.86 for c in shade[:3]) + (1.0,)

    def ring(r, z):
        return [bm.verts.new((math.cos(i / seg * math.tau) * r, math.sin(i / seg * math.tau) * r, z)) for i in range(seg)]

    def band(a, b, colour):
        for i in range(seg):
            j = (i + 1) % seg
            f = bm.faces.new((a[i], a[j], b[j], b[i]))
            for loop in f.loops:
                loop[layer] = colour

    prev = ring(R_FLOOR, 0.0)                       # the foot of the first riser, on the hall floor
    for k in range(n):
        r0, r1, top = R_FLOOR + k * tread, R_FLOOR + (k + 1) * tread, (k + 1) * riser
        up = ring(r0, top)
        band(prev, up, deep if k % (n // 8) == 0 else shade)       # the riser, facing the middle of the hall
        out = ring(r1, top)
        band(up, out, white)                                        # the tread
        prev = out
    ob = lb.new_object("env_hall_steps", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    # faces must look up and inwards
    import bpy
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    if ob.data.polygons[1].normal.z < 0:            # polygon 1 is on the first tread: it must face the sky
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.flip_normals()
        bpy.ops.object.mode_set(mode="OBJECT")
    lb.finish(ob, bevel=0.0, smooth=False)
    lb.export(args.out)


if __name__ == "__main__":
    main()
