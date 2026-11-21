"""Study: re-light one painting (target_desert_material_style.png, Julywoods) in Blender, as close as we can.

A small, closed scene: the camera sits low inside a stand of cosmos-like flowers and looks up into the light.
The sun is behind and above the flowers, so what we see is the back of every petal with the light coming through.
Nothing is painted flat: one petal lets the light through and glows coral; a second petal behind it (or another
flower's shadow on it) leaves less light, so it is a deeper rose; deeper-pigmented near flowers are crimson.

Run (from the Unity project root):
    bash Tools/cli/blender.sh --python Tools/blender/desert/study_backlit.py -- [options]
      --out <dir>            where the renders go (default Logs/previews/study_backlit)
      --tag r1               appended to the file names: study_cycles_r1.png
      --blend <file.blend>   save the scene (Cycles settings; --set ENGINE='eevee' switches engines)
      --no-render
      --set NAME=VALUE       any LOOK number; NAME.key sets one key of a LOOK dict, e.g.
                             --set ENGINE='eevee'  --set SUN.el=45  --set PETAL.mix=0.8  --set KUWAHARA=4

Colours in the LOOK block are SCREEN colours (sRGB, 0..1), as picked off the painting; C() converts to linear.
Screen positions in the tables are pixels of the 658x370 painting (x right, y down).
The Eevee compensations (EEVEE block) are baked into the materials when the scene is built, so to get the Eevee
version run the script with --set ENGINE='eevee'; switching the engine inside the saved .blend is not the same.
"""
import argparse
import ast
import math
import os
import random
import sys
import time

import bpy
import numpy as np
from mathutils import Matrix, Vector

# ================================================================ the LOOK: every number to tune
ENGINE = "cycles"            # "cycles" (the truth) or "eevee" (the cheap version, for Unity)
WIDTH = 1316                 # 2x the painting; height follows 16:9 at 370/658
SAMPLES = 384                # Cycles samples (OptiX denoise on)
EEVEE_SAMPLES = 64
EXPOSURE = 0.0
CAM = dict(z=0.22, pitch=13.0, lens=30.0, fstop=0.0, focus=2.5)       # metres, degrees, mm; fstop<=0: no DOF
# sun: az is degrees right of the camera's forward (+Y), el above the horizon
SUN = dict(az=12.0, el=45.0, strength=3.2, angle=4.0, colour=(1.0, 0.97, 0.90))
# world: what the camera sees (gradient by elevation + cloud) and what lights the scene (soft, dim)
SKY = dict(low=(0.50, 0.62, 0.22), mid=(0.70, 0.84, 0.50), top=(0.74, 0.92, 0.96), cloud=(0.97, 0.96, 0.88),
           low_el=0.16, mid_el=0.33, top_el=0.48, cloud_lo=0.56, cloud_hi=0.66, cloud_amt=0.8, cloud_scale=2.4,
           show=1.0, light_low=(0.25, 0.30, 0.14), light_top=(0.62, 0.80, 0.86), light=0.42,
           back=4.0, back_col=(0.75, 0.88, 0.45))
# petals: one material for every flower; obj colour R picks coral (0) .. rose (0.5) .. crimson (1)
PETAL = dict(trans_coral=(0.95, 0.52, 0.56), trans_rose=(0.93, 0.28, 0.44), trans_crimson=(0.80, 0.12, 0.28),
             base_coral=(0.86, 0.46, 0.50), base_rose=(0.74, 0.22, 0.34), base_crimson=(0.62, 0.12, 0.22),
             tip=(0.95, 0.84, 0.84), tip_amt=0.3, tip_from=0.6,
             rim=(0.98, 0.86, 0.84), rim_crimson=(0.95, 0.45, 0.55), rim_amt=0.45, rim_w=0.08,
             root=(0.62, 0.16, 0.30), root_amt=0.35, root_len=0.35,
             vein=0.0, mix=0.82, crimson_pale=0.7, thick_col=(0.55, 0.12, 0.22),
             overlap=0.0, overlap_col=(0.92, 0.50, 0.66), rim_glow=0.5, shadow_pass=0.38, shadow_tint=(0.94, 0.68, 0.74))
# flower shape: every petal on its own (cosmos: 5-8 broad round petals with gaps between them)
FLOWER = dict(petals=(6, 8), width=(0.38, 0.48), len_rnd=0.25, width_rnd=0.20, rise_rnd=25.0, twist_rnd=20.0,
              curl=(-25.0, 30.0), droop_p=0.2, droop=35.0, phi_rnd=0.30, tip_round=0.30, notch=(0.0, 0.025),
              trough=(0.02, 0.07), big_n=(2, 3), big_scale=1.22, small_scale=0.82, sweep=(0.08, 0.28))
SINK = -0.6                  # stems and blades reach this far below the ground (z), so no foot ever shows
CALYX = dict(base=(0.30, 0.48, 0.16), trans=(0.45, 0.85, 0.25), mix=0.75)
STEM = dict(base=(0.16, 0.30, 0.09), trans=(0.62, 0.85, 0.30), mix=0.72, shadow_pass=0.35,
            shadow_tint=(0.65, 0.80, 0.25))
STEM_R = 0.065               # stem radius at the top as a fraction of the flower's radius (x2 at the foot)
STEM_CUP = 0.6               # how round the stem ribbon is
MIDDLE_SCALE = 1.5           # the seeded middle row
FLOWER_SCALE = 1.0           # all hand-placed flowers
WIDTH_ROOT, WIDTH_PEAK, WIDTH_EXP = 0.12, 0.66, 0.9   # petal width along its length: claw, where it peaks, how late
# a canopy above the near corners, out of frame and invisible to the camera, that shades the near corners.
# Off: it also put the two big near flowers in shade (muddy); the flowers' own shadows darken the corners enough
CANOPY = dict(on=0, height=2.4, leaves=7, length=1.3, width=0.32, seed=4,
              left=(-2.8, -0.15, 0.1, 0.95), right=(0.25, 2.8, 0.1, 1.0))     # x0, x1, y0, y1 of the shaded ground
BLADE = dict(base=(0.30, 0.44, 0.18), trans=(0.68, 0.82, 0.38), trans2=(0.48, 0.64, 0.28), mix=0.7,
             shadow_pass=0.45, shadow_tint=(0.70, 0.85, 0.35))
# near leaves: obj colour R = how far they let light through (0 dark, 1 like a blade). The rim is the thin edge
# letting light through, and only on the side of the leaf that faces up toward the light (baked 'rimside')
LEAF = dict(base_dark=(0.05, 0.08, 0.05), base_lit=(0.26, 0.38, 0.17), base_sky=(0.36, 0.46, 0.26), trans=(0.36, 0.50, 0.16),
            mix_dark=0.03, mix_lit=0.45, sheen=0.0, sheen_tint=(0.98, 0.95, 0.80), sheen_rough=0.25,
            rim_col=(0.92, 0.95, 0.70), rim_w=0.07, rim_amt=1.0, rim_glow=0.35,
            half_col=(0.17, 0.27, 0.12), half_amt=0.7)
BUD = dict(base=(0.30, 0.06, 0.10), trans=(0.78, 0.14, 0.30), mix=0.6, sheen=0.0,
           sheen_tint=(1.0, 0.85, 0.80), sheen_rough=0.25, rim_col=(1.0, 0.90, 0.82), rim_from=0.55, rim_amt=1.3,
           width=1.1)
# the buds: "procedural" (thin petals, like the flowers) or "glb" (the generated plant_alpine_flower_bud model)
BUD_MODEL = "procedural"
TULIP = dict(petals=5, width=0.78, rise=84.0, curl=-22.0, trough=0.25, tip_round=0.55, variant=1.0, thick=0.75, rim=1.0)
GROUND = (0.30, 0.44, 0.16)
FOG = dict(density=0.006, colour=(0.75, 0.85, 0.40), aniso=0.3, size=30.0, height=5.0)   # density<=0: no volume
# the stand behind: few, wide, far blades, softened by a depth blur in the compositor
BG = dict(blades=45, near=7.0, far=30.0, h_min=1.2, h_max=3.2, w_min=0.18, w_max=0.55, seed=7)
BG_BLUR = dict(px=5, near=7.0, far=14.0)      # px at 1316 wide; blur grows from depth near to far (m); px<=0: off
FAR_FLOWERS = dict(count=28, near=5.5, far=12.0, seed=11)
# more of the middle row, seeded: smaller and paler the further they are
MIDDLE_EXTRA = dict(count=16, seed=33, x=(100, 570), y=(135, 215), d=(4.0, 7.5), r=(30, 16))
# Eevee compensation: the same scene, but Eevee gathers less light through translucent surfaces from the
# world and its shadow maps don't carry the petals' colour; these gains close the gap (applied only for eevee)
EEVEE = dict(sky_gain=3.6, back_gain=2.5, shadow_pass_mul=0.85, fog_gain=1.0, sun_gain=1.1, exposure=0.0,
             # Eevee's shadows are not tinted by the petals, so the greens don't need the extra green that
             # Cycles needs under rose-filtered light
             calyx_trans=(0.58, 0.72, 0.28), stem_trans=(0.72, 0.80, 0.36), overlap=0.7,
             leaf_rim_amt=0.45)
