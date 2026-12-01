"""The gorge: the passage from the lotus stream to the night desert (targets: Docs/art/reference/target_gorge_*.jpg).

One walking line (~600 m) through five stations, the time of day going from late afternoon to night:
  POOL (s 0-150)       the stream comes out between rocks into wide still water between two giant cliffs; lotus pads
  SHALLOWS (150-300)   the water a few cm deep, tongues and low islands of pale sand; the boat stops here
  DRY (300-430)        dry floor of earth turning to sand, sand drifted against the cliff feet, a last thread of water
  SINK (430-570)       the same walls grow lower while the sand grows deeper: long sand ramps lean on the walls
  MOUTH (~600)         a gate between two last high shoulders; through it the moonlit dunes of the night desert
Plus OVERVIEW: a high oblique view of the whole passage.

The look is the approved night desert's (Tools/blender/ending/scene_night_lake.py): its sky, stars, moon, sand surface
and colours are READ from that file's LOOK block (every UPPERCASE constant there is imported first, then this file's
own LOOK overrides or adds), and its shading helpers are copied here. At t = 1 the sky, stars, moon, moonlight, fill and
the sand of the open desert are the ending's own.

Run (absolute paths):
    bash Tools/cli/blender.sh --python Tools/blender/gorge/scene_gorge.py -- \
        --out "<abs>/Logs/previews/gorge" --shots overview,pool,shallows,dry,sink,mouth --prefix v1_ \
        [--res 960] [--samples 128] [--blend "<abs>/../blender_gorge/gorge.blend"] [--set NAME=VALUE ...]

Geometry (metres; the path starts along +y, x to the right, z up, the pool's water at z = WATER_Z):
  - PATH: a Catmull-Rom line through PATH_POINTS; s = distance along it, 0 at the stream outlet (PATH_ORIGIN).
  - WALLS: two swept meshes (left, right). Each has a foot line: the path offset sideways by the valley half width
    (HW) plus a slow wander (WAVER), and at the mouth it turns outwards round a shoulder (SHOULDER_R) and runs on
    sideways as the desert's escarpment (ESC_LEN). A cross-section (foot, faces with ledges, a rounded rim, the
    plateau behind) is swept along it; then big soft-edged planes (FACETS) are pushed in and out of it.
  - FLOOR: one height field on a world grid: BASE(s) + a dish + sand ramps against each wall's foot (RAMP_H,
    RAMP_W) + sand tongues (SHALLOWS) + the thread's channel (DRY) + dunes past the mouth.
  - WATER: a flat sheet over the pool and shallows, and a thin ribbon on the thread (depth -> clear to deep).
  - MIST: a few soft volume boxes across the gorge (MIST_BANDS).
Light per shot: T_<SHOT> in 0..1 (0 late afternoon, 0.5 dusk, 1 the approved night) drives the sun, the moon, the sky
and the stars (the *_KEYS tables below; the t = 1 entries are the ending's values).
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
import numpy as np
from mathutils import Vector, kdtree

HERE = os.path.dirname(os.path.abspath(__file__))
ENDING = os.path.join(HERE, "..", "ending", "scene_night_lake.py")


def ending_look():
    """Every UPPERCASE constant of the ending script's module level that is a plain literal (read, not run)."""
    with open(ENDING, encoding="utf-8") as f:
        tree = ast.parse(f.read())
    out = {}
    for nd in tree.body:
        if isinstance(nd, ast.Assign) and len(nd.targets) == 1 and isinstance(nd.targets[0], ast.Name):
            k = nd.targets[0].id
            if k.isupper():
                try:
                    out[k] = ast.literal_eval(nd.value)
                except Exception:
                    pass
    return out


globals().update(ending_look())     # the night desert's LOOK (sky, stars, moon, sand ...); overridden below where needed

# ================================================================ LOOK (gorge)
# ---- path
PATH_POINTS = [(0.0, -420.0), (0.0, -200.0), (0.0, 0.0), (16.0, 110.0), (30.0, 220.0), (14.0, 330.0),
               (-28.0, 430.0), (-14.0, 520.0), (0.0, 620.0), (0.0, 800.0), (0.0, 1300.0)]   # the walking line (x, y)
PATH_ORIGIN = 2             # index in PATH_POINTS where s = 0 (the stream outlet)
S_START = -330.0            # m, where the walls and the floor begin (behind every camera)
S_MOUTH = 600.0             # m, the gate: the walls turn outwards here
S_END = 1150.0              # m, how far the floor's fine part runs past the mouth (open dunes)

# ---- profiles along s: (s, value) keys, linear between keys then smoothed over PROFILE_BLUR m
PROFILE_BLUR = 14.0
BASE_KEYS = [(-330, -0.6), (-40, -0.6), (35, -0.8), (80, -3.2), (135, -3.6), (170, -0.3), (200, 0.35), (290, 0.5),
             (330, 1.0), (430, 4.0), (480, 8.0), (540, 13.0), (590, 16.0), (640, 13.0), (700, 8.0),
             (2000, 5.0)]
#   floor height on the line (m; the pool's water is at WATER_Z): deep pool, rising to a few cm under water in the
#   shallows, dry above it, then +40 m of sand through SINK
HW_KEYS = [(-330, 19.0), (-60, 19.0), (15, 62.0), (140, 60.0), (210, 50.0), (300, 40.0), (430, 37.0),
           (480, 46.0), (540, 44.0), (575, 30.0), (600, 22.0), (2000, 22.0)]
#   valley half width at the wall foot (m): narrow stream outlet, wide pool, narrower DRY, a funnel in SINK, pinch at MOUTH
DISH_KEYS = [(-330, 3.0), (0, 4.0), (150, 3.6), (230, 1.2), (330, 1.0), (600, 1.0), (2000, 0.0)]
#   m the floor rises from the line to the wall foot (a shallow bowl): at the pool it brings the shore to the walls
TOP_KEYS = [(-330, 12.0), (-70, 14.0), (-20, 40.0), (40, 116.0), (150, 118.0), (300, 124.0), (360, 112.0), (430, 90.0),
            (470, 80.0), (520, 66.0), (560, 58.0), (590, 70.0), (630, 72.0), (720, 56.0), (1100, 46.0)]
#   absolute height of the wall tops (m). Past S_MOUTH: measured round the shoulder and along the escarpment
#   (2026-11-24 scenery: lower from s 360 on, so from shallows and dry the far walls step down and the ranks behind show)
RAMP_H_KEYS = [(-330, 1.8), (-40, 1.8), (10, 0.0), (150, 0.4), (210, 2.6), (300, 5.0), (430, 9.0), (480, 22.0),
               (520, 25.0), (548, 9.0), (585, 3.0), (600, 2.0), (650, 4.0), (720, 16.0), (1100, 14.0)]
#   m, height of the sand ramp at the wall foot (above the dish): banks at the outlet, none at the pool, then growing
RAMP_W_KEYS = [(-330, 7.0), (10, 5.0), (200, 15.0), (300, 20.0), (430, 28.0), (500, 40.0), (550, 36.0), (585, 14.0),
               (600, 12.0), (650, 18.0), (720, 42.0), (1100, 60.0)]
#   m, how far into the valley the ramp reaches
RAMP_POW = 1.5              # the ramp's shape: 1 = straight slope, >1 = steep at the wall, a long gentle tail
RAMP_COMBINE = 3.0          # how the two walls' ramps meet in a narrow place: 1 = they add up (a dam across the
                            #   valley), large = the higher one wins (a crease down the middle)

# ---- walls (cross-section swept along each foot line)
WAVER = [(9.0, 95.0, 1), (4.0, 33.0, 2)]   # the foot's sideways wander: (m, wavelength m, seed): spurs and bays
ESC_WAVER = 0.7             # share of WAVER along the escarpment
SHOULDER_R = 55.0           # m, radius of the turn from the gate's wall into the escarpment (the shoulder)
ESC_LEN = 520.0             # m, how far the escarpment runs sideways past each shoulder
WALL_STEP = 1.0            # m between cross-sections (mesh resolution along the wall; less = finer clefts, more vertices)
WALL_BURY = 9.0             # m, the face starts this far below the local floor (the sand buries its foot)
WALL_LIP = 6.0              # m, the buried lip reaches this far into the valley under the floor
FACE_LEAN = 0.13            # m back per m up: how far the faces lean back from vertical (0 = vertical)
FACE_LEAN_VAR = 0.3         # 0..1, how much that lean changes along the wall (in straight segments ~45 m long)
LEDGES = [(0.33, 7.0, 5.0), (0.68, 6.0, 4.0)]   # (height as share of the visible face, width m, rise m): the shelves
                            #   (rise ~0.7 x width: sloping shelves, read as tilted planes, not stacked boxes)
LEDGE_COUNT = 2           # how many of LEDGES are used (0 = sheer faces; the facet rows still follow FACET_UP)
LEDGE_VAR = (0.18, 0.85)    # how far a ledge's height (share) and width (share) change along the wall (straight segments)
LEDGE_VAR_LEN = 60.0        # m, length of those segments
RIM_ROUND = 1.5             # m, radius of the brink between face and top (small: a crisp brink)
TOP_VAR = 20.0             # m, the tops' height changes by up to this, in straight segments
TOP_VAR_LEN = 60.0          # m, length of those segments
PLATEAU_BACK = 700.0        # m, the upland rises PLATEAU_RISE over this distance back from the brink
PLATEAU_RISE = 6.0          # m
CORNER_CUT = 0              # Chaikin passes that round the section's corners (0 = sharp; FACET_SOFT does the softening)
M_FACE = 160                # points up a section from foot to brink (more = sharper overhang edges, more vertices)
# ---- RELIEF (2026-11-23): real shape in the face so the low sun throws shadows across it (class Relief)
RELIEF = 1.0                # master: 0 = none, 1 = as below
RELIEF_SEED = 21
CLEFT_SPACING = 55.0        # m between clefts along the wall (less = more clefts)
CLEFT_WIDTH = (6.0, 14.0)   # m, a cleft's width range
CLEFT_DEPTH = (5.0, 11.0)   # m it is set back into the rock (more = deeper, darker clefts)
CLEFT_SHARP = 1.3           # its profile: 1 = a V, more = a narrow slot with sloping sides
BUTTRESS_SHARE = 0.7        # share of the stretches between clefts that carry a buttress
BUTTRESS_W = (8.0, 16.0)    # m, its half width (gaussian)
BUTTRESS_AMP = (1.5, 3.5)  # m it stands out into the valley
OH_SPACING = 90.0           # m between overhang roofs along the wall
OH_LEN = (15.0, 40.0)       # m, a roof's length along the wall
OH_FRAC = (0.25, 0.8)       # where up the face its lower edge is (share of the face height)
OH_H = (0.06, 0.16)         # its height (share of the face height)
OH_AMOUNT = (2.5, 5.0)      # m it stands out (more = deeper shadow under it)
OH_EDGE = 0.012             # share of the face height over which its lower edge turns (small = a sharp underside)
TALUS_KEYS = [(-330, 0.3), (150, 0.5), (300, 1.0), (450, 1.0), (560, 0.3)]   # (s, 0..1) the scree apron at the foot
TALUS_W = 9.0               # m the apron spreads out from the foot into the valley
TALUS_H = 0.12              # share of the face height it climbs
RELIEF_OUT = 0.35           # the face (planes + relief) stands out into the valley by at most this share of HW
M_TOP = 8                   # points over the plateau
# FACETS (2026-11-23, replaces the prisms): each wall's face is a set of big FLAT planes. Rows of knots across the face
#   (at the ledges and every <= FACET_UP of its height), knots FACET_ALONG apart on each row (each row its own spacing),
#   joined into triangles: every triangle is one plane, neighbouring planes meet along straight, mostly slanting edges.
FACET_ALONG = (22.0, 60.0)  # m, range of a plane's width along the wall (bigger = fewer, calmer planes)
FACET_UP = 0.3             # share of the face height: the most a row of planes spans up the face (between ledges)
FACET_AMP = 12.0            # m, how far a plane's corners stand in or out: the tilt between neighbouring planes is
                            #   about 2 x this / their size (9 m over 50 m ~ 20 deg)
FACET_ROW_JITTER = 0.6      # 0..1, how much each corner moves up or down off its row (more = more slanting edges)
FACET_SOFT = 0.25           # m, the bevel: radius over which the edges between planes are rounded (0 = knife edges)
FACET_EDGE_ZONE = 6.0       # m, the band along an edge counted as a crease (moss keeps to it)
FACET_OUT = 0.25            # a plane stands out into the valley by at most this share of the half width
FACET_SEED = 12
WALL_SHARP_ANGLE = 13.0     # deg: mesh edges that turn more than this shade as hard creases (0 = all smooth)
DIAG_PER_KM = 5.0           # long diagonal folds per km of wall (0 = none)
DIAG_STRENGTH = 0.18        # m per m: how sharply the face turns across a fold
DIAG_ANGLE = (30.0, 60.0)   # deg from horizontal (either way)
DIAG_LEN = (90.0, 200.0)    # m, a fold's reach along the wall (it fades over 15 m at each end)
# robustness (2026-11-23): the sections are laid out along the FRAME, the foot line smoothed over FRAME_SMOOTH m, and
#   never reach deeper into the rock than SECTION_SAFETY x the frame's radius of curvature there (squeezed if needed);
#   only face + brink + a short strip are swept, the top of the range behind it is the floor's height field (UPLAND)
FOOT_MIN = 0.75             # the foot never comes nearer the line than this share of HW (the waver cannot close the gap)
SPURS = [(118.0, 1, 18.0, 55.0), (232.0, -1, 17.0, 55.0), (318.0, 1, 14.0, 48.0), (395.0, -1, 13.0, 45.0),
         (468.0, 1, 11.0, 40.0)]
#   (s, side +1 left / -1 right, m it steps in, m half length along s): spurs from alternate sides, each a silhouette at
#   its own distance (more depth = it reaches further towards the line)
SPUR_MIN = 0.5              # even at a spur, the foot stays at least this share of HW from the line (the walking line,
                            #   the thread and the cameras stay clear)
FRAME_SMOOTH = 40.0         # m (gaussian sigma)
SECTION_SAFETY = 0.8        # share of the radius of curvature a section may reach
SECTION_WINDOW = 15.0       # m either side over which that limit is taken as the minimum
UPLAND_GAP = 8.0            # m behind the brink where the upland (floor field, rock material) takes over
UPLAND_OVER = 14.0          # m the swept strip runs on over the upland (hides the seam)
UPLAND_SINK = 0.4           # m the upland sits below the strip
UPLAND_EDGE = 3.0           # m over which the floor climbs to the upland (under the strip)
UPLAND_BLUR = 4             # grid cells: the upland's inside is smoothed over this (steps where tops meet); its edge
                            #   (within 2x this of the brink) is left exact so it stays under the strip

# ---- floor (world grid; fine near the line, coarser outwards)
FLOOR_CELL = 1.5            # m, the fine cell
FLOOR_MARGIN = 115.0        # m each side of the line kept at FLOOR_CELL
FLOOR_GROW = 0.06           # beyond that, the cell grows by this many m per m
FLOOR_MAX = 24.0            # m, the biggest cell
FLOOR_EXTENT = 950.0        # m sideways from the line's middle
TONGUE_S = (140.0, 175.0, 285.0, 330.0)   # SHALLOWS window for the sand tongues: in from 1st to 2nd, out 3rd to 4th
TONGUE_AMP = 1.4            # m, the tongues' height either side of the base (base ~ 0.35 there: about half is dry)
TONGUE_LEN = 55.0           # m, their length along the line (elongated with the flow)
TONGUE_W = 14.0             # m, their width across
TONGUE_SEED = 21
LANDING = (214.0, 2.0, 9.0, 0.6)  # (s, u, radius m, height m): a raised tongue where the boat lands (Lulu stands)
FLOOR_NOISE = 0.3           # m, soft swells on the dry floor
FLOOR_NOISE_LEN = 38.0      # m, their size
FLOOR_NOISE_S = (260.0, 360.0)   # fade in over this s (none on the pool's bed)
# the thread of water in DRY
THREAD_S = (285.0, 310.0, 400.0, 435.0)   # in from 1st to 2nd, fading out from 3rd to 4th (where it ends)
THREAD_AMP = 9.0            # m, how far it meanders off the line
THREAD_LEN = 120.0          # m, meander wavelength
THREAD_OFFSET = 6.0         # m, its mean offset off the line (+ = right)
CH_W = 1.3                  # m, the channel's half width (gaussian)
CH_DEPTH = 0.38             # m
CH_BELOW = 0.12             # m, the thread's water surface below the floor beside it
CH_BANK_H = 0.35            # m, the low banks either side of the thread (0 = none)
CH_BANK_AT = 2.2            # where they stand, in channel half widths out from the thread
CH_BANK_W = 1.4             # their width, in channel half widths
# fallen boulders on the dry bed (big simple slabs from the walls, half buried, sand banked against them)
BOULDER_COUNT = 11          # how many
BOULDER_S = (335.0, 440.0) # along this s
BOULDER_SIZE = (3.0, 10.0)  # m across (most near the small end)
BOULDER_CLEAR = 9.0         # m: none nearer the walking line than this
BOULDER_OUT = 0.85          # ... nor further out than this share of the half width
BOULDER_KEEP = 14.0         # m: none nearer than this to a shot's camera or Lulu (in s, u)
BOULDER_FLAT = (0.35, 0.65) # its height as a share of its length (slabs, not balls)
BOULDER_JITTER = 0.14       # how irregular its planes are
BOULDER_SUBDIV = 2          # icosphere subdivisions (1 = 12 corners, 2 = 42: a few big planes)
BOULDER_SINK = 0.45         # share of its height sunk into the sand
BOULDER_BANK = 0.22         # sand banked against it: height as a share of its size (0 = none)
BOULDER_BANK_REACH = 1.1    # how far the bank reaches, in sizes
BOULDER_SEED = 4
THREAD_POOLS =[(352.0, 2.0, 0.25, 7.0), (384.0, 1.5, 0.2, 6.0), (410.0, 3.0, 0.35, 8.0), (430.0, 2.2, 0.3, 7.0)]
#   (s, extra half width m, extra depth m, reach along s m): the little pools the thread ends in
# dunes past the mouth
DUNE_COUNT = 46
DUNE_SEED = 9
DUNE_H = (7.0, 24.0)        # m
DUNE_LONG = (45.0, 120.0)   # m, long half axis
DUNE_SHORT = (22.0, 48.0)   # m
DUNE_DIR = (25.0, 30.0)     # deg from +x, give or take
DUNE_ASYM_RANGE = (0.2, 0.45)
DUNE_S = (S_MOUTH + 60.0, S_MOUTH + 950.0)   # where along the line they lie
DUNE_U = 800.0              # m sideways either way
DUNE_CLEAR = (40.0, S_MOUTH + 170.0)   # no dune centre within the first m of the line before the second s
DUNE_P = 3.0                # how overlapping dunes merge (as the ending)
SWELL_AMP = 3.5             # m, soft swells over the open desert
SWELL_LEN = 140.0
# drifts in the gorge (2026-11-23): small dunes with a crest line on the floor and the banked ramps, growing along s so the
#   gorge grows into the night desert. Real height (in the floor field); kept off the walking line.
DRIFT_KEYS = [(-330, 0.0), (240, 0.0), (330, 1.6), (430, 6.0), (520, 8.0), (600, 5.0), (720, 4.0), (820, 0.0)]
#   (s, m): the drifts' height along s (0 at the water; past the mouth the big dunes take over)
DRIFT_LEN = 38.0           # m, crest to crest (more = fewer, longer drifts)
DRIFT_DIR = 115.0          # deg: the way the wind blows, from along +s; 180 = from the desert towards the pool, so the
                            #   steep slip faces look back towards the cameras (0 = they face away)
DRIFT_SLIP = 0.12         # share of a drift's length taken by the steep slip face (less = steeper, sharper crest)
DRIFT_BACK_POW = 1.3        # the windward back's shape (more = flatter at the foot, steeper near the crest)
DRIFT_ROUND = 0.06         # 0..1, rounding of the crest and the foot (0 = a knife crest)
DRIFT_WARP = 0.35           # how far the crest lines wander (in crest spacings; more = more curved, crescent-like)
DRIFT_WARP_LEN = 60.0       # m, the size of that wander
DRIFT_PATCH = 0.6           # 0..1, how much the drifts come and go in pieces (0 = unbroken lines across the valley)
DRIFT_PATCH_LEN = 70.0      # m, the size of the pieces
DRIFT_PATCH_CUT = (0.40, 0.62)   # noise level where a piece begins / is full (higher = fewer drifts)
DRIFT_CLEAR = (6.0, 16.0)   # m from the line: no drift nearer than the first, full by the second (the walking line,
                            #   Lulu's and the cameras' places stay level)
# the ending's wind ripples and its sheen + glitter, brought in along s (weights on its own numbers, 0 by the water)
RIPPLE_S_KEYS = [(-330, 0.0), (300, 0.0), (400, 0.3), (450, 1.0), (2000, 1.0)]   # (s, 0..1) ripples (more = deeper)
GLITTER_S_KEYS = [(-330, 0.0), (320, 0.0), (480, 0.5), (600, 1.0), (2000, 1.0)]  # (s, 0..1) sheen and glitter
GLITTER_DAY = 0.25          # 0..1, the glints' strength while the sun is up, as a share of the night's (towards the sun)

# ---- water
WATER_Z = 0.0               # m, the pool's surface
WATER_END = 300.0          # m, s where the pool's sheet ends (the floor is above it beyond)
WATER_CELL = 2.0            # m, the sheet's grid (it carries the depth)
WATER_CLEAR_DEPTH = 3.0    # m, depth at which the water has gone 63% of the way from clear to its deep colour
WATER_OPAQUE = 0.8        # 0..1, how opaque the deepest water gets
WATER_TINT = (0.80, 0.95, 0.90)   # shallow water's tint over the floor (sRGB)
WATER_DEEP = (0.20, 0.64, 0.52)# deep water's own colour by day (sRGB): slightly blue-green
WATER_GLOSS = 0.3        # mirror strength by day (times Fresnel); at night the ending's WATER_REFLECT
WATER_ROUGH_DAY = 0.015     # mirror roughness
WATER_NIGHT_DEEP = (0.016, 0.018, 0.090)   # deep colour at t = 1 (the ending's WATER_COLOUR)

