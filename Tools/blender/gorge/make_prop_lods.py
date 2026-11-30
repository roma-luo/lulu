"""Lower-poly copies (LODs) of the gorge's five v2 props, for the frame time at the pool (2026-11-25, GORGE_UNITY §8e).

    bash Tools/cli/blender.sh --python "<abs>/Tools/blender/gorge/make_prop_lods.py" -- [--ids a,b] [--lod1 3500] [--lod2 700]

In:  Assets/Art/Generated/<category>/<id>_v2.fbx (read only: the very mesh the game draws, so the copies line up)
Out: Assets/Art/Generated/<category>/<id>_v2_lod1.fbx, <id>_v2_lod2.fbx (never over an existing file unless --force)

Each copy: the v2 mesh, Decimate (Collapse, triangulated) down to about the asked triangle count; the vertex colour layer
"Col" is kept (Collapse interpolates it); written with export_clean_fbx.py's settings (axis -Z / Y, bake_space_transform,
FBX_SCALE_UNITS, face smoothing, sRGB colours), so Unity reads it in the same frame as the v2. Then read back and its size
compared with the v2's (printed).
"""
import argparse
import os
import sys

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
IDS = {"plant_gorge_shrub_low": "plant", "plant_gorge_shrub_round": "plant", "plant_gorge_cliff_tree": "plant",
       "plant_gorge_reeds": "plant", "env_gorge_river_rock": "env"}

ap = argparse.ArgumentParser()
ap.add_argument("--ids", default=",".join(IDS))
ap.add_argument("--lod1", type=int, default=3500)
ap.add_argument("--lod2", type=int, default=700)
ap.add_argument("--force", action="store_true")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])


def log(*a):
    print("[make_prop_lods]", *a, flush=True)


def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=path)
    obs = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(obs) == 1, f"{len(obs)} meshes in {path}"
    return obs[0]


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def size(ob):
    me = ob.data
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3) @ np.array(ob.matrix_world)[:3, :3].T + np.array(ob.matrix_world)[:3, 3]
    return np.round(co.max(0) - co.min(0), 3).tolist(), np.round((co.max(0) + co.min(0)) / 2, 3).tolist()


for aid in [a for a in args.ids.split(",") if a]:
    cat = IDS[aid]
    src = os.path.join(REPO, "Assets", "Art", "Generated", cat, f"{aid}_v2.fbx")
    ob = load(src)
    t0 = tris(ob)
    s0 = size(ob)
    log(aid, "v2:", t0, "tris, size / centre", s0)
    for lod, target in (("lod1", args.lod1), ("lod2", args.lod2)):
        out = os.path.join(REPO, "Assets", "Art", "Generated", cat, f"{aid}_v2_{lod}.fbx")
        if os.path.exists(out) and not args.force:
            log("exists, skipped:", out)
            continue
        ob = load(src)
        bpy.context.view_layer.objects.active = ob
        ob.select_set(True)
        # the FBX comes in split at every corner seam (normals, colours): weld first, or Collapse cannot get past the seams
        import bmesh
        bm = bmesh.new()
        bm.from_mesh(ob.data)
        nv = len(bm.verts)
        bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-4)
        log(aid, lod, "welded", nv, "->", len(bm.verts), "vertices")
        bm.to_mesh(ob.data)
        bm.free()
        ob.data.update()
        md = ob.modifiers.new("dec", "DECIMATE")
        md.decimate_type = "COLLAPSE"
        md.use_collapse_triangulate = True
        md.ratio = min(1.0, target / max(t0, 1))
        bpy.ops.object.modifier_apply(modifier=md.name)
        bpy.ops.export_scene.fbx(
            filepath=out, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
            axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
            colors_type="SRGB", add_leaf_bones=False, object_types={"MESH"}, path_mode="STRIP")
        back = load(out)
        log(aid, lod, "->", tris(back), "tris (asked", target, "), size / centre", size(back), "colour layers",
            [c.name for c in back.data.color_attributes], "wrote", out)
log("done")
