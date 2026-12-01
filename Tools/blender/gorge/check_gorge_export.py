"""Read the gorge's Unity package back and render check pictures (2026-11-25), in an EMPTY Blender (no scene build):

    bash Tools/cli/blender.sh --python "<abs>/Tools/blender/gorge/check_gorge_export.py" -- \
        --src "D:/harvard/ADV 9672/w12-lulu/04_script/blender_gorge/unity_export" \
        --out "D:/harvard/ADV 9672/w12-lulu/04_script/lulu/Logs/previews/gorge_export" [--res 960] [--no-render]

1. Every *.fbx in --src is parsed byte by byte (a small FBX binary reader below, not Blender's importer): per geometry
   the vertex and triangle counts, every UV layer and colour layer with its name and value range, how the normals are
   stored and how many vertices carry split (hard) normals. -> <src>/_readback.json
2. The FBX files are imported (Blender's importer, axes as the export), the instances of gorge_scene.json are placed
   from their UNITY transforms onto the Unity FBX of their asset (so the conversion is tested, not the scene's copy),
   and EEVEE renders: a top view with the JSON's centre line, stations, the boat's grounding point and the instance
   points; the pool, shallows and dry shots with the vertex colours shown on lit geometry; and one false-colour
   picture per UV layer and for the colour's RGB and A, from the overview shot.
3. The centre line is checked against the imported floor (a ray down at every route sample).
"""
import argparse
import json
import math
import os
import struct
import sys
import time
import zlib

import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils.bvhtree import BVHTree

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
ap = argparse.ArgumentParser()
ap.add_argument("--src", required=True)
ap.add_argument("--out", required=True)
ap.add_argument("--res", type=int, default=960)
ap.add_argument("--no-render", action="store_true")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
T0 = time.time()
R180 = Matrix.Rotation(math.pi, 4, "Z")
P4 = Matrix(((1, 0, 0, 0), (0, 0, 1, 0), (0, 1, 0, 0), (0, 0, 0, 1)))
Q4 = Matrix(((-1, 0, 0, 0), (0, 0, 1, 0), (0, -1, 0, 0), (0, 0, 0, 1)))


def log(*a):
    print(f"[gcheck {time.time() - T0:6.1f}s]", *a, flush=True)


# ================================================================ a small FBX binary reader
def fbx_nodes(path):
    data = open(path, "rb").read()
    if not data.startswith(b"Kaydara FBX Binary"):
        raise ValueError("not a binary FBX")
    ver = struct.unpack_from("<I", data, 23)[0]
    big = ver >= 7500

    def node(off):
        if big:
            end, nprop, plen = struct.unpack_from("<QQQ", data, off)
            off += 24
        else:
            end, nprop, plen = struct.unpack_from("<III", data, off)
            off += 12
        if end == 0:
            return None, off
        nl = data[off]
        off += 1
        name = data[off:off + nl].decode("ascii", "replace")
        off += nl
        props = []
        for _ in range(nprop):
            t = chr(data[off])
            off += 1
            if t == "Y":
                v = struct.unpack_from("<h", data, off)[0]; off += 2
            elif t == "C":
                v = data[off] != 0; off += 1
            elif t == "I":
                v = struct.unpack_from("<i", data, off)[0]; off += 4
            elif t == "F":
                v = struct.unpack_from("<f", data, off)[0]; off += 4
            elif t == "D":
                v = struct.unpack_from("<d", data, off)[0]; off += 8
            elif t == "L":
                v = struct.unpack_from("<q", data, off)[0]; off += 8
            elif t in "fdlib":
                n, enc, clen = struct.unpack_from("<III", data, off)
                off += 12
                raw = data[off:off + clen]
                off += clen
                if enc == 1:
                    raw = zlib.decompress(raw)
                v = np.frombuffer(raw, dtype={"f": "<f4", "d": "<f8", "l": "<i8", "i": "<i4", "b": "u1"}[t], count=n)
            elif t in "SR":
                n = struct.unpack_from("<I", data, off)[0]
                off += 4
                v = data[off:off + n]
                off += n
                if t == "S":
                    v = v.decode("utf-8", "replace")
            else:
                raise ValueError(f"property type {t!r}")
            props.append(v)
        kids = []
        while off < end:
            ch, off2 = node(off)
            off = off2
            if ch is None:
                break
            kids.append(ch)
        return (name, props, kids), end

    out, off = [], 27
    while off < len(data) - 13:
        nd, off = node(off)
        if nd is None:
            break
        out.append(nd)
    return out, ver


