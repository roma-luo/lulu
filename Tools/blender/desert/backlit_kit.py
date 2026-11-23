"""The backlit recipe of the study (study_backlit.py) as a module, for scene_alpine.py (ENGINE='cycles').

What is here: the thin, single-sided curved petals and the flowers built from them, the stems and grass blades
as thin translucent ribbons, the near dark leaves (midrib light/dark fold, a thin lit edge on the side that faces
the light) and the closed tulip-like buds; and their Cycles materials (Diffuse + Translucent mix, and the
"shadow pass": shadow rays partly go through a tinted Transparent, so a petal under another petal, or under its
shadow, is one step deeper rather than black).

Differences from the study (the study itself does NOT import this file, so its render stays exactly as it was):
  - the petal's colour family (variant coral 0 .. rose 0.5 .. crimson 1), thickness and rim boost come from mesh
    attributes 'var', 'thk', 'rmb' (not the object's colour), so geometry-node instances keep them; every instance
    shifts its variant a little by Object Info > Random (PETAL['var_jitter']);
  - petal colour palettes for white and pale yellow flowers (PALETTES);
  - flowers are built in object space too (prototypes for scattering), with the stem in the same mesh;
  - grass tufts (prototypes) from the same blade ribbons, darker at the root, lit at the tip.

Every number is in the dicts below; scene_alpine.py puts these same dict objects in its LOOK block, so
`--set PETAL.mix=0.8` works there. Colours are SCREEN colours (sRGB 0..1); C() converts to linear.
"""
import math
import random

import bpy
from mathutils import Matrix, Vector

# ================================================================ the recipe's numbers (the study's, r20)
PETAL = dict(trans_coral=(0.95, 0.52, 0.56), trans_rose=(0.93, 0.28, 0.44), trans_crimson=(0.80, 0.12, 0.28),
             base_coral=(0.86, 0.46, 0.50), base_rose=(0.74, 0.22, 0.34), base_crimson=(0.62, 0.12, 0.22),
             tip=(0.95, 0.84, 0.84), tip_amt=0.3, tip_from=0.6,
             rim=(0.98, 0.86, 0.84), rim_crimson=(0.95, 0.45, 0.55), rim_amt=0.45, rim_w=0.08,
             root=(0.62, 0.16, 0.30), root_amt=0.35, root_len=0.35,
             mix=0.82, crimson_pale=0.7, thick_col=(0.55, 0.12, 0.22),
             rim_glow=0.5, shadow_pass=0.38, shadow_tint=(0.94, 0.68, 0.74),
             var_jitter=0.25)          # +- half this, per instance (Object Info > Random)
# other colour families: the same keys as PETAL (only the colours); variant 0..1 still runs through them
PALETTES = {
    "white": dict(trans_coral=(0.99, 0.95, 0.88), trans_rose=(0.98, 0.90, 0.86), trans_crimson=(0.95, 0.84, 0.82),
                  base_coral=(0.90, 0.88, 0.84), base_rose=(0.88, 0.82, 0.80), base_crimson=(0.84, 0.76, 0.76),
                  tip=(1.0, 0.98, 0.95), root=(0.88, 0.72, 0.40), rim=(1.0, 0.98, 0.94), rim_crimson=(1.0, 0.92, 0.90),
                  thick_col=(0.80, 0.70, 0.60), shadow_tint=(0.96, 0.94, 0.86)),
    "yellow": dict(trans_coral=(1.0, 0.90, 0.42), trans_rose=(0.99, 0.82, 0.34), trans_crimson=(0.97, 0.72, 0.26),
                   base_coral=(0.92, 0.78, 0.32), base_rose=(0.90, 0.70, 0.26), base_crimson=(0.86, 0.60, 0.20),
                   tip=(1.0, 0.96, 0.70), root=(0.85, 0.50, 0.14), rim=(1.0, 0.97, 0.75), rim_crimson=(1.0, 0.90, 0.60),
                   thick_col=(0.80, 0.55, 0.15), shadow_tint=(0.98, 0.92, 0.62)),
}
FLOWER = dict(petals=(6, 8), width=(0.38, 0.48), len_rnd=0.25, width_rnd=0.20, rise_rnd=25.0, twist_rnd=20.0,
              curl=(-25.0, 30.0), droop_p=0.2, droop=35.0, phi_rnd=0.30, tip_round=0.30, notch=(0.0, 0.025),
              trough=(0.02, 0.07), big_n=(2, 3), big_scale=1.22, small_scale=0.82, sweep=(0.08, 0.28))
GEO = dict(stem_r=0.065, stem_cup=0.6, width_root=0.12, width_peak=0.66, width_exp=0.9, sink=0.6,
           bow=0.12)       # how far a stem bows sideways (share of its height)
CALYX = dict(base=(0.30, 0.48, 0.16), trans=(0.45, 0.85, 0.25), mix=0.75)
STEM = dict(base=(0.16, 0.30, 0.09), trans=(0.62, 0.85, 0.30), mix=0.72, shadow_pass=0.35,
            shadow_tint=(0.65, 0.80, 0.25),
            # the stem darker under its own head (U 0 = top) and in one or two seeded bands (the heads above it)
            dark=(0.10, 0.20, 0.06), top_dark=0.75, top_len=0.22, band=0.6, band_scale=3.0)
# the air, in the surfaces' own shaders (camera rays only; nothing in the compositor): far layers fade toward a
# colour that is warm on the sun's side of the view and cool on the other; 0 below `near` m, `max` at `far` m (log)
AIR = dict(on=1, near=2500.0, far=16000.0, max=0.45, warm=(0.93, 0.93, 0.87), cool=(0.74, 0.83, 0.95))
# the glowing air low in the valley: things between d0..d3 m, looking toward the sun, go toward a warm yellow-green
# (full from d1 to d2), so the stand and the meadow behind it glow, and the mountains beyond are untouched
HAZE = dict(on=1, col=(0.88, 0.93, 0.58), amt=0.6, d0=10.0, d1=45.0, d2=220.0, d3=700.0, sun_from=-0.1,
            elev=(0.04, 0.14))     # sin of the sightline's angle above/below level where the glow fades out
