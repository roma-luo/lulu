"""prop_boat: the little wooden rowing boat of chapter 3 (LULU-river.jpg).

    bash Tools/cli/blender.sh --python Tools/blender/river/boat.py -- --out Assets/Art/Generated/prop/prop_boat_v1.fbx

3.0 m long, 1.3 m in the beam, 0.45 m deep: Lulu (1.1 m) sits on the after bench, the dog stands on the bow.
A plain clinker-ish hull with a pointed bow and a narrow stern, a gunwale strake in a lighter wood, two benches.
Warm orange-brown wood, darker inside, vertex colour only. The bow points along -Y (Unity's +Z); the pivot is under
the middle of the keel, so the game's seat (0, 0.08, -0.35) and bow (0, 0.3, 1.2) points land where they should.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb
from mathutils import Vector

LENGTH, BEAM, DEPTH = 3.0, 1.3, 0.45


def half_beam(t):
    """Half the width at station t (0 = stern, 1 = bow): fullest a little aft of the middle, a point at the bow."""
    stern = 0.42 + 0.58 * math.sin(min(1.0, t / 0.45) * math.pi * 0.5)       # the stern is narrow but not a point
    bow = math.cos(max(0.0, (t - 0.45) / 0.55) * math.pi * 0.5) ** 0.75      # the bow runs out to a point
    return BEAM * 0.5 * stern * bow


def sheer(t):
    """Height of the gunwale at station t: it lifts towards the bow, a little towards the stern."""
    return DEPTH + 0.16 * max(0.0, (t - 0.6) / 0.4) ** 2 + 0.05 * max(0.0, (0.2 - t) / 0.2) ** 2


def keel(t):
    """Height of the keel: flat along the middle, rising at both ends."""
    return 0.14 * max(0.0, (t - 0.72) / 0.28) ** 2 + 0.05 * max(0.0, (0.12 - t) / 0.12) ** 2


def hull(stations=16, ribs=5):
    bm = bmesh.new()
    grid = []
    for i in range(stations + 1):
        t = i / stations
        y = (0.5 - t) * LENGTH                       # the bow is at -Y
        hb, top, bot = half_beam(t), sheer(t), keel(t)
        row = []
        for j in range(-ribs, ribs + 1):
            u = j / ribs                             # -1 = port gunwale, 0 = keel, +1 = starboard gunwale
            # a round bilge: wide low down, turning up to the gunwale
            x = hb * math.copysign(abs(u) ** 0.55, u)
            z = bot + (top - bot) * abs(u) ** 2.2
            row.append(bm.verts.new((x, y, z)))
        grid.append(row)
    for i in range(stations):
        for j in range(2 * ribs):
            bm.faces.new((grid[i][j], grid[i + 1][j], grid[i + 1][j + 1], grid[i][j + 1]))
    # close the narrow stern with a transom
    bm.faces.new(list(reversed(grid[0])))
    ob = lb.new_object("hull", bm)
    return ob


def colour_hull(ob):
    me = ob.data
    attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    wood = lb.col("boat_wood")
    light = tuple(min(1.0, c * 1.18) for c in wood[:3]) + (1.0,)
    dark = tuple(c * 0.62 for c in wood[:3]) + (1.0,)
    for poly in me.polygons:
        inside = poly.normal.z > 0.25 or (abs(poly.normal.x) > 0.3 and poly.normal.x * poly.center.x < 0)
        for li in poly.loop_indices:
            co = me.vertices[me.loops[li].vertex_index].co
            c = dark if inside else wood
            # the top strake in a lighter wood, all round
            t = 0.5 - co.y / LENGTH
            if co.z > sheer(max(0.0, min(1.0, t))) - 0.07:
                c = light
            attr.data[li].color = c


FLOOR = 0.235      # the boat draws 0.16 m and bobs 0.04: the boards lie just over the highest the water comes


def floorboards(stations=14, strips=6):
    """Boards laid along the bottom, above the waterline. Without them the water's sheet, which is drawn at one
    height everywhere, showed inside the hull as a grey strip (the hull's bottom is under the surface)."""
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    wood = lb.PALETTE["boat_wood"]
    tones = [0.60, 0.70, 0.64, 0.74, 0.62, 0.68]
    for i in range(stations):
        t0, t1 = 0.02 + 0.88 * i / stations, 0.02 + 0.88 * (i + 1) / stations
        for j in range(strips):
            quad = []
            for t, u in ((t0, j), (t1, j), (t1, j + 1), (t0, j + 1)):
                w = half_beam(t) * 0.87
                quad.append(bm.verts.new((w * (u / strips * 2 - 1), (0.5 - t) * LENGTH, FLOOR)))
            f = bm.faces.new(quad)
            if f.normal.z < 0:
                f.normal_flip()
            c = lb.col_bmesh(tuple(v * tones[j % len(tones)] for v in wood))
            for loop in f.loops:
                loop[layer] = c
    ob = lb.new_object("floorboards", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    return ob


def box(name, size, at, colour):
    bm = bmesh.new()
    bmesh.ops.create_cube(bm, size=1.0)
    for v in bm.verts:
        v.co = Vector((v.co.x * size[0], v.co.y * size[1], v.co.z * size[2])) + Vector(at)
    ob = lb.new_object(name, bm)
    lb.paint(ob, colour)
    return ob


def main():
    args = lb.args()
    lb.reset()
    h = hull()
    # planking with some thickness, so the inside and the outside are both there
    import bpy
    bpy.context.view_layer.objects.active = h
    mod = h.modifiers.new("thick", "SOLIDIFY")
    mod.thickness = 0.035
    mod.offset = 1.0
    bpy.ops.object.modifier_apply(modifier=mod.name)
    colour_hull(h)
    bench_wood = tuple(c * 0.85 for c in lb.PALETTE["boat_wood"])
    parts = [h]
    for t, z in ((0.38, 0.30), (0.68, 0.33)):         # the after bench (Lulu's) and the forward one
        y = (0.5 - t) * LENGTH
        w = half_beam(t) * 2 * 0.8                    # inside the planking, where the hull has already narrowed
        parts.append(box("bench", (w, 0.26, 0.04), (0, y, z), bench_wood))
    # a small foredeck for the dog to stand on
    parts.append(box("foredeck", (half_beam(0.86) * 2 * 0.9, 0.42, 0.035), (0, (0.5 - 0.86) * LENGTH, sheer(0.86) - 0.06), bench_wood))
    boards = floorboards()
    for p in parts:
        lb.finish(p, bevel=0.012 if p is not h else 0.0, smooth=p is h)
    lb.finish(boards, bevel=0.0, smooth=False)
    parts.append(boards)
    ob = lb.join(parts, "prop_boat")
    lb.export(args.out)


if __name__ == "__main__":
    main()
