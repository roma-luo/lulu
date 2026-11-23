"""Checks a rigged character FBX against the asset rules (CLAUDE.md §5) and renders it, without touching Unity.

    bash Tools/cli/blender.sh --python Tools/blender/inspect_character.py -- --fbx <file.fbx> --out <abs folder> [--height 1.1]

Prints (and writes <out>/report.txt): objects and their scale, armature and bone count, every action with its
frame range and how far the root bone travels in it, triangles per mesh, materials and images, the height and
footprint at rest, where the origin sits relative to the feet, and which way the model faces / walks.

Renders into <out>:
  pose_front.png, pose_side.png, pose_45.png, pose_back.png  first frame of the first in-place clip, with a 1.1 m bar
  <clip>_fNN.png                                              side view, 8 frames per clip, camera following the hips
Make sheets afterwards with Tools/contact_sheet.py.

Blender axes: the asset rule "front faces Unity +Z" is Blender -Y (the FBX exporter's default -Z forward, Y up).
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
    ap.add_argument("--out", required=True)
    ap.add_argument("--height", type=float, default=1.1)
    ap.add_argument("--size", type=int, default=720)
    ap.add_argument("--frames", type=int, default=8)
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return ap.parse_args(argv)


LINES = []


def say(s=""):
    print("[inspect] " + s)
    LINES.append(s)


def evaluated_points(meshes):
    dg = bpy.context.evaluated_depsgraph_get()
    pts = []
    for o in meshes:
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        mw = ev.matrix_world
        pts.extend(mw @ v.co for v in me.vertices)
        ev.to_mesh_clear()
    return pts


def box(pts):
    lo = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    hi = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    return lo, hi


def set_action(arm, act):
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = act
    slots = getattr(act, "slots", None)
    if slots and len(slots) and getattr(ad, "action_slot", None) is None:
        try:
            ad.action_slot = slots[0]
        except Exception as e:
            say(f"  (could not set action slot: {e})")


def bone_world(arm, name):
    pb = arm.pose.bones.get(name)
    return arm.matrix_world @ pb.head if pb else None


def find_bone(arm, *keys):
    for b in arm.pose.bones:
        n = b.name.lower()
        if all(k in n for k in keys):
            return b.name
    return None


def main():
    a = parse()
    fbx = pathlib.Path(a.fbx).resolve()
    out = pathlib.Path(a.out).resolve()
    out.mkdir(parents=True, exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    bpy.ops.import_scene.fbx(filepath=str(fbx), use_anim=True)
    objs = list(scene.objects)
    meshes = [o for o in objs if o.type == "MESH"]
    arms = [o for o in objs if o.type == "ARMATURE"]
    say(f"file: {fbx.name} ({fbx.stat().st_size / 1e6:.1f} MB)")
    say(f"scene fps: {scene.render.fps / scene.render.fps_base:.2f}, unit scale {scene.unit_settings.scale_length}")
    say("")
    say("objects:")
    for o in objs:
        say(f"  {o.type:9s} {o.name!r:40s} parent={o.parent.name if o.parent else '-'} loc={tuple(round(x, 4) for x in o.location)} "
            f"rot={tuple(round(math.degrees(x), 1) for x in o.rotation_euler)} scale={tuple(round(x, 4) for x in o.scale)}")

    # meshes, triangles, materials
    say("")
    say("meshes:")
    total = 0
    for o in meshes:
        me = o.data
        me.calc_loop_triangles()
        tris = len(me.loop_triangles)
        total += tris
        mods = [m.type for m in o.modifiers]
        say(f"  {o.name!r}: {len(me.vertices)} verts, {tris} tris, materials={[m.name for m in me.materials if m]}, "
            f"uv={[u.name for u in me.uv_layers]}, colour attrs={[c.name for c in me.color_attributes]}, "
            f"vertex groups={len(o.vertex_groups)}, modifiers={mods}")
    say(f"  total triangles: {total}")
    say("")
    say("materials and images:")
    for m in bpy.data.materials:
        texs = []
        if m.use_nodes:
            for n in m.node_tree.nodes:
                if n.type == "TEX_IMAGE" and n.image:
                    socket = next((l.to_socket.name for l in m.node_tree.links if l.from_node == n), "?")
                    texs.append(f"{n.image.name}->{socket}")
        say(f"  {m.name!r}: {texs}")
    for im in bpy.data.images:
        say(f"  image {im.name!r}: {im.size[0]}x{im.size[1]} packed={im.packed_file is not None} path={im.filepath!r}")

    if not arms:
        say("NO ARMATURE")
    arm = arms[0] if arms else None
    if arm:
        bones = arm.data.bones
        say("")
        say(f"armature {arm.name!r}: {len(bones)} bones")
        say("  " + ", ".join(b.name for b in bones))
        deform = [b.name for b in bones if b.use_deform]
        say(f"  deforming bones: {len(deform)}")
        used = set()
        for o in meshes:
            for vg in o.vertex_groups:
                used.add(vg.name)
        say(f"  bones with skin weights (vertex groups): {len(used & set(b.name for b in bones))}")

    # rest height first: the clip speeds are scaled to the game height with it
    if arm:
        arm.data.pose_position = "REST"
        bpy.context.view_layer.update()
    _lo, _hi = box(evaluated_points(meshes))
    hi_z_rest = _hi.z - _lo.z
    if arm:
        arm.data.pose_position = "POSE"
        bpy.context.view_layer.update()

    # actions
    say("")
    say(f"actions: {len(bpy.data.actions)}")
    hips = find_bone(arm, "hips") if arm else None
    acts = list(bpy.data.actions)
    fps = scene.render.fps / scene.render.fps_base
    for act in acts:
        f0, f1 = act.frame_range
        line = f"  {act.name!r}: frames {f0:.0f}-{f1:.0f} ({(f1 - f0) / fps:.3f} s at {fps:.0f} fps)"
        if arm and hips:
            set_action(arm, act)
            scene.frame_set(int(f0)); p0 = bone_world(arm, hips).copy()
            scene.frame_set(int(f1)); p1 = bone_world(arm, hips).copy()
            d = p1 - p0
            line += f", hips travel {d.x:+.3f} {d.y:+.3f} {d.z:+.3f} m ({d.length / max(1e-6, (f1 - f0) / fps):.3f} m/s)"
            # the body bob: hips height range across the clip
            hs = []
            for f in range(int(f0), int(f1) + 1):
                scene.frame_set(f); hs.append(bone_world(arm, hips).z)
            line += f", hips z {min(hs):.3f}-{max(hs):.3f}"
            # in-place clips: the planted foot slides backwards at the speed the code must move the body.
            # Measured on the toe bones (the boots hang off the shin), only while that toe is within 1 cm of its lowest.
            toes = [find_bone(arm, "left", "toebase"), find_bone(arm, "right", "toebase")]
            toes = [t for t in toes if t]
            if toes:
                track = {t: [] for t in toes}
                for f in range(int(f0), int(f1) + 1):
                    scene.frame_set(f)
                    for t in toes:
                        track[t].append(bone_world(arm, t).copy())
                speeds, planted = [], 0
                for t in toes:
                    zs = [p.z for p in track[t]]
                    zmin = min(zs)
                    for i in range(1, len(zs)):
                        if zs[i] < zmin + 0.01 and zs[i - 1] < zmin + 0.01:
                            d = track[t][i] - track[t][i - 1]
                            speeds.append((d.x * d.x + d.y * d.y) ** 0.5 * fps)
                            planted += 1
                if speeds:
                    speeds.sort()
                    med = speeds[len(speeds) // 2]
                    line += (f", planted toe speed median {med:.3f} m/s (x{a.height / max(1e-6, hi_z_rest):.3f} at {a.height} m tall"
                             f" = {med * a.height / max(1e-6, hi_z_rest):.3f} m/s), planted frames {planted}")
        say(line)

    # rest pose measures
    if arm:
        arm.data.pose_position = "REST"
    bpy.context.view_layer.update()
    pts = evaluated_points(meshes)
    lo, hi = box(pts)
    say("")
    say(f"rest pose bounds (Blender, m): x {lo.x:.3f}..{hi.x:.3f}  y {lo.y:.3f}..{hi.y:.3f}  z {lo.z:.3f}..{hi.z:.3f}")
    say(f"  size {hi.x - lo.x:.3f} wide x {hi.y - lo.y:.3f} deep x {hi.z - lo.z:.3f} tall")
    if arm:
        lf = find_bone(arm, "left", "foot") or find_bone(arm, "leftfoot")
        rf = find_bone(arm, "right", "foot") or find_bone(arm, "rightfoot")
        head = find_bone(arm, "head")
        for nm in (hips, lf, rf, head):
            if nm:
                p = arm.matrix_world @ arm.data.bones[nm].head_local
                say(f"  rest {nm}: ({p.x:+.3f}, {p.y:+.3f}, {p.z:+.3f})")
        if lf and rf:
            mid = (arm.matrix_world @ arm.data.bones[lf].head_local + arm.matrix_world @ arm.data.bones[rf].head_local) / 2
            say(f"  between the feet (ankle bones) at ({mid.x:+.3f}, {mid.y:+.3f}); origin of armature at "
                f"({arm.matrix_world.translation.x:+.3f}, {arm.matrix_world.translation.y:+.3f}, {arm.matrix_world.translation.z:+.3f}); "
                f"lowest vertex z {lo.z:+.4f}")
        # facing: toes in front of ankles
        lt = find_bone(arm, "left", "toe")
        if lt and lf:
            fwd = arm.data.bones[lt].head_local - arm.data.bones[lf].head_local
            fwd = arm.matrix_world.to_3x3() @ fwd
            say(f"  ankle->toe direction: ({fwd.x:+.3f}, {fwd.y:+.3f}, {fwd.z:+.3f})  (-Y means front = Unity +Z)")
        # bounds in the first frame of each clip's pose
        arm.data.pose_position = "POSE"

    with open(out / "report.txt", "w", encoding="utf-8") as fh:
        fh.write("\n".join(LINES) + "\n")

    # ---------- renders ----------
    ground_z = lo.z
    centre = (lo + hi) / 2
    tall = hi.z - lo.z
    bpy.ops.mesh.primitive_plane_add(size=40, location=(0, 0, ground_z))
    plane = bpy.context.object
    pm = bpy.data.materials.new("ground"); pm.use_nodes = True
    pb = next(n for n in pm.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    pb.inputs["Base Color"].default_value = (0.5, 0.5, 0.52, 1)
    plane.data.materials.append(pm)
    # a checker of 0.25 m stripes on the ground so foot sliding shows: thin bars every 0.25 m along y
    for i in range(-40, 41):
        bpy.ops.mesh.primitive_cube_add(size=1, location=(0, i * 0.25, ground_z + 0.0005))
        bar = bpy.context.object
        bar.scale = (3.0, 0.01, 0.001)
        bar.data.materials.append(pm)
        bar.color = (0, 0, 0, 1)
    bm = bpy.data.materials.new("bar"); bm.use_nodes = True
    next(n for n in bm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.15, 0.15, 0.17, 1)
    for o in scene.objects:
        if o.name.startswith("Cube"):
            o.data.materials.clear(); o.data.materials.append(bm)
    # the height bar
    bpy.ops.mesh.primitive_cylinder_add(radius=0.04, depth=a.height, location=(hi.x + 0.35, centre.y, ground_z + a.height / 2))
    fig = bpy.context.object
    fm = bpy.data.materials.new("figure"); fm.use_nodes = True
    next(n for n in fm.node_tree.nodes if n.type == "BSDF_PRINCIPLED").inputs["Base Color"].default_value = (0.8, 0.25, 0.2, 1)
    fig.data.materials.append(fm)

    world = bpy.data.worlds.new("w"); scene.world = world; world.use_nodes = True
    world.node_tree.nodes["Background"].inputs["Color"].default_value = (0.75, 0.82, 0.92, 1)
    world.node_tree.nodes["Background"].inputs["Strength"].default_value = 0.8
    sun = bpy.data.objects.new("sun", bpy.data.lights.new("sun", "SUN"))
    sun.data.energy = 3.5; sun.data.angle = math.radians(6)
    sun.rotation_euler = (math.radians(45), 0, math.radians(30))
    scene.collection.objects.link(sun)
    cam = bpy.data.objects.new("cam", bpy.data.cameras.new("cam"))
    cam.data.lens = 60
    scene.collection.objects.link(cam)
    scene.camera = cam
    scene.render.resolution_x = scene.render.resolution_y = a.size
    scene.render.image_settings.file_format = "PNG"
    scene.view_settings.view_transform = "Standard"
    engines = {i.identifier for i in bpy.types.RenderSettings.bl_rna.properties["engine"].enum_items}
    scene.render.engine = "BLENDER_EEVEE" if "BLENDER_EEVEE" in engines else "BLENDER_EEVEE_NEXT"

    def shoot(path, look, d, dist):
        cam.location = look + d.normalized() * dist
        cam.rotation_euler = (look - cam.location).to_track_quat("-Z", "Y").to_euler()
        scene.render.filepath = str(path)
        bpy.ops.render.render(write_still=True)
        say(f"wrote {path}")

    inplace = [x for x in acts if "inplace" in x.name.lower()]
    first = inplace[0] if inplace else (acts[0] if acts else None)
    if arm and first:
        set_action(arm, first)
        scene.frame_set(int(first.frame_range[0]))
    look = Vector((centre.x + 0.15, centre.y, ground_z + tall * 0.5))
    dist = tall * 2.6 + 0.6
    views = {"front": Vector((0, -1, 0.15)), "side": Vector((1, 0, 0.15)), "45": Vector((0.7, -0.7, 0.35)), "back": Vector((0, 1, 0.15))}
    for name, d in views.items():
        shoot(out / f"pose_{name}.png", look, d, dist)

    # filmstrips: side view, camera follows the hips so root motion shows as the ground sliding under
    if arm:
        fig.hide_render = True
        for act in acts:
            set_action(arm, act)
            f0, f1 = act.frame_range
            n = a.frames
            for k in range(n):
                f = int(round(f0 + (f1 - f0) * k / n))
                scene.frame_set(f)
                hp = bone_world(arm, hips) if hips else centre
                lk = Vector((hp.x, hp.y, ground_z + tall * 0.5))
                safe = "".join(ch if ch.isalnum() or ch in "_-" else "_" for ch in act.name)
                shoot(out / f"{safe}_f{k:02d}.png", lk, Vector((1, 0, 0.12)), dist)

    with open(out / "report.txt", "w", encoding="utf-8") as fh:
        fh.write("\n".join(LINES) + "\n")


if __name__ == "__main__":
    main()
