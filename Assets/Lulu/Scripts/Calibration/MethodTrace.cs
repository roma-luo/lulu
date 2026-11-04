using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Prototype C · tracing the line (0.4). A messy waveform floats above the palms. Hold LMB and follow
    /// it left to right with the mouse; what you have traced is pulled straight. Finish the whole line
    /// without straying too long and the sound is calibrated. The straighter, the purer.
    /// </summary>
    public class MethodTrace : CalibrationMethod
    {
        public override string Name => "C · Trace";
        public override string Hint => "Hold LMB and follow the line left to right with the mouse.";

        const float MaxSpeed = 0.55f;  // palm units per second the trace can advance
        const float FailOff = 1.5f;    // seconds off the line → it snaps (C07)
        const float Window = 1.9f;     // palm units visible at once

        float length, traced, offTime, tol, seed, springBack, laughAt = -1;
        Vector2 cursor;
        int stage; // overlap: 0 braid to the fork, 1 upper strand, 2 lower strand
        float fork;
        readonly List<Vector2> pts = new List<Vector2>(200);
        readonly List<Vector2> done = new List<Vector2>(200);
        float sumDev; int devN;

        public override void Begin(CalContext c)
        {
            length = Mathf.Max(1.6f, c.waveLength * 4f);
            traced = 0f; offTime = 0f; stage = 0; springBack = 0f; laughAt = -1; sumDev = 0; devN = 0;
            tol = 0.13f + (1f - c.roughness) * 0.05f;
            if (c.special == CalSpecial.Join) tol = 0.5f;
            seed = Rnd(c, 0f, 100f);
            fork = length * 0.22f;
            cursor = new Vector2(-0.95f, Wave(c, 0f, 0));
        }

        /// <summary>The raw shape of the sound at distance x along the line.</summary>
        float Wave(CalContext c, float x, int strand)
        {
            float rough = c.special == CalSpecial.Wind ? 0.25f : c.roughness;
            float roll = c.moving ? c.time * 0.35f : 0f;      // a moving sound rolls forward
            float u = x + roll;
            float w = Mathf.Sin(u * 5.1f + seed) * 0.22f + Mathf.Sin(u * 11.3f + seed * 2f) * 0.12f * rough
                    + (Mathf.PerlinNoise(u * 2.2f, seed) - 0.5f) * 0.6f * rough;
            if (c.kind() == SoundKind.Pages) w += Mathf.Pow(Mathf.Abs(Mathf.Sin(u * (3f + Mathf.Sin(u * 0.7f) * 1.3f))), 18f) * 0.45f; // uneven page turns
            w *= 0.6f + rough;
            if (c.overlap)
            {
                float braid = Mathf.Sin(u * 9f) * 0.18f;
                if (x < fork) return w * 0.5f + (strand == 0 ? braid : -braid);
                float split = Mathf.Clamp01((x - fork) / 0.3f) * 0.38f;
                return w * 0.6f + (strand == 0 ? split : -split) + (strand == 0 ? braid : -braid) * (1f - Mathf.Clamp01((x - fork) / 0.3f));
            }
            return w;
        }

        int Strand => stage == 2 ? 1 : 0;

        public override CalResult Tick(CalContext c, float dt)
        {
            if (c.special == CalSpecial.Summit) return SummitTick(c, dt, DrawSummit);
            // the virtual pen
            cursor += new Vector2(c.mouse.x, c.mouse.y) * 0.012f;
            float viewStart = Mathf.Max(0f, Mathf.Min(traced - Window * 0.35f, length - Window));
            float cx = viewStart + (cursor.x + 0.95f) / 1.9f * Window;
            float target = Wave(c, Mathf.Clamp(cx, 0, length), Strand);
            float stageEnd = (c.overlap && stage == 0) ? fork : length;
            float cap = (c.special == CalSpecial.Wind && laughAt >= 0) ? length * 0.8f : stageEnd;

            float dev = Mathf.Abs(cursor.y - target);
            bool tracing = c.lmbHeld && cx >= traced - 0.12f && cx <= traced + 0.25f;
            if (tracing)
            {
                if (dev <= tol)
                {
                    traced = Mathf.Min(Mathf.Max(traced, Mathf.Min(cx, traced + MaxSpeed * dt)), cap);
                    offTime = Mathf.Max(0f, offTime - dt * 2f);
                    sumDev += dev; devN++;
                }
                else if (c.special != CalSpecial.Join) offTime += dt;
            }
            else offTime = Mathf.Max(0f, offTime - dt);

            c.purity = devN > 0 ? Mathf.Clamp01(1f - (sumDev / devN) / tol) : 0f;
            c.failMeter = offTime / FailOff;
            CalResult res = CalResult.Running;

            switch (c.special)
            {
                case CalSpecial.Impossible:
                    springBack += dt;
                    if (springBack > 0.25f) { traced = Mathf.Max(0f, traced - MaxSpeed * 1.4f * dt); }
                    c.progress = c.time / ImpossibleSeconds;
                    if (c.time >= ImpossibleSeconds) res = CalResult.Done;
                    offTime = 0f;
                    break;
                case CalSpecial.Join:
                    c.progress = traced / length;
                    if (traced >= length - 0.01f) res = CalResult.Success;
                    break;
                case CalSpecial.Wind:
                    if (laughAt < 0 && traced >= length * 0.78f) { laughAt = c.time; c.laughed = true; c.Laugh?.Invoke(); }
                    if (laughAt >= 0) { traced = Mathf.MoveTowards(traced, length * 0.5f, dt * 0.5f); }
                    offTime = 0f;
                    if (c.time > WindAutoRelease) res = CalResult.Done;
                    break;
                default:
                    if (offTime >= FailOff) res = CalResult.Fail;
                    if (traced >= stageEnd - 0.01f)
                    {
                        if (c.overlap && stage == 0) { stage = 1; }
                        else if (c.overlap && stage == 1) { stage = 2; traced = fork; cursor = new Vector2(cursor.x, Wave(c, fork, 1)); }
                        else res = CalResult.Success;
                    }
                    float total = c.overlap ? fork + (length - fork) * 2f : length;
                    float doneLen = c.overlap ? (stage == 0 ? traced : stage == 1 ? traced : (length - fork) + traced) : traced;
                    c.progress = Mathf.Clamp01(doneLen / total);
                    break;
            }

            if (c.voice != null)
            {
                float e = c.special == CalSpecial.Join ? 0.15f : Mathf.Clamp01(dev / (tol * 3f));
                if (!c.lmbHeld) e = Mathf.Max(e, 0.6f);
                c.voice.error = Mathf.Lerp(e, 0f, c.progress * 0.6f);
                c.voice.tremolo = 3f;
            }
            Draw(c, viewStart);
            return res;
        }

        public override Vector2 BotAim(CalContext c, float dt, out bool lmb)
        {
            lmb = true;
            float viewStart = Mathf.Max(0f, Mathf.Min(traced - Window * 0.35f, length - Window));
            float wantCx = Mathf.Min(length, traced + 0.08f);
            float wantX = (wantCx - viewStart) / Window * 1.9f - 0.95f;
            float wantY = Wave(c, wantCx, Strand);
            return new Vector2((wantX - cursor.x) / 0.012f, (wantY - cursor.y) / 0.012f);
        }

        void Draw(CalContext c, float viewStart)
        {
            var d = c.draw;
            int strands = c.overlap ? 2 : 1;
            for (int s = 0; s < strands; s++)
            {
                pts.Clear(); done.Clear();
                for (int i = 0; i <= 80; i++)
                {
                    float x = viewStart + i / 80f * Window;
                    if (x > length) break;
                    float px = -0.95f + i / 80f * 1.9f;
                    float y = Wave(c, x, s);
                    bool isTraced = c.special != CalSpecial.Join && x <= traced && (!c.overlap || (s == Strand) || x <= fork || (stage == 2 && s == 0));
                    if (isTraced) { float flat = Mathf.Clamp01((traced - x) / 0.15f); y = Mathf.Lerp(y, c.overlap && x > fork ? (s == 0 ? 0.38f : -0.38f) : 0f, flat); done.Add(new Vector2(px, y - 0.1f)); }
                    else pts.Add(new Vector2(px, y - 0.1f));
                }
                Color raw = c.special == CalSpecial.Impossible ? Warm * 0.8f : Cold * 0.55f;
                if (c.overlap && stage > 0 && s != Strand) raw *= 0.5f;
                if (pts.Count > 1) d.Polyline(pts, 0.04f + (1f - c.purity) * 0.02f, raw);
                if (done.Count > 1) d.Polyline(done, 0.03f, c.special == CalSpecial.Join ? Warm : Cold * 1.3f);
            }
            if (c.overlap && stage == 0)
            {
                float fx = -0.95f + (fork - viewStart) / Window * 1.9f;
                if (fx > -1f && fx < 1f) d.Dot(new Vector2(fx, Wave(c, fork, 0) - 0.1f), 0.07f, Warm * 0.7f);
            }
            d.Dot(cursor + new Vector2(0, -0.1f), c.lmbHeld ? 0.07f : 0.05f, c.lmbHeld ? Cold * 1.4f : Dim);
        }

        void DrawSummit(CalContext c)
        {
            var d = c.draw;
            int n = c.allSounds != null ? Mathf.Max(1, c.allSounds.Count) : 6;
            for (int i = 0; i < n; i++)
            {
                pts.Clear();
                for (int k = 0; k <= 10; k++)
                {
                    float x = -0.95f + (i + k / 10f) / n * 1.9f;
                    pts.Add(new Vector2(x, Mathf.Sin(x * 3f + c.time) * 0.05f));
                }
                Color col = c.allSounds != null && i < c.allSounds.Count ? (c.allSounds[i].river ? Warm : c.allSounds[i].color) : Cold;
                d.Polyline(pts, 0.04f, col * (0.8f + 0.2f * Mathf.Sin(c.time * 2f - i)));
            }
        }
    }

    static class CalContextExt
    {
        public static SoundKind kind(this CalContext c) => c.source != null ? c.source.kind : SoundKind.None;
    }
}
