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
        /// <summary>Lulu's boat clips (Lulu_Board, Lulu_RowIdle, Lulu_Row): imported by LuluBoatImport, used by LuluBoatPose.</summary>
        public const string BoatAnimPath = "Assets/Art/Boat/Lulu_Boat.fbx";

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
            slots.lulu = Newest("char_lulu", out int luluV);
            slots.dog = Newest("char_dog");
            slots.robot = Newest("char_robot");
            slots.xiaohe = Newest("char_xiaohe");
            // v03 on is the robot Lulu (2026-11-20, Lulu_Locomotion_Game_v2 from its maker): rigid metal parts,
            // in-place walk and run made for the game speeds 1.6 and 3.8 m/s at 1.1 m tall
            slots.luluRigid = slots.lulu != null && luluV >= 3;
            slots.luluWalkSpeed = slots.luluRigid ? 1.6f : 1.2f;
            slots.luluRunSpeed = slots.luluRigid ? 3.8f : 0f;
            slots.luluAnimator = Controller(slots.lulu, slots.luluRigid);
            // the v3 walk / run hover over the ground on char_lulu_v03 (LuluLocoCheck: lowest sole 1.6 cm walking, 2.1 cm running)
            bool v3loco = slots.luluRigid && AssetDatabase.LoadAllAssetsAtPath(LuluGlideImport.LocoPath).OfType<AnimationClip>().Any(x => x.name == "Lulu_Walk");
            slots.luluWalkDrop = v3loco ? 0.016f : 0f; slots.luluRunDrop = v3loco ? 0.021f : 0f;
            slots.luluGlide = AssetDatabase.LoadAssetAtPath<GameObject>(LuluGlideImport.GlidePath);
            // Lulu in the leaf boat (2026-11-23): three Generic clips, sampled on her bones by LuluBoatPose
            var boatClips = AssetDatabase.LoadAllAssetsAtPath(BoatAnimPath).OfType<AnimationClip>().Where(x => !x.name.StartsWith("__preview")).ToList();
            slots.luluBoard = boatClips.FirstOrDefault(x => x.name == "Lulu_Board");
            slots.luluRowIdle = boatClips.FirstOrDefault(x => x.name == "Lulu_RowIdle");
            slots.luluRow = boatClips.FirstOrDefault(x => x.name == "Lulu_Row");
            // (Eva 2026-11-23) standing and walking straight onto her bones (LuluLocoPose): Humanoid wrung her arms
            var locoGeneric = AssetDatabase.LoadAllAssetsAtPath(LuluLocoGenericImport.Path).OfType<AnimationClip>().Where(x => !x.name.StartsWith("__preview")).ToList();
            slots.luluIdleGeneric = locoGeneric.FirstOrDefault(x => x.name == "Lulu_Idle");
            slots.luluWalkGeneric = locoGeneric.FirstOrDefault(x => x.name == "Lulu_Walk");
            if (slots.lulu != null) slots.lulu = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GetAssetPath(slots.lulu));
            EditorUtility.SetDirty(slots);
            AssetDatabase.SaveAssets();
            Debug.Log($"[Lulu] art slots: lulu={Name(slots.lulu)} dog={Name(slots.dog)} robot={Name(slots.robot)} xiaohe={Name(slots.xiaohe)} " +
                      $"boat clips={(slots.luluBoard != null && slots.luluRowIdle != null && slots.luluRow != null ? "Lulu_Board, Lulu_RowIdle, Lulu_Row" : "missing (" + BoatAnimPath + ")")} " +
                      $"generic idle/walk={(slots.luluIdleGeneric != null && slots.luluWalkGeneric != null ? "yes" : "missing (" + LuluLocoGenericImport.Path + ")")}");
            ReportLulu(slots);
        }

        /// <summary>One line on what Lulu was imported as, so a batchmode run can be checked from its log.</summary>
        static void ReportLulu(ArtSlots slots)
        {
            if (slots.lulu == null) return;
            string path = AssetDatabase.GetAssetPath(slots.lulu);
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
            string clips = mi == null ? "-" : string.Join(", ", (mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations)
                .Select(c => $"{c.name}(loop={c.loopTime})"));
            var hd = mi != null ? mi.humanDescription : default;
            Debug.Log($"[Lulu] lulu rig: {path} type={mi?.animationType} human={avatar != null && avatar.isHuman} valid={avatar != null && avatar.isValid} " +
                      $"bones mapped={hd.human?.Length ?? 0} armStretch={hd.armStretch} legStretch={hd.legStretch} feetSpacing={hd.feetSpacing} " +
                      $"compression={mi?.animationCompression} clips=[{clips}] rigid={slots.luluRigid} walk={slots.luluWalkSpeed} run={slots.luluRunSpeed}");
            string maps = string.Join(", ", slots.lulu.GetComponentsInChildren<Renderer>(true).SelectMany(r => r.sharedMaterials)
                .Where(m => m != null).Select(m => $"{m.name}:{m.shader.name}:" +
                    (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? AssetDatabase.GetAssetPath(m.GetTexture("_BaseMap")) : "no map")));
            Debug.Log($"[Lulu] lulu materials: [{maps}]");
            string takes = mi == null ? "-" : string.Join(", ", mi.importedTakeInfos.Select(t => $"{t.name}({t.startTime:0.###}-{t.stopTime:0.###}s)"));
            string subClips = string.Join(", ", AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Select(c => $"{c.name}({c.length:0.###}s,human={c.humanMotion})"));
            Debug.Log($"[Lulu] lulu takes in file: [{takes}] clips imported: [{subClips}] controller states: " +
                      string.Join(", ", ((AnimatorController)slots.luluAnimator)?.layers[0].stateMachine.states.Select(s => $"{s.state.name}={(s.state.motion != null ? s.state.motion.name : "none")}") ?? new string[0]));
        }

        /// <summary>
        /// The robot Lulu's import settings, from its maker's notes: Humanoid with no limb stretch and no feet spacing
        /// (the metal parts would pull apart under IK), animation compression off (it brings back jitter they removed),
        /// both clips looping in place with the root baked on the original pose. Only reimports when something differs.
        /// </summary>
        static void ConfigureRigid(string path)
        {
            var mi = AssetImporter.GetAtPath(path) as ModelImporter;
            if (mi == null || mi.animationType != ModelImporterAnimationType.Human) return;
            bool changed = false;

            // Unity's automatic mapping misses mixamorig:LeftFoot on this rig ("Required human bone 'LeftFoot' not
            // found", 2026-11-20), so the mapping is written out by the Mixamo names, with the file's own rest pose
            var hd = mi.humanDescription;
            var want = MixamoHumanBones();
            bool mapped = hd.human != null && hd.human.Length == want.Length &&
                          want.All(w => hd.human.Any(h => h.humanName == w.humanName && h.boneName == w.boneName));
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
            var rest = model == null ? null : model.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
            {
                name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
            }).ToArray();
            // the rest pose must be the file's own: when the file is replaced, the one stored in the .meta is stale
            bool sameRest = rest != null && hd.skeleton != null && hd.skeleton.Length == rest.Length &&
                            hd.skeleton.Zip(rest, (s, r) => s.name == r.name && (s.position - r.position).sqrMagnitude < 1e-10f &&
                                                           Quaternion.Angle(s.rotation, r.rotation) < 0.01f &&
                                                           (s.scale - r.scale).sqrMagnitude < 1e-10f).All(x => x);
            if ((!mapped || !sameRest) && rest != null)
            {
                hd.human = want;
                hd.skeleton = rest;
                changed = true;
            }
            if (hd.armStretch != 0f || hd.legStretch != 0f || hd.feetSpacing != 0f || hd.hasTranslationDoF) changed = true;
            hd.armStretch = 0f; hd.legStretch = 0f; hd.feetSpacing = 0f; hd.hasTranslationDoF = false;
            if (changed) mi.humanDescription = hd;

            if (mi.animationCompression != ModelImporterAnimationCompression.Off)
            {
                mi.animationCompression = ModelImporterAnimationCompression.Off;
                changed = true;
            }
            if (changed)
            {
                mi.SaveAndReimport();
                Debug.Log("[Lulu] robot Lulu rig settings applied: " + path);
                changed = false;
            }

            // the clips only appear once the avatar is valid, so they are set after the rig
            var clips = mi.clipAnimations.Length > 0 ? mi.clipAnimations : mi.defaultClipAnimations;
            bool clipsChanged = mi.clipAnimations.Length == 0 && clips.Length > 0;
            foreach (var c in clips)
            {
                // Blender writes the takes as "Armature|Lulu_Walk": the clip is called Lulu_Walk
                string shortName = c.name.Split('|').FirstOrDefault(s => s.StartsWith("Lulu_")) ?? c.name;
                if (c.name != shortName) { c.name = shortName; clipsChanged = true; }
                bool ok = c.loopTime && c.lockRootRotation && c.keepOriginalOrientation && c.lockRootHeightY && c.keepOriginalPositionY
                          && !c.heightFromFeet && c.lockRootPositionXZ && c.keepOriginalPositionXZ;
                if (ok) continue;
                c.loopTime = true;
                c.lockRootRotation = true; c.keepOriginalOrientation = true;
                c.lockRootHeightY = true; c.keepOriginalPositionY = true; c.heightFromFeet = false;
                c.lockRootPositionXZ = true; c.keepOriginalPositionXZ = true;
                clipsChanged = true;
            }
            if (clipsChanged) { mi.clipAnimations = clips; changed = true; }

            if (changed)
            {
                mi.SaveAndReimport();
                Debug.Log("[Lulu] robot Lulu clip settings applied: " + path);
            }
        }

        /// <summary>Unity's human bones by the Mixamo rig's names (mixamorig:Hips …), fingers included, default limits.</summary>
        static HumanBone[] MixamoHumanBones()
        {
            var map = new System.Collections.Generic.Dictionary<string, string>
            {
                { "Hips", "Hips" }, { "Spine", "Spine" }, { "Chest", "Spine1" }, { "UpperChest", "Spine2" },
                { "Neck", "Neck" }, { "Head", "Head" },
            };
            foreach (var side in new[] { "Left", "Right" })
            {
                map[side + "UpperLeg"] = side + "UpLeg"; map[side + "LowerLeg"] = side + "Leg";
                map[side + "Foot"] = side + "Foot"; map[side + "Toes"] = side + "ToeBase";
                map[side + "Shoulder"] = side + "Shoulder"; map[side + "UpperArm"] = side + "Arm";
                map[side + "LowerArm"] = side + "ForeArm"; map[side + "Hand"] = side + "Hand";
                foreach (var (finger, mixamo) in new[] { ("Thumb", "Thumb"), ("Index", "Index"), ("Middle", "Middle"), ("Ring", "Ring"), ("Little", "Pinky") })
                {
                    map[$"{side} {finger} Proximal"] = $"{side}Hand{mixamo}1";
                    map[$"{side} {finger} Intermediate"] = $"{side}Hand{mixamo}2";
                    map[$"{side} {finger} Distal"] = $"{side}Hand{mixamo}3";
                }
            }
            return map.Select(kv => new HumanBone
            {
                humanName = kv.Key, boneName = "mixamorig:" + kv.Value, limit = new HumanLimit { useDefaultValues = true }
            }).ToArray();
        }

        static string Name(Object o) => o != null ? o.name : "greybox";

        /// <summary>The highest _vN of a category (FBX, prefab or .blend).</summary>
        static GameObject Newest(string prefix) => Newest(prefix, out _);

        static GameObject Newest(string prefix, out int version)
        {
            version = -1;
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
            version = bestV;
            return best;
        }

        /// <summary>
        /// A controller for Lulu with the IK pass on (his hands follow the story's hand targets) and the parameters
        /// the body sets. The walk is the first clip in his FBX; stand, crouch and sit are poses made here from his
        /// bind pose (a humanoid in an empty state collapses to the ground) until Eva's clips replace them.
        /// </summary>
        static RuntimeAnimatorController Controller(GameObject lulu, bool rigid)
        {
            GB.Dir("Assets/Lulu/Animation");
            string path = lulu != null ? AssetDatabase.GetAssetPath(lulu) : null;
            if (path != null)
            {
                if (rigid) ConfigureRigid(path); else LoopFirstClip(path);
                // Eva's flower glide (2026-11-22, 01_source/Flower glide HANDOFF.md §3): its avatar copies this Lulu's reference pose,
                // so it is set up again whenever she changes (only then: it is stamped)
                if (rigid) LuluGlideImport.EnsureConfigured();
                // the colleague's walk / run / idle (2026-11-22, 01_source/Locomotion HANDOFF.md; Docs/art/LOCOMOTION.md): the same
                // importer, the same reference pose
                if (rigid) LuluGlideImport.EnsureConfiguredLoco();
                lulu = AssetDatabase.LoadAssetAtPath<GameObject>(path);   // reimported above
            }
            // (Docs/art/LOCOMOTION.md) built at a scratch path and only put in place if it differs from the one there: made afresh
            // every refresh, its sub-objects got new random file IDs each time and Lulu.controller showed as changed after every build
            AssetDatabase.DeleteAsset(ControllerScratch);
            var c = AnimatorController.CreateAnimatorControllerAtPath(ControllerScratch);
            c.AddParameter("Speed", AnimatorControllerParameterType.Float);
            c.AddParameter("WalkRate", AnimatorControllerParameterType.Float);
            c.AddParameter("RunRate", AnimatorControllerParameterType.Float);
            c.AddParameter("Crouch", AnimatorControllerParameterType.Float);
            c.AddParameter("Sit", AnimatorControllerParameterType.Bool);
            var layers = c.layers;
            layers[0].iKPass = true;
            c.layers = layers;
            var sm = c.layers[0].stateMachine;

            AnimationClip idleClip = null, crouchClip = null, sitClip = null, walkClip = null, runClip = null, locoIdle = null;
            if (path != null)
            {
                var all = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(x => !x.name.StartsWith("__preview")).ToList();
                walkClip = all.FirstOrDefault(x => x.name == "Lulu_Walk") ?? all.FirstOrDefault();
                runClip = all.FirstOrDefault(x => x.name == "Lulu_Run");
                // the v3 walk / run / idle (HANDOFF §2 A): the same states, their motions swapped; without the FBX, the old clips
                if (rigid)
                {
                    var loco = AssetDatabase.LoadAllAssetsAtPath(LuluGlideImport.LocoPath).OfType<AnimationClip>().Where(x => !x.name.StartsWith("__preview")).ToList();
                    var lw = loco.FirstOrDefault(x => x.name == "Lulu_Walk"); var lr = loco.FirstOrDefault(x => x.name == "Lulu_Run"); var li = loco.FirstOrDefault(x => x.name == "Lulu_Idle");
                    if (lw != null && lr != null && li != null && lw.humanMotion && lr.humanMotion && li.humanMotion) { walkClip = lw; runClip = lr; locoIdle = li; }
                    else Debug.LogWarning("[Lulu] no v3 locomotion clips in " + LuluGlideImport.LocoPath + ": the old walk / run and the made standing pose stay");
                }
                var avatar = AssetDatabase.LoadAllAssetsAtPath(path).OfType<Avatar>().FirstOrDefault();
                if (avatar != null && avatar.isValid && avatar.isHuman && rigid)
                {
                    // the robot can't bend its spine, and its legs only dip about a centimetre: until its maker sends
                    // crouch and sit poses, both are the standing pose (LuluBody keeps it on the floor)
                    idleClip = Pose(lulu, avatar, "lulu_idle", (m, set) => { }, 1f, true);
                    crouchClip = idleClip;
                    sitClip = idleClip;
                }
                else if (avatar != null && avatar.isValid && avatar.isHuman)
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
            // standing plays the colleague's idle (arms down, fingers loose) instead of the made pose; the rigid robot's crouch is the
            // same idle (it only dips about a centimetre, LuluBody); the sit stays the made pose (HANDOFF: crouch and sit as before)
            if (idleClip != null) { tree.AddChild(locoIdle != null ? locoIdle : idleClip, 0f); tree.AddChild(locoIdle != null && rigid ? locoIdle : crouchClip, 1f); }
            var walk = sm.AddState("Walk");
            walk.motion = walkClip;
            walk.iKOnFeet = false;                 // (HANDOFF §3: no foot IK while walking or running)
            walk.speedParameterActive = true;
            walk.speedParameter = "WalkRate";
            var sit = sm.AddState("Sit");
            sit.motion = sitClip;
            sm.defaultState = stand;
            // Eva's flower glide (2026-11-22, HANDOFF §4): Glide_Jump runs straight into Glide_Loop; Glide_Land is started by script.
            // Nothing plays these yet (chapter 1's Leap() is wired elsewhere; the lily pond landing later)
            const string GlideFbx = LuluGlideImport.GlidePath;
            var glide = AssetDatabase.LoadAllAssetsAtPath(GlideFbx).OfType<AnimationClip>()
                .Where(x => !x.name.StartsWith("__preview")).GroupBy(x => x.name).ToDictionary(g => g.Key, g => g.First());
            if (glide.TryGetValue("Glide_Jump", out var gJump) && glide.TryGetValue("Glide_Loop", out var gLoop) && glide.TryGetValue("Glide_Land", out var gLand))
            {
                var sJump = sm.AddState("Glide_Jump"); sJump.motion = gJump;
                var sLoop = sm.AddState("Glide_Loop"); sLoop.motion = gLoop;
                var sLand = sm.AddState("Glide_Land"); sLand.motion = gLand;
                var jl = sJump.AddTransition(sLoop); jl.hasExitTime = true; jl.exitTime = 1f; jl.duration = 0f; jl.hasFixedDuration = true;
                var ls = sLand.AddTransition(stand); ls.hasExitTime = true; ls.exitTime = 1f; ls.duration = 0.25f;
            }
            else Debug.LogWarning("[Lulu] no glide clips in " + GlideFbx + ": the controller has no Glide_* states");

            var toWalk = stand.AddTransition(walk); toWalk.hasExitTime = false; toWalk.duration = 0.15f;
            toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
            var toStand = walk.AddTransition(stand); toStand.hasExitTime = false; toStand.duration = 0.2f;
            toStand.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            if (runClip != null)
            {
                // the jog: above halfway between the walk and run speeds (2.7 m/s for 1.6 and 3.8), back below 2.5
                var run = sm.AddState("Run");
                run.motion = runClip;
                run.iKOnFeet = false;
                run.speedParameterActive = true;
                run.speedParameter = "RunRate";
                var toRun = walk.AddTransition(run); toRun.hasExitTime = false; toRun.duration = 0.2f;
                toRun.AddCondition(AnimatorConditionMode.Greater, 2.7f, "Speed");
                var runToWalk = run.AddTransition(walk); runToWalk.hasExitTime = false; runToWalk.duration = 0.25f;
                runToWalk.AddCondition(AnimatorConditionMode.Less, 2.5f, "Speed");
                var standToRun = stand.AddTransition(run); standToRun.hasExitTime = false; standToRun.duration = 0.15f;
                standToRun.AddCondition(AnimatorConditionMode.Greater, 2.7f, "Speed");
                var runToStand = run.AddTransition(stand); runToStand.hasExitTime = false; runToStand.duration = 0.2f;
                runToStand.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
            }
            var toSit = sm.AddAnyStateTransition(sit); toSit.hasExitTime = false; toSit.duration = 0.35f; toSit.canTransitionToSelf = false;
            toSit.AddCondition(AnimatorConditionMode.If, 0f, "Sit");
            var fromSit = sit.AddTransition(stand); fromSit.hasExitTime = false; fromSit.duration = 0.35f;
            fromSit.AddCondition(AnimatorConditionMode.IfNot, 0f, "Sit");
            AssetDatabase.SaveAssets();
            var old = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
            string sNew = Signature(c);
            if (old != null && Signature(old) == sNew)
            {
                AssetDatabase.DeleteAsset(ControllerScratch);
                Debug.Log("[Lulu] Lulu.controller unchanged (kept as it was)");
                return old;
            }
            AssetDatabase.DeleteAsset(ControllerPath);
            string err = AssetDatabase.MoveAsset(ControllerScratch, ControllerPath);
            if (!string.IsNullOrEmpty(err)) Debug.LogError("[Lulu] Lulu.controller: " + err);
            Debug.Log("[Lulu] Lulu.controller rebuilt: " + sNew.Length + " chars of structure differ from the old one");
            return AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        }

        const string ControllerScratch = "Assets/Lulu/Animation/Lulu_build.controller";

        /// <summary>What a controller does, as text: parameters, the IK pass, states and their motions (by GUID and file ID), blend
        /// trees, transitions and their conditions. Two controllers with the same signature play the same.</summary>
        static string Signature(AnimatorController c)
        {
            var sb = new System.Text.StringBuilder();
            string M(Motion m)
            {
                if (m == null) return "none";
                if (m is BlendTree bt)
                    return $"tree({bt.blendType},{bt.blendParameter}," + string.Join(";", bt.children.Select(ch => $"{M(ch.motion)}@{ch.threshold}")) + ")";
                return AssetDatabase.TryGetGUIDAndLocalFileIdentifier(m, out string g, out long id) ? $"{m.name}:{g}:{id}" : m.name;
            }
            foreach (var p in c.parameters) sb.Append($"P {p.name} {p.type};");
            foreach (var l in c.layers)
            {
                var sm = l.stateMachine;
                sb.Append($"L {l.name} ik={l.iKPass} default={(sm.defaultState != null ? sm.defaultState.name : "-")};");
                foreach (var cs in sm.states.OrderBy(x => x.state.name))
                {
                    var st = cs.state;
                    sb.Append($"S {st.name} {M(st.motion)} speed={st.speed} sp={st.speedParameterActive}:{st.speedParameter} ikf={st.iKOnFeet};");
                    foreach (var t in st.transitions) sb.Append(T(st.name, t));
                }
                foreach (var t in sm.anyStateTransitions) sb.Append(T("Any", t));
            }
            return sb.ToString();
            string T(string from, AnimatorStateTransition t) =>
                $"T {from}>{(t.destinationState != null ? t.destinationState.name : "-")} d={t.duration} x={t.hasExitTime}:{t.exitTime} f={t.hasFixedDuration} self={t.canTransitionToSelf} " +
                string.Join(",", t.conditions.Select(k => $"{k.mode}{k.parameter}{k.threshold}")) + ";";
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
            // (Docs/art/LOCOMOTION.md) written into the clip that is there, if any: replacing the asset broke the old controller's
            // reference to it (and so the check whether the controller changed)
            string clipPath = $"Assets/Lulu/Animation/{name}.anim";
            var existing = AssetDatabase.LoadAssetAtPath<AnimationClip>(clipPath);
            if (existing != null) { EditorUtility.CopySerialized(clip, existing); existing.name = name; EditorUtility.SetDirty(existing); return existing; }
            AssetDatabase.CreateAsset(clip, clipPath);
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
