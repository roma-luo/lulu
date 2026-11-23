using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lulu.EditorTools
{
    /// <summary>
    /// One-time project setup, safe to run again: URP asset and renderer, base materials in
    /// Resources/Materials (so runtime-made materials keep their shaders in a build), the sky.
    /// Menu: Lulu/Setup Project. Batch: -executeMethod Lulu.EditorTools.ProjectSetup.Run
    /// </summary>
    public static class ProjectSetup
    {
        const string Root = "Assets/Lulu";
        const string Settings = Root + "/Settings";
        const string MatDir = Root + "/Resources/Materials";

        [MenuItem("Lulu/Setup Project")]
        public static void Run()
        {
            Dir(Settings); Dir(MatDir); Dir(Root + "/Resources/Theme"); Dir(Root + "/Resources/Audio"); Dir(Root + "/Resources/Music");
            Dir("Assets/Art/Incoming");

            // URP
            var rendererPath = Settings + "/LuluRenderer.asset";
            var rd = AssetDatabase.LoadAssetAtPath<UniversalRendererData>(rendererPath);
            if (rd == null)
            {
                rd = ScriptableObject.CreateInstance<UniversalRendererData>();
                AssetDatabase.CreateAsset(rd, rendererPath);
            }
            // The depth texture must be ready BEFORE the transparent things are drawn: the water reads it to see what
            // lies under it. Unity 6 makes new renderers copy depth after the transparents; with that the water read
            // nothing and stayed opaque through three tries (runs river1 to river3) while I adjusted colours.
            rd.copyDepthMode = CopyDepthMode.AfterOpaques;
            EditorUtility.SetDirty(rd);
            Painterly(rd);
            var urpPath = Settings + "/LuluURP.asset";
            var urp = AssetDatabase.LoadAssetAtPath<UniversalRenderPipelineAsset>(urpPath);
            if (urp == null)
            {
                urp = UniversalRenderPipelineAsset.Create(rd);
                AssetDatabase.CreateAsset(urp, urpPath);
            }
            urp.renderScale = 1f;
            // Shadows carry the picture now (the lotus roof's shade, the dapples on the water): four cascades over
            // 90 m, so the ones near the boat are crisp and the far ones still there.
            urp.shadowDistance = 90f;
            urp.shadowCascadeCount = 4;
            urp.mainLightShadowmapResolution = 4096;
            urp.supportsHDR = true;
            urp.msaaSampleCount = 4;
            // clear water looks through itself: it needs the scene's depth and a copy of what is already drawn (Lulu/Water)
            urp.supportsCameraDepthTexture = true;
            urp.supportsCameraOpaqueTexture = true;
            EditorUtility.SetDirty(urp);
            GraphicsSettings.defaultRenderPipeline = urp;
            for (int i = 0; i < QualitySettings.names.Length; i++)
            {
                QualitySettings.SetQualityLevel(i, false);
                QualitySettings.renderPipeline = urp;
            }
            QualitySettings.SetQualityLevel(QualitySettings.names.Length - 1, false);

            // materials
            var lit = Shader.Find("Universal Render Pipeline/Lit");
            var unlit = Shader.Find("Universal Render Pipeline/Unlit");
            var add = Shader.Find("Lulu/FireflyAdditive");
            // instancing on, so its instanced variants survive shader stripping (robots, flowers, fish are drawn instanced)
            // every opaque surface in the game is the toon shader (STYLE §2). The name stays "GreyLit" so nothing else has to change.
            var toon = Shader.Find("Lulu/Toon");
            Mat("GreyLit", toon != null ? toon : lit, m => { m.SetColor("_BaseColor", new Color(0.7f, 0.7f, 0.7f)); m.SetFloat("_Smoothness", 0.2f); m.enableInstancing = true; });
            Mat("Unlit", unlit, m => m.SetColor("_BaseColor", Color.white));
            Mat("ParticleUnlit", Shader.Find("Universal Render Pipeline/Particles/Unlit"), m => m.SetColor("_BaseColor", Color.white));
            Mat("Firefly", add, m => { m.SetFloat("_NearFade", 0.6f); m.SetFloat("_Intensity", 1.6f); });
            Mat("Line", add, m => { m.SetFloat("_NearFade", 0.02f); m.SetFloat("_ZTest", 8f); m.SetFloat("_Intensity", 1.2f); });
            // a clean gradient and one sun disc; TimeOfDay sets its colours (STYLE §3)
            var skyShader = Shader.Find("Lulu/Sky");
            var sky = Mat("Sky", skyShader != null ? skyShader : Shader.Find("Skybox/Procedural"), m =>
            {
                m.SetFloat("_SunSize", 0.035f);
                if (m.HasProperty("_SunGlow")) m.SetFloat("_SunGlow", 0.6f);
                if (m.HasProperty("_Curve")) m.SetFloat("_Curve", 1.2f);
            });
            RenderSettings.skybox = sky;

            // the one place for every "to test" number (CLAUDE.md §1). Made once; after that it is Roma's to edit.
            const string tuningPath = Root + "/Resources/Tuning.asset";
            if (AssetDatabase.LoadAssetAtPath<Tuning>(tuningPath) == null)
                AssetDatabase.CreateAsset(ScriptableObject.CreateInstance<Tuning>(), tuningPath);

            // placeholder theme file so Roma knows where the real notes go
            var themePath = Root + "/Resources/Theme/theme_notes_EXAMPLE.txt";
            if (!File.Exists(themePath))
                File.WriteAllText(themePath, "Rename to theme_notes.txt once the theme is locked. MIDI note numbers, space separated, e.g.\n62 66 69 71 69 66 64 62\n");

            PlayerSettings.colorSpace = ColorSpace.Linear;
            PlayerSettings.companyName = "LuluTeam";
            PlayerSettings.productName = "Lulu";
            PlayerSettings.defaultScreenWidth = 1920; PlayerSettings.defaultScreenHeight = 1080;
            PlayerSettings.fullScreenMode = FullScreenMode.FullScreenWindow;
            PlayerSettings.runInBackground = true;
            PlayerSettings.bakeCollisionMeshes = true;   // no collider cooking hitch when a space streams in

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[Lulu] project setup done");
        }

        /// <summary>
        /// The painterly pass (Lulu/Painterly; Roma's brief of 2026-11-12): URP's own full-screen pass feature on the
        /// renderer, after the sky and before the transparent things. Safe to run again: it finds its feature by name.
        /// To take it out: delete the "Painterly" feature from LuluRenderer.asset, or set TimeOfDay.painterly to 0.
        /// </summary>
        static void Painterly(UniversalRendererData rd)
        {
            var shader = Shader.Find("Lulu/Painterly");
            if (shader == null) { Debug.LogWarning("[Lulu] Lulu/Painterly not found: no painterly pass"); return; }
            const string matPath = Settings + "/Painterly.mat";
            var mat = AssetDatabase.LoadAssetAtPath<Material>(matPath);
            if (mat == null) { mat = new Material(shader); AssetDatabase.CreateAsset(mat, matPath); }
            mat.shader = shader;
            EditorUtility.SetDirty(mat);

            FullScreenPassRendererFeature feature = null;
            foreach (var f in rd.rendererFeatures)
                if (f is FullScreenPassRendererFeature fs && fs.name == "Painterly") feature = fs;
            if (feature == null)
            {
                feature = ScriptableObject.CreateInstance<FullScreenPassRendererFeature>();
                feature.name = "Painterly";
                AssetDatabase.AddObjectToAsset(feature, rd);
                rd.rendererFeatures.Add(feature);
                EditorUtility.SetDirty(rd);
                AssetDatabase.SaveAssets();
                // the renderer keeps a second list, of the features' file ids; without it the feature is dropped on load
                if (AssetDatabase.TryGetGUIDAndLocalFileIdentifier(feature, out string _, out long id))
                {
                    var so = new SerializedObject(rd);
                    var map = so.FindProperty("m_RendererFeatureMap");
                    map.arraySize = rd.rendererFeatures.Count;
                    map.GetArrayElementAtIndex(map.arraySize - 1).longValue = id;
                    so.ApplyModifiedPropertiesWithoutUndo();
                }
            }
            feature.passMaterial = mat;
            feature.passIndex = 0;
            feature.injectionPoint = FullScreenPassRendererFeature.InjectionPoint.BeforeRenderingTransparents;
            feature.fetchColorBuffer = true;
            feature.requirements = ScriptableRenderPassInput.None;
            feature.SetActive(true);
            EditorUtility.SetDirty(feature);
            EditorUtility.SetDirty(rd);
        }

        static Material Mat(string name, Shader sh, System.Action<Material> init)
        {
            string p = MatDir + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(p);
            if (m == null)
            {
                m = new Material(sh);
                AssetDatabase.CreateAsset(m, p);
            }
            else m.shader = sh;
            init(m);
            EditorUtility.SetDirty(m);
            return m;
        }

        static void Dir(string p)
        {
            if (AssetDatabase.IsValidFolder(p)) return;
            string parent = Path.GetDirectoryName(p).Replace('\\', '/');
            Dir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(p));
        }
    }
}
