"""Chapter 1 alpine assets: Tripo GLB in, a clean, decimated, sized GLB out (CLAUDE.md section 5, step 4).

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/desert/prep_alpine_assets.py -- [--only id,id] [--cut id=z]

In:  01_source/generated/assets/<id>/<id>.glb            (Tripo, read only)
Out: 01_source/generated/assets/<id>/<id>_clean.glb      (for the Blender alpine scene)
     01_source/generated/assets/<id>/prep.json           (face counts before and after, final size, pivot, cut)

Per asset (TABLE below says how), in order:
  1. import; weld Tripo's seams (they lie on top of each other; unwelded, decimation opens them);
  2. flower heads ("head"): cut the stem off just under the head (the cross-section suddenly widens; the same
     test as the lotus, Tools/blender/river/lotus_prep.find_cut) and cap the cut. The pivot is the centre of the
     cut, i.e. where a stem joins the calyx;
  3. drop loose crumbs (tiny islands) on the full mesh;
  4. remember Tripo's texture colour under every face of the full mesh (and its normal);
  5. decimate to the table's triangle count; drop crumbs again; triangulate;
  6. pivot and size: "head" the cut centre; "stand" the middle of the lowest 2 % (stem foot / tuft base);
     "base" the bounding box's centre on the lowest point; "ball" the bounding box's centre (prop_fluffball rolls). Scaled uniformly so the table's measure (width = the
     larger of x and y, height = z, length = the larger of x and y) is the table's size in metres. +Z up, front -Y
     (glTF +Z, Unity +Z), as Tripo faced it;
  7. smooth shading, edges sharper than 60 degrees hard;
  8. vertex colour: every face corner gets the texture colour of the nearest full-mesh face facing the same way
     (so the front and back of a thin petal do not swap). Written as:
       - "Col"  : a FLOAT_COLOR corner colour attribute in Blender (color_srgb = the texture's values), and
       - "_COL" : the glTF custom attribute in the GLB (the sRGB numbers as plain floats, the river's convention,
                  Tools/blender/river/lotus_prep.write: Blender 5.2's glTF round trip loses COLOR_n). Read back
                  it is a POINT FLOAT_COLOR attribute "_COL".
     The UVs and Tripo's texture stay on the mesh and in the GLB;
  9. "_PART" (glTF custom float attribute; read back POINT FLOAT): per face, from its colour and place,
     0 petal, 1 flower centre (stamens, disc), 2 green (calyx, stem, leaf; moss on the rocks), 3 other (the rock).
     Only for the assets whose TABLE `part` is set (the flowers and the rocks; the grass, broadleaf and shrub are
     all leaf); then a majority vote over neighbours cleans strays. Flower heads are classified twice: the pivot
     moves under the centre after the first pass, and "centre" depends partly on the distance to the axis;
 10. write the GLB and read it back: faces, UVs, texture, _COL and _PART must survive.
"""
import argparse
import colorsys
import json
import math
import os
import sys
import time

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, kdtree

HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, os.path.join(HERE, "..", "river"))
import lotus_prep as lp  # noqa: E402  (read only: find_cut, weld_cut_cap, decimate, clean, majority)

REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
ASSETS_SRC = os.path.abspath(os.path.join(REPO, "..", "..", "01_source", "generated", "assets"))
T0 = time.time()

