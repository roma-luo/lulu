using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lulu
{
    /// <summary>
    /// The gorge's mirror (Lulu/GorgeWater, PAINTERLY_RECIPE 10.4 option 1): a second camera that is never shown, mirrored
    /// in the open water's plane, renders the gorge into _GorgeReflTex; the water samples it at (1 − u, v) of its own
    /// screen position (the mirrored camera is a proper camera, so its picture is flipped left to right; as
    /// RiverReflection, which this follows but does not touch). Blender's water is a true mirror (Cycles' glossy rays):
    /// the screen-space march it replaces lost whatever was off screen or hidden and smeared the rest.
    ///   · an oblique near plane at the water (+ clip_above) cuts away the bed under the water;
    ///   · the water itself (put on layer 4 "Water" here), the fireflies (1), UI (5) and the invisible walls (2) are left out;
    ///   · the sky is the gorge's skybox, the cloud cards are in it (Blender's cards are seen by glossy rays);
    ///   · no post-processing, no painting filter (GorgePaint paints the whole frame afterwards, as Blender's compositor);
    ///   · shadows optional (gorge.refl_shadows): the walls in the mirror then have their cast shadows as in Blender.
    /// Made and driven by GorgeDirector while it owns the light (gorge.refl_* keys); off otherwise.
    /// </summary>
    [DefaultExecutionOrder(10001)]      // after LuluCamera (and the -gorgeshot override) has placed the main camera
    public class GorgeReflection : MonoBehaviour
    {
        public const int WaterLayer = 4;
        public float resolution = 0.75f;
        public float clipAbove = 0.03f;
        public float waterY;
        public float strength = 1f;
        public bool shadows = true;
        public bool on;
        /// <summary>(2026-11-25) cut what is under the water with an oblique near plane (the gorge: the bed). The night desert's
        /// lake turns it off: nothing stands under its water but the bed (seen from below, culled), and the oblique plane
        /// wrecks the depth precision for its far shore 500 m off (the reflection came out in horizontal stair-steps).</summary>
        public bool oblique = true;
        /// <summary>(2026-11-25) hardware MSAA samples of the mirror's texture (1 = none, the gorge's). The lake's far shore is
        /// seen at a grazing angle: its near-horizontal silhouettes alias into long horizontal stair-steps without it.</summary>
        public int msaa = 1;

        Camera cam;
        RenderTexture rt;
        UniversalAdditionalCameraData data;
        // (2026-11-25) the globals it writes and whether its camera makes a depth texture: Configure() (the night desert's
        // lake has its own mirror: _NightReflTex / _NightReflOn, with depth for the cloud volume). Defaults = the gorge's.
        int TexId = Shader.PropertyToID("_GorgeReflTex"), OnId = Shader.PropertyToID("_GorgeReflOn");

        /// <summary>The globals it writes (texture, strength) and whether its camera renders a depth texture. Call right after
        /// AddComponent; the gorge's own mirror never calls it (its defaults are unchanged).</summary>
        public void Configure(string texName, string onName, bool depth)
        {
            Shader.SetGlobalFloat(OnId, 0f);
            TexId = Shader.PropertyToID(texName);
            OnId = Shader.PropertyToID(onName);
            if (data != null) data.requiresDepthOption = depth ? CameraOverrideOption.On : CameraOverrideOption.Off;
        }

        void Awake()
        {
            cam = gameObject.AddComponent<Camera>();
            cam.enabled = false;
            cam.clearFlags = CameraClearFlags.Skybox;
            cam.cullingMask = ~((1 << WaterLayer) | (1 << 1) | (1 << 5) | (1 << 2));
            cam.allowMSAA = false;
            cam.allowHDR = true;
            cam.useOcclusionCulling = false;
            cam.depth = -40;
            data = gameObject.AddComponent<UniversalAdditionalCameraData>();
            data.renderShadows = shadows;
            data.renderPostProcessing = false;
            data.antialiasing = AntialiasingMode.None;
            data.requiresColorOption = CameraOverrideOption.Off;
            data.requiresDepthOption = CameraOverrideOption.Off;
        }

        /// <summary>Every renderer under root whose material is `water` goes onto the Water layer (the mirror leaves it out).</summary>
        public static int TagWater(Transform root, Material water)
        {
            int n = 0;
            if (root == null || water == null) return 0;
            foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                if (r.sharedMaterial == water || (r.sharedMaterial != null && r.sharedMaterial.shader == water.shader))     // (2026-11-25: and the lotus sheet's own copy)
                { r.gameObject.layer = WaterLayer; n++; }
            return n;
        }

        void OnDisable() => Shader.SetGlobalFloat(OnId, 0f);

        void OnDestroy()
        {
            Shader.SetGlobalFloat(OnId, 0f);
            if (rt != null) { rt.Release(); Destroy(rt); }
        }

        void LateUpdate()
        {
            var main = Camera.main;
            if (!on || main == null || strength <= 0f)
            {
                cam.enabled = false;
                Shader.SetGlobalFloat(OnId, 0f);
                return;
            }
            int w = Mathf.Max(64, Mathf.RoundToInt(main.pixelWidth * resolution)), h = Mathf.Max(64, Mathf.RoundToInt(main.pixelHeight * resolution));
            int aa = Mathf.ClosestPowerOfTwo(Mathf.Clamp(msaa, 1, 8));
            if (rt == null || rt.width != w || rt.height != h || rt.antiAliasing != aa)
            {
                if (rt != null) { rt.Release(); Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear) { name = "gorge_reflection", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear, antiAliasing = aa };
                rt.Create();
                cam.targetTexture = rt;
                cam.allowMSAA = aa > 1;
            }
            data.renderShadows = shadows;
            Shader.SetGlobalTexture(TexId, rt);
            Shader.SetGlobalFloat(OnId, strength);
            cam.enabled = true;

            Transform mt = main.transform;
            Vector3 p = mt.position; p.y = 2f * waterY - p.y;
            Vector3 f = mt.forward; f.y = -f.y;
            Vector3 u = mt.up; u.y = -u.y;
            transform.SetPositionAndRotation(p, Quaternion.LookRotation(f, u));
            cam.fieldOfView = main.fieldOfView;
            cam.aspect = main.aspect;
            cam.nearClipPlane = main.nearClipPlane;
            cam.farClipPlane = main.farClipPlane;
            cam.ResetProjectionMatrix();
            cam.ResetWorldToCameraMatrix();
            Matrix4x4 view = cam.worldToCameraMatrix, proj = cam.projectionMatrix;
            if (oblique)
            {
                Vector3 n = Vector3.up, q = new Vector3(0f, waterY + clipAbove, 0f);
                Vector3 cn = view.MultiplyVector(n).normalized, cp = view.MultiplyPoint(q);
                var plane = new Vector4(cn.x, cn.y, cn.z, -Vector3.Dot(cp, cn));
                cam.projectionMatrix = cam.CalculateObliqueMatrix(plane);
            }
            cam.cullingMatrix = proj * view;
        }
    }
}
