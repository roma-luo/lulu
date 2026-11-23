using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// (Docs/art/LOCOMOTION.md) How far the locomotion clips move when they are played on the game Lulu (char_lulu_vN, through
    /// Humanoid) from what their maker made (the same FBX read as Generic: the raw curves). A temporary Generic copy of the FBX is
    /// made, sampled, and deleted. For each clip, at 24 times: key bones (hands, feet, toes, elbows, knees, head) relative to the
    /// hips, both at 1.1 m tall; the largest and mean distance in cm, and the hands' rotation in degrees. Also how far the lowest
    /// foot bone moves up and down (the walk should stay on the ground; the idle not move at all).
    /// Batch: -executeMethod Lulu.EditorTools.LuluLocoCheck.Run
    /// </summary>
    public static class LuluLocoCheck
    {
        const string Tmp = "Assets/Art/Locomotion/_check_generic.fbx";
        static readonly HumanBodyBones[] Keys = {
            HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot,
            HumanBodyBones.LeftToes, HumanBodyBones.RightToes, HumanBodyBones.LeftLowerArm, HumanBodyBones.RightLowerArm,
            HumanBodyBones.LeftLowerLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.Head };

        public static void Run()
        {
            var slots = AssetDatabase.LoadAssetAtPath<ArtSlots>("Assets/Lulu/Resources/ArtSlots.asset");
            if (slots == null || slots.lulu == null) { Debug.LogError("[LocoCheck] no game Lulu"); return; }
            string gamePath = AssetDatabase.GetAssetPath(slots.lulu);
            var gameAvatar = AssetDatabase.LoadAllAssetsAtPath(gamePath).OfType<Avatar>().FirstOrDefault();
            var loco = AssetDatabase.LoadAllAssetsAtPath(LuluGlideImport.LocoPath).OfType<AnimationClip>().Where(c => c.name.StartsWith("Lulu_")).ToArray();
            if (gameAvatar == null) { Debug.LogError("[LocoCheck] no avatar"); return; }

            AssetDatabase.CopyAsset(LuluGlideImport.LocoPath, Tmp);
            var gi = (ModelImporter)AssetImporter.GetAtPath(Tmp);
            gi.animationType = ModelImporterAnimationType.Generic;
            gi.avatarSetup = ModelImporterAvatarSetup.NoAvatar;
            gi.animationCompression = ModelImporterAnimationCompression.Off;
            gi.SaveAndReimport();
            var raw = AssetDatabase.LoadAllAssetsAtPath(Tmp).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
            Debug.Log($"[LocoCheck] as Generic: takes [{string.Join(", ", gi.importedTakeInfos.Select(t => t.name))}] clips [{string.Join(", ", raw.Select(r => r.name + " " + r.length))}]");
            var rawModel = AssetDatabase.LoadAssetAtPath<GameObject>(Tmp);

            var sb = new StringBuilder();
            var locoModel = AssetDatabase.LoadAssetAtPath<GameObject>(LuluGlideImport.LocoPath);
            var locoAvatar = AssetDatabase.LoadAllAssetsAtPath(LuluGlideImport.LocoPath).OfType<Avatar>().FirstOrDefault();
            // the two models' rest: bone directions and lengths (is the colleague's v3 rig the game Lulu's?)
            {
                var gt = slots.lulu.GetComponentsInChildren<Transform>(true).ToDictionary(t => t.name);
                float maxA = 0f, maxL = 0f; string wa = "", wl = "";
                foreach (var t in locoModel.GetComponentsInChildren<Transform>(true))
                {
                    if (!t.name.StartsWith("mixamorig:") || !gt.TryGetValue(t.name, out var g)) continue;
                    float an = Quaternion.Angle(t.localRotation, g.localRotation); if (an > maxA) { maxA = an; wa = t.name; }
                    float gl = g.localPosition.magnitude, ll = t.localPosition.magnitude;
                    float rel = gl > 1e-5f ? Mathf.Abs(ll / gl - 1f) : 0f; if (rel > maxL) { maxL = rel; wl = t.name; }
                }
                sb.AppendLine($"rest pose, the colleague's file vs the game Lulu's: largest local rotation difference {maxA:0.0} deg ({wa}), largest bone length difference {maxL * 100f:0.0} % ({wl})");
            }
            try
            {
                foreach (var (label, model, avatar) in new[] { ("game Lulu (char_lulu_v03, its avatar)", slots.lulu, gameAvatar), ("the colleague's own model (its avatar)", locoModel, locoAvatar) })
                foreach (var clip in loco)
                {
                    var src = raw.FirstOrDefault(r => r.name.EndsWith(clip.name)) ?? raw.FirstOrDefault(r => r.name.Contains(clip.name));
                    if (src == null) { sb.AppendLine($"{clip.name}: no raw take found ({string.Join(", ", raw.Select(r => r.name))})"); continue; }
                    var a = Object.Instantiate(rawModel); var b = Object.Instantiate(model);
                    var animB = b.GetComponentInChildren<Animator>(); if (animB == null) animB = b.AddComponent<Animator>();
                    animB.avatar = avatar;
                    var animA = a.GetComponentInChildren<Animator>(); if (animA != null) animA.avatar = null;
                    float ka = 1.1f / Height(a), kb = 1.1f / Height(b);
                    // the soles: the lowest point of the mesh over where the game stands it (CharacterModel.Fit puts the rest pose's lowest point on the ground)
                    float rest0 = Lowest(b) * kb, sole0 = float.MaxValue, sole1 = float.MinValue; int airborne = 0;
                    float maxD = 0f, sumD = 0f, maxR = 0f; int n = 0;
                    float lowA0 = float.MaxValue, lowA1 = float.MinValue, lowB0 = float.MaxValue, lowB1 = float.MinValue;
                    for (int s = 0; s < 24; s++)
                    {
                        float t = clip.length * s / 24f;
                        src.SampleAnimation(a, t);
                        clip.SampleAnimation(b, t);
                        var hipsA = Bone(a, "mixamorig:Hips"); var hipsB = animB.GetBoneTransform(HumanBodyBones.Hips);
                        float la = float.MaxValue, lb = float.MaxValue;
                        foreach (var k in Keys)
                        {
                            var tb = animB.GetBoneTransform(k); if (tb == null) continue;
                            var ta = Bone(a, tb.name); if (ta == null) continue;
                            Vector3 pa = a.transform.InverseTransformVector(ta.position - hipsA.position) * ka;
                            Vector3 pb = b.transform.InverseTransformVector(tb.position - hipsB.position) * kb;
                            float d = (pa - pb).magnitude * 100f;
                            maxD = Mathf.Max(maxD, d); sumD += d; n++;
                            if (k == HumanBodyBones.LeftHand || k == HumanBodyBones.RightHand)
                                maxR = Mathf.Max(maxR, Quaternion.Angle(Quaternion.Inverse(hipsA.rotation) * ta.rotation, Quaternion.Inverse(hipsB.rotation) * tb.rotation));
                            if (k == HumanBodyBones.LeftToes || k == HumanBodyBones.RightToes || k == HumanBodyBones.LeftFoot || k == HumanBodyBones.RightFoot)
                            {
                                la = Mathf.Min(la, a.transform.InverseTransformPoint(ta.position).y * ka);
                                lb = Mathf.Min(lb, b.transform.InverseTransformPoint(tb.position).y * kb);
                            }
                        }
                        lowA0 = Mathf.Min(lowA0, la); lowA1 = Mathf.Max(lowA1, la); lowB0 = Mathf.Min(lowB0, lb); lowB1 = Mathf.Max(lowB1, lb);
                        float sole = (Lowest(b) * kb - rest0) * 100f;
                        sole0 = Mathf.Min(sole0, sole); sole1 = Mathf.Max(sole1, sole); if (sole > 1f) airborne++;
                    }
                    sb.AppendLine($"  {clip.name} on {label}: the lowest sole over the ground the game stands him on: {sole0:0.0} .. {sole1:0.0} cm; samples with both feet more than 1 cm up: {airborne}/24");
                    sb.AppendLine($"{label}: {clip.name} ({clip.length:0.###} s): key bones vs the maker's: max {maxD:0.00} cm, mean {sumD / Mathf.Max(n, 1):0.00} cm; hands' rotation max {maxR:0.0} deg; " +
                                  $"lowest foot bone moves {((lowA1 - lowA0) * 100f):0.0} cm (maker) / {((lowB1 - lowB0) * 100f):0.0} cm (here)");
                    Object.DestroyImmediate(a); Object.DestroyImmediate(b);
                }
            }
            finally { AssetDatabase.DeleteAsset(Tmp); }
            Debug.Log("[LocoCheck]\n" + sb);
        }

        /// <summary>Batch: -executeMethod Lulu.EditorTools.LuluLocoCheck.RunOwnRest: the locomotion avatar on its own rest pose (no copy), measured, then put back.</summary>
        public static void RunOwnRest()
        {
            LuluGlideImport.LocoCopiesReference = false;
            LuluGlideImport.ApplyLocoFromBatch();
            Debug.Log("[LocoCheck] --- the colleague's avatar on its own rest pose ---");
            Run();
            LuluGlideImport.LocoCopiesReference = true;
            LuluGlideImport.ApplyLocoFromBatch();
        }

        /// <summary>Batch: -executeMethod Lulu.EditorTools.LuluLocoCheck.Probe (what the FBX holds).</summary>
        public static void Probe()
        {
            var mi = (ModelImporter)AssetImporter.GetAtPath(LuluGlideImport.LocoPath);
            Debug.Log($"[LocoCheck] takes: {string.Join(", ", mi.importedTakeInfos.Select(t => t.name + " " + t.startTime + "-" + t.stopTime))}; default clips: {string.Join(", ", mi.defaultClipAnimations.Select(c => c.name))}; " +
                      $"clips: {string.Join(", ", mi.clipAnimations.Select(c => c.name))}; assets: {string.Join(", ", AssetDatabase.LoadAllAssetsAtPath(LuluGlideImport.LocoPath).Select(o => o.GetType().Name + ":" + o.name))}");
        }

        static Transform Bone(GameObject g, string name) => g.GetComponentsInChildren<Transform>(true).FirstOrDefault(t => t.name == name);

        static float Lowest(GameObject g)
        {
            float lo = float.MaxValue;
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = new Mesh(); r.BakeMesh(m, true);
                foreach (var v in m.vertices) lo = Mathf.Min(lo, g.transform.InverseTransformPoint(r.transform.TransformPoint(v)).y);
                Object.DestroyImmediate(m);
            }
            return lo;
        }

        static float Height(GameObject g)
        {
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var r in g.GetComponentsInChildren<SkinnedMeshRenderer>(true))
            {
                var m = new Mesh(); r.BakeMesh(m, true);
                foreach (var v in m.vertices) { float y = g.transform.InverseTransformPoint(r.transform.TransformPoint(v)).y; lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y); }
                Object.DestroyImmediate(m);
            }
            return hi > lo ? hi - lo : 1f;
        }
    }
}
