# One-off: where do tip_block's open (boundary) edges sit relative to the floor's edge?
# blender --python tip_rim_diag.py -- <alpine_static.fbx>
import sys
import bpy
import bmesh
from mathutils.kdtree import KDTree

fbx = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.fbx(filepath=fbx, axis_forward="-Z", axis_up="Y")
obs = {o.name.split(".")[0]: o for o in bpy.data.objects if o.type == "MESH"}
print("[diag] objects", sorted(obs))


def world_bm(o):
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.transform(o.matrix_world)
    return bm


fl = world_bm(obs["floor"])
kd = KDTree(len(fl.verts))
for v in fl.verts:
    kd.insert(v.co, v.index)
kd.balance()
fb = set()
for e in fl.edges:
    if len(e.link_faces) == 1:
        fb.update((e.verts[0].index, e.verts[1].index))
print("[diag] floor verts", len(fl.verts), "boundary verts", len(fb))
for nm in ("tip_block_l", "tip_block_r"):
    if nm not in obs:
        continue
    bm = world_bm(obs[nm])
    shared = {}
    for v in bm.verts:
        co, i, d = kd.find(v.co)
        if d < 0.02:
            shared[v.index] = i
    open_e = [e for e in bm.edges if len(e.link_faces) == 1]
    both = sum(1 for e in open_e if all(v.index in shared for v in e.verts))
    one = [e for e in open_e if sum(v.index in shared for v in e.verts) == 1]
    none = [e for e in open_e if not any(v.index in shared for v in e.verts)]
    print(f"[diag] {nm}: verts {len(bm.verts)} shared-with-floor {len(shared)} "
          f"(on floor boundary {sum(1 for i in shared.values() if i in fb)}) open edges {len(open_e)}: "
          f"both-shared {both}, one-shared {len(one)}, none {len(none)}")
    # faces touching a shared vertex that rise ABOVE the floor vertex they touch -> teeth
    up = 0
    samples = []
    for f in bm.faces:
        sv = [v for v in f.verts if v.index in shared]
        if not sv:
            continue
        top = max(v.co.z for v in f.verts)
        ref = max(v.co.z for v in sv)
        if top > ref + 0.3:
            up += 1
            if len(samples) < 12:
                c = f.calc_center_median()
                samples.append((round(c.x, 1), round(c.y, 1), round(top - ref, 2)))
    print(f"[diag] {nm}: faces at the rim rising above the shared floor vertex by >0.3 m: {up}", samples)
    # open edges near the floor (within 3 m of a floor vertex, not shared): ragged rims
    rag = []
    for e in none + one:
        m = (e.verts[0].co + e.verts[1].co) / 2
        co, i, d = kd.find(m)
        if d < 3.0:
            rag.append((round(m.x, 1), round(m.y, 1), round(m.z - co.z, 2)))
    print(f"[diag] {nm}: open edges within 3 m of the floor but not on it: {len(rag)}", rag[:15])
