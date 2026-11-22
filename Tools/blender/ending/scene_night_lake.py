"""The ending's night lake: Roma's reference (Docs/art/reference/target_ending_night.png) rebuilt as it is, in Cycles.

Same camera, same shapes, same colours, nothing added: a deep ultramarine sky full of soft round stars (a warm orange
cluster at the upper left, cool white elsewhere) and a small new moon at the upper right; two gentle slopes (a near one
on the left, a far one rising to the right); a small pond in the hollow, black mirror on the left and a patch of broken
moonlight on the right; a low irregular mound of an island in the middle with one tiny warm light on it and two low arms
reaching towards the eye; a flagstone path set flush into the ground, in a shallow darker trough, from the bottom of the
frame to the island; fine moonlit specks on the ground facing the moon, bigger pale pebbles at the lower left.

Run (one still at a time; absolute paths):
    bash Tools/cli/blender.sh --python Tools/blender/ending/scene_night_lake.py -- \
        --out "<abs>/Logs/previews/ending/try_01.png" [--res 960] [--samples 64] \
        [--blend "<abs>/../blender_ending/night_lake.blend"] [--set NAME=VALUE ...]

Every number to tune is in the LOOK block below (one line each, what it does). Colours are written as on screen
(sRGB 0..1); positions in metres, the camera at x = 0 looking along +y, z up, the water's surface at z = 0.
Directions in the sky: azimuth in degrees (0 = straight ahead, + = to the right), elevation in degrees above level.

The ground is ONE mesh: the terrain, the pond's hollow, the island mound and its arms, and the path's bed are all its
height; the path's stones, the island's top, the wet shore and the trough's darkness are painted in its material from
per-vertex attributes worked out here (pathd / pathu / pathw / shore / trough / isle).

Physical: the moonlight (a sun lamp from the moon's direction; it does not show in the mirror, see GLINT), the sky light,
the shadows, the island lamp, the mirror. Painted: the stars and the moon's disc (world, camera rays only), the specks,
pebbles, path stones and wet shore (ground material), and the moonlight broken on the water (GLINT: a patch of soft
light-blue streaks in the water material, placed by view direction; the real reflection of a small moon in a rippled
mirror came out as thin hard white lines and stripes over the whole pond, so it was replaced).
"""
import argparse
import ast
import math
import os
import random
import sys
import time

import bmesh
import bpy
from mathutils import Vector

# ================================================================ LOOK
# ---- camera
CAM_X = 0.0                 # m, sideways
CAM_H = 2.2                 # m, height above the water
CAM_PITCH = 4.4             # deg up from level (moves the horizon: more = horizon lower in the frame)
CAM_YAW = 0.0               # deg, + = turn right
CAM_LENS = 24.0             # mm on a 36 mm wide sensor (24 mm = 74 deg across)
ASPECT = 735 / 441          # the target's width / height
EXPOSURE = 0.0              # stops (the view transform is Standard, no look)

# ---- sky (world; camera rays see these colours as they are)
SKY_TOP = (0.042, 0.060, 0.305)       # straight up
SKY_HORIZON = (0.044, 0.062, 0.310)   # at the horizon ("upper dark, lower a touch lighter")
SKY_LEFT = (0.026, 0.024, 0.200)      # what the left side goes towards (darker, more violet)
SKY_LEFT_AMOUNT = 0.85                # 0 = no left darkening, 1 = all the way to SKY_LEFT at the left edge
SKY_GLOW = (0.090, 0.110, 0.200)      # added low in the sky under the moon (the right side's paler horizon)
SKY_GLOW_SHARP = 14.0                 # how narrow that glow is sideways (higher = tighter round the moon's azimuth)
SKY_GLOW_HEIGHT = 0.12                # how high it reaches (sin of elevation)
SKY_LIGHT = 2.2                       # the sky's strength as light on the ground (not as seen): the ground's overall level
SKY_LIGHT_COLOUR = (0.30, 0.36, 0.85) # the colour of that light (multiplies the sky's own)

# ---- stars (world, camera rays only). Sizes are radii in milliradians (at 960 px wide one pixel is ~1.34 mrad)
STAR_SCALE = 75.0           # cell density of the cool stars (higher = more, smaller cells)
STAR_DENSITY = 0.30         # share of cells that hold a cool star (0..1)
STAR_SIZE = (0.9, 2.6)      # cool star radius range, mrad
STAR_SIZE_POW = 2.5         # >1 = most stars small, a few big
STAR_COLOUR = (0.85, 0.88, 1.0)       # cool white
STAR_BRIGHT = 3.5           # cool star brightness
STAR_LOW_FADE = (0.05, 0.30)  # (sin elevation) stars fade in from the first number to the second: fewer near the horizon
WARM_AZ = -27.0             # deg, centre of the warm cluster
WARM_EL = 21.0              # deg
WARM_RADIUS = 26.0          # deg, the cluster's reach
WARM_SOFT = 0.45            # 0..1, share of the radius over which it fades out
WARM_SCALE = 52.0           # cell density of the warm stars
WARM_DENSITY = 0.55         # share of cells holding a warm star inside the cluster
WARM_SIZE = (2.0, 4.8)      # warm star radius range, mrad
WARM_COLOUR = (1.0, 0.80, 0.58)       # warm orange
WARM_BRIGHT = 5.0           # warm star brightness
WARM_REPLACE = 0.85         # how much the cool stars give way inside the cluster (1 = none left)
STAR_GLOW = 0.5             # 0 = none; soft glow round bright points in the compositor (stars, moon; NOT the lamp), no spikes
STAR_GLOW_SIZE = 5          # glow size (Fog Glow size, 1..9-ish)

# ---- moon
MOON_AZ = 22.0              # deg (screen ~76% across with the default camera)
MOON_EL = 16.6              # deg (screen ~23% down)
MOON_RADIUS = 1.0           # deg, the disc
MOON_CUT_ANGLE = 15.0       # deg on screen (0 = right, 90 = up): where the dark bite is; 15 = opening right, a touch up
MOON_CUT_OFFSET = 0.45      # how far the bite's disc is shifted (in moon radii): smaller = thinner crescent
MOON_CUT_SIZE = 0.95        # the bite's disc radius (in moon radii)
MOON_COLOUR = (1.0, 0.98, 0.92)
MOON_BRIGHT = 6.0           # the disc as seen
MOON_HALO = 0.03            # faint halo round it
MOON_LIGHT = 1.8            # the moonlight's strength (sun lamp from the moon's direction)
MOON_LIGHT_COLOUR = (0.60, 0.74, 1.0)
MOON_LIGHT_ANGLE = 14.0     # deg, the lamp's size: softer shadows