# grass blades: rnd attribute picks trans..trans2; the foot is darker (foot colour, over foot_len of the blade)
# patches: tufts in a slow noise over their position (patch_scale per m) go toward patch_col (a deeper olive),
# so the field is not one even green
BLADE = dict(base=(0.30, 0.44, 0.18), trans=(0.68, 0.82, 0.38), trans2=(0.44, 0.60, 0.22), mix=0.7,
             # Roma 2026-11-19 "草黑的部分很多，有点渣渣的、很硬": the feet were near black over half the blade
             # (foot (0.10,0.20,0.06) x 0.85 over 0.55), the blades' shadows near opaque (0.22) and the tips a
             # bright speckle (0.6). Now the foot is a deep green, shadows pass green light, the tip is quieter.
             shadow_pass=0.75, shadow_tint=(0.70, 0.85, 0.35),
             foot=(0.22, 0.38, 0.12), foot_amt=0.45, foot_len=0.4, base_foot=(0.12, 0.22, 0.07),
             patch_scale=0.25, patch_amt=0.7, patch_col=(0.26, 0.40, 0.12), patch_lo=0.42, patch_hi=0.6,
             tip_col=(0.88, 0.94, 0.52), tip_amt=0.35, tip_from=0.55,    # the thin tip lit through, paler yellow-green
             # Roma 2026-11-19, with target_desert_grass_soft.png: "到下面那个地方的时候，它应该是那种慢慢融入成同一个
             # 颜色的……很软……你现在这个……很硬很尖". The lower ground_len of every blade turns into the GROUND's own
             # surface (a diffuse colour with the ground's up normal: ground / ground2 by the same slow noise the
             # ground uses), so the stand melts into one colour field below and only the tips are blades; the tips
             # fade out (tip_fade of transparency from tip_fade_from) instead of ending in a point.
             # ground_emit: the share of that surface that is its own colour, unlit (a painted colour field: no
             # speckle of flower and blade shadows on it); the rest is lit (Lulu's and the clouds' shadows still read)
             # (ground_len 0.8 with a light ground (0.47,0.66,0.24): a flat carpet with sparse tufts in the wide
             # shots; now a deeper base and more of the blade left, so the stand has depth and still melts below)
             ground=(0.36, 0.56, 0.20), ground2=(0.26, 0.44, 0.17), ground_amt=1.0, ground_len=0.55, ground_emit=0.75,
             tip_fade=0.6, tip_fade_from=0.7)
LEAF = dict(base_dark=(0.05, 0.08, 0.05), base_lit=(0.26, 0.38, 0.17), base_sky=(0.36, 0.46, 0.26), trans=(0.36, 0.50, 0.16),
            mix_dark=0.03, mix_lit=0.45, rim_col=(0.92, 0.95, 0.70), rim_w=0.07, rim_amt=1.0, rim_glow=0.35,
            half_col=(0.17, 0.27, 0.12), half_amt=0.7, fold_col=(0.18, 0.28, 0.13))
TULIP = dict(petals=5, width=0.78, rise=84.0, curl=-22.0, trough=0.25, tip_round=0.55, variant=0.6, thick=0.75, rim=1.0)   # (variant 1.0: crimson, near maroon in shade)

_S = dict(to_sun=Vector((0.0, 0.7, 0.7)).normalized(), coll=None)


def setup(to_sun, coll):
    """the direction to the sun (for the lit-edge sides) and the collection new objects go into"""
    _S["to_sun"] = Vector(to_sun).normalized()
    _S["coll"] = coll


def lin(c):
    return c / 12.92 if c <= 0.04045 else ((c + 0.055) / 1.055) ** 2.4


def C(r, g, b, a=1.0):
    return (lin(r), lin(g), lin(b), a)


def smoothstep(a, b, x):
    t = min(1.0, max(0.0, (x - a) / (b - a)))
    return t * t * (3 - 2 * t)


# ================================================================ meshes
class MB:
    """quads with UVs, material indices and per-vertex float attributes"""

    def __init__(self):
        self.v, self.f, self.uv, self.mi = [], [], [], []
        self.attrs = {}

    def grid(self, pts, uvs, mat, attrs=None):
        nr, nc = len(pts), len(pts[0])
        base = len(self.v)
        for name in set(self.attrs) | set(attrs or {}):
            lst = self.attrs.setdefault(name, [0.0] * base)
            if attrs and name in attrs:
                for r in range(nr):
                    lst.extend(attrs[name][r])
            else:
                lst.extend([0.0] * (nr * nc))
        for r in range(nr):
            self.v.extend(pts[r])
        for r in range(nr - 1):
            for c in range(nc - 1):
                a = base + r * nc + c
                self.f.append((a, a + 1, a + nc + 1, a + nc))
                self.uv.append((uvs[r][c], uvs[r][c + 1], uvs[r + 1][c + 1], uvs[r + 1][c]))
                self.mi.append(mat)

    def build(self, name, mats, colour=(0, 0, 0, 1), consts=None, coll=None, smooth=True):
        me = bpy.data.meshes.new(name)
        me.from_pydata([tuple(p) for p in self.v], [], self.f)
        uvl = me.uv_layers.new(name="UVMap")
        for poly in me.polygons:
            for li, uvv in zip(poly.loop_indices, self.uv[poly.index]):
                uvl.data[li].uv = uvv
        me.polygons.foreach_set("material_index", self.mi)
        me.polygons.foreach_set("use_smooth", [smooth] * len(me.polygons))
        n = len(me.vertices)
        for an, vals in self.attrs.items():
            if any(v > 0 for v in vals):
                at = me.attributes.new(an, "FLOAT", "POINT")
                at.data.foreach_set("value", vals)
        for an, val in (consts or {}).items():
            at = me.attributes.new(an, "FLOAT", "POINT")
            at.data.foreach_set("value", [float(val)] * n)
        for m in mats:
            me.materials.append(m)
        me.update()
        ob = bpy.data.objects.new(name, me)
        ob.color = colour
        (coll or _S["coll"] or bpy.context.scene.collection).objects.link(ob)
        return ob


