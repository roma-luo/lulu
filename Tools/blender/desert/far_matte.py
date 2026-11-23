"""The painted far scenery (scene_alpine.py FAR_MODE='matte'): camera-projected matte paintings.

The idea (classic matte-painting projection):
  1. canvas: from a few fixed viewpoints ("projectors": s = the start, m = mid-route, e = the cliff tip) render the
     scene with no plants and no Lulu (the far terrain is the outline draft), plus a mask (where geometry is) and a
     depth map (for visibility). `--canvas s,e` in scene_alpine.py.
  2. paint: an image model repaints each canvas (Tools/concepts/desert_matte_r<N>.json).
  3. prep (system Python, matte_prep.py): each painting -> matte_<v>.png (RGBA: alpha 0 where the painting shows sky)
     and, for the first projector, sky_<v>.png (the sky plate: the painting with the sky put back where geometry is).
  4. matte: every terrain / cloud-sea vertex gets a weight per projector (it is inside that projector's frame, not
     hidden from it, faced well enough, and the projector is among the closest that see it; earlier projectors win:
     s, then m, then e), stored in the colour attribute "mw" (w_s, w_m, w_e, paintable). The materials show, FOR CAMERA
     RAYS ONLY, the painting projected from each projector (emission, unlit: the light is painted in); where the
     painting is sky, the surface turns transparent and the sky plate (in the world, for camera rays) shows through.
     Every other ray (shadows, bounce light, the plants' light) still sees the original geometry and materials, so
     the foreground is lit exactly as in 'geo' mode. The clouds and the tower are hidden from the camera (they are
     painted).

From the projector's own viewpoint the result is the painting pixel for pixel; elsewhere the terrain's real shape
gives the parallax. Where no projector sees a surface, the original (procedural) shading shows (debug: magenta).
"""
import json
import math
import os
import time

import bpy
import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

T0 = time.time()


def log(*a):
    print(f"[matte {time.time() - T0:6.1f}s]", *a, flush=True)


# ---------------------------------------------------------------- views
def view_from_camera(name, cam_ob, res):
    """the projector as it really is: the camera object's own axes (no roll), its lens, the canvas size"""
    bpy.context.view_layer.update()
    M = cam_ob.matrix_world
    right = Vector(M.col[0][:3]).normalized()
    up = Vector(M.col[1][:3]).normalized()
    fwd = -Vector(M.col[2][:3]).normalized()
    return dict(name=name, pos=list(M.translation), fwd=list(fwd), right=list(right), up=list(up),
                lens=float(cam_ob.data.lens), sensor=float(cam_ob.data.sensor_width), res=list(res))


def project_np(view, P):
    """P (n,3) -> u, v (0..1, v up), z (along the view axis)"""
    C = np.array(view["pos"])
    d = P - C
    z = d @ np.array(view["fwd"])
    x = d @ np.array(view["right"])
    y = d @ np.array(view["up"])
    k = view["lens"] / view["sensor"]
    A = view["res"][0] / view["res"][1]
    zs = np.where(np.abs(z) < 1e-6, 1e-6, z)
    return 0.5 + x / zs * k, 0.5 + y / zs * k * A, z


# ---------------------------------------------------------------- depth from a projector (BVH rays)
def bvh_trees(objs):
    dg = bpy.context.evaluated_depsgraph_get()
    out = []
    for o in objs:
        ev = o.evaluated_get(dg)
        me = ev.to_mesh()
        mw = o.matrix_world
        co = [mw @ v.co for v in me.vertices]
        polys = [tuple(p.vertices) for p in me.polygons]
        out.append(BVHTree.FromPolygons(co, polys, all_triangles=False))
        ev.to_mesh_clear()
    return out


