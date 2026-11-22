"""Cycles bodies for the stream's materials, and the things under the water (used by scene_underwater.py; written so the
next step can use it for the cameras above the water too).

The idea (Docs/art/PAINTERLY_RECIPE.md section 9): the stream's own colour is kept exactly as scene_layers.py paints it
(its washes, veins, tones: the socket that went into its flat emission, read with --debug-albedo), and is lit for real:
  * thin(): a leaf / stem / petal is one sheet: Diffuse + Translucent (the light through it tinted towards a saturated
    warm colour, dark veins in it), and on shadow rays a share of tinted Transparent, so a sheet under a sheet is a step
    darker and every shadow is a real one, of the right shape;
  * fog(): what is under the water goes towards the water's colour by its distance from the camera (and the colour itself
    by depth: pale near the surface, deep blue-green at the floor; a little brighter looking towards the sun). An emission
    mixed in, no volume (memory);
  * water_surface(): real glass from below (Snell's window and the mirror round it), a soft ripple bump; for shadow and
    diffuse rays plain see-through, with a soft net of light (the sun comes in where the roof is open).
Physical: the sun, the sky, the shadows, the light through the sheets, the refraction at the surface. Painted: the
water's colour by distance (instead of scattering), the haze towards the sun, the caustic net, the light shafts (camera
only), the darkening with depth, the boat's warm edge (BOAT_RIM, off at 0).
"""
import math
import random

import bmesh
import bpy
from mathutils import Euler, Matrix, Vector

G = {}          # the main script's globals (the LOOK block)


def setup(globs):
    G.clear()
    G.update({"_g": globs})


def V(name):
    return G["_g"][name]


def lin(v):
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def S(rgb):
    """A colour as on screen -> linear RGBA."""
    return (lin(rgb[0]), lin(rgb[1]), lin(rgb[2]), 1.0)


def sun_toward():
    e, a = math.radians(V("SUN_ELEV")), math.radians(V("SUN_AZ"))
    return Vector((math.cos(e) * math.sin(a), math.cos(e) * math.cos(a), math.sin(e))).normalized()


def sun_toward_under():
    """The direction towards the sun as seen from under the water (bent by the surface)."""
    t = sun_toward()
    h = Vector((t.x, t.y, 0.0))
    sin_a = h.length
    sin_w = sin_a / max(V("WATER_IOR"), 1.0)
    if sin_a < 1e-6:
        return Vector((0, 0, 1))
    h = h.normalized() * sin_w
    return Vector((h.x, h.y, math.sqrt(max(0.0, 1.0 - sin_w * sin_w))))


# ---------------------------------------------------------------- node words
class N:
    def __init__(self, tree):
        self.t = tree

    def new(self, kind, **kw):
        n = self.t.nodes.new(kind)
        for k, v in kw.items():
            setattr(n, k, v)
        return n

    def link(self, a, sock):
        if isinstance(a, bpy.types.NodeSocket):
            self.t.links.new(a, sock)
        else:
            sock.default_value = a

    def math(self, op, a, b=0.0, clamp=False):
        n = self.new("ShaderNodeMath", operation=op, use_clamp=clamp)
        self.link(a, n.inputs[0])
        self.link(b, n.inputs[1])
        return n.outputs[0]

    def ramp(self, v, lo, hi, out_lo=0.0, out_hi=1.0):
        n = self.new("ShaderNodeMapRange", interpolation_type="SMOOTHSTEP", clamp=True)
        self.link(v, n.inputs["Value"])
        n.inputs["From Min"].default_value, n.inputs["From Max"].default_value = lo, hi
        n.inputs["To Min"].default_value, n.inputs["To Max"].default_value = out_lo, out_hi
        return n.outputs["Result"]

    def mixc(self, f, a, b):
        n = self.new("ShaderNodeMix", data_type="RGBA")
        self.link(f, n.inputs[0])
        self.link(a, n.inputs[6])
        self.link(b, n.inputs[7])
        return n.outputs[2]

    def addc(self, a, b):
        n = self.new("ShaderNodeMix", data_type="RGBA", blend_type="ADD")
        n.inputs[0].default_value = 1.0
        self.link(a, n.inputs[6])
        self.link(b, n.inputs[7])
        return n.outputs[2]

    def scale(self, c, k):
        n = self.new("ShaderNodeVectorMath", operation="SCALE")
        self.link(tuple(c[:3]) if isinstance(c, tuple) else c, n.inputs[0])
        self.link(k, n.inputs["Scale"])
        return n.outputs["Vector"]

    def mixs(self, f, a, b):
        n = self.new("ShaderNodeMixShader")
        self.link(f, n.inputs[0])
        self.t.links.new(a, n.inputs[1])
        self.t.links.new(b, n.inputs[2])
        return n.outputs[0]

    def emit(self, c, k=1.0):
        n = self.new("ShaderNodeEmission")
        self.link(c, n.inputs["Color"])
        n.inputs["Strength"].default_value = k
        return n.outputs[0]


def no_emission_sampling(m):
    for owner in (m, getattr(m, "cycles", None)):
        if owner is not None and hasattr(owner, "emission_sampling"):
            try:
                owner.emission_sampling = "NONE"
            except Exception:
                pass


# ---------------------------------------------------------------- the water's colour
def fog_colour(n, z=None):
    """The water's own colour where a camera ray ends: by depth (z) and by how close the ray runs to the sun's direction."""
    geo = n.new("ShaderNodeNewGeometry")
    if z is None:
        # the depth of the point, or deeper when the eye looks at it along the water rather than up: the same rule as the
        # surface's own fog, so a stem seen flat against the dark ring is the ring's colour, not a pale spike on it
        sep = n.new("ShaderNodeSeparateXYZ")
        n.link(geo.outputs["Position"], sep.inputs[0])
        si = n.new("ShaderNodeSeparateXYZ")
        n.link(geo.outputs["Incoming"], si.inputs[0])
        steep = n.ramp(n.math("ABSOLUTE", si.outputs["Z"]), V("SURFACE_DEEP_AT"), 0.92)
        z = n.math("MINIMUM", sep.outputs["Z"], n.math("MULTIPLY", n.math("SUBTRACT", 1.0, steep), -V("FOG_DEPTH")))
    col = n.mixc(n.ramp(z, -V("FOG_DEPTH"), 0.0), S(V("WATER_DEEP")), S(V("WATER_SHALLOW")))
    if V("GLOW") > 0:
        d = n.new("ShaderNodeVectorMath", operation="DOT_PRODUCT")
        n.link(geo.outputs["Incoming"], d.inputs[0])
        n.link(tuple(-sun_toward_under()), d.inputs[1])            # (-incoming) . sun = incoming . (-sun)
        lo = 1.0 - 1.6 * max(0.02, V("GLOW_WIDTH"))
        g = n.ramp(d.outputs["Value"], lo, 1.0)
        g = n.math("MULTIPLY", n.math("MULTIPLY", g, g), V("GLOW"))
        col = n.addc(col, n.scale(S(V("WATER_GLOW")), g))
    return col


def fog(n, shader, geo=None, always=False):
    """Mixes the water's colour over `shader` by the distance from the camera, for what is under the water (or always)."""
    geo = geo or n.new("ShaderNodeNewGeometry")
    cam = n.new("ShaderNodeCameraData")
    f = n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("DIVIDE", n.math("MULTIPLY", cam.outputs["View Distance"], -1.0),
                                                         max(0.1, V("VISIBILITY")))))
    lp = n.new("ShaderNodeLightPath")
    k = n.math("MULTIPLY", f, n.math("SUBTRACT", 1.0, n.math("MAXIMUM", lp.outputs["Is Diffuse Ray"], lp.outputs["Is Shadow Ray"])))
    if not always:
        sep = n.new("ShaderNodeSeparateXYZ")
        n.link(geo.outputs["Position"], sep.inputs[0])
        k = n.math("MULTIPLY", k, n.math("LESS_THAN", sep.outputs["Z"], 0.0))
    out = n.mixs(k, shader, n.emit(fog_colour(n)))
    if not always and V("AIR") > 0:
        # over the water: the air's colour by the distance from the camera (PAINTERLY_RECIPE 9.4: in the material, no volume)
        far = n.math("MAXIMUM", n.math("SUBTRACT", cam.outputs["View Distance"], V("AIR_START")), 0.0)
        fa = n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("DIVIDE", n.math("MULTIPLY", far, -1.0),
                                                              max(0.1, V("AIR_DIST")))))
        ka = n.math("MULTIPLY", n.math("MULTIPLY", fa, V("AIR")),
                    n.math("SUBTRACT", 1.0, n.math("MAXIMUM", lp.outputs["Is Diffuse Ray"], lp.outputs["Is Shadow Ray"])))
        ka = n.math("MULTIPLY", ka, n.math("GREATER_THAN", sep.outputs["Z"], 0.0))
        air = S(V("AIR_COLOUR"))
        if V("AIR_LOW") is not None:
            air = n.mixc(n.ramp(sep.outputs["Z"], 0.0, max(0.1, V("AIR_LOW_TOP"))), S(V("AIR_LOW")), air)
        out = n.mixs(ka, out, n.emit(air))
    return out


