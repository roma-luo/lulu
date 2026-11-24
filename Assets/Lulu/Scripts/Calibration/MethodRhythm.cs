using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// R · Rhythm, the Sound Garden's way of collecting (Eva 2026-11-23, Docs/SOUND_GARDEN.md): an electronic wooden fish.
    /// Holding RMB, the camera comes in on the hands (CalibrationManager) and the sound's rhythm is played twice on a
    /// woodblock while a row of lights in the palms shows it: the gaps between the lights are the gaps between the taps.
    /// Then it is the player's turn: tap the same rhythm with LMB, RMB still held. Each tap sounds and lights its light
    /// (the element's colour when it lands, warm when it is off). The same rhythm, a little faster or slower overall
    /// (±tempoFreedom), collects the sound; anything else just plays it again: nothing breaks and nothing is lost (§10).
    /// The rhythm, the name and the music layer come from RhythmBook (a source's gardenId).
    /// </summary>
    public class MethodRhythm : CalibrationMethod
    {
        public override string Name => "R · Rhythm";
        public override string Hint => "Listen to the rhythm, then tap it back with LMB while you keep RMB held.";

        /// <summary>The element's name while listening (SoundGarden draws it). Off = only `Hold RMB · Listen` on screen (§4).</summary>
        public static bool ShowName = true;
        /// <summary>How many times the rhythm is played before the player's turn.</summary>
        public static int DemoRepeats = 2;
        /// <summary>The player may be this much faster or slower overall and still be right.</summary>
        public static float TempoFreedom = 0.15f;
        /// <summary>Seconds without a first tap before the rhythm is played again.</summary>
        public static float WaitForFirstTap = 6f;
        /// <summary>
        /// Once it is right, Lulu closes his hands on it (Roma's collecting gesture) for this long before the success
        /// goes back to CalibrationManager (ding-dong, the shape draws in to a firefly). Until then his hands stay cupped, open.
        /// </summary>
        public static float CloseSeconds = 0.7f;

        enum Phase { Intro, Demo, Turn, Again, Solved }
        enum Dot { Off, Demo, Hit, Miss }

        GardenElement el;
        float[] beats;
        bool freeJoin;     // join with no rhythm to copy: tap along freely (an older sound; a garden element is always copied)
        Phase phase;
        float phaseStart;
        readonly List<float> demoTimes = new List<float>();
        int demoScheduled, demoLit;
        float demoEnd;
        readonly List<float> taps = new List<float>();
        Dot[] dots;
        float[] flash;
        float punch;
        int hits;
        float solvedAt;
        int botIndex;
        float botStart;
        System.Random shiftRng;

        public GardenElement Element => el;
        public string Title => el != null ? el.name : "";
        public Color Colour => el != null ? el.color : Color.white;
        public bool Listening => phase == Phase.Demo || phase == Phase.Intro;
        public bool PlayersTurn => phase == Phase.Turn;
        public int Taps => taps.Count;

        public override void Begin(CalContext c)
        {
            var known = RhythmBook.For(c.source);
            el = known ?? RhythmBook.Fallback(c.source);
            freeJoin = c.special == CalSpecial.Join && known == null;
            beats = (float[])el.beats.Clone();
            dots = new Dot[beats.Length];
            flash = new float[beats.Length];
            taps.Clear(); demoTimes.Clear();
            hits = 0; punch = 0f; botIndex = 0;
            shiftRng = new System.Random(c.rng != null ? c.rng.Next() : 1);
            Set(Phase.Intro, c);
            if (freeJoin) Set(Phase.Turn, c);     // join has no standard: tap along freely
        }

        void Set(Phase p, CalContext c) { phase = p; phaseStart = c.time; }

        double Spb => el.BeatLen;

        // ------------------------------------------------------------------ the flow

        public override CalResult Tick(CalContext c, float dt)
        {
            if (c.special == CalSpecial.Summit) return SummitTick(c, dt, DrawSummit);
            punch = Mathf.Max(0f, punch - dt * 3f);
            for (int i = 0; i < flash.Length; i++) flash[i] = Mathf.Max(0f, flash[i] - dt * 3.5f);

            CalResult res = CalResult.Running;
            switch (phase)
            {
                case Phase.Intro:
                    if (c.time - phaseStart >= 0.45f) StartDemo(c);
                    break;
                case Phase.Demo:
                    while (demoScheduled < demoTimes.Count && demoTimes[demoScheduled] <= c.time + 0.12f)
                    {
                        int i = demoScheduled % beats.Length;
                        Woodblock(demoTimes[demoScheduled] - c.time, i == 0 ? 0.85f : 0.65f, i == 0);
                        demoScheduled++;
                    }
                    while (demoLit < demoTimes.Count && c.time >= demoTimes[demoLit])
                    {
                        int i = demoLit % beats.Length;
                        if (i == 0) for (int k = 0; k < dots.Length; k++) dots[k] = Dot.Off;
                        dots[i] = Dot.Demo; flash[i] = 1f; punch = 1f;
                        demoLit++;
                    }
                    if (c.time >= demoEnd) StartTurn(c);
                    break;
                case Phase.Turn:
                    if (c.lmbDown) Tap(c);
                    if (freeJoin) break;
                    if (phase == Phase.Turn && taps.Count == 0 && c.time - phaseStart > WaitForFirstTap) StartDemo(c);
                    else if (phase == Phase.Turn && taps.Count > 0 && taps.Count < beats.Length)
                    {
                        float gap = (beats[taps.Count] - beats[taps.Count - 1]) * (float)Spb;
                        if (c.time - taps[taps.Count - 1] > gap * (1f + TempoFreedom) + 1f) Judge(c);   // stopped: that attempt is over
                    }
                    break;
                case Phase.Again:
                    if (c.time - phaseStart > 1.2f) StartDemo(c);
                    break;
                case Phase.Solved:
                    if (c.time - solvedAt > CloseSeconds) res = CalResult.Success;
                    break;
            }
            Hands(c);

            int n = beats.Length;
            float fraction = phase == Phase.Solved ? 1f : phase == Phase.Turn ? hits / (float)n : 0f;
            c.purity = fraction;
            c.failMeter = 0f;

            switch (c.special)
            {
                case CalSpecial.Impossible:
                    c.progress = c.time / ImpossibleSeconds;
                    res = c.time >= ImpossibleSeconds ? CalResult.Done : CalResult.Running;
                    break;
                case CalSpecial.Join when freeJoin:
                    c.purity = 1f;
                    c.progress = c.time / JoinSeconds;
                    res = c.progress >= 1f ? CalResult.Success : CalResult.Running;
                    break;
                case CalSpecial.Wind:
                    c.progress = fraction;
                    res = WindTick(c, n > 1 ? hits / (float)(n - 1) : 0f);
                    if (c.laughed && phase == Phase.Solved) phase = Phase.Again;   // her laugh scatters it: it never completes
                    break;
                default:
                    c.progress = fraction;
                    break;
            }

            if (c.voice != null)
            {
                c.voice.level = Listening ? 0.25f : 0.5f;
                c.voice.error = 1f - c.purity;
            }
            Draw(c);
            return res;
        }

        void StartDemo(CalContext c)
        {
            Set(Phase.Demo, c);
            taps.Clear(); hits = 0;
            for (int k = 0; k < dots.Length; k++) dots[k] = Dot.Off;
            if (c.special == CalSpecial.Impossible) Shift();
            demoTimes.Clear(); demoScheduled = 0; demoLit = 0;
            // start on the music's next beat when there is music, so the demonstration sits in the song
            float lead = 0.4f;
            var m = Game.I != null ? Game.I.music : null;
            if (m != null && m.LastBeatDsp > 0)
            {
                double now = AudioSettings.dspTime;
                lead = Mathf.Clamp((float)(m.NextBeatAfter(now + 0.35) - now), 0.35f, 2f);
            }
            float t0 = c.time + lead;
            int reps = Mathf.Max(1, DemoRepeats);
            for (int r = 0; r < reps; r++)
                foreach (var b in beats) demoTimes.Add(t0 + (float)((r * el.cycle + b) * Spb));
            demoEnd = t0 + (float)(((reps - 1) * el.cycle + el.LastBeat + 1f) * Spb);
        }

        void StartTurn(CalContext c)
        {
            Set(Phase.Turn, c);
            taps.Clear(); hits = 0; botIndex = 0;
            for (int k = 0; k < dots.Length; k++) dots[k] = Dot.Off;
        }

        void Tap(CalContext c)
        {
            int i = taps.Count;
            taps.Add(c.time);
            punch = 1f;
            if (freeJoin)
            {
                Woodblock(0f, 0.7f, false);
                int k = i % dots.Length; dots[k] = Dot.Hit; flash[k] = 1f;
                return;
            }
            Woodblock(0f, 0.8f, i == 0);
            bool ok = Live(i, c.time - taps[0]);
            if (ok) hits++;
            if (i < dots.Length) { dots[i] = ok ? Dot.Hit : Dot.Miss; flash[i] = 1f; }
            if (taps.Count >= beats.Length) Judge(c);
        }

        void Judge(CalContext c)
        {
            bool[] okEach;
            bool success = Judge(beats, el.bpm, el.tolerance, TempoFreedom, taps, out okEach, out _);
            for (int i = 0; i < dots.Length && i < taps.Count; i++) dots[i] = okEach[i] ? Dot.Hit : Dot.Miss;
            if (success && c.special != CalSpecial.Impossible)
            {
                phase = Phase.Solved; solvedAt = c.time;
                hits = beats.Length;
                for (int i = 0; i < dots.Length; i++) { dots[i] = Dot.Hit; flash[i] = 1f; }
            }
            else Set(Phase.Again, c);
        }

        /// <summary>Impossible (ch1's orange): every time it is played, its rhythm has moved.</summary>
        void Shift()
        {
            for (int i = 1; i < beats.Length; i++)
                beats[i] = beats[i - 1] + 0.5f * (1 + shiftRng.Next(3));
        }

        bool Live(int i, float sinceFirst)
        {
            if (i <= 0) return true;
            if (i >= beats.Length) return false;
            float ex = (beats[i] - beats[0]) * (float)Spb;
            float gap = (beats[i] - beats[i - 1]) * (float)Spb;
            return Mathf.Abs(sinceFirst - ex) <= el.tolerance + 0.1f * gap + ex * TempoFreedom;
        }

        /// <summary>
        /// The judgement, public for the tests. From the first tap; the overall speed may differ by ±freedom (a least
        /// squares fit); each tap within `tolerance` + 10% of the gap before it.
        /// </summary>
        public static bool Judge(float[] beats, float bpm, float tolerance, float freedom, IList<float> taps, out bool[] okEach, out float worst)
        {
            int n = beats.Length;
            okEach = new bool[n];
            worst = 0f;
            if (taps.Count != n || n == 0) return false;
            okEach[0] = true;
            if (n == 1) return true;
            double spb = 60.0 / Mathf.Max(1f, bpm);
            double num = 0, den = 0;
            for (int i = 1; i < n; i++)
            {
                double ex = (beats[i] - beats[0]) * spb, ac = taps[i] - taps[0];
                num += ac * ex; den += ex * ex;
            }
            double s = den > 0 ? num / den : 1.0;
            s = System.Math.Max(1.0 - freedom, System.Math.Min(1.0 + freedom, s));
            bool all = true;
            for (int i = 1; i < n; i++)
            {
                double ex = (beats[i] - beats[0]) * spb * s, ac = taps[i] - taps[0];
                float err = (float)System.Math.Abs(ac - ex);
                float gap = (float)((beats[i] - beats[i - 1]) * spb * s);
                worst = Mathf.Max(worst, err);
                okEach[i] = err <= tolerance * (float)s + 0.1f * gap;
                all &= okEach[i];
            }
            return all;
        }

        /// <summary>
        /// Lulu's hands: cupped and open while he listens and the player taps; closed (the collecting gesture) once it is
        /// right. CalibrationManager closes them when the hold starts; this opens them again on the first frame.
        /// </summary>
        void Hands(CalContext c)
        {
            var lulu = Game.I != null ? Game.I.lulu : null;
            if (lulu == null || lulu.body == null || c.special == CalSpecial.Summit) return;
            lulu.body.pose = phase == Phase.Solved ? HandPose.Closed : HandPose.Cupped;
        }

        /// <summary>The wooden fish: the synth's woodblock, on the dsp clock (sample-accurate), `delay` seconds from now.</summary>
        void Woodblock(float delay, float vel, bool accent)
        {
            var m = Game.I != null ? Game.I.music : null;
            if (m == null || m.engine == null) return;
            m.engine.Schedule(AudioSettings.dspTime + Mathf.Max(0f, delay), Inst.Woodblock, el.midi + (accent ? 2 : 0), vel);
        }

        // ------------------------------------------------------------------ testing

        public override Vector2 BotAim(CalContext c, float dt, out bool lmb)
        {
            lmb = false;
            if (phase != Phase.Turn || beats == null) return Vector2.zero;
            if (freeJoin)
            {
                if (c.time - (taps.Count > 0 ? taps[taps.Count - 1] : phaseStart) > 0.8f) lmb = true;
                return Vector2.zero;
            }
            if (botIndex >= beats.Length) return Vector2.zero;
            if (botIndex == 0)
            {
                if (c.time - phaseStart >= 0.5f) { lmb = true; botStart = c.time; botIndex++; }
            }
            else if (c.time >= botStart + (beats[botIndex] - beats[0]) * (float)Spb) { lmb = true; botIndex++; }
            return Vector2.zero;
        }

        // ------------------------------------------------------------------ drawing in the palms

        void Draw(CalContext c)
        {
            var d = c.draw;
            if (d == null) return;
            Color col = Colour;
            int n = beats.Length;
            float span = Mathf.Max(0.01f, beats[n - 1] - beats[0]);
            float width = Mathf.Min(1.7f, 0.45f * span + 0.4f);

            // the sound itself: a ring that beats with every tap, the element's colour once it is right
            bool solved = phase == Phase.Solved;
            Color ringCol = Color.Lerp(Cold * 0.6f, col * 1.3f, solved ? 1f : c.purity * 0.7f);
            d.Ring(new Vector2(0f, 0.25f), 0.32f + 0.12f * punch, 0.035f + 0.03f * punch, ringCol * (0.7f + 0.6f * punch), solved ? 0f : 0.08f * (1f - c.purity), c.time * 3f);

            // the rhythm: one light per tap, spaced like the taps
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : ((beats[i] - beats[0]) / span - 0.5f) * width;
                var p = new Vector2(x, -0.55f);
                Color dc;
                switch (dots[i])
                {
                    case Dot.Demo: dc = Color.Lerp(Dim, Cold * 1.3f, 0.35f + 0.65f * flash[i]); break;
                    case Dot.Hit: dc = col * (1f + 0.6f * flash[i]); break;
                    case Dot.Miss: dc = Warm * 0.7f; break;
                    default: dc = Dim; break;
                }
                float r = 0.07f + 0.05f * flash[i];
                d.Dot(p, r, dc);
            }
            // the player's turn: a faint line under the row says "now you"
            if (phase == Phase.Turn && !freeJoin)
                d.Segment(new Vector2(-width * 0.5f - 0.1f, -0.75f), new Vector2(width * 0.5f + 0.1f, -0.75f), 0.02f, col * 0.45f);
        }

        void DrawSummit(CalContext c)
        {
            var d = c.draw;
            if (d == null) return;
            int n = c.allSounds != null ? c.allSounds.Count : 6;
            for (int i = 0; i < n; i++)
            {
                Color col = c.allSounds != null ? c.allSounds[i].color : Cold;
                d.Ring(Vector2.zero, 0.15f + i * (0.7f / Mathf.Max(1, n)), 0.03f, col * (0.7f + 0.3f * Mathf.Sin(c.time * 2f - i * 0.5f)));
            }
        }
    }
}