THICKNESS = 0.0              # material output Thickness (m); 0 = leave Eevee's default
KUWAHARA = 6                # px at 1316 wide; 0 = off
KUWAHARA_SHARP = 0.6
BLOOM = 0.0
# ================================================================

ap = argparse.ArgumentParser()
ap.add_argument("--out", default=os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", "..", "Logs", "previews", "study_backlit")))
ap.add_argument("--tag", default="")
ap.add_argument("--blend", default="")
ap.add_argument("--no-render", action="store_true")
ap.add_argument("--set", action="append", default=[], metavar="NAME=VALUE")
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
            raise SystemExit(f"[study] --set: no LOOK dict called {_d}")
        if _key not in globals()[_d]:
            raise SystemExit(f"[study] --set: {_d} has no key {_key}")
        globals()[_d][_key] = _val
    else:
        if not _k.isupper() or _k not in globals():
            raise SystemExit(f"[study] --set: no LOOK value called {_k}")
        globals()[_k] = _val
    print(f"[study] {_k} = {_val!r}")
if str(ENGINE).lower().startswith("eevee"):
    SKY["light"] *= EEVEE["sky_gain"]
    SKY["back"] *= EEVEE["back_gain"]
    for _dd in (PETAL, STEM, BLADE):
        _dd["shadow_pass"] = min(0.95, _dd["shadow_pass"] * EEVEE["shadow_pass_mul"])
    FOG["density"] *= EEVEE["fog_gain"]
    SUN["strength"] *= EEVEE["sun_gain"]
    EXPOSURE += EEVEE["exposure"]
    CALYX["trans"] = EEVEE["calyx_trans"]
    STEM["trans"] = EEVEE["stem_trans"]
    PETAL["overlap"] = EEVEE["overlap"]
    LEAF["rim_amt"] = EEVEE["leaf_rim_amt"]
os.makedirs(args.out, exist_ok=True)
T0 = time.time()

ROOT = os.path.abspath(os.path.join(os.path.dirname(__file__), "..", "..", ".."))
ASSETS = os.path.abspath(os.path.join(ROOT, "..", "..", "01_source", "generated", "assets"))
BUD_GLB = os.path.join(ASSETS, "plant_alpine_flower_bud", "plant_alpine_flower_bud_clean.glb")


def log(*a):
    print(f"[study {time.time() - T0:6.1f}s]", *a, flush=True)


def lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def C(r, g, b, a=1.0):
    return (lin(r), lin(g), lin(b), a)


# ================================================================ the painting's layout (658 x 370 px)
PW, PH = 658.0, 370.0
# flowers: name, x, y (calyx on screen), depth (m), radius (px on screen, ~ one petal), variant 0 coral..1 crimson,
#          face (deg: 0 = axis straight up, 90 = axis points straight away from the camera, so we look up its back),
#          lean (deg, rolls the axis left/right about the view ray), cup (deg the petals rise above the flower's plane)
FLOWERS = [
    ("f1_left_big",     66, 112, 1.15, 120, 0.92, 50, 30, 20),      # big crimson, cut by the frame, opening up-right
    ("f2_right_big",   566, 180, 1.30, 104, 0.70, 55, 25, 18),      # the big rose one, a third of the frame high
    ("f3_topright",    600, 26, 1.70, 82, 0.22, 70, 12, 16),
    ("f12_behind_bud", 190, 150, 2.40, 40, 0.70, 35, -30, 24),
    ("f4_topleft",     205, 60, 2.60, 58, 0.22, 30, -25, 20),       # pale, far, nearly side-on
    ("f5_centre",      276, 148, 2.70, 60, 0.55, 78, 5, 22),        # tipped back: we see its back and calyx
    ("f6_centreR",     424, 128, 2.45, 70, 0.42, 45, -30, 20),
    ("f7_top",         462, 44, 2.90, 50, 0.15, 85, 0, 18),
    ("f8_topR",        528, 82, 3.10, 44, 0.12, 35, 40, 20),
    ("f9_mid",         350, 112, 3.60, 34, 0.30, 60, -15, 24),
    ("f10_topedge",    150, 12, 3.00, 40, 0.20, 50, 20, 20),
    ("f11_rightedge",  648, 100, 2.80, 40, 0.30, 40, 30, 24),
]
# the middle row (small, further): x, y, depth, radius px; orientation and colour are seeded
MIDDLE = [(262, 120, 4.2, 26), (520, 128, 4.4, 24), (90, 168, 4.6, 22), (612, 170, 4.4, 22), (170, 185, 5.0, 24), (232, 178, 5.2, 24), (300, 188, 4.8, 26), (338, 194, 4.5, 30), (410, 197, 4.8, 28),
          (452, 168, 5.5, 22), (365, 216, 6.0, 18), (205, 215, 6.5, 16), (118, 190, 5.0, 18), (494, 152, 5.0, 20),
          (374, 160, 5.6, 18)]
# buds: name, x, y (middle of the bud), depth, height px, tilt in screen (deg, + leans right), shade 0..1
BUDS = [
    ("b1_upperleft",   95, 140, 0.78, 100, -25, 1.0),
    ("b2_lowerleft",   85, 288, 0.70, 88, 22, 1.0),
    ("b3_right",      507, 286, 1.00, 90, -10, 0.8),
    ("b4_corner",     598, 345, 0.72, 100, 5, 1.0),
    ("b5_small",      176, 184, 2.4, 22, 8, 0.6),
    ("b6_rightedge",  648, 238, 1.10, 36, -10, 0.8),
]
# near leaves: name, spine [(x, y, depth)], width px, light (0 dark .. 1 lit), twist deg, fold, roll[, up]
#   up (optional): turns the leaf's face from the camera toward the sky (0 = faces the camera)
#   fold: the V of the midrib (edges rise by fold x half-width); roll: the edges curl over (s^3)
LEAVES = [
    ("l_bottom_arc", [(40, 385, 0.80), (110, 262, 0.90), (250, 292, 0.92), (420, 318, 0.97), (560, 330, 1.0),
                      (700, 346, 1.05)], 110, 1.8, 10, 0.3, 0.15, 1.6),
    ("l_bottom_under", [(90, 405, 0.80), (300, 362, 0.85), (500, 370, 0.90), (690, 398, 0.92)], 64, 0.4, 30, 0.3, 0.1),
    ("l_left_upper", [(-14, 230, 0.70), (2, 140, 0.72), (24, -15, 0.76)], 34, 0.25, 15, 0.3, 0.1),
    ("l_left_lower", [(-15, 380, 0.62), (30, 270, 0.62), (80, 200, 0.66), (130, 160, 0.70)], 62, 0.0, 25, 0.35, 0.15),
    ("l_left_under_bud", [(-5, 330, 0.66), (70, 252, 0.66), (175, 214, 0.70)], 44, 0.0, 35, 0.4, 0.2),
    ("l_left_bottom", [(-10, 380, 0.60), (80, 340, 0.60), (200, 385, 0.62)], 56, 0.0, 30, 0.3, 0.1),
    ("l_topleft_blade", [(-18, 150, 0.95), (2, 70, 0.95), (30, -12, 0.98)], 40, 0.6, 15, 0.3, 0.1),
    ("l_bottom_left_fill", [(40, 410, 0.70), (140, 335, 0.72), (270, 305, 0.80)], 64, 0.1, 20, 0.4, 0.15),
    ("l_topleft_corner", [(-20, 90, 0.80), (30, 40, 0.80), (95, -15, 0.82)], 46, 0.55, 20, 0.4, 0.1),
    ("l_topleft_lit", [(130, 104, 0.95), (160, 82, 0.95), (196, 70, 0.98)], 30, 0.8, 25, 0.35, 0.1),
    ("l_right_low", [(520, 375, 0.80), (600, 270, 0.80), (672, 220, 0.82)], 64, 0.0, 25, 0.35, 0.15),
    ("l_right_back", [(672, 335, 0.95), (626, 285, 0.95), (560, 252, 0.98)], 38, 0.05, 30, 0.3, 0.1),
    ("l_right_mid", [(548, 262, 1.10), (604, 246, 1.10), (668, 262, 1.12)], 30, 0.05, 20, 0.3, 0.1),
    ("l_mid_dark", [(410, 276, 0.90), (456, 300, 0.90), (506, 332, 0.92)], 24, 0.05, 25, 0.3, 0.1),
]
# a few broad, soft, lit leaf-blades standing in the middle distance: x (foot), depth, width px, top y px, lean px
MID_BLADES = [(225, 3.2, 24, 140, 6), (372, 3.4, 28, 172, -4), (455, 3.0, 18, 205, 3), (540, 2.9, 22, 150, -6),
              (150, 3.6, 18, 168, 4), (300, 3.8, 20, 205, -3), (610, 3.3, 22, 120, -8)]

# ================================================================ scene
bpy.ops.wm.read_factory_settings(use_empty=True)
scene = bpy.context.scene
cam_data = bpy.data.cameras.new("camera")
cam_data.sensor_fit = "HORIZONTAL"
cam_data.sensor_width = 36.0
cam_data.lens = CAM["lens"]
cam_data.clip_start = 0.02
cam_data.clip_end = 500.0
cam = bpy.data.objects.new("camera", cam_data)
scene.collection.objects.link(cam)
scene.camera = cam
pitch = math.radians(CAM["pitch"])
CAM_POS = Vector((0.0, 0.0, CAM["z"]))
FWD = Vector((0.0, math.cos(pitch), math.sin(pitch)))
RIGHT = Vector((1.0, 0.0, 0.0))
UP = RIGHT.cross(FWD).normalized()
if UP.z < 0:
    UP = -UP
cam.location = CAM_POS
cam.rotation_euler = FWD.to_track_quat("-Z", "Y").to_euler()
TAN_W = 18.0 / CAM["lens"]
TAN_H = TAN_W * PH / PW
_az, _el = math.radians(SUN["az"]), math.radians(SUN["el"])
TO_SUN = Vector((math.sin(_az) * math.cos(_el), math.cos(_az) * math.cos(_el), math.sin(_el)))


def screen(x, y, d):
    """painting pixel (x, y) at depth d along the camera's forward -> world point"""
    sx = (x / PW - 0.5) * 2.0 * TAN_W
    sy = (0.5 - y / PH) * 2.0 * TAN_H
    return CAM_POS + FWD * d + RIGHT * (sx * d) + UP * (sy * d)


def px2m(px, d):
    return px / PW * 2.0 * TAN_W * d


def to_cam_dir(p):
    return (CAM_POS - p).normalized()


def smoothstep(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ---------------------------------------------------------------- mesh builder
class MB:
    """quads with UVs, material indices and per-vertex float attributes (attrs: name -> flat list)"""

    def __init__(self):
        self.v, self.f, self.uv, self.mi = [], [], [], []
        self.attrs = {}

    def grid(self, pts, uvs, mat, attrs=None):
        """pts: list of rows (each a list of Vector), uvs same shape; attrs: {name: rows of floats}"""
        nr, nc = len(pts), len(pts[0])
        base = len(self.v)
        for name in set(self.attrs) | set(attrs or {}):
            lst = self.attrs.setdefault(name, [0.0] * base)
            if attrs and name in attrs:
                for r in range(nr):
                    lst.extend(attrs[name][r])
            else:
                lst.extend([0.0] * (nr * nc))
        for r in range(nr):
            self.v.extend(pts[r])
        for r in range(nr - 1):
            for c in range(nc - 1):
                a = base + r * nc + c
                self.f.append((a, a + 1, a + nc + 1, a + nc))
                self.uv.append((uvs[r][c], uvs[r][c + 1], uvs[r + 1][c + 1], uvs[r + 1][c]))
                self.mi.append(mat)

    def build(self, name, mats, colour=(0, 0, 0, 1), smooth=True):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        uvl = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            for li, uvv in zip(poly.loop_indices, self.uv[poly.index]):
                uvl.data[li].uv = uvv
        me.polygons.foreach_set("material_index", self.mi)
        me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
        for an, vals in self.attrs.items():
            if any(v > 0 for v in vals):
                at = me.attributes.new(an, "FLOAT", "POINT")
                at.data.foreach_set("value", vals)
        for m in mats:
            me.materials.append(m)
        me.update()
        ob = bpy.data.objects.new(name, me)
        ob.color = colour
        scene.collection.objects.link(ob)
        return ob


def frame_from_axis(n, spin):
    n = n.normalized()
    a = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
    x = (a - n * a.dot(n)).normalized()
    y = n.cross(x)
    cs, sn = math.cos(spin), math.sin(spin)
    x2 = x * cs + y * sn
    y2 = n.cross(x2)
    return x2, y2, n


def width_profile(t):
    return WIDTH_ROOT + (1.0 - WIDTH_ROOT) * math.sin(0.5 * math.pi * min(t / WIDTH_PEAK, 1.0)) ** WIDTH_EXP


def petal(mb, centre, X, Y, N, phi, L, W, cup, curl, trough, notch, rnd, mat, nt=12, ns=6, lift=0.0, tip_round=None,
          twist=None, under_fn=None, sweep=0.0):
    """one thin, curved petal. U along the petal (0 root .. 1 tip), V across (0..1).
    curl: degrees the petal bends along its length (+ up, - droops); twist: degrees it turns about its own axis.
    under_fn(polar angle, radius) -> 0..1: how much of this point lies under a neighbouring petal (baked for Eevee)
    sweep: the petal bends sideways (fraction of its length at the tip); 'rimside' = 1 when it faces the sun"""
    rad = X * math.cos(phi) + Y * math.sin(phi)
    side = N.cross(rad)
    rs = smoothstep(-0.1, 0.4, rad.dot(TO_SUN))
    th0 = math.radians(cup)
    k = math.radians(curl) / max(L, 1e-6)
    tw = math.tan(math.radians(twist if twist is not None else rnd.uniform(-10, 10)))
    rows, uvs, unders = [], [], []
    for i in range(nt + 1):
        t = i / nt
        row, urow, unrow = [], [], []
        for j in range(ns + 1):
            s = -1.0 + 2.0 * j / ns
            ls = 1.0 - (FLOWER["tip_round"] if tip_round is None else tip_round) * s ** 2 \
                - notch * math.exp(-((abs(s) - 0.36) / 0.20) ** 2) * (t ** 6)
            a = t * L * ls
            if abs(k) > 1e-6:
                x = (math.sin(th0 + k * a) - math.sin(th0)) / k
                z = (math.cos(th0) - math.cos(th0 + k * a)) / k
            else:
                x, z = a * math.cos(th0), a * math.sin(th0)
            w = W * width_profile(t)
            y = s * w * 0.5
            th = th0 + k * a
            nx, nz = -math.sin(th), math.cos(th)
            off = trough * w * s * s + tw * y * min(1.0, t * 1.5) + lift
            p = centre + rad * (x + nx * off) + side * (y + sweep * L * t * t) + N * (z + nz * off)
            row.append(p)
            urow.append((t, (s + 1.0) * 0.5))
            unrow.append(under_fn(phi + math.atan2(y, x), math.hypot(x, y)) if under_fn else 0.0)
        rows.append(row)
        uvs.append(urow)
        unders.append(unrow)
    mb.grid(rows, uvs, mat, {"under": unders, "rimside": [[rs] * (ns + 1) for _ in range(nt + 1)]})


def tube(mb, pts, radii, mat, sides=8, v_scale=1.0):
    """a tube through pts (list of Vector) with radii; U around, V along"""
    rows, uvs = [], []
    n = len(pts)
    prev_side = None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        if prev_side is None:
            a = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 1, 0))
            prev_side = (a - t * a.dot(t)).normalized()
        sx = (prev_side - t * prev_side.dot(t)).normalized()
        prev_side = sx
        sy = t.cross(sx)
        row, urow = [], []
        for j in range(sides + 1):
            ang = 2 * math.pi * j / sides
            row.append(p + (sx * math.cos(ang) + sy * math.sin(ang)) * radii[i])
            urow.append((j / sides, i / (n - 1) * v_scale))
        rows.append(row)
        uvs.append(urow)
    mb.grid(rows, uvs, mat)


