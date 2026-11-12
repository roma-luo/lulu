"""The river as a composed scene, built in Blender (Roma, 2026-11-12: "你要通过 Blender 来做场景 … 我喜欢的是这种很有
层次感的", targets Docs/art/reference/target_river2_1_layers.jpg and target_river2_4_palette.jpg; of the game's
river: "岸边都是圆形的问题"; and of the first version of this scene: "任何细节都没有").

    bash Tools/cli/blender.sh --background --python Tools/blender/river/scene_layers.py -- --out Logs/previews/river_layers --blend ../blender_river/river_layers.blend

This is the picture before it is the game: a 120 m reach of the stream, rendered from the boat's camera, to be
agreed on first and brought into Unity after.

The composition (unchanged from the first version):
  * There is no bank. The plants stand in the water, and what closes the stream in is leaves, layer behind layer:
    pads on the water -> low leaves (deep blue-green) -> middle (green, mint) -> tall, the light through them
    (yellow-green) -> a far wall of very big leaves going blue -> upright strokes of colour behind that.
  * The leaves beside the stream turn their faces to it.

The detail (second version: the first was flat discs and nothing else):
  * a leaf: veins fanning from the navel, forking towards the rim; a pale navel and a pale rim; the colour broken
    into brush patches and radial streaks; the rim in waves, on some leaves folded up along one side; the
    underside going to rust;
  * among them: old leaves gone rust and hanging like shut umbrellas; seed heads; flowers of three rings of petals,
    pale at the heart and deep at the tips, and buds; reeds and cattails in clumps at the water;
  * on the water: pads with a notch; drifts of duckweed; fallen petals; a ring where a stem stands in it; the
    surface broken by slow ripples; small fish in schools, each school its own way;
  * behind: upright strokes in deep blue-green, blue and violet, pale ones between them; shafts of light;
  * in the air: balls with a thread and a weight; points of light;
  * the game's own boat, oars, Lulu and dog.
"""
import argparse
import math
import os
import random
import sys

import bmesh
import bpy
from mathutils import Matrix, Vector

ap = argparse.ArgumentParser()
ap.add_argument("--out", required=True, help="PNG path without extension; _boat, _low and _side are added")
ap.add_argument("--blend", default="", help="where to save the scene (optional)")
ap.add_argument("--seed", type=int, default=7)
ap.add_argument("--size", type=int, default=2560)
ap.add_argument("--brush", type=int, default=3, help="Kuwahara size; 0 = none")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
rnd = random.Random(args.seed)
R = rnd.uniform
REPO = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))


def lin(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def C(r, g, b):
    return (lin(r), lin(g), lin(b), 1.0)


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


WHITE, BLACK = C(1, 1, 1), C(0, 0, 0)

# ---------------------------------------------------------------- the palette (as seen on screen)
PAD = [C(0.74, 0.86, 0.42), C(0.58, 0.80, 0.50), C(0.86, 0.88, 0.50), C(0.46, 0.76, 0.62)]
LOW = [C(0.08, 0.44, 0.46), C(0.12, 0.52, 0.50), C(0.06, 0.36, 0.42), C(0.10, 0.48, 0.38)]
MID = [C(0.20, 0.66, 0.54), C(0.30, 0.76, 0.62), C(0.34, 0.72, 0.38), C(0.16, 0.60, 0.60)]
TALL = [C(0.66, 0.86, 0.30), C(0.80, 0.90, 0.36), C(0.48, 0.84, 0.44), C(0.56, 0.88, 0.62)]
# (the far wall is where the light is: it was deep blue, a dark lid behind everything. In the light reference the
# furthest things are the palest and warmest, and the darks are in front.)
FAR = [C(0.52, 0.80, 0.42), C(0.66, 0.86, 0.46), C(0.44, 0.78, 0.56), C(0.74, 0.88, 0.52)]
NEAR = [C(0.04, 0.40, 0.34), C(0.08, 0.44, 0.26), C(0.03, 0.34, 0.36)]      # deep, but green: a step darker they went to a muddy olive-black in the shade
OLD = [C(0.78, 0.46, 0.20), C(0.66, 0.36, 0.16), C(0.84, 0.60, 0.26)]
RUST = C(0.74, 0.44, 0.20)
STEM = [C(0.58, 0.64, 0.24), C(0.32, 0.54, 0.32), C(0.22, 0.42, 0.40), C(0.70, 0.58, 0.24), C(0.50, 0.36, 0.20)]
# (heart, tips): cream going to blush as in LULU-river.jpg; white going to rose; pale pink going to deep rose; and
# the dark one for the buds that stand in front of the light
PETAL = [(C(1.0, 0.96, 0.84), C(1.0, 0.70, 0.62)), (C(1.0, 0.97, 0.94), C(0.98, 0.52, 0.64)), (C(1.0, 0.86, 0.86), C(0.90, 0.26, 0.42)), (C(0.80, 0.30, 0.40), C(0.48, 0.08, 0.20))]
BALL = [C(0.38, 0.50, 0.90), C(0.56, 0.44, 0.88), C(0.30, 0.66, 0.82), C(0.80, 0.66, 0.92)]
REED = [C(0.62, 0.78, 0.28), C(0.36, 0.64, 0.36), C(0.18, 0.48, 0.44), C(0.78, 0.80, 0.36)]
STROKE = [C(0.06, 0.26, 0.34), C(0.10, 0.22, 0.42), C(0.22, 0.24, 0.52), C(0.08, 0.34, 0.36), C(0.56, 0.80, 0.80), C(0.80, 0.90, 0.84), C(0.90, 0.78, 0.86)]


def centre_x(y):
    # (it winds more, and tighter: the stream closes on itself within thirty metres; Roma, 2026-11-12: "应该更紧凑")
    return 5.5 * math.sin(y / 15.0) + 1.4 * math.sin(y / 6.5 + 1.0)


HALF = 2.7          # half the open water of the stream (was 4.4)

EARTH = [C(0.72, 0.52, 0.34), C(0.62, 0.42, 0.30), C(0.80, 0.62, 0.40)]
MUD = C(0.46, 0.34, 0.26)
MOSS = [C(0.40, 0.58, 0.30), C(0.54, 0.66, 0.32), C(0.26, 0.46, 0.32), C(0.64, 0.70, 0.36)]
STONE = [C(0.76, 0.74, 0.82), C(0.66, 0.68, 0.76), C(0.82, 0.80, 0.78)]


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def wobble(x, y):
    """A cheap slow noise, -1..1."""
    return (math.sin(x * 0.83 + y * 0.31) + math.sin(x * 0.37 - y * 0.71 + 1.3) + math.sin(x * 1.9 + y * 1.3 + 4.0) * 0.5) / 2.5


def shore(y, side):
    """How far from the middle of the stream the land begins on one side: never straight, with small coves."""
    s = 1.7 if side > 0 else 0.0
    cove = max(0.0, math.sin(y / 11.0 + s * 2.0)) ** 6 * 3.2
    return HALF + 0.8 * math.sin(y / 4.3 + s) + 0.45 * math.sin(y / 1.9 + s * 3.0) + cove


def ground_z(x, y):
    """The land (Roma, 2026-11-12: with no ground at all "也是不对的，应该有点泥土，就让它变得更有层次感"; targets
    LULU-river.jpg, target_river_5_bank.png, river/3.jpg). Low, never a mound: wet mud shelving out of the water,
    then a step up to a flat of earth and moss, then another, each with its own ragged edge."""
    side = 1 if x >= centre_x(y) else -1
    d = abs(x - centre_x(y)) - shore(y, side)
    if d < -0.2:
        return -0.5
    w = wobble(x, y)
    z = -0.5 + 0.62 * smooth(-0.2, 0.9 + 0.4 * w, d)                    # the mud shelf: out of the water to a hand's height
    z += 0.30 * smooth(1.6 + w * 0.7, 2.1 + w * 0.7, d)                  # first step
    z += 0.34 * smooth(4.4 + w * 1.2, 5.0 + w * 1.2, d)                  # second
    z += 0.05 * w + 0.015 * max(0.0, d)
    return z


def ground_colour(x, y, z):
    side = 1 if x >= centre_x(y) else -1
    d = abs(x - centre_x(y)) - shore(y, side)
    w = wobble(x * 1.7 + 9.0, y * 1.7)
    if z < 0.03:
        return MUD
    if z < 0.16 + 0.05 * w:
        return mix(MUD, EARTH[1], 0.5)
    if d < 1.5 + 0.8 * w:
        return EARTH[0] if w > 0 else EARTH[2]
    if w < -0.45:
        return EARTH[1]                                                   # bare earth shows through, here and there
    g = MOSS[0] if w < 0.1 else MOSS[1] if w < 0.5 else MOSS[3]
    return mix(g, MOSS[2], smooth(6.0, 14.0, d))


# ---------------------------------------------------------------- builders (each kind into one bmesh)
class Batch:
    def __init__(self, name):
        self.name = name
        self.bm = bmesh.new()
        self.col = self.bm.loops.layers.color.new("Col")
        self.uv = self.bm.loops.layers.uv.new("UVMap")

    def face(self, verts, cols, uvs=None):
        try:
            f = self.bm.faces.new(verts)
        except ValueError:
            return
        for k, loop in enumerate(f.loops):
            loop[self.col] = cols[k]
            if uvs:
                loop[self.uv].uv = uvs[k]

    def finish(self, material, smooth=True):
        me = bpy.data.meshes.new(self.name)
        self.bm.normal_update()
        self.bm.to_mesh(me)
        self.bm.free()
        ob = bpy.data.objects.new(self.name, me)
        bpy.context.scene.collection.objects.link(ob)
        for p in me.polygons:
            p.use_smooth = smooth
        me.materials.append(material)
        return ob


def leaf(batch, at, radius, colour, tilt=0.0, heading=0.0, cup=0.10, wave=0.03, notch=False, fold=0.0, droop=0.0):
    """A lotus leaf. `at` is its navel. It is tipped by `tilt` so that its upper face turns towards `heading`.
    UV: u = the way round (0..1), v = navel to rim (0..1): the material draws the veins from them.
    notch: a pad's V-shaped cut. fold: how far one side of the rim is folded up. droop: an old leaf, hanging."""
    seg, rings = 40, 6
    ph, ph2, ph3 = R(0, 6.28), R(0, 6.28), R(0, 6.28)
    fold_at = R(0, 6.28)
    rot = Matrix.Rotation(heading, 4, "Z") @ Matrix.Rotation(tilt, 4, "Y")
    dark, light = mix(colour, BLACK, 0.16), mix(colour, C(1, 1, 0.8), 0.12)
    centre = batch.bm.verts.new(Vector(at) + rot @ Vector((0, 0, -cup * radius * 0.5)))
    prev, prev_c = None, None
    for k in range(1, rings + 1):
        rho = k / rings
        row, row_c = [], []
        for i in range(seg):
            a = i / seg * math.tau
            r = radius * rho * (1 + 0.05 * math.sin(3 * a + ph) + 0.03 * math.sin(5 * a + ph2) + 0.012 * rho * math.sin(17 * a + ph3))
            z = cup * radius * (rho * rho - 0.5) + wave * radius * rho ** 3 * (math.sin(4 * a + ph) + 0.5 * math.sin(9 * a + ph2))
            # one side of the rim folded up and over
            near = max(0.0, math.cos(a - fold_at)) ** 3
            lift = fold * radius * near * max(0.0, rho - 0.55) ** 1.5 * 2.6
            z += lift
            r -= lift * 0.55
            # an old leaf hangs from its navel like a shut umbrella
            z -= droop * radius * rho ** 1.6
            r *= 1.0 - droop * 0.45 * rho
            row.append(batch.bm.verts.new(Vector(at) + rot @ Vector((math.cos(a) * r, math.sin(a) * r, z))))
            row_c.append(mix(dark, light, 0.2 + 0.8 * rho * (0.6 + 0.4 * math.sin(a + ph))))
        for i in range(seg):
            if notch and i == 0:
                continue
            j = (i + 1) % seg
            u0, u1 = i / seg, (i + 1) / seg
            if prev is None:
                batch.face([centre, row[i], row[j]], [dark, row_c[i], row_c[j]], [((u0 + u1) * 0.5, 0.0), (u0, rho), (u1, rho)])
            else:
                rp = (k - 1) / rings
                batch.face([prev[i], row[i], row[j], prev[j]], [prev_c[i], row_c[i], row_c[j], prev_c[j]], [(u0, rp), (u0, rho), (u1, rho), (u1, rp)])
        prev, prev_c = row, row_c


def tube(batch, points, colours, width, sides=5, taper=0.4):
    """A thin tube through the points (a stem, a thread)."""
    n = len(points)
    rings = []
    for k, p in enumerate(points):
        w = width * (1.0 - taper * k / max(1, n - 1))
        rings.append([batch.bm.verts.new(Vector(p) + Vector((math.cos(a) * w, math.sin(a) * w, 0))) for a in [s / sides * math.tau for s in range(sides)]])
    for k in range(n - 1):
        c0, c1 = colours[k], colours[k + 1]
        for i in range(sides):
            j = (i + 1) % sides
            batch.face([rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]], [c0, c0, c1, c1])


