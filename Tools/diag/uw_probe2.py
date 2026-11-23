"""One-off (no render, no file written): the 5.2 compositor Glare node's inputs, and what the game's boat model is like
from below.
    bash Tools/cli/blender.sh --python Tools/diag/uw_probe2.py
"""
import os

import bmesh
import bpy
from mathutils import Vector

g = bpy.data.node_groups.new("probe", "CompositorNodeTree")
gl = g.nodes.new("CompositorNodeGlare")
for s in gl.inputs:
    extra = ""
    if s.type == "MENU" or hasattr(s, "default_value") and isinstance(getattr(s, "default_value", None), str):
        try:
            extra = f" = {s.default_value!r}"
        except Exception:
            pass
    print(f"[probe] glare input {s.name!r} ({s.bl_idname}){extra}")
for p in gl.bl_rna.properties:
    if p.identifier not in ("rna_type", "name", "label", "location", "width", "height"):
        print(f"[probe] glare prop {p.identifier}")
try:
    t = gl.inputs["Type"]
    for v in ("Sun Beams", "SUN_BEAMS", "Streaks", "Fog Glow"):
        try:
            t.default_value = v
            print("[probe] Type accepts", v)
        except Exception as e:
            print("[probe] Type refuses", v, e)
except Exception as e:
    print("[probe] no Type input", e)
for nm in ("CompositorNodeDBlur", "CompositorNodeDirectionalBlur", "CompositorNodeSunBeams"):
    try:
        n = g.nodes.new(nm)
        print(f"[probe] {nm} ok; inputs: {[s.name for s in n.inputs]}")
    except Exception as e:
        print(f"[probe] {nm} missing: {e}")

root = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", ".."))
bpy.ops.import_scene.fbx(filepath=os.path.join(root, "Assets/Art/Generated/prop/prop_boat_v1.fbx"))
for o in bpy.context.selected_objects:
    if o.type != "MESH":
        continue
    bpy.context.view_layer.update()
    pts = [o.matrix_world @ v.co for v in o.data.vertices]
    mn = Vector((min(p.x for p in pts), min(p.y for p in pts), min(p.z for p in pts)))
    mx = Vector((max(p.x for p in pts), max(p.y for p in pts), max(p.z for p in pts)))
    bm = bmesh.new()
    bm.from_mesh(o.data)
    bm.transform(o.matrix_world)
    bm.normal_update()
    boundary = sum(1 for e in bm.edges if e.is_boundary)
    down = sum(f.calc_area() for f in bm.faces if f.normal.z < -0.5)
    flat_bottom = sum(f.calc_area() for f in bm.faces if f.normal.z < -0.95)
    print(f"[probe] boat mesh {o.name}: {len(bm.verts)} verts {len(bm.faces)} faces, size {tuple(round(c, 2) for c in mx - mn)}, "
          f"boundary edges {boundary}, area facing down {down:.2f} m2 (of it flat, facing straight down: {flat_bottom:.2f})")
    # the outline of the bottom: x range at a few lengthwise slices, near the lowest z
    axis = 0 if (mx.x - mn.x) > (mx.y - mn.y) else 1
    for k in range(7):
        t = mn[axis] + (mx[axis] - mn[axis]) * (k + 0.5) / 7
        sl = [p for p in pts if abs(p[axis] - t) < (mx[axis] - mn[axis]) / 14]
        if sl:
            other = 1 - axis
            low = min(p.z for p in sl)
            print(f"[probe]   slice {k}: width {max(p[other] for p in sl) - min(p[other] for p in sl):.2f}, lowest z {low:.2f}")
    bm.free()
