using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

namespace Lulu
{
    /// <summary>
    /// Plays the whole route by itself for testing: launch a build with
    ///   -autopilot "C:/some/folder" [-autopilot-speed 4] [-chapter N]
    /// It drives LuluInput directly (after the real poll), treats normal calibrations as solved
    /// (CalibrationManager.AutoSolve), screenshots each chapter start and every 40 s, logs per-chapter
    /// minutes and anything that got stuck, and quits after the epilogue.
    /// Add -autopilot-human to test the real thing: no calibration is auto-solved, and the mouse, RMB/LMB and Tab
    /// go in as device events through the same path a person's hand uses, with a human's lag and noise on top.
    /// </summary>
    [DefaultExecutionOrder(-990)]
    public class Autopilot : MonoBehaviour
    {
        string folder;
        float speed = 4f;
        Game G => Game.I;
        Vector3? target;
        float stuckT, checkT; Vector3 lastPos; string targetName = "";
        int shot;
        float nextShot = 5f;
        float shotEvery = 40f;          // -autopilot-shots <seconds of game time>: closer together, to look at one stretch
        StreamWriter log;
        float wPulse;
        float started;
        bool wantRmb, wantLmb, wantJog, wantW;
        string phase = "", lastPhase = "";

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string f = Arg("-autopilot");
            if (string.IsNullOrEmpty(f) || FindAnyObjectByType<Autopilot>() != null) return;
            var go = new GameObject("Autopilot");
            DontDestroyOnLoad(go);
            var a = go.AddComponent<Autopilot>();
            a.folder = f;
            if (float.TryParse(Arg("-autopilot-speed") ?? "", out float s)) a.speed = s;
            if (float.TryParse(Arg("-autopilot-shots") ?? "", out float se) && se > 0.5f) a.shotEvery = se;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        void Start()
        {
            I = this;
            // a relative folder means "from where the game was started": ScreenCapture would otherwise put it under Lulu_Data
            folder = Path.GetFullPath(folder);
            Directory.CreateDirectory(folder);
            log = new StreamWriter(Path.Combine(folder, "autopilot.log"), false) { AutoFlush = true };
            Log($"autopilot start, speed {speed}, output {folder}");
            MusicDirector.TempoScale = speed;     // the stair steps on the music's beat, which runs on the audio clock
            var args = System.Environment.GetCommandLineArgs();
            human = System.Array.IndexOf(args, "-autopilot-human") >= 0;
            // two more ways through, to prove what the narrative promises: the optional sounds can all be collected
            // (C11), and the river can be finished without collecting anything (J03)
            withOptional = System.Array.IndexOf(args, "-autopilot-optional") >= 0;
            noRiverSounds = System.Array.IndexOf(args, "-autopilot-nocollect") >= 0;
            compareMode = Arg("-autopilot-compare");
            // for measuring (M4-2): without vertical sync the per-chapter fps lines show the real headroom, not the
            // display's refresh rate
            if (System.Array.IndexOf(args, "-autopilot-novsync") >= 0)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                Log("vertical sync off: fps lines are uncapped");
            }
            if (withOptional) Log("collecting the optional sounds too");
            if (noRiverSounds) Log("collecting nothing on the river");
            CalibrationManager.AutoSolve = !human;
            Log(human ? "human input mode: real device events, nothing auto-solved" : "calibrations auto-solved");
            Application.logMessageReceived += (c, st, t) => { if (t == LogType.Exception || t == LogType.Error) Log("ERROR " + c + " | " + st.Split('\n')[0]); else if (c.StartsWith("[Lulu]")) Log(c); };
            started = Time.realtimeSinceStartup;
        }

        void Log(string s) { log?.WriteLine($"{Time.realtimeSinceStartup - started,7:F1}s  {s}"); }

        Chapter lastChapter = (Chapter)(-1);
        bool human, withOptional, noRiverSounds;
        Vector2 humanCmd, humanMouse;
        SoundSource shotSource;
        int bookStage, bookRetries; float bookTimer;