def stem(batch, foot, top, colour, width=0.05):
    """From under the water to under the leaf: leaning, bowed, dark and wet at the foot, paler towards the leaf."""
    foot, top = Vector(foot), Vector(top)
    # one long bow and a smaller one against it: an S, never a stick
    bow = Vector((R(-1, 1), R(-1, 1), 0)) * (top - foot).length * 0.09
    bow2 = Vector((R(-1, 1), R(-1, 1), 0)) * (top - foot).length * 0.035
    n = 12
    pts = [foot.lerp(top, k / n) + bow * math.sin(k / n * math.pi) + bow2 * math.sin(k / n * math.tau) for k in range(n + 1)]
    cols = [mix(mix(colour, BLACK, 0.45), mix(colour, C(1, 1, 0.7), 0.15), min(1.0, k / n * 1.4)) for k in range(n + 1)]
    tube(batch, pts, cols, width)
    return pts


def standing_leaf(leaves, x, y, height, radius, tones, lean=0.5, tilt=0.35, stem_w=0.05, old=0.0):
    off = Vector((R(-1, 1), R(-1, 1), 0)) * lean * height * 0.25
    top = Vector((x, y, height)) + off
    # the boat's lane stays open: a leaf below the roof's height does not hang into the middle of the stream
    # (with the stream narrowed, leaves stood across it and the boat's camera looked into the back of one)
    if height < 3.4:
        cxt = centre_x(top.y)
        need = radius * 0.9 + 1.9
        if abs(top.x - cxt) < need:
            push = (need - abs(top.x - cxt)) * (1 if x >= centre_x(y) else -1)
            top.x += push
            x += push
    to_stream = math.atan2(-6.0, centre_x(y) - x) + R(-0.7, 0.7)
    gz = ground_z(x, y)
    if rnd.random() < old:
        # an old leaf: rust, shut, hanging
        leaf(old_leaves, top, radius * R(0.5, 0.8), rnd.choice(OLD), tilt=R(0.1, 0.5), heading=to_stream, cup=0.0, wave=0.07, droop=R(0.7, 1.3))
        stem(stems, (x, y, gz - 0.3), top, STEM[4], width=stem_w * 0.8)
    else:
        leaf(leaves, top, radius, rnd.choice(tones), tilt=tilt * R(0.5, 1.2), heading=to_stream, cup=R(0.06, 0.16), wave=R(0.02, 0.06), fold=R(0.2, 0.6) if rnd.random() < 0.3 else 0.0)
        stem(stems, (x, y, gz - 0.3), top + Vector((0, 0, -0.04)), rnd.choice(STEM[:4]), width=stem_w * (0.7 + radius * 0.25))
        # from the taller leaves a vine hangs, and ends in a curl
        if height > 3.4 and rnd.random() < 0.22:
            vine(top + Vector((R(-1, 1), R(-1, 1), 0)) * radius * 0.6, R(1.0, min(3.2, height - 1.0)))
    if gz < 0.0 and rnd.random() < 0.5:
        ring(x, y, R(0.18, 0.5))


def vine(start, drop):
    """A thin vine hanging from under a leaf: it sways out as it falls and ends in a small curl."""
    start = Vector(start)
    sway = Vector((R(-1, 1), R(-1, 1), 0)).normalized() * drop * R(0.08, 0.25)
    pts = [start + sway * math.sin(k / 10 * math.pi * 0.9) + Vector((0, 0, -drop * k / 10)) for k in range(11)]
    end, turn = pts[-1], R(0.12, 0.22)
    for k in range(1, 9):                                    # the curl
        a = k / 8 * math.pi * 1.7
        pts.append(end + sway.normalized() * math.sin(a) * turn * (1 - k / 12) + Vector((0, 0, -(1 - math.cos(a)) * turn * (1 - k / 12))))
    c = rnd.choice(STEM[:3])
    tube(stems, pts, [mix(c, BLACK, 0.2)] * len(pts), 0.016, sides=4, taper=0.6)
    for k in (3, 5, 7, 9):                                   # small leaves along it
        if rnd.random() < 0.7:
            leaf(details, pts[k] + Vector((R(-0.08, 0.08), R(-0.08, 0.08), 0)), R(0.07, 0.13), rnd.choice(MID + TALL), tilt=R(0.4, 1.2), heading=R(0, 6.28), cup=0.2, wave=0.0)


