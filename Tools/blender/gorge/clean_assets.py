"""Gorge generated assets: Tripo GLB in, decimated <id>_clean.glb out (same method as the alpine batch).

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/gorge/clean_assets.py -- [--only id,id]

Reuses Tools/blender/desert/prep_alpine_assets.py unchanged (its source is exec'd here without its final main()),
with a new TABLE and one change: the size is NOT set; the model keeps its raw size (scale 1), its pivot is the
bounding box's bottom centre (z 0, x/y centred). Writes the "_COL" vertex colour like the alpine batch.
"""
import os
import sys

HERE = os.path.dirname(os.path.abspath(__file__))
SRC = os.path.abspath(os.path.join(HERE, "..", "desert", "prep_alpine_assets.py"))

code = open(SRC, encoding="utf-8").read()
assert code.rstrip().endswith("main()")
code = code.rstrip()[:-len("main()")]
ns = {"__file__": SRC, "__name__": "prep_alpine_assets"}
exec(compile(code, SRC, "exec"), ns)

ns["TABLE"].clear()
ns["TABLE"].update({
    "plant_gorge_shrub_low":   dict(kind="base", measure="width", size=0, tris=12000, part=None),
    "plant_gorge_shrub_round": dict(kind="base", measure="width", size=0, tris=12000, part=None),
    "plant_gorge_cliff_tree":  dict(kind="base", measure="width", size=0, tris=12000, part=None),
    "plant_gorge_dead_bush":   dict(kind="base", measure="width", size=0, tris=8000, part=None),
    "plant_gorge_reeds":       dict(kind="base", measure="width", size=0, tris=12000, part=None),
    "env_gorge_river_rock":    dict(kind="base", measure="width", size=0, tris=12000, part=None),
})

Matrix, Vector, np, log, vco = ns["Matrix"], ns["Vector"], ns["np"], ns["log"], ns["vco"]


def pivot_keep_size(me, kind, measure, size, cut_centre):
    co = vco(me)
    piv = np.array([(co[:, 0].min() + co[:, 0].max()) / 2, (co[:, 1].min() + co[:, 1].max()) / 2, co[:, 2].min()])
    me.transform(Matrix.Translation(Vector(-piv)))
    me.update()
    co = vco(me)
    dims = co.max(0) - co.min(0)
    log(f"pivot {tuple(round(float(v), 4) for v in piv)}; size kept: {dims[0]:.3f} x {dims[1]:.3f} x {dims[2]:.3f} m")
    return co, 1.0, piv


ns["pivot_and_scale"] = pivot_keep_size
sys.argv = [sys.argv[0], "--"] + (sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else [])
ns["main"]()
