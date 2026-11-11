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
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            r.mesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            Destroy(tmp);
            r.alignment = ParticleSystemRenderSpace.World;
            r.sharedMaterial = grassMaterial != null ? grassMaterial : Mats.Lit(new Color(0.35f, 0.7f, 0.3f));
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            ps.Play();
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
                ep.position = pos + Vector3.up * bh * 0.5f;
                ep.startSize3D = new Vector3(0.022f, bh, 0.012f);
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
                ep.startSize3D = new Vector3(Random.Range(0.25f, 0.6f), 0.012f, Random.Range(0.18f, 0.4f));
                ep.rotation3D = new Vector3(0, Random.Range(0, 360f), 0);
                ep.startColor = Color.Lerp(new Color(0.58f, 0.6f, 0.4f), new Color(0.62f, 0.72f, 0.4f), Random.value);
                ep.startLifetime = 100000f;
                ps.Emit(ep, 1);
            }
            last = p;
        }
    }
}