# ---- ground colour
GROUND_Z = 0.25             # m, the level ground above the water
GROUND_COLOUR = (0.27, 0.29, 0.47)    # the ground's colour (as on screen)
GROUND_COLOUR2 = (0.19, 0.21, 0.38)  # its darker patches
GROUND_VARIATION = 0.6      # 0..1, how much the patches show
GROUND_PURPLE = 0.25        # 0..1, how far the colour leans to violet
GROUND_SHEEN = 0.2          # grazing brightening from the lights (soft)
GROUND_RIM = 0.35           # the thin pale line along the crests' silhouettes (0 = none)
GROUND_RIM_WIDTH = 0.08     # how thick that line is (share of the facing range; smaller = thinner)
GROUND_RIM_COLOUR = (0.45, 0.52, 1.0)
SHORE_DARK = 0.85          # 0..1, how dark the ground goes right at the water (wet, in its own shade)
SHORE_WIDTH = 0.18         # how far from the water that darkening reaches (share of the pond's radius)
SHORE_NEAR = 0.8          # extra reach on the near (camera) side: 0 = same all round, 1 = twice as far
# specks: soft dots, on ground facing the moon and in a strip along the bottom of the frame, few elsewhere
SPARK_SCALE = 34.0          # specks per metre (cell density)
SPARK_DENSITY = 0.5         # share of cells with a speck
SPARK_SIZE = 0.22           # speck radius as a share of a cell
SPARK_COLOUR = (0.62, 0.68, 1.0)
SPARK_BRIGHT = 7.0         # speck brightness
SPARK_MOON = 0.9            # 0..1, how much they keep to the moonlit slopes and the bottom strip (1 = none elsewhere)
SPARK_FACING = 0.06        # how much more a slope must face the moon than flat ground to glint fully (smaller = more)
SPARK_STRIP = 6.5           # m from the camera: the bottom strip of the frame where they show regardless
SPARK_FADE = (6.0, 24.0)    # m from the camera: full until the first, gone by the second
PEBBLE_SCALE = 2.5          # pebbles per metre (lower left)
PEBBLE_DENSITY = 0.30       # share of cells with a pebble
PEBBLE_SIZE = 0.2           # pebble radius as a share of a cell
PEBBLE_COLOUR = (0.36, 0.44, 0.78)
PEBBLE_BRIGHT = 0.6         # their own glow (on top of the lit pale colour)
PEBBLE_REGION = (-14.0, -0.6, 3.0, 9.5)   # x0, x1, y0, y1 where they lie (soft edges)

# ---- terrain (heights added to GROUND_Z)
POND_X = 1.0                # m, the pond's middle
POND_Y = 24.3
POND_RX = 10.5              # m, half width
POND_RY = 14.0              # m, half depth (along the view)
POND_DEPTH = 1.0            # m, how far the floor goes under
POND_SHORE = (0.70, 1.25)   # the shore's slope, as a share of the radius (wider = gentler banks)
POND_WOBBLE = 0.07          # irregular outline
DUNE_X = -22.0              # m, the near left slope's top
DUNE_Y = 34.0
DUNE_H = 2.6                # m
DUNE_SX = 7.0               # m, its spread across its long axis
DUNE_SY = 18.0              # m, along its long axis
DUNE_ROT = 124.0            # deg, which way its long axis runs (124 = from far left down towards the pond)
RIDGE_Y = 62.0              # m, the far slope's crest distance
RIDGE_W = 16.0              # m, its spread in depth
RIDGE_H_LEFT = 0.4          # m, its height on the left / middle
RIDGE_H_RIGHT = 6.0         # m, its height on the right
RIDGE_RISE = (-10.0, 70.0)  # x range over which it rises from left to right height
FAR_DROP = 14.0             # m, how far the land falls away behind the crest (hides everything beyond)
RIGHT_BANK_H = 0.06         # m, the raised ground right of the path
RIGHT_BANK_EDGE = 0.6       # m, how sharp that edge is
RIGHT_SLOPE = 0.08          # m per m, the right foreground rising towards the right
RIGHT_FACE = 0.03         # m per m, the right foreground falling away from the eye (tilts it towards the moon: lit)
UNDULATE = 0.12             # m, gentle swells everywhere

# ---- water: a dark mirror (no stripes) and the painted moonlight on it
WATER_COLOUR = (0.016, 0.018, 0.090)  # the water's own colour (what is not reflection)
WATER_REFLECT = 0.38        # strength of the mirror
WATER_ROUGH = 0.03          # mirror roughness
WAVE_SCALE = 0.12           # mirror swells (crests running sideways); wavelength ~ 0.3/WAVE_SCALE m
WAVE_AMP = 0.0              # m, mirror swell height (0 = a still mirror; more = stripes of sky over the whole pond)
WAVE_DISTORT = 9.0          # breaks the swells' crests up
RIPPLE_SCALE = 0.5          # the mirror's small chop (higher = finer)
RIPPLE_STRETCH = 2.0        # chop stretched sideways by this much
RIPPLE_AMP = 0.02           # m, chop height (a touch of softness in the mirror)
RIPPLE_DETAIL = 2.0
GLINT_AZ = (8.0, 27.0)     # deg, the moonlight patch's sideways reach (azimuth seen from the camera; ~62%..86% across)
GLINT_DEP = (3.4, 11.0)     # deg below level, its reach in depth (~66%..80% down the frame)
GLINT_SOFT = 0.9           # share of each range over which it fades out at the edges (bigger = softer edges)
GLINT_PEAK = (22.0, 8.5)    # deg (azimuth, below level): where it is brightest and widest (by the right shore)
GLINT_PEAK_W = 7.0          # deg, how far that brightest part spreads
GLINT_EVEN = 0.35           # 0..1, brightness away from the peak (1 = even over the whole patch)
GLINT_COLOUR = (0.62, 0.70, 1.0)      # light blue-white
GLINT_BRIGHT = 1.4        # its brightness
GLINT_FILL = 0.12          # 0..1, the soft glow between the streaks (0 = only streaks)
GLINT_STREAK_SCALE = 0.32  # streak density (wave bands along the view; higher = more, thinner)
GLINT_STREAK_DISTORT = 12.0 # how broken and wavy the streaks are
GLINT_STREAK_CUT = 0.55     # 0..1, how much of each wave is dark (higher = thinner streaks)
GLINT_BREAK = 0.6           # 0..1, how much the streaks are broken into short dashes sideways

# ---- path (painted on the ground, flush, in a shallow trough)
PATH_X = 0.45               # m, the path's middle
PATH_W = 3.0                # m, width near the camera
PATH_W_FAR = 1.7            # m, width at the island (narrows faster than perspective alone)
PATH_Y0 = 2.5               # m, where it starts (under the camera)
PATH_EDGE_NOISE = 0.28      # m, how ragged its edges are (sand blown over them)
PATH_SAND = 0.15           # 0..1, patches of sand lying over the stones inside the path (0 = none)
TROUGH_W = 1.1              # m, the darker shallow trough either side of the path
TROUGH_DEPTH = 0.10         # m, how far the path's bed sits below the ground round it
TROUGH_DARK = 0.60         # 0..1, how much darker the trough is
STONE_COLOUR = (0.07, 0.13, 0.34)
STONE_VAR = 0.25           # 0..1, stone to stone brightness differences
STONE_ROW = 0.62            # m, a row of stones' length along the path
STONE_ACROSS = 2.4          # stones across a row
STONE_GAP = 0.02            # m, joint width
STONE_SEAM_DARK = 0.70    # 0..1, how dark the joints are (faint lines)
STONE_JITTER = 0.006        # m, (kept for the old stone path; the painted path is flat)
STONE_ABOVE_WATER = 0.07    # m, the path's top over the water where it crosses it
PATH_RISE = 0.6             # share of the island's height the path climbs to at the island's front (a low step, not a block)

