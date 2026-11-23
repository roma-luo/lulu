"""The stream's lotus world where the stream ends in the gorge's pool: the REAL assets, laid out by the LOTUS_* numbers in
scene_gorge.py's LOOK block, with the stream's Cycles way of lighting them.

Assets (imported once from the FBX files, then instanced):
  Assets/Art/Generated/plant/plant_lotus_disc_v2.fbx, _b, _c, _d   standing leaves (scene_layers.leaf(), radius 1 m, navel at
                                                                      the origin, UV: u = round the leaf, v = navel -> rim)
  Assets/Art/Generated/plant/plant_lotus_disc_pad_v2.fbx           floating pad with its notch
  Assets/Art/Generated/plant/plant_lotus_stem_v1.fbx               the stem tube (1 m tall, radius 1 at the foot); bent here
  Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx             open flower head (vertex colours "Col")
  Assets/Art/Generated/plant/plant_lotus_bud_v2.fbx                bud head (vertex colours "Col")
  Assets/Art/Generated/prop/prop_boat_v1.fbx, prop_oar_v1.fbx       the boat and its oars (vertex colours "Col")
  Assets/Art/Incoming/char_lulu_v02.fbx, char_dog_v01.fbx          Lulu and the dog (Tripo textures), as the river scene uses
How they are lit (Tools/blender/river/cycles_kit.py thin(), PAINTERLY_RECIPE 9): a leaf / stem / petal is one sheet:
Diffuse + Translucent (the light through it tinted towards a saturated yellow-green, dark veins in it), and on shadow rays
a tinted see-through share, so leaves under leaves are a step darker and a leaf with the sun behind it glows. The leaf's
own colour follows scene_layers.py's LEAF_TONES idea: deep at the navel, its layer's light colour towards the rim, a wash,
pale veins on the face, a dark navel dot.
"""
import math
import os
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

G = {}
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
MESHES = {}                 # asset id -> mesh datablock
OBJS = {"leaf": [], "pad": [], "stem": [], "flower": [], "fly": []}   # objects per material kind
REPORT = []


def setup(globs):
    G.clear()
    G.update(globs)


def V(k):
    return G[k]


# ---------------------------------------------------------------- import
def mesh_of(rel, aid):
    """Imports an FBX with one mesh and keeps only its mesh datablock (no object)."""
    if aid in MESHES:
        return MESHES[aid]
    full = os.path.join(REPO, rel)
    if not os.path.exists(full):
        raise SystemExit(f"[lotus] missing asset {full}")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=full)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    ob = next(o for o in new if o.type == "MESH")
    me = ob.data
    me.transform(ob.matrix_world)          # (the importer's axis turn and unit scale live on the object: bake them in)
    me.materials.clear()
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    MESHES[aid] = me
    REPORT.append(rel)
    return me


def bring(rel, name, height=None):
    """An FBX with its own hierarchy (characters, boat), under an empty root; scaled to `height` if given. Returns the
    root, with root["foot"] = the model's lowest z (in the root's frame) after scaling."""
    full = os.path.join(REPO, rel)
    if not os.path.exists(full):
        raise SystemExit(f"[lotus] missing asset {full}")
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=full)
    new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new(name, None)
    bpy.context.scene.collection.objects.link(root)
    for o in new:
        if o.parent is None:
            o.parent = root
    bpy.context.view_layer.update()
    zs = [(o.matrix_world @ Vector(c)).z for o in new if o.type == "MESH" for c in o.bound_box]
    if height and zs and max(zs) - min(zs) > 1e-4:
        s = height / (max(zs) - min(zs))
        root.scale = (s, s, s)
        bpy.context.view_layer.update()
        zs = [(o.matrix_world @ Vector(c)).z for o in new if o.type == "MESH" for c in o.bound_box]
    root["foot"] = min(zs) if zs else 0.0
    REPORT.append(rel)
    return root


