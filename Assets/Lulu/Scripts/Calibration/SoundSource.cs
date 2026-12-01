using System;
using UnityEngine;

namespace Lulu
{
    public enum CalSpecial { Normal, Impossible, Join, Wind, Summit }

    /// <summary>
    /// A sound in the world that Lulu can hold and calibrate (0.4). Glows faintly within ~3 m.
    /// Difficulty numbers come from the 0.4 table and are marked "to test".
    /// </summary>
    public class SoundSource : MonoBehaviour
    {
        [Header("Identity")]
        public string displayName = "Hum";
        public SoundKind kind = SoundKind.Hum;
        public Color fireflyColor = new Color(0.82f, 0.9f, 1f);
        public bool optional;
        [Tooltip("Sound Garden element (RhythmBook id, e.g. s2_frog): its rhythm, name, music layer and real recordings. Empty = an older sound.")]
        public string gardenId = "";

        [Header("Behaviour")]
        public CalSpecial special = CalSpecial.Normal;
        public bool moving;
        public bool overlap;
        [Tooltip("Within this distance it glows and can be held.")]
        public float radius = 3f;
        [Tooltip("Moving sounds: holding must start within this distance...")]
        public float startRadius = 2f;
        [Tooltip("...and fails when Lulu falls more than this far behind (0.4: about 3 m).")]
        public float slipRadius = 3f;
        public bool available = true;
        public bool collected;
        [Tooltip("Paused (e.g. the librarian robot stops to shelve a book): the calibration clock stops too.")]
        public bool paused;
        public bool joinToRiver;

        [Header("Difficulty (0.4 table, to test)")]
        public float holdSeconds = 1.5f;
        [Range(0, 1)] public float roughness = 0.3f;
        [Tooltip("The sound's own rhythm, pulses per second.")]
        public float pulseRate = 1.3f;
        [Range(0.2f, 1f)] public float waveLength = 0.5f;
        public float toneHz = 196f;

        [Header("Runtime")]
        public int failCount;
        public float glow;

        public event Action<SoundSource> Calibrated, Failed;

        AudioSource raw;
        Transform glowBall;
        Material glowMat;
        public float rawVolume = 0.6f;

        void Start()
        {
            if (kind != SoundKind.None && kind != SoundKind.Wind)
                raw = LuluAudio.Loop(Synth.Raw(kind), transform, rawVolume, Bus.World, true, 1.5f, moving ? 30f : 18f);
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "Glow";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(transform, false);
            go.transform.localScale = Vector3.one * 0.18f;
            glowMat = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow };
            go.GetComponent<Renderer>().sharedMaterial = glowMat;
            glowBall = go.transform;
            glowRenderer = go.GetComponent<Renderer>();
            // (Roma 2026-12-01) the new light (SoundLight); the sphere above stays for SoundLightFx.Legacy
            soundLight = SoundLight.Create(this, SoundLight.Kind.Source);
            SetGlow(0f);
        }

        Renderer glowRenderer;
        /// <summary>(2026-12-01) This sound's light (near glow and far beacon), or null when its shader is missing.</summary>
        [NonSerialized] public SoundLight soundLight;
        /// <summary>(2026-12-01) Eva's test orb drawn as the new light (SoundGarden makes it), or null.</summary>
        [NonSerialized] public SoundLight orbLight;

        void OnEnable() { CalibrationManager.Register(this); }
        void OnDisable() { CalibrationManager.Unregister(this); }

        public void SetGlow(float g)
        {
            glow = g;
            if (glowMat == null) return;
            float pulse = 0.75f + 0.25f * Mathf.Sin(Time.time * pulseRate * Mathf.PI * 2f);
            // (Eva 2026-11-30) every sound waiting to be collected glows the same white (its colour stays its firefly's)
            glowMat.color = new Color(1f, 1f, 1f, Mathf.Clamp01(g * pulse));
            glowBall.localScale = Vector3.one * (0.12f + 0.25f * g);
            // (2026-12-01) the new light instead of the flat sphere; the sphere as before with SoundLightFx.Legacy
            bool fresh = soundLight != null && SoundLight.Active;
            if (glowRenderer != null && glowRenderer.enabled == fresh) glowRenderer.enabled = !fresh;
            if (soundLight != null) soundLight.near = fresh ? g : 0f;
        }

        void Update()
        {
            if (glowMat == null) return;
            SetGlow(Mathf.MoveTowards(glow, targetGlow, Time.deltaTime * 2f));
        }

        float targetGlow;
        public void Highlight(bool on) { targetGlow = on && available && !collected ? 1f : 0f; }

        /// <summary>The raw recording; quieter once held, gone once calibrated.</summary>
        public void SetRawVolume(float v) { if (raw != null) LuluAudio.SetVolume(raw, v); }

        public void MarkCalibrated()
        {
            collected = true;
            SetRawVolume(0f);
            targetGlow = 0f;
            Calibrated?.Invoke(this);
        }

        public void MarkFailed()
        {
            failCount++;
            SetRawVolume(rawVolume);
            Failed?.Invoke(this);
        }

        /// <summary>Reset so it can be held again (the lab).</summary>
        public void ResetSource()
        {
            collected = false; failCount = 0;
            SetRawVolume(rawVolume);
        }

        public bool CanStart(Vector3 luluPos)
        {
            if (!available || collected || !isActiveAndEnabled) return false;
            float d = Vector3.Distance(Flat(luluPos), Flat(transform.position));
            return d <= (moving ? startRadius : radius);
        }

        public float FlatDistance(Vector3 p) => Vector3.Distance(Flat(p), Flat(transform.position));
        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);
    }
}
