"""The night desert (chapter 5) as a package for Unity, phase 1 of Docs/NIGHTDESERT_UNITY_PLAN.md (2026-11-25).

    python Tools/wait_process_gone.py blender.exe
    bash Tools/cli/blender.sh --python "<abs>/Tools/blender/nightdesert/export_nightdesert.py" -- [--trial]
        [--join-s 760] [--band 80] [--bake 2048] [--collider-tris 30000]

Nothing is rendered and no .blend is saved. The approved look lives in Tools/blender/ending/scene_night_lake.py (LOOK)
and desert_terrain.py (the height field); both are read only: the LOOK constants and functions are borrowed with
nd_lib.load_defs (the module level that builds and renders is not run).

Writes (default; --trial writes everything under Logs/previews/nightdesert/trial/ instead, with a coarse grid):
  Assets/Art/NightDesert/nightdesert_ground.fbx    the ground, cut into tiles ground_rRR_cCC; the seam to the gorge
                                                   blended in (plan section 3.3)
  Assets/Art/NightDesert/nightdesert_water.fbx     lake_water: the lake's disc
  Assets/Art/NightDesert/nightdesert_collider.fbx  floor_collider: the walkable corridor, decimated
  Assets/Art/NightDesert/cloud_tops.exr            the four cloud bands' tops, baked from the approved node tree
  Assets/Art/NightDesert/cloud_map.exr             Blender's cloud_map (ground, blurred ground, route distance) + clear
  Assets/Lulu/Resources/NightDesert/nightdesert_scene.json
  Logs/previews/nightdesert/*.png                  previews (clouds, top view of the ground and the seam, walk profile)

Coordinates: everything in the JSON and the meshes is DESERT-LOCAL Unity: Unity (x, y, z) = the ending's Blender
(x, z, y); the lake's water at y 0. The FBX convention is the gorge's (export_gorge_unity.make_obj / fbx: turned 180 deg
about Blender Z, axis_forward -Z, axis_up Y, bake_space_transform; Unity's importer negates x).
The anchor (JSON anchor.*): gorge-local = RotY(yaw_deg) . desert-local + t; world = GorgeAnchor.Matrix . that.
"""
import argparse
import json
import math
import os
import sys
import time
import types

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, kdtree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import nd_lib as L  # noqa: E402

sys.path.insert(0, L.ENDING)
sys.path.insert(0, L.GORGE_TOOLS)
import desert_terrain  # noqa: E402  (pure Python, read only)
import export_gorge_unity as EG  # noqa: E402  (mesh / FBX helpers; importing runs nothing)

T0 = time.time()
ap = argparse.ArgumentParser()
ap.add_argument("--trial", action="store_true", help="coarse grid, small bake, everything into Logs/previews/nightdesert/trial")
ap.add_argument("--join-s", type=float, default=760.0, help="gorge s where the desert route's start is put")
ap.add_argument("--band", type=float, default=80.0, help="m past the seam over which the ground goes from the gorge's to the desert's")
ap.add_argument("--bake", type=int, default=2048, help="cloud bake size (px)")
ap.add_argument("--collider-tris", type=int, default=30000)
ap.add_argument("--tile", type=int, default=200, help="grid cells per tile side (x); rows use 1.2 x this")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])

OUT_ART, OUT_JSON, OUT_LOGS = L.OUT_ART, L.OUT_JSON, L.OUT_LOGS
if args.trial:
    OUT_ART = os.path.join(L.OUT_LOGS, "trial")
    OUT_JSON = os.path.join(OUT_ART, "nightdesert_scene.json")
    OUT_LOGS = OUT_ART
    if args.bake == 2048:
        args.bake = 512
for d in (OUT_ART, os.path.dirname(OUT_JSON), OUT_LOGS):
    os.makedirs(d, exist_ok=True)


def log(*a):
    print(f"[ndexport {time.time() - T0:7.1f}s]", *a, flush=True)


bpy.ops.wm.read_factory_settings(use_empty=True)       # (an empty scene: no default cube in the view layer)

# ================================================================ the approved scene, borrowed (not run)
NL =L.load_defs(os.path.join(L.ENDING, "scene_night_lake.py"))
if args.trial:
    NL.update(MESH_CORE=4.0, MESH_LAKE=10.0, MESH_MAX=60.0, CLOUD_MAP_RES=256)
NL["args"] = types.SimpleNamespace(res=960)
NL["T0"] = T0
D = desert_terrain.Desert(NL)
NL["DESERT"] = D
LOOK = {k: v for k, v in NL.items() if k.isupper() and not callable(v) and k not in ("DESERT", "T0", "GROUND_GRID", "ATTRS")}
log(f"desert: route {D.length:.1f} m, lake ({D.lx:.2f}, {D.ly:.2f}) r {NL['LAKE_R']}, {len(D.dunes)} dunes")

# ================================================================ the anchor (plan section 3.2)
GJ, gj_path = L.gorge_json()
G_S = np.array([s["s"] for s in GJ["route"]["samples"]], float)
G_P = np.array([s["pos"] for s in GJ["route"]["samples"]], float)
G_GY = np.array([s["ground_y"] for s in GJ["route"]["samples"]], float)
G_T = np.array([s["tangent"] for s in GJ["route"]["samples"]], float)


def gorge_at(s):
    return np.array([np.interp(s, G_S, G_P[:, k]) for k in range(3)])


def gorge_tan(s):
    t = np.array([np.interp(s, G_S, G_T[:, k]) for k in range(3)])
    return t / np.linalg.norm(t)


GORGE_MOON_AZ = float(GJ["look"]["MOON_AZ"])
YAW = GORGE_MOON_AZ - float(NL["MOON_AZ"])                      # -14: the moon the same way in the world
sx0, sy0 = D.route[0]
H_START = D.height(sx0, sy0)
P_JOIN = gorge_at(args.join_s)
Y_TARGET = float(np.interp(700.0, G_S, G_GY))                    # the gorge's open ground just past the mouth
rx, rz = L.rot_y(YAW, sx0, sy0)
T_DG = np.array([P_JOIN[0] - rx, Y_TARGET - H_START, P_JOIN[2] - rz])
A = L.Anchor(YAW, T_DG)
log(f"anchor: yaw {YAW:.3f} deg, t {np.round(T_DG, 3).tolist()} (gorge json {gj_path}); desert start h {H_START:.3f}")

