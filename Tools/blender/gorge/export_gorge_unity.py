"""The gorge as a package for Unity (2026-11-25): meshes with their per-vertex data, the walking line, the cameras, every
time-of-day table and every placed instance. Called from scene_gorge.py in its export mode (nothing is rendered):

    bash Tools/cli/blender.sh --python "<abs>/Tools/blender/gorge/scene_gorge.py" -- --out "<abs>/Logs/previews/gorge" \
        --export "D:/harvard/ADV 9672/w12-lulu/04_script/blender_gorge/unity_export" [--export-opts ao=12,aodist=18]
    (a quick trial: --set WALL_STEP=4 --set FLOOR_CELL=6 --export-opts ao=0,trial=1)

The format is written up in <out>/FORMAT.md (copy: Docs/GORGE_UNITY.md). The check pictures and the read-back of the
FBX files are made by Tools/blender/gorge/check_gorge_export.py in a separate, empty Blender.

Coordinates: everything is in Unity's frame, Unity (x, y, z) = Blender (x, z, y), as the first chapter's export
(Tools/blender/desert/export_unity.py): the meshes are turned 180 deg about Blender Z and exported with axis_forward -Z,
axis_up Y, bake_space_transform; Unity's importer negates x and the two cancel. The gorge keeps its own origin (s 0, the
stream's outlet, is at x 0, z 0; the pool's water at y 0): Unity puts the whole package on the river with one rigid
transform (Docs/TECH_PLAN.md section 3, "Changed 2026-11-25").
Nothing here changes a LOOK value or the scene: it reads the built scene and makes its own copies.
"""
import json
import math
import os
import random
import time

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, kdtree
from mathutils.bvhtree import BVHTree

T0 = time.time()
G = {}
OPT = {"ao": 32, "aodist": 18.0, "aoblur": 1, "chunk": 120, "trial": 0, "massif_tris": 10000, "collider_tris": 20000}
REPO = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", ".."))

# Blender world -> Unity world (a reflection: y and z swap)
P3 = np.array([[1.0, 0.0, 0.0], [0.0, 0.0, 1.0], [0.0, 1.0, 0.0]])
# an asset's Blender coordinates (as Blender's FBX importer gives them) -> Unity's mesh coordinates for the same FBX
Q3 = np.array([[-1.0, 0.0, 0.0], [0.0, 0.0, 1.0], [0.0, -1.0, 0.0]])


def log(*a):
    print(f"[gexport {time.time() - T0:7.1f}s]", *a, flush=True)


def r4(x, n=4):
    return round(float(x), n)


def U(v):
    """a Blender point / direction -> Unity [x, y, z]"""
    return [r4(v[0]), r4(v[2]), r4(v[1])]


def srgb_to_lin(c):
    return [round(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4, 5) for x in c]


def lin_to_srgb(c):
    return [round(12.92 * x if x <= 0.0031308 else 1.055 * max(x, 0.0) ** (1 / 2.4) - 0.055, 5) for x in c]


def col_s(c):
    """a colour written 'as on screen' (sRGB) in the scripts (they pass it through lin() / S())"""
    if c is None:
        return None
    c = [float(x) for x in list(c)[:3]]
    return dict(srgb=[round(x, 5) for x in c], linear=srgb_to_lin(c))


def col_l(c):
    """a colour Blender uses as a linear value (light colours)"""
    c = [float(x) for x in list(c)[:3]]
    return dict(linear=[round(x, 5) for x in c], srgb=lin_to_srgb(c))


def jsonable(x):
    if isinstance(x, (bool, int, str)) or x is None:
        return x
    if isinstance(x, float):
        return round(x, 6) if math.isfinite(x) else None
    if isinstance(x, (np.floating,)):
        return jsonable(float(x))
    if isinstance(x, (np.integer,)):
        return int(x)
    if isinstance(x, np.ndarray):
        return [jsonable(v) for v in x.tolist()]
    if isinstance(x, (list, tuple)):
        return [jsonable(v) for v in x]
    if isinstance(x, Vector):
        return [jsonable(v) for v in x]
    if isinstance(x, dict):
        out = {}
        for k, v in x.items():
            j = jsonable(v)
            if j is not None or v is None:
                out[str(k)] = j
        return out
    return None


def mat_to_unity(M4):
    """A Blender 4x4 placing an asset (whose mesh is in the coordinates Blender's FBX importer gives for the asset's
    Unity FBX) -> Unity position, rotation quaternion [x, y, z, w], uniform scale, yaw (deg), for the Unity prefab."""
    M = np.array(M4, float)
    R = P3 @ M[:3, :3] @ Q3.T
    t = P3 @ M[:3, 3]
    det = np.linalg.det(R)
    k = abs(det) ** (1.0 / 3.0)
    Rn = R / max(k, 1e-12)
    q = Matrix(Rn.tolist()).to_quaternion()
    fwd = Rn @ np.array([0.0, 0.0, 1.0])
    yaw = math.degrees(math.atan2(fwd[0], fwd[2]))
    return dict(pos=[r4(v) for v in t], rot=[r4(q.x, 6), r4(q.y, 6), r4(q.z, 6), r4(q.w, 6)], scale=r4(k, 5),
                yaw=r4(yaw, 3), det=r4(det, 5)), R, t


def unity_apply(R, t, pts_unity_local):
    return pts_unity_local @ R.T + t


# ================================================================ mesh helpers
def coll():
    c = bpy.data.collections.get("EXPORT_UNITY")
    if c is None:
        c = bpy.data.collections.new("EXPORT_UNITY")
        bpy.context.scene.collection.children.link(c)
    return c


def corner_data(me):
    nl = len(me.loops)
    vi = np.empty(nl, np.int64)
    me.loops.foreach_get("vertex_index", vi)
    cn = np.empty(nl * 3, np.float64)
    try:
        me.corner_normals.foreach_get("vector", cn)
    except Exception:
        me.calc_normals_split()
        me.loops.foreach_get("normal", cn)
    npl = len(me.polygons)
    ls = np.empty(npl, np.int64)
    lt = np.empty(npl, np.int64)
    me.polygons.foreach_get("loop_start", ls)
    me.polygons.foreach_get("loop_total", lt)
    return vi, cn.reshape(-1, 3), ls, lt


def mesh_co(ob, world=True):
    me = ob.data
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vn = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("normal", vn)
    vn = vn.reshape(-1, 3)
    if world:
        M = np.array(ob.matrix_world)
        if not np.allclose(M, np.eye(4)):
            co = co @ M[:3, :3].T + M[:3, 3]
            Rn = np.linalg.inv(M[:3, :3]).T
            vn = vn @ Rn.T
            vn /= np.maximum(np.linalg.norm(vn, axis=1, keepdims=True), 1e-12)
    return co, vn


def attr(me, name, n=None):
    a = me.attributes.get(name)
    if a is None:
        return None
    v = np.empty(len(a.data), np.float64)
    a.data.foreach_get("value", v)
    return v


def cattr(me, name):
    a = me.color_attributes.get(name)
    if a is None:
        return None
    v = np.empty(len(a.data) * 4, np.float64)
    a.data.foreach_get("color", v)
    return v.reshape(-1, 4)


def tri_loops(ls, lt, faces):
    faces = np.asarray(faces, np.int64)
    out = []
    f3 = faces[lt[faces] == 3]
    if len(f3):
        a = ls[f3]
        out.append(np.stack([a, a + 1, a + 2], 1))
    f4 = faces[lt[faces] == 4]
    if len(f4):
        a = ls[f4]
        out.append(np.stack([a, a + 1, a + 2], 1))
        out.append(np.stack([a, a + 2, a + 3], 1))
    for f in faces[lt[faces] > 4].tolist():
        a = ls[f]
        for k in range(1, lt[f] - 1):
            out.append(np.array([[a, a + k, a + k + 1]]))
    return np.vstack(out) if out else np.zeros((0, 3), np.int64)


def ranges(arr):
    a = np.asarray(arr, float)
    return [[r4(a[:, c].min(), 5), r4(a[:, c].max(), 5)] for c in range(a.shape[1])] if len(a) else []


STATS = {}


def make_obj(name, co, loops_tri, vi, cn, uvs=(), col=None, mat="gorge", flat=False, loop_uvs=(), up=False):
    """A new object in the export collection: triangles from loops_tri (loop ids of the source mesh), vertices from co
    (Blender world, per source vertex), corner normals cn (per source loop, Blender world) set as custom normals,
    uvs: [(name, (N, 2) per source vertex)], col: (N, 4) per source vertex. Turned by R180 for the Unity export.
    up: a sheet that must face up (floor, water, collider): triangles wound downwards are turned over (their winding
    reversed and their corner normals negated)."""
    flip = np.zeros(len(loops_tri), bool)
    if up and len(loops_tri):
        t0 = vi[loops_tri]
        a, b, c = co[t0[:, 0]], co[t0[:, 1]], co[t0[:, 2]]
        flip = np.cross(b - a, c - a)[:, 2] < 0
        if flip.any():
            loops_tri = loops_tri.copy()
            loops_tri[flip] = loops_tri[flip][:, [0, 2, 1]]
    tv = vi[loops_tri]
    used, inv = np.unique(tv.ravel(), return_inverse=True)
    faces = inv.reshape(-1, 3)
    Pw = co[used]
    P = Pw * np.array([-1.0, -1.0, 1.0])
    # (the export's names must be exact: a scene object or mesh of that name is renamed out of the way)
    for coll_ in (bpy.data.objects, bpy.data.meshes):
        old = coll_.get(name)
        if old is not None:
            old.name = name + "_scene"
    me = bpy.data.meshes.new(name)
    me.from_pydata(P.tolist(), [], faces.tolist())
    me.update()
    me.polygons.foreach_set("use_smooth", np.full(len(faces), not flat, bool))
    nset = False
    if cn is not None:
        nl = cn[loops_tri.ravel()] * np.array([-1.0, -1.0, 1.0])
        nl /= np.maximum(np.linalg.norm(nl, axis=1, keepdims=True), 1e-12)
        if flip.any():
            nl = nl.reshape(-1, 3, 3)
            nl[flip] *= -1.0
            nl = nl.reshape(-1, 3)
        try:
            me.normals_split_custom_set(nl.tolist())
            nset = True
        except Exception as ex:
            log("custom normals not set on", name, ex)
    st = {"verts": int(len(used)), "tris": int(len(faces)), "custom_normals": nset, "uv": {}, "colour": None,
          "turned_up": int(flip.sum())}
    for nm, arr in uvs:
        lay = me.uv_layers.new(name=nm)
        vals = np.asarray(arr, float)[used][faces.ravel()]
        try:
            lay.uv.foreach_set("vector", vals.ravel().astype(np.float32))
        except Exception:
            lay.data.foreach_set("uv", vals.ravel().astype(np.float32))
        st["uv"][nm] = ranges(np.asarray(arr, float)[used])
    for nm, arr in loop_uvs:
        lay = me.uv_layers.new(name=nm)
        vals = np.asarray(arr, float)[loops_tri.ravel()]
        try:
            lay.uv.foreach_set("vector", vals.ravel().astype(np.float32))
        except Exception:
            lay.data.foreach_set("uv", vals.ravel().astype(np.float32))
        st["uv"][nm] = ranges(vals)
    if col is not None:
        ca = me.color_attributes.new("col", "FLOAT_COLOR", "POINT")
        cc = np.clip(np.asarray(col, float)[used], 0.0, 1.0)
        ca.data.foreach_set("color", cc.ravel().astype(np.float32))
        st["colour"] = ranges(cc)
    m = bpy.data.materials.get(mat) or bpy.data.materials.new(mat)
    me.materials.append(m)
    ob = bpy.data.objects.new(name, me)
    coll().objects.link(ob)
    Uw = Pw[:, [0, 2, 1]]
    st["bbox_unity"] = [[r4(v, 2) for v in Uw.min(0)], [r4(v, 2) for v in Uw.max(0)]]
    st["material"] = mat
    STATS[name] = st
    return ob


