"""Renders a GLB from four sides into one sheet, to check a generated asset without opening Blender.

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/desert/preview_glb.py -- --glb <file.glb> --out <abs png>
         [--shade tex|col] [--size 512]

Views, left to right: front (from -Y, the model's front = Unity's +Z), side (from +X), 45 degrees from above, top.
--shade tex: the material the GLB brings (Tripo's texture). --shade col: the baked vertex colour (the "Col" colour
attribute, or the glTF custom attribute "_COL", which holds the sRGB numbers as they are). --shade part: the
"_PART" attribute, 0 red, 1 yellow, 2 green, 3 blue (see prep_alpine_assets.py).
The dimensions are printed in the log only (no scale figure: the assets run from 6 cm to 3.5 m).
The four single views are written next to the sheet as <sheet>_front/_side/_45/_top.png.
"""
import argparse
import math
import pathlib
import sys

import bpy
import numpy as np
from mathutils import Vector


def parse():
    ap = argparse.ArgumentParser()
    ap.add_argument("--glb", required=True)
    ap.add_argument("--out", required=True, help="the sheet .png (absolute)")
    ap.add_argument("--shade", default="tex", choices=["tex", "col", "part"])
    ap.add_argument("--size", type=int, default=512)
    return ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])


def col_material(me):
    m = bpy.data.materials.new("preview_col")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.9
    if "_COL" in me.attributes:
        at = nt.nodes.new("ShaderNodeAttribute")
        at.attribute_name = "_COL"
        gam = nt.nodes.new("ShaderNodeGamma")               # the sRGB numbers -> linear, for display
        gam.inputs["Gamma"].default_value = 2.2
        nt.links.new(at.outputs["Color"], gam.inputs["Color"])
        nt.links.new(gam.outputs["Color"], bsdf.inputs["Base Color"])
        return m, "_COL"
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col" if "Col" in me.color_attributes else (me.color_attributes[0].name if me.color_attributes else "")
    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    return m, vc.layer_name


def part_material():
    """_PART 0 petal = red, 1 flower centre = yellow, 2 green (calyx, stem, leaf) = green, 3 = blue."""
    m = bpy.data.materials.new("preview_part")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Roughness"].default_value = 0.9
    at = nt.nodes.new("ShaderNodeAttribute")
    at.attribute_name = "_PART"
    div = nt.nodes.new("ShaderNodeMath")
    div.operation = "DIVIDE"
    div.inputs[1].default_value = 3.0
    ramp = nt.nodes.new("ShaderNodeValToRGB")
    cr = ramp.color_ramp
    cr.interpolation = "CONSTANT"
    cr.elements[0].position, cr.elements[0].color = 0.0, (0.8, 0.05, 0.08, 1)
    cr.elements[1].position, cr.elements[1].color = 0.84, (0.05, 0.1, 0.9, 1)
    e = cr.elements.new(0.17)
    e.color = (0.9, 0.75, 0.05, 1)
    e = cr.elements.new(0.5)
    e.color = (0.1, 0.6, 0.1, 1)
    nt.links.new(at.outputs["Fac"], div.inputs[0])
    nt.links.new(div.outputs[0], ramp.inputs["Fac"])
    nt.links.new(ramp.outputs["Color"], bsdf.inputs["Base Color"])
    return m


def main():
    a = parse()
    out = pathlib.Path(a.out)
    out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    bpy.ops.import_scene.gltf(filepath=a.glb)
    meshes = [o for o in scene.objects if o.type == "MESH"]
    if not meshes:
        raise SystemExit("[preview_glb] no meshes")
    if a.shade == "part":
        for o in meshes:
            o.data.materials.clear()
            o.data.materials.append(part_material())
    if a.shade == "col":
        for o in meshes:
            m, src = col_material(o.data)
            o.data.materials.clear()
            o.data.materials.append(m)
            print(f"[preview_glb] colour from {src!r}")
    pts = np.array([list(o.matrix_world @ Vector(c)) for o in meshes for c in o.bound_box])
    lo, hi = Vector(pts.min(0)), Vector(pts.max(0))
    dims = hi - lo
    tris = sum(len(o.data.polygons) for o in meshes)
    print(f"[preview_glb] {pathlib.Path(a.glb).name}: {dims.x:.3f} x {dims.y:.3f} x {dims.z:.3f} (x y z), "
          f"z {lo.z:.3f}..{hi.z:.3f}, {tris} faces")
    centre = (lo + hi) * 0.5
    radius = max(dims.length / 2, 1e-4)

    # ground disc at the lowest point, a little darker than the sky
    bpy.ops.mesh.primitive_plane_add(size=radius * 60, location=(centre.x, centre.y, lo.z))
    pm = bpy.data.materials.new("ground")
    pm.use_nodes = True
    next(n for n in pm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.30, 0.31, 0.33, 1)
    bpy.context.object.data.materials.append(pm)

    world = bpy.data.worlds.new("w")
    scene.world = world
    world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.62, 0.70, 0.82, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 1.0
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.0
    sun.data.angle = math.radians(10)
    sun.rotation_euler = (math.radians(45), 0, math.radians(30))
    scene.collection.objects.link(sun)

    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 50
    cam.data.clip_start = radius * 0.01
    cam.data.clip_end = radius * 100
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x = scene.render.resolution_y = a.size
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    engines = [e for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES")
               if e in {i.identifier for i in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}]
    half_fov = math.atan(18 / cam.data.lens)
    dist = radius / math.sin(half_fov) * 1.05
    views = [("front", Vector((0, -1, 0.12))), ("side", Vector((1, 0, 0.12))),
             ("45", Vector((0.7, -0.7, 0.8))), ("top", Vector((0.001, -0.02, 1)))]
    tiles = []
    for name, d in views:
        cam.location = centre + d.normalized() * dist
        cam.rotation_euler = (centre - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = out.with_name(out.stem + f"_{name}.png")
        scene.render.filepath = str(path)
        for eng in engines:
            try:
                scene.render.engine = eng
                if eng == "CYCLES":
                    scene.cycles.samples = 24
                bpy.ops.render.render(write_still=True)
                break
            except Exception as e:  # noqa: BLE001
                print(f"[preview_glb] {eng} failed: {e}")
        im = bpy.data.images.load(str(path))
        px = np.empty(a.size * a.size * 4, dtype=np.float32)
        im.pixels.foreach_get(px)
        tiles.append(px.reshape(a.size, a.size, 4))
    sheet = np.concatenate(tiles, axis=1)
    img = bpy.data.images.new("sheet", a.size * len(tiles), a.size)
    img.pixels.foreach_set(sheet.ravel())
    img.filepath_raw = str(out)
    img.file_format = "PNG"
    img.save()
    print(f"[preview_glb] wrote {out}")


main()
