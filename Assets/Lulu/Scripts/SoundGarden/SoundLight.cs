using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Roma 2026-12-01: "每个声音光波做的更沉浸……变成动态的效果") The light of a sound waiting to be collected, replacing the
    /// flat white spheres (SoundSource's glow, SoundGarden's beacon and, with SoundLightFx.overTestOrbs, Eva's test orb):
    ///   - a body of light (Lulu/SoundLight: a soft core and a halo integrated through a sphere, slow flowing masses in it),
    ///   - that breathes (an accumulated phase, never reset), flickers a little (three slow waves and a noise, never out),
    ///   - sends waves out through itself and over the ground (Lulu/SoundLightGround) at the top of each breath and on each
    ///     beat of the sound's call (SoundGarden calls Pulse), and one last wave when it is collected,
    ///   - and lights what is near with a point light (no shadows, only near the camera).
    /// Its inputs (near, beacon, orb: 0..1) are set every frame by SoundSource and SoundGarden; it fades in and out on its own.
    /// With SoundLightFx.Legacy nothing of it is drawn (and the old spheres are). Numbers: Tuning.soundLight (SoundLightFx).
    /// </summary>
    public class SoundLight : MonoBehaviour
    {
        public enum Kind { Source, Orb }

        public SoundSource source;
        public Kind kind;
        /// <summary>Inputs, 0..1: the near glow (SoundSource), the far beacon and the test orb (SoundGarden).</summary>
        [System.NonSerialized] public float near, beacon, orb;
        /// <summary>The garden element whose beat the breath follows (null: breathSeconds).</summary>
        [System.NonSerialized] public GardenElement element;

        /// <summary>How much of it shows now (0..1, after its fades).</summary>
        public float Shown { get; private set; }
        /// <summary>Where its centre is now (world).</summary>
        public Vector3 Centre { get; private set; }

        Transform vol, ground;
        Renderer volR, groundR;
        Material volMat, groundMat;
        Light pt;
        float seed, breathPh, flowT, flickT;
        float nearW = 1f;
        readonly float[] pAge = { -1f, -1f, -1f, -1f };
        readonly float[] pAmp = new float[4];
        int pNext;
        bool wasCollected;

        static Shader volShader, groundShader;
        static bool triedShaders;

        static bool LoadShaders()
        {
            if (!triedShaders)
            {
                triedShaders = true;
                volShader = Resources.Load<Shader>("Shaders/LuluSoundLight");
                groundShader = Resources.Load<Shader>("Shaders/LuluSoundLightGround");
                if (volShader == null) Debug.LogWarning("[Lulu] sound light: Resources/Shaders/LuluSoundLight.shader missing; the old spheres stay");
                if (groundShader == null) Debug.LogWarning("[Lulu] sound light: Resources/Shaders/LuluSoundLightGround.shader missing; no light on the ground");
            }
            return volShader != null;
        }

        /// <summary>The new light can be drawn now (not legacy, shader found).</summary>
        public static bool Active => !SoundLightFx.Legacy && LoadShaders();

        /// <summary>Makes one, under the sound (it goes with it). Null when the shader is missing.</summary>
        public static SoundLight Create(SoundSource s, Kind k)
        {
            if (s == null || !LoadShaders()) return null;
            var go = new GameObject(k == Kind.Orb ? "SoundLightOrb" : "SoundLight");
            go.layer = RiverReflection.FxLayer;      // not in the river's reflection, like the fireflies
            go.transform.SetParent(s.transform, false);
            var l = go.AddComponent<SoundLight>();
            l.source = s; l.kind = k;
            l.element = RhythmBook.For(s);
            l.Build();
            return l;
        }

        void Build()
        {
            // a seed from the sound's place (no UnityEngine.Random: the legacy picture must not change)
            Vector3 p = source != null ? source.transform.position : transform.position;
            seed = Mathf.Repeat(p.x * 0.731f + p.z * 1.379f + p.y * 0.17f + (kind == Kind.Orb ? 3.3f : 0f), 100f);
            breathPh = Hash(seed);
            flowT = seed * 3.1f;

            var v = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            v.name = "Volume";
            Destroy(v.GetComponent<Collider>());
            v.layer = gameObject.layer;
            v.transform.SetParent(transform, false);
            volR = v.GetComponent<Renderer>();
            volR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            volR.receiveShadows = false;
            volMat = new Material(volShader) { name = "SoundLight" };
            volR.sharedMaterial = volMat;
            vol = v.transform;
            v.SetActive(false);

            if (groundShader != null)
            {
                var g = GameObject.CreatePrimitive(PrimitiveType.Cube);
                g.name = "Ground";
                Destroy(g.GetComponent<Collider>());
                g.layer = gameObject.layer;
                g.transform.SetParent(transform, false);
                groundR = g.GetComponent<Renderer>();
                groundR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                groundR.receiveShadows = false;
                groundMat = new Material(groundShader) { name = "SoundLightGround" };
                groundR.sharedMaterial = groundMat;
                ground = g.transform;
                g.SetActive(false);
            }

            var lg = new GameObject("Light");
            lg.transform.SetParent(transform, false);
            pt = lg.AddComponent<Light>();
            pt.type = LightType.Point;
            pt.shadows = LightShadows.None;
            pt.renderMode = LightRenderMode.Auto;
            pt.enabled = false;
        }

        SoundLightFx.Look Cur => kind == Kind.Orb ? SoundLightFx.Fx.orb : SoundLightFx.Fx.glow;

        /// <summary>A wave going out (on a beat of its call, or a breath). Strength in the look's units (1 = a call's beat).</summary>
        public void Pulse(float amp)
        {
            if (amp <= 0f || vol == null) return;
            // the oldest slot (or a free one)
            int best = pNext;
            for (int i = 0; i < 4; i++) if (pAge[i] < 0f) { best = i; break; }
            pAge[best] = 0f; pAmp[best] = amp;
            pNext = (best + 1) % 4;
        }

        static float Hash(float x) { float s = Mathf.Sin(x * 12.9898f + 1.234f) * 43758.5453f; return s - Mathf.Floor(s); }

        /// <summary>0..1, top at `inhale` of the cycle: in faster, out slower, both round.</summary>
        static float Breath(float u, float inhale)
        {
            inhale = Mathf.Clamp(inhale, 0.05f, 0.95f);
            return u < inhale ? 0.5f - 0.5f * Mathf.Cos(Mathf.PI * u / inhale)
                              : 0.5f + 0.5f * Mathf.Cos(Mathf.PI * (u - inhale) / (1f - inhale));
        }

        void Update()
        {
            SoundLightFx.Poll();
            if (vol == null) return;
            var L = Cur;
            float dt = Time.deltaTime;
            bool legacy = SoundLightFx.Legacy;

            // target and fades
            float target;
            if (kind == Kind.Orb) target = orb;
            else
            {
                target = Mathf.Max(near, beacon);
                float w = near + beacon > 1e-4f ? near / (near + beacon) : nearW;
                nearW = Mathf.MoveTowards(nearW, w, dt * 2f);
            }
            if (legacy) target = 0f;
            if (source != null && source.collected && !wasCollected) { wasCollected = true; Pulse(L.collectPulse); }
            if (source != null && !source.collected) wasCollected = false;
            float tau = target > Shown ? L.fadeIn : L.fadeOut;
            Shown += (target - Shown) * (1f - Mathf.Exp(-dt / Mathf.Max(0.02f, tau)));
            if (target <= 0f && Shown < 0.002f) Shown = 0f;

            // the waves age
            float beatEnv = 0f;
            for (int i = 0; i < 4; i++)
            {
                if (pAge[i] < 0f) continue;
                pAge[i] += dt;
                if (pAge[i] > Mathf.Max(L.waveLife, L.groundWaveLife) * 4f + 1f) { pAge[i] = -1f; pAmp[i] = 0f; continue; }
                float a = pAge[i];
                float env = a < L.beatAttack ? Mathf.SmoothStep(0f, 1f, a / Mathf.Max(1e-3f, L.beatAttack))
                                             : Mathf.Exp(-(a - L.beatAttack) / Mathf.Max(0.02f, L.beatDecay));
                beatEnv = Mathf.Max(beatEnv, env * pAmp[i]);
            }

            bool show = Shown > 0.002f;
            if (!show)
            {
                if (vol.gameObject.activeSelf) vol.gameObject.SetActive(false);
                if (ground != null && ground.gameObject.activeSelf) ground.gameObject.SetActive(false);
                if (pt.enabled) pt.enabled = false;
                return;
            }

            // breath: an accumulated phase; a soft wave at its top
            float period = element != null ? (float)element.BeatLen * Mathf.Max(0.25f, L.breathBeats) : Mathf.Max(0.5f, L.breathSeconds);
            float before = breathPh;
            breathPh += dt / period;
            float inh = Mathf.Clamp(L.inhale, 0.05f, 0.95f);
            if (Mathf.Floor(before - inh) != Mathf.Floor(breathPh - inh)) Pulse(L.breathPulse);
            float breath = Breath(breathPh - Mathf.Floor(breathPh), inh);
            if (breathPh > 1000f) breathPh -= 1000f;

            flickT += dt;
            float f = L.flickerHz * Mathf.PI * 2f;
            float fl = 0.5f * Mathf.Sin(flickT * f + seed) + 0.3f * Mathf.Sin(flickT * f * 1.65f + seed * 2.1f)
                     + 0.2f * (Mathf.PerlinNoise(flickT * L.flickerHz * 0.55f, seed) * 2f - 1f);
            float flicker = Mathf.Max(0.3f, 1f + L.flicker * fl);
            float bright = Mathf.Lerp(1f - Mathf.Clamp01(L.breathDepth), 1f, breath) * flicker * (1f + L.beatGlow * beatEnv);

            flowT += dt * L.flowSpeed;
            if (flowT > 1000f) flowT -= 1000f;

            // where and how big
            Vector3 foot = source != null ? source.transform.position : transform.position;
            float h = kind == Kind.Orb && SoundGarden.I != null ? SoundGarden.I.orbHeight : L.height;
            Vector3 c = foot + Vector3.up * h;
            Centre = c;
            float R = kind == Kind.Orb ? L.radius : Mathf.Lerp(L.beaconRadius, L.radius, nearW);
            R *= 1f + L.sizeBreath * (breath - 0.5f) * 2f;
            var cam = Game.I != null && Game.I.cam != null ? Game.I.cam.Cam : Camera.main;
            float camDist = cam != null ? Vector3.Distance(cam.transform.position, c) : 0f;
            if (L.minAngleDeg > 0f) R = Mathf.Max(R, camDist * Mathf.Tan(L.minAngleDeg * 0.5f * Mathf.Deg2Rad));

            if (!vol.gameObject.activeSelf) vol.gameObject.SetActive(true);
            SetWorld(vol, c, Vector3.one * (2.1f * R));
            float level = Shown;
            Vector4 pr = new Vector4(-1, -1, -1, -1), pa = Vector4.zero;
            for (int i = 0; i < 4; i++)
            {
                if (pAge[i] < 0f) continue;
                pr[i] = pAge[i] * L.waveSpeed / Mathf.Max(1e-3f, R);
                pa[i] = pAmp[i] * Mathf.Exp(-pAge[i] / Mathf.Max(0.05f, L.waveLife));
            }
            volMat.SetColor("_CoreColor", L.coreColor);
            volMat.SetColor("_Color", L.color);
            volMat.SetColor("_FlowColor", L.flowColor);
            volMat.SetVector("_Center", new Vector4(c.x, c.y, c.z, R));
            volMat.SetVector("_Shape", new Vector4(L.core, L.haloPower, L.coreGain, L.haloGain));
            volMat.SetVector("_Level", new Vector4(level, bright, L.intensity, L.nearFade));
            volMat.SetVector("_Flow", new Vector4(L.flowScale, L.flowStrength, flowT, L.flowTint));
            volMat.SetVector("_Shell", new Vector4(L.waveGain, L.waveWidth, L.rimGain, L.rimRadius));
            volMat.SetVector("_PulseR", pr);
            volMat.SetVector("_PulseA", pa);

            // on the ground
            bool gOn = ground != null && L.ground > 0.5f && camDist < L.groundMaxDist;
            if (ground != null && ground.gameObject.activeSelf != gOn) ground.gameObject.SetActive(gOn);
            if (gOn)
            {
                float gr = Mathf.Max(0.5f, L.groundRadius);
                float band = Mathf.Max(0.2f, L.groundBand);
                SetWorld(ground, foot, new Vector3(2f * gr, 8f * band, 2f * gr));
                Vector4 gpr = new Vector4(-1, -1, -1, -1), gpa = Vector4.zero;
                for (int i = 0; i < 4; i++)
                {
                    if (pAge[i] < 0f) continue;
                    gpr[i] = pAge[i] * L.groundWaveSpeed;
                    gpa[i] = pAmp[i] * Mathf.Exp(-pAge[i] / Mathf.Max(0.05f, L.groundWaveLife));
                }
                groundMat.SetColor("_Color", L.lightColor);
                groundMat.SetVector("_Center", new Vector4(foot.x, foot.y, foot.z, gr));
                groundMat.SetVector("_Pool", new Vector4(L.poolRadius * (1f + L.sizeBreath * (breath - 0.5f) * 2f), L.poolGain, L.poolAdd, band));
                groundMat.SetVector("_Ring", new Vector4(L.groundWaveWidth, L.groundWaveGain, L.groundWaveAdd, 0f));
                groundMat.SetVector("_Level", new Vector4(level, bright, 1f, 0f));
                groundMat.SetVector("_PulseR", gpr);
                groundMat.SetVector("_PulseA", gpa);
            }

            // a real light on what is near
            bool lOn = L.pointLight > 0.5f && camDist < L.lightMaxDist && level > 0.01f;
            if (pt.enabled != lOn) pt.enabled = lOn;
            if (lOn)
            {
                pt.transform.position = c;
                pt.range = L.lightRange;
                pt.color = L.lightColor;
                pt.intensity = L.lightIntensity * level * bright;
            }
        }

        /// <summary>Places a child at a world position and world size whatever the sound's own scale.</summary>
        static void SetWorld(Transform t, Vector3 pos, Vector3 size)
        {
            t.position = pos;
            t.rotation = Quaternion.identity;
            Vector3 ps = t.parent != null ? t.parent.lossyScale : Vector3.one;
            t.localScale = new Vector3(size.x / Safe(ps.x), size.y / Safe(ps.y), size.z / Safe(ps.z));
        }

        static float Safe(float v) => Mathf.Abs(v) < 1e-4f ? 1e-4f : v;

        void OnDestroy()
        {
            if (volMat != null) Destroy(volMat);
            if (groundMat != null) Destroy(groundMat);
        }
    }
}
