using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-11-30: 「河到峡谷的沙滩上的石头，Lulu 会直接穿过去」) The gorge's generated rocks (the props named env_* with
    /// rock / stone / boulder in the name: env_gorge_river_rock, env_alpine_stones, env_alpine_boulder_b) are drawn only: Lulu
    /// walked straight through them on the beach where she steps off the boat. Once the gorge's props are there, each rock
    /// gets a simple collider of its own size (an upright capsule round its bounds, a little inside them so she comes up to
    /// the stone and does not stop short of it). Stones lower than her step (CharacterController.stepOffset) get a box she can
    /// step onto. The boat does not use physics (Chapter4Gorge.Rocks keeps its own obstacles), so this changes nothing on
    /// the water. The colliders live in the gorge's scene and go with it.
    /// </summary>
    public class GorgeRockColliders : MonoBehaviour
    {
        static GorgeRockColliders inst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst != null) return;
            var go = new GameObject("GorgeRockColliders");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<GorgeRockColliders>();
        }

        [Tooltip("The collider's radius as a share of the rock's half size across")] public float radiusShare = 0.8f;
        [Tooltip("Rocks lower than this (m) get a flat box to step onto instead of a capsule")] public float lowStone = 0.3f;
        [Tooltip("Rocks wider than this (m) are left alone (a scatter drawn as one mesh would become one big wall)")] public float maxAcross = 4f;

        GorgeDirector done;
        string stats = "";
        float nextLook;

        void Update()
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 1f;
            var gd = GorgeDirector.Current;
            if (gd == null || gd == done) return;
            int n = Build();
            if (n < 0) return;          // (the props are not there yet: look again in a second)
            done = gd;
            Debug.Log($"[Lulu] gorge rocks: {n} colliders added ({stats}), Lulu no longer walks through the stones");
        }

        int Build()
        {
            var props = FindObjectsByType<GorgePropTint>(FindObjectsSortMode.None);
            if (props.Length == 0) return -1;
            Transform holder = null;
            int n = 0, skippedBig = 0;
            float biggest = 0f;
            foreach (var prop in props)
            {
                string nm = prop.name.ToLowerInvariant();
                if (!nm.StartsWith("env_") || !(nm.Contains("rock") || nm.Contains("stone") || nm.Contains("boulder"))) continue;
                if (prop.GetComponentInChildren<Collider>(true) != null) continue;
                var rs = prop.GetComponentsInChildren<Renderer>(true);
                if (rs.Length == 0) continue;
                if (holder == null)
                {
                    holder = new GameObject("GorgeRockColliders (Eva)").transform;
                    SceneManager.MoveGameObjectToScene(holder.gameObject, prop.gameObject.scene);
                }
                foreach (var r in rs)
                {
                    if (!(r is MeshRenderer) && !(r is SkinnedMeshRenderer)) continue;
                    Bounds b = r.bounds;
                    if (b.size.x < 0.08f && b.size.z < 0.08f) continue;
                    // a whole scatter of stones drawn as one mesh, or a piece of wall: not one round stone, left alone
                    if (Mathf.Max(b.size.x, b.size.z) > maxAcross) { skippedBig++; continue; }
                    biggest = Mathf.Max(biggest, Mathf.Max(b.size.x, b.size.z));
                    var go = new GameObject(prop.name + " collider");
                    go.transform.SetParent(holder, false);
                    go.transform.position = b.center;
                    float across = 0.5f * (b.size.x + b.size.z) * 0.5f;
                    if (b.size.y < lowStone)
                    {
                        var box = go.AddComponent<BoxCollider>();
                        box.size = new Vector3(b.size.x * radiusShare, b.size.y, b.size.z * radiusShare);
                    }
                    else
                    {
                        var cap = go.AddComponent<CapsuleCollider>();
                        cap.direction = 1;
                        cap.radius = Mathf.Max(0.05f, across * radiusShare);
                        cap.height = Mathf.Max(b.size.y, cap.radius * 2f);
                    }
                    n++;
                }
            }
            stats = $"largest {biggest:0.0} m across, {skippedBig} larger than {maxAcross} m left alone";
            return n;
        }
    }
}
