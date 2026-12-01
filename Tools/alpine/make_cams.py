"""Chapter 1 look-shot cameras: writes Tools/alpine/cams/<name>.json, each a -alpine-tune file that moves the JSON's
start camera (shots.cams.start.*) and Lulu for Lulu.exe -ch1-lookshot.

  python Tools/alpine/make_cams.py            write the cameras
  python Tools/alpine/make_cams.py --table    print, every 10 m of the route: half width, where the meadow mask ends
                                              on each side (m from the axis), the ground there

Places are given as (s, side) on the route (AlpineRoute: s m along it, side m to its right); heights from the floor
height map (Resources/Alpine/floor_height.png), the meadow from floor_masks.png's alpha.
"""
import json
import math
import os
import sys

from PIL import Image

ROOT = os.path.dirname(os.path.dirname(os.path.dirname(os.path.abspath(__file__))))
RES = os.path.join(ROOT, "Assets", "Lulu", "Resources", "Alpine")
OUT = os.path.join(ROOT, "Tools", "alpine", "cams")

scene = json.load(open(os.path.join(RES, "alpine_scene.json"), encoding="utf-8"))
pts = scene["route"]["points"]
mb = scene["masks_bounds"]
hm = scene["height_map"]
H_IMG = Image.open(os.path.join(RES, "floor_height.png"))
HW, HH = H_IMG.size
HPX = H_IMG.load()
M_IMG = Image.open(os.path.join(RES, "floor_masks.png")).convert("RGBA")
MW, MH = M_IMG.size
MPX = M_IMG.load()


def uv(x, z):
    return (x - mb["x_min"]) / (mb["x_max"] - mb["x_min"]), (z - mb["z_min"]) / (mb["z_max"] - mb["z_min"])


def height(x, z):
    u, v = uv(x, z)
    if not (0 <= u <= 1 and 0 <= v <= 1):
        return None
    px = min(int(u * HW), HW - 1)
    py = min(int((1 - v) * HH), HH - 1)          # PIL row 0 = top; Unity v 0 = bottom
    val = HPX[px, py]
    if isinstance(val, tuple):
        val = val[0]
    vmax = 65535.0 if H_IMG.mode.startswith("I") else 255.0
    return hm["y_min"] + val / vmax * (hm["y_max"] - hm["y_min"])


def meadow(x, z):
    u, v = uv(x, z)
    if not (0 <= u <= 1 and 0 <= v <= 1):
        return False
    return MPX[min(int(u * MW), MW - 1), min(int((1 - v) * MH), MH - 1)][3] >= 128


def seg(s):
    for i in range(len(pts) - 1):
        if pts[i + 1]["s"] >= s:
            return i
    return len(pts) - 2


def at(s, side=0.0):
    i = seg(s)
    a, b = pts[i], pts[i + 1]
    t = (s - a["s"]) / max(b["s"] - a["s"], 1e-6)
    p = [a["p"][k] + (b["p"][k] - a["p"][k]) * t for k in range(3)]
    tx = a["tangent"][0] + (b["tangent"][0] - a["tangent"][0]) * t
    tz = a["tangent"][2] + (b["tangent"][2] - a["tangent"][2]) * t
    n = math.hypot(tx, tz)
    tx, tz = tx / n, tz / n
    rx, rz = tz, -tx
    hw = a["half_width"] + (b["half_width"] - a["half_width"]) * t
    return [p[0] + rx * side, p[1], p[2] + rz * side], (tx, tz), (rx, rz), hw


def ground(x, z, fallback):
    h = height(x, z)
    return fallback if h is None else h


def edge_dist(s, sign):
    """m from the axis where the meadow mask ends on that side (scanning out)."""
    for d in [k * 0.5 for k in range(0, 400)]:
        p, _, _, _ = at(s, sign * d)
        if not meadow(p[0], p[2]):
            return d
    return None


def table():
    for s in range(0, 400, 10):
        p, _, _, hw = at(s)
        l, r = edge_dist(s, -1), edge_dist(s, 1)
        pl, _, _, _ = at(s, -hw)
        pr, _, _, _ = at(s, hw)
        print(f"s {s:3d}  y {p[1]:7.1f}  half {hw:5.1f}  meadow L {l}  R {r}  ground@half L {ground(pl[0], pl[2], 0):7.1f} R {ground(pr[0], pr[2], 0):7.1f}")


