using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 二 · 图书馆 · 上午 (about 7 min). Three corridors, three sounds (pages and footsteps in any order, the
    /// conversation last); the orange and the conversation firefly talk; she guides his finger across a page
    /// (the first memory); the dog wakes and leads to the back door.
    /// </summary>
    public class Chapter2Library : ChapterScript
    {
        public override Chapter Id => Chapter.Library;

        public SoundSource pages, steps, talk, vine, dome, bell;
        public PathMover robot;
        public Renderer oldRobotA, oldRobotB;
        public MechDog dog;
        public List<Transform> dogRoute = new List<Transform>();
        public Zone backDoor;
        public GameObject backDoorGate;
        public Vector3 entrance = new Vector3(0, 8, 404);

        readonly List<Transform> flyingPages = new List<Transform>();
        readonly List<(Vector3 from, Quaternion fromR, Vector3 to, Quaternion toR)> pagePaths = new List<(Vector3, Quaternion, Vector3, Quaternion)>();

        public override Vector3 JumpInPosition => entrance;

        public override void PrepareJumpIn()
        {
            if (Swarm.columns.Count == 0) Story.StartingQueue(Swarm);
            Swarm.AddColumn("Underground Hum", SoundKind.Hum, FireflySwarm.White, 1);
            Swarm.AddColumn("Tumbleweed", SoundKind.Tumbleweed, FireflySwarm.White, 1);
            if (Swarm.First == null) Swarm.AddOrange(entrance + Vector3.up, OrangeMode.Trail, true);
            G.timeOfDay.SetGoal(0.22f, true);
        }

        protected override IEnumerator Run()
        {
            G.timeOfDay.goal = 0.3f;
            Music.Set("ch2_harp", 0.6f, 4f);
            Music.Set("ch2_flute", 0.4f, 6f);
            // in here the orange does not guide; it just flies beside him (I02)
            var first = Swarm.First;
            if (first != null) { first.mode = OrangeMode.Orbit; first.orbitRadius = 0.9f; first.orbitHeight = 1.1f; }
            talk.available = false;
            talk.SetRawVolume(0f);
            SetOldRobots(false);
            if (dog != null) { dog.mode = DogMode.Asleep; dog.eyes = 0f; dog.dust = 1f; }
            if (robot != null) { robot.speed = Tuning.I.librarianSpeed; robot.pauseAtPoints = Tuning.I.librarianPause; }

            // pages and footsteps, either order
            bool pagesDone = false, stepsDone = false;
            while (!(pagesDone && stepsDone))
            {
                if (!pagesDone && pages.collected) { pagesDone = true; Music.Set("ch2_pages", 1f, 1f); }
                if (!stepsDone && steps.collected) { stepsDone = true; Music.Set("ch2_steps", 1f, 1f); }
                yield return null;
            }

            // the two old robots switch on, deep behind the shelves ahead
            SetOldRobots(true);
            talk.available = true;
            talk.SetRawVolume(talk.rawVolume);
            if (first != null) { first.mode = OrangeMode.Guide; first.target = talk.transform.position + Vector3.right * 1.2f + Vector3.up * 0.4f; }
            G.streamer.Load(SpaceStreamer.River);

            yield return new WaitUntil(() => talk.collected);
            Music.Set("ch2_talk", 1f, 2f);                       // the library at its most complete
            if (first != null) { first.mode = OrangeMode.Orbit; }

            // he turns half round to go on; control is not taken
            yield return TurnAround();
            // three steps, or three seconds standing still
            Vector3 p0 = Lulu.transform.position; float still = 0f;
            while (Vector3.Distance(p0, Lulu.transform.position) < 1.5f && still < 3f) { still += Time.deltaTime; yield return null; }

            // the orange slips out and blinks long-short with the new conversation firefly
            var talkCol = Swarm.Find(SoundKind.Conversation);
            Vector3 pairPos = talkCol != null && talkCol.Count > 0 ? talkCol.pos[0] : Lulu.transform.position + Vector3.up * 1.5f;
            if (first != null) { first.mode = OrangeMode.Perch; first.talk = 99f; first.talkLong = true; }
            if (talkCol != null) talkCol.talk = 99f;             // the conversation firefly answers it, short to its long (2-14)
            Lulu.mode = MoveMode.Scripted; Lulu.WalkTo(Lulu.transform.position, 0f);
            Cam.SetOverride(() =>
            {
                Vector3 pp = talkCol != null && talkCol.Count > 0 ? talkCol.pos[0] : pairPos;
                if (first != null) first.target = pp + Vector3.right * 0.18f;
                Vector3 from = Lulu.transform.position - Lulu.transform.forward * 0.4f + Vector3.up * 1.2f + Lulu.transform.right * 0.5f;
                return CamPose.LookAt(Vector3.Lerp(Cam.BasePose.pos, from, 0.8f), pp, 48f);
            }, 3f);

            // he reaches (RMB), or reaches by himself after 5 s (I04)
            float wait = 0f;
            while (!LuluInput.RmbHeld && wait < Tuning.I.reachAfter) { wait += Time.deltaTime; yield return null; }
            Body.pose = HandPose.Reach;
            float reach = 0f;
            while (reach < 1.2f) { reach += Time.deltaTime; Body.reachTarget = first != null ? first.pos : pairPos; yield return null; }

            // this time it shines for a long time
            if (first != null) { first.talk = 0f; first.size = 4f; first.brightness = 1f; }
            if (talkCol != null) talkCol.talk = 0f;
            Music.Set("theme", 1f, 1.5f);                          // her motif, whole, for the first time
            Music.Set("ch2_pages", 0.4f, 2f); Music.Set("ch2_steps", 0.4f, 2f);
            yield return Wait(1.2f);
            if (first != null) first.size = 1f;

            yield return PagesFly();
            yield return Memory();
            yield return PagesFall();

            // the dog wakes
            Music.Set("theme", 0.3f, 4f);
            Music.Set("ch2_pages", 1f, 2f); Music.Set("ch2_steps", 1f, 2f);
            Cam.ClearOverride(1.5f);
            Lulu.mode = MoveMode.Walk;
            Body.pose = HandPose.Down;
            yield return WakeDog();
            if (backDoorGate != null) backDoorGate.SetActive(false);     // the way out only opens now

            yield return new WaitUntil(() => backDoor.Inside);
            Done = true;
            var next = FindAnyObjectByType<Chapter3River>();
            while (next == null) { G.streamer.Load(SpaceStreamer.River); yield return null; next = FindAnyObjectByType<Chapter3River>(); }
            next.Begin();
        }

        void SetOldRobots(bool on)
        {
            foreach (var r in new[] { oldRobotA, oldRobotB })
            {
                if (r == null) continue;
                var m = r.material;
                Mats.SetEmission(m, on ? new Color(0.5f, 0.5f, 0.45f) : Color.black);
            }
        }

        IEnumerator TurnAround()
        {
            Quaternion a = Lulu.transform.rotation, b = a * Quaternion.Euler(0, 180f, 0);
            yield return Tween(1.2f, u => { if (Lulu.mode == MoveMode.Walk && LuluInput.Move.sqrMagnitude < 0.01f) Lulu.transform.rotation = Quaternion.Slerp(a, b, u); });
        }

        IEnumerator PagesFly()
        {
            var l = Lulu.transform;
            var rnd = new System.Random(5);
            var mat = Mats.Lit(new Color(0.96f, 0.95f, 0.9f));
            for (int i = 0; i < 140; i++)
            {
                var q = GameObject.CreatePrimitive(PrimitiveType.Quad);
                Destroy(q.GetComponent<Collider>());
                q.transform.localScale = new Vector3(0.22f, 0.3f, 1f);
                q.GetComponent<Renderer>().sharedMaterial = mat;
                float ang = (float)rnd.NextDouble() * 360f;
                // out of the shelves on both sides of this corridor (their faces are 2 m from its middle line), from
                // floor to top, for some metres either way (2-17)
                float shelfX = talk != null ? talk.transform.position.x : l.position.x;
                Vector3 from = new Vector3(shelfX + (i % 2 == 0 ? -2f : 2f), l.position.y + 0.4f + (float)rnd.NextDouble() * 5.2f, l.position.z + ((float)rnd.NextDouble() * 2f - 1f) * 7f);
                Vector3 to = l.position + Quaternion.Euler(0, ang + 20f, 0) * Vector3.forward * (1.4f + (float)rnd.NextDouble() * 3.5f) + Vector3.up * (0.6f + (float)rnd.NextDouble() * 3f);
                Quaternion fr = Quaternion.Euler((float)rnd.NextDouble() * 360f, ang, 0), tr = Quaternion.LookRotation(to - (l.position + Vector3.up)) * Quaternion.Euler(0, 0, (float)rnd.NextDouble() * 40f - 20f);
                q.transform.SetPositionAndRotation(from, fr);
                flyingPages.Add(q.transform);
                pagePaths.Add((from, fr, to, tr));
            }
            LuluAudio.Play(Synth.Raw(SoundKind.Pages), null, 1f, Bus.World);
            // a dozen-odd orange fireflies come out from between the pages and circle him (I05)
            for (int i = 0; i < 13; i++)
            {
                var o = Swarm.AddOrange(pagePaths[i * 9].to, OrangeMode.Orbit);
                o.orbitRadius = Random.Range(0.7f, 1.6f);
            }
            yield return Tween(2.2f, u =>
            {
                float e = 1f - Mathf.Pow(1f - u, 3f);
                for (int i = 0; i < flyingPages.Count; i++)
                    flyingPages[i].SetPositionAndRotation(Vector3.Lerp(pagePaths[i].from, pagePaths[i].to, e), Quaternion.Slerp(pagePaths[i].fromR, pagePaths[i].toR, e));
            });
        }

        IEnumerator PagesFall()
        {
            // the pages turn half a turn more in the air, then settle back
            yield return Tween(2.5f, u =>
            {
                float e = u * u;
                for (int i = 0; i < flyingPages.Count; i++)
                    flyingPages[i].SetPositionAndRotation(Vector3.Lerp(pagePaths[i].to, pagePaths[i].from, e), pagePaths[i].toR * Quaternion.Euler(0, 180f * u, 0));
            });
            foreach (var p in flyingPages) Destroy(p.gameObject);
            flyingPages.Clear(); pagePaths.Clear();
        }

        /// <summary>
        /// The library memory (E02–E04), about 45 s: projected on the hanging pages, warm, soft, half a beat late.
        /// A small girl's hand (about 6) holds Lulu's finger on an open page: tap, a long pause, the next word, tap.
        /// The player holds LMB to let her lead; the mouse can only pull it slightly off.
        /// </summary>
        IEnumerator Memory()
        {
            var l = Lulu.transform;
            var mem = new GameObject("Memory_Library").transform;
            mem.position = l.position + l.forward * 0.45f + Vector3.up * 0.55f;
            mem.rotation = l.rotation;
            var warm = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture, color = new Color(1f, 0.55f, 0.2f, 0.5f) };
            var pageGlow = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture, color = new Color(1f, 0.6f, 0.25f, 0.12f) };   // a wash, not a white-out
            var page = Part(PrimitiveType.Cube, mem, new Vector3(0, 0, 0), new Vector3(0.5f, 0.005f, 0.34f), pageGlow);
            var words = new List<Vector3>();
            for (int row = 0; row < 3; row++) for (int c = 0; c < 4; c++) words.Add(new Vector3(-0.18f + c * 0.12f, 0.02f, 0.1f - row * 0.09f));
            var hand = Part(PrimitiveType.Sphere, mem, words[0] + new Vector3(0, 0.04f, -0.06f), new Vector3(0.07f, 0.04f, 0.08f), warm);
            for (int f = 0; f < 4; f++) Part(PrimitiveType.Capsule, hand, new Vector3(-0.3f + f * 0.2f, 0, 0.7f), new Vector3(0.18f, 0.5f, 0.18f), warm).localRotation = Quaternion.Euler(90, 0, 0);
            // the little mechanical dog lying at her feet, wagging with her taps
            var mdog = Part(PrimitiveType.Capsule, mem, new Vector3(0.32f, -0.45f, 0.1f), new Vector3(0.12f, 0.1f, 0.12f), warm);
            mdog.localRotation = Quaternion.Euler(90, 30, 0);
            var mtail = Part(PrimitiveType.Cylinder, mem, new Vector3(0.38f, -0.42f, 0.0f), new Vector3(0.015f, 0.05f, 0.015f), warm);

            PostFX.I.memory = 1f;
            // from his right side, a little above the page: his hand and hers in the middle of the frame, his head out of it
            // (always from the east side of the corridor, whichever way he has turned: the old robots stand on the west)
            Vector3 camSide = Vector3.right * 0.85f;
            Cam.SetOverride(() => CamPose.LookAt(mem.position + camSide - l.forward * 0.1f + Vector3.up * 0.42f, mem.position + Vector3.up * 0.03f, 40f), 1.5f);
            Body.pose = HandPose.Reach;

            float t = 0f, sinceTap = 0f, waitStart = 0f;
            int word = 0;
            bool started = false, laughed = false;
            Vector2 pull = Vector2.zero;
            Vector3 handPos = hand.localPosition;
            while (t < Tuning.I.libraryMemorySeconds)
            {
                float dt = Time.deltaTime;
                t += dt;
                bool held = LuluInput.LmbHeld && LuluInput.Live;
                if (!started) { waitStart += dt; if (held || waitStart > 8f) started = true; }
                if (started && LuluInput.LmbUp && t > 6f) break;     // letting go ends it
                Vector3 goal = words[word] + new Vector3(0, 0.04f, -0.06f);
                if (started)
                {
                    sinceTap += dt;
                    // tap … a long pause … move to the next word … tap (one long, one short, half a beat late)
                    if (sinceTap > 1.9f + (word % 3 == 1 ? 0.6f : 0f))
                    {
                        sinceTap = 0f; word = (word + 1) % words.Count;
                    }
                    float dip = sinceTap < 0.18f ? Mathf.Sin(sinceTap / 0.18f * Mathf.PI) * 0.025f : 0f;
                    if (sinceTap < dt * 1.5f && sinceTap > 0f) LuluAudio.Play(Synth.Da, mem.position, 0.25f, Bus.Sfx);
                    goal.y -= dip;
                    if (held) pull = Vector2.ClampMagnitude(pull + LuluInput.RawMouseDelta * 0.0008f, 0.03f);
                    pull = Vector2.Lerp(pull, Vector2.zero, dt * 1.5f);
                    goal += new Vector3(pull.x, 0, pull.y);
                    if (!laughed && t > 20f) { laughed = true; LuluAudio.Play(Synth.Laugh, mem.position, 0.5f, Bus.Voice); }
                }
                handPos = Vector3.Lerp(handPos, goal, dt * 4f);
                hand.localPosition = handPos;
                // his finger follows her hand; before she starts, it lifts a little, waiting
                Body.reachTarget = started ? hand.position + l.forward * 0.03f : mem.TransformPoint(words[0] + new Vector3(0, 0.08f, -0.1f));
                mtail.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(t * (sinceTap < 0.4f ? 14f : 4f)) * 30f);
                yield return null;
            }
            // the memory dog's light steps down from the page
            memoryDogPos = mdog.position;
            var held_ = Cam.FinalPose;
            Cam.SetOverride(() => held_, 0f);
            PostFX.I.memory = 0f;
            Destroy(mem.gameObject);
        }

        Vector3 memoryDogPos;
        readonly HashSet<SoundSource> pointedAt = new HashSet<SoundSource>();

        Transform Part(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material m)
        {
            var go = GameObject.CreatePrimitive(type);
            Destroy(go.GetComponent<Collider>());
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos; go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = m;
            return go.transform;
        }

        IEnumerator WakeDog()
        {
            if (dog == null) yield break;
            // a mote of light travels from where the memory dog lay to the dusty dog under the table
            var mote = Swarm.AddOrange(memoryDogPos, OrangeMode.FlyTo);
            mote.target = dog.transform.position + Vector3.up * 0.3f; mote.speed = 3f;
            yield return WaitUntilOr(() => mote.Arrived, 6f);
            mote.alive = false;
            LuluAudio.Play(Synth.DogWake, dog.transform.position, 0.6f, Bus.World);
            yield return Tween(1.5f, u => { dog.eyes = u; });
            dog.SpinEars(1.2f);
            yield return Wait(1.2f);
            dog.dust = 0f;
            dog.mode = DogMode.Waking;
            Body.EmitDust(0);
            yield return Wait(0.5f);
            dog.Bark();
            Persist.Keep(dog.gameObject);
            Persist.Dog = dog;
            dog.route.Clear();
            foreach (var t in dogRoute) dog.route.Add(t.position);
            dog.routeIndex = 0;
            dog.mode = DogMode.Guide;                           // from here the dog leads (C09)
        }

        void Update()
        {
            if (!Running || Done) return;
            // while guiding, the dog's ears find the optional sounds
            if (dog != null && dog.mode == DogMode.Guide)
            {
                var s = NearestUncollected(dog.transform.position, 8f);
                dog.listening = s != null && s.optional;
                if (s != null) dog.listenTarget = s.transform.position;
                // finding sounds is its job: the first time it passes one it stops and points (A08, 2-22)
                if (s != null && s.optional && pointedAt.Add(s)) dog.Point(s.transform.position, 2.5f);
            }
            // the return slot's little bell only rings when he brushes against it (2-23)
            if (bell != null && !bell.collected)
                bell.SetRawVolume(bell.FlatDistance(Lulu.transform.position) < 1.6f || Cal.Active == bell ? bell.rawVolume : 0f);
        }
    }
}