# ---- island (a low irregular mound with two arms) and its light
ISLAND_X = 0.3
ISLAND_Y = 14.8
ISLAND_R = 2.7              # m, its radius
ISLAND_H = 0.38             # m, its top above the water
ISLAND_ROUND = 0.6          # share of the radius over which it slopes down to the water (bigger = rounder, lower edge)
ISLAND_WOBBLE = 0.12        # irregular outline
ISLAND_LUMPS = 0.05         # m, lumps on its top
ISLAND_COLOUR = (0.45, 0.45, 0.62)
ISLAND_EDGE_DARK = 0.45     # 0..1, its colour at the edge as a share of the top's (darker rim)
ARM_SPREAD = 1.65           # m, each arm's distance from the path's middle
ARM_LEN = 2.2               # m, half length of an arm (reaching towards the eye from the island's front)
ARM_W = 0.65                # m, half width of an arm
ARM_H = 0.18               # m, their top above the water
LAMP_POWER = 60.0           # W, the little light
LAMP_COLOUR = (1.0, 0.62, 0.30)
LAMP_HEIGHT = 1.0           # m above the island top (the point light; the visible stick stays on the ground)
LAMP_GLOW = 1.5             # the little stick's own brightness
LAMP_STICK = (0.012, 0.26)  # m, the stick's radius and height

# ---- render
SAMPLES = 64
KUWAHARA = 0                # px at 960 wide: a light brush (0 = none)
# ================================================================

ap = argparse.ArgumentParser()
ap.add_argument("--out", required=True, help="the picture (absolute path, .png)")
ap.add_argument("--blend", default="", help="save the scene here (absolute; optional)")
ap.add_argument("--res", type=int, default=960, help="width in pixels")
ap.add_argument("--samples", type=int, default=0)
ap.add_argument("--set", action="append", default=[], metavar="NAME=VALUE")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
for _kv in args.set:
    _k, _v = _kv.split("=", 1)
    _k = _k.strip()
    if not _k.isupper() or _k not in globals():
        raise SystemExit(f"[night_lake] --set: no LOOK number called {_k}")
    globals()[_k] = ast.literal_eval(_v.strip())
    print(f"[night_lake] {_k} = {globals()[_k]!r}")
if args.samples:
    SAMPLES = args.samples
T0 = time.time()


