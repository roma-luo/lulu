"""The lotus seed head (莲蓬), from Tripo to a project asset (CLAUDE.md §5 step 4). Shared steps: lotus_prep.py.

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/river/prep_lotus_seed_head.py -- [--tris 2500] ...

In:  01_source/generated/assets/plant_lotus_seed_head/plant_lotus_seed_head_tripo.glb   (read only: ~192 k triangles,
     with its stem; a flat top with a dozen or so pits, a seed in each; sheet: sheet_a.jpg)
Out: 01_source/generated/assets/plant_lotus_seed_head/plant_lotus_seed_head_head.glb   (for the Blender river scene)
     Assets/Art/Generated/plant/plant_lotus_seed_head_v1.fbx                           (for Unity, later)

Colour, from the shape (Tripo's texture does not mark the seeds: it is never dark on the top, so it is not used):
  * seed: each pit, as one disc: faces inside the top's edge and more than --pit-depth below the highest top face
    within --pit-reach (the top domes, so there is no one level) are grouped into connected pieces; each piece
    is a pit whose disc reaches its furthest face (x --pit-grow); everything in a disc below the top -> deep
    slate (the seed and its pit read as one dark round seed, as in the sheet);
  * rim: a ring round the top (faces further out than --rim-r of the top's edge radius, sector by sector, that
    face up or lie within --rim-h of the top's level) -> ochre;
  * body: everything else -> sage;
  then --smooth-kinds passes of a majority vote over each face's edge neighbours clean up stray faces.
  The head's axis is the pod's own (cut centre -> middle of the pod): the pod sat 22 degrees off its stem in the
  GLB; after standing it up the flat top faces +Z within about 1 degree.
Layers: "Col", "Tip" (distance from the base, 0..1), "Kind" (body = red, rim = green, seed = blue), sRGB as on
screen. In the GLB: custom attributes "_COL", "_TIP", "_KIND" (see lotus_prep.write()).
"""
import argparse
import os
import sys

import numpy as np

sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lotus_prep as lp  # noqa: E402

ap = argparse.ArgumentParser()
lp.common_args(ap, "plant_lotus_seed_head", "plant_lotus_seed_head_tripo.glb", "plant_lotus_seed_head_head.glb",
               "plant_lotus_seed_head_v1.fbx", 2500, "triangles to decimate to (2000..3000)")
