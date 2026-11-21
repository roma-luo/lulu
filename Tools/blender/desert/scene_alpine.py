"""Chapter one, the alpine walk down to the cloud sea: the clay model (CLAY=1) and the painted version (CLAY=0).

Roma, 2026-11-18: the chapter is a high meadow -> a sea of flowers -> great snow mountains; Lulu walks DOWN from a
meadow, through a valley between alternating ridges, onto a narrowing ridge that ends in a cliff over a sea of cloud,
and jumps. The route and the end were approved on the second clay model ("目前看没有什么问题"). Then: "可以开始 apply
texture 了": materials and paint follow Docs/art/reference/target_desert_material_style.png (backlit, translucent,
saturated petals and leaves; soft gouache gradients with a few wide strokes; clean edges; dark leaves framing the light;
few, clean colours); the world follows target_desert_alpine_style.png.

Run (from the Unity project root; every path absolute):
    bash Tools/cli/blender.sh --python Tools/blender/desert/scene_alpine.py -- --out <abs>/Logs/previews/alpine
    ... --shots edge                       one camera only (fast to iterate)
    ... --set PAINT.trans=1.5 --set KUWAHARA=6     any number in the LOOK block; NAME.key sets one key of a dict
    ... --set TIME=dawn                    every shot at dawn (the shot "dawn" is always dawn)
    ... --set CLAY=1                       the clay model (pale matte grey) instead of the paint
    ... --set ASSET_FLOWER_PINK=D:/.../flower_pink.glb     a generated model instead of a placeholder
    ... --blend <abs>/04_script/blender_desert/alpine.blend      also save the scene
  then the map and the profile (system Python, reads <out>/route_data.npz written by every run):
    python Tools/blender/desert/route_plots.py <abs>/Logs/previews/alpine

Pictures: <out>/alpine_<shot>.png (clay_<shot>.png with CLAY=1).
Shots: start, follow, flowers, ridge, edge, back, wide, dawn (= start, at dawn).

How the paint works (CLAY=0; the river's "flatten" idea, Docs/art/PAINTERLY_RECIPE.md sections 7-8): every material
reads the light that falls on it (Shader to RGB of a white diffuse surface: sun, sky, cast shadows, the shade cards),
cuts it into three clean values (PAINT cut / soft, the cut pushed by a slow noise so it wanders like a brush edge), and
gives off a colour from its own palette for each value: shade, mid, lit. Flowers and leaves also read the light coming
THROUGH them (a translucent surface) and add their glow colour: backlit, they shine. A share of the real light's colour
(PAINT real) is kept, so dawn's blue light still tints everything. The ground lays wash patches (WASH: shapes with one
clean edge and one bled edge) over its palettes. Distance: every ridge has its own row of colours (LAYER_TONES), not
only fog. The compositor keeps a light air and an optional Kuwahara (KUWAHARA, px at 1920 wide).

Asset hooks: every kind of plant or stone is one collection PLACEHOLDER_<name> (flower_pink, flower_white,
flower_yellow, flower_blue, grass_tuft, broadleaf, shrub, boulder, stones, bud). Set ASSET_<NAME> to a .glb path and
that model (its meshes joined, its materials replaced by ours) is used instead of the placeholder shapes.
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
from mathutils import Matrix, Vector

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import backlit_kit as K  # noqa: E402  (the backlit study's petals, stems, blades, leaves, buds and their materials)

# ================================================================ the LOOK: every number to tune
CLAY = 0                 # 0 = the paint; 1 = everything one pale matte grey (the clay model)
TIME = "noon"            # "noon" or "dawn" for every shot; the shot "dawn" is always dawn
SEED = 7

# ---- the route (metres; +Y is forward, toward the cloud sea and the tower; the start is (0, 0) at height 0). APPROVED.
ROUTE = [(0, 0), (6, 25), (22, 60), (26, 95), (8, 128), (-20, 160), (-30, 195), (-16, 228), (8, 255),
         (16, 280), (12, 305), (6, 330), (3, 362)]
PROFILE = [(0.0, 0.0), (0.10, -2.5), (0.20, -12.0), (0.235, -13.2), (0.27, -11.6), (0.40, -16.0), (0.50, -27.0),
           (0.615, -33.6), (0.655, -32.4), (0.75, -38.0), (0.88, -46.0), (0.965, -50.0), (1.0, -48.6)]
SECTIONS = (0.40, 0.75)  # meadow until 40% of the way, flowers until 75%, then the ridge to the tip
BACK_RISE = 0.12
AXIS_SMOOTH = 55.0
FLOOR_HALF = [(0.0, 72), (0.15, 62), (0.30, 78), (0.45, 92), (0.60, 96), (0.70, 70), (0.78, 22), (0.90, 11), (1.0, 7)]
FLOOR_WOBBLE = 0.15
FLOOR_DISH = 6.0
RIDGE_CROWN = 3.0
HUMMOCK = (3.0, 40.0)
WALL_HEIGHT = (170, 380)
WALL_SCALE = [(0.0, 1.0), (0.45, 1.0), (0.66, 0.55), (0.80, 0.0)]
WALL_RUN = 380.0
WALL_CONCAVE = 2.4
WALL_BEYOND = 0.35
WALL_BEYOND_CAP = 0.8
WALL_GULLY = 0.12
RIDGE_RAMP = (0.70, 0.82)
RIDGE_SPREAD = 0.35
CLIFF = dict(depth=380.0, run=70.0)
CLEAR = (260, 700)
# The six spurs (the layers), left and right in turn, nearest first: (x, y, z root), (x, y, z toe), flank steepness
SPURS = [
    ((330, 70, 230), (75, 150, -6), 1.2),
    ((-360, 200, 260), (-85, 252, -22), 1.2),
    ((520, 360, 380), (170, 600, -40), 1.1),
    ((-720, 600, 480), (-300, 1000, -60), 1.1),
    ((980, 1100, 600), (420, 1850, -270), 1.0),
    ((-1400, 1850, 700), (-600, 2900, -270), 1.0),
]
SPUR_SHAPE = 0.75
SPUR_RUGGED = 0.22
# Peaks: (x, y, top height (absolute m), radius, kind[, shoulders]). kind: side / back / island / range.
# shoulders: [(dx, dy, height as a share of the top, radius as a share)]: a main peak with shoulders, not a needle.
PEAKS = [
    (-680, 120, 620, 430, "side"), (720, 260, 700, 480, "side"), (-980, 470, 600, 520, "side"),
    (1150, 650, 560, 560, "side"), (-1500, 900, 680, 700, "side"), (1700, 1250, 640, 700, "side"),
    (-520, -900, 800, 1100, "back", [(450, 150, 0.75, 0.6)]), (720, -1150, 950, 1200, "back", [(-500, 250, 0.72, 0.6)]),
    (0, -2300, 1550, 2000, "back", [(-1000, 250, 0.72, 0.6), (950, 400, 0.65, 0.55)]),
    (-2000, -1600, 1250, 1600, "back", [(600, 350, 0.7, 0.6)]), (2100, -1800, 1350, 1700, "back", [(-700, 300, 0.7, 0.6)]),
    (-280, 1500, 160, 450, "island", [(220, 120, 0.8, 0.6)]), (560, 2450, 380, 700, "island", [(-380, 150, 0.82, 0.6)]),
    (-1050, 3350, 520, 900, "island", [(450, -100, 0.8, 0.55), (-400, 200, 0.75, 0.5)]),
    (1450, 4300, 300, 800, "island", [(-380, 150, 0.85, 0.6)]),
    (-180, 5500, 650, 1200, "island", [(600, 200, 0.78, 0.55), (-550, -150, 0.72, 0.5)]),
    (2350, 2950, 220, 600, "island", [(300, 100, 0.8, 0.6)]),
    # the snow range (Roma 2026-11-20, direction B: "更高更宏伟", range behind the cloud sea): higher, one more massif
    # in the middle of the start view, shoulders
    (-7000, 9200, 2600, 3200, "range", [(1400, 300, 0.7, 0.6), (-1300, -200, 0.6, 0.55)]),
    (-1300, 8900, 3300, 3400, "range", [(1500, 400, 0.72, 0.6), (-1200, 300, 0.62, 0.5)]),
    (1100, 9900, 3700, 3300, "range", [(-900, 200, 0.75, 0.55), (1000, -300, 0.7, 0.5)]),
    (3400, 9300, 3500, 3400, "range", [(-1500, -200, 0.7, 0.6), (1600, 300, 0.6, 0.55)]),
    (8300, 9000, 2600, 2900, "range", [(-1300, 200, 0.68, 0.6)]),
]
# the near walls of direction B (Roma 2026-11-20 "建模型", B's layout): long crests running away from the start, a
# steep face toward the valley; root (x, y, z) high near the frame's edge, toe low in the cloud far ahead, so from the
# start a great rock wall rises out of the frame on the left, a mountain cuts in on the right, and between their
# plunging feet a V opens on the cloud sea and the snow range. (root, toe, flank steepness); cleared NEAR_CLEAR m
# (a soft ramp of the distance past the walkable floor's edge: the floor and the cliff tip stay as they are)
NEAR_WALLS = [
    ((-340, 220, 470), (-120, 1050, -170), 1.6),
    ((390, 300, 400), (170, 1000, -170), 1.6),
]
NEAR_CLEAR = (15.0, 120.0)
PEAK_POW = {"side": 1.45, "back": 1.0, "island": 1.1, "range": 1.05, "near": 1.3}   # flank shape by kind (>1 concave)
PEAK_RIDGE = {"side": 0.5, "back": 0.25, "island": 0.45, "range": 0.35, "near": 0.5}  # how much ridged noise cuts them
PEAK_RIDGE_SIZE = {"side": 0.36, "back": 0.55, "island": 0.4, "range": 0.45, "near": 0.3}
PEAK_WARP = 0.45
BASIN_FLOOR = -450.0
BASE_Y = [(-3000, 650), (-300, 380), (250, 150), (800, BASIN_FLOOR), (40000, BASIN_FLOOR)]
AMP_Y = [(-3000, 500), (250, 300), (800, 40), (40000, 40)]
BASE_SIZE = 1700.0
TOWER = dict(x=-4000.0, y=13500.0, top=3600.0, radius=40.0)   # in the gap between the first two massifs of the range
SNOW_Z = 900
SNOW_NOISE = 160
SNOW_SLOPE = (1.25, 1.9)

# ---- the cloud sea: round rolls ("一垄一垄"), warm white tops, pale blue-violet troughs, creeping up the slopes
CLOUD_SEA = dict(z=-104.0, roll=26.0, roll_size=(520.0, 150.0), swell=30.0, swell_size=1500.0, creep=22.0, glow=1.3)
PUFFS = dict(n=14, dist=(900, 5500), width=(250, 800), height=(0.14, 0.24), seed=11)
CLOUD_BANK = dict(y=6900.0, x_span=9500.0, n=16, width=(1600, 2800), height=(160, 380), z=-60.0, seed=21)   # between islands and range

# ---- the cameras (APPROVED; Lulu about 9% of the frame's height)
START = dict(s=12.0, back=13.0, h=2.6, side=-1.5, lens=22, look=(700.0, 20.0))
FOLLOW = dict(f=0.25, back=13.0, h=2.6, side=-1.5, lens=22, look=(800.0, 40.0))
FLOWERS = dict(f=0.60, back=13.0, h=1.1, side=-1.5, lens=22, look=(900.0, 110.0))   # low: the big flowers seen from below
RIDGE = dict(f=0.86, back=12.0, h=2.6, side=-1.0, lens=22, look=(1500.0, 70.0))
EDGE = dict(back=8.0, h=3.8, side=-0.6, lens=22, pitch=-5.0)
BACK = dict(back=4.0, h=2.0, lens=24, look_f=0.05, look_up=25.0, lulu_f=0.94)
WIDE = dict(pos=(250.0, 900.0, 240.0), look=(0.0, 180.0, -30.0), lens=30, fog=0.6)

# ---- the paint (CLAY=0)
PAINT = dict(full=3.0,          # the light a fully sunlit face gets (sun + sky); the cuts are shares of it
             cut=(0.22, 0.55),  # light below the first: shade; between: mid; above the second: lit
             soft=0.05,         # half width of each cut (0.01 = a knife edge, 0.15 = a smooth grade)
             edge_noise=0.18, edge_scale=1 / 9.0,   # the cuts wander by this much, in patches about 9 m across
             mid=0.5,           # where the mid value sits between shade and lit colours
             trans=1.6,         # how strongly light coming through petals and leaves adds their glow (0 = off)
             real=0.3,          # (the flat layer only) share of the real light's colour and strength kept
             rim=0.6, rim_from=0.55,   # the pale edge on the sunlit side of the ridges' silhouettes
             # Roma 2026-11-18 "为什么没有任何的影子，没有任何的渲染呢？感觉是非常的扁平": the colours above are now the
             # surfaces' own colours under real light (diffuse, sun and sky, cast shadows); the three flat values are
             # mixed in only by `flat` (0 = fully real light, 1 = the first colour version's flat paint)
             flat=0.15,
             trans_real=1.15,   # share of a petal's / blade's light that comes through it (translucency), times its own amount
             ao=0.45, ao_dist=0.8, ao_dist_ground=2.5,   # ambient occlusion: how dark the bottom of a clump goes (0 = off), how far it looks (m)
             root=0.4,         # plants: how dark at the root, going to their own colour toward the tip (0 = off)
             fill=0.35)         # clouds: pale violet fill in their shade (real light alone leaves it grey)
RAYTRACE = 1             # Eevee screen-space ray tracing and fast GI (light bouncing, contact darkening); 0 = off
SHADOW = dict(rays=2, steps=6, res_scale=1.0, sun_res=0.02, pool="1024")   # soft shadow quality; the sun's finest
# shadow texel (m: 0.001 over a 36 km scene with a low sun ran out of shadow memory and left everything in shadow);
# the shadow memory pool (MB)
WASH = dict(strength=0.8, scale=(1 / 14.0, 1 / 45.0), bleed=0.6, hard=0.05)   # the patches in the grass
GRASS_LIT = [(0.74, 0.86, 0.30), (0.62, 0.80, 0.24), (0.84, 0.90, 0.46)]   # sunlit grass: clear yellow-greens
GRASS_SHADE = [(0.10, 0.36, 0.25), (0.05, 0.25, 0.19), (0.15, 0.42, 0.31)]  # in shade: deep emerald to ink green
FLOWER_MIX = dict(pink=12, white=1.5, yellow=0.6, blue=0.5)    # shares of the flower colours
FLOWER_COLOURS = {      # (root, tip, glow when backlit, shade), as on screen
    "pink": ((0.88, 0.26, 0.46), (0.98, 0.58, 0.68), (1.0, 0.40, 0.56), (0.44, 0.08, 0.24)),
    "coral": ((0.90, 0.30, 0.25), (0.99, 0.60, 0.48), (1.0, 0.48, 0.34), (0.45, 0.12, 0.12)),
    "white": ((0.90, 0.86, 0.84), (0.99, 0.97, 0.94), (1.0, 0.97, 0.86), (0.56, 0.58, 0.70)),
    "yellow": ((0.95, 0.68, 0.18), (0.99, 0.88, 0.40), (1.0, 0.93, 0.50), (0.52, 0.40, 0.12)),
    "blue": ((0.38, 0.32, 0.80), (0.62, 0.58, 0.95), (0.74, 0.70, 1.0), (0.20, 0.16, 0.44)),
}
FLOWERS_GROUND = dict(meadow=0.35, sea=0.95, ridge=0.25, band_h=9.0, band_warp=1.8, speck=1 / 0.6, near=(30.0, 140.0))
PATH = dict(half=0.9, lit=(0.88, 0.78, 0.60), shade=(0.50, 0.44, 0.48), gaps=0.3)
ROCK_WARM = ((0.74, 0.66, 0.55), (0.40, 0.36, 0.42))   # (lit, shade)
ROCK_COOL = ((0.64, 0.62, 0.72), (0.30, 0.30, 0.46))
SNOW = ((0.98, 0.98, 0.99), (0.80, 0.87, 0.97), (0.70, 0.70, 0.88))      # lit, mid (pale blue), shade (pale violet)
CLIFF_DEEP = (0.24, 0.24, 0.44)                       # the cliffs sink into this deep blue-violet
# Every distance layer has its own colours: (lit, shade). 1-6: the spurs, nearest first; 7 side mountains; 8 the
# mountains behind the start; 9 the islands in the cloud; 10 the snow range; 11 the land between.
LAYER_TONES = {
    1: ((0.44, 0.68, 0.22), (0.04, 0.22, 0.16)),
    2: ((0.48, 0.70, 0.30), (0.08, 0.29, 0.24)),
    3: ((0.53, 0.72, 0.42), (0.18, 0.39, 0.37)),
    4: ((0.60, 0.75, 0.55), (0.27, 0.45, 0.47)),
    5: ((0.68, 0.79, 0.69), (0.39, 0.53, 0.59)),
    6: ((0.76, 0.83, 0.80), (0.51, 0.61, 0.70)),
    7: ((0.50, 0.70, 0.36), (0.08, 0.28, 0.24)),
    8: ((0.84, 0.82, 0.78), (0.46, 0.49, 0.62)),
    9: ((0.66, 0.82, 0.76), (0.36, 0.56, 0.62)),
    10: ((0.97, 0.97, 0.98), (0.74, 0.78, 0.92)),
    11: ((0.55, 0.72, 0.48), (0.22, 0.40, 0.40)),
}
LAYER_RIM = (0.95, 0.97, 0.80)
PLANT = {   # (lit, shade, glow when backlit), as on screen
    "stem": ((0.62, 0.82, 0.30), (0.10, 0.32, 0.20), (0.82, 0.96, 0.42)),
    "grass": ((0.66, 0.84, 0.30), (0.09, 0.31, 0.21), (0.84, 0.97, 0.44)),
    "broadleaf": ((0.20, 0.42, 0.24), (0.03, 0.13, 0.10), (0.38, 0.60, 0.26)),
    "bud": ((0.60, 0.10, 0.18), (0.24, 0.03, 0.08), (0.90, 0.28, 0.30)),
    "shrub": ((0.30, 0.54, 0.26), (0.06, 0.22, 0.16), (0.50, 0.72, 0.30)),
}
CLOUD_PAINT = dict(lit=(1.0, 0.97, 0.92), mid=(0.93, 0.91, 0.95), shade=(0.74, 0.72, 0.88), trough=(0.76, 0.80, 0.93),
                   cut=(0.08, 0.22))     # clouds take less light to be lit (they shade themselves)
TRAIL_ON = 0             # Roma 2026-11-18 "我不想要那条路径……全部都是草": 0 = no path on the ground at all
TRAIL = dict(width=1.5, lift=0.04, grey=0.40, stop=7.0, ragged=0.45)

# ---- plants and stones near the cameras (placeholders; ASSET_* swaps in generated models)
ASSET_FLOWER_PINK = ""
ASSET_FLOWER_WHITE = ""
ASSET_FLOWER_YELLOW = ""
ASSET_FLOWER_BLUE = ""
ASSET_GRASS_TUFT = ""
ASSET_BROADLEAF = ""
ASSET_SHRUB = ""
ASSET_BOULDER = ""
ASSET_STONES = ""
ASSET_BUD = ""
NEAR_PLANTS = dict(shots=("start", "follow", "flowers", "ridge", "edge"), per_shot=9000, dist=(4.0, 70.0),
                   flower_h=(0.35, 0.75), grass_h=(0.35, 0.8), grass_share=0.8, grow=60.0, band_follow=0.15)
SHRUBS = dict(per_shot=40, dist=(10.0, 140.0), size=(1.0, 2.0), height=(0.9, 1.8), shots=("start", "follow"))
BOULDERS = dict(n=70, f=(0.0, 0.48), band=(-25, 45), size=(1.2, 4.5), seed=5)
FRAME = dict(leaves=34, buds=8, big_flowers=3, dist=(0.8, 3.0), leaf_h=(0.5, 1.0), big_h=(1.2, 1.8),
             shots=("start", "follow", "flowers", "ridge"))
FRAME_BIG = {"flowers": (1.9, 2.8)}      # per shot: big flowers taller than Lulu
RISES = {"start": [(0.18, 30, 14, 3.6)], "follow": [(0.86, 28, 14, 3.8)]}
SHADE_CARDS = {"start": [(0.15, 22, 26), (0.85, 110, 55)], "follow": [(0.2, 24, 26), (0.8, 120, 50)],
               "flowers": [(0.15, 26, 26), (0.75, 120, 50)], "ridge": [(0.2, 60, 40)],
               "edge": [(0.3, 500, 120), (0.75, 1300, 260)],     # shadows on the cloud sea
               "back": [(0.4, 120, 40)]}           # (fx, depth, radius): one near block of shade and one farther
SHADE_HEIGHT = 250.0
SHADE_CARDS_ON = 0       # the cards (and any caster high above, like the cumulus) put the WHOLE valley in shadow
                         # under a low sun in Eevee; off. Cloud shadows come from CLOUD_SHADOW instead
CLOUD_SHADOW = dict(on=1, scale=1 / 320.0, cover=0.12, soft=0.06, tint=(0.36, 0.44, 0.62), height=300.0)
LULU_CLEAR = 2.0         # m: no tall grass or flowers right round Lulu's feet (a small round patch, not a strip),
                         # so her shadow shows on the ground
# a soft pattern of big shadow shapes on the land and the plants (projected along the sun from `height` m), darkening
# and cooling their own colour by `tint`: cover = how much is in shadow (0..1), soft = width of the soft edge

# ---- clouds (metaballs). CLOUDS: (fx, fy of the base, depth m, width m, height m) in the START camera's frame
CLOUDS = [
    (0.10, 0.36, 1100, 500, 150),
    (0.90, 0.38, 1500, 650, 190),
    (0.25, 0.20, 4200, 1800, 1000),
    (0.80, 0.16, 5200, 2300, 1300),
    (0.03, 0.04, 2600, 1400, 900),
]
CLOUD_RES = 1 / 38.0
CLOUD_LUMPS = 0.07
CLOUD_EDGE = 0.35
CLOUD_GLOW = 0.6         # clay clouds only
CLOUD_CASTS = False      # the big cumulus sit on the line to a low sun: their shadows covered the whole valley.
                         # Cloud shadows come from SHADE_CARDS instead (placed where each shot needs them)

# ---- the air and the paint's finish
FOG = 1.0
FOG_NEAR = 60.0
FOG_FAR = 14000.0
FOG_MAX = 0.32           # the paint (the layers carry the distance; the air only softens)
FOG_MAX_CLAY = 0.72
KUWAHARA = 3             # px at 1920 wide (was 9: it wiped out the shadows and the fine light). 0 = off
KUWAHARA_SHARP = 0.5     # 0 soft .. 1 crisp strokes
BLOOM = 0.12
DOF_FSTOP = 2.2
SAMPLES = 32
MAP = dict(x=(-460.0, 460.0), y=(-160.0, 560.0), px=1.0)

CLAY_GREY = 0.62
CLAY_SNOW = 0.86
CLAY_CLOUD = 0.9
CLAY_DARK = 0.12
CLAY_LULU = (0.75, 0.45, 0.25)

# ---- light only (the time of day changes nothing else). The sun stands in front, a little to the right: the flowers
# and grass are backlit. sky = the sky's light on the scene; sky_show = how bright the sky itself looks.
NOON = dict(sun_az=-35.0, sun_el=46.0, sun_colour=(1.0, 0.95, 0.85), sun=9.0, sun_angle=1.0,
            sky_horizon=(0.97, 0.95, 0.88), sky_mid=(0.80, 0.88, 0.96), sky_zenith=(0.58, 0.74, 0.93), sky=1.2,
            sky_show=2.5, exposure=-1.35, air=(0.86, 0.90, 0.95), shade=1.0, mist=0.0,
            sky_show_clay=3.2, exposure_clay=-1.45, air_clay=(0.76, 0.82, 0.92))
# (the first colour version had exposure 0 and sky_show 1.0: everything was its own light; now the surfaces are lit)
DAWN = dict(sun_az=-150.0, sun_el=2.5, sun_colour=(1.0, 0.62, 0.52), sun=3.5, sun_angle=1.0,
            sky_horizon=(0.62, 0.74, 0.93), sky_mid=(0.36, 0.52, 0.86), sky_zenith=(0.16, 0.26, 0.62), sky=1.1,
            sky_show=2.0, exposure=-1.3, air=(0.56, 0.68, 0.90), shade=0.0, mist=0.0012,
            sky_show_clay=1.3, exposure_clay=-0.9, air_clay=(0.56, 0.68, 0.90))
MIST = dict(z0=-30.0, z1=30.0, scale=1 / 140.0, colour=(0.62, 0.74, 0.95), glow=0.04)

# ================================================================ ENGINE='cycles': the backlit recipe (study_backlit.py)
# Roma 2026-11-19, on the backlit study: "相对来说是对了的……光影上面来说是好很多的……下面还可以更暗……你试一下把这个光影
# apply 到实际场景中". With ENGINE='cycles' the shots start, follow, flowers, ridge, edge are rendered in Cycles with
# the study's thin translucent flowers (backlit_kit.py), the sun ahead of the walk, low cameras and a dark near frame.
# ENGINE='eevee' is the earlier painted version (kept runnable, not maintained).
ENGINE = "cycles"
CY = dict(width=1316, samples=128, denoise=1, clamp_indirect=5.0, transparent_bounces=32, prefix="backlit")
# the sun stands ahead of the walk (az: degrees right of +Y, the way down the valley), so we look into the light
BL_SUN = dict(az=35.0, el=36.0, strength=3.2, angle=4.0, colour=(1.0, 0.97, 0.90))
# the mountains' own colours in Cycles: the base (grass low, warm rock on the steep, snow high) tinted layer_k toward
# their layer's tones (LAYER_TONES), lit tone on the faces toward the sun, shade tone on the faces away (shade_k of it)
BL_TONE = dict(layer_k=0.6, shade_k=0.25, nl=(-0.15, 0.45), snow_z=470.0,   # (shade_k 0.7: near-black navy)
               fill=0.3, fill_d=(150.0, 1500.0), fill_col=(0.86, 0.80, 1.0), rock_keep=0.8)   # fill 0.45: flat
BL_FILL_SOCK = []
# shadow-only cards high over the land (the cloud shadows), per shot: (fx across the frame, depth m, radius m)
BL_SHADE_CARDS = {"start": [(0.22, 45, 16), (0.85, 95, 28), (0.45, 230, 55)],
                  # (three cards, as before: the card shapes are drawn in order, so the flowers shot's stay the same)
                  "follow": [(0.02, 20, 3), (0.98, 26, 4), (0.65, 230, 35)],
                  "flowers": [(0.1, 45, 14), (0.9, 70, 22), (0.5, 260, 60)],
                  "ridge": [(0.2, 30, 10), (1.0, 80, 60), (0.75, 600, 150)],
                  "edge": [(0.3, 500, 120), (0.75, 1300, 260), (1.0, 70, 55)]}
BL_SHADE_ON = 1
# ---- the mountains' structure (Cycles; Roma 2026-11-19 "山脉它也要很细节，要配合它这个光影去说话"). Only where
# the ground is not walkable (the mountains, the valley walls beyond wall_from m from the floor's edge).
# ridges: (min, max) main ridges from each summit; ridge_amp: how deep the faces between them sink; gully_w / _l:
# the gullies' spacing across and their length down the slope (m); amp: detail height (m, x relief/900 m);
# crest: size (m) of the warped ridged crests; terrace: share of mountains with ledges, step (m), terrace_p (>1 = flat
# ledges, steep risers); far_step: the far mesh's grid step (m) away from the valley (was 240)
MTN = dict(on=1, ridges=(3, 5), ridge_amp=0.35, ridge_sharp=2.0, gully_w=170.0, gully_l=520.0, amp=55.0,
           gully_k=0.9, crest=420.0, crest_k=0.6, warp=260.0, terrace=0.45, step=90.0, terrace_p=1.7,
           wall_from=(14.0, 60.0), far_step=40.0, far_grow=1.02,
           # the surface (albedo; the light does the rest): rock where the slope is steep (N.z below rock_nz),
           # in blocks (Voronoi cells, block m) of four colours, banded along a tilted plane (strata m)
           rock_nz=(0.80, 0.70), block=110.0, strata=70.0, strata_tilt=(0.75, 0.30, 1.0), strata_k=0.14,
           rock_cols=[(0.68, 0.55, 0.44), (0.72, 0.43, 0.32), (0.60, 0.53, 0.52), (0.55, 0.47, 0.57)],
           scree_col=(0.64, 0.60, 0.55), grass_col=(0.42, 0.58, 0.20), grass_col2=(0.30, 0.46, 0.18),
           grass_top=320.0, grass_tongue=220.0,      # grass up to grass_top m (abs), climbing grass_tongue m up gullies
           snow_col=(0.97, 0.97, 0.98), snow_streak=320.0, snow_nz=0.68, outcrop=0.25)   # 0.55: all snow; 0.8: none
MTN_ON = 0
# the far scenery's level of detail: "hi" (this file's full detail), "bake" (cut, decimate and bake the game version
# into BAKE_DIR, no render), "game" (render with the game version: low meshes + baked maps). GAME_PARTS: which parts
# the game version replaces ("mountains", "clouds" or both)
MOUNTAIN_LOD = "hi"
# MOUNTAIN_LOD='model' (Roma 2026-11-20 "建模型"): the mountains become one object each with its own baked painted
# texture (model_bake.py). MODEL: bake = 1 bakes (needs the MATTE paintings), 0 loads the pieces and images saved by
# the last bake; samples per bake; fallback = the procedural colour's light where no painting reaches (amb, sun);
# budget per kind: (triangles, texture px). MOUNTAIN_SHADE: 'painted' (camera rays see the texture as it is) or 'lit'
# (the texture is a diffuse colour the scene's light shades again)
MOUNTAIN_SHADE = "painted"
PLANTS = 1               # 0: no flowers, grass or near frame at all (the bake run: memory)
# ---- the near walls as real rock (Roma 2026-11-20 on the painted side view: "你这个现在是生成的图片吗？这样不行啊！
# 我觉得你还不如你原来的模型"; wall_rock.py). MOUNTAIN_LOD='model' only; on=0 = exactly the painted pieces as before.
WALL = dict(on=1,
            kinds="nearwall,wall,spur,side,back,land",   # (the lead: every piece one sees turning sideways or back) which terrain pieces become rock (the bake's kinds)...
            reach=2500.0,                # ...if they come within this many m of the walk (far spurs stay painted)
            edge_rings=3,                 # vertex rings over which the carving fades out at the mesh's open edges
            floor_nz=0.6,                 # floor faces steeper than this (normal z) become rock too (the tip's cliffs)
            floor_subdiv=0,               # 1: the floor gets the same subdivision, so it meets the rock without gaps
                                          # (untested: the run with it was killed for low memory; 0 leaves small
                                          # saw-tooth notches where the rounded rock meets the floor at the cliff tops)
            lip_min=0.8,                  # m: no ledge rise or lip narrower than this (finer: a torn fringe up close)
            # the form (m). tilt: the bedding plane's normal (None = MTN strata_tilt); warp: how far the layers
            # wander (m) over warp_size; step: (major, minor) layer thickness; amp: how far a hard layer stands out
            tilt=None, warp=6.0, warp_size=160.0, step=(34.0, 9.0), amp=(7.0, 1.8),
            hard_share=0.45,              # share of the layers that are hard (ledges); the rest sink in by soft_k x amp
            soft_k=0.35, ledge_rise=0.12, ledge_lip=0.03,   # (0.3 / 0.06 and softer: melted wax)   # a ledge: rises over ledge_rise of the layer, lip at the top
            gully=(34.0, 360.0), gully_sharp=0.88, gully_detail=0.0, amp_gully=3.0,   # gullies: (spacing, length down
            # the face) m, how sharp, noise detail (0 = smooth, no worm blobs), depth m
            buttress=(120.0, 450.0), amp_buttress=5.0,            # broad ribs: (spacing, length) m; height
            steep_nz=(0.6, 0.88),      # normal z: below the first fully steep (carved), above the second gentle
            gentle_k=0.2,               # how much of the carving the gentle slopes keep
            form=1.0,                     # all of the carving x this (0 = the smooth source terrain)
            subdiv="CATMULL_CLARK", levels=2, dice=2.0, offscreen=6.0, max_subdiv=10, max_disp=20.0, bump=1,
            # the colour (as on screen; the scene's light does the shading)
            rock=((0.80, 0.60, 0.42), (0.74, 0.48, 0.34), (0.74, 0.68, 0.64)),   # per major layer: ochre, rust, sand
            rock_light=(0.88, 0.76, 0.58),  # the hard layers' pale band
            hard_light=0.45,             # how far hard layers go toward rock_light
            minor_vary=0.12,            # +- brightness per minor layer
            gully_col=(0.50, 0.46, 0.52), gully_dark=0.3,         # the gullies' darker, cooler rock
            snow=(0.97, 0.96, 0.94),
            snow_z=190.0, snow_nz=(0.42, 0.66),         # snow on faces turned up above this height (abs m)
            ledge_snow_z=9000.0, ledge_nz=(0.3, 0.6),     # snow on the hard ledges' tops above this
            gully_snow_z=9000.0, # (9000 = off, both: thin worm lines of snow)                        # snow down the gullies above this
            snow_noise=90.0, snow_noise_size=120.0,      # the snow lines wander by +- this (m) over this size
            grass=(0.50, 0.64, 0.28),     # grass up the slopes (the foot takes the meadow's BLADE ground colours)
            grass_nz=(0.70, 0.77), grass_top=120.0, grass_noise=60.0,  # grass on slopes gentler than this, below this
            foot_z=(10.0, 70.0),          # abs m: below the first the grass is the meadow's colour, above the second grass
            foot_emit=0.3,                # the foot grass's unlit share (None = BLADE ground_emit, 0.75: a sunlit slope
                                          # facing the camera then glowed as a flat pale-green sticker)
            # the shade: an unlit share of the colour (like the grass's ground_emit), tinted, and a sky fill
            emit=0.14,               # rock's unlit share (0 = only real light: the shade goes near black)
            snow_emit=0.25,
            shade_tint=(0.34, 0.38, 0.95),  # the unlit share x this: the shade's cool blue-violet
            fill=0.2, fill_col=(0.50, 0.58, 1.0),    # sky fill: emission x colour x this, more on faces turned up
            air=1,                        # 1: the far air (K.AIR) like everything else
            haze=0)                       # 1: also the low yellow-green glow toward the sun (K.HAZE): fogged the walls
MODEL = dict(bake=1, samples=4, dir=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "..",
                                                                  "blender_desert", "model")),
             # where no painting reaches: the paintings' palette, (lit, shade) as on screen, split at cut (n.l)
             palette=dict(cut=(-0.05, 0.4), rock=((0.74, 0.58, 0.46), (0.46, 0.44, 0.56)), rock2=(0.62, 0.42, 0.34),
                          rock_light=(0.86, 0.76, 0.64), strata=45.0, strata_k=0.45,
                          grass=((0.52, 0.64, 0.28), (0.24, 0.38, 0.32)), grass_top=330.0,
                          snow=((0.97, 0.95, 0.92), (0.72, 0.76, 0.92)), cloud=((0.98, 0.96, 0.94), (0.80, 0.80, 0.93))),
             cover=(0.0, 0.5), sea_near=3000.0, zmin=-185.0, margin=24,
             budget={"wall": (40000, 4096), "nearwall": (40000, 4096), "spur": (12000, 2048), "side": (8000, 2048),
                     "back": (6000, 1024), "island": (6000, 2048), "range": (20000, 2048), "land": (2000, 512),
                     "near": (8000, 2048), "sea_near": (30000, 4096), "sea": (10000, 2048)})
GAME_PARTS = "mountains,clouds"
BAKE_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "..", "blender_desert", "bake"))
# the budgets: (triangles, texture px) per kind of piece; land = 5 km tiles of the ground between the mountains
LOD_BUDGET = {"wall": (10000, 2048), "spur": (3500, 1024), "side": (3000, 1024), "back": (1500, 512),
              "island": (2500, 1024), "range": (3500, 2048), "land": (500, 512),
              "cumulus_big": (3000, 1024), "cumulus": (1800, 1024), "streak": (500, 256), "puff": (300, 256),
              "sea_near": (16000, 2048), "sea": (8000, 1024)}     # (cumulus 1500 tris: facets showed)
# ---- the far scenery PAINTED (Roma 2026-11-19, on two repaint tests: "B，继续出图吧"; far_matte.py has the method).
# FAR_MODE 'geo' = the procedural mountains, clouds and tower (as before); 'matte' = matte paintings projected from a
# few fixed viewpoints (MATTE views) onto the far terrain and the cloud sea, for camera rays only (shadows and bounce
# light still come from the geometry, so the foreground is lit exactly as in 'geo'); the clouds and the tower are then
# hidden from the camera (they are in the paintings) and the sky is the first view's painted plate.
# The work flow: --canvas s,e (renders canvas_<v>.png/_mask.png/_depth.npy/.json into MATTE src) -> paint them
# (Tools/concepts/desert_matte_r<N>.json) -> python Tools/blender/desert/matte_prep.py (-> MATTE tex) -> FAR_MODE=matte.
# views: which projectors, in priority order; per view: shot (its position) + dh (m up), or f (share of the route) + h;
# yaw (deg added), pitch, lens (mm; 14 = 104 x 72 deg). tol: depth test (relative, m); fade: the frame's soft edge
# (share); graze: |cos| below which a face is too oblique to take a projection; q: a projector is used fully while it is
# within q[0] x the distance of the closest one that sees the point, not at all past q[1]; sky_fade: the plate's soft
# edge; debug=1 tints each projector (s red, m green, e blue) and shows magenta where none sees the ground.
FAR_MODE = "geo"
_W12 = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "..", ".."))
# Round two (Roma 2026-11-20 "建模型啊……直接搭 Blender 吧"): the mountains are models; the paintings are projected and
# then BAKED into each mountain's own UV texture (MOUNTAIN_LOD='model', model_bake.py). The views: s (start, forward),
# e (cliff tip, forward), k (mid-route, looking back up the valley), o (high overview from the right); plate_d is off
# (every mountain is geometry; the sky plate holds only the sky and the painted clouds). pitch None = the shot's own.
MATTE = dict(views="s,e,k,l,r,m2,o", src=os.path.join(_W12, "01_source", "generated", "scenes", "desert", "model"),
             tex=os.path.join(_W12, "04_script", "blender_desert", "model", "matte"), canvas=(2752, 1536),
             depth=(1032, 576), canvas_samples=128,
             s=dict(shot="start", dh=0.0, yaw=0.0, pitch=4.0, lens=14.0),
             m=dict(f=0.50, h=4.0, yaw=0.0, pitch=2.0, lens=14.0, look=(900.0, 110.0)),
             e=dict(shot="edge", dh=0.0, yaw=0.0, pitch=-6.0, lens=14.0),
             k=dict(shot="turn_back", dh=1.0, yaw=0.0, pitch=8.0, lens=14.0),
             o=dict(shot="overview", dh=0.0, yaw=0.0, pitch=None, lens=18.0),
             # round three (the lead, 2026-11-20: turn_side's wall was only palette colour; nobody had painted the
             # walls from the side): l = the start, turned left like turn_side, looking up the wall; r = mid-route,
             # turned right to the right-hand walls; m2 = mid-route, turned left (only if its canvas shows a gap)
             l=dict(shot="turn_side", dh=0.2, yaw=0.0, pitch=14.0, lens=14.0),
             r=dict(f=0.5, h=2.0, side=90.0, pitch=12.0, lens=14.0),
             m2=dict(f=0.5, h=2.0, side=-90.0, pitch=12.0, lens=14.0),
             # graze 0.03..0.15 (round one) let ground views smear along faces seen edge-on (streaks from above);
             # fill (no-projector faces take the nearest projector's paint ignoring occlusion) smeared everything
             # the ground views cannot see: off now (k and o cover those; the bake fills the rest from the procedural
             # colours, matched to the paintings)
             # res: a projector fades out where its texel is res[0]..res[1] x a screen pixel seen from the walk
             tol=(0.02, 4.0), fade=0.02, graze=(0.18, 0.4), q=(1.5, 2.2), sky_fade=0.3,     # (0.04: a slanted bright band in the sky when the player turns right)
 debug=0, fill=0, res=(4.0, 8.0),
             # past the cliff tip (far_from: m beyond the tip's y, a soft band) the projectors are taken in order_far
             # (the cloud sea and the islands are the edge's picture); farther than plate_d m from the first view,
             # everything is the sky plate (round one; off now)
             order_far="e,s,o,k", far_from=(150.0, 600.0), plate_d=(1e9, 2e9))
LOD_SEA_NEAR = 3000.0    # the cloud sea is cut in two: a detailed square +- this (m) round the tip, and the rest
LOD_ZMIN = -175.0        # faces wholly below this (under the cloud sea) are left out of the game version
# the white tower (Cycles): the only landmark; top well above the snow range in angle, little air on it
BL_TOWER = dict(top=6800.0, radius=45.0, air_k=0.35, glow=0.8)
# the world: what the camera sees (the sky, brighter and warmer toward the sun's side of the horizon) and what
# lights the scene (dim sky; a glow from the sun's side of the horizon, which the petals in shade let through)
BL_SKY = dict(horizon=(0.95, 0.94, 0.88), mid=(0.74, 0.85, 0.95), zenith=(0.42, 0.62, 0.90), mid_el=0.22, top_el=0.8,
              sun_glow=(1.0, 0.97, 0.88), sun_glow_amt=0.45, sun_glow_w=0.5, show=1.0,
              light_low=(0.30, 0.34, 0.24), light_top=(0.60, 0.76, 0.90), light=0.55,
              back=3.0, back_col=(0.78, 0.90, 0.50), back_el=0.35)
# the air near the ground cameras: a box of thin, forward-scattering yellow-green haze (density <= 0: none)
# back < 0: the box starts that far AHEAD of the camera (the near frame stays clear and dark)
BL_FOG = dict(density=0.0, colour=(0.80, 0.88, 0.50), aniso=0.55, length=45.0, width=60.0, height=8.0, back=-4.0,
              shots=("flowers",))      # (a long box veiled the mountains in yellow-green and grained them)
# the far air (compositor, by depth, log): 0 at `near` m, `max` at `far` m
BL_AIR = dict(colour=(0.82, 0.89, 0.95), max=0.55, near=100.0, far=15000.0)
BL_EXPOSURE = 0.0
# ---- dawn (dawn.py). BL_TIME 'day' (as approved) or 'dawn': Roma "清晨没有光线，天还是蓝的" / "蓝色应当只是清晨的样子";
# his picture of it is round_5/03 (blue hour: no sun in the valley, blue-violet air, glowing fog between the ranges,
# one warm touch on the highest peak). Colours as on screen.
BL_TIME = "day"
# the snow range painted AT dawn (Roma approved one 2K picture, 2026-11-20; desert_matte_r11.json): the pieces named
# here get their own dawn texture, baked from the dawn painting of view s (matte_dawn/matte_s.png). bake=1 bakes them
# (run: --no-render --set PLANTS=0 --set MODEL.bake=0 --set DAWN_PAINT.bake=1 --set MATTE.views=s
#  --set "MATTE.tex=<w12>/04_script/blender_desert/model/matte_dawn"); with BL_TIME=dawn and the textures there, the
# pieces show the dawn texture where the painting reached (coverage map) and the graded daylight one elsewhere
DAWN_PAINT = dict(bake=0, pieces="range_,island_", tex="tex_dawn")
BL_DAWN = dict(
    sun=1.3, sun_col=(0.70, 0.86, 1.0),    # the sun's strength (day 3.2) and colour: almost off, same direction
    # (the lead's tuning, 2026-11-20, against round_5/03: the first values read grey-violet with near-black grass and
    # warm beige walls; bluer and stronger sky light, a more saturated tint, less desaturation)
    sky=dict(horizon=(0.74, 0.76, 0.95), mid=(0.50, 0.58, 0.93), zenith=(0.30, 0.40, 0.82),   # the sky the camera sees
             sun_glow=(0.92, 0.82, 0.92), sun_glow_amt=0.18,                                # a faint brighter horizon
             light_low=(0.14, 0.20, 0.50), light_top=(0.28, 0.40, 0.95), light=1.3,         # the sky's light on the scene
             back=1.6, back_col=(0.50, 0.72, 1.0)),                                       # the horizon glow behind the
             # flowers (day: 3.0 yellow-green): now weak and blue
    exposure=0.4,                                # stops added to the film (the dawn is dimmer)
    # every self-lit colour (the unlit shares of ground, rock, stones, plants; the painted far mountains and cloud sea;
    # the tower; Lulu's rim; the clouds' edges ...) goes through one grade:
    unlit_desat=0.3,                             # share of its saturation taken out
    unlit_tint=(0.45, 0.60, 1.0),                # then x this cool blue
    unlit_k=0.86,                                # then x this (darker; 0.62-0.72: the grass went near black)
    sky_desat=0.4, sky_tint=(0.80, 0.82, 1.0),   # the camera's sky (the painted plate and clouds): the same, lighter
    # the warm touch: faces above peak_z (abs m; the line wanders by peak_noise over peak_noise_size) turned toward
    # warm_dir (az deg from +Y, el deg; facing measured warm_face[0]..[1]) get peak_col
    peak_z=(1800.0, 2700.0), peak_noise=200.0, peak_noise_size=700.0,
    warm_dir=(70.0, 8.0), warm_face=(0.3, 0.7),
    peak_col=(1.0, 0.74, 0.62),
    peak_paint=0.9, peak_k=1.0,                  # painted (self-lit) surfaces: share pushed to their own colour x peak_col
    peak_add=0.6,                                # lit surfaces (the rock models): warm light added x this
    # the valley fog (camera rays, in every material): fog_col mixed in from fog_d[0] to fog_d[1] m (log), up to fog,
    # thinning between fog_z[0] and fog_z[1] (abs m) of the surface's height
    # the layers (dawn.surface_group): shade = how far things from shade_d[0] to shade_d[1] m sink toward shade_col (the
    # near walls: the darkest shapes); mist = a pale low mist from mist_d m, only on surfaces between mist_z (abs m:
    # full below the first, none above the second): the valley floor and the walls' feet; sun_angle: the (weak) sun as
    # a very wide soft glow (deg), for form shading without hard shadows
    shade=0.42, shade_col=(0.10, 0.15, 0.42),   # (0.62: the walls went flat, no strata, in turn_side and turn_back)
 shade_d=(40.0, 400.0), shade_out=(1500.0, 6000.0),   # (shade_out: it
    # fades again between these distances, so the far range is lighter than the walls)
    mist=0.6, mist_col=(0.66, 0.80, 1.0), mist_d=(120.0, 900.0), mist_z=(-60.0, 140.0), sun_angle=40.0,
    fog=0.75, fog_col=(0.62, 0.78, 1.0), fog_d=(250.0, 8000.0), fog_z=(-150.0, 1400.0),
    air_col=(0.66, 0.74, 0.96), air_near=800.0, air_max=0.35,   # the far air already in the shaders (K.AIR)
    # the pieces painted AT dawn (DAWN_PAINT): how much of their dawn texture is left as painted (1 = untouched by the
    # grade above and by the warm peak add; 0 = graded like the daylight paintings); the shade, mist and fog still apply
    painted_dawn=0.5)   # the far air already in the shaders (K.AIR): recoloured
# clouds against the light: self_shadow = a second sun lights only the clouds and only they shadow it (light
# linking), so their sides toward us are in their own shade and the thin edges glow; the main sun skips them
BL_CLOUD = dict(self_shadow=0, trans=0.1, fill=0.18, fill_sea=0.25, sun2=1.6, albedo=0.88,
                edge=0.6, edge_from=0.5, edge_col=(1.0, 0.97, 0.88),      # the thin edge toward the sun, lit through
                sea_glow=1.3, sea_from=0.5, sea_col=(1.0, 0.95, 0.84),  # the cloud sea's rolls toward the sun
                sea_trough=0.9)                                           # how blue-violet its troughs go
# the clouds (Cycles): in the approved start camera's frame (fx, fy, depth m, width m, height m, kind); the tower
# stands at fx ~0.36 there, so nothing big sits over 0.28..0.44
BL_CLOUDS = [(0.10, 0.30, 4800, 2600, 1100, "cumulus"), (0.80, 0.30, 7500, 3600, 1500, "cumulus"),
             (0.58, 0.36, 3000, 1100, 450, "cumulus"), (0.97, 0.34, 1600, 800, 330, "cumulus"),
             (0.22, 0.12, 4000, 1800, 120, "streak"), (0.66, 0.10, 5000, 2400, 130, "streak"),
             (0.50, 0.22, 6000, 2600, 110, "streak")]
# bands across mountains at the waist: (x, y, z of the band's base, width, height), world metres
BL_CLOUD_BANDS = [(-1050.0, 3350.0, 160.0, 1700.0, 70.0), (-180.0, 5500.0, 210.0, 2300.0, 90.0),
                  (720.0, 420.0, 300.0, 900.0, 45.0), (-980.0, 620.0, 270.0, 1000.0, 50.0)]
# the cumulus' make-up: metaball resolution (x width), base row, big lobes (count, radius x width), small lobes,
# streak ellipsoids, the lumpy displacement (x width)
BL_CLOUD_SHAPE = dict(res=1 / 40.0, base_n=5, lobes=(3, 4), lobe_r=(0.17, 0.24), small_n=10, streak_n=7, lumps=0.06,
                      lump_size=0.035, streak_z=0.25)   # streak_z: the streaks' thickness (ellipsoid z)
# the cloud sea's shape in Cycles: heaped round puffs. octaves: (cell m, radius x cell, height m, seed, y stretch);
# drop: the base below CLOUD_SEA z; the puffs flatten by far_flat between fade[0] and fade[1] m from the tip;
# trough: the height span the material's blue-violet valleys are mapped over
BL_SEA = dict(octaves=[(320.0, 0.8, 62.0, 600, 1.4), (120.0, 0.8, 18.0, 610, 1.2), (45.0, 0.75, 5.0, 620, 1.0)],
              drop=66.0, fade=(1500.0, 9000.0), far_flat=0.8, shadow=1, trough=60.0)   # (34 m on 460: read flat)
BL_KUWAHARA = 6          # px at 1316 wide (the study's); 0 = off
BL_KUWAHARA_SHARP = 0.6
BL_BLOOM = 0.0
# the ground under the grass near the cameras: dark (the gaps between the tufts); lit washes far away
BL_BOULDER = dict(on=1, col=(0.74, 0.62, 0.52), col2=(0.70, 0.66, 0.64), emit=0.3, shade_tint=(0.55, 0.60, 0.95))
BL_GROUND = dict(near=(0.30, 0.46, 0.15), near_d=(250.0, 700.0),   # (25, 90: past 90 m the bare floor was dark violet
                 # wherever no shot had scattered grass, i.e. whenever the player turns)
 ao=0.15, wash=0.5,   # (0.10,0.17,0.06): black holes
                 as_grass=1)       # 1: near the cameras the ground takes BLADE ground / ground2 (the grass melts into it)
BL_GRASS_SHADOW = 0      # 0: the grass casts no shadows (its feet and the ground are one even colour field)
# the low flowers shot's near frame, softened (Roma 2026-11-19 "改"): its near leaves were near black and its buds a
# dark crimson, the only big darks left. leaf_light: every near leaf is at least this lit (0 dark .. 1 lit through);
# bud_shade: the buds' thickness x this (thinner = light comes through)
BL_FRAME_SOFT = dict(leaf_light=0.9, bud_shade=0.1)     # (0.35 with the crimson buds: still maroon lumps)
BL_FRAME_STRIP = 0     # 0: no strip of dark pointed blades along the bottom of the walking shots ("很硬很尖")
# the lit crests of the mountains and ridges (painted: the silhouette where the slope turns up to the sun)
BL_RIM = dict(amt=0.5, **{"from": 0.55}, colour=(0.92, 0.96, 0.72), snow=(1.0, 0.98, 0.92))
# the cameras: Lulu `back` m ahead along the route, the camera h m above the ground, pitch degrees (+ up),
# side m to the right; yaw aims at the cloud sea `look` = (m past the tip, height above the cloud) unless yaw_off
BL_CAMS = {
    # on the downslope after the hump (f 0.655): the stand falls away ahead, so the cloud sea shows above it
    # free: the camera is `back` m behind Lulu on her line toward `look` (the route turns 45 deg here: behind her
    # along the route the camera faced the valley wall); view_off turns that line, yaw_lulu puts her off centre
    "flowers": dict(f=0.645, back=11.0, h=0.35, side=0.0, lens=22, pitch=8.0, look=(900.0, 110.0), free=1,
                    view_off=0.0, yaw_lulu=3.0),
    "start": dict(s=12.0, back=7.0, h=1.3, side=-0.5, lens=22, pitch=3.0, look=(700.0, 20.0)),   # (1.0: the cloud
    # sea hid behind the meadow's hump; the lead allowed up to 1.3)
    "follow": dict(f=0.25, back=7.0, h=1.1, side=-0.5, lens=22, pitch=3.0, look=(800.0, 40.0)),
    "ridge": dict(f=0.86, back=7.0, h=0.7, side=-0.4, lens=22, pitch=1.0, look=(1500.0, 70.0)),
    "edge": dict(back=8.0, h=4.0, side=-0.4, lens=22, pitch=-10.0, at=0.8),   # high enough to see over the tip
    # the mountains' own picture: the start spot, 50 mm, yaw (deg, + right of +Y) toward the range and the tower
    "vista": dict(h=1.0, yaw=-7.0, pitch=5.5, lens=50),
}
# the proof cameras: turn_back (at back_f of the route, looking back up it), turn_side (the start, turned side_yaw
# deg: - = left), overview (high, oblique, no plants)
BL_TURN = dict(back_f=0.5, h=1.1, back_pitch=6.0, side_yaw=-90.0, side_pitch=8.0, lens=22,
               over_pos=(2400.0, -2600.0, 2900.0), over_look=(-300.0, 1500.0, -100.0), over_lens=24)
# flower prototypes (each built once, instanced): name, palette ("" = coral/rose/crimson by variant), variant,
# head height (m, before the instance scale), petal length R (m), face (deg the head leans toward the sun), cup, weight
BL_FLOWERS = [
    ("coral", "", 0.08, 0.62, 0.095, 55, 22, 26),
    ("rose", "", 0.50, 0.58, 0.090, 60, 20, 24),
    ("crimson", "", 0.92, 0.55, 0.085, 50, 24, 13),
    ("coralrose", "", 0.30, 0.66, 0.100, 65, 18, 22),
    ("white", "white", 0.15, 0.60, 0.085, 55, 20, 5),
    ("yellow", "yellow", 0.20, 0.50, 0.070, 50, 26, 3),
]
# grass prototypes: blades, height (m), spread, blade width (m)
# (blades 0.018..0.026 m wide: thin hard needles, "渣渣的、很硬"; now wider and a few fewer per tuft)
BL_TUFTS = [(10, 0.42, 0.35, 0.032), (8, 0.55, 0.25, 0.038), (13, 0.34, 0.45, 0.030), (9, 0.62, 0.30, 0.040)]
# scattering around each ground camera: a near disc (uniform, per m^2) and a far fan (log distance, a count).
# flowers: base share + the ground's flower mask x mask_gain. scale: instance scale range (heads x0.5..1.5)
# Roma 2026-11-20 "草的高度可能要稍微矮一点，和花的高度要矮一点……挡住很多景了": grass x0.6 (0.7..1.4 -> 0.42..0.84),
# flower heads mostly 0.2..0.5 m, a few to 0.7 (flower_scale over the prototypes' 0.5..0.66 m heads, skewed low by
# flower_pow), and far plants grow much less with distance (grow 80 -> 220 m: x1.7 at 160 m instead of x3)
# Then (the lead, same day: "草几乎是黑的，花又小又稀又暗"): with the grass under the 1 m camera the view fell between
# the tufts onto the ground kept dark for the tall grass (BL_GROUND near): grass 0.55..1.0, denser (near_grass 11),
# the ground under it lighter; flower heads wider (head_k: x, y scale only, the height stays low) and more of them
# Roma 2026-11-19 "草黑的部分很多": the black was the shaded ground and the blades' feet seen between sparse tufts:
# near_grass 11 -> 18, the thin patches keep 0.85 (was 0.55), no bare ring round Lulu (grass stays, short), no shrubs
BL_SCATTER = dict(near=(1.4, 14.0), far_grass_k=3.0,      # the far fan's grass tufts x this
                  # (Roma 2026-11-19, on the soft grass: only the 50 mm vista was right, the wide shots "很稀疏":
                  # a wide lens looks down between the tufts onto the even ground. near 26 -> 60, far x3)
                  near_grass=60.0, near_flower=8.0, far=(14.0, 160.0), far_n=16000, fan=120.0,
                  flower_base=0.25, mask_gain=1.0, flower_scale=(0.4, 1.1), flower_pow=1.8, grass_scale=(0.55, 1.0),
                  grow=220.0, head_k=1.45,
                  yaw_jitter=50.0, lulu_clear=1.3, sight=0.0, sight_clear=1.0, grass_from=0.0, grass_short=0.7,     # (0.35: the short strip toward Lulu showed the shaded ground, a dark band)
                  flower_far_k=1.0,     # the far fan's flowers x this (a low camera: keep them under the mountains)
                  grass_patch=(9.0, 0.85),          # (m, share kept in the thin patches): thick and thin stands
                  grass_tall=(6.0, 0.8, 1.45))     # (m, height x in short stands, in tall stands)
# per shot: more flowers (the flowers shot is in the sea of flowers)
BL_SCATTER_SHOT = {"flowers": dict(near=(1.0, 14.0), near_flower=11.0, flower_base=0.6, far_n=18000,
                                   flower_scale=(0.7, 1.6), flower_pow=1.0, grass_scale=(0.7, 1.4), grow=1000.0,
                                   flower_far_k=0.6, head_k=1.0, near_grass=7.0),   # (the low flowers shot: unchanged)
                   # the meadow: flowers in drifts along the ground's flower mask (dense where it is, few elsewhere)
                   "start": dict(near_flower=12.0, flower_base=0.12, mask_gain=3.2, far_n=42000,
                                 flower_far_k=1.0, lulu_clear=2.2, sight=3.0, sight_clear=0.7),
                   "follow": dict(near_flower=12.0, flower_base=0.4, mask_gain=3.0, far_n=42000,
                                  flower_far_k=1.0, lulu_clear=2.2, sight=3.0, sight_clear=0.7),
                   # the cliff: fewer than the sea of flowers, but in drifts, right to the edge
                   "ridge": dict(near_flower=5.0, flower_base=0.3, mask_gain=2.0, far_n=16000, flower_far_k=0.9,
                                 lulu_clear=1.8),
                   "edge": dict(near_flower=5.0, flower_base=0.3, mask_gain=2.0, far=(14.0, 90.0),
                                far_n=8000, flower_far_k=0.9, lulu_clear=1.5)}
# the dark near frame, in screen units (x 0..1 left to right, y 0..1 top to bottom, depth m along the view):
# leaves: [(x, y, depth) control points], width (share of frame width), light (0 dark .. 1 lit, >1 sky-lit face),
# twist deg, fold, roll[, up]; buds: x, y, depth, height (share of frame height), tilt deg, shade.
# The flowers-shot table is the study's (658 x 370 px painting coordinates divided out), darker along the bottom.
_LV = [  # the study's LEAVES, in painting pixels
    ([(40, 385, 0.80), (110, 262, 0.90), (250, 292, 0.92), (420, 318, 0.97), (560, 330, 1.0), (700, 346, 1.05)], 110, 1.2, 10, 0.3, 0.15, 1.6),
    ([(90, 405, 0.80), (300, 362, 0.85), (500, 370, 0.90), (690, 398, 0.92)], 64, 0.15, 30, 0.3, 0.1),
    ([(-14, 230, 0.70), (2, 140, 0.72), (24, -15, 0.76)], 34, 0.2, 15, 0.3, 0.1),
    ([(-15, 380, 0.62), (30, 270, 0.62), (80, 200, 0.66), (130, 160, 0.70)], 62, 0.0, 25, 0.35, 0.15),
    ([(-5, 330, 0.66), (70, 252, 0.66), (175, 214, 0.70)], 44, 0.0, 35, 0.4, 0.2),
    ([(-10, 380, 0.60), (80, 340, 0.60), (200, 385, 0.62)], 56, 0.0, 30, 0.3, 0.1),
    ([(40, 410, 0.70), (140, 335, 0.72), (270, 305, 0.80)], 64, 0.0, 20, 0.4, 0.15),
    ([(-20, 90, 0.80), (30, 40, 0.80), (95, -15, 0.82)], 46, 0.4, 20, 0.4, 0.1),
    ([(520, 375, 0.80), (600, 270, 0.80), (672, 220, 0.82)], 64, 0.0, 25, 0.35, 0.15),
    ([(672, 335, 0.95), (626, 285, 0.95), (560, 252, 0.98)], 38, 0.0, 30, 0.3, 0.1),
    ([(548, 262, 1.10), (604, 246, 1.10), (668, 262, 1.12)], 30, 0.05, 20, 0.3, 0.1),
    ([(410, 276, 0.90), (456, 300, 0.90), (506, 332, 0.92)], 24, 0.0, 25, 0.3, 0.1),
    ([(250, 400, 0.70), (350, 352, 0.72), (470, 372, 0.74), (620, 410, 0.76)], 70, 0.0, 20, 0.3, 0.1),
]
_BD = [(95, 140, 0.78, 100, -25, 1.0), (85, 288, 0.70, 88, 22, 1.0), (507, 286, 1.00, 90, -10, 0.8),
       (598, 345, 0.72, 100, 5, 1.0), (648, 238, 1.10, 36, -10, 0.8)]
# the study's near flowers (x, y px, depth, radius px, variant, face, lean, cup): the two big ones at the sides
# and a few above; the middle is left open for the world behind
_FL = [(66, 112, 1.15, 120, 0.92, 50, 30, 20), (566, 180, 1.30, 104, 0.70, 55, 25, 18),
       (190, 150, 2.40, 40, 0.70, 35, -30, 24), (205, 60, 2.60, 58, 0.22, 30, -25, 20),
       (648, 100, 2.80, 40, 0.30, 40, 30, 24), (528, 82, 3.10, 44, 0.12, 35, 40, 20)]   # (the study's top-edge two:
# out, the sky and the world need the room)


def _norm_leaves(rows):
    return [([(x / 658.0, y / 370.0, d) for (x, y, d) in pts], w / 658.0, *rest) for (pts, w, *rest) in rows]


def _blade_strip(seed, n, x=(-0.05, 1.05), top=(0.72, 0.9), d=(0.7, 1.2), w=(0.018, 0.038), light=(0.0, 0.12)):
    """a strip of dark grass blades along the bottom of the frame (screen units, already normalized)"""
    r_ = random.Random(seed)
    rows = []
    for _ in range(n):
        x0, lean, yt, dd = r_.uniform(*x), r_.uniform(-0.12, 0.12), r_.uniform(*top), r_.uniform(*d)
        pts = [(x0, 1.08, dd), (x0 + lean * 0.3, (1.08 + yt) * 0.5 + 0.02, dd), (x0 + lean, yt, dd * 1.02)]
        rows.append((pts, r_.uniform(*w), r_.uniform(*light), r_.uniform(-30, 30), 0.25, 0.05))
    return rows


def _lower(row, dy):
    pts, w, *rest = row
    return ([(x, y + dy, d) for (x, y, d) in pts], w, *rest)


BL_FRAME = {
    # the big bottom leaf a little lower than the study's, and the small mid leaf gone: Lulu stands in that gap
    "flowers": dict(leaves=_norm_leaves([_lower(_LV[0], 34)] + _LV[1:11] + _LV[12:]), buds=[(x / 658.0, y / 370.0, d, h / 370.0, t, s) for (x, y, d, h, t, s) in _BD],
                    flowers=[(x / 658.0, y / 370.0, d, r / 658.0, v, fa, le, cu) for (x, y, d, r, v, fa, le, cu) in _FL],
                    depth_scale=1.0),
    # the walking shots (the ones a player sees most): a light frame, each its own: a strip of dark grass blades
    # along the bottom and one or two near flowers leaning in, tipped and turned (not facing the camera flat)
    # (Roma 2026-11-20: the plants hid the mountains: one frame flower per walking shot, at an edge, not the middle)
    "start": dict(leaves=_blade_strip(11, 70, top=(0.78, 0.94)), buds=[],
                  flowers=[(0.96, 0.50, 2.2, 0.065, 0.3, 68, -40, 18)],
                  depth_scale=1.0),
    "follow": dict(leaves=_blade_strip(12, 70, top=(0.80, 0.95)),
                   buds=[(0.06, 0.86, 0.8, 0.14, 18, 1.0)],
                   flowers=[(0.95, 0.45, 1.8, 0.07, 0.9, 82, -35, 22)], depth_scale=1.0),
    "ridge": dict(leaves=_blade_strip(13, 70, top=(0.78, 0.94)), buds=[],
                  flowers=[(0.04, 0.48, 1.6, 0.07, 0.8, 75, 30, 20)],
                  depth_scale=1.0),
    "edge": dict(leaves=_blade_strip(14, 70, top=(0.78, 0.94)), buds=[],
                 flowers=[(0.95, 0.50, 1.6, 0.06, 0.6, 74, -32, 20)], depth_scale=4.5),   # (camera 4 m up: on the ground)
}
BL_FRAME_STEM = 0.035     # the near frame flowers' stem radius at the top, as a share of the petal length (x2 at the foot)
LULU_RIM = dict(colour=(1.0, 0.92, 0.75), strength=4.0, from_=0.45)    # the thin lit edge of her silhouette (0: off)
# the backlit kit's own numbers (the same dict objects; --set PETAL.mix=0.8 etc. work)
PETAL, PALETTES, FLOWER, GEO, CALYX, STEM, BLADE, LEAF, TULIP = (K.PETAL, K.PALETTES, K.FLOWER, K.GEO, K.CALYX,
                                                                 K.STEM, K.BLADE, K.LEAF, K.TULIP)
AIR, HAZE = K.AIR, K.HAZE      # the air and the low glow, in the shaders (backlit_kit.air_haze)
ASSET_DIR = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "..", "..", "01_source", "generated", "assets"))
# ================================================================

ap = argparse.ArgumentParser()
ap.add_argument("--out", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "Logs", "previews", "alpine")))
ap.add_argument("--blend", default="")
ap.add_argument("--size", type=int, default=1280)
ap.add_argument("--shots", default="")      # default: all eight (eevee); flowers,start,follow,ridge,edge (cycles)
ap.add_argument("--set", action="append", default=[], metavar="NAME=VALUE")
ap.add_argument("--no-render", action="store_true")
ap.add_argument("--sun-check", action="store_true")   # log which points of the walk are in the terrain's shadow
ap.add_argument("--walk", type=int, default=0)   # also render this many plant-less cameras along the route
ap.add_argument("--walk-yaw", default="")   # with --walk: at each stop look round by these yaws (deg), e.g. 0,90,180,270
ap.add_argument("--canvas", default="")     # FAR_MODE matte: render the canvases of these MATTE views (e.g. s,e)
ap.add_argument("--export-unity", default="")   # export_unity.py: write the Unity package into this folder (no render)
ap.add_argument("--export-step", default="static,plants,masks,json,tex")   # which parts (export_unity.run)
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
for _kv in args.set:
    _k, _v = _kv.split("=", 1)
    _k = _k.strip()
    try:
        _val = ast.literal_eval(_v.strip())
    except Exception:
        _val = _v.strip()
    if "." in _k:
        _d, _key = _k.split(".", 1)
        if _d not in globals() or not isinstance(globals()[_d], dict):
            raise SystemExit(f"[alpine] --set: no LOOK dict called {_d}")
        if _key.isdigit() and int(_key) in globals()[_d]:      # LAYER_TONES.7: the layer tables have integer keys
            _key = int(_key)
        globals()[_d][_key] = _val
    else:
        if not _k.isupper() or _k not in globals():
            raise SystemExit(f"[alpine] --set: no LOOK number called {_k}")
        globals()[_k] = _val
    print(f"[alpine] {_k} = {_val!r}")
CYCLES = str(ENGINE).lower().startswith("cycles")
if not args.shots:
    args.shots = "vista,start,flowers,edge" if CYCLES else "start,follow,flowers,ridge,edge,back,wide,dawn"
if CYCLES:
    # one sun for the chapter, ahead of the walk; the cloud-shadow pattern follows it (it reads NOON)
    NOON["sun_az"], NOON["sun_el"] = BL_SUN["az"], BL_SUN["el"]
    NOON["exposure"] = BL_EXPOSURE      # the clouds' violet fill is scaled by it
    PAINT["flat"] = 0.0            # no flat paint: Shader to RGB does not exist in Cycles, and it was the flatness
    CLAY = 0
    if not ASSET_BOULDER:
        ASSET_BOULDER = os.path.join(ASSET_DIR, "env_alpine_boulder_b", "env_alpine_boulder_b_clean.glb")
    if not ASSET_STONES:
        ASSET_STONES = os.path.join(ASSET_DIR, "env_alpine_stones", "env_alpine_stones_clean.glb")
    if not ASSET_SHRUB:
        ASSET_SHRUB = os.path.join(ASSET_DIR, "plant_alpine_shrub", "plant_alpine_shrub_clean.glb")
    NEAR_PLANTS["per_shot"] = 0    # the placeholder flowers and grass: replaced by the backlit kit's (BL_SCATTER)
    FRAME["shots"] = ()            # the placeholder frame: replaced by BL_FRAME
    SHRUBS["per_shot"] = 0         # the Tripo shrubs read as near-black lumps in the backlit meadow (Roma: "草黑的部分很多")
    WASH["strength"] = BL_GROUND["wash"]   # the grass washes read as grain on the far slopes
    FOG_NEAR, FOG_FAR = BL_AIR["near"], BL_AIR["far"]
    FOG_MAX, FOG = 0.0, 1.0        # the air is in the shaders now (K.AIR: warm toward the sun, none near)
    SNOW_Z = BL_TONE["snow_z"]
    MTN_ON = int(MTN["on"])
    TOWER.update(BL_TOWER)         # taller than every mountain as seen from the valley
    if MOUNTAIN_LOD == "model":    # the model needs the paintings' weights
        FAR_MODE = "matte"
    if MOUNTAIN_LOD == "bake":     # bake the surfaces' own colours: no air, no glow in them
        K.AIR["on"], K.HAZE["on"] = 0, 0
    SHADE_CARDS, SHADE_CARDS_ON = BL_SHADE_CARDS, BL_SHADE_ON
    if BL_TIME == "dawn":
        import dawn as DAWN_MOD
        DAWN_MOD.early(BL_DAWN, BL_SUN, BL_SKY, K)
        BL_EXPOSURE = BL_EXPOSURE + BL_DAWN["exposure"]
    _a0, _e0 = math.radians(BL_SUN["az"]), math.radians(BL_SUN["el"])
    TO_SUN = Vector((math.sin(_a0) * math.cos(_e0), math.cos(_a0) * math.cos(_e0), math.sin(_e0)))
    K.setup(TO_SUN, None)
    args.size = CY["width"]
    KUWAHARA = BL_KUWAHARA * 1920.0 / 1316.0
    KUWAHARA_SHARP = BL_KUWAHARA_SHARP
    BLOOM = BL_BLOOM
    DOF_FSTOP = 0.0
os.makedirs(args.out, exist_ok=True)
T0 = time.time()
ASSETS = {"flower_pink": ASSET_FLOWER_PINK, "flower_white": ASSET_FLOWER_WHITE, "flower_yellow": ASSET_FLOWER_YELLOW,
          "flower_blue": ASSET_FLOWER_BLUE, "grass_tuft": ASSET_GRASS_TUFT, "broadleaf": ASSET_BROADLEAF,
          "shrub": ASSET_SHRUB, "boulder": ASSET_BOULDER, "stones": ASSET_STONES, "bud": ASSET_BUD}


def log(*a):
    print(f"[alpine {time.time() - T0:6.1f}s]", *a, flush=True)


# ---------------------------------------------------------------- noise (numpy)
def _hash(ix, iy, seed):
    h = (ix * 374761393 + iy * 668265263 + (seed * 1013904223 + 12345)) & 0xFFFFFFFF
    h = ((h ^ (h >> 13)) * 1274126177) & 0xFFFFFFFF
    h = h ^ (h >> 16)
    return (h & 0xFFFFFF).astype(np.float64) / float(0xFFFFFF)


def vnoise(x, y, seed=0):
    x0 = np.floor(x)
    y0 = np.floor(y)
    fx = x - x0
    fy = y - y0
    ix = x0.astype(np.int64)
    iy = y0.astype(np.int64)
    u = fx * fx * fx * (fx * (fx * 6 - 15) + 10)
    v = fy * fy * fy * (fy * (fy * 6 - 15) + 10)
    a = _hash(ix, iy, seed)
    b = _hash(ix + 1, iy, seed)
    c = _hash(ix, iy + 1, seed)
    d = _hash(ix + 1, iy + 1, seed)
    return a + (b - a) * u + (c - a) * v + (a - b - c + d) * u * v


_ROT = [(math.cos(a), math.sin(a)) for a in (0.0, 0.62, 1.31, 2.05, 2.77, 0.33, 1.71)]


def fbm(x, y, octaves=4, seed=0, gain=0.5):
    s = np.zeros_like(x, dtype=np.float64)
    amp, tot, f = 1.0, 0.0, 1.0
    for o in range(octaves):
        c, sn = _ROT[o % len(_ROT)]
        xr, yr = (x * c - y * sn) * f, (x * sn + y * c) * f
        s += amp * vnoise(xr + 17.1 * o, yr - 9.3 * o, seed + 31 * o)
        tot += amp
        amp *= gain
        f *= 2.03
    return s / tot


def ridged(x, y, octaves=4, seed=0, gain=0.5):
    s = np.zeros_like(x, dtype=np.float64)
    amp, tot, f = 1.0, 0.0, 1.0
    for o in range(octaves):
        c, sn = _ROT[(o + 3) % len(_ROT)]
        xr, yr = (x * c - y * sn) * f, (x * sn + y * c) * f
        n = 1.0 - np.abs(2.0 * vnoise(xr + 5.7 * o, yr + 3.1 * o, seed + 47 * o) - 1.0)
        s += amp * n * n
        tot += amp
        amp *= gain
        f *= 2.07
    return s / tot


def smoothstep(a, b, x):
    t = np.clip((x - a) / (b - a), 0.0, 1.0)
    return t * t * (3 - 2 * t)


def smax(a, b, k):
    h = np.maximum(k - np.abs(a - b), 0.0) / k
    return np.maximum(a, b) + h * h * k * 0.25


def tab(table, v):
    return np.interp(v, [p[0] for p in table], [p[1] for p in table])


def lin(c):
    """sRGB as on screen -> linear (numpy, any shape ending in 3)."""
    c = np.asarray(c, dtype=np.float64)
    return np.where(c <= 0.04045, c / 12.92, ((c + 0.055) / 1.055) ** 2.4)


# ---------------------------------------------------------------- the route
def _catmull(points, n_per=60):
    P = np.array(points, float)
    P = np.vstack([2 * P[0] - P[1], P, 2 * P[-1] - P[-2]])
    out = []
    for i in range(1, len(P) - 2):
        p0, p1, p2, p3 = P[i - 1], P[i], P[i + 1], P[i + 2]
        t = np.linspace(0, 1, n_per, endpoint=False)[:, None]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t ** 2
                          + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    out.append(P[-2][None])
    return np.vstack(out)


def _resample(pl, step):
    seg = np.hypot(*np.diff(pl, axis=0).T)
    cum = np.concatenate([[0.0], np.cumsum(seg)])
    L = cum[-1]
    s = np.append(np.arange(0.0, L, step), L)
    return np.stack([np.interp(s, cum, pl[:, 0]), np.interp(s, cum, pl[:, 1])], -1), s, L


RPTS, RS, ROUTE_L = _resample(_catmull(ROUTE), 1.0)
_rt = np.gradient(RPTS, axis=0)
RTAN = _rt / np.linalg.norm(_rt, axis=1, keepdims=True)
_n = int(AXIS_SMOOTH)
_k = np.exp(-0.5 * (np.arange(-3 * _n, 3 * _n + 1) / _n) ** 2)
_k /= _k.sum()
APTS = np.stack([np.convolve(np.pad(RPTS[:, i], 3 * _n, mode="reflect", reflect_type="odd"), _k, mode="valid")
                 for i in range(2)], -1)
APTS, AS, AXIS_L = _resample(APTS, 2.0)
_at = np.gradient(APTS, axis=0)
ATAN = _at / np.linalg.norm(_at, axis=1, keepdims=True)
_zs = np.arange(0.0, ROUTE_L + 1.0, 1.0)
_zv = tab(PROFILE, _zs / ROUTE_L)
_zk = np.exp(-0.5 * (np.arange(-12, 13) / 4.0) ** 2)
_zk /= _zk.sum()
_zv = np.convolve(np.pad(_zv, 12, mode="edge"), _zk, mode="valid")


def route_z(s):
    s = np.asarray(s, dtype=np.float64)
    z = np.interp(np.clip(s, 0.0, ROUTE_L), _zs, _zv)
    return np.where(s < 0, z + BACK_RISE * (-s), z)


def route_point(s):
    s = float(np.clip(s, 0.0, ROUTE_L))
    p = np.array([np.interp(s, RS, RPTS[:, 0]), np.interp(s, RS, RPTS[:, 1])])
    i = min(int(s), len(RTAN) - 1)
    return Vector((p[0], p[1], 0.0)), Vector((RTAN[i][0], RTAN[i][1], 0.0))


def route_point_ext(s):
    if s < 0:
        p, t = route_point(0.0)
        return p + t * s, t
    if s > ROUTE_L:
        p, t = route_point(ROUTE_L)
        return p + t * (s - ROUTE_L), t
    return route_point(s)


def project(x, y, pts, tans, ss):
    """Distance along (s) and signed distance from (d, + = left) a polyline that continues straight past both ends."""
    L = ss[-1]
    s_out = np.empty_like(x)
    d_out = np.empty_like(x)
    p0, t0 = pts[0], tans[0]
    p1, t1 = pts[-1], tans[-1]
    for a in range(0, len(x), 20000):
        X = x[a:a + 20000, None]
        Y = y[a:a + 20000, None]
        dx = X - pts[None, :, 0]
        dy = Y - pts[None, :, 1]
        i = np.argmin(dx * dx + dy * dy, axis=1)
        xx, yy = x[a:a + 20000], y[a:a + 20000]
        rx, ry = xx - pts[i, 0], yy - pts[i, 1]
        s = ss[i] + rx * tans[i, 0] + ry * tans[i, 1]
        d = tans[i, 0] * ry - tans[i, 1] * rx
        u0 = (xx - p0[0]) * t0[0] + (yy - p0[1]) * t0[1]
        u1 = (xx - p1[0]) * t1[0] + (yy - p1[1]) * t1[1]
        before = u0 < 0
        after = u1 > 0
        s = np.where(before, u0, np.where(after, L + u1, s))
        d = np.where(before, t0[0] * (yy - p0[1]) - t0[1] * (xx - p0[0]),
                     np.where(after, t1[0] * (yy - p1[1]) - t1[1] * (xx - p1[0]), d))
        s_out[a:a + 20000] = s
        d_out[a:a + 20000] = d
    return s_out, d_out


# ---------------------------------------------------------------- the height function (and which layer made it)
def corridor(x, y):
    s_ax, d = project(x, y, APTS, ATAN, AS)
    f = s_ax / AXIS_L
    fc = np.clip(f, 0.0, 1.0)
    zr = route_z(f * ROUTE_L)
    side = np.where(d >= 0, 1.0, -1.0)
    ad = np.abs(d)
    W = tab(FLOOR_HALF, fc) * (1.0 + FLOOR_WOBBLE * (fbm(f * ROUTE_L / 45.0, side * 9.1, 2, SEED + 1) - 0.5) * 2.0)
    q = np.minimum(ad / W, 1.0)
    out0 = np.maximum(ad - W, 0.0)
    r_lo = RIDGE_RAMP[0] - RIDGE_SPREAD * np.minimum(out0 / 400.0, 1.0)
    rr = np.where(f > 1.0, 1.0, smoothstep(r_lo, RIDGE_RAMP[1], fc))
    meadow = 1.0 - smoothstep(SECTIONS[0] - 0.05, SECTIONS[0] + 0.05, fc)
    hum = HUMMOCK[0] * (0.3 + 0.7 * meadow) * (1.0 - 0.8 * rr) * (fbm(x / HUMMOCK[1], y / HUMMOCK[1], 3, SEED + 2) - 0.5) * 2.0
    floor_shape = (1.0 - rr) * FLOOR_DISH * q * q - rr * RIDGE_CROWN * q * q
    t = out0 / WALL_RUN
    wh = WALL_HEIGHT[0] + (WALL_HEIGHT[1] - WALL_HEIGHT[0]) * fbm(f * ROUTE_L / 220.0 + side * 31.0, side * 5.1, 2, SEED + 3)
    wh = wh * tab(WALL_SCALE, fc)
    tcl = np.minimum(t, 1.0)
    prof = tcl ** WALL_CONCAVE + WALL_BEYOND * np.clip(t - 1.0, 0.0, WALL_BEYOND_CAP)
    gul = WALL_GULLY * (ridged(x / 260.0, y / 120.0, 4, SEED + 4) - 0.45) * np.minimum(t * 2.0, 1.0) * (1.0 - smoothstep(1.0, 1.8, t))
    fade = 1.0 - smoothstep(1.0 + WALL_BEYOND_CAP, 2.6 + WALL_BEYOND_CAP, t)
    wall = wh * prof * (1.0 + gul) * fade
    beyond = np.maximum(f * AXIS_L - AXIS_L, 0.0)
    cliff_out = np.sqrt(out0 * out0 + beyond * beyond)
    cliff = -CLIFF["depth"] * smoothstep(0.0, CLIFF["run"], cliff_out - 4.0)
    z = zr + hum + floor_shape + (1.0 - rr) * wall + rr * cliff
    return z, ad - W, rr, side


def spur_heights(x, y, spurs=None, seed0=0):
    out = []
    for i, ((ax, ay, za), (bx, by, zb), flank) in enumerate(SPURS if spurs is None else spurs):
        i = i + seed0
        L = math.hypot(bx - ax, by - ay)
        ext = (max(za, zb) - BASIN_FLOOR) / flank * 1.05
        sel = (x > min(ax, bx) - ext) & (x < max(ax, bx) + ext) & (y > min(ay, by) - ext) & (y < max(ay, by) + ext)
        if not sel.any():
            out.append(None)
            continue
        px, py = x[sel], y[sel]
        ux, uy = (bx - ax) / L, (by - ay) / L
        s = np.clip(((px - ax) * ux + (py - ay) * uy) / L, 0.0, 1.0)
        qx, qy = px - (ax + ux * L * s), py - (ay + uy * L * s)
        q = np.sqrt(qx * qx + qy * qy + 9.0)
        crest = za + (zb - za) * s ** SPUR_SHAPE
        crest = crest + (za - zb) * SPUR_RUGGED * (ridged(px / 160.0, py / 160.0, 3, SEED + 50 + i) - 0.5) * (1 - s)
        h = np.full_like(x, -2000.0)
        h[sel] = crest - q * flank * (0.85 + 0.3 * fbm(px / 90.0, py / 90.0, 2, SEED + 70 + i))
        out.append(h)
    return out


KIND_LAYER = {"side": 7, "back": 8, "island": 9, "range": 10, "near": 7}
PEAKS_ALL = []
PEAKS_PARENT = []        # which PEAKS entry each one belongs to (a shoulder belongs to its main peak)
for _pi, _p in enumerate(PEAKS):
    PEAKS_ALL.append(_p[:5])
    PEAKS_PARENT.append(_pi)
    for _dx, _dy, _hf, _rf in (_p[5] if len(_p) > 5 else []):
        PEAKS_ALL.append((_p[0] + _dx, _p[1] + _dy, BASIN_FLOOR + (_p[2] - BASIN_FLOOR) * _hf, _p[3] * _rf, _p[4]))
        PEAKS_PARENT.append(_pi)


def massif(x, y, past, rr):
    """the mountains (and, when MTN is on, each one's own gully field: ridged lines in a polar frame round its
    summit, so the gullies radiate and branch as they go down; returned as a weighted sum and its weight)"""
    base = tab(BASE_Y, y) + tab(AMP_Y, y) * ridged(x / BASE_SIZE, y / BASE_SIZE, 5, SEED + 20)
    base = base * (1.0 - rr) + BASIN_FLOOR * rr
    c0 = CLEAR[0] * (1.0 - rr) + 5.0 * rr
    c1 = CLEAR[1] * (1.0 - rr) + 60.0 * rr
    clear = smoothstep(c0, c1, past)
    h = base * clear + (-800.0) * (1.0 - clear)
    lay = np.full(len(x), 11)
    own = np.full(len(x), -1)
    gacc = np.zeros(len(x))
    gw = np.zeros(len(x))
    detail = MTN_ON
    for i, (px, py, H, R, kind) in enumerate(PEAKS_ALL):
        sel = (np.abs(x - px) < R * 1.35) & (np.abs(y - py) < R * 1.35)
        if not sel.any():
            continue
        xs, ys = x[sel], y[sel]
        wx = (fbm(xs / (R * 0.7), ys / (R * 0.7), 2, SEED + 100 + i) - 0.5) * 2 * PEAK_WARP * R
        wy = (fbm(xs / (R * 0.7) + 7.7, ys / (R * 0.7), 2, SEED + 200 + i) - 0.5) * 2 * PEAK_WARP * R
        dxw, dyw = xs - px + wx, ys - py + wy
        r = np.hypot(dxw, dyw) / R
        f = np.clip(1.0 - r, 0.0, 1.0) ** PEAK_POW[kind]
        rs_ = PEAK_RIDGE_SIZE[kind]
        rid = ridged(xs / (R * rs_), ys / (R * rs_), 3, SEED + 300 + i)
        b = BASIN_FLOOR
        rmod = 1.0 + PEAK_RIDGE[kind] * (rid - 0.45) * 2.0 * (1.0 - f)
        if detail:
            # a few main ridges from the summit (|cos| lobes in angle), the faces between them sink: no cones
            th = np.arctan2(dyw, dxw)
            nmr = MTN["ridges"][0] + int(_hash(np.array([i]), np.array([7]), SEED)[0] * (MTN["ridges"][1] - MTN["ridges"][0] + 1))
            ph = _hash(np.array([i]), np.array([9]), SEED)[0] * 6.283
            wob = (fbm(xs / (R * 0.35), ys / (R * 0.35), 2, SEED + 900 + i) - 0.5) * 1.2
            mr = np.abs(np.cos(nmr * (th + wob) * 0.5 + ph)) ** MTN["ridge_sharp"]
            rmod = rmod * (1.0 + MTN["ridge_amp"] * (mr - 0.55) * np.clip((1.0 - f) * 2.5, 0.0, 1.0))
        hp = b + (H - b) * f * rmod
        if kind == "side":
            hp = b + (hp - b) * smoothstep(-10.0, CLEAR[0], past[sel])
        elif kind == "near":
            hp = b + (hp - b) * smoothstep(NEAR_CLEAR[0], NEAR_CLEAR[1], past[sel])
        hp = np.where(f > 0.0, hp, -1000.0)
        hs = h[sel]
        lay_s = lay[sel]
        lay_s[hp > hs] = KIND_LAYER[kind]
        lay[sel] = lay_s
        own_s = own[sel]
        own_s[hp > hs] = PEAKS_PARENT[i]
        own[sel] = own_s
        if detail:
            # gullies: ridged lines across the slope (arc length round the summit) stretched down the slope
            arc = th * np.hypot(dxw, dyw)
            g = ridged(arc / MTN["gully_w"] + 13.0 * i, np.hypot(dxw, dyw) / MTN["gully_l"], 3, SEED + 400 + i, 0.55)
            wgt = np.clip(f * 3.0, 0.0, 1.0) * (hp > hs - 30.0)
            gacc[sel] += g * wgt
            gw[sel] += wgt
        h[sel] = smax(hs, hp, 120.0)
    return h, lay, gacc, gw, own


MOUNDS_W = []


def height_full(x, y, extras=False):
    """Height, and which layer made it: 0 the ground along the route, 1-6 the spurs, 7-11 the mountains; and how
    clearly (0 = the floor, 1 = well above it)."""
    x = np.asarray(x, dtype=np.float64)
    y = np.asarray(y, dtype=np.float64)
    z, past, rr, cside = corridor(x, y)
    z0 = z.copy()
    best = z.copy()
    lay = np.zeros(len(x), dtype=np.int64)
    # who owns each point (for the game version's chunks): -1 the walkable floor, 200/201 the valley walls left /
    # right, 100+k spur k, the PEAKS index for a mountain (shoulders with their peak), 300+ a 5 km tile of land
    owner = np.full(len(x), -1, dtype=np.int64)
    for k, h in enumerate(spur_heights(x, y)):
        if h is None:
            continue
        z = smax(z, h, 20.0)
        win = h > best
        lay[win] = k + 1
        owner[win] = 100 + k
        best = np.maximum(best, h)
    for k, h in enumerate(spur_heights(x, y, NEAR_WALLS, 40)):     # B's near walls, cleared from the floor
        if h is None:
            continue
        h = BASIN_FLOOR + (h - BASIN_FLOOR) * smoothstep(NEAR_CLEAR[0], NEAR_CLEAR[1], past)
        z = smax(z, h, 20.0)
        win = h > best
        lay[win] = 1
        owner[win] = 600 + k          # (300..446 are the 5 km land tiles)
        best = np.maximum(best, h)
    m, mlay, gacc, gw, mown = massif(x, y, past, rr)
    win = m > best
    lay[win] = mlay[win]
    tile = 300 + ((x + 20000.0) // 5000.0).astype(np.int64) * 20 + ((y + 10000.0) // 5000.0).astype(np.int64)
    owner[win] = np.where(mlay[win] == 11, tile[win], mown[win])
    best = np.maximum(best, m)
    z = smax(z, m, 30.0)
    for mx, my, mr, mh in MOUNDS_W:
        z = z + mh * np.exp(-((x - mx) ** 2 + (y - my) ** 2) / (mr * mr))
    lw = smoothstep(2.0, 25.0, best - z0)
    lw[lay == 0] = 0.0
    G = np.zeros(len(x))
    dm = np.zeros(len(x))
    if MTN_ON:
        z, G, dm = mountain_detail(x, y, z, lw, past, gacc, gw)
    if extras:
        walls = (lay == 0) & (smoothstep(MTN["wall_from"][0], MTN["wall_from"][1], past) > 0.02)
        owner[walls] = np.where(cside[walls] > 0, 200, 201)
        return z, lay, lw, G, dm, owner
    return z, lay, lw


def mountain_detail(x, y, z, lw, past, gacc, gw):
    """MTN: the far ground's structure (never the walkable floor): crests (domain-warped ridged noise), gullies
    (each summit's radiating ones, isotropic elsewhere) carved in, and ledges (terraces) on some mountains.
    Returns the new height, the gully value (0..1, 1 = gully floor) and the detail mask."""
    dm = np.maximum(lw, smoothstep(MTN["wall_from"][0], MTN["wall_from"][1], past))
    G = np.zeros(len(x))
    sel = dm > 1e-3
    if not sel.any():
        return z, G, dm
    z = z.copy()
    xs, ys, zs, d_ = x[sel], y[sel], z[sel], dm[sel]
    wxx = (fbm(xs / 700.0, ys / 700.0, 2, SEED + 950) - 0.5) * MTN["warp"]
    wyy = (fbm(xs / 700.0 + 3.3, ys / 700.0, 2, SEED + 951) - 0.5) * MTN["warp"]
    xw, yw = xs + wxx, ys + wyy
    gi = ridged(xw / MTN["gully_w"], yw / MTN["gully_w"], 3, SEED + 960, 0.55)
    wk = np.clip(gw[sel], 0.0, 1.0)
    gp = gacc[sel] / np.maximum(gw[sel], 1e-6)
    g = gi * (1.0 - wk) + gp * wk
    crest = ridged(xw / MTN["crest"], yw / MTN["crest"], 4, SEED + 970)
    relief = np.clip((zs - BASIN_FLOOR) / 900.0, 0.15, 2.2)
    A = MTN["amp"] * relief * d_
    zz = zs + A * (MTN["crest_k"] * (crest - 0.45) - MTN["gully_k"] * g)
    if MTN["terrace"] > 0:
        tm = smoothstep(0.45, 0.62, fbm(xs / 1800.0, ys / 1800.0, 2, SEED + 980)) * d_ * MTN["terrace"]
        S = MTN["step"] * relief ** 0.5
        q = zz / S
        fl = np.floor(q)
        zt = (fl + (q - fl) ** MTN["terrace_p"]) * S
        zz = zz + tm * (zt - zz)
    z[sel] = zz
    G[sel] = g * d_
    return z, G, dm


def height(x, y):
    return height_full(x, y)[0]


def ground_z(x, y):
    return float(height(np.array([float(x)]), np.array([float(y)]))[0])


# ---------------------------------------------------------------- what covers the ground (numpy; shared by the
# terrain's colour attributes and by the plants)
FLOWER_KINDS = ["pink", "white", "yellow", "blue"]


def ground_masks(x, y, z, slope):
    s_r, d_r = project(x, y, RPTS, RTAN, RS)
    f = np.clip(s_r / ROUTE_L, 0.0, 1.0)
    zr = route_z(s_r)
    hrel = z - zr
    n1 = fbm(x / 30.0, y / 30.0, 3, SEED + 30)
    n2 = fbm(x / 7.0, y / 7.0, 2, SEED + 31)
    on_route = (s_r > 0.0) & (s_r < ROUTE_L - TRAIL["stop"])
    path = (1.0 - smoothstep(PATH["half"] * 0.6, PATH["half"] * 1.4 + (n2 - 0.5) * 1.2, np.abs(d_r)))
    path = path * smoothstep(PATH["gaps"] - 0.08, PATH["gaps"] + 0.08, fbm(s_r / 5.0, d_r / 3.0, 2, SEED + 33)) * on_route
    path = path * (1.0 if TRAIL_ON else 0.0)          # no path: the route is grass and flowers like everywhere else
    sm = 1.0 - smoothstep(SECTIONS[0] - 0.04, SECTIONS[0] + 0.04, f)
    sr = smoothstep(SECTIONS[1] - 0.04, SECTIONS[1] + 0.04, f)
    sf = 1.0 - sm - sr
    gentle = 1.0 - smoothstep(0.45, 0.8, slope)
    low = 1.0 - smoothstep(40.0, 90.0, hrel)
    fl = (sm * FLOWERS_GROUND["meadow"] * smoothstep(0.55, 0.7, n1)
          + sf * FLOWERS_GROUND["sea"] * smoothstep(0.3, 0.5, n1 + 0.12)
          + sr * FLOWERS_GROUND["ridge"] * smoothstep(0.6, 0.75, n1)) * gentle * low * (1.0 - path)
    band = np.mod(z / FLOWERS_GROUND["band_h"] + FLOWERS_GROUND["band_warp"] * fbm(x / 90.0, y / 60.0, 3, SEED + 32)
                  + 0.5 * fbm(x / 25.0, y / 25.0, 2, SEED + 34), 1.0)
    shares = np.array([FLOWER_MIX[k] for k in FLOWER_KINDS], float)
    cum = np.cumsum(shares) / shares.sum()
    kind = np.minimum(np.searchsorted(cum, band), len(FLOWER_KINDS) - 1)
    rock = smoothstep(0.85, 1.25, slope + (n1 - 0.5) * 0.5)
    nsn = fbm(x / 220.0, y / 220.0, 3, SEED + 9)
    snow = smoothstep(SNOW_Z - 60, SNOW_Z + 60, z + (nsn - 0.5) * 2 * SNOW_NOISE) * (1.0 - smoothstep(*SNOW_SLOPE, slope))
    cliff = smoothstep(4.0, 140.0, zr - z) * smoothstep(0.6, 0.8, f) * (s_r > 0)
    return dict(path=path, flower=fl, kind=kind, rock=rock, snow=snow, cliff=cliff, f=f, d=d_r)


# ---------------------------------------------------------------- cameras
def basis(yaw_deg, pitch_deg):
    yaw, pit = math.radians(yaw_deg), math.radians(pitch_deg)
    fwd = Vector((math.sin(yaw) * math.cos(pit), math.cos(yaw) * math.cos(pit), math.sin(pit)))
    right = Vector((math.cos(yaw), -math.sin(yaw), 0.0))
    up = right.cross(fwd).normalized() * -1.0
    if up.z < 0:
        up = -up
    return fwd, right, up


def aim(pos, tgt, lens):
    d = (tgt - pos).normalized()
    return (pos, *basis(math.degrees(math.atan2(d.x, d.y)), math.degrees(math.asin(d.z))), lens)


def frame_point(cam, fx, fy, depth):
    pos, fwd, right, up, lens = cam
    th = 18.0 / lens
    tv = th * 9.0 / 16.0
    return pos + depth * (fwd + right * ((2 * fx - 1) * th) + up * ((1 - 2 * fy) * tv))


TIP, TIP_T = route_point(ROUTE_L)


def past_tip(dist, dz):
    p = TIP + TIP_T * dist
    return Vector((p.x, p.y, CLOUD_SEA["z"] + dz))


def follow_shot(s_lulu, P, look):
    lp, lt = route_point_ext(s_lulu)
    cp, ct = route_point_ext(s_lulu - P["back"])
    left = Vector((-ct.y, ct.x, 0.0))
    cp = cp - left * P.get("side", 0.0)
    pos = Vector((cp.x, cp.y, ground_z(cp.x, cp.y) + P["h"]))
    cam = aim(pos, look, P["lens"])
    if "yaw_lulu" in P:        # aim the yaw at Lulu, turned by yaw_lulu degrees (+ right: she sits left of centre)
        lz = Vector((lp.x, lp.y, pos.z))
        cam = aim(pos, lz + (lz - pos).normalized().cross(Vector((0, 0, 1))) * ((lz - pos).length * math.tan(math.radians(P["yaw_lulu"]))), P["lens"])
    if "pitch" in P:           # the backlit shots: aim the yaw at `look`, but set the pitch (a low camera looks up)
        cam = (pos, *basis(math.degrees(math.atan2(cam[1].x, cam[1].y)), P["pitch"]), P["lens"])
    return dict(cam=cam, lulu=Vector((lp.x, lp.y, ground_z(lp.x, lp.y))), time=None)


def build_bl_shots():
    """the backlit (ENGINE='cycles') cameras: low, looking along the walk into the light"""
    S = {}
    for nm in ("flowers", "start", "follow", "ridge"):
        P = BL_CAMS[nm]
        s_l = P["s"] if "s" in P else P["f"] * ROUTE_L
        if P.get("free"):
            # not on the route behind her: `back` m behind Lulu on the line from her toward `look`, turned by view_off
            lp, _ = route_point_ext(s_l)
            tgt = past_tip(*P["look"])
            yaw = math.atan2(tgt.x - lp.x, tgt.y - lp.y) + math.radians(P.get("view_off", 0.0))
            dv = Vector((math.sin(yaw), math.cos(yaw), 0.0))
            cp = lp - dv * P["back"] + Vector((dv.y, -dv.x, 0.0)) * P.get("side", 0.0)
            pos = Vector((cp.x, cp.y, ground_z(cp.x, cp.y) + P["h"]))
            yaw_c = math.degrees(math.atan2(lp.x - cp.x, lp.y - cp.y)) + P.get("yaw_lulu", 0.0)
            S[nm] = dict(cam=(pos, *basis(yaw_c, P["pitch"]), P["lens"]),
                         lulu=Vector((lp.x, lp.y, ground_z(lp.x, lp.y))), time=None)
            continue
        S[nm] = follow_shot(s_l, P, past_tip(*P["look"]))
    if "vista" in BL_CAMS:      # from the start camera's spot, a longer lens on the mountains, the clouds, the tower
        P = BL_CAMS["vista"]
        sc = S["start"]["cam"]
        pos = Vector((sc[0].x, sc[0].y, ground_z(sc[0].x, sc[0].y) + P["h"]))
        S["vista"] = dict(cam=(pos, *basis(P["yaw"], P["pitch"]), P["lens"]), lulu=S["start"]["lulu"], time=None)
    # proofs that the mountains are models (Roma 2026-11-20 "建模型"): looking back from mid-route, looking left from
    # the start, and the whole range from high up (no plants, no Lulu)
    T = BL_TURN
    lp, lt = route_point_ext(T["back_f"] * ROUTE_L)
    yaw_b = math.degrees(math.atan2(lt.x, lt.y)) + 180.0
    pos = Vector((lp.x, lp.y, ground_z(lp.x, lp.y) + T["h"]))
    fw = basis(yaw_b, 0.0)[0]
    lu = pos + fw * 6.0
    S["turn_back"] = dict(cam=(pos, *basis(yaw_b, T["back_pitch"]), T["lens"]),
                          lulu=Vector((lu.x, lu.y, ground_z(lu.x, lu.y))), time=None, lulu_face=180.0)
    sc = S["start"]["cam"]
    yaw_s = math.degrees(math.atan2(sc[1].x, sc[1].y)) + T["side_yaw"]
    fw = basis(yaw_s, 0.0)[0]
    lu = sc[0] + fw * 6.0
    S["turn_side"] = dict(cam=(sc[0], *basis(yaw_s, T["side_pitch"]), T["lens"]),
                          lulu=Vector((lu.x, lu.y, ground_z(lu.x, lu.y))), time=None)
    S["overview"] = dict(cam=aim(Vector(T["over_pos"]), Vector(T["over_look"]), T["over_lens"]),
                         lulu=S["start"]["lulu"], time=None)
    P = BL_CAMS["edge"]
    e = follow_shot(ROUTE_L - P["at"], P, past_tip(3000.0, 0.0))
    yaw = math.degrees(math.atan2(TIP_T.x, TIP_T.y))
    e["cam"] = (e["cam"][0], *basis(yaw, P["pitch"]), P["lens"])
    S["edge"] = e
    return S


def build_shots():
    S = {}
    S["start"] = follow_shot(START["s"], START, past_tip(*START["look"]))
    S["follow"] = follow_shot(FOLLOW["f"] * ROUTE_L, FOLLOW, past_tip(*FOLLOW["look"]))
    S["flowers"] = follow_shot(FLOWERS["f"] * ROUTE_L, FLOWERS, past_tip(*FLOWERS["look"]))
    S["ridge"] = follow_shot(RIDGE["f"] * ROUTE_L, RIDGE, past_tip(*RIDGE["look"]))
    e = follow_shot(ROUTE_L - 0.8, EDGE, past_tip(3000.0, 0.0))
    yaw = math.degrees(math.atan2(TIP_T.x, TIP_T.y))
    e["cam"] = (e["cam"][0], *basis(yaw, EDGE["pitch"]), EDGE["lens"])
    S["edge"] = e
    cp, ct = route_point(ROUTE_L - BACK["back"])
    pos = Vector((cp.x, cp.y, ground_z(cp.x, cp.y) + BACK["h"]))
    tp, _ = route_point(BACK["look_f"] * ROUTE_L)
    tgt = Vector((tp.x, tp.y, ground_z(tp.x, tp.y) + BACK["look_up"]))
    lp, _ = route_point(BACK["lulu_f"] * ROUTE_L)
    S["back"] = dict(cam=aim(pos, tgt, BACK["lens"]), lulu=Vector((lp.x, lp.y, ground_z(lp.x, lp.y))), time=None,
                     lulu_face=180.0)
    wx, wy, wz = WIDE["pos"]
    pos = Vector((wx, wy, max(wz, ground_z(wx, wy) + 30.0)))
    lp, _ = route_point(0.5 * ROUTE_L)
    S["wide"] = dict(cam=aim(pos, Vector(WIDE["look"]), WIDE["lens"]), fog=WIDE.get("fog", 1.0),
                     lulu=Vector((lp.x, lp.y, ground_z(lp.x, lp.y))), time=None)
    S["dawn"] = dict(cam=S["start"]["cam"], lulu=S["start"]["lulu"], time="dawn")
    return S


SHOTS = build_shots()
for _nm, _rises in RISES.items():
    for _fx, _depth, _rad, _h in _rises:
        _p = frame_point(SHOTS[_nm]["cam"], _fx, 0.5, _depth)
        MOUNDS_W.append((_p.x, _p.y, _rad, _h))
SHOTS = build_shots()
SHOTS0 = SHOTS                  # the approved cameras: the clouds and the near rises are placed in their frames
if CYCLES:
    SHOTS = build_bl_shots()
log("route", f"{ROUTE_L:.0f} m long, from 0 to {route_z(ROUTE_L):.1f} m; tip {route_z(ROUTE_L) - CLOUD_SEA['z']:.0f} m above the cloud")

# ---------------------------------------------------------------- scene reset
for ob in list(bpy.data.objects):
    bpy.data.objects.remove(ob, do_unlink=True)
for coll in list(bpy.data.collections):
    bpy.data.collections.remove(coll)
scene = bpy.context.scene
scene.render.engine = "BLENDER_EEVEE"


def collection(name, parent=None):
    c = bpy.data.collections.new(name)
    (parent or scene.collection).children.link(c)
    return c


def C(r, g, b, a=1.0):
    f = lambda c: c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4
    return (f(r), f(g), f(b), a)


# ---------------------------------------------------------------- meshes from grids
def graded(lo, hi, in_lo, in_hi, step_in, step_out, grow=1.06):
    pts = list(np.arange(in_lo, in_hi + 1e-6, step_in))
    s, v = step_in, in_hi
    while v < hi:
        s = min(s * grow, step_out)
        v += s
        pts.append(min(v, hi))
    s, v = step_in, in_lo
    while v > lo:
        s = min(s * grow, step_out)
        v -= s
        pts.insert(0, max(v, lo))
    return np.array(pts)


def mesh_from_grid(name, xs, ys, Z, keep_face=None):
    X, Y = np.meshgrid(xs, ys)
    nx, ny = len(xs), len(ys)
    idx = np.arange(nx * ny).reshape(ny, nx)
    quads = np.stack([idx[:-1, :-1], idx[:-1, 1:], idx[1:, 1:], idx[1:, :-1]], axis=-1).reshape(-1, 4)
    if keep_face is not None:
        quads = quads[keep_face(X.ravel()[quads].mean(axis=1), Y.ravel()[quads].mean(axis=1))]
    me = bpy.data.meshes.new(name)
    co = np.stack([X.ravel(), Y.ravel(), Z.ravel()], axis=-1).astype(np.float32)
    me.vertices.add(len(co))
    me.vertices.foreach_set("co", co.ravel())
    nq = len(quads)
    me.loops.add(nq * 4)
    me.loops.foreach_set("vertex_index", quads.astype(np.int32).ravel())
    me.polygons.add(nq)
    me.polygons.foreach_set("loop_start", np.arange(0, nq * 4, 4, dtype=np.int32))
    me.update(calc_edges=True)
    me.validate()
    me.shade_smooth()
    return me, X, Y


def put_colour(me, name, rgb, a):
    att = me.color_attributes.new(name, "FLOAT_COLOR", "POINT")
    att.data.foreach_set("color", np.concatenate([rgb, a[:, None]], -1).astype(np.float32).ravel())


TONE_LIT = np.zeros((12, 3))
TONE_SHADE = np.zeros((12, 3))
for _i, (_l, _s) in LAYER_TONES.items():
    TONE_LIT[_i], TONE_SHADE[_i] = lin(_l), lin(_s)
FLOWER_LIT = np.array([lin(FLOWER_COLOURS[k][1]) for k in FLOWER_KINDS])


def _box_blur(A, k):
    """a separable box blur over k cells (index space), numpy only"""
    if k < 1:
        return A
    out = A
    for ax in (0, 1):
        c = np.cumsum(np.pad(out, [(k + 1, k) if a == ax else (0, 0) for a in (0, 1)], mode="edge"), axis=ax)
        hi = np.take(c, np.arange(2 * k + 1, c.shape[ax]), axis=ax)
        lo = np.take(c, np.arange(0, c.shape[ax] - 2 * k - 1), axis=ax)
        out = (hi - lo) / (2 * k + 1)
    return out


def terrain_mesh(name, xs, ys, keep_face=None):
    X, Y = np.meshgrid(xs, ys)
    z, lay, lw, G, dm, owner = height_full(X.ravel(), Y.ravel(), extras=True)
    Z = z.reshape(X.shape)
    gy, gx = np.gradient(Z, ys, xs)
    slope = np.hypot(gx, gy).ravel()
    me, X, Y = mesh_from_grid(name, xs, ys, Z, keep_face)
    m = ground_masks(X.ravel(), Y.ravel(), Z.ravel(), slope)
    put_colour(me, "mA", np.stack([m["rock"], m["path"], m["snow"]], -1), m["cliff"])      # rock, path, snow | cliff
    put_colour(me, "fc", FLOWER_LIT[m["kind"]], m["flower"])                                 # flower colour | amount
    put_colour(me, "tl", TONE_LIT[lay], lw)                                                  # layer's lit | how much
    put_colour(me, "ts", TONE_SHADE[lay], np.zeros_like(lw))                                 # layer's shade
    if MTN_ON:
        # the mountains' own masks: gully (1 = gully floor), cavity (+ = hollow, from the curvature), scree (fans
        # below the steep rock) | detail mask
        Zs = _box_blur(Z, 1)
        gys, gxs = np.gradient(Zs, ys, xs)
        cav = np.gradient(gxs, xs, axis=1) + np.gradient(gys, ys, axis=0)
        cav = np.clip(np.tanh(cav.ravel() * MTN.get("cav_k", 12.0)) * 0.5 + 0.5, 0.0, 1.0)
        steep = (np.hypot(gxs, gys) > 1.1).astype(np.float64)
        fan = _box_blur(steep, 4)
        sl2 = np.hypot(gxs, gys)
        scree = np.clip(fan * 2.0 - steep, 0.0, 1.0) * smoothstep(0.3, 0.5, sl2) * (1.0 - smoothstep(0.9, 1.1, sl2))
        put_colour(me, "mB", np.stack([G, cav, scree.ravel()], -1), dm)
        oa = me.attributes.new("own", "INT", "POINT")
        oa.data.foreach_set("value", owner.astype(np.int32))
    return bpy.data.objects.new(name, me), len(X.ravel()), len(me.polygons)


NEAR_X = (-720.0, 720.0)
NEAR_Y = (-420.0, 900.0)
TERRAIN = collection("TERRAIN")
ob_near, nv, nf = terrain_mesh("terrain_near", graded(NEAR_X[0], NEAR_X[1], -160, 160, 2.0, 10.0, 1.04),
                               graded(NEAR_Y[0], NEAR_Y[1], -80, 420, 2.0, 8.0, 1.03))
TERRAIN.objects.link(ob_near)
log("terrain_near", nv, "verts")


def far_keep(cx, cy):
    return ~((cx > NEAR_X[0]) & (cx < NEAR_X[1]) & (cy > NEAR_Y[0]) & (cy < NEAR_Y[1]))


def _with(axis, vals):
    a = np.union1d(axis, np.array(vals))
    keep = np.ones(len(a), bool)
    for v in vals:
        keep &= ~((np.abs(a - v) < 4.0) & (a != v))
    return a[keep]


_fs, _fg = (MTN["far_step"], MTN["far_grow"]) if MTN_ON else (240.0, 1.035)
ob_far, nv, nf = terrain_mesh("terrain_far", _with(graded(-18000, 18000, -1400, 1400, 14.0, _fs, _fg), NEAR_X),
                              _with(graded(-9000, 24000, -600, 2400, 14.0, _fs, _fg), NEAR_Y), keep_face=far_keep)
TERRAIN.objects.link(ob_far)
log("terrain_far", nv, "verts")


# ---------------------------------------------------------------- materials
class NB:
    """Small node-building helper for one material's node tree."""

    def __init__(self, mat):
        self.nt = mat.node_tree
        self.nt.nodes.clear()

    def put(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.nt.links.new(v, sock)
        else:
            sock.default_value = v

    def node(self, kind, inputs=None, **attrs):
        n = self.nt.nodes.new(kind)
        for k, v in attrs.items():
            setattr(n, k, v)
        for k, v in (inputs or {}).items():
            self.put(n.inputs[k], v)
        return n

    def math(self, op, a, b=0.0, clamp=False):
        return self.node("ShaderNodeMath", {0: a, 1: b}, operation=op, use_clamp=clamp).outputs[0]

    def mix(self, fac, a, b, blend="MIX"):
        return self.node("ShaderNodeMix", {0: fac, 6: a, 7: b}, data_type="RGBA", blend_type=blend).outputs[2]

    def maprange(self, v, a, b, c=0.0, d=1.0):
        return self.node("ShaderNodeMapRange", {0: v, 1: a, 2: b, 3: c, 4: d}).outputs[0]

    def noise(self, vec, scale, detail=2.0, rough=0.5):
        return self.node("ShaderNodeTexNoise", {"Vector": vec, "Scale": scale, "Detail": detail, "Roughness": rough}).outputs[0]

    def ramp(self, fac, stops, interp="LINEAR"):
        n = self.nt.nodes.new("ShaderNodeValToRGB")
        cr = n.color_ramp
        cr.interpolation = interp
        els = cr.elements
        els[0].position, els[0].color = stops[0]
        els[1].position, els[1].color = stops[-1]
        for p, c in stops[1:-1]:
            e = els.new(p)
            e.color = c
        self.put(n.inputs[0], fac)
        return n.outputs[0]

    def attr(self, name, kind="GEOMETRY"):
        return self.node("ShaderNodeAttribute", attribute_type=kind, attribute_name=name)

    def sep(self, col):
        return self.node("ShaderNodeSeparateColor", {0: col}).outputs

    def bw(self, col):
        return self.node("ShaderNodeRGBToBW", {0: col}).outputs[0]

    def out(self, surface=None, volume=None):
        o = self.nt.nodes.new("ShaderNodeOutputMaterial")
        if surface is not None:
            self.nt.links.new(surface, o.inputs["Surface"])
        if volume is not None:
            self.nt.links.new(volume, o.inputs["Volume"])

    def principled(self, colour, rough=1.0, spec=0.1):
        return self.node("ShaderNodeBsdfPrincipled", {"Base Color": colour, "Roughness": rough, "Specular IOR Level": spec}).outputs[0]

    def emit(self, colour):
        return self.node("ShaderNodeEmission", {"Color": colour, "Strength": 1.0}).outputs[0]

    # ---- the paint: light read back, cut into three values, coloured from a palette
    def probe(self, kind="ShaderNodeBsdfDiffuse"):
        b = self.node(kind, {"Color": (1, 1, 1, 1)})
        s = self.node("ShaderNodeShaderToRGB")
        self.nt.links.new(b.outputs[0], s.inputs[0])
        return s.outputs["Color"]

    def paint(self, lit, shade, mid=None, glow=None, trans=0.0, rim=None, rim_mask=None, edge_scale=None, cuts=None):
        light_rgb = self.probe()
        L = self.math("DIVIDE", self.bw(light_rgb), PAINT["full"])
        geo = self.node("ShaderNodeNewGeometry")
        nz = self.noise(geo.outputs["Position"], edge_scale or PAINT["edge_scale"], 2.0)
        Ln = self.math("ADD", L, self.math("MULTIPLY", self.math("SUBTRACT", nz, 0.5), PAINT["edge_noise"]))
        c1, c2 = cuts or PAINT["cut"]
        s = PAINT["soft"]
        t1 = self.maprange(Ln, c1 - s, c1 + s)
        t2 = self.maprange(Ln, c2 - s, c2 + s)
        midc = mid if mid is not None else self.mix(PAINT["mid"], shade, lit)
        col = self.mix(t2, self.mix(t1, shade, midc), lit)
        if rim is not None and PAINT["rim"] > 0:
            lw = self.node("ShaderNodeLayerWeight", {"Blend": 0.5})
            rmask = self.math("MULTIPLY", self.maprange(lw.outputs["Facing"], PAINT["rim_from"], 1.0), t2)
            if rim_mask is not None:
                rmask = self.math("MULTIPLY", rmask, rim_mask)
            col = self.mix(self.math("MULTIPLY", rmask, PAINT["rim"]), col, rim)
        if glow is not None and trans > 0 and PAINT["trans"] > 0:
            T = self.math("DIVIDE", self.bw(self.probe("ShaderNodeBsdfTranslucent")), PAINT["full"])
            col = self.mix(self.math("MINIMUM", self.math("MULTIPLY", T, trans * PAINT["trans"] * 2.0), 1.0), col, glow)
        if PAINT["real"] > 0:
            tint = self.node("ShaderNodeVectorMath", operation="SCALE")
            self.put(tint.inputs[0], light_rgb)
            tint.inputs["Scale"].default_value = 1.0 / PAINT["full"]
            k = self.mix(PAINT["real"], (1, 1, 1, 1), tint.outputs[0])
            col = self.mix(1.0, col, k, blend="MULTIPLY")
        return col

    # ---- real light: the palette colour as the surface's own colour, lit by the sun and the sky, with shadows
    def scale_col(self, col, f):
        return self.mix(1.0, col, f, blend="MULTIPLY")

    def real(self, albedo, glow=None, trans=0.0, ao_dist=None, root=False):
        """A diffuse surface of colour `albedo` (darker in its own folds: ambient occlusion; darker at a plant's root),
        with a share of light coming through it in `glow` colour (translucency) when `trans` > 0."""
        k = None
        if PAINT["ao"] > 0:
            ao = self.node("ShaderNodeAmbientOcclusion", {"Distance": ao_dist or PAINT["ao_dist"]})
            k = self.maprange(ao.outputs["AO"], 0.0, 1.0, 1.0 - PAINT["ao"], 1.0)
        if root and PAINT["root"] > 0:
            tc = self.node("ShaderNodeTexCoord")
            zz = self.node("ShaderNodeSeparateXYZ", {0: tc.outputs["Object"]}).outputs[2]
            rf = self.maprange(zz, 0.0, 0.6, 1.0 - PAINT["root"], 1.0)
            k = rf if k is None else self.math("MULTIPLY", k, rf)
        cs = self.cloud_shadow()
        if cs is not None:          # big soft cloud shadows: the own colour darker and cooler
            albedo = self.mix(cs, albedo, self.mix(1.0, albedo, C(*CLOUD_SHADOW["tint"]), blend="MULTIPLY"))
            if glow is not None:
                glow = self.mix(cs, glow, self.mix(1.0, glow, C(*CLOUD_SHADOW["tint"]), blend="MULTIPLY"))
        col = albedo if k is None else self.scale_col(albedo, k)
        d = self.node("ShaderNodeBsdfDiffuse", {"Color": col, "Roughness": 1.0}).outputs[0]
        if glow is None or trans <= 0 or PAINT["trans_real"] <= 0:
            return d
        g = glow if k is None else self.scale_col(glow, k)
        tr = self.node("ShaderNodeBsdfTranslucent", {"Color": g}).outputs[0]
        return self.node("ShaderNodeMixShader", {0: min(1.0, trans * PAINT["trans_real"]), 1: d, 2: tr}).outputs[0]

    def cloud_shadow(self):
        """0..1, 1 = in a cloud's shadow: a world pattern shifted along the NOON sun with height (so it lies on the land
        as a shadow from CLOUD_SHADOW["height"] would)."""
        if not CLOUD_SHADOW["on"]:
            return None
        az, el = math.radians(NOON["sun_az"]), math.radians(NOON["sun_el"])
        k = 1.0 / math.tan(el)
        geo = self.node("ShaderNodeNewGeometry")
        xyz = self.node("ShaderNodeSeparateXYZ", {0: geo.outputs["Position"]}).outputs
        lift = self.math("SUBTRACT", CLOUD_SHADOW["height"], xyz[2])
        px = self.math("ADD", xyz[0], self.math("MULTIPLY", lift, math.sin(az) * k))
        py = self.math("ADD", xyz[1], self.math("MULTIPLY", lift, math.cos(az) * k))
        vec = self.node("ShaderNodeCombineXYZ", {0: px, 1: py, 2: 0.0}).outputs[0]
        n = self.noise(vec, CLOUD_SHADOW["scale"], 3.0, 0.5)
        c, s = CLOUD_SHADOW["cover"], CLOUD_SHADOW["soft"]
        return self.maprange(n, 1.0 - c - s, 1.0 - c + s, 1.0, 0.0)

    def finish(self, real_shader, flat_colour):
        """The real surface, with PAINT["flat"] of the flat three-value paint mixed in (as its own light, scaled so it
        shows at its palette value under NOON's exposure)."""
        if PAINT["flat"] <= 0 or flat_colour is None:
            return real_shader
        em = self.node("ShaderNodeEmission", {"Color": flat_colour, "Strength": 2.0 ** (-NOON["exposure"])}).outputs[0]
        return self.node("ShaderNodeMixShader", {0: min(1.0, PAINT["flat"]), 1: real_shader, 2: em}).outputs[0]

    def wash(self, base, palette, seed, scale):
        """Patches of the palette's colours over `base`: each with one clean edge and one bled edge."""
        geo = self.node("ShaderNodeNewGeometry")
        col = base
        for i, c in enumerate(palette):
            mp = self.node("ShaderNodeMapping", {"Location": (seed * 13.1 + i * 7.3, seed * 5.7 - i * 3.1, i * 2.2)})
            self.nt.links.new(geo.outputs["Position"], mp.inputs[0])
            n = self.noise(mp.outputs[0], scale, 2.0, 0.45)
            a = 0.46 + 0.05 * i
            tt = self.math("DIVIDE", self.math("SUBTRACT", n, a), 0.14)
            hard = self.maprange(tt, 0.0, max(WASH["hard"], 0.002))
            bled = self.maprange(tt, 1.0, 1.0 - WASH["bleed"])
            m = self.math("MULTIPLY", self.math("MULTIPLY", hard, bled), WASH["strength"])
            col = self.mix(m, col, c)
        return col


def new_mat(name):
    m = bpy.data.materials.new(name)
    try:
        m.use_nodes = True
    except Exception:
        pass
    return m


def grey(v):
    return (v, v, v, 1.0)


def mountain_albedo(nb, geo):
    """the mountains' own colour (the light does the shading): rock on the steep in blocks and strata, scree fans
    below it, grass climbing in tongues up the gullies with rock showing through, snow above the snow line and,
    below it, in the gullies and hollows on the shaded side and on the ledges"""
    M = MTN
    xyz = nb.node("ShaderNodeSeparateXYZ", {0: geo.outputs["Position"]}).outputs
    nz = nb.node("ShaderNodeSeparateXYZ", {0: geo.outputs["Normal"]}).outputs[2]
    zpos = xyz[2]
    mB = nb.attr("mB")
    G, cav, scree = nb.sep(mB.outputs["Color"])[:3]
    n1 = nb.noise(geo.outputs["Position"], 1 / 140.0, 3.0, 0.55)
    n2 = nb.noise(geo.outputs["Position"], 1 / 45.0, 2.0, 0.5)
    # rock: steep faces, the edge broken by noise
    rk = nb.maprange(nb.math("ADD", nz, nb.math("MULTIPLY", nb.math("SUBTRACT", n2, 0.5), 0.12)), M["rock_nz"][0], M["rock_nz"][1])
    vor = nb.node("ShaderNodeTexVoronoi", {"Vector": geo.outputs["Position"], "Scale": 1.0 / M["block"]})
    pick = nb.sep(vor.outputs["Color"])[0]
    rc = nb.ramp(pick, [(0.0, C(*M["rock_cols"][0])), (0.3, C(*M["rock_cols"][1])), (0.55, C(*M["rock_cols"][2])),
                        (0.8, C(*M["rock_cols"][3])), (1.0, C(*M["rock_cols"][0]))], interp="CONSTANT")
    tilt = nb.node("ShaderNodeVectorMath", {0: geo.outputs["Position"], 1: M["strata_tilt"]}, operation="DOT_PRODUCT").outputs["Value"]
    band = nb.math("SINE", nb.math("ADD", nb.math("DIVIDE", tilt, M["strata"] / 6.283), nb.math("MULTIPLY", n1, 9.0)))
    rc = nb.mix(nb.maprange(band, -1.0, 1.0, 0.0, M["strata_k"]), rc, C(0.30, 0.27, 0.28), blend="MULTIPLY")
    rc = nb.mix(nb.maprange(band, 0.7, 1.0, 0.0, M["strata_k"]), rc, C(0.86, 0.80, 0.70))
    col = rc
    # scree fans
    col = nb.mix(nb.math("MULTIPLY", scree, 0.9), col, nb.mix(n2, C(*M["scree_col"]), C(*M["rock_cols"][2])))
    # grass below grass_top, higher in the gullies (tongues), not on the steep; rock outcrops through it
    gtop = nb.math("ADD", M["grass_top"], nb.math("ADD", nb.math("MULTIPLY", G, M["grass_tongue"]),
                                                   nb.math("MULTIPLY", nb.math("SUBTRACT", n1, 0.5), 160.0)))
    gr = nb.math("MULTIPLY", nb.maprange(nb.math("SUBTRACT", zpos, gtop), 10.0, -30.0), nb.math("SUBTRACT", 1.0, rk))
    outc = nb.maprange(nb.node("ShaderNodeTexVoronoi", {"Vector": geo.outputs["Position"], "Scale": 1 / 35.0},
                                feature="F1").outputs["Distance"], 0.25, 0.18, 0.0, M["outcrop"])
    gr = nb.math("MULTIPLY", gr, nb.math("SUBTRACT", 1.0, outc))
    gcol = nb.mix(n2, C(*M["grass_col"]), C(*M["grass_col2"]))
    col = nb.mix(gr, col, gcol)
    # snow
    zl = nb.math("ADD", SNOW_Z, nb.math("MULTIPLY", nb.math("SUBTRACT", n1, 0.5), 2.0 * SNOW_NOISE))
    s_top = nb.math("MULTIPLY", nb.maprange(zpos, nb.math("SUBTRACT", zl, 40.0), nb.math("ADD", zl, 40.0)),
                    nb.maprange(nz, M["snow_nz"] - 0.1, M["snow_nz"] + 0.05))
    a_, e_ = math.radians(BL_SUN["az"]), math.radians(BL_SUN["el"])
    ndl = nb.node("ShaderNodeVectorMath", {0: geo.outputs["Normal"],
                                           1: (math.sin(a_) * math.cos(e_), math.cos(a_) * math.cos(e_), math.sin(e_))},
                  operation="DOT_PRODUCT").outputs["Value"]
    shade_side = nb.maprange(ndl, 0.45, 0.05)
    # (the streaks run on above the snow line too: snow lies in every gully up there, the ribs between stay rock)
    streak = nb.math("MULTIPLY", nb.maprange(G, 0.45, 0.8), nb.maprange(zpos, nb.math("SUBTRACT", zl, M["snow_streak"]),
                                                                         nb.math("SUBTRACT", zl, 30.0)))
    streak = nb.math("MULTIPLY", streak, nb.math("ADD", 0.35, nb.math("MULTIPLY", shade_side, 0.65)))
    streak = nb.math("MULTIPLY", streak, nb.maprange(cav, 0.45, 0.6))
    ledge = nb.math("MULTIPLY", nb.maprange(nz, 0.86, 0.93), nb.maprange(zpos, nb.math("SUBTRACT", zl, 200.0), zl))
    snow = nb.math("MAXIMUM", s_top, nb.math("MAXIMUM", streak, nb.math("MULTIPLY", ledge, 0.85)))
    col = nb.mix(snow, col, C(*M["snow_col"]))
    return col


def mat_ground():
    m = new_mat("ground")
    nb = NB(m)
    mA = nb.attr("mA")
    rock, path, snow = nb.sep(mA.outputs["Color"])
    cliff = mA.outputs["Alpha"]
    if CLAY:
        nb.out(nb.principled(nb.mix(snow, grey(CLAY_GREY), grey(CLAY_SNOW)), 1.0, 0.05))
        return m
    fc = nb.attr("fc")
    tl = nb.attr("tl")
    ts = nb.attr("ts")
    geo = nb.node("ShaderNodeNewGeometry")
    # grass: washes of yellow-greens in the light, of emeralds in the shade (the same patches)
    g_lit = nb.wash(C(*GRASS_LIT[0]), [C(*c) for c in GRASS_LIT[1:]], 1, WASH["scale"][0])
    g_lit = nb.wash(g_lit, [C(*GRASS_LIT[2])], 2, WASH["scale"][1])
    g_sh = nb.wash(C(*GRASS_SHADE[0]), [C(*c) for c in GRASS_SHADE[1:]], 1, WASH["scale"][0])
    g_sh = nb.wash(g_sh, [C(*GRASS_SHADE[2])], 2, WASH["scale"][1])
    # flowers: speckled near the camera, bands of colour far away
    cam = nb.node("ShaderNodeCameraData")
    near = nb.maprange(cam.outputs["View Distance"], FLOWERS_GROUND["near"][1], FLOWERS_GROUND["near"][0])
    speck = nb.node("ShaderNodeTexVoronoi", {"Vector": geo.outputs["Position"], "Scale": FLOWERS_GROUND["speck"]}).outputs["Distance"]
    amount = fc.outputs["Alpha"]
    spot = nb.maprange(speck, nb.math("MULTIPLY", amount, 0.55), nb.math("ADD", nb.math("MULTIPLY", amount, 0.55), 0.06), 1.0, 0.0)
    fmask = nb.math("ADD", nb.math("MULTIPLY", amount, nb.math("SUBTRACT", 1.0, near)), nb.math("MULTIPLY", spot, near))
    f_lit = fc.outputs["Color"]
    f_sh = nb.mix(0.62, f_lit, C(0.30, 0.06, 0.16))
    lit = nb.mix(fmask, g_lit, f_lit)
    sh = nb.mix(fmask, g_sh, f_sh)
    # the path (only with TRAIL_ON), rock (warm and cool patches), snow, the cliffs sinking into deep blue-violet
    if TRAIL_ON:
        lit = nb.mix(path, lit, C(*PATH["lit"]))
        sh = nb.mix(path, sh, C(*PATH["shade"]))
    rn = nb.maprange(nb.noise(geo.outputs["Position"], 1 / 60.0, 2.0), 0.45, 0.55)
    r_lit = nb.mix(rn, C(*ROCK_WARM[0]), C(*ROCK_COOL[0]))
    r_sh = nb.mix(rn, C(*ROCK_WARM[1]), C(*ROCK_COOL[1]))
    lit = nb.mix(rock, lit, r_lit)
    sh = nb.mix(rock, sh, r_sh)
    # each ridge's own colours
    lw = tl.outputs["Alpha"]
    if CYCLES:
        # the base colours stay (green low, warm rock on the steep); the layer's tones tint them: its lit tone on the
        # faces toward the sun, its (cool) shade tone on the faces away
        a_, e_ = math.radians(BL_SUN["az"]), math.radians(BL_SUN["el"])
        ndl = nb.node("ShaderNodeVectorMath", {0: geo.outputs["Normal"],
                                               1: (math.sin(a_) * math.cos(e_), math.cos(a_) * math.cos(e_), math.sin(e_))},
                      operation="DOT_PRODUCT").outputs["Value"]
        nl = nb.maprange(ndl, BL_TONE["nl"][0], BL_TONE["nl"][1])
        tone = nb.mix(nl, nb.mix(BL_TONE["shade_k"], tl.outputs["Color"], ts.outputs["Color"]), tl.outputs["Color"])
        # on the steep rock the layer tint backs off, so warm grey-ochre rock shows (rock_keep of it)
        kf = nb.math("MULTIPLY", nb.math("MULTIPLY", lw, BL_TONE["layer_k"]),
                     nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", rock, BL_TONE["rock_keep"])))
        lit = nb.mix(kf, lit, tone)
        BL_FILL_SOCK.clear()
        BL_FILL_SOCK.append(nl)
    else:
        lit = nb.mix(lw, lit, tl.outputs["Color"])
    sh = nb.mix(lw, sh, ts.outputs["Color"])
    mid = nb.mix(PAINT["mid"], sh, lit)
    lit = nb.mix(snow, lit, C(*SNOW[0]))
    mid = nb.mix(snow, mid, C(*SNOW[1]))
    sh = nb.mix(snow, sh, C(*SNOW[2]))
    lit = nb.mix(cliff, lit, C(*CLIFF_DEEP))
    mid = nb.mix(cliff, mid, C(*CLIFF_DEEP))
    sh = nb.mix(cliff, sh, C(*CLIFF_DEEP))
    flat = nb.paint(lit, sh, mid=mid, rim=C(*LAYER_RIM), rim_mask=lw) if PAINT["flat"] > 0 else None
    if MTN_ON:
        lit = nb.mix(nb.attr("mB").outputs["Alpha"], lit, mountain_albedo(nb, geo))
    if CYCLES:      # near the cameras the ground is the dark gaps between the grass tufts
        nearf = nb.maprange(cam.outputs["View Distance"], BL_GROUND["near_d"][1], BL_GROUND["near_d"][0])
        nearf = nb.math("MULTIPLY", nearf, nb.math("SUBTRACT", 1.0, nb.math("MAXIMUM", rock, nb.math("MAXIMUM", snow, cliff))))
        if BL_GROUND["as_grass"]:    # the same two colours, by the same slow noise, as the grass blades' lower part
            gnz = nb.node("ShaderNodeTexNoise", {"Vector": geo.outputs["Position"], "Scale": K.BLADE["patch_scale"],
                                                 "Detail": 2.0})
            near_col = nb.mix(nb.maprange(gnz.outputs["Fac"], K.BLADE["patch_lo"], K.BLADE["patch_hi"]),
                              C(*K.BLADE["ground"]), C(*K.BLADE["ground2"]))
        else:
            near_col = C(*BL_GROUND["near"])
        lit = nb.mix(nearf, lit, near_col)
    shader = nb.finish(nb.real(lit, ao_dist=PAINT["ao_dist_ground"]), flat)
    if CYCLES and BL_GROUND["as_grass"] and K.BLADE.get("ground_emit", 0) > 0:
        gem = nb.node("ShaderNodeEmission", {"Color": near_col, "Strength": 1.0})
        shader = nb.node("ShaderNodeMixShader", {0: nb.math("MULTIPLY", nearf, K.BLADE["ground_emit"]), 1: shader,
                                                 2: gem.outputs[0]}).outputs[0]
    if CYCLES and BL_RIM["amt"] > 0:
        # the ridges against the light: a pale line where a slope turns up toward the sun at the silhouette
        lwn = nb.node("ShaderNodeLayerWeight", {"Blend": 0.5})
        geo2 = nb.node("ShaderNodeNewGeometry")
        a_, e_ = math.radians(BL_SUN["az"]), math.radians(BL_SUN["el"])
        dt = nb.node("ShaderNodeVectorMath", {0: geo2.outputs["Normal"],
                                              1: (math.sin(a_) * math.cos(e_), math.cos(a_) * math.cos(e_), math.sin(e_))},
                     operation="DOT_PRODUCT").outputs["Value"]
        rm = nb.math("MULTIPLY", nb.maprange(lwn.outputs["Facing"], BL_RIM["from"], 1.0), nb.maprange(dt, 0.0, 0.6))
        rm = nb.math("MULTIPLY", rm, nb.maprange(lw, 0.0, 0.5))
        rm = nb.math("MULTIPLY", rm, nb.math("SUBTRACT", 1.0, nearf))
        snowy = nb.mix(snow, C(*BL_RIM["colour"]), C(*BL_RIM["snow"]))
        em = nb.node("ShaderNodeEmission", {"Color": snowy, "Strength": nb.math("MULTIPLY", rm, BL_RIM["amt"])})
        shader = nb.node("ShaderNodeAddShader", {0: shader, 1: em.outputs[0]}).outputs[0]
    if CYCLES and BL_TONE["fill"] > 0:
        # the sky in the shade of distant slopes: a cool fill on the faces away from the sun, from fill_d[0] m to
        # full at fill_d[1] m (near ground keeps its deep shade)
        ff = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, BL_FILL_SOCK[0]),
                     nb.maprange(cam.outputs["View Distance"], BL_TONE["fill_d"][0], BL_TONE["fill_d"][1]))
        fc_ = nb.mix(1.0, lit, C(*BL_TONE["fill_col"]), blend="MULTIPLY")
        em = nb.node("ShaderNodeEmission", {"Color": fc_, "Strength": nb.math("MULTIPLY", ff, BL_TONE["fill"])})
        shader = nb.node("ShaderNodeAddShader", {0: shader, 1: em.outputs[0]}).outputs[0]
    if CYCLES:
        shader = K.air_haze(m.node_tree, shader)
    nb.out(shader)
    return m


def mat_plain(name, clay_value, colour):
    m = new_mat(name)
    nb = NB(m)
    nb.out(nb.principled(grey(clay_value) if CLAY else colour, 1.0, 0.05))
    return m


def mat_paint(name, clay_value, lit, shade, glow=None, trans=0.0, plant=False):
    """A surface in real light, its own colour `lit` (plants: darker at the root and in their clumps, and
    `glow` when the light comes through them), with PAINT["flat"] of the flat three-value paint."""
    m = new_mat(name)
    nb = NB(m)
    if CLAY:
        nb.out(nb.principled(grey(clay_value), 1.0, 0.05))
    else:
        g = C(*glow) if glow else None
        flat = nb.paint(C(*lit), C(*shade), glow=g, trans=trans) if PAINT["flat"] > 0 else None
        sh_ = nb.finish(nb.real(C(*lit), glow=g, trans=trans, root=plant), flat)
        if CYCLES and name == "tower":      # the landmark: a little light of its own, so it reads white, not grey
            em_ = nb.node("ShaderNodeEmission", {"Color": C(*lit), "Strength": BL_TOWER["glow"]}).outputs[0]
            sh_ = nb.node("ShaderNodeAddShader", {0: sh_, 1: em_}).outputs[0]
        nb.out(K.air_haze(m.node_tree, sh_, air_k=BL_TOWER["air_k"] if name == "tower" else 1.0) if CYCLES else sh_)
    if plant:
        m.use_backface_culling = False
    return m


def mat_petal(name, kind):
    """Petals: root to tip a soft gradient (object space: the head's centre is at the origin's top), translucent."""
    root, tip, glow, shade = FLOWER_COLOURS[kind]
    m = new_mat(name)
    nb = NB(m)
    if CLAY:
        nb.out(nb.principled(grey(0.8), 1.0, 0.05))
        return m
    tc = nb.node("ShaderNodeTexCoord")
    xyz = nb.node("ShaderNodeSeparateXYZ", {0: tc.outputs["Object"]})
    rad = nb.math("SQRT", nb.math("ADD", nb.math("MULTIPLY", xyz.outputs[0], xyz.outputs[0]), nb.math("MULTIPLY", xyz.outputs[1], xyz.outputs[1])))
    g = nb.maprange(rad, 0.02, PETAL_R)
    lit = nb.ramp(g, [(0.0, C(*root)), (0.55, nb_mixc(root, tip, 0.6)), (1.0, C(*tip))])
    sh = nb.mix(g, C(*shade), nb_mixc(shade, root, 0.4))
    glow_c = nb.mix(g, nb_mixc(root, glow, 0.6), C(*glow))          # thin tips glow brighter than the root
    flat = nb.paint(lit, sh, glow=C(*glow), trans=1.0) if PAINT["flat"] > 0 else None
    nb.out(nb.finish(nb.real(lit, glow=glow_c, trans=1.3), flat))
    m.use_backface_culling = False
    return m


def nb_mixc(a, b, t):
    return C(*[a[i] + (b[i] - a[i]) * t for i in range(3)])


def mat_cloud(name="cloud", edge=CLOUD_EDGE, glow=None, sea=False):
    glow = CLOUD_GLOW if glow is None else glow
    m = new_mat(name)
    m.surface_render_method = "DITHERED"
    m.use_transparent_shadow = True
    nb = NB(m)
    tc = nb.node("ShaderNodeTexCoord")
    lw = nb.node("ShaderNodeLayerWeight", {"Blend": 0.5})
    nz = nb.noise(tc.outputs["Object"], 1 / 120.0, 3.0)
    facing = nb.math("ADD", lw.outputs["Facing"], nb.math("MULTIPLY", nb.math("SUBTRACT", nz, 0.5), 0.35))
    alpha = nb.maprange(facing, 1.0 - max(edge, 0.01), 1.0, 1.0, 0.0) if edge > 0 else 1.0
    if CLAY:
        base = grey(CLAY_CLOUD)
        p = nb.node("ShaderNodeBsdfPrincipled", {"Base Color": base, "Roughness": 1.0, "Specular IOR Level": 0.0,
                                                  "Alpha": alpha, "Emission Color": base, "Emission Strength": glow / 0.75})
        surf = p.outputs[0]
    else:
        lit, mid, sh = C(*CLOUD_PAINT["lit"]), C(*CLOUD_PAINT["mid"]), C(*CLOUD_PAINT["shade"])
        if sea:      # the troughs go pale blue-violet
            geo = nb.node("ShaderNodeNewGeometry")
            zz = nb.node("ShaderNodeSeparateXYZ", {0: geo.outputs["Position"]}).outputs[2]
            if CYCLES:   # the puffs: tops near z - drop + trough, valleys at z - drop
                _zb = CLOUD_SEA["z"] - BL_SEA["drop"]
                tr = nb.maprange(zz, _zb + BL_SEA["trough"] * 0.8, _zb + BL_SEA["trough"] * 0.1)
            else:
                tr = nb.maprange(zz, CLOUD_SEA["z"] + CLOUD_SEA["roll"] * 0.6, CLOUD_SEA["z"] - CLOUD_SEA["roll"] * 0.4)
            sh = nb.mix(tr, sh, C(*CLOUD_PAINT["trough"]))
            mid = nb.mix(tr, mid, C(*CLOUD_PAINT["trough"]))
            lit = nb.mix(nb.math("MULTIPLY", tr, BL_CLOUD["sea_trough"] if CYCLES else 0.5), lit, C(*CLOUD_PAINT["trough"]))
        if CYCLES:      # lit faces no brighter than ~0.95 on screen
            lit = nb.mix(1.0, lit, (BL_CLOUD["albedo"],) * 3 + (1.0,), blend="MULTIPLY")
        flat =nb.paint(lit, sh, mid=mid, edge_scale=1 / 60.0, cuts=CLOUD_PAINT["cut"]) if PAINT["flat"] > 0 else None
        d = nb.node("ShaderNodeBsdfDiffuse", {"Color": lit, "Roughness": 1.0}).outputs[0]
        tr_ = nb.node("ShaderNodeBsdfTranslucent", {"Color": lit}).outputs[0]
        d = nb.node("ShaderNodeMixShader", {0: BL_CLOUD["trans"] if CYCLES else 0.2, 1: d, 2: tr_}).outputs[0]
        fill_k = (BL_CLOUD["fill_sea"] if sea else BL_CLOUD["fill"]) if CYCLES else PAINT["fill"]
        fill = nb.node("ShaderNodeEmission", {"Color": sh, "Strength": fill_k * 2.0 ** (-NOON["exposure"])}).outputs[0]
        em = nb.finish(nb.node("ShaderNodeAddShader", {0: d, 1: fill}).outputs[0], flat)
        if CYCLES and not sea and BL_CLOUD["edge"] > 0:
            # the silver lining: the edge of a cloud against the light glows (painted, like the leaves' edge line)
            ef = nb.maprange(lw.outputs["Facing"], BL_CLOUD["edge_from"], 1.0)
            geo3 = nb.node("ShaderNodeNewGeometry")
            a3 = math.radians(BL_SUN["az"])
            tw3 = nb.node("ShaderNodeVectorMath", {0: geo3.outputs["Normal"], 1: (math.sin(a3), math.cos(a3), 0.6)},
                          operation="DOT_PRODUCT").outputs["Value"]          # the edge on the sun's side only
            ef = nb.math("MULTIPLY", ef, nb.maprange(tw3, 0.0, 0.8))
            ge = nb.node("ShaderNodeEmission", {"Color": C(*BL_CLOUD["edge_col"]), "Strength": nb.math("MULTIPLY", ef, BL_CLOUD["edge"])})
            em = nb.node("ShaderNodeAddShader", {0: em, 1: ge.outputs[0]}).outputs[0]
        if CYCLES and sea and BL_CLOUD["sea_glow"] > 0:
            # the cloud sea toward the sun: the roll tops glow warm (it is lit from the front, through its own body)
            geo2 = nb.node("ShaderNodeNewGeometry")
            a_, e_ = math.radians(BL_SUN["az"]), math.radians(BL_SUN["el"])
            nz_ = nb.node("ShaderNodeVectorMath", {0: geo2.outputs["Normal"],
                                                   1: (math.sin(a_) * math.cos(e_), math.cos(a_) * math.cos(e_), math.sin(e_))},
                          operation="DOT_PRODUCT").outputs["Value"]     # the roll faces toward the sun
            gs = nb.node("ShaderNodeEmission", {"Color": C(*BL_CLOUD["sea_col"]),
                                                 "Strength": nb.math("MULTIPLY", nb.maprange(nz_, BL_CLOUD["sea_from"], 1.0, 0.0, 1.0), BL_CLOUD["sea_glow"])})
            em = nb.node("ShaderNodeAddShader", {0: em, 1: gs.outputs[0]}).outputs[0]
        if CYCLES:
            em = K.air_haze(nb.nt, em, haze=False)
        tp = nb.node("ShaderNodeBsdfTransparent")
        mx = nb.node("ShaderNodeMixShader", {0: alpha})
        nb.nt.links.new(tp.outputs[0], mx.inputs[1])
        nb.nt.links.new(em, mx.inputs[2])
        nb.out(mx.outputs[0])
        return m
    tr_ = nb.node("ShaderNodeBsdfTranslucent", {"Color": base})
    tr_mix = nb.node("ShaderNodeMixShader", {0: 0.25})
    nb.nt.links.new(surf, tr_mix.inputs[1])
    trt = nb.node("ShaderNodeMixShader", {0: alpha})
    tp = nb.node("ShaderNodeBsdfTransparent")
    nb.nt.links.new(tp.outputs[0], trt.inputs[1])
    nb.nt.links.new(tr_.outputs[0], trt.inputs[2])
    nb.nt.links.new(trt.outputs[0], tr_mix.inputs[2])
    nb.out(tr_mix.outputs[0])
    return m


def mat_trail():
    m = new_mat("trail")
    nb = NB(m)
    if CLAY:
        nb.out(nb.principled(grey(TRAIL["grey"]), 1.0, 0.05))
        return m
    m.surface_render_method = "DITHERED"
    across = nb.attr("across").outputs["Fac"]
    geo = nb.node("ShaderNodeNewGeometry")
    n = nb.noise(geo.outputs["Position"], 1 / 1.2, 2.0)
    edge = nb.math("ADD", nb.math("ABSOLUTE", across), nb.math("MULTIPLY", nb.math("SUBTRACT", n, 0.5), TRAIL["ragged"] * 2.0))
    alpha = nb.maprange(edge, 0.95, 0.75)                # grass creeps in from the sides, unevenly
    col = nb.paint(C(*PATH["lit"]), C(*PATH["shade"]))
    tp = nb.node("ShaderNodeBsdfTransparent")
    mx = nb.node("ShaderNodeMixShader", {0: alpha})
    nb.nt.links.new(tp.outputs[0], mx.inputs[1])
    nb.nt.links.new(nb.emit(col), mx.inputs[2])
    nb.out(mx.outputs[0])
    return m


PETAL_R = 0.32           # the petals' radius in the flower placeholders (object space)
M_GROUND = mat_ground()
ob_near.data.materials.append(M_GROUND)
ob_far.data.materials.append(M_GROUND)
M_ROCK = mat_paint("boulder", CLAY_GREY * 0.95, ROCK_WARM[0], ROCK_WARM[1])
M_ROCK2 = mat_paint("stone_cool", CLAY_GREY * 0.95, ROCK_COOL[0], ROCK_COOL[1])
if CYCLES and BL_BOULDER["on"]:
    # the meadow's boulders (the lead, 2026-11-20, on the look-round walk: near-black lumps against the light): the
    # walls' rock colour, lit by the scene, with an unlit cool share so the shade side is blue-violet, not black
    def _mat_boulder(name, col):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        nt = m.node_tree
        nt.nodes.clear()
        out = nt.nodes.new("ShaderNodeOutputMaterial")
        dif = nt.nodes.new("ShaderNodeBsdfDiffuse")
        dif.inputs["Color"].default_value = C(*col)
        em = nt.nodes.new("ShaderNodeEmission")
        em.inputs["Color"].default_value = C(*[a * b for a, b in zip(col, BL_BOULDER["shade_tint"])])
        mx = nt.nodes.new("ShaderNodeMixShader")
        mx.inputs[0].default_value = BL_BOULDER["emit"]
        nt.links.new(dif.outputs[0], mx.inputs[1])
        nt.links.new(em.outputs[0], mx.inputs[2])
        nt.links.new(mx.outputs[0], out.inputs["Surface"])
        return m
    M_ROCK = _mat_boulder("boulder_bl", BL_BOULDER["col"])
    M_ROCK2 = _mat_boulder("stone_cool_bl", BL_BOULDER["col2"])
M_STEM = mat_paint("stem", CLAY_GREY * 0.85, *PLANT["stem"], trans=1.0, plant=True)
M_GRASS = mat_paint("grass_blade", CLAY_GREY * 0.85, *PLANT["grass"], trans=1.0, plant=True)
M_BROAD = mat_paint("broadleaf", CLAY_DARK, *PLANT["broadleaf"], trans=0.5, plant=True)
M_BUD = mat_paint("bud", CLAY_DARK, *PLANT["bud"], trans=0.6, plant=True)
M_SHRUB = mat_paint("shrub", CLAY_GREY * 0.8, *PLANT["shrub"], trans=0.3, plant=True)
M_CENTRE = mat_paint("flower_centre", CLAY_GREY, (0.95, 0.78, 0.25), (0.45, 0.30, 0.10))
M_PETAL = {k: mat_petal(f"petal_{k}", k) for k in FLOWER_COLOURS}
M_TOWER = mat_paint("tower", 0.95, (0.99, 0.99, 1.0), (0.80, 0.84, 0.95))
M_TRAIL = mat_trail()
M_LULU_COAT = mat_plain("lulu_coat", 0.0, C(0.80, 0.58, 0.22))
M_LULU_HAIR = mat_plain("lulu_hair", 0.0, C(0.55, 0.22, 0.12))
M_LULU_DARK = mat_plain("lulu_legs", CLAY_DARK, C(0.10, 0.10, 0.12))
if CLAY:
    for _m, _c in ((M_LULU_COAT, C(*CLAY_LULU)), (M_LULU_HAIR, C(0.45, 0.22, 0.14))):
        _m.node_tree.nodes["Principled BSDF"].inputs["Base Color"].default_value = _c
M_CLOUD = mat_cloud()
M_CLOUDSEA = mat_cloud("cloud_sea", edge=0.0, glow=CLOUD_SEA["glow"], sea=True)


def add_rim(m):
    """Lulu against the light: a thin warm line where her silhouette turns away from the camera (painted, like
    the study's leaf edge; LULU_RIM strength 0 = off)"""
    if LULU_RIM["strength"] <= 0:
        return
    nt = m.node_tree
    out = [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"][0]
    src = out.inputs["Surface"].links[0].from_socket
    lw = nt.nodes.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = 0.5
    mr = nt.nodes.new("ShaderNodeMapRange")
    mr.inputs[1].default_value = LULU_RIM["from_"]
    mr.inputs[2].default_value = 1.0
    nt.links.new(lw.outputs["Facing"], mr.inputs[0])
    mul = nt.nodes.new("ShaderNodeMath")
    mul.operation = "MULTIPLY"
    mul.inputs[1].default_value = LULU_RIM["strength"]
    nt.links.new(mr.outputs[0], mul.inputs[0])
    em = nt.nodes.new("ShaderNodeEmission")
    em.inputs["Color"].default_value = C(*LULU_RIM["colour"])
    nt.links.new(mul.outputs[0], em.inputs["Strength"])
    ad = nt.nodes.new("ShaderNodeAddShader")
    nt.links.new(src, ad.inputs[0])
    nt.links.new(em.outputs[0], ad.inputs[1])
    nt.links.new(ad.outputs[0], out.inputs["Surface"])


if CYCLES:
    for _m in (M_LULU_COAT, M_LULU_HAIR, M_LULU_DARK):
        add_rim(_m)

# ---------------------------------------------------------------- the cloud sea: round rolls, creeping up the slopes
CLOUDS_COLL = collection("CLOUDS")
_cx = graded(-20000, 20000, -900, 900, 6.0, 500.0, 1.04)
_cy = graded(-2000, 30000, 200, 1600, 6.0, 500.0, 1.035)
_CX, _CY = np.meshgrid(_cx, _cy)
_rx, _ry = CLOUD_SEA["roll_size"]
_bil = np.abs(2.0 * fbm(_CX / _rx, _CY / _ry, 3, SEED + 400) - 1.0)        # billows: round tops, creased troughs
_bil = 1.0 - (1.0 - np.clip(_bil * 1.6, 0, 1)) ** 2
_sw = fbm(_CX / CLOUD_SEA["swell_size"], _CY / CLOUD_SEA["swell_size"], 3, SEED + 401)
_CZ = CLOUD_SEA["z"] + CLOUD_SEA["roll"] * (_bil - 0.5) + CLOUD_SEA["swell"] * (_sw - 0.5) * 2.0
if CLOUD_SEA["creep"] > 0:
    _tz = height(_CX.ravel(), _CY.ravel()).reshape(_CX.shape)
    z0 = CLOUD_SEA["z"]
    _CZ = _CZ + CLOUD_SEA["creep"] * smoothstep(z0 - 160.0, z0 - 20.0, _tz) * (1.0 - smoothstep(z0 + 30.0, z0 + 120.0, _tz))
def _mounds(X, Y, cell, rad, amp, seed, ystretch=1.0):
    """round puffs on a jittered grid: z = the highest of the hemispheres over (X, Y) (a cauliflower top)"""
    Ys = Y / ystretch
    ix = np.floor(X / cell).astype(np.int64)
    iy = np.floor(Ys / cell).astype(np.int64)
    out = np.zeros_like(X)
    for dx in (-1, 0, 1):
        for dy in (-1, 0, 1):
            cx, cy = ix + dx, iy + dy
            px = (cx + 0.15 + 0.7 * _hash(cx, cy, seed)) * cell
            py = (cy + 0.15 + 0.7 * _hash(cx, cy, seed + 1)) * cell
            r = cell * rad * (0.7 + 0.6 * _hash(cx, cy, seed + 3))
            d2 = ((X - px) ** 2 + (Ys - py) ** 2) / (r * r)
            out = np.maximum(out, amp * (0.45 + 0.55 * _hash(cx, cy, seed + 2)) * np.sqrt(np.clip(1.0 - d2, 0.0, 1.0)))
    return out


if CYCLES:
    # the cloud sea as heaped puffs (Roma's review via the lead: "一垄一垄鼓起的大云团"), big near the tip, flatter far
    _dt = np.hypot(_CX - TIP.x, _CY - TIP.y)
    _fade = 1.0 - BL_SEA["far_flat"] * smoothstep(BL_SEA["fade"][0], BL_SEA["fade"][1], _dt)
    _CZ = CLOUD_SEA["z"] - BL_SEA["drop"] + CLOUD_SEA["swell"] * (_sw - 0.5) * 1.0
    for (_cell, _rad, _amp, _sd, _ys) in BL_SEA["octaves"]:
        _CZ = _CZ + _mounds(_CX, _CY, _cell, _rad, _amp, SEED + _sd, _ys) * _fade
    if CLOUD_SEA["creep"] > 0:
        z0 = CLOUD_SEA["z"]
        _CZ = _CZ + CLOUD_SEA["creep"] * smoothstep(z0 - 160.0, z0 - 20.0, _tz) * (1.0 - smoothstep(z0 + 30.0, z0 + 120.0, _tz))
    log("cloud sea puffs: top", f"{_CZ[_dt < 2500].max():.0f}", "m near the tip (the tip is at", f"{route_z(ROUTE_L):.0f})")
_cme, _, _ = mesh_from_grid("cloud_sea", _cx, _cy, _CZ)
_cme.materials.append(M_CLOUDSEA)
ob_sea = bpy.data.objects.new("cloud_sea", _cme)
ob_sea.visible_shadow = bool(CYCLES and BL_SEA["shadow"])     # the puffs shade each other (the blue-violet valleys)
CLOUDS_COLL.objects.link(ob_sea)
log("cloud sea", len(_cme.vertices), "verts")

# ---------------------------------------------------------------- the trail (only with TRAIL_ON: a ribbon, ragged sides)
def make_trail():
    s = np.arange(0.0, ROUTE_L - TRAIL["stop"], 1.0)
    p = np.stack([np.interp(s, RS, RPTS[:, 0]), np.interp(s, RS, RPTS[:, 1])], -1)
    t = RTAN[np.minimum(s.astype(int), len(RTAN) - 1)]
    n = np.stack([-t[:, 1], t[:, 0]], -1) * TRAIL["width"] / 2.0
    lft, rgt = p + n, p - n
    lz = height(lft[:, 0], lft[:, 1]) + TRAIL["lift"]
    rz = height(rgt[:, 0], rgt[:, 1]) + TRAIL["lift"]
    verts = []
    for i in range(len(s)):
        verts += [(lft[i, 0], lft[i, 1], lz[i]), (rgt[i, 0], rgt[i, 1], rz[i])]
    me_ = bpy.data.meshes.new("trail")
    me_.from_pydata(verts, [], [(2 * i, 2 * i + 1, 2 * i + 3, 2 * i + 2) for i in range(len(s) - 1)])
    acr = me_.attributes.new("across", "FLOAT", "POINT")
    acr.data.foreach_set("value", np.tile(np.array([-1.0, 1.0], np.float32), len(s)))
    me_.materials.append(M_TRAIL)
    ob = bpy.data.objects.new("trail", me_)
    ob.visible_shadow = False
    collection("TRAIL").objects.link(ob)


if TRAIL_ON:
    make_trail()


# ---------------------------------------------------------------- placeholder shapes
def mesh_obj(name, verts, faces, mats, coll, smooth=True, mat_idx=None):
    me = bpy.data.meshes.new(name)
    me.from_pydata(verts, [], faces)
    me.update()
    if smooth:
        me.shade_smooth()
    for mm in (mats if isinstance(mats, (list, tuple)) else [mats]):
        me.materials.append(mm)
    if mat_idx is not None:
        me.polygons.foreach_set("material_index", np.array(mat_idx, np.int32))
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    ob.location = (0, 0, -5000)
    return ob


def lump_mesh(rng, segs=7, rings=4, flat=0.6, jitter=0.18):
    verts, faces = [], []
    for r in range(1, rings):
        th = math.pi * r / rings
        for s in range(segs):
            ph = 2 * math.pi * s / segs
            k = 1.0 + rng.uniform(-jitter, jitter)
            verts.append((math.sin(th) * math.cos(ph) * k, math.sin(th) * math.sin(ph) * k, math.cos(th) * flat * k))
    top = len(verts)
    verts.append((0, 0, flat))
    bot = len(verts)
    verts.append((0, 0, -flat))
    for s in range(segs):
        faces.append((top, s, (s + 1) % segs))
    for r in range(rings - 2):
        for s in range(segs):
            a, b = r * segs + s, r * segs + (s + 1) % segs
            faces.append((a, a + segs, b + segs, b))
    base = (rings - 2) * segs
    for s in range(segs):
        faces.append((bot, base + (s + 1) % segs, base + s))
    return verts, faces


def rock_mesh(rng, sub=2, flat=0.62):
    bm = bmesh.new()
    bmesh.ops.create_icosphere(bm, subdivisions=sub, radius=1.0)
    off = rng.uniform(0, 100)
    for v in bm.verts:
        n = v.co.normalized()
        k = 0.82 + 0.3 * (0.5 + 0.5 * math.sin(n.x * 3.1 + off) * math.cos(n.y * 2.3 - off)) + rng.uniform(-0.05, 0.05)
        v.co = Vector((n.x * k * rng.uniform(0.95, 1.05), n.y * k, n.z * k * flat))
        if v.co.z < -0.15:
            v.co.z = -0.15 + (v.co.z + 0.15) * 0.3
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(14), verts=bm.verts, edges=bm.edges)
    verts = [tuple(v.co) for v in bm.verts]
    faces = [tuple(v.index for v in f.verts) for f in bm.faces]
    bm.free()
    return verts, faces


def blade(verts, faces, idx, base, ang, length, width, rise, bend=0.35, segs=4):
    """A tapering blade from `base`, leaning out at `ang` and arching over."""
    dx, dy = math.cos(ang), math.sin(ang)
    b0 = len(verts)
    for i in range(segs + 1):
        t = i / segs
        out = length * (bend * t * t + (1 - rise) * t)
        up = length * rise * (t - 0.45 * bend * t * t)
        w = width * math.sin(math.pi * min(0.15 + 0.85 * t, 1.0)) * (1.0 - 0.8 * t) if t < 1 else 0.0
        cx, cy, cz = base[0] + dx * out, base[1] + dy * out, base[2] + up
        verts += [(cx - dy * w, cy + dx * w, cz), (cx + dy * w, cy - dx * w, cz)]
    for i in range(segs):
        a = b0 + 2 * i
        faces.append((a, a + 1, a + 3, a + 2))
        idx.append(0)


def flower_mesh(rng, petals=7, stem_h=1.0):
    """Stem (slot 0), petals (slot 1), centre (slot 2). The head's centre at (0, 0, stem_h), petals PETAL_R long."""
    verts, faces, idx = [], [], []
    lean = rng.uniform(-0.08, 0.08)
    for i in range(7):
        t = i / 6
        z = stem_h * t
        x = lean * t * t
        r = 0.014 * (1 - 0.5 * t)
        b = len(verts)
        verts += [(x - r, 0, z), (x + r, 0, z), (x, r * 1.4, z)]
        if i:
            for j in range(3):
                faces.append((b - 3 + j, b - 3 + (j + 1) % 3, b + (j + 1) % 3, b + j))
                idx.append(0)
    for _ in range(2):
        blade(verts, faces, idx, (0, 0, stem_h * rng.uniform(0.1, 0.4)), rng.uniform(0, 6.28), stem_h * 0.35, 0.03, 0.6)
    hx = lean
    cup = rng.uniform(0.25, 0.5)
    for p in range(petals):
        a = 2 * math.pi * p / petals + rng.uniform(-0.15, 0.15)
        dx, dy = math.cos(a), math.sin(a)
        b = len(verts)
        R = PETAL_R * rng.uniform(0.85, 1.05)
        pts = [(0.03, 0.0), (R * 0.45, 0.42), (R * 0.85, 0.36), (R, 0.0)]
        ring = []
        for rr, wf in pts:
            w = wf * R * 0.6
            z = stem_h + cup * rr * rr / R
            ring.append(((hx + dx * rr - dy * w, dy * rr + dx * w, z), (hx + dx * rr + dy * w, dy * rr - dx * w, z)))
        for (l, r_) in ring:
            verts += [l, r_]
        for k in range(len(ring) - 1):
            faces.append((b + 2 * k, b + 2 * k + 1, b + 2 * k + 3, b + 2 * k + 2))
            idx.append(1)
    b = len(verts)
    cv, cf = lump_mesh(rng, 8, 3, 0.6, 0.05)
    verts += [(hx + v[0] * 0.06, v[1] * 0.06, stem_h + 0.02 + v[2] * 0.04) for v in cv]
    for f_ in cf:
        faces.append(tuple(b + i for i in f_))
        idx.append(2)
    return verts, faces, idx


def tuft_mesh(rng, n=9):
    verts, faces, idx = [], [], []
    for _ in range(n):
        blade(verts, faces, idx, (rng.uniform(-0.06, 0.06), rng.uniform(-0.06, 0.06), 0), rng.uniform(0, 6.28),
              rng.uniform(0.6, 1.0), rng.uniform(0.025, 0.05), rng.uniform(0.75, 0.95), bend=0.25)
    return verts, faces, idx


def broadleaf_mesh(rng, n=5):
    verts, faces, idx = [], [], []
    for _ in range(n):
        blade(verts, faces, idx, (0, 0, 0), rng.uniform(0, 6.28), rng.uniform(0.7, 1.0), rng.uniform(0.16, 0.24),
              rng.uniform(0.55, 0.85), bend=0.45, segs=6)
    return verts, faces, idx


def bud_mesh(rng, h=1.0):
    verts, faces, idx = [], [], []
    blade(verts, faces, idx, (0, 0, 0), rng.uniform(0, 6.28), h * 0.35, 0.05, 0.7)
    for i in range(6):
        t = i / 5
        r = 0.012
        b = len(verts)
        verts += [(-r, 0, h * t * 0.85), (r, 0, h * t * 0.85), (0, r * 1.4, h * t * 0.85)]
        if i:
            for j in range(3):
                faces.append((b - 3 + j, b - 3 + (j + 1) % 3, b + (j + 1) % 3, b + j))
                idx.append(0)
    b = len(verts)
    cv, cf = lump_mesh(rng, 8, 5, 1.7, 0.06)
    verts += [(v[0] * 0.07, v[1] * 0.07, h * 0.85 + 0.1 + v[2] * 0.07) for v in cv]
    for f_ in cf:
        faces.append(tuple(b + i for i in f_))
        idx.append(1)
    return verts, faces, idx


PH = {}


def placeholder(name, builders):
    """PLACEHOLDER_<name>: the given shapes, or the model ASSET_<NAME> points at (meshes joined, our first material)."""
    coll = collection(f"PLACEHOLDER_{name}")
    PH[name] = coll
    path = ASSETS.get(name, "")
    if path and os.path.isfile(path):
        try:
            before = set(bpy.data.objects)
            bpy.ops.import_scene.gltf(filepath=path)
            new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
            if new:
                for o in bpy.context.view_layer.objects:
                    o.select_set(False)
                for o in new:
                    o.select_set(True)
                bpy.context.view_layer.objects.active = new[0]
                if len(new) > 1:
                    bpy.ops.object.join()
                ob = bpy.context.view_layer.objects.active
                for c in list(ob.users_collection):
                    c.objects.unlink(ob)
                coll.objects.link(ob)
                ob.location = (0, 0, -5000)
                mats = builders[0][1]
                ob.data.materials.clear()
                for mm in (mats if isinstance(mats, (list, tuple)) else [mats]):
                    ob.data.materials.append(mm)
                log("asset", name, "<-", path)
                return coll
        except Exception as e:
            log("asset", name, "could not be loaded:", e, "- using the placeholder")
    for i, (make, mats, smooth) in enumerate(builders):
        v, f, idx = make()
        mesh_obj(f"{name}_{chr(97 + i)}", v, f, mats, coll, smooth=smooth, mat_idx=idx)
    return coll


rng = random.Random(SEED)
PROTO = collection("PLACEHOLDER_protos_hidden")
_mats_flower = lambda k: [M_STEM, M_PETAL[k], M_CENTRE]
placeholder("flower_pink", [(lambda: flower_mesh(rng, 7), _mats_flower("pink"), True),
                            (lambda: flower_mesh(rng, 8), _mats_flower("coral"), True),
                            (lambda: flower_mesh(rng, 6), _mats_flower("pink"), True)])
placeholder("flower_white", [(lambda: flower_mesh(rng, 11), _mats_flower("white"), True),
                             (lambda: flower_mesh(rng, 9), _mats_flower("white"), True)])
placeholder("flower_yellow", [(lambda: flower_mesh(rng, 6), _mats_flower("yellow"), True)])
placeholder("flower_blue", [(lambda: flower_mesh(rng, 5), _mats_flower("blue"), True)])
placeholder("grass_tuft", [(lambda: tuft_mesh(rng, 9), [M_GRASS], True), (lambda: tuft_mesh(rng, 12), [M_GRASS], True)])
placeholder("broadleaf", [(lambda: broadleaf_mesh(rng, 5), [M_BROAD], True), (lambda: broadleaf_mesh(rng, 4), [M_BROAD], True)])
placeholder("bud", [(lambda: bud_mesh(rng), [M_STEM, M_BUD], True)])
placeholder("shrub", [(lambda: (*lump_mesh(rng, 11, 6, 0.6, 0.2), None), [M_SHRUB], True)] * 3)
placeholder("boulder", [(lambda: (*rock_mesh(rng), None), [M_ROCK], False)] * 3 + [(lambda: (*rock_mesh(rng), None), [M_ROCK2], False)] * 2)
placeholder("stones", [(lambda: (*rock_mesh(rng, 1, 0.5), None), [M_ROCK2], False)] * 3)


def scatter_group(name, coll):
    ng = bpy.data.node_groups.new(name, "GeometryNodeTree")
    ng.interface.new_socket("Geometry", in_out="INPUT", socket_type="NodeSocketGeometry")
    ng.interface.new_socket("Geometry", in_out="OUTPUT", socket_type="NodeSocketGeometry")
    gi = ng.nodes.new("NodeGroupInput")
    go = ng.nodes.new("NodeGroupOutput")
    ci = ng.nodes.new("GeometryNodeCollectionInfo")
    ci.inputs["Collection"].default_value = coll
    ci.inputs["Separate Children"].default_value = True
    ci.inputs["Reset Children"].default_value = True
    iop = ng.nodes.new("GeometryNodeInstanceOnPoints")
    iop.inputs["Pick Instance"].default_value = True

    def named(nm, dt):
        n = ng.nodes.new("GeometryNodeInputNamedAttribute")
        n.data_type = dt
        n.inputs["Name"].default_value = nm
        return n.outputs["Attribute"]

    e2r = ng.nodes.new("FunctionNodeEulerToRotation")
    ng.links.new(named("rot", "FLOAT_VECTOR"), e2r.inputs[0])
    ng.links.new(gi.outputs[0], iop.inputs["Points"])
    ng.links.new(ci.outputs[0], iop.inputs["Instance"])
    ng.links.new(named("var", "INT"), iop.inputs["Instance Index"])
    ng.links.new(e2r.outputs[0], iop.inputs["Rotation"])
    ng.links.new(named("scl", "FLOAT_VECTOR"), iop.inputs["Scale"])
    ng.links.new(iop.outputs[0], go.inputs[0])
    return ng


SCATTER = collection("SCATTER")


def scatter(name, kind, pts, scl, rot, rng_):
    n = len(pts)
    if n == 0:
        return
    nv = max(1, len(PH[kind].objects))
    me = bpy.data.meshes.new(name)
    me.vertices.add(n)
    me.vertices.foreach_set("co", np.asarray(pts, np.float32).ravel())
    for nm, arr in (("rot", rot), ("scl", scl)):
        a = me.attributes.new(nm, "FLOAT_VECTOR", "POINT")
        a.data.foreach_set("vector", np.asarray(arr, np.float32).ravel())
    a = me.attributes.new("var", "INT", "POINT")
    a.data.foreach_set("value", rng_.integers(0, nv, n).astype(np.int32))
    ob = bpy.data.objects.new(name, me)
    SCATTER.objects.link(ob)
    ob.modifiers.new("scatter", "NODES").node_group = scatter_group(name + "_gn", PH[kind])
    log("scatter", name, n)


def _yaw_rot(n, rng_, tilt=0.12):
    return np.stack([rng_.uniform(-tilt, tilt, n), rng_.uniform(-tilt, tilt, n), rng_.uniform(0, 6.28, n)], -1)


# flowers and grass near the ground cameras, by the same masks as the ground's colours
prng = np.random.default_rng(SEED + 3)
_pts = []
for nm in NEAR_PLANTS["shots"]:
    pos, fwd = SHOTS[nm]["cam"][0], SHOTS[nm]["cam"][1]
    base = math.atan2(fwd.x, fwd.y)
    n = NEAR_PLANTS["per_shot"]
    r = NEAR_PLANTS["dist"][0] * (NEAR_PLANTS["dist"][1] / NEAR_PLANTS["dist"][0]) ** prng.random(n)
    a = base + (prng.random(n) - 0.5) * math.radians(110)
    _pts.append(np.stack([pos.x + np.sin(a) * r, pos.y + np.cos(a) * r, r], -1))
_pts = np.concatenate(_pts)
px_, py_, pr_ = _pts[:, 0], _pts[:, 1], _pts[:, 2]
pz_ = height(px_, py_)
_e = 0.8
_sl = np.hypot(height(px_ + _e, py_) - height(px_ - _e, py_), height(px_, py_ + _e) - height(px_, py_ - _e)) / (2 * _e)
gm = ground_masks(px_, py_, pz_, _sl)
grow = 1.0 + pr_ / NEAR_PLANTS["grow"]
ok = (np.abs(gm["d"]) > (1.3 if TRAIL_ON else 0.0)) & (_sl < 0.8) & (gm["cliff"] < 0.2)   # no bare strip without the path
for _s in SHOTS.values():
    _lu = _s["lulu"]
    _r = np.hypot(px_ - _lu.x, py_ - _lu.y)
    ok &= ~((_r < LULU_CLEAR) & (prng.random(len(px_)) < 0.85))     # a soft-edged, mostly clear patch at her feet
is_fl = ok & (prng.random(len(px_)) < gm["flower"])
is_gr = ok & ~is_fl & (prng.random(len(px_)) < NEAR_PLANTS["grass_share"])
# near flowers: some follow the ground's colour bands, the rest pick by FLOWER_MIX (so pink leads near every camera)
_shares = np.array([FLOWER_MIX[k] for k in FLOWER_KINDS], float)
_own = np.minimum(np.searchsorted(np.cumsum(_shares) / _shares.sum(), prng.random(len(px_))), len(FLOWER_KINDS) - 1)
_kind = np.where(prng.random(len(px_)) < NEAR_PLANTS["band_follow"], gm["kind"], _own)
for k_i, kname in enumerate(FLOWER_KINDS):
    sel = is_fl & (_kind == k_i)
    h = prng.uniform(*NEAR_PLANTS["flower_h"], sel.sum()) * grow[sel]
    scatter(f"scatter_flower_{kname}", f"flower_{kname}", np.stack([px_[sel], py_[sel], pz_[sel] - 0.02], -1),
            np.stack([h, h, h], -1), _yaw_rot(sel.sum(), prng), prng)
h = prng.uniform(*NEAR_PLANTS["grass_h"], is_gr.sum()) * grow[is_gr]
scatter("scatter_grass", "grass_tuft", np.stack([px_[is_gr], py_[is_gr], pz_[is_gr] - 0.02], -1),
        np.stack([h * 1.2, h * 1.2, h], -1), _yaw_rot(is_gr.sum(), prng, 0.05), prng)
# shrubs in the meadow shots
_sp = []
for nm in SHRUBS["shots"]:
    pos, fwd = SHOTS[nm]["cam"][0], SHOTS[nm]["cam"][1]
    base = math.atan2(fwd.x, fwd.y)
    a = base + (prng.random(SHRUBS["per_shot"]) - 0.5) * math.radians(120)
    r = SHRUBS["dist"][0] * (SHRUBS["dist"][1] / SHRUBS["dist"][0]) ** prng.random(SHRUBS["per_shot"])
    _sp.append(np.stack([pos.x + np.sin(a) * r, pos.y + np.cos(a) * r, r], -1))
_sp = np.concatenate(_sp)
_, _sd = project(_sp[:, 0], _sp[:, 1], RPTS, RTAN, RS)
_sp = _sp[np.abs(_sd) > 3.0]
_sz = height(_sp[:, 0], _sp[:, 1])
_n = len(_sp)
_w = prng.uniform(*SHRUBS["size"], _n) * (1 + _sp[:, 2] / 200)
_h = prng.uniform(*SHRUBS["height"], _n) * (1 + _sp[:, 2] / 200) / 0.6
scatter("scatter_shrubs", "shrub", np.stack([_sp[:, 0], _sp[:, 1], _sz - 0.1 * _h], -1),
        np.stack([_w, _w * prng.uniform(0.6, 1.0, _n), _h], -1), _yaw_rot(_n, prng, 0.0), prng)
# boulders in the meadow, toward the walls
brng = np.random.default_rng(BOULDERS["seed"])
_bs = brng.uniform(*BOULDERS["f"], BOULDERS["n"]) * AXIS_L
_bside = np.where(brng.random(BOULDERS["n"]) < 0.5, -1.0, 1.0)
_bpos = []
for s_, sd in zip(_bs, _bside):
    i = min(int(s_ / 2.0), len(APTS) - 1)
    off = float(tab(FLOOR_HALF, s_ / AXIS_L)) + brng.uniform(*BOULDERS["band"])
    _bpos.append(APTS[i] + np.array([-ATAN[i][1], ATAN[i][0]]) * off * sd)
_bpos = np.array(_bpos)
_, _bd = project(_bpos[:, 0], _bpos[:, 1], RPTS, RTAN, RS)
_bpos = _bpos[np.abs(_bd) > 6.0]
_n = len(_bpos)
_bz = height(_bpos[:, 0], _bpos[:, 1])
_bsz = brng.uniform(*BOULDERS["size"], _n)
scatter("scatter_boulders", "boulder", np.stack([_bpos[:, 0], _bpos[:, 1], _bz - 0.12 * _bsz], -1),
        np.stack([_bsz * brng.uniform(0.8, 1.2, _n), _bsz * brng.uniform(0.7, 1.1, _n), _bsz * brng.uniform(0.75, 1.1, _n)], -1),
        _yaw_rot(_n, brng, 0.15), brng)

# ---------------------------------------------------------------- ENGINE='cycles': the backlit flowers, grass, frame and air
BL_SHOT_OBJS = {}
BL_FRAME_OBJS = {}
if CYCLES:
    _a, _e2 = math.radians(BL_SUN["az"]), math.radians(BL_SUN["el"])
    TO_SUN = Vector((math.sin(_a) * math.cos(_e2), math.cos(_a) * math.cos(_e2), math.sin(_e2)))
    BL_PROTO = collection("BL_PROTOS_hidden")
    K.setup(TO_SUN, BL_PROTO)
    M_BL_PETAL = {"": K.mat_petal("bl_petal"), "white": K.mat_petal("bl_petal_white", PALETTES["white"]),
                  "yellow": K.mat_petal("bl_petal_yellow", PALETTES["yellow"])}
    M_BL_CALYX = K.mat_calyx()
    M_BL_STEM = K.mat_stem()
    M_BL_BLADE = K.mat_blade()
    M_BL_LEAF = K.mat_leaf()
    BL_FL_COLL = collection("BL_flowers", BL_PROTO)
    BL_GR_COLL = collection("BL_grass", BL_PROTO)
    _krng = random.Random(SEED + 101)
    for _i, (_nm, _pal, _var, _hh, _R, _face, _cup, _w) in enumerate(BL_FLOWERS):
        _o = K.flower_proto(f"p{_i}_{_nm}", _hh, _R, _face, _cup, _krng, [M_BL_PETAL[_pal], M_BL_CALYX, M_BL_STEM],
                            _var, BL_FL_COLL)
        _o.location = (0, 0, -5000)
    for _i, (_nb_, _h_, _sp_, _w_) in enumerate(BL_TUFTS):
        _o = K.tuft_proto(f"g{_i}", _krng, _nb_, _h_, _sp_, _w_, M_BL_BLADE, BL_GR_COLL)
        _o.location = (0, 0, -5000)
    log("backlit prototypes:", len(BL_FL_COLL.objects), "flowers,", len(BL_GR_COLL.objects), "tufts")

    def scatter_bl(name, coll, pts, scl, rot, var):
        n = len(pts)
        if n == 0:
            return None
        me = bpy.data.meshes.new(name)
        me.vertices.add(n)
        me.vertices.foreach_set("co", np.asarray(pts, np.float32).ravel())
        for nm_, arr in (("rot", rot), ("scl", scl)):
            a_ = me.attributes.new(nm_, "FLOAT_VECTOR", "POINT")
            a_.data.foreach_set("vector", np.asarray(arr, np.float32).ravel())
        a_ = me.attributes.new("var", "INT", "POINT")
        a_.data.foreach_set("value", np.asarray(var, np.int32))
        ob = bpy.data.objects.new(name, me)
        SCATTER.objects.link(ob)
        ob.modifiers.new("scatter", "NODES").node_group = scatter_group(name + "_gn", coll)
        log("scatter", name, n)
        return ob

    _fw = np.array([b[7] for b in BL_FLOWERS], float)
    _fcum = np.cumsum(_fw) / _fw.sum()
    _brng = np.random.default_rng(SEED + 9)

    def _masks(px, py):
        """which points take plants is decided on the ground WITHOUT the mountains' detail (so the approved shots'
        random draws stay exactly as they were); the plants then stand on the detailed ground"""
        global MTN_ON
        keep, MTN_ON = MTN_ON, 0
        pz = height(px, py)
        e = 0.8
        sl = np.hypot(height(px + e, py) - height(px - e, py), height(px, py + e) - height(px, py - e)) / (2 * e)
        gm_ = ground_masks(px, py, pz, sl)
        MTN_ON = keep
        if MTN_ON:
            pz = height(px, py)
        return pz, sl, gm_

    for nm, s in SHOTS.items():
        if nm in ("vista", "overview") or not PLANTS:     # the vista uses the start shot's plants; the overview none
            continue
        P = dict(BL_SCATTER)
        P.update(BL_SCATTER_SHOT.get(nm, {}))
        pos, fwd, right, up, lens = s["cam"]
        base = math.atan2(fwd.x, fwd.y)
        fan = math.radians(P["fan"])
        r0, r1 = P["near"]
        area = 0.5 * fan * (r1 * r1 - r0 * r0)
        objs = []
        for kind in ("grass", "flower"):
            # near: area-uniform in the fan; far: log distance (even on screen)
            dens = P["near_grass"] if kind == "grass" else P["near_flower"]
            nn = int(dens * area)
            rn = np.sqrt(r0 * r0 + (r1 * r1 - r0 * r0) * _brng.random(nn))
            nf = int(P["far_n"] * (0.5 * P.get("far_grass_k", 1.0) if kind == "grass" else 0.5))
            rf = P["far"][0] * (P["far"][1] / P["far"][0]) ** _brng.random(nf)
            rr = np.concatenate([rn, rf])
            aa = base + (_brng.random(len(rr)) - 0.5) * fan
            px, py = pos.x + np.sin(aa) * rr, pos.y + np.cos(aa) * rr
            pz, sl, gm = _masks(px, py)
            ok = (sl < 0.8) & (gm["cliff"] < 0.2) & (gm["rock"] < 0.5) & (gm["snow"] < 0.3)
            lu = s["lulu"]
            dl = np.hypot(px - lu.x, py - lu.y)
            near_lulu = (dl < P["lulu_clear"]) & (_brng.random(len(px)) < 0.9)
            if kind == "flower":      # flowers keep clear of her; the grass stays, short (a bare ring read as a black hole)
                ok &= ~near_lulu
            if P["sight"] > 0:     # a thin gap in the stand toward Lulu (fewer, shorter plants on the line to her)
                da = np.abs((np.arctan2(px - pos.x, py - pos.y) - math.atan2(lu.x - pos.x, lu.y - pos.y) + np.pi) % (2 * np.pi) - np.pi)
                in_sight = (np.degrees(da) < P["sight"]) & (rr < (lu - pos).length)
            if kind == "grass" and P["grass_patch"][1] < 1.0:     # thick and thin patches of grass
                gp = fbm(px / P["grass_patch"][0], py / P["grass_patch"][0], 2, SEED + 500)
                ok &= _brng.random(len(px)) < P["grass_patch"][1] + (1.0 - P["grass_patch"][1]) * smoothstep(0.35, 0.6, gp)
            short = np.ones(len(px))
            if kind == "grass":           # tall and short stands (not a mown lawn)
                gh = fbm(px / P["grass_tall"][0], py / P["grass_tall"][0], 2, SEED + 501)
                short = P["grass_tall"][1] + (P["grass_tall"][2] - P["grass_tall"][1]) * smoothstep(0.3, 0.7, gh)
                short = np.where(near_lulu, P["grass_short"], short)
            if P["sight"] > 0:
                if kind == "flower":
                    ok &= ~(in_sight & (_brng.random(len(px)) < P["sight_clear"]))
                else:               # grass stays in the gap, short (bare ground there read as a path)
                    short = np.where(in_sight, P["grass_short"], short)
            if kind == "grass" and P.get("grass_from", 0.0) > 0:
                # right in front of a very low camera the grass is short (tall tufts there are giant streaks)
                short = np.where(rr < P["grass_from"], P["grass_short"], short)
            pfl = np.clip(P["flower_base"] + gm["flower"] * P["mask_gain"], 0.0, 1.0)
            if kind == "flower":
                ok &= _brng.random(len(px)) < np.clip(pfl * 1.5, 0.0, 1.0)
            else:   # far: a point is grass or flower by the flower share; near: grass everywhere
                far_ = np.arange(len(px)) >= nn
                ok &= ~(far_ & (_brng.random(len(px)) < pfl))
            grow = 1.0 + rr / P["grow"]
            k_ = ok.sum()
            sel_p = np.stack([px[ok], py[ok], pz[ok] - 0.01], -1)
            if kind == "flower":
                _u = _brng.random(k_) ** P.get("flower_pow", 1.0)
                sc = (P["flower_scale"][0] + (P["flower_scale"][1] - P["flower_scale"][0]) * _u) * grow[ok]
                sc = sc * np.where(rr[ok] > P["near"][1], P["flower_far_k"], 1.0)
                hk = P.get("head_k", 1.0)
                scl = np.stack([sc * hk, sc * hk, sc], -1)
                yaw = -math.radians(BL_SUN["az"]) + np.radians(_brng.uniform(-P["yaw_jitter"], P["yaw_jitter"], k_))
                rot = np.stack([_brng.uniform(-0.08, 0.08, k_), _brng.uniform(-0.08, 0.08, k_), yaw], -1)
                var = np.minimum(np.searchsorted(_fcum, _brng.random(k_)), len(BL_FLOWERS) - 1)
                o = scatter_bl(f"bl_{nm}_flowers", BL_FL_COLL, sel_p, scl, rot, var)
            else:
                sc = _brng.uniform(*P["grass_scale"], k_) * grow[ok]
                scl = np.stack([sc, sc, sc * _brng.uniform(0.8, 1.2, k_) * short[ok]], -1)
                rot = np.stack([_brng.uniform(-0.1, 0.1, k_), _brng.uniform(-0.1, 0.1, k_), _brng.uniform(0, 6.28, k_)], -1)
                var = _brng.integers(0, len(BL_TUFTS), k_)
                o = scatter_bl(f"bl_{nm}_grass", BL_GR_COLL, sel_p, scl, rot, var)
                if o is not None:
                    o.visible_shadow = bool(BL_GRASS_SHADOW)
            if o is not None:
                objs.append(o)
        BL_SHOT_OBJS[nm] = objs

    # the dark near frame, placed on the screen of each shot (the study's way), and the near air
    FRAMES_BL = collection("BL_frame")
    M_BL_PET = M_BL_PETAL[""]

    def _to_cam(cam, p):
        return (cam[0] - p).normalized()

    def _flower_axis(cam, p, face, lean):
        away = -_to_cam(cam, p)
        a_ = math.radians(face)
        ax = Vector((0, 0, 1)) * math.cos(a_) + away * math.sin(a_)
        if abs(lean) > 0:
            ax = Matrix.Rotation(math.radians(lean), 3, away) @ ax
        if ax.z < 0.05:
            ax.z = 0.05
        return ax.normalized()

    M_FOG = None
    if BL_FOG["density"] > 0:
        M_FOG = bpy.data.materials.new("bl_air")
        M_FOG.use_nodes = True
        _fn = M_FOG.node_tree
        _fn.nodes.clear()
        _fo = _fn.nodes.new("ShaderNodeOutputMaterial")
        _pv = _fn.nodes.new("ShaderNodeVolumePrincipled")
        _pv.inputs["Color"].default_value = C(*BL_FOG["colour"])
        _pv.inputs["Density"].default_value = BL_FOG["density"]
        _pv.inputs["Anisotropy"].default_value = BL_FOG["aniso"]
        _fn.links.new(_pv.outputs[0], _fo.inputs["Volume"])

    for nm, s in SHOTS.items():
        if nm in ("vista", "overview") or not PLANTS:
            continue
        cam = s["cam"]
        pos, fwd, right, up, lens = cam
        th = 18.0 / lens
        tv = th * 9.0 / 16.0
        L = BL_FRAME.get(nm)
        objs = BL_SHOT_OBJS.setdefault(nm, [])
        _n_before = len(objs)
        frng = random.Random(SEED * 31 + sum(ord(ch) for ch in nm))
        K.setup(TO_SUN, FRAMES_BL)
        if L:
            ds = L["depth_scale"]
            for i, (ctrl, wf, light, twist, fold, roll, *up_) in enumerate(
                    L["leaves"] if (nm == "flowers" or BL_FRAME_STRIP) else []):
                pts = [frame_point(cam, x, y, d * ds) for (x, y, d) in ctrl]
                dmean = sum(d for (_, _, d) in ctrl) / len(ctrl) * ds
                mid = pts[len(pts) // 2]
                hint = (_to_cam(cam, mid) + Vector((0, 0, up_[0] if up_ else 0.0))).normalized()
                light = max(light, BL_FRAME_SOFT["leaf_light"])
                objs.append(K.leaf(f"bl_{nm}_leaf{i}", [Vector(p) for p in pts], wf * 2 * th * dmean, light, twist, fold,
                                   roll, hint, M_BL_LEAF))
            for i, (x, y, d, hf, tilt, shade) in enumerate(L["buds"]):
                p = frame_point(cam, x, y, d * ds)
                H = hf * 2 * tv * d * ds
                tow = _to_cam(cam, p)
                axis = Matrix.Rotation(math.radians(-tilt), 3, -tow) @ Vector((0, 0, 1))
                base_ = p - axis * (H * 0.5)
                objs.append(K.tulip_bud(f"bl_{nm}_bud{i}", base_, axis, H, shade * BL_FRAME_SOFT["bud_shade"], frng,
                                        [M_BL_PET, M_BL_CALYX, M_BL_STEM],
                                        stem_to=ground_z(p.x, p.y) - GEO["sink"], stem_face=tow))
            for i, (x, y, d, rf, var, face, lean, cup) in enumerate(L["flowers"]):
                p = frame_point(cam, x, y, d * ds)
                R = rf * 2 * th * d * ds
                mb = K.MB()
                K.flower_into(mb, p, _flower_axis(cam, p, face, lean), R, cup, frng, ground_z(p.x, p.y) - GEO["sink"],
                              _to_cam(cam, p), stem_r=R * BL_FRAME_STEM)
                objs.append(mb.build(f"bl_{nm}_flower{i}", [M_BL_PET, M_BL_CALYX, M_BL_STEM], consts={"var": var}))
        BL_FRAME_OBJS[nm] = objs[_n_before:]
        if M_FOG is not None and nm in BL_FOG["shots"]:
            fh = Vector((fwd.x, fwd.y, 0)).normalized()
            c_ = pos + fh * (BL_FOG["length"] * 0.5 - BL_FOG["back"])
            me_ = bpy.data.meshes.new(f"bl_air_{nm}")
            bm_ = bmesh.new()
            bmesh.ops.create_cube(bm_, size=1.0)
            bm_.to_mesh(me_)
            bm_.free()
            me_.materials.append(M_FOG)
            fo_ = bpy.data.objects.new(f"bl_air_{nm}", me_)
            fo_.location = (c_.x, c_.y, pos.z - 3.0 + BL_FOG["height"] * 0.5)
            fo_.scale = (BL_FOG["width"], BL_FOG["length"], BL_FOG["height"])
            fo_.rotation_euler = (0, 0, -math.atan2(fwd.x, fwd.y))
            FRAMES_BL.objects.link(fo_)
            objs.append(fo_)
    log("backlit frame and air built")

# ---------------------------------------------------------------- per shot: Lulu, and the dark frame of leaves, buds and big flowers
LULU = collection("LULU")
FRAMES = collection("PLACEHOLDER_frame")
PER_SHOT = {}


def make_lulu(name, at, face_yaw):
    parts = []
    for kind, a_ in (("coat", (12, 0.25, 0.13, 0.62, 0.48)), ("head", None), ("legl", (6, 0.045, 0.045, 0.2, 0.1)),
                     ("legr", (6, 0.045, 0.045, 0.2, 0.1))):
        bm = bmesh.new()
        if kind == "head":
            bmesh.ops.create_icosphere(bm, subdivisions=2, radius=0.21)
            bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, 0.89))
            mat = M_LULU_HAIR
        else:
            seg, r1, r2, dep, zc = a_
            bmesh.ops.create_cone(bm, cap_ends=True, segments=seg, radius1=r1, radius2=r2, depth=dep)
            bmesh.ops.translate(bm, verts=bm.verts, vec=({"coat": 0.0, "legl": -0.08, "legr": 0.08}[kind], 0, zc))
            mat = M_LULU_COAT if kind == "coat" else M_LULU_DARK
        me = bpy.data.meshes.new(f"{name}_{kind}")
        bm.to_mesh(me)
        bm.free()
        if kind == "head":
            me.shade_smooth()
        me.materials.append(mat)
        o = bpy.data.objects.new(f"{name}_{kind}", me)
        o.location = at
        o.rotation_euler = (0, 0, -math.radians(face_yaw))
        LULU.objects.link(o)
        parts.append(o)
    return parts


