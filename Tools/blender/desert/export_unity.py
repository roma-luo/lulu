"""The alpine meadow (chapter 1) as a package for Unity: meshes, textures, data. Called from scene_alpine.py:

    bash Tools/cli/blender.sh --python Tools/blender/desert/scene_alpine.py -- --no-render --set PLANTS=0
         --set MOUNTAIN_LOD=model --set MODEL.bake=0 --export-unity "<abs folder>" --export-step static,plants,masks,json,tex
    (dawn bake: add --set BL_TIME=dawn --export-step bake_dawn; day bake: --export-step bake_day)

Coordinates: every file is in Unity's frame: Unity (x, y, z) = Blender (x, z, y) (Blender +Y, the way down the valley,
is Unity +Z; Blender up +Z is Unity +Y). The meshes are turned 180 deg about Blender Z before a standard FBX export
(axis_forward -Z, axis_up Y, bake_space_transform, FBX_SCALE_ALL); Unity's importer flips X, so the two cancel to the
mapping above with no rotation on the imported objects. The format is written up in <out>/FORMAT.md.
Nothing here changes the scene's LOOK values or any render: it only reads the built scene (and, for the bakes, makes
its own bake materials and temporary objects).
"""
import json
import math
import os
import shutil
import struct
import time
import zlib

import bpy
import numpy as np
from mathutils import Matrix, Vector

T0 = time.time()
R180 = Matrix.Rotation(math.pi, 4, "Z")


def log(*a):
    print(f"[export {time.time() - T0:6.1f}s]", *a, flush=True)


# ---------------------------------------------------------------- helpers
def U(v):
    """a Blender point / direction -> Unity [x, y, z]"""
    return [round(float(v[0]), 4), round(float(v[2]), 4), round(float(v[1]), 4)]


def srgb_to_lin(c):
    return [round(x / 12.92 if x <= 0.04045 else ((x + 0.055) / 1.055) ** 2.4, 5) for x in c]


def lin_to_srgb(c):
    return [round(12.92 * x if x <= 0.0031308 else 1.055 * x ** (1 / 2.4) - 0.055, 5) for x in c]


def col_s(c):
    """a colour given 'as on screen' (sRGB) in the scripts"""
    c = [float(x) for x in c[:3]]
    return dict(srgb=[round(x, 5) for x in c], linear=srgb_to_lin(c))


def col_l(c):
    """a colour that Blender uses as a linear value (light colours)"""
    c = [float(x) for x in c[:3]]
    return dict(linear=[round(x, 5) for x in c], srgb=lin_to_srgb(c))


def write_png(path, arr):
    """arr: uint8 or uint16, (h, w) or (h, w, c), row 0 = the TOP row of the image"""
    h, w = arr.shape[:2]
    c = 1 if arr.ndim == 2 else arr.shape[2]
    depth = 16 if arr.dtype == np.uint16 else 8
    ctype = {1: 0, 2: 4, 3: 2, 4: 6}[c]
    a = arr.reshape(h, w * c)
    if depth == 16:
        a = a.astype(">u2")
    raw = b"".join(b"\x00" + a[i].tobytes() for i in range(h))

    def chunk(t, d):
        return struct.pack(">I", len(d)) + t + d + struct.pack(">I", zlib.crc32(t + d) & 0xFFFFFFFF)

    with open(path, "wb") as fh:
        fh.write(b"\x89PNG\r\n\x1a\n" + chunk(b"IHDR", struct.pack(">IIBBBBB", w, h, depth, ctype, 0, 0, 0))
                 + chunk(b"IDAT", zlib.compress(raw, 6)) + chunk(b"IEND", b""))


def tris(ob):
    return sum(len(p.vertices) - 2 for p in ob.data.polygons)


def export_coll(G):
    c = bpy.data.collections.get("EXPORT_UNITY")
    if c is None:
        c = bpy.data.collections.new("EXPORT_UNITY")
        G["scene"].collection.children.link(c)
    return c


def new_obj(name, me, coll):
    """an object called exactly `name` (an existing one of that name is renamed out of the way)"""
    old = bpy.data.objects.get(name)
    if old is not None:
        old.name = name + "_src"
    o = bpy.data.objects.new(name, me)
    coll.objects.link(o)
    return o


def copy_world(name, ob, coll, mat_name=None):
    """a copy of ob's mesh in world space, turned for Unity (R180), origin at the world origin"""
    me = ob.data.copy()
    me.name = name
    me.transform(R180 @ ob.matrix_world)
    for ca in list(me.color_attributes):
        me.color_attributes.remove(ca)
    me.materials.clear()
    m = bpy.data.materials.get(mat_name or name) or bpy.data.materials.new(mat_name or name)
    me.materials.append(m)
    return new_obj(name, me, coll)


def fbx(path, objs):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for o in objs:
        o.hide_set(False)
        o.select_set(True)
    bpy.context.view_layer.objects.active = objs[0]
    bpy.ops.export_scene.fbx(filepath=path, use_selection=True, object_types={"MESH"}, axis_forward="-Z",
                             axis_up="Y", apply_scale_options="FBX_SCALE_ALL", bake_space_transform=True,
                             use_mesh_modifiers=True, mesh_smooth_type="FACE", add_leaf_bones=False, bake_anim=False,
                             colors_type="LINEAR", path_mode="STRIP", embed_textures=False)
    log("fbx ->", path, len(objs), "objects,", sum(tris(o) for o in objs), "tris")


# ---------------------------------------------------------------- the floor: which faces, the collider
def floor_edge(G, x, y):
    """m outside the walkable corridor (<= 0 inside): |d| - FLOOR_HALF(s) along the smoothed axis"""
    s_ax, d_ax = G["project"](x, y, G["APTS"], G["ATAN"], G["AS"])
    half = G["tab"](G["FLOOR_HALF"], np.clip(s_ax / G["AXIS_L"], 0, 1))
    return np.abs(d_ax) - half, s_ax


def mesh_faces_keep(ob, keep):
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    bm.faces.ensure_lookup_table()
    dead = [f for f in bm.faces if not keep[f.index]]
    bmesh.ops.delete(bm, geom=dead, context="FACES")
    bm.to_mesh(ob.data)
    bm.free()


def face_centres(ob):
    me = ob.data
    n = len(me.polygons)
    c = np.empty(n * 3, np.float32)
    me.polygons.foreach_get("center", c)
    return c.reshape(-1, 3)


# ---------------------------------------------------------------- step 1: static meshes
def step_static(G, out, info):
    import bake_far as BF
    import model_bake as MB
    coll = export_coll(G)
    objs = []
    wall_set = set(G["WALL_INFO"].get("pieces", []))
    pieces = []
    for o in G["MODEL_PIECES"]:
        nm = o.name[len("mtn_"):]
        c = copy_world(nm, o, coll)
        objs.append(c)
        pieces.append(dict(name=nm, kind=o.get("piece_kind", ""), tris=tris(c),
                           tex_px=int(G["MODEL"]["budget"].get(o.get("piece_kind", "range"), (0, 2048))[1]),
                           rock=nm in wall_set))
    # the walkable floor (the near terrain without the mountain owners' faces and its steep cliffs)
    ob_near = G["ob_near"]
    fl = copy_world("floor_src", ob_near, coll)
    n0 = tris(fl)
    # the collider first (from the full-detail floor): the corridor plus 20 m
    col = copy_world("floor_collider", ob_near, coll)
    cc = face_centres(col)
    edge, _ = floor_edge(G, cc[:, 0] * -1.0, cc[:, 1] * -1.0)      # (the copies are turned 180 deg: undo for the lookup)
    mesh_faces_keep(col, edge < 20.0)
    c0 = tris(col)
    BF.decimate(col, 20000)
    log("collider", c0, "->", tris(col), "tris")
    BF.decimate(fl, 60000)
    fl.name = "floor"
    fl.data.name = "floor"
    MB.unwrap_top_square(fl)
    objs.append(fl)
    log("floor", n0, "->", tris(fl), "tris")
    # the tower
    t = copy_world("tower", G["ob_t"], coll)
    objs.append(t)
    fbx(os.path.join(out, "alpine_static.fbx"), objs)
    fbx(os.path.join(out, "floor_collider.fbx"), [col])
    # where the floor's top-down UV maps to (Unity x, z)
    co = np.array([v.co[:] for v in fl.data.vertices])
    info["floor_uv"] = dict(note="floor UV0 = top-down: see FORMAT.md", tris=tris(fl))
    info["pieces"] = pieces + [dict(name="floor", kind="floor", tris=tris(fl), tex_px=4096, rock=True),
                               dict(name="tower", kind="tower", tris=tris(t), tex_px=0, rock=False)]
    info["collider_tris"] = tris(col)
    return objs


# ---------------------------------------------------------------- step 1: plant prototypes
def step_plants(G, out, info):
    coll = export_coll(G)
    objs, rows = [], []
    names = {}
    for i, f in enumerate(G["BL_FLOWERS"]):
        names[f"p{i}_{f[0]}"] = f"flower_{f[0]}"
    for i in range(len(G["BL_TUFTS"])):
        names[f"g{i}"] = f"grass_tuft_{i + 1}"
    src = list(G["BL_FL_COLL"].objects) + list(G["BL_GR_COLL"].objects)
    for o in src:
        nm = names.get(o.name, o.name)
        me = o.data.copy()
        me.name = nm
        me.transform(R180)
        n = len(me.vertices)

        def attr(a):
            if a in me.attributes and me.attributes[a].domain == "POINT" and me.attributes[a].data_type == "FLOAT":
                v = np.empty(n, np.float32)
                me.attributes[a].data.foreach_get("value", v)
                return v
            return np.zeros(n, np.float32)
        colr = np.stack([attr("rimside"), attr("var"), attr("rnd"), np.ones(n, np.float32)], -1)
        for ca in list(me.color_attributes):
            me.color_attributes.remove(ca)
        ca = me.color_attributes.new("Col", "FLOAT_COLOR", "POINT")
        ca.data.foreach_set("color", colr.ravel())
        me.color_attributes.active_color = ca
        ob = new_obj(nm, me, coll)
        objs.append(ob)
        bb = np.array([v.co[:] for v in me.vertices])
        rows.append(dict(name=nm, tris=tris(ob), materials=[m.name for m in me.materials],
                         height=round(float(bb[:, 2].max()), 3), foot=round(float(bb[:, 2].min()), 3)))
    for key, nm in (("boulder", "boulder"), ("stones", "stones")):
        ph = G["PH"].get(key)
        if ph is None:
            continue
        for k, o in enumerate([o for o in ph.objects if o.type == "MESH"]):
            name = nm if k == 0 else f"{nm}_{k}"
            me = o.data.copy()
            me.name = name
            me.transform(R180)
            for ca in list(me.color_attributes):
                me.color_attributes.remove(ca)
            ob = new_obj(name, me, coll)
            objs.append(ob)
            bb = np.array([v.co[:] for v in me.vertices])
            rows.append(dict(name=name, tris=tris(ob), materials=[m.name for m in me.materials],
                             height=round(float(bb[:, 2].max()), 3), foot=round(float(bb[:, 2].min()), 3),
                             size_xy=[round(float(bb[:, 0].max() - bb[:, 0].min()), 3),
                                      round(float(bb[:, 1].max() - bb[:, 1].min()), 3)]))
    fbx(os.path.join(out, "plants.fbx"), objs)
    info["plants"] = rows


# ---------------------------------------------------------------- step 1: masks and height over the floor
def step_masks(G, out, info, res=1024):
    ob = G["ob_near"]
    co = np.array([v.co[:] for v in ob.data.vertices]) if len(ob.data.vertices) else np.zeros((1, 3))
    lo, hi = co.min(0), co.max(0)
    x0, x1, y0, y1 = float(lo[0]), float(hi[0]), float(lo[1]), float(hi[1])
    xs = x0 + (np.arange(res) + 0.5) / res * (x1 - x0)
    ys = y1 - (np.arange(res) + 0.5) / res * (y1 - y0)          # row 0 = the far (+y) edge = the top of the image
    X, Y = np.meshgrid(xs, ys)
    px, py = X.ravel(), Y.ravel()
    P = dict(G["BL_SCATTER"])
    fbm, sm = G["fbm"], G["smoothstep"]
    keep = G["MTN_ON"]
    out_r = np.zeros(len(px), np.float32)
    out_g = np.zeros_like(out_r)
    out_b = np.zeros_like(out_r)
    out_a = np.zeros_like(out_r)
    out_h = np.zeros(len(px), np.float64)
    e = 0.8
    step = 131072
    for a in range(0, len(px), step):
        X_, Y_ = px[a:a + step], py[a:a + step]
        G["MTN_ON"] = 0         # the plants' masks are read on the ground without the mountains' detail (as _masks)
        h0 = G["height"](X_, Y_)
        sl = np.hypot(G["height"](X_ + e, Y_) - G["height"](X_ - e, Y_), G["height"](X_, Y_ + e) - G["height"](X_, Y_ - e)) / (2 * e)
        gm = G["ground_masks"](X_, Y_, h0, sl)
        G["MTN_ON"] = keep
        out_h[a:a + step] = G["height"](X_, Y_) if keep else h0
        out_r[a:a + step] = np.clip(gm["flower"], 0, 1)
        out_g[a:a + step] = sm(0.35, 0.6, fbm(X_ / P["grass_patch"][0], Y_ / P["grass_patch"][0], 2, G["SEED"] + 500))
        out_b[a:a + step] = sm(0.3, 0.7, fbm(X_ / P["grass_tall"][0], Y_ / P["grass_tall"][0], 2, G["SEED"] + 501))
        ok = (1 - sm(0.7, 0.8, sl)) * (1 - sm(0.15, 0.2, gm["cliff"])) * (1 - sm(0.45, 0.5, gm["rock"])) * (1 - sm(0.25, 0.3, gm["snow"]))
        out_a[a:a + step] = ok
        log("masks", a + len(X_), "/", len(px))
    G["MTN_ON"] = keep
    rgba = np.stack([out_r, out_g, out_b, out_a], -1).reshape(res, res, 4)
    write_png(os.path.join(out, "floor_masks.png"), (np.clip(rgba, 0, 1) * 65535 + 0.5).astype(np.uint16))
    hmin, hmax = float(out_h.min()), float(out_h.max())
    hn = (out_h - hmin) / max(hmax - hmin, 1e-6)
    write_png(os.path.join(out, "floor_height.png"), (hn.reshape(res, res) * 65535 + 0.5).astype(np.uint16))
    info["masks_bounds"] = dict(
        x_min=round(x0, 3), x_max=round(x1, 3), z_min=round(y0, 3), z_max=round(y1, 3), res=res,
        uv="u = (x - x_min) / (x_max - x_min), v = (z - z_min) / (z_max - z_min) (Unity texture v: 0 = bottom row)",
        texel_m=round((x1 - x0) / res, 3))
    info["height_map"] = dict(file="floor_height.png", bits=16, y_min=round(hmin, 3), y_max=round(hmax, 3),
                              decode="y = y_min + (value / 65535) * (y_max - y_min)", mountain_detail=bool(keep))
    log("masks and height ->", out, f"{res}px", f"height {hmin:.1f}..{hmax:.1f}")


# ---------------------------------------------------------------- step 1: textures (copies; the rock ones baked later)
def step_tex(G, out, info):
    td = os.path.join(out, "tex")
    os.makedirs(td, exist_ok=True)
    src = os.path.join(G["MODEL"]["dir"], "tex")
    dsrc = os.path.join(G["MODEL"]["dir"], G["DAWN_PAINT"]["tex"])
    n = 0
    for o in G["MODEL_PIECES"]:
        nm = o.name[len("mtn_"):]
        p = os.path.join(src, nm + ".png")
        if os.path.exists(p):
            shutil.copyfile(p, os.path.join(td, nm + "_day.png"))
            n += 1
        dp, cp = os.path.join(dsrc, nm + ".png"), os.path.join(dsrc, nm + "_cov.png")
        if os.path.exists(dp) and os.path.exists(cp):
            shutil.copyfile(dp, os.path.join(td, nm + "_dawnpaint.png"))
            shutil.copyfile(cp, os.path.join(td, nm + "_dawncov.png"))
    # the floor: a flat placeholder until the bake (the meadow's ground colour)
    g = np.array(G["K"].BLADE["ground"]) * 255
    write_png(os.path.join(td, "floor_day.png"), np.tile(g.astype(np.uint8), (16, 16, 1)))
    # the sky plate (the painted sky and clouds, view s) and its projector
    sky = os.path.join(G["MATTE"]["tex"], "sky_s.png")
    if os.path.exists(sky):
        shutil.copyfile(sky, os.path.join(out, "sky_plate.png"))
    log("textures copied:", n)


