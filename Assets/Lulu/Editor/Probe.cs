using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>Debug helper: what blocks a capsule moving through a scene. Batch only.</summary>
    public static class Probe
    {
        public static void Library()
        {
            EditorSceneManager.OpenScene("Assets/Lulu/Scenes/20_Library.unity");
            Physics.SyncTransforms();
            Cast(new Vector3(12f, 8.05f, 419.9f), Vector3.right, 30f);
            Cast(new Vector3(-12f, 8.05f, 420f), Vector3.left, 30f);
            Cast(new Vector3(0f, 8.05f, 425f), Vector3.forward, 40f);
            Cast(new Vector3(0f, 8.05f, 400f), Vector3.forward, 15f);
        }

        /// <summary>Where the river's sound sources and the things beside them are (renderer bounds), 2026-11-14.</summary>
        public static void RiverSources()
        {
            EditorSceneManager.OpenScene("Assets/Lulu/Scenes/30_River.unity");
            foreach (var s in Object.FindObjectsByType<SoundSource>(FindObjectsSortMode.None))
                Debug.Log($"[Probe] source {s.name} at {s.transform.position}");
            foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsSortMode.None))
            {
                if (t.name != "lotus_seed_head") continue;
                foreach (var r in t.GetComponentsInChildren<Renderer>())
                    Debug.Log($"[Probe] {t.name}/{r.name} bounds {r.bounds.center} size {r.bounds.size} enabled {r.enabled} mat {(r.sharedMaterial != null ? r.sharedMaterial.name : "null")}");
            }
        }

        static void Cast(Vector3 feet, Vector3 dir, float dist)
        {
            Vector3 p1 = feet + Vector3.up * 0.25f, p2 = feet + Vector3.up * 0.85f;
            var hits = Physics.CapsuleCastAll(p1, p2, 0.22f, dir, dist);
            System.Array.Sort(hits, (a, b) => a.distance.CompareTo(b.distance));
            var sb = new System.Text.StringBuilder($"[Probe] from {feet} dir {dir}: ");
            foreach (var h in hits) sb.Append($"{h.collider.name}@{h.distance:F2} ({h.collider.GetType().Name}, {h.point}) ; ");
            Debug.Log(sb.ToString());
        }
    }
}
