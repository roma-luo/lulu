using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 尾声 · 轮回 (about 3 min, no input). Everything gathers into a tiny orange meteor that leaves from the
    /// antenna; one continuous shot follows it over the hall, the night river and the library dome, down to the
    /// wasteland where chapter 1 began. Back at the summit: dew, rain and moss over years, a small flower in his
    /// closed hands. Black; the song's last bar hummed; two small hands tapping, stopping on a late note.
    /// Dawn on the wasteland: an orange firefly rises from the grass. LULU, credits, the wind; any key → title.
    /// </summary>
    public class EpilogueScript : MonoBehaviour
    {
        public Transform antennaTip;
        public RobotRings robots;
        public Vector3 landing = new Vector3(1.5f, 0.6f, 6f);   // where chapter 1's opening walked
        public string credits = "LULU\n\nEva — art, worlds, characters\nRoma — engine, sound, systems\n\nADV 9672 · Proseminar in Mediums\n2026";

        Game G => Game.I;
        bool running;

        public void Begin()
        {
            if (running) return;
            running = true;
            if (antennaTip == null) { var t = GameObject.Find("AntennaTip"); if (t != null) antennaTip = t.transform; }
            G.SetChapter(Chapter.Epilogue);
            StartCoroutine(Run());
        }

        IEnumerator Run()
        {
            // chapter 1 is the alpine meadow now (2026-11-21): the meteor comes down onto the flower road a few metres
            // past the start (route s = 18), where the opening walked; the leg before it over the meadow's middle
            var route = AlpineRoute.Main;
            Vector3 overMeadow = new Vector3(0, 25f, 200f);
            if (route != null)
            {
                landing = route.At(18f, 1.5f) + Vector3.up * 0.6f;
                overMeadow = route.At(175f, -10f) + Vector3.up * 25f;
            }
            var sw = G.swarm;
            var lulu = G.lulu;
            var body = lulu.body;
            Vector3 tip = antennaTip != null ? antennaTip.position : World.AntennaTip;
            LuluInput.Blocked = true;
            G.cam.orbitEnabled = false;

            // everything gathers at the top of the antenna (L10)
            sw.cloudFollow = 1.4f;
            sw.cloudTarget = (i, t) => tip + Random.insideUnitSphere * 0.4f;
            foreach (var o in sw.oranges) { o.mode = OrangeMode.FlyTo; o.speed = 12f; o.target = tip; }
            foreach (var c in sw.columns) if (!c.absorbed && !c.river) sw.Absorb(c, tip);
            var hold = G.cam.FinalPose;
            G.cam.SetOverride(() => CamPose.LookAt(Vector3.Lerp(hold.pos, lulu.transform.position + Vector3.up * 1.4f - lulu.transform.forward * 3.2f, 0.7f), Vector3.Lerp(lulu.transform.position + Vector3.up, tip, 0.6f), 55f), 2f);
            body.pose = HandPose.Closed;
            yield return new WaitForSeconds(2.5f);

            // he sits down, hands still closed as if holding something; his last light leaves (≈ the meteor)
            body.sitting = true; body.glow = 0f;
            sw.SetCloudCount(0);
            foreach (var c in sw.columns) { c.absorbed = true; c.pos.Clear(); c.vel.Clear(); }
            foreach (var o in sw.oranges) o.alive = false;
            var meteor = sw.AddOrange(tip, OrangeMode.FlyTo);
            meteor.size = 5f; meteor.speed = 60f; meteor.brightness = 1f;
            if (G.harmony != null) for (int i = 0; i < 24; i++) G.harmony.SetVoice(i, false);
            if (Persist.Dog != null) { Persist.Dog.mode = DogMode.Curl; Persist.Dog.transform.position = lulu.transform.position + lulu.transform.right * 0.6f; }

            // ---- the meteor looks back, ≈60 s, one shot (M01) ----
            G.music.SilenceAll(1f);
            G.music.bpm = 56f;
            G.music.Set("epilogue", 1f, 2f);
            var path = new List<Vector3>
            {
                // down round the tower, in between the columns on the far side, low across the hall under the dome
                // (the robots sway in the late breath), and out between the columns on the river side
                tip, tip + new Vector3(70f, -60f, 60f),
                World.OnRing(World.DomeRadius + 30f, 60f, 120f),
                World.OnRing(World.ColumnRing + 12f, 90f, 34f),
                World.HallCenter + Vector3.up * 24f,
                World.OnRing(World.ColumnRing + 20f, -90f, 26f),
                new Vector3(RiverCourse.CenterX(1450f), 40f, 1450f),    // the river at night, the flowers moving in the night wind
                new Vector3(6f, 35f, 900f),
                new Vector3(0, 45f, 430f),       // the library dome
                overMeadow,
                landing + Vector3.up * 0.5f      // the meadow, where the flower road still is (M04)
            };
            if (robots != null) robots.breathSway = 1f;
            // Night towards the hour before dawn, and quickly: by the time the meteor has come down round the tower
            // the sky is lightening, so the hall, the river and the library can be seen as it passes over them.
            // At the old rate the first half of the flight was deep night and nothing could be made out
            // (flow notes, epilogue).
            G.timeOfDay.easeSpeed = 0.012f;
            G.timeOfDay.goal = 1.0f;
            float T = 60f;
            G.cam.SetOverride(() =>
            {
                Vector3 m = meteor.pos;
                Vector3 v = meteor.vel.sqrMagnitude > 0.1f ? meteor.vel.normalized : Vector3.forward;
                return CamPose.LookAt(m - v * 9f + Vector3.up * 2.5f, m + v * 20f, 55f);
            }, 3f);
            for (float t = 0; t < T; t += Time.deltaTime)
            {
                float u = t / T;
                meteor.pos = CatmullRom(path, u);
                meteor.vel = (CatmullRom(path, Mathf.Min(1f, u + 0.01f)) - meteor.pos) / 0.01f / T;
                meteor.target = meteor.pos;
                yield return null;
            }
            meteor.alive = false;
            LuluAudio.Play(Synth.ClarinetTap(Theme.Note(0) + 12), landing, 0.5f, Bus.Sfx);

            // ---- years pass at the summit, ≈40 s (M02) ----
            G.music.Set("epilogue", 0.5f, 3f);
            Vector3 lp = lulu.transform.position;
            // no cut (N01): the same camera lifts off the grass and sweeps the whole way back up to the summit
            const float back = 7f;
            // from his right side and a little in front: the antenna stands two metres ahead of him, and from straight
            // in front the camera was pressed against it, a slab filling a third of the frame (flow sheet c6)
            G.cam.SetOverride(() => CamPose.LookAt(lp + lulu.transform.right * 2.4f + lulu.transform.forward * 1.2f + Vector3.up * 1.1f, lp + Vector3.up * 0.5f, 40f), back);
            G.timeOfDay.easeSpeed = 0.12f;
            G.timeOfDay.goal = 0.25f;                    // the night turns to morning on the way; then time runs
            yield return new WaitForSeconds(back);
            G.timeOfDay.easeSpeed = 1f;
            var rain = MakeRain(lp);
            var moss = new List<Transform>();
            var dew = new List<Transform>();
            var dewMat = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow, color = new Color(0.85f, 0.95f, 1f, 0f) };
            var mossMat = Mats.Lit(new Color(0.42f, 0.56f, 0.30f));       // a soft moss green, not the dark saturated one
            var rnd = new System.Random(4);
            for (float t = 0; t < 40f; t += Time.deltaTime)
            {
                float u = t / 40f;
                G.timeOfDay.SetGoal(Mathf.Repeat(0.25f + u * 6f, 0.9f), true);   // days and nights, quickly
                if (moss.Count < 70 && Random.value < Time.deltaTime * 4f)
                {
                    var m = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(m.GetComponent<Collider>());
                    m.GetComponent<Renderer>().sharedMaterial = mossMat;
                    Transform host = rnd.NextDouble() < 0.75 ? body.root : (Persist.Dog != null ? Persist.Dog.transform : body.root);
                    m.transform.SetParent(host, false);
                    // Moss lies on him in flat patches, on his shoulders, back, lap and shoes, and never on his face:
                    // as balls scattered up to his hair it hid his eyes and read as green bubbles (flow sheet c6).
                    Vector3 off = new Vector3((float)rnd.NextDouble() * 0.5f - 0.25f, (float)rnd.NextDouble() * 0.5f, (float)rnd.NextDouble() * 0.4f - 0.2f);
                    if (off.z > 0.05f && off.y > 0.3f) off.z = -off.z;                  // the upper front of him is his face: put it behind
                    // the dog is half his size and long, not tall: keep the patches on its back and flanks, not
                    // in a ring in the air around it (flow sheet c6, second pass)
                    if (host != body.root) off = new Vector3(off.x * 0.4f, 0.2f + off.y * 0.44f, off.z * 1.1f);
                    m.transform.localPosition = off;
                    Vector3 outward = new Vector3(off.x, 0.25f, off.z);
                    m.transform.localRotation = Quaternion.LookRotation(outward.sqrMagnitude > 0.001f ? outward.normalized : Vector3.up) * Quaternion.Euler(0f, 0f, (float)rnd.NextDouble() * 360f);
                    m.transform.localScale = Vector3.zero;
                    moss.Add(m.transform);
                }
                // a patch: wide, a little uneven, a finger thick (its local z points out of him)
                foreach (var m in moss) m.localScale = Vector3.MoveTowards(m.localScale, new Vector3(0.13f, 0.10f, 0.035f), Time.deltaTime * 0.03f);
                // before the rain and the moss: the morning's dew, small bright beads on him and on the dog (M02)
                if (t < 12f && dew.Count < 22 && Random.value < Time.deltaTime * 3f)
                {
                    var bead = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                    Destroy(bead.GetComponent<Collider>());
                    bead.GetComponent<Renderer>().sharedMaterial = dewMat;
                    Transform host = rnd.NextDouble() < 0.7 ? body.root : (Persist.Dog != null ? Persist.Dog.transform : body.root);
                    bead.transform.SetParent(host, false);
                    bead.transform.localPosition = new Vector3((float)rnd.NextDouble() * 0.44f - 0.22f, 0.15f + (float)rnd.NextDouble() * 0.75f, (float)rnd.NextDouble() * 0.36f - 0.18f);
                    bead.transform.localScale = Vector3.one * 0.035f;
                    dew.Add(bead.transform);
                }
                Mats.SetColor(dewMat, new Color(0.85f, 0.95f, 1f, Mathf.Clamp01(t / 3f) * Mathf.Clamp01((22f - t) / 6f)));   // they dry off as the moss comes
                yield return null;
            }
            // a very small flower in his closed hands; the camera stays on it ≈5 s
            var flower = MakeFlower(body.PalmPoint);
            G.cam.SetOverride(() => CamPose.LookAt(body.PalmPoint + lulu.transform.forward * 0.6f + Vector3.up * 0.25f, flower.position + Vector3.up * 0.05f, 35f), 2f);
            yield return Tween(4f, u => flower.localScale = Vector3.one * u);
            yield return new WaitForSeconds(3f);
            Destroy(rain);

            // ---- black; only a hummed last bar and real fingertips on wood (M03) ----
            PostFX.I.FadeToBlack(1.5f);
            G.music.SilenceAll(1.5f);
            yield return new WaitForSeconds(2f);
            var hands = MakeSmallHands(out var handL, out var handR, out var spot);
            G.cam.SetOverride(() => CamPose.LookAt(hands.position + new Vector3(0, 0.25f, -0.45f), hands.position, 38f), 0f);
            var farWind = LuluAudio.Loop(Synth.WindLoop(false), null, 0.35f, Bus.World, false);    // in the wind, far off (F01)
            LuluAudio.Play(Synth.HumLastBar, null, 0.9f, Bus.Voice);
            PostFX.I.FadeFromBlack(2f);
            float[] taps = { 0.6f, 1.5f, 2.4f, 3.65f };            // the last one late, and it stays there
            float t0 = Time.time;
            int k = 0;
            while (Time.time - t0 < 6.5f)
            {
                float t = Time.time - t0;
                if (k < taps.Length && t >= taps[k]) { StartCoroutine(Tap(k % 2 == 0 ? handL : handR)); k++; }
                yield return null;
            }
            PostFX.I.FadeToBlack(1.5f);
            yield return new WaitForSeconds(2f);
            Destroy(hands.gameObject);
            if (farWind != null) Destroy(farWind.gameObject);

            // ---- the last shot: dawn on the wasteland (M04) ----
            G.timeOfDay.easeSpeed = 0.02f;
            G.timeOfDay.SetGoal(1.1f, true);
            var wind = LuluAudio.Loop(Synth.WindLoop(true), null, 0.4f, Bus.World, false);
            Vector3 g0 = Ground(landing);
            var fly = sw.AddOrange(g0 + Vector3.up * 0.1f, OrangeMode.FlyTo);
            fly.speed = 0.35f; fly.target = g0 + Vector3.up * 2.2f;
            var grass = MakeGrass(g0);
            Vector3 camPos = g0 + new Vector3(-1.2f, 0.35f, -2.2f);
            float pan = 0f;
            Vector3 towerTop = World.TowerTop;
            // the flower in his hands is two kilometres away and the size of a thumbnail: the lens goes long as it
            // pans, and a point of warm light stands in for it, moving in the same wind as the grass here (M04)
            Vector3 flowerAt = flower != null ? flower.position + Vector3.up * 0.1f : towerTop;
            var glint = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(glint.GetComponent<Collider>());
            glint.GetComponent<Renderer>().sharedMaterial = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow, color = new Color(1f, 0.8f, 0.55f, 0f) };
            glint.transform.localScale = Vector3.one * 1.6f;
            float sway = 0f;
            G.cam.SetOverride(() =>
            {
                float e = pan * pan * (3f - 2f * pan);
                glint.transform.position = flowerAt + Wind.Direction * Mathf.Sin(Time.time * 1.3f) * 0.6f * sway;
                Mats.SetColor(glint.GetComponent<Renderer>().sharedMaterial, new Color(1f, 0.8f, 0.55f, Mathf.Clamp01(e * 2f - 1f)));
                return CamPose.LookAt(camPos, Vector3.Lerp(fly.pos, flowerAt, e), Mathf.Lerp(50f, 4f, e));
            }, 0f);
            PostFX.I.FadeFromBlack(3f);
            Wind.Strength = 0.8f;
            yield return new WaitForSeconds(7f);
            yield return Tween(9f, u => pan = u);                      // slowly to the far tower top…
            yield return Tween(2.5f, u => sway = Mathf.Sin(u * Mathf.PI)); // …where the flower moves in the same wind

            // title and credits (M05), then only the wind (M06)
            GameUI.I.ShowTitle("LULU", 2f, 5f, 2f);
            yield return new WaitForSeconds(9.5f);
            GameUI.I.ShowCredits(credits, 2f, 12f, 2f);
            yield return new WaitForSeconds(17f);
            LuluInput.Blocked = false;
            while (!LuluInput.AnyKeyDown) yield return null;
            // any key: the title screen, which is this same wasteland. The same camera drifts to where the title
            // looks from, so when the world is put back to its beginning the picture does not jump (M06).
            LuluInput.Blocked = true;
            var ch1 = FindAnyObjectByType<Chapter1Wasteland>();
            Vector3 titleFrom = ch1 != null ? ch1.start : Vector3.zero;
            G.cam.SetOverride(() => GameFlow.TitlePose(titleFrom), 4f);
            G.timeOfDay.easeSpeed = 0.05f; G.timeOfDay.goal = 1.1f;
            yield return new WaitForSeconds(4.2f);
            if (wind != null) Destroy(wind.gameObject);
            Game.SetPaused(false);
            LuluAudio.AbsoluteSilence(false);
            ChapterTimer.Mark(Chapter.Title);            // so the epilogue's own minutes are on record
            UnityEngine.SceneManagement.SceneManager.LoadScene(0);
        }

        IEnumerator Tap(Transform h)
        {
            Vector3 p = h.localPosition;
            for (float t = 0; t < 0.16f; t += Time.deltaTime) { h.localPosition = p + Vector3.up * Mathf.Sin(t / 0.16f * Mathf.PI) * 0.03f; yield return null; }
            h.localPosition = p;
            LuluAudio.Play(Synth.Da, null, 0.6f, Bus.Sfx);
        }

        static IEnumerator Tween(float s, System.Action<float> f) { for (float t = 0; t < s; t += Time.deltaTime) { f(t / s); yield return null; } f(1f); }

        static Vector3 CatmullRom(List<Vector3> p, float u)
        {
            int n = p.Count - 1;
            float f = Mathf.Clamp01(u) * n;
            int i = Mathf.Min(n - 1, Mathf.FloorToInt(f));
            float t = f - i;
            Vector3 p0 = p[Mathf.Max(0, i - 1)], p1 = p[i], p2 = p[i + 1], p3 = p[Mathf.Min(n, i + 2)];
            return 0.5f * (2f * p1 + (-p0 + p2) * t + (2f * p0 - 5f * p1 + 4f * p2 - p3) * t * t + (-p0 + 3f * p1 - 3f * p2 + p3) * t * t * t);
        }

        static Vector3 Ground(Vector3 p)
        {
            if (Physics.Raycast(p + Vector3.up * 30f, Vector3.down, out var hit, 80f, ~0, QueryTriggerInteraction.Ignore)) return hit.point;
            return p;
        }

        GameObject MakeRain(Vector3 at)
        {
            var go = new GameObject("Rain");
            go.transform.position = at + Vector3.up * 8f;
            var ps = go.AddComponent<ParticleSystem>();
            var main = ps.main; main.startLifetime = 1.2f; main.startSpeed = 9f; main.startSize = 0.02f; main.maxParticles = 2000;
            main.startColor = new Color(0.7f, 0.8f, 1f, 0.5f);
            var em = ps.emission; em.rateOverTime = 600f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(14, 0.1f, 14);
            go.transform.rotation = Quaternion.Euler(90, 0, 0);
            var r = go.GetComponent<ParticleSystemRenderer>(); r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 4f;
            r.sharedMaterial = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow };
            return go;
        }

        Transform MakeFlower(Vector3 at)
        {
            var root = new GameObject("Flower").transform;
            root.position = at; root.localScale = Vector3.zero;
            var stem = GameObject.CreatePrimitive(PrimitiveType.Cylinder); Destroy(stem.GetComponent<Collider>());
            stem.transform.SetParent(root, false); stem.transform.localPosition = new Vector3(0, 0.05f, 0); stem.transform.localScale = new Vector3(0.008f, 0.05f, 0.008f);
            stem.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.3f, 0.6f, 0.3f));
            for (int i = 0; i < 5; i++)
            {
                var p = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(p.GetComponent<Collider>());
                p.transform.SetParent(root, false);
                float a = i * 72f * Mathf.Deg2Rad;
                p.transform.localPosition = new Vector3(Mathf.Cos(a) * 0.015f, 0.105f, Mathf.Sin(a) * 0.015f);
                p.transform.localScale = new Vector3(0.022f, 0.006f, 0.014f);
                p.transform.localRotation = Quaternion.Euler(0, -i * 72f, 0);
                p.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(1f, 0.85f, 0.6f));
            }
            return root;
        }

        Transform MakeSmallHands(out Transform l, out Transform r, out Light spot)
        {
            // an isolated little stage far below the world: a wooden table, two small hands, a dim light
            var root = new GameObject("SmallHands").transform;
            root.position = new Vector3(0, -500f, 0);
            var table = GameObject.CreatePrimitive(PrimitiveType.Cube); Destroy(table.GetComponent<Collider>());
            table.transform.SetParent(root, false); table.transform.localScale = new Vector3(1.2f, 0.04f, 0.8f); table.transform.localPosition = new Vector3(0, -0.04f, 0);
            table.GetComponent<Renderer>().sharedMaterial = Mats.Lit(new Color(0.4f, 0.27f, 0.17f));
            var skin = Mats.Lit(new Color(0.85f, 0.65f, 0.5f));
            l = Hand(root, new Vector3(-0.09f, 0.02f, 0), skin);
            r = Hand(root, new Vector3(0.09f, 0.02f, 0), skin);
            var lg = new GameObject("Spot"); lg.transform.SetParent(root, false); lg.transform.localPosition = new Vector3(0.2f, 0.9f, -0.3f);
            lg.transform.LookAt(root.position);
            spot = lg.AddComponent<Light>(); spot.type = LightType.Spot; spot.intensity = 1.2f; spot.range = 3f; spot.spotAngle = 40f; spot.color = new Color(1f, 0.8f, 0.6f);
            return root;
        }

        Transform Hand(Transform parent, Vector3 pos, Material m)
        {
            var h = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(h.GetComponent<Collider>());
            h.transform.SetParent(parent, false); h.transform.localPosition = pos; h.transform.localScale = new Vector3(0.07f, 0.03f, 0.08f);
            h.GetComponent<Renderer>().sharedMaterial = m;
            for (int f = 0; f < 4; f++)
            {
                var c = GameObject.CreatePrimitive(PrimitiveType.Capsule); Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(h.transform, false); c.transform.localPosition = new Vector3(-0.3f + f * 0.2f, -0.1f, 0.7f);
                c.transform.localRotation = Quaternion.Euler(90, 0, 0); c.transform.localScale = new Vector3(0.18f, 0.45f, 0.4f);
                c.GetComponent<Renderer>().sharedMaterial = m;
            }
            return h.transform;
        }

        Transform MakeGrass(Vector3 at)
        {
            var root = new GameObject("DawnGrass").transform;
            root.position = at;
            // the same bent, pointed blades as the green trail (they were square green posts: flow sheet c6, run m3s),
            // in the trail's young yellow-green
            var mats = new[] { Mats.Lit(new Color(0.50f, 0.62f, 0.30f)), Mats.Lit(new Color(0.62f, 0.74f, 0.36f)), Mats.Lit(new Color(0.74f, 0.82f, 0.44f)) };
            var blade = GreenTrail.BladeMesh();
            for (int i = 0; i < 60; i++)
            {
                var b = new GameObject("blade");
                b.AddComponent<MeshFilter>().sharedMesh = blade;
                var br = b.AddComponent<MeshRenderer>();
                br.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                b.transform.SetParent(root, false);
                float h = Random.Range(0.15f, 0.4f);
                b.transform.localPosition = new Vector3(Random.Range(-1.2f, 1.2f), 0f, Random.Range(-1.2f, 1.2f));
                b.transform.localRotation = Quaternion.Euler(Random.Range(-10f, 10f), Random.Range(0f, 360f), 0f);
                b.transform.localScale = new Vector3(Random.Range(0.035f, 0.06f), h, h);
                br.sharedMaterial = mats[i % mats.Length];
                b.AddComponent<GrassSway>();
            }
            return root;
        }
    }

    /// <summary>Little grass blades bending in the dawn wind.</summary>
    public class GrassSway : MonoBehaviour
    {
        Quaternion baseRot; float seed;
        void Start() { baseRot = transform.localRotation; seed = Random.value * 10f; }
        void Update() { transform.localRotation = baseRot * Quaternion.Euler(Mathf.Sin(Time.time * 1.3f + seed) * 10f + 12f, 0, 0); }
    }
}
