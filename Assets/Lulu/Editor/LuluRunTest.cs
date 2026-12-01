using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// (Eva 2026-11-30) Testing: Lulu walks or runs on her own for a few metres straight ahead (Play), so her feet can be
    /// looked at while she moves (the run's soles over the ground, footprints) without holding keys down.
    /// </summary>
    public static class LuluRunTest
    {
        [MenuItem("Lulu/Test/Run Lulu 12 m ahead (Play)")]
        static void Run() => Go(12f, true);

        [MenuItem("Lulu/Test/Walk Lulu 6 m ahead (Play)")]
        static void Walk() => Go(6f, false);

        [MenuItem("Lulu/Test/Run Lulu 12 m ahead (Play)", true)]
        [MenuItem("Lulu/Test/Walk Lulu 6 m ahead (Play)", true)]
        static bool CanGo() => Application.isPlaying && Game.I != null && Game.I.lulu != null;

        static void Go(float metres, bool run)
        {
            var lulu = Game.I.lulu;
            Vector3 f = lulu.transform.forward; f.y = 0f; f.Normalize();
            lulu.WalkTo(lulu.transform.position + f * metres, run ? lulu.jogSpeed * lulu.speedScale : lulu.walkSpeed * lulu.speedScale);
            lulu.StartCoroutine(Back(lulu));
        }

        static System.Collections.IEnumerator Back(LuluController lulu)
        {
            // how high her lowest foot bone is over the ground: standing first (the soles on the ground), then while she moves
            float stand = Low(lulu), moving = float.MaxValue, movingMax = 0f;
            int frames = 0;
            float t0 = Time.time;
            while (lulu != null && lulu.mode == MoveMode.Scripted && !lulu.ScriptedArrived && Time.time - t0 < 10f)
            {
                yield return null;
                if (lulu.Velocity.magnitude < 0.5f) continue;
                float h = Low(lulu);
                if (h < 900f) { moving = Mathf.Min(moving, h); movingMax = Mathf.Max(movingMax, h); frames++; }
            }
            if (lulu != null && lulu.mode == MoveMode.Scripted) lulu.mode = MoveMode.Walk;
            Debug.Log($"[Lulu] feet test: lowest foot bone over the ground standing {stand * 100f:0.0} cm; moving ({frames} frames) " +
                      $"lowest {moving * 100f:0.0} cm, its highest {movingMax * 100f:0.0} cm => the lowest point of the stride floats {(moving - stand) * 100f:0.0} cm over the stand");
        }

        /// <summary>The lowest of her feet and toes over the ground under it (m); 999 when none is found.</summary>
        static float Low(LuluController lulu)
        {
            var a = lulu.body != null && lulu.body.Model != null ? lulu.body.Model.animator : null;
            if (a == null || !a.isHuman) return 999f;
            float best = 999f;
            foreach (var bone in new[] { HumanBodyBones.LeftFoot, HumanBodyBones.RightFoot, HumanBodyBones.LeftToes, HumanBodyBones.RightToes })
            {
                var t = a.GetBoneTransform(bone);
                if (t == null) continue;
                float top = float.MinValue;
                foreach (var hit in Physics.RaycastAll(t.position + Vector3.up * 0.8f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore))
                    if (hit.collider.GetComponentInParent<LuluController>() == null) top = Mathf.Max(top, hit.point.y);
                if (top > float.MinValue) best = Mathf.Min(best, t.position.y - top);
            }
            return best;
        }

        /// <summary>(Eva 2026-11-30) Under Lulu and around her: how far the ground that is drawn lies from the ground she
        /// stands on (the colliders). Every drawn mesh straight under her gets a throwaway collider for one ray.</summary>
        [MenuItem("Lulu/Test/Measure ground: drawn vs walked on (Play)")]
        static void Measure()
        {
            if (!CanGo()) return;
            var lulu = Game.I.lulu;
            var sb = new System.Text.StringBuilder("[Lulu] ground test:");
            // a throwaway collider for every drawn mesh round her (not water, not her)
            var probes = new System.Collections.Generic.List<MeshCollider>();
            Vector3 c = lulu.transform.position;
            foreach (var mf in Object.FindObjectsByType<MeshFilter>(FindObjectsSortMode.None))
            {
                var r = mf.GetComponent<MeshRenderer>();
                if (r == null || !r.enabled || mf.sharedMesh == null || mf.GetComponentInParent<LuluController>() != null) continue;
                if (mf.name.ToLowerInvariant().Contains("water") || mf.name == "print") continue;
                var b = r.bounds;
                if (c.x < b.min.x - 3f || c.x > b.max.x + 3f || c.z < b.min.z - 3f || c.z > b.max.z + 3f || b.min.y > c.y + 3f || b.max.y < c.y - 5f) continue;
                var tmp = new GameObject(mf.name);
                tmp.transform.SetPositionAndRotation(mf.transform.position, mf.transform.rotation);
                tmp.transform.localScale = mf.transform.lossyScale;
                tmp.layer = 2;
                var mc = tmp.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                probes.Add(mc);
            }
            for (int k = 0; k < 9; k++)
            {
                Vector3 p = lulu.transform.position + new Vector3((k % 3 - 1) * 1.5f, 0f, (k / 3 - 1) * 1.5f);
                float walked = float.MinValue;
                foreach (var h in Physics.RaycastAll(p + Vector3.up * 3f, Vector3.down, 8f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                    if (h.collider.GetComponentInParent<LuluController>() == null) walked = Mathf.Max(walked, h.point.y);
                float drawn = float.MinValue; string what = "-";
                var ray = new Ray(p + Vector3.up * 3f, Vector3.down);
                foreach (var mc in probes)
                    if (mc.Raycast(ray, out var hit, 8f) && hit.point.y > drawn) { drawn = hit.point.y; what = mc.name; }
                sb.Append($"\n  ({p.x:0.0}, {p.z:0.0}): walked on {walked:0.000}, drawn {drawn:0.000} ({what}) => drawn - walked {(drawn - walked) * 100f:0.0} cm");
            }
            foreach (var mc in probes) Object.DestroyImmediate(mc.gameObject);
            Debug.Log(sb.ToString());
        }
    }
}
