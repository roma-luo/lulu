"""One-off: list the colour layers of a GLB after import, with a few sample values.

    bash Tools/cli/blender.sh --python <abs>/Tools/diag/glb_colours.py -- <glb>
"""
import sys

import bpy

bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=sys.argv[sys.argv.index("--") + 1])
for o in bpy.context.scene.objects:
    if o.type != "MESH":
        continue
    me = o.data
    print("[glb]", o.name, len(me.polygons), "faces; attributes", [(a.name, a.domain, a.data_type) for a in me.attributes])
    for a in me.color_attributes:
        vals = {tuple(round(c, 2) for c in a.data[i].color_srgb) for i in range(0, len(a.data), max(1, len(a.data) // 400))}
        print("[glb] layer", a.name, a.domain, a.data_type, "distinct samples:", sorted(vals)[:8], "...", len(vals))
    for m in me.materials:
        print("[glb] material", m.name, [n.type for n in m.node_tree.nodes])
