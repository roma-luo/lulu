"""The river as a composed scene, built in Blender (Roma, 2026-11-12: "你要通过 Blender 来做场景 … 我喜欢的是这种很有
层次感的", targets Docs/art/reference/target_river2_1_layers.jpg and target_river2_4_palette.jpg; and of the game's
river: "岸边都是圆形的问题").

    bash Tools/cli/blender.sh --background --python Tools/blender/river/scene_layers.py -- --out Logs/previews/river_layers --blend ../blender_river/river_layers.blend

This is the picture before it is the game: a 100 m reach of the stream, rendered from the boat's camera, to be
agreed on first and brought into Unity after.

What the targets do, and what this scene does:
  * There is no bank. No slope of ground, no mound, no stone: the plants stand in the water, and the land is
    never seen. What closes the stream in is leaves, layer behind layer.
  * The layers are by height and by distance from the stream, each with its own colour and each overlapping
    the one behind: flat pads lying on the water (pale yellow-green) -> low leaves a metre up (deep blue-green)
    -> middle leaves (green and mint) -> tall leaves, the light through them (yellow-green) -> a far wall of
    very big dark leaves and upright strokes, going blue with distance.
  * Every leaf is a broad flat disc with a wavy rim on a thin leaning stem; the undersides are rust.
  * The water is pale and still: it carries the stems' reflections.
  * Accents, few: tall crimson and pink flowers, blue and violet balls with a thread hanging, the boat.
"""
import argparse
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ap = argparse.ArgumentParser()
ap.add_argument("--out", required=True, help="PNG path without extension; _boat and _side are added")
ap.add_argument("--blend", default="", help="where to save the scene (optional)")
ap.add_argument("--seed", type=int, default=7)
ap.add_argument("--size", type=int, default=1600)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
rnd = random.Random(args.seed)
R = rnd.uniform