# ---- materials (colours as on screen, sRGB; keyed along s where marked)
SAND_KEYS = [(-330, (0.60, 0.55, 0.44)), (120, (0.70, 0.62, 0.48)), (250, (0.82, 0.74, 0.58)),
             (380, (0.84, 0.75, 0.62)), (500, (0.82, 0.74, 0.66)), (585, (0.60, 0.57, 0.66)), (660, None),
             (2000, None)]
#   floor colour along s: earth -> pale sand -> mauve -> the ending's sand (None = violet(GROUND_COLOUR, GROUND_PURPLE))
SAND_DARK = 0.74            # the darker patches as a share of the colour (the ending's GROUND_COLOUR2 / GROUND_COLOUR)
SAND_PATCH_SCALE = 0.09     # their noise scale (per m; as the ending)
WET_BAND = 0.25             # m above the water over which the sand is wet
WET_DARK = 0.2            # 0..1, how much darker wet sand is
FLOOR_MOSS_COLOUR = (0.30, 0.38, 0.17)
FLOOR_MOSS_S = (40.0, 110.0)    # moss on the floor above water: full before the first s, none after the second
FLOOR_MOSS_CUT = 0.42       # 0..1 noise level: more = fewer moss patches
ROCK_KEYS = [(-330, (0.58, 0.54, 0.62)), (150, (0.84, 0.76, 0.56)), (260, (0.84, 0.75, 0.55)),
             (340, (0.68, 0.57, 0.54)), (470, (0.50, 0.47, 0.60)), (570, (0.44, 0.43, 0.60)), (650, (0.34, 0.35, 0.54)),
             (2000, (0.33, 0.34, 0.53))]
#   rock colour along s: mossy violet-grey at the pool -> warm pale -> bare, close to the sand at the desert end
ROCK_VAR = 0.7            # 0..1, big darker patches on the rock
ROCK_DARK = 0.78            # their colour as a share
ROCK_PATCH = 70.0           # m, their size
ROCK_STREAK = 0.35          # 0..1, faint vertical streaks
ROCK_STREAK_DARK = 0.85
ROCK_STREAK_SIZE = 18.0     # m
MOSS_COLOUR = (0.56, 0.60, 0.14)
MOSS_DARK = (0.30, 0.46, 0.18)    # the moss's second, darker tone (patches MOSS_TONE_SIZE m across)
MOSS_TONE_SIZE = 4.0
MOSS_NZ = (0.12, 0.45)    # normal.z: moss starts on faces tilted up this much, full by the second
MOSS_H = (45.0, 105.0)      # m above the base floor: full below the first, none above the second
MOSS_S = (285.0, 338.0)    # along s: full before the first, none after the second
MOSS_EDGE = 0.6             # 0..1, how much moss keeps to the creases between planes
MOSS_PATCH = 22.0           # m, breakup noise size
MOSS_CUT = 0.42         # 0..1, noise level: more = less moss
SAND_NZ = (0.55, 0.85)      # sand settles on rock faces tilted up this much (ledges, the plateau)
SAND_LEDGE_S = (280.0, 480.0)   # along s: none before the first, full from the second
ROCK_SHEEN = 0.0            # grazing sheen on rock (0 = fully matte)
# joints (2026-11-23, target_gorge_valley_style.png): long slanting cracks that cut a face into big slabs; in the wall's
#   own coordinates (w = m along the wall, z = m up), straight lines of a few families, broken into long pieces
JOINTS = [(58.0, 46.0, 1.0), (-70.0, 70.0, 0.6), (8.0, 60.0, 0.3)]
#   (angle deg from horizontal (+ = rising along the wall), spacing m, weight 0..1): mostly steep diagonals, one faint
#   bedding family; less spacing = more joints
JOINT_WIDTH = 0.6           # m, a joint's half width (more = thicker lines)
JOINT_DARK = 0.38           # 0..1, how dark a joint is (0 = none)
JOINT_TINT = (0.86, 0.88, 1.0)   # the joint's colour as a multiplier (cooler than the rock)
JOINT_WARP = 0.05          # how much a joint wavers (share of its spacing; 0 = ruler-straight)
JOINT_SEG_LEN = 45.0        # m, length of the pieces a joint is broken into
JOINT_SEG_CUT = 0.42        # 0..1, noise level: more = more gaps, shorter joints
JOINT_STEEP = (0.7, 0.4)    # |normal.z| where joints start / are full (only on steep faces, not on ledges or tops)
JOINT_FADE = (80.0, 450.0)  # m from the camera: full until the first, gone by the second
JOINT_S = (300.0, 600.0, 0.6)   # along s: full until the first, x the third by the second (drier, sanded rock)
JOINT_GROOVE = 0.25         # strength of the groove in the shading (a bump; the low sun catches its edge; 0 = paint only)
JOINT_SEED = 3.0            # moves the joints' pieces
# recess tone: where the face stands back (the facet field's offset into the rock) and under overhangs, darker and cooler
RECESS = 0.65              # 0..1, strength (0 = off)
RECESS_RANGE = (0.0, 7.0)   # m set back into the rock: from where the tone starts to where it is full
RECESS_TINT = (0.80, 0.82, 0.95)   # its colour as a multiplier (cool)
RECESS_UNDER = 0.5          # 0..1, the same under overhangs (faces turned down)
# moss along the joints and on ledges as long streaks (MOSS_S / MOSS_H / MOSS_COLOUR still rule where it may grow)
MOSS_JOINT = 0.0          # 0..1, moss following the joints (0 = only on ledges)
MOSS_JOINT_W = 1.6          # m, the band along a joint it may fill (more = wider streaks)
MOSS_STREAK_LEN = 16.0      # m, the length of the streaks along the wall (more = longer)
MOSS_STREAK_H = 2.0         # m, their height (less = thinner horizontal streaks on the ledges)
# strata: faint horizontal bands in the rock's tone
STRATA = 0.0              # 0..1, strength (0 = none)
STRATA_SPACING = 7.0        # m between bands
STRATA_WARP = 2.5           # m, how much the bands waver
# slab scale: each facet plane its own hue family and value (the colour changes at the creases)
SLAB = 1.0                  # 0..1, strength (0 = every slab the same)
SLAB_COLOURS = [(1.16, 0.98, 0.80), (1.10, 0.90, 0.90), (0.84, 0.88, 1.12), (1.0, 0.97, 0.95), (0.92, 0.92, 1.06)]
#   the families, as multipliers of the rock colour: warm ochre, rose, cool violet-grey, neutral, a second cool
SLAB_VALUE = 0.24        # +- value change from slab to slab (more = slabs differ more in lightness)
# brush scale: broad strokes of 2-3 neighbouring tones, long along each slab's dip (target_gorge_depth_ref_peaks)
BRUSH = 1.0                 # 0..1, strength (0 = none)
BRUSH_LEN = 16.0           # m, a stroke's length (along the slab's dip)
BRUSH_W = 2.2              # m, its width (less = thinner strokes)
BRUSH_DIP = 35.0            # deg, how far a slab's stroke direction turns from along the wall (each slab its own)
BRUSH_DETAIL = 1.5          # the strokes' noise detail (more = more broken edges)
BRUSH_EDGE = 0.008         # softness of a stroke's edge (less = crisper patches)
BRUSH_VALUE = 0.22       # +- lightness of the lighter / darker strokes
BRUSH_HUE = 0.6             # 0..1, how far the light strokes go warm and the dark ones cool
BRUSH_WARM = (1.06, 0.98, 0.90)   # the warm stroke tint (multiplier)
BRUSH_COOL = (0.92, 0.94, 1.06)   # the cool stroke tint (multiplier)
BRUSH_FADE = (60.0, 260.0)  # m from the camera: full until the first, gone by the second (no speckle far off)
JOINT_FREE = 0.3            # share of the joints kept away from slab edges and clefts (less = they keep to the edges)
# moss masses down the clefts
MOSS_CLEFT = 0.9            # 0..1, strength (0 = none)
MOSS_CLEFT_RANGE = (2.5, 6.0)   # m set back: where cleft moss starts / is full
MOSS_COVER = 0.10         # 0..1 threshold of the coverage field: less = more of the possible places are mossed
MOSS_EDGE_SOFT = 0.03       # half width of the moss's edge in coverage units (less = crisper; it stays opaque inside)
MOSS_MASS_SIZE = 15.0      # m, the size of the masses moss comes in (10-40 m shapes; more = fewer, bigger masses)
MOSS_MASS_STRETCH = 0.45    # <1 = the masses are long up and down the face (down the clefts), 1 = round
MOSS_RAG = 0.2            # how ragged a mass's edge is (coverage units; 0 = smooth outline)
MOSS_RAG_SIZE = 2.5         # m, the size of the edge's raggedness
SLAB_BAND = 2.5             # m: a slab's colour blends into its neighbour's over this either side of the crease (just
                            #   over the mesh spacing, so the border is the crease itself, not the mesh's stair-steps)

# ---- lotus, boat, Lulu (placeholders)
# ---- THE LOTUS (2026-11-23; Docs/art/STREAM_LOOK_GUIDE.md): the stream's own assets, its layer recipe and its Cycles
#      materials (lotus_kit.py imports Tools/blender/river/cycles_kit.py; the leaf colours, the light through the leaves,
#      the flowers', the air's and the water's numbers are READ from scene_underwater.py STREAM and scene_layers.py LOOK,
#      not set here). The stream goes on along a LANE (the boat's water) out of the outlet into the pool; on both banks of
#      it, step after step along s, the layers stand as in scene_layers.py (lines 3242-3320).
LOTUS_S = (-70.0, 110.0)  # s over which the lane's banks are planted
LOTUS_FADE = (25.0, 95.0)   # s over which the planting thins out to nothing (the open pool beyond)
LOTUS_STEP = 0.75           # x scene_layers.py's step along the bank, R(0.45, 0.8) m (up = sparser)
LOTUS_LANE = [(-200.0, 3.0), (-10.0, 3.2), (12.0, 4.5), (28.0, 9.0), (50.0, 18.0), (90.0, 32.0)]
#   (s, half width m of the lane's open water): the stream's channel widening into the pool
# per layer: (tries per step per bank (scene_layers' probability; 2 = two tries), (from, to) m out from the lane's edge,
#   navel height range m, radius range m, tilt rad (x R(0.5, 1.2))) -- scene_layers.py lines 3269-3283
LOTUS_LAYERS = {"NEAR": (0.24, (-0.8, 1.0), (1.3, 2.9), (1.0, 2.0), 0.5),
                "LOW": (0.65, (-0.6, 3.0), (0.5, 1.7), (0.7, 1.5), 0.45),
                "MID": (0.7, (1.0, 6.0), (2.0, 4.4), (1.4, 2.6), 0.75),
                "TALL": (0.6, (3.5, 10.0), (4.6, 8.2), (2.2, 3.8), 0.95),
                "FAR": (2.0, (9.0, 22.0), (3.0, 15.0), (3.0, 5.5), 1.25)}
LOTUS_ROOF = (0.3,(4.4, 7.0), (2.4, 3.6), (0.1, 0.4))   # roof leaves over the lane: (chance per step, navel height m,
                            #   radius m, tilt rad) -- scene_layers.py line 3310 has 0.13 (plus its LIGHT_ROOF extra roof
                            #   leaves); here more, so the camera's end of the lane is closed overhead
LOTUS_FLOWERS = (0.2, (1.3, 4.2), (1.0, 1.9))   # (chance per step per bank, height m, head size m) -- line 3288 (the
                            #   generated head is 1 unit across; the stream draws it as wide as the hand-built flower x 1.15)
LOTUS_REEDS = (0.05, (2, 4), (0.8, 1.6))          # cattails: (chance, (count lo, hi), height scale) -- line 3260
LOTUS_SEP = 0.55            # no leaf cuts another: navels at least this x (r1 + r2) apart across ...
LOTUS_SEP_DZ = 0.6          # ... when within this many m in height (leaves in different layers overlap freely)
LOTUS_OPEN = (12.0, 9.0)    # deg (half across, half up/down): the pool camera's opening in the canopy, round its view axis,
                            #   kept free of leaves, flowers and reeds: the open water, the cliffs and the bright gap show
LOTUS_OPEN_EDGE = 0.3      # share of a leaf's radius that counts when keeping it out of the opening (0 = leaves may hang
                            #   into it up to their navels; 1 = not even their rims)
LOTUS_WATER_S = (55.0, 110.0)   # s over which the water goes from the stream's (cycles_kit.water_surface) to the gorge's
LOTUS_AIR_SHOT = {"overview": 0.25}   # the stream's air (STREAM AIR 0.45 from 7 m) x this for a shot (1 if not named)
LOTUS_FISH = [(54.0, 3.0, 25.0, 20), (44.0, -6.5, 160.0, 16), (34.0, 2.5, 80.0, 18), (-30.0, 0.0, 0.0, 22),
              (-90.0, 1.0, 180.0, 18)]
#   fish schools (scene_underwater.py FISH3D): (s, u, heading deg from along the line, fish)
LOTUS_RINGS = (1.0, 2.2)    # rings on the water round the boat (cycles_kit.set_rings): (amount, radius m)
FIREFLIES = 30              # warm points among the leaves
FIREFLY_S = (-40.0, 45.0)   # ... along this s
FIREFLY_CLEAR = 9.0         # m: none nearer the pool camera than this (a near one is a blown-out blob)
LOTUS_FRAME = [(34.0, 8.5, 4.2, 3.6, 25.0), (36.0, -9.0, 4.8, 4.0, 20.0), (32.0, 11.0, 2.6, 2.6, 30.0),
               (38.0, -12.0, 2.8, 2.8, 30.0), (31.0, 3.5, 6.2, 3.8, 12.0), (33.0, -4.5, 6.6, 3.4, 15.0),
               (33.0, 8.0, 1.6, 2.4, 28.0), (34.0, -8.0, 2.0, 2.6, 25.0),
               (26.5, 5.0, 3.6, 2.8, 20.0), (26.5, -6.5, 4.0, 3.0, 18.0), (28.0, 9.0, 2.2, 2.4, 30.0)]
#   framing leaves for the pool shot, by hand: (s, u, navel height m, radius m, tilt deg): 11..18 m ahead of the camera,
#   high, at both sides and over the top, so the cliffs, the gap and the boat stay open in the middle
LOTUS_PADS = [(-140.0, 20.0, 70, 0.75, 0.5, 1.6, 1.0),           # (s from, s to, count, share of the half width,
              (20.0, 130.0, 160, 0.85, 0.5, 1.8, 2.2)]             #   radius lo, hi m, thinning: >1 = fewer towards s to)
LOTUS_BANK_PADS = 0.22      # chance per step per bank of a pad on the water by the lane's edge (scene_layers has 0.85;
                            #   fewer here so the pale water shows in big pieces)
LOTUS_PAD_STEM_DEPTH = 2.0 # m, how far those stems go down (or to the floor)
LOTUS_SEED = 7
LOTUS_SUN = 0.0            # strength of a sun that lights ONLY the lotus (leaves, stems, pads, flowers) and whose
                            #   shadows only the lotus casts (Cycles light + shadow linking): so leaves in the cliffs'
                            #   shade can still glow from behind. 0 = off (physically consistent); it is a cheat: with
                            #   SUN_KEYS t=0 (-110, 38) the left cliff shades the whole pool, so without it nothing glows
LOTUS_SUN_DIR = (-150.0, 60.0)   # (azimuth, elevation) deg of that sun (0 = +y, + = right)
LOTUS_SUN_COLOUR = (1.0, 0.88, 0.62)
LOTUS_STEM_BOW = 0.08       # the stem's bow (share of its height)
LOTUS_STEM_W = 0.05         # m, stem radius (x 0.6 + 0.25 x the leaf's radius)
FIREFLY_H = (0.6, 3.5)      # m above the water
FIREFLY_R = 0.05            # m
FIREFLY_COLOUR = (1.0, 0.62, 0.22)
FIREFLY_BRIGHT = 25.0
# the boat (prop_boat_v1 + prop_oar_v1, orange as in the game), Lulu (char_lulu_v02), the dog (char_dog_v01)
BOAT_TINT = (0.95, 0.42, 0.12)   # the boat's orange (as on screen)
BOAT_TINT_MIX = 0.85        # 0 = the asset's own vertex colours, 1 = all BOAT_TINT (its light and dark kept)
BOAT_SINK = -0.16           # m, the hull's bottom under the water (the river scene's)
OAR_SPREAD = 1.25           # rad, the oars' angle out from the boat (the river scene's)
LULU_H = 1.1                # m (char_lulu_v03, the robot Lulu the game uses; v02 is Eva's boy in a coat)
LULU_ARM_OUT = 0.25         # the robot's arms, lowered from its rest pose: how far out from straight down
DOG_H = 0.42                # m (the river scene's)
DOG_IN_BOAT = (0.0, -1.0, 0.12)   # (sideways, along, up) m from the boat's middle: the dog at the bow
DOG_BESIDE = (0.8, 0.5)     # (sideways, ahead) m from Lulu on land

# ---- mist bands: (s, base above the floor m, height m, length along s m, density per m, low 0..1 (1 = lies on its
#      base, 0 = a floating band), extra width m beyond the walls)
MIST_BANDS = [(265.0, 0.0, 18.0, 110.0, 0.007, 1.0, 20.0),
              (430.0, 28.0, 45.0, 150.0, 0.004, 0.0, 30.0),
              (560.0, 0.0, 26.0, 120.0, 0.005, 1.0, 20.0),
              (650.0, 0.0, 16.0, 140.0, 0.007, 1.0, 60.0)]
MIST_LUMP = 0.0          # 0..1, lumpy density inside a band
MIST_LUMP_SIZE = 30.0       # m
MIST_ANISO = 0.35           # forward scattering: backlit mist glows
MIST_GAIN = 1.2             # x every band's density (the bands were almost invisible at 1)
# ---- far peaks: ranks of big simple ridges on the plateaus either side, beyond and above the gorge, each paler
PEAK_RANKS = [(1, 170.0, 380.0, 590.0, 80.0, 120.0, 70.0), (-1, 190.0, 380.0, 590.0, 95.0, 140.0, 70.0),
              (1, 240.0, -60.0, 520.0, 60.0, 150.0, 90.0), (-1, 260.0, -60.0, 520.0, 70.0, 170.0, 90.0),
              (1, 480.0, 40.0, 540.0, 140.0, 230.0, 150.0), (-1, 520.0, 40.0, 540.0, 160.0, 250.0, 150.0),
              (1, 850.0, 120.0, 560.0, 260.0, 330.0, 240.0), (-1, 900.0, 120.0, 560.0, 280.0, 350.0, 240.0)]
#   (side +1 left / -1 right, m out from the line to the crest, s from, s to, m the peaks rise over the wall tops,
#    m between peaks, m from crest to foot); not past the mouth (the desert ahead stays open)
PEAK_BACK_RANKS = [(1, 55.0, 470.0, 600.0, 160.0, 80.0, 22.0), (1, 110.0, 500.0, 610.0, 230.0, 110.0, 35.0),
                   (-1, 60.0, 470.0, 600.0, 120.0, 80.0, 22.0), (-1, 115.0, 500.0, 610.0, 200.0, 110.0, 35.0)]
#   back walls of the gorge itself, behind the far walls' brinks (crest this many m out from the wall's FOOT, i.e. HW +
#   this), so from shallows and dry they rise in receding steps inside the gap; same fields as PEAK_RANKS
PEAK_STEP = 8.0             # m between samples along a rank
PEAK_SHARP = 1.4            # a peak's profile (1 = straight sides, more = a pointed top on broad shoulders)
PEAK_SINK = 30.0            # m the ranks' feet sit under the wall tops (so they stand on the plateau)
PEAK_SEED = 5
PEAK_TINT = (0.92, 0.92, 1.0)   # their colour as a multiplier of the rock's (the haze does the rest)
MIST_KEYS = [(0.0, (1.0, 0.94, 0.86)), (0.5, (0.80, 0.78, 0.92)), (1.0, (0.55, 0.65, 1.0))]   # scatter colour by t

# ---- time of day. Keys over t (0 late afternoon .. 0.5 dusk .. 1 night); a None value at t = 1 means "the ending's"
T_OVERVIEW = 0.0
T_POOL = 0.0
T_SHALLOWS = 0.25
T_DRY = 0.45
T_SINK = 0.76
T_MOUTH = 1.0
SUN_KEYS = [(0.0, -128.0, 46.0, 4.5, (1.0, 0.93, 0.76)),
            (0.25, -176.0, 38.0, 7.5, (1.0, 0.90, 0.66)),
            (0.4, -140.0, 10.0, 3.0, (1.0, 0.66, 0.42)),
            (0.42, 60.0, 17.0, 10.0, (1.0, 0.62, 0.40)),
            (0.5, 65.0, 15.0, 10.0, (1.0, 0.54, 0.34)),
            (0.68, 72.0, 4.0, 3.0, (1.0, 0.50, 0.28)),
            (0.8, 75.0, -1.0, 0.0, (1.0, 0.45, 0.25)),
            (1.0, 70.0, -10.0, 0.0, (1.0, 0.45, 0.25))]   # (t, azimuth deg (0 = +y, + = right), elevation, strength, colour)
SUN_ANGLE = 0.8            # deg, the sun's size (shadow softness)
SUN_IN_WATER = True         # the sun's highlight shows in the water
SKY_TOP_KEYS = [(0.0, (0.40, 0.58, 0.84)), (0.25, (0.34, 0.54, 0.86)), (0.5, (0.26, 0.32, 0.64)),
                (0.75, (0.12, 0.17, 0.45)), (1.0, None)]
