"""The near valley walls as real rock (scene_alpine.py WALL; MOUNTAIN_LOD='model').

Roma 2026-11-20, on the side view with the projected paintings: "你这个现在是生成的图片吗？这样不行啊！我觉得你还不
如你原来的模型". So the walls the walk passes close to (the valley walls, B's two near walls, the near spurs) are no
longer painted pictures: they are the high-detail terrain itself (the bake's source, welded, no decimation), carved at
render time by a true displacement (Cycles adaptive subdivision) and coloured by a world-space procedural material lit
by the scene's sun and sky, with real cast shadows. The far mountains and the cloud sea keep their baked paintings.

One function makes both the form and the colour (so the colour bands sit on the ledges):
  strata  t = position . tilt (the tilted bedding plane, MTN strata_tilt), wandered by a slow noise; two scales of
          layers (major, minor). Each layer is hard or soft (a hash of its index): a hard layer bulges out with a
          rounded lower slope and a crisp top lip (a ledge, a cornice); a soft layer sinks in a little.
  gullies vertical grooves: ridged noise stretched along z (they run down the face); buttresses: a broad
          stretched noise pushing whole ribs out.
  all of it only on steep faces (by the normal): gentle slopes stay smooth grass.
Colour (albedo, lit by the scene): per major layer an ochre / rust / pale tone, hard layers paler; snow above snow_z
on faces turned up, on the ledges' tops above ledge_snow_z and in the gullies above gully_snow_z; grass on gentle
low slopes, its lowest part exactly the meadow's own ground colours (BLADE ground / ground2 by the same noise) with
the same unlit share (BLADE ground_emit), so the wall's foot and the meadow are one field.
Shade: an unlit share of the albedo (`emit`), tinted cool (`shade_tint`), and a sky fill (`fill`, stronger on faces
turned up): the shadows go deep cool blue-violet and keep their strata.
"""
import math

import bpy
import numpy as np