# ================================================================ helpers
def lin(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def S(rgb):
    return (lin(rgb[0]), lin(rgb[1]), lin(rgb[2]), 1.0)


def sky_dir(az, el):
    a, e = math.radians(az), math.radians(el)
    return Vector((math.cos(e) * math.sin(a), math.cos(e) * math.cos(a), math.sin(e))).normalized()


def sstep(e0, e1, x):
    t = max(0.0, min(1.0, (x - e0) / (e1 - e0)))
    return t * t * (3 - 2 * t)


class N:
    def __init__(self, tree):
        self.t = tree

    def new(self, kind, **kw):
        n = self.t.nodes.new(kind)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def link(self, a, sock):
        if isinstance(a, bpy.types.NodeSocket):
            self.t.links.new(a, sock)
        else:
            sock.default_value = a

    def math(self, op, a, b=0.0, clamp=False):
        n = self.new("ShaderNodeMath", operation=op, use_clamp=clamp)
        self.link(a, n.inputs[0])
        self.link(b, n.inputs[1])
        return n.outputs[0]

    def ramp(self, v, lo, hi, out_lo=0.0, out_hi=1.0):
        n = self.new("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP", clamp=True)
        self.link(v, n.inputs["Value"])
        self.link(lo, n.inputs["From Min"])
        self.link(hi, n.inputs["From Max"])
        n.inputs["To Min"].default_value, n.inputs["To Max"].default_value = out_lo, out_hi
        return n.outputs["Result"]

    def mixc(self, f, a, b):
        n = self.new("ShaderNodeMix", data_type="RGBA")
        self.link(f, n.inputs[0])
        self.link(a, n.inputs[6])
        self.link(b, n.inputs[7])
        return n.outputs[2]

    def addc(self, a, b):
        n = self.new("ShaderNodeMix", data_type="RGBA", blend_type="ADD")
        n.inputs[0].default_value = 1.0
        self.link(a, n.inputs[6])
        self.link(b, n.inputs[7])
        return n.outputs[2]

    def scale(self, c, k):
        n = self.new("ShaderNodeVectorMath", operation="SCALE")
        self.link(tuple(c[:3]) if isinstance(c, tuple) else c, n.inputs[0])
        self.link(k, n.inputs["Scale"])
        return n.outputs["Vector"]

    def dot(self, a, b):
        n = self.new("ShaderNodeVectorMath", operation="DOT_PRODUCT")
        self.link(a, n.inputs[0])
        self.link(tuple(b) if not isinstance(b, bpy.types.NodeSocket) else b, n.inputs[1])
        return n.outputs["Value"]

    def sep(self, v):
        n = self.new("ShaderNodeSeparateXYZ")
        self.link(v, n.inputs[0])
        return n.outputs

    def attr(self, name):
        return self.new("ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name=name).outputs["Fac"]

    def noise(self, vec, scale, detail=2.0, stretch=None):
        if stretch is not None:
            mp = self.new("ShaderNodeMapping")
            mp.inputs["Scale"].default_value = stretch
            self.link(vec, mp.inputs["Vector"])
            vec = mp.outputs["Vector"]
        nz = self.new("ShaderNodeTexNoise")
        nz.inputs["Scale"].default_value = scale
        nz.inputs["Detail"].default_value = detail
        self.link(vec, nz.inputs["Vector"])
        return nz.outputs["Fac"]

    def white(self, v):
        w = self.new("ShaderNodeTexWhiteNoise", noise_dimensions="1D")
        self.link(v, w.inputs["W"])
        return w.outputs["Value"]

    def emit(self, c, k=1.0):
        n = self.new("ShaderNodeEmission")
        self.link(c, n.inputs["Color"])
        self.link(k, n.inputs["Strength"])
        return n.outputs[0]


def new_material(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes.clear()
    return m, N(m.node_tree)


def dots(n, vec, scale, density, size_cells, seed_ofs=0.0):
    """Soft round dots from a Voronoi field: (mask 0..1, a per-dot random 0..1). size_cells = radius in cell units,
    a float or a (lo, hi, pow) range picked per dot."""
    if seed_ofs:
        add = n.new("ShaderNodeVectorMath", operation="ADD")
        n.link(vec, add.inputs[0])
        add.inputs[1].default_value = (seed_ofs, seed_ofs * 0.7, seed_ofs * 1.3)
        vec = add.outputs[0]
    vo = n.new("ShaderNodeTexVoronoi", feature="F1", voronoi_dimensions="3D")
    vo.inputs["Scale"].default_value = scale
    vo.inputs["Randomness"].default_value = 1.0
    n.link(vec, vo.inputs["Vector"])
    rc = n.new("ShaderNodeSeparateColor")
    n.link(vo.outputs["Color"], rc.inputs[0])
    r, g, b = rc.outputs[0], rc.outputs[1], rc.outputs[2]
    keep = n.math("GREATER_THAN", r, 1.0 - density)
    if isinstance(size_cells, tuple):
        lo, hi, pw = size_cells
        rad = n.math("ADD", lo, n.math("MULTIPLY", n.math("POWER", g, pw), hi - lo))
    else:
        rad = size_cells
    d = n.math("DIVIDE", vo.outputs["Distance"], rad)
    dot = n.ramp(d, 1.0, 0.25)
    return n.math("MULTIPLY", dot, keep), b


# ================================================================ terrain
def clear():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.lights, bpy.data.cameras, bpy.data.worlds):
        for x in list(coll):
            coll.remove(x)


def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def pond_d(x, y):
    """Distance from the pond's middle as a share of its (wobbly) radius: < ~1 is water."""
    dx, dy = (x - POND_X) / POND_RX, (y - POND_Y) / POND_RY
    a = math.atan2(dy, dx)
    wob = 1.0 + POND_WOBBLE * (0.6 * math.sin(2 * a + 0.7) + 0.4 * math.sin(3 * a + 2.1))
    return math.sqrt(dx * dx + dy * dy) / wob


def terrain(x, y):
    """The land without the island and the path."""
    d = pond_d(x, y)
    outside = sstep(POND_SHORE[0], POND_SHORE[1], d)
    hills = UNDULATE * (math.sin(x * 0.13 + 1.3) * math.sin(y * 0.09 + 0.4) + 0.5 * math.sin(x * 0.31 + y * 0.17))
    r = math.radians(DUNE_ROT)
    ux, uy = x - DUNE_X, y - DUNE_Y
    lx = ux * math.cos(r) - uy * math.sin(r)
    ly = ux * math.sin(r) + uy * math.cos(r)
    dune = DUNE_H * math.exp(-((lx / DUNE_SX) ** 2 + (ly / DUNE_SY) ** 2))    # (not held under by the pond: it makes the far-left shore)
    rh = RIDGE_H_LEFT + (RIDGE_H_RIGHT - RIDGE_H_LEFT) * sstep(RIDGE_RISE[0], RIDGE_RISE[1], x)
    hills += rh * math.exp(-((y - RIDGE_Y) / RIDGE_W) ** 2) if y < RIDGE_Y else rh * math.exp(-((y - RIDGE_Y) / (RIDGE_W * 2.5)) ** 2)
    hills -= FAR_DROP * sstep(RIDGE_Y + RIDGE_W * 0.4, RIDGE_Y + RIDGE_W * 2.5, y) * (1.0 - sstep(RIDGE_RISE[0], RIDGE_RISE[1], x) * 0.9)
    edge = PATH_X + PATH_W * 0.5 + TROUGH_W
    near = 1.0 - sstep(POND_Y - POND_RY * 0.9, POND_Y, y)
    right = sstep(edge, edge + RIGHT_BANK_EDGE, x)
    hills += RIGHT_BANK_H * right * near
    hills += RIGHT_SLOPE * max(0.0, x - edge) * near
    hills -= RIGHT_FACE * max(0.0, y - PATH_Y0) * right * near
    return GROUND_Z + dune + hills * outside - POND_DEPTH * (1.0 - outside)


def island_q(x, y):
    dx, dy = x - ISLAND_X, y - ISLAND_Y
    a = math.atan2(dy, dx)
    wob = 1.0 + ISLAND_WOBBLE * (0.5 * math.sin(2 * a + 1.1) + 0.3 * math.sin(3 * a + 0.3) + 0.2 * math.sin(5 * a + 2.0))
    return math.sqrt(dx * dx + dy * dy) / (ISLAND_R * wob)


def island_z(x, y):
    """The mound and its two arms: their height (or very low where they are not)."""
    q = island_q(x, y)
    prof = 1.0 - sstep(1.0 - ISLAND_ROUND, 1.0, q)
    lumps = ISLAND_LUMPS * (math.sin(x * 2.3 + 0.5) * math.sin(y * 1.9 + 1.2) + 0.6 * math.sin(x * 4.1 - y * 3.3))
    z = -POND_DEPTH + (ISLAND_H + POND_DEPTH + lumps * prof) * prof
    yf = ISLAND_Y - ISLAND_R * 0.8
    for sd in (-1, 1):
        ax, ay = PATH_X + sd * ARM_SPREAD, yf - ARM_LEN * 0.6
        rr = ((x - ax) / ARM_W) ** 2 + ((y - ay) / ARM_LEN) ** 2
        k = math.exp(-rr ** 1.6)
        z = max(z, -POND_DEPTH + (ARM_H + POND_DEPTH) * k)
    return z


def path_half(y):
    t = max(0.0, min(1.0, (y - PATH_Y0) / max(1.0, (ISLAND_Y - ISLAND_R) - PATH_Y0)))
    return 0.5 * (PATH_W + (PATH_W_FAR - PATH_W) * t)


def path_level(y):
    """The path's top: just under the ground round it on land, just above the water across it, up to the island's top."""
    z = max(terrain(PATH_X, y) - TROUGH_DEPTH, STONE_ABOVE_WATER)
    yi = ISLAND_Y - ISLAND_R
    z += (ISLAND_H * PATH_RISE - z) * sstep(yi - 0.6, yi + 0.6, y)
    return z


def ground_point(x, y):
    """(z, attributes) for one vertex of the ground."""
    zt = terrain(x, y)
    zi = island_z(x, y)
    isle = sstep(0.0, 0.06, zi - zt) if zi > -0.2 else 0.0       # (the island's own ground: its colour)
    z = zt
    q = island_q(x, y)
    isle_top = 1.0 - sstep(1.0 - ISLAND_ROUND * 1.1, 1.0 - ISLAND_ROUND * 0.2, q)
    hw = path_half(y)
    e = abs(x - PATH_X) - hw                                       # metres outside the path's edge (< 0 inside)
    yi = ISLAND_Y - ISLAND_R
    ky = sstep(PATH_Y0 - 3.0, PATH_Y0 - 1.0, y) * (1.0 - sstep(yi + 0.2, yi + 0.9, y))
    trough = 0.0
    if ky > 0 and e < TROUGH_W:
        pz = path_level(y)
        k = 1.0 - sstep(0.0, TROUGH_W, e)
        z = z + (pz - z) * k * ky
        trough = (1.0 - sstep(0.0, TROUGH_W, e)) * ky if e > -0.4 else 0.0
    if zi > z:                                                     # (the mound and arms stand over the path's bed)
        trough *= 1.0 - sstep(0.0, 0.08, zi - z)
        z = zi
    d = pond_d(x, y)
    reach = SHORE_WIDTH * (1.0 + SHORE_NEAR * (1.0 - sstep(POND_Y - POND_RY * 0.6, POND_Y, y)))
    shore = 1.0 - sstep(0.0, 1.0, (d - 0.95) / reach) if d > 0 else 1.0
    shore *= 1.0 - isle
    pathd = e if ky > 0.5 else 9.0
    return z, (pathd, (x - PATH_X) / (2 * hw) + 0.5, 2 * hw, shore, trough, isle, isle_top)


ATTRS = ("pathd", "pathu", "pathw", "shore", "trough", "isle", "isle_top")


def build_ground():
    rows, cols = 520, 440
    y0, y1 = 1.5, 260.0
    amax = math.radians(58.0)
    verts, faces = [], []
    vals = {k: [] for k in ATTRS}
    for i in range(rows + 1):
        y = y0 + (y1 - y0) * (i / rows) ** 2.2
        for j in range(cols + 1):
            a = -amax + 2 * amax * j / cols
            x = CAM_X + y * math.tan(a)
            z, at = ground_point(x, y)
            verts.append((x, y, z))
            for k, v in zip(ATTRS, at):
                vals[k].append(v)
    w = cols + 1
    for i in range(rows):
        for j in range(cols):
            a = i * w + j
            faces.append((a, a + 1, a + w + 1, a + w))
    me = bpy.data.meshes.new("ground")
    me.from_pydata(verts, [], faces)
    me.update()
    for k in ATTRS:
        at = me.attributes.new(k, "FLOAT", "POINT")
        at.data.foreach_set("value", vals[k])
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    ob = link(bpy.data.objects.new("ground", me))
    me.materials.append(ground_material())
    return ob


def build_water():
    me = bpy.data.meshes.new("water")
    bm = bmesh.new()
    bmesh.ops.create_grid(bm, x_segments=1, y_segments=1, size=1.0)
    for v in bm.verts:
        v.co.x = POND_X + v.co.x * POND_RX * 1.6
        v.co.y = POND_Y + v.co.y * POND_RY * 1.6
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new("water", me))
    me.materials.append(water_material())
    return ob


def build_lamp():
    """The little light: a very thin warm stick on the island's top, and a point lamp above it (not seen itself)."""
    top = island_z(ISLAND_X, ISLAND_Y)
    r, h = LAMP_STICK
    fm = bpy.data.meshes.new("lamp_stick")
    bm = bmesh.new()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=8, radius1=r, radius2=r * 0.7, depth=h)
    for v in bm.verts:
        v.co.z += top + h * 0.5 - 0.02
        v.co.x += ISLAND_X
        v.co.y += ISLAND_Y
    bm.to_mesh(fm)
    bm.free()
    fo = link(bpy.data.objects.new("lamp_stick", fm))
    fo.pass_index = 7                     # (kept out of the compositor's glow)
    mm, n = new_material("lamp_stick")
    out = n.new("ShaderNodeOutputMaterial")
    n.t.links.new(n.emit(S(LAMP_COLOUR), LAMP_GLOW), out.inputs["Surface"])
    fm.materials.append(mm)
    fo.visible_shadow = False
    li = bpy.data.lights.new("lamp", "POINT")
    li.energy = LAMP_POWER
    li.color = LAMP_COLOUR
    li.shadow_soft_size = 0.05
    lo = link(bpy.data.objects.new("lamp", li))
    lo.location = (ISLAND_X, ISLAND_Y, top + LAMP_HEIGHT)
    for vis in ("visible_camera", "visible_glossy"):
        if hasattr(lo, vis):
            setattr(lo, vis, False)


