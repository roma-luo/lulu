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
        float titleAlpha; string titleText = "LULU";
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
            bool menu = screen == Screen_.Pause || screen == Screen_.Settings || screen == Screen_.Book || freeCursor;
            Cursor.lockState = menu ? CursorLockMode.None : CursorLockMode.Locked;
            Cursor.visible = menu;
        }

        /// <summary>The lab shows the cursor for its panel.</summary>
        public bool freeCursor;

        void OpenScreen(Screen_ s) { screen = s; Game.SetPaused(true); }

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
            Game.SetPaused(false);
            Settings.Save();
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
        public void ShowTitle(string text, float fadeIn, float hold, float fadeOut)
        {
            titleText = text;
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
            if (titleAlpha > 0.001f)
            {
                var st = UiStyle.Title; var c = GUI.color;
                GUI.color = new Color(1, 1, 1, titleAlpha);
                GUI.Label(new Rect(0, Screen.height * 0.12f, Screen.width, 200 * S), titleText, st);
                GUI.color = c;
            }
            if (creditsAlpha > 0.001f && !string.IsNullOrEmpty(creditsText))
            {
                var c = GUI.color; GUI.color = new Color(1, 1, 1, creditsAlpha);
                GUI.Label(new Rect(Screen.width * 0.2f, Screen.height * 0.45f, Screen.width * 0.6f, Screen.height * 0.5f), creditsText, UiStyle.Credits);
                GUI.color = c;
            }
            if (screen == Screen_.None) return;
            GUI.depth = -2000;
            var old = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.6f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), white);
            GUI.color = old;

            if (screen == Screen_.Book) DrawBook(S);
            else if (screen == Screen_.Pause) DrawPause(S);
            else if (screen == Screen_.Settings) DrawSettings(S);
        }

        void DrawBook(float S)
        {
            var p = Pages();
            if (p.Count == 0) { GUI.Label(new Rect(0, Screen.height * 0.45f, Screen.width, 60 * S), "", UiStyle.Page); return; }
            page = Mathf.Clamp(page, 0, p.Count - 1);
            var pg = p[page];
            float w = 520 * S, h = 360 * S;
            var r = new Rect((Screen.width - w) * 0.5f, (Screen.height - h) * 0.5f, w, h);
            var c = GUI.color;
            GUI.color = new Color(0.95f, 0.93f, 0.88f, 0.12f);
            GUI.DrawTexture(r, white);
            GUI.color = c;
            GUI.Label(new Rect(r.x, r.y + 90 * S, w, 60 * S), pg.name, UiStyle.Page);
            GUI.Label(new Rect(r.x, r.y + 170 * S, w, 40 * S), pg.empty ? "" : (pg.orange ? "" : pg.count.ToString()), UiStyle.PageSmall);
            if (pg.empty) GUI.Label(new Rect(r.x, r.y + 170 * S, w, 40 * S), pg.count.ToString(), UiStyle.PageSmall);
            GUI.Label(new Rect(r.x, r.y + h - 60 * S, w, 40 * S), $"{page + 1} / {p.Count}", UiStyle.PageSmall);
            if (GUI.Button(new Rect(r.x - 80 * S, r.y + h * 0.5f - 30 * S, 60 * S, 60 * S), "‹", UiStyle.Button)) { page = (page - 1 + p.Count) % p.Count; PlayPage(); }
            if (GUI.Button(new Rect(r.xMax + 20 * S, r.y + h * 0.5f - 30 * S, 60 * S, 60 * S), "›", UiStyle.Button)) { page = (page + 1) % p.Count; PlayPage(); }
            if (GUI.Button(new Rect(r.x + w * 0.5f - 40 * S, r.y + 230 * S, 80 * S, 44 * S), "♪", UiStyle.Button)) PlayPage();
        }

        void DrawPause(float S)
        {
            float w = 360 * S, h = 64 * S, x = (Screen.width - w) * 0.5f, y = Screen.height * 0.38f;
            if (GUI.Button(new Rect(x, y, w, h), "Continue", UiStyle.Button)) Close();
            if (GUI.Button(new Rect(x, y + h * 1.3f, w, h), "Settings", UiStyle.Button)) screen = Screen_.Settings;
            if (quitAllowed && GUI.Button(new Rect(x, y + h * 2.6f, w, h), "Quit", UiStyle.Button))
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
            float w = 560 * S, x = (Screen.width - w) * 0.5f, y = Screen.height * 0.3f, row = 56 * S;
            Settings.Music = Slider("Music", Settings.Music, 0, 1, x, y, w, S);
            Settings.Sfx = Slider("Effects", Settings.Sfx, 0, 1, x, y + row, w, S);
            Settings.Voice = Slider("Voice", Settings.Voice, 0, 1, x, y + row * 2, w, S);
            Settings.MouseSensitivity = Slider("Mouse", Settings.MouseSensitivity, 0.2f, 3f, x, y + row * 3, w, S);
            Settings.InvertY = GUI.Toggle(new Rect(x, y + row * 4, w, 40 * S), Settings.InvertY, "  Invert Y", UiStyle.Small);
            LuluInput.Sensitivity = Settings.MouseSensitivity; LuluInput.InvertY = Settings.InvertY;
            if (GUI.Button(new Rect(x, y + row * 5.2f, w, 60 * S), "Back", UiStyle.Button)) { Settings.Save(); screen = Screen_.Pause; }
        }

        float Slider(string label, float v, float a, float b, float x, float y, float w, float S)
        {
            GUI.Label(new Rect(x, y, 180 * S, 40 * S), label, UiStyle.Small);
            return GUI.HorizontalSlider(new Rect(x + 190 * S, y + 12 * S, w - 190 * S, 30 * S), v, a, b);
        }
    }
}