def lin(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def C(r, g, b):
    return (lin(r), lin(g), lin(b), 1.0)


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


# ---------------------------------------------------------------- the palette (as seen on screen)
PAD = [C(0.74, 0.86, 0.42), C(0.62, 0.82, 0.46), C(0.86, 0.88, 0.50)]            # lying on the water
LOW = [C(0.10, 0.46, 0.44), C(0.14, 0.52, 0.46), C(0.08, 0.38, 0.40)]            # deep blue-green
MID = [C(0.22, 0.66, 0.50), C(0.30, 0.74, 0.58), C(0.36, 0.72, 0.36)]            # green and mint
TALL = [C(0.66, 0.86, 0.30), C(0.80, 0.90, 0.36), C(0.48, 0.82, 0.40)]           # the light through them
FAR = [C(0.14, 0.44, 0.46), C(0.18, 0.42, 0.54), C(0.28, 0.42, 0.62)]            # the far wall, going blue
RUST = C(0.74, 0.44, 0.20)
STEM = [C(0.56, 0.62, 0.22), C(0.30, 0.50, 0.30), C(0.22, 0.40, 0.38), C(0.66, 0.56, 0.22)]
FLOWER = [C(0.86, 0.20, 0.34), C(0.98, 0.46, 0.58), C(1.0, 0.74, 0.80), C(0.52, 0.10, 0.22)]
BALL = [C(0.38, 0.50, 0.90), C(0.56, 0.44, 0.88), C(0.30, 0.66, 0.82), C(0.80, 0.66, 0.92)]


def centre_x(y):
    return 3.2 * math.sin(y / 23.0) + 1.1 * math.sin(y / 9.0 + 1.0)


HALF = 4.4          # half the open water of the stream


# ---------------------------------------------------------------- builders (each kind into one bmesh)
class Batch:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.col = self.bm.loops.layers.color.new("Col")

    def face(self, verts, cols):
        try:
            f = self.bm.faces.new(verts)
        except ValueError:
            return
        for loop, c in zip(f.loops, cols):
            loop[self.col] = c

    def finish(self, material, smooth=True):
        me = bpy.data.meshes.new(self.name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        for p in me.polygons:
            p.use_smooth = smooth
        me.materials.append(material)
        return ob


def leaf(batch, at, radius, colour, tilt=0.0, heading=0.0, cup=0.10, wave=0.03):
    """A lotus leaf: a broad disc, a little cupped, its rim in slow waves. `at` is its middle.
    It is tipped by `tilt` so that its upper face turns towards `heading` (an angle in the ground plane): the
    leaves beside the stream show their faces to it, as the target's do, not their edges."""
    seg, rings = 32, 4
    ph, ph2 = R(0, 6.28), R(0, 6.28)
    rot = Matrix.Rotation(heading, 4, "Z") @ Matrix.Rotation(tilt, 4, "Y")
    dark, light = mix(colour, C(0, 0, 0), 0.22), mix(colour, C(1, 1, 0.8), 0.14)
    centre = batch.bm.verts.new(Vector(at) + rot @ Vector((0, 0, -cup * radius * 0.5)))
    prev, prev_c = None, None
    for k in range(1, rings + 1):
        rho = k / rings
        row, row_c = [], []
        for i in range(seg):
            a = i / seg * math.tau
            r = radius * rho * (1 + 0.05 * math.sin(3 * a + ph) + 0.025 * math.sin(5 * a + ph2))
            z = cup * radius * (rho * rho - 0.5) + wave * radius * rho * rho * math.sin(4 * a + ph)
            row.append(batch.bm.verts.new(Vector(at) + rot @ Vector((math.cos(a) * r, math.sin(a) * r, z))))
            # lighter towards the rim, a broad lighter side (painted, not lit)
            row_c.append(mix(dark, light, 0.25 + 0.75 * rho * (0.6 + 0.4 * math.sin(a + ph))))
        for i in range(seg):
            j = (i + 1) % seg
            if prev is None:
                batch.face([centre, row[i], row[j]], [dark, row_c[i], row_c[j]])
            else:
                batch.face([prev[i], row[i], row[j], prev[j]], [prev_c[i], row_c[i], row_c[j], prev_c[j]])
        prev, prev_c = row, row_c


def stem(batch, foot, top, colour, width=0.05):
    """A thin stem from the water to under the leaf, leaning and a little bowed."""
    foot, top = Vector(foot), Vector(top)
    bow = Vector((R(-1, 1), R(-1, 1), 0)) * (top - foot).length * 0.06
    n = 5
    rings = []
    for k in range(n + 1):
        t = k / n
        p = foot.lerp(top, t) + bow * math.sin(t * math.pi)
        w = width * (1.0 - 0.35 * t)
        rings.append([batch.bm.verts.new(p + Vector((math.cos(a) * w, math.sin(a) * w, 0))) for a in (0.5, 2.6, 4.7)])
    for k in range(n):
        for i in range(3):
            j = (i + 1) % 3
            batch.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], [colour] * 4)


def standing_leaf(leaves, stems, x, y, height, radius, tones, lean=0.5, tilt=0.35, stem_w=0.05):
    off = Vector((R(-1, 1), R(-1, 1), 0)) * lean * height * 0.25
    top = Vector((x, y, height)) + off
    # its face turns towards the stream and a little upstream (towards the boat that is coming), give or take
    to_stream = math.atan2(-6.0, centre_x(y) - x) + R(-0.7, 0.7)
    leaf(leaves, top, radius, rnd.choice(tones), tilt=tilt * R(0.5, 1.2), heading=to_stream)
    stem(stems, (x, y, -0.6), top + Vector((0, 0, -0.04)), rnd.choice(STEM), width=stem_w * (0.7 + radius * 0.25))


def flower(batch, stems, x, y, height, size, colour):
    """A tall bud or half-open flower: a cup of six broad petals."""
    top = Vector((x + R(-0.3, 0.3), y + R(-0.3, 0.3), height))
    open_ = R(0.25, 0.8)
    for i in range(6):
        a = i / 6 * math.tau + R(-0.1, 0.1)
        d = Vector((math.cos(a), math.sin(a), 0))
        side = Vector((-d.y, d.x, 0))
        base = top
        mid = top + d * size * 0.45 * open_ + Vector((0, 0, size * 0.55))
        tip = top + d * size * 0.75 * open_ + Vector((0, 0, size * 1.1))
        w = size * 0.34
        vs = [batch.bm.verts.new(p) for p in (base, mid - side * w, tip, mid + side * w)]
        c2 = mix(colour, C(1, 1, 1), 0.25)
        batch.face(vs, [mix(colour, C(0, 0, 0), 0.25), colour, c2, colour])
    stem(stems, (x, y, -0.6), top, rnd.choice(STEM[:3]), width=0.035)