def frame_obj(kind, i, at, scale, yaw, nm):
    src = PH[kind].objects[i % len(PH[kind].objects)]
    o = bpy.data.objects.new(f"frame_{nm}_{kind}_{i}", src.data)
    o.location = at
    o.scale = (scale, scale, scale)
    o.rotation_euler = (((i * 37) % 7 - 3) * 0.03, ((i * 53) % 7 - 3) * 0.03, yaw)
    FRAMES.objects.link(o)
    return o


for nm, s in SHOTS.items():
    if nm in ("dawn", "vista", "overview"):
        PER_SHOT[nm] = []
        continue
    pos, fwd, right, up, lens = s["cam"]
    yaw = math.degrees(math.atan2(fwd.x, fwd.y)) + s.get("lulu_face", 0.0)
    objs = make_lulu(f"lulu_{nm}", s["lulu"], yaw)
    if nm in FRAME["shots"]:
        th = 18.0 / lens
        fr = random.Random(SEED * 1000 + sum(ord(ch) for ch in nm))
        fh = Vector((fwd.x, fwd.y, 0)).normalized()
        rh = Vector((right.x, right.y, 0)).normalized()

        def spot(d, a):
            p = pos + fh * d + rh * (a * th * d)
            return Vector((p.x, p.y, ground_z(p.x, p.y) - 0.05))

        # dark broad leaves along the bottom and up the left side; buds among them
        for i in range(FRAME["leaves"]):
            d = fr.uniform(*FRAME["dist"])
            a = fr.uniform(-1.15, 1.15) if i % 3 else fr.uniform(-1.2, -0.75)
            objs.append(frame_obj("broadleaf", i, spot(d, a), fr.uniform(*FRAME["leaf_h"]) * 1.4, fr.uniform(0, 6.28), nm))
        for i in range(FRAME["buds"]):
            d = fr.uniform(1.2, 3.5)
            a = fr.choice([-1, 1]) * fr.uniform(0.55, 1.05)
            objs.append(frame_obj("bud", i, spot(d, a), fr.uniform(0.8, 1.3), fr.uniform(0, 6.28), nm))
        # big, near flowers at the sides (taller than Lulu in some shots), backlit
        lo, hi = FRAME_BIG.get(nm, FRAME["big_h"])
        for i in range(FRAME["big_flowers"]):
            d = fr.uniform(2.5, 6.0)
            a = (-1 if i % 2 else 1) * fr.uniform(0.45, 0.95)
            kind = "flower_pink" if i != 1 else "flower_white"
            objs.append(frame_obj(kind, i, spot(d, a), fr.uniform(lo, hi), fr.uniform(0, 6.28), nm))
    objs.extend(BL_SHOT_OBJS.get(nm, []))
    PER_SHOT[nm] = objs

