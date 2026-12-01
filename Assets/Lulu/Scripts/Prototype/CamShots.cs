using System.Collections;
using System.Globalization;
using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (2026-12-01) Frames of the camera's feel, for comparing before / after the smoothing (CamFeel, PAINTERLY_RECIPE §12).
    /// Starts itself; nothing else in the game knows it. Launch a build with an ABSOLUTE folder (ScreenCapture writes
    /// nothing to a relative one):
    ///
    ///   Lulu.exe -camshots "D:/abs/Logs/run_x" -chapter 3                  the pan test (default)
    ///   Lulu.exe -camshots "D:/abs/Logs/run_x" -ch1-end                    the same at chapter 1's cliff tip
    ///   Lulu.exe -camshots "D:/abs/Logs/run_x" -chapter 3 -camshots-collect the listening close-up and a collection
    ///   options: -cam-legacy (record "before")  -camfeel "D:/abs/camfeel.json"  -camshots-size 960x540
    ///            -camshots-noise 0.3 (unevenness of the scripted mouse, 0..1)  -camshots-settle 2 (s before recording)
    ///            -camshots-hold 3 (collect: seconds held before it is made to succeed)  -camshots-tap (collect: the bot taps
    ///            the rhythm back instead, the real success; records the whole hold, can be many frames)
    ///
    /// The pan test: once the scene is ready (Lulu walking, input not blocked, no black, no scripted shot) and settled, a
    /// fixed scripted mouse through LuluInput.TestLook, the game stepped 1/60 s per frame (Time.captureDeltaTime):
    ///   0-0.5 s still; 0.5-2.0 s right at 90 deg/s; 2.0-3.0 s still; 3.0-3.8 s four flicks of 0.2 s, +-400 deg/s yaw and
    ///   +-60 deg/s pitch; 3.8-5.0 s still. 300 frames pan_0000.png ...
    /// The collect test: Lulu put next to the nearest sound that can be collected, facing it; 1 s still, then RMB held
    /// (LuluInput.TestRmbHeld) so the hold starts as a player's would; after -camshots-hold s it is made to succeed
    /// (CalibrationManager.ForceEnd), or with -camshots-tap the bot taps it; then 4 s more. Frames col_0000.png ...
    /// camshots.csv: one row per frame (aim and shown yaw / pitch, camera position, rotation, its turn speed and move speed,
    /// fov, the close-up's weight, PostFX focus and distortion, where Lulu is on the screen). camshots.log: what happened.
    /// Then it quits. Disk: ~300 frames of 960x540 png, about 0.3 GB; it is one heavy-writing job (CLAUDE.md, disk load).
    /// </summary>
    [DefaultExecutionOrder(-1100)]     // before LuluInputDriver (-1000): the scripted mouse is in place for this frame's poll
    public class CamShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string f = Arg("-camshots");
            if (string.IsNullOrEmpty(f) || FindAnyObjectByType<CamShots>() != null) return;
            var go = new GameObject("CamShots");
            DontDestroyOnLoad(go);
            go.AddComponent<CamShots>().folder = f;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        static bool Flag(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

        static float ArgF(string name, float def)
        {
            string s = Arg(name);
            return !string.IsNullOrEmpty(s) && float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? v : def;
        }

        const float Step = 1f / 60f;
        const int PanFrames = 300;

        string folder;
        StreamWriter csv, log;
        float started;
        Game G => Game.I;

        int frame = -1;                 // the frame being recorded (-1: not recording)
        float[] yawIn, pitchIn;         // the pan test's scripted mouse, deg/s per frame
        bool panInput, tapMode;
        string phase = "";
        Quaternion prevRot; Vector3 prevPos; bool havePrev;
        CalResult? ended; int endedFrame = -1;

        void Log(string s)
        {
            log?.WriteLine($"{Time.realtimeSinceStartup - started,7:F2}s  game {Time.time,8:F3}  {s}");
            Debug.Log("[CamShots] " + s);
        }

        void OnDestroy()
        {
            if (frame >= 0) Time.captureDeltaTime = 0f;
            LuluInput.TestLookOn = false; LuluInput.TestRmbHeld = false; LuluInput.TestLmbDown = false;
            if (G != null && G.calibration != null) G.calibration.SessionEnded -= OnEnded;
            csv?.Dispose(); log?.Dispose();
        }

        void OnEnded(SoundSource s, CalResult r, float held)
        {
            ended = r; endedFrame = frame;
            Log($"session ended: {(s != null ? s.displayName : "?")} -> {r} after {held:F2} s (frame {frame})");
        }

        void Update()
        {
            if (frame < 0) return;
            Time.timeScale = Game.Paused ? 0f : 1f;
            Time.captureDeltaTime = Step;
            if (panInput && yawIn != null && frame < yawIn.Length && G != null && G.cam != null)
            {
                float k = Step / Mathf.Max(1e-3f, G.cam.orbitSpeed);
                LuluInput.TestLookOn = true;
                // camera: yaw += Look.x * orbitSpeed, pitch -= Look.y * orbitSpeed
                LuluInput.TestLook = new Vector2(yawIn[frame] * k, -pitchIn[frame] * k);
            }
            else { LuluInput.TestLookOn = true; LuluInput.TestLook = Vector2.zero; }     // the real mouse never counts while recording
            // -camshots-tap: the rhythm tapped back as the bot does it (GardenPlayCheck)
            if (tapMode && G != null && G.calibration != null && G.calibration.Current is MethodRhythm m && G.calibration.Ctx != null)
            {
                m.BotAim(G.calibration.Ctx, Time.deltaTime, out bool tap);
                if (tap) LuluInput.TestLmbDown = true;
            }
        }

        IEnumerator Start()
        {
            started = Time.realtimeSinceStartup;
            folder = Path.GetFullPath(folder);
            Directory.CreateDirectory(folder);
            log = new StreamWriter(Path.Combine(folder, "camshots.log"), false) { AutoFlush = true };
            Application.runInBackground = true;
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
            int w = 960, h = 540;
            string size = Arg("-camshots-size");
            if (!string.IsNullOrEmpty(size))
            {
                var wh = size.ToLowerInvariant().Split('x');
                if (wh.Length == 2) { int.TryParse(wh[0], out w); int.TryParse(wh[1], out h); }
            }
            Screen.SetResolution(w, h, FullScreenMode.Windowed);
            bool collect = Flag("-camshots-collect");
            tapMode = Flag("-camshots-tap");
            var feel = CamFeel.Live;
            Log($"camshots start: {(collect ? "collect" : "pan")}, out {folder}, {w}x{h}, legacy {feel.legacy}");
            Log("camfeel " + JsonUtility.ToJson(feel));

            // ---- the scene ready: Lulu walking, input live, no black, no scripted shot (or 120 s, then anyway)
            float until = Time.realtimeSinceStartup + 120f;
            while (Time.realtimeSinceStartup < until && !Ready()) yield return null;
            if (!Ready()) Log($"NOT READY after 120 s, going on anyway: {State()}");
            else Log("ready: " + State());
            float settle = ArgF("-camshots-settle", 2f);
            for (float t = 0f; t < settle; t += Time.unscaledDeltaTime) yield return null;
            if (G == null || G.cam == null || G.lulu == null) { Log("FAILED: no game / camera / Lulu"); yield return Quit(); yield break; }

            csv = new StreamWriter(Path.Combine(folder, "camshots.csv"), false) { AutoFlush = false };
            csv.WriteLine("frame,t,phase,in_yaw_dps,in_pitch_dps,aim_yaw,view_yaw,aim_pitch,view_pitch,cam_x,cam_y,cam_z,cam_rot_y,cam_rot_x," +
                          "turn_dps,move_mps,fov,focusW,overrideW,post_focus,post_focus_shown,distortion,distortion_shown,lulu_x,lulu_y,lulu_z,lulu_sx,lulu_sy,legacy");

            if (collect) yield return Collect();
            else yield return Pan();

            csv.Flush();
            Log("done");
            yield return Quit();
        }

        bool Ready()
        {
            var g = G;
            if (g == null || g.lulu == null || g.cam == null || g.calibration == null) return false;
            if (LuluInput.Blocked || Game.Paused || (g.lulu.mode != MoveMode.Walk && g.lulu.mode != MoveMode.Boat)) return false;
            if (PostFX.I != null && PostFX.I.black > 0.05f) return false;
            return g.cam.OverrideWeight < 0.01f && g.cam.FocusWeight < 0.01f;
        }

        string State()
        {
            var g = G;
            if (g == null) return "no Game";
            return $"chapter {g.chapter}, lulu {(g.lulu != null ? g.lulu.mode.ToString() : "-")} at {(g.lulu != null ? g.lulu.transform.position : Vector3.zero)}, " +
                   $"blocked {LuluInput.Blocked}, black {(PostFX.I != null ? PostFX.I.black : -1f):F2}, override {(g.cam != null ? g.cam.OverrideWeight : -1f):F2}, " +
                   $"orbit {(g.cam != null && g.cam.orbitEnabled)}";
        }

        IEnumerator Quit()
        {
            frame = -1;
            Time.captureDeltaTime = 0f;
            LuluInput.TestLookOn = false; LuluInput.TestRmbHeld = false;
            yield return new WaitForSecondsRealtime(1f);
            csv?.Flush();
            Application.Quit();
        }

        // ------------------------------------------------------------------ the pan test

        IEnumerator Pan()
        {
            float noise = Mathf.Clamp01(ArgF("-camshots-noise", 0.3f));
            var rng = new System.Random(12345);
            yawIn = new float[PanFrames]; pitchIn = new float[PanFrames];
            for (int k = 0; k < PanFrames; k++)
            {
                float y = 0f, p = 0f;
                if (k >= 30 && k < 120) y = 90f;                                  // 0.5-2.0 s: a steady pan right
                else if (k >= 180 && k < 228)                                      // 3.0-3.8 s: four flicks
                {
                    float s = ((k - 180) / 12) % 2 == 0 ? 1f : -1f;
                    y = 400f * s; p = 60f * s;
                }
                float j = 1f + noise * ((float)rng.NextDouble() * 2f - 1f);    // a real mouse is never even frame to frame
                yawIn[k] = y * j; pitchIn[k] = p * j;
            }
            Log($"pan: {PanFrames} frames, noise {noise:F2}, orbitSpeed {G.cam.orbitSpeed}");
            panInput = true;
            yield return Record(PanFrames, "pan", k => k < 30 ? "still" : k < 120 ? "sweep" : k < 180 ? "stop" : k < 228 ? "flick" : "stop2", null);
            panInput = false;
            LuluInput.TestLookOn = false;
        }

        // ------------------------------------------------------------------ the collect test

        IEnumerator Collect()
        {
            var g = G;
            SoundSource best = null; float bd = float.MaxValue;
            Vector3 lp = g.lulu.transform.position;
            foreach (var s in CalibrationManager.Sources)
            {
                if (s == null || !s.isActiveAndEnabled || !s.available || s.collected || s.moving) continue;
                float d = s.FlatDistance(lp);
                if (d < bd) { bd = d; best = s; }
            }
            if (best == null) { Log("FAILED: no sound to collect in the loaded scenes"); yield break; }
            Log($"nearest sound: {best.displayName} ({best.gardenId}) {bd:F1} m off, radius {best.radius:F1}");

            if (g.lulu.mode != MoveMode.Walk)
            {
                Log($"FAILED: Lulu is not walking ({g.lulu.mode}); the collect test puts her next to the sound on foot (use -chapter 1 / 3 or -ch1-end)");
                yield break;
            }
            // stand next to it, facing it (the run is not walked: the same place every time)
            Vector3 sp = best.transform.position;
            Vector3 dir = sp - lp; dir.y = 0f;
            if (dir.sqrMagnitude < 1e-4f) dir = g.lulu.transform.forward;
            dir.Normalize();
            Vector3 stand = sp - dir * Mathf.Min(1.2f, best.radius * 0.5f);
            float gy = lp.y;
            if (Physics.Raycast(new Vector3(stand.x, Mathf.Max(sp.y, lp.y) + 6f, stand.z), Vector3.down, out var hit, 40f, ~(1 << 2), QueryTriggerInteraction.Ignore)) gy = hit.point.y;
            g.lulu.Teleport(new Vector3(stand.x, gy + 0.05f, stand.z), Quaternion.LookRotation(dir).eulerAngles.y);
            g.cam.SnapBehind();
            for (float t = 0f; t < 1.5f; t += Time.unscaledDeltaTime) yield return null;
            Log($"standing {best.FlatDistance(g.lulu.transform.position):F2} m from it; near: {(g.calibration.Near != null ? g.calibration.Near.displayName : "nothing")}");
            g.calibration.SessionEnded += OnEnded;

            float holdSecs = ArgF("-camshots-hold", 3f);
            int holdAt = 60, forceAt = holdAt + Mathf.RoundToInt(holdSecs * 60f), afterFrames = 240, maxFrames = tapMode ? 60 * 60 : forceAt + 60 + afterFrames;
            bool begun = false;
            yield return Record(maxFrames, "col", k =>
            {
                if (ended.HasValue) return k - endedFrame < afterFrames ? "after" : "end";
                return k < holdAt ? "before" : "hold";
            }, k =>
            {
                // decided at the end of frame k, in effect from frame k + 1
                var cal = g.calibration;
                if (k == holdAt - 1) { LuluInput.TestRmbHeld = true; Log("RMB held"); }
                if (k == holdAt + 3 && !cal.Busy && !ended.HasValue)
                {
                    Log($"the hold did not start from RMB (near: {(cal.Near != null ? cal.Near.displayName : "nothing")}): Begin() directly");
                    cal.Begin(best);
                }
                if (!begun && cal.Busy) { begun = true; Log($"hold began at frame {k}"); }
                if (!tapMode && k == forceAt && cal.Busy) { Log("made to succeed (ForceEnd)"); cal.ForceEnd(CalResult.Success); }
                if (ended.HasValue && LuluInput.TestRmbHeld && k - endedFrame >= 30) { LuluInput.TestRmbHeld = false; Log("RMB let go"); }
                return ended.HasValue && k - endedFrame >= afterFrames;     // true: stop
            });
            if (!ended.HasValue) Log("FAILED: the session never ended");
            LuluInput.TestRmbHeld = false;
        }

        // ------------------------------------------------------------------ recording

        /// <summary>Records up to n frames (name_0000.png ...) stepped 1/60 s each. onFrame(k) runs after frame k is saved;
        /// returning true stops.</summary>
        IEnumerator Record(int n, string name, System.Func<int, string> phaseAt, System.Func<int, bool> onFrame)
        {
            Time.captureDeltaTime = Step;
            frame = 0; havePrev = false;
            yield return null;                          // frame 0 runs with the step and the scripted mouse
            for (int k = 0; k < n; k++)
            {
                // (frame is k here: set before this frame's Update, which put frame k's scripted mouse in)
                phase = phaseAt(k);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{name}_{k:0000}.png"));
                Row(k);
                if (onFrame != null && onFrame(k)) { Log($"stopped after frame {k}"); break; }
                if (k % 60 == 0) csv.Flush();
                frame = k + 1;                          // the next frame's Update reads it
                yield return null;
            }
            frame = -1;
            Time.captureDeltaTime = 0f;
            LuluInput.TestLookOn = false;
        }

        void Row(int k)
        {
            var g = G;
            var c = g.cam;
            var fp = c.FinalPose;
            float turn = havePrev ? Quaternion.Angle(prevRot, fp.rot) / Step : 0f;
            float move = havePrev ? (fp.pos - prevPos).magnitude / Step : 0f;
            prevRot = fp.rot; prevPos = fp.pos; havePrev = true;
            Vector3 lp = g.lulu.transform.position;
            Vector3 sc = c.Cam != null ? c.Cam.WorldToViewportPoint(lp + Vector3.up * 0.7f) : Vector3.zero;
            var e = fp.rot.eulerAngles;
            var pf = PostFX.I;
            float iy = panInput && yawIn != null && k < yawIn.Length ? yawIn[k] : 0f;
            float ip = panInput && pitchIn != null && k < pitchIn.Length ? pitchIn[k] : 0f;
            string F(float v) => v.ToString("0.####", CultureInfo.InvariantCulture);
            csv.WriteLine(string.Join(",", new[]
            {
                k.ToString(CultureInfo.InvariantCulture), F(k * Step), phase, F(iy), F(ip),
                F(c.yaw), F(c.ViewYaw), F(c.pitch), F(c.ViewPitch),
                F(fp.pos.x), F(fp.pos.y), F(fp.pos.z), F(e.y), F(e.x > 180f ? e.x - 360f : e.x),
                F(turn), F(move), F(fp.fov), F(c.FocusWeight), F(c.OverrideWeight),
                F(pf != null ? pf.focus : 0f), F(pf != null ? pf.FocusShown : 0f), F(pf != null ? pf.distortion : 0f), F(pf != null ? pf.DistortionShown : 0f),
                F(lp.x), F(lp.y), F(lp.z), F(sc.x), F(sc.y), CamFeel.Live.legacy ? "1" : "0"
            }));
        }
    }
}
