"""One-off: where two renders differ (did the leaves move?).

    python Tools/diag/image_diff.py <a.png> <b.png> <out_overlay.png> [--thr 12]

Prints the share of pixels that differ by more than --thr (0..255, any channel), the largest difference, and the
differing pixels per cell of a 8 x 5 grid; writes an overlay: picture A dimmed to grey, differing pixels in red.
"""
import argparse

import numpy as np
from PIL import Image

ap = argparse.ArgumentParser()
ap.add_argument("a")
ap.add_argument("b")
ap.add_argument("out")
ap.add_argument("--thr", type=int, default=12)
a = ap.parse_args()
A = np.asarray(Image.open(a.a).convert("RGB")).astype(np.int16)
B = np.asarray(Image.open(a.b).convert("RGB")).astype(np.int16)
d = np.abs(A - B).max(axis=2)
m = d > a.thr
h, w = m.shape
print(f"[diff] {a.a} vs {a.b}: {w}x{h}; max diff {int(d.max())}; pixels over {a.thr}: {int(m.sum())} ({100.0 * m.mean():.3f} %); "
      f"any diff: {int((d > 0).sum())} ({100.0 * (d > 0).mean():.3f} %)")
gx, gy = 8, 5
rows = []
for j in range(gy):
    row = []
    for i in range(gx):
        cell = m[j * h // gy:(j + 1) * h // gy, i * w // gx:(i + 1) * w // gx]
        row.append(f"{100.0 * cell.mean():5.1f}")
    rows.append(" ".join(row))
print("[diff] % of each cell over the threshold (8 across, 5 down):")
for r in rows:
    print("[diff]   " + r)
if m.any():
    ys, xs = np.where(m)
    print(f"[diff] bounding box of the differences: x {xs.min()}..{xs.max()}, y {ys.min()}..{ys.max()}")
grey = (A.mean(axis=2, keepdims=True) * 0.45 + 60).repeat(3, axis=2)
grey[m] = (255, 30, 30)
Image.fromarray(grey.clip(0, 255).astype(np.uint8)).save(a.out)
print("[diff] wrote", a.out)