# ---------------------------------------------------------------- the tower
_tz0 = ground_z(TOWER["x"], TOWER["y"]) - 100
bm = bmesh.new()
bmesh.ops.create_cone(bm, cap_ends=True, segments=24, radius1=TOWER["radius"], radius2=TOWER["radius"], depth=TOWER["top"] - _tz0)
bmesh.ops.translate(bm, verts=bm.verts, vec=(0, 0, (TOWER["top"] - _tz0) / 2))
me = bpy.data.meshes.new("tower")
bm.to_mesh(me)
bm.free()
me.materials.append(M_TOWER)
ob_t = bpy.data.objects.new("tower", me)
ob_t.location = (TOWER["x"], TOWER["y"], _tz0)
collection("TOWER").objects.link(ob_t)


# ---------------------------------------------------------------- clouds (metaballs -> meshes)
def cloud(name, cx, cy, base, W, H, crng, flat=False):
    mb = bpy.data.metaballs.new(name)
    mb.resolution = mb.render_resolution = max(W * CLOUD_RES, 4.0)
    mb.threshold = 0.6
    mo = bpy.data.objects.new(name + "_mb", mb)
    scene.collection.objects.link(mo)
    n = int(40 + 40 * min(W / 2500.0, 1.0)) if not flat else 36
    depth = W * (0.45 if not flat else 0.35)
    for i in range(n):
        zf = crng.random() ** (1.4 if not flat else 1.0)
        spread = 1.0 - 0.55 * zf
        e = mb.elements.new()
        e.co = (crng.uniform(-0.5, 0.5) * W * spread, crng.uniform(-0.5, 0.5) * depth * spread, zf * H * 0.75)
        e.radius = (W * 0.115 if not flat else H * 0.75) * crng.uniform(0.6, 1.35) * (1.0 - 0.35 * zf)
        if flat:
            e.type = "ELLIPSOID"
            e.size_x, e.size_y, e.size_z = crng.uniform(1.4, 2.2), crng.uniform(1.0, 1.5), crng.uniform(0.7, 1.0)
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(mo.evaluated_get(dg))
    bpy.data.objects.remove(mo, do_unlink=True)
    co = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    co[:, 2] = np.maximum(co[:, 2], -H * 0.02)
    me.vertices.foreach_set("co", co.ravel())
    me.update()
    me.shade_smooth()
    me.materials.append(M_CLOUD)
    ob = bpy.data.objects.new(name, me)
    ob.location = (cx, cy, base)
    if CLOUD_LUMPS > 0:
        tex = bpy.data.textures.new(name + "_lumps", "CLOUDS")
        tex.noise_scale = W * 0.09
        tex.noise_depth = 2
        mod = ob.modifiers.new("lumps", "DISPLACE")
        mod.texture = tex
        mod.texture_coords = "LOCAL"
        mod.strength = W * CLOUD_LUMPS
        mod.mid_level = 0.5
    ob.visible_shadow = CLOUD_CASTS
    CLOUDS_COLL.objects.link(ob)
    return ob


