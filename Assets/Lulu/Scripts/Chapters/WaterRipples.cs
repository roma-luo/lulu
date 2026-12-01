using System;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (2026-12-01, Roma: 「溪流的水波纹，涟漪，我觉得要做的更好。特别是现在划桨的涟漪根本没有匹配实际涟漪的波纹。」)
    /// The water's ripple field: a real height field that travels. A square window of the water (world x, z) follows the boat
    /// (a little ahead of it), or Lulu when she is not in it, while there is a boat or the river is loaded. Every step it is
    /// moved on by a discrete 2-D wave equation with damping (Hidden/Lulu/WaterRippleSim), at a fixed rate in game time
    /// (nothing moves while the time scale is 0; at the autopilot's 4x it is capped and runs slower, it never blows up). What
    /// presses into it spreads out by itself, adds up with the rest and dies away; the window's edge swallows what reaches it.
    /// Who presses (each with its own strength, BoatFxParams.field):
    ///   BoatWater - a blade going in, pulling (along the line where it is in the water), coming out, dripping; the bow's
    ///               shoulders and the stern's corners as the boat moves (the V); the hull bobbing; a bump;
    ///   here      - the stems standing in the river (RiverLife.StemsNear, read only): now and then a faint press at the foot;
    ///   FishLeap  - the fish leaving the water and falling back in.
    /// The water shaders (Lulu/Water, Lulu/GorgeWater; LuluWaterRipple.hlsl) read it through globals: _LuluRippleTex (R the
    /// height in m, G the step before), _LuluRippleRect (world to uv) and the look's numbers; the slope pushes the reflection
    /// and the refraction about and lays a soft light band / a deep pure dark band. The ambient swell (always there) is
    /// worked out in the shader; its numbers are set here too.
    /// Parameters: BoatWater's -boatfx json, group "field" (reread whenever the file changes). -ripple-debug: the field as grey.
    /// </summary>
    [DefaultExecutionOrder(200)]        // after BoatWater (150), which presses in its LateUpdate
    public class WaterRipples : MonoBehaviour
    {
        public static WaterRipples I { get; private set; }
        /// <summary>Draw the field as grey on the water (as field.debugView 1), whatever the parameters say.</summary>
        public static bool ForceDebug;

        static readonly BoatFxField Fallback = new BoatFxField();
        public static BoatFxField P => BoatWater.I != null && BoatWater.I.p != null && BoatWater.I.p.field != null ? BoatWater.I.p.field : Fallback;

        struct Press { public bool line; public Vector2 a, b; public float r, s; }
        readonly List<Press> pending = new List<Press>();

        Material mat;
        RenderTexture rt, rt2;
        int res; float size; bool fullFloat;
        Vector2 centre;
        float acc;
        bool live;

        // the stems in and round the window (refreshed when it has moved far enough)
        readonly List<Vector3> stemAt = new List<Vector3>();
        readonly List<float> stemW = new List<float>(), stemNext = new List<float>();
        readonly List<Vector3> tmpAt = new List<Vector3>();
        readonly List<float> tmpW = new List<float>();
        Vector2 stemCentre = new Vector2(1e9f, 1e9f);
        RiverLife stemRiver;
        System.Random rng = new System.Random(4242);

        /// <summary>For the log: steps run, presses made, presses dropped (outside the window or over the frame's cap).</summary>
        public long Steps { get; private set; }
        public long Presses { get; private set; }
        public long Dropped { get; private set; }
        public bool Live => live;
        public float StepsLastFrame { get; private set; }

        static readonly int TexId = Shader.PropertyToID("_LuluRippleTex"), RectId = Shader.PropertyToID("_LuluRippleRect"),
            AId = Shader.PropertyToID("_LuluRippleA"), BId = Shader.PropertyToID("_LuluRippleB"), CId = Shader.PropertyToID("_LuluRippleC"),
            DId = Shader.PropertyToID("_LuluRippleD"), EId = Shader.PropertyToID("_LuluRippleE"),
            LightId = Shader.PropertyToID("_LuluRippleLight"), DarkId = Shader.PropertyToID("_LuluRippleDark"),
            LineCutId = Shader.PropertyToID("_LuluRippleLineCut"),
            MainTex = Shader.PropertyToID("_MainTex"), ResId = Shader.PropertyToID("_Res"), ShiftId = Shader.PropertyToID("_Shift"),
            StepId = Shader.PropertyToID("_Step"), Step2Id = Shader.PropertyToID("_Step2"), StAId = Shader.PropertyToID("_StA"), StBId = Shader.PropertyToID("_StB");

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            if (I != null) return;
            var go = new GameObject("WaterRipples");
            DontDestroyOnLoad(go);
            go.AddComponent<WaterRipples>();
        }

        void Awake()
        {
            I = this;
            if (Array.IndexOf(Environment.GetCommandLineArgs(), "-ripple-debug") >= 0) ForceDebug = true;
            var src = Resources.Load<Material>("Materials/Water/water_ripple_sim");
            if (src != null) mat = new Material(src) { name = "water_ripple_sim (runtime)" };
            else
            {
                var sh = Shader.Find("Hidden/Lulu/WaterRippleSim");
                if (sh != null) mat = new Material(sh) { name = "water_ripple_sim (fallback)" };
                Debug.LogWarning("[Lulu] WaterRipples: Resources/Materials/Water/water_ripple_sim missing" + (sh == null ? " and the shader too: no ripple field" : ": made one from the shader (may be stripped from a build)"));
            }
        }

        void OnDestroy()
        {
            Free();
            if (I == this) I = null;
            Shader.SetGlobalVector(AId, Vector4.zero);
        }

        // ------------------------------------------------------------------ pressing (static, safe without an instance)

        /// <summary>Press the water at a world point: a soft round dent `radius` m across (its 1/e^2 radius), `strength` m
        /// deep (+ = down, - = lifted). Nothing happens without the field.</summary>
        public static void Stamp(Vector3 worldPos, float radius, float strength)
        {
            var w = I;
            if (w == null || !w.live || strength == 0f || float.IsNaN(strength)) return;
            w.pending.Add(new Press { a = new Vector2(worldPos.x, worldPos.z), r = radius, s = strength });
        }

        /// <summary>Press the water along a segment (world; its y ignored): a soft line `radius` m wide, `strength` m deep.</summary>
        public static void StampLine(Vector3 a, Vector3 b, float radius, float strength)
        {
            var w = I;
            if (w == null || !w.live || strength == 0f || float.IsNaN(strength)) return;
            w.pending.Add(new Press { line = true, a = new Vector2(a.x, a.z), b = new Vector2(b.x, b.z), r = radius, s = strength });
        }

        /// <summary>A fish leaving (out) or falling back into the water here (FishLeap).</summary>
        public static void Fish(Vector3 worldPos, bool into)
        {
            var f = P;
            Stamp(worldPos, f.fishRadius, into ? f.fishIn : f.fishOut);
        }

        // ------------------------------------------------------------------ each frame

        void LateUpdate()
        {
            var f = P;
            SetLook(f);
            bool want = mat != null && f.enabled && (FindBoat() != null || RiverLife.Current != null);
            Vector3 target = Vector3.zero;
            if (want && !Target(f, out target)) want = false;
            if (!want)
            {
                if (live) { Free(); live = false; }
                pending.Clear();
                Shader.SetGlobalVector(AId, new Vector4(0f, f.slopeGain, f.sampleTexels, ForceDebug || f.debugView > 0 ? 1f : 0f));
                return;
            }

            int wantRes = Mathf.ClosestPowerOfTwo(Mathf.Clamp(f.resolution, 64, 2048));
            float wantSize = Mathf.Clamp(f.size, 4f, 200f);
            Vector2 tgt = new Vector2(target.x, target.z);
            if (rt == null || res != wantRes || !Mathf.Approximately(size, wantSize) || fullFloat != f.fullFloat)
            {
                Free();
                res = wantRes; size = wantSize; fullFloat = f.fullFloat;
                rt = Make(); rt2 = Make();
                Clear(rt); Clear(rt2);
                centre = Snap(tgt);
                acc = 0f;
                stemCentre = new Vector2(1e9f, 1e9f);
                Debug.Log($"[Lulu] WaterRipples: field {res}^2 over {size:0.#} m ({size / res * 100f:0.#} cm a texel), {rt.format}");
            }
            live = true;
            float texel = size / res;
            mat.SetVector(ResId, new Vector4(res, 1f / res, 0f, 0f));

            // the window follows (by whole texels)
            if ((tgt - centre).magnitude > Mathf.Max(f.recenter, texel))
            {
                Vector2 nc = Snap(tgt);
                Vector2 d = (nc - centre) / texel;
                int dx = Mathf.RoundToInt(d.x), dy = Mathf.RoundToInt(d.y);
                if (Mathf.Abs(dx) >= res || Mathf.Abs(dy) >= res) { Clear(rt); }
                else
                {
                    mat.SetTexture(MainTex, rt);
                    mat.SetVector(ShiftId, new Vector4(dx, dy, 0f, 0f));
                    Full(rt2, 0);
                    (rt, rt2) = (rt2, rt);
                }
                centre += new Vector2(dx, dy) * texel;
            }

            // the stems press now and then
            StemPresses(f, texel);

            // what was pressed this frame
            Flush(f, texel);

            // the steps (fixed rate in game time)
            float dt = Time.deltaTime;
            int n = 0;
            if (dt > 0f)
            {
                float c = Mathf.Max(0f, f.waveSpeed);
                // C = c dt_step / texel must stay well under 0.7: more steps a second if the speed needs it
                float rate = Mathf.Max(Mathf.Max(f.stepsPerSecond, 10f), c / (0.6f * texel));
                acc += dt;
                n = Mathf.FloorToInt(acc * rate);
                acc -= n / rate;
                int cap = Mathf.Clamp(f.maxStepsPerFrame, 1, 32);
                if (n > cap) { n = cap; acc = 0f; }
                if (n > 0)
                {
                    float C = c / rate / texel;
                    mat.SetVector(StepId, new Vector4(C * C, Mathf.Exp(-Mathf.Max(0f, f.damping) / rate), Mathf.Clamp(f.viscosity, 0f, 0.2f), Mathf.Clamp(f.edge, 0.001f, 0.45f)));
                    mat.SetVector(Step2Id, new Vector4(Mathf.Clamp01(f.edgeDamp), Mathf.Exp(-Mathf.Max(0f, f.restore) / rate), 0f, 0f));
                    for (int i = 0; i < n; i++)
                    {
                        mat.SetTexture(MainTex, rt);
                        Full(rt2, 1);
                        (rt, rt2) = (rt2, rt);
                    }
                    Steps += n;
                }
            }
            StepsLastFrame = n;

            Shader.SetGlobalTexture(TexId, rt);
            Vector2 x0 = centre - Vector2.one * size * 0.5f;
            Shader.SetGlobalVector(RectId, new Vector4(x0.x, x0.y, 1f / size, texel));
            Shader.SetGlobalVector(AId, new Vector4(1f, f.slopeGain, f.sampleTexels, ForceDebug || f.debugView > 0 ? 1f : 0f));
        }

        static Boat FindBoat() => BoatWater.I != null ? BoatWater.I.Boat : null;

        /// <summary>Where the window wants to be: ahead of the boat when Lulu is in it, else Lulu (else the boat).</summary>
        static bool Target(BoatFxField f, out Vector3 at)
        {
            var g = Game.I;
            var boat = FindBoat();
            bool inBoat = boat != null && g != null && g.lulu != null && g.lulu.mode == MoveMode.Boat;
            if (inBoat)
            {
                Vector3 fw = boat.transform.forward; fw.y = 0f;
                fw = fw.sqrMagnitude > 1e-6f ? fw.normalized : Vector3.forward;
                at = boat.transform.position + fw * Mathf.Clamp(f.lead, 0f, f.size * 0.4f);
                return true;
            }
            if (g != null && g.lulu != null) { at = g.lulu.transform.position; return true; }
            if (boat != null) { at = boat.transform.position; return true; }
            at = Vector3.zero;
            return false;
        }

        /// <summary>The look's numbers, set every frame (the ambient swell needs them even without the field).</summary>
        void SetLook(BoatFxField f)
        {
            Shader.SetGlobalVector(BId, new Vector4(f.distort, f.light, f.dark, Mathf.Max(f.soft, 1e-4f)));
            Shader.SetGlobalVector(CId, new Vector4(f.ambient, f.ambientScale, f.ambientSpeed, f.debugGain));
            Shader.SetGlobalVector(DId, new Vector4(f.fadeStart, f.fadeEnd, f.ambientFadeStart, f.ambientFadeEnd));
            Shader.SetGlobalVector(EId, new Vector4(f.normalTilt, f.refract, f.viewShare, 0f));
            Color lc = f.lightColour.linear, dc = f.darkColour.linear;
            Shader.SetGlobalVector(LightId, new Vector4(lc.r, lc.g, lc.b, f.tint));
            Shader.SetGlobalVector(DarkId, new Vector4(dc.r, dc.g, dc.b, 0f));
            Shader.SetGlobalFloat(LineCutId, 1f - Mathf.Clamp01(f.stemLineShare));
            if (!live) Shader.SetGlobalTexture(TexId, Texture2D.blackTexture);
        }

        void StemPresses(BoatFxField f, float texel)
        {
            var river = RiverLife.Current;
            if (river == null || f.stemStrength == 0f || f.stemShare <= 0f)
            {
                if (stemAt.Count > 0) { stemAt.Clear(); stemW.Clear(); stemNext.Clear(); }
                return;
            }
            float t = Time.time;
            float half = size * 0.5f;
            if (river != stemRiver || (centre - stemCentre).magnitude > size * 0.15f)
            {
                stemRiver = river;
                stemCentre = centre;
                tmpAt.Clear(); tmpW.Clear();
                try { river.StemsNear(centre.y - half - 2f, centre.y + half + 2f, tmpAt, tmpW); } catch (Exception e) { Debug.LogWarning("[Lulu] WaterRipples: StemsNear failed: " + e.Message); }
                stemAt.Clear(); stemW.Clear(); stemNext.Clear();
                for (int i = 0; i < tmpAt.Count; i++)
                {
                    Vector3 p = tmpAt[i];
                    if (Mathf.Abs(p.x - centre.x) > half + 2f) continue;
                    // the same stems every time (by where they stand), a share of them
                    float h = Mathf.Abs(Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f) % 1f;
                    if (h > f.stemShare) continue;
                    stemAt.Add(p); stemW.Add(tmpW[i]);
                    stemNext.Add(t + (float)rng.NextDouble() * Mathf.Max(0.5f, f.stemInterval));
                }
            }
            int made = 0, cap = Mathf.Max(0, f.stemMaxPerFrame);
            for (int i = 0; i < stemAt.Count && made < cap; i++)
            {
                if (t < stemNext[i]) continue;
                stemNext[i] = t + Mathf.Max(0.5f, f.stemInterval) * (0.5f + (float)rng.NextDouble());
                Stamp(stemAt[i], f.stemRadius + 2.5f * stemW[i], f.stemStrength * (0.6f + 0.8f * (float)rng.NextDouble()));
                made++;
            }
        }

        void Flush(BoatFxField f, float texel)
        {
            if (pending.Count == 0) return;
            int cap = Mathf.Max(1, f.maxStampsPerFrame);
            float minR = Mathf.Max(0.5f, f.minRadiusTexels) * texel;
            Vector2 x0 = centre - Vector2.one * size * 0.5f;
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            GL.PushMatrix();
            GL.LoadOrtho();
            int done = 0;
            foreach (var pr in pending)
            {
                if (done >= cap) { Dropped++; continue; }
                float r = Mathf.Max(pr.r, minR);
                Vector2 ua = (pr.a - x0) / size, ub = pr.line ? (pr.b - x0) / size : ua;
                float neutral = Mathf.Clamp01(f.neutral);
                float ru = r / size, ext = ru * (neutral > 0f ? 4.2f : 2.2f);
                Vector2 lo = Vector2.Min(ua, ub) - Vector2.one * ext, hi = Vector2.Max(ua, ub) + Vector2.one * ext;
                if (hi.x < 0f || hi.y < 0f || lo.x > 1f || lo.y > 1f) { Dropped++; continue; }
                if (pr.line)
                {
                    mat.SetVector(StAId, new Vector4(ua.x, ua.y, ub.x, ub.y));
                    mat.SetVector(StBId, new Vector4(ru, pr.s, f.kick, neutral));
                    mat.SetPass(3);
                }
                else
                {
                    mat.SetVector(StAId, new Vector4(ua.x, ua.y, ru, pr.s));
                    mat.SetVector(StBId, new Vector4(f.kick, neutral, 0f, 0f));
                    mat.SetPass(2);
                }
                GL.Begin(GL.QUADS);
                GL.TexCoord2(lo.x, lo.y); GL.Vertex3(lo.x, lo.y, 0f);
                GL.TexCoord2(lo.x, hi.y); GL.Vertex3(lo.x, hi.y, 0f);
                GL.TexCoord2(hi.x, hi.y); GL.Vertex3(hi.x, hi.y, 0f);
                GL.TexCoord2(hi.x, lo.y); GL.Vertex3(hi.x, lo.y, 0f);
                GL.End();
                done++;
                Presses++;
            }
            GL.PopMatrix();
            RenderTexture.active = prev;
            pending.Clear();
        }

        // ------------------------------------------------------------------ the textures

        RenderTexture Make()
        {
            var fmt = fullFloat && SystemInfo.SupportsRenderTextureFormat(RenderTextureFormat.RGFloat) ? RenderTextureFormat.RGFloat : RenderTextureFormat.RGHalf;
            var r = new RenderTexture(res, res, 0, fmt, RenderTextureReadWrite.Linear)
            { name = "WaterRipples", filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp, useMipMap = false, autoGenerateMips = false };
            r.Create();
            return r;
        }

        void Free()
        {
            if (rt != null) { rt.Release(); Destroy(rt); rt = null; }
            if (rt2 != null) { rt2.Release(); Destroy(rt2); rt2 = null; }
            stemAt.Clear(); stemW.Clear(); stemNext.Clear();
            stemRiver = null;
        }

        static void Clear(RenderTexture r)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = r;
            GL.Clear(false, true, Color.clear);
            RenderTexture.active = prev;
        }

        Vector2 Snap(Vector2 p) { float t = size / res; return new Vector2(Mathf.Round(p.x / t) * t, Mathf.Round(p.y / t) * t); }

        /// <summary>The whole window into r with pass `pass` (texcoord = uv).</summary>
        void Full(RenderTexture r, int pass)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = r;
            mat.SetPass(pass);
            GL.PushMatrix();
            GL.LoadOrtho();
            GL.Begin(GL.QUADS);
            GL.TexCoord2(0f, 0f); GL.Vertex3(0f, 0f, 0f);
            GL.TexCoord2(0f, 1f); GL.Vertex3(0f, 1f, 0f);
            GL.TexCoord2(1f, 1f); GL.Vertex3(1f, 1f, 0f);
            GL.TexCoord2(1f, 0f); GL.Vertex3(1f, 0f, 0f);
            GL.End();
            GL.PopMatrix();
            RenderTexture.active = prev;
        }

        /// <summary>(for the log) the field now: the highest and lowest height, texels moving, where the window is.</summary>
        public string Probe()
        {
            if (rt == null) return "ripple field: off";
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var fmt = rt.format == RenderTextureFormat.RGFloat ? TextureFormat.RGFloat : TextureFormat.RGHalf;
            var t = new Texture2D(res, res, fmt, false, true);
            t.ReadPixels(new Rect(0, 0, res, res), 0, 0);
            t.Apply();
            RenderTexture.active = prev;
            var px = t.GetPixels();
            Destroy(t);
            float hi = 0f, lo = 0f; int moving = 0;
            foreach (var c in px) { hi = Mathf.Max(hi, c.r); lo = Mathf.Min(lo, c.r); if (Mathf.Abs(c.r) > 0.0005f) moving++; }
            return $"ripple field {res}^2 over {size:0.#} m centred ({centre.x:0.0}, {centre.y:0.0}): height {lo * 100f:0.00} .. {hi * 100f:0.00} cm, {moving} texels over 0.5 mm; {Steps} steps ({StepsLastFrame} last frame), {Presses} presses, {Dropped} dropped, {stemAt.Count} stems";
        }
    }
}
