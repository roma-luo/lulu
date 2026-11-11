"""Opens a .blend read-only and reports how its picture is built, then renders it from its own camera.

    bash Tools/cli/blender.sh "<file.blend>" --python Tools/blender/inspect_blend.py -- --out Logs/previews/<name>

Written to study a reference scene (Roma's lotus_river.blend): what makes its depth. It prints the render
engine and colour management, the world, every light, the camera, the collections with their object counts, the
materials with their main nodes and colours, modifiers and particle/geometry-node systems, and how far from the
camera the objects stand (the depth planes). It then renders the scene's own camera to <out>_camera.png at
1280 px wide. Nothing is saved back to the .blend.
"""
import argparse
import sys
from collections import Counter

import bpy
from mathutils import Vector


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True)
    ap.add_argument("--no-render", action="store_true")
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    a = ap.parse_args(argv)
    sc = bpy.context.scene
    P = lambda *x: print("[inspect]", *x)

    P("file:", bpy.data.filepath)
    P("engine:", sc.render.engine, "| resolution:", sc.render.resolution_x, "x", sc.render.resolution_y)
    vs = sc.view_settings
    P("view transform:", vs.view_transform, "| look:", vs.look, "| exposure:", round(vs.exposure, 3), "| gamma:", round(vs.gamma, 3))
    if sc.render.engine == "BLENDER_EEVEE_NEXT" or sc.render.engine == "BLENDER_EEVEE":
        ee = sc.eevee
        for name in ("use_bloom", "use_gtao", "use_ssr", "use_volumetric_shadows", "volumetric_start", "volumetric_end", "use_raytracing"):
            if hasattr(ee, name):
                P("  eevee", name, "=", getattr(ee, name))

    w = sc.world
    if w:
        P("world:", w.name, "| nodes:", [n.type for n in w.node_tree.nodes] if w.use_nodes else "no nodes")
        if w.use_nodes:
            for n in w.node_tree.nodes:
                for i in n.inputs:
                    if hasattr(i, "default_value") and not i.is_linked:
                        try:
                            v = i.default_value
                            v = [round(c, 3) for c in v] if hasattr(v, "__len__") else round(v, 3)
                            P("   ", n.type, i.name, "=", v)
                        except Exception:
                            pass

    cam = sc.camera
    if cam:
        P("camera:", cam.name, "at", [round(c, 2) for c in cam.matrix_world.translation], "lens", round(cam.data.lens, 1),
          "| dof:", cam.data.dof.use_dof, "focus", round(cam.data.dof.focus_distance, 2), "fstop", round(cam.data.dof.aperture_fstop, 2))
        fwd = cam.matrix_world.to_quaternion() @ Vector((0, 0, -1))
        P("   looks along", [round(c, 2) for c in fwd])

    for o in bpy.data.objects:
        if o.type == "LIGHT":
            l = o.data
            P("light:", o.name, l.type, "energy", round(l.energy, 2), "colour", [round(c, 3) for c in l.color],
              "at", [round(c, 1) for c in o.matrix_world.translation],
              "| angle/size", round(getattr(l, "angle", 0.0), 3), round(getattr(l, "shadow_soft_size", 0.0), 3))

    P("collections:")
    def walk(col, depth=0):
        kinds = Counter(o.type for o in col.objects)
        P("  " * (depth + 1) + col.name, dict(kinds), "(hidden in render)" if col.hide_render else "")
        for c in col.children:
            walk(c, depth + 1)
    walk(sc.collection)

    P("objects:", len(bpy.data.objects), dict(Counter(o.type for o in bpy.data.objects)))
    if cam:
        cp, fwd = cam.matrix_world.translation, cam.matrix_world.to_quaternion() @ Vector((0, 0, -1))
        rows = []
        for o in bpy.data.objects:
            if o.type not in {"MESH", "CURVE", "VOLUME"} or o.hide_render:
                continue
            d = (o.matrix_world.translation - cp).dot(fwd)
            size = max(o.dimensions) if o.dimensions else 0.0
            mats = [s.material.name for s in o.material_slots if s.material]
            mods = [m.type for m in o.modifiers]
            rows.append((d, o.name, round(size, 1), mats[:3], mods, len(o.particle_systems)))
        rows.sort()
        P("depth planes (distance along the camera's view, nearest first):")
        for d, name, size, mats, mods, ps in rows[:80]:
            P(f"   {d:8.1f} m  {name:32s} size {size:6.1f}  mats {mats}  mods {mods}  particles {ps}")
        if len(rows) > 80:
            P("   …", len(rows) - 80, "more")

    P("materials:")
    for m in bpy.data.materials:
        if not m.use_nodes or m.users == 0:
            continue
        types = Counter(n.type for n in m.node_tree.nodes)
        line = [m.name, "blend", getattr(m, "blend_method", "?"), dict(types)]
        for n in m.node_tree.nodes:
            if n.type == "BSDF_PRINCIPLED":
                bc = n.inputs["Base Color"]
                if not bc.is_linked:
                    line.append(("base", [round(c, 3) for c in bc.default_value[:3]]))
                for key in ("Roughness", "Alpha", "Emission Strength", "Transmission Weight", "Subsurface Weight"):
                    if key in n.inputs and not n.inputs[key].is_linked:
                        line.append((key, round(n.inputs[key].default_value, 3)))
            if n.type == "VALTORGB":
                line.append(("ramp", [(round(e.position, 2), [round(c, 2) for c in e.color[:3]]) for e in n.color_ramp.elements]))
            if n.type in {"VOLUME_SCATTER", "PRINCIPLED_VOLUME"}:
                for i in n.inputs:
                    if not i.is_linked and hasattr(i, "default_value"):
                        try:
                            v = i.default_value
                            line.append((n.type + "." + i.name, [round(c, 3) for c in v] if hasattr(v, "__len__") else round(v, 4)))
                        except Exception:
                            pass
        P("  ", *line)

    P("node groups:", [g.name for g in bpy.data.node_groups])
    P("images:", [(i.name, i.size[0], i.size[1]) for i in bpy.data.images])

    if not a.no_render and cam:
        sc.render.resolution_percentage = round(100 * 1280 / max(1, sc.render.resolution_x))
        sc.render.filepath = a.out + "_camera.png"
        sc.render.image_settings.file_format = "PNG"
        if sc.render.engine == "CYCLES":
            sc.cycles.samples = min(sc.cycles.samples, 64)
        bpy.ops.render.render(write_still=True)
        P("rendered", sc.render.filepath)


if __name__ == "__main__":
    main()