def bezier(p0, p1, p2, p3, n):
    out = []
    for i in range(n + 1):
        t = i / n
        u = 1 - t
        out.append(p0 * u ** 3 + p1 * 3 * u * u * t + p2 * 3 * u * t * t + p3 * t ** 3)
    return out


def ribbon(mb, spine, widths, normal_hint, mat, cup=0.2, twist_deg=0.0, nw=4, fold=0.0, roll=0.0, rimside=False):
    """a leaf or blade: spine points, a width at each, facing roughly normal_hint; U along, V across.
    cup: edges rise by cup*w*s^2; fold: a V at the midrib (edges rise by fold*w*|s|); roll: edges curl (s^3).
    rimside: bake 'rimside' = 1 on the half whose edge points up (toward the light)"""
    rows, uvs, rims = [], [], []
    n = len(spine)
    for i in range(n):
        t = (spine[min(i + 1, n - 1)] - spine[max(i - 1, 0)]).normalized()
        side = t.cross(normal_hint).normalized()
        ang = math.radians(twist_deg) * (i / max(n - 1, 1))
        nrm = side.cross(t).normalized()
        side2 = side * math.cos(ang) + nrm * math.sin(ang)
        nrm2 = side2.cross(t).normalized()
        row, urow, rrow = [], [], []
        for j in range(nw + 1):
            s = -1.0 + 2.0 * j / nw
            w = widths[i] * 0.5
            lift = cup * w * s * s + fold * w * abs(s) + roll * w * s * s * s
            row.append(spine[i] + side2 * (s * w) + nrm2 * lift)
            urow.append((i / (n - 1), (s + 1) * 0.5))
            if rimside:
                up = (side2 * (1.0 if s >= 0 else -1.0)).dot(Vector((0, 0, 1)) * 0.6 + TO_SUN * 0.4)
                rrow.append(smoothstep(-0.05, 0.25, up))
        rows.append(row)
        uvs.append(urow)
        rims.append(rrow)
    mb.grid(rows, uvs, mat, {"rimside": rims} if rimside else None)


