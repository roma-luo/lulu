using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Chapter 1's way down the alpine meadow (Resources/Alpine/alpine_scene.json, route.points): about 400 m from the
    /// start of the meadow to the cliff tip, a point every 2 m with its tangent and the walkable half width. Everything in
    /// chapter 1 is placed by it: s = metres along the route, side = metres to the right of it (negative = left).
    /// Used by SceneBuilder.BuildWasteland (placing), Chapter1Wasteland (guiding, the fluff ball, the end), the
    /// Autopilot and the tests. Heights come from the route's own points: callers put things on the ground with a ray.
    /// </summary>
    public class AlpineRoute
    {
        public readonly Vector3[] p;
        public readonly Vector3[] t;
        public readonly float[] s;
        public readonly float[] half;
        public readonly float Length;

        static AlpineRoute main;

        /// <summary>The route of the exported meadow (cached).</summary>
        public static AlpineRoute Main
        {
            get
            {
                if (main == null)
                {
                    var ta = Resources.Load<TextAsset>("Alpine/alpine_scene");
                    if (ta != null) main = FromJson(ta.text);
                }
                return main;
            }
        }

        public static AlpineRoute FromJson(string json)
        {
            var P = new AlpineParams();
            P.LoadJson(json, false);
            return FromParams(P);
        }

        public static AlpineRoute FromParams(AlpineParams P) => new AlpineRoute(P);

        AlpineRoute(AlpineParams P)
        {
            int n = Mathf.Max(2, (int)P.F("route.points.count", 0f));
            p = new Vector3[n]; t = new Vector3[n]; s = new float[n]; half = new float[n];
            for (int i = 0; i < n; i++)
            {
                p[i] = P.V3("route.points." + i + ".p", new Vector3(0f, 0f, i * 2f));
                var tt = P.V3("route.points." + i + ".tangent", Vector3.forward); tt.y = 0f;
                t[i] = tt.sqrMagnitude > 1e-6f ? tt.normalized : Vector3.forward;
                s[i] = P.F("route.points." + i + ".s", i * 2f);
                half[i] = P.F("route.points." + i + ".half_width", 40f);
            }
            Length = P.F("route.length", s[n - 1]);
        }

        int Seg(float at)
        {
            int lo = 0, hi = s.Length - 2;
            while (lo < hi)
            {
                int mid = (lo + hi + 1) / 2;
                if (s[mid] <= at) lo = mid; else hi = mid - 1;
            }
            return lo;
        }

        /// <summary>The route's point at s (beyond either end: straight on along the end's tangent).</summary>
        public Vector3 PointAt(float at)
        {
            if (at <= s[0]) return p[0] + t[0] * (at - s[0]);
            int last = s.Length - 1;
            if (at >= s[last]) return p[last] + t[last] * (at - s[last]);
            int i = Seg(at);
            float u = Mathf.InverseLerp(s[i], s[i + 1], at);
            return Vector3.Lerp(p[i], p[i + 1], u);
        }

        /// <summary>The way forward at s (flat, unit).</summary>
        public Vector3 TangentAt(float at)
        {
            if (at <= s[0]) return t[0];
            if (at >= s[s.Length - 1]) return t[s.Length - 1];
            int i = Seg(at);
            float u = Mathf.InverseLerp(s[i], s[i + 1], at);
            var v = Vector3.Lerp(t[i], t[i + 1], u); v.y = 0f;
            return v.sqrMagnitude > 1e-6f ? v.normalized : t[i];
        }

        /// <summary>To the right of the way at s (flat, unit).</summary>
        public Vector3 RightAt(float at) { var f = TangentAt(at); return new Vector3(f.z, 0f, -f.x); }

        /// <summary>How far to each side of the axis the walkable floor reaches at s (m).</summary>
        public float HalfWidthAt(float at)
        {
            if (at <= s[0]) return half[0];
            if (at >= s[s.Length - 1]) return half[s.Length - 1];
            int i = Seg(at);
            return Mathf.Lerp(half[i], half[i + 1], Mathf.InverseLerp(s[i], s[i + 1], at));
        }

        /// <summary>The point `side` metres to the right of the route at s (the route's height there).</summary>
        public Vector3 At(float at, float side) => PointAt(at) + RightAt(at) * side;

        /// <summary>The yaw (deg) of the way at s.</summary>
        public float YawAt(float at) { var f = TangentAt(at); return Mathf.Atan2(f.x, f.z) * Mathf.Rad2Deg; }

        /// <summary>Where a point is along the route: s of the nearest point of the route (flat), and its side.</summary>
        public float Project(Vector3 pos, out float side)
        {
            int hint = -1;
            return Project(pos, out side, ref hint);
        }

        /// <summary>As Project, searching near `hint` (a segment index, kept between calls; -1 = everywhere).</summary>
        public float Project(Vector3 pos, out float side, ref int hint)
        {
            int n = p.Length;
            int lo = 0, hi = n - 1;
            if (hint >= 0) { lo = Mathf.Max(0, hint - 12); hi = Mathf.Min(n - 1, hint + 24); }
            float best = float.MaxValue, bestS = 0f; int bestI = 0;
            var q = new Vector2(pos.x, pos.z);
            for (int i = lo; i < hi; i++)
            {
                var a = new Vector2(p[i].x, p[i].z); var b = new Vector2(p[i + 1].x, p[i + 1].z);
                var ab = b - a;
                float u = Mathf.Clamp01(Vector2.Dot(q - a, ab) / Mathf.Max(ab.sqrMagnitude, 1e-6f));
                float d = (a + ab * u - q).sqrMagnitude;
                if (d < best) { best = d; bestI = i; bestS = Mathf.Lerp(s[i], s[i + 1], u); }
            }
            // (a hint far off: search everywhere once)
            if (hint >= 0 && best > 400f) { hint = -1; return Project(pos, out side, ref hint); }
            hint = bestI;
            var r = RightAt(bestS);
            var c = PointAt(bestS);
            side = (pos.x - c.x) * r.x + (pos.z - c.z) * r.z;
            return bestS;
        }
    }
}