def frame_from_axis(n, spin):
    n = n.normalized()
    a = Vector((1, 0, 0)) if abs(n.x) < 0.9 else Vector((0, 1, 0))
    x = (a - n * a.dot(n)).normalized()
    y = n.cross(x)
    cs, sn = math.cos(spin), math.sin(spin)
    x2 = x * cs + y * sn
    y2 = n.cross(x2)
    return x2, y2, n


def width_profile(t):
    g = GEO
    return g["width_root"] + (1.0 - g["width_root"]) * math.sin(0.5 * math.pi * min(t / g["width_peak"], 1.0)) ** g["width_exp"]


def petal(mb, centre, X, Y, N, phi, L, W, cup, curl, trough, notch, rnd, mat, nt=12, ns=6, lift=0.0, tip_round=None,
          twist=None, sweep=0.0):
    """one thin, curved petal (the study's). U along (0 root .. 1 tip), V across."""
    rad = X * math.cos(phi) + Y * math.sin(phi)
    side = N.cross(rad)
    rs = smoothstep(-0.1, 0.4, rad.dot(_S["to_sun"]))
    th0 = math.radians(cup)
    k = math.radians(curl) / max(L, 1e-6)
    tw = math.tan(math.radians(twist if twist is not None else rnd.uniform(-10, 10)))
    rows, uvs = [], []
    for i in range(nt + 1):
        t = i / nt
        row, urow = [], []
        for j in range(ns + 1):
            s = -1.0 + 2.0 * j / ns
            ls = 1.0 - (FLOWER["tip_round"] if tip_round is None else tip_round) * s ** 2 \
                - notch * math.exp(-((abs(s) - 0.36) / 0.20) ** 2) * (t ** 6)
            a = t * L * ls
            if abs(k) > 1e-6:
                x = (math.sin(th0 + k * a) - math.sin(th0)) / k
                z = (math.cos(th0) - math.cos(th0 + k * a)) / k
            else:
                x, z = a * math.cos(th0), a * math.sin(th0)
            w = W * width_profile(t)
            y = s * w * 0.5
            th = th0 + k * a
            nx, nz = -math.sin(th), math.cos(th)
            off = trough * w * s * s + tw * y * min(1.0, t * 1.5) + lift
            row.append(centre + rad * (x + nx * off) + side * (y + sweep * L * t * t) + N * (z + nz * off))
            urow.append((t, (s + 1.0) * 0.5))
        rows.append(row)
        uvs.append(urow)
    mb.grid(rows, uvs, mat, {"rimside": [[rs] * (ns + 1) for _ in range(nt + 1)]})


def tube(mb, pts, radii, mat, sides=8):
    rows, uvs = [], []
    n = len(pts)
    prev_side = None
    for i, p in enumerate(pts):
        t = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)]).normalized()
        if prev_side is None:
            a = Vector((1, 0, 0)) if abs(t.x) < 0.9 else Vector((0, 1, 0))
            prev_side = (a - t * a.dot(t)).normalized()
        sx = (prev_side - t * prev_side.dot(t)).normalized()
        prev_side = sx
        sy = t.cross(sx)
        rows.append([p + (sx * math.cos(2 * math.pi * j / sides) + sy * math.sin(2 * math.pi * j / sides)) * radii[i]
                     for j in range(sides + 1)])
        uvs.append([(j / sides, i / (n - 1)) for j in range(sides + 1)])
    mb.grid(rows, uvs, mat)


def bezier(p0, p1, p2, p3, n):
    out = []
    for i in range(n + 1):
        t = i / n
        u = 1 - t
        out.append(p0 * u ** 3 + p1 * 3 * u * u * t + p2 * 3 * u * t * t + p3 * t ** 3)
    return out


def ribbon(mb, spine, widths, normal_hint, mat, cup=0.2, twist_deg=0.0, nw=4, fold=0.0, roll=0.0, rimside=False,
           extra=None):
    """a leaf, blade or stem: spine points, a width at each, facing roughly normal_hint; U along, V across.
    extra: {name: value} constant per-vertex attributes for this ribbon"""
    rows, uvs, rims = [], [], []
    n = len(spine)
    for i in range(n):
        t = (spine[min(i + 1, n - 1)] - spine[max(i - 1, 0)]).normalized()
        side = t.cross(normal_hint)
        if side.length < 1e-6:
            side = t.cross(Vector((1, 0, 0)))
        side.normalize()
        ang = math.radians(twist_deg) * (i / max(n - 1, 1))
        nrm = side.cross(t).normalized()
        side2 = side * math.cos(ang) + nrm * math.sin(ang)
        nrm2 = side2.cross(t).normalized()
        row, urow, rrow = [], [], []
        for j in range(nw + 1):
            s = -1.0 + 2.0 * j / nw
            w = widths[i] * 0.5
            lift = cup * w * s * s + fold * w * abs(s) + roll * w * s * s * s
            row.append(spine[i] + side2 * (s * w) + nrm2 * lift)
            urow.append((i / (n - 1), (s + 1) * 0.5))
            if rimside:
                up = (side2 * (1.0 if s >= 0 else -1.0)).dot(Vector((0, 0, 1)) * 0.6 + _S["to_sun"] * 0.4)
                rrow.append(smoothstep(-0.05, 0.25, up))
        rows.append(row)
        uvs.append(urow)
        rims.append(rrow)
    attrs = {"rimside": rims} if rimside else {}
    for k_, v_ in (extra or {}).items():
        attrs[k_] = [[v_] * (nw + 1) for _ in range(n)]
    mb.grid(rows, uvs, mat, attrs or None)