# ================================================================ materials
def violet(c, k):
    p = (c[0] + 0.5 * (c[2] - c[0]), c[1] * 0.85, c[2])
    return tuple(a + (b - a) * k for a, b in zip(c, p))


def ground_material():
    m, n = new_material("ground")
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    pos = geo.outputs["Position"]
    p = n.sep(pos)
    lp = n.new("ShaderNodeLightPath")
    camr = lp.outputs["Is Camera Ray"]
    # the ground's colour: two tones in big soft patches, leaning to violet
    patch = n.math("MULTIPLY", n.ramp(n.noise(pos, 0.09, 3.0), 0.38, 0.65), GROUND_VARIATION)
    col = n.mixc(patch, S(violet(GROUND_COLOUR, GROUND_PURPLE)), S(violet(GROUND_COLOUR2, GROUND_PURPLE)))
    # pebbles at the lower left
    pm, _ = dots(n, pos, PEBBLE_SCALE, PEBBLE_DENSITY, (PEBBLE_SIZE * 0.6, PEBBLE_SIZE * 1.3, 1.5), seed_ofs=11.0)
    x0, x1, y0, y1 = PEBBLE_REGION
    reg = n.math("MULTIPLY", n.math("MULTIPLY", n.ramp(p["X"], x0, x0 + 2.0), n.ramp(p["X"], x1, x1 - 1.5)),
                 n.math("MULTIPLY", n.ramp(p["Y"], y0, y0 + 1.0), n.ramp(p["Y"], y1, y1 - 3.0)))
    # ---- the path: flush stones, ragged sandy edges, faint joints
    pathd, pathu, pathw = n.attr("pathd"), n.attr("pathu"), n.attr("pathw")
    ragged = n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 1.3, 3.0), 0.5), 2.0 * PATH_EDGE_NOISE)
    pmask = n.ramp(n.math("ADD", pathd, ragged), 0.04, -0.06)
    if PATH_SAND > 0:
        sand = n.ramp(n.noise(pos, 0.9, 3.0, stretch=(1.6, 1.0, 1.0)), 0.72 - 0.25 * PATH_SAND, 0.78 - 0.25 * PATH_SAND)
        pmask = n.math("MULTIPLY", pmask, n.math("SUBTRACT", 1.0, sand))
    yw = n.math("ADD", p["Y"], n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 0.35, 1.0), 0.5), 0.6))
    rowf = n.math("DIVIDE", yw, STONE_ROW)
    row = n.math("FLOOR", rowf)
    fy = n.math("FRACT", rowf)
    dyrow = n.math("MULTIPLY", n.math("MINIMUM", fy, n.math("SUBTRACT", 1.0, fy)), STONE_ROW)
    cu_raw = n.math("ADD", n.math("MULTIPLY", pathu, STONE_ACROSS), n.white(row))
    cu = n.math("FRACT", cu_raw)
    dxcol = n.math("MULTIPLY", n.math("MINIMUM", cu, n.math("SUBTRACT", 1.0, cu)), n.math("DIVIDE", pathw, STONE_ACROSS))
    dseam = n.math("MINIMUM", dyrow, dxcol)
    seam = n.ramp(dseam, STONE_GAP, STONE_GAP * 0.3)
    stone_id = n.math("ADD", n.math("MULTIPLY", row, 7.13), n.math("FLOOR", cu_raw))
    svar = n.math("SUBTRACT", 1.0, n.math("MULTIPLY", n.white(stone_id), STONE_VAR))
    scol = n.scale(S(STONE_COLOUR), n.math("MULTIPLY", svar, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", seam, STONE_SEAM_DARK))))
    col = n.mixc(pmask, col, scol)
    col = n.mixc(n.math("MULTIPLY", n.math("MULTIPLY", pm, reg), n.math("SUBTRACT", 1.0, pmask)), col, S(PEBBLE_COLOUR))
    # ---- the island's own ground: pale on top, darker at the rim
    isle, top = n.attr("isle"), n.attr("isle_top")
    icol = n.scale(S(ISLAND_COLOUR), n.math("ADD", ISLAND_EDGE_DARK, n.math("MULTIPLY", top, 1.0 - ISLAND_EDGE_DARK)))
    col = n.mixc(n.math("MULTIPLY", isle, n.math("SUBTRACT", 1.0, pmask)), col, icol)
    # ---- darker: the wet shore, the trough beside the path
    shore, trough = n.attr("shore"), n.attr("trough")
    dark = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.math("MULTIPLY", shore, SHORE_DARK)),
                  n.math("SUBTRACT", 1.0, n.math("MULTIPLY", n.math("MULTIPLY", trough, n.math("SUBTRACT", 1.0, pmask)), TROUGH_DARK)))
    col = n.scale(col, dark)
    bs = n.new("ShaderNodeBsdfPrincipled")
    n.link(col, bs.inputs["Base Color"])
    bs.inputs["Roughness"].default_value = 1.0
    for nm, v in (("Specular IOR Level", 0.0), ("Sheen Weight", GROUND_SHEEN), ("Sheen Roughness", 0.35)):
        try:
            bs.inputs[nm].default_value = v
        except Exception as e:
            print("[night_lake] principled:", nm, e)
    try:
        bs.inputs["Sheen Tint"].default_value = S((0.45, 0.55, 1.0))
    except Exception:
        pass
    # ---- specks: on ground facing the moon more than flat ground does, and in the bottom strip; few elsewhere
    sm, srnd = dots(n, pos, SPARK_SCALE, SPARK_DENSITY, (SPARK_SIZE * 0.5, SPARK_SIZE * 1.1, 2.0))
    flat = math.sin(math.radians(MOON_EL))
    facing = n.ramp(n.math("SUBTRACT", n.dot(geo.outputs["Normal"], sky_dir(MOON_AZ, MOON_EL)), flat), 0.0, max(0.005, SPARK_FACING))
    cam = n.new("ShaderNodeCameraData")
    vd = cam.outputs["View Distance"]
    strip = n.ramp(vd, SPARK_STRIP + 1.5, SPARK_STRIP)
    where = n.math("MAXIMUM", facing, strip)
    k = n.math("ADD", 1.0 - SPARK_MOON, n.math("MULTIPLY", where, SPARK_MOON))
    k = n.math("MULTIPLY", k, n.math("SUBTRACT", 1.0, n.math("MAXIMUM", n.math("MULTIPLY", pmask, 0.8), shore)))
    fade = n.ramp(vd, SPARK_FADE[1], SPARK_FADE[0])
    s = n.math("MULTIPLY", n.math("MULTIPLY", sm, k), n.math("MULTIPLY", fade, camr))
    s = n.math("MULTIPLY", s, n.math("ADD", 0.4, n.math("MULTIPLY", srnd, 0.6)))
    em = n.scale(S(SPARK_COLOUR), n.math("MULTIPLY", s, SPARK_BRIGHT))
    pgl = n.math("MULTIPLY", n.math("MULTIPLY", n.math("MULTIPLY", pm, reg), PEBBLE_BRIGHT), camr)
    em = n.addc(em, n.scale(S(PEBBLE_COLOUR), n.math("MULTIPLY", pgl, n.math("SUBTRACT", 1.0, pmask))))
    if GROUND_RIM > 0:
        lw = n.new("ShaderNodeLayerWeight")
        lw.inputs["Blend"].default_value = 0.5
        rim = n.ramp(lw.outputs["Facing"], 1.0 - GROUND_RIM_WIDTH, 1.0)
        # only on slopes (the crests), not on flat ground seen at a grazing angle far off
        rim = n.math("MULTIPLY", rim, n.ramp(n.sep(geo.outputs["Normal"])["Z"], 0.997, 0.975))
        rim = n.math("MULTIPLY", n.math("MULTIPLY", rim, GROUND_RIM), camr)
        em = n.addc(em, n.scale(S(GROUND_RIM_COLOUR), rim))
    n.link(em, bs.inputs["Emission Color"])
    bs.inputs["Emission Strength"].default_value = 1.0
    n.t.links.new(bs.outputs[0], out.inputs["Surface"])
    return m


