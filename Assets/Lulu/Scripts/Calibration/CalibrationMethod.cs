using UnityEngine;

namespace Lulu
{
    public enum CalMethod { A_Pulse = 0, C_Trace = 1, F_Close = 2, H_Pitch = 3, FA_CloseTune = 4, R_Rhythm = 5 }
    public enum CalResult { Running, Success, Fail, Cancel, Done }

    /// <summary>Everything a method needs about the held sound and the frame.</summary>
    public class CalContext
    {
        public SoundSource source;
        public CalSpecial special;
        public bool overlap, moving;
        public float holdSeconds, roughness, pulseRate, waveLength;
        public float closeSeconds = 2f;   // F + A: how long the fastest safe closing takes
        public bool cannotFail;           // the first sound (the tutorial) never breaks in his hands
        public float time;          // seconds held (paused while the source is paused)
        public Vector2 mouse;       // raw mouse delta this frame (sensitivity applied)
        public bool lmbHeld, lmbDown;
        public PalmDraw draw;
        public ToneVoice voice;
        public System.Random rng;

        // outputs
        public float purity;        // 0..1, drives the sound and the debug readout
        public float failMeter;     // 0..1 towards failure
        public float progress;      // 0..1 towards success
        public bool laughed;        // the wind: her laugh has happened

        /// <summary>Called by the wind special at the moment her laugh should sound.</summary>
        public System.Action Laugh;

        // summit: every sound he collected, in order
        public System.Collections.Generic.List<FireflyColumn> allSounds;
    }

    /// <summary>
    /// One way of calibrating. Each answers the five story cases of appendix A:
    /// normal (incl. overlap and moving), impossible, join, wind, summit.
    /// </summary>
    public abstract class CalibrationMethod
    {
        public abstract string Name { get; }
        public abstract string Hint { get; } // lab only; the game shows no text beyond the first prompt

        public abstract void Begin(CalContext c);
        public abstract CalResult Tick(CalContext c, float dt);

        /// <summary>RMB released. Normal sounds just stop (no penalty); the scripted cases end.</summary>
        public virtual CalResult Release(CalContext c)
        {
            switch (c.special)
            {
                case CalSpecial.Impossible: return CalResult.Done;
                case CalSpecial.Wind: return c.laughed ? CalResult.Done : CalResult.Cancel;
                case CalSpecial.Join: return c.progress >= 1f ? CalResult.Success : CalResult.Cancel;
                default: return CalResult.Cancel;
            }
        }

        /// <summary>
        /// What a perfect player would do with the mouse this frame (testing only: the method bench and the
        /// autopilot add human lag and noise on top). Units are LuluInput.RawMouseDelta.
        /// </summary>
        public abstract Vector2 BotAim(CalContext c, float dt, out bool lmb);

        public static CalibrationMethod Create(CalMethod m)
        {
            switch (m)
            {
                case CalMethod.C_Trace: return new MethodTrace();
                case CalMethod.F_Close: return new MethodClose();
                case CalMethod.H_Pitch: return new MethodPitch();
                case CalMethod.A_Pulse: return new MethodPulse();
                case CalMethod.R_Rhythm: return new MethodRhythm();
                default: return new MethodCloseTune();
            }
        }

        // shared palette
        protected static readonly Color Cold = new Color(0.8f, 0.9f, 1f, 1f);
        protected static readonly Color Warm = new Color(1f, 0.6f, 0.25f, 1f);
        protected static readonly Color Dim = new Color(0.6f, 0.7f, 0.8f, 0.35f);

        /// <summary>Impossible lasts about 8 s, then ends by itself (ch1).</summary>
        protected static float ImpossibleSeconds => Tuning.I.impossibleSeconds;
        /// <summary>Wind: if he never lets go, he lets go by himself after about 10 s (J05).</summary>
        protected static float WindAutoRelease => Tuning.I.windAutoRelease;
        /// <summary>Join has no standard and no failure; it completes after a short while of following.</summary>
        protected static float JoinSeconds => Tuning.I.joinSeconds;

        protected static float Rnd(CalContext c, float a, float b) => a + (float)c.rng.NextDouble() * (b - a);

        /// <summary>Common handling for the summit: no standard, nothing to align, just hold.</summary>
        protected CalResult SummitTick(CalContext c, float dt, System.Action<CalContext> draw)
        {
            c.purity = 1f; c.failMeter = 0f;
            c.progress = Mathf.Clamp01(c.time / 6f);
            draw(c);
            if (c.voice != null) { c.voice.error = 0f; c.voice.level = 0.5f; }
            return CalResult.Running; // the tower chapter decides when it is over
        }

        protected CalResult WindTick(CalContext c, float nearlyAligned)
        {
            // easy at first; just before alignment her laugh scatters the standard (J05)
            if (!c.laughed && nearlyAligned > 0.85f) { c.laughed = true; c.Laugh?.Invoke(); }
            if (c.time > WindAutoRelease) return CalResult.Done;
            return CalResult.Running;
        }
    }
}
