"""The map and the profile of chapter one's walk, from the data scene_alpine.py writes (route_data.npz).

Usage (system Python, numpy + PIL):
    python Tools/blender/desert/route_plots.py <folder with route_data.npz>
writes <folder>/map.png (top view: shaded ground, the route by section, the walkable edge, the start, the tip, the
cameras with their view, a scale bar) and <folder>/profile.png (height along the route, slopes of each stretch, the
grass banks, the sections, the tip, the cloud surface, the length and the walking / running times).
"""
import math
import sys
from pathlib import Path

import numpy as np
from PIL import Image, ImageDraw, ImageFont

WALK, RUN = 1.4, 3.0      # m/s
SECTION_NAMES = ("meadow", "flowers", "ridge")
SECTION_COL = ((235, 205, 70), (225, 90, 190), (240, 130, 40))


def font(size):
    for name in ("arial.ttf", "segoeui.ttf", "DejaVuSans.ttf"):
        try:
            return ImageFont.truetype(name, size)
        except OSError:
            pass
    return ImageFont.load_default()


def main():
    folder = Path(sys.argv[1])
    D = np.load(folder / "route_data.npz")
    xs, ys, Z, edge = D["xs"], D["ys"], D["Z"], D["edge"]
    route, rs, L = D["route"], D["route_s"], float(D["route_len"])
    sections = D["sections"]
    cloud_z = float(D["cloud_z"])
    tip = D["tip"]
    px = xs[1] - xs[0]

    # ---------------------------------------------------------------- map
    gy, gx = np.gradient(Z, px, px)
    lx, ly, lz = -0.45, 0.55, 0.70
    shade = np.clip((-gx * lx - gy * ly + lz) / np.sqrt(1 + gx * gx + gy * gy), 0, 1)
    below = Z < cloud_z
    base = np.where(below[..., None], np.array([235, 240, 248]), np.array([150, 175, 130]))
    rgb = base * (0.45 + 0.6 * shade[..., None])
    rgb[below] = np.array([228, 234, 244])                      # the cloud sea
    contour = (np.floor(Z / 5.0) != np.floor(np.roll(Z, 1, 0) / 5.0)) | (np.floor(Z / 5.0) != np.floor(np.roll(Z, 1, 1) / 5.0))
    rgb[contour & ~below] *= 0.82
    major = (np.floor(Z / 25.0) != np.floor(np.roll(Z, 1, 0) / 25.0)) | (np.floor(Z / 25.0) != np.floor(np.roll(Z, 1, 1) / 25.0))
    rgb[major & ~below] *= 0.7
    walk_edge = (np.abs(edge) < px * 0.7)
    rgb[walk_edge & ~below] = np.array([60, 110, 60])
    img = Image.fromarray(np.clip(rgb, 0, 255).astype(np.uint8)[::-1])       # north (+y) up
    H, W = Z.shape
    pad_r = 300
    canvas = Image.new("RGB", (W + pad_r, H), (250, 250, 250))
    canvas.paste(img, (0, 0))
    dr = ImageDraw.Draw(canvas)
    f12, f14, f18 = font(12), font(14), font(18)

    def P(x, y):
        return ((x - xs[0]) / px, H - 1 - (y - ys[0]) / px)

    # the route by section
    for i in range(len(route) - 1):
        frac = rs[i] / L
        k = 0 if frac < sections[0] else (1 if frac < sections[1] else 2)
        dr.line([P(*route[i]), P(*route[i + 1])], fill=SECTION_COL[k], width=4)
    for fr in sections:
        j = int(fr * (len(route) - 1))
        x, y = P(*route[j])
        dr.ellipse([x - 6, y - 6, x + 6, y + 6], outline=(0, 0, 0), width=2)
    sx, sy = P(*route[0])
    dr.ellipse([sx - 9, sy - 9, sx + 9, sy + 9], fill=(40, 160, 60), outline=(0, 0, 0))
    dr.text((sx + 12, sy - 8), "START  0 m", fill=(0, 0, 0), font=f14)
    tx, ty = P(tip[0], tip[1])
    dr.ellipse([tx - 9, ty - 9, tx + 9, ty + 9], fill=(210, 40, 40), outline=(0, 0, 0))
    dr.text((tx + 12, ty - 8), f"TIP  {tip[2]:.0f} m", fill=(0, 0, 0), font=f14)
    for k, fr in enumerate(sections):
        j = int(fr * (len(route) - 1))
        x, y = P(*route[j])
        dr.text((x + 10, y + 2), f"{SECTION_NAMES[k]} | {SECTION_NAMES[k + 1]}", fill=(0, 0, 0), font=f12)
    # cameras: a dot, the view direction and the two frame edges for 60 m
    for (cx, cy, cz, fx, fy, fz, th), nm in zip(D["cams"], D["cam_names"]):
        if nm == "dawn":
            continue
        x, y = P(cx, cy)
        if not (0 <= x < W and 0 <= y < H):
            continue
        hd = math.hypot(fx, fy) or 1.0
        ux, uy = fx / hd, fy / hd
        for a in (-th, th):
            vx, vy = ux + (uy) * a, uy - (ux) * a
            n = math.hypot(vx, vy)
            dr.line([(x, y), P(cx + vx / n * 60, cy + vy / n * 60)], fill=(30, 30, 160), width=1)
        dr.line([(x, y), P(cx + ux * 80, cy + uy * 80)], fill=(30, 30, 160), width=2)
        dr.ellipse([x - 4, y - 4, x + 4, y + 4], fill=(30, 30, 160))
        dr.text((x - 10, y + 6), str(nm), fill=(20, 20, 120), font=f12)
    # scale bar, 100 m
    bx, by = 20, H - 30
    dr.rectangle([bx, by, bx + 100 / px, by + 6], fill=(0, 0, 0))
    dr.rectangle([bx + 50 / px, by, bx + 100 / px, by + 6], fill=(255, 255, 255), outline=(0, 0, 0))
    dr.text((bx, by - 18), "0        50       100 m", fill=(0, 0, 0), font=f12)
    # legend
    lx0 = W + 16
    yy = 16
    dr.text((lx0, yy), "Chapter 1: the walk down", fill=(0, 0, 0), font=f18)
    yy += 34
    for k in range(3):
        dr.line([(lx0, yy + 8), (lx0 + 30, yy + 8)], fill=SECTION_COL[k], width=5)
        dr.text((lx0 + 40, yy), f"route: {SECTION_NAMES[k]}", fill=(0, 0, 0), font=f14)
        yy += 24
    dr.line([(lx0, yy + 8), (lx0 + 30, yy + 8)], fill=(60, 110, 60), width=2)
    dr.text((lx0 + 40, yy), "edge of the walkable floor", fill=(0, 0, 0), font=f14)
    yy += 24
    dr.rectangle([lx0, yy + 2, lx0 + 30, yy + 14], fill=(228, 234, 244), outline=(120, 120, 120))
    dr.text((lx0 + 40, yy), f"cloud sea (surface {cloud_z:.0f} m)", fill=(0, 0, 0), font=f14)
    yy += 24
    dr.text((lx0, yy), "contours every 5 m, darker every 25 m", fill=(0, 0, 0), font=f12)
    yy += 20
    dr.text((lx0, yy), "blue: cameras, view direction, frame", fill=(0, 0, 0), font=f12)
    yy += 30
    drop = tip[2] - D["prof_z"][0]
    for line in (f"length along the route: {L:.0f} m", f"height: 0 m -> {tip[2]:.1f} m ({drop:.1f} m)",
                 f"walk {WALK} m/s: {L / WALK / 60:.1f} min ({L / WALK:.0f} s)",
                 f"run {RUN} m/s: {L / RUN / 60:.1f} min ({L / RUN:.0f} s)",
                 f"tip above the cloud: {tip[2] - cloud_z:.0f} m", "north (+y, forward) is up"):
        dr.text((lx0, yy), line, fill=(0, 0, 0), font=f14)
        yy += 22
    canvas.save(folder / "map.png")

    # ---------------------------------------------------------------- profile
    s, z = D["prof_s"], D["prof_z"]
    ctrl = D["prof_ctrl"]
    Wp, Hp = 1400, 620
    m_l, m_r, m_t, m_b = 80, 40, 70, 80
    zmin, zmax = cloud_z - 15, 10.0
    im = Image.new("RGB", (Wp, Hp), (252, 252, 252))
    d = ImageDraw.Draw(im)

    def Q(sv, zv):
        return (m_l + sv / L * (Wp - m_l - m_r), m_t + (zmax - zv) / (zmax - zmin) * (Hp - m_t - m_b))

    # sections as bands
    edges = [0.0, sections[0], sections[1], 1.0]
    for k in range(3):
        x0, _ = Q(edges[k] * L, 0)
        x1, _ = Q(edges[k + 1] * L, 0)
        col = tuple(int(c * 0.25 + 255 * 0.75) for c in SECTION_COL[k])
        d.rectangle([x0, m_t, x1, Hp - m_b], fill=col)
        d.text(((x0 + x1) / 2 - 30, m_t + 6), SECTION_NAMES[k], fill=(0, 0, 0), font=f14)
    # the cloud surface
    _, yc = Q(0, cloud_z)
    d.rectangle([m_l, yc, Wp - m_r, Hp - m_b], fill=(226, 232, 244))
    d.line([(m_l, yc), (Wp - m_r, yc)], fill=(120, 140, 190), width=2)
    d.text((m_l + 6, yc + 4), f"cloud surface {cloud_z:.0f} m", fill=(60, 80, 140), font=f12)
    # grid
    for zz in range(0, int(zmin) - 1, -10):
        _, yy_ = Q(0, zz)
        d.line([(m_l, yy_), (Wp - m_r, yy_)], fill=(215, 215, 215))
        d.text((m_l - 40, yy_ - 7), f"{zz} m", fill=(80, 80, 80), font=f12)
    for ss in range(0, int(L) + 1, 50):
        x_, _ = Q(ss, 0)
        d.line([(x_, Hp - m_b), (x_, Hp - m_b + 5)], fill=(0, 0, 0))
        d.text((x_ - 10, Hp - m_b + 8), f"{ss}", fill=(0, 0, 0), font=f12)
    d.text((Wp / 2 - 120, Hp - 40), "distance along the route (m)", fill=(0, 0, 0), font=f14)
    # the ground along the route
    pts = [Q(sv, zv) for sv, zv in zip(s, z)]
    d.line(pts, fill=(40, 90, 40), width=3)
    # slope of each stretch between the profile's control points, and the banks (rises)
    for (f0, z0), (f1, z1) in zip(ctrl[:-1], ctrl[1:]):
        ds = (f1 - f0) * L
        g = (z1 - z0) / ds * 100.0
        xm, ym = Q((f0 + f1) / 2 * L, (z0 + z1) / 2)
        label = f"{g:+.0f}%"
        colr = (180, 30, 30) if g > 0 else ((30, 30, 30) if g > -6 else (30, 60, 170))
        d.text((xm - 14, ym - 24), label, fill=colr, font=f12)
        if g > 0:
            d.text((xm - 22, ym - 40), "bank", fill=(180, 30, 30), font=f12)
    xt, yt = Q(L, tip[2])
    d.ellipse([xt - 6, yt - 6, xt + 6, yt + 6], fill=(210, 40, 40))
    d.text((xt - 120, yt - 26), f"tip {tip[2]:.1f} m, {tip[2] - cloud_z:.0f} m above the cloud", fill=(160, 20, 20), font=f12)
    xs0, ys0 = Q(0, z[0])
    d.ellipse([xs0 - 6, ys0 - 6, xs0 + 6, ys0 + 6], fill=(40, 160, 60))
    d.text((m_l, 14), f"Chapter 1: height along the route.  Length {L:.0f} m, down {z[0] - tip[2]:.1f} m.  "
                      f"Walking {WALK} m/s: {L / WALK:.0f} s ({L / WALK / 60:.1f} min).  Running {RUN} m/s: {L / RUN:.0f} s.",
           fill=(0, 0, 0), font=f18)
    d.text((m_l, 40), "slope of each stretch in % (black gentle, blue steep, red = a rise: a grass bank)",
           fill=(60, 60, 60), font=f12)
    im.save(folder / "profile.png")
    print("map.png, profile.png ->", folder)


if __name__ == "__main__":
    main()