def kid(nd, name):
    return next((k for k in nd[2] if k[0] == name), None)


def kids(nd, name):
    return [k for k in nd[2] if k[0] == name]


def p70(nd):
    out = {}
    pr = kid(nd, "Properties70")
    if pr:
        for p in kids(pr, "P"):
            out[p[1][0]] = p[1][4:]
    return out


def readback(path):
    nodes, ver = fbx_nodes(path)
    objs = next(n for n in nodes if n[0] == "Objects")
    gs = next((n for n in nodes if n[0] == "GlobalSettings"), None)
    unit = p70(gs).get("UnitScaleFactor", [None])[0] if gs else None
    models = {}
    for m in kids(objs, "Model"):
        nm = m[1][1].split("\x00")[0]
        pp = p70(m)
        models[nm] = {k: [float(x) for x in pp[k]] for k in ("Lcl Translation", "Lcl Rotation", "Lcl Scaling") if k in pp}
    res = {"fbx_version": ver, "UnitScaleFactor": unit, "geometries": {}}
    for g in kids(objs, "Geometry"):
        nm = g[1][1].split("\x00")[0]
        V = kid(g, "Vertices")[1][0].reshape(-1, 3)
        pvi = kid(g, "PolygonVertexIndex")[1][0].astype(np.int64)
        ends = pvi < 0
        vidx = np.where(ends, ~pvi, pvi)
        npoly = int(ends.sum())
        rec = {"verts": int(len(V)), "polygons": npoly, "corners": int(len(pvi)),
               "all_triangles": bool(len(pvi) == 3 * npoly),
               "bbox_fbx": [V.min(0).round(3).tolist(), V.max(0).round(3).tolist()],
               # (Unity's importer: x negated, units from UnitScaleFactor 100 = m, so no scaling)
               "bbox_unity_from_fbx": [[round(float(-V[:, 0].max()), 2), round(float(V[:, 1].min()), 2), round(float(V[:, 2].min()), 2)],
                                       [round(float(-V[:, 0].min()), 2), round(float(V[:, 1].max()), 2), round(float(V[:, 2].max()), 2)]],
               "uv": [], "colour": [], "normals": None}
        for le in kids(g, "LayerElementUV"):
            uvn = kid(le, "Name")[1][0]
            uv = kid(le, "UV")[1][0].reshape(-1, 2)
            ix = kid(le, "UVIndex")
            vals = uv[ix[1][0]] if ix is not None else uv
            rec["uv"].append({"name": uvn, "mapping": kid(le, "MappingInformationType")[1][0],
                              "reference": kid(le, "ReferenceInformationType")[1][0], "n": int(len(vals)),
                              "range": [[round(float(vals[:, c].min()), 4), round(float(vals[:, c].max()), 4)] for c in range(2)]})
        for le in kids(g, "LayerElementColor"):
            cn = kid(le, "Name")[1][0]
            cc = kid(le, "Colors")[1][0].reshape(-1, 4)
            ix = kid(le, "ColorIndex")
            vals = cc[ix[1][0]] if ix is not None else cc
            rec["colour"].append({"name": cn, "mapping": kid(le, "MappingInformationType")[1][0], "n": int(len(vals)),
                                  "range": [[round(float(vals[:, c].min()), 4), round(float(vals[:, c].max()), 4)] for c in range(4)]})
        le = kid(g, "LayerElementNormal")
        if le is not None:
            N = kid(le, "Normals")[1][0].reshape(-1, 3)
            mp = kid(le, "MappingInformationType")[1][0]
            nrec = {"mapping": mp, "reference": kid(le, "ReferenceInformationType")[1][0], "n_values": int(len(N))}
            ni = kid(le, "NormalsIndex")
            if ni is not None:
                N = N[ni[1][0]]
            nrec["n"] = int(len(N))
            if mp == "ByPolygonVertex" and len(N) == len(pvi):
                acc = np.zeros((len(V), 3))
                np.add.at(acc, vidx, N)
                acc /= np.maximum(np.linalg.norm(acc, axis=1, keepdims=True), 1e-12)
                dmin = np.ones(len(V))
                np.minimum.at(dmin, vidx, (N * acc[vidx]).sum(1))
                spread = np.degrees(np.arccos(np.clip(dmin, -1, 1)))
                nrec["verts_split_over_5deg"] = round(float((spread > 5.0).mean()), 4)
                nrec["verts_split_over_10deg"] = round(float((spread > 10.0).mean()), 4)
                if rec["all_triangles"]:
                    tri = vidx.reshape(-1, 3)
                    fnrm = np.cross(V[tri[:, 1]] - V[tri[:, 0]], V[tri[:, 2]] - V[tri[:, 0]])
                    fnrm /= np.maximum(np.linalg.norm(fnrm, axis=1, keepdims=True), 1e-12)
                    d = (N.reshape(-1, 3, 3) * fnrm[:, None, :]).sum(2)
                    nrec["corners_against_face"] = round(float((d < 0).mean()), 5)
                    nrec["triangles_facing_down"] = int((fnrm[:, 1] < 0).sum())     # (FBX y = Unity y)
                    mn = fnrm.mean(0)
                    nrec["mean_face_normal_unity"] = [round(float(-mn[0]), 3), round(float(mn[1]), 3), round(float(mn[2]), 3)]
                    nrec["corners_off_face_over_30deg"] = round(float((d < math.cos(math.radians(30))).mean()), 5)
            rec["normals"] = nrec
        rec["model"] = models.get(nm)
        res["geometries"][nm] = rec
    return res


