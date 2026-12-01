using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// The alpine meadow lab (91_AlpineLab; Docs/ALPINE_UNITY.md): the Blender picture of chapter 1's new meadow, carried
    /// into Unity. Reads Resources/Alpine/alpine_scene.json (from blender_desert/unity_export) and an optional tuning file
    /// (-alpine-tune "abs.json", flat {"name": value}), and every frame sets the Alpine shaders' globals, the sun, the
    /// sky and the post-processing from them, cross-faded by `dawn` (0 day .. 1 dawn; T toggles it).
    /// Command line (the build LuluLab.exe goes straight into this scene when one of the first three is given):
    ///   -alpine                         walk it (WASD + mouse, T day/dawn)
    ///   -alpineshots "abs dir"          shoot every JSON camera to dir/time_name.png, write done.txt, quit
    ///   -alpinewalk "abs dir" -alpine-n 8   N points along the route, eye 1.6 m, four directions each
    ///   -alpine-time day|dawn|0.5       -alpine-only start,edge       -alpine-size 1600x900
    ///   -alpine-tune "abs.json"         overrides; -alpine-dump "abs.txt" writes every name read (with its value)
    /// The TimeOfDay of the core rig is told to stand aside (TimeOfDay.external), so nothing else repaints the sky.
    /// </summary>
    /// <remarks>
    /// Chapter 1 (10_Wasteland, chapterMode): the same director is the chapter's ENVIRONMENT only. It does not set the
    /// chapter, place Lulu or run any flow (Chapter1Wasteland does). While chapter 1 (or the title before it) runs it
    /// owns the globals: TimeOfDay.external, the skybox, ambient, fog, the camera's near / far, URP's shadow distance,
    /// its Volume, the Kuwahara globals, the Boot tower (hidden: the meadow has its own), the follow camera (laid on
    /// LuluCamera.basePoseOverride, so the story's SetOverride / SetFocus / extraDistance still work on top).
    /// Everything is recorded on entry and put back by Release() (the jump into the clouds, or the scene unloading).
    /// In the epilogue (10_Wasteland loaded again by chapter 5) it sleeps with the meadow hidden and wakes while the
    /// camera is over the meadow (the meteor's last leg and the last shot), and sleeps again when it leaves.
    /// </remarks>
    [DefaultExecutionOrder(500)]
    public class AlpineDirector : MonoBehaviour
    {
        public const string SceneName = "91_AlpineLab";

        [Range(0, 1)] public float dawn;
        public float dawnTarget;
        public AlpineFlora flora;
        public Material skyMaterial;
        public Transform staticRoot;

        [Header("Chapter 1 (10_Wasteland)")]
        [Tooltip("True in 10_Wasteland: the chapter's environment, not the lab")] public bool chapterMode;
        public AlpineBloom bloom;
        [Tooltip("What Release(hide) hides: the meadow (static, collider, chapter-1 props). Not the chapter's script.")]
        public GameObject[] world;
        [Tooltip("Chapter 1 turns it off when the jump starts")] public bool fallNet = true;
        [Tooltip("The opening shot: plants right at the lens are not shrunk away")] public bool nearFadeOff;
        [Tooltip("The lab only: a hidden prop_fluffball for -alpine-only fluff")] public GameObject fluffSample;

        /// <summary>The one in the loaded 10_Wasteland, if any.</summary>
        public static AlpineDirector Current { get; private set; }
        /// <summary>True while it owns the globals (chapter 1, the title, the epilogue's last leg).</summary>
        public bool Owning => state == State.Active;
        /// <summary>Owning the world and the plants round the camera filled (the title waits in black for it).</summary>
        public bool Ready => state == State.Active && (flora == null || flora.Pending == 0);
        enum State { Lab, Asleep, Active }
        State state = State.Lab;

        public AlpineParams P { get; private set; }
        Light sun;
        Volume vol;
        Tonemapping tone; Bloom bloomFx; Vignette vig; ColorAdjustments color; DepthOfField dof;
        string mode;          // null (walk), "shots", "walk"
        string outDir;
        float dawnSpeed = 0.5f;
        readonly List<float> frameTimes = new List<float>();

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length; i++)
                if (a[i] == name) return i + 1 < a.Length && !a[i + 1].StartsWith("-") ? a[i + 1] : "";
            return null;
        }

        /// <summary>LuluLab.exe with -alpine / -alpineshots / -alpinewalk: go straight into the alpine scene.</summary>
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Redirect()
        {
            if (Arg("-alpine") == null && Arg("-alpineshots") == null && Arg("-alpinewalk") == null && Arg("-alpinefly") == null) return;
            if (SceneManager.GetActiveScene().name == SceneName) return;
            if (!Application.CanStreamedLevelBeLoaded(SceneName)) { Debug.LogWarning("[Alpine] scene not in the build"); return; }
            Debug.Log("[Alpine] loading " + SceneName);
            SceneManager.LoadScene(SceneName);
        }

        void Awake()
        {
            if (chapterMode)
            {
                Current = this;
                LoadParams();
                dawn = dawnTarget = 1f;
                return;
            }
            var g = FindAnyObjectByType<Game>();
            if (g != null && g.timeOfDay != null) g.timeOfDay.external = true;
            LoadParams();
            if (Arg("-alpineshots") != null) { mode = "shots"; outDir = Arg("-alpineshots"); }
            else if (Arg("-alpinewalk") != null) { mode = "walk"; outDir = Arg("-alpinewalk"); }
            else if (Arg("-alpinefly") != null) { mode = "fly"; outDir = Arg("-alpinefly"); }
            string t = Arg("-alpine-time");
            dawn = dawnTarget = TimeValue(t, P.F("unity.dawn", 0f));
            if (mode != null)
            {
                QualitySettings.vSyncCount = 0;
                Application.targetFrameRate = -1;
                string size = Arg("-alpine-size");
                if (!string.IsNullOrEmpty(size))
                {
                    var wh = size.ToLowerInvariant().Split('x');
                    if (wh.Length == 2 && int.TryParse(wh[0], out int w) && int.TryParse(wh[1], out int h)) Screen.SetResolution(w, h, FullScreenMode.Windowed);
                }
            }
        }

        static float TimeValue(string t, float def)
        {
            if (string.IsNullOrEmpty(t)) return def;
            if (t == "day") return 0f;
            if (t == "dawn") return 1f;
            return float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float v) ? Mathf.Clamp01(v) : def;
        }

        void LoadParams()
        {
            P = new AlpineParams();
            var ta = Resources.Load<TextAsset>("Alpine/alpine_scene");
            if (ta != null) P.LoadJson(ta.text, false);
            else Debug.LogWarning("[Alpine] Resources/Alpine/alpine_scene.json missing: defaults only");
            string tune = Arg("-alpine-tune");
            if (!string.IsNullOrEmpty(tune))
            {
                if (File.Exists(tune)) { P.LoadJson(File.ReadAllText(tune), true); Debug.Log("[Alpine] tuning " + tune + ":\n  " + string.Join("\n  ", P.overridden)); }
                else Debug.LogWarning("[Alpine] tuning file not found: " + tune);
            }
        }

        void Start()
        {
            if (chapterMode)
            {
                // the title or chapter 1: own the world now; loaded again for the epilogue: sleep, the meadow hidden
                var gc = Game.I;
                bool ours = gc == null || gc.chapter == Lulu.Chapter.Title || gc.chapter == Lulu.Chapter.Wasteland;
                if (ours) Activate();
                string look = Arg("-ch1-lookshot");
                if (ours && !string.IsNullOrEmpty(look)) StartCoroutine(LookShot(look));
                // (2026-11-22: was a bare else, so it also ran right after Activate() when the chapter was ours: the meadow and its
                // floor collider hidden again at once, and Lulu fell through the world from chapter 1's start)
                else if (!ours) { state = State.Asleep; ShowWorld(false); if (flora != null) flora.enabled = false; ChapterWake(); }
                return;
            }
            var g = Game.I;
            if (g != null) { g.SetChapter(Chapter.Lab); if (g.timeOfDay != null) g.timeOfDay.external = true; sun = g.timeOfDay != null ? g.timeOfDay.sun : null; }
            if (sun == null) sun = RenderSettings.sun;
            if (skyMaterial != null) RenderSettings.skybox = skyMaterial;
            RenderSettings.fog = false;
            MakeVolume();
            SetupCamera();
            SetupFlora();
            Apply();
            string dump = Arg("-alpine-dump");
            if (!string.IsNullOrEmpty(dump))
            {
                try { Directory.CreateDirectory(Path.GetDirectoryName(dump)); File.WriteAllText(dump, "# read by AlpineDirector (value, or default)\n" + P.DumpUsed() + "\n# everything in the JSON\n" + P.DumpAll()); }
                catch (System.Exception e) { Debug.LogWarning("[Alpine] dump: " + e.Message); }
            }
            SetupRoute();
            SetupRocks();
            DebugTint();
            if (mode == "shots") StartCoroutine(Shots());
            else if (mode == "walk") StartCoroutine(Walk());
            else
            {
                // walking (by hand or by -alpinefly): the dawn follows the route
                if (RouteDawnOn) dawn = dawnTarget = RouteDawn(0f);
                SetupFollowCam();
                if (mode == "fly")
                {
                    var fly = gameObject.AddComponent<AlpineFly>();
                    fly.dir = outDir; fly.director = this;
                    string sp = Arg("-alpine-speed");
                    fly.speed = float.TryParse(sp, NumberStyles.Float, CultureInfo.InvariantCulture, out float spv) ? Mathf.Max(spv, 0.1f) : 1f;
                }
                StartCoroutine(FpsLog());
            }
        }

        // ---------------------------------------------------------------- chapter 1: own the globals, give them back
        struct Saved
        {
            public bool valid;
            public Material skybox; public bool fog; public AmbientMode ambientMode; public Color ambient;
            public float near, far; public Color background; public CameraClearFlags clear;
            public float shadowDistance; public float vignetteBase;
            public Quaternion sunRot; public Color sunCol; public float sunI, sunShadow; public LightShadows sunShadows;
            public CamProfile profile; public float pitch;
            public float painterly, painterlyRadius;
            public List<Renderer> tower;
        }
        Saved saved;

        /// <summary>Take the world over (the title, chapter 1, the epilogue's last leg): record what it changes first.</summary>
        void Activate()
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
                near = cam != null ? cam.nearClipPlane : 0.1f, far = cam != null ? cam.farClipPlane : 1000f,
                background = cam != null ? cam.backgroundColor : Color.black, clear = cam != null ? cam.clearFlags : CameraClearFlags.Skybox,
                shadowDistance = asset != null ? asset.shadowDistance : 0f,
                vignetteBase = PostFX.I != null ? PostFX.I.vignetteBase : 0f,
                sunRot = sun != null ? sun.transform.rotation : Quaternion.identity, sunCol = sun != null ? sun.color : Color.white,
                sunI = sun != null ? sun.intensity : 1f, sunShadow = sun != null ? sun.shadowStrength : 1f, sunShadows = sun != null ? sun.shadows : LightShadows.Soft,
                profile = g != null && g.cam != null ? g.cam.profile : CamProfile.Default, pitch = g != null && g.cam != null ? g.cam.pitch : 0f,
                painterly = Shader.GetGlobalFloat("_LuluPainterly"), painterlyRadius = Shader.GetGlobalFloat("_LuluPainterlyRadius"),
                tower = new List<Renderer>(),
            };
            if (g != null && g.timeOfDay != null) g.timeOfDay.external = true;
            // the Boot's tower stands 1.7 km off on the old map; the meadow has its own (in the static export)
            if (g != null && g.tower != null)
                foreach (var r in g.tower.GetComponentsInChildren<Renderer>())
                    if (r.enabled) { r.enabled = false; saved.tower.Add(r); }
            if (PostFX.I != null) PostFX.I.vignetteBase = 0f;
            state = State.Active;
            ShowWorld(true);
            if (flora != null) flora.enabled = true;
            if (skyMaterial != null) RenderSettings.skybox = skyMaterial;
            if (cam != null) cam.clearFlags = CameraClearFlags.Skybox;
            RenderSettings.fog = false;
            MakeVolume();
            SetupCamera();
            if (!floraReady) { SetupFlora(); floraReady = true; }
            if (routeP == null) { SetupRoute(); SetupRocks(); }
            if (bloom != null) SetupBloom();
            if (g == null || g.chapter != Lulu.Chapter.Epilogue)
            {
                maxProgress = 0f; curProgress = 0f; routeIdx = 0;
                if (RouteDawnOn) dawn = dawnTarget = RouteDawn(0f);
            }
            else dawn = dawnTarget = P.F("unity.chapter.epilogue_dawn", 1f);
            SetupFollowCam();
            Apply();
            Debug.Log($"[Alpine] chapter mode: owning the world ({(g != null ? g.chapter.ToString() : "-")})");
        }
        bool floraReady;

        /// <summary>Give everything back (the jump into the clouds hands over to chapter 2; the scene unloading; the
        /// epilogue's camera leaving the meadow). hide: the meadow and its plants are hidden too.</summary>
        public void Release(bool hide)
        {
            if (state != State.Active) { if (hide && chapterMode) { ShowWorld(false); if (flora != null) flora.enabled = false; } return; }
            state = State.Asleep;
            var g = Game.I;
            var cam = Camera.main;
            if (saved.valid)
            {
                RenderSettings.skybox = saved.skybox; RenderSettings.fog = saved.fog;
                RenderSettings.ambientMode = saved.ambientMode; RenderSettings.ambientLight = saved.ambient;
                if (cam != null) { cam.nearClipPlane = saved.near; cam.farClipPlane = saved.far; cam.backgroundColor = saved.background; cam.clearFlags = saved.clear; }
                var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
                if (asset != null) asset.shadowDistance = saved.shadowDistance;
                if (PostFX.I != null) PostFX.I.vignetteBase = saved.vignetteBase;
                if (sun != null)
                {
                    sun.transform.rotation = saved.sunRot; sun.color = saved.sunCol; sun.intensity = saved.sunI;
                    sun.shadowStrength = saved.sunShadow; sun.shadows = saved.sunShadows;
                }
                Shader.SetGlobalFloat("_LuluPainterly", saved.painterly);
                Shader.SetGlobalFloat("_LuluPainterlyRadius", saved.painterlyRadius);
                if (saved.tower != null) foreach (var r in saved.tower) if (r != null) r.enabled = true;
                if (g != null && g.cam != null)
                {
                    g.cam.basePoseOverride = null;
                    g.cam.SetProfile(saved.profile, 0f);
                    g.cam.pitch = saved.pitch;
                }
                saved.valid = false;
            }
            if (vol != null) { Destroy(vol.gameObject); vol = null; tone = null; bloomFx = null; vig = null; color = null; dof = null; }
            lcam = null; camInit = false;
            // the old TimeOfDay paints the sky, the light and the air again, at once
            if (g != null && g.timeOfDay != null) { g.timeOfDay.external = false; g.timeOfDay.ApplyNow(); }
            Shader.SetGlobalFloat("_AlpineBloomOn", 0f);
            Shader.SetGlobalVector("_AlpineFocus", Vector4.zero);
            if (hide) { ShowWorld(false); if (flora != null) flora.enabled = false; }
            Debug.Log("[Alpine] chapter mode: released the world" + (hide ? " (meadow hidden)" : ""));
        }

        void ShowWorld(bool on)
        {
            if (world == null) return;
            foreach (var w in world) if (w != null && w.activeSelf != on) w.SetActive(on);
        }

        void OnDestroy()
        {
            if (chapterMode)
            {
                Release(false);
                if (Current == this) Current = null;
            }
        }

        // ---------------------------------------------------------------- test: the game's picture at the approved shot
        /// <summary>Lulu.exe -ch1-lookshot "abs dir" (from the title): once the meadow is ready, the JSON start camera
        /// with Lulu at its place, dawn then day, each as is and with every other Volume off; and what the frame's
        /// post-processing, light and globals are, in look.txt. Then quits. (Test only.)</summary>
        IEnumerator LookShot(string dir)
        {
            Directory.CreateDirectory(dir);
            while (!Ready) yield return null;
            yield return new WaitForSeconds(4f);
            var g = Game.I;
            var pos = P.V3("shots.cams.start.position", Vector3.zero);
            var rot = Quaternion.LookRotation(P.V3("shots.cams.start.forward", Vector3.forward), P.V3("shots.cams.start.up", Vector3.up));
            float fov = P.F("shots.cams.start.vertical_fov", 49.4f);
            g.lulu.Teleport(P.V3("shots.cams.start.lulu.position", Vector3.zero), P.F("shots.cams.start.lulu.yaw", 0f));
            g.lulu.Attach(null, MoveMode.Locked);
            g.cam.SetOverride(() => new CamPose(pos, rot, fov), 0f);
            GameUI.I.HideTitle();
            var sb = new StringBuilder();
            manualDawn = true;
            foreach (var t in new[] { ("dawn", 1f), ("day", 0f) })
            {
                dawn = dawnTarget = t.Item2;
                for (int k = 0; k < 2; k++)
                {
                    bool others = k == 0;
                    foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None)) if (v != vol) v.weight = others ? 1f : 0f;
                    // (2026-12-01) the frame's cost here too: mean / worst frame (ms) over 60 frames, draw calls, the plants
                    var dcRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "Draw Calls Count");
                    var spRec = Unity.Profiling.ProfilerRecorder.StartNew(Unity.Profiling.ProfilerCategory.Render, "SetPass Calls Count");
                    float ftSum = 0f, ftMax = 0f; long dcMax = 0, spMax = 0;
                    for (int f = 0; f < 60; f++)
                    {
                        yield return null;
                        if (f < 10) continue;
                        ftSum += Time.unscaledDeltaTime; ftMax = Mathf.Max(ftMax, Time.unscaledDeltaTime);
                        if (dcRec.Valid) dcMax = System.Math.Max(dcMax, dcRec.LastValue);
                        if (spRec.Valid) spMax = System.Math.Max(spMax, spRec.LastValue);
                    }
                    sb.Append($"cost {t.Item1}{(others ? "" : " onlyalpinevolume")}: frame mean {ftSum / 50f * 1000f:0.0} ms, worst {ftMax * 1000f:0.0} ms, draw calls {(dcRec.Valid ? dcMax.ToString() : "n/a")}, setpass {(spRec.Valid ? spMax.ToString() : "n/a")}, flora visible {(flora != null ? flora.VisibleInstances : 0)} / total {(flora != null ? flora.TotalInstances : 0)}\n");
                    dcRec.Dispose(); spRec.Dispose();
                    yield return new WaitForEndOfFrame();
                    string name = $"game_{t.Item1}_start{(others ? "" : "_onlyalpinevolume")}.png";
                    ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
                    yield return null;
                    var st = VolumeManager.instance.stack;
                    var tm = st.GetComponent<Tonemapping>(); var ca = st.GetComponent<ColorAdjustments>(); var bl = st.GetComponent<Bloom>(); var vg = st.GetComponent<Vignette>(); var df = st.GetComponent<DepthOfField>();
                    sb.Append(name).Append(": tonemap ").Append(tm.mode.value).Append(", exposure ").Append(ca.postExposure.value.ToString("0.00", CultureInfo.InvariantCulture))
                      .Append(", saturation ").Append(ca.saturation.value).Append(", contrast ").Append(ca.contrast.value).Append(", filter ").Append(ca.colorFilter.value)
                      .Append(", bloom ").Append(bl.intensity.value).Append(", vignette ").Append(vg.intensity.value).Append(", dof ").Append(df.mode.value).Append('\n');
                }
            }
            foreach (var v in FindObjectsByType<Volume>(FindObjectsSortMode.None))
                sb.Append($"volume {v.name} priority {v.priority} weight {v.weight} layer {v.gameObject.layer} global {v.isGlobal}\n");
            var cam = Camera.main;
            var cd = cam != null ? cam.GetComponent<UniversalAdditionalCameraData>() : null;
            if (cd != null) sb.Append($"camera volume mask {cd.volumeLayerMask.value}, post {cd.renderPostProcessing}, hdr {cam.allowHDR}\n");
            if (sun != null) sb.Append($"sun {sun.name} colour {sun.color} intensity {sun.intensity}\n");
            sb.Append($"ambient {RenderSettings.ambientLight}, LuluAerial {Shader.GetGlobalVector("_LuluAerial")}, LuluPainterly {Shader.GetGlobalFloat("_LuluPainterly")}, LuluShade {Shader.GetGlobalColor("_LuluShadeColor")}, timeOfDay.external {(g.timeOfDay != null && g.timeOfDay.external)}\n");
            sb.Append($"AlpineBloomOn {Shader.GetGlobalFloat("_AlpineBloomOn")}, BloomShape {Shader.GetGlobalVector("_AlpineBloomShape")}, BudK {Shader.GetGlobalVector("_AlpineBudK")}, LuluClearK {Shader.GetGlobalVector("_AlpineLuluClearK")}, flora {(flora != null ? flora.VisibleInstances + "/" + flora.TotalInstances : "-")} density {(flora != null ? flora.flowerDensity : 0f)}\n");
            File.WriteAllText(Path.Combine(dir, "look.txt"), sb.ToString());
            yield return null;
            Application.Quit();
        }

        // the epilogue (and -explore): awake while the camera (explore: Lulu) is over the meadow
        void ChapterWake()
        {
            var g = Game.I;
            if (g == null || (g.chapter != Lulu.Chapter.Epilogue && g.chapter != Lulu.Chapter.Explore)) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = g.chapter == Lulu.Chapter.Explore && g.lulu != null ? g.lulu.transform.position : cam.transform.position;
            var box = P.V4("unity.chapter.wake_box", new Vector4(-220f, 220f, -120f, 372f));     // x min, x max, z min, z max
            bool over = c.x > box.x && c.x < box.y && c.z > box.z && c.z < box.w && c.y < P.F("unity.chapter.epilogue_top", 260f);
            if (over && state != State.Active) Activate();
            else if (!over && state == State.Active) Release(true);
        }

        /// <summary>Chapter 1's flower road: its numbers (unity.bloom.*).</summary>
        void SetupBloom()
        {
            var b = bloom;
            b.chapterMode = true;
            b.radiusStart = P.F("unity.bloom.radius_start", 3f);
            b.radiusEnd = P.F("unity.bloom.radius_end", 6f);
            b.softEdge = P.F("unity.bloom.soft_edge", 1.5f);
            b.growOver = P.F("unity.bloom.grow_over", 200f);
            b.openTime = P.F("unity.bloom.open_time", 1.2f);
            b.overshoot = P.F("unity.bloom.overshoot", 0.12f);
            b.rimDelay = P.F("unity.bloom.rim_delay", 1.5f);
            b.seaS = P.V2("unity.bloom.sea_s", new Vector2(150f, 200f));
            b.closed = P.V3("unity.bloom.closed", new Vector3(0.35f, 0.6f, 0.9f));
            b.budLift = P.F("unity.bloom.bud_lift", 0.6f);
            b.road = P.V3("unity.bloom.road", new Vector3(1.15f, 0.15f, 0.15f));
            b.calyxClosed = P.F("unity.bloom.calyx_closed", 0.55f);
            b.grassOnRoad = P.V2("unity.bloom.grass_on_road", new Vector2(0.15f, 0.1f));
            b.metresPerPixel = P.F("unity.bloom.metres_per_pixel", 0.25f);
            b.SeaFromRoute();
        }

        // ---------------------------------------------------------------- the route: dawn by progress, a net under the cliff
        Vector3[] routeP; float[] routeS; int routeIdx; float routeMinY = float.MaxValue;
        float maxProgress, curProgress;
        bool manualDawn;

        // ---------------------------------------------------------------- the follow camera (the approved Blender shots)
        LuluCamera lcam;
        float camBasePitch;
        Vector3 camSm, camLp;
        float camY;
        bool camInit;

        /// <summary>The game camera as in the approved start / follow shots: low (1.2 m over the ground under it), 7 m
        /// behind her, 0.5 m to the left, looking 3 degrees up, the shots' field of view; in the last edge_from metres it
        /// rises to the edge shot (4 m, looking 10 degrees down, over the tip to the cloud sea). Laid over LuluCamera as
        /// its override pose (its public interface; nothing in LuluCamera changes): its yaw (the mouse, or AlpineFly)
        /// and its pitch (the mouse, as an offset) still steer it.</summary>
        void SetupFollowCam()
        {
            if (P.F("unity.cam.on", 1f) < 0.5f || Game.I == null || Game.I.cam == null) return;
            lcam = Game.I.cam;
            float up = P.F("unity.cam.pitch", 3f);
            var prof = lcam.profile;
            prof.pitch = -up; prof.minPitch = -up - 30f; prof.maxPitch = -up + 35f;
            prof.fov = P.F("unity.cam.fov", P.F("shots.cams.start.vertical_fov", 49.43f));
            lcam.SetProfile(prof, 0f);
            lcam.pitch = -up;
            camBasePitch = -up;
            camInit = false;
            // chapter 1: under the story's shots (its single override slot stays free for them)
            if (chapterMode) lcam.basePoseOverride = FollowPose;
            else lcam.SetOverride(FollowPose, 0f);
        }

        CamPose FollowPose()
        {
            var g = Game.I;
            if (g == null || g.lulu == null || lcam == null) return lcam != null ? lcam.BasePose : default;
            Vector3 lp = g.lulu.transform.position;
            float length = P.F("route.length", 399f);
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(length - P.F("unity.cam.edge_from", 40f), length - 3f, curProgress));
            float dist = Mathf.Lerp(P.F("unity.cam.distance", 7f), P.F("unity.cam.edge_distance", P.F("shots.source.BL_CAMS.edge.back", 8f)), k);
            float h = Mathf.Lerp(P.F("unity.cam.height", 1.2f), P.F("unity.cam.edge_height", P.F("shots.source.BL_CAMS.edge.h", 4f)), k);
            float side = Mathf.Lerp(P.F("unity.cam.side", -0.5f), P.F("unity.cam.edge_side", P.F("shots.source.BL_CAMS.edge.side", -0.4f)), k);
            float up = Mathf.Lerp(P.F("unity.cam.pitch", 3f), P.F("unity.cam.edge_pitch", P.F("shots.source.BL_CAMS.edge.pitch", -10f)), k);
            float fov = P.F("unity.cam.fov", P.F("shots.cams.start.vertical_fov", 49.43f));
            // chapter 1: the story's pull-backs (the crest) on top of it
            if (chapterMode) { dist += lcam.extraDistance; h += lcam.extraHeight; }
            // (2026-12-01, CamFeel) the camera's shown angles (the mouse eased; = yaw / pitch with CamFeel.legacy)
            float yaw = lcam.ViewYaw;
            float mousePitch = lcam.ViewPitch - camBasePitch;
            Vector3 p = lp + Quaternion.Euler(0f, yaw, 0f) * new Vector3(side, 0f, -dist);
            // h over the ground under the camera (over the cliff: over her feet)
            float gy = Physics.Raycast(new Vector3(p.x, lp.y + 60f, p.z), Vector3.down, out var hit, 200f, 1 << 8) ? hit.point.y : lp.y;
            float y = Mathf.Max(gy, lp.y - 2f) + h;
            // the slope between must not hide her: the sight line to her chest clears the ground by `clear`
            // (aimed at her chest with 0.35 m clear, a hump lifted the camera so far she sank to the frame's bottom
            // edge, fly_040 / fly_060: now only the top of her head + aim must stay in sight)
            float aimY = lp.y + P.F("unity.cam.aim", 1.4f), clear = P.F("unity.cam.clear", 0.15f);
            for (int s = 1; s <= 3; s++)
            {
                float t = s / 4f;
                Vector3 q = Vector3.Lerp(p, lp, t);
                if (!Physics.Raycast(new Vector3(q.x, lp.y + 60f, q.z), Vector3.down, out var hq, 200f, 1 << 8)) continue;
                float need = (hq.point.y + clear - aimY * t) / (1f - t);
                if (need > y) y = need;
            }
            p.y = y;
            // downhill the camera stands higher than she does: tilt down by as much as she has dropped below the flat
            // case, so she stays where the approved shots have her (else she sank to the frame's bottom, fly_060)
            float flat = Mathf.Atan2(h - 0.9f, dist) * Mathf.Rad2Deg;
            float now = Mathf.Atan2(y - (lp.y + 0.9f), dist) * Mathf.Rad2Deg;
            up -= Mathf.Max(0f, now - flat) * P.F("unity.cam.slope_follow", 1f);
            // (2026-12-01) the camera's own step (0 while paused, the recording's step while frames are recorded); legacy: as before
            float dt = CamFeel.Live.legacy ? Time.unscaledDeltaTime : lcam.FrameDt;
            var feel = CamFeel.Live;
            if (!camInit || (camSm - p).sqrMagnitude > 100f) { camSm = p; camLp = lp; camY = p.y; camInit = true; }
            float kSm = 1f - Mathf.Exp(-dt * P.F("unity.cam.smooth", 6f));
            if (!feel.legacy && feel.alpineOrbitFix)
            {
                // (2026-12-01) the lag is on her position and on the camera's height, not on the orbit: lagging the whole
                // point while the rotation turned at once made her slide across the frame on every turn of the mouse
                camLp = Vector3.Lerp(camLp, lp, kSm);
                camY = Mathf.Lerp(camY, p.y, kSm);
                Vector3 hp = camLp + Quaternion.Euler(0f, yaw, 0f) * new Vector3(side, 0f, -dist);
                camSm = new Vector3(hp.x, camY, hp.z);
            }
            else
            {
                camSm = Vector3.Lerp(camSm, p, kSm);
                camLp = lp; camY = camSm.y;
            }
            var rot = Quaternion.Euler(-up + mousePitch, yaw, 0f);
            return new CamPose(camSm, rot, fov);
        }

        void DebugTint()
        {
            string arg = Arg("-alpine-tint");
            if (string.IsNullOrEmpty(arg)) return;
            var cols = new[] { new Color(1f, 0f, 1f), new Color(0f, 1f, 1f), new Color(1f, 1f, 0f), new Color(1f, 0.2f, 0.1f), new Color(0.2f, 1f, 0.2f) };
            var names = arg.Split(',');
            foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
                for (int i = 0; i < names.Length; i++)
                    if (r.gameObject.name == names[i])
                    {
                        var mpb = new MaterialPropertyBlock();
                        r.GetPropertyBlock(mpb);
                        mpb.SetColor("_Tint", cols[i % cols.Length]);
                        r.SetPropertyBlock(mpb);
                        Debug.Log($"[Alpine] tinted {names[i]} {cols[i % cols.Length]}");
                    }
        }
        Vector3 lastSafe; bool hasSafe;
        bool RouteDawnOn => P.F("unity.route_dawn_on", 1f) > 0.5f && !manualDawn;
        bool Live => mode == null || mode == "fly";

        void SetupRoute()
        {
            int n = (int)P.F("route.points.count", 0f);
            routeP = new Vector3[n]; routeS = new float[n];
            for (int i = 0; i < n; i++)
            {
                routeP[i] = P.V3("route.points." + i + ".p", Vector3.zero);
                routeS[i] = P.F("route.points." + i + ".s", i * 2f);
                routeMinY = Mathf.Min(routeMinY, routeP[i].y);
            }
        }

        float RouteProgress(Vector3 p)
        {
            if (routeP == null || routeP.Length == 0) return 0f;
            int best = routeIdx; float bd = float.MaxValue;
            int lo = Mathf.Max(0, routeIdx - 20), hi = Mathf.Min(routeP.Length, routeIdx + 40);
            if (bd == float.MaxValue && Time.frameCount % 120 == 0) { lo = 0; hi = routeP.Length; }     // now and then a full search
            for (int i = lo; i < hi; i++)
            {
                float d = (new Vector2(routeP[i].x - p.x, routeP[i].z - p.z)).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            routeIdx = best;
            return routeS[best];
        }

        /// <summary>The chapter's time line: dawn (1) up to route_dawn[0] m, day (0) from route_dawn[1] m.</summary>
        float RouteDawn(float s)
        {
            var r = P.V2("unity.route_dawn", new Vector2(30f, 170f));
            return 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r.x, r.y, s));
        }

        void RouteUpdate()
        {
            var g = Game.I;
            if (g == null || g.lulu == null) return;
            // chapter mode: the route and the net only while the meadow is being walked (the title, chapter 1)
            if (chapterMode && g.chapter != Lulu.Chapter.Title && g.chapter != Lulu.Chapter.Wasteland) return;
            Vector3 lp = g.lulu.transform.position;
            // the net: on the floor, remember where she stood; fallen 30 m below the route's lowest point, put her back
            var cc = g.lulu.GetComponent<CharacterController>();
            if (cc != null && cc.enabled && cc.isGrounded && Physics.Raycast(lp + Vector3.up * 0.5f, Vector3.down, 1.5f, 1 << 8))
            { lastSafe = lp; hasSafe = true; }
            if (fallNet && hasSafe && lp.y < routeMinY - P.F("unity.fall_net", 30f))
            {
                Debug.Log($"[Alpine] fell off at {lp}; put back at {lastSafe}");
                g.lulu.Teleport(lastSafe + Vector3.up * 0.5f, g.lulu.transform.eulerAngles.y);
            }
            if (!Live) return;
            curProgress = RouteProgress(lp);
            maxProgress = Mathf.Max(maxProgress, curProgress);
            if (RouteDawnOn)
            {
                float target = RouteDawn(maxProgress);
                dawnTarget = target;
                dawn = Mathf.MoveTowards(dawn, target, Time.deltaTime * P.F("unity.route_dawn_speed", 0.08f));
            }
        }

        // ---------------------------------------------------------------- the boulders
        readonly List<(Transform t, float above, bool main)> rockList = new List<(Transform, float, bool)>();

        void SetupRocks()
        {
            if (P.F("unity.rocks.on", 0f) < 0.5f || flora == null || flora.set == null || routeP == null || routeP.Length < 2) return;
            var big = flora.set.Find("boulder");
            var small = flora.set.Find("stones");
            if (big == null || big.mesh == null) return;
            var root = new GameObject("AlpineRocks").transform;
            var rnd = new System.Random((int)P.F("unity.rocks.seed", P.F("scatter.BOULDERS.seed", 5f)));
            float R() => (float)rnd.NextDouble();
            float length = P.F("route.length", 399f);
            var fr = P.V2("unity.rocks.f", P.V2("scatter.BOULDERS.f", new Vector2(0f, 0.48f)));
            var band = P.V2("unity.rocks.band", P.V2("scatter.BOULDERS.band", new Vector2(-25f, 45f)));
            var size = P.V2("unity.rocks.size", P.V2("scatter.BOULDERS.size", new Vector2(1.2f, 4.5f)));
            int groups = (int)P.F("unity.rocks.groups", 5f);
            var per = P.V2("unity.rocks.per_group", new Vector2(2f, 4f));
            float clear = P.F("unity.rocks.clear", 4f), spread = P.F("unity.rocks.spread", 4f), bury = P.F("unity.rocks.bury", 0.35f);
            float bigW = Mathf.Max(big.mesh.bounds.size.x, big.mesh.bounds.size.z);
            int made = 0;
            for (int gi = 0; gi < groups; gi++)
            {
                float s = Mathf.Lerp(fr.x, fr.y, R()) * length;
                int i = 0; while (i < routeS.Length - 2 && routeS[i + 1] < s) i++;
                Vector3 c = routeP[i];
                Vector3 tan = P.V3("route.points." + i + ".tangent", Vector3.forward); tan.y = 0f; tan.Normalize();
                Vector3 side = new Vector3(tan.z, 0f, -tan.x);
                float off = Mathf.Lerp(band.x, band.y, R());
                if (Mathf.Abs(off) < clear + spread) off = Mathf.Sign(off == 0f ? 1f : off) * (clear + spread + R() * 4f);
                Vector3 gc = c + side * off;
                int n = Mathf.RoundToInt(Mathf.Lerp(per.x, per.y, R()));
                for (int k = 0; k < n; k++)
                {
                    Vector3 p = gc + new Vector3(R() - 0.5f, 0f, R() - 0.5f) * spread * 2f;
                    if (!Physics.Raycast(new Vector3(p.x, p.y + 200f, p.z), Vector3.down, out var hit, 400f, 1 << 8)) continue;
                    bool useSmall = small != null && small.mesh != null && k > 0 && R() < 0.4f;
                    var pr = useSmall ? small : big;
                    float want = Mathf.Lerp(size.x, size.y, Mathf.Pow(R(), 1.6f)) * (k == 0 ? 1f : 0.6f);
                    float sc = useSmall ? want / Mathf.Max(pr.mesh.bounds.size.x, 0.1f) * 0.5f : want / bigW;
                    float h = pr.mesh.bounds.size.y * sc;
                    var go = new GameObject(pr.name + "_" + made);
                    go.transform.SetParent(root, false);
                    go.transform.SetPositionAndRotation(hit.point - Vector3.up * h * bury, Quaternion.Euler((R() - 0.5f) * 10f, R() * 360f, (R() - 0.5f) * 10f));
                    go.transform.localScale = Vector3.one * sc;
                    go.AddComponent<MeshFilter>().sharedMesh = pr.mesh;
                    var mr = go.AddComponent<MeshRenderer>();
                    mr.sharedMaterials = pr.materials;
                    mr.receiveShadows = false;
                    rockList.Add((go.transform, h * (1f - bury), k == 0));
                    made++;
                }
            }
            Debug.Log($"[Alpine] {made} boulders in {groups} groups");
        }

        void MakeVolume()
        {
            var go = new GameObject("AlpineVolume");
            go.transform.SetParent(transform, false);
            vol = go.AddComponent<Volume>();
            vol.isGlobal = true; vol.priority = 50;
            var p = ScriptableObject.CreateInstance<VolumeProfile>();
            tone = p.Add<Tonemapping>(true);
            bloomFx = p.Add<Bloom>(true);
            color = p.Add<ColorAdjustments>(true);
            // (chapter 1: no vignette of its own, PostFX's calibration vignette must still show; its depth of field off
            // except in a calibration close-up, where PostFX's blur is the point: else the whole meadow past 30 m went
            // soft, unlike the approved shots)
            if (!chapterMode) vig = p.Add<Vignette>(true);
            dof = p.Add<DepthOfField>(true);
            dof.mode.Override(DepthOfFieldMode.Off);
            vol.sharedProfile = p;
        }

        void SetupCamera()
        {
            var cam = Camera.main;
            if (cam == null) return;
            cam.nearClipPlane = P.F("unity.camera.near", 0.1f);
            cam.farClipPlane = P.F("unity.camera.far", 40000f);
            var asset = GraphicsSettings.currentRenderPipeline as UniversalRenderPipelineAsset;
            if (asset != null) asset.shadowDistance = P.F("unity.shadow_distance", 250f);
        }

        void SetupFlora()
        {
            if (flora == null) flora = FindAnyObjectByType<AlpineFlora>();
            if (flora == null) return;
            var f = flora;
            string S = "scatter.BL_SCATTER.", SS = "scatter.BL_SCATTER_SHOT.start.";
            float Sc(string k, float def) => P.F("unity.flora." + k, P.Has(SS + k) ? P.F(SS + k, def) : P.F(S + k, def));
            Vector2 Sc2(string k, Vector2 def)
            {
                if (P.Has("unity.flora." + k)) return P.V2("unity.flora." + k, def);
                return P.Has(SS + k) ? P.V2(SS + k, def) : P.V2(S + k, def);
            }
            var near = Sc2("near", new Vector2(1.4f, 14f));
            var far = Sc2("far", new Vector2(14f, 160f));
            f.nearR = near.y;
            f.maxDist = P.F("unity.flora.max_dist", 260f);       // (Blender's far fan stops at far.y = 160: the edge showed)
            f.farThinFrom = P.F("unity.flora.far_thin_from", 140f);
            f.farThin = P.F("unity.flora.far_thin", 0.4f);
            f.nearGrass = Sc("near_grass", 60f);
            f.nearFlower = Sc("near_flower", 12f);
            float farN = Sc("far_n", 42000f), fan = Sc("fan", 120f) * Mathf.Deg2Rad, ln = Mathf.Log(Mathf.Max(far.y / Mathf.Max(far.x, 1f), 1.01f));
            float farGrassK = Sc("far_grass_k", 3f);
            float r2 = f.nearR * f.nearR;
            // Blender's far fan: 0.5 x far_n (x far_grass_k for grass) points over the fan, log distance -> density n/(fan ln r^2)
            f.farGrassK = P.F("unity.flora.far_grass_density_k", 0.5f * farGrassK * farN / (fan * ln * r2 * Mathf.Max(f.nearGrass, 0.01f)));
            f.farFlowerK = P.F("unity.flora.far_flower_density_k", 0.5f * farN / (fan * ln * r2 * Mathf.Max(f.nearFlower, 0.01f)));
            f.flowerBase = Sc("flower_base", 0.12f);
            f.maskGain = Sc("mask_gain", 3.2f);
            f.flowerProbK = P.F("unity.flora.flower_prob_k", 1.5f);
            // (the lead's round-1 tuning, Logs/alpine_tune_r1.json, is the default now: it wins over the JSON's value)
            f.flowerScale = P.V2("unity.flora.flower_scale", new Vector2(0.45f, 1.2f));
            f.flowerPow = Sc("flower_pow", 1.8f);
            f.grassScale = Sc2("grass_scale", new Vector2(0.55f, 1f));
            f.grow = Sc("grow", 220f);
            f.headK = Sc("head_k", 1.45f);
            f.yawJitter = Sc("yaw_jitter", 50f);
            f.flowerFarScale = Sc("flower_far_k", 1f);
            var gp = Sc2("grass_patch", new Vector2(9f, 0.85f));
            f.patchKeep = gp.y;
            var gt = P.Arr("unity.flora.grass_tall", P.Arr(S + "grass_tall", new[] { 6f, 0.8f, 1.45f }));
            if (gt.Length >= 3) f.grassTall = new Vector2(gt[1], gt[2]);
            f.density = P.F("unity.flora.density", 1f);
            f.grassDensity = P.F("unity.flora.grass_density", 1f);
            f.flowerDensity = P.F("unity.flora.flower_density", 1.1f);
            f.cellSize = P.F("unity.flora.cell", 8f);
            f.maxInstances = (int)P.F("unity.flora.max_instances", 600000f);
            f.buildMs = mode == "shots" || mode == "walk" ? 0f : P.F("unity.flora.build_ms", 4f);
            f.heightFallbackFrom = P.F("unity.flora.height_fallback_from", 30f);
            f.drawGrass = P.F("unity.flora.grass", 1f) > 0.5f;
            f.drawFlowers = P.F("unity.flora.flowers", 1f) > 0.5f;
            f.receiveShadows = P.F("unity.flora.receive_shadows", 1f) > 0.5f;
            f.sink = P.F("unity.flora.sink", 0.01f);
            f.petalsOnlyFrom = P.F("unity.flora.petals_only_from", 30f);
            f.slice = (int)P.F("unity.flora.slice", 600f);
            // the flowers' weights from BL_FLOWERS (name, palette, variant, head, R, face, cup, weight)
            int nf = (int)P.F("scatter.BL_FLOWERS.count", 0f);
            if (nf > 0)
            {
                var names = new List<string>(); var w = new List<float>();
                for (int i = 0; i < nf; i++)
                {
                    string nm = P.S("scatter.BL_FLOWERS." + i + ".0", "");
                    if (nm.Length == 0) continue;
                    names.Add("flower_" + nm);
                    w.Add(P.F("unity.flora.weight_" + nm, P.F("scatter.BL_FLOWERS." + i + ".7", 1f)));
                }
                f.flowerNames = names.ToArray(); f.flowerWeights = w.ToArray();
            }
            // the flowers' +z turns to the sun
            var sd = P.V3("sun.day.direction", new Vector3(0.464f, 0.5878f, 0.6627f));
            f.sunYaw = P.F("unity.flora.sun_yaw", Mathf.Atan2(sd.x, sd.z) * Mathf.Rad2Deg) + P.F("unity.flora.sun_yaw_offset", 0f);
            var mb = P.V4("unity.flora.mask_bounds", new Vector4(P.F("masks_bounds.x_min", -198.047f), P.F("masks_bounds.x_max", 106f), P.F("masks_bounds.z_min", -420f), P.F("masks_bounds.z_max", 400f)));
            f.maskBounds = mb;
            f.heightRange = new Vector2(P.F("height_map.y_min", -263.228f), P.F("height_map.y_max", 196.982f));
            // (2026-12-01, Roma: the meadow's edge and its colours; Docs/ALPINE_UNITY.md) the soft edge, the band beyond it,
            // the palettes. edge_soft_on / edge_on / palette_on 0 = the meadow as it was (Tools/alpine/ch1_flora_legacy.json)
            f.softEdge = P.F("unity.flora.edge_soft_on", 1f) > 0.5f;
            f.edgeNoise = P.F("unity.flora.edge_noise", 7f);
            f.edgeNoiseScale = P.F("unity.flora.edge_noise_scale", 16f);
            f.edgeDither = P.F("unity.flora.edge_dither", 1.5f);
            f.edgeSoft = P.F("unity.flora.edge_soft", 4f);
            f.edgeThin = P.F("unity.flora.edge_thin", 0.45f);
            f.edgeShrink = P.F("unity.flora.edge_shrink", 0.55f);
            f.edgeOn = P.F("unity.flora.edge_on", 1f) > 0.5f;
            f.edgeInset = P.F("unity.flora.edge_inset", 12f);
            f.edgeInsetFade = P.F("unity.flora.edge_inset_fade", 15f);
            f.edgeW = P.V3("unity.flora.edge_w", new Vector3(6f, 8f, 14f));
            f.edgeWidthNoise = P.F("unity.flora.edge_width_noise", 0.5f);
            f.edgeClump = P.F("unity.flora.edge_clump", 0.6f);
            f.edgeClumpScale = P.F("unity.flora.edge_clump_scale", 9f);
            f.edgeL1 = P.V2("unity.flora.edge_l1", new Vector2(0.75f, 0.55f));
            f.edgeL2 = P.V2("unity.flora.edge_l2", new Vector2(0.55f, 0.1f));
            f.edgeL3 = P.V2("unity.flora.edge_l3", new Vector2(0.35f, 0.03f));
            f.edgeFlowerP = P.F("unity.flora.edge_flower_p", 0.35f);
            f.edgeDark = P.V2("unity.flora.edge_dark", new Vector2(0.85f, 1f));
            f.edgeScale = P.V2("unity.flora.edge_scale", new Vector2(1.4f, 1.2f));
            f.edgeTall = P.V2("unity.flora.edge_tall", new Vector2(1.4f, 1.15f));
            f.edgeSlopeMax = P.F("unity.flora.edge_slope_max", 40f);
            f.edgeSlopeSoft = P.F("unity.flora.edge_slope_soft", 28f);
            f.edgeHeightMap = P.F("unity.flora.edge_height_map", 1f) > 0.5f;
            f.meadowHeightMap = P.F("unity.flora.meadow_height_map", 1f) > 0.5f;
            f.edgeSlopeBand = P.F("unity.flora.edge_slope_band", 1f) > 0.5f;
            f.edgeSlopeFrom = P.F("unity.flora.edge_slope_from", 16f);
            f.edgeSlopeJitter = P.F("unity.flora.edge_slope_jitter", 5f);
            f.edgeRockDensity = P.F("unity.flora.edge_rock_density", 0.09f);
            f.edgeRockL2 = P.F("unity.flora.edge_rock_l2", 0.5f);
            f.edgeRockBig = P.F("unity.flora.edge_rock_big", 0.4f);
            f.edgeRockSize = P.V2("unity.flora.edge_rock_size", new Vector2(0.5f, 2.2f));
            f.edgeRockBury = P.F("unity.flora.edge_rock_bury", 0.3f);
            f.edgeRockShadows = P.F("unity.flora.edge_rock_shadows", 1f) > 0.5f;
            f.paletteOn = P.F("unity.flora.palette_on", 1f) > 0.5f;
            Vector4 Zone(string z, Vector4 def) => new Vector4(P.F("unity.flora." + z + ".pink", def.x), P.F("unity.flora." + z + ".white", def.y), P.F("unity.flora." + z + ".yellow", def.z), P.F("unity.flora." + z + ".lilac", def.w));
            f.zoneA = Zone("zone_a", new Vector4(18f, 42f, 28f, 12f));
            f.zoneB = Zone("zone_b", new Vector4(62f, 12f, 6f, 20f));
            f.zoneS = P.V2("unity.flora.zone_s", new Vector2(120f, 180f));
            f.patchScale = P.F("unity.flora.patch_scale", 30f);
            f.patchContrast = P.F("unity.flora.patch_contrast", 3f);
            f.patchWarp = P.F("unity.flora.patch_warp", 0.5f);
            f.patchStretch = P.F("unity.flora.patch_stretch", 2.2f);
            f.recolorShare = P.F("unity.flora.recolor_share", 0.5f);
            f.Prepare();
            f.Rebuild();
            SetPlantMaterials();
        }

        // ---------------------------------------------------------------- colours
        static Vector4 Lin(Color c) => new Vector4(Mathf.GammaToLinearSpace(c.r), Mathf.GammaToLinearSpace(c.g), Mathf.GammaToLinearSpace(c.b), 1f);
        static Color ToSrgb(Vector4 l) => new Color(Mathf.LinearToGammaSpace(Mathf.Max(l.x, 0f)), Mathf.LinearToGammaSpace(Mathf.Max(l.y, 0f)), Mathf.LinearToGammaSpace(Mathf.Max(l.z, 0f)), 1f);

        /// <summary>A colour as LINEAR: key.linear, else key.srgb, else key (an sRGB array), else the sRGB default.</summary>
        Vector4 LinC(string key, Color defSrgb)
        {
            if (P.Has(key + ".linear")) { var c = P.Col(key + ".linear", Color.white); return new Vector4(c.r, c.g, c.b, 1f); }
            if (P.Has(key + ".srgb")) return Lin(P.Col(key + ".srgb", defSrgb));
            return Lin(P.Col(key, defSrgb));
        }

        /// <summary>An sRGB colour for a material property (Unity linearises it): key.srgb, key.linear, key, default.</summary>
        Color SrgbC(string key, Color defSrgb)
        {
            if (P.Has(key + ".srgb")) return P.Col(key + ".srgb", defSrgb);
            if (P.Has(key + ".linear")) return ToSrgb(P.V4(key + ".linear", Vector4.one));
            return P.Col(key, defSrgb);
        }

        /// <summary>An sRGB colour from the parameters (key.srgb, key.linear, key, else the default).</summary>
        public Color Srgb(string key, Color defSrgb) => SrgbC(key, defSrgb);

        static Vector4 L(Vector4 a, Vector4 b, float t) => Vector4.Lerp(a, b, t);
        static float Ln(float d) => Mathf.Log(Mathf.Max(d, 1f));

        Vector4 GradeCpu(Vector4 c)
        {
            float desat = P.F("dawn.params.unlit_desat", 0.3f), k = P.F("dawn.params.unlit_k", 0.86f);
            var tint = LinC("dawn.colours.unlit_tint", new Color(0.45f, 0.6f, 1f));
            float lum = c.x * 0.2126f + c.y * 0.7152f + c.z * 0.0722f;
            var g = Vector4.Lerp(c, new Vector4(lum, lum, lum, 1f), desat);
            return new Vector4(g.x * tint.x * k, g.y * tint.y * k, g.z * tint.z * k, 1f);
        }

        void SetPlantMaterials()
        {
            if (flora == null || flora.set == null) return;
            var done = new HashSet<Material>();
            // the set's own prototypes, then the ones AlpineFlora made (recoloured flowers "~lilac" etc., dark tufts "~edge")
            var all = new List<AlpineFloraSet.Proto>(flora.set.protos);
            all.AddRange(flora.ExtraProtos);
            foreach (var pr in all)
            {
                if (pr == null || pr.materials == null) continue;
                foreach (var m in pr.materials)
                {
                    if (m == null || done.Contains(m)) continue;
                    done.Add(m);
                    string n = m.name;
                    if (m.shader != null && m.shader.name == "Lulu/AlpineBlade")
                    {
                        if (n.Contains("blade")) { SetBlade(m); if (n.EndsWith("~edge")) EdgeBlade(m); }
                        else if (n.Contains("stem")) SetSimple(m, "stem", 1f, new Color(0.16f, 0.30f, 0.09f), new Color(0.62f, 0.85f, 0.30f), 0.72f, 0.35f, new Color(0.65f, 0.80f, 0.25f));
                        else SetSimple(m, "calyx", 2f, new Color(0.30f, 0.48f, 0.16f), new Color(0.45f, 0.85f, 0.25f), 0.75f, 0f, Color.white);
                    }
                    else if (m.shader != null && m.shader.name == "Lulu/AlpinePetal") SetPetal(m);
                }
            }
        }

        void SetBlade(Material m)
        {
            string b = "blade.", u = "unity.blade.";
            Color C(string k, Color d) => P.Has(u + k) ? SrgbC(u + k, d) : SrgbC(b + k, d);
            float F(string k, float d) => P.F(u + k, P.F(b + k, d));
            m.SetFloat("_Kind", 0f);
            m.SetColor("_Base", C("base", new Color(0.30f, 0.44f, 0.18f)));
            m.SetColor("_Trans", C("trans", new Color(0.68f, 0.82f, 0.38f)));
            m.SetColor("_Trans2", C("trans2", new Color(0.44f, 0.60f, 0.22f)));
            m.SetFloat("_Mix", F("mix", 0.7f));
            m.SetFloat("_ShadowPass", F("shadow_pass", 0.75f));
            m.SetColor("_ShadowTint", C("shadow_tint", new Color(0.70f, 0.85f, 0.35f)));
            m.SetColor("_Foot", C("foot", new Color(0.22f, 0.38f, 0.12f)));
            m.SetFloat("_FootAmt", F("foot_amt", 0.45f));
            m.SetFloat("_FootLen", F("foot_len", 0.4f));
            m.SetColor("_BaseFoot", C("base_foot", new Color(0.12f, 0.22f, 0.07f)));
            m.SetFloat("_PatchScale", F("patch_scale", 0.25f));
            m.SetFloat("_PatchAmt", F("patch_amt", 0.7f));
            m.SetColor("_PatchCol", C("patch_col", new Color(0.26f, 0.40f, 0.12f)));
            m.SetFloat("_PatchLo", F("patch_lo", 0.42f));
            m.SetFloat("_PatchHi", F("patch_hi", 0.6f));
            m.SetColor("_TipCol", C("tip_col", new Color(0.88f, 0.94f, 0.52f)));
            m.SetFloat("_TipAmt", F("tip_amt", 0.35f));
            m.SetFloat("_TipFrom", F("tip_from", 0.55f));
            m.SetColor("_Ground", C("ground", new Color(0.36f, 0.56f, 0.20f)));
            m.SetColor("_Ground2", C("ground2", new Color(0.26f, 0.44f, 0.17f)));
            m.SetFloat("_GroundAmt", F("ground_amt", 1f));
            m.SetFloat("_GroundLen", F("ground_len", 0.55f));
            m.SetFloat("_GroundEmit", F("ground_emit", 0.75f));
            m.SetFloat("_TipFade", F("tip_fade", 0.6f));
            m.SetFloat("_TipFadeFrom", F("tip_fade_from", 0.7f));
            m.SetFloat("_Bright", P.F(u + "bright", 1f));
        }

        /// <summary>The band's dark tufts (AlpineFlora, layer 2 / 3 beyond the meadow's edge): the blade's colours x
        /// unity.flora.edge_grass_tint (sRGB, multiplied per channel), its light tips x edge_grass_tip.</summary>
        void EdgeBlade(Material m)
        {
            Color t = SrgbC("unity.flora.edge_grass_tint", new Color(0.58f, 0.74f, 0.64f));
            float tip = P.F("unity.flora.edge_grass_tip", 0.5f);
            foreach (var k in new[] { "_Base", "_Trans", "_Trans2", "_PatchCol", "_Ground", "_Ground2", "_Foot", "_BaseFoot", "_TipCol" })
                if (m.HasProperty(k)) { var c = m.GetColor(k); m.SetColor(k, new Color(c.r * t.r, c.g * t.g, c.b * t.b, c.a)); }
            if (m.HasProperty("_TipAmt")) m.SetFloat("_TipAmt", m.GetFloat("_TipAmt") * tip);
        }

        void SetSimple(Material m, string name, float kind, Color bs, Color tr, float mix, float pass, Color tint)
        {
            string u = "unity." + name + ".";
            m.SetFloat("_Kind", kind);
            m.SetColor("_Base", SrgbC(u + "base", bs));
            m.SetColor("_Trans", SrgbC(u + "trans", tr));
            m.SetFloat("_Mix", P.F(u + "mix", mix));
            m.SetFloat("_ShadowPass", P.F(u + "shadow_pass", pass));
            m.SetColor("_ShadowTint", SrgbC(u + "shadow_tint", tint));
            m.SetFloat("_GroundAmt", 0f);
            m.SetFloat("_TipFade", 0f);
            if (kind == 1f)
            {
                m.SetColor("_Dark", SrgbC(u + "dark", new Color(0.10f, 0.20f, 0.06f)));
                m.SetFloat("_TopDark", P.F(u + "top_dark", 0.75f));
                m.SetFloat("_TopLen", P.F(u + "top_len", 0.22f));
                m.SetFloat("_Band", P.F(u + "band", 0.6f));
                m.SetFloat("_BandScale", P.F(u + "band_scale", 3f));
            }
            m.SetFloat("_Bright", P.F(u + "bright", 1f));
        }

        void SetPetal(Material m)
        {
            // pink (coral / rose / crimson), white, yellow: FORMAT §5; unity.petal.<palette>.<key> overrides.
            // (2026-12-01) AlpineFlora's recoloured pink shapes carry their palette after a "~": petal_pink~lilac etc.
            string pal;
            int tilde = m.name.LastIndexOf('~');
            if (tilde >= 0) pal = m.name.Substring(tilde + 1);
            else pal = m.name.Contains("white") ? "white" : m.name.Contains("yellow") ? "yellow" : "pink";
            string u = "unity.petal." + pal + ".", g = "unity.petal.";
            Color C(string k, Color d) => SrgbC(u + k, d);
            float F(string k, float d) => P.F(u + k, P.F(g + k, d));
            if (pal == "lilac")
            {
                // a pale lavender to a violet (next to the pink, toward the sky's and the shadows' blue); never orange
                // (round 2: the first set read as a cold blue-violet, blue at dawn: warmer, toward the pink)
                m.SetColor("_TransCoral", C("trans_coral", new Color(0.93f, 0.80f, 0.97f))); m.SetColor("_TransRose", C("trans_rose", new Color(0.84f, 0.62f, 0.93f))); m.SetColor("_TransCrimson", C("trans_crimson", new Color(0.66f, 0.40f, 0.82f)));
                m.SetColor("_BaseCoral", C("base_coral", new Color(0.84f, 0.70f, 0.90f))); m.SetColor("_BaseRose", C("base_rose", new Color(0.72f, 0.50f, 0.82f))); m.SetColor("_BaseCrimson", C("base_crimson", new Color(0.54f, 0.32f, 0.68f)));
                m.SetColor("_Tip", C("tip", new Color(0.98f, 0.94f, 0.98f))); m.SetColor("_Root", C("root", new Color(0.52f, 0.28f, 0.58f)));
                m.SetColor("_Rim", C("rim", new Color(0.99f, 0.95f, 0.99f))); m.SetColor("_RimCrimson", C("rim_crimson", new Color(0.88f, 0.68f, 0.94f)));
                m.SetColor("_ThickCol", C("thick_col", new Color(0.50f, 0.30f, 0.60f))); m.SetColor("_ShadowTint", C("shadow_tint", new Color(0.90f, 0.80f, 0.96f)));
            }
            else if (pal == "white")
            {
                m.SetColor("_TransCoral", C("trans_coral", new Color(0.99f, 0.95f, 0.88f))); m.SetColor("_TransRose", C("trans_rose", new Color(0.98f, 0.90f, 0.86f))); m.SetColor("_TransCrimson", C("trans_crimson", new Color(0.95f, 0.84f, 0.82f)));
                m.SetColor("_BaseCoral", C("base_coral", new Color(0.90f, 0.88f, 0.84f))); m.SetColor("_BaseRose", C("base_rose", new Color(0.88f, 0.82f, 0.80f))); m.SetColor("_BaseCrimson", C("base_crimson", new Color(0.84f, 0.76f, 0.76f)));
                m.SetColor("_Tip", C("tip", new Color(1f, 0.98f, 0.95f))); m.SetColor("_Root", C("root", new Color(0.88f, 0.72f, 0.40f)));
                m.SetColor("_Rim", C("rim", new Color(1f, 0.98f, 0.94f))); m.SetColor("_RimCrimson", C("rim_crimson", new Color(1f, 0.92f, 0.90f)));
                m.SetColor("_ThickCol", C("thick_col", new Color(0.80f, 0.70f, 0.60f))); m.SetColor("_ShadowTint", C("shadow_tint", new Color(0.96f, 0.94f, 0.86f)));
            }
            else if (pal == "yellow")
            {
                m.SetColor("_TransCoral", C("trans_coral", new Color(1f, 0.90f, 0.42f))); m.SetColor("_TransRose", C("trans_rose", new Color(0.99f, 0.82f, 0.34f))); m.SetColor("_TransCrimson", C("trans_crimson", new Color(0.97f, 0.72f, 0.26f)));
                m.SetColor("_BaseCoral", C("base_coral", new Color(0.92f, 0.78f, 0.32f))); m.SetColor("_BaseRose", C("base_rose", new Color(0.90f, 0.70f, 0.26f))); m.SetColor("_BaseCrimson", C("base_crimson", new Color(0.86f, 0.60f, 0.20f)));
                m.SetColor("_Tip", C("tip", new Color(1f, 0.96f, 0.70f))); m.SetColor("_Root", C("root", new Color(0.85f, 0.50f, 0.14f)));
                m.SetColor("_Rim", C("rim", new Color(1f, 0.97f, 0.75f))); m.SetColor("_RimCrimson", C("rim_crimson", new Color(1f, 0.90f, 0.60f)));
                m.SetColor("_ThickCol", C("thick_col", new Color(0.80f, 0.55f, 0.15f))); m.SetColor("_ShadowTint", C("shadow_tint", new Color(0.98f, 0.92f, 0.62f)));
            }
            else
            {
                // (the lead's round-4 tuning: a clearer, more saturated coral and rose)
                m.SetColor("_TransCoral", C("trans_coral", new Color(0.97f, 0.40f, 0.46f))); m.SetColor("_TransRose", C("trans_rose", new Color(0.94f, 0.22f, 0.38f))); m.SetColor("_TransCrimson", C("trans_crimson", new Color(0.80f, 0.12f, 0.28f)));
                m.SetColor("_BaseCoral", C("base_coral", new Color(0.90f, 0.40f, 0.46f))); m.SetColor("_BaseRose", C("base_rose", new Color(0.74f, 0.22f, 0.34f))); m.SetColor("_BaseCrimson", C("base_crimson", new Color(0.62f, 0.12f, 0.22f)));
                m.SetColor("_Tip", C("tip", new Color(0.95f, 0.84f, 0.84f))); m.SetColor("_Root", C("root", new Color(0.62f, 0.16f, 0.30f)));
                m.SetColor("_Rim", C("rim", new Color(0.98f, 0.86f, 0.84f))); m.SetColor("_RimCrimson", C("rim_crimson", new Color(0.95f, 0.45f, 0.55f)));
                m.SetColor("_ThickCol", C("thick_col", new Color(0.55f, 0.12f, 0.22f))); m.SetColor("_ShadowTint", C("shadow_tint", new Color(0.94f, 0.68f, 0.74f)));
            }
            m.SetFloat("_TipAmt", F("tip_amt", 0.3f)); m.SetFloat("_TipFrom", F("tip_from", 0.6f));
            m.SetFloat("_RimAmt", F("rim_amt", 0.45f)); m.SetFloat("_RimW", F("rim_w", 0.08f));
            m.SetFloat("_RootAmt", F("root_amt", 0.35f)); m.SetFloat("_RootLen", F("root_len", 0.35f));
            m.SetFloat("_Mix", F("mix", 0.62f)); m.SetFloat("_CrimsonPale", F("crimson_pale", 0.7f));
            m.SetFloat("_RimGlow", F("rim_glow", 0.5f)); m.SetFloat("_VarJitter", F("var_jitter", 0.25f));
            m.SetFloat("_VarOffset", F("var_offset", 0f));
            // (2026-12-01) each flower a little lighter or darker, more or less saturated than its neighbours (+- these shares)
            m.SetFloat("_ValJitter", F("val_jitter", 0.12f)); m.SetFloat("_SatJitter", F("sat_jitter", 0.15f));
            // the layer steps (no 'under' in the export): petals on the side of the head away from the sun go one / two
            // steps deeper; each step keeps under_pass x shadow_tint of the light
            m.SetFloat("_UnderK", F("under", 0.45f)); m.SetFloat("_UnderA", F("under_a", 0.15f)); m.SetFloat("_UnderB", F("under_b", 0.6f));
            m.SetFloat("_UnderSoft", F("under_soft", 0.08f)); m.SetFloat("_UnderPass", F("under_pass", 0.55f));
            m.SetFloat("_RimBoost", F("rim_boost", 0f)); m.SetFloat("_ShadowPass", F("shadow_pass", 0.38f));
            m.SetFloat("_Bright", F("bright", 1.12f));
        }

        /// <summary>Where F9 puts its screenshots: the exe is Builds/LuluLab/LuluLab.exe, so &lt;project&gt;/Logs/alpine_manual.</summary>
        public static string ManualShotDir => Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Application.dataPath), "..", "..", "Logs", "alpine_manual"));

        IEnumerator ManualShot()
        {
            string d = ManualShotDir;
            try { Directory.CreateDirectory(d); } catch (System.Exception e) { Debug.LogWarning("[Alpine] F9: " + e.Message); yield break; }
            yield return new WaitForEndOfFrame();
            string file = Path.Combine(d, $"alpine_{System.DateTime.Now:yyyyMMdd_HHmmss}_s{Mathf.RoundToInt(curProgress):000}_dawn{dawn:0.00}.png");
            ScreenCapture.CaptureScreenshot(file);
            Debug.Log("[Alpine] F9 screenshot " + file);
        }

        // ---------------------------------------------------------------- every frame
        /// <summary>Chapter 1: how far along the route Lulu has come (m), the most so far (never back).</summary>
        public float Progress => curProgress;
        public float MaxProgress => maxProgress;

        void Update()
        {
            if (chapterMode)
            {
                ChapterWake();
                if (state != State.Active) return;
                RouteUpdate();
                if (!RouteDawnOn || (Game.I != null && Game.I.chapter == Lulu.Chapter.Epilogue))
                    dawn = Mathf.MoveTowards(dawn, dawnTarget, Time.deltaTime * dawnSpeed);
                Apply();
                return;
            }
            var kb = UnityEngine.InputSystem.Keyboard.current;
            // T: manual (day <-> dawn); T again: back to the route's time line
            if (mode == null && kb != null && kb.tKey.wasPressedThisFrame)
            {
                manualDawn = !manualDawn;
                if (manualDawn) dawnTarget = dawn > 0.5f ? 0f : 1f;
            }
            // F9: a screenshot of what is on screen, into <project>/Logs/alpine_manual (two folders up from the exe)
            if (mode == null && kb != null && kb.f9Key.wasPressedThisFrame) StartCoroutine(ManualShot());
            RouteUpdate();
            if (!(Live && RouteDawnOn)) dawn = Mathf.MoveTowards(dawn, dawnTarget, Time.deltaTime * dawnSpeed);
            Apply();
            if (mode == null) frameTimes.Add(Time.unscaledDeltaTime);
        }

        static readonly int SunDirId = Shader.PropertyToID("_AlpineSunDir");

        public void Apply()
        {
            float d = dawn;
            dawnSpeed = P.F("unity.dawn_speed", 0.5f);
            Shader.SetGlobalFloat("_AlpineDawn", d);

            // the sun
            var dirD = P.V3("sun.day.direction", new Vector3(0.464f, 0.5878f, 0.6627f)).normalized;
            var dirN = P.V3("sun.dawn.direction", dirD).normalized;
            var toSun = Vector3.Slerp(dirD, dirN, d).normalized;
            if (P.Has("unity.sun.direction")) toSun = P.V3("unity.sun.direction", toSun).normalized;
            var sunDay = LinC("sun.day.colour", Color.white) * P.F("sun.day.strength", 3.2f);
            var sunDawn = LinC("sun.dawn.colour", new Color(0.85f, 0.94f, 1f)) * P.F("sun.dawn.strength", 1.3f);
            var sunCol = L(sunDay, sunDawn, d) * P.F("unity.sun.k", 1f);
            Shader.SetGlobalVector(SunDirId, new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            Shader.SetGlobalVector("_AlpineSunCol", sunCol);
            var sunH = new Vector2(toSun.x, toSun.z);
            sunH = sunH.sqrMagnitude > 1e-6f ? sunH.normalized : new Vector2(0f, 1f);
            if (sun != null)
            {
                sun.transform.rotation = Quaternion.LookRotation(-toSun);
                // (Lulu's old shader takes this light: at dawn pushed to blue-violet so she sinks into the blue hour)
                var sc = L(LinC("sun.day.colour", Color.white), Lin(SrgbC("unity.light.dawn_colour", new Color(0.45f, 0.52f, 0.95f))), d);
                sun.color = ToSrgb(sc);
                sun.intensity = Mathf.Lerp(P.F("unity.light.intensity", 1.1f), P.F("unity.light.dawn_intensity", 0.22f), d);
                sun.shadows = LightShadows.Soft;
                sun.shadowStrength = Mathf.Lerp(P.F("unity.light.shadow", 1f), P.F("unity.light.dawn_shadow", 0.35f), d);
            }

            // the sky the camera sees
            string a = "sky.day.", b = "sky.dawn.";
            Shader.SetGlobalVector("_AlpineSkyHor", L(LinC(a + "horizon", new Color(0.95f, 0.94f, 0.88f)), LinC(b + "horizon", new Color(0.74f, 0.76f, 0.95f)), d));
            Shader.SetGlobalVector("_AlpineSkyMid", L(LinC(a + "mid", new Color(0.74f, 0.85f, 0.95f)), LinC(b + "mid", new Color(0.5f, 0.58f, 0.93f)), d));
            Shader.SetGlobalVector("_AlpineSkyZen", L(LinC(a + "zenith", new Color(0.42f, 0.62f, 0.9f)), LinC(b + "zenith", new Color(0.3f, 0.4f, 0.82f)), d));
            Shader.SetGlobalVector("_AlpineSkyGlow", L(LinC(a + "sun_glow", new Color(1f, 0.97f, 0.88f)), LinC(b + "sun_glow", new Color(0.92f, 0.82f, 0.92f)), d));
            Shader.SetGlobalVector("_AlpineSkyK", new Vector4(
                Mathf.Lerp(P.F(a + "mid_el", 0.22f), P.F(b + "mid_el", 0.22f), d), Mathf.Lerp(P.F(a + "top_el", 0.8f), P.F(b + "top_el", 0.8f), d),
                Mathf.Lerp(P.F(a + "sun_glow_amt", 0.45f), P.F(b + "sun_glow_amt", 0.18f), d), Mathf.Lerp(P.F(a + "sun_glow_w", 0.5f), P.F(b + "sun_glow_w", 0.5f), d)));
            Shader.SetGlobalVector("_AlpineSkySunH", new Vector4(sunH.x, sunH.y, Mathf.Lerp(P.F(a + "show", 1f), P.F(b + "show", 1f), d) * P.F("unity.sky.k", 1f), 0f));
            var pf = P.V3("sky.plate.forward", new Vector3(-0.0578f, 0.0698f, 0.9959f));
            var pr = P.V3("sky.plate.right", new Vector3(0.9983f, 0f, 0.0579f));
            var pu = P.V3("sky.plate.up", new Vector3(0.004f, 0.9976f, -0.0696f));
            var res = P.V2("sky.plate.res", new Vector2(2752, 1536));
            Shader.SetGlobalVector("_AlpinePlateF", pf); Shader.SetGlobalVector("_AlpinePlateR", pr); Shader.SetGlobalVector("_AlpinePlateU", pu);
            Shader.SetGlobalVector("_AlpinePlateK", new Vector4(P.F("sky.plate.lens", 14f) / P.F("sky.plate.sensor", 36f), res.x / Mathf.Max(res.y, 1f), P.F("sky.plate.fade_w", 0.3f), P.F("unity.sky.plate_k", 1f)));
            var skyTint = LinC("sky.dawn_camera_grade.sky_tint", new Color(0.8f, 0.82f, 1f));
            Shader.SetGlobalVector("_AlpineSkyGrade", new Vector4(skyTint.x, skyTint.y, skyTint.z, P.F("sky.dawn_camera_grade.sky_desat", 0.4f)));
            // the plate over the gradient: all of it by day; at dawn (graded) this much of it over the dawn gradient
            if (skyMaterial != null) skyMaterial.SetFloat("_PlateOn", Mathf.Lerp(P.F("unity.sky.plate", 1f), P.F("unity.sky.plate_dawn", 1f), d));

            // the sky's light on the plants
            float lightD = P.F(a + "light", 0.55f), lightN = P.F(b + "light", 1.3f);
            Shader.SetGlobalVector("_AlpineSkyLow", L(LinC(a + "light_low", new Color(0.3f, 0.34f, 0.24f)) * lightD, LinC(b + "light_low", new Color(0.14f, 0.2f, 0.5f)) * lightN, d));
            Shader.SetGlobalVector("_AlpineSkyTop", L(LinC(a + "light_top", new Color(0.6f, 0.76f, 0.9f)) * lightD, LinC(b + "light_top", new Color(0.28f, 0.4f, 0.95f)) * lightN, d));
            Shader.SetGlobalVector("_AlpineBackCol", L(LinC(a + "back_col", new Color(0.78f, 0.9f, 0.5f)) * (P.F(a + "back", 3f) * lightD), LinC(b + "back_col", new Color(0.5f, 0.72f, 1f)) * (P.F(b + "back", 1.6f) * lightN), d));
            float be = P.F("unity.plant.back_elev", 0.2f);
            var backDir = new Vector3(sunH.x * Mathf.Sqrt(1f - be * be), be, sunH.y * Mathf.Sqrt(1f - be * be));
            Shader.SetGlobalVector("_AlpineBackDir", backDir);
            // Cycles: a sun of strength S lights a white diffuse face to S / pi (the sky's radiance needs no pi)
            Shader.SetGlobalVector("_AlpinePlantK", new Vector4(P.F("unity.plant.sun_k", 1f / Mathf.PI), P.F("unity.plant.sky_k", 1f), P.F("unity.plant.back_k", 0.3f), P.F("unity.plant.shadow", 1f)));
            Shader.SetGlobalFloat("_AlpineGrassK", P.F("unity.grass_k", 0.9f));
            Shader.SetGlobalFloat("_AlpinePetalK", P.F("unity.petal_k", 1f));
            Shader.SetGlobalFloat("_AlpineFloorK", P.F("unity.floor_k", 0.85f));
            Shader.SetGlobalVector("_AlpinePetalDawn", new Vector4(P.F("unity.petal.dawn_sat", 0.8f), P.F("unity.petal.dawn_k", 0.9f), 0f, 0f));
            var wind = P.V4("unity.wind", new Vector4(0.05f, 1.3f, 0.5f, 0.5f));
            // chapter 1: still until the first wind of the game (Wind.Strength 0 -> 1 over 3 s, H04)
            if (chapterMode) wind.x *= Mathf.Clamp01(Wind.Strength);
            Shader.SetGlobalVector("_AlpineWind", wind);
            var lp = Game.I != null && Game.I.lulu != null ? Game.I.lulu.transform.position : new Vector3(0f, -9999f, 0f);
            float clear = P.F("unity.flora.lulu_clear", P.F("scatter.BL_SCATTER_SHOT.start.lulu_clear", P.F("scatter.BL_SCATTER.lulu_clear", 2.2f)));
            Shader.SetGlobalVector("_AlpineLuluClear", new Vector4(lp.x, lp.y, lp.z, clear));
            // (chapter 1: the flowers at his feet are kept, they are the flower road; only the grass is shorter there)
            Shader.SetGlobalVector("_AlpineLuluClearK", new Vector4(P.F("unity.flora.grass_short", P.F("scatter.BL_SCATTER.grass_short", 0.7f)), chapterMode ? 1f : 0f, 0f, 0f));
            // chapter 1: during a calibration close-up the plants between him and the camera are pressed low
            float focusW = chapterMode && Game.I != null && Game.I.cam != null ? Game.I.cam.FocusWeight * P.F("unity.chapter.focus_clear", 1f) : 0f;
            Shader.SetGlobalVector("_AlpineFocus", new Vector4(lp.x, lp.y, lp.z, focusW));
            if (chapterMode && dof != null) dof.mode.overrideState = focusW < 0.01f;
            float fadeEnd = flora != null ? flora.maxDist : 160f;
            Shader.SetGlobalVector("_AlpineDistFade", P.V4("unity.flora.fade", new Vector4(190f, fadeEnd, 0f, 0f)));
            Shader.SetGlobalVector("_AlpineNearFade", nearFadeOff ? Vector4.zero : P.V4("unity.flora.near_fade", new Vector4(0.35f, 0.9f, 0f, 0f)));
            Shader.SetGlobalVector("_AlpineNearDetail", P.V4("unity.plant.near_detail", new Vector4(0.6f, 3f, 0.12f, 0.12f)));
            Shader.SetGlobalVector("_AlpineBladeFront", P.V4("unity.blade.front", new Vector4(0.18f, 0.3f, 0.5f, 0f)));
            // cloud shadows drifting over the meadow (grass, flowers, the floor's grass layer)
            float cs = Mathf.Max(P.F("unity.cloud_shadow.scale", 90f), 1f);
            Shader.SetGlobalVector("_AlpineCloud", new Vector4(1f / cs, P.F("unity.cloud_shadow.cover", 0.35f), P.F("unity.cloud_shadow.soft", 0.3f),
                P.F("unity.cloud_shadow.amount", 0.2f) * Mathf.Lerp(1f, P.F("unity.cloud_shadow.dawn_k", 0.3f), d)));
            Shader.SetGlobalVector("_AlpineCloudTint", Lin(SrgbC("unity.cloud_shadow.tint", new Color(0.93f, 0.97f, 1.06f))));
            Shader.SetGlobalVector("_AlpineCloudWind", P.V4("unity.cloud_shadow.wind", new Vector4(1.5f, 0.8f, 0f, 0f)));
            SetGrassLayer(d);
            SetTower(d);
            // the cloud sea where it drapes steep bumps: a procedural cloud instead of the stretched paint
            float seaScale = Mathf.Max(P.F("unity.sea.scale", 140f), 1f);
            var seaNy = P.V2("unity.sea.steep", new Vector2(0.9f, 0.985f));    // (0.55..0.85 left the draped bump's streaks: the paint stretches on gentle slopes too)
            Shader.SetGlobalVector("_AlpineSea", new Vector4(P.F("unity.sea.amount", 1f), seaNy.x, seaNy.y, 1f / seaScale));
            Shader.SetGlobalVector("_AlpineSeaLit", Lin(SrgbC("unity.sea.lit", P.Col("cloud_sea.BL_CLOUD.sea_col", new Color(1f, 0.95f, 0.84f)))));
            var trough = Lin(SrgbC("unity.sea.trough", new Color(0.76f, 0.80f, 0.93f)));
            trough.w = P.F("unity.sea.keep", 0.1f);
            Shader.SetGlobalVector("_AlpineSeaTrough", trough);

            // the day air and haze
            Shader.SetGlobalVector("_AlpineAirWarm", LinC("air.AIR.warm", new Color(0.93f, 0.93f, 0.87f)));
            Shader.SetGlobalVector("_AlpineAirCool", LinC("air.AIR.cool", new Color(0.74f, 0.83f, 0.95f)));
            Shader.SetGlobalVector("_AlpineAir", new Vector4(P.F("air.AIR.max", 0.45f) * P.F("air.AIR.on", 1f) * P.F("unity.air_k", 1f), Ln(P.F("air.AIR.near", 2500f)), Ln(P.F("air.AIR.far", 16000f)), 0f));
            Shader.SetGlobalVector("_AlpineHazeCol", LinC("air.HAZE.col", new Color(0.88f, 0.93f, 0.58f)));
            var he = P.V2("air.HAZE.elev", new Vector2(0.04f, 0.14f));
            Shader.SetGlobalVector("_AlpineHaze", new Vector4(P.F("air.HAZE.amt", 0.6f) * P.F("air.HAZE.on", 1f) * P.F("unity.haze_k", 0.6f), P.F("air.HAZE.d0", 10f), P.F("air.HAZE.d1", 45f), P.F("air.HAZE.d2", 220f)));
            Shader.SetGlobalVector("_AlpineHaze2", new Vector4(P.F("air.HAZE.d3", 700f), P.F("air.HAZE.sun_from", -0.1f), he.x, he.y));

            // dawn
            string dp = "dawn.params.", dc = "dawn.colours.";
            var dairCol = LinC("dawn.air_at_dawn.colour", new Color(0.66f, 0.74f, 0.96f));
            if (P.F("unity.dawn.grade_air", 1f) > 0.5f) dairCol = GradeCpu(dairCol);
            Shader.SetGlobalVector("_AlpineDAirCol", dairCol);
            Shader.SetGlobalVector("_AlpineDAir", new Vector4(P.F("dawn.air_at_dawn.max", 0.35f) * P.F("unity.dawn.air_k", 1f), Ln(P.F("dawn.air_at_dawn.near", 800f)), Ln(P.F("dawn.air_at_dawn.far", 16000f)), 0f));
            Shader.SetGlobalVector("_AlpineGrade", new Vector4(P.F(dp + "unlit_desat", 0.3f), P.F(dp + "unlit_k", 0.86f), P.F(dp + "painted_dawn", 0.5f), P.F(dp + "peak_paint", 0.9f)));
            Shader.SetGlobalVector("_AlpineGradeTint", LinC(dc + "unlit_tint", new Color(0.45f, 0.6f, 1f)));
            var pz = P.V2(dp + "peak_z", new Vector2(1800f, 2700f));
            Shader.SetGlobalVector("_AlpinePeak", new Vector4(pz.x, pz.y, P.F(dp + "peak_noise", 200f), P.F(dp + "peak_noise_size", 700f)));
            var wd = P.V3("dawn.warm_dir", new Vector3(0.9305f, 0.1392f, 0.3387f)).normalized;
            Shader.SetGlobalVector("_AlpinePeakDir", wd);
            Shader.SetGlobalVector("_AlpinePeakCol", LinC(dc + "peak_col", new Color(1f, 0.74f, 0.62f)));
            var wf = P.V2(dp + "warm_face", new Vector2(0.3f, 0.7f));
            Shader.SetGlobalVector("_AlpinePeakK", new Vector4(wf.x, wf.y, P.F(dp + "peak_k", 1f), P.F(dp + "peak_add", 0.6f)));
            var sd = P.V2(dp + "shade_d", new Vector2(40f, 400f));
            Shader.SetGlobalVector("_AlpineShade", new Vector4(P.F(dp + "shade", 0.42f), Ln(sd.x), Ln(sd.y), 0f));
            Shader.SetGlobalVector("_AlpineShadeCol", LinC(dc + "shade_col", new Color(0.1f, 0.15f, 0.42f)));
            bool so = P.Has(dp + "shade_out");
            var sod = P.V2(dp + "shade_out", new Vector2(1500f, 6000f));
            Shader.SetGlobalVector("_AlpineShadeOut", new Vector4(Ln(sod.x), Ln(sod.y), so ? 1f : 0f, 0f));
            var md = P.V2(dp + "mist_d", new Vector2(120f, 900f));
            Shader.SetGlobalVector("_AlpineMist", new Vector4(P.F(dp + "mist", 0.6f), Ln(md.x), Ln(md.y), 0f));
            Shader.SetGlobalVector("_AlpineMistCol", LinC(dc + "mist_col", new Color(0.66f, 0.8f, 1f)));
            Shader.SetGlobalVector("_AlpineMistZ", P.V2(dp + "mist_z", new Vector2(-60f, 140f)));
            var fd = P.V2(dp + "fog_d", new Vector2(250f, 8000f));
            Shader.SetGlobalVector("_AlpineFog", new Vector4(P.F(dp + "fog", 0.75f), Ln(fd.x), Ln(fd.y), 0f));
            Shader.SetGlobalVector("_AlpineFogCol", LinC(dc + "fog_col", new Color(0.62f, 0.78f, 1f)));
            Shader.SetGlobalVector("_AlpineFogZ", P.V2(dp + "fog_z", new Vector2(-150f, 1400f)));
            Shader.SetGlobalVector("_AlpineDawnK", new Vector4(P.F("unity.dawn.surface_k", 1f), P.F("unity.dawn.grade_k", 1f), 0f, 0f));

            // the post-processing: Blender's "Standard" view, so by default no curve, no bloom, no vignette
            if (tone != null)
            {
                int tm = (int)P.F("unity.post.tonemap", 0f);
                tone.mode.Override(tm == 1 ? TonemappingMode.Neutral : tm == 2 ? TonemappingMode.ACES : TonemappingMode.None);
                bloomFx.intensity.Override(P.F("unity.post.bloom", 0f));
                bloomFx.threshold.Override(P.F("unity.post.bloom_threshold", 1f));
                if (vig != null) vig.intensity.Override(P.F("unity.post.vignette", 0f));
                // the dawn's +0.4 stop (FORMAT §8: not baked into the textures) comes in with _AlpineDawn
                color.postExposure.Override(Mathf.Lerp(P.F("unity.post.day_exposure", P.F("sun.day.exposure", 0f)), P.F("unity.post.dawn_exposure", P.F("sun.dawn.exposure", 0.4f)), d) + P.F("unity.post.exposure", 0f));
                color.saturation.Override(P.F("unity.post.saturation", 0f));
                color.contrast.Override(P.F("unity.post.contrast", 0f));
            }
            if (PostFX.I != null) PostFX.I.glare = 0f;
            Shader.SetGlobalFloat("_LuluPainterly", P.F("unity.kuwahara", 1f));
            // (6 broke the flowers and the rock bands into a blocky plaid: this filter's squares are sampled 4 x 4)
            Shader.SetGlobalFloat("_LuluPainterlyRadius", P.F("unity.kuwahara_radius", 2f));

            // what the old shaders (Lulu herself) read from TimeOfDay
            var shade = L(Lin(SrgbC("unity.lulu.shade", new Color(0.56f, 0.62f, 0.80f))), Lin(SrgbC("unity.lulu.dawn_shade", new Color(0.20f, 0.23f, 0.50f))), d);
            Color shadeC = ToSrgb(shade);
            Shader.SetGlobalColor("_LuluShadeColor", shadeC);
            Shader.SetGlobalColor("_LuluSkyColor", ToSrgb(L(LinC(a + "zenith", new Color(0.42f, 0.62f, 0.9f)), LinC(b + "zenith", new Color(0.3f, 0.4f, 0.82f)), d)));
            float feet = Game.I != null && Game.I.lulu != null ? Game.I.lulu.transform.position.y : 0f;
            Shader.SetGlobalVector("_LuluMist", new Vector4(feet + 0.6f, 0f, 1f / 7f, 14f));
            Shader.SetGlobalVector("_LuluAerial", new Vector4(0.8f, 0.85f, 0.9f, 0f));
            Shader.SetGlobalVector("_LuluAerialSun", Vector4.zero);
            Shader.SetGlobalVector("_LuluSunDir", new Vector4(toSun.x, toSun.y, toSun.z, 0f));
            Shader.SetGlobalColor("_LuluGroundTint", Color.white);
            Shader.SetGlobalFloat("_LuluGroundHaze", 1f);
            RenderSettings.ambientMode = AmbientMode.Flat;
            RenderSettings.ambientLight = shadeC;
            RenderSettings.fog = false;
            var cam = Camera.main;
            if (cam != null) cam.backgroundColor = ToSrgb(L(LinC(a + "horizon", Color.white), LinC(b + "horizon", Color.white), d));
        }

        /// <summary>The floor's far grass layer (AlpineStatic ALFloorGrass): the blade's colours (blade.*), how much and where.</summary>
        void SetGrassLayer(float d)
        {
            string b = "blade.", u = "unity.floor.grass_";
            Vector4 C(string k, Color def) => Lin(P.Has("unity.blade." + k) ? SrgbC("unity.blade." + k, def) : SrgbC(b + k, def));
            Shader.SetGlobalVector("_AlpineGLBase", C("base", new Color(0.30f, 0.44f, 0.18f)));
            Shader.SetGlobalVector("_AlpineGLTrans", C("trans", new Color(0.68f, 0.82f, 0.38f)));
            Shader.SetGlobalVector("_AlpineGLTrans2", C("trans2", new Color(0.44f, 0.60f, 0.22f)));
            Shader.SetGlobalVector("_AlpineGLPatch", C("patch_col", new Color(0.26f, 0.40f, 0.12f)));
            Shader.SetGlobalVector("_AlpineGLTip", C("tip_col", new Color(0.88f, 0.94f, 0.52f)));
            Shader.SetGlobalVector("_AlpineGLGround", C("ground", new Color(0.36f, 0.56f, 0.20f)));
            Shader.SetGlobalVector("_AlpineGLGround2", C("ground2", new Color(0.26f, 0.44f, 0.17f)));
            // (2026-12-01: was 12..45 m and normal y 0.7..0.77 from the JSON's wall.params.grass_nz; nearer and on steeper
            // ground now, so the rock's flat green foot gets the painted grass too. Legacy: unity.floor.grass_from [12, 45],
            // unity.floor.grass_up [0.7, 0.77])
            var from = P.V2(u + "from", new Vector2(5f, 22f));
            var strokeFade = P.V2(u + "stroke_fade", new Vector2(150f, 450f));
            Shader.SetGlobalVector("_AlpineGLK", new Vector4(P.F(u + "amount", 0.85f), P.F(u + "mix", 0.45f), P.F(u + "ground", 0.5f), P.F(u + "stroke", 0.6f)));
            Shader.SetGlobalVector("_AlpineGLP", new Vector4(P.F(u + "patch_scale", P.F("blade.patch_scale", 0.25f)), P.F("blade.patch_lo", 0.42f), P.F("blade.patch_hi", 0.6f), P.F("blade.patch_amt", 0.7f)));
            Shader.SetGlobalVector("_AlpineGLD", new Vector4(from.x, from.y, strokeFade.x, strokeFade.y));
            Shader.SetGlobalVector("_AlpineGLS", new Vector4(P.F(u + "stroke_across", 2.5f), P.F(u + "stroke_along", 0.12f), P.F(u + "shadow_ref", 1.1f), P.F(u + "shadow", 0.85f)));
            var nz = P.V2(u + "up", new Vector2(0.6f, 0.72f));
            Shader.SetGlobalVector("_AlpineGLM", new Vector4(nz.x, nz.y, P.F(u + "green_only", 0.5f), P.F(u + "patch_drop", 0.15f)));
        }

        /// <summary>The white tower: white (a little warm) by day, a pale blue-white a step above the sky at dawn, never
        /// thinner than min_px on screen, half the air and the dawn layers.</summary>
        void SetTower(float d)
        {
            Shader.SetGlobalVector("_AlpineTowerDay", Lin(SrgbC("unity.tower.day", new Color(1.0f, 0.97f, 0.92f))) * P.F("unity.tower.bright", 1f));
            Shader.SetGlobalVector("_AlpineTowerDawn", Lin(SrgbC("unity.tower.dawn", new Color(0.86f, 0.90f, 1.0f))) * P.F("unity.tower.bright", 1f));
            Shader.SetGlobalVector("_AlpineTowerK", new Vector4(P.F("unity.tower.min_px", 2.5f), P.F("unity.tower.air_k", 0.5f), P.F("unity.tower.dawn_layers", 0.5f), P.F("unity.tower.shade", 0.85f)));
            var tp = P.V3("tower.position_base", new Vector3(-4000f, -533f, 13500f));
            Shader.SetGlobalVector("_AlpineTowerAxis", new Vector4(tp.x, tp.y, tp.z, 0f));
        }

        // ---------------------------------------------------------------- shots
        static readonly string[] ShotOrder = { "start", "follow", "ridge", "edge", "vista", "flowers", "turn_side", "turn_back", "overview" };

        IEnumerator WaitFlora(int extraFrames)
        {
            // the cells round the new camera position: wait until they are filled
            yield return null; yield return null;
            float t0 = Time.realtimeSinceStartup;
            while (flora != null && flora.Pending > 0 && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            for (int i = 0; i < extraFrames; i++) yield return null;
        }

        IEnumerator Measure(int frames, List<float> into)
        {
            for (int i = 0; i < frames; i++) { yield return null; into.Add(Time.unscaledDeltaTime); }
        }

        void Freeze(out LuluCamera lc)
        {
            lc = Game.I != null ? Game.I.cam : FindAnyObjectByType<LuluCamera>();
            if (lc != null) lc.enabled = false;
        }

        void PlaceLulu(Vector3 pos, float yaw)
        {
            var g = Game.I;
            if (g == null || g.lulu == null) return;
            g.lulu.Teleport(pos, yaw);
            g.lulu.Attach(null, MoveMode.Locked);
        }

        IEnumerator Shots()
        {
            Directory.CreateDirectory(outDir);
            while (Game.I == null || Game.I.lulu == null) yield return null;
            yield return new WaitForSeconds(1f);
            Freeze(out _);
            var cam = Camera.main;
            string time = Arg("-alpine-time");
            string tname = string.IsNullOrEmpty(time) ? "day" : time;
            var only = Arg("-alpine-only");
            var onlySet = string.IsNullOrEmpty(only) ? null : new HashSet<string>(only.Split(','));
            var log = new StringBuilder();
            var all = new List<float>();
            log.Append("time ").Append(tname).Append(" dawn ").Append(dawn.ToString("0.00", CultureInfo.InvariantCulture)).Append('\n');
            if (flora != null) log.Append("flora: max_dist ").Append(flora.maxDist).Append(" m, instance cap ").Append(flora.maxInstances).Append('\n');
            foreach (var name in ShotOrder)
            {
                if (onlySet != null && !onlySet.Contains(name)) continue;
                string c = "shots.cams." + name + ".";
                if (!P.Has(c + "position")) continue;
                var pos = P.V3(c + "position", Vector3.zero);
                var fwd = P.V3(c + "forward", Vector3.forward);
                var up = P.V3(c + "up", Vector3.up);
                float fov = P.F(c + "vertical_fov", 49.4f);
                if (P.Has(c + "lulu.position")) PlaceLulu(P.V3(c + "lulu.position", pos), P.F(c + "lulu.yaw", 0f));
                cam.transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd, up));
                cam.fieldOfView = fov;
                yield return WaitFlora(8);
                var ft = new List<float>();
                yield return Measure(30, ft);
                all.AddRange(ft);
                string file = Path.Combine(outDir, tname + "_" + name + ".png");
                ScreenCapture.CaptureScreenshot(file);
                yield return null; yield return null; yield return null;
                float ms = Avg(ft) * 1000f;
                log.Append(name).Append(": ").Append(ms.ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms/frame, instances ")
                   .Append(flora != null ? flora.VisibleInstances + " drawn / " + flora.TotalInstances + " built" : "-").Append('\n');
                Debug.Log("[Alpine] shot " + file + " " + ms.ToString("0.0", CultureInfo.InvariantCulture) + " ms");
            }
            // chapter 1's fluff ball (only with -alpine-only fluff; the lab scene carries a hidden prop_fluffball): 2.5 m
            // ahead of Lulu at the start, a little right; near (1.3 m), the default follow camera, far (20 m); the sun is
            // ahead, so all three are backlit
            if (fluffSample != null && onlySet != null && onlySet.Contains("fluff"))
            {
                Vector3 lp = P.V3("shots.cams.start.lulu.position", Vector3.zero);
                Vector3 f = P.V3("shots.cams.start.lulu.forward", Vector3.forward); f.y = 0f; f.Normalize();
                Vector3 r = new Vector3(f.z, 0f, -f.x);
                PlaceLulu(lp, P.F("shots.cams.start.lulu.yaw", 0f));
                Vector3 b = lp + f * 2.5f + r * 0.8f;
                if (Physics.Raycast(b + Vector3.up * 50f, Vector3.down, out var hb, 100f, 1 << 8)) b = hb.point;
                fluffSample.SetActive(true);
                fluffSample.transform.position = b + Vector3.up * 0.33f;
                fluffSample.transform.rotation = Quaternion.LookRotation(f);
                Vector3 c = fluffSample.transform.position;
                var views = new (string name, Vector3 pos, Vector3 at, float fov)[]
                {
                    ("fluff_near", c - f * 2.2f + r * 0.5f + Vector3.up * 0.35f, c, 40f),
                    ("fluff_default", lp - f * 7f - r * 0.5f + Vector3.up * 1.2f, lp + f * 30f + Vector3.up * 2.8f, P.F("shots.cams.start.vertical_fov", 49.4f)),
                    ("fluff_far", c - f * 20f + Vector3.up * 2.2f, c + Vector3.up * 0.3f, 35f),
                };
                foreach (var v in views)
                {
                    cam.transform.SetPositionAndRotation(v.pos, Quaternion.LookRotation(v.at - v.pos));
                    cam.fieldOfView = v.fov;
                    yield return WaitFlora(8);
                    string file = Path.Combine(outDir, tname + "_" + v.name + ".png");
                    ScreenCapture.CaptureScreenshot(file);
                    yield return null; yield return null; yield return null;
                    log.Append(v.name).Append('\n');
                }
                fluffSample.SetActive(false);
            }
            // the rocks: the main rock of the group nearest the start, from 5 m off at 1.2 m, Lulu beside it for scale
            if (rockList.Count > 0 && (onlySet == null || onlySet.Contains("rocks")))
            {
                Vector3 st = P.V3("shots.cams.start.lulu.position", Vector3.zero);
                var best = rockList[0];
                float bd = float.MaxValue;
                foreach (var r in rockList) if (r.main && (r.t.position - st).sqrMagnitude < bd) { bd = (r.t.position - st).sqrMagnitude; best = r; }
                Vector3 rp = best.t.position;
                Vector3 toStart = st - rp; toStart.y = 0f; toStart = toStart.sqrMagnitude > 1e-3f ? toStart.normalized : Vector3.back;
                Vector3 cp = rp + toStart * 5f;
                float gy = Physics.Raycast(cp + Vector3.up * 50f, Vector3.down, out var hit, 100f, 1 << 8) ? hit.point.y : rp.y;
                cp.y = gy + 1.2f;
                Vector3 side = Vector3.Cross(Vector3.up, toStart).normalized;
                Vector3 lpos = rp + side * 2f + toStart * 1.5f;
                if (Physics.Raycast(lpos + Vector3.up * 50f, Vector3.down, out var hl, 100f, 1 << 8)) lpos.y = hl.point.y;
                PlaceLulu(lpos, Quaternion.LookRotation(-toStart).eulerAngles.y);
                cam.transform.SetPositionAndRotation(cp, Quaternion.LookRotation(rp + Vector3.up * best.above * 0.4f - cp));
                cam.fieldOfView = P.F("shots.cams.start.vertical_fov", 49.4f);
                yield return WaitFlora(8);
                string file = Path.Combine(outDir, tname + "_rocks.png");
                ScreenCapture.CaptureScreenshot(file);
                yield return null; yield return null; yield return null;
                log.Append($"rocks: {rockList.Count} placed; shot the group at ({rp.x:0.0}, {rp.y:0.0}, {rp.z:0.0}), its main rock {best.above:0.00} m above ground\n");
            }
            log.Append("average ").Append((Avg(all) * 1000f).ToString("0.0", CultureInfo.InvariantCulture)).Append(" ms/frame (")
               .Append((1f / Mathf.Max(Avg(all), 1e-4f)).ToString("0", CultureInfo.InvariantCulture)).Append(" fps) at ").Append(Screen.width).Append('x').Append(Screen.height).Append('\n');
            File.WriteAllText(Path.Combine(outDir, "done.txt"), log.ToString());
            Debug.Log("[Alpine] shots done\n" + log);
            yield return null;
            Application.Quit();
        }

        static float Avg(List<float> l) { if (l.Count == 0) return 0f; float s = 0; foreach (var x in l) s += x; return s / l.Count; }

        IEnumerator Walk()
        {
            Directory.CreateDirectory(outDir);
            while (Game.I == null || Game.I.lulu == null) yield return null;
            yield return new WaitForSeconds(1f);
            Freeze(out _);
            var cam = Camera.main;
            cam.fieldOfView = P.F("unity.walk.fov", 49.4f);
            int n = Mathf.Max(2, (int)TimeValueInt(Arg("-alpine-n"), 8));
            int count = (int)P.F("route.points.count", 0f);
            string tname = string.IsNullOrEmpty(Arg("-alpine-time")) ? "day" : Arg("-alpine-time");
            var log = new StringBuilder();
            var all = new List<float>();
            if (count < 2) { log.Append("no route in the JSON\n"); }
            else
            {
                float length = P.F("route.length", 399f);
                float eye = P.F("unity.walk.eye", 1.6f);
                string[] dirs = { "front", "left", "right", "back" };
                float[] yaws = { 0f, -90f, 90f, 180f };
                // -alpine-yaws "180,135,225": the directions (deg from the way forward) instead of the four
                string ya = Arg("-alpine-yaws");
                if (!string.IsNullOrEmpty(ya))
                {
                    var parts = ya.Split(',');
                    var yl = new List<float>(); var dl = new List<string>();
                    foreach (var q in parts)
                        if (float.TryParse(q.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out float yv)) { yl.Add(yv); dl.Add("yaw" + Mathf.RoundToInt(yv).ToString("000")); }
                    if (yl.Count > 0) { yaws = yl.ToArray(); dirs = dl.ToArray(); }
                }
                // -alpine-s "340,360,380,end": the route positions (m; end = the route's end) instead of n even ones
                var sList = new List<float>();
                string sa = Arg("-alpine-s");
                if (!string.IsNullOrEmpty(sa))
                    foreach (var q in sa.Split(','))
                    {
                        string t = q.Trim().ToLowerInvariant();
                        if (t == "end") sList.Add(length);
                        else if (float.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out float sv)) sList.Add(Mathf.Clamp(sv, 0f, length));
                    }
                if (sList.Count == 0) for (int k = 0; k < n; k++) sList.Add(length * k / (n - 1));
                n = sList.Count;
                for (int k = 0; k < n; k++)
                {
                    float s = sList[k];
                    RoutePoint(s, count, out Vector3 p, out Vector3 tan);
                    float yaw0 = Mathf.Atan2(tan.x, tan.z) * Mathf.Rad2Deg;
                    // Lulu a few metres ahead, so she is not inside the eye
                    PlaceLulu(p + tan * 4f, yaw0);
                    for (int j = 0; j < yaws.Length; j++)
                    {
                        cam.transform.SetPositionAndRotation(p + Vector3.up * eye, Quaternion.Euler(P.F("unity.walk.pitch", 0f), yaw0 + yaws[j], 0f));
                        yield return WaitFlora(6);
                        var ft = new List<float>();
                        yield return Measure(10, ft);
                        all.AddRange(ft);
                        string file = Path.Combine(outDir, sa != null && sa.Length > 0 ? $"{tname}_s{Mathf.RoundToInt(s):000}_{dirs[j]}.png" : $"{tname}_walk{k:00}_{dirs[j]}.png");
                        ScreenCapture.CaptureScreenshot(file);
                        yield return null; yield return null; yield return null;
                        log.Append($"{k:00} s={s:0.0} {dirs[j]} at ({p.x:0.0}, {p.y:0.0}, {p.z:0.0}): {Avg(ft) * 1000f:0.0} ms\n");
                    }
                }
            }
            log.Append($"average {Avg(all) * 1000f:0.0} ms/frame at {Screen.width}x{Screen.height}\n");
            File.WriteAllText(Path.Combine(outDir, "done.txt"), log.ToString());
            Debug.Log("[Alpine] walk done\n" + log);
            yield return null;
            Application.Quit();
        }

        static float TimeValueInt(string s, int def) => int.TryParse(s, out int v) ? v : def;

        void RoutePoint(float s, int count, out Vector3 p, out Vector3 tan)
        {
            int i = 0;
            while (i < count - 2 && P.F("route.points." + (i + 1) + ".s", 0f) < s) i++;
            float s0 = P.F("route.points." + i + ".s", 0f), s1 = P.F("route.points." + (i + 1) + ".s", s0 + 1f);
            float t = Mathf.Clamp01((s - s0) / Mathf.Max(s1 - s0, 1e-3f));
            p = Vector3.Lerp(P.V3("route.points." + i + ".p", Vector3.zero), P.V3("route.points." + (i + 1) + ".p", Vector3.zero), t);
            tan = Vector3.Lerp(P.V3("route.points." + i + ".tangent", Vector3.forward), P.V3("route.points." + (i + 1) + ".tangent", Vector3.forward), t);
            tan.y = 0f; tan = tan.sqrMagnitude > 1e-6f ? tan.normalized : Vector3.forward;
            // stand on the floor if the collider is there
            if (Physics.Raycast(new Vector3(p.x, p.y + 50f, p.z), Vector3.down, out var hit, 200f, 1 << 8)) p.y = hit.point.y;
        }

        IEnumerator FpsLog()
        {
            while (true)
            {
                yield return new WaitForSecondsRealtime(5f);
                if (frameTimes.Count > 0)
                {
                    float a = Avg(frameTimes);
                    Debug.Log($"[Alpine] {a * 1000f:0.0} ms/frame ({1f / Mathf.Max(a, 1e-4f):0} fps), flora {(flora != null ? flora.VisibleInstances + "/" + flora.TotalInstances : "-")}, dawn {dawn:0.00}");
                    frameTimes.Clear();
                }
            }
        }
    }
}
