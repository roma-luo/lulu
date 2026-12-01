using UnityEngine;

namespace Lulu
{
    /// <summary>Greybox IMGUI styles, scaled to the screen height. Eva's UI art replaces these in week 4.</summary>
    public static class UiStyle
    {
        static GUIStyle hint, small, title, page, pageSmall, button, big, credits;
        static int lastH;

        static float S => Screen.height / 1080f;

        static Font font; static bool fontTried;

        /// <summary>(2026-11-26) The one typeface of everything on screen: Quicksand (OFL, Resources/Fonts). Null if it is
        /// missing: the styles then keep Unity's own font.</summary>
        public static Font Font
        {
            get
            {
                if (!fontTried) { fontTried = true; font = Resources.Load<Font>("Fonts/Quicksand"); if (font == null) Debug.LogWarning("[Lulu] UiStyle: Resources/Fonts/Quicksand not found, using the built-in font"); }
                return font;
            }
        }

        /// <summary>Gives a style the game's typeface.</summary>
        public static GUIStyle Face(GUIStyle s) { if (Font != null) s.font = Font; return s; }

        static void Check()
        {
            if (lastH == Screen.height && hint != null) return;
            lastH = Screen.height;
            hint = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22 * S), alignment = TextAnchor.MiddleLeft };
            hint.normal.textColor = new Color(1f, 1f, 1f, 0.85f);
            small = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(17 * S) };
            small.normal.textColor = new Color(1f, 1f, 1f, 0.9f);
            title = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(120 * S), alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Normal };
            title.normal.textColor = Color.white;
            big = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(44 * S), alignment = TextAnchor.MiddleCenter };
            big.normal.textColor = Color.white;
            page = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(40 * S), alignment = TextAnchor.MiddleCenter };
            page.normal.textColor = Color.white;
            pageSmall = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(22 * S), alignment = TextAnchor.MiddleCenter };
            pageSmall.normal.textColor = new Color(1, 1, 1, 0.7f);
            button = new GUIStyle(GUI.skin.button) { fontSize = Mathf.RoundToInt(26 * S) };
            credits = new GUIStyle(GUI.skin.label) { fontSize = Mathf.RoundToInt(28 * S), alignment = TextAnchor.UpperCenter, wordWrap = true };
            credits.normal.textColor = new Color(1, 1, 1, 0.9f);
            foreach (var s in new[] { hint, small, title, big, page, pageSmall, button, credits }) Face(s);
        }

        public static GUIStyle Hint { get { Check(); return hint; } }
        public static GUIStyle Small { get { Check(); return small; } }
        public static GUIStyle Title { get { Check(); return title; } }
        public static GUIStyle Big { get { Check(); return big; } }
        public static GUIStyle Page { get { Check(); return page; } }
        public static GUIStyle PageSmall { get { Check(); return pageSmall; } }
        public static GUIStyle Button { get { Check(); return button; } }
        public static GUIStyle Credits { get { Check(); return credits; } }
        public static float Scale => S;
    }
}
