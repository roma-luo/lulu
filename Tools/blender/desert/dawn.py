"""The dawn light for the Cycles line (scene_alpine.py BL_TIME='dawn', numbers in BL_DAWN).

Roma: "清晨没有光线，天还是蓝的" (11-12), "蓝色应当只是清晨的样子" (11-18); his anchor is round_5/03 (blue hour:
volume in the mountains, glowing fog in the valley, soft near grass, one warm touch on the highest peak).

Two steps:
  early(): before any material is built: the sun nearly off (same direction: the plants keep their pose), a blue-violet
     sky for the camera and for the light, the backlight glow from the horizon blue, the low yellow-green haze off, the
     far air (K.AIR) recoloured to the fog's blue.
  late(): after everything is built, over EVERY material and the world (so nothing painted with daylight is missed):
     1. every Emission node's colour, every Principled emission colour and every Background colour goes through one
        grade (a node group): desaturate, darken, tint cool; above peak_z, on faces turned to warm_dir, pushed back up
        and toward the warm peak colour (the painted far mountains are pure emission: this is their dawn);
     2. every surface gets, for camera rays only, a warm add on the high faces turned to warm_dir (the near rock and
        anything lit only by the scene) and the valley fog: a glowing pale blue mixed in by distance from fog_d and
        thinning with height above fog_z (layer after layer of mountain pushed back).
Nothing here runs in the day (BL_TIME='day').
"""
import math

import bpy

LUM = (0.2126, 0.7152, 0.0722)


def lin(c):
    f = lambda v: v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4
    return (f(c[0]), f(c[1]), f(c[2]), 1.0)


def early(D, BL_SUN, BL_SKY, K):
    BL_SUN["strength"] = D["sun"]
    BL_SUN["colour"] = D["sun_col"]
    if D.get("sun_angle"):       # a very wide sun = a soft directional sky glow: form shading, no hard shadows
        BL_SUN["angle"] = D["sun_angle"]
    BL_SKY.update(D["sky"])
    K.HAZE["on"] = 0
    K.AIR["warm"] = D["air_col"]
    K.AIR["cool"] = D["air_col"]
    K.AIR["near"], K.AIR["max"] = D["air_near"], D["air_max"]