def cloud_bl(name, cx, cy, base, W, H, crng, kind="cumulus", yaw=0.0):
    """ENGINE='cycles' clouds with a big form (Roma via the lead: "大团的积云，有体积，底是平的…顶是一团团鼓出来的"):
    cumulus = a flat base row + 3-4 big lobes + a few smaller ones on their tops, cut flat underneath;
    streak = a few long thin ellipsoids (pulled out by the wind)"""
    mb = bpy.data.metaballs.new(name)
    mb.resolution = mb.render_resolution = max(W * BL_CLOUD_SHAPE["res"], 4.0)
    mb.threshold = 0.6
    mo = bpy.data.objects.new(name + "_mb", mb)
    scene.collection.objects.link(mo)
    S_ = BL_CLOUD_SHAPE

    def ball(x, y, z, r, sx=1.0, sy=1.0, sz=1.0):
        e = mb.elements.new()
        e.co = (x, y, z)
        e.radius = r
        if (sx, sy, sz) != (1.0, 1.0, 1.0):
            e.type = "ELLIPSOID"
            e.size_x, e.size_y, e.size_z = sx, sy, sz
    if kind == "streak":
        for k in range(S_["streak_n"]):
            ball(crng.uniform(-0.35, 0.35) * W, crng.uniform(-0.1, 0.1) * W, crng.uniform(0.0, 0.4) * H,
                 H * crng.uniform(0.9, 1.3), sx=crng.uniform(3.0, 5.0), sy=crng.uniform(1.0, 1.6), sz=S_["streak_z"])
    else:
        nb_ = S_["base_n"]
        for k in range(nb_):
            ball((k / (nb_ - 1) - 0.5) * W * 0.8, crng.uniform(-0.08, 0.08) * W, H * 0.12, W * 0.15,
                 sx=1.6, sy=1.3, sz=0.55)
        lobes = []
        for k in range(crng.randint(*S_["lobes"])):
            lx = (k / max(S_["lobes"][1] - 1, 1) - 0.45) * W * 0.62 + crng.uniform(-0.06, 0.06) * W
            r = W * crng.uniform(*S_["lobe_r"])
            lz = H * crng.uniform(0.25, 0.55)
            ball(lx, crng.uniform(-0.1, 0.1) * W, lz, r)
            lobes.append((lx, lz, r))
        for k in range(S_["small_n"]):
            lx, lz, r = crng.choice(lobes)
            a = crng.uniform(0.15, 2.99)
            ball(lx + math.cos(a) * r * 0.7, crng.uniform(-0.1, 0.1) * W, lz + math.sin(a) * r * 0.65,
                 r * crng.uniform(0.35, 0.55))
    bpy.context.view_layer.update()
    dg = bpy.context.evaluated_depsgraph_get()
    me = bpy.data.meshes.new_from_object(mo.evaluated_get(dg))
    bpy.data.objects.remove(mo, do_unlink=True)
    co = np.empty(len(me.vertices) * 3, dtype=np.float32)
    me.vertices.foreach_get("co", co)
    co = co.reshape(-1, 3)
    co[:, 2] = np.maximum(co[:, 2], 0.0)            # the flat base
    me.vertices.foreach_set("co", co.ravel())
    me.update()
    me.shade_smooth()
    me.materials.append(M_CLOUD)
    ob = bpy.data.objects.new(name, me)
    ob.location = (cx, cy, base)
    ob.rotation_euler = (0, 0, yaw)
    if S_["lumps"] > 0:
        tex = bpy.data.textures.new(name + "_lumps", "CLOUDS")
        tex.noise_scale = W * S_["lump_size"]
        tex.noise_depth = 2
        mod = ob.modifiers.new("lumps", "DISPLACE")
        mod.texture = tex
        mod.texture_coords = "LOCAL"
        mod.strength = W * S_["lumps"] * (0.4 if kind == "streak" else 1.0)
        mod.mid_level = 0.5
    ob.visible_shadow = CLOUD_CASTS
    CLOUDS_COLL.objects.link(ob)
    return ob


