using UnityEditor;
using UnityEditor.SceneManagement;

namespace Lulu.EditorTools
{
    /// <summary>
    /// (Eva 2026-11-23) Test starts from the menu, for what otherwise needs a command-line switch in a build.
    /// Lulu/Test/Chapter 1 from the Cliff Tip: plays from Boot straight to the end of chapter 1 (no title), Lulu 2 m from the big
    /// flower: a left click on it and he jumps (Glide_Jump), drifts into the clouds (Glide_Loop), and the stream takes over.
    /// Same as a build's -ch1-end. Only for this one Play.
    /// Lulu/Test/Always Start at the Cliff Tip (a tick): while on, the ordinary Play button starts there too (with the meadow
    /// or Boot scene open); off again to play the chapter from its beginning.
    /// </summary>
    [InitializeOnLoad]
    public static class TestStarts
    {
        const string Ch1End = "lulu.ch1End";
        const string AlwaysKey = "lulu.ch1EndAlways";
        const string AlwaysMenu = "Lulu/Test/Always Start at the Cliff Tip";

        static TestStarts()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.ExitingEditMode && EditorPrefs.GetBool(AlwaysKey, false))
                {
                    string active = EditorSceneManager.GetActiveScene().name;
                    if (active == "10_Wasteland" || active == "00_Boot") SessionState.SetBool(Ch1End, true);
                }
                if (s == PlayModeStateChange.EnteredEditMode) SessionState.EraseBool(Ch1End);
            };
        }

        [MenuItem("Lulu/Test/Chapter 1 from the Cliff Tip (glide into the stream)")]
        static void Chapter1CliffTip()
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene("Assets/Lulu/Scenes/10_Wasteland.unity", OpenSceneMode.Single);
            SessionState.SetBool(Ch1End, true);
            EditorApplication.isPlaying = true;
        }

        [MenuItem(AlwaysMenu)]
        static void ToggleAlways() => EditorPrefs.SetBool(AlwaysKey, !EditorPrefs.GetBool(AlwaysKey, false));

        [MenuItem(AlwaysMenu, true)]
        static bool ToggleAlwaysCheck() { Menu.SetChecked(AlwaysMenu, EditorPrefs.GetBool(AlwaysKey, false)); return true; }
    }
}
