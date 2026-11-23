"""Shared helpers for Lulu's model scripts (CLAUDE.md §5: the script is the source, the FBX is the product).

Every model script does:

    import sys, pathlib
    sys.path.insert(0, str(pathlib.Path(__file__).resolve().parents[1]))
    import lulu_bl as lb

    args = lb.args()            # --out <fbx path>
    lb.reset()
    ... build objects with bpy / bmesh, colour them with lb.paint() ...
    lb.export(args.out)

Conventions every asset follows, so one can replace another in place:
  * 1 Blender unit = 1 metre (Lulu is 1.1 m).
  * The pivot is at the bottom centre (characters: between the feet), at the world origin.
  * The front faces Unity's +Z, which is Blender's -Y: build the model looking along -Y.
  * Colour is vertex colour (the "Col" attribute), from the palette in Docs/art/STYLE.md §4. No textures unless a
    script says so. Unity's toon shader multiplies vertex colour into the base colour.
  * Low to mid polygon counts, big planes, edges slightly bevelled, no realistic detail.
"""
import argparse
import math
import pathlib
import sys

import bmesh
import bpy
from mathutils import Vector

# ---------------------------------------------------------------------------- palette (STYLE.md §4, linear-ish sRGB)

PALETTE = {
    # chapter 1
    "dust": (0.62, 0.55, 0.47), "dust_dark": (0.48, 0.42, 0.38), "dry_grass": (0.66, 0.58, 0.42),
    "young_green": (0.66, 0.78, 0.36),
    # chapter 2
    "warm_white": (0.95, 0.93, 0.88), "vine": (0.36, 0.56, 0.32), "wood": (0.55, 0.40, 0.28),
    "paper": (0.96, 0.94, 0.86),
    # chapter 3
    # Second pass, after Roma's lotus_river.blend (Docs/art/LOOK_STUDY.md): the greens are purer and reach further
    # apart (a yellow-green light, a deep teal dark), the flower is a warm peach, not a pale cream. The first
    # pass's greens were all greyed towards each other and the picture had no value range.
    "lotus_light": (0.68, 0.82, 0.24), "lotus_mid": (0.34, 0.62, 0.20), "lotus_dark": (0.10, 0.40, 0.24),
    "lotus_cream": (1.00, 0.90, 0.72), "lotus_blush": (0.98, 0.66, 0.52), "stem": (0.24, 0.50, 0.20),
    "cattail": (0.45, 0.30, 0.20), "boat_wood": (0.78, 0.44, 0.20),     # a warm orange-brown, as in Roma's lotus_river.blend, where the boat is the warmest thing in the frame (was a greyed brown: DECISIONS_LOG 19, 34) "sphere_violet": (0.50, 0.48, 0.95),
    # chapter 4 / 5
    "white": (0.96, 0.96, 0.95), "white_shade": (0.84, 0.86, 0.92), "robot_white": (0.97, 0.97, 0.97),
    # characters
    "lulu_hair": (0.58, 0.28, 0.16), "lulu_coat": (0.72, 0.56, 0.30), "lulu_metal": (0.62, 0.55, 0.47),
    "lulu_bag": (0.50, 0.30, 0.20), "dog_wood": (0.80, 0.68, 0.50), "dog_metal": (0.58, 0.55, 0.52),
    # the reserved colour: only the orange fireflies, Xiaohe's memories, the dog's eyes once awake
    "orange": (1.00, 0.55, 0.15),
}


def _lin(v):
    """sRGB display value -> linear."""
    return v / 12.92 if v <= 0.04045 else ((v + 0.055) / 1.055) ** 2.4


def col(name_or_rgb, a=1.0):
    """A colour ready to paint with.

    The palette is written the way colours are picked on screen (sRGB), the same as Unity's colour fields.
    Blender's colour attributes hold linear values, so they are converted here; export() writes them back out as
    sRGB, and Unity's toon shader converts vertex colour to linear the same way it does a material colour. The
    result: a palette entry looks the same in the preview render, in Unity on a model, and in Unity on a material.
    """
    c = PALETTE[name_or_rgb] if isinstance(name_or_rgb, str) else name_or_rgb
    return (_lin(c[0]), _lin(c[1]), _lin(c[2]), a)


def col_bmesh(name_or_rgb, a=1.0):
    """A colour for a bmesh loop colour layer (bm.loops.layers.color), which holds the byte values as they are:
    the palette's own sRGB numbers, not linear ones. Use col() with mesh.color_attributes, this with bmesh layers.
    (Found by looking: linear values put into a bmesh layer came out darker and more saturated in the preview.)"""
    c = PALETTE[name_or_rgb] if isinstance(name_or_rgb, str) else name_or_rgb
    return (c[0], c[1], c[2], a)


# ---------------------------------------------------------------------------- scene


def args(extra=None):
    """Arguments after `--` on Blender's command line. Every model script takes --out."""
    ap = argparse.ArgumentParser()
    ap.add_argument("--out", required=True, help="FBX path to write")
    if extra:
        extra(ap)
    argv = sys.argv[sys.argv.index("--") + 1:] if "--" in sys.argv else []
    return ap.parse_args(argv)


def reset():
    """An empty scene in metres."""
    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.context.scene.unit_settings.system = "METRIC"
    bpy.context.scene.unit_settings.scale_length = 1.0


