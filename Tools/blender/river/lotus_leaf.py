"""plant_lotus_leaf: one great lotus leaf on its stem (chapter 3, the roof over the stream).

    bash Tools/cli/blender.sh --python Tools/blender/river/lotus_leaf.py -- --out Assets/Art/Generated/plant/plant_lotus_leaf_v3.fbx [--variant N]

Third version, after Roma's targets (Docs/art/reference/target_river_1_painting.png, _2_giant_leaves.png,
_3_canopy.png). What those leaves have that the second version's smooth dish did not:
  · an edge with character: broad lobes, small scallops between the veins, one deep cleft to the stem and one or
    two torn notches. The silhouette against the light is most of what a leaf is in this scene;
  · veins: a dozen ribs running from the centre to the rim, each a slight ridge and a lighter line, with a pale
    spot where they meet. Seen from underneath with the sun through the leaf they are the drawing on it;
  · a long stem that curves: it leaves the bed at a slant and swings up under the leaf.
About 5 m across on a 5 m stem (RiverLife scales each one). Vertex colour only: yellow-green in the middle,
deeper green towards the rim and in the troughs, lighter along the veins. The pivot is the foot of the stem.
Seen from both sides.

--variant 0..4: five shapes (lobes, how cupped, the cleft, the tears, how the stem leans).
"""
import math
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb

VARIANTS = [
    dict(waves=3, cup=0.20, roll=0.13, cleft=0.34, lean=0.9, seed=0.0, veins=13, tears=1, lobes=0.07),
    dict(waves=4, cup=0.10, roll=0.10, cleft=0.22, lean=1.6, seed=1.7, veins=15, tears=2, lobes=0.10),
    dict(waves=3, cup=0.28, roll=0.17, cleft=0.42, lean=0.5, seed=3.1, veins=12, tears=1, lobes=0.05),
    dict(waves=5, cup=0.05, roll=0.07, cleft=0.28, lean=2.2, seed=4.6, veins=16, tears=3, lobes=0.12),     # nearly flat, very ragged
    dict(waves=2, cup=0.34, roll=0.22, cleft=0.50, lean=1.2, seed=6.0, veins=11, tears=0, lobes=0.04),     # a deep cup, tipped
]


def leaf(v, radius=2.5, height=5.0, segments=96, rings=9):
    rnd = random.Random(int(v["seed"] * 100) + 7)
    tears = [(rnd.uniform(0.4, 5.9), rnd.uniform(0.10, 0.22), rnd.uniform(0.012, 0.03)) for _ in range(v["tears"])]

    def rim(a):
        """How far the edge reaches at angle a, as a fraction of the radius."""
        d = math.atan2(math.sin(a - math.pi), math.cos(a - math.pi))
        r = 1.0 - v["cleft"] * math.exp(-(d * d) / 0.035)                                  # the cleft to the stem
        r += v["lobes"] * math.sin(a * v["waves"] + v["seed"])                              # broad lobes
        r += v["lobes"] * 0.5 * math.sin(a * (v["waves"] * 2 + 1) + v["seed"] * 1.7)
        r -= 0.035 * (0.5 + 0.5 * math.cos(a * v["veins"]))                                 # scallops: the edge dips between the veins
        for at, depth, width in tears:                                                      # torn notches
            t = math.atan2(math.sin(a - at), math.cos(a - at))
            r -= depth * math.exp(-(t * t) / width)
        return r

    bm = bmesh.new()
    centre = bm.verts.new((0, 0, height - v["cup"] * radius))
    ringverts = []
    for r in range(1, rings + 1):
        t = r / rings
        row = []
        for s in range(segments):
            a = s / segments * math.tau
            rr = radius * t * (1.0 + (rim(a) - 1.0) * t * t)             # the edge's shape fades in from the middle
            z = height - v["cup"] * radius * (1 - t * t)
            z += v["roll"] * radius * t * t * math.sin(a * v["waves"] + v["seed"])
            z += 0.035 * radius * t * math.cos(a * (v["waves"] * 2 + 1) + v["seed"] * 2.0)
            z += 0.022 * radius * t * (0.5 + 0.5 * math.cos(a * v["veins"])) ** 6       # the veins stand up as slight ridges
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
    pale = lb.col((0.86, 0.93, 0.50))
    for loop in me.loops:
        co = me.vertices[loop.vertex_index].co
        t = min(1.0, math.hypot(co.x, co.y) / radius)
        a = math.atan2(co.y, co.x)
        trough = 0.5 - 0.5 * math.sin(a * v["waves"] + v["seed"])
        c = [light[i] + (mid[i] - light[i]) * t ** 1.5 for i in range(4)]
        c = [c[i] + (dark[i] - c[i]) * 0.45 * trough * t * t for i in range(4)]
        # the veins: lighter lines from the centre, fading towards the rim; a pale spot where they meet
        vein = (0.5 + 0.5 * math.cos(a * v["veins"])) ** 10 * (1.0 - 0.6 * t) * min(1.0, t * 5.0)
        hub = max(0.0, 1.0 - t * 7.0)
        k = min(1.0, vein * 0.55 + hub * 0.8)
        c = [c[i] + (pale[i] - c[i]) * k for i in range(4)]
        attr.data[loop.index].color = tuple(c)
    return ob


def stem(v, height=5.0, radius=0.075, sides=6, steps=16):
    bm = bmesh.new()
    rows = []
    top = height - v["cup"] * 2.5
    for k in range(steps + 1):
        t = k / steps
        # it leaves the bed at a slant, swings out and comes up under the middle of the leaf: one long curve
        # (0.6 of the variant's lean: the model's origin is under the leaf, not at the stem's foot, and RiverLife
        # plants by the origin; a foot more than about a metre and a half off would wander into the boat's lane)
        x = -0.6 * v["lean"] * (1 - t) ** 1.7 + 0.12 * v["lean"] * math.sin(t * math.pi)
        y = 0.10 * v["lean"] * math.sin(t * math.pi * 2.0 + v["seed"])
        z = top * t - 0.02
        r = radius * (1.15 - 0.45 * t)
        rows.append([bm.verts.new((x + math.cos(i / sides * math.tau) * r, y + math.sin(i / sides * math.tau) * r, z)) for i in range(sides)])
    for k in range(steps):
        for i in range(sides):
            n = (i + 1) % sides
            bm.faces.new((rows[k][i], rows[k][n], rows[k + 1][n], rows[k + 1][i]))
    ob = lb.new_object("stem", bm)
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
