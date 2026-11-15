"""The river's leaves and stems as game assets, exported from the Blender scene's own geometry
(Docs/RIVER_PORT_PLAN.md §2; Roma, 2026-11-14, of the Blender river: "非常不错", "搬").

    bash Tools/cli/blender.sh --python Tools/blender/river/export_river_assets.py
    bash Tools/cli/blender.sh --python Tools/blender/river/export_river_assets.py -- --only plant_lotus_stem --version 2

What it writes (Assets/Art/Generated/plant/, CLAUDE.md §5 naming; it refuses to write over a file Unity has
already imported: raise --version instead):
  * plant_lotus_disc, _b, _c, _d   a standing leaf: the geometry of scene_layers.leaf() copied as it is (40
                                    segments round, 6 rings out, the rim in slow waves, cupped, one side folded
                                    up on _c and _d), radius 1 m, its navel at the origin, its upper face up (+Y
                                    in Unity), no stem. UV0 = (the way round 0..1, navel to rim 0..1), as in the
                                    Blender scene: Lulu/Leaf draws the veins, the colour grade and the wash from it.
  * plant_lotus_disc_pad            a pad on the water: flat, with the V-shaped notch (leaf(notch=True, cup=0)).
  * plant_lotus_disc_old            an old leaf hanging from its navel like a shut umbrella (leaf(droop=1)).
  * plant_lotus_stem                a straight tube 1 m tall along +Y, radius 1 at the foot, narrowing 40 % to the
                                    top, 12 rings x 5 sides as scene_layers.tube(); UV0.y = 0 at the foot .. 1 at
                                    the top. Lulu/Flat bends it into the scene's S (one long bow and a smaller one
                                    against it) in its vertex stage, so the bow is right whatever the instance's
                                    length and width (a curve modelled in would be squashed by the thin x/z scale).

The leaves' random phases come from their own random.Random (seeds below), so a re-export is the same file.
"""
import argparse
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.abspath(os.path.join(HERE, "..", "..", ".."))
OUT_DIR = os.path.join(REPO, "Assets", "Art", "Generated", "plant")

argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
ap = argparse.ArgumentParser()
ap.add_argument("--version", type=int, default=1)
ap.add_argument("--only", default="", help="comma-separated asset IDs (default: all)")
args = ap.parse_args(argv)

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


def leaf_mesh(name, seed, cup, wave, fold, notch, droop):
    """scene_layers.leaf() with radius 1, at the origin, untilted (its upper face +Z here, +Y in Unity)."""
    rr = random.Random(seed)
    R = lambda a, b: rr.uniform(a, b)
    radius = 1.0
    seg, rings = 40, 6
    ph, ph2, ph3 = R(0, 6.28), R(0, 6.28), R(0, 6.28)
    fold_at = R(0, 6.28)
    bm = bmesh.new()
    uvl = bm.loops.layers.uv.new("UVMap")
    centre = bm.verts.new(Vector((0, 0, -cup * radius * 0.5)))
    prev = None
    for k in range(1, rings + 1):
        rho = k / rings
        row = []
        for i in range(seg):
            a = i / seg * math.tau
            r = radius * rho * (1 + 0.05 * math.sin(3 * a + ph) + 0.03 * math.sin(5 * a + ph2) + 0.012 * rho * math.sin(17 * a + ph3))
            z = cup * radius * (rho * rho - 0.5) + wave * radius * rho ** 3 * (math.sin(4 * a + ph) + 0.5 * math.sin(9 * a + ph2))
            near = max(0.0, math.cos(a - fold_at)) ** 3
            lift = fold * radius * near * max(0.0, rho - 0.55) ** 1.5 * 2.6
            z += lift
            r -= lift * 0.55
            z -= droop * radius * rho ** 1.6
            r *= 1.0 - droop * 0.45 * rho
            row.append(bm.verts.new(Vector((math.cos(a) * r, math.sin(a) * r, z))))
        for i in range(seg):
            if notch and i == 0:
                continue
            j = (i + 1) % seg
            u0, u1 = i / seg, (i + 1) / seg
            if j == 0:
                u1 = 1.0
            try:
                if prev is None:
                    f = bm.faces.new([centre, row[i], row[j]])
                    uvs = [((u0 + u1) * 0.5, 0.0), (u0, rho), (u1, rho)]
                else:
                    rp = (k - 1) / rings
                    f = bm.faces.new([prev[i], row[i], row[j], prev[j]])
                    uvs = [(u0, rp), (u0, rho), (u1, rho), (u1, rp)]
            except ValueError:
                continue
            for loop, uv in zip(f.loops, uvs):
                loop[uvl].uv = uv
        prev = row
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    for p in me.polygons:
        p.use_smooth = True
    return me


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
    print(f"[export_river_assets] wrote {path}: {len(me.polygons)} faces, {len(me.vertices)} verts")


only = {s.strip() for s in args.only.split(",") if s.strip()}
for (aid, seed, cup, wave, fold, notch, droop) in LEAVES:
    if only and aid not in only:
        continue
    export(lambda: leaf_mesh(aid, seed, cup, wave, fold, notch, droop), aid)
if not only or "plant_lotus_stem" in only:
    export(lambda: stem_mesh("plant_lotus_stem"), "plant_lotus_stem")
print("[export_river_assets] done")
