"""What the lotus asset scripts share: Tripo GLB in, a head with flat face colours out (CLAUDE.md §5 step 4).

Used by prep_lotus_flower.py, prep_lotus_bud.py and prep_lotus_seed_head.py; each of them only says where its
files are, its defaults, and how its faces are coloured (a `paint` function). The steps, in order:

  1. import the GLB (read only);
  2. find where the stem ends: the stem is a thin tube from z 0 up; the head begins where the cross-section
     suddenly widens (--cut auto), and the cut goes --cut-below under that;
  3. weld Tripo's loose pieces (their seams lie on top of each other; unwelded, the decimation opens every seam),
     cut the stem off, cap the cut with a fan so nothing is open from below;
  4. (optional) remember the colour of Tripo's texture under every face of the full mesh, so a script can tell
     its parts apart (sepal from petal, seed from pod): only to divide the faces, never as the colour;
  5. decimate to --tris; drop crumbs; triangulate;
  6. the project's form: the centre of the cut at the origin, the head's own axis (cut centre -> middle of the
     head) along +Z, the largest diameter about that axis 1 unit, the front (as Tripo faced it) along -Y = Unity's +Z;
  7. smooth shading, edges sharper than --sharp hard; Tripo's texture and UVs thrown away; the script's paint
     gives each face corner a colour ("Col", sRGB as on screen) and a root-to-tip distance ("Tip"), and may add
     more layers (e.g. "Kind", which part a face is);
  8. write the GLB (colours as glTF custom attributes "_COL", "_TIP", ...: Blender 5.2's glTF round trip loses a
     COLOR_n layer, Tools/diag/gltf_colour_modes.py) and the FBX (colour layers by name), then read the GLB back
     and check every attribute came through.
"""
import math
import os
import time

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector, kdtree

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
ASSETS_SRC = os.path.abspath(os.path.join(REPO, "..", "..", "01_source", "generated", "assets"))
FBX_DIR = os.path.join(REPO, "Assets", "Art", "Generated", "plant")
T0 = time.time()


def log(*a):
    print(f"[prep_lotus {time.time() - T0:6.1f}s]", *a)


def rgb(s):
    r, g, b = (float(v) for v in s.split(","))
    return (r, g, b, 1.0)


def common_args(ap, asset, glb_in, glb_out, fbx_out, tris, tris_help):
    """The arguments every lotus script takes. `asset` is the folder under 01_source/generated/assets."""
    src = os.path.join(ASSETS_SRC, asset)
    ap.add_argument("--glb", default=os.path.join(src, glb_in))
    ap.add_argument("--out-glb", default=os.path.join(src, glb_out))
    ap.add_argument("--out-fbx", default=os.path.join(FBX_DIR, fbx_out))
    ap.add_argument("--tris", type=int, default=tris, help=tris_help)
    ap.add_argument("--cut", default="auto", help="height of the cut in the GLB's units, or 'auto' (just under the head)")
    ap.add_argument("--cut-below", type=float, default=0.012, help="auto: how far under the head to cut (GLB units)")
    ap.add_argument("--widen", type=float, default=2.2, help="auto: the head begins where a slice is this many times the stem's width")
    ap.add_argument("--no-cap", action="store_true", help="leave the cut open")
    ap.add_argument("--sharp", type=float, default=55.0, help="edges sharper than this (degrees) stay hard")
    ap.add_argument("--weld", type=float, default=0.0005, help="seams closer than this (GLB units) are welded before decimating")
    ap.add_argument("--min-island", type=int, default=4, help="after decimating, loose pieces with fewer faces than this are dropped")


# ------------------------------------------------------------------ 1. import
def load(path):
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=path)
    src = [o for o in bpy.context.scene.objects if o.type == "MESH"]
    assert len(src) == 1, f"expected one mesh, got {len(src)}"
    ob = src[0]
    ob.data.transform(ob.matrix_world)
    ob.matrix_world = Matrix.Identity(4)
    me = ob.data
    log("imported", len(me.vertices), "verts", len(me.polygons), "faces")
    return ob


def vertex_array(me):
    co = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", co)
    return co.reshape(-1, 3)


