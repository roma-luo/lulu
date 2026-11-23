using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lulu
{
    /// <summary>
    /// The river's painted reflection (Roma, 2026-11-14: a second camera for it, "可以"; Docs/RIVER_PORT_PLAN.md §6.3).
    /// The player's camera is still the one LuluCamera: this one is never shown, it renders into a texture the water
    /// samples (Lulu/Water, painted mode), the way the Blender river does it (scene_layers.py, render_reflection()):
    ///   · it stands mirrored in the water's plane, looking the mirrored way, as a proper camera: its picture is the
    ///     mirror image flipped left to right, so the water samples it at (1 − u, v);
    ///   · an oblique near plane cuts away everything lower than ClipAbove over the water (the bed, the pads);
    ///   · it renders only the Default layer: the water and the fish (Water layer), the fireflies (TransparentFX) and
    ///     the UI are not in it; no shadows, no post-processing; it clears to the bright REFL_SKY, so open water is
    ///     milky; the painterly pass still runs on it (the Blender reflection is Kuwahara'd too, REFL_SIMPLIFY);
    ///   · while it renders, _LuluReflPass is 1: Lulu/Leaf skips its wash (the reflection is blurred to two tones anyway).
    /// Made by RiverLife while the river is loaded; it only renders while the camera is over the river.
    /// Test only: -river-refl off (a run without it, to compare the frame rate).
    /// </summary>
    [DefaultExecutionOrder(10000)]      // after LuluCamera has placed the player's camera for the frame
    public class RiverReflection : MonoBehaviour
    {
        public const int HiddenLayer = 4;       // "Water": the water itself and the fish on it
        public const int FxLayer = 1;           // "TransparentFX": the fireflies

        [Tooltip("Size of the reflection texture relative to the screen (0.5 = half each way, a quarter of the pixels).")]
        [Range(0.2f, 1f)] public float resolution = 0.5f;
        [Tooltip("Render the reflection every this many frames (1 = every frame, 2 = every other).")]
        [Range(1, 4)] public int updateEvery = 1;
        [Tooltip("How far the reflection camera sees, metres.")]
        public float drawDistance = 120f;
        [Tooltip("Everything lower than this over the water is left out of the reflection (REFL_CLIP_Z 0.05; the pads lie at +0.045..0.065).")]
        public float clipAbove = 0.07f;
        [Tooltip("The sky in the reflection (REFL_SKY, between its horizon and overhead): what makes the open water milky.")]
        public Color sky = new Color(0.86f, 0.955f, 0.93f);
        [Tooltip("Overall amount, times the water's own _Refl (0 = the water as without a reflection).")]
        [Range(0, 1)] public float strength = 1f;

        /// <summary>Multiplies strength (the autopilot's off/on frames, -autopilot-compare refl).</summary>
        public static float scale = 1f;
        public static bool disabledByArg;
        public static RiverReflection I { get; private set; }

        Camera cam;
        RenderTexture rt;
        Texture2D course;
        static readonly int TexId = Shader.PropertyToID("_LuluReflTex"), OnId = Shader.PropertyToID("_LuluReflOn"),
            PassId = Shader.PropertyToID("_LuluReflPass"), CourseId = Shader.PropertyToID("_LuluRiverCourse"),
            CourseZId = Shader.PropertyToID("_LuluRiverCourseZ");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void ReadArgs()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-river-refl") disabledByArg = a[i + 1].ToLowerInvariant() == "off";
            scale = 1f;
        }

        void Awake()
        {
            I = this;
            cam = gameObject.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.SolidColor;
            cam.cullingMask = ~((1 << HiddenLayer) | (1 << FxLayer) | (1 << 5) | (1 << 2));
            cam.allowMSAA = false;
            cam.allowHDR = true;
            cam.useOcclusionCulling = false;
            cam.depth = -50;
            var data = gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = false;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
            BuildCourse();
            RenderPipelineManager.beginCameraRendering += Begin;
            RenderPipelineManager.endCameraRendering += End;
        }

        void OnDestroy()
        {
            RenderPipelineManager.beginCameraRendering -= Begin;
            RenderPipelineManager.endCameraRendering -= End;
            Shader.SetGlobalFloat(OnId, 0f);
            Shader.SetGlobalFloat(PassId, 0f);
            if (rt != null) { rt.Release(); Destroy(rt); }
            if (course != null) Destroy(course);
            if (I == this) I = null;
        }

        void Begin(ScriptableRenderContext ctx, Camera c) => Shader.SetGlobalFloat(PassId, c == cam ? 1f : 0f);
        void End(ScriptableRenderContext ctx, Camera c) { if (c == cam) Shader.SetGlobalFloat(PassId, 0f); }

        /// <summary>The course of the stream as a strip the water can read: per metre of z, the middle's x and each
        /// bank's distance from it (how far from the bank a point of water is, for the reflection's fades).</summary>
        void BuildCourse()
        {
            int n = Mathf.CeilToInt(RiverCourse.EndZ - RiverCourse.StartZ) + 1;
            course = new Texture2D(n, 1, TextureFormat.RGBAFloat, false, true) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, name = "river_course" };
            var px = new Color[n];
            for (int i = 0; i < n; i++)
            {
                float z = RiverCourse.StartZ + i;
                px[i] = new Color(RiverCourse.CenterX(z), RiverCourse.SideWidth(z, -1), RiverCourse.SideWidth(z, 1), RiverCourse.Tangent(z).z);
            }
            course.SetPixels(px);
            course.Apply(false, true);
            Shader.SetGlobalTexture(CourseId, course);
            Shader.SetGlobalVector(CourseZId, new Vector4(RiverCourse.StartZ, 1f / (n - 1), n, 0f));
        }

        void LateUpdate()
        {
            var main = Camera.main;
            bool over = main != null && main.transform.position.z > 462f && main.transform.position.z < RiverCourse.EndZ + 8f;
            float k = disabledByArg ? 0f : strength * scale;
            if (!over || k <= 0f)
            {
                cam.enabled = false;
                Shader.SetGlobalFloat(OnId, 0f);
                return;
            }
            int w = Mathf.Max(64, Mathf.RoundToInt(Screen.width * resolution)), h = Mathf.Max(64, Mathf.RoundToInt(Screen.height * resolution));
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "river_reflection", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
                rt.Create();
                cam.targetTexture = rt;
            }
            Shader.SetGlobalTexture(TexId, rt);
            Shader.SetGlobalFloat(OnId, k);
            cam.enabled = Time.frameCount % Mathf.Max(1, updateEvery) == 0;
            if (!cam.enabled) return;

            // mirrored in the plane y = WaterY: position and the look both mirrored, a proper camera (see the summary)
            float wy = RiverCourse.WaterY;
            Transform mt = main.transform;
            Vector3 p = mt.position; p.y = 2f * wy - p.y;
            Vector3 f = mt.forward; f.y = -f.y;
            Vector3 u = mt.up; u.y = -u.y;
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, u));
            cam.backgroundColor = sky;
            cam.fieldOfView = main.fieldOfView;
            cam.aspect = main.aspect;
            cam.nearClipPlane = main.nearClipPlane;
            cam.farClipPlane = drawDistance;
            cam.ResetProjectionMatrix();
            cam.ResetWorldToCameraMatrix();
            Matrix4x4 view = cam.worldToCameraMatrix, proj = cam.projectionMatrix;
            // the oblique near plane: the water's plane (raised by clipAbove), keeping what is above it
            Vector3 n = Vector3.up, q = new Vector3(0f, wy + clipAbove, 0f);
            Vector3 cn = view.MultiplyVector(n).normalized, cp = view.MultiplyPoint(q);
            var plane = new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn));
            cam.projectionMatrix = cam.CalculateObliqueMatrix(plane);
            cam.cullingMatrix = proj * view;        // cull with the ordinary frustum (the oblique one's far plane is skewed)
        }
    }
}
