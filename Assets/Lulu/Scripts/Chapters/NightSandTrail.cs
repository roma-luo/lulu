using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (2026-11-25, Roma: 「走动的时候，它可以稍微的有一些凹陷呢，或者说改变沙的一些动态」) The night desert's sand answers
    /// the walk. Lives beside NightDesertDirector and works only while it owns the light (chapter 5):
    ///  - each of Lulu's footsteps (LuluController.Footstep) presses a print into a trail texture: a dent, a soft rim of
    ///    pushed-up sand (more on the downhill side on a slope, and the print smeared a little downhill), and a broader
    ///    trodden patch where the ripples are smoothed. The ground shader turns its normal with the marks' slope
    ///    (NightSand.hlsl NSTrail), so the moon lights a print's far wall and its near wall is in shade: real light.
    ///    The texture is a square window (nd.trail_window) round Lulu in desert-local x, z; it is moved with her
    ///    (copied over by the shift) and loses 1 / fill of every value per second: the sand fills back in.
    ///  - on a face steeper than nd.slide's x, a step lets a little sand go: a soft patch slides down the slope for a few
    ///    seconds (globals _NDSlide*, NightSand.hlsl NSSlides: a colour mass, lighter at its head; no particles) and leaves
    ///    a faint smoothed streak in the trail texture.
    /// The wind's drift needs nothing from here but the time (_NDTime). The dog is not in chapter 5: no paws.
    /// </summary>
    [DefaultExecutionOrder(2250)]
    public class NightSandTrail : MonoBehaviour
    {
        public NightDesertDirector director;
        public Material material;           // Hidden/Lulu/NightSandTrail

        RenderTexture rt, rt2;
        Vector2 centre;                     // desert-local x, z of the window's centre
        float size; int res;
        float decayAcc;
        LuluController hooked;
        bool live;

        class Slide { public Vector2 pos, dir; public float speed, age, life, r0, r1, k; }
        readonly List<Slide> slides = new List<Slide>();
        readonly Vector4[] slideA = new Vector4[8], slideB = new Vector4[8];

        static readonly int TrailTex = Shader.PropertyToID("_NDTrailTex"), TrailRect = Shader.PropertyToID("_NDTrailRect"),
            SlideA = Shader.PropertyToID("_NDSlide"), SlideB = Shader.PropertyToID("_NDSlideDir"), SlideN = Shader.PropertyToID("_NDSlideCount"),
            TimeId = Shader.PropertyToID("_NDTime"), Shift = Shader.PropertyToID("_Shift"), MainTex = Shader.PropertyToID("_MainTex"),
            StA = Shader.PropertyToID("_StampA"), StB = Shader.PropertyToID("_StampB"), StC = Shader.PropertyToID("_StampC"), StD = Shader.PropertyToID("_StampD");

        float F(string k) => director.F(k);
        Vector4 V(string k) => director.V4Key(k);

        void OnDisable() { Unhook(); Free(); Shader.SetGlobalVector(TrailRect, Vector4.zero); Shader.SetGlobalFloat(SlideN, 0f); }

        void Free()
        {
            if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
            if (rt2 != null) { rt2.Release(); Destroy(rt2); rt2 = null; }
            slides.Clear();
        }

        void Unhook() { if (hooked != null) hooked.Footstep -= OnStep; hooked = null; }

        /// <summary>(for the shots' log) steps heard, prints pressed, slides let go; and what the texture holds now:
        /// texels with a dent, the deepest, the centre (desert-local x, z)</summary>
        public int Steps { get; private set; }
        public int Prints { get; private set; }
        public int SlidesMade { get; private set; }
        public string Probe()
        {
            if (rt == null) return "no trail texture";
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(res, res, TextureFormat.RGBAHalf, false, true);
            t.ReadPixels(new Rect(0, 0, res, res), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            var px = t.GetPixels();
            int dents = 0, trod = 0; float deepest = 0f, rim = 0f;
            foreach (var c in px) { if (c.r > 0.05f) dents++; if (c.b > 0.05f) trod++; deepest = Mathf.Max(deepest, c.r); rim = Mathf.Max(rim, c.g); }
            Destroy(t);
            return $"steps {Steps}, prints {Prints}, slides {SlidesMade}; texture {res}^2 over {size:0} m centred ({centre.x:0.0}, {centre.y:0.0}): {dents} texels dented (deepest {deepest:0.00}), {trod} trodden, highest rim {rim:0.00}";
        }

        void Update()
        {
            Shader.SetGlobalFloat(TimeId, Time.time);
            var g = Game.I;
            bool want = director != null && director.P != null && director.Owning && material != null && g != null && g.lulu != null && F("nd.trail") > 0.5f;
            if (!want)
            {
                if (live) { Unhook(); Free(); live = false; }
                Shader.SetGlobalVector(TrailRect, Vector4.zero);
                Shader.SetGlobalFloat(SlideN, 0f);
                return;
            }
            if (hooked != g.lulu) { Unhook(); hooked = g.lulu; hooked.Footstep += OnStep; }
            var w = V("nd.trail_window");
            float wantSize = Mathf.Max(8f, w.x); int wantRes = Mathf.ClosestPowerOfTwo(Mathf.Clamp((int)w.y, 256, 4096));
            Vector2 lulu = Flat(director.ToLocal(g.lulu.transform.position));
            if (rt == null || res != wantRes || !Mathf.Approximately(size, wantSize))
            {
                Free();
                size = wantSize; res = wantRes;
                rt = Make(); rt2 = Make();
                centre = Snap(lulu);
                Clear(rt);
            }
            live = true;

            // the sand fills back in (a tick at least every 0.25 s: a smaller step is lost in the half floats), and the
            // window follows her (moved when she is a sixth of it from its centre)
            decayAcc += Time.deltaTime;
            Vector2 newCentre = (lulu - centre).magnitude > size / 6f ? Snap(lulu) : centre;
            if (decayAcc >= 0.25f || newCentre != centre)
            {
                float decay = decayAcc / Mathf.Max(F("nd.trail_fill"), 1f);
                decayAcc = 0f;
                Vector2 off = (newCentre - centre) / size;
                material.SetTexture(MainTex, rt);
                material.SetVector(Shift, new Vector4(off.x, off.y, decay, 0f));
                Quad(rt2, 0, Vector2.one * 0.5f, 0.5f);
                (rt, rt2) = (rt2, rt);
                centre = newCentre;
            }

            UpdateSlides(Time.deltaTime);
            Shader.SetGlobalTexture(TrailTex, rt);
            Vector2 x0 = centre - Vector2.one * size * 0.5f;
            Shader.SetGlobalVector(TrailRect, new Vector4(x0.x, x0.y, size, 1f / res));
        }

        RenderTexture Make()
        {
            var r = new RenderTexture(res, res, 0, RenderTextureFormat.ARGBHalf, RenderTextureReadWrite.Linear)
            { name = "NightSandTrail", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false, autoGenerateMips = false };
            r.Create();
            return r;
        }

        static void Clear(RenderTexture r)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = r;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = prev;
        }

        Vector2 Snap(Vector2 p) { float t = size / res; return new Vector2(Mathf.Round(p.x / t) * t, Mathf.Round(p.y / t) * t); }
        static Vector2 Flat(Vector3 v) => new Vector2(v.x, v.z);

        /// <summary>A GL quad into r with pass `pass`, centred on uv c, half-extent h (uv); the texcoord is the uv.</summary>
        void Quad(RenderTexture r, int pass, Vector2 c, float h)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = r;
            material.SetPass(pass);
            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);
            float u0 = c.x - h, u1 = c.x + h, v0 = c.y - h, v1 = c.y + h;
            GL.TexCoord2(u0, v0); GL.Vertex3(u0, v0, 0f);
            GL.TexCoord2(u0, v1); GL.Vertex3(u0, v1, 0f);
            GL.TexCoord2(u1, v1); GL.Vertex3(u1, v1, 0f);
            GL.TexCoord2(u1, v0); GL.Vertex3(u1, v0, 0f);
            GL.End();
            GL.PopMatrix();
            RenderTexture.active = prev;
        }

        /// <summary>Press one mark: at p (desert-local x, z), facing fwd; halfLen / halfWid (m); dent, rim (0..1); broad
        /// patch radius (m) and strength; downhill (unit or zero), how much more rim there, how far it smears (m).</summary>
        void Stamp(Vector2 p, Vector2 fwd, float halfLen, float halfWid, float dent, float rim, float broadR, float broadK,
                   Vector2 downhill, float rimDown, float smear)
        {
            if (rt == null) return;
            Vector2 uv = (p - centre) / size + Vector2.one * 0.5f;
            float ext = (Mathf.Max(halfLen, halfWid) * 1.7f + smear + broadR) / size;
            if (uv.x < -ext || uv.x > 1f + ext || uv.y < -ext || uv.y > 1f + ext) return;
            material.SetVector(StA, new Vector4(uv.x, uv.y, fwd.x, fwd.y));
            material.SetVector(StB, new Vector4(halfLen, halfWid, dent, rim));
            material.SetVector(StC, new Vector4(broadR, broadK, rimDown, size));
            material.SetVector(StD, new Vector4(downhill.x, downhill.y, smear, 0f));
            Quad(rt, 1, uv, ext);
        }

        /// <summary>The ground's slope under a desert-local point: downhill (unit x, z; zero when level) and its angle (deg).</summary>
        Vector2 Downhill(Vector2 p, out float deg)
        {
            const float e = 0.6f;
            // (GroundY is world y; the root has only a yaw, so world and desert-local heights differ by a constant)
            float H(float dx, float dz) => director.GroundY(director.ToWorld(new Vector3(p.x + dx, 0f, p.y + dz)));
            float gx = (H(e, 0f) - H(-e, 0f)) / (2f * e), gz = (H(0f, e) - H(0f, -e)) / (2f * e);
            Vector2 grad = new Vector2(gx, gz);
            deg = Mathf.Atan(grad.magnitude) * Mathf.Rad2Deg;
            return grad.sqrMagnitude > 1e-6f ? -grad.normalized : Vector2.zero;
        }

        void OnStep(int step)
        {
            Steps++;
            if (!live || rt == null || hooked == null) return;
            Prints++;
            var t = hooked.transform;
            Vector3 fw = director.ToLocal(t.position + t.forward) - director.ToLocal(t.position);
            Vector2 fwd = new Vector2(fw.x, fw.z);
            if (fwd.sqrMagnitude < 1e-6f) return;
            fwd.Normalize();
            Vector2 right = new Vector2(fwd.y, -fwd.x);
            var foot = V("nd.trail_foot");        // half length, half width, side offset, rim
            var dent = V("nd.trail_dent");        // dent, broad radius, broad strength, downhill
            Vector2 p = Flat(director.ToLocal(t.position)) + right * ((step & 1) == 0 ? foot.z : -foot.z);
            Vector2 down = Downhill(p, out float deg);
            float slopeK = Mathf.InverseLerp(6f, 34f, deg);
            Stamp(p, fwd, foot.x, foot.y, dent.x, foot.w, dent.y, dent.z, down * slopeK, dent.w * slopeK, foot.x * 0.8f * slopeK);

            // a little sand let go down a steep face
            var sk = V("nd.slide");               // from (deg), full by (deg), amount, the most at once
            if (sk.z > 0f && deg > sk.x && down != Vector2.zero)
            {
                float k = Mathf.Clamp01(Mathf.InverseLerp(sk.x, sk.y, deg)) * sk.z;
                if (slides.Count >= Mathf.Clamp((int)sk.w, 1, 8)) slides.RemoveAt(0);
                var mo = V("nd.slide_motion");    // speed (m/s), life (s), radius at the start, at the end (m)
                SlidesMade++;
                slides.Add(new Slide { pos = p + down * 0.25f, dir = down, speed = mo.x * (0.6f + 0.4f * k), age = 0f, life = mo.y, r0 = mo.z, r1 = mo.w, k = k });
            }
        }

        void UpdateSlides(float dt)
        {
            int n = 0;
            var streak = V("nd.slide_streak");    // dent, smoothing (0..1) of the streak it leaves
            for (int i = slides.Count - 1; i >= 0; i--)
            {
                var s = slides[i];
                s.age += dt;
                if (s.age >= s.life) { slides.RemoveAt(i); continue; }
            }
            for (int i = 0; i < slides.Count && n < 8; i++)
            {
                var s = slides[i];
                float a = s.age / s.life;
                float v = s.speed * (1f - a) * (1f - a);            // it slows as it goes
                s.pos += s.dir * v * dt;
                float r = Mathf.Lerp(s.r0, s.r1, a);
                float k = s.k * Mathf.SmoothStep(0f, 1f, Mathf.Min(a * 6f, 1f)) * (1f - Mathf.SmoothStep(0f, 1f, a));
                slideA[n] = new Vector4(s.pos.x, s.pos.y, r, k);
                slideB[n] = new Vector4(s.dir.x, s.dir.y, 1.6f, 0f);
                n++;
                if (streak.x > 0f || streak.y > 0f)
                    Stamp(s.pos, s.dir, r * 1.2f, r * 0.55f, streak.x * k, 0f, r * 0.9f, streak.y * k, Vector2.zero, 0f, 0f);
            }
            for (int i = n; i < 8; i++) { slideA[i] = Vector4.zero; slideB[i] = Vector4.zero; }
            Shader.SetGlobalVectorArray(SlideA, slideA);
            Shader.SetGlobalVectorArray(SlideB, slideB);
            Shader.SetGlobalFloat(SlideN, n);
        }
    }
}
