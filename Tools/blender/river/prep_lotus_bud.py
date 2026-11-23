"""The lotus bud, from Tripo to a project asset (CLAUDE.md §5 step 4). The shared steps are in lotus_prep.py.

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/river/prep_lotus_bud.py -- [--tris 2000] ...

In:  01_source/generated/assets/plant_lotus_bud/plant_lotus_bud_tripo.glb   (read only: ~196 k triangles, a stem and
     two or three green sepals under the bud; sheet: sheet_b_opening.jpg)
Out: 01_source/generated/assets/plant_lotus_bud/plant_lotus_bud_head.glb   (for the Blender river scene)
     Assets/Art/Generated/plant/plant_lotus_bud_v2.fbx                     (for Unity, later; v1 is the old hand-built one)

Colour (Tripo's texture only divides the faces; it is never the colour):
  * sepal: a face whose texture colour underneath is green (g > r x --green; the stem's teal too) -> sage; then
    --smooth-kinds passes of a majority vote over each face's edge neighbours clean up stray faces;
  * petal: everything else -> from --body (cream) at the root to --tip (coral) at the tip, by the face's distance
    from the base (root 0 .. furthest point 1), smoothstep between --tip-from and --tip-to. A bud is seen from
    outside, so there is no inner/outer split; each face is one flat colour.
Layers: "Col" (the colour), "Tip" (root-to-tip per corner), "Kind" (petal = red, sepal = green), all sRGB as on
screen. In the GLB: custom attributes "_COL", "_TIP", "_KIND" (see lotus_prep.write()).
"""
import argparse
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lotus_prep as lp  # noqa: E402

ap = argparse.ArgumentParser()
lp.common_args(ap, "plant_lotus_bud", "plant_lotus_bud_tripo.glb", "plant_lotus_bud_head.glb",
               "plant_lotus_bud_v2.fbx", 2000, "triangles to decimate to (1500..2500)")
ap.add_argument("--green", type=float, default=1.0, help="sepal: texture green above red x this (up = fewer sepal faces;"
                                                           " the stem's teal counts as sepal too)")
ap.add_argument("--smooth-kinds", type=int, default=2, help="passes of a majority vote over each face's neighbours (cleans stray faces)")
ap.add_argument("--body", default="1.0,0.94,0.80", help="petal colour at the root, sRGB as on screen")
ap.add_argument("--tip", default="0.98,0.70,0.58", help="petal colour at the tip")
ap.add_argument("--sepal", default="0.52,0.66,0.50", help="sepal colour")
ap.add_argument("--tip-from", type=float, default=0.62, help="root-to-tip where the coral begins (0..1)")
ap.add_argument("--tip-to", type=float, default=0.95, help="root-to-tip where it is full")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
BODY, TIP, SEPAL = lp.rgb(args.body), lp.rgb(args.tip), lp.rgb(args.sepal)


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def paint(me, co, H, R, ref):
    dmax = float(np.linalg.norm(co, axis=1).max())
    # (the stub of stem under the sepals, and the cap on it, are sepal-coloured whatever the texture says)
    green = [g > r * args.green or p.center.z < 0.03 * H for p, (r, g, b) in zip(me.polygons, ref)]
    green = lp.majority(me, green, args.smooth_kinds)
    cols, kinds = [], []
    n_sepal = 0
    for p, sepal in zip(me.polygons, green):
        if sepal:
            n_sepal += 1
            colour, kind = SEPAL, (0.0, 1.0, 0.0, 1.0)
        else:
            k = smooth(args.tip_from, args.tip_to, p.center.length / dmax)
            colour = tuple(BODY[i] + (TIP[i] - BODY[i]) * k for i in range(3)) + (1.0,)
            kind = (1.0, 0.0, 0.0, 1.0)
        for _ in p.loop_indices:
            cols.extend(colour)
            kinds.extend(kind)
    lp.log(f"faces: petal {len(me.polygons) - n_sepal}, sepal {n_sepal}")
    return [("Col", cols), ("Tip", lp.corner_tips(me, co)), ("Kind", kinds)]


lp.run(args, "plant_lotus_bud_head", paint, reference=True)
