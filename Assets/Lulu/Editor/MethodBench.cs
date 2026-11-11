using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// Simulated players for the calibration prototypes (appendix B: C05 how long, C07 how many failures).
    /// Each method is played many times on the five test sounds by three simulated players (steady, average,
    /// clumsy): the method's own perfect input, then reaction lag, under/over-steering and hand noise on top.
    /// Writes Docs/calibration_bench.md. It cannot answer the human questions (do people understand it
    /// without text, does it feel like listening); those still need the playtest.
    /// Batch: -executeMethod Lulu.EditorTools.MethodBench.Run
    /// </summary>
    public static class MethodBench
    {
        struct Sound { public string name; public SoundKind kind; public float hz; public bool moving, overlap; }
        struct Player { public string name; public float gain, lag, noise, maxDelta; }

        // the five test sounds; how hard each one is comes from the one table in Tuning (narrative 0.4)
        static readonly Sound[] sounds =
        {
            new Sound { name = "Hum", kind = SoundKind.Hum, hz = 98f },
            new Sound { name = "Tumbleweed (moving)", kind = SoundKind.Tumbleweed, hz = 147f, moving = true },
            new Sound { name = "Pages", kind = SoundKind.Pages, hz = 330f },
            new Sound { name = "Footsteps (moving)", kind = SoundKind.Footsteps, hz = 262f, moving = true },
            new Sound { name = "Conversation (overlap)", kind = SoundKind.Conversation, hz = 175f, overlap = true },
        };

        /// <summary>M1's check: with the chosen method the average player lands within this share of the 0.4 target…</summary>
        const float InRange = 0.4f;
        /// <summary>…and fails less than once per sound on average (appendix B, C07).</summary>
        const float MaxFails = 1f;

        static readonly Player[] players =
        {
            new Player { name = "steady", gain = 0.9f, lag = 0.18f, noise = 0.3f, maxDelta = 6f },
            new Player { name = "average", gain = 0.55f, lag = 0.3f, noise = 0.9f, maxDelta = 4f },
            new Player { name = "clumsy", gain = 0.35f, lag = 0.45f, noise = 1.8f, maxDelta = 3f },
        };

        const int Trials = 24;
        const float Dt = 1f / 60f;
        const float GiveUp = 120f;      // seconds of trying before a tester would give up
        const float WalkBack = 2f;      // after a failure the sound flies home; walking back costs time

        [MenuItem("Lulu/Calibration Bench")]
        public static void Run()
        {
            var go = new GameObject("bench");
            var src = go.AddComponent<SoundSource>();
            var draw = new GameObject("draw").AddComponent<PalmDraw>();
            var sb = new StringBuilder();
            sb.AppendLine("# Calibration bench (simulated players)");
            sb.AppendLine();
            sb.AppendLine($"Generated {System.DateTime.Now:yyyy-MM-dd HH:mm} by `Lulu/Calibration Bench`. {Trials} attempts per cell. Time = seconds until calibrated, counting failed holds and ~{WalkBack:0} s to walk back after each failure; median, with the 90th percentile in brackets. Fails = average failures before success. Target = the 0.4 table. Simulated players are not people: this checks whether the numbers are in the right range, not whether the method feels right.");
            sb.AppendLine();

            // the chosen method first, then the lab's others
            var order = new List<CalMethod> { CalibrationManager.DefaultMethod };
            foreach (CalMethod m in System.Enum.GetValues(typeof(CalMethod))) if (m != CalibrationManager.DefaultMethod) order.Add(m);
            var verdict = new StringBuilder();
            bool allIn = true;
            foreach (CalMethod m in order)
            {
                bool chosen = m == CalibrationManager.DefaultMethod;
                sb.AppendLine($"## {CalibrationMethod.Create(m).Name}{(chosen ? " (the game's method)" : " (lab only)")}");
                sb.AppendLine();
                sb.Append("| Sound | Target |");
                foreach (var p in players) sb.Append($" {p.name}: time | fails |");
                sb.AppendLine();
                sb.Append("| --- | --- |");
                foreach (var p in players) sb.Append(" --- | --- |");
                sb.AppendLine();
                foreach (var s in sounds)
                {
                    float target = Tuning.I.For(s.kind).targetSeconds;
                    sb.Append($"| {s.name} | ~{target:0} s |");
                    foreach (var p in players)
                    {
                        var times = new List<float>(); float fails = 0; int gaveUp = 0;
                        for (int t = 0; t < Trials; t++)
                        {
                            var (sec, f, ok) = Play(m, s, p, src, draw, 1000 * t + (int)m * 7 + 13);
                            if (ok) times.Add(sec); else gaveUp++;
                            fails += f;
                        }
                        times.Sort();
                        string tStr = times.Count == 0 ? "never" : $"{Pct(times, 0.5f):0.0} ({Pct(times, 0.9f):0})";
                        if (gaveUp > 0) tStr += $", {gaveUp}/{Trials} gave up";
                        sb.Append($" {tStr} | {fails / Trials:0.0} |");
                        if (chosen && p.name == "average")
                        {
                            float med = times.Count == 0 ? float.PositiveInfinity : Pct(times, 0.5f);
                            bool ok = gaveUp == 0 && Mathf.Abs(med - target) <= target * InRange && fails / Trials <= MaxFails;
                            allIn &= ok;
                            verdict.AppendLine($"- {s.name}: {med:0.0} s against ~{target:0} s, {fails / Trials:0.0} fails: {(ok ? "in range" : "OUT OF RANGE")}");
                        }
                    }
                    sb.AppendLine();
                }
                // the scripted cases must end by themselves
                sb.AppendLine();
                sb.AppendLine($"Story cases (steady player): impossible ends after {Special(m, CalSpecial.Impossible, src, draw):0.0} s; join completes after {Special(m, CalSpecial.Join, src, draw):0.0} s; wind laughs and ends after {Special(m, CalSpecial.Wind, src, draw):0.0} s.");
                sb.AppendLine();
            }
            Object.DestroyImmediate(draw.gameObject);
            Object.DestroyImmediate(go);
            sb.AppendLine("## Verdict for the game's method");
            sb.AppendLine();
            sb.AppendLine($"The average player, against the 0.4 table: within ±{InRange * 100:0}% of the target time and at most {MaxFails:0} failure per sound.");
            sb.AppendLine();
            sb.Append(verdict);
            sb.AppendLine();
            sb.AppendLine(allIn ? "BENCH_RESULT: IN_RANGE" : "BENCH_RESULT: OUT_OF_RANGE");
            Directory.CreateDirectory("Docs");
            File.WriteAllText("Docs/calibration_bench.md", sb.ToString());
            Debug.Log("[Lulu] bench written to Docs/calibration_bench.md: " + (allIn ? "IN_RANGE" : "OUT_OF_RANGE"));
        }

        static float Pct(List<float> sorted, float q) => sorted[Mathf.Clamp(Mathf.RoundToInt(q * (sorted.Count - 1)), 0, sorted.Count - 1)];

        static (float sec, int fails, bool ok) Play(CalMethod m, Sound s, Player p, SoundSource src, PalmDraw draw, int seed)
        {
            var rng = new System.Random(seed);
            src.toneHz = s.hz; src.kind = SoundKind.None;
            var d = Tuning.I.For(s.kind);
            float total = 0f; int fails = 0;
            while (total < GiveUp)
            {
                var method = CalibrationMethod.Create(m);
                var c = new CalContext { source = src, special = CalSpecial.Normal, overlap = s.overlap, moving = s.moving, holdSeconds = d.holdSeconds, roughness = d.roughness, pulseRate = 1.3f, waveLength = d.waveLength, closeSeconds = d.closeSeconds, cannotFail = s.kind == SoundKind.Hum, draw = draw, rng = rng };
                method.Begin(c);
                Vector2 cmd = Vector2.zero;
                float wobble = (float)rng.NextDouble() * 10f;
                while (true)
                {
                    c.time += Dt; total += Dt;
                    // the human: reacts late, steers a bit short or long, hands are not still
                    var aim = method.BotAim(c, Dt, out bool lmb);
                    float over = 1f + (Mathf.PerlinNoise(c.time * 0.7f, wobble) - 0.5f) * 0.8f;
                    cmd = Vector2.Lerp(cmd, aim * p.gain * over, 1f - Mathf.Exp(-Dt / p.lag));
                    Vector2 n = new Vector2(Gauss(rng), Gauss(rng)) * p.noise;
                    c.mouse = Vector2.ClampMagnitude(cmd + n, p.maxDelta);
                    c.lmbHeld = lmb;
                    draw.Begin();
                    var r = method.Tick(c, Dt);
                    draw.End();
                    if (r == CalResult.Success) return (total, fails, true);
                    if (r == CalResult.Fail) { fails++; total += WalkBack; break; }
                    if (total >= GiveUp) return (total, fails, false);
                }
            }
            return (total, fails, false);
        }

        static float Special(CalMethod m, CalSpecial sp, SoundSource src, PalmDraw draw)
        {
            var rng = new System.Random(5);
            var method = CalibrationMethod.Create(m);
            var d = Tuning.I.For(sp == CalSpecial.Wind ? SoundKind.Wind : SoundKind.None);
            var c = new CalContext { source = src, special = sp, holdSeconds = d.holdSeconds, roughness = d.roughness, waveLength = d.waveLength, closeSeconds = d.closeSeconds, draw = draw, rng = rng };
            method.Begin(c);
            for (float t = 0; t < 30f; t += Dt)
            {
                c.time += Dt;
                c.mouse = Vector2.ClampMagnitude(method.BotAim(c, Dt, out bool lmb) * 0.8f, 6f);
                c.lmbHeld = lmb;
                draw.Begin();
                var r = method.Tick(c, Dt);
                draw.End();
                if (r == CalResult.Success || r == CalResult.Done) return c.time;
                if (sp == CalSpecial.Wind && c.laughed && c.time > 12f) return c.time; // the player lets go
            }
            return -1f;
        }

        static float Gauss(System.Random r)
        {
            double u1 = 1.0 - r.NextDouble(), u2 = r.NextDouble();
            return (float)(System.Math.Sqrt(-2.0 * System.Math.Log(u1)) * System.Math.Sin(2.0 * System.Math.PI * u2));
        }
    }
}
