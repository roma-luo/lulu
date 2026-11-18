"""One-off (river, twenty-second step): clear the cuts the cameras really see, with the smallest change on screen.

    bash Tools/cli/blender.sh --background --python Tools/diag/leaf_fix.py -- <out>_leafmesh.npz <cuts.json> <moves out.py>
        [--cap 45] [--only a,b ...] [--report]

<out>_leafmesh.npz: scene_layers.py --leaf-table (every leaf's real mesh, every stem tube, the cameras). <cuts.json>:
Tools/diag/leaf_seams.py --json (the cuts seen in the --id-pass pictures). Runs in Blender for its BVH trees: two leaves
clash when their meshes overlap, a stem when one of its segments passes through a leaf (not its own).

For every seen cut, biggest first, one of its two leaves (or the leaf that carries the stem) is changed by the candidate
that moves its outline least on screen (mean pixels of its rim, in the camera that moves most) among those that clear
this cut and make no new clash with anything: lifted or lowered (4..70 cm), turned (tilt / heading, or towards the
other leaf's plane, so the two lie closer to parallel, with a small lift), made smaller (8..22 %), or moved sideways
up to 50 cm. Pads lying on pads are not cuts (flat, a centimetre apart). Writes LEAF_MOVE (the old ones with the new
changes added on: offsets and turns add, scales multiply) and LEAF_SKIP as they are now in scene_layers.py.
"""
import ast
import functools
import json
import math
import re
import sys

import numpy as np
from mathutils import Vector
from mathutils.bvhtree import BVHTree

print = functools.partial(print, flush=True)

argv = sys.argv[sys.argv.index("--") + 1:]
MESH, CUTS, OUT = argv[0], argv[1], argv[2]
CAP = 100.0
MAX_TRIES = 400
ONLY = None
REPORT = "--report" in argv
if "--cap" in argv:
    CAP = float(argv[argv.index("--cap") + 1])
# how much of every leaf / stem the cameras see (pixels, all four id pictures): a new clash with something nobody sees
# is allowed as a second choice, and a leaf nobody much sees may be skipped as the last
VIS = {}
if "--ids" in argv:
    pre = argv[argv.index("--ids") + 1]
    for shot in ("boat", "low", "side", "close"):
        A_ = np.rint(np.load(f"{pre}_{shot}_id.npy")[..., 0]).astype(np.int64)
        u_, n_ = np.unique(A_, return_counts=True)
        for v_, c_ in zip(u_, n_):
            VIS[int(v_)] = VIS.get(int(v_), 0) + int(c_)
QUIET_LEAF, QUIET_STEM, SKIP_VIS = 300, 60, 1500


def quiet(key):
    if not VIS:
        return False
    if key[0] == "L":
        return VIS.get(key[1] + 1, 0) < QUIET_LEAF
    if key[0] == "T":
        o = tubes[key[1]]["o"]
        return VIS.get(300000 + o, 0) < QUIET_STEM
    return VIS.get(key[2] + 1, 0) < QUIET_LEAF
if "--only" in argv:
    ONLY = {tuple(sorted(int(v) for v in p.split(","))) for p in argv[argv.index("--only") + 1].split(";")}
SCENE = __file__.replace("\\", "/").rsplit("/Tools/", 1)[0] + "/Tools/blender/river/scene_layers.py"

# ---- the moves as they are now
src = open(SCENE, encoding="utf-8").read()
a_ = src.index("LEAF_MOVE = {")
b_ = src.index("\n}", a_) + 2
MOVES = ast.literal_eval(src[a_ + len("LEAF_MOVE = "):b_])
c_ = src.index("LEAF_SKIP = [")
SKIP = ast.literal_eval(src[c_ + len("LEAF_SKIP = "):src.index("]", c_) + 1])

# ---- the scene's leaves and stems
Z = np.load(MESH)
idx = Z["idx"]
nv, nf = Z["nv"], Z["nf"]
V, F = Z["verts"].astype(np.float64), Z["faces"]
frame, batch = Z["frame"], Z["batch"]
ov = np.concatenate([[0], np.cumsum(nv)])
of = np.concatenate([[0], np.cumsum(nf)])
L = {}
for k, i in enumerate(idx):
    at = frame[k, :3]
    t, h, r = frame[k, 3], frame[k, 4], frame[k, 5]
    v = V[ov[k]:ov[k + 1]]
    L[int(i)] = dict(at=at.copy(), t=t, h=h, r=r, b=str(batch[k]), v=v, f=F[of[k]:of[k + 1]].tolist(),
                     off=np.zeros(3), dt=0.0, dh=0.0, sc=1.0)


