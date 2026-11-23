"""The mountains as models with their own painted textures (scene_alpine.py MOUNTAIN_LOD='model').

Roma 2026-11-20: "建模型啊，建了模型我才能知道真正的效果，直接搭 Blender 吧". The paintings (far_matte.py: projected
from the views s, e, k, o onto the terrain, per-vertex weights) are BAKED into each mountain's own UV texture, so the
scene no longer needs the projectors: every mountain is one object with one image, from any direction.

bake (MODEL_BAKE=1):
  1. the terrain (near + far) is cut by owner (the walls, B's near walls, the spurs, every peak with its shoulders,
     5 km tiles of land) and the cloud sea in two (near the tip / the rest); each piece is decimated to its budget and
     unwrapped (smart project; the sea: straight from above);
  2. one EMIT bake per piece from the high-detail terrain wearing a bake material: the projected paintings where any
     projector saw the surface (their weights), blended by that coverage into the procedural colour (rock, scree, grass,
     snow; lit by the same sun and a sky term) where none did: no black, no purple, no holes;
  3. the images go to <tex>/<piece>.png, the pieces to <tex>/model_far.blend, the budget to <tex>/model_budget.txt.
load (MODEL_BAKE=0): the pieces and images are loaded back. Either way the pieces get their final material:
  MOUNTAIN_SHADE 'painted': camera rays see the texture as it is (emission: the light is painted in); every other ray
  sees a diffuse surface with the texture as its colour (so the mountains still shade and bounce like ground);
  'lit': the texture is the diffuse colour for all rays (the scene's sun and sky light it again: darker, doubled light).
"""
import math
import os
import time

import bpy
import numpy as np

import bake_far as BF

T0 = time.time()


def log(*a):
    print(f"[model {time.time() - T0:6.1f}s]", *a, flush=True)


def piece_name(owner, peaks):
    if owner in (200, 201):
        return ("wall", "wall_L" if owner == 200 else "wall_R")
    if 600 <= owner < 700:
        return ("nearwall", f"nearwall_{owner - 600}")
    if 100 <= owner < 200:
        return ("spur", f"spur_{owner - 100 + 1}")
    if 300 <= owner < 600:
        return ("land", f"land_{owner - 300}")
    kind = peaks[owner][4]
    return (kind, f"{kind}_{owner:02d}")


def owner_arrays(objs):
    arrays, off = [], 0
    for h in objs:
        co, quads, own = BF.mesh_arrays(h)
        arrays.append((co, quads + off, own))
        off += len(co)
    return (np.concatenate([a[0] for a in arrays]), np.concatenate([a[1] for a in arrays]),
            np.concatenate([a[2] for a in arrays]))


def unwrap_top_square(ob, pad=0.01):
    """UVs straight from above, a small border; each axis fills the image, but texels are never more than 2:1
    (a long narrow piece leaves part of the image empty instead of smearing along its length)"""
    me = ob.data
    uvl = me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap")
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    lo, hi = co.min(0), co.max(0)
    sx, sy = max(hi[0] - lo[0], 1e-3), max(hi[1] - lo[1], 1e-3)
    sx, sy = max(sx, sy / 2.0), max(sy, sx / 2.0)
    sx, sy = sx / (1.0 - 2 * pad), sy / (1.0 - 2 * pad)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    uv = np.stack([pad + (co[vi, 0] - lo[0]) / sx, pad + (co[vi, 1] - lo[1]) / sy], -1).astype(np.float32)
    uvl.data.foreach_set("uv", uv.ravel())


