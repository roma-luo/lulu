using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The boat's marks on the water (BoatWater): makes its material in Resources (so the shader and its instanced variant
    /// go into the build) and writes the parameters' defaults to Tools/boatfx/boatfx_default.json.
    ///   bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.BoatWaterSetup.Build -logFile Logs/boatwater_setup.log
    /// </summary>
    public static class BoatWaterSetup
    {
        const string Dir = "Assets/Lulu/Resources/Materials/Boat";
        const string MatPath = Dir + "/boat_ripple.mat";
        const string WaterDir = "Assets/Lulu/Resources/Materials/Water";
        const string SimPath = WaterDir + "/water_ripple_sim.mat";

        [MenuItem("Lulu/Art/Boat Water: Material and Default Parameters")]
        public static void Build()
        {
            var shader = Shader.Find("Lulu/BoatRipple");
            if (shader == null) { Debug.LogError("[Lulu] BoatWaterSetup: shader Lulu/BoatRipple not found"); return; }
            if (!AssetDatabase.IsValidFolder("Assets/Lulu/Resources/Materials")) AssetDatabase.CreateFolder("Assets/Lulu/Resources", "Materials");
            if (!AssetDatabase.IsValidFolder(Dir)) AssetDatabase.CreateFolder("Assets/Lulu/Resources/Materials", "Boat");
            var m = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (m == null) { m = new Material(shader) { name = "boat_ripple" }; AssetDatabase.CreateAsset(m, MatPath); }
            m.shader = shader;
            var g = new BoatFxGeneral();
            m.SetFloat("_Space", 0f);
            m.SetFloat("_RAir", g.riverAir); m.SetFloat("_GLight", g.gorgeLight); m.SetFloat("_GSky", g.gorgeSky);
            m.SetFloat("_GShadow", g.gorgeShadow); m.SetFloat("_GHaze", g.gorgeHaze);
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            AssetDatabase.SaveAssets();

            // (2026-12-01) the ripple field's simulation material (WaterRipples), so Hidden/Lulu/WaterRippleSim goes into the build
            var sim = Shader.Find("Hidden/Lulu/WaterRippleSim");
            if (sim == null) Debug.LogError("[Lulu] BoatWaterSetup: shader Hidden/Lulu/WaterRippleSim not found");
            else
            {
                if (!AssetDatabase.IsValidFolder(WaterDir)) AssetDatabase.CreateFolder("Assets/Lulu/Resources/Materials", "Water");
                var sm = AssetDatabase.LoadAssetAtPath<Material>(SimPath);
                if (sm == null) { sm = new Material(sim) { name = "water_ripple_sim" }; AssetDatabase.CreateAsset(sm, SimPath); }
                sm.shader = sim;
                EditorUtility.SetDirty(sm);
                AssetDatabase.SaveAssets();
                for (int pass = 0; pass < sm.passCount; pass++) ShaderUtil.CompilePass(sm, pass, true);
                foreach (var msg in ShaderUtil.GetShaderMessages(sim))
                    Debug.Log($"[Lulu] BoatWaterSetup sim shader message: {msg.severity} line {msg.line}: {msg.message} {msg.messageDetails}");
                Debug.Log("[Lulu] BoatWaterSetup: " + SimPath + ", sim shader has error: " + ShaderUtil.ShaderHasError(sim));
            }

            string json = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "boatfx", "boatfx_default.json"));
            Directory.CreateDirectory(Path.GetDirectoryName(json));
            File.WriteAllText(json, JsonUtility.ToJson(new BoatFxParams(), true));
            // compile the pass now (batchmode would only do it at build time) and report its messages
            ShaderUtil.CompilePass(m, 0, true);
            foreach (var msg in ShaderUtil.GetShaderMessages(shader))
                Debug.Log($"[Lulu] BoatWaterSetup shader message: {msg.severity} line {msg.line}: {msg.message} {msg.messageDetails}");
            Debug.Log("[Lulu] BoatWaterSetup: shader has error: " + ShaderUtil.ShaderHasError(shader));
            Debug.Log("[Lulu] BoatWaterSetup: " + MatPath + " (instancing on), defaults written to " + json);
        }
    }
}
