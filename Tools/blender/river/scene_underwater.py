"""The stream from under the water (Roma, 2026-11-21: Lulu comes down out of the clouds holding a big flower, falls into the
stream under the lotus roof, sinks a few metres, the flower sinks after him, and he sees the bottom of the boat and swims
up to it; the view is 01_source/reference-for-claude/river/1b917868977b6603f7b81cb6e6854cc4.jpg, the viewpoint only).

    bash Tools/cli/blender.sh --background --python Tools/blender/river/scene_underwater.py -- \
        --out <abs>/Logs/previews/stream_under --blend <abs>/../blender_river/stream_under.blend [--shots under,sink,swim]
        [--res 1600] [--set NAME=VALUE ...]

It is the SAME stream: Tools/blender/river/scene_layers.py is run first, in this Blender, untouched (no new flag in it),
with its own defaults for every leaf, stem, flower, pad, bank and the boat; only its painted stand-ins for light are
turned off (UW_LAYERS_SET below) and it renders nothing. Then, here:
  * the stretch round the boat is dug out to a deep pool (DIG_*): a new bed replaces its ground, every stem that stood on
    the old bed is carried down to the new one, the pads get stems from the bed, reeds left hanging over the deep are
    taken out;
  * an irregular gap is cut in the roof over the pool (GAP_*): every leaf whose navel is inside it goes, with its stem;
  * every material is given a Cycles body (cycles_kit.py): the stream's own colour (its washes, veins, tones, read from
    the material as it was) lit for real: diffuse + translucent thin sheets, a share of tinted see-through on shadow
    rays (a leaf under a leaf is a step darker), real cast shadows, the water's colour mixed in by distance and depth;
  * the water surface is real glass seen from below (Snell's window, the dark mirror round it, a soft ripple bump),
    see-through for light (with a soft caustic pattern), so the sun comes in through the gap;
  * fish, Lulu, the sinking flower, a few wide soft shafts of light, some leaves under the water.

Nothing in Docs/ or Assets/ is touched. Renders: <out>/<shot>.png. See the LOOK block for every number.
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
from mathutils import Euler, Matrix, Vector

HERE = os.path.dirname(os.path.abspath(__file__))
if HERE not in sys.path:
    sys.path.insert(0, HERE)

# ================================================================ the LOOK: every number to tune
# -- the deep pool dug into the stream round the boat
DIG_DEPTH = 8.5             # m: depth of the pool's floor below the water (the old stream is 0.5 deep; the camera is at ~4.5)
DIG_Y = 3.5                 # m along the stream (y): middle of the pool (the boat is at y 1.5)
DIG_LENGTH = 36.0           # m: length of the deep floor, end to end (each end then ramps up over DIG_RAMP)
DIG_RAMP = 7.0              # m: how long the floor takes to come up to the old bed at each end (down = a steep step)
DIG_WIDEN = 12.0          # m: how far past the old shore line the pool reaches on each side (it bites into the bank)
DIG_WALL = 7.0            # m: how wide the pool's side walls are, top to floor (down = steeper walls)
DIG_LUMPS = 0.45            # m: lumps on the floor (slow noise), so it is not a flat tray
STEM_EXT_BANK = 0.08        # share of the plants that stood on the dug-away bank whose stems still reach down to the floor
STEM_EXT_CLEAR = 3.0        # m: no stem carried down this close (across) to the main camera
DIG_WALL_LUMPS = 1.2       # m: bulges and hollows on the side slopes (strongest half-way down), so no wall is a smooth plate
# -- long stems from the dark up to small round leaves on the surface (the target's most telling thing)
STALKS = 55                 # how many
STALK_R = (1.5, 16.0)       # m from the gap centre: nearest and furthest
STALK_IN_GAP = 0.18         # share standing inside the gap (their leaves break the opening's outline), the rest round its edge and out
STALK_EDGE = 0.45           # share in a ring round the gap's edge (0.8..1.35 of its radius)
STALK_CLUSTERS = 9          # they stand in loose clumps round this many points (not evenly, not in a row)
STALK_WIDTH = (0.012, 0.03)  # m: thin far ones .. thick ones
STALK_BEND = 0.10           # how far a stem bows, as a share of its length
STALK_LEAN = 0.12           # how far its top wanders from over its foot, as a share of its length
STALK_PAD_R = (0.3, 0.9)    # m: the round leaf on top
STALK_STAND = 0.2           # share whose leaf stands above the water (0.3..1.4 m up) instead of lying on it
STALK_CLEAR = 2.2           # m: none closer than this to the main camera's line of sight to Lulu, or to the camera
STALK_SEED = 31
# -- the gap in the roof over the pool (where the light comes in and Lulu falls through)
GAP_DX = -3.0               # m: gap centre across the stream, from the boat (+ = the boat's right bank side in x)
GAP_DY = 2.5                # m: gap centre along the stream, from the boat
GAP_R = 7.5              # m: mean radius of the gap
GAP_IRREG = 0.38            # 0..0.6: how ragged its outline is (0 = a circle)
GAP_SEED = 5                # which ragged outline
GAP_REACH = 0.35            # how much of a leaf's radius counts when deciding it is in the gap (0 = navel only: leaves hang in
                            # over the edge; 1 = the whole disc must be outside)
GAP_MIN_Z = 1.0             # m: only leaves (and heads) higher than this are taken out (the pads stay)
# -- the sun and the sky
SUN_ELEV = 63.0             # degrees above the horizon (high: it comes down through the gap)
SUN_AZ = 8.0                # degrees from +y (straight up the stream, where the cameras look: against the light), + = towards +x
SUN_STRENGTH = 4.5          # W/m2 (Cycles sun): a white diffuse face square to it shows ~ this / pi
SUN_ANGLE = 2.0             # degrees: how soft the shadows are
SUN_COLOUR = (1.0, 0.95, 0.80)
SKY_COLOUR = (0.72, 0.90, 0.95)     # the sky (as on screen): what lights the scene from above
SKY_LIGHT = 0.2          # how strongly the sky lights things
OPENING = 2.8            # how bright the sky is where it is SEEN through the water's surface (the opening): the brightest thing
OPENING_COLOUR = (0.82, 0.98, 0.95) # its colour, as on screen
# -- the water
WATER_SHALLOW = (0.02, 0.32, 0.42) # the water's own colour just under the surface (as on screen)
WATER_DEEP = (0.004, 0.07, 0.14) # ... and at the floor / far off: deep pure blue-green, never grey
WATER_GLOW = (0.40, 0.90, 0.88)    # added towards the sun's direction (the bright haze round where the light comes in)
GLOW = 0.5               # how strong that haze is (0 = none)
GLOW_WIDTH = 0.28        # 0..1: how wide the haze is round the sun's direction (up = wider)
VISIBILITY = 9.0         # m: distance at which ~63 % of a thing's colour has gone into the water's colour (down = murkier)
FOG_DEPTH = 8.0             # m: depth over which the water's colour goes from WATER_SHALLOW to WATER_DEEP
DEPTH_DARKEN = 0.65      # 0..1: how much darker a thing's own colour is at the floor than at the surface (light used up)
WATER_IOR = 1.333           # the surface from below: real refraction (Snell's window, the mirror round it). 1.0 = no window
WATER_ROUGH = 0.08       # roughness of the surface
RIPPLE = 0.5             # strength of the soft ripple bump (breaks the window's edge into ripples)
RIPPLE_SCALE = 0.20         # size of the ripples (up = smaller)
CAUSTIC = 0.35              # 0..1: soft net of light the surface lays on what is under it (0 = even light)
CAUSTIC_SCALE = 0.7         # its size (up = smaller cells)
SURFACE_FOG = True          # True = the water's colour is laid over what is seen through the surface, by the distance to it
SURFACE_MIRROR_FOG = 0.9    # 0..1: how far the mirror round the window is covered by the deep colour (0 = what it reflects
                            # shows fully: pale spikes of reflected stems; 1 = a plain dark ring)
SURFACE_DEEP_AT = 0.7   # 0..0.9: looking at the surface flatter than this (|cos| of the angle to the vertical), the water
                            # between is the deep colour; steeper, the pale one (up = the dark ring round the window wider)
# -- the leaves, stems, flowers as thin sheets (PAINTERLY_RECIPE 9.2)
LEAF_TRANS = 0.72           # 0..1: share of the light that comes through a leaf (translucent) against what it reflects
LEAF_TRANS_TINT = (0.80, 0.92, 0.22)  # the colour the light takes going through a leaf (as on screen): saturated warm yellow-green
LEAF_TRANS_MIX = 0.55       # 0..1: how far the light through goes to LEAF_TRANS_TINT from the leaf's own colour
LEAF_TRANS_GAIN = 1.5     # brightness of the light through
LEAF_VEINS = 18             # how many dark veins fan round a leaf (lit-through side)
LEAF_VEIN_DARK = 0.55       # 0..1: how dark the veins are in the light through (0 = none)
LEAF_VEIN_WIDTH = 0.06      # 0..0.5: their width (share of the gap between two veins)
LEAF_SHADOW_PASS = 0.15   # 0..1: share of the light a leaf lets through on shadow rays (0 = black shadows; up = paler)
LEAF_SHADOW_TINT = (0.70, 0.95, 0.35) # colour of that light (as on screen)
STEM_TRANS = 0.45           # the same for stems
FLOWER_TRANS = 0.80         # ... for petals (the lotus heads and the sinking flower)
FLOWER_TRANS_TINT = (1.0, 0.55, 0.45)
FLOWER_SHADOW_PASS = 0.55   # (PAINTERLY_RECIPE 9.2: 0.55 pink see-through on shadow rays)
FLOWER_SHADOW_TINT = (1.0, 0.55, 0.55)
# -- the floor
BED_COLOUR = (0.30, 0.38, 0.26)     # the floor's own colour (as on screen), before the water's colour is laid over it
BED_COLOUR2 = (0.20, 0.30, 0.24)    # its second colour, in slow patches
BOAT_TURN = 40.0            # degrees the boat (and its oars) is swung about its middle from lying along the stream (0 = as
                            # scene_layers.py moors it: from the main camera then it is seen end-on, a short pointed plate)
BOAT_RIM = 0.25            # a warm orange edge on the boat where it is seen edge-on (a painted rim; 0 = off)
# -- the light shafts (wide soft bands from the gap down into the water)
BEAMS = 1.0                 # 0..1: strength of the light shafts drawn in the compositor (Glare, Sun Beams) from the opening
                            # (0 = none). They are the bright opening dragged out in rays, added back over the dark water
BEAMS_LENGTH = 0.8         # 0..1: how far the rays reach across the picture
BEAMS_THRESHOLD = 1.2      # only pixels brighter than this give rays (up = only the core of the opening; down = leaves too)
BEAMS_SMOOTH = 0.3          # 0..1: how soft that threshold is
BEAMS_JITTER = 0.0          # 0..1: breaks the rays up a little (soft unevenness, not specks)
BEAMS_TINT = (0.45, 1.0, 0.92)     # their colour, as on screen
BEAMS_ADD = 0.75            # how much of the rays is added over the picture (after the hole; up to ~2)
BEAMS_HOLE = 0.40           # size of the soft round hole kept free of rays round their centre (share of the picture's height;
                            # 0 = none: the rays then wash Lulu and the flower in the opening grey)
BEAMS_BLUR = 0.008          # blur of the rays (share of the picture's width): Sun Beams alone leaves fine hatched lines
BEAMS_HOLE_SOFT = 0.06     # blur of the hole's edge (share of the picture's width)
BEAMS_CENTER = None        # (x, y) on screen, 0..1 from the bottom left; None = where the bent sun is (the opening's heart)
SHAFTS = 0               # how many (0 = none)
SHAFT_WIDTH = (0.8, 2.0)  # m: width range
SHAFT_LENGTH = 5.5         # m: how far down they reach before fading out
SHAFT_STRENGTH = 0.5     # how much light they add (emission, additive)
SHAFT_COLOUR = (0.75, 1.0, 0.92)
SHAFT_FALLOFF = 3.0         # how fast a shaft fades going down (exponential; up = only a glow just under the surface)
SHAFT_SEED = 3
SHAFT_FAN = 14.0            # degrees: how far the shafts' directions spread round the bent sun (they fan out from the opening)
SHAFT_SPREAD = 1.0         # how much wider a shaft is at its foot than at the surface (1 = twice as wide)
SHAFT_SOFT_TOP = 0.12       # share of a shaft's length under the water over which it still fades in (0 = full at the surface:
                            # a hard top edge at the window's rim, as refraction hides the part above)
SHAFT_ABOVE = 5.0          # m: how high above the water each shaft starts (fading in), seen through the surface (0 = none)
SHAFT_FROM = 0.75          # share of the gap's radius their tops are scattered over (their tops touch the surface)
# -- life
BIG_FISH = 3                # big fish (0.4..0.6 m)
SMALL_FISH = 22                 # small fish, loosely spread in a few drifts
SMALL_FISH_SIZE = (0.16, 0.24)  # m: their length (much smaller and they read as specks, which TASTE forbids)
BIG_FISH_SIZE = (0.45, 0.6)     # m: the big ones
FISH_COLOUR = (0.05, 0.16, 0.17)    # silhouettes (as on screen), deep
FISH_SEED = 11
FISH_DIST = 6.5             # (old placement, used only when BIG_FISH_AT is None)
BIG_FISH_AT = ((60, 76), (-32, 32), (3.0, 5.0))   # big fish, seen from the main camera: elevation range (deg), azimuth range
                            # from its axis (deg), distance range (m): against the edge of the opening, close enough to read
SMALL_SCHOOLS = 2           # loose schools of small fish inside the opening
SMALL_SCHOOL_AT = ((70, 84), (-22, 22), (7.0, 9.5))   # where each school's middle is, the same way
BUBBLES = 0                 # a few bubbles near Lulu (0 = none, the default)
UW_LEAVES = 14              # leaves under the water (on short stems from the floor, and drifting low)
UW_SEED = 21
UWL_COUNT = 38             # young leaves under the water, placed in the main camera's view (the lower half of the picture)
UWL_DEPTH = (1.0, 6.0)      # m under the surface
UWL_SIZE = (0.10, 0.34)   # m radius range (near ones the big end)
UWL_CLUSTERS = 6            # clumps they gather in
UWL_SPREAD = 5.0            # degrees: how far a leaf strays from its clump's direction
UWL_ELEV = (22.0, 50.0)     # degrees above the main camera's horizon where they are seen (its picture spans ~20..84)
UWL_AZ = (-45.0, 45.0)      # degrees left/right of its axis
UWL_DIST = (2.5, 16.0)      # m from the camera
UWL_CLEAR = 1.0             # m: kept off the camera's lines of sight to Lulu, the flower and the boat
UWL_SEED = 41
UWL_DIM = 0.35              # their own colour and the light through them x this (near ones read as dark silhouettes; 1 = as bright
                            # as the leaves above the water)
UW_LEAF_CLEAR = 4.0        # m: no leaf under the water closer than this to a camera or to Lulu
DROP_UNDERWATER_DETAILS = True  # True = reeds and grass standing in the water are taken out (from below: a pale fence of blades)
SHOW_FLOATS = False        # the fallen petals and duckweed lying on the water (from below: specks): off
# -- Lulu and the flower
LULU_POS = (0.4, -2.3, -2.5)       # m from the gap centre (x, y) and depth (z) of Lulu's feet
LULU_TURN = 8.0             # degrees: which way he faces (0 = up the stream, away from the cameras; his back to them)
LULU_TILT = 28.0            # degrees: how far he leans back to look up
FLOWER_POS = (1.0, -2.6, -1.4)       # m: the flower head, from the gap centre and depth
FLOWER_TILT = (35.0, -20.0)         # degrees: its lean (about x, about y); it sinks head first, tipped
FLOWER_HEAD = 0.9           # m across the head
FLOWER_STEM = 1.7           # m of stem
FLOWER_COLOUR = (0.97, 0.36, 0.30)  # coral (as on screen)
LULU_AT = (60.0, -6.0, 5.8)         # Lulu placed from the main camera: elevation (deg), azimuth from its axis (deg), distance (m)
                                    # to his middle; None = LULU_POS. (~1/7 of the picture's height, inside the opening's lower edge)
FLOWER_AT = (69.0, 5.0, 6.8)        # the flower's head, the same way; None = FLOWER_POS
FLOWER_FACE_CAM = 0.75              # 0..1: how far the head turns its face (the lit-through undersides of the petals) to the camera
LULU_ARMS = 35.0                    # degrees: arms lifted out from the sides, if the model has a rig with arm bones (0 = as it is)
LULU_HEAD_UP = 20.0                 # degrees: head tipped back, the same way
# -- the cameras (positions are from the gap centre; z is depth)
UNDER_POS = (1.2, -8.0, -7.6)
UNDER_PITCH = 52.0        # degrees up
UNDER_YAW = -8.0            # degrees (0 = looking up the stream, + = turned to +x)
UNDER_LENS = 16.0         # mm (36 mm wide sensor)
SINK_BACK = (0.4, -3.6, -1.4)       # from Lulu's feet
SINK_PITCH = 30.0
SINK_YAW = 6.0
SINK_LENS = 24.0
SWIM_DEPTH = -1.0           # m
SWIM_BACK = 5.0             # m behind the boat
SWIM_PITCH = 12.0
SWIM_LENS = 28.0
# -- the picture
EXPOSURE = -0.2           # stops
SAMPLES = 96                # Cycles samples (denoised)
KUWAHARA = 2                # px at 1600 wide (scales with --res): a light brush over the render (0 = none)
UW_LAYERS_SET = [           # what scene_layers.py is told (--set): its painted stand-ins for light off, real light on here
    "DARK=0", "FORM=0", "REFL=0", "GRAIN=0", "SHADE=0", "SUN_PATCH=0", "SUN_THROUGH=0",
]
# ================================================================

ap = argparse.ArgumentParser()
ap.add_argument("--out", required=True, help="folder for the renders (absolute)")
ap.add_argument("--blend", default="", help="where to save the scene (absolute; optional)")
ap.add_argument("--shots", default="under,sink,swim")
ap.add_argument("--res", type=int, default=1600, help="width in pixels (16:9)")
ap.add_argument("--set", action="append", default=[], metavar="NAME=VALUE")
ap.add_argument("--probe", default="", help="x,y;x,y... screen points (0..1, from the top left): print what each camera sees there")
ap.add_argument("--prefix", default="", help="put before each picture's name (e.g. try_ for trial renders, one file per camera)")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
for _kv in args.set:
    _k, _v = _kv.split("=", 1)
    _k = _k.strip()
    if not _k.isupper() or _k not in globals():
        raise SystemExit(f"[underwater] --set: no LOOK number called {_k}")
    globals()[_k] = ast.literal_eval(_v.strip())
    print(f"[underwater] {_k} = {globals()[_k]!r}")
OUT = os.path.abspath(args.out)
os.makedirs(OUT, exist_ok=True)
T0 = time.time()

# ---------------------------------------------------------------- 1. the stream, as scene_layers.py builds it
LAYERS = os.path.join(HERE, "scene_layers.py")
_argv = sys.argv
# (with the painted stand-ins off scene_layers.py writes no file of its own: no sun map, no dark map, no reflection)
sys.argv = [_argv[0], "--", "--out", os.path.join(OUT, "_layers"), "--shots", "none", "--size", str(args.res),
            "--id-pass", "--debug-albedo"]
for _s in UW_LAYERS_SET:
    sys.argv += ["--set", _s]
L = {"__name__": "scene_layers_in_underwater", "__file__": LAYERS}
try:
    with open(LAYERS, encoding="utf-8") as _f:
        exec(compile(_f.read(), LAYERS, "exec"), L)
except SystemExit as _e:                 # (--id-pass ends with sys.exit(0) after its (here empty) loop)
    if _e.code not in (0, None):
        raise
sys.argv = _argv
print(f"[underwater] stream built in {time.time() - T0:.0f} s")

scene = bpy.context.scene
bpy.context.view_layer.material_override = None
centre_x, shore, ground_z = L["centre_x"], L["shore"], L["ground_z"]
BOAT_Y = L["BOAT_Y"]
BX = centre_x(BOAT_Y)
GX, GY = BX + GAP_DX, BOAT_Y + GAP_DY
print(f"[underwater] boat ({BX:.2f}, {BOAT_Y:.2f}); gap centre ({GX:.2f}, {GY:.2f}), stream centre there {centre_x(GY):.2f}")
CAM_U = Vector((GX + UNDER_POS[0], GY + UNDER_POS[1], UNDER_POS[2]))     # the main camera


def from_cam(elev, az, dist):
    """A point seen from the main camera: elevation (deg), azimuth from its axis (deg, + = right), distance (m)."""
    e, y_ = math.radians(elev), math.radians(UNDER_YAW + az)
    return CAM_U + Vector((math.cos(e) * math.sin(y_), math.cos(e) * math.cos(y_), math.sin(e))) * dist


# Lulu's feet and the flower's head
LP = (from_cam(*LULU_AT) - Vector((0, 0, 0.55))) if LULU_AT else Vector((GX + LULU_POS[0], GY + LULU_POS[1], LULU_POS[2]))
FP = from_cam(*FLOWER_AT) if FLOWER_AT else Vector((GX + FLOWER_POS[0], GY + FLOWER_POS[1], FLOWER_POS[2]))
print(f"[underwater] Lulu's feet ({LP.x:.2f}, {LP.y:.2f}, {LP.z:.2f}); flower ({FP.x:.2f}, {FP.y:.2f}, {FP.z:.2f}); camera "
      f"({CAM_U.x:.2f}, {CAM_U.y:.2f}, {CAM_U.z:.2f})")
import cycles_kit as K                    # (this folder)
K.setup(globals())


def smooth(a, b, x):
    t = max(0.0, min(1.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


def lumps(x, y):
    return (math.sin(x * 0.61 + y * 0.23) + math.sin(x * 0.29 - y * 0.53 + 1.7) + 0.6 * math.sin(x * 1.31 + y * 0.97 + 3.1)) / 2.6


def dig_amount(x, y):
    """0 (the old bed / bank) .. 1 (the deep floor)."""
    half_len = DIG_LENGTH * 0.5
    sy = smooth(half_len + DIG_RAMP, half_len, abs(y - DIG_Y))
    if sy <= 0:
        return 0.0
    side = 1 if x >= centre_x(y) else -1
    edge = shore(y, side) + DIG_WIDEN
    sx = smooth(edge, edge - DIG_WALL, abs(x - centre_x(y)))
    return sx * sy


def bed_z(x, y):
    k = dig_amount(x, y)
    g = ground_z(x, y)
    if k <= 0:
        return g
    floor = -DIG_DEPTH + DIG_LUMPS * lumps(x, y)
    z = g + (min(floor, g) - g) * k
    # the side slopes: bulges and hollows, strongest half-way down (k*(1-k)), a slower noise of their own
    w = 4.0 * k * (1.0 - k)
    bulge = (math.sin(x * 0.37 + y * 0.21 + 0.6) + math.sin(x * 0.17 - y * 0.43 + 2.2) + 0.7 * math.sin(x * 0.83 + y * 0.59 + 4.4)) / 2.7
    return min(g, z + DIG_WALL_LUMPS * w * bulge)


# gap outline: radius by angle, ragged
_gr = random.Random(GAP_SEED)
_GAP_H = [(_gr.uniform(0.5, 1.0) / (k ** 0.9), _gr.uniform(0, math.tau)) for k in range(2, 7)]


def gap_radius(a):
    w = sum(amp * math.sin(k * a + ph) for k, (amp, ph) in zip(range(2, 7), _GAP_H))
    return GAP_R * (1.0 + GAP_IRREG * w / 1.6)


def in_gap(x, y, reach=0.0):
    dx, dy = x - GX, y - GY
    return math.hypot(dx, dy) - reach < gap_radius(math.atan2(dy, dx))


# ---------------------------------------------------------------- 2. what is not wanted from below
for nm in ("water_rings", "ripples", "goldfish", "fish", "light_shafts", "lights", "strokes", "ground"):
    ob = bpy.data.objects.get(nm)
    if ob:
        ob.hide_render = True
        ob.hide_viewport = True
if not SHOW_FLOATS and bpy.data.objects.get("on_the_water"):
    bpy.data.objects["on_the_water"].hide_render = True


def lid_groups(ob):
    """{lid: (centre, radius, max z)} of the faces of a batch (every face knows which leaf it is, --id-pass)."""
    me = ob.data
    att = me.attributes.get("lid")
    if att is None:
        return {}
    acc = {}
    for p, a in zip(me.polygons, att.data):
        c = p.center
        e = acc.setdefault(a.value, [Vector((0, 0, 0)), 0, -1e9, []])
        e[0] += c
        e[1] += 1
        e[2] = max(e[2], c.z)
        e[3].append(c)
    out = {}
    for k, (s, n, zmax, cs) in acc.items():
        cen = s / n
        out[k] = (cen, max((c - cen).length for c in cs), zmax)
    return out


def delete_faces(ob, test):
    """Deletes the faces f of a mesh object for which test(lid, centre) is True. Returns how many."""
    bm = bmesh.new()
    bm.from_mesh(ob.data)
    lay = bm.faces.layers.int.get("lid")
    gone = [f for f in bm.faces if test(f[lay] if lay else 0, f.calc_center_median())]
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    bm.to_mesh(ob.data)
    bm.free()
    return len(gone)


# ---- the gap: leaves (with their stems and vines) whose navel is in it
REMOVED = set()
for nm in ("leaves_near", "leaves_low", "leaves_mid", "leaves_tall", "leaves_far", "leaves_old"):
    ob = bpy.data.objects.get(nm)
    if not ob:
        continue
    gone = set()
    for lid, (cen, rad, zmax) in lid_groups(ob).items():
        if 0 < lid < 300000 and cen.z > GAP_MIN_Z and in_gap(cen.x, cen.y, GAP_REACH * rad):
            gone.add(lid)
    if gone:
        delete_faces(ob, lambda lid, c, g=gone: lid in g)
        REMOVED |= {lid - 1 for lid in gone}
print(f"[underwater] gap: {len(REMOVED)} leaves taken out")
# their stems and vines; and stems of no leaf (flowers, buds, seed heads) whose top is in the gap
_st = bpy.data.objects.get("stems")
if _st:
    _rm = {300000 + n for n in REMOVED}
    bm = bmesh.new()
    bm.from_mesh(_st.data)
    lay = bm.faces.layers.int.get("lid")
    gone = set(f for f in bm.faces if f[lay] in _rm)
    # islands of ownerless tubes
    loose = [f for f in bm.faces if f[lay] == 299999 and f not in gone]
    seen = set()
    for f0 in loose:
        if f0 in seen:
            continue
        isl, stack = [], [f0]
        seen.add(f0)
        while stack:
            f = stack.pop()
            isl.append(f)
            for e in f.edges:
                for g_ in e.link_faces:
                    if g_ not in seen and g_[lay] == 299999:
                        seen.add(g_)
                        stack.append(g_)
        top = max((v.co for f in isl for v in f.verts), key=lambda v: v.z)
        if top.z > GAP_MIN_Z and in_gap(top.x, top.y):
            gone.update(isl)
    bmesh.ops.delete(bm, geom=list(gone), context="FACES")
    bm.to_mesh(_st.data)
    bm.free()
for ob in list(scene.objects):
    if ob.name.startswith(("flower_head_", "bud_head_", "seed_head_")):
        p = ob.matrix_world.translation
        if p.z > GAP_MIN_Z and in_gap(p.x, p.y, 0.5):
            ob.hide_render = True
            ob.hide_viewport = True

# ---------------------------------------------------------------- 3. the dug bed (replaces the old ground)
Batch = L["Batch"]
bed = Batch("bed")
GX0, GX1, STEP = -48.0, 48.0, 0.5
Y0, Y1 = L["Y0"], L["Y1"]
nx, ny = int((GX1 - GX0) / STEP) + 1, int((Y1 + 30 - (Y0 - 20)) / STEP) + 1
grid = [[None] * nx for _ in range(ny)]
for j in range(ny):
    gy = Y0 - 20 + j * STEP
    for i in range(nx):
        gx = GX0 + i * STEP
        gz = bed_z(gx, gy)
        grid[j][i] = (bed.bm.verts.new((gx, gy, gz)), L["ground_colour"](gx, gy, gz), (L["shore_dist"](gx, gy), gz))
for j in range(ny - 1):
    for i in range(nx - 1):
        q = [grid[j][i], grid[j][i + 1], grid[j + 1][i + 1], grid[j + 1][i]]
        bed.face([v[0] for v in q], [v[1] for v in q], [v[2] for v in q])
bed_ob = bed.finish(bpy.data.materials["ground"] if "ground" in bpy.data.materials else L["ground_material"]())
bed_ob.name = "bed"

# ---- stems that stood on the old bed, carried down to the new one; reeds left hanging over the deep taken out
ext = Batch("stems_deep")
STEM = L["STEM"]
_rs = random.Random(UW_SEED + 7)


def stem_tube(batch, foot, top, colour, width, bow=0.06):
    foot, top = Vector(foot), Vector(top)
    Ln = (top - foot).length
    b1 = Vector((_rs.uniform(-1, 1), _rs.uniform(-1, 1), 0)) * Ln * bow
    b2 = Vector((_rs.uniform(-1, 1), _rs.uniform(-1, 1), 0)) * Ln * bow * 0.4
    n = 12
    pts = [foot.lerp(top, k / n) + b1 * math.sin(k / n * math.pi) + b2 * math.sin(k / n * math.tau) for k in range(n + 1)]
    cols = [L["mix"](L["mix"](colour, L["BLACK"], 0.45), L["mix"](colour, L["C"](1, 1, 0.7), 0.15), min(1.0, k / n * 1.4)) for k in range(n + 1)]
    L["tube"](batch, pts, cols, width, taper=0.15, flat=L["FLAT_TONE_OF"].get(colour))
    return pts


n_ext, CUT_OWNERS = 0, set()
_rx = random.Random(UW_SEED + 3)
for owner, pts, width in L["STEMS_REC"]:
    if owner in REMOVED:
        continue
    _top = Vector(pts[-1])
    if owner == -1 and _top.z > GAP_MIN_Z and in_gap(_top.x, _top.y):
        continue                                                 # (its stem went with the gap)
    foot = Vector(pts[0])
    bz = bed_z(foot.x, foot.y)
    if bz < foot.z - 0.15:
        # a plant that stood on the bank (now dug away): only some keep a stem down to the floor; the rest start at the surface
        # (their bit under the water is cut off below), or the deep would be a thicket of stems radiating from the camera
        on_bank = L["shore_dist"](foot.x, foot.y) > 0.3
        near_cam = math.hypot(foot.x - CAM_U.x, foot.y - CAM_U.y) < STEM_EXT_CLEAR
        if owner >= 0 and (near_cam or (on_bank and _rx.random() > STEM_EXT_BANK)):
            CUT_OWNERS.add(owner)
            continue
        a = Vector((foot.x, foot.y, bz - 0.2))
        top_ = Vector(pts[1]).lerp(foot, 0.5)                    # (ends inside the old stem, a hair thinner: no visible joint)
        L["tube"](ext, [a, a.lerp(top_, 0.5), top_], [L["mix"](STEM[1], L["BLACK"], 0.45)] * 3, width * 0.96, taper=0.0,
                  flat=L["FLAT_TONE_OF"].get(STEM[1]))
        n_ext += 1
if CUT_OWNERS and _st:
    _cut = {300000 + o for o in CUT_OWNERS}
    _n = delete_faces(_st, lambda lid, c: lid in _cut and c.z < 0.0)
    print(f"[underwater] bank stems that now start at the surface: {len(CUT_OWNERS)} ({_n} faces under the water cut)")
# the pads get stems from the floor (from below, a pad on a long thin stem is the picture)
n_pad = 0
_pads = bpy.data.objects.get("pads")
if _pads:
    for lid, (cen, rad, zmax) in lid_groups(_pads).items():
        if not lid:
            continue
        bz = bed_z(cen.x, cen.y)
        if bz < -0.9 and math.hypot(cen.x - CAM_U.x, cen.y - CAM_U.y) > STEM_EXT_CLEAR:
            stem_tube(ext, (cen.x + _rs.uniform(-0.6, 0.6), cen.y + _rs.uniform(-0.6, 0.6), bz - 0.2), (cen.x, cen.y, 0.0),
                      _rs.choice(STEM[:3]), 0.018 + 0.012 * min(rad, 1.5), bow=0.05)
            n_pad += 1
print(f"[underwater] stems carried down: {n_ext}; pad stems: {n_pad}")
_det = bpy.data.objects.get("details")
if _det:
    bm = bmesh.new()
    bm.from_mesh(_det.data)
    seen, gone = set(), []
    for f0 in bm.faces:
        if f0 in seen:
            continue
        isl, stack = [], [f0]
        seen.add(f0)
        while stack:
            f = stack.pop()
            isl.append(f)
            for e in f.edges:
                for g_ in e.link_faces:
                    if g_ not in seen:
                        seen.add(g_)
                        stack.append(g_)
        low = min((v.co for f in isl for v in f.verts), key=lambda v: v.z)
        # left hanging over the dug floor; or standing in the water at all (from below the grass and reeds read as a pale fence)
        # (only where the pool is dug: elsewhere scene_layers.py's tufts stand a little over its lowered bank on purpose)
        if (dig_amount(low.x, low.y) > 0.02 and bed_z(low.x, low.y) < low.z - 0.35) or (DROP_UNDERWATER_DETAILS and low.z < -0.1):
            gone += isl
    bmesh.ops.delete(bm, geom=gone, context="FACES")
    bm.to_mesh(_det.data)
    bm.free()
    print(f"[underwater] hanging details taken out: {len(gone)} faces")

# ---- the boat: empty (Lulu is in the water now: the Lulu and dog scene_layers.py seats in it go), and turned BOAT_TURN about
# its own middle (oars with it): moored along the stream it is seen end-on from the camera, a short pointed plate
for _nm in ("lulu", "dog"):
    _r = bpy.data.objects.get(_nm)
    if _r:
        for _o in [_r] + list(_r.children_recursive):
            _o.hide_render = True
            _o.hide_viewport = True
if BOAT_TURN:
    _rot = Matrix.Translation(Vector((BX, BOAT_Y, 0))) @ Matrix.Rotation(math.radians(BOAT_TURN), 4, "Z") @ \
        Matrix.Translation(Vector((-BX, -BOAT_Y, 0)))
    for _o in list(scene.objects):
        if _o.parent is None and (_o.name == "boat" or _o.name.startswith("oar")):
            _o.matrix_world = _rot @ _o.matrix_world

# ---- leaves under the water
CAM_SPOTS = [CAM_U, LP + Vector(SINK_BACK), LP,
             Vector((BX, BOAT_Y - SWIM_BACK, SWIM_DEPTH))]
uw = Batch("leaves_under")
_ru = random.Random(UW_SEED)
for k in range(UW_LEAVES):
    for _try in range(60):
        y = GY + _ru.uniform(-12, 12)
        side = _ru.choice((-1, 1))
        x = centre_x(y) + side * (shore(y, side) + _ru.uniform(-1.2, 0.6))       # along the pool's walls, not in mid-water
        bz = bed_z(x, y)
        far_ = all((Vector((x, y, -2.5)) - c).length > UW_LEAF_CLEAR for c in CAM_SPOTS)
        if bz < -1.5 and far_:
            break
    h = bz + _ru.uniform(0.4, min(3.0, -bz - 0.6))
    top = Vector((x, y, h))
    L["leaf"](uw, top, _ru.uniform(0.35, 0.9), _ru.choice(L["LOW"] + L["MID"]), tilt=_ru.uniform(0.2, 1.0),
              heading=_ru.uniform(0, math.tau), cup=_ru.uniform(0.05, 0.15), wave=0.05, placed=True)
    stem_tube(ext, (x + _ru.uniform(-0.3, 0.3), y + _ru.uniform(-0.3, 0.3), bz - 0.2), top, _ru.choice(STEM[:3]), 0.02)
# young leaves still under the water (not yet up to the surface), on their stems, placed as the main camera sees them (the lower
# half of its picture, in clumps, three depths): big and dark near, small and drowned in the water's colour far
def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (p - (a + ab * t)).length


_rv = random.Random(UWL_SEED)
_boat_c = Vector((BX, BOAT_Y, -0.1))
_sight = [LP + Vector((0, 0, 0.55)), FP, _boat_c]
_uwl_clu = [(_rv.uniform(*UWL_ELEV), _rv.uniform(*UWL_AZ)) for _ in range(max(1, UWL_CLUSTERS))]
n_uwl, _t = 0, 0
while n_uwl < UWL_COUNT and _t < UWL_COUNT * 50:
    _t += 1
    ce, ca = _rv.choice(_uwl_clu)
    el = max(UWL_ELEV[0], min(UWL_ELEV[1], ce + _rv.gauss(0, UWL_SPREAD)))
    az = max(UWL_AZ[0], min(UWL_AZ[1], ca + _rv.gauss(0, UWL_SPREAD * 1.5)))
    z_ = -_rv.uniform(*UWL_DEPTH)
    dist = (z_ - CAM_U.z) / max(math.sin(math.radians(el)), 0.05)
    if not (UWL_DIST[0] <= dist <= UWL_DIST[1]):
        continue
    p = from_cam(el, az, dist)
    bz = bed_z(p.x, p.y)
    if bz > p.z - 0.4 or any(seg_dist(p, CAM_U, q) < UWL_CLEAR for q in _sight):
        continue
    near_k = smooth(UWL_DIST[1], UWL_DIST[0], dist)
    rad = UWL_SIZE[0] + (UWL_SIZE[1] - UWL_SIZE[0]) * min(1.0, near_k * 0.8 + _rv.uniform(0, 0.4))
    L["leaf"](uw, p, rad, _rv.choice(L["LOW"] + L["MID"]), tilt=_rv.uniform(0.05, 0.55), heading=_rv.uniform(0, math.tau),
              cup=_rv.uniform(0.08, 0.2), wave=0.05, placed=True)
    stem_tube(ext, (p.x + _rv.uniform(-0.3, 0.3), p.y + _rv.uniform(-0.3, 0.3), bz - 0.2), p + Vector((0, 0, -0.03)),
              _rv.choice(STEM[:3]), 0.012 + 0.012 * near_k, bow=0.06)
    n_uwl += 1
print(f"[underwater] young leaves under the water in the main camera's view: {n_uwl} (tries {_t})")
_uwm = bpy.data.materials["leaf_low"].copy()
_uwm["uw_dim"] = UWL_DIM
uw_ob = uw.finish(_uwm)


# ---- long stems up to small round leaves on the surface, round the gap (in clumps; thick and near, thin and far)
def seg_dist(p, a, b):
    ab = b - a
    t = max(0.0, min(1.0, (p - a).dot(ab) / max(ab.length_squared, 1e-9)))
    return (p - (a + ab * t)).length


stalk_b = Batch("pads_stalk")
_rk = random.Random(STALK_SEED)
_clu = [(_rk.uniform(0, math.tau), _rk.uniform(0.3, 1.6)) for _ in range(max(1, STALK_CLUSTERS))]   # (angle, share of gap radius)
_lulu_mid = LP + Vector((0, 0, 0.55))
n_stalk, _tries = 0, 0
while n_stalk < STALKS and _tries < STALKS * 40:
    _tries += 1
    u_ = _rk.random()
    a = _rk.uniform(0, math.tau)
    R_a = gap_radius(a)
    if u_ < STALK_IN_GAP:
        r = R_a * math.sqrt(_rk.uniform(0.0, 0.64))
    elif u_ < STALK_IN_GAP + STALK_EDGE:
        r = R_a * _rk.uniform(0.8, 1.35)
    else:
        r = _rk.uniform(R_a * 1.35, max(R_a * 1.4, STALK_R[1]))
    p = Vector((GX + math.cos(a) * r, GY + math.sin(a) * r, 0.0))
    ca, cr = min(_clu, key=lambda c: (Vector((GX + math.cos(c[0]) * c[1] * GAP_R, GY + math.sin(c[0]) * c[1] * GAP_R, 0)) - p).length)
    cc = Vector((GX + math.cos(ca) * cr * GAP_R, GY + math.sin(ca) * cr * GAP_R, 0.0))
    p = p.lerp(cc, 0.45)                                                     # pulled towards its clump
    if (p - Vector((GX, GY, 0))).length < STALK_R[0]:
        continue
    bz = bed_z(p.x, p.y)
    if bz > -1.2:
        continue
    stand = _rk.random() < STALK_STAND
    top = Vector((p.x, p.y, _rk.uniform(0.3, 1.4) if stand else 0.0))
    Ln = top.z - bz
    lean = Vector((_rk.uniform(-1, 1), _rk.uniform(-1, 1), 0)).normalized() * Ln * STALK_LEAN * _rk.uniform(0.3, 1.0)
    foot = Vector((p.x + lean.x, p.y + lean.y, bz - 0.2))
    mid = foot.lerp(top, 0.5)
    if min((mid - CAM_U).length, (foot - CAM_U).length) < STALK_CLEAR or \
            min(seg_dist(q, CAM_U, _lulu_mid) for q in (foot, mid, top)) < STALK_CLEAR * 0.5 or \
            min(seg_dist(q, CAM_U, FP) for q in (mid, top)) < STALK_CLEAR * 0.4:
        continue
    near_k = smooth(16.0, 5.0, (mid - CAM_U).length)                          # 1 near the camera, 0 far
    width = STALK_WIDTH[0] + (STALK_WIDTH[1] - STALK_WIDTH[0]) * min(1.0, near_k * _rk.uniform(0.7, 1.2))
    stem_tube(ext, foot, top + Vector((0, 0, -0.01)), _rk.choice(STEM[:3]), width, bow=STALK_BEND * _rk.uniform(0.4, 1.2))
    pr = _rk.uniform(*STALK_PAD_R)
    if stand:
        L["leaf"](stalk_b, top, pr * 1.2, _rk.choice(L["MID"]), tilt=_rk.uniform(0.1, 0.6), heading=_rk.uniform(0, math.tau),
                  cup=0.1, wave=0.04, placed=True)
    else:
        L["leaf"](stalk_b, (top.x, top.y, 0.015 + _rk.uniform(0, 0.01)), pr, _rk.choice(L["PAD"]), heading=_rk.uniform(0, math.tau),
                  cup=0.0, wave=0.0, notch=True, placed=True)
    n_stalk += 1
stalk_b.finish(bpy.data.materials["leaf_pad"].copy())
print(f"[underwater] long stems with round leaves: {n_stalk} (tries {_tries})")
ext_ob = ext.finish(bpy.data.materials["stem"])

# ---------------------------------------------------------------- 4. the water's surface, fish, Lulu, the flower, shafts
water = bpy.data.objects.get("water")
water.data.materials.clear()
water.data.materials.append(K.water_surface())

life = K.Life(globals())
# the fish, placed as the main camera sees them: big ones close against the opening's edge, small schools in the opening
_rf = random.Random(FISH_SEED)
_big = []
for _i in range(BIG_FISH):
    for _t in range(80):
        _p = from_cam(*(_rf.uniform(*rng) for rng in BIG_FISH_AT))
        _dir = (_p - CAM_U).normalized()
        _apart = min(math.degrees(_dir.angle((q - CAM_U).normalized())) for q in [LP + Vector((0, 0, 0.55)), FP] + _big)
        if _p.z < -0.4 and _apart > 9.0:                         # (on screen, clear of Lulu, the flower and each other)
            break
    _big.append(_p)
_schools = [from_cam(*(_rf.uniform(*rng) for rng in SMALL_SCHOOL_AT)) for _ in range(SMALL_SCHOOLS)]
for _s in _schools:
    _s.z = min(_s.z, -0.5)
life.fish(_big, _schools)
lulu, flower = life.lulu_and_flower(LP, FP, CAM_U)
if BUBBLES:
    life.bubbles(LP)

# ---------------------------------------------------------------- 5. every material: real light (cycles_kit)
K.convert_all(globals())
K.world()
K.sun()
K.render_settings(args.res)

# ---------------------------------------------------------------- 6. the cameras
cam = bpy.data.cameras.new("uw_cam")
cam.clip_start, cam.clip_end = 0.05, 600
co = bpy.data.objects.new("uw_cam", cam)
scene.collection.objects.link(co)
scene.camera = co


def aim(pos, pitch, yaw, lens):
    co.location = pos
    co.rotation_euler = Euler((math.radians(90 + pitch), 0.0, math.radians(-yaw)), "XYZ")
    cam.lens = lens
    cam.sensor_width = 36.0
    cam.sensor_fit = "HORIZONTAL"


def boat_pos():
    return Vector((BX, BOAT_Y, 0.0))


SHOTS = {
    "under": lambda: aim(Vector((GX + UNDER_POS[0], GY + UNDER_POS[1], UNDER_POS[2])), UNDER_PITCH, UNDER_YAW, UNDER_LENS),
    "sink": lambda: aim(LP + Vector(SINK_BACK), SINK_PITCH, SINK_YAW, SINK_LENS),
    # (in the middle of the stream SWIM_BACK behind the boat, turned to face it)
    "swim": lambda: aim(Vector((centre_x(BOAT_Y - SWIM_BACK), BOAT_Y - SWIM_BACK, SWIM_DEPTH)), SWIM_PITCH,
                        math.degrees(math.atan2(BX - centre_x(BOAT_Y - SWIM_BACK), SWIM_BACK)), SWIM_LENS),
}
wanted = [s.strip() for s in args.shots.split(",") if s.strip()]
for name in wanted:
    if name not in SHOTS:
        print("[underwater] no camera called", name)
        continue
    SHOTS[name]()
    K.shafts_for(co.matrix_world.translation, GX, GY)
    K.beams_centre(co)
    if args.probe:
        # what the camera sees at given points of the picture (the first thing a ray hits, before refraction)
        for _o in K.SHAFT_OBS:                                   # (see through the light shafts)
            _o.hide_viewport = True
        bpy.context.view_layer.update()
        dg = bpy.context.evaluated_depsgraph_get()
        hw = cam.sensor_width * 0.5 / cam.lens
        hh = hw * scene.render.resolution_y / scene.render.resolution_x
        for pt in args.probe.split(";"):
            sx, sy = (float(v) for v in pt.split(","))
            dvec = (co.matrix_world.to_3x3() @ Vector(((sx * 2 - 1) * hw, (1 - 2 * sy) * hh, -1.0))).normalized()
            hit, loc, nrm, idx, obj, _ = scene.ray_cast(dg, co.matrix_world.translation, dvec)
            mat = obj.material_slots[0].material.name if hit and obj.material_slots and obj.material_slots[0].material else ""
            print(f"[probe] {name} ({sx:.2f},{sy:.2f}): {obj.name if hit else '-'} {mat} at "
                  f"{tuple(round(c, 2) for c in loc) if hit else ''}")
        for _o in K.SHAFT_OBS:
            _o.hide_viewport = False
    t1 = time.time()
    scene.render.filepath = os.path.join(OUT, f"{args.prefix}{name}.png")
    bpy.ops.render.render(write_still=True)
    print(f"[underwater] wrote {scene.render.filepath} in {time.time() - t1:.0f} s")

if args.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    print("[underwater] saved", args.blend)
print(f"[underwater] all done in {time.time() - T0:.0f} s")