class _G:
    def __init__(self, nt):
        self.nt = nt

    def n(self, kind, **kw):
        nd = self.nt.nodes.new(kind)
        for k, v in kw.items():
            self.set(nd.inputs[k], v)
        return nd

    def set(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.nt.links.new(v, sock)
        else:
            sock.default_value = v

    def math(self, op, a, b=0.0):
        nd = self.nt.nodes.new("ShaderNodeMath")
        nd.operation = op
        self.set(nd.inputs[0], a)
        self.set(nd.inputs[1], b)
        return nd.outputs[0]

    def smooth(self, x, a, b):
        nd = self.nt.nodes.new("ShaderNodeMapRange")
        nd.interpolation_type = "SMOOTHSTEP"
        self.set(nd.inputs[0], x)
        nd.inputs[1].default_value = a
        nd.inputs[2].default_value = b
        return nd.outputs[0]

    def mix(self, fac, a, b, blend="MIX"):
        nd = self.nt.nodes.new("ShaderNodeMix")
        nd.data_type = "RGBA"
        nd.blend_type = blend
        self.set(nd.inputs[0], fac)
        self.set(nd.inputs[6], a)
        self.set(nd.inputs[7], b)
        return nd.outputs[2]

    def dot(self, a, b):
        nd = self.nt.nodes.new("ShaderNodeVectorMath")
        nd.operation = "DOT_PRODUCT"
        self.set(nd.inputs[0], a)
        self.set(nd.inputs[1], b)
        return nd.outputs["Value"]


def _warm_dir(D):
    a, e = math.radians(D["warm_dir"][0]), math.radians(D["warm_dir"][1])
    return (math.sin(a) * math.cos(e), math.cos(a) * math.cos(e), math.sin(e))


def _peak_mask(g, D):
    """0..1: high (above peak_z, its line broken by noise) and turned to the warm light"""
    geo = g.n("ShaderNodeNewGeometry")
    z = g.n("ShaderNodeSeparateXYZ", Vector=geo.outputs["Position"]).outputs[2]
    nz = g.n("ShaderNodeTexNoise", Vector=geo.outputs["Position"], Scale=1.0 / D["peak_noise_size"], Detail=1.0)
    zj = g.math("ADD", z, g.math("MULTIPLY", g.math("SUBTRACT", nz.outputs["Fac"], 0.5), 2.0 * D["peak_noise"]))
    hi = g.smooth(zj, D["peak_z"][0], D["peak_z"][1])
    face = g.smooth(g.dot(geo.outputs["Normal"], _warm_dir(D)), D["warm_face"][0], D["warm_face"][1])
    return g.math("MULTIPLY", hi, face), geo, z


def grade_group(D, name="dawn_grade", sky=False, keep=0.0):
    """Color -> the colour at dawn (see the module doc). sky=True: the camera's sky (no height logic). keep: share of
    the input passed through ungraded (the pieces painted at dawn: BL_DAWN painted_dawn)"""
    ng = bpy.data.node_groups.new(name, "ShaderNodeTree")
    ng.interface.new_socket("Color", in_out="INPUT", socket_type="NodeSocketColor")
    ng.interface.new_socket("Color", in_out="OUTPUT", socket_type="NodeSocketColor")
    g = _G(ng)
    gi = g.n("NodeGroupInput")
    go = g.n("NodeGroupOutput")
    col = gi.outputs[0]
    lum = g.dot(col, LUM)
    grey = g.n("ShaderNodeCombineXYZ", X=lum, Y=lum, Z=lum).outputs[0]
    if sky:
        c = g.mix(D["sky_desat"], col, grey)
        c = g.mix(1.0, c, lin(D["sky_tint"]), blend="MULTIPLY")
        g.set(go.inputs[0], c)
        return ng
    c = g.mix(1.0, g.mix(D["unlit_desat"], col, grey), lin(D["unlit_tint"]), blend="MULTIPLY")
    sc = g.n("ShaderNodeVectorMath")
    sc.operation = "SCALE"
    g.set(sc.inputs[0], c)
    sc.inputs["Scale"].default_value = D["unlit_k"]
    c = sc.outputs["Vector"]
    m, _, _ = _peak_mask(g, D)
    warm = g.mix(1.0, col, lin(D["peak_col"]), blend="MULTIPLY")
    ws = g.n("ShaderNodeVectorMath")
    ws.operation = "SCALE"
    g.set(ws.inputs[0], warm)
    ws.inputs["Scale"].default_value = D["peak_k"]
    c = g.mix(g.math("MULTIPLY", m, D["peak_paint"]), c, ws.outputs["Vector"])
    if keep > 0:
        c = g.mix(keep, c, col)
    g.set(go.inputs[0], c)
    return ng


def surface_group(D, name="dawn_surface", peak_k=1.0):
    """Shader -> the shader with, for camera rays, the warm add on high faces (x peak_k) and the valley fog"""
    ng = bpy.data.node_groups.new(name, "ShaderNodeTree")
    ng.interface.new_socket("Shader", in_out="INPUT", socket_type="NodeSocketShader")
    ng.interface.new_socket("Shader", in_out="OUTPUT", socket_type="NodeSocketShader")
    g = _G(ng)
    gi = g.n("NodeGroupInput")
    go = g.n("NodeGroupOutput")
    sh = gi.outputs[0]
    lp = g.n("ShaderNodeLightPath")
    cam = lp.outputs["Is Camera Ray"]
    m, geo, z = _peak_mask(g, D)
    if D["peak_add"] * peak_k > 0:
        em = g.n("ShaderNodeEmission", Color=lin(D["peak_col"]), Strength=g.math("MULTIPLY", g.math("MULTIPLY", m, cam), D["peak_add"] * peak_k))
        ad = g.n("ShaderNodeAddShader")
        g.set(ad.inputs[0], sh)
        g.set(ad.inputs[1], em.outputs[0])
        sh = ad.outputs[0]
    cd = g.n("ShaderNodeCameraData")
    dist = cd.outputs["View Distance"]
    ln = g.math("LOGARITHM", g.math("MAXIMUM", dist, 1.0), math.e)
    # the layers (the lead, 2026-11-20; Roma: "增添一点点光影的层次感"): a value ladder by depth. 1. the near ground
    # (the walls beside the walk) sinks toward a deep blue: the darkest shapes, against 2. a low mist lying on the
    # valley floor and round the walls' feet (pale, only low surfaces, from near), and 3. the far fog below
    if D.get("shade", 0) > 0:
        sf = g.math("MULTIPLY", g.smooth(ln, math.log(D["shade_d"][0]), math.log(D["shade_d"][1])), D["shade"])
        if D.get("shade_out"):      # ... and lets go again farther out: the far range stays lighter than the walls
            sf = g.math("MULTIPLY", sf, g.math("SUBTRACT", 1.0, g.smooth(ln, math.log(D["shade_out"][0]),
                                                                          math.log(D["shade_out"][1]))))
        sf = g.math("MULTIPLY", sf, cam)
        se = g.n("ShaderNodeEmission", Color=lin(D["shade_col"]), Strength=1.0)
        mx = g.n("ShaderNodeMixShader", Fac=sf)
        g.set(mx.inputs[1], sh)
        g.set(mx.inputs[2], se.outputs[0])
        sh = mx.outputs[0]
    if D.get("mist", 0) > 0:
        md = g.smooth(ln, math.log(D["mist_d"][0]), math.log(D["mist_d"][1]))
        mz = g.math("SUBTRACT", 1.0, g.smooth(z, D["mist_z"][0], D["mist_z"][1]))
        mf = g.math("MULTIPLY", g.math("MULTIPLY", g.math("MULTIPLY", md, mz), D["mist"]), cam)
        me = g.n("ShaderNodeEmission", Color=lin(D["mist_col"]), Strength=1.0)
        mx = g.n("ShaderNodeMixShader", Fac=mf)
        g.set(mx.inputs[1], sh)
        g.set(mx.inputs[2], me.outputs[0])
        sh = mx.outputs[0]
    if D["fog"] > 0:
        fd = g.smooth(ln, math.log(D["fog_d"][0]), math.log(D["fog_d"][1]))
        fz = g.math("SUBTRACT", 1.0, g.smooth(z, D["fog_z"][0], D["fog_z"][1]))
        f = g.math("MULTIPLY", g.math("MULTIPLY", fd, fz), D["fog"])
        f = g.math("MULTIPLY", f, cam)
        fe = g.n("ShaderNodeEmission", Color=lin(D["fog_col"]), Strength=1.0)
        mx = g.n("ShaderNodeMixShader", Fac=f)
        g.set(mx.inputs[1], sh)
        g.set(mx.inputs[2], fe.outputs[0])
        sh = mx.outputs[0]
    g.set(go.inputs[0], sh)
    return ng


def _wrap_input(nt, sock, ng):
    """put the group between whatever feeds `sock` (or its constant) and `sock`"""
    gn = nt.nodes.new("ShaderNodeGroup")
    gn.node_tree = ng
    if sock.links:
        src = sock.links[0].from_socket
        nt.links.remove(sock.links[0])
        nt.links.new(src, gn.inputs[0])
    else:
        gn.inputs[0].default_value = tuple(sock.default_value)
    nt.links.new(gn.outputs[0], sock)


def late(D, scene, skip=()):
    """grade every emission colour, add the warm and the fog to every surface, grade the sky; returns counts"""
    g_col = grade_group(D)
    g_sky = grade_group(D, "dawn_sky", sky=True)
    g_surf = surface_group(D)
    pd = float(D.get("painted_dawn", 1.0))
    g_paint = grade_group(D, "dawn_grade_painted", keep=pd)
    g_surf_p = surface_group(D, "dawn_surface_painted", peak_k=1.0 - pd)
    n_em = n_pr = n_out = n_dawn = 0
    for m in list(bpy.data.materials):
        if not m.use_nodes or m.node_tree is None or m.name in skip or m.name.startswith(("dbg_", "bake_")):
            continue
        nt = m.node_tree
        painted = bool(m.get("dawn_cov"))
        if painted:
            # a piece painted at dawn (model_bake.piece_material_dawn): its daylight part (mix A) graded like every
            # daylight colour, its dawn part (mix B) left as painted (painted_dawn), the emission itself not again
            dm = nt.nodes.get("dawn_mix")
            _wrap_input(nt, dm.inputs[6], g_col)
            _wrap_input(nt, dm.inputs[7], g_paint)
            n_dawn += 1
        for nd in list(nt.nodes):
            if painted and nd.name == "dawn_emit":
                continue
            if nd.type == "EMISSION":
                _wrap_input(nt, nd.inputs["Color"], g_col)
                n_em += 1
            elif nd.type == "BSDF_PRINCIPLED" and "Emission Color" in nd.inputs:
                st = nd.inputs.get("Emission Strength")
                if st is not None and (st.links or st.default_value > 0):
                    _wrap_input(nt, nd.inputs["Emission Color"], g_col)
                    n_pr += 1
        outs = [nd for nd in nt.nodes if nd.type == "OUTPUT_MATERIAL"]
        for o in outs:
            s = o.inputs["Surface"]
            if not s.links:
                continue
            src = s.links[0].from_socket
            nt.links.remove(s.links[0])
            gn = nt.nodes.new("ShaderNodeGroup")
            gn.node_tree = g_surf_p if painted else g_surf
            nt.links.new(src, gn.inputs[0])
            nt.links.new(gn.outputs[0], s)
            n_out += 1
    n_bg = 0
    w = scene.world
    if w is not None and w.node_tree is not None:
        # only the background the CAMERA sees (the sky plate, the painted clouds): the one feeding the second slot
        # of a mix driven by Is Camera Ray; the lighting background already has the dawn colours (BL_SKY)
        for nd in list(w.node_tree.nodes):
            if nd.type != "MIX_SHADER" or not nd.inputs[0].links or not nd.inputs[2].links:
                continue
            if nd.inputs[0].links[0].from_socket.name != "Is Camera Ray":
                continue
            bg = nd.inputs[2].links[0].from_node
            if bg.type == "BACKGROUND":
                _wrap_input(w.node_tree, bg.inputs["Color"], g_sky)
                n_bg += 1
    return dict(emission=n_em, principled=n_pr, surfaces=n_out, backgrounds=n_bg, painted_at_dawn=n_dawn)