def depth_dark(n, colour, geo):
    sep = n.new("ShaderNodeSeparateXYZ")
    n.link(geo.outputs["Position"], sep.inputs[0])
    k = n.ramp(sep.outputs["Z"], 0.0, -V("FOG_DEPTH"), 1.0, 1.0 - V("DEPTH_DARKEN"))
    return n.scale(colour, k)


# ---------------------------------------------------------------- material bodies
def thin(n, albedo, trans, tint, tmix, gain, spass, stint, veins=False, geo=None):
    """A thin sheet lit for real: Diffuse + Translucent, a tinted share see-through on shadow rays, then the water's colour."""
    geo = geo or n.new("ShaderNodeNewGeometry")
    alb = depth_dark(n, albedo, geo)
    diff = n.new("ShaderNodeBsdfDiffuse")
    n.link(alb, diff.inputs["Color"])
    tcol = depth_dark(n, n.scale(n.mixc(tmix, alb, S(tint)), gain), geo)     # (the light through is used up with depth too)
    if veins and V("LEAF_VEIN_DARK") > 0:
        uv = n.new("ShaderNodeUVMap", uv_map="UVMap")
        sep = n.new("ShaderNodeSeparateXYZ")
        n.link(uv.outputs["UV"], sep.inputs[0])
        fr = n.math("FRACT", n.math("MULTIPLY", sep.outputs["X"], float(V("LEAF_VEINS"))))
        d = n.math("MINIMUM", fr, n.math("SUBTRACT", 1.0, fr))
        w = V("LEAF_VEIN_WIDTH") * 0.5
        line = n.ramp(d, w, w * 0.4)                                   # 1 on the vein
        line = n.math("MULTIPLY", line, n.ramp(sep.outputs["Y"], 0.04, 0.12))   # not in a blot at the navel
        tcol = n.scale(tcol, n.math("SUBTRACT", 1.0, n.math("MULTIPLY", line, V("LEAF_VEIN_DARK"))))
    tr = n.new("ShaderNodeBsdfTranslucent")
    n.link(tcol, tr.inputs["Color"])
    body = n.mixs(trans, diff.outputs[0], tr.outputs[0])
    if spass > 0:
        see = n.new("ShaderNodeBsdfTransparent")
        see.inputs["Color"].default_value = S(stint)
        lp = n.new("ShaderNodeLightPath")
        body = n.mixs(n.math("MULTIPLY", lp.outputs["Is Shadow Ray"], spass), body, see.outputs[0])
    return fog(n, body, geo)


def solid(n, albedo, geo=None, rim=0.0, rim_colour=None, own=0.0, fogk=1.0):
    geo = geo or n.new("ShaderNodeNewGeometry")
    diff = n.new("ShaderNodeBsdfDiffuse")
    n.link(depth_dark(n, albedo, geo), diff.inputs["Color"])
    body = diff.outputs[0]
    if own > 0:
        # a share of its own colour, unlit (as the grass's foot in PAINTERLY_RECIPE 9.3): it keeps its colour in the shade
        body = n.mixs(own, body, n.emit(depth_dark(n, albedo, geo)))
    if rim > 0:
        lw = n.new("ShaderNodeLayerWeight")
        lw.inputs["Blend"].default_value = 0.35
        k = n.math("MULTIPLY", n.ramp(lw.outputs["Facing"], 0.55, 1.0), rim)
        add = n.new("ShaderNodeAddShader")
        n.t.links.new(body, add.inputs[0])
        n.t.links.new(n.emit(n.scale(rim_colour or albedo, k)), add.inputs[1])
        body = add.outputs[0]
    if fogk < 1.0:
        return n.mixs(fogk, body, fog(n, body, geo))        # (only a share of the water's / air's colour laid over it)
    return fog(n, body, geo)


def bed_colour(n, albedo, geo):
    """The floor: the old ground's colours above, going to the floor's own two colours (slow patches) below."""
    nz = n.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = 0.18
    nz.inputs["Detail"].default_value = 2.0
    n.link(geo.outputs["Position"], nz.inputs["Vector"])
    floor = n.mixc(n.ramp(nz.outputs["Fac"], 0.42, 0.62), S(V("BED_COLOUR")), S(V("BED_COLOUR2")))
    sep = n.new("ShaderNodeSeparateXYZ")
    n.link(geo.outputs["Position"], sep.inputs[0])
    return n.mixc(n.ramp(sep.outputs["Z"], 0.05, -0.7), albedo, floor)


def albedo_of(m):
    """The socket scene_layers.py gave off as the surface's colour (run with --debug-albedo), or a Principled base colour."""
    t = m.node_tree
    outs = [x for x in t.nodes if x.type == "OUTPUT_MATERIAL"]
    out = next((x for x in outs if x.is_active_output), outs[0] if outs else None)
    if out is None or not out.inputs["Surface"].is_linked:
        return None, out
    nd = out.inputs["Surface"].links[0].from_node
    for _ in range(4):
        if nd.type == "MIX_SHADER" and nd.inputs[2].is_linked:
            nd = nd.inputs[2].links[0].from_node
            continue
        break
    if nd.type == "EMISSION":
        s = nd.inputs["Color"]
        return (s.links[0].from_socket if s.is_linked else tuple(s.default_value)), out
    bsdf = nd if nd.type == "BSDF_PRINCIPLED" else next((x for x in t.nodes if x.type == "BSDF_PRINCIPLED"), None)
    if bsdf is not None:
        s = bsdf.inputs["Base Color"]
        return (s.links[0].from_socket if s.is_linked else tuple(s.default_value)), out
    return None, out


def upstream_has(sock, kind):
    seen, stack = set(), [sock.node]
    while stack:
        nd = stack.pop()
        if nd in seen:
            continue
        seen.add(nd)
        if nd.type == kind:
            return True
        for i in nd.inputs:
            for l in i.links:
                stack.append(l.from_node)
    return False


def convert(m, kind):
    alb, out = albedo_of(m)
    if out is None:
        return False
    t = m.node_tree
    n = N(t)
    if alb is None:
        alb = (0.5, 0.5, 0.5, 1.0)
    if isinstance(alb, bpy.types.NodeSocket) and upstream_has(alb, "SHADER_TO_RGB"):
        print(f"[cycles_kit] warning: {m.name}'s colour reads Shader to RGB (not in Cycles)")
    geo = n.new("ShaderNodeNewGeometry")
    dim = float(m.get("uw_dim", 1.0))                 # (a darker body for some: the young leaves under the water)
    if dim != 1.0:
        alb = n.scale(alb, dim)
    if kind == "leaf":
        sh = thin(n, alb, V("LEAF_TRANS"), V("LEAF_TRANS_TINT"), V("LEAF_TRANS_MIX"), V("LEAF_TRANS_GAIN") * dim,
                  V("LEAF_SHADOW_PASS"), V("LEAF_SHADOW_TINT"), veins=True, geo=geo)
    elif kind == "stem":
        sh = thin(n, alb, V("STEM_TRANS"), V("LEAF_TRANS_TINT"), V("LEAF_TRANS_MIX"), V("LEAF_TRANS_GAIN"),
                  V("LEAF_SHADOW_PASS") * 0.5, V("LEAF_SHADOW_TINT"), geo=geo)
    elif kind == "flower":
        sh = thin(n, alb, V("FLOWER_TRANS"), V("FLOWER_TRANS_TINT"), V("FLOWER_TRANS_MIX"), V("FLOWER_TRANS_GAIN"), V("FLOWER_SHADOW_PASS"), V("FLOWER_SHADOW_TINT"), geo=geo)
    elif kind == "bed":
        sh = solid(n, bed_colour(n, alb, geo), geo)
    elif kind == "boat":
        sh = solid(n, alb, geo, rim=V("BOAT_RIM"), rim_colour=S((1.0, 0.55, 0.22)), own=V("BOAT_OWN"))
    elif kind == "fish":
        sh = solid(n, alb, geo, own=V("FISH3D_OWN"), fogk=V("FISH3D_FOG"))
    else:
        sh = solid(n, alb, geo)
    t.links.new(sh, out.inputs["Surface"])
    if out.inputs.get("Volume") is not None:
        for l in list(out.inputs["Volume"].links):
            t.links.remove(l)
    if out.inputs.get("Displacement") is not None:
        for l in list(out.inputs["Displacement"].links):
            t.links.remove(l)
    no_emission_sampling(m)
    m["uw_done"] = True
    return True


