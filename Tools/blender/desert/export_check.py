"""Self-check of the Unity package (export_unity.py): import alpine_static.fbx into an empty scene, give every piece
an emission-only material with its own texture, and render the JSON's cameras.

    bash Tools/cli/blender.sh --python Tools/blender/desert/export_check.py -- --pkg "<unity_export>" --out "<folder>"
         [--shots start,turn_side,edge] [--time day|dawn] [--width 960]

The FBX is read with the same axis settings it was written with, then turned back 180 deg about Z; the cameras are
taken from alpine_scene.json (Unity coords) and converted with Blender (x, y, z) = Unity (x, z, y). If the mapping
in FORMAT.md is right, the pictures line up with the original renders.
"""
import json
import math
import os
import sys

import bpy
from mathutils import Matrix, Vector

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []


def arg(name, default=None):
    return argv[argv.index(name) + 1] if name in argv else default


PKG = arg("--pkg")
OUT = arg("--out")
SHOTS = arg("--shots", "start,turn_side,edge").split(",")
TIME = arg("--time", "day")
WIDTH = int(arg("--width", "960"))
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
sc = bpy.context.scene
with open(os.path.join(PKG, "alpine_scene.json"), encoding="utf-8") as fh:
    D = json.load(fh)
rock = set(D["wall"]["rock_pieces"]) | {"floor"}
bpy.ops.import_scene.fbx(filepath=os.path.join(PKG, "alpine_static.fbx"), axis_forward="-Z", axis_up="Y")
if "--near" in argv:      # the near walls with their true form instead of the static pieces
    before = set(sc.objects)
    bpy.ops.import_scene.fbx(filepath=os.path.join(PKG, "alpine_near_displaced.fbx"), axis_forward="-Z", axis_up="Y")
    new = [o for o in sc.objects if o not in before]
    names = {o.name.split(".")[0] for o in new}
    for o in list(before):
        if o.type == "MESH" and o.name.split(".")[0] in names:
            bpy.data.objects.remove(o, do_unlink=True)
    for o in new:
        o.name = o.name.split(".")[0]
objs = [o for o in sc.objects if o.type == "MESH"]
R = Matrix.Rotation(math.pi, 4, "Z")
for o in objs:
    o.matrix_world = R @ o.matrix_world
tex = os.path.join(PKG, "tex")


def img(p, nonc=False):
    if not os.path.exists(p) and p.endswith(".png") and os.path.exists(p[:-4] + ".jpg"):
        p = p[:-4] + ".jpg"            # the package's rule: <name>.png first, then <name>.jpg
    if not os.path.exists(p):
        return None
    im = bpy.data.images.load(p, check_existing=True)
    if nonc:
        im.colorspace_settings.name = "Non-Color"
    return im


missing = []
for o in objs:
    nm = o.name.split(".")[0]
    m = bpy.data.materials.new("chk_" + nm)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(em.outputs[0], out.inputs["Surface"])
    if nm == "tower":
        em.inputs["Color"].default_value = (0.95, 0.96, 1.0, 1.0)
    else:
        day = img(os.path.join(tex, nm + "_day.png"))
        pick = day
        if TIME == "dawn":
            if nm in rock:
                pick = img(os.path.join(tex, nm + "_dawn.png")) or day
        if pick is None:
            missing.append(nm)
            em.inputs["Color"].default_value = (1.0, 0.0, 1.0, 1.0)
        else:
            t = nt.nodes.new("ShaderNodeTexImage")
            t.image = pick
            t.extension = "EXTEND"
            col = t.outputs["Color"]
            dp = img(os.path.join(tex, nm + "_dawnpaint.png")) if TIME == "dawn" else None
            if dp is not None:
                t2 = nt.nodes.new("ShaderNodeTexImage")
                t2.image = dp
                t3 = nt.nodes.new("ShaderNodeTexImage")
                t3.image = img(os.path.join(tex, nm + "_dawncov.png"), True)
                sep = nt.nodes.new("ShaderNodeSeparateColor")
                nt.links.new(t3.outputs["Color"], sep.inputs[0])
                mx = nt.nodes.new("ShaderNodeMix")
                mx.data_type = "RGBA"
                nt.links.new(sep.outputs[0], mx.inputs[0])
                nt.links.new(col, mx.inputs[6])
                nt.links.new(t2.outputs["Color"], mx.inputs[7])
                col = mx.outputs[2]
            nt.links.new(col, em.inputs["Color"])
    o.data.materials.clear()
    o.data.materials.append(m)
print("[check] objects", len(objs), "missing textures:", missing)
PICK = arg("--pick", "")          # "x,y;x,y" (0..1 from the top left): which object is there (flat ID colours)
IDS = {}
if PICK:
    import random as _r
    for i, o in enumerate(objs):
        rnd = _r.Random(i * 7919)
        c = (rnd.random(), rnd.random(), rnd.random())
        IDS[o.name.split(".")[0]] = c
        m = o.data.materials[0]
        em = [n for n in m.node_tree.nodes if n.type == "EMISSION"][0]
        for lk in list(em.inputs["Color"].links):
            m.node_tree.links.remove(lk)
        em.inputs["Color"].default_value = (*c, 1.0)

w = bpy.data.worlds.new("sky")
w.use_nodes = True
bg = w.node_tree.nodes.get("Background")
sky = D["sky"]["dawn" if TIME == "dawn" else "day"]
bg.inputs["Color"].default_value = (*sky["mid"]["linear"], 1.0)
sc.world = w
sc.render.engine = "CYCLES"
sc.cycles.samples = 4
sc.cycles.use_denoising = False
try:
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = d.type == "OPTIX"
    sc.cycles.device = "GPU"
except Exception as e:
    print("[check] gpu", e)
