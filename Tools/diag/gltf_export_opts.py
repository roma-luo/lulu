"""One-off: the glTF exporter's options about colours and attributes in this Blender."""
import bpy

for p in bpy.ops.export_scene.gltf.get_rna_type().properties:
    if any(k in p.identifier for k in ("color", "attribute", "vertex")):
        items = [i.identifier for i in p.enum_items] if p.type == "ENUM" else ""
        print("[opt]", p.identifier, p.type, getattr(p, "default", ""), items, "|", p.description[:120])
