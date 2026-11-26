using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lulu
{
    /// <summary>
    /// The night desert's light, sky, air and mirror (chapter 5, 50_NightDesert; Docs/NIGHTDESERT_UNITY_PLAN.md), after
    /// GorgeDirector's pattern but with no time of day: it is the ending's night, fixed (the gorge's t = 1).
    /// Reads Resources/NightDesert/nightdesert_scene.json and an optional tuning file (-nd-tune "abs.json": a flat
    /// {"name": value} table, // comments allowed) that overrides the export's keys, the director's own (nd.*: Keys), any
    /// material property ("mat.&lt;material&gt;.&lt;_Prop&gt;") and any shader global ("global.&lt;_Name&gt;"); read on waking and
    /// again whenever the file changes (once a second).
    ///
    /// Always (also while the gorge is the chapter and the desert is only streamed in): the desert's own globals (_ND*:
    /// its frame, its sky colour for the air, the air). While the chapter is the night desert it owns the light, as
    /// GorgeDirector does in chapter 4: Boot's sun becomes the moon, the _Gorge* globals that Gorge.hlsl lights with are
    /// set to the ending's night (so the desert's ground and the gorge behind it are lit alike), the skybox, the fog off,
    /// the far plane, URP's shadows, its own Volume, the far white tower hidden, TimeOfDay's star particles off (the sky
    /// draws its own stars); Release() gives all of it back. It runs after GorgeDirector (2200 > 2100), so on the frame the
    /// chapter changes the gorge has let go before this takes over: no frame of the river's or TimeOfDay's light between.
    /// </summary>
    [DefaultExecutionOrder(2200)]
    public class NightDesertDirector : MonoBehaviour
    {
        public Transform root;              // the export's root: carries NightDesertAnchor's pose
        public Material skyMaterial, groundMaterial, waterMaterial, cloudMaterial;
        public Chapter5NightDesert chapter;
        /// <summary>cloud_map.exr (read/write on): R = the final ground's height, desert-local (the camera's ground, GroundY)</summary>
        public Texture2D groundMap;
        /// <summary>Hidden/Lulu/NightSandTrail (the footprints' texture: NightSandTrail)</summary>
        public Material trailMaterial;

        public static NightDesertDirector Current { get; private set; }
        public AlpineParams P { get; private set; }
        public NightDesertRoute Route { get; private set; }
        /// <summary>s along the desert's route of Lulu now (desert s; negative before its start, in the gorge's mouth).</summary>
        public float CurrentS { get; private set; } = -1000f;
        [System.NonSerialized] public bool forceOwn;
        public bool Owning => state == State.Active;

        enum State { Passive, Active }
        State state = State.Passive;
        string tunePath;
        System.DateTime tuneStamp;
        float nextLook;
        Light sun;
        Volume vol;
        ColorAdjustments color; Tonemapping tone; Bloom bloomFx;
        readonly List<Material> mats = new List<Material>();
        NightSkyCpu sky;
        GorgeReflection mirror;

        // ---------------------------------------------------------------- the director's own keys (nd.*)
        public static readonly (string name, float[] def, string doc)[] Keys =
        {
            ("nd.moon_k", new[] { 1f }, "x the moonlight (night.moon.strength, Blender W/m2: 2.5) on the desert's shaders"),
            ("nd.light_k", new[] { 1f }, "x the URP light's intensity (= strength / pi x this): Lulu"),
            ("nd.fill_k", new[] { 1f }, "x the fill light (FILL_*: from opposite the moon, low, no shadow)"),
            ("nd.sky_k", new[] { 1f }, "x the sky as light (SKY_LIGHT x the sky's own colour)"),
            ("nd.ground_k", new[] { 0.5f }, "the light from below on a face looking down: x (the moon on flat ground + the sky) x the sand's colour"),
            ("nd.shadow_distance", new[] { 600f }, "URP shadow distance while owning (m): the dunes' long moon shadows"),
            ("nd.shadow_cascades", new[] { 4f }, "URP shadow cascades (1 .. 4)"),
            ("nd.shadow_split", new[] { 0.03f, 0.1f, 0.3f }, "the 4-cascade splits (shares of the distance)"),
            ("nd.shadow_res", new[] { 4096f }, "URP main light shadow map resolution while owning"),
            ("nd.shadow_strength", new[] { 1f }, "how much the cast shadows count (0 none)"),
            ("nd.shadow_offset", new[] { 0.12f }, "m the shadow lookup moves off the surface"),
            ("nd.shadow_soft", new[] { 0.6f }, "penumbra radius (m): MOON_LIGHT_ANGLE is 14 deg, a soft moon"),
            ("nd.shadow_taps", new[] { 6f }, "taps for the penumbra (1 = one hard lookup)"),
            ("nd.exposure", new[] { 0f }, "post exposure (stops); Blender EXPOSURE 0, view transform Standard"),
            ("nd.tonemap", new[] { 0f }, "0 none (Blender's Standard), 1 Neutral, 2 ACES"),
            ("nd.bloom", new[] { 0.6f, 0.9f, 0.5f }, "STAR_GLOW: x bloom intensity, y threshold, z scatter (the soft glow round the stars, the moon, the glints; 0 = off)"),
            ("nd.camera_far", new[] { 7000f }, "the camera's far plane while owning (the ground reaches 2.6 km round the route)"),
            ("nd.hide_tower", new[] { 1f }, "hide Boot's far white tower while owning"),
            ("nd.refl", new[] { 1f }, "the lake's mirror: strength (0 = off: the water shows the sky colour only)"),
            ("nd.refl_res", new[] { 0.6f }, "its texture's size, share of the screen each way"),
            ("nd.refl_shadows", new[] { 0f }, "cast shadows in the mirror"),
            ("nd.refl_clip", new[] { 0.03f }, "m over the water under which nothing is mirrored"),
            ("nd.refl_oblique", new[] { 0f }, "the mirror's oblique near plane at the water (1 = as the gorge; 0 = off: the oblique plane ruins the depth precision for the far shore, horizontal stair-steps)"),
            ("nd.refl_msaa", new[] { 1f }, "MSAA samples of the mirror (1, 2, 4, 8). (The stair-steps in the reflection were the clouds' last march step, not aliasing: 1 is enough; 4 costs ~1 ms)"),
            ("nd.refl_blur", new[] { 1f }, "the water's roughness on the mirror: texels the 6-tap sampling spreads over (WATER_ROUGH 0.03 is a touch of blur; 0 = sharp)"),
            ("nd.mirror_from_s", new[] { 300f }, "desert s from which the mirror renders (the lake is behind the ridge before)"),
            ("nd.air_k", new[] { 1f }, "x the air on the ground and the water (FOG_*)"),
            ("nd.clouds", new[] { 1f }, "the cloud volume shown (0 = off)"),
            ("nd.lulu_shade_k", new[] { 1f }, "Lulu/Toon's shadow colour = the sky's side light x this"),
            ("nd.stars_particles", new[] { 0f }, "x TimeOfDay's star particles while owning (the sky draws the ending's stars itself)"),
            ("nd.cam_ground", new[] { 1f }, "keep the follow camera over the sand (LuluCamera.groundHeight = GroundY): 0 = off (as before 2026-11-25: it sank into the slip face)"),
            ("nd.cam_margin", new[] { 0.8f, 10f }, "x: m the camera (and the whole sightline to Lulu) keeps over the ground; y: the most it is lifted (m)"),
            ("nd.cam_rate", new[] { 10f, 2.5f }, "how fast the lift follows: x when the ground pushes up, y when it lets go (1/s; it settles back slower than it rises: no bob)"),
            ("nd.cam_frame", new[] { 12f }, "while lifted the view keeps its pitch and tips down only as far as keeps Lulu's shoulder within this many deg under the frame's centre (half the frame is 27.5)"),
            ("nd.trail", new[] { 1f }, "Lulu's steps leave marks in the sand (NightSandTrail; how they look: mat.nd_ground._NSTrail / _NSTrailLook)"),
            ("nd.trail_window", new[] { 64f, 2048f }, "the trail texture: x the square window round Lulu (m), y its texels (2048 over 64 m: 3 cm)"),
            ("nd.trail_fill", new[] { 150f }, "s the sand takes to fill a full mark back in (fading evenly: still clear at a minute, gone by this)"),
            ("nd.trail_foot", new[] { 0.12f, 0.08f, 0.1f, 0.8f }, "a footprint: x half its length, y half its width, z each foot's step off the middle (m), w its rim (0..1)"),
            ("nd.trail_dent", new[] { 1f, 0.3f, 0.6f, 0.8f }, "x the dent (0..1), y the trodden patch round it (radius m), z how trodden (0..1: ripples smoothed, glints dulled), w on a slope how much more rim downhill"),
            ("nd.slide", new[] { 20f, 34f, 1f, 6f }, "sand let go by a step on a steep face: x from (deg), y full by (deg), z amount (0 = off), w the most sliding at once (<= 8)"),
            ("nd.slide_motion", new[] { 2.6f, 2.6f, 0.4f, 1.1f }, "x its start speed down the slope (m/s, slowing to 0: it runs ahead of her, ~2 m), y its life (s), z its radius at the start, w at the end (m)"),
            ("nd.slide_streak", new[] { 0.15f, 0.5f }, "the streak it leaves in the trail: x a shallow groove (0..1 of a dent), y how smoothed (0..1)"),
            ("nd.moon_glow", new[] { 0.6f, 7f, 0.9f }, "the soft glow round the moon in the gorge's sky shader (as gorge.moon_glow at t 1): opacity, radius deg, brightness"),
        };

        float[] Def(string name) { foreach (var k in Keys) if (k.name == name) return k.def; return new[] { 0f }; }
        public float F(string name) => P.F(name, Def(name)[0]);
        public Vector4 V4Key(string name) => V4(name);
        Vector4 V4(string name) { var d = Def(name); return P.V4(name, new Vector4(d[0], d.Length > 1 ? d[1] : 0f, d.Length > 2 ? d[2] : 0f, d.Length > 3 ? d[3] : 0f)); }
        static Vector4 V(Vector3 v, float w = 1f) => new Vector4(v.x, v.y, v.z, w);
        static Color ToSrgb(Vector3 l) => new Color(Mathf.LinearToGammaSpace(Mathf.Max(l.x, 0f)), Mathf.LinearToGammaSpace(Mathf.Max(l.y, 0f)), Mathf.LinearToGammaSpace(Mathf.Max(l.z, 0f)), 1f);
        /// <summary>a desert-local Unity direction (y up) from Blender's (x, y forward, z up)</summary>
        static Vector3 FromB(Vector3 b) => new Vector3(b.x, b.z, b.y);

        public static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
                if (a[i] == name) return i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : "";
            return null;
        }

        public Vector3 ToWorld(Vector3 local) => root != null ? root.TransformPoint(local) : local;
        public Vector3 DirToWorld(Vector3 local) => root != null ? root.TransformDirection(local) : local;
        public Vector3 ToLocal(Vector3 world) => root != null ? root.InverseTransformPoint(world) : world;
        public float SOf(Vector3 world) => Route != null ? Route.Project(ToLocal(world)) : 0f;

        /// <summary>
        /// The ground's height (world y) under a world point, for the camera (LuluCamera.groundHeight): the higher of the
        /// height map (cloud_map.exr R: the final ground everywhere on the desert, 6.8 m cells, bilinear) and the floor
        /// collider straight below (layer 8: exact along the walk, and the gorge's floor in its mouth). -1e6 where neither has it.
        /// </summary>
        public float GroundY(Vector3 world)
        {
            float best = -1e6f;
            if (groundMap != null && root != null)
            {
                Vector3 l = ToLocal(world);
                var rect = P.Arr("clouds.map_texture.rect_desert_xz", new[] { -2600f, -2600f, 5200f });
                float u = (l.x - rect[0]) / rect[2], v = (l.z - rect[1]) / rect[2];
                if (u >= 0f && u <= 1f && v >= 0f && v <= 1f)
                {
                    float h = groundMap.GetPixelBilinear(u, v).r;
                    if (h > -50f) best = ToWorld(new Vector3(l.x, h, l.z)).y;
                }
            }
            if (Physics.Raycast(new Vector3(world.x, world.y + 300f, world.z), Vector3.down, out var hit, 700f, 1 << 8, QueryTriggerInteraction.Ignore))
                best = Mathf.Max(best, hit.point.y);
            return best;
        }

        // ---------------------------------------------------------------- life
        void Awake()
        {
            Current = this;
            tunePath = Arg("-nd-tune");
            CollectMaterials();
            Reload();
            var rg = new GameObject("NightDesertMirror");
            rg.transform.SetParent(transform, false);
            mirror = rg.AddComponent<GorgeReflection>();
            mirror.Configure("_NightReflTex", "_NightReflOn", true);
            var tr = gameObject.AddComponent<NightSandTrail>();
            tr.director = this; tr.material = trailMaterial;
            if (root != null)
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                    if (waterMaterial != null && r.sharedMaterial == waterMaterial) r.gameObject.layer = GorgeReflection.WaterLayer;
        }

        void OnDestroy()
        {
            Release();
            Shader.SetGlobalFloat("_NightReflOn", 0f);
            if (Current == this) Current = null;
        }

        void CollectMaterials()
        {
            mats.Clear();
            var seen = new HashSet<Material>();
            foreach (var r in gameObject.scene.GetRootGameObjects())
                foreach (var rend in r.GetComponentsInChildren<Renderer>(true))
                    foreach (var m in rend.sharedMaterials)
                        if (m != null && seen.Add(m)) mats.Add(m);
            if (skyMaterial != null && seen.Add(skyMaterial)) mats.Add(skyMaterial);
        }

        public void Reload()
        {
            P = new AlpineParams();
            var ta = Resources.Load<TextAsset>(NightDesertAnchor.JsonResource);
            if (ta != null) P.LoadJson(ta.text, false); else Debug.LogWarning("[NightDesert] the export's JSON is missing: defaults only");
            if (!string.IsNullOrEmpty(tunePath))
            {
                if (File.Exists(tunePath)) { P.LoadJson(File.ReadAllText(tunePath), true); tuneStamp = File.GetLastWriteTimeUtc(tunePath); Debug.Log($"[NightDesert] tuning {tunePath}: {P.overridden.Count} entries"); }
                else Debug.LogWarning("[NightDesert] tuning file not found: " + tunePath);
            }
            Route = new NightDesertRoute(P);
            sky = NightSkyCpu.FromJson(P);
            ApplyOverrides();
        }

        void ApplyOverrides()
        {
            int done = 0;
            foreach (var kv in P.num)
            {
                string key = kv.Key; float[] v = kv.Value;
                if (key.StartsWith("global."))
                {
                    string g = key.Substring(7);
                    if (v.Length == 1) Shader.SetGlobalFloat(g, v[0]);
                    else Shader.SetGlobalVector(g, new Vector4(v[0], v.Length > 1 ? v[1] : 0f, v.Length > 2 ? v[2] : 0f, v.Length > 3 ? v[3] : 1f));
                    done++;
                    continue;
                }
                if (!key.StartsWith("mat.")) continue;
                int dot = key.LastIndexOf('.');
                if (dot <= 4) continue;
                string mname = key.Substring(4, dot - 4), prop = key.Substring(dot + 1);
                foreach (var m in mats)
                {
                    if (mname != "*" && m.name != mname) continue;
                    if (!m.HasProperty(prop)) continue;
                    int pi = m.shader.FindPropertyIndex(prop);
                    var pt = pi >= 0 ? m.shader.GetPropertyType(pi) : ShaderPropertyType.Float;
                    if (pt == ShaderPropertyType.Color && v.Length >= 3) m.SetColor(prop, new Color(v[0], v[1], v[2], v.Length > 3 ? v[3] : 1f));
                    else if (pt == ShaderPropertyType.Vector) m.SetVector(prop, new Vector4(v[0], v.Length > 1 ? v[1] : 0f, v.Length > 2 ? v[2] : 0f, v.Length > 3 ? v[3] : 0f));
                    else m.SetFloat(prop, v[0]);
                    done++;
                }
            }
            if (done > 0) Debug.Log($"[NightDesert] {done} material / global overrides applied");
        }

        // ---------------------------------------------------------------- taking the world over, giving it back
        struct Saved
        {
            public bool valid;
            public Material skybox; public bool fog; public AmbientMode ambientMode; public Color ambient;
            public float far; public float shadowDistance; public int cascades; public Vector3 split4; public int shadowRes;
            public Quaternion sunRot; public Color sunCol; public float sunI, sunShadow; public LightShadows sunShadows;
            public List<Renderer> tower;
        }
        Saved saved;

        public void Activate()
        {
            if (state == State.Active) return;
            var g = Game.I;
            sun = g != null && g.timeOfDay != null ? g.timeOfDay.sun : RenderSettings.sun;
            var cam = Camera.main;
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            saved = new Saved
            {
                valid = true,
                skybox = RenderSettings.skybox, fog = RenderSettings.fog, ambientMode = RenderSettings.ambientMode, ambient = RenderSettings.ambientLight,
                far = cam != null ? cam.farClipPlane : 6000f,
                shadowDistance = asset != null ? asset.shadowDistance : 0f, cascades = asset != null ? asset.shadowCascadeCount : 1,
                split4 = asset != null ? asset.cascade4Split : new Vector3(0.067f, 0.2f, 0.467f),
                shadowRes = asset != null ? asset.mainLightShadowmapResolution : 4096,
                sunRot = sun != null ? sun.transform.rotation : Quaternion.identity, sunCol = sun != null ? sun.color : Color.white,
                sunI = sun != null ? sun.intensity : 1f, sunShadow = sun != null ? sun.shadowStrength : 1f, sunShadows = sun != null ? sun.shadows : LightShadows.Soft,
                tower = new List<Renderer>(),
            };
            if (g != null && g.timeOfDay != null) g.timeOfDay.external = true;
            if (F("nd.hide_tower") > 0.5f && g != null && g.tower != null)
                foreach (var r in g.tower.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; saved.tower.Add(r); }
            if (skyMaterial != null) RenderSettings.skybox = skyMaterial;
            if (cam != null) { cam.clearFlags = CameraClearFlags.Skybox; cam.farClipPlane = F("nd.camera_far"); }
            RenderSettings.fog = false;
            if (asset != null)
            {
                asset.shadowDistance = F("nd.shadow_distance");
                asset.shadowCascadeCount = Mathf.Clamp((int)F("nd.shadow_cascades"), 1, 4);
                var sp = V4("nd.shadow_split");
                asset.cascade4Split = new Vector3(sp.x, sp.y, sp.z);
                asset.mainLightShadowmapResolution = Mathf.ClosestPowerOfTwo(Mathf.Clamp((int)F("nd.shadow_res"), 512, 8192));
            }
            MakeVolume();
            if (g != null && g.cam != null && F("nd.cam_ground") > 0.5f)
            {
                var m = V4("nd.cam_margin"); var r = V4("nd.cam_rate");
                g.cam.groundHeight = GroundY;
                g.cam.collisionIgnore = root;
                var fr = V4("nd.cam_frame");
                g.cam.groundMargin = m.x; g.cam.groundMaxLift = m.y; g.cam.groundLiftUp = r.x; g.cam.groundLiftDown = r.y;
                g.cam.groundMaxBelow = fr.x;
            }
            state = State.Active;
            Debug.Log($"[NightDesert] owning the light (chapter {(g != null ? g.chapter.ToString() : "-")})");
        }

        public void Release()
        {
            if (state != State.Active) return;
            state = State.Passive;
            var g = Game.I;
            var cam = Camera.main;
            if (saved.valid)
            {
                RenderSettings.skybox = saved.skybox; RenderSettings.fog = saved.fog;
                RenderSettings.ambientMode = saved.ambientMode; RenderSettings.ambientLight = saved.ambient;
                if (cam != null) cam.farClipPlane = saved.far;
                var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (asset != null) { asset.shadowDistance = saved.shadowDistance; asset.shadowCascadeCount = saved.cascades; asset.cascade4Split = saved.split4; asset.mainLightShadowmapResolution = saved.shadowRes; }
                if (sun != null)
                {
                    sun.transform.rotation = saved.sunRot; sun.color = saved.sunCol; sun.intensity = saved.sunI;
                    sun.shadowStrength = saved.sunShadow; sun.shadows = saved.sunShadows;
                }
                if (saved.tower != null) foreach (var r in saved.tower) if (r != null) r.enabled = true;
                saved.valid = false;
            }
            if (vol != null) { Destroy(vol.gameObject); vol = null; color = null; tone = null; bloomFx = null; }
            if (mirror != null) mirror.on = false;
            if (g != null && g.cam != null) { g.cam.groundHeight = null; g.cam.collisionIgnore = null; }
            if (g != null && g.timeOfDay != null) { g.timeOfDay.external = false; g.timeOfDay.ApplyNow(); }
            Debug.Log("[NightDesert] released the light");
        }

        void MakeVolume()
        {
            if (vol != null) return;
            var go = new GameObject("NightDesertVolume");
            go.transform.SetParent(transform, false);
            vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 61;
            var prof = ScriptableObject.CreateInstance<VolumeProfile>();
            tone = prof.Add<Tonemapping>(true);
            bloomFx = prof.Add<Bloom>(true);
            color = prof.Add<ColorAdjustments>(true);
            var vig = prof.Add<Vignette>(true); vig.intensity.Override(0f);
            var dof = prof.Add<DepthOfField>(true); dof.mode.Override(DepthOfFieldMode.Off);
            vol.sharedProfile = prof;
        }

        Material starMat;
        void SetStars(float k)
        {
            var g = Game.I;
            if (starMat == null && g != null && g.timeOfDay != null)
            {
                var st = g.timeOfDay.transform.Find("Stars");
                var r = st != null ? st.GetComponent<Renderer>() : null;
                if (r != null) starMat = r.sharedMaterial;
            }
            if (starMat != null && starMat.HasProperty("_Intensity")) starMat.SetFloat("_Intensity", k);
        }

        // ---------------------------------------------------------------- every frame
        void LateUpdate()
        {
            if (!string.IsNullOrEmpty(tunePath) && Time.unscaledTime > nextLook)
            {
                nextLook = Time.unscaledTime + 1f;
                if (File.Exists(tunePath) && File.GetLastWriteTimeUtc(tunePath) != tuneStamp) Reload();
            }
            var g = Game.I;
            bool want = forceOwn || (g != null && g.chapter == Lulu.Chapter.NightDesert);
            if (want && state != State.Active) Activate();
            else if (!want && state == State.Active) Release();
            if (g != null && g.lulu != null && Route != null) CurrentS = SOf(g.lulu.transform.position);
            Apply();
        }

        static readonly int WorldToLocalId = Shader.PropertyToID("_NDWorldToLocal");

        /// <summary>The desert's own globals always; the light, the sky and the post while owning.</summary>
        public void Apply()
        {
            if (P == null) return;
            // ---- always: the desert's frame, the sky's colour (for the air), the air, the water's height
            Shader.SetGlobalMatrix(WorldToLocalId, root != null ? root.worldToLocalMatrix : Matrix4x4.identity);
            Vector3 Lin(string k, Vector3 def) => P.V3(k + ".linear", def);
            Shader.SetGlobalVector("_NDSkyTop", V(sky.top));
            Shader.SetGlobalVector("_NDSkyHor", V(sky.hor));
            Shader.SetGlobalVector("_NDSkyLeft", V(sky.left, sky.leftAmount));
            Shader.SetGlobalVector("_NDSkyGlow", V(sky.glow, sky.glowSharp));
            Shader.SetGlobalVector("_NDSkyLow", V(sky.low, sky.lowHeight));
            Shader.SetGlobalVector("_NDSkyBand", V(Lin("sky.SKY_BAND", Vector3.zero), P.F("sky.SKY_BAND_CLOUD", 0.6f)));
            Shader.SetGlobalVector("_NDSkyNebula", V(Lin("sky.SKY_NEBULA", Vector3.zero), P.F("sky.SKY_NEBULA_SCALE", 1.7f)));
            Shader.SetGlobalVector("_NDSkyK", new Vector4(sky.glowHeight, sky.zenithDark, sky.moonAz, P.F("moon.MOON_EL", 16.6f)));
            Shader.SetGlobalVector("_NDStarBand", new Vector4(sky.bandAz, sky.bandTilt, sky.bandWidth, 0f));
            Shader.SetGlobalVector("_NDAir", new Vector4(P.F("air.FOG_START", 300f), P.F("air.FOG_DIST", 1100f), P.F("air.FOG_BRIGHT", 1.15f), P.F("air.FOG_LOW", 0.5f)));
            Shader.SetGlobalVector("_NDAir2", new Vector4(P.F("air.FOG_BASE", 2f), P.F("air.FOG_HEIGHT", 40f), P.F("air.WATER_FOG", 0f), F("nd.air_k")));
            float waterY = ToWorld(new Vector3(0f, P.F("lake.water_y", 0f), 0f)).y;
            Shader.SetGlobalFloat("_NDWaterY", waterY);
            if (cloudMaterial != null && cloudMaterial.HasProperty("_On")) cloudMaterial.SetFloat("_On", F("nd.clouds"));
            if (state != State.Active) return;

            // ---- the moon as the key light (Blender: a sun lamp from the moon; strengths W/m2 -> / pi = a white face's radiance)
            Vector3 toMoon = DirToWorld(P.V3("night.moon.to_light", new Vector3(0.359f, 0.2857f, 0.8885f))).normalized;
            Vector3 moonCol = P.V3("night.moon.colour.linear", new Vector3(0.6f, 0.74f, 1f));
            float moonS = P.F("night.moon.strength", 2.5f) * F("nd.moon_k");
            Vector3 keyLin = moonCol * (moonS / Mathf.PI);
            Shader.SetGlobalVector("_GorgeSunDir", new Vector4(toMoon.x, toMoon.y, toMoon.z, 0f));
            Shader.SetGlobalVector("_GorgeSunCol", V(keyLin));
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-toMoon);
                sun.color = ToSrgb(moonCol);
                sun.intensity = moonS / Mathf.PI * F("nd.light_k");
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = 1f;
            }
            Vector3 fillTo = DirToWorld(P.V3("night.fill.to_light", new Vector3(-0.37f, 0.139f, -0.92f))).normalized;
            Vector3 fillC = P.V3("night.fill.colour.linear", new Vector3(0.45f, 0.52f, 1f)) * (P.F("night.fill.strength", 0.4f) / Mathf.PI * F("nd.fill_k"));
            Shader.SetGlobalVector("_GorgeFillDir", V(fillTo, 0f));
            Shader.SetGlobalVector("_GorgeFillCol", V(fillC));
            Shader.SetGlobalVector("_GorgeNightKeyDir", new Vector4(0f, 1f, 0f, 0f));
            Shader.SetGlobalVector("_GorgeNightKeyCol", Vector4.zero);

            // ---- the sky as Gorge.hlsl sees it (GZSky: the gorge behind, Lulu, the night air of the gorge's shaders)
            Shader.SetGlobalVector("_GorgeSkyTop", V(sky.top));
            Shader.SetGlobalVector("_GorgeSkyHor", V(sky.hor));
            Shader.SetGlobalVector("_GorgeSkyGlow", new Vector4(0f, 0f, 0f, 6f));
            Shader.SetGlobalVector("_GorgeSkyGlowDir", new Vector4(0f, 0f, 1f, 0.35f));
            Shader.SetGlobalVector("_GorgeSkyNight", new Vector4(1f, sky.zenithDark, sky.leftAmount, 0.7f));
            Shader.SetGlobalVector("_GorgeSkyLeft", V(sky.left));
            Shader.SetGlobalVector("_GorgeSkyLeftDir", V(DirToWorld(Vector3.left), 0f));
            Shader.SetGlobalVector("_GorgeSkyLow", V(sky.low, sky.lowHeight));
            Shader.SetGlobalVector("_GorgeSkyNGlow", V(sky.glow, sky.glowSharp));
            Shader.SetGlobalVector("_GorgeMoonDir", new Vector4(toMoon.x, toMoon.y, toMoon.z, 1f));
            Shader.SetGlobalVector("_GorgeMoonK", new Vector4(P.F("moon.MOON_RADIUS", 1f) * Mathf.Deg2Rad, P.F("moon.MOON_BRIGHT", 6f), P.F("moon.MOON_CUT_OFFSET", 0.45f), P.F("moon.MOON_CUT_SIZE", 0.95f)));
            Shader.SetGlobalVector("_GorgeMoonCol", V(P.V3("moon.MOON_COLOUR.linear", new Vector3(1f, 0.96f, 0.83f))));
            var mg = V4("nd.moon_glow");
            Vector4 mgc = new Vector4(Mathf.GammaToLinearSpace(0.62f), Mathf.GammaToLinearSpace(0.72f), 1f, 0f) * (mg.x * mg.z);
            mgc.w = Mathf.Max(mg.y, 0.1f) * Mathf.Deg2Rad;
            Shader.SetGlobalVector("_GorgeMoonGlow", mgc);

            // ---- the sky as light: the cosine-weighted mean of the sky over a face's hemisphere (Blender's world light)
            Vector3 slc = P.V3("night.sky_light.colour_multiplier_linear", new Vector3(0.353f, 0.424f, 1f)) * P.F("night.sky_light.strength", 1.9f) * F("nd.sky_k");
            Vector3 up = Vector3.Scale(sky.Irradiance(new Vector3(0f, 0f, 1f)), slc);     // (Blender's frame: z up)
            Vector3 side = Vector3.zero;
            for (int k = 0; k < 4; k++) side += sky.Irradiance(new Vector3(Mathf.Sin(k * Mathf.PI * 0.5f), Mathf.Cos(k * Mathf.PI * 0.5f), 0f));
            side = Vector3.Scale(side * 0.25f, slc);
            Vector3 sand = P.V3("sand.GROUND_COLOUR.linear", new Vector3(0.06f, 0.069f, 0.19f));
            float moonOnFlat = moonS / Mathf.PI * Mathf.Max(toMoon.y, 0f);
            Vector3 down = Vector3.Scale(sand, moonCol * moonOnFlat + up) * F("nd.ground_k");
            Shader.SetGlobalVector("_GorgeSkyUp", V(up)); Shader.SetGlobalVector("_GorgeSkySide", V(side)); Shader.SetGlobalVector("_GorgeSkyDown", V(down));
            Shader.SetGlobalVector("_GorgeAmbientK", new Vector4(1f, 1f, 1f, 1f));
            Shader.SetGlobalVector("_GorgeBounce", new Vector4(0f, 0f, 0f, 25f));
            Shader.SetGlobalVector("_GorgeShadow", new Vector4(F("nd.shadow_strength"), F("nd.shadow_offset"), F("nd.shadow_soft"), Mathf.Clamp(F("nd.shadow_taps"), 1f, 16f)));

            // ---- the air (Gorge.hlsl: the night branch; the desert's own shaders use _NDAir)
            var cam = Camera.main;
            float camY = cam != null ? cam.transform.position.y : 0f;
            Shader.SetGlobalVector("_GorgeHazeA", new Vector4(60f, 320f, 0f, 0f));
            Shader.SetGlobalVector("_GorgeHazeB", new Vector4(45f, 3f, camY - 5f, 1f));
            Shader.SetGlobalVector("_GorgeHazeSun", new Vector4(0f, 1f, 0f, 1f));
            Shader.SetGlobalVector("_GorgeNightAir", new Vector4(P.F("air.FOG_START", 300f), P.F("air.FOG_DIST", 1100f), P.F("air.FOG_BRIGHT", 1.15f), 0f));
            Shader.SetGlobalVector("_GorgeLayers", new Vector4(0f, 1f, 1f, 0f));
            Shader.SetGlobalVector("_GorgeNightWater", new Vector4(1f, 0f, 0f, 0f));
            Shader.SetGlobalVector("_GorgeNight", new Vector4(1f, 1f, 1f, 1f));

            // ---- the post
            if (color != null)
            {
                int tm = (int)F("nd.tonemap");
                tone.mode.Override(tm == 1 ? TonemappingMode.Neutral : tm == 2 ? TonemappingMode.ACES : TonemappingMode.None);
                var bl = V4("nd.bloom");
                bloomFx.intensity.Override(bl.x);
                bloomFx.threshold.Override(bl.y);
                bloomFx.scatter.Override(Mathf.Clamp01(bl.z));
                color.postExposure.Override(F("nd.exposure"));
                vol.weight = 1f;
            }
            if (PostFX.I != null) PostFX.I.glare = 0f;
            Shader.SetGlobalFloat("_LuluPainterly", 0f);
            RenderSettings.fog = false;
            RenderSettings.ambientMode = AmbientMode.Flat;
            Color shade = ToSrgb(side * F("nd.lulu_shade_k"));
            RenderSettings.ambientLight = shade;
            Shader.SetGlobalColor("_LuluShadeColor", shade);
            Shader.SetGlobalVector("_LuluAerial", V(sky.hor, 0f));
            Shader.SetGlobalVector("_LuluSunDir", new Vector4(toMoon.x, toMoon.y, toMoon.z, 0f));
            if (cam != null) cam.backgroundColor = ToSrgb(sky.hor);
            SetStars(F("nd.stars_particles"));

            // ---- the lake's mirror: only once the lake can be seen
            if (mirror != null)
            {
                mirror.strength = F("nd.refl");
                mirror.on = mirror.strength > 0.001f && (forceOwn || CurrentS >= F("nd.mirror_from_s"));
                mirror.resolution = Mathf.Clamp(F("nd.refl_res"), 0.2f, 1f);
                mirror.shadows = F("nd.refl_shadows") > 0.5f;
                mirror.clipAbove = F("nd.refl_clip");
                mirror.waterY = waterY;
                mirror.oblique = F("nd.refl_oblique") > 0.5f;
                mirror.msaa = Mathf.RoundToInt(F("nd.refl_msaa"));
                Shader.SetGlobalFloat("_NightReflBlur", F("nd.refl_blur"));
            }
        }

        // ---------------------------------------------------------------- -ndshot: the Blender cameras
        /// <summary>The export's seven cameras (shots.*) plus handover_fwd / handover_back: at the seam (the walk where it
        /// crosses the gorge's last floor row), 2.2 m over the ground, looking on along the walk / back into the gorge.</summary>
        public static readonly string[] Stations = { "start", "mid1", "mid2", "crest", "descent", "lake", "back", "handover_fwd", "handover_back" };

        /// <summary>-ndshot "abs dir" [-ndshot-only crest,lake] [-ndshot-size 960x576] [-nd-tune "abs.json"] [-ndperf]: called by GameFlow
        /// once 40_Gorge and 50_NightDesert are in and the chapter is the night desert. Shoots, writes done.txt, quits.</summary>
        public IEnumerator Shots(string dir, string only)
        {
            Directory.CreateDirectory(dir);
            var onlySet = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            var g = Game.I;
            forceOwn = true;
            var gd = GorgeDirector.Current;
            if (gd != null) gd.forcedT = 1f;          // the gorge behind at its night (its cards are hidden by NightDesertSeam)
            var log = new StringBuilder();
            var all = new List<float>();
            string seq = Arg("-ndshot-seq");
            if (!string.IsNullOrEmpty(seq))
            {
                yield return Seq(dir, seq, log);
                WriteDone(dir, log, all);
                yield return null;
                Application.Quit();
                yield break;
            }
            // Blender's frames have no Lulu, no fireflies
            if (g.lulu != null) foreach (var r in g.lulu.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            if (g.swarm != null) foreach (var r in g.swarm.GetComponentsInChildren<Renderer>(true)) r.enabled = false;
            CamPose pose = default;
            g.cam.SetOverride(() => pose, 0f);
            bool perf = Arg("-ndperf") != null;
            Vector3[] walk = chapter != null ? chapter.walk : null;
            foreach (var name in Stations)
            {
                if (onlySet != null && !onlySet.Contains(name) && !(name.StartsWith("handover") && onlySet.Contains("handover"))) continue;
                Reload();
                if (name.StartsWith("handover"))
                {
                    if (walk == null || walk.Length < 4) { log.Append(name).Append(": no walk\n"); continue; }
                    // where the walk crosses the seam (gorge-local z seam_gorge_z)
                    var pl = new Polyline(walk);
                    float seamS = 0f;
                    float seamZ = P.F("anchor.seam_gorge_z", 680.84f);
                    for (float sw = 0f; sw < pl.Length; sw += 1f)
                    {
                        Vector3 gl = gd != null && gd.root != null ? gd.root.InverseTransformPoint(pl.At(sw)) : pl.At(sw);
                        if (gl.z >= seamZ) { seamS = sw; break; }
                    }
                    Vector3 at = pl.At(seamS), dirW = pl.Direction(seamS);
                    if (name == "handover_back") dirW = -dirW;
                    Vector3 eye = at + Vector3.up * 2.2f;
                    pose = new CamPose(eye, Quaternion.LookRotation(Quaternion.AngleAxis(-4f, Vector3.Cross(Vector3.up, dirW)) * dirW, Vector3.up), P.F("shots.start.vfov_deg", 48.46f));
                    g.lulu.Teleport(at - dirW * 30f, 0f);
                }
                else
                {
                    string k = "shots." + name + ".";
                    if (!P.Has(k + "pos")) { log.Append(name).Append(": no camera in the JSON\n"); continue; }
                    var q = P.V4(k + "rot", new Vector4(0, 0, 0, 1));
                    pose = new CamPose(ToWorld(P.V3(k + "pos", Vector3.zero)), root.rotation * new Quaternion(q.x, q.y, q.z, q.w), P.F(k + "vfov_deg", 48.46f));
                    // Lulu (hidden) stands under the camera so the route's s and the mirror's switch are those of the shot
                    g.lulu.Teleport(ToWorld(P.V3(k + "pos", Vector3.zero)) - Vector3.up * 2.2f, 0f);
                }
                g.lulu.Attach(null, MoveMode.Locked);
                for (int f = 0; f < 25; f++) yield return null;
                var ft = new List<float>();
                for (int f = 0; f < 40; f++) { yield return null; ft.Add(Time.unscaledDeltaTime); }
                all.AddRange(ft);
                yield return new WaitForEndOfFrame();
                string file = Path.Combine(dir, name + ".png");
                ScreenCapture.CaptureScreenshot(file);
                yield return null; yield return null; yield return null;
                float ms = Avg(ft) * 1000f;
                log.Append(name).Append(": ").Append(ms.ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms/frame, desert s ")
                   .Append(CurrentS.ToString("0", CultureInfo.InvariantCulture)).Append(", camera ").Append(pose.pos).Append(" fov ")
                   .Append(pose.fov.ToString("0.0", CultureInfo.InvariantCulture)).Append('\n');
                Debug.Log($"[NightDesert] shot {file} {ms:0.0} ms");
                if (perf) yield return Perf(name, log);
            }
            WriteDone(dir, log, all);
            yield return null;
            Application.Quit();
        }

        void WriteDone(string dir, StringBuilder log, List<float> all)
        {
            if (all.Count > 0) log.Append("average ").Append((Avg(all) * 1000f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms/frame at ").Append(Screen.width).Append('x').Append(Screen.height).Append('\n');
            log.Append("tuning: ").Append(string.IsNullOrEmpty(tunePath) ? "(none)" : tunePath).Append('\n');
            foreach (var o in P.overridden) log.Append("  ").Append(o).Append('\n');
            File.WriteAllText(Path.Combine(dir, "done.txt"), log.ToString());
            Debug.Log("[NightDesert] shots done\n" + log);
        }

        // ---------------------------------------------------------------- -ndshot-seq: Lulu walks, the real follow camera
        /// <summary>The walk's stretches for -ndshot-seq (desert s from .. to, or walk s for "seam"; a shot every `every` m).
        /// down: over the crest and down the 36 deg slip face to the lake (the crest's held view comes in by itself: the chapter
        /// runs); up: the 22.9 deg climb to the crest; seam: out of the gorge's mouth over the seam.</summary>
        /// flat / steep: the sand answering the walk (NightSandTrail): the camera turned yawOff deg from behind her and pitched
        /// down `pitch` deg, so it looks back at the marks she leaves; then she stops and `hold` more shots, `holdEvery` s apart
        /// (the marks staying, the slides fading, the wind's drift moving).
        static readonly (string name, bool walkS, float from, float to, float every, float yawOff, float pitch, bool runChapter, int hold, float holdEvery)[] Seqs =
        {
            ("down", false, 318f, 399f, 4f, 0f, float.NaN, true, 0, 0f),
            ("up", false, 262f, 334f, 4f, 0f, float.NaN, false, 0, 0f),
            ("seam", true, 2f, 70f, 4f, 0f, float.NaN, false, 0, 0f),
            ("flat", false, 150f, 158f, 1f, 150f, 28f, false, 4, 3f),
            ("steep", false, 352f, 359f, 1f, 70f, 24f, false, 4, 0.7f),
        };

        /// <summary>-ndshot-seq down|up|seam [-ndshot-every m]: Lulu (shown) put on the walk and walked along it at her walking
        /// speed by the chapter's own script (Chapter5NightDesert runs: the crest view is its own), the follow camera turned
        /// along the walk as a player's mouse would; a shot every few metres. Every frame logs the camera's clearance over the
        /// ground (GroundY, whether or not the camera uses it) and that of the near plane's lower corners; done.txt has the
        /// lowest, each shot's and the frame times.</summary>
        IEnumerator Seq(string dir, string name, StringBuilder log)
        {
            var g = Game.I;
            int si = System.Array.FindIndex(Seqs, x => x.name == name);
            Vector3[] walk = chapter != null ? chapter.walk : null;
            if (si < 0 || walk == null || walk.Length < 4) { log.Append("seq ").Append(name).Append(": unknown or no walk\n"); yield break; }
            var sq = Seqs[si];
            string every = Arg("-ndshot-every");
            float step = sq.every;
            if (!string.IsNullOrEmpty(every)) float.TryParse(every, NumberStyles.Float, CultureInfo.InvariantCulture, out step);
            var pl = new Polyline(walk);
            float WalkSOfDesert(float ds) { for (float sw = 0f; sw < pl.Length; sw += 0.5f) if (SOf(pl.At(sw)) >= ds) return sw; return pl.Length; }
            float w0 = sq.walkS ? sq.from : WalkSOfDesert(sq.from), w1 = sq.walkS ? sq.to : WalkSOfDesert(sq.to);
            Vector3 d0 = pl.Direction(w0);
            g.lulu.Teleport(pl.At(w0) + Vector3.up * 0.4f, Quaternion.LookRotation(d0).eulerAngles.y);
            g.cam.SnapBehind();
            g.cam.LookAlong(d0);
            if (!float.IsNaN(sq.pitch)) g.cam.pitch = sq.pitch;
            if (sq.yawOff != 0f) g.cam.yaw = Quaternion.LookRotation(d0).eulerAngles.y + sq.yawOff;
            for (int f = 0; f < 40; f++) { g.lulu.WalkTo(g.lulu.transform.position, 0f); yield return null; }
            // (its Run: the crest's view at desert s crestS; begun once CurrentS is that of where she now stands)
            if (chapter != null && sq.runChapter) chapter.Begin();
            yield return null;
            log.Append("seq ").Append(name).Append(": walk s ").Append(w0.ToString("0")).Append(" .. ").Append(w1.ToString("0"))
               .Append(", a shot every ").Append(step.ToString("0.0", CultureInfo.InvariantCulture)).Append(" m, camera kept over the ground: ")
               .Append(g.cam.groundHeight != null ? "on" : "OFF").Append('\n');
            float next = w0, minCam = 1e6f, minNear = 1e6f, maxJump = 0f; string minAt = "", nearAt = "", jumpAt = "";
            int idx = 0, frames = 0;
            Vector3 prevCam = g.cam.transform.position;
            var ft = new List<float>();
            float speed = g.lulu.walkSpeed * g.lulu.speedScale;
            while (true)
            {
                Vector3 lp = g.lulu.transform.position;
                float ws = pl.Project(lp);
                if (ws >= w1) break;
                g.lulu.WalkTo(pl.At(Mathf.Min(ws + 4f, pl.Length)), speed);
                // a player's mouse: the camera eases round to look along the walk
                Vector3 ahead = pl.Direction(Mathf.Min(ws + 3f, pl.Length));
                float want = Quaternion.LookRotation(ahead).eulerAngles.y + sq.yawOff;
                g.cam.yaw = Mathf.LerpAngle(g.cam.yaw, want, 1f - Mathf.Exp(-Time.deltaTime * 1.5f));
                if (!float.IsNaN(sq.pitch)) g.cam.pitch = sq.pitch;
                yield return null;
                frames++;
                ft.Add(Time.unscaledDeltaTime);
                // the clearance this frame (after the camera's LateUpdate)
                var c = g.cam.Cam;
                Vector3 cp = c.transform.position;
                float cl = cp.y - GroundY(cp);
                if (cl < minCam) { minCam = cl; minAt = $"walk s {ws:0}, desert s {CurrentS:0}"; }
                var corners = new Vector3[4];
                c.CalculateFrustumCorners(new Rect(0, 0, 1, 1), c.nearClipPlane, Camera.MonoOrStereoscopicEye.Mono, corners);
                foreach (var k in new[] { 0, 3 })
                {
                    Vector3 w = c.transform.TransformPoint(corners[k]);
                    float nc = w.y - GroundY(w);
                    if (nc < minNear) { minNear = nc; nearAt = $"walk s {ws:0}, desert s {CurrentS:0}"; }
                }
                if (frames > 2)
                {
                    float v = (cp - prevCam).magnitude;      // (per frame: the frame times around a screenshot are not real)
                    if (v > maxJump) { maxJump = v; jumpAt = $"walk s {ws:0.0}, desert s {CurrentS:0.0}, lift {g.cam.LastGroundLift:0.00}, override {g.cam.OverrideWeight:0.00}"; }
                }
                prevCam = cp;
                if (ws >= next)
                {
                    next += step;
                    yield return new WaitForEndOfFrame();
                    string file = Path.Combine(dir, $"{name}_{idx:00}.png");
                    ScreenCapture.CaptureScreenshot(file);
                    float h = GroundY(cp);
                    log.Append($"  {name}_{idx:00}: walk s {ws:0.0}, desert s {CurrentS:0.0}, lulu y {lp.y:0.00}, camera {cp} over the ground {cl:0.00} m (ground {h:0.00}), lift {g.cam.LastGroundLift:0.00}, beat {(chapter != null ? chapter.Beat : "-")}, override {g.cam.OverrideWeight:0.00}\n");
                    idx++;
                }
            }
            var trail = GetComponent<NightSandTrail>();
            if (trail != null) log.Append("  trail: ").Append(trail.Probe()).Append('\n');
            // she stops; the view holds on what she left
            for (int h = 0; h < sq.hold; h++)
            {
                float t0 = Time.time;
                while (Time.time - t0 < sq.holdEvery) { g.lulu.WalkTo(g.lulu.transform.position, 0f); yield return null; ft.Add(Time.unscaledDeltaTime); }
                yield return new WaitForEndOfFrame();
                string file = Path.Combine(dir, $"{name}_{idx:00}.png");
                ScreenCapture.CaptureScreenshot(file);
                log.Append($"  {name}_{idx:00}: held {(h + 1) * sq.holdEvery:0.0} s after she stopped\n");
                idx++;
            }
            float avg = Avg(ft) * 1000f;
            log.Append($"seq {name}: {idx} shots, {frames} frames, avg {avg:0.0} ms/frame\n");
            log.Append($"  lowest camera over the ground: {minCam:0.00} m ({minAt})\n");
            log.Append($"  lowest near-plane lower corner over the ground: {minNear:0.00} m ({nearAt})\n");
            log.Append($"  the camera's biggest move in one frame: {maxJump:0.000} m (Lulu walks {speed:0.0} m/s, {speed * Avg(ft):0.000} m a frame) at {jumpAt}\n");
            Debug.Log($"[NightDesert] seq {name} done: {idx} shots, lowest camera {minCam:0.00} m");
        }

        /// <summary>-ndperf: at each station, the frame time with one thing off at a time (60 frames each).</summary>
        IEnumerator Perf(string name, StringBuilder log)
        {
            var variants = new (string label, System.Action on, System.Action off)[]
            {
                ("no clouds", () => P.num["nd.clouds"] = new[] { 0f }, () => P.num.Remove("nd.clouds")),
                ("no mirror", () => P.num["nd.refl"] = new[] { 0f }, () => P.num.Remove("nd.refl")),
                ("no shadows", () => P.num["nd.shadow_strength"] = new[] { 0f }, () => P.num.Remove("nd.shadow_strength")),
                ("no gorge", () => SetGorge(false), () => SetGorge(true)),
            };
            foreach (var (label, on, off) in variants)
            {
                on();
                for (int f = 0; f < 20; f++) yield return null;
                float sum = 0f;
                for (int f = 0; f < 60; f++) { yield return null; sum += Time.unscaledDeltaTime; }
                off();
                log.Append("  perf ").Append(name).Append(" | ").Append(label).Append(": ").Append((sum / 60f * 1000f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms\n");
            }
            for (int f = 0; f < 10; f++) yield return null;
        }

        static void SetGorge(bool on)
        {
            var gd = GorgeDirector.Current;
            if (gd != null && gd.root != null) gd.root.gameObject.SetActive(on);
        }

        static float Avg(List<float> l) { if (l.Count == 0) return 0f; float s = 0; foreach (var x in l) s += x; return s / l.Count; }
    }
}
