using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>Windows builds. Batch: -executeMethod Lulu.EditorTools.BuildTools.BuildGame (or BuildLab).</summary>
    public static class BuildTools
    {
        [MenuItem("Lulu/Build Player/Game (Windows)")]
        public static void BuildGame() => Build("Builds/Lulu/Lulu.exe", new[] { "00_Boot", "10_Wasteland", "20_Library", "30_River", "40_HallTower" }, false);

        [MenuItem("Lulu/Build Player/Calibration Lab (Windows)")]
        public static void BuildLab() => Build("Builds/LuluLab/LuluLab.exe", new[] { "90_CalibrationLab" }, true);

        /// <summary>The lab build with the alpine meadow (91_AlpineLab) added: LuluLab.exe -alpine / -alpineshots / -alpinewalk
        /// goes straight into it (AlpineDirector.Redirect); without them it is the calibration lab as before. Not a
        /// development build, so no watermark in the shots.</summary>
        [MenuItem("Lulu/Build Player/Calibration Lab + Alpine (Windows)")]
        public static void BuildAlpine() => Build("Builds/LuluLab/LuluLab.exe", new[] { "90_CalibrationLab", "91_AlpineLab" }, false);

        static void Build(string path, string[] scenes, bool dev)
        {
            var opts = new BuildPlayerOptions
            {
                scenes = scenes.Select(s => "Assets/Lulu/Scenes/" + s + ".unity").ToArray(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = dev ? BuildOptions.Development : BuildOptions.None
            };
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[Lulu] build {path}: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
