"""Prints which image feeds which shader input for every material of an FBX (one-off check, 2026-11-20).

    bash Tools/cli/blender.sh --python Tools/diag/fbx_material_links.py -- <file.fbx>
"""
import sys

import bpy

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=path)
for m in bpy.data.materials:
    print("[mat]", m.name)
    for l in m.node_tree.links:
        src = l.from_node
        label = src.image.name if src.type == "TEX_IMAGE" and src.image else src.type
        print(f"[mat]   {label} ({src.type}).{l.from_socket.name} -> {l.to_node.type}.{l.to_socket.name}")
for im in bpy.data.images:
    px = im.pixels[:4 * 64] if im.size[0] else []
    print(f"[img] {im.name} {im.size[0]}x{im.size[1]} channels={im.channels} first px={[round(x, 2) for x in px[:8]]}")
