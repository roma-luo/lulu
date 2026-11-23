"""One-off: find leaves cutting through leaves and stems cutting through leaves in the river (scene_layers.py, twenty-first
step), and work out the smallest LEAF_MOVE / LEAF_SKIP that clears them.

    python Tools/diag/leaf_untangle.py <out>_leaves.json [--solve] [--all] [--out moves.py]

<out>_leaves.json comes from scene_layers.py --leaf-table. Every leaf is a disc (navel, radius, normal); a leaf is cupped
and waved, so a disc counts as a slab +-BOWL x radius thick and only the inner RIM_K of its radius counts. Two leaves
clash when the line where their planes meet crosses both discs over more than MIN_CUT metres; a stem clashes with a leaf
(not its own) when it passes through that leaf's disc. A clash is "seen" when its middle is in a camera's frame within
SEEN_FAR metres (rough: nothing in front is checked).

--solve: greedily, for each clash (seen ones first, then the rest with --all), move one of the two leaves (the smaller
first) by the smallest step that leaves it with no clash at all: up or down first (5..45 cm), then sideways (up to
60 cm), then both; its stem's top goes with it. If neither leaf can be cleared, the smaller one is skipped. Prints the
LEAF_MOVE / LEAF_SKIP to paste into the LOOK block (and writes them to --out).
"""
import argparse
import json
import math

import numpy as np

ap = argparse.ArgumentParser()
ap.add_argument("table")
ap.add_argument("--solve", action="store_true")
ap.add_argument("--all", action="store_true", help="solve the unseen clashes too")
ap.add_argument("--out", default="")
ap.add_argument("--start", default="", help="a moves file from an earlier pass to start from")
ap.add_argument("--skip-max", type=float, default=2.2, help="leaves bigger than this (radius, m) are never skipped")
a = ap.parse_args()

RIM_K = 0.92
BOWL = 0.05
MIN_CUT = 0.08
SEEN_FAR = 40.0
SKIP_BATCHES = {"pads", "details"}

T = json.load(open(a.table))
leaves = {}
for i, at, r, nrm, bn in T["leaves"]:
    if bn in SKIP_BATCHES:
        continue
    leaves[i] = dict(c=np.array(at), r=r, n=np.array(nrm) / np.linalg.norm(nrm), b=bn, off=np.zeros(3))
stems = []
for owner, pts, w in T["stems"]:
    stems.append(dict(o=owner, p=np.array(pts), w=w))
stems_of = {}
for k, s_ in enumerate(stems):
    stems_of.setdefault(s_["o"], []).append(k)

cams = {}
fy = math.tan(math.radians(T["fov_y"]) * 0.5)
fx = fy * T["aspect"]
for name, (pos, tgt) in T["cams"].items():
    pos, tgt = np.array(pos), np.array(tgt)
    f = tgt - pos
    f /= np.linalg.norm(f)
    rt = np.cross(f, (0, 0, 1.0))
    rt /= np.linalg.norm(rt)
    up = np.cross(rt, f)
    cams[name] = (pos, f, rt, up)


IDS = None
ARR = None


def occluders():
    global IDS, ARR
    IDS = list(leaves)
    ARR = (np.array([leaves[i]["c"] + leaves[i]["off"] for i in IDS]), np.array([leaves[i]["n"] for i in IDS]),
           np.array([leaves[i]["r"] * 0.9 for i in IDS]))


def seen(p, exclude=()):
    """The cameras that see point p: in the frame, within SEEN_FAR, and no other leaf disc between (exclude: the leaves the
    point lies on)."""
    if ARR is None:
        occluders()
    C_, N_, Rr = ARR
    out = []
    for name, (pos, f, rt, up) in cams.items():
        d = p - pos
        z = d @ f
        if z <= 0.3 or z > SEEN_FAR:
            continue
        x, y = (d @ rt) / (z * fx), (d @ up) / (z * fy)
        if abs(x) >= 1.0 or abs(y) >= 1.0:
            continue
        dist = np.linalg.norm(d)
        dirn = d / dist
        den = N_ @ dirn
        with np.errstate(divide="ignore", invalid="ignore"):
            t = ((C_ - pos) @ np.zeros(3) + np.einsum("ij,ij->i", C_ - pos, N_)) / den
        hitp = pos + np.outer(t, dirn)
        ok = (np.abs(den) > 1e-4) & (t > 0.2) & (t < dist - 0.15) & (np.linalg.norm(hitp - C_, axis=1) < Rr)
        for e in exclude:
            if e in IDS:
                ok[IDS.index(e)] = False
        if not ok.any():
            out.append(name)
    return out