def fern(x, y, tall):
    """A fern not yet open: a stalk that ends rolled up in a spiral (LULU-river.jpg)."""
    gz = ground_z(x, y)
    lean = Vector((R(-1, 1), R(-1, 1), 0)).normalized()
    pts = [Vector((x, y, gz - 0.05)) + Vector((0, 0, tall * k / 6)) + lean * tall * 0.12 * (k / 6) ** 2 for k in range(7)]
    centre = pts[-1] + lean * tall * 0.16
    for k in range(1, 15):
        a = math.pi - k / 14 * math.pi * 2.6
        r = tall * 0.16 * (1 - k / 16)
        pts.append(centre + lean * math.cos(a) * r + Vector((0, 0, math.sin(a) * r)))
    c = rnd.choice(MOSS)
    tube(stems, pts, [mix(mix(c, BLACK, 0.3), c, min(1.0, k / 8)) for k in range(len(pts))], 0.03 + tall * 0.012, sides=5, taper=0.7)


def tuft(x, y, count, tall):
    """Grass on the bank: short blades, each bent its own way."""
    gz = ground_z(x, y)
    for _ in range(count):
        foot = Vector((x + R(-0.22, 0.22), y + R(-0.22, 0.22), gz - 0.03))
        h = tall * R(0.45, 1.0)
        lean = Vector((R(-1, 1), R(-1, 1), 0)) * h * R(0.15, 0.6)
        a = R(0, 6.28)
        side = Vector((math.cos(a), math.sin(a), 0))
        col = rnd.choice(MOSS + REED[:2])
        prev = None
        for k in range(5):
            t = k / 4
            p = foot + Vector((0, 0, h * t)) + lean * t * t
            w = (0.03 + tall * 0.02) * (1 - t) + 0.003
            cur = (details.bm.verts.new(p - side * w), details.bm.verts.new(p + side * w), mix(mix(col, BLACK, 0.35), mix(col, C(1, 1, 0.6), 0.25), t))
            if prev:
                details.face([prev[0], prev[1], cur[1], cur[0]], [prev[2], prev[2], cur[2], cur[2]])
            prev = cur


def stone(x, y, radius):
    """A flat stone at the water's edge: a slab with a level top, pale against the mud (river/3.jpg)."""
    # (worn smooth: a low rounded pebble shape, not a prism. As six-sided slabs they were the blockiest thing in
    # the frame, run bank1)
    gz = max(ground_z(x, y), -0.12)
    n = 18
    h = radius * R(0.28, 0.45)
    a0, squash = R(0, 6.28), R(0.65, 0.9)
    ph = R(0, 6.28)
    c = rnd.choice(STONE)
    shade = mix(c, C(0.30, 0.30, 0.46), 0.5)
    profile = [(1.06, -0.12), (1.0, 0.25), (0.86, 0.68), (0.58, 0.93), (0.25, 1.0)]       # (radius, height) from foot to crown
    rows = []
    for rr, hh in profile:
        row = []
        for i in range(n):
            a = i / n * math.tau
            r = radius * rr * (1 + 0.10 * math.sin(2 * a + ph) + 0.05 * math.sin(3 * a + ph * 2))
            px, py = math.cos(a) * r, math.sin(a) * r * squash
            row.append((stones.bm.verts.new((x + px * math.cos(a0) - py * math.sin(a0), y + px * math.sin(a0) + py * math.cos(a0), gz + h * hh)), mix(shade, mix(c, WHITE, 0.12), max(0.0, hh))))
        rows.append(row)
    for k in range(len(rows) - 1):
        for i in range(n):
            j = (i + 1) % n
            q = [rows[k][i], rows[k][j], rows[k + 1][j], rows[k + 1][i]]
            stones.face([v for v, _ in q], [cc for _, cc in q])
    stones.face([v for v, _ in rows[-1]], [cc for _, cc in rows[-1]])


def petal(batch, base, out, up, length, width, c_in, c_out, opening, cup=0.35, twist=0.0):
    """One lotus petal, as a curved surface (Roma, 2026-11-12: the flowers were "很 blocky … 没有任何的流线型";
    they were four flat quads to a petal). It leaves the heart almost upright, bends outwards along its length
    by `opening` (radians from upright at the tip) and lifts again at the very tip; it is broadest past the
    middle and comes to a point; across, it is hollow like a spoon. Pale at the heart, deep at the tip and
    along the edges."""
    n_along, n_across = 9, 6
    side0 = out.cross(up).normalized()
    p = Vector(base)
    rows = []
    for k in range(n_along + 1):
        t = k / n_along
        # the angle from upright: little at the foot, most of it by two thirds, then the tip turns up again
        a = opening * (0.25 + 0.95 * smooth(0.0, 0.7, t)) - opening * 0.35 * smooth(0.75, 1.0, t)
        tangent = (out * math.sin(a) + up * math.cos(a)).normalized()
        if k > 0:
            p = p + tangent * (length / n_along)
        normal = (out * math.cos(a) - up * math.sin(a)).normalized()         # towards the outside of the flower
        side = (side0 * math.cos(twist * t) + normal * math.sin(twist * t)).normalized()
        # broad and round-shouldered, coming to a soft point only at the very end (a lotus petal is a wide
        # spoon; drawn narrow and evenly tapered the flower was a spiky star, run bank3)
        w = width * (max(0.0, math.sin(math.pi * min(1.0, 0.05 + t * 0.95) ** 0.7)) ** 0.5)
        row = []
        for j in range(n_across + 1):
            s = j / n_across * 2 - 1
            # hollow across: the edges stand towards the heart of the flower
            q = p + side * (s * w * 0.5) - normal * (cup * w * 0.5 * s * s)
            edge = abs(s) ** 2.5
            c = mix(mix(c_in, c_out, smooth(0.15, 0.95, t)), c_out, edge * 0.5)
            row.append((batch.bm.verts.new(q), c))
        rows.append(row)
    for k in range(n_along):
        for j in range(n_across):
            quad = [rows[k][j], rows[k][j + 1], rows[k + 1][j + 1], rows[k + 1][j]]
            batch.face([v for v, _ in quad], [c for _, c in quad])


def flower(x, y, height, size, tone, bud=False):
    """A lotus. Open: four rings of petals, the outer ones laid wide and a little down, each ring inside it more
    upright, the innermost closed round the heart; a yellow heart with a fringe of stamens. A bud: plump at the
    foot, drawn to a point, its petals wrapped round one another. On a tall stem that leans and curves."""
    lean = Vector((R(-1, 1), R(-1, 1), 0)) * height * 0.12
    top = Vector((x, y, height)) + lean
    c_in, c_out = tone
    up = (Vector((0, 0, 1)) + lean.normalized() * 0.25 if lean.length > 0 else Vector((0, 0, 1))).normalized()
    ax = up.orthogonal().normalized()
    ay = up.cross(ax).normalized()
    start = R(0, 6.28)
    if bud:
        for ring_i, (count, opening, scale) in enumerate(((3, 0.34, 1.0), (3, 0.22, 0.92))):
            for i in range(count):
                a = start + (i + ring_i * 0.5) / count * math.tau
                out = ax * math.cos(a) + ay * math.sin(a)
                petal(flowers, top, out, up, size * scale, size * 0.62, mix(c_in, c_out, 0.3), c_out, opening=opening, cup=0.9, twist=0.5)
    else:
        for ring_i, (count, opening, scale) in enumerate(((6, R(1.15, 1.45), 1.0), (6, 0.85, 0.95), (5, 0.52, 0.86), (4, 0.24, 0.72))):
            for i in range(count):
                a = start + (i + ring_i * 0.5) / count * math.tau + R(-0.08, 0.08)
                out = ax * math.cos(a) + ay * math.sin(a)
                petal(flowers, top, out, up, size * scale * R(0.92, 1.08), size * 0.66 * scale, c_in, c_out, opening=opening * R(0.9, 1.1), cup=0.3 + 0.15 * ring_i, twist=R(-0.2, 0.2))
        # the heart, and the stamens round it
        seed_head(top + up * size * 0.02, size * 0.13, C(0.98, 0.84, 0.30), stemless=True)
        for i in range(26):
            a = i / 26 * math.tau
            out = ax * math.cos(a) + ay * math.sin(a)
            foot = top + out * size * 0.12
            tube(details, [foot, foot + (out * 0.5 + up).normalized() * size * R(0.16, 0.24)], [C(0.98, 0.86, 0.36), C(1.0, 0.94, 0.60)], size * 0.012, sides=3, taper=0.0)
        # a petal or two has fallen on the water below
        for _ in range(rnd.randint(0, 3)):
            fallen_petal(x + R(-1.5, 1.5), y + R(-1.5, 1.5), c_out)
    stem(stems, (x, y, ground_z(x, y) - 0.3), top, rnd.choice(STEM[:3]), width=0.03 + size * 0.02)