def unwrap_charts(ob, steep_nz=0.55, pad=0.008):
    """three charts: gentle faces straight from above; steep faces from the side, along the piece's main facing
    direction (front) and against it (back), so a cliff gets its texels on its face, not squeezed from above.
    The terrain is a height field (no overlap from above); front and back are split so they cannot overlap either"""
    me = ob.data
    n = len(me.polygons)
    pn = np.empty(n * 3, np.float32)
    me.polygons.foreach_get("normal", pn)
    pn = pn.reshape(-1, 3)
    pa = np.empty(n, np.float32)
    me.polygons.foreach_get("area", pa)
    ls = np.empty(n, np.int32)
    me.polygons.foreach_get("loop_start", ls)
    lt = np.empty(n, np.int32)
    me.polygons.foreach_get("loop_total", lt)
    co = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    lp = np.repeat(np.arange(n), lt)                     # the polygon of every loop
    steep = pn[:, 2] < steep_nz
    if steep.sum() < 10:
        unwrap_top_square(ob)
        return "top"
    h = pn[steep][:, :2] * pa[steep][:, None]
    d = h.sum(0)
    d = d / max(np.linalg.norm(d), 1e-6)
    perp = np.array([-d[1], d[0]])
    nd = pn[:, 0] * d[0] + pn[:, 1] * d[1]
    np_ = pn[:, 0] * perp[0] + pn[:, 1] * perp[1]
    # five charts like a cube map: 0 from above; 1 / 2 facing +d / -d; 3 / 4 facing +perp / -perp. Every steep face
    # goes to the side it faces most (round three: with only +-d, faces turned sideways were seen edge-on, their UVs
    # collapsed to a line and each took one texel's colour: flat polygons in turn_side)
    along = np.abs(nd) >= np.abs(np_)
    chart = np.where(~steep, 0, np.where(along, np.where(nd >= 0, 1, 2), np.where(np_ >= 0, 3, 4)))
    P = co[vi]
    t = P[:, 0] * perp[0] + P[:, 1] * perp[1]
    s = P[:, 0] * d[0] + P[:, 1] * d[1]
    lc = chart[lp]
    a = np.select([lc == 0, lc == 1, lc == 2, lc == 3], [P[:, 0], t, -t, -s], s)
    b = np.where(lc == 0, P[:, 1], P[:, 2])
    # shelf packing at one common scale (square texels everywhere), the scale found by bisection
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
    best = pack(lo_k) if lo_k > 0 else None
    for _ in range(40):
        mid = 0.5 * (lo_k + hi_k)
        pl = pack(mid)
        if pl is not None:
            lo_k, best = mid, pl
        else:
            hi_k = mid
    k = lo_k
    uv = np.zeros((len(vi), 2), np.float32)
    for c, a0, a1, b0, b1 in boxes:
        m = lc == c
        ox, oy = best[c]
        uv[m, 0] = ox + (a[m] - a0) * k
        uv[m, 1] = oy + (b[m] - b0) * k
    uvl = me.uv_layers[0] if me.uv_layers else me.uv_layers.new(name="UVMap")
    uvl.data.foreach_set("uv", uv.ravel())
    return "charts " + "/".join(str(int((chart == c).sum())) for c in range(5))


def gather(objs, attrs):
    """vertices, quads and point attributes of several meshes, concatenated (the bake source, kept as arrays)"""
    cos, qs, at, off = [], [], {a: [] for a in attrs}, 0
    for o in objs:
        me = o.data
        n = len(me.vertices)
        co = np.empty(n * 3, np.float32)
        me.vertices.foreach_get("co", co)
        vi = np.empty(len(me.loops), np.int32)
        me.loops.foreach_get("vertex_index", vi)
        cos.append(co.reshape(-1, 3))
        qs.append(vi.reshape(-1, 4) + off)
        for a in attrs:
            ca = me.color_attributes.get(a)
            if ca is not None:
                v = np.empty(n * 4, np.float32)
                ca.data.foreach_get("color", v)
                at[a].append(v.reshape(-1, 4))
            elif a in me.attributes:
                v = np.empty(n, np.float32)
                me.attributes[a].data.foreach_get("value", v)
                at[a].append(v)
            else:
                at[a].append(None)
        off += n
    out = {}
    for a, parts in at.items():
        if all(p is None for p in parts):
            continue
        shape = next(p for p in parts if p is not None).shape[1:]
        out[a] = np.concatenate([p if p is not None else np.zeros((len(c),) + shape, np.float32)
                                 for p, c in zip(parts, cos)])
    return np.concatenate(cos), np.concatenate(qs), out