ap.add_argument("--pit-depth", type=float, default=0.015, help="seed: this far (head units) below the top round it, facing up")
ap.add_argument("--pit-reach", type=float, default=0.07, help="seed: 'the top round it' = the highest top face within this distance")
ap.add_argument("--pit-grow", type=float, default=1.0, help="seed: each pit's disc, as a multiple of its deep faces' spread")
ap.add_argument("--rim-r", type=float, default=0.86, help="rim: top faces further out than this-fraction of the top's edge radius")
ap.add_argument("--rim-h", type=float, default=0.05, help="rim: and side faces within this-fraction of the head's height under the top")
ap.add_argument("--smooth-kinds", type=int, default=2, help="passes of a majority vote over each face's neighbours")
ap.add_argument("--body", default="0.52,0.64,0.44", help="body colour, sRGB as on screen")
ap.add_argument("--rim", default="0.74,0.68,0.36", help="rim colour")
ap.add_argument("--seed", default="0.22,0.30,0.36", help="seed colour")
# (the pod's stem thickens into a collar before the pod, and the pod flares out gradually, so the automatic
# search finds no sudden widening; the slices: stem r ~0.04 to z 0.27, collar ~0.08 to 0.39, pod 0.15 at 0.417)
ap.set_defaults(cut="0.400")
args = ap.parse_args(sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
BODY, RIM, SEED = lp.rgb(args.body), lp.rgb(args.rim), lp.rgb(args.seed)
KIND = {"body": (1.0, 0.0, 0.0, 1.0), "rim": (0.0, 1.0, 0.0, 1.0), "seed": (0.0, 0.0, 1.0, 1.0)}
COLOUR = {"body": BODY, "rim": RIM, "seed": SEED}


def paint(me, co, H, R, ref):
    # The texture does not mark the seeds (on the top it is 0.37..0.71 bright, no dark pits), so the parts are
    # found from the shape:
    #   the top: faces facing up (normal z > 0.6) in the top quarter; its level, z_top, is their median height;
    #   its edge, sector by sector (36 round the axis): the furthest a top face reaches from the axis there;
    #   rim: a top face further out than --rim-r of its sector's edge, or a side face within --rim-h of the top;
    #   seed: inside the edge, more than --pit-depth below z_top, and facing up (the dome at the bottom of a pit;
    #   the pit's walls face sideways and stay body colour).
    polys = list(me.polygons)
    top = [p for p in polys if p.normal.z > 0.6 and p.center.z > H * 0.75]
    z_top = float(np.median([p.center.z for p in top]))
    sectors = np.zeros(36)
    for p in top:
        a = int((np.arctan2(p.center.y, p.center.x) + np.pi) / (2 * np.pi) * 36) % 36
        sectors[a] = max(sectors[a], (p.center.x ** 2 + p.center.y ** 2) ** 0.5)
    lp.log(f"top: {len(top)} faces, level z {z_top:.3f} (head height {H:.3f}); edge radius by sector {np.round(sectors.min(), 3)}..{np.round(sectors.max(), 3)}")
    # the top is not level (it domes), so "below the top" is measured against the top's highest face within
    # --pit-reach of each face, not against one height
    txy = np.array([(p.center.x, p.center.y) for p in top])
    tz = np.array([p.center.z for p in top])

    def edge_of(c):
        return sectors[int((np.arctan2(c.y, c.x) + np.pi) / (2 * np.pi) * 36) % 36] or R

    def below_top(c):
        near = np.hypot(txy[:, 0] - c.x, txy[:, 1] - c.y) < args.pit_reach
        return tz[near].max() - c.z if near.any() else 0.0

    # the pits: faces well below the top round them, grouped into connected pieces; each pit is then a disc
    # (its pieces' centre, out to their furthest face): everything in it below the top is the seed, so a
    # pit reads as one dark round seed, as in the sheet, not as a few dark slivers
    deep = {p.index for p in polys if p.center.z > H * 0.6 and (p.center.x ** 2 + p.center.y ** 2) ** 0.5 < edge_of(p.center) * args.rim_r
            and below_top(p.center) > args.pit_depth}
    nbrs = {}
    for p in polys:
        if p.index in deep:
            for ek in p.edge_keys:
                nbrs.setdefault(ek, []).append(p.index)
    adj = {i: set() for i in deep}
    for fs in nbrs.values():
        for a in fs:
            adj[a].update(b for b in fs if b != a)
    pits, seen = [], set()
    for i in deep:
        if i in seen:
            continue
        comp, stack = [], [i]
        seen.add(i)
        while stack:
            j = stack.pop()
            comp.append(j)
            for k in adj[j]:
                if k not in seen:
                    seen.add(k)
                    stack.append(k)
        if len(comp) >= 3:
            xy = np.array([(polys[j].center.x, polys[j].center.y) for j in comp])
            mid = xy.mean(0)
            pits.append((mid, np.hypot(*(xy - mid).T).max() * args.pit_grow))
    lp.log(f"pits: {len(pits)}, radius {min(r for _, r in pits):.3f}..{max(r for _, r in pits):.3f}")
    labels = []
    for p in polys:
        c = p.center
        r = (c.x ** 2 + c.y ** 2) ** 0.5
        outer = r > edge_of(c) * args.rim_r
        if not outer and c.z > H * 0.6 and below_top(c) > 0.002 and any(np.hypot(c.x - m[0], c.y - m[1]) < pr for m, pr in pits):
            labels.append("seed")
            continue
        if outer and ((p.normal.z > 0.6 and c.z > H * 0.75) or c.z > z_top - args.rim_h * H):
            labels.append("rim")
        else:
            labels.append("body")
    labels = lp.majority(me, labels, args.smooth_kinds)
    cols, kinds = [], []
    for p, lab in zip(me.polygons, labels):
        for _ in p.loop_indices:
            cols.extend(COLOUR[lab])
            kinds.extend(KIND[lab])
    lp.log("faces:", {k: labels.count(k) for k in KIND})
    # how flat the top is: the area-weighted normal of the top faces (should be close to +Z)
    n = np.zeros(3)
    for p in top:
        n += np.array(p.normal) * p.area
    n /= max(1e-9, np.linalg.norm(n))
    lp.log(f"mean normal of the top faces: {np.round(n, 3).tolist()} ({np.degrees(np.arccos(min(1.0, n[2]))):.1f} deg off +Z)")
    return [("Col", cols), ("Tip", lp.corner_tips(me, co)), ("Kind", kinds)]


lp.run(args, "plant_lotus_seed_head_head", paint)