def seen_c(c):
    """seen() of a clash: any of its middle and two ends (a stem's: its one point)."""
    ex = (c[1], c[2]) if c[0] == "leaf" else (c[2], stems[c[1]]["o"])
    out = set()
    for q in c[4]:
        out.update(seen(q, ex))
    return sorted(out)


def centre(i):
    L = leaves[i]
    return L["c"] + L["off"]


def chord(c, r, p0, d):
    w = c - p0
    t = w @ d
    h2 = w @ w - t * t
    if h2 >= r * r:
        return None
    s = math.sqrt(r * r - h2)
    return t - s, t + s


def leaf_clash(i, j):
    """Length of the cut (metres) where leaves i and j pass through each other, and its middle; (0, None) if none."""
    A, B = leaves[i], leaves[j]
    ca, cb = centre(i), centre(j)
    ra, rb = A["r"] * RIM_K, B["r"] * RIM_K
    if np.linalg.norm(ca - cb) > ra + rb:
        return 0.0, None
    na, nb = A["n"], B["n"]
    d = np.cross(na, nb)
    dn = np.linalg.norm(d)
    best, mid = 0.0, None
    if dn < 0.08:
        # nearly parallel: they clash if their planes are within the slabs and they overlap
        gap = abs((cb - ca) @ na)
        if gap < BOWL * (A["r"] + B["r"]) * 0.5:
            lat = (cb - ca) - ((cb - ca) @ na) * na
            ov = ra + rb - np.linalg.norm(lat)
            if ov > MIN_CUT:
                m_ = (ca + cb) * 0.5
                return ov, (m_, m_, m_)
        return 0.0, None
    d = d / dn
    for oa in (-BOWL * A["r"], 0.0, BOWL * A["r"]):
        for ob in (-BOWL * B["r"], 0.0, BOWL * B["r"]):
            pa, pb = ca + na * oa, cb + nb * ob
            da, db = na @ pa, nb @ pb
            # a point on both planes: (da (nb x u) + db (u x na)) / |u|^2 with u = na x nb = d x dn
            p0 = (da * np.cross(nb, d) + db * np.cross(d, na)) / dn
            ia, ib = chord(pa, ra, p0, d), chord(pb, rb, p0, d)
            if ia is None or ib is None:
                continue
            lo, hi = max(ia[0], ib[0]), min(ia[1], ib[1])
            if hi - lo > best:
                best, mid = hi - lo, (p0 + d * (lo + hi) * 0.5, p0 + d * (lo + 0.1 * (hi - lo)), p0 + d * (hi - 0.1 * (hi - lo)))
    if best < MIN_CUT:
        return 0.0, None
    return best, mid


def stem_points(k):
    s_ = stems[k]
    p = s_["p"]
    if s_["o"] in leaves:
        off = leaves[s_["o"]]["off"]
        n = len(p)
        w = np.linspace(0, 1, n)[:, None]
        return p + w * off[None, :]
    return p


def stem_clash(k, i):
    """Where stem k passes through leaf i (not its own), or None."""
    if stems[k]["o"] == i:
        return None
    L = leaves[i]
    c, n, r = centre(i), L["n"], L["r"] * 0.88
    p = stem_points(k)
    s = (p - c) @ n
    for q in range(len(p) - 1):
        if (s[q] < 0) != (s[q + 1] < 0):
            t = s[q] / (s[q] - s[q + 1])
            x = p[q] + (p[q + 1] - p[q]) * t
            if np.linalg.norm(x - c) < r:
                return x
    return None


