using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Prototype F · closing the hands (appendix A). Mouse up/down sets the gap between the hands; the sound
    /// trembles between them. Close slowly: too fast and it is squeezed out through the fingers, too slow and
    /// it drifts away. Fully closed and it is calibrated. Closest to the text's "双手合拢".
    /// </summary>
    public class MethodClose : CalibrationMethod
    {
        public override string Name => "F · Close";
        public override string Hint => "Move the mouse forward slowly to close the hands around the sound.";

        float gap, gapPrev, speed, fastTime, idleTime, closedTime, sep, floor, escapeCool, laughAt = -1;
        float vmax;
        Vector2 blob, blob2;
        readonly List<Vector2> trail = new List<Vector2>();
        readonly List<Vector2> tmp = new List<Vector2>();

        public override void Begin(CalContext c)
        {
            gap = 1f; gapPrev = 1f; speed = 0; fastTime = 0; idleTime = 0; closedTime = 0; sep = 0; floor = 0; escapeCool = 0; laughAt = -1;
            vmax = 1f / Mathf.Max(0.6f, c.holdSeconds * (c.overlap ? 1.6f : 1.1f));
            blob = Vector2.zero; blob2 = Vector2.zero; trail.Clear();
        }

        public override CalResult Tick(CalContext c, float dt)
        {
            if (c.special == CalSpecial.Summit) { gap = 0f; return SummitTick(c, dt, DrawSummit); }
            CalResult res = CalResult.Running;

            if (c.overlap && sep < 0.5f)
            {
                sep = Mathf.Clamp(sep + Mathf.Abs(c.mouse.x) * 0.012f - dt * 0.05f, 0, 0.55f);
                Jiggle(c, dt, 1f);
                c.progress = sep / 0.5f * 0.2f;
                if (c.voice != null) c.voice.error = 1f;
                Draw(c);
                return res;
            }

            if (c.special != CalSpecial.Join)
                gap = Mathf.Clamp(gap - c.mouse.y * 0.006f, floor, 1f);
            float inst = (gapPrev - gap) / Mathf.Max(dt, 1e-4f);
            speed = Mathf.Lerp(speed, inst, 1f - Mathf.Exp(-dt * 8f));
            gapPrev = gap;

            switch (c.special)
            {
                case CalSpecial.Impossible:
                    escapeCool -= dt;
                    if (gap < 0.3f && escapeCool <= 0f) { gap = gapPrev = 0.65f; escapeCool = 0.6f; blob = new Vector2(Rnd(c, -0.6f, 0.6f), Rnd(c, 0.3f, 0.6f)); }
                    c.progress = c.time / ImpossibleSeconds;
                    if (c.time >= ImpossibleSeconds) res = CalResult.Done;
                    Jiggle(c, dt, 1.5f);
                    break;
                case CalSpecial.Join:
                    // the hands stay open; it moves on its own and the mouse only sways it
                    gap = Mathf.MoveTowards(gap, 0.75f, dt);
                    blob += new Vector2(c.mouse.x, c.mouse.y) * 0.004f;
                    blob = Vector2.Lerp(blob, new Vector2(Mathf.Sin(c.time * 1.7f) * 0.35f, Mathf.Sin(c.time * 2.3f) * 0.3f), dt * 1.5f);
                    trail.Add(blob); if (trail.Count > 70) trail.RemoveAt(0);
                    c.purity = 1f;
                    c.progress = c.time / JoinSeconds;
                    if (c.progress >= 1f) res = CalResult.Success;
                    break;
                case CalSpecial.Wind:
                    if (laughAt < 0 && gap < 0.2f) { laughAt = c.time; c.laughed = true; c.Laugh?.Invoke(); gap = gapPrev = 0.45f; floor = 0.38f; }
                    Jiggle(c, dt, laughAt >= 0 ? 1.2f : 0.4f);
                    if (c.time > WindAutoRelease) res = CalResult.Done;
                    c.progress = 1f - gap;
                    break;
                default:
                    if (speed > vmax * 1.7f) fastTime += dt; else fastTime = Mathf.Max(0, fastTime - dt * 2f);
                    if (speed < vmax * 0.12f && gap < 0.95f && gap > 0.05f) idleTime += dt; else idleTime = Mathf.Max(0, idleTime - dt * 2f);
                    Jiggle(c, dt, 0.3f + gap * 0.7f + Mathf.Clamp01(fastTime * 3f));
                    if (fastTime > 0.25f) res = CalResult.Fail;          // squeezed out
                    if (idleTime > 5f) res = CalResult.Fail;            // drifted away
                    if (gap <= 0.04f) { closedTime += dt; if (closedTime > 0.4f) res = CalResult.Success; }
                    else closedTime = 0f;
                    c.failMeter = Mathf.Max(fastTime / 0.25f, idleTime / 5f);
                    c.progress = (c.overlap ? 0.2f : 0f) + (1f - gap) * (c.overlap ? 0.8f : 1f);
                    break;
            }

            c.purity = c.special == CalSpecial.Join ? 1f : Mathf.Clamp01((1f - gap) * (1f - Mathf.Clamp01(fastTime * 4f)));
            if (c.voice != null)
            {
                c.voice.error = c.special == CalSpecial.Join ? 0.15f : Mathf.Clamp01(gap * 0.9f + fastTime * 3f);
                c.voice.tremolo = 2f + gap * 5f;
            }
            Draw(c);
            return res;
        }

        public override Vector2 BotAim(CalContext c, float dt, out bool lmb)
        {
            lmb = false;
            if (c.overlap && sep < 0.5f) return new Vector2((((int)(c.time * 60f)) % 2 == 0 ? 1 : -1) * 4f, 0);
            // close at a steady three quarters of the fastest safe speed
            return new Vector2(0, vmax * 0.75f * dt / 0.006f);
        }

        void Jiggle(CalContext c, float dt, float amount)
        {
            float room = 0.1f + gap * 0.6f;
            Vector2 n = new Vector2(Mathf.PerlinNoise(c.time * 3f, 1.1f) - 0.5f, Mathf.PerlinNoise(1.7f, c.time * 3f) - 0.5f);
            Vector2 goal = n * room * amount * (0.6f + c.roughness);
            blob = Vector2.Lerp(blob, goal, dt * 6f);
            blob2 = Vector2.Lerp(blob2, -goal * 0.8f, dt * 6f);
        }

        void DrawHands(CalContext c, float cx, float g, Color col)
        {
            float hx = 0.12f + g * 0.75f;
            tmp.Clear();
            for (int i = 0; i <= 12; i++) { float a = -0.9f + i / 12f * 1.8f; tmp.Add(new Vector2(cx - hx - Mathf.Cos(a) * 0.12f + 0.12f, Mathf.Sin(a) * 0.45f)); }
            c.draw.Polyline(tmp, 0.05f, col);
            tmp.Clear();
            for (int i = 0; i <= 12; i++) { float a = -0.9f + i / 12f * 1.8f; tmp.Add(new Vector2(cx + hx + Mathf.Cos(a) * 0.12f - 0.12f, Mathf.Sin(a) * 0.45f)); }
            c.draw.Polyline(tmp, 0.05f, col);
        }

        void Draw(CalContext c)
        {
            var d = c.draw;
            Color hand = new Color(0.75f, 0.68f, 0.6f, 0.8f);
            float e = 1f - c.purity;
            if (c.overlap)
            {
                float s = sep;
                DrawHands(c, 0f, Mathf.Max(gap, s + 0.1f), hand);
                d.Ring(blob + new Vector2(-s, 0), 0.1f + 0.04f * Mathf.Sin(c.time * 7f), 0.05f, Cold * (0.6f + 0.6f * c.purity), e * 0.3f, c.time * 4f);
                d.Ring(blob2 + new Vector2(s, 0), 0.1f + 0.04f * Mathf.Sin(c.time * 5f), 0.05f, new Color(1f, 0.92f, 0.8f) * (0.6f + 0.6f * c.purity), e * 0.3f, c.time * 5f);
                return;
            }
            DrawHands(c, 0f, gap, hand);
            Color col = c.special == CalSpecial.Impossible ? Warm : Cold;
            float r = 0.1f + 0.05f * Mathf.Sin(c.time * (3f + e * 9f));
            d.Ring(blob, r, 0.04f + e * 0.06f, col * (0.6f + 0.7f * c.purity), e * 0.3f, c.time * 4f);
            if (c.special == CalSpecial.Join && trail.Count > 1) d.Polyline(trail, 0.03f, Warm * 0.8f);
        }

        void DrawSummit(CalContext c)
        {
            DrawHands(c, 0f, 0f, new Color(0.75f, 0.68f, 0.6f, 0.8f));
            int n = c.allSounds != null ? c.allSounds.Count : 6;
            for (int i = 0; i < n; i++)
            {
                float a = c.time * 0.8f + i * Mathf.PI * 2f / Mathf.Max(1, n);
                Color col = c.allSounds != null ? (c.allSounds[i].river ? Warm : c.allSounds[i].color) : Cold;
                c.draw.Dot(new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.08f, 0.05f, col);
            }
        }
    }
}