def arms_down(root):
    """The robot's rest pose has the arms straight out: turn each upper arm (bone names ending in LeftArm / RightArm) so
    it hangs down and a little out (LULU_ARM_OUT)."""
    arm = next((o for o in root.children_recursive if o.type == "ARMATURE"), None)
    if arm is None:
        return
    bpy.context.view_layer.update()
    inv = arm.matrix_world.to_3x3().inverted()
    for pb in arm.pose.bones:
        nm = pb.name.lower()
        side = 1.0 if nm.endswith("leftarm") else (-1.0 if nm.endswith("rightarm") else 0.0)
        if side == 0.0:
            continue
        cur = (pb.tail - pb.head).normalized()                                  # (armature space)
        wcur = (arm.matrix_world.to_3x3() @ cur).normalized()
        want_w = Vector((math.copysign(V("LULU_ARM_OUT"), wcur.x), 0.0, -1.0)).normalized()
        want = (inv @ want_w).normalized()
        rot = cur.rotation_difference(want).to_matrix().to_4x4()
        m = pb.matrix.copy()
        head = m.to_translation()
        pb.matrix = Matrix.Translation(head) @ rot @ Matrix.Translation(-head) @ m
        bpy.context.view_layer.update()
    REPORT.append(f"(pose: arms lowered on {arm.name})")


def matte(root):
    """The characters' own textured materials, made matte (no metal, little specular)."""
    for o in root.children_recursive:
        if o.type != "MESH":
            continue
        for m in o.data.materials:
            if m is None or not m.node_tree:
                continue
            for nd in m.node_tree.nodes:
                if nd.type == "BSDF_PRINCIPLED":
                    for nm in ("Metallic", "Roughness"):
                        s = nd.inputs[nm]
                        for l in list(s.links):
                            m.node_tree.links.remove(l)
                    nd.inputs["Metallic"].default_value = 0.0
                    nd.inputs["Roughness"].default_value = 0.85
                    try:
                        nd.inputs["Specular IOR Level"].default_value = 0.2
                    except Exception:
                        pass


# ---------------------------------------------------------------- geometry
def stem_into(bm, foot, top, width, bow, rnd):
    """A bent copy of the stem asset from foot to top (quadratic curve bowed sideways by `bow` m), into bmesh bm."""
    src = MESHES["stem"]
    foot, top = Vector(foot), Vector(top)
    axis = top - foot
    side = Vector((-axis.y, axis.x, 0.0))
    if side.length < 1e-6:
        side = Vector((1.0, 0.0, 0.0))
    side.normalize()
    ang = rnd.uniform(0, math.tau)
    bend = (side * math.cos(ang) + Vector((0, 0, 1)).cross(side) * math.sin(ang)) * bow
    bend.z = 0.0
    mid = (foot + top) * 0.5 + bend
    a = Vector((1.0, 0.0, 0.0))
    b = Vector((0.0, 1.0, 0.0))
    uvl = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")    # (before any vertex: a new layer drops them)
    vs = []
    for v in src.vertices:
        t = max(0.0, min(1.0, v.co.z))
        p = foot * (1 - t) ** 2 + mid * 2 * t * (1 - t) + top * t * t
        vs.append(bm.verts.new(p + (a * v.co.x + b * v.co.y) * width))
    for poly in src.polygons:
        try:
            f = bm.faces.new([vs[i] for i in poly.vertices])
        except ValueError:
            continue
        f.smooth = True
        for loop, li in zip(f.loops, poly.loop_indices):
            loop[uvl].uv = src.uv_layers[0].data[li].uv


def place_leaf(variant, at, radius, tilt_deg, toward, layer):
    """A standing leaf: the disc asset at `at` (its navel), its face tilted by tilt_deg towards the horizontal `toward`."""
    me = MESHES[variant]
    ob = bpy.data.objects.new(f"leaf_{layer}", me)
    bpy.context.scene.collection.objects.link(ob)
    dx, dy = toward
    h = math.atan2(dx, -dy)
    ob.rotation_euler = Euler((math.radians(tilt_deg), 0.0, h), "XYZ")
    ob.location = at
    ob.scale = (radius, radius, radius)
    ob["layer"] = layer
    OBJS["leaf"].append(ob)
    return ob


def place_head(kind, at, size, lean, heading):
    me = MESHES[kind]
    ob = bpy.data.objects.new(kind, me)
    bpy.context.scene.collection.objects.link(ob)
    ob.location = at
    ob.scale = (size, size, size)
    ob.rotation_euler = Euler((math.radians(lean), 0.0, heading), "XYZ")
    OBJS["flower"].append(ob)
    return ob


def world_at(s, u):
    px, py = G["PATH"].point(s)
    tx, ty = G["PATH"].tangent(s)
    return float(px - u * ty), float(py + u * tx)


