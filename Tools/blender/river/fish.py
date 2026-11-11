"""prop_fish: the small fish that leaps where the "Leaping Fish" sound is (chapter 3).

    bash Tools/cli/blender.sh --python Tools/blender/river/fish.py -- --out Assets/Art/Generated/prop/prop_fish_v1.fbx

0.38 m long: as long as Lulu's forearm (he is 1.1 m), big enough to be seen from the boat four metres away. A
plump spindle of a body, a forked tail, one back fin, two small side fins: a silhouette, no scales, no eye.
Vertex colour: a pale silver-blue back fading to a cream belly, the fins a soft blush. Not orange: that colour
is kept for the fireflies and the memories (STYLE §4).

Its nose points along -Y here (Unity +Z), its back is up, and the pivot is the middle of its body: the game
throws it in an arc and turns it nose-first along the arc.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


def main():
    args = lb.args()
    lb.reset()
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    back, belly, fin = lb.col_bmesh((0.70, 0.80, 0.90)), lb.col_bmesh("lotus_cream"), lb.col_bmesh("lotus_blush")

    # the body: rings along the length (nose at y = -0.19, tail root at y = +0.13), taller than it is wide
    length = [(-0.19, 0.004), (-0.15, 0.030), (-0.08, 0.052), (0.0, 0.058), (0.07, 0.044), (0.11, 0.026), (0.13, 0.014)]
    seg = 10
    rows = []
    for y, r in length:
        row = []
        for i in range(seg):
            a = i / seg * math.tau
            x, z = math.cos(a) * r * 0.62, math.sin(a) * r
            row.append((bm.verts.new((x, y, z)), 0.5 + 0.5 * math.sin(a)))       # 1 on the back, 0 on the belly
        rows.append(row)
    for k in range(len(rows) - 1):
        for i in range(seg):
            j = (i + 1) % seg
            quad = [rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]]
            f = bm.faces.new([q[0] for q in quad])
            for loop, (_, up) in zip(f.loops, quad):
                loop[layer] = mix(belly, back, up)

    def flat(points, colour):
        """A fin: a flat polygon, seen from both sides (the material does not cull)."""
        f = bm.faces.new([bm.verts.new(p) for p in points])
        for loop in f.loops:
            loop[layer] = colour

    flat([(0, 0.12, 0.0), (0, 0.20, 0.075), (0, 0.165, 0.0), (0, 0.20, -0.075)], fin)          # the forked tail
    flat([(0, -0.06, 0.05), (0, 0.0, 0.10), (0, 0.06, 0.045)], fin)                             # the back fin
    for s in (-1, 1):
        flat([(s * 0.03, -0.07, -0.02), (s * 0.085, -0.02, -0.05), (s * 0.03, -0.02, -0.03)], fin)   # side fins

    ob = lb.new_object("prop_fish", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=True)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
