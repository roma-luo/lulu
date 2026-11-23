"""One-off: does EEVEE (Blender 5.2) honour light linking, and how soft is a wide-angle sun's shadow?

    bash Tools/cli/blender.sh --background --python Tools/diag/eevee_light_link_probe.py -- <out.png>

Two ground planes side by side (A left, B right), a small blocker plate over each. Sun 1 (narrow) lights only B through
a receiver collection; sun 2 (wide angle) lights only A. If linking works: A shows a soft shadow, B a hard one, and
neither plane is lit by the other's sun. Prints the mean grey of each half.
"""
import math
import sys

import bpy

out = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
sc.render.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in type(sc.render).bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
sc.render.resolution_x, sc.render.resolution_y = 640, 320
sc.view_settings.view_transform = "Standard"
sc.eevee.use_shadows = True
world = bpy.data.worlds.new("w")
world.use_nodes = True
world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.0
sc.world = world


def plane(name, x, z, size):
    bpy.ops.mesh.primitive_plane_add(size=size, location=(x, 0, z))
    ob = bpy.context.active_object
    ob.name = name
    return ob


A, B = plane("A", -2.2, 0, 4), plane("B", 2.2, 0, 4)
plane("blockA", -2.2, 1.5, 1.2)
plane("blockB", 2.2, 1.5, 1.2)
mat = bpy.data.materials.new("white")
mat.use_nodes = True
for ob in bpy.data.objects:
    ob.data.materials.append(mat)


def sun(name, angle_deg, receivers):
    l = bpy.data.lights.new(name, "SUN")
    l.energy = 3.0
    l.angle = math.radians(angle_deg)
    o = bpy.data.objects.new(name, l)
    sc.collection.objects.link(o)
    o.rotation_euler = (math.radians(45), 0, 0)
    col = bpy.data.collections.new(name + "_recv")
    for r in receivers:
        col.objects.link(r)
    o.light_linking.receiver_collection = col
    return o


sun("hard", 1.5, [B])
sun("soft", 30.0, [A])
cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
sc.collection.objects.link(cam)
cam.location = (0, 0, 14)
cam.data.type = "ORTHO"
cam.data.ortho_scale = 9.0
sc.camera = cam
sc.render.filepath = out
bpy.ops.render.render(write_still=True)
img = bpy.data.images.load(out)
w, h = img.size
px = list(img.pixels)


def mean(x0, x1):
    s, n = 0.0, 0
    for y in range(h // 4, 3 * h // 4):
        for x in range(x0, x1):
            s += px[(y * w + x) * 4]
            n += 1
    return s / n


print(f"[probe] A (soft sun only) mean {mean(0, w // 2):.3f}   B (hard sun only) mean {mean(w // 2, w):.3f}")
for name, x in (("A soft", w // 4), ("B hard", 3 * w // 4)):
    col = [round(px[(y * w + x) * 4], 2) for y in range(0, h, 8)]
    print(f"[probe] column through {name}:", col)
