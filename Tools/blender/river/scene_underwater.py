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
FLOWER_TRANS_MIX = 0.5      # 0..1: how far the light through a petal goes to FLOWER_TRANS_TINT from the petal's own colour
FLOWER_TRANS_GAIN = 1.2     # brightness of the light through a petal (over the water, low: pale pink petals read orange-red)
FLOWER_SHADOW_PASS = 0.55   # (PAINTERLY_RECIPE 9.2: 0.55 pink see-through on shadow rays)
FLOWER_SHADOW_TINT = (1.0, 0.55, 0.55)
# -- the floor
BED_COLOUR = (0.30, 0.38, 0.26)     # the floor's own colour (as on screen), before the water's colour is laid over it
BED_COLOUR2 = (0.20, 0.30, 0.24)    # its second colour, in slow patches
BOAT_TURN = 40.0            # degrees the boat (and its oars) is swung about its middle from lying along the stream (0 = as
                            # scene_layers.py moors it: from the main camera then it is seen end-on, a short pointed plate)
BOAT_OWN = 0.0              # 0..1: share of the boat's own colour shown unlit (over the water: in the leaves' shade it goes
                            # grey-tan without it; under the water 0: it is a silhouette)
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
# swim: Lulu has swum part of the way to the boat; the camera follows behind him, low, looking up at the boat (the game's own
# third-person relation). Lulu and the flower stand somewhere else for this camera only (under and sink do not change).
# (round 9) Seen from straight below (round 8: the boat steep on the bright window) she is an unlit lump whatever is done to
# her. So: the camera of the descent shot's last second, carried on: behind her and lower, looking up ~30 degrees past her at
# the boat. Her sunlit top and back show; the boat sits at the edge of the bright window, not on it.
SWIM_ALONG = 0.3            # share of the way (along the ground) from where she hung after the fall to under the boat
SWIM_LULU_DEPTH = 1.7       # m under the water: her middle (she has started up towards the boat)
SWIM_CAM_BACK = 3.3         # m: the camera behind her (away from the boat), along the ground
SWIM_CAM_ROUND = 45.0       # degrees it is swung round her from straight behind (+ = to her right). From straight behind
                            # (tried -12) she is a foreshortened lump over the boat; from her right the boat stands clear on
                            # the right, the flower on the left, her arms show
SWIM_CAM_DOWN = 1.6         # m it is lower than her middle (with SWIM_CAM_BACK: how steeply she is seen from below)
SWIM_LOOK = (0.0, 1.0, 1.0) # the point it looks at, from her middle: m to her right, m on towards the boat, m up
SWIM_LULU_LEAN = 25.0       # degrees her body leans from upright towards the boat (swimming up to it; 40: all feet)
SWIM_ARMS = 80.0            # degrees her arms are lifted out from her sides (the rig's arm bones)
SWIM_HEAD_UP = 30.0         # degrees her head tips back (looking up at the boat)
SWIM_LENS = 24.0            # mm
SWIM_EXPOSURE = 0.45        # stops (the descent shot's under-water exposure)
SWIM_GRADE = 1.0            # 0..1 of the descent shot's under-water grade (ANIM_UW_GAIN), so the two join
SWIM_FLOWER_OFF = (-1.6, -0.6, 0.7)   # the flower from Lulu: m to her right, m on towards the boat, m up (left behind, sinking)
SWIM_FLOWER_TILT = 35.0     # degrees the sinking flower has tipped over
SWIM_CLEAR = 1.4            # m: stems, leaves and fish within this of the camera-Lulu-boat lines are hidden for this camera only
SWIM_CLEAR_BEHIND = 5.0     # m: the clear line goes on this far past her (away from the camera), behind her silhouette
SWIM_FILL = 0.0            # W: the soft light on her from beside the camera (round 8 tried 400: the water eats it)
SWIM_FILL_TINT = (0.75, 1.0, 0.92)
SWIM_FILL_CONE = 28.0      # degrees: wide enough for her, not for the leaves round her
SWIM_FILL_SIDE = 1.5       # m to the side of the camera it sits (+ = to the camera's right), so she keeps a lit and a dark side
SWIM_CLEAR_CAM = 2.0      # m: ... and any within this of the camera itself
# boat: the stream's own picture (scene_layers.py's "boat" camera, behind the boat, over the water) under this script's real
# light, to set beside the flat-painted river. For the stream as it is elsewhere (no gap, the boat along the stream, crew in
# it) and the over-water light, run with --stream: it sets the STREAM numbers below over the defaults (any --set comes after).
# The sun is lower and against the camera, so the far leaves are lit through (PAINTERLY_RECIPE 9.1; the default 63 degrees is
# for the under-water opening and lights them flat). Roma agreed to the two suns (DECISIONS_LOG 70).
STREAM = {
    "GAP_R": 0.01, "BOAT_TURN": 0.0, "BOAT_CREW": True, "DROP_UNDERWATER_DETAILS": False, "SHOW_FLOATS": True,
    "STREAM_LIFE": True,
    "SUN_ELEV": 40.0, "SUN_AZ": 25.0, "DESC_SKY_SUN_GLOW": 0.2, "AIR": 0.45,
    "DESC_WATER_SCATTER": 0.3,  # (the water's matte share; at 0.45 the fish under it washed out)
    # the shade cool and deep against the lit-through yellow-green (the sky fills it; the light through a leaf onto the next
    # is blue-green, not yellow; the light through keeps more of each leaf's own colour): the flat river's teal / deep greens
    "DESC_SKY_LIGHT": 1.2, "LEAF_TRANS_MIX": 0.35, "LEAF_SHADOW_TINT": (0.40, 0.85, 0.70),
    # the petals pale pink, lit through (gain 1.2: orange-red; 2.0 with a cream tint: yellow lamps)
    "FLOWER_TRANS_TINT": (1.0, 0.66, 0.70), "FLOWER_TRANS_GAIN": 1.6,
    "BOAT_OWN": 0.4,
    # the far air: deep blue-green low among the stems, warm and pale up where the sun comes through the roof
    "AIR_LOW": (0.20, 0.46, 0.44),
    # the lit water paler (the sun's patches on it read against the leaves' shadows)
    "DESC_WATER_MURK": (0.45, 0.74, 0.70),
    # (Roma 2026-11-22: the flat fish on the water "完全是扁平的": real generated fish under the surface, in schools)
    "FISH3D": True,
    "BANK_ROLL": 1.1,           # (Roma 2026-11-22: the banks are a flat plate; they should rise and fall. 0.6: "更明显一点")
}
AIR = 0.0                   # 0..1: over the water, how far things go into the air's colour with distance (0 = none: every
                            # picture before `boat` was made without it)
AIR_START = 7.0             # m: nothing nearer than this takes any (AIR 0.6 from 0 m: the whole picture milky)
AIR_DIST = 22.0             # m past that at which ~63 % of AIR has come in
AIR_COLOUR = (0.72, 0.92, 0.66)     # the air under the leaves, as on screen: warm yellow-green (sunlight through the roof)
# -- real fish in the water (generated models, instanced under the surface, in schools)
FISH3D = False              # True = they replace scene_layers.py's flat goldfish and dark fish
FISH3D_MODELS = ["01_source/generated/assets/fish_goldfish/fish_goldfish_a.glb",      # (from w12-lulu/; red, orange and white)
                 "01_source/generated/assets/fish_goldfish/fish_goldfish_c.glb"]      # (white with red patches)
FISH3D_FACE = -90.0         # degrees: a correction about each fish's own up axis, on top of the head found from the model's
                            # shape (printed: "fish model ..."). Found by looking (the `fish` camera, one school, FISH3D_SCHOOLS=0):
                            # at 0 the school swims sideways, at 90 backwards, at -90 heads lead
