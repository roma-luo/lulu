using System.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Roma 2026-11-26: "LULU" only at the end) Once she stands at the water's edge (Chapter5NightDesert's beat "end",
    /// R04) and the last view has settled, the title comes up in the night sky, slowly, and stays. It only watches the
    /// chapter (session E's file is not touched). What comes after the title (the credits, the way back) is not decided.
    /// </summary>
    public class EndingTitle : MonoBehaviour
    {
        public static float after = 6f;         // s at the water before the title starts (the last view takes ~5 s to settle)
        public static float fadeIn = 4f;        // s
        public static float centreY = -1f;      // (Eva 2026-12-01) where its middle is on the screen (0..1 from the top; below 0: near the top)

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (FindAnyObjectByType<EndingTitle>() != null) return;
            var go = new GameObject("EndingTitle");
            DontDestroyOnLoad(go);
            go.AddComponent<EndingTitle>();
        }

        IEnumerator Start()
        {
            while (true)
            {
                var c5 = Chapter5NightDesert.Current;
                if (c5 != null && c5.Beat == "end" && GameUI.I != null) break;
                yield return null;
            }
            yield return new WaitForSeconds(after);
            Debug.Log("[Lulu] ending: LULU in the sky over the lake");
            GameUI.I.ShowTitle("LULU", fadeIn, -1f, 0f, centreY);
        }
    }
}
