"""The ending's night lake: Roma's reference (Docs/art/reference/target_ending_night.png) rebuilt as it is, in Cycles.

Same camera, same shapes, same colours, nothing added: a deep ultramarine sky full of soft round stars (a warm orange
cluster at the upper left, cool white elsewhere) and a small new moon at the upper right; two gentle slopes (a near one
on the left, a far one rising to the right); a small pond in the hollow, black mirror on the left and a patch of broken
moonlight on the right; a low irregular mound of an island in the middle with one tiny warm light on it and two low arms
reaching towards the eye; a flagstone path set flush into the ground, in a shallow darker trough, from the bottom of the
frame to the island; fine moonlit specks on the ground facing the moon, bigger pale pebbles at the lower left.

2026-11-22, second stage: the night DESERT (TERRAIN_MODE "desert", the default). The approved lake frame is now the end
of a ~280 m walk down a winding open valley between smooth dunes (height function: desert_terrain.py, pure Python; the
lake is a true circle). The island, its lamp and arms, the path, its trough and the right bank are switched off
(BUILD_*); TERRAIN_MODE "pond" + LAKE settings off gives back the old single frame.

2026-11-22, third stage: the BIG lake (Roma: "make it very big, very grand"). LAKE_R 180 m; the route ends at the water's
edge; before it, the route climbs a 28 m ridge (the basin's rim, RIM_*) that hides the water until its crest (`crest`),
then walks down the long slope (`descent`) to the shore (`lake`, 9 m from the water). The moonlight on the water is a
path worked out from the view direction (PATH_*); the physical version (MOON_MIRROR) was tried and is off: see there.

Run (stills rendered one after another in one Blender; absolute paths):
    bash Tools/cli/blender.sh --python Tools/blender/ending/scene_night_lake.py -- \
        --out "<abs>/Logs/previews/ending" --shots start,mid1,mid2,crest,descent,lake,back [--prefix desert_] \
        [--res 960] [--samples 128] [--blend "<abs>/../blender_ending/night_desert.blend"] [--set NAME=VALUE ...]
  --out a folder: pictures <out>/<prefix><shot>.png; --out a .png: that file (one shot only).
  Also writes <out>/desert_terrain.json (terrain settings, dune list, route, camera positions); then
    python Tools/blender/ending/desert_maps.py "<out>/desert_terrain.json" "<out>"
  draws the top view (desert_map.png, desert_map_all.png) and the route profile (desert_profile.png), and
    python Tools/blender/ending/sheet.py "<out>/desert_sheet.jpg" <pictures...>
  makes a contact sheet.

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
import json
import math
import os
import random
import sys
import time

import bmesh
import bpy
from mathutils import Vector

# ================================================================ LOOK
# ---- switches: pieces of the old reference that Roma had taken out (False = not built at all; the code is kept)
BUILD_ISLAND = False        # the low mound in the middle of the pond
BUILD_LAMP = False          # the little warm light on it
BUILD_ARMS = False          # the two low arms reaching from the island towards the eye
BUILD_PATH = False          # the flagstone path (stones painted on the ground, its bed)
BUILD_TROUGH = False        # the darker shallow trough either side of the path (and the bed sitting lower)
BUILD_RIGHT_BANK = False    # the little raised step and slopes right of the path (RIGHT_*)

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
SKY_HORIZON = (0.044, 0.062, 0.310)   # at the horizon ("upper dark, lower a touch lighter"). (0.090, 0.115, 0.420)
                                      #   was tried for the painted fog; with the volume clouds the approved darker one
                                      #   is back: the moonlit cloud tops stand out more against it
SKY_LEFT = (0.026, 0.024, 0.200)      # what the left side goes towards (darker, more violet)
SKY_LEFT_AMOUNT = 0.85                # 0 = no left darkening, 1 = all the way to SKY_LEFT at the left edge
SKY_GLOW = (0.090, 0.110, 0.200)      # added low in the sky under the moon (the right side's paler horizon)
SKY_GLOW_SHARP = 14.0                 # how narrow that glow is sideways (higher = tighter round the moon's azimuth)
SKY_GLOW_HEIGHT = 0.12                # how high it reaches (sin of elevation)
SKY_LIGHT = 1.9                      # the sky's strength as light on the ground (not as seen): the ground's overall level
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
WARM_SIZE = (1.0, 5.0)      # warm star radius range, mrad (was 2.0..4.8: "all one size")
WARM_SIZE_POW = 3.0         # >1 = most warm stars small, a few big (was 1.6)
WARM_COLOUR = (1.0, 0.80, 0.58)       # warm orange
WARM_BRIGHT = 5.0           # warm star brightness
WARM_REPLACE = 0.85         # how much the cool stars give way inside the cluster (1 = none left)
# ---- STARS, uneven (2026-11-22, Roma: "the stars are too even and all one size", target_ending_stars.png). When
#   STAR_LAYERS is not empty it replaces the single cool layer above (STAR_SCALE..STAR_SIZE_POW); the warm cluster stays.
#   Each layer: (cell density, share of cells with a star where the sky is richest, radius lo mrad, radius hi mrad,
#   size power (>1 = most small), brightness, how much it keeps to the rich parts of the sky 0..1, share that is warm)
STAR_LAYERS = [(300.0, 0.60, 0.45, 0.85, 1.5, 1.5, 0.92, 0.00),    # dust: a great many, faint, almost only in the band
               (120.0, 0.45, 0.70, 1.50, 2.0, 2.8, 0.80, 0.10),    # small
               (48.0, 0.45, 1.30, 2.80, 2.2, 4.6, 0.55, 0.22),     # middle
               (15.0, 0.45, 2.60, 5.20, 1.8, 6.5, 0.15, 0.35)]     # a few big ones, anywhere
STAR_WARM_TINT = (1.0, 0.78, 0.55)    # the warm ones among them
STAR_BAND_AZ = -20.0        # deg, where the band of stars (the rich part of the sky) rises from the horizon
STAR_BAND_TILT = 24.0       # deg, how far it leans over (0 = straight up through the zenith)
STAR_BAND_WIDTH = 0.26     # its half width (sine of the angle off its middle line)
STAR_CLUMPS = 0.75          # 0..1, loose clouds of stars away from the band (0 = the band only)
STAR_CLUMP_SCALE = 2.6      # their size (higher = smaller, more of them)
# ---- the sky's colour varies (same request: "a little variation, a gradient"). All added to the sky above; 0 = off
SKY_BAND = (0.120, 0.075, 0.250)    # a faint violet light along the band of stars
SKY_BAND_CLOUD = 0.6                  # 0..1, how broken that light is (0 = an even stripe)
SKY_NEBULA = (0.130, 0.030, 0.100)  # faint wine-coloured patches here and there
SKY_NEBULA_SCALE = 1.7                # their size (higher = smaller)
SKY_LOW = (0.018, 0.060, 0.085)     # added towards the horizon all round (a little lighter and greener low down)
SKY_LOW_HEIGHT = 0.35                 # how high that reaches (sine of elevation)
SKY_ZENITH_DARK = 0.30                # 0..1, how much darker the sky goes straight up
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
MOON_LIGHT = 2.6           # the moonlight's strength (sun lamp from the moon's direction)
MOON_LIGHT_COLOUR = (0.60, 0.74, 1.0)
MOON_LIGHT_ANGLE = 14.0     # deg, the lamp's size: softer shadows
# fill: a weak low light from the side opposite the moon (the bright horizon behind the eye), so the dune faces turned
#   away from the moon go a deep pure blue instead of black. Flat ground barely gets it (low elevation). 0 = none.
FILL_LIGHT = 0.4
FILL_EL = 8.0               # deg above level
FILL_AZ = 202.0             # deg (MOON_AZ + 180 = straight opposite the moon)
FILL_COLOUR = (0.45, 0.52, 1.0)
FILL_SHADOW = False         # its own shadows (off: it only lifts the turned-away faces)
FILL_MOON_TRIM = 0.1        # taken off MOON_LIGHT while the fill is on (keeps the flat ground as bright as before)

# ---- ground colour
GROUND_Z = 0.25             # m, the level ground above the water
GROUND_COLOUR = (0.27, 0.29, 0.47)    # the ground's colour (as on screen)
GROUND_COLOUR2 = (0.19, 0.21, 0.38)  # its darker patches
GROUND_VARIATION = 0.6      # 0..1, how much the patches show
GROUND_PURPLE = 0.25        # 0..1, how far the colour leans to violet
GROUND_SHEEN = 0.2          # grazing brightening from the lights (soft)
GROUND_RIM = 0.6          # the thin pale line along the crests' silhouettes (0 = none)
GROUND_RIM_WIDTH = 0.08     # how thick that line is (share of the facing range; smaller = thinner)
GROUND_RIM_COLOUR = (0.45, 0.52, 1.0)
GROUND_RIM_NEAR = (8.0, 20.0)  # m from the camera (desert): no rim line nearer than the first, full by the second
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
# farther specks: a second, sparser layer on the slopes facing the moon only, from where the first fades out
SPARK2_SCALE = 6.0          # specks per metre
SPARK2_DENSITY = 0.4        # share of cells with a speck
SPARK2_SIZE = 0.2           # radius as a share of a cell
SPARK2_BRIGHT = 4.0         # brightness
SPARK2_RANGE = (14.0, 30.0, 220.0)   # m from the camera: fades in from the first to the second, gone by the third
# ---- SAND (2026-11-22, Roma: "the sand's texture", target_ending_sand.png). Desert mode only. Three things read in
#   that picture: wind ripples lying across the slopes, a fine grain, and the light glancing off the sand towards its
#   source (a soft sheen that breaks into glitter). The ripples and the grain are a bump (they catch the moonlight and
#   break the sheen); the sheen and the glitter are painted from the view and the moon's direction (camera rays only;
#   they do not know about cast shadows).
SAND_RIPPLE = 0.045         # m, height of the fine wind ripples (0 = none)
SAND_RIPPLE_LEN = 0.55      # m, crest to crest
SAND_RIPPLE_DIR = 70.0      # deg, the direction the ripples march in (they lie across it); 90 = along the route
SAND_RIPPLE_CONTOUR = 1.6   # how much they bend to follow the slopes' contours (0 = straight lines over everything)
SAND_RIPPLE_WAVY = (1.6, 7.0)   # (m of sideways wander, over m): how wavy the lines are
SAND_RIPPLE_FADE = (10.0, 45.0)  # m from the camera: full until the first, gone by the second (finer than a pixel beyond)
SAND_RIPPLE2 = 0.12         # m, height of the broad ripples that carry on into the distance (0 = none)
SAND_RIPPLE2_LEN = 2.6      # m, crest to crest
SAND_RIPPLE2_DIR = 58.0     # deg
SAND_RIPPLE2_WAVY = (5.0, 22.0)
SAND_RIPPLE2_FADE = (15.0, 40.0, 150.0, 380.0)   # m: in from the first to the second, out from the third to the fourth
SAND_RIPPLE_IRREG = 0.45    # 0..1, how irregular the lines are: they kink, run together, start and stop (0 = even)
SAND_RIPPLE_PATCH_SIZE = 45.0   # m, the size of the patches the ripples come and go in
SAND_RIPPLE_PATCH_CUT = (0.43, 0.53)  # where in the patch noise they begin / are full (higher = less ground rippled)
SAND_RIPPLE_SIDE = 0.0  # 0..1, how much they keep to the slopes facing the wind (0 = any ground; Roma 11-22:
                            #   "only on a part of the slopes")
SAND_RIPPLE_WIND = 250.0    # deg, the side the wind comes from (the slopes facing it carry the ripples)
SAND_RIPPLE_SIDE_CUT = (0.02, 0.12)   # how far a slope must lean to the wind: begins / full (sine of the lean)
SAND_RIPPLE_PATCH = 1.0  # 0..1, how much the ripples come and go in big patches (0 = everywhere alike)
SAND_GRAIN = 0.012          # m, height of the grain (0 = none)
SAND_GRAIN_SCALE = 60.0    # grains per metre
SAND_GRAIN_FADE = (3.0, 30.0)   # m from the camera: full until the first, gone by the second
SAND_SHINE = 0.35          # the soft sheen where the moonlight glances off the sand towards the camera (0 = none)
SAND_SHINE_POW = 40.0       # how tight that sheen is (higher = narrower)
SAND_SHINE_COLOUR = (0.42, 0.52, 1.0)
GLITTER = 0.8             # the glitter: grains that flash when they face the right way (0 = none; scales all layers)
# layers, near to far: (grains per metre, brightness, then m from the camera: in from, full by, full until, gone by)
GLITTER_LAYERS = [(70.0, 22.0, 0.0, 0.0, 8.0, 22.0),
                  (16.0, 16.0, 6.0, 16.0, 45.0, 110.0),
                  (3.5, 12.0, 40.0, 90.0, 260.0, 520.0)]
GLITTER_SIZE = 0.3          # grain radius as a share of a cell
GLITTER_SPREAD = 0.7        # how far the grains' facings scatter (more = glitter over a wider area, each grain rarer)
GLITTER_POW = 120.0         # how exactly a grain must face to flash (higher = fewer, sharper)
PEBBLE_SCALE = 2.5          # pebbles per metre (lower left)
PEBBLE_DENSITY = 0.30       # share of cells with a pebble
PEBBLE_SIZE = 0.2           # pebble radius as a share of a cell
PEBBLE_COLOUR = (0.36, 0.44, 0.78)
PEBBLE_BRIGHT = 0.6         # their own glow (on top of the lit pale colour)
PEBBLE_REGION = (-14.0, -0.6, 3.0, 9.5)   # x0, x1, y0, y1 where they lie (soft edges)

# ---- which ground: "desert" = the big night desert (below), "pond" = the old single-frame terrain (POND_*, DUNE_*,
#      RIDGE_*, the approved frame of 11-22 before the lake went round; kept to check against)
TERRAIN_MODE = "desert"

# ---- the desert (TERRAIN_MODE "desert"; height function in desert_terrain.py, pure Python). Metres; x sideways,
#      y towards the lake (the lake camera at x 0, y 0 looking along +y), z up, water at z 0.
#      height = GROUND_Z + DUNES_OVER + [ valley floor ... natural desert, blended by distance to the ROUTE ], with the
#      big lake's basin laid over it (LAKE / RIM below).
# ---- THE LAKE (2026-11-22, the big one). The route ends at the water's edge (its last point); the lake lies straight
#      ahead of the route's last leg. Its middle is worked out (printed, and in desert_terrain.json): LAKE_R further on.
LAKE_R = 220.0             # m, the lake's radius (a true circle; the water's edge is exactly here). Bigger = the lake
                            #   grows away from the route: the ridge, the walk and the cameras stay where they are
LAKE_OFFSET = -40.0         # m, the lake's middle moved sideways off the route's line (+ = right as you arrive)
LAKE_DEPTH = 1.0            # m, how far the floor goes under (only seen as the water's darkness)
SHORE_SLOPE = 0.035         # the sand's slope where it meets the water (m per m): gentle, but never flat (a clean edge)
# the basin's rim: a ring of dunes round the lake. The arrival side is the ridge the route climbs over (the lake is hidden
#   until its crest, then all of it lies below); round the far side it is higher, the big dunes "one beyond another".
RIM_H_NEAR = 34.0          # m above the water: the ridge's crest where the route crosses it (the `crest` camera);
                            #   the brink's rounding takes ~1.5 m off it
RIM_DIST_NEAR = 80.0        # m from the water's edge to that crest (the long slope walked down to the water)
RIM_H_FAR = 32.0            # m, the rim's height round the rest of the lake (the dunes on the far and side shores)
RIM_DIST_FAR = 150.0        # m from the water's edge to the far rim's crest (further = a longer far beach, a lower rim)
RIM_TURN = (25.0, 80.0)     # deg round the lake from the route: near values up to the first, far values from the second
RIM_H_VAR = 10.0            # m, the rim's height wanders by about this much round the lake (not near the route)
RIM_DIST_VAR = 35.0         # m, and its distance from the water by this much
RIM_VAR_SEED = 5            # seed of those wanderings
RIM_POW = 2.2               # the slope's shape from the water up: 1 = straight, 2+ = gentle at the water, steep near the
                            #   top (a dune's face: from the crest the slope falls away under your feet)
RIM_ROUND = 5.0             # m: how rounded the crest's brink is (0 = a sharp edge)
RIM_BACK = 70.0             # m: beyond the crest the basin gives way to the desert over this (the ridge's back, which
                            #   the route climbs; bigger = a longer, gentler climb)
BASIN_UNDULATE = 1.6        # m, soft swells on the basin's slopes (none at the water's edge: it stays a true circle)
# big dunes on and behind the rim (not in the `clear` deg either side of the route): count, height range m, long and short
#   half-axis ranges m, offset range m from the rim's crest (+ = further out), seed
RING_DUNES = {"count": 26, "height": (14.0, 36.0), "long": (70.0, 150.0), "short": (35.0, 70.0),
              "offset": (20.0, 280.0), "clear": 40.0, "seed": 4}
SHORE_REACH = 22.0          # m from the water's edge over which the ground darkens (wet, SHORE_DARK at the water)
TREND_AT = (1.0, 19.0)      # where the desert's broad lie is measured from (the small lake's place: keeps the walk as was)
TREND_DROP = 9.0            # m, how much higher the desert is far from TREND_AT than at it (the walk goes downhill)
TREND_BEHIND = -6.0         # m, beyond TREND_AT (away from the start) the land falls away by this much instead
TREND_R = 170.0             # m, the reach of that rise (gaussian; steepest ~0.7 x this from TREND_AT)
FBM_SEED = 3                # the soft swells: seed
FBM_SCALE = 120.0          # m, wavelength of the first octave (bigger = broader swells)
FBM_AMP = 4.5             # m, their height (about +-)
FBM_OCTAVES = 3             # octaves (2..3: no fine bumps)
FBM_GAIN = 0.42             # each octave's height as a share of the one before
FBM_LACUNARITY = 2.1        # each octave's frequency as a multiple of the one before
DUNE_SEED = 11              # the scattered dunes: seed
# rings of dunes by distance from the route: (count, (min, max) m from the route, height range m,
#   long half-axis range m, short half-axis range m). Near: low and soft; far: the big "one beyond another" ones.
DUNE_RINGS = [
    (45, (32.0, 140.0), (10.0, 22.0), (50.0, 110.0), (22.0, 45.0)),
    (40, (140.0, 450.0), (24.0, 48.0), (80.0, 180.0), (36.0, 75.0)),
    (60, (450.0, 1700.0), (45.0, 90.0), (160.0, 340.0), (70.0, 140.0)),
]
# (small-lake era) scattered dunes in front of a camera cut so their tops stay under a given elevation seen from it:
#   (camera x, y, eye height m, max elevation deg, half field deg); None = no limit (the big lake wants the far dunes)
LAKE_VIEW = None
# the scattered dunes are rolled against this fixed route (the first desert's, start -> the small lake) so that changing
#   the ROUTE's end or the lake does not re-roll them all; None = roll against ROUTE
DUNE_FRAME_ROUTE = [(-36.0, -210.0), (-18.0, -185.0), (18.0, -165.0), (34.0, -135.0), (22.0, -105.0), (-6.0, -80.0),
                    (-16.0, -50.0), (-8.0, -28.0), (0.0, 0.0), (1.0, 19.0)]
DUNE_ALIGN = (30.0, 35.0)   # deg: the dunes' long axes point this way from +x, give or take the second number
DUNE_ASYM = (0.15, 0.45)    # range: how much gentler one side is than the other (0 = symmetric)
DUNE_BLEND_P = 3.0          # how overlapping dunes combine: 1 = heights add up (they pile into towers), 3 = they
                            #   merge (two equal dunes -> 1.26 x one), large = the higher one wins
DUNE_CLEAR = (1.0, 19.0, 70.0)   # (x, y, m): no scattered dunes rolled within this of that point (the small lake's
                                 #   clearing; kept so the roll stays the same. The basin flattens what falls in it)
# hand-placed dunes, part of the desert (the valley cuts through them): (x, y, height, long half-axis, short half-axis,
#   long axis direction deg from +x, asym). Used for the insides of bends, to hide the way ahead.
DUNES_FIXED = [
    (6.0, -132.0, 20.0, 50.0, 26.0, 80.0, 0.3),     # inside the first right-hand bulge (hides the way round it)
    (10.0, -60.0, 13.0, 44.0, 22.0, 100.0, 0.3),    # inside the left-hand bend before the crest
    (-2.0, -152.0, 11.0, 38.0, 20.0, 40.0, 0.25),   # inside the first turn after the start
    (70.0, -128.0, 24.0, 80.0, 36.0, 75.0, 0.35),   # outside the right bulge: the big slope on the right
    (-58.0, -72.0, 28.0, 70.0, 34.0, 70.0, 0.3),    # outside the left bend (a west side: catches the moon)
    (-72.0, -178.0, 24.0, 70.0, 30.0, 40.0, 0.3),   # left of the start (west: catches the moon)
    (40.0, -205.0, 17.0, 55.0, 26.0, 30.0, 0.3),    # right of the start
    (-48.0, -12.0, 9.0, 48.0, 22.0, 80.0, 0.3),     # the last stretch's left side
    (48.0, -22.0, 9.0, 54.0, 26.0, 100.0, 0.3),     # the last stretch's right side
]
# hand-placed dunes laid OVER everything (not cut by the valley, not flattened by the bowl):
DUNES_OVER = [
    (-15.0, -48.0, 4.0, 50.0, 18.0, 160.0, 0.3),   # the low rise the route crosses at mid2
]
# the route: the valley's line, start -> the water's edge (a Catmull-Rom spline through these points; edit freely). The
#   first ~200 m are the first desert's walk; then it climbs the rim's back to the crest and goes straight down to the
#   water. ITS LAST POINT IS WHERE IT MEETS THE WATER (the lake lies straight ahead of the last leg).
ROUTE = [(-36.0, -210.0), (-18.0, -185.0), (18.0, -165.0), (34.0, -135.0), (22.0, -105.0), (-6.0, -80.0),
         (-16.0, -50.0), (-8.0, -28.0), (0.0, 0.0), (1.0, 19.0), (2.0, 40.0), (2.0, 65.0), (2.0, 100.0), (2.0, 150.0)]
ROUTE_STEP = 1.0            # m, how finely the spline is sampled
# the valley floor's full width along the route: (m from the start, width m), smoothly in between (past the last key:
#   the last width). (Was in shares of the 281 m route; same widths.)
VALLEY_WIDTH = [(0.0, 44.0), (17.0, 30.0), (34.0, 20.0), (62.0, 14.0), (98.5, 28.0), (135.0, 14.0), (169.0, 24.0),
                (203.0, 13.0), (231.0, 20.0), (259.0, 40.0), (281.5, 60.0)]
VALLEY_BANK = 22.0         # m, the softness of the sides: the gaussian shoulder from the floor up to the desert
VALLEY_RISE = 6.0         # m, extra height of the desert beside the valley (how much of a valley it is)
FLOOR_NOISE = 1.0        # 0..1, share of the soft swells kept on the valley floor (0 = dead flat)
VALLEY_DISH = 3.0          # m: the floor rises this much from the route's line to its edges (a shallow dish, not a
                            #   flat plate)
# ground mesh (one grid: 1 m along the route, MESH_LAKE over the whole lake and its basin, coarser and coarser outwards)
MESH_CORE = 1.0             # m, cell size along the route (this covers the near shore where the route meets the water)
MESH_MARGIN = 90.0          # m round the route kept at MESH_CORE
MESH_LAKE = 2.5             # m, cell size over the lake's square and its margin (the far and side shores stay round)
MESH_LAKE_MARGIN = 60.0     # m beyond the water's edge kept at MESH_LAKE
MESH_GROW = 0.06            # beyond that, the cell grows by this many m per m
MESH_MAX = 30.0             # m, the biggest cell
MESH_EXTENT = 2600.0        # m from the route's middle to the edge of the ground (the edge melts into the sky: FOG)
# air: far ground fades into the sky's own colour in that direction (so there is no edge and the dunes go back in layers)
#   Since the volumetric clouds (CLOUD_*) this is only a light far air: near and middle ground stay clear.
FOG_START = 300.0          # m from the camera before any fading
FOG_DIST = 1100.0        # m, the fading's reach (63% faded at FOG_START + this)
FOG_BRIGHT = 1.15          # the colour it fades to as a multiple of the sky's (>1 = paler far dunes, a luminous haze)
# the haze lies low (Roma 11-22, the desert reference: dunes' feet melt, their crests stand clear, layer behind layer)
WATER_FOG = 0.0             # 0..1, how much of the haze lies over the water (0 = the water stays clear and black far off;
                            #   0.5 washed the whole lake out seen from the crest)
FOG_BANKS = 0.0             # 0..1, how patchy the haze is: banks of it lying here and there (0 = even)
FOG_BANK_SIZE = 70.0        # m, the size of those banks
FOG_LOW = 0.5             # 0..1, how much of the haze keeps to low ground (0 = the same at every height)
FOG_BASE = 2.0              # m above the water: at and below this height the haze is at full strength
FOG_HEIGHT = 40.0        # m: the haze thins to 37% this far above FOG_BASE (smaller = a thinner layer hugging the ground)

# ---- CLOUDS (2026-11-22, Roma: "the fog in the reference has volume, you can see its shape"). Real volumes in Cycles:
#      one box over the whole desert; the density is a HEIGHT FIELD per band: at each (x, y) a band has a top height made
#      of round domes (Voronoi cells, two sizes = scalloped tops heaped on each other) and is full below it (soft over
#      *_SOFT m), so it has a flat-ish base lying on the ground and round billowing tops; the moon lights the tops and
#      the moon side, the rest stays deep blue. Distances "from the route" are from the walked line (cameras are on it).
#      Bands: LOW = banks lying in the valleys among the far dunes (crests come out of them); SHORE = a low band lying
#      on the far shore of the lake; HEAP = big heaped clouds rising behind the far dunes into the low sky; STREAK =
#      thin stretched bands high up. Each band has its own density; CLOUD_AMOUNT scales them all.
CLOUD_AMOUNT = 1.0          # 0..1 master: 0 = no clouds at all (not built); scales every band's density and height
CLOUD_LIT = (0.55, 0.65, 1.0)     # scatter colour (as on screen): how the moonlit side looks (times the moonlight's blue)
CLOUD_GLOW = (0.030, 0.045, 0.20) # own glow colour (as on screen) per unit density: keeps the shade sides deep blue
CLOUD_GLOW_K = 0.8          # its strength
CLOUD_DARK = 0.45            # 0..1 absorption besides scattering (more = darker undersides and cores, less milky)
CLOUD_ANISO = 0.7         # forward scattering 0..0.9: clouds near the moon get a bright rim (silver lining)
CLOUD_INNER = 0.35          # 0..1, lumpy density inside a cloud (0 = even)
CLOUD_INNER_SIZE = 45.0     # m, size of those lumps
CLOUD_WARP = 0.5            # how much the dome cells are bent out of their grid (in cells)
CLOUD_WARP_SIZE = 600.0     # m, size of that bending
CLOUD_CLEAR = 80.0          # m from the route: no cloud at all nearer than this (every band)
CLOUD_PUFF = 0.6            # 0..1, how much the clouds' sides bulge in round lumps (0 = straight columns under the domes)
# LOW: valley banks among the far dunes
LOW_DENS = 0.05            # density per m (0 = band off)
LOW_DIST = (140.0, 420.0)   # m from the route: grows in from the first, full from the second
LOW_LAKE_GAP = 150.0        # m beyond the water's edge before they start (keeps them off the lake's own slopes)
LOW_THICK = 24.0            # m above the smoothed ground: the banks' top (dune crests higher than this stand out)
LOW_LUMP = 70.0             # m, size of their round tops
LOW_LUMP_H = 0.45           # share of LOW_THICK the round tops add and take away
LOW_PATCH = 420.0           # m, size of the patches the banks come in
LOW_GAP = 0.42              # 0..1 noise level: more = fewer patches, wider clear gaps between them
LOW_SOFT = 6.0              # m, the softness of their top surface
# SHORE: the low band on the far shore (it shows in the water)
SHORE_DENS = 0.1           # density per m (0 = off)
SHORE_Z = 20.0             # m above the water: its top
SHORE_LUMP = 45.0           # m, size of its round tops
SHORE_LUMP_H = 0.5          # share of SHORE_Z the round tops add and take away
SHORE_IN = 45.0             # m out over the water from the far edge
SHORE_OUT = 140.0           # m up the far beach (the rim's dunes rise out of it)
SHORE_SPAN = (-0.15, 0.35)  # far-side measure (1 = straight across from the route, 0 = to the side): fades in over this
SHORE_SOFT = 4.0            # m, its top's softness
SHORE_PATCH = 260.0         # m, size of the pieces it breaks into
SHORE_GAP = 0.34           # 0..1 noise level: more = more breaks in the band (0 = one unbroken band)
# HEAP: the big heaped clouds in the low sky
HEAP_DENS = 0.022           # density per m (0 = off)
HEAP_DIST = (350.0, 1300.0) # m from the route: they grow from nothing at the first to full height at the second
HEAP_H = 170.0              # m, height of the broad mound they stand on, above the smoothed ground (the round heaps
                            #   on it add about HEAP_ROUND x 0.62 x HEAP_SIZE more): how high in the sky they reach
HEAP_SIZE = 650.0           # m, size of the big round heaps (the small ones on them are 0.38 x this)
HEAP_ROUND = 0.6            # each heap's height as a share of its radius (1 = half balls, less = flatter domes)
HEAP_SMALL = 0.40           # weight of the small heaps against the big ones (more = more scalloped)
HEAP_CLUSTER = 1100.0       # m, size of the groups they stand in
HEAP_GAP = 0.415          # 0..1 noise level: more = fewer groups, more clear sky between
HEAP_SINK = 25.0            # m, their base sits this far under the smoothed ground (no film of cloud in the gaps)
HEAP_SOFT = 30.0            # m, softness of their surface
# STREAK: thin stretched bands
STREAK_DENS = 0.03        # density per m (0 = off)
STREAK_Z = 200.0            # m, their height
STREAK_T = 25.0             # m, their half thickness
STREAK_LEN = 1400.0         # m, length of the noise along x (across most views: horizontal streaks)
STREAK_W = 90.0             # m, across
STREAK_CUT = 0.52           # 0..1: more = fewer, thinner streaks
STREAK_DIST = 900.0         # m from the route before they start
STREAK_PATCH = 900.0        # m, size of the patches they come in (so they do not run across the whole sky)
STREAK_GAP = 0.40            # 0..1 noise level: more = fewer patches
# volume rendering
CLOUD_TOP = 700.0           # m, the box's top
CLOUD_MAP_RES = 768         # px, the ground-height / route-distance map the clouds read (over the whole ground)
CLOUD_GROUND_BLUR = 120.0   # m, how smoothed the ground under the LOW banks and HEAPs is
CLOUD_BIASED = True         # Cycles volume: True = ray marching (faster), False = unbiased null scattering
CLOUD_STEP_RATE = 1.0       # ray-march step rate (bigger = faster, coarser)
CLOUD_MAX_STEPS = 512
CLOUD_BOUNCES = 0           # volume bounces (0 = single scattering)

# ---- camera positions on the route (TERRAIN_MODE "desert"): every shot stands on the route CAM_ABOVE m over the
#      ground, looking along it. (s m from the start, < 0 = m back from the route's end, i.e. FROM THE WATER'S EDGE;
#      extra yaw deg, + = right; pitch deg up from level, - = looking down). The last leg is straight, so the last three
#      are on the line from the crest to the water: crest ~ -(RIM_DIST_NEAR - 3), descent where the ground is ~10 m up.
CAM_ABOVE = 2.2
SHOT_LOOK_AHEAD = 25.0      # m: a shot looks at the route this far ahead (more = looks across the bends)
SHOTS = {
    "start": (3.0, 0.0, 4.4),
    "mid1": (95.0, 0.0, 4.4),
    "mid2": (185.0, 0.0, 4.4),
    "crest": (-77.0, 0.0, -7.0),       # just over the crest on the lake side: the first sight of the water
    "descent": (-50.0, 0.0, -4.0),     # half way down (ground ~10 m above the water)
    "lake": (-9.0, 0.0, 5.0),          # the end: 9 m from the water
    "back": (-14.0, 180.0, 9.0),       # turned round at the water: the long slope just walked down, its crest on the sky
}

# ---- the old single-frame terrain (TERRAIN_MODE "pond"; heights added to GROUND_Z)
POND_X = 1.0                # m, the pond's middle
POND_Y = 24.3
POND_RX = 9.6               # m, half width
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
RIPPLE_AMP = 0.0            # m, chop height (a touch of softness in the mirror; more = the stars' reflections
                            #   stretch into vertical dashes)
RIPPLE_DETAIL = 2.0
GLINT_AZ = (10.0, 27.0)     # deg, the moonlight patch's sideways reach (azimuth seen from the camera; ~62%..86% across)
GLINT_DEP = (4.2, 11.0)     # deg below level, its reach in depth (~66%..80% down the frame)
GLINT_SOFT = 0.9           # share of each range over which it fades out at the edges (bigger = softer edges)
GLINT_PEAK = (22.0, 8.5)    # deg (azimuth, below level): where it is brightest and widest (by the right shore)
GLINT_PEAK_W = 7.0          # deg, how far that brightest part spreads
GLINT_EVEN = 0.2           # 0..1, brightness away from the peak (1 = even over the whole patch)
GLINT_COLOUR = (0.62, 0.70, 1.0)      # light blue-white
GLINT_BRIGHT = 1.9        # its brightness
GLINT_FILL = 0.12          # 0..1, the soft glow between the streaks (0 = only streaks)
GLINT_STREAK_SCALE = 0.45  # streak density (wave bands along the view; higher = more, thinner)
GLINT_STREAK_DISTORT = 7.0 # how broken and wavy the streaks are (25 = a net, 7 = streaks)
GLINT_STREAK_CUT = 0.62     # 0..1, how much of each wave is dark (higher = thinner streaks)
GLINT_BREAK = 0.7           # 0..1, how much the streaks are broken into short dashes sideways
# where the patch sits: "lake" (desert mode) = sideways by GLINT_AZ as above (the world azimuth seen from the camera,
#   towards the moon), in depth by GLINT_T: the share of the way across the lake along that line of sight (0 = the
#   near shore, 1 = the far shore), so it stays on the water from any camera; "view" = the old GLINT_DEP / GLINT_PEAK
#   angles (right for the lake camera only)
#   "path" (the big lake's default) = a moonlight PATH, below; "off" = none (e.g. with MOON_MIRROR alone)
GLINT_MODE = "path"
# ---- the moonlight path on the water (GLINT_MODE "path"). Worked out from the view direction alone, so it is right
#      from every camera: a strip of broken light-blue streaks on the water below the moon, the way a rippled mirror
#      breaks a low moon. A ripple tilted sideways moves the reflection sideways by ~2 x tilt x tan(depression), so the
#      path is narrow far off (near the horizon) and widens towards the eye; along it, it reaches from the far water
#      down to the water at about the moon's elevation below level (the moon's mirror point) and fades beyond that.
PATH_BRIGHT = 1.25          # its brightness
PATH_TILT = 16.0            # deg, the ripples' sideways tilt: the path's half width is 2 x this x tan(depression), so
                            #   bigger = wider all along (and wider still near the eye)
PATH_WIDTH_MIN = 0.35       # deg, its half width never goes below this (far off, near the horizon)
PATH_REACH = 9.0            # deg past the moon's mirror point (MOON_EL below level) over which it fades out (towards
                            #   the eye); smaller = the path stops further from the camera
PATH_FAR_GAIN = 1.2         # extra brightness far off (near the horizon: "far = narrow and bright"); 0 = even
PATH_FAR_DEP = 4.0          # deg below level over which that extra fades (from the horizon down)
PATH_EDGE = 0.7             # 0..1: share of the half width over which the sides fade (bigger = softer sides)
PATH_EDGE_BREAK = 1.0       # how much the sides are broken by the glints (0 = a clean soft edge; 1 = ragged)
PATH_STREAK = 0.5           # m, the size of the ripples across their crests (along y: the way the cameras look)
PATH_STREAK_CUT = 0.56      # 0..1 (noise level), how few of the facets catch the moon (higher = sparser, finer glints)
PATH_DASH = 1.6             # m, the ripples' length along their crests (across the view: the glints' dash length)
PATH_FILL_NEAR = 0.07       # 0..1, the soft glow between the glints near the camera (0 = only glints)
PATH_FILL_FAR = 0.6         # ... and far off, where the glints fuse into one shimmer
PATH_FILL_DIST = (40.0, 420.0)   # m from the camera: from NEAR to FAR over this
# stars and moon in the mirror (the world as seen in the water)
WATER_STARS = 1.0           # 0..1, the stars' reflections (0 = none)
WATER_STAR_LOW_FADE = (0.0, 0.06)   # (sin elevation) the reflected stars fade in from the first to the second (the
                                    #   low sky is what the water shows, so they come in much lower than STAR_LOW_FADE)
MOON_IN_WATER = 0.0         # 0..1, the moon's disc itself in the mirror (0: the path stands for it)
# physical moon path (try): a small sun lamp seen only in reflections, reflected by a second, rough layer of the water
#   (the rough layer's highlight is stretched into a path by the grazing view), broken by the PATH_STREAK streaks.
#   Tried 11-22 (Logs/previews/ending/big_try_04_phys_*, big_try_05_phys_crest): a photographic blown-out column at 4.0,
#   a soft haze plus a round white ball (the lamp's disc in the sharp mirror) at 0.6, and the rough layer greys the
#   whole lake. Off; the painted PATH_* is the one used.
MOON_MIRROR = 0.0           # its strength (0 = off). With it on, GLINT_MODE "off" shows the physical path alone
MOON_MIRROR_ANGLE = 1.5     # deg, the lamp's size
MOON_MIRROR_ROUGH = 0.35    # roughness of the layer that makes the path (bigger = longer, wider path)
MOON_MIRROR_MIX = 0.5       # weight of that layer
GLINT_T = (-0.05, 1.0)      # its reach across the lake (near, far)
GLINT_T_SOFT = (0.27, 0.70) # how far it fades in from the near end / out towards the far end (shares of the crossing)
GLINT_PEAK_T = (22.0, 0.13, 7.0, 0.45)   # brightest at (azimuth deg, t), spreading (deg, t)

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
ap.add_argument("--out", required=True, help="a folder (pictures <out>/<prefix><shot>.png) or, for one shot, a .png "
                                             "(absolute)")
ap.add_argument("--prefix", default="desert_", help="file name prefix when --out is a folder")
ap.add_argument("--shots", default="lake", help="comma-separated: lake,start,mid1,mid2,crest,back (map: see desert_maps.py)")
ap.add_argument("--blend", default="", help="save the scene here (absolute; optional)")
ap.add_argument("--json", default="", help="write the terrain definition, route and camera positions here (absolute; "
                                           "default: next to the pictures, desert_terrain.json)")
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
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import desert_terrain  # noqa: E402  (pure Python, next to this file)

DESERT = desert_terrain.Desert(globals()) if TERRAIN_MODE == "desert" else None
if DESERT:
    print(f"[night_lake] desert: route {DESERT.length:.1f} m, {len(DESERT.dunes)} dunes, set up in {time.time() - T0:.1f} s")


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
    if BUILD_RIGHT_BANK:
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
    z = -1e9
    if BUILD_ISLAND:
        q = island_q(x, y)
        prof = 1.0 - sstep(1.0 - ISLAND_ROUND, 1.0, q)
        lumps = ISLAND_LUMPS * (math.sin(x * 2.3 + 0.5) * math.sin(y * 1.9 + 1.2) + 0.6 * math.sin(x * 4.1 - y * 3.3))
        z = -POND_DEPTH + (ISLAND_H + POND_DEPTH + lumps * prof) * prof
    yf = ISLAND_Y - ISLAND_R * 0.8
    for sd in ((-1, 1) if BUILD_ARMS else ()):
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
    z = max(terrain(PATH_X, y) - (TROUGH_DEPTH if BUILD_TROUGH else 0.0), STONE_ABOVE_WATER)
    yi = ISLAND_Y - ISLAND_R
    z += (ISLAND_H * PATH_RISE - z) * sstep(yi - 0.6, yi + 0.6, y)
    return z


def desert_point(x, y):
    """(z, attributes) for one vertex of the desert ground (no island, no path)."""
    z = DESERT.height(x, y)
    u = (DESERT.lake_d(x, y) - 1.0) * LAKE_R            # m from the water's edge (+ = on land)
    shore = 1.0 - sstep(0.0, SHORE_REACH, u) if u < SHORE_REACH else 0.0
    return z, (9.0, 0.5, 3.0, shore, 0.0, 0.0, 0.0)


def ground_point(x, y):
    """(z, attributes) for one vertex of the ground."""
    if DESERT:
        return desert_point(x, y)
    zt = terrain(x, y)
    zi = island_z(x, y)
    isle = sstep(0.0, 0.06, zi - zt) if zi > -0.2 else 0.0       # (the island's own ground: its colour)
    z = zt
    q = island_q(x, y)
    isle_top = 1.0 - sstep(1.0 - ISLAND_ROUND * 1.1, 1.0 - ISLAND_ROUND * 0.2, q)
    hw = path_half(y)
    e = abs(x - PATH_X) - hw                                       # metres outside the path's edge (< 0 inside)
    yi = ISLAND_Y - ISLAND_R
    ky = sstep(PATH_Y0 - 3.0, PATH_Y0 - 1.0, y) * (1.0 - sstep(yi + 0.2, yi + 0.9, y)) if BUILD_PATH else 0.0
    trough = 0.0
    if ky > 0 and e < TROUGH_W:
        pz = path_level(y)
        k = 1.0 - sstep(0.0, TROUGH_W, e)
        z = z + (pz - z) * k * ky
        trough = (1.0 - sstep(0.0, TROUGH_W, e)) * ky if (e > -0.4 and BUILD_TROUGH) else 0.0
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
GROUND_GRID = []


def grid_axis(lo, hi, zones):
    """Ascending coordinates from lo to hi. zones: [((a, b), cell), ...]: the cell inside each (a, b), growing by
    MESH_GROW per metre outside it; the smallest wins, capped at MESH_MAX. Starts from the first zone's middle."""
    def step(v):
        return min(MESH_MAX, min(cell + MESH_GROW * max(a - v, v - b, 0.0) for (a, b), cell in zones))
    core = zones[0][0]
    mid = 0.5 * (core[0] + core[1])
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
    return down[::-1] + up


