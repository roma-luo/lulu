"""plant_cattail: a clump of cattails for the banks of the stream and the river mouth (LULU-river.jpg, LULU-tower.jpg).

    bash Tools/cli/blender.sh --python Tools/blender/river/cattail.py -- --out Assets/Art/Generated/plant/plant_cattail_v1.fbx

About 1.2 m across and 2.2–2.8 m tall: taller than Lulu (1.1 m), so a bank of them frames him. Long blade leaves
that bend outwards, each a single folded strip, and three to five straight stalks with the brown head near the
top. Vertex colour only: deep green at the water, yellow-green at the tips. Pivot at the foot, in the middle of
the clump. Double-sided.

--seed N gives another clump.
"""
import math
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
from mathutils import Vector
import lulu_bl as lb


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


def blade(bm, layer, foot, yaw, length, bend, width, c0, c1, steps=6):
    """A strip that rises and bends outwards along `yaw`, narrowing to a point."""
    out = Vector((math.cos(yaw), math.sin(yaw), 0))
    side = Vector((-math.sin(yaw), math.cos(yaw), 0))
    rows = []
    for k in range(steps + 1):
        t = k / steps
        centre = foot + out * (bend * t * t) + Vector((0, 0, length * (t - 0.18 * bend * t * t)))
        w = width * (1 - t) ** 0.7 * 0.5
        rows.append((bm.verts.new(centre - side * w), bm.verts.new(centre + side * w), t))
    for k in range(steps):
        a, b = rows[k], rows[k + 1]
        f = bm.faces.new((a[0], a[1], b[1], b[0]))
        for loop in f.loops:
            t = a[2] if loop.vert in (a[0], a[1]) else b[2]
            loop[layer] = mix(c0, c1, t)


def prism(bm, layer, base, height, r0, r1, colour, top_colour=None, sides=5):
    top_colour = top_colour or colour
    lo = [bm.verts.new(base + Vector((math.cos(i / sides * math.tau) * r0, math.sin(i / sides * math.tau) * r0, 0))) for i in range(sides)]
    hi = [bm.verts.new(base + Vector((math.cos(i / sides * math.tau) * r1, math.sin(i / sides * math.tau) * r1, height))) for i in range(sides)]
    for i in range(sides):
        n = (i + 1) % sides
        f = bm.faces.new((lo[i], lo[n], hi[n], hi[i]))
        for loop in f.loops:
            loop[layer] = colour if loop.vert in lo else top_colour
    f = bm.faces.new(hi)
    for loop in f.loops:
        loop[layer] = top_colour


def main():
    args = lb.args(lambda ap: ap.add_argument("--seed", type=int, default=1))
    lb.reset()
    rnd = random.Random(args.seed)
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    dark, midc, light = lb.col_bmesh("lotus_dark"), lb.col_bmesh("lotus_mid"), lb.col_bmesh("lotus_light")
    stem, head = lb.col_bmesh("stem"), lb.col_bmesh("cattail")

    for i in range(rnd.randint(9, 12)):
        yaw = i * 2.4 + rnd.uniform(-0.3, 0.3)                      # golden-angle spread: no two blades line up
        foot = Vector((math.cos(yaw) * rnd.uniform(0.02, 0.18), math.sin(yaw) * rnd.uniform(0.02, 0.18), 0))
        blade(bm, layer, foot, yaw, rnd.uniform(1.5, 2.4), rnd.uniform(0.25, 0.7), rnd.uniform(0.07, 0.11),
              mix(dark, midc, rnd.uniform(0.0, 0.5)), mix(midc, light, rnd.uniform(0.4, 1.0)))
    for i in range(rnd.randint(3, 5)):
        yaw = rnd.uniform(0, math.tau)
        foot = Vector((math.cos(yaw) * rnd.uniform(0.0, 0.14), math.sin(yaw) * rnd.uniform(0.0, 0.14), 0))
        h = rnd.uniform(2.0, 2.6)
        prism(bm, layer, foot, h, 0.014, 0.010, stem, midc)                        # the stalk
        prism(bm, layer, foot + Vector((0, 0, h)), 0.26, 0.034, 0.030, head)         # the head
        prism(bm, layer, foot + Vector((0, 0, h + 0.26)), 0.16, 0.006, 0.002, midc)  # the spike above it

    ob = lb.new_object("plant_cattail", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=False)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
