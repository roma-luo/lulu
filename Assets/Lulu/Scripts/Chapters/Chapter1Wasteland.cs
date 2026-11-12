using System.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 一 · 荒原 · 黎明 (about 6 min). Opening shot through the queue; the first calibration (the only prompt
    /// in the game); the orange firefly that cannot be calibrated; the first wind and the tumbleweed;
    /// the orange guide; the green walk; the crest and the title; the library door.
    /// </summary>
    public class Chapter1Wasteland : ChapterScript
    {
        public override Chapter Id => Chapter.Wasteland;

        public Vector3 start = Vector3.zero;
        public SoundSource hum, orangeSource, tumbleweed, seedPod, crackStone;
        public PathMover tumbleMover;
        public Transform orangeSpot, grassShot;
        public Zone gully, crest, door;
        public GreenTrail trail;
        public ParticleSystem windDust;

        AudioSource windStill, windDir;
        int pianoIndex;
        bool guiding;
        Vector3 guidePoint;
        OrangeFly stray;

        public override Vector3 JumpInPosition => start;

        public override void PrepareJumpIn() { }

        /// <summary>The queue as it is at the very start: a thousand years.</summary>
        public void SetupStart()
        {
            if (Swarm.columns.Count == 0) Story.StartingQueue(Swarm);
            Wind.Strength = 0f;                                     // nothing moves: there is no wind yet
            Lulu.Teleport(start, 0f);
            Cam.SnapBehind();
            G.timeOfDay.SetGoal(0f, true);
        }

        protected override IEnumerator Run()
        {
            SetupStart();
            hum.available = true;
            orangeSource.available = false;
            tumbleweed.available = false;
            if (tumbleMover != null) { tumbleMover.running = false; tumbleMover.gameObject.SetActive(false); }
            Cal.allowSessions = false;
            LuluInput.Blocked = true;
            G.soundBookAllowed = false;

            // ---- opening: one continuous shot (H01) ----
            PostFX.I.FadeToBlack(0f);
            windStill = LuluAudio.Loop(Synth.WindLoop(false), null, 0.5f, Bus.World, false);
            yield return Wait(3f);
            Music.engine.PlayNow(Inst.MusicBox, 81, 0.08f);        // 0 and 1, very far away
            yield return Wait(1f);
            Vector3 fwd = Vector3.forward, right = Vector3.right;
            Vector3 p0 = start - fwd * 16f + Vector3.up * 0.12f + right * 0.3f;
            Vector3 grass = grassShot != null ? grassShot.position : start - fwd * 15.3f;
            stray = Swarm.AddOrange(p0 + fwd * 0.9f + right * 0.6f + Vector3.up * 0.25f, OrangeMode.FlyTo);
            stray.color = FireflySwarm.White; stray.syncBlink = true; stray.speed = 0.25f; stray.target = stray.pos;
            float shotT = 0f; const float shotLen = 17f;
            Cam.SetOverride(() => OpeningPose(ref shotT, shotLen, p0, grass), 0f);
            PostFX.I.FadeFromBlack(2.5f);
            Lulu.WalkTo(start + fwd * 60f, Lulu.walkSpeed * 0.9f);
            while (shotT < shotLen) { shotT += Time.deltaTime; yield return null; }
            Cam.ClearOverride(2.5f);
            if (stray != null) { stray.alive = false; Swarm.AddToColumn(Swarm.columns[0], stray.pos); Swarm.columns[0].collected--; }
            yield return Wait(4f);                                  // he keeps walking ~4 s, then it is yours. No prompt.
            Lulu.mode = MoveMode.Walk;
            LuluInput.Blocked = false;
            Cal.allowSessions = true;
            G.soundBookAllowed = true;
            Music.farBox = true;                                    // 0 and 1, from here to the tower (F04)

            // ---- the first calibration (tutorial). The orange waits for it. ----
            yield return new WaitUntil(() => hum.collected);
            yield return Wait(Tuning.I.orangeAppearsAfter);

            // ---- a needle on glass: the orange firefly ----
            LuluAudio.Play(Synth.GlassScratch, orangeSpot.position, 0.9f, Bus.World);
            var first = Swarm.AddOrange(orangeSpot.position + Vector3.up * 0.3f, OrangeMode.Guide, true);
            first.target = orangeSpot.position + Vector3.up * 0.3f;
            orangeSource.transform.position = first.pos;
            orangeSource.available = true;
            float idle = 0f;
            bool came = false;
            while (!orangeSource.collected && !Game.Has("orangeHeld"))
            {
                orangeSource.transform.position = first.pos;
                if (!Cal.Busy) idle += Time.deltaTime;
                if (!came && idle > Tuning.I.orangeComesAfter)
                {
                    // not held: it comes to him and keeps blinking beside him (H03)
                    came = true; first.mode = OrangeMode.Orbit; first.orbitRadius = 0.7f; first.orbitHeight = 0.9f;
                }
                yield return null;
            }
            orangeSource.available = false;
            // the error: no text (G01)
            Story.PlayError(Body.PalmPoint);
            first.pos = Body.PalmPoint;
            first.mode = OrangeMode.Trail;                         // out between his fingers, to the end of the queue
            yield return Wait(2.5f);

            // ---- the first wind of the game; the tumbleweed ----
            if (windStill != null) LuluAudio.SetVolume(windStill, 0.15f);
            windDir = LuluAudio.Loop(Synth.WindLoop(true), null, 0.55f, Bus.World, false);
            // (it was a stream of small stretched specks round him; Roma, 2026-11-12: the wind is masses of colour,
            // not grains. The first wind is now a gust of the wasteland's own air: SandWind.)
            if (SandWind.I != null) SandWind.I.Blow();
            StartCoroutine(Tween(3f, u => Wind.Strength = u));      // the dry stalks move for the first time
            yield return SendTumbleweed();
            float lostTimer = 0f;
            while (!tumbleweed.collected)
            {
                // lost it? another rolls back in ahead (H04)
                float d = tumbleweed.FlatDistance(Lulu.transform.position);
                bool lost = (d > 14f && !Cal.Busy) || tumbleMover.Finished;
                lostTimer = lost ? lostTimer + Time.deltaTime : 0f;
                if (lostTimer > 1.5f) { lostTimer = 0f; yield return SendTumbleweed(); }
                yield return null;
            }
            // it keeps rolling away
            StartCoroutine(RollAway());

            // ---- the orange starts guiding, always towards the tower ----
            first.mode = OrangeMode.Guide;
            guiding = true;
            guidePoint = Lulu.transform.position + TowerDir(Lulu.transform.position) * Tuning.I.orangeGuideAhead + Vector3.up * 1.1f;
            first.target = guidePoint;
            trail.radius = Tuning.I.greenRadius;
            trail.active = true;
            Lulu.Footstep += PianoStep;

            // ---- the green walk to the crest ----
            yield return new WaitUntil(() => crest.Entered);
            StartCoroutine(CrestShot());
            yield return new WaitUntil(() => door.Entered);
            guiding = false;
            trail.active = false;
            Persist.Keep(trail.gameObject);       // the green road outlives this scene: the meteor comes back to it (M04)
            if (windDust != null) windDust.Stop();
            Lulu.Footstep -= PianoStep;
            if (windDir != null) LuluAudio.SetVolume(windDir, 0.2f);
            Done = true;
            var next = FindAnyObjectByType<Chapter2Library>();
            while (next == null) { G.streamer.Load(SpaceStreamer.Library); yield return null; next = FindAnyObjectByType<Chapter2Library>(); }
            next.Begin();
        }

        CamPose OpeningPose(ref float t, float len, Vector3 p0, Vector3 grass)
        {
            float u = Mathf.Clamp01(t / len);
            Vector3 head = Lulu.transform.position + Vector3.up * 1.9f + Lulu.transform.forward * 0.4f;
            Vector3 tail = Swarm.QueueTail + Vector3.up * 0.4f;
            // the stray drifts into frame, then rises and flies forward through the queue
            if (stray != null)
            {
                if (u < 0.18f) stray.target = Vector3.Lerp(p0 + Vector3.forward * 0.9f + Vector3.right * 0.6f + Vector3.up * 0.25f, p0 + Vector3.forward * 1.2f + Vector3.up * 0.45f, u / 0.18f);
                else
                {
                    float v = (u - 0.18f) / 0.82f;
                    Vector3 a = p0 + Vector3.forward * 1.2f + Vector3.up * 0.45f;
                    Vector3 mid = Vector3.Lerp(tail, head, 0.5f) + Vector3.up * 0.5f;
                    Vector3 q = Bezier(a, tail, mid, head, v * v * (3f - 2f * v));
                    stray.target = q;
                }
                stray.mode = OrangeMode.Perch;
            }
            if (u < 0.18f)
                return CamPose.LookAt(p0, Vector3.Lerp(grass, p0 + Vector3.forward * 1.2f + Vector3.up * 0.3f, u / 0.18f * 0.6f), 50f);
            Vector3 s = stray != null ? stray.pos : head;
            float w = (u - 0.18f) / 0.82f;
            Vector3 from = s - Vector3.forward * 0.8f + Vector3.up * 0.1f;
            var follow = CamPose.LookAt(from, s + Vector3.forward * 2f, 52f);
            float land = Mathf.Clamp01((w - 0.85f) / 0.15f);
            return CamPose.Lerp(follow, Cam.BasePose, land);
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1 - t;
            return u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d;
        }

        IEnumerator SendTumbleweed()
        {
            var l = Lulu.transform;
            Vector3 f = TowerDir(l.position), r = Vector3.Cross(Vector3.up, f);
            Vector3 a = l.position + f * 9f - r * 12f;
            tumbleMover.gameObject.SetActive(true);
            tumbleMover.points.Clear();
            // it rolls across in front of him from the left, then wanders back and forth ahead (loops until held)
            foreach (var o in new[] { new Vector2(-12, 9), new Vector2(6, 15), new Vector2(15, 26), new Vector2(2, 36), new Vector2(-14, 30), new Vector2(-6, 16) })
                tumbleMover.points.Add(l.position + r * o.x + f * o.y);
            tumbleMover.loop = true;
            tumbleMover.speed = Tuning.I.tumbleweedSpeed;            // ≈3 m/s: walking can't keep up, jog can
            tumbleMover.Restart(Ground(a, 0.35f));
            tumbleweed.available = true;
            yield return null;
        }

        IEnumerator RollAway()
        {
            var l = Lulu.transform;
            tumbleMover.points.Clear();
            tumbleMover.points.Add(tumbleMover.transform.position + TowerDir(l.position) * 60f + Vector3.right * 20f);
            tumbleMover.index = 0; tumbleMover.running = true; tumbleMover.loop = false;
            yield return new WaitUntil(() => tumbleMover.Finished);
            tumbleMover.gameObject.SetActive(false);
        }

        /// <summary>The first wind of the game: dust and dry bits blown across, around Lulu (H04).</summary>
        ParticleSystem MakeWindDust()
        {
            var go = new GameObject("WindDust");
            go.transform.SetParent(Lulu.transform, false);
            go.transform.localPosition = new Vector3(-6f, 0.6f, 7f);      // ahead of him, out of the camera's face
            var ps = go.AddComponent<ParticleSystem>();
            ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var main = ps.main;
            main.startLifetime = 3f; main.startSpeed = 0f; main.startSize = new ParticleSystem.MinMaxCurve(0.008f, 0.025f);   // motes, not flakes
            main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 1500;
            // warm and faint: grains that catch the low sun, drawn as soft streaks of added light. As opaque
            // beige quads they were hard little rectangles hanging in the air (flow sheet c1).
            main.startColor = new Color(1f, 0.82f, 0.56f, 0.3f);
            main.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.05f);
            var em = ps.emission; em.rateOverTime = 140f;
            var sh = ps.shape; sh.shapeType = ParticleSystemShapeType.Box; sh.scale = new Vector3(2f, 1.2f, 18f);
            var vel = ps.velocityOverLifetime; vel.enabled = true; vel.space = ParticleSystemSimulationSpace.World;
            vel.x = new ParticleSystem.MinMaxCurve(4f, 7f); vel.y = new ParticleSystem.MinMaxCurve(-0.2f, 0.6f); vel.z = new ParticleSystem.MinMaxCurve(1f, 2.5f);
            var noise = ps.noise; noise.enabled = true; noise.strength = 0.6f; noise.frequency = 0.8f;
            var r = go.GetComponent<ParticleSystemRenderer>();
            r.sharedMaterial = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow };
            r.renderMode = ParticleSystemRenderMode.Stretch; r.lengthScale = 2.5f;
            return ps;
        }

        void PianoStep(int n)
        {
            if (n % Mathf.Max(1, Tuning.I.pianoEverySteps) != 0) return;
            Music.engine.PlayNow(Inst.Piano, Theme.Note(pianoIndex++), 0.32f, 1f, Random.Range(-0.2f, 0.2f));
        }

        IEnumerator CrestShot()
        {
            // the camera lifts and pulls back a little for ~3 s; LULU in the sky; control is never taken (G02)
            float d0 = Cam.extraDistance, h0 = Cam.extraHeight;
            G.GetComponent<GameUI>().ShowTitle("LULU", 1.5f, 4f, 1.5f);
            // far enough back that he is small against the valley, the dome and the tower (STYLE §1: 5–10% of the frame)
            const float back = 7f, up = 2.6f;
            yield return Tween(2.5f, u => { float e = u * u * (3f - 2f * u); Cam.extraDistance = Mathf.Lerp(d0, back, e); Cam.extraHeight = Mathf.Lerp(h0, up, e); });
            yield return Wait(4f);
            yield return Tween(3f, u => { float e = u * u * (3f - 2f * u); Cam.extraDistance = Mathf.Lerp(back, d0, e); Cam.extraHeight = Mathf.Lerp(up, h0, e); });
        }

        void Update()
        {
            if (!Running || Done) return;
            float z = Lulu.transform.position.z;
            // He starts before sunrise, in the blue hour (Roma's brief, 2026-11-12). The sun comes up as he walks
            // towards it: the opening and the first sounds are all blue, the sky turns on the long climb, and at
            // the crest it is the gold morning. The library's own morning comes inside the library.
            G.timeOfDay.goal = Mathf.Lerp(0f, 0.07f, Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(70f, 285f, z)));
            var first = Swarm.First;
            if (guiding && first != null)
            {
                // fly ~4 m ahead, blink, wait for him, then on; in the gully it just waits
                bool inGully = gully != null && gully.Inside;
                if (!inGully && Vector3.Distance(Flat(Lulu.transform.position), Flat(guidePoint)) < 2.5f)
                {
                    guidePoint = Ground(Lulu.transform.position + TowerDir(Lulu.transform.position) * Tuning.I.orangeGuideAhead, 1.1f);
                    first.target = guidePoint;
                }
            }
            // the optional sounds: the seed pod rattles when his steps come near
            if (seedPod != null && !seedPod.collected)
                seedPod.SetRawVolume(seedPod.FlatDistance(Lulu.transform.position) < 4f ? seedPod.rawVolume : 0.05f);
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0, v.z);

        void OnEnable() { if (G != null && G.calibration != null) G.calibration.SessionEnded += OnSession; }
        void Start() { if (G != null && G.calibration != null) { G.calibration.SessionEnded -= OnSession; G.calibration.SessionEnded += OnSession; } }
        void OnDisable() { if (G != null && G.calibration != null) G.calibration.SessionEnded -= OnSession; }

        void OnSession(SoundSource s, CalResult r, float held)
        {
            if (s == orangeSource && (r == CalResult.Done || r == CalResult.Cancel)) { Game.Flag("orangeHeld"); orangeSource.collected = true; }
        }
    }
}
