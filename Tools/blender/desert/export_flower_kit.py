"""The backlit flowers and grass of the alpine scene as a stand-alone kit, to hand to someone else.

    bash Tools/cli/blender.sh --python Tools/blender/desert/export_flower_kit.py -- --out "<absolute folder>"

Writes into the folder:
  plant_alpine_backlit_kit.blend   every flower / bud / tuft as its own object, marked as an asset, with the Cycles
                                   materials (thin translucent petals), a sun behind them and a camera: open, press
                                   Z > Rendered, and it looks like preview.png
  plant_alpine_backlit_kit.fbx     the same meshes with UVs and plain colours (the translucent material is Cycles
  plant_alpine_backlit_kit.glb     nodes and does not travel in these formats)
  preview.png                      the .blend's camera, rendered
  README.txt
  plant_alpine_backlit_kit.zip     all of the above

The objects are the same prototypes scene_alpine.py scatters (BL_FLOWERS, BL_TUFTS, the same seed), at prototype
size: heads at 0.5 to 0.66 m. Each stem goes 0.3 m below the origin so it can be sunk into uneven ground.
"""
import math
import os
import random
import sys
import zipfile

import bpy
from mathutils import Vector

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import backlit_kit as K  # noqa: E402

NAME = "plant_alpine_backlit_kit"
SEED = 7
# (name, palette, colour variant 0 coral .. 1 crimson, head height m, head radius m, lean from vertical deg, cup deg)
FLOWERS = [("coral", "", 0.08, 0.62, 0.095, 55, 22), ("rose", "", 0.50, 0.58, 0.090, 60, 20),
           ("crimson", "", 0.92, 0.55, 0.085, 50, 24), ("coralrose", "", 0.30, 0.66, 0.100, 65, 18),
           ("white", "white", 0.15, 0.60, 0.085, 55, 20), ("yellow", "yellow", 0.20, 0.50, 0.070, 50, 26)]
# (blades, height m, spread, blade width m)
TUFTS = [(12, 0.42, 0.35, 0.020), (9, 0.55, 0.25, 0.024), (16, 0.34, 0.45, 0.018), (11, 0.62, 0.30, 0.026)]
SUN = dict(el=36.0, strength=3.2, angle=2.0)
PLAIN = {"bl_petal": (0.86, 0.36, 0.46), "bl_petal_white": (0.93, 0.90, 0.85), "bl_petal_yellow": (0.95, 0.80, 0.32),
         "bl_calyx": (0.30, 0.48, 0.16), "bl_stem": (0.30, 0.50, 0.16), "bl_blade": (0.42, 0.58, 0.22)}

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
OUT = argv[argv.index("--out") + 1] if "--out" in argv else None
if not OUT or not os.path.isabs(OUT):
    raise SystemExit("--out <absolute folder> is required")
os.makedirs(OUT, exist_ok=True)

bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
coll = bpy.data.collections.new("backlit_kit")
scene.collection.children.link(coll)

K.HAZE["on"] = 0          # the valley's glowing air belongs to the big scene, not to the asset
el = math.radians(SUN["el"])
TO_SUN = Vector((0.0, math.cos(el), math.sin(el)))      # the sun ahead (+Y) and above: the flowers face it
K.setup(TO_SUN, coll)
M_PETAL = {"": K.mat_petal("bl_petal"), "white": K.mat_petal("bl_petal_white", K.PALETTES["white"]),
           "yellow": K.mat_petal("bl_petal_yellow", K.PALETTES["yellow"])}
M_CALYX, M_STEM, M_BLADE = K.mat_calyx(), K.mat_stem(), K.mat_blade()

rng = random.Random(SEED + 101)
kit = []
for i, (nm, pal, var, hh, R, face, cup) in enumerate(FLOWERS):
    o = K.flower_proto(f"flower_{nm}", hh, R, face, cup, rng, [M_PETAL[pal], M_CALYX, M_STEM], var, coll)
    o.location = (-1.25 + 0.5 * i, 0.0, 0.0)
    kit.append(o)
for i, (nb, h, sp, w) in enumerate(TUFTS):
    o = K.tuft_proto(f"grass_tuft_{i + 1}", rng, nb, h, sp, w, M_BLADE, coll)
    o.location = (-0.9 + 0.6 * i, -0.55, 0.0)
    kit.append(o)
o = K.tulip_bud("flower_bud", Vector((0.0, 0.0, 0.46)), Vector((0.05, 0.25, 1.0)).normalized(), 0.085, 0.6, rng,
                [M_PETAL[""], M_CALYX, M_STEM], coll=coll, stem_to=-0.3, stem_face=Vector((0, -1, 0)))
o.location = (1.6, -0.25, 0.0)
kit.append(o)
for o in kit:
    o.asset_mark()
    o.asset_data.description = "Lulu, chapter 1: thin single-sided petals / blades, Diffuse + Translucent (Cycles), lit from behind"

# ---------------------------------------------------------------- the stage: ground, sun, sky, camera
stage = bpy.data.collections.new("stage_not_part_of_the_kit")
scene.collection.children.link(stage)
me = bpy.data.meshes.new("ground")
me.from_pydata([(-30, -30, 0), (30, -30, 0), (30, 60, 0), (-30, 60, 0)], [], [(0, 1, 2, 3)])
g = bpy.data.objects.new("ground", me)
stage.objects.link(g)
gm = bpy.data.materials.new("stage_ground")
gm.use_nodes = True
gm.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = K.C(0.04, 0.08, 0.035)
gm.node_tree.nodes["Principled BSDF"].inputs["Roughness"].default_value = 1.0
me.materials.append(gm)

