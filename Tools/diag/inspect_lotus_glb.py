"""One-off: what is in the Tripo lotus GLB (bounds, counts, where the stem ends). Read-only.

    bash Tools/cli/blender.sh --python <abs>/Tools/diag/inspect_lotus_glb.py -- <glb>
"""
import sys
import time

import bpy
import numpy as np

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
t = time.time()
bpy.ops.import_scene.gltf(filepath=path)
print(f"[inspect] import {time.time() - t:.1f}s")
for o in bpy.context.scene.objects:
    print("[inspect] obj", o.name, o.type, tuple(round(v, 3) for v in o.location), tuple(round(v, 3) for v in o.rotation_euler), tuple(round(v, 3) for v in o.scale), "parent", o.parent.name if o.parent else None)
    if o.type != "MESH":
        continue
    me = o.data
    n = len(me.vertices)
    co = np.empty(n * 3)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    co = (np.array(o.matrix_world)[:3, :3] @ co.T).T + np.array(o.matrix_world)[:3, 3]
    print("[inspect] verts", n, "polys", len(me.polygons), "attrs", [a.name for a in me.attributes], "mats", [m.name for m in me.materials])
    lo, hi = co.min(0), co.max(0)
    print("[inspect] bounds lo", lo.round(3), "hi", hi.round(3))
    # a horizontal profile: radius of the cloud at each height
    zs = np.linspace(lo[2], hi[2], 41)
    cx, cy = np.median(co[:, 0]), np.median(co[:, 1])
    for k in range(40):
        m = (co[:, 2] >= zs[k]) & (co[:, 2] < zs[k + 1])
        if m.sum() == 0:
            print(f"[inspect] z {zs[k]:.3f} empty")
            continue
        sel = co[m]
        r = np.hypot(sel[:, 0] - cx, sel[:, 1] - cy)
        print(f"[inspect] z {zs[k]:.3f}..{zs[k + 1]:.3f} n={m.sum():7d} centre=({sel[:, 0].mean():.3f},{sel[:, 1].mean():.3f}) rmax={r.max():.3f} r50={np.median(r):.3f}")
for m in bpy.data.materials:
    if m.node_tree:
        print("[inspect] material", m.name, [nd.type for nd in m.node_tree.nodes])
