using System;
using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Roma 2026-12-01: "整体控制我想要更丝滑，粘滞一点，现在有点晃，闪烁……收集声音的时候更加是") The camera's feel and the
    /// transitions of the listening close-up. Research and what each number does: Docs/art/PAINTERLY_RECIPE.md §12.
    /// Lives in Tuning.camFeel. Read it through CamFeel.Live (it applies the command line):
    ///   -cam-legacy                     everything as before 2026-12-01 (to record "before")
    ///   -camfeel "C:/abs/camfeel.json"  JsonUtility overwrite of these fields, read again whenever the file changes (once a second)
    ///   -camfeel-dump "C:/abs/out.json" writes the defaults
    /// </summary>
    [Serializable]
    public class CamFeel
    {
        [Tooltip("true = the camera, the close-up and the screen effects behave exactly as before 2026-12-01 (raw mouse, hard DOF switch, instant vignette). For recording 'before'. -cam-legacy forces it.")]
        public bool legacy = false;

        [Header("Mouse look")]
        [Tooltip("Seconds the shown yaw takes to catch up with where the mouse put it (critically damped; about the time to cover 2/3 of a jump). The 'viscosity'. 0 = raw (as before). Larger = heavier, calmer, but more lag; past ~0.18 s it feels like steering a boat.")]
        public float lookSmoothTime = 0.13f;
        [Tooltip("The same for pitch. A little more than yaw: vertical swings are the ones that make people queasy.")]
        public float pitchSmoothTime = 0.14f;
        [Tooltip("Fastest the shown view may turn (deg/s). Caps violent flicks so a whip of the mouse is a fast pan, not a jump cut. 0 = no cap. Lower = calmer but the view lags further behind a fast flick.")]
        public float maxTurnSpeed = 600f;
        [Tooltip("Inertia after the mouse stops: the aim keeps drifting on with its last speed, fading with this time constant (s). Extra travel = speed x this. 0 = stops dead at the aim (still eased by lookSmoothTime). Larger = more glide, more 'floaty'.")]
        public float inertia = 0.08f;
        [Tooltip("Most the inertia may add after the mouse stops (deg). Keeps a fast flick from coasting on for a long way.")]
        public float inertiaMaxDeg = 4f;
        [Tooltip("Time constant (s) of the estimate of the mouse's speed the inertia carries on with. Larger = one odd frame of mouse input counts less.")]
        public float inertiaSpeedAverage = 0.05f;
        [Tooltip("When the shown view is further than this from the aim (deg), it jumps there at once (a script turning the camera by a lot). Scripted writes to yaw/pitch are passed straight through anyway; this is a safety net.")]
        public float snapAngle = 120f;

        [Header("Following Lulu")]
        [Tooltip("Seconds the point the camera orbits (her chest) lags behind her, sideways (exponential). Before: 1/14 = 0.071. Larger = softer starts and stops, she drifts a little in the frame.")]
        public float pivotSmoothTime = 0.08f;
        [Tooltip("Same, up and down. Larger than sideways so steps, kerbs and her bob do not jolt the view. Too large and she sinks to the frame's bottom going downhill.")]
        public float pivotSmoothTimeY = 0.16f;
        [Tooltip("Rate (1/s) the camera is pulled in when something comes between it and her. Before: 20. Lower = smoother but the camera may go into a wall for a moment.")]
        public float collideInRate = 14f;
        [Tooltip("Rate (1/s) the camera goes back out once clear. Before: 4. Lower = calmer.")]
        public float collideOutRate = 3f;
        [Tooltip("Chapter 1's low camera (AlpineDirector.FollowPose): true = its smoothing lags her position and its height only, the orbit round her follows the (eased) view at once. false = as before: the whole camera point lagged while its rotation turned at once, so on every turn of the mouse she slid sideways across the frame and back.")]
        public bool alpineOrbitFix = true;

        [Header("The listening close-up")]
        [Tooltip("Seconds of low-pass on the close-up's pose (it is aimed at her palms, which move with her idle animation and her turn). 0 = follows the palms frame by frame (as before). Larger = steadier, more lag.")]
        public float focusPoseSmoothTime = 0.28f;
        [Tooltip("true = the blend into and out of the close-up uses smootherstep (no jerk at the start and end), false = smoothstep (as before).")]
        public bool focusSmoother = true;
        [Tooltip("Seconds Lulu takes to turn to the sound when the hold begins. 0 = in one frame (as before).")]
        public float faceTurnTime = 0.35f;

        [Header("Screen effects of the close-up (PostFX)")]
        [Tooltip("Seconds the close-up's vignette and background blur take to come in. Before: one frame. About the camera's own push-in (Tuning.focusBlendIn x LuluCamera.FocusSlow = 1.08 s).")]
        public float postFocusIn = 1.1f;
        [Tooltip("Seconds they take to go again. About the camera's way back (focusBlendOut x FocusSlow = 1.2 s).")]
        public float postFocusOut = 1.2f;
        [Tooltip("Where the background blur starts (m) at the very start of its fade. Before, the blur was switched on at once from 30 m, so the far land blurred in one frame. Far beyond the view = it creeps in from the horizon.")]
        public float dofFarStart = 400f;
        [Tooltip("Seconds the lens distortion / colour fringe of a pulse (PostFX.Pulse: chapter 5's ripples) take to rise. Before: one frame. Its fall is unchanged.")]
        public float distortionAttack = 0.12f;

        [Header("Shake")]
        [Tooltip("Speed of the scripted shake's noise (LuluCamera.shake; chapters 3 and 5). Before: 18 (a buzz). Lower = a slow sway instead of a jitter.")]
        public float shakeFrequency = 9f;

        // ------------------------------------------------------------------ the command line

        static readonly CamFeel fallback = new CamFeel();
        static bool argsRead, forceLegacy;
        static string jsonPath;
        static DateTime jsonStamp;
        static float nextPoll;
        static CamFeel appliedTo;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { argsRead = false; forceLegacy = false; jsonPath = null; jsonStamp = default; nextPoll = 0f; appliedTo = null; }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        /// <summary>The numbers in use this frame: Tuning.camFeel with -camfeel's json over it and -cam-legacy applied.</summary>
        public static CamFeel Live
        {
            get
            {
                var t = Tuning.I;
                var f = t != null && t.camFeel != null ? t.camFeel : fallback;
                if (!argsRead) ReadArgs();
                if (!string.IsNullOrEmpty(jsonPath))
                {
                    if (appliedTo != f) Read(f);
                    else if (Time.realtimeSinceStartup >= nextPoll)
                    {
                        nextPoll = Time.realtimeSinceStartup + 1f;
                        try { if (File.Exists(jsonPath) && File.GetLastWriteTimeUtc(jsonPath) != jsonStamp) Read(f); } catch { }
                    }
                }
                if (forceLegacy) f.legacy = true;
                return f;
            }
        }

        static void ReadArgs()
        {
            argsRead = true;
            forceLegacy = Array.IndexOf(Environment.GetCommandLineArgs(), "-cam-legacy") >= 0;
            string dump = Arg("-camfeel-dump");
            if (!string.IsNullOrEmpty(dump))
            {
                try
                {
                    dump = Path.GetFullPath(dump);
                    Directory.CreateDirectory(Path.GetDirectoryName(dump));
                    File.WriteAllText(dump, JsonUtility.ToJson(new CamFeel(), true));
                    Debug.Log("[Lulu] camfeel: defaults written to " + dump);
                }
                catch (Exception ex) { Debug.LogWarning("[Lulu] camfeel: could not write " + dump + ": " + ex.Message); }
            }
            string p = Arg("-camfeel");
            if (!string.IsNullOrEmpty(p)) jsonPath = Path.GetFullPath(p);
            if (forceLegacy) Debug.Log("[Lulu] camfeel: -cam-legacy, the camera as before 2026-12-01");
        }

        static void Read(CamFeel f)
        {
            appliedTo = f;
            try
            {
                if (!File.Exists(jsonPath)) { Debug.LogWarning("[Lulu] camfeel: -camfeel file not found: " + jsonPath); jsonStamp = default; return; }
                jsonStamp = File.GetLastWriteTimeUtc(jsonPath);
                JsonUtility.FromJsonOverwrite(File.ReadAllText(jsonPath), f);
                Debug.Log($"[Lulu] camfeel: read {jsonPath} (legacy {f.legacy}, look {f.lookSmoothTime:0.###} s, inertia {f.inertia:0.###} s)");
            }
            catch (Exception ex) { Debug.LogWarning("[Lulu] camfeel: could not read " + jsonPath + ": " + ex.Message); }
        }

        /// <summary>smoothstep or smootherstep by focusSmoother (legacy: smoothstep).</summary>
        public static float Ease(float t, bool smoother)
        {
            t = Mathf.Clamp01(t);
            return smoother ? t * t * t * (t * (t * 6f - 15f) + 10f) : t * t * (3f - 2f * t);
        }
    }
}