# ---------------------------------------------------------------- step 1: the scene data (JSON)
def step_json(G, out, info):
    D = {}
    D["convention"] = dict(
        coords="Unity world: x right (east), y up, z forward (down the valley, toward the tower). Unity (x,y,z) = Blender (x,z,y). Metres.",
        angles="degrees", colours="each colour given as {srgb, linear}; linear = what a URP shader in Linear colour space computes with",
        euler="Unity order (x = pitch, + looks down; y = yaw from +z toward +x; z = roll); for reference only, use forward/up")
    # ---- the route
    L = float(G["ROUTE_L"])
    ss = np.append(np.arange(0.0, L, 2.0), L)
    pts = []
    xs = np.array([G["route_point"](s)[0].x for s in ss])
    ys = np.array([G["route_point"](s)[0].y for s in ss])
    zs = G["height"](xs, ys)
    s_ax, _ = G["project"](xs, ys, G["APTS"], G["ATAN"], G["AS"])
    half = G["tab"](G["FLOOR_HALF"], np.clip(s_ax / G["AXIS_L"], 0, 1))
    for i, s in enumerate(ss):
        t = G["route_point"](s)[1]
        pts.append(dict(s=round(float(s), 2), p=U((xs[i], ys[i], zs[i])), tangent=U((t.x, t.y, 0.0)),
                        half_width=round(float(half[i]), 2)))
    sec = G["SECTIONS"]
    D["route"] = dict(length=round(L, 3), step=2.0, points=pts,
                      sections=dict(meadow=[0.0, round(sec[0] * L, 2)], flowers=[round(sec[0] * L, 2), round(sec[1] * L, 2)],
                                    ridge=[round(sec[1] * L, 2), round(L, 2)], shares=list(sec)),
                      half_width_note="FLOOR_HALF: walkable half width (m) on each side of the smoothed axis (not the route itself)",
                      floor_half_table=[list(r) for r in G["FLOOR_HALF"]],
                      tip=U((G["TIP"].x, G["TIP"].y, G["ground_z"](G["TIP"].x, G["TIP"].y))))
    # ---- the shots
    shots = {}
    for nm in ("start", "follow", "ridge", "edge", "vista", "flowers", "turn_side", "turn_back", "overview"):
        if nm not in G["SHOTS"]:
            continue
        s = G["SHOTS"][nm]
        pos, fwd, right, up, lens = s["cam"]
        f, u = U(fwd), U(up)
        vfov = 2 * math.degrees(math.atan(18.0 * 9.0 / 16.0 / lens))
        yaw = math.degrees(math.atan2(f[0], f[2]))
        pitch = -math.degrees(math.asin(max(-1.0, min(1.0, f[1]))))
        lyaw = math.degrees(math.atan2(fwd.x, fwd.y)) + s.get("lulu_face", 0.0)
        shots[nm] = dict(position=U(pos), forward=f, up=u, euler=[round(pitch, 3), round(yaw, 3), 0.0],
                         lens_mm=lens, vertical_fov=round(vfov, 4), horizontal_fov=round(2 * math.degrees(math.atan(18.0 / lens)), 4),
                         lulu=dict(position=U(s["lulu"]), yaw=round(lyaw, 3),
                                   forward=[round(math.sin(math.radians(lyaw)), 5), 0.0, round(math.cos(math.radians(lyaw)), 5)]))
    D["shots"] = dict(fov_formula="sensor 36 mm wide (horizontal fit), 16:9: vertical_fov = 2*atan((18*9/16)/lens_mm) deg (Unity Camera.fieldOfView)",
                      aspect=16 / 9, cams=shots, source=dict(BL_CAMS=_jsonable(G["BL_CAMS"]), BL_TURN=_jsonable(G["BL_TURN"])))
    # ---- the sun
    def to_sun(az, el):
        a, e = math.radians(az), math.radians(el)
        return U((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e)))
    S, DW = G["BL_SUN"], G["BL_DAWN"]
    D["sun"] = dict(
        note="direction = unit vector FROM the ground TO the sun (Unity). A Unity directional light's forward = -direction. strength = Blender sun W/m2 (view transform Standard, exposure below)",
        day=dict(direction=to_sun(S["az"], S["el"]), az=S["az"], el=S["el"], colour=col_l(S["colour"]),
                 strength=S["strength"] if G["BL_TIME"] != "dawn" else 3.2, angle_deg=S["angle"] if G["BL_TIME"] != "dawn" else 4.0, exposure=0.0),
        dawn=dict(direction=to_sun(S["az"], S["el"]), colour=col_l(DW["sun_col"]), strength=DW["sun"],
                  angle_deg=DW.get("sun_angle", S["angle"]), exposure=DW["exposure"],
                  note="dawn keeps the day's direction; the wide angle (40 deg) = soft shading without hard shadows"),
        view_transform=G["scene"].view_settings.view_transform)
    # ---- the sky
    def sky_block(Sk):
        o = {}
        for k, v in Sk.items():
            if isinstance(v, (tuple, list)) and len(v) == 3 and k not in ("",):
                o[k] = col_s(v)
            else:
                o[k] = v
        return o
    day_sky = dict(horizon=(0.95, 0.94, 0.88), mid=(0.74, 0.85, 0.95), zenith=(0.42, 0.62, 0.90), mid_el=0.22, top_el=0.8,
                   sun_glow=(1.0, 0.97, 0.88), sun_glow_amt=0.45, sun_glow_w=0.5, show=1.0,
                   light_low=(0.30, 0.34, 0.24), light_top=(0.60, 0.76, 0.90), light=0.55,
                   back=3.0, back_col=(0.78, 0.90, 0.50), back_el=0.35) if G["BL_TIME"] == "dawn" else dict(G["BL_SKY"])
    dawn_sky = dict(day_sky)
    dawn_sky.update(DW["sky"])
    cv = os.path.join(G["MATTE"]["src"], "canvas_s.json")
    plate = None
    if os.path.exists(cv):
        with open(cv, encoding="utf-8") as fh:
            v = json.load(fh)
        plate = dict(file="sky_plate.png", pos=U(v["pos"]), forward=U(v["fwd"]), right=U(v["right"]), up=U(v["up"]),
                     lens=v["lens"], sensor=v["sensor"], res=v["res"], fade_w=G["MATTE"]["sky_fade"],
                     formula="d = normalize(view dir); z=dot(d,forward); x=dot(d,right); y=dot(d,up); k=lens/sensor; A=res[0]/res[1]; "
                             "u = 0.5 + x/max(z,1e-4)*k; v = 0.5 + y/max(z,1e-4)*k*A; fade = smooth(u,0,w)*smooth(1-u,0,w)*smooth(v,0,w)*smooth(1-v,0,w)*(z>0) * plate.alpha; "
                             "sky = lerp(procedural_sky, plate.rgb, fade)  (w = fade_w; plate = straight alpha, sRGB)")
    D["sky"] = dict(day=sky_block(day_sky), dawn=sky_block(dawn_sky), plate=plate,
                    dawn_camera_grade=dict(sky_desat=DW["sky_desat"], sky_tint=col_s(DW["sky_tint"]),
                                           formula="at dawn the plate/sky the camera sees: c = lerp(c, lum(c), sky_desat) * lin(sky_tint)"),
                    formula=_SKY_FORMULA)
    # ---- the air (day)
    K = G["K"]
    D["air"] = dict(AIR=_jsonable(_air_day(K, G)), HAZE=_jsonable(_haze_day(K, G)), BL_AIR=_jsonable(G["BL_AIR"]),
                    BL_AIR_note="BL_AIR is the old compositor air; in the Cycles line its strength is 0 (FOG_MAX = 0): not used",
                    who=dict(rock_walls="AIR only (WALL air=1, haze=0)", floor_ground="AIR + HAZE", plants="HAZE only",
                             painted_pieces="none (the air is painted into their texture)", tower="AIR x 0.35 (+HAZE)"),
                    formula=_AIR_FORMULA)
    # ---- dawn
    D["dawn"] = dict(params=_jsonable(DW), colours={k: col_s(v) for k, v in DW.items() if isinstance(v, (tuple, list)) and len(v) == 3 and k not in ("peak_z", "warm_dir", "warm_face", "shade_d", "shade_out", "mist_d", "mist_z", "fog_d", "fog_z")},
                     warm_dir=U((math.sin(math.radians(DW["warm_dir"][0])) * math.cos(math.radians(DW["warm_dir"][1])),
                                 math.cos(math.radians(DW["warm_dir"][0])) * math.cos(math.radians(DW["warm_dir"][1])),
                                 math.sin(math.radians(DW["warm_dir"][1])))),
                     air_at_dawn=dict(near=DW["air_near"], far=K.AIR["far"], max=DW["air_max"], colour=col_s(DW["air_col"]),
                                      note="AIR's warm and cool both = air_col; its emission colour also goes through the grade"),
                     dawn_painted_pieces=sorted(_dawn_pieces(G)),
                     grade_formula=_GRADE_FORMULA, surface_formula=_SURFACE_FORMULA, painted_formula=_PAINTED_FORMULA)
    # ---- clouds, tower
    CS = G["CLOUD_SEA"]
    D["cloud_sea"] = dict(z_param=CS["z"], top_y_approx=CS["z"] - G["BL_SEA"]["drop"] + sum(o[2] for o in G["BL_SEA"]["octaves"]),
                          base_y=CS["z"] - G["BL_SEA"]["drop"], meshes=["sea_near", "sea_far"],
                          note="the cloud sea is the pieces sea_near / sea_far (painted texture, emission-like). Cumulus: hidden from the camera in the model scene (they are in sky_plate.png); not exported",
                          params=_jsonable(CS), BL_SEA=_jsonable(G["BL_SEA"]), BL_CLOUD=_jsonable(G["BL_CLOUD"]))
    T = G["TOWER"]
    D["tower"] = dict(position_base=U(G["ob_t"].location), top_y=T["top"], radius=T["radius"], mesh="tower",
                      colour_lit=col_s((0.99, 0.99, 1.0)), colour_shade=col_s((0.80, 0.84, 0.95)),
                      glow=G["BL_TOWER"]["glow"], air_k=G["BL_TOWER"]["air_k"],
                      note="a 24-sided cylinder; lit/shade = the painted material's two tones (mat_paint 'tower'); air x air_k")
    # ---- scatter
    D["scatter"] = dict(BL_SCATTER=_jsonable(G["BL_SCATTER"]), BL_SCATTER_SHOT=_jsonable(G["BL_SCATTER_SHOT"]),
                        BL_TUFTS=_jsonable(G["BL_TUFTS"]), BL_FLOWERS=_jsonable(G["BL_FLOWERS"]),
                        BL_GROUND=_jsonable(G["BL_GROUND"]), BL_BOULDER=_jsonable(G["BL_BOULDER"]),
                        BOULDERS=_jsonable(G["BOULDERS"]), FLOWERS_GROUND=_jsonable(G["FLOWERS_GROUND"]),
                        SECTIONS=list(G["SECTIONS"]), SEED=G["SEED"],
                        tufts_cols="(blades, height m, spread, blade width m)",
                        flowers_cols="(name, palette, variant 0 coral..1 crimson, head height m, petal length R m, face deg, cup deg, weight)",
                        rules=_SCATTER_RULES)
    D["masks_bounds"] = info.get("masks_bounds")
    D["height_map"] = info.get("height_map")
    D["pieces"] = info.get("pieces")
    D["plants"] = info.get("plants")
    D["wall"] = dict(params=_jsonable(G["WALL"]), rock_pieces=sorted(G["WALL_INFO"].get("pieces", [])))
    D["blade"] = _jsonable(K.BLADE)
    with open(os.path.join(out, "alpine_scene.json"), "w", encoding="utf-8") as fh:
        json.dump(D, fh, indent=1, ensure_ascii=False)
    log("json ->", os.path.join(out, "alpine_scene.json"))


def _dawn_pieces(G):
    d = os.path.join(G["MODEL"]["dir"], G["DAWN_PAINT"]["tex"])
    return [f[:-4] for f in os.listdir(d) if f.endswith(".png") and not f.endswith("_cov.png")] if os.path.isdir(d) else []


def _air_day(K, G):
    return dict(K.AIR) if G["BL_TIME"] != "dawn" else dict(on=1, near=2500.0, far=16000.0, max=0.45,
                                                            warm=(0.93, 0.93, 0.87), cool=(0.74, 0.83, 0.95))


def _haze_day(K, G):
    h = dict(K.HAZE)
    if G["BL_TIME"] == "dawn":
        h["on"] = 1
    return h


def _jsonable(x):
    if isinstance(x, dict):
        return {str(k): _jsonable(v) for k, v in x.items()}
    if isinstance(x, (list, tuple)):
        return [_jsonable(v) for v in x]
    if isinstance(x, (np.floating, np.integer)):
        return x.item()
    if isinstance(x, (int, float, str, bool)) or x is None:
        return x
    return str(x)


_SKY_FORMULA = ("Blender build_bl_world. d = view direction (unit, Unity). elev = d.y; toward = d.x*sun_h.x + d.z*sun_h.z "
                "(sun_h = horizontal unit vector toward the sun). CAMERA sees: c = lerp(lin(horizon), lin(mid), smooth(elev,-0.02,mid_el)); "
                "c = lerp(c, lin(zenith), smooth(elev, mid_el, top_el)); glow = smooth(toward, 1-2*sun_glow_w, 1) * (1 - smooth(elev,0,0.7)); "
                "c = lerp(c, lin(sun_glow), glow*sun_glow_amt); camera colour = c * show (then the sky plate over it). "
                "LIGHT on the scene (ambient, not seen): l = lerp(lin(light_low), lin(light_top), smooth(elev,-0.1,0.6)); "
                "b = smooth(toward,0,0.9)*smooth(elev,-0.15,back_el)*(1-smooth(elev,back_el,back_el+0.3)); l = l + lin(back_col)*b*back; ambient = l * light.")

_AIR_FORMULA = ("camera rays only, mixed over the final shaded colour (emission mix, nothing lit by it). dist = |P - cam| (m); "
                "V = normalize(P - cam); toward = dot(V.xz, sun_h.xz) (sun_h = horizontal unit toward the sun). "
                "AIR: fa = smooth(ln(max(dist,1)), ln(near), ln(far)) * max * air_k; air_col = lerp(lin(cool), lin(warm), smooth(toward,-0.3,0.9)); "
                "c = lerp(c, air_col, fa). HAZE (after AIR): fh = smooth(dist,d0,d1) * (1 - smooth(dist,d2,d3)) * smooth(toward, sun_from, 0.8) "
                "* (1 - smooth(abs(V.y), elev[0], elev[1])) * amt; c = lerp(c, lin(col), fh). "
                "smooth(x,a,b): t = clamp((x-a)/(b-a),0,1); t*t*(3-2t) (a > b reverses it).")

_GRADE_FORMULA = ("dawn.grade_group, applied to EVERY self-lit colour (emission colours, the unlit shares of rock/ground/plants, the painted "
                  "far textures, the air colour) BEFORE it is used. lum = dot(col,(0.2126,0.7152,0.0722)); "
                  "c = lerp(col, lum, unlit_desat) * lin(unlit_tint) * unlit_k; m = peak_mask(P,N); "
                  "c = lerp(c, col * lin(peak_col) * peak_k, m * peak_paint); [painted-at-dawn input only: c = lerp(c, col, painted_dawn)]. "
                  "peak_mask(P,N): yj = P.y + (noise(P/peak_noise_size) - 0.5) * 2 * peak_noise (noise: smooth value noise 0..1, Blender Noise detail 1); "
                  "m = smooth(yj, peak_z[0], peak_z[1]) * smooth(dot(N, warm_dir), warm_face[0], warm_face[1]).")

_SURFACE_FORMULA = ("dawn.surface_group, applied to the FINAL colour of every surface, camera rays only, in this order (after AIR): "
                    "1 peak: c = c + lin(peak_col) * m * peak_add * pk  (pk = 1; the dawn-painted range/island pieces pk = 1 - painted_dawn); "
                    "ln = ln(max(dist,1)); 2 shade: sf = smooth(ln, ln(shade_d[0]), ln(shade_d[1])) * shade * (1 - smooth(ln, ln(shade_out[0]), ln(shade_out[1]))); "
                    "c = lerp(c, lin(shade_col), sf); 3 mist: md = smooth(ln, ln(mist_d[0]), ln(mist_d[1])); mz = 1 - smooth(P.y, mist_z[0], mist_z[1]); "
                    "c = lerp(c, lin(mist_col), md*mz*mist); 4 fog: fd = smooth(ln, ln(fog_d[0]), ln(fog_d[1])); fz = 1 - smooth(P.y, fog_z[0], fog_z[1]); "
                    "c = lerp(c, lin(fog_col), fd*fz*fog). P = world position (Unity, y up), dist = |P - camera|.")

_PAINTED_FORMULA = ("pieces with a dawn painting (tex/<piece>_dawnpaint.png + _dawncov.png, range_* and island_*): "
                    "emit = lerp(grade(day), lerp(grade(dawnpaint), dawnpaint, painted_dawn), cov.r); then surface with pk = 1 - painted_dawn. "
                    "Other painted pieces at dawn: emit = grade(day) then surface (pk = 1). Rock pieces (wall list): use tex/<piece>_dawn.png "
                    "(the bake already holds the grade and the dawn light) and add only surface (peak, shade, mist, fog) + AIR(dawn).")

_SCATTER_RULES = ("Blender places plants per camera in a fan (near disc + far log fan); for Unity use the masks instead: "
                  "a candidate point (x,z) on the floor is kept if A > 0.5 (slope<0.8, no cliff/rock/snow). "
                  "grass: keep with probability grass_patch[1] + (1 - grass_patch[1]) * G; height x (grass_tall[1] + (grass_tall[2]-grass_tall[1]) * B); "
                  "scale uniform(grass_scale) (x,y,z), z extra x uniform(0.8,1.2); random yaw; tilt +-0.1 rad. "
                  "flower: probability clip(flower_base + R * mask_gain, 0, 1) (x1.5 in the near disc); scale = flower_scale lerp by u^flower_pow, "
                  "heads x head_k in x/z; yaw = -(sun az) + uniform(+-yaw_jitter) so +z of the prototype turns to the sun; kind by BL_FLOWERS weight. "
                  "No flowers within lulu_clear m of Lulu; grass there x grass_short. Density: near_grass / near_flower per m2.")


# ---------------------------------------------------------------- step 2: bakes
def freeze_camera(m, dist=0.0):
    """every Camera Data 'View Distance' / 'View Z Depth' in m replaced by a constant (the bake has no camera)"""
    nt = m.node_tree
    for nd in [n for n in nt.nodes if n.type == "CAMERA"]:
        for out_ in nd.outputs:
            for lk in list(out_.links):
                v = nt.nodes.new("ShaderNodeValue")
                v.outputs[0].default_value = dist
                nt.links.new(v.outputs[0], lk.to_socket)     # (replaces the old link: an input takes one)


def bypass_groups(m, prefix):
    nt = m.node_tree
    for nd in [n for n in nt.nodes if n.type == "GROUP" and n.node_tree and n.node_tree.name.startswith(prefix)]:
        if nd.inputs[0].links and nd.outputs[0].links:
            src = nd.inputs[0].links[0].from_socket
            for lk in list(nd.outputs[0].links):
                nt.links.new(src, lk.to_socket)
        nt.nodes.remove(nd)


def grade_emissions(m, ng):
    import dawn as DM
    nt = m.node_tree
    for nd in list(nt.nodes):
        if nd.type == "EMISSION":
            DM._wrap_input(nt, nd.inputs["Color"], ng)