SKY_HORIZON_KEYS = [(0.0, (0.97, 0.91, 0.76)), (0.25, (0.90, 0.92, 0.90)), (0.5, (0.96, 0.70, 0.60)),
                    (0.75, (0.30, 0.34, 0.62)), (1.0, None)]
SKY_GRAD = 0.7              # sin elevation where the sky has reached its top colour (the ending's 0.7)
SKY_LIGHT_KEYS = [(0.0, 1.6), (0.25, 0.7), (0.5, 1.8), (0.7, 2.8), (1.0, None)]   # the sky's strength as light
SKY_LIGHT_COLOUR_KEYS = [(0.0, (0.46, 0.80, 1.0)), (0.3, (0.46, 0.50, 1.0)), (0.5, (0.80, 0.76, 1.0)), (0.7, (0.66, 0.68, 1.0)), (1.0, None)]
SUN_GLOW_KEYS = [(0.0, (0.35, 0.25, 0.12)), (0.25, (0.45, 0.28, 0.12)), (0.5, (0.55, 0.22, 0.10)),
                 (0.7, (0.0, 0.0, 0.0)), (1.0, (0.0, 0.0, 0.0))]   # warm glow low in the sky at the sun's azimuth
SUN_GLOW_SHARP = 6.0        # how narrow sideways
SUN_GLOW_HEIGHT = 0.35      # how high (sin elevation)
NIGHT_FADE = (0.55, 1.0)    # t over which the night-only parts of the sky come in (violet band, nebula, left dark,
                            #   moon glow, zenith dark, sand glitter, specks, rim line, star glow in the compositor)
STAR_FADE = (0.35, 0.8)     # t over which the stars come out
MOON_SHOW = (0.4, 0.75)     # t over which the moon's disc appears
MOONLIGHT_FADE = (0.45, 0.9) # t over which the moonlight (and fill) comes up to the ending's
EXPOSURE_KEYS = [(0.0, 0.15), (0.25, 0.1), (0.45, 0.8), (0.56, 1.0), (0.7, 0.5), (0.9, 0.0), (1.0, 0.0)]   # stops (0 at t = 1: the ending's)
AIR_KEYS = [(0.0, 150.0, 5000.0, 0.9), (0.3, 150.0, 4000.0, 0.9), (0.5, 60.0, 1400.0, 1.05), (0.75, 80.0, 800.0, 1.1), (1.0, 300.0, 1100.0, 1.15)]
#   (t, m before any air, reach m (63% at start + this), brightness of the air as a multiple of the sky's) -- now only
#   from HAZE_NIGHT_T on (the night's air, the ending's); before that the HAZE below
HAZE_KEYS = [(0.0, 60.0, 320.0, 0.8, (0.66, 0.70, 0.88), (1.0, 0.92, 0.80), 0.55, 45.0),
             (0.3, 95.0, 480.0, 0.85, (0.66, 0.78, 0.98), (1.0, 0.93, 0.80), 0.55, 45.0),
             (0.55, 90.0, 480.0, 0.75, (0.48, 0.50, 0.80), (0.95, 0.72, 0.66), 0.55, 40.0),
             (0.8, 60.0, 360.0, 0.65, (0.30, 0.34, 0.66), (0.62, 0.56, 0.78), 0.5, 40.0)]
#   (t, m from the camera before any haze, reach m (63 % of the amount at start + this; less = hazier sooner),
#    amount 0..1 (the most it takes), its colour looking away from the sun (cool), its colour looking towards the sun
#    (warm, bright), 0..1 how much of it keeps low (thicker under the camera's height, thinner up the faces),
#    m over which it thins going up)
HAZE_NIGHT_T = 0.9          # t from which the night's air (AIR_KEYS, the ending's) is used instead of the haze
HAZE_SUN_SHARP = 3.0        # how tightly the warm sun-side colour keeps to the sun's azimuth (more = narrower)
HAZE_LOW_BELOW = 5.0        # m: the haze counts as "low" from this far under the camera's height up
MOON_AZ = 8.0               # deg, the moon over the gate (overrides the ending's, whose frame looked elsewhere)
MOON_EL = 16.6              # deg (the ending's)

# ---- cameras. cam / look: (s, u, height m above the ground there (water or floor); or absolute z if "abs"),
#      lens mm, Lulu (s, u) or None, boat (s, u, extra yaw deg, on "water" / "beach") or None, Lulu in the boat
SHOTS = {
    "overview": {"cam": (25.0, 0.0, 88.0), "look": (270.0, 0.0, 0.0), "abs": True, "lens": 22.0,
                 "lulu": (62.0, 0.0), "boat": (62.0, 0.0, 15.0, "water"), "in_boat": True},
    "pool": {"cam": (-12.0, -0.5, 3.1), "look": (260.0, 2.0, 8.0), "lens": 26.0,
             "lulu": (-1.0, 0.4), "boat": (-1.0, 0.4, 0.0, "water"), "in_boat": True, "fstop": 4.0},
    "shallows": {"cam": (184.0, 3.0, 2.6), "look": (340.0, -6.0, 16.0), "lens": 26.0,
                 "lulu": (214.0, 2.5), "boat": (213.0, -1.2, 30.0, "beach"), "in_boat": False},
    "dry": {"cam": (328.0, -2.0, 2.4), "look": (520.0, 2.0, 12.0), "lens": 26.0, "lulu": (352.0, 3.0)},
    "sink": {"cam": (425.0, 3.0, 3.0), "look": (600.0, 0.0, 18.0), "lens": 22.0, "lulu": (444.0, -3.0)},
    "mouth": {"cam": (574.0, 0.0, 2.4), "look": (720.0, 0.0, 6.0), "lens": 18.0, "lulu": (597.0, -1.0)},
}
ASPECT = 1376 / 768         # the targets' width / height

# ---- render
SAMPLES = 128
# painting filter in the compositor (2026-11-24 scenery pass 3): an anisotropic Kuwahara over the whole frame, so near
#   grass and stones turn into brush patches; only for shots with t < PAINT_T (sink and mouth stay as they were)
PAINT_FILTER = 1.0          # 0..1, mix of the filtered frame (0 = off)
PAINT_SIZE = 4            # px at 960 wide (scaled with --res): the stroke size (more = bigger patches, softer forms)
PAINT_SHARP = 0.5           # 0..1, the Kuwahara's sharpness (more = crisper patch edges)
PAINT_ECCENTRICITY = 1.0    # 0..2, how elongated the strokes are along the image's edges
PAINT_T = 0.8               # only below this t
# ================================================================
# the scenery's LOOK (far massifs, clouds, plants, stones, open water: Tools/blender/gorge/scenery_kit.py, its SC_*
#   numbers), copied in here so --set can tune them too
sys.path.insert(0, HERE)
import scenery_kit  # noqa: E402  (next to this file)
globals().update(scenery_kit.look())

ap = argparse.ArgumentParser()
ap.add_argument("--out", required=True, help="a folder: pictures <out>/<prefix><shot>.png (absolute)")
ap.add_argument("--prefix", default="gorge_")
ap.add_argument("--shots", default="overview,pool,shallows,dry,sink,mouth")
ap.add_argument("--blend", default="", help="save the scene here (absolute; optional)")
ap.add_argument("--res", type=int, default=960, help="width in pixels")
ap.add_argument("--samples", type=int, default=0)
ap.add_argument("--set", action="append", default=[], metavar="NAME=VALUE")
ap.add_argument("--map", action="store_true", help="also write <out>/<prefix>map.png: the layout from above")
ap.add_argument("--export", default="", help="export mode: write the Unity package (export_gorge_unity.py) into this "
                "folder (absolute) and render nothing")
ap.add_argument("--export-opts", default="", help="export_gorge_unity options, e.g. ao=12,aodist=18,chunk=120,trial=1")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
if args.export:
    args.shots = "pool"     # (export mode: no night shot in the run, so scenery_kit builds no volume clouds)
for _kv in args.set:
    _k, _v = _kv.split("=", 1)
    _k = _k.strip()
    if not _k.isupper() or _k not in globals():
        raise SystemExit(f"[gorge] --set: no LOOK number called {_k}")
    globals()[_k] = ast.literal_eval(_v.strip())
    print(f"[gorge] {_k} = {globals()[_k]!r}")
if args.samples:
    SAMPLES = args.samples
T0 = time.time()

# the night values every time-of-day blend ends at (after --set, so the ending's numbers can be tuned here too)
NIGHT = {k: globals()[k] for k in ("SKY_TOP", "SKY_HORIZON", "SKY_LEFT_AMOUNT", "SKY_GLOW", "SKY_LIGHT",
                                   "SKY_LIGHT_COLOUR", "SKY_ZENITH_DARK", "SKY_LOW", "SKY_BAND", "SKY_NEBULA",
                                   "STAR_GLOW", "FOG_START", "FOG_DIST", "FOG_BRIGHT", "WATER_REFLECT")}


# ================================================================ small helpers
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


def nsstep(e0, e1, x):
    t = np.clip((x - e0) / (e1 - e0), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def violet(c, k):
    p = (c[0] + 0.5 * (c[2] - c[0]), c[1] * 0.85, c[2])
    return tuple(a + (b - a) * k for a, b in zip(c, p))


def key_t(keys, t, night=None):
    """Linear interpolation over (t, value, ...) keys; value None = `night`. Values may be numbers or tuples."""
    ks = [(k[0], night if k[1] is None else k[1]) for k in keys]
    if t <= ks[0][0]:
        return ks[0][1]
    for (t0, v0), (t1, v1) in zip(ks, ks[1:]):
        if t <= t1:
            f = (t - t0) / max(t1 - t0, 1e-9)
            if isinstance(v0, (tuple, list)):
                return tuple(a + (b - a) * f for a, b in zip(v0, v1))
            return v0 + (v1 - v0) * f
    return ks[-1][1]


def keys_multi(keys, t):
    """(t, a, b, c, ...) keys -> the interpolated tuple (a, b, c, ...)."""
    for i in range(len(keys)):
        if t <= keys[i][0] or i == len(keys) - 1:
            if i == 0 or t >= keys[-1][0]:
                return keys[i][1:]
            k0, k1 = keys[i - 1], keys[i]
            f = (t - k0[0]) / max(k1[0] - k0[0], 1e-9)
            out = []
            for a, b in zip(k0[1:], k1[1:]):
                if isinstance(a, (tuple, list)):
                    out.append(tuple(x + (y - x) * f for x, y in zip(a, b)))
                else:
                    out.append(a + (b - a) * f)
            return tuple(out)
    return keys[-1][1:]


class Prof:
    """A smooth function of s from (s, value) keys: linear between keys, then a gaussian blur of PROFILE_BLUR m.
    Values may be colours (tuples)."""

    def __init__(self, keys, blur=None, lo=-800.0, hi=2600.0, step=1.0):
        blur = PROFILE_BLUR if blur is None else blur
        ks = np.array([k[0] for k in keys], float)
        vs = np.array([k[1] for k in keys], float)
        if vs.ndim == 1:
            vs = vs[:, None]
        self.g = np.arange(lo, hi + step, step)
        cols = []
        for c in range(vs.shape[1]):
            v = np.interp(self.g, ks, vs[:, c])
            if blur > 0:
                r = int(3 * blur / step)
                x = np.arange(-r, r + 1) * step
                w = np.exp(-0.5 * (x / blur) ** 2)
                w /= w.sum()
                v = np.convolve(np.pad(v, r, mode="edge"), w, mode="valid")
            cols.append(v)
        self.v = np.stack(cols, 1)
        self.scalar = len(cols) == 1

    def __call__(self, s):
        s = np.asarray(s, float)
        out = np.stack([np.interp(s, self.g, self.v[:, c]) for c in range(self.v.shape[1])], -1)
        return out[..., 0] if self.scalar else out


def _frac(v):
    return v - np.floor(v)


def hash1(i, seed):
    return _frac(np.sin(i * 127.1 + seed * 311.7 + 0.37) * 43758.5453)


def vnoise1(x, seed):
    i = np.floor(x)
    f = x - i
    u = f * f * (3 - 2 * f)
    a, b = hash1(i, seed), hash1(i + 1, seed)
    return a + (b - a) * u


def hash2(ix, iy, seed):
    return _frac(np.sin(ix * 127.1 + iy * 311.7 + seed * 74.7 + 0.13) * 43758.5453)


def vnoise2(x, y, seed):
    ix, iy = np.floor(x), np.floor(y)
    fx, fy = x - ix, y - iy
    ux, uy = fx * fx * (3 - 2 * fx), fy * fy * (3 - 2 * fy)
    a, b = hash2(ix, iy, seed), hash2(ix + 1, iy, seed)
    c, d = hash2(ix, iy + 1, seed), hash2(ix + 1, iy + 1, seed)
    return a + (b - a) * ux + (c - a) * uy + (a - b - c + d) * ux * uy


def fbm2(x, y, seed, octaves=3, gain=0.5, lac=2.03):
    tot, amp, nrm, f = 0.0, 1.0, 0.0, 1.0
    for o in range(octaves):
        tot = tot + amp * vnoise2(x * f, y * f, seed + 13 * o)
        nrm += amp
        amp *= gain
        f *= lac
    return tot / nrm


def kd_build(xs, ys):
    kd = kdtree.KDTree(len(xs))
    for i, (x, y) in enumerate(zip(xs, ys)):
        kd.insert((float(x), float(y), 0.0), i)
    kd.balance()
    return kd


def kd_nearest(kd, X, Y):
    idx = np.empty(len(X), dtype=np.int64)
    for i, (x, y) in enumerate(zip(X.tolist(), Y.tolist())):
        idx[i] = kd.find((x, y, 0.0))[1]
    return idx


# ================================================================ the path and the profiles
class Path:
    def __init__(self, pts, origin, step=0.5):
        P = np.array(pts, float)
        Pp = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
        segs, o_idx, count = [], 0, 0
        for i in range(1, len(Pp) - 2):
            p0, p1, p2, p3 = Pp[i - 1], Pp[i], Pp[i + 1], Pp[i + 2]
            if i - 1 == origin:
                o_idx = count
            n = max(2, int(np.linalg.norm(p2 - p1) / step))
            t = np.linspace(0.0, 1.0, n, endpoint=False)[:, None]
            c = 0.5 * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t ** 2 + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3)
            segs.append(c)
            count += n
        segs.append(P[-1:])
        xy = np.vstack(segs)
        d = np.r_[0.0, np.cumsum(np.linalg.norm(np.diff(xy, axis=0), axis=1))]
        self.s = d - d[o_idx]
        self.x, self.y = xy[:, 0], xy[:, 1]
        self.tx, self.ty = self.tangent(self.s)
        self.kd = kd_build(self.x, self.y)

    def point(self, s):
        return np.interp(s, self.s, self.x), np.interp(s, self.s, self.y)

    def tangent(self, s):
        x1, y1 = self.point(np.asarray(s, float) - 1.0)
        x2, y2 = self.point(np.asarray(s, float) + 1.0)
        d = np.maximum(np.hypot(x2 - x1, y2 - y1), 1e-9)
        return (x2 - x1) / d, (y2 - y1) / d

    def project(self, X, Y):
        """(s, u) of world points: u + = left of the line."""
        j = kd_nearest(self.kd, X, Y)
        dx, dy = X - self.x[j], Y - self.y[j]
        s = self.s[j] + dx * self.tx[j] + dy * self.ty[j]
        u = dx * -self.ty[j] + dy * self.tx[j]
        return s, u


PATH = Path(PATH_POINTS, PATH_ORIGIN)
BASE, HW, DISH, TOP = Prof(BASE_KEYS), Prof(HW_KEYS), Prof(DISH_KEYS), Prof(TOP_KEYS)
RAMP_H, RAMP_W = Prof(RAMP_H_KEYS), Prof(RAMP_W_KEYS)
DRIFT, RIPK, GLITK = Prof(DRIFT_KEYS), Prof(RIPPLE_S_KEYS), Prof(GLITTER_S_KEYS)
TALUS = Prof(TALUS_KEYS, blur=20.0)
_night_sand = violet(GROUND_COLOUR, GROUND_PURPLE)
SAND_COL = Prof([(k[0], [lin(c) for c in (k[1] if k[1] is not None else _night_sand)]) for k in SAND_KEYS])
ROCK_COL = Prof([(k[0], [lin(c) for c in k[1]]) for k in ROCK_KEYS])
print(f"[gorge] path {PATH.s[0]:.0f} .. {PATH.s[-1]:.0f} m")


def waver(w, seeds_scale=1.0, seed_ofs=0):
    out = np.zeros_like(w)
    for amp, length, seed in WAVER:
        out += amp * seeds_scale * (vnoise1(w / length, seed + seed_ofs) - 0.5) * 2.0
    return out


