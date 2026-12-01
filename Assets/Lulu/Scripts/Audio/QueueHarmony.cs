using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The quiet chord the whole queue hums (narrative 0.5, D04): one soft voice per white column.
    /// More columns, thicker chord. In the concert hall the voices drop out one by one.
    /// </summary>
    [RequireComponent(typeof(AudioSource))]
    public class QueueHarmony : MonoBehaviour
    {
        const int Max = 24;
        readonly float[] hz = new float[Max];
        readonly float[] target = new float[Max];
        readonly float[] amp = new float[Max];
        readonly double[] phase = new double[Max];
        int sampleRate;
        volatile float master = 1f;
        public float baseLevel = 0.05f;
        /// <summary>Chapter 5: the whole harmony is pushed away with distance.</summary>
        public float distanceFade = 1f;
        /// <summary>(Eva 2026-11-30) Sound Garden: 0 while a scene's own music grows from its ambience alone (the lotus
        /// river), where this steady D-major chord was heard under the water as one held "deng". SoundGarden fades it.</summary>
        public float gardenMute = 1f;

        static readonly int[] chordNotes = { 50, 57, 62, 66, 69, 74, 78, 81, 54, 64, 71, 76 };

        void Awake()
        {
            sampleRate = AudioSettings.outputSampleRate;
            for (int i = 0; i < Max; i++) hz[i] = Synth.Hz(chordNotes[i % chordNotes.Length] + (i >= chordNotes.Length ? 12 : 0));
            var s = GetComponent<AudioSource>();
            s.playOnAwake = true; s.loop = true; s.spatialBlend = 0f;
            if (!s.isPlaying) s.Play();
        }

        void Update()
        {
            master = LuluAudio.BusVolume(Bus.World) * baseLevel * distanceFade * gardenMute;
        }

        /// <summary>Voice i on (column present) or off (column absorbed).</summary>
        public void SetVoice(int i, bool on)
        {
            if (i < 0 || i >= Max) return;
            target[i] = on ? 1f : 0f;
        }

        public void SetAll(bool on) { for (int i = 0; i < Max; i++) target[i] = on ? target[i] : 0f; }

        void OnAudioFilterRead(float[] data, int channels)
        {
            int frames = data.Length / channels;
            float m = master;
            for (int f = 0; f < frames; f++)
            {
                float s = 0f;
                for (int i = 0; i < Max; i++)
                {
                    amp[i] += (target[i] - amp[i]) * 0.00005f;
                    if (amp[i] < 0.0001f) continue;
                    phase[i] += hz[i] / sampleRate;
                    if (phase[i] > 1.0) phase[i] -= 1.0;
                    s += Mathf.Sin((float)phase[i] * 6.2831853f) * amp[i];
                }
                s *= m;
                for (int c = 0; c < channels; c++) data[f * channels + c] += s;
            }
        }
    }
}
