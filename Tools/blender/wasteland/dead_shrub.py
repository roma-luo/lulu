"""plant_dead_shrub: a leafless shrub (chapter 1; the seed pods of the optional gully hang on one).
With --ball it is a tumbleweed instead: the same twigs wound into a rough ball.

    bash Tools/cli/blender.sh --python Tools/blender/wasteland/dead_shrub.py -- --out Assets/Art/Generated/plant/plant_dead_shrub_v1.fbx
    bash Tools/cli/blender.sh --python Tools/blender/wasteland/dead_shrub.py -- --ball --out Assets/Art/Generated/prop/prop_tumbleweed_v1.fbx

Shrub: about 1.1 m across and 0.9 m tall, a little shorter than Lulu (1.1 m). A few stems from one foot, each
forking twice; the twigs are three-sided and taper to nothing. Tumbleweed: a ball 0.7 m across (the greybox ball
it replaces), made of arcs of twig, so the sky shows through it; its pivot is its CENTRE, because it rolls.
Vertex colour only: dark dust at the root, dry straw at the tips. Double-sided is not needed (closed twigs).

--seed N gives another one.
"""
import math
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
from mathutils import Matrix, Vector
import lulu_bl as lb


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


def twig(bm, layer, pts, r0, r1, c0, c1, sides=3):
    """A tapering tube through `pts`."""
    rows = []
    for k, p in enumerate(pts):
        t = k / (len(pts) - 1)
        d = (pts[min(k + 1, len(pts) - 1)] - pts[max(k - 1, 0)]).normalized()
        a = d.orthogonal().normalized()
        b = d.cross(a)
        r = r0 + (r1 - r0) * t
        rows.append(([bm.verts.new(p + (a * math.cos(i / sides * math.tau) + b * math.sin(i / sides * math.tau)) * r) for i in range(sides)], t))
    for k in range(len(pts) - 1):
        (lo, t0), (hi, t1) = rows[k], rows[k + 1]
        for i in range(sides):
            n = (i + 1) % sides
            f = bm.faces.new((lo[i], lo[n], hi[n], hi[i]))
            for loop in f.loops:
                loop[layer] = mix(c0, c1, t0 if loop.vert in lo else t1)


def branch(bm, layer, rnd, start, direction, length, radius, depth, c0, c1, t0=0.0):
    """One crooked stick, then two or three smaller ones from its end."""
    pts = [start]
    d = direction.normalized()
    for k in range(3):
        d = (d + Vector((rnd.uniform(-0.3, 0.3), rnd.uniform(-0.3, 0.3), rnd.uniform(-0.05, 0.25)))).normalized()
        pts.append(pts[-1] + d * (length / 3))
    t1 = t0 + (1 - t0) * 0.45
    twig(bm, layer, pts, radius, radius * 0.55, mix(c0, c1, t0), mix(c0, c1, t1))
    if depth == 0:
        return
    for _ in range(rnd.choice([2, 2, 3])):
        spread = Vector((rnd.uniform(-0.9, 0.9), rnd.uniform(-0.9, 0.9), rnd.uniform(0.1, 0.8)))
        branch(bm, layer, rnd, pts[-1], d + spread, length * rnd.uniform(0.55, 0.75), radius * 0.55, depth - 1, c0, c1, t1)


def main():
    def extra(ap):
        ap.add_argument("--seed", type=int, default=1)
        ap.add_argument("--ball", action="store_true")
    args = lb.args(extra)
    lb.reset()
    rnd = random.Random(args.seed)
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    root, straw = lb.col_bmesh("dust_dark"), lb.col_bmesh("dry_grass")

    if args.ball:
        # arcs of twig on a sphere, each a part of a great circle tilted its own way, a little off the round
        radius = 0.35
        for i in range(26):
            tilt = Matrix.Rotation(rnd.uniform(0, math.pi), 4, "X") @ Matrix.Rotation(rnd.uniform(0, math.pi), 4, "Y")
            a0, span = rnd.uniform(0, math.tau), rnd.uniform(1.6, 4.2)
            rr = radius * rnd.uniform(0.72, 1.0)
            pts = [tilt @ Vector((math.cos(a0 + span * k / 9) * rr, math.sin(a0 + span * k / 9) * rr, rnd.uniform(-0.02, 0.02))) for k in range(10)]
            twig(bm, layer, pts, 0.008, 0.004, mix(root, straw, rnd.uniform(0.2, 0.6)), mix(root, straw, rnd.uniform(0.6, 1.0)))
        name = "prop_tumbleweed"
    else:
        for i in range(rnd.randint(4, 6)):
            yaw = i * 2.4 + rnd.uniform(-0.4, 0.4)
            out = Vector((math.cos(yaw) * 0.55, math.sin(yaw) * 0.55, 1.0))
            branch(bm, layer, rnd, Vector((math.cos(yaw) * 0.03, math.sin(yaw) * 0.03, -0.03)), out, rnd.uniform(0.4, 0.55), 0.022, 2, root, straw)
        name = "plant_dead_shrub"

    ob = lb.new_object(name, bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=False)
    lb.export(args.out)


if __name__ == "__main__":
    main()
