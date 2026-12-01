using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// Lulu/Sound Garden (Docs/SOUND_GARDEN.md): put an element's sound where the Scene view is looking, make the
    /// selection's children dance, and check what is still missing (recordings, stems).
    /// </summary>
    public static class SoundGardenMenu
    {
        const string Root = "Lulu/Sound Garden/";

        [MenuItem(Root + "Place sound/1 花海山/草丛的沙沙声")] static void P1a() => Place("s1_grass");
        [MenuItem(Root + "Place sound/1 花海山/山顶的风")] static void P1b() => Place("s1_wind");
        [MenuItem(Root + "Place sound/1 花海山/天上的大雁")] static void P1c() => Place("s1_geese");
        [MenuItem(Root + "Place sound/2 荷花河/跃出水面的鱼")] static void P2a() => Place("s2_fish");
        [MenuItem(Root + "Place sound/2 荷花河/拍岸的水波")] static void P2b() => Place("s2_waves");
        [MenuItem(Root + "Place sound/2 荷花河/荷叶间的蛙鸣")] static void P2c() => Place("s2_frog");
        [MenuItem(Root + "Place sound/3 岩壁日落/风吹起黄沙")] static void P3a() => Place("s3_sandwind");
        [MenuItem(Root + "Place sound/3 岩壁日落/风滚草滚过地面")] static void P3b() => Place("s3_tumbleweed");
        [MenuItem(Root + "Place sound/3 岩壁日落/踩在沙上的脚步")] static void P3c() => Place("s3_footsteps");
        [MenuItem(Root + "Place sound/4 沙漠湖夜/水波轻推岸边")] static void P4a() => Place("s4_ripples");
        [MenuItem(Root + "Place sound/4 沙漠湖夜/夜晚的虫鸣")] static void P4b() => Place("s4_insects");
        [MenuItem(Root + "Place sound/4 沙漠湖夜/夜鸟的呼唤")] static void P4c() => Place("s4_nightbird");

        /// <summary>A SoundSource for the element, on the ground under the Scene view's pivot, in the active scene.</summary>
        public static SoundSource Place(string id)
        {
            var e = RhythmBook.Get(id);
            if (e == null) { Debug.LogError("[Lulu] garden: no element " + id); return null; }
            Vector3 p = Vector3.zero;
            var sv = SceneView.lastActiveSceneView;
            if (sv != null)
            {
                p = sv.pivot;
                if (Physics.Raycast(p + Vector3.up * 50f, Vector3.down, out var hit, 200f)) p = hit.point;
            }
            var go = new GameObject("garden_" + id);
            Undo.RegisterCreatedObjectUndo(go, "Place garden sound");
            go.transform.position = p + Vector3.up * 0.9f;
            var s = go.AddComponent<SoundSource>();
            s.gardenId = id;
            s.displayName = e.name;
            s.kind = SoundKind.None;          // no synth placeholder: its real recording calls instead (SoundGarden)
            s.fireflyColor = e.color;
            s.radius = 3f;
            Selection.activeGameObject = go;
            EditorSceneManager.MarkSceneDirty(go.scene);
            Debug.Log($"[Lulu] garden: placed {id} ({e.name}) at {go.transform.position}", go);
            return s;
        }

        [MenuItem(Root + "Make selection's children dance (BeatSwayGroup)")]
        static void AddGroup()
        {
            foreach (var go in Selection.gameObjects)
            {
                if (go.GetComponent<BeatSwayGroup>() != null) continue;
                Undo.AddComponent<BeatSwayGroup>(go);
                EditorSceneManager.MarkSceneDirty(go.scene);
            }
        }

        [MenuItem(Root + "Check")]
        public static void Check()
        {
            int placed = 0;
            foreach (var s in Object.FindObjectsByType<SoundSource>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (string.IsNullOrEmpty(s.gardenId)) continue;
                placed++;
                if (RhythmBook.Get(s.gardenId) == null) Debug.LogWarning($"[Lulu] garden: {s.name} has an unknown gardenId '{s.gardenId}'", s);
                if (s.kind != SoundKind.None) Debug.LogWarning($"[Lulu] garden: {s.name} has kind {s.kind}: its synth placeholder will play; garden sounds use None", s);
            }
            Debug.Log($"[Lulu] garden: {placed} garden sounds in the open scenes");
            foreach (var e in RhythmBook.All)
            {
                int clips = Resources.LoadAll<AudioClip>(e.ClipFolder).Length;
                bool stem = Resources.Load<AudioClip>("Music/" + e.Layer) != null;
                Debug.Log($"[Lulu] garden: {e.id,-14} {e.name}  recordings {clips}  stem {(stem ? "yes" : "no")}");
            }
            foreach (var sc in RhythmBook.Scenes)
                Debug.Log($"[Lulu] garden: base {sc}  stem {(Resources.Load<AudioClip>("Music/garden_base_" + sc) != null ? "yes" : "no")}");
        }
    }
}