def catmull(pts, n):
    P = [pts[0] + (pts[0] - pts[1])] + list(pts) + [pts[-1] + (pts[-1] - pts[-2])]
    out = []
    segs = len(pts) - 1
    for i in range(n + 1):
        f = i / n * segs
        k = min(int(f), segs - 1)
        t = f - k
        p0, p1, p2, p3 = P[k], P[k + 1], P[k + 2], P[k + 3]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                          + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    return out


# ================================================================ materials
def new_mat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    if THICKNESS > 0 and "Thickness" in out.inputs:
        out.inputs["Thickness"].default_value = THICKNESS
    m.use_backface_culling = False
    for attr, val in (("surface_render_method", "DITHERED"), ("use_transparent_shadow", True),
                      ("thickness_mode", "SLAB")):
        try:
            setattr(m, attr, val)
        except Exception as e:
            log("material option", attr, e)
    return m, nt, out


class NB:
    def __init__(self, nt):
        self.nt = nt

    def n(self, typ, **inputs):
        node = self.nt.nodes.new(typ)
        for k, v in inputs.items():
            self.set(node.inputs[k], v)
        return node

    def set(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.nt.links.new(v, sock)
        else:
            sock.default_value = v

    def math(self, op, a, b=None, clamp=False):
        node = self.nt.nodes.new("ShaderNodeMath")
        node.operation = op
        node.use_clamp = clamp
        self.set(node.inputs[0], a)
        if b is not None:
            self.set(node.inputs[1], b)
        return node.outputs[0]

    def mix(self, fac, a, b, blend="MIX"):
        node = self.nt.nodes.new("ShaderNodeMix")
        node.data_type = "RGBA"
        node.blend_type = blend
        self.set(node.inputs[0], fac)
        self.set(node.inputs[6], a)
        self.set(node.inputs[7], b)
        return node.outputs[2]

    def smooth(self, x, a, b):
        node = self.nt.nodes.new("ShaderNodeMapRange")
        node.interpolation_type = "SMOOTHSTEP"
        self.set(node.inputs[0], x)
        node.inputs[1].default_value = a
        node.inputs[2].default_value = b
        return node.outputs[0]

    def attr(self, name):
        node = self.nt.nodes.new("ShaderNodeAttribute")
        node.attribute_name = name
        return node.outputs["Fac"]

    def shadow_pass(self, shader, amount, tint):
        """let some light through for shadow rays: a thin petal's shadow is coloured and partial"""
        if amount <= 0:
            return shader
        lp = self.nt.nodes.new("ShaderNodeLightPath")
        tr = self.n("ShaderNodeBsdfTransparent", Color=tint)
        fac = self.math("MULTIPLY", lp.outputs["Is Shadow Ray"], amount)
        mx = self.n("ShaderNodeMixShader", Fac=fac)
        self.nt.links.new(shader, mx.inputs[1])
        self.nt.links.new(tr.outputs[0], mx.inputs[2])
        return mx.outputs[0]


def thin_mix(nb, base, trans, mix):
    d = nb.n("ShaderNodeBsdfDiffuse", Color=base)
    t = nb.n("ShaderNodeBsdfTranslucent", Color=trans)
    m = nb.n("ShaderNodeMixShader", Fac=mix)
    nb.nt.links.new(d.outputs[0], m.inputs[1])
    nb.nt.links.new(t.outputs[0], m.inputs[2])
    return m.outputs[0]


def mat_petal():
    m, nt, out = new_mat("petal")
    nb = NB(nt)
    uv = nb.n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    sep = nb.n("ShaderNodeSeparateXYZ", Vector=uv.outputs[0])
    t, v = sep.outputs[0], sep.outputs[1]
    oi = nb.n("ShaderNodeObjectInfo")
    sepc = nb.n("ShaderNodeSeparateColor", Color=oi.outputs["Color"])
    variant = sepc.outputs[0]
    thick = sepc.outputs[1]          # obj colour G: a thicker petal (a bud) lets less light through
    rimboost = sepc.outputs[2]       # obj colour B: a stronger rim (the buds' rose edge)
    across = nb.math("ABSOLUTE", nb.math("SUBTRACT", nb.math("MULTIPLY", v, 2.0), 1.0))
    coralness = nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", variant, PETAL["crimson_pale"]))
    tipf = nb.math("MULTIPLY", nb.smooth(t, PETAL["tip_from"], 1.0), PETAL["tip_amt"])
    tipf = nb.math("MULTIPLY", tipf, coralness)
    rimf = nb.math("MULTIPLY", nb.smooth(across, 1.0 - PETAL["rim_w"], 1.0), PETAL["rim_amt"])
    rimf = nb.math("MULTIPLY", rimf, nb.smooth(t, 0.15, 0.5))
    rimf = nb.math("MINIMUM", nb.math("MULTIPLY", rimf, nb.math("ADD", 1.0, nb.math("MULTIPLY", rimboost, 1.5))), 1.0)
    rootf = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smooth(t, 0.0, PETAL["root_len"])), PETAL["root_amt"])
    rim_col = nb.mix(nb.smooth(variant, 0.4, 1.0), C(*PETAL["rim"]), C(*PETAL["rim_crimson"]))

    def colour(coral, rose, crimson):
        c = nb.mix(nb.smooth(variant, 0.0, 0.5), C(*coral), C(*rose))
        c = nb.mix(nb.smooth(variant, 0.5, 1.0), c, C(*crimson))
        c = nb.mix(tipf, c, C(*PETAL["tip"]))
        c = nb.mix(rimf, c, rim_col)
        c = nb.mix(rootf, c, C(*PETAL["root"]))
        if PETAL["vein"] > 0:
            veinf = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smooth(across, 0.0, 0.16)), PETAL["vein"])
            veinf = nb.math("MULTIPLY", veinf, nb.math("SUBTRACT", 1.0, nb.smooth(t, 0.55, 0.95)))
            c = nb.mix(veinf, c, C(*PETAL["root"]))
        return c

    trans = colour(PETAL["trans_coral"], PETAL["trans_rose"], PETAL["trans_crimson"])
    thick = nb.math("MULTIPLY", thick, nb.math("SUBTRACT", 1.0, rimf))     # the thin rim stays thin
    trans = nb.mix(thick, trans, nb.mix(1.0, trans, C(*PETAL["thick_col"]), blend="MULTIPLY"))
    if PETAL["overlap"] > 0:
        # Eevee only: the light that reached this petal through the one above it, baked as the 'under' attribute
        # (Cycles computes this itself; Eevee's shadow maps can't separate two petals millimetres apart)
        ovf = nb.math("MULTIPLY", nb.attr("under"), PETAL["overlap"])
        trans = nb.mix(ovf, trans, nb.mix(1.0, trans, C(*PETAL["overlap_col"]), blend="MULTIPLY"))
    sh = thin_mix(nb, colour(PETAL["base_coral"], PETAL["base_rose"], PETAL["base_crimson"]), trans, PETAL["mix"])
    if PETAL["rim_glow"] > 0:
        # the one painted term: a thin rose line on the light-facing edge of the buds' petals (B channel = buds only)
        gl = nb.math("MULTIPLY", nb.math("MULTIPLY", nb.smooth(across, 1.0 - PETAL["rim_w"] * 0.6, 1.0), rimboost), nb.attr("rimside"))
        gl = nb.math("MULTIPLY", nb.math("MULTIPLY", gl, nb.smooth(t, 0.3, 0.6)), PETAL["rim_glow"])
        em = nb.n("ShaderNodeEmission", Color=C(*PETAL["rim_crimson"]), Strength=gl)
        ad = nb.n("ShaderNodeAddShader")
        nt.links.new(sh, ad.inputs[0])
        nt.links.new(em.outputs[0], ad.inputs[1])
        sh = ad.outputs[0]
    sh = nb.shadow_pass(sh, PETAL["shadow_pass"], C(*PETAL["shadow_tint"]))
    nt.links.new(sh, out.inputs["Surface"])
    return m


