"""plant_water_weed: a clump of weed growing on the bed of the stream; --moss: a flat patch of moss on the bed.

    bash Tools/cli/blender.sh --python Tools/blender/river/water_weed.py -- --out Assets/Art/Generated/plant/plant_water_weed_v1.fbx [--seed N] [--broad] [--moss]

Roma, 2026-11-11: under the clear water he wants "一些隐隐约约的海草" and moss, faint, not busy
(Docs/art/reference/target_river_4_clear_water.png).

The weed: seven to eleven ribbons rising from one root and leaning the same way, as weed does in a current, each
a long tapering blade with a slow S in it. 1 m tall in the model (scenes scale it to the depth of the water, so
the tips stay under the surface). --broad gives fewer, wider, shorter blades with a wavy edge. Vertex colour: a
deep blue-green at the root to a clear yellow-green at the tip, where the light reaches. Seen from both sides.
The current runs towards -Y here (Unity +Z): the blades lean that way.

The moss (--moss): a low lobed patch 1 m across and 3 cm high that lies on the sand, a darker green in the
middle, breaking up into lobes at the rim. Scenes lay hundreds of them, big and small, so the bed is not one
colour.

Pivot at the root, on the bed.
"""
import math
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


def weed(bm, layer, rnd, broad):
    root, tip = lb.col_bmesh((0.06, 0.34, 0.26)), lb.col_bmesh((0.58, 0.80, 0.26))
    blades = rnd.randint(4, 6) if broad else rnd.randint(7, 11)
    for b in range(blades):
        a = rnd.uniform(0, math.tau)
        base = (math.cos(a) * rnd.uniform(0.0, 0.10), math.sin(a) * rnd.uniform(0.0, 0.10))
        height = rnd.uniform(0.5, 0.8) if broad else rnd.uniform(0.55, 1.0)
        width = rnd.uniform(0.07, 0.11) if broad else rnd.uniform(0.022, 0.04)
        lean = rnd.uniform(0.18, 0.45)                    # how far the tip is carried downstream, metres per metre
        splay = rnd.uniform(-0.22, 0.22)
        phase, turn = rnd.uniform(0, math.tau), rnd.uniform(-0.6, 0.6)
        segs = 7
        prev = None
        for s in range(segs + 1):
            t = s / segs
            z = height * t
            x = base[0] + splay * t + 0.05 * math.sin(t * 5.0 + phase) * t
            y = base[1] - lean * height * t * t + 0.04 * math.sin(t * 4.0 + phase * 1.7) * t
            w = width * (math.sin(min(1.0, t * 1.15 + 0.12) * math.pi) ** 0.6 if broad else (1.0 - t) ** 0.7 + 0.08)
            if broad:
                w *= 1.0 + 0.18 * math.sin(t * 16.0 + phase)
            ang = a + turn * t                              # the blade twists a little as it rises
            dx, dy = math.cos(ang) * w, math.sin(ang) * w
            pair = (bm.verts.new((x - dx, y - dy, z)), bm.verts.new((x + dx, y + dy, z)), t)
            if prev:
                f = bm.faces.new((prev[0], prev[1], pair[1], pair[0]))
                for loop, tt in zip(f.loops, (prev[2], prev[2], t, t)):
                    loop[layer] = mix(root, tip, tt ** 1.3)
            prev = pair


def moss(bm, layer, rnd):
    dark, light = lb.col_bmesh((0.16, 0.44, 0.24)), lb.col_bmesh((0.44, 0.66, 0.28))
    segments = 22
    p1, p2 = rnd.uniform(0, math.tau), rnd.uniform(0, math.tau)
    lobes = rnd.randint(3, 5)
    centre = bm.verts.new((0, 0, 0.03))
    ring_mid, ring_out = [], []
    for s in range(segments):
        a = s / segments * math.tau
        r = 0.5 * (0.72 + 0.20 * math.sin(a * lobes + p1) + 0.08 * math.sin(a * (lobes * 2 + 1) + p2))
        ring_mid.append(bm.verts.new((math.cos(a) * r * 0.6, math.sin(a) * r * 0.6, 0.026)))
        ring_out.append(bm.verts.new((math.cos(a) * r, math.sin(a) * r, 0.004)))
    for s in range(segments):
        n = (s + 1) % segments
        f = bm.faces.new((centre, ring_mid[s], ring_mid[n]))
        for loop, c in zip(f.loops, (dark, mix(dark, light, 0.4), mix(dark, light, 0.4))):
            loop[layer] = c
        f = bm.faces.new((ring_mid[s], ring_out[s], ring_out[n], ring_mid[n]))
        for loop, c in zip(f.loops, (mix(dark, light, 0.4), light, light, mix(dark, light, 0.4))):
            loop[layer] = c


def main():
    def extra(ap):
        ap.add_argument("--seed", type=int, default=1)
        ap.add_argument("--broad", action="store_true")
        ap.add_argument("--moss", action="store_true")
    args = lb.args(extra)
    lb.reset()
    rnd = random.Random(args.seed)
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    if args.moss:
        moss(bm, layer, rnd)
    else:
        weed(bm, layer, rnd, args.broad)
    ob = lb.new_object("plant_bed_moss" if args.moss else "plant_water_weed", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=True)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
