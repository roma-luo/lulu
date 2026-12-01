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
    /// The night desert, chapter 5 (50_NightDesert; Docs/NIGHTDESERT_UNITY_PLAN.md). The export is written straight into the
    /// project by Tools/blender/nightdesert/export_nightdesert.py (Assets/Art/NightDesert: three FBX, two EXR; the JSON in
    /// Resources/NightDesert); import rules NightDesertImport. This makes the materials (initial values from the JSON) and
    /// the scene:
    ///   NightDesert (root: NightDesertAnchor's pose, i.e. hung on the gorge's frame)
    ///     the ground tiles, the lake, the floor collider (layer 8), the cloud box, the invisible walls (layer 2) along
    ///     chapter 5's walk and the arc 8 m off the water
    ///   NightDesertDirector, NightDesertSeam, Chapter5NightDesert (its walk from the JSON).
    /// Also writes Tools/nightdesert/nd_tune.example.json.
    /// Batch: -executeMethod Lulu.EditorTools.SceneBuilder.BuildNightDesertOnly
    /// </summary>
    public static partial class SceneBuilder
    {
        public const string NDArt = NightDesertImport.Art;
        public const string NDMatDir = "Assets/Lulu/Art/Materials/NightDesert";
        public const int NDFloorLayer = 8;
        static readonly string[] NDModelFiles = { "nightdesert_ground.fbx", "nightdesert_water.fbx", "nightdesert_collider.fbx" };

        /// <summary>Only 50_NightDesert (and the build list). Batch: -executeMethod Lulu.EditorTools.SceneBuilder.BuildNightDesertOnly</summary>
        public static void BuildNightDesertOnly()
        {
            GB.Dirs();
            BuildNightDesert();
            SetBuildList();
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] night desert built");
        }

        [MenuItem("Lulu/Build/50 Night Desert")]
        public static void BuildNightDesert()
        {
            GB.Dir(NDMatDir);
            AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            NDReimportIfStale();
            var gp = LoadJsonAsset("Assets/Lulu/Resources/Gorge/gorge_scene.json");
            var p = LoadJsonAsset("Assets/Lulu/Resources/NightDesert/nightdesert_scene.json");
            if (gp == null || p == null) { Debug.LogError("[NightDesert] the gorge's or the desert's JSON is missing"); if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            Debug.Log($"[NightDesert] json: format {p.S("format", "?")}, trial {p.F("trial", 0f)}, route {p.F("route.length", 0f)} m");

            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            var m = NightDesertAnchor.Matrix(gp, p);
            var root = GB.Group("NightDesert");
            root.SetPositionAndRotation(m.GetPosition(), m.rotation);
            Debug.Log($"[NightDesert] anchor: position {root.position.ToString("F3")}, yaw {root.eulerAngles.y:F3} deg");

            var mats = NDMaterials(p);
            NDModels(root, mats);
            var cloud = NDCloudBox(p, root, mats["cloud"]);
            var walk = NightDesertWalk.Make(p, root.localToWorldMatrix);
            NDBounds(p, root, walk);
            Debug.Log($"[NightDesert] cloud box {cloud.transform.localScale}");

            var dirGo = new GameObject("NightDesertDirector");
            var dir = dirGo.AddComponent<NightDesertDirector>();
            dir.root = root; dir.skyMaterial = mats["sky"]; dir.groundMaterial = mats["ground"]; dir.waterMaterial = mats["water"]; dir.cloudMaterial = mats["cloud"];
            dir.groundMap = AssetDatabase.LoadAssetAtPath<Texture2D>(NDArt + "/cloud_map.exr");
            dir.trailMaterial = NDMaterial("nd_trail","Hidden/Lulu/NightSandTrail");
            new GameObject("NightDesertSeam").AddComponent<NightDesertSeam>();
            var chGo = new GameObject("Chapter5NightDesert");
            var ch = chGo.AddComponent<Chapter5NightDesert>();
            ch.walk = walk;
            dir.chapter = ch;
            Debug.Log($"[NightDesert] walk: {walk.Length} points, {new Polyline(walk).Length:0} m, from {walk[0].ToString("F1")} to {walk[walk.Length - 1].ToString("F1")}");

            var cq = p.V4("shots.crest.rot", new Vector4(0, 0, 0, 1));
            Vector3 cp = root.TransformPoint(p.V3("shots.crest.pos", Vector3.zero));
            Vector3 cf = root.rotation * (new Quaternion(cq.x, cq.y, cq.z, cq.w) * Vector3.forward);
            GB.PreviewCamera(cp, cp + cf * 60f);
            GB.Save(scene, SpaceStreamer.NightDesert);
            WriteNDTuneExample(mats);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] 50_NightDesert built");
        }

        static AlpineParams LoadJsonAsset(string path)
        {
            var ta = AssetDatabase.LoadAssetAtPath<TextAsset>(path);
            if (ta == null) return null;
            var p = new AlpineParams();
            p.LoadJson(ta.text, false);
            return p;
        }

        /// <summary>The art was written before NightDesertImport existed: reimport whatever still has the default settings.</summary>
        static void NDReimportIfStale()
        {
            int n = 0;
            foreach (var f in new[] { "cloud_tops.exr", "cloud_map.exr" })
            {
                var ti = AssetImporter.GetAtPath(NDArt + "/" + f) as TextureImporter;
                if (ti != null && (ti.sRGBTexture || ti.mipmapEnabled || ti.textureCompression != TextureImporterCompression.Uncompressed
                                   || (f == "cloud_map.exr" && !ti.isReadable)))
                { AssetDatabase.ImportAsset(NDArt + "/" + f, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport); n++; }
            }
            foreach (var f in NDModelFiles)
            {
                var mi = AssetImporter.GetAtPath(NDArt + "/" + f) as ModelImporter;
                if (mi != null && (mi.materialImportMode != ModelImporterMaterialImportMode.None || mi.importNormals != ModelImporterNormals.Import
                                   || mi.meshCompression != ModelImporterMeshCompression.Off || (f == "nightdesert_collider.fbx" && !mi.isReadable)))
                { AssetDatabase.ImportAsset(NDArt + "/" + f, ImportAssetOptions.ForceUpdate | ImportAssetOptions.ForceSynchronousImport); n++; }
            }
            if (n > 0) Debug.Log($"[NightDesert] reimported {n} files with NightDesertImport's rules");
        }

        // ------------------------------------------------------------------ materials

        // the sand answering the walk: the ground's defaults (tune live with mat.nd_ground._NSTrail etc.)
        static readonly Vector4 NDTrail = new Vector4(1f, 0.045f, 0.4f, 40f);
        static readonly Vector4 NDTrailLook = new Vector4(0.85f, 1f, 0f, 0f);
        static readonly Vector4 NDSlideK = new Vector4(1f, 0.5f, 0.8f, 1f);
        static readonly Vector2 NDWind = new Vector2(1.4f, 26f);                 // speed (m/s), size (m); the direction is the ripples'
        static readonly Vector4 NDDrift = new Vector4(0.045f, 0.04f, 0.15f, 0.3f);

        static Material NDMaterial(string name, string shader)
        {
            string path = NDMatDir + "/" + name + ".mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("[NightDesert] shader not found: " + shader); sh = Shader.Find("Universal Render Pipeline/Unlit"); }
            if (mat == null) { mat = new Material(sh) { name = name }; AssetDatabase.CreateAsset(mat, path); }
            else if (mat.shader != sh) mat.shader = sh;
            mat.enableInstancing = true;
            EditorUtility.SetDirty(mat);
            return mat;
        }

        static Color NDSrgb(AlpineParams p, string key, Color def)
        {
            var v = p.Arr(key + ".srgb", new[] { def.r, def.g, def.b });
            return new Color(v[0], v.Length > 1 ? v[1] : v[0], v.Length > 2 ? v[2] : v[0], 1f);
        }

        static Vector4 NDV(AlpineParams p, string key, Vector4 def) => p.V4(key, def);
        static Vector2 NDV2(AlpineParams p, string key, Vector2 def) => p.V2(key, def);

        /// <summary>Blender's violet(c, k): leans a screen colour towards violet.</summary>
        static Color NDViolet(Color c, float k)
        {
            var pv = new Color(c.r + 0.5f * (c.b - c.r), c.g * 0.85f, c.b);
            return Color.Lerp(c, pv, k);
        }

        static Dictionary<string, Material> NDMaterials(AlpineParams p)
        {
            var d = new Dictionary<string, Material>();
            // ---- the ground (NightSand.hlsl's properties: the same names as Lulu/GorgeGround's)
            var g = d["ground"] = NDMaterial("nd_ground", "Lulu/NightDesertGround");
            const string S = "sand.";
            float purple = p.F(S + "GROUND_PURPLE", 0.25f);
            g.SetColor("_Ground1", NDViolet(NDSrgb(p, S + "GROUND_COLOUR", new Color(0.27f, 0.29f, 0.47f)), purple));
            g.SetColor("_Ground2", NDViolet(NDSrgb(p, S + "GROUND_COLOUR2", new Color(0.19f, 0.21f, 0.38f)), purple));
            g.SetFloat("_Patch", p.F(S + "GROUND_VARIATION", 0.6f));
            g.SetFloat("_ShoreDark", p.F(S + "SHORE_DARK", 0.85f));
            var wavy = NDV2(p, S + "SAND_RIPPLE_WAVY", new Vector2(1.6f, 7f)); var fade = NDV2(p, S + "SAND_RIPPLE_FADE", new Vector2(10f, 45f));
            g.SetVector("_NSRipple", new Vector4(p.F(S + "SAND_RIPPLE", 0.045f), p.F(S + "SAND_RIPPLE_LEN", 0.55f), p.F(S + "SAND_RIPPLE_DIR", 70f), p.F(S + "SAND_RIPPLE_CONTOUR", 1.6f)));
            g.SetVector("_NSRippleWavy", new Vector4(wavy.x, wavy.y, fade.x, fade.y));
            g.SetVector("_NSRipple2", new Vector4(p.F(S + "SAND_RIPPLE2", 0.12f), p.F(S + "SAND_RIPPLE2_LEN", 2.6f), p.F(S + "SAND_RIPPLE2_DIR", 58f), 5f));
            var w2 = NDV2(p, S + "SAND_RIPPLE2_WAVY", new Vector2(5f, 22f));
            g.SetVector("_NSRipple2Wavy", new Vector4(w2.x, w2.y, 0, 0));
            g.SetVector("_NSRipple2Fade", NDV(p, S + "SAND_RIPPLE2_FADE", new Vector4(15, 40, 150, 380)));
            var cut = NDV2(p, S + "SAND_RIPPLE_PATCH_CUT", new Vector2(0.43f, 0.53f));
            g.SetVector("_NSIrreg", new Vector4(p.F(S + "SAND_RIPPLE_IRREG", 0.45f), p.F(S + "SAND_RIPPLE_PATCH_SIZE", 45f), cut.x, cut.y));
            // (2026-11-25) the ripples' patches at 0.55 of Blender's SAND_RIPPLE_PATCH: our patch noise is not Blender's, and a
            // bare patch fell right in front of the start camera; ripples now everywhere, fuller in the patches
            g.SetVector("_NSRippleK", new Vector4(p.F(S + "SAND_RIPPLE_PATCH", 1f) * 0.55f, 1f, 4f, 1f));
            g.SetVector("_NSAgg", new Vector4(1f, 2f, 0.25f, 1f));
            // (2026-11-25) the dunes' soft moon shadows, marched on the final ground's height map (cloud_map.exr R)
            g.SetTexture("_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(NDArt + "/cloud_map.exr"));
            var grect = p.Arr("clouds.map_texture.rect_desert_xz", new[] { -2600f, -2600f, 5200f });
            g.SetVector("_Rect", new Vector4(grect[0], grect[1], grect[2], 0.6f));
            g.SetVector("_TerrainShadow", new Vector4(1f, p.F("night.moon.angle_deg", 14f) * 0.5f, 6f, 24f));
            g.SetVector("_ShadowNear", new Vector4(30f, 15f, 0f, 0f));
            var gf = NDV2(p, S + "SAND_GRAIN_FADE", new Vector2(3f, 30f));
            g.SetVector("_NSGrain", new Vector4(p.F(S + "SAND_GRAIN", 0.012f), p.F(S + "SAND_GRAIN_SCALE", 60f), gf.x, gf.y));
            g.SetVector("_NSShine", new Vector4(p.F(S + "SAND_SHINE", 0.35f), p.F(S + "SAND_SHINE_POW", 40f), p.F(S + "GROUND_SHEEN", 0.2f), 0f));
            g.SetColor("_NSShineCol", NDSrgb(p, S + "SAND_SHINE_COLOUR", new Color(0.42f, 0.52f, 1f)));
            g.SetVector("_NSGlitter", new Vector4(p.F(S + "GLITTER", 0.8f), p.F(S + "GLITTER_SPREAD", 0.7f), p.F(S + "GLITTER_POW", 120f), p.F(S + "GLITTER_SIZE", 0.3f)));
            float[] L0 = p.Arr(S + "GLITTER_LAYERS.0", new[] { 70f, 22f, 0f, 0f, 8f, 22f }), L1 = p.Arr(S + "GLITTER_LAYERS.1", new[] { 16f, 16f, 6f, 16f, 45f, 110f }), L2 = p.Arr(S + "GLITTER_LAYERS.2", new[] { 3.5f, 12f, 40f, 90f, 260f, 520f });
            g.SetVector("_NSGlitA", new Vector4(L0[0], L0[1], L1[0], L1[1]));
            g.SetVector("_NSGlitB", new Vector4(L2[0], L2[1], 0, 0));
            g.SetVector("_NSGlitR0", new Vector4(L0[2], L0[3], L0[4], L0[5]));
            g.SetVector("_NSGlitR1", new Vector4(L1[2], L1[3], L1[4], L1[5]));
            g.SetVector("_NSGlitR2", new Vector4(L2[2], L2[3], L2[4], L2[5]));
            g.SetVector("_NSSpark", new Vector4(p.F(S + "SPARK_SCALE", 34f), p.F(S + "SPARK_DENSITY", 0.5f), p.F(S + "SPARK_SIZE", 0.22f), p.F(S + "SPARK_BRIGHT", 7f)));
            g.SetVector("_NSSparkK", new Vector4(p.F(S + "SPARK_MOON", 0.9f), p.F(S + "SPARK_FACING", 0.06f), p.F(S + "SPARK_STRIP", 6.5f), p.F("moon.MOON_EL", 16.6f)));
            var sf = NDV2(p, S + "SPARK_FADE", new Vector2(6f, 24f));
            g.SetVector("_NSSparkFade", new Vector4(sf.x, sf.y, 0, 0));
            g.SetVector("_NSSpark2", new Vector4(p.F(S + "SPARK2_SCALE", 6f), p.F(S + "SPARK2_DENSITY", 0.4f), p.F(S + "SPARK2_SIZE", 0.2f), p.F(S + "SPARK2_BRIGHT", 4f)));
            g.SetVector("_NSSpark2R", NDV(p, S + "SPARK2_RANGE", new Vector4(14, 30, 220, 0)));
            g.SetColor("_NSSparkCol", NDSrgb(p, S + "SPARK_COLOUR", new Color(0.62f, 0.68f, 1f)));
            var rn = NDV2(p, S + "GROUND_RIM_NEAR", new Vector2(8f, 20f));
            g.SetVector("_NSRim", new Vector4(p.F(S + "GROUND_RIM", 0.6f), p.F(S + "GROUND_RIM_WIDTH", 0.08f), rn.x, rn.y));
            g.SetColor("_NSRimCol", NDSrgb(p, S + "GROUND_RIM_COLOUR", new Color(0.45f, 0.52f, 1f)));
            g.SetVector("_NSMaster", Vector4.one);      // (Blender's: the desert's specks and glitter in full; the gorge keeps its restraint)
            // (2026-11-25, Roma: the sand answers the walk) the trodden marks, the slides, the wind's drift (NightSand.hlsl
            // NSTrail / NSSlides / NSWindDrift; NightSandTrail.cs; the meaning of each number in the shader's properties)
            g.SetVector("_NSTrail", NDTrail);
            g.SetVector("_NSTrailLook", NDTrailLook);
            // The director's tuning by eye (2026-11-25, DECISIONS_LOG 84), over Blender's values above: at the game's
            // resolution Blender's glitter reads as static, so there are fewer and dimmer grains, and the footprints are
            // deeper so that they still read without the glitter round them. Delete this block to go back to Blender's.
            g.SetVector("_NSMaster", new Vector4(0.5f, 0.6f, 1f, 1f));
            g.SetVector("_NSAgg", new Vector4(1f, 3f, 0.25f, 1f));
            g.SetVector("_NSGlitter", new Vector4(0.8f, 0.35f, 120f, 0.3f));
            g.SetVector("_NSGlitA", new Vector4(70f, 7f, 16f, 6f));
            g.SetVector("_NSSpark", new Vector4(34f, 0.25f, 0.22f, 4f));
            g.SetVector("_NSTrail", new Vector4(1f, 0.08f, 0.5f, 40f));
            g.SetVector("_NSTrailLook", new Vector4(0.85f, 1f, 0.3f, 0f));
            g.SetVector("_NSSlideK", NDSlideK);
            g.SetVector("_NSWind", new Vector4(1f, p.F(S + "SAND_RIPPLE_DIR", 70f), NDWind.x, NDWind.y));
            g.SetVector("_NSDrift", NDDrift);
            EditorUtility.SetDirty(g);

            // ---- the sky (the stars and the moon; its colour comes from the director's globals)
            var sky = d["sky"] = NDMaterial("nd_sky", "Lulu/NightDesertSky");
            sky.enableInstancing = false;
            const string T = "stars.";
            for (int i = 0; i < 4; i++)
            {
                var l = p.Arr(T + "STAR_LAYERS." + i, new float[0]);
                if (l == null || l.Length < 8) continue;
                sky.SetVector("_NKLayerA" + i, new Vector4(l[0], l[1], l[2], l[3]));
                sky.SetVector("_NKLayerB" + i, new Vector4(l[4], l[5], l[6], l[7]));
            }
            sky.SetColor("_NKStarColour", NDSrgb(p, T + "STAR_COLOUR", new Color(0.85f, 0.88f, 1f)));
            sky.SetFloat("_NKStarBright", p.F(T + "STAR_BRIGHT", 3.5f));
            sky.SetColor("_NKWarmTint", NDSrgb(p, T + "STAR_WARM_TINT", new Color(1f, 0.78f, 0.55f)));
            var lf = NDV2(p, T + "STAR_LOW_FADE", new Vector2(0.05f, 0.3f));
            sky.SetVector("_NKClumps", new Vector4(p.F(T + "STAR_CLUMPS", 0.75f), p.F(T + "STAR_CLUMP_SCALE", 2.6f), lf.x, lf.y));
            sky.SetVector("_NKWarm", new Vector4(p.F(T + "WARM_AZ", -27f), p.F(T + "WARM_EL", 21f), p.F(T + "WARM_RADIUS", 26f), p.F(T + "WARM_SOFT", 0.45f)));
            sky.SetVector("_NKWarm2", new Vector4(p.F(T + "WARM_SCALE", 52f), p.F(T + "WARM_DENSITY", 0.55f), p.F(T + "WARM_REPLACE", 0.85f), p.F(T + "WARM_BRIGHT", 5f)));
            var ws = NDV2(p, T + "WARM_SIZE", new Vector2(1f, 5f));
            sky.SetVector("_NKWarmSize", new Vector4(ws.x, ws.y, p.F(T + "WARM_SIZE_POW", 3f), 0f));
            sky.SetColor("_NKWarmColour", NDSrgb(p, T + "WARM_COLOUR", new Color(1f, 0.8f, 0.58f)));
            var wf = NDV2(p, T + "WATER_STAR_LOW_FADE", new Vector2(0f, 0.06f));
            sky.SetVector("_NKWater", new Vector4(p.F(T + "WATER_STARS", 1f), wf.x, wf.y, 0f));
            const string M = "moon.";
            sky.SetVector("_NKMoon", new Vector4(p.F(M + "MOON_RADIUS", 1f), p.F(M + "MOON_CUT_ANGLE", 15f), p.F(M + "MOON_CUT_OFFSET", 0.45f), p.F(M + "MOON_CUT_SIZE", 0.95f)));
            sky.SetVector("_NKMoon2", new Vector4(p.F(M + "MOON_BRIGHT", 6f), p.F(M + "MOON_HALO", 0.03f), p.F(M + "MOON_AZ", 22f), p.F(M + "MOON_EL", 16.6f)));
            sky.SetColor("_NKMoonColour", NDSrgb(p, M + "MOON_COLOUR", new Color(1f, 0.98f, 0.92f)));
            EditorUtility.SetDirty(sky);

            // ---- the lake
            var w = d["water"] = NDMaterial("nd_water", "Lulu/NightDesertWater");
            const string W = "water.", PA = "path.";
            w.SetColor("_WaterColour", NDSrgb(p, W + "WATER_COLOUR", new Color(0.016f, 0.018f, 0.09f)));
            w.SetFloat("_Reflect", p.F(W + "WATER_REFLECT", 0.38f));
            w.SetColor("_GlintColour", NDSrgb(p, PA + "GLINT_COLOUR", new Color(0.62f, 0.7f, 1f)));
            w.SetVector("_PathA", new Vector4(p.F(PA + "PATH_BRIGHT", 1.25f), p.F(PA + "PATH_TILT", 16f), p.F(PA + "PATH_WIDTH_MIN", 0.35f), p.F(PA + "PATH_REACH", 9f)));
            w.SetVector("_PathB", new Vector4(p.F(PA + "PATH_FAR_GAIN", 1.2f), p.F(PA + "PATH_FAR_DEP", 4f), p.F(PA + "PATH_EDGE", 0.7f), p.F(PA + "PATH_EDGE_BREAK", 1f)));
            w.SetVector("_PathC", new Vector4(p.F(PA + "PATH_STREAK", 0.5f), p.F(PA + "PATH_STREAK_CUT", 0.56f), p.F(PA + "PATH_DASH", 1.6f), 0f));
            var fd = NDV2(p, PA + "PATH_FILL_DIST", new Vector2(40f, 420f));
            w.SetVector("_PathFill", new Vector4(p.F(PA + "PATH_FILL_NEAR", 0.07f), p.F(PA + "PATH_FILL_FAR", 0.6f), fd.x, fd.y));
            w.SetVector("_Moon", new Vector4(p.F(M + "MOON_AZ", 22f), p.F(M + "MOON_EL", 16.6f), 0f, 0f));
            w.SetFloat("_Air", p.F("air.WATER_FOG", 0f));
            EditorUtility.SetDirty(w);

            // ---- the clouds
            var c = d["cloud"] = NDMaterial("nd_cloud", "Lulu/NightDesertCloud");
            c.enableInstancing = false;
            c.SetTexture("_Tops", AssetDatabase.LoadAssetAtPath<Texture2D>(NDArt + "/cloud_tops.exr"));
            c.SetTexture("_Map", AssetDatabase.LoadAssetAtPath<Texture2D>(NDArt + "/cloud_map.exr"));
            var rect = p.Arr("clouds.tops_texture.rect_desert_xz", new[] { -2600f, -2600f, 5200f });
            c.SetVector("_Rect", new Vector4(rect[0], rect[1], rect[2], 0f));
            c.SetVector("_Box", new Vector4(p.F("clouds.box.bottom", -6f), p.F("clouds.box.top", 700f), 0, 0));
            const string C = "clouds.", B = "clouds.bands.";
            float puff = p.F(C + "CLOUD_PUFF", 0.6f);
            c.SetVector("_Low", new Vector4(p.F(B + "low.LOW_DENS", 0.05f), p.F(B + "low.LOW_SOFT", 6f), p.F(B + "low.LOW_LUMP", 70f) * 0.4f, puff * p.F(B + "low.LOW_THICK", 24f) * 0.5f));
            c.SetVector("_Shore", new Vector4(p.F(B + "shore.SHORE_DENS", 0.1f), p.F(B + "shore.SHORE_SOFT", 4f), p.F(B + "shore.SHORE_LUMP", 45f) * 0.4f, puff * p.F(B + "shore.SHORE_Z", 20f) * 0.5f));
            float hs = p.F(B + "heap.HEAP_SIZE", 650f);
            c.SetVector("_Heap", new Vector4(p.F(B + "heap.HEAP_DENS", 0.022f), p.F(B + "heap.HEAP_SOFT", 30f), hs * 0.2f, puff * hs * 0.12f));
            c.SetVector("_Streak", new Vector4(p.F(B + "streak.STREAK_DENS", 0.03f), p.F(B + "streak.STREAK_Z", 200f), p.F(B + "streak.STREAK_T", 25f), 0f));
            c.SetVector("_Inner", new Vector4(p.F(C + "CLOUD_INNER", 0.35f), p.F(C + "CLOUD_INNER_SIZE", 45f), Mathf.Clamp01(p.F(C + "CLOUD_AMOUNT", 1f)), 0f));
            c.SetColor("_Lit", NDSrgb(p, C + "CLOUD_LIT", new Color(0.55f, 0.65f, 1f)));
            c.SetColor("_Glow", NDSrgb(p, C + "CLOUD_GLOW", new Color(0.03f, 0.045f, 0.2f)));
            c.SetVector("_March", new Vector4(52f, 4f, 1.08f, 4500f));   // 64 / 1.06 was a millisecond slower with the same clouds
            c.SetFloat("_StepSoft", 0.7f);
            var k = c.GetVector("_K");
            c.SetVector("_K", new Vector4(p.F(C + "CLOUD_GLOW_K", 0.8f), p.F(C + "CLOUD_DARK", 0.45f), p.F(C + "CLOUD_ANISO", 0.7f), k.w));
            EditorUtility.SetDirty(c);
            AssetDatabase.SaveAssets();
            return d;
        }

        // ------------------------------------------------------------------ the models

        static void NDModels(Transform root, Dictionary<string, Material> mats)
        {
            int count = 0;
            foreach (var file in NDModelFiles)
            {
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(NDArt + "/" + file);
                if (model == null) { Debug.LogError("[NightDesert] not imported: " + file); continue; }
                var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
                go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity; go.transform.localScale = Vector3.one;
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
                {
                    if (r.transform.localPosition != Vector3.zero || r.transform.localRotation != Quaternion.identity)
                        Debug.LogWarning($"[NightDesert] {r.name} has a transform under its model: {r.transform.localPosition} {r.transform.localEulerAngles}");
                    if (file == "nightdesert_collider.fbx")
                    {
                        var mc = r.gameObject.AddComponent<MeshCollider>();
                        mc.sharedMesh = r.GetComponent<MeshFilter>().sharedMesh;
                        r.gameObject.layer = NDFloorLayer;
                        r.enabled = false;
                        continue;
                    }
                    bool water = file == "nightdesert_water.fbx";
                    var mm = water ? mats["water"] : mats["ground"];
                    var arr = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                    for (int i = 0; i < arr.Length; i++) arr[i] = mm;
                    r.sharedMaterials = arr;
                    r.shadowCastingMode = water ? ShadowCastingMode.Off : ShadowCastingMode.On;
                    r.receiveShadows = true;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    if (water) r.gameObject.layer = GorgeReflection.WaterLayer;
                    count++;
                }
            }
            Debug.Log($"[NightDesert] {count} pieces with materials");
        }

        static GameObject NDCloudBox(AlpineParams p, Transform root, Material mat)
        {
            var rect = p.Arr("clouds.tops_texture.rect_desert_xz", new[] { -2600f, -2600f, 5200f });
            float bottom = p.F("clouds.box.bottom", -6f), top = p.F("clouds.box.top", 700f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "clouds";
            UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            go.transform.SetParent(root, false);
            go.transform.localPosition = new Vector3(rect[0] + rect[2] * 0.5f, (bottom + top) * 0.5f, rect[1] + rect[2] * 0.5f);
            go.transform.localScale = new Vector3(rect[2], top - bottom, rect[2]);
            var r = go.GetComponent<MeshRenderer>();
            r.sharedMaterial = mat;
            r.shadowCastingMode = ShadowCastingMode.Off;
            r.receiveShadows = false;
            r.lightProbeUsage = LightProbeUsage.Off;
            r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return go;
        }

        /// <summary>Invisible walls (layer 2: Lulu cannot walk out, the camera's rays pass) along chapter 5's walk every 4 m,
        /// each side at the nearer of the route's steep_* (desert part) less 1 m and the valley edge + 25 m, at least 8, at
        /// most 45 m (the gorge's part and the join: 30 m); across the walk's start (behind her, in the gorge's mouth) and an arc
        /// of short walls round the lake 8 m off the water (R04: she stands 8 to 12 m from it).</summary>
        static void NDBounds(AlpineParams p, Transform root, Vector3[] walk)
        {
            var group = GB.Group("Bounds", root);
            var route = new NightDesertRoute(p);
            int nr = (int)p.F("route.samples.count", 0f);
            const float step = 4f, height = 60f, thick = 1.2f;
            var line = new Polyline(walk);
            int made = 0;
            Vector3 prevL = Vector3.zero, prevR = Vector3.zero;
            bool have = false;
            for (float s = 0f; s <= line.Length + 0.01f; s += step)
            {
                Vector3 c = line.At(s), d = line.Direction(s);
                Vector3 right = new Vector3(d.z, 0f, -d.x).normalized;
                Vector3 lc = root.InverseTransformPoint(c);
                float rs = route.Project(lc, true);
                float hl = 30f, hr = 30f;
                if (rs > 2f)
                {
                    int i = Mathf.Clamp(Mathf.RoundToInt(rs / Mathf.Max(p.F("route.step_m", 1f), 0.1f)), 0, nr - 1);
                    string k = "route.samples." + i + ".";
                    float hw = p.F(k + "half_width", 20f);
                    float Lim(string key) { float v = p.Has(k + key) ? p.F(k + key, 999f) : 999f; return Mathf.Clamp(Mathf.Min(v - 1f, hw + 25f), 8f, 45f); }
                    hl = Lim("steep_left"); hr = Lim("steep_right");
                }
                Vector3 pl = c - right * hl, pr = c + right * hr;
                if (have)
                {
                    NDWall(group, "sideL" + made, prevL, pl, Mathf.Min(prevL.y, pl.y, c.y) - 20f, height, thick);
                    NDWall(group, "sideR" + made, prevR, pr, Mathf.Min(prevR.y, pr.y, c.y) - 20f, height, thick);
                    made++;
                }
                prevL = pl; prevR = pr; have = true;
                // (no wall across the start: she comes this way from the gorge while the desert is already loaded; behind her
                // the gorge's own side walls hold)
            }
            // the arc round the lake, 8 m off the water, either side of where the walk ends
            Vector3 lake = root.TransformPoint(p.V3("lake.centre", Vector3.zero));
            float R = p.F("lake.r", 220f) + 8f;
            Vector3 end = walk[walk.Length - 1];
            Vector3 a0 = end - lake; a0.y = 0f;
            float ang0 = Mathf.Atan2(a0.x, a0.z);
            float span = 60f / R;
            Vector3 prev = Vector3.zero;
            for (int i = 0; i <= 12; i++)
            {
                float a = ang0 - span + 2f * span * i / 12f;
                Vector3 q = lake + new Vector3(Mathf.Sin(a), 0f, Mathf.Cos(a)) * R;
                q.y = end.y;
                if (i > 0) NDWall(group, "lake" + i, prev, q, end.y - 20f, height, thick);
                prev = q;
            }
            Debug.Log($"[NightDesert] {made} side walls along {line.Length:0} m, the start and the lake's arc");
        }

        static void NDWall(Transform parent, string name, Vector3 a, Vector3 b, float baseY, float height, float thick)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, true);
            Vector3 d = b - a; d.y = 0f;
            go.transform.position = new Vector3((a.x + b.x) * 0.5f, baseY + height * 0.5f, (a.z + b.z) * 0.5f);
            go.transform.rotation = d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d) : Quaternion.identity;
            go.AddComponent<BoxCollider>().size = new Vector3(thick, height, d.magnitude + 1f);
            go.layer = 2;
        }

        // ------------------------------------------------------------------ the tuning file's every key

        static void WriteNDTuneExample(Dictionary<string, Material> mats)
        {
            var ci = CultureInfo.InvariantCulture;
            string F(float v) => v.ToString("0.#####", ci);
            var sb = new StringBuilder();
            sb.Append("// -nd-tune example: every key the night desert's tuning file can set, at its default (Lulu.exe -ndshot \"<abs dir>\" -nd-tune \"<abs>.json\").\n");
            sb.Append("// Keep only the lines you change. Also any key of nightdesert_scene.json (flattened: \"night.moon.strength\"), and \"global._Name\" for a shader global.\n");
            sb.Append("// Colours of Color properties are sRGB (Unity linearises them); Vector properties are raw.\n{\n");
            var lines = new List<string>();
            foreach (var k in NightDesertDirector.Keys)
            {
                string v = k.def.Length == 1 ? F(k.def[0]) : "[" + string.Join(", ", System.Array.ConvertAll(k.def, F)) + "]";
                lines.Add($"  // {k.doc.Replace("\n", " ")}\n  \"{k.name}\": {v}");
            }
            foreach (var m in mats.Values)
            {
                var sh = m.shader;
                for (int i = 0; i < sh.GetPropertyCount(); i++)
                {
                    var t = sh.GetPropertyType(i);
                    if (t == ShaderPropertyType.Texture) continue;
                    string n = sh.GetPropertyName(i);
                    string val;
                    if (t == ShaderPropertyType.Color) { var c = m.GetColor(n); val = $"[{F(c.r)}, {F(c.g)}, {F(c.b)}]"; }
                    else if (t == ShaderPropertyType.Vector) { var v4 = m.GetVector(n); val = $"[{F(v4.x)}, {F(v4.y)}, {F(v4.z)}, {F(v4.w)}]"; }
                    else val = F(m.GetFloat(n));
                    lines.Add($"  // {sh.GetPropertyDescription(i)}\n  \"mat.{m.name}.{n}\": {val}");
                }
            }
            sb.Append(string.Join(",\n", lines)).Append("\n}\n");
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "nightdesert"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "nd_tune.example.json"), sb.ToString());
            Debug.Log("[NightDesert] wrote " + Path.Combine(dir, "nd_tune.example.json"));
        }
    }
}
