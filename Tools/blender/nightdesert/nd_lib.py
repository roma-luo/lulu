"""Shared by export_nightdesert.py and check_nightdesert_export.py (2026-11-25, Docs/NIGHTDESERT_UNITY_PLAN.md).

Nothing here changes a scene or a LOOK value. Tools/blender/ending/* and Tools/blender/gorge/* are read only: their
functions are loaded by load_defs() (a module's imports, its function / class definitions and its UPPERCASE literal
constants, executed in a fresh namespace) so that a script whose module level builds and renders a scene can be
borrowed from without running it.

Frames (all Unity-style, y up, metres):
  desert-local   Unity (x, y, z) = the ending's Blender (x, z, y); the lake's water at y 0
  gorge-local    the gorge export's own frame (Docs/GORGE_UNITY.md section 0)
  gorge-local = RotY(yaw) . desert-local + t      (anchor in nightdesert_scene.json; Unity's yaw: +z turns to +x)
"""
import ast
import json
import math
import os
import sys

import numpy as np

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))                      # .../04_script/lulu
ENDING = os.path.join(REPO, "Tools", "blender", "ending")
GORGE_TOOLS = os.path.join(REPO, "Tools", "blender", "gorge")
GORGE_EXPORT = os.path.abspath(os.path.join(REPO, "..", "blender_gorge", "unity_export"))
GORGE_ART = os.path.join(REPO, "Assets", "Art", "Gorge")
GORGE_RES_JSON = os.path.join(REPO, "Assets", "Lulu", "Resources", "Gorge", "gorge_scene.json")
OUT_ART = os.path.join(REPO, "Assets", "Art", "NightDesert")
OUT_JSON = os.path.join(REPO, "Assets", "Lulu", "Resources", "NightDesert", "nightdesert_scene.json")
OUT_LOGS = os.path.join(REPO, "Logs", "previews", "nightdesert")
SEAM_GORGE_Z = 680.84          # gorge-local z where the gorge's floor rows 06 | 07 meet (gorge_scene.json objects)


_SIMPLE = (ast.Expression, ast.Constant, ast.Tuple, ast.List, ast.Dict, ast.BinOp, ast.UnaryOp, ast.operator, ast.unaryop,
           ast.Load)


def _plain(value):
    """a literal, or arithmetic on literals (ASPECT = 735 / 441)"""
    try:
        ast.literal_eval(value)
        return True
    except Exception:
        return all(isinstance(n, _SIMPLE) for n in ast.walk(ast.Expression(body=value)))


def load_defs(path, names=None, literals=True, ns=None):
    """Execute only a module's imports, its def / class statements (all, or those in `names`) and (literals=True) its
    UPPERCASE single-name assignments whose value is a plain literal. Returns the namespace."""
    with open(path, encoding="utf-8") as f:
        tree = ast.parse(f.read(), path)
    body = []
    for nd in tree.body:
        if isinstance(nd, (ast.Import, ast.ImportFrom)):
            body.append(nd)
        elif isinstance(nd, (ast.FunctionDef, ast.ClassDef)):
            if names is None or nd.name in names:
                body.append(nd)
        elif literals and isinstance(nd, ast.Assign) and len(nd.targets) == 1 and isinstance(nd.targets[0], ast.Name) \
                and nd.targets[0].id.isupper():
            if _plain(nd.value):
                body.append(nd)
    mod = ast.Module(body=body, type_ignores=[])
    ns = {} if ns is None else ns
    ns.setdefault("__name__", "borrowed_" + os.path.splitext(os.path.basename(path))[0])
    ns.setdefault("__file__", path)
    exec(compile(mod, path, "exec"), ns)
    return ns


def literals(path):
    """Every UPPERCASE plain literal at a module's top level (read, not run)."""
    with open(path, encoding="utf-8") as f:
        tree = ast.parse(f.read(), path)
    out = {}
    for nd in tree.body:
        if isinstance(nd, ast.Assign) and len(nd.targets) == 1 and isinstance(nd.targets[0], ast.Name) and nd.targets[0].id.isupper():
            try:
                out[nd.targets[0].id] = ast.literal_eval(nd.value)
            except Exception:
                pass
    return out


def sstep(a, b, x):
    t = np.clip((np.asarray(x, float) - a) / (b - a), 0.0, 1.0)
    return t * t * (3.0 - 2.0 * t)


def rot_y(yaw_deg, x, z):
    """Unity's rotation about y by yaw (Quaternion.Euler(0, yaw, 0)): +z turns towards +x."""
    c, s = math.cos(math.radians(yaw_deg)), math.sin(math.radians(yaw_deg))
    return c * x + s * z, -s * x + c * z


class Anchor:
    """gorge-local = RotY(yaw) . desert-local + t"""

    def __init__(self, yaw, t):
        self.yaw = float(yaw)
        self.t = np.asarray(t, float)

    def d2g(self, x, y, z):
        gx, gz = rot_y(self.yaw, np.asarray(x, float), np.asarray(z, float))
        return gx + self.t[0], np.asarray(y, float) + self.t[1], gz + self.t[2]

    def g2d(self, x, y, z):
        dx, dz = rot_y(-self.yaw, np.asarray(x, float) - self.t[0], np.asarray(z, float) - self.t[2])
        return dx, np.asarray(y, float) - self.t[1], dz

    def dir_d2g(self, v):
        gx, gz = rot_y(self.yaw, v[0], v[2])
        return np.array([gx, v[1], gz])


def gorge_json():
    for p in (os.path.join(GORGE_EXPORT, "gorge_scene.json"), GORGE_RES_JSON):
        if os.path.exists(p):
            with open(p, encoding="utf-8") as f:
                return json.load(f), p
    raise SystemExit("[nd] no gorge_scene.json")


