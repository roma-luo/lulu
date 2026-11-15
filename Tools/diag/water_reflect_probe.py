"""One-off: which way of getting a reflection onto the flat water works in this Blender's EEVEE.

    bash Tools/cli/blender.sh --background --python Tools/diag/water_reflect_probe.py -- --out <abs dir>

A red cube stands over a plane; the camera looks at the plane in front of the cube. For each case the plane's
pixels below the cube are measured (mean colour) and a PNG is written. A reflection shows as red in the plane.
  glossy_direct     Principled, roughness 0, raytracing on, straight to the output (does EEVEE reflect at all)
  glossy_s2rgb      the same read back through Shader to RGB and given off as emission (what flatten() does)
  planar_direct     as glossy_direct with a planar light probe on the plane
  planar_s2rgb      as glossy_s2rgb with the planar light probe
  window_image      an image (red left half, blue right half) sampled at the Window coordinate: does screen-space
                    texture lookup work (the mirror-camera route)
"""
import os
import sys

import bpy
from mathutils import Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[argv.index("--out") + 1] if "--out" in argv else os.path.abspath("Logs/previews/water/probe")
os.makedirs(OUT, exist_ok=True)


def setup():
    bpy.ops.wm.read_factory_settings(use_empty=True)
    sc = bpy.context.scene
    r = sc.render
    ids = [e.identifier for e in type(r).bl_rna.properties["engine"].enum_items]
    r.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in ids else "BLENDER_EEVEE"
    r.resolution_x, r.resolution_y = 320, 240
    sc.eevee.taa_render_samples = 16
    sc.eevee.use_raytracing = True
    sc.view_settings.view_transform = "Standard"
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs["Color"].default_value = (0.2, 0.6, 0.2, 1)
    sc.world = w
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, 0))
    plane = bpy.context.object
    bpy.ops.mesh.primitive_cube_add(size=2, location=(0, 4, 1.2))
    cube = bpy.context.object
    m = bpy.data.materials.new("red")
    m.use_nodes = True
    b = m.node_tree.nodes["Principled BSDF"]
    b.inputs["Base Color"].default_value = (1, 0, 0, 1)
    b.inputs["Emission Color"].default_value = (1, 0, 0, 1)
    b.inputs["Emission Strength"].default_value = 1.0
    cube.data.materials.append(m)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    sc.collection.objects.link(cam)
    cam.location = (0, -6, 1.5)
    cam.rotation_euler = (Vector((0, 3, 0)) - cam.location).to_track_quat("-Z", "Y").to_euler()
    sc.camera = cam
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sc.collection.objects.link(sun)
    return sc, plane


def plane_mat(plane, s2rgb, window_image=None):
    m = bpy.data.materials.new("plane")
    m.use_nodes = True
    t = m.node_tree
    b = t.nodes["Principled BSDF"]
    out = t.nodes["Material Output"]
    b.inputs["Base Color"].default_value = (0.05, 0.05, 0.05, 1)
    b.inputs["Roughness"].default_value = 0.0
    b.inputs["Metallic"].default_value = 1.0
    if window_image is not None:
        tc = t.nodes.new("ShaderNodeTexCoord")
        tex = t.nodes.new("ShaderNodeTexImage")
        tex.image = window_image
        t.links.new(tc.outputs["Window"], tex.inputs["Vector"])
        em = t.nodes.new("ShaderNodeEmission")
        t.links.new(tex.outputs["Color"], em.inputs["Color"])
        t.links.new(em.outputs[0], out.inputs["Surface"])
    elif s2rgb:
        s = t.nodes.new("ShaderNodeShaderToRGB")
        t.links.new(b.outputs[0], s.inputs[0])
        em = t.nodes.new("ShaderNodeEmission")
        t.links.new(s.outputs["Color"], em.inputs["Color"])
        t.links.new(em.outputs[0], out.inputs["Surface"])
    plane.data.materials.append(m)


def render(sc, name):
    path = os.path.join(OUT, name + ".png")
    sc.render.filepath = path
    bpy.ops.render.render(write_still=True)
    img = bpy.data.images.load(path)
    w, h = img.size
    px = list(img.pixels)
    # the plane in front of the cube: lower-middle of the frame (rows 15%..40% from the bottom, columns 40..60%)
    acc = [0.0, 0.0, 0.0]
    n = 0
    for y in range(int(h * 0.15), int(h * 0.40)):
        for x in range(int(w * 0.40), int(w * 0.60)):
            i = (y * w + x) * 4
            for c in range(3):
                acc[c] += px[i + c]
            n += 1
    mean = [round(a / n, 3) for a in acc]
    # and the left / right quarter for the window test
    def region(x0, x1):
        a = [0.0, 0.0, 0.0]
        k = 0
        for y in range(int(h * 0.1), int(h * 0.3)):
            for x in range(int(w * x0), int(w * x1)):
                i = (y * w + x) * 4
                for c in range(3):
                    a[c] += px[i + c]
                k += 1
        return [round(v / k, 3) for v in a]
    print(f"[probe] {name}: plane below the cube mean rgb {mean}; left {region(0.05, 0.25)} right {region(0.75, 0.95)}")


for name, s2, planar in (("glossy_direct", False, False), ("glossy_s2rgb", True, False),
                         ("planar_direct", False, True), ("planar_s2rgb", True, True)):
    sc, plane = setup()
    plane_mat(plane, s2)
    if planar:
        try:
            bpy.ops.object.lightprobe_add(type="PLANE", location=(0, 0, 0.001))
            bpy.context.object.scale = (20, 20, 1)
        except Exception as e:
            print(f"[probe] {name}: no planar probe: {e}")
    render(sc, name)

# window lookup: an image half red, half blue
sc, plane = setup()
img = bpy.data.images.new("half", 64, 64)
pix = []
for y in range(64):
    for x in range(64):
        pix += [1, 0, 0, 1] if x < 32 else [0, 0, 1, 1]
img.pixels = pix
plane_mat(plane, False, window_image=img)
render(sc, "window_image")
