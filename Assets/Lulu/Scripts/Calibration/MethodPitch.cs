using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Prototype H · pitch (appendix A). While holding, Lulu hums. Mouse up/down changes the hum's pitch.
    /// When it meets the sound's pitch the beating stops and the two fringed ripples merge into one; hold it.
    /// The interference fringes are the visual aid for players who cannot hear the beating.
    /// </summary>
    public class MethodPitch : CalibrationMethod
    {
        public override string Name => "H · Pitch";
        public override string Hint => "Mouse up/down changes Lulu's hum. Match the sound until the beating stops. Hold.";

        const float TolCents = 18f;
        const float FailOff = 6f;

        float hum, offTime, jumpCool, laughAt = -1, lastTarget;
        readonly List<float> targets = new List<float>();
        readonly List<float> holds = new List<float>();
        int active;
        readonly List<Vector2> tmp = new List<Vector2>();

        public override void Begin(CalContext c)
        {
            targets.Clear(); holds.Clear();
            int n = c.overlap ? 2 : 1;
            for (int i = 0; i < n; i++) { float s = (Rnd(c, 0, 1) < 0.5f ? -1 : 1) * Rnd(c, 2.5f, 5.5f); targets.Add(s); holds.Add(0f); }
            hum = 0f; offTime = 0f; active = 0; jumpCool = 0; laughAt = -1;
        }

        public override CalResult Tick(CalContext c, float dt)
        {
            if (c.special == CalSpecial.Summit) { if (c.voice != null) { c.voice.humLevel = 0.6f; c.voice.humHz = c.voice.hz; } return SummitTick(c, dt, DrawSummit); }
            hum = Mathf.Clamp(hum + c.mouse.y * 0.03f, -12f, 12f);
            float s = targets[active];
            if (c.moving) s += Mathf.Sin(c.time * 0.9f) * 0.6f * c.roughness;
            s += (Mathf.PerlinNoise(c.time * 0.4f, 5f) - 0.5f) * c.roughness * 0.8f;
            if (c.special == CalSpecial.Join) s = (Theme.Note((int)(c.time / 0.6f)) - Theme.Note(0)) * 0.6f;
            lastTarget = s;
            float cents = (hum - s) * 100f;
            if (c.special == CalSpecial.Wind && laughAt >= 0) cents = Mathf.Max(Mathf.Abs(cents), 150f + 60f * Mathf.Sin(c.time * 3f));
            float ac = Mathf.Abs(cents);
            CalResult res = CalResult.Running;

            switch (c.special)
            {
                case CalSpecial.Impossible:
                    jumpCool -= dt;
                    if (ac < 40f && jumpCool <= 0f) { targets[active] = hum + (Rnd(c, 0, 1) < 0.5f ? -1 : 1) * Rnd(c, 2f, 4f); jumpCool = 0.5f; }
                    targets[active] += (Mathf.PerlinNoise(c.time * 2f, 2f) - 0.5f) * 4f * dt;
                    c.progress = c.time / ImpossibleSeconds;
                    if (c.time >= ImpossibleSeconds) res = CalResult.Done;
                    break;
                case CalSpecial.Join:
                    c.progress = c.time / JoinSeconds;
                    if (c.progress >= 1f) res = CalResult.Success;
                    break;
                case CalSpecial.Wind:
                    if (laughAt < 0 && ac < 30f) { laughAt = c.time; c.laughed = true; c.Laugh?.Invoke(); }
                    if (c.time > WindAutoRelease) res = CalResult.Done;
                    break;
                default:
                    // only clearly off counts towards breaking (a near miss just does not progress)
                    if (ac < TolCents) holds[active] += dt; else { holds[active] = Mathf.Max(0, holds[active] - dt * 1.5f); if (ac > TolCents * 3f) offTime += dt; }
                    if (holds[active] >= c.holdSeconds)
                    {
                        if (active + 1 < targets.Count) active++;
                        else res = CalResult.Success;
                    }
                    c.failMeter = offTime / FailOff;
                    if (offTime >= FailOff) res = CalResult.Fail;
                    float fr = 0f; for (int i = 0; i < holds.Count; i++) fr += i < active ? 1f : Mathf.Clamp01(holds[i] / c.holdSeconds);
                    c.progress = fr / holds.Count;
                    break;
            }

            c.purity = Mathf.Clamp01(1f - ac / 300f);
            if (c.voice != null)
            {
                c.voice.hz = c.source.toneHz * Mathf.Pow(2f, s / 12f);
                c.voice.humHz = c.source.toneHz * Mathf.Pow(2f, hum / 12f);
                c.voice.humLevel = 0.9f;
                c.voice.error = 0.1f;
                c.voice.hoarse = Mathf.Clamp01(c.failMeter * c.failMeter);
                c.voice.tremolo = 0f;
            }
            Draw(c, cents);
            return res;
        }

        public override Vector2 BotAim(CalContext c, float dt, out bool lmb)
        {
            lmb = false;
            return new Vector2(0, (lastTarget - hum) / 0.03f);
        }

        void Draw(CalContext c, float cents)
        {
            var d = c.draw;
            float ac = Mathf.Abs(cents);
            float merge = Mathf.Clamp01(1f - ac / 250f);
            Vector2 a = new Vector2(-0.45f * (1f - merge), 0), b = new Vector2(0.45f * (1f - merge), 0);
            for (int i = 0; i < 3; i++)
            {
                float rr = Mathf.Repeat(c.time * 0.5f + i / 3f, 1f) * 0.55f + 0.08f;
                d.Ring(a, rr, 0.03f, Cold * (1f - rr) * 0.9f);
                d.Ring(b, rr, 0.03f, Warm * (1f - rr) * 0.9f);
            }
            // interference fringes: as many as the mistuning, gone when matched
            int fringes = Mathf.Clamp(Mathf.RoundToInt(ac / 25f), 0, 12);
            float drift = c.time * Mathf.Clamp(ac / 100f, 0.2f, 4f);
            for (int k = 0; k < fringes; k++)
            {
                float x = -0.8f + Mathf.Repeat(k / (float)Mathf.Max(1, fringes) + drift * 0.1f, 1f) * 1.6f;
                d.Segment(new Vector2(x, -0.7f), new Vector2(x, -0.55f), 0.03f, Dim);
            }
            // pitch bars: where the hum is vs where the sound is
            float hy = Mathf.Clamp(hum / 8f, -1, 1) * 0.6f;
            float sy = Mathf.Clamp((hum - cents / 100f) / 8f, -1, 1) * 0.6f;
            d.Segment(new Vector2(1.0f, sy), new Vector2(1.15f, sy), 0.05f, Cold);
            d.Segment(new Vector2(0.95f, hy), new Vector2(1.2f, hy), 0.03f, Warm);
            if (c.overlap)
                for (int i = 0; i < targets.Count; i++)
                    d.Dot(new Vector2(-1.1f, 0.3f - i * 0.2f), 0.05f, i < active ? Cold * 1.3f : (i == active ? Warm : Dim));
        }

        void DrawSummit(CalContext c)
        {
            int n = c.allSounds != null ? c.allSounds.Count : 6;
            for (int i = 0; i < n; i++)
            {
                float rr = Mathf.Repeat(c.time * 0.3f + i / (float)Mathf.Max(1, n), 1f) * 0.8f + 0.05f;
                Color col = c.allSounds != null ? (c.allSounds[i].river ? Warm : c.allSounds[i].color) : Cold;
                c.draw.Ring(Vector2.zero, rr, 0.03f, col * (1f - rr * 0.8f));
            }
        }
    }
}