def floor_z(x, y):
    import numpy as np
    return float(G["floor_eval"](np.array([x]), np.array([y]))[0][0])


# ---------------------------------------------------------------- the layout
def build():
    WZ = V("WATER_Z")
    disc = ["disc", "disc_b", "disc_c", "disc_d"]
    for aid in disc:
        mesh_of(f"Assets/Art/Generated/plant/plant_lotus_{aid}_v2.fbx", aid)
    mesh_of("Assets/Art/Generated/plant/plant_lotus_disc_pad_v2.fbx", "pad")
    mesh_of("Assets/Art/Generated/plant/plant_lotus_stem_v1.fbx", "stem")
    mesh_of("Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx", "flower")
    mesh_of("Assets/Art/Generated/plant/plant_lotus_bud_v2.fbx", "bud")
    rnd = random.Random(V("LOTUS_SEED"))
    bm = bmesh.new()
    n_leaf = n_fl = 0

    def plant(x, y, navel_h, radius, tilt, toward, layer, foot_z=None):
        nonlocal n_leaf
        fz = floor_z(x, y) if foot_z is None else foot_z
        lean = Vector((rnd.uniform(-1, 1), rnd.uniform(-1, 1), 0.0)) * navel_h * V("LOTUS_LEAN")
        top = Vector((x, y, WZ + navel_h)) + lean
        stem_into(bm, (x, y, min(fz, WZ) - 0.2), top - Vector((0, 0, radius * 0.02)), V("LOTUS_STEM_W") * (0.6 + 0.25 * radius),
                  navel_h * V("LOTUS_STEM_BOW"), rnd)
        place_leaf(rnd.choice(disc), top, radius, tilt, toward, layer)
        n_leaf += 1

    def head(x, y, height, size, bud):
        nonlocal n_fl
        top = Vector((x, y, WZ + height))
        stem_into(bm, (x, y, min(floor_z(x, y), WZ) - 0.2), top, V("LOTUS_STEM_W") * 0.7, height * V("LOTUS_STEM_BOW"), rnd)
        place_head("bud" if bud else "flower", top, size, rnd.uniform(-12, 12), rnd.uniform(0, math.tau))
        n_fl += 1

    # standing clusters
    for (s, u, rs, ru, count, hr, rr, flowers, buds) in V("LOTUS_CLUSTERS"):
        cx, cy = world_at(s, u)
        placed = 0
        tries = 0
        while placed < count and tries < count * 20:
            tries += 1
            # irregular: clumped (a few sub-centres), sizes spread wide (power law)
            ss = s + rnd.gauss(0, rs * 0.5)
            uu = u + rnd.gauss(0, ru * 0.5)
            x, y = world_at(ss, uu)
            if floor_z(x, y) > WZ + V("LOTUS_MAX_BANK"):
                continue
            k = rnd.random() ** V("LOTUS_SIZE_POW")
            radius = rr[0] + (rr[1] - rr[0]) * k
            h = hr[0] + (hr[1] - hr[0]) * (0.35 * k + 0.65 * rnd.random())
            # faces turned to the open water (towards the line) and a little to the light, as the stream's
            to_line = Vector((cx - x, cy - y, 0.0))
            px, py = world_at(ss, 0.0)
            to_line = Vector((px - x, py - y, 0.0))
            to_line = to_line.normalized() if to_line.length > 1e-3 else Vector((0, 1, 0))
            tilt = rnd.uniform(*V("LOTUS_TILT"))
            layer = "TALL" if h > V("LOTUS_TALL_AT") else ("LOW" if h < V("LOTUS_LOW_AT") else "MID")
            plant(x, y, h, radius, tilt, (to_line.x, to_line.y), layer)
            placed += 1
        for i in range(flowers + buds):
            ss = s + rnd.gauss(0, rs * 0.45)
            uu = u + rnd.gauss(0, ru * 0.45)
            x, y = world_at(ss, uu)
            if floor_z(x, y) > WZ + V("LOTUS_MAX_BANK"):
                continue
            bud = i >= flowers
            fh = rnd.uniform(*V("LOTUS_FLOWER_H"))
            fs = rnd.uniform(*V("LOTUS_FLOWER_SIZE")) * (0.7 if bud else 1.0)
            head(x, y, fh, fs, bud)
    # framing leaves (by hand, per shot composition): (s, u, navel height, radius, tilt deg)
    for (s, u, h, r, tilt) in V("LOTUS_FRAME"):
        x, y = world_at(s, u)
        px, py = world_at(s, 0.0)
        d = Vector((px - x, py - y, 0.0))
        d = d.normalized() if d.length > 1e-3 else Vector((0, 1, 0))
        plant(x, y, h, r, tilt, (d.x, d.y), "NEAR")
    for (s, u, h, size, bud) in V("LOTUS_FRAME_FLOWERS"):
        x, y = world_at(s, u)
        head(x, y, h, size, bud)
    me = bpy.data.meshes.new("lotus_stems")
    bm.to_mesh(me)
    bm.free()
    st = bpy.data.objects.new("lotus_stems", me)
    bpy.context.scene.collection.objects.link(st)
    OBJS["stem"].append(st)
    # floating pads: thinning out along s
    pbm = bmesh.new()
    uvl = pbm.loops.layers.uv.new("UVMap")
    seedl = pbm.verts.layers.float.new("pad_rand")
    n_pad = 0
    pad_me = MESHES["pad"]
    for (s0, s1, count, ushare, r0, r1, thin) in V("LOTUS_PADS"):
        for _ in range(count):
            q = rnd.random() ** thin                           # (thin > 1: crowded at s0, fewer towards s1)
            s = s0 + (s1 - s0) * q
            hw = float(G["HW"](s))
            u = rnd.uniform(-1, 1) * hw * ushare
            x, y = world_at(s, u)
            fz = floor_z(x, y)
            if fz > WZ - 0.15:
                continue
            r = r0 + (r1 - r0) * rnd.random() ** 1.8
            mat = Matrix.Translation((x, y, WZ + 0.015)) @ Matrix.Rotation(rnd.uniform(0, math.tau), 4, "Z") @ \
                Matrix.Rotation(rnd.uniform(-0.03, 0.03), 4, "X") @ Matrix.Scale(r, 4)
            vs = [pbm.verts.new(mat @ v.co) for v in pad_me.vertices]
            pr = rnd.random()
            for v in vs:
                v[seedl] = pr
            for poly in pad_me.polygons:
                try:
                    f = pbm.faces.new([vs[i] for i in poly.vertices])
                except ValueError:
                    continue
                f.smooth = True
                for loop, li in zip(f.loops, poly.loop_indices):
                    loop[uvl].uv = pad_me.uv_layers[0].data[li].uv
            n_pad += 1
            # its stem going down into the water (seen through the clear water near the camera)
            if s < V("LOTUS_PAD_STEM_S"):
                down = max(min(fz, WZ - 0.3), WZ - V("LOTUS_PAD_STEM_DEPTH"))
                foot = (x + rnd.uniform(-0.8, 0.8), y + rnd.uniform(-0.8, 0.8), down)
                sbm = bm_stems_under
                stem_into(sbm, foot, (x, y, WZ + 0.01), V("LOTUS_STEM_W") * 0.35, 0.3, rnd)
    pme = bpy.data.meshes.new("lotus_pads")
    pbm.to_mesh(pme)
    pbm.free()
    pob = bpy.data.objects.new("lotus_pads", pme)
    bpy.context.scene.collection.objects.link(pob)
    OBJS["pad"].append(pob)
    # fireflies: a few warm points among the leaves
    fbm = bmesh.new()
    for (s, u, rs, ru, count, hr, rr, flowers, buds) in V("LOTUS_CLUSTERS")[:V("FIREFLY_CLUSTERS")]:
        for _ in range(V("FIREFLY_PER")):
            x, y = world_at(s + rnd.gauss(0, rs * 0.6), u + rnd.gauss(0, ru * 0.6))
            res = bmesh.ops.create_uvsphere(fbm, u_segments=6, v_segments=4, radius=V("FIREFLY_R"))
            z = WZ + rnd.uniform(*V("FIREFLY_H"))
            for v in res["verts"]:
                v.co += Vector((x, y, z))
    fme = bpy.data.meshes.new("fireflies")
    fbm.to_mesh(fme)
    fbm.free()
    fob = bpy.data.objects.new("fireflies", fme)
    bpy.context.scene.collection.objects.link(fob)
    fob.visible_shadow = False
    OBJS["fly"].append(fob)
    print(f"[lotus] {n_leaf} standing leaves, {n_fl} flowers and buds, {n_pad} pads")