def ground_grid():
    """(xs, ys) of the ground's grid: the old fan in front of the lake camera, or the desert's tensor grid."""
    if not DESERT:
        rows, cols = 520, 440
        amax = math.radians(58.0)
        return None, [(1.5 + 258.5 * (i / rows) ** 2.2, [CAM_X + (1.5 + 258.5 * (i / rows) ** 2.2) *
                                                         math.tan(-amax + 2 * amax * j / cols) for j in range(cols + 1)])
                      for i in range(rows + 1)]
    rx = [p[0] for p in DESERT.route]
    ry = [p[1] for p in DESERT.route]
    cx, cy = 0.5 * (min(rx) + max(rx)), 0.5 * (min(ry) + max(ry))
    lr = LAKE_R + MESH_LAKE_MARGIN
    xs = grid_axis(cx - MESH_EXTENT, cx + MESH_EXTENT, [((min(rx) - MESH_MARGIN, max(rx) + MESH_MARGIN), MESH_CORE),
                                                       ((DESERT.lx - lr, DESERT.lx + lr), MESH_LAKE)])
    ys = grid_axis(cy - MESH_EXTENT, cy + MESH_EXTENT, [((min(ry) - MESH_MARGIN, max(ry) + MESH_MARGIN), MESH_CORE),
                                                       ((DESERT.ly - lr, DESERT.ly + lr), MESH_LAKE)])
    return xs, [(y, xs) for y in ys]


