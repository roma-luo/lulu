"""Re-exports a rigged FBX through Blender's own FBX exporter, keeping every action as its own take.

    bash Tools/cli/blender.sh --python Tools/blender/reexport_fbx.py -- --fbx <in.fbx> --out <out.fbx>

Why: the robot Lulu from its maker (Lulu_Locomotion_Game_v2.fbx, FBX 7.2 written by FBX SDK 2020.3.9) has two
animation stacks that Blender reads but Unity 6000.0.23 lists none of (importedTakeInfos empty, 2026-11-20).
Blender's exporter writes takes Unity reads. Nothing is simplified: every frame is keyed, no curve reduction.
Actions are renamed to the part starting with "Lulu_" (Blender imports them as "Armature|Lulu_Walk|BaseLayer"),
so the takes come out as "Armature|Lulu_Walk"; ArtPipeline names the Unity clips "Lulu_Walk", "Lulu_Run".
Check the result with Tools/blender/compare_rigs.py before using it.
"""
import argparse
import os
import sys

import bpy


def main():
    ap = argparse.ArgumentParser()
    ap.add_argument("--fbx", required=True)
    ap.add_argument("--out", required=True)
    ap.add_argument("--color-only", action="store_true", help="keep only the colour map on every material")
    ap.add_argument("--texture-dir", default="", help="with --color-only: write the colour map here as <out name>_color.png "
                                                      "and reference it by file name instead of embedding it")
    a = ap.parse_args(sys.argv[sys.argv.index("--") + 1:])
    os.makedirs(os.path.dirname(os.path.abspath(a.out)), exist_ok=True)

    bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=a.fbx, use_anim=True, ignore_leaf_bones=False, automatic_bone_orientation=False)
    scene = bpy.context.scene
    for act in bpy.data.actions:
        parts = [p for p in act.name.split("|") if p.startswith("Lulu_")]
        if parts:
            act.name = parts[0]
        print("[reexport] action", act.name, tuple(act.frame_range))
    if a.color_only:
        # Only the colour map goes on: the game paints characters with Lulu/Toon from the colour map alone (no PBR,
        # CLAUDE.md), and Unity mistook the other maps (the normal map, under an exported name without "normal",
        # came in as a colour texture; colour into alpha made the material transparent): blotches all over
        for m in bpy.data.materials:
            nt = m.node_tree
            bsdf = next((n for n in nt.nodes if n.type == "BSDF_PRINCIPLED"), None)
            if bsdf is None:
                continue
            base = next((l.from_node for l in nt.links if l.to_node == bsdf and l.to_socket.name == "Base Color"), None)
            for n in list(nt.nodes):
                if n not in (bsdf, base) and n.type != "OUTPUT_MATERIAL":
                    nt.nodes.remove(n)
            bsdf.inputs["Alpha"].default_value = 1.0
            bsdf.inputs["Metallic"].default_value = 0.0
            bsdf.inputs["Roughness"].default_value = 0.8
            if base is not None and base.image:
                # a name of its own: Unity finds textures by file name, and "Color.png" was Eva's boy
                # (Incoming/char_lulu_v02.fbm/Color.png), painted onto the robot's UVs as camouflage (2026-11-20)
                unique = os.path.splitext(os.path.basename(a.out))[0] + "_color"
                base.image.name = unique
                if a.texture_dir:
                    # a real file beside the FBX (Unity 6 did not unpack the embedded one: the robot came in white)
                    os.makedirs(a.texture_dir, exist_ok=True)
                    tex_path = os.path.join(os.path.abspath(a.texture_dir), unique + ".png")
                    base.image.filepath_raw = tex_path
                    base.image.file_format = "PNG"
                    base.image.save(filepath=tex_path)
                    print("[reexport] wrote", tex_path)
                else:
                    base.image.filepath_raw = unique + ".png"
            print("[reexport] colour map only:", m.name, base.image.name if base is not None and base.image else "-")
        for im in list(bpy.data.images):
            if im.users == 0:
                bpy.data.images.remove(im)
    arm = next(o for o in scene.objects if o.type == "ARMATURE")
    # no action left assigned: the exporter then writes every action as a take ("all actions")
    if arm.animation_data:
        arm.animation_data.action = None
    # the first and last frame of the longest action, so the scene range never clips a take
    lo = min(act.frame_range[0] for act in bpy.data.actions)
    hi = max(act.frame_range[1] for act in bpy.data.actions)
    scene.frame_start, scene.frame_end = int(lo), int(hi)

    bpy.ops.export_scene.fbx(
        filepath=a.out,
        use_selection=False,
        object_types={"ARMATURE", "MESH"},
        add_leaf_bones=False,
        primary_bone_axis="Y", secondary_bone_axis="X",
        axis_forward="-Z", axis_up="Y",
        apply_unit_scale=True, apply_scale_options="FBX_SCALE_NONE", global_scale=1.0,
        bake_anim=True,
        bake_anim_use_all_actions=True,
        bake_anim_use_nla_strips=False,
        bake_anim_use_all_bones=True,
        bake_anim_force_startend_keying=True,
        bake_anim_step=1.0,
        bake_anim_simplify_factor=0.0,
        path_mode="STRIP" if a.texture_dir else "COPY", embed_textures=not a.texture_dir,
        mesh_smooth_type="FACE",
    )
    print("[reexport] wrote", a.out)


if __name__ == "__main__":
    main()