# ================================================================ walls
class Wall:
    """One side's foot line (dense, 1 m) with its face normals and s, and its swept mesh."""

    def __init__(self, side):
        self.side = side                       # +1 = left of the line, -1 = right
        ss = np.arange(S_START, S_MOUTH + 1e-6, 1.0)
        px, py = PATH.point(ss)
        tx, ty = PATH.tangent(ss)
        nx, ny = -ty, tx
        off = np.maximum(HW(ss) + waver(ss, 1.0, 10 * side), FOOT_MIN * HW(ss))
        # spurs: the wall steps in towards the line here and there, from alternate sides (separate silhouettes to layer)
        for (sp_s, sp_side, sp_d, sp_w) in SPURS:
            if sp_side == side:
                g = np.clip(1.0 - np.abs(ss - sp_s) / sp_w, 0.0, 1.0)
                off = off - sp_d * g * g * (3.0 - 2.0 * g)
        off = np.maximum(off, SPUR_MIN * HW(ss))
        fx, fy = px + side * off * nx, py + side * off * ny
        # the shoulder: turn outwards round SHOULDER_R, then the escarpment straight on sideways
        ex, ey, Tx, Ty = fx[-1], fy[-1], tx[-1], ty[-1]
        ox, oy = side * nx[-1], side * ny[-1]
        R = SHOULDER_R
        th = np.arange(1, int(R * math.pi / 2) + 1) / int(R * math.pi / 2) * (math.pi / 2)
        ax = ex + R * ox - R * ox * np.cos(th) + R * Tx * np.sin(th)
        ay = ey + R * oy - R * oy * np.cos(th) + R * Ty * np.sin(th)
        ll = np.arange(1.0, ESC_LEN + 1e-6, 1.0)
        wv = waver(ll + 1000.0, ESC_WAVER, 20 * side)
        bx = ex + R * ox + R * Tx + ox * ll + Tx * wv
        by = ey + R * oy + R * Ty + oy * ll + Ty * wv
        X = np.r_[fx, ax, bx]
        Y = np.r_[fy, ay, by]
        d = np.r_[0.0, np.cumsum(np.hypot(np.diff(X), np.diff(Y)))]
        # resample at 1 m along its own length
        w = np.arange(0.0, d[-1], 1.0)
        self.x, self.y = np.interp(w, d, X), np.interp(w, d, Y)
        n_gorge = len(fx)
        sw = np.r_[ss, S_MOUTH + (d[n_gorge:] - d[n_gorge - 1])]
        self.s = np.interp(w, d, sw)
        self.esc = (self.s > S_MOUTH + 0.5).astype(float)        # 1 round the shoulder and along the escarpment
        gx, gy = np.gradient(self.x), np.gradient(self.y)
        g = np.maximum(np.hypot(gx, gy), 1e-9)
        self.tx, self.ty = gx / g, gy / g
        # face normal (towards the open side): left wall = right normal of its direction, right wall = left normal
        self.nx, self.ny = side * self.ty, side * -self.tx
        self.w = w
        self.kd = kd_build(self.x, self.y)
        # the FRAME: the foot line smoothed; the sections are laid out along its normals, so they never cross where
        # the raw foot wanders (the raw foot's offset from the frame, o, is taken up inside each section)
        self.fx_, self.fy_ = gsmooth(self.x, FRAME_SMOOTH), gsmooth(self.y, FRAME_SMOOTH)
        gx, gy = np.gradient(self.fx_), np.gradient(self.fy_)
        g = np.maximum(np.hypot(gx, gy), 1e-9)
        self.ftx, self.fty = gx / g, gy / g
        self.fnx, self.fny = side * self.fty, side * -self.ftx
        self.o = (self.x - self.fx_) * self.fnx + (self.y - self.fy_) * self.fny   # + = raw foot nearer the valley
        self.fkd = kd_build(self.fx_, self.fy_)
        # how deep a section may reach into the rock before it meets its neighbours (the frame's curvature on the
        # rock side), with a safety share, the minimum over +-SECTION_WINDOW m
        bx, by = -self.fnx, -self.fny
        kk = np.gradient(bx) * self.ftx + np.gradient(by) * self.fty
        dlim = np.where(kk < -1e-6, -1.0 / np.minimum(kk, -1e-6), 1e6) * SECTION_SAFETY
        r = int(SECTION_WINDOW)
        dl = np.pad(dlim, r, mode="edge")
        self.dlim = np.lib.stride_tricks.sliding_window_view(dl, 2 * r + 1).min(axis=1)
        # the brink's height wanders in straight segments (not a smooth wave): clean tops with corners
        self.top = TOP(self.s) + TOP_VAR * (pwl(w, TOP_VAR_LEN, 5 + 7 * side) * 2.0 - 1.0)
        self.build_sections()

    def build_sections(self):
        """Every 1 m: the cross-section (d into the rock from the raw foot, z), and where the upland takes over."""
        side = self.side
        npt = len(self.x)
        hwk = HW(np.minimum(self.s, S_MOUTH))
        FF = FacetField(self)
        # the face's height range for the facet field: smooth along the wall (so a plane stays a plane)
        zvs = gsmooth(BASE(self.s) + DISH(self.s) + 0.5 * RAMP_H(self.s), 20.0, "edge")
        tops = gsmooth(self.top, 20.0, "edge")
        leans = FACE_LEAN * (1.0 - FACE_LEAN_VAR + 2 * FACE_LEAN_VAR * pwl(self.w, 45.0, 7 + 3 * side))
        ledge_n = [(pwl(self.w, LEDGE_VAR_LEN, 30 + li + 3 * side), pwl(self.w, LEDGE_VAR_LEN, 40 + li + 3 * side))
                   for li in range(len(LEDGES))]
        self.secs = np.empty((npt, 1 + M_FACE + M_TOP, 2))
        self.upland_in = np.empty(npt)
        self.edge = np.zeros((npt, 1 + M_FACE + M_TOP))
        self.slabc = np.ones((npt, 1 + M_FACE + M_TOP, 3))
        self.dip = np.zeros((npt, 1 + M_FACE + M_TOP))
        RL = Relief(self)
        OFF = np.zeros((npt, 1 + M_FACE + M_TOP))
        DR = np.zeros(npt)
        self.squeezed = 0
        for k in range(npt):
            s, w = float(self.s[k]), float(self.w[k])
            z0 = float(BASE(s)) - WALL_BURY
            zv = float(BASE(s) + DISH(s) + 0.5 * RAMP_H(s))
            top = float(self.top[k])
            led = []
            for li, (fr, wd, rs) in enumerate(LEDGES[:max(0, LEDGE_COUNT)]):
                n1, n2 = float(ledge_n[li][0][k]), float(ledge_n[li][1][k])
                led.append((fr + LEDGE_VAR[0] * (n1 - 0.5) * 2, wd * (1 - LEDGE_VAR[1] + 2 * LEDGE_VAR[1] * n2), rs))
            sec, d_r = wall_section(z0, zv, top, float(leans[k]), led)
            # the facet field: a flat-planed offset, the same field for all sections (planes span many sections)
            hn = max(float(tops[k] - zvs[k]), 5.0)
            h = (np.minimum(sec[:, 1], top) - zvs[k]) / hn
            off, edge, tid, ntid, tdist = FF.at(w, h, hn)
            off = np.maximum(off, -FACET_OUT * float(hwk[k]))       # planes never stand out far into the valley
            # relief (2026-11-23): clefts, buttresses, overhang roofs, the talus apron at the foot (RELIEF_*)
            hfr = (sec[:, 1] - zv) / max(top - zv, 5.0)
            rel = RL.at(w, s, hfr)
            off = np.maximum(off + rel, -RELIEF_OUT * float(hwk[k]))
            off[0] = 0.0
            self.edge[k] = edge
            # the slab's colour: its own family and value, blended 50/50 with the neighbour across the nearest true facet
            #   edge and fading over SLAB_BAND m, so the border lies on the crease itself, not on the mesh's grid
            sa_ = _frac(np.sin((tid + 1000.0 * (side > 0)) * 12.9898) * 43758.5453)
            sb_ = _frac(np.sin((ntid + 1000.0 * (side > 0)) * 12.9898) * 43758.5453)
            wb = 0.5 * (1.0 - np.clip(tdist / max(SLAB_BAND, 0.1), 0.0, 1.0))
            self.slabc[k] = slab_mult(sa_) * (1.0 - wb)[:, None] + slab_mult(sb_) * wb[:, None]
            self.dip[k] = (_frac(sa_ * 7.13) - 0.5) * 2.0 * math.radians(BRUSH_DIP)
            self.secs[k, :, 0] = sec[:, 0]
            self.secs[k, :, 1] = sec[:, 1]
            OFF[k] = off
            DR[k] = d_r
        # the bevel: the planes' offsets softened over FACET_SOFT m along the wall and up the face (only the offsets:
        #   the planes stay flat inside, their meeting edges get a small round)
        if FACET_SOFT > 0:
            OFF = np.apply_along_axis(lambda v: gsmooth(v, FACET_SOFT, "edge"), 0, OFF)
            step = max(float(np.median(np.hypot(*np.diff(self.secs[len(self.x) // 2, 1:M_FACE + 1], axis=0).T))), 0.3)
            OFF[:, 1:] = np.apply_along_axis(lambda v: gsmooth(v, FACET_SOFT / step, "edge"), 1, OFF[:, 1:])
        self.recess = OFF.copy()                               # (m the face stands back into the rock: the recess tone)
        for k in range(npt):
            dd = self.secs[k, :, 0] + OFF[k]
            d_brink = DR[k] + float(OFF[k, M_FACE])
            # never deeper than the frame allows (squeeze the section towards its foot)
            sc = 1.0
            if dd.max() - self.o[k] > self.dlim[k]:
                sc = max(0.15, (self.dlim[k] + self.o[k]) / max(dd.max(), 1e-3))
                self.squeezed += 1
            self.secs[k, :, 0] = np.where(dd > 0, dd * sc, dd)
            self.upland_in[k] = sc * (d_brink + UPLAND_GAP)

    def upland(self, X, Y):
        """(share 0..1, height) of the upland behind this wall at world points."""
        k = kd_nearest(self.fkd, X, Y)
        dx, dy = X - self.fx_[k], Y - self.fy_[k]
        behind = self.o[k] - (dx * self.fnx[k] + dy * self.fny[k])
        along = dx * self.ftx[k] + dy * self.fty[k]
        ui = self.upland_in[k]
        m = nsstep(ui, ui + UPLAND_EDGE, behind)
        end = ((k == 0) & (along < 0)) | ((k == len(self.x) - 1) & (along > 0))
        m = np.where(end, m * np.exp(-(along / 40.0) ** 2), m)
        h = self.top[k] - UPLAND_SINK + PLATEAU_RISE * np.clip((behind - ui) / PLATEAU_BACK, 0.0, 1.0) ** 2
        return m, h

    def ramp(self, X, Y):
        """The sand ramp against this wall at world points (m)."""
        k = kd_nearest(self.kd, X, Y)
        dx, dy = X - self.x[k], Y - self.y[k]
        xin = dx * self.nx[k] + dy * self.ny[k]
        along = dx * self.tx[k] + dy * self.ty[k]
        sf = self.s[k]
        R, W = RAMP_H(sf), RAMP_W(sf)
        q = np.clip(xin / np.maximum(W, 0.1), 0.0, 1.0)
        r = R * (1.0 - q) ** RAMP_POW
        # beyond either end of the wall the ramp dies away
        end = ((k == 0) & (along < 0)) | ((k == len(self.x) - 1) & (along > 0))
        r = np.where(end, r * np.exp(-(along / np.maximum(W, 1.0)) ** 2), r)
        return r




# ================================================================ the floor's height
def thread_u(s):
    return THREAD_OFFSET * -1.0 + THREAD_AMP * np.sin(2 * math.pi * s / THREAD_LEN + 1.3) \
        + 0.4 * THREAD_AMP * np.sin(2 * math.pi * s / (THREAD_LEN * 0.43) + 0.2)


def make_dunes():
    rnd = random.Random(DUNE_SEED)
    out = []
    tries = 0
    while len(out) < DUNE_COUNT and tries < DUNE_COUNT * 50:
        tries += 1
        s = rnd.uniform(*DUNE_S)
        u = rnd.uniform(-DUNE_U, DUNE_U)
        if s < DUNE_CLEAR[1] and abs(u) < DUNE_CLEAR[0]:
            continue
        px, py = PATH.point(s)
        tx, ty = PATH.tangent(s)
        x, y = float(px - u * ty), float(py + u * tx)
        h = rnd.uniform(*DUNE_H) * (0.6 + 0.4 * min(1.0, (s - DUNE_S[0]) / 300.0))
        a = rnd.uniform(*DUNE_LONG)
        b = rnd.uniform(*DUNE_SHORT)
        ang = math.radians(DUNE_DIR[0] + rnd.uniform(-DUNE_DIR[1], DUNE_DIR[1]))
        asym = rnd.uniform(*DUNE_ASYM_RANGE)
        out.append((x, y, h, a, b, ang, asym))
    return out


DUNES = make_dunes()


def dunes_at(X, Y):
    acc = np.zeros_like(X)
    for (x, y, h, a, b, ang, asym) in DUNES:
        dx, dy = X - x, Y - y
        lx = dx * math.cos(ang) + dy * math.sin(ang)
        ly = -dx * math.sin(ang) + dy * math.cos(ang)
        bb = np.where(ly > 0, b * (1 + asym), b * (1 - asym))
        v = h * np.exp(-(lx / a) ** 2 - (ly / bb) ** 2)
        acc += v ** DUNE_P
    return acc ** (1.0 / DUNE_P)


def make_boulders():
    """A handful of big slabs fallen from the walls onto the dry bed: (x, y, size m, seed). Kept off the walking line
    (BOULDER_CLEAR) and away from every shot's camera and Lulu."""
    rnd = random.Random(BOULDER_SEED)
    keep = []
    for sh in SHOTS.values():
        for key in ("cam", "lulu"):
            if sh.get(key) and not sh.get("abs"):
                keep.append((sh[key][0], sh[key][1]))
    out, tries = [], 0
    while len(out) < BOULDER_COUNT and tries < BOULDER_COUNT * 60:
        tries += 1
        s = rnd.uniform(*BOULDER_S)
        hw = float(HW(s))
        u = rnd.choice((-1, 1)) * rnd.uniform(BOULDER_CLEAR, max(BOULDER_CLEAR + 1.0, hw * BOULDER_OUT))
        if any(math.hypot(s - ks, u - ku) < BOULDER_KEEP for ks, ku in keep):
            continue
        size = BOULDER_SIZE[0] + (BOULDER_SIZE[1] - BOULDER_SIZE[0]) * rnd.random() ** 1.6
        px, py = PATH.point(s)
        tx, ty = PATH.tangent(s)
        x, y = float(px - u * ty), float(py + u * tx)
        if any(math.hypot(x - ox, y - oy) < (size + os_) * 0.8 for ox, oy, os_, _ in out):
            continue
        out.append((x, y, size, rnd.randrange(1 << 30)))
    return out


BOULDERS = make_boulders()


def drifts(X, Y, s, u):
    """0..~1 per point: the drift field's shape (before DRIFT's height): parallel crest lines across the wind, bent by a
    slow warp, each a sawtooth with a gentle back and a steep slip face, broken into pieces, zero near the line."""
    a = math.radians(DRIFT_DIR)
    ph = (s * math.cos(a) + u * math.sin(a)) / DRIFT_LEN
    ph = ph + DRIFT_WARP * (fbm2(X / DRIFT_WARP_LEN, Y / DRIFT_WARP_LEN, 41) - 0.5) * 2.0
    x = ph - np.floor(ph)
    rise = 1.0 - DRIFT_SLIP
    back = np.clip(x / rise, 0.0, 1.0) ** DRIFT_BACK_POW                     # the windward back, up to the crest
    slip = 1.0 - np.clip((x - rise) / DRIFT_SLIP, 0.0, 1.0)                  # the slip face, down from it
    f = np.where(x < rise, back, slip)
    f = f + DRIFT_ROUND * (f * f * (3.0 - 2.0 * f) - f)
    if DRIFT_PATCH > 0:
        pz = fbm2(X / DRIFT_PATCH_LEN, Y / DRIFT_PATCH_LEN, 43)
        f = f * (1.0 - DRIFT_PATCH + DRIFT_PATCH * nsstep(DRIFT_PATCH_CUT[0], DRIFT_PATCH_CUT[1], pz))
    return f * nsstep(DRIFT_CLEAR[0], DRIFT_CLEAR[1], np.abs(u))


def floor_eval(X, Y, want_upland=False):
    """Heights and attributes of the floor at world points: (z, s, u, chan, ramp) [+ upland share 0..1]."""
    X = np.asarray(X, float)
    Y = np.asarray(Y, float)
    s, u = PATH.project(X, Y)
    hw = HW(s)
    inside = 1.0 - nsstep(S_MOUTH - 20.0, S_MOUTH + 80.0, s)
    z = BASE(s) + DISH(s) * np.clip(np.abs(u) / hw, 0.0, 1.4) ** 2 * inside
    rl, rr = WALLS[0].ramp(X, Y), WALLS[1].ramp(X, Y)
    ramp = (rl ** RAMP_COMBINE + rr ** RAMP_COMBINE) ** (1.0 / RAMP_COMBINE)
    z = z + ramp
    # sand tongues in the shallows
    a0, a1, a2, a3 = TONGUE_S
    win = nsstep(a0, a1, s) * (1.0 - nsstep(a2, a3, s))
    if TONGUE_AMP > 0:
        z = z + win * TONGUE_AMP * (fbm2(s / TONGUE_LEN, u / TONGUE_W, TONGUE_SEED) - 0.5) * 2.0
    ls, lu, lr, lh = LANDING
    z = z + lh * np.exp(-((s - ls) ** 2 + (u - lu) ** 2) / (lr * lr))
    # soft swells on the dry floor
    if FLOOR_NOISE > 0:
        z = z + FLOOR_NOISE * nsstep(FLOOR_NOISE_S[0], FLOOR_NOISE_S[1], s) * \
            (fbm2(X / FLOOR_NOISE_LEN, Y / FLOOR_NOISE_LEN, 7) - 0.5) * 2.0
    # drifts: small dunes with a crest line, a long gentle windward back and a short steep slip face (the ending's
    #   dunes' asymmetry), growing along s; kept off the walking line (DRIFT_CLEAR) and broken into pieces (DRIFT_PATCH)
    dh = DRIFT(s)
    if np.any(dh > 0.01):
        z = z + drifts(X, Y, s, u) * dh
    # the thread's channel
    t0, t1, t2, t3 = THREAD_S
    cwin = nsstep(t0, t1, s) * (1.0 - nsstep(t2, t3, s))
    cw = np.full_like(s, CH_W)
    cd = np.full_like(s, CH_DEPTH)
    for ps, pw, pd, pl in THREAD_POOLS:
        g = np.exp(-((s - ps) / pl) ** 2)
        cw = cw + pw * g
        cd = cd + pd * g
    chan = cwin * cd * np.exp(-((u - thread_u(s)) / cw) ** 2)
    z = z - chan
    # the stream's last cut: low banks either side of the thread (a drying bed, not a sheet)
    if CH_BANK_H > 0:
        du_ = np.abs(u - thread_u(s)) - cw * CH_BANK_AT
        z = z + cwin * CH_BANK_H * np.exp(-(du_ / (cw * CH_BANK_W)) ** 2)
    # sand banked against the fallen boulders (and, on the wind's side, a little further)
    for (bx, by, bsz, _bs) in BOULDERS:
        r2 = ((X - bx) ** 2 + (Y - by) ** 2) / (bsz * BOULDER_BANK_REACH) ** 2
        z = z + BOULDER_BANK * bsz * np.exp(-r2)
    # the open desert past the mouth
    opn = nsstep(S_MOUTH, S_MOUTH + 110.0, s)
    if np.any(opn > 0):
        k = opn > 0
        z[k] = z[k] + opn[k] * (dunes_at(X[k], Y[k]) + SWELL_AMP * (fbm2(X[k] / SWELL_LEN, Y[k] / SWELL_LEN, 31) - 0.5) * 2)
    # the upland: behind each wall's brink the top of the range is part of this height field (rock material)
    upl = np.zeros_like(z)
    zu = np.full_like(z, -1e9)
    for wall in WALLS:
        m, h = wall.upland(X, Y)
        zu = np.where(m > 0.0, np.maximum(zu, h), zu)
        upl = np.maximum(upl, m)
    z = z + upl * (np.maximum(z, zu) - z)
    if want_upland:
        return z, s, u, chan, ramp, upl
    return z, s, u, chan, ramp


# ================================================================ mesh helpers
def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def grid_mesh(name, V, rows, cols, flip=False):
    """A mesh from a rows x cols grid of vertices (row-major)."""
    i, j = np.meshgrid(np.arange(rows - 1), np.arange(cols - 1), indexing="ij")
    a = (i * cols + j).ravel()
    if flip:
        faces = np.stack([a, a + cols, a + cols + 1, a + 1], 1)
    else:
        faces = np.stack([a, a + 1, a + cols + 1, a + cols], 1)
    me = bpy.data.meshes.new(name)
    me.from_pydata(V.tolist(), [], faces.tolist())
    me.update()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    return me


def set_attr(me, name, vals):
    at = me.attributes.new(name, "FLOAT", "POINT")
    at.data.foreach_set("value", np.asarray(vals, np.float32).ravel())


def set_colour(me, name, rgb):
    at = me.color_attributes.new(name, "FLOAT_COLOR", "POINT")
    rgba = np.ones((len(rgb), 4), np.float32)
    rgba[:, :3] = rgb
    at.data.foreach_set("color", rgba.ravel())


def grid_axis(lo, hi, zones, grow, cmax):
    """Ascending coordinates lo..hi: cell `c` inside each zone (a, b), growing by `grow` per m outside, max cmax."""
    def step(v):
        return min(cmax, min(c + grow * max(a - v, v - b, 0.0) for (a, b), c in zones))
    mid = 0.5 * (zones[0][0][0] + zones[0][0][1])
    up, v = [], mid
    while v < hi:
        up.append(v)
        v += step(v)
    up.append(hi)
    down, v = [], mid - step(mid)
    while v > lo:
        down.append(v)
        v -= step(v)
    down.append(lo)
    return np.array(down[::-1] + up)


# ================================================================ build: floor
def build_floor():
    t = time.time()
    ss = np.arange(S_START, S_END, 2.0)
    px, py = PATH.point(ss)
    xs = grid_axis(px.min() - FLOOR_EXTENT, px.max() + FLOOR_EXTENT,
                   [((px.min() - FLOOR_MARGIN, px.max() + FLOOR_MARGIN), FLOOR_CELL)], FLOOR_GROW, FLOOR_MAX)
    ys = grid_axis(py.min() - 40.0, py.max() + 500.0, [((py.min() - 20.0, py.max()), FLOOR_CELL)], FLOOR_GROW, FLOOR_MAX)
    XX, YY = np.meshgrid(xs, ys)
    X, Y = XX.ravel(), YY.ravel()
    print(f"[gorge] floor grid {len(xs)} x {len(ys)} = {len(X)} vertices")
    z, s, u, chan, ramp, upl = floor_eval(X, Y, want_upland=True)
    if UPLAND_BLUR > 0:
        # smooth the upland's inside (where one wall's top meets another part's, the nearest top jumps: a step)
        ny_, nx2 = len(ys), len(xs)
        Z = z.reshape(ny_, nx2)
        U = upl.reshape(ny_, nx2)
        r = int(UPLAND_BLUR)
        B = Z.copy()
        for _ in range(2):
            for ax in (0, 1):
                pad = [(0, 0), (0, 0)]
                pad[ax] = (r + 1, r)
                c = np.cumsum(np.pad(B, pad, mode="edge"), axis=ax)
                B = ((c[2 * r + 1:, :] - c[:-2 * r - 1, :]) if ax == 0 else (c[:, 2 * r + 1:] - c[:, :-2 * r - 1])) / (2 * r + 1)
        er = np.lib.stride_tricks.sliding_window_view(np.pad(U, 2 * r, mode="edge"), (4 * r + 1, 4 * r + 1)).min(axis=(2, 3))
        z = (Z + er * (B - Z)).ravel()
    V = np.stack([X, Y, z], 1)
    me = grid_mesh("floor", V, len(ys), len(xs))
    # the upland's faces take the rock material (slot 1)
    nx_ = len(xs)
    i, j = np.meshgrid(np.arange(len(ys) - 1), np.arange(nx_ - 1), indexing="ij")
    a = (i * nx_ + j).ravel()
    fu = 0.25 * (upl[a] + upl[a + 1] + upl[a + nx_] + upl[a + nx_ + 1])
    me.polygons.foreach_set("material_index", (fu > 0.5).astype(np.int32))
    set_attr(me, "hf", z - BASE(s))
    set_attr(me, "edge", np.zeros_like(z))
    set_colour(me, "rockc", ROCK_COL(s))
    set_colour(me, "sandc", SAND_COL(s))
    set_attr(me, "s", s)
    set_attr(me, "ripk", RIPK(s))                           # (the ending's wind ripples, by s)
    set_attr(me, "glitk", GLITK(s))                         # (its sheen and glitter, by s)
    wet = np.where(s < WATER_END + 15.0, 1.0 - nsstep(WATER_Z, WATER_Z + WET_BAND, z), 0.0)
    wet = np.maximum(wet, nsstep(0.04, 0.2, chan))
    set_attr(me, "wet", wet)
    mossy = (1.0 - nsstep(FLOOR_MOSS_S[0], FLOOR_MOSS_S[1], s)) * nsstep(WATER_Z + 0.1, WATER_Z + 0.5, z)
    set_attr(me, "mossy", mossy)
    set_colour(me, "base", SAND_COL(s))
    ob = link(bpy.data.objects.new("floor", me))
    print(f"[gorge] floor built in {time.time() - t:.1f} s (z {z.min():.1f} .. {z.max():.1f})")
    return ob


# ================================================================ build: walls
def chaikin(pts, n):
    p = np.asarray(pts, float)
    for _ in range(n):
        q = [p[0]]
        for a, b in zip(p[:-1], p[1:]):
            q.append(0.75 * a + 0.25 * b)
            q.append(0.25 * a + 0.75 * b)
        q.append(p[-1])
        p = np.array(q)
    return p


def resample(p, m):
    d = np.r_[0.0, np.cumsum(np.hypot(*np.diff(p, axis=0).T))]
    t = np.linspace(0.0, d[-1], m)
    return np.stack([np.interp(t, d, p[:, 0]), np.interp(t, d, p[:, 1])], 1)


def wall_section(z0, zv, top, lean, ledges):
    """(d, z) points of one cross-section and the brink's d: d = m into the rock from the foot, z up. Lip, faces with
    ledges, a rounded brink, a short strip of top that tucks under the upland (the rest of the top is the floor's)."""
    pts = [(0.0, z0)]
    d, z = 0.0, z0
    for frac, width, rise in ledges:
        zl = zv + frac * (top - zv)
        if zl <= z + 1.0:
            continue
        d += lean * (zl - z)
        z = zl
        pts.append((d, z))
        d += width
        z += rise
        pts.append((d, z))
    zr = top - RIM_ROUND
    if zr > z:
        d += lean * (zr - z)
        z = zr
        pts.append((d, z))
    face = chaikin(pts, CORNER_CUT)
    # the rounded brink: a quarter round from the last face to level
    arc = [(d + RIM_ROUND * (1 - math.cos(a)), zr + RIM_ROUND * math.sin(a)) for a in np.linspace(0, math.pi / 2, 9)[1:]]
    face = np.vstack([face, arc])
    body = resample(face, M_FACE)
    d_r = d + RIM_ROUND
    strip = np.stack([d_r + np.linspace(0, UPLAND_GAP + UPLAND_OVER, M_TOP + 1)[1:], np.full(M_TOP, top)], 1)
    strip[-1, 1] -= 2.0 * UPLAND_SINK + 0.5                  # (its far edge tucks under the upland)
    lip = np.array([[-WALL_LIP, z0 - 3.0]])
    return np.vstack([lip, body, strip]), d_r


def facets(P, size, depth, tilt, sharp, vstretch, seed):
    """Soft-edged planes: (offset m per point, edge 0..~0.5 = how near a border between two planes)."""
    Q = P / (size * np.array([1.0, 1.0, vstretch]))
    B = np.floor(Q)
    N = len(P)
    D2 = np.empty((N, 27))
    Vv = np.empty((N, 27))
    k = 0
    for i in (-1, 0, 1):
        for j in (-1, 0, 1):
            for l in (-1, 0, 1):
                C = B + np.array([i, j, l], float)
                base = C[:, 0] * 127.1 + C[:, 1] * 311.7 + C[:, 2] * 74.7 + seed * 19.19

                def h(c):
                    return _frac(np.sin(base + c * 53.3) * 43758.5453)
                ctr = C + 0.1 + 0.8 * np.stack([h(1), h(2), h(3)], 1)
                dq = Q - ctr
                D2[:, k] = (dq * dq).sum(1)
                g = np.stack([h(4), h(5), h(6)], 1) * 2.0 - 1.0
                Vv[:, k] = (h(7) * 2.0 - 1.0) + tilt * (dq * g).sum(1)
                k += 1
    W = np.exp(-sharp * (D2 - D2.min(1, keepdims=True)))
    ws = W.sum(1)
    return depth * (W * Vv).sum(1) / ws, 1.0 - W.max(1) / ws


def pwl(w, mean_len, seed):
    """0..1 along w in straight segments between random knots ~mean_len apart (0.6..1.4 x): no smooth waves."""
    rnd = random.Random(seed * 7919 + 13)
    kn, kv, x = [], [], float(w[0]) - rnd.uniform(0, mean_len)
    while x < float(w[-1]) + 2 * mean_len:
        kn.append(x)
        kv.append(rnd.uniform(0.0, 1.0))
        x += rnd.uniform(0.6 * mean_len, 1.4 * mean_len)
    return np.interp(w, kn, kv)


def slab_mult(sl):
    """Colour multiplier (n, 3) of slabs with ids sl (0..1): its family (SLAB_COLOURS) and value (SLAB_VALUE), x SLAB."""
    fams = np.array(SLAB_COLOURS, float)
    fam = fams[np.clip((sl * len(fams)).astype(int), 0, len(fams) - 1)]
    val = 1.0 + (_frac(sl * 3.71) - 0.5) * 2.0 * SLAB_VALUE
    return 1.0 + SLAB * (fam * val[:, None] - 1.0)


class Relief:
    """Real relief in the face (2026-11-23, Roma: "崖谷没有任何材质，没有任何纹理层次感"): narrow set-back CLEFTS running
    up the face, broad BUTTRESSES standing out between them, OVERHANG roofs (a band of face pushed out with a sharp lower
    edge, so the sun throws a shadow under it) and a TALUS apron spreading at the foot. An offset into the rock (+) per
    section point, from w (m along the wall), s and hfr (share of the face height: 0 at the ramp's middle, 1 at the brink)."""

    def __init__(self, wall):
        rnd = random.Random(RELIEF_SEED + 100 * (wall.side > 0))
        w0, w1 = float(wall.w[0]), float(wall.w[-1])
        self.clefts, self.butts, self.ohs = [], [], []
        w = w0 + rnd.uniform(0, CLEFT_SPACING)
        while w < w1:
            self.clefts.append((w, 0.5 * rnd.uniform(*CLEFT_WIDTH), rnd.uniform(*CLEFT_DEPTH)))
            w += CLEFT_SPACING * rnd.uniform(0.6, 1.4)
        for a, b in zip(self.clefts[:-1], self.clefts[1:]):       # a buttress between two clefts
            if rnd.random() < BUTTRESS_SHARE:
                self.butts.append((0.5 * (a[0] + b[0]) + rnd.uniform(-0.15, 0.15) * (b[0] - a[0]),
                                   rnd.uniform(*BUTTRESS_W), rnd.uniform(*BUTTRESS_AMP)))
        w = w0 + rnd.uniform(0, OH_SPACING)
        while w < w1:
            f0 = rnd.uniform(*OH_FRAC)
            self.ohs.append((w, 0.5 * rnd.uniform(*OH_LEN), f0, f0 + rnd.uniform(*OH_H), rnd.uniform(*OH_AMOUNT)))
            w += OH_SPACING * rnd.uniform(0.6, 1.4)
        self.cw = np.array([c[0] for c in self.clefts]) if self.clefts else np.zeros(0)

    def cleft_id(self, w):
        """Which stretch between clefts w is in (so a slab's colour changes across a cleft)."""
        return float(np.searchsorted(self.cw, w))

    def at(self, w, s, hfr):
        r = np.zeros_like(hfr)
        if RELIEF <= 0:
            return r
        for wc, hwid, dp in self.clefts:
            dw = abs(w - wc)
            if dw < hwid:
                r += dp * (1.0 - dw / hwid) ** CLEFT_SHARP * nsstep(-0.4, 0.0, hfr)
        for wc, bw, amp in self.butts:
            dw = (w - wc) / bw
            if abs(dw) < 3.0:
                r -= amp * math.exp(-dw * dw) * nsstep(-0.4, 0.1, hfr) * (1.0 - nsstep(0.85, 1.0, hfr))
        for wc, hl, f0, f1, amt in self.ohs:
            dw = abs(w - wc) / hl
            if dw < 1.0:
                band = nsstep(f0 - OH_EDGE, f0, hfr) * (1.0 - nsstep(f1, f1 + 0.12, hfr))
                r -= amt * (1.0 - dw ** 4) * band
        tk = float(TALUS(s))
        if tk > 0 and TALUS_W > 0:
            r -= TALUS_W * tk * np.clip(1.0 - (hfr + 0.2) / (TALUS_H + 0.2), 0.0, 1.0) ** 1.6
        return r * RELIEF


class FacetField:
    """The face's big planes. Knots in (w = m along the wall, h = share of the face height: 0 at the ramp's middle, 1 at
    the brink) carry an offset into the rock (+-FACET_AMP); rows of knots at the ledges and every <= FACET_UP of the
    height, knots FACET_ALONG apart, each row on its own spacing; the rows are joined into triangles, and each triangle
    is ONE flat plane, so neighbouring planes meet along straight (mostly slanting) edges. On top, a few long hinge
    folds (DIAG_*): straight diagonal creases over which the face turns by DIAG_STRENGTH m per m."""

    def __init__(self, wall):
        rnd = random.Random(FACET_SEED + 100 * (wall.side > 0))
        w0, w1 = float(wall.w[0]), float(wall.w[-1])
        self.w0 = w0
        fr = [-0.6] + sorted(l[0] for l in LEDGES[:max(0, LEDGE_COUNT)]) + [1.6]
        rows = []
        for a, b in zip(fr[:-1], fr[1:]):
            n = max(0, int(math.ceil((b - a) / FACET_UP)) - 1)
            hs = [a] + sorted(rnd.uniform(a + (b - a) * 0.15, b - (b - a) * 0.15) for _ in range(n))
            rows += hs
        rows.append(fr[-1])
        knots = []
        for ri, h in enumerate(rows):
            gap = min(abs(h - rows[ri - 1]) if ri > 0 else 9, abs(rows[ri + 1] - h) if ri < len(rows) - 1 else 9)
            jit = 0.0 if ri in (0, len(rows) - 1) else FACET_ROW_JITTER * 0.45 * gap
            x = w0 - rnd.uniform(FACET_ALONG[0], FACET_ALONG[1]) - 5.0
            row = []
            while True:
                row.append((x, h + rnd.uniform(-jit, jit), rnd.uniform(-FACET_AMP, FACET_AMP)))
                if x > w1 + 5.0:
                    break
                x += rnd.uniform(*FACET_ALONG)
            knots.append(row)
        tris = []
        for A, B in zip(knots[:-1], knots[1:]):
            i = j = 0
            while i < len(A) - 1 or j < len(B) - 1:
                if j >= len(B) - 1 or (i < len(A) - 1 and A[i + 1][0] < B[j + 1][0]):
                    tris.append((A[i], B[j], A[i + 1]))
                    i += 1
                else:
                    tris.append((A[i], B[j], B[j + 1]))
                    j += 1
        self.T = np.array(tris, float)                            # (n, 3 vertices, (w, h, offset))
        # neighbours: for each triangle and each of its edges (the edge opposite vertex i), the triangle on the other side
        key = lambda p: (round(float(p[0]), 4), round(float(p[1]), 5))
        owners = {}
        for t, tri in enumerate(self.T):
            for i in range(3):
                a, b = key(tri[(i + 1) % 3]), key(tri[(i + 2) % 3])
                owners.setdefault(tuple(sorted((a, b))), []).append(t)
        self.nbr = np.full((len(self.T), 3), -1, int)
        for t, tri in enumerate(self.T):
            for i in range(3):
                a, b = key(tri[(i + 1) % 3]), key(tri[(i + 2) % 3])
                for o in owners[tuple(sorted((a, b)))]:
                    if o != t:
                        self.nbr[t, i] = o
        nb = int(w1 - w0) + 2
        self.bins = [[] for _ in range(nb)]
        for t, tri in enumerate(self.T):
            a, b = int(math.floor(tri[:, 0].min() - w0)), int(math.ceil(tri[:, 0].max() - w0))
            for q in range(max(a, 0), min(b, nb - 1) + 1):
                self.bins[q].append(t)
        # hinge folds: (centre w, centre h, angle deg from the along-wall direction, strength m per m, length m)
        n = int(round(DIAG_PER_KM * (w1 - w0) / 1000.0))
        self.diag = [(rnd.uniform(w0, w1), rnd.uniform(0.25, 0.85), rnd.choice((-1, 1)) * rnd.uniform(*DIAG_ANGLE),
                      rnd.choice((-1, 1)) * DIAG_STRENGTH * rnd.uniform(0.6, 1.0), rnd.uniform(*DIAG_LEN))
                     for _ in range(n)]
        print(f"[gorge] facets: {len(rows)} rows, {len(self.T)} planes, {n} diagonal folds")

    def at(self, w, h, hn):
        """(offset m, edge 0..0.5) at one wall position w for heights h (shares; hn m = the face height there)."""
        hc = np.clip(h, -0.6, 1.6)
        off = np.zeros(len(h))
        dist = np.full(len(h), 1e9)
        got = np.zeros(len(h), bool)
        tid = np.zeros(len(h))
        ntid = np.zeros(len(h))
        tdist = np.full(len(h), 1e9)
        for t in self.bins[min(max(int(w - self.w0), 0), len(self.bins) - 1)]:
            (x1, y1, v1), (x2, y2, v2), (x3, y3, v3) = self.T[t]
            y1, y2, y3 = y1 * hn, y2 * hn, y3 * hn                # metres up, so edge distances are in metres
            det = (y2 - y3) * (x1 - x3) + (x3 - x2) * (y1 - y3)
            if abs(det) < 1e-9:
                continue
            yy = hc * hn
            l1 = ((y2 - y3) * (w - x3) + (x3 - x2) * (yy - y3)) / det
            l2 = ((y3 - y1) * (w - x3) + (x1 - x3) * (yy - y3)) / det
            l3 = 1.0 - l1 - l2
            ins = (l1 >= -1e-6) & (l2 >= -1e-6) & (l3 >= -1e-6) & ~got
            if not ins.any():
                continue
            off[ins] = (l1 * v1 + l2 * v2 + l3 * v3)[ins]
            tid[ins] = t
            area2 = abs(det)
            e1, e2, e3 = math.hypot(x2 - x3, y2 - y3), math.hypot(x3 - x1, y3 - y1), math.hypot(x1 - x2, y1 - y2)
            dd3 = np.stack([l1 * area2 / max(e1, 1e-6), l2 * area2 / max(e2, 1e-6), l3 * area2 / max(e3, 1e-6)], 1)
            dmin = dd3.min(1)
            dist[ins] = dmin[ins]
            tdist[ins] = dmin[ins]
            nb_ = self.nbr[t][dd3.argmin(1)]
            ntid[ins] = np.where(nb_ >= 0, nb_, t)[ins]
            got |= ins
        zm = hc * hn
        for wc, hcn, ang, k, ln in self.diag:
            a = math.radians(ang)
            sd = -math.sin(a) * (w - wc) + math.cos(a) * (zm - hcn * hn)
            win = min(1.0, max(0.0, (ln * 0.5 - abs(w - wc)) / 15.0))
            if win > 0:
                off = off + k * np.maximum(sd, 0.0) * win
                dist = np.minimum(dist, np.abs(sd) + (1.0 - win) * 50.0)
        edge = 0.5 * (1.0 - np.clip(dist / FACET_EDGE_ZONE, 0.0, 1.0))
        return off, edge, tid, ntid, tdist


def gsmooth(v, sigma, mode="odd"):
    """Gaussian smoothing over sigma samples; "odd" padding keeps straight ends straight."""
    if sigma <= 0:
        return np.asarray(v, float).copy()
    r = int(3 * sigma) + 1
    x = np.arange(-r, r + 1)
    g = np.exp(-0.5 * (x / sigma) ** 2)
    if mode == "odd":
        vp = np.pad(v, r, mode="reflect", reflect_type="odd")
    else:
        vp = np.pad(v, r, mode="edge")
    return np.convolve(vp, g / g.sum(), mode="valid")


WALLS = [Wall(+1), Wall(-1)]
for _w in WALLS:
    print(f"[gorge] wall {'left' if _w.side > 0 else 'right'}: {_w.w[-1]:.0f} m, {_w.squeezed} sections squeezed "
          f"by the frame's curvature (min reach {_w.dlim.min():.0f} m)")


def build_wall(wall, name):
    t = time.time()
    idx = np.arange(0, len(wall.x), max(1, int(round(WALL_STEP))))
    if idx[-1] != len(wall.x) - 1:
        idx = np.r_[idx, len(wall.x) - 1]
    rows = []
    norms = []
    svals = []
    for k in idx:
        s = float(wall.s[k])
        sec = wall.secs[k]
        # 2D normals of the section (towards the open air): (-dz, dd) of its tangent
        tg = np.gradient(sec, axis=0)
        tn = tg / np.maximum(np.linalg.norm(tg, axis=1, keepdims=True), 1e-9)
        nd, nz = -tn[:, 1], tn[:, 0]
        rx, ry = -wall.fnx[k], -wall.fny[k]                     # into the rock, along the frame's normal
        dd = sec[:, 0] - wall.o[k]                              # (d is from the raw foot; the frame is o behind it)
        fx, fy = wall.fx_[k], wall.fy_[k]
        rows.append(np.stack([fx + dd * rx, fy + dd * ry, sec[:, 1]], 1))
        norms.append(np.stack([nd * rx, nd * ry, nz], 1))
        svals.append(np.full(len(sec), s))
    R = len(rows)
    M = len(rows[0])
    P = np.vstack(rows)
    Nn = np.vstack(norms)
    Nn /= np.maximum(np.linalg.norm(Nn, axis=1, keepdims=True), 1e-9)
    sv = np.concatenate(svals)
    edge = wall.edge[idx].ravel()                              # (near an edge between planes: moss keeps to it)
    me = grid_mesh(name, P, R, M)
    # orientation: the faces' normals should point to the open side
    me.update()
    pn = np.empty(len(me.polygons) * 3)
    me.polygons.foreach_get("normal", pn)
    pn = pn.reshape(-1, 3)
    fi = (R // 2) * (M - 1) + M_FACE // 2
    vi = (R // 2) * M + M_FACE // 2
    if np.dot(pn[fi], Nn[vi]) < 0:
        me.flip_normals()
    if WALL_SHARP_ANGLE > 0:                                   # creases between planes stay knife edges in the shading
        me.set_sharp_from_angle(angle=math.radians(WALL_SHARP_ANGLE))
    set_attr(me, "s", sv)
    set_attr(me, "hf", P[:, 2] - BASE(sv))
    set_attr(me, "edge", edge)
    set_attr(me, "w", np.repeat(wall.w[idx] + (2500.0 if wall.side > 0 else 0.0), M))   # (m along the wall: the joints)
    set_attr(me, "recess", wall.recess[idx].ravel())
    set_colour(me, "slabc", wall.slabc[idx].reshape(-1, 3))      # (the slab's colour multiplier, borders on the creases)
    set_attr(me, "dip", wall.dip[idx].ravel())                   # (rad: the slab's stroke direction)
    set_colour(me, "rockc", ROCK_COL(sv))
    set_colour(me, "sandc", SAND_COL(sv))
    ob = link(bpy.data.objects.new(name, me))
    print(f"[gorge] {name}: {R} sections x {M} = {R * M} vertices in {time.time() - t:.1f} s")
    return ob


# ================================================================ build: water
def build_water():
    t = time.time()
    ss = np.arange(S_START, WATER_END + 1.0, 2.0)
    px, py = PATH.point(ss)
    m = float(HW(ss).max()) + 40.0
    xs = np.arange(px.min() - m, px.max() + m, WATER_CELL)
    ys = np.arange(py.min(), float(PATH.point(WATER_END)[1]), WATER_CELL)
    XX, YY = np.meshgrid(xs, ys)
    X, Y = XX.ravel(), YY.ravel()
    z, s, u, chan, ramp = floor_eval(X, Y)
    V = np.stack([X, Y, np.full_like(X, WATER_Z)], 1)
    me = grid_mesh("water", V, len(ys), len(xs))
    set_attr(me, "depth", WATER_Z - z)
    set_attr(me, "s", s)
    ob = link(bpy.data.objects.new("water", me))
    # the thread: a ribbon along it, its surface CH_BELOW under the floor beside it
    t0, t1, t2, t3 = THREAD_S
    st = np.arange(t0, t3 + 0.1, 1.0)
    ut = thread_u(st)
    tx, ty = PATH.tangent(st)
    cx, cy = PATH.point(st)
    cx, cy = cx - ut * ty, cy + ut * tx
    zc, _, _, chc, _ = floor_eval(cx, cy)
    level = zc + chc - CH_BELOW
    level = np.convolve(np.pad(level, 6, mode="edge"), np.ones(13) / 13, mode="valid")
    across = np.linspace(-12.0, 12.0, 25)
    TX = (cx[:, None] - across[None, :] * ty[:, None]).ravel()
    TY = (cy[:, None] + across[None, :] * tx[:, None]).ravel()
    zt, _, _, _, _ = floor_eval(TX, TY)
    # never above the floor at the ribbon's edges (else it shows as a floating sheet)
    zr = zt.reshape(len(st), len(across))
    level = np.minimum(level, np.minimum(zr[:, 0], zr[:, -1]) - 0.05)
    TZ = np.repeat(level, len(across))
    me2 = grid_mesh("thread", np.stack([TX, TY, TZ], 1), len(st), len(across))
    set_attr(me2, "depth", TZ - zt)
    set_attr(me2, "s", np.repeat(st, len(across)))
    ob2 = link(bpy.data.objects.new("thread", me2))
    print(f"[gorge] water built in {time.time() - t:.1f} s")
    return [ob, ob2]


# ================================================================ build: mist, pads, boat, Lulu
def build_boulders():
    """The fallen slabs (BOULDERS): each a squashed, jittered icosphere with flat faces (a few big planes), half sunk in the
    sand that is banked against it (floor_eval), in the rock material."""
    obs = []
    nv = 0
    for i, (x, y, size, seed) in enumerate(BOULDERS):
        rnd = random.Random(seed)
        bm = bmesh.new()
        bmesh.ops.create_icosphere(bm, subdivisions=BOULDER_SUBDIV, radius=1.0)
        sx, sy, sz = rnd.uniform(0.8, 1.25), rnd.uniform(0.55, 1.0), rnd.uniform(*BOULDER_FLAT)
        for v in bm.verts:
            j = 1.0 + rnd.uniform(-BOULDER_JITTER, BOULDER_JITTER)
            v.co = Vector((v.co.x * sx * j, v.co.y * sy * j, v.co.z * sz * j)) * (size * 0.5)
        me = bpy.data.meshes.new(f"boulder_{i}")
        bm.to_mesh(me)
        bm.free()
        s_, _ = PATH.project(np.array([x]), np.array([y]))
        s_ = float(s_[0])
        z = float(floor_eval(np.array([x]), np.array([y]))[0][0]) - size * 0.5 * sz * BOULDER_SINK
        n_ = len(me.vertices)
        set_attr(me, "s", np.full(n_, s_))
        set_attr(me, "hf", np.full(n_, z - float(BASE(s_))))
        set_attr(me, "edge", np.zeros(n_))
        set_attr(me, "w", np.full(n_, rnd.uniform(0, 3000)))
        set_attr(me, "recess", np.zeros(n_))
        set_attr(me, "dip", np.full(n_, rnd.uniform(-0.6, 0.6)))
        set_colour(me, "rockc", np.repeat(ROCK_COL(np.array([s_])), n_, axis=0))
        set_colour(me, "sandc", np.repeat(SAND_COL(np.array([s_])), n_, axis=0))
        set_colour(me, "slabc", np.repeat(slab_mult(np.array([rnd.random()])), n_, axis=0))
        ob = link(bpy.data.objects.new(f"boulder_{i}", me))
        ob.location = (x, y, z)
        ob.rotation_euler = (rnd.uniform(-0.35, 0.35), rnd.uniform(-0.35, 0.35), rnd.uniform(0, math.tau))
        obs.append(ob)
        nv += n_
    print(f"[gorge] boulders: {len(obs)}, {nv} vertices")
    return obs


def build_peaks():
    """Ranks of far peaks on the plateaus either side of the gorge (PEAK_RANKS), each a simple big ridge: a front foot
    towards the gorge, a crest of a few broad peaks, a back foot. Only beside the gorge (not out in the desert ahead of
    the mouth). The haze fades each rank further than the one in front."""
    obs = []
    nv = 0
    ranks = [(r, False) for r in PEAK_RANKS] + [(r, True) for r in PEAK_BACK_RANKS]
    for ri, ((side, lat, s0, s1, height, spacing, depth), rel) in enumerate(ranks):
        rnd = random.Random(PEAK_SEED + 17 * ri)
        ss = np.arange(s0, s1 + 1e-6, PEAK_STEP)
        if rel:                                                 # (out from the wall's foot, not from the line)
            lat = lat + HW(ss)
        peaks = []
        sp = s0 - rnd.uniform(0, spacing)
        while sp < s1 + spacing:
            peaks.append((sp, rnd.uniform(0.45, 1.0), spacing * rnd.uniform(0.35, 0.7)))
            sp += spacing * rnd.uniform(0.7, 1.3)
        prof = np.zeros_like(ss)
        for pc, ph, pw in peaks:
            prof = np.maximum(prof, ph * np.clip(1.0 - np.abs(ss - pc) / pw, 0.0, 1.0) ** PEAK_SHARP)
        edge = nsstep(s0, s0 + spacing, ss) * (1.0 - nsstep(s1 - spacing, s1, ss))
        base = TOP(ss) - PEAK_SINK
        crest = TOP(ss) + height * (0.35 + 0.65 * prof) * edge
        px, py = PATH.point(ss)
        tx, ty = PATH.tangent(ss)
        nx_, ny_ = -ty * side, tx * side
        rows = []
        for (dl, zz) in ((lat - depth, base), (lat - 0.25 * depth, None), (lat, crest), (lat + depth, base)):
            z = crest - 0.18 * (crest - base) if zz is None else zz
            dl = dl * np.ones_like(ss)
            rows.append(np.stack([px + nx_ * dl, py + ny_ * dl, z], 1))
        V = np.stack(rows, 1).reshape(-1, 3)
        me = grid_mesh(f"peaks_{ri}", V, len(ss), 4)
        me.update()
        pn = np.empty(len(me.polygons) * 3)
        me.polygons.foreach_get("normal", pn)
        if pn.reshape(-1, 3)[len(me.polygons) // 2][2] < 0:
            me.flip_normals()
        set_colour(me, "rockc", ROCK_COL(np.repeat(np.clip(ss, None, S_MOUTH), 4)))
        ob = link(bpy.data.objects.new(f"peaks_{ri}", me))
        obs.append(ob)
        nv += len(V)
    print(f"[gorge] far peaks: {len(obs)} ranks, {nv} vertices")
    return obs


def peak_material(tm):
    m, n = new_material("peaks")
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    col = _mul_colour(n, n.cattr("rockc"), PEAK_TINT)
    bs = principled(n, col, 0.0)
    n.t.links.new(haze(n, geo, lp, bs.outputs[0], tm), out.inputs["Surface"])
    return m


def build_mist():
    obs = []
    for i, (s, z0, h, length, dens, low, extra) in enumerate(MIST_BANDS):
        px, py = PATH.point(s)
        tx, ty = PATH.tangent(s)
        width = 2.0 * (float(HW(s)) + extra)
        zb = float(BASE(s)) + z0
        me = bpy.data.meshes.new(f"mist_{i}")
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:
            v.co.x *= width
            v.co.y *= length
            v.co.z = (v.co.z + 0.5) * h
        bm.to_mesh(me)
        bm.free()
        ob = link(bpy.data.objects.new(f"mist_{i}", me))
        ob.location = (float(px), float(py), zb)
        ob.rotation_euler = (0.0, 0.0, math.atan2(-float(tx), float(ty)))
        ob["dens"] = dens
        ob["low"] = low
        obs.append(ob)
    return obs


# ================================================================ node helper (from the ending script) + materials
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

    def cattr(self, name):
        return self.new("ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name=name).outputs["Color"]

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

    def emit(self, c, k=1.0):
        n = self.new("ShaderNodeEmission")
        self.link(c, n.inputs["Color"])
        self.link(k, n.inputs["Strength"])
        return n.outputs[0]


def new_material(name):
    old = bpy.data.materials.get(name)
    if old:
        bpy.data.materials.remove(old)
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    m.node_tree.nodes.clear()
    return m, N(m.node_tree)


def dots(n, vec, scale, density, size_cells, seed_ofs=0.0):
    """(copied from the ending) soft round dots from a Voronoi field: (mask 0..1, a per-dot random 0..1)."""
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
    thr = n.math("SUBTRACT", 1.0, density) if isinstance(density, bpy.types.NodeSocket) else 1.0 - density
    keep = n.math("GREATER_THAN", r, thr)
    if isinstance(size_cells, tuple):
        lo, hi, pw = size_cells
        rad = n.math("ADD", lo, n.math("MULTIPLY", n.math("POWER", g, pw), hi - lo))
    else:
        rad = size_cells
    d = n.math("DIVIDE", vo.outputs["Distance"], rad)
    dot = n.ramp(d, 1.0, 0.25)
    return n.math("MULTIPLY", dot, keep), b


def sand_ripples(n, pos, p, length, direction, wavy):
    """(copied from the ending) wind ripples as a height 0..1."""
    a = math.radians(direction)
    u = n.math("ADD", n.math("MULTIPLY", p["X"], math.cos(a)), n.math("MULTIPLY", p["Y"], math.sin(a)))
    u = n.math("ADD", u, n.math("MULTIPLY", p["Z"], SAND_RIPPLE_CONTOUR))
    u = n.math("ADD", u, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 1.0 / max(wavy[1], 0.01), 2.0), 0.5), 2.0 * wavy[0]))
    if SAND_RIPPLE_IRREG > 0:
        u = n.math("ADD", u, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 2.2 / length, 3.0), 0.5),
                                    1.6 * length * SAND_RIPPLE_IRREG))
    s = n.math("SINE", n.math("MULTIPLY", u, 2.0 * math.pi / length))
    h = n.math("ADD", n.math("MULTIPLY", s, 0.5), 0.5)
    if SAND_RIPPLE_IRREG > 0:
        br = n.ramp(n.noise(pos, 0.5 / length, 2.0, stretch=(1.0, 1.0, 1.0)), 0.5 - 0.12, 0.5 + 0.18)
        h = n.math("MULTIPLY", h, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", br, min(1.0, SAND_RIPPLE_IRREG))))
    return h


def sand_surface(n, geo, pos, p, bs, camr, light, kem, ripk=1.0, glitk=1.0):
    """(the ending's, with the light's direction and an emission weight as arguments) ripples and grain as a bump;
    the sheen and glitter towards `light` as an emission colour times kem (None when kem is 0). ripk / glitk: per-point
    weights (sockets) of the ripples and of the sheen + glitter (the gorge's RIPPLE_S_KEYS / GLITTER_S_KEYS)."""
    cam = n.new("ShaderNodeCameraData")
    vd = cam.outputs["View Distance"]
    nrm = geo.outputs["Normal"]
    hgt = None

    def add(h, x):
        return x if h is None else n.math("ADD", h, x)

    patch = 1.0
    if SAND_RIPPLE_PATCH > 0:
        pt = n.ramp(n.noise(pos, 1.0 / SAND_RIPPLE_PATCH_SIZE, 2.0), SAND_RIPPLE_PATCH_CUT[0], SAND_RIPPLE_PATCH_CUT[1])
        patch = n.math("ADD", 1.0 - SAND_RIPPLE_PATCH, n.math("MULTIPLY", pt, SAND_RIPPLE_PATCH))
    patch = n.math("MULTIPLY", patch, ripk)
    if SAND_RIPPLE > 0:
        k = n.math("MULTIPLY", n.ramp(vd, SAND_RIPPLE_FADE[1], SAND_RIPPLE_FADE[0]), SAND_RIPPLE)
        k = n.math("MULTIPLY", k, patch)
        hgt = add(hgt, n.math("MULTIPLY", sand_ripples(n, pos, p, SAND_RIPPLE_LEN, SAND_RIPPLE_DIR, SAND_RIPPLE_WAVY), k))
    if SAND_RIPPLE2 > 0:
        f0, f1, f2, f3 = SAND_RIPPLE2_FADE
        k = n.math("MULTIPLY", n.math("MULTIPLY", n.ramp(vd, f0, f1), n.ramp(vd, f3, f2)), SAND_RIPPLE2)
        k = n.math("MULTIPLY", k, patch)
        hgt = add(hgt, n.math("MULTIPLY", sand_ripples(n, pos, p, SAND_RIPPLE2_LEN, SAND_RIPPLE2_DIR, SAND_RIPPLE2_WAVY), k))
    if SAND_GRAIN > 0:
        k = n.math("MULTIPLY", n.ramp(vd, SAND_GRAIN_FADE[1], SAND_GRAIN_FADE[0]), SAND_GRAIN)
        hgt = add(hgt, n.math("MULTIPLY", n.noise(pos, SAND_GRAIN_SCALE, 1.0), k))
    if hgt is not None:
        bp = n.new("ShaderNodeBump")
        bp.inputs["Strength"].default_value = 1.0
        bp.inputs["Distance"].default_value = 1.0
        n.link(hgt, bp.inputs["Height"])
        nrm = bp.outputs["Normal"]
        n.t.links.new(nrm, bs.inputs["Normal"])
    if kem <= 0 or (SAND_SHINE <= 0 and (GLITTER <= 0 or not GLITTER_LAYERS)):
        return nrm, None
    hv = n.new("ShaderNodeVectorMath", operation="ADD")
    n.link(geo.outputs["Incoming"], hv.inputs[0])
    hv.inputs[1].default_value = tuple(light)
    hn = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
    n.link(hv.outputs[0], hn.inputs[0])
    half = hn.outputs[0]
    lit = n.math("MULTIPLY", n.ramp(n.dot(geo.outputs["Normal"], light), 0.0, 0.12), n.math("MULTIPLY", camr, kem))
    lit = n.math("MULTIPLY", lit, glitk)
    em = None
    if SAND_SHINE > 0:
        sh = n.math("POWER", n.math("MAXIMUM", n.dot(nrm, half), 0.0), SAND_SHINE_POW)
        em = n.scale(S(SAND_SHINE_COLOUR), n.math("MULTIPLY", n.math("MULTIPLY", sh, lit), SAND_SHINE))
    for li, (gscale, gbright, g0, g1, g2, g3) in enumerate(GLITTER_LAYERS if GLITTER > 0 else []):
        vo = n.new("ShaderNodeTexVoronoi", feature="F1", voronoi_dimensions="3D")
        vo.inputs["Scale"].default_value = gscale
        vo.inputs["Randomness"].default_value = 1.0
        sh3 = n.new("ShaderNodeVectorMath", operation="ADD")
        n.link(pos, sh3.inputs[0])
        sh3.inputs[1].default_value = (li * 17.3, li * 5.1, li * 9.7)
        n.t.links.new(sh3.outputs[0], vo.inputs["Vector"])
        off = n.new("ShaderNodeVectorMath", operation="SUBTRACT")
        n.link(vo.outputs["Color"], off.inputs[0])
        off.inputs[1].default_value = (0.5, 0.5, 0.5)
        gn = n.new("ShaderNodeVectorMath", operation="ADD")
        n.link(nrm, gn.inputs[0])
        n.link(n.scale(off.outputs[0], 2.0 * GLITTER_SPREAD), gn.inputs[1])
        gnn = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
        n.link(gn.outputs[0], gnn.inputs[0])
        g = n.math("POWER", n.math("MAXIMUM", n.dot(gnn.outputs[0], half), 0.0), GLITTER_POW)
        g = n.math("MULTIPLY", g, n.ramp(n.math("DIVIDE", vo.outputs["Distance"], GLITTER_SIZE), 1.0, 0.3))
        g = n.math("MULTIPLY", g, n.ramp(vd, g3, g2))
        if g1 > g0:
            g = n.math("MULTIPLY", g, n.ramp(vd, g0, g1))
        ge = n.scale(S(SPARK_COLOUR), n.math("MULTIPLY", n.math("MULTIPLY", g, lit), GLITTER * gbright))
        em = ge if em is None else n.addc(em, ge)
    return nrm, em


def air(n, geo, lp, surf, start, dist, bright):
    """Far surfaces fade into the sky's colour in the direction looked along (the ending's FOG, without the low haze)."""
    if dist <= 0:
        return surf
    cam = n.new("ShaderNodeCameraData")
    vd = cam.outputs["View Distance"]
    vi = n.sep(geo.outputs["Incoming"])
    cv = n.new("ShaderNodeCombineXYZ")
    n.link(n.math("MULTIPLY", vi["X"], -1.0), cv.inputs[0])
    n.link(n.math("MULTIPLY", vi["Y"], -1.0), cv.inputs[1])
    n.link(n.math("MAXIMUM", n.math("MULTIPLY", vi["Z"], -1.0), 0.0), cv.inputs[2])
    nv = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
    n.link(cv.outputs[0], nv.inputs[0])
    fogc = n.scale(sky_colour(n, nv.outputs[0]), bright)
    fd = n.math("DIVIDE", n.math("MAXIMUM", n.math("SUBTRACT", vd, start), 0.0), dist)
    ff = n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("MULTIPLY", fd, -1.0)))
    ff = n.math("MULTIPLY", ff, n.math("MAXIMUM", lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"]))
    mx = n.new("ShaderNodeMixShader")
    n.link(ff, mx.inputs[0])
    n.t.links.new(surf, mx.inputs[1])
    n.t.links.new(n.emit(fogc, 1.0), mx.inputs[2])
    return mx.outputs[0]


def principled(n, col, sheen=0.0):
    bs = n.new("ShaderNodeBsdfPrincipled")
    n.link(col, bs.inputs["Base Color"])
    bs.inputs["Roughness"].default_value = 1.0
    for nm, v in (("Specular IOR Level", 0.0), ("Sheen Weight", sheen), ("Sheen Roughness", 0.35)):
        try:
            bs.inputs[nm].default_value = v
        except Exception as e:
            print("[gorge] principled:", nm, e)
    return bs


def floor_material(tm):
    m, n = new_material("floor")
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    pos = geo.outputs["Position"]
    p = n.sep(pos)
    lp = n.new("ShaderNodeLightPath")
    camr = lp.outputs["Is Camera Ray"]
    base = n.cattr("base")
    patch = n.math("MULTIPLY", n.ramp(n.noise(pos, SAND_PATCH_SCALE, 3.0), 0.38, 0.65), GROUND_VARIATION)
    col = n.mixc(patch, base, n.scale(base, SAND_DARK))
    mb = n.ramp(n.noise(pos, 0.12, 3.0), FLOOR_MOSS_CUT, FLOOR_MOSS_CUT + 0.15)
    col = n.mixc(n.math("MULTIPLY", n.attr("mossy"), mb), col, S(FLOOR_MOSS_COLOUR))
    col = scenery_kit.floor_grass(n, geo, col, tm)          # (s 150-365: painted grass, drying out; SC_GRASS_*)
    col = n.scale(col, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", n.attr("wet"), WET_DARK)))
    bs = principled(n, col, GROUND_SHEEN * tm["nf"])
    nf = tm["nf"]
    # the glints towards the key light: the sun while it is up, the moon after; by day a share GLITTER_DAY of the night's
    saz, sel, sst, _ = tm["sun"]
    key = sky_dir(saz, sel) if (sst > 0 and sel > 0) else tm["moon_dir"]
    kem = GLITTER_DAY + (1.0 - GLITTER_DAY) * nf
    nrm, sand_em = sand_surface(n, geo, pos, p, bs, camr, key, kem, ripk=n.attr("ripk"), glitk=n.attr("glitk"))
    em = sand_em
    if nf > 0.001:
        # the ending's specks (on ground facing the moon) and the pale rim line along crests, by night only
        moon = tm["moon_dir"]
        cam = n.new("ShaderNodeCameraData")
        vd = cam.outputs["View Distance"]
        sm, srnd = dots(n, pos, SPARK_SCALE, SPARK_DENSITY, (SPARK_SIZE * 0.5, SPARK_SIZE * 1.1, 2.0))
        flat = math.sin(math.radians(MOON_EL))
        facing = n.ramp(n.math("SUBTRACT", n.dot(geo.outputs["Normal"], moon), flat), 0.0, max(0.005, SPARK_FACING))
        strip = n.ramp(vd, SPARK_STRIP + 1.5, SPARK_STRIP)
        k = n.math("ADD", 1.0 - SPARK_MOON, n.math("MULTIPLY", n.math("MAXIMUM", facing, strip), SPARK_MOON))
        s = n.math("MULTIPLY", n.math("MULTIPLY", sm, k), n.math("MULTIPLY", n.ramp(vd, SPARK_FADE[1], SPARK_FADE[0]), camr))
        s = n.math("MULTIPLY", s, n.math("ADD", 0.4, n.math("MULTIPLY", srnd, 0.6)))
        e2 = n.scale(S(SPARK_COLOUR), n.math("MULTIPLY", s, SPARK_BRIGHT * nf))
        em = e2 if em is None else n.addc(em, e2)
        if SPARK2_BRIGHT > 0:
            sm2, srnd2 = dots(n, pos, SPARK2_SCALE, SPARK2_DENSITY, (SPARK2_SIZE * 0.5, SPARK2_SIZE * 1.1, 2.0), seed_ofs=23.0)
            r0, r1, r2 = SPARK2_RANGE
            k2 = n.math("MULTIPLY", n.math("MULTIPLY", n.ramp(vd, r0, r1), n.ramp(vd, r2, r1)), facing)
            s2 = n.math("MULTIPLY", n.math("MULTIPLY", sm2, k2), camr)
            s2 = n.math("MULTIPLY", s2, n.math("ADD", 0.4, n.math("MULTIPLY", srnd2, 0.6)))
            em = n.addc(em, n.scale(S(SPARK_COLOUR), n.math("MULTIPLY", s2, SPARK2_BRIGHT * nf)))
        if GROUND_RIM > 0:
            lw = n.new("ShaderNodeLayerWeight")
            lw.inputs["Blend"].default_value = 0.5
            rim = n.ramp(lw.outputs["Facing"], 1.0 - GROUND_RIM_WIDTH, 1.0)
            rim = n.math("MULTIPLY", rim, n.ramp(n.sep(geo.outputs["Normal"])["Z"], 0.997, 0.975))
            rim = n.math("MULTIPLY", n.math("MULTIPLY", rim, GROUND_RIM * nf), camr)
            rim = n.math("MULTIPLY", rim, n.ramp(vd, GROUND_RIM_NEAR[0], GROUND_RIM_NEAR[1]))
            em = n.addc(em, n.scale(S(GROUND_RIM_COLOUR), rim))
    if em is not None:
        n.link(em, bs.inputs["Emission Color"])
        bs.inputs["Emission Strength"].default_value = 1.0
    surf = lotus_kit.floor_under(n.t, bs.outputs[0], geo)    # (the stream's water colour on the bed, in the lotus zone)
    surf = haze(n, geo, lp, surf, tm)
    n.t.links.new(surf, out.inputs["Surface"])
    return m


def _mul_socket(n, col, other):
    """col x another colour socket."""
    mx = n.new("ShaderNodeMix", data_type="RGBA", blend_type="MULTIPLY")
    mx.inputs[0].default_value = 1.0
    n.link(col, mx.inputs[6])
    n.link(other, mx.inputs[7])
    return mx.outputs[2]


def haze(n, geo, lp, surf, tm):
    """Aerial perspective (2026-11-23, Roma: "远的山更模糊，这样可以营造层次感"; target_gorge_depth_ref_haze.png): with
    distance a surface goes towards a haze colour -- cool blue-violet looking away from the sun, warm and bright looking
    towards it -- so contrast drops layer by layer; thicker low (between the walls), thinner up the faces. By t (HAZE_KEYS);
    from HAZE_NIGHT_T on, the night's own air (the ending's) is used instead."""
    if tm["t"] >= HAZE_NIGHT_T:
        return air(n, geo, lp, surf, *tm["air"])
    start, reach, amount, shade, sunc, low, height = tm["haze"]
    cam = n.new("ShaderNodeCameraData")
    d = n.math("MAXIMUM", n.math("SUBTRACT", cam.outputs["View Distance"], start), 0.0)
    f = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("DIVIDE", d, -max(reach, 1.0)))), amount)
    zz = n.sep(geo.outputs["Position"])["Z"]
    up = n.math("MAXIMUM", n.math("SUBTRACT", zz, CUR_CAM_Z[0] - HAZE_LOW_BELOW), 0.0)
    hk = n.math("EXPONENT", n.math("DIVIDE", up, -max(height, 1.0)))
    f = n.math("MULTIPLY", f, n.math("ADD", 1.0 - low, n.math("MULTIPLY", hk, low)))
    vi = n.sep(geo.outputs["Incoming"])
    hv = n.new("ShaderNodeCombineXYZ")
    n.link(n.math("MULTIPLY", vi["X"], -1.0), hv.inputs[0])
    n.link(n.math("MULTIPLY", vi["Y"], -1.0), hv.inputs[1])
    hn = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
    n.link(hv.outputs[0], hn.inputs[0])
    sd = sky_dir(tm["sun"][0], 0.0)
    sf = n.math("POWER", n.math("MAXIMUM", n.dot(hn.outputs[0], tuple(sd)), 0.0), HAZE_SUN_SHARP)
    col = n.mixc(sf, S(shade), S(sunc))
    f = n.math("MULTIPLY", f, n.math("MAXIMUM", lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"]))
    mx = n.new("ShaderNodeMixShader")
    n.link(f, mx.inputs[0])
    n.t.links.new(surf, mx.inputs[1])
    n.t.links.new(n.emit(col, 1.0), mx.inputs[2])
    return mx.outputs[0]


def _mul_colour(n, col, rgb):
    """col x rgb (a colour multiplier, as given)."""
    mx = n.new("ShaderNodeMix", data_type="RGBA", blend_type="MULTIPLY")
    mx.inputs[0].default_value = 1.0
    n.link(col, mx.inputs[6])
    mx.inputs[7].default_value = (rgb[0], rgb[1], rgb[2], 1.0)
    return mx.outputs[2]


def rock_material(tm):
    m, n = new_material("rock")
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    pos = geo.outputs["Position"]
    lp = n.new("ShaderNodeLightPath")
    base = n.cattr("rockc")
    nz = n.sep(geo.outputs["Normal"])["Z"]
    patch = n.math("MULTIPLY", n.ramp(n.noise(pos, 1.0 / ROCK_PATCH, 3.0), 0.36, 0.64), ROCK_VAR)
    col = n.mixc(patch, base, n.scale(base, ROCK_DARK))
    st = n.math("MULTIPLY", n.ramp(n.noise(pos, 1.0 / ROCK_STREAK_SIZE, 2.0, stretch=(1.0, 1.0, 0.2)), 0.42, 0.68), ROCK_STREAK)
    col = n.mixc(st, col, n.scale(base, ROCK_STREAK_DARK))
    w_ = n.attr("w")
    zz = n.sep(pos)["Z"]
    sa = n.attr("s")
    # slab scale: each facet plane (slab) its own hue family and value; the multiplier is worked out per vertex
    #   (Wall.build_sections, slab_mult) with its border on the true crease
    if SLAB > 0:
        col = _mul_socket(n, col, n.cattr("slabc"))
    # brush scale: broad strokes of 2-3 neighbouring tones, long along each slab's own dip (gouache patches)
    if BRUSH > 0:
        dip = n.attr("dip")
        slab = n.math("MULTIPLY", dip, 3.0)
        cs_, sn_ = n.math("COSINE", dip), n.math("SINE", dip)
        bu = n.math("ADD", n.math("MULTIPLY", w_, cs_), n.math("MULTIPLY", zz, sn_))
        bv = n.math("SUBTRACT", n.math("MULTIPLY", zz, cs_), n.math("MULTIPLY", w_, sn_))
        bvec = n.new("ShaderNodeCombineXYZ")
        n.link(n.math("DIVIDE", bu, BRUSH_LEN), bvec.inputs[0])
        n.link(n.math("DIVIDE", bv, BRUSH_W), bvec.inputs[1])
        n.link(n.math("MULTIPLY", slab, 17.0), bvec.inputs[2])
        bz = n.noise(bvec.outputs[0], 1.0, BRUSH_DETAIL)
        e = BRUSH_EDGE
        tone = n.math("SUBTRACT", n.math("ADD", n.ramp(bz, 0.44 - e, 0.44 + e), n.ramp(bz, 0.56 - e, 0.56 + e)), 1.0)   # -1, 0, +1
        cam0 = n.new("ShaderNodeCameraData")
        bk = n.math("MULTIPLY", n.ramp(cam0.outputs["View Distance"], BRUSH_FADE[1], BRUSH_FADE[0]), BRUSH)
        col = n.scale(col, n.math("ADD", 1.0, n.math("MULTIPLY", tone, n.math("MULTIPLY", bk, BRUSH_VALUE))))
        warm = n.math("MULTIPLY", n.math("MAXIMUM", tone, 0.0), n.math("MULTIPLY", bk, BRUSH_HUE))
        cool = n.math("MULTIPLY", n.math("MAXIMUM", n.math("MULTIPLY", tone, -1.0), 0.0), n.math("MULTIPLY", bk, BRUSH_HUE))
        col = n.mixc(warm, col, _mul_colour(n, col, BRUSH_WARM))
        col = n.mixc(cool, col, _mul_colour(n, col, BRUSH_COOL))
    # strata: faint horizontal bands (wavering)
    if STRATA > 0:
        zw = n.math("ADD", zz, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 1.0 / 40.0, 2.0), 0.5), 2.0 * STRATA_WARP))
        band = n.math("ADD", 0.5, n.math("MULTIPLY", n.math("SINE", n.math("MULTIPLY", zw, 2.0 * math.pi / STRATA_SPACING)), 0.5))
        col = n.scale(col, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", band, STRATA)))
    # recess: darker and cooler where the face stands back into the rock, and under overhangs
    if RECESS > 0:
        rec = n.ramp(n.attr("recess"), RECESS_RANGE[0], RECESS_RANGE[1])
        rec = n.math("MAXIMUM", rec, n.math("MULTIPLY", n.ramp(nz, 0.0, -0.35), RECESS_UNDER))
        col = n.mixc(n.math("MULTIPLY", rec, RECESS), col, _mul_colour(n, col, RECESS_TINT))
    # joints: long slanting cracks in the wall's own (w, z), a few families, broken into long pieces
    joint, near = None, None
    steep = n.ramp(n.math("ABSOLUTE", nz), JOINT_STEEP[0], JOINT_STEEP[1])
    cam = n.new("ShaderNodeCameraData")
    fade = n.ramp(cam.outputs["View Distance"], JOINT_FADE[1], JOINT_FADE[0])
    sfade = n.ramp(sa, JOINT_S[1], JOINT_S[0], JOINT_S[2], 1.0)
    for fi, (ang, spacing, weight) in enumerate(JOINTS):
        a = math.radians(ang)
        q = n.math("ADD", n.math("MULTIPLY", w_, -math.sin(a)), n.math("MULTIPLY", zz, math.cos(a)))     # across the family
        al = n.math("ADD", n.math("MULTIPLY", w_, math.cos(a)), n.math("MULTIPLY", zz, math.sin(a)))     # along it
        wob = n.new("ShaderNodeCombineXYZ")
        n.link(n.math("DIVIDE", al, 30.0), wob.inputs[0])
        n.link(n.math("DIVIDE", q, 30.0), wob.inputs[1])
        wob.inputs[2].default_value = fi * 3.7 + JOINT_SEED
        q = n.math("ADD", q, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(wob.outputs[0], 1.0, 2.0), 0.5), 2.0 * JOINT_WARP * spacing))
        qs = n.math("DIVIDE", q, spacing)
        fr = n.math("FRACT", qs)
        d = n.math("MULTIPLY", n.math("MINIMUM", fr, n.math("SUBTRACT", 1.0, fr)), spacing)      # m to the nearest joint
        idx = n.math("FLOOR", n.math("ADD", qs, 0.5))
        seg = n.new("ShaderNodeCombineXYZ")
        n.link(n.math("DIVIDE", al, JOINT_SEG_LEN), seg.inputs[0])
        n.link(n.math("MULTIPLY", idx, 7.31), seg.inputs[1])
        seg.inputs[2].default_value = fi * 11.3 + JOINT_SEED
        pieces = n.ramp(n.noise(seg.outputs[0], 1.0, 2.0), JOINT_SEG_CUT, JOINT_SEG_CUT + 0.08)
        line = n.math("MULTIPLY", n.ramp(d, JOINT_WIDTH, JOINT_WIDTH * 0.3), n.math("MULTIPLY", pieces, weight))
        band_ = n.math("MULTIPLY", n.ramp(d, MOSS_JOINT_W, MOSS_JOINT_W * 0.3), n.math("MULTIPLY", pieces, weight))
        joint = line if joint is None else n.math("MAXIMUM", joint, line)
        near = band_ if near is None else n.math("MAXIMUM", near, band_)
    if joint is not None:
        jk = n.math("MULTIPLY", n.math("MULTIPLY", steep, fade), sfade)
        # joints keep to slab edges and clefts (subordinate to the slabs): elsewhere only JOINT_FREE of them
        onedge = n.math("MAXIMUM", n.ramp(n.attr("edge"), 0.05, 0.25), n.ramp(n.attr("recess"), 2.0, 5.0))
        jk = n.math("MULTIPLY", jk, n.math("ADD", JOINT_FREE, n.math("MULTIPLY", onedge, 1.0 - JOINT_FREE)))
        joint = n.math("MULTIPLY", joint, jk)
        near = n.math("MULTIPLY", near, steep)
        col = n.mixc(n.math("MULTIPLY", joint, JOINT_DARK), col, _mul_colour(n, col, tuple(c * 0.35 for c in JOINT_TINT)))
    # moss (2026-11-23, rebuilt): one COVERAGE field (where moss could be: ledges and the talus, down the clefts, along
    #   the joints; low; near the pool; inside a few big masses), then a hard threshold with a narrow ragged edge, so moss
    #   is opaque inside and rock outside -- never a see-through smear. MOSS_COVER sets how much is covered.
    ledge = n.math("MULTIPLY", n.ramp(nz, MOSS_NZ[0], MOSS_NZ[1]), n.math("ADD", 1.0 - MOSS_EDGE,
                                                                          n.math("MULTIPLY", n.ramp(n.attr("edge"), 0.04, 0.22), MOSS_EDGE)))
    where = ledge if near is None else n.math("MAXIMUM", ledge, n.math("MULTIPLY", near, MOSS_JOINT))
    if MOSS_CLEFT > 0:
        cl = n.ramp(n.attr("recess"), MOSS_CLEFT_RANGE[0], MOSS_CLEFT_RANGE[1])
        where = n.math("MAXIMUM", where, n.math("MULTIPLY", cl, MOSS_CLEFT))
    where = n.math("MULTIPLY", where, n.ramp(n.attr("hf"), MOSS_H[1], MOSS_H[0]))
    where = n.math("MULTIPLY", where, n.ramp(sa, MOSS_S[1], MOSS_S[0]))
    mass = n.ramp(n.noise(pos, 1.0 / MOSS_MASS_SIZE, 2.0, stretch=(1.0, 1.0, MOSS_MASS_STRETCH)), MOSS_CUT, MOSS_CUT + 0.25)
    cover = n.math("MULTIPLY", where, mass)
    rag = n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 1.0 / MOSS_RAG_SIZE, 3.0), 0.5), 2.0 * MOSS_RAG)
    cover = n.math("ADD", cover, n.math("MULTIPLY", rag, n.math("MINIMUM", n.math("MULTIPLY", where, 4.0), 1.0)))
    moss = n.ramp(cover, MOSS_COVER - MOSS_EDGE_SOFT, MOSS_COVER + MOSS_EDGE_SOFT)
    mtone = n.ramp(n.noise(pos, 1.0 / MOSS_TONE_SIZE, 2.0, stretch=(1.0, 1.0, 0.5)), 0.47, 0.53)
    col = n.mixc(moss, col, n.mixc(mtone, S(MOSS_COLOUR), S(MOSS_DARK)))
    # sand settled on ledges and tops towards the desert
    sand = n.math("MULTIPLY", n.ramp(nz, SAND_NZ[0], SAND_NZ[1]), n.ramp(sa, SAND_LEDGE_S[0], SAND_LEDGE_S[1]))
    col = n.mixc(sand, col, n.cattr("sandc"))
    bs = principled(n, col, ROCK_SHEEN)
    if joint is not None and JOINT_GROOVE > 0:
        bp = n.new("ShaderNodeBump")
        bp.inputs["Strength"].default_value = JOINT_GROOVE
        bp.inputs["Distance"].default_value = 0.3
        n.link(n.math("MULTIPLY", joint, -1.0), bp.inputs["Height"])
        n.t.links.new(bp.outputs["Normal"], bs.inputs["Normal"])
    surf = haze(n, geo, lp, bs.outputs[0], tm)
    n.t.links.new(surf, out.inputs["Surface"])
    return m


