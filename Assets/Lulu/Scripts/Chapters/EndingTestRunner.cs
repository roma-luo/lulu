#if UNITY_EDITOR
using System.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-12-01: 「结局那边帮我设置一个 test 的快捷入口，可以让我直接在结局边上」) Editor-only test entry for the
    /// ending: Lulu/Test/Ending by the lake (Play). Starts the game in the night desert (without touching the saved scene:
    /// the start chapter is set on the running Game only), puts Lulu by the last sound at the lake's edge, and collects the
    /// night's three sounds one after another, so the ending (LakeFinale) plays just as it does in the game.
    /// Also works when the night desert is already playing.
    /// </summary>
    public class EndingTestRunner : MonoBehaviour
    {
        /// <summary>SessionState key set by the editor menu before it presses Play.</summary>
        public const string Key = "lulu.testEnding";
        /// <summary>SessionState key: record the ending to a video as well (Lulu/Test/Record ending video (Play)).</summary>
        public const string RecordKey = "lulu.recordEnding";
        static bool record;
        static readonly string[] Night = { "s4_insects", "s4_nightbird", "s4_ripples" };

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (!UnityEditor.SessionState.GetBool(Key, false)) return;
            UnityEditor.SessionState.SetBool(Key, false);
            record = UnityEditor.SessionState.GetBool(RecordKey, false);
            UnityEditor.SessionState.SetBool(RecordKey, false);
            // (after every Awake, before GameFlow.Start reads it: the running Game only, the scene file is not changed)
            if (Game.I != null) Game.I.startChapter = Chapter.NightDesert;
            Begin();
        }

        /// <summary>Run the test now (the night desert playing or about to start).</summary>
        public static void Begin()
        {
            var go = new GameObject("EndingTest");
            DontDestroyOnLoad(go);
            go.AddComponent<EndingTestRunner>();
        }

        IEnumerator Start()
        {
            Debug.Log("[Lulu] ending test: to the night desert's lake");
            float t0 = Time.time;
            // the night desert started, its sounds placed
            while (Time.time - t0 < 90f)
            {
                var g0 = Game.I;
                if (g0 != null && g0.lulu != null && g0.chapter == Chapter.NightDesert && SoundGarden.I != null && Sources(out _)) break;
                yield return null;
            }
            yield return new WaitForSeconds(2f);
            var g = Game.I;
            if (g == null || g.lulu == null || g.chapter != Chapter.NightDesert || !Sources(out var srcs))
            {
                Debug.LogWarning("[Lulu] ending test: the night desert or its three sounds did not come up; nothing done");
                Destroy(gameObject);
                yield break;
            }
            // Lulu by the last sound (the ripples at the shore), 2 m from it, facing it
            var last = srcs[2];
            Vector3 at = last.transform.position, lp = g.lulu.transform.position;
            Vector3 away = lp - at; away.y = 0f;
            if (away.sqrMagnitude < 0.01f) away = Vector3.back;
            Vector3 stand = at + away.normalized * 2f;
            if (Physics.Raycast(stand + Vector3.up * 5f, Vector3.down, out var hit, 20f, ~0, QueryTriggerInteraction.Ignore)) stand = hit.point + Vector3.up * 0.05f;
            Vector3 look = at - stand; look.y = 0f;
            g.lulu.Teleport(stand, look.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(look).eulerAngles.y : g.lulu.transform.eulerAngles.y);
            if (g.cam != null) g.cam.SnapBehind();
            // (Eva 2026-12-01: in the game she comes to the lake with many little lights following her) started straight in
            // the night desert she has none: she is given the queue she starts the game with, so the ending is seen as played
            if (g.swarm != null && g.swarm.columns.Count == 0) { Story.StartingQueue(g.swarm); Debug.Log("[Lulu] ending test: she is given the starting queue of lights"); }
            if (record) { record = false; EndingRecorder.Begin(); }
            yield return new WaitForSeconds(1f);
            // the night's three sounds collected, one after another (the music grows as in the game); the chapter then sees
            // the last one home and the ending plays
            foreach (var s in srcs)
            {
                var e = RhythmBook.For(s);
                if (e != null && !SoundGarden.I.Collected(e)) SoundGarden.I.CollectForTest(s);
                yield return new WaitForSeconds(1.5f);
            }
            Debug.Log("[Lulu] ending test: the night's sounds are home; the ending begins");
            Destroy(gameObject);
        }

        /// <summary>The night's three sounds, in Night's order (insects, night bird, ripples), once all are placed.</summary>
        static bool Sources(out SoundSource[] found)
        {
            found = new SoundSource[Night.Length];
            foreach (var s in FindObjectsByType<SoundSource>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            {
                var e = RhythmBook.For(s);
                if (e == null) continue;
                int i = System.Array.IndexOf(Night, e.id);
                if (i >= 0) found[i] = s;
            }
            foreach (var s in found) if (s == null) return false;
            return true;
        }
    }
}
#endif
