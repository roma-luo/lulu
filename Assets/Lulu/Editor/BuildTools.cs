using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>Windows builds. Batch: -executeMethod Lulu.EditorTools.BuildTools.BuildGame (or BuildLab).</summary>
    public static class BuildTools
    {
        /// <summary>
        /// The game's scenes, in route order: the one list the build, the editor's build settings (SceneBuilder.SetBuildList),
        /// the playtest package and Open Whole World read. (2026-11-25, TECH_PLAN §3: 40_Gorge and 50_NightDesert are listed
        /// before they exist, and a missing scene is simply left out (Existing), so each joins the build the day SceneBuilder
        /// makes it. 40_HallTower is out of the flow: its scene file and SceneBuilder.BuildHallTower stay, it is not built.)
        /// </summary>
        public static readonly string[] GameScenes = { "00_Boot", "10_Wasteland", "20_Library", "30_River", "40_Gorge", "50_NightDesert" };

        /// <summary>The names whose scene file exists (Assets/Lulu/Scenes/&lt;name&gt;.unity).</summary>
        public static string[] Existing(string[] names) => names.Where(n => System.IO.File.Exists("Assets/Lulu/Scenes/" + n + ".unity")).ToArray();

        [MenuItem("Lulu/Build Player/Game (Windows)")]
        public static void BuildGame() => Build("Builds/Lulu/Lulu.exe", Existing(GameScenes), false);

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
            Debug.Log($"[Lulu] building {path} from {string.Join(", ", scenes)}");
            var report = BuildPipeline.BuildPlayer(opts);
            Debug.Log($"[Lulu] build {path}: {report.summary.result}, {report.summary.totalSize / (1024 * 1024)} MB, {report.summary.totalErrors} errors");
            if (Application.isBatchMode && report.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
        }
    }
}
