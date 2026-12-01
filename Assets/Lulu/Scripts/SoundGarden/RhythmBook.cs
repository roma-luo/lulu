using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>How a collected element's real recording comes back into the music.</summary>
    public enum GardenAmbient { Off, OnBar, Random }

    /// <summary>
    /// One collectable sound of the Sound Garden (Eva 2026-11-23; Docs/SOUND_GARDEN.md): its name, the rhythm the
    /// player taps back, the music layer it unlocks and how its real recording returns once collected.
    /// A SoundSource with `gardenId` set to one of these ids is collected by tapping (MethodRhythm).
    /// </summary>
    public class GardenElement
    {
        public string id;              // "s2_frog": scene prefix + name; also the music layer and the Resources folder
        public string name;            // shown while listening (MethodRhythm.ShowName); English, as all the game's UI (Eva 2026-11-30)
        public string scene;           // "s1".."s4"
        public float bpm;
        public int beatsPerBar;
        public float[] beats;          // when each tap falls, in beats; the first is 0
        public float cycle;            // the demonstration repeats every this many beats
        public int midi;               // the woodblock's pitch for this element
        public float tolerance;        // seconds allowed off each tap (plus 10% of the gap before it)
        public Color color;
        public GardenAmbient ambient;
        public int minBars, maxBars;
        public float offsetBeats;      // OnBar: where in the bar (0 = on the one, 0.5 = the off-beat)
        public float volume;
        public float pitchJitter;      // 0 for pitched sounds (tuned already), a little for wind, sand, grass
        public bool hitBed;            // (Eva 2026-11-30) while listening its real sound runs on under the woodblock, not cut into beats

        public string Layer => id;
        public string BaseLayer => "garden_base_" + scene;
        public double BeatLen => 60.0 / Mathf.Max(1f, bpm);
        public float LastBeat => beats.Length == 0 ? 0f : beats[beats.Length - 1];
        public string ClipFolder => "Audio/garden/" + id;
    }

    /// <summary>
    /// The four scenes and their twelve elements, one table (the design doc: https://claude.ai/artifact/MCpaS45iSvV99KDhHejMm9).
    /// Every number here is "to test": change it here, nothing else needs to know.
    /// </summary>
    public static class RhythmBook
    {
        public static readonly string[] Scenes = { "s1", "s2", "s3", "s4" };

        public static readonly Dictionary<string, (float bpm, int bar, string title)> SceneInfo = new Dictionary<string, (float, int, string)>
        {
            // (2026-11-30, Eva's new Suno songs) each tempo is the one its loop in Resources/Music/ was cut on: the beat grid
            // follows that loop from its first sample (a bar line), so rhythms and the real sounds sit on its beats
            { "s1", (65.677f, 4, "Flower Mountain") },     // S1 花海山 B-inspo, bars 8–48 (40 bars, 146.2 s), each bar evened out to one tempo
            { "s2", (56.82f, 4, "Lotus River") },      // = bed_e (E_01), measured (its stems: Resources/Music/s2_*)
            { "s3", (56.996f, 4, "Sunset Cliffs") },   // S3 岩壁日落 B-inspo, bars 18–34 (16 bars, 67.4 s), steady as it was
            { "s4", (56.603f, 4, "Desert Lake at Night") },   // S4 沙漠湖夜 D-sparse, bars 8–32 (24 bars, 101.8 s), evened out; 4/4 (not 3/4)
        };

        /// <summary>
        /// A scene whose music is one of Roma's beds rather than its own garden base: the bed, its measured tempo and
        /// the first bar line in seconds. The beat grid follows it, so collecting rhythms and the real sounds sit on it.
        /// bed_e (2026-11-30): 56.82 BPM steady over 200 s, 4/4, D major (bass D-A-B-G, from its stems); the one at 2.257 s.
        /// Used only while a scene has no stems of its own (every scene has its own now: Resources/Music/s1_* .. s4_*).
        /// </summary>
        public static readonly Dictionary<string, (string bed, float bpm, float firstBar)> SceneBed = new Dictionary<string, (string, float, float)>
        {
            { "s2", ("bed_e", 56.82f, 2.257f) },
        };

        static GardenElement E(string id, string name, float[] beats, float cycle, int midi, float tol, Color c,
            GardenAmbient amb, int minBars, int maxBars, float vol, float jitter = 0f, float offset = 0f, bool bed = false)
        {
            string scene = id.Substring(0, 2);
            var info = SceneInfo[scene];
            return new GardenElement
            {
                id = id, name = name, scene = scene, bpm = info.bpm, beatsPerBar = info.bar, beats = beats, cycle = cycle,
                midi = midi, tolerance = tol, color = c, ambient = amb, minBars = minBars, maxBars = maxBars,
                volume = vol, pitchJitter = jitter, offsetBeats = offset, hitBed = bed,
            };
        }

        public static readonly GardenElement[] All =
        {
            // 花海山（白天）G 大调 65.7 BPM 4/4. Music grows (Resources/Music/): 草丛 = guitar + keyboard, 风 = strings + synth,
            // 大雁 = woodwinds + bass, all three = brass, drums, percussion, other
            E("s1_grass",      "Rustling Grass",   new[] { 0f, 0.5f, 2f, 2.5f },          4, 84, 0.18f, new Color(0.55f, 1f, 0.55f),  GardenAmbient.Random, 2, 3, 0.30f, 0.08f),
            E("s1_wind",       "Wind on the Peak",       new[] { 0f, 1.5f, 3f },                4, 74, 0.18f, new Color(0.70f, 0.9f, 1f),   GardenAmbient.Random, 4, 8, 0.35f, 0.05f, bed: true),
            E("s1_geese",      "Geese Overhead",     new[] { 0f, 1f, 1.5f, 3f },            4, 88, 0.18f, new Color(1f, 0.85f, 0.4f),   GardenAmbient.OnBar,  4, 6, 0.30f, 0.03f, 2f, bed: true),
            // 荷花河（白天）D 大调 56.82 BPM 4/4
            // (Eva 2026-11-30) once collected their real sounds come back half as loud (about -6 dB): the melody first, the sound behind it
            E("s2_fish",       "Leaping Fish",   new[] { 0f, 1f, 1.5f },                4, 86, 0.17f, new Color(1f, 0.6f, 0.45f),   GardenAmbient.OnBar,  4, 8, 0.18f, 0.05f),
            E("s2_waves",      "Lapping Water",     new[] { 0f, 1.5f, 2f, 3.5f },          4, 78, 0.17f, new Color(0.45f, 0.8f, 1f),   GardenAmbient.OnBar,  1, 2, 0.15f, 0.05f),
            E("s2_frog",       "Frogs in the Lotus",   new[] { 0f, 1f, 1.5f, 3f },            4, 81, 0.17f, new Color(0.6f, 1f, 0.5f),    GardenAmbient.OnBar,  2, 4, 0.15f, 0f, 0.5f),
            // 岩壁日落（峡谷，日落）D 调式 57 BPM 4/4. 黄沙风 = synth + woodwinds, 风滚草 = percussion + guitar,
            // 脚步 = bass + keyboard, all three = strings, brass, drums, other. (风滚草、脚步 have no recordings yet: woodblock only)
            E("s3_sandwind",   "Wind-Blown Sand",     new[] { 0f, 2f, 2.5f, 3f },            4, 72, 0.15f, new Color(1f, 0.75f, 0.4f),   GardenAmbient.Random, 3, 6, 0.35f, 0.06f, bed: true),
            E("s3_tumbleweed", "Rolling Tumbleweed", new[] { 0f, 1f / 3f, 2f / 3f, 1f, 2f }, 4, 79, 0.15f, new Color(0.9f, 0.7f, 0.45f),  GardenAmbient.Random, 4, 8, 0.30f, 0.08f),
            E("s3_footsteps",  "Steps in the Sand", new[] { 0f, 1f, 2f, 2.5f },            4, 83, 0.15f, new Color(1f, 0.9f, 0.6f),    GardenAmbient.OnBar,  4, 4, 0.22f, 0.06f),
            // 沙漠湖夜（夜晚，终章）F 调 56.6 BPM 4/4. 虫鸣 = guitar + synth, 夜鸟 = woodwinds + bass, 水波 = keyboard,
            // all three = strings + brass
            E("s4_ripples",    "Ripples on the Shore",   new[] { 0f, 1f, 2.5f },                4, 77, 0.14f, new Color(0.5f, 0.7f, 1f),    GardenAmbient.OnBar,  1, 2, 0.30f, 0.04f),
            E("s4_insects",    "Night Insects",     new[] { 0f, 0.5f, 1f, 2f, 2.5f },      4, 93, 0.14f, new Color(0.75f, 1f, 0.7f),   GardenAmbient.Random, 1, 3, 0.22f, 0.05f),
            E("s4_nightbird",  "Night Bird",     new[] { 0f, 2f, 2.5f },                4, 69, 0.14f, new Color(0.85f, 0.75f, 1f),  GardenAmbient.OnBar,  3, 5, 0.30f, 0.03f),
        };

        static Dictionary<string, GardenElement> byId;

        public static GardenElement Get(string id)
        {
            if (string.IsNullOrEmpty(id)) return null;
            if (byId == null)
            {
                byId = new Dictionary<string, GardenElement>();
                foreach (var e in All) byId[e.id] = e;
            }
            return byId.TryGetValue(id, out var r) ? r : null;
        }

        public static int CountIn(string scene)
        {
            int n = 0;
            foreach (var e in All) if (e.scene == scene) n++;
            return n;
        }

        /// <summary>
        /// The element a source stands for: its gardenId, or for the story's existing sounds whose meaning matches an
        /// element (the river's fish and waves). Null = an older sound: it still taps, with a rhythm made from its pulse.
        /// </summary>
        public static GardenElement For(SoundSource s)
        {
            if (s == null) return null;
            var e = Get(s.gardenId);
            if (e != null) return e;
            switch (s.kind)
            {
                case SoundKind.RiverFish: return Get("s2_fish");
                case SoundKind.RiverWave: return Get("s2_waves");
                default: return null;
            }
        }

        /// <summary>A rhythm for a sound that is not in the table: three or four taps from its own pulse.</summary>
        public static GardenElement Fallback(SoundSource s)
        {
            float bpm = Mathf.Clamp((s != null ? s.pulseRate : 1f) * 60f, 50f, 100f);
            // (2026-11-30) in a garden scene the older sounds keep its tempo, so the woodblock sits in its music
            if (!string.IsNullOrEmpty(Groove.Scene) && SceneInfo.TryGetValue(Groove.Scene, out var si)) bpm = si.bpm;
            int k = s != null ? Mathf.Abs((int)s.kind) % 3 : 0;
            // the underground hum is the tutorial (Eva 2026-11-30): three even taps, the plainest rhythm there is
            if (s != null && s.kind == SoundKind.Hum) k = 0;
            float[][] shapes = { new[] { 0f, 1f, 2f }, new[] { 0f, 1f, 1.5f, 2f }, new[] { 0f, 0.5f, 2f } };
            return new GardenElement
            {
                id = "", name = s != null ? s.displayName : "", scene = "", bpm = bpm, beatsPerBar = 4,
                beats = shapes[k], cycle = 4, midi = 84, tolerance = 0.18f,
                color = s != null ? s.fireflyColor : Color.white, ambient = GardenAmbient.Off, volume = 0f,
            };
        }
    }
}
