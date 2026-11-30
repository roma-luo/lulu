"""Read the night desert's Unity package back (2026-11-25), in an empty Blender, after export_nightdesert.py:

    bash Tools/cli/blender.sh --python "<abs>/Tools/blender/nightdesert/check_nightdesert_export.py" -- [--trial]

1. Every FBX parsed byte by byte (the gorge check's reader): per geometry vertices, triangles, Unity bounding box;
   totals against the JSON's `objects`.
2. The ground FBX imported with Blender's own importer: vertex total and bounding box.
3. The seam: the exported ground (Unity, desert-local) turned into the gorge's frame by the JSON's anchor and compared
   with the gorge's exported floor (rows 06-08), ten points across the line at each of: 1 m before it (should be 0.05 m
   under), 0.5 m past it (should match), half the band, the band's end. Also on the walk.
4. cloud_tops.exr / cloud_map.exr read back: per channel the range of the real values.
Prints everything and writes Logs/previews/nightdesert/[trial/]check.json.
"""
import argparse
import json
import math
import os
import sys
import time

import bpy
import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
import nd_lib as L  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("--trial", action="store_true")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
ART = os.path.join(L.OUT_LOGS, "trial") if args.trial else L.OUT_ART
JS = os.path.join(ART, "nightdesert_scene.json") if args.trial else L.OUT_JSON
OUT = os.path.join(L.OUT_LOGS, "trial") if args.trial else L.OUT_LOGS
T0 = time.time()
REP = {}


def log(*a):
    print(f"[ndcheck {time.time() - T0:6.1f}s]", *a, flush=True)


with open(JS, encoding="utf-8") as f:
    J = json.load(f)
A = L.Anchor(J["anchor"]["yaw_deg"], J["anchor"]["t"])
SEAM = J["anchor"]["seam_gorge_z"]
BAND = J["anchor"]["band_m"]
log(f"anchor yaw {A.yaw}, t {A.t.tolist()}, seam z {SEAM}, band {BAND}; moon mismatch {J['anchor']['moon_mismatch_deg']} deg")

# ---- 1. bytes
geo = {}
for fn in ("nightdesert_ground.fbx", "nightdesert_water.fbx", "nightdesert_collider.fbx"):
    p = os.path.join(ART, fn)
    g = L.fbx_geometries(p)
    nv = sum(len(V) for V, _ in g.values())
    nt = sum(len(T) for _, T in g.values())
    allv = np.vstack([V for V, _ in g.values()])
    bb = [allv.min(0).round(2).tolist(), allv.max(0).round(2).tolist()]
    jt = sum(J["objects"][k]["tris"] for k in g if k in J["objects"])
    jv = sum(J["objects"][k]["verts"] for k in g if k in J["objects"])
    log(f"{fn}: {os.path.getsize(p) / 2 ** 20:.1f} MB, {len(g)} objects, {nv} vertices (json {jv}), {nt} triangles (json {jt}), Unity bbox {bb}")
    REP[fn] = {"mb": round(os.path.getsize(p) / 2 ** 20, 2), "objects": len(g), "verts": nv, "verts_json": jv, "tris": nt,
               "tris_json": jt, "bbox_unity": bb}
    geo[fn] = g

# ---- 2. Blender's importer
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=os.path.join(ART, "nightdesert_ground.fbx"))
obs = [o for o in bpy.data.objects if o.type == "MESH"]
nv = sum(len(o.data.vertices) for o in obs)
cos = []
for o in obs:
    M = np.array(o.matrix_world)
    c = np.empty(len(o.data.vertices) * 3)
    o.data.vertices.foreach_get("co", c)
    c = c.reshape(-1, 3) @ M[:3, :3].T + M[:3, 3]
    cos.append(c)
cos = np.vstack(cos)
log(f"Blender importer: {len(obs)} objects, {nv} vertices, bbox (Blender frame) {cos.min(0).round(2).tolist()} .. {cos.max(0).round(2).tolist()}")
REP["blender_import"] = {"objects": len(obs), "verts": nv, "bbox_blender": [cos.min(0).round(2).tolist(), cos.max(0).round(2).tolist()]}

