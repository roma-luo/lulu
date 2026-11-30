using UnityEngine;

namespace Lulu
{
    /// <summary>One of the gorge's cloud / mist cards (gorge_scene.json cards[], FORMAT §5.9): a quad, pivot at its bottom
    /// middle, that GorgeDirector turns to the camera about the vertical and fades by t (fade.out / fade.in).</summary>
    public class GorgeCard : MonoBehaviour
    {
        public int kind;                 // 0 bank, 1 wisp, 2 sky, 3 gbank, 4 nbank, 5 halo
        public float seed, opacity = 1f, aspect = 1f;
        public Vector2 fadeOut = new Vector2(2f, 3f);   // gone from x to y (t); (2, 3) = never
        public Vector2 fadeIn = new Vector2(-2f, -1f);  // comes from x to y (t); (-2, -1) = always there
        [System.NonSerialized] public MaterialPropertyBlock mpb;
        [System.NonSerialized] public Renderer rend;
        /// <summary>(2026-11-25) a sky cloud's mass, as Blender's cloud_material() draws it: x half width (card heights), y its
        /// base, z number of bumps, w 1 = inside the gorge (SC_GORGE_MIST / WISPS: dimmer, thinner)</summary>
        [System.NonSerialized] public Vector4 mass;
        /// <summary>the bumps (x, y, radius, 0), card heights; the first is the big one</summary>
        [System.NonSerialized] public Vector4[] bumps = new Vector4[6];

        public static int KindOf(string k) => k switch { "bank" => 0, "wisp" => 1, "sky" => 2, "gbank" => 3, "nbank" => 4, "halo" => 5, "vheap" => 6, _ => 0 };
        /// <summary>(2026-11-25) a night card (comes in by t: the saddle's mist, the moon's halo, the night heaps)</summary>
        public bool IsNight => fadeIn.x > -1.5f;

        public float Fade(float t) =>
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeOut.x, fadeOut.y, t))) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeIn.x, fadeIn.y, t));

        /// <summary>The mass and its bumps from the seed, by Blender's recipe (scenery_kit cloud_material, kind "sky"):
        /// one big bump near the middle (radius 0.38–0.48), 2–4 more of very different sizes, smaller towards the sides.
        /// The random numbers are not Python's, so each cloud's shape differs from its Blender twin; the kind of shape is the same.</summary>
        public void MakeMass()
        {
            var rnd = new System.Random(Mathf.RoundToInt(seed) * 13 + 5);
            float U(float a, float b) => a + (b - a) * (float)rnd.NextDouble();
            if (kind == 6)
            {
                // (2026-11-25) a night heap (SC_VCLOUD_HEAPS; card heights = the heap's height): a broad mound on the base
                // (half width hw, height _HeapForm.x in the shader) with domes along its top -- 3 big ones (SC_VCLOUD_SIZE
                // 0.2 of the width, as radius ~0.3-0.42 card heights) and smaller ones (x 0.38, SC_VCLOUD_SMALL) between,
                // their tops under the card's top
                float hwH = aspect * 0.5f * U(0.78f, 0.9f);
                float mound = 0.5f;
                for (int j = 0; j < 6; j++) bumps[j] = Vector4.zero;
                int nh = 6;
                for (int j = 0; j < nh; j++)
                {
                    bool big = j < 3;
                    float bx = big ? (j - 1) * hwH * U(0.42f, 0.58f) + U(-0.08f, 0.08f) * hwH : U(-0.8f, 0.8f) * hwH;
                    float br = big ? U(0.3f, 0.42f) : U(0.3f, 0.42f) * U(0.38f, 0.6f) * 1.6f;
                    float ex = bx / hwH;
                    float my = mound * Mathf.Sqrt(Mathf.Max(1f - ex * ex, 0f));   // the mound's top here
                    float by = Mathf.Min(my * U(0.75f, 0.95f), 0.97f - br * 0.75f);
                    bumps[j] = new Vector4(bx, Mathf.Max(by, 0.05f), br * (1f - 0.35f * Mathf.Abs(ex)), 0f);
                }
                mass = new Vector4(hwH, 0.02f, nh, 0f);
                return;
            }
            float hw = aspect * 0.5f * U(0.62f, 0.82f);
            float vb = U(0.08f, 0.14f);
            int nb = rnd.Next(3, 6);
            for (int j = 0; j < 6; j++) bumps[j] = Vector4.zero;
            for (int j = 0; j < nb; j++)
            {
                float bx, br;
                if (j == 0) { bx = U(-0.15f, 0.15f) * hw; br = U(0.38f, 0.48f); }
                else { bx = U(-0.85f, 0.85f) * hw; br = U(0.1f, 0.34f) * (1f - 0.5f * Mathf.Abs(bx) / hw); }
                float by = vb + br * U(0.35f, 0.8f);
                bumps[j] = new Vector4(bx, by, br, 0f);
            }
            mass = new Vector4(hw, vb, nb, name.StartsWith("sc_g") ? 1f : 0f);
        }
    }
}