def mat_simple(name, base, trans, mix, shadow=0.0, tint=(1, 1, 1)):
    m, nt, out = new_mat(name)
    nb = NB(nt)
    sh = thin_mix(nb, C(*base), C(*trans), mix)
    sh = nb.shadow_pass(sh, shadow, C(*tint))
    nt.links.new(sh, out.inputs["Surface"])
    return m


def mat_blade():
    m, nt, out = new_mat("blade")
    nb = NB(nt)
    uv = nb.n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    sep = nb.n("ShaderNodeSeparateXYZ", Vector=uv.outputs[0])
    tr = nb.mix(nb.attr("rnd"), C(*BLADE["trans"]), C(*BLADE["trans2"]))
    # darker at the foot of the blade (the stand is dense down there)
    foot = nb.math("SUBTRACT", 1.0, nb.smooth(sep.outputs[0], 0.0, 0.5))
    tr = nb.mix(nb.math("MULTIPLY", foot, 0.5), tr, C(0.25, 0.38, 0.10))
    sh = thin_mix(nb, C(*BLADE["base"]), tr, BLADE["mix"])
    sh = nb.shadow_pass(sh, BLADE["shadow_pass"], C(*BLADE["shadow_tint"]))
    nt.links.new(sh, out.inputs["Surface"])
    return m


def principled_rim(nb, base, sheen, tint, rough):
    p = nb.n("ShaderNodeBsdfPrincipled")
    nb.set(p.inputs["Base Color"], base)
    p.inputs["Roughness"].default_value = 1.0
    p.inputs["Specular IOR Level"].default_value = 0.0
    p.inputs["Sheen Weight"].default_value = sheen
    p.inputs["Sheen Tint"].default_value = tint
    p.inputs["Sheen Roughness"].default_value = rough
    return p.outputs[0]


def mat_leaf():
    m, nt, out = new_mat("leaf")
    nb = NB(nt)
    oi = nb.n("ShaderNodeObjectInfo")
    sepc = nb.n("ShaderNodeSeparateColor", Color=oi.outputs["Color"])
    lit = sepc.outputs[0]
    uv = nb.n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    sep = nb.n("ShaderNodeSeparateXYZ", Vector=uv.outputs[0])
    across = nb.math("ABSOLUTE", nb.math("SUBTRACT", nb.math("MULTIPLY", sep.outputs[1], 2.0), 1.0))
    base = nb.mix(nb.math("MINIMUM", lit, 1.0), C(*LEAF["base_dark"]), C(*LEAF["base_lit"]))
    # light > 1: a paler, sunnier leaf face (the big bottom leaf that faces the sky)
    base = nb.mix(nb.math("MAXIMUM", nb.math("SUBTRACT", lit, 1.0), 0.0), base, C(*LEAF["base_sky"]))
    # a lighter band either side of the midrib (the painting's leaves have a soft lighter fold)
    drift = nb.math("MULTIPLY", nb.smooth(across, 0.1, 0.6), nb.math("MULTIPLY", nb.math("MINIMUM", lit, 1.0), 0.3))
    base = nb.mix(drift, base, C(0.18, 0.28, 0.13))
    # the half of the fold that turns up to the sky is lighter than the half that turns down (baked 'rimside')
    halff = nb.math("MULTIPLY", nb.attr("rimside"), nb.math("MULTIPLY", nb.smooth(across, 0.02, 0.25), LEAF["half_amt"]))
    base = nb.mix(halff, base, C(*LEAF["half_col"]))
    pr = principled_rim(nb, base, LEAF["sheen"], C(*LEAF["sheen_tint"]), LEAF["sheen_rough"])
    # the thin edge lets light through: a narrow band, only on the edge that faces up to the light
    edgef = nb.math("MULTIPLY", nb.smooth(across, 1.0 - LEAF["rim_w"], 1.0), LEAF["rim_amt"])
    edgef = nb.math("MULTIPLY", edgef, nb.smooth(sep.outputs[0], 0.05, 0.25))
    edgef = nb.math("MULTIPLY", edgef, nb.attr("rimside"))
    tl = nb.n("ShaderNodeBsdfTranslucent", Color=nb.mix(edgef, C(*LEAF["trans"]), C(*LEAF["rim_col"])))
    mixf = nb.n("ShaderNodeMapRange", Value=nb.math("MINIMUM", lit, 1.0))
    mixf.inputs[3].default_value = LEAF["mix_dark"]
    mixf.inputs[4].default_value = LEAF["mix_lit"]
    mixe = nb.math("ADD", mixf.outputs[0], nb.math("MULTIPLY", edgef, nb.math("SUBTRACT", 1.0, mixf.outputs[0])), clamp=True)
    ms = nb.n("ShaderNodeMixShader", Fac=mixe)
    nt.links.new(pr, ms.inputs[1])
    nt.links.new(tl.outputs[0], ms.inputs[2])
    sh = ms.outputs[0]
    if LEAF["rim_glow"] > 0:
        # the one painted term: a ~2 px cream line on the light-facing edge (the painting's rim), not a fill
        gl = nb.math("MULTIPLY", nb.math("MULTIPLY", nb.smooth(across, 1.0 - LEAF["rim_w"] * 0.5, 1.0), nb.attr("rimside")),
                     nb.math("MULTIPLY", nb.smooth(sep.outputs[0], 0.08, 0.3), LEAF["rim_glow"]))
        em = nb.n("ShaderNodeEmission", Color=C(*LEAF["rim_col"]), Strength=gl)
        ad = nb.n("ShaderNodeAddShader")
        nt.links.new(sh, ad.inputs[0])
        nt.links.new(em.outputs[0], ad.inputs[1])
        sh = ad.outputs[0]
    nt.links.new(sh, out.inputs["Surface"])
    return m


def mat_bud():
    m, nt, out = new_mat("bud")
    nb = NB(nt)
    oi = nb.n("ShaderNodeObjectInfo")
    sepc = nb.n("ShaderNodeSeparateColor", Color=oi.outputs["Color"])
    shade = sepc.outputs[0]
    base = nb.mix(shade, C(0.55, 0.12, 0.22), C(*BUD["base"]))
    pr = principled_rim(nb, base, BUD["sheen"], C(*BUD["sheen_tint"]), BUD["sheen_rough"])
    lw = nb.n("ShaderNodeLayerWeight", Blend=0.5)
    rimf = nb.math("MULTIPLY", nb.smooth(lw.outputs["Facing"], BUD["rim_from"], 1.0), BUD["rim_amt"])
    tl = nb.n("ShaderNodeBsdfTranslucent", Color=nb.mix(rimf, C(*BUD["trans"]), C(*BUD["rim_col"])))
    mixb = nb.math("ADD", BUD["mix"], nb.math("MULTIPLY", rimf, 1.0 - BUD["mix"]), clamp=True)
    ms = nb.n("ShaderNodeMixShader", Fac=mixb)
    nt.links.new(pr, ms.inputs[1])
    nt.links.new(tl.outputs[0], ms.inputs[2])
    nt.links.new(ms.outputs[0], out.inputs["Surface"])
    return m


M_PETAL = mat_petal()
M_CALYX = mat_simple("calyx", CALYX["base"], CALYX["trans"], CALYX["mix"])
M_STEM = mat_simple("stem", STEM["base"], STEM["trans"], STEM["mix"], STEM["shadow_pass"], STEM["shadow_tint"])
M_BLADE = mat_blade()
M_LEAF = mat_leaf()
M_BUD = mat_bud()
M_GROUND = mat_simple("ground", GROUND, (0.2, 0.3, 0.1), 0.0)


