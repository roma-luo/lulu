"""The gorge's missing layers (2026-11-24): far massifs beyond the gorge, cloud banks between the layers, clouds in the
sky, plants (bushes, small trees, grass tufts, dead shrubs), stones in the shallows and on the dry bed, the foreground
that holds the frame's lower edge, and the open water's mirror. Called by scene_gorge.py (like lotus_kit.py).

Targets: Docs/art/reference/target_gorge_valley_style.png (the painting style: rock, plants, water),
target_gorge_depth_ref_layers.png (layers: massif with lit and shaded planes, paler ranks behind, clouds between them,
clouds in the sky, stones and bushes in front).

How it hooks in (scene_gorge.py):
  * every SC_ number below is copied into scene_gorge's globals before its --set is read (so `--set SC_X=...` works),
    and setup() copies them back;
  * build_all() after the lotus; apply_materials(tm) at the end of apply_time(); set_shot(name, cam) at the end of
    set_shot() (it turns the cloud cards to the camera and decides what each shot sees); open_water() inside
    water_shader() (only s > SC_WATER_S[0], only by day, never in the pool shot).
Nothing here is seen from the pool shot (approved): SC_NEAR_HIDE / SC_FAR_SHOTS.
"""
import math
import os
import random
import time

import bmesh
import bpy
import numpy as np
from mathutils import Matrix, Vector
from mathutils import noise as mnoise
from mathutils.bvhtree import BVHTree

# ================================================================ LOOK (scenery)
# ---- who sees what
SC_FAR_SHOTS = ("shallows", "dry", "sink", "mouth")   # shots that see the far massifs and the clouds (not the pool:
                            #   approved as it is; not the overview)
SC_NEAR_HIDE = ("pool",)    # shots in which the plants and stones are hidden (the pool is approved as it is)
SC_NIGHT_FADE = (0.55, 0.75)   # t over which the massifs and every cloud fade out (gone by sink t 0.76: the approved night
                            #   sky and the open desert stay as they were)
# ---- E: far massifs (beyond the gorge's end, in the gap the ground cameras look through)
SC_FAR_MASSIFS = [(-60.0, 1450.0, 260.0, 700.0, "range", 1, 15.0, ()),
                  (330.0, 1300.0, 220.0, 520.0, "range", 2, -20.0, ()),
                  (-560.0, 2950.0, 980.0, 1600.0, "peak", 11, 5.0, ("shallows",)),
                  (-260.0, 2750.0, 950.0, 1200.0, "peak", 8, -25.0, ("dry",)),
                  (650.0, 2450.0, 650.0, 850.0, "peak", 4, 30.0, ()),
                  (-300.0, 4500.0, 1250.0, 2600.0, "range", 5, 8.0, ()),
                  (500.0, 6000.0, 1850.0, 3200.0, "range", 6, -6.0, ()),
                  (-600.0, 8000.0, 2600.0, 3600.0, "range", 7, 4.0, ())]
#   (x, y world m, height m, radius m, kind, seed, crest azimuth deg from +x (None = random), shots that see it (() =
#   all)): near ridges (~1.3 km); the main peak (~2.8 km) -- a different one for shallows and for dry; a side peak;
#   three paler serrated ranges behind (4.5, 6, 8 km). 'peak' = main summit, shoulders, notch, sub-summit, spurs
#   and gullies down the faces; 'range' = a long serrated crest (ridge_graph())
SC_FAR_GRID = 260           # vertices across a massif's square grid (more = sharper creases)
SC_FAR_SLOPE = (1.5, 2.6)   # a flank's slope as a multiple of height / radius (more = steeper, narrower ridges)
SC_FAR_SOFT = 0.004         # share of the height: the creases between planes are rounded over this (0 = knife; small
                            #   = the hard light/shade boundary of the anchor's peaks)
SC_FAR_NOISE = 0.02         # share of the height: slow swells in the planes (0 = dead flat planes)
SC_FAR_CREST_POW = 0.8      # (first pass only, _old_build_massif)
SC_FAR_JAG = (0.10, 0.07)   # (first pass only)
SC_FAR_SUB = (0.22, 0.6, 0.5, 0.85)   # (first pass only)
SC_FAR_CUTS = 22            # (first pass only)
SC_FAR_RES = (120, 240)     # (first pass only)
SC_FAR_BURY = 60.0          # m below z 0 the massif's skirt reaches
SC_FAR_COLOUR = (0.66, 0.60, 0.60)   # their rock (sRGB): pale warm; the sun gives the warm white faces, the sky the cool
SC_FAR_VAR = 0.10           # +- value between the planes' brush patches (painterly breakup, large)
SC_FAR_FORM = 1.0           # 0..1: the faces turned from the light take a cool darker tint in their colour (helps the
                            #   light read through the haze: lit planes warm white, turned planes blue-violet)
SC_FAR_FORM_TINT = (0.30, 0.32, 0.62)   # that tint (multiplier)
SC_FAR_FORM_PULL = 0.15     # 0..1: that term's light is the sun's azimuth pulled this far towards side-on to the gorge
                            #   (0 = the true sun; with the sun behind the camera the massifs are front-lit and flat)
SC_FAR_HAZE_NEAR = 0.28     # x the scene's own haze (HAZE_KEYS), which is saturated at this distance
SC_FAR_HAZE = (2000.0, 4000.0, 0.7)   # + more with distance: (m before it starts, reach m, most): each rank paler
SC_FAR_HAZE_FOOT = (0.35, 320.0)  # + more low down: (amount at z 0, m over which it thins upwards): feet dissolve
SC_FAR_HAZE_VALUE = 0.76    # x the haze's colour on the massifs (less = the far ranks read blue-violet, not white)
# ---- D + C: cloud cards (soft, turned to the camera per shot, lit top and cool belly, no shadows, seen in the water)
SC_CLOUDS = [("bank", -60.0, 1180.0, -20.0, 1500.0, 110.0, 1, 1.0),
             ("bank", -400.0, 2300.0, 230.0, 2800.0, 330.0, 2, 1.0),
             ("bank", 520.0, 2000.0, 160.0, 1600.0, 260.0, 3, 0.95),
             ("bank", -500.0, 4500.0, 300.0, 5200.0, 520.0, 4, 0.9),
             ("wisp", -100.0, 2550.0, 470.0, 1300.0, 90.0, 5, 0.8),
             ("wisp", 450.0, 2150.0, 400.0, 900.0, 80.0, 6, 0.7),
             ("wisp", -700.0, 4600.0, 800.0, 2400.0, 160.0, 7, 0.7),
             ("sky", -760.0, 3700.0, 1180.0, 950.0, 430.0, 11, 1.0),
             ("sky", -170.0, 3700.0, 1330.0, 820.0, 400.0, 12, 1.0),
             ("sky", -400.0, 2680.0, 1050.0, 600.0, 260.0, 13, 1.0),
             ("sky", -712.0, 6180.0, 1890.0, 1600.0, 450.0, 14, 0.95),
             ("sky", 230.0, 4680.0, 1950.0, 1200.0, 480.0, 15, 1.0),
             ("sky", -1250.0, 5200.0, 2250.0, 1400.0, 520.0, 16, 0.95)]
#   (kind, x, y world m, z of its bottom m, width m, height m, seed, opacity): banks wrap the massifs' flanks where they
#   come out above the gorge's far walls (so the peaks rise out of cloud), wisps hang higher up them, sky clouds float
#   above (2026-11-24: placed from the frame report set_shot() prints; the sky clouds are kept small and apart, each
#   inside the window of sky that shallows and dry see above the ranks, so blue sky shows between them -- big cards
#   fill the window with their bellies and read as more sky)
SC_GORGE_MIST = [(305.0, 0.0, 0.0, 70.0, 14.0, 21, 0.85), (405.0, -6.0, 0.0, 74.0, 18.0, 22, 0.9),
                 (480.0, 0.0, 0.0, 85.0, 22.0, 23, 0.9), (545.0, 0.0, 0.0, 80.0, 24.0, 24, 0.85)]
#   low banks inside the gorge at the spurs' and the far walls' feet: (s, u, m above the line's floor, width m, height
#   m, seed, opacity); kept inside the walls (their sides fade)
SC_GORGE_WISPS = [(445.0, -8.0, 46.0, 70.0, 12.0, 31, 0.6), (520.0, 4.0, 38.0, 75.0, 11.0, 32, 0.55)]
#   wisps half way up the far walls (in front of where the gorge bends, so they face the camera like the wall):
#   (s, u, m above the line's floor, width m (keep under the valley's width: the sides fade, they must not cut a
#   wall), height m, seed, opacity)
SC_CLOUD_LIT = 2.2         # the lit top's brightness, x the sky's horizon brightness (more = whiter tops)
SC_CUMULUS_N = (9, 13)      # billows along a sky cloud's base (plus 2-3 on its crown)
SC_CUMULUS_EDGE = 0.07      # card heights: a billow's soft edge (less = cut-out circles)
SC_CUMULUS_RAG = 0.22       # share of a billow's radius its edge wobbles by (0 = perfect circles)
SC_CUMULUS_R = 0.34         # a billow's radius, in card heights (more = fewer, rounder bumps)
SC_CUMULUS_DOME = 0.35
SC_CUMULUS_LIT = 0.5       # where on a billow (-1 shade side .. 1 sun side) the light begins: more = only the sun-side
                            #   caps are lit and the cool shade carries the shape (the sky near the horizon is near white:
                            #   a mostly lit cloud disappears into it)
SC_CUMULUS_SHADE = 1.2    # x SC_CLOUD_SHADE for the sky clouds' shade (less = darker bellies)     # how much higher the middle billows sit (card heights): the cloud's dome
SC_GMIST_TOP = 0.55         # card heights: where the gorge mist's ragged top lies on average
SC_GMIST_VALUE = 1.05       # x the haze's colour: the gorge mist's colour (1 = as bright as the air behind it)
SC_SKYC_BUMPS = (3, 5)      # a sky cloud's bumps (one big, the rest of very different sizes)
SC_SKYC_WARP = 0.22         # card heights: how much the noise bends the bumps into lumps
SC_SKYC_TATTER = 0.7        # strength of the torn streaks trailing off the lower sides
SC_SKYC_EDGE = 0.2          # how far the edge melts into the sky where it is soft (it is hard elsewhere)
SC_SKYC_BRUSH = 0.35        # the brush wobble on the tone blocks' borders
SC_SKYC_BANDS = (0.32, 0.58)   # tone value where shade -> mid and mid -> lit
SC_SKYC_MID = 0.5           # the mid tone, between shade (0) and lit (1)
SC_SKYC_DUSK_T = (0.35, 0.45)  # t over which the clouds take their dusk colours
SC_SKYC_DUSK_SHADE = (0.45, 0.36, 0.62)   # sRGB, the dusk cloud's base (violet)
SC_SKYC_DUSK_LIT = (1.0, 0.72, 0.62)      # sRGB, its lit rim (warm pink-orange)
SC_SKYC_DUSK_K = 0.9        # their brightness (emission x)
SC_GMIST_LIT = 0.6      # x that for the mist inside the gorge (it lies in the walls' shade)
SC_GMIST_OPA = 0.4         # x every in-gorge mist's opacity
SC_CLOUD_SUN = 0.55       # 0..1, how far the lit top takes the sun's colour (0 = white)
SC_CLOUD_SHADE_WARM = 0.2 # 0..1, how far the belly's colour goes from the haze's cool blue to the horizon's colour
SC_CLOUD_SHADE = 0.5    # the belly's brightness, x the haze's cool colour (less = darker bellies)
SC_CLOUD_SOFT = 0.05       # share of the card: the soft edge
SC_CLOUD_BILLOW = 0.24      # share of the card's height: how much the top edge billows
SC_CLOUD_LUMP = 0.3       # 0..1: holes and lumps inside (0 = solid)
SC_CLOUD_DEPTH = 0.55       # share of the cloud's height over which the lit top turns into the cool belly
# ---- A: plants (bushes, small trees, grass), s 150 .. 420
SC_VEG_S = [(140.0, 0.0), (160.0, 1.0), (300.0, 1.0), (322.0, 0.3), (342.0, 0.0)]   # (s, 0..1) density along s
                            #   (the dry shot, s 328 on, sees no green: dead shrubs and dry grass there)
SC_VEG_DRY = [(150.0, 0.0), (260.0, 0.1), (340.0, 0.75)]   # (s, 0..1) how far the plants go olive and dry
SC_VEG_FOOT = 70          # tries along the walls' feet (both sides): each a clump of bushes
SC_VEG_FOOT_SCALE = 1.6     # x SC_VEG_SIZE at the feet (they must read against 120 m walls)
SC_VEG_LEDGE = 900          # tries for shelves on the faces
SC_VEG_LEDGE_NZ = 0.55      # a shelf: ground whose normal points up at least this much
SC_VEG_BAR = 200            # tries for grass patches at the sandbars' edges
SC_VEG_TREE = 0.0          # share of the foot and shelf plants that are small trees
SC_VEG_SIZE = (1.0, 2.6)   # m, a bush's height range (most near the small end; it is ~2.5 x as wide)
SC_TREE_SIZE = (2.2, 3.5)  # m, a small tree's height range
SC_VEG_LIGHT = (0.70, 0.72, 0.26)   # sRGB: the lit yellow-green (on the clumps' tops)
SC_VEG_MID = (0.34, 0.47, 0.17)     # the body green
SC_VEG_DARK = (0.05, 0.19, 0.21)    # the deep blue-green inside and under the clumps
SC_VEG_TOP = 0.9           # 0..1, how much the up-facing tops take the light colour (painted highlights)
SC_VEG_OLIVE = (0.62, 0.58, 0.30)   # the dry end's colour (SC_VEG_DRY)
SC_VEG_TRANS = 0.22         # 0..1, light through the leaves (glow when backlit)
SC_VEG_MASS = 0.92          # (second pass: almost all of it)
SC_VEG_SPRAYS = (5, 10)     # leafy sprays reaching out of a bush's outline
SC_VEG_BANDS = (-0.05, 0.42, 0.04)   # the colour blocks by the mass's normal (z): dark below the first, light above the
                            #   second, mid between; the third = edge softness (small = crisp painted blocks)          # 0..1, how far a bush's shading follows one mass instead of its clumps (0 = balls)
SC_TRUNK = (0.36, 0.30, 0.30)
SC_TUFTS = 260              # grass tufts in patches at the walls' feet (the sandbars' patches: SC_VEG_BAR)
SC_TUFT_H = (0.5, 1.2)      # m
SC_DEAD_H = (0.8, 1.7)      # m, dead shrubs (on the dry bed, with the stone groups)
SC_DRY_PLANTS_END = 420.0   # s: no dead shrubs or dry grass past this (the night's sand, sink)
SC_DEAD_SHARE = 0.25       # 0..1, share of the dry bed's stone groups with a dead shrub (x 1.5: with dry grass)
SC_DEAD_COLOUR = (0.66, 0.56, 0.50)
SC_DRYTUFT_COLOUR = (0.94, 0.74, 0.54)   # dry grass (with the dry bed's stone groups)
# ---- B: stones
SC_STONES_SHALLOWS = (420, 160.0, 305.0)   # (tries, s from, s to): on the sandbars, at their edges, in the shallow water
SC_STONES_DRY = (100, 300.0, 450.0)        # fallen stones and pebbles on the dry bed (most near the walls' feet)
SC_STONE_SIZE = (0.25, 3.0) # m across
SC_STONE_POW = 2.4          # more = more small ones
SC_STONE_FLAT = (0.4, 0.75) # height as a share of the width
SC_STONE_BEVEL = 0.16       # share of the size: the rounding of a stone's edges (big planes, round edges)
SC_STONE_CLUSTER = 0.46     # noise level below which no stones lie (more = fewer, in clearer groups)
SC_STONE_SLAB = 0.35      # share of the stones made of a few big facets (the foreground's are all such)
SC_FG_STONE_SUNK = 0.45     # share of a foreground stone's height under the water where it lies in water
SC_FG_STONE_MOSS = 0.55     # moss on the foreground stones' tops (0..1)
SC_STONE_SINK = 0.25       # share of its height sunk into the ground
SC_STONE_VALUE = 0.14       # +- value from stone to stone
SC_STONE_TINT = (0.62, 0.64, 0.80)   # x the wall's rock colour: stones are darker and cooler than the sand they lie on
SC_STONE_COOL = ((0.50, 0.50, 0.62), 0.4)   # (sRGB grey-violet, 0..1 share) mixed into their colour (the anchor's stones)
SC_STONE_TOP = 0.06        # how much lighter and warmer their tops are
SC_STONE_MOSS = (0.4, 260.0, 340.0)   # moss on the tops: (amount, full before this s, none after this s)
SC_KEEP = 7.0             # m: nothing nearer than this to a camera or to Lulu
SC_KEEP_LINE = 2.2          # m: nothing nearer than this to the sight line from a camera to its Lulu
# ---- B: the foreground that holds each shot's lower edge: (kind, s, u, size m, seed); kinds stone / bush / tuft /
#      dead / dtuft
SC_FG = {"shallows": [("stone", 194.5, 6.4, 2.6, 1), ("tuft", 193.5, 7.2, 1.0, 3),
                      ("bush", 197.5, 9.5, 1.1, 4), ("stone", 194.0, -2.4, 2.6, 5), ("stone", 196.0, -4.8, 1.0, 6),
                      ("tuft", 195.0, -5.6, 1.1, 10), ("tuft", 193.0, -1.0, 0.8, 11),
                      ("tuft", 192.5, -3.6, 0.9, 7), ("tuft", 196.0, -6.0, 1.0, 8)],
         "dry": [("stone", 338.5, -5.0, 2.6, 11), ("stone", 337.0, 5.0, 2.0, 12), ("dead", 340.0, 7.5, 1.5, 13),
                 ("dtuft", 338.0, -2.8, 0.8, 15), ("stone", 339.5, -7.5, 1.0, 16), ("dtuft", 339.0, 3.0, 0.7, 17)]}
# ---- A (ground): painted grass on the floor (floor_material calls floor_grass())
SC_GRASS = 1.0              # 0..1, master (0 = bare sand as before)
SC_GRASS_S = (150.0, 165.0, 268.0, 298.0, 322.0)   # s: comes in from the 1st to the 2nd; green until the 3rd, straw by
                            #   the 4th; gone (sand) by the 5th
SC_GRASS_ABOVE = (0.18, 0.5)   # m above the water where it starts / is full (the sand stays bare at the water's edge)
SC_GRASS_PATCH = 26.0       # m, the patches' size
SC_GRASS_SLOPE = 0.15      # extra coverage on the walls' foot slopes (more = greener feet)
SC_GRASS_CUT = 0.54         # noise level where grass begins (more = less grass, more sand)
SC_GRASS_RAG = (0.3, 1.6) # (amount, m): ragged patch edges
SC_GRASS_TONE_SIZE = 9.0    # m, the size of the tone blocks inside the grass
SC_GRASS_TONES = ((0.16, 0.30, 0.20), (0.40, 0.54, 0.18), (0.70, 0.72, 0.28))   # sRGB: deep blue-green, green,
                            #   yellow-green
