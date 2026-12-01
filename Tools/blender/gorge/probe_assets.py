"""One-off: import each FBX the gorge reuses and print what it carries (objects, size, colour attributes, UVs, materials
and their image textures). Run: bash Tools/cli/blender.sh --python Tools/blender/gorge/probe_assets.py"""
import os

import bpy
from mathutils import Vector

REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))
FILES = ["Assets/Art/Generated/plant/plant_lotus_disc_v2.fbx", "Assets/Art/Generated/plant/plant_lotus_disc_pad_v2.fbx",
         "Assets/Art/Generated/plant/plant_lotus_stem_v1.fbx", "Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx",
         "Assets/Art/Generated/plant/plant_lotus_bud_v2.fbx", "Assets/Art/Generated/plant/plant_lotus_seed_head_v1.fbx",
         "Assets/Art/Generated/prop/prop_boat_v1.fbx", "Assets/Art/Generated/prop/prop_oar_v1.fbx",
         "Assets/Art/Incoming/char_lulu_v02.fbx", "Assets/Art/Incoming/char_lulu_v03.fbx", "Assets/Art/Incoming/char_dog_v01.fbx"]
for f in FILES:
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(REPO, f))
    print(f"==== {f}")
    pts = []
    for o in bpy.data.objects:
        line = f"  {o.type} {o.name} parent={o.parent.name if o.parent else None} scale={tuple(round(v, 3) for v in o.scale)}"
        if o.type == "MESH":
            me = o.data
            pts += [o.matrix_world @ Vector(c) for c in o.bound_box]
            line += (f" verts={len(me.vertices)} colours={[a.name + ':' + a.data_type + ':' + a.domain for a in me.color_attributes]}"
                     f" uv={[u.name for u in me.uv_layers]} mats={[m.name if m else None for m in me.materials]}")
        print(line)
    for m in bpy.data.materials:
        imgs = [n.image.name for n in m.node_tree.nodes if n.type == "TEX_IMAGE" and n.image] if m.use_nodes else []
        bsdf = next((n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED"), None) if m.use_nodes else None
        bc = tuple(round(v, 3) for v in bsdf.inputs["Base Color"].default_value) if bsdf else None
        print(f"  material {m.name}: images={imgs} base={bc}")
    if pts:
        lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
        hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
        print(f"  bounds {tuple(round(v, 3) for v in lo)} .. {tuple(round(v, 3) for v in hi)}")
