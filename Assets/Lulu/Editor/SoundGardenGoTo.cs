using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// (Eva 2026-11-30) Testing the Sound Garden: in Play, put Lulu 2 m from a garden sound, facing it, so it can be held at
    /// once (Lulu/Sound Garden/Go to sound). "Next uncollected" picks the nearest one not collected yet. Only moves her:
    /// the chapter's story is not skipped or changed.
    /// </summary>
    public static class SoundGardenGoTo
    {
        const string Root = "Lulu/Sound Garden/Go to sound (Play)/";

        [MenuItem(Root + "Next uncollected (nearest)", false, 0)] static void Next() => Go(null);
        [MenuItem(Root + "1 花海山/草丛的沙沙声")] static void G1a() => Go("s1_grass");
        [MenuItem(Root + "1 花海山/山顶的风")] static void G1b() => Go("s1_wind");
        [MenuItem(Root + "1 花海山/天上的大雁")] static void G1c() => Go("s1_geese");
        [MenuItem(Root + "2 荷花河/拍岸的水波")] static void G2a() => Go("s2_waves");
        [MenuItem(Root + "2 荷花河/跃出水面的鱼")] static void G2b() => Go("s2_fish");
        [MenuItem(Root + "2 荷花河/荷叶间的蛙鸣")] static void G2c() => Go("s2_frog");
        [MenuItem(Root + "3 岩壁日落/风吹起黄沙")] static void G3a() => Go("s3_sandwind");
        [MenuItem(Root + "3 岩壁日落/风滚草滚过地面")] static void G3b() => Go("s3_tumbleweed");
        [MenuItem(Root + "3 岩壁日落/踩在沙上的脚步")] static void G3c() => Go("s3_footsteps");
        [MenuItem(Root + "4 沙漠湖夜/夜晚的虫鸣")] static void G4a() => Go("s4_insects");
        [MenuItem(Root + "4 沙漠湖夜/夜鸟的呼唤")] static void G4b() => Go("s4_nightbird");
        [MenuItem(Root + "4 沙漠湖夜/水波轻推岸边")] static void G4c() => Go("s4_ripples");

        [MenuItem(Root + "Next uncollected (nearest)", true)] static bool CanGo() => Application.isPlaying;

        /// <summary>Testing the music: collect the nearest uncollected garden sound as if its rhythm had been tapped back.</summary>
        [MenuItem("Lulu/Sound Garden/Collect nearest sound (Play, test)")]
        static void CollectNearest()
        {
            var g = Game.I;
            if (!Application.isPlaying || g == null || g.lulu == null || SoundGarden.I == null) { Debug.LogWarning("[Lulu] garden: press Play first"); return; }
            Vector3 lp = g.lulu.transform.position;
            SoundSource best = null; float bestD = float.MaxValue;
            foreach (var s in Object.FindObjectsByType<SoundSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var e = RhythmBook.For(s);
                if (e == null || s.collected || SoundGarden.I.Collected(e)) continue;
                float d = Vector3.Distance(s.transform.position, lp);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best == null) { Debug.LogWarning("[Lulu] garden: no uncollected garden sound loaded"); return; }
            SoundGarden.I.CollectForTest(best);
            Debug.Log($"[Lulu] garden: collected {RhythmBook.For(best).id} for the test ({bestD:0} m away)");
        }

        const string OrbMenu = "Lulu/Sound Garden/Big test orbs";
        [MenuItem(OrbMenu)] static void ToggleOrbs() { SoundGarden.TestOrbs = !SoundGarden.TestOrbs; Debug.Log("[Lulu] garden: big test orbs " + (SoundGarden.TestOrbs ? "on" : "off")); }
        [MenuItem(OrbMenu, true)] static bool ToggleOrbsCheck() { Menu.SetChecked(OrbMenu, SoundGarden.TestOrbs); return true; }

        static void Go(string id)
        {
            var g = Game.I;
            if (!Application.isPlaying || g == null || g.lulu == null) { Debug.LogWarning("[Lulu] garden go-to: press Play first"); return; }
            Vector3 lp = g.lulu.transform.position;
            SoundSource best = null; float bestD = float.MaxValue;
            foreach (var s in Object.FindObjectsByType<SoundSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var e = RhythmBook.For(s);
                if (e == null) continue;
                if (id != null && e.id != id) continue;
                if (id == null && (s.collected || (SoundGarden.I != null && SoundGarden.I.Collected(e)))) continue;
                float d = Vector3.Distance(s.transform.position, lp);
                if (d < bestD) { bestD = d; best = s; }
            }
            if (best == null)
            {
                Debug.LogWarning($"[Lulu] garden go-to: {(id ?? "no uncollected sound")} is not in the loaded scenes (its space is not streamed in yet, or it was not placed: see the Console's 'garden: placed' lines)");
                return;
            }
            if (g.lulu.mode == MoveMode.Boat) { Debug.LogWarning("[Lulu] garden go-to: Lulu is in the boat; row there instead (the river's sounds are by the boat's lane)"); EditorGUIUtility.PingObject(best); Selection.activeGameObject = best.gameObject; return; }

            Vector3 at = best.transform.position;
            Vector3 away = lp - at; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            Vector3 stand = at + away.normalized * 2f;
            if (Physics.Raycast(stand + Vector3.up * 5f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore)) stand = hit.point + Vector3.up * 0.05f;
            else stand.y = at.y;
            Vector3 look = at - stand; look.y = 0f;
            float yaw = look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(look).eulerAngles.y : g.lulu.transform.eulerAngles.y;
            g.lulu.Teleport(stand, yaw);
            if (g.cam != null) g.cam.SnapBehind();
            Selection.activeGameObject = best.gameObject;
            Debug.Log($"[Lulu] garden go-to: Lulu by {RhythmBook.For(best).id} ({best.displayName}) at {at}; hold RMB to listen");
        }
    }
}
