"""The game version of the far scenery (scene_alpine.py MOUNTAIN_LOD='bake' / 'game').

bake: every far mountain (owner id on the terrain's vertices: valley walls, spurs, each peak with its shoulders,
tiles of land) is cut out of the high-detail terrain (with a one-face overlap so the seams don't open), decimated to
its face budget, unwrapped, and gets two baked maps from the high-detail ground: its colour (albedo: rock, snow,
scree, grass, all the patterns) and a tangent-space normal map (the gullies and rock faces). Clouds: each cloud
shell decimated, its lit colour (the sun, the sky and its own fill light, no air) baked into one map.
Everything goes to the bake folder: <name>_albedo.png, <name>_normal.png, <name>_lit.png, far_game.blend (the low
meshes) and budget.txt.

game: the low meshes are loaded back with those maps (scene_alpine builds their materials), and the high-detail
far terrain and the clouds are hidden.
"""
import math
import os
import time

import bpy
import numpy as np

T0 = time.time()


def log(*a):
    print(f"[bake {time.time() - T0:6.1f}s]", *a, flush=True)


def mesh_arrays(ob):
    me = ob.data
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    n = len(me.polygons)
    ls = np.empty(n, np.int32)
    me.polygons.foreach_get("loop_total", ls)
    if not (ls == 4).all():
        raise RuntimeError(f"{ob.name}: not all quads")
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    own = np.empty(len(me.vertices), np.int32)
    me.attributes["own"].data.foreach_get("value", own)
    return co, vi.reshape(-1, 4), own


def build_mesh(name, co, quads, coll):
    used, inv = np.unique(quads.ravel(), return_inverse=True)
    v = co[used]
    q = inv.reshape(-1, 4).astype(np.int32)
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(v))
    me.vertices.foreach_set("co", v.ravel())
    me.loops.add(len(q) * 4)
    me.loops.foreach_set("vertex_index", q.ravel())
    me.polygons.add(len(q))
    me.polygons.foreach_set("loop_start", np.arange(0, len(q) * 4, 4, dtype=np.int32))
    me.update(calc_edges=True)
    me.validate()
    me.shade_smooth()
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob


def decimate(ob, target_tris):
    """collapse decimation to about target_tris triangles; returns (tris before, tris after)"""
    tris0 = sum(len(p.vertices) - 2 for p in ob.data.polygons)
    if tris0 > target_tris:
        mod = ob.modifiers.new("dec", "DECIMATE")
        mod.decimate_type = "COLLAPSE"
        mod.ratio = max(target_tris / tris0, 0.0005)
        mod.use_collapse_triangulate = True
        dg = bpy.context.evaluated_depsgraph_get()
        me2 = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
        ob.modifiers.remove(mod)
        old = ob.data
        ob.data = me2
        bpy.data.meshes.remove(old)
    ob.data.shade_smooth()
    return tris0, sum(len(p.vertices) - 2 for p in ob.data.polygons)


def unwrap_top(ob):
    """a straight top-down projection (the cloud sea: one flat sheet)"""
    me = ob.data
    uvl = me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap")
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    lo, hi = co.min(0), co.max(0)
    sx, sy = max(hi[0] - lo[0], 1e-3), max(hi[1] - lo[1], 1e-3)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    uv = np.stack([(co[vi, 0] - lo[0]) / sx, (co[vi, 1] - lo[1]) / sy], -1).astype(np.float32)
    uvl.data.foreach_set("uv", uv.ravel())


def unwrap(ob):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    try:
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.smart_project(angle_limit=math.radians(70), island_margin=0.004)
        bpy.ops.object.mode_set(mode="OBJECT")
        return "smart"
    except Exception as e:
        log("smart project failed on", ob.name, e, "- top projection")
        try:
            bpy.ops.object.mode_set(mode="OBJECT")
        except Exception:
            pass
        me = ob.data
        uvl = me.uv_layers.new(name="UVMap") if not me.uv_layers else me.uv_layers[0]
        co = np.array([v.co[:] for v in me.vertices])
        lo, hi = co.min(0), co.max(0)
        s = max(hi[0] - lo[0], hi[1] - lo[1], 1e-3)
        for li, l in enumerate(me.loops):
            p = co[l.vertex_index]
            uvl.data[li].uv = ((p[0] - lo[0]) / s, (p[1] - lo[1]) / s)
        return "top"


def bake_into(low, his, img, kind, extrusion, samples, colour_space):
    """bake `kind` ('DIFFUSE' colour, 'NORMAL', 'COMBINED') from the objects `his` onto `low`'s UVs into img"""
    mat = bpy.data.materials.new(low.name + "_bake_" + kind)
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    mat.node_tree.nodes.active = node
    low.data.materials.clear()
    low.data.materials.append(mat)
    img.colorspace_settings.name = colour_space
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for h in his:
        h.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    sc = bpy.context.scene
    sc.cycles.samples = samples
    kw = dict(type=kind, use_selected_to_active=True, cage_extrusion=extrusion, max_ray_distance=extrusion * 3.0,
              margin=6)
    if kind == "DIFFUSE":
        kw["pass_filter"] = {"COLOR"}
    if kind == "COMBINED":
        kw["pass_filter"] = {"DIRECT", "INDIRECT", "EMIT", "DIFFUSE", "GLOSSY", "TRANSMISSION"}
    if kind == "NORMAL":
        kw["normal_space"] = "TANGENT"
    bpy.ops.object.bake(**kw)
    low.data.materials.clear()
    bpy.data.materials.remove(mat)


def new_image(name, size, nonc=False):
    img = bpy.data.images.new(name, size, size, alpha=False, float_buffer=False)
    img.colorspace_settings.name = "Non-Color" if nonc else "sRGB"
    return img


def save_image(img, path):
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
