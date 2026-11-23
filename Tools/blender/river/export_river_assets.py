"""The river's leaves and stems as game assets, exported from the Blender scene's own geometry
(Docs/RIVER_PORT_PLAN.md §2; Roma, 2026-11-14, of the Blender river: "非常不错", "搬").

    bash Tools/cli/blender.sh --python Tools/blender/river/export_river_assets.py -- --version 2 --only plant_lotus_disc
    bash Tools/cli/blender.sh --python Tools/blender/river/export_river_assets.py -- --check
        [--seg 96] [--rho 0.3,0.55,0.75,0.9,1.0 | --rho "" --rings 6] [--version N] [--only id,id] [--check]
        [--out-dir <folder>] [--replace-unimported]

What it writes (Assets/Art/Generated/plant/, CLAUDE.md §5 naming; it refuses to write over a file Unity has
already imported: raise --version instead):
  * plant_lotus_disc, _b, _c, _d   a standing leaf: the outline and the shape of scene_layers.leaf() (the rim in slow
                                    waves, cupped, one side curled up on _c and _d), radius 1 m, its navel at the
                                    origin, its upper face up (+Y in Unity), no stem. UV0 = (the way round 0..1, navel
                                    to rim 0..1), as in the Blender scene: Lulu/Leaf draws the veins, the colour grade
                                    and the wash from it. No vertex colours (Lulu/Leaf does not read any).
  * plant_lotus_disc_pad            a pad on the water: flat, with the V-shaped notch, its lips rounded.
  * plant_lotus_disc_old            an old leaf hanging from its navel like a shut umbrella (leaf(droop=1)).
  * plant_lotus_stem                a straight tube 1 m tall along +Y, radius 1 at the foot, narrowing 40 % to the
                                    top, 12 rings x 5 sides as scene_layers.tube(); UV0.y = 0 at the foot .. 1 at
                                    the top. Lulu/Flat bends it into the scene's S in its vertex stage.

(River MVP, 2026-11-15) The leaf is no longer a copy of an old leaf(): leaf_mesh() below is the same formula as
scene_layers.leaf() with the number of points round (--seg) and rings out (--rings) free, and every number of the
shape (LEAF_ROUND, LEAF_NOTCH_ROUND, LEAF_FOLD_SOFT) is read from scene_layers.py's LOOK block (parsed, not run: running
scene_layers builds and renders the whole scene). --check proves the two are the same: it pulls scene_layers.leaf()'s
own source out of the file, runs it on stand-ins (no scene), and compares it vertex by vertex with leaf_mesh() at the
scene's own sampling (120 x 10); it stops if they differ, and it runs before every export.

Sampling: the scene draws 120 points round, 10 rings (2280 triangles a leaf). The game draws thousands of them, so
the export takes 96 points round and 5 rings, closer together towards the rim where the cup, the waves and the curl
bend (--rho 0.3,0.55,0.75,0.9,1.0): 864 triangles, 5.6 points to a wave of the rim's 17-fold ripple (the scene 7,
v1 2.4). 72 points x 6 even rings (792) was tried: the ripple's waves show as small corners at 4 points a wave, for
9 % fewer triangles. The pad's notch is the cells inside the scene's 9 degrees, rounded up (96: 3 cells, 11 degrees).

The leaves' random phases come from their own random.Random (seeds below), so a re-export is the same file.
"""
import argparse
import ast
import math
import os
import random
import sys
import types

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_DIR = os.path.join(REPO, "Assets", "Art", "Generated", "plant")
SCENE = os.path.join(HERE, "scene_layers.py")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ap = argparse.ArgumentParser()
ap.add_argument("--version", type=int, default=1)
ap.add_argument("--only", default="", help="comma-separated asset IDs (default: all)")
ap.add_argument("--seg", type=int, default=96, help="points round the rim (the scene: 120)")
ap.add_argument("--rings", type=int, default=5, help="even rings from the navel to the rim, when --rho is empty (the scene: 10)")
ap.add_argument("--rho", default="0.3,0.55,0.75,0.9,1.0", help="where the rings sit, navel 0 .. rim 1, comma-separated, rising, ending at 1 "
                                          "(overrides --rings; the scene's are even)")
ap.add_argument("--check", action="store_true", help="only compare leaf_mesh() with scene_layers.leaf(); write nothing")
ap.add_argument("--out-dir", default="", help="write here instead of Assets/Art/Generated/plant (for trying samplings)")
ap.add_argument("--replace-unimported", action="store_true",
                help="write over a file of this version that Unity has not imported yet (no .meta beside it)")