bm_stems_under = None


def build_all():
    global bm_stems_under
    bm_stems_under = bmesh.new()
    build()
    me = bpy.data.meshes.new("pad_stems")
    bm_stems_under.to_mesh(me)
    bm_stems_under.free()
    ob = bpy.data.objects.new("pad_stems", me)
    bpy.context.scene.collection.objects.link(ob)
    OBJS["stem"].append(ob)
    lotus_sun()


def lotus_sun():
    """LOTUS_SUN > 0: a sun that lights only the lotus and is shadowed only by the lotus (light + shadow linking)."""
    if V("LOTUS_SUN") <= 0:
        return None
    coll = bpy.data.collections.new("lotus_linked")
    for k in ("leaf", "pad", "stem", "flower"):
        for ob in OBJS[k]:
            coll.objects.link(ob)
    li = bpy.data.lights.new("lotus_sun", "SUN")
    li.energy = V("LOTUS_SUN")
    li.color = V("LOTUS_SUN_COLOUR")
    li.angle = math.radians(3.0)
    ob = bpy.data.objects.new("lotus_sun", li)
    bpy.context.scene.collection.objects.link(ob)
    az, el = V("LOTUS_SUN_DIR")
    ob.rotation_euler = G["sky_dir"](az, el).to_track_quat("Z", "Y").to_euler()
    ob.light_linking.receiver_collection = coll
    ob.light_linking.blocker_collection = coll
    if hasattr(ob, "visible_glossy"):
        ob.visible_glossy = False
    print(f"[lotus] lotus-only sun {V('LOTUS_SUN')} from {V('LOTUS_SUN_DIR')}")
    return ob