# ------------------------------------------------------------------ 2. where the stem ends
def find_cut(co, how, cut_below, widen=2.2):
    zlo, zhi = co[:, 2].min(), co[:, 2].max()
    if how != "auto":
        cut = float(how)
        log(f"cut at {cut:.3f}")
        return cut
    edges = np.linspace(zlo, zhi, 161)
    stem_r = None
    receptacle = None
    profile = []
    for k in range(160):
        m = (co[:, 2] >= edges[k]) & (co[:, 2] < edges[k + 1])
        if m.sum() < 10:
            continue
        sel = co[m]
        c = sel[:, :2].mean(0)
        r = np.hypot(sel[:, 0] - c[0], sel[:, 1] - c[1]).max()
        profile.append((round(float(edges[k]), 3), round(float(r), 3)))
        if stem_r is None and k > 4:
            stem_r = r
        if stem_r is not None and r > stem_r * widen:
            receptacle = edges[k]
            break
        if stem_r is not None:
            stem_r = 0.8 * stem_r + 0.2 * r
    if receptacle is None:
        log("no sudden widening found; radius of each slice (z, r):", profile[::4])
        raise SystemExit("[prep_lotus] give --cut <height> (or a smaller --widen)")
    cut = receptacle - cut_below
    log(f"stem radius ~{stem_r:.3f}; the head begins at z {receptacle:.3f}; cut at {cut:.3f}")
    return cut


# ------------------------------------------------------------------ 3. weld, cut and cap
def weld_cut_cap(me, cut, weld, cap=True):
    """Returns the centre of the cut."""
    bm = bmesh.new()
    bm.from_mesh(me)
    doomed = [v for v in bm.verts if v.co.z < cut - 0.03]
    bmesh.ops.delete(bm, geom=doomed, context="VERTS")
    open0 = sum(1 for e in bm.edges if e.is_boundary)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=weld)
    log(f"weld {weld}: open edges {open0} -> {sum(1 for e in bm.edges if e.is_boundary)}")
    bmesh.ops.bisect_plane(bm, geom=bm.verts[:] + bm.edges[:] + bm.faces[:], dist=1e-6,
                           plane_co=(0, 0, cut), plane_no=(0, 0, 1), clear_inner=True)
    open_edges = [e for e in bm.edges if e.is_boundary and all(abs(v.co.z - cut) < 1e-4 for v in e.verts)]
    cut_verts = list({v for e in open_edges for v in e.verts})
    log(f"cut: {len(open_edges)} open edges on the cut, {sum(1 for e in bm.edges if e.is_boundary)} open edges in all")
    centre = Vector((0, 0, 0))
    for v in cut_verts:
        centre += v.co
    centre /= max(1, len(cut_verts))
    if cap and open_edges:
        # a fan from the middle of the cut to every open edge on it (works whether or not the loop is whole)
        mid = bm.verts.new(centre)
        made = 0
        for e in open_edges:
            a, b = e.verts
            # wind it so the cap faces down, out of the head
            n = (a.co - centre).cross(b.co - centre)
            try:
                bm.faces.new((mid, b, a) if n.z > 0 else (mid, a, b))
                made += 1
            except ValueError:
                pass
        log(f"capped with {made} triangles")
    bm.to_mesh(me)
    bm.free()
    me.update()
    return centre