def water_material():
    m, n = new_material("water")
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    pos = geo.outputs["Position"]
    # the mirror (still by default: WAVE_AMP 0)
    chop = n.noise(pos, RIPPLE_SCALE, RIPPLE_DETAIL, stretch=(1.0 / RIPPLE_STRETCH, 1.0, 1.0))
    wv = n.new("ShaderNodeTexWave", wave_type="BANDS", bands_direction="Y", wave_profile="SIN")
    wv.inputs["Scale"].default_value = WAVE_SCALE
    wv.inputs["Distortion"].default_value = WAVE_DISTORT
    wv.inputs["Detail"].default_value = 2.0
    n.link(pos, wv.inputs["Vector"])
    hgt = n.math("ADD", n.math("MULTIPLY", wv.outputs["Fac"], WAVE_AMP), n.math("MULTIPLY", chop, RIPPLE_AMP))
    bump = n.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = 1.0
    bump.inputs["Distance"].default_value = 1.0
    n.link(hgt, bump.inputs["Height"])
    gl = n.new("ShaderNodeBsdfGlossy")
    gl.inputs["Roughness"].default_value = WATER_ROUGH
    gl.inputs["Color"].default_value = (WATER_REFLECT, WATER_REFLECT, WATER_REFLECT, 1.0)
    n.link(bump.outputs["Normal"], gl.inputs["Normal"])
    fr = n.new("ShaderNodeFresnel")
    fr.inputs["IOR"].default_value = 1.333
    n.link(bump.outputs["Normal"], fr.inputs["Normal"])
    body = n.new("ShaderNodeBsdfDiffuse")
    body.inputs["Color"].default_value = S(WATER_COLOUR)
    mix = n.new("ShaderNodeMixShader")
    n.link(fr.outputs[0], mix.inputs[0])
    n.t.links.new(body.outputs[0], mix.inputs[1])
    n.t.links.new(gl.outputs[0], mix.inputs[2])
    sh = mix.outputs[0]
    # ---- the moonlight broken on the water, painted: placed by the direction the camera looks at the point
    vi = n.sep(geo.outputs["Incoming"])            # (towards the eye: the view direction is its negative)
    vx, vy = n.math("MULTIPLY", vi["X"], -1.0), n.math("MULTIPLY", vi["Y"], -1.0)
    az = n.math("MULTIPLY", n.math("ARCTAN2", vx, vy), 57.29578)
    hl = n.math("SQRT", n.math("ADD", n.math("MULTIPLY", vx, vx), n.math("MULTIPLY", vy, vy)))
    dep = n.math("MULTIPLY", n.math("ARCTAN2", vi["Z"], hl), 57.29578)       # degrees below level
    a0, a1 = GLINT_AZ
    d0, d1 = GLINT_DEP
    sa, sd = GLINT_SOFT * (a1 - a0) * 0.5, GLINT_SOFT * (d1 - d0) * 0.5
    region = n.math("MULTIPLY", n.math("MULTIPLY", n.ramp(az, a0, a0 + sa), n.ramp(az, a1, a1 - sa)),
                    n.math("MULTIPLY", n.ramp(dep, d0, d0 + sd), n.ramp(dep, d1, d1 - sd)))
    da = n.math("SUBTRACT", az, GLINT_PEAK[0])
    dd = n.math("MULTIPLY", n.math("SUBTRACT", dep, GLINT_PEAK[1]), 1.6)
    r2 = n.math("DIVIDE", n.math("ADD", n.math("MULTIPLY", da, da), n.math("MULTIPLY", dd, dd)), GLINT_PEAK_W * GLINT_PEAK_W)
    peak = n.math("EXPONENT", n.math("MULTIPLY", r2, -1.0))
    region = n.math("MULTIPLY", region, n.math("ADD", GLINT_EVEN, n.math("MULTIPLY", peak, 1.0 - GLINT_EVEN)))
    sw = n.new("ShaderNodeTexWave", wave_type="BANDS", bands_direction="Y", wave_profile="SIN")
    sw.inputs["Scale"].default_value = GLINT_STREAK_SCALE
    sw.inputs["Distortion"].default_value = GLINT_STREAK_DISTORT
    sw.inputs["Detail"].default_value = 2.0
    sw.inputs["Detail Scale"].default_value = 1.5
    n.link(pos, sw.inputs["Vector"])
    streak = n.ramp(sw.outputs["Fac"], GLINT_STREAK_CUT, min(1.0, GLINT_STREAK_CUT + 0.35))
    dash = n.ramp(n.noise(pos, 0.7, 2.0, stretch=(0.5, 3.0, 1.0)), 0.5 - 0.3 * GLINT_BREAK, 0.5 + 0.1 * GLINT_BREAK)
    streak = n.math("MULTIPLY", streak, n.math("ADD", 1.0 - GLINT_BREAK, n.math("MULTIPLY", dash, GLINT_BREAK)))
    g = n.math("MULTIPLY", region, n.math("ADD", GLINT_FILL, n.math("MULTIPLY", streak, 1.0 - GLINT_FILL)))
    lp = n.new("ShaderNodeLightPath")
    g = n.math("MULTIPLY", n.math("MULTIPLY", g, GLINT_BRIGHT), lp.outputs["Is Camera Ray"])
    add = n.new("ShaderNodeAddShader")
    n.t.links.new(sh, add.inputs[0])
    n.t.links.new(n.emit(S(GLINT_COLOUR), g), add.inputs[1])
    n.t.links.new(add.outputs[0], out.inputs["Surface"])
    return m


