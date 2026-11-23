"""Side by side: the target on the left, a render on the right, both at the target's height (PIL).

    python Tools/blender/ending/compare.py <target.png> <render.png> <out.jpg> [--height 441]
"""
import argparse

from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("target")
ap.add_argument("render")
ap.add_argument("out")
ap.add_argument("--height", type=int, default=0, help="height of both halves (default: the target's own)")
ap.add_argument("--gap", type=int, default=8)
a = ap.parse_args()

t = Image.open(a.target).convert("RGB")
r = Image.open(a.render).convert("RGB")
h = a.height or t.height
t = t.resize((round(t.width * h / t.height), h), Image.LANCZOS)
r = r.resize((t.width, h), Image.LANCZOS)      # same size as the target half
out = Image.new("RGB", (t.width * 2 + a.gap, h), (0, 0, 0))
out.paste(t, (0, 0))
out.paste(r, (t.width + a.gap, 0))
out.save(a.out, quality=92)
print(f"[compare] {a.out} ({out.width}x{out.height})")
