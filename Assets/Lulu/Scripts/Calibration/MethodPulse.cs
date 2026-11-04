using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Prototype A · slow tuning (0.4). A ring pulses with the sound's own wandering rhythm; a steady dot to
    /// the side is the standard. Mouse left/right changes the ring's speed. Hold it on the dot to finish.
    /// Aligned: the ring is thin and bright and the string is pure. Off: thick, fuzzy, distorted.
    /// </summary>
    public class MethodPulse : CalibrationMethod
    {
        public override string Name => "A · Pulse";
        public override string Hint => "Move the mouse left/right until the ring turns thin and bright. Keep it there until the light fills it.";

        const float Std = 1f;      // the standard, pulses per second
        const float Tol = 0.07f;   // relative error counted as aligned
        const float FailOff = 6f;  // seconds off in total → the ring breaks (C07)

        class Ring { public float rate, phase, hold; public bool done; public Vector2 pos; }
        readonly List<Ring> rings = new List<Ring>();
        int active;
        float offTime, sep, stdPhase, jumpCool, laughTime;
        readonly List<Vector2> trail = new List<Vector2>();
        readonly List<Vector2> own = new List<Vector2>();

        public override void Begin(CalContext c)
        {
            rings.Clear(); trail.Clear(); own.Clear();
            int n = c.overlap ? 2 : 1;
            for (int i = 0; i < n; i++)
                rings.Add(new Ring { rate = Std * (1f + (Rnd(c, 0, 1) < 0.5f ? -1 : 1) * Rnd(c, 0.25f, 0.45f) * (0.6f + c.roughness)), phase = Rnd(c, 0, 1) });
            active = 0; offTime = 0; sep = 0; stdPhase = 0; jumpCool = 0; laughTime = -1;
        }

        public override CalResult Tick(CalContext c, float dt)
        {
            if (c.special == CalSpecial.Summit) return SummitTick(c, dt, DrawSummit);
            stdPhase += Std * dt;
            float natural = Std * (1f + c.roughness * 0.6f * Mathf.Sin(c.time * 0.37f + 1f));

            // overlap: first pull the two rings apart (I07 step 1)
            bool separating = c.overlap && sep < 0.55f;
            if (separating)
            {
                sep = Mathf.Clamp(sep + Mathf.Abs(c.mouse.x) * 0.012f - dt * 0.05f, 0f, 0.6f);
                rings[0].pos = new Vector2(-sep, 0); rings[1].pos = new Vector2(sep, 0);
                foreach (var r in rings) r.phase += r.rate * dt;
                c.progress = sep / 0.55f * 0.2f; c.purity = 0f;
                Draw(c, dt);
                if (c.voice != null) { c.voice.error = 1f; c.voice.tremolo = rings[0].rate; }
                return CalResult.Running;
            }
            if (c.overlap) { rings[0].pos = new Vector2(-0.55f, 0); rings[1].pos = new Vector2(0.55f, 0); }

            var ring = rings[active];
            if (c.special != CalSpecial.Join)
            {
                // the sound drifts on its own, the player pulls it back
                float drift = (natural - ring.rate) * 0.0f + (Mathf.PerlinNoise(c.time * 0.5f, 3.3f) - 0.5f) * c.roughness * 0.35f;
                if (c.moving) drift += Mathf.Sin(c.time * 5.5f) * 0.06f; // bounces with the steps
                ring.rate += drift * dt + c.mouse.x * 0.006f;
                ring.rate = Mathf.Clamp(ring.rate, 0.3f, 2.4f);
            }
            else ring.rate = natural + Mathf.Sin(c.time * 1.3f) * 0.3f; // join: it keeps its own breathing
            foreach (var r in rings) r.phase += r.rate * dt;

            float e = Mathf.Abs(ring.rate - Std) / Std;
            bool aligned = e < Tol && c.special != CalSpecial.Join && !(c.special == CalSpecial.Wind && c.laughed);
            c.purity = Mathf.Clamp01(1f - e / 0.4f);

            CalResult res = CalResult.Running;
            switch (c.special)
            {
                case CalSpecial.Impossible:
                    // every time it is about to match, it jumps away
                    jumpCool -= dt;
                    if (e < Tol * 2.5f && jumpCool <= 0f) { ring.rate = Std * (1f + (Rnd(c, 0, 1) < 0.5f ? -1 : 1) * Rnd(c, 0.3f, 0.6f)); jumpCool = 0.4f; }
                    ring.rate += (Mathf.PerlinNoise(c.time * 3f, 1f) - 0.5f) * 3f * dt;
                    c.progress = c.time / ImpossibleSeconds;
                    if (c.time >= ImpossibleSeconds) res = CalResult.Done;
                    break;
                case CalSpecial.Join:
                    // no standard: draw a curve following its own rise and fall
                    trail.Add(new Vector2(0, Mathf.Clamp((trail.Count > 0 ? trail[trail.Count - 1].y : 0f) + c.mouse.y * 0.01f, -0.8f, 0.8f)));
                    if (trail.Count > 90) trail.RemoveAt(0);
                    own.Add(new Vector2(0, Mathf.Sin(ring.phase * Mathf.PI * 2f) * 0.5f));
                    if (own.Count > 90) own.RemoveAt(0);
                    c.purity = 1f;
                    c.progress = c.time / JoinSeconds;
                    if (c.progress >= 1f) res = CalResult.Success;
                    break;
                case CalSpecial.Wind:
                    if (c.laughed) { if (laughTime < 0) laughTime = c.time; ring.rate += (Mathf.PerlinNoise(c.time, 9f) - 0.5f) * 2f * dt; }
                    else if (e < Tol * 1.5f) ring.rate = Mathf.MoveTowards(ring.rate, Std, dt * 0.02f);
                    res = WindTick(c, 1f - e / 0.3f);
                    break;
                default:
                    if (aligned) ring.hold += dt; else { ring.hold = Mathf.Max(0, ring.hold - dt * 1.5f); offTime += dt; }
                    float need = c.holdSeconds;
                    if (ring.hold >= need)
                    {
                        ring.done = true;
                        if (active + 1 < rings.Count) { active++; ring.rate = Std; }
                        else res = CalResult.Success;
                    }
                    c.failMeter = offTime / FailOff;
                    if (offTime >= FailOff) res = CalResult.Fail;
                    float doneFrac = 0f; foreach (var r in rings) doneFrac += r.done ? 1f : Mathf.Clamp01(r.hold / need);
                    c.progress = (c.overlap ? 0.2f : 0f) + doneFrac / rings.Count * (c.overlap ? 0.8f : 1f);
                    break;
            }

            if (c.voice != null)
            {
                c.voice.error = c.special == CalSpecial.Join ? 0.15f : Mathf.Clamp01(e * 3f);
                c.voice.tremolo = ring.rate * 2f;
                c.voice.hz = c.source.toneHz * (1f + (ring.rate - Std) * 0.08f);
            }
            Draw(c, dt);
            return res;
        }

        public override Vector2 BotAim(CalContext c, float dt, out bool lmb)
        {
            lmb = false;
            if (rings.Count == 0) return Vector2.zero;
            if (c.overlap && sep < 0.55f) return new Vector2((((int)(c.time * 60f)) % 2 == 0 ? 1 : -1) * 4f, 0);   // drag them apart
            if (c.special == CalSpecial.Join)
            {
                float want = own.Count > 0 ? own[own.Count - 1].y / 0.6f : 0f, have = trail.Count > 0 ? trail[trail.Count - 1].y : 0f;
                return new Vector2(0, (want - have) / 0.01f);
            }
            return new Vector2((Std - rings[active].rate) / 0.006f, 0);
        }

        static float Pulse(float phase) => Mathf.Pow(0.5f + 0.5f * Mathf.Cos(phase * Mathf.PI * 2f), 2f);

        void Draw(CalContext c, float dt)
        {
            var d = c.draw;
            for (int i = 0; i < rings.Count; i++)
            {
                var r = rings[i];
                bool isActive = i == active;
                float e = Mathf.Abs(r.rate - Std) / Std;
                if (r.done) e = 0f;
                float rad = 0.42f + 0.2f * Pulse(r.phase);
                float width = 0.035f + Mathf.Clamp01(e * 2f) * 0.12f;
                float fuzz = Mathf.Clamp01(e * 2.5f) * 0.35f;
                Color col = Color.Lerp(Cold * 0.55f, Cold * 1.3f, 1f - Mathf.Clamp01(e * 3f));
                if (!isActive && !r.done && c.overlap && sep >= 0.55f) col *= 0.45f;
                if (c.special == CalSpecial.Impossible) col = Color.Lerp(col, Warm, 0.6f);
                d.Ring(r.pos, rad, width, col, fuzz, c.time * 3f + i);
                if (fuzz > 0.05f) d.Ring(r.pos, rad * 1.04f, width * 0.6f, col * 0.35f, fuzz * 1.4f, c.time * 4f + 2f);
                // while it is on the beat a light fills the ring from the middle: keep holding until it is full
                if (isActive && r.hold > 0f && c.special == CalSpecial.Normal)
                    d.Ring(r.pos, Mathf.Max(0.02f, rad * Mathf.Clamp01(r.hold / c.holdSeconds)), 0.05f, Warm);
            }
            // the standard
            if (c.special != CalSpecial.Join)
            {
                Vector2 dotPos = new Vector2(1.05f, 0.75f);
                float b = Pulse(stdPhase);
                if (c.special == CalSpecial.Wind && laughTime >= 0)
                {
                    float u = c.time - laughTime;
                    for (int k = 0; k < 7; k++)
                    {
                        float ang = k * 0.9f;
                        Vector2 p = dotPos + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * u * 0.5f;
                        d.Dot(p, 0.05f, Warm * Mathf.Clamp01(1f - u * 0.5f));
                    }
                }
                else d.Dot(dotPos, 0.09f + 0.07f * b, Cold * (0.5f + 0.9f * b));
            }
            else
            {
                // join: its own breathing (dim) and the line he draws along it
                var a = new List<Vector2>(); var bLine = new List<Vector2>();
                for (int k = 0; k < own.Count; k++) a.Add(new Vector2(-0.9f + k * 0.02f, own[k].y - 0.95f));
                for (int k = 0; k < trail.Count; k++) bLine.Add(new Vector2(-0.9f + k * 0.02f, trail[k].y * 0.6f - 0.95f));
                if (a.Count > 1) d.Polyline(a, 0.025f, Dim);
                if (bLine.Count > 1) d.Polyline(bLine, 0.04f, Warm);
            }
        }

        void DrawSummit(CalContext c)
        {
            var d = c.draw;
            int n = c.allSounds != null ? c.allSounds.Count : 6;
            for (int i = 0; i < n; i++)
            {
                Color col = c.allSounds != null ? c.allSounds[i].color : Cold;
                if (c.allSounds != null && c.allSounds[i].river) col = Warm;
                d.Ring(Vector2.zero, 0.15f + i * (0.7f / Mathf.Max(1, n)), 0.03f, col * (0.7f + 0.3f * Mathf.Sin(c.time * 2f - i * 0.5f)));
            }
        }
    }
}
