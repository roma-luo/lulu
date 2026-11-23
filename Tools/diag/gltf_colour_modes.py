"""One-off: which glTF export setting keeps the "Col" corner colours (they came back white). Writes to Logs only.

    bash Tools/cli/blender.sh --python <abs>/Tools/diag/gltf_colour_modes.py -- <fbx> <out dir>
"""
import os
import sys

import bpy

fbx, out = sys.argv[sys.argv.index("--") + 1:][:2]


def load():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=fbx)
    ob = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
    return ob


ob = load()
for a in ob.data.color_attributes:
    vals = {tuple(round(c, 2) for c in a.data[i].color_srgb[:3]) for i in range(0, len(a.data), 7)}
    print("[modes] source layer", a.name, a.domain, a.data_type, len(vals), sorted(vals)[:3])
modes = [
    ("material", dict(export_vertex_color="MATERIAL")),
    ("name", dict(export_vertex_color="NAME", export_vertex_color_name="Col")),
    ("active", dict(export_vertex_color="ACTIVE")),
    ("none_all", dict(export_vertex_color="NONE", export_all_vertex_colors=True)),
    ("float", "float"),
    ("tip_first", dict(export_vertex_color="NAME", export_vertex_color_name="Tip")),
    ("hue_test", "hue"),
    ("unused_first", "unused_first"),
    ("underscore", "underscore"),
]
for tag, kw in modes:
    ob = load()
    if kw == "float":
        # convert the layers to float colours first
        me = ob.data
        for a in list(me.color_attributes):
            vals = [0.0] * (len(a.data) * 4)
            a.data.foreach_get("color", vals)
            name = a.name
            me.color_attributes.remove(a)
            b = me.color_attributes.new(name, "FLOAT_COLOR", "CORNER")
            b.data.foreach_set("color", vals)
        me.color_attributes.active_color = me.color_attributes["Col"]
        kw = dict(export_vertex_color="NAME", export_vertex_color_name="Col")
    if kw == "hue":
        # Col replaced by a grey copy of Tip: if this survives, it is the colour values, not the layer
        me = ob.data
        vals = [0.0] * (len(me.color_attributes["Tip"].data) * 4)
        me.color_attributes["Tip"].data.foreach_get("color", vals)
        me.color_attributes["Col"].data.foreach_set("color", vals)
        kw = dict(export_vertex_color="NAME", export_vertex_color_name="Col")
    if kw in ("unused_first", "underscore"):
        me = ob.data
        saved = {}
        for a in list(me.color_attributes):
            vals = [0.0] * (len(a.data) * 4)
            a.data.foreach_get("color_srgb", vals)
            saved[a.name] = vals
            me.color_attributes.remove(a)
        if kw == "unused_first":
            u = me.color_attributes.new("Unused", "BYTE_COLOR", "CORNER")
            u.data.foreach_set("color_srgb", [1.0] * (len(me.loops) * 4))
            for name in ("Col", "Tip"):
                me.color_attributes.new(name, "BYTE_COLOR", "CORNER").data.foreach_set("color_srgb", saved[name])
            me.color_attributes.active_color = me.color_attributes["Unused"]
            kw = dict(export_vertex_color="NAME", export_vertex_color_name="Unused")
        else:
            for name in ("Col", "Tip"):
                a = me.attributes.new("_" + name.upper(), "FLOAT_COLOR", "CORNER")
                a.data.foreach_set("color", saved[name])
            kw = dict(export_vertex_color="NONE", export_attributes=True)
    path = os.path.join(out, f"mode_{tag}.glb")
    bpy.ops.object.select_all(action="SELECT")
    bpy.ops.export_scene.gltf(filepath=path, export_format="GLB", use_selection=True, **kw)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    back = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
    res = []
    for a in back.data.color_attributes:
        vals = {tuple(round(c, 2) for c in a.data[i].color_srgb[:3]) for i in range(0, len(a.data), 7)}
        res.append((a.name, len(vals), sorted(vals)[:2]))
    for a in back.data.attributes:
        if a.name.startswith("_") and a.data_type in ("FLOAT_COLOR", "FLOAT_VECTOR", "FLOAT4", "BYTE_COLOR"):
            n = len(a.data)
            key = "color" if hasattr(a.data[0], "color") else "vector"
            vals = {tuple(round(c, 2) for c in getattr(a.data[i], key)[:3]) for i in range(0, n, 7)}
            res.append((a.name, a.domain, a.data_type, len(vals), sorted(vals)[:2]))
        elif a.name.startswith("_"):
            res.append((a.name, a.domain, a.data_type))
    print("[modes]", tag, res)