def build_props():
    """The boat (with its oars) under the root "boat", Lulu under "lulu", the dog under "dog"."""
    boat = bpy.data.objects.new("boat", None)
    bpy.context.scene.collection.objects.link(boat)
    hull = bring("Assets/Art/Generated/prop/prop_boat_v1.fbx", "boat_hull")
    hull.parent = boat
    hull.location = (0.0, 0.0, V("BOAT_SINK"))
    wood = boat_material()
    for s in (-1, 1):
        oar = bring("Assets/Art/Generated/prop/prop_oar_v1.fbx", "oar")
        oar.parent = boat
        oar.location = (-s * 0.6, 0.15, V("BOAT_SINK") + 0.33)
        oar.rotation_euler = (0.0, 0.0, s * V("OAR_SPREAD"))
        for o in [oar] + list(oar.children_recursive):
            if o.type == "MESH":
                o.data.materials.clear()
                o.data.materials.append(wood)
    for o in hull.children_recursive:
        if o.type == "MESH":
            o.data.materials.clear()
            o.data.materials.append(wood)
    lulu = bring("Assets/Art/Incoming/char_lulu_v03.fbx", "lulu", height=None)
    arms_down(lulu)
    # (height after the arms are down: measure again)
    bpy.context.view_layer.update()
    ms = [o for o in lulu.children_recursive if o.type == "MESH"]
    dg = bpy.context.evaluated_depsgraph_get()
    zs = []
    for o in ms:
        ev = o.evaluated_get(dg)
        zs += [(ev.matrix_world @ v.co).z for v in ev.to_mesh().vertices]
        ev.to_mesh_clear()
    k = V("LULU_H") / max(max(zs) - min(zs), 1e-3)
    lulu.scale = (k, k, k)
    lulu["foot"] = min(zs) * k
    matte(lulu)
    dog = bring("Assets/Art/Incoming/char_dog_v01.fbx", "dog", height=V("DOG_H"))
    matte(dog)
    return boat, lulu, dog