def seed_head(at, radius, colour=None, stemless=False):
    """The lotus's seed head: a cone with a flat top."""
    colour = colour or C(0.62, 0.74, 0.30)
    at = Vector(at)
    n = 10
    top = [details.bm.verts.new(at + Vector((math.cos(i / n * math.tau) * radius, math.sin(i / n * math.tau) * radius, radius * 0.9))) for i in range(n)]
    foot = [details.bm.verts.new(at + Vector((math.cos(i / n * math.tau) * radius * 0.25, math.sin(i / n * math.tau) * radius * 0.25, 0))) for i in range(n)]
    details.face(top, [mix(colour, WHITE, 0.2)] * n)
    for i in range(n):
        j = (i + 1) % n
        details.face([foot[i], foot[j], top[j], top[i]], [mix(colour, BLACK, 0.3), mix(colour, BLACK, 0.3), colour, colour])
    if not stemless:
        # the seeds: dark dots on the flat top
        for i in range(6):
            a = i / 6 * math.tau
            c = at + Vector((math.cos(a) * radius * 0.55, math.sin(a) * radius * 0.55, radius * 0.905))
            dot = [details.bm.verts.new(c + Vector((math.cos(k / 5 * math.tau), math.sin(k / 5 * math.tau), 0)) * radius * 0.13) for k in range(5)]
            details.face(dot, [C(0.24, 0.30, 0.14)] * 5)


def fallen_petal(x, y, colour):
    a = R(0, 6.28)
    d, s = Vector((math.cos(a), math.sin(a), 0)), Vector((-math.sin(a), math.cos(a), 0))
    c = Vector((x, y, 0.012))
    l, w = R(0.12, 0.26), R(0.05, 0.1)
    vs = [float_bits.bm.verts.new(p) for p in (c - d * l, c - s * w, c + d * l, c + s * w)]
    float_bits.face(vs, [mix(colour, WHITE, 0.5), colour, colour, colour])


def duckweed(x, y, spread, count):
    """A drift of duckweed: tiny leaves lying on the water, thick at the middle of the drift."""
    for _ in range(count):
        a, d = R(0, 6.28), abs(rnd.gauss(0, 0.4)) * spread
        c = Vector((x + math.cos(a) * d, y + math.sin(a) * d * 1.6, 0.008))
        r = R(0.03, 0.075)
        col = mix(rnd.choice(PAD), C(0.30, 0.62, 0.30), R(0, 0.6))
        vs = [float_bits.bm.verts.new(c + Vector((math.cos(k / 6 * math.tau + a), math.sin(k / 6 * math.tau + a), 0)) * r) for k in range(6)]
        float_bits.face(vs, [col] * 6)


def ring(x, y, radius):
    """Where a stem stands in the water the surface makes a ring round it: a thin pale line."""
    n = 24
    w = radius * 0.07 + 0.008
    inner = [rings.bm.verts.new((x + math.cos(i / n * math.tau) * radius, y + math.sin(i / n * math.tau) * radius * 1.0, 0.006)) for i in range(n)]
    outer = [rings.bm.verts.new((x + math.cos(i / n * math.tau) * (radius + w), y + math.sin(i / n * math.tau) * (radius + w), 0.006)) for i in range(n)]
    for i in range(n):
        if i % 6 == 5:
            continue                                   # broken, like a brush line
        j = (i + 1) % n
        rings.face([inner[i], inner[j], outer[j], outer[i]], [C(0.90, 0.98, 0.96)] * 4)


def reeds(x, y, count, tall):
    """A clump of blades standing out of the water, each bent its own way; now and then a cattail."""
    for _ in range(count):
        foot = Vector((x + R(-0.25, 0.25), y + R(-0.25, 0.25), min(ground_z(x, y), 0.0) - 0.3))
        h = tall * R(0.5, 1.0) + 0.3
        lean = Vector((R(-1, 1), R(-1, 1), 0)) * h * R(0.05, 0.3)
        a = R(0, 6.28)
        side = Vector((math.cos(a), math.sin(a), 0))
        col = rnd.choice(REED)
        n = 5
        prev = None
        for k in range(n + 1):
            t = k / n
            p = foot + Vector((0, 0, h * t)) + lean * t * t
            w = 0.035 * (1 - t) + 0.004
            cur = (details.bm.verts.new(p - side * w), details.bm.verts.new(p + side * w), mix(mix(col, BLACK, 0.4), mix(col, C(1, 1, 0.7), 0.2), t))
            if prev:
                details.face([prev[0], prev[1], cur[1], cur[0]], [prev[2], prev[2], cur[2], cur[2]])
            prev = cur
    if rnd.random() < 0.35:
        top = Vector((x + R(-0.2, 0.2), y + R(-0.2, 0.2), tall * R(0.85, 1.1)))
        tube(stems, [Vector((top.x, top.y, -0.3)), top], [C(0.34, 0.50, 0.26)] * 2, 0.012, taper=0.0)
        tube(details, [top + Vector((0, 0, -0.28)), top], [C(0.42, 0.26, 0.16), C(0.52, 0.32, 0.18)], 0.035, sides=6, taper=0.0)


def fish_school(x, y, count, heading, tone):
    """Small fish just under the surface, all one way, strung out along their line."""
    d, s = Vector((math.cos(heading), math.sin(heading), 0)), Vector((-math.sin(heading), math.cos(heading), 0))
    for _ in range(count):
        c = Vector((x, y, 0.004)) + d * R(-1.6, 1.6) + s * R(-0.5, 0.5)
        turn = R(-0.25, 0.25)
        dd = (d * math.cos(turn) + s * math.sin(turn)).normalized()
        ss = Vector((-dd.y, dd.x, 0))
        l, w = R(0.09, 0.16), R(0.022, 0.034)
        body = [c + dd * l, c + ss * w, c - dd * l * 0.7, c - ss * w]
        vs = [fish.bm.verts.new(p) for p in body]
        fish.face(vs, [tone] * 4)
        tail = [c - dd * l * 0.65, c - dd * l * 1.15 + ss * w * 0.9, c - dd * l * 1.15 - ss * w * 0.9]
        fish.face([fish.bm.verts.new(p) for p in tail], [tone] * 3)


def ball(at, radius, colour):
    seg, rows_n = 20, 12
    at = Vector(at)
    rows = []
    for k in range(rows_n + 1):
        phi = k / rows_n * math.pi
        rows.append([balls.bm.verts.new(at + Vector((math.sin(phi) * math.cos(i / seg * math.tau), math.sin(phi) * math.sin(i / seg * math.tau), math.cos(phi))) * radius) for i in range(seg)])
    hi, lo = mix(colour, WHITE, 0.35), mix(colour, C(0.08, 0.08, 0.30), 0.35)
    for k in range(rows_n):
        for i in range(seg):
            j = (i + 1) % seg
            c0, c1 = mix(hi, lo, k / rows_n), mix(hi, lo, (k + 1) / rows_n)
            balls.face([rows[k][i], rows[k + 1][i], rows[k + 1][j], rows[k][j]], [c0, c1, c1, c0])
    # the threads that hang from it, gathered to a small weight (the target's balloons)
    foot = at + Vector((0, 0, -radius * 0.9))
    end = at + Vector((R(-0.1, 0.1), R(-0.1, 0.1), -radius * R(2.0, 2.8)))
    for i in range(4):
        a = i / 4 * math.tau
        tube(details, [at + Vector((math.cos(a), math.sin(a), -0.75)) * radius * 0.66, end], [C(0.10, 0.12, 0.22)] * 2, 0.008 + radius * 0.004, sides=3, taper=0.0)
    w = radius * 0.16
    box = [details.bm.verts.new(end + Vector((sx * w, sy * w, sz * w * 0.8))) for sz in (-1, 0) for sx, sy in ((-1, -1), (1, -1), (1, 1), (-1, 1))]
    dk = C(0.10, 0.12, 0.20)
    for i in range(4):
        j = (i + 1) % 4
        details.face([box[i], box[j], box[4 + j], box[4 + i]], [dk] * 4)
    details.face(box[:4], [dk] * 4)