# the moon check: the desert's moon turned into the gorge frame against the gorge's own at t = 1
_md = NL["sky_dir"](NL["MOON_AZ"], NL["MOON_EL"])
MOON_D = np.array([_md.x, _md.z, _md.y], float)
moon_g = A.dir_d2g(MOON_D)
gm = np.array(GJ["time"]["sampled"][-1]["moon"]["to_moon"], float)
gm /= np.linalg.norm(gm)
MOON_ERR = math.degrees(math.atan2(float(np.linalg.norm(np.cross(moon_g, gm))), float(np.dot(moon_g, gm))))   # (gm is rounded to 4 places)
log(f"moon: desert {np.round(MOON_D, 4).tolist()} -> gorge frame {np.round(moon_g, 4).tolist()}, gorge's own {gm.tolist()}: {MOON_ERR:.3f} deg apart")

# ================================================================ the ground: heights on Blender's own grid
xs, rows = NL["ground_grid"]()
xs = np.asarray(xs, float)
ys = np.asarray([y for y, _ in rows], float)
NX, NY = len(xs), len(ys)
log(f"ground grid {NX} x {NY} = {NX * NY} vertices")
H0 = np.empty((NY, NX))
for j, y in enumerate(ys):
    H0[j] = [D.height(x, y) for x in xs]
log(f"heights done ({H0.min():.2f} .. {H0.max():.2f} m)")
X, Y = np.meshgrid(xs, ys)                                       # Blender (x, y) = desert-local Unity (x, z)
GX, _, GZ = A.d2g(X, np.zeros_like(X), Y)
ZL = GZ - L.SEAM_GORGE_Z                                         # m past the seam (gorge-local z)

# quads kept: any corner at most 2 m behind the seam
cq = np.maximum.reduce([ZL[:-1, :-1], ZL[:-1, 1:], ZL[1:, :-1], ZL[1:, 1:]]) >= -2.0
need = np.zeros((NY, NX), bool)
need[:-1, :-1] |= cq
need[:-1, 1:] |= cq
need[1:, :-1] |= cq
need[1:, 1:] |= cq
log(f"quads kept {int(cq.sum())} of {cq.size}; vertices {int(need.sum())}")

# the gorge's floor (rows 06-08) for the blend
gg = L.fbx_geometries(L.gorge_ground_fbx(), prefixes=("floor_06", "floor_07", "floor_08"))
BVH, ntri = L.bvh_of(gg)
log(f"gorge floor for the seam: {len(gg)} pieces, {ntri} triangles")
H = H0.copy()
W = np.ones_like(H0)                                             # 1 = the desert's own ground
band_idx = np.argwhere(need & (ZL < args.band))
hits = 0
for j, i in band_idx:
    hg = L.ray_down(BVH, GX[j, i], GZ[j, i])
    if hg is None:
        continue
    hits += 1
    zl = ZL[j, i]
    hd = hg - T_DG[1]
    if zl < -2.0:
        H[j, i] = hd - 0.5
        W[j, i] = 0.0
    elif zl < 0.0:
        H[j, i] = hd - 0.05
        W[j, i] = 0.0
    else:
        w = float(L.sstep(0.0, args.band, zl))
        H[j, i] = hd + (H0[j, i] - hd) * w
        W[j, i] = w
log(f"seam blend: {len(band_idx)} vertices in the band, {hits} over the gorge's floor")

# normals (Blender frame) from the final heights
dzdx = np.gradient(H, xs, axis=1)
dzdy = np.gradient(H, ys, axis=0)
NRM = np.stack([-dzdx, -dzdy, np.ones_like(H)], -1)
NRM /= np.linalg.norm(NRM, axis=-1, keepdims=True)

# per-vertex data
R_LAKE = float(NL["LAKE_R"])
dxl, dyl = X - D.lx, Y - D.ly
U_LAKE = np.hypot(dxl, dyl) - R_LAKE
TH_LAKE = np.arctan2(dxl * D.ay - dyl * D.ax, dxl * D.ax + dyl * D.ay)
SR = float(NL["SHORE_REACH"])
SHORE = np.where(U_LAKE < SR, 1.0 - L.sstep(0.0, SR, U_LAKE), 0.0)
kd = kdtree.KDTree(len(D.route))
for k, (px, py) in enumerate(D.route):
    kd.insert((px, py, 0.0), k)
kd.balance()
RS = np.zeros_like(H)
RD = np.zeros_like(H)
for j, i in np.argwhere(need):
    co, k, dist = kd.find((X[j, i], Y[j, i], 0.0))
    RS[j, i] = D.cum[k]
    RD[j, i] = dist
log("per-vertex data done")

CO = np.stack([X, Y, H], -1).reshape(-1, 3)                      # Blender frame, desert-local
NRM_F = NRM.reshape(-1, 3)
UV0 = np.stack([X, Y], -1).reshape(-1, 2)
UV1 = np.stack([RS, RD], -1).reshape(-1, 2)
UV2 = np.stack([U_LAKE, TH_LAKE], -1).reshape(-1, 2)
COL = np.stack([SHORE, 1.0 - W, np.ones_like(H), np.ones_like(H)], -1).reshape(-1, 4)


def fbx(path, objs):
    """export_gorge_unity.fbx's export, but the view layer is refreshed first and stale entries skipped (after a removal
    its object list can hold None in this Blender, and EG.fbx stops on it)"""
    bpy.context.view_layer.update()
    for o in list(bpy.context.view_layer.objects):
        if o is not None:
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
    tris = sum(EG.STATS[o.name]["tris"] for o in objs)
    log(f"fbx -> {os.path.basename(path)}: {len(objs)} objects, {tris} tris, {size / 2 ** 20:.1f} MB")
    rec = {"objects": [o.name for o in objs], "bytes": size, "tris": tris}
    for o in objs:
        me_ = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(me_)
    bpy.context.view_layer.update()
    return rec


def vid(j, i):
    return j * NX + i


def tris_of(mask_q):
    """two triangles per kept quad (counter-clockwise seen from above)"""
    jj, ii = np.nonzero(mask_q)
    a, b = vid(jj, ii), vid(jj, ii + 1)
    c, d = vid(jj + 1, ii + 1), vid(jj + 1, ii)
    return np.concatenate([np.stack([a, b, c], 1), np.stack([a, c, d], 1)])


def obj_from_tris(name, T, mat, uvs=True, col=True, normals=True):
    T = np.asarray(T, np.int64)
    loops = np.arange(3 * len(T), dtype=np.int64).reshape(-1, 3)
    vi = T.ravel()
    cn = NRM_F[vi] if normals else None
    return EG.make_obj(name, CO, loops, vi, cn,
                       uvs=(("uv0_xz", UV0), ("uv1_route_s_d", UV1), ("uv2_lake_u_theta", UV2)) if uvs else (),
                       col=COL if col else None, mat=mat, up=True)