# ------------------------------------------------------------------ 4. Tripo's texture, for telling parts apart
class TextureReference:
    """The colour of Tripo's texture at the middle of every face of the full mesh, and a k-d tree of those
    middles: `colours_near(points)` gives, for any point, the texture colour of the full mesh's nearest face.
    (Sampled on the full mesh, where a face is tiny and its UVs sit in one island; a decimated face's UVs can
    straddle a seam.) Colours are the texture's own values (sRGB-encoded), 0..1."""

    def __init__(self, me):
        img = None
        for m in me.materials:
            if m and m.node_tree:
                for nd in m.node_tree.nodes:
                    if nd.type == "TEX_IMAGE" and nd.image:
                        img = nd.image
        assert img is not None, "no texture on the Tripo mesh"
        w, h = img.size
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
        # (all triangles from Tripo; the mean of a polygon's loop UVs in general)
        sums = np.add.reduceat(uv, starts, axis=0)
        fuv = sums / counts[:, None]
        x = np.clip((fuv[:, 0] % 1.0) * w, 0, w - 1).astype(np.int64)
        y = np.clip((fuv[:, 1] % 1.0) * h, 0, h - 1).astype(np.int64)
        self.colours = px[y, x, :3].copy()
        centres = np.empty(nf * 3)
        me.polygons.foreach_get("center", centres)
        centres = centres.reshape(-1, 3)
        self.tree = kdtree.KDTree(nf)
        for i, c in enumerate(centres):
            self.tree.insert(c, i)
        self.tree.balance()
        log(f"texture {img.name} {w}x{h}: sampled under {nf} faces")

    def colours_near(self, points):
        return np.array([self.colours[self.tree.find(p)[1]] for p in points])


# ------------------------------------------------------------------ 5. decimate and clean up
def decimate(ob, tris, name):
    me = ob.data
    tris_now = sum(len(p.vertices) - 2 for p in me.polygons)
    ratio = min(1.0, tris / tris_now)
    mod = ob.modifiers.new("decimate", "DECIMATE")
    mod.decimate_type = "COLLAPSE"
    mod.ratio = ratio
    mod.use_collapse_triangulate = True
    dg = bpy.context.evaluated_depsgraph_get()
    low = bpy.data.meshes.new_from_object(ob.evaluated_get(dg), depsgraph=dg)
    ob.modifiers.remove(mod)
    old = ob.data
    ob.data = low
    bpy.data.meshes.remove(old)
    me = ob.data
    me.name = name
    log(f"decimated {tris_now} -> {len(me.polygons)} faces (ratio {ratio:.5f})")
    return me


def clean(me, min_island):
    """Drops crumbs, merges what sits on top of itself, triangulates."""
    bm = bmesh.new()
    bm.from_mesh(me)
    bmesh.ops.remove_doubles(bm, verts=bm.verts[:], dist=1e-5)
    seen, islands = set(), []
    for f in bm.faces:
        if f.index in seen:
            continue
        stack, isl = [f], []
        seen.add(f.index)
        while stack:
            g = stack.pop()
            isl.append(g)
            for e in g.edges:
                for h in e.link_faces:
                    if h.index not in seen:
                        seen.add(h.index)
                        stack.append(h)
        islands.append(isl)
    bm.faces.index_update()
    small = [f for isl in islands if len(isl) < min_island for f in isl]
    log(f"islands: {len(islands)} ({sorted((len(i) for i in islands), reverse=True)[:12]} ...); dropping {len(small)} faces in crumbs")
    if small:
        bmesh.ops.delete(bm, geom=small, context="FACES")
    loose = [v for v in bm.verts if not v.link_faces]
    bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bmesh.ops.triangulate(bm, faces=bm.faces[:])
    open_after = sum(1 for e in bm.edges if e.is_boundary)
    nonman = sum(1 for e in bm.edges if not e.is_manifold and not e.is_boundary)
    log(f"after clean-up: {len(bm.faces)} triangles, {open_after} open edges, {nonman} non-manifold edges")
    bm.to_mesh(me)
    bm.free()