def kind_of(name):
    if name.startswith("leaf_"):
        return "leaf"
    if name.startswith(("stem", "detail")):
        return "stem"
    if name.startswith("flower") or name.startswith("bud"):
        return "flower"
    if name.startswith("ground"):
        return "bed"
    if name.startswith("game_vertex_colour"):
        return "boat"
    if name.startswith("fish3d"):
        return "fish"
    return "solid"


def convert_all(globs):
    done = set()
    for ob in bpy.context.scene.objects:
        if ob.type != "MESH" or ob.hide_render:
            continue
        for slot in ob.material_slots:
            m = slot.material
            if m is None or m in done or m.get("uw_done") or not m.use_nodes:
                continue
            done.add(m)
            k = kind_of(m.name)
            if not convert(m, k):
                print(f"[cycles_kit] left as it was: {m.name}")
    print(f"[cycles_kit] materials given a Cycles body: {len(done)}")


# ---------------------------------------------------------------- the water's surface
def water_surface():
    m = bpy.data.materials.new("uw_water_surface")
    m.use_nodes = True
    t = m.node_tree
    t.nodes.clear()
    n = N(t)
    out = n.new("ShaderNodeOutputMaterial")
    geo = n.new("ShaderNodeNewGeometry")
    # the ripples: a soft bump from two slow noises
    tc = n.new("ShaderNodeTexCoord")
    mp = n.new("ShaderNodeMapping")
    mp.inputs["Scale"].default_value = (1.0, 1.6, 1.0)
    n.link(tc.outputs["Object"] if False else geo.outputs["Position"], mp.inputs["Vector"])
    nz = n.new("ShaderNodeTexNoise")
    nz.inputs["Scale"].default_value = V("RIPPLE_SCALE")
    nz.inputs["Detail"].default_value = 3.0
    nz.inputs["Roughness"].default_value = 0.55
    n.link(mp.outputs["Vector"], nz.inputs["Vector"])
    bump = n.new("ShaderNodeBump")
    bump.inputs["Strength"].default_value = V("RIPPLE")
    bump.inputs["Distance"].default_value = 0.6
    # rings spreading from where Lulu's feet go in (set_rings; amount 0 = none, the default: the other cameras are unchanged)
    rx, ry, ra, rr = n.new("ShaderNodeValue"), n.new("ShaderNodeValue"), n.new("ShaderNodeValue"), n.new("ShaderNodeValue")
    ra.outputs[0].default_value = 0.0
    rr.outputs[0].default_value = V("DESC_RING_RADIUS")
    RINGS.update({"x": rx, "y": ry, "amp": ra, "r": rr})
    sp = n.new("ShaderNodeSeparateXYZ")
    n.link(geo.outputs["Position"], sp.inputs[0])
    dx, dy = n.math("SUBTRACT", sp.outputs["X"], rx.outputs[0]), n.math("SUBTRACT", sp.outputs["Y"], ry.outputs[0])
    r = n.math("SQRT", n.math("ADD", n.math("MULTIPLY", dx, dx), n.math("MULTIPLY", dy, dy)))
    wave = n.math("SINE", n.math("MULTIPLY", r, math.tau / max(0.05, V("DESC_RING_WAVE"))))
    band = n.math("EXPONENT", n.math("MULTIPLY", n.math("POWER", n.math("DIVIDE", n.math("SUBTRACT", r, rr.outputs[0]),
                                                                        max(0.05, V("DESC_RING_WIDTH"))), 2.0), -1.0))
    rings = n.math("MULTIPLY", n.math("MULTIPLY", wave, band), ra.outputs[0])
    n.link(n.math("ADD", nz.outputs["Fac"], rings), bump.inputs["Height"])
    glass = n.new("ShaderNodeBsdfGlass")
    glass.inputs["IOR"].default_value = max(1.0001, V("WATER_IOR"))
    glass.inputs["Roughness"].default_value = V("WATER_ROUGH")
    n.link(bump.outputs["Normal"], glass.inputs["Normal"])
    seen = glass.outputs[0]
    if V("SURFACE_FOG"):
        cam = n.new("ShaderNodeCameraData")
        f = n.math("SUBTRACT", 1.0, n.math("EXPONENT", n.math("DIVIDE", n.math("MULTIPLY", cam.outputs["View Distance"], -1.0),
                                                             max(0.1, V("VISIBILITY")))))
        f = n.math("MULTIPLY", f, geo.outputs["Backfacing"])
        # the colour of the water between the eye and the surface: pale looking steeply up (into the window), deep looking
        # along it (the mirror round the window reads dark, as in the target)
        si = n.new("ShaderNodeSeparateXYZ")
        n.link(geo.outputs["Incoming"], si.inputs[0])
        steep = n.ramp(n.math("ABSOLUTE", si.outputs["Z"]), V("SURFACE_DEEP_AT"), 0.92)
        sepz = n.math("MULTIPLY", n.math("SUBTRACT", 1.0, steep), -V("FOG_DEPTH"))
        # the mirror round the window (total internal reflection) mostly drowned in the deep colour: what it reflects (stems,
        # the lit floor) otherwise shows as pale spikes and blots in the dark ring
        f = n.math("MAXIMUM", f, n.math("MULTIPLY", n.math("MULTIPLY", n.math("SUBTRACT", 1.0, steep), V("SURFACE_MIRROR_FOG")),
                                        geo.outputs["Backfacing"]))
        seen = n.mixs(f, seen, n.emit(fog_colour(n, z=sepz)))
    # seen from above: a share of matte, lit water (the murk just under the top), so the water takes the shadows of what is over
    # it (Lulu and the flower falling) and reads paler. A node the cameras above the water set (set_scatter); 0 = off, the default
    sk = n.new("ShaderNodeValue")
    sk.outputs[0].default_value = 0.0
    RINGS["scatter"] = sk
    murk = n.new("ShaderNodeBsdfDiffuse")
    murk.inputs["Color"].default_value = S(V("DESC_WATER_MURK"))
    seen = n.mixs(n.math("MULTIPLY", sk.outputs[0], n.math("SUBTRACT", 1.0, geo.outputs["Backfacing"])), seen, murk.outputs[0])
    # light and the diffuse rays: straight through, with a soft net of light
    see = n.new("ShaderNodeBsdfTransparent")
    if V("CAUSTIC") > 0:
        vo = n.new("ShaderNodeTexVoronoi", feature="DISTANCE_TO_EDGE")
        vo.inputs["Scale"].default_value = V("CAUSTIC_SCALE")
        n.link(mp.outputs["Vector"], vo.inputs["Vector"])
        net = n.ramp(vo.outputs["Distance"], 0.12, 0.0)
        c = n.math("ADD", 1.0 - 0.6 * V("CAUSTIC"), n.math("MULTIPLY", net, 0.6 * V("CAUSTIC")))
        cc = n.new("ShaderNodeCombineColor")
        for i in range(3):
            n.link(c, cc.inputs[i])
        n.link(cc.outputs[0], see.inputs["Color"])
    lp = n.new("ShaderNodeLightPath")
    sel = n.math("MAXIMUM", lp.outputs["Is Shadow Ray"], lp.outputs["Is Diffuse Ray"])
    t.links.new(n.mixs(sel, seen, see.outputs[0]), out.inputs["Surface"])
    no_emission_sampling(m)
    m["uw_done"] = True
    return m


# ---------------------------------------------------------------- the world and the sun
WORLD = {}
POST = {}
RINGS = {}


