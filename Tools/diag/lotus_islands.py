"""One-off: how the Tripo lotus is put together (loose pieces, open edges, single or double sheets). Read-only.

    bash Tools/cli/blender.sh --python <abs>/Tools/diag/lotus_islands.py -- <glb>
"""
import sys

import bpy
import numpy as np

path = sys.argv[sys.argv.index("--") + 1]
bpy.ops.wm.read_factory_settings(use_empty=True)
bpy.ops.import_scene.gltf(filepath=path)
ob = [o for o in bpy.context.scene.objects if o.type == "MESH"][0]
me = ob.data
nv, ne, nf = len(me.vertices), len(me.edges), len(me.polygons)
ev = np.empty(ne * 2, dtype=np.int64)
me.edges.foreach_get("vertices", ev)
ev = ev.reshape(-1, 2)
# union-find over vertices
parent = np.arange(nv)


def find_all(p):
    while True:
        q = p[p]
        if np.array_equal(q, p):
            return p
        p = q


for _ in range(60):
    a, b = parent[ev[:, 0]], parent[ev[:, 1]]
    lo = np.minimum(a, b)
    np.minimum.at(parent, ev[:, 0], lo)
    np.minimum.at(parent, ev[:, 1], lo)
    parent = find_all(parent)
    a, b = parent[ev[:, 0]], parent[ev[:, 1]]
    if np.all(a == b):
        break
labels, counts = np.unique(parent, return_counts=True)
order = np.argsort(-counts)
print("[islands] verts", nv, "pieces", len(labels))
co = np.empty(nv * 3)
me.vertices.foreach_get("co", co)
co = co.reshape(-1, 3)
# open edges per piece: an edge used by one face
fe = np.empty(len(me.loops), dtype=np.int64)
me.loops.foreach_get("edge_index", fe)
uses = np.bincount(fe, minlength=ne)
open_e = uses == 1
print("[islands] edges used once", int(open_e.sum()), "twice", int((uses == 2).sum()), "more", int((uses > 2).sum()))
for k in order[:40]:
    lab = labels[k]
    m = parent == lab
    sel = co[m]
    oe = open_e & m[ev[:, 0]]
    print(f"[islands] piece verts={counts[k]:7d} open_edges={int(oe.sum()):6d} lo={sel.min(0).round(3)} hi={sel.max(0).round(3)}")
small = counts[counts < 200]
print("[islands] pieces under 200 verts:", len(small), "holding", int(small.sum()), "verts")
# normals of a strip through a petal: are there two sheets facing away from each other?
pn = np.empty(nf * 3)
me.polygons.foreach_get("normal", pn)
pn = pn.reshape(-1, 3)
pc = np.empty(nf * 3)
me.polygons.foreach_get("center", pc)
pc = pc.reshape(-1, 3)
# a vertical ray at x=0.3, y=0 (through an outer petal): list the faces it passes near, with normal z
for x, y in ((0.30, 0.0), (-0.30, 0.0), (0.05, 0.30), (0.05, -0.30), (0.15, 0.0), (0.2, 0.2), (-0.2, -0.2)):
    m = (np.abs(pc[:, 0] - x) < 0.003) & (np.abs(pc[:, 1] - y) < 0.003)
    idx = np.where(m)[0]
    idx = idx[np.argsort(pc[idx, 2])]
    clusters, cur = [], []
    for i in idx:
        if cur and pc[i, 2] - pc[cur[-1], 2] > 0.002:
            clusters.append(cur)
            cur = []
        cur.append(i)
    if cur:
        clusters.append(cur)
    desc = [(round(float(pc[c, 2].mean()), 4), round(float(pn[c, 2].mean()), 2), len(c)) for c in clusters]
    print(f"[islands] column ({x},{y}) sheets (z, normal z, faces): {desc}")