crng = random.Random(SEED + 5)
if CYCLES:
    for i, (fx, fy, depth, W, H, kind) in enumerate(BL_CLOUDS):
        p = frame_point(SHOTS0["start"]["cam"], fx, fy, depth)
        cloud_bl(f"cloud_{i}", p.x, p.y, p.z, W, H, crng, kind, yaw=crng.uniform(-0.3, 0.3))
    for i, (x, y, z, W, H) in enumerate(BL_CLOUD_BANDS):     # bands cutting the mountains at the waist
        cloud_bl(f"band_{i}", x, y, z, W, H, crng, "streak", yaw=crng.uniform(-0.2, 0.2))
CLOUDS_ = [] if CYCLES else CLOUDS
for i, (fx, fy, depth, W, H) in enumerate(CLOUDS_):
    p = frame_point(SHOTS0["start"]["cam"], fx, fy, depth)
    cloud(f"cloud_{i}", p.x, p.y, p.z, W, H, crng, flat=H < W * 0.35)
prng2 = random.Random(PUFFS["seed"])
for i in range(PUFFS["n"]):
    ang = prng2.uniform(-1.2, 1.2)
    dist = PUFFS["dist"][0] * (PUFFS["dist"][1] / PUFFS["dist"][0]) ** prng2.random()
    W = prng2.uniform(*PUFFS["width"]) * (1 + dist / 3000.0)
    p = TIP + Vector((math.sin(ang), math.cos(ang), 0)) * dist
    cloud(f"puff_{i}", p.x, p.y, CLOUD_SEA["z"] - W * 0.12, W, W * prng2.uniform(*PUFFS["height"]), crng, flat=True)
