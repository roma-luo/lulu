"""Compares two FBX files of the same rigged character frame by frame: how far any skinned vertex moves apart.

    bash Tools/cli/blender.sh --python Tools/blender/compare_rigs.py -- --a <original.fbx> --b <reexport.fbx>

Actions are matched by the part of their name starting with "Lulu_" (or the whole name). Both models are
measured in metres after import, at every frame of every matched action. Prints the largest deviation per action.
"""
import argparse
import sys

import bpy


def load(path, tag):
    before = set(bpy.data.objects)
    acts_before = set(bpy.data.actions)
    bpy.ops.import_scene.fbx(filepath=path, use_anim=True, ignore_leaf_bones=False, automatic_bone_orientation=False)
    objs = [o for o in bpy.data.objects if o not in before]
    acts = [x for x in bpy.data.actions if x not in acts_before]
    arm = next(o for o in objs if o.type == "ARMATURE")
    mesh = next(o for o in objs if o.type == "MESH")
    named = {}
    for x in acts:
        key = next((p for p in x.name.split("|") if p.startswith("Lulu_")), x.name)
        named[key] = x
    print(f"[compare] {tag}: {path} actions {sorted(named)}")
    return arm, mesh, named


def assign(arm, act):
    ad = arm.animation_data or arm.animation_data_create()
    ad.action = act
    if getattr(act, "slots", None) and len(act.slots):
        try:
            ad.action_slot = act.slots[0]
        except Exception:
            pass


def verts(mesh):
    dg = bpy.context.evaluated_depsgraph_get()
    ev = mesh.evaluated_get(dg)
    me = ev.to_mesh()
    pts = [ev.matrix_world @ v.co for v in me.vertices]
    ev.to_mesh_clear()
    return pts


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--a", required=True)
    ap.add_argument("--b", required=True)
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    bpy.ops.wm.read_factory_settings(use_empty=True)
    scene = bpy.context.scene
    armA, meshA, actsA = load(a.a, "A")
    armB, meshB, actsB = load(a.b, "B")
    worst_all = 0.0
    for key in sorted(set(actsA) & set(actsB)):
        assign(armA, actsA[key]); assign(armB, actsB[key])
        f0, f1 = actsA[key].frame_range
        g0, g1 = actsB[key].frame_range
        worst, at = 0.0, None
        for f in range(int(f0), int(f1) + 1):
            scene.frame_set(f)
            pa, pb = verts(meshA), verts(meshB)
            if len(pa) != len(pb):
                print(f"[compare] vertex counts differ: {len(pa)} vs {len(pb)}")
                return
            d = max((x - y).length for x, y in zip(pa, pb))
            if d > worst:
                worst, at = d, f
        worst_all = max(worst_all, worst)
        print(f"[compare] {key}: frames A {f0:.0f}-{f1:.0f}, B {g0:.0f}-{g1:.0f}; largest vertex deviation {worst * 100:.4f} cm at frame {at}")
    missing = set(actsA) ^ set(actsB)
    if missing:
        print(f"[compare] actions only in one file: {sorted(missing)}")
    print(f"[compare] worst over all: {worst_all * 100:.4f} cm")


if __name__ == "__main__":
    main()
