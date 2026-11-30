using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Where the gorge's export (blender_gorge/unity_export, Docs/GORGE_UNITY.md) sits in the world: ONE rigid transform,
    /// no scale (FORMAT §0, TECH_PLAN §3 "Changed 2026-11-25"). The export keeps its own origin: s 0 (the stream's outlet)
    /// at (0, 0, 0) with the pool's water at y 0, the line leaving along anchor.s0_tangent. It is turned about y so that
    /// tangent lies along the river's at the end of the rowing stretch (RiverCourse.Tangent(RowEndZ)), and moved so s 0 is
    /// RiverCourse.Center(RowEndZ) with the gorge's water at the river's water top (RiverCourse.WaterTop: the river's water
    /// sheet's top, where the boat floats). 40_Gorge's root carries exactly this pose (SceneBuilder.BuildGorge).
    /// </summary>
    public static class GorgeAnchor
    {
        /// <summary>The river's z the gorge's s 0 is put on: the end of the rowing stretch (J11).</summary>
        public const float RiverZ = RiverCourse.RowEndZ;
        /// <summary>The export's anchor (gorge_scene.json anchor.*): used when the JSON is not at hand.</summary>
        public static readonly Vector3 DefaultS0 = Vector3.zero, DefaultTangent = new Vector3(0.0516f, 0f, 0.9987f);
        public const float DefaultWaterY = 0f;

        public static Quaternion Rotation(Vector3 gorgeTangent)
        {
            float yawRiver = RiverCourse.Yaw(RiverZ);
            float yawGorge = Mathf.Atan2(gorgeTangent.x, gorgeTangent.z) * Mathf.Rad2Deg;
            return Quaternion.Euler(0f, yawRiver - yawGorge, 0f);
        }

        /// <summary>Where the gorge's origin goes: s0 (its own coordinates, at its water height) onto the river's centre at
        /// RiverZ, at the river's water top.</summary>
        public static Vector3 Position(Vector3 s0, float waterY, Vector3 gorgeTangent)
        {
            var target = new Vector3(RiverCourse.CenterX(RiverZ), RiverCourse.WaterTop, RiverZ);
            return target - Rotation(gorgeTangent) * new Vector3(s0.x, waterY, s0.z);
        }

        public static Matrix4x4 Matrix(Vector3 s0, float waterY, Vector3 gorgeTangent) =>
            Matrix4x4.TRS(Position(s0, waterY, gorgeTangent), Rotation(gorgeTangent), Vector3.one);

        /// <summary>From the export's parameters (anchor.*), or the defaults.</summary>
        public static Matrix4x4 Matrix(AlpineParams p) =>
            Matrix(p.V3("anchor.s0_pos", DefaultS0), p.F("anchor.water_y", DefaultWaterY), p.V3("anchor.s0_tangent", DefaultTangent));
    }

    /// <summary>
    /// The gorge's walking line (route.samples: every 2 m from s −330 to 1150, in the gorge's own coordinates): where a
    /// point is along it (s), and the s → t of the time of day (s_to_t.keys, piecewise between the stations' cameras).
    /// </summary>
    public class GorgeRoute
    {
        public readonly Vector3[] pos;      // local (the gorge's own coordinates), on the ground
        public readonly float[] s;
        public readonly float[] keyS, keyT;
        int idx;

        public GorgeRoute(AlpineParams p)
        {
            int n = (int)p.F("route.samples.count", 0f);
            pos = new Vector3[n]; s = new float[n];
            for (int i = 0; i < n; i++)
            {
                pos[i] = p.V3("route.samples." + i + ".pos", Vector3.zero);
                s[i] = p.F("route.samples." + i + ".s", i * 2f);
            }
            int nk = (int)p.F("s_to_t.keys.count", 0f);
            var ks = new List<float>(); var kt = new List<float>();
            for (int i = 0; i < nk; i++)
            {
                var k = p.Arr("s_to_t.keys." + i, new float[] { 0f, 0f });
                if (k.Length >= 2) { ks.Add(k[0]); kt.Add(k[1]); }
            }
            if (ks.Count == 0) { ks.Add(-12f); kt.Add(0f); ks.Add(574f); kt.Add(1f); }
            keyS = ks.ToArray(); keyT = kt.ToArray();
        }

        public int Count => pos.Length;

        /// <summary>s of the nearest point of the line to a local point (searched round the last answer, now and then all of it).</summary>
        public float Project(Vector3 local, bool full = false)
        {
            int n = pos.Length;
            if (n < 2) return 0f;
            int lo = full ? 0 : Mathf.Max(0, idx - 40), hi = full ? n - 1 : Mathf.Min(n - 1, idx + 40);
            float best = float.MaxValue, bestS = s[0]; int bestI = idx;
            for (int i = lo; i < hi; i++)
            {
                Vector2 a = new Vector2(pos[i].x, pos[i].z), b = new Vector2(pos[i + 1].x, pos[i + 1].z), q = new Vector2(local.x, local.z);
                Vector2 d = b - a;
                float t = Mathf.Clamp01(Vector2.Dot(q - a, d) / Mathf.Max(d.sqrMagnitude, 1e-6f));
                float dist = (a + d * t - q).sqrMagnitude;
                if (dist < best) { best = dist; bestS = Mathf.Lerp(s[i], s[i + 1], t); bestI = i; }
            }
            idx = bestI;
            return bestS;
        }

        public Vector3 At(float sv)
        {
            int n = pos.Length;
            if (n == 0) return Vector3.zero;
            float f = (sv - s[0]) / Mathf.Max(s[n > 1 ? 1 : 0] - s[0], 1e-3f);
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, n - 2);
            return Vector3.LerpUnclamped(pos[i], pos[i + 1], Mathf.Clamp01(f - i));
        }

        /// <summary>The time of day for s: between the keys, linear blended with a smoothstep by `smooth` (0 linear .. 1 each
        /// stretch eased), held before the first and after the last.</summary>
        public float T(float sv, float smooth)
        {
            if (sv <= keyS[0]) return keyT[0];
            for (int i = 0; i < keyS.Length - 1; i++)
                if (sv <= keyS[i + 1])
                {
                    float u = Mathf.InverseLerp(keyS[i], keyS[i + 1], sv);
                    u = Mathf.Lerp(u, u * u * (3f - 2f * u), smooth);
                    return Mathf.Lerp(keyT[i], keyT[i + 1], u);
                }
            return keyT[keyT.Length - 1];
        }
    }

    /// <summary>The gorge's lane and walk for Chapter4Gorge (BoatLaneData) from the export (route.channel, route.boat, route.samples).</summary>
    public static class GorgeLane
    {
        public const string Source = "gorge_scene.json";

        /// <summary>
        /// centre: route.channel's middle line (every 2 m, s 0..294), smoothed over ±smoothN points (the point at s 0 is kept,
        /// so the lane starts exactly on the river's line), at the water's top. Half widths: route.channel half_width, at most
        /// maxHalf; over the first riverBlend metres they open from the river's own widths at the end of the rowing stretch
        /// (so the boat does not slide off through the river's banks between 970 and 1000). groundAtS: metres along the centre
        /// to route.boat.grounds_on_line_s. walk: the walking line (u 0, on the ground) from there to walkEndS every walkStep m.
        /// </summary>
        public static BoatLaneData Make(AlpineParams p, Matrix4x4 m, int smoothN = 3, float maxHalf = 26f, float riverBlend = 40f,
                                        float walkEndS = 650f, float walkStep = 4f, float minHalf = 1.6f)
        {
            int n = (int)p.F("route.channel.count", 0f);
            if (n < 2) return null;
            var cs = new float[n]; var loc = new Vector3[n]; var hw = new float[n];
            for (int i = 0; i < n; i++)
            {
                cs[i] = p.F("route.channel." + i + ".s", i * 2f);
                loc[i] = p.V3("route.channel." + i + ".centre", Vector3.zero);
                hw[i] = p.F("route.channel." + i + ".half_width", 5f);
            }
            float waterY = p.F("anchor.water_y", 0f);
            var c = new Vector3[n]; var hl = new float[n]; var hr = new float[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = loc[i];
                if (i > 0 && smoothN > 0)
                {
                    Vector3 sum = Vector3.zero; int k = 0;
                    int r = Mathf.Min(smoothN, i);       // (a narrower window near the start: s 0 stays put)
                    for (int j = i - r; j <= Mathf.Min(n - 1, i + r); j++) { sum += loc[j]; k++; }
                    a = sum / k;
                }
                a.y = waterY;
                c[i] = m.MultiplyPoint3x4(a);
                // (at least minHalf: past the sandbar the channel thins to nothing, and Boat keeps 0.9 m off each bank)
                float g = Mathf.Clamp(hw[i], minHalf, maxHalf);
                float z = GorgeAnchor.RiverZ + cs[i];
                float k2 = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, riverBlend, cs[i]));
                hl[i] = Mathf.Lerp(RiverCourse.SideWidth(Mathf.Min(z, RiverCourse.EndZ), -1), g, k2);
                hr[i] = Mathf.Lerp(RiverCourse.SideWidth(Mathf.Min(z, RiverCourse.EndZ), 1), g, k2);
            }
            // where it runs aground: metres along the centre at grounds_on_line_s
            float groundS = p.F("route.boat.grounds_on_line_s", 206f);
            float along = 0f, groundAt = -1f;
            for (int i = 0; i < n - 1; i++)
            {
                float seg = new Vector2(c[i + 1].x - c[i].x, c[i + 1].z - c[i].z).magnitude;
                if (groundAt < 0f && cs[i + 1] >= groundS)
                    groundAt = along + seg * Mathf.InverseLerp(cs[i], cs[i + 1], groundS);
                along += seg;
            }
            if (groundAt < 0f) groundAt = along;
            // the way on foot
            var route = new GorgeRoute(p);
            var walk = new List<Vector3>();
            for (float sv = groundS; sv <= walkEndS + 0.01f; sv += walkStep) walk.Add(m.MultiplyPoint3x4(route.At(sv)));
            return new BoatLaneData { source = Source, centre = c, halfLeft = hl, halfRight = hr, groundAtS = groundAt, walk = walk.ToArray() };
        }
    }
}