def depth_map(view, trees, res):
    """planar depth (along the view axis) per pixel, row 0 = top; inf where nothing is hit"""
    w, h = res
    C = Vector(view["pos"])
    f, r, u = Vector(view["fwd"]), Vector(view["right"]), Vector(view["up"])
    k = view["lens"] / view["sensor"]
    A = view["res"][0] / view["res"][1]
    D = np.full((h, w), np.inf, np.float32)
    t = time.time()
    for j in range(h):
        vy = (1.0 - 2.0 * (j + 0.5) / h) / (2 * k * A)
        for i in range(w):
            vx = (2.0 * (i + 0.5) / w - 1.0) / (2 * k)
            d = (f + r * vx + u * vy).normalized()
            best = math.inf
            for tr in trees:
                hit = tr.ray_cast(C, d, 60000.0)
                if hit[0] is not None and hit[3] < best:
                    best = hit[3]
            if best < math.inf:
                D[j, i] = best * d.dot(f)
    log(f"depth {view['name']} {w}x{h} in {time.time() - t:.0f}s, hit {np.isfinite(D).mean():.2f}")
    return D


# ---------------------------------------------------------------- per-vertex weights
def _smooth(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def vertex_weights(P, N, views, depths, P_cfg):
    """(n, len(views)) weights and the plate share. Two priority orders, blended by how far past the cliff tip the
    point lies (y): before it `views` order (s, m, e), beyond it P_cfg['order_far'] (the edge first: the cloud sea,
    the islands); and everything farther than plate_d from the first view goes to the sky plate (transparent)"""
    names = [v["name"] for v in views]
    W1, _ = _weights_ordered(P, N, views, depths, P_cfg, list(range(len(views))))
    far_order = [names.index(nm) for nm in P_cfg.get("order_far", "").split(",") if nm in names]
    far_order += [i for i in range(len(views)) if i not in far_order]
    W2, _ = _weights_ordered(P, N, views, depths, P_cfg, far_order)
    y0, y1 = P_cfg["far_y"]
    b = _smooth(y0, y1, P[:, 1])[:, None]
    W = W1 * (1 - b) + W2 * b
    d0 = np.linalg.norm(P - np.array(views[0]["pos"]), axis=1)
    plate = _smooth(P_cfg["plate_d"][0], P_cfg["plate_d"][1], d0)
    W = W * (1 - plate)[:, None]
    return W, plate


def _weights_ordered(P, N, views, depths, P_cfg, order):
    """(n, len(views)) weights, the views taken in `order` ('over': earlier ones win), and the remainder"""
    n = len(P)
    tol, atol = P_cfg["tol"]
    fade_w = P_cfg["fade"]
    vis_q, dist, frame_q, dist_any = [], [], [], []
    # how big a screen pixel is on this point, seen from the nearest point of the walk (22 mm, 1316 px): a projector
    # whose texel there is res[0]..res[1] times bigger fades out (round two: the overview's paint, from 4.5 km, smeared
    # over the near walls in turn_side)
    rp = P_cfg.get("route_pts")
    if rp is not None and P_cfg.get("res"):
        rp = np.asarray(rp, np.float64)
        droute = np.full(n, np.inf)
        for a in range(0, n, 50000):
            d2 = ((P[a:a + 50000, None, :] - rp[None, :, :]) ** 2).sum(-1)
            droute[a:a + 50000] = np.sqrt(d2.min(axis=1))
        scr_px = np.maximum(droute, 5.0) * P_cfg.get("route_px", (36.0 / 22.0) / 1316.0)
    else:
        scr_px = None
    for v, D in zip(views, depths):
        u, vv, z = project_np(v, P)
        h, w = D.shape
        inside = (z > 1.0) & (u >= 0) & (u < 1) & (vv >= 0) & (vv < 1)
        col = np.clip((u * w).astype(np.int64), 0, w - 1)
        row = np.clip(((1.0 - vv) * h).astype(np.int64), 0, h - 1)
        zm = D[row, col]
        vis = inside & (z <= zm * (1.0 + tol) + atol)
        fade = _smooth(0.0, fade_w, u) * _smooth(0.0, fade_w, 1 - u) * _smooth(0.0, fade_w, vv) * _smooth(0.0, fade_w, 1 - vv)
        to = np.array(v["pos"]) - P
        dd = np.linalg.norm(to, axis=1)
        facing = np.einsum("ij,ij->i", N, to / np.maximum(dd[:, None], 1e-6))
        g = _smooth(P_cfg["graze"][0], P_cfg["graze"][1], np.abs(facing))   # (terrain normals point up/out)
        if scr_px is not None:
            texel = dd / (v["lens"] / v["sensor"] * v["res"][0])
            g = g * (1.0 - _smooth(P_cfg["res"][0], P_cfg["res"][1], texel / scr_px))
        vis_q.append(vis * fade * g)
        # the projector's texel footprint on this face (distance / |cos|, per unit of its lens): an oblique view
        # loses to a frontal one when the quality ratio is taken (round two: smears on walls seen edge-on)
        foot = dd / np.maximum(np.abs(facing), 0.05) / (v["lens"] / v["sensor"] * v["res"][0])
        dist.append(np.where(vis, foot if P_cfg.get("footprint", 1) else dd, np.inf))
        frame_q.append(inside * fade)
        dist_any.append(np.where(inside & (fade > 0.05), dd, np.inf))
    dmin = np.min(np.stack(dist, 0), axis=0)
    W = np.zeros((n, len(views)))
    rem = np.ones(n)
    q0, q1 = P_cfg["q"]
    for i in order:
        ratio = dist[i] / np.maximum(dmin, 1e-3)
        q = 1.0 - _smooth(q0, q1, np.where(np.isfinite(ratio), ratio, 1e9))
        W[:, i] = rem * vis_q[i] * q
        rem = rem - W[:, i]
    if P_cfg.get("fill", 1):
        # what no projector sees (slivers behind ridges and billows, wall feet hidden by the floor): the nearest
        # projector that has it in frame, ignoring occlusion (it gets the paint of whatever hid it: a neighbour's
        # colour, better than the procedural rock)
        near = np.argmin(np.stack(dist_any, 0), axis=0)
        has = np.isfinite(np.min(np.stack(dist_any, 0), axis=0))
        for i in range(len(views)):
            add = rem * frame_q[i] * ((near == i) & has)
            W[:, i] += add
        rem = 1.0 - W.sum(axis=1)
    return W, rem


def mesh_PN(ob):
    me = ob.data
    n = len(me.vertices)
    co = np.empty(n * 3, np.float32)
    me.vertices.foreach_get("co", co)
    nr = np.empty(n * 3, np.float32)
    try:
        me.vertex_normals.foreach_get("vector", nr)
    except Exception:
        me.vertices.foreach_get("normal", nr)
    M = np.array(ob.matrix_world)
    P = co.reshape(-1, 3).astype(np.float64) @ M[:3, :3].T + M[:3, 3]
    return P, nr.reshape(-1, 3).astype(np.float64)


def paintable(ob):
    """1 where the painting may cover the ground (not the walkable floor): the terrain's detail mask (mB alpha)
    or, without it, its layer weight (tl alpha); 1 everywhere on other objects (the cloud sea)"""
    me = ob.data
    for nm in ("mB", "tl"):
        a = me.color_attributes.get(nm)
        if a is not None:
            c = np.empty(len(a.data) * 4, np.float32)
            a.data.foreach_get("color", c)
            return c.reshape(-1, 4)[:, 3].astype(np.float64)
    return np.ones(len(me.vertices))


def put_weights(ob, W, pw, plate):
    me = ob.data
    att = me.color_attributes.get("mw") or me.color_attributes.new("mw", "FLOAT_COLOR", "POINT")
    c = np.zeros((len(W), 4), np.float32)
    c[:, :min(W.shape[1], 3)] = W[:, :3]
    c[:, 3] = pw
    att.data.foreach_set("color", c.ravel())
    # views 4..6 and 7..9 (round two has s, e, k, o; round three adds l, r, m2)
    for k_, nm_ in ((1, "mw2"), (2, "mw3")):
        att2 = me.color_attributes.get(nm_) or me.color_attributes.new(nm_, "FLOAT_COLOR", "POINT")
        c2 = np.zeros((len(W), 4), np.float32)
        part = W[:, 3 * k_:3 * k_ + 3]
        if part.shape[1]:
            c2[:, :part.shape[1]] = part
        att2.data.foreach_set("color", c2.ravel())
    pa = me.attributes.get("mp") or me.attributes.new("mp", "FLOAT", "POINT")
    pa.data.foreach_set("value", plate.astype(np.float32))


# ---------------------------------------------------------------- shaders
class _G:
    def __init__(self, nt):
        self.nt = nt

    def n(self, kind, **kw):
        nd = self.nt.nodes.new(kind)
        for k, v in kw.items():
            if k.startswith("op_"):
                setattr(nd, k[3:], v)
        return nd

    def link(self, a, b):
        self.nt.links.new(a, b)

    def math(self, op, a, b=0.0):
        nd = self.nt.nodes.new("ShaderNodeMath")
        nd.operation = op
        for i, x in enumerate((a, b)):
            if isinstance(x, bpy.types.NodeSocket):
                self.nt.links.new(x, nd.inputs[i])
            else:
                nd.inputs[i].default_value = x
        return nd.outputs[0]

    def vmath(self, op, a, b=None):
        nd = self.nt.nodes.new("ShaderNodeVectorMath")
        nd.operation = op
        for i, x in enumerate((a, b)):
            if x is None:
                continue
            if isinstance(x, bpy.types.NodeSocket):
                self.nt.links.new(x, nd.inputs[i])
            else:
                nd.inputs[i].default_value = x
        return nd.outputs["Value"] if op in ("DOT_PRODUCT", "LENGTH", "DISTANCE") else nd.outputs["Vector"]

    def smooth(self, x, a, b):
        nd = self.nt.nodes.new("ShaderNodeMapRange")
        nd.interpolation_type = "SMOOTHSTEP"
        self.nt.links.new(x, nd.inputs["Value"])
        nd.inputs[1].default_value = a
        nd.inputs[2].default_value = b
        return nd.outputs[0]


def project_uv(G, vec, view, rel=True):
    """uv of a world point (rel: position, subtract the projector) or a direction (rel False) in a view; and the
    in-frame fade (0 outside, and behind)"""
    d = G.vmath("SUBTRACT", vec, tuple(view["pos"])) if rel else vec
    z = G.vmath("DOT_PRODUCT", d, tuple(view["fwd"]))
    x = G.vmath("DOT_PRODUCT", d, tuple(view["right"]))
    y = G.vmath("DOT_PRODUCT", d, tuple(view["up"]))
    k = view["lens"] / view["sensor"]
    A = view["res"][0] / view["res"][1]
    zs = G.math("MAXIMUM", z, 1e-4)
    u = G.math("ADD", G.math("MULTIPLY", G.math("DIVIDE", x, zs), k), 0.5)
    v = G.math("ADD", G.math("MULTIPLY", G.math("DIVIDE", y, zs), k * A), 0.5)
    cxyz = G.n("ShaderNodeCombineXYZ")
    G.link(u, cxyz.inputs[0])
    G.link(v, cxyz.inputs[1])
    return cxyz.outputs[0], u, v, z


def frame_fade(G, u, v, z, w):
    f = G.math("MULTIPLY", G.smooth(u, 0.0, w), G.smooth(G.math("SUBTRACT", 1.0, u), 0.0, w))
    f = G.math("MULTIPLY", f, G.smooth(v, 0.0, w))
    f = G.math("MULTIPLY", f, G.smooth(G.math("SUBTRACT", 1.0, v), 0.0, w))
    return G.math("MULTIPLY", f, G.math("GREATER_THAN", z, 0.0))


def tex(G, path, vec):
    t = G.n("ShaderNodeTexImage")
    t.image = bpy.data.images.load(path, check_existing=True)
    t.image.alpha_mode = "STRAIGHT"
    t.interpolation = "Linear"
    t.extension = "CLIP"
    G.link(vec, t.inputs["Vector"])
    return t


def matte_group(views, paths, debug=False):
    """a node group: Color (the paintings, unpremultiplied), O (painted share), T (sky share: transparent),
    R (no projector), PW (paintable)"""
    ng = bpy.data.node_groups.new("matte_proj", "ShaderNodeTree")
    for nm_, ty in (("Color", "NodeSocketColor"), ("O", "NodeSocketFloat"), ("T", "NodeSocketFloat"),
                    ("R", "NodeSocketFloat"), ("PW", "NodeSocketFloat")):
        ng.interface.new_socket(nm_, in_out="OUTPUT", socket_type=ty)
    G = _G(ng)
    out = G.n("NodeGroupOutput")
    geo = G.n("ShaderNodeNewGeometry")
    at = G.n("ShaderNodeAttribute")
    at.attribute_type = "GEOMETRY"
    at.attribute_name = "mw"
    sep = G.n("ShaderNodeSeparateColor")
    G.link(at.outputs["Color"], sep.inputs[0])
    W = [sep.outputs[i] for i in range(3)]
    for nm_ in ("mw2", "mw3"):
        at2 = G.n("ShaderNodeAttribute")
        at2.attribute_type = "GEOMETRY"
        at2.attribute_name = nm_
        sep2 = G.n("ShaderNodeSeparateColor")
        G.link(at2.outputs["Color"], sep2.inputs[0])
        W += [sep2.outputs[i] for i in range(3)]
    O, T, S = 0.0, 0.0, 0.0
    Csum = None
    for i, (v, p) in enumerate(zip(views, paths)):
        uv, u, vv, z = project_uv(G, geo.outputs["Position"], v)
        t = tex(G, p, uv)
        wa = G.math("MULTIPLY", W[i], t.outputs["Alpha"])
        col = t.outputs["Color"]
        if debug:
            rgb = [(1.0, 0.25, 0.2), (0.2, 0.9, 0.3), (0.25, 0.45, 1.0), (1.0, 0.85, 0.1), (0.1, 0.9, 0.9),
                   (0.6, 0.3, 1.0), (1.0, 0.5, 0.0), (0.5, 1.0, 0.5), (1.0, 1.0, 1.0)][i]
            mixd = G.n("ShaderNodeMix")
            mixd.data_type = "RGBA"
            mixd.inputs[0].default_value = 0.6
            G.link(col, mixd.inputs[6])
            mixd.inputs[7].default_value = (*rgb, 1.0)
            col = mixd.outputs[2]
        sc = G.vmath("SCALE", col)
        G.link(wa, sc.node.inputs["Scale"])
        Csum = sc if Csum is None else G.vmath("ADD", Csum, sc)
        O = wa if O == 0.0 else G.math("ADD", O, wa)
        T = G.math("SUBTRACT", W[i], wa) if T == 0.0 else G.math("ADD", T, G.math("SUBTRACT", W[i], wa))
        S = W[i] if S == 0.0 else G.math("ADD", S, W[i])
    mp = G.n("ShaderNodeAttribute")
    mp.attribute_type = "GEOMETRY"
    mp.attribute_name = "mp"          # the share given to the sky plate (far away: transparent)
    plate = mp.outputs["Fac"]
    inv = G.math("DIVIDE", 1.0, G.math("MAXIMUM", O, 1e-4))
    cfin = G.vmath("SCALE", Csum)
    G.link(inv, cfin.node.inputs["Scale"])
    G.link(cfin, out.inputs["Color"])
    G.link(O, out.inputs["O"])
    G.link(G.math("ADD", T, plate), out.inputs["T"])
    G.link(G.math("MAXIMUM", G.math("SUBTRACT", G.math("SUBTRACT", 1.0, S), plate), 0.0), out.inputs["R"])
    G.link(at.outputs["Alpha"], out.inputs["PW"])
    return ng


def wrap_material(m, ng, debug=False):
    """camera rays: the painting (and transparency where it is sky) over the paintable ground; every other ray:
    the material as it was"""
    nt = m.node_tree
    outn = [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"]
    outn = [n for n in outn if n.is_active_output] or outn
    outn = outn[0]
    if not outn.inputs["Surface"].links:
        return
    orig = outn.inputs["Surface"].links[0].from_socket
    G = _G(nt)
    gn = G.n("ShaderNodeGroup")
    gn.node_tree = ng
    lp = G.n("ShaderNodeLightPath")
    tr = G.n("ShaderNodeBsdfTransparent")
    rest = orig
    if debug:      # no projector: magenta
        mg = G.n("ShaderNodeEmission")
        mg.inputs["Color"].default_value = (1.0, 0.0, 1.0, 1.0)
        rest = mg.outputs[0]
    a = G.n("ShaderNodeMixShader")
    G.link(G.math("DIVIDE", gn.outputs["T"], G.math("ADD", G.math("ADD", gn.outputs["T"], gn.outputs["R"]), 1e-5)), a.inputs[0])
    G.link(rest, a.inputs[1])
    G.link(tr.outputs[0], a.inputs[2])
    em = G.n("ShaderNodeEmission")
    G.link(gn.outputs["Color"], em.inputs["Color"])
    em.inputs["Strength"].default_value = 1.0
    b = G.n("ShaderNodeMixShader")
    G.link(gn.outputs["O"], b.inputs[0])
    G.link(a.outputs[0], b.inputs[1])
    G.link(em.outputs[0], b.inputs[2])
    f = G.n("ShaderNodeMixShader")
    G.link(G.math("MULTIPLY", lp.outputs["Is Camera Ray"], gn.outputs["PW"]), f.inputs[0])
    G.link(orig, f.inputs[1])
    G.link(b.outputs[0], f.inputs[2])
    G.link(f.outputs[0], outn.inputs["Surface"])


def hide_behind_plate(m):
    """for a real object behind the painted far range (the tower): a camera ray that already passed through
    transparent terrain (terrain given to the sky plate, i.e. a painted mountain in front) goes on through it too,
    so the painted mountain covers it; seen against open sky (and the painted clouds) it stays"""
    nt = m.node_tree
    outn = [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"][0]
    if not outn.inputs["Surface"].links:
        return
    orig = outn.inputs["Surface"].links[0].from_socket
    G = _G(nt)
    lp = G.n("ShaderNodeLightPath")
    tr = G.n("ShaderNodeBsdfTransparent")
    mx = G.n("ShaderNodeMixShader")
    G.link(G.math("MULTIPLY", lp.outputs["Is Camera Ray"], G.math("GREATER_THAN", lp.outputs["Transparent Depth"], 0.5)), mx.inputs[0])
    G.link(orig, mx.inputs[1])
    G.link(tr.outputs[0], mx.inputs[2])
    G.link(mx.outputs[0], outn.inputs["Surface"])


def matte_world(world, view, plate_path, fade_w):
    """the sky plate for camera rays (inside the first projector's frame; the procedural sky outside it)"""
    nt = world.node_tree
    mix = [n for n in nt.nodes if n.type == "MIX_SHADER"]
    if not mix:
        log("world: no camera/light mix found; the sky plate is not used")
        return
    bg = mix[0].inputs[2].links[0].from_node
    c_sky = bg.inputs["Color"].links[0].from_socket if bg.inputs["Color"].links else None
    G = _G(nt)
    tc = G.n("ShaderNodeTexCoord")
    d = G.vmath("NORMALIZE", tc.outputs["Generated"])
    uv, u, v, z = project_uv(G, d, view, rel=False)
    t = tex(G, plate_path, uv)
    fade = G.math("MULTIPLY", frame_fade(G, u, v, z, fade_w), t.outputs["Alpha"])
    mx = G.n("ShaderNodeMix")
    mx.data_type = "RGBA"
    G.link(fade, mx.inputs[0])
    if c_sky is not None:
        G.link(c_sky, mx.inputs[6])
    else:
        mx.inputs[6].default_value = bg.inputs["Color"].default_value
    G.link(t.outputs["Color"], mx.inputs[7])
    G.link(mx.outputs[2], bg.inputs["Color"])


# ---------------------------------------------------------------- the whole matte setup
def load_views(src, names):
    views = []
    for nm in names:
        p = os.path.join(src, f"canvas_{nm}.json")
        if not os.path.exists(p):
            log("no canvas view", p)
            continue
        with open(p, encoding="utf-8") as fh:
            views.append(json.load(fh))
    return views


def apply(cfg, ground_objs, sea_obj, ground_mats, sea_mat, hide_from_camera, world):
    """FAR_MODE='matte': weights, materials, the sky plate; the clouds and tower hidden from the camera"""
    names = [s.strip() for s in cfg["views"].split(",") if s.strip()]
    views = [v for v in load_views(cfg["src"], names) if os.path.exists(os.path.join(cfg["tex"], f"matte_{v['name']}.png"))]
    if not views:
        log("matte: no painted views found in", cfg["tex"], "- the far scenery stays geometry")
        return []
    log("matte views:", [v["name"] for v in views])
    depths = [np.load(os.path.join(cfg["src"], f"canvas_{v['name']}_depth.npy")) for v in views]
    for ob in list(ground_objs) + [sea_obj]:
        P, N = mesh_PN(ob)
        W, plate = vertex_weights(P, N, views, depths, cfg)
        pw = paintable(ob) if ob is not sea_obj else np.ones(len(P))
        put_weights(ob, W, pw, plate)
        m = pw > 0.5
        rem = 1.0 - W.sum(axis=1) - plate
        # the budget: faces that carry a projection (any vertex with a projector weight), and those wholly given to
        # the sky plate (the game needs no geometry for them: the plate is a sky dome)
        vi = np.empty(len(ob.data.loops), np.int32)
        ob.data.loops.foreach_get("vertex_index", vi)
        ls = np.empty(len(ob.data.polygons), np.int32)
        ob.data.polygons.foreach_get("loop_total", ls)
        if (ls == 4).all():
            q = vi.reshape(-1, 4)
            used = (W.sum(axis=1)[q] > 1e-3).any(axis=1)
            platef = (plate[q] > 0.999).all(axis=1)
            cfg.setdefault("_budget", []).append((ob.name, len(q), int(used.sum()), int(platef.sum())))
            log(f"budget {ob.name}: {len(q)} quads, {int(used.sum())} carry a projection, {int(platef.sum())} all plate")
        log(f"weights {ob.name}: paintable {m.mean():.2f}; of it " +
            ", ".join(f"{v['name']} {W[m, i].mean():.2f}" for i, v in enumerate(views)) +
            f", plate {plate[m].mean():.2f}, none {rem[m].mean():.2f}")
    paths = [os.path.join(cfg["tex"], f"matte_{v['name']}.png") for v in views]
    ng = matte_group(views, paths, debug=bool(cfg.get("debug")))
    for m in set(ground_mats) | {sea_mat}:
        wrap_material(m, ng, debug=bool(cfg.get("debug")))
    plate = os.path.join(cfg["tex"], f"sky_{views[0]['name']}.png")
    if os.path.exists(plate) and world is not None:
        matte_world(world, views[0], plate, cfg["sky_fade"])
    for o in hide_from_camera:
        o.visible_camera = False
    return views


def render_canvas(scene, cam_ob, view_name, cam, res, depth_res, out_dir, trees, set_camera, keep, samples,
                  mask_hide=()):
    """the canvas from one projector: the colour (what the painter sees), the geometry mask (without mask_hide:
    the placeholder clouds), the depth"""
    r = scene.render
    saved = (r.resolution_x, r.resolution_y, r.filepath, r.film_transparent, r.use_compositing, scene.cycles.samples)
    hidden = []
    for o in scene.objects:
        if o.type in ("MESH", "CURVE", "META", "VOLUME") and o not in keep and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    set_camera(cam, 1000.0)
    cam_ob.data.dof.use_dof = False
    r.resolution_x, r.resolution_y = res
    scene.cycles.samples = samples
    view = view_from_camera(view_name, cam_ob, res)
    r.filepath = os.path.join(out_dir, f"canvas_{view_name}.png")
    bpy.ops.render.render(write_still=True)
    log("canvas", r.filepath)
    r.film_transparent, r.use_compositing = True, False
    scene.cycles.samples = 8
    r.image_settings.color_mode = "RGBA"
    r.filepath = os.path.join(out_dir, f"canvas_{view_name}_mask.png")
    mh = [o for o in mask_hide if not o.hide_render]
    for o in mh:
        o.hide_render = True
    bpy.ops.render.render(write_still=True)
    for o in mh:
        o.hide_render = False
    r.image_settings.color_mode = "RGB"
    D = depth_map(view, trees, depth_res)
    np.save(os.path.join(out_dir, f"canvas_{view_name}_depth.npy"), D)
    with open(os.path.join(out_dir, f"canvas_{view_name}.json"), "w", encoding="utf-8") as fh:
        json.dump(view, fh, indent=1)
    for o in hidden:
        o.hide_render = False
    (r.resolution_x, r.resolution_y, r.filepath, r.film_transparent, r.use_compositing, scene.cycles.samples) = saved
    return view