SC_GRASS_DRY = (0.72, 0.62, 0.40)   # sRGB, straw
# ---- brush strokes on the massifs, the grass and the sand (brush(); the rock's own are scene_gorge's BRUSH_*)
SC_BRUSH_FAR = (170.0, 45.0, 0.16, 0.6, 0.01)    # massifs: (stroke length m, width m, +- value, warm/cool hue, edge)
SC_BRUSH_GRASS = (4.5, 1.2, 0.18, 0.5, 0.01)     # the grass
SC_BRUSH_SAND = (7.0, 2.2, 0.04, 0.5, 0.012)     # the sand (s 150 .. 420 only)
SC_BRUSH_GROUND_FADE = (50.0, 220.0)             # m from the camera: ground strokes full until, gone by
SC_BRUSH_WIND = 70.0        # deg from +x: the ground strokes' direction
SC_BRUSH_WARM = (1.06, 0.98, 0.90)
SC_BRUSH_COOL = (0.92, 0.94, 1.06)
# ---- generated assets (pass 4, 2026-11-24): per kind, the assets to use (01_source/generated/assets/<id>/<id>_clean.glb,
#      else <id>.glb) with weights. A kind with none on disk falls back to its procedural shape; a missing file is
#      skipped with one printed line -- so a new asset only needs its file put there.
SC_ASSETS = {
    "tuft": [("plant_alpine_grass_tuft", 1.0), ("plant_alpine_broadleaf", 0.2)],
    "drytuft": [("plant_alpine_grass_tuft", 1.0)],
    "bush": [("plant_alpine_shrub", 0.5), ("plant_gorge_shrub_low", 1.5), ("plant_gorge_shrub_round", 1.0)],
    "stone": [("env_alpine_stones", 1.0), ("env_gorge_river_rock", 1.0)],
    "boulder": [("env_alpine_boulder_b", 1.0), ("env_alpine_boulder", 0.0), ("env_gorge_river_rock", 1.2)],
    "fgstone": [("env_gorge_river_rock", 1.0)],      # (the foreground's and the water's stones, when it exists)
    "flower": [("plant_alpine_flower_daisy", 0.0), ("plant_alpine_flower_yellow", 0.0)],   # (pass 5: off -- 5-10 cm
                            #   heads with no stems cannot be seen from either camera)
    "tree": [("plant_gorge_cliff_tree", 1.0)],
    "dead": [("plant_gorge_dead_bush", 1.0)],
    "reeds": [("plant_gorge_reeds", 1.0)],
}
SC_ASSET_KINDS = {
    #  measure: the size given is the asset's height (h) or width (w); target: sRGB colour the asset's own colour is
    #  pulled towards by `pull` (None = the object's colour: the rock's at that s, for stones); tint: x its own colour;
    #  var: +- value from instance to instance; trans: light through (plants); sink: share of its height below ground
    "tuft": dict(measure="h", tint=(1.0, 1.0, 0.9), target=(0.52, 0.62, 0.22), pull=0.5, var=0.15, trans=0.25, sink=0.06),
    "drytuft": dict(measure="h", tint=(1.0, 1.0, 1.0), target=(0.94, 0.74, 0.54), pull=0.8, var=0.12, trans=0.2, sink=0.06),
    "bush": dict(measure="w", tint=(1.0, 1.0, 0.9), target=(0.36, 0.50, 0.17), pull=0.45, var=0.15, trans=0.2, sink=0.08),
    "stone": dict(measure="w", tint=(1.0, 1.0, 1.0), target=None, pull=0.75, var=0.14, trans=0.0, sink=0.2, maxh=0.7),
    "boulder": dict(measure="w", tint=(1.0, 1.0, 1.0), target=None, pull=0.7, var=0.12, trans=0.0, sink=0.25,
                    maxh=0.5),        # (maxh: never taller than this x the size: the tall wedge stood up like a shard)
    "fgstone": dict(measure="w", tint=(1.0, 1.0, 1.0), target=None, pull=0.7, var=0.1, trans=0.0, sink=0.25, maxh=0.6),
    "flower": dict(measure="w", tint=(1.0, 1.0, 1.0), target=(1.0, 1.0, 1.0), pull=0.0, var=0.05, trans=0.3, sink=0.0),
    "tree": dict(measure="h", tint=(1.0, 1.0, 0.9), target=(0.36, 0.50, 0.17), pull=0.35, var=0.12, trans=0.15, sink=0.05),
    "dead": dict(measure="h", tint=(1.0, 1.0, 1.0), target=(0.66, 0.56, 0.50), pull=0.5, var=0.12, trans=0.0, sink=0.05),
    "reeds": dict(measure="h", tint=(1.0, 1.0, 0.9), target=(0.58, 0.62, 0.28), pull=0.4, var=0.12, trans=0.25, sink=0.05),
}
SC_ASSET_PULL = {"env_gorge_river_rock": 0.35, "plant_gorge_shrub_low": 0.15, "plant_gorge_shrub_round": 0.2,
                 "plant_gorge_cliff_tree": 0.15, "plant_gorge_reeds": 0.2, "plant_gorge_dead_bush": 0.3}
#   per asset: how far its own colour is pulled to the kind's target (overrides SC_ASSET_KINDS pull; the gorge's own
#   assets were drawn for this scene and keep most of their colour)
SC_ASSET_NEAR = 45.0        # m: single tufts, tall grass and reeds only this near a ground camera (further they read as
                            #   spikes; the bushes and the painted grass carry the far ground)
SC_DRY_STONE = (300.0, 330.0, 0.74, (1.06, 1.0, 0.9))   # from s a to b the stones take the sand's colour x value (one
                            #   step darker than the sand) x a warm tint, instead of the dark rock's
SC_ASSET_ROCK_LUM = 0.6# a rock asset's own typical brightness (linear): brighter parts of it stay brighter than the
                            #   scene's rock colour, darker ones darker (more = darker rocks overall)
SC_ASSET_MAX_TRIS = 15000 # an asset with more faces is decimated to this (instanced hundreds of times)
SC_BOULDER_FROM = 1.8      # m across: stones this big (and every foreground stone) are boulders
SC_FLOWER_HEAD = 0.22       # m, a flower asset's width (the generated ones are 5-10 cm: too small to read)
SC_REEDS = 0.35             # share of the sandbars' grass patches that are reeds instead (when the reeds asset exists)
SC_VEG_TREE_ASSET = 0.05   # share of the shelf and foot plants that are trees, when the cliff tree asset exists
# ---- A: tall grass and little flowers standing in the grass (few)
SC_TALLGRASS = 70           # tries (s 165 .. 300, on the higher, grassy ground)
SC_FLOWERS = 0            # tries for little flower clumps
SC_FLOWER_COLOURS = [(0.98, 0.95, 0.86), (0.98, 0.90, 0.58)]   # sRGB: warm white, pale yellow
# ---- (pass 6) the night station: its own layers (build_night()); the day's clouds and massifs stay faded out
SC_NIGHT_SHOTS = ("sink",)  # shots that get them (mouth, t 1, stays as it was)
SC_NIGHT_T = (0.66, 0.74)   # t over which they come in
SC_NIGHT_RIDGES = [(60.0, 1900.0, 260.0, 1700.0, 41, 4.0, 0.22), (-350.0, 3100.0, 460.0, 2600.0, 42, -8.0, 0.42),
                   (400.0, 5200.0, 820.0, 3600.0, 43, 6.0, 0.65)]
#   sand ridges beyond the gap: (x, y world m, height m, radius m, seed, crest azimuth deg, how far it is melted into
#   the sky's horizon colour 0..1): each paler and bluer; the last nearly the sky
SC_NRIDGE_SOFT = 0.12       # share of the height: their crests' rounding (sand, not rock)
SC_NRIDGE_SLOPE = 1.0       # x the massifs' flank slopes (less = gentler -- but below 1 a ridge's flanks reach out
                            #   far past its grid and rise over the whole sky: 0.45 hid the moon and the stars)
SC_NRIDGE_COLOUR = (0.34, 0.38, 0.70)   # sRGB, their sand under the moon (the night desert's)
SC_NIGHT_MIST = [(592.0, 0.0, 4.0, 110.0, 16.0, 51, 0.75), (690.0, 0.0, 2.0, 320.0, 22.0, 52, 0.6)]
#   moonlit mist lying on the gap's saddle and just beyond: (s, u, m above the line's floor, width, height, seed, opacity)
SC_NMIST_COLOUR = (0.48, 0.58, 1.0)     # sRGB
SC_NMIST_K = 0.14          # its brightness (emission x)
SC_NIGHT_CLOUDS = [(5.0, 6.0, 5000.0, 30.0, 5.0, 61, 0.85, 0.0, 1.0)]   # (the flat upper one, (-15, 21, 3600, 26, 10, 62, 0.9, 0.8, -1), read as a paper patch: off)
#   (azimuth deg, elevation of its base deg (from the night shot's camera), distance m, width deg, height deg, seed,
#    opacity, then the direction of the moon on the card (x, y): that edge is lit). The moon is at MOON_AZ 8, MOON_EL
#    16.6: the first sits to its lower right, the second above it to the left -- neither covers it
SC_NCLOUD_BODY = (0.12, 0.15, 0.38)     # sRGB, a night cloud's body (deep blue, as the ending's CLOUD_GLOW side)
SC_NCLOUD_RIM = (0.48, 0.58, 0.92)      # sRGB, its moonlit edge
SC_NCLOUD_K = 0.9
SC_MOON_GLOW = (0.6, 7.0, 0.9, (0.62, 0.72, 1.0))   # (opacity, radius deg, brightness, sRGB colour) of the glow round
                            #   the moon (added light); 0 opacity = none
SC_NIGHT_KEY = (-75.0, 24.0, 1.5, (0.72, 0.8, 1.0))  # a weak sun that only the walls receive: (azimuth, elevation,
                            #   strength at full night-in, colour): their lit and shaded planes, a cold rim on edges
SC_NIGHT_STONE = (400.0, 425.0, 0.55, (0.82, 0.86, 1.18), 0.4, 0.4)
#   the stones past s: (from, full by, value x the sand, tint (blue-violet), share of them kept, share of height sunk)
# ---- (pass 7) the night's VOLUME clouds: heaped as the night desert's HEAP band (scene_night_lake.py CLOUD_* / HEAP_*,
#      defaults copied from there); built only when a SC_NIGHT_SHOTS shot is rendered in the run, seen only there
SC_VCLOUD_AMOUNT = 1.0      # 0..1 master: 0 = not built at all; scales every heap's density
SC_VCLOUD_HEAPS = [(-12.0, 6500.0, 1300.0, 5000.0, 1800.0, 1800.0, 1, 0.022),
                   (-24.0, 6000.0, 2300.0, 2400.0, 1300.0, 900.0, 2, 0.022),
                   (16.0, 6400.0, 900.0, 2600.0, 1200.0, 1300.0, 3, 0.022)]
#   one heap each: (azimuth deg from the night shot's camera (0 = +y), distance m, base z m (world), width m (across the
#   view), depth m, height m, seed, density per m). The first sits under the moon (MOON_AZ 8, MOON_EL 16.6): its top
#   reaches about the moon's height so the moon rests half on its edge; the second lies lower in the gap; the third
#   peeks past the right wall. Their bases sit behind the far sand ridges (SC_NIGHT_RIDGES)
SC_VCLOUD_KEY = (-70.0, 40.0, 4.5, (0.75, 0.83, 1.0))   # a sun only the volume clouds receive (azimuth, elevation,
#   strength, colour): seen against the moon they are backlit and read flat; this gives them a lit top-left and a
#   shaded right and underside, as the walls' SC_NIGHT_KEY does. Strength 0 = off
SC_VCLOUD_CLEAR = 1500.0   # m: no heap nearer the camera than this (nothing between the walls or over Lulu's sand)
SC_VCLOUD_NO_CARDS = True   # with volume clouds on, the card clouds (SC_NIGHT_CLOUDS) are not built
SC_VCLOUD_LIT = (0.55, 0.65, 1.0)       # scatter colour (sRGB): the moonlit side (ending CLOUD_LIT)
SC_VCLOUD_GLOW = (0.035, 0.050, 0.14)  # own glow colour per unit density: the shaded sides stay deep blue (CLOUD_GLOW)
SC_VCLOUD_GLOW_K = 0.4     # its strength (CLOUD_GLOW_K)
SC_VCLOUD_DARK = 0.6      # 0..1 absorption besides scattering: darker undersides and cores (CLOUD_DARK)
SC_VCLOUD_ANISO = 0.35      # forward scattering 0..0.9: the edges towards the moon get a silver rim (CLOUD_ANISO)
SC_VCLOUD_INNER = 0.35      # 0..1 lumpy density inside (CLOUD_INNER)
SC_VCLOUD_INNER_SIZE = 45.0 # m, their size (CLOUD_INNER_SIZE)
SC_VCLOUD_WARP = 0.5        # how far the dome cells are bent off their grid, in cells (CLOUD_WARP)
SC_VCLOUD_WARP_SIZE = 0.3   # share of a heap's width: the size of that bending (ending: 600 m over ~2 km heaps)
SC_VCLOUD_PUFF = 0.9       # 0..1: the sides bulge in round lumps (0 = straight columns under the domes; CLOUD_PUFF)
SC_VCLOUD_SIZE = 0.2      # share of a heap's width: its big domes' size (the small ones are 0.38 x; ending HEAP_SIZE)
SC_VCLOUD_ROUND = 0.6       # a dome's height as a share of its radius (1 = half balls; HEAP_ROUND)
SC_VCLOUD_SMALL = 0.5      # weight of the small domes against the big ones (more = more scalloped; HEAP_SMALL)
SC_VCLOUD_MOUND = 0.6      # share of the height in the broad mound under the domes (the rest is the domes; more =
                            #   a broad heap, less = separate towers)
SC_VCLOUD_FOOT = 0.0        # footprint: the mound falls from full at this ellipse measure (0 = the middle) to nothing
                            #   at its rim (1): 0 = a dome-shaped heap, 0.35+ = steep-sided towers
SC_VCLOUD_SOFT = 30.0       # m, the softness of the surface (HEAP_SOFT)
SC_VCLOUD_BASE_SOFT = 60.0  # m over which the flat base fades in from nothing
SC_VCLOUD_STEP_RATE = 4.0   # Cycles volume step rate of these materials (bigger = faster, less memory, coarser)
SC_VCLOUD_SHADOW = False    # do they cast shadows (on each other, on the far ridges)? off = cheaper
# ---- F: the open water (s > SC_WATER_S[0]): a mirror of the sky and the lit walls, sand showing through in the shallows
SC_WATER_S = (150.0, 175.0) # s over which the gorge's old water turns into this
SC_WATER_REFL = (0.30, 1.0) # mirror share looking straight down / at grazing angles
SC_WATER_FRESNEL = 0.55     # how fast it goes from the first to the second (Layer Weight blend: more = sooner)
SC_WATER_ROUGH = 0.03       # mirror roughness (more = softer reflections)
SC_WATER_CLEAR = 1.4        # m of depth at which the water has gone 63 % to its deep colour
SC_WATER_OPAQUE = 0.6       # 0..1, most the deep colour covers
SC_WATER_TINT = (0.95, 0.97, 0.90)   # sRGB, the shallow water's tint over the sand
SC_WATER_DEEP = (0.34, 0.62, 0.62)   # sRGB, the deeper water's own colour (teal, as the anchor's)
# ================================================================

HERE_ = os.path.dirname(os.path.abspath(__file__))
SG = {}                     # scene_gorge's live globals (its time-of-day globals change per shot)
OBJ = {"far": [], "cloud": [], "near": [], "fg": {}}
MESHES = {}
MATS = []
STATE = {"k_night": 1.0}


def look():
    return {k: v for k, v in globals().items() if k.startswith("SC_")}


def setup(globs):
    SG.clear()
    SG.update({"_g": globs})
    for k in look():
        if k in globs:
            globals()[k] = globs[k]


def g(k):
    return SG["_g"][k]


def lin(c):
    return tuple(g("lin")(v) for v in c[:3])


def S(c):
    return g("S")(c)


def prof(keys, s):
    ks = [k[0] for k in keys]
    vs = [k[1] for k in keys]
    return float(np.interp(s, ks, vs))


def link(ob):
    bpy.context.scene.collection.objects.link(ob)
    return ob


def world_su(s, u):
    px, py = g("PATH").point(s)
    tx, ty = g("PATH").tangent(s)
    return float(px - u * ty), float(py + u * tx), float(tx), float(ty)


def floor_z(x, y):
    return float(g("floor_eval")(np.array([x]), np.array([y]))[0][0])


# ================================================================ E: far massifs
def _softmax(vals, tau):
    m = np.max(vals, axis=0)
    return m + tau * np.log(np.sum(np.exp((vals - m) / tau), axis=0))


def _tent(X, Y, p0, p1, h0, h1, sl, sr):
    """A ridge segment p0 (height h0) -> p1 (h1): flanks falling at sl / sr (m per m) on its left / right, cone ends.
    The union (max) of many of these is a mountain of planes meeting at sharp ridges and gullies."""
    dx, dy = p1[0] - p0[0], p1[1] - p0[1]
    L2 = max(dx * dx + dy * dy, 1e-6)
    qx, qy = X - p0[0], Y - p0[1]
    t = np.clip((qx * dx + qy * dy) / L2, 0.0, 1.0)
    ex, ey = qx - t * dx, qy - t * dy
    dist = np.hypot(ex, ey)
    left = (dx * qy - dy * qx) > 0
    return h0 + t * (h1 - h0) - np.where(left, sl, sr) * dist


