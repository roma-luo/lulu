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

        // One key per moment of the day, in the colours of Docs/art/STYLE.md §4.
        //   elev, azim: where the light comes from. azim is the way the light TRAVELS (0 = towards the tower), so
        //     about 180 means the sun stands over the tower and everything is seen against the light (the dawn and
        //     the dusk: Lulu's silhouette in front of the brightest thing in the frame, STYLE §1).
        //   sun: the lit colour. shade: what a shadow looks like: the sky pushed towards blue-violet, never grey
        //     (STYLE §2); only the night is allowed near-black.
        //   hor, zen: the sky at the horizon and overhead. The fog is always the horizon's colour (STYLE §3).
        //   fogD: how soon the distance melts into it. disc: is the sun's disc in the sky.
        struct Key { public float t, elev, azim, sunI, fogD, disc; public Color sun, shade, hor, zen; }
        static Color C(float r, float g, float b) => new Color(r, g, b);
        static readonly Key[] keys =
        {
            // The wasteland (target: Docs/art/reference/target_desert.png): ONE colour, pale gold, from the sand to the
            // top of the sky. The sky overhead is the same gold a step deeper, not blue; shadows are the same gold
            // deeper and warmer, not violet; the air is thick, so a dune three hundred metres off is nearly sky.
            // (It was gold below and light blue above with violet-grey shadows: three colour families in one frame.)
            // Before sunrise (Roma's brief for scene 1, 2026-11-12, reference dessert/1.jpg): no sun and no sunlight
            // yet, the whole sky still blue. The light is the sky's own, cool and low; the land is deep blue-teal
            // under a pale sky with slate cloud. This is what the player walks into.
            // (first try, run dawn1: light 0.75 of (0.50, 0.74, 0.95) and air at 0.0034 made the land a pale grey-teal;
            // the reference's land is the darkest, most saturated thing in the frame.)
            new Key { t = 0.00f, elev = 7f, azim = 184f, sunI = 0.6f, fogD = 0.0020f, disc = 0f, sun = C(0.30f, 0.52f, 0.74f), shade = C(0.15f, 0.25f, 0.40f), hor = C(0.70f, 0.79f, 0.89f), zen = C(0.40f, 0.52f, 0.72f) },
            // First light: between the blue and the peach the land goes through violet, not through grey (run dawn4:
            // blue light fading straight into peach light made the far sand a dull grey-beige half way).
            new Key { t = 0.018f, elev = 6f, azim = 184f, sunI = 0.8f, fogD = 0.0024f, disc = 0.35f, sun = C(0.72f, 0.52f, 0.76f), shade = C(0.22f, 0.24f, 0.46f), hor = C(0.88f, 0.76f, 0.82f), zen = C(0.42f, 0.50f, 0.76f) },
            // The sun comes up behind the tower: the horizon turns peach while the sky overhead is still blue.
            new Key { t = 0.035f, elev = 6f, azim = 184f, sunI = 1.15f, fogD = 0.0030f, disc = 1f, sun = C(1.00f, 0.70f, 0.50f), shade = C(0.34f, 0.34f, 0.54f), hor = C(0.98f, 0.78f, 0.66f), zen = C(0.48f, 0.57f, 0.82f) },
            // And by the crest it is the gold morning (the look Roma passed on 2026-11-11).
            new Key { t = 0.07f, elev = 10f, azim = 184f, sunI = 1.15f, fogD = 0.0042f, disc = 1f, sun = C(1.00f, 0.95f, 0.80f), shade = C(0.66f, 0.54f, 0.38f), hor = C(0.97f, 0.92f, 0.74f), zen = C(0.93f, 0.86f, 0.64f) },
            // morning at the library: warm white walls, a light blue outside the dome, shadows a pale cyan
            new Key { t = 0.25f, elev = 34f, azim = 152f, sunI = 1.15f, fogD = 0.0022f, disc = 1f, sun = C(1.00f, 0.96f, 0.86f), shade = C(0.60f, 0.72f, 0.78f), hor = C(0.86f, 0.92f, 0.95f), zen = C(0.44f, 0.68f, 0.93f) },
            // noon on the river: yellow-green leaves, blue-green water, shadows a deep teal
            new Key { t = 0.45f, elev = 66f, azim = 160f, sunI = 1.25f, fogD = 0.0019f, disc = 1f, sun = C(1.00f, 0.98f, 0.90f), shade = C(0.34f, 0.54f, 0.54f), hor = C(0.82f, 0.93f, 0.94f), zen = C(0.34f, 0.62f, 0.94f) },
            // arriving at the white disc: still blue sky and white cloud, shadows a pale blue-violet
            new Key { t = 0.52f, elev = 52f, azim = 205f, sunI = 1.02f, fogD = 0.0016f, disc = 1f, sun = C(1.00f, 0.98f, 0.94f), shade = C(0.66f, 0.70f, 0.88f), hor = C(0.86f, 0.92f, 0.98f), zen = C(0.38f, 0.60f, 0.93f) },
            // dusk in the hall: everything drains towards a pale violet-grey
            new Key { t = 0.70f, elev = 9f,  azim = 232f, sunI = 0.80f, fogD = 0.0028f, disc = 1f, sun = C(0.96f, 0.80f, 0.76f), shade = C(0.50f, 0.48f, 0.64f), hor = C(0.76f, 0.70f, 0.78f), zen = C(0.46f, 0.45f, 0.62f) },
            // night on the tower: deep blue-teal mist, only silhouettes, the one place near-black is allowed
            new Key { t = 0.90f, elev = 38f, azim = 215f, sunI = 0.30f, fogD = 0.0024f, disc = 0f, sun = C(0.50f, 0.66f, 0.95f), shade = C(0.045f, 0.065f, 0.10f), hor = C(0.07f, 0.13f, 0.19f), zen = C(0.015f, 0.03f, 0.075f) },
            // the hour before dawn (the epilogue's flight back)
            new Key { t = 1.00f, elev = 20f, azim = 200f, sunI = 0.40f, fogD = 0.0030f, disc = 0f, sun = C(0.70f, 0.66f, 0.82f), shade = C(0.16f, 0.16f, 0.25f), hor = C(0.40f, 0.36f, 0.44f), zen = C(0.10f, 0.11f, 0.20f) },
            // dawn again: the first key
            new Key { t = 1.10f, elev = 10f, azim = 184f, sunI = 1.15f, fogD = 0.0042f, disc = 1f, sun = C(1.00f, 0.95f, 0.80f), shade = C(0.66f, 0.54f, 0.38f), hor = C(0.97f, 0.92f, 0.74f), zen = C(0.93f, 0.86f, 0.64f) },
        };

        static readonly int ShadeId = Shader.PropertyToID("_LuluShadeColor"), SkyId = Shader.PropertyToID("_LuluSkyColor"),
            MistId = Shader.PropertyToID("_LuluMist"), SunDirId = Shader.PropertyToID("_LuluSunDir");

        /// <summary>The colours right now, for anything that wants to match the sky (water, particles).</summary>
        public Color Horizon { get; private set; }
        public Color Zenith { get; private set; }
        public Color Shade { get; private set; }

        public void SetGoal(float g, bool snap = false) { goal = g; if (snap) { progress = g; if (!external) Apply(); } }

        /// <summary>Another script owns the sky, the sun, the fog and the painterly globals (the alpine lab,
        /// AlpineDirector): this one then does nothing at all. Off everywhere else.</summary>
        [System.NonSerialized] public bool external;

        /// <summary>Apply the current goal at once (the alpine chapter 1 hands the sky back: AlpineDirector.Release).</summary>
        public void ApplyNow() { if (!external) Apply(); }

        void Start()
        {
            // test only, like -chapter (never on a menu): -canopy-sky A|B|C picks the sky seen under the lotus
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
                if (a[i] == "-canopy-sky")
                {
                    string v = a[i + 1].ToUpperInvariant();
                    if (v == "A") canopySky = 0; else if (v == "B") canopySky = 1; else if (v == "C") canopySky = 2;
                    canopySkyAll = v == "ABC";          // the autopilot shoots every frame with all three (Autopilot.Shot)
                }
            // (the stars are made even while another script owns the sky: it hands it back later, AlpineDirector)
            MakeStars();
            if (!external) Apply();
        }

        /// <summary>The sky seen under the lotus at the horizon / overhead, by canopySky (A, B, C); `open` is the open sky's.</summary>
        Color CanopySkyHorizon(Color open) => canopySky == 1 ? canopySkyPaleHorizon : canopySky == 2 ? Muted(open) : canopyGlare;
        Color CanopySkyZenith(Color open) => canopySky == 1 ? canopySkyPaleZenith : canopySky == 2 ? Muted(open) : canopyZenith;
        Color Muted(Color c)
        {
            float g = c.grayscale;
            return Color.Lerp(new Color(g, g, g), c, canopySkyBlueSaturation) * canopySkyBlueValue;
        }

        // ---- the night sky: stars that come out as the sun goes under (chapter 5, the summit, the epilogue) ----
        ParticleSystem stars;
        Material starMat;
        ParticleSystem.Particle[] starBuf;
        const float StarDistance = 4000f;

        void MakeStars()
        {
            var go = new GameObject("Stars");
            go.transform.SetParent(transform, false);
            stars = go.AddComponent<ParticleSystem>();
            stars.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = stars.main;
            main.maxParticles = 700; main.startLifetime = 100000f; main.startSpeed = 0f; main.playOnAwake = false;
            main.simulationSpace = ParticleSystemSimulationSpace.Local; main.simulationSpeed = 0.0001f;
            var em = stars.emission; em.enabled = false;
            var sh = stars.shape; sh.enabled = false;
            var r = go.GetComponent<ParticleSystemRenderer>();
            starMat = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow, name = "Stars" };
            if (starMat.HasProperty("_NearFade")) starMat.SetFloat("_NearFade", 0.01f);
            if (starMat.HasProperty("_Intensity")) starMat.SetFloat("_Intensity", 0f);     // none until Apply says so
            r.sharedMaterial = starMat;
            r.maxParticleSize = 0.02f;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            var rnd = new System.Random(21);
            starBuf = new ParticleSystem.Particle[700];
            for (int i = 0; i < starBuf.Length; i++)
            {
                // the upper sky only, thinning towards the horizon where the fog is
                float y = Mathf.Pow((float)rnd.NextDouble(), 0.7f) * 0.95f + 0.04f;
                float a = (float)rnd.NextDouble() * Mathf.PI * 2f, rad = Mathf.Sqrt(1f - y * y);
                float mag = Mathf.Pow((float)rnd.NextDouble(), 3f);                    // a few bright, most faint
                starBuf[i].position = new Vector3(Mathf.Cos(a) * rad, y, Mathf.Sin(a) * rad) * StarDistance;
                starBuf[i].startSize = Mathf.Lerp(10f, 34f, mag);
                float warm = (float)rnd.NextDouble();
                starBuf[i].startColor = (Color32)(Color.Lerp(new Color(0.75f, 0.85f, 1f), new Color(1f, 0.92f, 0.8f), warm) * Mathf.Lerp(0.35f, 1f, mag));
                starBuf[i].startLifetime = starBuf[i].remainingLifetime = 100000f;
            }
            stars.SetParticles(starBuf, starBuf.Length);
            stars.Play();
        }

        void LateUpdate()
        {
            if (stars == null) return;
            var cam = Camera.main;
            if (cam != null) stars.transform.position = cam.transform.position;      // the sky does not come closer
        }

        void Update()
        {
            if (external) return;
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
            Color sunC = Color.Lerp(a.sun, b.sun, u), shade = Color.Lerp(a.shade, b.shade, u);
            Color hor = Color.Lerp(a.hor, b.hor, u), zen = Color.Lerp(a.zen, b.zen, u);
            float disc = Mathf.Lerp(a.disc, b.disc, u);
            // Down in the sunken hall, under the dome, the daylight does not reach: the sun is cut to a third and the
            // shadows deepen, so the white robots stand out of a dusk instead of dissolving in a pale haze, and the
            // lights down there are the brightest things (run m3f: the hall read as "empty", the narrative wants
            // it heavy). It follows how deep he is, so it comes on as he walks down the steps and lifts as he climbs.
            float deep = 0f;
            if (Game.I != null && Game.I.lulu != null)
            {
                Vector3 lp = Game.I.lulu.transform.position;
                Vector3 off = lp - World.TowerAxis; off.y = 0f;
                if (off.magnitude < World.HallRadius + 6f) deep = Mathf.InverseLerp(World.DiscY - 1f, World.DiscY - 9f, lp.y);
            }
            indoors = Application.isPlaying ? Mathf.MoveTowards(indoors, deep, Time.deltaTime * 0.25f) : 0f;
            shade *= Mathf.Lerp(1f, hallShade, indoors);
            // under the lotus roof the shade is deep: the leaves take the sky's fill light as well as the sun
            // (the reference scene's darks are a quarter of its lights)
            shade *= Mathf.Lerp(1f, canopyShade, underCanopy);
            // The library is a building: inside it he is out of the open sky's light. The shade is deeper and the
            // air is dusty and gold, so the far end of a corridor is paler than the near end, and the light that
            // comes in through the dome and the doors is the brightest thing (Docs/art/LOOK_STUDY.md, rule 1).
            float inside = 0f;
            if (Game.I != null && Game.I.lulu != null)
            {
                Vector3 lp = Game.I.lulu.transform.position;
                if (lp.z > 404f && lp.z < 462f && Mathf.Abs(lp.x) < 42f) inside = 1f;
            }
            underRoof = Application.isPlaying ? Mathf.MoveTowards(underRoof, inside, Time.deltaTime * 0.5f) : 0f;
            shade *= Mathf.Lerp(1f, roofShade, underRoof);
            Horizon = hor; Zenith = zen; Shade = shade;
            Quaternion light = Quaternion.Euler(Mathf.Max(elev, 2f), azim, 0);
            if (sun != null)
            {
                sun.transform.rotation = light;
                sun.color = sunC;
                sun.intensity = Mathf.Lerp(a.sunI, b.sunI, u) * Mathf.Lerp(1f, hallSun, indoors);
                // before the sun is up nothing throws a shadow: the light is the whole sky's
                sun.shadowStrength = progress < 0.035f ? Mathf.SmoothStep(0f, 1f, progress / 0.035f) : 1f;
            }
            // How blue the hour is: 1 before sunrise, 0 once the land is gold. The sand's shaded side is tinted
            // by it (the sand material's own shade colour is the gold morning's), and so is the painted sky.
            float blue = Mathf.Clamp01(1f - progress / 0.07f);
            Color groundTint = progress <= 0.018f ? Color.Lerp(groundBlue, groundFirst, progress / 0.018f)
                : progress <= 0.035f ? Color.Lerp(groundFirst, groundRise, (progress - 0.018f) / 0.017f)
                : Color.Lerp(groundRise, Color.white, Mathf.Clamp01((progress - 0.035f) / 0.035f));
            Shader.SetGlobalColor(GroundTintId, groundTint);
            // (run dawn3: seen at a shallow angle the sand went a quarter of the way to the pale sky colour, as it
            // should in the gold haze; before sunrise that turned the deep blue land grey)
            Shader.SetGlobalFloat(GroundHazeId, Mathf.Lerp(1f, 0.15f, blue));
            Shader.SetGlobalFloat(PainterlyId, painterly);
            // the river's brush is smaller (the Blender river's Kuwahara is size 3, Docs/RIVER_PORT_PLAN.md); 0 = the
            // material's own radius, which is what every other place keeps
            Shader.SetGlobalFloat(PainterlyRadiusId, underCanopy > 0.001f ? Mathf.Lerp(painterlyRadius, canopyPainterlyRadius, underCanopy) : 0f);
            // the old PBR models (Eva's characters) are lit by the ambient; give them the same shadow colour
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
            RenderSettings.ambientLight = shade;
            RenderSettings.fog = true;
            RenderSettings.fogMode = FogMode.ExponentialSquared;
            RenderSettings.fogColor = Color.Lerp(hor, canopyAir, underCanopy);   // the distance melts into the horizon (under the lotus, into its air)
            RenderSettings.fogDensity = Mathf.Lerp(a.fogD, b.fogD, u);

            // the toon shader's world: shadow colour, sky colour, the low ground mist (it lies about his feet,
            // wherever he is: on the slope, in the hall's bowl, on the stair)
            Shader.SetGlobalColor(ShadeId, shade);
            Shader.SetGlobalColor(SkyId, zen);
            float feet = Game.I != null && Game.I.lulu != null ? Game.I.lulu.transform.position.y : 0f;
            Shader.SetGlobalVector(MistId, new Vector4(feet + 0.6f, mistStrength * (1f - 0.8f * indoors) * (1f - underCanopy), 1f / 7f, Mathf.Lerp(airStartsAt, canopyAirStartsAt, underCanopy)));

            // The air (Docs/art/LOOK_STUDY.md): with distance everything goes towards the horizon's colour, and
            // towards the sun the air glows with the sun's colour. Under the lotus roof the air is close and green-
            // gold, so the stream ahead melts into light within a few tens of metres.
            float open = 1f - underCanopy;
            Color air = Color.Lerp(canopyAir, hor, open);
            float density = Mathf.Lerp(canopyAirDensity, Mathf.Lerp(a.fogD, b.fogD, u) * airDensityScale, open);
            air = Color.Lerp(air, roofAir, underRoof);
            density = Mathf.Lerp(density, roofAirDensity, underRoof);
            // Down in the concert hall the air is a deep violet dusk: the far rows of robots sink into it, the
            // near ones stand pale against it, and the light in the middle is the only bright thing. It was the
            // horizon's pale haze, and the whole hall was one lavender grey with nothing dark in it (NOTES pass 8:
            // "the narrative wants oppressive, this is empty").
            air = Color.Lerp(air, hallAir, indoors);
            density = Mathf.Lerp(density, hallAirDensity, indoors);
            // a gust of blown sand closes the distance in for a few seconds (SandWind)
            if (SandWind.I != null) density *= 1f + 0.9f * SandWind.I.gust;
            // Looking into the low morning sun dazzles (Roma, 2026-11-11: the light goes straight into his eyes, the
            // player sees a sun too bright to look at). The more the camera faces the sun at dawn, the more the
            // picture blooms and lifts (PostFX.glare).
            if (PostFX.I != null)
            {
                var eye = Camera.main;
                float low = Mathf.Clamp01(1f - progress / 0.2f) + Mathf.Clamp01((progress - 1.0f) / 0.1f);
                float facing = eye != null ? Mathf.Clamp01(Vector3.Dot(eye.transform.forward, -(light * Vector3.forward))) : 0f;
                PostFX.I.glare = Mathf.MoveTowards(PostFX.I.glare, Mathf.Pow(facing, 3f) * low * disc, Time.deltaTime * 0.8f);
            }
            // (vectors are not colour-converted on the way to the shader: hand it linear values)
            Color airL = air.linear;
            Shader.SetGlobalVector(AerialId, new Vector4(airL.r, airL.g, airL.b, density));
            Color glowL = Color.Lerp(air, Color.Lerp(sunC, Color.white, 0.25f), 0.75f).linear;
            // (under the lotus the air does not glow towards the sun: the Blender river's air is one deep green)
            Shader.SetGlobalVector(AerialSunId, new Vector4(glowL.r, glowL.g, glowL.b, sunGlow * disc * (1f - underCanopy)));
            Vector3 toSun = -(light * Vector3.forward);
            Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, disc));

            var sky = RenderSettings.skybox;
            if (sky != null && sky.HasProperty("_Horizon"))
            {
                // Under the lotus roof the gaps between the leaves do not show a blue sky: they show light, the pale
                // yellow-green glare of sun through leaves (the top of the reference frame). A blue patch up there
                // is the coolest, sharpest thing in a warm green picture and pulls the eye out of it.
                // (2026-11-14, the Blender river: the sky the camera sees under the lotus is a deep forest green,
                // SKY_CAM, a little lighter overhead; the far leaves melt into it)
                // (2026-11-14, Roma: "天空的颜色为什么是绿色？" Three skies to compare, chosen by the test-only command
                // line -canopy-sky A|B|C (canopySky): A this deep green, B the pale blue-green white the Blender sky was
                // before it was darkened, C the open sky's own blue and cloud, a little muted. Only the sky the camera sees.)
                Color glare = CanopySkyHorizon(hor), zenith = CanopySkyZenith(zen);
                sky.SetColor("_Horizon", Color.Lerp(hor, glare, underCanopy));
                sky.SetColor("_Zenith", Color.Lerp(zen, zenith, underCanopy));
                // the disc and its glow are warm from the first moment they show: the light before sunrise is the
                // sky's blue, and a disc in that colour was a pale blue ball on the horizon (run dawn4)
                sky.SetColor("_SunColor", progress < 0.035f ? keys[2].sun : sunC);
                // clouds: a few at dawn, heaped high round the white disc at noon (LULU-tower.jpg), gone by night.
                // Lit side: white warmed by the sun; shaded side: between the horizon and the shadow colour.
                float clouds = Mathf.Max(0f, CloudCurve(progress));
                float cloudCut = canopySky == 2 ? 0f : underCanopy;       // C keeps the open sky's clouds under the lotus
                sky.SetFloat("_Clouds", clouds * (1f - cloudCut));
                sky.SetColor("_CloudColor", Color.Lerp(Color.white, sunC, 0.35f) * Mathf.Lerp(0.25f, 1f, disc));
                // At dawn the clouds are haze with a shape: soft-edged, a breath lighter and a breath deeper than the
                // sky (the target picture's cloud bank). By mid-morning they are the crisp painted heaps again.
                float dawn = Mathf.Clamp01(1f - progress / 0.2f) + Mathf.Clamp01((progress - 1.0f) / 0.1f);
                sky.SetFloat("_Clouds", clouds * (1f - cloudCut) * (1f - dawn));      // the heaped clouds belong to the later hours
                sky.SetColor("_CloudShade", Color.Lerp(hor, shade, Mathf.Lerp(0.45f, 0.16f, dawn)));
                if (dawn > 0f) sky.SetColor("_CloudColor", Color.Lerp(Color.Lerp(Color.white, sunC, 0.35f) * Mathf.Lerp(0.25f, 1f, disc), Color.Lerp(hor, Color.white, 0.45f), dawn));
                if (sky.HasProperty("_CloudSoft")) sky.SetFloat("_CloudSoft", Mathf.Lerp(0.04f, 0.16f, dawn));
                // the morning's own sky: long bands of thin cloud low over the horizon, and a sun too bright to look at
                if (sky.HasProperty("_Streaks")) sky.SetFloat("_Streaks", dawn);
                if (sky.HasProperty("_SunBoost")) sky.SetFloat("_SunBoost", Mathf.Lerp(1.6f, 7f, dawn));
                if (sky.HasProperty("_Halo")) sky.SetFloat("_Halo", dawn);
                // The painted sky of scene 1: flat patches of cloud in three tones, and the far ranges of hills.
                // Before sunrise the cloud is slate against a pale sky; in the gold morning its tones are the
                // sky's own gold a step lighter and a step deeper. The hills are the shadow colour seen through
                // a lot of air. Both belong to the wasteland and are gone by the library.
                float wasteland = Mathf.Clamp01(1f - (progress - 0.09f) / 0.1f) + Mathf.Clamp01((progress - 1.0f) / 0.1f);
                if (sky.HasProperty("_Paint")) sky.SetFloat("_Paint", wasteland * (1f - underCanopy));
                if (sky.HasProperty("_Hills")) sky.SetFloat("_Hills", wasteland * (1f - underCanopy));
                if (sky.HasProperty("_HillColor")) sky.SetColor("_HillColor", Color.Lerp(shade, hor, Mathf.Lerp(0.5f, 0.12f, blue)));
                if (blue > 0f)
                {
                    sky.SetColor("_CloudShade", Color.Lerp(sky.GetColor("_CloudShade"), Color.Lerp(zen, shade, 0.4f), blue));
                    sky.SetColor("_CloudColor", Color.Lerp(sky.GetColor("_CloudColor"), Color.Lerp(hor, Color.white, 0.82f), blue));
                    if (sky.HasProperty("_Streaks")) sky.SetFloat("_Streaks", dawn * (1f - blue));
                }
            }
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = Color.Lerp(hor, CanopySkyHorizon(hor), underCanopy);
            // stars: none by day, all of them at night
            if (starMat != null && starMat.HasProperty("_Intensity"))
                starMat.SetFloat("_Intensity", 1.8f * Mathf.SmoothStep(0f, 1f, 1f - disc) * Mathf.Clamp01((progress - 0.6f) / 0.1f));   // the blue hour before sunrise has no sun either, and no stars
        }

        /// <summary>How much cloud stands on the horizon at each moment of the day (0..1).</summary>
        static float CloudCurve(float t)
        {
            for (int i = 0; i < CloudT.Length - 1; i++)
                if (t <= CloudT[i + 1]) return Mathf.Lerp(CloudC[i], CloudC[i + 1], Mathf.InverseLerp(CloudT[i], CloudT[i + 1], t));
            return CloudC[CloudC.Length - 1];
        }

        // dawn 0.18 · morning 0.3 · river noon 0.35 · the white disc 0.85 · dusk 0.5 · night 0.1 · dawn again 0.18
        static readonly float[] CloudT = { 0f, 0.25f, 0.45f, 0.52f, 0.7f, 0.9f, 1.0f, 1.1f };
        static readonly float[] CloudC = { 0.18f, 0.3f, 0.35f, 0.85f, 0.5f, 0.1f, 0.12f, 0.18f };

        static readonly int GroundTintId = Shader.PropertyToID("_LuluGroundTint"), PainterlyId = Shader.PropertyToID("_LuluPainterly"), GroundHazeId = Shader.PropertyToID("_LuluGroundHaze"),
            PainterlyRadiusId = Shader.PropertyToID("_LuluPainterlyRadius");
        [Tooltip("Before sunrise the sand's shaded side is multiplied by this (a deep blue-teal land).")]
        public Color groundBlue = new Color(0.10f, 0.22f, 0.40f);
        [Tooltip("At first light: violet.")]
        public Color groundFirst = new Color(0.34f, 0.30f, 0.62f);
        [Tooltip("At sunrise: the shaded sand is violet under a peach light.")]
        public Color groundRise = new Color(0.86f, 0.66f, 0.86f);      // (0.46, 0.44, 0.70) under a peach light mixed to a dull brown (run dawn2)
        [Tooltip("How strongly the whole picture is repainted as flat brush marks (Lulu/Painterly). 0 = off.")]
        [Range(0, 1)] public float painterly = 1f;
        [Tooltip("How thick the mist lying on the ground is (0 = none).")]
        [Range(0, 1)] public float mistStrength = 0.28f;
        [Tooltip("The air thickens with distance this many times faster than Unity's own fog (which stays thin).")]
        public float airDensityScale = 1.6f;
        [Tooltip("The air starts this many metres from the eye: nearer than that, things keep their full darks.")]
        public float airStartsAt = 14f;
        [Tooltip("How strongly the air glows towards the sun.")]
        [Range(0, 1)] public float sunGlow = 0.75f;
        [Tooltip("0 in the open, 1 under the lotus roof. Set every frame by RiverLife.")]
        [Range(0, 1)] public float underCanopy;
        [Tooltip("0 outside, 1 inside the library. Set by itself from where he is.")]
        [Range(0, 1)] public float underRoof;
        [Tooltip("Inside the library the shadow colour is multiplied by this.")]
        [Range(0, 1)] public float roofShade = 0.62f;
        [Tooltip("The air inside the library: dust in warm light.")]
        public Color roofAir = new Color(0.98f, 0.90f, 0.72f);
        [Tooltip("How fast that air thickens (per metre).")]
        public float roofAirDensity = 0.011f;                 // 0.016 washed the shelves six metres away to a pale grey (NOTES pass 8)
        [Tooltip("Under the lotus roof the shadow colour is multiplied by this.")]
        [Range(0, 1)] public float canopyShade = 0.42f;      // 0.6 left the near leaves a mid green; the reference's are near black-green
        // The air and the sky under the lotus are the Blender river's (Tools/blender/river/scene_layers.py, LOOK block
        // AIR_COLOUR, AIR, SKY_CAM; Docs/RIVER_PORT_PLAN.md, 2026-11-14): one deep forest green the distance goes into,
        // and a sky of the same green, a little lighter overhead. Everything here acts only as far as underCanopy says,
        // so no other chapter changes.
        [Tooltip("The colour of the air under the lotus roof (AIR_COLOUR, as on screen).")]
        public Color canopyAir = new Color(0.10f, 0.34f, 0.27f);       // (was a pale blue-green 0.66, 0.88, 0.84 before the Blender river)
        [Tooltip("The sky seen under the lotus, at the horizon (SKY_CAM[0]).")]
        public Color canopyGlare = new Color(0.08f, 0.30f, 0.23f);     // (was a pale warm pink 1.0, 0.90, 0.88: light through the gaps)
        [Tooltip("The sky seen under the lotus, overhead (SKY_CAM[1]).")]
        public Color canopyZenith = new Color(0.10f, 0.35f, 0.28f);
        [Tooltip("Which sky shows under the lotus: 0 = A, the deep green above; 1 = B, pale blue-green white; 2 = C, the open sky muted (the default, Roma's choice). -canopy-sky A|B|C overrides it (test only).")]
        public int canopySky = 2;           // C, Roma 2026-11-14 (of the three-sky comparison); -canopy-sky A gives the deep green back
        [System.NonSerialized] public bool canopySkyAll;      // -canopy-sky ABC: the autopilot shoots each frame with A, B and C
        [Tooltip("B: the sky under the lotus at the horizon (the Blender sky before it was darkened).")]
        public Color canopySkyPaleHorizon = new Color(0.80f, 0.93f, 0.91f);
        [Tooltip("B: overhead.")]
        public Color canopySkyPaleZenith = new Color(0.92f, 0.98f, 0.95f);
        [Tooltip("C: how much of the open sky's saturation stays under the lotus (1 = all).")]
        [Range(0, 1)] public float canopySkyBlueSaturation = 0.8f;
        [Tooltip("C: the open sky's value under the lotus (1 = as bright; the river has no tonemapping, so it would be brighter than elsewhere).")]
        [Range(0, 1)] public float canopySkyBlueValue = 0.9f;
        [Tooltip("How fast that air thickens (per metre). The Blender river's mist (10 m, 90 m, quadratic) x 0.6 is about 0.007.")]
        public float canopyAirDensity = 0.007f;               // (was 0.014; 0.02 greyed the middle distance, NOTES pass 7)
        [Tooltip("Under the lotus the air starts this many metres from the eye (the Blender mist starts at 10).")]
        public float canopyAirStartsAt = 10f;
        [Tooltip("The painterly brush everywhere else (keep equal to Painterly.mat's _Radius).")]
        public float painterlyRadius = 4.5f;
        [Tooltip("The painterly brush under the lotus (the Blender river's Kuwahara is size 3).")]
        public float canopyPainterlyRadius = 3f;
        static readonly int AerialId = Shader.PropertyToID("_LuluAerial"), AerialSunId = Shader.PropertyToID("_LuluAerialSun");
        [Tooltip("How far down in the hall he is: 0 in the open, 1 on the hall floor. Set by itself.")]
        [Range(0, 1)] public float indoors;
        [Tooltip("On the hall floor the sun is multiplied by this.")]
        [Range(0, 1)] public float hallSun = 0.12f;
        [Tooltip("On the hall floor the shadow colour is multiplied by this.")]
        [Range(0, 1)] public float hallShade = 0.28f;          // 0.42 left the hall a mid lavender grey: no darks at all
        [Tooltip("The air down in the hall: a deep violet dusk.")]
        public Color hallAir = new Color(0.17f, 0.15f, 0.30f);
        [Tooltip("How fast that air thickens (per metre).")]
        public float hallAirDensity = 0.013f;
    }
}