def water_material(tm):
    """The stream's water (cycles_kit.water_surface) in the lotus zone, blending by s to the gorge's open water."""
    return lotus_kit.water_in_zone(lambda n: water_shader(n, tm))


def water_shader(n, tm):
    """The gorge's own open water, built into tree n; returns its shader socket."""
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    nf = tm["nf"]
    deep = tuple(a + (b - a) * nf for a, b in zip(WATER_DEEP, WATER_NIGHT_DEEP))
    tint = tuple(a + (b - a) * nf for a, b in zip(WATER_TINT, WATER_NIGHT_DEEP))
    refl = WATER_GLOSS + (NIGHT["WATER_REFLECT"] - WATER_GLOSS) * nf
    dpt = n.math("MAXIMUM", n.attr("depth"), 0.0)
    k = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("DIVIDE", dpt, -WATER_CLEAR_DEPTH))), WATER_OPAQUE)
    tr = n.new("ShaderNodeBsdfTransparent")
    tr.inputs["Color"].default_value = S(tint)
    df = n.new("ShaderNodeBsdfDiffuse")
    df.inputs["Color"].default_value = S(deep)
    body = n.new("ShaderNodeMixShader")
    n.link(k, body.inputs[0])
    n.t.links.new(tr.outputs[0], body.inputs[1])
    n.t.links.new(df.outputs[0], body.inputs[2])
    gl = n.new("ShaderNodeBsdfGlossy")
    gl.inputs["Roughness"].default_value = WATER_ROUGH_DAY
    gl.inputs["Color"].default_value = (refl, refl, refl, 1.0)
    fr = n.new("ShaderNodeFresnel")
    fr.inputs["IOR"].default_value = 1.333
    mix = n.new("ShaderNodeMixShader")
    n.link(fr.outputs[0], mix.inputs[0])
    n.t.links.new(body.outputs[0], mix.inputs[1])
    n.t.links.new(gl.outputs[0], mix.inputs[2])
    a, b, c = tm["air"]
    surf = scenery_kit.open_water(n, geo, lp, tm, mix.outputs[0], CUR_SHOT[0])   # (s > 150 by day: the mirror)
    return haze(n, geo, lp, surf, tm)


