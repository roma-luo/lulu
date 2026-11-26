using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Where the night desert's export (Assets/Lulu/Resources/NightDesert/nightdesert_scene.json, written by
    /// Tools/blender/nightdesert/export_nightdesert.py; Docs/NIGHTDESERT_UNITY_PLAN.md) sits in the world. It hangs on the
    /// gorge's own frame: gorge-local = RotY(anchor.yaw_deg) . desert-local + anchor.t, and the gorge's frame is placed by
    /// GorgeAnchor; so world = GorgeAnchor.Matrix . TRS(t, yaw). yaw is set so the moon is the same world direction in both.
    /// </summary>
    public static class NightDesertAnchor
    {
        public const string JsonResource = "NightDesert/nightdesert_scene";
        public const string GorgeJsonResource = "Gorge/gorge_scene";

        /// <summary>desert-local -> gorge-local</summary>
        public static Matrix4x4 InGorge(AlpineParams nd) =>
            Matrix4x4.TRS(nd.V3("anchor.t", new Vector3(-15.668f, 1.288f, 957.12f)), Quaternion.Euler(0f, nd.F("anchor.yaw_deg", -14f), 0f), Vector3.one);

        /// <summary>desert-local -> world</summary>
        public static Matrix4x4 Matrix(AlpineParams gorge, AlpineParams nd) => GorgeAnchor.Matrix(gorge) * InGorge(nd);

        public static AlpineParams Load(string resource)
        {
            var p = new AlpineParams();
            var ta = Resources.Load<TextAsset>(resource);
            if (ta != null) p.LoadJson(ta.text, false);
            else Debug.LogWarning("[NightDesert] Resources/" + resource + ".json missing");
            return p;
        }
    }

    /// <summary>The desert's route (route.samples, every 1 m, desert-local, on the ground): s of a local point.</summary>
    public class NightDesertRoute
    {
        public readonly Vector3[] pos;
        public readonly float[] s;
        int idx;

        public NightDesertRoute(AlpineParams p)
        {
            int n = (int)p.F("route.samples.count", 0f);
            pos = new Vector3[n]; s = new float[n];
            for (int i = 0; i < n; i++)
            {
                pos[i] = p.V3("route.samples." + i + ".pos", Vector3.zero);
                s[i] = p.F("route.samples." + i + ".s", i);
            }
        }

        public int Count => pos.Length;
        public float Length => pos.Length > 0 ? s[s.Length - 1] : 0f;

        /// <summary>s of the nearest point of the route to a desert-local point (XZ); before the start it is negative.</summary>
        public float Project(Vector3 local, bool full = false)
        {
            int n = pos.Length;
            if (n < 2) return 0f;
            int lo = full ? 0 : Mathf.Max(0, idx - 60), hi = full ? n - 1 : Mathf.Min(n - 1, idx + 60);
            float best = float.MaxValue, bestS = s[0]; int bestI = idx;
            for (int i = lo; i < hi; i++)
            {
                Vector2 a = new Vector2(pos[i].x, pos[i].z), b = new Vector2(pos[i + 1].x, pos[i + 1].z), q = new Vector2(local.x, local.z);
                Vector2 d = b - a;
                float t = Vector2.Dot(q - a, d) / Mathf.Max(d.sqrMagnitude, 1e-6f);
                if (i > 0) t = Mathf.Max(t, 0f);
                t = Mathf.Min(t, 1f);
                float dist = (a + d * t - q).sqrMagnitude;
                if (dist < best) { best = dist; bestS = s[i] + t * (s[i + 1] - s[i]); bestI = i; }
            }
            idx = bestI;
            return bestS;
        }

        public Vector3 At(float sv)
        {
            int n = pos.Length;
            if (n == 0) return Vector3.zero;
            if (n == 1) return pos[0];
            float f = (sv - s[0]) / Mathf.Max(s[1] - s[0], 1e-3f);
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, n - 2);
            return Vector3.LerpUnclamped(pos[i], pos[i + 1], Mathf.Clamp01(f - i));
        }
    }

    /// <summary>Chapter 5's way on foot (walk.points: gorge s 640..700, a join, the desert route to 9 m from the water), world.</summary>
    public static class NightDesertWalk
    {
        public static Vector3[] Make(AlpineParams nd, Matrix4x4 desertToWorld)
        {
            int n = (int)nd.F("walk.points.count", 0f);
            var w = new List<Vector3>(n);
            for (int i = 0; i < n; i++) w.Add(desertToWorld.MultiplyPoint3x4(nd.V3("walk.points." + i, Vector3.zero)));
            return w.ToArray();
        }
    }

    /// <summary>
    /// The ending's sky_colour() on the CPU (no noise: the star band's cloudiness and the nebula are left out), in the
    /// desert's Blender frame (x right, y forward, z up). For the sky as light (its cosine-weighted mean over a face's
    /// hemisphere) and Lulu's shade colour. Colours linear.
    /// </summary>
    public class NightSkyCpu
    {
        public Vector3 top, hor, left, glow, low, band;
        public float leftAmount, glowSharp, glowHeight, zenithDark, lowHeight, moonAz, bandAz, bandTilt, bandWidth;

        static float R(float x, float a, float b) { float t = Mathf.Clamp01((x - a) / (b - a)); return t * t * (3f - 2f * t); }

        public static Vector3 Dir(float azDeg, float elDeg)
        {
            float a = azDeg * Mathf.Deg2Rad, e = elDeg * Mathf.Deg2Rad;
            return new Vector3(Mathf.Cos(e) * Mathf.Sin(a), Mathf.Cos(e) * Mathf.Cos(a), Mathf.Sin(e));
        }

        public Vector3 Colour(Vector3 d)
        {
            Vector3 c = Vector3.Lerp(hor, top, R(d.z, 0f, 0.7f));
            c = Vector3.Lerp(c, left, R(d.x, 0.15f, -0.75f) * leftAmount);
            Vector3 mh = Dir(moonAz, 0f);
            c += glow * (Mathf.Pow(Mathf.Max(Vector3.Dot(d, mh), 0f), glowSharp) * R(d.z, glowHeight, 0f));
            if (zenithDark > 0f) c *= Mathf.Lerp(1f, 1f - zenithDark, R(d.z, 0.25f, 1f));
            c += low * R(d.z, lowHeight, 0f);
            Vector3 bn = Dir(bandAz + 90f, bandTilt);
            float x = Vector3.Dot(d, bn) / Mathf.Max(bandWidth, 1e-3f);
            c += band * Mathf.Exp(-x * x);
            return c;
        }

        /// <summary>The cosine-weighted mean of the sky over the hemisphere round n (Blender frame), the lower half (below the
        /// horizon) left out: that is the ground's (the caller adds it).</summary>
        public Vector3 Irradiance(Vector3 n, int samples = 96)
        {
            n = n.normalized;
            Vector3 t = Vector3.Cross(n, Mathf.Abs(n.z) < 0.99f ? Vector3.forward : Vector3.right).normalized;
            Vector3 b = Vector3.Cross(n, t);
            Vector3 sum = Vector3.zero;
            float ga = Mathf.PI * (3f - Mathf.Sqrt(5f));
            for (int k = 0; k < samples; k++)
            {
                float r = Mathf.Sqrt((k + 0.5f) / samples), a = k * ga;
                Vector3 d = t * (r * Mathf.Cos(a)) + b * (r * Mathf.Sin(a)) + n * Mathf.Sqrt(Mathf.Max(0f, 1f - r * r));
                if (d.z < 0f) continue;
                sum += Colour(d);
            }
            return sum / samples;
        }

        public static NightSkyCpu FromJson(AlpineParams p)
        {
            Vector3 L(string k, Vector3 def) => p.V3(k + ".linear", def);
            return new NightSkyCpu
            {
                top = L("sky.SKY_TOP", new Vector3(0.0033f, 0.005f, 0.076f)),
                hor = L("sky.SKY_HORIZON", new Vector3(0.0034f, 0.0052f, 0.078f)),
                left = L("sky.SKY_LEFT", new Vector3(0.002f, 0.0019f, 0.033f)),
                glow = L("sky.SKY_GLOW", new Vector3(0.0083f, 0.012f, 0.033f)),
                low = L("sky.SKY_LOW", Vector3.zero),
                band = L("sky.SKY_BAND", Vector3.zero),
                leftAmount = p.F("sky.SKY_LEFT_AMOUNT", 0.85f), glowSharp = p.F("sky.SKY_GLOW_SHARP", 14f),
                glowHeight = p.F("sky.SKY_GLOW_HEIGHT", 0.12f), zenithDark = p.F("sky.SKY_ZENITH_DARK", 0.3f),
                lowHeight = p.F("sky.SKY_LOW_HEIGHT", 0.35f), moonAz = p.F("moon.MOON_AZ", 22f),
                bandAz = p.F("stars.STAR_BAND_AZ", -20f), bandTilt = p.F("stars.STAR_BAND_TILT", 24f), bandWidth = p.F("stars.STAR_BAND_WIDTH", 0.26f),
            };
        }
    }
}
