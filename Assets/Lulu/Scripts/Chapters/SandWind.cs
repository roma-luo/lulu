using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The wasteland's air in motion (Roma, 2026-11-11: "有一点沙尘暴，有一点雾"). All of it in the air's own
    /// colour, so the frame stays one colour family.
    ///
    /// Roma, 2026-11-12: the storm read as grains ("有颗粒的感觉"); it should be masses of colour and atmosphere,
    /// not dots. So there are no streaks and no specks any more. What blows is:
    ///   · ribbons: long, low, soft shapes sliding over the ground, each a brush mark of the air's colour;
    ///   · veils: the big masses, with an uneven painted edge, some lighter than the air and some deeper;
    ///   · the sand shader's own drifting pale bands on the ground (_LuluWind);
    ///   · gusts: every so often the wind rises for a few seconds; everything thickens and the air itself
    ///     closes in (TimeOfDay reads `gust`), then it lets go.
    /// It follows the camera, so it is wherever he is, and it only runs while he is on the wasteland.
    /// </summary>
    public class SandWind : MonoBehaviour
    {
        [Tooltip("Lulu/Dust material (made by SceneBuilder, so the shader is in the build).")]
        public Material dustMat;
        [Tooltip("Where the wind blows to.")]
        public Vector3 windDir = new Vector3(1f, 0f, -0.35f);
        public float windSpeed = 11f;
        [Tooltip("Ribbons per second in a lull, and at the height of a gust.")]
        public float ribbonsCalm = 5f, ribbonsGust = 34f;
        [Tooltip("Veils per second in a lull, and at the height of a gust.")]
        public float veilsCalm = 2.2f, veilsGust = 9f;
        [Tooltip("How strongly the pale bands of blown sand show on the ground, in a lull and in a gust.")]
        public float groundCalm = 0.12f, groundGust = 0.45f;
        [Tooltip("Seconds between gusts, roughly, and how long one lasts.")]
        public float gustEvery = 16f, gustLasts = 6f;
        [Tooltip("The wasteland ends here (the crest and the way down): beyond, the wind dies away.")]
        public float endZ = 330f;

        [Range(0, 1)] public float gust;        // 0 a lull, 1 the height of a gust (read by TimeOfDay)
        public static SandWind I { get; private set; }

        static readonly int WindId = Shader.PropertyToID("_LuluWind");

        ParticleSystem ribbons, veils;
        float nextGust, gustT = -1f;

        void Awake()
        {
            I = this;
            windDir.y = 0f; windDir.Normalize();
            ribbons = Make("SandRibbons", 400);
            var m = ribbons.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(3.5f, 6f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.9f, 2.4f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.07f), new Color(1f, 1f, 1f, 0.18f));
            var r = ribbons.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0f; r.lengthScale = 7f;
            r.sharedMaterial = Mat(0.15f, 3f, 110f);
            Fade(ribbons);

            veils = Make("DustVeils", 320);
            m = veils.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(10f, 17f);
            m.startSize = new ParticleSystem.MinMaxCurve(16f, 44f);
            // two tones: most a little lighter than the air, some a little deeper, so the masses overlap as colour
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(0.94f, 0.95f, 0.97f, 0.04f), new Color(0.72f, 0.77f, 0.85f, 0.11f));      // (0.09 to 0.20 of near-white: thirty of them overlapping washed the blue land to a pale grey, run dawn2)
            m.startRotation = new ParticleSystem.MinMaxCurve(-0.35f, 0.35f);
            r = veils.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = Mat(0.0f, 9f, 190f);
            Fade(veils);
            nextGust = 9f;
        }

        // a mass swells in and thins out: no popping
        static void Fade(ParticleSystem ps)
        {
            var col = ps.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
        }

        static Texture2D brush;
        /// <summary>One brush mark: a soft mass with an uneven edge, wider than it is tall. Not a round glow.</summary>
        static Texture2D Brush()
        {
            if (brush != null) return brush;
            const int n = 128;
            brush = new Texture2D(n, n, TextureFormat.RGBA32, true) { wrapMode = TextureWrapMode.Clamp, name = "DustBrush" };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float u = (x + 0.5f) / n * 2f - 1f, v = (y + 0.5f) / n * 2f - 1f;
                    float rr = Mathf.Sqrt(u * u + v * v * 2.2f);
                    float e = Mathf.PerlinNoise(x * 0.035f + 3f, y * 0.06f) * 0.6f + Mathf.PerlinNoise(x * 0.09f, y * 0.15f + 9f) * 0.4f;
                    float a = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(1f, 0.3f, rr + (e - 0.5f) * 0.8f));
                    a *= Mathf.Clamp01((1f - Mathf.Max(Mathf.Abs(u), Mathf.Abs(v))) * 6f);       // never touches the quad's edge
                    px[y * n + x] = new Color(1f, 1f, 1f, a);
                }
            brush.SetPixels32(px); brush.Apply(true);
            return brush;
        }

        /// <summary>The wind rises now (the first wind of the game, H04).</summary>
        public void Blow() { if (gustT < 0f) gustT = 0f; }

        Material Mat(float lift, float nearFade, float farFade)
        {
            if (dustMat == null) return Mats.AdditiveBase;
            var m = new Material(dustMat) { mainTexture = Brush() };
            m.SetFloat("_Lift", lift); m.SetFloat("_NearFade", nearFade); m.SetFloat("_FarFade", farFade);
            return m;
        }

        ParticleSystem Make(string name, int max)
        {
            var go = new GameObject(name);
            go.transform.SetParent(transform, false);
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = ps.main;
            m.maxParticles = max; m.playOnAwake = false; m.startSpeed = 0f; m.loop = true;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            var em = ps.emission; em.enabled = false;
            var sh = ps.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            ps.Play();
            return ps;
        }

        void OnDisable() { gust = 0f; if (I == this) I = null; Shader.SetGlobalVector(WindId, Vector4.zero); }
        void OnEnable() { I = this; }

        float ribbonAcc, veilAcc;

        void Update()
        {
            var cam = Camera.main;
            if (cam == null || ribbons == null) return;
            float dt = Time.deltaTime;
            Vector3 c = cam.transform.position;
            // the wind dies away past the crest: the library's valley is still
            float here = Mathf.Clamp01((endZ - c.z) / 40f);

            // gusts: a rise, a hold, a fall
            if (gustT < 0f && Time.time > nextGust) gustT = 0f;
            if (gustT >= 0f)
            {
                gustT += dt;
                float u = gustT / gustLasts;
                gust = Mathf.Sin(Mathf.Clamp01(u) * Mathf.PI);
                gust *= gust;
                if (u >= 1f) { gustT = -1f; gust = 0f; nextGust = Time.time + gustEvery * Random.Range(0.6f, 1.5f); }
            }
            gust *= here > 0f ? 1f : 0f;

            float feet = Game.I != null && Game.I.lulu != null ? Game.I.lulu.transform.position.y : c.y - 1.5f;
            Vector3 cross = new Vector3(-windDir.z, 0f, windDir.x);
            var ep = new ParticleSystem.EmitParams();

            // Before the first wind of the game the air only drifts; after it, it blows.
            float blowing = Mathf.Lerp(0.35f, 1f, Wind.Strength);
            Shader.SetGlobalVector(WindId, new Vector4(windDir.x, windDir.z, windSpeed * 0.45f * blowing, Mathf.Lerp(groundCalm, groundGust, gust) * here * blowing));

            // ribbons: long low brush marks born upwind of what the camera sees, sliding over the ground
            ribbonAcc += Mathf.Lerp(ribbonsCalm, ribbonsGust, gust) * here * blowing * dt;
            int n = Mathf.Min(20, Mathf.FloorToInt(ribbonAcc)); ribbonAcc -= Mathf.Floor(ribbonAcc);
            Vector3 ahead = c + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * 30f;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = ahead + cross * Random.Range(-44f, 44f) - windDir * Random.Range(6f, 40f);
                float lift = Random.value; lift *= lift;
                p.y = feet + 0.25f + lift * Mathf.Lerp(1.2f, 4f, gust);
                ep.position = p;
                ep.velocity = windDir * windSpeed * Random.Range(0.5f, 0.9f) * blowing * Mathf.Lerp(1f, 1.6f, gust) + cross * Random.Range(-0.5f, 0.5f);
                ribbons.Emit(ep, 1);
            }

            // veils: slow, huge, mostly ahead of him between here and the horizon
            veilAcc += Mathf.Lerp(veilsCalm, veilsGust, gust) * here * dt;
            n = Mathf.FloorToInt(veilAcc); veilAcc -= n;
            var ev = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                Vector3 p = c + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * Random.Range(18f, 130f)
                            + cross * Random.Range(-80f, 80f) - windDir * Random.Range(10f, 40f);
                p.y = feet + Random.Range(0.5f, 11f);
                ev.position = p;
                ev.velocity = windDir * windSpeed * Random.Range(0.25f, 0.5f) * blowing * Mathf.Lerp(1f, 1.8f, gust);
                veils.Emit(ev, 1);
            }
        }
    }
}
