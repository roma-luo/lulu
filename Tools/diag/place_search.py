"""One-off helper for placing lotus heads: where can a head go so it cuts no leaf and no leaf stands in front of it?

    python Tools/diag/place_search.py <out>_scene.json <tag or x,y,z,size> [--cam x,y,z] [--max 3.0] [--kind F]

Uses the same rough test as scene_layers.py --label-heads (a head is a ball, a leaf a flat disc). For a head tag
(F7, B1 ...) it tries moves dx, dy, dz on a 0.25 m grid within --max metres and lists the smallest ones that cut no
leaf (and, with --cam, have no leaf disc across the line from the camera to the head's middle). For x,y,z,size it
checks one spot (a hand-placed flower: base at x,y,z, `size` metres wide).
"""
import argparse
import itertools
import json
import math

ap = argparse.ArgumentParser()
ap.add_argument("scene")
ap.add_argument("what")
ap.add_argument("--cam", default="")
ap.add_argument("--max", type=float, default=3.0)
ap.add_argument("--kind", default="F", help="for x,y,z,size: F flower (0.576 tall per unit), B bud (1.06), S seed (0.73)")
ap.add_argument("--cams", default="", help="extra cameras, ';'-separated x,y,z, all must see it clear")
ap.add_argument("--show", type=int, default=12)
a = ap.parse_args()
data = json.load(open(a.scene))
leaves = data["leaves"]


def sub(p, q):
    return [p[0] - q[0], p[1] - q[1], p[2] - q[2]]


def dot(p, q):
    return p[0] * q[0] + p[1] * q[1] + p[2] * q[2]


def norm(p):
    return math.sqrt(dot(p, p))


def cuts(c, rad):
    worst, which = 0.0, None
    for at, lr, n, bn in leaves:
        v = sub(c, at)
        d = dot(v, n)
        if abs(d) >= rad:
            continue
        inplane = norm([v[i] - n[i] * d for i in range(3)])
        if inplane > lr + math.sqrt(max(0.0, rad * rad - d * d)) * 0.7:
            continue
        dep = 1.0 - abs(d) / rad
        if dep > worst:
            worst, which = dep, (bn, [round(x, 1) for x in at], round(lr, 1))
    return worst, which


def blocked(cam, c, rad):
    """A leaf disc that crosses the line from the camera to the head's middle (more than a ball radius from it)."""
    ray = sub(c, cam)
    L = norm(ray)
    u = [x / L for x in ray]
    for at, lr, n, bn in leaves:
        den = dot(u, n)
        if abs(den) < 1e-4:
            continue
        t = dot(sub(at, cam), n) / den
        if t <= 0.5 or t >= L - rad:
            continue
        p = [cam[i] + u[i] * t for i in range(3)]
        if norm(sub(p, at)) < lr * 0.85:
            return bn, [round(x, 1) for x in at]
    return None


height_per = {"F": 0.576, "B": 1.06, "S": 0.73}
width_per = {"F": 1.0, "B": 0.85, "S": 0.91}
if "," in a.what:
    x, y, z, size = (float(v) for v in a.what.split(","))
    kind = a.kind
    base, up, s = [x, y, z], [0, 0, 1], size
    h, w = height_per[kind], width_per[kind]
else:
    head = next(hh for hh in data["heads"] if hh[0] == a.what)
    _, _, base, up, s, h, w = head
cams = [[float(v) for v in c.split(",")] for c in ([a.cam] if a.cam else []) + ([c for c in a.cams.split(";") if c] if a.cams else [])]


def test(off):
    b = [base[i] + off[i] for i in range(3)]
    c = [b[i] + up[i] * h * s * 0.5 for i in range(3)]
    rad = 0.5 * s * max(h, w)
    dep, which = cuts(c, rad)
    blk = [blocked(cam, c, rad) for cam in cams]
    return dep, which, blk


dep, which, blk = test([0, 0, 0])
print(f"[place] as it is: cuts {dep:.2f} {which or ''}; in front: {blk}")
steps = [i * 0.25 for i in range(-int(a.max / 0.25), int(a.max / 0.25) + 1)]
found = []
for off in itertools.product(steps, steps, steps):
    if norm(list(off)) > a.max:
        continue
    dep, which, blk = test(list(off))
    if dep < 0.08 and not any(blk):
        found.append((norm(list(off)), off))
found.sort()
for dist, off in found[:a.show]:
    print(f"[place]   move ({off[0]:+.2f}, {off[1]:+.2f}, {off[2]:+.2f})  {dist:.2f} m")
print(f"[place] {len(found)} clear moves within {a.max} m")
