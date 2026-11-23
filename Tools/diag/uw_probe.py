"""One-off: open stream_under.blend and print where a few objects are on the under camera's screen (no render, no write).
    bash Tools/cli/blender.sh <abs>/stream_under.blend --python Tools/diag/uw_probe.py
"""
import bpy
from bpy_extras.object_utils import world_to_camera_view
from mathutils import Vector

sc = bpy.context.scene
co = sc.camera
print("[probe] camera", tuple(round(v, 2) for v in co.location), tuple(round(v, 2) for v in co.rotation_euler))
for nm in ("uw_fish", "lulu_uw", "uw_flower", "boat"):
    ob = bpy.data.objects.get(nm)
    if ob is None:
        print("[probe] no", nm)
        continue
    if ob.type == "MESH":
        me = ob.data
        print(f"[probe] {nm}: {len(me.vertices)} verts, {len(me.polygons)} faces, hide_render {ob.hide_render}, mats {[m.name for m in me.materials]}")
        # cluster vertex positions coarsely
        pts = [ob.matrix_world @ v.co for v in list(me.vertices)[::200]]
    else:
        pts = [ob.matrix_world.translation]
    for p in pts[:12]:
        s = world_to_camera_view(sc, co, p)
        print(f"[probe]   world {tuple(round(c, 2) for c in p)} screen {round(s.x, 2)}, {round(1 - s.y, 2)} depth {round(s.z, 2)}")