brng2 = random.Random(CLOUD_BANK["seed"])
for i in range(CLOUD_BANK["n"]):
    x = -CLOUD_BANK["x_span"] + 2 * CLOUD_BANK["x_span"] * (i + brng2.uniform(-0.3, 0.3)) / max(CLOUD_BANK["n"] - 1, 1)
    W = brng2.uniform(*CLOUD_BANK["width"])
    cloud(f"bank_{i}", x, CLOUD_BANK["y"] + brng2.uniform(-500, 500), CLOUD_BANK["z"], W, brng2.uniform(*CLOUD_BANK["height"]), crng, flat=True)
log("clouds", len(CLOUDS_COLL.objects))

# shadow-only cards (NOON sun): blocks of shade where each shot needs them
SHADES = collection("SHADE_CARDS")
M_SHADE = mat_plain("shade_card", 0.5, C(0.5, 0.5, 0.5))
_az, _el = math.radians(NOON["sun_az"]), math.radians(NOON["sun_el"])
_to_sun = Vector((math.sin(_az) * math.cos(_el), math.cos(_az) * math.cos(_el), math.sin(_el)))
_srng = random.Random(SEED + 77)
for _nm, _cards in (SHADE_CARDS.items() if SHADE_CARDS_ON else []):
    if _nm not in SHOTS:
        continue
    for _i, (_fx, _depth, _rad) in enumerate(_cards):
        _g = frame_point(SHOTS[_nm]["cam"], _fx, 0.5, _depth)
        _c = Vector((_g.x, _g.y, ground_z(_g.x, _g.y))) + _to_sun * (SHADE_HEIGHT / max(_to_sun.z, 0.05))
        _nv = 28
        _ph = [_srng.uniform(0, 6.28) for _ in range(3)]
        _verts = [(0.0, 0.0, 0.0)]
        for _k2 in range(_nv):
            _a = 2 * math.pi * _k2 / _nv
            _rr = _rad * (1.0 + 0.18 * math.sin(2 * _a + _ph[0]) + 0.12 * math.sin(3 * _a + _ph[1]) + 0.07 * math.sin(5 * _a + _ph[2]))
            _verts.append((math.cos(_a) * _rr * 1.3, math.sin(_a) * _rr, 0.0))
        _me = bpy.data.meshes.new(f"shade_{_nm}_{_i}")
        _me.from_pydata(_verts, [], [(0, 1 + _k2, 1 + (_k2 + 1) % _nv) for _k2 in range(_nv)])
        _me.materials.append(M_SHADE)
        _ob = bpy.data.objects.new(f"shade_{_nm}_{_i}", _me)
        _ob.location = _c
        _ob.rotation_euler = (0, 0, _srng.uniform(0, 3.14))
        for attr in ("visible_camera", "visible_diffuse", "visible_glossy", "visible_transmission", "visible_volume_scatter"):
            setattr(_ob, attr, False)
        SHADES.objects.link(_ob)