def crop(name, SRC, lo, hi, coll, mat):
    """a temporary copy of the bake source inside the box lo..hi (x, y), with its point attributes"""
    CO, Q, AT = SRC
    c = CO[Q]
    sel = ((c[..., 0] >= lo[0]) & (c[..., 0] <= hi[0]) & (c[..., 1] >= lo[1]) & (c[..., 1] <= hi[1])).any(axis=1)
    used, inv = np.unique(Q[sel].ravel(), return_inverse=True)
    ob = BF.build_mesh(name, CO, Q[sel], coll)
    me = ob.data
    for a, arr in AT.items():
        v = arr[used]
        if v.ndim == 2:
            ca = me.color_attributes.new(a, "FLOAT_COLOR", "POINT")
            ca.data.foreach_set("color", v.astype(np.float32).ravel())
        else:
            fa = me.attributes.new(a, "FLOAT", "POINT")
            fa.data.foreach_set("value", v.astype(np.float32))
    me.materials.append(mat)
    return ob


def bake_one(low, src, img, extrusion, samples, margin):
    mat = bpy.data.materials.new(low.name + "_bake")
    mat.use_nodes = True
    node = mat.node_tree.nodes.new("ShaderNodeTexImage")
    node.image = img
    mat.node_tree.nodes.active = node
    low.data.materials.clear()
    low.data.materials.append(mat)
    for o in bpy.context.view_layer.objects:
        o.select_set(False)
    src.select_set(True)
    low.select_set(True)
    bpy.context.view_layer.objects.active = low
    bpy.context.scene.cycles.samples = samples
    bpy.ops.object.bake(type="EMIT", use_selected_to_active=True, cage_extrusion=extrusion,
                        max_ray_distance=extrusion * 3.0, margin=margin, margin_type="EXTEND")
    low.data.materials.clear()
    bpy.data.materials.remove(mat)


def bake_cropped(pieces, ground_objs, sea_obj, mats, tex_dir, samples, margin, coll, suffix=""):
    """bake every piece from a cropped copy of its source (memory: never the whole 1.2 M-quad terrain in Cycles)"""
    os.makedirs(tex_dir, exist_ok=True)
    keep = set(p[0] for p in pieces)
    hidden = []
    for o in bpy.context.scene.objects:          # nothing else is synced into Cycles while baking
        if o.type in ("MESH", "CURVE", "META", "VOLUME") and o not in keep and not o.hide_render:
            o.hide_render = True
            hidden.append(o)
    for o in keep:
        o.hide_render = True
    attrs = ["mw", "mw2", "mw3", "mp", "mB"]
    SRC_G = gather(ground_objs, attrs)
    SRC_S = gather([sea_obj], attrs)
    t0 = time.time()
    for low, kind, px, n0, n1 in pieces:
        bb = np.array([v.co[:] for v in low.data.vertices])
        lo, hi = bb.min(0), bb.max(0)
        diag = float(np.linalg.norm(hi - lo))
        ext = float(np.clip(diag * 0.012, 4.0, 120.0))
        pad = ext * 3.0 + 20.0
        sea = kind.startswith("sea")
        src = crop("bake_src", SRC_S if sea else SRC_G, lo[:2] - pad, hi[:2] + pad, coll, mats[1] if sea else mats[0])
        low.hide_render = False
        name = low.name[len("mtn_"):]
        img = BF.new_image(name, px)
        bake_one(low, src, img, ext, samples, margin)
        BF.save_image(img, os.path.join(tex_dir, name + suffix + ".png"))
        bpy.data.images.remove(img)
        low.hide_render = True
        me = src.data
        bpy.data.objects.remove(src, do_unlink=True)
        bpy.data.meshes.remove(me)
        log("baked", name, f"{px}px, {time.time() - t0:.0f}s so far")
    for o in keep:
        o.hide_render = False
    for o in hidden:
        o.hide_render = False