args = ap.parse_args(argv)
if args.out_dir:
    OUT_DIR = os.path.abspath(args.out_dir)
RHO = [float(v) for v in args.rho.split(",")] if args.rho else None

# (id, seed, cup, wave, fold, notch, droop): the leaf() arguments of each variant. The standing leaves span the
# scene's own ranges (cup R(0.06, 0.16), wave R(0.02, 0.06), fold R(0.2, 0.6) on 30 %).
LEAVES = [
    ("plant_lotus_disc", 11, 0.10, 0.035, 0.0, False, 0.0),
    ("plant_lotus_disc_b", 23, 0.15, 0.055, 0.0, False, 0.0),
    ("plant_lotus_disc_c", 37, 0.08, 0.030, 0.40, False, 0.0),
    ("plant_lotus_disc_d", 41, 0.12, 0.045, 0.55, False, 0.0),
    ("plant_lotus_disc_pad", 53, 0.0, 0.0, 0.0, True, 0.0),
    ("plant_lotus_disc_old", 67, 0.0, 0.07, 0.0, False, 1.0),
]

# ---------------------------------------------------------------- the scene's numbers, read, not run
SRC = open(SCENE, encoding="utf-8").read()
TREE = ast.parse(SRC)


def look(name):
    """the value a top-level `NAME = <literal>` in scene_layers.py gives (the LOOK block)"""
    for node in TREE.body:
        if isinstance(node, ast.Assign) and any(isinstance(t, ast.Name) and t.id == name for t in node.targets):
            return ast.literal_eval(node.value)
    raise SystemExit(f"[export_river_assets] scene_layers.py has no {name}")


LEAF_ROUND = look("LEAF_ROUND")
LEAF_NOTCH_ROUND = look("LEAF_NOTCH_ROUND")
LEAF_FOLD_SOFT = look("LEAF_FOLD_SOFT")


def scene_sampling():
    """(seg, rings) the scene's leaf() uses"""
    if LEAF_ROUND > 0:
        return int(round(40 * (1 + 2 * LEAF_ROUND))), 6 + int(round(4 * LEAF_ROUND))
    return 40, 6


def notch_cells(seg):
    """how many cells round the pad's notch takes out: scene_layers' rule (i < seg / 40, one at 40)"""
    return 1 if seg == 40 else int(math.ceil(seg / 40.0 - 1e-9))


# ---------------------------------------------------------------- the leaf
def leaf_points(seed, cup, wave, fold, notch, droop, seg, rings, rhos=None):
    """scene_layers.leaf() with radius 1, at the origin, untilted (upper face +Z here, +Y in Unity): its vertices (the
    navel's point first, then ring after ring) and its faces as (vertex indices, uvs). The same formula line by line;
    only seg / rings are free, and the notch's lips are rounded at the edge of the cells actually taken out (the
    scene's 9 degrees at 40 and 120 points)."""
    rr = random.Random(seed)
    R = lambda a, b: rr.uniform(a, b)
    radius = 1.0
    ph, ph2, ph3 = R(0, 6.28), R(0, 6.28), R(0, 6.28)
    fold_at = R(0, 6.28)
    cut = notch_cells(seg)
    w_ = cut / seg * math.tau
    verts = [(0.0, 0.0, -cup * radius * 0.5)]
    faces = []
    prev = None
    rhos = rhos or [k / rings for k in range(1, rings + 1)]
    for k, rho in enumerate(rhos, start=1):
        row = []
        for i in range(seg):
            a = i / seg * math.tau
            r = radius * rho * (1 + 0.05 * math.sin(3 * a + ph) + 0.03 * math.sin(5 * a + ph2) + 0.012 * rho * math.sin(17 * a + ph3))
            z = cup * radius * (rho * rho - 0.5) + wave * radius * rho ** 3 * (math.sin(4 * a + ph) + 0.5 * math.sin(9 * a + ph2))
            near = max(0.0, math.cos(a - fold_at)) ** 3
            lift = fold * radius * near * max(0.0, rho - 0.55) ** 1.5 * 2.6
            if LEAF_FOLD_SOFT > 0:
                soft_ = fold * radius * math.sqrt(near) * 0.785 * rho ** 3
                lift = (lift + (soft_ - lift) * LEAF_FOLD_SOFT) * (1.0 - 0.4 * LEAF_FOLD_SOFT)
            z += lift
            r -= lift * 0.55 * (1.0 - 0.6 * LEAF_FOLD_SOFT)
            z -= droop * radius * rho ** 1.6
            r *= 1.0 - droop * 0.45 * rho
            if notch and LEAF_ROUND > 0 and LEAF_NOTCH_ROUND > 0:
                ad = min(a, max(0.0, a - w_), math.tau - a) if a >= w_ else 0.0
                r *= 1.0 - LEAF_NOTCH_ROUND * LEAF_ROUND * rho ** 3 * math.exp(-(ad / 0.12) ** 2)
            row.append(len(verts))
            verts.append((math.cos(a) * r, math.sin(a) * r, z))
        for i in range(seg):
            if notch and i < cut:
                continue
            j = (i + 1) % seg
            u0, u1 = i / seg, (i + 1) / seg            # (u1 = 1 at the seam: the scene wraps it to 0)
            if prev is None:
                faces.append(([0, row[i], row[j]], [((u0 + u1) * 0.5, 0.0), (u0, rho), (u1, rho)]))
            else:
                rp = rhos[k - 2]
                faces.append(([prev[i], row[i], row[j], prev[j]], [(u0, rp), (u0, rho), (u1, rho), (u1, rp)]))
        prev = row
    return verts, faces


