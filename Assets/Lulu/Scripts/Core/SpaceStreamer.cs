using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// One continuous take, five spaces (plan 02). Spaces are additive scenes in one shared world frame;
    /// nothing is teleported. The next space is preloaded before Lulu can see the seam and the old one
    /// unloaded once it is behind him. See Docs/TECH_PLAN.md section 3 for the four transition points.
    /// </summary>
    public class SpaceStreamer : MonoBehaviour
    {
        public const string Wasteland = "10_Wasteland", Library = "20_Library", River = "30_River", HallTower = "40_HallTower";

        readonly HashSet<string> loading = new HashSet<string>();

        public bool IsLoaded(string scene) => SceneManager.GetSceneByName(scene).isLoaded;

        public void Load(string scene)
        {
            if (IsLoaded(scene) || loading.Contains(scene)) return;
            if (!Application.CanStreamedLevelBeLoaded(scene)) { Debug.LogWarning("[Lulu] scene not in build: " + scene); return; }
            StartCoroutine(LoadRoutine(scene));
        }

        IEnumerator LoadRoutine(string scene)
        {
            loading.Add(scene);
            var op = SceneManager.LoadSceneAsync(scene, LoadSceneMode.Additive);
            op.priority = 0; // low priority: keeps the frame rate while streaming
            while (!op.isDone) yield return null;
            loading.Remove(scene);
            Debug.Log($"[Lulu] streamed in {scene}");
        }

        public void Unload(string scene)
        {
            if (!IsLoaded(scene)) return;
            SceneManager.UnloadSceneAsync(scene);
            Debug.Log($"[Lulu] streamed out {scene}");
        }

        public bool AllLoaded(params string[] scenes)
        {
            foreach (var s in scenes) if (!IsLoaded(s)) return false;
            return true;
        }

        public IEnumerator WaitLoaded(string scene)
        {
            Load(scene);
            while (!IsLoaded(scene)) yield return null;
        }
    }
}