def ridge_graph(rnd, H, R, kind, az):
    """The mountain's skeleton: [(p0, p1, h0, h1, slope left, slope right)]. 'peak': a main crest across the view with a
    main summit, shoulders, a notch and a sub-summit (all uneven), and spurs running down from it on both faces, the
    gullies between them; 'range': a long serrated crest with a few short spurs (the paler ranks behind)."""
    a = math.radians(az if az is not None else rnd.uniform(-35, 35))
    ca, sa = math.cos(a), math.sin(a)
    nx_, ny_ = -sa, ca                                         # the crest's left normal (towards +y when az ~ 0)
    n = rnd.randint(6, 8) if kind == "peak" else rnd.randint(9, 13)
    L = R * (0.75 if kind == "peak" else 1.05)
    ts = sorted(rnd.uniform(-1, 1) for _ in range(n - 2))
    ts = [-1.0] + ts + [1.0]
    if kind == "peak":
        top = rnd.randint(1, n - 2)
        hs = []
        for k, tt in enumerate(ts):
            d = abs(k - top)
            hs.append(H * (1.0 if d == 0 else max(0.3, rnd.uniform(0.62, 0.9) - 0.1 * (d - 1))))
        notch = rnd.choice([k for k in range(1, n - 1) if abs(k - top) >= 2] or [n - 2])
        hs[notch] *= rnd.uniform(0.7, 0.82)                    # a notch in the skyline
        hs[0] *= 0.55
        hs[-1] *= 0.5
    else:
        hs = [H * rnd.uniform(0.55, 1.0) for _ in ts]
        hs[0] *= 0.6
        hs[-1] *= 0.6
    pts = [(tt * L * ca + rnd.uniform(-0.08, 0.08) * L * nx_, tt * L * sa + rnd.uniform(-0.08, 0.08) * L * ny_)
           for tt in ts]
    s0, s1 = SC_FAR_SLOPE
    segs = []
    for k in range(n - 1):
        segs.append((pts[k], pts[k + 1], hs[k], hs[k + 1], H / R * rnd.uniform(s0, s1), H / R * rnd.uniform(s0, s1)))
    # spurs: from the crest's points down both faces (more on the face towards the cameras, -y), a knee half way
    for k in range(1, n - 1):
        for face in (-1, 1):
            cnt = rnd.randint(1, 2) if face < 0 else rnd.randint(0, 1)
            if kind == "range":
                cnt = rnd.randint(0, 1)
            for _ in range(cnt):
                ang = math.atan2(face * ny_, face * nx_) + rnd.uniform(-0.6, 0.6)
                Ls = R * rnd.uniform(0.35, 0.7) * hs[k] / H
                kx, ky = pts[k][0] + 0.45 * Ls * math.cos(ang), pts[k][1] + 0.45 * Ls * math.sin(ang)
                ang2 = ang + rnd.uniform(-0.4, 0.4)
                ex_, ey_ = kx + 0.55 * Ls * math.cos(ang2), ky + 0.55 * Ls * math.sin(ang2)
                hk = hs[k] * rnd.uniform(0.6, 0.75)
                sp = H / R * rnd.uniform(s0 * 1.1, s1 * 1.1)
                segs.append((pts[k], (kx, ky), hs[k], hk, sp, sp * rnd.uniform(0.8, 1.25)))
                segs.append(((kx, ky), (ex_, ey_), hk, hk * rnd.uniform(0.25, 0.45), sp, sp * rnd.uniform(0.8, 1.25)))
    return segs


def build_massif(i, spec, lst="far"):
    x0, y0, H, R, kind, seed = spec[:6]
    az = spec[6] if len(spec) > 6 else None
    shots = tuple(spec[7]) if len(spec) > 7 else ()
    rnd = random.Random(seed * 101 + 7)
    ng = SC_FAR_GRID
    ext = R * 1.3
    xs = np.linspace(-ext, ext, ng)
    X, Y = np.meshgrid(xs, xs)
    tau = max((SC_NRIDGE_SOFT if kind == "dune" else SC_FAR_SOFT) * H, 0.5)
    segs = ridge_graph(rnd, H, R, kind, az)
    if kind == "dune":                                     # (sand ridges: gentle flanks, rounded crests)
        segs = [(a, b, h0, h1, sl * SC_NRIDGE_SLOPE, sr * SC_NRIDGE_SLOPE) for (a, b, h0, h1, sl, sr) in segs]
    z = _softmax(np.array([_tent(X, Y, *sg) for sg in segs]), tau)
    if SC_FAR_NOISE > 0:
        nz = g("fbm2")((X + x0) / (R * 0.18), (Y + y0) / (R * 0.18), 50 + seed)
        z = z + (nz - 0.5) * 2.0 * SC_FAR_NOISE * H * np.clip(z / H, 0.0, 1.0)
    z = _softmax(np.array([z, np.full_like(z, -SC_FAR_BURY)]), 8.0)
    V = np.stack([X.ravel() + x0, Y.ravel() + y0, z.ravel()], 1)
    me = g("grid_mesh")(f"sc_massif_{i}", V, ng, ng)
    me.update()
    pn = np.empty(len(me.polygons) * 3)
    me.polygons.foreach_get("normal", pn)
    if pn.reshape(-1, 3)[:, 2].mean() < 0:
        me.flip_normals()
    ob = link(bpy.data.objects.new(f"sc_massif_{i}", me))
    ob.visible_shadow = True
    ob["shots"] = ",".join(shots)
    j = int(np.argmax(V[:, 2]))
    ob["top"] = (float(V[j, 0]), float(V[j, 1]), float(V[j, 2]))
    OBJ.setdefault(lst, []).append(ob)
    return ob


def _old_build_massif(i, spec):
    """(2026-11-24 first pass, kept for reference: crest spines + planar cuts on a polar grid; not called)"""
    x0, y0, H, R, nsum, seed = spec
    rnd = random.Random(seed * 101 + 7)
    nr, na = SC_FAR_RES
    rr = R * 1.3 * np.linspace(0.0, 1.0, nr) ** 1.25
    aa = np.linspace(0.0, math.tau, na, endpoint=False)
    RR, AA = np.meshgrid(rr, aa, indexing="ij")
    X, Y = RR * np.cos(AA), RR * np.sin(AA)
    tau = max(SC_FAR_SOFT * H, 1.0)
    # crest ridges (2026-11-24, replaces the cones): each a spine with a jagged crest of a few pointed summits; the
    #   flanks fall away in planes, steeper on one side than the other
    a_main = rnd.uniform(0, math.tau)
    d0, d1, h0, h1 = SC_FAR_SUB
    spines = [(0.0, 0.0, a_main, H, R * 0.75)]
    for k in range(max(0, nsum - 1)):
        a = a_main + rnd.choice((-1, 1)) * rnd.uniform(0.5, 1.4) + (math.pi if k % 2 else 0.0)
        d = R * rnd.uniform(d0, d1)
        spines.append((d * math.cos(a), d * math.sin(a), a + rnd.uniform(-0.7, 0.7), H * rnd.uniform(h0, h1),
                       R * rnd.uniform(0.3, 0.55)))
    hs = []
    for (sx, sy, a, h, L) in spines:
        ca, sa = math.cos(a), math.sin(a)
        t = (X - sx) * ca + (Y - sy) * sa                    # along the spine
        q = -(X - sx) * sa + (Y - sy) * ca                   # across it
        sd_ = rnd.randrange(1000)
        q = q + SC_FAR_JAG[0] * L * (g("vnoise1")(t / (L * 0.35), sd_) - 0.5) * 2.0     # the spine wanders
        crest = np.zeros_like(t)
        for p in range(rnd.randint(2, 4)):                   # pointed summits along the crest
            pc = rnd.uniform(-0.6, 0.6) * L
            ph = h * (1.0 if p == 0 else rnd.uniform(0.6, 0.92))
            pw = L * rnd.uniform(0.5, 0.95)
            crest = np.maximum(crest, ph * np.clip(1.0 - np.abs(t - pc) / pw, 0.0, 1.0) ** SC_FAR_CREST_POW)
        crest = crest * (1.0 + SC_FAR_JAG[1] * (g("vnoise1")(t / (L * 0.09), sd_ + 7) - 0.5) * 2.0)   # a jagged crest
        sl1 = H / R * rnd.uniform(*SC_FAR_SLOPE)
        sl2 = H / R * rnd.uniform(*SC_FAR_SLOPE)
        side = np.where(q > 0, sl1 * q, -sl2 * q)
        hs.append(crest - side)
    z = _softmax(np.array(hs), tau)
    ktop = int(np.argmax(z))
    ztop = float(z.ravel()[ktop])
    xt, yt = float(X.ravel()[ktop]), float(Y.ravel()[ktop])
    # planar cuts: big flat facets chipped into the flanks (the anchor's "一块块的面"); never through the summit
    for c in range(SC_FAR_CUTS):
        a = rnd.uniform(0, math.tau)
        d = R * rnd.uniform(0.1, 0.65)
        px, py = d * math.cos(a), d * math.sin(a)
        k = int(np.argmin((X - px) ** 2 + (Y - py) ** 2))
        hz = float(z.ravel()[k]) - H * rnd.uniform(0.0, 0.08)
        if hz < 0.05 * H:
            continue
        ao = a + rnd.uniform(-0.9, 0.9)                     # the facet faces roughly outwards
        sl = H / R * rnd.uniform(*SC_FAR_SLOPE) * rnd.uniform(0.7, 1.1)
        if hz - sl * ((xt - px) * math.cos(ao) + (yt - py) * math.sin(ao)) < ztop * 1.02:
            continue
        plane = hz - sl * ((X - px) * math.cos(ao) + (Y - py) * math.sin(ao))
        z = -_softmax(np.array([-z, -plane]), tau * 0.6)   # (smooth minimum)
    if SC_FAR_NOISE > 0:
        nz = g("fbm2")((X + x0) / (R * 0.3), (Y + y0) / (R * 0.3), 50 + seed)
        z = z + (nz - 0.5) * 2.0 * SC_FAR_NOISE * H * np.clip(z / H, 0.0, 1.0)
    z = _softmax(np.array([z, np.full_like(z, -SC_FAR_BURY)]), 8.0)
    V = np.stack([X.ravel() + x0, Y.ravel() + y0, z.ravel()], 1)
    faces = []
    for r in range(nr - 1):
        for a in range(na):
            b = (a + 1) % na
            faces.append((r * na + a, r * na + b, (r + 1) * na + b, (r + 1) * na + a))
    me = bpy.data.meshes.new(f"sc_massif_{i}")
    me.from_pydata(V.tolist(), [], faces)
    me.update()
    me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    pn = np.empty(len(me.polygons) * 3)
    me.polygons.foreach_get("normal", pn)
    if pn.reshape(-1, 3)[:, 2].mean() < 0:
        me.flip_normals()
    ob = link(bpy.data.objects.new(f"sc_massif_{i}", me))
    ob.visible_shadow = True
    j = int(np.argmax(V[:, 2]))
    ob["top"] = (float(V[j, 0]), float(V[j, 1]), float(V[j, 2]))
    OBJ["far"].append(ob)
    return ob


# ================================================================ cloud cards
def _card_mesh():
    if "card" in MESHES:
        return MESHES["card"]
    me = bpy.data.meshes.new("sc_card")
    nx, nz = 24, 8
    V, F = [], []
    for j in range(nz + 1):
        for i in range(nx + 1):
            V.append((-1.0 + 2.0 * i / nx, 0.0, j / nz))
    for j in range(nz):
        for i in range(nx):
            a = j * (nx + 1) + i
            F.append((a, a + 1, a + nx + 2, a + nx + 1))
    me.from_pydata(V, [], F)
    me.update()
    MESHES["card"] = me
    return me


def add_card(name, kind, x, y, z0, w, h, seed, opa, lst="cloud"):
    ob = link(bpy.data.objects.new(name, _card_mesh()))
    ob.location = (x, y, z0)
    ob.scale = (w * 0.5, 1.0, h)
    ob["kind"] = kind
    ob["seed"] = float(seed)
    ob["opa"] = float(opa)
    ob["aspect"] = float(w / max(h, 1e-3))
    ob.visible_shadow = False
    ob.visible_diffuse = False
    ob.visible_transmission = False
    ob.visible_volume_scatter = False
    OBJ.setdefault(lst, []).append(ob)
    return ob


# ================================================================ (pass 7) the night's volume clouds (SC_VCLOUD_*)
def report_memory():
    """Print this Blender process's peak memory (Windows; Cycles prints no Peak line in background renders)."""
    try:
        import ctypes
        import ctypes.wintypes as wt

        class PMC(ctypes.Structure):
            _fields_ = [("cb", wt.DWORD), ("PageFaultCount", wt.DWORD), ("PeakWorkingSetSize", ctypes.c_size_t),
                        ("WorkingSetSize", ctypes.c_size_t), ("QuotaPeakPagedPoolUsage", ctypes.c_size_t),
                        ("QuotaPagedPoolUsage", ctypes.c_size_t), ("QuotaPeakNonPagedPoolUsage", ctypes.c_size_t),
                        ("QuotaNonPagedPoolUsage", ctypes.c_size_t), ("PagefileUsage", ctypes.c_size_t),
                        ("PeakPagefileUsage", ctypes.c_size_t)]
        c = PMC()
        c.cb = ctypes.sizeof(PMC)
        k32 = ctypes.windll.kernel32
        k32.GetCurrentProcess.restype = ctypes.c_void_p
        k32.K32GetProcessMemoryInfo.argtypes = [ctypes.c_void_p, ctypes.POINTER(PMC), wt.DWORD]
        ok = k32.K32GetProcessMemoryInfo(k32.GetCurrentProcess(), ctypes.byref(c), c.cb)
        if not ok:
            raise OSError("K32GetProcessMemoryInfo failed")
        print(f"[scenery] memory: peak working set {c.PeakWorkingSetSize / 2**30:.2f} GB, "
              f"now {c.WorkingSetSize / 2**30:.2f} GB, peak committed {c.PeakPagefileUsage / 2**30:.2f} GB")
    except Exception as ex:
        print("[scenery] memory: not read --", ex)


def vclouds_wanted():
    """Only when a night shot is rendered in this run (they cost memory and time; the other shots never see them)."""
    if SC_VCLOUD_AMOUNT <= 0 or not SC_VCLOUD_HEAPS:
        return False
    try:
        shots = [s.strip() for s in g("args").shots.split(",") if s.strip()]
    except Exception:
        shots = list(SC_NIGHT_SHOTS)
    return any(s in SC_NIGHT_SHOTS for s in shots)


def build_vclouds(cx, cy, cz):
    """Heaped volume clouds beyond the gap, as the night desert's HEAP band (Tools/blender/ending/scene_night_lake.py
    cloud_material, read only): per heap a box just round it, in metres from its own base centre; inside, a height field
    -- a broad mound with round domes on Voronoi cells of two sizes, bent by noise (WARP) -- full below it, its surface
    pushed in and out in 3D (PUFF: the sides bulge in round lumps), lumpy inside (INNER), a flat base. Lit by the scene's
    own moon (the moonlit side bright, the rest deep blue by its glow)."""
    t0 = time.time()
    md = g("sky_dir")(g("MOON_AZ"), g("MOON_EL"))
    for i, (az, dist, zb, W, D, H, seed, dens) in enumerate(SC_VCLOUD_HEAPS):
        if dist < SC_VCLOUD_CLEAR:
            print(f"[scenery] volume cloud {i}: {dist:.0f} m is nearer than SC_VCLOUD_CLEAR -- skipped")
            continue
        a = math.radians(az)
        x, y = cx + dist * math.sin(a), cy + dist * math.cos(a)
        pad = SC_VCLOUD_PUFF * SC_VCLOUD_SIZE * W * 0.12 + 10.0
        me = bpy.data.meshes.new(f"sc_vcloud_{i}")
        bm = bmesh.new()
        bmesh.ops.create_cube(bm, size=1.0)
        for v in bm.verts:                               # (a box W x D x H(+pad) in metres, base at z 0, centred)
            v.co.x = v.co.x * (W + 2 * pad)
            v.co.y = v.co.y * (D + 2 * pad)
            v.co.z = (v.co.z + 0.5) * (H * 1.1 + pad)
        bm.to_mesh(me)
        bm.free()
        ob = link(bpy.data.objects.new(f"sc_vcloud_{i}", me))
        ob.location = (x, y, zb)
        ob.rotation_euler = (0.0, 0.0, -a)               # (its width across the line of sight)
        ob["W"], ob["D"], ob["H"], ob["seed"], ob["dens"] = float(W), float(D), float(H), float(seed), float(dens)
        ob.visible_shadow = SC_VCLOUD_SHADOW
        OBJ.setdefault("vcloud", []).append(ob)
        elt = math.degrees(math.atan2(zb + H - cz, dist))
        print(f"[scenery] volume cloud {i}: az {az:.0f}, {dist:.0f} m, base z {zb:.0f}, top at {elt:.1f} deg "
              f"(moon at {g('MOON_AZ'):.1f}, {g('MOON_EL'):.1f})")
    print(f"[scenery] volume clouds: {len(OBJ.get('vcloud', []))} heaps in {time.time() - t0:.1f} s")


def vcloud_material(ob, k):
    """The heap's volume (see build_vclouds). k: the night fade-in."""
    m, n = g("new_material")("sc_mat_" + ob.name)
    MATS.append(m)
    for nm_, val in (("volume_step_rate", SC_VCLOUD_STEP_RATE), ("volume_sampling", "DISTANCE")):
        try:
            setattr(m.cycles, nm_, val)
        except Exception as ex:
            print(f"[scenery] volume cloud material: {nm_} not set ({ex})")
    out = n.new("ShaderNodeOutputMaterial")
    tc = n.new("ShaderNodeTexCoord")
    pos = tc.outputs["Object"]                           # (metres: the box is built in metres, unscaled)
    p = n.sep(pos)
    px, py, pz = p["X"], p["Y"], p["Z"]
    W, D, H, seed, dens0 = ob["W"], ob["D"], ob["H"], ob["seed"], ob["dens"]
    S_ = SC_VCLOUD_SIZE * W                               # the big domes' size
    xy = n.new("ShaderNodeCombineXYZ")
    n.link(px, xy.inputs[0])
    n.link(py, xy.inputs[1])
    xy = xy.outputs[0]
    wn = n.new("ShaderNodeTexNoise")
    wn.inputs["Scale"].default_value = 1.0 / max(SC_VCLOUD_WARP_SIZE * W, 1.0)
    wn.inputs["Detail"].default_value = 1.0
    n.link(xy, wn.inputs["Vector"])
    wv = n.new("ShaderNodeVectorMath", operation="SUBTRACT")
    n.link(wn.outputs["Color"], wv.inputs[0])
    wv.inputs[1].default_value = (0.5, 0.5, 0.5)

    def domes(size, sd):
        off = n.new("ShaderNodeVectorMath", operation="MULTIPLY_ADD")
        n.link(wv.outputs[0], off.inputs[0])
        off.inputs[1].default_value = (SC_VCLOUD_WARP * size,) * 3
        n.link(xy, off.inputs[2])
        sh = n.new("ShaderNodeVectorMath", operation="ADD")
        n.link(off.outputs[0], sh.inputs[0])
        sh.inputs[1].default_value = (sd * 137.0, sd * 71.0, 0.0)
        vo = n.new("ShaderNodeTexVoronoi", feature="F1", voronoi_dimensions="2D")
        vo.inputs["Scale"].default_value = 1.0 / size
        vo.inputs["Randomness"].default_value = 0.85
        n.link(sh.outputs[0], vo.inputs["Vector"])
        d = n.math("DIVIDE", vo.outputs["Distance"], 0.62)
        return n.math("SQRT", n.math("MAXIMUM", n.math("SUBTRACT", 1.0, n.math("MULTIPLY", d, d)), 0.0))
    # the footprint: an ellipse W x D, its edge ragged by a slow noise (no box corners, no wall of cloud)
    ex_ = n.math("DIVIDE", px, W * 0.5)
    ey_ = n.math("DIVIDE", py, D * 0.5)
    rr = n.math("ADD", n.math("MULTIPLY", ex_, ex_), n.math("MULTIPLY", ey_, ey_))
    rr = n.math("ADD", rr, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(xy, 1.0 / max(W * 0.3, 1.0), 1.0), 0.5), 0.6))
    env = n.ramp(rr, 1.0, SC_VCLOUD_FOOT)
    # a mound (SC_VCLOUD_MOUND x H, high in the middle) with round domes on it, all within H
    r1 = 0.62 * S_ * SC_VCLOUD_ROUND * (1.0 - SC_VCLOUD_SMALL)
    r2 = 0.62 * S_ * 0.38 * SC_VCLOUD_ROUND * (1.0 + SC_VCLOUD_SMALL)
    kb = (1.0 - SC_VCLOUD_MOUND) * H / max(r1 + r2, 1.0)
    bumps = n.math("ADD", n.math("MULTIPLY", domes(S_, seed), r1 * kb),
                   n.math("MULTIPLY", domes(S_ * 0.38, seed + 1.0), r2 * kb))
    top = n.math("MULTIPLY", n.math("ADD", n.math("MULTIPLY", env, SC_VCLOUD_MOUND * H), bumps), env)
    d = n.math("SUBTRACT", top, pz)
    if SC_VCLOUD_PUFF > 0:                               # (the sides bulge in round lumps)
        pn = n.noise(pos, 1.0 / max(S_ * 0.2, 1.0), 2.0)
        d = n.math("ADD", d, n.math("MULTIPLY", n.math("SUBTRACT", pn, 0.5), 2.0 * SC_VCLOUD_PUFF * S_ * 0.12))
    cv = n.ramp(d, 0.0, max(SC_VCLOUD_SOFT, 0.01))
    cv = n.math("MULTIPLY", cv, n.ramp(pz, 0.0, SC_VCLOUD_BASE_SOFT))   # the flat base
    inner = n.ramp(n.noise(pos, 1.0 / SC_VCLOUD_INNER_SIZE, 2.0), 0.3, 0.7, 1.0 - SC_VCLOUD_INNER, 1.0 + SC_VCLOUD_INNER)
    dens = n.math("MULTIPLY", n.math("MULTIPLY", cv, inner), dens0 * SC_VCLOUD_AMOUNT * k)
    vs = n.new("ShaderNodeVolumePrincipled")
    vs.inputs["Color"].default_value = S(SC_VCLOUD_LIT)
    vs.inputs["Absorption Color"].default_value = (0.0, 0.0, 0.0, 1.0)
    vs.inputs["Anisotropy"].default_value = SC_VCLOUD_ANISO
    vs.inputs["Emission Strength"].default_value = 0.0
    n.link(dens, vs.inputs["Density"])
    sh = vs.outputs[0]
    if SC_VCLOUD_DARK > 0:
        ab = n.new("ShaderNodeVolumeAbsorption")
        ab.inputs["Color"].default_value = (0.0, 0.0, 0.0, 1.0)
        n.link(n.math("MULTIPLY", dens, SC_VCLOUD_DARK), ab.inputs["Density"])
        a1 = n.new("ShaderNodeAddShader")
        n.t.links.new(sh, a1.inputs[0])
        n.t.links.new(ab.outputs[0], a1.inputs[1])
        sh = a1.outputs[0]
    if SC_VCLOUD_GLOW_K > 0:
        a2 = n.new("ShaderNodeAddShader")
        n.t.links.new(sh, a2.inputs[0])
        n.t.links.new(n.emit(S(SC_VCLOUD_GLOW), n.math("MULTIPLY", dens, SC_VCLOUD_GLOW_K)), a2.inputs[1])
        sh = a2.outputs[0]
    n.t.links.new(sh, out.inputs["Volume"])
    return m