# the dawn mist: a volume over the route, density by height
mist_me = bpy.data.meshes.new("valley_mist")
bm = bmesh.new()
bmesh.ops.create_cube(bm, size=1.0)
bm.to_mesh(mist_me)
bm.free()
M_MIST = new_mat("valley_mist")
_nb = NB(M_MIST)
_geo = _nb.node("ShaderNodeNewGeometry")
_szz = _nb.node("ShaderNodeSeparateXYZ", {0: _geo.outputs["Position"]})
_hf = _nb.maprange(_szz.outputs[2], MIST["z0"], MIST["z1"], 1.0, 0.0)
_mn = _nb.noise(_geo.outputs["Position"], MIST["scale"], 3.0)
MIST_DENS = _nb.node("ShaderNodeValue")
_d2 = _nb.math("MULTIPLY", _nb.math("MULTIPLY", _hf, _nb.maprange(_mn, 0.3, 0.7, 0.3, 1.2)), MIST_DENS.outputs[0])
_vol = _nb.node("ShaderNodeVolumePrincipled", {"Color": C(*MIST["colour"]), "Emission Color": C(*MIST["colour"])})
_nb.nt.links.new(_d2, _vol.inputs["Density"])
_nb.nt.links.new(_nb.math("MULTIPLY", _d2, MIST["glow"] * 40), _vol.inputs["Emission Strength"])
_nb.out(volume=_vol.outputs[0])
mist_me.materials.append(M_MIST)
ob_mist = bpy.data.objects.new("valley_mist", mist_me)
ob_mist.location = (0, 250, -10)
ob_mist.scale = (1400, 1300, 140)
collection("AIR").objects.link(ob_mist)

# ---------------------------------------------------------------- light, sky, render settings
sun_data = bpy.data.lights.new("sun", "SUN")
sun = bpy.data.objects.new("sun", sun_data)
scene.collection.objects.link(sun)
sun_data.use_shadow = True
sun_data.shadow_maximum_resolution = SHADOW["sun_res"]
try:
    sun_data.use_shadow_jitter = True
except Exception:
    pass

world = bpy.data.worlds.new("sky")
scene.world = world
try:
    world.use_nodes = True
except Exception:
    pass
wn = world.node_tree
wn.nodes.clear()
_tc = wn.nodes.new("ShaderNodeTexCoord")
_sp_ = wn.nodes.new("ShaderNodeSeparateXYZ")
wn.links.new(_tc.outputs["Generated"], _sp_.inputs[0])
_mr = wn.nodes.new("ShaderNodeMapRange")
_mr.inputs[1].default_value = -0.05
_mr.inputs[2].default_value = 0.75
wn.links.new(_sp_.outputs[2], _mr.inputs[0])
SKY_RAMP = wn.nodes.new("ShaderNodeValToRGB")
SKY_RAMP.color_ramp.elements.new(0.3)
wn.links.new(_mr.outputs[0], SKY_RAMP.inputs[0])
SKY_BG = wn.nodes.new("ShaderNodeBackground")
wn.links.new(SKY_RAMP.outputs[0], SKY_BG.inputs[0])
_lpath = wn.nodes.new("ShaderNodeLightPath")
SKY_STR = wn.nodes.new("ShaderNodeMapRange")
SKY_STR.inputs[1].default_value = 0.0
SKY_STR.inputs[2].default_value = 1.0
wn.links.new(_lpath.outputs["Is Camera Ray"], SKY_STR.inputs[0])
wn.links.new(SKY_STR.outputs[0], SKY_BG.inputs[1])
_wo = wn.nodes.new("ShaderNodeOutputWorld")
wn.links.new(SKY_BG.outputs[0], _wo.inputs[0])


def build_bl_world():
    """ENGINE='cycles': the study's two skies. The camera sees a gradient by elevation, warmer and brighter toward
    the sun's side of the horizon; the scene is lit by a dim sky plus a glow from the sun's side of the horizon."""
    wn.nodes.clear()
    wb = K.NB(wn)
    tc = wb.n("ShaderNodeTexCoord")
    sep = wb.n("ShaderNodeSeparateXYZ", Vector=tc.outputs["Generated"])
    elev = sep.outputs[2]
    S_ = BL_SKY
    sx, sy = math.sin(math.radians(BL_SUN["az"])), math.cos(math.radians(BL_SUN["az"]))
    toward = wb.math("ADD", wb.math("MULTIPLY", sep.outputs[0], sx), wb.math("MULTIPLY", sep.outputs[1], sy))
    c_sky = wb.mix(wb.smooth(elev, -0.02, S_["mid_el"]), K.C(*S_["horizon"]), K.C(*S_["mid"]))
    c_sky = wb.mix(wb.smooth(elev, S_["mid_el"], S_["top_el"]), c_sky, K.C(*S_["zenith"]))
    glow = wb.math("MULTIPLY", wb.smooth(toward, 1.0 - S_["sun_glow_w"] * 2.0, 1.0), wb.math("SUBTRACT", 1.0, wb.smooth(elev, 0.0, 0.7)))
    c_sky = wb.mix(wb.math("MULTIPLY", glow, S_["sun_glow_amt"]), c_sky, K.C(*S_["sun_glow"]))
    c_light = wb.mix(wb.smooth(elev, -0.1, 0.6), K.C(*S_["light_low"]), K.C(*S_["light_top"]))
    back = wb.math("MULTIPLY", wb.smooth(toward, 0.0, 0.9), wb.smooth(elev, -0.15, S_["back_el"]))
    back = wb.math("MULTIPLY", back, wb.math("SUBTRACT", 1.0, wb.smooth(elev, S_["back_el"], S_["back_el"] + 0.3)))
    c_light = wb.mix(wb.math("MULTIPLY", back, S_["back"]), c_light, K.C(*S_["back_col"]), blend="ADD")
    bg_cam = wb.n("ShaderNodeBackground", Color=c_sky, Strength=S_["show"])
    bg_light = wb.n("ShaderNodeBackground", Color=c_light, Strength=S_["light"])
    lp = wb.n("ShaderNodeLightPath")
    wm = wb.n("ShaderNodeMixShader", Fac=lp.outputs["Is Camera Ray"])
    wn.links.new(bg_light.outputs[0], wm.inputs[1])
    wn.links.new(bg_cam.outputs[0], wm.inputs[2])
    wo = wn.nodes.new("ShaderNodeOutputWorld")
    wn.links.new(wm.outputs[0], wo.inputs["Surface"])


SUN2 = None


def cloud_self_shadow():
    """the cumulus shade themselves (thin edges glow against the light) without shading the valley: a second sun
    lights only them and is blocked only by them; the main sun neither lights nor is blocked by them"""
    global SUN2
    clouds = [o for o in CLOUDS_COLL.objects if o is not ob_sea]
    inc = bpy.data.collections.new("LL_clouds")
    exc = bpy.data.collections.new("LL_not_clouds")
    for o in clouds:
        inc.objects.link(o)
        exc.objects.link(o)
        o.visible_shadow = True
    for co in exc.collection_objects:
        co.light_linking.link_state = "EXCLUDE"
    d2 = bpy.data.lights.new("sun_clouds", "SUN")
    SUN2 = bpy.data.objects.new("sun_clouds", d2)
    scene.collection.objects.link(SUN2)
    SUN2.light_linking.receiver_collection = inc
    SUN2.light_linking.blocker_collection = inc
    sun.light_linking.receiver_collection = exc
    sun.light_linking.blocker_collection = exc
    log("clouds shade themselves:", len(clouds), "clouds")


if CYCLES:
    build_bl_world()
    if BL_CLOUD["self_shadow"]:
        try:
            cloud_self_shadow()
        except Exception as e:
            log("cloud self shadow failed:", e)

r = scene.render
r.resolution_x, r.resolution_y, r.resolution_percentage = args.size, args.size * 9 // 16, 100
r.image_settings.file_format = "PNG"
scene.eevee.taa_render_samples = SAMPLES
scene.eevee.use_shadows = True
scene.eevee.shadow_ray_count = SHADOW["rays"]
scene.eevee.shadow_step_count = SHADOW["steps"]
scene.eevee.shadow_resolution_scale = SHADOW["res_scale"]
try:
    scene.eevee.shadow_pool_size = SHADOW["pool"]
except Exception as e:
    log("shadow pool:", e)
scene.eevee.use_raytracing = bool(RAYTRACE) and not CLAY
if scene.eevee.use_raytracing:
    try:
        scene.eevee.ray_tracing_method = "SCREEN"
        scene.eevee.use_fast_gi = True
        scene.eevee.fast_gi_method = "GLOBAL_ILLUMINATION"
        scene.eevee.fast_gi_distance = 6.0
    except Exception as e:
        log("raytracing options:", e)
scene.eevee.volumetric_start = 1.0
scene.eevee.volumetric_end = 2000.0
scene.eevee.volumetric_tile_size = "8"
try:
    scene.view_settings.view_transform = "Standard"
except Exception as e:
    log("view transform", e)
scene.view_settings.look = "None"
bpy.context.view_layer.use_pass_z = True

camd = bpy.data.cameras.new("camera")
camd.sensor_width = 36.0
camd.sensor_fit = "HORIZONTAL"
camd.clip_start = 0.1
camd.clip_end = 60000.0
co_cam = bpy.data.objects.new("camera", camd)
scene.collection.objects.link(co_cam)
scene.camera = co_cam

# ---------------------------------------------------------------- compositor: the air, Kuwahara, bloom
g = bpy.data.node_groups.new("alpine_post", "CompositorNodeTree")
g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
rl = g.nodes.new("CompositorNodeRLayers")
rl.scene = scene


def _m(op, a=None, b=None, clamp=False):
    n = g.nodes.new("ShaderNodeMath")
    n.operation = op
    n.use_clamp = clamp
    for i, v in enumerate((a, b)):
        if v is None:
            continue
        if isinstance(v, bpy.types.NodeSocket):
            g.links.new(v, n.inputs[i])
        else:
            n.inputs[i].default_value = v
    return n


_FOG_MAX = FOG_MAX_CLAY if CLAY else FOG_MAX
_near = _m("LESS_THAN", rl.outputs["Depth"], 59000.0)
_ln = _m("LOGARITHM", _m("MAXIMUM", rl.outputs["Depth"], FOG_NEAR).outputs[0], math.e)
_span = math.log(FOG_FAR) - math.log(FOG_NEAR)
_fog = _m("MULTIPLY_ADD", _ln.outputs[0], 1.0 / _span, clamp=True)
_fog.inputs[2].default_value = -math.log(FOG_NEAR) / _span
_solid = _m("MULTIPLY", _fog.outputs[0], _near.outputs[0])
_sc = _m("MULTIPLY", _solid.outputs[0], FOG * _FOG_MAX)
AIR_MIX = g.nodes.new("ShaderNodeMix")
AIR_MIX.data_type = "RGBA"
g.links.new(_sc.outputs[0], AIR_MIX.inputs[0])
g.links.new(rl.outputs["Image"], AIR_MIX.inputs[6])
last = AIR_MIX.outputs[2]
if KUWAHARA > 0 and not CLAY:
    kw = g.nodes.new("CompositorNodeKuwahara")
    kw.inputs["Type"].default_value = "Anisotropic"
    kw.inputs["Size"].default_value = max(1, int(round(KUWAHARA * args.size / 1920.0)))
    kw.inputs["Uniformity"].default_value = 3
    kw.inputs["Sharpness"].default_value = KUWAHARA_SHARP
    kw.inputs["Eccentricity"].default_value = 1.0
    g.links.new(last, kw.inputs["Image"])
    last = kw.outputs["Image"]
if BLOOM > 0:
    gl = g.nodes.new("CompositorNodeGlare")
    gl.inputs["Type"].default_value = "Bloom"
    gl.inputs["Threshold"].default_value = 1.0
    gl.inputs["Strength"].default_value = BLOOM
    gl.inputs["Size"].default_value = 0.4
    g.links.new(last, gl.inputs["Image"])
    last = gl.outputs["Image"]
_out = g.nodes.new("NodeGroupOutput")
g.links.new(last, _out.inputs[0])
scene.compositing_node_group = g


def setup_cycles():
    r.engine = "CYCLES"
    cy = scene.cycles
    try:
        prefs = bpy.context.preferences.addons["cycles"].preferences
        for dev_type in ("OPTIX", "CUDA"):
            try:
                prefs.compute_device_type = dev_type
                prefs.get_devices()
                gpus = [d for d in prefs.devices if d.type == dev_type]
                if gpus:
                    for d in prefs.devices:
                        d.use = d.type == dev_type
                    cy.device = "GPU"
                    log("cycles on", dev_type, [d.name for d in gpus])
                    break
            except Exception as e:
                log("cycles device", dev_type, e)
    except Exception as e:
        log("cycles prefs", e)
    cy.samples = CY["samples"]
    cy.use_denoising = bool(CY["denoise"])
    try:
        cy.denoiser = "OPTIX"
    except Exception:
        cy.denoiser = "OPENIMAGEDENOISE"
    cy.max_bounces = 12
    cy.diffuse_bounces = 3
    cy.transmission_bounces = 8
    cy.transparent_max_bounces = CY["transparent_bounces"]
    cy.volume_bounces = 1
    cy.volume_step_rate = 4.0
    cy.sample_clamp_indirect = CY["clamp_indirect"]
    r.film_transparent = False


def apply_bl(nm=None):
    """ENGINE='cycles': the one backlit sun (BL_SUN), exposure and the far air"""
    sun.rotation_euler = (-TO_SUN).to_track_quat("-Z", "Y").to_euler()
    sun_data.color = BL_SUN["colour"]
    sun_data.energy = BL_SUN["strength"]
    sun_data.angle = math.radians(BL_SUN["angle"])
    if SUN2 is not None:
        SUN2.rotation_euler = sun.rotation_euler
        SUN2.data.color = BL_SUN["colour"]
        SUN2.data.energy = BL_SUN["strength"] * BL_CLOUD["sun2"]
        SUN2.data.angle = math.radians(BL_SUN["angle"])
    scene.view_settings.exposure = BL_EXPOSURE
    AIR_MIX.inputs[7].default_value = C(*BL_AIR["colour"])
    ob_mist.hide_render = True
    for o in SHADES.objects:          # each shot's own cloud shadows only
        o.hide_render = (not BL_SHADE_ON) or (nm is not None and not o.name.startswith(f"shade_{nm}_"))


def apply_time(name):
    L = DAWN if name == "dawn" else NOON
    az, el = math.radians(L["sun_az"]), math.radians(L["sun_el"])
    to_sun = Vector((math.sin(az) * math.cos(el), math.cos(az) * math.cos(el), math.sin(el)))
    sun.rotation_euler = (-to_sun).to_track_quat("-Z", "Y").to_euler()
    sun_data.color = L["sun_colour"]
    sun_data.energy = L["sun"]
    sun_data.angle = math.radians(L["sun_angle"])
    els = SKY_RAMP.color_ramp.elements
    els[0].color = C(*L["sky_horizon"])
    els[1].color = C(*L["sky_mid"])
    els[2].color = C(*L["sky_zenith"])
    SKY_STR.inputs[3].default_value = L["sky"]
    SKY_STR.inputs[4].default_value = L["sky_show_clay"] if CLAY else L["sky_show"]
    scene.view_settings.exposure = L["exposure_clay"] if CLAY else L["exposure"]
    AIR_MIX.inputs[7].default_value = C(*(L["air_clay"] if CLAY else L["air"]))
    for o in SHADES.objects:
        o.hide_render = L["shade"] <= 0
    MIST_DENS.outputs[0].default_value = L["mist"]
    ob_mist.hide_render = L["mist"] <= 0


def set_camera(cam, focus):
    pos, fwd, right, up, lens = cam
    co_cam.location = pos
    co_cam.rotation_euler = fwd.to_track_quat("-Z", "Y").to_euler()
    camd.lens = lens
    camd.dof.use_dof = DOF_FSTOP > 0
    camd.dof.focus_distance = focus
    camd.dof.aperture_fstop = max(DOF_FSTOP, 0.1)


# ---------------------------------------------------------------- data for the map and the profile (route_plots.py)
def write_route_data(path):
    xs = np.arange(MAP["x"][0], MAP["x"][1], MAP["px"])
    ys = np.arange(MAP["y"][0], MAP["y"][1], MAP["px"])
    X, Y = np.meshgrid(xs, ys)
    Z = height(X.ravel(), Y.ravel()).reshape(X.shape)
    s_ax, d_ax = project(X.ravel(), Y.ravel(), APTS, ATAN, AS)
    half = tab(FLOOR_HALF, np.clip(s_ax / AXIS_L, 0, 1))
    edge = (np.abs(d_ax) - half).reshape(X.shape)
    cams = []
    for nm_, s_ in SHOTS.items():
        pos, fwd = s_["cam"][0], s_["cam"][1]
        cams.append((pos.x, pos.y, pos.z, fwd.x, fwd.y, fwd.z, 18.0 / s_["cam"][4]))
    prof_s = np.arange(0.0, ROUTE_L + 0.5, 1.0)
    pxx = np.interp(prof_s, RS, RPTS[:, 0])
    pyy = np.interp(prof_s, RS, RPTS[:, 1])
    np.savez(path, xs=xs, ys=ys, Z=Z, edge=edge, route=RPTS, route_s=RS, route_len=ROUTE_L,
             prof_s=prof_s, prof_z=height(pxx, pyy), prof_ctrl=np.array(PROFILE), sections=np.array(SECTIONS),
             cloud_z=CLOUD_SEA["z"], cams=np.array(cams), cam_names=np.array(list(SHOTS.keys())),
             tip=np.array([TIP.x, TIP.y, ground_z(TIP.x, TIP.y)]))
    log("route data ->", path)


write_route_data(os.path.join(args.out, "route_data.npz"))

# ---------------------------------------------------------------- the far scenery's game version (bake / game)
def lod_kind(owner):
    if owner in (200, 201):
        return "wall", ("wall_L" if owner == 200 else "wall_R")
    if 100 <= owner < 200:
        return "spur", f"spur_{owner - 100 + 1}"
    if owner >= 300:
        return "land", f"land_{owner - 300}"
    kind = PEAKS[owner][4]
    return kind, f"{kind}_{owner:02d}"


def cloud_kind(o):
    nm = o.name
    if nm.startswith("cloud_"):
        i = int(nm.split("_")[1])
        if i < len(BL_CLOUDS):
            fx, fy, depth, W, H, kind = BL_CLOUDS[i]
            return "streak" if kind == "streak" else ("cumulus_big" if W >= 2500 else "cumulus")
    if nm.startswith("band_"):
        return "streak"
    return "puff"


def run_bake():
    import bake_far as BF
    os.makedirs(BAKE_DIR, exist_ok=True)
    setup_cycles()
    apply_bl("start")
    coll = collection("GAME_FAR")
    lines = ["piece                   kind         tris(hi)   tris(game)  texture  uv"]
    tot_t, tot_px = 0, 0
    his = [ob_near, ob_far]
    for o in bpy.data.objects:          # only the ground and the clouds matter for the bake
        if o.type == "MESH" and o not in his and o.name not in CLOUDS_COLL.objects:
            o.hide_render = True
    arrays = []
    off = 0
    for h in his:
        co, quads, own = BF.mesh_arrays(h)
        arrays.append((co, quads + off, own))
        off += len(co)
    CO = np.concatenate([a[0] for a in arrays])
    Q = np.concatenate([a[1] for a in arrays])
    OWN = np.concatenate([a[2] for a in arrays])
    fown = OWN[Q]                       # (faces, 4)
    fz = CO[:, 2][Q].max(axis=1)
    keep = fz > LOD_ZMIN
    owners = sorted(set(np.unique(OWN).tolist()) - {-1})
    t0 = time.time()
    for ow in owners:
        sel = keep & (fown == ow).any(axis=1)
        if sel.sum() < 50:
            continue
        kind, name = lod_kind(ow)
        tris_budget, px = LOD_BUDGET[kind]
        low = BF.build_mesh("game_" + name, CO, Q[sel], coll)
        low.visible_shadow = False
        n0, n1 = BF.decimate(low, tris_budget)
        uvm = BF.unwrap(low)
        bb = np.array([v.co[:] for v in low.data.vertices])
        diag = float(np.linalg.norm(bb.max(0) - bb.min(0)))
        ext = float(np.clip(diag * 0.012, 4.0, 120.0))
        alb = BF.new_image(name + "_albedo", px)
        BF.bake_into(low, his, alb, "DIFFUSE", ext, 8, "sRGB")
        BF.save_image(alb, os.path.join(BAKE_DIR, name + "_albedo.png"))
        nrm = BF.new_image(name + "_normal", px, nonc=True)
        BF.bake_into(low, his, nrm, "NORMAL", ext, 1, "Non-Color")
        BF.save_image(nrm, os.path.join(BAKE_DIR, name + "_normal.png"))
        low["lod_kind"] = kind
        lines.append(f"{name:23s} {kind:10s} {n0:10d} {n1:10d}  {px:5d}^2  {uvm}")
        tot_t += n1
        tot_px += px * px
        log("baked", name, n0, "->", n1, "tris,", px, "px,", f"{time.time() - t0:.0f}s so far")
    lines.append(f"{'mountains total':23s} {'':10s} {'':10s} {tot_t:10d}  {tot_px / 1e6:.1f} Mpx")
    # clouds: the lit colour (sun, sky, their own fill; no air) on a decimated shell
    ctot, cpx = 0, 0
    lines.append("")
    lines.append("cloud                   kind         tris(hi)   tris(game)  texture")
    # the cloud sea in two pieces: near the tip (detailed) and the rest
    sco, squads, _so = None, None, None
    me_s = ob_sea.data
    sco = np.empty(len(me_s.vertices) * 3, np.float32)
    me_s.vertices.foreach_get("co", sco)
    sco = sco.reshape(-1, 3)
    svi = np.empty(len(me_s.loops), np.int32)
    me_s.loops.foreach_get("vertex_index", svi)
    squads = svi.reshape(-1, 4)
    cen = sco[squads].mean(axis=1)
    near = (np.abs(cen[:, 0] - TIP.x) < LOD_SEA_NEAR) & (np.abs(cen[:, 1] - TIP.y) < LOD_SEA_NEAR)
    near_ring = (np.abs(cen[:, 0] - TIP.x) < LOD_SEA_NEAR + 60) & (np.abs(cen[:, 1] - TIP.y) < LOD_SEA_NEAR + 60)
    sea_parts = [("cloud_sea_near", "sea_near", squads[near_ring]), ("cloud_sea_far", "sea", squads[~near])]
    for o in [ob_sea] * len(sea_parts) + [c for c in CLOUDS_COLL.objects if c is not ob_sea]:
        if o is ob_sea:
            nm, kind, qs = sea_parts.pop(0)
            tris_budget, px = LOD_BUDGET[kind]
            low = BF.build_mesh("game_" + nm, sco, qs, coll)
            n0, n1 = BF.decimate(low, tris_budget)
            low.visible_shadow = False
            BF.unwrap_top(low)
            lit = BF.new_image(nm + "_lit", px)
            BF.bake_into(low, [o], lit, "COMBINED", 30.0, 32, "sRGB")
            BF.save_image(lit, os.path.join(BAKE_DIR, nm + "_lit.png"))
            low["lod_kind"] = kind
            lines.append(f"{nm:23s} {kind:12s} {n0:10d} {n1:10d}  {px:5d}^2")
            ctot += n1
            cpx += px * px
            log("baked cloud", nm, n0, "->", n1)
            continue
        kind, nm = cloud_kind(o), o.name
        tris_budget, px = LOD_BUDGET[kind]
        dg = bpy.context.evaluated_depsgraph_get()
        me = bpy.data.meshes.new_from_object(o.evaluated_get(dg))
        low = bpy.data.objects.new("game_" + nm, me)
        coll.objects.link(low)
        low.visible_shadow = False
        low.matrix_world = o.matrix_world
        n0, n1 = BF.decimate(low, tris_budget)
        BF.unwrap(low)
        bb = np.array([v.co[:] for v in low.data.vertices])
        diag = float(np.linalg.norm(bb.max(0) - bb.min(0)))
        ext = float(np.clip(diag * 0.02, 3.0, 150.0))
        lit = BF.new_image(nm + "_lit", px)
        BF.bake_into(low, [o], lit, "COMBINED", ext, 32, "sRGB")
        BF.save_image(lit, os.path.join(BAKE_DIR, nm + "_lit.png"))
        low["lod_kind"] = kind
        lines.append(f"{nm:23s} {kind:12s} {n0:10d} {n1:10d}  {px:5d}^2")
        ctot += n1
        cpx += px * px
        log("baked cloud", nm, n0, "->", n1)
    lines.append(f"{'clouds total':23s} {'':12s} {'':10s} {ctot:10d}  {cpx / 1e6:.1f} Mpx")
    lines.append(f"bake time {time.time() - t0:.0f} s")
    for o in coll.objects:
        o.data.materials.clear()
    bpy.data.libraries.write(os.path.join(BAKE_DIR, "far_game.blend"), set(coll.objects), fake_user=True)
    with open(os.path.join(BAKE_DIR, "budget.txt"), "w", encoding="utf-8") as fh:
        fh.write("\n".join(lines) + "\n")
    log("bake done ->", BAKE_DIR)


