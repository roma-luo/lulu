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