def fbx(path, objs):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    kw = dict(filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z", axis_up="Y",
              apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True, use_mesh_modifiers=False,
              mesh_smooth_type="OFF", add_leaf_bones=False, bake_anim=False, colors_type="LINEAR",
              path_mode="STRIP", embed_textures=False, use_tspace=False, use_custom_props=False)
    try:
        bpy.ops.export_scene.fbx(prioritize_active_color=False, **kw)
    except TypeError:
        bpy.ops.export_scene.fbx(**kw)
    size = os.path.getsize(path)
    log("fbx ->", os.path.basename(path), len(objs), "objects,", sum(STATS[o.name]["tris"] for o in objs), "tris,",
        f"{size / 2 ** 20:.1f} MB")
    rec = {"objects": [o.name for o in objs], "bytes": size, "tris": sum(STATS[o.name]["tris"] for o in objs)}
    # free the copies (the walls are big)
    for o in objs:
        me = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(me)
    return rec


# ================================================================ ambient occlusion (geometry only, no sun)
def ao_dirs(K):
    ga = math.pi * (3.0 - math.sqrt(5.0))
    d = []
    for k in range(K):
        r = math.sqrt((k + 0.5) / K)
        a = k * ga
        d.append((r * math.cos(a), r * math.sin(a), math.sqrt(max(0.0, 1.0 - r * r))))
    return np.array(d)


def compute_ao(bvh, P, Nrm, mask, rays, dist, seed=1):
    """Share of cosine-weighted rays (hemisphere round the vertex normal) that leave without hitting anything within
    `dist` m: 1 = open, 0 = closed. Vertices outside `mask` get 1."""
    out = np.ones(len(P))
    if rays <= 0:
        return out
    idx = np.nonzero(mask)[0]
    if not len(idx):
        return out
    rng = np.random.default_rng(seed)
    n = Nrm[idx]
    helper = np.where(np.abs(n[:, 2:3]) < 0.9, np.array([[0.0, 0.0, 1.0]]), np.array([[1.0, 0.0, 0.0]]))
    t1 = np.cross(n, helper)
    t1 /= np.maximum(np.linalg.norm(t1, axis=1, keepdims=True), 1e-12)
    t2 = np.cross(n, t1)
    loc = ao_dirs(rays)
    ang = rng.uniform(0, math.tau, len(idx))
    ca, sa = np.cos(ang)[:, None], np.sin(ang)[:, None]
    lx = loc[None, :, 0] * ca - loc[None, :, 1] * sa
    ly = loc[None, :, 0] * sa + loc[None, :, 1] * ca
    D = lx[..., None] * t1[:, None, :] + ly[..., None] * t2[:, None, :] + loc[None, :, 2, None] * n[:, None, :]
    O = P[idx] + n * 0.05
    Ol = O.tolist()
    Dl = D.tolist()
    rc = bvh.ray_cast
    res = np.empty(len(idx))
    t = time.time()
    for i in range(len(idx)):
        o = Ol[i]
        free = 0
        for d in Dl[i]:
            if rc(o, d, dist)[0] is None:
                free += 1
        res[i] = free / rays
        if i and i % 100000 == 0:
            log(f"  ao {i}/{len(idx)} ({time.time() - t:.0f} s)")
    out[idx] = res
    return out


def grid_blur(v, cols, it):
    """3 x 3 box blur of a per-vertex value on a rows x cols vertex grid (the AO's ray noise), `it` times."""
    if it <= 0 or cols < 3 or len(v) % cols:
        return v
    a = v.reshape(-1, cols)
    for _ in range(it):
        p = np.pad(a, 1, mode="edge")
        a = sum(p[1 + di:1 + di + a.shape[0], 1 + dj:1 + dj + a.shape[1]] for di in (-1, 0, 1) for dj in (-1, 0, 1)) / 9.0
    return a.ravel()


# ================================================================ the scene's pieces
def grid_cols(co):
    y0 = co[0, 1]
    k = 1
    while k < len(co) and abs(co[k, 1] - y0) < 1e-6:
        k += 1
    return k


def floor_extra(co):
    """u (m from the line, + = left), water depth (m, > 0 under the pool's sheet or the thread's ribbon), the thread's
    channel depth (m), at the floor's vertices."""
    PATH = G["PATH"]
    s, u = PATH.project(co[:, 0], co[:, 1])
    z = co[:, 2]
    depth = np.where(s < G["WATER_END"], G["WATER_Z"] - z, 0.0)
    chan = np.zeros(len(co))
    t0, t1, t2, t3 = G["THREAD_S"]
    tu = G["thread_u"](s)
    win = (s >= t0) & (s <= t3) & (np.abs(u - tu) < 12.0)
    th = G["WATER_OBS"][1]                    # (build_water() returns [the sheet, the thread's ribbon])
    if th is not None and win.any():
        me = th.data
        tco, _ = mesh_co(th)
        tsv = attr(me, "s")
        st = tsv.reshape(-1, 25)[:, 0]
        lev = tco[:, 2].reshape(-1, 25)[:, 0]
        level = np.interp(s[win], st, lev)
        depth[win] = np.maximum(depth[win], level - z[win])
        _, _, _, ch, _ = G["floor_eval"](co[win, 0], co[win, 1])
        chan[win] = ch
    return s, u, np.maximum(depth, 0.0), chan


# ================================================================ instance tables
LOTUS_FBX = {"disc": "plant_lotus_disc_v2", "disc_b": "plant_lotus_disc_b_v2", "disc_c": "plant_lotus_disc_c_v2",
             "disc_d": "plant_lotus_disc_d_v2", "pad": "plant_lotus_disc_pad_v2", "stem": "plant_lotus_stem_v1",
             "flower": "plant_lotus_flower_v2", "bud": "plant_lotus_bud_v2", "cattail": "plant_cattail_v1",
             "cattail_b": "plant_cattail_b_v1"}
GORGE_FBX = {"plant_gorge_shrub_low": "plant", "plant_gorge_shrub_round": "plant", "plant_gorge_cliff_tree": "plant",
             "plant_gorge_dead_bush": "plant", "plant_gorge_reeds": "plant", "env_gorge_river_rock": "env"}


def import_fbx_co(path):
    """The vertices of an FBX's meshes in the coordinates Blender's importer gives (the asset's own Blender frame)."""
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    cos, faces = [], []
    off = 0
    for o in new:
        if o.type != "MESH":
            continue
        co, _ = mesh_co(o)
        cos.append(co)
        for p in o.data.polygons:
            faces.append([off + i for i in p.vertices])
        off += len(co)
    for o in new:
        me = o.data if o.type == "MESH" else None
        bpy.data.objects.remove(o, do_unlink=True)
        if me is not None and me.users == 0:
            bpy.data.meshes.remove(me)
    return np.vstack(cos), faces


def area_samples(co, faces, n=3000, seed=3):
    rng = np.random.default_rng(seed)
    tri = []
    for f in faces:
        for k in range(1, len(f) - 1):
            tri.append((f[0], f[k], f[k + 1]))
    tri = np.array(tri)
    a, b, c = co[tri[:, 0]], co[tri[:, 1]], co[tri[:, 2]]
    ar = 0.5 * np.linalg.norm(np.cross(b - a, c - a), axis=1)
    pick = rng.choice(len(tri), n, p=ar / ar.sum())
    r1, r2 = rng.random(n), rng.random(n)
    sq = np.sqrt(r1)
    return (1 - sq)[:, None] * a[pick] + (sq * (1 - r2))[:, None] * b[pick] + (sq * r2)[:, None] * c[pick]


def fit_asset(aid, sc_mesh):
    """How the scene's copy of a gorge asset (scenery_kit.load_asset: the clean GLB, recentred, maybe decimated) sits
    against the Unity FBX (export_clean_fbx.py: scaled, turned about z, recentred): A (4x4) with scene = A @ fbx_b.
    The turn is found by trying 0/90/180/270 deg and keeping the one whose surface lies closest to the scene's copy."""
    path = os.path.join(REPO, "Assets", "Art", "Generated", GORGE_FBX[aid], aid + "_v1.fbx")
    b, bf = import_fbx_co(path)
    g = np.empty(len(sc_mesh.vertices) * 3)
    sc_mesh.vertices.foreach_get("co", g)
    g = g.reshape(-1, 3)
    gf = [list(p.vertices) for p in sc_mesh.polygons]
    gs = area_samples(g, gf)
    kd = kdtree.KDTree(len(gs))
    for i, p in enumerate(gs):
        kd.insert(p.tolist(), i)
    kd.balance()
    bs = area_samples(b, bf)
    best = None
    tried = {}
    for deg in (0.0, 90.0, 180.0, 270.0):
        R = np.array(Matrix.Rotation(math.radians(deg), 3, "Z"))
        bb = b @ R.T
        k = (g[:, 2].max() - g[:, 2].min()) / max(bb[:, 2].max() - bb[:, 2].min(), 1e-9)
        bb = bb * k
        lo_b, hi_b, lo_g, hi_g = bb.min(0), bb.max(0), g.min(0), g.max(0)
        off = np.array([(lo_g[0] + hi_g[0] - lo_b[0] - hi_b[0]) / 2, (lo_g[1] + hi_g[1] - lo_b[1] - hi_b[1]) / 2,
                        lo_g[2] - lo_b[2]])
        q = (bs @ R.T) * k + off
        d = np.array([kd.find(p.tolist())[2] for p in q])
        ext = np.maximum(hi_g - lo_g, 1e-9)
        rat = ((bb.max(0) - bb.min(0)) / ext).tolist()
        cand = dict(deg=deg, k=float(k), off=off, mean_nn=float(d.mean()), p95_nn=float(np.percentile(d, 95)),
                    ext_ratio=rat, size=float(np.linalg.norm(ext)))
        tried[str(int(deg))] = round(cand["mean_nn"], 4)
        if best is None or cand["mean_nn"] < best["mean_nn"]:
            best = cand
    A = np.eye(4)
    A[:3, :3] = np.array(Matrix.Rotation(math.radians(best["deg"]), 3, "Z")) * best["k"]
    A[:3, 3] = best["off"]
    rep = {k: jsonable(v) for k, v in best.items()}
    rep["mean_nn_by_turn"] = tried
    rep["fbx"] = os.path.relpath(path, REPO).replace("\\", "/")
    rep["fbx_extent_m"] = jsonable(np.round(b.max(0) - b.min(0), 3))
    return A, rep, b


