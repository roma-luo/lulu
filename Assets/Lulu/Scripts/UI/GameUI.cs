using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The only screens (0.6, 0.9): the sound book on Tab (pauses; one page per column, the orange page has
    /// no name, absorbed pages keep their name but lose their sound), the pause menu on Esc (continue,
    /// settings, quit), the sky title "LULU" and the credits. Nothing else is ever on screen.
    /// </summary>
    public class GameUI : MonoBehaviour
    {
        public static GameUI I { get; private set; }
        public FireflySwarm swarm;

        enum Screen_ { None, Book, Pause, Settings }
        Screen_ screen;
        int page;
        float prevMoveX;
        Texture2D white;

        // title / credits
        float titleAlpha; string titleText = "LULU"; float titleCentreY = -1f;
        float creditsAlpha; string creditsText;
        public bool quitAllowed = true;

        public bool Open => screen != Screen_.None;

        void Awake() { I = this; white = Texture2D.whiteTexture; }

        void Update()
        {
            if (LuluInput.EscDown)
            {
                if (screen != Screen_.None) Close();
                else if (!LuluInput.Blocked) OpenScreen(Screen_.Pause);
            }
            else if (LuluInput.TabDown)
            {
                if (screen == Screen_.Book) Close();
                else if (screen == Screen_.None && Game.I != null && Game.I.soundBookAllowed && !LuluInput.Blocked) { OpenScreen(Screen_.Book); PlayPage(); }
            }
            if (screen == Screen_.Book)
            {
                float mx = LuluInput.Move.x;
                int n = Pages().Count;
                if (mx > 0.5f && prevMoveX <= 0.5f && n > 0) { page = (page + 1) % n; PlayPage(); }
                if (mx < -0.5f && prevMoveX >= -0.5f && n > 0) { page = (page - 1 + n) % n; PlayPage(); }
                prevMoveX = mx;
            }
            bool menu = screen == Screen_.Pause || screen == Screen_.Settings || screen == Screen_.Book || freeCursor || StartMenu.Showing;
            Cursor.lockState = menu ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = menu;
        }

        /// <summary>The lab shows the cursor for its panel.</summary>
        public bool freeCursor;

        void OpenScreen(Screen_ s)
        {
            screen = s; Game.SetPaused(true);
            // (2026-11-25) the frosted backdrop: the picture as it was just before the menu, kept while the menu is open
            openFrame = Time.frameCount; openedAt = Time.unscaledTime; backdropHeld = false; KeyCapsBlur.Hold = false;
        }

        int openFrame; float openedAt; bool backdropHeld;

        /// <summary>Testing only (the automated run-through's screenshots): 0 closes, 1 book, 2 pause, 3 settings.</summary>
        public void ShowForTest(int which, int bookPage = -1)
        {
            if (which == 0) { if (screen != Screen_.None) Close(); return; }
            OpenScreen(which == 1 ? Screen_.Book : which == 2 ? Screen_.Pause : Screen_.Settings);
            if (bookPage >= 0) page = bookPage;
        }

        /// <summary>The first page whose column the hall has taken (name left, sound gone), or -1.</summary>
        public int FirstEmptyPage()
        {
            var p = Pages();
            for (int i = 0; i < p.Count; i++) if (p[i].empty) return i;
            return -1;
        }

        void Close()
        {
            screen = Screen_.None;
            KeyCapsBlur.Hold = false; backdropHeld = false;
            Game.SetPaused(false);
            Settings.Save();
            // (2026-12-01) opened from the start page: Back / Esc go back to it, not to the pause menu
            var done = settingsDone; settingsDone = null;
            done?.Invoke();
        }

        System.Action settingsDone;

        /// <summary>(2026-12-01) The start page's Settings: the same settings panel; its Back (and Esc) close it and call
        /// <paramref name="done"/> instead of going to the pause menu.</summary>
        public void OpenSettingsFromStart(System.Action done)
        {
            settingsDone = done;
            OpenScreen(Screen_.Settings);
        }

        /// <summary>(2026-12-01) One of the start page's buttons (StartMenu calls this from its own OnGUI): the pause menu's
        /// glass bar, but over the live picture, with no veil over the screen: the picture behind the bar frosted and cut to
        /// it (as the key caps), a faint shade so the white word holds on a bright sky. Lit is exactly <paramref name="lit"/>
        /// (StartMenu decides it from the mouse and the keys). True when clicked.</summary>
        public bool StartButton(Rect r, string text, float size, bool lit, float alpha, float shade)
        {
            float keep = ua; ua = alpha;
            if (Event.current.type == EventType.Repaint && alpha > 0.001f)
            {
                BuildGlass();
                KeyCapsBlur.Want();
                if (KeyCapsBlur.Ready && KeyCaps.Look.blur)
                {
                    var m = KeyCapsBlur.Mat; var bt = KeyCapsBlur.Tex;
                    m.SetTexture("_Blur", bt);
                    m.SetFloat("_Alpha", alpha);
                    m.SetFloat("_Flip", KeyCapsBlur.flip);
                    m.SetFloat("_Gamma", KeyCapsBlur.gamma);
                    m.SetFloat("_Sat", KeyCaps.Look.blurSaturation);
                    m.SetFloat("_Spread", KeyCaps.Look.blurSpread);
                    m.SetVector("_Screen", new Vector4(Screen.width, Screen.height, 0f, 0f));
                    m.SetVector("_Texel", new Vector4(1f / bt.width, 1f / bt.height, 0f, 0f));
                    Graphics.DrawTexture(r, paneTex, 20, 20, 20, 20, m);      // nine-sliced as paneStyle (border 20)
                }
                GUI.color = new Color(0f, 0f, 0.03f, shade * (lit ? 0f : 1f) * alpha);
                paneStyle.Draw(r, GUIContent.none, false, false, false, false);
            }
            Pane(r, lit ? 1f : 0f);
            Text(r, text, size, lit ? Glass.inkLit : Glass.ink);
            bool hit = alpha > 0.5f && GUI.Button(r, GUIContent.none, GUIStyle.none);
            GUI.color = Color.white;
            ua = keep;
            return hit;
        }

        struct Page { public string name; public int count; public SoundKind kind; public bool empty; public bool orange; }

        List<Page> Pages()
        {
            var list = new List<Page>();
            if (swarm == null) return list;
            foreach (var c in swarm.columns)
                list.Add(new Page { name = c.name, count = c.absorbed ? c.collected : c.Count, kind = c.kind, empty = c.absorbed });
            int oranges = 0; foreach (var o in swarm.oranges) if (o.alive) oranges++;
            oranges += swarm.cloudCount;
            if (oranges > 0) list.Add(new Page { name = "—", count = oranges, kind = SoundKind.Orange, orange = true });
            return list;
        }

        void PlayPage()
        {
            var p = Pages();
            if (p.Count == 0) return;
            page = Mathf.Clamp(page, 0, p.Count - 1);
            var pg = p[page];
            if (pg.empty) return; // the name is still there; the sound is gone
            LuluAudio.Play(pg.orange ? Synth.ClarinetTap(Theme.Note(0) + 12) : Synth.Tuned(pg.kind), null, 0.8f, Bus.Sfx);
        }

        Coroutine titleCo;
        public void ShowTitle(string text, float fadeIn, float hold, float fadeOut) => ShowTitle(text, fadeIn, hold, fadeOut, -1f);
        /// <summary>(Eva 2026-12-01) centreY: where on the screen the title's middle is (0 top .. 1 bottom; below 0: the usual
        /// place near the top). The ending's "LULU" is in the middle of the screen.</summary>
        public void ShowTitle(string text, float fadeIn, float hold, float fadeOut, float centreY)
        {
            titleText = text;
            titleCentreY = centreY;
            if (titleCo != null) StopCoroutine(titleCo);
            titleCo = StartCoroutine(Fade(v => titleAlpha = v, fadeIn, hold, fadeOut));
        }
        public void ShowCredits(string text, float fadeIn, float hold, float fadeOut) { creditsText = text; StartCoroutine(Fade(v => creditsAlpha = v, fadeIn, hold, fadeOut)); }

        IEnumerator Fade(System.Action<float> set, float a, float h, float b)
        {
            for (float t = 0; t < a; t += Time.deltaTime) { set(t / a); yield return null; }
            set(1f);
            if (h < 0) yield break; // stays
            yield return new WaitForSeconds(h);
            for (float t = 0; t < b; t += Time.deltaTime) { set(1f - t / b); yield return null; }
            set(0f);
        }

        public void HideTitle() { if (titleCo != null) StopCoroutine(titleCo); titleCo = null; titleAlpha = 0f; }

        void OnGUI()
        {
            float S = UiStyle.Scale;
            bool words = !CleanView.On || CleanView.KeepTitle;      // (-clean: no title, no credits, no menus)
            if (titleAlpha > 0.001f && words)
            {
                var st = UiStyle.Title; var c = GUI.color;
                GUI.color = new Color(1, 1, 1, titleAlpha);
                float ty = titleCentreY >= 0f ? Screen.height * titleCentreY - 100 * S : Screen.height * 0.12f;
                GUI.Label(new Rect(0, ty, Screen.width, 200 * S), titleText, st);
                GUI.color = c;
            }
            if (creditsAlpha > 0.001f && !string.IsNullOrEmpty(creditsText) && words)
            {
                var c = GUI.color; GUI.color = new Color(1, 1, 1, creditsAlpha);
                GUI.Label(new Rect(Screen.width * 0.2f, Screen.height * 0.45f, Screen.width * 0.6f, Screen.height * 0.5f), creditsText, UiStyle.Credits);
                GUI.color = c;
            }
            if (screen == Screen_.None || CleanView.On) return;
            GUI.depth = -2000;
            // (Roma 2026-11-25: glass, as the key caps) the picture behind the menu, frosted: the blurred copy of the frame
            // just before the menu, held while it is open. The menu waits a frame or two for it; without the shader, the
            // old dark veil.
            KeyCapsBlur.Want();
            if (!backdropHeld)
            {
                if (KeyCapsBlur.Ready) { KeyCapsBlur.Hold = true; backdropHeld = true; openedAt = Time.unscaledTime; }
                else if (Time.frameCount - openFrame < 4) return;
            }
            ua = Mathf.Clamp01((Time.unscaledTime - openedAt) / Glass.fadeIn);
            ua = ua * ua * (3f - 2f * ua);
            if (Event.current.type == EventType.Repaint)
            {
                var old = GUI.color;
                var all = new Rect(0, 0, Screen.width, Screen.height);
                bool frost = backdropHeld && KeyCapsBlur.DrawBackdrop(all, ua);
                GUI.color = new Color(0.02f, 0.03f, 0.08f, (frost ? Glass.veil : 0.6f) * ua);
                GUI.DrawTexture(all, white);
                GUI.color = old;
            }

            if (screen == Screen_.Book) DrawBook(S);
            else if (screen == Screen_.Pause) DrawPause(S);
            else if (screen == Screen_.Settings) DrawSettings(S);
            GUI.color = Color.white;
        }

        // ------------------------------------------------------------------ glass (the menus' own look; numbers to tune by eye)

        static class Glass
        {
            public static float fadeIn = 0.3f;              // s
            public static float veil = 0.20f;               // a dark tint over the frosted picture, so white text holds
            public static float fill = 0.13f;               // a glass pane: white, this opaque
            public static float rim = 0.50f;                // its thin bright edge
            public static float lit = 0.93f;                // under the mouse (or switched on): white
            public static Color ink = new Color(1f, 1f, 1f, 0.96f);
            public static Color inkLit = new Color(0.13f, 0.16f, 0.24f, 1f);
            public static Color orange = new Color(1f, 0.62f, 0.22f, 1f);
        }

        float ua = 1f;                                      // the open menu's fade (0..1)
        static Texture2D paneTex, paneRimTex, dotTex, lineTex;
        static GUIStyle paneStyle, paneRimStyle, textStyle, trackStyle, thumbStyle;

        static Texture2D Tex(int n, System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha((x + 0.5f) / n * 2f - 1f, (y + 0.5f) / n * 2f - 1f)) * 255f));
            t.SetPixels32(px); t.Apply(false, true);
            return t;
        }

        static void BuildGlass()
        {
            if (paneTex != null && paneStyle != null) return;
            const int n = 64; const float r = 0.5f;         // corner radius 16 px of the 64
            float Box(float u, float v) { float qx = Mathf.Abs(u) - 1f + r, qy = Mathf.Abs(v) - 1f + r; float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f); return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r; }
            float Edge(float d) => Mathf.Clamp01(0.5f - d * n * 0.5f);
            paneTex = Tex(n, (u, v) => Edge(Box(u, v)));
            paneRimTex = Tex(n, (u, v) => Edge(Box(u, v)) * (1f - Edge(Box(u, v) + 0.05f)));
            dotTex = Tex(n, (u, v) => Edge(Mathf.Sqrt(u * u + v * v) - 0.9f));
            lineTex = Tex(16, (u, v) => Mathf.Abs(v) < 0.14f ? 1f : 0f);
            var b = new RectOffset(20, 20, 20, 20);
            paneStyle = new GUIStyle { border = b }; paneStyle.normal.background = paneTex;
            paneRimStyle = new GUIStyle { border = b }; paneRimStyle.normal.background = paneRimTex;
            textStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, wordWrap = false, clipping = TextClipping.Overflow, padding = new RectOffset(0, 0, 0, 0) };
            textStyle.normal.textColor = Color.white;
            UiStyle.Face(textStyle);
            trackStyle = new GUIStyle(); trackStyle.normal.background = lineTex;
            thumbStyle = new GUIStyle(); thumbStyle.normal.background = dotTex;
        }

        /// <summary>A glass pane: over the frosted picture a faint white, a thin bright rim; lit, it is white.</summary>
        void Pane(Rect r, float lit = 0f)
        {
            if (Event.current.type != EventType.Repaint) return;
            BuildGlass();
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(Glass.fill, Glass.lit, lit) * ua);
            paneStyle.Draw(r, GUIContent.none, false, false, false, false);
            GUI.color = new Color(1f, 1f, 1f, Mathf.Lerp(Glass.rim, 1f, lit) * ua);
            paneRimStyle.Draw(r, GUIContent.none, false, false, false, false);
        }

        void Text(Rect r, string s, float size, Color c, TextAnchor anchor = TextAnchor.MiddleCenter)
        {
            if (Event.current.type != EventType.Repaint) return;
            BuildGlass();
            textStyle.fontSize = Mathf.Max(8, Mathf.RoundToInt(size));
            textStyle.alignment = anchor;
            GUI.color = new Color(c.r, c.g, c.b, c.a * ua);
            GUI.Label(r, s, textStyle);
        }

        void Dot(Vector2 c, float size, Color col)
        {
            if (Event.current.type != EventType.Repaint) return;
            BuildGlass();
            GUI.color = new Color(col.r, col.g, col.b, col.a * ua);
            GUI.DrawTexture(new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), dotTex);
        }

        /// <summary>A glass button: lit white under the mouse (or when on), the text dark on it then.</summary>
        bool GlassButton(Rect r, string text, float size, bool on = false)
        {
            bool lit = on || r.Contains(Event.current.mousePosition);
            Pane(r, lit ? 1f : 0f);
            Text(r, text, size, lit ? Glass.inkLit : Glass.ink);
            return GUI.Button(r, GUIContent.none, GUIStyle.none);
        }

        void DrawBook(float S)
        {
            var p = Pages();
            if (p.Count == 0) return;
            page = Mathf.Clamp(page, 0, p.Count - 1);
            var pg = p[page];
            // one glass page: the sound's name, its fireflies as dots (no numbers: dim where the sound is gone, orange for
            // the page with no name), the pages as small dots under it
            float w = 540 * S, h = 380 * S;
            var r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            Pane(r);
            Text(new Rect(r.x, r.y + 56 * S, w, 64 * S), pg.name, 44 * S, pg.empty ? new Color(1f, 1f, 1f, 0.55f) : Glass.ink);
            int dots = Mathf.Min(pg.count, 36);
            int rows = Mathf.Max(1, Mathf.CeilToInt(dots / 12f)), perRow = Mathf.Max(1, Mathf.CeilToInt(dots / (float)rows));   // even rows: 13 is 7 and 6, not 12 and 1
            float step = 20 * S, d = 9 * S;
            Color dc = pg.orange ? Glass.orange : pg.empty ? new Color(1f, 1f, 1f, 0.16f) : new Color(1f, 1f, 1f, 0.92f);
            for (int i = 0; i < dots; i++)
            {
                int row = i / perRow, inRow = Mathf.Min(perRow, dots - row * perRow), col = i % perRow;
                Dot(new Vector2(r.center.x + (col - (inRow - 1) * 0.5f) * step, r.y + 156 * S + row * step), d, dc);
            }
            for (int i = 0; i < p.Count; i++)
                Dot(new Vector2(r.center.x + (i - (p.Count - 1) * 0.5f) * 16 * S, r.yMax - 34 * S), (i == page ? 8 : 5) * S, new Color(1f, 1f, 1f, i == page ? 0.95f : 0.4f));
            if (GlassButton(new Rect(r.x - 84 * S, r.center.y - 30 * S, 60 * S, 60 * S), "‹", 34 * S)) { page = (page - 1 + p.Count) % p.Count; PlayPage(); }
            if (GlassButton(new Rect(r.xMax + 24 * S, r.center.y - 30 * S, 60 * S, 60 * S), "›", 34 * S)) { page = (page + 1) % p.Count; PlayPage(); }
            if (!pg.empty && GlassButton(new Rect(r.center.x - 44 * S, r.y + 246 * S, 88 * S, 48 * S), "♪", 26 * S)) PlayPage();
        }

        void DrawPause(float S)
        {
            float w = 320 * S, h = 60 * S, gap = 16 * S, x = (Screen.width - w) * 0.5f;
            float y = (Screen.height - (h * 3 + gap * 2)) * 0.5f;
            if (GlassButton(new Rect(x, y, w, h), "Continue", 25 * S)) { Close(); return; }
            if (GlassButton(new Rect(x, y + (h + gap), w, h), "Settings", 25 * S)) screen = Screen_.Settings;
            if (quitAllowed && GlassButton(new Rect(x, y + (h + gap) * 2, w, h), "Quit", 25 * S))
            {
#if UNITY_EDITOR
                UnityEditor.EditorApplication.isPlaying = false;
#else
                Application.Quit();
#endif
            }
        }

        void DrawSettings(float S)
        {
            // one glass pane: four thin sliders, then two glass buttons under it
            float w = 600 * S, row = 58 * S, pad = 40 * S, btnH = 56 * S, gap = 16 * S;
            float paneH = pad * 2 + row * 5, total = paneH + gap + btnH;
            float x = (Screen.width - w) * 0.5f, y = (Screen.height - total) * 0.5f;
            Pane(new Rect(x, y, w, paneH));
            float ix = x + pad, iw = w - pad * 2, iy = y + pad;
            Settings.Music = Slider("Music", Settings.Music, 0, 1, ix, iy, iw, row, S);
            Settings.Sfx = Slider("Effects", Settings.Sfx, 0, 1, ix, iy + row, iw, row, S);
            Settings.Voice = Slider("Voice", Settings.Voice, 0, 1, ix, iy + row * 2, iw, row, S);
            Settings.MouseSensitivity = Slider("Mouse", Settings.MouseSensitivity, 0.2f, 3f, ix, iy + row * 3, iw, row, S);
            Settings.View = Slider("View", Settings.View, 0f, 1f, ix, iy + row * 4, iw, row, S);     // (how wide the camera sees)
            float by = y + paneH + gap, bw = (w - gap) * 0.5f;
            if (GlassButton(new Rect(x, by, bw, btnH), "Invert Y", 22 * S, Settings.InvertY)) Settings.InvertY = !Settings.InvertY;
            LuluInput.Sensitivity = Settings.MouseSensitivity; LuluInput.InvertY = Settings.InvertY;
            if (GlassButton(new Rect(x + bw + gap, by, bw, btnH), "Back", 22 * S))
            {
                Settings.Save();
                if (settingsDone != null) Close();          // (opened from the start page: back to it)
                else screen = Screen_.Pause;
            }
        }

        float Slider(string label, float v, float a, float b, float x, float y, float w, float row, float S)
        {
            BuildGlass();
            Text(new Rect(x, y, 150 * S, row), label, 21 * S, Glass.ink, TextAnchor.MiddleLeft);
            float th = 20 * S;
            trackStyle.fixedHeight = th; thumbStyle.fixedHeight = th; thumbStyle.fixedWidth = th;
            GUI.color = new Color(1f, 1f, 1f, 0.9f * ua);
            return GUI.HorizontalSlider(new Rect(x + 160 * S, y + (row - th) * 0.5f, w - 160 * S, th), v, a, b, trackStyle, thumbStyle);
        }
    }
}