def crop_walls(G, src, lo, hi, coll, mat, name, near=None, near_d=40.0, route_mask=None):
    """the part of the welded rock mesh inside the box lo..hi (x, y), with its attributes P0, N0, wedge"""
    me = src.data
    n = len(me.vertices)
    co = np.empty(n * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    Q = vi.reshape(-1, 4)
    c = co[Q]
    sel = ((c[..., 0] >= lo[0]) & (c[..., 0] <= hi[0]) & (c[..., 1] >= lo[1]) & (c[..., 1] <= hi[1])).any(axis=1)
    if near is not None:     # only the rock within `near_d` m of the low piece's surface (not its whole box)
        from mathutils.bvhtree import BVHTree
        tree = BVHTree.FromPolygons([v.co[:] for v in near.data.vertices], [p.vertices[:] for p in near.data.polygons])
        cen = c.mean(axis=1)
        idx = np.nonzero(sel)[0]
        keep = np.array([tree.find_nearest(Vector(cen[i]), near_d)[0] is not None for i in idx], bool)
        sel[idx[~keep]] = False
    if route_mask is not None:      # (mask_fn(centres) -> bool): only these quads (the near / far split)
        sel &= route_mask(c.mean(axis=1))
    used, inv = np.unique(Q[sel].ravel(), return_inverse=True)
    q = inv.reshape(-1, 4).astype(np.int32)
    m2 = bpy.data.meshes.new(name)
    m2.vertices.add(len(used))
    m2.vertices.foreach_set("co", co[used].ravel())
    m2.loops.add(len(q) * 4)
    m2.loops.foreach_set("vertex_index", q.ravel())
    m2.polygons.add(len(q))
    m2.polygons.foreach_set("loop_start", np.arange(0, len(q) * 4, 4, dtype=np.int32))
    m2.update(calc_edges=True)
    m2.shade_smooth()
    for a, kind in (("P0", "FLOAT_VECTOR"), ("N0", "FLOAT_VECTOR"), ("wedge", "FLOAT")):
        if a not in me.attributes:
            continue
        if kind == "FLOAT":
            v = np.empty(n, np.float32)
            me.attributes[a].data.foreach_get("value", v)
            m2.attributes.new(a, kind, "POINT").data.foreach_set("value", v[used])
        else:
            v = np.empty(n * 3, np.float32)
            me.attributes[a].data.foreach_get("vector", v)
            m2.attributes.new(a, kind, "POINT").data.foreach_set("vector", v.reshape(-1, 3)[used].ravel())
    m2.materials.append(mat)
    ob = bpy.data.objects.new(name, m2)
    coll.objects.link(ob)
    return ob, len(q)


def setup_bake_scene(G):
    """sun and sky as in the shots; every object off except the shadow casters (the low pieces, the floor)"""
    G["setup_cycles"]()
    G["apply_bl"]("start")
    sc = G["scene"]
    keep = set(G["MODEL_PIECES"]) | {G["ob_near"]}
    for o in sc.objects:
        if o.type in ("MESH", "CURVE", "META", "VOLUME", "CURVES", "POINTCLOUD") and o not in keep:
            o.hide_render = True
    for o in G["MODEL_PIECES"]:
        o.hide_render = False
        o.hide_viewport = False


def bake_one(G, low, his, img, ext, samples):
    mat = bpy.data.materials.new(low.name + "_bk")
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    mat.node_tree.nodes.active = node
    saved = list(low.data.materials)
    low.data.materials.clear()
    low.data.materials.append(mat)
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    for h in his:
        h.hide_render = False
        h.hide_viewport = False
        h.select_set(True)
    low.hide_viewport = False
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    vis = (low.visible_camera, low.visible_shadow, low.visible_diffuse, low.visible_glossy, low.visible_transmission)
    low.visible_shadow = low.visible_diffuse = low.visible_glossy = low.visible_transmission = False
    G["scene"].cycles.samples = samples
    G["scene"].render.bake.use_pass_direct = True
    G["scene"].render.bake.use_pass_indirect = True
    G["scene"].render.bake.use_pass_emit = True
    bpy.ops.object.bake(type="COMBINED", use_selected_to_active=True, cage_extrusion=ext, max_ray_distance=ext * 3.0,
                        margin=16, margin_type="EXTEND")
    (low.visible_camera, low.visible_shadow, low.visible_diffuse, low.visible_glossy, low.visible_transmission) = vis
    low.data.materials.clear()
    for m in saved:
        low.data.materials.append(m)
    bpy.data.materials.remove(mat)


def save_jpg_or_png(img, path):
    img.filepath_raw = path
    img.file_format = "PNG"
    img.save()


def step_bake(G, out, info, tag, only=None, samples=24, edge_len=None, max_px=None):
    """COMBINED bakes of the rock pieces (and the floor) onto their own UVs -> tex/<piece>_<tag>.png"""
    import bake_far as BF
    import wall_rock as WR
    td = os.path.join(out, "tex")
    os.makedirs(td, exist_ok=True)
    setup_bake_scene(G)
    sc = G["scene"]
    walls = sc.objects.get("walls_rock")
    W = dict(G["WALL"])
    W["air"], W["haze"] = 0, 0
    tilt = Vector(W["tilt"] or G["MTN"]["strata_tilt"]).normalized()
    m_rock = WR.material("walls_rock_bake", W, G["K"], G["C"], tuple(tilt), G["TO_SUN"])
    freeze_camera(m_rock, 0.0)
    if tag == "dawn":
        ng = bpy.data.node_groups.get("dawn_grade")
        grade_emissions(m_rock, ng)
    coll = export_coll(G)
    pieces = {o.name[len("mtn_"):]: o for o in G["MODEL_PIECES"]}
    names = sorted(G["WALL_INFO"].get("pieces", []))
    if only:
        names = [n for n in names if n in only]
    if walls is not None:
        walls.hide_render = True
    log("bake", tag, "pieces:", names)
    rows = []
    for nm in names:
        low = pieces.get(nm)
        if low is None:
            continue
        t0 = time.time()
        bb = np.array([v.co[:] for v in low.data.vertices])
        lo, hi = bb.min(0), bb.max(0)
        pad = 60.0
        # dicing in object space (no camera): the edge length from the area so the micro-polygons stay bounded.
        # Two sources: the rock within NEAR_R m of the route (fine: the walls one walks past) and the rest (coarse)
        from mathutils.kdtree import KDTree
        kd = KDTree(len(G["RPTS"]))
        for i_, p_ in enumerate(G["RPTS"]):
            kd.insert((float(p_[0]), float(p_[1]), 0.0), i_)
        kd.balance()
        NEAR_R = 400.0

        def is_near(cen):
            return np.array([kd.find((float(c_[0]), float(c_[1]), 0.0))[2] < NEAR_R for c_ in cen], bool)

        srcs = []
        nq = 0
        els = []
        for part, mask, budget in (("near", is_near, 4e6), ("far", lambda cen: ~is_near(cen), 3e6)):
            s_, n_ = crop_walls(G, walls, lo[:2] - pad, hi[:2] + pad, coll, m_rock, "bake_src_" + part, near=low,
                                near_d=40.0, route_mask=mask)
            if n_ == 0:
                m_ = s_.data
                bpy.data.objects.remove(s_, do_unlink=True)
                bpy.data.meshes.remove(m_)
                continue
            area = sum(p.area for p in s_.data.polygons)
            el_ = edge_len or max(0.5, math.sqrt(area / budget))
            md = s_.modifiers.new("dice", "SUBSURF")
            md.subdivision_type = W["subdiv"]
            md.levels = 0
            md.render_levels = W["levels"]
            md.use_adaptive_subdivision = True
            md.adaptive_space = "OBJECT"
            md.adaptive_object_edge_length = el_
            srcs.append(s_)
            nq += n_
            els.append(round(el_, 2))
        el = els[0] if els else 0.0
        px = int(G["MODEL"]["budget"].get(low.get("piece_kind", "wall"), (0, 2048))[1])
        if max_px:
            px = min(px, max_px)
        sc.cycles.max_subdivisions = int(W["max_subdiv"])
        img = bpy.data.images.new(nm + "_" + tag, px, px, alpha=False, float_buffer=False)
        img.colorspace_settings.name = "sRGB"
        low.hide_render = False
        try:
            bake_one(G, low, srcs, img, 16.0, samples)
            save_jpg_or_png(img, os.path.join(td, f"{nm}_{tag}.png"))
            ok = True
        except Exception as e:
            log("bake failed", nm, e)
            ok = False
        bpy.data.images.remove(img)
        for src in srcs:
            m_ = src.data
            bpy.data.objects.remove(src, do_unlink=True)
            bpy.data.meshes.remove(m_)
        rows.append(dict(piece=nm, px=px, src_quads=nq, edge_len_near_far=els, seconds=round(time.time() - t0, 1), ok=ok))
        log("baked", nm, tag, f"{px}px, {nq} quads, edge (near, far) {els} m, {time.time() - t0:.0f}s", "OK" if ok else "FAILED")
    if not only or "floor" in only:
        rows.append(bake_floor(G, out, tag, samples))
    with open(os.path.join(out, f"bake_{tag}_log.json"), "w", encoding="utf-8") as fh:
        json.dump(rows, fh, indent=1)


def bake_floor(G, out, tag, samples, px=4096):
    """the walkable floor's own material (M_GROUND, view distance frozen at 0 = the near look: the grass-melt ground
    colours; dawn: graded, no surface group) baked onto a floor copy with the export's top-down UVs"""
    import bake_far as BF
    import model_bake as MB
    t0 = time.time()
    coll = export_coll(G)
    ob_near = G["ob_near"]
    # exactly the exported floor (same copy, decimation and unwrap as step_static), turned back into Blender's frame
    low = copy_world("floor_src", ob_near, coll)
    BF.decimate(low, 60000)
    MB.unwrap_top_square(low)
    low.matrix_world = R180.inverted()
    hi = bpy.data.objects.new("floor_hi", ob_near.data.copy())
    coll.objects.link(hi)
    m = G["M_GROUND"].copy()
    freeze_camera(m, 0.0)
    bypass_groups(m, "dawn_surface")
    hi.data.materials.clear()
    hi.data.materials.append(m)
    img = bpy.data.images.new("floor_" + tag, px, px, alpha=False, float_buffer=False)
    ok = True
    try:
        bake_one(G, low, [hi], img, 2.0, samples)
        save_jpg_or_png(img, os.path.join(out, "tex", f"floor_{tag}.png"))
    except Exception as e:
        log("floor bake failed", e)
        ok = False
    bpy.data.images.remove(img)
    log("baked floor", tag, f"{time.time() - t0:.0f}s", "OK" if ok else "FAILED")
    return dict(piece="floor", px=px, seconds=round(time.time() - t0, 1), ok=ok)


def chart_maps(low, steep_nz=0.55, pad=0.008):
    """model_bake.unwrap_charts, re-derived from the low piece (same vertices -> the same charts): the chart of every
    low face and a function (points, charts) -> uv that is exactly the low piece's UV mapping"""
    me = low.data
    n = len(me.polygons)
    pn = np.empty(n * 3, np.float32)
    me.polygons.foreach_get("normal", pn)
    pn = pn.reshape(-1, 3)
    pa = np.empty(n, np.float32)
    me.polygons.foreach_get("area", pa)
    lt = np.empty(n, np.int32)
    me.polygons.foreach_get("loop_total", lt)
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    lp = np.repeat(np.arange(n), lt)
    steep = pn[:, 2] < steep_nz
    h = pn[steep][:, :2] * pa[steep][:, None]
    d = h.sum(0)
    d = d / max(np.linalg.norm(d), 1e-6)
    perp = np.array([-d[1], d[0]])
    nd = pn[:, 0] * d[0] + pn[:, 1] * d[1]
    np_ = pn[:, 0] * perp[0] + pn[:, 1] * perp[1]
    along = np.abs(nd) >= np.abs(np_)
    chart = np.where(~steep, 0, np.where(along, np.where(nd >= 0, 1, 2), np.where(np_ >= 0, 3, 4)))

    def ab(P, lc):
        t = P[:, 0] * perp[0] + P[:, 1] * perp[1]
        s = P[:, 0] * d[0] + P[:, 1] * d[1]
        a = np.select([lc == 0, lc == 1, lc == 2, lc == 3], [P[:, 0], t, -t, -s], s)
        b = np.where(lc == 0, P[:, 1], P[:, 2])
        return a, b

    a, b = ab(co[vi], chart[lp])
    lc = chart[lp]
    boxes = []
    for c in range(5):
        m = lc == c
        if m.any():
            boxes.append((c, a[m].min(), a[m].max(), b[m].min(), b[m].max()))

    def pack(k):
        order = sorted(boxes, key=lambda bx: -(bx[4] - bx[3]))
        x = y = row_h = 0.0
        place = {}
        for c, a0, a1, b0, b1 in order:
            w, hh = (a1 - a0) * k + 2 * pad, (b1 - b0) * k + 2 * pad
            if x + w > 1.0:
                x, y, row_h = 0.0, y + row_h, 0.0
            if w > 1.0 or y + hh > 1.0:
                return None
            place[c] = (x + pad, y + pad)
            x += w
            row_h = max(row_h, hh)
        return place

    lo_k, hi_k = 0.0, 1.0 / max(max(bx[2] - bx[1], bx[4] - bx[3]) for bx in boxes)
    best = None
    for _ in range(40):
        mid = 0.5 * (lo_k + hi_k)
        pl = pack(mid)
        if pl is not None:
            lo_k, best = mid, pl
        else:
            hi_k = mid
    k = lo_k
    org = {c: (a0, b0) for c, a0, a1, b0, b1 in boxes}

    def uv(P, lcs):
        a_, b_ = ab(P, lcs)
        out_ = np.zeros((len(P), 2), np.float32)
        for c in org:
            m = lcs == c
            ox, oy = best[c]
            out_[m, 0] = ox + (a_[m] - org[c][0]) * k
            out_[m, 1] = oy + (b_[m] - org[c][1]) * k
        return out_

    # a check: the re-derived mapping reproduces the low piece's own UV
    uvl = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[0].data.foreach_get("uv", uvl)
    err = float(np.abs(uv(co[vi], lc) - uvl.reshape(-1, 2)).max())
    return chart, uv, err


# ---------------------------------------------------------------- step 2 (optional): the near walls with their true form
def step_near(G, out, info, names=("nearwall_0", "nearwall_1", "wall_L", "wall_R"), max_tris=80000, levels=2):
    """the rock's displacement (wall_rock's `form`, the same function the render uses) baked into vertex colours of a
    subdivided copy of each piece's rock, the vertices moved along their normals by it, decimated, the piece's own UV
    transferred from the low piece (nearest face) -> alpine_near_displaced.fbx"""
    import bake_far as BF
    import wall_rock as WR
    setup_bake_scene(G)
    sc = G["scene"]
    walls = sc.objects.get("walls_rock")
    W = dict(G["WALL"])
    W["air"], W["haze"] = 0, 0
    tilt = Vector(W["tilt"] or G["MTN"]["strata_tilt"]).normalized()
    m = WR.material("walls_form_bake", W, G["K"], G["C"], tuple(tilt), G["TO_SUN"])
    nt = m.node_tree
    dn = [n for n in nt.nodes if n.type == "DISPLACEMENT"][0]
    form = dn.inputs["Height"].links[0].from_socket
    outn = [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"][0]
    for lk in list(outn.inputs["Displacement"].links):
        nt.links.remove(lk)
    enc = nt.nodes.new("ShaderNodeMapRange")          # form (m) -> 0..1: (form + 40) / 80
    nt.links.new(form, enc.inputs[0])
    enc.inputs[1].default_value, enc.inputs[2].default_value = -40.0, 40.0
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(enc.outputs[0], em.inputs["Color"])
    nt.links.new(em.outputs[0], outn.inputs["Surface"])
    coll = export_coll(G)
    pieces = {o.name[len("mtn_"):]: o for o in G["MODEL_PIECES"]}
    objs, rows = [], []
    for nm in names:
        low = pieces.get(nm)
        if low is None or walls is None:
            continue
        t0 = time.time()
        bb = np.array([v.co[:] for v in low.data.vertices])
        lo, hi = bb.min(0), bb.max(0)
        src, nq = crop_walls(G, walls, lo[:2] - 20, hi[:2] + 20, coll, m, "near_src", near=low, near_d=6.0)
        md = src.modifiers.new("sub", "SUBSURF")
        md.subdivision_type = W["subdiv"]
        md.levels = md.render_levels = levels
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(src.evaluated_get(dg))
        m_old = src.data
        src.modifiers.clear()
        src.data = me
        bpy.data.meshes.remove(m_old)
        # the piece's own UV: every face takes the chart of the nearest low face and that chart's linear mapping of
        # its UNDISPLACED position (so no face straddles two charts; decimation keeps the UV as a loop layer)
        from mathutils.bvhtree import BVHTree
        chart_low, uvfn, uverr = chart_maps(low)
        tree = BVHTree.FromPolygons([v.co[:] for v in low.data.vertices], [p.vertices[:] for p in low.data.polygons])
        nf = len(me.polygons)
        fcen = np.empty(nf * 3, np.float32)
        me.polygons.foreach_get("center", fcen)
        fcen = fcen.reshape(-1, 3)
        fidx = np.array([tree.find_nearest(Vector(c_))[2] for c_ in fcen])
        fchart = chart_low[fidx]
        flt = np.empty(nf, np.int32)
        me.polygons.foreach_get("loop_total", flt)
        lvi = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get("vertex_index", lvi)
        cov0 = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", cov0)
        luv = uvfn(cov0.reshape(-1, 3)[lvi], np.repeat(fchart, flt))
        while me.uv_layers:
            me.uv_layers.remove(me.uv_layers[0])
        me.uv_layers.new(name="UVMap").data.foreach_set("uv", luv.ravel())
        log("near", nm, "uv mapping re-derived, max error on the low piece", f"{uverr:.2e}")
        ca = me.color_attributes.new("form", "FLOAT_COLOR", "POINT")
        me.color_attributes.active_color = ca
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        src.hide_render = False
        src.select_set(True)
        bpy.context.view_layer.objects.active = src
        sc.cycles.samples = 1
        bpy.ops.object.bake(type="EMIT", target="VERTEX_COLORS")
        n = len(me.vertices)
        cv = np.empty(n * 4, np.float32)
        me.color_attributes["form"].data.foreach_get("color", cv)
        h = cv.reshape(-1, 4)[:, 0] * 80.0 - 40.0
        nr = np.empty(n * 3, np.float32)
        me.vertex_normals.foreach_get("vector", nr)
        co = np.empty(n * 3, np.float32)
        me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3) + nr.reshape(-1, 3) * h[:, None]
        me.vertices.foreach_set("co", co.ravel())
        me.update()
        for ca_ in list(me.color_attributes):
            me.color_attributes.remove(ca_)
        n0 = tris(src)
        BF.decimate(src, max_tris)
        # (a UV transfer from the low piece after decimation failed: big triangles spanned several charts -> black
        # smears; the UV is now set per face before the displacement, above)
        src.data.materials.clear()
        ob = copy_world(nm, src, coll)          # turned for Unity; the name = the piece's
        objs.append(ob)
        bpy.data.objects.remove(src, do_unlink=True)
        rows.append(dict(piece=nm, tris=tris(ob), tris_subdivided=n0, form_range=[round(float(h.min()), 2), round(float(h.max()), 2)],
                         seconds=round(time.time() - t0, 1)))
        log("near", nm, n0, "->", tris(ob), "tris", f"form {h.min():.1f}..{h.max():.1f} m", f"{time.time() - t0:.0f}s")
    if objs:
        fbx(os.path.join(out, "alpine_near_displaced.fbx"), objs)
    info["near_displaced"] = rows


# ---------------------------------------------------------------- round 2: the rock near the walk, split and re-unwrapped
SPLIT_R = (150.0, 400.0)          # m from the route (eye height): near < 150 <= mid < 400 <= far
SPLIT_DENS = {"near": 0.12, "mid": 0.30}   # target m per texel
SPLIT_TRIS = {"near": 150000, "mid": 60000}
SPLIT_PX = 4096
SPLIT_LIB = "split_pieces.blend"


def route_kd(G):
    from mathutils.kdtree import KDTree
    rp = G["RPTS"]
    z = G["height"](rp[:, 0].astype(np.float64), rp[:, 1].astype(np.float64)) + 1.6
    kd = KDTree(len(rp))
    for i in range(len(rp)):
        kd.insert((float(rp[i, 0]), float(rp[i, 1]), float(z[i])), i)
    kd.balance()
    return kd


def route_dist(kd, P):
    r = [kd.find((float(p[0]), float(p[1]), float(p[2]))) for p in P]
    return np.array([x[2] for x in r]), np.array([x[1] for x in r])


def form_material(G):
    import wall_rock as WR
    W = dict(G["WALL"])
    W["air"], W["haze"] = 0, 0
    tilt = Vector(W["tilt"] or G["MTN"]["strata_tilt"]).normalized()
    m = WR.material("walls_form_bake", W, G["K"], G["C"], tuple(tilt), G["TO_SUN"])
    nt = m.node_tree
    dn = [n for n in nt.nodes if n.type == "DISPLACEMENT"][0]
    form = dn.inputs["Height"].links[0].from_socket
    outn = [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"][0]
    for lk in list(outn.inputs["Displacement"].links):
        nt.links.remove(lk)
    enc = nt.nodes.new("ShaderNodeMapRange")
    nt.links.new(form, enc.inputs[0])
    enc.inputs[1].default_value, enc.inputs[2].default_value = -40.0, 40.0
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(enc.outputs[0], em.inputs["Color"])
    nt.links.new(em.outputs[0], outn.inputs["Surface"])
    return m


def apply_mods(ob):
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(ob.evaluated_get(dg))
    old = ob.data
    ob.modifiers.clear()
    ob.data = me
    bpy.data.meshes.remove(old)


def uv_stats(ob, px):
    """per triangle: m per texel and the stretch (ratio of the UV->3D map's singular values)"""
    me = ob.data
    me.calc_loop_triangles()
    nt = len(me.loop_triangles)
    tv = np.empty(nt * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", tv)
    tl = np.empty(nt * 3, np.int32)
    me.loop_triangles.foreach_get("loops", tl)
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)[tv.reshape(-1, 3)]
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)[tl.reshape(-1, 3)] * px
    e1, e2 = co[:, 1] - co[:, 0], co[:, 2] - co[:, 0]
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    a3 = 0.5 * np.linalg.norm(np.cross(e1, e2), axis=1)
    det = d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0]
    auv = 0.5 * np.abs(det)
    ok = (a3 > 1e-6) & (auv > 1e-9)
    mpp = np.sqrt(a3[ok] / auv[ok])
    # D = [d1 d2] (columns); inverse = 1/det [[d2y, -d2x], [-d1y, d1x]]
    inv = np.stack([np.stack([d2[ok, 1], -d2[ok, 0]], -1), np.stack([-d1[ok, 1], d1[ok, 0]], -1)], -2) / det[ok, None, None]
    E = np.stack([e1[ok], e2[ok]], -1)              # (n, 3, 2)
    J = E @ inv                                      # uv -> 3D
    s = np.linalg.svd(J, compute_uv=False)
    stretch = s[:, 0] / np.maximum(s[:, 1], 1e-9)
    w = a3[ok]
    order = np.argsort(mpp)
    cw = np.cumsum(w[order]) / w.sum()
    p99 = float(mpp[order][np.searchsorted(cw, 0.99)])
    so = np.argsort(stretch)
    cs = np.cumsum(w[so]) / w.sum()
    return dict(mpp_median=round(float(np.median(mpp)), 3), mpp_p99=round(p99, 3),
                stretch_median=round(float(np.median(stretch)), 2), stretch_p99=round(float(stretch[so][np.searchsorted(cs, 0.99)]), 2),
                area_m2=round(float(a3.sum()), 0), uv_fill=round(float(auv.sum() / px / px), 3))


def smart_uv(ob):
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.uv.smart_project(angle_limit=math.radians(66.0), island_margin=0.003, area_weight=0.0,
                             correct_aspect=True, scale_to_bounds=False)
    try:
        bpy.ops.uv.pack_islands(rotate=True, scale=True, margin=0.003)
    except Exception as e:
        log("pack", e)
    bpy.ops.object.mode_set(mode="OBJECT")


