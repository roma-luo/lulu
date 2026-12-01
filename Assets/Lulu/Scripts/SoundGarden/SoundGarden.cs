using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// The beat and the growth the world moves with (like `Wind`, one for the whole world). SoundGarden writes it
    /// every frame; BeatSway, the meadow's grass and flowers (AlpinePlant.hlsl) and the river's leaves (LuluRiver.hlsl)
    /// read it. Before anything in the current scene is collected the world holds its breath; each collected element
    /// adds a third, so with all three the plants dance on the beat.
    /// </summary>
    public static class Groove
    {
        /// <summary>Beats since the music started (smooth, for pictures).</summary>
        public static double Beats;
        /// <summary>0..1: share of the current scene's elements collected, eased in with their music.</summary>
        public static float Energy;
        /// <summary>The scene the nearest garden sound belongs to ("s1".."s4"), empty = none around.</summary>
        public static string Scene = "";
        public static int BeatsPerBar = 4;

        public static float BeatPhase => (float)(Beats - System.Math.Floor(Beats));
        public static float BeatPulse => Mathf.Exp(-BeatPhase * 7f);

        // ---------------- the look (to test): change them here, or live from a debug script
        /// <summary>Meadow plants: sway in metres at 1 m height, all three collected.</summary>
        public static float PlantSway = 0.07f;
        /// <summary>River leaves: degrees, all three collected.</summary>
        public static float LeafSway = 4f;
        /// <summary>Beats for one sway back and forth.</summary>
        public static float BeatsPerSway = 2f;
        /// <summary>
        /// Before anything is collected, the world's own wind keeps (1 − this) of its strength: 1 = perfectly still
        /// (Eva's "屏息"), 0 = untouched. Only while a garden scene is around.
        /// </summary>
        public static float HoldBreath = 0.85f;

        static readonly Dictionary<string, float> levels = new Dictionary<string, float>();
        public static float Level(string elementId) => !string.IsNullOrEmpty(elementId) && levels.TryGetValue(elementId, out var v) ? v : 0f;
        internal static void SetLevel(string id, float v) => levels[id] = v;

        // ---------------- (2026-11-30) the fluid groove (GrooveFluid, GrooveFx; PAINTERLY_RECIPE §11)
        /// <summary>Its numbers (Tuning.groove; -groovefx json overrides them live).</summary>
        public static GrooveFx Fx => Tuning.I.groove;
        /// <summary>The groove's own clock (s): the audio clock, or game time while frames are captured. Stops while silenced.</summary>
        public static double Seconds;
        /// <summary>Seconds of one beat of the scene's music now.</summary>
        public static float BeatSeconds = 1f;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Beats = 0; Energy = 0; Scene = ""; levels.Clear(); Seconds = 0; BeatSeconds = 1f; }
    }

    /// <summary>
    /// Runs the Sound Garden (Docs/SOUND_GARDEN.md) next to the game's own systems; added by Game on 00_Boot.
    /// - Collected (a CalibrationManager success on a source with a garden element): its music layer comes in on the
    ///   next bar over 1.5 bars (MusicDirector layer = the element id; silent until a Suno stem sits at
    ///   Resources/Music/&lt;id&gt;), its real recording plays once, then returns now and then on its rule.
    /// - Before it is collected, its real recording sounds from where it is every few seconds, so it can be found.
    /// - The scene's base layer (Resources/Music/garden_base_&lt;scene&gt;) is up while that scene's sounds are around.
    /// - (2026-11-30) Every scene grows the same way, from its ambience (garden_amb_sN) through its three element layers
    ///   (Resources/Music/sN_*) to its full part (garden_full_sN): 1 花海山, 2 荷花河, 3 岩壁日落 (the gorge), 4 沙漠湖夜.
    /// - Groove: the beat and the scene's growth, and the shader global _LuluGroove.
    /// - While listening (MethodRhythm) the element's name, if MethodRhythm.ShowName.
    /// Real recordings: Resources/Audio/garden/&lt;id&gt;/*.wav (any names; the first one alphabetically is the moment of collecting).
    /// </summary>
    public class SoundGarden : MonoBehaviour
    {
        public static SoundGarden I { get; private set; }

        [Tooltip("Bars the music layer takes to come in (Eva 2026-11-30: 1.5 was too sudden for the lone piano)")] public float fadeBars = 3f;
        [Tooltip("Seconds between the real sound calling from an uncollected source (min, max)")] public Vector2 callEvery = new Vector2(3.5f, 7f);
        [Tooltip("How loud that call is")] public float callVolume = 0.5f;
        [Tooltip("Without a recording yet, an uncollected garden sound calls with a woodblock playing its rhythm, this loud")]
        public float woodCallVolume = 0.35f;
        [Tooltip("An uncollected garden sound shows a faint light from this far (m); it fades out by beaconFar")]
        public float beaconNear = 25f, beaconFar = 40f;
        [Tooltip("How bright that light is at most")] public float beaconAlpha = 0.6f;

        class Live
        {
            public GardenElement e;
            public AudioClip[] clips;
            public bool collected;
            public double unlockDsp = -1;
            public double nextAmbient = -1;
            public float level;
        }

        readonly Dictionary<string, Live> live = new Dictionary<string, Live>();
        readonly List<SoundSource> scratch = new List<SoundSource>();
        MusicDirector music;
        long beatIndex;
        double beatDsp = -1;
        double clock;
        string baseOn = "";
        float energyShown;
        static readonly int GrooveId = Shader.PropertyToID("_LuluGroove");

        void Awake() { I = this; }
        void OnDestroy() { if (I == this) I = null; Shader.SetGlobalVector(GrooveId, Vector4.zero); }

        void Start()
        {
            var g = Game.I;
            if (g != null && g.calibration != null) g.calibration.SessionEnded += OnSession;
            if (g != null) music = g.music;
            if (music != null) music.Beat += OnBeat;
            SceneManager.sceneLoaded += OnSceneLoaded;
            GardenPlacements.PlaceLoaded();
        }

        void OnDisable()
        {
            var g = Game.I;
            if (g != null && g.calibration != null) g.calibration.SessionEnded -= OnSession;
            if (music != null) music.Beat -= OnBeat;
            SceneManager.sceneLoaded -= OnSceneLoaded;
        }

        void OnSceneLoaded(Scene scene, LoadSceneMode mode) => GardenPlacements.Place(scene);

        /// <summary>Whether this element has been collected (its layer is coming in or in).</summary>
        public bool Collected(GardenElement e) => e != null && live.TryGetValue(e.id, out var l) && l.collected;

        Live Get(GardenElement e)
        {
            if (!live.TryGetValue(e.id, out var l))
            {
                var clips = Resources.LoadAll<AudioClip>(e.ClipFolder);
                System.Array.Sort(clips, (a, b) => string.CompareOrdinal(a.name, b.name));
                l = new Live { e = e, clips = clips };
                live[e.id] = l;
            }
            return l;
        }

        void OnBeat(long b) { beatIndex = b; beatDsp = AudioSettings.dspTime; }

        double BeatLen => music != null ? music.BeatLen : 60.0 / 60.0;

        double NextBarDsp(GardenElement e)
        {
            double now = AudioSettings.dspTime;
            if (music == null || music.LastBeatDsp <= 0) return now + 0.05;
            int bar = Mathf.Max(1, e.beatsPerBar);
            long toBar = (bar - (beatIndex + 1) % bar) % bar;          // beats from the next beat to the next bar line
            double t = music.NextBeatAfter(now + 0.02) + toBar * BeatLen;
            return t;
        }

        void OnSession(SoundSource s, CalResult r, float held)
        {
            if (r != CalResult.Success || s == null) return;
            Collect(s);
        }

        /// <summary>(2026-11-30) An element was collected: the element and where its sound was (the fluid groove's wake starts
        /// there on the bar line its music comes in on).</summary>
        public static event System.Action<GardenElement, Vector3> ElementCollected;

        /// <summary>Test only (-groove-collect-all): collects a source's element the way a successful listening does
        /// (the same path as a CalibrationManager success; the source itself is not marked collected).</summary>
        public void CollectForTest(SoundSource s) { if (s != null) Collect(s); }

        void Collect(SoundSource s)
        {
            var e = RhythmBook.For(s);
            if (e == null) return;
            var l = Get(e);
            if (l.collected) return;
            l.collected = true;
            l.unlockDsp = NextBarDsp(e);
            if (l.clips.Length > 0 && l.clips[0] != null) LuluAudio.Play(l.clips[0], null, 0.9f, Bus.World);
            ScheduleAmbient(l, l.unlockDsp + BeatLen * e.beatsPerBar);
            Debug.Log($"[Lulu] garden: {e.id} collected, layer in at dsp {l.unlockDsp:F2}");
            GrooveFluid.Unlocked(e, s.transform.position, l.unlockDsp);
            ElementCollected?.Invoke(e, s.transform.position);
        }

        // ---- -groove-collect-all (test only): the chapter's three sounds collected one after another, no route needed
        static readonly bool collectAll = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-groove-collect-all") >= 0;
        float collectAllAt = -1f;
        /// <summary>-groove-collect-all: the game time the next element will be collected, and which (null = none / off).</summary>
        public float NextTestCollectAt { get; private set; } = -1f;
        public GardenElement NextTestCollect { get; private set; }

        void CollectAllForTest(string scene)
        {
            if (!collectAll) return;
            var g = Groove.Fx.general;
            if (string.IsNullOrEmpty(scene)) { NextTestCollect = null; NextTestCollectAt = -1f; return; }
            SoundSource next = null; GardenElement ne = null;
            foreach (var e in RhythmBook.All)
            {
                if (e.scene != scene || Collected(e)) continue;
                foreach (var s in CalibrationManager.Sources) if (s != null && RhythmBook.For(s) == e) { next = s; break; }
                if (next != null) { ne = e; break; }
            }
            if (next == null) { NextTestCollect = null; NextTestCollectAt = -1f; return; }
            if (collectAllAt < 0f) collectAllAt = Time.time + g.collectAllDelay;
            NextTestCollect = ne; NextTestCollectAt = collectAllAt;
            if (Time.time >= collectAllAt)
            {
                Debug.Log($"[Lulu] garden: -groove-collect-all collects {ne.id}");
                CollectForTest(next);
                collectAllAt = Time.time + g.collectAllGap;
            }
        }

        void ScheduleAmbient(Live l, double from)
        {
            var e = l.e;
            if (e.ambient == GardenAmbient.Off || l.clips.Length == 0) { l.nextAmbient = -1; return; }
            double bar = BeatLen * e.beatsPerBar;
            int bars = Random.Range(Mathf.Max(1, e.minBars), Mathf.Max(1, e.maxBars) + 1);
            if (e.ambient == GardenAmbient.Random) l.nextAmbient = from + bars * bar * Random.Range(0.7f, 1.3f);
            else
            {
                // on a bar line (from the beat clock), plus the element's offset
                double first = from;
                if (music != null && music.LastBeatDsp > 0)
                {
                    long beatsAhead = (long)System.Math.Ceiling((from - music.LastBeatDsp) / BeatLen);
                    long target = beatIndex + beatsAhead;
                    long pad = (e.beatsPerBar - target % e.beatsPerBar) % e.beatsPerBar;
                    first = music.LastBeatDsp + (beatsAhead + pad) * BeatLen;
                }
                l.nextAmbient = first + (bars - 1) * bar + e.offsetBeats * BeatLen;
            }
        }

        void Update()
        {
            double dsp = AudioSettings.dspTime;
            float dt = Time.unscaledDeltaTime;

            // the beat, smooth: count from the last beat the music reported
            // (while frames are captured with Time.captureDeltaTime the game runs off the audio clock: the beat then
            // counts game time, so the frames are evenly spaced in it; it falls back in line with the music afterwards)
            bool capturing = Time.captureDeltaTime > 0f;
            if (capturing) clock += Time.deltaTime / BeatLen;
            if (!capturing && music != null && music.LastBeatDsp > 0)
            {
                double target = beatIndex + (dsp - music.LastBeatDsp) / BeatLen;
                clock += dt / BeatLen;
                if (System.Math.Abs(target - clock) > 0.5) clock = target; else clock += (target - clock) * 0.1;
            }
            else if (!capturing) clock += dt / BeatLen;
            Groove.Beats = clock;

            // which garden scene is around: the nearest source that belongs to one
            string scene = NearestScene();
            Groove.Scene = scene;
            if (!string.IsNullOrEmpty(scene) && RhythmBook.SceneInfo.TryGetValue(scene, out var info)) Groove.BeatsPerBar = info.bar;

            // collected elements: layer volume on the bar, then the real sound now and then
            float sum = 0f;
            foreach (var l in live.Values)
            {
                if (!l.collected) continue;
                if (dsp >= l.unlockDsp)
                {
                    double bar = BeatLen * l.e.beatsPerBar;
                    float k = Mathf.Clamp01((float)((dsp - l.unlockDsp) / (fadeBars * bar)));
                    if (l.level == 0f && music != null) music.Set(l.e.Layer, 1f, (float)(fadeBars * bar));
                    l.level = Mathf.Max(l.level, k * k * (3f - 2f * k));
                }
                Groove.SetLevel(l.e.id, l.level);
                if (l.e.scene == scene) sum += l.level;
                if (l.nextAmbient > 0 && dsp >= l.nextAmbient - 0.03 && l.e.scene != scene) ScheduleAmbient(l, l.nextAmbient + 0.01);
                else if (l.nextAmbient > 0 && dsp >= l.nextAmbient - 0.03)
                {
                    // (heard only in its own scene: away from it the next one is just scheduled)
                    var clip = l.clips[Random.Range(0, l.clips.Length)];
                    var src = LuluAudio.Play(clip, null, l.e.volume, Bus.World, 1f + Random.Range(-l.e.pitchJitter, l.e.pitchJitter));
                    if (src != null) src.panStereo = Random.Range(-0.4f, 0.4f);
                    ScheduleAmbient(l, l.nextAmbient + 0.01);
                }
            }
            // all of a scene's sounds collected: its "full" layer (the grand part) swells in, two bars after the last layer
            if (!string.IsNullOrEmpty(scene) && music != null && music.HasStem("garden_full_" + scene))
            {
                if (!fullAt.ContainsKey(scene) && AllCollected(scene, out double lastUnlock))
                {
                    fullAt[scene] = lastUnlock + 2.0 * BeatLen * RhythmBook.SceneInfo[scene].bar;
                    Debug.Log($"[Lulu] garden: {scene} complete, full layer in at dsp {fullAt[scene]:F2}");
                }
                if (fullAt.TryGetValue(scene, out double fa) && dsp >= fa && music.Level("garden_full_" + scene) < 0.01f && !fullStarted.Contains(scene))
                {
                    fullStarted.Add(scene);
                    music.Set("garden_full_" + scene, 1f, (float)(2.0 * BeatLen * RhythmBook.SceneInfo[scene].bar));
                }
            }

            // the ambience steps back as the music grows, so each collected step is heard (Eva 2026-11-30)
            if (!string.IsNullOrEmpty(scene) && music != null && music.HasStem("garden_amb_" + scene))
            {
                int n = 0;
                foreach (var l in live.Values) if (l.collected && l.e.scene == scene && dsp >= l.unlockDsp) n++;
                if (fullStarted.Contains(scene)) n++;
                if (n != ambCount)
                {
                    ambCount = n;
                    music.Set("garden_amb_" + scene, AmbLevels[Mathf.Min(n, AmbLevels.Length - 1)], (float)(2.0 * BeatLen * RhythmBook.SceneInfo[scene].bar));
                }
            }

            int total = string.IsNullOrEmpty(scene) ? 0 : RhythmBook.CountIn(scene);
            float energy = total > 0 ? Mathf.Clamp01(sum / total) : 0f;
            energyShown = Mathf.MoveTowards(energyShown, energy, dt * 0.5f);
            Groove.Energy = energyShown;

            // the scene's base layer
            if (music != null && scene != baseOn)
            {
                if (!string.IsNullOrEmpty(baseOn))
                {
                    // leaving a scene: its music goes with it (the layers it grew, its full part, its ambience) ...
                    music.Set("garden_base_" + baseOn, 0f, 4f); music.Set("garden_amb_" + baseOn, 0f, 4f); music.Set("garden_full_" + baseOn, 0f, 4f);
                    foreach (var e in RhythmBook.All) if (e.scene == baseOn) music.Set(e.Layer, 0f, 4f);
                }
                if (!string.IsNullOrEmpty(scene))
                {
                    // ... and coming back, what was collected there comes back with it
                    foreach (var e in RhythmBook.All)
                        if (e.scene == scene && live.TryGetValue(e.id, out var back) && back.collected && back.level > 0f) music.Set(e.Layer, 1f, 4f);
                    if (fullStarted.Contains(scene)) music.Set("garden_full_" + scene, 1f, 4f);
                }
                // its stems start together now (MusicDirector keeps a scene's stems stopped while it is far away)
                music.StartScene(scene);
                bool has = !string.IsNullOrEmpty(scene) && music.HasStem("garden_base_" + scene);
                if (has) music.Set("garden_base_" + scene, 1f, 4f);
                if (!string.IsNullOrEmpty(scene) && music.HasStem("garden_amb_" + scene)) music.Set("garden_amb_" + scene, 1f, 4f);
                // the beat follows the scene's music, so the rhythms and the real sounds land on it:
                // - its own garden base, or (Eva 2026-11-30) its element layers when it grows from ambience alone
                //   (the lotus river: bed_e's stems, Resources/Music/s2_*): Roma's bed then steps aside;
                // - else the bed it keeps (RhythmBook.SceneBed)
                string lead = has ? "garden_base_" + scene : LeadLayer(scene);
                gardenOwns = lead != null;
                ambCount = -1;
                if (lead != null) music.FollowStem(lead, RhythmBook.SceneInfo[scene].bpm);
                else if (!string.IsNullOrEmpty(scene) && RhythmBook.SceneBed.TryGetValue(scene, out var sb) && music.HasStem(sb.bed))
                    music.FollowStem(sb.bed, sb.bpm, sb.firstBar);
                else music.FollowStem(null, 0f);
                baseOn = scene;
            }

            // the queue's steady chord (QueueHarmony) steps aside while this scene's own music is in charge
            var harmony = Game.I != null ? Game.I.harmony : null;
            if (harmony != null) harmony.gardenMute = Mathf.MoveTowards(harmony.gardenMute, gardenOwns ? 0f : 1f, dt / 3f);

            CallFromUncollected();

            // the plants: x meadow sway (m), y phase (rad), z how much of the wind is held back, w leaf sway (deg)
            bool garden = !string.IsNullOrEmpty(scene);
            float phase = (float)(clock / Mathf.Max(0.25f, Groove.BeatsPerSway) * System.Math.PI * 2.0 % (System.Math.PI * 2.0));
            float hold = garden ? Groove.HoldBreath * (1f - energyShown) : 0f;
            Shader.SetGlobalVector(GrooveId, new Vector4(Groove.PlantSway * energyShown, phase, hold, Groove.LeafSway * energyShown));

            // (2026-11-30) the fluid groove: wakes, phases, loudness, its shader globals (all zero with general.fluid 0)
            CollectAllForTest(scene);
            GrooveFluid.Tick(dt, dsp, scene, music, BeatLen);
        }

        bool gardenOwns;
        int ambCount = -1;
        /// <summary>The ambience's level by how many of the scene's layers are in (0, 1, 2, 3, full).</summary>
        static readonly float[] AmbLevels = { 1f, 0.65f, 0.55f, 0.5f, 0.45f };

        // ---- the real sound on the woodblock's beats (Eva 2026-11-30): listening and tapping, each woodblock also plays a
        // short one-shot cut from the element's recording (Resources/Audio/garden_hits/<id>/), on the same dsp time
        [Tooltip("Volume of the real one-shot on each beat while listening and tapping")] public float hitVolume = 0.85f;
        readonly Dictionary<string, AudioClip[]> hitClips = new Dictionary<string, AudioClip[]>();

        /// <summary>Plays one of the element's real one-shots at a dsp time (sample-accurate, beside the woodblock).
        /// False when it has none (then the woodblock is the sound alone).</summary>
        public static bool ScheduleHit(GardenElement e, double dsp, float vel)
        {
            var g = I;
            if (g == null || e == null || string.IsNullOrEmpty(e.id)) return false;
            if (!g.hitClips.TryGetValue(e.id, out var clips))
            {
                clips = Resources.LoadAll<AudioClip>("Audio/garden_hits/" + e.id);
                System.Array.Sort(clips, (a, b) => string.CompareOrdinal(a.name, b.name));
                g.hitClips[e.id] = clips;
            }
            if (clips.Length == 0) return false;
            float v = g.hitVolume * Mathf.Clamp01(vel / 0.85f);
            LuluAudio.PlayScheduled(clips[Random.Range(0, clips.Length)], System.Math.Max(dsp, AudioSettings.dspTime + 0.005), v, Bus.World);
            return true;
        }
        readonly Dictionary<string, double> fullAt = new Dictionary<string, double>();
        readonly HashSet<string> fullStarted = new HashSet<string>();

        /// <summary>The first of a scene's element layers that has a stem (they all loop together), or null.</summary>
        string LeadLayer(string scene)
        {
            if (string.IsNullOrEmpty(scene) || music == null) return null;
            foreach (var e in RhythmBook.All) if (e.scene == scene && music.HasStem(e.Layer)) return e.Layer;
            return music.HasStem("garden_full_" + scene) ? "garden_full_" + scene : null;
        }

        /// <summary>Whether every element of a scene is collected; lastUnlock = when the last one's layer came in.</summary>
        bool AllCollected(string scene, out double lastUnlock)
        {
            lastUnlock = 0;
            foreach (var e in RhythmBook.All)
            {
                if (e.scene != scene) continue;
                if (!live.TryGetValue(e.id, out var l) || !l.collected) return false;
                lastUnlock = System.Math.Max(lastUnlock, l.unlockDsp);
            }
            return true;
        }

        string NearestScene()
        {
            var g = Game.I;
            if (g == null || g.lulu == null) return "";
            Vector3 p = g.lulu.transform.position;
            string best = ""; float bestD = 220f;      // a scene is "around" within this distance of one of its sounds
            foreach (var s in CalibrationManager.Sources)
            {
                if (s == null) continue;
                var e = RhythmBook.For(s);
                if (e == null) continue;
                float d = s.FlatDistance(p);
                if (d < bestD) { bestD = d; best = e.scene; }
            }
            // (2026-11-30) between a scene's sounds, further than that from all of them (the gorge's and the night desert's
            // walks are long), the chapter says which scene it is, as long as that scene has garden sounds loaded: its
            // music does not drop out half way
            if (best == "" && SceneOfChapter.TryGetValue(g.chapter, out var bych))
                foreach (var s in CalibrationManager.Sources)
                {
                    var e = s != null ? RhythmBook.For(s) : null;
                    if (e != null && e.scene == bych) return bych;
                }
            return best;
        }

        /// <summary>The Sound Garden scene of each chapter: 1 花海山, 3 荷花河, 4 岩壁日落 (the gorge), 5 沙漠湖夜.</summary>
        public static readonly Dictionary<Chapter, string> SceneOfChapter = new Dictionary<Chapter, string>
        {
            { Chapter.Wasteland, "s1" }, { Chapter.River, "s2" }, { Chapter.Gorge, "s3" }, { Chapter.NightDesert, "s4" },
        };

        // ------------------------------------------------------------------ finding an uncollected sound

        /// <summary>One uncollected garden sound being found: when it last called, and its faint light.</summary>
        class Caller
        {
            public float nextCall;
            public float callStart = -100f;      // Time.time the last call began (the light beats with it)
            public Transform beacon;
            public Material mat;
            public float alpha;
        }

        readonly Dictionary<SoundSource, Caller> callers = new Dictionary<SoundSource, Caller>();
        readonly List<SoundSource> gone = new List<SoundSource>();
        static AudioClip tapClip;

        /// <summary>
        /// Every uncollected garden sound shows itself (§10: a new thing shows itself) and calls now and then: its real
        /// recording, or until there is one, a woodblock playing its rhythm from where it is. Both stop once that element
        /// is collected (anywhere). The light beats with the call, so the rhythm is half learnt before holding it.
        /// </summary>
        void CallFromUncollected()
        {
            var g = Game.I;
            if (g == null || g.lulu == null) return;
            bool busy = g.calibration != null && g.calibration.Busy;
            scratch.Clear();
            scratch.AddRange(CalibrationManager.Sources);
            Vector3 lp = g.lulu.transform.position;
            float now = Time.time;
            foreach (var s in scratch)
            {
                if (s == null) continue;
                var e = RhythmBook.For(s);
                if (e == null) continue;
                callers.TryGetValue(s, out var c);
                bool want = !s.collected && s.available && s.isActiveAndEnabled && !Collected(e);
                float d = s.FlatDistance(lp);
                if (!want || d > beaconFar + 10f)
                {
                    if (c != null) Fade(c, 0f);
                    continue;
                }
                if (c == null) { c = new Caller { nextCall = now + Random.Range(0.5f, callEvery.y) }; callers[s] = c; }

                // the call
                if (!busy && d <= 30f && now >= c.nextCall)
                {
                    c.nextCall = now + Random.Range(callEvery.x, callEvery.y) + (float)(e.LastBeat * e.BeatLen);
                    c.callStart = now;
                    // Eva 11-30: the real recording is heard only once the sound is collected (the moment of collecting,
                    // then now and then in the music). Before that it calls with the woodblock, tapping its rhythm.
                    if (s.kind == SoundKind.None)
                        StartCoroutine(WoodCall(s.transform.position, e));
                }

                // the light: from beaconFar in to beaconNear, gone inside its own glow's reach and while holding anything
                if (c.beacon == null) MakeBeacon(s, c, e);
                float a = beaconAlpha * (1f - Mathf.SmoothStep(beaconNear, beaconFar, d));
                if (d <= s.radius + 0.5f || busy) a = 0f;
                float since = now - c.callStart;
                float beat = 0f;
                if (since >= 0f && since < (e.LastBeat + 1f) * e.BeatLen)
                    foreach (var b in e.beats)
                    {
                        float dt = since - (float)(b * e.BeatLen);
                        if (dt >= 0f) beat = Mathf.Max(beat, Mathf.Exp(-dt * 7f));
                    }
                float breathe = 0.6f + 0.4f * Mathf.Sin(now * 1.3f + s.GetInstanceID());
                Fade(c, a * Mathf.Clamp01(breathe * 0.6f + beat));
                if (c.beacon != null) c.beacon.localScale = Vector3.one * (0.45f + 0.35f * beat);
            }
            // sounds that went away with their space
            gone.Clear();
            foreach (var kv in callers) if (kv.Key == null) gone.Add(kv.Key);
            foreach (var k in gone) callers.Remove(k);
        }

        void Fade(Caller c, float target)
        {
            c.alpha = Mathf.MoveTowards(c.alpha, target, Time.deltaTime * 1.5f);
            if (c.mat != null)
            {
                var col = c.mat.color; col.a = c.alpha; c.mat.color = col;
                c.beacon.gameObject.SetActive(c.alpha > 0.001f);
            }
        }

        void MakeBeacon(SoundSource s, Caller c, GardenElement e)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            go.name = "GardenBeacon";
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(s.transform, false);
            go.transform.localPosition = Vector3.up * 0.35f;
            go.transform.localScale = Vector3.one * 0.45f;
            var r = go.GetComponent<Renderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            r.receiveShadows = false;
            c.mat = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow };
            c.mat.color = new Color(e.color.r, e.color.g, e.color.b, 0f);
            r.sharedMaterial = c.mat;
            c.beacon = go.transform;
            go.SetActive(false);
        }

        /// <summary>The woodblock playing the element's rhythm once, from where the sound is (3D, the world's bus).</summary>
        System.Collections.IEnumerator WoodCall(Vector3 at, GardenElement e)
        {
            if (tapClip == null) tapClip = MakeTap();
            float t0 = Time.time;
            for (int i = 0; i < e.beats.Length; i++)
            {
                float when = t0 + (float)((e.beats[i] - e.beats[0]) * e.BeatLen);
                while (Time.time < when) yield return null;
                float pitch = Mathf.Pow(2f, (e.midi + (i == 0 ? 2 : 0) - 76) / 12f);
                LuluAudio.Play(tapClip, at, woodCallVolume * (i == 0 ? 1f : 0.8f), Bus.World, pitch);
            }
        }

        /// <summary>A hollow wooden "tok" (about 660 Hz at pitch 1 = midi 76): the same voice as the demonstration.</summary>
        static AudioClip MakeTap()
        {
            int sr = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000;
            int n = (int)(sr * 0.35f);
            var data = new float[n];
            uint seed = 0x9E3779B9u;
            for (int i = 0; i < n; i++)
            {
                float t = i / (float)sr;
                float body = Mathf.Sin(2f * Mathf.PI * 660f * t + 0.6f * Mathf.Sin(2f * Mathf.PI * 330f * t)) * Mathf.Exp(-t * 24f);
                float over = Mathf.Sin(2f * Mathf.PI * 1750f * t) * Mathf.Exp(-t * 60f) * 0.3f;
                seed = seed * 1664525u + 1013904223u;
                float noise = ((seed >> 9) / 4194304f - 1f) * Mathf.Exp(-t * 450f) * 0.3f;
                data[i] = (body * 0.75f + over + noise) * Mathf.Clamp01(t / 0.0015f) * 0.7f;
            }
            var clip = AudioClip.Create("garden_tap", n, 1, sr, false);
            clip.SetData(data, 0);
            return clip;
        }

        void OnGUI()
        {
            if (Game.Paused || !MethodRhythm.ShowName) return;
            var cal = CalibrationManager.I;
            if (cal == null || !cal.Busy || !(cal.Current is MethodRhythm m) || string.IsNullOrEmpty(m.Title)) return;
            if (cal.Ctx != null && cal.Ctx.special == CalSpecial.Summit) return;
            var st = UiStyle.Big;
            var c = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, Mathf.Clamp01(cal.Ctx != null ? cal.Ctx.time * 2f : 1f));
            float S = UiStyle.Scale;
            var rect = new Rect(0, Screen.height * 0.70f, Screen.width, 60 * S);
            var shadow = new Rect(rect.x + 2 * S, rect.y + 2 * S, rect.width, rect.height);
            var col = st.normal.textColor;
            st.normal.textColor = new Color(0f, 0f, 0f, 0.45f);
            GUI.Label(shadow, m.Title, st);
            st.normal.textColor = Color.Lerp(m.Colour, Color.white, 0.55f);
            GUI.Label(rect, m.Title, st);
            st.normal.textColor = col;
            GUI.color = c;
        }
    }
}
