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
        public static void BuildGame()
        {
            ApplyPackaging();
            Build("Builds/Lulu/Lulu.exe", Existing(GameScenes), false);
        }

        /// <summary>The game's own icon (Roma 2026-12-01). Square RGBA png, 512 x 512.</summary>
        public const string IconPath = "Assets/Lulu/Art/lulu_icon.png";

        /// <summary>
        /// (2026-12-01) Getting ready to ship: the icon's import settings, the icon as the Windows player's application icon
        /// (every size) and the default icon, so the exe and the window's title bar carry it; Unity's splash screen off
        /// (Unity 6: optional on Personal too). Writes the name, company, version, resolution and window mode to the log,
        /// without changing them. Safe to run again. BuildGame runs it first.
        /// Batch: -executeMethod Lulu.EditorTools.BuildTools.ApplyPackaging
        /// </summary>
        [MenuItem("Lulu/Build Player/Apply Packaging (icon, splash)")]
        public static void ApplyPackaging()
        {
            // the icon: imported as it is (no compression, no mipmaps, no resizing), readable for the build's icon resizer
            if (!System.IO.File.Exists(IconPath)) Debug.LogError($"[Lulu] packaging: no icon at {IconPath}");
            else
            {
                if (AssetImporter.GetAtPath(IconPath) == null) AssetDatabase.ImportAsset(IconPath, ImportAssetOptions.ForceSynchronousImport);
                var ti = AssetImporter.GetAtPath(IconPath) as TextureImporter;
                if (ti == null) Debug.LogError($"[Lulu] packaging: {IconPath} is not imported as a texture");
                else
                {
                    bool dirty = false;
                    void Set<T>(T now, T want, System.Action<T> set) { if (!Equals(now, want)) { set(want); dirty = true; } }
                    Set(ti.textureType, TextureImporterType.Default, v => ti.textureType = v);
                    Set(ti.textureShape, TextureImporterShape.Texture2D, v => ti.textureShape = v);
                    Set(ti.sRGBTexture, true, v => ti.sRGBTexture = v);
                    Set(ti.alphaSource, TextureImporterAlphaSource.FromInput, v => ti.alphaSource = v);
                    Set(ti.alphaIsTransparency, true, v => ti.alphaIsTransparency = v);
                    Set(ti.npotScale, TextureImporterNPOTScale.None, v => ti.npotScale = v);
                    Set(ti.mipmapEnabled, false, v => ti.mipmapEnabled = v);     // (an icon is drawn at fixed sizes; the build resizes it itself)
                    Set(ti.isReadable, true, v => ti.isReadable = v);
                    Set(ti.textureCompression, TextureImporterCompression.Uncompressed, v => ti.textureCompression = v);
                    Set(ti.maxTextureSize, 1024, v => ti.maxTextureSize = v);
                    Set(ti.filterMode, FilterMode.Bilinear, v => ti.filterMode = v);
                    Set(ti.wrapMode, TextureWrapMode.Clamp, v => ti.wrapMode = v);
                    if (dirty) { ti.SaveAndReimport(); Debug.Log("[Lulu] packaging: icon import settings set"); }
                }
                var icon = AssetDatabase.LoadAssetAtPath<Texture2D>(IconPath);
                if (icon == null) Debug.LogError($"[Lulu] packaging: could not load {IconPath} as a Texture2D");
                else
                {
                    Debug.Log($"[Lulu] packaging: icon {IconPath} {icon.width}x{icon.height}");
                    // the Windows player: every application icon size is this one picture
                    var standalone = UnityEditor.Build.NamedBuildTarget.Standalone;
                    int[] sizes = PlayerSettings.GetIconSizes(standalone, IconKind.Application);
                    var list = new Texture2D[sizes.Length];
                    for (int i = 0; i < list.Length; i++) list[i] = icon;
                    PlayerSettings.SetIcons(standalone, list, IconKind.Application);
                    Debug.Log($"[Lulu] packaging: standalone application icon set for sizes {string.Join(", ", sizes)}");
                    // the default icon (Player Settings' top field; what a platform without its own icons uses)
                    try
                    {
                        PlayerSettings.SetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, new[] { icon }, IconKind.Any);
                        var back = PlayerSettings.GetIcons(UnityEditor.Build.NamedBuildTarget.Unknown, IconKind.Any);
                        Debug.Log($"[Lulu] packaging: default icon {(back != null && back.Length > 0 && back[0] == icon ? "set" : "NOT set (read back differs)")}");
                    }
                    catch (System.Exception e) { Debug.LogWarning("[Lulu] packaging: default icon not set: " + e.Message); }
                    var check = PlayerSettings.GetIcons(standalone, IconKind.Application);
                    int ok = 0; foreach (var t in check) if (t == icon) ok++;
                    Debug.Log($"[Lulu] packaging: standalone icons read back {ok}/{check.Length} are the Lulu icon");
                }
            }

            // Unity's splash screen off (Unity 6 made the "Made with Unity" splash optional for Personal)
            PlayerSettings.SplashScreen.show = false;
            PlayerSettings.SplashScreen.showUnityLogo = false;
            if (PlayerSettings.SplashScreen.show || PlayerSettings.SplashScreen.showUnityLogo)
                Debug.LogWarning($"[Lulu] packaging: splash could not be turned off (show {PlayerSettings.SplashScreen.show}, showUnityLogo {PlayerSettings.SplashScreen.showUnityLogo})");
            else Debug.Log("[Lulu] packaging: splash off");

            // the rest: written down, not changed (Roma decides)
            Debug.Log($"[Lulu] packaging: productName '{PlayerSettings.productName}', companyName '{PlayerSettings.companyName}', bundleVersion '{PlayerSettings.bundleVersion}', " +
                      $"default {PlayerSettings.defaultScreenWidth}x{PlayerSettings.defaultScreenHeight}, fullScreenMode {PlayerSettings.fullScreenMode} ({(int)PlayerSettings.fullScreenMode}), " +
                      $"resizableWindow {PlayerSettings.resizableWindow}, runInBackground {PlayerSettings.runInBackground}, " +
                      $"visibleInBackground {PlayerSettings.visibleInBackground}, defaultIsNativeResolution {PlayerSettings.defaultIsNativeResolution}");
            AssetDatabase.SaveAssets();
        }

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