def set_sky(above, top=None, horizon=None, light=None, seen=None):
    """Per camera: above the water the sky is seen straight and lights the scene more (top / horizon colours as on screen,
    light = its strength as light, seen = its strength as seen); under the water everything goes back to the defaults."""
    if not WORLD:
        return
    if above:
        WORLD["top"].outputs[0].default_value = S(top)
        WORLD["hor"].outputs[0].default_value = S(horizon)
        WORLD["light"].outputs[0].default_value = light
        WORLD["seen"].outputs[0].default_value = seen
        WORLD["seen_on"].outputs[0].default_value = 1.0
        WORLD["glow"].outputs[0].default_value = V("DESC_SKY_SUN_GLOW")
    else:
        WORLD["glow"].outputs[0].default_value = 0.0
        WORLD["top"].outputs[0].default_value = S(V("SKY_COLOUR"))
        WORLD["hor"].outputs[0].default_value = S(V("SKY_COLOUR"))
        WORLD["light"].outputs[0].default_value = V("SKY_LIGHT")
        WORLD["seen"].outputs[0].default_value = V("OPENING")
        WORLD["seen_on"].outputs[0].default_value = 0.0


def set_rings(x, y, amount, radius=None):
    """Rings spreading on the water round (x, y) (Lulu's feet going in); amount 0 = none (every camera but that one)."""
    if RINGS:
        RINGS["x"].outputs[0].default_value = x
        RINGS["y"].outputs[0].default_value = y
        RINGS["amp"].outputs[0].default_value = amount
        RINGS["r"].outputs[0].default_value = V("DESC_RING_RADIUS") if radius is None else radius


def set_scatter(k):
    """The share of matte water seen from above (takes shadows); 0 = none (the default, every camera under the water)."""
    if "scatter" in RINGS:
        RINGS["scatter"].outputs[0].default_value = k


def world():
    w = bpy.data.worlds.new("uw_world")
    w.use_nodes = True
    t = w.node_tree
    t.nodes.clear()
    n = N(t)
    out = n.new("ShaderNodeOutputWorld")
    bg = n.new("ShaderNodeBackground")
    lp = n.new("ShaderNodeLightPath")
    # seen through the surface (a refracted ray, not a diffuse one) = the opening; otherwise the sky that lights things
    sel = n.math("MULTIPLY", lp.outputs["Is Transmission Ray"], n.math("SUBTRACT", 1.0, lp.outputs["Is Diffuse Ray"]))
    sel = n.math("MAXIMUM", sel, lp.outputs["Is Camera Ray"])
    # the sky the light comes from: its colour and strength are nodes the cameras above the water set (set_sky); their defaults
    # are SKY_COLOUR and SKY_LIGHT, which is what the cameras under the water always had
    top = n.new("ShaderNodeRGB")
    hor = n.new("ShaderNodeRGB")
    top.outputs[0].default_value = S(V("SKY_COLOUR"))
    hor.outputs[0].default_value = S(V("SKY_COLOUR"))
    tc = n.new("ShaderNodeTexCoord")
    sz = n.new("ShaderNodeSeparateXYZ")
    n.link(tc.outputs["Generated"], sz.inputs[0])
    sky = n.mixc(n.ramp(sz.outputs["Z"], -0.05, 0.6), hor.outputs[0], top.outputs[0])
    # towards the sun the sky goes paler and warmer (a node the cameras above the water set; 0 = none, the default)
    glow_k = n.new("ShaderNodeValue")
    glow_k.outputs[0].default_value = 0.0
    dsun = n.new("ShaderNodeVectorMath", operation="DOT_PRODUCT")
    n.link(tc.outputs["Generated"], dsun.inputs[0])
    n.link(tuple(sun_toward()), dsun.inputs[1])
    near_sun = n.math("POWER", n.math("MAXIMUM", dsun.outputs["Value"], 0.0), V("DESC_SKY_SUN_SHARP"))
    sky = n.addc(sky, n.scale(S(V("DESC_SKY_SUN")), n.math("MULTIPLY", near_sun, glow_k.outputs[0])))
    lightv = n.new("ShaderNodeValue")
    lightv.outputs[0].default_value = V("SKY_LIGHT")
    # a camera ray that meets the sky straight (above the water) or a mirror ray off the water's top: the sky as seen, its own
    # strength (seenv); and that only for the cameras above the water, which set seen_on to 1
    seenv = n.new("ShaderNodeValue")
    seenv.outputs[0].default_value = V("OPENING")
    seen_on = n.new("ShaderNodeValue")
    seen_on.outputs[0].default_value = 0.0
    straight = n.math("MULTIPLY", n.math("MAXIMUM", lp.outputs["Is Camera Ray"], n.math("MULTIPLY", lp.outputs["Is Glossy Ray"],
                                         n.math("SUBTRACT", 1.0, lp.outputs["Is Transmission Ray"]))), seen_on.outputs[0])
    col = n.mixc(sel, sky, S(V("OPENING_COLOUR")))
    col = n.mixc(straight, col, sky)
    n.link(col, bg.inputs["Color"])
    st = n.new("ShaderNodeMix", data_type="FLOAT")
    n.link(sel, st.inputs[0])
    n.link(lightv.outputs[0], st.inputs[2])
    st.inputs[3].default_value = V("OPENING")
    st2 = n.new("ShaderNodeMix", data_type="FLOAT")
    n.link(straight, st2.inputs[0])
    n.link(st.outputs[0], st2.inputs[2])
    n.link(seenv.outputs[0], st2.inputs[3])
    n.link(st2.outputs[0], bg.inputs["Strength"])
    WORLD.update({"top": top, "hor": hor, "light": lightv, "seen": seenv, "seen_on": seen_on, "glow": glow_k})
    t.links.new(bg.outputs[0], out.inputs["Surface"])
    bpy.context.scene.world = w
    return w


def sun():
    for ob in list(bpy.data.objects):
        if ob.type == "LIGHT":
            ob.hide_render = True
    l = bpy.data.lights.new("uw_sun", "SUN")
    l.energy = V("SUN_STRENGTH")
    l.color = V("SUN_COLOUR")
    l.angle = math.radians(V("SUN_ANGLE"))
    o = bpy.data.objects.new("uw_sun", l)
    bpy.context.scene.collection.objects.link(o)
    o.rotation_euler = sun_toward().to_track_quat("Z", "Y").to_euler()
    return o