def catmull(pts, n):
    P = [pts[0] + (pts[0] - pts[1])] + list(pts) + [pts[-1] + (pts[-1] - pts[-2])]
    out = []
    segs = len(pts) - 1
    for i in range(n + 1):
        f = i / n * segs
        k = min(int(f), segs - 1)
        t = f - k
        p0, p1, p2, p3 = P[k], P[k + 1], P[k + 2], P[k + 3]
        out.append(0.5 * ((2 * p1) + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t
                          + (-p0 + 3 * p1 - 3 * p2 + p3) * t ** 3))
    return out


# ================================================================ materials (Cycles)
def new_mat(name):
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    nt.nodes.clear()
    out = nt.nodes.new("ShaderNodeOutputMaterial")
    m.use_backface_culling = False
    for attr, val in (("surface_render_method", "DITHERED"), ("use_transparent_shadow", True)):
        try:
            setattr(m, attr, val)
        except Exception:
            pass
    return m, nt, out


class NB:
    def __init__(self, nt):
        self.nt = nt

    def n(self, typ, **inputs):
        node = self.nt.nodes.new(typ)
        for k, v in inputs.items():
            self.set(node.inputs[k], v)
        return node

    def set(self, sock, v):
        if isinstance(v, bpy.types.NodeSocket):
            self.nt.links.new(v, sock)
        else:
            sock.default_value = v

    def math(self, op, a, b=None, clamp=False):
        node = self.nt.nodes.new("ShaderNodeMath")
        node.operation = op
        node.use_clamp = clamp
        self.set(node.inputs[0], a)
        if b is not None:
            self.set(node.inputs[1], b)
        return node.outputs[0]

    def mix(self, fac, a, b, blend="MIX"):
        node = self.nt.nodes.new("ShaderNodeMix")
        node.data_type = "RGBA"
        node.blend_type = blend
        self.set(node.inputs[0], fac)
        self.set(node.inputs[6], a)
        self.set(node.inputs[7], b)
        return node.outputs[2]

    def smooth(self, x, a, b):
        node = self.nt.nodes.new("ShaderNodeMapRange")
        node.interpolation_type = "SMOOTHSTEP"
        self.set(node.inputs[0], x)
        node.inputs[1].default_value = a
        node.inputs[2].default_value = b
        return node.outputs[0]

    def attr(self, name):
        node = self.nt.nodes.new("ShaderNodeAttribute")
        node.attribute_name = name
        return node.outputs["Fac"]

    def shadow_pass(self, shader, amount, tint):
        """let some light through for shadow rays: a thin petal's shadow is coloured and partial"""
        if amount <= 0:
            return shader
        lp = self.nt.nodes.new("ShaderNodeLightPath")
        tr = self.n("ShaderNodeBsdfTransparent", Color=tint)
        fac = self.math("MULTIPLY", lp.outputs["Is Shadow Ray"], amount)
        mx = self.n("ShaderNodeMixShader", Fac=fac)
        self.nt.links.new(shader, mx.inputs[1])
        self.nt.links.new(tr.outputs[0], mx.inputs[2])
        return mx.outputs[0]


def thin_mix(nb, base, trans, mix):
    d = nb.n("ShaderNodeBsdfDiffuse", Color=base)
    t = nb.n("ShaderNodeBsdfTranslucent", Color=trans)
    m = nb.n("ShaderNodeMixShader", Fac=mix)
    nb.nt.links.new(d.outputs[0], m.inputs[1])
    nb.nt.links.new(t.outputs[0], m.inputs[2])
    return m.outputs[0]


def mat_petal(name="petal", palette=None):
    """the study's petal; colours from PETAL, or PETAL overridden by a PALETTES entry"""
    P = dict(PETAL)
    if palette:
        P.update(palette)
    m, nt, out = new_mat(name)
    nb = NB(nt)
    uv = nb.n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    sep = nb.n("ShaderNodeSeparateXYZ", Vector=uv.outputs[0])
    t, v = sep.outputs[0], sep.outputs[1]
    oi = nb.n("ShaderNodeObjectInfo")
    variant = nb.math("ADD", nb.attr("var"), nb.math("MULTIPLY", nb.math("SUBTRACT", oi.outputs["Random"], 0.5), P["var_jitter"]))
    variant = nb.math("MINIMUM", nb.math("MAXIMUM", variant, 0.0), 1.0)
    thick = nb.attr("thk")
    rimboost = nb.attr("rmb")
    across = nb.math("ABSOLUTE", nb.math("SUBTRACT", nb.math("MULTIPLY", v, 2.0), 1.0))
    coralness = nb.math("SUBTRACT", 1.0, nb.math("MULTIPLY", variant, P["crimson_pale"]))
    tipf = nb.math("MULTIPLY", nb.smooth(t, P["tip_from"], 1.0), P["tip_amt"])
    tipf = nb.math("MULTIPLY", tipf, coralness)
    rimf = nb.math("MULTIPLY", nb.smooth(across, 1.0 - P["rim_w"], 1.0), P["rim_amt"])
    rimf = nb.math("MULTIPLY", rimf, nb.smooth(t, 0.15, 0.5))
    rimf = nb.math("MINIMUM", nb.math("MULTIPLY", rimf, nb.math("ADD", 1.0, nb.math("MULTIPLY", rimboost, 1.5))), 1.0)
    rootf = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smooth(t, 0.0, P["root_len"])), P["root_amt"])
    rim_col = nb.mix(nb.smooth(variant, 0.4, 1.0), C(*P["rim"]), C(*P["rim_crimson"]))

    def colour(coral, rose, crimson):
        c = nb.mix(nb.smooth(variant, 0.0, 0.5), C(*coral), C(*rose))
        c = nb.mix(nb.smooth(variant, 0.5, 1.0), c, C(*crimson))
        c = nb.mix(tipf, c, C(*P["tip"]))
        c = nb.mix(rimf, c, rim_col)
        c = nb.mix(rootf, c, C(*P["root"]))
        return c

    trans = colour(P["trans_coral"], P["trans_rose"], P["trans_crimson"])
    thick = nb.math("MULTIPLY", thick, nb.math("SUBTRACT", 1.0, rimf))
    trans = nb.mix(thick, trans, nb.mix(1.0, trans, C(*P["thick_col"]), blend="MULTIPLY"))
    sh = thin_mix(nb, colour(P["base_coral"], P["base_rose"], P["base_crimson"]), trans, P["mix"])
    if P["rim_glow"] > 0:
        gl = nb.math("MULTIPLY", nb.math("MULTIPLY", nb.smooth(across, 1.0 - P["rim_w"] * 0.6, 1.0), rimboost), nb.attr("rimside"))
        gl = nb.math("MULTIPLY", nb.math("MULTIPLY", gl, nb.smooth(t, 0.3, 0.6)), P["rim_glow"])
        em = nb.n("ShaderNodeEmission", Color=C(*P["rim_crimson"]), Strength=gl)
        ad = nb.n("ShaderNodeAddShader")
        nt.links.new(sh, ad.inputs[0])
        nt.links.new(em.outputs[0], ad.inputs[1])
        sh = ad.outputs[0]
    sh = nb.shadow_pass(sh, P["shadow_pass"], C(*P["shadow_tint"]))
    _finish(nt, out, sh)
    return m


