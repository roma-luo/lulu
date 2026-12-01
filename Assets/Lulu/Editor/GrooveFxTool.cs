using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The fluid groove's parameter files (GrooveFx): Tools/groovefx/groovefx_default.json (the code's defaults) and
    /// groovefx_legacy.json (the same with general.fluid 0: Eva's first version, for "before" pictures).
    /// batchmode: bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.GrooveFxTool.WriteDefaults -logFile Logs/groovefx.log
    /// </summary>
    public static class GrooveFxTool
    {
        [MenuItem("Lulu/Sound Garden/Write groovefx defaults")]
        public static void WriteDefaults()
        {
            string dir = Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Tools", "groovefx"));
            Directory.CreateDirectory(dir);
            var fx = new GrooveFx();
            File.WriteAllText(Path.Combine(dir, "groovefx_default.json"), JsonUtility.ToJson(fx, true));
            fx.general.fluid = 0f;
            File.WriteAllText(Path.Combine(dir, "groovefx_legacy.json"), JsonUtility.ToJson(fx, true));
            Debug.Log("[Lulu] groovefx defaults written to " + dir);
        }

        /// <summary>Resources/SoundGarden/garden_props.asset: the prefabs the Sound Garden places at runtime (GardenProps).
        /// batchmode: bash Tools/cli/unity.sh -quit -executeMethod Lulu.EditorTools.GrooveFxTool.WriteGardenProps -logFile Logs/groovefx.log</summary>
        [MenuItem("Lulu/Sound Garden/Write garden props")]
        public static void WriteGardenProps()
        {
            const string folder = "Assets/Lulu/Resources/SoundGarden", path = folder + "/garden_props.asset";
            const string tumble = "Assets/Lulu/Prefabs/prop/prop_tumbleweed.prefab";
            if (!AssetDatabase.IsValidFolder(folder)) AssetDatabase.CreateFolder("Assets/Lulu/Resources", "SoundGarden");
            var props = AssetDatabase.LoadAssetAtPath<GardenProps>(path);
            bool fresh = props == null;
            if (fresh) props = ScriptableObject.CreateInstance<GardenProps>();
            props.tumbleweed = AssetDatabase.LoadAssetAtPath<GameObject>(tumble);
            if (props.tumbleweed == null) Debug.LogError("[Lulu] garden props: no prefab at " + tumble);
            if (fresh) AssetDatabase.CreateAsset(props, path); else EditorUtility.SetDirty(props);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] garden props written to " + path + " (tumbleweed: " + (props.tumbleweed != null ? props.tumbleweed.name : "none") + ")");
        }
    }
}