def pad_instances(pad_ob, pad_me):
    """The pads were merged into one mesh (lotus_kit.pad_at: each a copy of the pad asset, moved, turned about z,
    scaled): get each copy's transform back from its block of vertices (2D Procrustes)."""
    n = len(pad_me.vertices)
    c = np.empty(n * 3)
    pad_me.vertices.foreach_get("co", c)
    c = c.reshape(-1, 3)
    V, _ = mesh_co(pad_ob)
    pr = attr(pad_ob.data, "pad_rand")
    k = len(V) // n
    out, worst = [], 0.0
    cm = c.mean(0)
    C = c - cm
    for i in range(k):
        B = V[i * n:(i + 1) * n]
        bm_ = B.mean(0)
        W = B - bm_
        r = math.sqrt((W ** 2).sum() / max((C ** 2).sum(), 1e-12))
        th = math.atan2((C[:, 0] * W[:, 1] - C[:, 1] * W[:, 0]).sum(), (C[:, 0] * W[:, 0] + C[:, 1] * W[:, 1]).sum())
        R = np.array(Matrix.Rotation(th, 3, "Z"))
        t = bm_ - r * (R @ cm)
        err = float(np.abs((c @ R.T) * r + t - B).max())
        worst = max(worst, err)
        M = np.eye(4)
        M[:3, :3] = R * r
        M[:3, 3] = t
        out.append((M, float(pr[i * n]) if pr is not None else 0.0))
    return out, worst, len(V) - k * n


# ================================================================ the walk: where the rock rises, where it is too steep
def walk_limits(ss, bvh_walls, umax=150.0, du=0.5, slope_deg=40.0):
    PATH = G["PATH"]
    us = np.arange(du, umax + 1e-6, du)
    res = {}
    for side in (1, -1):
        px, py = PATH.point(ss)
        tx, ty = PATH.tangent(ss)
        X = (px[:, None] - side * us[None, :] * ty[:, None])
        Y = (py[:, None] + side * us[None, :] * tx[:, None])
        z, _, _, _, _ = G["floor_eval"](X.ravel(), Y.ravel())
        z = z.reshape(X.shape)
        z0, _, _, _, _ = G["floor_eval"](px, py)
        rock = np.full(len(ss), np.nan)
        for i in range(len(ss)):
            for j in range(len(us)):
                h = bvh_walls.ray_cast((float(X[i, j]), float(Y[i, j]), 600.0), (0.0, 0.0, -1.0), 2000.0)
                if h[0] is not None and h[0].z > z[i, j] + 0.25:
                    rock[i] = us[j]
                    break
        zz = np.concatenate([z0[:, None], z], 1)
        slope = np.abs(np.diff(zz, axis=1)) / du
        steep = np.full(len(ss), np.nan)
        lim = math.tan(math.radians(slope_deg))
        for i in range(len(ss)):
            k = np.nonzero(slope[i] > lim)[0]
            if len(k):
                steep[i] = us[k[0]] - du
        res[side] = (rock, steep)
    return res