# ---------------------------------------------------------------- materials
class Nodes:
    """A few words for building a node tree without a page of boilerplate."""

    def __init__(self, tree):
        self.t = tree

    def link(self, value, socket):
        if isinstance(value, bpy.types.NodeSocket):
            self.t.links.new(value, socket)
        else:
            socket.default_value = value

    def math(self, op, a, b=0.0):
        n = self.t.nodes.new("ShaderNodeMath")
        n.operation = op
        self.link(a, n.inputs[0])
        self.link(b, n.inputs[1])
        return n.outputs[0]

    def ramp(self, value, lo, hi, out_lo=0.0, out_hi=1.0):
        """Smoothstep from lo to hi, mapped to out_lo..out_hi."""
        n = self.t.nodes.new("ShaderNodeMapRange")
        n.interpolation_type = "SMOOTHSTEP"
        self.link(value, n.inputs["Value"])
        n.inputs["From Min"].default_value, n.inputs["From Max"].default_value = lo, hi
        n.inputs["To Min"].default_value, n.inputs["To Max"].default_value = out_lo, out_hi
        return n.outputs["Result"]

    def mix(self, fac, a, b):
        n = self.t.nodes.new("ShaderNodeMix")
        n.data_type = "RGBA"
        self.link(fac, n.inputs[0])
        self.link(a, n.inputs[6])
        self.link(b, n.inputs[7])
        return n.outputs[2]

    def noise(self, vector, scale, detail=2.0):
        n = self.t.nodes.new("ShaderNodeTexNoise")
        n.inputs["Scale"].default_value = scale
        n.inputs["Detail"].default_value = detail
        if vector is not None:
            self.t.links.new(vector, n.inputs["Vector"])
        return n.outputs["Fac"] if "Fac" in n.outputs else n.outputs[0]

    def xyz(self, x, y, z=0.0):
        n = self.t.nodes.new("ShaderNodeCombineXYZ")
        self.link(x, n.inputs[0])
        self.link(y, n.inputs[1])
        self.link(z, n.inputs[2])
        return n.outputs[0]


