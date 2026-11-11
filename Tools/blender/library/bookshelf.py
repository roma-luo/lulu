"""env_bookshelf: one bay of the library's tall white shelving (chapter 2: 6 m high, the corridors are walls of these).

    bash Tools/cli/blender.sh --python Tools/blender/library/bookshelf.py -- --out Assets/Art/Generated/env/env_bookshelf_v1.fbx [--seed N]

2.3 m wide, 6 m high, 0.6 m deep, open on the front (-Y, Unity's +Z). A warm white carcass, ten shelves, and on each
a row of books as plain blocks: mostly pale spines (cream, grey-blue, sage, dusty rose), a few leaning, a few gaps,
here and there a book laid flat. No titles, no detail: at corridor distance they are a texture of soft colour.
Nothing saturated, and no orange (STYLE §4). The pivot is the middle of the bottom edge.
"""
import math
import pathlib
import random
import sys

sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
import bmesh
import lulu_bl as lb
from mathutils import Matrix, Vector

W, H, D = 2.3, 6.0, 0.6
SHELVES = 10
# Second pass (Docs/art/LOOK_STUDY.md, NOTES pass 8: "the shelves are a pale grey-white wall"). The spines were all
# pastels within a step of the white carcass, so a wall of books had one value. Now they are old cloth bindings:
# each still greyed, none orange, but they reach from cream down to deep slate and oxblood, and the back of the
# case is a dark recess, so every shelf is a dark band with a row of colours standing in it.
SPINES = [(0.90, 0.85, 0.72), (0.36, 0.46, 0.52), (0.42, 0.52, 0.38), (0.56, 0.30, 0.28), (0.78, 0.66, 0.40), (0.26, 0.32, 0.42),
          (0.66, 0.60, 0.54), (0.30, 0.40, 0.36), (0.72, 0.52, 0.46), (0.84, 0.80, 0.70)]
RECESS = (0.20, 0.16, 0.15)


def box(bm, size, at, colour, rot_y=0.0):
    """Adds a box to bm; returns its faces, already tagged with a colour layer value."""
    res = bmesh.ops.create_cube(bm, size=1.0)
    m = Matrix.Translation(at) @ Matrix.Rotation(rot_y, 4, "Y") @ Matrix.Diagonal((size[0], size[1], size[2], 1.0))
    bmesh.ops.transform(bm, matrix=m, verts=res["verts"])
    layer = bm.loops.layers.color.get("Col") or bm.loops.layers.color.new("Col")
    c = lb.col_bmesh(colour)
    for v in res["verts"]:
        for loop in v.link_loops:
            loop[layer] = c
    return res


def main():
    args = lb.args(lambda ap: ap.add_argument("--seed", type=int, default=1))
    lb.reset()
    rnd = random.Random(args.seed)
    bm = bmesh.new()
    t = 0.05                                   # thickness of the boards
    white, shade = (0.90, 0.86, 0.78), RECESS
    # carcass: two sides, a back, a top and a plinth
    box(bm, (t, D, H), (-W / 2 + t / 2, 0, H / 2), white)
    box(bm, (t, D, H), (W / 2 - t / 2, 0, H / 2), white)
    box(bm, (W, t, H), (0, D / 2 - t / 2, H / 2), shade)
    box(bm, (W, D, t * 1.6), (0, 0, H - t * 0.8), white)
    box(bm, (W, D, 0.18), (0, 0, 0.09), white)
    pitch = (H - 0.18 - t * 1.6) / SHELVES
    for s in range(SHELVES):
        z0 = 0.18 + s * pitch
        box(bm, (W - 2 * t, D - t, t), (0, -t / 2, z0 + t / 2), white)
        # a row of books standing on this shelf, with gaps
        x = -W / 2 + t + 0.03
        end = W / 2 - t - 0.03
        while x < end - 0.05:
            if rnd.random() < 0.09:                      # a gap
                x += rnd.uniform(0.08, 0.3)
                continue
            if rnd.random() < 0.06 and x + 0.3 < end:    # two or three books laid flat
                n = rnd.randint(2, 3)
                for k in range(n):
                    box(bm, (0.26, 0.2, 0.04), (x + 0.13, -0.08, z0 + t + 0.02 + k * 0.042), rnd.choice(SPINES))
                x += 0.3
                continue
            w = rnd.uniform(0.028, 0.065)
            h = rnd.uniform(0.62, 0.9) * (pitch - t - 0.03)
            depth = rnd.uniform(0.17, 0.23)
            lean = rnd.uniform(-0.2, 0.2) if rnd.random() < 0.08 else 0.0
            box(bm, (w, depth, h), (x + w / 2 + abs(lean) * h * 0.25, -0.1 + (0.23 - depth) / 2, z0 + t + h / 2), rnd.choice(SPINES), lean)
            x += w + abs(lean) * h * 0.5 + 0.004
    ob = lb.new_object("env_bookshelf", bm)
    lb.finish(ob, smooth=False)
    lb.export(args.out)


if __name__ == "__main__":
    main()