files = {}
tw, th = args.tile, int(args.tile * 1.2)
objs = []
for r0 in range(0, NY - 1, th):
    for c0 in range(0, NX - 1, tw):
        m = np.zeros_like(cq)
        m[r0:r0 + th, c0:c0 + tw] = cq[r0:r0 + th, c0:c0 + tw]
        if not m.any():
            continue
        objs.append(obj_from_tris(f"ground_r{r0 // th:02d}_c{c0 // tw:02d}", tris_of(m), "nd_ground"))
log(f"ground: {len(objs)} tiles, {sum(EG.STATS[o.name]['tris'] for o in objs)} triangles, "
    f"most vertices in a tile {max(EG.STATS[o.name]['verts'] for o in objs)}")
files["nightdesert_ground.fbx"] = fbx(os.path.join(OUT_ART, "nightdesert_ground.fbx"), objs)

# ================================================================ the lake's disc
SEG = 512
ang = np.arange(SEG) * 2 * math.pi / SEG
rr = R_LAKE + 3.0
wco = np.vstack([[D.lx, D.ly, 0.0], np.stack([D.lx + rr * np.cos(ang), D.ly + rr * np.sin(ang), np.zeros(SEG)], 1)])
wt = np.stack([np.zeros(SEG, np.int64), 1 + np.arange(SEG), 1 + (np.arange(SEG) + 1) % SEG], 1)
wl = np.arange(3 * SEG).reshape(-1, 3)
wob = EG.make_obj("lake_water", wco, wl, wt.ravel(), np.tile([0.0, 0.0, 1.0], (3 * SEG, 1)),
                  uvs=(("uv0_xz", wco[:, :2]),), mat="nd_water", up=True)
files["nightdesert_water.fbx"] = fbx(os.path.join(OUT_ART, "nightdesert_water.fbx"), [wob])

# ================================================================ the walk (plan 4.1 NightDesertWalk) and the corridor
def to_desert(p_g):
    x, y, z = A.g2d(p_g[0], p_g[1], p_g[2])
    return np.array([float(x), float(y), float(z)])


walk = []                                                        # desert-local Unity, (x, y, z), with a source tag
for s in np.arange(640.0, 700.0 + 1e-6, 2.0):
    p = gorge_at(s)
    p[1] = np.interp(s, G_S, G_GY)
    walk.append((to_desert(p), "gorge", float(s)))
p0 = walk[-1][0]
tg = gorge_tan(700.0)
t0x, t0z = L.rot_y(-YAW, tg[0], tg[2])
s1 = 15.0
qx, qy = D.point_at(s1)
p1 = np.array([qx, 0.0, qy])
hx, hy = D.heading_at(s1, 2.0)
dist = float(np.hypot(p1[0] - p0[0], p1[2] - p0[2]))
n_h = max(2, int(dist / 2.0))
for k in range(1, n_h):
    u = k / n_h
    h00, h10, h01, h11 = 2 * u ** 3 - 3 * u ** 2 + 1, u ** 3 - 2 * u ** 2 + u, -2 * u ** 3 + 3 * u ** 2, u ** 3 - u ** 2
    x = h00 * p0[0] + h10 * dist * t0x + h01 * p1[0] + h11 * dist * hx
    z = h00 * p0[2] + h10 * dist * t0z + h01 * p1[2] + h11 * dist * hy
    walk.append((np.array([x, 0.0, z]), "join", u))
WALK_END_S = D.length - 9.0                                       # R04: 9 m from the water (the lake shot)
for s in np.arange(s1, WALK_END_S + 1e-6, 2.0):
    x, y = D.point_at(s)
    walk.append((np.array([x, 0.0, y]), "desert", float(s)))
if walk[-1][2] != WALK_END_S:
    x, y = D.point_at(WALK_END_S)
    walk.append((np.array([x, 0.0, y]), "desert", WALK_END_S))
for k, (p, src, _) in enumerate(walk):                           # heights on the final ground (the gorge's line where behind the seam)
    if src != "gorge":
        p[1] = float(L.bilinear(H, xs, ys, p[0], p[2]))
WP = np.array([w[0] for w in walk])
seg = np.hypot(np.diff(WP[:, 0]), np.diff(WP[:, 2]))
WS = np.concatenate([[0.0], np.cumsum(seg)])
SLOPE = np.degrees(np.arctan2(np.abs(np.diff(WP[:, 1])), np.maximum(seg, 1e-6)))
steep_bits = [(round(float(WS[k]), 1), round(float(SLOPE[k]), 1)) for k in range(len(SLOPE)) if SLOPE[k] > 15.0]
log(f"walk: {len(WP)} points, {WS[-1]:.1f} m; steepest {SLOPE.max():.1f} deg; over 15 deg: {steep_bits[:12]}")

# the corridor: quads whose corners are all within the walk's reach and not behind the seam
kdw = kdtree.KDTree(len(WP))
reach = []
for k, (p, src, sv) in enumerate(walk):
    kdw.insert((p[0], p[2], 0.0), k)
    reach.append(60.0 if src != "desert" else D.half_width(sv) + 45.0)
kdw.balance()
reach = np.array(reach)
inside = np.zeros((NY, NX), bool)
cand = np.argwhere(need & (np.hypot(X - WP[:, 0].mean(), Y - WP[:, 2].mean()) < 700.0))
for j, i in cand:
    co, k, d = kdw.find((X[j, i], Y[j, i], 0.0))
    inside[j, i] = d <= reach[k] and ZL[j, i] >= -2.0
