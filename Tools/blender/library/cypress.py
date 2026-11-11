"""plant_cypress: a tall dark cypress, for the rows that stand either side of the library (chapter 2).

    bash Tools/cli/blender.sh --python Tools/blender/library/cypress.py -- --out Assets/Art/Generated/plant/plant_cypress_v1.fbx [--seed N]

The library's grounds were closed off by flat green walls, the plainest thing in the game (Docs/shots/keyframes/
NOTES.md pass 8). In their place: rows of cypresses, each a dark upright flame about 10 m high and 2.4 m through
(nine times Lulu's height; scenes scale them from 0.8 to 1.6). Seen against the dawn haze they are a row of dark
shapes with light between them, and the lit doorway stands in the gap (LOOK_STUDY rule 1: dark frames light).

A lumpy tapering body of three overlapping masses, so the outline is broken, on a short trunk. Vertex colour: a
deep blue-green at the foot and inside, a warmer green towards the tip and on the lumps that stick out. Pivot at
the bottom centre.
"""
import math
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
from mathutils import Vector, noise
import lulu_bl as lb

HEIGHT, RADIUS = 10.0, 1.2


def flame(rnd, height, radius, at, lean):
    """One tapering mass: an icosphere drawn up into a flame, lumpy, widest a third of the way up."""
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=3, radius=1.0)
    off = Vector((rnd.uniform(-50, 50), rnd.uniform(-50, 50), rnd.uniform(-50, 50)))
    for v in bm.verts:
        t = v.co.z * 0.5 + 0.5                                   # 0 at the foot, 1 at the tip
        profile = math.sin(min(1.0, t / 0.33) * math.pi * 0.5) if t < 0.33 else (1.0 - (t - 0.33) / 0.67) ** 0.7
        r = radius * max(0.02, profile)
        lump = 1.0 + 0.30 * noise.noise(Vector((v.co.x * 1.6, v.co.y * 1.6, t * 4.5)) + off)
        d = Vector((v.co.x, v.co.y, 0.0))
        if d.length > 1e-6:
            d.normalize()
        flat = math.sqrt(max(0.0, 1.0 - v.co.z * v.co.z))        # the sphere's own radius at this height
        v.co = Vector((d.x * r * flat ** 0.35 * lump + lean[0] * t * height, d.y * r * flat ** 0.35 * lump + lean[1] * t * height, t * height)) + Vector(at)
    return lb.new_object("mass", bm)


def main():
    args = lb.args(lambda ap: ap.add_argument("--seed", type=int, default=1))
    lb.reset()
    rnd = random.Random(args.seed)
    parts = [flame(rnd, HEIGHT - 0.6, RADIUS, (0, 0, 0.6), (rnd.uniform(-0.01, 0.01), rnd.uniform(-0.01, 0.01)))]
    for _ in range(2):                                           # two lesser masses against its sides
        a = rnd.uniform(0, math.tau)
        h = HEIGHT * rnd.uniform(0.45, 0.7)
        parts.append(flame(rnd, h, RADIUS * rnd.uniform(0.6, 0.8), (math.cos(a) * 0.55, math.sin(a) * 0.55, 0.5), (math.cos(a) * 0.02, math.sin(a) * 0.02)))
    dark, mid, tip = lb.col((0.07, 0.22, 0.20)), lb.col((0.16, 0.36, 0.22)), lb.col((0.34, 0.50, 0.24))
    for p in parts:
        me = p.data
        attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
        cx = sum(v.co.x for v in me.vertices) / len(me.vertices)
        cy = sum(v.co.y for v in me.vertices) / len(me.vertices)
        for loop in me.loops:
            co = me.vertices[loop.vertex_index].co
            up = max(0.0, min(1.0, co.z / HEIGHT))
            out = min(1.0, math.hypot(co.x - cx, co.y - cy) / RADIUS)
            t = max(0.0, min(1.0, 0.55 * up + 0.6 * out - 0.1))
            a, b, u = (dark, mid, t * 2) if t < 0.5 else (mid, tip, t * 2 - 1)
            attr.data[loop.index].color = tuple(a[i] + (b[i] - a[i]) * u for i in range(4))
        me.color_attributes.active_color = attr
    # the trunk: short, dark, mostly hidden
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=7, radius1=0.2, radius2=0.14, depth=1.2)
    for v in bm.verts:
        v.co.z += 0.6
    trunk = lb.new_object("trunk", bm)
    lb.paint(trunk, (0.24, 0.18, 0.16))
    parts.append(trunk)
    for p in parts:
        lb.finish(p, smooth=True)
    ob = lb.join(parts, "plant_cypress")
    lb.ground(ob)
    lb.export(args.out)


if __name__ == "__main__":
    main()
