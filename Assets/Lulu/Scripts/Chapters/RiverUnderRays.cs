using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Docs/RIVER_PORT_PLAN.md §11.14) The shafts of light under the water: under.ray_count soft quads (Lulu/UnderRay) from
    /// the gap in the roof over the drop stretch (RiverCourse.DropPoint on the water's top), down along the under-water sun
    /// (under.sun_elev / sun_az), each its own width, strength and slow sway. Drawn only while the camera is under the water
    /// (RiverLight.Under > 0): above it nothing is drawn and nothing is updated. Every number is live (under.ray_*).
    /// Added by RiverLight.
    /// </summary>
    public class RiverUnderRays : MonoBehaviour
    {
        Material mat;
        Mesh quad;
        MaterialPropertyBlock mpb;
        struct Ray { public Vector2 off; public float w, k, phase, len; public Vector2 fan; }
        Ray[] rays = new Ray[0];
        int builtFor = -1;
        static readonly int OId = Shader.PropertyToID("_RayO"), DId = Shader.PropertyToID("_RayD"), CId = Shader.PropertyToID("_RayC"), SId = Shader.PropertyToID("_RayS");

        void Start()
        {
            mat = Resources.Load<Material>("Materials/River/under_ray");
            if (mat == null) { Debug.LogWarning("[Lulu] RiverUnderRays: Materials/River/under_ray is missing (rebuild 30_River)"); enabled = false; return; }
            mpb = new MaterialPropertyBlock();
            quad = new Mesh { name = "under_ray" };
            const int seg = 8;
            var v = new Vector3[(seg + 1) * 2]; var idx = new int[seg * 6];
            for (int s = 0; s <= seg; s++) { v[s * 2] = new Vector3(-1f, s / (float)seg, 0f); v[s * 2 + 1] = new Vector3(1f, s / (float)seg, 0f); }
            for (int s = 0; s < seg; s++) { int b = s * 2, k = s * 6; idx[k] = b; idx[k + 1] = b + 2; idx[k + 2] = b + 1; idx[k + 3] = b + 1; idx[k + 4] = b + 2; idx[k + 5] = b + 3; }
            quad.vertices = v; quad.triangles = idx;
            quad.bounds = new Bounds(Vector3.zero, Vector3.one * 2000f);   // (placed in the vertex stage)
        }

        static float F(string n) => RiverLight.Current != null ? RiverLight.Current.F(n) : RiverLight.Static(n)[0];

        static float[] V2(string n) => (RiverLight.Current != null ? RiverLight.Current.Values(n) : null) ?? RiverLight.Static(n);

        void Build(int n)
        {
            var r = new System.Random(83);
            float R01() => (float)r.NextDouble();
            rays = new Ray[n];
            // (§11.19) round the opening's edge, evenly with a little jitter (before: anywhere in the disc at random; with 8 of them most
            // happened to fall on one side); each its own width, length and brightness within the under.ray_vary_* ranges
            bool ring = F("under.ray_ring") > 0.5f;
            float jit = F("under.ray_ring_jitter");
            var vw = V2("under.ray_vary_w"); var vl = V2("under.ray_vary_len"); var vk = V2("under.ray_vary_k");
            for (int i = 0; i < n; i++)
            {
                float a = ring ? (i + (R01() - 0.5f) * 0.8f) / n * Mathf.PI * 2f : R01() * Mathf.PI * 2f;
                float d = ring ? 1f + (R01() * 2f - 1f) * jit : Mathf.Sqrt(R01());
                rays[i] = new Ray { off = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d,
                                    w = Mathf.Lerp(vw[0], vw.Length > 1 ? vw[1] : vw[0], R01()),
                                    k = Mathf.Lerp(vk[0], vk.Length > 1 ? vk[1] : vk[0], R01()),
                                    phase = R01() * 6.28f,
                                    len = Mathf.Lerp(vl[0], vl.Length > 1 ? vl[1] : vl[0], R01()),
                                    fan = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * (0.5f + 0.5f * R01()) };
            }
            builtFor = n;
            buildStamp = Stamp();
        }
        float buildStamp;
        static float Stamp() => F("under.ray_ring") * 7f + F("under.ray_ring_jitter") * 13f + V2("under.ray_vary_w")[0] * 17f + V2("under.ray_vary_len")[0] * 19f + V2("under.ray_vary_k")[0] * 23f
                                + (V2("under.ray_vary_w").Length > 1 ? V2("under.ray_vary_w")[1] * 29f : 0f) + (V2("under.ray_vary_k").Length > 1 ? V2("under.ray_vary_k")[1] * 31f : 0f);

        void LateUpdate()
        {
            if (mat == null || RiverLight.Under <= 0f) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(F("under.ray_count")), 0, 48);
            if (n == 0) return;
            if (n != builtFor || Mathf.Abs(Stamp() - buildStamp) > 1e-4f) Build(n);
            float elev = F("under.sun_elev") * Mathf.Deg2Rad, az = F("under.sun_az") * Mathf.Deg2Rad;
            Vector3 toSun = new Vector3(Mathf.Sin(az) * Mathf.Cos(elev), Mathf.Sin(elev), Mathf.Cos(az) * Mathf.Cos(elev)).normalized;
            Vector3 c0 = RiverCourse.DropPoint; c0.y = RiverCourse.WaterTop - 0.05f;
            float gr = F("drop.gap_r") * F("under.ray_from");
            float width = F("under.ray_width"), len = F("under.ray_len"), spread = F("under.ray_spread"), sway = F("under.ray_sway"), k = F("under.ray_k");
            var ray = (RiverLight.Current != null ? RiverLight.Current.Values("under.ray_colour") : null) ?? RiverLight.Static("under.ray_colour");
            Color col = new Color(ray[0], ray[1], ray[2]).linear * k;
            float t = Time.time;
            // (§11.23) the eye is off the opening's middle (fall.up_side, fall.up_back): the shafts on its near side were nearer, wider and
            // brighter on the screen than the far side's. Each is scaled by its distance from the eye against the ring's average
            var cm = Camera.main;
            Vector3 eye = cm != null ? cm.transform.position : c0;
            float comp = F("under.ray_dist_comp"), avg = 0f;
            for (int i = 0; i < rays.Length; i++) avg += Vector3.Distance(eye, c0 + new Vector3(rays[i].off.x, 0f, rays[i].off.y) * gr - toSun * (len * 0.4f));
            avg = Mathf.Max(avg / Mathf.Max(rays.Length, 1), 0.1f);
            for (int i = 0; i < rays.Length; i++)
            {
                var R = rays[i];
                // each sways a few degrees, slowly, about the sun's line
                float fanDeg = F("under.ray_fan");
                Vector3 outward = new Vector3(R.fan.x, 0f, R.fan.y);
                Vector3 down = (-toSun + outward * Mathf.Tan(fanDeg * Mathf.Deg2Rad)).normalized;
                down = Quaternion.Euler(Mathf.Sin(t * 0.21f + R.phase) * sway, 0f, Mathf.Sin(t * 0.17f + R.phase * 1.7f) * sway) * down;
                Vector3 o = c0 + new Vector3(R.off.x, 0f, R.off.y) * gr;
                float dk = Mathf.Pow(Mathf.Max(Vector3.Distance(eye, o + down * (len * R.len * 0.4f)), 0.1f) / avg, comp);
                mpb.SetVector(OId, new Vector4(o.x, o.y, o.z, width * R.w * dk));
                mpb.SetVector(DId, new Vector4(down.x, down.y, down.z, len * R.len));
                float flick = 0.85f + 0.15f * Mathf.Sin(t * 0.33f + R.phase * 2.3f);
                float kk = R.k * flick * Mathf.Min(dk, 2f);
                mpb.SetVector(CId, new Vector4(col.r * kk, col.g * kk, col.b * kk, spread));
                mpb.SetVector(SId, new Vector4(F("under.ray_stripes"), R.phase, 0f, 0f));
                Graphics.DrawMesh(quad, Matrix4x4.identity, mat, 0, null, 0, mpb, false, false, false);
            }
        }
    }
}