# kind: head | stand | base;  measure: width | height | length;  size in metres;  part: flower | flower_nocentre | green | None
TABLE = {
    # pink: Tripo gave it three stalks spread like legs, so no "sudden widening"; the cut is set by hand just under
    # the petals (slice profile: legs up to z -0.11, petals from -0.096) and left open (a cap would web the legs)
    "plant_alpine_flower_pink":   dict(kind="head",  measure="width",  size=0.14, tris=1500, part="flower",
                                       cut=-0.105, cap=False),
    # bud: the stub flares gradually into the calyx (radius 0.04 to z -0.425, 0.056 at -0.40, 0.09 at -0.35)
    "plant_alpine_flower_bud":    dict(kind="head",  measure="height", size=0.10, tris=800,  part="flower_nocentre",
                                       cut=-0.40),
    "plant_alpine_flower_daisy":  dict(kind="head",  measure="width",  size=0.10, tris=1200, part="flower"),
    # yellow: stem radius 0.05..0.095 up to z -0.17, the calyx leaves from -0.149
    "plant_alpine_flower_yellow": dict(kind="head",  measure="width",  size=0.06, tris=800,  part="flower",
                                       cut=-0.165),
    "plant_alpine_flower_spike":  dict(kind="stand", measure="height", size=0.60, tris=2000, part="flower_nocentre"),
    "plant_alpine_grass_tuft":    dict(kind="stand", measure="height", size=0.50, tris=1500, part=None),
    "plant_alpine_broadleaf":     dict(kind="stand", measure="height", size=0.70, tris=2000, part=None),   # all leaf
    "plant_alpine_shrub":         dict(kind="base",  measure="width",  size=1.20, tris=3000, part=None),   # all leaf
    # rocks: "green" mode = 2 moss, 3 stone
    "env_alpine_boulder":         dict(kind="base",  measure="height", size=2.50, tris=3000, part="green"),
    "env_alpine_boulder_b":       dict(kind="base",  measure="length", size=3.50, tris=3000, part="green"),
    "env_alpine_stones":          dict(kind="base",  measure="width",  size=0.80, tris=2000, part="green"),
    # the rolling ball of dry grass (chapter 1, replaces the tumbleweed): it rolls, so the pivot is the centre of its
    # bounding box, not the bottom (the one exception to CLAUDE.md section 5's "pivot at the bottom centre");
    # "diameter" = the mean of its three extents
    "prop_fluffball":             dict(kind="ball",  measure="diameter", size=0.70, tris=4000, part=None),
    # the second Tripo try (sheet_d_with_seed_heads), in the same folder: prop_fluffball_d.glb -> prop_fluffball_d_clean.glb
    "prop_fluffball_d":           dict(kind="ball",  measure="diameter", size=0.70, tris=4000, part=None,
                                       folder="prop_fluffball"),
}


def log(*a):
    print(f"[prep_alpine {time.time() - T0:6.1f}s]", *a, flush=True)


def parse():
    ap = argparse.ArgumentParser()
    ap.add_argument("--only", default="", help="comma-separated asset ids (default: every asset whose GLB exists)")
    ap.add_argument("--cut", action="append", default=[], help="id=z: cut height in the GLB's units instead of auto")
    ap.add_argument("--widen", action="append", default=[], help="id=x: auto cut, a slice this many times the stem's width")
    ap.add_argument("--nocap", default="", help="comma-separated ids whose stem cut stays open (e.g. several legs cut)")
    ap.add_argument("--weld", type=float, default=0.0005, help="weld distance, as a fraction of the model's diagonal")
    ap.add_argument("--sharp", type=float, default=60.0)
    return ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])


# ------------------------------------------------------------------ helpers
def vco(me):
    return lp.vertex_array(me)


def weld(me, dist):
    bm = bmesh.new()
    bm.from_mesh(me)
    n0 = len(bm.verts)
    open0 = sum(1 for e in bm.edges if e.is_boundary)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=dist)
    log(f"weld {dist:.6f}: verts {n0} -> {len(bm.verts)}, open edges {open0} -> {sum(1 for e in bm.edges if e.is_boundary)}")
    bm.to_mesh(me)
    bm.free()
    me.update()


