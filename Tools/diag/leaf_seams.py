"""One-off (river, twenty-second step): the cuts between leaves, and stems through leaves, that a camera really sees.

    python Tools/diag/leaf_seams.py <out> [--shots boat,low,side,close] [--min 12] [--over <render prefix>] [--pick x,y ...]

<out>_<shot>_id.npy comes from scene_layers.py --id-pass: per pixel, what it shows (leaf number + 1; 300000 + the
number of the leaf a stem carries, 299999 a stem of no leaf; 400000.. 410000.. 420000.. flower, bud, seed heads; 0
anything else) and how far it is. Where two neighbouring pixels show two different things at the same depth (their
surfaces, carried on by their own slope, meet between the pixels), the two pass through each other there: an occluding
rim has a step in depth, a cut has none. A stem against the leaf it carries does not count.

Prints per camera every pair with at least --min such pixels (its length on screen, where, how far), and with --over
draws them in red on <render prefix>_<shot>.png into <out>_<shot>_seams.png. --pick x,y prints what is at those pixels.
"""
import argparse

import numpy as np

ap = argparse.ArgumentParser()
ap.add_argument("out")
ap.add_argument("--shots", default="boat,low,side,close")
ap.add_argument("--min", type=int, default=12)
ap.add_argument("--over", default="")
ap.add_argument("--pick", nargs="*", default=[])
ap.add_argument("--json", default="", help="write the cuts (raw ids) here, for Tools/diag/leaf_fix.py")
ap.add_argument("--table", default="", help="<out>_leaves.json (--leaf-table): pads lying on pads are then left out (flat, a "
                                            "centimetre apart: an outline, not a cut)")
a = ap.parse_args()
PADS = set()
if a.table:
    import json as _j
    PADS = {l_[0] + 1 for l_ in _j.load(open(a.table))["leaves"] if l_[4] == "pads"}