cq_col = cq & inside[:-1, :-1] & inside[:-1, 1:] & inside[1:, :-1] & inside[1:, 1:]
Tc = tris_of(cq_col)
used, inv = np.unique(Tc.ravel(), return_inverse=True)
me = bpy.data.meshes.new("collider_src")
me.from_pydata(CO[used].tolist(), [], inv.reshape(-1, 3).tolist())
me.update()
src_ob = bpy.data.objects.new("collider_src", me)
bpy.context.scene.collection.objects.link(src_ob)
ratio = min(1.0, args.collider_tris / max(len(Tc), 1))
mod = src_ob.modifiers.new("dec", "DECIMATE")
mod.ratio = ratio
dg = bpy.context.evaluated_depsgraph_get()
me2 = bpy.data.meshes.new_from_object(src_ob.evaluated_get(dg))
bm = bmesh.new()
bm.from_mesh(me2)
bmesh.ops.triangulate(bm, faces=bm.faces[:])
bm.to_mesh(me2)
bm.free()
cco = np.empty(len(me2.vertices) * 3)
me2.vertices.foreach_get("co", cco)
cco = cco.reshape(-1, 3)
ctri = np.array([list(p.vertices) for p in me2.polygons], np.int64)
log(f"collider: {len(Tc)} triangles in the corridor -> {len(ctri)} after decimate (ratio {ratio:.3f})")
# (2026-11-25) the gorge's own floor from s 600 to the seam, from its RENDER mesh (floor_06*: exact), round the walk:
# the gorge's floor_collider (decimated) has a 1 m spike on the line at s 664 (never walked before chapter 5); while the
# chapter is the night desert NightDesertSeam switches the gorge's collider off and this patch carries her to the seam
GCOL_S = (600.0, None)
gz_from = float(gorge_at(GCOL_S[0])[2])
pv, pt = [], []
off_ = 0
for nm, (V, T) in gg.items():
    if not nm.startswith("floor_06"):
        continue
    cz = V[T].mean(1)
    keep = (cz[:, 2] >= gz_from) & (cz[:, 2] <= L.SEAM_GORGE_Z + 0.5)
    # within 45 m of the gorge's line there
    lx = np.interp(cz[:, 2], G_P[:, 2], G_P[:, 0])
    keep &= np.abs(cz[:, 0] - lx) < 45.0
    if not keep.any():
        continue
    Tk = T[keep]
    used_g, inv_g = np.unique(Tk.ravel(), return_inverse=True)
    dx_, dy_, dz_ = A.g2d(V[used_g, 0], V[used_g, 1], V[used_g, 2])
    pv.append(np.stack([dx_, dz_, dy_], 1))                # Blender frame: (x, z_unity, y_unity)
    pt.append(inv_g.reshape(-1, 3) + off_)
    off_ += len(used_g)
if pv:
    pv = np.vstack(pv)
    pt = np.vstack(pt)
    # the gorge's FBX triangles are wound for Unity; make_obj(up=True) turns any facing down
    cco = np.vstack([cco, pv])
    ctri = np.vstack([ctri, pt + (len(cco) - len(pv))])
    log(f"collider: + {len(pt)} triangles of the gorge's floor (s {GCOL_S[0]:.0f} to the seam)")
cob = EG.make_obj("floor_collider", cco, np.arange(3 * len(ctri)).reshape(-1, 3), ctri.ravel(), None, mat="collider", up=True)
files["nightdesert_collider.fbx"] = fbx(os.path.join(OUT_ART, "nightdesert_collider.fbx"), [cob])
bpy.data.objects.remove(src_ob, do_unlink=True)

# ================================================================ clouds: Blender's own node tree, baked (plan 2.1)
gme = bpy.data.meshes.new("ground_pts")
gme.from_pydata(np.stack([X, Y, H0], -1).reshape(-1, 3).tolist(), [], [])     # the ORIGINAL ground (as Blender's clouds)
gob = bpy.data.objects.new("ground_pts", gme)
NL["GROUND_GRID"][:] = [list(xs), list(ys)]
cimg, cx0, cy0, cw = NL["cloud_map"](gob)
CM = np.empty(cimg.size[0] * cimg.size[1] * 4, np.float32)
cimg.pixels.foreach_get(CM)
CM = CM.reshape(cimg.size[1], cimg.size[0], 4)
cmat = NL["cloud_material"](cimg, cx0, cy0, cw)
nt = cmat.node_tree
geo = next(n for n in nt.nodes if n.bl_idname == "ShaderNodeNewGeometry")
pos_out = geo.outputs["Position"]
sep = next(n for n in nt.nodes if n.bl_idname == "ShaderNodeSeparateXYZ" and n.inputs[0].is_linked and n.inputs[0].links[0].from_socket == pos_out)
pz = sep.outputs["Z"]


def order(n):
    nm = n.name
    return int(nm.rsplit(".", 1)[1]) if "." in nm else 0


tops = sorted([n for n in nt.nodes if n.bl_idname == "ShaderNodeMath" and n.operation == "SUBTRACT"
               and n.inputs[1].is_linked and n.inputs[1].links[0].from_socket == pz], key=order)
bands = [b for b, k in (("low", "LOW_DENS"), ("shore", "SHORE_DENS"), ("heap", "HEAP_DENS")) if NL[k] > 0]
if len(tops) != len(bands):
    raise SystemExit(f"[ndexport] found {len(tops)} band tops in the cloud tree, expected {len(bands)}")
SOCK = {b: n.inputs[0].links[0].from_socket for b, n in zip(bands, tops)}
streak = [n for n in nt.nodes if n.bl_idname == "ShaderNodeMath" and n.operation == "MULTIPLY" and not n.inputs[1].is_linked
          and abs(n.inputs[1].default_value - NL["STREAK_DENS"]) < 1e-7 and n.inputs[0].is_linked]
if NL["STREAK_DENS"] > 0:
    if len(streak) != 1:
        raise SystemExit(f"[ndexport] streak density node: found {len(streak)}")
    SOCK["streak"] = streak[0].inputs[0].links[0].from_socket
ceil = [n for n in nt.nodes if n.bl_idname == "ShaderNodeMath" and n.operation == "CEIL"]
if len(ceil) == 1:
    SOCK["low_env"] = ceil[0].inputs[0].links[0].from_socket
log(f"cloud sockets: {sorted(SOCK)}")

OFFSET = 1000.0
out_node = next(n for n in nt.nodes if n.bl_idname == "ShaderNodeOutputMaterial")
for lk in list(out_node.inputs["Volume"].links):
    nt.links.remove(lk)
add = nt.nodes.new("ShaderNodeMath")
add.operation = "ADD"
add.inputs[1].default_value = OFFSET
emit = nt.nodes.new("ShaderNodeEmission")
emit.inputs["Strength"].default_value = 1.0
nt.links.new(add.outputs[0], emit.inputs["Color"])
nt.links.new(emit.outputs[0], out_node.inputs["Surface"])
NB = args.bake
bimg = bpy.data.images.new("cloud_bake", NB, NB, alpha=False, float_buffer=True)
bimg.colorspace_settings.name = "Non-Color"
tex = nt.nodes.new("ShaderNodeTexImage")
tex.image = bimg
for n in nt.nodes:
    n.select = False
tex.select = True
nt.nodes.active = tex