def drop_crumbs_full(ob, extent):
    """Splits the full mesh into loose parts, drops the tiny ones (few faces and small), joins the rest."""
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.separate(type="LOOSE")
    bpy.ops.object.mode_set(mode="OBJECT")
    parts = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    total = sum(len(o.data.polygons) for o in parts)
    keep, dropped = [], []
    for o in parts:
        n = len(o.data.polygons)
        c = vco(o.data)
        diag = float(np.linalg.norm(c.max(0) - c.min(0))) if len(c) else 0.0
        if n < 0.0005 * total and diag < 0.02 * extent:
            dropped.append(o)
        else:
            keep.append((n, round(diag / extent, 3), o))
    keep.sort(key=lambda t: -t[0])
    log(f"loose parts: {len(parts)}; keeping {len(keep)} (faces, size/extent: {[(k[0], k[1]) for k in keep[:10]]}); "
        f"dropping {len(dropped)} crumbs ({sum(len(o.data.polygons) for o in dropped)} faces)")
    for o in dropped:
        bpy.data.objects.remove(o)
    objs = [k[2] for k in keep]
    main = objs[0]
    if len(objs) > 1:
        bpy.ops.object.select_all(action="DESELECT")
        for o in objs:
            o.select_set(True)
        bpy.context.view_layer.objects.active = main
        bpy.ops.object.join()
    return main, len(parts), len(dropped)


class Reference:
    """Texture colour (as stored, sRGB numbers 0..1), centre and normal of every face of the full mesh."""

    def __init__(self, me):
        img = None
        for m in me.materials:
            if m and m.node_tree:
                for nd in m.node_tree.nodes:
                    if nd.type == "TEX_IMAGE" and nd.image and img is None:
                        img = nd.image
        assert img is not None, "no texture on the Tripo mesh"
        self.img_name, (w, h) = img.name, tuple(img.size)
        self.img_size = (w, h)
        px = np.empty(w * h * 4, dtype=np.float32)
        img.pixels.foreach_get(px)
        px = px.reshape(h, w, 4)
        nf = len(me.polygons)
        uv = np.empty(len(me.loops) * 2)
        me.uv_layers.active.data.foreach_get("uv", uv)
        uv = uv.reshape(-1, 2)
        starts = np.empty(nf, dtype=np.int64)
        counts = np.empty(nf, dtype=np.int64)
        me.polygons.foreach_get("loop_start", starts)
        me.polygons.foreach_get("loop_total", counts)
        fuv = np.add.reduceat(uv, starts, axis=0) / counts[:, None]
        x = np.clip((fuv[:, 0] % 1.0) * w, 0, w - 1).astype(np.int64)
        y = np.clip((fuv[:, 1] % 1.0) * h, 0, h - 1).astype(np.int64)
        self.colours = px[y, x, :3].copy()
        cen = np.empty(nf * 3)
        me.polygons.foreach_get("center", cen)
        nor = np.empty(nf * 3)
        me.polygons.foreach_get("normal", nor)
        self.normals = nor.reshape(-1, 3)
        self.tree = kdtree.KDTree(nf)
        for i, c in enumerate(cen.reshape(-1, 3)):
            self.tree.insert(c, i)
        self.tree.balance()
        log(f"texture {img.name} {w}x{h}: sampled under {nf} faces")

    def corner_colours(self, me):
        """Per corner (flat RGB list, 3 per corner): the colour of the nearest full-mesh face that faces the same
        way as the corner's face (dot > 0.3), looked up a quarter of the way in from the corner."""
        out = np.zeros((len(me.loops), 3))
        miss = 0
        for p in me.polygons:
            n = p.normal
            c = p.center
            for li in p.loop_indices:
                q = me.vertices[me.loops[li].vertex_index].co * 0.75 + c * 0.25
                best = None
                for _, idx, _ in self.tree.find_n(q, 8):
                    if best is None:
                        best = idx
                    rn = self.normals[idx]
                    if n.x * rn[0] + n.y * rn[1] + n.z * rn[2] > 0.3:
                        best = idx
                        break
                else:
                    miss += 1
                out[li] = self.colours[best]
        log(f"corner colours: {len(me.loops)} corners, {miss} without a same-facing face nearby (took the nearest)")
        return out


