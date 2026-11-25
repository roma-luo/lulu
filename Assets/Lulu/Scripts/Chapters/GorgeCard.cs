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

        public static int KindOf(string k) => k switch { "bank" => 0, "wisp" => 1, "sky" => 2, "gbank" => 3, "nbank" => 4, "halo" => 5, _ => 0 };

        public float Fade(float t) =>
            (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeOut.x, fadeOut.y, t))) * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(fadeIn.x, fadeIn.y, t));
    }
}