def mat_simple(name, base, trans, mix, shadow=0.0, tint=(1, 1, 1)):
    m, nt, out = new_mat(name)
    nb = NB(nt)
    sh = thin_mix(nb, C(*base), C(*trans), mix)
    sh = nb.shadow_pass(sh, shadow, C(*tint))
    nt.links.new(sh, out.inputs["Surface"])
    return m


def air_haze(nt, shader, air=True, haze=True, air_k=1.0):
    """camera rays only: far things fade into the air (AIR), things in the valley looking toward the sun into the
    low glow (HAZE). Emission mixed in, so no volume noise and nothing lit by it."""
    nb = NB(nt)
    if not ((air and AIR["on"]) or (haze and HAZE["on"])):
        return shader
    cam = nb.n("ShaderNodeCameraData")
    dist = cam.outputs["View Distance"]
    geo = nb.n("ShaderNodeNewGeometry")
    lp = nb.n("ShaderNodeLightPath")
    sh = Vector((_S["to_sun"].x, _S["to_sun"].y, 0.0))
    sh = sh.normalized() if sh.length > 1e-6 else Vector((0, 1, 0))
    dt = nb.n("ShaderNodeVectorMath")
    dt.operation = "DOT_PRODUCT"
    nb.set(dt.inputs[0], geo.outputs["Incoming"])
    dt.inputs[1].default_value = (-sh.x, -sh.y, 0.0)          # incoming points back to the camera
    toward = dt.outputs["Value"]
    sunf = nb.smooth(toward, -0.3, 0.9)
    if air and AIR["on"]:
        ln = nb.math("LOGARITHM", nb.math("MAXIMUM", dist, 1.0), math.e)
        fa = nb.smooth(ln, math.log(AIR["near"]), math.log(AIR["far"]))
        fa = nb.math("MULTIPLY", nb.math("MULTIPLY", fa, AIR["max"] * air_k), lp.outputs["Is Camera Ray"])
        em = nb.n("ShaderNodeEmission", Color=nb.mix(sunf, C(*AIR["cool"]), C(*AIR["warm"])), Strength=1.0)
        mx = nb.n("ShaderNodeMixShader", Fac=fa)
        nt.links.new(shader, mx.inputs[1])
        nt.links.new(em.outputs[0], mx.inputs[2])
        shader = mx.outputs[0]
    if haze and HAZE["on"] and HAZE["amt"] > 0:
        fh = nb.math("MULTIPLY", nb.smooth(dist, HAZE["d0"], HAZE["d1"]), nb.math("SUBTRACT", 1.0, nb.smooth(dist, HAZE["d2"], HAZE["d3"])))
        fh = nb.math("MULTIPLY", fh, nb.smooth(toward, HAZE["sun_from"], 0.8))
        # low in the valley only: sightlines that climb a slope (or drop to the ground near by) get less
        elev = nb.math("ABSOLUTE", nb.n("ShaderNodeSeparateXYZ", Vector=geo.outputs["Incoming"]).outputs[2])
        fh = nb.math("MULTIPLY", fh, nb.math("SUBTRACT", 1.0, nb.smooth(elev, HAZE["elev"][0], HAZE["elev"][1])))
        fh = nb.math("MULTIPLY", nb.math("MULTIPLY", fh, HAZE["amt"]), lp.outputs["Is Camera Ray"])
        em = nb.n("ShaderNodeEmission", Color=C(*HAZE["col"]), Strength=1.0)
        mx = nb.n("ShaderNodeMixShader", Fac=fh)
        nt.links.new(shader, mx.inputs[1])
        nt.links.new(em.outputs[0], mx.inputs[2])
        shader = mx.outputs[0]
    return shader


def _finish(nt, out, sh):
    nt.links.new(air_haze(nt, sh, air=False), out.inputs["Surface"])


