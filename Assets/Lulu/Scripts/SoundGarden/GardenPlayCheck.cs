using System;
using System.Collections;
using System.IO;
using System.Text;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// A Sound Garden run-through in Play mode with pictures (Lulu/Sound Garden/Play Check; 2026-11-24). Only the editor
    /// menu adds it; it never exists in the game. In the calibration lab it puts a frog in front of Lulu and a patch of
    /// grass further off, then plays it the way a player would, through LuluInput (after the poll, so it wins the frame):
    /// near → hold RMB → the name and the woodblock → a wrong rhythm (plays again) → the right one (his hands close, the
    /// firefly) → the grass, tapped early after hearing it once. Pictures and a report go to Logs/sound_garden_check/.
    /// </summary>
    [DefaultExecutionOrder(-999)]
    public class GardenPlayCheck : MonoBehaviour
    {
        public static bool Finished;
        public static string OutDir = "Logs/sound_garden_check";

        bool rmb, rmbDown, lmbDown, f1Down, botTaps;
        readonly StringBuilder log = new StringBuilder();
        int errors;
        float t0;

        void OnEnable() { Application.logMessageReceived += OnLog; }
        void OnDisable() { Application.logMessageReceived -= OnLog; }

        void OnLog(string msg, string stack, LogType type)
        {
            if (type == LogType.Error || type == LogType.Exception || type == LogType.Assert)
            {
                errors++;
                Log("!! " + type + ": " + msg.Split('\n')[0]);
            }
        }

        void Log(string s)
        {
            string line = $"[{Time.realtimeSinceStartup - t0,6:0.00}s] {s}";
            log.AppendLine(line);
            Debug.Log("[Lulu] garden check: " + s);
        }

        void Update()
        {
            if (rmb) LuluInput.RmbHeld = true;
            if (rmbDown) { LuluInput.RmbDown = true; LuluInput.RmbHeld = true; rmbDown = false; }
            if (f1Down) { LuluInput.F1Down = true; f1Down = false; }
            if (lmbDown) { LuluInput.LmbDown = true; LuluInput.LmbHeld = true; lmbDown = false; }
            if (botTaps)
            {
                var cal = CalibrationManager.I;
                if (cal != null && cal.Current is MethodRhythm m && cal.Ctx != null)
                {
                    m.BotAim(cal.Ctx, Time.deltaTime, out bool tap);
                    if (tap) { LuluInput.LmbDown = true; LuluInput.LmbHeld = true; }
                }
            }
        }

        void Shot(string name)
        {
            ScreenCapture.CaptureScreenshot(Path.Combine(OutDir, name + ".png"));
            Log("picture " + name + ".png");
        }

        IEnumerator Until(Func<bool> ok, float timeout, string what)
        {
            float end = Time.realtimeSinceStartup + timeout;
            while (!ok() && Time.realtimeSinceStartup < end) yield return null;
            if (!ok()) Log("TIMEOUT waiting for " + what);
        }

        SoundSource Make(string id, Vector3 at)
        {
            var e = RhythmBook.Get(id);
            var go = new GameObject("check_" + id);
            go.transform.position = at;
            var s = go.AddComponent<SoundSource>();
            s.gardenId = id; s.displayName = e.name; s.kind = SoundKind.None; s.fireflyColor = e.color; s.radius = 2.2f;
            return s;
        }

        IEnumerator Start()
        {
            Finished = false;
            t0 = Time.realtimeSinceStartup;
            Directory.CreateDirectory(OutDir);
            foreach (var f in Directory.GetFiles(OutDir, "*.png")) File.Delete(f);
            yield return Until(() => Game.I != null && Game.I.lulu != null && CalibrationManager.I != null && SoundGarden.I != null, 20f, "the game");
            yield return new WaitForSecondsRealtime(2f);
            var g = Game.I;
            var cal = CalibrationManager.I;
            cal.SessionEnded += (s, r, held) => Log($"session ended: {(s != null ? s.displayName : "?")} -> {r} after {held:0.0} s");
            Log($"method {CalibrationManager.Method}; scene {UnityEngine.SceneManagement.SceneManager.GetActiveScene().name}");
            if (FindFirstObjectByType<LabDirector>() != null) { f1Down = true; yield return null; yield return null; }

            // ---- 1. the frog in front of Lulu, the grass 12 m on
            Transform lulu = g.lulu.transform;
            Vector3 fwd = lulu.forward; fwd.y = 0f; fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            var frog = Make("s2_frog", lulu.position + fwd * 1.3f + Vector3.up * 0.5f);
            var grass = Make("s1_grass", lulu.position + fwd * 12f + right * 2f + Vector3.up * 0.5f);
            yield return new WaitForSecondsRealtime(3f);
            Log($"near: {(cal.Near != null ? cal.Near.displayName : "nothing")}; scene around: '{Groove.Scene}'; energy {Groove.Energy:0.00}");
            Shot("01_near_frog_and_far_grass");

            // ---- 2. hold: the name and the woodblock
            float holdAt = Time.realtimeSinceStartup;
            rmb = true; rmbDown = true;
            yield return Until(() => cal.Current is MethodRhythm, 3f, "the hold to start");
            var m = cal.Current as MethodRhythm;
            if (m == null) { Finish("the hold did not start (method " + CalibrationManager.Method + ")"); yield break; }
            Log($"holding '{m.Title}' ({m.Element.id}): {m.Element.beats.Length} taps at {m.Element.bpm} BPM");
            yield return new WaitForSecondsRealtime(1.3f);
            Shot("02_listening_name_and_lights");
            yield return Until(() => m.PlayersTurn, 20f, "the player's turn");
            Log($"player's turn after {Time.realtimeSinceStartup - holdAt:0.0} s (two plays)");
            yield return new WaitForSecondsRealtime(0.25f);
            Shot("03_your_turn");

            // ---- 3. a wrong rhythm: even taps
            for (int i = 0; i < m.Element.beats.Length; i++)
            {
                lmbDown = true;
                yield return new WaitForSecondsRealtime(0.5f);
            }
            yield return new WaitForSecondsRealtime(0.15f);
            Log($"after even taps: trying again = {m.TryingAgain}, solved = {m.Solved}");
            Shot("04_wrong_rhythm");

            // ---- 4. the right rhythm
            yield return Until(() => m.PlayersTurn, 25f, "the next turn");
            botTaps = true;
            yield return new WaitForSecondsRealtime((float)(m.Element.beats[1] * m.Element.BeatLen) + 0.65f);
            Shot("05_tapping");
            yield return Until(() => m.Solved, 15f, "solved");
            botTaps = false;
            yield return new WaitForSecondsRealtime(0.3f);
            Log($"solved; Lulu's hands: {g.lulu.body.pose}");
            Shot("06_hands_close");
            yield return Until(() => !cal.Busy, 5f, "the session to end");
            yield return new WaitForSecondsRealtime(0.25f);
            Shot("07_firefly");
            rmb = false;
            yield return new WaitForSecondsRealtime(4f);
            Log($"after the frog: scene '{Groove.Scene}', energy {Groove.Energy:0.00}, frog level {Groove.Level("s2_frog"):0.00}, " +
                $"music layer s2_frog {(g.music != null ? g.music.Level("s2_frog") : -1f):0.00} (silent until a stem)");
            Shot("08_after");

            // ---- 5. the grass, by someone who taps along with the woodblock from its very first beat (a little late,
            //         as people are): the first play's taps do not count, the second play's do, and it is collected
            Vector3 stand = grass.transform.position - fwd * 1.3f; stand.y = lulu.position.y;
            g.lulu.Place(stand, Quaternion.LookRotation(fwd));
            yield return new WaitForSecondsRealtime(2f);
            Log($"near: {(cal.Near != null ? cal.Near.displayName : "nothing")}");
            holdAt = Time.realtimeSinceStartup;
            rmb = true; rmbDown = true;
            yield return Until(() => cal.Current is MethodRhythm, 3f, "the second hold");
            m = cal.Current as MethodRhythm;
            if (m != null)
            {
                yield return Until(() => m.DemoTimes.Count > 0, 3f, "the demonstration");
                var times = new System.Collections.Generic.List<float>(m.DemoTimes);
                int k = 0;
                while (k < times.Count && cal.Busy && !m.Solved)
                {
                    if (cal.Ctx.time >= times[k] + 0.08f) { lmbDown = true; k++; }
                    yield return null;
                }
                yield return Until(() => m.Solved || m.TryingAgain, 4f, "the tapping-along verdict");
                Log($"tapping along from the first beat ({k} taps): solved = {m.Solved}, {Time.realtimeSinceStartup - holdAt:0.0} s from the hold");
                Shot("09_grass_tapped_along");
                yield return Until(() => !cal.Busy, 6f, "the second session to end");
            }
            rmb = false;
            yield return new WaitForSecondsRealtime(1f);
            Log($"end: scene '{Groove.Scene}', energy {Groove.Energy:0.00}");
            Finish(null);
        }

        void Finish(string failure)
        {
            if (failure != null) Log("FAILED: " + failure);
            Log($"errors/exceptions in the log: {errors}");
            File.WriteAllText(Path.Combine(OutDir, "report.txt"), log.ToString());
            Finished = true;
        }
    }
}
