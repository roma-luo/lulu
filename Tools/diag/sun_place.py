"""One-off: help place HERO_SUN patches (scene_layers.py, sixteenth step).

    python Tools/diag/sun_place.py <scene.json> <shot> [px,py ...]

For each pixel (of a 1280x720 picture of that camera) prints the point on the water plane (z = 0) it looks at, and
whether the sun reaches it (every leaf but the pads as a disc of 0.8 x its radius, projected along the sun), naming the
leaves in the way. Without pixels, lists the leaves whose navel is in the frame (screen position, layer, height, and
whether the sun reaches the navel's own spot past higher leaves).
"""
import json
import math
import sys

import numpy as np

SHRINK = 0.8
L = np.array((-0.18, 0.86, 0.9))
L = L / np.linalg.norm(L)


def cx(y):
    return 5.5 * math.sin(y / 15.0) + 1.4 * math.sin(y / 6.5 + 1.0)


SHOTS = {
    "low": ((cx(30), 30.0, 0.9), (cx(43), 43.0, 2.2)),
    "close": ((cx(62), 62.0, 1.2), (cx(65) - 7.0, 66.0, 1.6)),
}
scene = json.load(open(sys.argv[1]))
pos, tgt = (np.array(v) for v in SHOTS[sys.argv[2]])
f = tgt - pos
f /= np.linalg.norm(f)
r = np.cross(f, (0, 0, 1.0))
r /= np.linalg.norm(r)
u = np.cross(r, f)
t = math.tan(math.radians(22.0))
W, H = 1280, 720
leaves = [(np.array(a), lr, np.array(n), bn) for a, lr, n, bn in scene["leaves"] if bn != "pads"]


def blockers(p, skip_below=None):
    """Leaves whose disc the ray from p towards the sun crosses (above p)."""
    out = []
    for c, lr, n, bn in leaves:
        den = n @ L
        if abs(den) < 1e-6:
            continue
        s = ((c - p) @ n) / den
        if s <= 0.05:
            continue
        q = p + s * L
        if np.linalg.norm(q - c) <= lr * SHRINK:
            out.append((bn, round(float(c[2]), 1), round(lr, 1)))
    return out


def screen(p):
    d = p - pos
    z = d @ f
    if z <= 0:
        return None
    x = (d @ r) / (z * t * W / H)
    y = (d @ u) / (z * t)
    return (W * (0.5 + x / 2), H * (0.5 - y / 2), z)


if len(sys.argv) > 3:
    for a in sys.argv[3:]:
        px, py = (float(v) for v in a.split(","))
        d = f + r * ((px / W - 0.5) * 2 * t * W / H) + u * ((0.5 - py / H) * 2 * t)
        if d[2] >= 0:
            print(a, "above the horizon")
            continue
        p = pos + d * (-pos[2] / d[2])
        b = blockers(p)
        print(f"{a:>10}  ground ({p[0]:6.2f}, {p[1]:6.2f})  dist {np.linalg.norm(p - pos):5.1f} m  "
              f"{'SUN' if not b else 'shade: ' + ', '.join(f'{x[0]} z{x[1]} r{x[2]}' for x in b[:3])}")
else:
    for c, lr, n, bn in leaves:
        s = screen(c)
        if s and -100 < s[0] < W + 100 and -100 < s[1] < H + 100 and s[2] < 25:
            b = blockers(c + n * 0.05)
            print(f"{bn:12} navel ({c[0]:6.2f},{c[1]:6.2f},{c[2]:4.1f}) r{lr:3.1f}  screen ({s[0]:5.0f},{s[1]:5.0f}) "
                  f"{s[2]:4.1f} m  {'open to sun' if not b else 'under ' + str(len(b))}")