def build_night():
    """(pass 6) The night station's own layers (SC_NIGHT_*; seen only in SC_NIGHT_SHOTS, faded in over SC_NIGHT_T):
    paler and paler dune ridges beyond the gap, a moonlit mist on the gap's saddle, one or two night clouds near the moon
    lit along their moon side, a faint glow round the moon, and a weak cool light that only the walls see (their lit
    and shaded planes, a cold rim on the edges)."""
    for i, spec in enumerate(SC_NIGHT_RIDGES):
        x, y, H, R, seed, az, fade = spec
        ob = build_massif(100 + i, (x, y, H, R, "dune", seed, az, ()), lst="nfar")
        ob["fade"] = float(fade)
        ob.visible_shadow = False                          # (they must never shade the gorge from the moon)
    for i, (s, u, dz, w, h, seed, opa) in enumerate(SC_NIGHT_MIST):
        x, y, _, _ = world_su(s, u)
        add_card(f"sc_nmist_{i}", "nbank", x, y, float(g("BASE")(s)) + dz, w, h, seed, opa, lst="night")
    sh = g("SHOTS")[SC_NIGHT_SHOTS[0]] if SC_NIGHT_SHOTS else None
    if sh is not None:
        cx, cy, _, _ = world_su(sh["cam"][0], sh["cam"][1])
        cz = g("shot_cam_z")(SC_NIGHT_SHOTS[0])
        vol = vclouds_wanted()
        for i, (az, el, dist, wd, hd, seed, opa, rx, ry) in enumerate(SC_NIGHT_CLOUDS):
            if vol and SC_VCLOUD_NO_CARDS:
                break                                      # (pass 7: the volume clouds replace the card clouds)
            a, e = math.radians(az), math.radians(el)
            x, y = cx + dist * math.sin(a) * math.cos(e), cy + dist * math.cos(a) * math.cos(e)
            w = 2.0 * dist * math.tan(math.radians(wd) * 0.5)
            h = dist * math.tan(math.radians(hd))
            ob = add_card(f"sc_ncloud_{i}", "night", x, y, cz + dist * math.tan(e), w, h, seed, opa, lst="night")
            ob["rim"] = (float(rx), float(ry))
        op, rad, _, _ = SC_MOON_GLOW
        if op > 0:
            d = 6000.0
            md = g("sky_dir")(g("MOON_AZ"), g("MOON_EL"))
            w = 2.0 * d * math.tan(math.radians(rad))
            add_card("sc_nhalo", "halo", cx + md.x * d, cy + md.y * d, cz + md.z * d - w * 0.5, w, w, 1, op, lst="night")
        if vol:
            build_vclouds(cx, cy, cz)
    # the walls' own weak moon key (light linking: nothing else receives it)
    li = bpy.data.lights.new("sc_night_key", "SUN")
    li.energy = 0.0
    li.angle = math.radians(3.0)
    ob = link(bpy.data.objects.new("sc_night_key", li))
    az, el, _, colour = SC_NIGHT_KEY
    li.color = colour
    ob.rotation_euler = g("sky_dir")(az, el).to_track_quat("Z", "Y").to_euler()
    try:
        coll = bpy.data.collections.new("sc_night_key_receivers")
        for w_ in g("WALL_OBS"):
            coll.objects.link(w_)
        ob.light_linking.receiver_collection = coll
        if hasattr(ob, "visible_glossy"):
            ob.visible_glossy = False
    except Exception as ex:
        print("[scenery] night key: light linking not set --", ex)
    OBJ["nkey"] = [ob]
    # the volume clouds' own key (light linking: only they receive it)
    if OBJ.get("vcloud") and SC_VCLOUD_KEY[2] > 0:
        li = bpy.data.lights.new("sc_vcloud_key", "SUN")
        li.energy = 0.0
        li.angle = math.radians(3.0)
        li.color = SC_VCLOUD_KEY[3]
        ob = link(bpy.data.objects.new("sc_vcloud_key", li))
        ob.rotation_euler = g("sky_dir")(SC_VCLOUD_KEY[0], SC_VCLOUD_KEY[1]).to_track_quat("Z", "Y").to_euler()
        try:
            coll = bpy.data.collections.new("sc_vcloud_key_receivers")
            for c_ in OBJ["vcloud"]:
                coll.objects.link(c_)
            ob.light_linking.receiver_collection = coll
        except Exception as ex:
            print("[scenery] cloud key: light linking not set --", ex)
        OBJ["vkey"] = [ob]


def build_clouds():
    for i, (kind, x, y, z0, w, h, seed, opa) in enumerate(SC_CLOUDS):
        add_card(f"sc_cloud_{i}", kind, x, y, z0, w, h, seed, opa)
    for i, (s, u, dz, w, h, seed, opa) in enumerate(SC_GORGE_MIST):
        x, y, _, _ = world_su(s, u)
        add_card(f"sc_gmist_{i}", "gbank", x, y, float(g("BASE")(s)) + dz, w, h, seed, opa)
    for i, (s, u, dz, w, h, seed, opa) in enumerate(SC_GORGE_WISPS):
        x, y, _, _ = world_su(s, u)
        add_card(f"sc_gwisp_{i}", "wisp", x, y, float(g("BASE")(s)) + dz, w, h, seed, opa)