FISH3D_LEN = (0.34, 0.46)   # m, nose to tail: a school's own size is drawn from this (each fish then within 12 %). At
                            # 0.24..0.32 and 0.26 m deep they were faint pink smudges from the boat camera
FISH3D_FOG = 0.15           # 0..1: how much of the water's colour is laid over a fish by distance (1 = as everything else)
FISH3D_SCHOOLS = 9          # schools along the whole stream, besides FISH3D_HERO
FISH3D_COUNT = (14, 26)     # fish in a school
FISH3D_SPREAD = (1.6, 0.55, 0.06)   # m: how far a school strings out along its line, across it, and in depth
FISH3D_DEPTH = 0.16         # m under the surface: the middle of a school (the stream is 0.5 deep outside the pool)
FISH3D_CURVE = 40.0         # degrees: how far, at most, a school's line has turned from its middle to each end
FISH3D_TURN = 8.0           # degrees a fish strays from the line's direction, at most
FISH3D_PITCH = 7.0          # degrees a fish noses up or down, at most
FISH3D_OWN = 0.7            # (0.5 with the water's matte share 0.45: pale ghosts) 0..1: share of a fish's own colour shown unlit (they keep their red in the leaves' shade)
FISH3D_SEED = 7
FISH3D_HERO = [             # schools placed by hand: (m across from the stream's middle, y, heading degrees (90 = up the stream), fish)
    (-1.5, 3.6, 75.0, 22),          # boat camera: ahead and to the left of the boat
    (1.3, -0.6, 110.0, 16),         # boat camera: beside the boat, right
    (0.3, 35.0, 160.0, 24),         # low camera: the water in front
    (0.6, 64.5, 200.0, 14),         # close camera: the strip of water in front
]
LAYERS_SET = []             # more of scene_layers.py's own numbers to set, as "NAME=VALUE" strings (after UW_LAYERS_SET)
AIR_LOW = None              # the air's colour at the ground, as on screen; None = AIR_COLOUR all the way up (one flat wall
                            # behind the leaves where nothing stands)
AIR_LOW_TOP = 3.0           # m over the water where it has become AIR_COLOUR
BANK_ROLL = 0.0             # m: slow humps on the banks (scene_layers.py's BANK_ROLL; its size and start are set there). 0 = flat
STREAM_LIFE = False         # True = scene_layers.py's goldfish and rings on the water stay (from below they are specks: False)
BOAT_CREW = False           # True = the Lulu and dog scene_layers.py seats in the boat stay (the under-water pictures: False)
BOATCAM_POS = (0.0, -6.0, 2.1)      # the camera, from the boat: m across (from the stream's centre there), along, over the water
BOATCAM_LOOK = (0.0, 7.5, 1.6)      # the point it looks at, the same way
BOATCAM_LENS = 25.0         # mm (scene_layers.py's cameras: 44 degrees top to bottom)
BOATCAM_EXPOSURE = 0.15     # stops
# -- the descent (desc1..desc4): Lulu comes down holding the flower over his head, through the gap, into the water, and sinks to
# where he hangs in the under picture. Same world, sun and materials; each camera has its own Lulu, flower and camera.
# Positions are metres from DESC_E, the point on the water straight over where he hangs in `under` (x, y, then height of his
# middle: + above the water). cam / look: the camera and the point it looks at, from his middle.
DESC_FLOWER_HEAD = 1.2      # m across the flower's head while he holds it (the sinking flower elsewhere is FLOWER_HEAD)
DESC_STEM = 1.5             # m of stem from his hands up to the head
DESC_GRIP_FWD = 0.20        # m in front of his chest where his hands meet round the stem
DESC_LEGS_BEND = 25.0       # degrees his legs bend (hanging, a little bent)
DESC_LET_GO_ARMS = 50.0     # degrees his arms lift out from his sides once he has let go (desc4)
DESC_SKY_TOP = (0.50, 0.72, 0.95)       # the sky overhead, as on screen (cameras above the water only)
DESC_SKY_HORIZON = (0.80, 0.90, 0.95)   # ... and at the horizon
DESC_SKY_LIGHT = 0.8        # how strongly that sky lights things above the water (under the water it is SKY_LIGHT)
DESC_SKY_SEEN = 1.0         # how bright the sky is where it is seen straight or mirrored in the water
DESC_SKY_SUN = (1.0, 0.92, 0.78)    # added to the sky towards the sun (paler, warmer), as on screen
DESC_SKY_SUN_GLOW = 0.6     # how much of it (0 = a flat gradient)
DESC_SKY_SUN_SHARP = 3.0    # how tight round the sun (up = a smaller halo)
DESC_WATER_MURK = (0.30, 0.55, 0.55)    # the matte murk under the water's top, seen from above (it takes the falling shadows)
DESC_WATER_SCATTER = 0.25   # how much of it shows from above (0 = clear glass, no shadows on the water; under the water: always 0)
DESC_PETAL_RIM_UP = 0.30    # how far the outer rims of the petals turn up while falling ("wind" shape; share of a petal's length)
DESC_FLOWER_WIND = 1.0      # 0..1 how much of the "wind" shape while he holds the flower (flat, rims up); 0 when it sinks
DESC_FINGER_CURL = 70.0     # degrees each finger joint curls round the stem (sign flips the way)
DESC_FINGER_AXIS = "X"      # which local axis the finger bones curl about
DESC_RING_WAVE = 0.35      # m between two rings on the water round his feet (desc3)
DESC_RING_RADIUS = 0.8      # m out from his feet where the rings are
DESC_RING_WIDTH = 0.5       # m: how wide the band of rings is (two or so)
DESC = {
    # high over the roof, falling towards the gap; the camera behind and above him, looking down past him at the gap
    "desc1": dict(lulu=(0.0, 0.0, 7.0), turn=0.0, lean=6.0, head_up=0.0, sway=6.0, flower=None, flower_tip=(0, 0, 1),
                  cam=(2.4, -6.0, 2.4), look=(0.0, 2.0, -1.4), lens=20.0, above=True, rings=0.0, beams=0.0, exposure=-0.1),
    # a metre or two over the water, below the leaves' height; the camera about as high, a little lower, against the light
    "desc2": dict(lulu=(0.0, 0.0, 2.1), turn=180.0, lean=8.0, head_up=15.0, sway=-5.0, flower=None, flower_tip=(0, 0, 1),
                  cam=(1.0, -4.8, -1.5), look=(0.0, 0.0, 0.4), lens=28.0, above=True, rings=0.0, beams=0.0, exposure=-0.2),
    # feet and calves going in; the camera just over the water (0.4 m), rings round him
    "desc3": dict(lulu=(0.0, 0.0, 0.25), turn=180.0, lean=5.0, head_up=15.0, sway=3.0, flower=None, flower_tip=(0, 0, 1),
                  cam=(0.7, -3.6, 0.15), look=(0.0, 0.0, 0.9), lens=26.0, above=True, rings=0.5, beams=0.0, exposure=-0.2),
    # a metre or two under; the camera has followed him down, looking a little up; the flower let go, just under the surface
    "desc4": dict(lulu=(0.0, 0.0, -1.7), turn=0.0, lean=12.0, head_up=35.0, sway=0.0, flower=(0.7, 0.6, -0.35),
                  flower_tip=(0.3, -0.4, 1.0), cam=(0.6, -3.4, -1.3), look=(0.0, 0.8, 1.2), lens=24.0, above=False,
                  rings=0.0, beams=0.75, exposure=0.25),
}
# -- the descent as one shot (--anim): one camera, no cut, the four stills above as points on its way
ANIM_FPS = 12
ANIM_SECONDS = 10.0
ANIM_SAMPLES = 24           # Cycles samples per frame (denoised)
ANIM_TOP = 7.0              # m: height of Lulu's middle over the water at the start
ANIM_TOUCH = 6.0            # s: when her feet touch the water
ANIM_END = -2.05            # m: her middle at the end (under the water)
ANIM_EASE_IN = 0.6          # s: she starts from a hover, reaching her falling speed over this
ANIM_WATER_SLOW = 0.5       # s: how fast her speed drops to the slower sinking speed once her feet are in
ANIM_END_SLOW = 0.5         # share her sinking speed drops by over the last 1.5 s
ANIM_SWAY = (0.15, 3.2)     # m and s: the slow side-to-side drift while she hangs under the flower
ANIM_BOB = (0.06, 2.1)      # m and s: the up-and-down float (above the water only)
ANIM_TURN = 10.0            # degrees: which way she faces all the way (0 = up the stream; + = towards the boat)
ANIM_FLOWER_REST = 1.2      # s: after she lets go (her head under), the flower rests on the water this long, then sinks
ANIM_FLOWER_SINK = 0.18     # m/s: how fast it sinks then (slower than her)
ANIM_FLOWER_TILT = 40.0     # degrees it has tipped over by the end
ANIM_FLOWER_DRIFT = (0.5, 0.3)      # m it drifts sideways (x, y) after she lets go
ANIM_RING_SPEED = 0.7       # m/s the rings spread from her feet
ANIM_RING_FADE = 2.0        # s for the rings to fade to a third
ANIM_RING_AMOUNT = 0.6      # their strength when they start
# the camera's path: (time s, angle round her from up the stream (deg; 0 = in front of her, 180 = behind), distance across the
# ground from her (m), its height over the water (m, absolute), the point it looks at from her middle (m), lens mm). Smooth
# through all of them (eased at both ends): behind and above her -> round to her front-right side, low over the water -> through
# the surface quickly -> behind her under the water, looking up towards the `under` picture
ANIM_CAM = [
    # (it goes round her LEFT side: her front-right is where the boat lies, and the camera ended up inside it)
    (0.0, 158.0, 6.46, 9.4, (0.0, 2.0, -1.4), 20.0),
    # (behind her the roof of leaves starts 2 m away: stay over the leaves (> 4.5 m) while behind, come down only at her side)
    (2.5, 215.0, 5.0, 6.2, (0.0, 1.0, -0.8), 22.0),
    (4.2, 268.0, 4.0, 2.8, (0.0, 0.3, 0.0), 24.0),
    (5.2, 290.0, 4.0, 0.9, (0.0, 0.0, 0.3), 26.0),
    (6.0, 312.0, 4.0, 0.4, (0.0, 0.0, 0.5), 26.0),
    (6.7, 305.0, 3.8, 0.3, (0.0, 0.0, 0.5), 26.0),
    (7.1, 265.0, 3.8, -0.7, (0.0, 0.0, 1.1), 24.0),
    (8.0, 215.0, 3.5, -1.9, (0.0, 0.6, 1.4), 24.0),
    (10.0, 190.0, 4.0, -3.4, (0.0, 1.5, 2.2), 24.0),
]
ANIM_EXPOSURE = (-0.15, 0.45)       # stops: camera over the water, under it
ANIM_UW_LIFT = (1.8, 1.6)   # stops and s: just under the surface the camera looks level into deep water and the frame goes
                            # near black; the exposure is lifted by this much there and eases off over this long as it tilts up
