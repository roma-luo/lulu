"""The goldfish of the stream (Docs/RIVER_PORT_PLAN.md §11.8, U3), from Tripo to project assets (CLAUDE.md §5 step 4).
Shared steps: lotus_prep.py (import, texture reference, decimate, clean-up, the colour layer, the FBX).

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/river/prep_goldfish.py -- --which a [--tris 2400]
    bash Tools/cli/blender.sh --python <abs>/Tools/blender/river/prep_goldfish.py -- --which c
    (any fish, 11.9) ... prep_goldfish.py -- --src <abs>/fish_koi/fish_koi_a.glb --id river_koi_a [--tris 2400] [--face 180]

In:  01_source/generated/assets/fish_goldfish/fish_goldfish_<a|c>.glb        (read only; Tripo, no PBR)
Out: Assets/Art/Generated/river/river_goldfish_<a|c>_v1.fbx

Roma 2026-11-22: the flat fish on the water "完全是扁平的"; Blender's generated goldfish under the water "好多了"; now into the game.
Steps:
  1. import; weld Tripo's seams (unwelded, the decimation opens every seam);
  2. remember the texture's colour under every face of the full mesh (lotus_prep.TextureReference);
  3. decimate to --tris (the round body and the big tail keep their outline: collapse decimation spends its faces on
     the outline and the fins' curl), drop crumbs, triangulate;
  4. the project's form: which way the head points is found from the shape (the long axis of x / y; on it, the end
     nearer the thickest slice: a goldfish's body sits in its front half, the tail is long and thin, as
     scene_underwater.py does it); the head turned to Blender -Y (= Unity +Z, the front); nose to tail 1 unit (the
     game scales each fish to its length); the origin at the middle of the body's bounding box (a fish stands on
     nothing, it is turned about its middle);
  5. smooth shading (edges sharper than --sharp stay hard); the texture's colour as each corner's colour ("Col", sRGB as
     on screen: the project's models carry their colour as vertex colour, AssetTool); the texture and UVs dropped;
  6. the FBX (and a GLB beside the source for a look, if --out-glb).
"""
import argparse
import math
import os
import sys

import bmesh
import bpy
import numpy as np
from mathutils import Matrix

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lotus_prep as lp  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("--which", default="a", help="a (red, orange and white) or c (white with red patches)")
ap.add_argument("--tris", type=int, default=2400, help="triangles to decimate to (1500..3000)")
ap.add_argument("--sharp", type=float, default=70.0, help="edges sharper than this (degrees) stay hard")
ap.add_argument("--weld", type=float, default=0.0005, help="seams closer than this (GLB units) are welded first")
ap.add_argument("--min-island", type=int, default=3, help="loose pieces with fewer faces than this are dropped")
ap.add_argument("--face", type=float, default=0.0, help="degrees more to turn the fish about its up axis, if the head "
                                                         "found from the shape is wrong (look at the preview)")
ap.add_argument("--lift", type=float, default=0.0, help="colour: lift towards white (0..1) of the texture's colour")
ap.add_argument("--out-fbx", default="")
ap.add_argument("--src", default="", help="(any fish) the GLB; default the goldfish --which picks")
ap.add_argument("--id", default="", help="(any fish) the asset id, e.g. river_koi_a; default river_goldfish_<which>")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

SRC = args.src or os.path.join(lp.ASSETS_SRC, "fish_goldfish", f"fish_goldfish_{args.which}.glb")
NAME = args.id or f"river_goldfish_{args.which}"
OUT = args.out_fbx or os.path.join(lp.REPO, "Assets", "Art", "Generated", "river", f"{NAME}_v1.fbx")

