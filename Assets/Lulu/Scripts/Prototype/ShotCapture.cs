using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Lulu
{
    /// <summary>
    /// (2026-12-01, test only: the itch page's stills and the trailer) One way to save a picture of the game, for every
    /// test tool that used to call ScreenCapture.CaptureScreenshot itself.
    ///
    ///   -shot-scale N        (default 1) the picture N times the window's size, e.g. 2 at 1920x1080 = 3840x2160
    ///   -shot-method rt|screen   how a picture over 1x is made (default rt; see below)
    ///
    /// At 1x nothing changes: ScreenCapture.CaptureScreenshot(path), exactly as before (the frame as on screen, IMGUI and
    /// all: the black fades, the cloud veil, and, without -clean, the key caps).
    ///
    /// Over 1x (rt): the main camera is rendered once more, there and then, into an N-times RenderTexture
    /// (RenderPipeline.SubmitRenderRequest with a StandardRequest: URP's full path, with its post-processing and the
    /// renderer's painterly pass, beginCameraRendering included) and read back to a PNG. That is a real render at the
    /// bigger size, not the 1x frame enlarged. IMGUI is not in it (no key caps, no menus; but no black fade and no cloud
    /// veil either: those are IMGUI too). The effects that are sized in pixels are matched to 1x while it renders:
    ///   - the painterly (Kuwahara) filter, the gorge's paint filter, the water's grain, the river's under-water blur:
    ///     already sized from the render's own height / width (_ScreenParams, pixelWidth): nothing to do;
    ///   - URP Bloom: its first mip is half the render's size, so at 2x its glow reached half as far; while rendering,
    ///     every volume's Bloom goes to downscale Quarter (2x: the very same mip chain as 1x), and over 2x one more
    ///     iteration per doubling (capped at URP's 8);
    ///   - the river's near-leaf dissolve (_LuluNearGrain.x, set from Screen.height by RiverLife): times N.
    /// Not matched (see Docs/FILM_TOOLS.md): URP's Gaussian depth of field (URP clamps its radius at 2 px of the half-size
    /// buffer, so at 2x the close-up blur is about 2/3 as wide), the reflections' own textures (sized from the window:
    /// softer at 2x), the night desert's reflection blur (_NightReflBlur, in pixels; its file is not touched here),
    /// single-pixel dither and grain (finer at 2x, as it should be).
    ///
    /// screen: ScreenCapture.CaptureScreenshot(path, N), Unity's own super-sampling. Under URP it is not certain it renders
    /// again rather than enlarging the frame: kept only to compare against rt.
    /// </summary>
    public static class ShotCapture
    {
        static bool argsRead;
        static int scale = 1;
        static bool useScreen;

        /// <summary>-shot-scale (1 when absent or not a whole number over 0).</summary>
        public static int Scale { get { ReadArgs(); return scale; } }

        static void ReadArgs()
        {
            if (argsRead) return;
            argsRead = true;
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++)
            {
                if (a[i] == "-shot-scale" && int.TryParse(a[i + 1], out int s) && s >= 1) scale = Mathf.Min(s, 8);
                if (a[i] == "-shot-method") useScreen = a[i + 1] == "screen";
            }
        }

        /// <summary>A picture at -shot-scale (see the summary). Call where ScreenCapture.CaptureScreenshot was called.</summary>
        public static void Capture(string path) => Capture(path, Scale);

        /// <summary>A picture at this scale (1 = ScreenCapture.CaptureScreenshot as before).</summary>
        public static void Capture(string path, int n)
        {
            ReadArgs();
            if (n <= 1) { ScreenCapture.CaptureScreenshot(path); return; }
            if (useScreen) { ScreenCapture.CaptureScreenshot(path, n); return; }
            var tex = RenderScaled(n);
            if (tex == null) { Debug.LogWarning("[Lulu] ShotCapture: no main camera to render; saved the 1x frame instead"); ScreenCapture.CaptureScreenshot(path); return; }
            Save(tex, path, true, 95);
            Object.Destroy(tex);
        }

        /// <summary>
        /// The picture as a texture (RGB24; the caller destroys it). 1x: the frame on screen, read back, so call it after
        /// WaitForEndOfFrame (IMGUI included). Over 1x: the main camera rendered again at N times (see the summary).
        /// </summary>
        public static Texture2D Grab(int n)
        {
            if (n <= 1)
            {
                int w = Screen.width, h = Screen.height;
                var t = new Texture2D(w, h, TextureFormat.RGB24, false);
                var keep = RenderTexture.active;
                RenderTexture.active = null;
                t.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                RenderTexture.active = keep;
                return t;
            }
            return RenderScaled(n);
        }

        /// <summary>Writes a texture to a file: PNG, or JPG at this quality.</summary>
        public static void Save(Texture2D tex, string path, bool png, int jpgQuality)
        {
            string full = Path.GetFullPath(path);
            string dir = Path.GetDirectoryName(full);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            File.WriteAllBytes(full, png ? tex.EncodeToPNG() : tex.EncodeToJPG(Mathf.Clamp(jpgQuality, 1, 100)));
        }

        /// <summary>
        /// (2026-12-01, the cover image) Two more renders of the same frame, for cutting Lulu out: `solo` with every
        /// Renderer off but hers and the glide flower's, `empty` with all of them off. Where the two differ is her
        /// matte (Tools/film/cover_cutout.py). Things drawn without a Renderer (instanced grass) are in both.
        /// </summary>
        public static void GrabSolo(int n, out Texture2D solo, out Texture2D empty)
        {
            solo = empty = null;
            var keep = new HashSet<Renderer>();
            if (Game.I != null && Game.I.lulu != null)
                foreach (var r in Game.I.lulu.GetComponentsInChildren<Renderer>()) keep.Add(r);
            foreach (var g in Object.FindObjectsByType<GlideFlower>(FindObjectsSortMode.None))
                foreach (var r in g.GetComponentsInChildren<Renderer>()) keep.Add(r);
            var off = new List<Renderer>();
            foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                if (r.enabled && !keep.Contains(r)) { r.enabled = false; off.Add(r); }
            var offKeep = new List<Renderer>();
            try
            {
                solo = RenderScaled(Mathf.Max(1, n));
                foreach (var r in keep) if (r != null && r.enabled) { r.enabled = false; offKeep.Add(r); }
                empty = RenderScaled(Mathf.Max(1, n));
            }
            finally
            {
                foreach (var r in off) if (r != null) r.enabled = true;
                foreach (var r in offKeep) if (r != null) r.enabled = true;
            }
        }

        static RenderTexture rt;

        /// <summary>The main camera rendered into an N-times target, with the pixel-sized effects matched (see the summary).
        /// Null if there is no main camera.</summary>
        static Texture2D RenderScaled(int n)
        {
            var cam = Game.I != null && Game.I.cam != null ? Game.I.cam.Cam : Camera.main;
            if (cam == null) return null;
            int w = Screen.width * n, h = Screen.height * n;
            if (rt == null || rt.width != w || rt.height != h)
            {
                if (rt != null) { rt.Release(); Object.Destroy(rt); }
                rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.sRGB) { name = "ShotCapture", antiAliasing = 1 };
                rt.Create();
            }

            // match the effects sized in pixels (restored below)
            var saved = new List<(Bloom b, bool dsOver, BloomDownscaleMode ds, bool itOver, int it)>();
            int extra = n > 2 ? Mathf.RoundToInt(Mathf.Log(n / 2f, 2f)) : 0;
            foreach (var v in Object.FindObjectsByType<Volume>(FindObjectsSortMode.None))
            {
                if (v == null || !v.isActiveAndEnabled) continue;
                var prof = v.HasInstantiatedProfile() ? v.profile : v.sharedProfile;
                if (prof == null || !prof.TryGet<Bloom>(out var b)) continue;
                saved.Add((b, b.downscale.overrideState, b.downscale.value, b.maxIterations.overrideState, b.maxIterations.value));
                b.downscale.overrideState = true;
                b.downscale.value = BloomDownscaleMode.Quarter;
                if (extra > 0) { b.maxIterations.overrideState = true; b.maxIterations.value = Mathf.Clamp(b.maxIterations.value + extra, 2, 8); }
            }
            int nearId = Shader.PropertyToID("_LuluNearGrain");
            Vector4 near = Shader.GetGlobalVector(nearId);
            Shader.SetGlobalVector(nearId, new Vector4(near.x * n, near.y, near.z, near.w));

            var keepActive = RenderTexture.active;
            try
            {
                var req = new RenderPipeline.StandardRequest { destination = rt };
                if (RenderPipeline.SupportsRenderRequest(cam, req)) RenderPipeline.SubmitRenderRequest(cam, req);
                else
                {
                    // (not URP? then the old way: the camera into the target once)
                    var keepTarget = cam.targetTexture;
                    cam.targetTexture = rt;
                    cam.Render();
                    cam.targetTexture = keepTarget;
                }
            }
            finally
            {
                foreach (var s in saved)
                {
                    s.b.downscale.overrideState = s.dsOver; s.b.downscale.value = s.ds;
                    s.b.maxIterations.overrideState = s.itOver; s.b.maxIterations.value = s.it;
                }
                Shader.SetGlobalVector(nearId, near);
            }

            var tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            RenderTexture.active = rt;
            tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
            RenderTexture.active = keepActive;
            return tex;
        }
    }
}
