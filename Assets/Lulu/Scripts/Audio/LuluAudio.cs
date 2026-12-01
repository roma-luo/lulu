using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    public enum Bus { Music, Sfx, Voice, World }

    /// <summary>
    /// All game audio goes through here so that three things work everywhere:
    /// the settings volumes, the 70% duck of the world while calibrating (0.3), and the
    /// absolute silence after the fall (chapter 5), which silences everything including UI.
    /// </summary>
    public class LuluAudio : MonoBehaviour
    {
        static LuluAudio inst;
        public static LuluAudio I
        {
            get
            {
                if (inst == null)
                {
                    inst = FindAnyObjectByType<LuluAudio>();
                    if (inst == null) inst = new GameObject("LuluAudio").AddComponent<LuluAudio>();
                }
                return inst;
            }
        }

        class Entry { public AudioSource src; public Bus bus; public float baseVol; public bool oneShot; }
        readonly List<Entry> entries = new List<Entry>();
        readonly Dictionary<AudioSource, Entry> lookup = new Dictionary<AudioSource, Entry>();
        readonly Stack<AudioSource> pool = new Stack<AudioSource>();

        /// <summary>Target duck of the World bus (1 = none, 0.3 = calibrating).</summary>
        public static float WorldDuckTarget = 1f;
        public static float WorldDuck = 1f;
        /// <summary>Multiplies everything. 0 = absolute silence.</summary>
        public static float Master = 1f;
        /// <summary>Extra music multiplier the chapters use (e.g. the hard stop at the white disc).</summary>
        public static float MusicScale = 1f;

        public static bool Silenced { get; private set; }

        /// <summary>
        /// Chapter 5, the fall (L04): from this moment every sound is zero, the UI's included, until the player
        /// taps. Master silences everything that goes through here (one-shots, loops, stems, the synth, the queue
        /// harmony, the palm voice); the listener volume is the net under it, for any source that does not.
        /// </summary>
        public static void AbsoluteSilence(bool on)
        {
            Silenced = on;
            Master = on ? 0f : 1f;
            AudioListener.volume = on ? 0f : 1f;
            var a = inst != null ? inst : FindAnyObjectByType<LuluAudio>();
            if (a != null) a.Apply();       // now, not on the next frame
        }

        void Awake() { if (inst == null) inst = this; }
        void OnDestroy() { if (inst == this) inst = null; }

        public static float BusVolume(Bus b)
        {
            switch (b)
            {
                case Bus.Music: return Settings.Music * MusicScale * Master;
                case Bus.Voice: return Settings.Voice * Master;
                case Bus.World: return Settings.Sfx * WorldDuck * Master;
                default: return Settings.Sfx * Master;
            }
        }

        AudioSource NewSource()
        {
            if (pool.Count > 0)
            {
                var s = pool.Pop();
                if (s != null) { s.gameObject.SetActive(true); return s; }
            }
            var go = new GameObject("sfx");
            go.transform.SetParent(transform, false);
            return go.AddComponent<AudioSource>();
        }

        public static AudioSource Play(AudioClip clip, Vector3? pos = null, float vol = 1f, Bus bus = Bus.Sfx, float pitch = 1f)
        {
            if (clip == null) return null;
            var a = I;
            var s = a.NewSource();
            s.transform.SetParent(a.transform, false);
            s.transform.position = pos ?? Vector3.zero;
            s.spatialBlend = pos.HasValue ? 1f : 0f;
            s.minDistance = 2f; s.maxDistance = 60f; s.rolloffMode = AudioRolloffMode.Logarithmic;
            s.clip = clip; s.loop = false; s.pitch = pitch;
            s.ignoreListenerPause = true;
            a.Register(s, bus, vol, true);
            s.Play();
            return s;
        }

        /// <summary>Like Play (2D), but starting at a dspTime: sample-accurate beside the synth's notes (the Sound Garden's
        /// real sound on the woodblock's beat).</summary>
        public static AudioSource PlayScheduled(AudioClip clip, double dspTime, float vol = 1f, Bus bus = Bus.Sfx)
        {
            if (clip == null) return null;
            var a = I;
            var s = a.NewSource();
            s.transform.SetParent(a.transform, false);
            s.spatialBlend = 0f;
            s.clip = clip; s.loop = false; s.pitch = 1f;
            s.ignoreListenerPause = true;
            a.Register(s, bus, vol, true);
            s.PlayScheduled(dspTime);
            return s;
        }

        public static AudioSource Loop(AudioClip clip, Transform parent, float vol, Bus bus, bool spatial = true, float minDist = 2f, float maxDist = 40f)
        {
            if (clip == null) return null;
            var go = new GameObject("loop_" + clip.name);
            if (parent != null) go.transform.SetParent(parent, false);
            var s = go.AddComponent<AudioSource>();
            s.clip = clip; s.loop = true; s.spatialBlend = spatial ? 1f : 0f;
            s.minDistance = minDist; s.maxDistance = maxDist; s.rolloffMode = AudioRolloffMode.Linear;
            s.dopplerLevel = 0f;
            I.Register(s, bus, vol, false);
            s.Play();
            return s;
        }

        public void Register(AudioSource s, Bus bus, float vol, bool oneShot = false)
        {
            if (lookup.TryGetValue(s, out var e)) { e.bus = bus; e.baseVol = vol; e.oneShot = oneShot; }
            else { e = new Entry { src = s, bus = bus, baseVol = vol, oneShot = oneShot }; entries.Add(e); lookup[s] = e; }
            s.volume = vol * BusVolume(bus);
        }

        public static void SetVolume(AudioSource s, float vol)
        {
            if (s != null && I.lookup.TryGetValue(s, out var e)) e.baseVol = vol;
        }

        public static float GetVolume(AudioSource s) => s != null && I.lookup.TryGetValue(s, out var e) ? e.baseVol : 0f;

        void Update()
        {
            WorldDuck = Mathf.MoveTowards(WorldDuck, WorldDuckTarget, Time.unscaledDeltaTime * 3f);
            Apply();
        }

        /// <summary>Every registered source's volume = its own level × its bus. Public so a test can call it.</summary>
        public void Apply()
        {
            for (int i = entries.Count - 1; i >= 0; i--)
            {
                var e = entries[i];
                if (e.src == null) { entries.RemoveAt(i); continue; }
                if (e.oneShot && !e.src.isPlaying && e.src.time == 0f && !AudioListener.pause)
                {
                    entries.RemoveAt(i); lookup.Remove(e.src);
                    e.src.gameObject.SetActive(false);
                    pool.Push(e.src);
                    continue;
                }
                e.src.volume = e.baseVol * BusVolume(e.bus);
            }
        }
    }
}
