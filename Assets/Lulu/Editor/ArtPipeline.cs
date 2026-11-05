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

        static bool refreshing;

        public override uint GetVersion() => 3;   // bump when the import rules change, so models reimport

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
            if (n.StartsWith("char_")) mi.isReadable = true;   // CharacterModel.Fit measures the mesh
            if (n.StartsWith("char_lulu") || n.StartsWith("char_xiaohe")) mi.animationType = ModelImporterAnimationType.Human;
            else if (n.StartsWith("char_")) mi.animationType = ModelImporterAnimationType.Generic;
            else { mi.animationType = ModelImporterAnimationType.None; mi.addCollider = n.StartsWith("env_"); }
        }

        /// <summary>Texture types by file name: normal maps as normal maps, data maps without colour conversion.</summary>
        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Incoming)) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (n.Contains("normal")) ti.textureType = TextureImporterType.NormalMap;
            else if (n.Contains("metallic") || n.Contains("roughness")) ti.sRGBTexture = false;
        }

        /// <summary>
        /// URP Lit reads smoothness from the metallic map's alpha, and Tripo's maps are separate with a solid alpha,
        /// which makes every painted patch a mirror. Until the maps are packed for URP: plain values, no metallic map.
        /// </summary>
        void OnPostprocessMaterial(Material m)
        {
            if (!assetPath.StartsWith(Incoming) || !m.HasProperty("_MetallicGlossMap")) return;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            bool dog = n.StartsWith("char_dog");
            m.SetTexture("_MetallicGlossMap", null);
            m.DisableKeyword("_METALLICSPECGLOSSMAP");
            m.SetFloat("_Metallic", dog ? 0.25f : 0f);
            m.SetFloat("_Smoothness", dog ? 0.45f : 0.2f);
        }

        static void OnPostprocessAllAssets(string[] imported, string[] deleted, string[] moved, string[] movedFrom)
        {
            if (imported.Concat(deleted).Concat(moved).Any(p => p.StartsWith(Incoming))) RefreshSlots();
        }

        [MenuItem("Lulu/Art/Refresh Slots")]
        public static void RefreshSlots()
        {
            if (refreshing) return;
            refreshing = true;
            try { Refresh(); } finally { refreshing = false; }
        }

        static void Refresh()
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
            slots.luluAnimator = Controller(slots.lulu);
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
        /// A controller for Lulu with the IK pass on (his hands follow the story's hand targets) and the parameters
        /// the body sets. The walk is the first clip in his FBX; stand, crouch and sit are poses made here from his
        /// bind pose (a humanoid in an empty state collapses to the ground) until Eva's clips replace them.
        /// </summary>
        static RuntimeAnimatorController Controller(GameObject lulu)
        {
            GB.Dir("Assets/Lulu/Animation");
            string path = lulu != null ? AssetDatabase.GetAssetPath(lulu) : null;
            if (path != null) LoopFirstClip(path);
            AssetDatabase.DeleteAsset(ControllerPath);
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerPath);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("WalkRate", AnimatorControllerParameterType.Float);
            c.AddParameter("Crouch", AnimatorControllerParameterType.Float);
            c.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            var layers = c.layers;
            layers[0].iKPass = true;
            c.layers = layers;
            var sm = c.layers[0].stateMachine;

            AnimationClip idleClip = null, crouchClip = null, sitClip = null, walkClip = null;
            if (path != null)
            {
                walkClip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().FirstOrDefault(x => !x.name.StartsWith("__preview"));
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                if (avatar != null && avatar.isValid && avatar.isHuman)
                {
                    idleClip = Pose(lulu, avatar, "lulu_idle", (m, set) => { }, 1f, true);
                    crouchClip = Pose(lulu, avatar, "lulu_crouch", (m, set) =>
                    {
                        set("Left Upper Leg Front-Back", -0.6f); set("Right Upper Leg Front-Back", -0.6f);   // negative is forward
                        set("Left Lower Leg Stretch", 0.2f); set("Right Lower Leg Stretch", 0.2f);
                        set("Spine Front-Back", 0.45f); set("Chest Front-Back", 0.25f);
                        set("Head Nod Down-Up", -0.2f);
                    }, 0.72f, false);
                    sitClip = Pose(lulu, avatar, "lulu_sit", (m, set) =>
                    {
                        set("Left Upper Leg Front-Back", -1f); set("Right Upper Leg Front-Back", -1f);   // negative is forward
                        set("Left Lower Leg Stretch", 0.75f); set("Right Lower Leg Stretch", 0.75f);
                        set("Left Upper Leg In-Out", 0.2f); set("Right Upper Leg In-Out", 0.2f);
                        set("Spine Front-Back", 0.15f);
                    }, 0.45f, false);
                }
            }

            // stand <-> crouch by the Crouch parameter, walk by speed, sit whenever the story says so
            var stand = c.CreateBlendTreeInController("Stand", out BlendTree tree, 0);
            tree.blendType = BlendTreeType.Simple1D;
            tree.blendParameter = "Crouch";
            tree.useAutomaticThresholds = false;
            if (idleClip != null) { tree.AddChild(idleClip, 0f); tree.AddChild(crouchClip, 1f); }
            var walk = sm.AddState("Walk");
            walk.motion = walkClip;
            walk.speedParameterActive = true;
            walk.speedParameter = "WalkRate";
            var sit = sm.AddState("Sit");
            sit.motion = sitClip;
            sm.defaultState = stand;

            var toWalk = stand.AddTransition(walk); toWalk.hasExitTime = false; toWalk.duration = 0.15f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            var toStand = walk.AddTransition(stand); toStand.hasExitTime = false; toStand.duration = 0.2f;
            toStand.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            var toSit = sm.AddAnyStateTransition(sit); toSit.hasExitTime = false; toSit.duration = 0.35f; toSit.canTransitionToSelf = false;
            toSit.AddCondition(AnimatorConditionMode.If, 0f, "Sit");
            var fromSit = sit.AddTransition(stand); fromSit.hasExitTime = false; fromSit.duration = 0.35f;
            fromSit.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sit");
            AssetDatabase.SaveAssets();
            return c;
        }

        /// <summary>A humanoid clip of the model's bind pose with some muscles changed and the body at a fraction of its height.</summary>
        static AnimationClip Pose(GameObject model, Avatar avatar, string name, System.Action<float[], System.Action<string, float>> edit, float heightScale, bool breathe)
        {
            var inst = Object.Instantiate(model);
            var hp = new HumanPose();
            using (var handler = new HumanPoseHandler(avatar, inst.transform)) handler.GetHumanPose(ref hp);
            Object.DestroyImmediate(inst);
            var muscles = hp.muscles;
            edit(muscles, (muscle, v) =>
            {
                int i = System.Array.IndexOf(HumanTrait.MuscleName, muscle);
                if (i >= 0) muscles[i] = v; else Debug.LogError("[Lulu] no muscle " + muscle);
            });

            var clip = new AnimationClip { name = name };
            void Key(string prop, float v) => clip.SetCurve("", typeof(Animator), prop, AnimationCurve.Constant(0f, 3f, v));
            Key("RootT.x", hp.bodyPosition.x); Key("RootT.y", hp.bodyPosition.y * heightScale); Key("RootT.z", hp.bodyPosition.z);
            Key("RootQ.x", hp.bodyRotation.x); Key("RootQ.y", hp.bodyRotation.y); Key("RootQ.z", hp.bodyRotation.z); Key("RootQ.w", hp.bodyRotation.w);
            for (int i = 0; i < muscles.Length; i++)
            {
                string muscle = HumanTrait.MuscleName[i];
                string prop = Regex.Replace(muscle, @"^(Left|Right) (Thumb|Index|Middle|Ring|Little) (\d )?", m => m.Groups[1].Value + "Hand." + m.Groups[2].Value + "." + m.Groups[3].Value.Replace(" ", ""));
                if (prop != muscle) prop = Regex.Replace(prop, @"\.(\d)(?=[A-Za-z ])", ".$1 ").Replace("  ", " ");
                if (breathe && muscle == "Chest Front-Back")
                    clip.SetCurve("", typeof(Animator), prop, new AnimationCurve(new Keyframe(0f, muscles[i]), new Keyframe(1.5f, muscles[i] + 0.03f), new Keyframe(3f, muscles[i])));
                else Key(prop, muscles[i]);
            }
            var st = AnimationUtility.GetAnimationClipSettings(clip);
            st.loopTime = true;
            st.loopBlendOrientation = st.loopBlendPositionY = st.loopBlendPositionXZ = true;
            st.keepOriginalOrientation = st.keepOriginalPositionY = st.keepOriginalPositionXZ = true;
            AnimationUtility.SetAnimationClipSettings(clip, st);
            AssetDatabase.CreateAsset(clip, $"Assets/Lulu/Animation/{name}.anim");
            return clip;
        }

        /// <summary>The first clip in the file plays as the walk, looping and in place.</summary>
        static void LoopFirstClip(string path)
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null) return;
            var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            if (clips.Length == 0 || clips[0].loopTime) return;
            clips[0].loopTime = true;
            clips[0].lockRootRotation = true;
            clips[0].lockRootHeightY = true;
            clips[0].lockRootPositionXZ = true;
            mi.clipAnimations = clips;
            mi.SaveAndReimport();
        }
    }
}