sc.view_settings.view_transform = "Standard"
sc.render.resolution_x, sc.render.resolution_y = WIDTH, WIDTH * 9 // 16
cd = bpy.data.cameras.new("cam")
cd.sensor_width, cd.sensor_fit, cd.clip_start, cd.clip_end = 36.0, "HORIZONTAL", 0.1, 80000.0
cam = bpy.data.objects.new("cam", cd)
sc.collection.objects.link(cam)
sc.camera = cam


def B(u):
    return Vector((u[0], u[2], u[1]))


# Lulu as a small orange marker (1.1 m) so her JSON position can be checked
lm = bpy.data.materials.new("lulu")
lm.use_nodes = True
lm.node_tree.nodes.clear()
lo_ = lm.node_tree.nodes.new("ShaderNodeOutputMaterial")
le = lm.node_tree.nodes.new("ShaderNodeEmission")
le.inputs["Color"].default_value = (1.0, 0.35, 0.05, 1.0)
lm.node_tree.links.new(le.outputs[0], lo_.inputs["Surface"])
WALK = [float(v) for v in arg("--walk", "").split(",") if v.strip()]
if WALK:        # look round along the route: eye 1.6 m, 16 mm, left / right / back of the walking direction
    pts = D["route"]["points"]
    cams = {}
    for s_ in WALK:
        p = min(pts, key=lambda q: abs(q["s"] - s_))
        P, T = p["p"], p["tangent"]
        tb = Vector((T[0], T[2], 0.0)).normalized()
        lf, rt = Vector((-tb.y, tb.x, 0.0)), Vector((tb.y, -tb.x, 0.0))
        dirs = (("left", lf), ("right", rt), ("back", -tb)) if "--back135" not in argv else \
            (("back", -tb), ("backleft", (lf - tb).normalized()), ("backright", (rt - tb).normalized()))
        for tag, dv in dirs:
            f = Vector((dv.x, dv.y, 0.0 if "--nopitch" in argv else math.tan(math.radians(6.0)))).normalized()
            cams[f"walk_{int(s_):03d}_{tag}"] = dict(position=[P[0], P[1] + 1.6, P[2]], forward=[f.x, f.z, f.y],
                                                     lens_mm=16.0, lulu=None)
    D["shots"]["cams"].update(cams)
    SHOTS = list(cams.keys())
for nm in SHOTS:
    s = D["shots"]["cams"].get(nm)
    if s is None:
        continue
    if s.get("lulu") is None:
        cam.location = B(s["position"])
        cam.rotation_euler = B(s["forward"]).to_track_quat("-Z", "Y").to_euler()
        cd.lens = s["lens_mm"]
        for o in list(sc.objects):
            if o.name.startswith("lulu_mark"):
                bpy.data.objects.remove(o, do_unlink=True)
        sc.render.filepath = os.path.join(OUT, ("check_dawn_" if TIME == "dawn" else "check_") + ("ids_" if PICK else "") + nm + ".png")
        if PICK:
            sc.view_settings.view_transform = "Raw" if "Raw" in [e.identifier for e in sc.view_settings.bl_rna.properties["view_transform"].enum_items] else "Standard"
            sc.render.image_settings.color_depth = "16"
        bpy.ops.render.render(write_still=True)
        print("[check] rendered", sc.render.filepath)
        if PICK:
            im = bpy.data.images.load(sc.render.filepath)
            w, h = im.size
            px = list(im.pixels)
            for xy in PICK.split(";"):
                x, y = (float(v) for v in xy.split(","))
                ix, iy = int(x * (w - 1)), int((1 - y) * (h - 1))
                k = (iy * w + ix) * 4
                c = px[k:k + 3]
                best = min(IDS.items(), key=lambda kv: sum((a - b) ** 2 for a, b in zip(kv[1], c)))
                print(f"[check] pick {nm} ({x:.2f},{y:.2f}) -> {best[0]} (rgb {c[0]:.3f},{c[1]:.3f},{c[2]:.3f})")
        continue
    cam.location = B(s["position"])
    cam.rotation_euler = B(s["forward"]).to_track_quat("-Z", "Y").to_euler()
    cd.lens = s["lens_mm"]
    for o in list(sc.objects):
        if o.name.startswith("lulu_mark"):
            bpy.data.objects.remove(o, do_unlink=True)
    bpy.ops.mesh.primitive_cylinder_add(radius=0.25, depth=1.1, location=B(s["lulu"]["position"]) + Vector((0, 0, 0.55)))
    mk = bpy.context.active_object
    mk.name = "lulu_mark"
    mk.data.materials.append(lm)
    sc.render.filepath = os.path.join(OUT, ("check_dawn_" if TIME == "dawn" else "check_") + ("near_" if "--near" in argv else "") + ("ids_" if PICK else "") + nm + ".png")
    if PICK:
        sc.view_settings.view_transform = "Raw" if "Raw" in [e.identifier for e in sc.view_settings.bl_rna.properties["view_transform"].enum_items] else "Standard"
        sc.render.image_settings.color_depth = "16"
    bpy.ops.render.render(write_still=True)
    print("[check] rendered", sc.render.filepath)
    if PICK:
        im = bpy.data.images.load(sc.render.filepath)
        w, h = im.size
        px = list(im.pixels)
        for xy in PICK.split(";"):
            x, y = (float(v) for v in xy.split(","))
            ix, iy = int(x * (w - 1)), int((1 - y) * (h - 1))
            k = (iy * w + ix) * 4
            c = px[k:k + 3]
            best = min(IDS.items(), key=lambda kv: sum((a - b) ** 2 for a, b in zip(kv[1], c)))
            print(f"[check] pick {nm} ({x:.2f},{y:.2f}) -> {best[0]} (rgb {c[0]:.3f},{c[1]:.3f},{c[2]:.3f})")