# ================================================================ the steps
def run(globs, out, opts=""):
    global G
    G = globs                     # (the scene script's live globals: time_of_day() writes into them)
    for kv in [x for x in opts.split(",") if x.strip()]:
        k, _, v = kv.partition("=")
        OPT[k.strip()] = type(OPT.get(k.strip(), 0.0))(float(v)) if k.strip() in OPT else v
    os.makedirs(out, exist_ok=True)
    log("export ->", out, OPT)
    sk = G["scenery_kit"]
    lk = G["lotus_kit"]
    PATH, BASE, HW = G["PATH"], G["BASE"], G["HW"]
    WZ = float(G["WATER_Z"])
    files = {}
    data = {}

    # ---------------------------------------------------------------- AO (one BVH: walls, floor near the gorge, boulders)
    walls = G["WALL_OBS"]
    floor = G["FLOOR_OB"]
    bould = G["BOULDER_OBS"]
    fco, fvn = mesh_co(floor)
    fme = floor.data
    fvi, fcn, fls, flt = corner_data(fme)
    fs, fu, fdepth, fchan = floor_extra(fco)
    fmat = np.empty(len(fme.polygons), np.int64)
    fme.polygons.foreach_get("material_index", fmat)
    near_f = (fs > G["S_START"] - 10) & (fs < G["S_MOUTH"] + 150) & (np.abs(fu) < HW(np.clip(fs, None, G["S_MOUTH"])) + 60)
    t = time.time()
    Vs, Fs = [], []
    off = 0
    wdat = []
    for ob in walls:
        co, vn = mesh_co(ob)
        vi, cn, ls, lt = corner_data(ob.data)
        wdat.append((ob, co, vn, vi, cn, ls, lt))
        Vs.append(co)
        Fs.append(vi[tri_loops(ls, lt, np.arange(len(lt)))] + off)
        off += len(co)
    # floor faces near the gorge
    fq = vi_f = fvi[tri_loops(fls, flt, np.arange(len(flt)))]
    keepf = near_f[fq].any(1)
    Vs.append(fco)
    Fs.append(fq[keepf] + off)
    off += len(fco)
    bdat = []
    for ob in bould:
        co, vn = mesh_co(ob)
        vi, cn, ls, lt = corner_data(ob.data)
        bdat.append((ob, co, vn, vi, cn, ls, lt))
        Vs.append(co)
        Fs.append(vi[tri_loops(ls, lt, np.arange(len(lt)))] + off)
        off += len(co)
    bvh = BVHTree.FromPolygons(np.vstack(Vs).tolist(), np.vstack(Fs).tolist(), epsilon=0.0)
    nw = sum(len(d[1]) for d in wdat)
    nfw = sum(len(Fs[k]) for k in range(len(wdat)))
    bvh_w = BVHTree.FromPolygons(np.vstack(Vs[:len(wdat)]).tolist(), np.vstack(Fs[:len(wdat)]).tolist(), epsilon=0.0)
    del Vs, Fs, vi_f
    log(f"AO BVH built in {time.time() - t:.1f} s ({nw} wall vertices, {nfw} wall triangles)")
    rays, dist = int(OPT["ao"]), float(OPT["aodist"])
    t = time.time()
    ao_w = []
    for k, (ob, co, vn, vi, cn, ls, lt) in enumerate(wdat):
        hf = attr(ob.data, "hf")
        w_ = attr(ob.data, "w")
        cols_ = int(np.argmax(np.abs(w_ - w_[0]) > 1e-9))
        a_ = compute_ao(bvh, co, vn, hf > -12.0, rays, dist, seed=11 + k)
        ao_w.append(np.clip(grid_blur(a_, cols_, int(OPT["aoblur"])), 0.0, 1.0))
    ao_f = compute_ao(bvh, fco, fvn, near_f, rays, dist, seed=21)
    ao_f = np.clip(grid_blur(ao_f, grid_cols(fco), int(OPT["aoblur"])), 0.0, 1.0)
    ao_b = [compute_ao(bvh, co, vn, np.ones(len(co), bool), rays, dist, seed=31 + i) for i, (_, co, vn, *_r) in enumerate(bdat)]
    log(f"AO: {rays} rays, {dist} m, in {time.time() - t:.1f} s")
    del bvh

    # ---------------------------------------------------------------- rock: the walls (chunked), boulders, back walls
    objs = []
    chunk = int(OPT["chunk"])
    rock_info = {}
    for k, (ob, co, vn, vi, cn, ls, lt) in enumerate(wdat):
        me = ob.data
        s_, hf, edge, w = attr(me, "s"), attr(me, "hf"), attr(me, "edge"), attr(me, "w")
        rec, dip = attr(me, "recess"), attr(me, "dip")
        slab = cattr(me, "slabc")[:, :3]
        # the grid: sections x points; points per section = the run of equal w at the start
        cols = 1
        while cols < len(w) and abs(w[cols] - w[0]) < 1e-9:
            cols += 1
        rows = len(co) // cols
        col = np.concatenate([slab / 2.0, ao_w[k][:, None]], 1)
        uvs = [("uv0_w_y", np.stack([w, co[:, 2]], 1)), ("uv1_w_hf", np.stack([w, hf], 1)),
               ("uv2_s_edge", np.stack([s_, edge], 1)), ("uv3_recess_dip", np.stack([rec, dip], 1))]
        nm = ob.name
        names = []
        for c0 in range(0, rows - 1, chunk):
            c1 = min(rows - 1, c0 + chunk)
            faces = (np.arange(c0, c1)[:, None] * (cols - 1) + np.arange(cols - 1)[None, :]).ravel()
            lt_ = tri_loops(ls, lt, faces)
            o = make_obj(f"{nm}_{c0 // chunk:02d}", co, lt_, vi, cn, uvs, col, "gorge_rock")
            STATS[o.name]["s_range"] = [r4(s_[c0 * cols:(c1 + 1) * cols].min(), 1), r4(s_[c0 * cols:(c1 + 1) * cols].max(), 1)]
            objs.append(o)
            names.append(o.name)
        rock_info[nm] = {"sections": rows, "points_per_section": cols, "chunks": names,
                         "w_offset": 2500.0 if "left" in nm else 0.0}
        log(f"{nm}: {rows} x {cols}, {len(names)} chunks")
    # boulders: one object
    bco, bvi, bcn, blt, bao, buv = [], [], [], [], [], []
    boff, loff = 0, 0
    binfo = []
    for i, (ob, co, vn, vi, cn, ls, lt) in enumerate(bdat):
        me = ob.data
        s_, hf, w, dip = attr(me, "s"), attr(me, "hf"), attr(me, "w"), attr(me, "dip")
        slab = cattr(me, "slabc")[:, :3]
        bco.append(co)
        bvi.append(vi + boff)
        bcn.append(cn)
        blt.append(tri_loops(ls, lt, np.arange(len(lt))) + loff)
        bao.append(np.concatenate([slab / 2.0, ao_b[i][:, None]], 1))
        buv.append((w, co[:, 2], hf, s_, np.zeros(len(co)), np.zeros(len(co)), dip))
        boff += len(co)
        loff += len(vi)
        bx, by, bsz, _ = G["BOULDERS"][i]
        binfo.append({"name": ob.name, "pos": U(ob.location), "size_m": r4(bsz, 2), "s": r4(s_[0], 1),
                      "bbox_unity": [U(co.min(0)), U(co.max(0))]})
    if bco:
        co = np.vstack(bco)
        uu = [np.concatenate([b[j] for b in buv]) for j in range(7)]
        uvs = [("uv0_w_y", np.stack([uu[0], uu[1]], 1)), ("uv1_w_hf", np.stack([uu[0], uu[2]], 1)),
               ("uv2_s_edge", np.stack([uu[3], uu[4]], 1)), ("uv3_recess_dip", np.stack([uu[5], uu[6]], 1))]
        objs.append(make_obj("boulders", co, np.vstack(blt), np.concatenate(bvi), np.vstack(bcn), uvs,
                             np.vstack(bao), "gorge_rock", flat=True))
    # back walls (PEAK_BACK_RANKS: peaks_8..): rock layout, w along their own line
    peak_obs = G["PEAK_OBS"]
    nfront = len(G["PEAK_RANKS"])

    def rank_obj(ob, name, wofs, mat):
        co, vn = mesh_co(ob)
        vi, cn, ls, lt = corner_data(ob.data)
        s_, u_ = PATH.project(co[:, 0], co[:, 1])
        hf = co[:, 2] - BASE(s_)
        w = s_ + wofs
        z0 = np.zeros(len(co))
        col = np.concatenate([np.full((len(co), 3), 0.5), np.ones((len(co), 1))], 1)
        rc = cattr(ob.data, "rockc")
        uvs = [("uv0_w_y", np.stack([w, co[:, 2]], 1)), ("uv1_w_hf", np.stack([w, hf], 1)),
               ("uv2_s_edge", np.stack([s_, z0], 1)), ("uv3_recess_dip", np.stack([z0, z0], 1))]
        o = make_obj(name, co, tri_loops(ls, lt, np.arange(len(lt))), vi, cn, uvs, col, mat)
        return o
    backs = []
    for i, ob in enumerate(peak_obs[nfront:]):
        o = rank_obj(ob, f"backwall_{i}", 7000.0 + 1000.0 * i, "gorge_rock")
        objs.append(o)
        backs.append({"name": o.name, "from": ob.name, "spec": jsonable(G["PEAK_BACK_RANKS"][i])})
    # the upland (the floor's faces in rock): rock layout
    upl_faces = np.nonzero(fmat == 1)[0]
    zero = np.zeros(len(fco))
    hf_f = attr(fme, "hf")
    up_names = []
    if len(upl_faces):
        col = np.concatenate([np.full((len(fco), 3), 0.5), ao_f[:, None]], 1)
        uvs = [("uv0_w_y", np.stack([zero, fco[:, 2]], 1)), ("uv1_w_hf", np.stack([zero, hf_f], 1)),
               ("uv2_s_edge", np.stack([fs, zero], 1)), ("uv3_recess_dip", np.stack([zero, zero], 1))]
        # tiles along y
        fy = fco[fvi[fls[upl_faces]], 1]
        for k, y0 in enumerate(np.arange(fy.min(), fy.max() + 1e-6, 400.0)):
            sel = upl_faces[(fy >= y0) & (fy < y0 + 400.0)]
            if not len(sel):
                continue
            o = make_obj(f"upland_{k:02d}", fco, tri_loops(fls, flt, sel), fvi, fcn, uvs, col, "gorge_rock", up=True)
            objs.append(o)
            up_names.append(o.name)
    files["gorge_rock.fbx"] = fbx(os.path.join(out, "gorge_rock.fbx"), objs)
    data["rock"] = {"walls": rock_info, "boulders": binfo, "back_walls": backs, "upland": up_names}

    # ---------------------------------------------------------------- ground: the floor's sand faces, tiled
    objs = []
    ripk, glitk, wet, mossy = attr(fme, "ripk"), attr(fme, "glitk"), attr(fme, "wet"), attr(fme, "mossy")
    col = np.stack([wet, mossy, ripk, ao_f], 1)
    uvs = [("uv0_x_z", np.stack([fco[:, 0], fco[:, 1]], 1)), ("uv1_s_u", np.stack([fs, fu], 1)),
           ("uv2_hf_depth", np.stack([hf_f, fdepth], 1)), ("uv3_chan_glit", np.stack([fchan, glitk], 1))]
    sand = np.nonzero(fmat == 0)[0]
    fcx = fco[fvi[fls[sand]], 0]
    fcy = fco[fvi[fls[sand]], 1]
    px_all, _ = PATH.point(np.arange(G["S_START"], G["S_END"], 2.0))
    xa, xb = float(px_all.min() - 150.0), float(px_all.max() + 150.0)
    tiles = []
    ystep = 150.0
    for j, y0 in enumerate(np.arange(fcy.min(), fcy.max() + 1e-6, ystep)):
        for i, (xl, xh, tag) in enumerate(((-1e9, xa, "w"), (xa, xb, "c"), (xb, 1e9, "e"))):
            sel = sand[(fcy >= y0) & (fcy < y0 + ystep) & (fcx >= xl) & (fcx < xh)]
            if not len(sel):
                continue
            o = make_obj(f"floor_{j:02d}{tag}", fco, tri_loops(fls, flt, sel), fvi, fcn, uvs, col, "gorge_sand", up=True)
            objs.append(o)
            tiles.append(o.name)
    files["gorge_ground.fbx"] = fbx(os.path.join(out, "gorge_ground.fbx"), objs)
    data["ground"] = {"tiles": tiles, "tile_y_step_m": ystep, "centre_x_band_unity": [r4(xa, 1), r4(xb, 1)]}

    # ---------------------------------------------------------------- far: massifs (decimated), night ridges, peak ranks
    objs = []
    far_info = []
    dg = bpy.context.evaluated_depsgraph_get()

    def decimated(ob, limit):
        me0 = ob.data
        tris0 = sum(len(p.vertices) - 2 for p in me0.polygons)
        tmp = bpy.data.objects.new("dec_tmp", me0)
        bpy.context.scene.collection.objects.link(tmp)
        md = tmp.modifiers.new("dec", "DECIMATE")
        md.ratio = min(1.0, limit / max(tris0, 1) * 0.98)
        md.use_collapse_triangulate = True
        tri = tmp.modifiers.new("tri", "TRIANGULATE")
        bpy.context.view_layer.update()
        me = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
        bpy.data.objects.remove(tmp, do_unlink=True)
        while len(me.polygons) > limit:
            tmp = bpy.data.objects.new("dec_tmp", me)
            bpy.context.scene.collection.objects.link(tmp)
            md = tmp.modifiers.new("dec", "DECIMATE")
            md.ratio = limit / len(me.polygons) * 0.97
            md.use_collapse_triangulate = True
            bpy.context.view_layer.update()
            me2 = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
            bpy.data.objects.remove(tmp, do_unlink=True)
            bpy.data.meshes.remove(me)
            me = me2
        me.polygons.foreach_set("use_smooth", np.ones(len(me.polygons), bool))
        me.set_sharp_from_angle(angle=math.radians(25.0))
        me.update()
        return me, tris0
    for lst, tag in (("far", "massif"), ("nfar", "night_ridge")):
        for ob in sk.OBJ.get(lst, []):
            me, tris0 = decimated(ob, int(OPT["massif_tris"]))
            tmp = bpy.data.objects.new("dec_src", me)
            bpy.context.scene.collection.objects.link(tmp)
            tmp.matrix_world = ob.matrix_world
            co, vn = mesh_co(tmp)
            vi, cn, ls, lt = corner_data(me)
            idx = int(ob.name.split("_")[-1])
            name = f"{tag}_{idx}"
            uvs = [("uv0_x_z", np.stack([co[:, 0], co[:, 1]], 1))]
            o = make_obj(name, co, tri_loops(ls, lt, np.arange(len(lt))), vi, cn, uvs, None, "gorge_massif")
            bpy.data.objects.remove(tmp, do_unlink=True)
            objs.append(o)
            spec = G["SC_FAR_MASSIFS"][idx] if lst == "far" else G["SC_NIGHT_RIDGES"][idx - 100]
            rec = {"name": name, "from": ob.name, "kind": spec[4] if lst == "far" else "dune", "spec": jsonable(spec),
                   "tris_before": tris0, "tris": STATS[name]["tris"], "top": U(ob["top"]),
                   "shots_only": [x for x in str(ob.get("shots", "")).split(",") if x],
                   "fade_into_horizon": r4(ob["fade"], 3) if "fade" in ob else None}
            if lst == "far" and idx == 2:
                rec["replace_me"] = ("the main peak the shallows shot sees: one big triangle (known, PAINTERLY_RECIPE 10.5); "
                                     "kept as it is in this export, its own object so it can be swapped")
            far_info.append(rec)
    peaks = []
    for i, ob in enumerate(peak_obs[:nfront]):
        o = rank_obj(ob, f"peaks_{i}", 20000.0 + 1000.0 * i, "gorge_peaks")
        objs.append(o)
        peaks.append({"name": o.name, "from": ob.name, "spec": jsonable(G["PEAK_RANKS"][i])})
    files["gorge_far.fbx"] = fbx(os.path.join(out, "gorge_far.fbx"), objs)
    data["far"] = {"massifs": far_info, "peak_ranks": peaks}

    # ---------------------------------------------------------------- water: the open water (s >= 100) and the thread
    objs = []
    wob = G["WATER_OBS"][0]
    co, vn = mesh_co(wob)
    vi, cn, ls, lt = corner_data(wob.data)
    ws, wd = attr(wob.data, "s"), attr(wob.data, "depth")
    _, wu = PATH.project(co[:, 0], co[:, 1])
    fq = vi.reshape(-1, 4)
    WATER_OPEN_FROM = 100.0
    keep = np.nonzero((ws[fq].max(1) >= WATER_OPEN_FROM) & (wd[fq].max(1) > -0.3))[0]
    uvs = [("uv0_x_z", np.stack([co[:, 0], co[:, 1]], 1)), ("uv1_s_depth", np.stack([ws, wd], 1)),
           ("uv2_u", np.stack([wu, np.zeros(len(co))], 1))]
    objs.append(make_obj("open_water", co, tri_loops(ls, lt, keep), vi, cn, uvs, None, "gorge_water", up=True))
    tob = G["WATER_OBS"][1]
    co, vn = mesh_co(tob)
    vi, cn, ls, lt = corner_data(tob.data)
    ts_, td = attr(tob.data, "s"), attr(tob.data, "depth")
    _, tu_ = PATH.project(co[:, 0], co[:, 1])
    uvs = [("uv0_x_z", np.stack([co[:, 0], co[:, 1]], 1)), ("uv1_s_depth", np.stack([ts_, td], 1)),
           ("uv2_u", np.stack([tu_, np.zeros(len(co))], 1))]
    objs.append(make_obj("thread", co, tri_loops(ls, lt, np.arange(len(lt))), vi, cn, uvs, None, "gorge_water", up=True))
    files["gorge_water.fbx"] = fbx(os.path.join(out, "gorge_water.fbx"), objs)

    # ---------------------------------------------------------------- lotus: the bent stems and the pads, merged as built
    objs = []
    for key, mat in (("stem", "lotus_stem"), ("pad", "lotus_pad")):
        for ob in lk.OBJS[key]:
            co, vn = mesh_co(ob)
            vi, cn, ls, lt = corner_data(ob.data)
            lu = np.zeros(len(vi) * 2, np.float32)
            if len(ob.data.uv_layers):
                lay = ob.data.uv_layers[0]
                try:
                    lay.uv.foreach_get("vector", lu)
                except Exception:
                    lay.data.foreach_get("uv", lu)
            pr = attr(ob.data, "pad_rand")
            colr = None
            if pr is not None:
                colr = np.stack([pr, np.zeros(len(co)), np.zeros(len(co)), np.ones(len(co))], 1)
            objs.append(make_obj(f"lotus_{key}s", co, tri_loops(ls, lt, np.arange(len(lt))), vi, cn,
                                 (), colr, mat, loop_uvs=[("uv0", lu.reshape(-1, 2))]))
    files["gorge_lotus.fbx"] = fbx(os.path.join(out, "gorge_lotus.fbx"), objs)

    # ---------------------------------------------------------------- the walk: route samples, walk limits, collider
    t = time.time()
    ss = np.arange(G["S_START"], G["S_END"] + 1e-6, 2.0)
    lim = walk_limits(ss, bvh_w)
    log(f"walk limits in {time.time() - t:.1f} s")
    route = route_samples(ss, lim)
    data["route"] = route
    col_rec, col_err = build_collider(route, out)
    files["floor_collider.fbx"] = col_rec
    data["collider"] = col_err

    # ---------------------------------------------------------------- the rest of the JSON
    data.update(scene_tables(out))
    data["files"] = files
    data["objects"] = STATS
    write_json(out, data)
    log("done")
    return data


