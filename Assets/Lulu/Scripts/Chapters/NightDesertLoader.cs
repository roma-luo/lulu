using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// Streams 50_NightDesert in while the gorge is walked (plan §4.3: nothing in chapter 4's script is changed). Made at
    /// start-up in the persistent world; checks twice a second: chapter 4, and the gorge's furthest s past preloadGorgeS.
    /// </summary>
    public class NightDesertLoader : MonoBehaviour
    {
        public static float preloadGorgeS = 450f;
        float next;
        bool asked;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Make()
        {
            var go = new GameObject("NightDesertLoader");
            DontDestroyOnLoad(go);
            go.AddComponent<NightDesertLoader>();
        }

        void Update()
        {
            if (Time.unscaledTime < next) return;
            next = Time.unscaledTime + 0.5f;
            var g = Game.I;
            if (g == null || g.streamer == null) return;
            if (g.chapter != Chapter.Gorge) { asked = false; return; }
            if (asked) return;
            var gd = GorgeDirector.Current;
            if (gd == null || gd.MaxS < preloadGorgeS) return;
            asked = true;
            if (!SpaceStreamer.InBuild(SpaceStreamer.NightDesert)) return;
            Debug.Log($"[Lulu] night desert: streaming in (gorge s {gd.MaxS:0})");
            g.streamer.Load(SpaceStreamer.NightDesert);
        }
    }
}