def mist_material(ob, tm):
    m, n = new_material("mat_" + ob.name)
    out = n.new("ShaderNodeOutputMaterial")
    tc = n.new("ShaderNodeTexCoord")
    g = n.sep(tc.outputs["Generated"])
    gx, gy, gz = g["X"], g["Y"], g["Z"]
    along = n.math("MULTIPLY", n.ramp(gy, 0.0, 0.35), n.ramp(gy, 1.0, 0.65))
    across = n.math("MULTIPLY", n.ramp(gx, 0.0, 0.12), n.ramp(gx, 1.0, 0.88))
    low = float(ob["low"])
    lying = n.math("EXPONENT", n.math("MULTIPLY", gz, -3.0))                  # thick at its base, thinning upwards
    bell = n.math("EXPONENT", n.math("MULTIPLY", n.math("POWER", n.math("MULTIPLY", n.math("SUBTRACT", gz, 0.5), 3.0), 2.0), -1.0))
    hprof = n.math("ADD", n.math("MULTIPLY", lying, low), n.math("MULTIPLY", bell, 1.0 - low))
    hprof = n.math("MULTIPLY", hprof, n.ramp(gz, 0.0, 0.04))
    lump = n.ramp(n.noise(tc.outputs["Object"], 1.0 / MIST_LUMP_SIZE, 3.0), 0.3, 0.7, 1.0 - MIST_LUMP, 1.0 + MIST_LUMP)
    d = n.math("MULTIPLY", n.math("MULTIPLY", along, across), n.math("MULTIPLY", hprof, lump))
    d = n.math("MULTIPLY", d, float(ob["dens"]) * MIST_GAIN)
    vs = n.new("ShaderNodeVolumePrincipled")
    vs.inputs["Color"].default_value = S(tm["mist"])
    vs.inputs["Anisotropy"].default_value = MIST_ANISO
    vs.inputs["Absorption Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    n.link(d, vs.inputs["Density"])
    n.t.links.new(vs.outputs[0], out.inputs["Volume"])
    return m


# ================================================================ sky (the ending's, with day and dusk added)
def sky_colour(n, d):
    """The sky's colour (no stars, no moon) in direction d. With the night-only terms at their night values it is the
    ending's sky_colour; the sun glow is added on top (0 at night)."""
    p = n.sep(d)
    sky = n.mixc(n.ramp(p["Z"], 0.0, SKY_GRAD), S(SKY_HORIZON), S(SKY_TOP))
    left = n.math("MULTIPLY", n.ramp(p["X"], 0.15, -0.75), SKY_LEFT_AMOUNT)
    sky = n.mixc(left, sky, S(SKY_LEFT))
    mh = sky_dir(MOON_AZ, 0.0)
    g = n.math("POWER", n.math("MAXIMUM", n.dot(d, mh), 0.0), SKY_GLOW_SHARP)
    g = n.math("MULTIPLY", g, n.ramp(p["Z"], SKY_GLOW_HEIGHT, 0.0))
    sky = n.addc(sky, n.scale(S(SKY_GLOW), g))
    if SKY_ZENITH_DARK > 0:
        sky = n.scale(sky, n.ramp(p["Z"], 0.25, 1.0, 1.0, 1.0 - SKY_ZENITH_DARK))
    if max(SKY_LOW) > 0:
        sky = n.addc(sky, n.scale(S(SKY_LOW), n.ramp(p["Z"], SKY_LOW_HEIGHT, 0.0)))
    if max(SKY_BAND) > 0:
        b = star_band(n, d)
        if SKY_BAND_CLOUD > 0:
            cl = n.ramp(n.noise(d, 3.0, 4.0), 0.30, 0.72)
            b = n.math("MULTIPLY", b, n.math("ADD", 1.0 - SKY_BAND_CLOUD, n.math("MULTIPLY", cl, 1.6 * SKY_BAND_CLOUD)))
        sky = n.addc(sky, n.scale(S(SKY_BAND), b))
    if max(SKY_NEBULA) > 0:
        off = n.new("ShaderNodeVectorMath", operation="ADD")
        n.link(d, off.inputs[0])
        off.inputs[1].default_value = (4.1, 9.3, 2.7)
        nb = n.ramp(n.noise(off.outputs[0], SKY_NEBULA_SCALE, 3.0), 0.52, 0.78)
        sky = n.addc(sky, n.scale(S(SKY_NEBULA), n.math("MULTIPLY", nb, n.ramp(p["Z"], 0.02, 0.3))))
    if max(CUR_SUN_GLOW) > 0:
        sh = sky_dir(CUR_SUN_AZ, 0.0)
        g2 = n.math("POWER", n.math("MAXIMUM", n.dot(d, sh), 0.0), SUN_GLOW_SHARP)
        g2 = n.math("MULTIPLY", g2, n.ramp(p["Z"], SUN_GLOW_HEIGHT, -0.05))
        sky = n.addc(sky, n.scale(S(CUR_SUN_GLOW), g2))
    return sky


def star_band(n, d):
    bn = sky_dir(STAR_BAND_AZ + 90.0, STAR_BAND_TILT)
    x = n.math("DIVIDE", n.dot(d, bn), STAR_BAND_WIDTH)
    return n.math("EXPONENT", n.math("MULTIPLY", n.math("MULTIPLY", x, x), -1.0))


def star_layers(n, d):
    rich = star_band(n, d)
    if STAR_CLUMPS > 0:
        cl = n.ramp(n.noise(d, STAR_CLUMP_SCALE, 3.0), 0.50, 0.75)
        rich = n.math("MAXIMUM", rich, n.math("MULTIPLY", cl, STAR_CLUMPS))
    rich = n.math("MULTIPLY", rich, n.ramp(n.noise(d, 9.0, 3.0), 0.30, 0.62, 0.25, 1.0))
    mr = 1e-3
    tot = None
    for li, (scale, dens, s0, s1, pw, bright, keepto, warm) in enumerate(STAR_LAYERS):
        f = n.math("ADD", 1.0 - keepto, n.math("MULTIPLY", rich, keepto))
        m, rnd = dots(n, d, scale, n.math("MULTIPLY", f, dens), (s0 * mr * scale, s1 * mr * scale, pw), seed_ofs=31.0 + 7.0 * li)
        m = n.math("MULTIPLY", m, n.math("ADD", 0.35, n.math("MULTIPLY", rnd, 0.65)))
        col = S(STAR_COLOUR)
        if warm > 0:
            pick = n.math("LESS_THAN", n.math("FRACT", n.math("MULTIPLY", rnd, 7.31)), warm)
            col = n.mixc(pick, S(STAR_COLOUR), S(STAR_WARM_TINT))
        c = n.scale(col, n.math("MULTIPLY", m, bright * STAR_BRIGHT / 3.5))
        tot = c if tot is None else n.addc(tot, c)
    return tot


def world(tm):
    old = bpy.data.worlds.get("gorge_sky")
    if old:
        bpy.data.worlds.remove(old)
    w = bpy.data.worlds.new("gorge_sky")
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
    sky = sky_colour(n, d)
    low = n.ramp(p["Z"], STAR_LOW_FADE[0], STAR_LOW_FADE[1])
    wd = sky_dir(WARM_AZ, WARM_EL)
    cw = n.ramp(n.dot(d, wd), math.cos(math.radians(WARM_RADIUS)), math.cos(math.radians(WARM_RADIUS * (1 - WARM_SOFT))))
    mr = 1e-3
    warm, wrnd = dots(n, d, WARM_SCALE, WARM_DENSITY, (WARM_SIZE[0] * mr * WARM_SCALE, WARM_SIZE[1] * mr * WARM_SCALE, WARM_SIZE_POW), seed_ofs=5.0)
    warm = n.math("MULTIPLY", n.math("MULTIPLY", warm, cw), n.math("ADD", 0.4, n.math("MULTIPLY", wrnd, 0.6)))
    warmc = n.scale(S(WARM_COLOUR), n.math("MULTIPLY", warm, WARM_BRIGHT))
    if STAR_LAYERS:
        lay = n.scale(star_layers(n, d), n.math("SUBTRACT", 1.0, n.math("MULTIPLY", cw, WARM_REPLACE * 0.5)))
        stars = n.addc(n.scale(lay, low), warmc)
        stars_gl = n.addc(n.scale(lay, n.ramp(p["Z"], WATER_STAR_LOW_FADE[0], WATER_STAR_LOW_FADE[1])), warmc)
    else:
        cool, crnd = dots(n, d, STAR_SCALE, STAR_DENSITY, (STAR_SIZE[0] * mr * STAR_SCALE, STAR_SIZE[1] * mr * STAR_SCALE, STAR_SIZE_POW))
        cool = n.math("MULTIPLY", cool, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", cw, WARM_REPLACE)))
        cool = n.math("MULTIPLY", cool, n.math("ADD", 0.35, n.math("MULTIPLY", crnd, 0.65)))
        stars = n.addc(n.scale(S(STAR_COLOUR), n.math("MULTIPLY", n.math("MULTIPLY", cool, low), STAR_BRIGHT)), warmc)
        stars_gl = stars
    stars = n.scale(stars, tm["stars"])
    stars_gl = n.scale(stars_gl, tm["stars"])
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
    moonc = n.scale(S(MOON_COLOUR), n.math("MULTIPLY", n.math("ADD", n.math("MULTIPLY", moon, MOON_BRIGHT), halo), tm["moon_vis"]))
    lp = n.new("ShaderNodeLightPath")
    camr, glr = lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"]
    seen = n.addc(sky, n.scale(n.addc(stars, moonc), camr))
    if WATER_STARS > 0 or MOON_IN_WATER > 0:
        refl = n.addc(n.scale(stars_gl, WATER_STARS), n.scale(moonc, MOON_IN_WATER))
        seen = n.addc(seen, n.scale(refl, n.math("MULTIPLY", glr, n.math("SUBTRACT", 1.0, camr))))
    lit = n.new("ShaderNodeMix", data_type="RGBA", blend_type="MULTIPLY")
    lit.inputs[0].default_value = 1.0
    n.link(sky, lit.inputs[6])
    mx = max(SKY_LIGHT_COLOUR)
    lit.inputs[7].default_value = (SKY_LIGHT_COLOUR[0] / mx, SKY_LIGHT_COLOUR[1] / mx, SKY_LIGHT_COLOUR[2] / mx, 1.0)
    litc = n.scale(lit.outputs[2], SKY_LIGHT)
    see_k = n.math("MAXIMUM", lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"])
    col = n.mixc(see_k, litc, seen)
    n.link(col, bg.inputs["Color"])
    bg.inputs["Strength"].default_value = 1.0
    t.links.new(bg.outputs[0], out.inputs["Surface"])
    bpy.context.scene.world = w


# ================================================================ time of day
CUR_SUN_AZ = 0.0
CUR_SUN_GLOW = (0.0, 0.0, 0.0)


def time_of_day(t):
    """Set the sky's globals for t and return what the lights and materials need."""
    g = globals()
    nf = sstep(NIGHT_FADE[0], NIGHT_FADE[1], t)
    g["SKY_TOP"] = key_t(SKY_TOP_KEYS, t, NIGHT["SKY_TOP"])
    g["SKY_HORIZON"] = key_t(SKY_HORIZON_KEYS, t, NIGHT["SKY_HORIZON"])
    g["SKY_LIGHT"] = key_t(SKY_LIGHT_KEYS, t, NIGHT["SKY_LIGHT"])
    g["SKY_LIGHT_COLOUR"] = key_t(SKY_LIGHT_COLOUR_KEYS, t, NIGHT["SKY_LIGHT_COLOUR"])
    g["SKY_LEFT_AMOUNT"] = NIGHT["SKY_LEFT_AMOUNT"] * nf
    g["SKY_ZENITH_DARK"] = NIGHT["SKY_ZENITH_DARK"] * nf
    for k in ("SKY_GLOW", "SKY_LOW", "SKY_BAND", "SKY_NEBULA"):
        g[k] = tuple(c * nf for c in NIGHT[k])
    az, el, strength, colour = keys_multi(SUN_KEYS, t)
    g["CUR_SUN_AZ"] = az
    g["CUR_SUN_GLOW"] = key_t(SUN_GLOW_KEYS, t)
    a0, a1, a2 = keys_multi(AIR_KEYS, t)
    return {"t": t, "nf": nf, "stars": sstep(STAR_FADE[0], STAR_FADE[1], t),
            "moon_vis": sstep(MOON_SHOW[0], MOON_SHOW[1], t), "moonf": sstep(MOONLIGHT_FADE[0], MOONLIGHT_FADE[1], t),
            "sun": (az, el, strength, colour), "moon_dir": sky_dir(MOON_AZ, MOON_EL),
            "air": (a0, a1, a2), "mist": key_t(MIST_KEYS, t), "exposure": key_t(EXPOSURE_KEYS, t),
            "haze": keys_multi(HAZE_KEYS, t),
            "glow": NIGHT["STAR_GLOW"] * nf}


def lights(tm):
    for nm in ("sun", "moon", "fill"):
        ob = bpy.data.objects.get(nm)
        if ob:
            li = ob.data
            bpy.data.objects.remove(ob, do_unlink=True)
            bpy.data.lights.remove(li)
    az, el, strength, colour = tm["sun"]
    if strength > 0 and el > -2.0:
        l = bpy.data.lights.new("sun", "SUN")
        l.energy = strength
        l.color = colour
        l.angle = math.radians(SUN_ANGLE)
        o = link(bpy.data.objects.new("sun", l))
        o.rotation_euler = sky_dir(az, el).to_track_quat("Z", "Y").to_euler()
        if hasattr(o, "visible_glossy"):
            o.visible_glossy = SUN_IN_WATER
    mf = tm["moonf"]
    if mf > 0:
        l = bpy.data.lights.new("moon", "SUN")
        l.energy = (MOON_LIGHT - (FILL_MOON_TRIM if FILL_LIGHT > 0 else 0.0)) * mf
        l.color = MOON_LIGHT_COLOUR
        l.angle = math.radians(MOON_LIGHT_ANGLE)
        o = link(bpy.data.objects.new("moon", l))
        o.rotation_euler = sky_dir(MOON_AZ, MOON_EL).to_track_quat("Z", "Y").to_euler()
        if hasattr(o, "visible_glossy"):
            o.visible_glossy = False
        if FILL_LIGHT > 0:
            f = bpy.data.lights.new("fill", "SUN")
            f.energy = FILL_LIGHT * mf
            f.color = FILL_COLOUR
            f.angle = math.radians(20.0)
            if hasattr(f, "use_shadow"):
                f.use_shadow = FILL_SHADOW
            fo = link(bpy.data.objects.new("fill", f))
            fo.rotation_euler = sky_dir(MOON_AZ + 180.0, FILL_EL).to_track_quat("Z", "Y").to_euler()
            if hasattr(fo, "visible_glossy"):
                fo.visible_glossy = False


CUR_SHOT = [""]
CUR_CAM_Z = [0.0]           # (this shot's camera height: the haze is thicker below it, thinner up the faces)


def shot_cam_z(name):
    sh = SHOTS[name]
    if sh.get("abs"):
        return float(sh["cam"][2])
    return ground_at(sh["cam"][0], sh["cam"][1])[2] + float(sh["cam"][2])


def apply_time(t):
    tm = time_of_day(t)
    # the stream's kit for this camera: its sun's direction, and its air (STREAM's AIR x LOTUS_AIR_SHOT for this shot)
    lotus_kit.kit_for_shot(tm["sun"][0], tm["sun"][1], LOTUS_AIR_SHOT.get(CUR_SHOT[0], 1.0))
    world(tm)
    lights(tm)
    rm = rock_material(tm)
    fm = FLOOR_OB.data.materials                             # (assigned by slot: clear() would reset the faces' slots)
    while len(fm) < 2:
        fm.append(None)
    fm[0] = floor_material(tm)
    fm[1] = rm                                               # (slot 1: the upland)
    for ob in WALL_OBS:
        ob.data.materials.clear()
        ob.data.materials.append(rm)
    wm = water_material(tm)
    for ob in WATER_OBS:
        ob.data.materials.clear()
        ob.data.materials.append(wm)
    for ob in BOULDER_OBS:
        ob.data.materials.clear()
        ob.data.materials.append(rm)
    pm = peak_material(tm)
    for ob in PEAK_OBS:
        ob.data.materials.clear()
        ob.data.materials.append(pm)
    for ob in MIST_OBS:
        ob.data.materials.clear()
        ob.data.materials.append(mist_material(ob, tm))
    lotus_kit.apply_materials(tm)
    scenery_kit.apply_materials(tm)
    sc = bpy.context.scene
    sc.view_settings.exposure = tm["exposure"]
    cg = sc.compositing_node_group
    if cg is not None and cg.nodes.get("paint") is not None:
        on = PAINT_FILTER > 0 and tm["t"] < PAINT_T
        cg.nodes["paint_mix"].inputs[0].default_value = PAINT_FILTER if on else 0.0
        kw = cg.nodes["paint"]
        kw.mute = not on
        sz = max(1, int(round(PAINT_SIZE * args.res / 960.0)))
        if "Size" in kw.inputs:
            kw.inputs["Size"].default_value = sz
        elif hasattr(kw, "size"):
            kw.size = sz
    gl = sc.compositing_node_group.nodes.get("glow") if sc.compositing_node_group else None
    if gl is not None:
        try:
            gl.inputs["Strength"].default_value = tm["glow"]
        except Exception as e:
            print("[gorge] glow strength not set:", e)
    return tm


# ================================================================ cameras and props per shot
def ground_at(s, u):
    px, py = PATH.point(s)
    tx, ty = PATH.tangent(s)
    x, y = float(px - u * ty), float(py + u * tx)
    z = float(floor_eval(np.array([x]), np.array([y]))[0][0])
    if s < WATER_END:
        z = max(z, WATER_Z)
    return x, y, z, float(tx), float(ty)


def set_shot(name):
    sh = SHOTS[name]
    cs, cu, ch = sh["cam"]
    ls, lu, lh = sh["look"]
    cx, cy, cz, _, _ = ground_at(cs, cu)
    lx, ly, lz, _, _ = ground_at(ls, lu)
    if sh.get("abs"):
        cz, lz = ch, lh
    else:
        cz, lz = cz + ch, lz + lh
    cam = bpy.context.scene.camera
    cam.location = (cx, cy, cz)
    cam.rotation_euler = (Vector((lx, ly, lz)) - Vector((cx, cy, cz))).to_track_quat("-Z", "Y").to_euler()
    cam.data.lens = sh["lens"]
    boat = bpy.data.objects["boat"]
    lulu = bpy.data.objects["lulu"]
    dog = bpy.data.objects["dog"]

    def show(root, on):
        for o in [root] + list(root.children_recursive):
            o.hide_render = not on
    # (the assets' fronts face -y: turned by pi to face along the line, away from the camera)
    if sh.get("boat"):
        bs, bu, byaw, where = sh["boat"]
        bx, by, bz, tx, ty = ground_at(bs, bu)
        boat.location = (bx, by, WATER_Z if where == "water" else bz - BOAT_SINK - 0.05)
        boat.rotation_euler = (0.0, 0.0, math.atan2(-tx, ty) + math.pi + math.radians(byaw))
        show(boat, True)
        if where == "water":
            lotus_kit.set_rings(bx, by)                      # (the stream's rings on the water round the boat)
    else:
        show(boat, False)
    show(dog, False)
    if sh.get("lulu"):
        ls_, lu_ = sh["lulu"]
        _, _, _, tx, ty = ground_at(ls_, lu_)
        yaw = math.atan2(-tx, ty) + math.pi
        if sh.get("in_boat") and sh.get("boat"):
            bpy.context.view_layer.update()
            p = boat.matrix_world @ Vector((0.0, 0.35, BOAT_SINK + 0.14))
            lx_, ly_, lz_ = p.x, p.y, p.z
            d = boat.matrix_world @ Vector(DOG_IN_BOAT[:2] + (BOAT_SINK + DOG_IN_BOAT[2],))
            dog.location = (d.x, d.y, d.z - dog["foot"])
            dog.rotation_euler = boat.rotation_euler.copy()
            yaw = boat.rotation_euler.z
        else:
            lx_, ly_, lz_, tx, ty = ground_at(ls_, lu_)
            ox, oy = DOG_BESIDE
            dx_, dy_, dz_, _, _ = ground_at(ls_ + oy, lu_ + ox)
            dog.location = (dx_, dy_, dz_ - dog["foot"])
            dog.rotation_euler = (0.0, 0.0, yaw - 0.4)
        show(dog, True)
        lulu.location = (lx_, ly_, lz_ - lulu["foot"])
        lulu.rotation_euler = (0.0, 0.0, yaw)
        show(lulu, True)
        dist = (Vector((lx_, ly_, lz_)) - cam.location).length
        print(f"[gorge] shot {name}: Lulu {dist:.0f} m from the camera")
        cam.data.dof.use_dof = bool(sh.get("fstop"))
        if sh.get("fstop"):
            cam.data.dof.focus_distance = dist
            cam.data.dof.aperture_fstop = sh["fstop"]
    else:
        show(lulu, False)
        cam.data.dof.use_dof = False
    scenery_kit.set_shot(name, cam)
    print(f"[gorge] shot {name}: cam s {cs} at ({cx:.1f}, {cy:.1f}, {cz:.1f}) looking at s {ls} z {lz:.1f}, t {shot_t(name)}")


def shot_t(name):
    return globals()["T_" + name.upper()]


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
        print("[gorge] no GPU:", e)
    c.samples = SAMPLES
    c.use_adaptive_sampling = True
    c.adaptive_threshold = 0.01
    c.use_denoising = True
    c.max_bounces = 6
    c.diffuse_bounces = 2
    c.glossy_bounces = 2
    c.transparent_max_bounces = 8
    c.caustics_reflective = False
    c.caustics_refractive = False
    c.sample_clamp_indirect = 4.0
    for nm, v in (("volume_bounces", 0), ("volume_biased", True), ("volume_step_rate", 1.0), ("volume_max_steps", 512)):
        try:
            setattr(c, nm, v)
        except Exception as e:
            print(f"[gorge] cycles {nm} not set ({e})")
    c.filter_width = 1.2
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    # compositor: the ending's soft glow round bright points (stars, moon), its strength set per shot
    r.use_compositing = True
    g = bpy.data.node_groups.new("gorge_post", "CompositorNodeTree")
    g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    rl = g.nodes.new("CompositorNodeRLayers")
    rl.scene = sc
    last = rl.outputs["Image"]
    # the painting filter (PAINT_*): Kuwahara, anisotropic, mixed over the frame; per shot in apply_time()
    kw = g.nodes.new("CompositorNodeKuwahara")
    kw.name = "paint"
    g.links.new(last, kw.inputs["Image"])
    for nm, val in (("Type", "Anisotropic"), ("Variation", "Anisotropic"), ("High Precision", True),
                    ("Sharpness", PAINT_SHARP), ("Eccentricity", PAINT_ECCENTRICITY), ("Uniformity", 4)):
        if nm in kw.inputs:
            try:
                kw.inputs[nm].default_value = val
            except Exception as e:
                print(f"[gorge] kuwahara: {nm} not set ({e})")
    for nm, val in (("variation", "ANISOTROPIC"), ("use_high_precision", True)):
        if hasattr(kw, nm):
            try:
                setattr(kw, nm, val)
            except Exception as e:
                print(f"[gorge] kuwahara: {nm} not set ({e})")
    print("[gorge] kuwahara inputs: " + ", ".join(i.name for i in kw.inputs))
    pm = g.nodes.new("ShaderNodeMix")
    pm.name = "paint_mix"
    pm.data_type = "RGBA"
    pm.inputs[0].default_value = 0.0
    g.links.new(last, pm.inputs[6])
    g.links.new(kw.outputs["Image"], pm.inputs[7])
    last = pm.outputs[2]
    gl = g.nodes.new("CompositorNodeGlare")
    gl.name = "glow"
    for nm, val in (("Type", "Fog Glow"), ("Quality", "High"), ("Threshold", 0.4), ("Smoothness", 0.5),
                    ("Strength", 0.0), ("Size", STAR_GLOW_SIZE), ("Saturation", 1.0)):
        try:
            gl.inputs[nm].default_value = val
        except Exception as e:
            print(f"[gorge] glare: {nm} not set ({e})")
    g.links.new(last, gl.inputs["Image"])
    sub = g.nodes.new("ShaderNodeMix")
    sub.data_type = "RGBA"
    sub.blend_type = "SUBTRACT"
    sub.inputs[0].default_value = 1.0
    g.links.new(gl.outputs["Image"], sub.inputs[6])
    g.links.new(last, sub.inputs[7])
    ad = g.nodes.new("ShaderNodeMix")
    ad.data_type = "RGBA"
    ad.blend_type = "ADD"
    ad.inputs[0].default_value = 1.0
    g.links.new(last, ad.inputs[6])
    g.links.new(sub.outputs[2], ad.inputs[7])
    go = g.nodes.new("NodeGroupOutput")
    g.links.new(ad.outputs[2], go.inputs[0])
    sc.compositing_node_group = g


def write_map(path, cell=2.0):
    """Top view: floor height in grey (water blue), wall feet red, the line white, cameras yellow, Lulu orange."""
    xs = np.arange(-320.0, 320.0, cell)
    ys = np.arange(S_START - 20.0, S_MOUTH + 450.0, cell)
    XX, YY = np.meshgrid(xs, ys)
    z, s, u, chan, ramp = floor_eval(XX.ravel(), YY.ravel())
    z = z.reshape(XX.shape)
    s = s.reshape(XX.shape)
    g = np.clip((z + 5.0) / 60.0, 0, 1) * 0.8 + 0.1
    img = np.stack([g, g, g, np.ones_like(g)], -1)
    wet = (z < WATER_Z) & (s < WATER_END)
    img[wet] = (0.15, 0.35, 0.7, 1.0)

    def dot(x, y, col, r=1):
        i, j = int(round((y - ys[0]) / cell)), int(round((x - xs[0]) / cell))
        img[max(i - r, 0):i + r + 1, max(j - r, 0):j + r + 1] = col
    for w in WALLS:
        for x, y in zip(w.x[::2], w.y[::2]):
            if xs[0] <= x < xs[-1] and ys[0] <= y < ys[-1]:
                dot(x, y, (0.9, 0.15, 0.1, 1.0), 0)
    for sv in np.arange(S_START, S_MOUTH + 400, 3.0):
        x, y = PATH.point(sv)
        if ys[0] <= y < ys[-1]:
            dot(x, y, (1, 1, 1, 1), 0)
    for nm, sh in SHOTS.items():
        x, y, _, _, _ = ground_at(sh["cam"][0], sh["cam"][1])
        dot(x, y, (1.0, 0.9, 0.1, 1.0), 3)
        if sh.get("lulu"):
            x, y, _, _, _ = ground_at(*sh["lulu"])
            dot(x, y, (1.0, 0.5, 0.0, 1.0), 2)
    im = bpy.data.images.new("gorge_map", len(xs), len(ys), alpha=False)
    im.pixels.foreach_set(img.astype(np.float32).ravel())
    im.filepath_raw = path
    im.file_format = "PNG"
    im.save()
    bpy.data.images.remove(im)
    print(f"[gorge] map {path}")


def clear():
    for ob in list(bpy.data.objects):
        bpy.data.objects.remove(ob, do_unlink=True)
    for coll in (bpy.data.meshes, bpy.data.materials, bpy.data.lights, bpy.data.cameras, bpy.data.worlds):
        for x in list(coll):
            coll.remove(x)


# ================================================================ run
clear()
render_settings()
FLOOR_OB = build_floor()
WALL_OBS = [build_wall(WALLS[0], "wall_left"), build_wall(WALLS[1], "wall_right")]
WATER_OBS = build_water()
MIST_OBS = build_mist()
PEAK_OBS = build_peaks()
BOULDER_OBS = build_boulders()
sys.path.insert(0, HERE)
import lotus_kit  # noqa: E402  (next to this file)
lotus_kit.setup(globals())
lotus_kit.build_all()
lotus_kit.build_props()
print("[gorge] lotus assets: " + ", ".join(sorted(set(lotus_kit.REPORT))))
scenery_kit.setup(globals())
scenery_kit.build_all()
_c = bpy.data.cameras.new("cam")
_c.sensor_width = 36.0
_c.sensor_fit = "HORIZONTAL"
_c.clip_start = 0.1
_c.clip_end = 9000.0
bpy.context.scene.camera = link(bpy.data.objects.new("cam", _c))
print(f"[gorge] scene built in {time.time() - T0:.1f} s")
for _s in (0, 150, 300, 430, 500, 570, 600):
    print(f"[gorge]   s {_s:4d}: floor {float(BASE(_s)):6.1f}  half width {float(HW(_s)):5.1f}  top {float(TOP(_s)):6.1f}"
          f"  ramp {float(RAMP_H(_s)):5.1f} over {float(RAMP_W(_s)):5.1f} m")

shots = [s.strip() for s in args.shots.split(",") if s.strip()]
for nm in shots:
    if nm not in SHOTS:
        raise SystemExit(f"[gorge] no shot called {nm} (have {', '.join(SHOTS)})")
out_dir = os.path.abspath(args.out)
os.makedirs(out_dir, exist_ok=True)
if args.map:
    write_map(os.path.join(out_dir, f"{args.prefix}map.png"))

if args.export:
    import export_gorge_unity  # noqa: E402  (next to this file)
    export_gorge_unity.run(globals(), os.path.abspath(args.export), args.export_opts)
    scenery_kit.report_memory()
    shots = []

if args.blend and not args.export:
    CUR_SHOT[0] = shots[0]
    CUR_CAM_Z[0] = shot_cam_z(shots[0])
    apply_time(shot_t(shots[0]))
    set_shot(shots[0])
    os.makedirs(os.path.dirname(os.path.abspath(args.blend)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    print(f"[gorge] saved {args.blend}")

for nm in shots:
    CUR_SHOT[0] = nm
    CUR_CAM_Z[0] = shot_cam_z(nm)
    apply_time(shot_t(nm))
    set_shot(nm)
    path = os.path.join(out_dir, f"{args.prefix}{nm}.png")
    bpy.context.scene.render.filepath = path
    T1 = time.time()
    bpy.ops.render.render(write_still=True)
    print(f"[gorge] rendered {nm}: {path} in {time.time() - T1:.1f} s (total {time.time() - T0:.1f} s)")
    scenery_kit.report_memory()
