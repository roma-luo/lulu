"""plant_dry_grass: a tuft of dead grass (chapter 1: the wasteland before anything grows again).

    bash Tools/cli/blender.sh --python Tools/blender/wasteland/dry_grass.py -- --out Assets/Art/Generated/plant/plant_dry_grass_v1.fbx

About 0.5 m across and 0.35–0.6 m tall: shin to knee height on Lulu (1.1 m). A dozen thin blades, each a folded
strip, most of them bent over and a few broken, one or two seed stalks standing above. Vertex colour only: dry
straw, darker at the root. Pivot at the foot. Double-sided.

--seed N gives another tuft.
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


def blade(bm, layer, foot, yaw, length, bend, width, c0, c1, steps=4, snap=None):
    """A strip that rises and bends outwards along `yaw`; `snap` (0–1) breaks it there and the rest hangs down."""
    out = Vector((math.cos(yaw), math.sin(yaw), 0))
    side = Vector((-math.sin(yaw), math.cos(yaw), 0))
    rows = []
    centre = foot.copy()
    for k in range(steps + 1):
        t = k / steps
        if k > 0:
            lean = bend * t                                         # leans further the higher it gets
            step = Vector((0, 0, 1)) * math.cos(lean) + out * math.sin(lean)
            if snap is not None and t > snap:
                step = out * 0.6 - Vector((0, 0, 0.8))              # broken: the top hangs
            centre = centre + step * (length / steps)
        w = width * (1 - t) ** 0.6 * 0.5
        rows.append((bm.verts.new(centre - side * w), bm.verts.new(centre + side * w), t))
    for k in range(steps):
        a, b = rows[k], rows[k + 1]
        f = bm.faces.new((a[0], a[1], b[1], b[0]))
        for loop in f.loops:
            t = a[2] if loop.vert in (a[0], a[1]) else b[2]
            loop[layer] = mix(c0, c1, t)


def main():
    def extra(ap):
        ap.add_argument("--seed", type=int, default=1)
        # --green: the same tuft alive, for the stream's banks: deep green at the root, yellow-green at the tips
        ap.add_argument("--green", action="store_true")
    args = lb.args(extra)
    lb.reset()
    rnd = random.Random(args.seed)
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    if args.green:
        root, straw, pale = lb.col_bmesh("lotus_dark"), lb.col_bmesh("lotus_mid"), lb.col_bmesh("lotus_light")
    else:
        root, straw, pale = lb.col_bmesh("dust_dark"), lb.col_bmesh("dry_grass"), lb.col_bmesh((0.80, 0.72, 0.52))

    for i in range(rnd.randint(11, 15)):
        yaw = i * 2.4 + rnd.uniform(-0.4, 0.4)
        foot = Vector((math.cos(yaw) * rnd.uniform(0.0, 0.07), math.sin(yaw) * rnd.uniform(0.0, 0.07), 0))
        blade(bm, layer, foot, yaw, rnd.uniform(0.3, 0.6), rnd.uniform(0.3, 1.1), rnd.uniform(0.018, 0.03),
              mix(root, straw, rnd.uniform(0.2, 0.6)), mix(straw, pale, rnd.uniform(0.0, 1.0)),
              snap=rnd.uniform(0.45, 0.7) if rnd.random() < 0.25 else None)
    for i in range(rnd.randint(1, 2)):                               # seed stalks: straighter, taller, thinner
        yaw = rnd.uniform(0, math.tau)
        blade(bm, layer, Vector((0, 0, 0)), yaw, rnd.uniform(0.6, 0.75), rnd.uniform(0.1, 0.3), 0.012, straw, pale, steps=5)

    ob = lb.new_object("plant_dry_grass", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=False)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
