"""fx_light_pool: the pool of light a shaft leaves on the floor (the library's round hall; goes with fx_light_shaft).

    bash Tools/cli/blender.sh --python Tools/blender/common/light_pool.py -- --out Assets/Art/Generated/fx/fx_light_pool_v1.fbx

A flat oval 3 m long and 2 m wide lying 2 cm above the floor, drawn with added light (Lulu/FireflyAdditive):
white, its ALPHA full over the middle third and falling to nothing at the edge, so it has no outline. The scene
turns its long axis away from the sun and stretches it as the sun gets lower. Pivot at its centre, on the floor.
"""
import math
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb


def main():
    args = lb.args()
    lb.reset()
    seg = 28
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    rings = [(0.0, 1.0), (0.4, 1.0), (0.75, 0.45), (1.0, 0.0)]          # radius (of 1), brightness
    rows = []
    for r, a in rings:
        if r == 0.0:
            rows.append(([bm.verts.new((0, 0, 0.02))] * seg, a))
        else:
            rows.append(([bm.verts.new((math.cos(i / seg * math.tau) * r * 1.0, math.sin(i / seg * math.tau) * r * 1.5, 0.02)) for i in range(seg)], a))
    for k in range(len(rows) - 1):
        (lo, a0), (hi, a1) = rows[k], rows[k + 1]
        for i in range(seg):
            j = (i + 1) % seg
            verts = [lo[i], hi[i], hi[j]] if k == 0 else [lo[i], hi[i], hi[j], lo[j]]
            f = bm.faces.new(verts)
            for loop in f.loops:
                loop[layer] = (1.0, 1.0, 1.0, a0 if loop.vert in lo else a1)
    ob = lb.new_object("fx_light_pool", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=False)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
