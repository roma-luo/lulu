using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    public enum OrangeMode { Trail, Guide, Orbit, Perch, FlyTo, Hand, Free }

    public class FireflyColumn
    {
        public string name;
        public SoundKind kind;
        public Color color;
        public int voice;            // QueueHarmony voice
        public bool river;           // chapter 3 column: wavy, white core, orange edge, cannot be absorbed
        public readonly List<Vector3> pos = new List<Vector3>();
        public readonly List<Vector3> vel = new List<Vector3>();
        public int Count => pos.Count;
        public int collected;        // for the sound book (stays after absorption)
        public bool absorbing, absorbed;
        public Vector3 absorbTarget;
        public float absorbTime;
        public float shake;          // river column trembling in the hall
        public float slot;           // lateral slot -1..1
        public float fade = 1f;      // 0..1 visibility (ch5: pushed away)
        public float talk;           // >0: its newest firefly answers an orange one in short blinks (library, 2-14)
    }

    public class OrangeFly
    {
        public Vector3 pos, vel, target;
        public OrangeMode mode;
        public float lag = 0.3f, lagGoal = 0.3f;
        public float seed;
        public float brightness = 1f;   // multiplier, 0 = out
        public float size = 1f;
        public bool isFirst;
        public bool alive = true;
        public float orbitAngle, orbitRadius = 1f, orbitHeight = 1f, orbitSpeed = 1f;
        public float talk;              // >0 while talking to a neighbour
        public bool talkLong = true;    // which half of the long-short exchange this one blinks
        public float speed = 3f;
        public Color color = new Color(1f, 0.55f, 0.15f);
        // (river, §11.15) a soft halo round it (x its size; 0 = none, as everywhere else) and how bright; steady = no late blink
        public float halo, haloK = 0.25f;
        public bool steady;
        public bool syncBlink;          // white strays blink with the queue
        public bool Arrived => (pos - target).sqrMagnitude < 0.04f;
    }

    /// <summary>
    /// Every firefly in the game (narrative 0.5). White columns trail behind Lulu like kite tails over the
    /// camera; orange ones keep their own late rhythm and never join a column; the cloud is the thousands.
    /// Simulated here, drawn through two particle systems used only as billboard renderers.
    /// </summary>
    public class FireflySwarm : MonoBehaviour
    {
        public static FireflySwarm I { get; private set; }

        public Transform lulu;
        [Header("Queue layout (tunable in the lab)")]
        public float startBack = 0.8f;
        public float startUp = 1.6f;
        public float spread = 1.2f;
        public float stepBack = 0.38f;
        public float stepUp = 0.16f;
        public float blinkHz = 1f;
        public float whiteSize = 0.05f, orangeSize = 0.065f, cloudSize = 0.05f;
        [Range(0, 2)] public float whiteBrightness = 1f;
        [Range(0, 2)] public float orangeBrightness = 1f;
        [Range(0, 2)] public float cloudBrightness = 1f;

        public readonly List<FireflyColumn> columns = new List<FireflyColumn>();
        public readonly List<OrangeFly> oranges = new List<OrangeFly>();
        public OrangeFly First;

        // cloud
        struct CloudP { public Vector3 pos, vel; public float seed, bright; }
        CloudP[] cloud = new CloudP[0];
        public int cloudCount;
        /// <summary>Where cloud particle i wants to be at time t.</summary>
        public Func<int, float, Vector3> cloudTarget;
        /// <summary>Where newly woken cloud particles appear.</summary>
        public Func<int, Vector3> cloudSpawn;
        public float cloudFollow = 2.5f;
        public float cloudJitter = 0.6f;
        public Color cloudColor = new Color(1f, 0.55f, 0.18f);
        [Tooltip("Under the lotus (the river): the cloud's brightness, size and colour, as far as TimeOfDay.underCanopy says.")]
        public float canopyCloudBrightness = 0.45f, canopyCloudSize = 0.7f;
        public Color canopyCloudColor = new Color(1f, 0.62f, 0.28f);
        [Tooltip("Under the lotus: the white trailing lights (and the river column's white cores), brightness and size.")]
        public float canopyWhiteBrightness = 0.55f, canopyWhiteSize = 0.75f;

        ParticleSystem psEntities, psCloud;
        ParticleSystem.Particle[] bufE, bufC;
        int MaxEntities = 500;         // CLAUDE.md §4 and narrative D06: about 500 individual fireflies at most
        const int MaxCloud = 6000;
        float yawSmoothed;
        Vector3 luluPrev;
        float t;
        int caughtCol = -1, caughtIdx = -1; float caughtTimer; Vector3 caughtPalm;

        public event Action<FireflyColumn> ColumnAdded;
        public QueueHarmony harmony;

        public static readonly Color White = new Color(0.82f, 0.9f, 1f);

        void Awake()
        {
            I = this;
            var tune = Tuning.I;
            startBack = tune.queueStartBack; startUp = tune.queueStartUp; spread = tune.queueSpread;
            stepBack = tune.queueStepBack; stepUp = tune.queueStepUp; blinkHz = tune.blinkHz;
            MaxEntities = Mathf.Max(16, tune.maxEntities);
            psEntities = MakePS("FirefliesEntities", MaxEntities);
            psCloud = MakePS("FirefliesCloud", MaxCloud);
            bufE = new ParticleSystem.Particle[MaxEntities];
            bufC = new ParticleSystem.Particle[MaxCloud];
            // (Roma 2026-12-01) the glow drawn in the quad (Lulu/FireflyGlow); the old material stays for SoundLightFx.Legacy
            rE = psEntities.GetComponent<ParticleSystemRenderer>(); rC = psCloud.GetComponent<ParticleSystemRenderer>();
            legacyE = rE.sharedMaterial; legacyC = rC.sharedMaterial;
            var gs = Resources.Load<Shader>("Shaders/LuluFireflyGlow");
            if (gs != null)
            {
                glowE = new Material(gs) { name = "FirefliesEntitiesGlow" };
                glowC = new Material(gs) { name = "FirefliesCloudGlow" };
                glowE.SetFloat("_NearFade", tune.nearFade); glowC.SetFloat("_NearFade", tune.nearFade);
            }
            else Debug.LogWarning("[Lulu] fireflies: Resources/Shaders/LuluFireflyGlow.shader missing; drawn as before");
        }

        ParticleSystemRenderer rE, rC;
        Material legacyE, legacyC, glowE, glowC;

        ParticleSystem MakePS(string name, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            go.layer = RiverReflection.FxLayer;       // not in the river's reflection (TransparentFX; every other camera draws it)
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.maxParticles = max; main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startLifetime = 1000f; main.startSpeed = 0f; main.playOnAwake = false; main.loop = true;
            main.simulationSpeed = 0.0001f;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            var m = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow, name = name };
            if (m.HasProperty("_NearFade")) m.SetFloat("_NearFade", Tuning.I.nearFade);   // closer to the camera than this, they fade (0.5)
            r.sharedMaterial = m;
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sortingFudge = 0; r.minParticleSize = 0.0005f; r.maxParticleSize = 0.5f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        // ------------------------------------------------------------------ API

        public FireflyColumn AddColumn(string name, SoundKind kind, Color color, int count, Vector3? from = null, bool river = false)
        {
            var c = new FireflyColumn { name = name, kind = kind, color = color, river = river, voice = columns.Count };
            Vector3 p0 = from ?? (lulu != null ? lulu.position + Vector3.up * 1.6f : Vector3.zero);
            for (int k = 0; k < count; k++)
            {
                c.pos.Add(from.HasValue ? p0 : SlotTarget(columns.Count, Mathf.Max(1, columns.Count + 1), k, false));
                c.vel.Add(Vector3.zero);
            }
            c.collected = count;
            columns.Add(c);
            Relayout();
            if (harmony != null && !river) harmony.SetVoice(c.voice, true);
            ColumnAdded?.Invoke(c);
            return c;
        }

        public void AddToColumn(FireflyColumn c, Vector3 from)
        {
            c.pos.Add(from); c.vel.Add(Vector3.zero); c.collected++;
        }

        public FireflyColumn Find(SoundKind k) => columns.Find(c => c.kind == k);
        public int WhiteColumnCount => columns.FindAll(c => !c.river && !c.absorbed).Count;

        void Relayout()
        {
            var live = columns.FindAll(c => !c.river);
            int n = live.Count;
            // old columns in the middle, new ones out to the sides, alternating
            for (int i = 0; i < n; i++)
            {
                float u = n == 1 ? 0f : (i / (float)(n - 1)) * 2f - 1f;
                live[i].slot = u;
            }
        }

        public OrangeFly AddOrange(Vector3 pos, OrangeMode mode, bool first = false)
        {
            var o = new OrangeFly
            {
                pos = pos, target = pos, mode = mode, isFirst = first,
                seed = UnityEngine.Random.value * 100f,
                lag = UnityEngine.Random.Range(0.1f, 0.6f),
                orbitAngle = UnityEngine.Random.value * 360f,
                orbitRadius = UnityEngine.Random.Range(0.6f, 1.4f),
                orbitHeight = UnityEngine.Random.Range(0.5f, 1.5f),
                orbitSpeed = UnityEngine.Random.Range(25f, 70f) * (UnityEngine.Random.value < 0.5f ? -1 : 1)
            };
            o.lagGoal = o.lag;
            oranges.Add(o);
            if (first) First = o;
            return o;
        }

        public void SetOrangeMode(OrangeMode m, bool includeFirst)
        {
            foreach (var o in oranges) if (includeFirst || !o.isFirst) o.mode = m;
        }

        /// <summary>Chapter 4: pull a column out of the queue into the music box.</summary>
        public void Absorb(FireflyColumn c, Vector3 target)
        {
            if (c.river) { c.shake = 1f; return; }
            c.absorbing = true; c.absorbTarget = target; c.absorbTime = 0f;
        }

        /// <summary>Chapter 5: a column comes back out of the hall into the star river.</summary>
        public void Restore(FireflyColumn c, Vector3 from)
        {
            c.absorbed = false; c.absorbing = false;
            c.pos.Clear(); c.vel.Clear();
            for (int k = 0; k < c.collected; k++) { c.pos.Add(from + UnityEngine.Random.insideUnitSphere * 2f); c.vel.Add(Vector3.zero); }
            if (harmony != null) harmony.SetVoice(c.voice, true);
            Relayout();
        }

        /// <summary>Chapter 4: try to catch a firefly that is being taken. Returns true if one is now in the palm.</summary>
        public bool Catch(Vector3 palm)
        {
            if (caughtCol >= 0) return true;
            for (int ci = 0; ci < columns.Count; ci++)
            {
                var c = columns[ci];
                if (!c.absorbing || c.Count == 0) continue;
                caughtCol = ci; caughtIdx = 0; caughtTimer = UnityEngine.Random.Range(Tuning.I.catchSeconds.x, Tuning.I.catchSeconds.y); caughtPalm = palm;
                return true;
            }
            return false;
        }

        public bool Caught => caughtCol >= 0;
        public void UpdatePalm(Vector3 palm) { caughtPalm = palm; }
        public void ReleaseCatch() { caughtTimer = Mathf.Min(caughtTimer, 0.01f); }

        public void SetCloudCount(int n) { cloudCount = Mathf.Clamp(n, 0, MaxCloud); EnsureCloud(); }

        void EnsureCloud()
        {
            if (cloud.Length >= cloudCount) return;
            int old = cloud.Length;
            Array.Resize(ref cloud, Mathf.Min(MaxCloud, Mathf.Max(cloudCount, old * 2)));
            for (int i = old; i < cloud.Length; i++)
            {
                Vector3 p = cloudSpawn != null ? cloudSpawn(i) : (lulu != null ? lulu.position + UnityEngine.Random.insideUnitSphere * 3f + Vector3.up : Vector3.zero);
                cloud[i] = new CloudP { pos = p, seed = UnityEngine.Random.value * 1000f, bright = 0f };
            }
        }

        /// <summary>Re-seed cloud particles from the spawn function (e.g. a burst out of the flowers).</summary>
        public void RespawnCloud(int from, int to)
        {
            EnsureCloud();
            for (int i = from; i < Mathf.Min(to, cloud.Length); i++)
            {
                cloud[i].pos = cloudSpawn != null ? cloudSpawn(i) : cloud[i].pos;
                cloud[i].bright = 0f;
            }
        }

        // ---------------------------------------------------------------- layout

        Vector3 SlotTarget(int ci, int n, int k, bool river)
        {
            if (lulu == null) return Vector3.zero;
            Quaternion rot = Quaternion.Euler(0, yawSmoothed, 0);
            float spreadNow = spread + 0.07f * Mathf.Max(0, n - 6);
            float x = (ci >= 0 && ci < columns.Count ? columns[ci].slot : 0f) * spreadNow;
            float sway = Mathf.Sin(t * 0.7f + k * 0.45f + ci * 1.3f) * 0.07f * Mathf.Sqrt(k + 1);
            Vector3 local = new Vector3(x * (1f + k * 0.025f) + sway, startUp + k * stepUp + Mathf.Sin(t * 0.5f + ci) * 0.03f, -(startBack + k * stepBack));
            return lulu.position + rot * local;
        }

        Vector3 RiverTarget(int ci, int k)
        {
            Quaternion rot = Quaternion.Euler(0, yawSmoothed, 0);
            float wave = Mathf.Sin(t * 1.4f - k * 0.55f);
            Vector3 local = new Vector3(Mathf.Sin(t * 0.6f + k * 0.35f) * 0.45f, 1.05f + wave * 0.28f + k * 0.04f, -(0.5f + k * 0.34f));
            return lulu.position + rot * local;
        }

        /// <summary>The end of the queue, where the first orange firefly trails (chapter 1).</summary>
        public Vector3 QueueTail
        {
            get
            {
                int longest = 1;
                foreach (var c in columns) if (!c.river && !c.absorbed) longest = Mathf.Max(longest, c.Count);
                return SlotTarget(-1, 1, longest + 1, false);
            }
        }

        // ---------------------------------------------------------------- simulate

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f || lulu == null) return;
            t += dt;
            float luluYaw = lulu.eulerAngles.y;
            yawSmoothed = Mathf.LerpAngle(yawSmoothed, luluYaw, 1f - Mathf.Exp(-dt * 1.6f));

            int liveWhite = 0;
            foreach (var c in columns) if (!c.river && !c.absorbed) liveWhite++;
            int ci = 0;
            foreach (var c in columns)
            {
                if (c.absorbed) { ci++; continue; }
                c.shake = Mathf.MoveTowards(c.shake, 0f, dt * 0.15f);
                if (c.absorbing)
                {
                    c.absorbTime += dt;
                    for (int k = c.Count - 1; k >= 0; k--)
                    {
                        if (ci == caughtCol && k == caughtIdx) continue;
                        float start = k * 0.12f;
                        if (c.absorbTime < start) { Follow(c, ci, liveWhite, k, dt); continue; }
                        Vector3 d = c.absorbTarget - c.pos[k];
                        c.vel[k] = Vector3.Lerp(c.vel[k], d.normalized * 9f + Noise3(k + ci * 31) * 2f, dt * 3f);
                        c.pos[k] += c.vel[k] * dt;
                        if (d.sqrMagnitude < 1f) { c.pos.RemoveAt(k); c.vel.RemoveAt(k); if (ci == caughtCol && k < caughtIdx) caughtIdx--; }
                    }
                    if (c.Count == 0 && caughtCol != ci)
                    {
                        c.absorbing = false; c.absorbed = true;
                        if (harmony != null) harmony.SetVoice(c.voice, false);
                        Relayout();
                    }
                }
                else
                {
                    for (int k = 0; k < c.Count; k++) Follow(c, ci, liveWhite, k, dt);
                }
                ci++;
            }

            // a caught firefly struggles in the palm, then goes anyway (K02)
            if (caughtCol >= 0)
            {
                var c = columns[caughtCol];
                if (caughtIdx >= c.Count) { caughtCol = -1; }
                else
                {
                    caughtTimer -= dt;
                    Vector3 jitter = Noise3(Mathf.RoundToInt(t * 30f)) * 0.06f;
                    c.pos[caughtIdx] = Vector3.Lerp(c.pos[caughtIdx], caughtPalm + jitter + (c.absorbTarget - caughtPalm).normalized * 0.05f * Mathf.Sin(t * 25f), dt * 12f);
                    if (caughtTimer <= 0f) { caughtCol = -1; }
                }
            }

            UpdateOranges(dt);
            UpdateCloud(dt);
        }

        void Follow(FireflyColumn c, int ci, int n, int k, float dt)
        {
            Vector3 target = c.river ? RiverTarget(ci, k) : SlotTarget(ci, n, k, false);
            if (c.shake > 0f) target += Noise3(k * 7 + ci + Mathf.RoundToInt(t * 20)) * c.shake * 0.25f;
            float rate = 6f / (1f + k * 0.12f);
            c.pos[k] = Vector3.Lerp(c.pos[k], target, 1f - Mathf.Exp(-dt * rate));
        }

        void UpdateOranges(float dt)
        {
            for (int i = 0; i < oranges.Count; i++)
            {
                var o = oranges[i];
                if (!o.alive) continue;
                // the lateness wanders: sometimes a little late, sometimes very late (F02)
                if (UnityEngine.Random.value < dt * 0.5f) o.lagGoal = UnityEngine.Random.Range(0.08f, 0.7f);
                o.lag = Mathf.MoveTowards(o.lag, o.lagGoal, dt * 0.3f);
                Vector3 goal;
                switch (o.mode)
                {
                    case OrangeMode.Trail: goal = QueueTail + Noise3(i * 13 + 1, 0.4f) * 0.5f; break;
                    case OrangeMode.Orbit:
                        o.orbitAngle += o.orbitSpeed * dt * (0.7f + 0.6f * Mathf.PerlinNoise(o.seed, t * 0.3f));
                        goal = lulu.position + Quaternion.Euler(0, o.orbitAngle, 0) * new Vector3(0, 0, o.orbitRadius) + Vector3.up * (o.orbitHeight + Mathf.Sin(t * 1.3f + o.seed) * 0.2f);
                        break;
                    case OrangeMode.Guide: goal = o.target + Noise3(i * 5 + 3, 0.8f) * 0.25f; break;
                    case OrangeMode.Perch: goal = o.target + Noise3(i * 3 + 2, 2f) * 0.02f; break;
                    case OrangeMode.Hand: goal = o.target + Noise3(i * 3 + 2, 3f) * 0.06f; break;
                    case OrangeMode.FlyTo: goal = o.target; break;
                    default: goal = o.pos + Noise3(i * 17, 0.3f) * 2f; break;
                }
                // irregular path: steering with noise
                Vector3 d = goal - o.pos;
                float sp = o.mode == OrangeMode.FlyTo ? o.speed : Mathf.Min(o.speed, d.magnitude * 3f);
                Vector3 want = d.sqrMagnitude > 1e-6f ? d.normalized * sp : Vector3.zero;
                if (o.mode != OrangeMode.Perch && o.mode != OrangeMode.FlyTo) want += Noise3(i * 11, 1.7f) * 0.8f;
                o.vel = Vector3.Lerp(o.vel, want, 1f - Mathf.Exp(-dt * (o.mode == OrangeMode.Perch ? 10f : 3.5f)));
                o.pos += o.vel * dt;
                if (o.mode == OrangeMode.FlyTo && d.magnitude < sp * dt) o.pos = goal;
                o.talk = Mathf.MoveTowards(o.talk, 0f, dt);
            }
            // two oranges that come close talk to each other: one long, one short (0.5, D05)
            if (oranges.Count <= 64)
            {
                float near = Tuning.I.orangeTalkDistance; near *= near;
                for (int i = 0; i < oranges.Count; i++)
                {
                    var a = oranges[i];
                    if (!a.alive || a.mode == OrangeMode.FlyTo || a.syncBlink || a.talk > 1f) continue;
                    for (int j = i + 1; j < oranges.Count; j++)
                    {
                        var b = oranges[j];
                        if (!b.alive || b.mode == OrangeMode.FlyTo || b.syncBlink || b.talk > 1f) continue;
                        if ((a.pos - b.pos).sqrMagnitude > near) continue;
                        if (a.talk <= 0f && b.talk <= 0f) { a.talkLong = true; b.talkLong = false; }
                        a.talk = Mathf.Max(a.talk, 0.6f); b.talk = Mathf.Max(b.talk, 0.6f);
                    }
                }
            }
        }

        /// <summary>The long-short exchange: the long one speaks first, the short one answers.</summary>
        float TalkBlink(bool isLong)
        {
            float ph = Mathf.Repeat(t, 1.2f);
            return isLong ? (ph < 0.6f ? 1f : 0.2f) : (ph > 0.75f && ph < 0.95f ? 1f : 0.2f);
        }

        void UpdateCloud(float dt)
        {
            EnsureCloud();
            for (int i = 0; i < cloudCount; i++)
            {
                ref var p = ref cloud[i];
                Vector3 goal = cloudTarget != null ? cloudTarget(i, t) : (lulu.position + Vector3.up);
                Vector3 n = new Vector3(Mathf.PerlinNoise(p.seed, t * 0.7f) - 0.5f, Mathf.PerlinNoise(p.seed + 3f, t * 0.7f) - 0.5f, Mathf.PerlinNoise(p.seed + 7f, t * 0.7f) - 0.5f);
                Vector3 want = (goal - p.pos) * cloudFollow + n * cloudJitter * 4f;
                p.vel = Vector3.Lerp(p.vel, want, 1f - Mathf.Exp(-dt * 3f));
                p.pos += p.vel * dt;
                p.bright = Mathf.MoveTowards(p.bright, 1f, dt * 0.8f);
            }
        }

        Vector3 Noise3(int i, float speed = 1f)
        {
            float s = i * 1.618f;
            return new Vector3(Mathf.PerlinNoise(s, t * speed) - 0.5f, Mathf.PerlinNoise(s + 11.1f, t * speed) - 0.5f, Mathf.PerlinNoise(s + 23.7f, t * speed) - 0.5f) * 2f;
        }

        // ---------------------------------------------------------------- render

        float Blink(float time) => 0.55f + 0.45f * (0.5f + 0.5f * Mathf.Cos(time * blinkHz * Mathf.PI * 2f));

        void LateUpdate()
        {
            SoundLightFx.Poll();
            bool legacy = SoundLightFx.Legacy || glowE == null;
            UseMaterial(rE, legacy ? legacyE : glowE);
            UseMaterial(rC, legacy ? legacyC : glowC);
            if (legacy) DrawLegacy();
            else DrawGlow(SoundLightFx.Fx.flies);
        }

        /// <summary>Swaps a renderer's material, carrying over what chapters set on it (_Soft, the river's memory).</summary>
        static void UseMaterial(ParticleSystemRenderer r, Material m)
        {
            if (r == null || m == null) return;
            var cur = r.sharedMaterial;
            if (cur == m) return;
            if (cur != null && cur.HasProperty("_Soft") && m.HasProperty("_Soft")) m.SetFloat("_Soft", cur.GetFloat("_Soft"));
            r.sharedMaterial = m;
        }

        /// <summary>As before 2026-12-01 (SoundLightFx.Legacy): a soft dot each, the white queue blinking as one, the orange late.</summary>
        void DrawLegacy()
        {
            int n = 0;
            float canopy = Game.I != null && Game.I.timeOfDay != null ? Game.I.timeOfDay.underCanopy : 0f;
            float bw = Blink(t) * whiteBrightness * Mathf.Lerp(1f, canopyWhiteBrightness, canopy);
            float whiteSizeKept = whiteSize;
            whiteSize *= Mathf.Lerp(1f, canopyWhiteSize, canopy);         // (restored at the end of this method)
            var caughtColumn = caughtCol >= 0 && caughtCol < columns.Count ? columns[caughtCol] : null;
            foreach (var c in columns)
            {
                if (c.absorbed) continue;
                for (int k = 0; k < c.Count && n < MaxEntities - 2; k++)
                {
                    if (c.river)
                    {
                        Put(bufE, ref n, c.pos[k], whiteSize * 2.2f, new Color(1f, 0.55f, 0.2f) * 0.6f * c.fade * bw);
                        Put(bufE, ref n, c.pos[k], whiteSize * 0.9f, Color.white * c.fade * bw);
                    }
                    else if (c == caughtColumn && k == caughtIdx)
                    {
                        // the one he has caught: its light is drawn out towards where it is being pulled (K02)
                        Vector3 pull = (c.absorbTarget - c.pos[k]).normalized;
                        for (int s = 0; s < 6 && n < MaxEntities - 2; s++)
                            Put(bufE, ref n, c.pos[k] + pull * (s * 0.035f * (1f + 0.5f * Mathf.Sin(t * 25f))), whiteSize * (1.4f - s * 0.18f), c.color * (1f - s * 0.15f));
                    }
                    else if (c.talk > 0f && k == c.Count - 1) Put(bufE, ref n, c.pos[k], whiteSize * 1.3f, c.color * TalkBlink(false) * whiteBrightness * c.fade);
                    else Put(bufE, ref n, c.pos[k], whiteSize, c.color * bw * c.fade);
                }
                c.talk = Mathf.MoveTowards(c.talk, 0f, Time.deltaTime);
            }
            // orange: own late rhythm; neighbours talk in long-short
            for (int i = 0; i < oranges.Count && n < MaxEntities; i++)
            {
                var o = oranges[i];
                if (!o.alive || o.brightness <= 0.001f) continue;
                float b = o.syncBlink ? Blink(t) : Blink(t - o.lag);
                if (o.talk > 0f) b = TalkBlink(o.talkLong);
                if (o.steady) b = 0.88f + 0.12f * Mathf.Sin(t * 0.7f + o.seed);
                float sz = orangeSize * o.size * (o.isFirst ? 1.1f : 1f);
                if (o.halo > 0f && n < MaxEntities - 1) Put(bufE, ref n, o.pos, sz * o.halo, o.color * (b * o.brightness * orangeBrightness * o.haloK));
                Put(bufE, ref n, o.pos, sz, o.color * b * o.brightness * orangeBrightness);
            }
            psEntities.SetParticles(bufE, n);

            // under the lotus (TimeOfDay.underCanopy, the river only) the cloud of small lights is quieter: dimmer, smaller,
            // warmer, so it does not speckle the painted leaves (stage 3a). The orange fireflies are not touched.
            float cb = Mathf.Lerp(1f, canopyCloudBrightness, canopy), cs = Mathf.Lerp(1f, canopyCloudSize, canopy);
            Color cc = Color.Lerp(cloudColor, canopyCloudColor, canopy);
            int m = 0;
            for (int i = 0; i < cloudCount && m < MaxCloud; i++)
            {
                float b = Blink(t - (cloud[i].seed % 0.6f)) * cloud[i].bright * cloudBrightness * cb;
                Put(bufC, ref m, cloud[i].pos, cloudSize * cs * (0.7f + (cloud[i].seed % 0.6f)), cc * b);
            }
            psCloud.SetParticles(bufC, m);
            whiteSize = whiteSizeKept;
        }

        // ---------------------------------------------------------------- render (2026-12-01: each its own light)

        static float Hash(float x) { float s = Mathf.Sin(x * 12.9898f + 0.731f) * 43758.5453f; return s - Mathf.Floor(s); }

        /// <summary>
        /// One firefly's own blink, like a real one: lights up, stays a moment, dims slowly; its period between f.period.x and
        /// .y, wandering a little, each blink's top a little different; between blinks at `floor`, never out. 0..1.
        /// </summary>
        float OwnBlink(float seed, SoundLightFx.Flies f, float floor)
        {
            float h1 = Hash(seed), h2 = Hash(seed + 1.7f), h3 = Hash(seed + 3.1f);
            float period = Mathf.Lerp(Mathf.Max(0.3f, f.period.x), Mathf.Max(0.3f, f.period.y), h1);
            float ph = t / period + h2 + f.wobble * Mathf.Sin(t * 0.21f + h3 * 6.2832f);
            float cyc = Mathf.Floor(ph), u = ph - cyc;
            float rise = Mathf.Clamp(f.rise, 0.02f, 0.9f), hold = Mathf.Clamp(f.hold, 0f, 0.95f - rise);
            float env;
            if (u < rise) env = Mathf.SmoothStep(0f, 1f, u / rise);
            else if (u < rise + hold) env = 1f;
            else env = Mathf.Pow(1f - (u - rise - hold) / Mathf.Max(1e-3f, 1f - rise - hold), Mathf.Max(0.5f, f.fallPower));
            float peak = Mathf.Lerp(1f - Mathf.Clamp01(f.peakVary), 1f, Hash(cyc * 7.31f + seed * 0.37f));
            return floor + (1f - floor) * env * peak;
        }

        /// <summary>The slow bright band going down a queue from its head (k = 0, nearest Lulu) to its tail.</summary>
        float QueueWave(int k, SoundLightFx.Flies f)
        {
            if (f.waveDepth <= 0f) return 1f;
            float ph = t / Mathf.Max(0.5f, f.wavePeriod) - k / Mathf.Max(1f, f.waveLength);
            float band = Mathf.Pow(0.5f + 0.5f * Mathf.Cos(ph * Mathf.PI * 2f), Mathf.Max(0.5f, f.waveSharp));
            return 1f - Mathf.Clamp01(f.waveDepth) * (1f - band);
        }

        /// <summary>A slow drift round where it is, drawn only (the simulation is not touched).</summary>
        Vector3 Drift(float seed, float amount)
        {
            if (amount <= 0f) return Vector3.zero;
            float s = seed * 1.3f;
            return new Vector3(Mathf.Sin(t * 0.37f + s) + 0.5f * Mathf.Sin(t * 0.83f + s * 2.1f),
                               0.7f * Mathf.Sin(t * 0.29f + s * 1.7f) + 0.35f * Mathf.Sin(t * 0.71f + s * 0.6f),
                               Mathf.Sin(t * 0.41f + s * 0.7f) + 0.5f * Mathf.Sin(t * 0.67f + s * 2.9f)) * (amount / 1.5f);
        }

        /// <summary>The long-short exchange (TalkBlink), the same timing, its edges soft (f.talkSoft s) instead of a switch.</summary>
        float TalkBlinkSoft(bool isLong, float soft)
        {
            float ph = Mathf.Repeat(t, 1.2f);
            float a = isLong ? 0f : 0.75f, b = isLong ? 0.6f : 0.95f;
            float s = Mathf.Max(0.005f, soft);
            float box = 0f;
            for (int w = -1; w <= 1; w++)
            {
                float p = ph + w * 1.2f;
                box = Mathf.Max(box, Mathf.SmoothStep(0f, 1f, (p - a + s) / (2f * s)) * (1f - Mathf.SmoothStep(0f, 1f, (p - b + s) / (2f * s))));
            }
            return 0.2f + 0.8f * box;
        }

        void DrawGlow(SoundLightFx.Flies f)
        {
            var prof = new Vector4(f.core, f.haloPower, f.haloGain, f.coreWhite);
            glowE.SetFloat("_Intensity", f.intensity); glowE.SetVector("_Profile", prof);
            glowC.SetFloat("_Intensity", f.intensity); glowC.SetVector("_Profile", prof);
            int n = 0;
            float canopy = Game.I != null && Game.I.timeOfDay != null ? Game.I.timeOfDay.underCanopy : 0f;
            float sync = Blink(t);
            float unison = Mathf.Clamp01(f.unison);
            float qs = Mathf.Max(1f, f.quadScale);
            float wb = whiteBrightness * Mathf.Lerp(1f, canopyWhiteBrightness, canopy);
            float ws = whiteSize * Mathf.Lerp(1f, canopyWhiteSize, canopy);
            float floorW = Mathf.Clamp01(f.floor);
            var caughtColumn = caughtCol >= 0 && caughtCol < columns.Count ? columns[caughtCol] : null;
            int ci = 0;
            foreach (var c in columns)
            {
                if (c.absorbed) { ci++; continue; }
                for (int k = 0; k < c.Count && n < MaxEntities - 2; k++)
                {
                    float seed = ci * 97.13f + k * 13.71f + 5f;
                    float own = OwnBlink(seed, f, floorW);
                    float b = Mathf.Lerp(own, sync, unison) * QueueWave(k, f);
                    float sz = 1f + f.sizeBreath * (Mathf.InverseLerp(floorW, 1f, own) * 2f - 1f);
                    Vector3 p = c.pos[k] + Drift(seed, f.drift);
                    if (c.river)
                    {
                        PutGlow(bufE, ref n, p, ws * 2.2f, new Color(1f, 0.55f, 0.2f) * 0.6f * c.fade * b * wb, 0f);
                        PutGlow(bufE, ref n, p, ws * 0.9f * qs * sz, Color.white * c.fade * b * wb, 1f);
                    }
                    else if (c == caughtColumn && k == caughtIdx)
                    {
                        // the one he has caught: its light drawn out towards where it is being pulled (K02), as before
                        Vector3 pull = (c.absorbTarget - c.pos[k]).normalized;
                        for (int s = 0; s < 6 && n < MaxEntities - 2; s++)
                            PutGlow(bufE, ref n, c.pos[k] + pull * (s * 0.035f * (1f + 0.5f * Mathf.Sin(t * 25f))), ws * (1.4f - s * 0.18f) * qs, c.color * (1f - s * 0.15f), 1f);
                    }
                    else if (c.talk > 0f && k == c.Count - 1) PutGlow(bufE, ref n, p, ws * 1.3f * qs, c.color * TalkBlinkSoft(false, f.talkSoft) * whiteBrightness * c.fade, 1f);
                    else PutGlow(bufE, ref n, p, ws * qs * sz, c.color * b * wb * c.fade, 1f);
                }
                c.talk = Mathf.MoveTowards(c.talk, 0f, Time.deltaTime);
                ci++;
            }
            // orange: their own late rhythm, the most visible; neighbours talk in long-short
            float floorO = Mathf.Clamp01(f.orangeFloor);
            for (int i = 0; i < oranges.Count && n < MaxEntities; i++)
            {
                var o = oranges[i];
                if (!o.alive || o.brightness <= 0.001f) continue;
                float own = OwnBlink(o.seed * 3.7f + 11f, f, floorO);
                float late = o.syncBlink ? sync : Blink(t - o.lag);
                float b = Mathf.Lerp(own, late, unison);
                if (o.talk > 0f) b = TalkBlinkSoft(o.talkLong, f.talkSoft);
                if (o.steady) b = 0.88f + 0.12f * Mathf.Sin(t * 0.7f + o.seed);
                float szb = o.steady || o.talk > 0f ? 1f : 1f + f.sizeBreath * (Mathf.InverseLerp(floorO, 1f, own) * 2f - 1f);
                float sz = orangeSize * o.size * (o.isFirst ? 1.1f : 1f);
                Vector3 p = o.pos + (o.mode == OrangeMode.Perch || o.mode == OrangeMode.Hand || o.mode == OrangeMode.FlyTo ? Vector3.zero : Drift(o.seed * 2.3f, f.drift * 0.5f));
                if (o.halo > 0f && n < MaxEntities - 1) PutGlow(bufE, ref n, p, sz * o.halo, o.color * (b * o.brightness * orangeBrightness * o.haloK), 0f);
                PutGlow(bufE, ref n, p, sz * qs * szb, o.color * b * o.brightness * orangeBrightness, 1f);
            }
            psEntities.SetParticles(bufE, n);

            // the cloud: each its own blink too (quieter under the lotus, as before)
            float cb = Mathf.Lerp(1f, canopyCloudBrightness, canopy), cs = Mathf.Lerp(1f, canopyCloudSize, canopy);
            Color cc = Color.Lerp(cloudColor, canopyCloudColor, canopy);
            float cq = Mathf.Max(1f, f.cloudQuadScale);
            float floorC = Mathf.Clamp01(f.cloudFloor);
            int mm = 0;
            for (int i = 0; i < cloudCount && mm < MaxCloud; i++)
            {
                float sd = cloud[i].seed;
                float own = OwnBlink(sd, f, floorC);
                float b = Mathf.Lerp(own, Blink(t - (sd % 0.6f)), unison) * cloud[i].bright * cloudBrightness * cb;
                PutGlow(bufC, ref mm, cloud[i].pos, cloudSize * cs * cq * (0.7f + (sd % 0.6f)), cc * b, 1f);
            }
            psCloud.SetParticles(bufC, mm);
        }

        /// <summary>As Put, with the alpha carrying how much core it has (Lulu/FireflyGlow: 1 core and halo, 0 halo only).</summary>
        static void PutGlow(ParticleSystem.Particle[] buf, ref int n, Vector3 p, float size, Color c, float core)
        {
            if (n >= buf.Length) return;
            buf[n].position = p;
            buf[n].startSize = size;
            buf[n].startColor = (Color32)new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), Mathf.Clamp01(core));
            buf[n].remainingLifetime = 1000f;
            buf[n].startLifetime = 1000f;
            n++;
        }

        static void Put(ParticleSystem.Particle[] buf, ref int n, Vector3 p, float size, Color c)
        {
            if (n >= buf.Length) return;
            c.a = 1f;
            buf[n].position = p;
            buf[n].startSize = size;
            buf[n].startColor = (Color32)new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1f);
            buf[n].remainingLifetime = 1000f;
            buf[n].startLifetime = 1000f;
            n++;
        }

        /// <summary>Makes neighbouring oranges talk (called by chapters that want it, e.g. the library).</summary>
        public void Talk(OrangeFly a, float seconds) { if (a != null) a.talk = seconds; }

        /// <summary>Total shown, for the performance budget readout.</summary>
        public int EntityCount
        {
            get { int n = 0; foreach (var c in columns) if (!c.absorbed) n += c.Count; return n + oranges.Count; }
        }
    }
}
