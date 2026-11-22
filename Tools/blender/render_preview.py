"""Renders any FBX from three sides so a model can be checked without opening Blender (CLAUDE.md §5).

    bash Tools/cli/blender.sh --python Tools/blender/render_preview.py -- --fbx <file.fbx> [--out Logs/previews] [--size 640]

Writes <name>_front.png, <name>_side.png and <name>_45.png, plus <name>_sheet.png with the three side by side
and a 1.1 m grey figure for scale (Lulu's height). Vertex colours are shown.
"""
import argparse
import math
import pathlib
import sys

import bpy
from mathutils import Vector


def parse():
    ap = argparse.ArgumentParser()
    ap.add_argument("--fbx", required=True)
    ap.add_argument("--out", default="Logs/previews")
    ap.add_argument("--size", type=int, default=640)
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return ap.parse_args(argv)


def import_fbx(path):
    before = set(bpy.data.objects)
    if path.lower().endswith((".glb", ".gltf")):          # (a generated model straight from Tripo, before it is converted)
        bpy.ops.import_scene.gltf(filepath=path)
        return [o for o in bpy.data.objects if o not in before]
    try:
        bpy.ops.import_scene.fbx(filepath=path)
    except Exception as e:  # newer builds also have the native importer
        print(f"[preview] import_scene.fbx failed ({e}); trying wm.fbx_import")
        bpy.ops.wm.fbx_import(filepath=path)
    return [o for o in bpy.data.objects if o not in before]


def bounds(objects):
    pts = [o.matrix_world @ Vector(c) for o in objects if o.type == "MESH" for c in o.bound_box]
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def vertex_colour_material():
    m = bpy.data.materials.new("preview_vertex_colour")
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    vc = nt.nodes.new("ShaderNodeVertexColor")
    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    return m


def main():
    a = parse()
    fbx = pathlib.Path(a.fbx).resolve()
    out = pathlib.Path(a.out).resolve()
    out.mkdir(parents=True, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    objs = import_fbx(str(fbx))
    meshes = [o for o in objs if o.type == "MESH"]
    if not meshes:
        print("[preview] no meshes in " + str(fbx))
        return
    mat = vertex_colour_material()
    for o in meshes:
        if o.data.color_attributes:
            o.data.materials.clear()
            o.data.materials.append(mat)
    lo, hi = bounds(meshes)
    centre = (lo + hi) * 0.5
    extent = max((hi - lo).length, 0.2)
    print(f"[preview] {fbx.name}: {hi.x - lo.x:.2f} x {hi.y - lo.y:.2f} x {hi.z - lo.z:.2f} m, lowest point z = {lo.z:.3f}")

    # a ground plane and a 1.1 m figure for scale, standing beside the model
    bpy.ops.mesh.primitive_plane_add(size=extent * 6, location=(centre.x, centre.y, lo.z))
    plane = bpy.context.object
    pm = bpy.data.materials.new("ground"); pm.use_nodes = True
    next(n for n in pm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.42, 0.44, 0.47, 1)
    plane.data.materials.append(pm)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.14, depth=1.1, location=(hi.x + 0.45, centre.y, lo.z + 0.55))
    figure = bpy.context.object
    fm = bpy.data.materials.new("figure"); fm.use_nodes = True
    next(n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.35, 0.36, 0.4, 1)
    figure.data.materials.append(fm)

    # light: one soft sun and a sky-coloured world, like the game
    world = bpy.data.worlds.new("w"); scene.world = world; world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.72, 0.82, 0.95, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.9
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.0; sun.data.angle = math.radians(8)
    sun.rotation_euler = (math.radians(50), 0, math.radians(35))
    scene.collection.objects.link(sun)

    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 50
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x = scene.render.resolution_y = a.size
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"

    engines = [e for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT", "CYCLES") if e in {i.identifier for i in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}]
    dist = extent * 1.5 + 1.0
    look = centre + Vector((0.25, 0, 0))          # a little towards the scale figure
    # the model's front is -Y (Unity's +Z): "front" looks at it from -Y
    views = {"front": Vector((0, -1, 0.25)), "side": Vector((1, 0, 0.25)), "45": Vector((0.7, -0.7, 0.45))}
    files = []
    for name, d in views.items():
        cam.location = look + d.normalized() * dist
        cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
        path = out / f"{fbx.stem}_{name}.png"
        scene.render.filepath = str(path)
        done = False
        for eng in engines:
            try:
                scene.render.engine = eng
                if eng == "CYCLES":
                    scene.cycles.samples = 24
                bpy.ops.render.render(write_still=True)
                done = True
                break
            except Exception as e:
                print(f"[preview] {eng} failed: {e}")
        if done:
            files.append(path)
            print(f"[preview] wrote {path}")

    # the three side by side
    if len(files) == 3:
        imgs = [bpy.data.images.load(str(f)) for f in files]
        w, h = imgs[0].size
        sheet = bpy.data.images.new("sheet", w * 3, h)
        px = [0.0] * (w * 3 * h * 4)
        for k, im in enumerate(imgs):
            src = list(im.pixels)
            for y in range(h):
                row = src[y * w * 4:(y + 1) * w * 4]
                start = (y * w * 3 + k * w) * 4
                px[start:start + w * 4] = row
        sheet.pixels = px
        sheet.filepath_raw = str(out / f"{fbx.stem}_sheet.png")
        sheet.file_format = "PNG"
        sheet.save()
        print(f"[preview] wrote {sheet.filepath_raw}")


if __name__ == "__main__":
    main()
