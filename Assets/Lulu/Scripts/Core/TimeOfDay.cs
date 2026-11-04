using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Dawn → morning → noon → dusk → night across the one take (plan 02, "time of day").
    /// Chapters set `goal`; the sky eases there. 0 dawn, 0.25 morning, 0.45 noon, 0.7 dusk, 0.9 night,
    /// 1.0 before dawn and 1.1 dawn again (the epilogue's last shot).
    /// </summary>
    public class TimeOfDay : MonoBehaviour
    {
        public Light sun;
        [Range(0, 1.1f)] public float progress;
        [Range(0, 1.1f)] public float goal;
        public float easeSpeed = 0.02f;

        struct Key { public float t, elev, azim, sunI; public Color sun, amb, fog, sky; public float fogD; }
        static readonly Key[] keys =
        {
            new Key { t = 0.00f, elev = 4f,  azim = 15f,  sunI = 0.6f, sun = new Color(1f, 0.62f, 0.42f), amb = new Color(0.35f, 0.36f, 0.42f), fog = new Color(0.62f, 0.6f, 0.62f), sky = new Color(0.75f, 0.6f, 0.55f), fogD = 0.004f },
            new Key { t = 0.25f, elev = 28f, azim = 30f,  sunI = 1.0f, sun = new Color(1f, 0.92f, 0.8f),  amb = new Color(0.5f, 0.53f, 0.56f),  fog = new Color(0.78f, 0.82f, 0.85f), sky = new Color(0.55f, 0.7f, 0.85f), fogD = 0.0025f },
            new Key { t = 0.45f, elev = 62f, azim = 40f,  sunI = 1.25f, sun = new Color(1f, 0.97f, 0.9f), amb = new Color(0.58f, 0.6f, 0.62f),  fog = new Color(0.82f, 0.88f, 0.92f), sky = new Color(0.45f, 0.65f, 0.9f), fogD = 0.0018f },
            new Key { t = 0.70f, elev = 6f,  azim = 300f, sunI = 0.7f, sun = new Color(1f, 0.5f, 0.3f),   amb = new Color(0.32f, 0.27f, 0.3f),  fog = new Color(0.55f, 0.4f, 0.38f), sky = new Color(0.8f, 0.45f, 0.35f), fogD = 0.003f },
            new Key { t = 0.90f, elev = -12f, azim = 290f, sunI = 0.12f, sun = new Color(0.5f, 0.6f, 1f), amb = new Color(0.07f, 0.08f, 0.14f), fog = new Color(0.05f, 0.06f, 0.1f), sky = new Color(0.02f, 0.03f, 0.08f), fogD = 0.002f },
            new Key { t = 1.00f, elev = -6f, azim = 10f, sunI = 0.2f, sun = new Color(0.8f, 0.6f, 0.7f), amb = new Color(0.15f, 0.15f, 0.22f), fog = new Color(0.25f, 0.24f, 0.3f), sky = new Color(0.3f, 0.25f, 0.35f), fogD = 0.003f },   // just before dawn (epilogue)
            new Key { t = 1.10f, elev = 4f,  azim = 15f,  sunI = 0.6f, sun = new Color(1f, 0.62f, 0.42f), amb = new Color(0.35f, 0.36f, 0.42f), fog = new Color(0.62f, 0.6f, 0.62f), sky = new Color(0.75f, 0.6f, 0.55f), fogD = 0.004f },   // dawn again
        };

        public void SetGoal(float g, bool snap = false) { goal = g; if (snap) { progress = g; Apply(); } }

        void Start() { Apply(); }

        void Update()
        {
            progress = Mathf.MoveTowards(progress, goal, Time.deltaTime * easeSpeed);
            Apply();
        }

        void Apply()
        {
            int i = 0;
            while (i < keys.Length - 2 && progress > keys[i + 1].t) i++;
            var a = keys[i]; var b = keys[i + 1];
            float u = Mathf.InverseLerp(a.t, b.t, progress);
            float elev = Mathf.Lerp(a.elev, b.elev, u);
            float azim = Mathf.LerpAngle(a.azim, b.azim, u);
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.Euler(Mathf.Max(elev, 2f), azim, 0);
                sun.color = Color.Lerp(a.sun, b.sun, u);
                sun.intensity = Mathf.Lerp(a.sunI, b.sunI, u);
            }
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = Color.Lerp(a.amb, b.amb, u);
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(a.fog, b.fog, u);
            RenderSettings.fogDensity = Mathf.Lerp(a.fogD, b.fogD, u) * 0.35f;
            var sky = RenderSettings.skybox;
            Color skyC = Color.Lerp(a.sky, b.sky, u);
            if (sky != null)
            {
                if (sky.HasProperty("_SkyTint")) sky.SetColor("_SkyTint", skyC);
                if (sky.HasProperty("_GroundColor")) sky.SetColor("_GroundColor", skyC * 0.5f);
                if (sky.HasProperty("_Exposure")) sky.SetFloat("_Exposure", Mathf.Lerp(0.15f, 1.3f, Mathf.InverseLerp(-12f, 40f, elev)));
            }
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = skyC;
        }
    }
}
