using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Chapter 1's end: falling into the cloud sea, the clouds cover the whole screen (Chapter1Wasteland.Leap). A
    /// full-screen layer in the cloud sea's own colours (its lit tops over its blue troughs, AlpineDirector's
    /// unity.sea.lit / unity.sea.trough), with soft light and dark flowing up past the eye. Drawn under PostFX's black
    /// (GUI depth -900 against its -1000), over everything else. Cover(s) brings it in, Clear(s) takes it away.
    /// </summary>
    public class CloudVeil : MonoBehaviour
    {
        public Color lit = new Color(1f, 0.95f, 0.84f);
        public Color trough = new Color(0.76f, 0.80f, 0.93f);
        [Tooltip("How fast the light and dark flow up past the eye (screens per second)")] public float flow = 0.35f;

        float cover, target, speed = 1f;
        static Texture2D noise;

        public float Amount => cover;
        public bool Covered => cover >= 0.999f;

        public void Setup(AlpineDirector d)
        {
            if (d == null || d.P == null) return;
            lit = d.Srgb("unity.sea.lit", d.P.Col("cloud_sea.BL_CLOUD.sea_col", lit));
            trough = d.Srgb("unity.sea.trough", trough);
            flow = d.P.F("unity.ch1.veil_flow", flow);
        }

        public void Cover(float seconds) { target = 1f; speed = 1f / Mathf.Max(seconds, 0.01f); }
        public void Clear(float seconds) { target = 0f; speed = 1f / Mathf.Max(seconds, 0.01f); }

        void Update()
        {
            cover = Mathf.MoveTowards(cover, target, Time.unscaledDeltaTime * speed);
        }

        void OnGUI()
        {
            if (cover <= 0.001f || Event.current.type != EventType.Repaint) return;
            if (noise == null) noise = MakeNoise(128);
            GUI.depth = -900;
            float a = cover * cover * (3f - 2f * cover);
            var full = new Rect(0, 0, Screen.width, Screen.height);
            float t = Time.unscaledTime;
            float aspect = Screen.width / Mathf.Max(1f, (float)Screen.height);
            // the troughs
            GUI.color = new Color(trough.r, trough.g, trough.b, a);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            // the lit masses, two layers drifting up at two speeds (the nearer one faster and bigger)
            GUI.color = new Color(lit.r, lit.g, lit.b, a);
            GUI.DrawTextureWithTexCoords(full, noise, new Rect(0.13f + t * 0.01f, -t * flow * 0.6f, 0.9f * aspect, 0.9f));
            GUI.color = new Color(Mathf.Min(1f, lit.r * 1.04f), Mathf.Min(1f, lit.g * 1.04f), Mathf.Min(1f, lit.b * 1.04f), a * 0.55f);
            GUI.DrawTextureWithTexCoords(full, noise, new Rect(0.57f - t * 0.015f, 0.31f - t * flow, 0.55f * aspect, 0.55f));
            GUI.color = Color.white;
        }

        // soft, tiling cloud masses in the alpha (white colour)
        static Texture2D MakeNoise(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat, filterMode = FilterMode.Bilinear, name = "CloudVeilNoise" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float v = 0f, amp = 0.55f, norm = 0f;
                    for (int o = 0; o < 4; o++)
                    {
                        int period = 4 << o;
                        v += amp * Value(x * period / (float)n, y * period / (float)n, period, o);
                        norm += amp; amp *= 0.5f;
                    }
                    v /= norm;
                    float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.38f, 0.72f, v));
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(k * 255f));
                }
            tex.SetPixels32(px);
            tex.Apply(false, true);
            return tex;
        }

        static float Value(float x, float y, int period, int seed)
        {
            int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
            float fx = x - x0, fy = y - y0;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy);
            float a = H(x0, y0, period, seed), b = H(x0 + 1, y0, period, seed), c = H(x0, y0 + 1, period, seed), d = H(x0 + 1, y0 + 1, period, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
        }

        static float H(int x, int y, int period, int seed)
        {
            x = ((x % period) + period) % period; y = ((y % period) + period) % period;
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 2147483647);
            h = (h ^ (h >> 13)) * 1274126177u; h ^= h >> 16;
            return (h & 0xFFFF) / 65535f;
        }
    }
}