def mat_far_game(name, alb_path, nrm_path):
    """the game version's mountain material: baked colour and normal, lit by the same sun and sky, with the same
    cool fill in the far shade, the faint lit crest and the air (camera rays)"""
    m = new_mat(name)
    nb = NB(m)
    ta = nb.node("ShaderNodeTexImage")
    ta.image = bpy.data.images.load(alb_path, check_existing=True)
    tn = nb.node("ShaderNodeTexImage")
    tn.image = bpy.data.images.load(nrm_path, check_existing=True)
    tn.image.colorspace_settings.name = "Non-Color"
    nm_ = nb.node("ShaderNodeNormalMap", {"Color": tn.outputs["Color"], "Strength": 1.0})
    alb = ta.outputs["Color"]
    d = nb.node("ShaderNodeBsdfDiffuse", {"Color": alb, "Roughness": 1.0, "Normal": nm_.outputs[0]}).outputs[0]
    a_, e_ = math.radians(BL_SUN["az"]), math.radians(BL_SUN["el"])
    sunv = (math.sin(a_) * math.cos(e_), math.cos(a_) * math.cos(e_), math.sin(e_))
    ndl = nb.node("ShaderNodeVectorMath", {0: nm_.outputs[0], 1: sunv}, operation="DOT_PRODUCT").outputs["Value"]
    nl = nb.maprange(ndl, BL_TONE["nl"][0], BL_TONE["nl"][1])
    cam = nb.node("ShaderNodeCameraData")
    ff = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nl), nb.maprange(cam.outputs["View Distance"], BL_TONE["fill_d"][0], BL_TONE["fill_d"][1]))
    fc_ = nb.mix(1.0, alb, C(*BL_TONE["fill_col"]), blend="MULTIPLY")
    em = nb.node("ShaderNodeEmission", {"Color": fc_, "Strength": nb.math("MULTIPLY", ff, BL_TONE["fill"])}).outputs[0]
    sh = nb.node("ShaderNodeAddShader", {0: d, 1: em}).outputs[0]
    if BL_RIM["amt"] > 0:
        lwn = nb.node("ShaderNodeLayerWeight", {"Blend": 0.5})
        rm = nb.math("MULTIPLY", nb.maprange(lwn.outputs["Facing"], BL_RIM["from"], 1.0), nb.maprange(ndl, 0.0, 0.6))
        er = nb.node("ShaderNodeEmission", {"Color": C(*BL_RIM["colour"]), "Strength": nb.math("MULTIPLY", rm, BL_RIM["amt"])}).outputs[0]
        sh = nb.node("ShaderNodeAddShader", {0: sh, 1: er}).outputs[0]
    nb.out(K.air_haze(m.node_tree, sh))
    return m


def mat_cloud_game(name, lit_path, sea=False):
    """the game version's cloud: its baked lit colour shown as is (unlit), the soft edge (alpha by facing), the
    sun-side edge, and the air"""
    m = new_mat(name)
    m.surface_render_method = "DITHERED"
    nb = NB(m)
    ti = nb.node("ShaderNodeTexImage")
    ti.image = bpy.data.images.load(lit_path, check_existing=True)
    em = nb.node("ShaderNodeEmission", {"Color": ti.outputs["Color"], "Strength": 1.0}).outputs[0]
    lw = nb.node("ShaderNodeLayerWeight", {"Blend": 0.5})
    if not sea and BL_CLOUD["edge"] > 0:
        geo3 = nb.node("ShaderNodeNewGeometry")
        a3 = math.radians(BL_SUN["az"])
        tw3 = nb.node("ShaderNodeVectorMath", {0: geo3.outputs["Normal"], 1: (math.sin(a3), math.cos(a3), 0.6)},
                      operation="DOT_PRODUCT").outputs["Value"]
        ef = nb.math("MULTIPLY", nb.maprange(lw.outputs["Facing"], BL_CLOUD["edge_from"], 1.0), nb.maprange(tw3, 0.0, 0.8))
        ge = nb.node("ShaderNodeEmission", {"Color": C(*BL_CLOUD["edge_col"]), "Strength": nb.math("MULTIPLY", ef, BL_CLOUD["edge"])})
        em = nb.node("ShaderNodeAddShader", {0: em, 1: ge.outputs[0]}).outputs[0]
    em = K.air_haze(m.node_tree, em, haze=False)
    if sea:
        nb.out(em)
        return m
    tc = nb.node("ShaderNodeTexCoord")
    nz = nb.noise(tc.outputs["Object"], 1 / 120.0, 3.0)
    facing = nb.math("ADD", lw.outputs["Facing"], nb.math("MULTIPLY", nb.math("SUBTRACT", nz, 0.5), 0.35))
    alpha = nb.maprange(facing, 1.0 - CLOUD_EDGE, 1.0, 1.0, 0.0)
    tp = nb.node("ShaderNodeBsdfTransparent")
    mx = nb.node("ShaderNodeMixShader", {0: alpha})
    nb.nt.links.new(tp.outputs[0], mx.inputs[1])
    nb.nt.links.new(em, mx.inputs[2])
    nb.out(mx.outputs[0])
    return m


def load_game():
    import bmesh as _bm
    path = os.path.join(BAKE_DIR, "far_game.blend")
    with bpy.data.libraries.load(path) as (data_from, data_to):
        data_to.objects = list(data_from.objects)
    coll = collection("GAME_FAR")
    parts = [p.strip() for p in GAME_PARTS.split(",")]
    nm_, nc_ = 0, 0
    for o in data_to.objects:
        if o is None:
            continue
        kind = o.get("lod_kind", "")
        is_cloud = kind in ("cumulus_big", "cumulus", "streak", "puff", "sea", "sea_near")
        if (is_cloud and "clouds" not in parts) or (not is_cloud and "mountains" not in parts):
            continue
        coll.objects.link(o)
        base = o.name[len("game_"):]
        if is_cloud:
            o.data.materials.append(mat_cloud_game("g_" + base, os.path.join(BAKE_DIR, base + "_lit.png"),
                                                   sea=kind in ("sea", "sea_near")))
            o.visible_shadow = False
            nc_ += 1
        else:
            o.data.materials.append(mat_far_game("g_" + base, os.path.join(BAKE_DIR, base + "_albedo.png"),
                                                 os.path.join(BAKE_DIR, base + "_normal.png")))
            nm_ += 1
    if "mountains" in parts:
        ob_far.hide_render = True
        # the near terrain keeps only the walkable floor (with a one-face overlap); its walls come from the game set
        bm = _bm.new()
        bm.from_mesh(ob_near.data)
        lay_ = bm.verts.layers.int.get("own")
        dead = [f for f in bm.faces if all(v[lay_] != -1 for v in f.verts)]
        _bm.ops.delete(bm, geom=dead, context="FACES")
        bm.to_mesh(ob_near.data)
        bm.free()
    if "clouds" in parts:
        for o in CLOUDS_COLL.objects:
            o.hide_render = True
    log("game version:", nm_, "mountain pieces,", nc_, "clouds from", path)


if CYCLES and MOUNTAIN_LOD == "bake":
    run_bake()
    args.no_render = True
    args.blend = ""
elif CYCLES and MOUNTAIN_LOD == "game":
    load_game()

wanted = [s.strip() for s in args.shots.split(",") if s.strip()]
if args.walk > 0:
    # the far scenery along the whole walk (a check for FAR_MODE matte: does it hold, where does it tear?): cameras at
    # the approved follow height, 13 m behind Lulu, looking down the valley; no plants, no Lulu (only the far view)
    for _i in range(args.walk):
        _s = 14.0 + (ROUTE_L - 16.0) * _i / max(args.walk - 1, 1)
        _nm = f"walk{_i:02d}"
        SHOTS[_nm] = follow_shot(_s, dict(back=13.0, h=2.6, side=-1.5, lens=22), past_tip(800.0, 40.0))
        PER_SHOT[_nm] = []
        if args.walk_yaw:
            # look round at each stop (the lead, 2026-11-20: what shows when the player turns): the same point at eye
            # height, turned by each yaw (deg, + = right of the walk's direction), wide lens, looking a little up
            _c = SHOTS.pop(_nm)["cam"]
            _y0 = math.degrees(math.atan2(_c[1].x, _c[1].y))
            _p = Vector((_c[0].x, _c[0].y, ground_z(_c[0].x, _c[0].y) + 1.6))
            for _yw in [float(v) for v in args.walk_yaw.split(",")]:
                _n2 = f"{_nm}_y{int(_yw) % 360:03d}"
                SHOTS[_n2] = dict(cam=(_p, *basis(_y0 + _yw, 8.0), 16), lulu=_p, time=None)
                PER_SHOT[_n2] = []
                wanted.append(_n2)
            continue
        wanted.append(_nm)
prefix =CY["prefix"] if CYCLES else ("clay" if CLAY else "alpine")
if CYCLES and MOUNTAIN_LOD == "game":
    prefix = prefix + "_game"
if CYCLES:
    setup_cycles()


def matte_cam(nm):
    """a MATTE projector's camera (the same tuple as the shots')"""
    P = MATTE[nm]
    if "shot" in P:
        c = SHOTS[P["shot"]]["cam"]
        pos = c[0] + Vector((0.0, 0.0, P.get("dh", 0.0)))
        yaw = math.degrees(math.atan2(c[1].x, c[1].y)) + P.get("yaw", 0.0)
    elif "side" in P:              # at f of the route, turned `side` deg from the way down it (+ right, - left)
        lp, lt = route_point_ext(P["f"] * ROUTE_L)
        pos = Vector((lp.x, lp.y, ground_z(lp.x, lp.y) + P["h"]))
        yaw = math.degrees(math.atan2(lt.x, lt.y)) + P["side"]
    else:
        lp, _ = route_point_ext(P["f"] * ROUTE_L)
        pos = Vector((lp.x, lp.y, ground_z(lp.x, lp.y) + P["h"]))
        tgt = past_tip(*P["look"])
        yaw = math.degrees(math.atan2(tgt.x - pos.x, tgt.y - pos.y)) + P.get("yaw", 0.0)
    pitch = P["pitch"]
    if pitch is None:
        pitch = math.degrees(math.asin(max(-1.0, min(1.0, SHOTS[P["shot"]]["cam"][1].z))))
    return (pos, *basis(yaw, pitch), P["lens"])


if CYCLES and FAR_MODE == "matte":
    import far_matte as FM
    MATTE["far_y"] = (TIP.y + MATTE["far_from"][0], TIP.y + MATTE["far_from"][1])
    _rs = np.arange(0.0, ROUTE_L + 1.0, 10.0)        # the walk, for the projectors' resolution test (MATTE res)
    MATTE["route_pts"] = [(float(np.interp(s_, RS, RPTS[:, 0])), float(np.interp(s_, RS, RPTS[:, 1])),
                           float(route_z(s_)) + 1.2) for s_ in _rs]
    # the clouds are painted (hidden from the camera); the tower stays geometry: a thin white line is exactly where
    # it must be from every viewpoint, and the painter kept drawing a second one
    FM.apply(MATTE, [ob_near, ob_far], ob_sea, [M_GROUND], M_CLOUDSEA,
             [o for o in CLOUDS_COLL.objects if o is not ob_sea], world)
    FM.hide_behind_plate(M_TOWER)
    if MATTE.get("decimate", 0) > 0:      # a test of the game's budget: the far terrain and the cloud sea decimated
        for _o in (ob_far, ob_sea):
            _md = _o.modifiers.new("decimate", "DECIMATE")
            _md.decimate_type = "COLLAPSE"
            _md.ratio = MATTE["decimate"]
        bpy.context.view_layer.update()
        _dg = bpy.context.evaluated_depsgraph_get()
        for _o in (ob_far, ob_sea):
            log("decimated", _o.name, len(_o.evaluated_get(_dg).data.polygons), "faces")
def mat_model_bake(name, ng, sea=False, cov_only=False):
    """the bake material: the projected paintings (far_matte's group: Color, coverage O) blended by their coverage
    into the procedural colour (mountain_albedo; the sea: pale cloud) lit by the sun and an ambient term, as emission"""
    m = new_mat(name)
    nb = NB(m)
    geo = nb.node("ShaderNodeNewGeometry")
    P_ = MODEL["palette"]
    a_, e_ = math.radians(BL_SUN["az"]), math.radians(BL_SUN["el"])
    ndl = nb.node("ShaderNodeVectorMath", {0: geo.outputs["Normal"],
                                           1: (math.sin(a_) * math.cos(e_), math.cos(a_) * math.cos(e_), math.sin(e_))},
                  operation="DOT_PRODUCT").outputs["Value"]
    L = nb.node("ShaderNodeMapRange", {0: ndl, 1: P_["cut"][0], 2: P_["cut"][1]}, interpolation_type="SMOOTHSTEP").outputs[0]
    if sea:
        fb = nb.mix(L, C(*P_["cloud"][1]), C(*P_["cloud"][0]))
    else:
        # the paintings' own palette (where no painting reaches): warm ochre rock in the sun, cool grey-violet in
        # shade, grass low and gentle, snow high and gentle; soft noisy edges, no Voronoi blocks
        xyz = nb.node("ShaderNodeSeparateXYZ", {0: geo.outputs["Position"]}).outputs
        nz = nb.node("ShaderNodeSeparateXYZ", {0: geo.outputs["Normal"]}).outputs[2]
        n1 = nb.noise(geo.outputs["Position"], 1 / 160.0, 3.0, 0.55)
        n2 = nb.noise(geo.outputs["Position"], 1 / 40.0, 2.0, 0.5)
        rock = nb.mix(L, C(*P_["rock"][1]), C(*P_["rock"][0]))
        rock = nb.mix(nb.maprange(n2, 0.35, 0.65, 0.0, 0.25), rock, C(*P_["rock2"]))
        # tilted strata, as the paintings have them: dark and light bands along a tilted plane, wavering
        tilt = nb.node("ShaderNodeVectorMath", {0: geo.outputs["Position"], 1: MTN["strata_tilt"]},
                       operation="DOT_PRODUCT").outputs["Value"]
        band = nb.math("SINE", nb.math("ADD", nb.math("DIVIDE", tilt, P_["strata"] / 6.283), nb.math("MULTIPLY", n1, 7.0)))
        rock = nb.mix(nb.maprange(band, 0.3, 1.0, 0.0, P_["strata_k"]), rock, C(*P_["rock2"]))
        rock = nb.mix(nb.maprange(band, -1.0, -0.6, P_["strata_k"] * 0.8, 0.0), rock, C(*P_["rock_light"]))
        gz = nb.math("ADD", P_["grass_top"], nb.math("MULTIPLY", nb.math("SUBTRACT", n1, 0.5), 240.0))
        gm = nb.math("MULTIPLY", nb.maprange(nb.math("SUBTRACT", xyz[2], gz), 20.0, -20.0),
                     nb.maprange(nz, 0.66, 0.78))
        grass = nb.mix(L, C(*P_["grass"][1]), C(*P_["grass"][0]))
        col = nb.mix(gm, rock, grass)
        sz = nb.math("ADD", SNOW_Z, nb.math("MULTIPLY", nb.math("SUBTRACT", n1, 0.5), 2.0 * SNOW_NOISE))
        sm = nb.math("MULTIPLY", nb.maprange(nb.math("SUBTRACT", xyz[2], sz), -30.0, 30.0),
                     nb.maprange(nz, 0.5, 0.65))
        snow = nb.mix(L, C(*P_["snow"][1]), C(*P_["snow"][0]))
        fb = nb.mix(sm, col, snow)
    gn = nb.node("ShaderNodeGroup")
    gn.node_tree = ng
    cov = nb.maprange(gn.outputs["O"], MODEL["cover"][0], MODEL["cover"][1])
    col = nb.mix(cov, fb, gn.outputs["Color"])
    if cov_only:        # the coverage itself as grey (the dawn bake's _cov maps: where the dawn painting reached)
        col = nb.node("ShaderNodeCombineXYZ", {0: cov, 1: cov, 2: cov}).outputs[0]
    nb.out(nb.node("ShaderNodeEmission", {"Color": col, "Strength": 1.0}).outputs[0])
    return m


MODEL_PIECES = []


WALL_INFO = {}


def build_walls(MB, pieces):
    """WALL: the near walls as real rock (wall_rock.py). Which: every terrain owner whose kind is in WALL kinds and
    which comes within WALL reach m of the walk; their painted pieces are hidden and replaced by one welded mesh cut
    from the high-detail source terrain (faces of those owners not touching the walkable floor), displaced and lit"""
    import wall_rock as WR
    CO, Q, OWN = MB.owner_arrays([ob_near, ob_far])
    fown = OWN[Q]
    rp = np.stack([np.interp(np.arange(0, ROUTE_L, 10.0), RS, RPTS[:, 0]),
                   np.interp(np.arange(0, ROUTE_L, 10.0), RS, RPTS[:, 1])], -1)
    kinds = [k.strip() for k in WALL["kinds"].split(",") if k.strip()]
    chosen = []
    for ow in sorted(set(np.unique(OWN).tolist()) - {-1}):
        kind, name = MB.piece_name(ow, PEAKS)
        if kind not in kinds:
            continue
        vv = CO[OWN == ow][::7, :2]
        if len(vv) == 0:
            continue
        dmin = np.inf
        for a in range(0, len(vv), 20000):
            d2 = ((vv[a:a + 20000, None, :] - rp[None, :, :]) ** 2).sum(-1)
            dmin = min(dmin, float(np.sqrt(d2.min())))
        if dmin <= WALL["reach"]:
            chosen.append((ow, name, dmin))
    if not chosen:
        log("walls: none chosen")
        return
    sel_own = np.array([c[0] for c in chosen])
    face = np.isin(fown, sel_own).any(axis=1) & ~(fown == -1).any(axis=1) & (CO[:, 2][Q].max(axis=1) > MODEL["zmin"])
    # the floor's own steep faces (the cliffs dropping off the ridge near the tip: owner -1, so they stayed in the
    # walkable floor with the ground's material, a flat dark blue-grey in their shade, and met the rock in a staircase
    # along the grid): rock too, cut out of the floor
    fv = CO[Q]
    fn = np.cross(fv[:, 2] - fv[:, 0], fv[:, 3] - fv[:, 1])
    fnz = fn[:, 2] / np.maximum(np.linalg.norm(fn, axis=1), 1e-9)
    steep_floor = (fown == -1).any(axis=1) & (fnz < WALL["floor_nz"]) & (CO[:, 2][Q].max(axis=1) > MODEL["zmin"])
    face |= steep_floor
    n_near = len(ob_near.data.polygons)
    WALL_INFO["near_dead"] = set(np.nonzero(steep_floor[:n_near])[0].tolist())
    log("walls: + the floor's steep faces:", int(steep_floor.sum()))
    coll = collection("WALLS")
    ob, nq = WR.build_mesh("walls_rock", CO, Q[face], coll, WALL["edge_rings"])
    tilt = Vector(WALL["tilt"] or MTN["strata_tilt"]).normalized()
    ob.data.materials.append(WR.material("walls_rock", WALL, K, C, tuple(tilt), TO_SUN))
    WR.adaptive(ob, WALL, scene)
    names = set("mtn_" + c[1] for c in chosen)
    for o in pieces:
        if o.name in names:
            o.hide_render = True
            o.hide_viewport = True
    WALL_INFO.update(quads=nq, pieces=sorted(c[1] for c in chosen))
    log("walls:", nq, "source quads from", ", ".join(f"{c[1]} ({c[2]:.0f} m)" for c in chosen))


def build_model():
    """MOUNTAIN_LOD='model': cut, decimate, unwrap and bake every mountain (MODEL bake=1), or load them (bake=0);
    give them their materials; hide the high-detail far terrain and the cloud sea; keep only the walkable floor of the
    near terrain (its walls are pieces now)"""
    import model_bake as MB
    import bmesh as _bm
    tex_dir = os.path.join(MODEL["dir"], "tex")
    lib = os.path.join(MODEL["dir"], "model_far.blend")
    coll = collection("MOUNTAINS")
    info = []
    if MODEL["bake"]:
        ng = bpy.data.node_groups.get("matte_proj")
        mg, ms = mat_model_bake("bake_ground", ng), mat_model_bake("bake_sea", ng, sea=True)
        pieces = MB.build_pieces([ob_near, ob_far], ob_sea, PEAKS, MODEL["budget"], coll, MODEL["zmin"],
                                 (TIP.x, TIP.y), MODEL["sea_near"])
        # each piece from a cropped copy of the source (memory: the whole terrain is never in Cycles at once)
        MB.bake_cropped(pieces, [ob_near, ob_far], ob_sea, (mg, ms), tex_dir, MODEL["samples"], MODEL["margin"],
                        collection("BAKE_SRC"))
        scene.cycles.samples = CY["samples"]
        MB.save_pieces(pieces, lib)
        objs = [p[0] for p in pieces]
        info = [(p[0].name[len("mtn_"):], p[1], p[3], p[4], p[2]) for p in pieces]
        MB.write_budget(os.path.join(MODEL["dir"], "model_budget.txt"), info)
    else:
        objs = MB.load_pieces(lib, coll)
    for o in objs:
        nm = o.name[len("mtn_"):]
        o.data.materials.clear()
        o.data.materials.append(MB.piece_material(nm, os.path.join(tex_dir, nm + ".png"), MOUNTAIN_SHADE))
        o.visible_shadow = not o.get("piece_kind", "").startswith("sea")
    MODEL_PIECES.extend(objs)
    DW = DAWN_PAINT
    dawn_dir = os.path.join(MODEL["dir"], DW["tex"])
    dawn_pick = [o for o in objs if o.name[len("mtn_"):].startswith(tuple(DW["pieces"].split(",")))]
    if DW["bake"]:
        # bake the dawn textures of these pieces only (run with MATTE views = the dawn painting's view only, its
        # texture in MATTE tex): the colour, and the coverage (where the dawn painting reached)
        ng = bpy.data.node_groups.get("matte_proj")
        os.makedirs(dawn_dir, exist_ok=True)
        pcs = [(o, o.get("piece_kind", ""), MODEL["budget"][o.get("piece_kind", "range")][1], 0, 0) for o in dawn_pick]
        src = collection("BAKE_SRC")
        MB.bake_cropped(pcs, [ob_near, ob_far], ob_sea, (mat_model_bake("bake_ground_d", ng), mat_model_bake("bake_sea_d", ng, sea=True)),
                        dawn_dir, MODEL["samples"], MODEL["margin"], src)
        MB.bake_cropped(pcs, [ob_near, ob_far], ob_sea, (mat_model_bake("bake_cov_d", ng, cov_only=True),
                                                          mat_model_bake("bake_cov_sd", ng, sea=True, cov_only=True)),
                        dawn_dir, MODEL["samples"], MODEL["margin"], src, suffix="_cov")
        log("dawn textures baked:", [o.name for o in dawn_pick], "->", dawn_dir)
    elif BL_TIME == "dawn":
        n_ = 0
        for o in dawn_pick:
            nm = o.name[len("mtn_"):]
            dp, cp = os.path.join(dawn_dir, nm + ".png"), os.path.join(dawn_dir, nm + "_cov.png")
            if os.path.exists(dp) and os.path.exists(cp):
                o.data.materials.clear()
                o.data.materials.append(MB.piece_material_dawn(nm, os.path.join(tex_dir, nm + ".png"), dp, cp))
                n_ += 1
        log("dawn: pieces with their own dawn texture:", n_)
    if WALL["on"]:
        build_walls(MB, objs)
    for o in (ob_far, ob_sea):
        o.hide_render = True
        o.hide_viewport = True
    bm = _bm.new()
    bm.from_mesh(ob_near.data)
    lay_ = bm.verts.layers.int.get("own")
    nd_ = WALL_INFO.get("near_dead", set())
    bm.faces.index_update()
    dead = [f for f in bm.faces if all(v[lay_] != -1 for v in f.verts) or f.index in nd_]
    _bm.ops.delete(bm, geom=dead, context="FACES")
    bm.to_mesh(ob_near.data)
    bm.free()
    if WALL["on"] and WALL.get("floor_subdiv", 0) and WALL_INFO.get("quads"):
        # the floor gets the rock's own subdivision: Catmull-Clark pulls an open boundary in along a curve that
        # depends only on the boundary's vertices, so the floor and the rock (sharing those vertices) meet exactly.
        # Without it the rounded rock edge left saw-tooth gaps along the grid's staircase at the cliff tops
        import wall_rock as WR
        WR.adaptive(ob_near, WALL, scene)
    log("model:", len(objs), "pieces,", "baked" if MODEL["bake"] else "loaded", "; shade", MOUNTAIN_SHADE)


if CYCLES and args.sun_check:
    # is the walk in the sun? every 20 m along the route, a ray from 0.5 m above the floor (and 15 m to each side)
    # toward BL_SUN against the terrain (Roma 2026-11-20 review: the meadow went dark)
    import far_matte as FM
    _tr = FM.bvh_trees([ob_near, ob_far] + list(MODEL_PIECES))
    _sd = TO_SUN.normalized()
    _rows, _hit = [], 0
    for _s in np.arange(0.0, ROUTE_L, 20.0):
        _p, _t = route_point(float(_s))
        _lft = Vector((-_t.y, _t.x, 0.0))
        _blk = []
        for _off in (-15.0, 0.0, 15.0):
            _q = _p + _lft * _off
            _o = Vector((_q.x, _q.y, ground_z(_q.x, _q.y) + 0.5))
            _b = any(tr.ray_cast(_o + _sd * 0.5, _sd, 30000.0)[0] is not None for tr in _tr)
            _blk.append(_b)
        _hit += sum(_blk)
        _rows.append(f"{_s:5.0f} m: " + " ".join("shade" if b else "sun" for b in _blk))
    log("sun check (left, route, right):\n" + "\n".join(_rows))
    log(f"sun check: {_hit} of {3 * len(_rows)} points in shadow")
if CYCLES and MOUNTAIN_LOD == "model":
    build_model()
if CYCLES and args.canvas:
    import far_matte as FM
    os.makedirs(MATTE["src"], exist_ok=True)
    _trees = FM.bvh_trees([ob_near, ob_far, ob_sea])
    apply_bl("start")
    _keep = {ob_near, ob_far, ob_sea} | set(CLOUDS_COLL.objects)        # no tower in the canvases (see above)
    for _v in [v.strip() for v in args.canvas.split(",") if v.strip()]:
        FM.render_canvas(scene, co_cam, _v, matte_cam(_v), MATTE["canvas"], MATTE["depth"], MATTE["src"], _trees,
                         set_camera, _keep, MATTE["canvas_samples"],
                         mask_hide=[o for o in CLOUDS_COLL.objects if o is not ob_sea])
if CYCLES and BL_TIME == "dawn":
    log("dawn:", DAWN_MOD.late(BL_DAWN, scene))
if CYCLES and WALL.get("debug"):
    # who is what (a check): the walkable floor red, the rock walls green, the cloud sea yellow, the painted pieces
    # blue, the old far terrain / sea magenta, everything else grey; any face seen from its back white
    def _dbg(name, col):
        m_ = bpy.data.materials.new("dbg_" + name)
        m_.use_nodes = True
        nt_ = m_.node_tree
        nt_.nodes.clear()
        o_ = nt_.nodes.new("ShaderNodeOutputMaterial")
        g_ = nt_.nodes.new("ShaderNodeNewGeometry")
        mx_ = nt_.nodes.new("ShaderNodeMix")
        mx_.data_type = "RGBA"
        nt_.links.new(g_.outputs["Backfacing"], mx_.inputs[0])
        mx_.inputs[6].default_value = (*col, 1.0)
        mx_.inputs[7].default_value = (1.0, 1.0, 1.0, 1.0)
        e_ = nt_.nodes.new("ShaderNodeEmission")
        nt_.links.new(mx_.outputs[2], e_.inputs["Color"])
        nt_.links.new(e_.outputs[0], o_.inputs["Surface"])
        return m_
    _cols = {"floor": (1, 0, 0), "wall": (0, 1, 0), "sea": (1, 1, 0), "piece": (0, 0.2, 1), "old": (1, 0, 1),
             "other": (0.3, 0.3, 0.3)}
    _dm = {k: _dbg(k, c) for k, c in _cols.items()}
    for _o in scene.objects:
        if _o.type != "MESH" or not _o.data.materials:
            continue
        if _o is ob_near:
            _k = "floor"
        elif _o.name.startswith("walls_rock"):
            _k = "wall"
        elif _o.name.startswith("mtn_sea"):
            _k = "sea"
        elif _o.name.startswith("mtn_"):
            _k = "piece"
        elif _o in (ob_far, ob_sea):
            _k = "old"
        else:
            _k = "other"
        for _i in range(len(_o.data.materials)):
            _o.data.materials[_i] = _dm[_k]
if args.export_unity:
    # the Unity package (export_unity.py); nothing above changes, no render after it
    import export_unity as EU
    EU.run(globals(), args.export_unity, args.export_step)
    args.no_render = True
    args.blend = ""
if not args.no_render:
    for nm in wanted:
        if nm not in SHOTS:
            log("no shot called", nm)
            continue
        s = SHOTS[nm]
        own = "start" if nm in ("dawn", "vista") else nm
        for other, objs in PER_SHOT.items():
            for o in objs:
                o.hide_render = other != own
        if nm == "vista":           # the start shot's plants, without its near frame and Lulu
            for o in BL_FRAME_OBJS.get("start", []) + PER_SHOT["start"][:4]:
                o.hide_render = True
        for o in SCATTER.objects:   # the shrubs and boulders (shared by all shots): none in the overview
            if not o.name.startswith("bl_"):
                o.hide_render = nm == "overview"
        if CYCLES:
            apply_bl(own)
        else:
            apply_time(s["time"] or TIME)
        focus = (s["lulu"] - s["cam"][0]).length if nm != "wide" else 300.0
        set_camera(s["cam"], focus)
        _p, _f, _rt, _u, _ln = s["cam"]
        _v = s["lulu"] + Vector((0, 0, 0.6)) - _p
        _th = 18.0 / _ln
        log(f"{nm}: Lulu {(_v.length):.1f} m away, on screen x {0.5 + 0.5 * _v.dot(_rt) / _v.dot(_f) / _th:.2f}, "
            f"y {0.5 - 0.5 * _v.dot(_u) / _v.dot(_f) / (_th * 9 / 16):.2f}; camera z {_p.z:.1f}")
        _sc.inputs[1].default_value = FOG * _FOG_MAX * s.get("fog", 1.0)
        r.filepath = os.path.join(args.out, f"{prefix}_{nm}.png")
        t = time.time()
        bpy.ops.render.render(write_still=True)
        log("rendered", nm, f"{time.time() - t:.1f}s ->", r.filepath)
if args.blend and CYCLES and MOUNTAIN_LOD == "model":
    # the file the director opens by itself (Roma 2026-11-20): every camera kept and named, every plant shown (one
    # Lulu: the start's), the high-detail source terrain removed (the mountains are the baked pieces), images packed
    for nm in ("start", "follow", "flowers", "ridge", "edge", "vista", "turn_back", "turn_side", "overview"):
        if nm not in SHOTS:
            continue
        pos, fwd, right, up, lens = SHOTS[nm]["cam"]
        cd = bpy.data.cameras.new(nm)
        cd.sensor_width, cd.sensor_fit, cd.lens, cd.clip_start, cd.clip_end = 36.0, "HORIZONTAL", lens, 0.1, 60000.0
        co = bpy.data.objects.new(nm, cd)
        co.location = pos
        co.rotation_euler = fwd.to_track_quat("-Z", "Y").to_euler()
        scene.collection.objects.link(co)
        if nm == "start":
            scene.camera = co
    apply_bl("start")
    for other, objs in PER_SHOT.items():
        for i, o in enumerate(objs):
            lulu = o.name.startswith("lulu_")
            show = (not lulu) or other == "start"
            o.hide_render = not show
            o.hide_viewport = not show
    for o in SCATTER.objects:
        o.hide_render = o.hide_viewport = False
    for o in (ob_far, ob_sea):
        me_ = o.data
        bpy.data.objects.remove(o, do_unlink=True)
        bpy.data.meshes.remove(me_)
    if co_cam.name in bpy.data.objects:
        bpy.data.objects.remove(co_cam, do_unlink=True)
    scene.cycles.samples = CY["samples"]
    try:
        bpy.ops.file.pack_all()
    except Exception as e:
        log("pack:", e)
    os.makedirs(os.path.dirname(os.path.abspath(args.blend)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    log("saved", os.path.abspath(args.blend))
elif args.blend:
    if CYCLES:      # saved showing the flowers shot (the others' objects hidden; unhide them to look around)
        apply_bl("flowers")
        set_camera(SHOTS["flowers"]["cam"], 10.0)
        for other, objs in PER_SHOT.items():
            for o in objs:
                o.hide_render = other != "flowers"
                o.hide_viewport = other != "flowers"
    else:
        apply_time(TIME)
        set_camera(SHOTS["edge"]["cam"], EDGE["back"])
        for objs in PER_SHOT.values():
            for o in objs:
                o.hide_render = False
    os.makedirs(os.path.dirname(os.path.abspath(args.blend)), exist_ok=True)
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    log("saved", os.path.abspath(args.blend))
log("done")
