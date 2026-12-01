using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (2026-12-01, test only: the itch page's stills and the trailer's footage) Pictures and frame sequences taken to a
    /// plan while the autopilot plays the game:
    ///   Lulu.exe -autopilot "D:/abs/run" -chapter N -autopilot-optional -clean -film "D:/abs/out" -film-plan "D:/abs/plan.json"
    ///            [-film-survey 8] [-film-timeout 900] [-film-autoshots] [-shot-scale 2]
    ///            [-screen-width 1920 -screen-height 1080 -screen-fullscreen 0]
    /// Exists only with -film. Each plan item is triggered by an autopilot beat (the names its Shot() takes), a Sound
    /// Garden element collected, or a time into a chapter; it is a still (PNG) or a clip (JPG frames at a fixed fps, game
    /// time stepped by Time.captureDeltaTime at 1x); its camera is the game's own or an override (LuluCamera.SetOverride)
    /// that follows Lulu. Everything taken is logged in out/film.log (enough to take it again). It quits when everything
    /// is taken, when the route is complete, or at -film-timeout (real seconds). Without -film nothing here runs.
    /// The full description, the plan's fields and examples: Docs/FILM_TOOLS.md.
    /// </summary>
    [DefaultExecutionOrder(95)]       // (LateUpdate before LuluCamera's, 100: keeps our camera on top of the chapters' shots)
    public class FilmShots : MonoBehaviour
    {
        // ------------------------------------------------------------------ the plan file (JsonUtility)

        [Serializable] public class FilmPlan { public FilmItem[] items; }

        [Serializable]
        public class FilmItem
        {
            public string name = "";
            // trigger
            public string beat = "";            // an autopilot beat name; a trailing * matches its start ("c3_t*")
            public string collected = "";       // a garden element id ("s3_frog"), or "any"
            public int chapter = 0;             // alone (with afterSeconds): that many game seconds into this chapter; with beat / collected: only in it
            public float afterSeconds = 0f;
            public float delay = 0f;            // game seconds after the trigger
            public bool retrigger = false;      // every time the trigger comes again, not just the first (names get _1, _2 …)
            // what
            public string kind = "still";       // "still" | "clip"
            public int scale = 0;               // still: 0 = -shot-scale; clip: 0 = 1
            public bool png = false;            // clip frames as PNG (default JPG)
            public bool jpg = false;            // a still as JPG (default PNG)
            public int quality = 95;            // JPG quality
            public float seconds = 4f;          // clip length (s of game time = s of film)
            public int fps = 30;
            public bool hold = false;           // the autopilot stands still (and stops rowing) while this is taken
            public bool matte = false;          // a still: also <name>_solo.png (Lulu and the glide flower alone) and <name>_empty.png, to cut her out
            public int settle = 6;             // frames after the camera is in place before a still is saved / a clip starts
            public int count = 1;               // repeat: this many, every `every` game seconds (names get _00, _01 …)
            public float every = 0f;
            public FilmCam cam = new FilmCam();
        }

        [Serializable]
        public class FilmCam
        {
            public string mode = "";            // "" = the game's own camera, "orbit", "fixed"
            // orbit (follows Lulu's position and, smoothed by `follow`, her heading)
            public float dist = 4f, height = 1.5f, yaw0 = 0f, yawSpeed = 0f, lookUp = 0.9f, lookAhead = 0f, distSpeed = 0f, heightSpeed = 0f;
            public float follow = 0.8f;         // s: how slowly the orbit turns after her heading (still: none)
            // fixed
            public Vector3 pos, look;
            public bool lookAtLulu = false;
            // both
            public float fov = 0f;              // 0 = the camera's field of view when the shot starts
            public float blend = 0f;            // s, real (LuluCamera.BlendSlow taken out); 0 = cut
            public float blendOut = 0f;         // s back to the game's camera; 0 = cut
            public bool noClamp = false;        // fixed only: allow under the ground / water
        }

        // ------------------------------------------------------------------ start

        string outDir;
        FilmItem[] items = new FilmItem[0];
        readonly Dictionary<FilmItem, int> fired = new Dictionary<FilmItem, int>();
        float survey, nextSurvey, timeout = -1f, realStart;
        StreamWriter log;
        Game G => Game.I;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string dir = Arg("-film");
            if (string.IsNullOrEmpty(dir) || FindAnyObjectByType<FilmShots>() != null) return;
            var go = new GameObject("FilmShots");
            DontDestroyOnLoad(go);
            var f = go.AddComponent<FilmShots>();
            f.outDir = Path.GetFullPath(dir);
            // the autopilot's own pictures are not wanted on a film run (its beats still come): -film-autoshots keeps them
            Autopilot.SkipFiles = Array.IndexOf(Environment.GetCommandLineArgs(), "-film-autoshots") < 0;
        }

        static string Arg(string name)
        {
            var a = Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        static float ArgF(string name, float def) =>
            float.TryParse(Arg(name) ?? "", NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : def;

        void Start()
        {
            Directory.CreateDirectory(outDir);
            log = new StreamWriter(Path.Combine(outDir, "film.log"), true) { AutoFlush = true };
            realStart = Time.realtimeSinceStartup;
            Log($"film start {DateTime.Now:yyyy-MM-dd HH:mm:ss}, output {outDir}, screen {Screen.width}x{Screen.height}, shot-scale {ShotCapture.Scale}, clean {CleanView.On}, autopilot {(Autopilot.I != null || Arg("-autopilot") != null)}");
            string plan = Arg("-film-plan");
            if (!string.IsNullOrEmpty(plan)) LoadPlan(plan);
            survey = ArgF("-film-survey", 0f);
            if (survey > 0f) { nextSurvey = Time.time + survey; Log($"survey every {survey:0.#} game s into {Path.Combine(outDir, "survey")}"); }
            float to = ArgF("-film-timeout", 0f);
            if (to > 0f) timeout = to;
            if (items.Length == 0 && survey <= 0f) Log("nothing to take: no -film-plan items and no -film-survey");

            Autopilot.Beat += OnBeat;
            Autopilot.Completed += OnCompleted;
            SoundGarden.ElementCollected += OnCollected;
            StartCoroutine(Runner());
        }

        void OnDestroy()
        {
            Autopilot.Beat -= OnBeat;
            Autopilot.Completed -= OnCompleted;
            SoundGarden.ElementCollected -= OnCollected;
        }

        void LoadPlan(string path)
        {
            try
            {
                var p = JsonUtility.FromJson<FilmPlan>(File.ReadAllText(path));
                items = p != null && p.items != null ? p.items : new FilmItem[0];
            }
            catch (Exception e) { Log($"ERROR the plan {path} could not be read: {e.Message}"); items = new FilmItem[0]; return; }
            // does JsonUtility give a field left out of the file its initializer here? (If not, every 0 below means "not written".)
            var probe = JsonUtility.FromJson<FilmPlan>("{\"items\":[{}]}");
            bool inits = probe != null && probe.items != null && probe.items.Length == 1 && probe.items[0].cam != null
                         && Mathf.Approximately(probe.items[0].cam.height, 1.5f) && probe.items[0].settle == 6;
            for (int i = 0; i < items.Length; i++)
            {
                var it = items[i];
                if (it.cam == null) it.cam = new FilmCam();
                if (string.IsNullOrEmpty(it.name)) it.name = "item" + i.ToString("00");
                foreach (char c in Path.GetInvalidFileNameChars()) it.name = it.name.Replace(c, '_');
                if (string.IsNullOrEmpty(it.kind)) it.kind = "still";
                it.kind = it.kind.ToLowerInvariant();
                if (it.fps <= 0) it.fps = 30;
                if (it.seconds <= 0f) it.seconds = 4f;
                if (it.quality <= 0) it.quality = 95;
                if (it.count < 1) it.count = 1;
                if (it.cam.dist <= 0f) it.cam.dist = 4f;
                if (it.cam.mode == null) it.cam.mode = "";
                it.cam.mode = it.cam.mode.ToLowerInvariant();
                if (!inits)
                {
                    if (it.settle <= 0) it.settle = 6;
                    if (it.cam.height == 0f) it.cam.height = 1.5f;
                    if (it.cam.lookUp == 0f) it.cam.lookUp = 0.9f;
                    if (it.cam.follow == 0f) it.cam.follow = 0.8f;
                }
                if (it.settle < 0) it.settle = 0;
                fired[it] = 0;
                Log($"plan {it.name}: {it.kind}, trigger {Trigger(it)}, delay {it.delay:0.##}, cam {(it.cam.mode == "" ? "game" : it.cam.mode)}{(it.count > 1 ? $", x{it.count} every {it.every:0.##} s" : "")}");
            }
            Log($"plan {path}: {items.Length} items (field defaults from initializers: {inits})");
        }

        static string Trigger(FilmItem it)
        {
            var s = new List<string>();
            if (!string.IsNullOrEmpty(it.beat)) s.Add("beat " + it.beat);
            if (!string.IsNullOrEmpty(it.collected)) s.Add("collected " + it.collected);
            if (it.chapter != 0) s.Add("chapter " + it.chapter);
            if (string.IsNullOrEmpty(it.beat) && string.IsNullOrEmpty(it.collected)) s.Add($"after {it.afterSeconds:0.##} s");
            return string.Join(", ", s);
        }

        void Log(string s) { log?.WriteLine($"{Time.realtimeSinceStartup - realStart,7:F1}s  {s}"); }

        // ------------------------------------------------------------------ triggers

        class Job { public FilmItem item; public string name, trigger; public float due; public bool survey; public FilmCam cam; }
        readonly List<Job> queue = new List<Job>();
        bool busy, routeDone, quitting, summaryWritten;
        int lastChapter = int.MinValue; float chapterSince;

        bool InChapter(FilmItem it) => it.chapter == 0 || (G != null && (int)G.chapter == it.chapter);

        void OnBeat(string beat)
        {
            foreach (var it in items)
            {
                if (string.IsNullOrEmpty(it.beat) || !InChapter(it)) continue;
                bool match = it.beat.EndsWith("*") ? beat.StartsWith(it.beat.Substring(0, it.beat.Length - 1), StringComparison.Ordinal) : beat == it.beat;
                if (match) Fire(it, "beat " + beat);
            }
        }

        void OnCollected(GardenElement e, Vector3 at)
        {
            if (e == null) return;
            foreach (var it in items)
            {
                if (string.IsNullOrEmpty(it.collected) || !InChapter(it)) continue;
                if (it.collected == "any" || it.collected == e.id) Fire(it, "collected " + e.id);
            }
        }

        void OnCompleted(string where) { routeDone = true; Log($"route complete ({where})"); }

        void Fire(FilmItem it, string why)
        {
            int n = fired[it];
            if (n > 0 && !it.retrigger) return;
            fired[it] = n + 1;
            string baseName = it.retrigger && n > 0 ? it.name + "_" + n : it.name;
            for (int k = 0; k < it.count; k++)
            {
                string name = it.count > 1 ? baseName + "_" + k.ToString("00") : baseName;
                queue.Add(new Job { item = it, name = name, trigger = why, due = Time.time + it.delay + k * it.every, cam = it.cam });
            }
            Log($"trigger {it.name}: {why} at game {Time.time:F2} s");
        }

        void Update()
        {
            if (G == null) return;
            int ch = (int)G.chapter;
            if (ch != lastChapter) { lastChapter = ch; chapterSince = Time.time; }
            foreach (var it in items)
            {
                if (fired[it] > 0 || !string.IsNullOrEmpty(it.beat) || !string.IsNullOrEmpty(it.collected)) continue;
                float since = it.chapter == 0 ? Time.time : (ch == it.chapter ? Time.time - chapterSince : -1f);
                if (since >= 0f && since >= it.afterSeconds) Fire(it, it.chapter == 0 ? $"{it.afterSeconds:0.##} s in" : $"chapter {it.chapter} + {it.afterSeconds:0.##} s");
            }
            if (survey > 0f && Time.time >= nextSurvey && !quitting && !routeDone && G.lulu != null)
            {
                nextSurvey = Time.time + survey;
                string stem = $"c{ch}_t{Time.time:0000}";
                queue.Add(new Job { name = stem + "_a_game", survey = true, trigger = "survey", due = Time.time, cam = new FilmCam() });
                queue.Add(new Job { name = stem + "_b_low_wide", survey = true, trigger = "survey", due = Time.time, cam = new FilmCam { mode = "orbit", dist = 9f, height = 1.2f, lookUp = 0.9f, lookAhead = 25f, fov = 40f, follow = 0.8f } });
                queue.Add(new Job { name = stem + "_c_front_side", survey = true, trigger = "survey", due = Time.time, cam = new FilmCam { mode = "orbit", dist = 5f, yaw0 = 150f, height = 1.4f, lookUp = 0.9f, fov = 35f, follow = 0.8f } });
            }
            Autopilot.HoldQuit = busy || queue.Count > 0;

            if (quitting) return;
            bool timedOut = timeout > 0f && Time.realtimeSinceStartup - realStart > timeout;
            if (timedOut) { Log($"timeout ({timeout:0} real s)"); Finish(); return; }
            if (busy || queue.Count > 0) return;
            if (routeDone) { Finish(); return; }
            bool allDone = items.Length > 0 && survey <= 0f;
            foreach (var it in items) if (fired[it] == 0 || it.retrigger) { allDone = false; break; }
            if (allDone) { Log("every item taken"); Finish(); }
        }

        void Finish()
        {
            if (quitting) return;
            quitting = true;
            Summary();
            Autopilot.HoldQuit = false;
            Application.Quit();
        }

        void Summary()
        {
            if (summaryWritten) return;
            summaryWritten = true;
            var never = new List<string>();
            foreach (var it in items) if (fired.TryGetValue(it, out int n) && n == 0) never.Add($"{it.name} ({Trigger(it)})");
            foreach (var j in queue) never.Add($"{j.name} (triggered by {j.trigger}, not taken yet)");
            Log(never.Count == 0 ? "not triggered: none" : "not triggered: " + string.Join("; ", never));
        }

        void OnApplicationQuit()
        {
            RestoreTime();
            Summary();
            Log("quit");
            log?.Dispose();
            log = null;
        }

        // ------------------------------------------------------------------ taking them, one at a time

        IEnumerator Runner()
        {
            while (true)
            {
                yield return null;
                if (busy || queue.Count == 0 || G == null || G.lulu == null || G.cam == null) continue;
                Job next = null;
                foreach (var j in queue) if (Time.time >= j.due && (next == null || j.due < next.due)) next = j;
                if (next == null) continue;
                queue.Remove(next);
                busy = true;
                if (Time.time - next.due > 0.5f) Log($"{next.name}: {Time.time - next.due:F1} game s late (another shot was running)");
                if (!next.survey && next.item.kind == "clip") yield return Clip(next);
                else yield return Still(next);
                busy = false;
            }
        }

        // the time settings a clip changes, to put back
        bool timeSaved; float savedScale, savedCapture, savedTempo; bool savedHold;

        void RestoreTime()
        {
            if (!timeSaved) return;
            timeSaved = false;
            Time.captureDeltaTime = savedCapture;
            Time.timeScale = savedScale;
            MusicDirector.TempoScale = savedTempo;
            Autopilot.TimeHeld = false;
        }

        IEnumerator Still(Job j)
        {
            var it = j.item;
            int scale = !j.survey && it.scale > 0 ? it.scale : j.survey ? 1 : ShotCapture.Scale;
            bool png = !j.survey && !it.jpg;
            bool hold = !j.survey && it.hold;
            int settle = j.survey ? (string.IsNullOrEmpty(j.cam.mode) ? 0 : 6) : it.settle;
            bool keepHold = Autopilot.HoldStill;
            if (hold) Autopilot.HoldStill = true;
            try
            {
                yield return CamIn(j.cam);
                for (int f = 0; f < settle; f++) yield return null;
                yield return new WaitForEndOfFrame();
                string file = Path.Combine(j.survey ? Path.Combine(outDir, "survey") : outDir, j.name + (png ? ".png" : ".jpg"));
                var tex = ShotCapture.Grab(scale);
                if (tex != null)
                {
                    ShotCapture.Save(tex, file, png, j.survey ? 90 : it.quality);
                    Line(j, "still", file, $"{tex.width}x{tex.height}");
                    Destroy(tex);
                    if (!j.survey && it.matte)
                    {
                        // (the cover) the same frame twice more: Lulu and her flower alone, and nothing: see ShotCapture.GrabSolo
                        ShotCapture.GrabSolo(scale, out var solo, out var empty);
                        if (solo != null) { ShotCapture.Save(solo, Path.Combine(outDir, j.name + "_solo.png"), true, 95); Destroy(solo); }
                        if (empty != null) { ShotCapture.Save(empty, Path.Combine(outDir, j.name + "_empty.png"), true, 95); Destroy(empty); }
                    }
                }
                else Log($"ERROR {j.name}: no picture (no camera)");
            }
            finally
            {
                CamOut(j.cam);
                if (hold) Autopilot.HoldStill = keepHold;
            }
        }

        IEnumerator Clip(Job j)
        {
            var it = j.item;
            int fps = Mathf.Max(1, it.fps);
            int frames = Mathf.Max(1, Mathf.RoundToInt(it.seconds * fps));
            int scale = it.scale > 0 ? it.scale : 1;
            string dir = Path.Combine(outDir, j.name);
            Directory.CreateDirectory(dir);
            // 1x game time, stepped exactly 1/fps a frame, whatever the autopilot's speed; put back afterwards
            if (!timeSaved) { savedScale = Time.timeScale; savedCapture = Time.captureDeltaTime; savedTempo = MusicDirector.TempoScale; timeSaved = true; }
            savedHold = Autopilot.HoldStill;
            Autopilot.TimeHeld = true;
            Time.timeScale = 1f;
            Time.captureDeltaTime = 1f / fps;
            MusicDirector.TempoScale = 1f;
            if (it.hold) Autopilot.HoldStill = true;
            float t0 = 0f; int done = 0; string res = "";
            try
            {
                yield return CamIn(j.cam);
                for (int f = 0; f < it.settle; f++) yield return null;
                t0 = Time.time;
                for (int f = 0; f < frames; f++)
                {
                    yield return new WaitForEndOfFrame();
                    var tex = ShotCapture.Grab(scale);
                    if (tex == null) { Log($"ERROR {j.name}: no picture at frame {f}"); break; }
                    res = $"{tex.width}x{tex.height}";
                    ShotCapture.Save(tex, Path.Combine(dir, "f_" + f.ToString("00000") + (it.png ? ".png" : ".jpg")), it.png, it.quality);
                    Destroy(tex);
                    if (f == 0) Line(j, "clip start", dir, res);
                    done++;
                }
                Line(j, "clip end", dir, res);
            }
            finally
            {
                CamOut(j.cam);
                if (it.hold) Autopilot.HoldStill = savedHold;
                RestoreTime();
            }
            var ci = CultureInfo.InvariantCulture;
            File.WriteAllText(Path.Combine(dir, "clip.txt"), string.Format(ci,
                "name {0}\nframes {1}\nfps {2}\nresolution {3}\nformat {4}\ngame_time_start {5:F3}\ngame_time_end {6:F3}\ntrigger {7}\nffmpeg -framerate {2} -i f_%05d.{4} -c:v libx264 -crf 16 -pix_fmt yuv420p {0}.mp4\n",
                j.name, done, fps, res, it.png ? "png" : "jpg", t0, Time.time, j.trigger));
        }

        /// <summary>One line in film.log: enough to take it again (where Lulu was, where the camera was).</summary>
        void Line(Job j, string what, string file, string res)
        {
            var ci = CultureInfo.InvariantCulture;
            var l = G.lulu.transform; var c = G.cam.transform;
            Log(string.Format(ci, "{0} {1}: trigger [{2}], chapter {3}, game t {4:F2}, lulu pos {5} yaw {6:F1}, cam pos {7} euler {8} fov {9:F1}, cam mode {10}, {11}, {12}",
                what, j.name, j.trigger, (int)G.chapter, Time.time, V(l.position), l.eulerAngles.y, V(c.position), V(c.eulerAngles), G.cam.Cam.fieldOfView,
                string.IsNullOrEmpty(j.cam.mode) ? "game" : j.cam.mode, res, file));
        }

        static string V(Vector3 v) => string.Format(CultureInfo.InvariantCulture, "({0:F2},{1:F2},{2:F2})", v.x, v.y, v.z);

        // ------------------------------------------------------------------ the camera

        // the game's own override, read from LuluCamera's private fields so a chapter's shot running underneath ours is put
        // back afterwards (and a chapter's SetOverride during ours does not take the picture over)
        static readonly FieldInfo FnField = typeof(LuluCamera).GetField("overrideFn", BindingFlags.NonPublic | BindingFlags.Instance);
        static readonly FieldInfo TargetField = typeof(LuluCamera).GetField("overrideTarget", BindingFlags.NonPublic | BindingFlags.Instance);

        Func<CamPose> ours;
        Func<CamPose> gameFn; bool gameOn;

        Func<CamPose> GameFn() => FnField != null ? FnField.GetValue(G.cam) as Func<CamPose> : null;
        bool GameOn() => TargetField != null && (float)TargetField.GetValue(G.cam) > 0.5f;

        IEnumerator CamIn(FilmCam c)
        {
            if (string.IsNullOrEmpty(c.mode)) yield break;
            var cam = G.cam;
            gameFn = GameFn(); gameOn = gameFn != null && GameOn();
            var st = new CamState { c = c, fov0 = cam.Cam.fieldOfView };
            ours = () => Pose(st);
            float slow = LuluCamera.BlendSlow > 1e-3f ? LuluCamera.BlendSlow : 1f;
            cam.SetOverride(ours, Mathf.Max(0f, c.blend) / slow);
            if (c.blend > 0f)
            {
                float until = Time.realtimeSinceStartup + c.blend + 2f;
                while (cam.OverrideWeight < 0.999f && Time.realtimeSinceStartup < until) yield return null;
            }
            yield return null;          // (one frame drawn with it)
        }

        void CamOut(FilmCam c)
        {
            if (string.IsNullOrEmpty(c.mode) || ours == null || G == null || G.cam == null) { ours = null; return; }
            var cam = G.cam;
            float slow = LuluCamera.BlendSlow > 1e-3f ? LuluCamera.BlendSlow : 1f;
            float b = Mathf.Max(0f, c.blendOut) / slow;
            // back to what the game had (its shot, if one was on), else to the game's camera
            if (gameOn && gameFn != null) cam.SetOverride(gameFn, b);
            else cam.ClearOverride(b);
            ours = null; gameFn = null; gameOn = false;
        }

        void LateUpdate()
        {
            // a chapter set or cleared its own shot while ours is on: remember it (to put back) and keep ours on top
            if (ours == null || G == null || G.cam == null || FnField == null) return;
            var now = GameFn();
            if (now == ours) return;
            gameFn = now; gameOn = now != null && GameOn();
            G.cam.SetOverride(ours, 0f);
        }

        class CamState { public FilmCam c; public float fov0, t, yaw; public bool init; }

        CamPose Pose(CamState s)
        {
            var c = s.c;
            var lt = G.lulu.transform;
            float dt = G.cam.FrameDt;
            Vector3 L = lt.position;
            Vector3 fwd = lt.forward; fwd.y = 0f;
            float heading = fwd.sqrMagnitude > 1e-6f ? Quaternion.LookRotation(fwd).eulerAngles.y : 0f;
            if (!s.init) { s.init = true; s.yaw = heading; }
            else
            {
                s.t += dt;
                float k = c.follow > 1e-4f ? 1f - Mathf.Exp(-dt / c.follow) : 1f;
                s.yaw = Mathf.LerpAngle(s.yaw, heading, k);
            }
            float fov = c.fov > 0f ? c.fov : s.fov0;
            Vector3 pos, look;
            if (c.mode == "fixed")
            {
                pos = c.pos;
                look = c.lookAtLulu ? L + Vector3.up * c.lookUp : c.look;
                if (!c.noClamp) pos = KeepAbove(pos, L);
            }
            else
            {
                // orbit: yaw0 0 = straight behind her, 90 = her left, -90 = her right, 180 = in front
                float d = Mathf.Max(0.3f, c.dist + c.distSpeed * s.t);
                float h = c.height + c.heightSpeed * s.t;
                float a = s.yaw + 180f + c.yaw0 + c.yawSpeed * s.t;
                pos = L + Quaternion.Euler(0f, a, 0f) * Vector3.forward * d + Vector3.up * h;
                look = L + Vector3.up * c.lookUp + Quaternion.Euler(0f, s.yaw, 0f) * Vector3.forward * c.lookAhead;
                pos = KeepAbove(pos, L);
            }
            return CamPose.LookAt(pos, look, fov);
        }

        /// <summary>The camera never under the ground (+0.3 m) nor, by the river and in the gorge while Lulu is on the water,
        /// under the water (+0.3 m). The night desert has its own ground (LuluCamera.groundHeight, which also keeps the
        /// final pose over it); elsewhere a ray down onto layer 8, from just over the higher of the camera and Lulu.</summary>
        Vector3 KeepAbove(Vector3 p, Vector3 lulu)
        {
            float min = float.NegativeInfinity;
            var gh = G.cam.groundHeight;
            if (gh != null) min = gh(p) + 0.3f;
            else
            {
                var from = new Vector3(p.x, Mathf.Max(p.y, lulu.y + 1f) + 1.5f, p.z);
                if (Physics.Raycast(from, Vector3.down, out var hit, 300f, 1 << 8, QueryTriggerInteraction.Ignore)) min = hit.point.y + 0.3f;
            }
            if ((G.chapter == Chapter.River || G.chapter == Chapter.Gorge) && lulu.y > RiverCourse.WaterTop - 0.5f)
                min = Mathf.Max(min, RiverCourse.WaterTop + 0.3f);
            if (p.y < min) p.y = min;
            return p;
        }
    }
}
