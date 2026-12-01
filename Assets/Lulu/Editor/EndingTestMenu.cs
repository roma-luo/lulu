using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// (Eva 2026-12-01) Lulu/Test/Ending by the lake (Play): straight to the ending. Not playing: presses Play and the game
    /// starts in the night desert, Lulu by the lake, the night's three sounds collected one after another, and the ending
    /// plays (EndingTestRunner). Already playing in the night desert: the same, from where she is. The scene is not changed
    /// (nothing to save afterwards).
    /// </summary>
    public static class EndingTestMenu
    {
        const string Menu = "Lulu/Test/Ending by the lake (Play)";

        [MenuItem(Menu, false, 30)]
        static void Run()
        {
            if (Application.isPlaying)
            {
                if (Game.I != null && Game.I.chapter == Chapter.NightDesert) { EndingTestRunner.Begin(); return; }
                Debug.LogWarning("[Lulu] ending test: stop Play first (or be in the night desert), then choose it again");
                return;
            }
            SessionState.SetBool(EndingTestRunner.Key, true);
            EditorApplication.EnterPlaymode();
        }
    }
}
