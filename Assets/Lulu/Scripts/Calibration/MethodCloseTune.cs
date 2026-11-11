using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// F + A · close and tune: the method chosen in DECISIONS (2026-11-11, narrative appendix A, "L · 组合").
    /// The sound trembles between Lulu's hands, pulsing with its own rhythm; a steady dot beside it is the
    /// standard. Mouse left/right changes the rhythm; mouse up/down brings the hands together.
    ///   · Off the beat the sound swells and keeps the hands apart. On the beat it shrinks and they can close.
    ///   · Closed and on the beat for a while: calibrated.
    ///   · The one way to fail: closing too fast, or forcing the hands shut on a swollen sound. It is squeezed
    ///     out between the fingers (DECISIONS_LOG 6).
    /// The five story cases: impossible (it jumps off the beat and slips out, never fails, ends by itself);
    /// overlap (pull the two apart, then close on each in turn); join (no dot, the hands stay cupped, it joins by
    /// itself); wind (easy, until her laugh scatters the dot and opens the hands); summit (closed, nothing to do).
    /// </summary>
    public class MethodCloseTune : CalibrationMethod
    {
        public override string Name => "F+A · Close and tune";
        public override string Hint => "Left/right: match the pulse to the dot. Then bring the hands together, slowly.";

        const float Std = 1f;            // the standard, pulses per second
        const float ClosedGap = 0.06f;   // the hands count as closed below this

        class Ring { public float rate, phase, hold; public bool done; }
        readonly List<Ring> rings = new List<Ring>();
        int active;
        float gap, closeSpeed, squeeze, sep, stdPhase, jumpCool, escapeCool, laughAt, forcedFloor, popped;
        Vector2 blob;
        readonly List<Vector2> trail = new List<Vector2>();
        readonly List<Vector2> tmp = new List<Vector2>();

        Tuning T => Tuning.I;

        public override void Begin(CalContext c)
        {
            rings.Clear(); trail.Clear();
            int n = c.overlap ? 2 : 1;
            for (int i = 0; i < n; i++)
            {
                float off = c.special == CalSpecial.Wind ? Rnd(c, 0.14f, 0.2f) : Rnd(c, 0.25f, 0.45f) * (0.6f + c.roughness);
                rings.Add(new Ring { rate = Std * (1f + (Rnd(c, 0, 1) < 0.5f ? -1 : 1) * off), phase = Rnd(c, 0, 1) });
            }
            active = 0; gap = 1f; closeSpeed = 0f; squeeze = 0f; sep = 0f; stdPhase = 0f;
            jumpCool = 0f; escapeCool = 0f; laughAt = -1f; forcedFloor = 0f; popped = 0f; blob = Vector2.zero;
        }

        /// <summary>How far an off-beat sound keeps the hands apart.</summary>
        float Floor(float e) => Mathf.Max(forcedFloor, T.swellGap * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(T.alignTolerance, 0.45f, e)));

        public override CalResult Tick(CalContext c, float dt)
        {
            if (c.special == CalSpecial.Summit) { gap = 0f; return SummitTick(c, dt, DrawSummit); }
            stdPhase += Std * dt;
            popped = Mathf.Max(0f, popped - dt);

            // overlap, step 1: pull the two apart
            if (c.overlap && sep < 0.5f)
            {
                sep = Mathf.Clamp(sep + Mathf.Abs(c.mouse.x) * 0.012f - dt * 0.05f, 0f, 0.55f);
                foreach (var r in rings) r.phase += r.rate * dt;
                c.progress = sep / 0.5f * 0.15f; c.purity = 0f;
                if (c.voice != null) { c.voice.error = 1f; c.voice.tremolo = rings[0].rate * 2f; }
                Draw(c, 1f);
                return CalResult.Running;
            }

            var ring = rings[active];
            CalResult res = CalResult.Running;

            if (c.special == CalSpecial.Join)
            {
                // no standard: the hands stay cupped, it moves by itself and the mouse only sways it
                ring.rate = Std * (1f + c.roughness * 0.6f * Mathf.Sin(c.time * 0.37f + 1f)) + Mathf.Sin(c.time * 1.3f) * 0.3f;
                ring.phase += ring.rate * dt;
                gap = Mathf.MoveTowards(gap, 0.7f, dt);
                blob += c.mouse * 0.004f;
                blob = Vector2.Lerp(blob, new Vector2(Mathf.Sin(c.time * 1.7f) * 0.3f, Mathf.Sin(c.time * 2.3f) * 0.25f), dt * 1.5f);
                trail.Add(blob); if (trail.Count > 70) trail.RemoveAt(0);
                c.purity = 1f; c.failMeter = 0f;
                c.progress = c.time / JoinSeconds;
                if (c.progress >= 1f) res = CalResult.Success;
                if (c.voice != null) { c.voice.error = 0.15f; c.voice.tremolo = ring.rate * 2f; }
                Draw(c, 0f);
                return res;
            }

            // ---- the rhythm: it wanders, the mouse pulls it back ----
            float drift = (Mathf.PerlinNoise(c.time * 0.5f, 3.3f + active) - 0.5f) * c.roughness * 0.35f;
            if (c.moving) drift += Mathf.Sin(c.time * 5.5f) * 0.06f;      // bounces with the steps
            ring.rate = Mathf.Clamp(ring.rate + drift * dt + c.mouse.x * T.tuneGain, 0.3f, 2.4f);
            foreach (var r in rings) r.phase += r.rate * dt;
            float e = Mathf.Abs(ring.rate - Std) / Std;

            switch (c.special)
            {
                case CalSpecial.Impossible:
                    // every time it is about to match it jumps away
                    jumpCool -= dt;
                    if (e < T.alignTolerance * 2.5f && jumpCool <= 0f) { ring.rate = Std * (1f + (Rnd(c, 0, 1) < 0.5f ? -1 : 1) * Rnd(c, 0.3f, 0.6f)); jumpCool = 0.4f; }
                    ring.rate += (Mathf.PerlinNoise(c.time * 3f, 1f) - 0.5f) * 3f * dt;
                    e = Mathf.Abs(ring.rate - Std) / Std;
                    break;
                case CalSpecial.Wind:
                    if (laughAt >= 0f) ring.rate += (Mathf.PerlinNoise(c.time, 9f) - 0.5f) * 2f * dt;      // nothing lines up any more
                    else ring.rate = Mathf.MoveTowards(ring.rate, Std, dt * 0.06f);                         // it almost tunes itself
                    e = Mathf.Abs(ring.rate - Std) / Std;
                    break;
            }

            // ---- the hands ----
            float floor = Floor(e);
            float safe = Mathf.Max(1f, T.safeCloseSpeed);                           // mouse units per second
            float mouseSpeed = c.mouse.y / Mathf.Max(dt, 1e-4f);                     // + = closing
            closeSpeed = Mathf.Lerp(closeSpeed, mouseSpeed, 1f - Mathf.Exp(-dt / 0.25f));
            float move = c.mouse.y;
            // closed hands stay closed: a tremble does not open them, only a deliberate pull apart does
            if (gap <= ClosedGap && move < 0f && closeSpeed > -safe * 0.6f) move = 0f;
            float want = gap - move / (safe * Mathf.Max(0.2f, c.closeSeconds));
            if (c.special == CalSpecial.Wind && laughAt < 0f) want -= dt * 0.5f / Mathf.Max(0.2f, c.closeSeconds);   // easy: they nearly close by themselves
            bool atFloor = want <= floor + 0.005f;
            gap = Mathf.Clamp(want, floor, 1f);
            if (gap < floor) gap = Mathf.MoveTowards(gap, floor, dt * 1.5f);

            // squeezed: too fast anywhere, or forcing them shut on a swollen sound
            bool tooFast = closeSpeed > safe * T.squeezeSpeedFactor;
            bool forcing = atFloor && floor > 0.02f && closeSpeed > safe * 1.4f;
            squeeze = tooFast || forcing ? squeeze + dt : Mathf.Max(0f, squeeze - dt * 2f);
            bool squeezedOut = squeeze > T.squeezeSeconds;

            switch (c.special)
            {
                case CalSpecial.Impossible:
                    escapeCool -= dt;
                    if ((gap < 0.3f || squeezedOut) && escapeCool <= 0f) Pop(0.65f, 0.6f);     // out between the fingers, again and again
                    c.progress = c.time / ImpossibleSeconds;
                    c.failMeter = 0f;
                    if (c.time >= ImpossibleSeconds) res = CalResult.Done;
                    break;
                case CalSpecial.Wind:
                    if (laughAt < 0f && gap < T.windScatterGap)
                    {
                        // her laugh: the standard scatters and his hands come apart a little (J05)
                        laughAt = c.time; c.laughed = true; c.Laugh?.Invoke();
                        forcedFloor = 0.38f; Pop(0.45f, 0f);
                    }
                    if (squeezedOut) Pop(Mathf.Max(gap, 0.5f), 0f);
                    c.progress = 1f - gap;
                    c.failMeter = 0f;
                    if (c.time > WindAutoRelease) res = CalResult.Done;
                    break;
                default:
                    if (squeezedOut)
                    {
                        if (c.cannotFail) Pop(0.8f, 0f);        // the first sound is where you learn: it only jumps back
                        else res = CalResult.Fail;
                    }
                    bool closed = gap <= ClosedGap;
                    bool aligned = e < T.alignTolerance;
                    if (closed && aligned) ring.hold += dt; else ring.hold = Mathf.Max(0f, ring.hold - dt * 1.5f);
                    if (ring.hold >= c.holdSeconds)
                    {
                        ring.done = true;
                        if (active + 1 < rings.Count) { active++; gap = 1f; closeSpeed = 0f; squeeze = 0f; }   // the hands open for the second one
                        else res = CalResult.Success;
                    }
                    c.failMeter = Mathf.Clamp01(squeeze / T.squeezeSeconds);
                    float per = 0f;
                    foreach (var r in rings) per += r.done ? 1f : 0.5f * (1f - gap) * (r == ring ? 1f : 0f) + 0.5f * Mathf.Clamp01(r.hold / Mathf.Max(0.01f, c.holdSeconds));
                    c.progress = (c.overlap ? 0.15f : 0f) + per / rings.Count * (c.overlap ? 0.85f : 1f);
                    break;
            }

            c.purity = Mathf.Clamp01(1f - e / 0.4f) * Mathf.Clamp01(1f - squeeze / T.squeezeSeconds);
            if (c.voice != null)
            {
                c.voice.error = Mathf.Clamp01(e * 3f + squeeze / T.squeezeSeconds * 0.6f);
                c.voice.tremolo = ring.rate * 2f;
                c.voice.hz = c.source != null ? c.source.toneHz * (1f + (ring.rate - Std) * 0.08f) : c.voice.hz;
            }
            Draw(c, e);
            return res;
        }

        /// <summary>The sound slips out and the hands spring apart.</summary>
        void Pop(float toGap, float cool)
        {
            gap = Mathf.Max(gap, toGap); closeSpeed = 0f; squeeze = 0f; escapeCool = cool; popped = 0.35f;
            blob = new Vector2(Random.Range(-0.5f, 0.5f), Random.Range(0.25f, 0.55f));
        }

        public override Vector2 BotAim(CalContext c, float dt, out bool lmb)
        {
            lmb = false;
            if (rings.Count == 0 || c.special == CalSpecial.Summit || c.special == CalSpecial.Join) return Vector2.zero;
            if (c.overlap && sep < 0.5f) return new Vector2((((int)(c.time * 60f)) % 2 == 0 ? 1 : -1) * 4f, 0);   // drag them apart
            var ring = rings[active];
            float e = Mathf.Abs(ring.rate - Std) / Std;
            float x = (Std - ring.rate) / T.tuneGain;
            // close at two thirds of the safe speed, and only while the sound leaves room
            float y = gap > Floor(e) + 0.04f && e < T.alignTolerance * 1.5f ? T.safeCloseSpeed * 0.66f * dt : 0f;
            return new Vector2(x, y);
        }

        static float Pulse(float phase) => Mathf.Pow(0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f), 2f);

        void DrawHands(CalContext c, float cx, float g, Color col)
        {
            float hx = 0.14f + g * 0.75f;
            for (int side = -1; side <= 1; side += 2)
            {
                tmp.Clear();
                for (int i = 0; i <= 12; i++)
                {
                    float a = -0.9f + i / 12f * 1.8f;
                    tmp.Add(new Vector2(cx + side * (hx + Mathf.Cos(a) * 0.12f - 0.12f), Mathf.Sin(a) * 0.45f));
                }
                c.draw.Polyline(tmp, 0.05f, col);
            }
        }

        void Draw(CalContext c, float e)
        {
            var d = c.draw;
            Color hand = new Color(0.75f, 0.68f, 0.6f, 0.8f);
            if (squeeze > 0f) hand = Color.Lerp(hand, new Color(1f, 0.45f, 0.3f, 0.9f), Mathf.Clamp01(squeeze / T.squeezeSeconds));

            bool separating = c.overlap && sep < 0.5f;
            for (int i = 0; i < rings.Count; i++)
            {
                var r = rings[i];
                bool isActive = i == active && !separating;
                float cx = c.overlap ? (i == 0 ? -sep : sep) : 0f;
                float re = r.done ? 0f : Mathf.Abs(r.rate - Std) / Std;
                // the ring fills the room the hands leave: big and rough off the beat, small and bright on it
                float room = isActive ? Mathf.Max(gap, ClosedGap) : 0.5f;
                float rad = 0.07f + 0.3f * room + 0.05f * Pulse(r.phase);
                float width = 0.035f + Mathf.Clamp01(re * 2f) * 0.1f;
                float fuzz = Mathf.Clamp01(re * 2.5f) * 0.3f;
                Color col = Color.Lerp(Cold * 0.55f, Cold * 1.3f, 1f - Mathf.Clamp01(re * 3f));
                if (c.special == CalSpecial.Impossible) col = Color.Lerp(col, Warm, 0.6f);
                if (i == 1 && c.overlap) col = Color.Lerp(col, new Color(1f, 0.92f, 0.8f), 0.5f);
                if (!isActive && !r.done && c.overlap && !separating) col *= 0.45f;
                Vector2 at = new Vector2(cx, 0f) + (isActive ? blob * popped / 0.35f : Vector2.zero);
                if (c.special == CalSpecial.Join) at = blob;
                d.Ring(at, rad, width, col, fuzz, c.time * 3f + i);
                // while it is closed and on the beat a warm light fills it: keep it there until it is full
                if (isActive && r.hold > 0f && c.special == CalSpecial.Normal)
                    d.Ring(at, Mathf.Max(0.015f, rad * Mathf.Clamp01(r.hold / Mathf.Max(0.01f, c.holdSeconds))), 0.045f, Warm);
                if (isActive || (separating && i == 0)) DrawHands(c, separating ? 0f : cx, separating ? Mathf.Max(gap, sep + 0.3f) : gap, hand);
            }

            if (c.special == CalSpecial.Join)
            {
                if (trail.Count > 1) d.Polyline(trail, 0.03f, Warm * 0.8f);
                return;
            }
            // the standard: a steady dot. The wind's scatters when she laughs.
            Vector2 dotPos = new Vector2(1.05f, 0.75f);
            if (c.special == CalSpecial.Wind && laughAt >= 0f)
            {
                float u = c.time - laughAt;
                for (int k = 0; k < 7; k++)
                {
                    float ang = k * 0.9f;
                    d.Dot(dotPos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * u * 0.5f, 0.05f, Warm * Mathf.Clamp01(1f - u * 0.5f));
                }
            }
            else
            {
                float b = Pulse(stdPhase);
                d.Dot(dotPos, 0.09f + 0.07f * b, Cold * (0.5f + 0.9f * b));
            }
        }

        void DrawSummit(CalContext c)
        {
            // closed hands, and in them every sound he ever collected, in order
            DrawHands(c, 0f, 0f, new Color(0.75f, 0.68f, 0.6f, 0.8f));
            int n = c.allSounds != null ? c.allSounds.Count : 6;
            for (int i = 0; i < n; i++)
            {
                Color col = c.allSounds != null ? (c.allSounds[i].river ? Warm : c.allSounds[i].color) : Cold;
                c.draw.Ring(Vector2.zero, 0.12f + i * (0.7f / Mathf.Max(1, n)), 0.025f, col * (0.7f + 0.3f * Mathf.Sin(c.time * 2f - i * 0.5f)));
            }
        }
    }
}