def cloud_material(ob, tm, k_night):
    """A soft cloud on the card: alpha from a billowing top edge, a soft foot and sides, lumps inside; its colour from a
    lit, sun-tinted top to a cool belly (the haze's colour); emission seen by camera and glossy rays only."""
    m, n = g("new_material")("sc_mat_" + ob.name)
    MATS.append(m)
    out = n.new("ShaderNodeOutputMaterial")
    tc = n.new("ShaderNodeTexCoord")
    p = n.sep(tc.outputs["Object"])
    u, v = p["X"], p["Z"]
    kind = ob["kind"]
    asp = float(ob["aspect"])
    seed = float(ob["seed"]) * 7.31
    rnd = random.Random(int(ob["seed"]) * 13 + 5)

    def comb(a, b, c):
        cc = n.new("ShaderNodeCombineXYZ")
        n.link(a, cc.inputs[0])
        n.link(b, cc.inputs[1])
        n.link(c, cc.inputs[2])
        return cc.outputs[0]
    ua = n.math("MULTIPLY", u, asp * 0.5)                      # u in units of the card's height
    au = n.math("ABSOLUTE", u)
    soft = SC_CLOUD_SOFT
    if kind == "wisp":
        c = n.math("ADD", 0.5, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(comb(n.math("MULTIPLY", ua, 0.15), seed, 0.0), 1.0, 1.0), 0.5), 0.5))
        th = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.math("POWER", au, 2.0)), 0.32)
        dv = n.math("DIVIDE", n.math("SUBTRACT", v, c), n.math("MAXIMUM", th, 0.01))
        dens = n.math("EXPONENT", n.math("MULTIPLY", n.math("MULTIPLY", dv, dv), -1.0))
        br = n.ramp(n.noise(comb(n.math("MULTIPLY", ua, 0.5), n.math("MULTIPLY", v, 3.0), seed), 1.0, 3.0), 0.3, 0.65)
        dens = n.math("MULTIPLY", dens, n.math("ADD", 0.35, n.math("MULTIPLY", br, 0.65)))
        dens = n.math("MULTIPLY", dens, n.ramp(au, 1.0, 0.6))
        lit = n.ramp(v, c, n.math("ADD", c, 0.4))
        lit = n.math("ADD", 0.45, n.math("MULTIPLY", lit, 0.55))
    elif kind == "halo":
        # (pass 6) a faint glow round the moon: radial, added on top (see the end of this function)
        rr = n.math("SQRT", n.math("ADD", n.math("MULTIPLY", u, u), n.math("MULTIPLY", n.math("SUBTRACT", n.math("MULTIPLY", v, 2.0), 1.0),
                                                                             n.math("SUBTRACT", n.math("MULTIPLY", v, 2.0), 1.0))))
        dens = n.math("EXPONENT", n.math("MULTIPLY", n.math("MULTIPLY", rr, rr), -4.0))
        lit = 0.0
    elif kind in ("sky", "night"):
        # a painted cloud (third pass, 2026-11-24; replaces the billow discs, which read as cotton balls): ONE irregular
        #   mass -- a few bumps of very different sizes, warped by layered noise, tatters trailing off its lower sides --
        #   with an edge that is hard in places and melts into the sky in others; inside, three tone blocks (lit top, mid,
        #   cool base) whose borders are ragged like brush strokes. Each cloud its own shape (seeded).
        def nz(sx, sy, off, det=2.0):
            return n.noise(comb(n.math("MULTIPLY", ua, sx), n.math("MULTIPLY", v, sy), seed + off), 1.0, det)
        hw = asp * 0.5 * rnd.uniform(0.62, 0.82)               # half width of the mass, card heights
        vb = rnd.uniform(0.08, 0.14)
        # domain warp: the bumps' circles bend into irregular lumps
        wx = n.math("ADD", ua, n.math("MULTIPLY", n.math("SUBTRACT", nz(1.6, 1.6, 11.0), 0.5), SC_SKYC_WARP))
        wy = n.math("ADD", v, n.math("MULTIPLY", n.math("SUBTRACT", nz(1.6, 1.6, 23.0), 0.5), SC_SKYC_WARP * 0.7))
        f = None
        nb = rnd.randint(*SC_SKYC_BUMPS)
        for j in range(nb):
            if j == 0:
                bx, br = rnd.uniform(-0.15, 0.15) * hw, rnd.uniform(0.38, 0.48)
            else:
                bx = rnd.uniform(-0.85, 0.85) * hw
                br = rnd.uniform(0.1, 0.34) * (1.0 - 0.5 * abs(bx) / hw)
            by = vb + br * rnd.uniform(0.35, 0.8)
            dx_ = n.math("SUBTRACT", wx, bx)
            dy_ = n.math("MULTIPLY", n.math("SUBTRACT", wy, by), 1.25)
            d_ = n.math("SQRT", n.math("ADD", n.math("MULTIPLY", dx_, dx_), n.math("MULTIPLY", dy_, dy_)))
            fj = n.math("SUBTRACT", 1.0, n.math("DIVIDE", d_, br))
            f = fj if f is None else n.math("MAXIMUM", f, fj)
        # a low body joining the bumps along the base (so it is one mass, not a row)
        body = n.math("SUBTRACT", 1.0, n.math("ADD", n.math("POWER", n.math("ABSOLUTE", n.math("DIVIDE", ua, hw)), 2.0),
                                              n.math("POWER", n.math("ABSOLUTE", n.math("DIVIDE", n.math("SUBTRACT", wy, vb + 0.1), 0.16)), 2.0)))
        f = n.math("MAXIMUM", f, n.math("MULTIPLY", body, 0.6))
        # layered noise on the outline: big lobes, smaller lumps, fine fray
        f = n.math("ADD", f, n.math("MULTIPLY", n.math("SUBTRACT", nz(3.2, 3.2, 31.0), 0.5), 0.45))
        f = n.math("ADD", f, n.math("MULTIPLY", n.math("SUBTRACT", nz(9.0, 9.0, 37.0, 3.0), 0.5), 0.22))
        # tatters: stretched streaks trailing off the lower sides
        st = nz(0.7, 7.0, 41.0, 3.0)
        lowside = n.math("MULTIPLY", n.ramp(v, vb, vb + 0.06), n.ramp(v, vb + 0.32, vb + 0.12))
        tat = n.math("MULTIPLY", n.math("MULTIPLY", n.ramp(st, 0.5, 0.75), lowside),
                     n.ramp(n.math("ABSOLUTE", n.math("DIVIDE", ua, hw)), 1.35, 0.6))
        f = n.math("MAXIMUM", f, n.math("SUBTRACT", n.math("MULTIPLY", tat, SC_SKYC_TATTER), 0.02))
        # the base: flattish, a little ragged
        bl = n.math("ADD", vb, n.math("MULTIPLY", n.math("SUBTRACT", nz(2.5, 1.0, 47.0), 0.5), 0.05))
        f = n.math("MULTIPLY", f, n.ramp(n.math("SUBTRACT", v, bl), 0.0, 0.05))
        f = n.math("MULTIPLY", f, n.ramp(v, 0.99, 0.9))           # never cut by the card's top
        # the edge: hard in places, melting into the sky in others
        ew = n.math("ADD", 0.015, n.math("MULTIPLY", n.ramp(nz(1.8, 1.8, 53.0), 0.35, 0.65), SC_SKYC_EDGE))
        dens = n.ramp(f, 0.0, ew)
        # tones: higher = lighter, the sun's side lighter, deeper in the mass lighter, a brush wobble
        if kind == "night":
            # (pass 6) a night cloud: lit only along the edge that faces the moon (ob["rim"]: that direction on the card)
            rx, ry = ob["rim"][0], ob["rim"][1]
            L = n.math("MULTIPLY", n.ramp(v, vb, vb + 0.7), 0.15)
            L = n.math("ADD", L, n.math("MULTIPLY", n.math("ADD", n.math("MULTIPLY", n.math("DIVIDE", ua, hw), rx),
                                                                n.math("MULTIPLY", n.math("SUBTRACT", v, 0.45), 2.0 * ry)), 0.42))
        else:
            side = 1.0 if math.sin(math.radians(tm["sun"][0])) < 0 else -1.0   # (sun from the left: lit on the left)
            L = n.math("MULTIPLY", n.ramp(v, vb, vb + 0.7), 0.55)
            L = n.math("ADD", L, n.math("MULTIPLY", n.math("DIVIDE", ua, hw), -0.28 * side))
        L = n.math("ADD", L, n.math("MULTIPLY", n.math("MINIMUM", f, 0.6), 0.35))
        L = n.math("ADD", L, n.math("MULTIPLY", n.math("SUBTRACT", nz(4.0, 6.0, 59.0, 3.0), 0.5), SC_SKYC_BRUSH))
        e_ = 0.02
        t1, t2 = SC_SKYC_BANDS
        sky_mid = n.ramp(L, t1 - e_, t1 + e_)
        sky_lit = n.ramp(L, t2 - e_, t2 + e_)
        lit = sky_lit
    elif kind in ("gbank", "nbank"):
        # (third pass) the gorge's low mist: thin, feathered far out, uneven, its top ragged -- no flat base, no edge
        top = n.math("ADD", SC_GMIST_TOP, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(
            comb(n.math("MULTIPLY", ua, 0.9), seed + 3.0, 0.0), 1.0, 2.0), 0.5), 0.5))
        dens = n.math("MULTIPLY", n.ramp(v, 0.0, 0.35), n.ramp(n.math("SUBTRACT", top, v), 0.0, 0.4))
        dens = n.math("MULTIPLY", dens, n.ramp(au, 1.0, 0.15))                  # feathered far in from the sides
        pz = n.ramp(n.noise(comb(n.math("MULTIPLY", ua, 1.3), n.math("MULTIPLY", v, 2.5), seed), 1.0, 2.0), 0.3, 0.72)
        dens = n.math("MULTIPLY", dens, n.math("ADD", 0.15, n.math("MULTIPLY", pz, 0.85)))   # thick and thin
        lit = 0.0
    else:
        # (the billowing top must stay inside the card, v < 1, or the lit top is cut off and only the belly shows)
        top0, dome = (0.6, 0.3) if kind == "sky" else (0.58, 0.2)
        b1 = n.noise(comb(n.math("MULTIPLY", ua, 1.1), seed, 0.0), 1.0, 1.0)
        b2 = n.noise(comb(n.math("MULTIPLY", ua, 3.3), seed + 3.0, 0.0), 1.0, 0.0)
        tp = n.math("ADD", top0, n.math("MULTIPLY", n.math("SUBTRACT", b1, 0.5), 2.0 * SC_CLOUD_BILLOW))
        tp = n.math("ADD", tp, n.math("MULTIPLY", n.math("SUBTRACT", b2, 0.5), 0.8 * SC_CLOUD_BILLOW))
        tp = n.math("SUBTRACT", tp, n.math("MULTIPLY", n.math("MULTIPLY", u, u), dome))
        tp = n.math("MINIMUM", tp, 0.97 - soft)
        inside = n.math("SUBTRACT", tp, v)
        dens = n.ramp(inside, 0.0, soft)
        if kind == "sky":
            base = n.math("ADD", 0.12, n.math("MULTIPLY", n.math("SUBTRACT", n.noise(comb(n.math("MULTIPLY", ua, 0.6), seed + 9.0, 0.0), 1.0, 1.0), 0.5), 0.12))
            dens = n.math("MULTIPLY", dens, n.ramp(n.math("SUBTRACT", v, base), 0.0, soft * 1.5))
        else:
            # a soft foot (it lifts off the ground; inside the gorge over more of the card: the floor cuts it there)
            dens = n.math("MULTIPLY", dens, n.ramp(v, 0.0, 0.5 if kind == "gbank" else 0.25))
        dens = n.math("MULTIPLY", dens, n.ramp(au, 1.0, 0.55))          # soft sides
        if SC_CLOUD_LUMP > 0:
            lm = n.ramp(n.noise(comb(n.math("MULTIPLY", ua, 1.6), n.math("MULTIPLY", v, 1.6), seed + 1.0), 1.0, 3.0), 0.28, 0.62)
            dens = n.math("MULTIPLY", dens, n.math("ADD", 1.0 - SC_CLOUD_LUMP, n.math("MULTIPLY", lm, SC_CLOUD_LUMP)))
        # lit top -> cool belly, by depth under the billowing top; inner billows add their own lit rims
        depth = n.math("DIVIDE", inside, n.math("MAXIMUM", tp, 0.05))
        lit = n.ramp(depth, SC_CLOUD_DEPTH, 0.0)
        inner = n.ramp(n.noise(comb(n.math("MULTIPLY", ua, 2.2), n.math("MULTIPLY", v, 2.2), seed + 5.0), 1.0, 2.0), 0.45, 0.7)
        lit = n.math("MAXIMUM", lit, n.math("MULTIPLY", inner, 0.55), True)
    # colours from this shot's light
    sky_h = g("SKY_HORIZON")
    hb = sum(lin(sky_h)) / 3.0
    sc = tm["sun"][3]
    ing = ob.name.startswith("sc_g")                          # (inside the gorge)
    litc = tuple((1.0 - SC_CLOUD_SUN + SC_CLOUD_SUN * c) * SC_CLOUD_LIT * max(hb, 0.05) * (SC_GMIST_LIT if ing else 1.0)
                 for c in sc)
    shade = tm["haze"][4] if tm["t"] < g("HAZE_NIGHT_T") else sky_h
    shade = tuple(a + (b - a) * SC_CLOUD_SHADE_WARM for a, b in zip(shade, sky_h))   # (a warm grey, not the sky's blue)
    shc = tuple(c * SC_CLOUD_SHADE * (SC_CUMULUS_SHADE if kind == "sky" else 1.0) for c in lin(shade))
    if kind == "night":
        bd = tuple(c * SC_NCLOUD_K for c in lin(SC_NCLOUD_BODY))
        rm = tuple(c * SC_NCLOUD_K for c in lin(SC_NCLOUD_RIM))
        md = tuple(a + (b - a) * 0.35 for a, b in zip(bd, rm))
        col = n.mixc(sky_mid, bd + (1.0,), md + (1.0,))
        col = n.mixc(sky_lit, col, rm + (1.0,))
    elif kind == "nbank":
        col = tuple(c * SC_NMIST_K for c in lin(SC_NMIST_COLOUR)) + (1.0,)
    elif kind == "halo":
        col = tuple(c * SC_MOON_GLOW[2] for c in lin(SC_MOON_GLOW[3])) + (1.0,)
    elif kind == "sky":
        # three blocks; at dusk its own colours (violet base, warm pink-orange lit rim), not beige and grey
        dk = g("sstep")(SC_SKYC_DUSK_T[0], SC_SKYC_DUSK_T[1], tm["t"])
        ds = tuple(c * SC_SKYC_DUSK_K for c in lin(SC_SKYC_DUSK_SHADE))
        dl = tuple(c * SC_SKYC_DUSK_K for c in lin(SC_SKYC_DUSK_LIT))
        sh3 = tuple(a + (b - a) * dk for a, b in zip(shc, ds))
        li3 = tuple(a + (b - a) * dk for a, b in zip(litc, dl))
        mi3 = tuple(a + (b - a) * SC_SKYC_MID for a, b in zip(sh3, li3))
        col = n.mixc(sky_mid, sh3 + (1.0,), mi3 + (1.0,))
        col = n.mixc(sky_lit, col, li3 + (1.0,))
    elif kind == "gbank":
        # the gorge's low mist: just a little brighter than the layer behind it, the haze's own colour (it parts the
        #   layers, it is not an object of its own)
        hz = lin(tm["haze"][4]) if tm["t"] < g("HAZE_NIGHT_T") else lin(sky_h)
        mc = tuple(c * SC_GMIST_VALUE for c in hz)
        col = mc + (1.0,)
    else:
        col = n.mixc(lit, (shc[0], shc[1], shc[2], 1.0), (litc[0], litc[1], litc[2], 1.0))
    dens = n.math("MULTIPLY", dens, float(ob["opa"]) * k_night * (SC_GMIST_OPA if ing else 1.0))
    lp = n.new("ShaderNodeLightPath")
    dens = n.math("MULTIPLY", dens, n.math("MAXIMUM", lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"]))
    if kind == "halo":                                     # (added light: the moon stays as bright behind it)
        tr = n.new("ShaderNodeBsdfTransparent")
        ad = n.new("ShaderNodeAddShader")
        n.t.links.new(tr.outputs[0], ad.inputs[0])
        n.t.links.new(n.emit(n.scale(col, dens), 1.0), ad.inputs[1])
        n.t.links.new(ad.outputs[0], out.inputs["Surface"])
        return m
    tr = n.new("ShaderNodeBsdfTransparent")
    mx = n.new("ShaderNodeMixShader")
    n.link(n.math("MINIMUM", dens, 1.0), mx.inputs[0])
    n.t.links.new(tr.outputs[0], mx.inputs[1])
    n.t.links.new(n.emit(col, 1.0), mx.inputs[2])
    n.t.links.new(mx.outputs[0], out.inputs["Surface"])
    return m


# ================================================================ meshes for plants and stones
def _tube(bm, pts, radii, ring=6):
    """A tube through points with radii (a branch or trunk)."""
    prev = None
    for k, (p, r) in enumerate(zip(pts, radii)):
        p = Vector(p)
        d = (Vector(pts[min(k + 1, len(pts) - 1)]) - Vector(pts[max(k - 1, 0)])).normalized()
        a = d.orthogonal().normalized()
        b = d.cross(a).normalized()
        cur = [bm.verts.new(p + (a * math.cos(t) + b * math.sin(t)) * r)
               for t in np.linspace(0, math.tau, ring, endpoint=False)]
        if prev is not None:
            for j in range(ring):
                bm.faces.new((prev[j], prev[(j + 1) % ring], cur[(j + 1) % ring], cur[j]))
        prev = cur
    tip = bm.verts.new(Vector(pts[-1]) + (Vector(pts[-1]) - Vector(pts[-2])).normalized() * radii[-1])
    for j in range(ring):
        bm.faces.new((prev[j], prev[(j + 1) % ring], tip))


def _blobs(bm, rnd, blobs, seed):
    """Overlapping rounded clumps (icospheres pushed by noise): a bush's or a crown's masses."""
    for (cx, cy, cz, r, flat) in blobs:
        geom = bmesh.ops.create_icosphere(bm, subdivisions=3, radius=r)
        off = Vector((seed * 3.1, seed * 1.7, seed * 2.3))
        for v in geom["verts"]:
            dvec = v.co.normalized()
            n1 = mnoise.noise(v.co * (2.2 / r) + off)
            n2 = mnoise.noise(v.co * (5.5 / r) + off * 1.3)
            v.co = v.co * (1.0 + 0.24 * n1 + 0.10 * n2)
            v.co = Vector((v.co.x + cx, v.co.y + cy, v.co.z * flat + cz))


def _finish(bm, name, attr_h=True, smooth=True, mass=None):
    me = bpy.data.meshes.new(name)
    bm.to_mesh(me)
    bm.free()
    zs = np.empty(len(me.vertices) * 3)
    me.vertices.foreach_get("co", zs)
    zs = zs.reshape(-1, 3)
    zmax = max(zs[:, 2].max(), 1e-3)
    if attr_h:
        at = me.attributes.new("vh", "FLOAT", "POINT")
        at.data.foreach_set("value", np.clip(zs[:, 2] / zmax, 0.0, 1.0).astype(np.float32))
    if smooth:
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
    me.update()
    if mass is not None:
        # shade the clumps as ONE mass (lit top, dark belly), not each clump as its own ball: the normals are bent
        #   towards those of an ellipsoid round the whole (a usual trick for painted foliage); the outline stays lumpy
        c, k = mass
        vn = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("normal", vn)
        vn = vn.reshape(-1, 3)
        d = zs - np.array(c)
        d[:, 2] *= 1.8
        d /= np.maximum(np.linalg.norm(d, axis=1, keepdims=True), 1e-6)
        nn = k * d + (1.0 - k) * vn
        nn /= np.maximum(np.linalg.norm(nn, axis=1, keepdims=True), 1e-6)
        for nm_, col_ in (("mz", 2), ("mx", 0), ("my", 1)):   # (the mass's own normal: the colour blocks follow it)
            at = me.attributes.new(nm_, "FLOAT", "POINT")
            at.data.foreach_set("value", d[:, col_].astype(np.float32))
        try:
            me.normals_split_custom_set_from_vertices(nn.tolist())
        except Exception as ex:
            print("[scenery] custom normals:", ex)
    return me


def bush_mesh(k):
    key = f"bush{k}"
    if key in MESHES:
        return MESHES[key]
    rnd = random.Random(400 + k)
    bm = bmesh.new()
    # a low, broad mass of many small clumps (a lumpy, ragged silhouette, not a ball): wider than tall, the clumps
    #   smaller and higher towards the middle, a few sticking out at the sides
    # (second pass) a flat, uneven mass -- off-centre, one side lower -- with leafy sprays reaching out past its edge
    #   (chains of small flattened lobes: the anchor's bushes have leaves sticking out of the outline)
    blobs = []
    wide = rnd.uniform(1.0, 1.35)
    lean = rnd.uniform(-0.35, 0.35)                            # one side lower than the other
    for _ in range(rnd.randint(9, 13)):
        a = rnd.uniform(0, math.tau)
        d = wide * rnd.uniform(0.0, 1.0) ** 0.8
        r = rnd.uniform(0.2, 0.34) * (1.1 - 0.35 * d / wide)
        cz = (0.42 - 0.3 * (d / wide) ** 2) * (1.0 + lean * math.cos(a)) + rnd.uniform(-0.05, 0.08)
        blobs.append((d * math.cos(a), d * math.sin(a) * 0.75, cz, r, 0.6))
    for _ in range(rnd.randint(SC_VEG_SPRAYS[0], SC_VEG_SPRAYS[1])):
        a = rnd.uniform(0, math.tau)
        z0 = rnd.uniform(0.15, 0.45)
        for q in range(3):                                     # a sprig: three lobes outwards, smaller and a bit up
            d = wide * (0.85 + 0.17 * q) * rnd.uniform(0.95, 1.1)
            blobs.append((d * math.cos(a), d * math.sin(a) * 0.75, z0 + 0.05 * q, 0.11 - 0.025 * q, 0.5))
    _blobs(bm, rnd, blobs, k)
    for v in bm.verts:
        v.co.z = max(v.co.z, -0.05)
    me = _finish(bm, f"sc_bush_{k}", mass=((0.0, 0.0, 0.12), SC_VEG_MASS))
    MESHES[key] = me
    return me


def tree_meshes(k):
    key = f"tree{k}"
    if key in MESHES:
        return MESHES[key]
    rnd = random.Random(500 + k)
    bm = bmesh.new()
    lean = Vector((rnd.uniform(-0.25, 0.25), rnd.uniform(-0.25, 0.25), 1.0))
    trunk = [Vector((0, 0, 0))]
    for i in range(1, 7):
        trunk.append(trunk[-1] + lean.normalized() * 0.1 + Vector((rnd.uniform(-0.03, 0.03), rnd.uniform(-0.03, 0.03), 0.0)))
    _tube(bm, [tuple(p) for p in trunk], [0.045 * (1 - 0.6 * i / 6) for i in range(7)], 7)
    top = trunk[-1]
    crowns = []
    for _ in range(rnd.randint(3, 5)):
        a = rnd.uniform(0, math.tau)
        d = rnd.uniform(0.2, 0.45)
        end = top + Vector((d * math.cos(a), d * math.sin(a), rnd.uniform(-0.05, 0.12)))
        mid = top.lerp(end, 0.5) + Vector((0, 0, 0.05))
        _tube(bm, [tuple(top), tuple(mid), tuple(end)], [0.025, 0.018, 0.01], 5)
        crowns.append(end)
    tm_ = _finish(bm, f"sc_trunk_{k}")
    bm = bmesh.new()
    blobs = []
    for c in crowns + [top + Vector((0, 0, 0.08))]:
        for _ in range(rnd.randint(2, 4)):
            r = rnd.uniform(0.12, 0.2)
            blobs.append((c.x + rnd.uniform(-0.12, 0.12), c.y + rnd.uniform(-0.12, 0.12),
                          c.z + rnd.uniform(-0.02, 0.05), r, 0.5))
    _blobs(bm, rnd, blobs, k + 50)
    cc = np.mean([(b[0], b[1], b[2]) for b in blobs], axis=0)
    cm = _finish(bm, f"sc_crown_{k}", mass=((float(cc[0]), float(cc[1]), float(cc[2]) - 0.08), SC_VEG_MASS))
    MESHES[key] = (tm_, cm)
    return MESHES[key]


def tuft_mesh(k, dry=False):
    key = f"tuft{k}{dry}"
    if key in MESHES:
        return MESHES[key]
    rnd = random.Random(600 + k + (50 if dry else 0))
    bm = bmesh.new()
    for _ in range(rnd.randint(16, 26)):
        a = rnd.uniform(0, math.tau)
        r0 = rnd.uniform(0.0, 0.12)
        lean = rnd.uniform(0.15, 0.7)
        h = rnd.uniform(0.55, 1.0)
        w0 = rnd.uniform(0.03, 0.055) * (0.5 if dry else 1.0)     # (dry grass: fine blades, not spikes)
        dx, dy = math.cos(a), math.sin(a)
        px, py = -dy, dx
        prev = None
        for i in range(6):
            f = i / 5
            reach = r0 + lean * h * f ** 1.6
            c = Vector((dx * reach, dy * reach, h * f * (1 - 0.25 * lean * f)))
            w = w0 * (1 - f) + 0.004
            pair = (bm.verts.new(c + Vector((px * w, py * w, 0))), bm.verts.new(c - Vector((px * w, py * w, 0))))
            if prev:
                bm.faces.new((prev[0], prev[1], pair[1], pair[0]))
            prev = pair
    me = _finish(bm, f"sc_tuft_{k}_{int(dry)}")
    MESHES[key] = me
    return me


def flower_mesh(k):
    """A little clump of flowers: a few thin stems, each with a small round head (seen from afar: a few light dots)."""
    key = f"flower{k}"
    if key in MESHES:
        return MESHES[key]
    rnd = random.Random(900 + k)
    bm = bmesh.new()
    for _ in range(rnd.randint(3, 6)):
        bx, by = rnd.uniform(-0.15, 0.15), rnd.uniform(-0.15, 0.15)
        h = rnd.uniform(0.35, 0.6)
        tip = (bx + rnd.uniform(-0.06, 0.06), by + rnd.uniform(-0.06, 0.06), h)
        _tube(bm, [(bx, by, 0.0), ((bx + tip[0]) * 0.5, (by + tip[1]) * 0.5, h * 0.5), tip], [0.008, 0.006, 0.005], 4)
        g_ = bmesh.ops.create_icosphere(bm, subdivisions=1, radius=rnd.uniform(0.035, 0.055))
        for v in g_["verts"]:
            v.co = Vector((v.co.x + tip[0], v.co.y + tip[1], v.co.z * 0.6 + tip[2]))
    me = _finish(bm, f"sc_flower_{k}")
    MESHES[key] = me
    return me


def dead_mesh(k):
    key = f"dead{k}"
    if key in MESHES:
        return MESHES[key]
    rnd = random.Random(700 + k)
    bm = bmesh.new()
    for _ in range(rnd.randint(6, 10)):
        a = rnd.uniform(0, math.tau)
        up = rnd.uniform(0.45, 0.9)
        d = Vector((math.cos(a) * (1 - up), math.sin(a) * (1 - up), up)).normalized()
        L = rnd.uniform(0.6, 1.0)
        pts = [Vector((0, 0, 0))]
        for i in range(4):
            d = (d + Vector((rnd.uniform(-0.25, 0.25), rnd.uniform(-0.25, 0.25), rnd.uniform(-0.1, 0.15)))).normalized()
            pts.append(pts[-1] + d * L / 4)
        _tube(bm, [tuple(p) for p in pts], [0.03, 0.022, 0.016, 0.011, 0.007], 5)
        for _ in range(rnd.randint(1, 2)):
            j = rnd.randint(1, 3)
            d2 = (d + Vector((rnd.uniform(-0.8, 0.8), rnd.uniform(-0.8, 0.8), 0.3))).normalized()
            q = [pts[j], pts[j] + d2 * L * 0.2, pts[j] + d2 * L * 0.38]
            _tube(bm, [tuple(p) for p in q], [0.012, 0.008, 0.005], 4)
    me = _finish(bm, f"sc_dead_{k}")
    MESHES[key] = me
    return me


def stone_mesh(k):
    key = f"stone{k}"
    if key in MESHES:
        return MESHES[key]
    rnd = random.Random(800 + k)
    bm = bmesh.new()
    slab = k >= 100                                            # (second pass) few points: two or three big facets
    fl = rnd.uniform(*SC_STONE_FLAT) * (1.15 if slab else 1.0)
    sy = rnd.uniform(0.6, 1.0)
    for _ in range(rnd.randint(6, 8) if slab else rnd.randint(9, 14)):
        a = rnd.uniform(0, math.tau)
        e = rnd.uniform(-0.25, 1.0)
        r = rnd.uniform(0.8, 1.0)
        bm.verts.new((0.5 * r * math.cos(a) * math.cos(e), 0.5 * r * sy * math.sin(a) * math.cos(e), fl * 0.5 * (math.sin(e) + 0.25)))
    res = bmesh.ops.convex_hull(bm, input=list(bm.verts))
    loose = list({v for v in res.get("geom_interior", []) + res.get("geom_unused", [])
                  if isinstance(v, bmesh.types.BMVert) and v.is_valid and not v.link_faces})
    if loose:
        bmesh.ops.delete(bm, geom=loose, context="VERTS")
    bmesh.ops.dissolve_limit(bm, angle_limit=math.radians(14.0 if slab else 8.0), verts=list(bm.verts),
                             edges=list(bm.edges))
    for f in bm.faces:
        f.smooth = False                                   # the big planes stay flat ...
    try:
        r = bmesh.ops.bevel(bm, geom=list(bm.edges) + list(bm.verts),
                            offset=SC_STONE_BEVEL * (0.2 if slab else 0.5), offset_type="OFFSET",
                            segments=3, profile=0.5, affect="EDGES", clamp_overlap=True)
        for f in r.get("faces", []):
            f.smooth = True                                # ... their edges are rounded
    except Exception as ex:
        print("[scenery] stone bevel:", ex)
    # (pass 4: a slab once rendered pure black: the 14-degree dissolve leaves non-planar n-gons and the bevel can leave
    #   zero-area faces whose normals are not defined; clean both and make every normal face outwards)
    bmesh.ops.dissolve_degenerate(bm, dist=1e-4, edges=list(bm.edges))
    bmesh.ops.triangulate(bm, faces=[f for f in bm.faces if len(f.verts) > 4])
    bmesh.ops.delete(bm, geom=[f for f in bm.faces if f.calc_area() < 1e-7], context="FACES_ONLY")
    bmesh.ops.recalc_face_normals(bm, faces=list(bm.faces))
    zmin = min(v.co.z for v in bm.verts)
    for v in bm.verts:
        v.co.z -= zmin
    zt = max(v.co.z for v in bm.verts)
    me = _finish(bm, f"sc_stone_{k}", smooth=False)
    me["h"] = zt
    MESHES[key] = me
    return me


# ================================================================ placing
def keep_out():
    """(x, y) points and segments nothing may come near: every shot's camera and Lulu, and the line between them."""
    pts, segs = [], []
    for nm, sh in g("SHOTS").items():
        if sh.get("abs"):
            continue
        cx, cy, _, _ = world_su(sh["cam"][0], sh["cam"][1])
        pts.append((cx, cy))
        if sh.get("lulu"):
            lx, ly, _, _ = world_su(*sh["lulu"])
            pts.append((lx, ly))
            segs.append((cx, cy, lx, ly))
    return pts, segs


def clear_of(x, y, keep, extra=0.0):
    pts, segs = keep
    for px, py in pts:
        if math.hypot(x - px, y - py) < SC_KEEP + extra:
            return False
    for ax, ay, bx, by in segs:
        dx, dy = bx - ax, by - ay
        t = max(0.0, min(1.0, ((x - ax) * dx + (y - ay) * dy) / max(dx * dx + dy * dy, 1e-6)))
        if math.hypot(x - ax - t * dx, y - ay - t * dy) < SC_KEEP_LINE + extra:
            return False
    return True


def put(name, me, x, y, z, size, rnd, colour=(1, 1, 1, 1), tilt=0.12, fg=None):
    ob = link(bpy.data.objects.new(name, me))
    ob.location = (x, y, z)
    ob.rotation_euler = (rnd.uniform(-tilt, tilt), rnd.uniform(-tilt, tilt), rnd.uniform(0, math.tau))
    ob.scale = (size, size, size)
    ob.color = colour
    (OBJ["fg"].setdefault(fg, []) if fg else OBJ["near"]).append(ob)
    return ob


def stone_colour(s, rnd):
    rc = g("ROCK_COL")(np.array([s]))[0]
    a, s0, s1 = SC_STONE_MOSS
    moss = a * (1.0 - min(1.0, max(0.0, (s - s0) / max(s1 - s0, 1.0))))
    col = [float(rc[c]) * SC_STONE_TINT[c] for c in range(3)]
    # (pass 5) on the dry bed the stones are the sand's colour one step darker, a little warm -- not black spots
    a0, a1, val, warm = SC_DRY_STONE
    f = min(1.0, max(0.0, (s - a0) / max(a1 - a0, 1.0)))
    sc_ = g("SAND_COL")(np.array([s]))[0]
    col = [col[c] + (float(sc_[c]) * val * warm[c] - col[c]) * f for c in range(3)]
    # (pass 6) in the night's sand: darker than the sand and blue-violet
    n0, n1, nv, nt, _, _ = SC_NIGHT_STONE
    fn = min(1.0, max(0.0, (s - n0) / max(n1 - n0, 1.0)))
    col = [col[c] + (float(sc_[c]) * nv * nt[c] - col[c]) * fn for c in range(3)]
    return (col[0], col[1], col[2], moss)


def veg_colour(s):
    return (prof(SC_VEG_DRY, s), 0.0, 0.0, 1.0)


# ================================================================ generated assets (pass 4: SC_ASSETS)
ASSET_DIR = os.path.abspath(os.path.join(HERE_, "..", "..", "..", "..", "..", "01_source", "generated", "assets"))
ASSETS = {}                 # asset id -> {"mesh", "w", "h", "col", "img"} or None (missing)


def load_asset(aid):
    """A generated asset as ONE mesh: base at z 0, centred, decimated to SC_ASSET_MAX_TRIS, its own materials dropped
    (its colour kept: the clean GLBs' "_COL" attribute, else its texture through its UVs). None if the file is not
    there (printed once)."""
    if aid in ASSETS:
        return ASSETS[aid]
    d = os.path.join(ASSET_DIR, aid)
    path = next((os.path.join(d, f) for f in (aid + "_clean.glb", aid + ".glb") if os.path.isfile(os.path.join(d, f))), None)
    if path is None:
        print(f"[scenery] asset {aid}: no file in {d} -- skipped (the procedural shape is used)")
        ASSETS[aid] = None
        return None
    try:
        before = set(bpy.data.objects)
        bpy.ops.import_scene.gltf(filepath=path)
        new = [o for o in bpy.data.objects if o not in before]
        meshes = [o for o in new if o.type == "MESH"]
        bpy.context.view_layer.update()
        img = None
        bm = bmesh.new()
        for o in meshes:
            for ms in o.material_slots:
                if ms.material and ms.material.node_tree and img is None:
                    for nd in ms.material.node_tree.nodes:
                        if nd.type == "TEX_IMAGE" and nd.image:
                            img = nd.image
                            break
            m2 = o.data.copy()
            m2.transform(o.matrix_world)
            bm.from_mesh(m2)
            bpy.data.meshes.remove(m2)
        me = bpy.data.meshes.new(f"sca_{aid}")
        bm.to_mesh(me)
        bm.free()
        for o in new:
            bpy.data.objects.remove(o, do_unlink=True)
        me.materials.clear()
        if len(me.polygons) > SC_ASSET_MAX_TRIS:
            tmp = link(bpy.data.objects.new("sca_tmp", me))
            md = tmp.modifiers.new("dec", "DECIMATE")
            md.ratio = SC_ASSET_MAX_TRIS / len(me.polygons)
            bpy.context.view_layer.update()
            me2 = bpy.data.meshes.new_from_object(tmp.evaluated_get(bpy.context.evaluated_depsgraph_get()))
            bpy.data.objects.remove(tmp, do_unlink=True)
            me = me2
            me.name = f"sca_{aid}"
        co = np.empty(len(me.vertices) * 3)
        me.vertices.foreach_get("co", co)
        co = co.reshape(-1, 3)
        lo, hi = co.min(0), co.max(0)
        me.transform(Matrix.Translation(Vector((-(lo[0] + hi[0]) / 2, -(lo[1] + hi[1]) / 2, -lo[2]))))
        me.polygons.foreach_set("use_smooth", [True] * len(me.polygons))
        me.update()
        info = {"mesh": me, "w": float(max(hi[0] - lo[0], hi[1] - lo[1])), "h": float(hi[2] - lo[2]),
                "col": me.attributes.get("_COL") is not None, "img": img, "id": aid}
        print(f"[scenery] asset {aid}: {len(me.polygons)} faces, {info['w']:.2f} x {info['h']:.2f} m, "
              f"colour from {'_COL' if info['col'] else ('texture' if img else 'nothing (grey)')}")
        ASSETS[aid] = info
        return info
    except Exception as ex:
        print(f"[scenery] asset {aid}: could not be loaded ({ex}) -- skipped")
        ASSETS[aid] = None
        return None


def pick_asset(kind, rnd):
    """One of the kind's assets (SC_ASSETS, by weight), or None (then the procedural shape)."""
    have = [(load_asset(aid), w) for aid, w in SC_ASSETS.get(kind, [])]
    have = [(a, w) for a, w in have if a is not None and w > 0]
    if not have:
        return None
    t = rnd.random() * sum(w for _, w in have)
    for a, w in have:
        t -= w
        if t <= 0:
            return a
    return have[-1][0]


def put_asset(name, kind, a, x, y, size, rnd, colour, fg=None, z=None, sink=None, tilt=0.08):
    """An instance of asset a, scaled so its height (or width, SC_ASSET_KINDS measure) is `size` m, on the floor."""
    spec = SC_ASSET_KINDS[kind]
    k = size / max(a["h"] if spec["measure"] == "h" else a["w"], 1e-3)
    if spec.get("maxh"):
        k = min(k, spec["maxh"] * size / max(a["h"], 1e-3))
    k *= rnd.uniform(0.85, 1.15)
    hgt = a["h"] * k
    if z is None:
        z = floor_z(x, y) - hgt * (spec["sink"] if sink is None else sink)
    ob = put(name, a["mesh"], x, y, z, k, rnd, colour, tilt, fg)
    ob["akind"] = kind
    ob["aid"] = a["id"]
    return ob


def asset_height(kind, a, size):
    spec = SC_ASSET_KINDS[kind]
    h = a["h"] * size / max(a["h"] if spec["measure"] == "h" else a["w"], 1e-3)
    return min(h, spec["maxh"] * size) if spec.get("maxh") else h


def near_cam(x, y, d):
    """Within d m (in plan) of any ground camera."""
    for sh in g("SHOTS").values():
        if sh.get("abs"):
            continue
        cx, cy, _, _ = world_su(sh["cam"][0], sh["cam"][1])
        if math.hypot(x - cx, y - cy) < d:
            return True
    return False


def place_stone(name, s, x, y, size, rnd, fg=None):
    kind = "boulder" if (fg is not None or size >= SC_BOULDER_FROM) else "stone"
    if s < SC_DRY_STONE[0] and (fg is not None or (s < g("WATER_END") and floor_z(x, y) < g("WATER_Z"))) \
            and pick_asset("fgstone", rnd):
        kind = "fgstone"                                   # (the foreground's and the water's: the river rock)
    a = pick_asset(kind, rnd) or (pick_asset("stone", rnd) if kind == "boulder" else None)
    if a is not None:
        kk = kind if SC_ASSETS.get(kind) and a["id"] in [i for i, _ in SC_ASSETS[kind]] else "stone"
        h = asset_height(kk, a, size)
        fz = floor_z(x, y)
        z = fz - h * (SC_NIGHT_STONE[5] if s >= SC_NIGHT_STONE[0] else SC_ASSET_KINDS[kk]["sink"])
        wz = g("WATER_Z")
        if s < g("WATER_END"):
            if fg is not None and fz < wz:
                z = wz - SC_FG_STONE_SUNK * h
            z = max(z, wz - 0.55 * h)
        col = stone_colour(s, rnd)
        if fg is not None:
            col = col[:3] + (max(col[3], SC_FG_STONE_MOSS),)
        ob = put_asset(name, kk, a, x, y, size, rnd, col, fg, z=z, tilt=0.12)
        ob["dry"] = min(1.0, max(0.0, (s - SC_DRY_STONE[0]) / max(SC_DRY_STONE[1] - SC_DRY_STONE[0], 1.0)))
        return ob
    slab = fg is not None or rnd.random() < SC_STONE_SLAB
    k = 100 + rnd.randrange(6) if slab else rnd.randrange(10)
    me = stone_mesh(k)
    h = float(me["h"]) * size
    fz = floor_z(x, y)
    z = fz - h * SC_STONE_SINK
    wz = g("WATER_Z")
    if s < g("WATER_END"):
        if fg is not None and fz < wz:
            z = wz - SC_FG_STONE_SUNK * h                    # (the foreground's: half in the water)
        z = max(z, wz - 0.55 * h)                           # (in the water: always shows above it)
    col = stone_colour(s, rnd)
    if fg is not None:
        col = col[:3] + (max(col[3], SC_FG_STONE_MOSS),)
    return put(name, me, x, y, z, size, rnd, col, 0.15, fg)


def place_bush(name, s, x, y, size, rnd, fg=None, z=None):
    a = pick_asset("bush", rnd)
    if a is not None:                                      # (size = the procedural bush's scale: ~2.4 x as wide)
        return put_asset(name, "bush", a, x, y, size * 2.4, rnd, veg_colour(s), fg, z=z)
    me = bush_mesh(rnd.randrange(8))
    z = floor_z(x, y) - 0.1 * size if z is None else z
    return put(name, me, x, y, z, size, rnd, veg_colour(s), 0.1, fg)


def place_tree(name, s, x, y, size, rnd, z=None):
    a = pick_asset("tree", rnd)
    if a is not None:
        return put_asset(name, "tree", a, x, y, size, rnd, veg_colour(s), z=z, tilt=0.05)
    tm_, cm = tree_meshes(rnd.randrange(5))
    z = floor_z(x, y) - 0.1 if z is None else z
    r2 = random.Random(rnd.random())
    a = put(name + "_t", tm_, x, y, z, size, r2, veg_colour(s), 0.06)
    b = put(name + "_c", cm, x, y, z, size, random.Random(r2.random()), veg_colour(s), 0.0)
    b.rotation_euler = a.rotation_euler
    return a


def place_tuft(name, s, x, y, size, rnd, dry=False, fg=None, z=None):
    if fg is None and not near_cam(x, y, SC_ASSET_NEAR):
        return None                                        # (far off a tuft is a spike: leave it to the painted grass)
    a = pick_asset("drytuft" if dry else "tuft", rnd)
    if a is not None:
        return put_asset(name, "drytuft" if dry else "tuft", a, x, y, size, rnd,
                         veg_colour(s) if not dry else (1.0, 1.0, 0.0, 1.0), fg, z=z, tilt=0.12)
    me = tuft_mesh(rnd.randrange(6), dry)
    z = floor_z(x, y) - 0.05 if z is None else z
    return put(name, me, x, y, z, size, rnd, veg_colour(s) if not dry else (1.0, 1.0, 0.0, 1.0), 0.15, fg)


def place_dead(name, s, x, y, size, rnd, fg=None):
    a = pick_asset("dead", rnd)
    if a is not None:
        return put_asset(name, "dead", a, x, y, size, rnd, (1, 1, 1, 1), fg, tilt=0.1)
    me = dead_mesh(rnd.randrange(5))
    return put(name, me, x, y, floor_z(x, y) - 0.05, size, rnd, (1, 1, 1, 1), 0.15, fg)


def wall_bvhs():
    dg = bpy.context.evaluated_depsgraph_get()
    return [BVHTree.FromObject(ob, dg) for ob in g("WALL_OBS")]


def cast_wall(bvh, s, side, z):
    """From the line at s, height z, towards the wall on `side`: (hit point, normal facing the valley) or None."""
    x, y, tx, ty = world_su(s, 0.0)
    d = Vector((-ty * side, tx * side, 0.0))
    hit = bvh.ray_cast(Vector((x, y, z)), d, 4.0 * float(g("HW")(s)) + 80.0)
    if hit[0] is None:
        return None
    nrm = hit[1]
    if nrm.dot(d) > 0:
        nrm = -nrm
    return hit[0], nrm


def build_near():
    rnd = random.Random(2024)
    keep = keep_out()
    bv = wall_bvhs()
    BASE, HW, TOP = g("BASE"), g("HW"), g("TOP")
    WZ = g("WATER_Z")
    cnt = {"bush": 0, "tree": 0, "tuft": 0, "stone": 0, "dead": 0, "ledge": 0}
    have_tree = any(load_asset(a) is not None for a, _ in SC_ASSETS.get("tree", []))
    tree_share = SC_VEG_TREE_ASSET if have_tree else SC_VEG_TREE     # (the procedural trees stay off)
    have_reeds = any(load_asset(a) is not None for a, _ in SC_ASSETS.get("reeds", []))
    # --- plants at the walls' feet
    for i in range(SC_VEG_FOOT):
        s = rnd.uniform(SC_VEG_S[0][0], SC_VEG_S[-1][0])
        if rnd.random() > prof(SC_VEG_S, s):
            continue
        side = rnd.choice((-1, 1))
        hit = cast_wall(bv[0 if side > 0 else 1], s, side, float(BASE(s)) + 2.0)
        if hit is None:
            continue
        P, N = hit
        q = P + N * rnd.uniform(0.3, 3.0)
        if not clear_of(q.x, q.y, keep):
            continue
        if rnd.random() < tree_share:
            place_tree(f"sc_tree_f{i}", s, q.x, q.y, rnd.uniform(*SC_TREE_SIZE), rnd)
            cnt["tree"] += 1
        else:
            sz = (SC_VEG_SIZE[0] + (SC_VEG_SIZE[1] - SC_VEG_SIZE[0]) * rnd.random() ** 1.5) * SC_VEG_FOOT_SCALE
            place_bush(f"sc_bush_f{i}", s, q.x, q.y, sz, rnd)
            cnt["bush"] += 1
            for j in range(rnd.randint(1, 3)):          # a clump: smaller ones close round it (separate clumps along
                a = rnd.uniform(0, math.tau)            #   the foot, not one band)
                d = sz * rnd.uniform(0.8, 1.6)
                xx, yy = q.x + d * math.cos(a), q.y + d * math.sin(a)
                if clear_of(xx, yy, keep):
                    if rnd.random() < 0.7:
                        place_bush(f"sc_bush_f{i}_{j}", s, xx, yy, sz * rnd.uniform(0.45, 0.85), rnd)
                    else:
                        place_tuft(f"sc_tuft_f{i}_{j}", s, xx, yy, rnd.uniform(*SC_TUFT_H), rnd)
    # --- plants on shelves up the faces
    for i in range(SC_VEG_LEDGE):
        s = rnd.uniform(SC_VEG_S[0][0], SC_VEG_S[-1][0])
        if rnd.random() > prof(SC_VEG_S, s):
            continue
        side = rnd.choice((-1, 1))
        b = bv[0 if side > 0 else 1]
        zf = float(BASE(s))
        z = zf + rnd.uniform(6.0, max(8.0, (float(TOP(s)) - zf) * 0.92))
        hit = cast_wall(b, s, side, z)
        if hit is None:
            continue
        P, N = hit
        probe = P + N * 2.0 + Vector((0, 0, 6.0))
        h2 = b.ray_cast(probe, Vector((0, 0, -1)), 14.0)
        if h2[0] is None:
            continue
        n2 = h2[1] if h2[1].z > 0 else -h2[1]
        if n2.z < SC_VEG_LEDGE_NZ or h2[0].z < zf + 4.0:
            continue
        q = h2[0]
        if rnd.random() < tree_share * 0.7:
            place_tree(f"sc_tree_l{i}", s, q.x, q.y, rnd.uniform(*SC_TREE_SIZE) * 0.8, rnd, z=q.z - 0.2)
            cnt["tree"] += 1
        else:
            sz = SC_VEG_SIZE[0] + (SC_VEG_SIZE[1] - SC_VEG_SIZE[0]) * rnd.random() ** 1.2
            place_bush(f"sc_bush_l{i}", s, q.x, q.y, sz * 1.3, rnd, z=q.z - 0.15 * sz)
            cnt["bush"] += 1
        cnt["ledge"] += 1
    def size_of(lo_hi, pw):
        return lo_hi[0] + (lo_hi[1] - lo_hi[0]) * rnd.random() ** pw

    def group(tag, s, x, y, n_, spread, fn):
        """n_ things round (x, y) within `spread` m, nearer the middle more likely: a group, never a lone dot."""
        made = 0
        for j in range(n_):
            a = rnd.uniform(0, math.tau)
            d = spread * rnd.random() ** 0.8
            xx, yy = x + d * math.cos(a), y + d * math.sin(a)
            if clear_of(xx, yy, keep):
                fn(f"{tag}_{j}", s, xx, yy, j)
                made += 1
        return made

    def edge_point(s, u):
        """A point at a water's edge in the shallows (the sand a hand to a metre above the water, water near)."""
        x, y, _, _ = world_su(s, u)
        z = floor_z(x, y)
        if not (WZ + 0.04 < z < WZ + 1.0):
            return None
        near = min(floor_z(x + 3.0, y), floor_z(x - 3.0, y), floor_z(x, y + 3.0), floor_z(x, y - 3.0))
        return (x, y) if near < WZ else None
    # --- the sandbars' edges: patches of grass, a low bush with stones now and then (SC_VEG_BAR patches)
    for i in range(SC_VEG_BAR):
        s = rnd.uniform(150.0, 300.0)
        if rnd.random() > prof(SC_VEG_S, s):
            continue
        p = edge_point(s, rnd.uniform(-0.92, 0.92) * float(HW(s)))
        if p is None or not clear_of(p[0], p[1], keep):
            continue
        if have_reeds and rnd.random() < SC_REEDS:          # (reeds at the water's edge, when the asset exists)
            ra = pick_asset("reeds", rnd)
            cnt["tuft"] += group(f"sc_reeds_{i}", s, p[0], p[1], rnd.randint(3, 6), rnd.uniform(1.0, 2.2),
                                 lambda nm, s_, x_, y_, j: put_asset(nm, "reeds", ra, x_, y_, rnd.uniform(1.0, 1.8),
                                                                     rnd, veg_colour(s_))
                                 if near_cam(x_, y_, SC_ASSET_NEAR * 1.3) else None)
            continue
        cnt["tuft"] += group(f"sc_tuft_b{i}", s, p[0], p[1], rnd.randint(4, 9), rnd.uniform(1.2, 3.0),
                             lambda nm, s_, x_, y_, j: place_tuft(nm, s_, x_, y_, size_of(SC_TUFT_H, 0.8), rnd))
        if rnd.random() < 0.3:
            place_bush(f"sc_bush_b{i}", s, p[0], p[1], rnd.uniform(0.5, 1.1), rnd)
            cnt["bush"] += 1
    # --- grass patches at the walls' feet among the bushes (SC_TUFTS: tufts in all)
    made = 0
    for i in range(SC_TUFTS):
        if made >= SC_TUFTS:
            break
        s = rnd.uniform(150.0, 380.0)
        if rnd.random() > prof(SC_VEG_S, s):
            continue
        side = rnd.choice((-1, 1))
        hit = cast_wall(bv[0 if side > 0 else 1], s, side, float(BASE(s)) + 2.0)
        if hit is None:
            continue
        q = hit[0] + hit[1] * rnd.uniform(1.0, 6.0)
        made += group(f"sc_tuft_w{i}", s, q.x, q.y, rnd.randint(5, 12), rnd.uniform(1.5, 4.0),
                      lambda nm, s_, x_, y_, j: place_tuft(nm, s_, x_, y_, size_of(SC_TUFT_H, 0.8), rnd))
    cnt["tuft"] += made

    def stone_group(tag, s, x, y, big):
        """One bigger stone with smaller ones leaning on it (groups, not a scatter)."""
        place_stone(tag, s, x, y, big, rnd)
        k = 1
        for j in range(rnd.randint(1, 4)):
            a = rnd.uniform(0, math.tau)
            d = big * rnd.uniform(0.55, 1.1)
            xx, yy = x + d * math.cos(a), y + d * math.sin(a)
            if clear_of(xx, yy, keep):
                place_stone(f"{tag}_{j}", s, xx, yy, big * rnd.uniform(0.25, 0.6), rnd)
                k += 1
        return k
    # --- stone groups in the shallows (at the sandbars' edges and in the shallow water)
    tries, s0, s1 = SC_STONES_SHALLOWS
    for i in range(tries):
        s = rnd.uniform(s0, s1)
        u = rnd.uniform(-0.95, 0.95) * float(HW(s))
        x, y, _, _ = world_su(s, u)
        if g("fbm2")(np.array([x / 30.0]), np.array([y / 30.0]), 77)[0] < SC_STONE_CLUSTER:
            continue
        z = floor_z(x, y)
        if not (WZ - 0.8 < z < WZ + 0.8):
            continue
        big = size_of(SC_STONE_SIZE, SC_STONE_POW * 0.6)
        if not clear_of(x, y, keep, big * 0.6):
            continue
        cnt["stone"] += stone_group(f"sc_stone_s{i}", s, x, y, big)
    # --- stone groups on the dry bed: most fallen at the walls' feet, some out on the bed
    tries, s0, s1 = SC_STONES_DRY
    for i in range(tries):
        s = rnd.uniform(s0, s1)
        big = size_of(SC_STONE_SIZE, SC_STONE_POW * 0.6)
        if s >= SC_NIGHT_STONE[0] and rnd.random() > SC_NIGHT_STONE[4]:
            continue                                       # (few stones in the night's sand)
        if rnd.random() < 0.8:
            side = rnd.choice((-1, 1))
            hit = cast_wall(bv[0 if side > 0 else 1], s, side, float(BASE(s)) + 3.0)
            if hit is None:
                continue
            q = hit[0] + hit[1] * (rnd.random() ** 1.5 * 16.0 + 0.5)
            x, y = q.x, q.y
            big *= 1.4
        else:
            x, y, _, _ = world_su(s, rnd.uniform(-0.8, 0.8) * float(HW(s)))
            if g("fbm2")(np.array([x / 25.0]), np.array([y / 25.0]), 78)[0] < SC_STONE_CLUSTER:
                continue
        if not clear_of(x, y, keep, big * 0.6):
            continue
        n0 = cnt["stone"]
        cnt["stone"] += stone_group(f"sc_stone_d{i}", s, x, y, big)
        if s >= SC_DRY_PLANTS_END:
            continue                                       # (no dry plants in the night's sand: they glow orange there)
        if rnd.random() < SC_DEAD_SHARE:                   # a dead shrub and dry grass against some of the groups
            cnt["dead"] += group(f"sc_dead_{i}", s, x, y, 1, big * 1.0,
                                 lambda nm, s_, x_, y_, j: place_dead(nm, s_, x_, y_, size_of(SC_DEAD_H, 1.0), rnd))
        if rnd.random() < SC_DEAD_SHARE * 1.5:
            cnt["tuft"] += group(f"sc_dtuft_{i}", s, x, y, rnd.randint(2, 5), big * 1.0,
                                 lambda nm, s_, x_, y_, j: place_tuft(nm, s_, x_, y_, rnd.uniform(0.5, 1.0), rnd, dry=True))
    # --- tall grass and little flower clumps standing in the grass (few; on the higher ground where the grass grows)
    for i in range(SC_TALLGRASS + SC_FLOWERS):
        s = rnd.uniform(165.0, 300.0)
        x, y, _, _ = world_su(s, rnd.uniform(-0.95, 0.95) * float(HW(s)))
        z = floor_z(x, y)
        if z < WZ + 0.55 or not clear_of(x, y, keep):
            continue
        if i < SC_TALLGRASS:
            cnt["tuft"] += group(f"sc_tuft_t{i}", s, x, y, rnd.randint(2, 4), 1.2,
                                 lambda nm, s_, x_, y_, j: place_tuft(nm, s_, x_, y_, rnd.uniform(1.3, 2.0), rnd))
        else:
            fa = pick_asset("flower", rnd)
            if fa is not None:                             # (a little patch of the generated flower heads)
                for j in range(rnd.randint(4, 9)):
                    a2 = pick_asset("flower", rnd)
                    xx, yy = x + rnd.uniform(-0.6, 0.6), y + rnd.uniform(-0.6, 0.6)
                    put_asset(f"sc_flower_{i}_{j}", "flower", a2, xx, yy, SC_FLOWER_HEAD, rnd, (1, 1, 1, 1),
                              z=floor_z(xx, yy) + 0.04, tilt=0.25)
            else:
                c = SC_FLOWER_COLOURS[rnd.randrange(len(SC_FLOWER_COLOURS))]
                put(f"sc_flower_{i}", flower_mesh(rnd.randrange(4)), x, y, z - 0.03, rnd.uniform(0.5, 0.8), rnd,
                    (lin(c)[0], lin(c)[1], lin(c)[2], 1.0), 0.1)
            cnt["flower"] = cnt.get("flower", 0) + 1
    # --- each shot's foreground (by hand: SC_FG)
    for shot, items in SC_FG.items():
        r2 = random.Random(hash(shot) & 0xffff)
        for j, (kind, s, u, size, seed) in enumerate(items):
            x, y, _, _ = world_su(s, u)
            r3 = random.Random(seed)
            nm = f"sc_fg_{shot}_{j}"
            if kind == "stone":
                place_stone(nm, s, x, y, size, r3, fg=shot)
            elif kind == "bush":
                place_bush(nm, s, x, y, size, r3, fg=shot)
            elif kind == "tuft":
                place_tuft(nm, s, x, y, size, r3, fg=shot)
            elif kind == "dtuft":
                place_tuft(nm, s, x, y, size, r3, dry=True, fg=shot)
            elif kind == "dead":
                place_dead(nm, s, x, y, size, r3, fg=shot)
    print("[scenery] near: " + ", ".join(f"{k} {v}" for k, v in cnt.items()))


def build_all():
    for i, spec in enumerate(SC_FAR_MASSIFS):
        build_massif(i, spec)
    build_clouds()
    build_near()
    build_night()
    print(f"[scenery] {len(OBJ['far'])} massifs, {len(OBJ['cloud'])} cloud cards, {len(OBJ['near'])} plants and stones")


# ================================================================ materials
def far_haze(n, geo, lp, surf, tm, k_night):
    """The scene's haze x SC_FAR_HAZE_NEAR, plus more with distance and more low down (each rank paler and bluer); at
    k_night < 1 the massif goes on into the haze's colour (it fades out with the day)."""
    start, reach, amount, shade, sunc, low, height = tm["haze"]
    cam = n.new("ShaderNodeCameraData")
    vd = cam.outputs["View Distance"]
    f1 = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("DIVIDE", n.math("MAXIMUM", n.math("SUBTRACT", vd, start), 0.0), -max(reach, 1.0)))), amount * SC_FAR_HAZE_NEAR)
    fs, fr, fm = SC_FAR_HAZE
    f2 = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("DIVIDE", n.math("MAXIMUM", n.math("SUBTRACT", vd, fs), 0.0), -fr))), fm)
    zz = n.sep(geo.outputs["Position"])["Z"]
    f3 = n.math("MULTIPLY", n.math("EXPONENT", n.math("DIVIDE", n.math("MAXIMUM", zz, 0.0), -SC_FAR_HAZE_FOOT[1])), SC_FAR_HAZE_FOOT[0])
    keep = n.math("MULTIPLY", n.math("MULTIPLY", n.math("SUBTRACT", 1.0, f1), n.math("SUBTRACT", 1.0, f2)), n.math("SUBTRACT", 1.0, f3))
    keep = n.math("MULTIPLY", keep, k_night)
    f = n.math("SUBTRACT", 1.0, keep)
    vi = n.sep(geo.outputs["Incoming"])
    hv = n.new("ShaderNodeCombineXYZ")
    n.link(n.math("MULTIPLY", vi["X"], -1.0), hv.inputs[0])
    n.link(n.math("MULTIPLY", vi["Y"], -1.0), hv.inputs[1])
    hn = n.new("ShaderNodeVectorMath", operation="NORMALIZE")
    n.link(hv.outputs[0], hn.inputs[0])
    sd = g("sky_dir")(tm["sun"][0], 0.0)
    sf = n.math("POWER", n.math("MAXIMUM", n.dot(hn.outputs[0], tuple(sd)), 0.0), g("HAZE_SUN_SHARP"))
    if tm["t"] >= g("HAZE_NIGHT_T"):
        col = S(g("SKY_HORIZON"))
    else:
        col = n.mixc(sf, S(shade), S(sunc))
    col = n.scale(col, SC_FAR_HAZE_VALUE)
    f = n.math("MULTIPLY", f, n.math("MAXIMUM", lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"]))
    mx = n.new("ShaderNodeMixShader")
    n.link(f, mx.inputs[0])
    n.t.links.new(surf, mx.inputs[1])
    n.t.links.new(n.emit(col, 1.0), mx.inputs[2])
    return mx.outputs[0]


def massif_material(tm, k_night):
    m, n = g("new_material")("sc_massif")
    MATS.append(m)
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    pos = geo.outputs["Position"]
    col = S(SC_FAR_COLOUR)
    if SC_FAR_VAR > 0:
        br = n.noise(pos, 1.0 / 180.0, 2.0)
        col = n.scale(col, n.math("ADD", 1.0 - SC_FAR_VAR, n.math("MULTIPLY", n.ramp(br, 0.35, 0.65), 2.0 * SC_FAR_VAR)))
    if SC_FAR_FORM > 0 and tm["sun"][2] > 0:
        az = tm["sun"][0]
        side = -90.0 if math.sin(math.radians(az)) < 0 else 90.0
        sd = g("sky_dir")(az + SC_FAR_FORM_PULL * (side - az), max(tm["sun"][1], 12.0))
        turned = n.ramp(n.dot(geo.outputs["Normal"], tuple(sd)), 0.35, -0.05)
        tint = n.mixc(n.math("MULTIPLY", turned, SC_FAR_FORM), (1.0, 1.0, 1.0, 1.0), tuple(SC_FAR_FORM_TINT) + (1.0,))
        col = g("_mul_socket")(n, col, tint)
    col = brush(n, geo, col, SC_BRUSH_FAR, 3.0, "slope")      # (big strokes down each facet)
    bs = g("principled")(n, col, 0.0)
    n.t.links.new(far_haze(n, geo, lp, bs.outputs[0], tm, k_night), out.inputs["Surface"])
    return m


def _obinfo(n):
    return n.new("ShaderNodeObjectInfo")


def stone_material(tm):
    m, n = g("new_material")("sc_stone")
    MATS.append(m)
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    oi = _obinfo(n)
    pos = geo.outputs["Position"]
    base = oi.outputs["Color"]
    val = n.math("ADD", 1.0 - SC_STONE_VALUE, n.math("MULTIPLY", oi.outputs["Random"], 2.0 * SC_STONE_VALUE))
    col = n.mixc(SC_STONE_COOL[1], base, S(SC_STONE_COOL[0]))
    col = n.scale(col, val)
    # broad strokes: two tones per stone, the strokes' direction tilted
    br = n.ramp(n.noise(pos, 0.9, 1.5, stretch=(1.0, 1.0, 2.5)), 0.42, 0.58)
    col = n.mixc(n.math("MULTIPLY", br, 0.5), col, n.scale(col, 0.82))
    nz = n.sep(geo.outputs["Normal"])["Z"]
    top = n.ramp(nz, 0.35, 0.85)
    col = n.mixc(n.math("MULTIPLY", top, SC_STONE_TOP * 4.0), col, n.scale(col, (1.0 + SC_STONE_TOP)))
    mz = n.math("MULTIPLY", n.math("MULTIPLY", top, oi.outputs["Alpha"]),
                n.ramp(n.noise(pos, 0.7, 2.0), 0.42, 0.55))
    col = n.mixc(mz, col, S(g("MOSS_COLOUR")))
    wet = n.ramp(n.sep(pos)["Z"], g("WATER_Z") + 0.15, g("WATER_Z") - 0.02)
    col = n.scale(col, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", wet, 0.3)))
    bs = g("principled")(n, col, 0.0)
    n.t.links.new(g("haze")(n, geo, lp, bs.outputs[0], tm), out.inputs["Surface"])
    return m


def foliage_material(tm, name="sc_foliage", dry_grass=False):
    m, n = g("new_material")(name)
    MATS.append(m)
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    oi = _obinfo(n)
    pos = geo.outputs["Position"]
    vh = n.attr("vh")
    if dry_grass:
        col = n.mixc(n.ramp(vh, 0.0, 0.5), S(tuple(c * 0.8 for c in SC_DRYTUFT_COLOUR)), S(SC_DRYTUFT_COLOUR))
    else:
        # (second pass) two or three big colour blocks over the WHOLE bush, by its mass's normal (mz) with a wobbly
        #   edge -- dark belly, mid body, light top -- not a highlight on every lobe (tufts have no mz: mid, by height)
        b0, b1, be = SC_VEG_BANDS
        wob = n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 0.9, 2.0), 0.5), 0.35)
        mz = n.math("ADD", n.attr("mz"), wob)
        col = n.mixc(n.ramp(mz, b0 - be, b0 + be), S(SC_VEG_DARK), S(SC_VEG_MID))
        col = n.mixc(n.math("MULTIPLY", n.ramp(mz, b1 - be, b1 + be), SC_VEG_TOP), col, S(SC_VEG_LIGHT))
        col = n.mixc(n.ramp(vh, 0.0, 0.3), S(SC_VEG_DARK), col)
        dry = oi.outputs["Color"]
        dsep = n.new("ShaderNodeSeparateColor")
        n.link(dry, dsep.inputs[0])
        col = n.mixc(dsep.outputs[0], col, S(SC_VEG_OLIVE))
    bs = g("principled")(n, col, 0.0)
    tr = n.new("ShaderNodeBsdfTranslucent")
    n.link(col, tr.inputs["Color"])
    mx = n.new("ShaderNodeMixShader")
    mx.inputs[0].default_value = SC_VEG_TRANS
    n.t.links.new(bs.outputs[0], mx.inputs[1])
    n.t.links.new(tr.outputs[0], mx.inputs[2])
    n.t.links.new(g("haze")(n, geo, lp, mx.outputs[0], tm), out.inputs["Surface"])
    return m


