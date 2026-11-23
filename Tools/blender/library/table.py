"""prop_table and prop_book_open: the reading table by the window and the open book on it (chapter 2, the
"Pages" sound; narrative: an open book on a wooden table by the window, its pages lifting).

    bash Tools/cli/blender.sh --python Tools/blender/library/table.py -- --out Assets/Art/Generated/prop/prop_table_v1.fbx
    bash Tools/cli/blender.sh --python Tools/blender/library/table.py -- --book --out Assets/Art/Generated/prop/prop_book_open_v1.fbx

Table: 0.9 m wide, 1.4 m long, 0.8 m high: the top is at Lulu's chest (he is 1.1 m), so he looks up a little at
the book. A thick top with a small overhang, four square legs set in from the corners, a stretcher at each end.
Wood, a little darker underneath. Pivot at the middle of the floor under it.

Book: 0.5 m across when open, 0.35 m deep, lying flat: two blocks of pages that rise towards the spine, on a
dark cover a finger wider than the pages. Paper, with the page edges a shade darker. Pivot at the middle of its
underside, so it sits on the table top.
"""
import pathlib
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
from mathutils import Matrix, Vector
import lulu_bl as lb


def box(bm, layer, lo, hi, top, side=None, bottom=None):
    """An axis-aligned block from `lo` to `hi`; its top, sides and underside each take a colour."""
    side = side or top
    bottom = bottom or side
    x0, y0, z0 = lo
    x1, y1, z1 = hi
    v = [bm.verts.new(p) for p in ((x0, y0, z0), (x1, y0, z0), (x1, y1, z0), (x0, y1, z0), (x0, y0, z1), (x1, y0, z1), (x1, y1, z1), (x0, y1, z1))]
    faces = [((4, 5, 6, 7), top), ((3, 2, 1, 0), bottom), ((0, 1, 5, 4), side), ((1, 2, 6, 5), side), ((2, 3, 7, 6), side), ((3, 0, 4, 7), side)]
    for idx, colour in faces:
        f = bm.faces.new([v[i] for i in idx])
        for loop in f.loops:
            loop[layer] = colour


def table(bm, layer):
    wood = lb.col_bmesh("wood")
    dark = tuple(c * 0.78 for c in wood[:3]) + (1.0,)
    light = tuple(min(1.0, c * 1.12) for c in wood[:3]) + (1.0,)
    w, l, h, t = 0.9, 1.4, 0.8, 0.06
    box(bm, layer, (-w / 2, -l / 2, h - t), (w / 2, l / 2, h), light, wood, dark)                  # the top
    inset, leg = 0.08, 0.07
    for sx in (-1, 1):
        for sy in (-1, 1):
            cx, cy = sx * (w / 2 - inset - leg / 2), sy * (l / 2 - inset - leg / 2)
            box(bm, layer, (cx - leg / 2, cy - leg / 2, 0.0), (cx + leg / 2, cy + leg / 2, h - t), wood, wood, dark)
    for sy in (-1, 1):                                                                             # a stretcher at each end
        cy = sy * (l / 2 - inset - leg / 2)
        box(bm, layer, (-(w / 2 - inset - leg), cy - 0.02, 0.18), (w / 2 - inset - leg, cy + 0.02, 0.24), wood, wood, dark)
    box(bm, layer, (-w / 2 + inset, -l / 2 + inset, h - t - 0.07), (w / 2 - inset, l / 2 - inset, h - t), wood, dark, dark)   # the apron
    return "prop_table"


def book(bm, layer):
    paper = lb.col_bmesh("paper")
    edge = tuple(c * 0.86 for c in paper[:3]) + (1.0,)
    cover = lb.col_bmesh("lulu_bag")
    half, depth = 0.25, 0.35
    box(bm, layer, (-half - 0.012, -depth / 2 - 0.012, 0.0), (half + 0.012, depth / 2 + 0.012, 0.012), cover)   # the cover
    # each half is a wedge: thin at the fore-edge, thick at the spine, the page surface a gentle slope
    for s in (-1, 1):
        x_out, x_in = s * half, s * 0.006
        z_out, z_in = 0.012 + 0.018, 0.012 + 0.045
        pts = [(x_out, -depth / 2, 0.012), (x_in, -depth / 2, 0.012), (x_in, depth / 2, 0.012), (x_out, depth / 2, 0.012),
               (x_out, -depth / 2, z_out), (x_in, -depth / 2, z_in), (x_in, depth / 2, z_in), (x_out, depth / 2, z_out)]
        v = [bm.verts.new(p) for p in pts]
        order = [((4, 5, 6, 7), paper), ((0, 1, 5, 4), edge), ((1, 2, 6, 5), edge), ((2, 3, 7, 6), edge), ((3, 0, 4, 7), edge)]
        for idx, colour in order:
            f = bm.faces.new([v[i] for i in (idx if s > 0 else tuple(reversed(idx)))])
            for loop in f.loops:
                loop[layer] = colour
    return "prop_book_open"


def main():
    args = lb.args(lambda ap: ap.add_argument("--book", action="store_true"))
    lb.reset()
    bm = bmesh.new()
    layer = bm.loops.layers.color.new("Col")
    name = book(bm, layer) if args.book else table(bm, layer)
    ob = lb.new_object(name, bm)
    ob.data.color_attributes.active_color = ob.data.color_attributes["Col"]
    import bpy
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    bpy.ops.object.mode_set(mode="EDIT")
    bpy.ops.mesh.select_all(action="SELECT")
    bpy.ops.mesh.normals_make_consistent(inside=False)
    bpy.ops.object.mode_set(mode="OBJECT")
    lb.finish(ob, bevel=0.0, smooth=False)
    lb.export(args.out)


if __name__ == "__main__":
    main()
