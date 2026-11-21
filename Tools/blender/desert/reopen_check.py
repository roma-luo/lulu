"""Open a saved scene as is (no scene-building script) and render its active camera: a check that the file stands on
its own (packed textures, cameras, materials).

    bash Tools/cli/blender.sh <file.blend> --python Tools/blender/desert/reopen_check.py -- --out <abs.png> [--samples 128] [--camera start]
"""
import argparse
import sys

import bpy

ap = argparse.ArgumentParser()
ap.add_argument("--out", required=True)
ap.add_argument("--samples", type=int, default=128)
ap.add_argument("--camera", default="start")
a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
sc = bpy.context.scene
missing = [i.name for i in bpy.data.images if i.source == "FILE" and not i.packed_file and not i.has_data]
print("[reopen] images:", len(bpy.data.images), "packed:", sum(1 for i in bpy.data.images if i.packed_file),
      "missing:", missing)
print("[reopen] cameras:", sorted(o.name for o in bpy.data.objects if o.type == "CAMERA"))
if a.camera in bpy.data.objects:
    sc.camera = bpy.data.objects[a.camera]
prefs = bpy.context.preferences.addons["cycles"].preferences
for dev in ("OPTIX", "CUDA"):
    try:
        prefs.compute_device_type = dev
        prefs.get_devices()
        if any(d.type == dev for d in prefs.devices):
            for d in prefs.devices:
                d.use = d.type == dev
            sc.cycles.device = "GPU"
            break
    except Exception as e:
        print("[reopen] device", dev, e)
sc.cycles.samples = a.samples
sc.render.filepath = a.out
bpy.ops.render.render(write_still=True)
print("[reopen] rendered", a.out)