ANIM_CROSS_EASE = 0.5       # s over which the exposure, the under-water grade and the shafts change as the camera goes through
ANIM_UW_GAIN = (0.90, 1.60, 1.35)   # the under-water part of the shot multiplied by this (linear): from the near-surface navy
                            # towards the clean deep blue-green of `under` (which itself never gets it)
ANIM_LET_GO_BLEND = 0.6     # s from holding the stem to arms open, looking up (every bone blended)
ANIM_CLEAR_PATH = 1.5       # m: leaves / stems this close to the camera's path anywhere are hidden for the whole shot
ANIM_CLEAR_LOS = 0.5        # m: ... and those this close to the line from the camera to her ...
ANIM_CLEAR_LOS_LEN = 3.0    # ... within this many metres of the camera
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
ap.add_argument("--anim", default="", help="the descent as one shot: 'check' (six stills at 0,2,..10 s, try_anim_<k>.png, and a "
                                           "close look at her hands) or a frame range 'a-b' into <out>/descent_frames/")
ap.add_argument("--encode", default="", help="no scene: put <out>/descent_frames/*.png together into this mp4 (H.264)")
ap.add_argument("--probe", default="", help="x,y;x,y... screen points (0..1, from the top left): print what each camera sees there")
ap.add_argument("--prefix", default="", help="put before each picture's name (e.g. try_ for trial renders, one file per camera)")
ap.add_argument("--stream", action="store_true", help="the stream over the water as it is elsewhere (no gap, crew in the boat, "
                                                      "the over-water sun and air): the STREAM numbers, before any --set")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
if args.stream:
    for _k, _v in STREAM.items():
        globals()[_k] = _v
    print(f"[underwater] --stream: {', '.join(f'{k}={v!r}' for k, v in STREAM.items())}")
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

if args.encode:
    # the frames into an mp4 with Blender's own FFmpeg (the sequencer), and nothing else
    _fd = os.path.join(OUT, "descent_frames")
    _files = sorted(f for f in os.listdir(_fd) if f.startswith("frame_") and f.endswith(".png"))
    _sc = bpy.context.scene
    _ed = _sc.sequence_editor_create()
    _coll = _ed.strips if hasattr(_ed, "strips") else _ed.sequences     # (an empty collection is falsy: no `or` here)
    _st = _coll.new_image(name="descent", filepath=os.path.join(_fd, _files[0]), channel=1, frame_start=1)
    for _f in _files[1:]:
        _st.elements.append(_f)
    _sc.frame_start, _sc.frame_end = 1, len(_files)
    _r = _sc.render
    _r.fps = ANIM_FPS
    _r.resolution_x, _r.resolution_y, _r.resolution_percentage = 960, 540, 100
    if hasattr(_r.image_settings, "media_type"):                  # (Blender 5: video is its own media type)
        _r.image_settings.media_type = "VIDEO"
    _r.image_settings.file_format = "FFMPEG"
    _r.ffmpeg.format = "MPEG4"
    _r.ffmpeg.codec = "H264"
    _r.ffmpeg.constant_rate_factor = "HIGH"
    _r.use_sequencer = True
    _r.use_compositing = False
    _sc.view_settings.view_transform = "Standard"
    _r.filepath = os.path.abspath(args.encode)
    bpy.ops.render.render(animation=True)
    print(f"[underwater] encoded {len(_files)} frames at {ANIM_FPS} fps into {_r.filepath}")
    sys.exit(0)

# ---------------------------------------------------------------- 1. the stream, as scene_layers.py builds it
LAYERS = os.path.join(HERE, "scene_layers.py")
_argv = sys.argv
# (with the painted stand-ins off scene_layers.py writes no file of its own: no sun map, no dark map, no reflection)
sys.argv = [_argv[0], "--", "--out", os.path.join(OUT, "_layers"), "--shots", "none", "--size", str(args.res),
            "--id-pass", "--debug-albedo"]
