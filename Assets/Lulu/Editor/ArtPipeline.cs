using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// Eva → engine handoff (plan 04): FBX at 1 unit = 1 m, named category_name_vN, dropped in Assets/Art/Incoming.
    /// Import settings are applied by name, and the newest version of each character is put in the slots
    /// (Resources/ArtSlots.asset) automatically, so the game picks it up without anyone touching a scene.
    /// </summary>
    public class ArtPipeline : AssetPostprocessor
    {
        const string Incoming = "Assets/Art/Incoming";
        const string SlotsPath = "Assets/Lulu/Resources/ArtSlots.asset";
        const string ControllerPath = "Assets/Lulu/Animation/Lulu.controller";

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Incoming)) return;
            var mi = (ModelImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            mi.globalScale = 1f;
            mi.useFileScale = true;
            mi.importCameras = false;
            mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
            if (n.StartsWith("char_lulu") || n.StartsWith("char_xiaohe")) mi.animationType = ModelImporterAnimationType.Human;
            else if (n.StartsWith("char_")) mi.animationType = ModelImporterAnimationType.Generic;
            else { mi.animationType = ModelImporterAnimationType.None; mi.addCollider = n.StartsWith("env_"); }
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Any(p => p.StartsWith(Incoming))) RefreshSlots();
        }

        [MenuItem("Lulu/Art/Refresh Slots")]
        public static void RefreshSlots()
        {
            var slots = AssetDatabase.LoadAssetAtPath<ArtSlots>(SlotsPath);
            if (slots == null)
            {
                slots = ScriptableObject.CreateInstance<ArtSlots>();
                AssetDatabase.CreateAsset(slots, SlotsPath);
            }
            slots.lulu = Newest("char_lulu");
            slots.dog = Newest("char_dog");
            slots.robot = Newest("char_robot");
            slots.xiaohe = Newest("char_xiaohe");
            slots.luluAnimator = Controller();
            EditorUtility.SetDirty(slots);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Lulu] art slots: lulu={Name(slots.lulu)} dog={Name(slots.dog)} robot={Name(slots.robot)} xiaohe={Name(slots.xiaohe)}");
        }

        static string Name(Object o) => o != null ? o.name : "greybox";

        /// <summary>The highest _vN of a category (FBX, prefab or .blend).</summary>
        static GameObject Newest(string prefix)
        {
            if (!AssetDatabase.IsValidFolder(Incoming)) return null;
            var rx = new Regex(@"^" + prefix + @"(_[a-z0-9]+)*?_v(\d+)$", RegexOptions.IgnoreCase);
            GameObject best = null; int bestV = -1;
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { Incoming }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = rx.Match(Path.GetFileNameWithoutExtension(path));
                if (!m.Success) continue;
                int v = int.Parse(m.Groups[2].Value);
                if (v > bestV) { bestV = v; best = AssetDatabase.LoadAssetAtPath<GameObject>(path); }
            }
            return best;
        }

        /// <summary>
        /// A minimal controller for Lulu with the IK pass on (his hands follow the story's hand targets) and the
        /// parameters the body sets: Speed, Crouch, Sit. Its states are empty; drop clips in when they exist.
        /// </summary>
        static RuntimeAnimatorController Controller()
        {
            var c = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            if (c != null) return c;
            GB.Dir("Assets/Lulu/Animation");
            c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("Crouch", AnimatorControllerParameterType.Float);
            c.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            var layers = c.layers;
            layers[0].iKPass = true;
            c.layers = layers;
            var sm = c.layers[0].stateMachine;
            var idle = sm.AddState("Idle");
            sm.AddState("Walk");
            sm.AddState("Crouch");
            sm.AddState("Sit");
            sm.defaultState = idle;
            return c;
        }
    }
}
