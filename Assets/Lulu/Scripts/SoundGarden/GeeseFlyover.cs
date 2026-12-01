using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-12-01: 「靠近第三个元素时，天上会有一群大雁飞过」) Something to see for scene 1's third sound, Geese Overhead
    /// (s1_geese): when Lulu comes within `nearMetres` of its sound, a skein of geese crosses the sky in a V, high over the
    /// meadow, flapping slowly: down the valley's middle (AlpineRoute), from behind her over her head and away in front of
    /// the camera (tested 2026-12-01: a line across the view ran into the valley's cliffs). Past the end of their stretch of
    /// the valley they fly straight on out of its end and climb (the meadow's height map, AlpineFlora, looked ahead along
    /// their line, so they never go into a slope): seen from the meadow they rise over the far snowy ranges and, smaller and
    /// smaller, fade into the sky (gone at once only if a ridge hides them from the camera first) (Eva 2026-12-01: 「飞到远处后突然消失了，改成飞跃山自然消失，不要和山体穿模」). While she stays near and has not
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
        [Tooltip("Along the valley: metres behind her they start, and metres in front of her they go to")] public Vector2 alongValley = new Vector2(60f, 130f);
        [Tooltip("Their speed (m/s)")] public float speed = 9f;
        [Tooltip("One goose's wingspan (m): large, so it reads from the ground")] public float wingspan = 2.4f;
        [Tooltip("How far above the ground under and ahead of them (the whole V) they keep at the least (m)")] public float clearance = 12f;
        [Tooltip("How far ahead along their line they look at the mountains (m)")] public float lookAhead = 220f;
        [Tooltip("Gone when they are this far from the camera (m), if no ridge has hidden them before; they fade into the sky over the last two fifths")] public float goneAt = 700f;
        [Tooltip("Past the valley: how steeply they climb (degrees): seen from the meadow they rise over the far snowy ranges (5 to 13 km off, their peaks some 15 to 20 degrees up) and fade into the sky long before they could reach them")] public float climbDeg = 22f;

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
        // past the stretch of the valley: flying straight on (heading, flat), climbing over what is ahead
        bool free; Vector3 heading, turnTo; float y, hiddenFor, nextHideLook;
        AlpineFlora flora;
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
            free = false; hiddenFor = 0f; nextHideLook = 0f;
            y = flock.position.y;
            if (flora == null) flora = FindFirstObjectByType<AlpineFlora>();
            flock.localScale = Vector3.one;
            nextAt = float.MaxValue;      // (set when this skein is gone)
            Flights++;
            Debug.Log($"[Lulu] geese: a skein of {count} crosses the sky ({dur:0} s)");
        }

        /// <summary>The ground's height at x, z from the meadow's height map (mountains too); false outside it.</summary>
        bool Ground(Vector3 p, out float h)
        {
            h = 0f;
            return flora != null && flora.HeightReady && flora.GroundHeight(p.x, p.z, out h);
        }

        /// <summary>How fast they must climb now (m/s, 0 = none) to keep `clearance` over everything ahead along `dir` (flat),
        /// under the whole V (its middle and its two wings' ends), arriving above each place in time at `speed`.</summary>
        float ClimbNeeded(Vector3 p, Vector3 dir, float atY)
        {
            Vector3 side = new Vector3(dir.z, 0f, -dir.x) * (wingspan * 1.15f * 0.8f * ((count - 1) / 2 + 1));
            float need = 0f;
            for (float d = 0f; d <= lookAhead; d += 5f)
            {
                Vector3 q = p + dir * d;
                float top = float.NegativeInfinity;
                if (Ground(q, out float h0)) top = h0;
                if (Ground(q + side, out float h1)) top = Mathf.Max(top, h1);
                if (Ground(q - side, out float h2)) top = Mathf.Max(top, h2);
                if (float.IsNegativeInfinity(top)) continue;
                float rise = top + clearance - atY;
                if (rise <= 0f) continue;
                // there in d / speed seconds (right under them: at once)
                need = Mathf.Max(need, rise / Mathf.Max(0.35f, d / Mathf.Max(1f, speed)));
            }
            if (free)
            {
                // and up and away in any case
                need = Mathf.Max(need, Mathf.Tan(climbDeg * Mathf.Deg2Rad) * speed);
            }
            return Mathf.Min(need, speed * 0.75f);
        }

        /// <summary>Whether the mountains stand between the camera and the skein (the height map along the line of sight).</summary>
        bool HiddenByRidge(Vector3 eye, Vector3 at)
        {
            float len = Vector3.Distance(eye, at);
            int n = Mathf.Clamp(Mathf.CeilToInt(len / 4f), 4, 160);
            for (int i = 1; i < n; i++)
            {
                Vector3 q = Vector3.Lerp(eye, at, i / (float)n);
                if (Ground(q, out float h) && h > q.y + 1.5f) return true;
            }
            return false;
        }

        void Gone(string why)
        {
            Debug.Log($"[Lulu] geese: the skein is gone ({why}, {Time.time - t0:0} s, at {flock.position})");
            flock.gameObject.SetActive(false);
            t0 = -1f;
            nextAt = Time.time + againSeconds;
        }

        void Fly()
        {
            float dt = Time.deltaTime;
            float u = (Time.time - t0) / Mathf.Max(0.01f, dur);
            var route = alongRoute ? AlpineRoute.Main : null;
            if (!free && u >= 1f)
            {
                // the end of their stretch: straight on from here, the way they are flying
                free = true;
                heading = flock.forward; heading.y = 0f;
                if (heading.sqrMagnitude < 1e-4f) heading = Vector3.forward;
                heading.Normalize();
                // straight on out of the valley's end, over the cloud sea towards the far ranges (the valley's walls stay to
                // either side), climbing: they rise over the mountains and fade into the sky far off
                turnTo = heading;
                Debug.Log($"[Lulu] geese: on over the mountains from {flock.position}, heading {heading}");
            }
            Vector3 p;
            float baseY;
            Vector3 dir;
            if (!free)
            {
                if (route != null)
                {
                    float at = Mathf.Lerp(sA, sB, u);
                    p = RoutePoint(route, at) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2f;
                    var tan = route.TangentAt(at) * sign;
                    if (tan.sqrMagnitude > 1e-4f) flock.rotation = Quaternion.Slerp(flock.rotation, Quaternion.LookRotation(tan, Vector3.up), dt * 1.5f);
                }
                else p = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 2f;
                baseY = p.y;
                dir = flock.forward; dir.y = 0f; dir = dir.sqrMagnitude > 1e-4f ? dir.normalized : Vector3.forward;
            }
            else
            {
                heading = Vector3.RotateTowards(heading, turnTo, 22f * Mathf.Deg2Rad * dt, 0f);
                p = flock.position + heading * speed * dt;
                baseY = float.NegativeInfinity;      // (on their own: only the mountains lift them)
                dir = heading;
            }
            // over the mountains: climb as fast as what is ahead needs (never into a slope); back down to their line slowly
            float climb = ClimbNeeded(p, dir, y);
            if (climb > 0f) y += climb * dt;
            else if (!free) y = Mathf.Max(baseY, y - 2f * dt);
            if (!free) y = Mathf.Max(y, baseY);
            if (Ground(p, out float under)) y = Mathf.Max(y, under + clearance);
            p.y = y;
            flock.position = p;
            if (free)
            {
                // a little nose-up while they climb
                float pitch = -Mathf.Atan2(climb, Mathf.Max(1f, speed)) * Mathf.Rad2Deg * 0.6f;
                flock.rotation = Quaternion.Slerp(flock.rotation, Quaternion.LookRotation(heading, Vector3.up) * Quaternion.Euler(pitch, 0f, 0f), dt * 2f);
                // gone once a ridge hides them from the camera, or they are too far off to see, or (safety) after a long while
                var cam = Camera.main;
                if (cam != null)
                {
                    float far = Vector3.Distance(cam.transform.position, p);
                    if (Time.time >= nextHideLook)
                    {
                        nextHideLook = Time.time + 0.2f;
                        hiddenFor = HiddenByRidge(cam.transform.position, p) ? hiddenFor + 0.2f : 0f;
                    }
                    if (hiddenFor >= 0.6f) { Gone("behind the ridge"); return; }
                    // far off they fade into the sky (smaller and smaller), not out of it at once
                    flock.localScale = Vector3.one * (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(goneAt * 0.6f, goneAt, far)));
                    if (far > goneAt) { Gone("too far off to see"); return; }
                }
                if (Time.time - t0 > dur + 120f) { Gone("a long while"); return; }
            }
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
