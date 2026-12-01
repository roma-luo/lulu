using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    public enum Inst { Piano, MusicBox, Clarinet, Marimba, Harp, Pad, Shaker, Woodblock, Cello, Flute, Heart, Da, Strings, Guitar, Horn, Xylo }

    /// <summary>
    /// Placeholder music: a small polyphonic synth rendered on the audio thread, sample-accurate,
    /// so the beat the climb steps on (chapter 5) and the late "breath" note (chapter 4) are exact.
    /// Replaced layer by layer by the AI stems once they exist.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class SynthEngine : MonoBehaviour
    {
        struct Note { public long start; public Inst inst; public float hz, vel, dur, pan; }
        struct Voice
        {
            public bool on; public Inst inst; public float hz, vel, dur, pan;
            public double phase, phase2; public float t; public uint seed; public float lp;
        }

        const int MaxVoices = 64;
        readonly Voice[] voices = new Voice[MaxVoices];
        readonly List<Note> pending = new List<Note>();
        readonly object lockObj = new object();
        int sampleRate = 48000;
        long clock = -1;
        volatile float gain = 0.8f;
        /// <summary>Extra lowpass on everything (0 = open, 1 = closed); used for underwater/far feel.</summary>
        public float muffle;
        volatile float muffleA;
        float lpL, lpR;

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            var src = GetComponent<AudioSource>();
            src.playOnAwake = true; src.loop = true; src.spatialBlend = 0f; src.ignoreListenerPause = true;
            if (!src.isPlaying) src.Play();
        }

        void Update()
        {
            gain = LuluAudio.BusVolume(Bus.Music) * 0.6f;
            muffleA = Mathf.Clamp01(muffle);
        }

        public double DspNow => AudioSettings.dspTime;

        /// <summary>Schedule a note at an absolute dspTime.</summary>
        public void Schedule(double dspTime, Inst inst, int midi, float vel = 0.7f, float dur = 0.5f, float pan = 0f)
        {
            var n = new Note { start = (long)(dspTime * sampleRate), inst = inst, hz = Synth.Hz(midi), vel = vel, dur = dur, pan = pan };
            lock (lockObj) pending.Add(n);
        }

        public void PlayNow(Inst inst, int midi, float vel = 0.7f, float dur = 0.5f, float pan = 0f)
        {
            Schedule(AudioSettings.dspTime + 0.02, inst, midi, vel, dur, pan);
        }

        /// <summary>Diagnostics: the voices sounding right now (instrument, Hz).</summary>
        public string ActiveVoices()
        {
            var sb = new System.Text.StringBuilder();
            int n = 0;
            for (int i = 0; i < MaxVoices; i++) if (voices[i].on) { n++; sb.Append($"{voices[i].inst} {voices[i].hz:F0}Hz; "); }
            return $"{n} synth voices: {sb}";
        }

        public void StopAll()
        {
            lock (lockObj)
            {
                pending.Clear();
                for (int i = 0; i < MaxVoices; i++) voices[i].on = false;
            }
        }

        void OnAudioFilterRead(float[] data, int channels)
        {
            if (clock < 0) clock = (long)(AudioSettings.dspTime * sampleRate);
            int frames = data.Length / channels;
            float dt = 1f / sampleRate;
            float g = gain;
            float mA = 1f - muffleA * 0.97f;

            lock (lockObj)
            {
                for (int f = 0; f < frames; f++)
                {
                    long now = clock + f;
                    // start due notes
                    for (int p = pending.Count - 1; p >= 0; p--)
                    {
                        if (pending[p].start <= now)
                        {
                            StartVoice(pending[p]);
                            pending.RemoveAt(p);
                        }
                    }
                    float l = 0f, r = 0f;
                    for (int v = 0; v < MaxVoices; v++)
                    {
                        if (!voices[v].on) continue;
                        float s = Render(ref voices[v], dt);
                        float pr = (voices[v].pan + 1f) * 0.5f;
                        l += s * (1f - pr); r += s * pr;
                    }
                    lpL += (l - lpL) * mA; lpR += (r - lpR) * mA;
                    l = Soft(lpL * g); r = Soft(lpR * g);
                    if (channels >= 2) { data[f * channels] += l; data[f * channels + 1] += r; for (int c = 2; c < channels; c++) data[f * channels + c] += (l + r) * 0.5f; }
                    else data[f] += (l + r) * 0.5f;
                }
            }
            clock += frames;
        }

        static float Soft(float x) => x / (1f + Mathf.Abs(x));

        void StartVoice(Note n)
        {
            int slot = -1; float oldest = -1f;
            for (int i = 0; i < MaxVoices; i++)
            {
                if (!voices[i].on) { slot = i; break; }
                if (voices[i].t > oldest) { oldest = voices[i].t; slot = i; }
            }
            voices[slot] = new Voice { on = true, inst = n.inst, hz = n.hz, vel = n.vel, dur = n.dur, pan = n.pan, seed = (uint)(n.start * 2654435761u) | 1u };
        }

        static float Noise(ref uint s) { s ^= s << 13; s ^= s >> 17; s ^= s << 5; return (s / (float)uint.MaxValue) * 2f - 1f; }

        float Render(ref Voice v, float dt)
        {
            v.t += dt;
            float t = v.t;
            v.phase += v.hz * dt; if (v.phase > 1.0) v.phase -= 1.0;
            float ph = (float)v.phase;
            float sin = Mathf.Sin(ph * 6.2831853f);
            float env, s;
            switch (v.inst)
            {
                case Inst.Piano:
                    env = Env(t, 0.004f, 0.8f, 3f);
                    s = sin + 0.4f * Mathf.Sin(ph * 12.566f) * Mathf.Exp(-t * 3f) + 0.15f * Mathf.Sin(ph * 18.85f) * Mathf.Exp(-t * 5f);
                    s *= 0.5f; break;
                case Inst.MusicBox:
                    env = Env(t, 0.001f, 0.35f, 1.4f);
                    v.phase2 += v.hz * 4.07f * dt; if (v.phase2 > 1.0) v.phase2 -= 1.0;
                    s = sin + 0.35f * Mathf.Sin((float)v.phase2 * 6.2831853f) * Mathf.Exp(-t * 10f);
                    s *= 0.45f; break;
                case Inst.Clarinet:
                    env = Hold(t, 0.03f, v.dur, 0.15f);
                    s = sin + 0.4f * Mathf.Sin(ph * 18.85f) + 0.2f * Mathf.Sin(ph * 31.4f);
                    s *= 0.32f; break;
                case Inst.Marimba:
                    env = Env(t, 0.002f, 0.25f, 1f);
                    s = sin + 0.3f * Mathf.Sin(ph * 25.13f) * Mathf.Exp(-t * 25f);
                    s *= 0.5f; break;
                case Inst.Xylo:
                    env = Env(t, 0.001f, 0.18f, 0.8f);
                    s = sin + 0.4f * Mathf.Sin(ph * 18.85f) * Mathf.Exp(-t * 15f);
                    s *= 0.45f; break;
                case Inst.Harp:
                    env = Env(t, 0.003f, 0.9f, 3f);
                    s = sin * 0.7f + 0.3f * Mathf.Sin(ph * 12.566f) * Mathf.Exp(-t * 4f);
                    s *= 0.45f; break;
                case Inst.Guitar:
                    env = Env(t, 0.002f, 0.6f, 2f);
                    s = (2f * (ph - Mathf.Floor(ph + 0.5f))) * Mathf.Exp(-t * 3f) * 0.6f + sin * 0.4f;
                    s *= 0.35f; break;
                case Inst.Pad:
                case Inst.Strings:
                    env = Hold(t, v.inst == Inst.Pad ? 0.8f : 0.4f, v.dur, 0.9f);
                    v.phase2 += v.hz * 1.004f * dt; if (v.phase2 > 1.0) v.phase2 -= 1.0;
                    float saw1 = 2f * (ph - Mathf.Floor(ph + 0.5f));
                    float p2 = (float)v.phase2;
                    float saw2 = 2f * (p2 - Mathf.Floor(p2 + 0.5f));
                    float raw = (saw1 + saw2) * 0.5f;
                    v.lp += (raw - v.lp) * 0.08f;
                    s = v.lp * 0.4f + sin * 0.15f; break;
                case Inst.Cello:
                    env = Hold(t, 0.25f, v.dur, 0.6f);
                    float sw = 2f * (ph - Mathf.Floor(ph + 0.5f));
                    v.lp += (sw - v.lp) * 0.05f;
                    s = v.lp * 0.6f * (1f + 0.03f * Mathf.Sin(t * 33f)); break;
                case Inst.Horn:
                    env = Hold(t, 0.12f, v.dur, 0.5f);
                    float sw2 = 2f * (ph - Mathf.Floor(ph + 0.5f));
                    v.lp += (sw2 - v.lp) * 0.04f;
                    s = v.lp * 0.7f; break;
                case Inst.Flute:
                    env = Hold(t, 0.06f, v.dur, 0.2f);
                    s = sin * 0.4f + Noise(ref v.seed) * 0.03f; break;
                case Inst.Shaker:
                    env = Env(t, 0.004f, 0.04f, 0.15f);
                    s = Noise(ref v.seed) * 0.35f; break;
                case Inst.Woodblock:
                    env = Env(t, 0.001f, 0.03f, 0.12f);
                    s = sin * 0.6f + Noise(ref v.seed) * 0.1f * Mathf.Exp(-t * 200f); break;
                case Inst.Heart:
                    env = Env(t, 0.005f, 0.12f, 0.4f);
                    s = Mathf.Sin(t * 6.2831853f * Mathf.Lerp(65f, 38f, Mathf.Clamp01(t * 6f))) * 0.9f; break;
                case Inst.Da:
                    env = Env(t, 0.001f, 0.05f, 0.3f);
                    s = Mathf.Sin(t * 6.2831853f * 210f) * 0.6f + Noise(ref v.seed) * Mathf.Exp(-t * 300f) * 0.4f; break;
                default:
                    env = Env(t, 0.01f, 0.3f, 1f); s = sin; break;
            }
            if (env <= 0f && t > 0.05f) v.on = false;
            return s * env * v.vel;
        }

        /// <summary>Percussive envelope: attack, exponential decay, hard end.</summary>
        static float Env(float t, float a, float decay, float end)
        {
            if (t > end) return 0f;
            return t < a ? t / a : Mathf.Exp(-(t - a) / decay);
        }

        /// <summary>Sustained envelope: attack, hold for dur, release.</summary>
        static float Hold(float t, float a, float dur, float rel)
        {
            if (t < a) return t / a;
            if (t < dur) return 1f;
            float u = (t - dur) / rel;
            return u >= 1f ? 0f : 1f - u;
        }
    }
}