def gorge_ground_fbx():
    for p in (os.path.join(GORGE_EXPORT, "gorge_ground.fbx"), os.path.join(GORGE_ART, "gorge_ground.fbx")):
        if os.path.exists(p):
            return p
    raise SystemExit("[nd] no gorge_ground.fbx")


def fbx_reader():
    """fbx_nodes / kid / kids from check_gorge_export.py (its module level parses arguments: not imported)."""
    return load_defs(os.path.join(GORGE_TOOLS, "check_gorge_export.py"), names={"fbx_nodes", "kid", "kids"}, literals=False)


def fbx_geometries(path, prefixes=None):
    """{name: (verts Unity (N, 3), tris (T, 3))} straight from the FBX bytes. Unity's importer negates x (UnitScale 100 = m)."""
    R = fbx_reader()
    nodes, _ = R["fbx_nodes"](path)
    objs = next(n for n in nodes if n[0] == "Objects")
    out = {}
    for g in R["kids"](objs, "Geometry"):
        nm = g[1][1].split("\x00")[0]
        if prefixes and not nm.startswith(tuple(prefixes)):
            continue
        V = np.array(R["kid"](g, "Vertices")[1][0], float).reshape(-1, 3)
        V[:, 0] *= -1.0
        pvi = np.array(R["kid"](g, "PolygonVertexIndex")[1][0], np.int64)
        ends = pvi < 0
        vidx = np.where(ends, ~pvi, pvi)
        if len(pvi) != 3 * int(ends.sum()):
            raise SystemExit(f"[nd] {nm}: not all triangles")
        out[nm] = (V, vidx.reshape(-1, 3))
    return out


def bvh_of(geoms):
    from mathutils.bvhtree import BVHTree
    vs, ts, off = [], [], 0
    for V, T in geoms.values():
        vs.append(V)
        ts.append(T + off)
        off += len(V)
    V = np.vstack(vs)
    T = np.vstack(ts)
    return BVHTree.FromPolygons(V.tolist(), T.tolist(), all_triangles=True), len(T)


def ray_down(bvh, x, z, top=3000.0):
    from mathutils import Vector
    hit = bvh.ray_cast(Vector((float(x), top, float(z))), Vector((0.0, -1.0, 0.0)), 2 * top)
    return None if hit[0] is None else float(hit[0][1])


def bilinear(H, xs, ys, X, Y):
    """H[iy, ix] on a tensor grid (xs, ys ascending) at points (X, Y)."""
    X = np.asarray(X, float)
    Y = np.asarray(Y, float)
    ix = np.clip(np.searchsorted(xs, X) - 1, 0, len(xs) - 2)
    iy = np.clip(np.searchsorted(ys, Y) - 1, 0, len(ys) - 2)
    tx = np.clip((X - xs[ix]) / (xs[ix + 1] - xs[ix]), 0.0, 1.0)
    ty = np.clip((Y - ys[iy]) / (ys[iy + 1] - ys[iy]), 0.0, 1.0)
    return (H[iy, ix] * (1 - tx) * (1 - ty) + H[iy, ix + 1] * tx * (1 - ty) +
            H[iy + 1, ix] * (1 - tx) * ty + H[iy + 1, ix + 1] * tx * ty)


def save_png(path, rgb):
    """rgb: (H, W, 3) 0..1, row 0 = bottom. Written through a Blender image (8 bit)."""
    import bpy
    h, w = rgb.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=False)
    px = np.ones((h, w, 4), np.float32)
    px[..., :3] = np.clip(rgb, 0.0, 1.0)
    img.pixels.foreach_set(px.ravel())
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()
    bpy.data.images.remove(img)


def save_exr(path, arr, half=True):
    """arr: (N, N, 4) float, row 0 = bottom (= the smallest z). EXR (16-bit half by default) through a Blender image."""
    import bpy
    h, w = arr.shape[:2]
    img = bpy.data.images.new(os.path.basename(path), w, h, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    img.pixels.foreach_set(np.asarray(arr, np.float32).ravel())
    # Image.save() writes 32-bit uncompressed; save_render honours depth and codec. The data is Non-Color, so the
    # colour management on the way out is an identity (checked by reading the file back)
    sc = bpy.context.scene
    ims = sc.render.image_settings
    ims.file_format = "OPEN_EXR"
    ims.color_mode = "RGBA"
    ims.color_depth = "16" if half else "32"
    ims.exr_codec = "ZIP"
    try:
        ims.color_management = "FOLLOW_SCENE"
    except Exception:
        pass
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = 0.0
    sc.view_settings.gamma = 1.0
    img.save_render(path, scene=sc)
    bpy.data.images.remove(img)


def load_exr(path):
    import bpy
    img = bpy.data.images.load(path, check_existing=False)
    img.colorspace_settings.name = "Non-Color"
    w, h = img.size
    px = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(px)
    bpy.data.images.remove(img)
    return px.reshape(h, w, 4)


def draw_line(img, pts, colour, width=1):
    """pts: (K, 2) pixel coords (col, row); straight segments drawn into img (H, W, 3) in place."""
    h, w = img.shape[:2]
    for (x0, y0), (x1, y1) in zip(pts[:-1], pts[1:]):
        n = int(max(abs(x1 - x0), abs(y1 - y0)) + 1)
        for k in range(n + 1):
            t = k / max(n, 1)
            cx, cy = int(round(x0 + (x1 - x0) * t)), int(round(y0 + (y1 - y0) * t))
            for dx in range(-(width // 2), width // 2 + 1):
                for dy in range(-(width // 2), width // 2 + 1):
                    if 0 <= cx + dx < w and 0 <= cy + dy < h:
                        img[cy + dy, cx + dx] = colour
