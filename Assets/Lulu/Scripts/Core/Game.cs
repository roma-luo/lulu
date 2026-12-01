using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The chapters (2026-11-25, TECH_PLAN §3 "Changed 2026-11-25"): 4 and 5 keep their numbers and are renamed for the new
    /// route (ConcertHall → Gorge, Tower → NightDesert), so -chapter 4 / -chapter 5 jump to the new scenes. The concert hall,
    /// the tower and the epilogue are out of the flow: their scripts (Chapter4Hall, Chapter5Tower, EpilogueScript) still
    /// compile and carry OldHall / OldTower / Epilogue, but nothing starts them.
    /// </summary>
    public enum Chapter { Title = 0, Wasteland = 1, Library = 2, River = 3, Gorge = 4, NightDesert = 5, Epilogue = 6, OldHall = 40, OldTower = 50, Explore = 98, Lab = 99 }

    /// <summary>
    /// Lives in 00_Boot (or the lab scene). Holds the persistent systems so chapter scripts in the
    /// additive space scenes can reach them without cross-scene references.
    /// </summary>
    [DefaultExecutionOrder(-900)]
    public class Game : MonoBehaviour
    {
        public static Game I { get; private set; }

        public LuluController lulu;
        public LuluCamera cam;
        public FireflySwarm swarm;
        public CalibrationManager calibration;
        public SpaceStreamer streamer;
        public TimeOfDay timeOfDay;
        public MusicDirector music;
        public QueueHarmony harmony;
        public Transform tower;           // shared distant tower, always in view
        public Transform towerSummit;

        [Tooltip("Start straight into a chapter, for greybox testing. Title = normal start.")]
        public Chapter startChapter = Chapter.Title;

        public Chapter chapter = Chapter.Title;
        public static bool Paused;
        static readonly HashSet<string> flags = new HashSet<string>();

        /// <summary>Book pages and pause menu; when false Tab does nothing (chapter 5 onwards).</summary>
        public bool soundBookAllowed = true;

        public event System.Action<Chapter> ChapterChanged;

        void Awake()
        {
            I = this;
            flags.Clear();
            Paused = false;
            Time.timeScale = 1f;
            LuluAudio.AbsoluteSilence(false);
            Settings.Load();
            // the switches DECISIONS still calls provisional start from the tuning asset; the lab can flip them live
            Story.StartColumns = Tuning.I.startColumns;
            Story.ErrorSilent = Tuning.I.errorSilent;
            if (GetComponent<LuluInputDriver>() == null) gameObject.AddComponent<LuluInputDriver>();
            if (GetComponent<SoundGarden>() == null) gameObject.AddComponent<SoundGarden>();
        }

        void OnDestroy() { if (I == this) I = null; }

        public void SetChapter(Chapter c)
        {
            if (chapter == c) return;
            chapter = c;
            Debug.Log($"[Lulu] Chapter -> {c} at t={Time.time:F1}s");
            ChapterTimer.Mark(c);
            ChapterChanged?.Invoke(c);
        }

        public static void Flag(string f) { flags.Add(f); }
        public static bool Has(string f) => flags.Contains(f);
        public static void Unflag(string f) { flags.Remove(f); }

        public static void SetPaused(bool p)
        {
            Paused = p;
            Time.timeScale = p ? 0f : 1f;
            AudioListener.pause = false; // the sound book still plays sounds while paused
        }
    }

    /// <summary>Measures play time per chapter against the 38-minute target (Alpha milestone).</summary>
    public static class ChapterTimer
    {
        static float lastTime;
        static Chapter last = Chapter.Title;
        public static readonly Dictionary<Chapter, float> Minutes = new Dictionary<Chapter, float>();

        public static void Mark(Chapter c)
        {
            float now = Time.time;      // game time: the same at any autopilot speed, and the menus do not count
            if (last != Chapter.Title && last != Chapter.Lab && last != Chapter.Explore)
            {
                Minutes[last] = (now - lastTime) / 60f;
                PrototypeLog.LogChapter(last, Minutes[last]);
                Debug.Log($"[Lulu] {last} took {(now - lastTime) / 60f:F2} min");
            }
            last = c; lastTime = now;
        }

        public static float CurrentMinutes => (Time.time - lastTime) / 60f;
        public static Chapter Current => last;
    }
}