# a grid for neighbours
CELL = 12.0
grid = {}
for i, L in leaves.items():
    grid.setdefault((int(L["c"][0] // CELL), int(L["c"][1] // CELL)), []).append(i)
sgrid = {}
for k, s_ in enumerate(stems):
    lo, hi = s_["p"].min(0), s_["p"].max(0)
    for gx in range(int(lo[0] // CELL), int(hi[0] // CELL) + 1):
        for gy in range(int(lo[1] // CELL), int(hi[1] // CELL) + 1):
            sgrid.setdefault((gx, gy), []).append(k)


def near_leaves(i):
    c = leaves[i]["c"]
    gx, gy = int(c[0] // CELL), int(c[1] // CELL)
    out = []
    for x in (gx - 1, gx, gx + 1):
        for y in (gy - 1, gy, gy + 1):
            out += grid.get((x, y), [])
    return [j for j in out if j != i]


def near_stems(i):
    c = leaves[i]["c"]
    gx, gy = int(c[0] // CELL), int(c[1] // CELL)
    out = set()
    for x in (gx - 1, gx, gx + 1):
        for y in (gy - 1, gy, gy + 1):
            out.update(sgrid.get((x, y), []))
    return out


def clashes_of(i, skipped):
    """Every clash leaf i takes part in: its disc against the others and their stems, and its own stems against the others."""
    out = []
    if i in skipped:
        return out
    for j in near_leaves(i):
        if j in skipped:
            continue
        cut, mid = leaf_clash(i, j)
        if cut > 0:
            out.append(("leaf", min(i, j), max(i, j), cut, mid))
    for k in near_stems(i):
        o = stems[k]["o"]
        if o in skipped:
            continue
        x = stem_clash(k, i)
        if x is not None:
            out.append(("stem", k, i, 0.0, (x, x, x)))
    for k in stems_of.get(i, []):
        for j in near_leaves(i):
            if j in skipped:
                continue
            x = stem_clash(k, j)
            if x is not None:
                out.append(("stem", k, j, 0.0, (x, x, x)))
    return out


def all_clashes(skipped):
    seen_keys, out = set(), []
    for i in leaves:
        for c in clashes_of(i, skipped):
            key = c[:3]
            if key not in seen_keys:
                seen_keys.add(key)
                out.append(c)
    return out


def report(cl, title):
    vis = [c for c in cl if seen_c(c)]
    ff = [c for c in vis if c[0] == "leaf" and leaves[c[1]]["b"] == "leaves_far" and leaves[c[2]]["b"] == "leaves_far"]
    print(f"[untangle]   seen: {sum(c[0] == 'leaf' for c in vis) - len(ff)} leaf-leaf (not far wall), {len(ff)} far wall against far wall, "
          f"{sum(c[0] == 'stem' for c in vis)} stem-leaf")
    print(f"[untangle] {title}: {len(cl)} clashes ({sum(c[0] == 'leaf' for c in cl)} leaf-leaf, {sum(c[0] == 'stem' for c in cl)} "
          f"stem-leaf), {len(vis)} seen from a camera")
    for c in sorted(vis, key=lambda c: -c[3])[:60]:
        if c[0] == "leaf":
            print(f"   leaf {c[1]} ({leaves[c[1]]['b']}, r {leaves[c[1]]['r']:.1f}) x leaf {c[2]} ({leaves[c[2]]['b']}, r "
                  f"{leaves[c[2]]['r']:.1f}): cut {c[3]:.2f} m at ({c[4][0][0]:.1f}, {c[4][0][1]:.1f}, {c[4][0][2]:.1f}) seen {seen_c(c)}")
        else:
            o = stems[c[1]]["o"]
            print(f"   stem {c[1]} (of leaf {o}) through leaf {c[2]} ({leaves[c[2]]['b']}): at ({c[4][0][0]:.1f}, {c[4][0][1]:.1f}, "
                  f"{c[4][0][2]:.1f}) seen {seen_c(c)}")
    return vis


skipped = set()
cl = all_clashes(skipped)
report(cl, "before")
if a.solve:
    # each leaf's tilt and heading, from its normal (scene_layers: rot = RotZ(heading) RotY(tilt), normal = rot z)
    for i, L in leaves.items():
        n_ = L["n"]
        L["t0"] = math.acos(max(-1.0, min(1.0, n_[2])))
        L["h0"] = math.atan2(n_[1], n_[0])
        L["n0"] = n_.copy()
        L["dt"] = 0.0

    def set_tilt(i, dt):
        L = leaves[i]
        L["dt"] = dt
        t = L["t0"] + dt
        h = L["h0"]
        L["n"] = np.array((math.sin(t) * math.cos(h), math.sin(t) * math.sin(h), math.cos(t))) if dt else L["n0"].copy()

    if a.start:
        g_ = {}
        exec(open(a.start).read(), g_)
        for i, (dx, dy, dz, dt, dh) in g_["LEAF_MOVE"].items():
            if i in leaves:
                leaves[i]["off"] = np.array((dx, dy, dz))
                set_tilt(i, dt)
        skipped.update(i for i in g_["LEAF_SKIP"] if i in leaves)
        occluders()
        for i in skipped:
            ARR[2][IDS.index(i)] = 0.0
        cl = all_clashes(skipped)
        print(f"[untangle] from {a.start}: {len(cl)} clashes")
    cands = []
    for dz in (0.1, 0.2, 0.35, 0.5, 0.75, 1.0, 1.4):
        cands += [((0, 0, dz), 0.0), ((0, 0, -dz), 0.0)]
    for dt in (0.1, 0.2, 0.3, 0.45):
        for dz in (0.0, 0.2, -0.2, 0.4, -0.4):
            cands += [((0, 0, dz), dt), ((0, 0, dz), -dt)]
    for rr in (0.3, 0.6, 1.0):
        for k in range(8):
            ang = k / 8 * math.tau
            for dz in (0.0, 0.3, -0.3):
                cands.append(((math.cos(ang) * rr, math.sin(ang) * rr, dz), 0.0))
    cands.sort(key=lambda c: abs(c[0][0]) + abs(c[0][1]) + abs(c[0][2]) + 2.0 * abs(c[1]))

    def solving(c):
        return not (c[0] == "leaf" and leaves[c[1]]["b"] == "leaves_far" and leaves[c[2]]["b"] == "leaves_far")

    def vis_count(cl_):
        return sum(1 for c in cl_ if solving(c) and seen_c(c))

    def try_clear(i, key):
        base, base_dt = leaves[i]["off"].copy(), leaves[i]["dt"]
        old = clashes_of(i, skipped)
        v_old, n_old = vis_count(old), len(old)
        for off, dt in cands:
            leaves[i]["off"] = base + np.array(off)
            set_tilt(i, base_dt + dt)
            new = clashes_of(i, skipped)
            if any(c[:3] == key for c in new):
                continue
            if len(new) > n_old:
                continue
            if vis_count(new) < v_old:
                return True
        leaves[i]["off"] = base
        set_tilt(i, base_dt)
        return False

    vis0 = [c for c in cl if solving(c) and seen_c(c)]
    order = sorted(vis0, key=lambda c: -c[3])
    print(f"[untangle] solving {len(order)} seen clashes (FAR against FAR left alone: "
          f"{sum(1 for c in cl if not solving(c))} of them, dark and far)")
    for c in order:
        key = c[:3]
        if c[0] == "leaf":
            pair = [c[1], c[2]]
            if c[1] in skipped or c[2] in skipped or leaf_clash(c[1], c[2])[0] <= 0:
                continue
        else:
            o = stems[c[1]]["o"]
            if c[2] in skipped or o in skipped or stem_clash(c[1], c[2]) is None:
                continue
            pair = [c[2]] + ([o] if o in leaves else [])
        pair.sort(key=lambda i: leaves[i]["r"])
        if not any(try_clear(i, key) for i in pair):
            if leaves[pair[0]]["r"] <= a.skip_max:
                skipped.add(pair[0])
                ARR[2][IDS.index(pair[0])] = 0.0
    moves = {i: (L["off"], L["dt"]) for i, L in leaves.items() if np.linalg.norm(L["off"]) > 0 or L["dt"]}
    cl2 = all_clashes(skipped)
    occluders()
    for i in skipped:
        ARR[2][IDS.index(i)] = 0.0
    vis2 = [c for c in cl2 if solving(c) and seen_c(c)]
    print(f"[untangle] after: {len(cl2)} clashes in all, {len(vis2)} seen (not FAR-FAR)")
    for c in vis2[:30]:
        print("   still:", c[0], c[1], c[2], f"{c[3]:.2f}", seen_c(c))
    lines = ["LEAF_MOVE = {"]
    for i in sorted(moves):
        o, dt = moves[i]
        lines.append(f"    {i}: ({o[0]:.2f}, {o[1]:.2f}, {o[2]:.2f}, {dt:.2f}, 0.0),   # {leaves[i]['b']}, r {leaves[i]['r']:.1f}")
    lines.append("}")
    lines.append(f"LEAF_SKIP = {sorted(skipped)}")
    txt = "\n".join(lines)
    print(f"[untangle] {len(moves)} moved, {len(skipped)} skipped: {sorted((i, leaves[i]['b'], round(leaves[i]['r'], 1)) for i in skipped)}")
    if a.out:
        open(a.out, "w").write(txt + "\n")
        print("[untangle] wrote", a.out)
