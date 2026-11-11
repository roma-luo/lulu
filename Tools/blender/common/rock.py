"""env_rock: a weathered boulder (chapter 1 wasteland, the banks of the stream).

    bash Tools/cli/blender.sh --python Tools/blender/common/rock.py -- --out Assets/Art/Generated/env/env_rock_v1.fbx

About 1.4 m across and 0.8 m high: knee to chest height on Lulu (1.1 m); scenes scale it from 0.4 to 3. A low-poly
lump of big flat planes (an icosphere pushed about and flattened underneath), edges lightly bevelled. Vertex
colour only: dust on top where the light falls, darker dust below. Pivot at the bottom centre. Sits a little into
the ground so no gap shows on a slope.

--seed N gives another shape.
"""
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
from mathutils import Vector, noise
import lulu_bl as lb


def main():
    def extra(ap):
        ap.add_argument("--seed", type=int, default=1)
        # --moss: the same lump as a mound of moss for the stream's banks (the reference scene's banks are soft
        # green mounds, never bare ground): moss greens instead of dust, yellow-green on top where light falls
        ap.add_argument("--moss", action="store_true")
    args = lb.args(extra)
    lb.reset()
    rnd = random.Random(args.seed)
    bm = bmesh.new()
    # moss is soft: a finer, rounder lump, shaded smooth; stone keeps its few flat planes
    bmesh.ops.create_icosphere(bm, subdivisions=3 if args.moss else 2, radius=0.7)
    offset = Vector((rnd.uniform(-50, 50), rnd.uniform(-50, 50), rnd.uniform(-50, 50)))
    stretch = Vector((rnd.uniform(0.85, 1.25), rnd.uniform(0.75, 1.1), rnd.uniform(0.55, 0.8)))
    for v in bm.verts:
        n = noise.noise(v.co * 1.3 + offset)                      # broad lumps, not grit
        v.co *= 1.0 + (0.18 if args.moss else 0.32) * n
        v.co = Vector((v.co.x * stretch.x, v.co.y * stretch.y, v.co.z * stretch.z))
        if v.co.z < -0.12:                                          # a flat underside, sunk a little
            v.co.z = -0.12
    ob = lb.new_object("env_rock", bm)
    lb.ground(ob)
    hi = max(v.co.z for v in ob.data.vertices)
    me = ob.data
    attr = me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    top, low = (lb.col((0.52, 0.72, 0.20)), lb.col((0.10, 0.38, 0.18))) if args.moss else (lb.col("dust"), lb.col("dust_dark"))
    for poly in me.polygons:
        # stone: one colour per face, by how much it faces the sky and how high it is: the planes read as planes
        t = max(0.0, min(1.0, 0.55 * (poly.normal.z * 0.5 + 0.5) + 0.45 * (poly.center.z / hi)))
        c = tuple(low[i] + (top[i] - low[i]) * t for i in range(4))
        for li in poly.loop_indices:
            if args.moss:
                # moss: the colour runs smoothly from the dark foot to the light crown, vertex by vertex
                tv = max(0.0, min(1.0, me.vertices[me.loops[li].vertex_index].co.z / hi)) ** 0.8
                attr.data[li].color = tuple(low[i] + (top[i] - low[i]) * tv for i in range(4))
            else:
                attr.data[li].color = c
    me.color_attributes.active_color = attr
    lb.finish(ob, bevel=0.0 if args.moss else 0.03, smooth=args.moss)
    lb.export(args.out)


if __name__ == "__main__":
    main()
