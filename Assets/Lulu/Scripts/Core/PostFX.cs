using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lulu
{
    /// <summary>
    /// Screen effects the narrative asks for: calibration close-up (blurred background, dark edges, 0.3),
    /// saturation falling in chapter 4 (K04), the silencing ripples' distortion (L03), and the fade to black.
    /// The profile is built at runtime so nothing has to be authored.
    /// </summary>
    public class PostFX : MonoBehaviour
    {
        public static PostFX I { get; private set; }

        [Range(0, 1)] public float focus;        // calibration close-up
        [Range(-1, 0)] public float desaturate;   // 0 normal, -1 grey
        [Range(0, 1)] public float memory;       // warm, soft, slightly out of focus (0.7)
        public float distortion;                  // pulses, decays by itself
        [Range(0, 1)] public float black;        // full-screen black
        public float blackFadeSpeed = 1f;
        float blackTarget;
        public float vignetteBase = 0.18f;
        [Tooltip("Bloom threshold on the river (riverPaint): high, so the river's flat paint does not glow.")]
        public float canopyBloomThreshold = 8f;
        [Tooltip("0 elsewhere, 1 on the river past the dock. Set every frame by RiverLife.")]
        [Range(0, 1)] public float riverPaint;
        [Tooltip("On the river (riverPaint > 0.5) no tonemapping curve, as the Blender river is rendered.")]
        public bool riverNoTonemap = true;
        Tonemapping tone;

        [Range(0, 1)] public float glare;        // looking into the low sun: the picture blooms and lifts (set by TimeOfDay)
        Bloom bloom;
        Volume vol;
        Vignette vig;
        DepthOfField dof;
        ColorAdjustments color;
        LensDistortion lens;
        ChromaticAberration chroma;
        Texture2D blackTex;

        void Awake()
        {
            I = this;
            var go = new GameObject("PostFXVolume");
            go.transform.SetParent(transform, false);
            vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 10;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            vig = p.Add<Vignette>(true);
            dof = p.Add<DepthOfField>(true);
            color = p.Add<ColorAdjustments>(true);
            lens = p.Add<LensDistortion>(true);
            chroma = p.Add<ChromaticAberration>(true);
            bloom = p.Add<Bloom>(true);
            // STYLE §3: a soft bloom (the sun, the fireflies; not the white walls), a faint vignette, no chromatic
            // aberration, no grain. Neutral tonemapping keeps the flat, pale colours as they were painted.
            bloom.intensity.Override(0.55f); bloom.threshold.Override(1.05f); bloom.scatter.Override(0.65f);
            tone = p.Add<Tonemapping>(true);
            tone.mode.Override(TonemappingMode.Neutral);
            dof.mode.Override(DepthOfFieldMode.Gaussian);
            dof.gaussianMaxRadius.Override(1.5f);
            vol.sharedProfile = p;
            blackTex = Texture2D.whiteTexture;
        }

        public void FadeToBlack(float seconds) { blackTarget = 1f; blackFadeSpeed = seconds <= 0 ? 1000f : 1f / seconds; if (seconds <= 0) black = 1f; }
        public void FadeFromBlack(float seconds) { blackTarget = 0f; blackFadeSpeed = seconds <= 0 ? 1000f : 1f / seconds; if (seconds <= 0) black = 0f; }
        public void Pulse(float amount) { distortion = Mathf.Max(distortion, amount); }

        /// <summary>(2026-12-01, CamFeel) focus as shown: `focus` is where it is going (the calibration sets it to 1 / 0 at once),
        /// this eases there over CamFeel.postFocusIn / postFocusOut. = focus with CamFeel.legacy.</summary>
        public float FocusShown { get; private set; }
        /// <summary>The distortion as shown (rises over CamFeel.distortionAttack instead of in one frame).</summary>
        public float DistortionShown { get; private set; }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            var feel = CamFeel.Live;
            bool legacy = feel.legacy;
            if (!legacy && Time.captureDeltaTime > 0f) dt = Time.captureDeltaTime;   // (recorded frames: the recording's step)
            black = Mathf.MoveTowards(black, blackTarget, dt * blackFadeSpeed);
            distortion = Mathf.MoveTowards(distortion, 0f, dt * 1.5f);
            float fShown, dShown;
            if (legacy) { fShown = FocusShown = focus; dShown = DistortionShown = distortion; }
            else
            {
                float secs = focus > FocusShown ? feel.postFocusIn : feel.postFocusOut;
                FocusShown = secs > 1e-3f ? Mathf.MoveTowards(FocusShown, focus, dt / secs) : focus;
                fShown = CamFeel.Ease(FocusShown, true);
                // a pulse rises over distortionAttack, falls with the envelope as before
                if (distortion > DistortionShown && feel.distortionAttack > 1e-3f)
                    DistortionShown += (distortion - DistortionShown) * (1f - Mathf.Exp(-dt / feel.distortionAttack));
                else DistortionShown = distortion;
                dShown = DistortionShown;
            }
            float f = Mathf.Max(fShown, memory * 0.6f);
            vig.intensity.Override(vignetteBase + f * 0.32f);
            vig.smoothness.Override(0.5f);
            vig.color.Override(Color.Lerp(Color.black, new Color(0.35f, 0.15f, 0.02f), memory));
            if (legacy)
            {
                dof.active = f > 0.01f;
                dof.gaussianStart.Override(Mathf.Lerp(30f, 0.9f, f));
                dof.gaussianEnd.Override(Mathf.Lerp(60f, 2.5f, f));
            }
            else
            {
                // (2026-12-01) no switch: before, the blur came on at once from 30 m (the far land blurred in one frame,
                // a flash at every hold). Now it starts beyond the view (dofFarStart) and comes in towards her along a
                // log scale, so each frame changes the blur by about as much near as far.
                dof.active = f > 1e-4f;
                float far = Mathf.Max(31f, feel.dofFarStart);
                dof.gaussianStart.Override(Mathf.Exp(Mathf.Lerp(Mathf.Log(far), Mathf.Log(0.9f), f)));
                dof.gaussianEnd.Override(Mathf.Exp(Mathf.Lerp(Mathf.Log(far * 2f), Mathf.Log(2.5f), f)));
            }
            color.saturation.Override(desaturate * 100f + memory * -15f);
            color.colorFilter.Override(Color.Lerp(Color.white, new Color(1f, 0.82f, 0.6f), memory * 0.8f));
            // dazzle: more of the picture blooms, further, and the whole frame lifts a third of a stop
            bloom.intensity.Override(Mathf.Lerp(0.55f, 2.2f, glare));
            // Under the lotus the river's flat paint undoes the tonemapper (Lulu/Leaf, Lulu/Flat, the painted water:
            // Docs/RIVER_PORT_PLAN.md), so its pale colours sit far above 1 before it; at the usual threshold the whole
            // milky water bloomed to white. The Blender river has no bloom (BLOOM 0).
            bloom.threshold.Override(Mathf.Lerp(Mathf.Lerp(1.05f, 0.82f, glare), canopyBloomThreshold, riverPaint));
            // On the river the picture is the Blender river's, rendered with Blender's "Standard" view (no tonemapping
            // curve): the colours its shaders write are the colours on screen. Neutral compresses the pale water and the
            // lemon leaves a notch duller. (Undoing the curve in the shaders instead, _ScreenMatch, overshot: the pale
            // colours clipped to white, run river2.) An enum cannot blend, so it switches at the dock, inside the thicket.
            if (tone != null) tone.mode.Override(riverNoTonemap && riverPaint > 0.5f ? TonemappingMode.None : TonemappingMode.Neutral);
            bloom.scatter.Override(Mathf.Lerp(0.65f, 0.85f, glare));
            color.postExposure.Override(glare * 0.3f);
            lens.intensity.Override(-dShown * 0.5f);
            chroma.intensity.Override(Mathf.Clamp01(dShown * 0.8f));     // only inside a silencing ripple's jolt (L03)
        }

        /// <summary>Lights that show through the black (the one firefly in the dark, the fingertip, her small hands).</summary>
        public readonly System.Collections.Generic.List<(Vector3 world, float pixels, Color color)> overBlack =
            new System.Collections.Generic.List<(Vector3, float, Color)>();

        void OnGUI()
        {
            if (black <= 0.001f) return;
            GUI.depth = -1000;
            var c = GUI.color;
            GUI.color = new Color(0, 0, 0, black);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), blackTex);
            var cam = Camera.main;
            if (cam != null)
            {
                foreach (var p in overBlack)
                {
                    Vector3 s = cam.WorldToScreenPoint(p.world);
                    if (s.z <= 0) continue;
                    float size = p.pixels * Screen.height / 1080f;
                    GUI.color = p.color;
                    GUI.DrawTexture(new Rect(s.x - size * 0.5f, Screen.height - s.y - size * 0.5f, size, size), Mats.Glow);
                }
            }
            GUI.color = c;
        }
    }
}