# ================================================================ route, channel, grounding
def route_samples(ss, lim):
    PATH, BASE, HW = G["PATH"], G["BASE"], G["HW"]
    WZ = float(G["WATER_Z"])
    px, py = PATH.point(ss)
    tx, ty = PATH.tangent(ss)
    z0, _, _, _, _ = G["floor_eval"](px, py)
    # the thread's level along it
    th = G["WATER_OBS"][1]
    tco, _ = mesh_co(th)
    tst = attr(th.data, "s").reshape(-1, 25)[:, 0]
    tlev = tco[:, 2].reshape(-1, 25)[:, 0]
    t0, t1, t2, t3 = G["THREAD_S"]
    tu = G["thread_u"](ss)
    pts = []
    for i, s in enumerate(ss.tolist()):
        water_y, depth = None, 0.0
        if s < G["WATER_END"] and z0[i] < WZ:
            water_y, depth = WZ, WZ - z0[i]
        elif t0 <= s <= t3 and abs(tu[i]) < 12.0:
            lv = float(np.interp(s, tst, tlev))
            if lv > z0[i]:
                water_y, depth = lv, lv - z0[i]
        rl, sl = lim[1][0][i], lim[1][1][i]
        rr, sr = lim[-1][0][i], lim[-1][1][i]

        def nn(v):
            return None if not np.isfinite(v) else r4(v, 2)
        pts.append({"s": r4(s, 1), "pos": U((px[i], py[i], z0[i])), "tangent": U((tx[i], ty[i], 0.0)),
                    "ground_y": r4(z0[i], 3), "water_y": None if water_y is None else r4(water_y, 3),
                    "depth": r4(depth, 3), "rock_left": nn(rl), "rock_right": nn(rr), "steep_left": nn(sl),
                    "steep_right": nn(sr), "half_width": r4(HW(min(s, G["S_MOUTH"])), 2)})
    # the boat's channel and where it grounds
    draft = -float(G["BOAT_SINK"])
    ch = []
    ground_line = None
    chan_end = None
    us = np.arange(-120.0, 120.0 + 1e-6, 0.5)
    for i, s in enumerate(ss.tolist()):
        if s < 0.0 or s >= G["WATER_END"]:
            continue
        X = px[i] - us * ty[i]
        Y = py[i] + us * tx[i]
        z, _, _, _, _ = G["floor_eval"](X, Y)
        d = WZ - z
        if ground_line is None and float(np.interp(0.0, us, d)) < draft:
            ground_line = s
        ok = d >= draft
        if not ok.any():
            if chan_end is None:
                chan_end = s
            continue
        j0 = int(np.argmin(np.abs(us))) if ok[int(np.argmin(np.abs(us)))] else int(np.argmax(np.where(ok, d, -1e9)))
        a = j0
        while a > 0 and ok[a - 1]:
            a -= 1
        b = j0
        while b < len(us) - 1 and ok[b + 1]:
            b += 1
        uc = 0.5 * (us[a] + us[b])
        ch.append({"s": r4(s, 1), "centre": U((px[i] - uc * ty[i], py[i] + uc * tx[i], WZ)), "u_centre": r4(uc, 2),
                   "half_width": r4(0.5 * (us[b] - us[a]), 2), "max_depth": r4(d[a:b + 1].max(), 3)})
    sh = G["SHOTS"]["shallows"]["boat"]
    stations = {"pool": [0.0, 150.0], "shallows": [150.0, 300.0], "dry": [300.0, 430.0], "sink": [430.0, 570.0],
                "mouth": [570.0, 650.0]}
    thread = []
    for s in np.arange(t0, t3 + 1e-6, 2.0).tolist():
        u = float(G["thread_u"](np.array([s]))[0])
        x, y = PATH.point(s)
        tx_, ty_ = PATH.tangent(s)
        cw = G["CH_W"] + sum(pw * math.exp(-((s - ps) / pl) ** 2) for ps, pw, pd, pl in G["THREAD_POOLS"])
        lv = float(np.interp(s, tst, tlev))
        thread.append({"s": r4(s, 1), "centre": U((float(x - u * ty_), float(y + u * tx_), lv)), "u": r4(u, 2),
                       "channel_half_width": r4(cw, 2), "level_y": r4(lv, 3)})
    return {"step_m": 2.0, "samples": pts, "stations": stations,
            "boat": {"draft_m": r4(draft, 3), "grounds_on_line_s": ground_line, "channel_ends_s": chan_end,
                     "shallows_shot_boat": {"s": sh[0], "u": sh[1], "on": sh[3]},
                     "how": ("grounds_on_line_s: the first s >= 0 (every 2 m) where the water on the walking line (u 0) "
                             "is shallower than the boat's draft (-BOAT_SINK, the hull's bottom under the water); "
                             "channel_ends_s: the first s where no point across the valley (u -120..120 every 0.5 m) "
                             "is that deep. The shallows shot puts the boat further on, beached on the landing "
                             "tongue (LANDING), at shallows_shot_boat.")},
            "channel": ch, "thread": thread,
            "walk_notes": ("rock_left / rock_right: m from the line (+ = left, - = right is given as a positive "
                           "distance) to the first point where a wall's rock stands more than 0.25 m above the "
                           "floor (a ray from above, every 0.5 m, up to 150 m; null = none). steep_*: the first "
                           "point where the floor rises more steeply than 40 deg across the line. Not walkable: "
                           "past either; water deeper than ~0.3 m (depth here is on the line; across the valley "
                           "use the floor mesh's uv2.y); the boulders (rock.boulders).")}


