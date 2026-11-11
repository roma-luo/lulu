"""plant_lotus_leaf: one great lotus leaf on its stem (chapter 3, the roof over the stream; LULU-river.jpg).

    bash Tools/cli/blender.sh --python Tools/blender/river/lotus_leaf.py -- --out Assets/Art/Generated/plant/plant_lotus_leaf_v2.fbx

About 5 m across on a 5 m stem (the leaves are 4–6 m: RiverLife scales each one). A shallow dish whose rim rolls
in three or four broad waves, with a few soft radial folds and no veins: big planes, as STYLE.md asks. Vertex
colour only: yellow-green where the light pools in the middle, deeper green at the rim, the stem in stem green.
The pivot is the foot of the stem. Seen mostly from underneath, so it is double-sided.

--variant 0..2 gives three shapes (wave count, how cupped, where the cleft is) so a roof of them does not repeat.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb

VARIANTS = [
    dict(waves=3, cup=0.20, roll=0.13, cleft=0.22, lean=0.35, seed=0.0),
    dict(waves=4, cup=0.12, roll=0.10, cleft=0.12, lean=0.60, seed=1.7),
    dict(waves=3, cup=0.28, roll=0.17, cleft=0.30, lean=0.20, seed=3.1),
]


def leaf(v, radius=2.5, height=5.0, segments=40, rings=6):
    bm = bmesh.new()
    centre = bm.verts.new((0, 0, height - v["cup"] * radius))
    ringverts = []
    for r in range(1, rings + 1):
        t = r / rings
        row = []
        for s in range(segments):
            a = s / segments * math.tau
            # one soft cleft where the leaf folds towards its stem: it reads in silhouette from below
            d = math.atan2(math.sin(a - math.pi), math.cos(a - math.pi))
            cleft = 1.0 - v["cleft"] * math.exp(-(d * d) / 0.05) * t * t
            rr = radius * t * cleft
            # a dish: low in the middle, the rim rolling in a few broad, slow waves; folds run out from the centre
            z = height - v["cup"] * radius * (1 - t * t)
            z += v["roll"] * radius * t * t * math.sin(a * v["waves"] + v["seed"])
            z += 0.035 * radius * t * math.cos(a * (v["waves"] * 2 + 1) + v["seed"] * 2.0)
            row.append(bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, z)))
        ringverts.append(row)
    for s in range(segments):
        n = (s + 1) % segments
        bm.faces.new((centre, ringverts[0][s], ringverts[0][n]))
        for r in range(rings - 1):
            bm.faces.new((ringverts[r][s], ringverts[r + 1][s], ringverts[r + 1][n], ringverts[r][n]))
    ob = lb.new_object("leaf", bm)
    me = ob.data
    attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    light, mid, dark = lb.col("lotus_light"), lb.col("lotus_mid"), lb.col("lotus_dark")
    for loop in me.loops:
        co = me.vertices[loop.vertex_index].co
        t = min(1.0, math.hypot(co.x, co.y) / radius)
        a = math.atan2(co.y, co.x)
        # middle to rim: light to mid; a darker green in the troughs of the rim, where it turns from the light
        trough = 0.5 - 0.5 * math.sin(a * v["waves"] + v["seed"])
        c = [light[i] + (mid[i] - light[i]) * t ** 1.5 for i in range(4)]
        c = [c[i] + (dark[i] - c[i]) * 0.45 * trough * t * t for i in range(4)]
        attr.data[loop.index].color = tuple(c)
    return ob


def stem(v, height=5.0, radius=0.075, sides=6, steps=10):      # as thick as his arm: in the reference scene the stems are dark strokes, not threads
    bm = bmesh.new()
    rows = []
    top = height - v["cup"] * 2.5
    for k in range(steps + 1):
        t = k / steps
        # it leaves the ground leaning and straightens under the middle of the leaf
        x = -v["lean"] * (1 - t) ** 2
        z = top * t - 0.02
        r = radius * (1.0 - 0.3 * t)
        rows.append([bm.verts.new((x + math.cos(i / sides * math.tau) * r, math.sin(i / sides * math.tau) * r, z)) for i in range(sides)])
    for k in range(steps):
        for i in range(sides):
            n = (i + 1) % sides
            bm.faces.new((rows[k][i], rows[k][n], rows[k + 1][n], rows[k + 1][i]))
    ob = lb.new_object("stem", bm)
    # Deep green at the water, mid green under the leaf. (The first pass made them light, because dark stems in
    # full sun read as a fence of posts. They stand in the roof's shade now, fewer and thicker, and there they
    # are the dark verticals that the lit leaves and water show against.)
    lb.paint_gradient(ob, "lotus_dark", "lotus_mid")
    return ob


def main():
    args = lb.args(lambda ap: ap.add_argument("--variant", type=int, default=0))
    lb.reset()
    v = VARIANTS[args.variant % len(VARIANTS)]
    parts = [leaf(v), stem(v)]
    for p in parts:
        lb.finish(p, bevel=0.0, smooth=True)
    ob = lb.join(parts, "plant_lotus_leaf")
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
