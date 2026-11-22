using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Chapter 1's flower road (H05; it replaced the green trail): where Lulu walks, the closed flowers of the meadow
    /// open, within ~2 m of him, the brush growing to ~3.5 m the further he has walked; behind him a road of open flowers
    /// runs all the way back. From the sea of flowers on (s 150 → 200) they are open anyway.
    /// A float texture over the meadow holds, per texel, the time its flowers began to open (AlpineBloomStamp); the
    /// plant shaders (AlpinePlant.hlsl ALBloomOpen) read it at each plant's root and open the flower over openTime with a
    /// little overshoot. The texture is static: it outlives the scene (chapter 3 unloads it, the epilogue loads it
    /// again and the road is still there: the meteor comes back to it, M04). A new game clears it (ResetAll).
    /// In the lab scene (chapterMode false) the shaders are told every flower is open.
    /// </summary>
    [DefaultExecutionOrder(600)]
    public class AlpineBloom : MonoBehaviour
    {
        public Material stampMaterial;
        [Tooltip("False in 91_AlpineLab: every flower open, as in the approved shots")] public bool chapterMode;
        [Tooltip("Stamping where Lulu walks (chapter 1 turns it on with the guiding)")] public bool active;
        [Tooltip("x0, z0, width, depth (m) of the texture over the meadow")] public Vector4 rect = new Vector4(-140f, -30f, 280f, 440f);
        public float metresPerPixel = 0.25f;
        public float radiusStart = 3f, radiusEnd = 6f, growOver = 200f;
        [Tooltip("The brush's soft rim (m): there only some of the flowers open, fewer the further out")] public float softEdge = 1.5f;
        [Tooltip("Seconds a flower takes to open")] public float openTime = 1.2f;
        [Tooltip("How far past fully open it swings before it settles (share)")] public float overshoot = 0.12f;
        [Tooltip("Seconds for the opening to run out from his path to the rim (a ripple)")] public float rimDelay = 1.5f;
        [Tooltip("s (m along the route) where the sea of flowers begins to be open by itself, and where it is all open")] public Vector2 seaS = new Vector2(150f, 200f);
        [Tooltip("A closed bud: the head's width and height as shares of the open flower's; how dark it is")] public Vector3 closed = new Vector3(0.35f, 0.6f, 0.9f);
        [Tooltip("A bud's petals folded up into a point: lifted by this share of their spread")] public float budLift = 0.6f;
        [Tooltip("Open flowers on the road: size, brighter, more saturated (shares)")] public Vector3 road = new Vector3(1.15f, 0.15f, 0.15f);
        [Tooltip("The calyx of a closed bud, as a share")] public float calyxClosed = 0.55f;
        [Tooltip("Grass on the road: taller by, brighter by (shares)")] public Vector2 grassOnRoad = new Vector2(0.15f, 0.1f);

        public float distance;      // walked while active

        static RenderTexture tex;
        static float clock;          // the road's own clock (seconds since the game began)
        static bool cleared;
        Vector3 last; bool hasLast;
        float seaZ0 = 150f, seaZ1 = 195f;

        static readonly int TexId = Shader.PropertyToID("_AlpineBloomTex"), RectId = Shader.PropertyToID("_AlpineBloomRect"),
            OnId = Shader.PropertyToID("_AlpineBloomOn"), NowId = Shader.PropertyToID("_AlpineBloomNow"), KId = Shader.PropertyToID("_AlpineBloomK"),
            ShapeId = Shader.PropertyToID("_AlpineBloomShape"), GrassId = Shader.PropertyToID("_AlpineBloomGrass"), BudId = Shader.PropertyToID("_AlpineBudK");

        /// <summary>A new game: no flower has opened yet.</summary>
        public static void ResetAll() { cleared = false; clock = 0f; }

        void Start() { SeaFromRoute(); }

        /// <summary>The sea of flowers' start and end (seaS, metres along the route) as world z (the route's z only grows).</summary>
        public void SeaFromRoute()
        {
            var route = AlpineRoute.Main;
            if (route != null)
            {
                seaZ0 = route.PointAt(seaS.x).z;
                seaZ1 = route.PointAt(seaS.y).z;
            }
        }

        void Ensure()
        {
            int w = Mathf.Max(8, Mathf.RoundToInt(rect.z / metresPerPixel)), h = Mathf.Max(8, Mathf.RoundToInt(rect.w / metresPerPixel));
            if (tex == null || !tex.IsCreated() || tex.width != w || tex.height != h)
            {
                if (tex != null) tex.Release();
                tex = new RenderTexture(w, h, 0, RenderTextureFormat.RGFloat) { name = "AlpineBloom", filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
                tex.Create();
                cleared = false;
            }
            if (!cleared && stampMaterial != null)
            {
                stampMaterial.SetFloat("_Fill", 1e9f);
                Graphics.Blit(Texture2D.blackTexture, tex, stampMaterial, 1);
                cleared = true;
            }
        }

        void Update()
        {
            if (!chapterMode || stampMaterial == null)
            {
                Shader.SetGlobalFloat(OnId, 0f);
                return;
            }
            clock += Time.deltaTime;
            Ensure();
            var g = Game.I;
            if (active && g != null && g.lulu != null)
            {
                Vector3 p = g.lulu.transform.position;
                if (!hasLast) { last = p; hasLast = true; Stamp(p, p); }
                float d = Vector2.Distance(new Vector2(p.x, p.z), new Vector2(last.x, last.z));
                if (d > 0.05f)
                {
                    distance += d;
                    Stamp(last, p);
                    last = p;
                }
            }
            else hasLast = false;
            Shader.SetGlobalTexture(TexId, tex);
            Shader.SetGlobalVector(RectId, new Vector4(rect.x, rect.y, 1f / Mathf.Max(rect.z, 1f), 1f / Mathf.Max(rect.w, 1f)));
            Shader.SetGlobalFloat(OnId, 1f);
            Shader.SetGlobalFloat(NowId, clock);
            Shader.SetGlobalVector(KId, new Vector4(Mathf.Max(openTime, 0.05f), overshoot, seaZ0, Mathf.Max(seaZ1, seaZ0 + 0.1f)));
            Shader.SetGlobalVector(ShapeId, new Vector4(closed.x, closed.y, closed.z, calyxClosed));
            Shader.SetGlobalVector(GrassId, new Vector4(grassOnRoad.x, grassOnRoad.y, 0f, 0f));
            Shader.SetGlobalVector(BudId, new Vector4(budLift, road.x, road.y, road.z));
        }

        void Stamp(Vector3 a, Vector3 b)
        {
            float r = Mathf.Lerp(radiusStart, radiusEnd, Mathf.Clamp01(distance / Mathf.Max(growOver, 1f)));
            stampMaterial.SetVector("_StampRect", rect);
            stampMaterial.SetVector("_StampA", new Vector4(a.x, a.z, 0f, 0f));
            stampMaterial.SetVector("_StampB", new Vector4(b.x, b.z, 0f, 0f));
            stampMaterial.SetVector("_StampK", new Vector4(r, clock, rimDelay, softEdge));
            Graphics.Blit(Texture2D.blackTexture, tex, stampMaterial, 0);
        }

        void OnDisable() { Shader.SetGlobalFloat(OnId, 0f); }
    }
}