def leaf_mesh(name, seed, cup, wave, fold, notch, droop):
    verts, faces = leaf_points(seed, cup, wave, fold, notch, droop, args.seg, args.rings, RHO)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    bv = [bm.verts.new(Vector(p)) for p in verts]
    for idx, uvs in faces:
        try:
            f = bm.faces.new([bv[i] for i in idx])
        except ValueError:
            continue
        for loop, uv in zip(f.loops, uvs):
            loop[uvl].uv = uv
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    return me


# ---------------------------------------------------------------- the check against scene_layers.leaf() itself
def scene_leaf_points(seed, cup, wave, fold, notch, droop):
    """runs scene_layers.leaf()'s own source (cut out of the file) on stand-ins for the scene: its vertices and faces"""
    fn = next(n for n in TREE.body if isinstance(n, ast.FunctionDef) and n.name == "leaf")
    code = compile(ast.Module(body=[fn], type_ignores=[]), SCENE, "exec")

    class V:
        def __init__(self, co):
            self.co = Vector(co)

    class Layers(dict):
        def get(self, k):
            return dict.get(self, k)

        def new(self, k):
            self[k] = k
            return k

    class BM:
        def __init__(self):
            self.made = []
            self.loops = types.SimpleNamespace(layers=types.SimpleNamespace(uv=Layers()))
            self.verts = types.SimpleNamespace(new=self._new)

        def _new(self, co):
            v = V(co)
            self.made.append(v)
            return v

    class Stub:
        name = "export_check"

        def __init__(self):
            self.bm = BM()
            self.faces = []

        def face(self, verts, cols, uvs=None, flat=None):
            self.faces.append([self.bm.made.index(v) for v in verts])
            return None

    rr = random.Random(seed)
    ns = dict(math=math, Vector=Vector, Matrix=Matrix, R=lambda a, b: rr.uniform(a, b), LEAF_N=[0], LEAF_MOVE={},
              LEAF_SKIP=[], leaf_place=lambda i: (Vector((0, 0, 0)), 0.0, 0.0, False, 1.0), discard=None, CUR_ID=[0],
              LEAF_ROUND=LEAF_ROUND, LEAF_NOTCH_ROUND=LEAF_NOTCH_ROUND, LEAF_FOLD_SOFT=LEAF_FOLD_SOFT, LEAVES=[],
              LEAF_META=[], LEAF_MESH=[], mix=lambda a, b, t: a, BLACK=None, C=lambda *a: None, FLAT_TONE_OF={},
              WASH_MAIN_DIR=(1.0, 0.0, 0.0), args=types.SimpleNamespace(leaf_table=False))
    exec(code, ns)
    b = Stub()
    ns["leaf"](b, (0.0, 0.0, 0.0), 1.0, None, tilt=0.0, heading=0.0, cup=cup, wave=wave, notch=notch, fold=fold,
               droop=droop, placed=True)
    return [tuple(v.co) for v in b.bm.made], b.faces