def cam(name, eye_s, eye_side, eye_up, look_s, look_side, look_up, lulu_s=None, lulu_side=None):
    e, _, _, _ = at(eye_s, eye_side)
    e[1] = ground(e[0], e[2], e[1]) + eye_up
    t, _, _, _ = at(look_s, look_side)
    if isinstance(look_up, str):                 # "eye-3": that many metres under (over) the eye, not over the ground there
        t[1] = e[1] + float(look_up[3:])
    else:
        t[1] = ground(t[0], t[2], t[1]) + look_up
    f = [t[k] - e[k] for k in range(3)]
    n = math.sqrt(sum(c * c for c in f))
    f = [c / n for c in f]
    # up: world up made perpendicular to forward
    upv = [0.0, 1.0, 0.0]
    d = sum(upv[k] * f[k] for k in range(3))
    upv = [upv[k] - d * f[k] for k in range(3)]
    m = math.sqrt(sum(c * c for c in upv))
    upv = [c / m for c in upv]
    if lulu_s is None:
        lulu_s, lulu_side = eye_s, eye_side
        lp, tan, _, _ = at(eye_s + 4.0, eye_side)
    else:
        lp, tan, _, _ = at(lulu_s, lulu_side)
    lp[1] = ground(lp[0], lp[2], lp[1])
    yaw = math.degrees(math.atan2(f[0], f[2]))
    data = {
        "shots.cams.start.position": [round(c, 3) for c in e],
        "shots.cams.start.forward": [round(c, 4) for c in f],
        "shots.cams.start.up": [round(c, 4) for c in upv],
        "shots.cams.start.lulu.position": [round(c, 3) for c in lp],
        "shots.cams.start.lulu.yaw": round(yaw, 2),
    }
    os.makedirs(OUT, exist_ok=True)
    with open(os.path.join(OUT, name + ".json"), "w", encoding="utf-8") as fh:
        fh.write("// chapter 1 look-shot camera (Tools/alpine/make_cams.py): eye at s %.0f side %.1f +%.1f m, looking at s %.0f side %.1f +%s m\n" % (eye_s, eye_side, eye_up, look_s, look_side, look_up))
        json.dump(data, fh, indent=1)
    print(name, data["shots.cams.start.position"], "->", [round(c, 1) for c in t])


if __name__ == "__main__":
    if "--table" in sys.argv:
        table()
        sys.exit(0)
    # name, eye (s, side, m over the ground), look at (s, side, m over the ground)[, Lulu (s, side)]
    # (the wall stands at about half width - 1.5 m: s 60 half 63, s 130 half 81, s 200 half 93, s 300 half 46, s 340 half 16)
    CAMS = [
        ("edge_s060_left", (60, -42, 1.8), (60, -110, 5)),
        ("edge_s060_left_along", (35, -50, 2.2), (95, -64, 0.5)),
        ("edge_s130_right", (130, 62, 1.8), (130, 125, 4)),
        ("edge_s200_right", (200, 72, 1.8), (200, 150, 4)),
        ("edge_s200_right_along", (175, 80, 2.2), (235, 92, 0.0)),
        ("edge_s200_left", (200, -72, 1.8), (200, -150, 4)),
        ("cliff_s300", (296, -22, 2.2), (306, -70, "eye-6")),
        ("cliff_s340_right", (334, 2, 2.2), (346, 34, "eye-6")),
        ("tip_flower", (386, 0, 2.2), (399, 0, 0.3), (393, 1.0)),
        ("color_meadow_s040", (40, 0, 1.7), (78, 6, 0)),
        ("color_meadow_s100", (100, 0, 1.7), (138, -6, 0)),
        ("color_sea_s180", (180, 0, 1.7), (218, 6, 0)),
        ("color_sea_s240", (240, 0, 1.7), (278, 0, 0)),
    ]
    for c in CAMS:
        lulu = c[3] if len(c) > 3 else (None, None)
        cam(c[0], c[1][0], c[1][1], c[1][2], c[2][0], c[2][1], c[2][2], lulu[0], lulu[1])
