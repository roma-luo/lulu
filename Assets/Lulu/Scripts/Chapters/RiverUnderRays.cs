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
        static readonly int OId = Shader.PropertyToID("_RayO"), DId = Shader.PropertyToID("_RayD"), CId = Shader.PropertyToID("_RayC");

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

        void Build(int n)
        {
            var r = new System.Random(83);
            rays = new Ray[n];
            for (int i = 0; i < n; i++)
            {
                float a = (float)r.NextDouble() * Mathf.PI * 2f, d = Mathf.Sqrt((float)r.NextDouble());
                rays[i] = new Ray { off = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * d, w = Mathf.Lerp(0.6f, 1.4f, (float)r.NextDouble()),
                                    k = Mathf.Lerp(0.5f, 1.2f, (float)r.NextDouble()), phase = (float)r.NextDouble() * 6.28f, len = Mathf.Lerp(0.7f, 1.2f, (float)r.NextDouble()),
                fan = new Vector2((float)r.NextDouble() * 2f - 1f, (float)r.NextDouble() * 2f - 1f) };
                rays[i].w = Mathf.Lerp(0.4f, 1.6f, (float)r.NextDouble());
            }
            builtFor = n;
        }

        void LateUpdate()
        {
            if (mat == null || RiverLight.Under <= 0f) return;
            int n = Mathf.Clamp(Mathf.RoundToInt(F("under.ray_count")), 0, 16);
            if (n == 0) return;
            if (n != builtFor) Build(n);
            float elev = F("under.sun_elev") * Mathf.Deg2Rad, az = F("under.sun_az") * Mathf.Deg2Rad;
            Vector3 toSun = new Vector3(Mathf.Sin(az) * Mathf.Cos(elev), Mathf.Sin(elev), Mathf.Cos(az) * Mathf.Cos(elev)).normalized;
            Vector3 c0 = RiverCourse.DropPoint; c0.y = RiverCourse.WaterTop - 0.05f;
            float gr = F("drop.gap_r") * F("under.ray_from");
            float width = F("under.ray_width"), len = F("under.ray_len"), spread = F("under.ray_spread"), sway = F("under.ray_sway"), k = F("under.ray_k");
            var ray = (RiverLight.Current != null ? RiverLight.Current.Values("under.ray_colour") : null) ?? RiverLight.Static("under.ray_colour");
            Color col = new Color(ray[0], ray[1], ray[2]).linear * k;
            float t = Time.time;
            for (int i = 0; i < rays.Length; i++)
            {
                var R = rays[i];
                // each sways a few degrees, slowly, about the sun's line
                float fanDeg = F("under.ray_fan");
                Quaternion sw = Quaternion.Euler(R.fan.x * fanDeg + Mathf.Sin(t * 0.21f + R.phase) * sway, 0f, R.fan.y * fanDeg + Mathf.Sin(t * 0.17f + R.phase * 1.7f) * sway);
                Vector3 down = sw * -toSun;
                Vector3 o = c0 + new Vector3(R.off.x, 0f, R.off.y) * gr;
                mpb.SetVector(OId, new Vector4(o.x, o.y, o.z, width * R.w));
                mpb.SetVector(DId, new Vector4(down.x, down.y, down.z, len * R.len));
                float flick = 0.85f + 0.15f * Mathf.Sin(t * 0.33f + R.phase * 2.3f);
                mpb.SetVector(CId, new Vector4(col.r * R.k * flick, col.g * R.k * flick, col.b * R.k * flick, spread));
                Graphics.DrawMesh(quad, Matrix4x4.identity, mat, 0, null, 0, mpb, false, false, false);
            }
        }
    }
}