def _boundary_weight(co, quads, rings):
    """0 on the mesh's open boundary (where it meets the floor, other pieces, the near/far terrain seam), rising to 1
    over `rings` rings of vertices: no displacement there, so no cracks"""
    n = len(co)
    e = np.concatenate([quads[:, [0, 1]], quads[:, [1, 2]], quads[:, [2, 3]], quads[:, [3, 0]]])
    e = np.sort(e, axis=1)
    key = e[:, 0].astype(np.int64) * n + e[:, 1]
    uk, cnt = np.unique(key, return_counts=True)
    b = uk[cnt == 1]
    w = np.ones(n, np.float32)
    on = np.zeros(n, bool)
    on[(b // n).astype(np.int64)] = True
    on[(b % n).astype(np.int64)] = True
    ue = np.stack([uk // n, uk % n], -1).astype(np.int64)
    front = on.copy()
    level = np.full(n, rings, np.float32)
    level[on] = 0
    seen = on.copy()
    for r in range(1, rings):
        nb = np.zeros(n, bool)
        nb[ue[front[ue[:, 0]], 1]] = True
        nb[ue[front[ue[:, 1]], 0]] = True
        nb &= ~seen
        level[nb] = r
        seen |= nb
        front = nb
    w = level / float(rings)
    return w * w * (3 - 2 * w)


def build_mesh(name, CO, Q, coll, rings):
    """one welded mesh from the source quads (vertices shared as in the source grid), with the undisplaced position
    (P0) and the boundary weight (wedge) as attributes"""
    used, inv = np.unique(Q.ravel(), return_inverse=True)
    v = CO[used].astype(np.float32)
    q = inv.reshape(-1, 4).astype(np.int32)
    me = bpy.data.meshes.new(name)
    me.vertices.add(len(v))
    me.vertices.foreach_set("co", v.ravel())
    me.loops.add(len(q) * 4)
    me.loops.foreach_set("vertex_index", q.ravel())
    me.polygons.add(len(q))
    me.polygons.foreach_set("loop_start", np.arange(0, len(q) * 4, 4, dtype=np.int32))
    me.update(calc_edges=True)
    me.validate()
    me.shade_smooth()
    a = me.attributes.new("P0", "FLOAT_VECTOR", "POINT")
    a.data.foreach_set("vector", v.ravel())
    nr = np.empty(len(v) * 3, np.float32)
    me.vertex_normals.foreach_get("vector", nr)
    a = me.attributes.new("N0", "FLOAT_VECTOR", "POINT")      # the smooth source normal: the snow and grass
    a.data.foreach_set("vector", nr)                          # lines follow the big slopes, not every ledge
    a = me.attributes.new("wedge", "FLOAT", "POINT")
    a.data.foreach_set("value", _boundary_weight(v, q, rings).astype(np.float32))
    ob = bpy.data.objects.new(name, me)
    coll.objects.link(ob)
    return ob, len(q)


def material(name, W, K, C, tilt, to_sun, colour_steep=False):
    """the rock: displacement (form) and surface (colour, light) from one strata / gully function.
    colour_steep (export_unity's bakes only; False = the render, unchanged): the gullies' dark lines and the layer
    bands also fade out on gentle slopes (x the steepness), leaving one plain rock tone there"""
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    try:
        m.displacement_method = "BOTH" if W["bump"] else "DISPLACEMENT"
    except Exception:
        pass
    try:
        m.max_vertex_displacement = float(W["max_disp"])
    except Exception:
        pass
    nt = m.node_tree
    nt.nodes.clear()
    nb = K.NB(nt)
    out = nb.n("ShaderNodeOutputMaterial")
    p0 = nt.nodes.new("ShaderNodeAttribute")
    p0.attribute_type = "GEOMETRY"
    p0.attribute_name = "P0"
    P = p0.outputs["Vector"]
    wedge = nb.attr("wedge")
    geo = nb.n("ShaderNodeNewGeometry")
    Ng = geo.outputs["Normal"]                     # (displacement: the smooth surface's; surface: the true one)
    Nz = nb.n("ShaderNodeSeparateXYZ", Vector=Ng).outputs[2]
    z = nb.n("ShaderNodeSeparateXYZ", Vector=P).outputs[2]
    n0 = nt.nodes.new("ShaderNodeAttribute")
    n0.attribute_type = "GEOMETRY"
    n0.attribute_name = "N0"
    Nz0 = nb.n("ShaderNodeSeparateXYZ", Vector=n0.outputs["Vector"]).outputs[2]

    def noise(vec, scale, detail=1.0, rough=0.5):
        return nb.n("ShaderNodeTexNoise", Vector=vec, Scale=scale, Detail=detail, Roughness=rough).outputs["Fac"]

    def vmul(vec, k):
        node = nt.nodes.new("ShaderNodeVectorMath")
        node.operation = "MULTIPLY"
        nb.set(node.inputs[0], vec)
        node.inputs[1].default_value = k
        return node.outputs["Vector"]

    def white(x, seed):
        node = nt.nodes.new("ShaderNodeTexWhiteNoise")
        node.noise_dimensions = "1D"
        nb.set(node.inputs["W"], nb.math("ADD", x, seed * 17.31))
        return node.outputs["Value"]

    # ---- the strata coordinate: the tilted bedding plane, wandering
    dt = nt.nodes.new("ShaderNodeVectorMath")
    dt.operation = "DOT_PRODUCT"
    nb.set(dt.inputs[0], P)
    dt.inputs[1].default_value = tilt
    t = nb.math("ADD", dt.outputs["Value"],
                nb.math("MULTIPLY", nb.math("SUBTRACT", noise(P, 1.0 / W["warp_size"], 1.0), 0.5), 2.0 * W["warp"]))

    def layers(step, seed):
        """u (0 at the bottom of the layer .. 1 at its top), whether it is hard (0/1, soft-edged), its hash"""
        q = nb.math("DIVIDE", t, step)
        idx = nb.math("FLOOR", q)
        u = nb.math("SUBTRACT", q, idx)
        h = white(idx, seed)
        hard = nb.smooth(h, 1.0 - W["hard_share"] - 0.02, 1.0 - W["hard_share"] + 0.02)
        return u, hard, h

    def ledge(u, step):
        """a bulge rising from the layer's foot and ending in a crisp lip at its top. The rise and the lip are never
        narrower than lip_min m: a step of a few dm (the minor layers' lip, 0.03 x 9 m) is finer than the dicing near
        the camera and came out as a torn-paper fringe along every ledge (the lead, 2026-11-20); far away lip_min
        is below a pixel, so the steps stay as hard as before"""
        rise = max(W["ledge_rise"], W.get("lip_min", 0.0) / step)
        lip = max(W["ledge_lip"], W.get("lip_min", 0.0) / step)
        return nb.math("MULTIPLY", nb.smooth(u, 0.0, rise), nb.math("SUBTRACT", 1.0, nb.smooth(u, 1.0 - lip, 1.0)))

    u1, hard1, h1 = layers(W["step"][0], 1)
    u2, hard2, h2 = layers(W["step"][1], 2)
    b1, b2 = ledge(u1, W["step"][0]), ledge(u2, W["step"][1])

    def layer_disp(b, hard, amp):
        up = nb.math("MULTIPLY", b, hard)
        down = nb.math("MULTIPLY", nb.math("MULTIPLY", b, nb.math("SUBTRACT", 1.0, hard)), W["soft_k"])
        return nb.math("MULTIPLY", nb.math("SUBTRACT", up, down), amp)

    strata = nb.math("ADD", layer_disp(b1, hard1, W["amp"][0]), layer_disp(b2, hard2, W["amp"][1]))
    # ---- gullies (ridged, stretched down the face) and buttresses (broad ribs)
    gw, gl = W["gully"][0], W["gully"][1]
    gn = noise(vmul(P, (1.0 / gw, 1.0 / gw, 1.0 / gl)), 1.0, W["gully_detail"])
    ridge = nb.math("SUBTRACT", 1.0, nb.math("ABSOLUTE", nb.math("SUBTRACT", nb.math("MULTIPLY", gn, 2.0), 1.0)))
    gully = nb.smooth(ridge, W["gully_sharp"], 1.0)
    bw, bl = W["buttress"][0], W["buttress"][1]
    bn = noise(vmul(P, (1.0 / bw, 1.0 / bw, 1.0 / bl)), 1.0, 0.5)
    rib = nb.math("MULTIPLY", nb.math("SUBTRACT", bn, 0.5), 2.0 * W["amp_buttress"])
    steep = nb.smooth(Nz, W["steep_nz"][1], W["steep_nz"][0])     # 1 on steep faces, 0 on gentle ones
    form = nb.math("ADD", nb.math("SUBTRACT", strata, nb.math("MULTIPLY", gully, W["amp_gully"])), rib)
    form = nb.math("MULTIPLY", form, nb.math("ADD", W["gentle_k"], nb.math("MULTIPLY", steep, 1.0 - W["gentle_k"])))
    form = nb.math("MULTIPLY", nb.math("MULTIPLY", form, wedge), W["form"])
    disp = nb.n("ShaderNodeDisplacement", Height=form, Midlevel=0.0, Scale=1.0)
    nt.links.new(disp.outputs[0], out.inputs["Displacement"])

    # ---- colour (the same layers)
    pal = W["rock"]
    tone = nb.mix(nb.smooth(h1, 0.0, 0.5), C(*pal[0]), C(*pal[1]))
    tone = nb.mix(nb.smooth(h1, 0.5, 1.0), tone, C(*pal[2]))
    tone = nb.mix(nb.math("MULTIPLY", hard1, W["hard_light"]), tone, C(*W["rock_light"]))
    tone = nb.mix(nb.math("MULTIPLY", hard2, W["hard_light"] * 0.5), tone, C(*W["rock_light"]))
    vary = nb.math("ADD", 1.0 - W["minor_vary"], nb.math("MULTIPLY", h2, 2.0 * W["minor_vary"]))
    vn = nt.nodes.new("ShaderNodeVectorMath")
    vn.operation = "SCALE"
    nb.set(vn.inputs[0], tone)
    nb.set(vn.inputs["Scale"], vary)
    rock = vn.outputs["Vector"]
    if colour_steep:
        rock = nb.mix(nb.math("SUBTRACT", 1.0, steep), rock, C(*W["rock"][0]))    # gentle: one plain tone
        rock = nb.mix(nb.math("MULTIPLY", nb.math("MULTIPLY", gully, W["gully_dark"]), steep), rock, C(*W["gully_col"]))
    else:
        rock = nb.mix(nb.math("MULTIPLY", gully, W["gully_dark"]), rock, C(*W["gully_col"]))
    # snow: high faces turned up, the ledges' tops, the gullies
    sn = noise(P, 1.0 / W["snow_noise_size"], 1.0)
    jz = nb.math("MULTIPLY", nb.math("SUBTRACT", sn, 0.5), 2.0 * W["snow_noise"])
    zj = nb.math("ADD", z, jz)
    s_top = nb.math("MULTIPLY", nb.smooth(zj, W["snow_z"] - 20.0, W["snow_z"] + 20.0), nb.smooth(Nz0, W["snow_nz"][0], W["snow_nz"][1]))
    s_ledge = nb.math("MULTIPLY", nb.math("MULTIPLY", hard1, nb.smooth(u1, 0.72, 0.9)), nb.smooth(Nz, W["ledge_nz"][0], W["ledge_nz"][1]))
    s_ledge = nb.math("MULTIPLY", s_ledge, nb.smooth(zj, W["ledge_snow_z"] - 20.0, W["ledge_snow_z"] + 20.0))
    s_gully = nb.math("MULTIPLY", nb.smooth(gully, 0.4, 0.8), nb.smooth(zj, W["gully_snow_z"] - 30.0, W["gully_snow_z"] + 30.0))
    snow = nb.math("MINIMUM", nb.math("MAXIMUM", s_top, nb.math("MAXIMUM", s_ledge, s_gully)), 1.0)
    # grass: gentle low slopes; its foot the meadow's own ground colours
    gz = nb.math("ADD", W["grass_top"], nb.math("MULTIPLY", nb.math("SUBTRACT", noise(P, 1.0 / 140.0, 1.0), 0.5), 2.0 * W["grass_noise"]))
    below = nb.math("MINIMUM", nb.math("MAXIMUM", nb.math("DIVIDE", nb.math("SUBTRACT", gz, z), 15.0), 0.0), 1.0)
    grass = nb.math("MULTIPLY", nb.smooth(Nz0, W["grass_nz"][0], W["grass_nz"][1]), below)
    gpat = noise(P, K.BLADE["patch_scale"], 2.0)
    ground = nb.mix(nb.smooth(gpat, K.BLADE["patch_lo"], K.BLADE["patch_hi"]), C(*K.BLADE["ground"]), C(*K.BLADE["ground2"]))
    footness = nb.math("SUBTRACT", 1.0, nb.smooth(z, W["foot_z"][0], W["foot_z"][1]))
    gcol = nb.mix(footness, C(*W["grass"]), ground)
    alb = nb.mix(grass, rock, gcol)
    alb = nb.mix(snow, alb, C(*W["snow"]))
    # light: diffuse (sun, sky, shadows) + an unlit cool share + a sky fill on faces turned up
    dif = nb.n("ShaderNodeBsdfDiffuse", Color=alb)
    gf = nb.math("MULTIPLY", grass, footness)
    foot_emit = K.BLADE.get("ground_emit", W["emit"]) if W["foot_emit"] is None else W["foot_emit"]
    emit_k = nb.math("ADD", W["emit"], nb.math("MULTIPLY", gf, foot_emit - W["emit"]))
    emit_k = nb.math("ADD", emit_k, nb.math("MULTIPLY", snow, nb.math("SUBTRACT", W["snow_emit"], emit_k)))
    tint = nb.mix(nb.math("MULTIPLY", grass, footness), C(*W["shade_tint"]), (1.0, 1.0, 1.0, 1.0))
    ecol = nb.mix(1.0, alb, tint, blend="MULTIPLY")
    em = nb.n("ShaderNodeEmission", Color=ecol, Strength=1.0)
    mx = nb.n("ShaderNodeMixShader", Fac=emit_k)
    nt.links.new(dif.outputs[0], mx.inputs[1])
    nt.links.new(em.outputs[0], mx.inputs[2])
    sh = mx.outputs[0]
    if W["fill"] > 0:
        up = nb.math("ADD", 0.5, nb.math("MULTIPLY", Nz, 0.5))
        fcol = nb.mix(1.0, alb, C(*W["fill_col"]), blend="MULTIPLY")
        fe = nb.n("ShaderNodeEmission", Color=fcol, Strength=nb.math("MULTIPLY", up, W["fill"]))
        ad = nb.n("ShaderNodeAddShader")
        nt.links.new(sh, ad.inputs[0])
        nt.links.new(fe.outputs[0], ad.inputs[1])
        sh = ad.outputs[0]
    if W["air"] or W["haze"]:
        sh = K.air_haze(nt, sh, air=bool(W["air"]), haze=bool(W["haze"]))
    nt.links.new(sh, out.inputs["Surface"])
    return m


def adaptive(ob, W, scene):
    """Cycles adaptive subdivision: diced to about `dice` px on screen, so the displacement's ledges have the vertices
    they need near the camera and few far away"""
    md = ob.modifiers.new("dice", "SUBSURF")
    md.subdivision_type = W["subdiv"]
    md.levels = 0
    md.render_levels = W["levels"]
    try:
        md.use_adaptive_subdivision = True
        md.adaptive_space = "PIXEL"
        md.adaptive_pixel_size = float(W["dice"])
    except Exception as e:
        print("[wall] adaptive subdivision:", e)
    try:
        scene.cycles.dicing_rate = float(W["dice"])
        scene.cycles.offscreen_dicing_scale = float(W["offscreen"])
        scene.cycles.max_subdivisions = int(W["max_subdiv"])
    except Exception as e:
        print("[wall] dicing:", e)
