"""The open lotus, from Tripo to a project asset (CLAUDE.md §5 step 4). The shared steps are in lotus_prep.py.

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/river/prep_lotus_flower.py -- [--tris 5000] [--cut auto] ...

In:  01_source/generated/assets/plant_lotus_flower/plant_lotus_flower_tripo.glb   (read only: 1.94 M triangles, a
     4K texture whose colours ran to a loud orange-red, Y up, about 1 unit tall with a short stem)
Out: 01_source/generated/assets/plant_lotus_flower/plant_lotus_flower_head.glb     (for the Blender river scene)
     Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx                          (for Unity, later)

What it does (besides lotus_prep.py's cut, weld, decimate, normalise, write):
  * throws Tripo's texture away and paints face-corner colours in "Col", each face one of three colours:
      - inner (the face of a petal that looks into the cup) cream,
      - outer (the back of a petal) coral,
      - heart (inner faces low and near the axis, the yellow seen between the inner petals) soft yellow;
    a face is "inner" when its normal points towards a point on the flower's axis --axis-h head-heights above the
    cut, i.e. dot(normal, towards that point) > --inner-thr;
  * writes how far each corner is from the receptacle, root 0 .. furthest petal tip 1, as a second colour layer
    "Tip" (grey) for a root-to-tip blend in the scene.
Colours are written as they should look on screen (sRGB bytes, color_srgb), like the scene's FLAT_TONES.
Where they are in each file:
  * FBX: colour layers "Col" and "Tip" (corner, sRGB).
  * GLB: glTF custom attributes "_COL" and "_TIP" (the sRGB numbers as plain floats; Blender reads them back as
    POINT-domain FLOAT_COLOR attributes of those names). Not COLOR_0: see lotus_prep.write().
Tripo's mesh is ~190 loose pieces whose seams lie on top of each other: they are welded (--weld) before the
decimation, or every seam opens.
"""
import argparse
import os
import sys

from mathutils import Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lotus_prep as lp  # noqa: E402

ap = argparse.ArgumentParser()
lp.common_args(ap, "plant_lotus_flower", "plant_lotus_flower_tripo.glb", "plant_lotus_flower_head.glb",
               "plant_lotus_flower_v2.fbx", 5000, "triangles to decimate to (3000..5000; at 4000 the petal rims had small notches)")
ap.add_argument("--axis-h", type=float, default=0.9, help="inner/outer: the point the inner faces look at, in head heights above the cut")
ap.add_argument("--inner-thr", type=float, default=0.0, help="inner/outer: dot threshold (up = fewer faces count as inner)")
ap.add_argument("--heart-r", type=float, default=0.16, help="heart: within this fraction of the flower's radius of the axis")
ap.add_argument("--heart-h", type=float, default=0.30, help="heart: and below this fraction of the head's height")
ap.add_argument("--inner", default="1.0,0.95,0.82", help="inner colour, sRGB as on screen")
ap.add_argument("--outer", default="0.96,0.60,0.48", help="outer colour")
ap.add_argument("--heart", default="0.98,0.84,0.36", help="heart colour")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
INNER, OUTER, HEART = lp.rgb(args.inner), lp.rgb(args.outer), lp.rgb(args.heart)


def paint(me, co, H, R, ref):
    look_at = Vector((0, 0, H * args.axis_h))
    cols = []
    counts = {"inner": 0, "outer": 0, "heart": 0}
    for p in me.polygons:
        c = p.center
        towards = (look_at - c).normalized()
        inner = p.normal.dot(towards) > args.inner_thr
        heart = inner and Vector((c.x, c.y)).length < R * args.heart_r and c.z < H * args.heart_h
        kind = "heart" if heart else "inner" if inner else "outer"
        counts[kind] += 1
        colour = HEART if heart else INNER if inner else OUTER
        for _ in p.loop_indices:
            cols.extend(colour)
    lp.log(f"faces: {counts}")
    return [("Col", cols), ("Tip", lp.corner_tips(me, co))]


lp.run(args, "plant_lotus_flower_head", paint)