def build_collider(route, out):
    """The walkable corridor as one mesh: the floor height field on an (s, u) grid out to the rock (+ 10 m), decimated
    to <= collider_tris triangles."""
    PATH = G["PATH"]
    s0, s1 = 140.0, 700.0
    ss = np.arange(s0, s1 + 1e-6, 1.5)
    rs = np.array([p["s"] for p in route["samples"]])

    def lim(key):
        v = np.array([p[key] if p[key] is not None else 150.0 for p in route["samples"]], float)
        return np.interp(ss, rs, v)
    ul = np.minimum(lim("rock_left") + 10.0, 160.0)
    ur = np.minimum(lim("rock_right") + 10.0, 160.0)
    ncol = 121
    fr = np.linspace(0.0, 1.0, ncol)
    px, py = PATH.point(ss)
    tx, ty = PATH.tangent(ss)
    U_ = -ur[:, None] + (ul + ur)[:, None] * fr[None, :]
    X = px[:, None] - U_ * ty[:, None]
    Y = py[:, None] + U_ * tx[:, None]
    z, _, _, _, _ = G["floor_eval"](X.ravel(), Y.ravel())
    V = np.stack([X.ravel(), Y.ravel(), z], 1)
    me = G["grid_mesh"]("collider_src", V, len(ss), ncol)
    tmp = bpy.data.objects.new("collider_src", me)
    bpy.context.scene.collection.objects.link(tmp)
    tris0 = 2 * (len(ss) - 1) * (ncol - 1)
    md = tmp.modifiers.new("dec", "DECIMATE")
    md.ratio = OPT["collider_tris"] / tris0 * 0.97
    md.use_collapse_triangulate = True
    tmp.modifiers.new("tri", "TRIANGULATE")
    bpy.context.view_layer.update()
    me2 = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
    bpy.data.objects.remove(tmp, do_unlink=True)
    co = np.empty(len(me2.vertices) * 3)
    me2.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vi, cn, ls, lt = corner_data(me2)
    # its error against the floor, inside the walkable part
    bvh = BVHTree.FromPolygons(co.tolist(), [list(p.vertices) for p in me2.polygons])
    rng = np.random.default_rng(5)
    n = 6000
    sv = rng.uniform(s0 + 2, s1 - 2, n)
    a = rng.uniform(-1, 1, n)
    ulr = np.where(a > 0, np.interp(sv, ss, ul) - 10.0, np.interp(sv, ss, ur) - 10.0)
    uv = a * np.maximum(ulr, 0.0)
    pxs, pys = PATH.point(sv)
    txs, tys = PATH.tangent(sv)
    Xs, Ys = pxs - uv * tys, pys + uv * txs
    zt, _, _, _, _ = G["floor_eval"](Xs, Ys)
    err = np.full(n, np.nan)
    for i, (x, y, zz) in enumerate(zip(Xs.tolist(), Ys.tolist(), zt.tolist())):
        h = bvh.ray_cast((x, y, 1000.0), (0.0, 0.0, -1.0), 3000.0)
        if h[0] is not None:
            err[i] = h[0].z - zz
    rs_ = np.array([p["s"] for p in route["samples"]])
    stl = np.interp(sv, rs_, np.array([p["steep_left"] if p["steep_left"] is not None else 150.0 for p in route["samples"]]))
    str_ = np.interp(sv, rs_, np.array([p["steep_right"] if p["steep_right"] is not None else 150.0 for p in route["samples"]]))
    gentle = np.abs(uv) < np.where(uv > 0, stl, str_)
    ok = np.isfinite(err)
    bands = {}
    for nm_, m_ in (("within_6m_of_line", np.abs(uv) < 6.0), ("gentle_ground", gentle), ("steep_ramps", ~gentle)):
        e_ = np.abs(err[ok & m_])
        if len(e_):
            bands[nm_] = {"n": int(len(e_)), "mean": r4(e_.mean(), 3), "p95": r4(np.percentile(e_, 95), 3),
                          "max": r4(e_.max(), 3)}
    err = np.abs(err[ok])
    o = make_obj("floor_collider", co, tri_loops(ls, lt, np.arange(len(lt))), vi, cn, (), None, "collider", up=True)
    rec = fbx(os.path.join(out, "floor_collider.fbx"), [o])
    bpy.data.meshes.remove(me2)
    info = {"s_range": [s0, s1], "grid": [len(ss), ncol], "tris_before": tris0, "tris": rec["tris"],
            "outset_m": 10.0,
            "height_error_m": {"samples": int(len(err)), "mean": r4(err.mean(), 3), "p95": r4(np.percentile(err, 95), 3),
                               "max": r4(err.max(), 3), "by_band": bands},
            "how": ("the floor's height (floor_eval, the same function the render mesh is made from) on a grid along "
                    "the line: s 140..700 every 1.5 m, 121 points across from rock_right + 10 m to rock_left + 10 m "
                    "(capped at 160 m), decimated (collapse) to the triangle budget. Error measured at random points "
                    "inside the walkable band (|u| < rock limit), vertical distance to floor_eval.")}
    log("collider:", info["height_error_m"])
    return rec, info


