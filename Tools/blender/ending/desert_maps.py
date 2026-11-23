"""Top view and route profile of the ending's desert, from the json scene_night_lake.py writes (plain Python + PIL).

    python Tools/blender/ending/desert_maps.py <desert_terrain.json> <out folder> [--px 1.0] [--overview 10]

Writes <out>/desert_map.png (the route's neighbourhood: hill shade, contours every 1 m and 5 m, the valley floor's
edges, the route, start, lake, the cameras), <out>/desert_map_all.png (the whole ground, coarse) and
<out>/desert_profile.png (ground height along the route, the cameras marked). Prints the profile numbers too.
"""
import argparse
import json
import math
import os
import sys

from PIL import Image, ImageDraw, ImageFont

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from desert_terrain import Desert  # noqa: E402

ap = argparse.ArgumentParser()
ap.add_argument("json")
ap.add_argument("out")
ap.add_argument("--px", type=float, default=1.0, help="metres per pixel of the route map")
ap.add_argument("--margin", type=float, default=220.0, help="metres round the route on the route map")
ap.add_argument("--overview", type=float, default=10.0, help="metres per pixel of the whole-ground map")
ap.add_argument("--extent", type=float, default=2600.0, help="half size of the whole-ground map, m")
a = ap.parse_args()

J = json.load(open(a.json, encoding="utf-8"))
D = Desert(J["cfg"])
if [list(map(float, d)) for d in D.dunes_raw] != [list(map(float, d)) for d in J["dunes"]]:
    print("[maps] WARNING: the dunes rolled here differ from the scene's (different Python random?)")
os.makedirs(a.out, exist_ok=True)
try:
    FONT = ImageFont.truetype("arial.ttf", 14)
except Exception:
    FONT = ImageFont.load_default()


WATER = set()


def heightmap(x0, y0, w, h, px):
    """Heights on a grid (row 0 = north). Cells under the lake's water (only there is water) go into WATER."""
    WATER.clear()
    H = [[0.0] * w for _ in range(h)]
    for j in range(h):
        y = y0 + (h - 1 - j) * px
        row = H[j]
        for i in range(w):
            x = x0 + i * px
            row[i] = D.height(x, y)
            if row[i] < 0 and D.lake_d(x, y) < 1.3:
                WATER.add((i, j))
    return H


def shade(H, px, contour=(1.0, 5.0)):
    h, w = len(H), len(H[0])
    lo = min(min(r) for r in H)
    hi = max(max(r) for r in H)
    img = Image.new("RGB", (w, h))
    P = img.load()
    L = (-0.5, 0.5, 0.7)
    ll = math.sqrt(sum(c * c for c in L))
    L = tuple(c / ll for c in L)
    for j in range(h):
        for i in range(w):
            z = H[j][i]
            if (i, j) in WATER:
                P[i, j] = (40, 70, 140)
                continue
            dzx = (H[j][min(w - 1, i + 1)] - H[j][max(0, i - 1)]) / (2 * px)
            dzy = (H[max(0, j - 1)][i] - H[min(h - 1, j + 1)][i]) / (2 * px)
            n = (-dzx, -dzy, 1.0)
            nl = math.sqrt(n[0] ** 2 + n[1] ** 2 + 1)
            lam = max(0.0, (n[0] * L[0] + n[1] * L[1] + n[2] * L[2]) / nl)
            t = (z - lo) / max(1e-6, hi - lo)
            base = (150 + 90 * t, 140 + 80 * t, 120 + 60 * t)
            k = 0.35 + 0.75 * lam
            c = [min(255, int(b * k)) for b in base]
            # contours
            for step, dark in ((contour[1], 0.55), (contour[0], 0.82)):
                zr = z / step
                zn = [H[j][min(w - 1, i + 1)] / step, H[min(h - 1, j + 1)][i] / step]
                if any(math.floor(zr) != math.floor(q) for q in zn):
                    c = [int(v * dark) for v in c]
                    break
            P[i, j] = tuple(c)
    return img, lo, hi


def to_px(x, y, x0, y0, h, px):
    return (x - x0) / px, (h - 1) - (y - y0) / px


# ---------------------------------------------------------------- route map
rx = [p[0] for p in D.route]
ry = [p[1] for p in D.route]
LR = J["cfg"]["LAKE_R"]
lake_reach = LR + J["cfg"]["RIM_DIST_FAR"] + 60.0       # (the lake and its far rim are on the map too)
x0, x1 = min(min(rx) - a.margin, D.lx - lake_reach), max(max(rx) + a.margin, D.lx + lake_reach)
y0, y1 = min(min(ry) - a.margin, D.ly - lake_reach), max(max(ry) + a.margin, D.ly + lake_reach)
w, h = int((x1 - x0) / a.px), int((y1 - y0) / a.px)
print(f"[maps] route map {w} x {h} px ...")
H = heightmap(x0, y0, w, h, a.px)
img, lo, hi = shade(H, a.px)
dr = ImageDraw.Draw(img)
# the valley floor's edges (where the floor ends and the sides start rising)
for side in (-1, 1):
    pts = []
    for k in range(0, len(D.route), 2):
        s = D.cum[k]
        hx, hy = D.heading_at(s, 4.0)
        hw = D.half_width(s)
        pts.append(to_px(D.route[k][0] - side * hy * hw, D.route[k][1] + side * hx * hw, x0, y0, h, a.px))
    for p, q in zip(pts[:-1:2], pts[1::2]):
        dr.line([p, q], fill=(90, 60, 30), width=1)