def build_ground():
    verts, faces = [], []
    vals = {k: [] for k in ATTRS}
    xs, rows_xy = ground_grid()
    GROUND_GRID[:] = [xs, [y for y, _ in rows_xy]]      # (the clouds' map reads the heights back on this grid)
    rows, cols = len(rows_xy) - 1, len(rows_xy[0][1]) - 1
    print(f"[night_lake] ground grid {cols + 1} x {rows + 1} = {(cols + 1) * (rows + 1)} vertices")
    for y, row in rows_xy:
        for x in row:
            z, at = ground_point(x, y)
            verts.append((x, y, z))
            for k, v in zip(ATTRS, at):
                vals[k].append(v)
    print(f"[night_lake] ground heights done at {time.time() - T0:.1f} s")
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
    if DESERT:
        # a disc a little bigger than the water's edge (its rim is under the sand, which rises from r = LAKE_R)
        bmesh.ops.create_circle(bm, cap_ends=True, cap_tris=False, segments=512, radius=LAKE_R + 3.0)
        for v in bm.verts:
            v.co.x += DESERT.lx
            v.co.y += DESERT.ly
    else:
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


# ================================================================ clouds
def cloud_map(ground_ob):
    """A float image over the whole ground the cloud shader reads: R = ground height, G = ground height smoothed over
    CLOUD_GROUND_BLUR, B = distance from the route (m). Returns (image, x0, y0, width). Kept in memory; packed into the
    .blend when it is saved (nothing written to disk)."""
    import numpy as np
    xs, ys = (np.asarray(a, dtype=np.float64) for a in GROUND_GRID)
    me = ground_ob.data
    co = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    z = co[2::3].astype(np.float64).reshape(len(ys), len(xs))
    N = int(CLOUD_MAP_RES)
    x0, y0 = float(xs[0]), float(ys[0])
    w = float(max(xs[-1] - xs[0], ys[-1] - ys[0]))
    gx = x0 + (np.arange(N) + 0.5) * w / N
    gy = y0 + (np.arange(N) + 0.5) * w / N
    zx = np.stack([np.interp(gx, xs, z[i]) for i in range(len(ys))])          # rows on the ground's ys, columns on gx
    zz = np.stack([np.interp(gy, ys, zx[:, j]) for j in range(N)], axis=1)     # (N, N): [row y, col x]
    # smoothed ground: two box blurs (separable, edge-clamped)
    r = max(1, int(round(CLOUD_GROUND_BLUR / (w / N))))

    def box(a, axis):
        pad = [(0, 0), (0, 0)]
        pad[axis] = (r + 1, r)
        c = np.cumsum(np.pad(a, pad, mode="edge"), axis=axis)
        if axis == 0:
            return (c[2 * r + 1:, :] - c[:-2 * r - 1, :]) / (2 * r + 1)
        return (c[:, 2 * r + 1:] - c[:, :-2 * r - 1]) / (2 * r + 1)
    zb = zz
    for _ in range(2):
        zb = box(box(zb, 0), 1)
    # distance from the route (sampled every ~3 m)
    rt = [tuple(q) for q in DESERT.route]
    pts = np.asarray(rt[::3] + [rt[-1]], dtype=np.float64)
    rd = np.empty((N, N))
    X = gx[None, :]
    for i in range(N):
        d2 = (X - pts[:, 0:1]) ** 2 + (gy[i] - pts[:, 1:2]) ** 2
        rd[i] = np.sqrt(d2.min(axis=0))
    img = bpy.data.images.new("cloud_map", N, N, alpha=True, float_buffer=True)
    img.colorspace_settings.name = "Non-Color"
    px = np.ones((N, N, 4), dtype=np.float32)
    px[..., 0], px[..., 1], px[..., 2] = zz, zb, rd
    img.pixels.foreach_set(px.ravel())
    img.update()
    try:
        img.file_format = "OPEN_EXR"
        img.pack()
    except Exception as e:
        print("[night_lake] cloud map not packed (the .blend will not have it):", e)
    print(f"[night_lake] cloud map {N} px over {w:.0f} m (blur {r} px), ground {zz.min():.1f}..{zz.max():.1f} m")
    return img, x0, y0, w