for _s in UW_LAYERS_SET + [f"BANK_ROLL={BANK_ROLL}"] + list(LAYERS_SET):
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
    if ob and not (STREAM_LIFE and nm in ("water_rings", "ripples", "goldfish", "fish")):
        ob.hide_render = True
        ob.hide_viewport = True
    elif ob:
        ob.hide_render = False              # (scene_layers.py's own --id-pass run has hidden them)
if SHOW_FLOATS and bpy.data.objects.get("on_the_water"):
    bpy.data.objects["on_the_water"].hide_render = False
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
    if _r and not (BOAT_CREW and _nm == "lulu"):                 # (the dog: cut by Roma 2026-11-22, DECISIONS_LOG 70)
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
             Vector((BX, BOAT_Y - 5.0, -1.0))]                  # (the old swim camera's spot: kept, so nothing else moves)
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

# ---------------------------------------------------------------- 4b. real fish in the water (FISH3D)
# (Roma, 2026-11-22, of the flat goldfish lying on the water: "完全都不是真正的在水中渲染出来的感觉，完全是扁平的，你可以使用
# tripo去生成", with Docs/art/reference/target_river_goldfish_style.png.) Generated goldfish (Tripo, from the concept pictures in
# 01_source/generated/assets/fish_goldfish), instanced UNDER the surface at different depths, in schools: one school is one
# kind and one size, along one bending line. They take the water's colour by distance and depth like everything else in it.
if FISH3D:
    for _nm in ("goldfish", "fish"):                     # (scene_layers.py's flat ones go)
        _o = bpy.data.objects.get(_nm)
        if _o:
            _o.hide_render = True
    _shore_dist = L["shore_dist"]
    _models = []
    for _i, _p in enumerate(FISH3D_MODELS):
        _path = os.path.abspath(os.path.join(os.path.dirname(os.path.abspath(__file__)), "..", "..", "..", "..", "..", _p))
        _before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=_path)
        _new = [o for o in bpy.data.objects if o not in _before]
        _mesh = next(o for o in _new if o.type == "MESH")
        for _sl in _mesh.material_slots:
            if _sl.material:
                _sl.material.name = f"fish3d_{_i}"
        # which way its head points, from its shape: the long axis (of x, y), and on it the end nearer the thickest slice
        # (a goldfish's body sits in its front half; the tail is long and thin). Guessing this by eye went wrong twice.
        import numpy as np
        _co = np.empty(len(_mesh.data.vertices) * 3)
        _mesh.data.vertices.foreach_get("co", _co)
        _co = _co.reshape(-1, 3)
        _ext = _co.max(axis=0) - _co.min(axis=0)
        _la = 0 if _ext[0] > _ext[1] else 1                              # long axis
        _ta = 1 - _la                                                    # across it
        _t = (_co[:, _la] - _co[:, _la].min()) / max(1e-6, _ext[_la])
        _thick = [np.ptp(_co[(_t >= k / 12) & (_t < (k + 1) / 12), _ta]) if ((_t >= k / 12) & (_t < (k + 1) / 12)).any() else 0.0
                  for k in range(12)]
        _kmax = int(np.argmax(_thick))
        _sign = -1.0 if _kmax < 6 else 1.0                               # head towards the low or the high end of the axis
        _head = math.atan2(_sign if _la == 1 else 0.0, _sign if _la == 0 else 0.0)   # the head's direction, as an angle from +x
        print(f"[underwater] fish model {_i}: {_ext[0]:.2f} x {_ext[1]:.2f} x {_ext[2]:.2f} (data), long axis {'xy'[_la]}, "
              f"thickest at slice {_kmax}/12, head towards {'-' if _sign < 0 else '+'}{'xy'[_la]}; thickness "
              + " ".join(f"{v:.2f}" for v in _thick))
        _models.append((_mesh.data, _head))
        for o in _new:
            o.hide_render = True
            o.hide_viewport = True
    _fr = random.Random(FISH3D_SEED)
    _y0, _y1 = L.get("Y0", -10.0), L.get("Y1", 80.0)
    _spots = [(centre_x(y) + dx, y, math.radians(h), n) for dx, y, h, n in FISH3D_HERO]
    for _ in range(FISH3D_SCHOOLS):
        y = _fr.uniform(_y0 + 4.0, _y1 - 4.0)
        _spots.append((centre_x(y) + _fr.uniform(-1.6, 1.6), y, _fr.uniform(0, math.tau), _fr.randint(*FISH3D_COUNT)))
    _n3 = 0
    for sx, sy, hd, cnt in _spots:
        me, head_at = _models[_fr.randrange(len(_models))]
        base = _fr.uniform(*FISH3D_LEN)
        kk = math.radians(_fr.uniform(-1.0, 1.0) * FISH3D_CURVE)
        dv, sv = Vector((math.cos(hd), math.sin(hd), 0.0)), Vector((-math.sin(hd), math.cos(hd), 0.0))
        zmid = -FISH3D_DEPTH * _fr.uniform(0.7, 1.3)
        got, tries = [], 0
        while len(got) < cnt and tries < cnt * 14:
            tries += 1
            u = _fr.triangular(-1.0, 1.0, 0.25)
            v = max(-1.0, min(1.0, _fr.gauss(0.0, 0.45))) * (1.0 - 0.6 * abs(u))
            hu = hd + kk * u
            du = Vector((math.cos(hu), math.sin(hu), 0.0))
            c = Vector((sx, sy, 0.0)) + dv * (u * FISH3D_SPREAD[0]) + sv * (0.5 * kk * u * u * FISH3D_SPREAD[0]) \
                + Vector((-du.y, du.x, 0.0)) * (v * FISH3D_SPREAD[1])
            if _shore_dist(c.x, c.y) > -0.45:
                continue
            ln = base * _fr.uniform(0.88, 1.12)
            c.z = max(bed_z(c.x, c.y) + ln * 0.5, min(-ln * 0.45, zmid + _fr.gauss(0.0, FISH3D_SPREAD[2])))
            if any((c - p).length < (ln + l2) * 0.5 for p, l2 in got):
                continue
            ob = bpy.data.objects.new(f"fish3d_{_n3:03d}", me)
            scene.collection.objects.link(ob)
            ob.scale = (ln, ln, ln)                       # (the generated model is 1 m long)
            # its head (found above) turned to the school's line where this fish is, a little off it
            ob.rotation_euler = (math.radians(_fr.uniform(-FISH3D_PITCH, FISH3D_PITCH)), math.radians(_fr.uniform(-8, 8)),
                                 hu + math.radians(_fr.uniform(-FISH3D_TURN, FISH3D_TURN)) - head_at + math.radians(FISH3D_FACE))
            ob.location = c
            got.append((c, ln))
            _n3 += 1
    print(f"[underwater] real fish: {_n3} in {len(_spots)} schools")

# ---------------------------------------------------------------- 5. every material: real light (cycles_kit)
K.convert_all(globals())
K.world()
K.sun()
K.render_settings(args.res)

# ---------------------------------------------------------------- 5b. the swim camera's own Lulu, flower and clear line
BOAT_C = Vector((BX, BOAT_Y, -0.1))
SW_L = Vector((LP.x + (BOAT_C.x - LP.x) * SWIM_ALONG, LP.y + (BOAT_C.y - LP.y) * SWIM_ALONG, -SWIM_LULU_DEPTH))  # her middle
_h = Vector((BOAT_C.x - SW_L.x, BOAT_C.y - SW_L.y, 0.0)).normalized()    # her -> the boat, along the ground (the way she faces)
_side = Vector((_h.y, -_h.x, 0.0))                               # to her right
_cr = math.radians(SWIM_CAM_ROUND)
_back = -_h * math.cos(_cr) + _side * math.sin(_cr)
SW_C = SW_L + _back * SWIM_CAM_BACK - Vector((0, 0, SWIM_CAM_DOWN))
SW_T = SW_L + _side * SWIM_LOOK[0] + _h * SWIM_LOOK[1] + Vector((0, 0, SWIM_LOOK[2]))
SW_F = SW_L + _side * SWIM_FLOWER_OFF[0] + _h * SWIM_FLOWER_OFF[1] + Vector((0, 0, SWIM_FLOWER_OFF[2]))