# ================================================================ instances, cameras, time, look
def scene_tables(out):
    sk, lk = G["scenery_kit"], G["lotus_kit"]
    PATH = G["PATH"]
    res = {}
    # ---- the gorge assets: how the scene's copies sit on the Unity FBX
    fits, Afit, bfbx = {}, {}, {}
    for aid in GORGE_FBX:
        a = sk.ASSETS.get(aid)
        if not a:
            continue
        A, rep, b = fit_asset(aid, a["mesh"])
        fits[aid] = rep
        Afit[aid] = A
        bfbx[aid] = b
        log(f"fit {aid}: turn {rep['deg']}, k {rep['k']:.4f}, mean nn {rep['mean_nn']:.4f} m, ext ratio {rep['ext_ratio']}")
    res["asset_fit"] = fits
    # ---- scenery instances
    inst = []
    worst = {}
    for ob in sk.OBJ["near"] + [(o) for v in sk.OBJ["fg"].values() for o in v]:
        aid = ob.get("aid")
        shot = next((k for k, v in sk.OBJ["fg"].items() if ob in v), None)
        Mw = np.array(ob.matrix_world)
        s_, u_ = PATH.project(np.array([Mw[0, 3]]), np.array([Mw[1, 3]]))
        rec = {"name": ob.name, "asset": aid, "kind": ob.get("akind"), "s": r4(s_[0], 1), "u": r4(u_[0], 2),
               "colour": [r4(c, 4) for c in ob.color], "shot_only": shot,
               "dry": r4(ob["dry"], 3) if "dry" in ob else None}
        co, _ = mesh_co(ob)
        rec["height_m"] = r4(co[:, 2].max() - co[:, 2].min(), 3)
        rec["width_m"] = r4(max(co[:, 0].max() - co[:, 0].min(), co[:, 1].max() - co[:, 1].min()), 3)
        if aid in Afit:
            d, R, t = mat_to_unity(Mw @ Afit[aid])
            rec.update(d)
            rec["prefab"] = f"Assets/Lulu/Prefabs/{GORGE_FBX[aid]}/{aid}.prefab"
            # check: the Unity FBX placed by this transform against the scene's copy (bounding boxes, Unity frame)
            b = bfbx[aid]
            pu = unity_apply(R, t, b @ Q3.T)
            sw = co @ P3.T
            e = float(max(np.abs(pu.min(0) - sw.min(0)).max(), np.abs(pu.max(0) - sw.max(0)).max()))
            worst[aid] = max(worst.get(aid, 0.0), e / max(rec["height_m"], rec["width_m"], 1e-3))
        elif aid:
            d, R, t = mat_to_unity(Mw)
            rec.update(d)
            rec["prefab"] = None
            rec["note"] = ("no Unity FBX of this asset yet: the transform is for an FBX made from its clean GLB by "
                           "export_clean_fbx.py WITHOUT --height/--width/--rot-z (1:1 with the GLB, pivot at the "
                           "bottom centre)")
        else:
            d, R, t = mat_to_unity(Mw)
            rec.update(d)
            rec["prefab"] = None
            rec["procedural_mesh"] = ob.data.name
        inst.append(rec)
    res["scenery_instances"] = inst
    res["scenery_fit_check"] = {k: r4(v, 4) for k, v in worst.items()}
    log("scenery instances:", len(inst), "bbox check (share of size):", res["scenery_fit_check"])
    # ---- lotus
    rev = {}
    for aid, me in lk.MESHES.items():
        rev[me.name] = aid
    lot = {"leaves": [], "flowers": [], "reeds": [], "pads": [], "fish": [], "fireflies": []}
    for ob in lk.OBJS["leaf"]:
        aid = rev.get(ob.data.name)
        d, _, _ = mat_to_unity(np.array(ob.matrix_world))
        d.update({"asset": aid, "fbx": LOTUS_FBX.get(aid), "layer": ob["layer"], "tone": int(ob["tone"]),
                  "radius_m": r4(ob.scale[0], 3), "navel_y": r4(ob.location.z, 3)})
        lot["leaves"].append(d)
    for ob in lk.OBJS["flower"]:
        aid = rev.get(ob.data.name)
        d, _, _ = mat_to_unity(np.array(ob.matrix_world))
        d.update({"asset": aid, "fbx": LOTUS_FBX.get(aid), "size_m": r4(ob.scale[0], 3), "y": r4(ob.location.z, 3)})
        lot["flowers"].append(d)
    for ob in lk.OBJS["reed"]:
        aid = rev.get(ob.data.name)
        d, _, _ = mat_to_unity(np.array(ob.matrix_world))
        d.update({"asset": aid, "fbx": LOTUS_FBX.get(aid)})
        lot["reeds"].append(d)
    pads, perr, rest = pad_instances(lk.OBJS["pad"][0], lk.MESHES["pad"])
    for M, pr in pads:
        d, _, _ = mat_to_unity(M)
        d.update({"asset": "pad", "fbx": LOTUS_FBX["pad"], "rand": r4(pr, 4)})
        lot["pads"].append(d)
    lot["pads_recovery_max_error_m"] = r4(perr, 5)
    lot["pads_leftover_vertices"] = int(rest)
    for ob in lk.OBJS["fish"]:
        d, _, _ = mat_to_unity(np.array(ob.matrix_world))
        d.update({"length_m": r4(ob.scale[0], 3), "mesh": ob.data.name})
        lot["fish"].append(d)
    for ob in lk.OBJS["fly"]:
        co, _ = mesh_co(ob)
        k = 20
        for i in range(len(co) // k):
            lot["fireflies"].append(U(co[i * k:(i + 1) * k].mean(0)))
    lot["notes"] = ("rot / scale are for the Unity prefab of `fbx` (Assets/Art/Generated/plant/<fbx>.fbx, prefab "
                    "Assets/Lulu/Prefabs/plant/<id without _vN>.prefab). The stems are bent copies (lotus_kit.stem_into) "
                    "and come only as the merged mesh lotus_stems in gorge_lotus.fbx; the pads come both ways (merged "
                    "lotus_pads, and here as instances recovered from it). Fish: Blender's copies of the goldfish GLBs "
                    "(no Unity prefab checked): position, rotation as for an FBX made 1:1 from the GLB, length.")
    res["lotus"] = lot
    log("lotus:", {k: len(v) for k, v in lot.items() if isinstance(v, list)}, "pad recovery err", perr)
    # ---- clouds, mist, the night's cards
    cards = []
    for lst in ("cloud", "night"):
        for ob in sk.OBJ.get(lst, []):
            if ob.name.startswith("sc_ncloud"):
                continue
            kind = ob["kind"]
            fade = list(G["SC_NIGHT_FADE"]) if lst == "cloud" else list(G["SC_NIGHT_T"])
            cards.append({"name": ob.name, "kind": kind, "bottom_centre": U(ob.location), "width_m": r4(ob.scale[0] * 2, 2),
                          "height_m": r4(ob.scale[2], 2), "seed": r4(ob["seed"], 2), "opacity": r4(ob["opa"], 3),
                          "fade": {"out" if lst == "cloud" else "in": fade},
                          "shots_only": list(G["SC_FAR_SHOTS"]) if lst == "cloud" else list(G["SC_NIGHT_SHOTS"])})
    res["cards"] = cards
    mist = []
    for ob, spec in zip(G["MIST_OBS"], G["MIST_BANDS"]):
        s, z0, h, length, dens, low, extra = spec
        tx, ty = PATH.tangent(s)
        mist.append({"name": ob.name, "s": s, "base_centre": U(ob.location), "along_dir": U((float(tx), float(ty), 0.0)),
                     "size": {"across": r4(2 * (float(G["HW"](s)) + extra), 1), "along": length, "height": h},
                     "density_per_m": dens * G["MIST_GAIN"], "low": low,
                     "profile": ("a box (across x along x height) on base_centre; density = density_per_m x "
                                 "along-fade (smooth 0..0.35 / 0.65..1 of its length) x across-fade (0..0.12 / "
                                 "0.88..1) x (low exp(-3 h) + (1 - low) exp(-(3 (h - 0.5))^2)), h = 0..1 up the box; "
                                 "scatter colour MIST_KEYS(t), anisotropy MIST_ANISO")})
    res["mist_volumes"] = mist
    # ---- shots: cameras, Lulu, boat, dog
    shots = {}
    aspect = float(G["ASPECT"])
    for nm in G["SHOTS"]:
        G["CUR_SHOT"][0] = nm
        G["set_shot"](nm)
        bpy.context.view_layer.update()
        cam = bpy.context.scene.camera
        Mc = np.array(cam.matrix_world)
        fwd = -Mc[:3, 2]
        up = Mc[:3, 1]
        fu, uu = P3 @ fwd, P3 @ up
        right = np.cross(uu, fu)
        Rm = np.stack([right, uu, fu], 1)
        q = Matrix(Rm.tolist()).to_quaternion()
        lens = cam.data.lens
        hf = 2 * math.degrees(math.atan(18.0 / lens))
        vf = 2 * math.degrees(math.atan(18.0 / lens / aspect))
        sh = G["SHOTS"][nm]
        rec = {"t": G["shot_t"](nm), "s": sh["cam"][0], "pos": [r4(v) for v in P3 @ Mc[:3, 3]],
               "forward": [r4(v, 6) for v in fu], "up": [r4(v, 6) for v in uu],
               "rot": [r4(q.x, 6), r4(q.y, 6), r4(q.z, 6), r4(q.w, 6)], "lens_mm": lens, "sensor_mm": 36.0,
               "sensor_fit": "horizontal", "aspect": r4(aspect, 5), "hfov_deg": r4(hf, 3), "vfov_deg": r4(vf, 3),
               "fstop": sh.get("fstop"), "spec": jsonable(sh)}
        props = {}
        for oname in ("lulu", "dog", "boat"):
            o = bpy.data.objects[oname]
            if o.hide_render:
                continue
            if oname == "boat":
                parts = []
                for ch in o.children:
                    d, _, _ = mat_to_unity(np.array(ch.matrix_world))
                    d["part"] = ch.name
                    d["fbx"] = "prop_boat_v1" if ch.name.startswith("boat_hull") else "prop_oar_v1"
                    parts.append(d)
                props["boat"] = {"root": mat_to_unity(np.array(o.matrix_world))[0], "parts": parts}
            else:
                d, _, _ = mat_to_unity(np.array(o.matrix_world))
                feet = Vector(o.location) + Vector((0.0, 0.0, float(o["foot"])))
                d["feet"] = U(feet)
                d["fbx"] = "Assets/Art/Incoming/char_lulu_v03.fbx" if oname == "lulu" else "Assets/Art/Incoming/char_dog_v01.fbx"
                d["height_m"] = G["LULU_H"] if oname == "lulu" else G["DOG_H"]
                props[oname] = d
        rec["props"] = props
        shots[nm] = rec
    res["shots"] = shots
    res["s_to_t"] = {"keys": [[G["SHOTS"][n]["cam"][0], G["shot_t"](n)] for n in ("pool", "shallows", "dry", "sink", "mouth")],
                     "note": ("each station's camera s against its t (PAINTERLY_RECIPE 10.2: piecewise between these, "
                              "smoothed, forward only). The overview shot (t 0) is not on the walk.")}
    # ---- the anchor: s 0
    x0, y0 = PATH.point(0.0)
    tx0, ty0 = PATH.tangent(0.0)
    z0 = float(G["floor_eval"](np.array([float(x0)]), np.array([float(y0)]))[0][0])
    res["anchor"] = {"s0_pos": U((float(x0), float(y0), float(G["WATER_Z"]))), "s0_floor_y": r4(z0, 3),
                     "s0_tangent": U((float(tx0), float(ty0), 0.0)), "water_y": float(G["WATER_Z"]),
                     "path_points_blender_xy": jsonable(G["PATH_POINTS"]), "path_origin_index": G["PATH_ORIGIN"],
                     "note": ("the gorge keeps its own origin: s 0 (the stream's outlet) at x 0, z 0, the pool's water "
                              "at y 0, the line leaving along +z. Unity places the package with ONE rigid transform: "
                              "s0_pos onto RiverCourse.Center(970), s0_tangent onto the river's tangent there "
                              "(TECH_PLAN section 3). Do not scale.")}
    res["lotus_water"] = lotus_water()
    res["profiles"] = profiles()
    res["time"] = time_tables()
    res["materials"] = material_tables()
    res["look"] = look_dump()
    return res


def lotus_water():
    PATH, HW = G["PATH"], G["HW"]
    left, right = [], []
    for s in np.arange(G["S_START"], 112.0, 5.0).tolist():
        x, y = PATH.point(s)
        tx, ty = PATH.tangent(s)
        w = float(HW(s)) + 40.0
        left.append(U((float(x - w * ty), float(y + w * tx), G["WATER_Z"])))
        right.append(U((float(x + w * ty), float(y - w * tx), G["WATER_Z"])))
    return {"water_y": float(G["WATER_Z"]), "s_range": [G["S_START"], 110.0], "outline_left": left, "outline_right": right,
            "blend": {"LOTUS_WATER_S": list(G["LOTUS_WATER_S"]), "SC_WATER_S": list(G["SC_WATER_S"])},
            "note": ("the lotus zone's water is a flat sheet at water_y (no mesh exported): s < LOTUS_WATER_S[0] the "
                     "stream's own water (Unity: the river's water shader), LOTUS_WATER_S[0..1] blending into the "
                     "gorge's water, from SC_WATER_S[0..1] blending into the open mirror. open_water (gorge_water.fbx) "
                     "starts at s 100 and overlaps the sheet from 100 to 110. The outline is the valley half width + "
                     "40 m either side (the sheet runs under the walls and the floor; depth <= 0 there).")}


def profiles():
    s = np.arange(-330.0, 2000.0 + 1e-6, 2.0)
    G_ = G
    out = {"s0": -330.0, "ds": 2.0, "n": len(s)}
    for nm in ("BASE", "HW", "DISH", "TOP", "RAMP_H", "RAMP_W", "DRIFT", "RIPK", "GLITK", "TALUS"):
        out[nm.lower()] = [r4(v, 3) for v in G_[nm](s)]
    rc = G_["ROCK_COL"](s)
    sc = G_["SAND_COL"](s)
    out["rock_colour_linear"] = [[r4(v, 5) for v in c] for c in rc]
    out["sand_colour_linear"] = [[r4(v, 5) for v in c] for c in sc]
    out["note"] = ("Blender's own profiles (Prof: keys linear, then a gaussian blur of PROFILE_BLUR m), sampled every "
                   "2 m from s -330: index = (s + 330) / 2. rock/sand_colour_linear are ROCK_COL / SAND_COL, i.e. the "
                   "sRGB keys turned linear and blurred: use these for _RockRamp / _SandRamp.")
    return out


def time_tables():
    g = G
    raw = {}
    srgb_keys = ("SKY_TOP_KEYS", "SKY_HORIZON_KEYS", "SUN_GLOW_KEYS", "MIST_KEYS")
    for k in ("SUN_KEYS", "SKY_TOP_KEYS", "SKY_HORIZON_KEYS", "SKY_LIGHT_KEYS", "SKY_LIGHT_COLOUR_KEYS", "SUN_GLOW_KEYS",
              "EXPOSURE_KEYS", "AIR_KEYS", "HAZE_KEYS", "MIST_KEYS"):
        raw[k] = jsonable(g[k])
    raw["colour_spaces"] = {
        "SUN_KEYS[4]": "linear (light colour)", "SKY_TOP_KEYS / SKY_HORIZON_KEYS": "sRGB (shader takes S())",
        "SKY_LIGHT_COLOUR_KEYS": "linear multiplier, divided by its own max in the world shader",
        "SUN_GLOW_KEYS": "sRGB", "HAZE_KEYS[4], [5]": "sRGB", "MIST_KEYS": "sRGB",
        "None at t 1": "the night desert's own value (NIGHT block below)"}
    raw["NIGHT"] = jsonable(g["NIGHT"])
    for k in ("NIGHT_FADE", "STAR_FADE", "MOON_SHOW", "MOONLIGHT_FADE", "HAZE_NIGHT_T", "HAZE_SUN_SHARP", "HAZE_LOW_BELOW",
              "MOON_AZ", "MOON_EL", "SUN_ANGLE", "SUN_GLOW_SHARP", "SUN_GLOW_HEIGHT", "SKY_GRAD", "PAINT_FILTER",
              "PAINT_SIZE", "PAINT_SHARP", "PAINT_ECCENTRICITY", "PAINT_T", "SC_NIGHT_FADE", "SC_NIGHT_T", "SC_NIGHT_KEY",
              "MOON_LIGHT", "MOON_LIGHT_COLOUR", "MOON_LIGHT_ANGLE", "FILL_LIGHT", "FILL_COLOUR", "FILL_EL",
              "FILL_SHADOW", "FILL_MOON_TRIM", "STAR_GLOW", "T_OVERVIEW", "T_POOL", "T_SHALLOWS", "T_DRY", "T_SINK",
              "T_MOUTH"):
        if k in g:
            raw[k] = jsonable(g[k])
    keep = {k: g[k] for k in ("SKY_TOP", "SKY_HORIZON", "SKY_LIGHT", "SKY_LIGHT_COLOUR", "SKY_LEFT_AMOUNT",
                              "SKY_ZENITH_DARK", "SKY_GLOW", "SKY_LOW", "SKY_BAND", "SKY_NEBULA", "CUR_SUN_AZ",
                              "CUR_SUN_GLOW")}
    table = []
    sstep = g["sstep"]
    for t in np.round(np.arange(0.0, 1.0 + 1e-9, 0.01), 2).tolist():
        tm = g["time_of_day"](t)
        az, el, strength, colour = tm["sun"]
        sd = g["sky_dir"](az, el)
        sun_on = strength > 0 and el > -2.0
        mf = tm["moonf"]
        trim = g.get("FILL_MOON_TRIM", 0.0) if g.get("FILL_LIGHT", 0.0) > 0 else 0.0
        kn = sstep(g["SC_NIGHT_T"][0], g["SC_NIGHT_T"][1], t)
        row = {"t": t, "nf": r4(tm["nf"], 5), "stars": r4(tm["stars"], 5), "moon_vis": r4(tm["moon_vis"], 5),
               "moonf": r4(mf, 5),
               "sun": {"az": r4(az, 3), "el": r4(el, 3), "strength": r4(strength if sun_on else 0.0, 4),
                       "colour_linear": [r4(c, 5) for c in colour], "to_sun": U(sd)},
               "moon": {"to_moon": U(tm["moon_dir"]), "strength": r4((g["MOON_LIGHT"] - trim) * mf, 4) if mf > 0 else 0.0},
               "fill": {"strength": r4(g.get("FILL_LIGHT", 0.0) * mf, 4),
                        "to_light": U(g["sky_dir"](g["MOON_AZ"] + 180.0, g.get("FILL_EL", 0.0)))},
               "night_key": {"strength": r4(g["SC_NIGHT_KEY"][2] * kn, 4), "to_light": U(g["sky_dir"](g["SC_NIGHT_KEY"][0], g["SC_NIGHT_KEY"][1])),
                             "note": "Blender lights the walls with it only in the sink shot; continuous here"},
               "sky_top_srgb": jsonable(g["SKY_TOP"]), "sky_horizon_srgb": jsonable(g["SKY_HORIZON"]),
               "sky_light": r4(g["SKY_LIGHT"], 4), "sky_light_colour": jsonable(g["SKY_LIGHT_COLOUR"]),
               "sky_left_amount": r4(g["SKY_LEFT_AMOUNT"], 4), "sky_zenith_dark": r4(g["SKY_ZENITH_DARK"], 4),
               "sky_glow_srgb": jsonable(g["SKY_GLOW"]), "sky_low_srgb": jsonable(g["SKY_LOW"]),
               "sky_band_srgb": jsonable(g["SKY_BAND"]), "sky_nebula_srgb": jsonable(g["SKY_NEBULA"]),
               "sun_glow_srgb": jsonable(g["CUR_SUN_GLOW"]), "sun_glow_az": r4(g["CUR_SUN_AZ"], 3),
               "exposure_stops": r4(tm["exposure"], 4), "mist_srgb": jsonable(tm["mist"]),
               "haze": dict(zip(("start", "reach", "amount", "cool_srgb", "warm_srgb", "low", "height"),
                                jsonable(tm["haze"]))),
               "night_air": dict(zip(("start", "dist", "bright"), jsonable(tm["air"]))),
               "use_night_air": bool(t >= g["HAZE_NIGHT_T"]),
               "day_layers_k": r4(1.0 - sstep(g["SC_NIGHT_FADE"][0], g["SC_NIGHT_FADE"][1], t), 5),
               "night_layers_k": r4(kn, 5),
               "paint": r4(g["PAINT_FILTER"] if t < g["PAINT_T"] else 0.0, 3),
               "star_glow": r4(tm["glow"], 4)}
        table.append(row)
    g.update(keep)
    raw["sampled"] = table
    raw["formulas"] = {
        "sstep(a, b, x)": "t = clamp((x - a) / (b - a), 0, 1); t * t * (3 - 2 t)",
        "keys": "linear between keys in t; before the first / after the last: the end value",
        "nf": "sstep(NIGHT_FADE, t): the night-only sky terms (left dark, glow, zenith dark, low, band, nebula) x nf",
        "stars": "sstep(STAR_FADE, t)", "moon_vis": "sstep(MOON_SHOW, t)", "moonf": "sstep(MOONLIGHT_FADE, t)",
        "sun": "on when strength > 0 and el > -2; direction to the sun = (cos el sin az, sin el, cos el cos az) in Unity "
               "(az 0 = +z along the line's start, + = towards +x); a Unity directional light's forward = -to_sun",
        "moon light": "(MOON_LIGHT - FILL_MOON_TRIM if FILL_LIGHT > 0) x moonf, colour MOON_LIGHT_COLOUR (linear), "
                      "towards (MOON_AZ, MOON_EL); fill FILL_LIGHT x moonf from (MOON_AZ + 180, FILL_EL)",
        "haze (t < HAZE_NIGHT_T)": "f = amount (1 - exp(-max(d - start, 0) / reach)); up = max(y - (cam_y - "
                                   "HAZE_LOW_BELOW), 0); f *= (1 - low) + low exp(-up / height); colour = lerp(cool, "
                                   "warm, max(dot(view_h, sun_h), 0) ^ HAZE_SUN_SHARP), view_h / sun_h horizontal "
                                   "unit vectors; c = lerp(c, colour_linear, f)",
        "night air (t >= HAZE_NIGHT_T)": "f = 1 - exp(-max(d - start, 0) / dist); colour = the sky's colour in the view "
                                         "direction (its y clamped >= 0) x bright",
        "day_layers_k": "1 - sstep(SC_NIGHT_FADE, t): massifs, day clouds and gorge mists go into the haze (Blender: "
                        "k_night)", "night_layers_k": "sstep(SC_NIGHT_T, t): night ridges, night mist, moon halo",
        "paint": "PAINT_FILTER while t < PAINT_T, else 0 (PAINTERLY_RECIPE 10.3: fade it over ~0.78..0.92 instead)",
        "sun jump": "SUN_KEYS go from az -140 (t 0.40) to az 60 (t 0.42): continuous walking swings every shadow "
                    "(PAINTERLY_RECIPE 10.6) -- the table is as Blender has it"}
    return raw


def material_tables():
    g = G
    rock = {}
    for k in ("ROCK_KEYS", "ROCK_VAR", "ROCK_DARK", "ROCK_PATCH", "ROCK_STREAK", "ROCK_STREAK_DARK", "ROCK_STREAK_SIZE",
              "SLAB", "SLAB_COLOURS", "SLAB_VALUE", "SLAB_BAND", "BRUSH", "BRUSH_LEN", "BRUSH_W", "BRUSH_DIP",
              "BRUSH_DETAIL", "BRUSH_EDGE", "BRUSH_VALUE", "BRUSH_HUE", "BRUSH_WARM", "BRUSH_COOL", "BRUSH_FADE",
              "STRATA", "STRATA_SPACING", "STRATA_WARP", "RECESS", "RECESS_RANGE", "RECESS_TINT", "RECESS_UNDER",
              "JOINTS", "JOINT_WIDTH", "JOINT_DARK", "JOINT_TINT", "JOINT_WARP", "JOINT_SEG_LEN", "JOINT_SEG_CUT",
              "JOINT_STEEP", "JOINT_FADE", "JOINT_S", "JOINT_GROOVE", "JOINT_SEED", "JOINT_FREE", "MOSS_COLOUR",
              "MOSS_DARK", "MOSS_TONE_SIZE", "MOSS_NZ", "MOSS_H", "MOSS_S", "MOSS_EDGE", "MOSS_PATCH", "MOSS_CUT",
              "MOSS_JOINT", "MOSS_JOINT_W", "MOSS_STREAK_LEN", "MOSS_STREAK_H", "MOSS_CLEFT", "MOSS_CLEFT_RANGE",
              "MOSS_COVER", "MOSS_EDGE_SOFT", "MOSS_MASS_SIZE", "MOSS_MASS_STRETCH", "MOSS_RAG", "MOSS_RAG_SIZE",
              "SAND_NZ", "SAND_LEDGE_S", "ROCK_SHEEN", "SUN_ANGLE", "WALL_SHARP_ANGLE", "PEAK_TINT"):
        rock[k] = jsonable(g[k]) if k in g else "MISSING"
    rock["colour_spaces"] = {"ROCK_KEYS / MOSS_COLOUR / MOSS_DARK": "sRGB (lin() in Blender)",
                             "SLAB_COLOURS / BRUSH_WARM / BRUSH_COOL / RECESS_TINT / JOINT_TINT / PEAK_TINT":
                                 "multipliers on the linear colour"}
    ground = {}
    for k in ("SAND_KEYS", "SAND_DARK", "SAND_PATCH_SCALE", "WET_BAND", "WET_DARK", "FLOOR_MOSS_COLOUR", "FLOOR_MOSS_S",
              "FLOOR_MOSS_CUT", "GROUND_VARIATION", "GROUND_SHEEN", "GROUND_COLOUR", "GROUND_COLOUR2", "GROUND_PURPLE",
              "RIPPLE_S_KEYS", "GLITTER_S_KEYS", "GLITTER_DAY"):
        if k in g:
            ground[k] = jsonable(g[k])
    ground["colour_spaces"] = {"SAND_KEYS / FLOOR_MOSS_COLOUR / GROUND_COLOUR*": "sRGB; SAND_KEYS None = "
                               "violet(GROUND_COLOUR, GROUND_PURPLE), the night desert's sand (see profiles)"}
    water = {}
    for k in ("WATER_Z", "WATER_END", "WATER_CLEAR_DEPTH", "WATER_OPAQUE", "WATER_TINT", "WATER_DEEP", "WATER_GLOSS",
              "WATER_ROUGH_DAY", "WATER_NIGHT_DEEP", "SC_WATER_S", "SC_WATER_REFL", "SC_WATER_FRESNEL", "SC_WATER_ROUGH",
              "SC_WATER_CLEAR", "SC_WATER_OPAQUE", "SC_WATER_TINT", "SC_WATER_DEEP", "LOTUS_WATER_S", "CH_BELOW"):
        water[k] = jsonable(g[k]) if k in g else "MISSING"
    water["night_reflect"] = jsonable(g["NIGHT"]["WATER_REFLECT"])
    far = {k: jsonable(v) for k, v in g.items() if k.startswith(("SC_FAR_", "SC_BRUSH_", "SC_CLOUD", "SC_CUMULUS",
                                                                  "SC_SKYC", "SC_GMIST", "SC_NRIDGE", "SC_NMIST",
                                                                  "SC_NCLOUD", "SC_MOON_GLOW", "SC_NIGHT_KEY"))}
    return {"rock": rock, "ground": ground, "water": water, "far_and_clouds": far}


def look_dump():
    out = {}
    for k, v in sorted(G.items()):
        if k.isupper() and not k.startswith("_"):
            j = jsonable(v)
            if j is None or callable(v) or (isinstance(j, list) and j and all(x is None for x in j)):
                continue
            out[k] = j
    return out


def write_json(out, data):
    head = {"format": "gorge_scene v1", "made": time.strftime("%Y-%m-%d %H:%M"),
            "by": "Tools/blender/gorge/export_gorge_unity.py (scene_gorge.py --export)",
            "coords": "Unity: x right, y up, z along the line's start; 1 unit = 1 m; Unity (x, y, z) = Blender (x, z, y)",
            "colours": "every colour says srgb / linear (or is named *_srgb / *_linear); light colours are linear",
            "options": jsonable(OPT), "trial": bool(OPT.get("trial"))}
    head.update(data)
    p = os.path.join(out, "gorge_scene.json")
    with open(p, "w", encoding="utf-8") as fh:
        json.dump(jsonable(head), fh, ensure_ascii=False, separators=(",", ":"))
    log("json ->", p, f"{os.path.getsize(p) / 2 ** 20:.1f} MB")