def build_pieces(ground_objs, sea_obj, peaks, budget, coll, zmin, tip_xy, sea_near):
    """the low pieces (decimated, unwrapped) and what each is: [(object, kind, texture px, tris before, tris after)]"""
    CO, Q, OWN = owner_arrays(ground_objs)
    fown = OWN[Q]
    keep = CO[:, 2][Q].max(axis=1) > zmin
    out = []
    for ow in sorted(set(np.unique(OWN).tolist()) - {-1}):
        sel = keep & (fown == ow).any(axis=1)
        if sel.sum() < 50:
            continue
        kind, name = piece_name(ow, peaks)
        tris, px = budget[kind]
        low = BF.build_mesh("mtn_" + name, CO, Q[sel], coll)
        n0, n1 = BF.decimate(low, tris)
        # straight from above: the terrain is a height field, so no overlaps and no island confetti (smart project
        # cut every piece into thousands of islands); the mountains: steep faces get side charts (unwrap_charts)
        # (side charts only on the near walls and spurs: on the far range several ridges stand behind each other
        # along the chart's direction and overlapped, stamping one ridge's paint on another; from kilometres away
        # the top-down texels are enough)
        how = unwrap_charts(low) if kind in ("wall", "nearwall", "spur") else unwrap_top_square(low)
        low["piece_kind"] = kind
        out.append((low, kind, px, n0, n1))
        log("piece", name, n0, "->", n1, "tris", how or "top")
    # the cloud sea: near the tip (detailed) and the rest, unwrapped from above
    me = sea_obj.data
    sco = np.empty(len(me.vertices) * 3, np.float32)
    me.vertices.foreach_get("co", sco)
    sco = sco.reshape(-1, 3)
    vi = np.empty(len(me.loops), np.int32)
    me.loops.foreach_get("vertex_index", vi)
    sq = vi.reshape(-1, 4)
    cen = sco[sq].mean(axis=1)
    near = (np.abs(cen[:, 0] - tip_xy[0]) < sea_near) & (np.abs(cen[:, 1] - tip_xy[1]) < sea_near)
    ring = (np.abs(cen[:, 0] - tip_xy[0]) < sea_near + 60) & (np.abs(cen[:, 1] - tip_xy[1]) < sea_near + 60)
    for name, kind, qs in (("sea_near", "sea_near", sq[ring]), ("sea_far", "sea", sq[~near])):
        tris, px = budget[kind]
        low = BF.build_mesh("mtn_" + name, sco, qs, coll)
        n0, n1 = BF.decimate(low, tris)
        BF.unwrap_top(low)
        low["piece_kind"] = kind
        out.append((low, kind, px, n0, n1))
        log("piece", name, n0, "->", n1, "tris")
    return out


def bake_pieces(pieces, his, tex_dir, samples):
    """one EMIT bake per piece from `his` (wearing the bake material) into <tex_dir>/<piece>.png"""
    os.makedirs(tex_dir, exist_ok=True)
    t0 = time.time()
    for low, kind, px, n0, n1 in pieces:
        bb = np.array([v.co[:] for v in low.data.vertices])
        diag = float(np.linalg.norm(bb.max(0) - bb.min(0)))
        ext = float(np.clip(diag * 0.012, 4.0, 120.0))
        name = low.name[len("mtn_"):]
        img = BF.new_image(name, px)
        bake_his = [h for h in his if (h.name == "cloud_sea") == kind.startswith("sea")]
        BF.bake_into(low, bake_his, img, "EMIT", ext, samples, "sRGB")
        BF.save_image(img, os.path.join(tex_dir, name + ".png"))
        bpy.data.images.remove(img)
        log("baked", name, f"{px}px", f"{time.time() - t0:.0f}s so far")


def save_pieces(pieces, path):
    objs = set(p[0] for p in pieces)
    for o in objs:
        o.data.materials.clear()
    bpy.data.libraries.write(path, objs, fake_user=True)


def load_pieces(path, coll):
    with bpy.data.libraries.load(path) as (src, dst):
        dst.objects = list(src.objects)
    out = []
    for o in dst.objects:
        if o is None:
            continue
        coll.objects.link(o)
        out.append(o)
    return out


