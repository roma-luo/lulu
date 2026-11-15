"""One-off check (2026-11-14): how a colour written through bmesh loops.layers.color comes back in Blender 5.2
(attribute type, and the value the mesh holds), to explain why the river's flat tones came out the wrong colour."""
import bmesh
import bpy

bm = bmesh.new()
lay = bm.loops.layers.color.new("Col")
vs = [bm.verts.new(p) for p in ((0, 0, 0), (1, 0, 0), (0, 1, 0))]
f = bm.faces.new(vs)
for loop in f.loops:
    loop[lay] = (0.022, 0.073, 0.089, 1.0)
me = bpy.data.meshes.new("t")
bm.to_mesh(me)
for a in me.color_attributes:
    print("[diag] attribute", a.name, a.data_type, a.domain, tuple(round(x, 4) for x in a.data[0].color), "srgb:", tuple(round(x, 4) for x in a.data[0].color_srgb))
