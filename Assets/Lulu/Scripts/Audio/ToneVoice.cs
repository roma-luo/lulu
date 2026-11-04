using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The sound in Lulu's palms while calibrating (narrative 0.4 / ch1 sound design):
    /// a trembling, distorted string when far from the standard, purer as it gets closer.
    /// A second voice is Lulu's own hum for method H; the two beat audibly until they match.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class ToneVoice : MonoBehaviour
    {
        public volatile float level;        // 0..1 overall
        public volatile float hz = 220f;    // the held sound
        public volatile float error = 1f;   // 0 = pure, 1 = fully distorted
        public volatile float tremolo = 4f; // pulses per second of the held sound
        public volatile float humLevel;     // method H
        public volatile float humHz = 220f;
        public volatile float hoarse;       // method H failure: the hum breaks

        float gainNow;
        int sampleRate;
        double p1, p2, p3, ph;
        uint seed = 12345;
        float lp;
        volatile float busGain = 1f;

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            var s = GetComponent<AudioSource>();
            s.playOnAwake = true; s.loop = true; s.spatialBlend = 0f; s.ignoreListenerPause = true;
            if (!s.isPlaying) s.Play();
        }

        void Update() { busGain = LuluAudio.BusVolume(Bus.Sfx); }

        float Noise() { seed ^= seed << 13; seed ^= seed >> 17; seed ^= seed << 5; return (seed / (float)uint.MaxValue) * 2f - 1f; }

        void OnAudioFilterRead(float[] data, int channels)
        {
            float dt = 1f / sampleRate;
            float targetGain = level * busGain;
            float f = hz, e = Mathf.Clamp01(error), trem = tremolo, hl = humLevel, hf = humHz, hs = Mathf.Clamp01(hoarse);
            int frames = data.Length / channels;
            for (int i = 0; i < frames; i++)
            {
                gainNow += (targetGain - gainNow) * 0.001f;
                if (gainNow < 0.0005f && targetGain <= 0f) { continue; }
                p1 += f * dt; p2 += f * (1f + e * 0.045f) * dt; p3 += f * (1f - e * 0.03f) * dt; ph += hf * dt;
                ph = ph - System.Math.Floor(ph);
                p1 -= System.Math.Floor(p1); p2 -= System.Math.Floor(p2); p3 -= System.Math.Floor(p3);
                float s1 = Mathf.Sin((float)p1 * 6.2831853f);
                float saw = 2f * ((float)p2 - Mathf.Floor((float)p2 + 0.5f));
                float s3 = Mathf.Sin((float)p3 * 6.2831853f);
                // the pulse of the sound's own rhythm
                float pulse = 0.75f + 0.25f * Mathf.Sin((float)(p1 / f) * 0f + Time_(i) * trem * 6.2831853f);
                float tone = s1 * (1f - e * 0.6f) + (saw * 0.5f + s3 * 0.5f) * e * 0.8f;
                lp += (Noise() - lp) * 0.2f;
                tone += lp * e * 0.35f;
                // hum
                float hum = 0f;
                if (hl > 0.001f)
                {
                    float hph = (float)ph;
                    hum = (Mathf.Sin(hph * 6.2831853f) + 0.3f * Mathf.Sin(hph * 12.566f)) * hl * 0.6f;
                    hum += Noise() * hs * hl * 0.4f;
                    hum *= 1f - hs * 0.6f;
                }
                float o = (tone * pulse * 0.35f + hum * 0.35f) * gainNow;
                for (int c = 0; c < channels; c++) data[i * channels + c] += o;
            }
            sampleClock += frames;
        }

        long sampleClock;
        float Time_(int i) => (sampleClock + i) / (float)sampleRate;
    }
}