def rot(h, t):
    ch, sh, ct, st = math.cos(h), math.sin(h), math.cos(t), math.sin(t)
    rz = np.array(((ch, -sh, 0), (sh, ch, 0), (0, 0, 1)))
    ry = np.array(((ct, 0, st), (0, 1, 0), (-st, 0, ct)))
    return rz @ ry


for i, d in L.items():
    d["loc"] = (d["v"] - d["at"]) @ rot(d["h"], d["t"])        # = R^T (v - at), row-wise
    d["rim"] = d["loc"][-max(1, (len(d["loc"]) - 1) // 10):][::6]  # the outer ring, every sixth point
    d["n"] = rot(d["h"], d["t"])[:, 2]

tubes = []
to_ = Z["tube_owner"]
tn = Z["tube_n"]
tp = Z["tube_pts"].astype(np.float64)
otp = np.concatenate([[0], np.cumsum(tn)])
for k in range(len(tn)):
    tubes.append(dict(o=int(to_[k]), p=tp[otp[k]:otp[k + 1]], w=float(Z["tube_w"][k])))
tubes_of = {}
for k, t_ in enumerate(tubes):
    tubes_of.setdefault(t_["o"], []).append(k)

cams = []
for row in Z["cams"]:
    pos, tgt = np.array(row[:3]), np.array(row[3:])
    f = tgt - pos
    f /= np.linalg.norm(f)
    rt = np.cross(f, (0, 0, 1.0))
    rt /= np.linalg.norm(rt)
    up = np.cross(rt, f)
    cams.append((pos, f, rt, up))
FPX = 540.0 / math.tan(math.radians(22.0))         # pixels per unit at depth 1 (1080 high, 44 degrees)


def project(p):
    """p: (n, 3) -> per camera (n, 2) pixels or None when not in front"""
    out = []
    for pos, f, rt, up in cams:
        d = p - pos
        z = d @ f
        if (z < 0.3).any():
            out.append(None)
            continue
        x = 960 + FPX * (d @ rt) / z
        y = 540 - FPX * (d @ up) / z
        if ((x < -200) | (x > 2120) | (y < -200) | (y > 1280)).all():
            out.append(None)
            continue
        out.append(np.stack([x, y], 1))
    return out


def world(i, off=None, dt=0.0, dh=0.0, sc=1.0, pts=None):
    d = L[i]
    off = d["off"] if off is None else off
    loc = d["loc"] if pts is None else pts
    if off is d["off"] and dt == 0.0 and dh == 0.0 and sc == 1.0:
        dt, dh, sc = d["dt"], d["dh"], d["sc"]
    return d["at"] + off + (loc * sc) @ rot(d["h"] + dh, d["t"] + dt).T


def state_world(i, s):
    """the leaf's points in state s = (off, dt, dh, sc) (absolute deltas from the dump)"""
    return world(i, s[0], s[1], s[2], s[3])


BVH = {}


def bvh(i, s=None):
    d = L[i]
    if s is None:
        if i not in BVH:
            BVH[i] = BVHTree.FromPolygons([Vector(p) for p in world(i)], d["f"], all_triangles=True)
        return BVH[i]
    return BVHTree.FromPolygons([Vector(p) for p in state_world(i, s)], d["f"], all_triangles=True)


def tube_points(k, owner_off=None):
    t_ = tubes[k]
    o = t_["o"]
    p = t_["p"]
    if o in L:
        off = L[o]["off"] if owner_off is None else owner_off
        if len(p) == 13:
            w = np.linspace(0, 1, 13)[:, None]
            return p + w * off[None, :]
        return p + off[None, :]
    return p


# neighbours: leaves whose navels are within reach of each other
ids = sorted(L)
AT = np.array([L[i]["at"] for i in ids])
RR = np.array([L[i]["r"] for i in ids])


def near(i, extra=1.2):
    d = L[i]
    c = d["at"] + d["off"]
    dist = np.linalg.norm(AT - c, axis=1)
    m = dist < (RR + d["r"]) * 1.05 + extra
    return [ids[k] for k in np.nonzero(m)[0] if ids[k] != i and ids[k] not in SKIP]


def near_tubes(i, extra=1.5):
    d = L[i]
    c = d["at"] + d["off"]
    out = []
    for k, t_ in enumerate(tubes):
        if t_["o"] == i or t_["o"] in SKIP:
            continue
        p = tube_points(k)
        lo, hi = p.min(0), p.max(0)
        if (c > lo - d["r"] - extra).all() and (c < hi + d["r"] + extra).all():
            out.append(k)
    return out


def pierce(tree, p):
    for q in range(len(p) - 1):
        a, b = Vector(p[q]), Vector(p[q + 1])
        dv = b - a
        ln = dv.length
        if ln < 1e-6:
            continue
        hit = tree.ray_cast(a, dv / ln, ln)
        if hit[0] is not None:
            return True
    return False


def pads(i, j):
    return L[i]["b"] == "pads" and L[j]["b"] == "pads"


def clashes(i, s=None, nb=None, nt=None, tree=None):
    """everything leaf i (in state s, or as it is) clashes with: ('L', j) leaves, ('T', k) tubes through it,
    ('O', k, j) its own tubes through leaf j"""
    tree = bvh(i, s) if tree is None else tree
    nb = near(i) if nb is None else nb
    nt = near_tubes(i) if nt is None else nt
    out = set()
    for j in nb:
        if pads(i, j):
            continue
        if tree.overlap(bvh(j)):
            out.add(("L", j))
    for k in nt:
        if pierce(tree, tube_points(k)):
            out.add(("T", k))
    off = None if s is None else s[0]
    for k in tubes_of.get(i, []):
        p = tube_points(k, off)
        for j in nb:
            if pierce(bvh(j), p):
                out.add(("O", k, j))
    return out


def screen_cost(i, s):
    d = L[i]
    a = project(world(i, np.zeros(3), 0.0, 0.0, 1.0, pts=d["rim"]))          # as it was dumped
    b = project(world(i, s[0], s[1], s[2], s[3], pts=d["rim"]))
    worst = 0.0
    for pa, pb in zip(a, b):
        if pa is None or pb is None:
            continue
        inside = ((pa[:, 0] > -50) & (pa[:, 0] < 1970) & (pa[:, 1] > -50) & (pa[:, 1] < 1130))
        if not inside.any():
            continue
        worst = max(worst, float(np.linalg.norm(pa - pb, axis=1).mean()))
    return worst


def candidates(i, partner_n=None):
    d = L[i]
    o0, t0, h0, s0 = d["off"], d["dt"], d["dh"], d["sc"]
    out = []

    def add(off=(0, 0, 0), dt=0.0, dh=0.0, sc=1.0):
        out.append((o0 + np.array(off, float), t0 + dt, h0 + dh, s0 * sc))
    for dz in (0.04, 0.08, 0.12, 0.18, 0.25, 0.35, 0.5, 0.7):
        add((0, 0, dz))
        add((0, 0, -dz))
    for dt in (0, 0.05, -0.05, 0.1, -0.1, 0.15, -0.15, 0.22, -0.22, 0.3, -0.3):
        for dh in (0, 0.08, -0.08, 0.16, -0.16, 0.25, -0.25):
            if dt == 0 and dh == 0:
                continue
            for dz in (0, 0.08, -0.08, 0.16, -0.16, 0.3, -0.3):
                add((0, 0, dz), dt, dh)
    if partner_n is not None:
        n0 = rot(d["h"] + d["dh"], d["t"] + d["dt"])[:, 2]
        for fr in (0.3, 0.6, 1.0):
            n1 = n0 * (1 - fr) + partner_n * fr
            n1 /= np.linalg.norm(n1)
            t1, h1 = math.acos(max(-1, min(1, n1[2]))), math.atan2(n1[1], n1[0])
            # keep the heading close to the old one (the same normal can be written with heading + pi and -tilt)
            dh_ = (h1 - (d["h"] + d["dh"]) + math.pi) % math.tau - math.pi
            dt_ = t1 - (d["t"] + d["dt"])
            if abs(dh_) > 1.2:
                continue
            for dz in (0, 0.1, -0.1, 0.2, -0.2, 0.35, -0.35):
                add((0, 0, dz), dt_, dh_)
    for sc in (0.92, 0.85, 0.78, 0.72):
        for dz in (0, 0.1, -0.1, 0.2, -0.2):
            add((0, 0, dz), 0, 0, sc)
    for rr in (0.1, 0.2, 0.35, 0.5):
        for k in range(8):
            an = k / 8 * math.tau
            for dz in (0, 0.1, -0.1):
                add((math.cos(an) * rr, math.sin(an) * rr, dz))
    return out


def try_fix(i, target, partner_n=None, relaxed=False):
    """the cheapest change of leaf i that clears `target` (a clash key) and adds none (relaxed: none that is seen)"""
    nb, nt = near(i, extra=2.0), near_tubes(i, extra=2.0)
    old = clashes(i, None, nb, nt)
    cands = [(screen_cost(i, s), s) for s in candidates(i, partner_n)]
    cands.sort(key=lambda c: c[0])
    tried = 0
    for cost, s in cands:
        if cost > CAP:
            break
        # the stem's top may move at most 0.5 m sideways from where it was first
        if np.linalg.norm(s[0][:2]) > 0.75 or abs(s[0][2]) > 1.2:
            continue
        tried += 1
        if tried > MAX_TRIES:
            break
        tree = bvh(i, s)
        # the cut in hand first (cheap), then everything else
        if target[0] == "L" and tree.overlap(bvh(target[1])):
            continue
        if target[0] == "T" and pierce(tree, tube_points(target[1])):
            continue
        if target[0] == "O" and pierce(bvh(target[2]), tube_points(target[1], s[0])):
            continue
        new = clashes(i, s, nb, nt, tree)
        if target in new:
            continue
        if not new <= old and not (relaxed and all(k in old or quiet(k) for k in new)):
            continue
        return cost, s, old - new
    return None


def key_for(i, other):
    """the clash key, from leaf i's side, of a cut between leaf i and `other` ('leaf', j) or ('stem', k) / its own stem"""
    return other


if "--probe" in argv:
    # by hand: for leaves i and j (scene numbers), the cheapest changes of each that part them, whatever else they hit
    for pair in argv[argv.index("--probe") + 1].split(";"):
        i, j = [int(v) for v in pair.split(",")]
        for x, y in ((i, j), (j, i)):
            if x not in L or y not in L:
                continue
            nb, nt = near(x, extra=2.0), near_tubes(x, extra=2.0)
            old = clashes(x, None, nb, nt)
            cands = sorted(((screen_cost(x, s), s) for s in candidates(x, L[y]["n"])), key=lambda c: c[0])
            shown = 0
            print(f"[probe] move {x} ({L[x]['b']}, r {L[x]['r']:.1f}, seen {VIS.get(x + 1, 0)} px) off {y}; it clashes now with "
                  f"{sorted(old)}")
            for cost, s in cands:
                if np.linalg.norm(s[0][:2]) > 0.75 or abs(s[0][2]) > 1.2:
                    continue
                tree = bvh(x, s)
                if tree.overlap(bvh(y)):
                    continue
                new = clashes(x, s, nb, nt, tree)
                extra = sorted(k for k in new - old)
                print(f"[probe]   {cost:6.1f} px  off ({s[0][0]:.2f},{s[0][1]:.2f},{s[0][2]:.2f}) tilt {s[1]:+.2f} heading {s[2]:+.2f} "
                      f"scale {s[3]:.2f}  new: {[(k, VIS.get((k[1] if k[0] == 'L' else k[-1]) + 1, 0)) for k in extra]}")
                shown += 1
                if shown >= 6:
                    break
    sys.exit(0)

cuts = json.load(open(CUTS))
seen_pairs = {}
for c in cuts:
    k = (c["a"], c["b"])
    if k not in seen_pairs or c["px"] > seen_pairs[k]["px"]:
        seen_pairs[k] = dict(c, shots=[])
    seen_pairs[k]["shots"].append(c["shot"])
order = sorted(seen_pairs.values(), key=lambda c: -c["px"])


def decode(v):
    if v < 20000:
        return ("leaf", v - 1)
    if v < 299999:
        return ("head", v)
    return ("stem", v - 300000)


done, failed, notes = [], [], []
for c in order:
    A, B = decode(c["a"]), decode(c["b"])
    if A[0] == "head" or B[0] == "head":
        notes.append(f"head cut left (flower table): {c}")
        continue
    if ONLY and tuple(sorted((c["a"], c["b"]))) not in ONLY:
        continue
    tries = []
    if A[0] == "leaf" and B[0] == "leaf":
        i, j = A[1], B[1]
        if i not in L or j not in L or i in SKIP or j in SKIP:
            continue
        if pads(i, j):
            continue
        if not bvh(i).overlap(bvh(j)):
            continue                                                # cleared on the way
        for x, y in sorted(((i, j), (j, i)), key=lambda p: L[p[0]]["r"]):
            tries.append((x, ("L", y), L[y]["n"] if True else None))
    else:
        st, lf = (A, B) if A[0] == "stem" else (B, A)
        owner, j = st[1], lf[1]
        if j not in L or j in SKIP or owner in SKIP:
            continue
        ks = [k for k in tubes_of.get(owner, []) if pierce(bvh(j), tube_points(k))]
        if not ks:
            continue
        tries.append((j, ("T", ks[0]), None))
        if owner in L:
            tries.append((owner, ("O", ks[0], j), None))
    best = None
    for relaxed in (False, True):
        for x, key, pn in tries:
            r_ = try_fix(x, key, pn, relaxed)
            if r_ is not None and (best is None or r_[0] < best[1][0]):
                best = (x, r_)
        if best is not None:
            break
    tag = f"{c['a']}/{c['b']} ({c['px']} px, {','.join(c['shots'])})"
    if best is None:
        # the last resort: skip the smaller leaf, if hardly anything of it is seen
        sk = sorted((x for x, _, _ in tries), key=lambda x: L[x]["r"])
        sk = [x for x in sk if VIS and VIS.get(x + 1, 0) < SKIP_VIS]
        if sk:
            SKIP.append(sk[0])
            print(f"[fix] {tag}: SKIPPED leaf {sk[0]} ({L[sk[0]]['b']}, r {L[sk[0]]['r']:.1f}, {VIS.get(sk[0] + 1, 0)} px seen)")
            done.append((tag, sk[0], -1))
            continue
        failed.append(tag)
        print(f"[fix] FAILED {tag}")
        continue
    x, (cost, s, gone) = best
    d = L[x]
    d["off"], d["dt"], d["dh"], d["sc"] = s
    BVH.pop(x, None)
    done.append((tag, x, cost))
    print(f"[fix] {tag}: leaf {x} ({d['b']}, r {d['r']:.1f}) off ({s[0][0]:.2f},{s[0][1]:.2f},{s[0][2]:.2f}) tilt {s[1]:+.2f} "
          f"heading {s[2]:+.2f} scale {s[3]:.2f}: {cost:.1f} px; also cleared {len(gone) - 1}")

# ---- write the moves: the old ones with these on top
moves = {int(k): tuple(v) + (0.0, 0.0, 0.0, 0.0, 0.0, 1.0)[len(v):] for k, v in MOVES.items()}
changed = set()
for i, d in L.items():
    if np.linalg.norm(d["off"]) > 0 or d["dt"] or d["dh"] or d["sc"] != 1.0:
        o = moves.get(i, (0.0, 0.0, 0.0, 0.0, 0.0, 1.0))
        moves[i] = (o[0] + d["off"][0], o[1] + d["off"][1], o[2] + d["off"][2], o[3] + d["dt"], o[4] + d["dh"], o[5] * d["sc"])
        changed.add(i)
lines = ["LEAF_MOVE = {"]
for i in sorted(moves):
    m = moves[i]
    b_ = L[i]["b"] if i in L else "?"
    tail = f"   # {b_}" + (" (twenty-second step)" if i in changed else "")
    if abs(m[5] - 1.0) > 1e-6:
        lines.append(f"    {i}: ({m[0]:.2f}, {m[1]:.2f}, {m[2]:.2f}, {m[3]:.2f}, {m[4]:.2f}, {m[5]:.2f}),{tail}")
    else:
        lines.append(f"    {i}: ({m[0]:.2f}, {m[1]:.2f}, {m[2]:.2f}, {m[3]:.2f}, {m[4]:.2f}),{tail}")
lines.append("}")
lines.append(f"LEAF_SKIP = {sorted(SKIP)}")
open(OUT, "w").write("\n".join(lines) + "\n")
print(f"[fix] {len(done)} cleared, {len(failed)} failed: {failed}")
for n in notes:
    print("[fix]", n)
print("[fix] wrote", OUT)
