// Lulu 拉花滑翔：一键应用 Humanoid 导入设置。
// 用法：放进任意 Editor 文件夹 → Project 里选中 Lulu_FlowerGlide.fbx → 菜单 Tools > Lulu Glide > Apply Humanoid Import Settings。
// Avatar 的做法和游戏工程 ArtPipeline.ConfigureRigid 对机器人 Lulu（char_lulu_v03）的做法完全一样：
//   按 Mixamo 骨骼名写死映射、用文件自己的静止姿势当参考姿势、Arm/Leg Stretch = 0、Feet Spacing = 0、无平移自由度。
//   两个 Avatar 的参考姿势一致，滑翔动画放到游戏里的 Lulu 身上才会和原样一致（手正好握在花茎上）。
// 动画：压缩 Off；每段 Mask = Create From This Model 且勾选全部骨骼（含 Flower_*，否则花不动）；
//   Root Rotation / Y / XZ 全部 Bake Into Pose（Based Upon Original）；Glide_Loop 勾 Loop Time。
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;

// (Lulu 工程，2026-11-22) 加了两个入口：ArtPipeline.Refresh() 在 ConfigureRigid 之后调 EnsureConfigured()（换了新的 char_lulu_vN 才重跑，
// 记在 importer.userData 里）；batchmode 可以 -executeMethod LuluGlideImport.ApplyFromBatch。导入逻辑本身没改。
public static class LuluGlideImport
{
    public const string GlidePath = "Assets/Art/Glide/Lulu_FlowerGlide.fbx";
    // (Lulu 工程，2026-11-22，Docs/art/LOCOMOTION.md) 同事的走 / 跑 / 待机（01_source/Locomotion HANDOFF.md）：同一套骨骼，同样的问题
    // （参考姿势要和游戏 Lulu 的一致），所以同一个导入器处理它；三段 Lulu_* 都循环。
    public const string LocoPath = "Assets/Art/Locomotion/Lulu_Locomotion_Game_v3.fbx";

    [MenuItem("Tools/Lulu Glide/Apply Humanoid Import Settings")]
    static void Apply()
    {
        string path = AssetDatabase.GetAssetPath(Selection.activeObject);
        if (AssetImporter.GetAtPath(path) as ModelImporter == null) { Debug.LogError("[LuluGlide] 请先在 Project 里选中 Lulu_FlowerGlide.fbx"); return; }
        ApplyTo(path);
    }

    /// <summary>Batch: -executeMethod LuluGlideImport.ApplyFromBatch (always re-applies).</summary>
    public static void ApplyFromBatch() { if (AssetImporter.GetAtPath(GlidePath) != null) ApplyTo(GlidePath); else Debug.LogWarning("[LuluGlide] no " + GlidePath); }
    /// <summary>Batch: -executeMethod LuluGlideImport.ApplyLocoFromBatch (always re-applies).</summary>
    public static void ApplyLocoFromBatch() { if (AssetImporter.GetAtPath(LocoPath) != null) ApplyTo(LocoPath); else Debug.LogWarning("[LuluGlide] no " + LocoPath); }

    /// <summary>Applies the settings once per game Lulu (path + its import hash), so ArtPipeline can call it every refresh.</summary>
    public static void EnsureConfigured() => EnsureConfigured(GlidePath, "luluglide:");
    /// <summary>The same for the locomotion FBX (ArtPipeline calls both).</summary>
    public static void EnsureConfiguredLoco() => EnsureConfigured(LocoPath, "lululoco:");

