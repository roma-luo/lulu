"""The game river's cuts that a camera really sees (Docs/RIVER_PORT_PLAN.md §10; the game-side twin of leaf_seams.py).

    python Tools/diag/game_seams.py <layout.txt> <run folder> [--w 640] [--min 4] [--over] [--json out.json]

<layout.txt>: Lulu.exe -river-dump <file> (RiverLife.DumpLayout: every leaf L i x y z nx ny nz radius mesh layer stem, every
stem S i fx fy fz tx ty tz width). <run folder>: an autopilot run with -river-dump; its river_cams.txt has the camera of every
river shot (Autopilot.Shot: name, position, forward, up, vertical fov, aspect).

For every camera the leaves are drawn as discs (navel, normal, radius x 0.98; pads too, old hanging leaves not) into an
id + distance picture w pixels wide, with a depth test: an "instance number + distance" picture. Then, as leaf_seams.py:
where two neighbouring pixels show two different leaves at one depth, they cut through each other there (pad on pad is
not counted). Stems (straight, foot to top; the game bends them a little in the shader) are tested against every disc:
a crossing whose point is not hidden by a nearer leaf in the picture is a seen stem-through-leaf.
Prints per camera the seen cuts (leaf pairs and their pixels, stem crossings) and the totals; --over draws them on the
shot (<shot>_seams.png beside it, in the run folder); --json writes the seen pairs (leaf numbers) for RiverLife.
"""
import argparse
import json
import math
import os

import numpy as np

ap = argparse.ArgumentParser()
ap.add_argument("layout")
ap.add_argument("run")
ap.add_argument("--w", type=int, default=640)
ap.add_argument("--min", type=int, default=4)
ap.add_argument("--over", action="store_true")
ap.add_argument("--json", default="")
a = ap.parse_args()

L, S = [], []
for line in open(a.layout):
    p = line.split()
    if p[0] == "L":
        L.append([float(v) for v in p[1:]])
    elif p[0] == "S":
        S.append([float(v) for v in p[1:]])
L = np.array(L)          # i x y z nx ny nz r mesh mat stem
S = np.array(S)          # i fx fy fz tx ty tz w
cams = []
for line in open(os.path.join(a.run, "river_cams.txt")):
    p = line.split()
    cams.append((p[0], np.array([float(v) for v in p[1:4]]), np.array([float(v) for v in p[4:7]]),
                 np.array([float(v) for v in p[7:10]]), float(p[10]), float(p[11])))