def piece_material(name, img_path, shade):
    """'painted': camera rays see the image (emission), other rays a diffuse surface of that colour; 'lit': diffuse"""
    m = bpy.data.materials.new("mtn_" + name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    tex = nt.nodes.new("ShaderNodeTexImage")
    tex.image = bpy.data.images.load(img_path, check_existing=True)
    tex.interpolation = "Linear"
    tex.extension = "EXTEND"
    dif = nt.nodes.new("ShaderNodeBsdfDiffuse")
    nt.links.new(tex.outputs["Color"], dif.inputs["Color"])
    if shade == "lit":
        nt.links.new(dif.outputs[0], out.inputs["Surface"])
        return m
    em = nt.nodes.new("ShaderNodeEmission")
    nt.links.new(tex.outputs["Color"], em.inputs["Color"])
    lp = nt.nodes.new("ShaderNodeLightPath")
    mx = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(lp.outputs["Is Camera Ray"], mx.inputs[0])
    nt.links.new(dif.outputs[0], mx.inputs[1])
    nt.links.new(em.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], out.inputs["Surface"])
    return m


def piece_material_dawn(name, day_path, dawn_path, cov_path):
    """BL_TIME='dawn' for a piece that has a dawn painting baked (tex_dawn/): camera rays see the dawn texture where
    the dawn painting covered the surface (cov), and the daylight texture elsewhere (dawn.py grades that part like
    every other daylight colour). The node 'dawn_mix' (fac = cov, A = day, B = dawn) and m['dawn_cov'] tell dawn.py
    which input is which. Other rays: a diffuse surface of the daylight colour, as in the day."""
    m = bpy.data.materials.new("mtn_" + name + "_dawn")
    m.use_nodes = True
    m["dawn_cov"] = 1
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")

    def tex(path, nonc=False):
        t = nt.nodes.new("ShaderNodeTexImage")
        t.image = bpy.data.images.load(path, check_existing=True)
        if nonc:
            t.image.colorspace_settings.name = "Non-Color"
        t.interpolation = "Linear"
        t.extension = "EXTEND"
        return t

    td, tn, tc = tex(day_path), tex(dawn_path), tex(cov_path, True)
    dif = nt.nodes.new("ShaderNodeBsdfDiffuse")
    nt.links.new(td.outputs["Color"], dif.inputs["Color"])
    sep = nt.nodes.new("ShaderNodeSeparateColor")
    nt.links.new(tc.outputs["Color"], sep.inputs[0])
    mix = nt.nodes.new("ShaderNodeMix")
    mix.name = "dawn_mix"
    mix.data_type = "RGBA"
    nt.links.new(sep.outputs[0], mix.inputs[0])
    nt.links.new(td.outputs["Color"], mix.inputs[6])
    nt.links.new(tn.outputs["Color"], mix.inputs[7])
    em = nt.nodes.new("ShaderNodeEmission")
    em.name = "dawn_emit"
    nt.links.new(mix.outputs[2], em.inputs["Color"])
    lp = nt.nodes.new("ShaderNodeLightPath")
    mx = nt.nodes.new("ShaderNodeMixShader")
    nt.links.new(lp.outputs["Is Camera Ray"], mx.inputs[0])
    nt.links.new(dif.outputs[0], mx.inputs[1])
    nt.links.new(em.outputs[0], mx.inputs[2])
    nt.links.new(mx.outputs[0], out.inputs["Surface"])
    return m


def write_budget(path, pieces_info):
    lines = ["piece                   kind        tris(source)  tris(model)  texture",
             "-----                   ----        ------------  -----------  -------"]
    tot, px2 = 0, 0
    for name, kind, n0, n1, px in pieces_info:
        lines.append(f"{name:23s} {kind:11s} {n0:12d} {n1:12d}  {px}x{px}")
        tot += n1
        px2 += px * px
    lines.append(f"{'TOTAL':23s} {'':11s} {'':12s} {tot:12d}  {px2 / 1e6:.1f} Mpx ({len(pieces_info)} images)")
    with open(path, "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines) + "\n")
    log("budget ->", path)
