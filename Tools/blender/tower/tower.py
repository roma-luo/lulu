"""env_tower: the white tower, its dome and the ring of columns that carries it (DECISIONS 2026-11-11,
LULU-tower.jpg; visible from every space of the game).

    bash Tools/cli/blender.sh --python Tools/blender/tower/tower.py -- --out Assets/Art/Generated/env/env_tower_v1.fbx

Every number is the one in Assets/Lulu/Scripts/Core/World.cs (change them together):
  the disc is at y = 5; sixteen columns on a ring of radius 52 m, each 1.5 m in radius, rise to y = 78;
  on them sits a dome 57 m in radius, flat underneath (the hall's ceiling), 4 m thick at the rim, swelling up
  into the foot of the shaft; the shaft tapers from 14 m to 7.7 m in radius and ends at y = 320 in a summit
  platform 9.1 m in radius.

Shapes: each column swells very slightly a third of the way up (so it reads as stone carrying weight, not a
pipe), on a stepped base, under a spreading capital. The dome is one smooth curve. The shaft has four slim
bands. Big planes, no ornament. Vertex colour: white, turning to the shadow white underneath things (the dome's
underside, the capitals' undersides), so the forms separate even when the whole tower is backlit.

Only to look at: the scene keeps simple cylinders as colliders. Pivot: on the tower's axis at y = 0, five metres
below the disc, so the model's heights are world heights.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb

DISC_Y, COLUMN_COUNT, COLUMN_RING, COLUMN_R, COLUMN_TOP = 5.0, 16, 52.0, 1.5, 78.0
DOME_R, DOME_THICK, TOWER_H, TOWER_R = 57.0, 4.0, 320.0, 14.0
SHAFT_TOP_R, SUMMIT_R = 7.7, 9.1


def mix(a, b, t):
    return tuple(a[i] + (b[i] - a[i]) * t for i in range(4))


def lathe(bm, layer, profile, segments, centre=(0.0, 0.0), cap_bottom=None, cap_top=None):
    """Revolves (radius, height, colour) triples round a vertical axis at `centre`; optional flat caps."""
    rows = []
    for r, z, colour in profile:
        rows.append(([bm.verts.new((centre[0] + math.cos(i / segments * math.tau) * r,
                                    centre[1] + math.sin(i / segments * math.tau) * r, z)) for i in range(segments)], colour))
    for k in range(len(rows) - 1):
        (lo, c0), (hi, c1) = rows[k], rows[k + 1]
        for i in range(segments):
            j = (i + 1) % segments
            f = bm.faces.new((lo[i], lo[j], hi[j], hi[i]))
            for loop in f.loops:
                loop[layer] = c0 if loop.vert in (lo[i], lo[j]) else c1
    if cap_bottom is not None:
        f = bm.faces.new(list(reversed(rows[0][0])))
        for loop in f.loops:
            loop[layer] = cap_bottom
    if cap_top is not None:
        f = bm.faces.new(rows[-1][0])
        for loop in f.loops:
            loop[layer] = cap_top


def main():
    args = lb.args()
    lb.reset()
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    white, shade = lb.col_bmesh("white"), lb.col_bmesh("white_shade")
    under = tuple(c * 0.90 for c in shade[:3]) + (1.0,)          # the underside of things: a step deeper

    # ---- the colonnade ----
    h = COLUMN_TOP - DISC_Y
    for k in range(COLUMN_COUNT):
        a = math.radians((k + 0.5) * 360.0 / COLUMN_COUNT)
        c = (math.cos(a) * COLUMN_RING, math.sin(a) * COLUMN_RING)
        profile = [
            (COLUMN_R * 1.9, DISC_Y, shade), (COLUMN_R * 1.9, DISC_Y + 0.9, white),          # plinth
            (COLUMN_R * 1.5, DISC_Y + 0.9, shade), (COLUMN_R * 1.5, DISC_Y + 1.8, white),     # second step
            (COLUMN_R * 1.0, DISC_Y + 2.2, mix(shade, white, 0.4)),
            (COLUMN_R * 1.06, DISC_Y + h * 0.33, white),                                      # the slight swell
            (COLUMN_R * 0.9, COLUMN_TOP - 4.0, white),
            (COLUMN_R * 0.95, COLUMN_TOP - 3.4, shade),                                       # necking
            (COLUMN_R * 2.3, COLUMN_TOP - 1.2, under),                                        # the capital spreads
            (COLUMN_R * 2.4, COLUMN_TOP - 1.2, white), (COLUMN_R * 2.4, COLUMN_TOP, white),   # abacus
        ]
        lathe(bm, layer, profile, 14, c, cap_bottom=shade, cap_top=white)

    # ---- the dome: flat underneath, one curve above, into the foot of the shaft ----
    dome = [(0.0, COLUMN_TOP, under), (DOME_R * 0.6, COLUMN_TOP, under), (DOME_R - 1.5, COLUMN_TOP, shade),
            (DOME_R, COLUMN_TOP + 0.8, shade), (DOME_R, COLUMN_TOP + DOME_THICK, white)]
    rise = 22.0                                                   # how far the curve climbs before it becomes the shaft
    steps = 10
    for i in range(1, steps + 1):
        t = i / steps
        r = TOWER_R + (DOME_R - TOWER_R) * (1.0 - math.sin(t * math.pi * 0.5)) ** 1.35
        z = COLUMN_TOP + DOME_THICK + rise * t ** 1.6
        dome.append((r, z, mix(white, shade, 0.25 * t)))
    lathe(bm, layer, dome, 64)
    shaft_foot = COLUMN_TOP + DOME_THICK + rise

    # ---- the shaft, with four slim bands, and the summit ----
    shaft = []
    bands = 4
    span = TOWER_H - 3.0 - shaft_foot
    for b in range(bands):
        z0 = shaft_foot + span * b / bands
        z1 = shaft_foot + span * (b + 1) / bands
        r0 = TOWER_R + (SHAFT_TOP_R - TOWER_R) * b / bands
        r1 = TOWER_R + (SHAFT_TOP_R - TOWER_R) * (b + 1) / bands
        shaft += [(r0, z0, mix(white, shade, 0.35)), (r1, z1 - 2.5, white),
                  (r1 * 1.07, z1 - 2.5, under), (r1 * 1.07, z1, white), (r1, z1, shade)]
    shaft += [(SHAFT_TOP_R, TOWER_H - 3.0, white), (SUMMIT_R, TOWER_H - 0.6, under), (SUMMIT_R, TOWER_H + 0.5, white)]
    lathe(bm, layer, shaft, 32, cap_top=white)

    ob = lb.new_object("env_tower", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    import bpy
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    lb.finish(ob, bevel=0.0, smooth=True)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