def _elev_az(frm, to):
    d = to - frm
    return math.degrees(math.atan2(d.z, math.hypot(d.x, d.y))), math.degrees(math.atan2(d.x, d.y))


_el_b, _az_b = _elev_az(SW_C, BOAT_C)
_el_l, _ = _elev_az(SW_C, SW_L)
_el_t, _ = _elev_az(SW_C, SW_T)
print(f"[underwater] swim: Lulu ({SW_L.x:.2f}, {SW_L.y:.2f}, {SW_L.z:.2f}), camera ({SW_C.x:.2f}, {SW_C.y:.2f}, {SW_C.z:.2f}), "
      f"boat seen {_el_b:.0f} deg up, Lulu {_el_l:.0f} deg, looking {_el_t:.0f} deg up, {(BOAT_C - SW_L).length:.1f} m from her "
      f"to the boat, flower ({SW_F.x:.2f}, {SW_F.y:.2f}, {SW_F.z:.2f})")


def split_near(ob, segs, radius):
    """Moves the islands (whole stems, leaves, fish) of `ob` that come within `radius` of any segment into a new object, which
    is hidden for the swim camera only. Returns it (or None)."""
    import numpy as np
    me = ob.data
    if not me.polygons:
        return None
    cen = np.empty(len(me.polygons) * 3, dtype=np.float64)
    me.polygons.foreach_get("center", cen)
    cen = cen.reshape(-1, 3)
    mw = np.array(ob.matrix_world)
    cen = cen @ mw[:3, :3].T + mw[:3, 3]
    near = np.zeros(len(cen), dtype=bool)
    for a, b in segs:
        a_, b_ = np.array(a), np.array(b)
        ab = b_ - a_
        t = np.clip(((cen - a_) @ ab) / max(ab @ ab, 1e-9), 0.0, 1.0)
        near |= np.linalg.norm(cen - (a_ + t[:, None] * ab), axis=1) < radius
    if not near.any():
        return None
    bm = bmesh.new()
    bm.from_mesh(me)
    bm.faces.ensure_lookup_table()
    take, stack = set(), [bm.faces[i] for i in np.nonzero(near)[0]]
    while stack:
        f = stack.pop()
        if f.index in take:
            continue
        take.add(f.index)
        for e in f.edges:
            for g_ in e.link_faces:
                if g_.index not in take:
                    stack.append(g_)
    bm2 = bm.copy()
    bm2.faces.ensure_lookup_table()
    bmesh.ops.delete(bm2, geom=[f for f in bm2.faces if f.index not in take], context="FACES")
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.index in take], context="FACES")
    bm.to_mesh(me)
    bm.free()
    me2 = bpy.data.meshes.new(ob.name + "_swimblock")
    bm2.to_mesh(me2)
    bm2.free()
    for m in me.materials:
        me2.materials.append(m)
    ob2 = bpy.data.objects.new(ob.name + "_swimblock", me2)
    scene.collection.objects.link(ob2)
    ob2.matrix_world = ob.matrix_world.copy()
    return ob2


# (and the line on past her, so nothing clutters the water right behind her silhouette)
_segs = [(SW_C, SW_L), (SW_L, BOAT_C), (SW_C, BOAT_C), (SW_C, SW_F),
         (SW_L, SW_L + (SW_L - SW_C).normalized() * SWIM_CLEAR_BEHIND)]
SWIM_BLOCK = []
for _o in list(scene.objects):
    if _o.type == "MESH" and not _o.hide_render and (_o.name.startswith(("stems", "pads", "leaves_", "details", "uw_fish"))):
        for _sg, _rad in ((_segs, SWIM_CLEAR), ([(SW_C, SW_C + Vector((0, 0, 0.01)))], SWIM_CLEAR_CAM)):
            _b = split_near(_o, _sg, _rad)
            if _b:
                SWIM_BLOCK.append(_b)
print(f"[underwater] swim: hidden for its camera: {', '.join(o.name for o in SWIM_BLOCK) or 'nothing'}")
# seen from under and behind against the bright surface she is a black lump: a narrow soft light from beside the camera (the
# light the pale bed throws back up) gives her back its colour and form. On for the swim camera only.
_fl = bpy.data.lights.new("swim_fill", "SPOT")
_fl.energy = SWIM_FILL
_fl.color = SWIM_FILL_TINT
_fl.spot_size = math.radians(SWIM_FILL_CONE)
_fl.spot_blend = 0.8
_fl.shadow_soft_size = 0.6
SWIM_FILL_OB = bpy.data.objects.new("swim_fill", _fl)
scene.collection.objects.link(SWIM_FILL_OB)
_fp = SW_C + (SW_L - SW_C).cross(Vector((0, 0, 1))).normalized() * SWIM_FILL_SIDE
SWIM_FILL_OB.location = _fp
SWIM_FILL_OB.rotation_euler = (SW_L - _fp).to_track_quat("-Z", "Y").to_euler()
SWIM_FILL_OB.hide_render = True
# (their own location / rotation / scale, not matrix_world: that is only brought up to date by a depsgraph update, and was
# stale here, which put Lulu in the wrong place in `under` once the cameras began moving him)
_lulu_home = (lulu.location.copy(), lulu.rotation_euler.copy(), lulu.scale.copy())
_flower_home = (flower.location.copy(), flower.rotation_euler.copy(), flower.scale.copy())


def _restore(ob, home):
    ob.location, ob.rotation_euler, ob.scale = home[0].copy(), home[1].copy(), home[2].copy()


_flower_stem = next((c for c in flower.children), None)
DESC_E = Vector((LP.x, LP.y, 0.0))      # where he goes into the water: straight over where he hangs in the under picture


def put_desc(shot):
    """The descent: Lulu (holding the flower over his head, or just let go of it), the sky, the rings, the shafts."""
    d = DESC[shot]
    mid = DESC_E + Vector(d["lulu"])                                         # his middle
    lulu.rotation_euler = (-math.radians(d["lean"]), 0.0, math.pi + math.radians(d["turn"]))
    bpy.context.view_layer.update()
    up = (lulu.matrix_world.to_3x3() @ Vector((0, 0, 1))).normalized()
    lulu.location = mid - up * 0.55 - Vector((0, 0, lulu.get("foot", 0.0)))
    bpy.context.view_layer.update()
    if d["flower"] is None:
        grip = life.pose_hold(lulu, chest_fwd=DESC_GRIP_FWD, legs_bend=DESC_LEGS_BEND, head_up=d["head_up"])
        if grip is None:
            grip = mid + up * 0.15
        s = DESC_FLOWER_HEAD / FLOWER_HEAD
        flower.scale = (s, s, s)
        sway = math.radians(d["sway"])
        f_up = Vector((math.sin(sway), 0.0, math.cos(sway)))
        flower.rotation_euler = f_up.to_track_quat("Z", "Y").to_euler()
        flower.location = grip + f_up * DESC_STEM
        if _flower_stem:
            _flower_stem.scale = (1.0, 1.0, DESC_STEM / (FLOWER_STEM * s))
    else:
        life.pose_reset(lulu)
        life.pose_lulu(lulu, arms=DESC_LET_GO_ARMS, head=d["head_up"])
        flower.scale = (1.0, 1.0, 1.0)
        if _flower_stem:
            _flower_stem.scale = (1.0, 1.0, 1.0)
        flower.location = DESC_E + Vector(d["flower"])
        tip = Vector(d["flower_tip"]).normalized()
        flower.rotation_euler = tip.to_track_quat("Z", "Y").to_euler()
    above = d["above"]
    _set_wind(DESC_FLOWER_WIND if d["flower"] is None else 0.0)
    K.set_scatter(DESC_WATER_SCATTER if above else 0.0)
    K.set_sky(above, DESC_SKY_TOP, DESC_SKY_HORIZON, DESC_SKY_LIGHT, DESC_SKY_SEEN)
    K.set_rings(DESC_E.x, DESC_E.y, d["rings"])
    if "beams_add" in K.POST:
        K.POST["beams_add"].inputs[0].default_value = d["beams"]
    scene.view_settings.exposure = d["exposure"]
    look_at(mid + Vector(d["cam"]), mid + Vector(d["look"]), d["lens"])


