using System.IO;
using System.IO.Compression;
using System.Linq;
using UnityEditor;
using UnityEditor.Build.Reporting;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// One zip for playtesters and the second-computer test: the whole game, the calibration lab, and a
    /// short instruction sheet. Logs land in playtest_logs next to each .exe.
    /// Batch: -executeMethod Lulu.EditorTools.PlaytestPackage.Build → Builds/Lulu_playtest_YYYYMMDD.zip
    /// </summary>
    public static class PlaytestPackage
    {
        const string Root = "Builds/Playtest";

        [MenuItem("Lulu/Build Player/Playtest Package (zip)")]
        public static void Build()
        {
            if (Directory.Exists(Root)) Directory.Delete(Root, true);
            bool ok = Player(Root + "/Lulu/Lulu.exe", new[] { "00_Boot", "10_Wasteland", "20_Library", "30_River", "40_HallTower" })
                   && Player(Root + "/LuluLab/LuluLab.exe", new[] { "90_CalibrationLab" });
            if (!ok) { if (Application.isBatchMode) EditorApplication.Exit(1); return; }
            File.WriteAllText(Root + "/试玩说明 README.txt", Instructions, new System.Text.UTF8Encoding(true));
            File.WriteAllText(Root + "/Explore the world.bat", "@echo off\r\nstart \"\" \"%~dp0Lulu\\Lulu.exe\" -explore\r\n");
            string zip = $"Builds/Lulu_playtest_{System.DateTime.Now:yyyyMMdd}.zip";
            if (File.Exists(zip)) File.Delete(zip);
            ZipFile.CreateFromDirectory(Root, zip, System.IO.Compression.CompressionLevel.Optimal, false);
            Debug.Log($"[Lulu] playtest package: {zip} ({new FileInfo(zip).Length / (1024 * 1024)} MB)");
        }

        static bool Player(string path, string[] scenes)
        {
            var report = BuildPipeline.BuildPlayer(new BuildPlayerOptions
            {
                scenes = scenes.Select(s => "Assets/Lulu/Scenes/" + s + ".unity").ToArray(),
                locationPathName = path,
                target = BuildTarget.StandaloneWindows64,
                options = BuildOptions.None
            });
            Debug.Log($"[Lulu] build {path}: {report.summary.result}");
            // the burst debug folder is not needed by testers
            foreach (var d in Directory.GetDirectories(Path.GetDirectoryName(path), "*DoNotShip")) Directory.Delete(d, true);
            return report.summary.result == BuildResult.Succeeded;
        }

        const string Instructions =
@"LULU · 试玩包 / playtest build（灰盒）

这是灰盒版本：没有正式美术，声音和音乐都是临时合成的。请用键盘加鼠标，最好戴耳机。

一、调音测试场  LuluLab\LuluLab.exe（约 20 分钟）
  1. 按 F1 打开右侧面板，在 Tester 里填上你的名字。
  2. 按 1、2、3、4 切换四种调音方法（A 慢慢拧准、C 描线、F 合拢、H 音高），每种方法都把五个声音试一遍：
     地底低鸣、风滚草（会滚动，要按住 Shift 追）、翻书、交谈（两个机器人）、风。
  3. 走近会发光的地方，按住鼠标右键开始调音。玩的过程中请不要看说明，第一次就靠自己摸索。
  4. 玩完后请回答：每种方法，你是否知道该做什么？哪一种最像“在听”？30 秒的交谈能不能忍？风散开时你觉得是 bug 吗？

二、完整游戏  Lulu\Lulu.exe（约 30 到 40 分钟，中途不能存档）
  WASD 走，Shift 小跑，鼠标转镜头，按住右键调音，左键在回忆和黑暗里用，Tab 打开声音册，Esc 暂停。
  画面全黑、完全没有声音的时候，游戏并没有卡死。

三、逛世界（可选）  双击 Explore the world.bat
  没有剧情，整个世界一次加载，可以从荒原一路走到塔下，看空间布局和距离感。
  WASD 走，Shift 小跑，Ctrl 六倍速，F 飞行（Q/E 升降），数字键 1 到 8 跳到各个地点，M 开关地图。

四、交回
  请把 Lulu\playtest_logs 和 LuluLab\playtest_logs 两个文件夹打包发回来。
  里面记录了每次调音用了多久、失败了几次，以及每一章玩了几分钟。

--
This is a greybox build: no final art, placeholder sound. Keyboard and mouse, headphones recommended.
Lab: F1 panel, enter your name; keys 1-4 switch methods; try all five sounds with each; hold RMB near a glowing sound.
Game: no saving. Total black and silence after the fall is part of the game.
Send back both playtest_logs folders.
";
    }
}