def mat_stem():
    """a stem: thin, lit through; darker under its own head and in a seeded band or two"""
    m, nt, out = new_mat("bl_stem")
    nb = NB(nt)
    uv = nb.n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    u = nb.n("ShaderNodeSeparateXYZ", Vector=uv.outputs[0]).outputs[0]
    oi = nb.n("ShaderNodeObjectInfo")
    top = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smooth(u, 0.0, STEM["top_len"])), STEM["top_dark"])
    nz = nb.n("ShaderNodeTexNoise", Vector=nb.n("ShaderNodeCombineXYZ", X=u, Y=nb.math("MULTIPLY", oi.outputs["Random"], 17.0)).outputs[0],
              Scale=STEM["band_scale"], Detail=1.0)
    band = nb.math("MULTIPLY", nb.smooth(nz.outputs["Fac"], 0.55, 0.65), STEM["band"])
    dk = nb.math("MAXIMUM", top, band)
    tr = nb.mix(dk, C(*STEM["trans"]), C(*STEM["dark"]))
    base = nb.mix(dk, C(*STEM["base"]), C(*STEM["dark"]))
    sh = thin_mix(nb, base, tr, STEM["mix"])
    sh = nb.shadow_pass(sh, STEM["shadow_pass"], C(*STEM["shadow_tint"]))
    _finish(nt, out, sh)
    return m


def mat_calyx():
    m = mat_simple("bl_calyx", CALYX["base"], CALYX["trans"], CALYX["mix"])
    nt = m.node_tree
    out = [n for n in nt.nodes if n.type == "OUTPUT_MATERIAL"][0]
    _finish(nt, out, out.inputs["Surface"].links[0].from_socket)
    return m


def mat_blade(name="bl_blade"):
    """grass: a thin blade, light through it; the foot (U < foot_len) deep olive, the tip lit"""
    m, nt, out = new_mat(name)
    nb = NB(nt)
    uv = nb.n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    sep = nb.n("ShaderNodeSeparateXYZ", Vector=uv.outputs[0])
    oi = nb.n("ShaderNodeObjectInfo")
    rr = nb.math("FRACT", nb.math("ADD", nb.attr("rnd"), oi.outputs["Random"]))
    tr = nb.mix(rr, C(*BLADE["trans"]), C(*BLADE["trans2"]))
    nz = nb.n("ShaderNodeTexNoise", Vector=oi.outputs["Location"], Scale=BLADE["patch_scale"], Detail=2.0)
    pfr = nb.smooth(nz.outputs["Fac"], BLADE["patch_lo"], BLADE["patch_hi"])
    if BLADE["patch_amt"] > 0:
        pf = nb.math("MULTIPLY", pfr, BLADE["patch_amt"])
        tr = nb.mix(pf, tr, C(*BLADE["patch_col"]))
    foot =nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smooth(sep.outputs[0], 0.0, BLADE["foot_len"])), BLADE["foot_amt"])
    tr = nb.mix(foot, tr, C(*BLADE["foot"]))
    if BLADE["tip_amt"] > 0:
        tr = nb.mix(nb.math("MULTIPLY", nb.smooth(sep.outputs[0], BLADE["tip_from"], 1.0), BLADE["tip_amt"]), tr, C(*BLADE["tip_col"]))
    base = nb.mix(foot, C(*BLADE["base"]), C(*BLADE["base_foot"]))
    sh = thin_mix(nb, base, tr, BLADE["mix"])
    if BLADE.get("ground_amt", 0) > 0:      # the blade's lower part IS the ground's surface
        up = nb.n("ShaderNodeCombineXYZ", X=0.0, Y=0.0, Z=1.0)
        gcol = nb.mix(pfr, C(*BLADE["ground"]), C(*BLADE["ground2"]))
        gd = nb.n("ShaderNodeBsdfDiffuse", Color=gcol, Normal=up.outputs[0])
        if BLADE.get("ground_emit", 0) > 0:
            ge = nb.n("ShaderNodeEmission", Color=gcol, Strength=1.0)
            gm = nb.n("ShaderNodeMixShader", Fac=BLADE["ground_emit"])
            nt.links.new(gd.outputs[0], gm.inputs[1])
            nt.links.new(ge.outputs[0], gm.inputs[2])
            gd = gm
        gf = nb.math("MULTIPLY", nb.math("SUBTRACT", 1.0, nb.smooth(sep.outputs[0], 0.0, BLADE["ground_len"])),
                     BLADE["ground_amt"])
        mx = nb.n("ShaderNodeMixShader", Fac=gf)
        nt.links.new(sh, mx.inputs[1])
        nt.links.new(gd.outputs[0], mx.inputs[2])
        sh = mx.outputs[0]
    if BLADE.get("tip_fade", 0) > 0:        # the tip fades out
        tp = nb.n("ShaderNodeBsdfTransparent")
        mx = nb.n("ShaderNodeMixShader",
                  Fac=nb.math("MULTIPLY", nb.smooth(sep.outputs[0], BLADE["tip_fade_from"], 1.0), BLADE["tip_fade"]))
        nt.links.new(sh, mx.inputs[1])
        nt.links.new(tp.outputs[0], mx.inputs[2])
        sh = mx.outputs[0]
    sh = nb.shadow_pass(sh, BLADE["shadow_pass"], C(*BLADE["shadow_tint"]))
    _finish(nt, out, sh)
    return m