pm = bpy.data.meshes.new("bake_plane")
pm.from_pydata([(cx0, cy0, 0.0), (cx0 + cw, cy0, 0.0), (cx0 + cw, cy0 + cw, 0.0), (cx0, cy0 + cw, 0.0)], [], [(0, 1, 2, 3)])
uvl = pm.uv_layers.new(name="UVMap")
for li, uv in zip(range(4), ((0, 0), (1, 0), (1, 1), (0, 1))):
    uvl.data[li].uv = uv
pm.materials.append(cmat)
pob = bpy.data.objects.new("bake_plane", pm)
bpy.context.scene.collection.objects.link(pob)
sc = bpy.context.scene
sc.render.engine = "CYCLES"
sc.cycles.samples = 1
try:
    cp = bpy.context.preferences.addons["cycles"].preferences
    cp.compute_device_type = "OPTIX"
    cp.get_devices()
    for dv in cp.devices:
        dv.use = True
    sc.cycles.device = "GPU"
except Exception as e:
    log("bake on the CPU:", e)
bpy.context.view_layer.update()
for o in list(bpy.context.view_layer.objects):
    if o is not None:
        o.select_set(False)
pob.select_set(True)
bpy.context.view_layer.objects.active = pob


def bake(sock, z):
    for lk in list(add.inputs[0].links):
        nt.links.remove(lk)
    nt.links.new(sock, add.inputs[0])
    pob.location.z = z
    t = time.time()
    bpy.ops.object.bake(type="EMIT", margin=0, use_clear=True)
    px = np.empty(NB * NB * 4, np.float32)
    bimg.pixels.foreach_get(px)
    v = px.reshape(NB, NB, 4)[..., 0] - OFFSET
    log(f"  baked {z:.0f} m: {v.min():.2f} .. {v.max():.2f} in {time.time() - t:.1f} s")
    return v


BK = {}
for b in ("low", "shore", "heap", "low_env"):
    if b in SOCK:
        log("bake", b)
        BK[b] = bake(SOCK[b], 0.0)
if "streak" in SOCK:
    log("bake streak")
    BK["streak"] = bake(SOCK["streak"], float(NL["STREAK_Z"]))
NONE = -1000.0
tops_arr = np.full((NB, NB, 4), NONE, np.float32)
if "low" in BK:
    low = BK["low"].copy()
    if "low_env" in BK:
        low[BK["low_env"] <= 1e-6] = NONE
    tops_arr[..., 0] = low
if "shore" in BK:
    tops_arr[..., 1] = BK["shore"]
if "heap" in BK:
    tops_arr[..., 2] = BK["heap"]
tops_arr[..., 3] = np.clip(BK.get("streak", np.zeros((NB, NB))), 0.0, None)
# no cloud behind the seam: that ground is the gorge's (walls, escarpment), Blender's clouds were laid on dunes there
pc = cx0 + (np.arange(NB) + 0.5) / NB * cw
PCX, PCZ = np.meshgrid(pc, cy0 + (np.arange(NB) + 0.5) / NB * cw)
_, _, pgz = A.d2g(PCX, np.zeros_like(PCX), PCZ)
behind = (pgz - L.SEAM_GORGE_Z) < 0.0
tops_arr[behind, :3] = NONE
tops_arr[behind, 3] = 0.0
log(f"clouds behind the seam removed: {behind.mean() * 100:.1f}% of the map")
L.save_exr(os.path.join(OUT_ART, "cloud_tops.exr"), tops_arr)
clear = L.sstep(NL["CLOUD_CLEAR"], NL["CLOUD_CLEAR"] + 30.0, CM[..., 2])
# (2026-11-25) R: the FINAL ground (the seam's blend in), -100 behind the seam (the gorge's ground there casts nothing on
# the desert): the ground shader marches it towards the moon for the dunes' soft shadows (MOON_LIGHT_ANGLE 14 deg)
NM = CM.shape[0]
mc = cx0 + (np.arange(NM) + 0.5) / NM * cw
MX, MZ = np.meshgrid(mc, cy0 + (np.arange(NM) + 0.5) / NM * cw)
HF = L.bilinear(H, xs, ys, MX, MZ)
_, _, mgz = A.d2g(MX, np.zeros_like(MX), MZ)
HF[(mgz - L.SEAM_GORGE_Z) < 0.0] = -100.0
cm_out = np.stack([HF, CM[..., 1], CM[..., 2], clear], -1).astype(np.float32)
L.save_exr(os.path.join(OUT_ART, "cloud_map.exr"), cm_out)
back = L.load_exr(os.path.join(OUT_ART, "cloud_tops.exr"))
EXR_ERR = float(np.abs(back - tops_arr).max())
log(f"cloud_tops.exr written (half float) and read back: max difference {EXR_ERR:.4g} m")
files["cloud_tops.exr"] = {"bytes": os.path.getsize(os.path.join(OUT_ART, "cloud_tops.exr")), "size": NB}
files["cloud_map.exr"] = {"bytes": os.path.getsize(os.path.join(OUT_ART, "cloud_map.exr")), "size": int(CM.shape[0])}

# ---- cloud preview: thickness above the ground per band, route, lake, seam
NP = min(1024, NB)
step = NB / NP
ii = (np.arange(NP) * step + step / 2).astype(int)
gi = np.clip(((np.arange(NP) + 0.5) / NP * CM.shape[0]).astype(int), 0, CM.shape[0] - 1)
ground_p = CM[gi][:, gi, 0]
tp = tops_arr[ii][:, ii]
prev = np.full((NP, NP, 3), 0.08)
prev += 0.06 * np.clip((ground_p - ground_p.min()) / max(np.ptp(ground_p), 1e-6), 0, 1)[..., None]
prev[..., 0] += np.clip((tp[..., 0] - ground_p) / 30.0, 0, 1)
prev[..., 1] += np.clip((tp[..., 1] - 0.0) / 25.0, 0, 1)
prev[..., 2] += np.clip((tp[..., 2] - ground_p) / 250.0, 0, 1)
prev += 0.5 * np.clip(tp[..., 3], 0, 1)[..., None]


def to_px(x, y):
    return np.stack([(np.asarray(x) - cx0) / cw * NP, (np.asarray(y) - cy0) / cw * NP], -1)


