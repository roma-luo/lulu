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

        // ---- (Eva 2026-11-23) solid clouds (her reference: the two painted clouds over the meadow): each a lump of a dozen
        // squashed spheres, flat-ish underneath, in the game's toon material so the sun lights their tops and their bellies go
        // blue-grey. Two sets: a bank behind him while he jumps and glides (it hides the bare cliff; the clouds rise past him as he
        // falls, recycled from above to below), and the cloud sea's own top he falls into (some crossing in front of the camera). ----
        // (third try) each cloud is a heap of soft, see-through puffs (camera-facing sprites) placed through a squashed
        // ellipsoid with a flat-ish base: it has a body like the painted clouds, but no hard surface to pass through
        class Cloud { public Transform t; public Vector3 off; public float y; public SpriteRenderer[] r; public float[] a; }
        readonly System.Collections.Generic.List<Cloud> bank = new System.Collections.Generic.List<Cloud>(), sea = new System.Collections.Generic.List<Cloud>();
        Transform follow;
        static Sprite puffSprite;
        System.Random rnd = new System.Random(4242);
        float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);

        Cloud MakeCloud(Vector3 at, float size)
        {
            if (puffSprite == null) { var tx = MakePuff(128); puffSprite = Sprite.Create(tx, new Rect(0, 0, tx.width, tx.height), new Vector2(0.5f, 0.5f), tx.width); }
            var root = new GameObject("Cloud") { hideFlags = HideFlags.DontSave }.transform;
            root.position = at;
            root.rotation = Quaternion.Euler(0f, R(0f, 360f), 0f);
            int n = Mathf.RoundToInt(R(16f, 24f));
            var rs = new SpriteRenderer[n]; var al = new float[n];
            Color belly = Color.Lerp(trough, Color.white, 0.35f), top = Color.Lerp(lit, Color.white, 0.55f);
            for (int i = 0; i < n; i++)
            {
                var go = new GameObject("puff") { hideFlags = HideFlags.DontSave };
                go.transform.SetParent(root, false);
                float along = R(-1f, 1f), across = R(-0.5f, 0.5f);
                float h = Mathf.Pow((float)rnd.NextDouble(), 1.4f) * (1f - Mathf.Abs(along) * 0.6f);   // higher in the middle
                go.transform.localPosition = new Vector3(along * size * 0.5f, h * size * 0.45f, across * size * 0.35f);
                float s = size * R(0.35f, 0.6f) * (1f - Mathf.Abs(along) * 0.35f);
                go.transform.localScale = Vector3.one * s;
                var sr = go.AddComponent<SpriteRenderer>();
                sr.sprite = puffSprite;
                Color c = Color.Lerp(belly, top, Mathf.Clamp01(h * 1.2f + R(-0.1f, 0.15f)));
                al[i] = R(0.35f, 0.6f);
                c.a = al[i]; sr.color = c;
                rs[i] = sr;
            }
            return new Cloud { t = root, r = rs, a = al };
        }

        static bool InRock(Vector3 p, float r) => Physics.CheckSphere(p, r, 1 << 8, QueryTriggerInteraction.Ignore);

        static void Kill(System.Collections.Generic.List<Cloud> l) { foreach (var c in l) if (c.t != null) Destroy(c.t.gameObject); l.Clear(); }

        /// <summary>A bank of clouds behind him as the camera (`toCamera` from him) sees him, from above him to well below; as he
        /// falls they rise past him (each one that gets too high above him comes in again below).</summary>
        public void Backdrop(Transform followT, Vector3 toCamera, int count = 22)
        {
            Kill(bank);
            follow = followT;
            Vector3 away = -new Vector3(toCamera.x, 0f, toCamera.z).normalized;
            Vector3 right = Vector3.Cross(Vector3.up, away);
            float y0 = followT.position.y;
            for (int i = 0; i < count; i++)
            {
                float dist = R(7f, 22f);
                var off = away * dist + right * R(-1f, 1f) * (6f + dist * 0.7f);
                float y = y0 + R(-26f, 10f);
                var c = MakeCloud(followT.position + off + Vector3.up * (y - y0), R(6f, 12f) * (0.7f + dist / 22f));
                c.t.gameObject.SetActive(!InRock(c.t.position, 3f));
                c.off = off; c.y = y;
                bank.Add(c);
            }
        }

        public void EndBackdrop() => Kill(bank);

        /// <summary>The top of the cloud sea round the line he falls along (top = the sea's top): clouds he and the camera fall
        /// into, a few crossing in front of the camera (`toCamera` from him).</summary>
        public void Pass(Transform followT, Vector3 fallDir, float top, Vector3 toCamera = default, int count = 34)
        {
            Kill(sea);
            follow = followT;
            Vector3 c0 = followT.position; Vector3 flat = new Vector3(fallDir.x, 0f, fallDir.z);
            float horiz = flat.magnitude / Mathf.Max(0.01f, -fallDir.y);
            flat = flat.sqrMagnitude > 1e-6f ? flat.normalized : Vector3.forward;
            Vector3 cam = new Vector3(toCamera.x, 0f, toCamera.z);
            for (int i = 0; i < count; i++)
            {
                float y = top + R(-4f, 16f) * Mathf.Pow((float)rnd.NextDouble(), 0.5f);
                Vector3 along = c0 + flat * ((c0.y - y) * horiz);
                Vector3 p;
                if (i < 4 && cam.sqrMagnitude > 0.01f)      // between him and the camera, off to one side or the other
                {
                    Vector3 cd = cam.normalized, sd = Vector3.Cross(Vector3.up, cd);
                    p = along + cd * R(2.5f, 4.5f) + sd * (i % 2 == 0 ? 1f : -1f) * R(2.5f, 4f);
                }
                else
                {
                    // only ahead of him and to the sides (the way he glides, away from the cliff), and not far out: none in the rock
                    float ang = R(-75f, 75f), rad = R(5f, 20f);
                    p = along + Quaternion.Euler(0f, ang, 0f) * flat * rad;
                    if (Physics.CheckSphere(p, 4f, 1 << 8, QueryTriggerInteraction.Ignore)) continue;
                }
                p.y = y;
                sea.Add(MakeCloud(p, i < 4 ? R(3f, 5f) : R(8f, 18f)));
            }
        }

        void EndPass() { Kill(sea); }

        void LateUpdate()
        {
            if (follow == null || cover >= 0.999f) { if (bank.Count > 0 || sea.Count > 0) { Kill(bank); Kill(sea); } return; }
            Vector3 f = follow.position;
            foreach (var c in bank)
            {
                if (c.t == null) continue;
                if (c.y - f.y > 12f) { c.y -= 38f; c.t.position = new Vector3(f.x + c.off.x, c.y, f.z + c.off.z); c.t.gameObject.SetActive(!InRock(c.t.position, 3f)); }
                else c.t.position = new Vector3(f.x + c.off.x, c.y, f.z + c.off.z);
            }
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 cp = cam.transform.position;
            Quaternion face = cam.transform.rotation;
            foreach (var l in new[] { bank, sea })
                foreach (var c in l)
                {
                    if (c.t == null) continue;
                    for (int i = 0; i < c.r.Length; i++)
                    {
                        var r = c.r[i]; if (r == null) continue;
                        var t = r.transform;
                        t.rotation = face;                                       // facing the camera
                        // soft through the lens and round him: nearer than ~a puff's size, it thins away
                        float sz = t.lossyScale.x;
                        float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.2f * sz, 0.9f * sz, Vector3.Distance(t.position, cp)));
                        float kl = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.3f * sz, 0.8f * sz, Vector3.Distance(t.position, f + Vector3.up)));
                        var col = r.color; col.a = c.a[i] * k * Mathf.Lerp(0.35f, 1f, kl); r.color = col;
                    }
                }
        }

        void OnDestroy() { Kill(bank); Kill(sea); }

        // one soft, lumpy cloud puff (white, alpha), round with a ragged edge
        static Texture2D MakePuff(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "CloudPuff", hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float v = 0f, amp = 0.6f, norm = 0f;
                    for (int o = 0; o < 4; o++) { int period = 3 << o; v += amp * Value(x * period / (float)n, y * period / (float)n, period, o + 7); norm += amp; amp *= 0.5f; }
                    v /= norm;
                    float edge = r + (v - 0.5f) * 0.55f;                                 // a ragged rim
                    float a = 1f - Mathf.SmoothStep(0.45f, 0.95f, edge);
                    byte shade = (byte)(Mathf.Lerp(0.86f, 1f, Mathf.Clamp01(0.6f - dy * 1.2f + (v - 0.5f))) * 255f);   // lit from above
                    px[y * n + x] = new Color32(shade, shade, shade, (byte)(Mathf.Clamp01(a) * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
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
            // (Eva 2026-11-23) the edges close first (a ragged ring of cloud), then the middle
            // the troughs
            Color soft = Color.Lerp(trough, Color.white, 0.6f);         // (third try) a soft, light whiteness, not blue and yellow patches
            GUI.color = new Color(soft.r, soft.g, soft.b, a * a);
            GUI.DrawTexture(full, Texture2D.whiteTexture);
            // a large, slow layer of shading behind the lit masses
            GUI.color = new Color(soft.r * 0.97f, soft.g * 0.97f, soft.b, a * a * 0.25f);
            GUI.DrawTextureWithTexCoords(full, noise, new Rect(0.31f, -t * flow * 0.3f, 1.4f * aspect, 1.4f));
            // the lit masses, two layers drifting up at two speeds (the nearer one faster and bigger)
            Color litW = Color.Lerp(lit, Color.white, 0.5f);
            GUI.color = new Color(litW.r, litW.g, litW.b, a * 0.45f);
            GUI.DrawTextureWithTexCoords(full, noise, new Rect(0.13f + t * 0.01f, -t * flow * 0.6f, 0.9f * aspect, 0.9f));
            GUI.color = new Color(litW.r, litW.g, litW.b, a * 0.3f);
            GUI.DrawTextureWithTexCoords(full, noise, new Rect(0.57f - t * 0.015f, 0.31f - t * flow, 0.55f * aspect, 0.55f));
            // fine wisps rushing up past the eye
            GUI.color = new Color(1f, 1f, 1f, a * 0.35f);
            GUI.DrawTextureWithTexCoords(full, noise, new Rect(0.21f + t * 0.02f, 0.7f - t * flow * 2.2f, 0.3f * aspect, 0.18f));
            GUI.color = Color.white;
        }

        static Texture2D edgeTex;
        // a ragged ring of cloud: opaque at the screen's edges, open in the middle
        static Texture2D MakeEdge(int n)
        {
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "CloudVeilEdge", hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float dx = (x + 0.5f) / n - 0.5f, dy = (y + 0.5f) / n - 0.5f;
                    float r = Mathf.Sqrt(dx * dx + dy * dy) * 2f;
                    float v = 0f, amp = 0.6f, norm = 0f;
                    for (int o = 0; o < 3; o++) { int period = 5 << o; v += amp * Value(x * period / (float)n, y * period / (float)n, period, o + 3); norm += amp; amp *= 0.5f; }
                    v /= norm;
                    float k = Mathf.SmoothStep(0.55f, 1.05f, r + (v - 0.5f) * 0.6f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(k * 255f));
                }
            tex.SetPixels32(px); tex.Apply(false, true);
            return tex;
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
