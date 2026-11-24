"""The stream's lotus where the stream ends in the gorge's pool: the stream's own assets, the stream's own layout recipe, and
the stream's own Cycles materials (Docs/art/STREAM_LOOK_GUIDE.md: "新场景的植物和水直接用它").

What is REUSED, not rewritten (2026-11-23):
  * Tools/blender/river/cycles_kit.py is IMPORTED as a module (it only defines functions; it reads its numbers through
    setup(globs)): convert() gives every lotus material the stream's Cycles body (thin(): diffuse + translucent with dark
    veins, tinted see-through on shadow rays; solid() for the boat and fish; fog(): the stream's air over the water and the
    water's colour under it); water_surface() is the pool's water inside the lotus zone (glass + the lit matte share that
    the leaves' shadows fall on), set_scatter() / set_rings() as the stream's cameras above the water set them.
  * Its numbers: Tools/blender/river/scene_underwater.py's LOOK block with its STREAM block laid over it (the stream above
    the water, as `--stream` does), READ with ast (the script itself builds and renders the river when run, so it cannot be
    imported).
  * The leaves' own colours and the layer recipe: Tools/blender/river/scene_layers.py's LOOK block (LEAF_TONES, FLAT_TONES,
    LEAF_DARK_AT / LIGHT_AT / NOISE / SHIFT, STEM, REED, FLOWER_INNER / OUTER), READ with ast for the same reason, and its
    per-bank layer recipe (near / low / mid / tall / far leaves, pads, flowers, reeds, the roof leaves; the numbers are in
    LOTUS_LAYERS etc. in scene_gorge.py's LOOK block, each with the scene_layers.py line it comes from).
  * The fish: scene_underwater.py's FISH3D way (the generated goldfish GLBs of FISH3D_MODELS, the head found from the shape,
    schools strung along a bending line), copied here because that script cannot be imported.
Assets (FBX / GLB, instanced): plant_lotus_disc_v2 (+ _b, _c, _d), plant_lotus_disc_pad_v2, plant_lotus_stem_v1,
plant_lotus_flower_v2, plant_lotus_bud_v2, plant_cattail_v1 (+ _b), prop_boat_v1, prop_oar_v1, char_lulu_v03 (the robot Lulu
the game uses), char_dog_v01; 01_source/generated/assets/fish_goldfish/fish_goldfish_a.glb, _c.glb.
"""
import ast
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

G = {}
HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
RIVER = os.path.join(REPO, "Tools", "blender", "river")
W12 = os.path.abspath(os.path.join(REPO, "..", ".."))
if RIVER not in sys.path:
    sys.path.insert(0, RIVER)
import cycles_kit as K  # noqa: E402  (the stream's own; read only)

MESHES = {}
OBJS = {"leaf": [], "pad": [], "stem": [], "flower": [], "fly": [], "reed": [], "fish": [], "boat": []}
REPORT = []
KG = {}                     # the kit's numbers: scene_underwater.py LOOK + STREAM (cycles_kit reads these)
LAY = {}                    # scene_layers.py's LOOK block (read)
FISH_MODELS = []
WATER_MATS = []


# ---------------------------------------------------------------- the river scripts' numbers, read, not run
def _eval(nd):
    if isinstance(nd, ast.Call) and isinstance(nd.func, ast.Name) and nd.func.id == "C":
        return tuple(ast.literal_eval(a) for a in nd.args)
    if isinstance(nd, (ast.List, ast.Tuple)):
        v = [_eval(e) for e in nd.elts]
        return v if isinstance(nd, ast.List) else tuple(v)
    if isinstance(nd, ast.Dict):
        return {ast.literal_eval(k): _eval(v) for k, v in zip(nd.keys, nd.values)}
    return ast.literal_eval(nd)


def look_of(path):
    """Every top-level UPPERCASE assignment of a script whose value is a literal (or C(r, g, b) colours): read, not run."""
    with open(path, encoding="utf-8") as f:
        tree = ast.parse(f.read())
    out = {}
    for nd in tree.body:
        if isinstance(nd, ast.Assign) and len(nd.targets) == 1 and isinstance(nd.targets[0], ast.Name):
            k = nd.targets[0].id
            if k.isupper():
                try:
                    out[k] = _eval(nd.value)
                except Exception:
                    pass
    return out