Rt = np.array(D.route)
L.draw_line(prev, to_px(Rt[:, 0], Rt[:, 1]), (1, 1, 1), 2)
a2 = np.linspace(0, 2 * math.pi, 200)
L.draw_line(prev, to_px(D.lx + R_LAKE * np.cos(a2), D.ly + R_LAKE * np.sin(a2)), (1, 1, 1), 1)
sgx = np.linspace(-980, 980, 50)
sdx, _, sdz = A.g2d(sgx, np.zeros_like(sgx), np.full_like(sgx, L.SEAM_GORGE_Z))
L.draw_line(prev, to_px(sdx, sdz), (1, 0.2, 0.2), 1)
L.save_png(os.path.join(OUT_LOGS, "clouds_top.png"), prev)
log("preview clouds_top.png (R low, G shore, B heap thickness, white streak; white route + lake, red seam)")

# ---- top view of the ground round the route and the seam (hillshade by the moon)
gx_ = np.linspace(-450, 350, 1000)
gy_ = np.linspace(-450, 600, 1312)
GXg, GYg = np.meshgrid(gx_, gy_)
Hg = L.bilinear(H, xs, ys, GXg, GYg)
Wg = L.bilinear(W, xs, ys, GXg, GYg)
dx_ = np.gradient(Hg, gx_, axis=1)
dy_ = np.gradient(Hg, gy_, axis=0)
nn = np.stack([-dx_, -dy_, np.ones_like(Hg)], -1)
nn /= np.linalg.norm(nn, axis=-1, keepdims=True)
md = np.array(NL["sky_dir"](NL["MOON_AZ"], NL["MOON_EL"]))
shade = np.clip(nn @ md, 0, 1)
_, _, gzg = A.d2g(GXg, np.zeros_like(GXg), GYg)
kept = (gzg - L.SEAM_GORGE_Z) >= -2.0
img = np.zeros(Hg.shape + (3,))
img[..., 0] = 0.15 + 0.55 * shade + 0.25 * (1 - Wg)
img[..., 1] = 0.15 + 0.55 * shade
img[..., 2] = 0.25 + 0.6 * shade
img[~kept] *= 0.25
lake_in = np.hypot(GXg - D.lx, GYg - D.ly) < R_LAKE
img[lake_in] = (0.05, 0.08, 0.3)


def tpx(x, y):
    return np.stack([(np.asarray(x) - gx_[0]) / (gx_[-1] - gx_[0]) * (len(gx_) - 1),
                     (np.asarray(y) - gy_[0]) / (gy_[-1] - gy_[0]) * (len(gy_) - 1)], -1)


L.draw_line(img, tpx(sdx, sdz), (1, 0.2, 0.2), 2)
bgx = np.linspace(-980, 980, 50)
bdx, _, bdz = A.g2d(bgx, np.zeros_like(bgx), np.full_like(bgx, L.SEAM_GORGE_Z + args.band))
L.draw_line(img, tpx(bdx, bdz), (1, 0.6, 0.1), 1)
L.draw_line(img, tpx(Rt[:, 0], Rt[:, 1]), (1, 1, 1), 1)
L.draw_line(img, tpx(WP[:, 0], WP[:, 2]), (0.2, 1, 1), 2)
L.save_png(os.path.join(OUT_LOGS, "ground_top.png"), img)
log("preview ground_top.png (hillshade by the moon; red seam, orange band end, white route, cyan walk; reddish = gorge's ground)")

# ---- walk profile
PW, PH = 1400, 360
prof = np.full((PH, PW, 3), 0.1)
ymin, ymax = WP[:, 1].min() - 2, WP[:, 1].max() + 2
pts = np.stack([WS / WS[-1] * (PW - 1), (WP[:, 1] - ymin) / (ymax - ymin) * (PH - 1)], -1)
L.draw_line(prof, pts, (1, 1, 1), 2)
for k in range(len(SLOPE)):
    if SLOPE[k] > 15.0:
        L.draw_line(prof, pts[k:k + 2], (1, 0.2, 0.2), 4)
for k, (p, src, sv) in enumerate(walk):
    if k > 0 and walk[k - 1][1] != src:
        L.draw_line(prof, np.array([[pts[k, 0], 0], [pts[k, 0], PH - 1]]), (0.3, 0.6, 1.0), 1)
L.save_png(os.path.join(OUT_LOGS, "walk_profile.png"), prof)
log(f"preview walk_profile.png ({WS[-1]:.0f} m, height {ymin + 2:.1f} .. {ymax - 2:.1f}; red = over 15 deg; blue lines = gorge | join | desert)")

# ================================================================ JSON
def U3(x, y, z):
    return [EG.r4(x), EG.r4(z), EG.r4(y)]


route = []
for k, (px, py) in enumerate(D.route):
    s = D.cum[k]
    a = D.route[max(k - 1, 0)]
    b = D.route[min(k + 1, len(D.route) - 1)]
    tx, ty = b[0] - a[0], b[1] - a[1]
    tl = math.hypot(tx, ty) or 1.0
    tx, ty = tx / tl, ty / tl
    hf = float(L.bilinear(H, xs, ys, px, py))
    lims = {}
    for side, (lx_, ly_) in (("left", (-ty, tx)), ("right", (ty, -tx))):
        dd = np.arange(0.0, 150.5, 1.0)
        hh = L.bilinear(H, xs, ys, px + lx_ * dd, py + ly_ * dd)
        sl = np.abs(np.diff(hh))
        over = np.nonzero(sl > math.tan(math.radians(30.0)))[0]
        lims["steep_" + side] = None if len(over) == 0 else float(dd[over[0]])
    route.append({"s": EG.r4(s, 2), "pos": U3(px, py, hf), "tangent": [EG.r4(tx), 0.0, EG.r4(ty)],
                  "ground_y": EG.r4(hf, 3), "ground_y_blender": EG.r4(D.height(px, py), 3),
                  "half_width": EG.r4(D.half_width(s), 2), **lims})

