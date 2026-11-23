"""plant_lily_pad: a small round leaf lying flat on the water (chapter 3).

    bash Tools/cli/blender.sh --python Tools/blender/river/lily_pad.py -- --out Assets/Art/Generated/plant/plant_lily_pad_v1.fbx [--seed N]

One more layer for the river, at the water itself (Docs/art/reference/target_river_4_clear_water.png: the surface
is scattered with pads, and under each one its shadow lies on the bed, which is what tells you how deep and how
clear the water is). 1 m across in the model (scenes scale it from 0.3 to 1.1): a flat disc with one narrow notch
to the middle, the rim a little uneven and turned up by a centimetre or two. Vertex colour: a fresh mid green,
lighter towards the notch, a thin darker rim. Pivot at the centre, on the water.
"""
import math
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb


def main():
    args = lb.args(lambda ap: ap.add_argument("--seed", type=int, default=1))
    lb.reset()
    rnd = random.Random(args.seed)
    segments, rings, radius = 28, 3, 0.5
    notch = rnd.uniform(0.16, 0.30)                       # half-width of the notch, radians
    phase = rnd.uniform(0, math.tau)
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    mid, light, dark = lb.col_bmesh((0.36, 0.66, 0.24)), lb.col_bmesh((0.62, 0.82, 0.30)), lb.col_bmesh((0.14, 0.42, 0.22))
    centre = bm.verts.new((0, 0, 0.012))
    rows = []
    for r in range(1, rings + 1):
        t = r / rings
        row = []
        for s in range(segments + 1):
            a = notch + (math.tau - 2 * notch) * s / segments            # the disc, less the notch
            rr = radius * t * (1.0 + 0.05 * math.sin(a * 3 + phase) * t + 0.025 * math.sin(a * 7 + phase * 2) * t)
            z = 0.012 + 0.02 * t ** 4 + 0.008 * t * math.sin(a * 4 + phase)
            row.append((bm.verts.new((math.cos(a) * rr, math.sin(a) * rr, z)), t, a))
        rows.append(row)

    def colour(t, a):
        k = 0.5 + 0.5 * math.cos(a)                                      # 1 beside the notch
        c = [mid[i] + (light[i] - mid[i]) * (0.25 + 0.5 * k) * (1 - t * 0.5) for i in range(4)]
        if t > 0.95:
            c = [c[i] + (dark[i] - c[i]) * 0.55 for i in range(4)]
        return tuple(c)

    for s in range(segments):
        f = bm.faces.new((centre, rows[0][s][0], rows[0][s + 1][0]))
        for loop, (t, a) in zip(f.loops, ((0.0, 0.0), rows[0][s][1:], rows[0][s + 1][1:])):
            loop[layer] = colour(t, a)
        for r in range(rings - 1):
            quad = (rows[r][s], rows[r + 1][s], rows[r + 1][s + 1], rows[r][s + 1])
            f = bm.faces.new([q[0] for q in quad])
            for loop, q in zip(f.loops, quad):
                loop[layer] = colour(q[1], q[2])
    ob = lb.new_object("plant_lily_pad", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=True)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