def _set_wind(v):
    kb = flower.data.shape_keys.key_blocks.get("wind") if flower.data.shape_keys else None
    if kb:
        kb.value = v


def look_at(pos, target, lens):
    co.location = pos
    co.rotation_euler = (Vector(target) - Vector(pos)).to_track_quat("-Z", "Y").to_euler()
    cam.lens = lens
    cam.sensor_width = 36.0
    cam.sensor_fit = "HORIZONTAL"


def put_lulu(shot):
    """Lulu, the flower and the hidden islands as this camera wants them."""
    swim = shot == "swim"
    for o in SWIM_BLOCK:
        o.hide_render = swim
    SWIM_FILL_OB.hide_render = not swim or SWIM_FILL <= 0
    if "grade" in K.POST:
        K.POST["grade"].inputs[0].default_value = SWIM_GRADE if swim else 0.0
    if shot in DESC:
        put_desc(shot)
        return
    if shot in ("boat", "low", "side", "close", "fish"):
        # over the water: the sky, the matte water and exposure of the descent's over-water part; the swimmer out of sight
        lulu.location = Vector((BX, BOAT_Y, -60.0))
        flower.location = Vector((BX, BOAT_Y, -60.0))
        _set_wind(0.0)
        K.set_scatter(DESC_WATER_SCATTER)
        K.set_sky(True, DESC_SKY_TOP, DESC_SKY_HORIZON, DESC_SKY_LIGHT, DESC_SKY_SEEN)
        K.set_rings(0.0, 0.0, 0.0)
        if "beams_add" in K.POST:
            K.POST["beams_add"].inputs[0].default_value = 0.0
        scene.view_settings.exposure = BOATCAM_EXPOSURE
        return
    # (every other camera: the defaults, whatever ran before)
    K.set_sky(False)
    K.set_rings(0.0, 0.0, 0.0)
    K.set_scatter(0.0)
    _set_wind(0.0)
    if "beams_add" in K.POST:
        K.POST["beams_add"].inputs[0].default_value = BEAMS_ADD
    scene.view_settings.exposure = EXPOSURE
    flower.scale = (1.0, 1.0, 1.0)
    if _flower_stem:
        _flower_stem.scale = (1.0, 1.0, 1.0)
    if not swim:
        _restore(lulu, _lulu_home)
        _restore(flower, _flower_home)
        bpy.context.view_layer.update()
        life.pose_reset(lulu)
        life.pose_lulu(lulu)
        return
    scene.view_settings.exposure = SWIM_EXPOSURE
    life.pose_reset(lulu)
    # facing the boat, leaning towards it; his middle at SW_L
    face = math.atan2(_h.x, -_h.y)                                # (the model faces -y before it is turned)
    lulu.rotation_euler = (math.radians(SWIM_LULU_LEAN), 0.0, face)
    bpy.context.view_layer.update()
    up = lulu.matrix_world.to_3x3() @ Vector((0, 0, 1))
    foot = lulu.get("foot", 0.0)
    lulu.location = SW_L - up.normalized() * 0.55 - Vector((0, 0, foot))
    life.pose_lulu(lulu, arms=SWIM_ARMS, head=SWIM_HEAD_UP)
    flower.location = SW_F
    # tipped over SWIM_FLOWER_TILT (sinking), and turned part of the way to show the camera its lit-through face
    tl = math.radians(SWIM_FLOWER_TILT)
    own = (Vector((0, 0, 1)) * math.cos(tl) + _side * math.sin(tl)).normalized()
    away = (SW_F - SW_C).normalized()
    flower.rotation_euler = own.lerp(away, 0.5).normalized().to_track_quat("Z", "Y").to_euler()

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
    "swim": lambda: look_at(SW_C, SW_T, SWIM_LENS),
    "boat": lambda: look_at(Vector((centre_x(BOAT_Y + BOATCAM_POS[1]) + BOATCAM_POS[0], BOAT_Y + BOATCAM_POS[1], BOATCAM_POS[2])),
                            Vector((centre_x(BOAT_Y + BOATCAM_LOOK[1]) + BOATCAM_LOOK[0], BOAT_Y + BOATCAM_LOOK[1],
                                    BOATCAM_LOOK[2])), BOATCAM_LENS),
    # close over the water beside the boat, looking down at the school there (the fish as they are in the water)
    "fish": lambda: look_at(Vector((centre_x(BOAT_Y - 3.9) + 1.0, BOAT_Y - 3.9, 0.8)),
                            Vector((centre_x(BOAT_Y - 2.1) + 1.3, BOAT_Y - 2.1, -0.15)), 35.0),
    # scene_layers.py's other three cameras, as they are there (further up the stream, past the pool)
    "low": lambda: look_at(Vector((centre_x(30), 30.0, 0.9)), Vector((centre_x(43), 43.0, 2.2)), BOATCAM_LENS),
    "side": lambda: look_at(Vector((centre_x(40), 40.0, 1.6)), Vector((centre_x(46) + 9.0, 47.0, 1.9)), BOATCAM_LENS),
    "close": lambda: look_at(Vector((centre_x(62), 62.0, 1.2)), Vector((centre_x(65) - 7.0, 66.0, 1.6)), BOATCAM_LENS),
}
for _k in DESC:
    SHOTS[_k] = lambda: None                                     # (put_desc places the camera)
wanted = [s.strip() for s in args.shots.split(",") if s.strip()]
for name in wanted:
    if name not in SHOTS:
        print("[underwater] no camera called", name)
        continue
    SHOTS[name]()
    put_lulu(name)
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

# ---------------------------------------------------------------- 7. the descent as one shot (--anim)
def _speed_profile():
    """Her height over the water at any time: a hover easing into a steady fall, slowing hard once her feet are in, sinking
    more and more slowly. The two speeds are solved so she touches at ANIM_TOUCH and ends at ANIM_END."""
    dt = 1.0 / 240.0
    feet = 0.55                                                   # (her middle when her feet touch)

    def run(v_air, v_water, upto):
        h, t, out = ANIM_TOP, 0.0, [(0.0, ANIM_TOP)]
        while t < upto - 1e-9:
            if t < ANIM_TOUCH:
                v = v_air * min(1.0, (t / ANIM_EASE_IN) if ANIM_EASE_IN > 0 else 1.0) ** 0.5
            else:
                v = v_water + (v_air - v_water) * math.exp(-(t - ANIM_TOUCH) / max(0.05, ANIM_WATER_SLOW))
                v *= 1.0 - ANIM_END_SLOW * smooth(ANIM_SECONDS - 1.5, ANIM_SECONDS, t)
            h -= v * dt
            t += dt
            out.append((t, h))
        return out

    lo, hi = 0.05, 5.0
    for _ in range(40):                                           # air speed: touch the water at ANIM_TOUCH
        mid = (lo + hi) * 0.5
        lo, hi = (mid, hi) if run(mid, 0.3, ANIM_TOUCH)[-1][1] > feet else (lo, mid)
    v_air = (lo + hi) * 0.5
    lo, hi = 0.01, 3.0
    for _ in range(40):                                           # water speed: end at ANIM_END
        mid = (lo + hi) * 0.5
        lo, hi = (mid, hi) if run(v_air, mid, ANIM_SECONDS)[-1][1] > ANIM_END else (lo, mid)
    table = run(v_air, (lo + hi) * 0.5, ANIM_SECONDS + 0.5)
    print(f"[underwater] anim: falling {v_air:.2f} m/s, sinking {(lo + hi) * 0.5:.2f} m/s")
    return table