def cloud_material(img, x0, y0, w):
    m, n = new_material("clouds")
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    pos = geo.outputs["Position"]
    p = n.sep(pos)
    px, py, pz = p["X"], p["Y"], p["Z"]
    uv = n.new("ShaderNodeCombineXYZ")
    n.link(n.math("DIVIDE", n.math("SUBTRACT", px, x0), w), uv.inputs[0])
    n.link(n.math("DIVIDE", n.math("SUBTRACT", py, y0), w), uv.inputs[1])
    tex = n.new("ShaderNodeTexImage", image=img, interpolation="Linear", extension="EXTEND")
    n.link(uv.outputs[0], tex.inputs["Vector"])
    sc = n.new("ShaderNodeSeparateColor")
    n.link(tex.outputs["Color"], sc.inputs[0])
    gb, rd = sc.outputs[1], sc.outputs[2]
    amt = max(0.0, min(1.0, CLOUD_AMOUNT))
    # bent horizontal position for the dome cells (so they do not sit on a visible grid)
    xy = n.new("ShaderNodeCombineXYZ")
    n.link(px, xy.inputs[0])
    n.link(py, xy.inputs[1])
    xy = xy.outputs[0]
    wn = n.new("ShaderNodeTexNoise")
    wn.inputs["Scale"].default_value = 1.0 / CLOUD_WARP_SIZE
    wn.inputs["Detail"].default_value = 1.0
    n.link(xy, wn.inputs["Vector"])
    wv = n.new("ShaderNodeVectorMath", operation="SUBTRACT")
    n.link(wn.outputs["Color"], wv.inputs[0])
    wv.inputs[1].default_value = (0.5, 0.5, 0.5)

    def domes(size, seed):
        """0..1 round domes on Voronoi cells of `size` m: 1 at a cell's point, 0 well out from it."""
        off = n.new("ShaderNodeVectorMath", operation="MULTIPLY_ADD")
        n.link(wv.outputs[0], off.inputs[0])
        off.inputs[1].default_value = (CLOUD_WARP * size,) * 3
        n.link(xy, off.inputs[2])
        sh = n.new("ShaderNodeVectorMath", operation="ADD")
        n.link(off.outputs[0], sh.inputs[0])
        sh.inputs[1].default_value = (seed * 137.0, seed * 71.0, 0.0)
        vo = n.new("ShaderNodeTexVoronoi", feature="F1", voronoi_dimensions="2D")
        vo.inputs["Scale"].default_value = 1.0 / size
        vo.inputs["Randomness"].default_value = 0.85
        n.link(sh.outputs[0], vo.inputs["Vector"])
        d = n.math("DIVIDE", vo.outputs["Distance"], 0.62)
        return n.math("SQRT", n.math("MAXIMUM", n.math("SUBTRACT", 1.0, n.math("MULTIPLY", d, d)), 0.0))

    def cover(top, soft, puff_size=0.0, puff_amp=0.0):
        """0..1: under the band's top (soft over `soft` m). puff: the top surface pushed in and out in 3D by a noise of
        `puff_size` m and +-`puff_amp` m, so the sides bulge in round lumps instead of falling as straight columns."""
        d = n.math("SUBTRACT", top, pz)
        if puff_amp > 0 and puff_size > 0:
            pn = n.noise(pos, 1.0 / puff_size, 2.0)
            d = n.math("ADD", d, n.math("MULTIPLY", n.math("SUBTRACT", pn, 0.5), 2.0 * puff_amp))
        return n.ramp(d, 0.0, max(soft, 0.01))

    clear = n.ramp(rd, CLOUD_CLEAR, CLOUD_CLEAR + 30.0)
    dens = None

    def band_max(a, b):
        return b if a is None else n.math("MAXIMUM", a, b)
    # the lake: m beyond its edge (+ on land), and how far round to the far side (1 straight across from the route)
    lx, ly = DESERT.lx, DESERT.ly
    sx, sy = DESERT.shore_pt
    fx, fy = lx - sx, ly - sy
    fl = math.hypot(fx, fy)
    fx, fy = fx / fl, fy / fl
    dxl, dyl = n.math("SUBTRACT", px, lx), n.math("SUBTRACT", py, ly)
    rl = n.math("MAXIMUM", n.math("SQRT", n.math("ADD", n.math("MULTIPLY", dxl, dxl), n.math("MULTIPLY", dyl, dyl))), 1.0)
    ld = n.math("SUBTRACT", rl, LAKE_R)
    far = n.math("DIVIDE", n.math("ADD", n.math("MULTIPLY", dxl, fx), n.math("MULTIPLY", dyl, fy)), rl)
    if LOW_DENS > 0:
        env = n.math("MULTIPLY", n.ramp(rd, LOW_DIST[0], LOW_DIST[1]), n.ramp(ld, LOW_LAKE_GAP, LOW_LAKE_GAP + 60.0))
        env = n.math("MULTIPLY", env, n.ramp(n.noise(xy, 1.0 / LOW_PATCH, 1.0), LOW_GAP, LOW_GAP + 0.14))
        lump = n.math("ADD", 1.0 - LOW_LUMP_H, n.math("MULTIPLY", domes(LOW_LUMP, 1.0), 2.0 * LOW_LUMP_H))
        top = n.math("ADD", gb, n.math("SUBTRACT", n.math("MULTIPLY", n.math("MULTIPLY", env, lump), LOW_THICK * amt), 2.0))
        cv = cover(top, LOW_SOFT, LOW_LUMP * 0.4, CLOUD_PUFF * LOW_THICK * 0.5)
        dens = band_max(dens, n.math("MULTIPLY", n.math("MULTIPLY", cv, n.math("CEIL", env)), LOW_DENS))
    if SHORE_DENS > 0:
        env = n.math("MULTIPLY", n.ramp(far, SHORE_SPAN[0], SHORE_SPAN[1]),
                     n.math("MULTIPLY", n.ramp(ld, -SHORE_IN, -SHORE_IN + 25.0), n.ramp(ld, SHORE_OUT, SHORE_OUT - 50.0)))
        if SHORE_GAP > 0:
            env = n.math("MULTIPLY", env, n.ramp(n.noise(xy, 1.0 / SHORE_PATCH, 1.0), SHORE_GAP, SHORE_GAP + 0.16))
        lump = n.math("ADD", 1.0 - SHORE_LUMP_H, n.math("MULTIPLY", domes(SHORE_LUMP, 2.0), 2.0 * SHORE_LUMP_H))
        top = n.math("SUBTRACT", n.math("MULTIPLY", n.math("MULTIPLY", env, lump), SHORE_Z * amt), 0.5)
        cv = cover(top, SHORE_SOFT, SHORE_LUMP * 0.4, CLOUD_PUFF * SHORE_Z * 0.5)
        dens = band_max(dens, n.math("MULTIPLY", cv, SHORE_DENS))
    if HEAP_DENS > 0:
        env = n.math("MULTIPLY", n.ramp(rd, HEAP_DIST[0], HEAP_DIST[1]),
                     n.ramp(n.noise(xy, 1.0 / HEAP_CLUSTER, 1.0), HEAP_GAP, HEAP_GAP + 0.18))
        # a broad mound (HEAP_H x env) with round heaps on it: each dome rises HEAP_ROUND x its own radius (0.62 x
        # its cell), so the heaps are about as tall as they are wide and never spires
        r1, r2 = 0.62 * HEAP_SIZE * HEAP_ROUND, 0.62 * HEAP_SIZE * 0.38 * HEAP_ROUND
        bumps = n.math("ADD", n.math("MULTIPLY", domes(HEAP_SIZE, 3.0), r1 * (1.0 - HEAP_SMALL)),
                       n.math("MULTIPLY", domes(HEAP_SIZE * 0.38, 4.0), r2 * (1.0 + HEAP_SMALL)))
        shape = n.math("ADD", HEAP_H, bumps)
        top = n.math("ADD", n.math("SUBTRACT", gb, HEAP_SINK), n.math("MULTIPLY", n.math("MULTIPLY", env, shape), amt))
        cv = cover(top, HEAP_SOFT, HEAP_SIZE * 0.2, CLOUD_PUFF * HEAP_SIZE * 0.12)
        dens = band_max(dens, n.math("MULTIPLY", cv, HEAP_DENS))
    if STREAK_DENS > 0:
        mp = n.new("ShaderNodeMapping")
        mp.inputs["Scale"].default_value = (1.0 / STREAK_LEN, 1.0 / STREAK_W, 1.0 / STREAK_W)
        n.link(pos, mp.inputs["Vector"])
        sn = n.new("ShaderNodeTexNoise")
        sn.inputs["Scale"].default_value = 1.0
        sn.inputs["Detail"].default_value = 2.0
        n.link(mp.outputs["Vector"], sn.inputs["Vector"])
        st = n.ramp(sn.outputs["Fac"], STREAK_CUT, STREAK_CUT + 0.12)
        dz = n.math("DIVIDE", n.math("SUBTRACT", pz, STREAK_Z), STREAK_T)
        slab = n.math("EXPONENT", n.math("MULTIPLY", n.math("MULTIPLY", dz, dz), -1.0))
        st = n.math("MULTIPLY", n.math("MULTIPLY", st, slab), n.ramp(rd, STREAK_DIST, STREAK_DIST + 300.0))
        st = n.math("MULTIPLY", st, n.ramp(n.noise(xy, 1.0 / STREAK_PATCH, 1.0), STREAK_GAP, STREAK_GAP + 0.15))
        dens = band_max(dens, n.math("MULTIPLY", st, STREAK_DENS))
    if dens is None:
        return None
    inner = n.ramp(n.noise(pos, 1.0 / CLOUD_INNER_SIZE, 2.0), 0.3, 0.7, 1.0 - CLOUD_INNER, 1.0 + CLOUD_INNER)
    dens = n.math("MULTIPLY", n.math("MULTIPLY", dens, inner), n.math("MULTIPLY", clear, amt))
    vs = n.new("ShaderNodeVolumePrincipled")
    vs.inputs["Color"].default_value = S(CLOUD_LIT)
    vs.inputs["Absorption Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    vs.inputs["Anisotropy"].default_value = CLOUD_ANISO
    vs.inputs["Emission Strength"].default_value = 0.0
    n.link(n.math("MULTIPLY", dens, 1.0), vs.inputs["Density"])
    sh = vs.outputs[0]
    if CLOUD_DARK > 0:
        ab = n.new("ShaderNodeVolumeAbsorption")
        ab.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
        n.link(n.math("MULTIPLY", dens, CLOUD_DARK), ab.inputs["Density"])
        a1 = n.new("ShaderNodeAddShader")
        n.t.links.new(sh, a1.inputs[0])
        n.t.links.new(ab.outputs[0], a1.inputs[1])
        sh = a1.outputs[0]
    if CLOUD_GLOW_K > 0:
        a2 = n.new("ShaderNodeAddShader")
        n.t.links.new(sh, a2.inputs[0])
        n.t.links.new(n.emit(S(CLOUD_GLOW), n.math("MULTIPLY", dens, CLOUD_GLOW_K)), a2.inputs[1])
        sh = a2.outputs[0]
    n.t.links.new(sh, out.inputs["Volume"])
    return m


def build_clouds(ground_ob):
    if not DESERT or CLOUD_AMOUNT <= 0:
        return None
    t = time.time()
    img, x0, y0, w = cloud_map(ground_ob)
    mat = cloud_material(img, x0, y0, w)
    if mat is None:
        return None
    me = bpy.data.meshes.new("clouds")
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co.x = x0 + (v.co.x + 0.5) * w
        v.co.y = y0 + (v.co.y + 0.5) * w
        v.co.z = -6.0 + (v.co.z + 0.5) * (CLOUD_TOP + 6.0)
    bm.to_mesh(me)
    bm.free()
    ob = link(bpy.data.objects.new("clouds", me))
    me.materials.append(mat)
    print(f"[night_lake] clouds built in {time.time() - t:.1f} s")
    return ob


# ================================================================ materials
def violet(c, k):
    p = (c[0] + 0.5 * (c[2] - c[0]), c[1] * 0.85, c[2])
    return tuple(a + (b - a) * k for a, b in zip(c, p))


def sand_ripples(n, pos, p, length, direction, wavy):
    """Wind ripples as a height 0..1: parallel crests `length` m apart marching along `direction` (deg), bent to the
    slopes' contours and wandering sideways."""
    a = math.radians(direction)
    u = n.math("ADD", n.math("MULTIPLY", p["X"], math.cos(a)), n.math("MULTIPLY", p["Y"], math.sin(a)))
    u = n.math("ADD", u, n.math("MULTIPLY", p["Z"], SAND_RIPPLE_CONTOUR))
    u = n.math("ADD", u, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 1.0 / max(wavy[1], 0.01), 2.0), 0.5), 2.0 * wavy[0]))
    if SAND_RIPPLE_IRREG > 0:
        # a second, shorter wander (the lines kink and run together) and breaks along the lines (they start and stop)
        u = n.math("ADD", u, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 2.2 / length, 3.0), 0.5),
                                    1.6 * length * SAND_RIPPLE_IRREG))
    s = n.math("SINE", n.math("MULTIPLY", u, 2.0 * math.pi / length))
    h = n.math("ADD", n.math("MULTIPLY", s, 0.5), 0.5)
    if SAND_RIPPLE_IRREG > 0:
        br = n.ramp(n.noise(pos, 0.5 / length, 2.0, stretch=(1.0, 1.0, 1.0)), 0.5 - 0.12, 0.5 + 0.18)
        h = n.math("MULTIPLY", h, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", br, min(1.0, SAND_RIPPLE_IRREG))))
    return h


def sand_surface(n, geo, pos, p, bs, camr):
    """The sand's texture (the SAND block): bumps the ground's normal (ripples, grain) and returns (that normal, the
    painted sheen and glitter as an emission colour, or None)."""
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
    if SAND_RIPPLE_SIDE > 0:
        # only on the slopes that face the wind (flat ground and the lee slopes keep SAND_RIPPLE_SIDE's remainder)
        a = math.radians(SAND_RIPPLE_WIND)
        side = n.ramp(n.dot(geo.outputs["Normal"], (math.cos(a), math.sin(a), 0.0)), SAND_RIPPLE_SIDE_CUT[0], SAND_RIPPLE_SIDE_CUT[1])
        side = n.math("ADD", 1.0 - SAND_RIPPLE_SIDE, n.math("MULTIPLY", side, SAND_RIPPLE_SIDE))
        patch = n.math("MULTIPLY", side, patch)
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
    if SAND_SHINE <= 0 and (GLITTER <= 0 or not GLITTER_LAYERS):
        return nrm, None
    moon = sky_dir(MOON_AZ, MOON_EL)
    hv = n.new("ShaderNodeVectorMath", operation="ADD")
    n.link(geo.outputs["Incoming"], hv.inputs[0])
    hv.inputs[1].default_value = tuple(moon)
    hn = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
    n.link(hv.outputs[0], hn.inputs[0])
    half = hn.outputs[0]
    lit = n.math("MULTIPLY", n.ramp(n.dot(geo.outputs["Normal"], moon), 0.0, 0.12), camr)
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
    nrm = geo.outputs["Normal"]
    sand_em = None
    if DESERT:
        nrm, sand_em = sand_surface(n, geo, pos, p, bs, camr)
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
    if SPARK2_BRIGHT > 0:
        sm2, srnd2 = dots(n, pos, SPARK2_SCALE, SPARK2_DENSITY, (SPARK2_SIZE * 0.5, SPARK2_SIZE * 1.1, 2.0), seed_ofs=23.0)
        r0, r1, r2 = SPARK2_RANGE
        k2 = n.math("MULTIPLY", n.ramp(vd, r0, r1), n.ramp(vd, r2, r1))
        k2 = n.math("MULTIPLY", k2, n.math("MULTIPLY", facing, n.math("SUBTRACT", 1.0, shore)))
        s2 = n.math("MULTIPLY", n.math("MULTIPLY", sm2, k2), camr)
        s2 = n.math("MULTIPLY", s2, n.math("ADD", 0.4, n.math("MULTIPLY", srnd2, 0.6)))
        em = n.addc(em, n.scale(S(SPARK_COLOUR), n.math("MULTIPLY", s2, SPARK2_BRIGHT)))
    pgl = n.math("MULTIPLY", n.math("MULTIPLY", n.math("MULTIPLY", pm, reg), PEBBLE_BRIGHT), camr)
    em = n.addc(em, n.scale(S(PEBBLE_COLOUR), n.math("MULTIPLY", pgl, n.math("SUBTRACT", 1.0, pmask))))
    if GROUND_RIM > 0:
        lw = n.new("ShaderNodeLayerWeight")
        lw.inputs["Blend"].default_value = 0.5
        rim = n.ramp(lw.outputs["Facing"], 1.0 - GROUND_RIM_WIDTH, 1.0)
        # only on slopes (the crests), not on flat ground seen at a grazing angle far off
        rim = n.math("MULTIPLY", rim, n.ramp(n.sep(geo.outputs["Normal"])["Z"], 0.997, 0.975))
        rim = n.math("MULTIPLY", n.math("MULTIPLY", rim, GROUND_RIM), camr)
        if DESERT:   # not on the ground at the camera's feet (standing on a crest it made a pale band across the frame)
            rim = n.math("MULTIPLY", rim, n.ramp(vd, GROUND_RIM_NEAR[0], GROUND_RIM_NEAR[1]))
        em = n.addc(em, n.scale(S(GROUND_RIM_COLOUR), rim))
    if sand_em is not None:
        em = n.addc(em, sand_em)
    n.link(em, bs.inputs["Emission Color"])
    bs.inputs["Emission Strength"].default_value = 1.0
    surf = bs.outputs[0]
    if DESERT and FOG_DIST > 0:
        # air: fade into the sky's colour in the direction looked along (below the horizon: the horizon's colour)
        vi = n.sep(geo.outputs["Incoming"])
        cv = n.new("ShaderNodeCombineXYZ")
        n.link(n.math("MULTIPLY", vi["X"], -1.0), cv.inputs[0])
        n.link(n.math("MULTIPLY", vi["Y"], -1.0), cv.inputs[1])
        n.link(n.math("MAXIMUM", n.math("MULTIPLY", vi["Z"], -1.0), 0.0), cv.inputs[2])
        nv = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
        n.link(cv.outputs[0], nv.inputs[0])
        fogc = n.scale(sky_colour(n, nv.outputs[0]), FOG_BRIGHT)
        fd = n.math("DIVIDE", n.math("MAXIMUM", n.math("SUBTRACT", vd, FOG_START), 0.0), FOG_DIST)
        if FOG_LOW > 0:
            # low haze: thinner on ground that stands above FOG_BASE, so crests come clear of it
            zp = n.sep(geo.outputs["Position"])["Z"]
            up = n.math("MAXIMUM", n.math("SUBTRACT", zp, FOG_BASE), 0.0)
            hf = n.math("EXPONENT", n.math("MULTIPLY", up, -1.0 / max(FOG_HEIGHT, 0.01)))
            fd = n.math("MULTIPLY", fd, n.math("ADD", n.math("MULTIPLY", hf, FOG_LOW), 1.0 - FOG_LOW))
        if FOG_BANKS > 0:
            # banks: the haze is thicker in some places and thinner in others (big soft patches fixed to the land)
            bk = n.ramp(n.noise(pos, 1.0 / max(FOG_BANK_SIZE, 1.0), 2.0), 0.30, 0.70)
            fd = n.math("MULTIPLY", fd, n.math("ADD", n.math("MULTIPLY", bk, 2.0 * FOG_BANKS), 1.0 - FOG_BANKS))
        ff = n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("MULTIPLY", fd, -1.0)))
        ff = n.math("MULTIPLY", ff, n.math("MAXIMUM", camr, lp.outputs["Is Glossy Ray"]))
        mx = n.new("ShaderNodeMixShader")
        n.link(ff, mx.inputs[0])
        n.t.links.new(surf, mx.inputs[1])
        n.t.links.new(n.emit(fogc, 1.0), mx.inputs[2])
        surf = mx.outputs[0]
    n.t.links.new(surf, out.inputs["Surface"])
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
    if DESERT and MOON_MIRROR > 0:
        # the physical try: a second, rough mirror layer; the moon_mirror lamp (seen only in reflections) makes its
        # highlight, stretched along the view by the grazing angle, broken by the streaks
        rg = n.new("ShaderNodeBsdfGlossy")
        rg.inputs["Roughness"].default_value = MOON_MIRROR_ROUGH
        k = n.math("MULTIPLY", n.math("ADD", 0.15, n.math("MULTIPLY", path_streaks(n, pos), 0.85)), MOON_MIRROR_MIX)
        n.link(n.scale(S(GLINT_COLOUR), k), rg.inputs["Color"])
        a2 = n.new("ShaderNodeAddShader")
        n.t.links.new(sh, a2.inputs[0])
        n.t.links.new(rg.outputs[0], a2.inputs[1])
        sh = a2.outputs[0]
    if GLINT_MODE == "path" and DESERT:
        g = moon_path(n, geo, pos)
    elif GLINT_MODE in ("lake", "view"):
        g = glint_patch(n, geo, pos)
    else:
        g = None
    if g is not None:
        lp = n.new("ShaderNodeLightPath")
        g = n.math("MULTIPLY", g, lp.outputs["Is Camera Ray"])
        add = n.new("ShaderNodeAddShader")
        n.t.links.new(sh, add.inputs[0])
        n.t.links.new(n.emit(S(GLINT_COLOUR), g), add.inputs[1])
        sh = add.outputs[0]
    if DESERT and FOG_DIST > 0 and WATER_FOG > 0:
        # the haze lies over the water too: far water fades into the sky's colour like the ground does
        lpw = n.new("ShaderNodeLightPath")
        camw = n.new("ShaderNodeCameraData")
        vi = n.sep(geo.outputs["Incoming"])
        cv = n.new("ShaderNodeCombineXYZ")
        n.link(n.math("MULTIPLY", vi["X"], -1.0), cv.inputs[0])
        n.link(n.math("MULTIPLY", vi["Y"], -1.0), cv.inputs[1])
        n.link(n.math("MAXIMUM", n.math("MULTIPLY", vi["Z"], -1.0), 0.0), cv.inputs[2])
        nv = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
        n.link(cv.outputs[0], nv.inputs[0])
        fogc = n.scale(sky_colour(n, nv.outputs[0]), FOG_BRIGHT)
        fd = n.math("DIVIDE", n.math("MAXIMUM", n.math("SUBTRACT", camw.outputs["View Distance"], FOG_START), 0.0),
                    FOG_DIST / WATER_FOG)
        ff = n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("MULTIPLY", fd, -1.0)))
        ff = n.math("MULTIPLY", ff, lpw.outputs["Is Camera Ray"])
        mxw = n.new("ShaderNodeMixShader")
        n.link(ff, mxw.inputs[0])
        n.t.links.new(sh, mxw.inputs[1])
        n.t.links.new(n.emit(fogc, 1.0), mxw.inputs[2])
        sh = mxw.outputs[0]
    n.t.links.new(sh, out.inputs["Surface"])
    return m