def ball(batch, threads, at, radius, colour):
    seg, rings = 16, 10
    at = Vector(at)
    rows = []
    for k in range(rings + 1):
        phi = k / rings * math.pi
        rows.append([batch.bm.verts.new(at + Vector((math.sin(phi) * math.cos(i / seg * math.tau), math.sin(phi) * math.sin(i / seg * math.tau), math.cos(phi))) * radius) for i in range(seg)])
    for k in range(rings):
        for i in range(seg):
            j = (i + 1) % seg
            t0, t1 = k / rings, (k + 1) / rings
            c0, c1 = mix(mix(colour, C(1, 1, 1), 0.3), mix(colour, C(0.1, 0.1, 0.3), 0.3), t0), mix(mix(colour, C(1, 1, 1), 0.3), mix(colour, C(0.1, 0.1, 0.3), 0.3), t1)
            batch.face([rows[k][i], rows[k + 1][i], rows[k + 1][j], rows[k][j]], [c0, c1, c1, c0])
    # the thread and the small weight that hang from it
    foot = at + Vector((0, 0, -radius))
    end = foot + Vector((R(-0.1, 0.1), R(-0.1, 0.1), -radius * R(1.2, 2.2)))
    stem(threads, foot, end, C(0.12, 0.14, 0.24), width=0.012)