dr.line([to_px(px_, py_, x0, y0, h, a.px) for px_, py_ in D.route], fill=(230, 110, 20), width=3)
sx, sy = to_px(*D.route[0], x0, y0, h, a.px)
dr.ellipse([sx - 7, sy - 7, sx + 7, sy + 7], fill=(20, 160, 60))
dr.text((sx + 10, sy - 8), "START", fill=(0, 0, 0), font=FONT)
lx, ly = to_px(D.lx, D.ly, x0, y0, h, a.px)
dr.text((lx - 16, ly - 8), "LAKE", fill=(255, 255, 255), font=FONT)
# the rim's crest line
rim = []
for k in range(361):
    th = math.radians(k - 180.0)
    rr = LR + D.rim_dist(th)
    ang = math.atan2(D.ay, D.ax) + th
    rim.append(to_px(D.lx + rr * math.cos(ang), D.ly + rr * math.sin(ang), x0, y0, h, a.px))
dr.line(rim, fill=(150, 40, 150), width=1)
for nm, s in J["shots"].items():
    px_, py_ = to_px(s["x"], s["y"], x0, y0, h, a.px)
    yaw = math.radians(s["yaw"])
    ex, ey = px_ + 30 * math.sin(yaw), py_ - 30 * math.cos(yaw)
    for half in (-37, 37):
        ya = math.radians(s["yaw"] + half)
        dr.line([(px_, py_), (px_ + 40 * math.sin(ya), py_ - 40 * math.cos(ya))], fill=(200, 30, 30), width=1)
    dr.line([(px_, py_), (ex, ey)], fill=(200, 30, 30), width=2)
    dr.ellipse([px_ - 4, py_ - 4, px_ + 4, py_ + 4], fill=(200, 30, 30))
    dr.text((px_ + 8, py_ + 4), nm, fill=(120, 0, 0), font=FONT)
# scale bar
dr.line([(20, h - 20), (20 + 100 / a.px, h - 20)], fill=(0, 0, 0), width=3)
dr.text((20, h - 40), "100 m", fill=(0, 0, 0), font=FONT)
dr.text((20, 12), f"height {lo:.1f} .. {hi:.1f} m, contours 1 m / 5 m, north = +y (towards the lake)", fill=(0, 0, 0), font=FONT)
p = os.path.join(a.out, "desert_map.png")
img.save(p)
print(f"[maps] {p}")

# ---------------------------------------------------------------- whole ground
E, px = a.extent, a.overview
cx, cy = 0.5 * (min(rx) + max(rx)), 0.5 * (min(ry) + max(ry))
n = int(2 * E / px)
print(f"[maps] overview {n} x {n} px ...")
H2 = heightmap(cx - E, cy - E, n, n, px)
img2, lo2, hi2 = shade(H2, px, contour=(5.0, 25.0))
d2 = ImageDraw.Draw(img2)
d2.line([to_px(x, y, cx - E, cy - E, n, px) for x, y in D.route], fill=(230, 110, 20), width=2)
d2.text((10, 10), f"whole ground {2 * E:.0f} m, height {lo2:.1f} .. {hi2:.1f} m, contours 5 / 25 m", fill=(0, 0, 0), font=FONT)
p = os.path.join(a.out, "desert_map_all.png")
img2.save(p)
print(f"[maps] {p}")

# ---------------------------------------------------------------- profile
W, Hh, m = 1100, 360, 50
zs = [D.height(x, y) for x, y in D.route]
L = D.length
zl, zh = min(zs) - 1, max(zs) + 3
pr = Image.new("RGB", (W, Hh), (250, 248, 240))
dp = ImageDraw.Draw(pr)


def P(s, z):
    return m + (W - 2 * m) * s / L, Hh - m - (Hh - 2 * m) * (z - zl) / (zh - zl)


for zt in range(int(math.floor(zl)), int(math.ceil(zh)) + 1):
    if zt % 2 == 0:
        dp.line([P(0, zt), P(L, zt)], fill=(225, 222, 210))
        dp.text((5, P(0, zt)[1] - 7), f"{zt} m", fill=(120, 120, 120), font=FONT)
for st in range(0, int(L) + 1, 50):
    dp.line([P(st, zl), P(st, zh)], fill=(225, 222, 210))
    dp.text((P(st, zl)[0] - 10, Hh - m + 6), f"{st}", fill=(120, 120, 120), font=FONT)
dp.line([P(D.cum[k], zs[k]) for k in range(len(zs))], fill=(60, 50, 40), width=2)
for nm, s in J["shots"].items():
    if s["s"] is None:
        continue
    q = P(s["s"], s["ground"])
    dp.ellipse([q[0] - 4, q[1] - 4, q[0] + 4, q[1] + 4], fill=(200, 30, 30))
    dp.text((q[0] - 12, q[1] - 22), nm, fill=(150, 0, 0), font=FONT)
dp.line([P(L - 1, 0.0), P(L, 0.0)], fill=(30, 60, 200), width=4)
dp.text((P(L, 0.0)[0] - 40, P(L, 0.0)[1] + 4), "water", fill=(30, 60, 200), font=FONT)
dp.text((m, 10), f"ground height along the route ({L:.0f} m, start left -> the water's edge right); metres along the bottom",
        fill=(0, 0, 0), font=FONT)
p = os.path.join(a.out, "desert_profile.png")
pr.save(p)
print(f"[maps] {p}")
for k in range(0, len(zs), 20):
    print(f"[maps] s {D.cum[k]:6.1f}  z {zs[k]:6.2f}  half width {D.half_width(D.cum[k]):5.1f}")
print(f"[maps] s {L:6.1f}  z {zs[-1]:6.2f}")