def path_streaks(n, pos):
    """0..1 broken glints: the facets of a ripple pattern fixed on the water (world space, PATH_STREAK m across the
    ripples, PATH_DASH m along them), thresholded so only some catch the moon. Seen at a grazing angle they read as
    short horizontal dashes, and far off they fuse (PATH_FILL_*)."""
    mp = n.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1.0 / PATH_DASH, 1.0 / PATH_STREAK, 1.0)
    n.link(pos, mp.inputs["Vector"])
    nz = n.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 1.0
    nz.inputs["Detail"].default_value = 3.0
    nz.inputs["Roughness"].default_value = 0.55
    nz.inputs["Distortion"].default_value = 0.6
    n.link(mp.outputs["Vector"], nz.inputs["Vector"])
    return n.ramp(nz.outputs["Fac"], PATH_STREAK_CUT, min(1.0, PATH_STREAK_CUT + 0.12))


def moon_path(n, geo, pos):
    """The moonlight path (GLINT_MODE "path"), its strength 0..PATH_BRIGHT-ish: see the PATH_* numbers."""
    vi = n.sep(geo.outputs["Incoming"])            # (towards the eye: the view direction is its negative)
    vx, vy = n.math("MULTIPLY", vi["X"], -1.0), n.math("MULTIPLY", vi["Y"], -1.0)
    az = n.math("MULTIPLY", n.math("ARCTAN2", vx, vy), 57.29578)
    hl = n.math("SQRT", n.math("ADD", n.math("MULTIPLY", vx, vx), n.math("MULTIPLY", vy, vy)))
    dep = n.math("MULTIPLY", n.math("ARCTAN2", vi["Z"], hl), 57.29578)       # degrees below level
    # azimuth off the moon's, wrapped to -180..180
    da = n.math("SUBTRACT", az, MOON_AZ)
    da = n.math("SUBTRACT", n.math("FLOORED_MODULO", n.math("ADD", da, 180.0), 360.0), 180.0)
    # half width: 2 x tilt x tan(depression) (radians -> degrees cancel: tilt in degrees gives degrees), at least MIN
    half = n.math("MAXIMUM", n.math("MULTIPLY", n.math("TANGENT", n.math("MULTIPLY", dep, 0.0174533)), 2.0 * PATH_TILT),
                  PATH_WIDTH_MIN)
    q = n.math("DIVIDE", n.math("ABSOLUTE", da), half)          # 0 on the path's line, 1 at its side
    streaks = path_streaks(n, pos)
    rag = n.math("MULTIPLY", n.math("SUBTRACT", 0.5, streaks), PATH_EDGE_BREAK * PATH_EDGE)
    side = n.ramp(n.math("ADD", q, rag), 1.0, 1.0 - PATH_EDGE)
    # along: full from the horizon to the moon's mirror point, fading over PATH_REACH beyond it (towards the eye)
    along = n.ramp(dep, MOON_EL + PATH_REACH, MOON_EL)
    far = n.math("ADD", 1.0, n.math("MULTIPLY", n.ramp(dep, PATH_FAR_DEP, 0.0), PATH_FAR_GAIN))
    cam = n.new("ShaderNodeCameraData")
    fill = n.ramp(cam.outputs["View Distance"], PATH_FILL_DIST[0], PATH_FILL_DIST[1], PATH_FILL_NEAR, PATH_FILL_FAR)
    body = n.math("ADD", fill, n.math("MULTIPLY", streaks, n.math("SUBTRACT", 1.0, fill)))
    g = n.math("MULTIPLY", n.math("MULTIPLY", side, along), n.math("MULTIPLY", far, body))
    return n.math("MULTIPLY", g, PATH_BRIGHT)