def render_settings(res):
    sc = bpy.context.scene
    r = sc.render
    r.engine = "CYCLES"
    r.resolution_x, r.resolution_y, r.resolution_percentage = res, res * 9 // 16, 100
    r.image_settings.file_format = "PNG"
    r.image_settings.color_mode = "RGB"
    r.image_settings.color_depth = "8"
    r.film_transparent = False
    c = sc.cycles
    try:
        cp = bpy.context.preferences.addons["cycles"].preferences
        cp.compute_device_type = "OPTIX"
        cp.get_devices()
        for d in cp.devices:
            d.use = True
        c.device = "GPU"
    except Exception as e:
        print("[cycles_kit] no GPU:", e)
    c.samples = V("SAMPLES")
    c.use_adaptive_sampling = True
    c.adaptive_threshold = 0.02
    c.use_denoising = True
    for dn in ("OPTIX", "OPENIMAGEDENOISE"):
        try:
            c.denoiser = dn
            break
        except Exception:
            continue
    c.max_bounces = 8
    c.diffuse_bounces = 2
    c.glossy_bounces = 3
    c.transmission_bounces = 8
    c.transparent_max_bounces = 32
    c.volume_bounces = 0
    c.caustics_reflective = False
    c.caustics_refractive = False
    c.blur_glossy = 1.0
    c.sample_clamp_indirect = 6.0
    c.filter_width = 1.5
    c.seed = 0
    sc.view_settings.view_transform = "Standard"
    sc.view_settings.look = "None"
    sc.view_settings.exposure = V("EXPOSURE")
    sc.view_settings.gamma = 1.0
    bpy.context.view_layer.material_override = None
    # the compositor: a light brush (Kuwahara), nothing else
    r.use_compositing = True
    g = bpy.data.node_groups.new("uw_post", "CompositorNodeTree")
    g.interface.new_socket("Image", in_out="OUTPUT", socket_type="NodeSocketColor")
    rl = g.nodes.new("CompositorNodeRLayers")
    rl.scene = sc
    last = rl.outputs["Image"]
    GLARE.clear()
    if V("BEAMS") > 0:
        # the light shafts, painted in the compositor: the brightest part of the picture (the opening) dragged out in rays from
        # where the opening is on screen (Glare, Sun Beams), added back. Cut by every dark silhouette in front of the light
        # for free, since only bright pixels give rays. Before the Kuwahara, so the brush goes over them too.
        gl = g.nodes.new("CompositorNodeGlare")
        gl.inputs["Type"].default_value = "Sun Beams"
        for nm, val in (("Quality", "High"), ("Threshold", V("BEAMS_THRESHOLD")), ("Smoothness", V("BEAMS_SMOOTH")),
                        ("Strength", min(1.0, V("BEAMS"))), ("Size", V("BEAMS_LENGTH")), ("Jitter", V("BEAMS_JITTER")),
                        ("Saturation", 1.0), ("Tint", S(V("BEAMS_TINT")))):
            try:
                gl.inputs[nm].default_value = val
            except Exception as e:
                print(f"[cycles_kit] glare: {nm} not set ({e})")
        g.links.new(last, gl.inputs["Image"])
        GLARE.append(gl)
        # only the rays (the Glare output), kept off the opening itself by a soft round hole (or they wash Lulu and the flower,
        # who are silhouetted in it, into a grey haze), then added over the picture
        beams = gl.outputs["Glare"]
        if V("BEAMS_BLUR") > 0:
            # (the Sun Beams come out as fine hatched lines, a moire on Lulu and the boat: softened)
            bb = g.nodes.new("CompositorNodeBlur")
            g.links.new(beams, bb.inputs["Image"])
            r_ = V("BEAMS_BLUR") * res
            bb.inputs["Size"].default_value = (r_, r_)
            beams = bb.outputs[0]
        hole = None
        if V("BEAMS_HOLE") > 0:
            try:
                em = g.nodes.new("CompositorNodeEllipseMask")
                for nm, val in (("Position", (0.5, 0.5)), ("Size", (V("BEAMS_HOLE") * 0.5625, V("BEAMS_HOLE"))),
                                ("Value", 1.0), ("Mask", 0.0)):
                    if nm in em.inputs:
                        em.inputs[nm].default_value = val
                bl = g.nodes.new("CompositorNodeBlur")
                g.links.new(em.outputs[0], bl.inputs["Image"])
                r_ = V("BEAMS_HOLE_SOFT") * res
                bl.inputs["Size"].default_value = (r_, r_)
                hole = bl.outputs[0]
                GLARE.append(em)
                print("[cycles_kit] beams hole inputs:", [s.name for s in em.inputs])
            except Exception as e:
                print("[cycles_kit] beams: no hole,", e)
        if hole is not None:
            mk = g.nodes.new("ShaderNodeMix")
            mk.data_type = "RGBA"
            g.links.new(hole, mk.inputs[0])
            g.links.new(beams, mk.inputs[6])
            mk.inputs[7].default_value = (0, 0, 0, 1)
            beams = mk.outputs[2]
        ad = g.nodes.new("ShaderNodeMix")
        ad.data_type = "RGBA"
        ad.blend_type = "ADD"
        ad.inputs[0].default_value = V("BEAMS_ADD")
        POST["beams_add"] = ad
        g.links.new(last, ad.inputs[6])
        g.links.new(beams, ad.inputs[7])
        last = ad.outputs[2]
        print("[cycles_kit] glare outputs:", [s.name for s in gl.outputs])
    # a grade for the under-water part of the descent shot (factor 0 = nothing, the default: every still is untouched)
    gr = g.nodes.new("ShaderNodeMix")
    gr.data_type = "RGBA"
    gr.blend_type = "MULTIPLY"
    gr.inputs[0].default_value = 0.0
    g.links.new(last, gr.inputs[6])
    gr.inputs[7].default_value = tuple(V("ANIM_UW_GAIN")) + (1.0,)
    gr.clamp_result = False
    last = gr.outputs[2]
    POST["grade"] = gr
    k = int(round(V("KUWAHARA") * res / 1600.0))
    if k > 0:
        kw = g.nodes.new("CompositorNodeKuwahara")
        kw.inputs["Type"].default_value = "Anisotropic"
        kw.inputs["Size"].default_value = k
        kw.inputs["Uniformity"].default_value = 3
        kw.inputs["Sharpness"].default_value = 0.6
        kw.inputs["Eccentricity"].default_value = 1.0
        g.links.new(last, kw.inputs["Image"])
        last = kw.outputs["Image"]
    go = g.nodes.new("NodeGroupOutput")
    g.links.new(last, go.inputs[0])
    sc.compositing_node_group = g


# ---------------------------------------------------------------- the light shafts
GLARE = []          # the compositor's Sun Beams node (BEAMS), its centre set per camera by beams_centre()


def beams_centre(cam_ob):
    """Puts the rays' centre where the opening is on screen: BEAMS_CENTER if given, else the bent sun's direction (the
    brightest part of the window) projected through this camera."""
    if not GLARE:
        return
    from bpy_extras.object_utils import world_to_camera_view
    sc = bpy.context.scene
    c = V("BEAMS_CENTER")
    if c is None:
        bpy.context.view_layer.update()
        p = cam_ob.matrix_world.translation + sun_toward_under() * 50.0
        s = world_to_camera_view(sc, cam_ob, p)
        c = (s.x, s.y)
    GLARE[0].inputs["Sun Position"].default_value = (c[0], c[1])
    if len(GLARE) > 1 and "Position" in GLARE[1].inputs:
        GLARE[1].inputs["Position"].default_value = (c[0], c[1])
    print(f"[underwater] light shafts from screen point ({c[0]:.2f}, {c[1]:.2f}) (0,0 bottom left)")


# ---------------------------------------------------------------- the old light shafts (mesh, camera only; SHAFTS 0 = off)
SHAFT_OBS = []


def shaft_material():
    m = bpy.data.materials.get("uw_shaft")
    if m:
        return m
    m = bpy.data.materials.new("uw_shaft")
    m.use_nodes = True
    t = m.node_tree
    t.nodes.clear()
    n = N(t)
    out = n.new("ShaderNodeOutputMaterial")
    uv = n.new("ShaderNodeUVMap", uv_map="UVMap")
    sep = n.new("ShaderNodeSeparateXYZ")
    n.link(uv.outputs["UV"], sep.inputs[0])
    u, v = sep.outputs["X"], sep.outputs["Y"]
    across = n.math("SUBTRACT", 1.0, n.math("ABSOLUTE", n.math("SUBTRACT", n.math("MULTIPLY", u, 2.0), 1.0)))
    across = n.math("POWER", n.ramp(across, 0.0, 1.0), 2.0)              # soft on both sides, no visible edge
    # v: 0 at the top (above the water, seen through the surface) .. shaft_vs at the surface .. 1 at the foot. Fades in above,
    # brightest where it comes through the surface, fades out below
    vs = n.new("ShaderNodeAttribute", attribute_type="OBJECT", attribute_name="shaft_vs").outputs["Fac"]
    # fades in just under the surface (the part above it is not seen: refraction hides it, so a shaft at full strength at the
    # surface ends in a hard line at the window's rim)
    k1 = n.math("DIVIDE", n.math("SUBTRACT", v, vs), max(0.01, V("SHAFT_SOFT_TOP")), clamp=True)
    k1 = n.math("MULTIPLY", n.math("MULTIPLY", k1, k1), n.math("SUBTRACT", 3.0, n.math("MULTIPLY", k1, 2.0)))
    k2 = n.math("DIVIDE", n.math("SUBTRACT", v, vs), n.math("MAXIMUM", n.math("SUBTRACT", 1.0, vs), 0.001), clamp=True)
    # (bright where it comes in, falling off fast: a flat fade read as a grey slab)
    along = n.math("MULTIPLY", k1, n.math("MULTIPLY", n.math("EXPONENT", n.math("MULTIPLY", k2, -V("SHAFT_FALLOFF"))),
                                          n.math("SUBTRACT", 1.0, k2)))
    att = n.new("ShaderNodeAttribute", attribute_type="OBJECT", attribute_name="shaft_k")
    k = n.math("MULTIPLY", n.math("MULTIPLY", across, along), att.outputs["Fac"])
    em = n.emit(n.scale(S(V("SHAFT_COLOUR")), n.math("MULTIPLY", k, V("SHAFT_STRENGTH"))))
    tr = n.new("ShaderNodeBsdfTransparent")
    add = n.new("ShaderNodeAddShader")
    t.links.new(tr.outputs[0], add.inputs[0])
    t.links.new(em, add.inputs[1])
    t.links.new(add.outputs[0], out.inputs["Surface"])
    no_emission_sampling(m)
    m["uw_done"] = True
    return m