def name(i):
    i = int(i)
    if i == 0:
        return "-"
    if i < 20000:
        return f"leaf {i - 1}"
    if i < 30000:
        return {20: "flower", 21: "bud", 22: "seed"}.get(i // 1000, "head") + f" {i % 1000}"
    return f"stem of {i - 300000}" if i != 299999 else "stem"


def is_leaf(i):
    return 0 < i < 20000


def is_stem(i):
    return i >= 299999


def is_head(i):
    return 20000 <= i < 30000


total = {}
for shot in [s for s in a.shots.split(",") if s]:
    A = np.load(f"{a.out}_{shot}_id.npy")
    ids = np.rint(A[..., 0]).astype(np.int64)
    D = A[..., 1].astype(np.float64)
    H, W = ids.shape
    for p in a.pick:
        x, y = [int(v) for v in p.split(",")]
        win = ids[max(0, y - 3):y + 4, max(0, x - 3):x + 4]
        u, c = np.unique(win, return_counts=True)
        print(f"[seams] {shot} pick ({x},{y}): {name(ids[y, x])} at {D[y, x]:.1f} m; around: " +
              ", ".join(f"{name(v)} x{n}" for v, n in zip(u, c)))
    mask = np.zeros((H, W), bool)
    pairs = {}
    for axis in (1, 0):
        if axis == 1:
            ia, ib = ids[:, 1:-2], ids[:, 2:-1]
            ip, inn = ids[:, :-3], ids[:, 3:]
            da, db, dp, dn = D[:, 1:-2], D[:, 2:-1], D[:, :-3], D[:, 3:]
        else:
            ia, ib = ids[1:-2, :], ids[2:-1, :]
            ip, inn = ids[:-3, :], ids[3:, :]
            da, db, dp, dn = D[1:-2, :], D[2:-1, :], D[:-3, :], D[3:, :]
        ga = np.where(ip == ia, da - dp, 0.0)
        gb = np.where(inn == ib, dn - db, 0.0)
        ga = np.clip(ga, -0.05 * da, 0.05 * da)
        gb = np.clip(gb, -0.05 * db, 0.05 * db)
        meet = np.abs((da + 0.5 * ga) - (db - 0.5 * gb))
        tol = 0.6 * (np.abs(ga) + np.abs(gb)) + 0.0015 * da + 0.004
        own = ((ia >= 300000) & (ia - 300000 == ib - 1)) | ((ib >= 300000) & (ib - 300000 == ia - 1))
        stemstem = (ia >= 299999) & (ib >= 299999)
        headhead = (ia >= 20000) & (ia < 30000) & (ib >= 20000) & (ib < 30000)
        hit = (ia != ib) & (ia > 0) & (ib > 0) & (meet < tol) & ~own & ~stemstem & ~headhead
        ys, xs = np.nonzero(hit)
        if axis == 1:
            xs = xs + 1
        else:
            ys = ys + 1
        mask[ys, xs] = True
        for y, x, p, q in zip(ys, xs, ia[hit], ib[hit]):
            k = (min(p, q), max(p, q))
            e = pairs.setdefault(k, [0, x, y, x, y, 0.0])
            e[0] += 1
            e[1], e[2], e[3], e[4] = min(e[1], x), min(e[2], y), max(e[3], x), max(e[4], y)
            e[5] += D[y, x]
    # left out: pad on pad; a head against "stem" (299999, the stems of no leaf: its own stem, where it sits on it)
    pairs = {k: v for k, v in pairs.items() if not (k[0] in PADS and k[1] in PADS) and not (is_head(k[0]) and k[1] == 299999)}
    big = sorted(((v[0], k, v) for k, v in pairs.items() if v[0] >= a.min), reverse=True)
    nl = sum(1 for _, k, _ in big if is_leaf(k[0]) and is_leaf(k[1]))
    ns = sum(1 for _, k, _ in big if is_stem(k[0]) or is_stem(k[1]))
    nh = sum(1 for _, k, _ in big if is_head(k[0]) or is_head(k[1]))
    print(f"[seams] {shot}: {len(big)} cuts of {a.min}+ px ({nl} leaf-leaf, {ns} stem-leaf, {nh} with a head); "
          f"{sum(v[0] for _, _, v in big)} px in all")
    for n, k, v in big:
        print(f"[seams]   {name(k[0]):16s} x {name(k[1]):16s} {n:5d} px  box x {v[1]}-{v[3]} y {v[2]}-{v[4]}  {v[5] / n:5.1f} m")
    total[shot] = big
    if a.over:
        from PIL import Image, ImageDraw
        im = Image.open(f"{a.over}_{shot}.png").convert("RGB").resize((W, H))
        arr = np.asarray(im).copy()
        keep = np.zeros_like(mask)
        for _, k, v in big:
            keep[v[2]:v[4] + 1, v[1]:v[3] + 1] = True
        m2 = mask & keep
        m2 = m2 | np.roll(m2, 1, 0) | np.roll(m2, 1, 1)
        arr[m2] = (255, 0, 0)
        im = Image.fromarray(arr)
        d = ImageDraw.Draw(im)
        for n, k, v in big:
            d.rectangle((v[1] - 2, v[2] - 2, v[3] + 2, v[4] + 2), outline=(255, 255, 0))
            lab = f"{name(k[0]).replace('leaf ', '')}/{name(k[1]).replace('leaf ', '')}"
            d.rectangle((v[1], v[2] - 13, v[1] + 7 * len(lab), v[2]), fill=(0, 0, 0))
            d.text((v[1] + 1, v[2] - 12), lab, fill=(255, 255, 0))
        im.save(f"{a.out}_{shot}_seams.png")
        print(f"[seams] wrote {a.out}_{shot}_seams.png")
print("[seams] summary: " + ", ".join(f"{s} {len(b)}" for s, b in total.items()))
if a.json:
    import json
    rows = []
    for s, b in total.items():
        for n, k, v in b:
            rows.append(dict(shot=s, a=int(k[0]), b=int(k[1]), px=int(n), box=[int(t) for t in v[1:5]], dist=float(v[5] / n)))
    json.dump(rows, open(a.json, "w"), indent=0)
    print("[seams] wrote", a.json)
