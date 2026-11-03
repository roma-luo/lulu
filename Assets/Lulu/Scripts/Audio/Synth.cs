using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>Every kind of sound in the world. Raw = the real-world recording, tuned = the instrument it becomes (narrative 0.8).</summary>
    public enum SoundKind
    {
        None,
        // chapter 1
        Hum, Tumbleweed, SeedPod, CrackStone,
        // chapter 2
        Pages, Footsteps, Conversation, Vine, Dome, Bell,
        // chapter 3
        RiverPetal, RiverSphere, RiverFish, RiverWave, RiverReed, RiverFlower, Wind,
        // starting queue (a thousand years)
        OldWind, OldRain, OldIce, OldThunder,
        // orange
        Orange
    }

    /// <summary>
    /// Placeholder audio, synthesised at load. Every cue in the narrative makes a sound before the
    /// recordings and AI music exist. A clip in Resources/Audio/&lt;name&gt; replaces the synth version.
    /// </summary>
    public static class Synth
    {
        public const int SR = 44100;
        static readonly Dictionary<string, AudioClip> cache = new Dictionary<string, AudioClip>();

        /// <summary>Make every placeholder clip up front (during the title and the black opening), so none is
        /// generated mid-chapter and causes a hitch.</summary>
        public static System.Collections.IEnumerator Warmup()
        {
            var _ = DingDong; yield return null; _ = StringBreak; _ = ErrorBeep; _ = Da; _ = GlassScratch; yield return null;
            _ = Laugh; _ = Bark; _ = DogWake; _ = LuluVoice; _ = Thump; _ = Pulse; yield return null;
            _ = HumLastBar; _ = Footstep(false); _ = Footstep(true); yield return null;
            _ = WindLoop(true); yield return null; _ = WindLoop(false); yield return null;
            _ = WaterLoop; yield return null; _ = ReverbRoom; yield return null;
            for (int i = 0; i < 16; i++) { _ = JoinPhrase(i); if (i % 4 == 3) yield return null; }
            _ = JoinPhrase(99);
            foreach (SoundKind k in System.Enum.GetValues(typeof(SoundKind))) { if (k == SoundKind.None) continue; _ = Raw(k); _ = Tuned(k); yield return null; }
            foreach (var n in Theme.Notes) { _ = ClarinetTap(n + 12); _ = Piano(n); }
            _ = ClarinetTap(Theme.Note(0) + 12);
        }

        public static float Hz(float midi) => 440f * Mathf.Pow(2f, (midi - 69f) / 12f);

        static AudioClip Get(string name, float seconds, Func<float, System.Random, float> f, bool loop = false)
        {
            if (cache.TryGetValue(name, out var c) && c != null) return c;
            var real = Resources.Load<AudioClip>("Audio/" + name);
            if (real != null) { cache[name] = real; return real; }
            int n = Mathf.Max(1, (int)(seconds * SR));
            var data = new float[n];
            var rng = new System.Random(name.GetHashCode());
            for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(f(i / (float)SR, rng), -1f, 1f);
            if (loop)
            {
                // crossfade the tail into the head so the loop has no click
                int fade = Mathf.Min(n / 4, SR / 10);
                for (int i = 0; i < fade; i++)
                {
                    float a = i / (float)fade;
                    data[i] = data[i] * a + data[n - fade + i] * (1f - a);
                }
                Array.Resize(ref data, n - fade);
                n -= fade;
            }
            c = AudioClip.Create(name, n, 1, SR, false);
            c.SetData(data, 0);
            cache[name] = c;
            return c;
        }

        // ---------- small building blocks ----------
        static float Sin(float t, float hz) => Mathf.Sin(2f * Mathf.PI * hz * t);
        static float Noise(System.Random r) => (float)(r.NextDouble() * 2.0 - 1.0);
        static float Env(float t, float attack, float decay) => t < attack ? t / attack : Mathf.Exp(-(t - attack) / decay);
        static float Saw(float t, float hz) { float p = t * hz; return 2f * (p - Mathf.Floor(p + 0.5f)); }
        static float Square(float t, float hz) => Sin(t, hz) >= 0 ? 1f : -1f;

        static float Bell(float t, float hz, float decay) =>
            (Sin(t, hz) + 0.35f * Sin(t, hz * 2f) + 0.12f * Sin(t, hz * 3.01f)) * Env(t, 0.003f, decay) * 0.6f;

        // ---------- one-shots ----------
        /// <summary>The ding-dong: one pure fifth, identical every time (narrative 0.8).</summary>
        public static AudioClip DingDong => Get("dingdong", 1.8f, (t, r) =>
            Bell(t, Hz(88), 0.55f) * 0.7f + (t > 0.3f ? Bell(t - 0.3f, Hz(81), 0.8f) * 0.7f : 0f));

        public static AudioClip StringBreak => Get("stringbreak", 0.7f, (t, r) =>
        {
            float hz = Mathf.Lerp(900f, 70f, Mathf.Sqrt(t / 0.7f));
            return (Saw(t, hz) * 0.5f + Noise(r) * 0.5f * Mathf.Exp(-t * 18f)) * Env(t, 0.002f, 0.18f);
        });

        /// <summary>The "error": short, dry, electronic, unlike anything else in the game (G01).</summary>
        public static AudioClip ErrorBeep => Get("error", 0.32f, (t, r) =>
        {
            bool on = t < 0.09f || (t > 0.14f && t < 0.23f);
            return on ? Square(t, 1760f) * 0.35f + Square(t, 2349f) * 0.15f : 0f;
        });

        public static AudioClip ClarinetTap(int midi) => Get("clar" + midi, 0.6f, (t, r) =>
        {
            float hz = Hz(midi);
            float s = Sin(t, hz) + 0.45f * Sin(t, hz * 3f) + 0.22f * Sin(t, hz * 5f) + 0.1f * Sin(t, hz * 7f);
            return s * 0.32f * Env(t, 0.012f, 0.16f) * (1f + 0.02f * Noise(r));
        });

        public static AudioClip Piano(int midi) => Get("piano" + midi, 2.6f, (t, r) =>
        {
            float hz = Hz(midi);
            float s = Sin(t, hz) + 0.5f * Sin(t, hz * 2.002f) * Mathf.Exp(-t * 2f) + 0.25f * Sin(t, hz * 3.006f) * Mathf.Exp(-t * 3f) + 0.1f * Sin(t, hz * 4.01f) * Mathf.Exp(-t * 4f);
            return s * 0.35f * Env(t, 0.004f, 0.9f);
        });

        public static AudioClip MusicBox(int midi) => Get("mbox" + midi, 1.2f, (t, r) =>
        {
            float hz = Hz(midi);
            return (Sin(t, hz) + 0.3f * Sin(t, hz * 4.07f) * Mathf.Exp(-t * 9f)) * 0.3f * Env(t, 0.001f, 0.35f);
        });

        /// <summary>"Da": a wooden table tap (chapter 5, epilogue).</summary>
        public static AudioClip Da => Get("da", 0.4f, (t, r) =>
        {
            float body = Sin(t, 210f) * Env(t, 0.001f, 0.05f) + Sin(t, 520f) * 0.5f * Env(t, 0.001f, 0.025f);
            float click = Noise(r) * Env(t, 0.0005f, 0.006f);
            return (body * 0.6f + click * 0.4f) * 0.9f;
        });

        /// <summary>Like a needle on glass (the orange firefly appearing).</summary>
        public static AudioClip GlassScratch => Get("glass", 0.9f, (t, r) =>
        {
            float gate = r.NextDouble() < 0.02 ? 1f : 0f;
            return (Sin(t, 4200f + 800f * Sin(t, 3f)) * 0.08f + Noise(r) * 0.25f * gate) * Env(t, 0.05f, 0.35f);
        });

        /// <summary>Placeholder for her laugh: four small, late "ha"s. Replace with the recording.</summary>
        public static AudioClip Laugh => Get("laugh", 1.4f, (t, r) =>
        {
            float s = 0f;
            float[] starts = { 0f, 0.26f, 0.5f, 0.82f };
            for (int i = 0; i < starts.Length; i++)
            {
                float u = t - starts[i];
                if (u < 0 || u > 0.22f) continue;
                float hz = 420f + i * 25f;
                float vowel = Sin(u, hz) + 0.6f * Sin(u, hz * 2f) + 0.4f * Sin(u, 1100f) * 0.5f;
                s += (vowel * 0.5f + Noise(r) * 0.25f) * Env(u, 0.01f, 0.07f);
            }
            return s * 0.45f;
        });

        public static AudioClip Bark => Get("bark", 0.35f, (t, r) =>
        {
            float u = t < 0.12f ? t : t - 0.17f;
            if (u < 0 || (t > 0.12f && t < 0.17f)) return 0f;
            float hz = Mathf.Lerp(900f, 1600f, u / 0.12f);
            return Square(u, hz) * 0.12f * Env(u, 0.003f, 0.05f);
        });

        public static AudioClip DogWake => Get("dogwake", 1.2f, (t, r) =>
            Sin(t, Mathf.Lerp(200f, 1200f, t / 1.2f)) * 0.15f * Env(t, 0.3f, 0.6f));

        /// <summary>Placeholder for the one voice line. Drop the chosen take at Resources/Audio/lulu_voice.</summary>
        public static AudioClip LuluVoice => Get("lulu_voice", 1.3f, (t, r) =>
        {
            float hz = t < 0.45f ? 330f : 294f;
            float u = t < 0.45f ? t : t - 0.5f;
            if (u < 0) return 0f;
            float vib = 1f + 0.01f * Sin(t, 5.5f);
            float s = Sin(u, hz * vib) + 0.4f * Sin(u, hz * 2f * vib) + 0.15f * Sin(u, hz * 3f * vib);
            return s * 0.25f * Env(u, 0.04f, 0.3f);
        });

        /// <summary>Epilogue: the song's last bar hummed by a voice, no words, the last note late (F01, M03). Placeholder.</summary>
        public static AudioClip HumLastBar
        {
            get
            {
                int[] n = Theme.Notes;
                int len = n.Length;
                return Get("hum_lastbar", 5f, (t, r) =>
                {
                    float[] starts = { 0f, 0.9f, 1.8f, 3.05f };      // the last one, half a beat late
                    float s = 0f;
                    for (int k = 0; k < 4; k++)
                    {
                        float u = t - starts[k];
                        if (u < 0f || u > 1.6f) continue;
                        float hz = Hz(n[(len - 4 + k + len) % len]) * (1f + 0.008f * Sin(t, 5f));
                        float v = Sin(u, hz) + 0.25f * Sin(u, hz * 2f) + 0.08f * Sin(u, hz * 3f);
                        s += v * Mathf.Min(1f, u / 0.12f) * Mathf.Exp(-u * 1.2f) * 0.25f;
                    }
                    return s;
                });
            }
        }

        public static AudioClip Thump => Get("thump", 0.6f, (t, r) =>
            Sin(t, Mathf.Lerp(70f, 40f, t / 0.6f)) * 0.7f * Env(t, 0.005f, 0.12f));

        /// <summary>The deep silencing pulse (chapter 5 fall): a low push, then nothing.</summary>
        public static AudioClip Pulse => Get("pulse", 1.5f, (t, r) =>
            (Sin(t, 32f) * 0.8f + Noise(r) * 0.15f) * Env(t, 0.02f, 0.4f));

        public static AudioClip Footstep(bool heavy) => Get(heavy ? "step_heavy" : "step", 0.25f, (t, r) =>
            (Noise(r) * 0.4f * Env(t, 0.001f, heavy ? 0.04f : 0.02f) + Sin(t, heavy ? 90f : 150f) * 0.3f * Env(t, 0.001f, 0.05f)) * (heavy ? 0.9f : 0.5f));

        /// <summary>A short phrase that follows the shape of what was joined (chapter 3, replaces the ding-dong).</summary>
        public static AudioClip JoinPhrase(int index)
        {
            int[] notes = Theme.Notes;
            return Get("phrase" + index, 2.2f, (t, r) =>
            {
                float s = 0f;
                for (int k = 0; k < 4; k++)
                {
                    float st = k * 0.28f + (k == 2 ? 0.08f : 0f); // one note a little late
                    float u = t - st;
                    if (u < 0) continue;
                    float hz = Hz(notes[(index * 3 + k) % notes.Length] + 12);
                    s += (Sin(u, hz) + 0.25f * Sin(u, hz * 4f) * Mathf.Exp(-u * 12f)) * Env(u, 0.002f, 0.4f) * 0.25f;
                }
                return s;
            });
        }

        // ---------- loops: raw sources ----------
        public static AudioClip Raw(SoundKind k)
        {
            switch (k)
            {
                case SoundKind.Hum: return Get("raw_hum", 4f, (t, r) => (Sin(t, 48f) * 0.5f + Sin(t, 61f) * 0.3f + Noise(r) * 0.08f) * (0.7f + 0.3f * Sin(t, 0.5f)), true);
                case SoundKind.Tumbleweed: return Get("raw_tumble", 3f, (t, r) => Noise(r) * 0.22f * (0.5f + 0.5f * Mathf.Abs(Sin(t, 2.3f))), true);
                case SoundKind.SeedPod: return Get("raw_seed", 3f, (t, r) => Noise(r) * 0.3f * (r.NextDouble() < 0.06 ? 1f : 0.1f) * (0.5f + 0.5f * Sin(t, 1.3f)), true);
                case SoundKind.CrackStone: return Get("raw_crack", 4f, (t, r) => Noise(r) * (r.NextDouble() < 0.0015 ? 0.9f : 0f), true);
                case SoundKind.Pages: return Get("raw_pages", 6f, (t, r) => { float ph = Mathf.Repeat(t, 1.7f + 0.6f * Mathf.Floor(t / 1.7f) % 2); return Noise(r) * 0.3f * Env(ph, 0.02f, 0.12f); }, true);
                case SoundKind.Footsteps: return Get("raw_steps", 4f, (t, r) => { float ph = Mathf.Repeat(t, 0.62f); return (Noise(r) * 0.4f + Sin(ph, 300f)) * Env(ph, 0.001f, 0.02f) * 0.5f; }, true);
                case SoundKind.Conversation: return Get("raw_talk", 6f, (t, r) =>
                {
                    float a = Mathf.Max(0, Sin(t, 3.1f)) * (Sin(t, 0.4f) > -0.3f ? 1f : 0f);
                    float b = Mathf.Max(0, Sin(t + 0.7f, 2.3f)) * (Sin(t, 0.27f) > 0.1f ? 1f : 0f);
                    float va = Saw(t, 140f + 20f * Sin(t, 1.7f)) * (0.5f + 0.5f * Sin(t, 700f)) * a;
                    float vb = Saw(t, 210f + 30f * Sin(t, 1.1f)) * (0.5f + 0.5f * Sin(t, 950f)) * b;
                    return (va + vb) * 0.08f;
                }, true);
                case SoundKind.Vine: return Get("raw_vine", 5f, (t, r) => Saw(t, 60f + 30f * Sin(t, 0.3f)) * 0.05f * Mathf.Max(0, Sin(t, 0.4f)), true);
                case SoundKind.Dome: return Get("raw_dome", 4f, (t, r) => Sin(t, 3000f) * (r.NextDouble() < 0.002 ? 1f : 0f) * 0.4f, true);
                case SoundKind.Bell: return Get("raw_bell", 2f, (t, r) => Bell(t, 1567f, 0.4f) * 0.4f, false);
                case SoundKind.Wind:
                case SoundKind.OldWind: return WindLoop(true);
                case SoundKind.OldRain: return Get("raw_rain", 4f, (t, r) => Noise(r) * (r.NextDouble() < 0.03 ? 0.5f : 0.05f), true);
                case SoundKind.OldIce: return Get("raw_ice", 4f, (t, r) => Sin(t, 1800f + 600f * Sin(t, 0.7f)) * (r.NextDouble() < 0.003 ? 1f : 0f), true);
                case SoundKind.OldThunder: return Get("raw_thunder", 5f, (t, r) => Noise(r) * 0.2f * Mathf.Max(0, Sin(t, 0.2f)), true);
                case SoundKind.Orange: return GlassScratch;
                default: return Get("raw_river" + (int)k, 3f, (t, r) => Sin(t, 600f + 70f * (int)k + 50f * Sin(t, 1.3f)) * 0.08f * Mathf.Max(0, Sin(t, 0.9f + 0.1f * (int)k)), true);
            }
        }

        /// <summary>What a calibrated sound plays in the sound book.</summary>
        public static AudioClip Tuned(SoundKind k)
        {
            int baseNote = Theme.Notes[((int)k) % Theme.Notes.Length];
            switch (k)
            {
                case SoundKind.Pages: return Get("tuned_pages", 2f, (t, r) => { float ph = Mathf.Repeat(t, 0.5f); return Noise(r) * 0.3f * Env(ph, 0.005f, 0.04f); });   // shaker, quarter notes
                case SoundKind.Footsteps: return Get("tuned_steps", 2f, (t, r) => { float ph = Mathf.Repeat(t, 0.25f); return Sin(ph, 900f) * 0.4f * Env(ph, 0.001f, 0.03f); }); // woodblock, eighths
                case SoundKind.Conversation: return Get("tuned_talk", 3f, (t, r) => (Saw(t, Hz(50)) * 0.15f + Sin(t, Hz(62)) * 0.2f) * Env(t, 0.4f, 1.5f)); // cello + clarinet pad
                case SoundKind.Orange: return ClarinetTap(Theme.Notes[0] + 12);
                default: return Get("tuned_" + k, 2.4f, (t, r) => Bell(t, Hz(baseNote + 12), 0.7f) * 0.6f + Bell(t, Hz(baseNote + 19), 0.9f) * 0.25f);
            }
        }

        public static AudioClip WindLoop(bool directional) => directional
            ? Get("wind_dir", 6f, (t, r) => Brown(r) * (0.6f + 0.4f * Sin(t, 0.33f)) * 1.4f, true)
            : Get("wind_still", 6f, (t, r) => Brown(r) * 0.5f, true);

        public static AudioClip WaterLoop => Get("water", 5f, (t, r) => Brown(r) * 0.6f + Noise(r) * 0.03f * Mathf.Max(0, Sin(t, 1.7f)), true);
        public static AudioClip ReverbRoom => Get("room", 6f, (t, r) => Brown(r) * 0.15f + Sin(t, 55f) * 0.04f, true);

        static float brown;
        static float Brown(System.Random r)
        {
            brown = Mathf.Clamp(brown + Noise(r) * 0.02f, -1f, 1f) * 0.998f;
            return brown * 0.5f;
        }
    }
}