def asset_material(tm, kind, a):
    """A generated asset in this scene's way: its own colour (the "_COL" sRGB numbers, else its texture) only as the base
    colour, x tint, pulled towards the scene's colour for its kind (rocks: the rock's colour at that s, in the object's
    colour), +- value per instance, the dry plants going olive (object colour red); matte, no PBR highlight, a little
    light through for plants, the scene's haze on top."""
    spec = SC_ASSET_KINDS[kind]
    m, n = g("new_material")(f"sca_{kind}_{a['id']}")
    MATS.append(m)
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    oi = _obinfo(n)
    if a["col"]:
        at = n.new("ShaderNodeAttribute", attribute_type="GEOMETRY", attribute_name="_COL")
        gm = n.new("ShaderNodeGamma")                      # (sRGB numbers -> linear, near enough)
        n.link(at.outputs["Color"], gm.inputs["Color"])
        gm.inputs["Gamma"].default_value = 2.2
        own = gm.outputs[0]
    elif a["img"] is not None:
        tx = n.new("ShaderNodeTexImage")
        tx.image = a["img"]
        own = tx.outputs["Color"]
    else:
        own = (0.5, 0.5, 0.5, 1.0)
    col = g("_mul_colour")(n, own, spec["tint"])
    if spec["target"] is None:
        # rocks: take the scene rock's hue and value (object colour) but keep the asset's own light/dark and its moss
        lum = n.new("ShaderNodeRGBToBW")
        n.link(col, lum.inputs[0])
        rel = n.math("DIVIDE", lum.outputs[0], SC_ASSET_ROCK_LUM)
        # on the dry bed (object property "dry" 0..1): the sand-darker colour almost entirely, its own light and dark
        #   kept only a little, and no moss
        dry = n.new("ShaderNodeAttribute", attribute_type="OBJECT", attribute_name="dry").outputs["Fac"]
        rel = n.math("ADD", n.math("MULTIPLY", rel, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", dry, 0.7))),
                     n.math("MULTIPLY", dry, 0.7))
        tgt = n.scale(oi.outputs["Color"], rel)
        pull = n.math("ADD", SC_ASSET_PULL.get(a["id"], spec["pull"]),
                      n.math("MULTIPLY", dry, 0.92 - SC_ASSET_PULL.get(a["id"], spec["pull"])))
    else:
        tgt = S(spec["target"])
        pull = SC_ASSET_PULL.get(a["id"], spec["pull"])
    col = n.mixc(pull, col, tgt)
    col = n.scale(col, n.math("ADD", 1.0 - spec["var"], n.math("MULTIPLY", oi.outputs["Random"], 2.0 * spec["var"])))
    if kind in ("tuft", "bush", "tree", "reeds"):
        dsep = n.new("ShaderNodeSeparateColor")
        n.link(oi.outputs["Color"], dsep.inputs[0])
        col = n.mixc(dsep.outputs[0], col, S(SC_VEG_OLIVE))
    bs = g("principled")(n, col, 0.0)
    surf = bs.outputs[0]
    if spec["trans"] > 0:
        tr = n.new("ShaderNodeBsdfTranslucent")
        n.link(col, tr.inputs["Color"])
        mx = n.new("ShaderNodeMixShader")
        mx.inputs[0].default_value = spec["trans"]
        n.t.links.new(surf, mx.inputs[1])
        n.t.links.new(tr.outputs[0], mx.inputs[2])
        surf = mx.outputs[0]
    n.t.links.new(g("haze")(n, geo, lp, surf, tm), out.inputs["Surface"])
    return m


def night_ridge_material(tm):
    """The night's far sand ridges: moonlit sand (real light: the lit flank bright, the other deep blue), each melted
    into the sky's horizon colour by its own share (object property "fade")."""
    m, n = g("new_material")("sc_nridge")
    MATS.append(m)
    out = n.new("ShaderNodeOutputMaterial")
    bs = g("principled")(n, S(SC_NRIDGE_COLOUR), 0.0)
    fade = n.new("ShaderNodeAttribute", attribute_type="OBJECT", attribute_name="fade").outputs["Fac"]
    lp = n.new("ShaderNodeLightPath")
    f = n.math("MULTIPLY", fade, n.math("MAXIMUM", lp.outputs["Is Camera Ray"], lp.outputs["Is Glossy Ray"]))
    mx = n.new("ShaderNodeMixShader")
    n.link(f, mx.inputs[0])
    n.t.links.new(bs.outputs[0], mx.inputs[1])
    n.t.links.new(n.emit(S(g("SKY_HORIZON")), 1.0), mx.inputs[2])
    n.t.links.new(mx.outputs[0], out.inputs["Surface"])
    return m


def flower_material(tm):
    """Green stems, the heads in the object's colour (SC_FLOWER_COLOURS, set per clump)."""
    m, n = g("new_material")("sc_flower")
    MATS.append(m)
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    oi = _obinfo(n)
    col = n.mixc(n.ramp(n.attr("vh"), 0.82, 0.88), S(SC_VEG_MID), oi.outputs["Color"])
    bs = g("principled")(n, col, 0.0)
    n.t.links.new(g("haze")(n, geo, lp, bs.outputs[0], tm), out.inputs["Surface"])
    return m


def plain_material(tm, name, rgb):
    m, n = g("new_material")(name)
    MATS.append(m)
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    lp = n.new("ShaderNodeLightPath")
    bs = g("principled")(n, S(rgb), 0.0)
    n.t.links.new(g("haze")(n, geo, lp, bs.outputs[0], tm), out.inputs["Surface"])
    return m


def apply_materials(tm):
    for m in MATS:
        if m.name in bpy.data.materials:
            bpy.data.materials.remove(m)
    MATS.clear()
    k = 1.0 - g("sstep")(SC_NIGHT_FADE[0], SC_NIGHT_FADE[1], tm["t"])
    STATE["k_night"] = k
    if k > 0.001:
        mm = massif_material(tm, k)
        for ob in OBJ["far"]:
            ob.data.materials.clear()
            ob.data.materials.append(mm)
        for ob in OBJ["cloud"]:
            # (the cards share ONE mesh: each card's material must sit on the object, not on the mesh -- on the mesh
            #   every card got the last card's material, which hid every cloud until 2026-11-24's second pass)
            if len(ob.data.materials) == 0:
                ob.data.materials.append(None)
            ob.material_slots[0].link = "OBJECT"
            ob.material_slots[0].material = cloud_material(ob, tm, k)
    # (pass 6) the night station's own layers
    kn = g("sstep")(SC_NIGHT_T[0], SC_NIGHT_T[1], tm["t"]) if g("CUR_SHOT")[0] in SC_NIGHT_SHOTS else 0.0
    STATE["k_nightadd"] = kn
    if kn > 0.001:
        rm_ = night_ridge_material(tm)
        for ob in OBJ.get("nfar", []):
            ob.data.materials.clear()
            ob.data.materials.append(rm_)
        for ob in OBJ.get("night", []):
            if len(ob.data.materials) == 0:
                ob.data.materials.append(None)
            ob.material_slots[0].link = "OBJECT"
            ob.material_slots[0].material = cloud_material(ob, tm, kn)
        for ob in OBJ.get("vcloud", []):
            ob.data.materials.clear()
            ob.data.materials.append(vcloud_material(ob, kn))
    for ob in OBJ.get("nkey", []):
        ob.data.energy = SC_NIGHT_KEY[2] * kn
    for ob in OBJ.get("vkey", []):
        ob.data.energy = SC_VCLOUD_KEY[2] * kn
    stm = stone_material(tm)
    fol = foliage_material(tm)
    dgr = foliage_material(tm, "sc_drygrass", dry_grass=True)
    trk = plain_material(tm, "sc_trunk", SC_TRUNK)
    ded = plain_material(tm, "sc_deadwood", SC_DEAD_COLOUR)
    flw = flower_material(tm)
    allnear = OBJ["near"] + [o for v in OBJ["fg"].values() for o in v]
    amats = {}
    for ob in allnear:
        nm = ob.data.name
        if ob.get("akind"):
            # (generated asset: its material sits on the object -- one mesh may serve two kinds, e.g. the river rock)
            key = (ob["akind"], ob["aid"])
            if key not in amats:
                amats[key] = asset_material(tm, ob["akind"], ASSETS[ob["aid"]])
            if len(ob.data.materials) == 0:
                ob.data.materials.append(None)
            ob.material_slots[0].link = "OBJECT"
            ob.material_slots[0].material = amats[key]
            continue
        if nm.startswith("sc_flower"):
            ob.data.materials.clear()
            ob.data.materials.append(flw)
            continue
        mat = stm if nm.startswith("sc_stone") else trk if nm.startswith("sc_trunk") else \
            ded if nm.startswith("sc_dead") else dgr if nm.startswith("sc_tuft") and nm.endswith("_1") else fol
        ob.data.materials.clear()
        ob.data.materials.append(mat)


def set_shot(name, cam):
    """What this shot sees, and every cloud card turned to its camera."""
    far_on = name in SC_FAR_SHOTS and STATE["k_night"] > 0.001
    for ob in OBJ["far"] + OBJ["cloud"]:
        only = [x for x in str(ob.get("shots", "")).split(",") if x]
        ob.hide_render = not far_on or (bool(only) and name not in only)
    near_on = name not in SC_NEAR_HIDE
    for ob in OBJ["near"]:
        ob.hide_render = not near_on
    for shot, obs in OBJ["fg"].items():
        for ob in obs:
            ob.hide_render = shot != name
    night_on = name in SC_NIGHT_SHOTS and STATE.get("k_nightadd", 0.0) > 0.001
    for ob in OBJ.get("nfar", []) + OBJ.get("night", []) + OBJ.get("vcloud", []):
        ob.hide_render = not night_on
    c = cam.location
    for ob in OBJ["cloud"] + OBJ.get("night", []):
        dx, dy = c.x - ob.location.x, c.y - ob.location.y
        ob.rotation_euler = (0.0, 0.0, math.atan2(dx, -dy))
    if far_on:
        # where the far things land in this frame (0..1 from the left / bottom; outside = off frame)
        from bpy_extras.object_utils import world_to_camera_view
        bpy.context.view_layer.update()
        sc = bpy.context.scene
        rep = []
        for ob in OBJ["far"]:
            p = world_to_camera_view(sc, cam, Vector(ob["top"]))
            rep.append(f"{ob.name[3:]} top ({p.x:.2f}, {p.y:.2f})")
        for ob in OBJ["cloud"]:
            p0 = world_to_camera_view(sc, cam, ob.matrix_world @ Vector((0.0, 0.0, 0.0)))
            p1 = world_to_camera_view(sc, cam, ob.matrix_world @ Vector((0.0, 0.0, 1.0)))
            rep.append(f"{ob.name[3:]} x {p0.x:.2f} y {p0.y:.2f}..{p1.y:.2f}")
        print(f"[scenery] {name}: " + "; ".join(rep))


# ================================================================ brush strokes (as the rock's BRUSH, scene_gorge)
def brush(n, geo, col, spec, seed, mode="ground", fade=None):
    """Broad strokes of three neighbouring tones over `col`: hard-edged patches, long along a direction -- down the
    slope (mode 'slope': each plane its own direction, so the strokes follow the facets) or along the wind (mode
    'ground') -- the light ones a little warm, the dark ones a little cool. spec = (length m, width m, +- value, hue
    0..1, edge softness). fade = (m full until, m gone by) from the camera, or None."""
    length, width, value, hue, edge = spec
    p = n.sep(geo.outputs["Position"])
    if mode == "slope":
        nn = n.sep(geo.outputs["Normal"])
        hl = n.math("ADD", n.math("SQRT", n.math("ADD", n.math("MULTIPLY", nn["X"], nn["X"]),
                                                  n.math("MULTIPLY", nn["Y"], nn["Y"]))), 1e-4)
        dx, dy = n.math("DIVIDE", nn["X"], hl), n.math("DIVIDE", nn["Y"], hl)
    else:
        a = math.radians(SC_BRUSH_WIND)
        dx, dy = math.cos(a), math.sin(a)
    if isinstance(dx, float):
        al = n.math("ADD", n.math("MULTIPLY", p["X"], dx), n.math("MULTIPLY", p["Y"], dy))
        ac = n.math("SUBTRACT", n.math("MULTIPLY", p["Y"], dx), n.math("MULTIPLY", p["X"], dy))
    else:
        al = n.math("ADD", n.math("MULTIPLY", p["X"], dx), n.math("MULTIPLY", p["Y"], dy))
        ac = n.math("SUBTRACT", n.math("MULTIPLY", p["Y"], dx), n.math("MULTIPLY", p["X"], dy))
    al = n.math("ADD", al, n.math("MULTIPLY", p["Z"], 0.6))       # (down a steep face the stroke runs downhill too)
    bv = n.new("ShaderNodeCombineXYZ")
    n.link(n.math("DIVIDE", al, length), bv.inputs[0])
    n.link(n.math("DIVIDE", ac, width), bv.inputs[1])
    n.link(seed, bv.inputs[2])
    bz = n.noise(bv.outputs[0], 1.0, 1.5)
    tone = n.math("SUBTRACT", n.math("ADD", n.ramp(bz, 0.44 - edge, 0.44 + edge), n.ramp(bz, 0.56 - edge, 0.56 + edge)), 1.0)
    k = 1.0
    if fade is not None:
        cam = n.new("ShaderNodeCameraData")
        k = n.ramp(cam.outputs["View Distance"], fade[1], fade[0])
    col = n.scale(col, n.math("ADD", 1.0, n.math("MULTIPLY", tone, n.math("MULTIPLY", k, value))))
    warm = n.math("MULTIPLY", n.math("MAXIMUM", tone, 0.0), n.math("MULTIPLY", k, hue))
    cool = n.math("MULTIPLY", n.math("MAXIMUM", n.math("MULTIPLY", tone, -1.0), 0.0), n.math("MULTIPLY", k, hue))
    col = n.mixc(warm, col, g("_mul_colour")(n, col, SC_BRUSH_WARM))
    col = n.mixc(cool, col, g("_mul_colour")(n, col, SC_BRUSH_COOL))
    return col


# ================================================================ the ground's grass (in floor_material)
def floor_grass(n, geo, col, tm):
    """Painted grass on the floor, s 150 .. 365 (SC_GRASS_S): big patches in two or three tones (deep blue-green, green,
    yellow-green) with ragged edges, on the walls' foot slopes and the sandbars' high parts; the sand left bare at the
    water's edge and in the patches' gaps; from s 300 it goes straw-coloured, then back to sand. Not in the pool shot
    (approved), nothing below s 150 or past s 365."""
    if g("CUR_SHOT")[0] in SC_NEAR_HIDE or SC_GRASS <= 0:
        return col
    pos = geo.outputs["Position"]
    s = n.attr("s")
    a0, a1, b0, b1, c1 = SC_GRASS_S
    inn = n.math("MULTIPLY", n.ramp(s, a0, a1), n.ramp(s, c1, b1))          # in from a0..a1, gone by c1
    dry = n.ramp(s, b0, b1)                                                 # green -> straw over b0..b1
    zz = n.sep(pos)["Z"]
    above = n.ramp(n.math("SUBTRACT", zz, g("WATER_Z")), SC_GRASS_ABOVE[0], SC_GRASS_ABOVE[1])
    above = n.math("MAXIMUM", above, n.math("MULTIPLY", n.ramp(s, 300.0, 320.0), 1.0))   # (no water past the shallows)
    # coverage: big patches, more on the foot slopes (hf), ragged edges
    cov = n.noise(pos, 1.0 / SC_GRASS_PATCH, 2.0)
    cov = n.math("ADD", cov, n.math("MULTIPLY", n.ramp(n.attr("hf"), 0.8, 3.5), SC_GRASS_SLOPE))
    rag = n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 1.0 / SC_GRASS_RAG[1], 2.0), 0.5), SC_GRASS_RAG[0])
    cov = n.math("ADD", cov, rag)
    rag2 = n.math("MULTIPLY", n.math("SUBTRACT", n.noise(pos, 1.0 / (SC_GRASS_RAG[1] * 0.3), 1.0), 0.5), SC_GRASS_RAG[0])
    cov = n.math("ADD", cov, rag2)                          # (a second, finer fray: the edge breaks into tufts)
    m = n.ramp(cov, SC_GRASS_CUT, SC_GRASS_CUT + 0.03)
    m = n.math("MULTIPLY", n.math("MULTIPLY", m, above), n.math("MULTIPLY", inn, SC_GRASS))
    # the tones: blocks with crisp-ish edges (a painter's two or three greens), not a smooth gradient
    t1 = n.ramp(n.noise(pos, 1.0 / SC_GRASS_TONE_SIZE, 2.0, stretch=(1.0, 1.0, 0.3)), 0.44, 0.47)
    t2 = n.ramp(n.noise(n.scale(pos, 1.7), 1.0 / SC_GRASS_TONE_SIZE, 2.0), 0.56, 0.59)
    dk, md, lt = SC_GRASS_TONES
    gc = n.mixc(t1, S(dk), S(md))
    gc = n.mixc(t2, gc, S(lt))
    gc = n.mixc(dry, gc, S(SC_GRASS_DRY))
    gc = brush(n, geo, gc, SC_BRUSH_GRASS, 5.0, fade=SC_BRUSH_GROUND_FADE)
    # the sand gets its own, gentler strokes (s 150 .. 420)
    sg = n.math("MULTIPLY", n.ramp(s, 150.0, 165.0), n.ramp(s, 420.0, 400.0))
    col = n.mixc(sg, col, brush(n, geo, col, SC_BRUSH_SAND, 9.0, fade=SC_BRUSH_GROUND_FADE))
    return n.mixc(m, col, gc)