# ================================================================ scene
def clear():
    bpy.ops.wm.read_factory_settings(use_empty=True)


def import_fbx(path):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path, axis_forward="-Z", axis_up="Y")
    new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in new:
        o.data.transform(R180.inverted() @ o.matrix_world)
        o.matrix_world = Matrix.Identity(4)
        o.name = o.name.split(".")[0]
    return new


def asset_mesh(path, cache={}):
    if path in cache:
        return cache[path]
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=path)
    new = [o for o in bpy.data.objects if o not in before]
    bpy.context.view_layer.update()
    ob = next(o for o in new if o.type == "MESH")
    me = ob.data
    me.transform(ob.matrix_world)
    for o in new:
        bpy.data.objects.remove(o, do_unlink=True)
    cache[path] = me
    return me


def unity_to_blender_matrix(d):
    q = d["rot"]
    from mathutils import Quaternion
    R = Quaternion((q[3], q[0], q[1], q[2])).to_matrix().to_4x4()
    T = Matrix.Translation(Vector(d["pos"])) @ R @ Matrix.Scale(d["scale"], 4)
    return P4 @ T @ Q4


def ub(v):
    return Vector((v[0], v[2], v[1]))


def role(name):
    if name.startswith(("wall_", "boulders", "backwall_", "upland_")):
        return "rock"
    if name.startswith("floor_collider"):
        return "collider"
    if name.startswith("floor_"):
        return "ground"
    if name.startswith(("massif_", "night_ridge_", "peaks_")):
        return "far"
    if name in ("open_water", "thread"):
        return "water"
    if name.startswith("lotus_"):
        return "lotus"
    return "asset"