def setup(globs):
    G.clear()
    G.update(globs)
    uw = look_of(os.path.join(RIVER, "scene_underwater.py"))
    KG.clear()
    KG.update(uw)
    KG.update(uw["STREAM"])                 # the stream above the water (scene_underwater.py --stream)
    KG["_AIR_STREAM"] = KG["AIR"]
    LAY.clear()
    LAY.update(look_of(os.path.join(RIVER, "scene_layers.py")))
    K.setup(KG)
    REPORT.append("numbers: scene_underwater.py LOOK + STREAM (" + ", ".join(f"{k} {KG[k]}" for k in (
        "LEAF_TRANS", "LEAF_TRANS_MIX", "LEAF_TRANS_GAIN", "LEAF_SHADOW_TINT", "FLOWER_TRANS_TINT", "FLOWER_TRANS_GAIN",
        "AIR", "AIR_START", "AIR_DIST", "AIR_LOW", "AIR_COLOUR", "DESC_WATER_SCATTER", "DESC_WATER_MURK")) + ")")


def V(k):
    return G[k]


def kit_for_shot(sun_az, sun_el, air_scale):
    """Per shot: the kit's sun direction (its water glow) and the stream's air, scaled for this camera."""
    KG["SUN_AZ"], KG["SUN_ELEV"] = sun_az, sun_el
    KG["AIR"] = KG["_AIR_STREAM"] * air_scale


# ---------------------------------------------------------------- import
def mesh_of(rel, aid):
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
    """The robot's rest pose has the arms straight out: each upper arm turned to hang down and a little out."""
    arm = next((o for o in root.children_recursive if o.type == "ARMATURE"), None)
    if arm is None:
        return
    bpy.context.view_layer.update()
    inv = arm.matrix_world.to_3x3().inverted()
    for pb in arm.pose.bones:
        nm = pb.name.lower()
        if not (nm.endswith("leftarm") or nm.endswith("rightarm")):
            continue
        cur = (pb.tail - pb.head).normalized()
        wcur = (arm.matrix_world.to_3x3() @ cur).normalized()
        want = (inv @ Vector((math.copysign(V("LULU_ARM_OUT"), wcur.x), 0.0, -1.0)).normalized()).normalized()
        rot = cur.rotation_difference(want).to_matrix().to_4x4()
        m = pb.matrix.copy()
        head = m.to_translation()
        pb.matrix = Matrix.Translation(head) @ rot @ Matrix.Translation(-head) @ m
        bpy.context.view_layer.update()


def matte(root):
    for o in root.children_recursive:
        if o.type != "MESH":
            continue
        for m in o.data.materials:
            if m is None or not m.node_tree:
                continue
            for nd in m.node_tree.nodes:
                if nd.type == "BSDF_PRINCIPLED":
                    for nm in ("Metallic", "Roughness"):
                        for l in list(nd.inputs[nm].links):
                            m.node_tree.links.remove(l)
                    nd.inputs["Metallic"].default_value = 0.0
                    nd.inputs["Roughness"].default_value = 0.85
                    try:
                        nd.inputs["Specular IOR Level"].default_value = 0.2
                    except Exception:
                        pass


# ---------------------------------------------------------------- geometry
def stem_into(bm, foot, top, width, bow, rnd):
    """A bent copy of the stem asset from foot (on the bed) to top, into bmesh bm."""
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
    uvl = bm.loops.layers.uv.active or bm.loops.layers.uv.new("UVMap")    # (before any vertex: a new layer drops them)
    vs = []
    for v in src.vertices:
        t = max(0.0, min(1.0, v.co.z))
        p = foot * (1 - t) ** 2 + mid * 2 * t * (1 - t) + top * t * t
        vs.append(bm.verts.new(p + Vector((v.co.x, v.co.y, 0.0)) * width))
    for poly in src.polygons:
        try:
            f = bm.faces.new([vs[i] for i in poly.vertices])
        except ValueError:
            continue
        f.smooth = True
        for loop, li in zip(f.loops, poly.loop_indices):
            loop[uvl].uv = src.uv_layers[0].data[li].uv


def world_at(s, u):
    px, py = G["PATH"].point(s)
    tx, ty = G["PATH"].tangent(s)
    return float(px - u * ty), float(py + u * tx)


def su_dir(s, du, ds):
    """A horizontal direction given in the line's frame (du across, + = left; ds along) as world (x, y)."""
    tx, ty = G["PATH"].tangent(s)
    tx, ty = float(tx), float(ty)
    return (-du * ty + ds * tx, du * tx + ds * ty)


def floor_z(x, y):
    import numpy as np
    return float(G["floor_eval"](np.array([x]), np.array([y]))[0][0])