sd = bpy.data.lights.new("sun", "SUN")
sd.energy = SUN["strength"]
sd.angle = math.radians(SUN["angle"])
sd.color = (1.0, 0.95, 0.86)
so = bpy.data.objects.new("sun", sd)
so.rotation_euler = TO_SUN.to_track_quat("Z", "Y").to_euler()
so.location = (0, 3, 3)
stage.objects.link(so)

world = bpy.data.worlds.new("sky")
world.use_nodes = True
wn = world.node_tree
wn.nodes.clear()
wb = K.NB(wn)
geo = wb.n("ShaderNodeNewGeometry")
z = wb.n("ShaderNodeSeparateXYZ", Vector=geo.outputs["Incoming"]).outputs[2]      # incoming = the view direction here
col = wb.mix(wb.smooth(z, -0.05, 0.6), K.C(0.80, 0.86, 0.80), K.C(0.36, 0.56, 0.82))
bg = wb.n("ShaderNodeBackground", Color=col, Strength=1.0)
wn.links.new(bg.outputs[0], wn.nodes.new("ShaderNodeOutputWorld").inputs["Surface"])
scene.world = world

cd = bpy.data.cameras.new("camera")
cd.lens = 50
cam = bpy.data.objects.new("camera", cd)
cam.location = (0.15, -5.6, 0.55)
cam.rotation_euler = (Vector((0.15, -0.2, 0.36)) - Vector(cam.location)).to_track_quat("-Z", "Y").to_euler()
stage.objects.link(cam)
scene.camera = cam

scene.render.engine = "CYCLES"
scene.cycles.samples = 160
scene.cycles.use_denoising = True
scene.render.resolution_x, scene.render.resolution_y = 1920, 1080
scene.view_settings.view_transform = "Standard"
try:
    prefs = bpy.context.preferences.addons["cycles"].preferences
    prefs.compute_device_type = "OPTIX"
    prefs.get_devices()
    for d in prefs.devices:
        d.use = True
    scene.cycles.device = "GPU"
except Exception as e:      # CPU is fine for this
    print("[kit] GPU not set:", e)

blend = os.path.join(OUT, NAME + ".blend")
bpy.ops.wm.save_as_mainfile(filepath=blend)
scene.render.filepath = os.path.join(OUT, "preview.png")
bpy.ops.render.render(write_still=True)

# ---------------------------------------------------------------- FBX / GLB: the shapes with plain colours
plain = {}
for name, c in PLAIN.items():
    m = bpy.data.materials.new(name + "_plain")
    m.use_nodes = True
    m.use_backface_culling = False
    p = m.node_tree.nodes["Principled BSDF"]
    p.inputs["Base Color"].default_value = K.C(*c)
    p.inputs["Roughness"].default_value = 1.0
    m.diffuse_color = K.C(*c)
    plain[name] = m
for o in kit:
    for s in o.material_slots:
        s.material = plain[s.material.name]
bpy.ops.object.select_all(action="DESELECT")
for o in kit:
    o.select_set(True)
bpy.context.view_layer.objects.active = kit[0]
bpy.ops.export_scene.fbx(filepath=os.path.join(OUT, NAME + ".fbx"), use_selection=True, mesh_smooth_type="FACE",
                         add_leaf_bones=False, bake_anim=False)
bpy.ops.export_scene.gltf(filepath=os.path.join(OUT, NAME + ".glb"), export_format="GLB", use_selection=True,
                          export_yup=True)

tris = {o.name: sum(len(p.vertices) - 2 for p in o.data.polygons) for o in kit}
readme = f"""Lulu, chapter 1: backlit flowers and grass (procedural, built by Tools/blender/desert/backlit_kit.py)

Files
  {NAME}.blend   Blender 5.2. Each flower / bud / grass tuft is one object and is marked as an asset.
                 The look in preview.png needs Cycles: open the file, viewport shading > Rendered.
                 The collection "stage_not_part_of_the_kit" (ground, sun, camera) is only there to show it.
  {NAME}.fbx     The same meshes with UVs and plain colours, for other software.
  {NAME}.glb     The translucent material is made of Cycles nodes and is NOT in these two files.
  preview.png    What the .blend renders.

How the look works (to rebuild it in another renderer)
  - Petals, stems and blades are thin single-sided surfaces: render them double-sided.
  - Material: Diffuse mixed with Translucent (petals 0.82 translucent, stems 0.72, grass 0.70).
  - Shadow rays pass partly through a tinted transparent (petals 0.38), so a petal behind another petal is one
    step deeper in colour, not black.
  - UV: U runs root to tip, V across. Tips are paler, edges have a light band, roots are deeper.
  - The sun is in front of the camera and above (36 degrees), the camera is low: the light comes THROUGH the petals.
  - Something dark behind the flowers is what makes them glow.

Size and placement
  - 1 unit = 1 m. Flower heads at 0.50 to 0.66 m, radius 0.07 to 0.10 m. In the game scene they are scaled
    0.4 to 1.1 so heads sit at about 0.2 to 0.5 m.
  - Origin at ground level. Stems and grass feet go 0.3 m / 0.15 m below the origin, to sink into uneven ground.
  - The flowers lean toward +Y: turn +Y toward the sun.

Triangles
""" + "\n".join(f"  {k:<20}{v}" for k, v in tris.items()) + "\n"
with open(os.path.join(OUT, "README.txt"), "w", encoding="utf-8") as f:
    f.write(readme)

zp = os.path.join(OUT, NAME + ".zip")
with zipfile.ZipFile(zp, "w", zipfile.ZIP_DEFLATED) as zf:
    for fn in (NAME + ".blend", NAME + ".fbx", NAME + ".glb", "preview.png", "README.txt"):
        zf.write(os.path.join(OUT, fn), fn)
print("[kit] wrote", OUT, "triangles:", sum(tris.values()))