def chart_uv(ob, target_mpp, max_px=4096, pad_px=4):
    """UV for a rock part: every face goes to the one of five projections (from above; along +-d, +-perp, d = the
    part's main horizontal facing) its normal is closest to, smoothed by a neighbour vote (no confetti); islands =
    connected faces of one chart (metric projections: one texel size everywhere, stretch <= 1/cos of the angle to the
    axis); shelf-packed. The texture is the smallest power of two that reaches target_mpp (max max_px).
    Returns (px, achieved m per texel)."""
    me = ob.data
    n = len(me.polygons)
    pn = np.empty(n * 3, np.float32)
    me.polygons.foreach_get("normal", pn)
    pn = pn.reshape(-1, 3)
    pa = np.empty(n, np.float32)
    me.polygons.foreach_get("area", pa)
    lt = np.empty(n, np.int32)
    me.polygons.foreach_get("loop_total", lt)
    ls = np.empty(n, np.int32)
    me.polygons.foreach_get("loop_start", ls)
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    le = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("edge_index", le)
    lp = np.repeat(np.arange(n), lt)
    steep = pn[:, 2] < 0.55
    h = (pn[steep][:, :2] * pa[steep][:, None]).sum(0) if steep.any() else np.array([0.0, 1.0])
    d = h / max(np.linalg.norm(h), 1e-6)
    perp = np.array([-d[1], d[0]])
    axes = np.array([[0, 0, 1], [d[0], d[1], 0], [-d[0], -d[1], 0], [perp[0], perp[1], 0], [-perp[0], -perp[1], 0]], np.float32)
    score = pn @ axes.T
    chart = np.argmax(score, axis=1)
    # neighbour vote (faces sharing an edge)
    ne = len(me.edges)
    first = np.full(ne, -1, np.int64)
    second = np.full(ne, -1, np.int64)
    for li in range(len(le)):
        e = le[li]
        f = lp[li]
        if first[e] < 0:
            first[e] = f
        elif first[e] != f:
            second[e] = f
    m2 = second >= 0
    f1, f2 = first[m2], second[m2]
    for _ in range(4):
        votes = np.zeros((n, 5), np.float32)
        np.add.at(votes, (f1, chart[f2]), 1.0)
        np.add.at(votes, (f2, chart[f1]), 1.0)
        votes[np.arange(n), chart] += 1.5
        votes += np.clip(score, 0, None) * 0.5          # (a face never goes to a chart it faces away from)
        votes[score < 0.05] = -1e9
        chart = np.argmax(votes, axis=1)
    # islands: union-find over edges whose two faces share a chart
    parent = np.arange(n)

    def findr(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    for a, b in zip(f1[chart[f1] == chart[f2]], f2[chart[f1] == chart[f2]]):
        ra, rb = findr(a), findr(b)
        if ra != rb:
            parent[ra] = rb
    root = np.array([findr(i) for i in range(n)])
    # per loop: the projected position (m)
    P = co[vi]
    lc = chart[lp]
    t = P[:, 0] * perp[0] + P[:, 1] * perp[1]
    s = P[:, 0] * d[0] + P[:, 1] * d[1]
    A = np.select([lc == 0, lc == 1, lc == 2, lc == 3], [P[:, 0], t, -t, -s], s)
    Bv = np.where(lc == 0, P[:, 1], P[:, 2])
    lr = root[lp]
    isl, inv_ = np.unique(lr, return_inverse=True)
    amin = np.full(len(isl), np.inf)
    amax = np.full(len(isl), -np.inf)
    bmin = np.full(len(isl), np.inf)
    bmax = np.full(len(isl), -np.inf)
    np.minimum.at(amin, inv_, A)
    np.maximum.at(amax, inv_, A)
    np.minimum.at(bmin, inv_, Bv)
    np.maximum.at(bmax, inv_, Bv)
    W_, H_ = amax - amin, bmax - bmin
    order = np.argsort(-H_)

    def pack(k, pad):
        """k uv per m; pad uv; returns offsets or None"""
        x = y = row = 0.0
        off = np.zeros((len(isl), 2))
        for i in order:
            w, hh = W_[i] * k + 2 * pad, H_[i] * k + 2 * pad
            if w > 1.0:
                return None
            if x + w > 1.0:
                x, y, row = 0.0, y + row, 0.0
            if y + hh > 1.0:
                return None
            off[i] = (x + pad, y + pad)
            x += w
            row = max(row, hh)
        return off

    best = None
    px = 256
    while True:
        pad = pad_px / px
        lo_k, hi_k = 0.0, 1.0 / max(W_.max(), H_.max(), 1e-3)
        off_b = None
        for _ in range(30):
            mid = 0.5 * (lo_k + hi_k)
            o_ = pack(mid, pad)
            if o_ is not None:
                lo_k, off_b = mid, o_
            else:
                hi_k = mid
        mpp = 1.0 / max(lo_k * px, 1e-9)
        best = (px, lo_k, off_b, mpp)
        if mpp <= target_mpp or px >= max_px:
            break
        px *= 2
    px, k, off, mpp = best
    U_ = off[inv_, 0] + (A - amin[inv_]) * k
    V_ = off[inv_, 1] + (Bv - bmin[inv_]) * k
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", np.stack([U_, V_], -1).astype(np.float32).ravel())
    return px, mpp, len(isl)


def step_split(G, out, info):
    """the rock pieces that come within SPLIT_R[1] m of the walk: their far faces keep the old piece (UV, texture) as
    <piece>_far; the rest is rebuilt from the high-detail rock with its true form (the render's displacement, faded to
    0 toward the split), cut into near / mid by the distance, re-unwrapped (Smart UV) at SPLIT_DENS m per texel in as
    many SPLIT_PX textures as that takes -> <piece>_near[2..], <piece>_mid[2..]"""
    import bake_far as BF
    setup_bake_scene(G)
    sc = G["scene"]
    walls = sc.objects.get("walls_rock")
    kd = route_kd(G)
    m_form = form_material(G)
    coll = export_coll(G)
    pieces = {o.name[len("mtn_"):]: o for o in G["MODEL_PIECES"]}
    lib, table, split_of = [], [], {}
    for nm in sorted(G["WALL_INFO"].get("pieces", [])):
        low = pieces[nm]
        fc = face_centres(low)
        d, _ = route_dist(kd, fc)
        if d.min() >= SPLIT_R[1]:
            continue
        t0 = time.time()
        parts = []
        if (d >= SPLIT_R[1] - 20.0).any():
            far = new_obj(nm + "_far", low.data.copy(), coll)
            mesh_faces_keep(far, d >= SPLIT_R[1] - 20.0)      # 20 m overlap with the rebuilt part (no cracks)
            far.data.materials.clear()
            far["src_piece"], far["band"] = nm, "far"
            parts.append(far)
            table.append(dict(object=far.name, piece=nm, band="far", tris=tris(far), px=int(G["MODEL"]["budget"].get(low.get("piece_kind", "wall"), (0, 2048))[1]),
                              note="old piece's faces >= 380 m from the walk, old UV and texture"))
        bb = np.array([v.co[:] for v in low.data.vertices])
        lo, hi = bb.min(0), bb.max(0)
        src, nq = crop_walls(G, walls, lo[:2] - 20, hi[:2] + 20, coll, m_form, nm + "_hsrc", near=low, near_d=6.0,
                             route_mask=lambda cen: route_dist(kd, cen)[0] < SPLIT_R[1])
        if nq == 0:
            bpy.data.objects.remove(src, do_unlink=True)
            split_of[nm] = [p.name for p in parts]
            lib += parts
            continue
        # the displacement fades out toward the split (the far part is the old smooth piece)
        me = src.data
        vco = np.empty(len(me.vertices) * 3, np.float32)
        me.vertices.foreach_get("co", vco)
        vd, _ = route_dist(kd, vco.reshape(-1, 3))
        t = np.clip((vd - (SPLIT_R[1] - 70.0)) / 60.0, 0, 1)
        fade = 1.0 - t * t * (3 - 2 * t)
        wv = np.empty(len(me.vertices), np.float32)
        me.attributes["wedge"].data.foreach_get("value", wv)
        me.attributes["wedge"].data.foreach_set("value", (wv * fade).astype(np.float32))
        src["src_piece"], src["band"] = nm, "hsrc"
        # the target: subdivided, displaced by the form, decimated per band
        tgt = new_obj(nm + "_tgt", src.data.copy(), coll)
        md = tgt.modifiers.new("sub", "SUBSURF")
        md.subdivision_type = G["WALL"]["subdiv"]
        md.levels = md.render_levels = 2
        apply_mods(tgt)
        tm = tgt.data
        ca = tm.color_attributes.new("form", "FLOAT_COLOR", "POINT")
        tm.color_attributes.active_color = ca
        for o in bpy.context.view_layer.objects:
            o.select_set(False)
        tgt.hide_render = False
        tgt.select_set(True)
        bpy.context.view_layer.objects.active = tgt
        sc.cycles.samples = 1
        bpy.ops.object.bake(type="EMIT", target="VERTEX_COLORS")
        n = len(tm.vertices)
        cv = np.empty(n * 4, np.float32)
        tm.color_attributes["form"].data.foreach_get("color", cv)
        h = cv.reshape(-1, 4)[:, 0] * 80.0 - 40.0
        nr = np.empty(n * 3, np.float32)
        tm.vertex_normals.foreach_get("vector", nr)
        co = np.empty(n * 3, np.float32)
        tm.vertices.foreach_get("co", co)
        tm.vertices.foreach_set("co", (co.reshape(-1, 3) + nr.reshape(-1, 3) * h[:, None]).ravel())
        tm.update()
        for c_ in list(tm.color_attributes):
            tm.color_attributes.remove(c_)
        tm.materials.clear()
        tgt.hide_render = True
        tc = face_centres(tgt)
        td_, ti_ = route_dist(kd, tc)
        for band, sel in (("near", td_ < SPLIT_R[0]), ("mid", td_ >= SPLIT_R[0])):
            if sel.sum() < 20:
                continue
            bo = new_obj(nm + "_" + band + "_tmp", tgt.data.copy(), coll)
            mesh_faces_keep(bo, sel)
            BF.decimate(bo, SPLIT_TRIS[band])
            area = sum(p.area for p in bo.data.polygons)
            need = area / SPLIT_DENS[band] ** 2 / (SPLIT_PX * SPLIT_PX * 0.45)
            nch = int(min(4, max(1, math.ceil(need))))
            # chunks along the walk (by the nearest route point of each face)
            bc = face_centres(bo)
            _, bi = route_dist(kd, bc)
            ar = np.empty(len(bo.data.polygons), np.float32)
            bo.data.polygons.foreach_get("area", ar)
            order = np.argsort(bi, kind="stable")
            cum = np.cumsum(ar[order]) / ar.sum()
            grp = np.empty(len(bi), np.int32)
            grp[order] = np.minimum((cum * nch).astype(np.int32), nch - 1)
            for g in range(nch):
                name = f"{nm}_{band}" + ("" if g == 0 else str(g + 1))
                ch = new_obj(name, bo.data.copy(), coll)
                mesh_faces_keep(ch, grp == g)
                if len(ch.data.polygons) == 0:
                    bpy.data.objects.remove(ch, do_unlink=True)
                    continue
                px, mpp_, nisl = chart_uv(ch, SPLIT_DENS[band], SPLIT_PX)
                st = uv_stats(ch, px)
                ch["src_piece"], ch["band"], ch["px"] = nm, band, px
                parts.append(ch)
                row = dict(object=name, piece=nm, band=band, tris=tris(ch), px=px, target_m_per_px=SPLIT_DENS[band],
                           packed_m_per_px=round(mpp_, 3), islands=nisl)
                row.update(st)
                table.append(row)
                log("split", name, row)
            bpy.data.objects.remove(bo, do_unlink=True)
        bpy.data.objects.remove(tgt, do_unlink=True)
        split_of[nm] = [p.name for p in parts]
        lib += parts + [src]
        log("split", nm, "->", split_of[nm], f"{time.time() - t0:.0f}s")
    path = os.path.join(G["args"].out, SPLIT_LIB)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(path, set(lib), fake_user=True)
    info["split"] = dict(of=split_of, table=table, lib=path)
    with open(os.path.join(out, "split_table.json"), "w", encoding="utf-8") as fh:
        json.dump(table, fh, indent=1)
    log("split library ->", path)
    G["_SPLIT_OBJS"] = lib


def load_split(G, info):
    objs = G.get("_SPLIT_OBJS")
    if objs:
        return objs
    path = info["split"]["lib"]
    with bpy.data.libraries.load(path) as (s_, d_):
        d_.objects = list(s_.objects)
    coll = export_coll(G)
    out_ = []
    for o in d_.objects:
        if o is None:
            continue
        coll.objects.link(o)
        out_.append(o)
    G["_SPLIT_OBJS"] = out_
    return out_


def save_jpg(img, path, q=93):
    img.file_format = "JPEG"
    img.save(filepath=path, quality=q)


def step_bake_split(G, out, info, tag, samples=24):
    import wall_rock as WR
    td = os.path.join(out, "tex")
    objs = load_split(G, info)
    setup_bake_scene(G)
    sc = G["scene"]
    W = dict(G["WALL"])
    W["air"], W["haze"] = 0, 0
    tilt = Vector(W["tilt"] or G["MTN"]["strata_tilt"]).normalized()
    m_rock = WR.material("walls_rock_bake2", W, G["K"], G["C"], tuple(tilt), G["TO_SUN"])
    freeze_camera(m_rock, 0.0)
    if tag == "dawn":
        grade_emissions(m_rock, bpy.data.node_groups.get("dawn_grade"))
    for o in objs:
        o.hide_render = True
    hsrc = {o["src_piece"]: o for o in objs if o.get("band") == "hsrc"}
    pieces = {o.name[len("mtn_"):]: o for o in G["MODEL_PIECES"]}
    coll = export_coll(G)
    rows = []
    for o in objs:
        band = o.get("band")
        nm = o.get("src_piece")
        if band == "far":
            srcp = os.path.join(td, f"{nm}_{tag}.png")
            if os.path.exists(srcp):
                shutil.copyfile(srcp, os.path.join(td, f"{o.name}_{tag}.png"))
            continue
        if band not in ("near", "mid"):
            continue
        t0 = time.time()
        own = pieces.get(nm)
        if own is not None:
            own.hide_render = True                 # the old smooth piece must not shade its own rock
        bb = np.array([v.co[:] for v in o.data.vertices])
        lo, hi = bb.min(0), bb.max(0)
        s_, nq = crop_walls(G, hsrc[nm], lo[:2] - 20, hi[:2] + 20, coll, m_rock, "bk_src", near=o, near_d=16.0)
        area = sum(p.area for p in s_.data.polygons)
        el = max(0.2, math.sqrt(area / 6e6))
        md = s_.modifiers.new("dice", "SUBSURF")
        md.subdivision_type = W["subdiv"]
        md.levels = 0
        md.render_levels = W["levels"]
        md.use_adaptive_subdivision = True
        md.adaptive_space = "OBJECT"
        md.adaptive_object_edge_length = el
        sc.cycles.max_subdivisions = int(W["max_subdiv"])
        pxo = int(o.get("px", SPLIT_PX))
        img = bpy.data.images.new(o.name + "_" + tag, pxo, pxo, alpha=False, float_buffer=False)
        o.hide_render = False
        ok = True
        try:
            bake_one(G, o, [s_], img, float(os.environ.get("LULU_SPLIT_EXT", "6.0")), samples)   # (2.5 m: black
            # holes where the decimated displaced part sits more than 2.5 m inside the true surface)
            save_jpg(img, os.path.join(td, f"{o.name}_{tag}.jpg"))
        except Exception as e:
            log("split bake failed", o.name, e)
            ok = False
        bpy.data.images.remove(img)
        o.hide_render = True
        if own is not None:
            own.hide_render = False
        m_ = s_.data
        bpy.data.objects.remove(s_, do_unlink=True)
        bpy.data.meshes.remove(m_)
        rows.append(dict(object=o.name, quads=nq, edge=round(el, 2), seconds=round(time.time() - t0, 1), ok=ok))
        log("split baked", o.name, tag, f"{nq} quads, edge {el:.2f} m, {time.time() - t0:.0f}s", "OK" if ok else "FAILED")
    with open(os.path.join(out, f"bake_split_{tag}_log.json"), "w", encoding="utf-8") as fh:
        json.dump(rows, fh, indent=1)


# ---------------------------------------------------------------- round 3: no projection; every part bakes itself
FAR_R = 1000.0
FAR_DENS = {"far": 0.8, "far2": 2.0, "cliff": 0.12}


def ensure_attrs(o, fade_kd=None):
    """the rock material reads P0 (undisplaced position), N0 (smooth normal), wedge (carving weight): parts that lost
    them get them from their own geometry (P0 = position: colours by world position, as the render)"""
    me = o.data
    n = len(me.vertices)
    co = np.empty(n * 3, np.float32)
    me.vertices.foreach_get("co", co)
    made = []
    if "P0" not in me.attributes:
        me.attributes.new("P0", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", co)
        made.append("P0")
    if "N0" not in me.attributes:
        nr = np.empty(n * 3, np.float32)
        me.vertex_normals.foreach_get("vector", nr)
        me.attributes.new("N0", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", nr)
        made.append("N0")
    if "wedge" not in me.attributes:
        me.attributes.new("wedge", "FLOAT", "POINT").data.foreach_set("value", np.ones(n, np.float32))
        made.append("wedge")
    return made


def repack(o, px, margin_px=8):
    """Blender's island packer (concave shapes) over the part's own islands; kept only if it fills more"""
    me = o.data
    before = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[0].data.foreach_get("uv", before)
    f0 = uv_stats(o, px)["uv_fill"]
    try:
        for x in bpy.context.view_layer.objects:
            x.select_set(False)
        bpy.context.view_layer.objects.active = o
        o.select_set(True)
        bpy.context.scene.tool_settings.use_uv_select_sync = True
        bpy.ops.object.mode_set(mode="EDIT")
        bpy.ops.mesh.select_all(action="SELECT")
        bpy.ops.uv.pack_islands(rotate=True, scale=True, margin_method="FRACTION", margin=margin_px / px,
                                shape_method="CONCAVE")
        bpy.ops.object.mode_set(mode="OBJECT")
    except Exception as e:
        log("pack_islands", o.name, e)
        try:
            bpy.ops.object.mode_set(mode="OBJECT")
        except Exception:
            pass
    f1 = uv_stats(o, px)["uv_fill"]
    if f1 < f0 * 1.05:
        me.uv_layers[0].data.foreach_set("uv", before)
        return f0, f0
    return f0, f1


def step_round3(G, out, info):
    """repack near / mid; split far at FAR_R and re-unwrap; the floor's steep faces as cliff_tip; save the library"""
    objs = list(load_split(G, info))
    coll = export_coll(G)
    kd = route_kd(G)
    table = {r["object"]: r for r in info["split"]["table"]}
    split = info["split"]["of"]
    for o in [o for o in objs if o.get("band") in ("near", "mid")]:
        px = int(o.get("px", SPLIT_PX))
        f0, f1 = repack(o, px)
        st = uv_stats(o, px)
        table.setdefault(o.name, {}).update(st)
        table[o.name]["fill_before_repack"] = f0
        log("repack", o.name, f"fill {f0:.3f} -> {f1:.3f}", st)
    for o in [o for o in objs if o.get("band") == "far"]:
        nm = o["src_piece"]
        d, _ = route_dist(kd, face_centres(o))
        if (d >= FAR_R).any() and (d < FAR_R).any():
            f2 = new_obj(o.name + "2", o.data.copy(), coll)
            mesh_faces_keep(f2, d >= FAR_R)
            mesh_faces_keep(o, d < FAR_R)
            f2["src_piece"], f2["band"] = nm, "far2"
            objs.append(f2)
            split[nm] = split[nm] + [f2.name]
        for p in ([o] + ([f2] if (d >= FAR_R).any() and (d < FAR_R).any() else [])):
            band = p["band"]
            ensure_attrs(p)
            px, mpp_, nisl = chart_uv(p, FAR_DENS[band], SPLIT_PX)
            p["px"] = px
            f0, f1 = repack(p, px)
            st = uv_stats(p, px)
            row = dict(object=p.name, piece=nm, band=band, tris=tris(p), px=px, target_m_per_px=FAR_DENS[band], islands=nisl)
            row.update(st)
            table[p.name] = row
            log("far", p.name, row)
    # the floor's steep faces (rock in the render, owned by no piece: the hole at the tip)
    from mathutils.bvhtree import BVHTree
    walls = G["scene"].objects.get("walls_rock")
    rock = [o for o in G["MODEL_PIECES"] if o.name[len("mtn_"):] in set(G["WALL_INFO"].get("pieces", []))]
    vs, ps, off = [], [], 0
    for o in rock:
        vs += [v.co[:] for v in o.data.vertices]
        ps += [tuple(i + off for i in p.vertices) for p in o.data.polygons]
        off += len(o.data.vertices)
    tree = BVHTree.FromPolygons(vs, ps)

    def orphan(cen):
        near_ = route_dist(kd, cen)[0] < 600.0
        return np.array([bool(nr_) and tree.find_nearest(Vector(c_), 8.0)[0] is None for c_, nr_ in zip(cen, near_)], bool)
    cl, nq = crop_walls(G, walls, (-1e6, -1e6), (1e6, 1e6), coll, bpy.data.materials.new("cliff_tip"), "cliff_tip",
                        route_mask=orphan)
    if nq:
        cl["src_piece"], cl["band"] = "cliff_tip", "cliff"
        px, mpp_, nisl = chart_uv(cl, FAR_DENS["cliff"], SPLIT_PX)
        cl["px"] = px
        repack(cl, px)
        row = dict(object="cliff_tip", piece="(floor steep faces)", band="cliff", tris=tris(cl), px=px, target_m_per_px=0.12)
        row.update(uv_stats(cl, px))
        table["cliff_tip"] = row
        objs.append(cl)
        split["cliff_tip"] = ["cliff_tip"]
        log("cliff_tip", nq, "quads", row)
    for o in objs:
        if o.get("band") in ("near", "mid"):
            log("attrs", o.name, ensure_attrs(o))
    info["split"]["table"] = list(table.values())
    info["split"]["of"] = split
    lib = [o for o in objs]
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    G["_SPLIT_OBJS"] = objs
    with open(os.path.join(out, "split_table.json"), "w", encoding="utf-8") as fh:
        json.dump(info["split"]["table"], fh, indent=1, default=float)


def step_cliff2(G, out, info, thr=5.0):
    """round 4: cliff_tip again with the threshold below the pieces' crop (6 m): the rock 6..8 m from every piece fell
    between the two (the torn teeth at the tip). Overlap instead of a gap."""
    from mathutils.bvhtree import BVHTree
    objs = list(load_split(G, info))
    old = [o for o in objs if o.get("band") == "cliff"]
    for o in old:
        objs.remove(o)
        o.name = "cliff_tip_old"
    coll = export_coll(G)
    kd = route_kd(G)
    walls = G["scene"].objects.get("walls_rock")
    rock = [o for o in G["MODEL_PIECES"] if o.name[len("mtn_"):] in set(G["WALL_INFO"].get("pieces", []))]
    vs, ps, off = [], [], 0
    for o in rock:
        vs += [v.co[:] for v in o.data.vertices]
        ps += [tuple(i + off for i in p.vertices) for p in o.data.polygons]
        off += len(o.data.vertices)
    tree = BVHTree.FromPolygons(vs, ps)

    def orphan(cen):
        near_ = route_dist(kd, cen)[0] < 600.0
        return np.array([bool(nr_) and tree.find_nearest(Vector(c_), thr)[0] is None for c_, nr_ in zip(cen, near_)], bool)
    cl, nq = crop_walls(G, walls, (-1e6, -1e6), (1e6, 1e6), coll, bpy.data.materials.new("cliff_tip2"), "cliff_tip",
                        route_mask=orphan)
    cl["src_piece"], cl["band"] = "cliff_tip", "cliff"
    px, mpp_, nisl = chart_uv(cl, FAR_DENS["cliff"], SPLIT_PX)
    cl["px"] = px
    repack(cl, px)
    objs.append(cl)
    row = dict(object="cliff_tip", piece="(floor steep faces)", band="cliff", tris=tris(cl), px=px, target_m_per_px=0.12)
    row.update(uv_stats(cl, px))
    info["split"]["table"] = [r for r in info["split"]["table"] if r.get("object") != "cliff_tip"] + [row]
    log("cliff2", nq, "quads", row)
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    G["_SPLIT_OBJS"] = objs


def step_skirt(G, out, info, s_from=270.0, step=1.25, top_vert=8.0, lean=0.45):
    """the cliff round the tip rebuilt as one regular skirt (the coordinator, round 5 first item): the floor's own cut
    edge from s_from to the tip, smoothed and resampled every `step` m, hangs a regular quad grid (rows every `step`
    m) down to 20 m below the cloud sea: nearly vertical for top_vert m, then leaning out `lean` m per m. The render's
    rock form is applied as true displacement, faded to 0 over the top 2 m (it meets the grass edge exactly). UV:
    u = arc length, v = depth (no stretch). Replaces cliff_tip; the rock parts' faces right under the edge (within 6 m
    of the contour, down to 15 m below it: the torn teeth) are deleted."""
    import bake_far as BF
    from mathutils.kdtree import KDTree
    objs = list(load_split(G, info))
    coll = export_coll(G)
    kd = route_kd(G)
    sc = G["scene"]
    # ---- the contour: the floor's boundary near the tip
    fme = G["ob_near"].data
    co = np.empty(len(fme.vertices) * 3, np.float32)
    fme.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    bi = boundary_vert_idx(fme)
    d, ri = route_dist(kd, co[bi])
    keep = (ri >= s_from) & (d < 90.0)
    bset = set(bi[keep].tolist())
    ne = len(fme.edges)
    le = np.empty(len(fme.loops), np.int32)
    fme.loops.foreach_get("edge_index", le)
    cnt = np.bincount(le, minlength=ne)
    ev = np.empty(ne * 2, np.int32)
    fme.edges.foreach_get("vertices", ev)
    ev = ev.reshape(-1, 2)
    adj = {}
    for a, b in ev[cnt == 1]:
        a, b = int(a), int(b)
        if a in bset and b in bset:
            adj.setdefault(a, []).append(b)
            adj.setdefault(b, []).append(a)
    # the longest chain
    seen, chains = set(), []
    for st in adj:
        if st in seen:
            continue
        ends = [v for v in adj if len(adj[v]) == 1 and v not in seen]
        start = st
        # walk to an end first
        comp, stack = set(), [st]
        while stack:
            v = stack.pop()
            if v in comp:
                continue
            comp.add(v)
            stack += adj[v]
        e_ = [v for v in comp if len(adj[v]) == 1]
        start = e_[0] if e_ else st
        chain, prev, cur = [start], None, start
        while True:
            nx = [w for w in adj[cur] if w != prev and w not in chain]
            if not nx:
                break
            prev, cur = cur, nx[0]
            chain.append(cur)
        seen |= comp
        chains.append(chain)
    zb = G["CLOUD_SEA"]["z"] - 20.0
    strips = []          # every chain of the edge (both sides of the ridge, the front), each one strip
    for chain in [c_ for c_ in chains if len(c_) >= 15]:
        P = co[chain].astype(np.float64)
        for _ in range(3):         # smooth (no grid staircase)
            Q = P.copy()
            Q[2:-2] = (P[:-4] + P[1:-3] + P[2:-2] + P[3:-1] + P[4:]) / 5.0
            P = Q
        seg = np.linalg.norm(np.diff(P[:, :2], axis=0), axis=1)
        arc = np.concatenate([[0.0], np.cumsum(seg)])
        sa_ = np.arange(0.0, arc[-1] + 1e-6, step)
        if len(sa_) < 3:
            continue
        C_ = np.stack([np.interp(sa_, arc, P[:, i]) for i in range(3)], -1)
        T = np.gradient(C_[:, :2], axis=0)
        T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-6)
        Nh_ = np.stack([T[:, 1], -T[:, 0]], -1)
        _, rix = route_dist(kd, C_)
        rp = G["RPTS"][np.clip(rix, 0, len(G["RPTS"]) - 1)]
        Nh_ *= np.where((Nh_ * (C_[:, :2] - rp[:, :2])).sum(1) < 0, -1.0, 1.0)[:, None]
        strips.append((C_, Nh_, sa_))
    log("skirt: chains", [len(c_) for c_ in chains], "strips", [len(s_[0]) for s_ in strips])
    depth = float(max(np.max(s_[0][:, 2]) for s_ in strips) - zb)
    rows = int(math.ceil(depth / step)) + 1
    tt = np.arange(rows) * step
    outk = np.where(tt < top_vert, 0.5 + 0.08 * tt, 0.5 + 0.08 * top_vert + (tt - top_vert) * lean)
    Vs, faces, uvs, tvs, base, uoff = [], [], [], [], 0, 0.0
    for C_, Nh_, sa_ in strips:
        V_ = np.zeros((len(C_), rows, 3), np.float32)
        V_[:, :, :2] = C_[:, None, :2] + Nh_[:, None, :] * outk[None, :, None]
        V_[:, :, 2] = C_[:, None, 2] - tt[None, :]
        Vs.append(V_.reshape(-1, 3))
        nc_ = len(C_)
        m_ = nc_ // 2
        e1 = V_[m_, 1] - V_[m_, 0]          # down the column
        e2 = V_[m_ + 1, 0] - V_[m_, 0]      # along the contour
        nn = np.cross(e1, e2)               # the normal of (a, a+1, a+rows+1, a+rows)
        flip = float(nn[0] * Nh_[m_, 0] + nn[1] * Nh_[m_, 1]) < 0
        for i in range(nc_ - 1):
            for j in range(rows - 1):
                a = base + i * rows + j
                f_ = (a, a + 1, a + rows + 1, a + rows)
                faces.append(f_[::-1] if flip else f_)
        uvs.append(np.stack([np.repeat(sa_ + uoff, rows), np.tile(tt, nc_)], -1))
        tvs.append(np.tile(tt, nc_))
        base += nc_ * rows
        uoff += sa_[-1] + 4.0
    V = np.concatenate(Vs)
    UVm = np.concatenate(uvs)
    L = uoff
    C = np.concatenate([s_[0] for s_ in strips])
    me = bpy.data.meshes.new("cliff_tip")
    me.from_pydata([tuple(v) for v in V], [], faces)
    me.update()
    me.shade_smooth()
    tv = np.concatenate(tvs).astype(np.float32)
    me.attributes.new("P0", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", V.ravel())
    nr = np.empty(len(V) * 3, np.float32)
    me.vertex_normals.foreach_get("vector", nr)
    me.attributes.new("N0", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", nr)
    w = np.clip(tv / 2.0, 0, 1)
    me.attributes.new("wedge", "FLOAT", "POINT").data.foreach_set("value", (w * w * (3 - 2 * w)).astype(np.float32))
    for o in [o for o in objs if o.get("band") == "cliff"]:
        objs.remove(o)
        o.name = "cliff_tip_old2"
    sk = new_obj("cliff_tip", me, coll)
    # ---- the rock form as true displacement (the bake of form into vertex colours, as the near parts)
    me.materials.append(form_material(G))
    ca = me.color_attributes.new("form", "FLOAT_COLOR", "POINT")
    me.color_attributes.active_color = ca
    setup_bake_scene(G)
    for x in bpy.context.view_layer.objects:
        x.select_set(False)
    sk.hide_render = False
    sk.select_set(True)
    bpy.context.view_layer.objects.active = sk
    sc.cycles.samples = 1
    bpy.ops.object.bake(type="EMIT", target="VERTEX_COLORS")
    cv = np.empty(len(V) * 4, np.float32)
    me.color_attributes["form"].data.foreach_get("color", cv)
    h = cv.reshape(-1, 4)[:, 0] * 80.0 - 40.0
    me.vertices.foreach_set("co", (V + nr.reshape(-1, 3) * h[:, None]).astype(np.float32).ravel())
    me.update()
    for c_ in list(me.color_attributes):
        me.color_attributes.remove(c_)
    me.materials.clear()
    # ---- UV: u = arc, v = depth, one square scale
    S = max(L, depth) * 1.02
    uvv = (UVm / S + 0.01).astype(np.float32)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", uvv[vi].ravel())
    px = 4096
    sk["src_piece"], sk["band"], sk["px"] = "cliff_tip", "cliff", px
    objs.append(sk)
    st = uv_stats(sk, px)
    row = dict(object="cliff_tip", piece="(skirt round the tip)", band="cliff", tris=tris(sk), px=px, target_m_per_px=0.12,
               contour_m=round(float(L), 1), depth_m=round(depth, 1))
    row.update(st)
    info["split"]["table"] = [r for r in info["split"]["table"] if r.get("object") != "cliff_tip"] + [row]
    log("skirt", row, "form", float(h.min()), float(h.max()))
    # ---- the torn teeth under the edge: rock part faces within 6 m of the contour (horizontally), down to 15 m
    ck = KDTree(len(C))
    for i, c_ in enumerate(C):
        ck.insert((float(c_[0]), float(c_[1]), 0.0), i)
    ck.balance()
    for o in objs:
        if o.get("band") not in ("near", "mid", "far", "far2") or o is sk:
            continue
        fc = face_centres(o)
        kill = np.zeros(len(fc), bool)
        for k, c_ in enumerate(fc):
            _, i, dd = ck.find((float(c_[0]), float(c_[1]), 0.0))
            if dd < 6.0 and c_[2] > C[i, 2] - 15.0:
                kill[k] = True
        if kill.any():
            mesh_faces_keep(o, ~kill)
            log("skirt: removed", int(kill.sum()), "faces from", o.name)
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    G["_SPLIT_OBJS"] = objs


def _uv_top_params(co_turned, pad=0.01):
    """model_bake.unwrap_top_square's mapping, as numbers (the exported floor is unwrapped on the turned copy)"""
    lo, hi = co_turned.min(0), co_turned.max(0)
    sx, sy = max(hi[0] - lo[0], 1e-3), max(hi[1] - lo[1], 1e-3)
    sx, sy = max(sx, sy / 2.0), max(sy, sx / 2.0)
    return lo, sx / (1.0 - 2 * pad), sy / (1.0 - 2 * pad), pad


def step_tip5(G, out, info, s_from=270.0, step_down=1.25, lean=0.3):
    """round 6 (closed by construction): trim the floor's steep faces and slivers outside the walkable width, smooth
    its open edge (horizontal Laplacian, heights re-sampled), and hang the skirt from THOSE boundary vertices (the
    top row is the same coordinates), outward along a smoothed normal field; rock faces inside / just outside the
    skirt are deleted. The floor keeps its UV mapping (floor_day stays valid)."""
    import bmesh
    from mathutils.kdtree import KDTree
    objs = list(load_split(G, info))
    coll = export_coll(G)
    kd = route_kd(G)
    sc = G["scene"]
    H = G["height"]
    src = G["ob_near"].data
    fl = new_obj("floor_trim", src.copy(), coll)
    me = fl.data
    for c_ in list(me.color_attributes):
        me.color_attributes.remove(c_)
    n = len(me.vertices)
    co = np.empty(n * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    lo, sx, sy, pad = _uv_top_params(-co[:, :2])          # the turned copy's (x, y) = (-x, -y)

    def uv_of(xy):
        return np.stack([pad + (-xy[:, 0] - lo[0]) / sx, pad + (-xy[:, 1] - lo[1]) / sy], -1)
    # ---- 1. trim
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.normal_update()
    bm.faces.ensure_lookup_table()
    fcen = np.array([f.calc_center_median()[:] for f in bm.faces])
    fnz = np.array([f.normal.z for f in bm.faces])
    edge_d, _ = floor_edge(G, fcen[:, 0], fcen[:, 1])
    steep = fnz < 0.6
    conflict = int((steep & (edge_d <= 0)).sum())
    kill = steep & (edge_d > 0)
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.nonzero(kill)[0]], context="FACES")
    removed = int(kill.sum())
    for _ in range(3):        # slivers on the edge (aspect > 6)
        bm.faces.ensure_lookup_table()
        sl = []
        for f in bm.faces:
            if not any(e.is_boundary for e in f.edges):
                continue
            ls_ = [e.calc_length() for e in f.edges]
            if max(ls_) / max(min(ls_), 1e-6) > 6.0 or f.normal.z < 0.6:
                c = f.calc_center_median()
                if floor_edge(G, np.array([c.x]), np.array([c.y]))[0][0] > 0:
                    sl.append(f)
        if not sl:
            break
        bmesh.ops.delete(bm, geom=sl, context="FACES")
        removed += len(sl)
    # the largest connected piece only
    bm.faces.ensure_lookup_table()
    seen, comps = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        comp, stack = [], [f]
        seen.add(f.index)
        while stack:
            g = stack.pop()
            comp.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        comps.append(comp)
    comps.sort(key=len, reverse=True)
    small = [f for c_ in comps[1:] for f in c_]
    if small:
        bmesh.ops.delete(bm, geom=small, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    # ---- 2. smooth the open edge (horizontal), heights re-sampled; one inner ring relaxed
    bm.verts.ensure_lookup_table()
    bverts = [v for v in bm.verts if v.is_boundary]
    for _ in range(3):
        newp = {}
        for v in bverts:
            nb = [e.other_vert(v) for e in v.link_edges if e.is_boundary]
            if len(nb) == 2:
                newp[v] = (v.co.xy * 0.5 + (nb[0].co.xy + nb[1].co.xy) * 0.25)
        for v, p in newp.items():
            v.co.x, v.co.y = p.x, p.y
    bset = set(bverts)
    inner = set()
    for v in bverts:
        for e in v.link_edges:
            w = e.other_vert(v)
            if w not in bset:
                inner.add(w)
    for v in inner:
        nb = [e.other_vert(v) for e in v.link_edges]
        avg = sum((w.co.xy for w in nb), v.co.xy * 0.0) / len(nb)
        v.co.x, v.co.y = 0.5 * v.co.x + 0.5 * avg.x, 0.5 * v.co.y + 0.5 * avg.y
    moved = list(bset | inner)
    xy = np.array([v.co.xy[:] for v in moved])
    zz = H(xy[:, 0].astype(np.float64), xy[:, 1].astype(np.float64))
    for v, z in zip(moved, zz):
        v.co.z = float(z)
    bm.to_mesh(me)
    bm.free()
    me.update()
    # the UV: the same top-down mapping as before (floor_day stays valid)
    n = len(me.vertices)
    co = np.empty(n * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv_of(co[vi, :2]).astype(np.float32).ravel())
    log("tip5 floor:", removed, "faces trimmed;", conflict, "steep faces inside the walkable width kept")
    # ---- 3. the skirt from the boundary vertices of the tip section
    bi = boundary_vert_idx(me)
    d, ri = route_dist(kd, np.column_stack([co[bi, 0], co[bi, 1], co[bi, 2]]))
    sel = set(bi[(ri >= s_from) & (d < 90.0)].tolist())
    ne = len(me.edges)
    le = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("edge_index", le)
    cnt = np.bincount(le, minlength=ne)
    ev = np.empty(ne * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape(-1, 2)
    adj = {}
    for a, b in ev[cnt == 1]:
        a, b = int(a), int(b)
        if a in sel and b in sel:
            adj.setdefault(a, []).append(b)
            adj.setdefault(b, []).append(a)
    chains, seen = [], set()
    for st in list(adj):
        if st in seen:
            continue
        comp, stack = set(), [st]
        while stack:
            v = stack.pop()
            if v in comp:
                continue
            comp.add(v)
            stack += adj[v]
        ends = [v for v in comp if len(adj[v]) == 1]
        start = ends[0] if ends else st
        chain, prev, cur = [start], None, start
        while True:
            nx = [w for w in adj[cur] if w != prev and w not in chain]
            if not nx:
                break
            prev, cur = cur, nx[0]
            chain.append(cur)
        if not ends and len(adj[chain[-1]]) == 2 and chain[0] in adj[chain[-1]]:
            chain.append(chain[0])          # closed loop
        seen |= comp
        if len(chain) >= 4:
            chains.append(chain)
    zb = G["CLOUD_SEA"]["z"] - 20.0
    Vs, faces, uvs, tvs, base, uoff = [], [], [], [], 0, 0.0
    allC, allN = [], []
    for chain in chains:
        C_ = co[chain]
        T = np.gradient(C_[:, :2], axis=0)
        T /= np.maximum(np.linalg.norm(T, axis=1, keepdims=True), 1e-9)
        N_ = np.stack([T[:, 1], -T[:, 0]], -1)
        _, rix = route_dist(kd, C_)
        rp = G["RPTS"][np.clip(rix, 0, len(G["RPTS"]) - 1)]
        N_ *= np.where((N_ * (C_[:, :2] - rp[:, :2])).sum(1) < 0, -1.0, 1.0)[:, None]
        for _ in range(15):                 # a smooth outward field
            M = N_.copy()
            M[1:-1] = 0.25 * N_[:-2] + 0.5 * N_[1:-1] + 0.25 * N_[2:]
            N_ = M / np.maximum(np.linalg.norm(M, axis=1, keepdims=True), 1e-9)
        # concave corners: neighbours' normals converge -> less lean
        conv = np.ones(len(C_))
        conv[1:-1] = np.clip(0.5 + 0.5 * (N_[:-2] * N_[2:]).sum(1), 0.3, 1.0)
        depth = float(C_[:, 2].max() - zb)
        rows = int(math.ceil(depth / step_down)) + 1
        tt = np.arange(rows) * step_down
        V_ = np.zeros((len(C_), rows, 3), np.float64)
        outk = np.where(tt > 0, 0.3 + tt * lean, 0.0)
        V_[:, :, :2] = C_[:, None, :2] + N_[:, None, :] * (outk[None, :] * conv[:, None])[:, :, None]
        V_[:, :, 2] = C_[:, None, 2] - tt[None, :]
        V_[:, 0, :] = C_                                  # the top row: the floor's own vertices, exactly
        nc_ = len(C_)
        m_ = nc_ // 2
        nn = np.cross(V_[m_, 1] - V_[m_, 0], V_[min(m_ + 1, nc_ - 1), 0] - V_[m_, 0])
        flip = float(nn[0] * N_[m_, 0] + nn[1] * N_[m_, 1]) < 0
        for i in range(nc_ - 1):
            for j in range(rows - 1):
                a = base + i * rows + j
                f_ = (a, a + 1, a + rows + 1, a + rows)
                faces.append(f_[::-1] if flip else f_)
        arc = np.concatenate([[0.0], np.cumsum(np.linalg.norm(np.diff(C_[:, :2], axis=0), axis=1))])
        Vs.append(V_.reshape(-1, 3))
        uvs.append(np.stack([np.repeat(arc + uoff, rows), np.tile(tt, nc_)], -1))
        tvs.append(np.tile(tt, nc_))
        base += nc_ * rows
        uoff += arc[-1] + 4.0
        allC.append(C_)
        allN.append(N_)
    V = np.concatenate(Vs)
    sm = bpy.data.meshes.new("cliff_tip")
    sm.from_pydata([tuple(v) for v in V], [], faces)
    sm.update()
    sm.shade_smooth()
    tv = np.concatenate(tvs)
    sm.attributes.new("P0", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", V.astype(np.float32).ravel())
    nr = np.empty(len(V) * 3, np.float32)
    sm.vertex_normals.foreach_get("vector", nr)
    sm.attributes.new("N0", "FLOAT_VECTOR", "POINT").data.foreach_set("vector", nr)
    w = np.clip((tv - 2.0) / 2.0, 0, 1)            # 0 over the top 2 m, full from 4 m
    sm.attributes.new("wedge", "FLOAT", "POINT").data.foreach_set("value", (w * w * (3 - 2 * w)).astype(np.float32))
    for o in [o for o in objs if o.get("band") == "cliff"]:
        objs.remove(o)
        o.name = "cliff_tip_old3"
    sk = new_obj("cliff_tip", sm, coll)
    sm.materials.append(form_material(G))
    ca = sm.color_attributes.new("form", "FLOAT_COLOR", "POINT")
    sm.color_attributes.active_color = ca
    setup_bake_scene(G)
    for x in bpy.context.view_layer.objects:
        x.select_set(False)
    sk.hide_render = False
    sk.select_set(True)
    bpy.context.view_layer.objects.active = sk
    sc.cycles.samples = 1
    bpy.ops.object.bake(type="EMIT", target="VERTEX_COLORS")
    cv = np.empty(len(V) * 4, np.float32)
    sm.color_attributes["form"].data.foreach_get("color", cv)
    h = (cv.reshape(-1, 4)[:, 0] * 80.0 - 40.0) * (tv > 2.0)
    newV = V + nr.reshape(-1, 3) * h[:, None]
    newV[tv == 0] = V[tv == 0]                     # the top row stays the floor's vertices, bit for bit
    sm.vertices.foreach_set("co", newV.astype(np.float32).ravel())
    sm.update()
    for c_ in list(sm.color_attributes):
        sm.color_attributes.remove(c_)
    sm.materials.clear()
    UVm = np.concatenate(uvs)
    S = max(uoff, float(tv.max())) * 1.02
    svi = np.empty(len(sm.loops), np.int32)
    sm.loops.foreach_get("vertex_index", svi)
    sm.uv_layers.new(name="UVMap").data.foreach_set("uv", (UVm[svi] / S + 0.01).astype(np.float32).ravel())
    sk["src_piece"], sk["band"], sk["px"] = "cliff_tip", "cliff", 4096
    objs.append(sk)
    # checks: flipped faces, stretch
    pn = np.empty(len(sm.polygons) * 3, np.float32)
    sm.polygons.foreach_get("normal", pn)
    fcs = face_centres_me(sm)
    C_all, N_all = np.concatenate(allC), np.concatenate(allN)
    ck = KDTree(len(C_all))
    for i, c_ in enumerate(C_all):
        ck.insert((float(c_[0]), float(c_[1]), 0.0), i)
    ck.balance()
    idx = np.array([ck.find((float(c_[0]), float(c_[1]), 0.0))[1] for c_ in fcs])
    flipped = int(((pn.reshape(-1, 3)[:, :2] * N_all[idx]).sum(1) < 0).sum())
    st = uv_stats(sk, 4096)
    row = dict(object="cliff_tip", piece="(skirt from the floor's edge)", band="cliff", tris=tris(sk), px=4096,
               target_m_per_px=0.12, flipped_faces=flipped, chains=[len(c_) for c_ in chains])
    row.update(st)
    info["split"]["table"] = [r for r in info["split"]["table"] if r.get("object") != "cliff_tip"] + [row]
    log("tip5 skirt", row)
    # ---- rock faces inside the skirt or within 1 m outside it: deleted (round 6b: only where the ground outside
    # the edge falls away: at a wall's foot the ground outside rises and the rock there must stay)
    po = C_all[:, :2] + N_all * 6.0
    rise = H(po[:, 0].astype(np.float64), po[:, 1].astype(np.float64)) > C_all[:, 2] + 1.0
    log("tip5: edge points at a wall's foot (no deletion there):", int(rise.sum()), "of", len(rise))
    for o in objs:
        if o.get("band") not in ("near", "mid", "far", "far2") or o is sk:
            continue
        fc = face_centres(o)
        kill = np.zeros(len(fc), bool)
        for k, c_ in enumerate(fc):
            _, i, dd = ck.find((float(c_[0]), float(c_[1]), 0.0))
            if dd > 25.0 or rise[i]:
                continue
            t_ = C_all[i, 2] - c_[2]
            if t_ < -1.0 or t_ > 12.0:          # only the teeth zone just under the edge (not the walls' feet)
                continue
            off = (c_[0] - C_all[i, 0]) * N_all[i, 0] + (c_[1] - C_all[i, 1]) * N_all[i, 1]
            if -3.0 < off < 0.3 + max(t_, 0.0) * lean + 1.0:
                kill[k] = True
        if kill.any():
            mesh_faces_keep(o, ~kill)
            log("tip5: removed", int(kill.sum()), "faces from", o.name)
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    G["_SPLIT_OBJS"] = objs
    G["_FLOOR_TRIM"] = fl
    bpy.data.libraries.write(os.path.join(G["args"].out, "floor_trim.blend"), {fl}, fake_user=True)


TIP_S, TIP_D, TIP_BELOW = 150.0, 220.0, 30.0   # (round 10e: 250 -> 150, the s 250 boundary cut through spur_2 in plain view of the tip)
# TIP_S, TIP_D, TIP_BELOW = 250.0, 220.0, 30.0   # (TIP_D 140 -> 220: the leaks 150-200 m right of the walk)     # round 10: tip_block = s >= TIP_S, <= TIP_D m off the walk,
# down to TIP_BELOW m under the cloud sea


def _route_kd2(G):
    if G.get("_RKD2") is None:
        from mathutils.kdtree import KDTree
        rp = G["RPTS"]
        kd = KDTree(len(rp))
        for i in range(len(rp)):
            kd.insert((float(rp[i, 0]), float(rp[i, 1]), 0.0), i)
        kd.balance()
        G["_RKD2"] = kd
    return G["_RKD2"]


def tip_inner(G, P):
    """how far (m) inside the tip_block region points are: min(s - TIP_S, TIP_D - d, z - zcut); < 0 = outside"""
    kd = _route_kd2(G)
    P = np.asarray(P, np.float64).reshape(-1, 3)
    res = [kd.find((float(p[0]), float(p[1]), 0.0)) for p in P]
    s = np.array([G["RS"][r[1]] for r in res])
    d = np.array([r[2] for r in res])
    zc = G["CLOUD_SEA"]["z"] - TIP_BELOW
    return np.minimum(np.minimum(s - TIP_S, TIP_D - d), P[:, 2] - zc)


def route_d2(G, c):
    return _route_kd2(G).find((float(c[0]), float(c[1]), 0.0))[2]


def near60_mpp(G, o, px):
    """m per texel (median and worst 1 %, by area) of the faces within 60 m of the walk"""
    me = o.data
    me.calc_loop_triangles()
    nt = len(me.loop_triangles)
    tv = np.empty(nt * 3, np.int32)
    me.loop_triangles.foreach_get("vertices", tv)
    tl = np.empty(nt * 3, np.int32)
    me.loop_triangles.foreach_get("loops", tl)
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)[tv.reshape(-1, 3)]
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)[tl.reshape(-1, 3)] * px
    a3 = 0.5 * np.linalg.norm(np.cross(co[:, 1] - co[:, 0], co[:, 2] - co[:, 0]), axis=1)
    d1, d2 = uv[:, 1] - uv[:, 0], uv[:, 2] - uv[:, 0]
    auv = 0.5 * np.abs(d1[:, 0] * d2[:, 1] - d1[:, 1] * d2[:, 0])
    cen = co.mean(axis=1)
    near = np.array([route_d2(G, c) < 60.0 for c in cen]) & (a3 > 1e-6) & (auv > 1e-9)
    if not near.any():
        return None
    mpp = np.sqrt(a3[near] / auv[near])
    w = a3[near]
    o_ = np.argsort(mpp)
    cw = np.cumsum(w[o_]) / w.sum()
    return dict(median=round(float(mpp[o_][np.searchsorted(cw, 0.5)]), 3),
                p99=round(float(mpp[o_][min(np.searchsorted(cw, 0.99), len(o_) - 1)]), 3),
                area_m2=round(float(w.sum()), 0))


def load_floor_trim(G):
    if G.get("_FLOOR_TRIM") is not None:
        return G["_FLOOR_TRIM"]
    path = os.path.join(G["args"].out, "floor_trim.blend")
    if not os.path.exists(path):          # round 10: the floor is the untrimmed one again (the cut near terrain)
        return G["ob_near"]
    with bpy.data.libraries.load(path) as (s_, d_):
        d_.objects = list(s_.objects)
    o = d_.objects[0]
    export_coll(G).objects.link(o)
    G["_FLOOR_TRIM"] = o
    return o


def chart_uv8(ob, weight_fn, margin_px=8, px=4096):
    """round 10 UV: faces grouped by their normal's horizontal direction (8 sectors of 45 deg; seen from the side:
    u along the sector's tangent, v = height) or from above (normal z > 0.7); islands = connected faces of one
    group; each island scaled by weight_fn(its centre) (near the walk bigger); packed by Blender (concave)"""
    me = ob.data
    n = len(me.polygons)
    pn = np.empty(n * 3, np.float32)
    me.polygons.foreach_get("normal", pn)
    pn = pn.reshape(-1, 3)
    lt = np.empty(n, np.int32)
    me.polygons.foreach_get("loop_total", lt)
    lp = np.repeat(np.arange(n), lt)
    co = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    le = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("edge_index", le)
    ang = np.arctan2(pn[:, 1], pn[:, 0])
    sector = np.round(ang / (math.pi / 4)).astype(int) % 8
    chart = np.where(pn[:, 2] > 0.7, 8, sector)
    # neighbour vote (two rounds) against confetti
    ne = len(me.edges)
    first = np.full(ne, -1, np.int64)
    second = np.full(ne, -1, np.int64)
    for li in range(len(le)):
        e = le[li]
        f = lp[li]
        if first[e] < 0:
            first[e] = f
        elif first[e] != f:
            second[e] = f
    m2 = second >= 0
    f1, f2 = first[m2], second[m2]
    for _ in range(2):
        votes = np.zeros((n, 9), np.float32)
        np.add.at(votes, (f1, chart[f2]), 1.0)
        np.add.at(votes, (f2, chart[f1]), 1.0)
        votes[np.arange(n), chart] += 1.5
        chart = np.argmax(votes, axis=1)
    parent = np.arange(n)

    def findr(a):
        while parent[a] != a:
            parent[a] = parent[parent[a]]
            a = parent[a]
        return a
    same = chart[f1] == chart[f2]
    for a, b in zip(f1[same], f2[same]):
        ra, rb = findr(a), findr(b)
        if ra != rb:
            parent[ra] = rb
    root = np.array([findr(i) for i in range(n)])
    P = co[vi]
    lc = chart[lp]
    th = lc * (math.pi / 4)
    tx, ty = -np.sin(th), np.cos(th)
    U_ = np.where(lc == 8, P[:, 0], P[:, 0] * tx + P[:, 1] * ty)
    V_ = np.where(lc == 8, P[:, 1], P[:, 2])
    lr = root[lp]
    isl, inv_ = np.unique(lr, return_inverse=True)
    fc = np.empty(n * 3, np.float64)
    me.polygons.foreach_get("center", fc)
    fc = fc.reshape(-1, 3)
    icen = np.zeros((len(isl), 3))
    cnt = np.zeros(len(isl))
    finv = np.searchsorted(isl, root)
    np.add.at(icen, finv, fc)
    np.add.at(cnt, finv, 1)
    icen /= cnt[:, None]
    w = np.array([weight_fn(c) for c in icen])
    umin = np.full(len(isl), np.inf)
    vmin = np.full(len(isl), np.inf)
    np.minimum.at(umin, inv_, U_)
    np.minimum.at(vmin, inv_, V_)
    U2 = (U_ - umin[inv_]) * w[inv_]
    V2 = (V_ - vmin[inv_]) * w[inv_]
    # a rough grid of islands before the packer (it only needs them apart)
    off = np.zeros((len(isl), 2))
    wmax = np.zeros(len(isl))
    hmax = np.zeros(len(isl))
    np.maximum.at(wmax, inv_, U2)
    np.maximum.at(hmax, inv_, V2)
    x = y = row = 0.0
    W0 = math.sqrt(max((wmax + 1) @ (hmax + 1), 1.0)) * 1.5
    for i in np.argsort(-hmax):
        if x + wmax[i] > W0:
            x, y, row = 0.0, y + row + 1.0, 0.0
        off[i] = (x, y)
        x += wmax[i] + 1.0
        row = max(row, hmax[i])
    S = max(W0, y + row + 1.0)
    uv = np.stack([(U2 + off[inv_, 0]) / S, (V2 + off[inv_, 1]) / S], -1).astype(np.float32)
    while me.uv_layers:
        me.uv_layers.remove(me.uv_layers[0])
    me.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.ravel())
    f0, f1_ = repack(ob, px, margin_px)
    return len(isl), f0, f1_


def step_tipblock(G, out, info):
    """round 10 (the coordinator, 11-21): the cliffs round the tip from the ORIGINAL terrain grid, not from parts.
    tip_block = the faces of the rebuilt (same generator, bit-identical) near terrain inside the tip region that the
    floor does not use (owned by rock, or the floor's steep faces); they share the floor's own vertices along the
    cliff top. Tall faces are cut by horizontal planes every 1.5 m (the edges shared with the floor are left alone:
    no T junction). No displacement: the strata are the bake's bump and colour. Split into tip_block_l / _r (one
    4096 each). The near / mid / far parts' faces deeper than 10 m inside the region are deleted (a 10 m overlap band
    is kept), slivers (aspect > 6) in the band too; cliff_tip and cliff_curtain leave the library."""
    import bmesh
    objs = list(load_split(G, info))
    coll = export_coll(G)
    sc = G["scene"]
    # ---- the original grid again
    O, _, _ = G["terrain_mesh"]("tip_src", G["graded"](G["NEAR_X"][0], G["NEAR_X"][1], -160, 160, 2.0, 10.0, 1.04),
                                G["graded"](G["NEAR_Y"][0], G["NEAR_Y"][1], -80, 420, 2.0, 8.0, 1.03))
    coll.objects.link(O)
    me = O.data
    nf = len(me.polygons)
    own = np.empty(len(me.vertices), np.int32)
    me.attributes["own"].data.foreach_get("value", own)
    lt = np.empty(nf, np.int32)
    me.polygons.foreach_get("loop_total", lt)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    Q = vi.reshape(-1, 4)
    near_dead = np.zeros(nf, bool)
    nd_ = list(G["WALL_INFO"].get("near_dead", set()))
    if nd_:
        near_dead[np.array(nd_)] = True
    dead = (own[Q] != -1).all(axis=1) | near_dead          # exactly build_model's rule: not the floor
    co = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    fc = face_centres(O)
    fc[:, 2] = co[Q][:, :, 2].max(axis=1)   # a face counts by its TOP (the tip's cliff faces drop 400 m: centre under the cut)
    inner = tip_inner(G, fc)
    sel = dead & (inner >= 0.0)
    # the floor's vertices (to keep their edges whole)
    floor_v = np.zeros(len(co), bool)
    floor_v[Q[~dead].ravel()] = True
    log("tipblock: region faces", int((inner >= 0).sum()), "of which not floor", int(sel.sum()))
    # ---- keep only the tip_block faces; cut tall faces horizontally
    fa = me.attributes.new("isfloorv", "INT", "POINT")
    fa.data.foreach_set("value", floor_v.astype(np.int32))
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    bmesh.ops.delete(bm, geom=[bm.faces[i] for i in np.nonzero(~sel)[0]], context="FACES")
    bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
    fl_lay = bm.verts.layers.int.get("isfloorv")
    zs = [v.co.z for v in bm.verts]
    zcut = G["CLOUD_SEA"]["z"] - TIP_BELOW
    z0, z1 = max(math.floor(min(zs) / 1.5) * 1.5, math.floor(zcut / 1.5) * 1.5), max(zs)   # (no cuts under the cloud)
    ncut = 0
    for z in np.arange(z0 + 0.75, z1, 1.5):
        edges = [e for e in bm.edges if not (e.verts[0][fl_lay] and e.verts[1][fl_lay])
                 and (e.verts[0].co.z - z) * (e.verts[1].co.z - z) < 0]
        if not edges:
            continue
        faces = list({f for e in edges for f in e.link_faces})
        geom = faces + [e for f in faces for e in f.edges if not (e.verts[0][fl_lay] and e.verts[1][fl_lay])]
        bmesh.ops.bisect_plane(bm, geom=list(set(geom)), dist=1e-4, plane_co=(0.0, 0.0, float(z)),
                               plane_no=(0.0, 0.0, 1.0))
        ncut += 1
    bmesh.ops.triangulate(bm, faces=bm.faces[:], quad_method="BEAUTY", ngon_method="BEAUTY")
    tb = bpy.data.meshes.new("tip_block_all")
    bm.to_mesh(tb)
    bm.free()
    tb.update()
    for c_ in list(tb.color_attributes):
        tb.color_attributes.remove(c_)
    for a_ in [a_.name for a_ in tb.attributes if a_.name in ("own", "isfloorv", "mA", "fc", "tl", "ts", "mB")]:
        try:
            tb.attributes.remove(tb.attributes[a_])
        except Exception:
            pass
    tb.materials.clear()
    bpy.data.objects.remove(O, do_unlink=True)
    log("tipblock: cut by", ncut, "planes ->", len(tb.polygons), "tris")
    # ---- left / right of the walk
    allo = bpy.data.objects.new("tip_block_all", tb)
    coll.objects.link(allo)
    fcen = face_centres(allo)
    kd = _route_kd2(G)
    side = []
    for c_ in fcen:
        _, i, _ = kd.find((float(c_[0]), float(c_[1]), 0.0))
        p = G["RPTS"][i]
        t = G["RTAN"][min(i, len(G["RTAN"]) - 1)]
        side.append(t[0] * (c_[1] - p[1]) - t[1] * (c_[0] - p[0]))     # + = left of the walk
    side = np.array(side)
    for o in [o for o in objs if o.get("band") in ("cliff", "curtain", "tipblock")]:
        objs.remove(o)
        o.name = o.name + "_gone"
    rows = []
    for nm, m_ in (("tip_block_l", side >= 0), ("tip_block_r", side < 0)):
        if not m_.any():
            continue
        o = new_obj(nm, tb.copy(), coll)
        mesh_faces_keep(o, m_)
        bm = bmesh.new()
        bm.from_mesh(o.data)
        bmesh.ops.delete(bm, geom=[v for v in bm.verts if not v.link_faces], context="VERTS")
        bm.to_mesh(o.data)
        bm.free()
        ensure_attrs(o)
        nisl, f0, f1_ = chart_uv8(o, lambda c_: (lambda d_: 1.0 if d_ < 60.0 else 0.5 if d_ < 120.0 else 0.28)(route_d2(G, c_)))
        o["src_piece"], o["band"], o["px"] = "tip_block", "tipblock", 4096
        st = uv_stats(o, 4096)
        near60 = near60_mpp(G, o, 4096)
        objs.append(o)
        row = dict(object=nm, tris=tris(o), islands=nisl, fill=round(f1_, 3), near60=near60, **st)
        rows.append(row)
        log("tipblock", row)
    bpy.data.objects.remove(allo, do_unlink=True)
    info.setdefault("tipblock", {})["rows"] = rows
    # ---- the parts: faces deeper than 10 m in the region go; slivers in the 10 m band go
    for o in objs:
        if o.get("band") not in ("near", "mid", "far", "far2"):
            continue
        fcs = face_centres(o)
        inn = tip_inner(G, fcs)
        kill = inn > 10.0
        band = (inn >= 0.0) & ~kill
        if band.any():
            bm = bmesh.new()
            bm.from_mesh(o.data)
            bm.faces.ensure_lookup_table()
            for i in np.nonzero(band)[0]:
                ls_ = [e.calc_length() for e in bm.faces[i].edges]
                if max(ls_) / max(min(ls_), 1e-6) > 6.0:
                    kill[i] = True
            bm.free()
        if kill.any():
            mesh_faces_keep(o, ~kill)
            log("tipblock: removed", int(kill.sum()), "faces from", o.name)
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    G["_SPLIT_OBJS"] = objs
    # the floor: the untrimmed one again (its cut edge is what tip_block meets)
    ft = os.path.join(G["args"].out, "floor_trim.blend")
    if os.path.exists(ft):
        os.replace(ft, os.path.join(G["args"].out, "floor_trim_old.blend"))
    G["_FLOOR_TRIM"] = None


SEAM_MOVES = "tip_seam_moves.npz"


def _apply_moves(me, old, new, tol=1e-3):
    """move the vertices of mesh `me` that sit at `old` (n, 3) to `new` (same order); returns how many moved"""
    if len(old) == 0:
        return 0
    from mathutils.kdtree import KDTree
    kd = KDTree(len(old))
    for i, p in enumerate(old):
        kd.insert(tuple(float(x) for x in p), i)
    kd.balance()
    n = len(me.vertices)
    co = np.empty(n * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    moved = 0
    for k in range(n):
        _, i, d = kd.find(tuple(co[k]))
        if d is not None and d < tol:
            co[k] = new[i]
            moved += 1
    me.vertices.foreach_set("co", co.astype(np.float32).ravel())
    me.update()
    return moved


def step_seam_smooth(G, out, info, iters=20):
    """round 10b: the floor's open edge round the tip zigzags along its grid (the floor and tip_block share it). The
    shared edge vertices are smoothed horizontally (heights kept) and moved identically in the floor (the cut near
    terrain, in memory) and in tip_block: the seam stays closed. The moves go to SEAM_MOVES (seam_apply redoes them)"""
    me = G["ob_near"].data
    n = len(me.vertices)
    co = np.empty(n * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    ne = len(me.edges)
    le = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("edge_index", le)
    cnt = np.bincount(le, minlength=ne)
    ev = np.empty(ne * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape(-1, 2)
    bed = ev[cnt == 1]
    bv = np.unique(bed.ravel())
    inn = tip_inner(G, co[bv])
    sel = set(bv[inn >= -5.0].tolist())
    nb = {}
    for a, b in bed:
        a, b = int(a), int(b)
        if a in sel and b in sel:
            nb.setdefault(a, []).append(b)
            nb.setdefault(b, []).append(a)
    xy = {v: co[v].copy() for v in nb}      # round 10c: heights smoothed too (the zigzag is in height as well)
    for _ in range(iters):
        nxt = {}
        for v, ns in nb.items():
            if len(ns) == 2:
                tgt = 0.5 * xy[v] + 0.25 * (xy[ns[0]] + xy[ns[1]])
                # never more than 0.45 of the shorter edge (no folds)
                lim = 0.8 * min(np.linalg.norm(co[ns[0], :2] - co[v, :2]), np.linalg.norm(co[ns[1], :2] - co[v, :2]))
                dlt = tgt[:2] - co[v, :2]
                L = np.linalg.norm(dlt)
                nxt[v] = np.array([*(co[v, :2] + (dlt * (lim / L) if L > lim > 0 else dlt)),
                                   co[v, 2] + float(np.clip(tgt[2] - co[v, 2], -1.5, 1.5))])
            else:
                nxt[v] = xy[v]
        xy = nxt
    vs = sorted(xy)
    old = co[vs].copy()
    new = old.copy()
    new[:] = np.array([xy[v] for v in vs])
    np.savez(os.path.join(G["args"].out, SEAM_MOVES), old=old, new=new)
    m_floor = _apply_moves(me, old, new)
    m_tb = 0
    for o in load_split(G, info):
        if o.get("band") == "tipblock":
            m_tb += _apply_moves(o.data, old, new)
            o.data.attributes["P0"].data.foreach_set("vector", np.array([v.co[:] for v in o.data.vertices], np.float32).ravel())
    lib = list(load_split(G, info))
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    mv = np.linalg.norm(new - old, axis=1)
    log("seam_smooth:", len(vs), "edge vertices, moved floor", m_floor, "tip_block", m_tb,
        f"max {mv.max():.2f} m, mean {mv.mean():.2f} m")


def step_diag_band(G, out, info):
    """read-only: the parts' faces left inside the tip region (the 10 m band) and how far they stand off tip_block"""
    from mathutils.bvhtree import BVHTree
    objs = list(load_split(G, info))
    tbs = [o for o in objs if o.get("band") == "tipblock"]
    trees = [BVHTree.FromObject(o, bpy.context.evaluated_depsgraph_get()) for o in tbs]
    kd = _route_kd2(G)
    for o in objs:
        if o.get("band") not in ("near", "mid", "far", "far2"):
            continue
        fcs = face_centres(o)
        inn = tip_inner(G, fcs)
        b = inn >= 0.0
        if not b.any():
            continue
        P = fcs[b]
        res = [kd.find((float(p[0]), float(p[1]), 0.0)) for p in P]
        s = np.array([G["RS"][r[1]] for r in res])
        d = np.array([r[2] for r in res])
        off = []
        for p in P:
            best = 1e9
            for t in trees:
                h = t.find_nearest(Vector(p))
                if h[0] is not None:
                    best = min(best, h[3])
            off.append(best)
        off = np.array(off)
        log(f"diag_band {o.name}: {int(b.sum())} faces in the band; s {s.min():.0f}-{s.max():.0f}, d {d.min():.0f}-{d.max():.0f}, "
            f"z {P[:, 2].min():.0f}-{P[:, 2].max():.0f}; off tip_block: median {np.median(off):.1f} m, "
            f">3 m {int((off > 3).sum())}, >10 m {int((off > 10).sum())}; which limit: s {int(((s - TIP_S) <= (TIP_D - d)).sum())}, d {int(((s - TIP_S) > (TIP_D - d)).sum())}")


def step_band_clean(G, out, info, ahead=0.25, reach=12.0):
    """round 10d: in the 10 m overlap band the parts' displaced faces poke out IN FRONT of tip_block (the jumble seen
    from the tip looking back at s 250-260). Part faces in the band that stand on the air side of tip_block (signed
    distance > `ahead` along tip_block's normal, within `reach`) go; the ones behind it stay (hidden, they keep the
    overlap closed)."""
    from mathutils.bvhtree import BVHTree
    objs = list(load_split(G, info))
    tbs = [o for o in objs if o.get("band") == "tipblock"]
    dg = bpy.context.evaluated_depsgraph_get()
    trees = [BVHTree.FromObject(o, dg) for o in tbs]
    tot = 0
    for o in objs:
        if o.get("band") not in ("near", "mid", "far", "far2"):
            continue
        fcs = face_centres(o)
        inn = tip_inner(G, fcs)
        idx = np.nonzero((inn >= 0.0) & (inn <= 10.0))[0]
        if not len(idx):
            continue
        kill = np.zeros(len(fcs), bool)
        for i in idx:
            p = Vector(fcs[i])
            best = None
            for t in trees:
                h = t.find_nearest(p, reach)
                if h[0] is not None and (best is None or h[3] < best[3]):
                    best = h
            if best is not None and (p - best[0]).dot(best[1]) > ahead:
                kill[i] = True
        if kill.any():
            mesh_faces_keep(o, ~kill)
            tot += int(kill.sum())
            log("band_clean: removed", int(kill.sum()), "of", len(idx), "band faces from", o.name)
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    G["_SPLIT_OBJS"] = objs
    log("band_clean: removed", tot, "faces in all")


def step_band_fade(G, out, info, ramp=10.0, behind=0.3, reach=15.0):
    """round 10e: the parts are displaced (-8..+9 m), tip_block is the plain terrain: where they overlap they
    interleave (the jumble seen from the tip). Part vertices from `ramp` m OUTSIDE the region inwards are pulled onto
    the plain terrain (the same dead grid faces tip_block is cut from, over the whole near grid), `behind` m under it,
    weight smoothstep(-ramp..0) of tip_inner: inside the region the parts sit just behind tip_block (hidden, still
    closing the overlap); outside, they ease back to their own shape over `ramp` m. UVs untouched."""
    import bmesh
    from mathutils.bvhtree import BVHTree
    objs = list(load_split(G, info))
    O, _, _ = G["terrain_mesh"]("fade_src", G["graded"](G["NEAR_X"][0], G["NEAR_X"][1], -160, 160, 2.0, 10.0, 1.04),
                                G["graded"](G["NEAR_Y"][0], G["NEAR_Y"][1], -80, 420, 2.0, 8.0, 1.03))
    me = O.data
    nf = len(me.polygons)
    own = np.empty(len(me.vertices), np.int32)
    me.attributes["own"].data.foreach_get("value", own)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    Q = vi.reshape(-1, 4)
    near_dead = np.zeros(nf, bool)
    nd_ = list(G["WALL_INFO"].get("near_dead", set()))
    if nd_:
        near_dead[np.array(nd_)] = True
    dead = (own[Q] != -1).all(axis=1) | near_dead
    co = np.empty(len(me.vertices) * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    V = [tuple(p) for p in co]
    F = [tuple(int(x) for x in q) for q in Q[dead]]
    bvh = BVHTree.FromPolygons(V, F)
    bpy.data.objects.remove(O, do_unlink=True)
    tot = 0
    for o in objs:
        if o.get("band") not in ("near", "mid", "far", "far2"):
            continue
        pm = o.data
        n = len(pm.vertices)
        pc = np.empty(n * 3, np.float64)
        pm.vertices.foreach_get("co", pc)
        pc = pc.reshape(-1, 3)
        inn = tip_inner(G, pc)
        idx = np.nonzero(inn > -ramp)[0]
        if not len(idx):
            continue
        moved, mv = 0, []
        for i in idx:
            p = Vector(pc[i])
            h = bvh.find_nearest(p, reach)
            if h[0] is None:
                continue
            nrm = h[1]
            if nrm.z < -0.2:
                nrm = -nrm
            t = (h[0] - behind * nrm)
            x = min(max(float(inn[i] + ramp) / ramp, 0.0), 1.0)
            w = x * x * (3 - 2 * x)
            new = p + w * (t - p)
            mv.append((new - p).length)
            pc[i] = new[:]
            moved += 1
        pm.vertices.foreach_set("co", pc.astype(np.float32).ravel())
        pm.update()
        tot += moved
        log(f"band_fade: {o.name} {moved} of {len(idx)} vertices pulled, mean {np.mean(mv) if mv else 0:.2f} m, "
            f"max {np.max(mv) if mv else 0:.2f} m")
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    G["_SPLIT_OBJS"] = objs
    log("band_fade: vertices pulled", tot)


def step_seam_apply(G, out, info):
    p = os.path.join(G["args"].out, SEAM_MOVES)
    if os.path.exists(p):
        d = np.load(p)
        log("seam_apply: floor vertices moved", _apply_moves(G["ob_near"].data, d["old"], d["new"]))


def step_curtain(G, out, info, s_from=240.0, row=2.0):
    """round 7 (closed by brute force): every open edge of the trimmed floor from s_from on that the skirt does not
    carry gets a vertical curtain straight down to 20 m under the cloud sea (top row = the floor's own vertices, bit
    for bit; no displacement, no lean: it cannot flip or leak). One object cliff_curtain, faces outward; Unity draws
    it double-sided (name contains 'curtain')."""
    objs = list(load_split(G, info))
    fl = load_floor_trim(G)
    kd = route_kd(G)
    coll = export_coll(G)
    me = fl.data
    n = len(me.vertices)
    co = np.empty(n * 3, np.float64)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    sk = next((o for o in objs if o.get("band") == "cliff"), None)
    top = set()
    if sk is not None:
        sv = np.empty(len(sk.data.vertices) * 3, np.float32)
        sk.data.vertices.foreach_get("co", sv)
        top = set(map(tuple, np.round(sv.reshape(-1, 3).astype(np.float64), 3).tolist()))
    ne = len(me.edges)
    le = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("edge_index", le)
    cnt = np.bincount(le, minlength=ne)
    ev = np.empty(ne * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape(-1, 2)
    lt = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_total", lt)
    lp = np.repeat(np.arange(len(me.polygons)), lt)
    face_of_edge = np.full(ne, -1, np.int64)
    face_of_edge[le] = lp
    bed = np.nonzero(cnt == 1)[0]
    mid = 0.5 * (co[ev[bed, 0]] + co[ev[bed, 1]])
    _, ri = route_dist(kd, mid)
    rset = lambda v: tuple(np.round(co[v], 3).tolist()) in top
    zb = G["CLOUD_SEA"]["z"] - 20.0
    cols, V, faces, uvs = {}, [], [], []
    uoff, ncur = 0.0, 0
    zmax = float(co[:, 2].max())
    rows = int(math.ceil((zmax - zb) / row)) + 1
    all_edges = bool(info.get("_curtain_all"))      # round 8: under EVERY open edge (behind the skirt too)
    layers = (0.0, 0.2) if all_edges else (0.0,)    # round 8: a second layer 0.2 m out (the eave / skirt seam)
    fc_ = face_centres_me(me)
    outv = np.zeros((len(co), 2))
    for e in bed:
        a, b = ev[e]
        d_ = co[b, :2] - co[a, :2]
        nrm = np.array([d_[1], -d_[0]])
        if np.dot(nrm, 0.5 * (co[a, :2] + co[b, :2]) - fc_[face_of_edge[e], :2]) < 0:
            nrm = -nrm
        nrm /= max(np.linalg.norm(nrm), 1e-9)
        outv[a] += nrm
        outv[b] += nrm
    outv /= np.maximum(np.linalg.norm(outv, axis=1, keepdims=True), 1e-9)

    def column(v, off=0.0):
        if (v, off) in cols:
            return cols[(v, off)]
        idx = len(V)
        for k in range(rows):
            p = co[v].copy()
            if off:
                p[:2] += outv[v] * off
            if k:
                p[2] = co[v][2] - row * k
            V.append(p)
        cols[(v, off)] = idx
        return idx
    depth_ = (rows - 1) * row
    tot = 0.0
    for e, r_ in zip(bed, ri):
        if r_ >= s_from:
            tot += (float(np.linalg.norm(co[ev[e, 1], :2] - co[ev[e, 0], :2])) + 0.5) * len(layers)
    Wm = max(math.sqrt(tot * (depth_ + 2.0)), depth_ + 2.0)      # strips wrapped into rows: a square sheet
    ux, vy = 0.0, 0.0
    for e, r_ in zip(bed, ri):
        if r_ < s_from:
            continue
        a, b = int(ev[e, 0]), int(ev[e, 1])
        if rset(a) and rset(b) and not all_edges:
            continue                       # the skirt carries this edge
        poly = list(me.polygons[int(face_of_edge[e])].vertices)
        ia, ib = poly.index(a), poly.index(b)
        if (ia + 1) % len(poly) != ib:
            a, b = b, a
        L = float(np.linalg.norm(co[b, :2] - co[a, :2]))
        for off in layers:
            if ux + L > Wm:
                ux, vy = 0.0, vy + depth_ + 2.0
            ca, cb = column(a, off), column(b, off)
            for k in range(rows - 1):
                faces.append((cb + k, ca + k, ca + k + 1, cb + k + 1))
                uvs.append([(ux + L, vy + k * row), (ux, vy + k * row), (ux, vy + (k + 1) * row), (ux + L, vy + (k + 1) * row)])
            ux += L + 0.5
            uoff = max(uoff, ux, vy + depth_ + 2.0)
        ncur += 1
    if not faces:
        log("curtain: no open edges left")
        return
    cm = bpy.data.meshes.new("cliff_curtain")
    cm.from_pydata([tuple(p) for p in V], [], faces)
    cm.update()
    S = max(uoff, rows * row) * 1.01 if not all_edges else max(Wm, uoff) * 1.01
    uv = np.array(uvs, np.float64).reshape(-1, 2) / S + 0.002
    cm.uv_layers.new(name="UVMap").data.foreach_set("uv", uv.astype(np.float32).ravel())
    for o in [o for o in objs if o.get("band") == "curtain"]:
        objs.remove(o)
        o.name = "cliff_curtain_old"
    cu = new_obj("cliff_curtain", cm, coll)
    ensure_attrs(cu)
    cpx = 4096 if all_edges else 2048
    cu["src_piece"], cu["band"], cu["px"] = "cliff_curtain", "curtain", cpx
    objs.append(cu)
    info["split"]["of"]["cliff_curtain"] = ["cliff_curtain"]
    row_ = dict(object="cliff_curtain", piece="(curtains under the floor's open edges)", band="curtain",
                tris=tris(cu), px=cpx, edges=ncur, length_m=round(uoff, 1))
    row_.update(uv_stats(cu, cpx))
    info["split"]["table"] = [r for r in info["split"]["table"] if r.get("object") != "cliff_curtain"] + [row_]
    log("curtain", row_)
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)
    G["_SPLIT_OBJS"] = objs


def step_skirtfix(G, out, info):
    """round 8: every skirt face turned to face outward (away from the walk): the 717 flipped ones"""
    import bmesh
    objs = load_split(G, info)
    kd = route_kd(G)
    sk = next((o for o in objs if o.get("band") == "cliff"), None)
    if sk is None:
        return
    bm = bmesh.new()
    bm.from_mesh(sk.data)
    bm.normal_update()
    bm.faces.ensure_lookup_table()
    cen = np.array([f.calc_center_median()[:] for f in bm.faces])
    _, ri = route_dist(kd, cen)
    rp = G["RPTS"][np.clip(ri, 0, len(G["RPTS"]) - 1)]
    bad = [f for f, c, r in zip(bm.faces, cen, rp)
           if f.normal.x * (c[0] - r[0]) + f.normal.y * (c[1] - r[1]) < 0]
    if bad:
        bmesh.ops.reverse_faces(bm, faces=bad)
    bm.to_mesh(sk.data)
    bm.free()
    sk.data.update()
    log("skirtfix: faces turned outward:", len(bad))
    info["_curtain_all"] = True
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)


def step_unsplit(G, out, info, tag, samples=24):
    """round 7 step 2: the rock pieces that were never split (side_*, back_*, spur_4..6, land_*) self-baked like the
    parts (bump only, colour_steep, bump and gully lines by distance band, despeckled). Day: pieces within 1000 m
    coarser than 0.8 m/px are re-unwrapped (five projections + pack) at up to 4096 and saved to unsplit_pieces.blend;
    dawn: those UV'd meshes are loaded back first. Textures overwrite tex/<piece>_<tag>.png."""
    import wall_rock as WR
    kd = route_kd(G)
    td = os.path.join(out, "tex")
    split = set(info["split"]["of"].keys())
    names = [nm for nm in sorted(G["WALL_INFO"].get("pieces", [])) if nm not in split]
    pieces = {o.name[len("mtn_"):]: o for o in G["MODEL_PIECES"]}
    libp = os.path.join(G["args"].out, "unsplit_pieces.blend")
    rows = info.setdefault("unsplit", {})
    if tag == "dawn" and os.path.exists(libp):
        with bpy.data.libraries.load(libp) as (s_, d_):
            d_.meshes = list(s_.meshes)
        for m_ in d_.meshes:
            if m_ is None:
                continue
            nm = m_.name[len("uv_"):]
            if nm in pieces:
                pieces[nm].data = m_
                log("unsplit: UV'd mesh back for", nm)
    setup_bake_scene(G)
    sc = G["scene"]
    W = dict(G["WALL"])
    W["air"], W["haze"] = 0, 0
    tilt = Vector(W["tilt"] or G["MTN"]["strata_tilt"]).normalized()
    mats = {}
    for band, k in BUMP_K.items():
        Wb = dict(W)
        Wb["gentle_k"] = 0.0
        Wb["form"] = W["form"] * k
        Wb["gully_dark"] = W["gully_dark"] * (0.0 if band in ("far", "far2") else 0.5 if band == "tipblock" else 1.0)
        mb = WR.material(f"rock_un_{tag}_{band}", Wb, G["K"], G["C"], tuple(tilt), G["TO_SUN"], colour_steep=True)
        mb.displacement_method = "BUMP"
        freeze_camera(mb, 0.0)
        if tag == "dawn":
            grade_emissions(mb, bpy.data.node_groups.get("dawn_grade"))
        mats[band] = mb
    uvd = []
    for nm in names:
        o = pieces.get(nm)
        if o is None:
            continue
        t0 = time.time()
        d, _ = route_dist(kd, face_centres(o))
        dmin = float(d.min())
        band = "near" if dmin < 150 else "mid" if dmin < 400 else "far" if dmin < 1000 else "far2"
        px = int(G["MODEL"]["budget"].get(o.get("piece_kind", "side"), (0, 2048))[1])
        if tag == "day":
            st0 = uv_stats(o, px)
            if dmin < 1000 and st0["mpp_median"] > 0.8:
                px, mpp_, nisl = chart_uv(o, 0.8, 4096)
                repack(o, px)
                o.data.name = "uv_" + nm
                uvd.append(o.data)
            rows[nm] = dict(band=band, dist_m=round(dmin, 1), px=px, before=st0, after=uv_stats(o, px))
            o["px_un"] = px
        else:
            px = int(rows.get(nm, {}).get("px", px))
        ensure_attrs(o)
        img = bpy.data.images.new(nm + "_" + tag, px, px, alpha=False, float_buffer=False)
        mo = mats[band].copy()
        node = mo.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = img
        mo.node_tree.nodes.active = node
        saved = list(o.data.materials)
        o.data.materials.clear()
        o.data.materials.append(mo)
        o.hide_render = False
        for x in bpy.context.view_layer.objects:
            x.select_set(False)
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        sc.cycles.samples = samples
        ok = True
        try:
            sc.render.bake.use_pass_direct = sc.render.bake.use_pass_indirect = sc.render.bake.use_pass_emit = True
            bpy.ops.object.bake(type="COMBINED", use_selected_to_active=False, margin=16, margin_type="EXTEND")
            despeckle(img)
            img.file_format = "PNG"
            img.save(filepath=os.path.join(td, f"{nm}_{tag}.png"))
        except Exception as e:
            log("unsplit bake failed", nm, e)
            ok = False
        o.data.materials.clear()
        for m_ in saved:
            o.data.materials.append(m_)
        bpy.data.materials.remove(mo)
        bpy.data.images.remove(img)
        log("unsplit baked", nm, tag, band, px, f"{time.time() - t0:.0f}s", "OK" if ok else "FAILED")
    if tag == "day" and uvd:
        bpy.data.libraries.write(libp, set(uvd), fake_user=True)
        log("unsplit: UV'd meshes ->", libp, [m.name for m in uvd])
    with open(os.path.join(out, f"bake_unsplit_{tag}_log.json"), "w", encoding="utf-8") as fh:
        json.dump(rows, fh, indent=1, default=float)


def step_leaks(G, out, info, s_from=250.0):
    """rays from the floor along the tip section (every 5 m, eye 1.6 m; depression 5..80 deg, azimuth every 10 deg):
    a leak = a ray that goes more than 3 m under the true ground (the height function) before it hits any exported
    mesh (the cloud sea excluded)"""
    from mathutils.bvhtree import BVHTree
    objs = load_split(G, info)
    H = G["height"]
    fl = load_floor_trim(G)
    parts = [o for o in objs if o.get("band") in ("near", "mid", "far", "far2", "cliff", "curtain", "tipblock")]
    split_src = set(k for k in info["split"]["of"])
    others = [o for o in G["MODEL_PIECES"] if o.name[len("mtn_"):] not in split_src and not o.get("piece_kind", "").startswith("sea")]
    tip = np.array([G["TIP"].x, G["TIP"].y])
    vs, ps, off = [], [], 0
    for o in parts + others + ([fl] if fl else []):
        m = o.data
        cc = np.empty(len(m.vertices) * 3, np.float32)
        m.vertices.foreach_get("co", cc)
        cc = cc.reshape(-1, 3)
        if np.min(np.hypot(cc[:, 0] - tip[0], cc[:, 1] - tip[1])) > 1500:
            continue
        vs += cc.tolist()
        ps += [tuple(i + off for i in p.vertices) for p in m.polygons]
        off += len(cc)
    tree = BVHTree.FromPolygons(vs, ps)
    L = float(G["ROUTE_L"])
    leaks, total = [], 0
    for s in np.arange(s_from, L + 0.01, 5.0).tolist() + [L]:
        p, _ = G["route_point"](min(s, L))
        zh = float(H(np.array([p.x]), np.array([p.y]))[0])
        top = tree.ray_cast(Vector((p.x, p.y, zh + 200.0)), Vector((0.0, 0.0, -1.0)), 1000.0)
        zm = top[0].z if top[0] is not None else zh          # the eye 1.6 m over the MESH (where Lulu stands)
        z = zm + 1.6
        o = Vector((p.x, p.y, z))
        if abs(zm - zh) > 0.5:
            log(f"leaks: at s={s:.1f} the mesh is {zm - zh:+.2f} m from the height function")
        for az in range(0, 360, 10):
            for dep in range(5, 86, 5):
                a, e = math.radians(az + 0.37), math.radians(dep)    # (+0.37 deg: a ray exactly along a grid line slips
                # between the two triangles of an edge: false leaks along y = const)
                dv = Vector((math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), -math.sin(e)))
                hit = tree.ray_cast(o, dv, 3000.0)
                hd = hit[3] if hit[0] is not None else 1e9
                ts = np.arange(2.0, min(hd, 600.0), 2.0)
                total += 1
                if len(ts) == 0:
                    continue
                X = o.x + dv.x * ts
                Y = o.y + dv.y * ts
                Z = o.z + dv.z * ts
                below = Z < H(X, Y) - 3.0
                if below.any():
                    t_in = ts[np.argmax(below)]
                    ex, ey = o.x + dv.x * t_in, o.y + dv.y * t_in
                    k_ = _route_kd2(G).find((float(ex), float(ey), 0.0))
                    in_tip = (G["RS"][k_[1]] >= TIP_S) and (k_[2] <= TIP_D)
                    if hd > t_in + 4.0:
                        leaks.append(dict(s=round(float(s), 1), az=az, dep=dep, enter_m=round(float(t_in), 1), in_tip=bool(in_tip),
                                          hit_m=None if hd > 1e8 else round(float(hd), 1),
                                          at=[round(float(o.x + dv.x * t_in), 1), round(float(o.y + dv.y * t_in), 1),
                                              round(float(o.z + dv.z * t_in), 1)]))
    info["leaks"] = dict(rays=total, leaks=len(leaks), leaks_in_tip=sum(1 for l_ in leaks if l_["in_tip"]), list=leaks[:300])
    with open(os.path.join(G["args"].out, "leaks.json"), "w", encoding="utf-8") as fh:
        json.dump(info["leaks"], fh, indent=1)
    log("leaks:", len(leaks), "of", total, "rays; in the tip region:", info["leaks"]["leaks_in_tip"])


def face_centres_me(me):
    c = np.empty(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("center", c)
    return c.reshape(-1, 3)


def boundary_vert_idx(me):
    ne = len(me.edges)
    le = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("edge_index", le)
    cnt = np.bincount(le, minlength=ne)
    ev = np.empty(ne * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape(-1, 2)
    return np.unique(ev[cnt == 1].ravel())


def step_fixseam(G, out, info, R=8.0):
    """round 4 (the tears at the cliff): the near / mid parts were cut out of the welded rock and displaced to their
    cut edges, where the floor, cliff_tip and the neighbouring pieces are not displaced. Every vertex within R m of an
    open edge (except the edge shared with its own near/mid sibling) is pulled back toward its undisplaced position
    P0 (smoothstep): all seams then lie on the undisplaced surface, as the floor and the neighbours do. Topology and
    UV unchanged."""
    from mathutils.kdtree import KDTree
    objs = load_split(G, info)
    groups = {}
    for o in objs:
        if o.get("band") in ("near", "mid"):
            groups.setdefault(o["src_piece"], []).append(o)
    for nm, parts in groups.items():
        bpos = {}
        for p in parts:
            me = p.data
            co = np.empty(len(me.vertices) * 3, np.float32)
            me.vertices.foreach_get("co", co)
            co = co.reshape(-1, 3)
            bi = boundary_vert_idx(me)
            bpos[p.name] = (co, bi, set(map(tuple, np.round(co[bi], 3).tolist())))
        for p in parts:
            co, bi, _ = bpos[p.name]
            sib = set()
            for q in parts:
                if q is not p:
                    sib |= bpos[q.name][2]
            src = [i for i in bi if tuple(np.round(co[i], 3).tolist()) not in sib]
            if not src:
                continue
            kd = KDTree(len(src))
            for k, i in enumerate(src):
                kd.insert(co[i].tolist(), k)
            kd.balance()
            d = np.array([kd.find(c.tolist())[2] for c in co])
            t = np.clip(d / R, 0, 1)
            f = t * t * (3 - 2 * t)
            me = p.data
            p0 = np.empty(len(me.vertices) * 3, np.float32)
            me.attributes["P0"].data.foreach_get("vector", p0)
            p0 = p0.reshape(-1, 3)
            new = p0 + (co - p0) * f[:, None]
            me.vertices.foreach_set("co", new.astype(np.float32).ravel())
            me.update()
            log("fixseam", p.name, f"{len(src)} seam verts, {int((f < 0.999).sum())} moved, max move {float(np.abs(new - co).max()):.2f} m")
    lib = list(objs)
    for o in lib:
        if o.get("band") != "hsrc":
            o.data.materials.clear()
    bpy.data.libraries.write(info["split"]["lib"], set(lib), fake_user=True)


BUMP_K = {"near": 1.0, "mid": 1.0, "far": 0.2, "far2": 0.05, "cliff": 1.0, "curtain": 1.0, "tipblock": 1.0}   # round 4: the bake's bump by distance
# (round 7: far 0.5 -> 0.2, far2 0.15 -> 0.05 and their gully lines off: the "jigsaw" lines on wall_L_far's snow slope)


def step_selfbake(G, out, info, tag, samples=24, only_bands=None):
    """every rebuilt part bakes ITSELF on its own UV (COMBINED, no cage): the rock material with its displacement as
    bump only (the near / mid geometry is already displaced; far / cliff are smooth, the bump gives the strata light)"""
    import wall_rock as WR
    td = STAGE["dir"] or os.path.join(out, "tex")
    os.makedirs(td, exist_ok=True)
    objs = load_split(G, info)
    setup_bake_scene(G)
    sc = G["scene"]
    W = dict(G["WALL"])
    W["air"], W["haze"] = 0, 0
    tilt = Vector(W["tilt"] or G["MTN"]["strata_tilt"]).normalized()
    # round 4 (the "contour lines" on far gentle slopes and snow): the bake's bump only on steep faces (gentle_k 0),
    # weaker with distance (BUMP_K); the gullies' dark lines likewise fade on the far parts. Export branch only:
    # the render's WALL stays as it is
    mats = {}
    for band, k in BUMP_K.items():
        Wb = dict(W)
        Wb["gentle_k"] = 0.0
        Wb["form"] = W["form"] * k
        Wb["gully_dark"] = W["gully_dark"] * (0.0 if band in ("far", "far2") else 0.5 if band == "tipblock" else 1.0)
        mb = WR.material(f"rock_self_{tag}_{band}", Wb, G["K"], G["C"], tuple(tilt), G["TO_SUN"],
                         colour_steep=(band not in ("curtain", "tipblock")))      # (round 9: back to the 06:33 settings; round 10: tip_block keeps the strata everywhere)
        mb.displacement_method = "BUMP"
        freeze_camera(mb, 0.0)
        if tag == "dawn":
            grade_emissions(mb, bpy.data.node_groups.get("dawn_grade"))
        mats[band] = mb
    m = mats["near"]
    split_src = set(k for k in info["split"]["of"] if k != "cliff_tip")
    for o in G["MODEL_PIECES"]:
        if o.name[len("mtn_"):] in split_src:
            o.hide_render = True                       # the parts stand in for them (and cast the shadows)
    bands = os.environ.get("LULU_BANDS", "near,mid,far,far2,cliff").split(",")
    if only_bands:
        bands = only_bands
    parts = [o for o in objs if o.get("band") in bands]
    for o in objs:          # every part casts shadows, even when only some are baked
        o.hide_render = o.get("band") not in ("near", "mid", "far", "far2", "cliff", "curtain", "tipblock")
    for o in parts:
        ensure_attrs(o)
        o.data.materials.clear()
        o.data.materials.append(m)
        o.hide_viewport = False
        o.visible_shadow = True
    sc.cycles.samples = samples
    rows, specks = [], []
    for o in parts:
        t0 = time.time()
        px = int(o.get("px", 2048))
        img = bpy.data.images.new(o.name + "_" + tag, px, px, alpha=False, float_buffer=False)
        mo = mats.get(o.get("band"), m).copy()
        node = mo.node_tree.nodes.new("ShaderNodeTexImage")
        node.image = img
        mo.node_tree.nodes.active = node
        o.data.materials.clear()
        o.data.materials.append(mo)
        for x in bpy.context.view_layer.objects:
            x.select_set(False)
        o.select_set(True)
        bpy.context.view_layer.objects.active = o
        ok = True
        sun_ = G["sun_data"]
        ang0 = sun_.angle
        if o.get("band") in ("near", "mid", "tipblock"):        # round 5: a softer sun for the self-shadows of the decimated ledges
            sun_.angle = max(ang0, math.radians(SOFT_SUN_DEG))
        try:
            sc.render.bake.use_pass_direct = sc.render.bake.use_pass_indirect = sc.render.bake.use_pass_emit = True
            bpy.ops.object.bake(type="COMBINED", use_selected_to_active=False, margin=16, margin_type="EXTEND")
            sun_.angle = ang0
            nsp = despeckle(img)
            specks.append(dict(object=o.name, px=px, specks_filled=nsp[0], near_black_left=nsp[1]))
            if o.get("band") == "far":       # <piece>_far_<tag>.png existed (the copy): overwrite it, the reader takes .png first
                img.file_format = "PNG"
                img.save(filepath=os.path.join(td, f"{o.name}_{tag}.png"))
            else:
                save_jpg(img, os.path.join(td, f"{o.name}_{tag}.jpg"))
        except Exception as e:
            log("selfbake failed", o.name, e)
            ok = False
        o.data.materials.clear()
        o.data.materials.append(m)
        bpy.data.materials.remove(mo)
        bpy.data.images.remove(img)
        rows.append(dict(object=o.name, px=px, seconds=round(time.time() - t0, 1), ok=ok))
        log("selfbaked", o.name, tag, px, f"{time.time() - t0:.0f}s", "OK" if ok else "FAILED")
    with open(os.path.join(STAGE["dir"] or out, f"bake_split_{tag}_log.json"), "w", encoding="utf-8") as fh:
        json.dump(dict(bakes=rows, specks=specks), fh, indent=1)


SOFT_SUN_DEG = 8.0
STAGE = dict(dir="")      # round 5: bakes go to a staging folder while another process reads the package


def unstage(out):
    """copy the staged files into the package: each written under a temporary name, then swapped in"""
    sd = STAGE["dir"]
    n = 0
    for f in os.listdir(sd):
        src = os.path.join(sd, f)
        dst = os.path.join(out, f) if f.endswith(".json") else os.path.join(out, "tex", f)
        tmp = dst + ".tmp"
        shutil.copyfile(src, tmp)
        os.replace(tmp, dst)
        n += 1
    STAGE["dir"] = ""
    log("unstaged", n, "files ->", out)


def despeckle(img, thr=0.02, win=9, iters=3):
    """isolated near-black specks inside the islands (faces turned in or shadowed by themselves, zero-area faces)
    are filled from their non-black neighbours; the big black of unused UV space stays (a speck: a near-black pixel
    whose win x win window is less than half near-black). Returns (filled, near-black pixels still inside islands)"""
    w, h = img.size
    a = np.empty(w * h * 4, np.float32)
    img.pixels.foreach_get(a)
    a = a.reshape(h, w, 4)
    filled = 0

    def box(x):
        c = np.pad(x, ((win // 2 + 1, win // 2), (win // 2 + 1, win // 2)), mode="edge").cumsum(0).cumsum(1)
        return c[win:, win:] - c[:-win, win:] - c[win:, :-win] + c[:-win, :-win]
    for _ in range(iters):
        lum = a[..., :3].max(-1)
        blk = (lum < thr).astype(np.float32)
        frac = box(blk) / (win * win)
        speck = (blk > 0) & (frac < 0.5)
        n = int(speck.sum())
        if n == 0:
            break
        ok = 1.0 - blk
        cnt = np.maximum(box(ok), 1e-6)
        for ch in range(3):
            mean = box(a[..., ch] * ok) / cnt
            a[..., ch] = np.where(speck, mean, a[..., ch])
        filled += n
    lum = a[..., :3].max(-1)
    blk = (lum < thr).astype(np.float32)
    left = int(((blk > 0) & (box(blk) / (win * win) < 0.5)).sum())
    img.pixels.foreach_set(a.ravel())
    return filled, left


def add_eaves(fl, width=1.0, drop=0.5, skip=None):
    """round 5: a grass eave round the floor's open edge: every boundary vertex gets a twin width m outward and drop m
    down, with the edge's own UV (it takes the edge's grass colour); covers the grid's staircase at the cliff tops.
    skip(midpoint): edges not to give an eave (round 10: the tip, where tip_block meets the floor edge exactly)"""
    me = fl.data
    n = len(me.vertices)
    co = np.empty(n * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    ne = len(me.edges)
    le = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("edge_index", le)
    cnt = np.bincount(le, minlength=ne)
    ev = np.empty(ne * 2, np.int32)
    me.edges.foreach_get("vertices", ev)
    ev = ev.reshape(-1, 2)
    bedges = np.nonzero(cnt == 1)[0]
    if skip is not None:
        bedges = np.array([e for e in bedges if not skip(0.5 * (co[ev[e, 0]] + co[ev[e, 1]]))], np.int64)
    if len(bedges) == 0:
        return 0
    # the face of each boundary edge (its centre tells which side is inside)
    lt = np.empty(len(me.polygons), np.int32)
    me.polygons.foreach_get("loop_total", lt)
    lp = np.repeat(np.arange(len(me.polygons)), lt)
    face_of_edge = np.full(ne, -1, np.int64)
    face_of_edge[le] = lp
    fc = np.empty(len(me.polygons) * 3, np.float32)
    me.polygons.foreach_get("center", fc)
    fc = fc.reshape(-1, 3)
    uv = np.empty(len(me.loops) * 2, np.float32)
    me.uv_layers[0].data.foreach_get("uv", uv)
    uv = uv.reshape(-1, 2)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    vuv = np.zeros((n, 2), np.float32)
    vuv[vi] = uv
    outw = np.zeros((n, 3), np.float32)
    for e in bedges:
        a, b = ev[e]
        d = co[b] - co[a]
        nrm = np.array([d[1], -d[0], 0.0])
        mid = 0.5 * (co[a] + co[b])
        if np.dot(nrm, mid - fc[face_of_edge[e]]) < 0:
            nrm = -nrm
        nrm /= max(np.linalg.norm(nrm), 1e-6)
        outw[a] += nrm
        outw[b] += nrm
    bv = np.unique(ev[bedges].ravel())
    o = outw[bv]
    o /= np.maximum(np.linalg.norm(o, axis=1, keepdims=True), 1e-6)
    new_co = co[bv] + o * width - np.array([0, 0, drop], np.float32)
    twin = {int(v): n + i for i, v in enumerate(bv)}
    import bmesh
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.verts.ensure_lookup_table()
    uvl = bm.loops.layers.uv[0]
    nv = [bm.verts.new(tuple(c)) for c in new_co]
    bm.verts.ensure_lookup_table()
    for e in bedges:
        a, b = (int(x) for x in ev[e])
        f = int(face_of_edge[e])
        # keep the winding of the floor face: find the order of a, b in it
        poly = list(me.polygons[f].vertices)
        ia, ib = poly.index(a), poly.index(b)
        if (ia + 1) % len(poly) != ib:
            a, b = b, a
        va, vb = bm.verts[a], bm.verts[b]
        ta, tb = nv[twin[a] - n], nv[twin[b] - n]
        try:
            face = bm.faces.new((vb, va, ta, tb))
        except ValueError:
            continue
        for lo_, src in zip(face.loops, (b, a, a, b)):
            lo_[uvl].uv = tuple(vuv[src])
    bm.to_mesh(me)
    bm.free()
    me.update()
    return len(bedges)


def step_static2(G, out, info):
    """alpine_static.fbx again, with the split pieces replaced by their parts; the JSON's piece list patched"""
    import bake_far as BF
    import model_bake as MB
    coll = export_coll(G)
    objs = load_split(G, info)
    # round 10: which parts belong to which piece is read from the library itself (cliff_tip / cliff_curtain gone)
    split = {}
    for o_ in objs:
        if o_.get("band") in ("near", "mid", "far", "far2", "cliff", "curtain", "tipblock"):
            split.setdefault(o_["src_piece"], []).append(o_.name)
    info["split"]["of"] = {k: list(v) for k, v in split.items()}
    by_name = {o.name: o for o in objs}
    out_objs, pieces = [], []
    rock = set(G["WALL_INFO"].get("pieces", []))
    for o in G["MODEL_PIECES"]:
        nm = o.name[len("mtn_"):]
        if nm in split:
            for pn in split[nm]:
                p = by_name[pn]
                c = copy_world(pn, p, coll, mat_name=pn)     # (the library object is renamed <name>_src)
                out_objs.append(c)
                pieces.append(dict(name=pn, kind=o.get("piece_kind", ""), band=p.get("band"), split_from=nm, tris=tris(c),
                                   tex_px=int(p.get("px")) if p.get("px") else int(G["MODEL"]["budget"].get(o.get("piece_kind", "wall"), (0, 2048))[1]),
                                   rock=True))
            continue
        c = copy_world(nm, o, coll)
        out_objs.append(c)
        pieces.append(dict(name=nm, kind=o.get("piece_kind", ""), tris=tris(c),
                           tex_px=int(G["MODEL"]["budget"].get(o.get("piece_kind", "range"), (0, 2048))[1]), rock=nm in rock))
    names_ = {o.name[len("mtn_"):] for o in G["MODEL_PIECES"]}
    for key, pns in split.items():          # parts that belong to no old piece (cliff_tip: the floor's steep faces)
        if key in names_:
            continue
        for pn in pns:
            p = by_name[pn]
            c = copy_world(pn, p, coll, mat_name=pn)
            out_objs.append(c)
            pieces.append(dict(name=pn, kind="cliff", band=p.get("band"), split_from=None, tris=tris(c),
                               tex_px=int(p.get("px", 2048)), rock=True))
    if G.get("_FLOOR_TRIM") is not None or os.path.exists(os.path.join(G["args"].out, "floor_trim.blend")):
        fl = copy_world("floor_src", load_floor_trim(G), coll)   # round 6: the trimmed floor (the old UV mapping)
    else:
        fl = copy_world("floor_src", G["ob_near"], coll)
        BF.decimate(fl, 60000)
        MB.unwrap_top_square(fl)
    fl.name = "floor"
    fl.data.name = "floor"
    log("floor eaves:", add_eaves(fl, skip=lambda m_: tip_inner(G, np.array([[-m_[0], -m_[1], m_[2]]]))[0] > -3.0), "edges")
    out_objs.append(fl)
    t = copy_world("tower", G["ob_t"], coll)
    out_objs.append(t)
    # object names must be exact (an old copy may hold the name)
    bad = [o.name for o in out_objs if "." in o.name]
    if bad:
        log("WARNING names with suffix:", bad)
    tmp = os.path.join(out, "alpine_static.fbx.tmp.fbx")         # written whole, then swapped in (Unity may be reading)
    fbx(tmp, out_objs)
    os.replace(tmp, os.path.join(out, "alpine_static.fbx"))
    pieces += [dict(name="floor", kind="floor", tris=tris(fl), tex_px=4096, rock=True),
               dict(name="tower", kind="tower", tris=tris(t), tex_px=0, rock=False)]
    jp = os.path.join(out, "alpine_scene.json")
    with open(jp, encoding="utf-8") as fh:
        D = json.load(fh)
    D["pieces"] = pieces
    D["wall"]["rock_pieces"] = sorted(p["name"] for p in pieces if p["rock"] and p["name"] != "floor")
    D["split"] = dict(rule="pieces within 400 m of the walk are split: <piece>_near* (<150 m, own UV, 4096, true form), "
                           "<piece>_mid* (150-400 m, own UV, 4096, true form), <piece>_far (old faces and UV, old texture copied)",
                      of=split, table=info["split"]["table"])
    with open(jp, "w", encoding="utf-8") as fh:
        json.dump(D, fh, indent=1, ensure_ascii=False)
    log("json patched:", len(pieces), "pieces")


# ---------------------------------------------------------------- entry
def run(G, out, steps):
    os.makedirs(out, exist_ok=True)
    steps = [s.strip() for s in steps.split(",") if s.strip()]
    info_p = os.path.join(out, "_info.json")
    info = {}
    if os.path.exists(info_p):
        with open(info_p, encoding="utf-8") as fh:
            info = json.load(fh)
    log("steps", steps, "->", out)
    for st in steps:
        if st == "static":
            step_static(G, out, info)
        elif st == "plants":
            step_plants(G, out, info)
        elif st == "masks":
            step_masks(G, out, info)
        elif st == "tex":
            step_tex(G, out, info)
        elif st == "json":
            step_json(G, out, info)
        elif st == "near":
            step_near(G, out, info)
        elif st == "olduv":         # the diagnosis of the streaks: how stretched the old pieces' UV is
            pcs = {o.name[len("mtn_"):]: o for o in G["MODEL_PIECES"]}
            res = {}
            for nm_ in ("wall_L", "wall_R", "nearwall_0", "nearwall_1", "spur_1", "spur_2", "spur_3", "back_07"):
                o_ = pcs[nm_]
                res[nm_] = uv_stats(o_, int(G["MODEL"]["budget"].get(o_.get("piece_kind", "wall"), (0, 2048))[1]))
                log("olduv", nm_, res[nm_])
            info["old_uv"] = res
        elif st == "split":
            step_split(G, out, info)
        elif st.startswith("stage:"):
            STAGE["dir"] = st.split(":", 1)[1].replace("|", ":")
            os.makedirs(STAGE["dir"], exist_ok=True)
        elif st == "unstage":
            unstage(out)
        elif st.startswith("waituntil:"):        # hold until HH:MM (another process is reading the package)
            hh, mm = (int(v) for v in st.split(":", 1)[1].split("-"))
            while True:
                lt_ = time.localtime()
                if (lt_.tm_hour, lt_.tm_min) >= (hh, mm):
                    break
                time.sleep(5)
            log("waited until", f"{hh:02d}:{mm:02d}")
        elif st == "fixseam":
            step_fixseam(G, out, info)
        elif st == "round3":
            step_round3(G, out, info)
        elif st.startswith("restore_fbx:"):
            # round 6b: the parts' geometry back from an earlier export (read only), their UV and textures unchanged
            path = st.split(":", 1)[1]
            objs_ = load_split(G, info)
            before = set(bpy.data.objects)
            bpy.ops.import_scene.fbx(filepath=path, axis_forward="-Z", axis_up="Y")
            new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
            imp = {o.name.split(".")[0]: o for o in new}
            nres = 0
            for p in objs_:
                if p.get("band") not in ("near", "mid", "far", "far2"):
                    continue
                o = imp.get(p.name)
                if o is None:
                    log("restore: not in the fbx", p.name)
                    continue
                me_ = o.data.copy()
                me_.transform(R180.inverted() @ o.matrix_world)
                for c_ in list(me_.color_attributes):
                    me_.color_attributes.remove(c_)
                me_.materials.clear()
                old = p.data
                p.data = me_
                ensure_attrs(p)
                nres += 1
                log("restore", p.name, len(old.polygons), "->", len(me_.polygons), "faces")
            for o in new:
                bpy.data.objects.remove(o, do_unlink=True)
            log("restored", nres, "parts from", path)
        elif st.startswith("unsplit_") and st != "unsplit_uv":
            step_unsplit(G, out, info, st[len("unsplit_"):])
        elif st == "unsplit_uv":         # the re-unwrapped unsplit pieces back (static2 must export THEIR UV)
            libp = os.path.join(G["args"].out, "unsplit_pieces.blend")
            pcs = {o.name[len("mtn_"):]: o for o in G["MODEL_PIECES"]}
            with bpy.data.libraries.load(libp) as (s_, d_):
                d_.meshes = list(s_.meshes)
            for m_ in d_.meshes:
                if m_ is not None and m_.name[len("uv_"):] in pcs:
                    pcs[m_.name[len("uv_"):]].data = m_
                    log("unsplit_uv: UV'd mesh back for", m_.name)
        elif st == "skirtfix":
            step_skirtfix(G, out, info)
        elif st == "curtain":
            step_curtain(G, out, info)
        elif st == "tip5":
            step_tip5(G, out, info)
        elif st == "leaks":
            step_leaks(G, out, info)
        elif st == "seam_smooth":
            step_seam_smooth(G, out, info)
        elif st == "seam_apply":
            step_seam_apply(G, out, info)
        elif st == "diag_band":
            step_diag_band(G, out, info)
        elif st == "band_clean":
            step_band_clean(G, out, info)
        elif st == "band_fade":
            step_band_fade(G, out, info)
        elif st == "tipblock":
            step_tipblock(G, out, info)
        elif st == "skirt":
            step_skirt(G, out, info)
        elif st == "cliff2":
            step_cliff2(G, out, info)
        elif st.startswith("selfbake_"):
            tg, _, ob = st[len("selfbake_"):].partition(":")
            step_selfbake(G, out, info, tg, samples=int(os.environ.get("LULU_BAKE_SAMPLES", "24")),
                          only_bands=ob.split("+") if ob else None)
        elif st == "static2":
            step_static2(G, out, info)
        elif st.startswith("bsplit_"):
            step_bake_split(G, out, info, st[len("bsplit_"):], samples=int(os.environ.get("LULU_BAKE_SAMPLES", "24")))
        elif st.startswith("bake_"):
            # bake_day / bake_dawn [ :piece+piece ]
            tag, _, only = st[len("bake_"):].partition(":")
            step_bake(G, out, info, tag, only=set(only.split("+")) if only else None,
                      samples=int(os.environ.get("LULU_BAKE_SAMPLES", "24")),
                      max_px=int(os.environ.get("LULU_BAKE_MAXPX", "0")) or None)
        if STAGE["dir"]:        # nothing written into the package while staging
            continue
        with open(info_p, "w", encoding="utf-8") as fh:
            json.dump(info, fh, indent=1)
    log("done")
