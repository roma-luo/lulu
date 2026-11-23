"""env_river_stone: a water-worn stone for the bed of the stream (chapter 3).

    bash Tools/cli/blender.sh --python Tools/blender/river/river_stone.py -- --out Assets/Art/Generated/env/env_river_stone_v1.fbx [--seed N] [--moss 0..1]

Roma, 2026-11-11: the water is clear, he wants to see the stones under it
(Docs/art/reference/target_river_4_clear_water.png: pale flat-topped stones, a few big planes each, lying on the
bed and here and there standing out of the water, moss on the tops of some). The wasteland's env_rock under water
was a dark blob. This one is made to be seen from above through green water:
  * about 1 m across and 0.45 m high (scenes scale it from 0.1, a pebble, to 2.5, a boulder);
  * a low, wide lump of a few big planes: a flat top, steep sides, shaded flat so every plane keeps its own value;
  * vertex colour: a pale warm grey on the top planes, a cool grey-green on the sides, dark at the foot. With
    --moss, soft green lies over the top planes in patches.
Pivot at the bottom centre; it sits a little into the bed.
"""
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
from mathutils import Vector, noise
import lulu_bl as lb


def main():
    def extra(ap):
        ap.add_argument("--seed", type=int, default=1)
        ap.add_argument("--moss", type=float, default=0.0)
    args = lb.args(extra)
    lb.reset()
    rnd = random.Random(args.seed)
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.5)
    offset = Vector((rnd.uniform(-50, 50), rnd.uniform(-50, 50), rnd.uniform(-50, 50)))
    stretch = Vector((rnd.uniform(0.9, 1.25), rnd.uniform(0.7, 1.0), rnd.uniform(0.55, 0.75)))
    top_cut = rnd.uniform(0.20, 0.27)
    for v in bm.verts:
        n = noise.noise(v.co * 1.6 + offset)
        v.co *= 1.0 + 0.30 * n
        v.co = Vector((v.co.x * stretch.x, v.co.y * stretch.y, v.co.z * stretch.z))
        # worn flat on top (tilted a little), flat underneath
        cut = top_cut + 0.10 * v.co.x + 0.06 * v.co.y
        if v.co.z > cut:
            v.co.z = cut + (v.co.z - cut) * 0.18
        if v.co.z < -0.14:
            v.co.z = -0.14
    ob = lb.new_object("env_river_stone", bm)
    lb.ground(ob)
    me = ob.data
    hi = max(v.co.z for v in me.vertices)
    attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    top, side, foot = lb.col((0.86, 0.86, 0.74)), lb.col((0.52, 0.62, 0.56)), lb.col((0.26, 0.38, 0.36))
    moss_a, moss_b = lb.col((0.46, 0.68, 0.26)), lb.col((0.24, 0.50, 0.24))

    def mix(a, b, t):
        return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))

    for poly in me.polygons:
        up = max(0.0, poly.normal.z)
        h = poly.center.z / hi
        c = mix(foot, side, min(1.0, h * 1.6))
        c = mix(c, top, up ** 1.5)
        # each plane a little off its neighbours, so the stone reads as planes even in flat light
        k = 0.92 + 0.16 * rnd.random()
        c = (min(1.0, c[0] * k), min(1.0, c[1] * k), min(1.0, c[2] * k), 1.0)
        if args.moss > 0 and up > 0.55:
            m = noise.noise(poly.center * 2.4 + offset) * 0.5 + 0.5
            if m < args.moss:
                c = mix(moss_b, moss_a, rnd.random())
        for li in poly.loop_indices:
            attr.data[li].color = c
    me.color_attributes.active_color = attr
    lb.finish(ob, bevel=0.025, smooth=False)
    lb.export(args.out)


if __name__ == "__main__":
    main()