def mat_leaf(name="bl_leaf"):
    """the near dark leaves: obj colour R = how far they let light through (0 dark .. 1 like a blade; >1 sky-lit face)"""
    m, nt, out = new_mat(name)
    nb = NB(nt)
    oi = nb.n("ShaderNodeObjectInfo")
    sepc = nb.n("ShaderNodeSeparateColor", Color=oi.outputs["Color"])
    lit = sepc.outputs[0]
    uv = nb.n("ShaderNodeUVMap")
    uv.uv_map = "UVMap"
    sep = nb.n("ShaderNodeSeparateXYZ", Vector=uv.outputs[0])
    across = nb.math("ABSOLUTE", nb.math("SUBTRACT", nb.math("MULTIPLY", sep.outputs[1], 2.0), 1.0))
    base = nb.mix(nb.math("MINIMUM", lit, 1.0), C(*LEAF["base_dark"]), C(*LEAF["base_lit"]))
    base = nb.mix(nb.math("MAXIMUM", nb.math("SUBTRACT", lit, 1.0), 0.0), base, C(*LEAF["base_sky"]))
    drift = nb.math("MULTIPLY", nb.smooth(across, 0.1, 0.6), nb.math("MULTIPLY", nb.math("MINIMUM", lit, 1.0), 0.3))
    base = nb.mix(drift, base, C(*LEAF["fold_col"]))
    halff = nb.math("MULTIPLY", nb.attr("rimside"), nb.math("MULTIPLY", nb.smooth(across, 0.02, 0.25), LEAF["half_amt"]))
    base = nb.mix(halff, base, C(*LEAF["half_col"]))
    p = nb.n("ShaderNodeBsdfPrincipled")
    nb.set(p.inputs["Base Color"], base)
    p.inputs["Roughness"].default_value = 1.0
    p.inputs["Specular IOR Level"].default_value = 0.0
    edgef = nb.math("MULTIPLY", nb.smooth(across, 1.0 - LEAF["rim_w"], 1.0), LEAF["rim_amt"])
    edgef = nb.math("MULTIPLY", edgef, nb.smooth(sep.outputs[0], 0.05, 0.25))
    edgef = nb.math("MULTIPLY", edgef, nb.attr("rimside"))
    tl = nb.n("ShaderNodeBsdfTranslucent", Color=nb.mix(edgef, C(*LEAF["trans"]), C(*LEAF["rim_col"])))
    mixf = nb.n("ShaderNodeMapRange", Value=nb.math("MINIMUM", lit, 1.0))
    mixf.inputs[3].default_value = LEAF["mix_dark"]
    mixf.inputs[4].default_value = LEAF["mix_lit"]
    mixe = nb.math("ADD", mixf.outputs[0], nb.math("MULTIPLY", edgef, nb.math("SUBTRACT", 1.0, mixf.outputs[0])), clamp=True)
    ms = nb.n("ShaderNodeMixShader", Fac=mixe)
    nt.links.new(p.outputs[0], ms.inputs[1])
    nt.links.new(tl.outputs[0], ms.inputs[2])
    sh = ms.outputs[0]
    if LEAF["rim_glow"] > 0:
        gl = nb.math("MULTIPLY", nb.math("MULTIPLY", nb.smooth(across, 1.0 - LEAF["rim_w"] * 0.5, 1.0), nb.attr("rimside")),
                     nb.math("MULTIPLY", nb.smooth(sep.outputs[0], 0.08, 0.3), LEAF["rim_glow"]))
        em = nb.n("ShaderNodeEmission", Color=C(*LEAF["rim_col"]), Strength=gl)
        ad = nb.n("ShaderNodeAddShader")
        nt.links.new(sh, ad.inputs[0])
        nt.links.new(em.outputs[0], ad.inputs[1])
        sh = ad.outputs[0]
    nt.links.new(sh, out.inputs["Surface"])
    return m


# ================================================================ builders
def flower_into(mb, centre, axis, R, cup, rnd, ground_z, stem_face, stem_r=None, stem_mat=2):
    """a cosmos (the study's build_flower) into mb: petals slot 0, calyx slot 1, the stem (a rounded ribbon
    facing stem_face, down to ground_z) slot stem_mat"""
    F = FLOWER
    X, Y, N = frame_from_axis(axis, rnd.random() * math.tau)
    npet = rnd.randint(F["petals"][0], F["petals"][1])
    W0 = R * rnd.uniform(F["width"][0], F["width"][1])
    order = list(range(npet))
    rnd.shuffle(order)
    nbig = rnd.randint(F["big_n"][0], F["big_n"][1])
    sweep = rnd.uniform(F["sweep"][0], F["sweep"][1]) * rnd.choice((-1, 1))
    P = []
    for i in range(npet):
        rise = cup + rnd.uniform(-F["rise_rnd"], F["rise_rnd"])
        curl = rnd.uniform(F["curl"][0], F["curl"][1])
        if rnd.random() < F["droop_p"]:
            rise -= F["droop"]
            curl = -abs(curl)
        P.append(dict(phi=(i + rnd.uniform(-F["phi_rnd"], F["phi_rnd"])) / npet * math.tau,
                      L=R * (1.0 + rnd.uniform(-F["len_rnd"], F["len_rnd"])),
                      W=W0 * (1.0 + rnd.uniform(-F["width_rnd"], F["width_rnd"])),
                      cup=rise, curl=curl, twist=rnd.uniform(-F["twist_rnd"], F["twist_rnd"]),
                      trough=rnd.uniform(F["trough"][0], F["trough"][1]),
                      notch=rnd.uniform(F["notch"][0], F["notch"][1]), layer=order[i],
                      sweep=sweep * rnd.uniform(0.5, 1.2)))
    for q in P:
        big = q["layer"] >= npet - nbig
        q["L"] *= F["big_scale"] if big else F["small_scale"]
        q["W"] *= F["big_scale"] ** 0.5 if big else F["small_scale"] ** 0.5
    for q in P:
        petal(mb, centre + N * (0.004 * R * q["layer"]), X, Y, N, q["phi"], q["L"], q["W"], q["cup"], q["curl"],
              q["trough"], q["notch"], rnd, 0, twist=q["twist"], sweep=q["sweep"])
    for i in range(7):
        phi = (i + 0.5) / 7 * math.tau
        petal(mb, centre - N * 0.02 * R, X, Y, N, phi, R * 0.18, R * 0.05, cup - 20, -10, 0.0, 0.0, rnd, 1,
              nt=4, ns=2, twist=0.0)
    rec = [centre - N * (0.02 * R + 0.06 * R * k / 4) for k in range(5)]
    tube(mb, rec, [R * (0.05 - 0.015 * k / 4) for k in range(5)], 1, sides=8)
    top = centre - N * 0.10 * R
    hgt = max(top.z - ground_z, 0.05)
    foot = Vector((top.x + rnd.uniform(-0.1, 0.1) * hgt * 0.5, top.y - 0.08 * hgt, ground_z))
    side_ = stem_face.cross(Vector((0, 0, 1)))
    side_ = side_.normalized() if side_.length > 1e-6 else Vector((1, 0, 0))
    bow = side_ * (rnd.uniform(-1.0, 1.0) * GEO["bow"] * hgt)
    pts = bezier(top, top - N * 0.12 * hgt + bow * 0.6, foot + bow + Vector((0, 0, 0.5 * hgt)), foot, 14)
    r0 = stem_r if stem_r else R * GEO["stem_r"]
    rr_ = [2 * r0 * (1.0 + rnd.uniform(0.6, 1.2) * k / 14) * (1.0 + 0.12 * math.sin(k * 0.9 + rnd.random() * 6)) for k in range(15)]
    ribbon(mb, pts, rr_, stem_face, stem_mat, cup=GEO["stem_cup"], nw=4)