# ---- 3. the seam
dg = {}
for k, (V, T) in geo["nightdesert_ground.fbx"].items():
    gx, gy, gz = A.d2g(V[:, 0], V[:, 1], V[:, 2])
    dg[k] = (np.stack([gx, gy, gz], 1), T)
BD, _ = L.bvh_of(dg)
BG, _ = L.bvh_of(L.fbx_geometries(L.gorge_ground_fbx(), prefixes=("floor_06", "floor_07", "floor_08")))
# the gorge's line at the seam: lateral points either side of where it crosses
G = json.load(open(os.path.join(L.REPO, J["anchor"]["gorge_json"]), encoding="utf-8"))
gs = np.array([s["pos"] for s in G["route"]["samples"]])
cross_x = float(np.interp(SEAM, gs[:, 2], gs[:, 0]))
xs10 = cross_x + np.linspace(-180.0, 180.0, 10)
seam = {}
for label, zl, expect in (("1 m before", -1.0, "-0.05"), ("0.5 m past", 0.5, "0"), ("half the band", BAND / 2, "partial"),
                          ("band end", BAND, "desert's own")):
    rows = []
    for x in xs10:
        hd = L.ray_down(BD, x, SEAM + zl)
        hg = L.ray_down(BG, x, SEAM + zl)
        rows.append([round(float(x), 1), None if hd is None else round(hd, 3), None if hg is None else round(hg, 3),
                     None if (hd is None or hg is None) else round(hd - hg, 3)])
    diffs = [r[3] for r in rows if r[3] is not None]
    log(f"seam {label} (zl {zl:+.1f}, expect {expect}): desert - gorge = " +
        ", ".join("-" if r[3] is None else f"{r[3]:+.3f}" for r in rows) +
        (f"  | mean {np.mean(diffs):+.3f}, max |d| {np.max(np.abs(diffs)):.3f}" if diffs else ""))
    seam[label] = {"zl": zl, "expect": expect, "points_gorge_x_desert_y_gorge_y_diff": rows}
REP["seam"] = seam

# the walk on the exported ground: the walk's own heights against the ground under it
W = np.array(J["walk"]["points"])
src = J["walk"]["source"]
off = []
for p, s in zip(W, src):
    gx, gy, gz = A.d2g(p[0], p[1], p[2])
    h = L.ray_down(BD, gx, gz)
    if h is None:
        h = L.ray_down(BG, gx, gz)
    if h is not None:
        off.append(float(gy) - h)
off = np.array(off)
log(f"walk ({len(W)} points, {J['walk']['length']} m): its heights minus the ground under it: mean {off.mean():+.3f}, "
    f"max |d| {np.abs(off).max():.3f} m; steepest {max(J['walk']['slope_deg']):.1f} deg, over 15 deg: {J['walk']['over_15deg']}")
REP["walk"] = {"mean": round(float(off.mean()), 3), "max_abs": round(float(np.abs(off).max()), 3),
               "steepest_deg": max(J["walk"]["slope_deg"]), "over_15deg": J["walk"]["over_15deg"]}

# ---- 4. textures
for fn, names in (("cloud_tops.exr", "low shore heap streak"), ("cloud_map.exr", "ground blurred route_d clear")):
    a = L.load_exr(os.path.join(ART, fn))
    rec = {"size": list(a.shape[:2])}
    for c, nm in enumerate(names.split()):
        v = a[..., c]
        real = v[v > -999.0]
        rec[nm] = [round(float(real.min()), 3), round(float(real.max()), 3), round(float(len(real) / v.size), 4)] if len(real) else None
    log(f"{fn}: {rec}  (per channel: min, max, share of pixels with a value)")
    REP[fn] = rec

os.makedirs(OUT, exist_ok=True)
with open(os.path.join(OUT, "check.json"), "w", encoding="utf-8") as f:
    json.dump(REP, f, indent=1)
log("done ->", os.path.join(OUT, "check.json"))
