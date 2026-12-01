using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-11-30: 「峡谷下船之后也要有脚印，像夜晚沙漠那样」) Footprints in the gorge's sand after Lulu steps off the boat.
    /// The night desert presses its prints into its own ground shader (NightSandTrail); the gorge's ground (LuluGorgeGround)
    /// has no such input, so here each of her steps (LuluController.Footstep) lays a small soft print on the ground under
    /// her instead: left and right in turn, turned with her, lying on the slope, and fading back into the sand.
    /// Works only in chapter 4 while she walks.
    /// </summary>
    [DefaultExecutionOrder(2260)]
    public class GorgeFootprints : MonoBehaviour
    {
        [Tooltip("How many prints at most (the oldest is lifted for a new one)")] public int count = 48;
        [Tooltip("Seconds a print stays before it has faded away")] public float life = 25f;
        [Tooltip("A print's size (m): width, length; replaced by her own sole's size, measured from her feet, when she has one")] public Vector2 size = new Vector2(0.2f, 0.32f);
        [Tooltip("Half the distance between the feet (m); replaced by her own when measured")] public float stance = 0.1f;
        [Tooltip("(Eva 2026-12-01) A wet print, just out of the water: the sand under it x this (dark, a little blue), alpha = how much")] public Color wetTint = new Color(0.32f, 0.34f, 0.45f, 1f);
        [Tooltip("A dry print in dry sand: the sand under it x this (the middle of the sole darker by the print's own map), alpha = how much")] public Color dryTint = new Color(0.85f, 0.8f, 0.74f, 0.9f);
        [Tooltip("Metres she walks from the water before her feet are dry (the prints go from wet to dry over them)")] public float wetMetres = 22f;
        [Tooltip("Seconds a wet print takes to dry where it lies")] public float dryingSeconds = 18f;

        static GorgeFootprints inst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst != null) return;
            var go = new GameObject("GorgeFootprints");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<GorgeFootprints>();
        }

        class Print { public Transform t; public Renderer r; public float born = -999f, wet; }
        // (Eva 2026-12-01) how far she has walked on the sand since the water, and her sole measured from her feet
        float walked = -1f; Vector3 lastStep;
        bool measured;
        /// <summary>(tests) the last print's wetness 0..1 and size.</summary>
        public static float LastWet { get; private set; }
        public static Vector2 PrintSize { get; private set; }
        Print[] prints;
        int next;
        LuluController hooked;
        Material mat;
        MaterialPropertyBlock mpb;
        int colorId;

        [Tooltip("The soft shadow under her feet (Eva 2026-11-30: running she looked to float: the gorge's low sun casts no shadow under her): size (m), darkness")]
        public Vector2 contactShadow = new Vector2(0.62f, 0.5f);
        Transform blob; Renderer blobR;

        /// <summary>(for tests) prints laid so far.</summary>
        public static int Laid { get; private set; }
        int misses;

        void Build()
        {
            // (Eva 2026-12-01) its own small shader, multiplied over the sand (Shaders/LuluGorgeFootprint, through
            // Resources/Materials/GorgeFootprint so it is in a build): a print darkens whatever sand it lies on by the same
            // share, by day and by night. (The built-in Sprites/Default and URP's Unlit, alpha or multiply, drew nothing here.)
            var tex = MakeTexture();
            var src = Resources.Load<Material>("Materials/GorgeFootprint");
            var sh = src != null ? src.shader : Shader.Find("Lulu/GorgeFootprint");
            if (sh == null || !sh.isSupported)
            {
                Debug.LogWarning("[Lulu] gorge footprints: no Lulu/GorgeFootprint shader");
                sh = Shader.Find("Universal Render Pipeline/Unlit");
            }
            mat = src != null && src.shader == sh ? new Material(src) : new Material(sh);
            mat.name = "GorgeFootprint";
            mat.SetTexture("_BaseMap", tex);
            colorId = Shader.PropertyToID("_BaseColor");
            mpb = new MaterialPropertyBlock();
            prints = new Print[count];
            var mesh = MakeQuad();
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("print");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = mesh;
                var r = go.AddComponent<MeshRenderer>();
                r.sharedMaterial = mat;
                r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                r.receiveShadows = false;
                go.SetActive(false);
                prints[i] = new Print { t = go.transform, r = r };
            }
        }

        void Update()
        {
            var g = Game.I;
            var lulu = g != null ? g.lulu : null;
            if (lulu != hooked)
            {
                if (hooked != null) hooked.Footstep -= OnStep;
                hooked = lulu;
                if (hooked != null) hooked.Footstep += OnStep;
            }
            bool here = g != null && g.chapter == Chapter.Gorge;
            if (!here) walked = -1f;        // (next time in the gorge she comes out of the water again)
            ContactShadow(here && lulu != null && (lulu.mode == MoveMode.Walk || lulu.mode == MoveMode.Scripted) ? lulu : null);
            if (prints == null) return;
            float now = Time.time;
            foreach (var p in prints)
            {
                if (!p.t.gameObject.activeSelf) continue;
                float age = now - p.born;
                if (age > life || !here) { p.t.gameObject.SetActive(false); continue; }
                float k = 1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(life * 0.4f, life, age));
                // a wet print dries where it lies, then fades back into the sand
                float w = p.wet * (1f - Mathf.SmoothStep(0f, 1f, age / Mathf.Max(1f, dryingSeconds)));
                var c = Color.Lerp(dryTint, wetTint, w); c.a *= k;
                mpb.SetColor(colorId, c);
                p.r.SetPropertyBlock(mpb);
            }
        }

        void OnStep(int n)
        {
            var g = Game.I;
            if (g == null || g.chapter != Chapter.Gorge || hooked == null || (hooked.mode != MoveMode.Walk && hooked.mode != MoveMode.Scripted)) return;
            if (prints == null) Build();
            Vector3 fwd = hooked.transform.forward; fwd.y = 0f;
            if (fwd.sqrMagnitude < 1e-4f) return;
            fwd.Normalize();
            Vector3 right = new Vector3(fwd.z, 0f, -fwd.x);
            if (!measured) Measure();
            Vector3 at = hooked.transform.position + right * (n % 2 == 0 ? stance : -stance);
            // the foot that is down now (the lower of her two feet), when her body has them
            var foot = Foot(n % 2 == 0);
            if (foot != null) { Vector3 f = foot.position; at.x = f.x; at.z = f.z; }
            // the ground under the foot: the nearest hit that is not Lulu herself (her own colliders are skipped)
            var hits = Physics.RaycastAll(at + Vector3.up * 0.6f, Vector3.down, 2.5f, ~0, QueryTriggerInteraction.Ignore);
            int best = -1;
            for (int i = 0; i < hits.Length; i++)
            {
                if (hits[i].collider.GetComponentInParent<LuluController>() != null || hits[i].collider.GetComponentInParent<GrooveTumble>() != null) continue;
                if (best < 0 || hits[i].distance < hits[best].distance) best = i;
            }
            if (best < 0) { if (Laid == 0 && misses++ % 20 == 0) Debug.Log("[Lulu] gorge footprints: no ground under the step"); return; }
            var hit = hits[best];
            // (Eva 2026-12-01) how far from the water: a step in the river (its bed under the water's level) leaves no print
            // (it would lie hidden under the water) and wets her feet again: the count starts afresh on the sand
            Vector3 flat = hooked.transform.position; flat.y = 0f;
            if (InWater(hit.point)) { walked = 0f; lastStep = flat; return; }
            if (walked < 0f) { walked = 0f; lastStep = flat; }
            walked += Vector3.Distance(flat, lastStep); lastStep = flat;
            var p = prints[next]; next = (next + 1) % prints.Length;
            p.t.position = hit.point + hit.normal * 0.04f;
            p.t.rotation = Quaternion.LookRotation(Vector3.ProjectOnPlane(fwd, hit.normal).normalized, hit.normal);
            p.t.localScale = new Vector3(size.x * (n % 2 == 0 ? 1f : -1f), 1f, size.y);
            p.born = Time.time;
            p.wet = 1f - Mathf.SmoothStep(0f, 1f, walked / Mathf.Max(1f, wetMetres));
            LastWet = p.wet; PrintSize = size;
            mpb.SetColor(colorId, Color.Lerp(dryTint, wetTint, p.wet));
            p.r.SetPropertyBlock(mpb);
            p.t.gameObject.SetActive(true);
            if (Laid++ == 0) Debug.Log($"[Lulu] gorge footprints: the first print, on {hit.collider.name}");
        }

        /// <summary>(Eva 2026-12-01) The ground at this point lies under the gorge's water (the river and its pools: one flat
        /// level, anchor.water_y of the gorge's export; the dry valley rises above it).</summary>
        static bool InWater(Vector3 ground)
        {
            var gd = GorgeDirector.Current;
            if (gd == null || gd.P == null) return false;
            float wy = gd.ToWorld(new Vector3(0f, gd.P.F("anchor.water_y", 0f), 0f)).y;
            return ground.y < wy + 0.02f;
        }

        Animator Anim() => hooked != null && hooked.body != null && hooked.body.Model != null ? hooked.body.Model.animator : null;

        Transform Foot(bool left)
        {
            var a = Anim();
            if (a == null || !a.isHuman) return null;
            return a.GetBoneTransform(left ? HumanBodyBones.LeftFoot : HumanBodyBones.RightFoot);
        }

        /// <summary>Her sole, from her own feet: the length heel to toe tip (the foot bone to the toe bone, and as far again
        /// past it: the boot's round toe), the width about two thirds of it; the stance from where her two feet are.</summary>
        void Measure()
        {
            measured = true;
            var a = Anim();
            if (a == null || !a.isHuman) { Debug.Log("[Lulu] gorge footprints: no humanoid feet, default size"); return; }
            Transform lf = a.GetBoneTransform(HumanBodyBones.LeftFoot), rf = a.GetBoneTransform(HumanBodyBones.RightFoot),
                lt = a.GetBoneTransform(HumanBodyBones.LeftToes);
            if (lf == null || rf == null) return;
            // the boot itself: the renderers' vertices round the foot bone are not reachable cheaply, so the bone lengths
            float toe = lt != null ? Vector3.Distance(lf.position, lt.position) : 0f;
            // the boot's sole: heel a little behind the ankle, the round toe a little past the toe bone (measured 2026-12-01: the
            // foot bone to the toe bone 0.15 m → a sole about 0.26 m long and 0.16 m wide, the two feet 0.24 m apart)
            float len = toe > 0.02f ? Mathf.Clamp(toe * 1.7f, 0.16f, 0.4f) : size.y;
            size = new Vector2(len * 0.6f, len);
            stance = Mathf.Clamp(Vector3.Distance(lf.position, rf.position) * 0.5f, 0.05f, 0.25f);
            Debug.Log($"[Lulu] gorge footprints: her sole {size.x:0.00} x {size.y:0.00} m (foot to toe {toe:0.000} m), stance {stance:0.00} m");
        }

        /// <summary>A soft round shadow on the ground under her, darker the nearer her feet are to it (she lifts off it in the
        /// run's flight), so her feet read as on the sand.</summary>
        void ContactShadow(LuluController lulu)
        {
            if (lulu == null || contactShadow.y <= 0f) { if (blob != null) blob.gameObject.SetActive(false); return; }
            if (prints == null) Build();
            if (blob == null)
            {
                var go = new GameObject("contact shadow");
                go.transform.SetParent(transform, false);
                go.AddComponent<MeshFilter>().sharedMesh = MakeQuad();
                blobR = go.AddComponent<MeshRenderer>();
                blobR.sharedMaterial = new Material(mat) { name = "GorgeContactShadow", mainTexture = MakeBlob() };
                if (blobR.sharedMaterial.HasProperty("_BaseMap")) blobR.sharedMaterial.SetTexture("_BaseMap", blobR.sharedMaterial.mainTexture);
                blobR.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                blobR.receiveShadows = false;
                blob = go.transform;
            }
            Vector3 at = lulu.transform.position;
            float best = float.MaxValue; RaycastHit hit = default;
            foreach (var h in Physics.RaycastAll(at + Vector3.up * 0.5f, Vector3.down, 2f, ~0, QueryTriggerInteraction.Ignore))
            {
                if (h.collider.GetComponentInParent<LuluController>() != null || h.collider.GetComponentInParent<GrooveTumble>() != null) continue;
                if (h.distance < best) { best = h.distance; hit = h; }
            }
            if (best == float.MaxValue || InWater(hit.point)) { blob.gameObject.SetActive(false); return; }
            blob.gameObject.SetActive(true);
            blob.position = hit.point + hit.normal * 0.035f;
            blob.rotation = Quaternion.FromToRotation(Vector3.up, hit.normal);
            float lift = Mathf.Max(0f, at.y - hit.point.y);
            blob.localScale = new Vector3(contactShadow.x, 1f, contactShadow.x * 0.85f) * (1f + lift * 0.6f);
            var c = Color.black; c.a = contactShadow.y * Mathf.Clamp01(1f - lift / 0.6f);
            mpb.SetColor(colorId, c);
            blobR.SetPropertyBlock(mpb);
        }

        static Texture2D MakeBlob()
        {
            const int N = 64;
            var t = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "GorgeContactShadow" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float u = (x + 0.5f) / N * 2f - 1f, v = (y + 0.5f) / N * 2f - 1f;
                    float d = Mathf.Sqrt(u * u + v * v);
                    float a = 1f - Mathf.SmoothStep(0.15f, 1f, d);
                    px[y * N + x] = new Color32(255, 255, 255, (byte)(a * a * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        /// <summary>A unit quad lying flat (in x, z), facing up.</summary>
        static Mesh MakeQuad()
        {
            var m = new Mesh { name = "print" };
            m.vertices = new[] { new Vector3(-0.5f, 0, -0.5f), new Vector3(0.5f, 0, -0.5f), new Vector3(-0.5f, 0, 0.5f), new Vector3(0.5f, 0, 0.5f) };
            m.uv = new[] { new Vector2(0, 0), new Vector2(1, 0), new Vector2(0, 1), new Vector2(1, 1) };
            m.triangles = new[] { 0, 2, 1, 2, 3, 1 };
            m.normals = new[] { Vector3.up, Vector3.up, Vector3.up, Vector3.up };
            m.RecalculateBounds();
            return m;
        }

        /// <summary>A soft footprint: the ball of the foot and the heel, darkest in the middle, no hard edge.</summary>
        static Texture2D MakeTexture()
        {
            const int W = 32, H = 64;
            var t = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "GorgeFootprint" };
            var px = new Color32[W * H];
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    float u = (x + 0.5f) / W * 2f - 1f, v = (y + 0.5f) / H;
                    float ball = Blob(u, v, 0.05f, 0.7f, 0.8f, 0.24f);
                    float heel = Blob(u, v, -0.03f, 0.24f, 0.62f, 0.18f);
                    float a = Mathf.Clamp01(Mathf.Max(ball, heel * 0.9f) + 0.35f * Blob(u, v, 0f, 0.47f, 0.45f, 0.3f));
                    // the middle of the sole pressed deeper (darker): the colour's share, 0.5 in the middle .. 0.8 at the rim
                    float core = Mathf.Clamp01(Mathf.Max(Blob(u, v, 0.05f, 0.7f, 0.6f, 0.17f), Blob(u, v, -0.03f, 0.24f, 0.45f, 0.13f)));
                    byte g = (byte)(Mathf.Lerp(0.8f, 0.5f, core) * 255f);
                    px[y * W + x] = new Color32(g, g, g, (byte)(a * 255f));
                }
            t.SetPixels32(px);
            t.Apply();
            return t;
        }

        static float Blob(float u, float v, float cu, float cv, float ru, float rv)
        {
            float du = (u - cu) / ru, dv = (v - cv) / rv;
            float d = Mathf.Sqrt(du * du + dv * dv);
            return 1f - Mathf.SmoothStep(0.55f, 1f, d);
        }
    }
}