# ================================================================ flowers
def build_flower(name, centre, axis, R, variant, cup, rnd, stem_r=None, ground_z=None):
    """a cosmos: 5-8 broad petals, every one with its own length, width, rise, twist and bend"""
    F = FLOWER
    if ground_z is None:
        ground_z = SINK
    mb = MB()
    X, Y, N = frame_from_axis(axis, rnd.random() * math.tau)
    npet = rnd.randint(F["petals"][0], F["petals"][1])
    W0 = R * rnd.uniform(F["width"][0], F["width"][1])
    order = list(range(npet))
    rnd.shuffle(order)                   # which petal lies over which
    nbig = rnd.randint(F["big_n"][0], F["big_n"][1])
    sweep = rnd.uniform(F["sweep"][0], F["sweep"][1]) * rnd.choice((-1, 1))   # the whole flower leans one way
    P = []
    for i in range(npet):
        rise = cup + rnd.uniform(-F["rise_rnd"], F["rise_rnd"])
        curl = rnd.uniform(F["curl"][0], F["curl"][1])
        if rnd.random() < F["droop_p"]:
            rise -= F["droop"]
            curl = -abs(curl)
        P.append(dict(phi=(i + rnd.uniform(-F["phi_rnd"], F["phi_rnd"])) / npet * math.tau,
                      L=R * (1.0 + rnd.uniform(-F["len_rnd"], F["len_rnd"])),
                      W=W0 * (1.0 + rnd.uniform(-F["width_rnd"], F["width_rnd"])),
                      cup=rise, curl=curl, twist=rnd.uniform(-F["twist_rnd"], F["twist_rnd"]),
                      trough=rnd.uniform(F["trough"][0], F["trough"][1]),
                      notch=rnd.uniform(F["notch"][0], F["notch"][1]), layer=order[i],
                      sweep=sweep * rnd.uniform(0.5, 1.2)))
    # two or three big petals in front, the rest smaller and under them
    for q in P:
        big = q["layer"] >= npet - nbig
        q["L"] *= F["big_scale"] if big else F["small_scale"]
        q["W"] *= F["big_scale"] ** 0.5 if big else F["small_scale"] ** 0.5

    def under_of(i):
        # a petal is 'under' where a petal with a higher layer covers it (seen along the axis)
        tops = [q for q in P if q["layer"] > P[i]["layer"]]
        if not tops:
            return None

        def fn(ang, rho):
            best = 0.0
            for q in tops:
                tq = rho / max(q["L"] * max(math.cos(math.radians(q["cup"])), 0.2), 1e-6)
                if tq > 0.98 or rho <= 1e-6:
                    continue
                hs = math.atan2(q["W"] * width_profile(tq) * 0.5, rho)
                d = abs((ang - q["phi"] + math.pi) % math.tau - math.pi)
                e = min(1.0, max(0.0, (hs - d) / max(0.15 * hs, 1e-6)))
                best = max(best, e * e * (3 - 2 * e))
            return best
        return fn

    for i, q in enumerate(P):
        petal(mb, centre + N * (0.004 * R * q["layer"]), X, Y, N, q["phi"], q["L"], q["W"], q["cup"], q["curl"],
              q["trough"], q["notch"], rnd, 0, twist=q["twist"], under_fn=under_of(i), sweep=q["sweep"])
    # the green star under the petals (sepals) and the little receptacle
    nsep = 7
    for i in range(nsep):
        phi = (i + 0.5) / nsep * math.tau
        petal(mb, centre - N * 0.02 * R, X, Y, N, phi, R * 0.18, R * 0.05, cup - 20, -10, 0.0, 0.0, rnd, 1,
              nt=4, ns=2, twist=0.0)
    rec = [centre - N * (0.02 * R + 0.06 * R * k / 4) for k in range(5)]
    tube(mb, rec, [R * (0.05 - 0.015 * k / 4) for k in range(5)], 1, sides=8)
    ob = mb.build(name, [M_PETAL, M_CALYX], colour=(variant, 0, 0, 1))
    # stem: from under the calyx down to the ground, thick at the foot
    sm = MB()
    top = centre - N * 0.10 * R
    foot = Vector((top.x + rnd.uniform(-0.1, 0.1) * (top.z), top.y - 0.08 * top.z, ground_z))
    h = top.z - ground_z
    pts = bezier(top, top - N * 0.12 * h, foot + Vector((rnd.uniform(-0.05, 0.05) * h, 0, 0.5 * h)), foot, 14)
    r0 = stem_r if stem_r else R * STEM_R
    stem(sm, pts, [r0 * (1.0 + 1.0 * k / 14) for k in range(15)])
    sob = sm.build(name + "_stem", [M_STEM])
    return ob, sob