def glint_patch(n, geo, pos):
    """The small lake's moonlight patch (GLINT_MODE "lake" / "view")."""
    # ---- the moonlight broken on the water, painted: placed by the direction the camera looks at the point
    vi = n.sep(geo.outputs["Incoming"])            # (towards the eye: the view direction is its negative)
    vx, vy = n.math("MULTIPLY", vi["X"], -1.0), n.math("MULTIPLY", vi["Y"], -1.0)
    az = n.math("MULTIPLY", n.math("ARCTAN2", vx, vy), 57.29578)
    hl = n.math("SQRT", n.math("ADD", n.math("MULTIPLY", vx, vx), n.math("MULTIPLY", vy, vy)))
    dep = n.math("MULTIPLY", n.math("ARCTAN2", vi["Z"], hl), 57.29578)       # degrees below level
    a0, a1 = GLINT_AZ
    d0, d1 = GLINT_DEP
    sa, sd = GLINT_SOFT * (a1 - a0) * 0.5, GLINT_SOFT * (d1 - d0) * 0.5
    if GLINT_MODE == "lake" and DESERT:
        # t: how far across the lake the point is along the line of sight (0 near shore, 1 far shore). The camera's
        # position is two Value nodes (glint_cx, glint_cy), set for each shot by set_shot().
        cxn = n.new("ShaderNodeValue", name="glint_cx", label="glint_cx")
        cyn = n.new("ShaderNodeValue", name="glint_cy", label="glint_cy")
        ps = n.sep(pos)
        rx, ry = n.math("SUBTRACT", ps["X"], cxn.outputs[0]), n.math("SUBTRACT", ps["Y"], cyn.outputs[0])
        dist = n.math("MAXIMUM", n.math("SQRT", n.math("ADD", n.math("MULTIPLY", rx, rx), n.math("MULTIPLY", ry, ry))), 1e-3)
        ux, uy = n.math("DIVIDE", rx, dist), n.math("DIVIDE", ry, dist)
        lcx = n.math("SUBTRACT", DESERT.lx, cxn.outputs[0])
        lcy = n.math("SUBTRACT", DESERT.ly, cyn.outputs[0])
        b = n.math("ADD", n.math("MULTIPLY", lcx, ux), n.math("MULTIPLY", lcy, uy))
        cc = n.math("ADD", n.math("MULTIPLY", lcx, lcx), n.math("MULTIPLY", lcy, lcy))
        Rw = LAKE_R
        sq = n.math("SQRT", n.math("MAXIMUM", n.math("SUBTRACT", Rw * Rw, n.math("SUBTRACT", cc, n.math("MULTIPLY", b, b))), 0.0))
        near = n.math("SUBTRACT", b, sq)
        t = n.math("DIVIDE", n.math("SUBTRACT", dist, near), n.math("MAXIMUM", n.math("MULTIPLY", sq, 2.0), 0.1))
        t0, t1 = GLINT_T
        st0, st1 = GLINT_T_SOFT
        region = n.math("MULTIPLY", n.math("MULTIPLY", n.ramp(az, a0, a0 + sa), n.ramp(az, a1, a1 - sa)),
                        n.math("MULTIPLY", n.ramp(t, t0, t0 + st0), n.ramp(t, t1, t1 - st1)))
        pa, pt, pwa, pwt = GLINT_PEAK_T
        da = n.math("DIVIDE", n.math("SUBTRACT", az, pa), pwa)
        dd = n.math("DIVIDE", n.math("SUBTRACT", t, pt), pwt)
        r2 = n.math("ADD", n.math("MULTIPLY", da, da), n.math("MULTIPLY", dd, dd))
    else:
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
    return n.math("MULTIPLY", g, GLINT_BRIGHT)