def pivot_and_scale(me, kind, measure, size, cut_centre):
    co = vco(me)
    if kind == "head":
        piv = np.array(cut_centre)
    elif kind == "stand":
        zlo, zhi = co[:, 2].min(), co[:, 2].max()
        low = co[co[:, 2] < zlo + 0.02 * (zhi - zlo)]
        piv = np.array([low[:, 0].mean(), low[:, 1].mean(), zlo])
    elif kind == "ball":
        piv = (co.min(0) + co.max(0)) / 2
    else:
        piv = np.array([(co[:, 0].min() + co[:, 0].max()) / 2, (co[:, 1].min() + co[:, 1].max()) / 2, co[:, 2].min()])
    co = co - piv
    dims = co.max(0) - co.min(0)
    m = dims[2] if measure == "height" else float(dims.mean()) if measure == "diameter" else max(dims[0], dims[1])
    s = size / m
    me.transform(Matrix.Scale(s, 4) @ Matrix.Translation(Vector(-piv)))
    me.update()
    co = vco(me)
    dims = co.max(0) - co.min(0)
    log(f"pivot {tuple(round(float(v), 4) for v in piv)}; {measure} {m:.4f} -> {size} m (x{s:.4f}); "
        f"now {dims[0]:.3f} x {dims[1]:.3f} x {dims[2]:.3f} m, z {co[:, 2].min():.3f}..{co[:, 2].max():.3f}")
    return co, s, piv


def shading(ob, me, sharp):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    if me.has_custom_normals:
        bpy.ops.mesh.customdata_custom_splitnormals_clear()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    try:
        me.set_sharp_from_angle(angle=math.radians(sharp))
    except Exception as e:  # noqa: BLE001
        log("set_sharp_from_angle:", e)


def hsv(c):
    return colorsys.rgb_to_hsv(*[float(v) for v in c])


def is_green(h, s, v):
    return 0.17 <= h <= 0.47 and s > 0.18 and v > 0.06


def classify(me, corner_rgb, mode, co):
    """Per face: 0 petal, 1 centre, 2 green, 3 other."""
    face_rgb = np.array([corner_rgb[list(p.loop_indices)].mean(0) for p in me.polygons])
    hsvs = [hsv(c) for c in face_rgb]
    green = [is_green(*t) for t in hsvs]
    H = co[:, 2].max()
    R = np.hypot(co[:, 0], co[:, 1]).max()
    labels = []
    if mode == "green":
        labels = [2 if g else 3 for g in green]
    else:
        non = [t for t, g in zip(hsvs, green) if not g]
        ph = float(np.median([t[0] for t in non])) if non else 0.0
        ps = float(np.median([t[1] for t in non])) if non else 0.0
        white_petals = ps < 0.25
        log(f"petal colour: median hue {ph:.3f}, sat {ps:.3f} (white petals: {white_petals})")
        for p, (h, s, v), g in zip(me.polygons, hsvs, green):
            c = p.center
            r = math.hypot(c.x, c.y)
            dh = min(abs(h - ph), 1 - abs(h - ph))
            # a colour unlike the petals' (yellow disc on white petals, stamens on pink, the ball on yellow)
            # (near the axis a smaller hue step counts: the yellow buttercup's yellow-green ball top)
            dh_min = 0.022 if r < 0.25 * R else 0.04
            distinct = (not g) and ((s > 0.35) if white_petals else (dh > dh_min and s > 0.3))
            # (the top of whatever sits on the axis is the centre too, whatever its colour: the buttercup's ball)
            on_axis = r < 0.15 * R and c.z > 0.3 * H and p.normal.z > 0.3 and not white_petals
            centre = mode == "flower" and ((distinct and r < 0.5 * R) or (g and r < 0.35 * R and c.z > 0.3 * H) or on_axis)
            labels.append(1 if centre else 2 if g else 0)
    labels = lp.majority(me, labels, 2)
    counts = {k: labels.count(k) for k in sorted(set(labels))}
    log(f"parts (0 petal, 1 centre, 2 green, 3 other): {counts}")
    return labels, counts