ASPECT = float(NL["ASPECT"])
HFOV = 2 * math.degrees(math.atan(18.0 / NL["CAM_LENS"]))
VFOV = 2 * math.degrees(math.atan(math.tan(math.radians(HFOV / 2)) / ASPECT))
shots = {}
for nm in NL["SHOTS"]:
    x, y, z, yaw, pitch, s = NL["shot_pose"](nm)
    cp_, sp_ = math.cos(math.radians(pitch)), math.sin(math.radians(pitch))
    f = np.array([math.sin(math.radians(yaw)) * cp_, sp_, math.cos(math.radians(yaw)) * cp_])
    up = np.array([0.0, 1.0, 0.0])
    r = np.cross(up, f)
    r /= np.linalg.norm(r)
    u = np.cross(f, r)
    q = Matrix(((r[0], u[0], f[0]), (r[1], u[1], f[1]), (r[2], u[2], f[2]))).to_quaternion()
    shots[nm] = {"pos": U3(x, y, z), "forward": [EG.r4(v, 6) for v in f], "up": [0.0, 1.0, 0.0],
                 "rot": [EG.r4(q.x, 6), EG.r4(q.y, 6), EG.r4(q.z, 6), EG.r4(q.w, 6)],
                 "yaw_deg": EG.r4(yaw, 3), "pitch_deg": pitch, "s": None if s is None else EG.r4(s, 2),
                 "lens_mm": NL["CAM_LENS"], "sensor_mm": 36.0, "sensor_fit": "horizontal", "aspect": EG.r4(ASPECT, 5),
                 "hfov_deg": EG.r4(HFOV, 3), "vfov_deg": EG.r4(VFOV, 3), "eye_above_ground_m": NL["CAM_ABOVE"],
                 "ground_final_y": EG.r4(float(L.bilinear(H, xs, ys, x, y)), 3)}


def sky_u(az, el):
    return [EG.r4(v, 6) for v in EG.U(NL["sky_dir"](az, el))]


fill_on = NL["FILL_LIGHT"] > 0
night = {
    "note": "the night's lights in DESERT-LOCAL directions (unit vectors towards the light). Blender: sun lamps; strengths are Blender W/m2",
    "moon": {"to_light": sky_u(NL["MOON_AZ"], NL["MOON_EL"]), "az_deg": NL["MOON_AZ"], "el_deg": NL["MOON_EL"],
             "strength": EG.r4(NL["MOON_LIGHT"] - (NL["FILL_MOON_TRIM"] if fill_on else 0.0), 4),
             "colour": EG.col_l(NL["MOON_LIGHT_COLOUR"]), "angle_deg": NL["MOON_LIGHT_ANGLE"]},
    "fill": {"to_light": sky_u(NL["FILL_AZ"], NL["FILL_EL"]), "strength": NL["FILL_LIGHT"], "colour": EG.col_l(NL["FILL_COLOUR"]),
             "shadows": NL["FILL_SHADOW"]},
    "sky_light": {"strength": NL["SKY_LIGHT"], "colour_multiplier_linear": [EG.r4(c / max(NL["SKY_LIGHT_COLOUR"]), 5) for c in NL["SKY_LIGHT_COLOUR"]],
                  "note": "the sky's own colour (sky.*) x this x strength, as diffuse light"},
    "exposure_stops": NL["EXPOSURE"], "view_transform": "Standard", "kuwahara": NL["KUWAHARA"],
    "glow": {"strength": NL["STAR_GLOW"], "size": NL["STAR_GLOW_SIZE"], "threshold": 0.4, "type": "Fog Glow"},
}


def pick(prefixes):
    return {k: EG.jsonable(v) for k, v in LOOK.items() if k.startswith(prefixes)}


cloud_bands = {}
for b, P in (("low", "LOW_"), ("shore", "SHORE_"), ("heap", "HEAP_"), ("streak", "STREAK_")):
    cloud_bands[b] = pick((P,))
