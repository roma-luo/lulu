using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 90_CalibrationLab: the prototype test scene (plan week 2, appendix B table).
    /// Four methods (A, C, F, H) with the same five sounds (hum, tumbleweed, pages, conversation, wind),
    /// plus stations for the three special cases (impossible, join, summit), a corridor for the camera
    /// test, and live toggles for every other row of the table. Each attempt is written to a CSV.
    /// F1 shows/hides the panel. 1–4 switch the method.
    /// </summary>
    public class LabDirector : MonoBehaviour
    {
        public List<SoundSource> stations = new List<SoundSource>();
        public SoundSource impossible, join, wind, summit;
        public PathMover tumbleweed;
        public Vector3 tumbleStart;

        Game g;
        bool panel = true;
        bool kGrey, kDesat, kHeavy;
        float darken;
        string note = "";
        Vector2 scroll;
        readonly Dictionary<SoundSource, float> resetAt = new Dictionary<SoundSource, float>();

        IEnumerator Start()
        {
            g = Game.I;
            yield return null;
            g.SetChapter(Chapter.Lab);
            g.timeOfDay.SetGoal(0.3f, true);
            g.calibration.showLabReadout = true;
            CalibrationManager.GreyboxHints = false;         // the lab tests whether it reads without text
            RebuildQueue();
            g.calibration.SessionEnded += OnEnded;
            g.lulu.GetComponent<LuluFootsteps>().volume = 0.3f;
            g.music.Set("ch2_harp", 0.0f);
        }

        void RebuildQueue()
        {
            var s = g.swarm;
            s.columns.Clear(); s.oranges.Clear();
            if (s.harmony != null) for (int i = 0; i < 24; i++) s.harmony.SetVoice(i, false);
            Story.StartingQueue(s);
            s.AddOrange(g.lulu.transform.position + Vector3.up, OrangeMode.Trail, true);
        }

        void OnEnded(SoundSource s, CalResult r, float held)
        {
            if (s == null) return;
            if (s == impossible && r == CalResult.Done)
            {
                Story.PlayError();
                g.swarm.AddOrange(g.lulu.body.PalmPoint, OrangeMode.Trail);
            }
            if (s == wind && r == CalResult.Done)
            {
                // the wind becomes orange fireflies instead of a column
                g.swarm.cloudTarget = (i, t) => g.lulu.transform.position + Quaternion.Euler(0, t * 40f + i * 7f, 0) * new Vector3(0, 0.8f + (i % 7) * 0.12f, 1.2f + (i % 5) * 0.4f);
                g.swarm.cloudSpawn = i => g.lulu.body.PalmPoint;
                g.swarm.SetCloudCount(Mathf.Min(g.swarm.cloudCount + 150, 1500));
                s.collected = true;
            }
            if (s == summit && r == CalResult.Cancel) { }
            if (s.collected || r == CalResult.Done) resetAt[s] = Time.time + 2.5f;
        }

        void Update()
        {
            if (LuluInput.F1Down) panel = !panel;
            if (LuluInput.NumberDown >= 1 && LuluInput.NumberDown <= 5 && !g.calibration.Busy)
                CalibrationManager.SetMethod((CalMethod)(LuluInput.NumberDown - 1));
            if (GameUI.I != null) GameUI.I.freeCursor = panel;
            g.cam.orbitEnabled = !panel;

            // sounds come back so a tester can repeat them
            var done = new List<SoundSource>();
            foreach (var kv in resetAt) if (Time.time >= kv.Value) done.Add(kv.Key);
            foreach (var s in done) { resetAt.Remove(s); s.ResetSource(); }
            if (tumbleweed != null && tumbleweed.Finished) tumbleweed.Restart(tumbleStart);

            // K04 preview
            var b = g.lulu.body;
            b.grey = kGrey ? darken : 0f;
            if (PostFX.I != null) PostFX.I.desaturate = kDesat ? -darken * 0.8f : 0f;
            var fs = g.lulu.GetComponent<LuluFootsteps>(); fs.heavy = kHeavy && darken > 0.3f;
            g.lulu.speedScale = kHeavy ? Mathf.Lerp(1f, 0.6f, darken) : 1f;

            // summit station: holding has no end in the lab; release ends it
            if (g.calibration.Active == summit && g.calibration.Ctx != null && !LuluInput.RmbHeld) g.calibration.ForceEnd(CalResult.Done);
        }

        void OnGUI()
        {
            float S = UiStyle.Scale;
            var st = UiStyle.Small;
            // station labels
            var cam = g != null ? g.cam.Cam : null;
            if (cam != null)
                foreach (var s in FindObjectsByType<SoundSource>(FindObjectsSortMode.None))
                {
                    float d = Vector3.Distance(s.transform.position, g.lulu.transform.position);
                    if (d > 14f) continue;
                    Vector3 p = cam.WorldToScreenPoint(s.transform.position + Vector3.up * 1.2f);
                    if (p.z <= 0) continue;
                    string label = s.displayName + (s.special != CalSpecial.Normal ? $" ({s.special})" : "") + (s.collected ? " ✓" : "") + (s.failCount > 0 ? $"  fails {s.failCount}" : "");
                    GUI.Label(new Rect(p.x - 120, Screen.height - p.y, 240, 24), label, st);
                }

            GUI.Label(new Rect(20, 16, 900, 26), $"CALIBRATION LAB   method: {CalibrationManager.Method}   (1 A · 2 C · 3 F · 4 H · 5 F+A = the game's, F1 panel)", st);
            if (!panel || g == null) return;

            float w = 380 * S, x = Screen.width - w - 16, y = 16;
            GUI.Box(new Rect(x - 8, y - 8, w + 16, Screen.height - 32), "");
            GUILayout.BeginArea(new Rect(x, y, w, Screen.height - 48));
            scroll = GUILayout.BeginScrollView(scroll);
            GUILayout.Label("Tester");
            PrototypeLog.Tester = GUILayout.TextField(PrototypeLog.Tester);
            GUILayout.Label("C04 · method");
            GUILayout.BeginHorizontal();
            foreach (CalMethod m in System.Enum.GetValues(typeof(CalMethod)))
                if (GUILayout.Toggle(CalibrationManager.Method == m, m == CalMethod.FA_CloseTune ? "F+A" : m.ToString().Substring(0, 1), "Button")) if (!g.calibration.Busy) CalibrationManager.SetMethod(m);
            GUILayout.EndHorizontal();
            if (GUILayout.Button("Reset all sounds")) foreach (var s in FindObjectsByType<SoundSource>(FindObjectsSortMode.None)) s.ResetSource();

            CalibrationManager.GreyboxHints = GUILayout.Toggle(CalibrationManager.GreyboxHints, " show the how-to line (off = testing without text)");

            GUILayout.Space(8);
            GUILayout.Label($"D01 · starting columns: {Story.StartColumns}");
            GUILayout.BeginHorizontal();
            foreach (int n in new[] { 4, 6, 8 }) if (GUILayout.Button(n.ToString())) { Story.StartColumns = n; RebuildQueue(); }
            GUILayout.EndHorizontal();

            GUILayout.Label("G01 · the error (impossible station)");
            Story.ErrorSilent = GUILayout.Toggle(Story.ErrorSilent, Story.ErrorSilent ? " silence" : " system beep");

            GUILayout.Label("K04 · Lulu darkening");
            kGrey = GUILayout.Toggle(kGrey, " grey shell + light dust");
            kDesat = GUILayout.Toggle(kDesat, " lower saturation");
            kHeavy = GUILayout.Toggle(kHeavy, " heavy, slow steps (to 60%)");
            darken = GUILayout.HorizontalSlider(darken, 0f, 1f);

            GUILayout.Space(8);
            GUILayout.Label("0.3 · camera");
            var prof = g.cam.profile;
            prof.distance = Slider("distance", prof.distance, 1.5f, 4f);
            prof.pivotHeight = Slider("height", prof.pivotHeight, 0.6f, 1.8f);
            prof.shoulder = Slider("shoulder", prof.shoulder, 0f, 1f);
            prof.fov = Slider("fov", prof.fov, 40f, 75f);
            g.cam.SetProfile(prof, 0f);

            GUILayout.Label("0.5 · queue");
            var sw = g.swarm;
            sw.startBack = Slider("start back", sw.startBack, 0.2f, 2f);
            sw.startUp = Slider("start up", sw.startUp, 0.8f, 2.5f);
            sw.spread = Slider("spread", sw.spread, 0.4f, 2.5f);
            sw.stepBack = Slider("step back", sw.stepBack, 0.15f, 0.8f);
            sw.stepUp = Slider("step up", sw.stepUp, 0f, 0.4f);

            GUILayout.Space(8);
            GUILayout.Label("Note for the log");
            note = GUILayout.TextField(note);
            if (GUILayout.Button("Write note")) { PrototypeLog.Note(note); note = ""; }
            GUILayout.Label("Log: " + PrototypeLog.PathCsv, GUILayout.Width(w - 20));
            GUILayout.Label($"fireflies: {sw.EntityCount} + cloud {sw.cloudCount}   fps {1f / Mathf.Max(0.0001f, Time.smoothDeltaTime):F0}");
            GUILayout.EndScrollView();
            GUILayout.EndArea();
        }

        static float Slider(string label, float v, float a, float b)
        {
            GUILayout.BeginHorizontal();
            GUILayout.Label($"{label} {v:F2}", GUILayout.Width(120));
            v = GUILayout.HorizontalSlider(v, a, b);
            GUILayout.EndHorizontal();
            return v;
        }
    }
}
