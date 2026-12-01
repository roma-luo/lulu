using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// (Sound Garden, fluid: s1_geese, DECISIONS_LOG 85 ⑤) The geese have no model and get none: a V of soft shadows glides over
    /// the meadow (Alpine.hlsl ALCloudShadow, LuluGroove.hlsl LGGeese). A pass leaves on a bar line (the first on the wake's own),
    /// then every meadow.geeseEveryBars bars, across the camera's view (geeseHeadingDeg) a little to the side of Lulu.
    /// Only once s1_geese is awake; all its numbers are meadow.geese*.
    /// </summary>
    public static class GrooveGeese
    {
        static bool passing;
        static double passStart;
        static Vector2 start, dir;
        static long lastBar = long.MinValue;
        static readonly int IdP = Shader.PropertyToID("_LuluGeeseP"), IdA = Shader.PropertyToID("_LuluGeeseA"),
            IdB = Shader.PropertyToID("_LuluGeeseB"), IdC = Shader.PropertyToID("_LuluGeeseC");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { passing = false; lastBar = long.MinValue; }

        /// <summary>Where the leader is now (world x, z) while a pass is on.</summary>
        public static bool Leader(out Vector2 at, out Vector2 heading)
        {
            heading = dir;
            at = start + dir * (float)((Groove.Seconds - passStart) * Groove.Fx.meadow.geeseSpeed);
            return passing;
        }

        static void Off() { Shader.SetGlobalVector(IdB, Vector4.zero); Shader.SetGlobalVector(IdC, Vector4.zero); }

        public static void Apply(GrooveFx fx, bool fluid)
        {
            var md = fx.meadow;
            var e = GrooveFluid.ElementOf(md.scene, md.geeseSlot);
            var w = e != null ? GrooveFluid.WakeOf(e.id) : null;
            float gate = GrooveFluid.Gate(md.scene);
            if (!fluid || md.geese <= 0f || w == null || !w.begun || gate <= 0.001f) { passing = false; Off(); return; }

            int bpb = Mathf.Max(1, Groove.BeatsPerBar) * Mathf.Max(1, md.geeseEveryBars);
            long bar = (long)Math.Floor(Groove.Beats / bpb);
            // a new pass on a bar line (only forwards: the beat count may fall back a little after frames are captured)
            bool due = lastBar == long.MinValue || bar > lastBar;
            if (due) lastBar = bar;
            float speed = Mathf.Max(0.5f, md.geeseSpeed);
            float formation = md.geeseSpacing * (md.geeseCount / 2 + 1);
            if (passing && (Groove.Seconds - passStart) * speed > md.geesePath + formation) passing = false;
            if (due && !passing) Begin(md);
            if (!passing) { Off(); return; }

            float t = (float)(Groove.Seconds - passStart);
            Vector2 leader = start + dir * (t * speed);
            // in and out softly at the path's ends (the shadow comes from out of the picture anyway)
            float s = t * speed / Mathf.Max(1f, md.geesePath + formation);
            float edge = Mathf.Clamp01(s / 0.08f) * Mathf.Clamp01((1f - s) / 0.08f);
            float a = md.geeseAngleDeg * Mathf.Deg2Rad;
            Shader.SetGlobalVector(IdP, new Vector4(leader.x, leader.y, dir.x, dir.y));
            Shader.SetGlobalVector(IdA, new Vector4(Mathf.Clamp(md.geeseCount, 1, 15), md.geeseSpan * 0.5f, md.geeseLength * 0.5f, md.geeseSpacing));
            Shader.SetGlobalVector(IdB, new Vector4(Mathf.Sin(a), Mathf.Cos(a), md.geeseSoft, md.geeseDepth * w.level * gate * GrooveFluid.Gain * edge));
            Shader.SetGlobalVector(IdC, new Vector4(md.geeseFlutter * GrooveFluid.Amp(md.scene) * edge, md.geeseFlap, GrooveFluid.GeeseFlap.Frac, md.geeseAmbient * w.level * gate * GrooveFluid.Gain * edge));
        }

        static void Begin(GrooveFx.Meadow md)
        {
            var g = Game.I;
            Vector3 l = g != null && g.lulu != null ? g.lulu.transform.position : Vector3.zero;
            var cam = Camera.main;
            Vector3 f = cam != null ? cam.transform.forward : Vector3.forward;
            Vector2 fwd = new Vector2(f.x, f.z);
            fwd = fwd.sqrMagnitude > 1e-6f ? fwd.normalized : Vector2.up;
            Vector2 right = new Vector2(fwd.y, -fwd.x);
            float h = md.geeseHeadingDeg * Mathf.Deg2Rad;
            dir = (fwd * Mathf.Cos(h) + right * Mathf.Sin(h)).normalized;
            Vector2 left = new Vector2(-dir.y, dir.x);
            Vector2 centre = new Vector2(l.x, l.z) + left * md.geeseOffset;
            start = centre - dir * (md.geesePath * 0.5f);
            passStart = Groove.Seconds;
            passing = true;
            Debug.Log($"[Lulu] groove: geese pass from ({start.x:F0}, {start.y:F0}) heading ({dir.x:F2}, {dir.y:F2}) on bar {Groove.Beats / Mathf.Max(1, Groove.BeatsPerBar):F1}");
        }
    }

    /// <summary>
    /// (Sound Garden, fluid: s3_footsteps) Each of Lulu's steps on the gorge's floor once the footsteps are awake there: the last
    /// six steps (where, when, how awake) as the global array _LuluGrooveStep, a soft ring going out round each in
    /// LuluGorgeGround (LuluGroove.hlsl LGStepRings). Not a decal system: nothing is stored but the six.
    /// </summary>
    public static class GrooveSteps
    {
        struct Step { public Vector2 at; public double t; public float k; }
        static readonly Step[] steps = new Step[6];
        static int next;
        static LuluController hooked;
        static readonly Vector4[] buf = new Vector4[6];
        static readonly int IdStep = Shader.PropertyToID("_LuluGrooveStep"), IdK = Shader.PropertyToID("_LuluGrooveStepK"), IdL = Shader.PropertyToID("_LuluGrooveStepL");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Array.Clear(steps, 0, steps.Length); next = 0; hooked = null; }

        static void OnStep(int n)
        {
            var fx = Groove.Fx;
            if (!GrooveFluid.Fluid || hooked == null) return;
            var e = GrooveFluid.ElementOf(fx.sand.scene, fx.sand.stepsSlot);
            if (e == null) return;
            Vector3 p = hooked.transform.position;
            float k = GrooveFluid.AwakeAt(e.id, p);
            if (k <= 0.001f) return;
            steps[next] = new Step { at = new Vector2(p.x, p.z), t = Groove.Seconds, k = k };
            next = (next + 1) % steps.Length;
        }

        public static void Apply(GrooveFx fx, bool fluid)
        {
            var g = Game.I;
            var l = g != null ? g.lulu : null;
            if (l != hooked)
            {
                if (hooked != null) hooked.Footstep -= OnStep;
                hooked = l;
                if (hooked != null) hooked.Footstep += OnStep;
            }
            var sd = fx.sand;
            float amp = GrooveFluid.Amp(sd.scene);
            float life = Mathf.Max(0.05f, sd.stepBeats * Groove.BeatSeconds);
            for (int i = 0; i < steps.Length; i++)
            {
                var s = steps[i];
                float age = (float)(Groove.Seconds - s.t);
                buf[i] = fluid && s.k > 0f && age < life ? new Vector4(s.at.x, s.at.y, Mathf.Max(0f, age), s.k) : Vector4.zero;
            }
            Shader.SetGlobalVectorArray(IdStep, buf);
            Shader.SetGlobalVector(IdK, new Vector4(sd.stepRadius, sd.stepWidth, sd.stepBright * amp, sd.stepNormal * amp));
            Shader.SetGlobalVector(IdL, new Vector4(life, sd.stepStart, 0f, 0f));
        }
    }

    /// <summary>
    /// (Sound Garden, fluid: s3_tumbleweed) One of the gorge's tumbleweeds (prop_tumbleweed, placed by SpawnAround when the gorge
    /// loads, round the tumbleweed's sound along the walk; the scene file untouched). Still before the tumbleweed is collected;
    /// woken (its wake field reaching it) it rolls down the wind a little on every bar (sand.rollMetres over sand.rollShare of
    /// the bar, a small hop), lands squashed keeping its volume and springs back; after sand.rollBars bars it drifts back to
    /// where it lay as slowly. A root on the ground (the squash, along world up) → a spin at its middle (the roll) → the prefab.
    /// </summary>
    public class GrooveTumble : MonoBehaviour
    {
        // along the walk (metres from the sound, + = further on) and to its right (m): not evenly, some close together
        static readonly Vector2[] Around = { new Vector2(-22f, 4.5f), new Vector2(-15f, -5.5f), new Vector2(-12f, -3.2f), new Vector2(-3f, 6f), new Vector2(7f, -6.5f), new Vector2(16f, 4f) };
        public const string Id = "s3_tumbleweed";

        Transform spin;
        Vector3 rest;
        float radius = 0.4f;
        // (Eva 2026-12-01) the one at the tumbleweed's sound itself: it rolls once the sand wind is collected (the wind
        // drives it); the others stay where they grew until the tumbleweed is collected (Roma's wake)
        bool hero;
        float heroA;
        int index;
        float grown;
        CapsuleCollider body;
        /// <summary>The sand wind (s3's first element): once collected, the tumbleweed at the sound starts to roll.</summary>
        public const string WindId = "s3_sandwind";
        /// <summary>(tests) the tumbleweeds placed now.</summary>
        public static readonly List<GrooveTumble> All = new List<GrooveTumble>();
        void OnEnable() { if (!All.Contains(this)) All.Add(this); }
        void OnDisable() => All.Remove(this);
        public bool Hero => hero;
        public float Grown => grown;
        double startBar = -1;
        readonly RaycastHit[] hits = new RaycastHit[8];

        /// <summary>Places the tumbleweeds round the tumbleweed's sound (at `along` share of the walk), into `parent`.</summary>
        public static void SpawnAround(Transform parent, Vector3[] walk, float along)
        {
            var fx = Groove.Fx.sand;
            if (fx.tumbleweeds <= 0f || walk == null) return;
            var props = GardenProps.Load();
            if (props == null || props.tumbleweed == null) { Debug.LogWarning("[Lulu] groove: no Resources/SoundGarden/garden_props (tumbleweed): no tumbleweeds"); return; }
            float len = new Polyline(walk).Length;
            int i = 0;
            // the first is the one at the sound itself (a little to its side, so it does not sit in the sound's light)
            var spots = new List<Vector2> { new Vector2(0f, 1.8f) };
            spots.AddRange(Around);
            foreach (var o in spots)
            {
                float share = Mathf.Clamp01(along + o.x / Mathf.Max(1f, len));
                Vector3 at = GardenPlacements.OnWalk(walk, share, o.y);
                var root = new GameObject("groove_tumbleweed_" + i);
                root.transform.SetParent(parent, false);
                root.transform.position = at;
                var sp = new GameObject("spin").transform;
                sp.SetParent(root.transform, false);
                var inst = Instantiate(props.tumbleweed, sp);
                inst.name = props.tumbleweed.name;
                foreach (var c in inst.GetComponentsInChildren<Collider>(true)) Destroy(c);
                inst.transform.localRotation = Quaternion.Euler(0f, (i * 137.5f) % 360f, 0f);
                // its size from its renderers; its middle put on the spin (prop_tumbleweed_v1's pivot is at its middle, not its
                // foot), the spin a radius above the ground: it rolls about its middle and rests on the ground
                float h = 0.8f;
                var rs = inst.GetComponentsInChildren<Renderer>();
                if (rs.Length > 0)
                {
                    var b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                    h = Mathf.Max(0.1f, b.size.y);
                    inst.transform.position += sp.position - b.center;
                }
                var t = root.AddComponent<GrooveTumble>();
                t.spin = sp; t.radius = h * 0.5f; t.rest = at; t.hero = i == 0; t.index = i;
                sp.localPosition = Vector3.up * t.radius;
                // (Eva 2026-12-01) a body: Lulu walks round it, not through it. An upright capsule on the root (it moves and
                // grows with it but does not turn with the roll), as wide as the twigs a little inside, and taller than her step
                // (CharacterController.stepOffset 0.32 m): a low ball she would climb over (tested 2026-12-01)
                t.body = root.AddComponent<CapsuleCollider>();
                t.body.direction = 1;
                t.body.radius = t.radius * 0.85f;
                t.body.height = Mathf.Max(1.2f, t.radius * 2f);
                t.body.center = new Vector3(0f, t.body.height * 0.5f, 0f);
                i++;
            }
            Debug.Log($"[Lulu] groove: {i} tumbleweeds placed round the tumbleweed's sound");
        }

        float Ground(Vector3 p)
        {
            int n = Physics.RaycastNonAlloc(p + Vector3.up * 3f, Vector3.down, hits, 8f, ~0, QueryTriggerInteraction.Ignore);
            float best = float.NegativeInfinity;
            for (int i = 0; i < n; i++)
            {
                var c = hits[i].collider;
                if (c == null || c.GetComponentInParent<LuluController>() != null || c.GetComponentInParent<GrooveTumble>() != null) continue;
                if (hits[i].point.y > best) best = hits[i].point.y;
            }
            return float.IsNegativeInfinity(best) ? p.y : best;
        }

        /// <summary>(Eva 2026-12-01) Before the wind: they grow where they lie as Lulu comes up the gorge (from a small knot to
        /// full size, each a little later than the one before), still. Grown, they stay grown.</summary>
        float Grow()
        {
            var g = Game.I;
            if (g == null || g.lulu == null) return grown;
            Vector3 p = g.lulu.transform.position;
            float d = new Vector2(p.x - rest.x, p.z - rest.z).magnitude;
            float target = Mathf.InverseLerp(95f - index * 6f, 30f - index * 2f, d);
            grown = Mathf.Max(grown, Mathf.MoveTowards(grown, target, Time.deltaTime * 0.25f));
            return grown;
        }

        bool WindCollected()
        {
            var sg = SoundGarden.I;
            return sg != null && sg.Collected(RhythmBook.Get(WindId));
        }

        void LateUpdate()
        {
            var sd = Groove.Fx.sand;
            float size = Mathf.Lerp(0.2f, 1f, GrooveMath.Smooth01(Grow()));
            body.enabled = size > 0.45f;
            float a = GrooveFluid.Fluid && sd.tumbleweeds > 0f ? GrooveFluid.AwakeAt(Id, rest) * GrooveFluid.Gain : 0f;
            // the one at the sound rolls as soon as the sand wind is collected (and the wind is what rolls it)
            if (hero && WindCollected()) { heroA = Mathf.MoveTowards(heroA, 1f, Time.deltaTime * 0.5f); a = Mathf.Max(a, heroA); }
            if (a <= 0.0001f)
            {
                Vector3 r = rest; r.y = Ground(rest) - radius * (1f - size);   // a small one sits down in the sand
                transform.position = r; transform.localScale = Vector3.one * size; spin.localRotation = Quaternion.identity;
                startBar = -1;
                return;
            }
            double bars = GrooveFluid.Bar.Value;
            if (startBar < 0) startBar = bars;
            int N = Mathf.Max(1, sd.rollBars);
            double u = (bars - startBar) % (2.0 * N);
            float dist, hop = 0f, s = 1f;
            if (u < N)
            {
                int k = (int)Math.Floor(u);
                float f = (float)(u - k);
                float rs = Mathf.Clamp(sd.rollShare, 0.05f, 0.95f);
                float g = Mathf.Clamp01(f / rs);
                dist = (k + GrooveMath.Smooth01(g)) * sd.rollMetres;
                if (f < rs) hop = sd.hop * Mathf.Sin(Mathf.PI * g);
                else
                {
                    // landed: down, keeping its volume, then back (a short soft dip)
                    float x = Mathf.Clamp01((f - rs) / ((1f - rs) * 0.45f));
                    s = 1f - sd.squash * Mathf.Sin(Mathf.PI * x);
                }
            }
            else
            {
                float x = (float)((u - N) / N);
                dist = N * sd.rollMetres * (1f - GrooveMath.Smooth01(x));
            }
            dist *= a; hop *= a; s = Mathf.Lerp(1f, s, a);
            Vector2 wd = GrooveFluid.Dir(sd.windDirDeg);
            Vector3 w = new Vector3(wd.x, 0f, wd.y);
            Vector3 p = rest + w * dist;
            p.y = Ground(p);
            transform.position = p + Vector3.up * hop;
            transform.localScale = GrooveMath.Squash(s) * size;
            spin.localRotation = Quaternion.AngleAxis(dist / Mathf.Max(0.05f, radius) * Mathf.Rad2Deg, Vector3.Cross(Vector3.up, w));
        }
    }
}
