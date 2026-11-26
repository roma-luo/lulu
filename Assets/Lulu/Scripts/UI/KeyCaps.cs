using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Roma 2026-11-25, Docs/art/reference/target_ui_keycaps.png) A key to press, drawn as a key: a clear dark rounded
    /// frame with the one letter in it (or a small mouse with the button to press filled), no words beside it, and it
    /// "presses" by itself: it dips in size every beat, so it reads as "press me". A key to hold stays down longer.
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
            public static Color cap = new Color(0.105f, 0.145f, 0.245f, 0.94f);     // the frame: deep navy (the reference)
            public static Color rim = new Color(0.36f, 0.43f, 0.58f, 0.55f);        // a thin lighter edge, so it holds on dark ground too
            public static Color ink = new Color(0.97f, 0.95f, 0.90f, 1f);           // the letter: Lulu's cream, not pure white
            public static Color accent = new Color(1f, 0.62f, 0.22f, 1f);           // the button to press: the fireflies' orange
            public static float letter = 0.52f;             // the letter's height in the key
            public static float period = 1.5f;              // s, one press
            public static float holdPeriod = 2.6f;          // s, one hold
            public static float dip = 0.14f;                // how much smaller it is while down
            public static float dim = 0.22f;                // and how much darker
            public static float stagger = 0.22f;            // WASD: each key this part of the period after the one before
        }

        static Texture2D capTex, mouseBody, mouseL, mouseR;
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
            capTex = Make((u, v) => Edge(RoundBox(u, v, 0.94f, 0.94f, 0.2f)));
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

        static void Tint(Color c, float a, float dark) => GUI.color = new Color(c.r * dark, c.g * dark, c.b * dark, c.a * a);

        static void One(Vector2 c, float size, string text, int mouse, float alpha, float press)
        {
            float s = size * (1f - Look.dip * press);
            float dark = 1f - Look.dim * press;
            var r = new Rect(c.x - s * 0.5f, c.y - s * 0.5f, s, s);
            float rimW = s * 0.035f;
            Tint(Look.rim, alpha, 1f);
            GUI.DrawTexture(new Rect(r.x - rimW, r.y - rimW, s + rimW * 2f, s + rimW * 2f), capTex);
            Tint(Look.cap, alpha, 1f);
            GUI.DrawTexture(r, capTex);
            if (mouse != 0)
            {
                Tint(Look.ink, alpha, dark); GUI.DrawTexture(r, mouseBody);
                Tint(mouse < 0 ? Look.accent : Look.ink, alpha * (mouse < 0 ? 1f : 0.55f), mouse < 0 ? 1f + 0.15f * press : dark); GUI.DrawTexture(r, mouseL);
                Tint(mouse > 0 ? Look.accent : Look.ink, alpha * (mouse > 0 ? 1f : 0.55f), mouse > 0 ? 1f + 0.15f * press : dark); GUI.DrawTexture(r, mouseR);
            }
            else
            {
                float k = text.Length <= 1 ? 1f : text.Length == 2 ? 0.8f : 0.58f;
                Tint(Look.ink, alpha, dark);
                GUI.Label(r, text, Letter(Mathf.Max(8, Mathf.RoundToInt(s * Look.letter * k))));
            }
        }

        /// <summary>The spec without the words: "LMB · Pick the Flower" → "LMB".</summary>
        public static string Keys(string label)
        {
            if (string.IsNullOrEmpty(label)) return "";
            int i = label.IndexOf('·');
            return (i >= 0 ? label.Substring(0, i) : label).Trim();
        }

        /// <summary>Draws the key(s) centred on a screen point (GUI pixels, y down). Call from OnGUI.</summary>
        public static void Draw(Vector2 centre, string spec, float alpha)
        {
            if (alpha <= 0.001f || string.IsNullOrEmpty(spec) || Event.current.type != EventType.Repaint) return;
            Build();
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
}