# ---------------------------------------------------------------- materials (Cycles, the stream's thin sheet)
def thin(n, alb, trans, tint, tmix, gain, spass, stint, vein_line=None, vein_dark=0.0):
    diff = n.new("ShaderNodeBsdfDiffuse")
    n.link(alb, diff.inputs["Color"])
    tcol = n.scale(n.mixc(tmix, alb, G["S"](tint)), gain)
    if vein_line is not None and vein_dark > 0:
        tcol = n.scale(tcol, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", vein_line, vein_dark)))
    tr = n.new("ShaderNodeBsdfTranslucent")
    n.link(tcol, tr.inputs["Color"])
    mx = n.new("ShaderNodeMixShader")
    n.link(trans, mx.inputs[0])
    n.t.links.new(diff.outputs[0], mx.inputs[1])
    n.t.links.new(tr.outputs[0], mx.inputs[2])
    body = mx.outputs[0]
    if spass > 0:
        see = n.new("ShaderNodeBsdfTransparent")
        see.inputs["Color"].default_value = G["S"](stint)
        lp = n.new("ShaderNodeLightPath")
        m2 = n.new("ShaderNodeMixShader")
        n.link(n.math("MULTIPLY", lp.outputs["Is Shadow Ray"], spass), m2.inputs[0])
        n.t.links.new(body, m2.inputs[1])
        n.t.links.new(see.outputs[0], m2.inputs[2])
        body = m2.outputs[0]
    return body


def leaf_colour(n, tones_dark, tones_light, pad=False):
    """The leaf's own colour from its UV (navel deep -> rim light), a wash, pale veins, a dark navel; per-leaf tone from
    Object Info Random (standing leaves) or the pad_rand attribute (pads, one mesh)."""
    S = G["S"]
    uv = n.new("ShaderNodeUVMap", uv_map="UVMap")
    sep = n.sep(uv.outputs["UV"])
    u, v = sep["X"], sep["Y"]
    if pad:
        rr = n.attr("pad_rand")
    else:
        rr = n.new("ShaderNodeObjectInfo").outputs["Random"]
    deep = n.mixc(rr, S(tones_dark[0]), S(tones_dark[1]))
    light = n.mixc(n.math("FRACT", n.math("MULTIPLY", rr, 7.31)), S(tones_light[0]), S(tones_light[1]))
    tc = n.new("ShaderNodeTexCoord")
    off = n.new("ShaderNodeVectorMath", operation="ADD")
    n.link(tc.outputs["Object"], off.inputs[0])
    n.link(n.scale((7.0, 3.0, 5.0), rr), off.inputs[1])
    wash = n.math("SUBTRACT", n.noise(off.outputs[0], V("LEAF_WASH_SCALE"), 3.0), 0.5)
    f = n.math("ADD", v, n.math("MULTIPLY", wash, V("LEAF_WASH")))
    f = n.math("ADD", f, n.math("MULTIPLY", n.math("SUBTRACT", n.math("FRACT", n.math("MULTIPLY", rr, 3.17)), 0.5), V("LEAF_SHIFT")))
    col = n.mixc(n.ramp(f, V("LEAF_DARK_AT"), V("LEAF_LIGHT_AT")), deep, light)
    if pad:
        # soft darker and yellower patches
        pz = n.noise(off.outputs[0], V("PAD_PATCH_SCALE"), 2.0)
        col = n.mixc(n.math("MULTIPLY", n.ramp(pz, 0.55, 0.7), V("PAD_PATCH")), col, n.scale(col, 0.7))
        col = n.mixc(n.math("MULTIPLY", n.ramp(pz, 0.42, 0.3), V("PAD_PATCH")), col, S(V("PAD_YELLOW")))
    fr = n.math("FRACT", n.math("MULTIPLY", u, float(V("LEAF_VEINS"))))
    d = n.math("MINIMUM", fr, n.math("SUBTRACT", 1.0, fr))
    w = V("LEAF_VEIN_WIDTH") * 0.5
    line = n.math("MULTIPLY", n.ramp(d, w, w * 0.4), n.ramp(v, 0.05, 0.14))
    col = n.mixc(n.math("MULTIPLY", line, V("LEAF_VEIN_PALE")), col, n.addc(n.scale(col, 0.75), S((0.25, 0.28, 0.18))))
    col = n.scale(col, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", n.ramp(v, 0.07, 0.035), V("LEAF_NAVEL_DARK"))))
    return col, line


def leaf_material(tm, name, layer, pad=False):
    m, n = G["new_material"](name)
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    tones = V("LOTUS_TONES")[layer]
    col, line = leaf_colour(n, (tones[0], tones[1]), (tones[2], tones[3]), pad=pad)
    body = thin(n, col, V("PAD_TRANS") if pad else V("LEAF_TRANS"), V("LEAF_TRANS_TINT"), V("LEAF_TRANS_MIX"),
                V("LEAF_TRANS_GAIN"), 0.0 if pad else V("LEAF_SHADOW_PASS"), V("LEAF_SHADOW_TINT"), line, V("LEAF_VEIN_DARK"))
    n.t.links.new(G["air"](n, geo, lp, body, *tm["air"]), out.inputs["Surface"])
    m.use_backface_culling = False
    return m


def stem_material(tm):
    m, n = G["new_material"]("lotus_stem")
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    body = thin(n, G["S"](V("LOTUS_STEM_COLOUR")), V("STEM_TRANS"), V("LEAF_TRANS_TINT"), V("LEAF_TRANS_MIX"),
                V("LEAF_TRANS_GAIN"), V("LEAF_SHADOW_PASS") * 0.5, V("LEAF_SHADOW_TINT"))
    n.t.links.new(G["air"](n, geo, lp, body, *tm["air"]), out.inputs["Surface"])
    return m


def flower_material(tm):
    m, n = G["new_material"]("lotus_flower")
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    tip = n.new("ShaderNodeVertexColor", layer_name="Tip")
    tr_ = n.sep(tip.outputs["Color"])
    alb = n.scale(n.mixc(n.ramp(tr_["X"], 0.05, 0.9), G["S"](V("FLOWER_INNER")), G["S"](V("FLOWER_OUTER"))), V("FLOWER_GAIN"))
    body = thin(n, alb, V("FLOWER_TRANS"), V("FLOWER_TRANS_TINT"), V("FLOWER_TRANS_MIX"), V("FLOWER_TRANS_GAIN"),
                V("FLOWER_SHADOW_PASS"), V("FLOWER_SHADOW_TINT"))
    n.t.links.new(G["air"](n, geo, lp, body, *tm["air"]), out.inputs["Surface"])
    m.use_backface_culling = False
    return m


def boat_material():
    m, n = G["new_material"]("lotus_boat")
    out = n.new("ShaderNodeOutputMaterial")
    vc = n.new("ShaderNodeVertexColor", layer_name="Col")
    lum = n.new("ShaderNodeRGBToBW")
    n.link(vc.outputs["Color"], lum.inputs[0])
    tinted = n.scale(G["S"](V("BOAT_TINT")), n.math("MULTIPLY", n.ramp(lum.outputs[0], 0.0, 0.5, 0.35, 1.0), 1.0))
    col = n.mixc(V("BOAT_TINT_MIX"), vc.outputs["Color"], tinted)
    bs = n.new("ShaderNodeBsdfDiffuse")
    n.link(col, bs.inputs["Color"])
    n.t.links.new(bs.outputs[0], out.inputs["Surface"])
    return m


def fly_material():
    m, n = G["new_material"]("lotus_firefly")
    out = n.new("ShaderNodeOutputMaterial")
    n.t.links.new(n.emit(G["S"](V("FIREFLY_COLOUR")), V("FIREFLY_BRIGHT")), out.inputs["Surface"])
    return m


def apply_materials(tm):
    """(Re)builds the lotus materials for this time of day (the air follows the sky) and assigns them."""
    mats = {lay: leaf_material(tm, "lotus_leaf_" + lay, lay) for lay in ("NEAR", "LOW", "MID", "TALL")}
    # standing leaves share meshes: give each object its own slot linked to the object
    for ob in OBJS["leaf"]:
        if len(ob.data.materials) == 0:
            ob.data.materials.append(None)
        ob.material_slots[0].link = "OBJECT"
        ob.material_slots[0].material = mats[ob["layer"]]
    pm = leaf_material(tm, "lotus_pad", "PAD", pad=True)
    for ob in OBJS["pad"]:
        ob.data.materials.clear()
        ob.data.materials.append(pm)
    sm = stem_material(tm)
    for ob in OBJS["stem"]:
        ob.data.materials.clear()
        ob.data.materials.append(sm)
    fm = flower_material(tm)
    for ob in OBJS["flower"]:
        if len(ob.data.materials) == 0:
            ob.data.materials.append(None)
        ob.material_slots[0].link = "OBJECT"
        ob.material_slots[0].material = fm
    fl = fly_material()
    for ob in OBJS["fly"]:
        ob.data.materials.clear()
        ob.data.materials.append(fl)
