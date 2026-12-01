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
        /// (Roma 2026-12-01: he leans to no words while collecting; it must be one value to put back.) The one switch is
        /// Tuning.showSoundNames (default off); -sound-names on the command line turns it on for one run without a build.
        public static bool ShowName => (Tuning.I != null && Tuning.I.showSoundNames) || NameFlag;
        static readonly bool NameFlag = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-sound-names") >= 0;
        /// <summary>
        /// How many times the rhythm is played before the player's turn. Once it has been played through once the player
        /// may start tapping at any moment (2026-11-24: at 60 BPM two plays took 9 s and the first playtest let go at 4.6 s).
        /// </summary>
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
        /// <summary>
        /// Off (Eva 2026-11-25): every sound is played to you and judged, including the river's sounds that have no
        /// garden rhythm (petal, sphere, reed, flower: they get one from their own pulse, RhythmBook.Fallback). On = the
        /// older join: no demonstration, tap along freely, it completes after joinSeconds whatever you tap.
        /// </summary>
        public static bool TapAlongUnknown = false;

        // the feedback (Eva 2026-11-25: sound and light only, no words on screen)
        static readonly Color Wrong = new Color(1f, 0.25f, 0.2f, 1f);
        /// <summary>How long the row shakes red after a wrong attempt.</summary>
        const float WrongSeconds = 0.7f;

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
        float wrongAt = -99f;
        int botIndex;
        float botStart;
        System.Random shiftRng;

        public GardenElement Element => el;
        public string Title => el != null ? el.name : "";
        public Color Colour => el != null ? el.color : Color.white;
        public bool Listening => phase == Phase.Demo || phase == Phase.Intro;
        public bool PlayersTurn => phase == Phase.Turn;
        public bool Solved => phase == Phase.Solved;
        public bool TryingAgain => phase == Phase.Again;
        /// <summary>When each woodblock of the demonstration falls (CalContext.time), for tests and the play check.</summary>
        public IReadOnlyList<float> DemoTimes => demoTimes;
        public int Taps => taps.Count;

        public override void Begin(CalContext c)
        {
            var known = RhythmBook.For(c.source);
            el = known ?? RhythmBook.Fallback(c.source);
            freeJoin = TapAlongUnknown && c.special == CalSpecial.Join && known == null;
            beats = (float[])el.beats.Clone();
            dots = new Dot[beats.Length];
            flash = new float[beats.Length];
            taps.Clear(); demoTimes.Clear();
            hits = 0; punch = 0f; botIndex = 0; wrongAt = -99f;
            shiftRng = new System.Random(c.rng != null ? c.rng.Next() : 1);
            Set(Phase.Intro, c);
            if (freeJoin) Set(Phase.Turn, c);     // join has no standard: tap along freely
            if (c.voice != null) { c.voice.level = 0f; c.voice.humLevel = 0f; }
        }

        void Set(Phase p, CalContext c) { phase = p; phaseStart = c.time; }

        /// <summary>
        /// (Eva 2026-11-30) Letting go once the rhythm is right collects it: it used to count as a cancel while the hands
        /// closed (CloseSeconds), so a player who let go at once lost the sound (and its music never came in).
        /// </summary>
        public override CalResult Release(CalContext c)
        {
            if (phase == Phase.Solved && c.special != CalSpecial.Impossible && c.special != CalSpecial.Wind) return CalResult.Success;
            return base.Release(c);
        }

        /// <summary>The time of each beat of the demonstration (for the tutorial's key cap), and the player's taps.</summary>
        public IReadOnlyList<float> TapTimes => taps;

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
                    // heard it once: tapping now starts the turn (the rest of the demonstration is not scheduled yet).
                    // Not on the first play's last beat itself: someone tapping along lands just after it, and that tap
                    // would start the attempt a beat early (play check 2026-11-24). From a third of a beat on it counts (the lapping
                    // water's second play begins half a beat after its first ends).
                    if (c.lmbDown && demoLit >= beats.Length && c.time >= demoTimes[beats.Length - 1] + 0.35f * (float)Spb)
                    { StartTurn(c); Tap(c); }
                    else if (c.time >= demoEnd) { StartTurn(c); YourTurnCue(); }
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
                    // (2026-11-30) a tap attempt under way when the wind would let go finishes first (up to 3 s), so her laugh
                    // still comes: with the slower scene songs (花海山 65.7 BPM) the second tap fell just after windAutoRelease
                    if (res == CalResult.Done && !c.laughed && phase == Phase.Turn && taps.Count > 0 && c.time < WindAutoRelease + 3f)
                        res = CalResult.Running;
                    if (c.laughed && phase == Phase.Solved) phase = Phase.Again;   // her laugh scatters it: it never completes
                    break;
                default:
                    c.progress = fraction;
                    break;
            }

            // (Eva 2026-11-30) no calibration voice here: the old methods' hum at the sound's pitch (ToneVoice, "PalmVoice"),
            // buzzing harder the further from solved, was heard under the woodblock as a steady noise. The sounds are the
            // woodblock and the element's own recording (SoundGarden.ScheduleHit).
            if (c.voice != null) { c.voice.level = 0f; c.voice.humLevel = 0f; }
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
                RightCue();
            }
            else
            {
                Set(Phase.Again, c);
                wrongAt = c.time;
                for (int i = 0; i < dots.Length; i++) { if (dots[i] != Dot.Hit) dots[i] = Dot.Miss; flash[i] = 1f; }
                WrongCue();
            }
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
            // (Eva 2026-11-30) no cupping or closing: the hands bent out of shape; they stay at his sides
            if (CalibrationManager.HandsStayDown) { lulu.body.pose = HandPose.Down; return; }
            lulu.body.pose = phase == Phase.Solved ? HandPose.Closed : HandPose.Cupped;
        }

        /// <summary>The wooden fish: the synth's woodblock, on the dsp clock (sample-accurate), `delay` seconds from now.</summary>
        void Woodblock(float delay, float vel, bool accent)
        {
            var m = Game.I != null ? Game.I.music : null;
            if (m == null || m.engine == null) return;
            double at = AudioSettings.dspTime + Mathf.Max(0f, delay);
            // the element's real sound on the same beat (Eva 2026-11-30); the woodblock steps back a little beside it
            bool real = SoundGarden.ScheduleHit(el, at, vel);
            m.engine.Schedule(at, Inst.Woodblock, el.midi + (accent ? 2 : 0), real ? vel * 0.6f : vel);
        }

        // ------------------------------------------------------------------ the feedback sounds

        /// <summary>Your turn: two soft music-box notes, falling (heard after the demonstration's last woodblock).</summary>
        void YourTurnCue()
        {
            var m = Game.I != null ? Game.I.music : null;
            if (m == null || m.engine == null) return;
            double t = AudioSettings.dspTime + 0.05;
            m.engine.Schedule(t, Inst.MusicBox, 88, 0.35f);
            m.engine.Schedule(t + 0.14, Inst.MusicBox, 83, 0.3f);
        }

        /// <summary>Right: a quick bright marimba run up (before the hands close and the ding-dong of the manager).</summary>
        void RightCue()
        {
            var m = Game.I != null ? Game.I.music : null;
            if (m == null || m.engine == null) return;
            double t = AudioSettings.dspTime + 0.03;
            int[] up = { 0, 4, 7, 12 };
            for (int k = 0; k < up.Length; k++) m.engine.Schedule(t + k * 0.075, Inst.Marimba, 72 + up[k], 0.75f);
        }

        /// <summary>
        /// Not right: a low, dull double knock, falling (the woodblock far down, so it is heard on small speakers too,
        /// with the soft thump under it); nothing breaks (§10), it is simply played again.
        /// </summary>
        void WrongCue()
        {
            var m = Game.I != null ? Game.I.music : null;
            if (m == null || m.engine == null) return;
            double t = AudioSettings.dspTime + 0.03;
            m.engine.Schedule(t, Inst.Woodblock, 57, 0.7f);
            m.engine.Schedule(t + 0.16, Inst.Woodblock, 52, 0.6f);
            LuluAudio.Play(Synth.Thump, null, 0.5f, Bus.Sfx);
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

        /// <summary>The row of lights: above the ring, where his arms do not cover it in the close-up (was -0.55, under it).</summary>
        const float RowY = 0.95f;

        void Draw(CalContext c)
        {
            var d = c.draw;
            if (d == null) return;
            SoundLightFx.Poll();
            if (!SoundLightFx.Legacy) { DrawSoft(c, d); return; }
            Color col = Colour;
            int n = beats.Length;
            float span = Mathf.Max(0.01f, beats[n - 1] - beats[0]);
            float width = Mathf.Min(2.0f, 0.55f * span + 0.5f);

            bool solved = phase == Phase.Solved;
            bool turn = phase == Phase.Turn && !freeJoin;
            float wrong = Mathf.Clamp01(1f - (c.time - wrongAt) / WrongSeconds);       // 1 just after a wrong attempt, then 0
            float bloom = solved ? Mathf.Clamp01((c.time - solvedAt) / Mathf.Max(0.1f, CloseSeconds)) : 0f;
            // your turn: the row breathes in the sound's colour until the first tap
            float wait = turn && taps.Count == 0 ? 0.5f + 0.5f * Mathf.Sin((c.time - phaseStart) * 6f) : 0f;
            float shake = wrong * 0.06f * Mathf.Sin(c.time * 55f);

            // the sound itself: a ring that beats with every tap; red a moment when it was not right; once right, the
            // element's colour, and it opens out with a second ring
            Color ringCol = Color.Lerp(Cold * 0.6f, col * 1.3f, solved ? 1f : turn ? 0.45f + c.purity * 0.4f : c.purity * 0.7f);
            ringCol = Color.Lerp(ringCol, Wrong, wrong * 0.85f);
            float ringR = 0.32f + 0.12f * punch + (solved ? 0.25f * bloom : 0f) - 0.06f * wrong;
            d.Ring(new Vector2(shake, 0.25f), ringR, 0.035f + 0.03f * punch + (solved ? 0.03f : 0f), ringCol * (0.7f + 0.6f * punch + (solved ? 0.6f : 0f)), solved ? 0f : 0.08f * (1f - c.purity) + 0.1f * wrong, c.time * 3f);
            if (solved)
                d.Ring(new Vector2(0f, 0.25f), 0.35f + 1.1f * bloom, 0.05f * (1f - bloom) + 0.005f, col * 1.6f * (1f - bloom));

            // the rhythm: one light per tap, spaced like the taps
            for (int i = 0; i < n; i++)
            {
                float x = n == 1 ? 0f : ((beats[i] - beats[0]) / span - 0.5f) * width;
                var p = new Vector2(x + shake, RowY);
                Color dc;
                switch (dots[i])
                {
                    case Dot.Demo: dc = Color.Lerp(Dim, Cold * 1.3f, 0.35f + 0.65f * flash[i]); break;
                    case Dot.Hit: dc = col * (1.2f + 0.8f * flash[i]); break;
                    case Dot.Miss: dc = Wrong * (0.8f + 0.5f * flash[i]); break;
                    default: dc = turn ? Color.Lerp(Dim, col * 0.9f, 0.25f + 0.45f * wait) : Dim; break;
                }
                float r = 0.1f + 0.06f * flash[i] + (solved ? 0.05f * Mathf.Sin(bloom * Mathf.PI) : 0f);
                if (dots[i] == Dot.Miss) r *= 0.85f;
                d.Dot(p, r, dc);
            }
            // the player's turn: a faint line under the row says "now you"
            if (phase == Phase.Turn && !freeJoin)
                d.Segment(new Vector2(-width * 0.5f - 0.12f, RowY - 0.2f), new Vector2(width * 0.5f + 0.12f, RowY - 0.2f), 0.025f, col * 0.5f);
        }

        // ---- (Roma 2026-12-01: the sounds' light less flat, alive) the same picture, soft. Drawing only: the rules, the timing,
        // the taps and every state above are untouched; what is shown follows them with soft rises instead of one-frame jumps:
        //   - the ring has a soft glow on both sides (PalmDraw.SoftRing);
        //   - a beat swells it in (punchAttack) by less (punchRadius, punchBright);
        //   - a right tap (and, fainter, each woodblock of the demonstration) sends a soft wave out from it;
        //   - not right: the red comes in over wrongAttack and only partly (wrongTint), a slow sway instead of the 9 Hz shake;
        //   - right: the colour comes in over solvedAttack, the opening ring is a widening soft wave that rises from nothing
        //     (the old one started at 1.6x brightness on its first frame);
        //   - the row's lights flash in over flashAttack, each with a soft glow round it.
        // Numbers: Tuning.soundLight.ring (SoundLightFx.Ring). SoundLightFx.Legacy: Draw above, exactly as before.

        float sPunch, sWrong, sSolved, lastDraw = -1f;
        float[] sFlash, sPrevFlash;
        struct PalmWave { public float at, amp; public Color col; }
        readonly List<PalmWave> palmWaves = new List<PalmWave>();

        /// <summary>Rises towards target with a time constant; falls as the state itself falls (it is already a ramp).</summary>
        static float Rise(float cur, float target, float dt, float rise)
        {
            if (target <= cur) return target;
            return cur + (target - cur) * (1f - Mathf.Exp(-dt / Mathf.Max(0.005f, rise)));
        }

        void DrawSoft(CalContext c, PalmDraw d)
        {
            var R = SoundLightFx.Fx.ring;
            Color col = Colour;
            int n = beats.Length;
            if (sFlash == null || sFlash.Length != n || c.time < lastDraw)
            {
                sFlash = new float[n]; sPrevFlash = new float[n];
                sPunch = sWrong = sSolved = 0f;
                palmWaves.Clear();
                lastDraw = c.time;
            }
            float dt = Mathf.Clamp(c.time - lastDraw, 0f, 0.1f);
            lastDraw = c.time;
            float span = Mathf.Max(0.01f, beats[n - 1] - beats[0]);
            float width = Mathf.Min(2.0f, 0.55f * span + 0.5f);

            bool solved = phase == Phase.Solved;
            bool turn = phase == Phase.Turn && !freeJoin;
            float wrongNow = Mathf.Clamp01(1f - (c.time - wrongAt) / WrongSeconds);
            sPunch = Rise(sPunch, punch, dt, R.punchAttack);
            sWrong = Rise(sWrong, wrongNow, dt, R.wrongAttack);
            sSolved = Rise(sSolved, solved ? 1f : 0f, dt, R.solvedAttack);
            float pk = Mathf.SmoothStep(0f, 1f, sPunch), wr = Mathf.SmoothStep(0f, 1f, sWrong), sv = Mathf.SmoothStep(0f, 1f, sSolved);
            float bloom = solved ? Mathf.Clamp01((c.time - solvedAt) / Mathf.Max(0.1f, CloseSeconds)) : 0f;
            float wait = turn && taps.Count == 0 ? 0.5f + 0.5f * Mathf.Sin((c.time - phaseStart) * 6f) : 0f;
            float sway = wr * R.wrongSway * Mathf.Sin(c.time * R.wrongSwayHz * Mathf.PI * 2f);
            Vector2 centre = new Vector2(sway, 0.25f);

            // a new light in the row sends a wave out of the ring (a right tap; fainter, a woodblock of the demonstration)
            float lastWave = palmWaves.Count > 0 ? palmWaves[palmWaves.Count - 1].at : -99f;
            for (int i = 0; i < n; i++)
            {
                bool lit = flash[i] > sPrevFlash[i] + 0.3f;
                sPrevFlash[i] = flash[i];
                if (!lit || solved || c.time - lastWave < 0.06f) continue;
                float amp = dots[i] == Dot.Hit ? R.waveHit : dots[i] == Dot.Demo ? R.waveDemo : 0f;
                if (amp <= 0f) continue;
                palmWaves.Add(new PalmWave { at = c.time, amp = amp, col = dots[i] == Dot.Hit ? col : Cold });
                lastWave = c.time;
                if (palmWaves.Count > 6) palmWaves.RemoveAt(0);
            }

            // the ring
            float tone = Mathf.Lerp(turn ? 0.45f + c.purity * 0.4f : c.purity * 0.7f, 1f, sv);
            Color ringCol = Color.Lerp(Cold * 0.6f, col * 1.3f, tone);
            ringCol = Color.Lerp(ringCol, Wrong, wr * Mathf.Clamp01(R.wrongTint));
            float ringR = 0.32f + R.punchRadius * pk + 0.25f * bloom - 0.03f * wr;
            float lw = (0.035f + 0.015f * pk + 0.03f * sv) * R.coreWidth;
            Color rc = ringCol * (0.7f + R.punchBright * pk + 0.4f * sv);
            float fuzz = (0.08f * (1f - c.purity) + 0.05f * wr) * (1f - sv);
            d.SoftRing(centre, ringR, lw * Mathf.Max(1f, R.haloWidth), rc * R.haloGain, fuzz, c.time * 3f);
            d.Ring(centre, ringR, lw, rc, fuzz, c.time * 3f);

            // the waves going out of it
            float life = Mathf.Max(0.1f, R.waveSeconds);
            for (int w = palmWaves.Count - 1; w >= 0; w--)
            {
                float age = (c.time - palmWaves[w].at) / life;
                if (age < 0f || age >= 1f) { palmWaves.RemoveAt(w); continue; }
                float rr = ringR + R.waveReach * (1f - (1f - age) * (1f - age));
                float ww = Mathf.Lerp(R.waveWidth.x, R.waveWidth.y, age);
                float a = palmWaves[w].amp * Mathf.SmoothStep(0f, 1f, age / 0.12f) * (1f - age) * (1f - age);
                d.SoftRing(centre, rr, ww, palmWaves[w].col * a);
            }
            // right: the ring opens out as a soft wave, rising from nothing
            if (solved)
            {
                float a = R.bloomGain * Mathf.SmoothStep(0f, 1f, bloom / 0.15f) * (1f - bloom) * (1f - bloom);
                if (a > 0.001f) d.SoftRing(new Vector2(0f, 0.25f), 0.35f + 1.1f * bloom, Mathf.Lerp(0.1f, 0.55f, bloom), col * a);
            }

            // the rhythm: one light per tap, spaced like the taps, each with a soft glow
            for (int i = 0; i < n; i++)
            {
                sFlash[i] = Rise(sFlash[i], flash[i], dt, R.flashAttack);
                float fl = sFlash[i];
                float x = n == 1 ? 0f : ((beats[i] - beats[0]) / span - 0.5f) * width;
                var p = new Vector2(x + sway, RowY);
                Color dc;
                switch (dots[i])
                {
                    case Dot.Demo: dc = Color.Lerp(Dim, Cold * 1.3f, 0.35f + 0.65f * fl); break;
                    case Dot.Hit: dc = col * (1.2f + 0.6f * fl); break;
                    case Dot.Miss: dc = Color.Lerp(Dim, Wrong, 0.4f + 0.5f * Mathf.Clamp01(R.wrongTint + 0.3f)) * (0.7f + 0.3f * fl); break;
                    default: dc = turn ? Color.Lerp(Dim, col * 0.9f, 0.25f + 0.45f * wait) : Dim; break;
                }
                float r = 0.1f + 0.05f * fl + (solved ? 0.05f * Mathf.Sin(bloom * Mathf.PI) : 0f);
                if (dots[i] == Dot.Miss) r *= 0.85f;
                d.Dot(p, r, dc);
                if (R.dotHalo > 0f)
                {
                    float hw = r * Mathf.Max(0.2f, R.dotHaloWidth);
                    d.SoftRing(p, r * 0.5f + hw * 0.5f, hw, dc * R.dotHalo, 0f, 0f, 24);
                }
            }
            if (phase == Phase.Turn && !freeJoin)
                d.Segment(new Vector2(-width * 0.5f - 0.12f, RowY - 0.2f), new Vector2(width * 0.5f + 0.12f, RowY - 0.2f), 0.025f, col * 0.5f);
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