# ------------------------------------------------------------------ 6. the project's form
def normalise(me, centre, cut):
    """Origin at the cut's centre, the head's axis along +Z, 1 unit across. Returns (co, H, R)."""
    co = vertex_array(me)
    head = co[co[:, 2] > cut + 0.05]
    head_c = np.array([(head[:, 0].min() + head[:, 0].max()) / 2, (head[:, 1].min() + head[:, 1].max()) / 2, head[:, 2].mean()])
    lean = Vector(head_c) - centre
    log(f"cut centre {tuple(round(v, 4) for v in centre)}; head centre {tuple(round(v, 4) for v in head_c)}; "
        f"the head leans {math.degrees(math.atan2(Vector((lean.x, lean.y)).length, lean.z)):.1f} deg off the cut's upright")
    # stand the head upright on the cut: its own axis (cut centre -> middle of the head) along +Z
    rot = lean.normalized().rotation_difference(Vector((0, 0, 1))).to_matrix().to_4x4()
    me.transform(rot @ Matrix.Translation(-centre))
    co = vertex_array(me)
    # the lowest point is the cut (a petal tip may hang lower: then the origin stays at the cut)
    radial = np.hypot(co[:, 0], co[:, 1])
    diameter = 2 * radial.max()
    bbox_w = max(co[:, 0].max() - co[:, 0].min(), co[:, 1].max() - co[:, 1].min())
    s = 1.0 / diameter
    me.transform(Matrix.Scale(s, 4))
    co *= s
    log(f"diameter about the axis {diameter:.3f} (bbox width {bbox_w:.3f}) -> scaled x{s:.3f}; "
        f"now {co[:, 0].max() - co[:, 0].min():.3f} x {co[:, 1].max() - co[:, 1].min():.3f} x {co[:, 2].max() - co[:, 2].min():.3f}, "
        f"z {co[:, 2].min():.3f}..{co[:, 2].max():.3f}")
    H = co[:, 2].max()
    R = np.hypot(co[:, 0], co[:, 1]).max()
    return co, H, R


# ------------------------------------------------------------------ 7. shading and colour layers
def prepare_layers(me, sharp):
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    try:
        me.set_sharp_from_angle(angle=math.radians(sharp))
    except Exception as e:
        log("set_sharp_from_angle:", e)
    for a in list(me.color_attributes):
        me.color_attributes.remove(a)
    for uv in list(me.uv_layers):
        me.uv_layers.remove(uv)


def corner_tips(me, co):
    """Root-to-tip, per face corner: the corner's distance from the origin / the furthest vertex's."""
    dmax = float(np.linalg.norm(co, axis=1).max())
    tips = []
    for p in me.polygons:
        for li in p.loop_indices:
            d = me.vertices[me.loops[li].vertex_index].co.length / dmax
            tips.extend((d, d, d, 1.0))
    return tips


def majority(me, labels, passes):
    """A face's label becomes the most common among it and its edge neighbours, `passes` times (ties keep it).
    Cleans up single stray faces where the texture under a decimated face said the other thing."""
    nbrs = [[] for _ in me.polygons]
    by_edge = {}
    for p in me.polygons:
        for ek in p.edge_keys:
            by_edge.setdefault(ek, []).append(p.index)
    for fs in by_edge.values():
        for a in fs:
            nbrs[a].extend(b for b in fs if b != a)
    labels = list(labels)
    for _ in range(passes):
        new = []
        for i, lab in enumerate(labels):
            votes = {}
            for j in nbrs[i] + [i]:
                votes[labels[j]] = votes.get(labels[j], 0) + 1
            best = max(votes.values())
            new.append(lab if votes[lab] == best else max(votes, key=votes.get))
        changed = sum(1 for a, b in zip(labels, new) if a != b)
        labels = new
        log(f"majority pass: {changed} faces changed")
    return labels


def finish(ob, me, name, layers):
    """`layers`: [(layer name, flat RGBA list per corner)], "Col" first. Writes them as byte colour layers
    (sRGB as on screen), a preview material, and drops Tripo's material and texture."""
    made = {}
    for lname, _ in layers:
        made[lname] = me.color_attributes.new(lname, "BYTE_COLOR", "CORNER")
    for lname, vals in layers:
        made[lname].data.foreach_set("color_srgb", vals)
    me.color_attributes.active_color = made["Col"]
    me.color_attributes.render_color_index = me.color_attributes.find("Col")
    me.materials.clear()
    mat = bpy.data.materials.new(name.replace("_head", ""))
    mat.use_nodes = True
    nt = mat.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 1.0
    me.materials.append(mat)
    for m in list(bpy.data.materials):
        if m != mat:
            bpy.data.materials.remove(m)
    for im in list(bpy.data.images):
        bpy.data.images.remove(im)
    ob.name = name
    log(f"final: {len(me.polygons)} triangles, {len(me.vertices)} verts")