data = {
    "format": "lulu-nightdesert-1",
    "made": time.strftime("%Y-%m-%d %H:%M"),
    "by": "Tools/blender/nightdesert/export_nightdesert.py (reads Tools/blender/ending/scene_night_lake.py + desert_terrain.py)",
    "trial": bool(args.trial),
    "coords": "desert-local Unity: (x, y, z) = the ending's Blender (x, z, y), metres; the lake's water at y 0. "
              "gorge-local = RotY(anchor.yaw_deg) . desert-local + anchor.t (Unity's yaw: +z turns to +x); "
              "world = GorgeAnchor.Matrix(gorge_scene.json) . that. Angles in degrees unless named _rad.",
    "colours": "{srgb, linear} pairs; Blender writes screen colours (sRGB) through lin()/S(); light colours are linear.",
    "anchor": {"frame": "gorge_local", "yaw_deg": EG.r4(YAW, 6), "t": [EG.r4(v, 4) for v in T_DG],
               "join_gorge_s": args.join_s, "join_gorge_pos": [EG.r4(v) for v in P_JOIN],
               "start_height_desert": EG.r4(H_START, 4), "gorge_ground_y_at_700": EG.r4(Y_TARGET, 4),
               "seam_gorge_z": L.SEAM_GORGE_Z, "band_m": args.band,
               "gorge_moon_az": GORGE_MOON_AZ, "desert_moon_az": NL["MOON_AZ"], "moon_mismatch_deg": EG.r4(MOON_ERR, 4),
               "gorge_json": os.path.relpath(gj_path, L.REPO).replace("\\", "/"),
               "note": "yaw so the moon is the same world direction in the gorge (t 1) and here; t so the route's start "
                       "(desert s 0) is on the gorge's line at join_gorge_s, at the gorge's ground height at s 700"},
    "seam": {"gorge_rows_to_hide": [f"floor_{r:02d}{c}" for r in range(7, 14) for c in "cew"],
             "gorge_far_to_hide": ["night_ridge_100", "night_ridge_101", "night_ridge_102"],
             "gorge_collider_to_disable": "Gorge/Bounds/end_front",
             "blend": "per ground vertex: zl = gorge-local z - seam_gorge_z; quads with every corner zl < -2 dropped; "
                      "zl < -2: gorge floor - 0.5; -2..0: gorge floor - 0.05; 0..band: lerp(gorge floor, desert, sstep(0, band, zl)); "
                      "beyond the gorge's floor (|x| > 980 gorge-local) the desert's own. Vertex colour G = 1 - weight",
             "gorge_floor_source": os.path.basename(L.gorge_ground_fbx())},
    "route": {"length": EG.r4(D.length, 3), "step_m": NL["ROUTE_STEP"], "samples": route,
              "notes": "pos on the FINAL ground (the seam blend touches s < ~30); ground_y_blender = Blender's own; "
                       "steep_left/right: first lateral step steeper than 30 deg (m), null = none within 150 m; "
                       "left = left when facing along the route (-x when facing +z)"},
    "walk": {"points": [[EG.r4(v, 3) for v in p] for p in WP], "source": [w[1] for w in walk], "s_walk": [EG.r4(v, 2) for v in WS],
             "length": EG.r4(WS[-1], 2), "end_desert_s": EG.r4(WALK_END_S, 2),
             "slope_deg": [EG.r4(v, 2) for v in SLOPE], "over_15deg": steep_bits,
             "notes": "chapter 5's way on foot, desert-local Unity: gorge s 640..700 on the gorge's line (its ground), a Hermite "
                      "join to desert s 15, the desert route to 9 m from the water (R04). In Unity, recompute heights on the collider"},
    "lake": {"centre": U3(D.lx, D.ly, 0.0), "r": R_LAKE, "water_y": 0.0, "depth": NL["LAKE_DEPTH"], "shore_reach": SR,
             "shore_dark": NL["SHORE_DARK"], "disc_radius": rr, "arrival_dir": [EG.r4(D.ax), 0.0, EG.r4(D.ay)],
             "route_meets_water": U3(D.shore_pt[0], D.shore_pt[1], 0.0)},
    "shots": shots,
    "night": night,
    "sky": {**{k: EG.col_s(LOOK[k]) for k in ("SKY_TOP", "SKY_HORIZON", "SKY_LEFT", "SKY_GLOW", "SKY_BAND", "SKY_NEBULA", "SKY_LOW")},
            **pick(("SKY_LEFT_AMOUNT", "SKY_GLOW_SHARP", "SKY_GLOW_HEIGHT", "SKY_BAND_CLOUD", "SKY_NEBULA_SCALE", "SKY_LOW_HEIGHT", "SKY_ZENITH_DARK")),
            "left_dir": [-1.0, 0.0, 0.0], "note": "sky_colour(): 'left' is desert-local -x"},
    "stars": {**pick(("STAR_", "WARM_", "WATER_STAR")), "STAR_COLOUR": EG.col_s(LOOK["STAR_COLOUR"]),
              "WARM_COLOUR": EG.col_s(LOOK["WARM_COLOUR"]), "STAR_WARM_TINT": EG.col_s(LOOK["STAR_WARM_TINT"])},
    "moon": {**pick(("MOON_",)), "MOON_COLOUR": EG.col_s(LOOK["MOON_COLOUR"])},
    "sand": {**pick(("SAND_", "GLITTER", "SPARK", "GROUND_", "PEBBLE_", "SHORE_DARK")),
             **{k: EG.col_s(LOOK[k]) for k in ("GROUND_COLOUR", "GROUND_COLOUR2", "SAND_SHINE_COLOUR", "SPARK_COLOUR",
                                               "GROUND_RIM_COLOUR", "PEBBLE_COLOUR")}},
    "air": {**pick(("FOG_", "WATER_FOG")), "note": "fixed night, no time keys: the gorge's t = 1 row is handover.gorge_t1"},
    "water": {**pick(("WATER_", "WAVE_", "RIPPLE_", "MOON_IN_WATER")), "WATER_COLOUR": EG.col_s(LOOK["WATER_COLOUR"])},
    "path": {**pick(("PATH_",)), "GLINT_COLOUR": EG.col_s(LOOK["GLINT_COLOUR"]), "GLINT_MODE": LOOK["GLINT_MODE"],
             "note": "the moonlight path on the water (moon_path(): view direction only)"},
    "clouds": {"bands": cloud_bands, **pick(("CLOUD_",)),
               "CLOUD_LIT": EG.col_s(LOOK["CLOUD_LIT"]), "CLOUD_GLOW": EG.col_s(LOOK["CLOUD_GLOW"]),
               "tops_texture": {"file": "cloud_tops.exr", "size": NB, "rect_desert_xz": [EG.r4(cx0), EG.r4(cy0), EG.r4(cw)],
                                "channels": {"r": "LOW top (desert-local y, m); -1000 = no band", "g": "SHORE top", "b": "HEAP top",
                                             "a": "STREAK envelope 0..1 (density / STREAK_DENS at its height STREAK_Z)"},
                                "row0": "smallest z (Blender y)", "precision": "16-bit half float (0.25 m steps above 256 m)",
                                "behind_seam": "no cloud where gorge-local z < seam_gorge_z (the gorge's own ground)",
                                "density": "band d = smoothstep(0, *_SOFT, top + puff - y) x *_DENS; puff: 3D noise of *_LUMP x 0.4 m, "
                                           "amplitude CLOUD_PUFF x thickness x 0.5 (LOW: LOW_THICK, SHORE: SHORE_Z, HEAP: HEAP_SIZE x 0.12 with size "
                                           "HEAP_SIZE x 0.2); streak d = a x exp(-((y - STREAK_Z)/STREAK_T)^2) x STREAK_DENS (its noise is baked at "
                                           "STREAK_Z); total = max over bands x inner(CLOUD_INNER, CLOUD_INNER_SIZE) x clear x CLOUD_AMOUNT"},
               "map_texture": {"file": "cloud_map.exr", "size": int(CM.shape[0]), "rect_desert_xz": [EG.r4(cx0), EG.r4(cy0), EG.r4(cw)],
                               "channels": {"r": "the FINAL ground height (seam blend in), -100 behind the seam (the ground shader marches it for the dunes soft moon shadows)", "g": f"ground blurred over {NL['CLOUD_GROUND_BLUR']} m",
                                            "b": "distance from the route (m)", "a": "clear: sstep(CLOUD_CLEAR, +30, b)"}},
               "box": {"bottom": -6.0, "top": NL["CLOUD_TOP"]}},
    "handover": {"gorge_t1": GJ["time"]["sampled"][-1],
                 "note": "the gorge's t = 1 row (gorge-local directions): the light at the moment chapter 5 takes over"},
    "look": EG.jsonable(LOOK),
    "objects": EG.jsonable(EG.STATS),
    "files": files,
    "grid": {"nx": NX, "ny": NY, "x_range": [EG.r4(xs[0]), EG.r4(xs[-1])], "z_range": [EG.r4(ys[0]), EG.r4(ys[-1])],
             "height_range_final": [EG.r4(H[need].min()), EG.r4(H[need].max())]},
    "ground_vertex_data": {"colour": "R shore (1 at the water .. 0 at SHORE_REACH), G 1 - seam weight (1 = the gorge's ground), B 1, A 1 (linear)",
                           "uv0": "(x, z) desert-local m", "uv1": "(route s, distance to the route) m (nearest 1 m route point)",
                           "uv2": "(m beyond the water's edge (+ on land), angle round the lake from the arrival side, rad)"},
}
with open(OUT_JSON, "w", encoding="utf-8") as f:
    json.dump(EG.jsonable(data), f, indent=1)
log(f"json -> {OUT_JSON} ({os.path.getsize(OUT_JSON) / 2 ** 20:.2f} MB)")
for k, v in files.items():
    log(f"  {k}: {v.get('bytes', 0) / 2 ** 20:.2f} MB")
log("done")