def base_material(name, emit, rough=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    bsdf = next(n for n in m.node_tree.nodes if n.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Emission Strength"].default_value = emit
    bsdf.inputs["Roughness"].default_value = rough
    bsdf.inputs["Specular IOR Level"].default_value = 0.0
    m.use_backface_culling = False
    return m, bsdf, Nodes(m.node_tree)


def let_light_through(m, bsdf, colour, amount, tint=None):
    """The light comes through it (Roma's light reference, 2026-11-12: flowers seen against the sun; a petal
    alone glows, two petals over each other go deep, and what stands in front of the light is dark).
    Part of the surface is a translucent sheet: the sun on its far side shows on this side, and the shadow of
    whatever lies behind or above it shows through as a darker shape."""
    # How: the light that falls on the far side of the sheet is worked out as if the surface were turned round
    # (a diffuse surface with its normal reversed, read back as a colour: it has the sun, the sky and the
    # shadows in it), tinted with the sheet's own colour, and given off on this side.
    # (A translucent BSDF was tried first, run light1: in EEVEE it gave almost nothing, and every leaf seen
    # against the sun was a dull olive.)
    t = m.node_tree
    n = Nodes(t)
    geo = t.nodes.new("ShaderNodeNewGeometry")
    flip = t.nodes.new("ShaderNodeVectorMath")
    flip.operation = "SCALE"
    flip.inputs["Scale"].default_value = -1.0
    t.links.new(geo.outputs["Normal"], flip.inputs[0])
    far_side = t.nodes.new("ShaderNodeBsdfDiffuse")
    far_side.inputs["Color"].default_value = (1, 1, 1, 1)
    t.links.new(flip.outputs["Vector"], far_side.inputs["Normal"])
    seen = t.nodes.new("ShaderNodeShaderToRGB")
    t.links.new(far_side.outputs[0], seen.inputs[0])
    glow = t.nodes.new("ShaderNodeMix")
    glow.data_type = "RGBA"
    glow.blend_type = "MULTIPLY"
    glow.inputs[0].default_value = 1.0
    n.link(n.mix(0.30, colour, tint or C(1.0, 0.98, 0.42)), glow.inputs[6])
    t.links.new(seen.outputs["Color"], glow.inputs[7])
    # its own small light (the fill) plus what comes through
    fill = bsdf.inputs["Emission Strength"].default_value
    total = t.nodes.new("ShaderNodeMix")
    total.data_type = "RGBA"
    total.blend_type = "ADD"
    total.inputs[0].default_value = 1.0
    n.link(n.mix(1.0 - fill, colour, BLACK), total.inputs[6])
    n.link(n.mix(1.0 - amount, glow.outputs[2], BLACK), total.inputs[7])
    for link in list(bsdf.inputs["Emission Color"].links):
        t.links.remove(link)
    t.links.new(total.outputs[2], bsdf.inputs["Emission Color"])
    bsdf.inputs["Emission Strength"].default_value = 1.0


def plain_material(name, emit=0.3, patches=0.0, layer="Col", through=0.0, tint=None):
    """Vertex colour, broken into brush patches if asked."""
    m, bsdf, n = base_material(name, emit)
    vc = m.node_tree.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = layer
    colour = vc.outputs["Color"]
    if patches > 0:
        geo = m.node_tree.nodes.new("ShaderNodeNewGeometry")
        spot = n.ramp(n.noise(geo.outputs["Position"], 2.2, 3.0), 0.44, 0.50)
        colour = n.mix(n.math("MULTIPLY", spot, patches), colour, n.mix(0.2, colour, C(1, 1, 0.82)))
        spot2 = n.ramp(n.noise(geo.outputs["Position"], 5.0, 2.0), 0.56, 0.60)
        colour = n.mix(n.math("MULTIPLY", spot2, patches), colour, n.mix(0.2, colour, C(0.02, 0.10, 0.20)))
    m.node_tree.links.new(colour, bsdf.inputs["Base Color"])
    m.node_tree.links.new(colour, bsdf.inputs["Emission Color"])
    if through > 0:
        let_light_through(m, bsdf, colour, through, tint)
    return m


def leaf_material(name, emit=0.07, back=RUST, back_amount=0.35, vein=0.6, through=0.5):
    """A painted leaf: the vertex colour is its tone; over it veins, a pale navel, a pale rim, brush patches and
    radial streaks. The underside goes towards `back` and its veins are darker instead of lighter."""
    m, bsdf, n = base_material(name, emit)
    t = m.node_tree
    vc = t.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    base = vc.outputs["Color"]
    uvn = t.nodes.new("ShaderNodeUVMap")
    uvn.uv_map = "UVMap"
    sep = t.nodes.new("ShaderNodeSeparateXYZ")
    t.links.new(uvn.outputs["UV"], sep.inputs[0])
    u, v = sep.outputs[0], sep.outputs[1]
    geo = t.nodes.new("ShaderNodeNewGeometry")

    def veins(count, width):
        d = n.math("ABSOLUTE", n.math("SUBTRACT", n.math("FRACT", n.math("MULTIPLY", u, count)), 0.5))
        return n.ramp(d, 0.0, width, 1.0, 0.0)

    # the main veins run from the navel to the rim; between them, from half way out, each forks
    main = n.math("MULTIPLY", veins(12.0, 0.035), n.ramp(v, 0.03, 0.14))
    forks = n.math("MULTIPLY", veins(24.0, 0.05), n.ramp(v, 0.5, 0.72))
    fine = n.math("MULTIPLY", veins(48.0, 0.07), n.ramp(v, 0.82, 0.95))
    vein_mask = n.math("MAXIMUM", n.math("MAXIMUM", main, n.math("MULTIPLY", forks, 0.7)), n.math("MULTIPLY", fine, 0.45))
    navel = n.ramp(v, 0.0, 0.085, 1.0, 0.0)
    rim = n.ramp(v, 0.95, 1.0)

    # the brush: broad patches in world space, and streaks that run out along the veins
    patch_a = n.ramp(n.noise(geo.outputs["Position"], 1.1, 3.0), 0.46, 0.52)
    patch_b = n.ramp(n.noise(geo.outputs["Position"], 2.6, 2.0), 0.55, 0.60)
    streak = n.ramp(n.noise(n.xyz(n.math("MULTIPLY", u, 46.0), n.math("MULTIPLY", v, 1.6)), 1.0, 2.0), 0.50, 0.58)
    # (a step lighter and a step deeper of the leaf's own colour. At 0.34 towards pale yellow and 0.75 strength
    # the patches turned every leaf into grey camouflage, run 2.)
    light, dark = n.mix(0.16, base, C(0.86, 1.0, 0.56)), n.mix(0.20, base, C(0.02, 0.16, 0.26))
    colour = n.mix(n.math("MULTIPLY", patch_a, 0.55), base, light)
    colour = n.mix(n.math("MULTIPLY", patch_b, 0.50), colour, dark)
    colour = n.mix(n.math("MULTIPLY", streak, 0.35), colour, light)
    # darker towards the navel, where the leaf dips
    colour = n.mix(n.ramp(v, 0.45, 0.05, 0.0, 0.3), colour, dark)

    front = n.mix(n.math("MULTIPLY", vein_mask, vein), colour, n.mix(0.6, base, C(0.96, 1.0, 0.78)))
    front = n.mix(n.math("MULTIPLY", navel, 0.8), front, n.mix(0.7, base, C(0.98, 1.0, 0.80)))
    front = n.mix(n.math("MULTIPLY", rim, 0.5), front, light)
    under = n.mix(back_amount, colour, back)
    under = n.mix(n.math("MULTIPLY", vein_mask, 0.7), under, n.mix(0.5, under, C(0.10, 0.16, 0.12)))
    out = n.mix(geo.outputs["Backfacing"], front, under)
    t.links.new(out, bsdf.inputs["Base Color"])
    t.links.new(out, bsdf.inputs["Emission Color"])
    if through > 0:
        let_light_through(m, bsdf, out, through)
    return m


def water_material():
    m, bsdf, n = base_material("water", 0.22, rough=0.05)
    t = m.node_tree
    geo = t.nodes.new("ShaderNodeNewGeometry")
    sep = t.nodes.new("ShaderNodeSeparateXYZ")
    t.links.new(geo.outputs["Position"], sep.inputs[0])
    # stretched across the stream: long slow ripples
    stretched = n.xyz(n.math("MULTIPLY", sep.outputs[0], 0.5), n.math("MULTIPLY", sep.outputs[1], 1.6))
    ripples = n.noise(stretched, 1.3, 3.0)
    deep = n.ramp(n.noise(geo.outputs["Position"], 0.11, 2.0), 0.40, 0.62)
    colour = n.mix(deep, C(0.60, 0.86, 0.84), C(0.20, 0.56, 0.62))
    # painted lines of light on the ripples' crests
    crest = n.ramp(ripples, 0.60, 0.63)
    colour = n.mix(n.math("MULTIPLY", crest, 0.5), colour, C(0.90, 0.98, 0.96))
    hollow = n.ramp(ripples, 0.40, 0.37)
    colour = n.mix(n.math("MULTIPLY", hollow, 0.3), colour, C(0.10, 0.40, 0.48))
    t.links.new(colour, bsdf.inputs["Base Color"])
    t.links.new(colour, bsdf.inputs["Emission Color"])
    bsdf.inputs["Metallic"].default_value = 0.6
    bump = t.nodes.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 0.25
    t.links.new(ripples, bump.inputs["Height"])
    t.links.new(bump.outputs["Normal"], bsdf.inputs["Normal"])
    return m


def glow_material(name, colour, strength, alpha=1.0):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    t = m.node_tree
    bsdf = next(nd for nd in t.nodes if nd.type == "BSDF_PRINCIPLED")
    bsdf.inputs["Base Color"].default_value = colour
    bsdf.inputs["Emission Color"].default_value = colour
    bsdf.inputs["Emission Strength"].default_value = strength
    bsdf.inputs["Alpha"].default_value = alpha
    bsdf.inputs["Specular IOR Level"].default_value = 0.0
    m.use_backface_culling = False
    if alpha < 1.0:
        try:
            m.surface_render_method = "BLENDED"
        except Exception:
            pass
    return m


# ---------------------------------------------------------------- the scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene

pads, low, mid_, tall, far, old_leaves = Batch("pads"), Batch("leaves_low"), Batch("leaves_mid"), Batch("leaves_tall"), Batch("leaves_far"), Batch("leaves_old")
near_ = Batch("leaves_near")
stones = Batch("stones")
stems, flowers, balls, details = Batch("stems"), Batch("flowers"), Batch("balls"), Batch("details")
float_bits, rings, fish, strokes, shafts, lights = Batch("on_the_water"), Batch("water_rings"), Batch("fish"), Batch("strokes"), Batch("light_shafts"), Batch("lights")

Y0, Y1 = -16.0, 125.0
y = Y0
while y < Y1:
    y += R(0.45, 0.8)
    cx = centre_x(y)
    for side in (-1, 1):
        edge = cx + side * shore(y, side)                 # where the land begins on this side
        # Everything stands closer in than it did (Roma, 2026-11-12: "应该更紧凑"): the layers begin at the
        # water and are packed within twenty metres of it, where they were spread over thirty-five.
        # ---- pads on the water, out from the shore; duckweed between them
        if rnd.random() < 0.85:
            px, py = edge - side * R(-0.3, 2.6), y + R(-0.4, 0.4)
            if ground_z(px, py) < -0.05:
                leaf(pads, (px, py, 0.02 + R(0, 0.012)), R(0.35, 1.0) if rnd.random() < 0.8 else R(1.1, 1.8), rnd.choice(PAD), heading=R(0, 6.28), cup=0.0, wave=0.0, notch=True)
        if rnd.random() < 0.3:
            duckweed(edge - side * R(0.2, 2.2), y, R(0.4, 1.2), rnd.randint(25, 90))
        # ---- the shore itself: flat stones, reeds standing in the shallows, grass and ferns on the mud
        if rnd.random() < 0.07:
            stone(edge + side * R(-0.5, 0.7), y, R(0.45, 1.3))
        if rnd.random() < 0.3:
            reeds(edge + side * R(-0.9, 0.6), y, rnd.randint(5, 14), R(0.8, 2.2))
        for _ in range(2):
            if rnd.random() < 0.75:
                tuft(edge + side * R(0.5, 7.0), y + R(-0.3, 0.3), rnd.randint(6, 14), R(0.2, 0.7))
        if rnd.random() < 0.09:
            fern(edge + side * R(0.6, 4.0), y, R(0.6, 1.5))
        # ---- the darks in front (the light reference: what stands nearest, between the eye and the light, is
        # the deepest thing in the picture: dark leaves and dark buds, with the glow behind them)
        if rnd.random() < 0.24:
            standing_leaf(near_, edge + side * R(-0.8, 1.0), y, R(1.3, 2.9), R(1.0, 2.0), NEAR, tilt=0.5)
        if rnd.random() < 0.04:
            flower(edge + side * R(-0.5, 0.8), y, R(1.2, 2.6), R(0.5, 0.75), PETAL[3], bud=True)
        # ---- low leaves, a metre or so up: the deep blue-green skirt
        if rnd.random() < 0.65:
            standing_leaf(low, edge + side * R(-0.6, 3.0), y, R(0.5, 1.7), R(0.7, 1.5), LOW, tilt=0.45, old=0.05)
        # ---- the middle
        if rnd.random() < 0.7:
            standing_leaf(mid_, edge + side * R(1.0, 6.0), y, R(2.0, 4.4), R(1.4, 2.6), MID, tilt=0.75, old=0.06)
        # ---- tall leaves, the light through them
        if rnd.random() < 0.6:
            standing_leaf(tall, edge + side * R(3.5, 10.0), y, R(4.6, 8.2), R(2.2, 3.8), TALL, tilt=0.95)
        # ---- the far wall: nearly upright, face on, big overlapping discs that shut out the sky
        for _ in range(2):
            standing_leaf(far, edge + side * R(9.0, 22.0), y, R(3.0, 15.0), R(3.0, 5.5), FAR, tilt=1.25, stem_w=0.09)
        # (the upright strokes that stood behind the far wall are gone: from the boat they read as blocks of a
        # town on the skyline)
        # ---- flowers: by the water, where the boat passes them; in twos and threes, a bud beside an open one.
        # Large: an open lotus is as wide as he is tall (LULU-river.jpg).
        if rnd.random() < 0.11:
            fx = edge + side * R(-0.6, 3.5)
            tone = rnd.choice(PETAL[:3])
            for k in range(rnd.randint(1, 3)):
                flower(fx + R(-1.0, 1.0), y + R(-1.0, 1.0), R(1.3, 4.2), R(0.55, 1.0) * (1.0 if k == 0 else 0.7), tone, bud=k > 0 and rnd.random() < 0.6)
        # ---- seed heads
        if rnd.random() < 0.05:
            px, py, ph_ = edge + side * R(-0.3, 4.0), y + R(-0.5, 0.5), R(1.0, 3.2)
            pts = stem(stems, (px, py, ground_z(px, py) - 0.3), (px + R(-0.3, 0.3), py + R(-0.3, 0.3), ph_), STEM[1], width=0.03)
            seed_head(pts[-1], R(0.13, 0.22))
        # ---- balls
        if rnd.random() < 0.05:
            big = rnd.random() < 0.4
            ball((edge + side * (R(2, 10) if big else R(-2, 5)), y, R(1.6, 9.5)), R(0.9, 2.0) if big else R(0.22, 0.6), rnd.choice(BALL))
    # ---- fish, in the open water: each school its own way
    if rnd.random() < 0.3:
        tone = rnd.choice([C(0.16, 0.40, 0.50), C(0.16, 0.40, 0.50), C(0.94, 0.52, 0.40), C(0.90, 0.96, 0.92)])
        fish_school(cx + R(-HALF, HALF) * 0.5, y, rnd.randint(8, 26), R(0, 6.28), tone)
    # ---- the roof: great leaves lean out over the stream from either side and close it in overhead
    # (one every five metres or so; it was one every twenty, and the stream lay open to the sky)
    if rnd.random() < 0.13 and y > 2:
        side = rnd.choice((-1, 1))
        fx = cx + side * (shore(y, side) + R(0.3, 2.0))
        foot = Vector((fx, y, ground_z(fx, y) - 0.3))
        top = Vector((cx + side * R(0.2, 2.4), y + R(-1, 1), R(4.4, 7.0)))
        leaf(mid_, top, R(2.4, 3.6), rnd.choice(LOW + MID), tilt=R(0.1, 0.4), heading=-1.57 + R(-0.5, 0.5), fold=R(0.2, 0.5))
        stem(stems, foot, top, rnd.choice(STEM[:4]), width=0.11)
    # ---- shafts of light across the stream, and points of light in the air
    if rnd.random() < 0.05 and y > 8:
        sx, w = cx + R(-5, 5), R(0.6, 1.6)
        # soft at both edges and fading out towards the water (the vertex colour is how much of it there is):
        # as plain quads they were hard-edged panes of glass standing in the stream, run light3
        cols_ = [(-1.0, 0.0), (-0.35, 1.0), (0.35, 1.0), (1.0, 0.0)]
        for k in range(3):
            (a0, s0), (a1, s1) = cols_[k], cols_[k + 1]
            vs = [shafts.bm.verts.new(p) for p in ((sx + a0 * w, y, 0.02), (sx + a1 * w, y, 0.02), (sx + a1 * w * 2 + 5, y - 2, 16), (sx + a0 * w * 2 + 5, y - 2, 16))]
            shafts.face(vs, [C(0, 0, 0), C(0, 0, 0), C(s1, s1, s1), C(s0, s0, s0)])
    for _ in range(3):
        p = Vector((cx + R(-9, 9), y + R(-0.4, 0.4), R(0.3, 5.0)))
        s = R(0.012, 0.03)
        vs = [lights.bm.verts.new(p + Vector(o) * s) for o in ((1, 0, 0), (0, 0, 1), (-1, 0, 0), (0, 0, -1))]
        lights.face(vs, [WHITE] * 4)
        vs = [lights.bm.verts.new(p + Vector(o) * s) for o in ((0, 1, 0), (0, 0, 1), (0, -1, 0), (0, 0, -1))]
        lights.face(vs, [WHITE] * 4)

# each layer lets through as much light as its place in the picture asks: the darks in front almost none, the
# tall leaves at the back most of it
near_.finish(leaf_material("leaf_near", emit=0.03, through=0.12, vein=0.3, back=C(0.05, 0.20, 0.16), back_amount=0.5))
low.finish(leaf_material("leaf_low", emit=0.04, through=0.22, vein=0.45))
pads.finish(leaf_material("leaf_pad", emit=0.06, through=0.45))
mid_.finish(leaf_material("leaf_mid", emit=0.05, through=0.5))
tall.finish(leaf_material("leaf_tall", emit=0.06, through=0.65))
# (the light, second pass: almost nothing shines by itself any more. The first two versions gave every leaf a
# third of its colour as its own light, which is why nothing had a lit side and a shaded side.)
far.finish(leaf_material("leaf_far", emit=0.10, back=C(0.60, 0.80, 0.40), back_amount=0.3, vein=0.35, through=0.6))
old_leaves.finish(leaf_material("leaf_old", emit=0.06, back=C(0.50, 0.26, 0.12), back_amount=0.4, vein=0.5, through=0.45))
stems.finish(plain_material("stem", emit=0.05))
flowers.finish(plain_material("flower", emit=0.10, through=0.6, tint=C(1.0, 0.62, 0.66)))
balls.finish(plain_material("ball", emit=0.06, patches=0.35))
details.finish(plain_material("detail", emit=0.06, through=0.3), smooth=False)
float_bits.finish(plain_material("on_the_water", emit=0.12), smooth=False)
rings.finish(glow_material("water_ring", C(0.92, 0.99, 0.97), 0.9), smooth=False)
fish.finish(plain_material("fish", emit=0.3), smooth=False)
strokes.bm.free()
stones.finish(plain_material("stone", emit=0.10, patches=0.25))

# ---- the land: one sheet, low, in steps; mud at the water, earth above it, moss and grass on the flats
ground = Batch("ground")
GX0, GX1, STEP = -48.0, 48.0, 0.5
nx, ny = int((GX1 - GX0) / STEP) + 1, int((Y1 + 30 - (Y0 - 20)) / STEP) + 1
grid = [[None] * nx for _ in range(ny)]
for j in range(ny):
    gy = Y0 - 20 + j * STEP
    for i in range(nx):
        gx = GX0 + i * STEP
        gz = ground_z(gx, gy)
        grid[j][i] = (ground.bm.verts.new((gx, gy, gz)), ground_colour(gx, gy, gz), gz)
for j in range(ny - 1):
    for i in range(nx - 1):
        q = [grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]]
        if max(v[2] for v in q) < -0.3:
            continue                                   # under the stream: nothing to see
        ground.face([v[0] for v in q], [v[1] for v in q])
# (no brush patches on it and a good deal of its own light: it lies in the leaves' shade, and with patches it was
# black and red-brown blotches, runs bank1 and bank2. Its layers are its colours: mud, earth, moss.)
ground.finish(plain_material("ground", emit=0.24, patches=0.0))
shaft_mat = glow_material("light_shaft", C(1.0, 0.98, 0.82), 1.2, alpha=0.09)
_vc = shaft_mat.node_tree.nodes.new("ShaderNodeVertexColor")
_vc.layer_name = "Col"
_amount = Nodes(shaft_mat.node_tree).math("MULTIPLY", _vc.outputs["Color"], 0.09)
shaft_mat.node_tree.links.new(_amount, next(nd for nd in shaft_mat.node_tree.nodes if nd.type == "BSDF_PRINCIPLED").inputs["Alpha"])
shafts.finish(shaft_mat, smooth=True)
lights.finish(glow_material("light_point", C(1.0, 0.78, 0.40), 9.0), smooth=False)

# the water: one sheet under everything (there is no land)
bpy.ops.mesh.primitive_plane_add(size=1, location=(0, (Y0 + Y1) * 0.5, 0))
water = bpy.context.object
water.name = "water"
water.scale = (220, Y1 - Y0 + 160, 1)
water.data.materials.append(water_material())


# ---------------------------------------------------------------- the game's own boat, oars, Lulu and dog
def bring(path, name, height=None):
    """Imports one of the game's models and returns its root, scaled so it is `height` tall if given."""
    full = os.path.join(REPO, path)
    if not os.path.exists(full):
        print("[scene_layers] missing", full)
        return None
    before = set(bpy.data.objects)
    bpy.ops.import_scene.fbx(filepath=full)
    new = [o for o in bpy.data.objects if o not in before]
    root = bpy.data.objects.new(name, None)
    scene.collection.objects.link(root)
    for o in new:
        if o.parent is None:
            o.parent = root
    bpy.context.view_layer.update()
    if height:
        zs = [(o.matrix_world @ Vector(c)).z for o in new if o.type == "MESH" for c in o.bound_box]
        if zs and max(zs) - min(zs) > 1e-4:
            s = height / (max(zs) - min(zs))
            root.scale = (s, s, s)
            bpy.context.view_layer.update()
            zs = [(o.matrix_world @ Vector(c)).z for o in new if o.type == "MESH" for c in o.bound_box]
            root["foot"] = min(zs)
    return root


BY = 1.5
BX = centre_x(BY)
turn = math.pi + math.atan2(centre_x(BY + 1) - centre_x(BY - 1), 2.0) * -1.0          # the models' fronts face -Y here
try:
    # the game's generated models carry their colour as vertex colour, which the FBX's own material does not show
    wood = plain_material("game_vertex_colour", emit=0.3, layer="")

    def painted(root):
        for o in root.children_recursive:
            if o.type == "MESH":
                o.data.materials.clear()
                o.data.materials.append(wood)

    boat = bring("Assets/Art/Generated/prop/prop_boat_v1.fbx", "boat")
    if boat:
        boat.location, boat.rotation_euler = (BX, BY, -0.16), (0, 0, turn)
        painted(boat)
    for s in (-1, 1):
        oar = bring("Assets/Art/Generated/prop/prop_oar_v1.fbx", "oar")
        if oar:
            painted(oar)
            oar.location = (BX + s * 0.6, BY - 0.15, 0.17)
            oar.rotation_euler = (0, 0, turn + s * 1.25)
    lulu = bring("Assets/Art/Incoming/char_lulu_v02.fbx", "lulu", height=1.1)
    if lulu:
        lulu.location = (BX, BY - 0.35, -lulu.get("foot", 0.0) - 0.28)          # sitting: sunk to the bench
        lulu.rotation_euler = (0, 0, turn)
    dog = bring("Assets/Art/Incoming/char_dog_v01.fbx", "dog", height=0.42)
    if dog:
        dog.location = (BX + 0.0, BY + 1.1, -dog.get("foot", 0.0) + 0.14)
        dog.rotation_euler = (0, 0, turn)
except Exception as e:                                                             # the picture matters more than the props
    print("[scene_layers] props:", e)

# ---------------------------------------------------------------- light and air
# The light (Roma's light reference): the sun stands ahead of the boat and fairly low, so everything is seen
# against it. What it passes through glows (leaves, petals); what faces us is in shade, lit only by the sky,
# cool and deep; shadows of the leaves above lie across the leaves below. The sky is a clear blue with soft
# cloud, and the distance is pale warm light.
world = bpy.data.worlds.new("air")
world.use_nodes = True
wt = world.node_tree
wn = Nodes(wt)
bg = wt.nodes["Background"]
tc = wt.nodes.new("ShaderNodeTexCoord")
sepw = wt.nodes.new("ShaderNodeSeparateXYZ")
wt.links.new(tc.outputs["Generated"], sepw.inputs[0])
up = wn.ramp(sepw.outputs[2], 0.0, 0.7)
sky = wn.mix(up, C(0.78, 0.92, 0.94), C(0.36, 0.66, 0.92))
cloud = wn.ramp(wn.noise(wn.xyz(sepw.outputs[0], wn.math("MULTIPLY", sepw.outputs[1], 1.0), wn.math("MULTIPLY", sepw.outputs[2], 3.0)), 2.6, 4.0), 0.52, 0.62)
sky = wn.mix(wn.math("MULTIPLY", cloud, 0.8), sky, C(0.98, 0.99, 1.0))
wt.links.new(sky, bg.inputs["Color"])
bg.inputs["Strength"].default_value = 0.5           # (0.75 filled the shade in: the leaves in front were a milky grey-green, run light2)
scene.world = world
world.mist_settings.start = 10.0
world.mist_settings.depth = 90.0
world.mist_settings.falloff = "QUADRATIC"

sun = bpy.data.lights.new("sun", "SUN")
sun.energy = 6.5
sun.color = (1.0, 0.93, 0.74)
sun.angle = math.radians(1.5)
so = bpy.data.objects.new("sun", sun)
scene.collection.objects.link(so)
so.rotation_euler = (math.radians(62), 0, math.radians(192))        # ahead of the boat, a little to the right, 28 degrees up

cam = bpy.data.cameras.new("boat_cam")
cam.sensor_fit = "VERTICAL"
cam.angle_y = math.radians(44)
cam.clip_end = 400
co = bpy.data.objects.new("boat_cam", cam)
scene.collection.objects.link(co)
scene.camera = co


def look(pos, target):
    co.location = pos
    co.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()


# ---------------------------------------------------------------- render
r = scene.render
r.engine = "BLENDER_EEVEE_NEXT" if "BLENDER_EEVEE_NEXT" in [e.identifier for e in type(r).bl_rna.properties["engine"].enum_items] else "BLENDER_EEVEE"
r.resolution_x, r.resolution_y, r.resolution_percentage = args.size, args.size * 9 // 16, 100
r.image_settings.file_format = "PNG"
scene.eevee.taa_render_samples = 64
scene.eevee.use_shadows = True
scene.eevee.use_raytracing = True
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"
bpy.context.view_layer.use_pass_mist = True

g = bpy.data.node_groups.new("gouache_post", "CompositorNodeTree")
g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
rl = g.nodes.new("CompositorNodeRLayers")
rl.scene = scene
# the air: with distance everything goes to one pale blue-green
air = g.nodes.new("ShaderNodeMix")
air.data_type = "RGBA"
air.inputs[7].default_value = C(0.88, 0.95, 0.70)          # pale warm light, not a cool mist
scale = g.nodes.new("ShaderNodeMath")
scale.operation = "MULTIPLY"
scale.inputs[1].default_value = 0.80
# (not the sky: the air's colour laid over it turned the blue sky yellow-green, run light1)
bpy.context.view_layer.use_pass_z = True
near = g.nodes.new("ShaderNodeMath")
near.operation = "LESS_THAN"
near.inputs[1].default_value = 380.0
g.links.new(rl.outputs["Depth"], near.inputs[0])
solid = g.nodes.new("ShaderNodeMath")
solid.operation = "MULTIPLY"
g.links.new(rl.outputs["Mist"], solid.inputs[0])
g.links.new(near.outputs[0], solid.inputs[1])
g.links.new(solid.outputs[0], scale.inputs[0])
g.links.new(scale.outputs[0], air.inputs[0])
g.links.new(rl.outputs["Image"], air.inputs[6])
last = air.outputs[2]
if args.brush > 0:
    # a small brush: enough to lay the colour flat, not enough to wipe the veins out (the first version used 5
    # at 1600 pixels and nothing finer than a leaf was left)
    kw = g.nodes.new("CompositorNodeKuwahara")
    kw.inputs["Type"].default_value = "Anisotropic"
    kw.inputs["Size"].default_value = args.brush
    kw.inputs["Uniformity"].default_value = 3
    kw.inputs["Sharpness"].default_value = 0.6
    kw.inputs["Eccentricity"].default_value = 1.0
    g.links.new(last, kw.inputs["Image"])
    last = kw.outputs["Image"]
gl = g.nodes.new("CompositorNodeGlare")
gl.inputs["Type"].default_value = "Bloom"
gl.inputs["Threshold"].default_value = 1.0
gl.inputs["Strength"].default_value = 0.6
gl.inputs["Size"].default_value = 0.3
g.links.new(rl.outputs["Image"], gl.inputs["Image"])
add = g.nodes.new("ShaderNodeMix")
add.data_type = "RGBA"
add.blend_type = "ADD"
add.inputs[0].default_value = 1.0
g.links.new(last, add.inputs[6])
g.links.new(gl.outputs["Glare"], add.inputs[7])
out = g.nodes.new("NodeGroupOutput")
g.links.new(add.outputs[2], out.inputs[0])
scene.compositing_node_group = g

# every camera stands in the middle of the stream, where the boat goes
shots = {
    "boat": ((centre_x(-4.5), -4.5, 2.1), (centre_x(9), 9.0, 1.6)),
    "low": ((centre_x(30), 30.0, 0.9), (centre_x(43), 43.0, 2.2)),
    "side": ((centre_x(40), 40.0, 1.6), (centre_x(46) + 9.0, 47.0, 1.9)),
    "close": ((centre_x(62), 62.0, 1.2), (centre_x(65) - 7.0, 66.0, 1.6)),
}
for name, (pos, target) in shots.items():
    look(pos, target)
    r.filepath = os.path.abspath(f"{args.out}_{name}.png")      # (a relative path lands in the drive's root)
    bpy.ops.render.render(write_still=True)
    print("[scene_layers] wrote", r.filepath)

if args.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    print("[scene_layers] saved", args.blend)
