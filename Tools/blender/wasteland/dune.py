"""env_dune: a long dune, for the layers of land that stand behind one another round the wasteland (chapter 1).

    bash Tools/cli/blender.sh --python Tools/blender/wasteland/dune.py -- --out Assets/Art/Generated/env/env_dune_v1.fbx

Docs/art/LOOK_STUDY.md: depth is layers. The wasteland's ground used to end at a straight wall with nothing
beyond it. These are the "beyond": each one a single soft ridge 320 m long, about 70 m through and 22 m high,
its crest a slow S with one higher shoulder, its windward side long and gentle and its lee side shorter and
steeper, as a real dune's is. Set several behind each other, further and bigger, and the air between them
(the shader's aerial perspective) turns them into paler and paler silhouettes.

One smooth surface, no detail: it is only ever seen from hundreds of metres. Vertex colour: sand, a little lighter
along the crest where the light catches. Pivot at the middle of its foot. Its length lies along X, its gentle
side faces -Y (Unity +Z): turn it so that side faces the player.

--seed N gives another crest line.
"""
import math
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb

LENGTH, DEPTH, HEIGHT = 320.0, 70.0, 22.0


def main():
    args = lb.args(lambda ap: ap.add_argument("--seed", type=int, default=1))
    lb.reset()
    rnd = random.Random(args.seed)
    p1, p2 = rnd.uniform(0, math.tau), rnd.uniform(0, math.tau)
    shoulder = rnd.uniform(0.25, 0.75)
    nx, ny = 48, 14
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    sand, crest_c = lb.col_bmesh((0.80, 0.66, 0.46)), lb.col_bmesh((0.90, 0.78, 0.56))

    def crest_height(u):
        # tapering to nothing at both ends, one shoulder higher than the rest, a slow wobble along it
        ends = math.sin(u * math.pi) ** 0.6
        bump = 1.0 + 0.35 * math.exp(-((u - shoulder) / 0.16) ** 2)
        return HEIGHT * ends * bump * (0.8 + 0.12 * math.sin(u * 5.0 + p1))

    def crest_line(u):
        return 9.0 * math.sin(u * 3.4 + p2) + 4.0 * math.sin(u * 7.1 + p1)      # where the crest lies across the depth

    grid = []
    for i in range(nx + 1):
        u = i / nx
        x = (u - 0.5) * LENGTH
        h, c = crest_height(u), crest_line(u)
        row = []
        for j in range(ny + 1):
            v = j / ny                                   # 0 = the foot of the gentle side, 1 = the foot of the lee side
            peak = 0.62                                  # the crest sits past the middle: long windward slope
            if v < peak:
                t = v / peak
                z = h * (math.sin(t * math.pi * 0.5) ** 1.5)
            else:
                t = (v - peak) / (1.0 - peak)
                z = h * (math.cos(t * math.pi * 0.5) ** 0.8)
            y = (v - peak) * DEPTH + c
            near_crest = max(0.0, 1.0 - abs(v - peak) / 0.12)
            row.append((bm.verts.new((x, y, z)), near_crest))
        grid.append(row)
    for i in range(nx):
        for j in range(ny):
            quad = [grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]]
            f = bm.faces.new([q[0] for q in quad])
            for loop, (_, k) in zip(f.loops, quad):
                loop[layer] = tuple(sand[n] + (crest_c[n] - sand[n]) * k for n in range(4))

    ob = lb.new_object("env_dune", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    import bpy
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    if ob.data.polygons[len(ob.data.polygons) // 2].normal.z < 0:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.flip_normals()
        bpy.ops.object.mode_set(mode="OBJECT")
    lb.finish(ob, bevel=0.0, smooth=True)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