class NT:
    def __init__(self, m):
        m.use_nodes = True
        self.t = m.node_tree
        self.t.nodes.clear()
        self.out = self.t.nodes.new("ShaderNodeOutputMaterial")

    def new(self, k, **kw):
        n = self.t.nodes.new(k)
        for a, b in kw.items():
            setattr(n, a, b)
        return n

    def link(self, a, b):
        self.t.links.new(a, b)

    def math(self, op, a, b=0.0, clamp=False):
        n = self.new("ShaderNodeMath", operation=op, use_clamp=clamp)
        for i, v in enumerate((a, b)):
            if isinstance(v, bpy.types.NodeSocket):
                self.link(v, n.inputs[i])
            else:
                n.inputs[i].default_value = v
        return n.outputs[0]

    def comb(self, r, g, b):
        n = self.new("ShaderNodeCombineColor")
        for i, v in enumerate((r, g, b)):
            if isinstance(v, bpy.types.NodeSocket):
                self.link(v, n.inputs[i])
            else:
                n.inputs[i].default_value = v
        return n.outputs[0]

    def uv(self, name):
        n = self.new("ShaderNodeUVMap", uv_map=name)
        s = self.new("ShaderNodeSeparateXYZ")
        self.link(n.outputs["UV"], s.inputs[0])
        return s.outputs[0], s.outputs[1]

    def col(self, name):
        a = self.new("ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name=name)
        s = self.new("ShaderNodeSeparateColor")
        self.link(a.outputs["Color"], s.inputs[0])
        return s.outputs[0], s.outputs[1], s.outputs[2], a.outputs["Alpha"]

    def emit(self, c):
        e = self.new("ShaderNodeEmission")
        self.link(c, e.inputs["Color"])
        self.link(e.outputs[0], self.out.inputs["Surface"])

    def lit(self, c):
        b = self.new("ShaderNodeBsdfDiffuse")
        self.link(c, b.inputs["Color"])
        self.link(b.outputs[0], self.out.inputs["Surface"])


def frac(n, v, k):
    return n.math("FRACT", n.math("DIVIDE", v, k))


def clampd(n, v, k, o=0.0):
    return n.math("ADD", n.math("DIVIDE", v, k), o, True)


def material(ob, mode):
    """mode: lit | rgb | a | uv0..uv3"""
    me = ob.data
    r = role(ob.name)
    uvn = [u.name for u in me.uv_layers]
    cname = me.color_attributes[0].name if len(me.color_attributes) else None
    m = bpy.data.materials.new(f"chk_{mode}_{ob.name}")
    n = NT(m)
    grey = (0.35, 0.35, 0.35, 1.0)
    if mode == "lit":
        if r == "rock" and cname:
            cr, cg, cb, ca = n.col(cname)
            k = n.math("MULTIPLY", ca, 2.0)
            c = n.comb(n.math("MULTIPLY", n.math("MULTIPLY", cr, k), 0.80), n.math("MULTIPLY", n.math("MULTIPLY", cg, k), 0.72),
                       n.math("MULTIPLY", n.math("MULTIPLY", cb, k), 0.62))
            n.lit(c)
        elif r == "ground" and cname:
            cr, cg, cb, ca = n.col(cname)
            _, dep = n.uv(uvn[2]) if len(uvn) > 2 else (None, None)
            wet = n.math("SUBTRACT", 1.0, n.math("MULTIPLY", cr, 0.3))
            k = n.math("MULTIPLY", ca, wet)
            blue = clampd(n, dep, 2.0) if dep is not None else 0.0
            c = n.comb(n.math("MULTIPLY", n.math("SUBTRACT", 0.86, n.math("MULTIPLY", blue, 0.6)), k),
                       n.math("MULTIPLY", n.math("ADD", n.math("MULTIPLY", cg, 0.15), n.math("SUBTRACT", 0.76, n.math("MULTIPLY", blue, 0.3))), k),
                       n.math("MULTIPLY", n.math("ADD", 0.60, n.math("MULTIPLY", blue, 0.2)), k))
            n.lit(c)
        elif r == "water":
            b = n.new("ShaderNodeBsdfDiffuse")
            b.inputs["Color"].default_value = (0.15, 0.45, 0.75, 1.0)
            t = n.new("ShaderNodeBsdfTransparent")
            mx = n.new("ShaderNodeMixShader")
            mx.inputs[0].default_value = 0.45
            n.link(t.outputs[0], mx.inputs[1])
            n.link(b.outputs[0], mx.inputs[2])
            n.link(mx.outputs[0], n.out.inputs["Surface"])
            try:
                m.surface_render_method = "DITHERED"
            except Exception:
                pass
        else:
            cc = {"far": (0.62, 0.62, 0.74, 1), "lotus": (0.25, 0.55, 0.2, 1), "asset": (0.95, 0.5, 0.15, 1),
                  "collider": (1, 0, 1, 1)}.get(r, grey)
            b = n.new("ShaderNodeBsdfDiffuse")
            b.inputs["Color"].default_value = cc
            n.link(b.outputs[0], n.out.inputs["Surface"])
        return m
    if mode in ("rgb", "a"):
        if cname is None or r not in ("rock", "ground"):
            e = n.new("ShaderNodeEmission")
            e.inputs["Color"].default_value = grey
            n.link(e.outputs[0], n.out.inputs["Surface"])
            return m
        cr, cg, cb, ca = n.col(cname)
        if mode == "a":
            n.emit(n.comb(ca, ca, ca))
        elif r == "rock":
            n.emit(n.comb(n.math("MULTIPLY", cr, 1.4, True), n.math("MULTIPLY", cg, 1.4, True), n.math("MULTIPLY", cb, 1.4, True)))
        else:
            n.emit(n.comb(cr, cg, cb))
        return m
    k = int(mode[2])
    if k >= len(uvn) or r in ("asset", "lotus", "collider"):
        e = n.new("ShaderNodeEmission")
        e.inputs["Color"].default_value = grey
        n.link(e.outputs[0], n.out.inputs["Surface"])
        return m
    a, b = n.uv(uvn[k])
    if r == "rock":
        if k == 0:
            c = n.comb(frac(n, a, 40.0), clampd(n, b, 130.0), 0.0)
        elif k == 1:
            c = n.comb(frac(n, a, 40.0), clampd(n, b, 130.0), 0.25)
        elif k == 2:
            c = n.comb(clampd(n, a, 650.0), clampd(n, b, 0.5), 0.0)
        else:
            c = n.comb(clampd(n, a, 8.0), clampd(n, b, 1.25, 0.5), clampd(n, n.math("MULTIPLY", a, -1.0), 8.0))
    elif r == "ground":
        if k == 0:
            c = n.comb(frac(n, a, 50.0), frac(n, b, 50.0), 0.0)
        elif k == 1:
            c = n.comb(clampd(n, a, 650.0), clampd(n, b, 120.0, 0.5), 0.0)
        elif k == 2:
            c = n.comb(clampd(n, a, 30.0), 0.0, clampd(n, b, 3.0))
        else:
            c = n.comb(clampd(n, a, 0.6), clampd(n, b, 1.0), 0.0)
    elif r == "water":
        c = n.comb(clampd(n, a, 650.0), 0.0, clampd(n, b, 3.0)) if k == 1 else n.comb(frac(n, a, 50.0), frac(n, b, 50.0), 0.3)
    else:
        c = n.comb(frac(n, a, 200.0), frac(n, b, 200.0), 0.5)
    n.emit(c)
    return m


MCACHE = {}


def set_mode(objs, mode):
    for o in objs:
        if role(o.name) == "collider":
            o.hide_render = True
            continue
        if role(o.name) == "water":
            o.hide_render = mode != "lit"       # (the data pictures show the floor under it)
        me = o.data
        key = (role(o.name), mode, tuple(u.name for u in me.uv_layers),
               me.color_attributes[0].name if len(me.color_attributes) else None)
        if key not in MCACHE:
            MCACHE[key] = material(o, mode)
        if len(o.material_slots) == 0:
            me.materials.append(None)
        o.material_slots[0].link = "OBJECT"
        o.material_slots[0].material = MCACHE[key]


def engine():
    sc = bpy.context.scene
    for e in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            sc.render.engine = e
            return e
        except TypeError:
            continue
    sc.render.engine = "BLENDER_WORKBENCH"
    return "BLENDER_WORKBENCH"


def emission_mat(name, rgb):
    m = bpy.data.materials.new(name)
    n = NT(m)
    e = n.new("ShaderNodeEmission")
    e.inputs["Color"].default_value = (*rgb, 1.0)
    e.inputs["Strength"].default_value = 1.0
    n.link(e.outputs[0], n.out.inputs["Surface"])
    return m


def quads_mesh(name, centres, half, rgb, z):
    V, F = [], []
    for (x, y) in centres:
        k = len(V)
        V += [(x - half, y - half, z), (x + half, y - half, z), (x + half, y + half, z), (x - half, y + half, z)]
        F.append((k, k + 1, k + 2, k + 3))
    me = bpy.data.meshes.new(name)
    me.from_pydata(V, [], F)
    me.materials.append(emission_mat("m_" + name, rgb))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def line_mesh(name, pts, width, rgb, z):
    V, F = [], []
    for a, b in zip(pts[:-1], pts[1:]):
        d = Vector((b[0] - a[0], b[1] - a[1], 0.0))
        if d.length < 1e-6:
            continue
        nrm = Vector((-d.y, d.x, 0.0)).normalized() * width * 0.5
        k = len(V)
        V += [(a[0] + nrm.x, a[1] + nrm.y, z), (b[0] + nrm.x, b[1] + nrm.y, z), (b[0] - nrm.x, b[1] - nrm.y, z),
              (a[0] - nrm.x, a[1] - nrm.y, z)]
        F.append((k, k + 1, k + 2, k + 3))
    me = bpy.data.meshes.new(name)
    me.from_pydata(V, [], F)
    me.materials.append(emission_mat("m_" + name, rgb))
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def camera_from(shot):
    cd = bpy.data.cameras.new("cam")
    cd.sensor_width = shot["sensor_mm"]
    cd.sensor_fit = "HORIZONTAL"
    cd.lens = shot["lens_mm"]
    cd.clip_start = 0.1
    cd.clip_end = 12000.0
    co = bpy.data.objects.new("cam", cd)
    bpy.context.scene.collection.objects.link(co)
    f, u = ub(shot["forward"]), ub(shot["up"])
    r = f.cross(u).normalized()
    u = r.cross(f).normalized()
    M = Matrix(((r.x, u.x, -f.x, 0), (r.y, u.y, -f.y, 0), (r.z, u.z, -f.z, 0), (0, 0, 0, 1)))
    M.translation = ub(shot["pos"])
    co.matrix_world = M
    return co


def sun_at(J, t):
    row = min(J["time"]["sampled"], key=lambda rr: abs(rr["t"] - t))
    d = ub(row["sun"]["to_sun"])
    if row["sun"]["strength"] <= 0:
        d = ub(row["moon"]["to_moon"])
    return d.normalized()


def main():
    os.makedirs(args.out, exist_ok=True)
    src = args.src
    J = json.load(open(os.path.join(src, "gorge_scene.json"), encoding="utf-8"))
    # ---- 1. the bytes
    rb = {}
    for f in sorted(os.listdir(src)):
        if f.lower().endswith(".fbx"):
            t = time.time()
            rb[f] = readback(os.path.join(src, f))
            log(f"read {f}: {len(rb[f]['geometries'])} geometries in {time.time() - t:.1f} s")
    # compare with what the export meant to write
    cmp_ = {}
    for f, r in rb.items():
        for nm, g in r["geometries"].items():
            st = J["objects"].get(nm)
            if not st:
                continue
            want = st["uv"]
            got = {u["name"]: u["range"] for u in g["uv"]}
            bad = []
            for k, v in want.items():
                if k not in got:
                    bad.append(f"{k} missing")
                    continue
                for c in range(2):
                    if abs(got[k][c][0] - v[c][0]) > 1e-3 * max(1, abs(v[c][0])) or abs(got[k][c][1] - v[c][1]) > 1e-3 * max(1, abs(v[c][1])):
                        bad.append(f"{k}[{c}] {got[k][c]} vs {v[c]}")
            if st.get("colour"):
                if not g["colour"]:
                    bad.append("colour missing")
                else:
                    gc = g["colour"][0]["range"]
                    for c in range(4):
                        if abs(gc[c][0] - st["colour"][c][0]) > 2e-3 or abs(gc[c][1] - st["colour"][c][1]) > 2e-3:
                            bad.append(f"colour[{c}] {gc[c]} vs {st['colour'][c]}")
            if g["polygons"] != st["tris"]:
                bad.append(f"tris {g['polygons']} vs {st['tris']}")
            bu, bw = np.array(g["bbox_unity_from_fbx"]), np.array(st["bbox_unity"])
            if np.abs(bu - bw).max() > 0.05:
                bad.append(f"bbox {bu.tolist()} vs {bw.tolist()}")
            cmp_[nm] = bad or "ok"
    rb["_compare_with_export"] = cmp_
    nbad = {k: v for k, v in cmp_.items() if v != "ok"}
    log("byte read-back vs export:", "all ok" if not nbad else nbad)
    # ---- 2. import
    clear()
    objs = []
    for f in ("gorge_rock.fbx", "gorge_ground.fbx", "gorge_far.fbx", "gorge_water.fbx", "gorge_lotus.fbx", "floor_collider.fbx"):
        p = os.path.join(src, f)
        if os.path.exists(p):
            t = time.time()
            new = import_fbx(p)
            objs += new
            log(f"imported {f}: {len(new)} objects in {time.time() - t:.1f} s")
    # Blender's importer: what it kept
    kept = {}
    for o in objs:
        kept[o.name] = {"uv": [u.name for u in o.data.uv_layers], "colour": [c.name for c in o.data.color_attributes],
                        "custom_normals": bool(getattr(o.data, "has_custom_normals", False))}
    rb["_blender_import"] = kept
    # ---- 3. the centre line on the floor
    fl = [o for o in objs if role(o.name) == "ground"]
    V, F, off = [], [], 0
    for o in fl:
        co = np.empty(len(o.data.vertices) * 3)
        o.data.vertices.foreach_get("co", co)
        V.append(co.reshape(-1, 3))
        F += [[off + i for i in p.vertices] for p in o.data.polygons]
        off += len(o.data.vertices)
    bvh = BVHTree.FromPolygons(np.vstack(V).tolist(), F)
    errs, miss = [], 0
    for p in J["route"]["samples"]:
        b = ub(p["pos"])
        h = bvh.ray_cast(Vector((b.x, b.y, 2000.0)), Vector((0, 0, -1)), 5000.0)
        if h[0] is None:
            miss += 1
            continue
        errs.append(h[0].z - p["ground_y"])
    errs = np.array(errs)
    rb["_centre_line_on_floor"] = {"samples": len(J["route"]["samples"]), "missed": miss,
                                   "mean_abs": round(float(np.abs(errs).mean()), 4), "max_abs": round(float(np.abs(errs).max()), 4)}
    log("centre line vs imported floor:", rb["_centre_line_on_floor"])
    with open(os.path.join(src, "_readback.json"), "w", encoding="utf-8") as fh:
        json.dump(rb, fh, indent=1)
    if args.no_render:
        return
    # ---- 4. instances from their Unity transforms
    inst_objs = []
    gen = os.path.join(REPO, "Assets", "Art", "Generated")
    for rec in J["scenery_instances"]:
        if rec.get("prefab"):
            cat = rec["prefab"].split("/")[3]
            me = asset_mesh(os.path.join(gen, cat, rec["asset"] + "_v1.fbx"))
            o = bpy.data.objects.new("inst", me)
            o.matrix_world = unity_to_blender_matrix(rec)
        else:
            me = bpy.data.meshes.get("unit_cube")
            if me is None:
                import bmesh
                bm = bmesh.new()
                bmesh.ops.create_cube(bm, size=1.0)
                for v in bm.verts:
                    v.co.z += 0.5
                me = bpy.data.meshes.new("unit_cube")
                bm.to_mesh(me)
                bm.free()
            o = bpy.data.objects.new("inst_box", me)
            o.location = ub(rec["pos"])
            o.scale = (rec["width_m"], rec["width_m"], rec["height_m"])
        bpy.context.scene.collection.objects.link(o)
        inst_objs.append(o)
    lot = J["lotus"]
    for key in ("leaves", "flowers", "reeds", "pads"):
        for rec in lot[key]:
            if not rec.get("fbx"):
                continue
            me = asset_mesh(os.path.join(gen, "plant", rec["fbx"] + ".fbx"))
            o = bpy.data.objects.new("lotus_inst", me)
            o.matrix_world = unity_to_blender_matrix(rec)
            bpy.context.scene.collection.objects.link(o)
            inst_objs.append(o)
    for nm, sh in J["shots"].items():
        for pk, pv in sh["props"].items():
            parts = pv["parts"] if pk == "boat" else [dict(pv, fbx=None)]
            for pr in parts:
                if pr.get("fbx"):
                    me = asset_mesh(os.path.join(gen, "prop", pr["fbx"] + ".fbx"))
                    o = bpy.data.objects.new(f"prop_{nm}", me)
                    o.matrix_world = unity_to_blender_matrix(pr)
                    o["shot"] = nm
                    bpy.context.scene.collection.objects.link(o)
                    inst_objs.append(o)
    log("instances placed from their Unity transforms:", len(inst_objs))
    allobjs = objs + inst_objs
    # ---- 5. render
    sc = bpy.context.scene
    eng = engine()
    log("engine", eng)
    sc.render.resolution_x = args.res
    sc.render.resolution_y = int(round(args.res / J["shots"]["pool"]["aspect"]))
    sc.render.image_settings.file_format = "PNG"
    sc.view_settings.view_transform = "Standard"
    try:
        sc.eevee.taa_render_samples = 16
    except Exception:
        pass
    w = bpy.data.worlds.new("w")
    w.use_nodes = True
    w.node_tree.nodes["Background"].inputs[0].default_value = (0.42, 0.48, 0.6, 1.0)
    w.node_tree.nodes["Background"].inputs[1].default_value = 0.6
    sc.world = w
    ld = bpy.data.lights.new("sun", "SUN")
    ld.energy = 3.2
    ld.angle = math.radians(1.0)
    lo = bpy.data.objects.new("sun", ld)
    sc.collection.objects.link(lo)

    def shoot(name, cam, mode, sun):
        set_mode(allobjs, mode)
        lo.rotation_euler = sun.to_track_quat("Z", "Y").to_euler()
        ld.energy = 3.2 if mode == "lit" else 0.0
        w.node_tree.nodes["Background"].inputs[1].default_value = 0.6 if mode == "lit" else 0.0
        sc.camera = cam
        sc.render.filepath = os.path.join(args.out, name + ".png")
        t = time.time()
        bpy.ops.render.render(write_still=True)
        log("rendered", name, f"{time.time() - t:.1f} s")

    for nm in ("pool", "shallows", "dry"):
        cam = camera_from(J["shots"][nm])
        for o in inst_objs:
            if "shot" in o:
                o.hide_render = o["shot"] != nm
        shoot(f"check_{nm}", cam, "lit", sun_at(J, J["shots"][nm]["t"]))
    for o in inst_objs:
        if "shot" in o:
            o.hide_render = o["shot"] != "overview"
    camo = camera_from(J["shots"]["overview"])
    sun0 = sun_at(J, 0.25)
    for mode in ("rgb", "a", "uv0", "uv1", "uv2", "uv3"):
        shoot(f"check_overview_{mode}", camo, mode, sun0)
    camd = camera_from(J["shots"]["dry"])
    for mode in ("uv2", "uv3", "rgb"):
        shoot(f"check_dry_{mode}", camd, mode, sun0)
    # ---- top views with the JSON overlaid
    Z = 420.0
    route = [ub(p["pos"]) for p in J["route"]["samples"]]
    line_mesh("ov_line", [(v.x, v.y) for v in route], 3.0, (1.0, 1.0, 1.0), Z)
    for nm_, (a, b) in J["route"]["stations"].items():
        for s in (a, b):
            p = min(J["route"]["samples"], key=lambda q: abs(q["s"] - s))
            c = ub(p["pos"])
            tg = ub(p["tangent"])
            nrm = Vector((-tg.y, tg.x, 0)).normalized() * (p["half_width"] + 10)
            line_mesh(f"ov_st_{nm_}_{s}", [(c.x - nrm.x, c.y - nrm.y), (c.x + nrm.x, c.y + nrm.y)], 3.0, (1.0, 0.1, 0.1), Z)
    gs = J["route"]["boat"]["grounds_on_line_s"]
    if gs is not None:
        p = min(J["route"]["samples"], key=lambda q: abs(q["s"] - gs))
        c = ub(p["pos"])
        quads_mesh("ov_ground", [(c.x, c.y)], 6.0, (1.0, 0.9, 0.0), Z + 1)
    line_mesh("ov_channel", [(ub(c["centre"]).x, ub(c["centre"]).y) for c in J["route"]["channel"]], 2.0, (0.2, 0.6, 1.0), Z + 0.5)
    quads_mesh("ov_inst", [(ub(r["pos"]).x, ub(r["pos"]).y) for r in J["scenery_instances"]], 1.0, (1.0, 0.55, 0.0), Z)
    quads_mesh("ov_lotus", [(ub(r["pos"]).x, ub(r["pos"]).y) for r in lot["leaves"] + lot["pads"]], 0.7, (0.2, 1.0, 0.3), Z)
    quads_mesh("ov_cams", [(ub(s["pos"]).x, ub(s["pos"]).y) for s in J["shots"].values()], 5.0, (1.0, 0.0, 1.0), Z + 1)
    cd = bpy.data.cameras.new("top")
    cd.type = "ORTHO"
    cd.clip_end = 5000.0
    ct = bpy.data.objects.new("top", cd)
    sc.collection.objects.link(ct)
    sc.render.resolution_x, sc.render.resolution_y = 900, 1800
    ct.location = (0.0, 410.0, 1500.0)
    ct.rotation_euler = (0.0, 0.0, 0.0)
    cd.ortho_scale = 1700.0
    shoot("check_top", ct, "lit", Vector((0.3, -0.4, 0.86)).normalized())
    sc.render.resolution_x, sc.render.resolution_y = 1000, 1200
    ct.location = (10.0, 300.0, 1500.0)
    cd.ortho_scale = 380.0
    shoot("check_top_shallows_dry", ct, "lit", Vector((0.3, -0.4, 0.86)).normalized())


main()
log("done")
