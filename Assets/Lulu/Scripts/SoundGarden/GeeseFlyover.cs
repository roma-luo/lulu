using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-12-01: 「靠近第三个元素时，天上会有一群大雁飞过」) Something to see for scene 1's third sound, Geese Overhead
    /// (s1_geese): when Lulu comes within `nearMetres` of its sound, a skein of geese crosses the sky in a V, high over the
    /// meadow, flapping slowly: down the valley's middle (AlpineRoute), from behind her over her head and away in front of
    /// the camera (tested 2026-12-01: a line across the view ran into the valley's cliffs). While she stays near and has not
    /// collected it, another skein comes every `againSeconds`; after it is collected one more passes, then none.
    /// Built from primitives in the scene's simple rounded style (a long body, a long dark neck, a small head, two flat
    /// wings that beat), big enough to read as geese from the ground.
    /// </summary>
    public class GeeseFlyover : MonoBehaviour
    {
        public const string Id = "s1_geese";
        [Tooltip("How near to the geese's sound Lulu comes before the first skein crosses (m, flat)")] public float nearMetres = 55f;
        [Tooltip("Seconds between skeins while she stays near and has not collected it")] public float againSeconds = 32f;
        [Tooltip("How many geese in the V")] public int count = 9;
        [Tooltip("Height above Lulu they fly at (m)")] public float height = 28f;
        [Tooltip("How far in front of the camera their line crosses (m; only where the meadow has no route)")] public float ahead = 46f;
        [Tooltip("Along the valley: metres behind her they start, and metres in front of her they go to")] public Vector2 alongValley = new Vector2(60f, 170f);
        [Tooltip("Their speed (m/s)")] public float speed = 9f;
        [Tooltip("One goose's wingspan (m): large, so it reads from the ground")] public float wingspan = 2.4f;

        static GeeseFlyover inst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst != null) return;
            var go = new GameObject("GeeseFlyover");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<GeeseFlyover>();
        }

        class Goose { public Transform t, wingL, wingR; public float phase; public Vector3 slot; }
        Transform flock;
        Goose[] geese;
        Vector3 from, to;
        // (along the valley) the route's s from and to, and which way along it
        bool alongRoute; float sA, sB, sign = 1f;
        float t0 = -1f, dur, nextAt = -1f;
        bool lastAfterCollect;
        SoundSource src;

        /// <summary>(tests) skeins flown so far, and whether one is in the sky now.</summary>
        public static int Flights { get; private set; }
        public static bool Flying => inst != null && inst.t0 >= 0f;

        static readonly Color Body = new Color(0.52f, 0.48f, 0.43f), WingTip = new Color(0.42f, 0.39f, 0.36f),
            Neck = new Color(0.16f, 0.15f, 0.15f), Cheek = new Color(0.9f, 0.88f, 0.84f), Belly = new Color(0.78f, 0.75f, 0.7f);

        SoundSource Source()
        {
            if (src != null) return src;
            foreach (var s in CalibrationManager.Sources)
            {
                if (s == null) continue;
                var e = RhythmBook.For(s);
                if (e != null && e.id == Id) { src = s; break; }
            }
            return src;
        }

        void Update()
        {
            var g = Game.I;
            if (flock != null && t0 >= 0f) Fly();
            if (g == null || g.lulu == null || g.chapter != Chapter.Wasteland) { nextAt = -1f; lastAfterCollect = false; return; }
            var s = Source();
            if (s == null) return;
            bool collected = SoundGarden.I != null && SoundGarden.I.Collected(RhythmBook.Get(Id));
            float d = s.FlatDistance(g.lulu.transform.position);
            if (t0 >= 0f) return;
            if (collected)
            {
                if (!lastAfterCollect && nextAt >= 0f) { lastAfterCollect = true; Launch(); }
                return;
            }
            if (d > nearMetres) return;
            if (nextAt < 0f || Time.time >= nextAt) Launch();
        }

        public static void LaunchForTest() { if (inst != null) inst.Launch(); }

        float luluY;
        /// <summary>Over the valley's middle at s, `height` over its floor there (never lower than over where she stood).</summary>
        Vector3 RoutePoint(AlpineRoute route, float at)
        {
            var p = route.PointAt(at);
            p.y = Mathf.Max(p.y, luluY) + height;
            return p;
        }

        void Launch()
        {
            var g = Game.I;
            var cam = Camera.main;
            if (g == null || cam == null) return;
            if (flock == null) Build();
            Vector3 f = cam.transform.forward; f.y = 0f;
            if (f.sqrMagnitude < 1e-4f) f = Vector3.forward;
            f.Normalize();
            Vector3 r = new Vector3(f.z, 0f, -f.x);
            var route = AlpineRoute.Main;
            alongRoute = false;
            if (route != null && route.Length > 100f)
            {
                // down the valley's middle, the way the camera looks along it: from behind her, over her, away in front
                float s0 = route.Project(g.lulu.transform.position, out _);
                sign = Vector3.Dot(route.TangentAt(s0), f) >= 0f ? 1f : -1f;
                sA = Mathf.Clamp(s0 - sign * alongValley.x, 0f, route.Length);
                sB = Mathf.Clamp(s0 + sign * alongValley.y, 0f, route.Length);
                if (Mathf.Abs(sB - sA) < 80f)
                {
                    // near an end of the route: the other way
                    sign = -sign;
                    sA = Mathf.Clamp(s0 - sign * alongValley.x, 0f, route.Length);
                    sB = Mathf.Clamp(s0 + sign * alongValley.y, 0f, route.Length);
                }
                if (Mathf.Abs(sB - sA) >= 80f)
                {
                    alongRoute = true;
                    luluY = g.lulu.transform.position.y;
                    dur = Mathf.Abs(sB - sA) / Mathf.Max(1f, speed);
                    flock.position = RoutePoint(route, sA);
                    flock.rotation = Quaternion.LookRotation(route.TangentAt(sA) * sign, Vector3.up);
                }
            }
            if (!alongRoute)
            {
                // across the view, left to right or right to left in turn, a little slanting
                float side = Flights % 2 == 0 ? 1f : -1f;
                Vector3 dir = (r * side + f * 0.25f).normalized;
                Vector3 mid = g.lulu.transform.position + f * ahead + Vector3.up * height;
                float half = Mathf.Max(80f, ahead * 1.9f);
                from = mid - dir * half; to = mid + dir * half;
                dur = (to - from).magnitude / Mathf.Max(1f, speed);
                flock.rotation = Quaternion.LookRotation(dir, Vector3.up);
                flock.position = from;
            }
            flock.gameObject.SetActive(true);
            t0 = Time.time;
            nextAt = Time.time + dur + againSeconds;
            Flights++;
            Debug.Log($"[Lulu] geese: a skein of {count} crosses the sky ({dur:0} s)");
        }

        void Fly()
        {
            float u = (Time.time - t0) / dur;
            if (u >= 1f) { flock.gameObject.SetActive(false); t0 = -1f; return; }
            var route = alongRoute ? AlpineRoute.Main : null;
            if (route != null)
            {
                float at = Mathf.Lerp(sA, sB, u);
                flock.position = RoutePoint(route, at) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2f;
                var tan = route.TangentAt(at) * sign;
                if (tan.sqrMagnitude > 1e-4f) flock.rotation = Quaternion.Slerp(flock.rotation, Quaternion.LookRotation(tan, Vector3.up), Time.deltaTime * 1.5f);
            }
            else flock.position = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2f;
            float now = Time.time;
            foreach (var go in geese)
            {
                // slow wing beats, each goose a little out of step; the body bobs against the beat
                float a = Mathf.Sin(now * 3.4f + go.phase);
                go.wingL.localRotation = Quaternion.Euler(0f, 0f, 28f * a);
                go.wingR.localRotation = Quaternion.Euler(0f, 0f, -28f * a);
                go.t.localPosition = go.slot + Vector3.up * (-0.12f * a) + new Vector3(Mathf.Sin(now * 0.7f + go.phase) * 0.25f, 0f, 0f);
            }
        }

        void Build()
        {
            flock = new GameObject("skein of geese").transform;
            flock.SetParent(transform, false);
            geese = new Goose[count];
            float gap = wingspan * 1.15f;
            for (int i = 0; i < count; i++)
            {
                // the V: the leader at the point, the others alternately to its left and right, each further back
                int k = (i + 1) / 2;
                float sideOf = i == 0 ? 0f : (i % 2 == 1 ? -1f : 1f);
                var slot = new Vector3(sideOf * k * gap * 0.8f, Random.Range(-0.3f, 0.3f), -k * gap);
                geese[i] = MakeGoose(flock, slot, wingspan);
                geese[i].phase = i * 0.9f;
            }
        }

        static Goose MakeGoose(Transform parent, Vector3 slot, float span)
        {
            var t = new GameObject("goose").transform;
            t.SetParent(parent, false);
            t.localPosition = slot;
            t.localScale = Vector3.one * (span / 1.6f);
            var go = new Goose { t = t, slot = slot };
            // a long body, pale underneath; the long dark neck reaching forward; a small dark head with a pale cheek; a dark tail
            Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0f, 0f), new Vector3(0.26f, 0.22f, 0.7f), Body, false, "body");
            Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, -0.04f, 0.02f), new Vector3(0.2f, 0.16f, 0.56f), Belly, false, "belly");
            var neck = Mats.Prim(PrimitiveType.Capsule, t, new Vector3(0f, 0.03f, 0.48f), new Vector3(0.075f, 0.2f, 0.075f), Neck, false, "neck").transform;
            neck.localRotation = Quaternion.Euler(84f, 0f, 0f);
            Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0.05f, 0.7f), new Vector3(0.11f, 0.1f, 0.15f), Neck, false, "head");
            Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0.04f, 0.69f), new Vector3(0.115f, 0.06f, 0.07f), Cheek, false, "cheek");
            Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0.065f, 0.79f), new Vector3(0.04f, 0.03f, 0.09f), Neck, false, "bill");
            Mats.Prim(PrimitiveType.Sphere, t, new Vector3(0f, 0.02f, -0.36f), new Vector3(0.14f, 0.05f, 0.16f), Neck, false, "tail");
            // two flat wings on hinges at the shoulders: they beat about the body's long axis
            go.wingL = MakeWing(t, -1f);
            go.wingR = MakeWing(t, 1f);
            return go;
        }

        static Transform MakeWing(Transform body, float side)
        {
            var hinge = new GameObject(side < 0f ? "wing L" : "wing R").transform;
            hinge.SetParent(body, false);
            hinge.localPosition = new Vector3(side * 0.08f, 0.04f, 0.06f);
            // the wing: broad at the shoulder, swept back to the tip, its outer half darker
            var inner = Mats.Prim(PrimitiveType.Cube, hinge, new Vector3(side * 0.3f, 0f, -0.02f), new Vector3(0.6f, 0.02f, 0.3f), Body, false, "inner").transform;
            inner.localRotation = Quaternion.Euler(0f, side * -8f, 0f);
            var outer = Mats.Prim(PrimitiveType.Cube, hinge, new Vector3(side * 0.74f, 0f, -0.1f), new Vector3(0.42f, 0.018f, 0.2f), WingTip, false, "outer").transform;
            outer.localRotation = Quaternion.Euler(0f, side * -20f, 0f);
            return hinge;
        }
    }
}
