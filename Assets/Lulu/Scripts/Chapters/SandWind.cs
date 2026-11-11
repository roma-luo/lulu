using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The wasteland's air in motion (Roma, 2026-11-11: "有一点沙尘暴，有一点雾"). Three things, all in the air's own
    /// colour so the frame stays one gold:
    ///   · sand streaming low over the ground: thin stretched streaks racing across the wind;
    ///   · veils: very large, very faint soft shapes of dust drifting through at walking height and above, so the
    ///     distance is not a still gradient but something that moves and thickens;
    ///   · gusts: every so often the wind rises for a few seconds; the streaks multiply, the veils thicken, and
    ///     the air itself closes in (TimeOfDay.gust), then it lets go.
    /// It follows the camera, so it is wherever he is, and it only runs while he is on the wasteland.
    /// </summary>
    public class SandWind : MonoBehaviour
    {
        [Tooltip("Lulu/Dust material (made by SceneBuilder, so the shader is in the build).")]
        public Material dustMat;
        [Tooltip("Where the wind blows to.")]
        public Vector3 windDir = new Vector3(1f, 0f, -0.35f);
        public float windSpeed = 11f;
        [Tooltip("Streaks per second in a lull, and at the height of a gust.")]
        public float streaksCalm = 140f, streaksGust = 900f;
        [Tooltip("Veils per second in a lull, and at the height of a gust.")]
        public float veilsCalm = 1.6f, veilsGust = 7f;
        [Tooltip("Seconds between gusts, roughly, and how long one lasts.")]
        public float gustEvery = 16f, gustLasts = 6f;
        [Tooltip("The wasteland ends here (the crest and the way down): beyond, the wind dies away.")]
        public float endZ = 330f;

        [Range(0, 1)] public float gust;        // 0 a lull, 1 the height of a gust (read by TimeOfDay)
        public static SandWind I { get; private set; }

        ParticleSystem streaks, veils;
        float nextGust, gustT = -1f;

        void Awake()
        {
            I = this;
            windDir.y = 0f; windDir.Normalize();
            streaks = Make("SandStreaks", 4000);
            var m = streaks.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(1.2f, 2.4f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.09f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.28f), new Color(1f, 1f, 1f, 0.6f));
            var r = streaks.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.09f; r.lengthScale = 1f;
            r.sharedMaterial = Mat(0.55f, 1.2f, 70f);

            veils = Make("DustVeils", 220);
            m = veils.main;
            m.startLifetime = new ParticleSystem.MinMaxCurve(9f, 15f);
            m.startSize = new ParticleSystem.MinMaxCurve(14f, 34f);
            m.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.05f), new Color(1f, 1f, 1f, 0.13f));
            m.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            r = veils.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Billboard;
            r.sharedMaterial = Mat(0.18f, 9f, 170f);
            // a veil swells in and thins out: no popping
            var col = veils.colorOverLifetime; col.enabled = true;
            var g = new Gradient();
            g.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                      new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.3f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            nextGust = 9f;
        }

        Material Mat(float lift, float nearFade, float farFade)
        {
            if (dustMat == null) return Mats.AdditiveBase;
            var m = new Material(dustMat) { mainTexture = Mats.Glow };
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

        void OnDisable() { gust = 0f; if (I == this) I = null; }
        void OnEnable() { I = this; }

        float streakAcc, veilAcc;

        void Update()
        {
            var cam = Camera.main;
            if (cam == null || streaks == null) return;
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

            // streaks: born upwind of what the camera sees, hugging the ground, a few lifted higher in a gust
            streakAcc += Mathf.Lerp(streaksCalm, streaksGust, gust) * here * dt;
            int n = Mathf.Min(120, Mathf.FloorToInt(streakAcc)); streakAcc -= Mathf.Floor(streakAcc);
            Vector3 ahead = c + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * 22f;
            for (int i = 0; i < n; i++)
            {
                Vector3 p = ahead + cross * Random.Range(-34f, 34f) - windDir * Random.Range(4f, 30f);
                float lift = Random.value; lift *= lift;
                p.y = feet + 0.05f + lift * Mathf.Lerp(0.9f, 3.2f, gust) + Random.Range(-0.6f, 0.6f) * 0.3f;
                ep.position = p;
                ep.velocity = windDir * windSpeed * Random.Range(0.7f, 1.4f) * Mathf.Lerp(1f, 1.6f, gust) + new Vector3(0f, Random.Range(-0.2f, 0.5f), 0f) + cross * Random.Range(-0.8f, 0.8f);
                streaks.Emit(ep, 1);
            }

            // veils: slow, huge, mostly ahead of him between here and the horizon
            veilAcc += Mathf.Lerp(veilsCalm, veilsGust, gust) * here * dt;
            n = Mathf.FloorToInt(veilAcc); veilAcc -= n;
            var ev = new ParticleSystem.EmitParams();
            for (int i = 0; i < n; i++)
            {
                Vector3 p = c + Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up).normalized * Random.Range(18f, 120f)
                            + cross * Random.Range(-70f, 70f) - windDir * Random.Range(10f, 40f);
                p.y = feet + Random.Range(0.5f, 9f);
                ev.position = p;
                ev.velocity = windDir * windSpeed * Random.Range(0.25f, 0.5f) * Mathf.Lerp(1f, 1.8f, gust);
                veils.Emit(ev, 1);
            }
        }
    }
}
