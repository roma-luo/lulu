using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Dynamic music (plan 02, "Systems"): named layers that fade in as sounds are collected,
    /// fall away in the concert hall and are stripped one by one on the stair.
    /// Runs on an eighth-note grid in dspTime. The layers are placeholders for the AI stems;
    /// a stem with the same name in Resources/Music/ can replace a synth layer later.
    /// </summary>
    public class MusicDirector : MonoBehaviour
    {
        public SynthEngine engine;
        public float bpm = 72f;
        public bool running = true;

        class Layer
        {
            public string name; public float level, target, fade = 2f;
            public Action<long, double, float> play;
            public AudioSource stem;     // a real stem replaces the synth layer
            public double start = -1;    // dspTime the stem was scheduled to start (its loop counts from here)
            public string scene;         // a Sound Garden stem: the scene it belongs to ("s1".."s4"), else null
        }

        readonly Dictionary<string, Layer> layers = new Dictionary<string, Layer>();
        double nextStep = -1;
        long step;
        readonly Queue<(double t, long beat)> beatQueue = new Queue<(double, long)>();
        readonly System.Random rng = new System.Random(7);

        /// <summary>Fires on the main thread on every beat (quarter note). Used by the climb.</summary>
        public event Action<long> Beat;
        public double LastBeatDsp { get; private set; }
        /// <summary>Testing only: the automated run-through plays at several times speed, and the beat has to keep up.</summary>
        public static float TempoScale = 1f;
        public double BeatLen => 60.0 / (bpm * Mathf.Max(0.01f, TempoScale));
        public double StepLen => 30.0 / (bpm * Mathf.Max(0.01f, TempoScale));

        /// <summary>The distant 0 and 1 is audible (off during the opening's black, which has its own single far note).</summary>
        public bool farBox;
        /// <summary>Chapter 4: once the music box has slipped, every bar carries one late breath.</summary>
        public bool slipped;
        /// <summary>Chapter 5, step 50: the music box loses its highs.</summary>
        public bool boxLow;

        static readonly int[][] chords = { new[] { 50, 54, 57 }, new[] { 47, 50, 54 }, new[] { 43, 47, 50 }, new[] { 45, 49, 52 } };

        int[] Chord(long s) => chords[(int)((s / 8) % 4)];

        void Awake()
        {
            if (engine == null) engine = GetComponent<SynthEngine>();
            Define();
            LoadStems();
        }

        /// <summary>
        /// AI stems: an AudioClip at Resources/Music/&lt;layer name&gt; (e.g. Music/ch3_marimba) replaces that synth layer.
        /// All stems start on the same dsp tick and loop, so stems of equal length stay in sync; the layer level
        /// becomes the stem's volume.
        /// </summary>
        void LoadStems()
        {
            double start = AudioSettings.dspTime + 0.5;
            int n = 0;
            foreach (var l in layers.Values)
            {
                var clip = Resources.Load<AudioClip>("Music/" + l.name);
                if (clip == null) continue;
                var go = new GameObject("stem_" + l.name);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.clip = clip; src.loop = true; src.spatialBlend = 0f; src.playOnAwake = false; src.ignoreListenerPause = true;
                LuluAudio.I.Register(src, Bus.Music, 0f);
                l.stem = src; n++;
                // (2026-11-30) a Sound Garden scene's stems start together when Lulu comes near that scene (StartScene) and
                // stop once it is behind her and they are silent: 4 scenes x 5 stems all looping from the start would be
                // 20 voices at volume 0 next to Unity's 32 real ones. The beds and the rest start now, as before.
                l.scene = GardenScene(l.name);
                if (l.scene == null) { src.PlayScheduled(start); l.start = start; }
            }
            if (n > 0) Debug.Log($"[Lulu] {n} music stems loaded");
            beds = layers["bed_d"].stem != null || layers["bed_e"].stem != null || layers["bed_f"].stem != null;
        }

        // ---------- beds: the chosen AI tracks (D, E, F) under the game until real stems exist ----------
        // A bed plays the whole track in a loop. While beds are in, the synth's melodic layers feed their bed
        // instead of playing (more of them on = a louder bed); the synth layers that ARE gameplay keep playing:
        // the collected sounds' rhythms, the music box and its late breath, the march, the heartbeat.
        static readonly Dictionary<string, string> bedFor = new Dictionary<string, string>
        {
            { "ch2_harp", "bed_d" }, { "ch2_flute", "bed_d" }, { "theme", "bed_d" }, { "summit", "bed_d" },
            { "ch3_strings", "bed_e" }, { "ch3_guitar", "bed_e" }, { "ch3_marimba", "bed_e" }, { "ch3_harp", "bed_e" },
            { "ch3_flute", "bed_e" }, { "ch3_climax", "bed_e" }, { "ch5_climax", "bed_e" },
            { "ch5_strings", "bed_f" }, { "epilogue", "bed_f" },
        };
        static readonly Dictionary<string, float> bedBpm = new Dictionary<string, float> { { "bed_d", 60f }, { "bed_e", 56f }, { "bed_f", 58f } };
        readonly Dictionary<string, float> feeders = new Dictionary<string, float>();
        bool beds;

        void UpdateBed(string bed, float fade)
        {
            int n = 0;
            foreach (var kv in feeders) if (bedFor[kv.Key] == bed && kv.Value > 0.01f) n++;
            float level = n == 0 ? 0f : Mathf.Clamp01(0.55f + 0.09f * n);
            if (layers.TryGetValue(bed, out var l)) { l.target = level; l.fade = Mathf.Max(0.01f, fade); }
            // the rhythm layers follow the bed's tempo (the climb sets its own 50 bpm afterwards)
            if (n > 0 && follow == null && bedBpm.TryGetValue(bed, out var b)) bpm = b;
        }

        // ---- the Sound Garden's scene music (Docs/SOUND_GARDEN.md) ----
        // The beat grid (Beat, LastBeatDsp, what the garden puts "on the bar") follows the scene's real music:
        // - one of Roma's beds (the lotus river keeps bed_e): its measured tempo and bar lines; the bed plays as before;
        // - or a scene's own garden base stem (a Suno song made for the garden): the beds then step aside.
        Layer follow;
        double followOffset;
        bool resync;

        bool IsBed(Layer l) => l != null && bedBpm.ContainsKey(l.name);

        /// <summary>
        /// Make the beat grid follow a looping stem, or null to let go. firstBar: seconds into the clip of a bar line
        /// (beat 0); bars repeat every 4 beats from there, also backwards, and the count starts again at each loop.
        /// </summary>
        public void FollowStem(string name, float stemBpm, float firstBar = 0f, float fade = 4f)
        {
            Layer l = null;
            if (!string.IsNullOrEmpty(name) && (!layers.TryGetValue(name, out l) || l.stem == null)) l = null;
            if (l == follow && (l == null || System.Math.Abs(followOffset - firstBar) < 1e-4)) return;
            bool wasGardenBase = follow != null && !IsBed(follow);
            follow = l; followOffset = firstBar;
            if (follow != null) { bpm = stemBpm; resync = true; }
            if (follow != null && !IsBed(follow))
            {
                foreach (var bed in new[] { "bed_d", "bed_e", "bed_f" })
                    if (layers.TryGetValue(bed, out var b)) { b.target = 0f; b.fade = Mathf.Max(0.01f, fade); }
            }
            else if (wasGardenBase && beds)
                foreach (var bed in new[] { "bed_d", "bed_e", "bed_f" }) UpdateBed(bed, fade);
        }

        /// <summary>Diagnostics (Lulu/Sound Garden/What is playing): every layer that is up or coming up, and how it sounds.</summary>
        public string Report()
        {
            var sb = new System.Text.StringBuilder($"bpm {bpm:F2}, beat grid follows {(follow != null ? follow.name : "-")}, beds {beds}\n");
            foreach (var l in layers.Values)
                if (l.level > 0.01f || l.target > 0.01f)
                    sb.Append($"  layer {l.name}: {l.level:F2} -> {l.target:F2} ({(l.stem != null ? "stem " + (l.stem.clip != null ? l.stem.clip.name : "?") : "SYNTH notes")})\n");
            return sb.ToString();
        }

        /// <summary>
        /// (Eva 2026-11-30) A Sound Garden layer coming in (an element's instruments, a scene's full part) rises along a
        /// squared curve: quiet for most of the first half, then fuller, instead of most of the change in the first
        /// moments (a straight line in amplitude reads as a jump: the lone piano "came in suddenly"). Others: as they were.
        /// </summary>
        static float GardenCurve(Layer l)
        {
            bool garden = l.name.StartsWith("garden_full_") || (l.name.Length > 3 && l.name[0] == 's' && l.name[2] == '_' && l.name[1] >= '1' && l.name[1] <= '4');
            return garden ? l.level * l.level : l.level;
        }

        /// <summary>The stem the beat grid follows, or null.</summary>
        public string Following => follow != null ? follow.name : null;

        /// <summary>Beat count into the followed stem's loop at a dspTime (fractional), or -1.</summary>
        public double StemBeatAt(double dsp)
        {
            if (follow == null || follow.start < 0 || follow.stem.clip == null) return -1;
            double len = (double)follow.stem.clip.samples / follow.stem.clip.frequency;
            double pos = (dsp - follow.start) % len; if (pos < 0) pos += len;
            // beats from the bar line at followOffset, moved back by whole bars so the count is never negative
            double barLen = 4.0 * BeatLen;
            double from = followOffset - System.Math.Ceiling(followOffset / barLen) * barLen;
            return (pos - from) / BeatLen;
        }

        /// <summary>The Sound Garden scene a layer belongs to: "s2" for s2_frog, garden_amb_s2, garden_full_s2 ...; else null.</summary>
        public static string GardenScene(string layer)
        {
            if (string.IsNullOrEmpty(layer)) return null;
            if (layer.StartsWith("garden_") && layer.Length >= 3)
            {
                string sc = layer.Substring(layer.Length - 2);
                return sc[0] == 's' && sc[1] >= '1' && sc[1] <= '4' ? sc : null;
            }
            return layer.Length > 3 && layer[0] == 's' && layer[1] >= '1' && layer[1] <= '4' && layer[2] == '_' ? layer.Substring(0, 2) : null;
        }

        string activeScene;

        // (Eva 2026-11-30) a Sound Garden scene's own volume on top of its layers' levels: between two scenes SoundGarden
        // crosses them over with it (the old scene's music going as the new one's ambience comes), 1 otherwise
        readonly Dictionary<string, float> sceneGain = new Dictionary<string, float>();
        public void SetSceneGain(string scene, float gain) { if (!string.IsNullOrEmpty(scene)) sceneGain[scene] = Mathf.Clamp01(gain); }
        public float GetSceneGain(string scene) => !string.IsNullOrEmpty(scene) && sceneGain.TryGetValue(scene, out var g) ? g : 1f;
        float SceneGain(Layer l) => l.scene != null && sceneGain.TryGetValue(l.scene, out var g) ? g : 1f;

        /// <summary>
        /// (2026-11-30) Starts every stem of a Sound Garden scene together, on one dsp tick, so its loops stay sample-locked
        /// (a scene's element layers and its full part are cut from one song, the same length). Called by SoundGarden when
        /// that scene is around; does nothing while they play. The other scenes' stems stop once they are silent.
        /// </summary>
        public void StartScene(string scene)
        {
            activeScene = scene;
            if (string.IsNullOrEmpty(scene)) return;
            bool any = false, all = true;
            foreach (var l in layers.Values)
                if (l.stem != null && l.scene == scene) { if (l.stem.isPlaying) any = true; else all = false; }
            if (all) return;
            double t = AudioSettings.dspTime + 0.2;
            foreach (var l in layers.Values)
                if (l.stem != null && l.scene == scene)
                {
                    if (any) l.stem.Stop();       // (only if some had stopped: start them all again, together)
                    l.stem.PlayScheduled(t); l.start = t;
                }
            if (follow != null && follow.scene == scene) resync = true;
        }

        void Define()
        {
            Add("bed_d", (s, t, l) => { });
            Add("bed_e", (s, t, l) => { });
            Add("bed_f", (s, t, l) => { });
            // 0 and 1, very far away, from the wasteland on; clearer the nearer the tower (0.8, F04). One note a beat.
            Add("far_box", (s, t, l) => { if (s % 2 == 0) engine.Schedule(t, Inst.MusicBox, (s / 2) % 2 == 0 ? 81 : 76, 0.3f * l); });
            // chapter 1 has no sequenced music: the piano single notes are played by footsteps.
            Add("ch2_harp", (s, t, l) => { var c = Chord(s); engine.Schedule(t, Inst.Harp, c[(int)(s % 3)] + 24, 0.35f * l); });
            Add("ch2_flute", (s, t, l) => { if (s % 4 == 0) engine.Schedule(t, Inst.Flute, Theme.Note((int)(s / 4)) + 12, 0.25f * l, (float)BeatLen * 1.8f); });
            Add("ch2_pages", (s, t, l) => { if (s % 2 == 0) engine.Schedule(t, Inst.Shaker, 60, 0.5f * l); });               // quarter notes
            Add("ch2_steps", (s, t, l) => engine.Schedule(t, Inst.Woodblock, 84, 0.4f * l));                                   // eighth notes
            Add("ch2_talk", (s, t, l) => { if (s % 8 == 0) { var c = Chord(s); engine.Schedule(t, Inst.Cello, c[0] - 12, 0.5f * l, (float)BeatLen * 3.8f); engine.Schedule(t, Inst.Clarinet, c[1] + 12, 0.25f * l, (float)BeatLen * 3.5f); } });
            // Xiaohe's motif: xylophone and piano, each note late by a different amount (F02)
            Add("theme", (s, t, l) =>
            {
                if (s % 2 != 0) return;
                double late = rng.NextDouble() * 0.35 * BeatLen;
                int n = Theme.Note((int)(s / 2));
                engine.Schedule(t + late, Inst.Xylo, n + 12, 0.45f * l);
                if (s % 4 == 0) engine.Schedule(t + late * 1.4, Inst.Piano, n, 0.35f * l);
            });
            // chapter 3
            Add("ch3_strings", (s, t, l) => { if (s % 8 == 0) foreach (var n in Chord(s)) engine.Schedule(t, Inst.Strings, n, 0.25f * l, (float)BeatLen * 4f); });
            Add("ch3_guitar", (s, t, l) => { var c = Chord(s); engine.Schedule(t, Inst.Guitar, c[(int)((s * 2) % 3)] + 12, 0.3f * l); });
            Add("ch3_marimba", (s, t, l) => { if (s % 3 != 1) { var c = Chord(s); engine.Schedule(t, Inst.Marimba, c[(int)(s % 3)] + 24, 0.35f * l); } });
            Add("ch3_harp", (s, t, l) => { if (s % 16 == 0) { var c = Chord(s); for (int i = 0; i < 8; i++) engine.Schedule(t + i * 0.06, Inst.Harp, c[i % 3] + 12 * (1 + i / 3), 0.3f * l); } });
            Add("ch3_flute", (s, t, l) => { if (s % 3 == 0) engine.Schedule(t + (s % 2 == 0 ? 0 : StepLen * 0.5), Inst.Flute, Theme.Note((int)s) + 24, 0.25f * l, (float)StepLen * 1.5f); });
            Add("ch3_perc", (s, t, l) => { if (s % 2 == 1) engine.Schedule(t, Inst.Shaker, 60, 0.45f * l); if (s % 8 == 3) engine.Schedule(t + StepLen * 0.3, Inst.Woodblock, 79, 0.4f * l); });
            Add("ch3_climax", (s, t, l) => { if (s % 8 == 0) { var c = Chord(s); engine.Schedule(t, Inst.Horn, c[0], 0.4f * l, (float)BeatLen * 3.8f); engine.Schedule(t, Inst.Strings, c[2] + 12, 0.3f * l, (float)BeatLen * 3.8f); engine.Schedule(t, Inst.Cello, c[0] - 12, 0.4f * l, (float)BeatLen * 3.8f); } });
            // chapter 4: the cold music box, 0 and 1, perfect
            Add("ch4_box", (s, t, l) => { int n = (s % 2 == 0) ? 81 : 76; if (boxLow) n -= 24; engine.Schedule(t, Inst.MusicBox, n, 0.45f * l); });
            Add("ch4_march", (s, t, l) => { if (s % 2 == 0) engine.Schedule(t, Inst.Heart, 40, 0.5f * l); });
            Add("ch4_breath", (s, t, l) => { if (slipped && s % 8 == 2) engine.Schedule(t + StepLen * (0.4 + rng.NextDouble() * 0.6), Inst.Harp, 69, 0.4f * l); });
            // chapter 5
            Add("ch5_strings", (s, t, l) => { if (s % 8 == 0) engine.Schedule(t, Inst.Strings, Chord(s)[0] - 12, 0.3f * l, (float)BeatLen * 4f); });
            Add("heart", (s, t, l) => { if (s % 2 == 0) engine.Schedule(t, Inst.Heart, 36, 0.7f * l); });
            Add("ch5_climax", (s, t, l) =>
            {
                var c = Chord(s);
                if (s % 8 == 0) { engine.Schedule(t, Inst.Horn, c[0] + 12, 0.4f * l, (float)BeatLen * 3.8f); engine.Schedule(t, Inst.Cello, c[0] - 12, 0.5f * l, (float)BeatLen * 3.8f); foreach (var n in c) engine.Schedule(t, Inst.Strings, n + 12, 0.25f * l, (float)BeatLen * 3.9f); }
                engine.Schedule(t, Inst.Harp, c[(int)(s % 3)] + 24, 0.3f * l);
                if (s % 2 == 0) engine.Schedule(t + rng.NextDouble() * 0.2 * BeatLen, Inst.Xylo, Theme.Note((int)(s / 2)) + 12, 0.35f * l);
            });
            Add("summit", (s, t, l) =>
            {
                if (s % 4 == 0) engine.Schedule(t + rng.NextDouble() * 0.3 * BeatLen, Inst.Clarinet, Theme.Note((int)(s / 4)) + 12, 0.3f * l, (float)BeatLen * 1.6f);
                if (s % 8 == 0) foreach (var n in Chord(s)) engine.Schedule(t, Inst.Piano, n, 0.2f * l);
            });
            // the Sound Garden (Docs/SOUND_GARDEN.md): one layer per element and a base per scene, all silent until a
            // Suno stem of the same name is in Resources/Music/ (the rhythm a player taps is not music: see MethodRhythm)
            foreach (var g in RhythmBook.All) Add(g.Layer, (s, t, l) => { });
            foreach (var sc in RhythmBook.Scenes) Add("garden_base_" + sc, (s, t, l) => { });
            // (Eva 2026-11-30) a scene starts with its ambience only; the "full" layer comes in once all its sounds are collected
            foreach (var sc in RhythmBook.Scenes) Add("garden_amb_" + sc, (s, t, l) => { });
            foreach (var sc in RhythmBook.Scenes) Add("garden_full_" + sc, (s, t, l) => { });
            // epilogue: solo piano, the journey backwards
            Add("epilogue", (s, t, l) => { if (s % 3 == 0) engine.Schedule(t + rng.NextDouble() * 0.2 * BeatLen, Inst.Piano, Theme.Note(1000 - (int)(s / 3)) + 12, 0.35f * l); });
        }

        /// <summary>The stems' level while a sound is held (1 = not pressed down).</summary>
        public static float ListenDuck = 0.25f;
        float listenDuck = 1f;

        readonly HashSet<string> silent = new HashSet<string>();

        /// <summary>A Sound Garden scene that is not around and whose stems are all silent (and staying so) stops playing them.</summary>
        void StopSilentScenes()
        {
            silent.Clear();
            foreach (var l in layers.Values)
                if (l.stem != null && l.scene != null && l.scene != activeScene && l.stem.isPlaying) silent.Add(l.scene);
            if (silent.Count == 0) return;
            foreach (var l in layers.Values)
                if (l.stem != null && l.scene != null && silent.Contains(l.scene) && (l.level > 0.001f || l.target > 0.001f)) silent.Remove(l.scene);
            foreach (var l in layers.Values)
                if (l.stem != null && l.scene != null && silent.Contains(l.scene) && l.stem.isPlaying && l != follow) { l.stem.Stop(); l.start = -1; }
        }

        void Add(string name, Action<long, double, float> play) { layers[name] = new Layer { name = name, play = play }; }

        /// <summary>Fade a layer towards a level (0..1) over `fade` seconds.</summary>
        public void Set(string name, float level, float fade = 2f)
        {
            if (beds && bedFor.TryGetValue(name, out var bed) && layers[bed].stem != null)
            {
                feeders[name] = level;
                if (follow == null || IsBed(follow)) UpdateBed(bed, fade);
                return;
            }
            if (layers.TryGetValue(name, out var l)) { l.target = level; l.fade = Mathf.Max(0.01f, fade); }
            else Debug.LogWarning("[Lulu] unknown music layer " + name);
        }

        public float Level(string name) => layers.TryGetValue(name, out var l) ? l.level : 0f;

        static readonly float[] rmsBuf = new float[256];
        /// <summary>(2026-11-30, read only: the Sound Garden's fluid groove) how loud a layer's stem sounds now: the RMS of its
        /// last output samples (after its volume), 0 for a silent, stopped or synth layer.</summary>
        public float Loudness(string name)
        {
            if (!layers.TryGetValue(name, out var l) || l.stem == null || !l.stem.isPlaying || l.level <= 0.001f) return 0f;
            l.stem.GetOutputData(rmsBuf, 0);
            float s = 0f;
            for (int i = 0; i < rmsBuf.Length; i++) s += rmsBuf[i] * rmsBuf[i];
            return Mathf.Sqrt(s / rmsBuf.Length);
        }

        /// <summary>A real stem replaced this layer (Resources/Music/&lt;name&gt;).</summary>
        public bool HasStem(string name) => layers.TryGetValue(name, out var l) && l.stem != null;

        public void SilenceAll(float fade = 0.01f)
        {
            feeders.Clear();
            foreach (var l in layers.Values) { l.target = 0f; l.fade = fade; if (fade <= 0.02f) l.level = 0f; }
            if (fade <= 0.02f) engine.StopAll();
        }

        /// <summary>The dspTime of the next beat at or after `from`.</summary>
        public double NextBeatAfter(double from)
        {
            if (LastBeatDsp <= 0) return from;
            double n = LastBeatDsp;
            while (n < from) n += BeatLen;
            return n;
        }

        void Update()
        {
            if (engine == null) return;
            float dt = Time.unscaledDeltaTime;
            // the far music box follows how close Lulu is to the tower, chapters 1 to 3; the hall has the real one
            var g = Game.I;
            bool far = farBox && g != null && g.lulu != null && (g.chapter == Chapter.Wasteland || g.chapter == Chapter.Library || g.chapter == Chapter.River);
            if (layers.TryGetValue("far_box", out var fb))
            {
                fb.target = far ? Mathf.Lerp(0.12f, 0.6f, Mathf.InverseLerp(0f, 1680f, g.lulu.transform.position.z)) : 0f;
                // a Sound Garden scene with its own music starts from its ambience alone: the far music box waits outside it
                if (follow != null && !IsBed(follow)) fb.target = 0f;
                fb.fade = 3f;
            }
            // (Eva 2026-11-30) while a sound is being listened to and tapped, the music and the ambience step well back, so its
            // own sound and the woodblock are clear (the woodblock is the synth's, not a stem, so it is not pressed down)
            var cm = CalibrationManager.I;
            listenDuck = Mathf.MoveTowards(listenDuck, cm != null && cm.Busy ? ListenDuck : 1f, dt * 2.5f);
            foreach (var l in layers.Values)
            {
                l.level = Mathf.MoveTowards(l.level, l.target, dt / l.fade);
                if (l.stem != null) LuluAudio.SetVolume(l.stem, GardenCurve(l) * listenDuck * SceneGain(l));
            }
            StopSilentScenes();

            double now = AudioSettings.dspTime;
            if (follow != null && (resync || nextStep < 0 || nextStep < now - 1.0))
            {
                // put the next beat on the stem's own next beat, numbered as the stem counts (beat % 4 == 0 is its bar line)
                double sb = StemBeatAt(now + 0.1);
                if (sb >= 0)
                {
                    long nb = (long)System.Math.Ceiling(sb);
                    nextStep = now + 0.1 + (nb - sb) * BeatLen;
                    step = nb * 2; beatQueue.Clear(); resync = false;
                }
            }
            if (nextStep < 0 || nextStep < now - 1.0) nextStep = now + 0.1;
            while (running && nextStep < now + 0.2)
            {
                foreach (var l in layers.Values)
                    if (l.level > 0.01f && l.stem == null) l.play(step, nextStep, l.level);
                if (step % 2 == 0) beatQueue.Enqueue((nextStep, step / 2));
                step++;
                nextStep += StepLen;
            }
            while (beatQueue.Count > 0 && beatQueue.Peek().t <= now)
            {
                var b = beatQueue.Dequeue();
                LastBeatDsp = b.t;
                Beat?.Invoke(b.beat);
            }
        }
    }
}