    static void EnsureConfigured(string path, string prefix)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) return;
        string game = GameLuluPath();
        // (Lulu 工程) and the file's own content: a new FBX under the same name is set up again
        string stamp = prefix + (game ?? "-") + ":" + (game != null ? AssetDatabase.GetAssetDependencyHash(game).ToString() : "") + ":" + FileHash(path);
        if (imp.userData == stamp && imp.animationType == ModelImporterAnimationType.Human) return;
        ApplyTo(path);
        imp = AssetImporter.GetAtPath(path) as ModelImporter;
        imp.userData = stamp;
        imp.SaveAndReimport();
    }

    /// <summary>Whether this file's avatar copies the game Lulu's reference rotations (the glide: yes, same rig). For the locomotion
    /// file it is a test switch for now (LuluLocoCheck measures both); see Docs/art/LOCOMOTION.md for which won.</summary>
    public static bool LocoCopiesReference = true;
    static bool CopyGameReference(string path) => path != LocoPath || LocoCopiesReference;

    static string FileHash(string path)
    {
        try
        {
            using (var md5 = System.Security.Cryptography.MD5.Create())
            using (var f = System.IO.File.OpenRead(path))
                return System.BitConverter.ToString(md5.ComputeHash(f)).Replace("-", "").Substring(0, 16);
        }
        catch { return "-"; }
    }

    public static void ApplyTo(string path)
    {
        var imp = AssetImporter.GetAtPath(path) as ModelImporter;
        if (imp == null) return;

        imp.animationType = ModelImporterAnimationType.Human;
        imp.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        imp.animationCompression = ModelImporterAnimationCompression.Off;
        imp.SaveAndReimport();

        // 映射和参考姿势：与游戏的 ArtPipeline.ConfigureRigid 相同
        var model = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        var hd = imp.humanDescription;
        hd.human = MixamoHumanBones();
        hd.skeleton = model.GetComponentsInChildren<Transform>(true).Select(t => new SkeletonBone
        {
            name = t.name, position = t.localPosition, rotation = t.localRotation, scale = t.localScale
        }).ToArray();
        // 参考姿势要和游戏里的 Lulu 的 Avatar 一样，动画重定向到她身上才不会走样。游戏的 ArtPipeline 用她 FBX 自带的
        // 静止姿势（一个走路帧）当参考姿势；两个 FBX 的骨骼轴向相同，所以把她每根骨头（Hips 以下）的参考旋转照抄过来。
        string game = CopyGameReference(path) ? GameLuluPath() : null;
        if (game != null)
        {
            var gs = ((ModelImporter)AssetImporter.GetAtPath(game)).humanDescription.skeleton;
            var byName = new Dictionary<string, SkeletonBone>();
            foreach (var b in gs) byName[b.name] = b;
            var sk = hd.skeleton; int n = 0;
            for (int i = 0; i < sk.Length; i++)
                if (sk[i].name.StartsWith("mixamorig:") && sk[i].name != "mixamorig:Hips" && byName.TryGetValue(sk[i].name, out var g)) { sk[i].rotation = g.rotation; n++; }
            // Hips：她的静止姿势比绑定姿势高出一点（走路帧），按身高比例同样抬高（Hips 的转角差约 1°，不计）
            var gm = AssetDatabase.LoadAssetAtPath<GameObject>(game);
            if (BindAndRest(gm, "mixamorig:Hips", out var gB, out var gR) && BindAndRest(model, "mixamorig:Hips", out var oB, out _))
            {
                float gH = gB.GetColumn(3).y, oH = oB.GetColumn(3).y;
                float lift = (gR.GetColumn(3).y - gH) / Mathf.Max(gH, 1e-4f) * oH;
                for (int i = 0; i < sk.Length; i++)
                    if (sk[i].name == "mixamorig:Hips") { var q = sk[i].position; q.y += lift; sk[i].position = q; n++; }
            }
            hd.skeleton = sk;
            Debug.Log($"[LuluGlide] 参考姿势取自 {game}（{n} 根骨头）");
        }
        hd.armStretch = 0f; hd.legStretch = 0f; hd.feetSpacing = 0f; hd.hasTranslationDoF = false;
        hd.upperArmTwist = 0.5f; hd.lowerArmTwist = 0.5f; hd.upperLegTwist = 0.5f; hd.lowerLegTwist = 0.5f;   // Unity 默认值，和游戏的 Lulu 一致
        imp.humanDescription = hd;
        imp.SaveAndReimport();

        var mask = new AvatarMask();
        mask.AddTransformPath(AssetDatabase.LoadAssetAtPath<GameObject>(path).transform, true);   // 全部骨骼，含花
        var clips = imp.defaultClipAnimations;
        foreach (var c in clips)
        {
            // (Lulu 工程) Blender 导出的名字是 "Armature|Lulu_Walk"：取 Lulu_ / Glide_ 那一段（滑翔包的名字本来就没有 "|"，不变）
            if (c.name.Contains("|")) c.name = c.name.Split('|').FirstOrDefault(x => x.StartsWith("Lulu_") || x.StartsWith("Glide_")) ?? c.name;
            c.ConfigureClipFromMask(mask);
            c.maskType = ClipAnimationMaskType.CreateFromThisModel;
            c.loopTime = c.name == "Glide_Loop" || c.name.StartsWith("Lulu_");
            c.lockRootRotation = true; c.lockRootHeightY = true; c.lockRootPositionXZ = true;
            c.keepOriginalOrientation = true; c.keepOriginalPositionY = true; c.keepOriginalPositionXZ = true;
            c.heightFromFeet = false;
        }
        imp.clipAnimations = clips;
        imp.SaveAndReimport();

        foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path))
            if (o is Avatar a) Debug.Log($"[LuluGlide] {path}: Avatar valid={a.isValid} human={a.isHuman}，{clips.Length} 段动画已设置");
        Debug.Log("[LuluGlide] clips: " + string.Join(", ", AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .Where(c => !c.name.StartsWith("__preview")).Select(c => $"{c.name}({c.length:0.###}s, loop={c.isLooping}, human={c.humanMotion})")));
    }

    /// <summary>一根骨头的绑定姿势（蒙皮时的位置）和静止姿势（模型默认姿势），都在模型根节点空间。</summary>
    static bool BindAndRest(GameObject model, string bone, out Matrix4x4 bind, out Matrix4x4 rest)
    {
        bind = rest = Matrix4x4.identity;
        Matrix4x4 toRoot = model.transform.worldToLocalMatrix;
        foreach (var smr in model.GetComponentsInChildren<SkinnedMeshRenderer>(true))
        {
            var bones = smr.bones; var bp = smr.sharedMesh != null ? smr.sharedMesh.bindposes : null;
            if (bp == null) continue;
            for (int i = 0; i < bones.Length && i < bp.Length; i++)
                if (bones[i] != null && bones[i].name == bone)
                {
                    bind = toRoot * smr.transform.localToWorldMatrix * bp[i].inverse;
                    rest = toRoot * bones[i].localToWorldMatrix;
                    return true;
                }
        }
        return false;
    }

    /// <summary>游戏里的 Lulu：Assets/Art/Incoming 下版本号最大的 char_lulu_vN（和 ArtPipeline 的选法一样）。</summary>
    static string GameLuluPath()
    {
        string best = null; int bestV = -1;
        foreach (var guid in AssetDatabase.FindAssets("char_lulu t:Model", new[] { "Assets/Art/Incoming" }))
        {
            string p = AssetDatabase.GUIDToAssetPath(guid);
            var m = System.Text.RegularExpressions.Regex.Match(System.IO.Path.GetFileNameWithoutExtension(p), @"^char_lulu(_[a-z0-9]+)*?_v(\d+)$", System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            if (!m.Success) continue;
            var mi = AssetImporter.GetAtPath(p) as ModelImporter;
            if (mi == null || mi.animationType != ModelImporterAnimationType.Human) continue;
            int v = int.Parse(m.Groups[2].Value);
            if (v > bestV) { bestV = v; best = p; }
        }
        return best;
    }

    /// <summary>Unity 人形骨骼 → Mixamo 骨骼名（含手指），与 ArtPipeline.MixamoHumanBones 相同。</summary>
    static HumanBone[] MixamoHumanBones()
    {
        var map = new Dictionary<string, string>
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
}