def flower_proto(name, head_h, R, face, cup, rnd, mats, variant, coll):
    """a flower in object space for scattering: the stem's foot at the origin (sunk GEO['sink'] below it), the head
    at head_h, its axis leaning `face` degrees from straight up toward +Y (the instances turn +Y to the sun)"""
    a = math.radians(face)
    lean = math.radians(rnd.uniform(-20, 20))
    axis = Vector((math.sin(lean) * math.sin(a), math.cos(lean) * math.sin(a), math.cos(a))).normalized()
    mb = MB()
    centre = Vector((rnd.uniform(-0.03, 0.03), rnd.uniform(-0.03, 0.03) - 0.05 * head_h, head_h))
    flower_into(mb, centre, axis, R, cup, rnd, -GEO["sink"] * 0.5, Vector((0, -1, 0)))
    return mb.build(name, mats, consts={"var": variant}, coll=coll)


def tulip_bud(name, base, axis, H, shade, rnd, mats, coll=None, stem_to=None, stem_face=None):
    """a closed bud from the same thin petals (the study's), with a stem down to stem_to (z) if given"""
    mb = MB()
    X, Y, N = frame_from_axis(axis, rnd.random() * math.tau)
    n = TULIP["petals"]
    for i in range(n):
        phi = i / n * math.tau + rnd.uniform(-0.2, 0.2)
        petal(mb, base + N * (0.01 * H * (i % 2)), X, Y, N, phi, H * rnd.uniform(0.92, 1.05), H * TULIP["width"],
              TULIP["rise"] + rnd.uniform(-5, 5), TULIP["curl"], TULIP["trough"], 0.0, rnd, 0, nt=10, ns=6,
              tip_round=TULIP["tip_round"], twist=rnd.uniform(-8, 8))
    for i in range(3):
        phi = (i + 0.3) / 3 * math.tau
        petal(mb, base - N * 0.01 * H, X, Y, N, phi, H * 0.28, H * 0.12, 30, -20, 0.0, 0.0, rnd, 1, nt=4, ns=2,
              twist=0.0)
    if stem_to is not None:
        top = base + axis * (0.02 * H)
        foot = Vector((top.x + 0.05, top.y - 0.05, stem_to))
        hh = max(top.z - stem_to, 0.05)
        pts = bezier(top, top - axis * 0.3 * hh, foot + Vector((0, 0, 0.4 * hh)), foot, 10)
        ribbon(mb, pts, [2 * H * 0.07 * (1 + 0.5 * k / 10) for k in range(11)], stem_face or Vector((0, -1, 0)), 2,
               cup=GEO["stem_cup"], nw=4)
    return mb.build(name, mats, consts={"var": TULIP["variant"], "thk": TULIP["thick"] * shade, "rmb": TULIP["rim"]},
                    coll=coll)


def leaf(name, ctrl, wmax, light, twist, fold, roll, hint, mat, coll=None, n=28):
    """a near leaf along control points (world), ovate-lanceolate, its lit edge baked on the up side"""
    sp = catmull(ctrl, n)
    ws = []
    for i in range(len(sp)):
        t = i / (len(sp) - 1)
        ws.append(wmax * max(0.015, math.sin(math.pi * min(0.999, (0.04 + 0.96 * t)) ** 0.7) ** 1.2))
    mb = MB()
    ribbon(mb, sp, ws, hint, 0, cup=0.0, twist_deg=twist, nw=8, fold=fold, roll=roll, rimside=True)
    return mb.build(name, [mat], colour=(light, 0, 0, 1), coll=coll)


def tuft_proto(name, rnd, blades, h, spread, width, mat, coll):
    """grass: `blades` thin blades from a small foot (sunk below z=0), arching out; U along each blade"""
    mb = MB()
    sink = GEO["sink"] * 0.25
    for b in range(blades):
        ang = rnd.uniform(0, math.tau)
        d = Vector((math.cos(ang), math.sin(ang), 0.0))
        L = h * rnd.uniform(0.6, 1.15)
        lean = spread * rnd.uniform(0.3, 1.0)
        bend = rnd.uniform(0.1, 0.45)
        foot = Vector((rnd.uniform(-0.04, 0.04), rnd.uniform(-0.04, 0.04), -sink))
        pts = []
        for k in range(8):
            t = k / 7
            out_ = L * (lean * t + bend * t * t)
            up_ = (L + sink) * (t - 0.3 * bend * t * t)
            pts.append(foot + d * out_ + Vector((0, 0, up_)))
        w = width * rnd.uniform(0.7, 1.3)
        ws = [w * (0.55 + 0.45 * math.sin(math.pi * min(1.0, 0.25 + 0.75 * k / 7))) * (1.0 - 0.95 * (k / 7) ** 2.5)
              for k in range(8)]
        hint = Vector((math.cos(ang + 1.57), math.sin(ang + 1.57), 0.2)).normalized()
        hint = (hint + d * 0.6).normalized()
        ribbon(mb, pts, ws, hint, 0, cup=0.25, twist_deg=rnd.uniform(-40, 40), nw=2, extra={"rnd": rnd.random()})
    return mb.build(name, [mat], coll=coll)
