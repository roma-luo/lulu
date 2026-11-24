using System.Collections.Generic;
using UnityEngine;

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

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() { Beats = 0; Energy = 0; Scene = ""; levels.Clear(); }
    }

    /// <summary>
    /// Runs the Sound Garden (Docs/SOUND_GARDEN.md) next to the game's own systems; added by Game on 00_Boot.
    /// - Collected (a CalibrationManager success on a source with a garden element): its music layer comes in on the
    ///   next bar over 1.5 bars (MusicDirector layer = the element id; silent until a Suno stem sits at
    ///   Resources/Music/&lt;id&gt;), its real recording plays once, then returns now and then on its rule.
    /// - Before it is collected, its real recording sounds from where it is every few seconds, so it can be found.
    /// - The scene's base layer (Resources/Music/garden_base_&lt;scene&gt;) is up while that scene's sounds are around.
    /// - Groove: the beat and the scene's growth, and the shader global _LuluGroove.
    /// - While listening (MethodRhythm) the element's name, if MethodRhythm.ShowName.
    /// Real recordings: Resources/Audio/garden/&lt;id&gt;/*.wav (any names; the first one alphabetically is the moment of collecting).
    /// </summary>
    public class SoundGarden : MonoBehaviour
    {
        public static SoundGarden I { get; private set; }

        [Tooltip("Bars the music layer takes to come in")] public float fadeBars = 1.5f;
        [Tooltip("Seconds between the real sound calling from an uncollected source (min, max)")] public Vector2 callEvery = new Vector2(3.5f, 7f);
        [Tooltip("How loud that call is")] public float callVolume = 0.5f;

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
        readonly Dictionary<SoundSource, float> nextCall = new Dictionary<SoundSource, float>();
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
        }

        void OnDisable()
        {
            var g = Game.I;
            if (g != null && g.calibration != null) g.calibration.SessionEnded -= OnSession;
            if (music != null) music.Beat -= OnBeat;
        }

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
            var e = RhythmBook.For(s);
            if (e == null) return;
            var l = Get(e);
            if (l.collected) return;
            l.collected = true;
            l.unlockDsp = NextBarDsp(e);
            if (l.clips.Length > 0 && l.clips[0] != null) LuluAudio.Play(l.clips[0], null, 0.9f, Bus.World);
            ScheduleAmbient(l, l.unlockDsp + BeatLen * e.beatsPerBar);
            Debug.Log($"[Lulu] garden: {e.id} collected, layer in at dsp {l.unlockDsp:F2}");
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
            if (music != null && music.LastBeatDsp > 0)
            {
                double target = beatIndex + (dsp - music.LastBeatDsp) / BeatLen;
                clock += dt / BeatLen;
                if (System.Math.Abs(target - clock) > 0.5) clock = target; else clock += (target - clock) * 0.1;
            }
            else clock += dt / BeatLen;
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
                if (l.nextAmbient > 0 && dsp >= l.nextAmbient - 0.03)
                {
                    var clip = l.clips[Random.Range(0, l.clips.Length)];
                    var src = LuluAudio.Play(clip, null, l.e.volume, Bus.World, 1f + Random.Range(-l.e.pitchJitter, l.e.pitchJitter));
                    if (src != null) src.panStereo = Random.Range(-0.4f, 0.4f);
                    ScheduleAmbient(l, l.nextAmbient + 0.01);
                }
            }
            int total = string.IsNullOrEmpty(scene) ? 0 : RhythmBook.CountIn(scene);
            float energy = total > 0 ? Mathf.Clamp01(sum / total) : 0f;
            energyShown = Mathf.MoveTowards(energyShown, energy, dt * 0.5f);
            Groove.Energy = energyShown;

            // the scene's base layer
            if (music != null && scene != baseOn)
            {
                if (!string.IsNullOrEmpty(baseOn)) music.Set("garden_base_" + baseOn, 0f, 4f);
                if (!string.IsNullOrEmpty(scene) && music.HasStem("garden_base_" + scene)) music.Set("garden_base_" + scene, 1f, 4f);
                baseOn = scene;
            }

            CallFromUncollected();

            // the plants: x meadow sway (m), y phase (rad), z how much of the wind is held back, w leaf sway (deg)
            bool garden = !string.IsNullOrEmpty(scene);
            float phase = (float)(clock / Mathf.Max(0.25f, Groove.BeatsPerSway) * System.Math.PI * 2.0 % (System.Math.PI * 2.0));
            float hold = garden ? Groove.HoldBreath * (1f - energyShown) : 0f;
            Shader.SetGlobalVector(GrooveId, new Vector4(Groove.PlantSway * energyShown, phase, hold, Groove.LeafSway * energyShown));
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
            return best;
        }

        /// <summary>An uncollected garden sound calls from where it is, every few seconds, with its real recording.</summary>
        void CallFromUncollected()
        {
            var g = Game.I;
            if (g == null || g.lulu == null || (g.calibration != null && g.calibration.Busy)) return;
            scratch.Clear();
            scratch.AddRange(CalibrationManager.Sources);
            float now = Time.time;
            foreach (var s in scratch)
            {
                if (s == null || s.collected || !s.available || !s.isActiveAndEnabled) continue;
                var e = RhythmBook.For(s);
                if (e == null) continue;
                if (s.FlatDistance(g.lulu.transform.position) > 30f) continue;
                if (!nextCall.TryGetValue(s, out float t)) { nextCall[s] = now + Random.Range(0.5f, callEvery.y); continue; }
                if (now < t) continue;
                nextCall[s] = now + Random.Range(callEvery.x, callEvery.y);
                var l = Get(e);
                if (l.clips.Length == 0) continue;
                LuluAudio.Play(l.clips[Random.Range(0, l.clips.Length)], s.transform.position, callVolume, Bus.World,
                    1f + Random.Range(-e.pitchJitter, e.pitchJitter));
            }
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