# ================================================================ world, lights, camera
def world():
    w = bpy.data.worlds.new("night")
    w.use_nodes = True
    t = w.node_tree
    t.nodes.clear()
    n = N(t)
    out = n.new("ShaderNodeOutputWorld")
    bg = n.new("ShaderNodeBackground")
    tc = n.new("ShaderNodeTexCoord")
    nd = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
    n.link(tc.outputs["Generated"], nd.inputs[0])
    d = nd.outputs[0]
    p = n.sep(d)
    # the sky's colour: horizon -> top, darker and more violet to the left, paler low under the moon
    sky = n.mixc(n.ramp(p["Z"], 0.0, 0.7), S(SKY_HORIZON), S(SKY_TOP))
    left = n.math("MULTIPLY", n.ramp(p["X"], 0.15, -0.75), SKY_LEFT_AMOUNT)
    sky = n.mixc(left, sky, S(SKY_LEFT))
    mh = sky_dir(MOON_AZ, 0.0)
    g = n.math("POWER", n.math("MAXIMUM", n.dot(d, mh), 0.0), SKY_GLOW_SHARP)
    g = n.math("MULTIPLY", g, n.ramp(p["Z"], SKY_GLOW_HEIGHT, 0.0))
    sky = n.addc(sky, n.scale(S(SKY_GLOW), g))
    # stars: cool everywhere (giving way in the warm cluster), warm in the cluster; fewer near the horizon
    low = n.ramp(p["Z"], STAR_LOW_FADE[0], STAR_LOW_FADE[1])
    wd = sky_dir(WARM_AZ, WARM_EL)
    cw = n.ramp(n.dot(d, wd), math.cos(math.radians(WARM_RADIUS)), math.cos(math.radians(WARM_RADIUS * (1 - WARM_SOFT))))
    mr = 1e-3
    cool, crnd = dots(n, d, STAR_SCALE, STAR_DENSITY, (STAR_SIZE[0] * mr * STAR_SCALE, STAR_SIZE[1] * mr * STAR_SCALE, STAR_SIZE_POW))
    cool = n.math("MULTIPLY", cool, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", cw, WARM_REPLACE)))
    cool = n.math("MULTIPLY", n.math("MULTIPLY", cool, low), n.math("ADD", 0.35, n.math("MULTIPLY", crnd, 0.65)))
    warm, wrnd = dots(n, d, WARM_SCALE, WARM_DENSITY, (WARM_SIZE[0] * mr * WARM_SCALE, WARM_SIZE[1] * mr * WARM_SCALE, 1.6), seed_ofs=5.0)
    warm = n.math("MULTIPLY", n.math("MULTIPLY", warm, cw), n.math("ADD", 0.4, n.math("MULTIPLY", wrnd, 0.6)))
    stars = n.addc(n.scale(S(STAR_COLOUR), n.math("MULTIPLY", cool, STAR_BRIGHT)),
                   n.scale(S(WARM_COLOUR), n.math("MULTIPLY", warm, WARM_BRIGHT)))
    # the moon: a disc with a disc bitten out of it, and a faint halo
    md = sky_dir(MOON_AZ, MOON_EL)
    right = md.cross(Vector((0, 0, 1))).normalized()
    up = right.cross(md).normalized()
    R = math.radians(MOON_RADIUS)
    ca = math.radians(MOON_CUT_ANGLE)
    m2 = (md + (right * math.cos(ca) + up * math.sin(ca)) * math.tan(R * MOON_CUT_OFFSET)).normalized()
    a1 = n.dot(d, md)
    disc = n.ramp(a1, math.cos(R * 1.06), math.cos(R * 0.94))
    Rc = R * MOON_CUT_SIZE
    bite = n.ramp(n.dot(d, m2), math.cos(Rc * 1.04), math.cos(Rc * 0.96))
    moon = n.math("MULTIPLY", disc, n.math("SUBTRACT", 1.0, bite))
    halo = n.math("MULTIPLY", n.math("POWER", n.math("MAXIMUM", a1, 0.0), 4000.0), MOON_HALO)
    moonc = n.scale(S(MOON_COLOUR), n.math("ADD", n.math("MULTIPLY", moon, MOON_BRIGHT), halo))
    lp = n.new("ShaderNodeLightPath")
    seen = n.addc(sky, n.scale(n.addc(stars, moonc), lp.outputs["Is Camera Ray"]))
    lit = n.new("ShaderNodeMix", data_type="RGBA", blend_type="MULTIPLY")
    lit.inputs[0].default_value = 1.0
    n.link(sky, lit.inputs[6])
    lit.inputs[7].default_value = (SKY_LIGHT_COLOUR[0] / max(SKY_LIGHT_COLOUR), SKY_LIGHT_COLOUR[1] / max(SKY_LIGHT_COLOUR),
                                   SKY_LIGHT_COLOUR[2] / max(SKY_LIGHT_COLOUR), 1.0)
    litc = n.scale(lit.outputs[2], SKY_LIGHT)
    see_k = n.math("MAXIMUM", lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"])
    col = n.mixc(see_k, litc, seen)
    n.link(col, bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 1.0
    t.links.new(bg.outputs[0], out.inputs["Surface"])
    bpy.context.scene.world = w
    return w


def moonlight():
    l = bpy.data.lights.new("moon", "SUN")
    l.energy = MOON_LIGHT
    l.color = MOON_LIGHT_COLOUR
    l.angle = math.radians(MOON_LIGHT_ANGLE)
    o = link(bpy.data.objects.new("moon", l))
    o.rotation_euler = sky_dir(MOON_AZ, MOON_EL).to_track_quat("Z", "Y").to_euler()
    if hasattr(o, "visible_glossy"):
        o.visible_glossy = False           # (no hard moon blob in the mirror: the moonlight on the water is GLINT)
    return o


def camera():
    c = bpy.data.cameras.new("cam")
    c.lens = CAM_LENS
    c.sensor_width = 36.0
    c.sensor_fit = "HORIZONTAL"
    c.clip_start = 0.1
    c.clip_end = 2000.0
    o = link(bpy.data.objects.new("cam", c))
    o.location = (CAM_X, 0.0, CAM_H)
    o.rotation_euler = (math.radians(90.0 + CAM_PITCH), 0.0, math.radians(-CAM_YAW))
    bpy.context.scene.camera = o
    return o


def render_settings():
    sc = bpy.context.scene
    r = sc.render
    r.engine = "CYCLES"
    r.resolution_x = args.res
    r.resolution_y = int(round(args.res / ASPECT))
    r.resolution_percentage = 100
    r.image_settings.file_format = "PNG"
    r.image_settings.color_mode = "RGB"
    r.image_settings.color_depth = "8"
    c = sc.cycles
    try:
        cp = bpy.context.preferences.addons["cycles"].preferences
        cp.compute_device_type = "OPTIX"
        cp.get_devices()
        for dv in cp.devices:
            dv.use = True
        c.device = "GPU"
    except Exception as e:
        print("[night_lake] no GPU:", e)
    c.samples = SAMPLES
    c.use_adaptive_sampling = True
    c.adaptive_threshold = 0.01
    c.use_denoising = True
    c.max_bounces = 6
    c.diffuse_bounces = 2
    c.glossy_bounces = 2
    c.caustics_reflective = False
    c.caustics_refractive = False
    c.sample_clamp_indirect = 4.0
    c.filter_width = 1.2
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = EXPOSURE
    # compositor: a soft glow round the brightest points (no spikes), the lamp's stick kept out of it
    r.use_compositing = True
    bpy.context.view_layer.use_pass_object_index = True
    g = bpy.data.node_groups.new("night_post", "CompositorNodeTree")
    g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    rl = g.nodes.new("CompositorNodeRLayers")
    rl.scene = sc
    last = rl.outputs["Image"]
    if STAR_GLOW > 0:
        src = last
        try:
            idm = g.nodes.new("CompositorNodeIDMask")
            if "Index" in idm.inputs:
                idm.inputs["Index"].default_value = 7
            else:
                idm.index = 7
            g.links.new(rl.outputs["Object Index"] if "Object Index" in rl.outputs else rl.outputs["IndexOB"], idm.inputs[0])
            bl = g.nodes.new("CompositorNodeBlur")
            bl.inputs["Size"].default_value = (4, 4)
            g.links.new(idm.outputs[0], bl.inputs["Image"])
            cut = g.nodes.new("ShaderNodeMix")
            cut.data_type = "RGBA"
            cut.clamp_factor = True
            g.links.new(bl.outputs[0], cut.inputs[0])
            g.links.new(last, cut.inputs[6])
            cut.inputs[7].default_value = (0, 0, 0, 1)
            src = cut.outputs[2]
        except Exception as e:
            print("[night_lake] lamp kept in the glow (no index mask):", e)
        gl = g.nodes.new("CompositorNodeGlare")
        for nm, val in (("Type", "Fog Glow"), ("Quality", "High"), ("Threshold", 0.4), ("Smoothness", 0.5),
                        ("Strength", STAR_GLOW), ("Size", STAR_GLOW_SIZE), ("Saturation", 1.0)):
            try:
                gl.inputs[nm].default_value = val
            except Exception as e:
                print(f"[night_lake] glare: {nm} not set ({e})")
        g.links.new(src, gl.inputs["Image"])
        # only the glow (glare's picture minus what went in), added over the untouched picture
        sub = g.nodes.new("ShaderNodeMix")
        sub.data_type = "RGBA"
        sub.blend_type = "SUBTRACT"
        sub.inputs[0].default_value = 1.0
        g.links.new(gl.outputs["Image"], sub.inputs[6])
        g.links.new(src, sub.inputs[7])
        ad = g.nodes.new("ShaderNodeMix")
        ad.data_type = "RGBA"
        ad.blend_type = "ADD"
        ad.inputs[0].default_value = 1.0
        g.links.new(last, ad.inputs[6])
        g.links.new(sub.outputs[2], ad.inputs[7])
        last = ad.outputs[2]
    k = int(round(KUWAHARA * args.res / 960.0))
    if k > 0:
        kw = g.nodes.new("CompositorNodeKuwahara")
        kw.inputs["Type"].default_value = "Anisotropic"
        kw.inputs["Size"].default_value = k
        g.links.new(last, kw.inputs["Image"])
        last = kw.outputs["Image"]
    go = g.nodes.new("NodeGroupOutput")
    g.links.new(last, go.inputs[0])
    sc.compositing_node_group = g


# ================================================================ run
clear()
render_settings()
world()
moonlight()
camera()
build_ground()
build_water()
build_lamp()
print(f"[night_lake] scene built in {time.time() - T0:.1f} s")

if args.blend:
    os.makedirs(os.path.dirname(os.path.abspath(args.blend)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    print(f"[night_lake] saved {args.blend}")

out = os.path.abspath(args.out)
os.makedirs(os.path.dirname(out), exist_ok=True)
bpy.context.scene.render.filepath = out
T1 = time.time()
bpy.ops.render.render(write_still=True)
print(f"[night_lake] rendered {out} in {time.time() - T1:.1f} s (total {time.time() - T0:.1f} s)")
