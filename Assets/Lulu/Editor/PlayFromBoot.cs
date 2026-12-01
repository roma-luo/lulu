using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The camera, Lulu and everything else persistent live in 00_Boot; the space scenes are only geometry and
    /// story. So pressing Play always starts from Boot, in the space that is open (the lab plays on its own).
    /// Lulu/Open Whole World opens every space together, to look at the one continuous world in the Scene view.
    /// </summary>
    [InitializeOnLoad]
    public static class PlayFromBoot
    {
        const string Boot = "Assets/Lulu/Scenes/00_Boot.unity";

        static PlayFromBoot()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s != PlayModeStateChange.ExitingEditMode) return;
                string active = EditorSceneManager.GetActiveScene().name;
                SessionState.SetString("lulu.playFrom", active);
                EditorSceneManager.playModeStartScene = active == "90_CalibrationLab" ? null : AssetDatabase.LoadAssetAtPath<SceneAsset>(Boot);
            };
        }

        [MenuItem("Lulu/Open Whole World")]
        public static void OpenWholeWorld()
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(Boot, OpenSceneMode.Single);
            foreach (var n in BuildTools.Existing(BuildTools.GameScenes))
                if (n != "00_Boot")
                EditorSceneManager.OpenScene("Assets/Lulu/Scenes/" + n + ".unity", OpenSceneMode.Additive);
            var view = SceneView.lastActiveSceneView;
            if (view != null)
            {
                view.LookAt(new Vector3(0, 60, 950), Quaternion.Euler(60, 0, 0), 900f);
                view.Repaint();
            }
        }
    }
}
