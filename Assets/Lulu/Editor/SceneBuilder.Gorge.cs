using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The gorge, chapter 4 (40_Gorge; Docs/GORGE_UNITY.md, PAINTERLY_RECIPE §10), after the alpine importer's pattern
    /// (SceneBuilder.Alpine.cs). Brings the Blender export in (../blender_gorge/unity_export: the six FBX into
    /// Assets/Art/Gorge, gorge_scene.json into Resources/Gorge for the director at run time; only what changed is copied),
    /// makes the materials (Lulu/GorgeRock, GorgeGround, GorgeFar, GorgeWater, GorgeProp, GorgeSky, GorgeCard, initial values
    /// from the JSON's materials.*), the ramps along s (profiles.*_colour_linear), and the scene:
    ///   Gorge (root, GorgeAnchor's pose: s 0 on RiverCourse.Center(970), the water at RiverCourse.WaterTop)
    ///     the six models, the lotus water sheet (no mesh in the export: built from lotus_water.outline_*), the scenery and
    ///     lotus instances (Prefabs only, §5), the cloud cards, the floor collider (layer 8), the invisible side walls along
    ///     route.samples rock_* / steep_* (layer 2: Lulu cannot walk out, the camera's rays ignore them)
    ///   GorgeDirector, Chapter4Gorge (laneData from the JSON: GorgeLane.Make).
    /// Also writes Tools/gorge/gorge_tune.example.json: every key the -gorge-tune file can set, with its default.
    /// Import rules: GorgeImport (an AssetPostprocessor, below) for everything under Assets/Art/Gorge.
    /// Batch: -executeMethod Lulu.EditorTools.SceneBuilder.BuildGorgeOnly [-gorgeSrc "abs dir"]  (not part of BuildAll yet)
    /// </summary>
    public static partial class SceneBuilder
    {
        public const string GorgeArt = "Assets/Art/Gorge";
        public const string GorgeRes = "Assets/Lulu/Resources/Gorge";
        public const string GorgeMat = "Assets/Lulu/Art/Materials/Gorge";
        public const int GorgeFloorLayer = 8;
        static readonly string[] GorgeModelFiles = { "gorge_rock.fbx", "gorge_ground.fbx", "gorge_far.fbx", "gorge_water.fbx", "gorge_lotus.fbx", "floor_collider.fbx" };
        /// <summary>Lotus instances (leaves, flowers, reeds, pads) further back than this (the gorge's own z, about s) are left
        /// out: they lie over the river's own lotus. The pool camera is at s −12.</summary>
        const float GorgeLotusFromS = -15f;
        /// <summary>The lotus water sheet (no mesh in the export, FORMAT §5.11) from here (s 30 = the river's water's end,
        /// RiverCourse.EndZ) to where open_water starts (s 100).</summary>
        const float GorgeLotusWaterFrom = 0f, GorgeLotusWaterTo = 101f;     // (2026-11-25: from s 0, was 28: the seam)
        /// <summary>(2026-11-25) The hand-over from the river's water to the gorge's: the lotus sheet is drawn after the
        /// river's water (queue GorgeSeamQueue, the river's is 2990) and fades in over s x .. y (the river's water ends at
        /// s 30 = z 1000, RiverCourse.EndZ), so the river's water's straight end is under a whole sheet of the gorge's.</summary>
        static readonly Vector2 GorgeSeamFadeS = new Vector2(12f, 28f);
        const int GorgeSeamQueue = 2995;
        /// <summary>The veil: the lotus sheet's own water colour hides the bed (none before s x, all y .. z, none after w;
        /// by GorgeSeamVeilK): the river's bed ends at s 30 where the gorge's floor lies lower and darker.</summary>
        static readonly Vector4 GorgeSeamVeilS = new Vector4(8f, 22f, 36f, 64f);
        const float GorgeSeamVeilK = 1f;

        // ---- (2026-11-25, "铺草加密") the props filled in on top of the export's instances (GorgeSceneryMore; GORGE_UNITY §8c).
        // A fixed seed: every rebuild places the same things. Groups, not a scatter (CLAUDE.md 美学: 色团, not 颗粒).
        /// <summary>Seed of every random choice below.</summary>
        const int GorgeMoreSeed = 4517;
        /// <summary>Rule 1: each thin asset (deep only ~0.3 of its width) gets a second plant crossing it: same place, turned
        /// GorgeCrossYaw degrees, GorgeCrossScale as big, moved by up to GorgeCrossShift of its width.</summary>
        const bool GorgeCross = true;
        static readonly string[] GorgeCrossAssets = { "plant_gorge_shrub_low", "plant_gorge_cliff_tree", "plant_gorge_dead_bush" };
        static readonly Vector2 GorgeCrossYaw = new Vector2(70f, 110f), GorgeCrossScale = new Vector2(0.8f, 1f);
        const float GorgeCrossShift = 0.12f;
        /// <summary>Rule 2: companions round each of the export's gorge bushes / trees / dead bushes (GorgeGroupBush.x ..
        /// .y of them: a river rock, a reed clump near water, a smaller low bush) and round a share of its river rocks
        /// (GorgeGroupStoneShare of those at least GorgeGroupStoneMinH m tall: 1 .. GorgeGroupStone.y smaller rocks:
        /// big, middle, small). Companion heights are GorgeGroupSize of the parent's; they stand GorgeGroupSpace x
        /// (parent's + own radius) off it, on the floor collider, never under the water (GorgeGroupWet m below it for
        /// reeds / stones), never on steep sand (normal y under GorgeGroupMinUp), never within GorgeGroupClearLine m (+ own
        /// radius) of the walking line.</summary>
        static readonly Vector2Int GorgeGroupBush = new Vector2Int(1, 3), GorgeGroupStone = new Vector2Int(1, 2);
        const float GorgeGroupStoneShare = 0.35f, GorgeGroupStoneMinH = 0.35f;
        static readonly Vector2 GorgeGroupSize = new Vector2(0.3f, 0.7f), GorgeGroupSpace = new Vector2(0.75f, 1.25f);
        const float GorgeGroupClearLine = 1.5f, GorgeGroupMinUp = 0.7f;
        static readonly Vector3 GorgeGroupWet = new Vector3(0.08f, -0.12f, -0.2f);   // ground over the water by at least: x plants, y reeds, z stones
        /// <summary>Rule 3: the shallows camera's lower third: GorgeFgGroups groups at the water's edge, left and right of
        /// the middle (Lulu and her reflection stay clear: viewport x GorgeFgKeepX), between GorgeFgDist m from the camera.
        /// Each: a big rock (GorgeFgRockH m) with reeds, or a round bush (GorgeFgBushH m) with a low bush. Kept inside
        /// viewport x 0.1 .. 0.9, y 0.08 .. GorgeFgMaxV (not cut by the frame's edge).</summary>
        const int GorgeFgGroups = 3;
        static readonly Vector2 GorgeFgKeepX = new Vector2(0.33f, 0.7f), GorgeFgDist = new Vector2(7f, 26f);
        const float GorgeFgMaxV = 0.36f, GorgeFgRockH = 1.1f, GorgeFgBushH = 1.6f;

        static string GorgeSource()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-gorgeSrc") return a[i + 1];
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "blender_gorge", "unity_export"));
        }

        /// <summary>Only 40_Gorge (and the build list). Batch: -executeMethod Lulu.EditorTools.SceneBuilder.BuildGorgeOnly</summary>
        public static void BuildGorgeOnly()
        {
            GB.Dirs();
            BuildGorge();
            SetBuildList();
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] gorge built");
        }

        [MenuItem("Lulu/Build/40 Gorge")]
        public static void BuildGorge()
        {
            var p = GorgeImportFiles();
            if (p == null) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var m = GorgeAnchor.Matrix(p);
            var root = GB.Group("Gorge");
            root.SetPositionAndRotation(m.GetPosition(), m.rotation);
            Debug.Log($"[Gorge] anchor: position {root.position.ToString("F4")}, yaw {root.eulerAngles.y:F4} deg (river yaw at {GorgeAnchor.RiverZ} {RiverCourse.Yaw(GorgeAnchor.RiverZ):F4})");
            var mats = GorgeMaterials(p);
            GorgeModels(root, mats);
            GorgeLotusWater(p, root, mats["water_lotus"]);
            GorgePropLod.Apply();     // (2026-11-25) the five v2 props' LODs, before they are placed
            GorgeScenery(p, root, mats);
            GorgeLotus(p, root);
            var cards = GorgeCards(p, root, mats["card"]);
            GorgeBounds(p, root);

            var dirGo = new GameObject("GorgeDirector");
            var dir = dirGo.AddComponent<GorgeDirector>();
            dir.root = root; dir.skyMaterial = mats["sky"]; dir.cardRoot = cards;
            dir.paintMaterial = mats["paint"]; dir.waterMaterial = mats["water"];
            // (2026-11-25 §8c) the sandbar's grass blades: chapter 1's tufts (referenced), the gorge's light
            var grGo = new GameObject("GorgeGrass");
            var gr = grGo.AddComponent<GorgeGrass>();
            gr.root = root; gr.groundMaterial = mats["ground"]; gr.bladeMaterial = mats["blade"]; gr.floorLayer = GorgeFloorLayer;
            gr.set = AssetDatabase.LoadAssetAtPath<AlpineFloraSet>("Assets/Lulu/Resources/Alpine/AlpineFloraSet.asset");
            if (gr.set == null) Debug.LogWarning("[Gorge] grass: no AlpineFloraSet: no blades");
            dir.grass = gr;
            var chGo = new GameObject("Chapter4Gorge");
            var ch = chGo.AddComponent<Chapter4Gorge>();
            ch.laneData = GorgeLane.Make(p, root.localToWorldMatrix);
            dir.chapter = ch;
            var ld = ch.laneData;
            Debug.Log($"[Gorge] lane: {ld.centre.Length} points, from {ld.centre[0].ToString("F3")} (river centre at 970: {RiverCourse.Center(GorgeAnchor.RiverZ).ToString("F3")}), aground at {ld.groundAtS:F1} m, walk {ld.walk.Length} points to {ld.walk[ld.walk.Length - 1].ToString("F1")}");

            var cq = p.V4("shots.pool.rot", new Vector4(0, 0, 0, 1));
            Vector3 cp = root.TransformPoint(p.V3("shots.pool.pos", Vector3.zero));
            Vector3 cf = root.rotation * (new Quaternion(cq.x, cq.y, cq.z, cq.w) * Vector3.forward);
            GB.PreviewCamera(cp, cp + cf * 60f);
            GB.Save(scene, SpaceStreamer.Gorge);
            WriteGorgeTuneExample(mats);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] 40_Gorge built");
        }

        // ------------------------------------------------------------------ files

        static AlpineParams GorgeImportFiles()
        {
            string src = GorgeSource();
            GB.Dir(GorgeArt); GB.Dir(GorgeRes); GB.Dir(GorgeMat);
            if (Directory.Exists(src))
            {
                int n = 0;
                foreach (var f in GorgeModelFiles) n += CopyIfChanged(Path.Combine(src, f), GorgeArt + "/" + f);
                n += CopyIfChanged(Path.Combine(src, "gorge_scene.json"), GorgeRes + "/gorge_scene.json");
                Debug.Log($"[Gorge] {n} files copied from {src}");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            else Debug.LogWarning("[Gorge] export folder not found (using what was imported before): " + src);
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(GorgeRes + "/gorge_scene.json");
            if (json == null) { Debug.LogError("[Gorge] no gorge_scene.json"); if (Application.isBatchMode) EditorApplication.Exit(1); return null; }
            var p = new AlpineParams();
            p.LoadJson(json.text, false);
            Debug.Log($"[Gorge] gorge_scene.json: {p.num.Count} numbers, format {p.S("format", "?")}, trial {p.F("trial", 0f)}");
            return p;
        }

        // ------------------------------------------------------------------ materials

        static Material GorgeMaterial(string name, string shader)
        {
            string path = GorgeMat + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("[Gorge] shader not found: " + shader); sh = Shader.Find("Universal Render Pipeline/Unlit"); }
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>(2026-11-25) Every _Strata* property back to its shader default (the shader's Properties block is where
        /// the strata's values live; a material made before keeps old numbers otherwise).</summary>
        static void StrataDefaults(Material m) => PropDefaults(m, "_Strata");
        /// <summary>(2026-11-25) every property starting with one of the prefixes back to the shader's default (so the
        /// defaults live in the shader's Properties: the night's _NS*, _Night*, _Heap*, _NMist*)</summary>
        static void PropDefaults(Material m, params string[] prefixes)
        {
            var sh = m.shader;
            for (int i = 0; i < sh.GetPropertyCount(); i++)
            {
                string n = sh.GetPropertyName(i);
                bool hit = false;
                foreach (var pf in prefixes) if (n.StartsWith(pf)) { hit = true; break; }
                if (!hit) continue;
                switch (sh.GetPropertyType(i))
                {
                    case UnityEngine.Rendering.ShaderPropertyType.Vector: m.SetVector(n, sh.GetPropertyDefaultVectorValue(i)); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Color: m.SetColor(n, sh.GetPropertyDefaultVectorValue(i)); break;
                    case UnityEngine.Rendering.ShaderPropertyType.Float:
                    case UnityEngine.Rendering.ShaderPropertyType.Range: m.SetFloat(n, sh.GetPropertyDefaultFloatValue(i)); break;
                }
            }
        }

        static Color Srgb3(AlpineParams p, string key, Color def) { var v = p.Arr(key, new[] { def.r, def.g, def.b }); return new Color(v[0], v[1], v[2], 1f); }
        static Vector4 Vec(AlpineParams p, string key, Vector4 def) => p.V4(key, def);

        /// <summary>A 1 x N linear ramp along s from profiles.&lt;key&gt; (each entry [r, g, b]; a missing entry repeats the last).</summary>
        static Texture2D GorgeRamp(AlpineParams p, string key, string name)
        {
            int n = (int)p.F("profiles.n", 0f);
            if (n <= 0) n = (int)p.F("profiles." + key + ".count", 1f);
            var tex = new Texture2D(Mathf.Max(n, 1), 1, TextureFormat.RGBAHalf, false, true) { name = name, wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[Mathf.Max(n, 1)];
            Color last = new Color(0.5f, 0.5f, 0.5f, 1f);
            for (int i = 0; i < n; i++)
            {
                var v = p.Arr("profiles." + key + "." + i, null);
                if (v != null && v.Length >= 3) last = new Color(v[0], v[1], v[2], 1f);
                px[i] = last;
            }
            tex.SetPixels(px);
            tex.Apply(false, false);
            string path = GorgeArt + "/" + name + ".asset";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        /// <summary>(round 2) The canyon's shape along s for the shaders' sky share (Gorge.hlsl GZCanyon): R = profiles.top,
        /// G = profiles.base, B = profiles.hw (metres), 1 x N like the colour ramps.</summary>
        static Texture2D GorgeCanyonRamp(AlpineParams p)
        {
            int n = Mathf.Max((int)p.F("profiles.n", 1f), 1);
            var top = p.Arr("profiles.top", new float[] { 100f }); var bas = p.Arr("profiles.base", new float[] { 0f }); var hw = p.Arr("profiles.hw", new float[] { 50f });
            var tex = new Texture2D(n, 1, TextureFormat.RGBAHalf, false, true) { name = "gorge_canyon_ramp", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color[n];
            for (int i = 0; i < n; i++)
                px[i] = new Color(top[Mathf.Min(i, top.Length - 1)], bas[Mathf.Min(i, bas.Length - 1)], hw[Mathf.Min(i, hw.Length - 1)], 1f);
            tex.SetPixels(px);
            tex.Apply(false, false);
            string path = GorgeArt + "/gorge_canyon_ramp.asset";
            if (AssetDatabase.LoadAssetAtPath<Texture2D>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(tex, path);
            return tex;
        }

        static Dictionary<string, Material> GorgeMaterials(AlpineParams p)
        {
            var d = new Dictionary<string, Material>();
            var rockRamp = GorgeRamp(p, "rock_colour_linear", "gorge_rock_ramp");
            var sandRamp = GorgeRamp(p, "sand_colour_linear", "gorge_sand_ramp");
            var canyonRamp = GorgeCanyonRamp(p);
            var rampS = new Vector4(p.F("profiles.s0", -330f), p.F("profiles.ds", 2f), p.F("profiles.n", 1166f), 0f);
            string R = "materials.rock.";
            void Rock(Material m, float kind)
            {
                m.SetTexture("_RockRamp", rockRamp); m.SetTexture("_SandRamp", sandRamp); m.SetVector("_RampS", rampS);
                m.SetTexture("_CanyonRamp", canyonRamp); m.SetFloat("_Canyon", 1f);
                m.SetVector("_Crease", new Vector4(0.42f, 0.03f, 1f, 0f));
                m.SetFloat("_Kind", kind);
                m.SetFloat("_PatchSize", p.F(R + "ROCK_PATCH", 70f)); m.SetFloat("_PatchVar", p.F(R + "ROCK_VAR", 0.7f)); m.SetFloat("_PatchDark", p.F(R + "ROCK_DARK", 0.78f));
                m.SetFloat("_Streak", p.F(R + "ROCK_STREAK", 0.35f)); m.SetFloat("_StreakSize", p.F(R + "ROCK_STREAK_SIZE", 18f)); m.SetFloat("_StreakDark", p.F(R + "ROCK_STREAK_DARK", 0.85f));
                m.SetFloat("_Slab", p.F(R + "SLAB", 1f));
                m.SetFloat("_Brush", p.F(R + "BRUSH", 1f)); m.SetFloat("_BrushLen", p.F(R + "BRUSH_LEN", 16f)); m.SetFloat("_BrushW", p.F(R + "BRUSH_W", 2.2f));
                m.SetFloat("_BrushEdge", p.F(R + "BRUSH_EDGE", 0.008f)); m.SetFloat("_BrushValue", p.F(R + "BRUSH_VALUE", 0.22f)); m.SetFloat("_BrushHue", p.F(R + "BRUSH_HUE", 0.6f));
                m.SetVector("_BrushWarm", Vec(p, R + "BRUSH_WARM", new Vector4(1.06f, 0.98f, 0.9f, 1f))); m.SetVector("_BrushCool", Vec(p, R + "BRUSH_COOL", new Vector4(0.92f, 0.94f, 1.06f, 1f)));
                m.SetVector("_BrushFade", Vec(p, R + "BRUSH_FADE", new Vector4(60f, 260f, 0, 0)));
                m.SetFloat("_Recess", p.F(R + "RECESS", 0.65f)); m.SetVector("_RecessRange", Vec(p, R + "RECESS_RANGE", new Vector4(0, 7, 0, 0)));
                m.SetVector("_RecessTint", Vec(p, R + "RECESS_TINT", new Vector4(0.8f, 0.82f, 0.95f, 1f))); m.SetFloat("_RecessUnder", p.F(R + "RECESS_UNDER", 0.5f));
                for (int j = 0; j < 3; j++) m.SetVector("_Joint" + j, Vec(p, R + "JOINTS." + j, new Vector4(0, 50, 0, 0)));
                m.SetFloat("_JointWidth", p.F(R + "JOINT_WIDTH", 0.6f)); m.SetFloat("_JointDark", p.F(R + "JOINT_DARK", 0.38f));
                m.SetVector("_JointTint", Vec(p, R + "JOINT_TINT", new Vector4(0.86f, 0.88f, 1f, 1f))); m.SetFloat("_JointWarp", p.F(R + "JOINT_WARP", 0.05f));
                m.SetVector("_JointSeg", new Vector4(p.F(R + "JOINT_SEG_LEN", 45f), p.F(R + "JOINT_SEG_CUT", 0.42f), 0, 0));
                m.SetVector("_JointSteep", Vec(p, R + "JOINT_STEEP", new Vector4(0.7f, 0.4f, 0, 0))); m.SetVector("_JointFade", Vec(p, R + "JOINT_FADE", new Vector4(80, 450, 0, 0)));
                m.SetVector("_JointS", Vec(p, R + "JOINT_S", new Vector4(300, 600, 0.6f, 0))); m.SetFloat("_JointFree", p.F(R + "JOINT_FREE", 0.3f)); m.SetFloat("_JointSeed", p.F(R + "JOINT_SEED", 3f));
                m.SetFloat("_MossCover", p.F(R + "MOSS_COVER", 0.1f)); m.SetFloat("_MossEdgeSoft", p.F(R + "MOSS_EDGE_SOFT", 0.03f)); m.SetFloat("_MossEdge", p.F(R + "MOSS_EDGE", 0.6f));
                m.SetVector("_MossNZ", Vec(p, R + "MOSS_NZ", new Vector4(0.12f, 0.45f, 0, 0))); m.SetVector("_MossH", Vec(p, R + "MOSS_H", new Vector4(45, 105, 0, 0)));
                m.SetVector("_MossS", Vec(p, R + "MOSS_S", new Vector4(285, 338, 0, 0))); m.SetFloat("_MossCleft", p.F(R + "MOSS_CLEFT", 0.9f));
                m.SetVector("_MossCleftRange", Vec(p, R + "MOSS_CLEFT_RANGE", new Vector4(2.5f, 6f, 0, 0)));
                m.SetVector("_MossMass", new Vector4(p.F(R + "MOSS_MASS_SIZE", 15f), p.F(R + "MOSS_MASS_STRETCH", 0.45f), p.F(R + "MOSS_CUT", 0.42f), 0));
                m.SetVector("_MossRag", new Vector4(p.F(R + "MOSS_RAG", 0.2f), p.F(R + "MOSS_RAG_SIZE", 2.5f), 0, 0)); m.SetFloat("_MossTone", p.F(R + "MOSS_TONE_SIZE", 4f));
                m.SetColor("_MossColour", Srgb3(p, R + "MOSS_COLOUR", new Color(0.56f, 0.6f, 0.14f))); m.SetColor("_MossDark", Srgb3(p, R + "MOSS_DARK", new Color(0.3f, 0.46f, 0.18f)));
                m.SetVector("_SandNZ", Vec(p, R + "SAND_NZ", new Vector4(0.55f, 0.85f, 0, 0))); m.SetVector("_SandS", Vec(p, R + "SAND_LEDGE_S", new Vector4(280, 480, 0, 0)));
                m.SetFloat("_ClipOn", kind < 0.5f ? 1f : 0f);
                if (kind > 0.5f) { m.SetFloat("_Moss", 0f); m.SetFloat("_Joint", 0f); }
                // (round 2: the lead's tuning on shallows, 2026-11-25, over the JSON's values: less moss, quieter strokes with
                // softer edges; Tools/gorge/gorge_tune.json)
                m.SetFloat("_MossCover", 0.34f); m.SetFloat("_BrushValue", 0.14f); m.SetFloat("_BrushEdge", 0.03f);
                // (2026-11-25) the strokes on Blender's own noise (Perlin fBm, BRUSH_DETAIL)
                m.SetFloat("_BrushNoise", 1f); m.SetFloat("_BrushDetail", p.F(R + "BRUSH_DETAIL", 1.5f));
                if (kind > 1.5f) m.SetVector("_Tint", Vec(p, R + "PEAK_TINT", new Vector4(0.92f, 0.92f, 1f, 1f)));
                // (2026-11-25) the strata (chapter 1's wall_rock.py; Gorge.hlsl GZStrataEval): the walls at the shader's
                // defaults; the back walls (0.5-1 km) and the peak ranks coarser, as chapter 1's farther walls read
                StrataDefaults(m);
                PropDefaults(m, "_NightStrata", "_NightLift");
                m.SetFloat("_Strata", 1f);
                if (kind > 0.5f)
                {
                    float k = kind > 1.5f ? 2.6f : 1.7f;
                    m.SetVector("_StrataStep", new Vector4(13f * k, 3.2f * k, 0, 0));
                    m.SetVector("_StrataAmp", new Vector4(2.6f * k, 0.7f * k, 0, 0));
                    m.SetFloat("_StrataLipMin", 0.5f * k);
                    m.SetVector("_StrataGully", new Vector4(24f * k, 220f * k, 0.86f, 1.8f * k));
                    m.SetVector("_StrataButtress", new Vector4(70f * k, 260f * k, 2.5f * k, 0));
                    m.SetVector("_StrataWarp", new Vector4(4f * k, 70f * k, 0.35f, 0));
                    m.SetVector("_StrataLine", new Vector4(0.4f, 0.12f * k, 2f, 0));
                    m.SetVector("_StrataShadow", new Vector4(1f, 4f, 0.25f * k, 0));
                }
                EditorUtility.SetDirty(m);
            }
            Rock(d["rock"] = GorgeMaterial("gorge_rock", "Lulu/GorgeRock"), 0f);
            Rock(d["rock_back"] = GorgeMaterial("gorge_rock_back", "Lulu/GorgeRock"), 1f);
            Rock(d["rock_peak"] = GorgeMaterial("gorge_rock_peak", "Lulu/GorgeRock"), 2f);
            d["rock_peak"].SetFloat("_ShadowK", 0f);

            string G = "materials.ground.", L = "look.";
            var g = d["ground"] = GorgeMaterial("gorge_ground", "Lulu/GorgeGround");
            g.SetTexture("_SandRamp", sandRamp); g.SetVector("_RampS", rampS);
            g.SetTexture("_CanyonRamp", canyonRamp); g.SetFloat("_Canyon", 1f);
            PropDefaults(g, "_NS", "_NightSand");       // (2026-11-25 §8f: the night sand at the shader's defaults, Blender's values)
            g.SetFloat("_Patch", p.F(G + "GROUND_VARIATION", 0.6f)); g.SetFloat("_PatchScale", p.F(G + "SAND_PATCH_SCALE", 0.09f)); g.SetFloat("_SandDark", p.F(G + "SAND_DARK", 0.74f));
            g.SetFloat("_WetDark", p.F(G + "WET_DARK", 0.2f));
            g.SetColor("_FloorMossColour", Srgb3(p, G + "FLOOR_MOSS_COLOUR", new Color(0.3f, 0.38f, 0.17f))); g.SetFloat("_FloorMossCut", p.F(G + "FLOOR_MOSS_CUT", 0.42f));
            var gs = p.Arr(L + "SC_GRASS_S", new[] { 150f, 165f, 268f, 298f, 322f });
            g.SetVector("_GrassS", new Vector4(gs[0], gs[1], gs[2], gs[3])); g.SetFloat("_GrassGone", gs.Length > 4 ? gs[4] : 322f);
            g.SetFloat("_Grass", p.F(L + "SC_GRASS", 1f)); g.SetVector("_GrassAbove", Vec(p, L + "SC_GRASS_ABOVE", new Vector4(0.18f, 0.5f, 0, 0)));
            g.SetFloat("_GrassPatch", p.F(L + "SC_GRASS_PATCH", 26f)); g.SetFloat("_GrassSlope", p.F(L + "SC_GRASS_SLOPE", 0.15f));
            g.SetVector("_GrassRag", Vec(p, L + "SC_GRASS_RAG", new Vector4(0.3f, 1.6f, 0, 0))); g.SetFloat("_GrassCut", p.F(L + "SC_GRASS_CUT", 0.54f));
            g.SetFloat("_GrassToneSize", p.F(L + "SC_GRASS_TONE_SIZE", 9f));
            g.SetFloat("_GrassCut", 0.6f);          // (round 2: the lead's tuning, over SC_GRASS_CUT 0.54)
            g.SetColor("_GrassDark", Srgb3(p, L + "SC_GRASS_TONES.0", new Color(0.16f, 0.3f, 0.2f))); g.SetColor("_GrassMid", Srgb3(p, L + "SC_GRASS_TONES.1", new Color(0.4f, 0.54f, 0.18f)));
            g.SetColor("_GrassLight", Srgb3(p, L + "SC_GRASS_TONES.2", new Color(0.7f, 0.72f, 0.28f))); g.SetColor("_GrassDry", Srgb3(p, L + "SC_GRASS_DRY", new Color(0.72f, 0.62f, 0.4f)));
            var bg = p.Arr("materials.far_and_clouds.SC_BRUSH_GRASS", new[] { 4.5f, 1.2f, 0.18f, 0.5f, 0.01f });
            var bs = p.Arr("materials.far_and_clouds.SC_BRUSH_SAND", new[] { 7f, 2.2f, 0.04f, 0.5f, 0.012f });
            g.SetVector("_BrushGrass", new Vector4(bg[0], bg[1], bg[2], bg[3])); g.SetVector("_BrushSand", new Vector4(bs[0], bs[1], bs[2], bs[3]));
            g.SetVector("_BrushFade", Vec(p, "materials.far_and_clouds.SC_BRUSH_GROUND_FADE", new Vector4(50, 220, 0, 0)));
            g.SetFloat("_WaterY", p.F("anchor.water_y", 0f));
            EditorUtility.SetDirty(g);

            string W = "materials.water.";
            var w = d["water"] = GorgeMaterial("gorge_water", "Lulu/GorgeWater");
            w.SetColor("_StreamTint", Srgb3(p, W + "WATER_TINT", new Color(0.8f, 0.95f, 0.9f))); w.SetColor("_StreamDeep", Srgb3(p, W + "WATER_DEEP", new Color(0.2f, 0.64f, 0.52f)));
            w.SetFloat("_StreamClear", p.F(W + "WATER_CLEAR_DEPTH", 3f)); w.SetFloat("_StreamOpaque", p.F(W + "WATER_OPAQUE", 0.8f)); w.SetFloat("_StreamGloss", p.F(W + "WATER_GLOSS", 0.3f));
            w.SetColor("_OpenTint", Srgb3(p, W + "SC_WATER_TINT", new Color(0.95f, 0.97f, 0.9f))); w.SetColor("_OpenDeep", Srgb3(p, W + "SC_WATER_DEEP", new Color(0.34f, 0.62f, 0.62f)));
            w.SetFloat("_OpenClear", p.F(W + "SC_WATER_CLEAR", 1.4f)); w.SetFloat("_OpenOpaque", p.F(W + "SC_WATER_OPAQUE", 0.6f));
            w.SetVector("_OpenRefl", Vec(p, W + "SC_WATER_REFL", new Vector4(0.3f, 1f, 0, 0))); w.SetFloat("_Fresnel", p.F(W + "SC_WATER_FRESNEL", 0.55f));
            w.SetVector("_LotusS", Vec(p, W + "LOTUS_WATER_S", new Vector4(55, 110, 0, 0))); w.SetVector("_OpenS", Vec(p, W + "SC_WATER_S", new Vector4(150, 175, 0, 0)));
            w.SetColor("_NightDeep", Srgb3(p, W + "WATER_NIGHT_DEEP", new Color(0.016f, 0.018f, 0.09f))); w.SetFloat("_NightRefl", p.F(W + "night_reflect", 0.38f));
            w.SetFloat("_Ripple", 0.005f);          // (0.04 bent the mirrored walls into waves: the Blender water is calm; 0.005 the lead's)
            w.SetFloat("_ReflTexOn", 1f);           // (2026-11-25: the planar mirror, GorgeReflection)
            w.SetVector("_FadeInS", new Vector4(-1000f, -999f, 0f, 0f));
            w.SetVector("_ReflTexS", new Vector4(270f, 290f, 0f, 0f));
            w.renderQueue = -1;
            EditorUtility.SetDirty(w);
            // (2026-11-25, the seam at the river's end) the lotus zone's sheet: the same water, but drawn AFTER the river's
            // own water (Lulu/Water, Transparent-10, which writes over whatever is under it) and from s 0, fading in over
            // the river's last metres (GorgeSeamFadeS), so the river's water ends under it unseen. Tuned with the open
            // water's keys (mat.gorge_water.* reaches it too, GorgeDirector) or its own (mat.gorge_water_lotus.*).
            var wl = d["water_lotus"] = GorgeMaterial("gorge_water_lotus", "Lulu/GorgeWater");
            wl.CopyPropertiesFromMaterial(w);
            wl.SetVector("_FadeInS", new Vector4(GorgeSeamFadeS.x, GorgeSeamFadeS.y, 0f, 0f));
            // the river's bed and the gorge's floor meet under it at different heights and colours: the water's own body
            // hides the bed over the hand-over, and lets it show again by s 64
            wl.SetVector("_VeilS", GorgeSeamVeilS); wl.SetFloat("_VeilK", GorgeSeamVeilK);
            wl.renderQueue = GorgeSeamQueue;
            EditorUtility.SetDirty(wl);

            string FC = "materials.far_and_clouds.";
            var bf = p.Arr(FC + "SC_BRUSH_FAR", new[] { 170f, 45f, 0.16f, 0.6f, 0.01f });
            int nm = (int)p.F("far.massifs.count", 0f);
            for (int i = 0; i < nm; i++)
            {
                string nmn = p.S("far.massifs." + i + ".name", "massif_" + i);
                var f = d["far:" + nmn] = GorgeMaterial("gorge_far_" + nmn, "Lulu/GorgeFar");
                f.SetColor("_Colour", Srgb3(p, FC + "SC_FAR_COLOUR", new Color(0.66f, 0.6f, 0.6f)));
                f.SetFloat("_Var", p.F(FC + "SC_FAR_VAR", 0.1f)); f.SetFloat("_Form", p.F(FC + "SC_FAR_FORM", 1f));
                f.SetVector("_FormTint", Vec(p, FC + "SC_FAR_FORM_TINT", new Vector4(0.3f, 0.32f, 0.62f, 1f))); f.SetFloat("_FormPull", p.F(FC + "SC_FAR_FORM_PULL", 0.15f));
                f.SetVector("_Brush", new Vector4(bf[0], bf[1], bf[2], bf[3]));
                f.SetFloat("_HazeNear", p.F(FC + "SC_FAR_HAZE_NEAR", 0.28f)); f.SetVector("_HazeFar", Vec(p, FC + "SC_FAR_HAZE", new Vector4(2000, 4000, 0.7f, 0)));
                f.SetVector("_HazeFoot", Vec(p, FC + "SC_FAR_HAZE_FOOT", new Vector4(0.35f, 320f, 0, 0))); f.SetFloat("_HazeValue", p.F(FC + "SC_FAR_HAZE_VALUE", 0.76f));
                bool night = nmn.StartsWith("night_ridge");
                f.SetFloat("_Night", night ? 1f : 0f);
                f.SetFloat("_Melt", p.F("far.massifs." + i + ".fade_into_horizon", 0f));
                if (night) f.SetColor("_Colour", Srgb3(p, FC + "SC_NRIDGE_COLOUR", new Color(0.34f, 0.38f, 0.7f)));
                StrataDefaults(f);
                f.SetFloat("_Strata", night ? 0f : 1f);     // (2026-11-25: chapter 1's layered rock on the far peaks; not on sand)
                EditorUtility.SetDirty(f);
            }

            var pl = d["prop_plant"] = GorgeMaterial("gorge_prop_plant", "Lulu/GorgeProp");
            pl.SetFloat("_Plant", 1f); pl.SetFloat("_Cull", (float)CullMode.Off); pl.SetFloat("_Trans", p.F(L + "SC_VEG_TRANS", 0.22f));
            pl.SetColor("_DryColour", Srgb3(p, L + "SC_VEG_OLIVE", new Color(0.62f, 0.58f, 0.3f)));
            var st = d["prop_stone"] = GorgeMaterial("gorge_prop_stone", "Lulu/GorgeProp");
            st.SetFloat("_Plant", 0f); st.SetFloat("_Cull", (float)CullMode.Back); st.SetFloat("_Trans", 0f);
            // (2026-11-25, "地上的元素还是看起来很低面": GORGE_UNITY §8b) round foliage normals and the baked light pulled flat;
            // stones only a little (their own edges are their form)
            pl.SetFloat("_NormalSphere", 0.5f); pl.SetFloat("_OwnFlat", 0.4f); pl.SetFloat("_Wrap", 0.4f);
            st.SetFloat("_NormalSphere", 0.25f); st.SetFloat("_OwnFlat", 0.25f); st.SetFloat("_Rag", 0f);
            EditorUtility.SetDirty(pl); EditorUtility.SetDirty(st);

            d["blade"] = GorgeMaterial("gorge_grass_blade", "Lulu/GorgeBlade");      // (2026-11-25 §8c: every number is a global)
            d["sky"] = GorgeMaterial("gorge_sky", "Lulu/GorgeSky");
            var cd = d["card"] = GorgeMaterial("gorge_card", "Lulu/GorgeCard");
            cd.enableInstancing = false;
            // (2026-11-25) the cards as Blender's cloud_material(): its colours and shapes from materials.far_and_clouds
            cd.SetFloat("_Air", 0f);
            cd.SetFloat("_CloudLit", p.F(FC + "SC_CLOUD_LIT", 2.2f)); cd.SetFloat("_CloudSun", p.F(FC + "SC_CLOUD_SUN", 0.55f));
            cd.SetFloat("_CloudShade", p.F(FC + "SC_CLOUD_SHADE", 0.5f)); cd.SetFloat("_CloudShadeWarm", p.F(FC + "SC_CLOUD_SHADE_WARM", 0.2f));
            cd.SetFloat("_CumulusShade", p.F(FC + "SC_CUMULUS_SHADE", 1.2f));
            cd.SetVector("_GMist", new Vector4(p.F(FC + "SC_GMIST_LIT", 0.6f), p.F(FC + "SC_GMIST_OPA", 0.4f), p.F(FC + "SC_GMIST_TOP", 0.55f), p.F(FC + "SC_GMIST_VALUE", 1.05f)));
            cd.SetFloat("_SkyWarp", p.F(FC + "SC_SKYC_WARP", 0.22f)); cd.SetFloat("_SkyTatter", p.F(FC + "SC_SKYC_TATTER", 0.7f));
            cd.SetFloat("_SkyEdge", p.F(FC + "SC_SKYC_EDGE", 0.2f)); cd.SetFloat("_SkyBrush", p.F(FC + "SC_SKYC_BRUSH", 0.35f));
            var bands = p.Arr(FC + "SC_SKYC_BANDS", new[] { 0.32f, 0.58f });
            cd.SetVector("_SkyBands", new Vector4(bands[0], bands.Length > 1 ? bands[1] : 0.58f, p.F(FC + "SC_SKYC_MID", 0.5f), 0.02f));
            var dt = p.Arr(FC + "SC_SKYC_DUSK_T", new[] { 0.35f, 0.45f });
            cd.SetVector("_SkyDuskT", new Vector4(dt[0], dt.Length > 1 ? dt[1] : 0.45f, 0, 0));
            cd.SetColor("_SkyDuskShade", Srgb3(p, FC + "SC_SKYC_DUSK_SHADE", new Color(0.45f, 0.36f, 0.62f)));
            cd.SetColor("_SkyDuskLit", Srgb3(p, FC + "SC_SKYC_DUSK_LIT", new Color(1f, 0.72f, 0.62f)));
            cd.SetFloat("_SkyDuskK", p.F(FC + "SC_SKYC_DUSK_K", 0.9f));
            cd.SetFloat("_BankSoft", p.F(FC + "SC_CLOUD_SOFT", 0.05f)); cd.SetFloat("_BankBillow", p.F(FC + "SC_CLOUD_BILLOW", 0.24f));
            cd.SetFloat("_BankLump", p.F(FC + "SC_CLOUD_LUMP", 0.3f)); cd.SetFloat("_BankDepth", p.F(FC + "SC_CLOUD_DEPTH", 0.55f));
            // (2026-11-25, §8f) the night: the saddle's mist, the heaps (Blender's own colours; the strengths are the shader's)
            PropDefaults(cd, "_Heap", "_NMist");
            cd.SetColor("_NMistCol", Srgb3(p, FC + "SC_NMIST_COLOUR", new Color(0.48f, 0.58f, 1f)));
            cd.SetFloat("_NMistK", p.F(FC + "SC_NMIST_K", 0.14f));
            cd.SetColor("_HeapLit", Srgb3(p, L + "SC_VCLOUD_LIT", new Color(0.55f, 0.65f, 1f)));
            cd.SetColor("_HeapBody", Srgb3(p, FC + "SC_NCLOUD_BODY", new Color(0.12f, 0.15f, 0.38f)));
            cd.SetColor("_HeapRim", Srgb3(p, FC + "SC_NCLOUD_RIM", new Color(0.48f, 0.58f, 0.92f)));
            EditorUtility.SetDirty(cd);
            // (2026-11-25) the painting filter (GorgePaint): a material so Hidden/Lulu/GorgePaint is in the build
            d["paint"] = GorgeMaterial("gorge_paint", "Hidden/Lulu/GorgePaint");
            d["paint"].enableInstancing = false;
            AssetDatabase.SaveAssets();
            return d;
        }

        // ------------------------------------------------------------------ the models

        static void GorgeModels(Transform root, Dictionary<string, Material> mats)
        {
            var stem = AssetDatabase.LoadAssetAtPath<Material>("Assets/Lulu/Resources/Materials/River/stem.mat");
            int count = 0;
            foreach (var file in GorgeModelFiles)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(GorgeArt + "/" + file);
                if (model == null) { Debug.LogError("[Gorge] not imported: " + file); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
                go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string n = r.gameObject.name;
                    if (r.transform.localPosition != Vector3.zero || r.transform.localRotation != Quaternion.identity)
                        Debug.LogWarning($"[Gorge] {n} has a transform under its model: {r.transform.localPosition} {r.transform.localEulerAngles} (FORMAT §6 expects none)");
                    Material m = null;
                    var cast = ShadowCastingMode.On;
                    if (file == "floor_collider.fbx")
                    {
                        var mf = r.GetComponent<MeshFilter>();
                        var mc = r.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                        r.gameObject.layer = GorgeFloorLayer;
                        r.enabled = false;
                        continue;
                    }
                    if (n.StartsWith("wall_") || n == "boulders") m = mats["rock"];
                    else if (n.StartsWith("backwall") || n.StartsWith("upland")) m = mats["rock_back"];
                    else if (n.StartsWith("peaks")) { m = mats["rock_peak"]; cast = ShadowCastingMode.Off; }
                    else if (n.StartsWith("floor")) m = mats["ground"];
                    else if (n.StartsWith("massif") || n.StartsWith("night_ridge")) { mats.TryGetValue("far:" + n, out m); cast = ShadowCastingMode.Off; }
                    else if (n == "open_water" || n == "thread") { m = mats["water"]; cast = ShadowCastingMode.Off; }
                    else if (n == "lotus_stems") { m = stem; }
                    else if (n == "lotus_pads") { r.enabled = false; continue; }      // (the pads are prefab instances: GorgeLotus)
                    if (m == null) { Debug.LogWarning("[Gorge] no material for " + n + " (" + file + ")"); continue; }
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < arr.Length; i++) arr[i] = m;
                    r.sharedMaterials = arr;
                    r.shadowCastingMode = cast;
                    r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    count++;
                }
            }
            Debug.Log($"[Gorge] {count} pieces with materials");
        }

        /// <summary>The lotus zone's water (FORMAT §5.11: no mesh, a flat sheet at water_y between outline_left / right),
        /// from GorgeLotusWaterFrom to GorgeLotusWaterTo, with UV1 = (s, depth on the line) as the open water's.</summary>
        static void GorgeLotusWater(AlpineParams p, Transform root, Material water)
        {
            int n = (int)p.F("lotus_water.outline_left.count", 0f);
            float wy = p.F("lotus_water.water_y", 0f);
            float s0 = p.F("lotus_water.s_range.0", -330f);
            var route = new GorgeRoute(p);
            var verts = new List<Vector3>(); var uv0 = new List<Vector2>(); var uv1 = new List<Vector2>(); var tris = new List<int>();
            const int across = 16;
            for (int i = 0; i < n; i++)
            {
                // (the outline is every 5 m of s from s_range[0])
                float s = s0 + 5f * i;
                if (s < GorgeLotusWaterFrom - 4.99f || s > GorgeLotusWaterTo + 4.99f) continue;
                Vector3 l = p.V3("lotus_water.outline_left." + i, Vector3.zero), r = p.V3("lotus_water.outline_right." + i, Vector3.zero);
                float depth = Mathf.Max(wy - route.At(s).y, 0.05f);
                int row = verts.Count;
                for (int k = 0; k <= across; k++)
                {
                    Vector3 v = Vector3.Lerp(l, r, k / (float)across); v.y = wy;
                    verts.Add(v); uv0.Add(new Vector2(v.x, v.z)); uv1.Add(new Vector2(s, depth));
                }
                if (row > 0)
                    for (int k = 0; k < across; k++)
                    {
                        int a = row - (across + 1) + k, b = a + 1, c = row + k, dd = c + 1;
                        // (counter-clockwise seen from above = facing up in Unity's left-handed winding: a, c, b)
                        tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(dd);
                    }
            }
            if (verts.Count < 4) { Debug.LogWarning("[Gorge] no lotus water rows"); return; }
            var mesh = new Mesh { name = "gorge_lotus_water", indexFormat = IndexFormat.UInt32 };
            mesh.SetVertices(verts); mesh.SetUVs(0, uv0); mesh.SetUVs(1, uv1); mesh.SetTriangles(tris, 0);
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            // facing up whatever the winding came out as
            var nrm = mesh.normals;
            if (nrm.Length > 0 && nrm[0].y < 0f) { tris.Reverse(); mesh.SetTriangles(tris, 0); mesh.RecalculateNormals(); }
            string path = GorgeArt + "/gorge_lotus_water.asset";
            if (AssetDatabase.LoadAssetAtPath<Mesh>(path) != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject("lotus_water");
            go.transform.SetParent(root, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = water; mr.shadowCastingMode = ShadowCastingMode.Off;
            mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            Debug.Log($"[Gorge] lotus water: {verts.Count} vertices, s {GorgeLotusWaterFrom}..{GorgeLotusWaterTo}");
        }

        // ------------------------------------------------------------------ instances (Prefabs only, CLAUDE.md §5)

        static GameObject Place(GameObject prefab, Transform parent, AlpineParams p, string k)
        {
            var go = (GameObject)PrefabUtility.InstantiatePrefab(prefab, parent);
            var q = p.V4(k + "rot", new Vector4(0, 0, 0, 1));
            go.transform.localPosition = p.V3(k + "pos", Vector3.zero);
            go.transform.localRotation = new Quaternion(q.x, q.y, q.z, q.w);
            go.transform.localScale = Vector3.one * p.F(k + "scale", 1f);
            return go;
        }

        static void GorgeScenery(AlpineParams p, Transform root, Dictionary<string, Material> mats)
        {
            var group = GB.Group("Scenery", root);
            int n = (int)p.F("scenery_instances.count", 0f);
            var skipped = new Dictionary<string, int>();
            var cache = new Dictionary<string, GameObject>();
            int made = 0;
            for (int i = 0; i < n; i++)
            {
                string k = "scenery_instances." + i + ".";
                string path = p.S(k + "prefab", "");
                string asset = p.S(k + "asset", "?");
                // (round 2) the alpine assets the export had no Unity prefab for (prefab null): made since, under their own id
                if (string.IsNullOrEmpty(path) && File.Exists(AssetTool.PrefabPath(asset))) path = AssetTool.PrefabPath(asset);
                if (string.IsNullOrEmpty(path)) { skipped[asset] = skipped.TryGetValue(asset, out int c) ? c + 1 : 1; continue; }
                if (!cache.TryGetValue(path, out var prefab)) cache[path] = prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                if (prefab == null) { skipped[asset + " (prefab missing)"] = skipped.TryGetValue(asset + " (prefab missing)", out int c) ? c + 1 : 1; continue; }
                var go = Place(prefab, group, p, k);
                string kind = p.S(k + "kind", "");
                bool stone = kind == "stone" || kind == "boulder" || kind == "fgstone";
                var mat = stone ? mats["prop_stone"] : mats["prop_plant"];
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int j = 0; j < arr.Length; j++) arr[j] = mat;
                    r.sharedMaterials = arr;
                    r.shadowCastingMode = r.name.Contains("_lodmesh_2") && !GorgePropLod.FarShadows ? ShadowCastingMode.Off : ShadowCastingMode.On; r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                var tint = go.AddComponent<GorgePropTint>();
                var col = p.Arr(k + "colour", new[] { 0f, 0f, 0f, 1f });
                tint.colour = new Color(col[0], col.Length > 1 ? col[1] : 0f, col.Length > 2 ? col[2] : 0f, col.Length > 3 ? col[3] : 1f);
                tint.height = p.F(k + "height_m", 1f);
                string so = p.S(k + "shot_only", "");
                if (!string.IsNullOrEmpty(so)) go.name += "_shot_" + so;
                made++;
            }
            var sb = new StringBuilder();
            foreach (var kv in skipped) sb.Append(kv.Key).Append(' ').Append(kv.Value).Append(", ");
            Debug.Log($"[Gorge] scenery: {made} prefab instances; skipped (no Unity prefab): {sb}");
            GorgeSceneryMore(p, root, group, mats);
        }

        // ------------------------------------------------------------------ (2026-11-25) more props, in groups

        class MoreParent { public string asset, kind; public Vector3 lp; public float h, r, s; public Color colour; }

        static void GorgeSceneryMore(AlpineParams p, Transform root, Transform group, Dictionary<string, Material> mats)
        {
            Physics.SyncTransforms();
            var rnd = new System.Random(GorgeMoreSeed);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            var route = new GorgeRoute(p);
            float waterY = p.F("anchor.water_y", 0f);
            var prefabs = new Dictionary<string, GameObject>();
            var baseH = new Dictionary<string, float>();
            var baseR = new Dictionary<string, float>();
            GameObject Prefab(string asset)
            {
                if (prefabs.TryGetValue(asset, out var pf)) return pf;
                pf = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath(asset));
                prefabs[asset] = pf;
                if (pf != null)
                {
                    var tmp = (GameObject)PrefabUtility.InstantiatePrefab(pf);
                    tmp.transform.position = Vector3.zero; tmp.transform.rotation = Quaternion.identity; tmp.transform.localScale = Vector3.one;
                    var b = new Bounds(Vector3.zero, Vector3.zero); bool any = false;
                    foreach (var rr in tmp.GetComponentsInChildren<Renderer>())
                    {
                        if (rr.name.Contains("_lodmesh_")) continue;      // (the LOD copies: not the size; GorgePropLod)
                        if (!any) { b = rr.bounds; any = true; } else b.Encapsulate(rr.bounds);
                    }
                    baseH[asset] = Mathf.Max(b.size.y, 0.05f); baseR[asset] = Mathf.Max(Mathf.Max(b.extents.x, b.extents.z), 0.05f);
                    UnityEngine.Object.DestroyImmediate(tmp);
                }
                return pf;
            }
            // the export's instances, read back: parents, and the colours to borrow
            var parents = new List<MoreParent>();
            var counts = new SortedDictionary<string, int[]>();      // asset -> [export, added]
            int n = (int)p.F("scenery_instances.count", 0f);
            var stoneCols = new List<(float s, Color c)>(); var plantCols = new List<(float s, Color c)>();
            for (int i = 0; i < n; i++)
            {
                string k = "scenery_instances." + i + ".";
                string asset = p.S(k + "asset", "?"), kind = p.S(k + "kind", "");
                if (!counts.ContainsKey(asset)) counts[asset] = new int[2];
                counts[asset][0]++;
                var col = p.Arr(k + "colour", new[] { 0f, 0f, 0f, 1f });
                var c = new Color(col[0], col.Length > 1 ? col[1] : 0f, col.Length > 2 ? col[2] : 0f, col.Length > 3 ? col[3] : 1f);
                float s = p.F(k + "s", 0f);
                bool stone = kind == "stone" || kind == "boulder" || kind == "fgstone";
                if (asset == "env_gorge_river_rock") stoneCols.Add((s, c));
                else if (asset.StartsWith("plant_gorge_")) plantCols.Add((s, c));
                if (!asset.StartsWith("plant_gorge_") && asset != "env_gorge_river_rock") continue;
                if (Prefab(asset) == null) continue;
                float sc = p.F(k + "scale", 1f);
                parents.Add(new MoreParent { asset = asset, kind = stone ? "stone" : kind, lp = p.V3(k + "pos", Vector3.zero), h = baseH[asset] * sc, r = baseR[asset] * sc, s = s, colour = c });
            }
            Color Nearest(List<(float s, Color c)> l, float s, Color def)
            {
                float best = float.MaxValue; Color c = def;
                foreach (var e in l) { float d = Mathf.Abs(e.s - s); if (d < best) { best = d; c = e.c; } }
                return c;
            }
            // one prop at a local point: true if it went in
            bool Put(string asset, Vector3 lp, float yawDeg, float height, Color colour, string tag, float wetMin, bool checkGround)
            {
                var pf = Prefab(asset);
                if (pf == null) return false;
                float sc = height / baseH[asset];
                float rad = baseR[asset] * sc;
                if (checkGround)
                {
                    Vector3 wo = root.TransformPoint(lp + Vector3.up * 300f);
                    if (!Physics.Raycast(wo, -root.up, out var hit, 800f, 1 << GorgeFloorLayer)) return false;
                    if (root.InverseTransformDirection(hit.normal).y < GorgeGroupMinUp) return false;
                    lp = root.InverseTransformPoint(hit.point);
                    if (lp.y < waterY + wetMin) return false;
                    float sv = route.Project(lp, true);
                    Vector3 on = route.At(sv);
                    if (new Vector2(lp.x - on.x, lp.z - on.z).magnitude < GorgeGroupClearLine + rad) return false;
                }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(pf, group);
                go.name = pf.name + "_" + tag;
                go.transform.localPosition = lp - Vector3.up * 0.04f * height;      // (a little into the ground: no floating foot)
                go.transform.localRotation = Quaternion.Euler(0f, yawDeg, 0f);
                go.transform.localScale = Vector3.one * sc;
                bool stoneMat = asset.StartsWith("env_");
                var mat = stoneMat ? mats["prop_stone"] : mats["prop_plant"];
                foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                {
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int j = 0; j < arr.Length; j++) arr[j] = mat;
                    r.sharedMaterials = arr;
                    r.shadowCastingMode = r.name.Contains("_lodmesh_2") && !GorgePropLod.FarShadows ? ShadowCastingMode.Off : ShadowCastingMode.On; r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                }
                var tint = go.AddComponent<GorgePropTint>();
                tint.colour = colour; tint.height = height;
                if (!counts.ContainsKey(asset)) counts[asset] = new int[2];
                counts[asset][1]++;
                return true;
            }
            // a companion round a point: up to four tries at a free spot
            bool Companion(Vector3 at, float atR, string asset, float height, Color colour, string tag, float wetMin)
            {
                Prefab(asset);
                if (!baseH.ContainsKey(asset)) return false;
                float rad = baseR[asset] * height / baseH[asset];
                for (int t = 0; t < 4; t++)
                {
                    float a = R(0f, Mathf.PI * 2f), d = (atR + rad) * R(GorgeGroupSpace.x, GorgeGroupSpace.y);
                    if (Put(asset, at + new Vector3(Mathf.Cos(a) * d, 0f, Mathf.Sin(a) * d), R(0f, 360f), height, colour, tag, wetMin, true)) return true;
                }
                return false;
            }

            // rule 1: crossing the thin ones
            int crossed = 0;
            if (GorgeCross)
                foreach (var pa in parents)
                {
                    if (System.Array.IndexOf(GorgeCrossAssets, pa.asset) < 0) continue;
                    float ya = R(GorgeCrossYaw.x, GorgeCrossYaw.y) * (rnd.NextDouble() < 0.5 ? -1f : 1f);
                    // (the export's yaw is in its rotation: read it back off the placed instance's matrix is not needed:
                    // the cross is relative to a random base, the thin plants' own yaw is random anyway)
                    float a = R(0f, Mathf.PI * 2f), sh = pa.r * 2f * GorgeCrossShift * (float)rnd.NextDouble();
                    var lp = pa.lp + new Vector3(Mathf.Cos(a) * sh, 0f, Mathf.Sin(a) * sh);
                    if (Put(pa.asset, lp, ParentYaw(group, pa) + ya, pa.h * R(GorgeCrossScale.x, GorgeCrossScale.y), pa.colour, "x", -10f, false)) crossed++;
                }
            // rule 2: groups
            int groups = 0;
            foreach (var pa in parents)
            {
                if (pa.kind == "reeds") continue;
                if (pa.kind == "stone")
                {
                    if (pa.h < GorgeGroupStoneMinH || rnd.NextDouble() > GorgeGroupStoneShare) continue;
                    int m = rnd.Next(GorgeGroupStone.x, GorgeGroupStone.y + 1);
                    float hk = 1f;
                    for (int j = 0; j < m; j++)
                    {
                        hk *= R(0.45f, 0.7f);       // big, middle, small
                        if (Companion(pa.lp, pa.r, "env_gorge_river_rock", pa.h * hk, pa.colour, "g", GorgeGroupWet.z)) groups++;
                    }
                    continue;
                }
                int mb = rnd.Next(GorgeGroupBush.x, GorgeGroupBush.y + 1);
                bool wet = NearWater(root, pa.lp, pa.r * 2.5f + 3f, waterY);
                for (int j = 0; j < mb; j++)
                {
                    double pick = rnd.NextDouble();
                    float hk = R(GorgeGroupSize.x, GorgeGroupSize.y);
                    if (pa.kind == "dead")      // (the dry bed: no green beside it; rocks or another dead bush)
                    {
                        if (pick < 0.6) Companion(pa.lp, pa.r, "env_gorge_river_rock", Mathf.Min(pa.h * hk * 0.6f, 1.2f), Nearest(stoneCols, pa.s, new Color(0.5f, 0.42f, 0.35f, 0.2f)), "g", GorgeGroupWet.z);
                        else Companion(pa.lp, pa.r, "plant_gorge_dead_bush", pa.h * hk, pa.colour, "g", GorgeGroupWet.x);
                    }
                    else if (pick < 0.45) Companion(pa.lp, pa.r, "env_gorge_river_rock", Mathf.Min(pa.h * hk * 0.6f, 1.4f), Nearest(stoneCols, pa.s, new Color(0.5f, 0.42f, 0.35f, 0.2f)), "g", GorgeGroupWet.z);
                    else if (pick < 0.75 && wet) Companion(pa.lp, pa.r, "plant_gorge_reeds", Mathf.Clamp(pa.h * hk, 0.8f, 1.8f), pa.colour, "g", GorgeGroupWet.y);
                    else Companion(pa.lp, pa.r, "plant_gorge_shrub_low", pa.h * hk, pa.colour.r < 0.5f ? pa.colour : Nearest(plantCols, pa.s, pa.colour), "g", GorgeGroupWet.x);
                }
                groups++;
            }
            // rule 3: the shallows camera's foreground
            int fg = GorgeForeground(p, root, R, Put, Companion, Nearest(stoneCols, 200f, new Color(0.5f, 0.42f, 0.35f, 0.2f)), Nearest(plantCols, 200f, new Color(0.1f, 0f, 0f, 1f)), waterY);

            var sb = new StringBuilder();
            int tot0 = 0, tot1 = 0;
            foreach (var kv in counts) { sb.Append(kv.Key).Append(' ').Append(kv.Value[0]).Append(" -> ").Append(kv.Value[0] + kv.Value[1]).Append(", "); tot0 += kv.Value[0]; tot1 += kv.Value[1]; }
            Debug.Log($"[Gorge] scenery more: {crossed} crossed, {groups} groups round the export's, {fg} foreground groups; instances {tot0} -> {tot0 + tot1}: {sb}");
        }

        static float ParentYaw(Transform group, MoreParent pa)
        {
            // the placed export instance at that position (its yaw in the root's frame)
            foreach (Transform t in group)
                if ((t.localPosition - pa.lp).sqrMagnitude < 1e-6f) return t.localEulerAngles.y;
            return 0f;
        }

        /// <summary>Is there water (the floor under the water's top) within `r` m of a local point (8 rays round it)?</summary>
        static bool NearWater(Transform root, Vector3 lp, float r, float waterY)
        {
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4f;
                Vector3 q = lp + new Vector3(Mathf.Cos(a) * r, 0f, Mathf.Sin(a) * r);
                if (Physics.Raycast(root.TransformPoint(q + Vector3.up * 300f), -root.up, out var hit, 800f, 1 << GorgeFloorLayer)
                    && root.InverseTransformPoint(hit.point).y < waterY) return true;
            }
            return false;
        }

        delegate bool PutFn(string asset, Vector3 lp, float yawDeg, float height, Color colour, string tag, float wetMin, bool checkGround);
        delegate bool CompanionFn(Vector3 at, float atR, string asset, float height, Color colour, string tag, float wetMin);

        static int GorgeForeground(AlpineParams p, Transform root, System.Func<float, float, float> R, PutFn put, CompanionFn companion,
                                   Color stoneCol, Color plantCol, float waterY)
        {
            if (GorgeFgGroups <= 0 || !p.Has("shots.shallows.pos")) return 0;
            Vector3 cp = p.V3("shots.shallows.pos", Vector3.zero);
            var q4 = p.V4("shots.shallows.rot", new Vector4(0, 0, 0, 1));
            var cq = new Quaternion(q4.x, q4.y, q4.z, q4.w);
            float tv = Mathf.Tan(p.F("shots.shallows.vfov_deg", 42.25f) * 0.5f * Mathf.Deg2Rad), th = tv * p.F("shots.shallows.aspect", 1.7917f);
            bool View(Vector3 lp, out Vector2 v)
            {
                var d = Quaternion.Inverse(cq) * (lp - cp);
                v = Vector2.zero;
                if (d.z <= 0.5f) return false;
                v = new Vector2(0.5f + d.x / (d.z * 2f * th), 0.5f + d.y / (d.z * 2f * tv));
                return v.x > 0.02f && v.x < 0.98f && v.y > 0.02f && v.y < 1f;
            }
            // candidates: dry floor at the water's edge in the lower third, out of the middle
            var cands = new List<(Vector3 lp, Vector2 v, float d)>();
            Vector3 fw = cq * Vector3.forward; fw.y = 0f; fw.Normalize();
            Vector3 rt = Vector3.Cross(Vector3.up, fw);
            for (float d = GorgeFgDist.x; d <= GorgeFgDist.y; d += 1f)
                for (float x = -1.2f; x <= 1.2f; x += 0.05f)
                {
                    Vector3 q = cp + fw * d + rt * (x * d);
                    if (!Physics.Raycast(root.TransformPoint(q + Vector3.up * 300f), -root.up, out var hit, 800f, 1 << GorgeFloorLayer)) continue;
                    var lp = root.InverseTransformPoint(hit.point);
                    if (lp.y < waterY + 0.08f || lp.y > waterY + 0.6f) continue;          // dry, but just over the water
                    if (!View(lp, out var v) || v.y > GorgeFgMaxV || v.y < 0.08f || v.x < 0.1f || v.x > 0.9f || (v.x > GorgeFgKeepX.x && v.x < GorgeFgKeepX.y)) continue;
                    if (!NearWater(root, lp, 2.5f, waterY)) continue;
                    cands.Add((lp, v, d));
                }
            // the left first, then the right, then the next best: well apart on screen
            // (near and low on screen first)
            cands.Sort((a, b) => (a.d + a.v.y * 20f).CompareTo(b.d + b.v.y * 20f));
            var chosen = new List<(Vector3 lp, Vector2 v)>();
            foreach (bool left in new[] { true, false, true, false })
            {
                if (chosen.Count >= GorgeFgGroups) break;
                foreach (var c in cands)
                {
                    if ((c.v.x < 0.5f) != left) continue;
                    bool apart = true;
                    foreach (var o in chosen) if ((o.v - c.v).magnitude < 0.18f) apart = false;
                    if (!apart) continue;
                    chosen.Add((c.lp, c.v)); break;
                }
            }
            int made = 0;
            for (int i = 0; i < chosen.Count; i++)
            {
                var at = chosen[i].lp;
                if (i % 2 == 0)
                {
                    if (!put("env_gorge_river_rock", at, R(0f, 360f), GorgeFgRockH * R(0.85f, 1.15f), stoneCol, "fg", -1f, false)) continue;
                    companion(at, 0.6f, "plant_gorge_reeds", R(1.0f, 1.4f), plantCol, "fg", -0.15f);
                    companion(at, 0.6f, "env_gorge_river_rock", GorgeFgRockH * R(0.3f, 0.5f), stoneCol, "fg", -0.25f);
                }
                else
                {
                    if (!put("plant_gorge_shrub_round", at, R(0f, 360f), GorgeFgBushH * R(0.85f, 1.15f), plantCol, "fg", -1f, false)) continue;
                    companion(at, 0.8f, "plant_gorge_shrub_low", GorgeFgBushH * R(0.5f, 0.7f), plantCol, "fg", 0.05f);
                }
                made++;
                Debug.Log($"[Gorge] foreground group {i} at {at.ToString("F1")} (shallows viewport {chosen[i].v.ToString("F2")})");
            }
            return made;
        }

        static void GorgeLotus(AlpineParams p, Transform root)
        {
            var group = GB.Group("Lotus", root);
            string M = "Assets/Lulu/Resources/Materials/River/";
            Material Mat(string n) => AssetDatabase.LoadAssetAtPath<Material>(M + n + ".mat");
            var cache = new Dictionary<string, GameObject>();
            int made = 0, missing = 0, behind = 0;
            void Each(string list, System.Func<int, Material> mat)
            {
                int n = (int)p.F("lotus." + list + ".count", 0f);
                for (int i = 0; i < n; i++)
                {
                    string k = "lotus." + list + "." + i + ".";
                    if (p.V3(k + "pos", Vector3.zero).z < GorgeLotusFromS) { behind++; continue; }
                    string fbx = p.S(k + "fbx", "");
                    string id = System.Text.RegularExpressions.Regex.Replace(fbx, "_v\\d+$", "");
                    if (!cache.TryGetValue(id, out var prefab)) cache[id] = prefab = AssetDatabase.LoadAssetAtPath<GameObject>(AssetTool.PrefabPath(id));
                    if (prefab == null) { missing++; continue; }
                    var go = Place(prefab, group, p, k);
                    var m = mat(i);
                    if (m != null)
                        foreach (var r in go.GetComponentsInChildren<Renderer>(true))
                        {
                            var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                            for (int j = 0; j < arr.Length; j++) arr[j] = m;
                            r.sharedMaterials = arr;
                            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                        }
                    made++;
                }
            }
            var layerMat = new Dictionary<string, Material> { { "NEAR", Mat("leaf_near") }, { "LOW", Mat("leaf_low") }, { "MID", Mat("leaf_mid") }, { "TALL", Mat("leaf_tall") }, { "FAR", Mat("leaf_far") } };
            Each("leaves", i => layerMat.TryGetValue(p.S("lotus.leaves." + i + ".layer", "MID"), out var lm) ? lm : layerMat["MID"]);
            Each("pads", i => Mat("leaf_pad"));
            Each("flowers", i => p.S("lotus.flowers." + i + ".asset", "flower") == "bud" ? Mat("bud") : Mat("flower"));
            Each("reeds", i => Mat("cattail"));
            Debug.Log($"[Gorge] lotus: {made} prefab instances (river materials), {behind} left out behind s {GorgeLotusFromS}, {missing} with no prefab; fish ({(int)p.F("lotus.fish.count", 0f)}) and fireflies ({(int)p.F("lotus.fireflies.count", 0f)}) not placed");
        }

        static Transform GorgeCards(AlpineParams p, Transform root, Material mat)
        {
            var group = GB.Group("Cards", root);
            // a quad, pivot at its bottom middle, facing -z (the director turns its -z... its +z away from the camera)
            string qp = GorgeArt + "/gorge_card_quad.asset";
            var quad = AssetDatabase.LoadAssetAtPath<Mesh>(qp);
            if (quad == null)
            {
                quad = new Mesh { name = "gorge_card_quad" };
                quad.vertices = new[] { new Vector3(-0.5f, 0f, 0f), new Vector3(0.5f, 0f, 0f), new Vector3(0.5f, 1f, 0f), new Vector3(-0.5f, 1f, 0f) };
                quad.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(1, 1), new Vector2(0, 1) };
                quad.triangles = new[] { 0, 2, 1, 0, 3, 2 };
                quad.RecalculateNormals(); quad.bounds = new Bounds(new Vector3(0, 0.5f, 0), new Vector3(1, 1, 0.1f));
                AssetDatabase.CreateAsset(quad, qp);
            }
            int n = (int)p.F("cards.count", 0f);
            for (int i = 0; i < n; i++)
            {
                string k = "cards." + i + ".";
                var go = new GameObject(p.S(k + "name", "card_" + i));
                go.transform.SetParent(group, false);
                go.transform.localPosition = p.V3(k + "bottom_centre", Vector3.zero);
                float wdt = p.F(k + "width_m", 100f), hgt = p.F(k + "height_m", 30f);
                go.transform.localScale = new Vector3(wdt, hgt, 1f);
                go.AddComponent<MeshFilter>().sharedMesh = quad;
                var mr = go.AddComponent<MeshRenderer>();
                mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                var c = go.AddComponent<GorgeCard>();
                c.kind = GorgeCard.KindOf(p.S(k + "kind", "bank"));
                c.seed = p.F(k + "seed", i); c.opacity = p.F(k + "opacity", 1f); c.aspect = wdt / Mathf.Max(hgt, 0.01f);
                if (p.Has(k + "fade.out")) c.fadeOut = p.V2(k + "fade.out", c.fadeOut);
                if (p.Has(k + "fade.in")) c.fadeIn = p.V2(k + "fade.in", c.fadeIn);
            }
            // (2026-11-25, §8f) the night heaps: Blender's volume clouds (look.SC_VCLOUD_HEAPS: azimuth from the sink camera,
            // distance, base height, width, depth, height, seed, density) as painted cards (Lulu/GorgeCard kind 6), coming in
            // with the night (SC_NIGHT_T). Blender builds them only for the sink shot; here they stay to the end of the gorge.
            int nh = (int)p.F("look.SC_VCLOUD_HEAPS.count", 0f);
            if (p.F("look.SC_VCLOUD_AMOUNT", 1f) > 0f && nh > 0 && p.Has("shots.sink.pos"))
            {
                Vector3 cam = p.V3("shots.sink.pos", Vector3.zero);
                var nt = p.Arr("look.SC_NIGHT_T", new[] { 0.66f, 0.74f });
                for (int i = 0; i < nh; i++)
                {
                    var h = p.Arr("look.SC_VCLOUD_HEAPS." + i, new[] { 0f, 6000f, 1300f, 3000f, 1500f, 1500f, i + 1f, 0.02f });
                    if (h.Length < 7) continue;
                    float a = h[0] * Mathf.Deg2Rad, dist = h[1], baseY = h[2], wdt = h[3], hgt = h[5];
                    var go = new GameObject("sc_vheap_" + i);
                    go.transform.SetParent(group, false);
                    go.transform.localPosition = new Vector3(cam.x + dist * Mathf.Sin(a), baseY, cam.z + dist * Mathf.Cos(a));
                    go.transform.localScale = new Vector3(wdt, hgt, 1f);
                    go.AddComponent<MeshFilter>().sharedMesh = quad;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterial = mat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
                    mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    var c = go.AddComponent<GorgeCard>();
                    c.kind = 6; c.seed = h[6]; c.opacity = 1f; c.aspect = wdt / Mathf.Max(hgt, 0.01f);
                    c.fadeIn = new Vector2(nt[0], nt.Length > 1 ? nt[1] : nt[0] + 0.08f);
                }
                Debug.Log($"[Gorge] {nh} night heaps");
            }
            Debug.Log($"[Gorge] {n} cloud / mist cards");
            return group;
        }

        /// <summary>Invisible side walls (layer 2, Ignore Raycast: the camera's rays pass) along route.samples from s 144 (the
        /// floor collider starts at 140) to 652: on each side at the nearer of rock_* and steep_* less `inset` metres (null =
        /// none within 150 m: half_width + 20); and one across each end.</summary>
        static void GorgeBounds(AlpineParams p, Transform root)
        {
            var group = GB.Group("Bounds", root);
            int n = (int)p.F("route.samples.count", 0f);
            const float from = 144f, to = 652f, step = 4f, inset = 1.0f, height = 40f, thick = 1.2f;
            float Side(string k, string a, string b, float hw)
            {
                bool ha = p.Has(k + a), hb = p.Has(k + b);
                float va = ha ? p.F(k + a, 999f) : 999f, vb = hb ? p.F(k + b, 999f) : 999f;
                float v = Mathf.Min(va, vb);
                return v >= 998f ? hw + 20f : Mathf.Max(v - inset, 2.5f);
            }
            var pts = new List<(Vector3 pos, Vector3 tan, float l, float r)>();
            for (int i = 0; i < n; i++)
            {
                string k = "route.samples." + i + ".";
                float s = p.F(k + "s", 0f);
                if (s < from || s > to || (Mathf.Repeat(s - from, step) > 0.01f && Mathf.Abs(s - to) > 0.01f)) continue;
                float hw = p.F(k + "half_width", 40f);
                pts.Add((p.V3(k + "pos", Vector3.zero), p.V3(k + "tangent", Vector3.forward), Side(k, "rock_left", "steep_left", hw), Side(k, "rock_right", "steep_right", hw)));
            }
            int made = 0;
            for (int i = 0; i < pts.Count - 1; i++)
                for (int side = -1; side <= 1; side += 2)
                {
                    var a = pts[i]; var b = pts[i + 1];
                    Vector3 ra = new Vector3(a.tan.z, 0f, -a.tan.x).normalized, rb = new Vector3(b.tan.z, 0f, -b.tan.x).normalized;
                    // "left" is +u (FORMAT §3.2): -right in Unity
                    Vector3 pa = a.pos + ra * (side < 0 ? -a.l : a.r), pb = b.pos + rb * (side < 0 ? -b.l : b.r);
                    Wall(group, "side" + (side < 0 ? "L" : "R") + i, pa, pb, Mathf.Min(a.pos.y, b.pos.y) - 6f, height, thick);
                    made++;
                }
            if (pts.Count > 1)
            {
                var f = pts[0]; var e = pts[pts.Count - 1];
                Vector3 rf = new Vector3(f.tan.z, 0f, -f.tan.x).normalized, re = new Vector3(e.tan.z, 0f, -e.tan.x).normalized;
                Wall(group, "end_back", f.pos - rf * f.l, f.pos + rf * f.r, f.pos.y - 6f, height, thick);
                Wall(group, "end_front", e.pos - re * e.l + e.tan * 6f, e.pos + re * e.r + e.tan * 6f, e.pos.y - 6f, height, thick);
            }
            Debug.Log($"[Gorge] {made} side walls from s {from} to {to}");
        }

        static void Wall(Transform parent, string name, Vector3 a, Vector3 b, float baseY, float height, float thick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            Vector3 d = b - a; d.y = 0f;
            go.transform.localPosition = new Vector3((a.x + b.x) * 0.5f, baseY + height * 0.5f, (a.z + b.z) * 0.5f);
            go.transform.localRotation = d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d) : Quaternion.identity;
            go.AddComponent<BoxCollider>().size = new Vector3(thick, height, d.magnitude + 1f);
            go.layer = 2;
        }

        // ------------------------------------------------------------------ the tuning file's every key

        /// <summary>Tools/gorge/gorge_tune.example.json: the director's keys (gorge.*) and every property of every gorge
        /// material (mat.&lt;name&gt;.&lt;_Prop&gt;), each at its current value, with what it does. MiniJson reads // comments.</summary>
        static void WriteGorgeTuneExample(Dictionary<string, Material> mats)
        {
            var ci = CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("0.#####", ci);
            var sb = new StringBuilder();
            sb.Append("// -gorge-tune example: every key the gorge's tuning file can set, at its default (Lulu.exe -gorgeshot \"<abs dir>\" -gorge-tune \"<abs>.json\").\n");
            sb.Append("// Keep only the lines you change. Also any key of gorge_scene.json (flattened: \"time.sampled.25.sun.strength\"), and \"global._Name\" for a shader global.\n");
            sb.Append("// Colours of Color properties are sRGB (Unity linearises them); Vector properties are raw (multipliers are Vectors).\n{\n");
            var lines = new List<string>();
            foreach (var k in GorgeDirector.Keys)
            {
                string v = k.def.Length == 1 ? F(k.def[0]) : "[" + string.Join(", ", System.Array.ConvertAll(k.def, F)) + "]";
                lines.Add($"  // {k.doc.Replace("\n", " ")}\n  \"{k.name}\": {v}");
            }
            var done = new HashSet<Material>();
            foreach (var kv in mats)
            {
                var m = kv.Value;
                if (m == null || !done.Add(m)) continue;
                var sh = m.shader;
                bool first = true;
                for (int i = 0; i < sh.GetPropertyCount(); i++)
                {
                    var t = sh.GetPropertyType(i);
                    string pn = sh.GetPropertyName(i);
                    string desc = sh.GetPropertyDescription(i).Replace("\"", "'");
                    string val;
                    if (t == ShaderPropertyType.Float || t == ShaderPropertyType.Range) val = F(m.GetFloat(pn));
                    else if (t == ShaderPropertyType.Color) { var c = m.GetColor(pn); val = $"[{F(c.r)}, {F(c.g)}, {F(c.b)}, {F(c.a)}]"; }
                    else if (t == ShaderPropertyType.Vector) { var c = m.GetVector(pn); val = $"[{F(c.x)}, {F(c.y)}, {F(c.z)}, {F(c.w)}]"; }
                    else continue;
                    lines.Add((first ? $"  // ======== material {m.name} ({sh.name})\n" : "") + $"  // {desc}\n  \"mat.{m.name}.{pn}\": {val}");
                    first = false;
                }
            }
            sb.Append(string.Join(",\n", lines)).Append("\n}\n");
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "gorge"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "gorge_tune.example.json"), sb.ToString());
            Debug.Log("[Gorge] wrote " + Path.Combine(dir, "gorge_tune.example.json"));
        }
    }

    /// <summary>Import rules for the gorge's export (Assets/Art/Gorge): Docs/GORGE_UNITY.md §2. Normals imported (the hard
    /// creases are in the file), no mesh compression (the UVs carry metres), no lightmap UVs (UV1 is data), index format
    /// Auto (the lotus meshes need 32 bit), read/write only for the floor collider, no materials.</summary>
    public class GorgeImport : AssetPostprocessor
    {
        public override uint GetVersion() => 2;

        /// <summary>The radius (m) of the smoothed normal written into UV4 (see OnPostprocessModel).</summary>
        public const float CreaseRadius = 1.5f;

        /// <summary>
        /// (2026-11-25, round 2) The rock's creases are hard edges of a mesh sampled every ~1 m: where a crease runs slant to
        /// the grid, the hard edge can only follow the triangles, so the light steps along it in 1 m stairs (5–8 px at 150 m).
        /// For gorge_rock.fbx and the peak ranks in gorge_far.fbx, every vertex gets a normal smoothed over CreaseRadius m
        /// (area-weighted face normals of all triangles whose centre is within it), in UV4 (xyz). Lulu/GorgeRock lights with it
        /// only in a narrow band round the true crease (where the export's own `edge` field, interpolated, is near 0.5), so
        /// the turn from one plane to the next is a narrow soft bevel along a straight line instead of the triangles' stairs.
        /// </summary>
        void OnPostprocessModel(GameObject g)
        {
            if (!assetPath.StartsWith(SceneBuilder.GorgeArt)) return;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            if (n != "gorge_rock" && n != "gorge_far") return;
            int done = 0;
            foreach (var mf in g.GetComponentsInChildren<MeshFilter>(true))
            {
                var mesh = mf.sharedMesh;
                if (mesh == null) continue;
                if (n == "gorge_far" && !mf.gameObject.name.StartsWith("peaks")) continue;
                SmoothNormalsIntoUV4(mesh, CreaseRadius);
                done++;
            }
            Debug.Log($"[Gorge] {n}: smoothed normals ({CreaseRadius} m) into UV4 on {done} meshes");
        }

        static void SmoothNormalsIntoUV4(Mesh mesh, float radius)
        {
            var v = mesh.vertices;
            var tris = mesh.triangles;
            int nt = tris.Length / 3;
            var cen = new Vector3[nt];
            var fn = new Vector3[nt];
            var grid = new Dictionary<long, List<int>>();
            long Key(int x, int y, int z) => ((long)(x + 100000) * 200003L + (y + 100000)) * 200003L + (z + 100000);
            for (int t = 0; t < nt; t++)
            {
                Vector3 a = v[tris[3 * t]], b = v[tris[3 * t + 1]], c = v[tris[3 * t + 2]];
                cen[t] = (a + b + c) / 3f;
                fn[t] = Vector3.Cross(b - a, c - a);          // (area-weighted; Unity's winding: the sign is checked below)
                long k = Key(Mathf.FloorToInt(cen[t].x / radius), Mathf.FloorToInt(cen[t].y / radius), Mathf.FloorToInt(cen[t].z / radius));
                if (!grid.TryGetValue(k, out var l)) grid[k] = l = new List<int>();
                l.Add(t);
            }
            var nrm = mesh.normals;
            var outN = new List<Vector3>(v.Length);
            float r2 = radius * radius;
            for (int i = 0; i < v.Length; i++)
            {
                Vector3 p = v[i], sum = Vector3.zero;
                int cx = Mathf.FloorToInt(p.x / radius), cy = Mathf.FloorToInt(p.y / radius), cz = Mathf.FloorToInt(p.z / radius);
                for (int dx = -1; dx <= 1; dx++)
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dz = -1; dz <= 1; dz++)
                        {
                            if (!grid.TryGetValue(Key(cx + dx, cy + dy, cz + dz), out var l)) continue;
                            foreach (int t in l)
                            {
                                float d2 = (cen[t] - p).sqrMagnitude;
                                if (d2 > r2) continue;
                                sum += fn[t] * (1f - Mathf.Sqrt(d2) / radius);
                            }
                        }
                Vector3 own = i < nrm.Length ? nrm[i] : Vector3.up;
                if (sum.sqrMagnitude < 1e-12f) sum = own;
                sum.Normalize();
                if (Vector3.Dot(sum, own) < 0f) sum = -sum;      // (whatever the winding: on the side the vertex's own normal is)
                outN.Add(sum);
            }
            mesh.SetUVs(4, outN);
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(SceneBuilder.GorgeArt)) return;
            var mi = (ModelImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = false;
            mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.indexFormat = ModelImporterIndexFormat.Auto;
            mi.isReadable = n == "floor_collider";
            mi.generateSecondaryUV = false;
            mi.keepQuads = false;
            mi.addCollider = false;
        }
    }
}
