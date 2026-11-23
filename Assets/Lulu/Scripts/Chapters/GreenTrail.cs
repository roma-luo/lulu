using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Chapter 1 only (H05, A11): the ground turns green within about 2 m of Lulu as he walks, and the grass
    /// grows taller the further he has walked. The trail stays, so looking back shows a green road to the horizon.
    /// Grass blades are particles (mesh mode) that never die.
    /// </summary>
    public class GreenTrail : MonoBehaviour
    {
        public Transform lulu;
        public bool active;
        [Tooltip("False while the grass is being redesigned (Roma, 2026-11-11: take all the grass out for now): the trail is tracked but not drawn.")]
        public bool draw = true;
        public float radius = 2f;
        public float bladesPerMetre = 34f;
        public float distance;          // walked while active
        public Material grassMaterial;
        public float growPerMetre = 0.004f;
        public float maxHeight = 0.7f;

        ParticleSystem ps;
        Vector3 last;
        bool hasLast;
        float acc;

        void Awake()
        {
            ps = gameObject.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.maxParticles = 30000; main.startLifetime = 100000f; main.startSpeed = 0f; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.startSize3D = true;
            main.scalingMode = ParticleSystemScalingMode.Shape;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Mesh;
            // two shapes, picked by the particle's mesh index: 0 a blade of grass (a bent strip that tapers to a
            // point), 1 a dab of green on the ground (a rough round patch). Squares and sticks before (run m3i).
            r.SetMeshes(new[] { BladeMesh(), DabMesh() });
            r.meshDistribution = ParticleSystemMeshDistribution.UniformRandom;
            r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = grassMaterial != null ? grassMaterial : Mats.Lit(new Color(0.35f, 0.7f, 0.3f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
        }

        /// <summary>A blade 1 high and 1 wide at the foot (scaled per particle), its foot at the origin, bending
        /// forwards as it rises and narrowing to a point. Both faces, normals up, so it is lit like the ground.</summary>
        public static Mesh BladeMesh()
        {
            const int seg = 4;
            var v = new System.Collections.Generic.List<Vector3>();
            var n = new System.Collections.Generic.List<Vector3>();
            var t = new System.Collections.Generic.List<int>();
            for (int k = 0; k <= seg; k++)
            {
                float u = k / (float)seg, w = 0.5f * Mathf.Pow(1f - u, 0.7f);
                float y = u - 0.12f * u * u, z = 0.38f * u * u;
                v.Add(new Vector3(-w, y, z)); v.Add(new Vector3(w, y, z));
                n.Add(Vector3.up); n.Add(Vector3.up);
            }
            for (int k = 0; k < seg; k++)
            {
                int a = k * 2;
                t.AddRange(new[] { a, a + 2, a + 1, a + 1, a + 2, a + 3 });      // front
                t.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 });      // back
            }
            var m = new Mesh { name = "trail_blade" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        /// <summary>A flat patch 1 across, lying on the ground, its edge uneven: a brush dab, not a tile.</summary>
        static Mesh DabMesh()
        {
            const int sides = 11;
            var v = new System.Collections.Generic.List<Vector3> { Vector3.zero };
            var n = new System.Collections.Generic.List<Vector3> { Vector3.up };
            var t = new System.Collections.Generic.List<int>();
            for (int i = 0; i < sides; i++)
            {
                float a = i / (float)sides * Mathf.PI * 2f;
                float rr = 0.5f * (0.72f + 0.28f * Mathf.Sin(a * 3f + 1.3f) * Mathf.Cos(a * 2f));
                v.Add(new Vector3(Mathf.Cos(a) * rr, 0f, Mathf.Sin(a) * rr));
                n.Add(Vector3.up);
            }
            for (int i = 0; i < sides; i++) t.AddRange(new[] { 0, 1 + (i + 1) % sides, 1 + i });
            var m = new Mesh { name = "trail_dab" };
            m.SetVertices(v); m.SetNormals(n); m.SetTriangles(t, 0); m.RecalculateBounds();
            return m;
        }

        void Update()
        {
            if (lulu == null && Game.I != null) lulu = Game.I.lulu.transform;
            if (!active || lulu == null) { hasLast = false; return; }
            Vector3 p = lulu.position;
            if (!hasLast) { last = p; hasLast = true; return; }
            float d = Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(last.x, 0, last.z));
            if (d < 0.01f) return;
            distance += d;
            if (!draw) { last = p; return; }         // the walk still counts; nothing is planted (see `draw`)
            acc += d * bladesPerMetre;
            int n = Mathf.FloorToInt(acc);
            acc -= n;
            float h = Mathf.Min(maxHeight, 0.06f + distance * growPerMetre);
            var ep = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                Vector2 o = Random.insideUnitCircle * radius;
                Vector3 pos = Vector3.Lerp(last, p, Random.value) + new Vector3(o.x, 0, o.y);
                if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out var hit, 8f, ~0, QueryTriggerInteraction.Ignore) && !hit.collider.transform.IsChildOf(lulu))
                    pos.y = hit.point.y;
                float bh = h * Random.Range(0.5f, 1.2f);
                ep.meshIndex = 0;
                ep.position = pos;                                   // the blade's foot is its pivot
                ep.startSize3D = new Vector3(Random.Range(0.035f, 0.06f), bh, bh);
                ep.rotation3D = new Vector3(Random.Range(-12f, 12f), Random.Range(0f, 360f), Random.Range(-12f, 12f));
                // young yellow-green, never a pure green (STYLE §4: dust that turns 嫩黄绿 where he has walked)
                ep.startColor = Color.Lerp(new Color(0.50f, 0.62f, 0.30f), new Color(0.74f, 0.82f, 0.44f), Random.value);
                ep.startLifetime = 100000f;
                ps.Emit(ep, 1);
            }
            // many small patches so the ground itself turns from dust to green under him, in soft-edged dabs
            int dabs = Mathf.FloorToInt(d * 9f + Random.value);
            for (int i = 0; i < dabs; i++)
            {
                Vector2 o = Random.insideUnitCircle * radius;
                Vector3 pos = p + new Vector3(o.x, 0f, o.y);
                if (Physics.Raycast(pos + Vector3.up * 3f, Vector3.down, out var hit2, 8f, ~0, QueryTriggerInteraction.Ignore) && !hit2.collider.transform.IsChildOf(lulu))
                    pos.y = hit2.point.y;
                ep.position = pos + Vector3.up * 0.012f;
                ep.meshIndex = 1;
                ep.startSize3D = new Vector3(Random.Range(0.35f, 0.8f), 1f, Random.Range(0.25f, 0.55f));
                ep.rotation3D = new Vector3(0, Random.Range(0, 360f), 0);
                ep.startColor = Color.Lerp(new Color(0.58f, 0.6f, 0.4f), new Color(0.62f, 0.72f, 0.4f), Random.value);
                ep.startLifetime = 100000f;
                ps.Emit(ep, 1);
            }
            last = p;
        }
    }
}