def _hermite_path(keys, t):
    """Smooth through the keys (time-aware tangents, zero at both ends: eased in and out)."""
    ts = [k[0] for k in keys]
    if t <= ts[0]:
        return keys[0][1:]
    if t >= ts[-1]:
        return keys[-1][1:]
    i = max(j for j in range(len(ts) - 1) if ts[j] <= t)
    t0, t1 = ts[i], ts[i + 1]
    u = (t - t0) / (t1 - t0)

    def flat(k):
        return [k[1], k[2], k[3], k[4][0], k[4][1], k[4][2], k[5]]

    P = [flat(k) for k in keys]

    def tang(j):
        if j == 0 or j == len(keys) - 1:
            return [0.0] * 7
        return [(P[j + 1][c] - P[j - 1][c]) / (ts[j + 1] - ts[j - 1]) for c in range(7)]

    m0, m1 = tang(i), tang(i + 1)
    h00, h10, h01, h11 = 2 * u ** 3 - 3 * u ** 2 + 1, u ** 3 - 2 * u ** 2 + u, -2 * u ** 3 + 3 * u ** 2, u ** 3 - u ** 2
    v = [h00 * P[i][c] + h10 * (t1 - t0) * m0[c] + h01 * P[i + 1][c] + h11 * (t1 - t0) * m1[c] for c in range(7)]
    return v[0], v[1], v[2], (v[3], v[4], v[5]), v[6]


def _pose_basis():
    rig = next((o for o in [lulu] + list(lulu.children_recursive) if o.type == "ARMATURE"), None)
    return {} if rig is None else {pb.name: pb.matrix_basis.copy() for pb in rig.pose.bones}


def _pose_blend(a, b, w):
    rig = next((o for o in [lulu] + list(lulu.children_recursive) if o.type == "ARMATURE"), None)
    if rig is None:
        return
    for pb in rig.pose.bones:
        if pb.name in a and pb.name in b:
            la, ra, sa = a[pb.name].decompose()
            lb, rb, sb = b[pb.name].decompose()
            pb.matrix_basis = Matrix.LocRotScale(la.lerp(lb, w), ra.slerp(rb, w), sa.lerp(sb, w))
    bpy.context.view_layer.update()


def anim_where(t, table):
    """Her middle and the camera (position, the point it looks at, lens) at time t, without moving anything."""
    h = min(table, key=lambda p: abs(p[0] - t))[1]
    above_k = smooth(0.2, 0.8, h)
    sway = ANIM_SWAY[0] * math.sin(math.tau * t / ANIM_SWAY[1])
    bob = ANIM_BOB[0] * math.sin(math.tau * t / ANIM_BOB[1]) * above_k
    mid = DESC_E + Vector((sway, 0.0, h + bob))
    az, rad, cz, look, lens = _hermite_path(ANIM_CAM, t)
    a = math.radians(az + ANIM_TURN)
    pos = Vector((mid.x + math.sin(a) * rad, mid.y + math.cos(a) * rad, cz))
    return mid, pos, mid + Vector(look), lens


def anim_clear(table):
    """Hides, for the whole shot (not frame by frame, which would flicker), the leaves and stems that would smear over the
    lens: any within ANIM_CLEAR_PATH of the camera's path, and any within ANIM_CLEAR_LOS of the line from the camera to her
    in its first ANIM_CLEAR_LOS_LEN metres, at any frame. Whole islands (a leaf, a stem) go. Only this run, only the shot."""
    n = int(ANIM_SECONDS * ANIM_FPS * 2)
    path, los = [], []
    for k in range(n + 1):
        t = ANIM_SECONDS * k / n
        mid, pos, _, _ = anim_where(t, table)
        path.append(pos)
        d = mid + Vector((0, 0, 0.2)) - pos
        los.append((pos, pos + d.normalized() * min(d.length, ANIM_CLEAR_LOS_LEN)))
    segs_path = list(zip(path, path[1:]))
    hidden = []
    for o in list(scene.objects):
        if o.type == "MESH" and not o.hide_render and o.name.startswith(("stems", "pads", "leaves_", "details")):
            for segs, r in ((segs_path, ANIM_CLEAR_PATH), (los, ANIM_CLEAR_LOS)):
                b = split_near(o, segs, r)
                if b:
                    b.name = o.name + "_animhide"
                    b.hide_render = True
                    hidden.append(b)
    n_isl = 0
    for b in hidden:
        bm = bmesh.new()
        bm.from_mesh(b.data)
        seen = set()
        for f0 in bm.faces:
            if f0 in seen:
                continue
            n_isl += 1
            stack = [f0]
            seen.add(f0)
            while stack:
                f = stack.pop()
                for e in f.edges:
                    for g_ in e.link_faces:
                        if g_ not in seen:
                            seen.add(g_)
                            stack.append(g_)
        bm.free()
    print(f"[underwater] anim: hidden for the shot: {n_isl} leaves / stems ({', '.join(sorted(set(b.name for b in hidden)))})")
    # when the camera goes through the water (for the eased change of exposure and grade)
    t_x = next((ANIM_SECONDS * k / n for k in range(n) if path[k].z > 0.0 >= path[k + 1].z), ANIM_SECONDS)
    return t_x