def write_attrs(me, corner_rgb, labels):
    nl = len(me.loops)
    rgba = np.ones((nl, 4))
    rgba[:, :3] = corner_rgb
    flat = rgba.ravel().tolist()
    col = me.color_attributes.new("Col", "FLOAT_COLOR", "CORNER")
    col.data.foreach_set("color_srgb", flat)
    me.color_attributes.active_color = col
    me.color_attributes.render_color_index = me.color_attributes.find("Col")
    back = np.empty(nl * 4)
    col.data.foreach_get("color_srgb", back)
    err = float(np.abs(back - np.array(flat)).max())
    log(f"Col written via color_srgb, read back max error {err:.5f}")
    me.attributes.new("_COL", "FLOAT_COLOR", "CORNER").data.foreach_set("color", flat)
    if labels is not None:
        per_corner = np.zeros(nl)
        for p, lab in zip(me.polygons, labels):
            per_corner[list(p.loop_indices)] = lab
        me.attributes.new("_PART", "FLOAT", "CORNER").data.foreach_set("value", per_corner.tolist())
    return err


def export_and_check(ob, me, out_glb, ncorner_mean, has_part):
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    kw = dict(filepath=out_glb, export_format="GLB", use_selection=True, export_yup=True, export_apply=True)
    props = bpy.ops.export_scene.gltf.get_rna_type().properties.keys()
    for k, v in (("export_vertex_color", "NONE"), ("export_attributes", True), ("export_normals", True),
                 ("export_texcoords", True), ("export_materials", "EXPORT")):
        if k in props:
            kw[k] = v
    bpy.ops.export_scene.gltf(**kw)
    size = os.path.getsize(out_glb)
    log("wrote", out_glb, size, "bytes")
    # read back
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=out_glb)
    back = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(back) == 1, f"read back {len(back)} meshes"
    bm_ = back[0].data
    chk = {"faces": len(bm_.polygons), "uv_layers": len(bm_.uv_layers),
           "images": [f"{i.name} {i.size[0]}x{i.size[1]}" for i in bpy.data.images if i.size[0] > 0]}
    a = bm_.attributes.get("_COL")
    if a is None:
        raise SystemExit("[prep_alpine] the GLB lost _COL")
    vals = np.empty(len(a.data) * 4)
    a.data.foreach_get("color", vals)
    chk["_COL"] = f"{a.domain} {a.data_type}, mean {np.round(vals.reshape(-1, 4)[:, :3].mean(0), 3).tolist()} " \
                  f"(written corner mean {np.round(ncorner_mean, 3).tolist()})"
    if has_part:
        p = bm_.attributes.get("_PART")
        if p is None:
            raise SystemExit("[prep_alpine] the GLB lost _PART")
        pv = np.empty(len(p.data))
        p.data.foreach_get("value", pv)
        chk["_PART"] = f"{p.domain} {p.data_type}, values {sorted(set(np.round(pv).astype(int).tolist()))}"
    log("read back:", chk)
    return size, chk


