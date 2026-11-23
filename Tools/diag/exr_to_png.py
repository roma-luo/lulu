"""One-off: an EXR (linear) to a PNG (sRGB, as the picture would show it), for looking at the water's mirrored render.

    bash Tools/cli/blender.sh --background --python Tools/diag/exr_to_png.py -- <in.exr> <out.png>
"""
import sys

import bpy

src, dst = sys.argv[sys.argv.index("--") + 1:][:2]
img = bpy.data.images.load(src)
sc = bpy.context.scene
sc.view_settings.view_transform = "Standard"
sc.render.image_settings.file_format = "PNG"
sc.render.image_settings.color_depth = "8"
img.save_render(dst, scene=sc)
print("[exr_to_png] wrote", dst, img.size[:])
