"""plant_vine: a climbing vine against a wall (chapter 2: the library the plants have taken back).

    bash Tools/cli/blender.sh --python Tools/blender/library/vine.py -- --out Assets/Art/Generated/plant/plant_vine_v1.fbx

About 1.8 m wide and 6 m tall (the height of a bay of shelving). Two or three stems wander up from the foot and
fork; broad leaves, each one a single folded plane, hang off them in loose clumps: big shapes, no veins (STYLE.md).
Vertex colour only: young yellow-green at the tips and the top where the light from the dome reaches, deeper green
low down. The pivot is the foot of the vine, on the floor, against the wall; the wall is behind it (+Y here,
Unity's -Z) and the leaves face the room. Double-sided.

--seed N gives another plant, so a wall of them does not repeat.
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


def stem_path(rnd, x0, height, wander):
    """Points up the wall: a slow sideways wander, a little off the wall."""
    pts = []
    steps = 14
    phase = rnd.uniform(0, math.tau)
    for k in range(steps + 1):
        t = k / steps
        x = x0 + wander * math.sin(t * rnd.uniform(2.6, 3.4) + phase) * (0.3 + 0.7 * t)
        y = -0.04 - 0.05 * math.sin(t * 5.0 + phase)          # in front of the wall (-Y is the front)
        pts.append(Vector((x, y, t * height)))
    return pts


def tube(bm, layer, pts, r0, r1, c0, c1, sides=4):
    rows = []
    for k, p in enumerate(pts):
        t = k / (len(pts) - 1)
        r = r0 + (r1 - r0) * t
        rows.append([bm.verts.new((p.x + math.cos(i / sides * math.tau) * r, p.y + math.sin(i / sides * math.tau) * r, p.z)) for i in range(sides)])
    for k in range(len(pts) - 1):
        for i in range(sides):
            n = (i + 1) % sides
            f = bm.faces.new((rows[k][i], rows[k][n], rows[k + 1][n], rows[k + 1][i]))
            for loop in f.loops:
                t = (k + (1 if loop.vert in rows[k + 1] else 0)) / (len(pts) - 1)
                loop[layer] = mix(c0, c1, t)


def leaf(bm, layer, at, size, yaw, droop, base, tip):
    """A broad pointed leaf folded along its midrib: two planes, six vertices. It hangs with its tip down and out."""
    w, l = size * 0.5, size
    fold = size * 0.12
    # local: the stalk end at the origin, the tip along -Z (hanging), the fold towards -Y (the room)
    outline = [Vector((0, 0, 0)), Vector((-w, 0, -l * 0.35)), Vector((-w * 0.55, 0, -l * 0.8)),
               Vector((0, -fold * 0.3, -l)), Vector((w * 0.55, 0, -l * 0.8)), Vector((w, 0, -l * 0.35))]
    mid = Vector((0, -fold, -l * 0.45))
    m = Matrix.Translation(at) @ Matrix.Rotation(yaw, 4, "Z") @ Matrix.Rotation(droop, 4, "X")
    vs = [bm.verts.new(m @ p) for p in outline]
    vm = bm.verts.new(m @ mid)
    for i in range(len(vs)):
        f = bm.faces.new((vm, vs[i], vs[(i + 1) % len(vs)]))
        for loop in f.loops:
            # lighter towards the tip, where the light catches
            idx = vs.index(loop.vert) if loop.vert in vs else -1
            t = {0: 0.0, 1: 0.35, 5: 0.35, 2: 0.8, 4: 0.8, 3: 1.0, -1: 0.45}[idx]
            loop[layer] = mix(base, tip, t)


def main():
    args = lb.args(lambda ap: ap.add_argument("--seed", type=int, default=1))
    lb.reset()
    rnd = random.Random(args.seed)
    height = 6.0
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    stem_lo, stem_hi = lb.col_bmesh("stem"), lb.col_bmesh("vine")
    dark, midc, light = lb.col_bmesh("lotus_dark"), lb.col_bmesh("vine"), lb.col_bmesh("young_green")

    stems = []
    for s in range(rnd.choice([2, 3])):
        h = height * rnd.uniform(0.7, 1.0)
        stems.append(stem_path(rnd, rnd.uniform(-0.45, 0.45), h, rnd.uniform(0.25, 0.5)))
    # one fork off the tallest stem, leaning out to the side
    tall = max(stems, key=lambda p: p[-1].z)
    k0 = len(tall) // 2
    side = rnd.choice([-1, 1])
    fork = [tall[k0] + Vector((side * 0.5 * (i / 6) ** 0.8, -0.02 * i, 0.28 * i)) for i in range(7)]
    stems.append(fork)

    for pts in stems:
        tube(bm, layer, pts, 0.035, 0.012, stem_lo, stem_hi)
        # leaves in loose clumps along the stem, thicker towards the top, none on the first half metre
        for k in range(1, len(pts)):
            p = pts[k]
            if p.z < 0.5:
                continue
            for _ in range(rnd.choice([1, 2, 2, 3])):
                at = p + Vector((rnd.uniform(-0.28, 0.28), rnd.uniform(-0.10, -0.02), rnd.uniform(-0.15, 0.15)))
                up = min(1.0, at.z / height)
                base = mix(dark, midc, min(1.0, up * 1.2 + rnd.uniform(-0.15, 0.15)))
                tip = mix(midc, light, min(1.0, max(0.0, up + rnd.uniform(-0.2, 0.3))))
                leaf(bm, layer, at, rnd.uniform(0.28, 0.5), rnd.uniform(-0.9, 0.9), rnd.uniform(0.25, 0.9), base, tip)

    ob = lb.new_object("plant_vine", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=False)
    ob.data.materials[0].use_backface_culling = False
    # the pivot: on the floor, mid-width, at the wall (the back of the model), not the middle of its depth
    lo = min(v.co.z for v in ob.data.vertices)
    back = max(v.co.y for v in ob.data.vertices)
    for v in ob.data.vertices:
        v.co -= Vector((0, back, lo))
    lb.export(args.out)


if __name__ == "__main__":
    main()