def shafts_for(cam_pos, gx, gy):
    """Rebuilds the shafts facing this camera: wide soft bands from inside the gap, down along the bent sun."""
    for ob in SHAFT_OBS:
        bpy.data.objects.remove(ob, do_unlink=True)
    SHAFT_OBS.clear()
    if V("SHAFTS") <= 0:
        return
    rs = random.Random(V("SHAFT_SEED"))
    d = -sun_toward_under()
    gap_r = V("gap_radius")
    mat = shaft_material()
    made, tries = 0, 0
    while made < V("SHAFTS") and tries < 60:
        tries += 1
        i = made
        a = rs.uniform(0, math.tau)
        rr = math.sqrt(rs.uniform(0.0, 1.0)) * V("SHAFT_FROM") * gap_r(a)
        p = Vector((gx + math.cos(a) * rr, gy + math.sin(a) * rr, -0.01))      # (the top touches the surface: one with the opening)
        # fanned out: each one's direction tipped away from the bent sun, outwards from the gap's middle
        out_ = Vector((math.cos(a), math.sin(a), 0.0))
        tip = math.radians(V("SHAFT_FAN")) * rs.uniform(0.3, 1.0)
        di = (d + out_ * math.tan(tip)).normalized()
        w = rs.uniform(*V("SHAFT_WIDTH"))
        Ln = V("SHAFT_LENGTH") * rs.uniform(0.7, 1.15)
        # (one that would pass close by the camera is a bright slab across the picture: skip it)
        cp = Vector(cam_pos)
        t_ = max(0.0, min(Ln, (cp - p).dot(di)))
        if (p + di * t_ - cp).length < 2.5 + w:
            continue
        made += 1
        side = di.cross(cp - p)
        if side.length < 1e-4:
            side = Vector((1, 0, 0))
        side.normalize()
        me = bpy.data.meshes.new(f"uw_shaft_{i}")
        bm = bmesh.new()
        uvl = bm.loops.layers.uv.new("UVMap")
        # a part above the water too (along the sun's own, unbent direction), seen through the surface: the shaft's top then
        # meets the opening on screen (refraction lifts what is above the water), instead of starting below its edge
        above = max(0.0, V("SHAFT_ABOVE"))
        d_air = -sun_toward()
        top = p - d_air * (above / max(-d_air.z, 0.2))
        ra, rows = (4 if above > 0 else 0), 8
        ln_air = (p - top).length
        total = ln_air + Ln
        pts = [top.lerp(p, k / ra) for k in range(ra)] + [p + di * (Ln * k / rows) for k in range(rows + 1)]
        vvals = [ln_air * k / ra / total for k in range(ra)] + [(ln_air + Ln * k / rows) / total for k in range(rows + 1)]
        vs = []
        for c, vv in zip(pts, vvals):
            below = max(0.0, (vv * total - ln_air) / Ln)
            spread = 1.0 + V("SHAFT_SPREAD") * below
            vs.append((bm.verts.new(c - side * w * 0.5 * spread), bm.verts.new(c + side * w * 0.5 * spread)))
        for k in range(len(vs) - 1):
            f = bm.faces.new((vs[k][0], vs[k][1], vs[k + 1][1], vs[k + 1][0]))
            for lp_, (uu, vv) in zip(f.loops, ((0, vvals[k]), (1, vvals[k]), (1, vvals[k + 1]), (0, vvals[k + 1]))):
                lp_[uvl].uv = (uu, vv)
        bm.to_mesh(me)
        bm.free()
        me.materials.append(mat)
        ob = bpy.data.objects.new(f"uw_shaft_{i}", me)
        bpy.context.scene.collection.objects.link(ob)
        ob["shaft_k"] = rs.uniform(0.55, 1.0)
        ob["shaft_vs"] = ln_air / total
        for vis in ("visible_diffuse", "visible_glossy", "visible_shadow", "visible_volume_scatter"):   # (camera and through the surface)
            if hasattr(ob, vis):
                setattr(ob, vis, False)
        SHAFT_OBS.append(ob)
    print(f"[underwater] light shafts: {made} (tries {tries})")


# ---------------------------------------------------------------- fish, Lulu, the flower, bubbles
def fish_mesh(bm, c, heading, pitch, length, bend, fin_share=1.0):
    """One fish, a soft body with a forked tail and two side fins; built along +x then turned to `heading`."""
    rot = Euler((0.0, -pitch, heading), "XYZ").to_matrix()
    nsec, ring = 9, 8
    rings = []
    for s in range(nsec + 1):
        t = s / nsec                                            # 0 tail root .. 1 nose
        x = (t - 0.55) * length
        h = length * 0.15 * (math.sin(math.pi * min(1.0, 0.08 + t * 0.95)) ** 0.75)
        h = max(h, length * 0.012)
        wdt = h * 0.55
        yoff = bend * length * 0.12 * math.sin(math.pi * (1.0 - t)) * (1.0 - t)
        rr = []
        for k in range(ring):
            a = k / ring * math.tau
            rr.append(bm.verts.new(c + rot @ Vector((x, yoff + math.sin(a) * wdt, math.cos(a) * h))))
        rings.append(rr)
    for s in range(nsec):
        for k in range(ring):
            j = (k + 1) % ring
            bm.faces.new((rings[s][k], rings[s][j], rings[s + 1][j], rings[s + 1][k]))
    bm.faces.new(list(reversed(rings[0])))
    nose = bm.verts.new(c + rot @ Vector((0.47 * length, 0, 0)))
    for k in range(ring):
        bm.faces.new((rings[-1][k], rings[-1][(k + 1) % ring], nose))
    # the tail: two lobes
    root_x = -0.55 * length
    yoff = bend * length * 0.12
    P = lambda x, y, z: bm.verts.new(c + rot @ Vector((x, y, z)))
    r0 = P(root_x, yoff, 0.0)
    up = P(root_x - 0.26 * length, yoff * 1.6, 0.17 * length)
    notch = P(root_x - 0.15 * length, yoff * 1.5, 0.0)
    dn = P(root_x - 0.26 * length, yoff * 1.6, -0.17 * length)
    bm.faces.new((r0, up, notch))
    bm.faces.new((r0, notch, dn))
    if fin_share > 0:
        for sd in (-1, 1):
            a = P(0.15 * length, sd * length * 0.05, -0.04 * length)
            b = P(0.0, sd * length * 0.17, -0.09 * length)
            cc = P(0.06 * length, sd * length * 0.05, -0.06 * length)
            bm.faces.new((a, b, cc))


