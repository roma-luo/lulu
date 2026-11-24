using System.Linq;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// Import settings for Assets/Art/Boat/Lulu_Boat.fbx (Lulu in the leaf boat, 2026-11-23):
    ///   · Rig = Generic, no Avatar: the three clips are sampled onto her own bones by LuluBoatPose, exactly as they
    ///     were made and checked (no humanoid retargeting: in muscle space Unity moves the arm/leg twist and re-curls
    ///     the fingers, which put her skin into the seat and opened her fists round the oars).
    ///   · clips Lulu_Board (once), Lulu_RowIdle and Lulu_Row (loop); compression off; no materials.
    /// Then the art slots are refreshed, which puts the clips into ArtSlots (luluBoard / luluRowIdle / luluRow).
    /// Menu: Lulu/Art/Set Up Boat Animations (it also runs by itself when the file is imported).
    /// </summary>
    public class LuluBoatImport : AssetPostprocessor
    {
        static bool busy;

        void OnPreprocessModel()
        {
            if (assetPath != ArtPipeline.BoatAnimPath) return;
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
            if (busy || !imported.Concat(moved).Contains(ArtPipeline.BoatAnimPath)) return;
            EditorApplication.delayCall += () => SetUp(false);
        }

        [MenuItem("Lulu/Art/Set Up Boat Animations")]
        public static void SetUpMenu() => SetUp(true);

        public static void SetUp(bool force)
        {
            if (busy) return;
            var mi = AssetImporter.GetAtPath(ArtPipeline.BoatAnimPath) as ModelImporter;
            if (mi == null) { if (force) Debug.LogError("[Lulu] no model at " + ArtPipeline.BoatAnimPath); return; }
            busy = true;
            try
            {
                var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
                bool changed = mi.clipAnimations.Length == 0 && clips.Length > 0;
                foreach (var c in clips)
                {
                    string shortName = c.name.Split('|').Last();
                    if (c.name != shortName) { c.name = shortName; changed = true; }
                    bool loop = shortName != "Lulu_Board";
                    if (c.loopTime != loop || c.loopPose) { c.loopTime = loop; c.loopPose = false; changed = true; }
                }
                if (changed) { mi.clipAnimations = clips; mi.SaveAndReimport(); }
                var got = AssetDatabase.LoadAllAssetsAtPath(ArtPipeline.BoatAnimPath).OfType<AnimationClip>().Where(x => !x.name.StartsWith("__preview"))
                    .Select(x => $"{x.name}({x.length:0.###}s, loop={x.isLooping}, human={x.humanMotion})");
                Debug.Log($"[Lulu] boat animations (Generic, sampled by LuluBoatPose): [{string.Join(", ", got)}]");
            }
            finally { busy = false; }
            ArtPipeline.RefreshSlots();     // puts the clips into the art slots
        }
    }
}