# ================================================================ F: the open water
def open_water(n, geo, lp, tm, surf, shot):
    """Past SC_WATER_S, by day, not in the pool shot: a mirror of the sky and the lit walls (Fresnel from SC_WATER_REFL
    low to high), sand showing through where shallow, teal where deeper. Returns the shader to use instead of `surf`."""
    k = 1.0 - g("sstep")(SC_NIGHT_FADE[0], SC_NIGHT_FADE[1], tm["t"])     # (gone by sink: the night's water as it was)
    if shot in SC_NEAR_HIDE or k <= 0.001:
        return surf
    dpt = n.math("MAXIMUM", n.attr("depth"), 0.0)
    kd = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("DIVIDE", dpt, -SC_WATER_CLEAR))), SC_WATER_OPAQUE)
    tr = n.new("ShaderNodeBsdfTransparent")
    tr.inputs["Color"].default_value = S(SC_WATER_TINT)
    df = n.new("ShaderNodeBsdfDiffuse")
    df.inputs["Color"].default_value = S(SC_WATER_DEEP)
    body = n.new("ShaderNodeMixShader")
    n.link(kd, body.inputs[0])
    n.t.links.new(tr.outputs[0], body.inputs[1])
    n.t.links.new(df.outputs[0], body.inputs[2])
    gl = n.new("ShaderNodeBsdfGlossy")
    gl.inputs["Roughness"].default_value = SC_WATER_ROUGH
    gl.inputs["Color"].default_value = (1.0, 1.0, 1.0, 1.0)
    lw = n.new("ShaderNodeLayerWeight")
    lw.inputs["Blend"].default_value = SC_WATER_FRESNEL
    r0, r1 = SC_WATER_REFL
    w = n.math("ADD", r0, n.math("MULTIPLY", lw.outputs["Fresnel"], r1 - r0), True)
    mix = n.new("ShaderNodeMixShader")
    n.link(w, mix.inputs[0])
    n.t.links.new(body.outputs[0], mix.inputs[1])
    n.t.links.new(gl.outputs[0], mix.inputs[2])
    zone = n.math("MULTIPLY", n.ramp(n.attr("s"), SC_WATER_S[0], SC_WATER_S[1]), k)
    fin = n.new("ShaderNodeMixShader")
    n.link(zone, fin.inputs[0])
    n.t.links.new(surf, fin.inputs[1])
    n.t.links.new(mix.outputs[0], fin.inputs[2])
    return fin.outputs[0]
