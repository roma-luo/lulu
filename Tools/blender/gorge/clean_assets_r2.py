"""Gorge generated assets, round 2 (2026-11-25): Tripo GLB in, <id>_clean.glb out, both in <id>/round_2/.

    bash Tools/cli/blender.sh --python <abs>/Tools/blender/gorge/clean_assets_r2.py -- [--only id,id] [--sharp 180]

Same as clean_assets.py (round 1, which reads and writes <id>/<id>.glb and is left as it was) except:
  - in and out are 01_source/generated/assets/<id>/round_2/<id>.glb -> <id>_clean.glb (+ prep_<id>.json there);
  - no decimation: round 2 was generated with Tripo's own face_limit 25000 (tris above that number = ratio 1.0),
    because cutting 1.4M faces to 8-12k in round 1 ate the leaf edges and the gaps between leaves;
  - give --sharp 180 so no hard edges are written (Unity works the normals out itself, GorgePropImport.cs).
The size is kept (Tripo's ~1 unit), pivot at the bottom centre, Tripo's texture baked to the "_COL" corner colour;
Tools/blender/desert/export_clean_fbx.py --src round_2/<id> then makes the FBX.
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
for aid in ("plant_gorge_shrub_low", "plant_gorge_shrub_round", "plant_gorge_cliff_tree", "plant_gorge_dead_bush",
            "plant_gorge_reeds", "env_gorge_river_rock"):
    ns["TABLE"][aid] = dict(kind="base", measure="width", size=0, tris=10 ** 9, part=None, folder=aid + "/round_2")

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