def stem(mb, pts, radii):
    """a stem as a rounded ribbon turned to the camera: a closed tube would shadow its own translucency"""
    mid = pts[len(pts) // 2]
    ribbon(mb, pts, [2 * r for r in radii], to_cam_dir(mid), 0, cup=STEM_CUP, nw=4)


def flower_axis(p, face, lean):
    away = -to_cam_dir(p)
    a = math.radians(face)
    # face 0: straight up; face 90: points away from the camera along the view ray (we look up its back)
    ax = Vector((0, 0, 1)) * math.cos(a) + away * math.sin(a)
    if abs(lean) > 0:          # roll around the view direction: the flower tips to one side
        ax = Matrix.Rotation(math.radians(lean), 3, away) @ ax
    if ax.z < 0.05:
        ax.z = 0.05
    return ax.normalized()


rnd = random.Random(5)
for (nm, x, y, d, Rpx, var, face, lean, cup) in FLOWERS:
    p = screen(x, y, d)
    R = px2m(Rpx, d) * FLOWER_SCALE
    build_flower(nm, p, flower_axis(p, face, lean), R, var, cup, rnd)
rm = random.Random(21)
for i, (x, y, d, Rpx) in enumerate(MIDDLE):
    p = screen(x, y, d)
    build_flower(f"m{i:02d}", p, flower_axis(p, rm.uniform(30, 85), rm.uniform(-35, 35)), px2m(Rpx, d) * MIDDLE_SCALE,
                 rm.uniform(0.0, 0.3), rm.uniform(14, 26), rm, stem_r=px2m(Rpx, d) * 0.07)

rx = random.Random(MIDDLE_EXTRA["seed"])
for i in range(MIDDLE_EXTRA["count"]):
    d = rx.uniform(*MIDDLE_EXTRA["d"])
    f = (d - MIDDLE_EXTRA["d"][0]) / (MIDDLE_EXTRA["d"][1] - MIDDLE_EXTRA["d"][0])
    Rpx = MIDDLE_EXTRA["r"][0] + (MIDDLE_EXTRA["r"][1] - MIDDLE_EXTRA["r"][0]) * f
    p = screen(rx.uniform(*MIDDLE_EXTRA["x"]), rx.uniform(*MIDDLE_EXTRA["y"]), d)
    build_flower(f"mx{i:02d}", p, flower_axis(p, rx.uniform(30, 85), rx.uniform(-35, 35)), px2m(Rpx, d) * 1.2,
                 rx.uniform(0.0, 0.35) * (1.0 - f), rx.uniform(14, 26), rx, stem_r=px2m(Rpx, d) * 0.07)

# far flowers to fill the glow (seeded, not hand placed)
rf = random.Random(FAR_FLOWERS["seed"])
for i in range(FAR_FLOWERS["count"]):
    d = rf.uniform(FAR_FLOWERS["near"], FAR_FLOWERS["far"])
    x = rf.uniform(60, 600)
    y = rf.uniform(165, 240)
    p = screen(x, y, d)
    if p.z < 0.35:
        continue
    R = rf.uniform(0.15, 0.25)
    build_flower(f"far_{i:02d}", p, flower_axis(p, rf.uniform(30, 85), rf.uniform(-35, 35)), R,
                 rf.uniform(0.0, 0.25), 20, rf, stem_r=0.016)
log("flowers built")

# ================================================================ buds
BUD_MESH = None
if BUD_MODEL != "procedural" and os.path.exists(BUD_GLB):
    before = set(bpy.data.objects)
    bpy.ops.import_scene.gltf(filepath=BUD_GLB)
    new = [o for o in bpy.data.objects if o not in before and o.type == "MESH"]
    for o in [o for o in bpy.data.objects if o not in before and o.type != "MESH"]:
        bpy.data.objects.remove(o)
    if new:
        bpy.ops.object.select_all(action="DESELECT")
        for o in new:
            o.select_set(True)
        bpy.context.view_layer.objects.active = new[0]
        if len(new) > 1:
            bpy.ops.object.join()
        src = bpy.context.view_layer.objects.active
        bpy.ops.object.transform_apply(location=True, rotation=True, scale=True)
        BUD_MESH = src.data
        BUD_MESH.materials.clear()
        BUD_MESH.materials.append(M_BUD)
        for poly in BUD_MESH.polygons:
            poly.use_smooth = True
            poly.material_index = 0
        zs = [v.co.z for v in BUD_MESH.vertices]
        BUD_H = max(zs) - min(zs)
        BUD_Z0 = min(zs)
        bpy.data.objects.remove(src)
        log("bud model", len(BUD_MESH.vertices), "verts, height", round(BUD_H, 3))


def tulip_bud(name, base, axis, H, shade, rnd):
    """a closed bud from the same thin petals: five wide petals stand up and lean in, so they overlap 2-3 deep"""
    mb = MB()
    X, Y, N = frame_from_axis(axis, rnd.random() * math.tau)
    n = TULIP["petals"]
    for i in range(n):
        phi = i / n * math.tau + rnd.uniform(-0.2, 0.2)
        petal(mb, base + N * (0.01 * H * (i % 2)), X, Y, N, phi, H * rnd.uniform(0.92, 1.05), H * TULIP["width"],
              TULIP["rise"] + rnd.uniform(-5, 5), TULIP["curl"], TULIP["trough"], 0.0, rnd, 0, nt=10, ns=6,
              tip_round=TULIP["tip_round"], twist=rnd.uniform(-8, 8))
    for i in range(3):
        phi = (i + 0.3) / 3 * math.tau
        petal(mb, base - N * 0.01 * H, X, Y, N, phi, H * 0.28, H * 0.12, 30, -20, 0.0, 0.0, rnd, 1, nt=4, ns=2,
              twist=0.0)
    return mb.build(name, [M_PETAL, M_CALYX], colour=(TULIP["variant"], TULIP["thick"] * shade, TULIP["rim"], 1))


rbud = random.Random(9)
for (nm, x, y, d, Hpx, tilt, shade) in BUDS:
    p = screen(x, y, d)
    H = px2m(Hpx, d)
    tow = to_cam_dir(p)
    axis = Matrix.Rotation(math.radians(-tilt), 3, -tow) @ Vector((0, 0, 1))
    base = p - axis * (H * 0.5)
    if BUD_MESH is None:
        tulip_bud(nm, base, axis, H, shade, rbud)
    else:
        s = H / BUD_H
        ob = bpy.data.objects.new(nm, BUD_MESH)
        rot = axis.to_track_quat("Z", "Y").to_matrix().to_4x4()
        sc = Matrix.Diagonal((s * BUD["width"], s * BUD["width"], s, 1.0))
        ob.matrix_world = Matrix.Translation(base) @ rot @ sc @ Matrix.Translation((0, 0, -BUD_Z0))
        ob.color = (shade, 0, 0, 1)
        scene.collection.objects.link(ob)
    sm = MB()
    top = base + axis * (0.02 * H)
    foot = Vector((top.x + 0.05, top.y - 0.05, SINK))
    hh = max(top.z + 0.05, 0.05)
    pts = bezier(top, top - axis * 0.3 * hh, foot + Vector((0, 0, 0.4 * hh)), foot, 10)
    stem(sm, pts, [H * 0.07 * (1 + 0.5 * k / 10) for k in range(11)])
    sm.build(nm + "_stem", [M_STEM])
log("buds placed")

# ================================================================ near leaves (hand placed on screen)
for (nm, spine_px, wpx, light, twist, fold, roll, *_up) in LEAVES:
    ctrl = [screen(x, y, d) for (x, y, d) in spine_px]
    sp = catmull(ctrl, 28)
    dmean = sum(d for (_, _, d) in spine_px) / len(spine_px)
    wmax = px2m(wpx, dmean)
    ws = []
    for i in range(len(sp)):
        t = i / (len(sp) - 1)
        # ovate-lanceolate: a short stalk, widest about a third of the way, a long pointed tip
        ws.append(wmax * max(0.015, math.sin(math.pi * min(0.999, (0.04 + 0.96 * t)) ** 0.7) ** 1.2))
    mid = sp[len(sp) // 2]
    mb = MB()
    hint = (to_cam_dir(mid) + Vector((0, 0, _up[0] if _up else 0.0))).normalized()
    ribbon(mb, sp, ws, hint, 0, cup=0.0, twist_deg=twist, nw=8, fold=fold, roll=roll, rimside=True)
    mb.build(nm, [M_LEAF], colour=(light, 0, 0, 1))
log("leaves placed")

# ================================================================ the middle: a few broad lit blades
mb = MB()
rnd_vals = []
for (x, d, wpx, top_y, lean_px) in MID_BLADES:
    foot = screen(x, 185, d)
    foot.z = SINK
    top = screen(x + lean_px, top_y, d)
    w = px2m(wpx, d)
    pts = [foot.lerp(top, k / 8) + Vector((px2m(lean_px, d) * 0.3 * math.sin(math.pi * k / 8), 0, 0)) for k in range(9)]
    widths = [w * (1.0 - 0.8 * (k / 8) ** 2.2) for k in range(9)]
    n0 = len(mb.v)
    ribbon(mb, pts, widths, to_cam_dir(pts[4]), 0, cup=0.35, twist_deg=15, nw=4)
    rnd_vals.extend([0.15] * (len(mb.v) - n0))
# the stand behind: few, wide, far, soft
rb = np.random.default_rng(BG["seed"])
for i in range(BG["blades"]):
    d = BG["near"] + (BG["far"] - BG["near"]) * rb.random() ** 1.2
    x = rb.uniform(-40, 700)
    base = screen(x, 185, d)
    base.z = SINK
    h = rb.uniform(BG["h_min"], BG["h_max"]) * (1.0 + 0.4 * (d / BG["far"]))
    w = rb.uniform(BG["w_min"], BG["w_max"])
    lean = Vector((rb.normal(0, 0.08), rb.normal(0, 0.04), 0))
    pts = [base + Vector((0, 0, h * k / 6)) + lean * h * (k / 6) ** 2 for k in range(7)]
    widths = [w * (1.0 - 0.7 * (k / 6) ** 1.6) for k in range(7)]
    n0 = len(mb.v)
    ribbon(mb, pts, widths, to_cam_dir(pts[3]), 0, cup=0.2, twist_deg=rb.uniform(-30, 30), nw=2)
    rnd_vals.extend([float(rb.random())] * (len(mb.v) - n0))
ob_bl = mb.build("stand_blades", [M_BLADE])
attr = ob_bl.data.attributes.new("rnd", "FLOAT", "POINT")
attr.data.foreach_set("value", rnd_vals)
log("blades", len(MID_BLADES), "+", BG["blades"])

# ground
gm = MB()
_gz = SINK - 0.05     # below every sunk foot: anything under the ground would sit in its shadow
gm.grid([[Vector((-60, -5, _gz)), Vector((60, -5, _gz))], [Vector((-60, 120, _gz)), Vector((60, 120, _gz))]],
        [[(0, 0), (1, 0)], [(0, 1), (1, 1)]], 0)
ob_g = gm.build("ground", [M_GROUND])
ob_g.visible_camera = False      # it still bounces light; the camera sees the glow below the stand instead

# ================================================================ light
sun_data = bpy.data.lights.new("sun", "SUN")
sun_data.energy = SUN["strength"]
sun_data.angle = math.radians(SUN["angle"])
sun_data.color = SUN["colour"]
try:
    sun_data.use_shadow = True
except Exception:
    pass
sun = bpy.data.objects.new("sun", sun_data)
scene.collection.objects.link(sun)
sun.rotation_euler = (-TO_SUN).to_track_quat("-Z", "Y").to_euler()

if CANOPY["on"]:
    rc = random.Random(CANOPY["seed"])
    cm = MB()
    hgt = CANOPY["height"]
    for region in ("left", "right"):
        x0, x1, y0, y1 = CANOPY[region]
        for i in range(CANOPY["leaves"]):
            gx, gy = rc.uniform(x0, x1), rc.uniform(y0, y1)
            tt = (hgt - 0.5) / TO_SUN.z
            c0 = Vector((gx, gy, 0.5)) + TO_SUN * tt
            ang = rc.uniform(0, math.pi)
            dvec = Vector((math.cos(ang), math.sin(ang), rc.uniform(-0.2, 0.2))) * CANOPY["length"] * 0.5
            pts = [c0 - dvec + dvec * (2 * k / 8) + Vector((0, 0, -0.15 * math.sin(math.pi * k / 8))) for k in range(9)]
            ws = [CANOPY["width"] * math.sin(math.pi * min(0.97, 0.06 + 0.94 * k / 8)) ** 0.7 for k in range(9)]
            ribbon(cm, pts, ws, Vector((0, 0, 1)), 0, cup=0.15, nw=2)
    ob_c = cm.build("canopy", [M_LEAF], colour=(0.0, 0, 0, 1))
    ob_c.visible_camera = False
    log("canopy", 2 * CANOPY["leaves"], "leaves above the near corners")

world = bpy.data.worlds.new("world")
scene.world = world
world.use_nodes = True
wn = world.node_tree
wn.nodes.clear()
wb = NB(wn)
tc = wb.n("ShaderNodeTexCoord")
sep = wb.n("ShaderNodeSeparateXYZ", Vector=tc.outputs["Generated"])
elev = sep.outputs[2]
c_low_mid = wb.mix(wb.smooth(elev, SKY["low_el"], SKY["mid_el"]), C(*SKY["low"]), C(*SKY["mid"]))
c_sky = wb.mix(wb.smooth(elev, SKY["mid_el"], SKY["top_el"]), c_low_mid, C(*SKY["top"]))
noise = wb.n("ShaderNodeTexNoise", Vector=tc.outputs["Generated"])
noise.inputs["Scale"].default_value = SKY["cloud_scale"]
noise.inputs["Detail"].default_value = 1.0
noise.inputs["Roughness"].default_value = 0.4
cl = wb.smooth(noise.outputs["Fac"], SKY["cloud_lo"], SKY["cloud_hi"])
cl = wb.math("MULTIPLY", cl, wb.smooth(elev, SKY["mid_el"], SKY["top_el"] + 0.05))
cl = wb.math("MULTIPLY", cl, SKY["cloud_amt"])
c_sky = wb.mix(cl, c_sky, C(*SKY["cloud"]))
c_light = wb.mix(wb.smooth(elev, -0.1, 0.6), C(*SKY["light_low"]), C(*SKY["light_top"]))
# the stand behind is lit through and glows: light from the back half of the world (toward the sun)
back = wb.math("MULTIPLY", wb.smooth(sep.outputs[1], 0.0, 0.9), wb.smooth(elev, -0.15, 0.35))
c_light = wb.mix(wb.math("MULTIPLY", back, SKY["back"]), c_light, C(*SKY["back_col"]), blend="ADD")
bg_cam = wb.n("ShaderNodeBackground", Color=c_sky, Strength=SKY["show"])
bg_light = wb.n("ShaderNodeBackground", Color=c_light, Strength=SKY["light"])
lp = wb.n("ShaderNodeLightPath")
wm = wb.n("ShaderNodeMixShader", Fac=lp.outputs["Is Camera Ray"])
wn.links.new(bg_light.outputs[0], wm.inputs[1])
wn.links.new(bg_cam.outputs[0], wm.inputs[2])
wo = wn.nodes.new("ShaderNodeOutputWorld")
wn.links.new(wm.outputs[0], wo.inputs["Surface"])

# the air: a box of thin, forward-scattering haze around the stand
if FOG["density"] > 0:
    bpy.ops.mesh.primitive_cube_add(size=1.0, location=(0, FOG["size"] * 0.5 - 1.0, FOG["height"] * 0.5 - 0.1))
    fog = bpy.context.active_object
    fog.name = "air"
    fog.scale = (FOG["size"] * 1.4, FOG["size"], FOG["height"])
    fm = bpy.data.materials.new("air")
    fm.use_nodes = True
    fnt = fm.node_tree
    fnt.nodes.clear()
    fo = fnt.nodes.new("ShaderNodeOutputMaterial")
    pv = fnt.nodes.new("ShaderNodeVolumePrincipled")
    pv.inputs["Color"].default_value = C(*FOG["colour"])
    pv.inputs["Density"].default_value = FOG["density"]
    pv.inputs["Anisotropy"].default_value = FOG["aniso"]
    fnt.links.new(pv.outputs[0], fo.inputs["Volume"])
    fog.data.materials.append(fm)

# ================================================================ render settings
r = scene.render
r.resolution_x = WIDTH
r.resolution_y = int(round(WIDTH * PH / PW))
r.resolution_percentage = 100
r.image_settings.file_format = "PNG"
scene.view_settings.view_transform = "Standard"
scene.view_settings.look = "None"
scene.view_settings.exposure = EXPOSURE
bpy.context.view_layer.use_pass_z = True
if CAM["fstop"] > 0:
    cam_data.dof.use_dof = True
    cam_data.dof.focus_distance = CAM["focus"]
    cam_data.dof.aperture_fstop = CAM["fstop"]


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
    cy.samples = SAMPLES
    cy.use_denoising = True
    try:
        cy.denoiser = "OPTIX"
    except Exception:
        cy.denoiser = "OPENIMAGEDENOISE"
    cy.max_bounces = 12
    cy.diffuse_bounces = 4
    cy.transmission_bounces = 8
    cy.transparent_max_bounces = 32
    cy.volume_bounces = 1
    cy.volume_step_rate = 4.0
    cy.sample_clamp_indirect = 5.0
    r.film_transparent = False


def setup_eevee():
    for eng in ("BLENDER_EEVEE", "BLENDER_EEVEE_NEXT"):
        try:
            r.engine = eng
            break
        except Exception:
            continue
    ee = scene.eevee
    for attr_, val in (("taa_render_samples", EEVEE_SAMPLES), ("use_shadows", True), ("shadow_ray_count", 4),
                       ("shadow_step_count", 12), ("shadow_resolution_scale", 1.0), ("use_raytracing", True),
                       ("ray_tracing_method", "SCREEN"), ("use_fast_gi", True),
                       ("fast_gi_method", "GLOBAL_ILLUMINATION"), ("fast_gi_distance", 3.0),
                       ("volumetric_start", 0.2), ("volumetric_end", 80.0), ("volumetric_tile_size", "4"),
                       ("volumetric_samples", 96), ("use_volumetric_shadows", True), ("volumetric_shadow_samples", 32),
                       ("light_threshold", 0.001)):
        try:
            setattr(ee, attr_, val)
        except Exception as e:
            log("eevee option", attr_, e)
    try:
        sun_data.use_shadow_jitter = True
        sun_data.shadow_jitter_overblur = 10.0
    except Exception as e:
        log("sun jitter", e)


# ================================================================ compositor: depth blur of the far stand, Kuwahara, bloom
g = bpy.data.node_groups.new("study_post", "CompositorNodeTree")
g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
rl = g.nodes.new("CompositorNodeRLayers")
rl.scene = scene
last = rl.outputs["Image"]
if BG_BLUR["px"] > 0:
    bl = g.nodes.new("CompositorNodeBlur")
    g.links.new(last, bl.inputs["Image"])
    _bs = max(1, int(round(BG_BLUR["px"] * WIDTH / 1316.0)))
    try:
        bl.inputs["Size"].default_value = (_bs, _bs)
    except Exception:
        bl.inputs["Size"].default_value = _bs
    try:
        bl.inputs["Type"].default_value = "Gaussian"
    except Exception as e:
        log("blur type", e)
    mr = g.nodes.new("ShaderNodeMapRange")
    mr.interpolation_type = "SMOOTHSTEP"
    g.links.new(rl.outputs["Depth"], mr.inputs[0])
    mr.inputs[1].default_value = BG_BLUR["near"]
    mr.inputs[2].default_value = BG_BLUR["far"]
    mx = g.nodes.new("ShaderNodeMix")
    mx.data_type = "RGBA"
    g.links.new(mr.outputs[0], mx.inputs[0])
    g.links.new(last, mx.inputs[6])
    g.links.new(bl.outputs["Image"], mx.inputs[7])
    last = mx.outputs[2]
if KUWAHARA > 0:
    kw = g.nodes.new("CompositorNodeKuwahara")
    kw.inputs["Type"].default_value = "Anisotropic"
    kw.inputs["Size"].default_value = max(1, int(round(KUWAHARA * WIDTH / 1316.0)))
    kw.inputs["Uniformity"].default_value = 3
    kw.inputs["Sharpness"].default_value = KUWAHARA_SHARP
    kw.inputs["Eccentricity"].default_value = 1.0
    g.links.new(last, kw.inputs["Image"])
    last = kw.outputs["Image"]
if BLOOM > 0:
    gl = g.nodes.new("CompositorNodeGlare")
    gl.inputs["Type"].default_value = "Bloom"
    gl.inputs["Threshold"].default_value = 0.8
    gl.inputs["Strength"].default_value = BLOOM
    gl.inputs["Size"].default_value = 0.5
    g.links.new(last, gl.inputs["Image"])
    last = gl.outputs["Image"]
go = g.nodes.new("NodeGroupOutput")
g.links.new(last, go.inputs[0])
scene.compositing_node_group = g

log("scene built")
if not args.no_render:
    if str(ENGINE).lower().startswith("eevee"):
        setup_eevee()
        name = "study_eevee"
    else:
        setup_cycles()
        name = "study_cycles"
    r.filepath = os.path.join(args.out, name + (("_" + args.tag) if args.tag else "") + ".png")
    t = time.time()
    bpy.ops.render.render(write_still=True)
    log("rendered", r.engine, f"{time.time() - t:.1f}s ->", r.filepath)
if args.blend:
    setup_cycles()
    if str(ENGINE).lower().startswith("eevee"):
        setup_eevee()
    bpy.ops.wm.save_as_mainfile(filepath=os.path.abspath(args.blend))
    log("saved", args.blend)
