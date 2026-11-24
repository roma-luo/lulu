using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// (Eva 2026-11-23) A Generic copy of the colleague's locomotion FBX, for LuluLocoPose: Lulu_Idle and Lulu_Walk are put
    /// straight onto her bones instead of going through Humanoid (which wrung her arms; see LuluLocoPose). The Humanoid
    /// original (Assets/Art/Locomotion/Lulu_Locomotion_Game_v3.fbx, LuluGlideImport) stays: the Animator still plays
    /// it (its states, its run).
    ///   · Rig = Generic, no Avatar; compression off; clips named without "Armature|", all looping; no materials.
    /// Then the art slots are refreshed (ArtSlots.luluIdleGeneric / luluWalkGeneric).
    /// Menu: Lulu/Art/Set Up Generic Idle and Walk (it also runs by itself when the file is imported).
    /// </summary>
    public class LuluLocoGenericImport : AssetPostprocessor
    {
        public const string Path = "Assets/Art/Locomotion/Generic/Lulu_Locomotion_Generic.fbx";
        static bool busy;

        void OnPreprocessModel()
        {
            if (assetPath != Path) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f; mi.useFileScale = true;
            mi.importCameras = false; mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            mi.animationCompression = ModelImporterAnimationCompression.Off;
            mi.resampleCurves = true;
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (busy || !imported.Concat(moved).Contains(Path)) return;
            EditorApplication.delayCall += () => SetUp(false);
        }

        [MenuItem("Lulu/Art/Set Up Generic Idle and Walk")]
        public static void SetUpMenu() => SetUp(true);

        public static void SetUp(bool force)
        {
            if (busy) return;
            var mi = AssetImporter.GetAtPath(Path) as ModelImporter;
            if (mi == null) { if (force) Debug.LogError("[Lulu] no model at " + Path); return; }
            busy = true;
            try
            {
                var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
                bool changed = mi.clipAnimations.Length == 0 && clips.Length > 0;
                foreach (var c in clips)
                {
                    string shortName = c.name.Split('|').Last();
                    if (c.name != shortName) { c.name = shortName; changed = true; }
                    if (!c.loopTime || c.loopPose) { c.loopTime = true; c.loopPose = false; changed = true; }
                }
                if (changed) { mi.clipAnimations = clips; mi.SaveAndReimport(); }
                var got = AssetDatabase.LoadAllAssetsAtPath(Path).OfType<AnimationClip>().Where(x => !x.name.StartsWith("__preview"))
                    .Select(x => $"{x.name}({x.length:0.###}s, loop={x.isLooping}, human={x.humanMotion})");
                Debug.Log($"[Lulu] generic idle / walk (sampled by LuluLocoPose): [{string.Join(", ", got)}]");
            }
            finally { busy = false; }
            ArtPipeline.RefreshSlots();
        }
    }
}