def put_anim(t, table):
    """Everything at time t (seconds) of the descent."""
    # her height (looked up in the profile), drift and float
    h = min(table, key=lambda p: abs(p[0] - t))[1]
    above_k = smooth(0.2, 0.8, h)
    sway = ANIM_SWAY[0] * math.sin(math.tau * t / ANIM_SWAY[1])
    bob = ANIM_BOB[0] * math.sin(math.tau * t / ANIM_BOB[1]) * above_k
    mid = DESC_E + Vector((sway, 0.0, h + bob))
    # when her head goes under: she lets go of the flower
    t_rel = next((p[0] for p in table if p[1] + 0.55 < -0.02), ANIM_SECONDS + 1.0)
    holding = t < t_rel
    lulu.rotation_euler = (-math.radians(6.0 - 4.0 * math.sin(math.tau * t / ANIM_SWAY[1])), math.radians(3.0) * math.sin(
        math.tau * t / ANIM_SWAY[1] + 1.0), math.pi + math.radians(ANIM_TURN))
    bpy.context.view_layer.update()
    up = (lulu.matrix_world.to_3x3() @ Vector((0, 0, 1))).normalized()
    lulu.location = mid - up * 0.55 - Vector((0, 0, lulu.get("foot", 0.0)))
    bpy.context.view_layer.update()
    kb = flower.data.shape_keys.key_blocks.get("wind") if flower.data.shape_keys else None
    s = DESC_FLOWER_HEAD / FLOWER_HEAD
    if holding:
        grip = life.pose_hold(lulu, chest_fwd=DESC_GRIP_FWD, legs_bend=DESC_LEGS_BEND, head_up=10.0 + 10.0 * (1.0 - above_k))
        grip = grip if grip is not None else mid + up * 0.15
        tilt = math.radians(5.0) * math.sin(math.tau * t / 2.7)
        f_up = Vector((math.sin(tilt), 0.0, math.cos(tilt)))
        flower.scale = (s, s, s)
        flower.rotation_euler = f_up.to_track_quat("Z", "Y").to_euler()
        flower.location = grip + f_up * DESC_STEM
        if _flower_stem:
            _flower_stem.scale = (1.0, 1.0, DESC_STEM / (FLOWER_STEM * s))
        if kb:
            kb.value = DESC_FLOWER_WIND
    else:
        w = smooth(0.0, ANIM_LET_GO_BLEND, t - t_rel)
        if w < 1.0:
            # from holding the stem to arms open and looking up, over ANIM_LET_GO_BLEND s: each bone's own pose blended
            life.pose_hold(lulu, chest_fwd=DESC_GRIP_FWD, legs_bend=DESC_LEGS_BEND, head_up=20.0)
            pose_a = _pose_basis()
            life.pose_reset(lulu)
            life.pose_lulu(lulu, arms=DESC_LET_GO_ARMS, head=35.0)
            pose_b = _pose_basis()
            _pose_blend(pose_a, pose_b, w)
        else:
            life.pose_reset(lulu)
            life.pose_lulu(lulu, arms=DESC_LET_GO_ARMS, head=35.0)
        # where the flower was when she let go: it settles onto the water, rests, then sinks, tipping and drifting
        h_r = min(table, key=lambda p: abs(p[0] - t_rel))[1]
        p_rel = DESC_E + Vector((ANIM_SWAY[0] * math.sin(math.tau * t_rel / ANIM_SWAY[1]), 0.0, h_r + 0.15 + DESC_STEM))
        dtr = t - t_rel
        settle = smooth(0.0, 0.8, dtr)
        z = p_rel.z + (0.02 - p_rel.z) * settle
        sink_t = max(0.0, dtr - ANIM_FLOWER_REST)
        z -= ANIM_FLOWER_SINK * sink_t * smooth(0.0, 1.0, sink_t)
        drift = smooth(0.0, ANIM_SECONDS - t_rel, dtr)
        flower.location = Vector((p_rel.x + ANIM_FLOWER_DRIFT[0] * drift, p_rel.y + ANIM_FLOWER_DRIFT[1] * drift, z))
        tip = math.radians(ANIM_FLOWER_TILT) * smooth(0.0, ANIM_SECONDS - t_rel - ANIM_FLOWER_REST, sink_t)
        f_up = Vector((math.sin(tip), -0.4 * math.sin(tip), math.cos(tip))).normalized()
        flower.rotation_euler = f_up.to_track_quat("Z", "Y").to_euler()
        flower.scale = (s, s, s)
        if _flower_stem:
            _flower_stem.scale = (1.0, 1.0, DESC_STEM / (FLOWER_STEM * s))
        if kb:
            kb.value = DESC_FLOWER_WIND * (1.0 - smooth(0.0, 1.5, dtr))
    # the camera
    az, rad, cz, look, lens = _hermite_path(ANIM_CAM, t)
    a = math.radians(az + ANIM_TURN)
    pos = Vector((mid.x + math.sin(a) * rad, mid.y + math.cos(a) * rad, cz))
    look_at(pos, mid + Vector(look), lens)
    above = pos.z > 0.0
    K.set_sky(above, DESC_SKY_TOP, DESC_SKY_HORIZON, DESC_SKY_LIGHT, DESC_SKY_SEEN)
    K.set_scatter(DESC_WATER_SCATTER if above else 0.0)
    t_touch = next((p[0] for p in table if p[1] < 0.55), ANIM_SECONDS + 1.0)
    if t >= t_touch:
        dtt = t - t_touch
        K.set_rings(mid.x, mid.y, ANIM_RING_AMOUNT * math.exp(-dtt / max(0.1, ANIM_RING_FADE)), 0.3 + ANIM_RING_SPEED * dtt)
    else:
        K.set_rings(mid.x, mid.y, 0.0)
    # going through the water: exposure, the under-water grade and the shafts ease over ANIM_CROSS_EASE s round the moment
    # (the sky and the water's matte switch with the camera's side of the surface: they are what it physically sees)
    wx = smooth(ANIM_TX - ANIM_CROSS_EASE * 0.5, ANIM_TX + ANIM_CROSS_EASE * 0.5, t)
    if "beams_add" in K.POST:
        K.POST["beams_add"].inputs[0].default_value = 0.0 if above else DESC["desc4"]["beams"] * wx
    if "grade" in K.POST:
        K.POST["grade"].inputs[0].default_value = wx
    lift = ANIM_UW_LIFT[0] * wx * (1.0 - smooth(ANIM_TX + 0.3, ANIM_TX + ANIM_UW_LIFT[1], t))
    scene.view_settings.exposure = ANIM_EXPOSURE[0] + (ANIM_EXPOSURE[1] - ANIM_EXPOSURE[0]) * wx + lift
    K.beams_centre(co)
    return h, holding, above


ANIM_TX = ANIM_SECONDS
if args.anim:
    table = _speed_profile()
    scene.cycles.samples = ANIM_SAMPLES
    for o in SWIM_BLOCK:
        o.hide_render = False
    ANIM_TX = anim_clear(table)
    print(f"[underwater] anim: the camera goes through the water at {ANIM_TX:.2f} s")
    if args.anim == "check":
        jobs = [(k * 2.0, os.path.join(OUT, f"try_anim_{k}.png")) for k in range(6)]
    elif args.anim.startswith("f"):
        # single frames: f35,65,85 -> try_anim_f35.png ...
        jobs = [(int(v) / ANIM_FPS, os.path.join(OUT, f"try_anim_f{int(v)}.png")) for v in args.anim[1:].split(",") if v.strip()]
    else:
        a_, b_ = (int(v) for v in args.anim.split("-"))
        fd = os.path.join(OUT, "descent_frames")
        os.makedirs(fd, exist_ok=True)
        jobs = [(f / ANIM_FPS, os.path.join(fd, f"frame_{f:04d}.png")) for f in range(a_, b_ + 1)]
    for t, path in jobs:
        h, holding, above = put_anim(min(t, ANIM_SECONDS - 1e-3), table)
        t1 = time.time()
        scene.render.filepath = path
        bpy.ops.render.render(write_still=True)
        print(f"[underwater] anim t={t:5.2f}s h={h:5.2f} {'holding' if holding else 'let go'} "
              f"{'above' if above else 'under'} -> {os.path.basename(path)} ({time.time() - t1:.0f} s)")
    if args.anim == "check":
        # a close look at her hands round the stem
        put_anim(4.0, table)
        bpy.context.view_layer.update()
        mid_ = lulu.matrix_world.translation + Vector((0, 0, 0.7))
        a = math.radians(45.0 + ANIM_TURN)
        look_at(mid_ + Vector((math.sin(a) * 1.4, math.cos(a) * 1.4, 0.1)), mid_ + Vector((0, 0, -0.05)), 50.0)
        scene.render.filepath = os.path.join(OUT, "try_anim_hand.png")
        bpy.ops.render.render(write_still=True)
        print("[underwater] anim: hands close-up written")

if args.blend:
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    print("[underwater] saved", args.blend)
print(f"[underwater] all done in {time.time() - T0:.0f} s")