class Life:
    def __init__(self, globs):
        self.g = globs

    def _mat(self, name, colour, trans=0.15):
        m = bpy.data.materials.new(name)
        m.use_nodes = True
        t = m.node_tree
        t.nodes.clear()
        n = N(t)
        out = n.new("ShaderNodeOutputMaterial")
        sh = thin(n, S(colour), trans, (0.6, 0.8, 0.4), 0.3, 0.8, 0.0, (1, 1, 1))
        t.links.new(sh, out.inputs["Surface"])
        no_emission_sampling(m)
        m["uw_done"] = True
        return m

    def fish(self, big, schools):
        """big: where each big fish is; schools: the middle of each loose school of small fish (each its own way)."""
        rs = random.Random(V("FISH_SEED") + 1)
        bm = bmesh.new()
        for c in big:
            # (turned mostly across the view, so the side shape reads: a fish seen head-on is a dot)
            fish_mesh(bm, c, rs.uniform(0, math.tau), rs.uniform(-0.25, 0.25), rs.uniform(*V("BIG_FISH_SIZE")), rs.uniform(-1, 1))
        left = V("SMALL_FISH")
        drifts = max(1, len(schools))
        for dft in range(drifts):
            count = left // (drifts - dft)
            left -= count
            cen = schools[dft] if schools else Vector((0, 0, -1))
            hd = rs.uniform(0, math.tau)
            dirv = Vector((math.cos(hd), math.sin(hd), 0))
            sidev = Vector((-dirv.y, dirv.x, 0))
            for k in range(count):
                c = cen + dirv * rs.uniform(-2.2, 2.2) + sidev * rs.uniform(-1.0, 1.0) + Vector((0, 0, rs.uniform(-0.5, 0.5)))
                if c.z > -0.15:
                    c.z = -0.15 - rs.uniform(0, 0.3)
                fish_mesh(bm, c, hd + rs.uniform(-0.35, 0.35), rs.uniform(-0.2, 0.2), rs.uniform(*V("SMALL_FISH_SIZE")), rs.uniform(-1, 1), fin_share=0)
        me = bpy.data.meshes.new("uw_fish")
        bm.to_mesh(me)
        bm.free()
        for p in me.polygons:
            p.use_smooth = True
        me.materials.append(self._mat("uw_fish", V("FISH_COLOUR")))
        ob = bpy.data.objects.new("uw_fish", me)
        bpy.context.scene.collection.objects.link(ob)
        return ob

    def flower_material(self):
        m = bpy.data.materials.new("uw_flower")
        m.use_nodes = True
        t = m.node_tree
        t.nodes.clear()
        n = N(t)
        out = n.new("ShaderNodeOutputMaterial")
        # pale towards the tips, deeper at the root, a lighter rim (the petal's own uv: v root -> tip)
        uv = n.new("ShaderNodeUVMap", uv_map="UVMap")
        sep = n.new("ShaderNodeSeparateXYZ")
        n.link(uv.outputs["UV"], sep.inputs[0])
        base = S(V("FLOWER_COLOUR"))
        root = S(tuple(c * 0.62 for c in V("FLOWER_COLOUR")))
        tip = S(tuple(min(1.0, c * 0.4 + 0.62) for c in V("FLOWER_COLOUR")))
        col = n.mixc(n.ramp(sep.outputs["Y"], 0.0, 0.45), root, base)
        col = n.mixc(n.ramp(sep.outputs["Y"], 0.7, 1.0, 0.0, 0.5), col, tip)
        sh = thin(n, col, V("FLOWER_TRANS"), V("FLOWER_TRANS_TINT"), 0.35, 1.25, V("FLOWER_SHADOW_PASS"), V("FLOWER_SHADOW_TINT"))
        t.links.new(sh, out.inputs["Surface"])
        no_emission_sampling(m)
        m["uw_done"] = True
        return m

    def build_flower(self, L):
        """The sinking flower: six thin curved petals (single sheets), a small heart, a 1.7 m stem. Head up, stem down."""
        head, stem_len = V("FLOWER_HEAD"), V("FLOWER_STEM")
        bm = bmesh.new()
        uvl = bm.loops.layers.uv.new("UVMap")
        plen = head * 0.5
        wind_co = []                                            # (the "wind" shape: flatter, rims turned up; see below)
        for i in range(6):
            a = i / 6 * math.tau + 0.2
            d = Vector((math.cos(a), math.sin(a), 0))
            s = Vector((-d.y, d.x, 0))
            nu, nv = 5, 8
            grid = []
            for jv in range(nv + 1):
                v = jv / nv
                row = []
                for iu in range(nu + 1):
                    u = iu / nu * 2 - 1
                    width = plen * 0.42 * math.sin(math.pi * min(1.0, 0.12 + v * 0.95)) ** 0.8
                    lift = 0.22 * plen * v * v - 0.05 * plen * v + 0.10 * plen * u * u   # curved up at the tips, cupped
                    p = d * (0.04 + v * plen) + s * u * width + Vector((0, 0, lift + 0.02 * math.sin(i * 1.7) * v))
                    row.append(bm.verts.new(p))
                    # held up by the air while falling: nearly flat, only the outer rim turned up, a little more open
                    lw = plen * (0.02 * v + V("DESC_PETAL_RIM_UP") * v ** 4 + 0.03 * u * u * v)
                    wind_co.append(d * (0.04 + v * plen * 1.05) + s * u * width * 1.05 + Vector((0, 0, lw + 0.01 * math.sin(i * 1.7) * v)))
                grid.append(row)
            for jv in range(nv):
                for iu in range(nu):
                    f = bm.faces.new((grid[jv][iu], grid[jv][iu + 1], grid[jv + 1][iu + 1], grid[jv + 1][iu]))
                    for lp_, (uu, vv) in zip(f.loops, ((iu / nu, jv / nv), ((iu + 1) / nu, jv / nv), ((iu + 1) / nu, (jv + 1) / nv), (iu / nu, (jv + 1) / nv))):
                        lp_[uvl].uv = (uu, vv)
        me = bpy.data.meshes.new("uw_flower_head")
        bm.to_mesh(me)
        bm.free()
        for p in me.polygons:
            p.use_smooth = True
        me.materials.append(self.flower_material())
        head_ob = bpy.data.objects.new("uw_flower", me)
        bpy.context.scene.collection.objects.link(head_ob)
        # a shape key "wind" (the vertices were made in the same order): 0 = the flower as it was (under, sink, swim), the
        # descent sets it (set_flower_wind)
        if len(wind_co) == len(me.vertices):
            head_ob.shape_key_add(name="Basis")
            kb = head_ob.shape_key_add(name="wind")
            for k, co in enumerate(wind_co):
                kb.data[k].co = co
            kb.value = 0.0
        # heart and stem: one more mesh, green / yellow
        bm = bmesh.new()
        bmesh.ops.create_uvsphere(bm, u_segments=10, v_segments=6, radius=head * 0.07)
        bmesh.ops.scale(bm, vec=(1, 1, 0.6), verts=bm.verts)
        pts = [Vector((0.05 * math.sin(k / 10 * math.pi * 1.3), 0.03 * math.sin(k / 10 * math.pi), -stem_len * k / 10)) for k in range(11)]
        rings = []
        for k, p in enumerate(pts):
            w = 0.022 * (1.0 - 0.3 * k / 10)
            rings.append([bm.verts.new(p + Vector((math.cos(a) * w, math.sin(a) * w, 0))) for a in [s / 6 * math.tau for s in range(6)]])
        for k in range(10):
            for i in range(6):
                j = (i + 1) % 6
                bm.faces.new((rings[k][i], rings[k][j], rings[k + 1][j], rings[k + 1][i]))
        me2 = bpy.data.meshes.new("uw_flower_stem")
        bm.to_mesh(me2)
        bm.free()
        for p in me2.polygons:
            p.use_smooth = True
        sm_ = bpy.data.materials.new("uw_flower_stem")
        sm_.use_nodes = True
        t = sm_.node_tree
        t.nodes.clear()
        n = N(t)
        out = n.new("ShaderNodeOutputMaterial")
        t.links.new(thin(n, S((0.55, 0.72, 0.28)), 0.5, V("LEAF_TRANS_TINT"), 0.4, 1.1, 0.2, V("LEAF_SHADOW_TINT")), out.inputs["Surface"])
        no_emission_sampling(sm_)
        sm_["uw_done"] = True
        me2.materials.append(sm_)
        stem_ob = bpy.data.objects.new("uw_flower_stem", me2)
        bpy.context.scene.collection.objects.link(stem_ob)
        stem_ob.parent = head_ob
        return head_ob

    def pose_lulu(self, lulu, arms=None, head=None):
        """A light pose if the model has a rig: arms lifted out from the sides, head tipped back. Bone names are guessed from
        the usual words; what was found is printed. arms / head in degrees (None = LULU_ARMS / LULU_HEAD_UP)."""
        arms = math.radians(V("LULU_ARMS") if arms is None else arms)
        head = math.radians(V("LULU_HEAD_UP") if head is None else head)
        rigs = [o for o in [lulu] + list(lulu.children_recursive) if o.type == "ARMATURE"]
        if not rigs or (arms == 0 and head == 0):
            print("[underwater] Lulu: no rig (or no pose asked); left as he is")
            return
        for rig in rigs:
            names = [b.name for b in rig.pose.bones]
            print(f"[underwater] Lulu's rig {rig.name}: {len(names)} bones: {', '.join(names[:40])}")
            done = []
            for pb in rig.pose.bones:
                nm = pb.name.lower()
                side = 1 if any(t in nm for t in ("left", "_l", ".l", "l_", "lft")) else -1 if any(
                    t in nm for t in ("right", "_r", ".r", "r_", "rgt")) else 0
                pb.rotation_mode = "XYZ"
                if ("upperarm" in nm or "upper_arm" in nm or nm.endswith("arm.l") or nm.endswith("arm.r") or
                        ("arm" in nm and "fore" not in nm and "lower" not in nm and "hand" not in nm)) and side:
                    pb.rotation_euler = (0.0, 0.0, side * arms)
                    done.append(pb.name)
                elif nm.startswith("head") or nm.endswith("head") or "neck" in nm:
                    pb.rotation_euler = (-head * (0.5 if "neck" in nm else 1.0), 0.0, 0.0)
                    done.append(pb.name)
            print(f"[underwater] Lulu posed: {', '.join(done) or 'no arm or head bone recognised'}")

    @staticmethod
    def _rigs(lulu):
        return [o for o in [lulu] + list(lulu.children_recursive) if o.type == "ARMATURE"]

    def pose_reset(self, lulu):
        """Every bone back to the model's own pose (so one camera's pose never leaks into another's)."""
        for rig in self._rigs(lulu):
            for pb in rig.pose.bones:
                pb.matrix_basis = Matrix.Identity(4)
        bpy.context.view_layer.update()

    @staticmethod
    def _aim(rig, pb, target_w):
        """Turns a pose bone (about its head) so it points at a world-space point."""
        bpy.context.view_layer.update()
        inv = rig.matrix_world.inverted()
        t = inv @ Vector(target_w)
        m = pb.matrix.copy()
        head = m.translation.copy()
        cur = (m.to_3x3() @ Vector((0, 1, 0))).normalized()
        want = (t - head)
        if want.length < 1e-6:
            return
        rot = cur.rotation_difference(want.normalized()).to_matrix().to_4x4()
        pb.matrix = Matrix.Translation(head) @ rot @ m.to_3x3().to_4x4()
        bpy.context.view_layer.update()

    def pose_hold(self, lulu, chest_fwd=0.20, legs_bend=25.0, head_up=10.0):
        """Both hands together in front of his chest, round a stem (the descent reference): each arm a two-bone chain bent so
        the hand reaches a point chest_fwd m in front of the chest; legs hanging, a little bent; head up a little. Bone names
        are mixamo's. Returns the world point the hands meet at (where the stem goes), or None if there is no rig."""
        rigs = self._rigs(lulu)
        if not rigs:
            return None
        rig = rigs[0]
        pbs = rig.pose.bones
        get = lambda nm: pbs.get("mixamorig:" + nm)
        self.pose_reset(lulu)
        mw = lulu.matrix_world.to_3x3()
        fwd = (mw @ Vector((0, -1, 0))).normalized()                # (the model faces -y in its own space)
        up = (mw @ Vector((0, 0, 1))).normalized()
        right = fwd.cross(up).normalized()
        sp = get("Spine2") or get("Spine1")
        chest = rig.matrix_world @ sp.head if sp else lulu.matrix_world.translation + up * 0.6
        grip = chest + fwd * chest_fwd + up * 0.02
        for side, sgn in (("Left", -1.0), ("Right", 1.0)):
            ua, fa = get(side + "Arm"), get(side + "ForeArm")
            if not ua or not fa:
                continue
            bpy.context.view_layer.update()
            sh = rig.matrix_world @ ua.head
            l1 = (ua.tail - ua.head).length * rig.matrix_world.to_scale()[0]
            l2 = (fa.tail - fa.head).length * rig.matrix_world.to_scale()[0]
            # (which side is "left" in the model: the shoulder's own side of the chest decides)
            s_side = 1.0 if (sh - chest).dot(right) > 0 else -1.0
            hand = grip + right * s_side * 0.03
            d = min((hand - sh).length, (l1 + l2) * 0.98)
            dirv = (hand - sh).normalized()
            pole = (-up + right * s_side * 0.7 - fwd * 0.1)
            pole = (pole - dirv * pole.dot(dirv)).normalized()
            a = (l1 * l1 - l2 * l2 + d * d) / (2 * d)
            h = math.sqrt(max(0.0, l1 * l1 - a * a))
            elbow = sh + dirv * a + pole * h
            self._aim(rig, ua, elbow)
            self._aim(rig, fa, sh + dirv * d)
        # fingers curled round the stem: every finger joint turned about its own axis (mixamo's finger bones curl about local
        # x on most rigs; DESC_FINGER_AXIS / the sign of DESC_FINGER_CURL if this one curls the wrong way)
        curl = math.radians(V("DESC_FINGER_CURL"))
        ax = V("DESC_FINGER_AXIS")
        n_f = 0
        for pb in pbs:
            nm = pb.name
            if "Hand" in nm and any(f in nm for f in ("Index", "Middle", "Ring", "Pinky", "Thumb")) and nm[-1] in "123":
                k = curl * (0.6 if "Thumb" in nm else 1.0)
                pb.rotation_mode = "XYZ"
                e = [0.0, 0.0, 0.0]
                e["XYZ".index(ax)] = k
                pb.rotation_euler = tuple(e)
                n_f += 1
        if not getattr(self, "_fingers_said", False):
            print(f"[underwater] fingers curled: {n_f} joints, {V('DESC_FINGER_CURL')} deg about local {ax}")
            self._fingers_said = True
        for side in ("Left", "Right"):
            ul, ll = get(side + "UpLeg"), get(side + "Leg")
            if ul and ll:
                hip = rig.matrix_world @ ul.head
                b = math.radians(legs_bend)
                self._aim(rig, ul, hip + (-up * math.cos(b * 0.5) + fwd * math.sin(b * 0.5)))
                knee = rig.matrix_world @ ll.head
                self._aim(rig, ll, knee + (-up * math.cos(b) - fwd * math.sin(b) * 0.6))
        hd = get("Head")
        if hd and head_up:
            hd.rotation_mode = "XYZ"
            hd.rotation_euler = (-math.radians(head_up), 0.0, 0.0)
        bpy.context.view_layer.update()
        return grip

    def lulu_and_flower(self, lp, fp, cam):
        L = self.g["L"]
        lulu = None
        try:
            lulu = L["bring"]("Assets/Art/Incoming/char_lulu_v03.fbx", "lulu_uw", height=1.1)
        except Exception as e:
            print("[underwater] Lulu did not import:", e)
        if lulu is None:
            print("[underwater] Lulu: a stand-in of the right size")
            bpy.ops.mesh.primitive_uv_sphere_add(radius=0.3, location=(0, 0, 0.8))
            hd = bpy.context.object
            bpy.ops.mesh.primitive_cylinder_add(radius=0.22, depth=0.55, location=(0, 0, 0.3))
            bd = bpy.context.object
            lulu = bpy.data.objects.new("lulu_uw", None)
            bpy.context.scene.collection.objects.link(lulu)
            for o in (hd, bd):
                o.parent = lulu
                o.data.materials.append(self._mat("uw_lulu_standin", (0.80, 0.74, 0.62)))
            lulu["foot"] = 0.0
        foot = lulu.get("foot", 0.0)
        lulu.rotation_euler = (-math.radians(V("LULU_TILT")), 0.0, math.pi + math.radians(-V("LULU_TURN")))
        lulu.location = (lp.x, lp.y, lp.z - foot)
        for o in lulu.children_recursive:                       # (no plastic: the Principled's own shine off)
            if o.type == "MESH":
                for s in o.material_slots:
                    if s.material and s.material.use_nodes:
                        for nd in s.material.node_tree.nodes:
                            if nd.type == "BSDF_PRINCIPLED":
                                nd.inputs["Roughness"].default_value = 1.0
        try:
            self.pose_lulu(lulu)
        except Exception as e:
            print("[underwater] Lulu: pose failed:", e)
        fl = self.build_flower(L)
        fl.location = fp
        # its own lean, then turned towards facing the camera (the head's up axis pointing away from it: the camera sees the
        # undersides of the petals, which the sun comes through)
        own = Euler((math.radians(V("FLOWER_TILT")[0]), math.radians(V("FLOWER_TILT")[1]), 0.4)).to_matrix() @ Vector((0, 0, 1))
        away = (Vector(fp) - Vector(cam)).normalized()
        up = own.lerp(away, V("FLOWER_FACE_CAM")).normalized()
        fl.rotation_euler = up.to_track_quat("Z", "Y").to_euler()
        return lulu, fl

    def bubbles(self, lp):
        rs = random.Random(V("FISH_SEED") + 3)
        m = self._mat("uw_bubble", (0.85, 0.98, 0.96), trans=0.6)
        for i in range(V("BUBBLES")):
            bpy.ops.mesh.primitive_uv_sphere_add(radius=rs.uniform(0.015, 0.04), segments=12, ring_count=8,
                                                 location=lp + Vector((rs.uniform(-0.3, 0.3), rs.uniform(-0.3, 0.3), 1.2 + rs.uniform(0, 1.6))))
            bpy.context.object.data.materials.append(m)
