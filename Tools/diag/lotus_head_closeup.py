"""One-off: close-up turntable of the prepared lotus head GLB (flat vertex colour, plus a lit pass), incl. from below.

    bash Tools/cli/blender.sh --python <abs>/Tools/diag/lotus_head_closeup.py -- <glb> <out prefix> [layer]
"""
import math
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:]
glb, out = argv[0], argv[1]
layer = argv[2] if len(argv) > 2 else "Color"
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
bpy.ops.import_scene.gltf(filepath=glb)
ob = [o for o in scene.objects if o.type == "MESH"][0]
me = ob.data
for src, dst in (("_COL", "Color"), ("_TIP", "Tip")):
    # the GLB carries its colours as custom attributes (sRGB numbers, per point): into byte colour layers
    a = me.attributes.get(src)
    if a is None:
        continue
    pts = [0.0] * (len(me.vertices) * 4)
    a.data.foreach_get("color", pts)
    corner = []
    for lp in me.loops:
        corner.extend(pts[lp.vertex_index * 4:lp.vertex_index * 4 + 4])
    me.color_attributes.new(dst, "BYTE_COLOR", "CORNER").data.foreach_set("color_srgb", corner)
m = bpy.data.materials.new("vc")
t = m.node_tree
bsdf = next(n for n in t.nodes if n.type == "BSDF_PRINCIPLED")
vc = t.nodes.new("ShaderNodeVertexColor")
vc.layer_name = layer
t.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
t.links.new(vc.outputs["Color"], bsdf.inputs["Emission Color"])
bsdf.inputs["Emission Strength"].default_value = 0.6
bsdf.inputs["Roughness"].default_value = 1.0
m.use_backface_culling = False
ob.data.materials.clear()
ob.data.materials.append(m)
world = bpy.data.worlds.new("w")
scene.world = world
world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.35, 0.40, 0.42, 1)
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.6
sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
sun.data.energy = 2.5
sun.rotation_euler = (math.radians(40), 0, math.radians(30))
scene.collection.objects.link(sun)
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
cam.data.lens = 50
scene.collection.objects.link(cam)
scene.camera = cam
r = scene.render
r.resolution_x, r.resolution_y = 900, 700
scene.view_settings.view_transform = "Standard"
zs = [v.co.z for v in me.vertices]
target = Vector((0, 0, (min(zs) + max(zs)) * 0.5))
dist = 2.0 * max(1.0, max(zs) - min(zs))
views = {"front": (0, -1, 0.35), "side": (1, 0, 0.2), "top": (0.1, -0.4, 1.0), "below": (0.3, -1, -0.45)}
for name, d in views.items():
    cam.location = target + Vector(d).normalized() * dist
    cam.rotation_euler = (target - cam.location).to_track_quat("-Z", "Y").to_euler()
    r.filepath = f"{out}_{name}.png"
    bpy.ops.render.render(write_still=True)
