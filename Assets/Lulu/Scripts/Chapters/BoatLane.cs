using System;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The water a boat stays in (2026-11-25): a middle line, how far each bank is from it, which way it runs, and the water's
    /// height. Boat reads everything about its channel from here. By default (Boat.lane null) it is the river, RiverLane, which
    /// is RiverCourse exactly as Boat used it before. Chapter4Gorge swaps in the gorge's lane (PolylineLane) when it takes the
    /// boat over at the end of the rowing stretch (〔J11〕).
    /// The parameter `s` is whatever the lane measures along itself: z for the river (RiverCourse is a function of z), metres
    /// along the middle line for a polyline.
    /// Sides: −1 = the left bank, +1 = the right bank, looking downstream; "right" is (t.z, 0, −t.x), as in RiverCourse.
    /// </summary>
    public abstract class BoatLane
    {
        public abstract string Name { get; }
        /// <summary>Where p is along the lane (may run past either end).</summary>
        public abstract float Along(Vector3 p);
        /// <summary>The middle of the water at s (y = the height the boat floats at).</summary>
        public abstract Vector3 Center(float s);
        /// <summary>Which way the water runs at s (unit, in the XZ plane).</summary>
        public abstract Vector3 Tangent(float s);
        /// <summary>Metres from the middle line to the bank on `side` at s.</summary>
        public abstract float SideWidth(float s, int side);
        /// <summary>The furthest a boat can go (s): the river's end, the gorge's sandbar.</summary>
        public abstract float BoatEnd { get; }

        public virtual float WaterY(float s) => Center(s).y;
        public Vector3 Right(float s) { var t = Tangent(s); return new Vector3(t.z, 0f, -t.x); }
        /// <summary>Heading of the water at s, degrees about Y.</summary>
        public virtual float Yaw(float s) { var t = Tangent(s); return Mathf.Atan2(t.x, t.z) * Mathf.Rad2Deg; }
        /// <summary>Signed distance from the middle line, across (+ = right, looking downstream).</summary>
        public virtual float Across(Vector3 p) { float s = Along(p); Vector3 d = p - Center(s); d.y = 0f; return Vector3.Dot(d, Right(s)); }
        /// <summary>p, held back so it is not further along than `end` (it keeps its distance across).</summary>
        public virtual Vector3 KeepBefore(Vector3 p, float end)
        {
            if (Along(p) <= end) return p;
            Vector3 q = Center(end) + Right(end) * Across(p);
            q.y = p.y;
            return q;
        }
    }

    /// <summary>The river (RiverCourse), as Boat used it before lanes existed: s is z.</summary>
    public sealed class RiverLane : BoatLane
    {
        public static readonly RiverLane I = new RiverLane();
        public override string Name => "river";
        public override float Along(Vector3 p) => p.z;
        public override Vector3 Center(float s) => new Vector3(RiverCourse.CenterX(s), RiverCourse.WaterTop, s);
        public override Vector3 Tangent(float s) => RiverCourse.Tangent(s);
        public override float SideWidth(float s, int side) => RiverCourse.SideWidth(s, side);
        public override float BoatEnd => RiverCourse.EndZ;
        public override float Yaw(float s) => RiverCourse.Yaw(s);
        public override float Across(Vector3 p) => RiverCourse.Across(p);
        public override Vector3 KeepBefore(Vector3 p, float end) { p.z = Mathf.Min(p.z, end); return p; }
    }

    /// <summary>
    /// The data a lane is made from: what the gorge's export will carry (Tools/blender/gorge, format not fixed yet; the field
    /// names here are the contract). A JSON file with these names reads straight into it with JsonUtility.FromJson&lt;BoatLaneData&gt;
    /// (Vector3 as {"x":…,"y":…,"z":…}), or SceneBuilder fills Chapter4Gorge.laneData from it. Until then
    /// TempGorgeLane.Make() gives a placeholder.
    /// </summary>
    [Serializable]
    public class BoatLaneData
    {
        [Tooltip("Where this came from (the export's file name; TEMP for the placeholder).")] public string source = "";
        [Tooltip("The middle line of the water, world space, in order downstream; y = the water's top (where the boat floats).")] public Vector3[] centre;
        [Tooltip("Metres from the middle line to the left bank at each centre point (looking downstream).")] public float[] halfLeft;
        [Tooltip("Metres from the middle line to the right bank at each centre point.")] public float[] halfRight;
        [Tooltip("〔Q01〕 Where the boat runs aground: metres along the centre line from its first point.")] public float groundAtS;
        [Tooltip("〔Q03〕 The way on foot, world space, from beside the grounded boat to the gorge mouth (〔Q05〕 is its last point); y = the ground.")] public Vector3[] walk;

        public bool IsValid => centre != null && centre.Length >= 2 && halfLeft != null && halfLeft.Length == centre.Length
                               && halfRight != null && halfRight.Length == centre.Length && walk != null && walk.Length >= 2;
    }

    /// <summary>A line through points, measured in metres along it (XZ), with a smooth direction.</summary>
    public sealed class Polyline
    {
        public readonly Vector3[] p;
        readonly float[] cum;
        readonly Vector3[] vt;      // direction at each point (the mean of the segments either side)
        public float Length => cum[cum.Length - 1];
        public int Count => p.Length;

        public Polyline(Vector3[] points)
        {
            p = points;
            int n = p.Length;
            cum = new float[n];
            for (int i = 1; i < n; i++) cum[i] = cum[i - 1] + Flat(p[i] - p[i - 1]).magnitude;
            vt = new Vector3[n];
            for (int i = 0; i < n; i++)
            {
                Vector3 a = i > 0 ? Flat(p[i] - p[i - 1]).normalized : Vector3.zero, b = i < n - 1 ? Flat(p[i + 1] - p[i]).normalized : Vector3.zero;
                Vector3 d = a + b;
                vt[i] = d.sqrMagnitude > 1e-8f ? d.normalized : (b.sqrMagnitude > 0f ? b : Vector3.forward);
            }
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>Segment index and how far into it (0..1; past the ends &lt; 0 on the first, &gt; 1 on the last) for s.</summary>
        void Seg(float s, out int i, out float t)
        {
            int n = p.Length;
            i = 0;
            while (i < n - 2 && s > cum[i + 1]) i++;
            float len = cum[i + 1] - cum[i];
            t = len > 1e-6f ? (s - cum[i]) / len : 0f;
            if (i > 0 && i < n - 2) t = Mathf.Clamp01(t);
        }

        /// <summary>Metres along the line of the point nearest p (XZ); beyond the ends it goes on along the end segments.</summary>
        public float Project(Vector3 q)
        {
            float best = float.MaxValue, bestS = 0f;
            int n = p.Length;
            for (int i = 0; i < n - 1; i++)
            {
                Vector3 a = Flat(p[i]), d = Flat(p[i + 1]) - a;
                float len2 = d.sqrMagnitude;
                float t = len2 > 1e-8f ? Vector3.Dot(Flat(q) - a, d) / len2 : 0f;
                if (i > 0) t = Mathf.Max(t, 0f);          // only the first segment runs on back past the start
                if (i < n - 2) t = Mathf.Min(t, 1f);      // only the last runs on past the end
                float dist = (a + d * t - Flat(q)).sqrMagnitude;
                if (dist < best) { best = dist; bestS = cum[i] + t * Mathf.Sqrt(len2); }
            }
            return bestS;
        }

        public Vector3 At(float s)
        {
            Seg(s, out int i, out float t);
            return Vector3.LerpUnclamped(p[i], p[i + 1], t);
        }

        public Vector3 Direction(float s)
        {
            Seg(s, out int i, out float t);
            Vector3 d = Vector3.Lerp(vt[i], vt[i + 1], Mathf.Clamp01(t));
            return d.sqrMagnitude > 1e-8f ? d.normalized : vt[i];
        }

        /// <summary>A value given at each point, interpolated at s (held at the ends).</summary>
        public float Value(float[] v, float s)
        {
            Seg(s, out int i, out float t);
            return Mathf.Lerp(v[i], v[i + 1], Mathf.Clamp01(t));
        }
    }

    /// <summary>A lane from BoatLaneData: a middle line through points, a width to each bank at each point.</summary>
    public sealed class PolylineLane : BoatLane
    {
        public readonly BoatLaneData data;
        public readonly Polyline line;
        public PolylineLane(BoatLaneData d) { data = d; line = new Polyline(d.centre); }
        public override string Name => "lane " + data.source;
        public float Length => line.Length;
        public override float Along(Vector3 p) => line.Project(p);
        public override Vector3 Center(float s) => line.At(s);
        public override Vector3 Tangent(float s) => line.Direction(s);
        public override float SideWidth(float s, int side) => line.Value(side < 0 ? data.halfLeft : data.halfRight, s);
        public override float BoatEnd => Mathf.Min(data.groundAtS, line.Length);
    }

    /// <summary>
    /// TEMPORARY, until the gorge's export exists (another session is writing it): a straight placeholder lane so chapter 4
    /// can run now. The river's own line from the end of the rowing stretch (RiverCourse.RowEndZ) to the river's end
    /// (RiverCourse.EndZ), then straight on along the river's last direction for StraightMetres, as wide as the river's end.
    /// The boat runs aground GroundIntoStraight metres into the straight part; the walk is the rest of the straight line.
    /// There is no gorge under it: Chapter4Gorge lays an invisible floor for the walk (Chapter4Gorge.TempFloor).
    /// Replace by feeding Chapter4Gorge.laneData from the export; nothing else changes.
    /// </summary>
    public static class TempGorgeLane
    {
        public const string Source = "TEMP straight lane (no gorge export yet)";
        public const float StraightMetres = 180f, GroundIntoStraight = 150f, RiverStep = 2.5f, StraightStep = 10f;

        public static BoatLaneData Make()
        {
            var c = new System.Collections.Generic.List<Vector3>();
            var l = new System.Collections.Generic.List<float>();
            var r = new System.Collections.Generic.List<float>();
            float z0 = RiverCourse.RowEndZ, z1 = RiverCourse.EndZ;
            for (float z = z0; z < z1 - 0.01f; z += RiverStep) Add(c, l, r, z);
            Add(c, l, r, z1);
            float riverPart = new Polyline(c.ToArray()).Length;
            Vector3 end = c[c.Count - 1], t = RiverCourse.Tangent(z1);
            float hl = RiverCourse.SideWidth(z1, -1), hr = RiverCourse.SideWidth(z1, 1);
            for (float d = StraightStep; d <= StraightMetres + 0.01f; d += StraightStep) { c.Add(end + t * d); l.Add(hl); r.Add(hr); }
            float groundAt = riverPart + GroundIntoStraight;
            var walk = new System.Collections.Generic.List<Vector3>();
            for (float d = GroundIntoStraight; d <= StraightMetres + 0.01f; d += StraightStep * 0.5f) walk.Add(end + t * d + Vector3.down * Tuning.I.gorgeTempFloorDepth);
            return new BoatLaneData
            {
                source = Source, centre = c.ToArray(), halfLeft = l.ToArray(), halfRight = r.ToArray(), groundAtS = groundAt, walk = walk.ToArray()
            };
        }

        static void Add(System.Collections.Generic.List<Vector3> c, System.Collections.Generic.List<float> l, System.Collections.Generic.List<float> r, float z)
        {
            c.Add(new Vector3(RiverCourse.CenterX(z), RiverCourse.WaterTop, z));
            l.Add(RiverCourse.SideWidth(z, -1)); r.Add(RiverCourse.SideWidth(z, 1));
        }
    }
}