def run(aid, cfg, args):
    folder = os.path.join(ASSETS_SRC, cfg.get("folder", aid))
    src = os.path.join(folder, aid + ".glb")
    out_glb = os.path.join(folder, aid + "_clean.glb")
    prep_json = os.path.join(folder, "prep.json" if "folder" not in cfg else f"prep_{aid}.json")
    log(f"===== {aid}: {cfg}")
    ob = lp.load(src)
    me = ob.data
    raw_faces = len(me.polygons)
    co = vco(me)
    extent = float(np.linalg.norm(co.max(0) - co.min(0)))
    rec = {"asset": aid, "source": os.path.basename(src), "raw_faces": raw_faces, "raw_verts": len(me.vertices),
           "raw_dims_glb_units": np.round(co.max(0) - co.min(0), 4).tolist(), **cfg}
    cut_centre = None
    if cfg["kind"] == "head":
        cuts = dict(c.split("=") for c in args.cut)
        widens = dict(c.split("=") for c in args.widen)
        cut = lp.find_cut(co, cuts.get(aid, str(cfg.get("cut", "auto"))), 0.012 * extent,
                          float(widens.get(aid, cfg.get("widen", 2.2))))
        cap = aid not in args.nocap.split(",") and cfg.get("cap", True)
        cut_centre = lp.weld_cut_cap(me, cut, args.weld * extent, cap=cap)
        rec["cut_capped"] = cap
        rec["cut_z_glb_units"] = round(float(cut), 4)
        rec["cut_fraction_of_height"] = round(float((cut - co[:, 2].min()) / (co[:, 2].max() - co[:, 2].min())), 3)
    else:
        weld(me, args.weld * extent)
    ob, nparts, ndropped = drop_crumbs_full(ob, extent)
    me = ob.data
    rec["loose_parts_after_weld"], rec["crumbs_dropped"] = nparts, ndropped
    ref = Reference(me)
    rec["texture"] = f"{ref.img_name} {ref.img_size[0]}x{ref.img_size[1]}"
    me = lp.decimate(ob, cfg["tris"], aid)
    lp.clean(me, 4)
    corner_rgb = ref.corner_colours(me)
    co, s, piv = pivot_and_scale(me, cfg["kind"], cfg["measure"], cfg["size"], cut_centre)
    shading(ob, me, args.sharp)
    labels, counts = (None, None)
    if cfg["part"]:
        shift = np.zeros(2)
        for _ in range(2 if cfg["kind"] == "head" else 1):
            labels, counts = classify(me, corner_rgb, cfg["part"], co)
            if cfg["kind"] == "head" and counts.get(1, 0) > 10:
                # the stem joins under the flower's centre: centre the pivot under the disc (the cut's centre can
                # sit off-axis); then classify again, since "centre" is partly judged by the distance to the axis
                cen = np.array([list(p.center) for p, lab in zip(me.polygons, labels) if lab == 1])
                dx, dy = float(cen[:, 0].mean()), float(cen[:, 1].mean())
                me.transform(Matrix.Translation((-dx, -dy, 0)))
                me.update()
                co = vco(me)
                shift += (dx, dy)
                log(f"pivot moved under the flower centre by ({dx:.4f}, {dy:.4f}) m")
        rec["pivot_shift_to_centre_m"] = np.round(shift, 4).tolist()
    col_err = write_attrs(me, corner_rgb, labels)
    ob.name = aid
    dims = co.max(0) - co.min(0)
    bm = bmesh.new()
    bm.from_mesh(me)
    rec["open_edges_clean"] = sum(1 for e in bm.edges if e.is_boundary)
    rec["nonmanifold_edges_clean"] = sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary)
    bm.free()
    rec.update({"clean_faces": len(me.polygons), "clean_verts": len(me.vertices),
                "size_m": {"x": round(float(dims[0]), 4), "y": round(float(dims[1]), 4), "z": round(float(dims[2]), 4)},
                "z_range_m": [round(float(co[:, 2].min()), 4), round(float(co[:, 2].max()), 4)],
                "scale_from_glb": round(float(s), 5), "pivot_glb_units": np.round(piv, 4).tolist(),
                "col_readback_error": round(col_err, 5), "part_faces": counts,
                "attributes": "glTF custom: _COL (sRGB numbers as plain floats), " + ("_PART (0 petal, 1 centre, 2 green or moss, 3 other: stone)" if labels else "no _PART")})
    size, chk = export_and_check(ob, me, out_glb, corner_rgb.mean(0), labels is not None)
    rec["clean_file_bytes"], rec["readback"] = size, chk
    with open(prep_json, "w", encoding="utf-8") as f:
        json.dump(rec, f, indent=2, ensure_ascii=False)
    log(f"done {aid}: {raw_faces} -> {rec['clean_faces']} faces, {rec['size_m']}")


def main():
    args = parse()
    ids = [i for i in args.only.split(",") if i] or list(TABLE)
    for aid in ids:
        if not os.path.exists(os.path.join(ASSETS_SRC, TABLE[aid].get("folder", aid), aid + ".glb")):
            log(f"skip {aid}: no GLB yet")
            continue
        run(aid, TABLE[aid], args)


main()
