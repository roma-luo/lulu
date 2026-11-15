"""One-off: which nodes the compositor of this Blender has, and the inputs of the ones a brush-edge pass could use.

    bash Tools/cli/blender.sh --background --python Tools/diag/list_compositor_nodes.py

Prints every node type that can be added to a CompositorNodeTree, then the inputs/outputs (with defaults) of the
distort, texture, filter and mix nodes.
"""
import bpy

g = bpy.data.node_groups.new("probe", "CompositorNodeTree")
ok = []
for name in sorted(dir(bpy.types)):
    t = getattr(bpy.types, name)
    try:
        if not issubclass(t, bpy.types.Node):
            continue
    except TypeError:
        continue
    if not (name.startswith("Compositor") or name.startswith("ShaderNode") or name.startswith("FunctionNode")
            or name.startswith("Node")):
        continue
    try:
        n = g.nodes.new(name)
    except Exception:
        continue
    ok.append(name)
    g.nodes.remove(n)
print("[probe] compositor can add", len(ok), "node types:")
print("[probe] " + " ".join(ok))

want = ["Displace", "MapUV", "Filter", "Kuwahara", "Noise", "Voronoi", "Wave", "Gradient", "Texture", "Coord",
        "Image", "Blur", "Dilate", "Translate", "Transform", "Mix", "Vector", "Math", "Separate", "Combine",
        "Relative", "Lens", "Bilateral", "Edge", "Defocus", "Normal", "Brick", "Magic", "Directional", "Pixelate"]
for name in ok:
    if not any(w in name for w in want):
        continue
    n = g.nodes.new(name)
    ins = []
    for s in n.inputs:
        dv = getattr(s, "default_value", None)
        try:
            dv = tuple(round(v, 3) for v in dv)
        except TypeError:
            if isinstance(dv, float):
                dv = round(dv, 3)
        ins.append(f"{s.name}<{s.type}>={dv}")
    outs = [f"{s.name}<{s.type}>" for s in n.outputs]
    props = [p.identifier for p in n.bl_rna.properties if not p.is_readonly and p.identifier not in
             ("name", "label", "location", "width", "height", "hide", "mute", "select", "show_options",
              "show_preview", "show_texture", "use_custom_color", "color", "parent", "width_hidden", "location_absolute",
              "warning_propagation", "color_tag")]
    print(f"[probe] {name}: IN {ins} | OUT {outs} | PROPS {props}")
    g.nodes.remove(n)