# ------------------------------------------------------------------ 8. write and read back
def write(ob, me, out_glb, out_fbx, layers):
    """`layers` as for finish(); in the GLB each goes out as the custom attribute "_" + NAME.upper()."""
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    os.makedirs(os.path.dirname(out_glb), exist_ok=True)
    glb_kw = dict(filepath=out_glb, export_format="GLB", use_selection=True, export_yup=True, export_apply=True)
    props = bpy.ops.export_scene.gltf.get_rna_type().properties
    # In the GLB the colours travel as glTF custom attributes ("_COL", "_TIP", ...: floats, the sRGB screen numbers
    # as they are), not as COLOR_n: in Blender 5.2's glTF round trip the "Col" layer kept coming back plain white
    # whatever the mode (MATERIAL / ACTIVE / NAME, byte or float; Tools/diag/gltf_colour_modes.py), while custom
    # attributes come back by name with their values exact. Read back they are POINT-domain FLOAT_COLOR attributes
    # (the exporter splits the vertices where corners differ, so nothing is lost).
    custom = ["_" + lname.upper() for lname, _ in layers]
    for cname, (_, vals) in zip(custom, layers):
        me.attributes.new(cname, "FLOAT_COLOR", "CORNER").data.foreach_set("color", vals)
    for k, v in (("export_vertex_color", "NONE"), ("export_attributes", True),
                 ("export_normals", True), ("export_texcoords", False), ("export_materials", "EXPORT")):
        if k in props.keys():
            glb_kw[k] = v
    log("gltf options:", {k: v for k, v in glb_kw.items() if k != "filepath"})
    bpy.ops.export_scene.gltf(**glb_kw)
    log("wrote", out_glb, os.path.getsize(out_glb), "bytes")
    for cname in custom:                                                   # the FBX keeps layer names
        me.attributes.remove(me.attributes[cname])
    me.color_attributes.active_color = me.color_attributes["Col"]
    me.color_attributes.render_color_index = me.color_attributes.find("Col")

    if os.path.exists(out_fbx + ".meta"):
        # Unity already knows this file: it is an older asset (e.g. the hand-built v1s); a new one gets a new version
        raise SystemExit(f"refusing to write over {out_fbx}: Unity has imported it; raise the version number")
    os.makedirs(os.path.dirname(out_fbx), exist_ok=True)
    bpy.ops.export_scene.fbx(
        filepath=out_fbx, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
        colors_type="SRGB", add_leaf_bones=False, object_types={"MESH"}, path_mode="STRIP")
    log("wrote", out_fbx, os.path.getsize(out_fbx), "bytes")

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.gltf(filepath=out_glb)
    back = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
    for cname in custom:
        a = back.data.attributes.get(cname)
        if a is None:
            raise SystemExit(f"[prep_lotus] the GLB lost {cname}")
        vals = {tuple(round(c, 2) for c in a.data[i].color[:3]) for i in range(0, len(a.data), 3)}
        log(f"GLB read back: {cname} ({a.domain}, {a.data_type}): {len(vals)} distinct values, e.g. {sorted(vals)[:3]}")
    log("GLB read back:", len(back.data.polygons), "faces")


def run(args, name, paint, reference=False):
    """The whole pipeline. `paint(me, co, H, R, ref)` returns [(layer, values)], "Col" first; `ref` is, per face of
    the decimated mesh, the texture colour under it (only when `reference`), else None."""
    ob = load(args.glb)
    co = vertex_array(ob.data)
    cut = find_cut(co, args.cut, args.cut_below, args.widen)
    centre = weld_cut_cap(ob.data, cut, args.weld, cap=not args.no_cap)
    texref = TextureReference(ob.data) if reference else None
    me = decimate(ob, args.tris, name)
    clean(me, args.min_island)
    ref = None
    if texref:
        centres = np.empty(len(me.polygons) * 3)
        me.polygons.foreach_get("center", centres)
        ref = texref.colours_near(centres.reshape(-1, 3))
    co, H, R = normalise(me, centre, cut)
    prepare_layers(me, args.sharp)
    layers = paint(me, co, H, R, ref)
    finish(ob, me, name, layers)
    write(ob, me, args.out_glb, args.out_fbx, layers)
