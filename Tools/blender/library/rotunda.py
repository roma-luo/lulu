"""env_library_rotunda: the wall of the library's round hall (chapter 2; keyframe 2).

    bash Tools/cli/blender.sh --python Tools/blender/library/rotunda.py -- --out Assets/Art/Generated/env/env_library_rotunda_v1.fbx

A ring wall 30 m across (inside radius 14.7 m), 10 m high and 0.6 m thick, with four round-arched doorways 4.4 m
wide and 6.25 m to the crown: the front door and the three corridors, at 0, 90, 180 and 270 degrees. A plinth at
the foot, a string course at 6.5 m, a row of tall pale windows above it (painted, not cut: big planes, no detail),
and a cornice on top where the glass dome's ribs spring from. Warm white, a little cooler towards the floor.

Only the wall: the dome's ribs, the floor and the colliders stay in the scene builder. Pivot: the centre of the
hall floor. Lulu is 1.1 m; the doorways are four times his height.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb

R_IN, R_OUT, HEIGHT = 14.7, 15.3, 10.0
SEG = 180                                       # 2 degrees each
DOOR_HALF = math.radians(8.0) * R_IN            # half the doorway's width (2.05 m): its edges fall on the 2-degree grid
JAMB = 4.2                                      # where the arch springs
LEVELS = [0.0, 0.5, 6.5, 6.75, 7.0, 9.0, 9.3, 10.0]


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


def opening_bottom(angle):
    """Height of the underside of the wall at this angle: 0 where it is solid, the arch over a doorway."""
    best = 0.0
    for c in (0.0, 0.5 * math.pi, math.pi, 1.5 * math.pi):
        d = math.atan2(math.sin(angle - c), math.cos(angle - c))
        x = d * R_IN
        if abs(x) < DOOR_HALF:
            best = max(best, JAMB + math.sqrt(DOOR_HALF * DOOR_HALF - x * x))
    return best


def is_window(mid_angle):
    """Tall narrow windows (1 m wide, 2 m high), one every 15 degrees, all the way round above the string course."""
    d = (math.degrees(mid_angle) - 7.0) % 15.0
    return min(d, 15.0 - d) < 2.0


def main():
    args = lb.args()
    lb.reset()
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    # The wall is a warm stone a clear step below white, the trim stays pale. A white wall in full sun left no
    # room for anything brighter: the light through the dome, drawn as added light, could not be seen on it
    # (flow notes, chapter 2).
    warm, cool, trim = lb.col_bmesh((0.84, 0.81, 0.74)), lb.col_bmesh((0.74, 0.76, 0.80)), lb.col_bmesh("paper")
    glass = lb.col_bmesh((0.80, 0.90, 0.96))

    def quad(pts, colours):
        f = bm.faces.new([bm.verts.new(p) for p in pts])
        for loop, c in zip(f.loops, colours):
            loop[layer] = c

    def wall_colour(z):
        return mix(mix(cool, warm, 0.35), warm, min(1.0, z / 6.0))

    def at(r, a, z):
        return (math.cos(a) * r, math.sin(a) * r, z)

    # The underside of each 2-degree column is sampled just inside its own two edges: a column in a doorway
    # follows the arch, a column of solid wall stands on the floor, and no column straddles a doorway's edge.
    nudge = 1e-4
    bottoms = [(opening_bottom(i / SEG * math.tau + nudge), opening_bottom((i + 1) / SEG * math.tau - nudge)) for i in range(SEG)]
    for i in range(SEG):
        a0, a1 = i / SEG * math.tau, (i + 1) / SEG * math.tau
        b0, b1 = bottoms[i]
        window = is_window((a0 + a1) * 0.5)
        zs0 = [b0] + [z for z in LEVELS if z > b0 + 1e-4]
        zs1 = [b1] + [z for z in LEVELS if z > b1 + 1e-4]
        # stack the bands from the top down so both edges have the same number of them
        n = min(len(zs0), len(zs1))
        zs0, zs1 = zs0[-n:], zs1[-n:]
        zs0[0], zs1[0] = b0, b1
        for k in range(n - 1):
            lo0, hi0, lo1, hi1 = zs0[k], zs0[k + 1], zs1[k], zs1[k + 1]
            mid = (hi0 + lo0) * 0.5
            if mid < 0.5:                                    # plinth: stands out a little
                rin, c_lo, c_hi = R_IN - 0.08, trim, trim
            elif 6.5 <= mid < 6.75 or mid > 9.3:             # string course and cornice
                rin, c_lo, c_hi = R_IN - 0.12, trim, trim
            elif window and 7.0 <= mid < 9.0:                # the painted windows
                rin, c_lo, c_hi = R_IN + 0.05, glass, mix(glass, warm, 0.25)
            else:
                rin, c_lo, c_hi = R_IN, wall_colour(lo0), wall_colour(hi0)
            # inside face (seen from the hall) and outside face (seen from the slope and the crest)
            quad([at(rin, a1, lo1), at(rin, a0, lo0), at(rin, a0, hi0), at(rin, a1, hi1)], [c_lo, c_lo, c_hi, c_hi])
            quad([at(R_OUT, a0, lo0), at(R_OUT, a1, lo1), at(R_OUT, a1, hi1), at(R_OUT, a0, hi0)], [c_lo, c_lo, c_hi, c_hi])
        # the top of the wall
        quad([at(R_IN - 0.12, a0, HEIGHT), at(R_OUT, a0, HEIGHT), at(R_OUT, a1, HEIGHT), at(R_IN - 0.12, a1, HEIGHT)], [trim] * 4)
        # the soffit of an arch
        if b0 > 0 or b1 > 0:
            c = mix(cool, warm, 0.2)
            quad([at(R_IN, a0, b0), at(R_IN, a1, b1), at(R_OUT, a1, b1), at(R_OUT, a0, b0)], [c] * 4)
    # the jambs: where solid wall meets a doorway, a flat face through the wall's thickness
    for i in range(SEG):
        a = i / SEG * math.tau
        before = bottoms[i - 1][1]                 # the column before this edge, at this edge
        after = bottoms[i][0]                      # the column after it
        # a jamb exists where one side is solid to the floor and the other starts at the arch's springing
        lo, hi = min(before, after), max(before, after)
        if lo == 0 and hi >= JAMB - 0.01:
            c = mix(cool, warm, 0.2)
            pts = [at(R_IN, a, 0), at(R_OUT, a, 0), at(R_OUT, a, hi), at(R_IN, a, hi)]
            if after > before:
                pts.reverse()
            quad(pts, [c] * 4)

    ob = lb.new_object("env_library_rotunda", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=False)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
