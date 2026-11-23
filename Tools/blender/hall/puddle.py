"""env_puddle: a sheet of shallow water lying on the white disc (chapter 4; LULU-tower.jpg: the disc is white
stone with pale blue water standing on it in long irregular pools that hold the sky).

    bash Tools/cli/blender.sh --python Tools/blender/hall/puddle.py -- --out Assets/Art/Generated/env/env_puddle_v1.fbx

A flat patch about 10 m long and 5 m wide, 1 cm above the ground, its edge a slow irregular curve (three or four
lobes, never a circle). Vertex colour: sky blue in the middle, paling to almost the white of the stone at the
edge, so it sits on the disc without an outline. Scenes stretch and turn it; pivot at its centre, on the ground.

--seed N gives another outline.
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
    seg = 40
    lobes = [(rnd.choice([2, 3, 4]), rnd.uniform(0.12, 0.26), rnd.uniform(0, math.tau)) for _ in range(3)]
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    # deeper than it looks right in the preview: under the noon sun on the disc the first, paler blue burnt out
    # to white and only one pool in ten could be seen (run m3q)
    water, pale = lb.col_bmesh((0.54, 0.74, 0.92)), lb.col_bmesh((0.84, 0.91, 0.97))

    def radius(a):
        return 1.0 + sum(amp * math.sin(a * n + ph) for n, amp, ph in lobes)

    def ring(scale, z):
        return [bm.verts.new((math.cos(i / seg * math.tau) * radius(i / seg * math.tau) * 5.0 * scale,
                              math.sin(i / seg * math.tau) * radius(i / seg * math.tau) * 2.5 * scale, z)) for i in range(seg)]

    centre = bm.verts.new((0, 0, 0.01))
    inner, outer = ring(0.72, 0.01), ring(1.0, 0.01)
    for i in range(seg):
        j = (i + 1) % seg
        f = bm.faces.new((centre, inner[i], inner[j]))
        for loop in f.loops:
            loop[layer] = water
        f = bm.faces.new((inner[i], outer[i], outer[j], inner[j]))
        for loop in f.loops:
            loop[layer] = pale if loop.vert in outer else water
    ob = lb.new_object("env_puddle", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=False)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
