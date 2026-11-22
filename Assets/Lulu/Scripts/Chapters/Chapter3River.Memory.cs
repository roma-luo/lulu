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
        Light heartLight, boatLight;
        bool firefliesGathered;
        float gatherAt = -1f;

        static Color FC(string n) { var v = RiverLight.Static(n); return new Color(v[0], v.Length > 1 ? v[1] : v[0], v.Length > 2 ? v[2] : v[0]); }

        /// <summary>The swarm's orange ones go dark for the fall (they come out of the flower later).</summary>
        void HideOranges()
        {
            fallOranges.Clear();
            foreach (var o in Swarm.oranges) if (o.alive) { o.brightness = 0f; fallOranges.Add(o); }
        }

        Light MakeLight(string name, Vector3 at, Color c, float range)
        {
            var go = new GameObject(name);
            go.transform.position = at;
            var l = go.AddComponent<Light>();
            l.type = LightType.Point; l.color = c; l.range = range; l.intensity = 0f; l.shadows = LightShadows.None;
            return l;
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
        IEnumerator FireflyBirth(Vector3 at)
        {
            int n = Mathf.Clamp(Mathf.RoundToInt(FS("fire.count")), 1, 30);
            while (fallOranges.Count < n) { var o = Swarm.AddOrange(at, OrangeMode.FlyTo); o.brightness = 0f; fallOranges.Add(o); }
            // the heart lights up
            heartLight = MakeLight("FallHeartLight", at + Vector3.up * 0.1f, FC("fire.colour"), FS("fire.heart_range"));
            float heartK = FS("fire.heart_k"), heartT = Mathf.Max(FS("fire.heart_time"), 0.1f);
            for (float t = 0f; t < heartT; t += Time.deltaTime) { heartLight.intensity = heartK * Mathf.SmoothStep(0f, 1f, t / heartT); yield return null; }
            // out from between the petals, one after another
            var rnd = new System.Random(19);
            float R(float a, float b) => a + (float)rnd.NextDouble() * (b - a);
            for (int i = 0; i < fallOranges.Count; i++)
            {
                var o = fallOranges[i];
                o.color = FC("fire.colour");
                o.pos = at + new Vector3(R(-0.06f, 0.06f), R(0f, 0.06f), R(-0.06f, 0.06f));
                float a = i / (float)fallOranges.Count * Mathf.PI * 2f + R(-0.3f, 0.3f);
                o.mode = OrangeMode.FlyTo; o.speed = FS("fire.emerge_speed");
                o.target = at + new Vector3(Mathf.Cos(a), R(0.1f, 0.5f), Mathf.Sin(a)) * R(0.35f, 0.6f);
                o.brightness = 0f;
            }
            float emerge = Mathf.Max(FS("fire.emerge_time"), 0.1f);
            for (float t = 0f; t < emerge; t += Time.deltaTime)
            {
                if (heartLight != null) heartLight.transform.position = at + Vector3.up * 0.1f;
                for (int i = 0; i < fallOranges.Count; i++)
                    fallOranges[i].brightness = Mathf.SmoothStep(0f, FS("fire.brightness"), (t - i * emerge * 0.5f / fallOranges.Count) / (emerge * 0.5f));
                yield return null;
            }
            foreach (var o in fallOranges) o.brightness = FS("fire.brightness");
            // once round him, all the same way
            float orbitT = Mathf.Max(FS("fire.orbit_time"), 0.1f);
            foreach (var o in fallOranges)
            {
                o.mode = OrangeMode.Orbit; o.speed = 3f;
                o.orbitRadius = R(0.7f, 1.3f); o.orbitHeight = R(0.3f, 1.4f);
                o.orbitSpeed = 360f / orbitT * R(0.85f, 1.15f);
            }
            for (float t = 0f; t < orbitT; t += Time.deltaTime)
            {
                if (heartLight != null) heartLight.intensity = heartK * (1f - Mathf.SmoothStep(0f, 1f, t / orbitT));
                yield return null;
            }
            if (heartLight != null) Destroy(heartLight.gameObject);
            // up under the boat: it lights warm (the planks show in the light)
            Vector3 bottom = BoatBottom();
            float gr = FS("fire.gather_r");
            foreach (var o in fallOranges)
            {
                float a = R(0f, Mathf.PI * 2f), d = Mathf.Sqrt(R(0f, 1f)) * gr;
                o.mode = OrangeMode.Guide; o.speed = FS("fire.gather_speed");
                o.target = bottom + new Vector3(Mathf.Cos(a) * d, -R(0.12f, 0.4f), Mathf.Sin(a) * d * 1.6f);
            }
            gatherAt = Time.time;
            boatLight = MakeLight("FallBoatLight", bottom + Vector3.down * FS("fire.light_down"), FC("fire.colour"), FS("fire.light_range"));
            float gT = Mathf.Max(FS("fire.gather_time"), 0.1f);
            bool shot = false;
            for (float t = 0f; t < gT; t += Time.deltaTime)
            {
                boatLight.intensity = FS("fire.light_k") * Mathf.SmoothStep(0f, 1f, t / gT);
                if (!shot && t > gT * 0.75f) { shot = true; BeatShotOnly("fireflies"); }
                yield return null;
            }
            boatLight.intensity = FS("fire.light_k");
            firefliesGathered = true;
        }

        /// <summary>I05: round him, not in the queue, into the boat with him.</summary>
        void OrangesRoundHim()
        {
            foreach (var o in fallOranges)
            {
                if (!o.alive) continue;
                o.mode = OrangeMode.Orbit; o.speed = 3f; o.brightness = Mathf.Max(o.brightness, 1f);
                o.orbitRadius = Random.Range(0.6f, 1.4f); o.orbitHeight = Random.Range(0.5f, 1.5f);
                o.orbitSpeed = Random.Range(25f, 70f) * (Random.value < 0.5f ? -1 : 1);
            }
        }

        void FallLightsOff()
        {
            if (heartLight != null) Destroy(heartLight.gameObject);
            if (boatLight != null) Destroy(boatLight.gameObject);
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
            var warm = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture, color = new Color(wc.r, wc.g, wc.b, FS("memory.hand_alpha")) };
            var wash = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture, color = new Color(gc.r, gc.g, gc.b, FS("memory.wash_alpha")) };
            MemPart(PrimitiveType.Cube, mem, Vector3.zero, new Vector3(0.62f, 0.005f, 0.42f), wash);
            var words = new List<Vector3>();
            for (int row = 0; row < 3; row++) for (int c = 0; c < 4; c++) words.Add(new Vector3(-0.18f + c * 0.12f, 0.02f, 0.1f - row * 0.09f));
            var hand = MemPart(PrimitiveType.Sphere, mem, words[0] + new Vector3(0, 0.04f, -0.06f), new Vector3(0.07f, 0.04f, 0.08f), warm);
            for (int f = 0; f < 4; f++) MemPart(PrimitiveType.Capsule, hand, new Vector3(-0.3f + f * 0.2f, 0, 0.7f), new Vector3(0.18f, 0.5f, 0.18f), warm).localRotation = Quaternion.Euler(90, 0, 0);

            // he drifts to under it, his hand up to the planks
            Vector3 from = lp, to = mem.position + Vector3.down * FS("memory.reach") - bt.right * 0.12f;
            Quaternion rot0 = Lulu.transform.rotation, rot1 = Quaternion.LookRotation(bt.forward);
            for (float t = 0f; t < 1.2f; t += Time.deltaTime) { float u = Mathf.SmoothStep(0f, 1f, t / 1.2f); placed(Vector3.Lerp(from, to, u)); Lulu.Place(Vector3.Lerp(from, to, u), Quaternion.Slerp(rot0, rot1, u)); yield return null; }
            lp = to;

            PostFX.I.memory = 1f;
            Music.Set("theme", 1f, 1.5f);                         // her motif (the cue point; the music is Roma's)
            // the camera comes in close: the planks in the orange light and his raised hand, from his side and below
            Vector3 camOff = bt.right * FS("memory.cam_side") + Vector3.down * FS("memory.cam_down") - bt.forward * 0.15f;
            Cam.SetOverride(() => CamPose.LookAt(mem.position + camOff, mem.position + Vector3.down * 0.12f, FS("memory.cam_fov")), 1.8f);
            Body.pose = HandPose.Reach;

            float t2 = 0f, sinceTap = 0f, waitStart = 0f, secs = FS("memory.seconds");
            int word = 0; bool started = false, laughed = false, shot = false;
            Vector2 pull = Vector2.zero;
            Vector3 handPos = hand.localPosition;
            while (t2 < secs)
            {
                float dt = Time.deltaTime; t2 += dt;
                bool held = LuluInput.LmbHeld && LuluInput.Live;
                if (!started) { waitStart += dt; if (held || waitStart > 8f) started = true; }
                if (started && LuluInput.LmbUp && t2 > 6f) break;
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
                    if (!shot && sinceTap > 0.05f && sinceTap < 0.15f && t2 > 4f) { shot = true; BeatShotOnly("memory"); }
                }
                handPos = Vector3.Lerp(handPos, goal, dt * 4f);
                hand.localPosition = handPos;
                Body.reachTarget = started ? hand.position + Vector3.down * 0.03f : mem.TransformPoint(words[0] + new Vector3(0, 0.08f, -0.1f));
                // he hangs there, a breath of drift
                Lulu.Place(lp + Vector3.up * Mathf.Sin(t2 * 0.9f) * 0.02f, rot1);
                yield return null;
            }
            Debug.Log($"[Lulu] river fall: the memory ended after {t2:F1} s ({(started ? "she led" : "never started")})");
            PostFX.I.memory = 0f;
            Music.Set("theme", 0.3f, 4f);
            Cam.ClearOverride(1.5f);
            Body.pose = HandPose.Down;
            Destroy(mem.gameObject);
            OrangesRoundHim();
            placed(lp);
        }
    }
}