# ---------------------------------------------------------------- materials
def material(name, emit=0.3, back=None, rough=1.0, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    colour = vc.outputs["Color"]
    if back is not None:
        geo = nt.nodes.new("ShaderNodeNewGeometry")
        mx = nt.nodes.new("ShaderNodeMix")
        mx.data_type = "RGBA"
        # the underside is the leaf's own colour gone a little towards rust, not a rust sheet
        part = nt.nodes.new("ShaderNodeMath")
        part.operation = "MULTIPLY"
        part.inputs[1].default_value = 0.3
        nt.links.new(geo.outputs["Backfacing"], part.inputs[0])
        nt.links.new(part.outputs[0], mx.inputs[0])
        nt.links.new(vc.outputs["Color"], mx.inputs[6])
        mx.inputs[7].default_value = back
        colour = mx.outputs[2]
    nt.links.new(colour, bsdf.inputs["Base Color"])
    nt.links.new(colour, bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = emit
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Specular IOR Level"].default_value = 0.0
    m.use_backface_culling = False
    return m


def water_material():
    m = bpy.data.materials.new("water")
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = C(0.50, 0.78, 0.76)
    bsdf.inputs["Roughness"].default_value = 0.06
    bsdf.inputs["Metallic"].default_value = 0.55
    bsdf.inputs["Emission Color"].default_value = C(0.62, 0.86, 0.84)
    bsdf.inputs["Emission Strength"].default_value = 0.25
    return m


# ---------------------------------------------------------------- the scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

pads, low, mid_, tall, far = Batch("pads"), Batch("leaves_low"), Batch("leaves_mid"), Batch("leaves_tall"), Batch("leaves_far")
stems, flowers, balls, threads = Batch("stems"), Batch("flowers"), Batch("balls"), Batch("threads")

Y0, Y1 = -14.0, 110.0
y = Y0
while y < Y1:
    y += R(0.5, 0.9)
    cx = centre_x(y)
    for side in (-1, 1):
        # ---- pads on the water: along the edge of the open stream, some out in it
        if rnd.random() < 0.8:
            d = R(-1.6, 3.5)
            leaf(pads, (cx + side * (HALF + d), y + R(-0.4, 0.4), 0.03 + R(0, 0.02)), R(0.45, 1.5) if rnd.random() < 0.8 else R(1.6, 2.6), rnd.choice(PAD), tilt=0.0, heading=R(0, 6.28), cup=0.0, wave=0.0)
        # ---- low leaves, a metre or so up: the deep blue-green skirt
        if rnd.random() < 0.55:
            d = R(0.4, 5.0)
            standing_leaf(low, stems, cx + side * (HALF + d), y, R(0.5, 1.7), R(0.7, 1.5), LOW, tilt=0.45)
        # ---- the middle
        if rnd.random() < 0.6:
            d = R(3.0, 10.0)
            standing_leaf(mid_, stems, cx + side * (HALF + d), y, R(2.0, 4.4), R(1.4, 2.6), MID, tilt=0.75)
        # ---- tall leaves, the light through them
        if rnd.random() < 0.5:
            d = R(7.0, 17.0)
            standing_leaf(tall, stems, cx + side * (HALF + d), y, R(4.6, 8.2), R(2.2, 3.8), TALL, tilt=0.95)
        # ---- the far wall
        # (nearly upright, face on: a wall of big overlapping discs that shuts out the sky)
        for _ in range(2):
            d = R(15.0, 34.0)
            standing_leaf(far, stems, cx + side * (HALF + d), y, R(3.0, 15.0), R(3.0, 5.5), FAR, tilt=1.25, stem_w=0.09)
        # ---- flowers: few, in twos and threes
        if rnd.random() < 0.05:
            fx, fd = cx + side * (HALF + R(0.5, 7.0)), None
            for _ in range(rnd.randint(1, 3)):
                flower(flowers, stems, fx + R(-1.2, 1.2), y + R(-1.2, 1.2), R(1.6, 5.2), R(0.5, 0.95), rnd.choice(FLOWER))
        # ---- balls
        if rnd.random() < 0.045:
            big = rnd.random() < 0.4
            ball(balls, threads, (cx + side * (HALF + (R(3, 16) if big else R(-2, 8))), y, R(1.2, 9.0)), R(0.9, 2.0) if big else R(0.22, 0.6), rnd.choice(BALL))
    # ---- now and then a great leaf leans out over the stream, close overhead
    if rnd.random() < 0.035 and y > 2:
        side = rnd.choice((-1, 1))
        foot = Vector((cx + side * (HALF + R(0.5, 2.0)), y, -0.6))
        top = Vector((cx + side * R(0.5, 3.0), y + R(-1, 1), R(4.6, 6.4)))
        leaf(mid_, top, R(2.4, 3.6), rnd.choice(LOW + MID), tilt=R(0.1, 0.4), heading=-1.57 + R(-0.5, 0.5))
        stem(stems, foot, top, rnd.choice(STEM), width=0.11)

leaf_mat = material("leaf", emit=0.32, back=RUST)
ob_far = far.finish(material("leaf_far", emit=0.20, back=C(0.16, 0.26, 0.40)))
for b in (pads, low, mid_, tall):
    b.finish(leaf_mat)
stems.finish(material("stem", emit=0.25))
flowers.finish(material("flower", emit=0.55))
balls.finish(material("ball", emit=0.30))
threads.finish(material("thread", emit=0.1))

# the water: one sheet under everything (there is no land)
bpy.ops.mesh.primitive_plane_add(size=1, location=(0, (Y0 + Y1) * 0.5, 0))
water = bpy.context.object
water.name = "water"
water.scale = (160, Y1 - Y0 + 120, 1)
water.data.materials.append(water_material())

# the boat and the two in it, for scale (placeholders: the game has the real ones)
boat = Batch("boat")
wood, wood_d = C(0.78, 0.44, 0.20), C(0.52, 0.28, 0.14)
by = 1.5
bx = centre_x(by)
prof = [(-1.5, 0.0), (-1.2, 0.5), (-0.4, 0.66), (0.5, 0.62), (1.2, 0.36), (1.6, 0.0)]
rows = []
for py, w in prof:
    rows.append([boat.bm.verts.new((bx - w, by + py, 0.42)), boat.bm.verts.new((bx - w * 0.6, by + py, 0.0)), boat.bm.verts.new((bx + w * 0.6, by + py, 0.0)), boat.bm.verts.new((bx + w, by + py, 0.42))])
for k in range(len(rows) - 1):
    for i in range(3):
        boat.face([rows[k][i], rows[k][i + 1], rows[k + 1][i + 1], rows[k + 1][i]], [wood if i != 1 else wood_d] * 4)
boat.finish(material("boat", emit=0.3), smooth=False)
bpy.ops.mesh.primitive_uv_sphere_add(radius=0.2, location=(bx, by - 0.3, 0.86), segments=12, ring_count=8)
bpy.context.object.data.materials.append(material("hair", emit=0.3))
bpy.context.object.data.materials[0].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = C(0.58, 0.28, 0.16)
bpy.ops.mesh.primitive_cylinder_add(radius=0.19, depth=0.5, location=(bx, by - 0.3, 0.45), vertices=10)
bpy.context.object.data.materials.append(material("coat", emit=0.3))
bpy.context.object.data.materials[0].node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = C(0.80, 0.62, 0.30)
for name in ("hair", "coat"):
    m = bpy.data.materials[name]
    bsdf = m.node_tree.nodes["Principled BSDF"]
    for link in list(bsdf.inputs["Base Color"].links) + list(bsdf.inputs["Emission Color"].links):
        m.node_tree.links.remove(link)
    bsdf.inputs["Emission Color"].default_value = bsdf.inputs["Base Color"].default_value

# ---------------------------------------------------------------- light and air
world = bpy.data.worlds.new("air")
world.use_nodes = True
bg = world.node_tree.nodes["Background"]
bg.inputs["Color"].default_value = C(0.80, 0.93, 0.90)
bg.inputs["Strength"].default_value = 0.9
scene.world = world
world.mist_settings.start = 8.0
world.mist_settings.depth = 80.0
world.mist_settings.falloff = "QUADRATIC"

sun = bpy.data.lights.new("sun", "SUN")
sun.energy = 3.2
sun.color = (1.0, 0.96, 0.82)
sun.angle = math.radians(3)
so = bpy.data.objects.new("sun", sun)
scene.collection.objects.link(so)
so.rotation_euler = (math.radians(52), 0, math.radians(200))        # high, from ahead and a little to the right

cam = bpy.data.cameras.new("boat_cam")
cam.sensor_fit = "VERTICAL"
cam.angle_y = math.radians(44)
co = bpy.data.objects.new("boat_cam", cam)
scene.collection.objects.link(co)
scene.camera = co


def look(pos, target):
    co.location = pos
    co.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()


# ---------------------------------------------------------------- render
r = scene.render
r.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in type(r).bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
r.resolution_x, r.resolution_y, r.resolution_percentage = args.size, args.size * 9 // 16, 100
r.image_settings.file_format = "PNG"
scene.eevee.taa_render_samples = 48
scene.eevee.use_shadows = True
scene.eevee.use_raytracing = True
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"
bpy.context.view_layer.use_pass_mist = True

g = bpy.data.node_groups.new("gouache_post", "CompositorNodeTree")
g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
rl = g.nodes.new("CompositorNodeRLayers")
rl.scene = scene
# the air: with distance everything goes to one pale blue-green
air = g.nodes.new("ShaderNodeMix")
air.data_type = "RGBA"
air.inputs[7].default_value = C(0.74, 0.90, 0.90)
scale = g.nodes.new("ShaderNodeMath")
scale.operation = "MULTIPLY"
scale.inputs[1].default_value = 0.78
g.links.new(rl.outputs["Mist"], scale.inputs[0])
g.links.new(scale.outputs[0], air.inputs[0])
g.links.new(rl.outputs["Image"], air.inputs[6])
kw = g.nodes.new("CompositorNodeKuwahara")
kw.inputs["Type"].default_value = "Anisotropic"
kw.inputs["Size"].default_value = 5
kw.inputs["Uniformity"].default_value = 3
kw.inputs["Sharpness"].default_value = 0.6
kw.inputs["Eccentricity"].default_value = 1.0
g.links.new(air.outputs[2], kw.inputs["Image"])
out = g.nodes.new("NodeGroupOutput")
g.links.new(kw.outputs["Image"], out.inputs[0])
scene.compositing_node_group = g

shots = {
    "boat": ((centre_x(-5) + 0.4, -5.0, 2.1), (centre_x(20), 20.0, 1.9)),
    "low": ((centre_x(30) - 1.5, 30.0, 0.9), (centre_x(52) + 1.0, 52.0, 2.6)),
    "side": ((centre_x(40) - 3.0, 40.0, 1.7), (centre_x(46) + 16.0, 49.0, 2.6)),
}
for name, (pos, target) in shots.items():
    look(pos, target)
    r.filepath = os.path.abspath(f"{args.out}_{name}.png")      # (a relative path lands in the drive's root)
    bpy.ops.render.render(write_still=True)
    print("[scene_layers] wrote", r.filepath)

if args.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    print("[scene_layers] saved", args.blend)