class Spacing:
    """No leaf through another: a leaf is refused if another's navel is within LOTUS_SEP x (r1 + r2) across and within
    LOTUS_SEP_DZ in height (layers at different heights may overlap; sheets at one height may not cut each other)."""

    def __init__(self, cell=6.0):
        self.cell, self.grid = cell, {}

    def ok(self, p, r):
        cx, cy = int(p.x // self.cell), int(p.y // self.cell)
        for i in range(cx - 2, cx + 3):
            for j in range(cy - 2, cy + 3):
                for q, rq in self.grid.get((i, j), ()):
                    if abs(q.z - p.z) < V("LOTUS_SEP_DZ") and (Vector((q.x - p.x, q.y - p.y))).length < V("LOTUS_SEP") * (r + rq):
                        return False
        return True

    def add(self, p, r):
        self.grid.setdefault((int(p.x // self.cell), int(p.y // self.cell)), []).append((p.copy(), r))


class Opening:
    """The pool camera's opening: nothing tall may stand inside the cone round its view axis (LOTUS_OPEN half angles), so
    the open water, the cliffs and the gap show through the canopy."""

    def __init__(self):
        sh = G["SHOTS"]["pool"]
        cx, cy, cz, _, _ = G["ground_at"](sh["cam"][0], sh["cam"][1])
        lx, ly, lz, _, _ = G["ground_at"](sh["look"][0], sh["look"][1])
        self.c = Vector((cx, cy, cz + sh["cam"][2]))
        self.f = (Vector((lx, ly, lz + sh["look"][2])) - self.c).normalized()
        self.r = self.f.cross(Vector((0, 0, 1))).normalized()
        self.u = self.r.cross(self.f).normalized()

    def blocks(self, p, radius):
        h, v = V("LOTUS_OPEN")
        d = p - self.c
        fw = d.dot(self.f)
        if fw <= 0.5:
            return False
        ar = math.degrees(math.atan(radius * V("LOTUS_OPEN_EDGE") / fw))
        ax = math.degrees(math.atan2(d.dot(self.r), fw))
        ay = math.degrees(math.atan2(d.dot(self.u), fw))
        return abs(ax) < h + ar and ay > -v - ar and ay < v + ar


def place_leaf(variant, at, radius, tilt_deg, toward, layer, tone):
    me = MESHES[variant]
    ob = bpy.data.objects.new(f"leaf_{layer}", me)
    bpy.context.scene.collection.objects.link(ob)
    dx, dy = toward
    ob.rotation_euler = Euler((math.radians(tilt_deg), 0.0, math.atan2(dx, -dy)), "XYZ")
    ob.location = at
    ob.scale = (radius, radius, radius)
    ob["layer"] = layer
    ob["tone"] = tone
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


# ---------------------------------------------------------------- the layout (scene_layers.py's recipe, along the lane)
def lane(s):
    ks = V("LOTUS_LANE")
    return float(G["np"].interp(s, [k[0] for k in ks], [k[1] for k in ks]))


def density(s):
    a, b = V("LOTUS_FADE")
    return 1.0 - G["sstep"](a, b, s)


def build():
    WZ = V("WATER_Z")
    disc = ["disc", "disc_b", "disc_c", "disc_d"]
    for aid in disc:
        mesh_of(f"Assets/Art/Generated/plant/plant_lotus_{aid}_v2.fbx", aid)
    mesh_of("Assets/Art/Generated/plant/plant_lotus_disc_pad_v2.fbx", "pad")
    mesh_of("Assets/Art/Generated/plant/plant_lotus_stem_v1.fbx", "stem")
    mesh_of("Assets/Art/Generated/plant/plant_lotus_flower_v2.fbx", "flower")
    mesh_of("Assets/Art/Generated/plant/plant_lotus_bud_v2.fbx", "bud")
    reeds = [mesh_of("Assets/Art/Generated/plant/plant_cattail_v1.fbx", "cattail"),
             mesh_of("Assets/Art/Generated/plant/plant_cattail_b_v1.fbx", "cattail_b")]
    rnd = random.Random(V("LOTUS_SEED"))
    R = rnd.uniform
    sp = Spacing()
    op = Opening()
    bm = bmesh.new()
    pbm = bmesh.new()
    puv = pbm.loops.layers.uv.new("UVMap")
    prand = pbm.verts.layers.float.new("pad_rand")
    count = {"leaf": 0, "refused": 0, "open": 0, "flower": 0, "pad": 0, "reed": 0}
    pad_me = MESHES["pad"]

    def bank_ok(s, u):
        return abs(u) < float(G["HW"](s)) - 2.0

    def leaf_at(s, u, h, r, tilt_rad, layer, face_down=0.0, heading=None, foot_u=None):
        """scene_layers.standing_leaf(): navel at (s, u, h) with a small lean, faced towards the lane and down the line.
        foot_u: the stem rises from there instead of from under the navel (the roof leaves lean out from the bank)."""
        if not bank_ok(s, u):
            return
        x, y = world_at(s, u)
        fx_, fy_ = world_at(s, foot_u) if foot_u is not None else (x, y)
        off = Vector((R(-1, 1), R(-1, 1), 0)) * 0.5 * h * 0.25
        top = Vector((x, y, WZ + h)) + off
        if op.blocks(top, r):
            count["open"] += 1
            return
        if not sp.ok(top, r):
            count["refused"] += 1
            return
        sp.add(top, r)
        fz = floor_z(fx_, fy_)
        stem_into(bm, (fx_, fy_, min(fz, WZ) - 0.3), top + Vector((0, 0, -0.04)), V("LOTUS_STEM_W") * (0.7 + r * 0.25),
                  h * V("LOTUS_STEM_BOW"), rnd)
        if heading is None:
            to_lane = -1.0 if u > 0 else 1.0
            ang = math.atan2(-6.0, to_lane * max(abs(u) - 0.0, 1.0)) + R(-0.7, 0.7)       # (scene_layers: atan2(-6, cx - x))
            du, ds = math.cos(ang), math.sin(ang)
            heading = su_dir(s, du * (1 if u < 0 else 1), ds)
        tones = LAY["FLAT_TONES"].get(layer) or LAY["FLAT_TONES"]["MID"]
        place_leaf(rnd.choice(disc), top, r, math.degrees(tilt_rad * R(0.5, 1.2)), heading, layer, rnd.randrange(len(tones)))
        count["leaf"] += 1

    def flower_at(s, u, h, size, bud):
        if not bank_ok(s, u):
            return
        x, y = world_at(s, u)
        top = Vector((x, y, WZ + h))
        if op.blocks(top, size * 0.5):
            return
        stem_into(bm, (x, y, min(floor_z(x, y), WZ) - 0.3), top, V("LOTUS_STEM_W") * 0.7, h * V("LOTUS_STEM_BOW"), rnd)
        place_head("bud" if bud else "flower", top, size, R(-12, 12), R(0, math.tau))
        count["flower"] += 1

    def pad_at(x, y, r):
        fz = floor_z(x, y)
        if fz > WZ - 0.15:
            return
        mat = Matrix.Translation((x, y, WZ + 0.02 + R(0, 0.012))) @ Matrix.Rotation(R(0, math.tau), 4, "Z") @ Matrix.Scale(r, 4)
        vs = [pbm.verts.new(mat @ v.co) for v in pad_me.vertices]
        pr = rnd.random()
        for v in vs:
            v[prand] = pr
        for poly in pad_me.polygons:
            try:
                f = pbm.faces.new([vs[i] for i in poly.vertices])
            except ValueError:
                continue
            f.smooth = True
            for loop, li in zip(f.loops, poly.loop_indices):
                loop[puv].uv = pad_me.uv_layers[0].data[li].uv
        # its stem down to the bed (the stream: "stems reach the bed"; seen through the clear water)
        stem_into(bm, (x + R(-0.6, 0.6), y + R(-0.6, 0.6), max(fz, WZ - V("LOTUS_PAD_STEM_DEPTH")) - 0.1),
                  (x, y, WZ + 0.01), V("LOTUS_STEM_W") * 0.4, 0.3, rnd)
        count["pad"] += 1

    def reeds_at(s, u, n, tall):
        if not bank_ok(s, u):
            return
        x0, y0 = world_at(s, u)
        if op.blocks(Vector((x0, y0, WZ + tall)), 0.6):
            return
        for _ in range(n):
            x, y = x0 + R(-0.6, 0.6), y0 + R(-0.6, 0.6)
            me = rnd.choice(reeds)
            ob = bpy.data.objects.new("reed", me)
            bpy.context.scene.collection.objects.link(ob)
            ob.location = (x, y, min(floor_z(x, y), WZ) - 0.1)
            k = tall * R(0.7, 1.1)
            ob.scale = (k, k, k)
            ob.rotation_euler = (math.radians(R(-6, 6)), math.radians(R(-6, 6)), R(0, math.tau))
            OBJS["reed"].append(ob)
            count["reed"] += 1

    # along the lane, both banks: scene_layers.py lines 3242-3320, one step at a time
    lay = V("LOTUS_LAYERS")
    s = V("LOTUS_S")[0]
    while s < V("LOTUS_S")[1]:
        s += R(0.45, 0.8) * V("LOTUS_STEP")
        dens = density(s)
        if dens <= 0.001:
            continue
        ln = lane(s)
        for side in (-1, 1):
            edge = side * ln                                   # where the lane's water ends on this side (u)
            if rnd.random() < V("LOTUS_BANK_PADS") * dens:                    # pads on the water, out from the edge
                px, py = world_at(s + R(-0.4, 0.4), edge - side * R(-0.3, 2.6))
                pad_at(px, py, R(0.35, 1.0) if rnd.random() < 0.8 else R(1.1, 1.8))
            if rnd.random() < V("LOTUS_REEDS")[0] * dens:      # reeds (cattails) at the water
                reeds_at(s, edge + side * R(-0.9, 0.6), rnd.randint(*V("LOTUS_REEDS")[1]), R(*V("LOTUS_REEDS")[2]))
            for layer in ("NEAR", "LOW", "MID", "TALL", "FAR"):
                p, (o0, o1), hr, rr, tilt = lay[layer]
                tries = int(p) + (1 if rnd.random() < (p - int(p)) else 0)
                for _ in range(tries):
                    if rnd.random() < dens:
                        leaf_at(s, edge + side * R(o0, o1), R(*hr), R(*rr), tilt, layer)
            fp, fhr, fsz = V("LOTUS_FLOWERS")
            if rnd.random() < fp * dens:                       # flowers in twos and threes, a bud beside an open one
                fu = edge + side * R(-0.6, 3.5)
                for k in range(rnd.randint(1, 3)):
                    flower_at(s + R(-1, 1), fu + R(-1, 1), R(*fhr), R(*fsz) * (1.0 if k == 0 else 0.7),
                              bud=k > 0 and rnd.random() < 0.6)
        # the roof: great leaves leaning out over the lane from either side (scene_layers.py line 3310)
        rp, rh, rr, rt = V("LOTUS_ROOF")
        if rnd.random() < rp * dens:
            side = rnd.choice((-1, 1))
            leaf_at(s + R(-1, 1), side * R(0.2, 2.4) * max(1.0, ln / 4.0), R(*rh), R(*rr), R(*rt), "MID",
                    heading=su_dir(s, 0.0, -1.0), foot_u=side * (ln + R(0.3, 2.0)))
    # by hand: framing leaves for the pool shot (s, u, navel height, radius, tilt deg)
    for (fs, fu, fh, fr, ft) in V("LOTUS_FRAME"):
        leaf_at(fs, fu, fh, fr, math.radians(ft) / 0.85, "NEAR")
    # open water further out: pads thinning out along s
    for (s0, s1, cnt, ushare, r0, r1, thin) in V("LOTUS_PADS"):
        for _ in range(cnt):
            ss = s0 + (s1 - s0) * rnd.random() ** thin
            uu = rnd.uniform(-1, 1) * float(G["HW"](ss)) * ushare
            x, y = world_at(ss, uu)
            pad_at(x, y, r0 + (r1 - r0) * rnd.random() ** 1.8)
    me = bpy.data.meshes.new("lotus_stems")
    bm.to_mesh(me)
    bm.free()
    st = bpy.data.objects.new("lotus_stems", me)
    bpy.context.scene.collection.objects.link(st)
    OBJS["stem"].append(st)
    pme = bpy.data.meshes.new("lotus_pads")
    pbm.to_mesh(pme)
    pbm.free()
    pob = bpy.data.objects.new("lotus_pads", pme)
    bpy.context.scene.collection.objects.link(pob)
    OBJS["pad"].append(pob)
    # fireflies: a few warm points among the leaves near the camera end
    fbm = bmesh.new()
    for _ in range(V("FIREFLIES")):
        ss = R(*V("FIREFLY_S"))
        x, y = world_at(ss, R(-1, 1) * (lane(ss) + 6.0))
        z = WZ + R(*V("FIREFLY_H"))
        if (Vector((x, y, z)) - op.c).length < V("FIREFLY_CLEAR"):
            continue
        res = bmesh.ops.create_uvsphere(fbm, u_segments=6, v_segments=4, radius=V("FIREFLY_R"))
        for v in res["verts"]:
            v.co += Vector((x, y, z))
    fme = bpy.data.meshes.new("fireflies")
    fbm.to_mesh(fme)
    fbm.free()
    fob = bpy.data.objects.new("fireflies", fme)
    bpy.context.scene.collection.objects.link(fob)
    fob.visible_shadow = False
    OBJS["fly"].append(fob)
    build_fish(rnd)
    print(f"[lotus] {count['leaf']} standing leaves ({count['refused']} refused: they would cut another; {count['open']} "
          f"kept out of the pool camera's opening), {count['flower']} flowers and buds, {count['pad']} pads, "
          f"{count['reed']} cattails, {len(OBJS['fish'])} fish")


# ---------------------------------------------------------------- fish (scene_underwater.py FISH3D, copied: it cannot be imported)
def build_fish(rnd):
    import numpy as np
    for i, p in enumerate(KG["FISH3D_MODELS"]):
        path = os.path.join(W12, p)
        if not os.path.exists(path):
            print(f"[lotus] fish model missing: {path}")
            continue
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        mesh = next(o for o in new if o.type == "MESH")
        bpy.context.view_layer.update()
        mesh.data.transform(mesh.matrix_world)
        for sl in mesh.material_slots:
            if sl.material:
                sl.material.name = f"fish3d_{i}"
        co = np.empty(len(mesh.data.vertices) * 3)
        mesh.data.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        ext = co.max(axis=0) - co.min(axis=0)
        la = 0 if ext[0] > ext[1] else 1
        ta = 1 - la
        t = (co[:, la] - co[:, la].min()) / max(1e-6, ext[la])
        thick = [np.ptp(co[(t >= k / 12) & (t < (k + 1) / 12), ta]) if ((t >= k / 12) & (t < (k + 1) / 12)).any() else 0.0
                 for k in range(12)]
        sign = -1.0 if int(np.argmax(thick)) < 6 else 1.0
        head = math.atan2(sign if la == 1 else 0.0, sign if la == 0 else 0.0)
        FISH_MODELS.append((mesh.data, head))
        REPORT.append(p)
        for o in new:
            bpy.data.objects.remove(o, do_unlink=True)
    if not FISH_MODELS:
        return
    fr = random.Random(KG["FISH3D_SEED"])
    WZ = V("WATER_Z")
    for (s0, u0, hdeg, cnt) in V("LOTUS_FISH"):
        sx, sy = world_at(s0, u0)
        tx, ty = G["PATH"].tangent(s0)
        hd = math.atan2(float(ty), float(tx)) + math.radians(hdeg)
        me, head_at = FISH_MODELS[fr.randrange(len(FISH_MODELS))]
        base = fr.uniform(*KG["FISH3D_LEN"])
        kk = math.radians(fr.uniform(-1.0, 1.0) * KG["FISH3D_CURVE"])
        dv, sv = Vector((math.cos(hd), math.sin(hd), 0.0)), Vector((-math.sin(hd), math.cos(hd), 0.0))
        zmid = WZ - KG["FISH3D_DEPTH"] * fr.uniform(0.7, 1.3)
        got, tries = [], 0
        while len(got) < cnt and tries < cnt * 14:
            tries += 1
            u = fr.triangular(-1.0, 1.0, 0.25)
            v = max(-1.0, min(1.0, fr.gauss(0.0, 0.45))) * (1.0 - 0.6 * abs(u))
            hu = hd + kk * u
            du = Vector((math.cos(hu), math.sin(hu), 0.0))
            c = Vector((sx, sy, 0.0)) + dv * (u * KG["FISH3D_SPREAD"][0]) + sv * (0.5 * kk * u * u * KG["FISH3D_SPREAD"][0]) \
                + Vector((-du.y, du.x, 0.0)) * (v * KG["FISH3D_SPREAD"][1])
            ln = base * fr.uniform(0.88, 1.12)
            if floor_z(c.x, c.y) > WZ - ln:
                continue
            c.z = min(WZ - ln * 0.45, zmid + fr.gauss(0.0, KG["FISH3D_SPREAD"][2]))
            if any((c - p).length < (ln + l2) * 0.5 for p, l2 in got):
                continue
            ob = bpy.data.objects.new("fish3d", me)
            bpy.context.scene.collection.objects.link(ob)
            ob.scale = (ln, ln, ln)
            ob.rotation_euler = (math.radians(fr.uniform(-KG["FISH3D_PITCH"], KG["FISH3D_PITCH"])), math.radians(fr.uniform(-8, 8)),
                                 hu + math.radians(fr.uniform(-KG["FISH3D_TURN"], KG["FISH3D_TURN"])) - head_at
                                 + math.radians(KG["FISH3D_FACE"]))
            ob.location = c
            got.append((c, ln))
            OBJS["fish"].append(ob)


def build_all():
    build()
    lotus_sun()


def lotus_sun():
    if V("LOTUS_SUN") <= 0:
        return None
    coll = bpy.data.collections.new("lotus_linked")
    for k in ("leaf", "pad", "stem", "flower", "reed"):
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
    return ob


def build_props():
    boat = bpy.data.objects.new("boat", None)
    bpy.context.scene.collection.objects.link(boat)
    hull = bring("Assets/Art/Generated/prop/prop_boat_v1.fbx", "boat_hull")
    hull.parent = boat
    hull.location = (0.0, 0.0, V("BOAT_SINK"))
    parts = [hull]
    for s in (-1, 1):
        oar = bring("Assets/Art/Generated/prop/prop_oar_v1.fbx", "oar")
        oar.parent = boat
        oar.location = (-s * 0.6, 0.15, V("BOAT_SINK") + 0.33)
        oar.rotation_euler = (0.0, 0.0, s * V("OAR_SPREAD"))
        parts.append(oar)
    for p in parts:
        for o in [p] + list(p.children_recursive):
            if o.type == "MESH":
                OBJS["boat"].append(o)
    lulu = bring("Assets/Art/Incoming/char_lulu_v03.fbx", "lulu", height=None)
    arms_down(lulu)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    zs = []
    for o in [o for o in lulu.children_recursive if o.type == "MESH"]:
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


# ---------------------------------------------------------------- materials: the stream's own (cycles_kit.convert)
def _kit_material(name, albedo, kind):
    """A material whose surface is 'albedo -> Emission' (what scene_layers.py gives off), then cycles_kit.convert() gives
    it the stream's Cycles body for `kind`."""
    m, n = G["new_material"](name)
    out = n.new("ShaderNodeOutputMaterial")
    n.t.links.new(n.emit(albedo(n), 1.0), out.inputs["Surface"])
    K.convert(m, kind)
    m.use_backface_culling = False
    return m


def _leaf_albedo(layer, tone, pad=False):
    """scene_layers.py's twelfth-step leaf colour: its layer's deep colour round the navel, through the leaf's own FLAT_TONES
    tone, to its layer's light colour at the rim, along a lumpy wash with a per-leaf shift; pale veins, a dark navel dot."""
    S = G["S"]
    deep, light = LAY["LEAF_TONES"][layer]
    own_list = LAY["FLAT_TONES"].get(layer) or [((deep[0] + light[0]) / 2, (deep[1] + light[1]) / 2, (deep[2] + light[2]) / 2)]
    own = own_list[tone % len(own_list)]

    def build(n):
        uv = n.new("ShaderNodeUVMap", uv_map="UVMap")
        sep = n.sep(uv.outputs["UV"])
        u, v = sep["X"], sep["Y"]
        rr = n.attr("pad_rand") if pad else n.new("ShaderNodeObjectInfo").outputs["Random"]
        tc = n.new("ShaderNodeTexCoord")
        off = n.new("ShaderNodeVectorMath", operation="ADD")
        n.link(tc.outputs["Object"], off.inputs[0])
        n.link(n.scale((7.0, 3.0, 5.0), rr), off.inputs[1])
        wash = n.math("SUBTRACT", n.noise(off.outputs[0], LAY.get("LEAF_NOISE_SCALE", 1.6), 3.0), 0.5)
        f = n.math("ADD", v, n.math("MULTIPLY", wash, 2.0 * LAY.get("LEAF_NOISE", 0.33)))
        f = n.math("ADD", f, n.math("MULTIPLY", n.math("SUBTRACT", rr, 0.5), 2.0 * LAY.get("LEAF_SHIFT", 0.3)))
        a0, a1 = LAY.get("LEAF_DARK_AT", 0.35), LAY.get("LEAF_LIGHT_AT", 0.85)
        col = n.mixc(n.ramp(f, a0 - 0.15, a0 + 0.1), S(deep), S(own))
        col = n.mixc(n.ramp(f, a1 - 0.1, a1 + 0.12), col, S(light))
        fr_ = n.math("FRACT", n.math("MULTIPLY", u, float(KG["LEAF_VEINS"])))
        d = n.math("MINIMUM", fr_, n.math("SUBTRACT", 1.0, fr_))
        w = KG["LEAF_VEIN_WIDTH"] * 0.5
        line = n.math("MULTIPLY", n.ramp(d, w, w * 0.4), n.ramp(v, 0.05, 0.14))
        col = n.mixc(n.math("MULTIPLY", line, 0.35), col, n.addc(n.scale(col, 0.8), S((0.20, 0.24, 0.14))))
        nav = LAY.get("LEAF_NAVEL", -0.5)
        col = n.scale(col, n.math("ADD", 1.0, n.math("MULTIPLY", n.ramp(v, 0.07, 0.035), nav)))
        return col
    return build


def apply_materials(tm):
    """(Re)builds the lotus materials for this camera (the kit's air follows KG) and assigns them."""
    cache = {}
    for ob in OBJS["leaf"]:
        key = (ob["layer"], int(ob["tone"]))
        if key not in cache:
            cache[key] = _kit_material(f"leaf_{key[0]}_{key[1]}", _leaf_albedo(key[0], key[1]), "leaf")
        if len(ob.data.materials) == 0:
            ob.data.materials.append(None)
        ob.material_slots[0].link = "OBJECT"
        ob.material_slots[0].material = cache[key]
    pm = _kit_material("leaf_PAD", _leaf_albedo("PAD", 0, pad=True), "leaf")
    for ob in OBJS["pad"]:
        ob.data.materials.clear()
        ob.data.materials.append(pm)
    stem_col = LAY["STEM"][1]
    sm = _kit_material("stem_lotus", lambda n: G["S"](stem_col), "stem")
    for ob in OBJS["stem"]:
        ob.data.materials.clear()
        ob.data.materials.append(sm)
    reed_col = LAY["REED"][1]

    def reed_albedo(n):
        vc = n.new("ShaderNodeVertexColor", layer_name="Col")
        return n.mixc(0.5, vc.outputs["Color"], G["S"](reed_col))
    rm = _kit_material("stem_cattail", reed_albedo, "stem")
    for ob in OBJS["reed"]:
        if len(ob.data.materials) == 0:
            ob.data.materials.append(None)
        ob.material_slots[0].link = "OBJECT"
        ob.material_slots[0].material = rm

    def flower_albedo(n):
        tip = n.new("ShaderNodeVertexColor", layer_name="Tip")
        tr_ = n.sep(tip.outputs["Color"])
        return n.mixc(n.ramp(tr_["X"], 0.05, 0.9), G["S"](LAY["FLOWER_INNER"]), G["S"](LAY["FLOWER_OUTER"]))
    fm = _kit_material("flower_lotus", flower_albedo, "flower")
    for ob in OBJS["flower"]:
        if len(ob.data.materials) == 0:
            ob.data.materials.append(None)
        ob.material_slots[0].link = "OBJECT"
        ob.material_slots[0].material = fm

    def boat_albedo(n):
        vc = n.new("ShaderNodeVertexColor", layer_name="Col")
        lum = n.new("ShaderNodeRGBToBW")
        n.link(vc.outputs["Color"], lum.inputs[0])
        tinted = n.scale(G["S"](V("BOAT_TINT")), n.ramp(lum.outputs[0], 0.0, 0.5, 0.35, 1.0))
        return n.mixc(V("BOAT_TINT_MIX"), vc.outputs["Color"], tinted)
    bmat = _kit_material("game_vertex_colour_boat", boat_albedo, "boat")
    for ob in OBJS["boat"]:
        ob.data.materials.clear()
        ob.data.materials.append(bmat)
    # the fish: their own (textured) material converted once (kind "fish": solid with its own colour shown, a little water)
    for me, _ in FISH_MODELS:
        for m in me.materials:
            if m is not None and not m.get("uw_done"):
                K.convert(m, "fish")
    fl = G["new_material"]("lotus_firefly")
    m, n = fl
    out = n.new("ShaderNodeOutputMaterial")
    n.t.links.new(n.emit(G["S"](V("FIREFLY_COLOUR")), V("FIREFLY_BRIGHT")), out.inputs["Surface"])
    for ob in OBJS["fly"]:
        ob.data.materials.clear()
        ob.data.materials.append(m)


def water_in_zone(gorge_shader_builder):
    """The pool's water: cycles_kit.water_surface() (the stream's: glass seen from above, the lit matte share the shadows
    fall on, ripples, rings) inside the lotus zone, blending by s (LOTUS_WATER_S) to the gorge's own open water."""
    for m in WATER_MATS:
        if m.name in bpy.data.materials:
            bpy.data.materials.remove(m)
    WATER_MATS.clear()
    m = K.water_surface()
    WATER_MATS.append(m)
    t = m.node_tree
    out = next(nd for nd in t.nodes if nd.type == "OUTPUT_MATERIAL")
    kit_sock = out.inputs["Surface"].links[0].from_socket
    n = G["N"](t)
    gorge = gorge_shader_builder(n)
    s0, s1 = V("LOTUS_WATER_S")
    zone = n.ramp(n.attr("s"), s1, s0)                     # 1 in the lotus zone, 0 out on the open pool
    mx = n.new("ShaderNodeMixShader")
    n.link(zone, mx.inputs[0])
    t.links.new(gorge, mx.inputs[1])
    t.links.new(kit_sock, mx.inputs[2])
    t.links.new(mx.outputs[0], out.inputs["Surface"])
    K.set_scatter(KG["DESC_WATER_SCATTER"])
    return m


def floor_under(tree, surf, geo):
    """The stream's under-water colour (cycles_kit.fog, the water part only) on the floor inside the lotus zone."""
    kn = K.N(tree)
    keep = KG["AIR"]
    KG["AIR"] = 0.0
    fogged = K.fog(kn, surf, geo)
    KG["AIR"] = keep
    n = G["N"](tree)
    s0, s1 = V("LOTUS_WATER_S")
    zone = n.ramp(n.attr("s"), s1, s0)
    return kn.mixs(zone, surf, fogged)


def set_rings(x, y):
    a, r = V("LOTUS_RINGS")
    K.set_rings(x, y, a, r)
