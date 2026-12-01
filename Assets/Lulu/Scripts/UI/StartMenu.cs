using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lulu
{
    /// <summary>
    /// (Roma 2026-12-01: "a page at the start with Start Game, Settings, Quit") The start page: the meadow at dawn comes up
    /// out of the black, the world moving (wind in the grass, Lulu standing far off, GameFlow.TitlePose), and three small
    /// glass bars low on the left, drawn as the pause menu's (GameUI.StartButton). No veil over the screen, no title
    /// (ShowTitle). Start Game: the bars fade, the picture goes to black and chapter 1's opening runs as before
    /// (Chapter1Wasteland.Begin). Settings: the existing settings panel; its Back / Esc come back here. Quit: quits.
    /// Keys: Up/Down or W/S choose, Enter or Space press; Esc does nothing here.
    ///
    /// Shown only for a plain start (GameFlow: start == Title and Wanted). Test switches: -no-start-menu skips it,
    /// -start-menu forces it; -autopilot from the start shoots it and presses Start Game (Autopilot.StartMenuStep);
    /// -start-menu-shot "abs dir" saves start_menu.png, start_menu_hover.png, start_menu_settings.png and quits.
    /// </summary>
    public class StartMenu : MonoBehaviour
    {
        /// <summary>The numbers to tune by eye. Sizes are px at 1080 lines (scaled with the screen's height).</summary>
        public static class Look
        {
            public static float x = 0.075f;         // the column's left edge, part of the screen's width (Lulu stands right of the middle)
            public static float y = 0.70f;          // the first bar's top, part of the screen's height (low: the sky and the peaks stay clear)
            public static float w = 250f;           // a bar's width
            public static float h = 50f;            // a bar's height (the pause menu's is 60)
            public static float gap = 12f;          // between the bars
            public static float font = 22f;         // the word (the pause menu's is 25)
            public static float shade = 0.12f;      // a dark tint under the glass, so the white word holds on a bright sky
            public static float worldIn = 2.0f;     // s, the meadow up out of the black
            public static float delay = 0.8f;       // s after that, before the bars come
            public static float fadeIn = 1.2f;      // s, the bars in
            public static float fadeOut = 0.5f;     // s, the bars out after Start Game
            public static float toBlack = 1.0f;     // s, then the picture to black (chapter 1's opening starts in the black)
            public static float wind = 0.25f;       // Wind.Strength while the page is up (the story's first wind comes later: back to what it was on Start)
            public static float windVolume = 0.5f;  // the wind loop's volume (as the old title screen's)
        }

        /// <summary>(Roma to decide, 2026-12-01) True: "LULU" in the sky over the start page (GameUI.ShowTitle). Off: Roma
        /// 2026-11-26 has the title only at the end.</summary>
        public static bool ShowTitle = false;

        /// <summary>The page is up (the cursor is free: GameUI).</summary>
        public static bool Showing { get; private set; }
        public static StartMenu Current { get; private set; }

        static readonly string[] labels = { "Start Game", "Settings", "Quit" };

        float alpha, target;            // the bars' fade
        int sel = -1;                   // the lit bar (-1: none)
        bool lockSel;                   // (-start-menu-shot) the mouse does not move the light
        bool hidden;                    // under the settings panel
        bool leaving;
        bool started;
        Vector2 lastMouse = new Vector2(-1f, -1f);
        string shotDir;

        /// <summary>The bars are up and take input (not under the settings panel, not leaving).</summary>
        public bool Interactive => target > 0.5f && alpha > 0.5f && !hidden && !leaving && !(GameUI.I != null && GameUI.I.Open);

        /// <summary>Whether this start gets the page: not with any switch that goes straight into the game or a test.</summary>
        public static bool Wanted
        {
            get
            {
                var a = System.Environment.GetCommandLineArgs();
                if (Has(a, "-no-start-menu") || Has(a, "-clean")) return false;      // (-clean: as -no-start-menu)
                if (Has(a, "-start-menu") || Arg("-start-menu-shot") != null) return true;
                bool autopilot = Arg("-autopilot") != null;
                foreach (var s in a)
                {
                    if (System.Array.IndexOf(SkipExact, s) >= 0) return false;
                    foreach (var p in SkipPrefix) if (s.StartsWith(p, System.StringComparison.Ordinal)) return false;
                    if (!autopilot && s == "-autoshot") return false;       // (-autoshot alone shoots the opening; with -autopilot the page is shot and pressed)
                }
                return true;
            }
        }

        static readonly string[] SkipExact = { "-chapter", "-explore", "-audition", "-gorgeshot", "-ndshot", "-camshots", "-lightshots", "-grooveshots", "-boatshots", "-artshot", "-alpine", "-alpineshots", "-alpinewalk", "-alpinefly" };
        static readonly string[] SkipPrefix = { "-ch1-", "-gorgeshot", "-ndshot", "-grooveshots", "-boatshots", "-artshot", "-camshots", "-lightshots", "-alpine" };

        static bool Has(string[] a, string name) => System.Array.IndexOf(a, name) >= 0;

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        /// <summary>GameFlow: the page, from the black (the meadow loaded, chapter 1 set up) until Start Game; returns in
        /// the black, the camera back to its own, so chapter 1's Begin follows without a jump.</summary>
        public IEnumerator Run()
        {
            var G = Game.I;
            Current = this; Showing = true;
            shotDir = Arg("-start-menu-shot");
            Debug.Log("[Lulu] start menu: up" + (shotDir != null ? " (-start-menu-shot)" : ""));
            LuluInput.Blocked = true;
            G.soundBookAllowed = false;
            var l = G.lulu.transform;
            G.cam.SetOverride(() => GameFlow.TitlePose(l.position), 0f);
            float keepWind = Wind.Strength;
            Wind.Strength = Look.wind;
            var wind = LuluAudio.Loop(Synth.WindLoop(false), null, Look.windVolume, Bus.World, false);
            PostFX.I.FadeFromBlack(Look.worldIn);
            yield return new WaitForSecondsRealtime(Look.worldIn + Look.delay);
            target = 1f;
            if (ShowTitle && GameUI.I != null) GameUI.I.ShowTitle("LULU", Look.fadeIn, -1f, 0f);
            if (shotDir != null) StartCoroutine(Shots(shotDir));

            while (!started) yield return null;

            // Start Game: the bars go, then the picture goes to black, then chapter 1 begins in the black
            Debug.Log("[Lulu] start menu: Start Game");
            leaving = true; target = 0f;
            if (ShowTitle && GameUI.I != null) GameUI.I.ShowTitle("LULU", 0.001f, 0f, Look.fadeOut);
            yield return new WaitForSecondsRealtime(Look.fadeOut);
            Showing = false;                                    // the cursor goes back to the game's (locked)
            PostFX.I.FadeToBlack(Look.toBlack);
            for (float t = 0f; t < Look.toBlack; t += Time.unscaledDeltaTime)
            {
                if (wind != null) LuluAudio.SetVolume(wind, Look.windVolume * (1f - t / Look.toBlack));
                yield return null;
            }
            yield return new WaitForSecondsRealtime(0.15f);
            if (wind != null) Destroy(wind.gameObject);
            if (ShowTitle && GameUI.I != null) GameUI.I.HideTitle();
            Wind.Strength = keepWind;                           // (0: no wind yet, the story's first wind comes later)
            G.cam.ClearOverride(0f);
            Current = null;
        }

        /// <summary>Press a bar: 0 Start Game, 1 Settings, 2 Quit. (Autopilot presses 0.)</summary>
        public void Choose(int i)
        {
            if (leaving || started) return;
            sel = i;
            if (i == 0) started = true;
            else if (i == 1) StartCoroutine(OpenSettings());
            else if (i == 2)
            {
                Debug.Log("[Lulu] start menu: Quit");
                leaving = true;
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        IEnumerator OpenSettings()
        {
            // the bars go first: the frosted copy the settings panel holds behind it is the frame before it opens, and it
            // should be the meadow, not the meadow with the bars in it
            hidden = true;
            for (int f = 0; f < 3; f++) { KeyCapsBlur.Want(); yield return null; }
            if (GameUI.I == null) { hidden = false; yield break; }
            GameUI.I.OpenSettingsFromStart(() => { hidden = false; lastMouse = new Vector2(-1f, -1f); });
        }

        void Update()
        {
            float dt = Time.unscaledDeltaTime;
            alpha = Mathf.MoveTowards(alpha, target, dt / Mathf.Max(0.01f, target > alpha ? Look.fadeIn : Look.fadeOut));
            if (hidden) KeyCapsBlur.Want();                     // (keep the copy going while the bars are away)
            if (!Interactive) return;
            var kb = Keyboard.current;
            if (kb == null) return;
            bool up = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
            bool down = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
            bool ok = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
            if (up) sel = sel < 0 ? 0 : (sel + labels.Length - 1) % labels.Length;
            else if (down) sel = sel < 0 ? 0 : (sel + 1) % labels.Length;
            else if (ok) { if (sel < 0) sel = 0; else Choose(sel); }
        }

        void OnGUI()
        {
            if (hidden || alpha <= 0.001f || GameUI.I == null) return;
            GUI.depth = -1500;                                  // over PostFX's black (-1000), under the menus (-2000)
            float S = UiStyle.Scale;
            float a = alpha * alpha * (3f - 2f * alpha);
            float bw = Look.w * S, bh = Look.h * S, gap = Look.gap * S;
            float x = Screen.width * Look.x, y0 = Screen.height * Look.y;
            // the mouse lights the bar it moves onto (and none when it moves off them); the keys light one too
            Vector2 mp = Event.current.mousePosition;
            if (!lockSel && Interactive && (mp - lastMouse).sqrMagnitude > 0.25f && (Event.current.type == EventType.Repaint || Event.current.type == EventType.MouseMove))
            {
                if (lastMouse.x >= 0f)
                {
                    int over = -1;
                    for (int i = 0; i < labels.Length; i++) if (new Rect(x, y0 + i * (bh + gap), bw, bh).Contains(mp)) over = i;
                    sel = over;
                }
                lastMouse = mp;
            }
            for (int i = 0; i < labels.Length; i++)
            {
                var r = new Rect(x, y0 + i * (bh + gap), bw, bh);
                if (GameUI.I.StartButton(r, labels[i], Look.font * S, i == sel, a, Look.shade) && Interactive && !lockSel) Choose(i);
            }
            GUI.color = Color.white;
        }

        void OnDestroy() { if (Current == this) { Current = null; Showing = false; } }

        /// <summary>-start-menu-shot "abs dir": the page, the first bar lit, the settings panel over it; then quits.</summary>
        IEnumerator Shots(string dir)
        {
            dir = Path.GetFullPath(dir);
            Directory.CreateDirectory(dir);
            yield return new WaitForSecondsRealtime(3f);
            yield return Capture(Path.Combine(dir, "start_menu.png"));
            lockSel = true; sel = 0;                            // the mouse "on" Start Game
            yield return new WaitForSecondsRealtime(0.5f);
            yield return Capture(Path.Combine(dir, "start_menu_hover.png"));
            sel = -1;
            yield return OpenSettings();
            yield return new WaitForSecondsRealtime(1.2f);      // the panel's backdrop and its 0.3 s fade
            yield return Capture(Path.Combine(dir, "start_menu_settings.png"));
            yield return new WaitForSecondsRealtime(1f);        // (the file is written)
            Debug.Log("[Lulu] start menu shot: done, " + dir);
            Application.Quit();
        }

        static IEnumerator Capture(string path)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(path);
            Debug.Log("[Lulu] start menu shot: " + path);
            yield return null;
            yield return null;
        }
    }
}
