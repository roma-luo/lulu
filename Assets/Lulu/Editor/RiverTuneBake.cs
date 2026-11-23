using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The stream's tuned numbers into the build (2026-11-23). Tools/river/river_tune.json is where the stream is tuned
    /// (Lulu.exe -river-tune); without that switch the game used RiverLight's defaults in code, which are not kept in step
    /// with it: a plain run of Lulu.exe did not show the tuned stream. Before every build the file is copied to
    /// Assets/Lulu/Resources/River/river_tune.json, and RiverLight reads that copy when no -river-tune is given.
    /// </summary>
    public class RiverTuneBake : IPreprocessBuildWithReport
    {
        public const string Source = "Tools/river/river_tune.json";
        public const string Baked = "Assets/Lulu/Resources/River/river_tune.json";
        public int callbackOrder => 0;

        public void OnPreprocessBuild(BuildReport report) => Bake();

        [MenuItem("Lulu/Art/Bake River Tune")]
        public static void Bake()
        {
            if (!File.Exists(Source)) { Debug.LogWarning("[Lulu] RiverTuneBake: no " + Source); return; }
            string text = File.ReadAllText(Source);
            Directory.CreateDirectory(Path.GetDirectoryName(Baked));
            if (File.Exists(Baked) && File.ReadAllText(Baked) == text) { Debug.Log("[Lulu] RiverTuneBake: the baked copy is up to date"); return; }
            File.WriteAllText(Baked, text);
            AssetDatabase.ImportAsset(Baked, ImportAssetOptions.ForceSynchronousImport);
            Debug.Log("[Lulu] RiverTuneBake: " + Source + " -> " + Baked);
        }
    }
}
