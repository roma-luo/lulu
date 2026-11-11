"""fx_light_shaft: a shaft of light falling through an opening (the library's dome, the gaps in the lotus roof).

    bash Tools/cli/blender.sh --python Tools/blender/common/light_shaft.py -- --out Assets/Art/Generated/fx/fx_light_shaft_v1.fbx

Two crossed sheets, 12 m long, 1.2 m wide where the light comes in at the top and 2.6 m wide where it lands, so it
reads from any side. It is drawn with added light (Lulu/FireflyAdditive), so the vertex colour is its brightness:
white, with the ALPHA carrying the shape of the beam: nothing at the two long edges, full along the middle,
fading in over the first metre at the top and out towards the foot. No hard edge anywhere.

Pivot: the foot of the shaft, on the floor. It stands straight up; the scene tilts it towards the sun and scales
its length. The game gives it its colour and strength through the material's tint.
"""
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb

LENGTH, TOP, FOOT = 12.0, 1.2, 2.6
ACROSS = [(-1.0, 0.0), (-0.45, 1.0), (0.45, 1.0), (1.0, 0.0)]           # position across the beam, brightness
ALONG = [(0.0, 0.0), (0.08, 0.35), (0.35, 0.8), (0.8, 1.0), (0.93, 0.7), (1.0, 0.0)]   # height (0 = foot), brightness


def sheet(bm, layer, turned):
    rows = []
    for t, bright_along in ALONG:
        half = (FOOT + (TOP - FOOT) * t) * 0.5
        row = []
        for s, bright_across in ACROSS:
            p = (0.0, s * half, t * LENGTH) if turned else (s * half, 0.0, t * LENGTH)
            row.append((bm.verts.new(p), bright_along * bright_across))
        rows.append(row)
    for k in range(len(rows) - 1):
        for i in range(len(ACROSS) - 1):
            quad = [rows[k][i], rows[k][i + 1], rows[k + 1][i + 1], rows[k + 1][i]]
            f = bm.faces.new([q[0] for q in quad])
            for loop, (_, a) in zip(f.loops, quad):
                loop[layer] = (1.0, 1.0, 1.0, a)


def main():
    args = lb.args()
    lb.reset()
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    sheet(bm, layer, False)
    sheet(bm, layer, True)
    ob = lb.new_object("fx_light_shaft", bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    lb.finish(ob, bevel=0.0, smooth=False)
    ob.data.materials[0].use_backface_culling = False
    lb.export(args.out)


if __name__ == "__main__":
    main()