        /// <summary>Everything a hand would do, sent as device events, so LuluInput.Poll reads it like the real thing.</summary>
        void SendDevices(bool tab)
        {
            var mouse = Mouse.current; var kb = Keyboard.current;
            if (mouse != null)
            {
                // RawMouseDelta = pixels × 0.1 × sensitivity
                var st = new MouseState { delta = humanMouse / (0.1f * Mathf.Max(0.01f, LuluInput.Sensitivity)) };
                st = st.WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Right, wantRmb).WithButton(UnityEngine.InputSystem.LowLevel.MouseButton.Left, wantLmb);
                InputSystem.QueueStateEvent(mouse, st);
            }
            if (kb != null) InputSystem.QueueStateEvent(kb, tab ? new KeyboardState(Key.Tab) : new KeyboardState());
        }

        /// <summary>Once the first sound is collected: open the sound book with Tab, screenshot it, close it.</summary>
        bool BookTest()
        {
            if (bookStage >= 4 || G.swarm.Find(SoundKind.Hum) == null) return false;
            bookTimer += Time.unscaledDeltaTime;
            bool tab = false;
            switch (bookStage)
            {
                case 0: tab = true; bookStage = 1; bookTimer = 0f; Log("pressing Tab"); break;
                case 1: if (bookTimer > 1.5f) { Log($"book open: {GameUI.I.Open}, paused: {Game.Paused}"); StartCoroutine(Shot("book")); bookStage = 2; bookTimer = 0f; } break;
                case 2: if (bookTimer > 1f) { tab = true; bookStage = 3; bookTimer = 0f; Log("pressing Tab again"); } break;
                case 3:
                    if (bookTimer > 1f)
                    {
                        Log($"book open: {GameUI.I.Open}, paused: {Game.Paused}");
                        // (§11.27: run join44 stayed in the open book, paused, for the whole run: the closing Tab was not read) again, a few times
                        if (GameUI.I.Open && bookRetries++ < 3) { bookStage = 2; bookTimer = 0f; Log("the book is still open: Tab again"); }
                        else bookStage = 4;
                    }
                    break;
            }
            return tab;
        }
        int frames; float ftSum, ftMax;
        int segFrames; float segSum; float nextPosLog;
        bool freezing;                  // time stopped while one frame is shot with each test sky (Shot, -canopy-sky ABC)
        string compareMode;             // -autopilot-compare refl | reflsoft | grain | perf | grainmotion | dark (see Shot)

        void Update()
        {
            if (G == null || G.lulu == null) return;
            if (!Game.Paused && !freezing && !TimeHeld) Time.timeScale = speed;
            // (2026-12-01) the start page (a run from the start): one picture of it, then Start Game, as a player would
            if (!startMenuDone && StartMenu.Current != null && StartMenu.Current.Interactive) { startMenuDone = true; StartCoroutine(StartMenuStep()); }
            // frame time per chapter (the budget: steady at the river and the summit, where fireflies peak)
            float ft = Time.unscaledDeltaTime;
            frames++; ftSum += ft; if (ft > ftMax && frames > 30) ftMax = ft;
            // (§11.16, measuring) chapter 1: every 2 s of real time where Lulu is and whether he stands on anything
            if (G.chapter == Chapter.Wasteland && Time.unscaledTime > nextPosLog)
            {
                nextPosLog = Time.unscaledTime + 2f;
                var cc = G.lulu.GetComponent<CharacterController>();
                Log($"where: {G.lulu.transform.position} mode {G.lulu.mode} grounded {(cc != null && cc.isGrounded)} ({phase})");
            }
            // (§11.14, measuring) the river in stretches: every 5 s of real time, the frame rate and where Lulu is
            if (G.chapter == Chapter.River || G.chapter == Chapter.Gorge || G.chapter == Chapter.NightDesert)
            {
                segFrames++; segSum += ft;
                // (2026-11-25: the gorge too, with how far along its line he is and its time of day)
                string where = G.chapter == Chapter.Gorge && GorgeDirector.Current != null ? $"gorge s {GorgeDirector.Current.CurrentS:F0} t {GorgeDirector.Current.T:F2}"
                    : G.chapter == Chapter.NightDesert && NightDesertDirector.Current != null ? $"desert s {NightDesertDirector.Current.CurrentS:F0}" : $"z {G.lulu.transform.position.z:F0}";
                if (segSum > 5f) { Log($"fps stretch {where} ({phase}): {segFrames / segSum:F0}"); segFrames = 0; segSum = 0f; }
            }
            if (ft > 0.1f && frames > 30) Log($"hitch {ft * 1000f:F0} ms ({phase}, scenes loaded {UnityEngine.SceneManagement.SceneManager.sceneCount})");
            if (G.chapter != lastChapter)
            {
                if (frames > 0) Log($"fps {lastChapter}: avg {frames / Mathf.Max(0.001f, ftSum):F0}, worst frame {ftMax * 1000f:F0} ms, fireflies {G.swarm.EntityCount} + cloud {G.swarm.cloudCount}");
                // test only: -autopilot-stop river ends the run once the river's frame rate is logged (for measuring)
                if (lastChapter == Chapter.River && Arg("-autopilot-stop") == "river") { Log("stopped after the river"); log.Flush(); Application.Quit(); }
                frames = 0; ftSum = 0f; ftMax = 0f;
                lastChapter = G.chapter;
                Log($"chapter {G.chapter}");
                // (not once the route is complete: with -chapter N the title starts that chapter again during the 3 s
                // before quitting, and its first frame, before the space streams in, was the all-brown last shot)
                if (!quitting) StartCoroutine(Shot("ch" + (int)G.chapter));
            }
            // one every 40 s of game time, whatever the speed: enough to lay a chapter out as a contact sheet
            if (Time.time > nextShot) { nextShot = Time.time + shotEvery; StartCoroutine(Shot($"c{(int)G.chapter}_t{(int)Time.time:0000}")); }

            // the only screens the game has, once each: pause and settings early on, the sound book once the hall has emptied a page
            // (-clean: no menus at all)
            if (!menusShot && !human && !CleanView.On && G.chapter == Chapter.Wasteland && G.swarm.Find(SoundKind.Hum) != null && !G.calibration.Busy && !LuluInput.Blocked)
            { menusShot = true; StartCoroutine(ShootScreens(false)); }
            if (!bookShot && !CleanView.On && G.chapter == Chapter.OldHall && GameUI.I.FirstEmptyPage() >= 0 && !Game.Paused)
            { bookShot = true; StartCoroutine(ShootScreens(true)); }

            KeyframeShots();

            wantRmb = wantLmb = wantJog = wantW = false;
            target = null;
            Decide();
            // (test only, -grooveshots-hold) a garden sound is listened to only inside its hold, after its 'before' frames
            if (HoldMode && !HoldListen && !G.calibration.Busy && IsGardenNear(G.lulu.transform.position)) wantRmb = false;
            if (phase != lastPhase) { Log($"phase: {phase}  at {G.lulu.transform.position}  mode {G.lulu.mode}"); lastPhase = phase; }
            Drive();
        }

        /// <summary>
        /// The five frames that set the look (Docs/art/STYLE.md §7), each taken at the same moment of every run so
        /// they can be laid beside their reference images (python Tools/keyframes.py).
        /// </summary>
        readonly bool[] keyDone = new bool[5];

        void KeyframeShots()
        {
            var l = G.lulu.transform.position;
            Chapter1Shots(l);
            // Not one of the five keyframes, but the 40-second shots kept missing it: the summit, just after the lift
            // sets him down above the clouds (flow notes, chapter 5). Taken four seconds in, when the wide shot has
            // finished blending in; by then he is already holding the summit's sound, so this one is taken whether
            // or not the camera is "free".
            bool onSummit = G.chapter == Chapter.OldTower && G.lulu.mode == MoveMode.Walk && l.y > World.TowerHeight - 2f;
            if (onSummit && summitSince < 0f) summitSince = Time.time;
            if (!summitShot && onSummit && Time.time - summitSince > 4f && !Game.Paused)
            {
                summitShot = true;
                StartCoroutine(Shot("c5_summit"));
                Log("shot: summit");
            }
            // the seed head sound (it replaced the rising sphere): shot while he holds it, a second in (the close-up)
            if (!seedShot && G.chapter == Chapter.River && G.calibration.Busy && G.calibration.Active != null && G.calibration.Active.name.Contains("Seed Head"))
            {
                if (seedSince < 0f) seedSince = Time.time;
                if (Time.time - seedSince > 1.5f) { seedShot = true; StartCoroutine(Shot("seed_head")); }
            }
            bool free = G.cam.FocusWeight <= 0.01f && !Game.Paused && PostFX.I.black < 0.05f;
            // the seed head seen from the boat as it comes up to it (the sound at z 539)
            if (!seedApproachShot && free && G.chapter == Chapter.River && G.lulu.mode == MoveMode.Boat && l.z > 530.5f && !G.calibration.Busy)
            { seedApproachShot = true; StartCoroutine(Shot("seed_approach")); }
            if (!free) return;
            void Take(int i, string name) { keyDone[i] = true; StartCoroutine(Shot("key" + (i + 1) + "_" + name)); Log("keyframe " + (i + 1) + " " + name); }
            // 1 · the crest: the library's dome comes into view, the tower beyond it, LULU in the sky
            // (the alpine meadow: when he walks into the crest zone, where the title comes up)
            if (!keyDone[0] && G.chapter == Chapter.Wasteland && c1 != null && c1.crest != null && c1.crest.Entered && G.cam.extraDistance >= c1.tune.crestBack * 0.9f) Take(0, "crest");
            // 2 · the round hall: light through the dome, the three corridors
            if (!keyDone[1] && G.chapter == Chapter.Library && l.z > 411f && l.z < 425f && Mathf.Abs(l.x) < 4f) Take(1, "library_hall");
            // 3 · rowing under the lotus roof
            if (!keyDone[2] && G.chapter == Chapter.River && G.lulu.mode == MoveMode.Boat && l.z > 585f) Take(2, "river_rowing");
            // (2026-11-25) the end of the rowing stretch, as the boat comes up to it
            if (!riverEndShot && G.chapter == Chapter.River && G.lulu.mode == MoveMode.Boat && l.z > 900f) { riverEndShot = true; StartCoroutine(Shot("river_z900")); Log("shot: river_z900"); }
            // and the seam: the boat coming up to the river's end (the valley and the water stop at RiverCourse.EndZ)
            if (!seamShot && G.chapter == Chapter.Gorge && G.lulu.mode == MoveMode.Boat && l.z > RiverCourse.EndZ - 6f) { seamShot = true; StartCoroutine(Shot("gorge_river_end")); Log("shot: gorge_river_end"); }
            // 4 · arriving at the white disc: shallow water, the colonnade, the sunken hall
            // (4 and 5 are out of the flow since 2026-11-25; the gorge's frames are beats Chapter4Gorge asks for, BeatShot)
            if (!keyDone[3] && G.chapter == Chapter.OldHall && G.lulu.mode == MoveMode.Walk && l.z > 1684f) Take(3, "tower_base");      // ten metres out, still in the wide arrival shot
            // 5 · the climb at night, the silencing ripples coming down
            if (!keyDone[4] && G.chapter == Chapter.OldTower && G.lulu.mode == MoveMode.Climb && l.y > World.DiscY + 9f) Take(4, "climb");
            // (§10, test only) -autopilot-compare nearfade: also whenever a leaf is in the way between the eye and Lulu, 1.2 to
            // 4.5 m out (up to six times, 6 s apart), so the settings can be compared on the frames they are for
            if (compareMode == "nearfade" && nearBlockShots < 6 && Time.time > nextNearBlock && G.chapter == Chapter.River
                && G.lulu.mode == MoveMode.Boat && RiverLife.Current != null && Camera.main != null
                && RiverLife.Current.LeafInTheWay(Camera.main.transform.position, l + Vector3.up * 0.7f, 1.2f, 4.5f, out float blockAt))
            {
                nearBlockShots++; nextNearBlock = Time.time + 6f;
                Log($"a leaf in the way at {blockAt:F1} m");
                StartCoroutine(Shot($"nearblock{nearBlockShots}"));
            }
        }

        int nearBlockShots;
        float nextNearBlock;
        bool summitShot, seedShot, seedApproachShot, riverEndShot, seamShot;
        float summitSince = -1f, seedSince = -1f;

        bool menusShot, bookShot, startMenuDone;

        IEnumerator StartMenuStep()
        {
            yield return new WaitForSecondsRealtime(StartMenu.Look.fadeIn + 0.3f);     // the bars all the way in
            yield return Shot("start_menu");
            Log("start menu: shot, pressing Start Game");
            if (StartMenu.Current != null) StartMenu.Current.Choose(0);
        }

        IEnumerator ShootScreens(bool emptyBookPage)
        {
            var ui = GameUI.I;
            var wait = new WaitForSecondsRealtime(0.4f);
            if (emptyBookPage)
            {
                ui.ShowForTest(1, ui.FirstEmptyPage());
                yield return wait; yield return Shot("book_emptied_page"); yield return wait;
            }
            else
            {
                ui.ShowForTest(2); yield return wait; yield return Shot("pause"); yield return wait;
                ui.ShowForTest(0); ui.ShowForTest(3); yield return wait; yield return Shot("settings"); yield return wait;
                ui.ShowForTest(0); ui.ShowForTest(1, 0); yield return wait; yield return Shot("book"); yield return wait;
            }
            ui.ShowForTest(0);
            Log($"screens shot ({(emptyBookPage ? "book with an emptied page" : "pause, settings, book")}); paused: {Game.Paused}");
        }

        /// <summary>The run now (null outside -autopilot): story scripts can ask for a picture at a beat (the river fall, §11.13).</summary>
        public static Autopilot I { get; private set; }
        /// <summary>(Test only, GrooveShots -grooveshots-hold) the run waits where it is; HoldListen: it may listen to HoldSource.</summary>
        public static bool HoldStill, HoldListen;
        public static SoundSource HoldSource;
        /// <summary>(Test only) -grooveshots-hold is on: the run never listens by itself, only while GrooveShots lets it (HoldListen).</summary>
        public static bool HoldMode;
        Boat holdBoat;
        public void BeatShot(string name) { StartCoroutine(Shot(name)); Log("beat " + name); }

        /// <summary>(2026-12-01, FilmShots) Every picture the run takes, by name, as it is asked for: the run's beats.</summary>
        public static event System.Action<string> Beat;
        /// <summary>(FilmShots) The run has reached its end (route complete or back at the title); it quits 3 s later.</summary>
        public static event System.Action<string> Completed;
        /// <summary>(FilmShots) While set, the run leaves Time.timeScale alone (a clip is recorded at 1x).</summary>
        public static bool TimeHeld;
        /// <summary>(FilmShots) While set, the run's quit at the end waits (a shot is still being taken).</summary>
        public static bool HoldQuit;
        /// <summary>(FilmShots, -film without -film-autoshots) The beats are still sent, but the run saves no pictures of its own.</summary>
        public static bool SkipFiles;

        IEnumerator Shot(string name)
        {
            Beat?.Invoke(name);
            if (SkipFiles) yield break;
            // -canopy-sky ABC (TimeOfDay.canopySkyAll): the same frame three times, once with each sky under the lotus,
            // time stopped in between, so the three are exactly comparable (test only)
            var tod = G != null ? G.timeOfDay : null;
            if (tod != null && tod.canopySkyAll)
            {
                float ts = Time.timeScale;
                freezing = true;
                Time.timeScale = 0f;
                int index = shot++;
                int keepSky = tod.canopySky;
                string[] letters = { "A", "B", "C" };
                for (int k = 0; k < 3; k++)
                {
                    tod.canopySky = k;
                    yield return null;                         // a frame drawn with this sky
                    yield return new WaitForEndOfFrame();
                    ShotCapture.Capture(Path.Combine(folder, $"{index:00}_{name}_{letters[k]}.png"));
                }
                yield return null;
                tod.canopySky = keepSky;
                Time.timeScale = ts;
                freezing = false;
                yield break;
            }
            // -autopilot-compare refl | reflsoft | grain | perf: the same river frame several ways, time stopped (test only)
            //   refl: the reflection off / on; reflsoft: the stage-2 reflection / now; grain: none / screen / surface;
            //   perf: the old per-frame path (everything as in stage 2) / the fast path
            // -autopilot-compare grainmotion: three moments 1/30 s apart, each shot with the grain on the screen and on the
            //   surface: how far the specks slide against the water when the camera moves
            if (compareMode != null && G != null && G.chapter == Chapter.River && RiverReflection.I != null)
            {
                int index = shot++;
                if (compareMode == "grainmotion")
                {
                    // three moments 1/30 s apart (two 1/60 s frames each, whatever the real frame time while saving), and at
                    // each, time stopped, the same frame with the grain on the screen and on the surface
                    float ts0 = Time.timeScale;
                    freezing = true;
                    // first a few 1/60 s frames, so the camera has settled from the 4x autopilot speed (without them the
                    // first moment jumped well away from the next two)
                    Time.captureDeltaTime = 1f / 60f;
                    Time.timeScale = 1f;
                    for (int w = 0; w < 6; w++) yield return null;
                    for (int k = 0; k < 3; k++)
                    {
                        Time.timeScale = 0f;
                        foreach (var mode in new[] { "screen", "surface" })
                        {
                            Shader.SetGlobalFloat("_LuluGrainOverride", mode == "screen" ? 2f : 3f);
                            yield return new WaitForEndOfFrame();
                            ShotCapture.Capture(Path.Combine(folder, $"{index:00}_{name}_{mode}{k}.png"));
                            yield return null;
                        }
                        Time.captureDeltaTime = 1f / 60f;
                        Time.timeScale = 1f;
                        yield return null;
                        yield return null;
                    }
                    Time.captureDeltaTime = 0f;
                    Shader.SetGlobalFloat("_LuluGrainOverride", 0f);
                    Time.timeScale = ts0;
                    freezing = false;
                    yield break;
                }
                string[] labels = compareMode == "refl" || compareMode == "dark" ? new[] { "off", "on" } : compareMode == "reflsoft" ? new[] { "before", "now" }
                                : compareMode == "grain" ? new[] { "none", "screen", "surface" }
                                : compareMode == "nearfade" ? new[] { "near0", "near1", "near2", "near3" } : new[] { "before", "now" };
                float ts = Time.timeScale;
                freezing = true;
                Time.timeScale = 0f;
                for (int k = 0; k < labels.Length; k++)
                {
                    if (compareMode == "refl") RiverReflection.scale = k;
                    if (compareMode == "reflsoft") Shader.SetGlobalFloat("_LuluReflOld", k == 0 ? 1f : 0f);
                    if (compareMode == "grain") Shader.SetGlobalFloat("_LuluGrainOverride", k + 1f);
                    if (compareMode == "perf") RiverLife.perfOld = k == 0;
                    if (compareMode == "dark") RiverLife.darkCompare = k;
                    if (compareMode == "nearfade") RiverLife.nearCompare = k;
                    yield return null;
                    yield return null;                         // the reflection camera has rendered with it
                    yield return new WaitForEndOfFrame();
                    ShotCapture.Capture(Path.Combine(folder, $"{index:00}_{name}_{labels[k]}.png"));
                }
                yield return null;
                RiverReflection.scale = 1f;
                Shader.SetGlobalFloat("_LuluReflOld", 0f);
                Shader.SetGlobalFloat("_LuluGrainOverride", 0f);
                if (compareMode == "perf") RiverLife.perfOld = false;
                RiverLife.darkCompare = -1;
                RiverLife.nearCompare = -1;
                Time.timeScale = ts;
                freezing = false;
                yield break;
            }
            yield return new WaitForEndOfFrame();
            // (§10, test only) on the river, the camera of every shot, for Tools/diag/game_seams.py (which leaves cut through
            // which, as this camera sees them): name, position, forward, up, vertical field of view, aspect
            if (G != null && G.chapter == Chapter.River && Camera.main != null)
            {
                var c = Camera.main; var tr = c.transform;
                var ci = System.Globalization.CultureInfo.InvariantCulture;
                File.AppendAllText(Path.Combine(folder, "river_cams.txt"), string.Format(ci, "{0:00}_{1} {2} {3} {4} {5} {6} {7} {8} {9} {10} {11} {12}\n",
                    shot, name, tr.position.x, tr.position.y, tr.position.z, tr.forward.x, tr.forward.y, tr.forward.z, tr.up.x, tr.up.y, tr.up.z, c.fieldOfView, c.aspect));
            }
            ShotCapture.Capture(Path.Combine(folder, $"{shot++:00}_{name}.png"));
        }

        // ------------------------------------------------------------ decisions per chapter

        void Decide()
        {
            var l = G.lulu.transform.position;
            var cal = G.calibration;
            if (cal.Busy)
            {
                var a = cal.Active;
                wantRmb = true;
                if (a.special == CalSpecial.Wind && cal.Ctx.laughed && cal.Ctx.time > 4f) wantRmb = false;    // let it go
                if (a.special == CalSpecial.Summit && Has("voice")) wantRmb = false;
                if (a.moving) { target = a.transform.position; wantJog = a.FlatDistance(l) > 1.6f; if (a.FlatDistance(l) < 1.2f) target = null; }
                if (CalibrationManager.Method == CalMethod.C_Trace) wantLmb = true;
                if (human)
                {
                    float dt = Time.deltaTime;         // game time: the simulated hand is as fast at 4x as at 1x
                    var aim = cal.Current.BotAim(cal.Ctx, dt, out bool lmb);
                    wantLmb = lmb;
                    humanCmd = Vector2.Lerp(humanCmd, aim * 0.55f, 1f - Mathf.Exp(-dt / 0.3f));
                    humanMouse = Vector2.ClampMagnitude(humanCmd + Random.insideUnitCircle * 0.6f, 4f);
                    if (cal.Ctx.time > 1.5f && a != shotSource) { shotSource = a; StartCoroutine(Shot("cal_" + a.kind)); }
                    return;
                }
                phase = "calibrating " + a.displayName;
                return;
            }
            if (Chapter4Gorge.Priming) { phase = "priming the river's light for chapter 4"; return; }
            // (2026-11-30, test only: GrooveShots -grooveshots-hold) wait where it is: the boat neither rowed nor steered, Lulu
            // not walking; listening to the held sound only once its 'before' frames are taken
            if (HoldStill)
            {
                phase = HoldListen ? "groove hold: listening" : "groove hold: waiting";
                target = null;
                var gs = Groove.Fx.shots;
                bool far = HoldSource != null && HoldSource.FlatDistance(l) > gs.holdNear;
                if (G.lulu.mode == MoveMode.Boat)
                {
                    // creep up to the sound (it must be in reach), then nothing: no rowing, no steering
                    moveOverride = Vector2.zero;
                    if (holdBoat == null) holdBoat = FindAnyObjectByType<Boat>();
                    if (far && holdBoat != null)
                    {
                        Vector3 to = Flat(HoldSource.transform.position - holdBoat.transform.position);
                        float steer = to.sqrMagnitude > 0.04f ? Mathf.Clamp(Vector3.SignedAngle(holdBoat.transform.forward, to, Vector3.up) / 18f, -1f, 1f) : 0f;
                        moveOverride = new Vector2(steer, holdBoat.state == Boat.State.Rowing ? Mathf.Clamp01(gs.holdRow) : 0f);
                    }
                }
                else if (far) target = HoldSource.transform.position;
                if (HoldListen && HoldSource != null && !HoldSource.collected) wantRmb = Time.frameCount % 30 < 24;
                return;
            }
            switch (G.chapter)
            {
                case Chapter.Title: wantW = Time.frameCount % 60 == 0; break;
                case Chapter.Wasteland: Wasteland(l); break;
                case Chapter.Library: Library(l); break;
                case Chapter.River: River(l); break;
                case Chapter.Gorge: Gorge(l); break;
                case Chapter.NightDesert: NightDesert(l); break;
                case Chapter.OldHall: Hall(l); break;
                case Chapter.OldTower: Tower(l); break;
                case Chapter.Epilogue: wantW = Time.frameCount % 90 == 0; break;
                case Chapter.Explore: ExploreWalk(l); break;
            }
        }

        bool Has(string what)
        {
            if (what == "voice") { var c5 = FindAnyObjectByType<Chapter5Tower>(); return c5 != null && (bool)typeof(Chapter5Tower).GetField("voiceHeard", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(c5); }
            return false;
        }

        SoundSource NextSource(Vector3 l, bool includeOptional = false)
        {
            SoundSource best = null; float bd = float.MaxValue;
            foreach (var s in FindObjectsByType<SoundSource>(FindObjectsSortMode.None))
            {
                if (!s.available || s.collected || (s.optional && !(includeOptional || withOptional)) || s.special == CalSpecial.Summit) continue;
                if (noRiverSounds && s.special == CalSpecial.Join) continue;
                if (s.gameObject.scene.name != SceneFor(G.chapter)) continue;
                float d = Vector3.Distance(s.transform.position, l);
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        static string SceneFor(Chapter c) => c switch
        {
            Chapter.Wasteland => SpaceStreamer.Wasteland,
            Chapter.Library => SpaceStreamer.Library,
            Chapter.River => SpaceStreamer.River,
            Chapter.Gorge => SpaceStreamer.Gorge,
            Chapter.NightDesert => SpaceStreamer.NightDesert,
            _ => SpaceStreamer.HallTower
        };

        void Engage(SoundSource s, Vector3 l)
        {
            float d = s.FlatDistance(l);
            float need = s.moving ? s.startRadius * 0.8f : Mathf.Min(2.2f, s.radius * 0.7f);
            target = s.transform.position; targetName = s.displayName;
            wantJog = s.moving && d > 3f;
            if (d < need) { target = s.moving ? s.transform.position : (Vector3?)null; wantRmb = Time.frameCount % 30 < 24; }
        }


        // chapter 1, the alpine meadow (2026-11-21): the nearest uncollected sound first (the optional ones only with
        // -autopilot-optional), else on down the route, 8 m ahead of him, drifting to its middle, and over the end
        // (the chapter's own end zone takes over there: the walk to the tip and the jump are not driven)
        Chapter1Wasteland c1;
        bool holdDrive;

        void Wasteland(Vector3 l)
        {
            if (c1 == null) c1 = FindAnyObjectByType<Chapter1Wasteland>();
            if (holdDrive) { target = null; phase = "ch1 looking back"; return; }
            if (c1 != null && c1.Jumping) { target = null; phase = "ch1 jump"; return; }
            var s = NextSource(l);
            if (s != null) { Engage(s, l); phase = "ch1 " + s.displayName; return; }
            phase = "ch1 walk";
            var r = AlpineRoute.Main;
            if (r != null && c1 != null)
            {
                float at = c1.LuluS(out float side);
                float ahead = Mathf.Min(at + 8f, r.Length + 2f);
                target = c1.GroundAt(ahead, side * 0.5f);
                targetName = $"route s {ahead:0}";
            }
            if (!G.calibration.allowSessions) target = null;
        }

        // chapter 1's beats, each shot once: the opening, the tutorial, the orange, the fluff ball, the flower road
        // looking back, the tip, the jump, the clouds, and chapter 2's first look after them
        readonly System.Collections.Generic.HashSet<string> ch1Shots = new System.Collections.Generic.HashSet<string>();
        float ch1Since = -1f, tipSince = -1f, ch2Since = -1f;
        string lastBeat = "";

        void Ch1Beat(string name)
        {
            if (ch1Shots.Contains(name)) return;
            ch1Shots.Add(name);
            StartCoroutine(Shot(name));
            Log("shot: " + name);
        }

        void Chapter1Shots(Vector3 l)
        {
            if (G.chapter == Chapter.Library)
            {
                if (ch2Since < 0f) ch2Since = Time.time;
                if (Time.time - ch2Since > 2.5f) Ch1Beat("ch1_landing_ch2");
                // test only: -autopilot-stop ch1 ends the run once chapter 2 has been seen after the clouds
                if (Time.time - ch2Since > 4f && Arg("-autopilot-stop") == "ch1" && !quitting)
                {
                    quitting = true;
                    Log($"fps Wasteland logged above; stopped after chapter 1");
                    log.Flush(); Application.Quit();
                }
                return;
            }
            if (G.chapter != Chapter.Wasteland) return;
            if (c1 == null) c1 = FindAnyObjectByType<Chapter1Wasteland>();
            if (c1 == null) return;
            if (ch1Since < 0f) ch1Since = Time.time;
            if (Time.time - ch1Since > 9f) Ch1Beat("ch1_opening");
            var cal = G.calibration;
            if (cal.Busy && cal.Active != null && cal.Ctx.time > 1.2f)
            {
                if (cal.Active.kind == SoundKind.Hum) Ch1Beat("ch1_tutorial");
                if (cal.Active.kind == SoundKind.Tumbleweed) Ch1Beat("ch1_fluff_held");
                if (cal.Active.kind == SoundKind.Orange) Ch1Beat("ch1_orange_held");
            }
            if (G.swarm.First != null && c1.orangeSource != null && c1.orangeSource.available) Ch1Beat("ch1_orange");
            if (c1.tumbleweed != null && c1.tumbleweed.available && !c1.tumbleweed.collected && c1.tumbleweed.FlatDistance(l) < 7f) Ch1Beat("ch1_fluff");
            float at = c1.LuluS(out _);
            if (at > 140f && !ch1Shots.Contains("ch1_road_back") && !cal.Busy && !human) StartCoroutine(LookBack());
            if (c1.Jumping)
            {
                // the end: walking up to the big flower, taking it, leaving the edge, half way down, the clouds
                string beat = c1.EndBeat;
                if (beat != lastBeat) { lastBeat = beat; tipSince = Time.time; }
                float inBeat = Time.time - tipSince;
                if (beat == "approach" && inBeat > 1.5f) Ch1Beat("ch1_approach");
                if (beat == "grab" && inBeat > 0.45f) Ch1Beat("ch1_grab");
                if (beat == "jump" && inBeat > 3.0f) Ch1Beat("ch1_jump");           // (§11.16) in the air, the flower open
                if (beat == "descend" && inBeat > 0.5f) Ch1Beat("ch1_leave");
                if (beat == "descend" && inBeat > 7f) Ch1Beat("ch1_midair");
                if (c1.Veil != null && c1.Veil.Amount > 0.6f) Ch1Beat("ch1_clouds");
            }
        }

        // the flower road behind him: the camera turned round for a moment (he stands still)
        IEnumerator LookBack()
        {
            ch1Shots.Add("ch1_road_back");
            holdDrive = true;
            float y0 = G.cam.yaw;
            G.cam.yaw = y0 + 180f;
            yield return new WaitForSecondsRealtime(0.9f);
            yield return Shot("ch1_road_back");
            Log("shot: ch1_road_back");
            yield return null;
            G.cam.yaw = y0;
            holdDrive = false;
        }

        static readonly Vector3 Hub = new Vector3(0, 8, 420);

        void Library(Vector3 l)
        {
            var c2 = FindAnyObjectByType<Chapter2Library>();
            if (PostFX.I != null && PostFX.I.memory > 0.5f) { wantLmb = true; phase = "memory"; return; }
            if (G.lulu.mode == MoveMode.Scripted) { wantRmb = true; phase = "reach"; return; }
            // through the door frame first (its posts are at x = ±2.2)
            if (l.z < 407.5f) { target = new Vector3(0, 8f, 409f); targetName = "through the front door"; phase = "ch2 in"; return; }
            var s = NextSource(l);
            Vector3 goal;
            if (s != null) goal = s.transform.position;
            else if (c2 != null && c2.Done) goal = new Vector3(0, 5.5f, 476f);
            else goal = new Vector3(0, 8f, 462.5f);
            // corridors open off the round hall: walk out of one corridor's mouth and into the next one's
            int mine = Corr(l), theirs = Corr(goal);
            if (mine != theirs)
            {
                if (mine != 0 && Vector3.Distance(Flat(l), Flat(Mouth(mine))) > 1.2f && Corr(l) == mine) { target = Mouth(mine); targetName = "out of corridor"; phase = "ch2 corridor out"; return; }
                if (theirs != 0 && Vector3.Distance(Flat(l), Flat(Mouth(theirs))) > 1.2f && Vector3.Distance(Flat(l), Flat(goal)) > Vector3.Distance(Flat(Mouth(theirs)), Flat(goal))) { target = Mouth(theirs); targetName = "into corridor"; phase = "ch2 corridor in"; return; }
            }
            if (s != null) { Engage(s, l); phase = "ch2 " + s.displayName; return; }
            target = goal; targetName = "back door"; phase = "ch2 out";
        }

        // 0 hall, 1 left corridor, 2 right, 3 ahead (and on through the back door)
        static int Corr(Vector3 p) => p.x < -15.5f ? 1 : p.x > 15.5f ? 2 : p.z > 435.5f ? 3 : 0;
        static Vector3 Mouth(int c) => c == 1 ? new Vector3(-13.5f, 8, 420) : c == 2 ? new Vector3(13.5f, 8, 420) : c == 3 ? new Vector3(0, 8, 433.5f) : Hub;

        void River(Vector3 l)
        {
            var c3 = FindAnyObjectByType<Chapter3River>();
            // (§11.13, -river-fall) the fall into the water drives itself; while swimming the chapter steers (AutoSwim)
            if (c3 != null && c3.FallActive) { target = null; phase = "fall " + c3.FallBeat; var sw = c3.AutoSwim(); if (sw.HasValue) moveOverride = sw; if (c3.FallWantsLmb) wantLmb = true; return; }
            if (G.lulu.mode != MoveMode.Boat) { target = new Vector3(0, 5.5f, 476f); targetName = "boat"; phase = "to boat"; return; }
            var boat = c3.boat;
            phase = "boat " + boat.state;
            if (PostFX.I != null && PostFX.I.memory > 0.5f) { wantRmb = true; return; }
            var s = NextSource(l);
            // steer at the next sound if it is close ahead, otherwise down the middle of the stream (it winds)
            Vector3 bp = boat.transform.position;
            Vector3 aim = RiverCourse.Center(bp.z + 7f);
            if (s != null && s.transform.position.z > bp.z - 1f && s.transform.position.z < bp.z + 22f)
                aim = Vector3.Lerp(RiverCourse.Center(s.transform.position.z), s.transform.position, 0.75f);
            Vector3 to = Flat(AroundRocks(boat, bp, aim) - bp);
            float steer = to.sqrMagnitude > 0.04f ? Mathf.Clamp(Vector3.SignedAngle(boat.transform.forward, to, Vector3.up) / 18f, -1f, 1f) : 0f;
            moveOverride = new Vector2(steer, boat.state == Boat.State.Rowing ? 1f : 0f);
            if (s != null && s.FlatDistance(l) < 3f) wantRmb = Time.frameCount % 30 < 24;
        }

        Vector2? moveOverride;

        /// <summary>(2026-11-25) The boat's rocks (Boat.obstacles) between it and `aim`: aim past the nearest one on its far side
        /// from the line (the side still in the water), else `aim` as it is. (BoatContact slides it round anyway; this keeps the
        /// route from knocking on every rock in the shallows.)</summary>
        static Vector3 AroundRocks(Boat boat, Vector3 bp, Vector3 aim)
        {
            var obs = boat.obstacles;
            if (obs == null || obs.Count == 0) return aim;
            Vector3 d = Flat(aim - bp);
            float len = d.magnitude;
            if (len < 0.1f) return aim;
            d /= len;
            Vector3 r = new Vector3(d.z, 0f, -d.x);
            float clear = Tuning.I.boatHullRadius + 0.6f;
            int hit = -1; float bestT = float.MaxValue, hitLat = 0f;
            for (int i = 0; i < obs.Count; i++)
            {
                if (obs[i].soft) continue;      // (stems are brushed past)
                Vector3 rel = Flat(obs[i].At(bp.y) - bp);
                float t = Vector3.Dot(rel, d);
                if (t < -0.5f || t > len + obs[i].r) continue;
                float lat = Vector3.Dot(rel, r);
                if (Mathf.Abs(lat) > obs[i].r + clear) continue;
                if (t < bestT) { bestT = t; hit = i; hitLat = lat; }
            }
            if (hit < 0) return aim;
            var o = obs[hit];
            var L = boat.Lane;
            float side = hitLat > 0f ? -1f : 1f;      // the rock right of the line: pass on its left
            Vector3 pass = o.At(aim.y) + r * side * (o.r + clear + 0.3f);
            float ps = L.Along(pass), pa = L.Across(pass);
            if (Mathf.Abs(pa) > L.SideWidth(ps, pa < 0f ? -1 : 1) - BoatContact.BankMargin)
                pass = o.At(aim.y) - r * side * (o.r + clear + 0.3f);
            return pass;
        }

        /// <summary>(2026-11-30) Only with -autopilot-optional: an uncollected Sound Garden sound of this chapter within
        /// gardenReach metres (they stand 2–3 m beside the way on foot), the nearest. Without the flag: never (as before).</summary>
        bool GardenOnTheWay(Vector3 l, out SoundSource s)
        {
            s = null;
            if (!withOptional) return false;
            var n = NextSource(l, true);
            if (n == null || string.IsNullOrEmpty(n.gardenId) || n.FlatDistance(l) > gardenReach) return false;
            if (SoundGarden.I != null && SoundGarden.I.Collected(RhythmBook.Get(n.gardenId))) return false;
            s = n;
            return true;
        }
        const float gardenReach = 14f;

        /// <summary>A Sound Garden sound not yet collected within 12 m (the -grooveshots-hold rule: only those wait for their hold).</summary>
        bool IsGardenNear(Vector3 l)
        {
            foreach (var s in CalibrationManager.Sources)
            {
                if (s == null || s.collected) continue;
                var e = RhythmBook.For(s);
                if (e == null || (SoundGarden.I != null && SoundGarden.I.Collected(e))) continue;
                if (s.FlatDistance(l) < 12f) return true;
            }
            return false;
        }

        // (2026-11-25) chapter 4, the gorge: in the boat, down the middle of the lane (Boat.Lane) with W held until it runs
        // aground; on foot, along the chapter's way on foot to the gorge mouth; the beats in between drive themselves
        void Gorge(Vector3 l)
        {
            var c4 = FindAnyObjectByType<Chapter4Gorge>();
            if (c4 == null) { phase = "gorge (no script)"; return; }
            if (G.lulu.mode == MoveMode.Boat && c4.boat != null)
            {
                var boat = c4.boat;
                var lane = boat.Lane;
                phase = "gorge boat " + boat.state + " (" + c4.Beat + ")";
                Vector3 bp = boat.transform.position;
                Vector3 to = Flat(AroundRocks(boat, bp, lane.Center(lane.Along(bp) + 7f)) - bp);
                float steer = to.sqrMagnitude > 0.04f ? Mathf.Clamp(Vector3.SignedAngle(boat.transform.forward, to, Vector3.up) / 18f, -1f, 1f) : 0f;
                moveOverride = new Vector2(steer, boat.state == Boat.State.Rowing ? 1f : 0f);
                return;
            }
            if (G.lulu.mode == MoveMode.Walk && c4.Walking)
            {
                // (2026-11-30, -autopilot-optional) the Sound Garden's sounds beside the way are collected on the way
                if (GardenOnTheWay(l, out var gs)) { Engage(gs, l); phase = "gorge garden " + gs.gardenId; return; }
                target = c4.WalkAhead(l, 6f); targetName = $"gorge walk {c4.WalkProgress(l):0}/{c4.WalkLength:0} m";
                phase = "gorge walk";
                return;
            }
            phase = "gorge " + c4.Beat;
        }

        // (2026-11-25) chapter 5, the night desert: on foot along the chapter's walk to the water's edge; the crest's held view
        // and the end drive themselves. Logs the height every 5 s of real time (the ridge's 36 deg slip face).
        float nextNdLog;
        void NightDesert(Vector3 l)
        {
            var c5 = Chapter5NightDesert.Current;
            if (c5 == null) { phase = "night desert (no script)"; return; }
            if (G.lulu.mode == MoveMode.Walk && c5.Walking && GardenOnTheWay(l, out var gs)) { Engage(gs, l); phase = "night desert garden " + gs.gardenId; }
            else if (G.lulu.mode == MoveMode.Walk && c5.Walking)
            {
                target = c5.WalkAhead(l, 6f); targetName = $"night desert walk {c5.WalkProgress(l):0}/{c5.WalkLength:0} m";
                phase = "night desert walk";
            }
            else phase = "night desert " + c5.Beat;
            if (Time.unscaledTime > nextNdLog)
            {
                nextNdLog = Time.unscaledTime + 5f;
                var nd = NightDesertDirector.Current;
                var cc = G.lulu.GetComponent<CharacterController>();
                Log($"night desert: walk {c5.WalkProgress(l):0} m, desert s {(nd != null ? nd.CurrentS : 0f):0}, at {l}, grounded {(cc != null && cc.isGrounded)}");
            }
        }

        /// <summary>A chapter has reached the end of what is built (2026-11-25: the gorge mouth, chapter 5 not built yet):
        /// log the run as complete and quit, as the return to the title does.</summary>
        public void RouteComplete(string where)
        {
            if (quitting) return;
            Log($"minutes {ChapterTimer.Current} so far: {ChapterTimer.CurrentMinutes:F2}");
            Log($"route complete ({where})");
            Completed?.Invoke(where);
            StartCoroutine(QuitSoon());
        }

        // explore: end to end on foot, to prove the world is one continuous walk
        // (2026-11-25: to the river's end; the hall, the tower and their stair are out of the flow)
        static readonly Vector3[] walkRoute =
        {
            new Vector3(0, 0, 200), new Vector3(0, 8, 403), new Vector3(0, 8, 433), new Vector3(0, 8, 462), new Vector3(0, 6, 472),
            new Vector3(30, 6, 480), new Vector3(30, 6, RiverCourse.EndZ - 8f)
        };
        int walkIndex;

        void ExploreWalk(Vector3 l)
        {
            // after the ground route, up the spiral stair on foot (if there is one: not since 2026-11-25)
            int stairStep = (walkIndex - walkRoute.Length) * 2;
            var stair = FindAnyObjectByType<StairClimb>();
            if (stairStep > 100 || (stairStep >= 0 && stair == null))
            {
                Log($"explore walk complete at {l}");
                Application.Quit();
                return;
            }
            Vector3 w = walkIndex < walkRoute.Length ? walkRoute[walkIndex] : stair.StepPos(stairStep);
            target = w; targetName = "route " + walkIndex;
            phase = "explore leg " + walkIndex;
            float reach = walkIndex < walkRoute.Length ? 2f : 0.8f;
            if (Vector3.Distance(Flat(l), Flat(w)) < reach) { Log($"reached {w} y={l.y:F1}"); walkIndex++; }
        }

        void Hall(Vector3 l)
        {
            var c4 = FindAnyObjectByType<Chapter4Hall>();
            if (G.lulu.mode != MoveMode.Walk) return;
            bool fled = G.swarm.WhiteColumnCount == 0 && G.music.slipped;
            target = fled ? c4.stair.StepPos(1) + Vector3.up * 0.3f : new Vector3(0, -10f, 1826f);
            targetName = fled ? "stair" : "hall";
            phase = "ch4 " + targetName;
            if (!fled && Vector3.Distance(Flat(l), Flat(target.Value)) < 3f) target = null;
        }

        void Tower(Vector3 l)
        {
            var c5 = FindAnyObjectByType<Chapter5Tower>();
            if (G.lulu.mode == MoveMode.Climb)
            {
                wPulse += Time.unscaledDeltaTime;
                if (wPulse > 0.25f) { wPulse = 0f; wantW = true; }
                if (c5.stair.stalled) { phase = "stalled"; wantW = false; }
                // in the dark: left, then right; then reach for her
                if (PostFX.I.black > 0.9f) { wantLmb = Time.frameCount % 120 < 3; wantRmb = Time.frameCount % 120 > 60 && Time.frameCount % 120 < 63; phase = "dark"; }
                else if (PostFX.I.memory > 0.5f) { holdW = true; phase = "her"; }
                return;
            }
            if (G.lulu.mode == MoveMode.Walk && c5.summitSource.available)
            {
                Engage(c5.summitSource, l);
                phase = "summit";
            }
        }

        bool holdW;

        // ------------------------------------------------------------ input

        void Drive()
        {
            var l = G.lulu.transform;
            var cam = G.cam;
            Vector2 move = Vector2.zero;
            if (moveOverride.HasValue) { move = moveOverride.Value; moveOverride = null; }
            else if (target.HasValue)
            {
                Vector3 d = Flat(target.Value - l.position);
                if (d.magnitude > 0.6f)
                {
                    cam.yaw = Mathf.LerpAngle(cam.yaw, Quaternion.LookRotation(d).eulerAngles.y, Time.unscaledDeltaTime * 6f);
                    // movement is relative to the real camera (which may be in a close-up), as for a player
                    float camYaw = cam.transform.eulerAngles.y;
                    float ang = Mathf.DeltaAngle(camYaw, Quaternion.LookRotation(d).eulerAngles.y) * Mathf.Deg2Rad;
                    move = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                }
                // stuck detection
                // stuck = moved less than 0.5 m in the last 3 real seconds while trying to go somewhere
                checkT += Time.unscaledDeltaTime;
                if (checkT > 3f)
                {
                    bool barely = Vector3.Distance(l.position, lastPos) < 0.5f && d.magnitude > 1.5f && G.lulu.mode == MoveMode.Walk && !G.calibration.Busy;
                    stuckT = barely ? stuckT + checkT : 0f;
                    checkT = 0f; lastPos = l.position;
                }
                if (stuckT > 12f)
                {
                    Log($"STUCK going to {targetName} at {l.position} ({phase}); nudging");
                    G.lulu.Teleport(l.position + d.normalized * 2f + Vector3.up * 0.5f, l.eulerAngles.y);
                    stuckT = 0f;
                }
            }
            if (holdW) { move.y = 1f; holdW = false; }
            if (wantW) LuluInput.AnyKeyDown = true;          // the title and the end wait for any key, even while blocked
            if (human)
            {
                if (!G.calibration.Busy) { humanCmd = Vector2.zero; humanMouse = Vector2.zero; }
                SendDevices(!G.calibration.Busy && !CleanView.On && BookTest());
                if (Game.Paused || LuluInput.Blocked) return;
                LuluInput.Move = move;
                LuluInput.Jog = wantJog;
                LuluInput.ForwardHeld = LuluInput.ForwardHeld || move.y > 0.5f;
                if (wantW) LuluInput.ForwardDown = true;
                return;
            }
            // the real mouse on this machine must not steer anything during a run
            LuluInput.Look = Vector2.zero; LuluInput.RawMouseDelta = Vector2.zero;
            if (cam.FocusWeight <= 0f && cam.OverrideWeight <= 0f) cam.pitch = Mathf.Lerp(cam.pitch, cam.profile.pitch, Time.unscaledDeltaTime * 2f);
            if (Game.Paused || LuluInput.Blocked) return;
            LuluInput.Move = move;
            LuluInput.Jog = wantJog;
            bool prevR = rHeld;
            rHeld = wantRmb;
            LuluInput.RmbHeld = rHeld;
            LuluInput.RmbDown = rHeld && !prevR;
            LuluInput.RmbUp = !rHeld && prevR;
            bool prevL = lHeld;
            lHeld = wantLmb;
            LuluInput.LmbHeld = lHeld;
            LuluInput.LmbDown = lHeld && !prevL;
            LuluInput.LmbUp = !lHeld && prevL;
            if (wantW) { LuluInput.ForwardDown = true; }
            LuluInput.ForwardHeld = LuluInput.ForwardHeld || move.y > 0.5f;
            LuluInput.AnyKeyDown = LuluInput.AnyKeyDown || wantW || LuluInput.LmbDown || LuluInput.RmbDown;
        }

        bool rHeld, lHeld;

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        void OnDestroy() { log?.Dispose(); }

        void LateUpdate()
        {
            if (G != null && G.chapter == Chapter.Epilogue && !quitting && Time.realtimeSinceStartup - started > 10f && UnityEngine.SceneManagement.SceneManager.sceneCount == 1 && FindAnyObjectByType<Chapter1Wasteland>() == null)
            { }
        }

        bool quitting;

        void OnApplicationQuit()
        {
            Log("quit");
            float total = 0f;
            foreach (var kv in ChapterTimer.Minutes) { Log($"minutes {kv.Key}: {kv.Value:F2}"); total += kv.Value; }
            Log($"minutes total: {total:F2} (game time; the narrative's target is 38)");
        }

        /// <summary>The epilogue ends by loading the title; autopilot stops there.</summary>
        void OnEnable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded += Loaded; }
        void OnDisable() { UnityEngine.SceneManagement.SceneManager.sceneLoaded -= Loaded; }
        int bootLoads;
        void Loaded(UnityEngine.SceneManagement.Scene s, UnityEngine.SceneManagement.LoadSceneMode m)
        {
            if (s.name != "00_Boot") return;
            // the first load of Boot happened before this object existed, so any load seen here is the return to the title
            bootLoads++;
            if (bootLoads >= 1 && !quitting) { Log("back at title: route complete"); Completed?.Invoke("back at title"); StartCoroutine(QuitSoon()); }
        }
        IEnumerator QuitSoon()
        {
            quitting = true;
            yield return new WaitForSecondsRealtime(3f);
            while (HoldQuit) yield return null;        // (FilmShots: a shot still running; it has its own timeout)
            Application.Quit();
        }
    }
}
