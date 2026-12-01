using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Roma 2026-11-25, Docs/art/reference/target_ui_keycaps.png) A key to press, drawn as a key: a clear rounded frame
    /// with the one letter in it (or a small mouse with the button to press filled), no words beside it, and it
    /// "presses" by itself every beat, so it reads as "press me". A key to hold stays down longer.
    /// (Roma 2026-11-25, later the same day: not the dark navy cap) The cap is glass, as on iOS: see-through, the picture
    /// showing behind it, a light sheen at its top and a thin bright rim; pressed, it lights up white (and the letter
    /// goes dark on it).
    ///
    /// What to show comes as a short spec, the part before " · " of the old prompt lines, so the callers did not change:
    ///   "R"  "E"  "Tab"        one key
    ///   "WASD"                 the four keys as they lie on the keyboard, pressed one after the other
    ///   "LMB"  "RMB"           the mouse, that button filled
    ///   "Hold RMB"             the same, held
    /// All the numbers are in Look, to be tuned by eye.
    /// </summary>
    public static class KeyCaps
    {
        public static class Look
        {
            public static float size = 50f;                 // one key, px at 1080 lines
            public static float gap = 6f;                   // between the keys of WASD
            public static bool blur = true;                 // the frost: the picture behind the key, blurred
            public static float blurSpread = 1.5f;          // how far the blur reaches (texels of the 1/8 copy)
            public static float blurSaturation = 1.15f;     // the frosted picture's colour, a little richer (as iOS)
            public static float shade = 0.10f;            // a dark tint under the glass, so the white letter holds on bright cloud
            public static float glass = 0.16f;              // the glass itself: white, this opaque
            public static float sheen = 0.22f;              // the lighter top of the glass
            public static float rim = 0.60f;                // the thin bright edge
            public static float lit = 0.94f;                // pressed: the glass is white, this opaque (the highlight)
            public static Color ink = new Color(1f, 1f, 1f, 1f);                    // the letter on the glass
            public static Color inkLit = new Color(0.13f, 0.16f, 0.24f, 1f);        // the letter on the lit key
            public static float inkShadow = 0.35f;          // a soft dark copy under the letter
            public static float letter = 0.52f;             // the letter's height in the key
            public static float period = 1.5f;              // s, one press
            public static float holdPeriod = 2.6f;          // s, one hold
            public static float dip = 0.12f;                // how much smaller it is while down
            public static float stagger = 0.22f;            // WASD: each key this part of the period after the one before
        }

        static Texture2D capTex, sheenTex, rimTex, mouseBody, mouseL, mouseR;
        static GUIStyle letterStyle;
        static int styleFor;

        const int N = 128;

        static float RoundBox(float x, float y, float hx, float hy, float r)
        {
            float qx = Mathf.Abs(x) - hx + r, qy = Mathf.Abs(y) - hy + r;
            float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
            return Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - r;
        }

        static Texture2D Make(System.Func<float, float, float> alpha)
        {
            var t = new Texture2D(N, N, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Trilinear, hideFlags = HideFlags.HideAndDontSave };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    // -1..1, y up
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(alpha(u, v)) * 255f));
                }
            t.SetPixels32(px); t.Apply(true, true);
            return t;
        }

        static float Edge(float d) => Mathf.Clamp01(0.5f - d * N * 0.5f);      // one pixel of soft edge

        static void Build()
        {
            if (capTex != null) return;
            float Cap(float u, float v) => RoundBox(u, v, 0.94f, 0.94f, 0.3f);
            capTex = Make((u, v) => Edge(Cap(u, v)));
            // the sheen: strongest at the top edge, gone by the middle
            sheenTex = Make((u, v) => Edge(Cap(u, v)) * Mathf.SmoothStep(0f, 1f, (v + 0.05f) / 0.95f));
            // the rim: a thin line just inside the edge, a little brighter at the top
            rimTex = Make((u, v) => Edge(Cap(u, v)) * (1f - Edge(Cap(u, v) + 0.055f)) * Mathf.Lerp(0.55f, 1f, v * 0.5f + 0.5f));
            // the mouse: a tall rounded body; its top part is the two buttons, a gap between them and under them
            float Body(float u, float v) => RoundBox(u, v + 0.02f, 0.36f, 0.56f, 0.34f);
            const float split = 0.06f, gapW = 0.035f;
            mouseBody = Make((u, v) => Mathf.Min(Edge(Body(u, v)), Edge(v - (split - gapW))));
            mouseL = Make((u, v) => Mathf.Min(Edge(Body(u, v)), Mathf.Min(Edge(-(v - (split + gapW))), Edge(u + gapW))));
            mouseR = Make((u, v) => Mathf.Min(Edge(Body(u, v)), Mathf.Min(Edge(-(v - (split + gapW))), Edge(-(u - gapW)))));
        }

        static GUIStyle Letter(int px)
        {
            if (letterStyle == null || styleFor != px)
            {
                letterStyle = new GUIStyle(GUI.skin.label) { fontSize = px, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold, clipping = TextClipping.Overflow, wordWrap = false };
                letterStyle.normal.textColor = Color.white;
                letterStyle.padding = new RectOffset(0, 0, 0, 0);
                UiStyle.Face(letterStyle);
                styleFor = px;
            }
            return letterStyle;
        }

        /// <summary>0 up … 1 down, at time t, phase 0..1 later in the period.</summary>
        static float Press(float t, bool hold, float phase)
        {
            float period = hold ? Look.holdPeriod : Look.period;
            float u = Mathf.Repeat(t / period - phase, 1f);
            float downBy = hold ? 0.06f : 0.10f, upFrom = hold ? 0.62f : 0.28f, upBy = hold ? 0.72f : 0.46f;
            return Mathf.SmoothStep(0f, 1f, u / downBy) * (1f - Mathf.SmoothStep(0f, 1f, (u - upFrom) / (upBy - upFrom)));
        }

        static void White(float a) => GUI.color = new Color(1f, 1f, 1f, a);
        static void Tint(Color c, float a) => GUI.color = new Color(c.r, c.g, c.b, c.a * a);

        static void One(Vector2 c, float size, string text, int mouse, float alpha, float press)
        {
            float s = size * (1f - Look.dip * press);
            var r = new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s);
            // the frost: the blurred picture behind the key, cut to the cap (KeyCapsBlur; without it the glass is only see-through)
            if (Look.blur && KeyCapsBlur.Ready)
            {
                var m = KeyCapsBlur.Mat;
                var bt = KeyCapsBlur.Tex;
                m.SetTexture("_Blur", bt);
                m.SetFloat("_Alpha", alpha);
                m.SetFloat("_Flip", KeyCapsBlur.flip);
                m.SetFloat("_Gamma", KeyCapsBlur.gamma);
                m.SetFloat("_Sat", Look.blurSaturation);
                m.SetFloat("_Spread", Look.blurSpread);
                m.SetVector("_Screen", new Vector4(Screen.width, Screen.height, 0f, 0f));
                m.SetVector("_Texel", new Vector4(1f / bt.width, 1f / bt.height, 0f, 0f));
                Graphics.DrawTexture(r, capTex, m);
            }
            // the glass: a faint shade, the glass, its sheen, its rim; pressed, it fills with white
            GUI.color = new Color(0f, 0f, 0.03f, Look.shade * (1f - press) * alpha);
            GUI.DrawTexture(r, capTex);
            White(Mathf.Lerp(Look.glass, Look.lit, press) * alpha);
            GUI.DrawTexture(r, capTex);
            White(Look.sheen * (1f - press) * alpha);
            GUI.DrawTexture(r, sheenTex);
            White(Mathf.Lerp(Look.rim, 1f, press) * alpha);
            GUI.DrawTexture(r, rimTex);

            Color ink = Color.Lerp(Look.ink, Look.inkLit, press);
            float px1 = Mathf.Max(1f, s * 0.03f);
            var rs = new Rect(r.x, r.y + px1, r.width, r.height);
            float shadow = Look.inkShadow * (1f - press) * alpha;
            if (mouse != 0)
            {
                GUI.color = new Color(0f, 0f, 0f, shadow); GUI.DrawTexture(rs, mouseBody); GUI.DrawTexture(rs, mouse < 0 ? mouseL : mouseR);
                // the body and the other button faint, the button to press solid
                Tint(ink, alpha * 0.55f); GUI.DrawTexture(r, mouseBody);
                Tint(ink, alpha * (mouse < 0 ? 1f : 0.35f)); GUI.DrawTexture(r, mouseL);
                Tint(ink, alpha * (mouse > 0 ? 1f : 0.35f)); GUI.DrawTexture(r, mouseR);
            }
            else
            {
                float k = text.Length <= 1 ? 1f : text.Length == 2 ? 0.8f : 0.58f;
                var st = Letter(Mathf.Max(8, Mathf.RoundToInt(s * Look.letter * k)));
                GUI.color = new Color(0f, 0f, 0f, shadow); GUI.Label(rs, text, st);
                Tint(ink, alpha); GUI.Label(r, text, st);
            }
        }

        /// <summary>The spec without the words: "LMB · Pick the Flower" → "LMB".</summary>
        public static string Keys(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            int i = label.IndexOf('·');
            return (i >= 0 ? label.Substring(0, i) : label).Trim();
        }

        /// <summary>(2026-11-30, the collecting tutorial) One mouse cap, "LMB" or "RMB", pressed as much as the caller says
        /// (0 up … 1 down and lit), so it can move with a rhythm. Call from OnGUI.</summary>
        public static void DrawMouse(Vector2 centre, bool left, float alpha, float press)
        {
            if (CleanView.On || alpha <= 0.001f || Event.current.type != EventType.Repaint) return;     // (-clean: no keys)
            Build();
            if (Look.blur) KeyCapsBlur.Want();
            float S = Screen.height / 1080f, size = Look.size * S;
            var keep = GUI.color;
            One(centre, size * 1.12f, "", left ? -1 : 1, alpha, Mathf.Clamp01(press));
            GUI.color = keep;
        }

        /// <summary>Draws the key(s) centred on a screen point (GUI pixels, y down). Call from OnGUI.</summary>
        public static void Draw(Vector2 centre, string spec, float alpha)
        {
            if (CleanView.On || alpha <= 0.001f || string.IsNullOrEmpty(spec) || Event.current.type != EventType.Repaint) return;     // (-clean: no keys)
            Build();
            if (Look.blur) KeyCapsBlur.Want();
            float S = Screen.height / 1080f, size = Look.size * S, gap = Look.gap * S;
            float t = Time.unscaledTime;
            var keep = GUI.color;
            bool hold = spec.StartsWith("Hold ", System.StringComparison.OrdinalIgnoreCase);
            if (hold) spec = spec.Substring(5).Trim();
            string up = spec.ToUpperInvariant();
            if (up == "LMB" || up == "RMB") One(centre, size * 1.12f, "", up == "LMB" ? -1 : 1, alpha, Press(t, hold, 0f));
            else if (up == "WASD")
            {
                float step = size + gap;
                Vector2 mid = centre + new Vector2(0f, step * 0.5f);
                One(centre + new Vector2(0f, -step * 0.5f), size, "W", 0, alpha, Press(t, false, 0f));
                One(mid + new Vector2(-step, 0f), size, "A", 0, alpha, Press(t, false, Look.stagger));
                One(mid, size, "S", 0, alpha, Press(t, false, Look.stagger * 2f));
                One(mid + new Vector2(step, 0f), size, "D", 0, alpha, Press(t, false, Look.stagger * 3f));
            }
            else One(centre, size, up.Length <= 1 ? up : spec, 0, alpha, Press(t, hold, 0f));
            GUI.color = keep;
        }
    }

    /// <summary>
    /// The small blurred copy of the screen behind the key caps. Only while a key is on screen: at the end of each such
    /// frame the screen is copied and halved three times (1/8 size; the shader Lulu/UIGlass spreads it further). The copy is
    /// of the frame before, keys included, so a lit key glows a little into its neighbours' glass.
    /// Test only: -glass-flip 0|1 (the copy's y), -glass-gamma g.
    /// </summary>
    public class KeyCapsBlur : MonoBehaviour
    {
        static KeyCapsBlur inst;
        static bool tried, ready;
        static int wanted = -100;
        public static Material Mat { get; private set; }
        public static RenderTexture Tex { get; private set; }
        // (checked on frames 2026-11-25: the copy is the right way up; drawn as it is it came out too dark, the GUI's target
        // does not re-encode, so the shader does)
        public static float flip = 0f, gamma = 0.4545f;
        public static bool Ready => inst != null && ready && Tex != null && Mat != null;

        RenderTexture full, half, quarter, eighth, sixteenth;

        /// <summary>The 1/16 copy: a wider blur, for a whole screen behind a menu (GameUI).</summary>
        public static RenderTexture TexWide { get; private set; }

        /// <summary>While set (and there is a copy), the copy is kept as it is: a menu is open over it, and a new copy would
        /// have the menu in it, blurred again every frame.</summary>
        public static bool Hold;

        /// <summary>The blurred screen over a rect (the whole screen behind a menu). False if there is none to draw.</summary>
        public static bool DrawBackdrop(Rect r, float alpha, float spread = 1.0f)     // (1.6 left a fine grid over the whole screen: taps between texels)
        {
            if (!Ready || TexWide == null || Event.current.type != EventType.Repaint) return false;
            Mat.SetTexture("_Blur", TexWide);
            Mat.SetFloat("_Alpha", alpha);
            Mat.SetFloat("_Flip", flip);
            Mat.SetFloat("_Gamma", gamma);
            Mat.SetFloat("_Sat", 1.1f);
            Mat.SetFloat("_Spread", spread);
            Mat.SetVector("_Screen", new Vector4(Screen.width, Screen.height, 0f, 0f));
            Mat.SetVector("_Texel", new Vector4(1f / TexWide.width, 1f / TexWide.height, 0f, 0f));
            Graphics.DrawTexture(r, Texture2D.whiteTexture, Mat);
            return true;
        }

        public static void Want()
        {
            wanted = Time.frameCount;
            if (inst != null || tried) return;
            tried = true;
            var sh = Resources.Load<Shader>("UI/LuluUIGlass");
            if (sh == null || !sh.isSupported) { Debug.LogWarning("[Lulu] KeyCaps: no Lulu/UIGlass shader, the key caps are plain glass"); return; }
            Mat = new Material(sh) { hideFlags = HideFlags.HideAndDontSave };
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
            {
                if (a[i] == "-glass-flip") float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out flip);
                if (a[i] == "-glass-gamma") float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out gamma);
            }
            var go = new GameObject("KeyCapsBlur");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<KeyCapsBlur>();
        }

        static RenderTexture Make(int w, int h) =>
            new RenderTexture(Mathf.Max(1, w), Mathf.Max(1, h), 0, RenderTextureFormat.ARGB32) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };

        void Ensure()
        {
            int w = Screen.width, h = Screen.height;
            if (full != null && full.width == w && full.height == h) return;
            Release();
            full = Make(w, h); half = Make(w / 2, h / 2); quarter = Make(w / 4, h / 4); eighth = Make(w / 8, h / 8); sixteenth = Make(w / 16, h / 16);
        }

        void Release()
        {
            ready = false; Tex = null; TexWide = null;
            RenderTexture.active = null;
            foreach (var t in new[] { full, half, quarter, eighth, sixteenth }) if (t != null) { t.Release(); Destroy(t); }
            full = half = quarter = eighth = sixteenth = null;
        }

        System.Collections.IEnumerator Start()
        {
            var eof = new WaitForEndOfFrame();
            while (true)
            {
                yield return eof;
                if (Hold && ready) continue;
                if (Time.frameCount - wanted > 2)
                {
                    if (full != null && Time.frameCount - wanted > 600) Release();     // no key for a while: give the memory back
                    ready = false;
                    continue;
                }
                Ensure();
                ScreenCapture.CaptureScreenshotIntoRenderTexture(full);
                Graphics.Blit(full, half);
                Graphics.Blit(half, quarter);
                Graphics.Blit(quarter, eighth);
                Graphics.Blit(eighth, sixteenth);
                TexWide = sixteenth;
                RenderTexture.active = null;       // (Blit leaves its target active: screenshots after it failed, "exceeds the active Render Target")
                Tex = eighth;
                ready = true;
            }
        }

        void OnDestroy() => Release();
    }
}
