using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-11-23) A small, soft, see-through white dot on something the player can click (the big flower at the cliff
    /// tip: a left click and Lulu pulls it and jumps). It breathes slowly; it fades in and out with `show`. No text.
    /// </summary>
    public class ClickPrompt : MonoBehaviour
    {
        public Transform target;
        public Vector3 offset;                 // world, from the target
        public bool show;
        [Tooltip("Beside the dot, in the same style as \"Hold RMB · Listen\" (UiStyle.Hint); empty = the dot alone")] public string label = "";
        [Range(0, 1)] public float maxAlpha = 0.55f;
        [Tooltip("(Eva 2026-11-30) Not yet: the key shown faint and still, a line under it and a dot per thing still to do")]
        public bool locked;
        public string lockText = "";
        public int have, need;
        public float size = 18f;               // px at 1080 lines

        float alpha;
        static Texture2D dot;

        public static ClickPrompt Create(Transform target, Vector3 offset)
        {
            var p = new GameObject("ClickPrompt").AddComponent<ClickPrompt>();
            p.target = target; p.offset = offset;
            return p;
        }

        static Texture2D Dot()
        {
            if (dot != null) return dot;
            const int n = 64;
            dot = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float core = 1f - Mathf.SmoothStep(0.42f, 0.55f, d);          // the dot
                    float halo = (1f - Mathf.SmoothStep(0.55f, 1f, d)) * 0.35f;    // a soft ring round it
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(Mathf.Max(core, halo)) * 255));
                }
            dot.SetPixels32(px); dot.Apply();
            return dot;
        }

        void Update() => alpha = Mathf.MoveTowards(alpha, show ? 1f : 0f, Time.unscaledDeltaTime * 2.5f);

        void OnGUI()
        {
            if (CleanView.On || alpha <= 0.001f || target == null) return;      // (-clean: no prompt)
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 sp = cam.WorldToScreenPoint(target.position + offset);
            if (sp.z <= 0f) return;
            // (Roma 2026-11-25) with a label: the key itself, as a key, pressing; no words, no dot (KeyCaps)
            if (locked)
            {
                float S = Screen.height / 1080f;
                Vector2 at = new Vector2(sp.x, Screen.height - sp.y - KeyCaps.Look.size * 0.8f * S);
                KeyCaps.DrawMouse(at, true, alpha * 0.4f, 0f);
                var st = UiStyle.Hint;
                var keep = GUI.color;
                var r = new Rect(at.x - 400f * S, at.y + 38f * S, 800f * S, 34f * S);
                var col = st.normal.textColor;
                st.normal.textColor = new Color(0f, 0f, 0f, 0.5f * alpha);
                GUI.Label(new Rect(r.x + 1.5f * S, r.y + 1.5f * S, r.width, r.height), lockText, st);
                st.normal.textColor = new Color(1f, 1f, 1f, 0.95f * alpha);
                GUI.Label(r, lockText, st);
                st.normal.textColor = col;
                // one dot per sound: filled = collected
                float ds = 14f * S, gap = 10f * S, x0 = at.x - (need * ds + (need - 1) * gap) * 0.5f;
                for (int i = 0; i < need; i++)
                {
                    GUI.color = new Color(1f, 1f, 1f, alpha * (i < have ? 0.95f : 0.3f));
                    GUI.DrawTexture(new Rect(x0 + i * (ds + gap), r.yMax + 6f * S, ds, ds), Dot());
                }
                GUI.color = keep;
                return;
            }
            if (!string.IsNullOrEmpty(label))
            {
                // (just above the point, so the key does not sit on the thing it is about)
                KeyCaps.Draw(new Vector2(sp.x, Screen.height - sp.y - KeyCaps.Look.size * 0.8f * Screen.height / 1080f), KeyCaps.Keys(label), alpha);
                return;
            }
            float s = size * Screen.height / 1080f * (1f + 0.08f * Mathf.Sin(Time.unscaledTime * 2.4f));
            var c = GUI.color;
            GUI.color = new Color(1f, 1f, 1f, alpha * maxAlpha * (0.8f + 0.2f * Mathf.Sin(Time.unscaledTime * 2.4f)));
            GUI.DrawTexture(new Rect(sp.x - s * 0.5f, Screen.height - sp.y - s * 0.5f, s, s), Dot());
            GUI.color = c;
        }
    }
}