MPAD, MOLD = 4, 5
C_ = L[:, 1:4]; N_ = L[:, 4:7]; R_ = L[:, 7] * 0.98; MESH = L[:, 8].astype(int)
draw = MESH != MOLD
stemOf = {int(l[10]): int(l[0]) for l in L if l[10] >= 0}            # stem index -> its leaf number
totals = dict(leaf=0, stem=0, px=0)
seen_pairs = []
for name, pos, fwd, up, fov, aspect in cams:
    W = a.w
    H = int(round(W / aspect))
    fwd = fwd / np.linalg.norm(fwd)
    right = np.cross(up, fwd)            # Unity: left-handed; right = up x forward
    right /= np.linalg.norm(right)
    up2 = np.cross(fwd, right)
    th = math.tan(math.radians(fov) * 0.5)
    tw = th * aspect
    ids = np.zeros((H, W), np.int64)
    dep = np.full((H, W), np.inf)
    px = (np.arange(W) + 0.5) / W * 2 - 1
    py = 1 - (np.arange(H) + 0.5) / H * 2
    for k in np.nonzero(draw)[0]:
        c, n, r = C_[k], N_[k], R_[k]
        d = c - pos
        z = d @ fwd
        if z < -r or np.linalg.norm(d) > 120:
            continue
        # the screen box of the disc's bounding sphere
        if z > r:
            sx, sy = (d @ right) / z / tw, (d @ up2) / z / th
            ext = r / max(z - r, 0.05)
            bx0, bx1 = (sx - ext / tw), (sx + ext / tw)
            by0, by1 = (sy - ext / th), (sy + ext / th)
            if bx1 < -1 or bx0 > 1 or by1 < -1 or by0 > 1:
                continue
            i0, i1 = max(0, int((bx0 + 1) / 2 * W)), min(W, int((bx1 + 1) / 2 * W) + 2)
            j0, j1 = max(0, int((1 - by1) / 2 * H)), min(H, int((1 - by0) / 2 * H) + 2)
        else:
            i0, i1, j0, j1 = 0, W, 0, H
        if i1 <= i0 or j1 <= j0:
            continue
        X, Y = np.meshgrid(px[i0:i1], py[j0:j1])
        dirs = fwd[None, None, :] + X[..., None] * tw * right[None, None, :] + Y[..., None] * th * up2[None, None, :]
        dirs /= np.linalg.norm(dirs, axis=-1, keepdims=True)
        den = dirs @ n
        with np.errstate(divide="ignore", invalid="ignore"):
            t = ((c - pos) @ n) / den
        hit = pos[None, None, :] + dirs * t[..., None]
        inside = (np.abs(den) > 1e-4) & (t > 0.3) & (np.linalg.norm(hit - c, axis=-1) < r)
        sub_d, sub_i = dep[j0:j1, i0:i1], ids[j0:j1, i0:i1]
        win = inside & (t < sub_d)
        sub_d[win] = t[win]
        sub_i[win] = k + 1
    # cuts between leaves (as leaf_seams.py, at one depth across neighbouring pixels)
    pairs = {}
    for axis in (1, 0):
        if axis == 1:
            ia, ib, ip, inn = ids[:, 1:-2], ids[:, 2:-1], ids[:, :-3], ids[:, 3:]
            da, db, dp, dn = dep[:, 1:-2], dep[:, 2:-1], dep[:, :-3], dep[:, 3:]
        else:
            ia, ib, ip, inn = ids[1:-2], ids[2:-1], ids[:-3], ids[3:]
            da, db, dp, dn = dep[1:-2], dep[2:-1], dep[:-3], dep[3:]
        with np.errstate(invalid="ignore"):
            ga = np.where(ip == ia, da - dp, 0.0)
            gb = np.where(inn == ib, dn - db, 0.0)
            ga = np.clip(ga, -0.05 * da, 0.05 * da); gb = np.clip(gb, -0.05 * db, 0.05 * db)
            meet = np.abs((da + 0.5 * ga) - (db - 0.5 * gb))
            tol = 0.6 * (np.abs(ga) + np.abs(gb)) + 0.004 * da + 0.01
            hit = (ia != ib) & (ia > 0) & (ib > 0) & (meet < tol)
        ys, xs = np.nonzero(hit)
        for y, x, p_, q_ in zip(ys, xs, ia[hit], ib[hit]):
            if MESH[p_ - 1] == MPAD and MESH[q_ - 1] == MPAD:
                continue
            key = (min(p_, q_) - 1, max(p_, q_) - 1)
            e = pairs.setdefault(key, [0, x, y, x, y])
            e[0] += 1; e[1] = min(e[1], x); e[2] = min(e[2], y); e[3] = max(e[3], x); e[4] = max(e[4], y)
    big = {k: v for k, v in pairs.items() if v[0] >= a.min}
    # stems through leaves: the straight stem against every disc near it, the crossing seen if nothing nearer covers it
    stem_hits = []
    for s in S:
        si = int(s[0]); f, tp = s[1:4], s[4:7]
        own = stemOf.get(si, -1)
        mid = (f + tp) * 0.5
        if np.linalg.norm(mid - pos) > 60:
            continue
        seg = tp - f
        ln = np.linalg.norm(seg)
        if ln < 0.05:
            continue
        near = np.nonzero(draw & (np.linalg.norm(C_ - mid, axis=1) < R_ + ln * 0.5 + 0.5))[0]
        for k in near:
            if k == own:
                continue
            n, c = N_[k], C_[k]
            s0, s1 = (f - c) @ n, (tp - c) @ n
            if (s0 < 0) == (s1 < 0):
                continue
            x3 = f + seg * (s0 / (s0 - s1))
            if np.linalg.norm(x3 - c) >= R_[k] * 0.9 or np.linalg.norm(x3 - tp) < 0.08:
                continue
            d = x3 - pos
            z = d @ fwd
            if z < 0.3:
                continue
            sx, sy = (d @ right) / z / tw, (d @ up2) / z / th
            if abs(sx) >= 1 or abs(sy) >= 1:
                continue
            xi, yi = int((sx + 1) / 2 * W), int((1 - sy) / 2 * H)
            dist = np.linalg.norm(d)
            if dep[yi, xi] < dist - 0.05 * dist - 0.05:
                continue                                           # something nearer covers it
            stem_hits.append((si, k, xi, yi, dist))
    totals["leaf"] += len(big); totals["stem"] += len(stem_hits); totals["px"] += sum(v[0] for v in big.values())
    print(f"[game_seams] {name}: {len(big)} leaf cuts ({sum(v[0] for v in big.values())} px at {W} wide), {len(stem_hits)} stems through leaves")
    for k, v in sorted(big.items(), key=lambda kv: -kv[1][0])[:12]:
        print(f"[game_seams]    leaves {k[0]} (layer {int(L[k[0], 9])}, r {L[k[0], 7]:.1f}) x {k[1]} (layer {int(L[k[1], 9])}, r {L[k[1], 7]:.1f}): "
              f"{v[0]} px at x {v[1]}-{v[3]} y {v[2]}-{v[4]}")
    for k, v in big.items():
        seen_pairs.append(dict(shot=name, a=int(k[0]), b=int(k[1]), px=int(v[0])))
    for si, k, xi, yi, dist in stem_hits:
        seen_pairs.append(dict(shot=name, stem=int(si), leaf=int(k), x=xi, y=yi, dist=float(dist)))
    if a.over:
        from PIL import Image, ImageDraw
        shot = os.path.join(a.run, name + ".png")
        if os.path.exists(shot):
            im = Image.open(shot).convert("RGB")
            sx_, sy_ = im.size[0] / W, im.size[1] / H
            dr = ImageDraw.Draw(im)
            for k, v in big.items():
                dr.rectangle((v[1] * sx_ - 3, v[2] * sy_ - 3, v[3] * sx_ + 3, v[4] * sy_ + 3), outline=(255, 0, 0), width=3)
            for si, k, xi, yi, dist in stem_hits:
                dr.ellipse((xi * sx_ - 8, yi * sy_ - 8, xi * sx_ + 8, yi * sy_ + 8), outline=(255, 255, 0), width=3)
            im.save(os.path.join(a.run, name + "_seams.png"))
print(f"[game_seams] in all: {totals['leaf']} leaf cuts ({totals['px']} px), {totals['stem']} stems through leaves, over {len(cams)} shots")
if a.json:
    json.dump(seen_pairs, open(a.json, "w"))