ob = lp.load(SRC)
me = ob.data
# 1. weld
bm = bmesh.new()
bm.from_mesh(me)
o0 = sum(1 for e in bm.edges if e.is_boundary)
bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=args.weld)
lp.log(f"weld {args.weld}: open edges {o0} -> {sum(1 for e in bm.edges if e.is_boundary)}")
bm.to_mesh(me)
bm.free()
me.update()
# 2. the texture under the full mesh
tex = lp.TextureReference(me)
# 3. decimate
me = lp.decimate(ob, args.tris, NAME)
lp.clean(me, args.min_island)

# 4. head, size, origin
co = lp.vertex_array(me)
ext = co.max(axis=0) - co.min(axis=0)
la = 0 if ext[0] > ext[1] else 1
ta = 1 - la
t = (co[:, la] - co[:, la].min()) / max(1e-6, ext[la])
thick = []
for k in range(12):
    m = (t >= k / 12) & (t < (k + 1) / 12)
    thick.append(float(np.ptp(co[m, ta]) + np.ptp(co[m, 2])) if m.any() else 0.0)
kmax = int(np.argmax(thick))
sign = -1.0 if kmax < 6 else 1.0
head = math.atan2(sign if la == 1 else 0.0, sign if la == 0 else 0.0)      # the head's direction, as an angle from +x
lp.log(f"extent {ext[0]:.3f} x {ext[1]:.3f} x {ext[2]:.3f}; long axis {'xy'[la]}; thickest at slice {kmax}/12 "
       f"(body + height: {' '.join(f'{v:.2f}' for v in thick)}); head towards {'-' if sign < 0 else '+'}{'xy'[la]}")
want = -math.pi / 2                                                          # Blender -Y = Unity +Z
rot = Matrix.Rotation(want - head + math.radians(args.face), 4, "Z")
me.transform(rot)
co = lp.vertex_array(me)
centre = (co.max(axis=0) + co.min(axis=0)) * 0.5
me.transform(Matrix.Translation((-centre[0], -centre[1], -centre[2])))
co = lp.vertex_array(me)
length = co[:, 1].max() - co[:, 1].min()
s = 1.0 / max(length, 1e-6)
me.transform(Matrix.Scale(s, 4))
co = lp.vertex_array(me)
lp.log(f"now {co[:, 0].max() - co[:, 0].min():.3f} wide x {co[:, 1].max() - co[:, 1].min():.3f} long x "
       f"{co[:, 2].max() - co[:, 2].min():.3f} high (nose at y {co[:, 1].min():.3f})")

# 5. shading and colour: each corner the texture's colour of the full mesh's face nearest a point a little in from the vertex
#    towards the middle of the face (so a patch's edge follows the faces, not a blend across them)
lp.prepare_layers(me, args.sharp)
# (the texture reference was made in the GLB's own frame: map the decimated, turned, scaled mesh back to it)
inv = (Matrix.Scale(s, 4) @ Matrix.Translation((-centre[0], -centre[1], -centre[2])) @ rot).inverted()
pts = []
for p in me.polygons:
    fc = p.center
    for li in p.loop_indices:
        v = me.vertices[me.loops[li].vertex_index].co
        pts.append(inv @ (v * 0.75 + fc * 0.25))
cols = tex.colours_near(pts)
if args.lift > 0:
    cols = cols + (1.0 - cols) * args.lift
vals = np.concatenate([np.clip(cols, 0.0, 1.0), np.ones((len(cols), 1))], axis=1).ravel().tolist()
lp.finish(ob, me, NAME, [("Col", vals)])
tris = len(me.polygons)

# 6. write
bpy.ops.object.select_all(action="DESELECT")
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
if os.path.exists(OUT + ".meta"):
    raise SystemExit(f"refusing to write over {OUT}: Unity has imported it; raise the version number")
os.makedirs(os.path.dirname(OUT), exist_ok=True)
bpy.ops.export_scene.fbx(
    filepath=OUT, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
    colors_type="SRGB", add_leaf_bones=False, object_types={"MESH"}, path_mode="STRIP")
lp.log(f"wrote {OUT}: {tris} triangles, {os.path.getsize(OUT)} bytes")
