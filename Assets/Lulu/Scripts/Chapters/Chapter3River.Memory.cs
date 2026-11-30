using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 二 · 溪流, under the water (Docs/source/Lulu_Final_Narrative.md 〔S04〕〔E02 · E03 · E04〕〔I05〕; Docs/RIVER_PORT_PLAN.md §11.14),
    /// on the fall's two hooks (Chapter3River.Fall.cs):
    ///   S04 the flower below his feet: its heart lights up, a dozen-odd orange fireflies come out from between the petals, go once
    ///       round him, then gather under the boat's bottom and light it warm (the way: he looks up and sees the boat). The fireflies
    ///       are the swarm's own orange ones (FireflySwarm.AddOrange / OrangeMode; the ones Persist.AfterLibrary gives a jump-in are
    ///       hidden at the fall's start and are the ones that come out), so the entity count does not grow.
    ///   E02–E04 within 1.5 m under the boat: the memory, about 45 s, projected on the boat's planks in the orange light. The library
    ///       memory's (Chapter2Library.Memory) beat, unchanged: a small girl's hand holds his finger; hold LMB and she leads it,
    ///       tap … a long pause … the next … tap; the mouse can pull it only a little; letting go (after 6 s) or the time ends it;
    ///       the "da" on each tap and her laugh at 20 s as cue points (the sounds are placeholders). Not the dog at her feet (cut).
    ///       The library's code is left as it was (chapter 2 unchanged); this is its copy for the boat.
    ///   I05 afterwards the oranges stay round him (not in the queue) and go with him into the boat.
    /// Every number in the -river-tune file (fire.*, memory.*), read when each starts.
    /// </summary>
    public partial class Chapter3River
    {
        readonly List<OrangeFly> fallOranges = new List<OrangeFly>();
        // (§11.15) no lamps (a point light filled the whole boat with flat red): two soft warm spots that only the under-water
        // light of Lulu/Toon reads (LuluRiver.hlsl _RiverUnderSpotA / B)
        static readonly int SpotAId = Shader.PropertyToID("_RiverUnderSpotA"), SpotACId = Shader.PropertyToID("_RiverUnderSpotAC"),
            BoatRId = Shader.PropertyToID("_RiverUnderBoatR"), SpotBId = Shader.PropertyToID("_RiverUnderSpotB"), SpotBCId = Shader.PropertyToID("_RiverUnderSpotBC");
        void SpotA(Vector3 at, float k)
        {
            Color c = FC("fire.glow_colour").linear * (FS("fire.glow_k") * k);
            Shader.SetGlobalVector(SpotAId, new Vector4(at.x, at.y, at.z, k > 0f ? FS("fire.glow_r") : 0f));
            Shader.SetGlobalVector(SpotACId, new Vector4(c.r, c.g, c.b, FS("fire.plank_w")));
            Vector3 r = boat.transform.right;
            Shader.SetGlobalVector(BoatRId, new Vector4(r.x, r.y, r.z, FS("fire.seam_dark")));
        }
        void SpotB(Vector3 at, float k)
        {
            Color c = FC("fall.heart_col").linear * (FS("fire.heart_k") * k);
            float hr = FS("fall.heart_r") > 0f ? FS("fall.heart_r") : FS("fire.heart_glow_r");
            Shader.SetGlobalVector(SpotBId, new Vector4(at.x, at.y, at.z, k > 0f ? hr : 0f));
            Shader.SetGlobalVector(SpotBCId, new Vector4(c.r, c.g, c.b, 0f));
        }
        Transform heartAt;
        bool firefliesGathered;
        float gatherAt = -1f;

        static Color FC(string n) { var v = RiverLight.Static(n); return new Color(v[0], v.Length > 1 ? v[1] : v[0], v.Length > 2 ? v[2] : v[0]); }

        /// <summary>The swarm's orange ones go dark for the fall (they come out of the flower later).</summary>
        void HideOranges()
        {
            fallOranges.Clear();
            foreach (var o in Swarm.oranges) if (o.alive) { o.brightness = 0f; fallOranges.Add(o); }
        }

        /// <summary>The boat's bottom (world): the lowest point of its renderers, under its middle.</summary>
        Vector3 BoatBottom()
        {
            float y = boat.transform.position.y - 0.3f;
            bool any = false;
            foreach (var r in boat.GetComponentsInChildren<Renderer>())
            {
                if (r is ParticleSystemRenderer || !r.enabled) continue;
                y = any ? Mathf.Min(y, r.bounds.min.y) : r.bounds.min.y; any = true;
            }
            var p = boat.transform.position; p.y = y;
            return p;
        }

        /// <summary>S04: out of the flower, once round him, up under the boat.</summary>
        float heartBoost;
        OrangeFly heartFly;

        /// <summary>(§11.23) The flower's heart from the moment he lets go until he is aboard: a warm light, brighter the deeper it is
        /// (fall.heart_top .. fall.heart_deep by fall.heart_depth), flaring while the fireflies come out (heartBoost), lighting the petals
        /// round it (SpotB, Lulu/Toon) and itself a small soft light (one of the swarm's orange lights, fall.heart_dot*).</summary>
        IEnumerator HeartGlow()
        {
            float top = RiverCourse.WaterTop;
            if (FS("fall.heart_dot") > 0f)
            {
                heartFly = Swarm.AddOrange(heartAt != null ? heartAt.position : Lulu.transform.position, OrangeMode.Perch);
                heartFly.color = FC("fall.heart_col"); heartFly.steady = true;
            }
            while (FallActive && heartAt != null)
            {
                float depth = top - heartAt.position.y;
                float k = Mathf.Lerp(FS("fall.heart_top"), FS("fall.heart_deep"), Mathf.Clamp01(depth / Mathf.Max(FS("fall.heart_depth"), 0.1f)));
                k *= 1f + heartBoost * FS("fire.heart_boost");
                SpotB(heartAt.position, k);
                if (heartFly != null)
                {
                    heartFly.target = heartAt.position; heartFly.pos = heartAt.position;
                    heartFly.brightness = k * FS("fall.heart_dot");
                    heartFly.size = FS("fall.heart_dot_size"); heartFly.halo = FS("fall.heart_dot_halo"); heartFly.haloK = FS("fall.heart_dot_halo_k");
                }
                yield return null;
            }
            if (heartFly != null) { heartFly.alive = false; heartFly = null; }
        }

        /// <summary>S04 (§11.23): one after another out of the heart, round the flower and him, rising; then a string up to the boat.</summary>
        IEnumerator FireflyBirth(Vector3 at)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(FS("fire.count")), 1, 30);
            while (fallOranges.Count < n) { var o = Swarm.AddOrange(at, OrangeMode.FlyTo); o.brightness = 0f; fallOranges.Add(o); }
            Vector3 Heart() => heartAt != null ? heartAt.position : at;
            var rnd = new System.Random(19);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            // the heart flares
            float heartT = Mathf.Max(FS("fire.heart_time"), 0.1f);
            for (float t = 0f; t < heartT; t += Time.deltaTime) { heartBoost = Mathf.SmoothStep(0f, 1f, t / heartT); yield return null; }
            int m = fallOranges.Count;
            float gap = FS("fire.emerge_gap"), outT = Mathf.Max(FS("fire.emerge_out"), 0.1f), outR = FS("fire.emerge_r");
            float orbR = FS("fire.orbit_r"), turns = FS("fire.orbit_turns"), rise = FS("fire.rise");
            float orbitT = Mathf.Max(FS("fire.orbit_time"), 0.1f);
            float sz = FS("fire.size_under"), halo = FS("fire.halo_under"), bright = FS("fire.brightness");
            var ang0 = new float[m]; var rad = new float[m]; var hgt = new float[m];
            for (int i = 0; i < m; i++)
            {
                var o = fallOranges[i];
                o.color = FC("fire.colour"); o.size = sz; o.halo = halo; o.haloK = FS("fire.halo_k"); o.steady = true;
                o.pos = Heart(); o.mode = OrangeMode.FlyTo; o.speed = 2f; o.target = o.pos; o.brightness = 0f;
                ang0[i] = i / (float)m * Mathf.PI * 2f * 0.37f + R(-0.2f, 0.2f);      // (they come out on one side, then fan round)
                rad[i] = orbR * R(0.8f, 1.2f); hgt[i] = R(-0.3f, 0.5f);
            }
            float total = (m - 1) * gap + outT + orbitT;
            bool shotOut = false, shotRound = false;
            for (float t = 0f; t < total; t += Time.deltaTime)
            {
                Vector3 h = Heart();
                Vector3 centre = (h + Lulu.transform.position + Vector3.up * 0.6f) * 0.5f;
                for (int i = 0; i < m; i++)
                {
                    var o = fallOranges[i];
                    float tl = t - i * gap;
                    if (tl < 0f) { o.pos = h; o.brightness = 0f; continue; }
                    if (tl < outT)
                    {
                        // out of the heart, lighting up
                        float u = tl / outT;
                        Vector3 dir = new Vector3(Mathf.Cos(ang0[i]), 0.6f, Mathf.Sin(ang0[i])).normalized;
                        o.mode = OrangeMode.FlyTo; o.speed = outR / outT * 1.5f;
                        o.target = h + dir * outR;
                        o.brightness = bright * Mathf.SmoothStep(0f, 1f, u);
                        continue;
                    }
                    // round the flower and him, rising
                    float v = Mathf.Clamp01((tl - outT) / orbitT);
                    float a = ang0[i] + v * turns * Mathf.PI * 2f;
                    o.mode = OrangeMode.Guide; o.speed = 3f; o.brightness = bright;
                    o.target = centre + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * Mathf.Lerp(outR + 0.3f, rad[i], Mathf.SmoothStep(0f, 1f, v * 3f))
                               + Vector3.up * (hgt[i] + rise * Mathf.SmoothStep(0f, 1f, v));
                }
                heartBoost = 1f - Mathf.SmoothStep(0f, 1f, (t - (m - 1) * gap) / Mathf.Max(orbitT, 0.1f));
                if (!shotOut && t > m * 0.5f * gap + outT) { shotOut = true; BeatShotOnly("fireflies_out"); }
                if (!shotRound && t > total * 0.85f) { shotRound = true; BeatShotOnly("fireflies_round"); }
                yield return null;
            }
            heartBoost = 0f;
            // up to the boat, one after another: a string
            Vector3 bottom = BoatBottom();
            float gr = FS("fire.gather_r"), chain = FS("fire.chain_gap");
            gatherAt = Time.time;
            Vector3 spot = bottom + Vector3.down * FS("fire.light_down");
            float gT = Mathf.Max(FS("fire.gather_time"), 0.1f) + (m - 1) * chain;
            bool shot = false;
            var left = new bool[m];
            for (float t = 0f; t < gT; t += Time.deltaTime)
            {
                for (int i = 0; i < m; i++)
                {
                    if (left[i] || t < i * chain) continue;
                    left[i] = true;
                    var o = fallOranges[i];
                    float a = R(0f, Mathf.PI * 2f), d = Mathf.Sqrt(R(0f, 1f)) * gr;
                    o.mode = OrangeMode.Guide; o.speed = FS("fire.gather_speed");
                    o.target = bottom + new Vector3(Mathf.Cos(a) * d, -R(0.12f, 0.4f), Mathf.Sin(a) * d * 1.6f);
                }
                Vector3 mid = Vector3.zero; foreach (var o in fallOranges) mid += o.pos; mid /= Mathf.Max(fallOranges.Count, 1);
                float k = Mathf.SmoothStep(0f, 1f, t / gT);
                SpotA(Vector3.Lerp(mid, spot, k), k);
                if (!shot && t > gT * 0.75f) { shot = true; BeatShotOnly("fireflies"); }
                yield return null;
            }
            SpotA(spot, 1f);
            firefliesGathered = true;
        }

        /// <summary>I05: round him, not in the queue, into the boat with him.</summary>
        void OrangesRoundHim()
        {
            foreach (var o in fallOranges)
            {
                if (!o.alive) continue;
                o.mode = OrangeMode.Orbit; o.speed = 3f; o.brightness = Mathf.Max(o.brightness, 1f);
                o.size = 1f; o.halo = 0f; o.steady = false;           // (out of the water: as they are everywhere else)
                o.orbitRadius = Random.Range(0.6f, 1.4f); o.orbitHeight = Random.Range(0.5f, 1.5f);
                o.orbitSpeed = Random.Range(25f, 70f) * (Random.value < 0.5f ? -1 : 1);
            }
        }

        void FallLightsOff()
        {
            SpotA(Vector3.zero, 0f); SpotB(Vector3.zero, 0f);
        }

        // a soft round blot (white, alpha the same): the memory's images are light on the wood, no edge anywhere
        static Texture2D blot;
        static Texture2D Blot()
        {
            if (blot != null) return blot;
            const int N = 64;
            blot = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "memory_blot" };
            var px = new Color32[N * N];
            for (int y = 0; y < N; y++) for (int x = 0; x < N; x++)
            {
                float dx = (x + 0.5f) / N * 2f - 1f, dy = (y + 0.5f) / N * 2f - 1f;
                float r2 = dx * dx + dy * dy;
                float a = r2 >= 1f ? 0f : Mathf.Exp(-r2 * 3.2f) * (1f - r2);
                byte b = (byte)Mathf.RoundToInt(Mathf.Clamp01(a) * 255f);
                px[y * N + x] = new Color32(b, b, b, b);
            }
            blot.SetPixels32(px); blot.Apply();
            return blot;
        }
        Transform Blob(Transform parent, Vector3 pos, Vector2 size, float turn, Material m)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localRotation = Quaternion.Euler(90f, turn, 0f);       // lying on the planks
            go.transform.localScale = new Vector3(size.x, size.y, 1f);
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        Transform MemPart(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        // ---- (§11.28) the boat's underside during the memory (Lulu/MemoryUnder, Resources/River/memory_under.shader)
        // The boat floats with its bottom 5 cm under the top (join48: bottom y 4.95, the top 5.00), so from under the water it was seen
        // through the water's underside: streaked by the ripples' bending, greyed by the fog on things over the water, no warm light on
        // it (the oranges' SpotA only reads on what is under the top). This layer, just under the top over the boat's outline, is what
        // the memory's camera sees instead: a readable warm-dark plank surface lit by the fireflies themselves.
        Transform memUnder; Material memUnderMat; float memUnderK;
        Transform memHead;
        static readonly int MemFliesId = Shader.PropertyToID("_MemFlies"), MemFlyCountId = Shader.PropertyToID("_MemFlyCount"),
            MemBoatRId = Shader.PropertyToID("_MemBoatR"), MemBoatCId = Shader.PropertyToID("_MemBoatC"), MemFogColId = Shader.PropertyToID("_MemFogCol"),
            RiverUnderShallowId = Shader.PropertyToID("_RiverUnderShallow");
        readonly Vector4[] memFlies = new Vector4[16];

        void MemUnderMake()
        {
            if (FS("memory.boat_under") < 0.5f || memUnder != null) return;
            var sh = Resources.Load<Shader>("River/memory_under");
            if (sh == null) { Debug.LogWarning("[Lulu] memory: Resources/River/memory_under.shader is missing; the boat's underside as it was"); return; }
            Transform bt = boat.transform;
            Vector3 R = bt.right; R.y = 0f; R = R.sqrMagnitude > 1e-6f ? R.normalized : Vector3.right;
            Vector3 F = bt.forward; F.y = 0f; F = F.sqrMagnitude > 1e-6f ? F.normalized : Vector3.forward;
            // its outline: the boat's meshes (not the oars), in the boat's own axes
            Vector3 c = bt.position; float hx = 0.3f, hz = 0.3f;
            foreach (var mf in boat.GetComponentsInChildren<MeshFilter>())
            {
                if (mf.sharedMesh == null) continue;
                bool oar = false; for (var t = mf.transform; t != null && t != bt; t = t.parent) if (t.name.Contains("Oar")) { oar = true; break; }
                if (oar) continue;
                var mb = mf.sharedMesh.bounds;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 w = mf.transform.TransformPoint(new Vector3((k & 1) == 0 ? mb.min.x : mb.max.x, (k & 2) == 0 ? mb.min.y : mb.max.y, (k & 4) == 0 ? mb.min.z : mb.max.z));
                    hx = Mathf.Max(hx, Mathf.Abs(Vector3.Dot(w - c, R))); hz = Mathf.Max(hz, Mathf.Abs(Vector3.Dot(w - c, F)));
                }
            }
            var sz = RiverLight.Static("memory.boat_size");
            float y = Mathf.Min(BoatBottom().y, RiverCourse.WaterTop) - sz[1];
            var go = GameObject.CreatePrimitive(PrimitiveType.Quad);
            Destroy(go.GetComponent<Collider>());
            go.name = "Memory_BoatUnder";
            go.transform.SetPositionAndRotation(new Vector3(c.x, y, c.z), Quaternion.LookRotation(Vector3.up, F));
            go.transform.localScale = new Vector3(2f * hx * sz[0], 2f * hz * sz[0], 1f);
            memUnderMat = new Material(sh) { name = "memory_under" };
            var rd = go.GetComponent<Renderer>();
            rd.sharedMaterial = memUnderMat;
            rd.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; rd.receiveShadows = false;
            memUnder = go.transform; memUnderK = 0f;
            Shader.SetGlobalVector(MemBoatRId, R); Shader.SetGlobalVector(MemBoatCId, c);
            Debug.Log($"[Lulu] memory: the boat's underside layer at {go.transform.position}, {2f * hx * sz[0]:0.00} x {2f * hz * sz[0]:0.00} m (the boat's bottom {BoatBottom().y:0.00}, the top {RiverCourse.WaterTop:0.00})");
        }

        /// <summary>Its colours and light from the tune file, the fireflies where they are now, faded towards `target`.</summary>
        void MemUnderUpdate(float target, float dt)
        {
            if (memUnder == null || memUnderMat == null) return;
            memUnderK = Mathf.MoveTowards(memUnderK, target, dt / Mathf.Max(FS("memory.boat_fade"), 0.05f));
            var m = memUnderMat;
            m.SetColor("_Base", FC("memory.boat_base").linear);
            m.SetColor("_Wood", FC("memory.boat_wood").linear);
            m.SetColor("_LightCol", FC("memory.boat_light_col").linear * FS("memory.boat_light_k"));
            m.SetFloat("_LightR", FS("memory.boat_light_r"));
            var pl = RiverLight.Static("memory.boat_planks");
            m.SetVector("_Planks", new Vector4(pl[0], pl.Length > 1 ? pl[1] : 0.45f, pl.Length > 2 ? pl[2] : 0.12f, FS("memory.defocus")));
            var fg = RiverLight.Static("memory.boat_fog");
            m.SetVector("_Fog", new Vector4(fg[0], fg.Length > 1 ? fg[1] : 5f, 0f, 0f));
            var sz = RiverLight.Static("memory.boat_size");
            m.SetVector("_Edge", new Vector4(sz.Length > 2 ? sz[2] : 0.3f, memUnderK, 0f, 0f));
            int n = 0;
            foreach (var o in fallOranges)
            {
                if (n >= 16) break;
                if (!o.alive || o.brightness <= 0.01f) continue;
                memFlies[n++] = new Vector4(o.pos.x, o.pos.y, o.pos.z, o.brightness);
            }
            for (int k = n; k < 16; k++) memFlies[k] = Vector4.zero;
            Shader.SetGlobalVectorArray(MemFliesId, memFlies);
            Shader.SetGlobalFloat(MemFlyCountId, n);
            Shader.SetGlobalVector(MemFogColId, Shader.GetGlobalVector(RiverUnderShallowId));
        }

        IEnumerator MemUnderOut()
        {
            while (memUnder != null && memUnderK > 0f) { MemUnderUpdate(0f, Time.deltaTime); yield return null; }
            if (memUnder != null) Destroy(memUnder.gameObject);
            memUnder = null;
        }

        /// <summary>(§11.28) the fireflies' glows soft where they meet a surface (FireflyAdditive _Soft), on the swarm's own materials.</summary>
        void FlySoft(float metres)
        {
            if (Swarm == null) return;
            foreach (var r in Swarm.GetComponentsInChildren<ParticleSystemRenderer>(true))
                foreach (var mm in r.sharedMaterials)
                    if (mm != null && mm.HasProperty("_Soft")) mm.SetFloat("_Soft", metres);
        }

        /// <summary>E02–E04 under the boat (the library memory's beat; see the class comment). lp: where he is; returns where he ends.</summary>
        IEnumerator UnderBoatMemory(System.Action<Vector3> placed, Vector3 lp)
        {
            Vector3 bottom = BoatBottom();
            Transform bt = boat.transform;
            // the planks face down: the "page" is laid on them, its local up pointing down into the water (so the library's
            // layout, the hand a little over the page and the dip of each tap, works the same, the taps going up into the wood)
            var mem = new GameObject("Memory_UnderBoat").transform;
            mem.position = bottom + Vector3.down * FS("memory.below") + bt.right * FS("memory.side");
            mem.rotation = Quaternion.LookRotation(bt.forward, Vector3.down);
            var wc = FC("memory.warm"); var gc = FC("memory.wash");
            var warm = new Material(Mats.AdditiveBase) { mainTexture = Blot(), color = new Color(wc.r, wc.g, wc.b, FS("memory.hand_alpha")) };
            var wash = new Material(Mats.AdditiveBase) { mainTexture = Blot(), color = new Color(gc.r, gc.g, gc.b, FS("memory.wash_alpha")) };
            // the wash: two overlapping blots, wider than the hand's path, melting into the planks all round
            Blob(mem, new Vector3(-0.04f, 0.004f, 0.01f), new Vector2(0.95f, 0.7f), 8f, wash);
            Blob(mem, new Vector3(0.08f, 0.005f, -0.03f), new Vector2(0.7f, 0.55f), -14f, wash);
            var words = new List<Vector3>();
            for (int row = 0; row < 3; row++) for (int c = 0; c < 4; c++) words.Add(new Vector3(-0.18f + c * 0.12f, 0.02f, 0.1f - row * 0.09f));
            // her hand: a soft palm, four soft fingers closed round his finger, a trace of her wrist (light, not a shape)
            var hand = new GameObject("her_hand").transform; hand.SetParent(mem, false); hand.localPosition = words[0] + new Vector3(0, 0.04f, -0.06f);
            Blob(hand, new Vector3(0f, 0f, 0f), new Vector2(0.15f, 0.13f), 0f, warm);
            for (int f = 0; f < 4; f++) Blob(hand, new Vector3(-0.045f + f * 0.03f, 0.001f, 0.075f), new Vector2(0.045f, 0.1f), (f - 1.5f) * 6f, warm);
            Blob(hand, new Vector3(0.01f, -0.001f, -0.13f), new Vector2(0.11f, 0.22f), 4f, warm);

            // he drifts to under it, his hand up to the planks
            Vector3 from = lp, to = mem.position + Vector3.down * FS("memory.reach") - bt.right * 0.12f;
            Quaternion rot0 = Lulu.transform.rotation, rot1 = Quaternion.LookRotation(bt.forward);
            // (§11.26) no faster than memory.drift_speed: it can take him from the boat's side now, not only from under it
            float driftT = Mathf.Max(1.2f, Vector3.Distance(from, to) / Mathf.Max(FS("memory.drift_speed"), 0.1f));
            memoryLive = true; memoryClock = 0f;
            for (float t = 0f; t < driftT; t += Time.deltaTime) { float u = Mathf.SmoothStep(0f, 1f, t / driftT); placed(Vector3.Lerp(from, to, u)); Lulu.Place(Vector3.Lerp(from, to, u), Quaternion.Slerp(rot0, rot1, u)); yield return null; }
            lp = to;

            PostFX.I.memory = 1f;
            // (§11.28) the boat's underside as its own layer, the ripples' lines off the top, the glows soft, out of focus as asked
            MemUnderMake();
            RiverLight.MemoryK = 1f;
            FlySoft(FS("memory.fly_soft"));
            var memAn = Body.Model != null ? Body.Model.animator : null;
            memHead = memAn != null && memAn.isHuman ? memAn.GetBoneTransform(HumanBodyBones.Head) : null;
            float focus0 = PostFX.I.focus;
            PostFX.I.focus = Mathf.Max(focus0, FS("memory.defocus"));
            // (the white queue behind her passed by this camera as a white dashed line across the right of the picture)
            float white0 = Swarm != null ? Swarm.whiteBrightness : 1f;
            if (Swarm != null) Swarm.whiteBrightness = white0 * FS("memory.queue");
            // (§11.28) the right oar lies 1.3 m straight over the memory's camera (memory.cam_side puts it under the boat's right side):
            // seen up through the rippled top it was the white dashed line down the right of the picture. The camera is under the
            // water all through the memory, so over the water nothing shows of this
            var oarsOff = new List<Renderer>();
            if (FS("memory.oars") < 0.5f)
                foreach (var oar in new[] { boat.oarLeft, boat.oarRight })
                    if (oar != null) foreach (var r in oar.GetComponentsInChildren<Renderer>()) if (r.enabled) { r.enabled = false; oarsOff.Add(r); }
            Music.Set("theme", 1f, 1.5f);                         // her motif (the cue point; the music is Roma's)
            // the camera comes in close: the planks in the orange light and his raised hand, from his side and below
            Vector3 camOff = bt.right * FS("memory.cam_side") + Vector3.down * FS("memory.cam_down") - bt.forward * 0.15f;
            Cam.SetOverride(() => CamPose.LookAt(mem.position + camOff, mem.position + Vector3.down * 0.12f, FS("memory.cam_fov")), 1.8f);
            Body.pose = HandPose.Reach;

            float t2 = 0f, sinceTap = 0f, waitStart = 0f, secs = FS("memory.seconds");
            int word = 0; bool started = false, laughed = false, shot = false;
            Vector2 pull = Vector2.zero;
            // (§11.26) a way out for the player: after memory.leave_after s, swimming (WASD, pressed afresh: not the key still held from
            // swimming in) for memory.leave_hold s lets go of it. And memory.seconds at most, as before
            string why = "time";
            bool moveFresh = !(LuluInput.Live && LuluInput.Move.sqrMagnitude > 0.04f);
            float leaveAfter = FS("memory.leave_after"), leaveHold = FS("memory.leave_hold"), leaving = 0f;
            Vector3 handPos = hand.localPosition;
            while (t2 < secs)
            {
                float dt = Time.deltaTime; t2 += dt;
                MemUnderUpdate(1f, dt);
                // (§11.28) the gathered fireflies hang 0.1-0.4 m under the planks, where her head is: one inside it drew its glow over her
                // face from the memory's camera (join47: the orange patch on her head). None nearer her head's middle than memory.fly_head
                float flyHead = FS("memory.fly_head");
                if (flyHead > 0f && memHead != null)
                {
                    Vector3 hc = memHead.position + memHead.up * 0.12f;
                    foreach (var o in fallOranges)
                    {
                        if (!o.alive) continue;
                        Vector3 d = o.pos - hc;
                        if (d.sqrMagnitude < flyHead * flyHead) o.pos = hc + (d.sqrMagnitude > 1e-6f ? d.normalized : Vector3.up) * flyHead;
                        Vector3 dt2 = o.target - hc;
                        if (dt2.sqrMagnitude < flyHead * flyHead) o.target = hc + (dt2.sqrMagnitude > 1e-6f ? dt2.normalized : Vector3.up) * flyHead;
                    }
                }
                bool held = LuluInput.LmbHeld && LuluInput.Live;
                if (!started) { waitStart += dt; if (held || waitStart > 8f) started = true; }
                memoryClock = t2;
                if (started && LuluInput.LmbUp && t2 > 6f) { why = "let go of LMB"; break; }
                bool mv = LuluInput.Live && LuluInput.Move.sqrMagnitude > 0.04f;
                if (!mv) moveFresh = true;
                leaving = mv && moveFresh && t2 > leaveAfter ? leaving + dt : 0f;
                if (leaving > leaveHold) { why = "swam off"; break; }
                Vector3 goal = words[word] + new Vector3(0, 0.04f, -0.06f);
                if (started)
                {
                    sinceTap += dt;
                    if (sinceTap > 1.9f + (word % 3 == 1 ? 0.6f : 0f)) { sinceTap = 0f; word = (word + 1) % words.Count; }
                    float dip = sinceTap < 0.18f ? Mathf.Sin(sinceTap / 0.18f * Mathf.PI) * 0.025f : 0f;
                    if (sinceTap < dt * 1.5f && sinceTap > 0f) LuluAudio.Play(Synth.Da, mem.position, 0.25f, Bus.Sfx);
                    goal.y -= dip;
                    if (held) pull = Vector2.ClampMagnitude(pull + LuluInput.RawMouseDelta * 0.0008f, 0.03f);
                    pull = Vector2.Lerp(pull, Vector2.zero, dt * 1.5f);
                    goal += new Vector3(pull.x, 0, pull.y);
                    if (!laughed && t2 > 20f) { laughed = true; LuluAudio.Play(Synth.Laugh, mem.position, 0.5f, Bus.Voice); }
                    if (!shot && sinceTap > 0.05f && sinceTap < 0.15f && t2 > 4f)
                    {
                        shot = true; BeatShotOnly("memory");
                        // (§11.28, test runs) what is in that picture: the dashed line, the wedges, her head, the grey sheets
                        DiagFrame("memory", new Vector2(0.80f, 0.25f), new Vector2(0.81f, 0.12f), new Vector2(0.30f, 0.92f), new Vector2(0.85f, 0.35f),
                            new Vector2(0.49f, 0.31f), new Vector2(0.50f, 0.85f), new Vector2(0.30f, 0.75f), new Vector2(0.90f, 0.90f), new Vector2(0.65f, 0.65f), new Vector2(0.20f, 0.97f));
                        if (RiverLife.Current != null && Camera.main != null) RiverLife.Current.LogStemsAlong(Camera.main, new Vector2(0.78f, 0.42f), new Vector2(0.83f, 0.05f), 0.03f, "memory dashed line");
                        Debug.Log($"[Lulu] diag memory: mem {mem.position} up {mem.up} boat {boat.transform.position} bottom {BoatBottom()} right {bt.right} fwd {bt.forward}");
                    }
                }
                handPos = Vector3.Lerp(handPos, goal, dt * 4f);
                hand.localPosition = handPos;
                Body.reachTarget = started ? hand.position + Vector3.down * 0.03f : mem.TransformPoint(words[0] + new Vector3(0, 0.08f, -0.1f));
                if (Autopilot.I != null && Mathf.Repeat(t2, 2f) < dt) Debug.Log($"[Lulu] memory: {t2:0.0} s, started {started}, held {held}, move {LuluInput.Move}, blocked {LuluInput.Blocked}, at {Lulu.transform.position}");
                // he hangs there, a breath of drift
                Lulu.Place(lp + Vector3.up * Mathf.Sin(t2 * 0.9f) * 0.02f, rot1);
                yield return null;
            }
            Debug.Log($"[Lulu] river fall: the memory ended after {t2:F1} s ({why}; {(started ? "she led" : "never started")})");
            memoryLive = false;
            PostFX.I.memory = 0f;
            RiverLight.MemoryK = 0f;
            FlySoft(0f);
            PostFX.I.focus = focus0;
            if (Swarm != null) Swarm.whiteBrightness = white0;
            foreach (var r in oarsOff) if (r != null) r.enabled = true;
            StartCoroutine(MemUnderOut());
            Music.Set("theme", 0.3f, 4f);
            Cam.ClearOverride(1.5f);
            Body.pose = HandPose.Down;
            Destroy(mem.gameObject);
            OrangesRoundHim();
            placed(lp);
        }
    }
}
