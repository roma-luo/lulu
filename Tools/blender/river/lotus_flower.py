"""plant_lotus_flower: a lotus blossom on its stem (chapter 3, both banks; the ones that bow when the wind comes).

    bash Tools/cli/blender.sh --python Tools/blender/river/lotus_flower.py -- --out Assets/Art/Generated/plant/plant_lotus_flower_v1.fbx [--bud]

About 2.4 m tall with a flower some 0.9 m across (LULU-river.jpg: they stand taller than Lulu in his boat). Two
rings of broad pointed petals, cream with a blush at the tips and a warmer heart, on a plain green stem. --bud gives
the closed bud. Vertex colour only. The pivot is the foot of the stem.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb
from mathutils import Matrix, Vector


def petal(length, width, curl, open_angle, yaw, base_z, cup=0.18, steps=6):
    """One petal: a pointed leaf shape, cupped across its width, leaning out by open_angle and curling back in."""
    bm = bmesh.new()
    rows = []
    y = z = 0.0
    seg = length / steps
    for k in range(steps + 1):
        t = k / steps
        w = width * math.sin(math.pi * (t * 0.86 + 0.07)) ** 0.8 * (1.0 - 0.25 * t)     # widest below the middle, pointed tip
        # the spine of the petal, walked step by step: it leaves the heart leaning out by open_angle and curls
        # back up towards the tip
        if k > 0:
            ang = open_angle * (1.0 - curl * (t - 0.5 / steps))
            y -= math.sin(ang) * seg
            z += math.cos(ang) * seg
        left = bm.verts.new((-w, y - cup * w, z))
        mid = bm.verts.new((0.0, y, z))
        right = bm.verts.new((w, y - cup * w, z))
        rows.append((left, mid, right))
    for k in range(steps):
        a, b = rows[k], rows[k + 1]
        bm.faces.new((a[0], a[1], b[1], b[0]))
        bm.faces.new((a[1], a[2], b[2], b[1]))
    bmesh.ops.transform(bm, matrix=Matrix.Translation((0, 0, base_z)) @ Matrix.Rotation(yaw, 4, "Z"), verts=bm.verts)
    return bm


def blossom(height, bud):
    parts = []
    rings = [(5, 0.42, 0.20, math.radians(20), 0.15)] if bud else [
        (7, 0.56, 0.25, math.radians(82), 0.75),       # outer ring: laid open, tips curling up
        (6, 0.48, 0.21, math.radians(52), 0.55),       # inner ring: half open
        (4, 0.36, 0.16, math.radians(18), 0.20),       # the heart: nearly closed
    ]
    for ri, (count, length, width, open_angle, curl) in enumerate(rings):
        for i in range(count):
            yaw = (i + 0.5 * ri) / count * math.tau
            bm = petal(length, width, curl, open_angle, yaw, height)
            ob = lb.new_object("petal", bm)
            me = ob.data
            attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
            cream, blush, heart = lb.col("lotus_cream"), lb.col("lotus_blush"), lb.col((1.0, 0.86, 0.6))
            for loop in me.loops:
                co = me.vertices[loop.vertex_index].co
                # how far along the petal, measured from the heart (a petal laid open has its tip low)
                t = max(0.0, min(1.0, math.sqrt(co.x ** 2 + co.y ** 2 + (co.z - height) ** 2) / (length * 0.85)))
                # warm at the base, cream through the body, a blush at the tip
                c = [heart[k] + (cream[k] - heart[k]) * min(1.0, t * 3.0) for k in range(4)]
                c = [c[k] + (blush[k] - c[k]) * max(0.0, t - 0.6) / 0.4 * (0.9 if bud else 0.55) for k in range(4)]
                attr.data[loop.index].color = tuple(c)
            parts.append(ob)
    return parts


def stem(height, radius=0.035, sides=6, steps=8, lean=0.22):
    bm = bmesh.new()
    rows = []
    for k in range(steps + 1):
        t = k / steps
        x = lean * math.sin(t * math.pi * 0.5) * (1 - t)
        r = radius * (1.0 - 0.25 * t)
        rows.append([bm.verts.new((x + math.cos(i / sides * math.tau) * r, math.sin(i / sides * math.tau) * r, height * t - 0.02)) for i in range(sides)])
    for k in range(steps):
        for i in range(sides):
            n = (i + 1) % sides
            bm.faces.new((rows[k][i], rows[k][n], rows[k + 1][n], rows[k + 1][i]))
    ob = lb.new_object("stem", bm)
    lb.paint_gradient(ob, "lotus_dark", "stem")
    return ob


def main():
    args = lb.args(lambda ap: ap.add_argument("--bud", action="store_true"))
    lb.reset()
    height = 2.0 if args.bud else 2.3
    parts = blossom(height, args.bud) + [stem(height)]
    for p in parts:
        lb.finish(p, smooth=True)
    ob = lb.join(parts, "plant_lotus_bud" if args.bud else "plant_lotus_flower")
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