# ================================================================ world, lights, camera
def sky_colour(n, d):
    """The sky's colour (no stars, no moon) in direction d (a unit vector socket): horizon -> top, darker and more
    violet to the left, paler low under the moon. Used by the world and by the ground's air (FOG)."""
    p = n.sep(d)
    sky = n.mixc(n.ramp(p["Z"], 0.0, 0.7), S(SKY_HORIZON), S(SKY_TOP))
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
    return sky


def star_band(n, d):
    """0..1: how near direction d is to the middle line of the band of stars (STAR_BAND_*)."""
    bn = sky_dir(STAR_BAND_AZ + 90.0, STAR_BAND_TILT)
    x = n.math("DIVIDE", n.dot(d, bn), STAR_BAND_WIDTH)
    return n.math("EXPONENT", n.math("MULTIPLY", n.math("MULTIPLY", x, x), -1.0))


def star_layers(n, d):
    """The uneven stars (STAR_LAYERS) as a colour: dust, small, middle and a few big ones; many in the band and in
    loose clouds, few elsewhere; some of them warm."""
    rich = star_band(n, d)
    if STAR_CLUMPS > 0:
        cl = n.ramp(n.noise(d, STAR_CLUMP_SCALE, 3.0), 0.50, 0.75)
        rich = n.math("MAXIMUM", rich, n.math("MULTIPLY", cl, STAR_CLUMPS))
    # finer breaking up inside the rich parts, so the dust is in knots and lanes, not an even carpet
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
    sky = sky_colour(n, d)
    # stars: cool everywhere (giving way in the warm cluster), warm in the cluster; fewer near the horizon
    low = n.ramp(p["Z"], STAR_LOW_FADE[0], STAR_LOW_FADE[1])
    wd = sky_dir(WARM_AZ, WARM_EL)
    cw = n.ramp(n.dot(d, wd), math.cos(math.radians(WARM_RADIUS)), math.cos(math.radians(WARM_RADIUS * (1 - WARM_SOFT))))
    mr = 1e-3
    cool, crnd = dots(n, d, STAR_SCALE, STAR_DENSITY, (STAR_SIZE[0] * mr * STAR_SCALE, STAR_SIZE[1] * mr * STAR_SCALE, STAR_SIZE_POW))
    cool = n.math("MULTIPLY", cool, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", cw, WARM_REPLACE)))
    cool = n.math("MULTIPLY", cool, n.math("ADD", 0.35, n.math("MULTIPLY", crnd, 0.65)))
    cool_gl = n.math("MULTIPLY", cool, n.ramp(p["Z"], WATER_STAR_LOW_FADE[0], WATER_STAR_LOW_FADE[1]))
    cool = n.math("MULTIPLY", cool, low)
    warm, wrnd = dots(n, d, WARM_SCALE, WARM_DENSITY, (WARM_SIZE[0] * mr * WARM_SCALE, WARM_SIZE[1] * mr * WARM_SCALE, WARM_SIZE_POW), seed_ofs=5.0)
    warm = n.math("MULTIPLY", n.math("MULTIPLY", warm, cw), n.math("ADD", 0.4, n.math("MULTIPLY", wrnd, 0.6)))
    warmc = n.scale(S(WARM_COLOUR), n.math("MULTIPLY", warm, WARM_BRIGHT))
    if STAR_LAYERS:
        lay = n.scale(star_layers(n, d), n.math("SUBTRACT", 1.0, n.math("MULTIPLY", cw, WARM_REPLACE * 0.5)))
        stars = n.addc(n.scale(lay, low), warmc)
        stars_gl = n.addc(n.scale(lay, n.ramp(p["Z"], WATER_STAR_LOW_FADE[0], WATER_STAR_LOW_FADE[1])), warmc)
    else:
        stars = n.addc(n.scale(S(STAR_COLOUR), n.math("MULTIPLY", cool, STAR_BRIGHT)), warmc)
        stars_gl = n.addc(n.scale(S(STAR_COLOUR), n.math("MULTIPLY", cool_gl, STAR_BRIGHT)), warmc)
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
    camr, glr = lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"]
    seen = n.addc(sky, n.scale(n.addc(stars, moonc), camr))
    if WATER_STARS > 0 or MOON_IN_WATER > 0:     # the mirror: stars (and the moon's disc if asked) in reflections
        refl = n.addc(n.scale(stars_gl, WATER_STARS), n.scale(moonc, MOON_IN_WATER))
        seen = n.addc(seen, n.scale(refl, n.math("MULTIPLY", glr, n.math("SUBTRACT", 1.0, camr))))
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
    l.energy = MOON_LIGHT - (FILL_MOON_TRIM if (DESERT and FILL_LIGHT > 0) else 0.0)
    l.color = MOON_LIGHT_COLOUR
    l.angle = math.radians(MOON_LIGHT_ANGLE)
    o = link(bpy.data.objects.new("moon", l))
    o.rotation_euler = sky_dir(MOON_AZ, MOON_EL).to_track_quat("Z", "Y").to_euler()
    if hasattr(o, "visible_glossy"):
        o.visible_glossy = False           # (no hard moon blob in the mirror: the moonlight on the water is GLINT)
    if DESERT and FILL_LIGHT > 0:
        f = bpy.data.lights.new("fill", "SUN")
        f.energy = FILL_LIGHT
        f.color = FILL_COLOUR
        f.angle = math.radians(20.0)
        for nm in ("use_shadow",):
            if hasattr(f, nm):
                setattr(f, nm, FILL_SHADOW)
        if hasattr(f, "cycles") and hasattr(f.cycles, "cast_shadow"):
            f.cycles.cast_shadow = FILL_SHADOW
        fo = link(bpy.data.objects.new("fill", f))
        fo.rotation_euler = sky_dir(FILL_AZ, FILL_EL).to_track_quat("Z", "Y").to_euler()
        if hasattr(fo, "visible_glossy"):
            fo.visible_glossy = False
    if DESERT and MOON_MIRROR > 0:
        # the physical path's light: a small sun from the moon, seen only in reflections, casting nothing
        mm = bpy.data.lights.new("moon_mirror", "SUN")
        mm.energy = MOON_MIRROR
        mm.color = MOON_LIGHT_COLOUR
        mm.angle = math.radians(MOON_MIRROR_ANGLE)
        if hasattr(mm, "use_shadow"):
            mm.use_shadow = False
        mo = link(bpy.data.objects.new("moon_mirror", mm))
        mo.rotation_euler = sky_dir(MOON_AZ, MOON_EL).to_track_quat("Z", "Y").to_euler()
        for vis in ("visible_diffuse", "visible_transmission", "visible_volume_scatter", "visible_camera"):
            if hasattr(mo, vis):
                setattr(mo, vis, False)
    return o


def camera():
    c = bpy.data.cameras.new("cam")
    c.lens = CAM_LENS
    c.sensor_width = 36.0
    c.sensor_fit = "HORIZONTAL"
    c.clip_start = 0.1
    c.clip_end = 8000.0
    o = link(bpy.data.objects.new("cam", c))
    o.location = (CAM_X, 0.0, CAM_H)
    o.rotation_euler = (math.radians(90.0 + CAM_PITCH), 0.0, math.radians(-CAM_YAW))
    bpy.context.scene.camera = o
    return o


def shot_pose(name):
    """(x, y, z, yaw deg, pitch deg, s m along the route or None) of a shot."""
    if not DESERT:
        return CAM_X, 0.0, CAM_H, CAM_YAW, CAM_PITCH, None
    s, dyaw, pitch = SHOTS[name]
    s = s + DESERT.length if s < 0 else s
    x, y = DESERT.point_at(s)
    hx, hy = DESERT.heading_at(s, SHOT_LOOK_AHEAD)
    yaw = math.degrees(math.atan2(hx, hy)) + dyaw
    return x, y, DESERT.height(x, y) + CAM_ABOVE, yaw, pitch, s


def set_shot(name):
    x, y, z, yaw, pitch, s = shot_pose(name)
    o = bpy.context.scene.camera
    o.location = (x, y, z)
    o.rotation_euler = (math.radians(90.0 + pitch), 0.0, math.radians(-yaw))
    wm = bpy.data.materials.get("water")
    if wm:
        for nm, v in (("glint_cx", x), ("glint_cy", y)):
            nd = wm.node_tree.nodes.get(nm)
            if nd:
                nd.outputs[0].default_value = v
    return x, y, z, yaw, pitch, s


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
    for nm, v in (("volume_bounces", CLOUD_BOUNCES), ("volume_biased", CLOUD_BIASED),
                  ("volume_step_rate", CLOUD_STEP_RATE), ("volume_max_steps", CLOUD_MAX_STEPS)):
        try:
            setattr(c, nm, v)
        except Exception as e:
            print(f"[night_lake] cycles {nm} not set ({e})")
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
GROUND_OB = build_ground()
build_water()
build_clouds(GROUND_OB)
if BUILD_LAMP:
    build_lamp()
print(f"[night_lake] scene built in {time.time() - T0:.1f} s")

shots = [s.strip() for s in args.shots.split(",") if s.strip() and s.strip() != "map"]
for nm in shots:
    if DESERT and nm not in SHOTS:
        raise SystemExit(f"[night_lake] no shot called {nm} (have {', '.join(SHOTS)})")
out = os.path.abspath(args.out)
single = out.lower().endswith(".png")
if single and len(shots) > 1:
    raise SystemExit("[night_lake] --out is one .png but several --shots: give a folder")
out_dir = os.path.dirname(out) if single else out
os.makedirs(out_dir, exist_ok=True)

poses = {}
if DESERT:
    print(f"[night_lake] lake: middle ({DESERT.lx:.1f}, {DESERT.ly:.1f}), radius {LAKE_R}, the route meets the water at "
          f"{DESERT.shore_pt}; crest {DESERT.rim_h(0.0):.1f} m high, {DESERT.rim_dist(0.0):.0f} m from the water")
    for nm in SHOTS:
        x, y, z, yaw, pitch, s = shot_pose(nm)
        poses[nm] = {"x": round(x, 2), "y": round(y, 2), "z": round(z, 2), "yaw": round(yaw, 1), "pitch": pitch,
                     "s": None if s is None else round(s, 1),
                     "ground": round(DESERT.height(x, y), 2)}
        print(f"[night_lake] shot {nm}: s {poses[nm]['s']} at ({x:.1f}, {y:.1f}, {z:.2f}) yaw {yaw:.0f} pitch {pitch}")
    jpath = os.path.abspath(args.json) if args.json else os.path.join(out_dir, "desert_terrain.json")
    with open(jpath, "w", encoding="utf-8") as f:
        json.dump({"cfg": {k: globals()[k] for k in desert_terrain.CFG_KEYS}, "dunes": DESERT.dunes_raw,
                   "lake": {"x": round(DESERT.lx, 3), "y": round(DESERT.ly, 3), "r": LAKE_R},
                   "route_length": DESERT.length, "route": [[round(a, 3), round(b, 3)] for a, b in DESERT.route],
                   "shots": poses, "mesh": {"vertices": len(bpy.data.meshes["ground"].vertices),
                                            "faces": len(bpy.data.meshes["ground"].polygons)}}, f, indent=1)
    print(f"[night_lake] wrote {jpath}")

if args.blend:
    set_shot(shots[0] if shots else "lake")
    os.makedirs(os.path.dirname(os.path.abspath(args.blend)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    print(f"[night_lake] saved {args.blend}")

for nm in shots:
    set_shot(nm)
    path = out if single else os.path.join(out_dir, f"{args.prefix}{nm}.png")
    bpy.context.scene.render.filepath = path
    T1 = time.time()
    bpy.ops.render.render(write_still=True)
    print(f"[night_lake] rendered {nm}: {path} in {time.time() - T1:.1f} s (total {time.time() - T0:.1f} s)")