def new_object(name, bm):
    """Turns a bmesh into an object in the scene (and frees the bmesh)."""
    me = bpy.data.meshes.new(name)
    bm.normal_update()
    bm.to_mesh(me)
    bm.free()
    ob = bpy.data.objects.new(name, me)
    bpy.context.scene.collection.objects.link(ob)
    return ob


def paint(ob, colour, where=None):
    """Sets the vertex colour of every face corner (or of those whose vertex passes `where(co)`)."""
    me = ob.data
    attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    c = col(colour)
    for loop in me.loops:
        if where is None or where(me.vertices[loop.vertex_index].co):
            attr.data[loop.index].color = c
    me.color_attributes.active_color = attr
    me.color_attributes.render_color_index = list(me.color_attributes).index(attr)


def paint_gradient(ob, bottom, top, axis=2):
    """Vertex colour blended from `bottom` to `top` along an axis of the object's bounds (default: height)."""
    me = ob.data
    attr = me.color_attributes.get("Col") or me.color_attributes.new("Col", "BYTE_COLOR", "CORNER")
    lo = min(v.co[axis] for v in me.vertices)
    hi = max(v.co[axis] for v in me.vertices)
    a, b = col(bottom), col(top)
    for loop in me.loops:
        t = (me.vertices[loop.vertex_index].co[axis] - lo) / max(1e-6, hi - lo)
        attr.data[loop.index].color = tuple(a[i] + (b[i] - a[i]) * t for i in range(4))
    me.color_attributes.active_color = attr


def material(name="lulu_vertex_colour"):
    """One material for everything: it shows the vertex colour (so the preview renders match the game)."""
    m = bpy.data.materials.get(name)
    if m:
        return m
    m = bpy.data.materials.new(name)
    m.use_nodes = True
    nt = m.node_tree
    bsdf = next(n for n in nt.nodes if n.type == "BSDF_PRINCIPLED")
    vc = nt.nodes.new("ShaderNodeVertexColor")
    vc.layer_name = "Col"
    nt.links.new(vc.outputs["Color"], bsdf.inputs["Base Color"])
    bsdf.inputs["Roughness"].default_value = 0.9
    return m


def finish(ob, bevel=0.0, smooth=True, bevel_segments=1):
    """Bevels the edges a little, shades smooth with sharp creases kept, and gives it the shared material."""
    bpy.context.view_layer.objects.active = ob
    ob.select_set(True)
    if bevel > 0:
        mod = ob.modifiers.new("bevel", "BEVEL")
        mod.width = bevel
        mod.segments = bevel_segments
        mod.limit_method = "ANGLE"
        mod.angle_limit = math.radians(40)
        bpy.ops.object.modifier_apply(modifier=mod.name)
    if smooth:
        for p in ob.data.polygons:
            p.use_smooth = True
    if not ob.data.materials:
        ob.data.materials.append(material())
    ob.select_set(False)
    return ob


def join(objects, name):
    """Joins objects into one mesh named `name`."""
    bpy.ops.object.select_all(action="DESELECT")
    for o in objects:
        o.select_set(True)
    bpy.context.view_layer.objects.active = objects[0]
    bpy.ops.object.join()
    ob = bpy.context.view_layer.objects.active
    ob.name = name
    ob.data.name = name
    return ob


def ground(ob):
    """Moves the mesh so its lowest point is at z = 0 and it is centred on the origin in x and y (the pivot rule)."""
    me = ob.data
    lo = min(v.co.z for v in me.vertices)
    cx = (min(v.co.x for v in me.vertices) + max(v.co.x for v in me.vertices)) * 0.5
    cy = (min(v.co.y for v in me.vertices) + max(v.co.y for v in me.vertices)) * 0.5
    for v in me.vertices:
        v.co -= Vector((cx, cy, lo))
    return ob


def size(ob):
    """Bounding size (x, y, z) in metres, for the log."""
    xs = [v.co.x for v in ob.data.vertices]
    ys = [v.co.y for v in ob.data.vertices]
    zs = [v.co.z for v in ob.data.vertices]
    return (max(xs) - min(xs), max(ys) - min(ys), max(zs) - min(zs))


def export(path, objects=None):
    """Writes the FBX the way Unity wants it: metres, Y up, the model's front (-Y here) on Unity's +Z."""
    out = pathlib.Path(path)
    out.parent.mkdir(parents=True, exist_ok=True)
    bpy.ops.object.select_all(action="DESELECT")
    obs = objects or [o for o in bpy.context.scene.objects if o.type in {"MESH", "ARMATURE", "EMPTY"}]
    for o in obs:
        o.select_set(True)
    tris = sum(len(p.vertices) - 2 for o in obs if o.type == "MESH" for p in o.data.polygons)
    bpy.ops.export_scene.fbx(
        filepath=str(out), use_selection=True, apply_unit_scale=True, apply_scale_options="FBX_SCALE_UNITS",
        axis_forward="-Z", axis_up="Y", bake_space_transform=True, mesh_smooth_type="FACE",
        colors_type="SRGB", add_leaf_bones=False, bake_anim=any(o.type == "ARMATURE" for o in obs),
        object_types={"MESH", "ARMATURE", "EMPTY"},
    )
    for o in obs:
        if o.type == "MESH":
            sx, sy, sz = size(o)
            print(f"[lulu_bl] {o.name}: {sx:.2f} x {sy:.2f} x {sz:.2f} m")
    print(f"[lulu_bl] wrote {out} ({tris} triangles)")
