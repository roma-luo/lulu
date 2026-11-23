"""A prepared Tripo asset (<id>_clean.glb from prep_alpine_assets.py) as a Unity FBX (CLAUDE.md section 5, step 4).

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/desert/export_clean_fbx.py -- --id prop_fluffball --category prop

In:  01_source/generated/assets/<id>/<id>_clean.glb
Out: Assets/Art/Generated/<category>/<id>_v<N>.fbx, N the first version with neither the FBX nor its .meta present
     (it never writes over a file that is there).

The GLB's "_COL" (the glTF custom attribute: Tripo's texture colour per corner, the sRGB numbers as plain floats)
becomes the colour layer "Col" (exported as FBX vertex colours, sRGB). The material is a plain one reading "Col"
(no image: the game puts its own shader on). UVs stay. Axes and units as Tools/blender/river/export_river_assets.py:
Blender's +Z up becomes Unity's +Y, 1 unit = 1 m. Then the FBX is read back and its size, centre and colours printed.
"""
import argparse
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
ASSETS_SRC = os.path.abspath(os.path.join(REPO, "..", "..", "01_source", "generated", "assets"))

ap = argparse.ArgumentParser()
ap.add_argument("--id", required=True)
ap.add_argument("--category", required=True)
ap.add_argument("--src", default="", help="the clean GLB's stem in the asset's folder, if not <id> (e.g. prop_fluffball_d)")
ap.add_argument("--out-dir", default="", help="write here instead of Assets/Art/Generated/<category> (a trial to look at)")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])


def log(*a):
    print("[export_clean_fbx]", *a, flush=True)


def stats(me):
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    lo, hi = co.min(0), co.max(0)
    return np.round(hi - lo, 4).tolist(), np.round((hi + lo) / 2, 4).tolist()


src = os.path.join(ASSETS_SRC, args.id, (args.src or args.id) + "_clean.glb")
log("from", src)
out_dir = args.out_dir or os.path.join(REPO, "Assets", "Art", "Generated", args.category)
n = 1
while os.path.exists(os.path.join(out_dir, f"{args.id}_v{n}.fbx")) or os.path.exists(os.path.join(out_dir, f"{args.id}_v{n}.fbx.meta")):
    n += 1
out = os.path.join(out_dir, f"{args.id}_v{n}.fbx")

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=src)
obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
assert len(obs) == 1, f"{len(obs)} meshes in {src}"
ob = obs[0]
ob.name = args.id
me = ob.data
me.name = args.id
a = me.attributes.get("_COL")
assert a is not None, "no _COL in the clean GLB"
vals = np.empty(len(a.data) * 4)
a.data.foreach_get("color", vals)
vals = vals.reshape(-1, 4)
# per corner: POINT -> CORNER through the loops' vertex indices
if a.domain == "POINT":
    vi = np.empty(len(me.loops), dtype=np.int64)
    me.loops.foreach_get("vertex_index", vi)
    vals = vals[vi]
vals[:, 3] = 1.0
me.attributes.remove(a)
col = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
col.data.foreach_set("color_srgb", vals.ravel().tolist())
me.color_attributes.active_color = col
me.color_attributes.render_color_index = me.color_attributes.find("Col")
me.materials.clear()
mat = bpy.data.materials.new(args.id)
mat.use_nodes = True
nt = mat.node_tree
bsdf = next(nd for nd in nt.nodes if nd.type == "BSDF_PRINCIPLED")
vc = nt.nodes.new("ShaderNodeVertexColor")
vc.layer_name = "Col"
nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
bsdf.inputs["Roughness"].default_value = 1.0
me.materials.append(mat)
for m in list(bpy.data.materials):
    if m != mat:
        bpy.data.materials.remove(m)
for im in list(bpy.data.images):
    bpy.data.images.remove(im)
dims, centre = stats(me)
tris = sum(len(p.vertices) - 2 for p in me.polygons)
log(f"{args.id}: {len(me.polygons)} faces, {tris} triangles, {len(me.vertices)} verts; size {dims} m (x, y, z up); "
    f"bounding-box centre {centre}; Col mean {np.round(vals[:, :3].mean(0), 3).tolist()}")

bpy.ops.object.select_all(action="DESELECT")
ob.select_set(True)
bpy.context.view_layer.objects.active = ob
os.makedirs(out_dir, exist_ok=True)
bpy.ops.export_scene.fbx(
    filepath=out, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
    axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
    colors_type="SRGB", add_leaf_bones=False, object_types={"MESH"}, path_mode="STRIP")
log("wrote", out, os.path.getsize(out), "bytes")

# read back
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=out)
back = [o for o in bpy.context.scene.objects if o.type == "MESH"]
assert len(back) == 1, f"read back {len(back)} meshes"
bo = back[0]
bme = bo.data
bme.transform(bo.matrix_world)
bdims, bcentre = stats(bme)
ca = bme.color_attributes
cmean = None
if len(ca):
    c = ca[0]
    cv = np.empty(len(c.data) * 4)
    c.data.foreach_get("color_srgb", cv)
    cmean = np.round(cv.reshape(-1, 4)[:, :3].mean(0), 3).tolist()
log(f"read back: {len(bme.polygons)} faces, size {bdims} m, bounding-box centre {bcentre}, "
    f"colour layers {[x.name for x in ca]}, mean {cmean}, uv layers {len(bme.uv_layers)}")