def check():
    seg, rings = scene_sampling()
    worst = 0.0
    for (aid, seed, cup, wave, fold, notch, droop) in LEAVES:
        sv, sf = scene_leaf_points(seed, cup, wave, fold, notch, droop)
        ev, ef = leaf_points(seed, cup, wave, fold, notch, droop, seg, rings)
        if len(sv) != len(ev) or [f for f in sf] != [f for f, _ in ef]:
            raise SystemExit(f"[export_river_assets] CHECK FAILED {aid}: {len(sv)} / {len(ev)} vertices, "
                             f"{len(sf)} / {len(ef)} faces (scene / export)")
        d = max(max(abs(a - b) for a, b in zip(p, q)) for p, q in zip(sv, ev))
        worst = max(worst, d)
        print(f"[export_river_assets] check {aid}: {len(sv)} vertices, {len(sf)} faces at {seg} x {rings}, "
              f"largest difference {d:.2e} m")
    if worst > 1e-6:
        raise SystemExit(f"[export_river_assets] CHECK FAILED: the export's leaf is not scene_layers.leaf() ({worst:.2e} m)")
    print(f"[export_river_assets] check passed: leaf_mesh() is scene_layers.leaf() (LEAF_ROUND {LEAF_ROUND}, "
          f"LEAF_NOTCH_ROUND {LEAF_NOTCH_ROUND}, LEAF_FOLD_SOFT {LEAF_FOLD_SOFT})")


# ---------------------------------------------------------------- the stem (unchanged)
def stem_mesh(name):
    """scene_layers.tube() for a straight stem: 12 rings (13 points), 5 sides, taper 0.4, radius 1, 1 m tall."""
    n, sides, taper = 12, 5, 0.4
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    rings = []
    for k in range(n + 1):
        t = k / n
        w = 1.0 - taper * t
        rings.append([bm.verts.new(Vector((math.cos(a) * w, math.sin(a) * w, t))) for a in [s / sides * math.tau for s in range(sides)]])
    for k in range(n):
        for i in range(sides):
            j = (i + 1) % sides
            f = bm.faces.new([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]])
            for loop, uv in zip(f.loops, [(i / sides, k / n), ((i + 1) / sides, k / n), ((i + 1) / sides, (k + 1) / n), (i / sides, (k + 1) / n)]):
                loop[uvl].uv = uv
    # a cap at the top (the foot is under the water or the ground)
    top = bm.verts.new(Vector((0, 0, 1.0)))
    for i in range(sides):
        j = (i + 1) % sides
        f = bm.faces.new([rings[n][i], rings[n][j], top])
        for loop in f.loops:
            loop[uvl].uv = (0.5, 1.0)
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    return me


def export(build, asset_id):
    path = os.path.join(OUT_DIR, f"{asset_id}_v{args.version}.fbx")
    if os.path.exists(path + ".meta"):
        raise SystemExit(f"refusing to write over {path}: Unity has imported it; raise --version")
    if os.path.exists(path) and not args.replace_unimported:
        raise SystemExit(f"refusing to write over {path}: it is there already (--replace-unimported to redo it before Unity sees it)")
    bpy.ops.wm.read_factory_settings(use_empty=True)
    me = build()                    # (after the reset: it empties bpy.data)
    ob = bpy.data.objects.new(asset_id, me)
    bpy.context.scene.collection.objects.link(ob)
    bpy.ops.object.select_all(action="DESELECT")
    ob.select_set(True)
    bpy.context.view_layer.objects.active = ob
    os.makedirs(OUT_DIR, exist_ok=True)
    # (the same axes as lotus_prep.write(): Blender's +Z up becomes Unity's +Y)
    bpy.ops.export_scene.fbx(
        filepath=path, use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
        add_leaf_bones=False, object_types={"MESH"}, path_mode="STRIP")
    tris = sum(len(p.vertices) - 2 for p in me.polygons)
    print(f"[export_river_assets] wrote {path}: {len(me.polygons)} faces, {tris} triangles, {len(me.vertices)} verts")


check()
if not args.check:
    only = {s.strip() for s in args.only.split(",") if s.strip()}
    print(f"[export_river_assets] sampling {args.seg} points round x "
          + (f"{len(RHO)} rings at {RHO}" if RHO else f"{args.rings} even rings"))
    for (aid, seed, cup, wave, fold, notch, droop) in LEAVES:
        if only and aid not in only:
            continue
        export(lambda: leaf_mesh(aid, seed, cup, wave, fold, notch, droop), aid)
    if not only or "plant_lotus_stem" in only:
        export(lambda: stem_mesh("plant_lotus_stem"), "plant_lotus_stem")
print("[export_river_assets] done")
