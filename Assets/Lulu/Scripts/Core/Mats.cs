using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Greybox materials. The base materials are made by Lulu/Setup Project (editor) into
    /// Resources/Materials so the shaders survive a build; colours are per-instance copies.
    /// </summary>
    public static class Mats
    {
        static Material lit, unlit, additive, line;
        static readonly Dictionary<(string, Color), Material> cache = new Dictionary<(string, Color), Material>();

        static Material Base(ref Material m, string res, string shader)
        {
            if (m != null) return m;
            m = Resources.Load<Material>("Materials/" + res);
            if (m == null)
            {
                var sh = Shader.Find(shader);
                if (sh == null) sh = Shader.Find("Sprites/Default");
                m = new Material(sh);
            }
            return m;
        }

        public static Material LitBase => Base(ref lit, "GreyLit", "Universal Render Pipeline/Lit");
        public static Material UnlitBase => Base(ref unlit, "Unlit", "Universal Render Pipeline/Unlit");
        public static Material AdditiveBase => Base(ref additive, "Firefly", "Lulu/FireflyAdditive");
        public static Material LineBase => Base(ref line, "Line", "Lulu/FireflyAdditive");
        static Material particle;
        /// <summary>Opaque particles that take their colour from the particle (dust, sand, grass).</summary>
        public static Material ParticleBase => Base(ref particle, "ParticleUnlit", "Universal Render Pipeline/Particles/Unlit");

        public static Material Lit(Color c, float smooth = 0.2f, Color? emission = null)
        {
            var key = ("lit" + smooth + (emission.HasValue ? emission.Value.ToString() : ""), c);
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(LitBase);
            m.SetColor("_BaseColor", c);
            m.color = c;
            m.SetFloat("_Smoothness", smooth);
            if (emission.HasValue)
            {
                m.EnableKeyword("_EMISSION");
                m.SetColor("_EmissionColor", emission.Value);
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            cache[key] = m;
            return m;
        }

        public static Material Unlit(Color c)
        {
            var key = ("unlit", c);
            if (cache.TryGetValue(key, out var m) && m != null) return m;
            m = new Material(UnlitBase);
            m.SetColor("_BaseColor", c);
            m.color = c;
            cache[key] = m;
            return m;
        }

        /// <summary>A unique lit material (for things whose colour animates).</summary>
        public static Material LitInstance(Color c)
        {
            var m = new Material(LitBase);
            m.SetColor("_BaseColor", c);
            m.color = c;
            return m;
        }

        public static void SetColor(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
            m.color = c;
        }

        public static void SetEmission(Material m, Color c)
        {
            if (m == null) return;
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c);
        }

        static Texture2D glow;
        /// <summary>Soft round glow, made once.</summary>
        public static Texture2D Glow
        {
            get
            {
                if (glow != null) return glow;
                const int n = 64;
                glow = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "glow" };
                var px = new Color[n * n];
                for (int y = 0; y < n; y++)
                    for (int x = 0; x < n; x++)
                    {
                        float dx = (x + 0.5f) / n * 2f - 1f, dy = (y + 0.5f) / n * 2f - 1f;
                        float d = Mathf.Sqrt(dx * dx + dy * dy);
                        float core = Mathf.Clamp01(1f - d * 3.2f);
                        float halo = Mathf.Pow(Mathf.Clamp01(1f - d), 2.5f);
                        float a = Mathf.Clamp01(core + halo * 0.35f);
                        px[y * n + x] = new Color(1, 1, 1, a);
                    }
                glow.SetPixels(px); glow.Apply();
                return glow;
            }
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, Vector3 pos, Vector3 scale, Color c, bool collider = true, string name = null)
        {
            var go = GameObject.CreatePrimitive(t);
            if (name != null) go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = Lit(c);
            if (!collider) Object.Destroy(go.GetComponent<Collider>());
            return go;
        }
    }
}
