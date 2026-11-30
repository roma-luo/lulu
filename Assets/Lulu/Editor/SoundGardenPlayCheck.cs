using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// Lulu/Sound Garden/Play Check (lab, pictures): opens 90_CalibrationLab, plays, lets GardenPlayCheck play the Sound
    /// Garden like a player (near, hold, a wrong rhythm, the right one, an early tap), stops, and opens again the scene
    /// that was open. Pictures and report.txt in Logs/sound_garden_check/ (2026-11-24).
    /// </summary>
    [InitializeOnLoad]
    public static class SoundGardenPlayCheck
    {
        const string Key = "lulu.gardenCheck", PrevKey = "lulu.gardenCheckPrev";
        const string Lab = "Assets/Lulu/Scenes/90_CalibrationLab.unity";
        static double startedAt;

        static SoundGardenPlayCheck()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode && SessionState.GetBool(Key, false))
                {
                    GardenPlayCheck.Finished = false;
                    new GameObject("GardenPlayCheck").AddComponent<GardenPlayCheck>();
                    startedAt = EditorApplication.timeSinceStartup;
                    EditorApplication.update -= Poll;
                    EditorApplication.update += Poll;
                }
                if (s == PlayModeStateChange.EnteredEditMode && SessionState.GetBool(Key, false))
                {
                    SessionState.EraseBool(Key);
                    EditorApplication.update -= Poll;
                    string prev = SessionState.GetString(PrevKey, "");
                    SessionState.EraseString(PrevKey);
                    if (!string.IsNullOrEmpty(prev) && prev != Lab) EditorSceneManager.OpenScene(prev, OpenSceneMode.Single);
                    Debug.Log("[Lulu] garden check: done, see Logs/sound_garden_check/report.txt");
                }
            };
        }

        [MenuItem("Lulu/Sound Garden/Play Check (lab, pictures)", priority = 60)]
        public static void Run()
        {
            if (EditorApplication.isPlaying) return;
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            SessionState.SetString(PrevKey, EditorSceneManager.GetActiveScene().path);
            EditorSceneManager.OpenScene(Lab, OpenSceneMode.Single);
            SessionState.SetBool(Key, true);
            EditorApplication.isPlaying = true;
        }

        static void Poll()
        {
            if (!EditorApplication.isPlaying) return;
            bool timeUp = EditorApplication.timeSinceStartup - startedAt > 180.0;
            if (GardenPlayCheck.Finished || timeUp)
            {
                if (timeUp) Debug.LogWarning("[Lulu] garden check: stopped after 3 minutes");
                EditorApplication.update -= Poll;
                EditorApplication.isPlaying = false;
            }
        }
    }
}
