using System.Collections;
using System.Reflection;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 一 · 高山草甸 · 黎明 (about 6 min; the scene is still called 10_Wasteland). Opening shot through the queue; the
    /// first calibration (the only prompt in the game); the orange firefly that cannot be calibrated; the first wind
    /// and the dry-grass fluff ball; the orange guide; the flower road (flowers open where he walks, AlpineBloom); the
    /// crest and the title; the cliff tip, the jump, the clouds.
    /// Everything is placed along the meadow's route (AlpineRoute: s = metres along it, side = metres to its right);
    /// the numbers are in `tune` (Ch1Params), each overridable as unity.ch1.&lt;name&gt; in -alpine-tune. The look of the
    /// meadow (sky, light, plants, the follow camera) is AlpineDirector's (chapterMode).
    /// </summary>
    public class Chapter1Wasteland : ChapterScript
    {
        public override Chapter Id => Chapter.Wasteland;

        public Vector3 start = Vector3.zero;
        public float startYaw;
        public SoundSource hum, orangeSource, tumbleweed, seedPod, crackStone;   // (tumbleweed: the fluff ball's sound)
        public PathMover tumbleMover;
        public FluffBall fluff;
        public Transform orangeSpot, grassShot;
        public Zone gully, crest;
        public AlpineDirector director;
        public AlpineBloom bloom;
        [Tooltip("The big flower at the cliff tip (plant_alpine_parasol): he takes it and drifts down under it")] public Transform parasol;
        public Ch1Params tune = new Ch1Params();

        /// <summary>
        /// The moment Lulu, having jumped off the cliff tip, has fallen into the cloud sea and the clouds cover the
        /// screen. Roma's colleague is doing the landing; the next scene's start plugs in here.
        /// While UseTemporaryHandover is true, the TEMPORARY hand-over below runs after it (see TemporaryLanding).
        /// </summary>
        public static event System.Action OnEnteredClouds;
        /// <summary>(test) Straight to the cliff tip, in front of the big flower: -ch1-end, or in the editor the menu
        /// Lulu/Test/Chapter 1 from the Cliff Tip (Eva 2026-11-23: to see the glide down into the stream without walking the chapter).</summary>
        public static bool EndTestMode
        {
            get
            {
                if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ch1-end") >= 0) return true;
#if UNITY_EDITOR
                if (UnityEditor.SessionState.GetBool("lulu.ch1End", false)) return true;
#endif
                return false;
            }
        }
        /// <summary>The old hand-over (behind the clouds, load chapter 2 and put Lulu at its door), kept as a fallback: test switch
        /// -ch1-to-library. Off: the stream's drop stretch takes over (Chapter3River.BeginFromClouds; Roma 2026-11-21: the library
        /// is cut, the meadow leads straight to the stream; Docs/RIVER_PORT_PLAN.md §11.16).</summary>
        public static bool UseTemporaryHandover = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ch1-to-library") >= 0;

        AudioSource windStill, windDir;
        int pianoIndex;
        bool guiding, openingWalk;
        Vector3 guidePoint;
        OrangeFly stray;
        int routeHint = -1;
        CloudVeil veil;
        public bool Jumping { get; private set; }
        public CloudVeil Veil => veil;

        AlpineRoute Route => AlpineRoute.Main;

        public override Vector3 JumpInPosition => start;

        public override void PrepareJumpIn() { }

        void Awake()
        {
            if (director == null) director = FindAnyObjectByType<AlpineDirector>();
        }

        /// <summary>The queue as it is at the very start: a thousand years.</summary>
        public void SetupStart()
        {
            if (director != null && director.P != null) tune.Load(director.P);
            if (Swarm.columns.Count == 0) Story.StartingQueue(Swarm);
            Wind.Strength = 0f;                                     // nothing moves: there is no wind yet
            AlpineBloom.ResetAll();                                 // no flower has opened yet
            Lulu.Teleport(start + Vector3.up * 0.05f, startYaw);
            Cam.SnapBehind();
            G.timeOfDay.SetGoal(0f, true);                          // (the meadow's own dawn rules while it owns the sky)
            if (director != null) { director.fallNet = true; director.nearFadeOff = false; }
            StartCoroutine(WarmUp());
        }

        /// <summary>While the screen is still black: the big flower drawn once right in front of the camera, so its
        /// shader variants (a plain renderer, not the meadow's instanced draws) are made now and not when it first
        /// comes into view from the crest (a 1.3 s stall there, run alpine_full3).</summary>
        IEnumerator WarmUp()
        {
            if (parasol == null) yield break;
            var cam = Camera.main;
            if (cam == null) yield break;
            var copy = Instantiate(parasol.gameObject);
            copy.SetActive(true);
            for (int f = 0; f < 3; f++)
            {
                copy.transform.SetPositionAndRotation(cam.transform.position + cam.transform.forward * 3f - Vector3.up * 1f, Quaternion.identity);
                yield return null;
            }
            Destroy(copy);
        }

        /// <summary>The floor (layer 8) under the route point s, side (the route's own height where it misses).</summary>
        public Vector3 GroundAt(float s, float side, float up = 0f)
        {
            var p = Route != null ? Route.At(s, side) : start + Vector3.forward * (s - tune.startS) + Vector3.right * side;
            if (Physics.Raycast(p + Vector3.up * 150f, Vector3.down, out var hit, 400f, 1 << 8, QueryTriggerInteraction.Ignore)) p = hit.point;
            return p + Vector3.up * up;
        }

        /// <summary>Where Lulu is along the route (s) and to its side.</summary>
        public float LuluS(out float side)
        {
            if (Route == null) { side = 0f; return Lulu.transform.position.z; }
            return Route.Project(Lulu.transform.position, out side, ref routeHint);
        }

        /// <summary>The calibration close-up in the meadow: Lulu and the sound both in frame, he on a third (the usual
        /// close-up from 1.15 m at his right cut him off at the frame's edge, run alpine_full2 04_ch1_tutorial).</summary>
        CamPose? FocusPose()
        {
            if (!Running || Done || Lulu == null) return null;
            var s = Cal.Active;
            Vector3 palm = Body.PalmPoint;
            Vector3 src = s != null ? s.transform.position : palm + Lulu.transform.forward;
            Vector3 ab = Flat(src - palm);
            float len = ab.magnitude;
            Vector3 dir = len > 0.1f ? ab / len : Flat(Lulu.transform.forward).normalized;
            Vector3 perp = new Vector3(dir.z, 0f, -dir.x);
            if (Vector3.Dot(perp, Cam.BasePose.pos - palm) < 0f) perp = -perp;     // the side the camera is on
            float d = Mathf.Max(tune.focusDist, len * 1.3f);
            Vector3 from = Vector3.Lerp(palm, src, 0.5f) + perp * d - dir * (d * 0.25f) + Vector3.up * tune.focusUp;
            Vector3 at = Vector3.Lerp(palm, src, tune.focusAim) + Vector3.up * 0.1f;
            return CamPose.LookAt(from, at, tune.focusFov);
        }

        protected override IEnumerator Run()
        {
            CalibrationManager.FocusPoseOverride = FocusPose;
            SetupStart();
            AdjustParasol();
            BuildWalls();
            // (test: -ch1-walltest "abs dir") he is walked into the wall all round the meadow, and it is written down whether it held
            if (WallTestDir != null) { yield return WallTest(WallTestDir); yield break; }
            // (test: -ch1-end) straight to the cliff tip, in front of the big flower
            if (EndTestMode) { yield return EndTest(); yield break; }
            hum.available = true;
            orangeSource.available = false;
            tumbleweed.available = false;
            if (tumbleMover != null) { tumbleMover.running = false; tumbleMover.gameObject.SetActive(false); }
            Cal.allowSessions = false;
            LuluInput.Blocked = true;
            G.soundBookAllowed = false;
            if (director != null) director.nearFadeOff = true;      // the opening's lens goes right down into the grass

            // ---- opening: one continuous shot (H01) ----
            PostFX.I.FadeToBlack(0f);
            windStill = LuluAudio.Loop(Synth.WindLoop(false), null, 0.5f, Bus.World, false);
            yield return Wait(3f);
            Music.engine.PlayNow(Inst.MusicBox, 81, 0.08f);        // 0 and 1, very far away
            yield return Wait(1f);
            float s0 = tune.startS;
            Vector3 fwd = Route != null ? Route.TangentAt(s0) : Vector3.forward;
            Vector3 right = Route != null ? Route.RightAt(s0) : Vector3.right;
            Vector3 p0 = GroundAt(s0 - tune.openingBack, tune.openingSide, 0.12f);
            Vector3 grass = grassShot != null ? grassShot.position : GroundAt(s0 - tune.grassBack, 0f);
            stray = Swarm.AddOrange(p0 + fwd * 0.9f + right * 0.6f + Vector3.up * 0.25f, OrangeMode.FlyTo);
            stray.color = FireflySwarm.White; stray.syncBlink = true; stray.speed = 0.25f; stray.target = stray.pos;
            float shotT = 0f; float shotLen = tune.openingShot;
            Cam.SetOverride(() => OpeningPose(ref shotT, shotLen, p0, grass, fwd, right), 0f);
            PostFX.I.FadeFromBlack(2.5f);
            openingWalk = true;
            StartCoroutine(OpeningWalk());
            while (shotT < shotLen) { shotT += Time.deltaTime; yield return null; }
            Cam.ClearOverride(2.5f);
            if (stray != null) { stray.alive = false; Swarm.AddToColumn(Swarm.columns[0], stray.pos); Swarm.columns[0].collected--; }
            yield return Wait(2.5f);
            if (director != null) director.nearFadeOff = false;
            yield return Wait(Mathf.Max(0f, tune.openingAfter - 2.5f));    // he keeps walking ~4 s, then it is yours. No prompt.
            openingWalk = false;
            Lulu.mode = MoveMode.Walk;
            LuluInput.Blocked = false;
            StartCoroutine(MoveHint());
            Cal.allowSessions = true;
            G.soundBookAllowed = true;
            Music.farBox = true;                                   // 0 and 1, from here to the tower (F04)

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
            // (Eva 2026-11-30) walked on past it without holding it: the story goes on (it waited here for ever before, and
            // the big flower at the end never came up)
            while (!orangeSource.collected && !Game.Has("orangeHeld") && LuluS(out _) < tune.orangeS + 30f)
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
            if (orangeSource.collected || Game.Has("orangeHeld"))
            {
                // the error: no text (G01)
                Story.PlayError(Body.PalmPoint);
                first.pos = Body.PalmPoint;
                first.mode = OrangeMode.Trail;                     // out between his fingers, to the end of the queue
                yield return Wait(2.5f);
            }
            else first.mode = OrangeMode.Trail;

            // ---- the first wind of the game; the fluff ball ----
            if (windStill != null) LuluAudio.SetVolume(windStill, 0.15f);
            windDir = LuluAudio.Loop(Synth.WindLoop(true), null, 0.55f, Bus.World, false);
            // (the old wasteland's gust of sand: off by default here; unity.ch1.sandWind 1 brings it back if a
            // SandWind is in the scene)
            if (tune.sandWind > 0.5f && SandWind.I != null) SandWind.I.Blow();
            StartCoroutine(Tween(tune.windRise, u => Wind.Strength = u));     // the grass and the flowers move for the first time
            yield return SendFluff();
            float lostTimer = 0f;
            while (!tumbleweed.collected && LuluS(out _) < tune.crestS - 40f)     // (2026-11-30: or walked on far past it)
            {
                // lost it? another rolls back in ahead (H04)
                float d = tumbleweed.FlatDistance(Lulu.transform.position);
                bool lost = (d > tune.fluffLost && !Cal.Busy) || tumbleMover.Finished;
                lostTimer = lost ? lostTimer + Time.deltaTime : 0f;
                if (lostTimer > 1.5f) { lostTimer = 0f; yield return SendFluff(); }
                yield return null;
            }
            // it keeps rolling away, down the meadow, and is gone
            StartCoroutine(RollAway());

            // ---- the orange starts guiding, down the route ----
            first.mode = OrangeMode.Guide;
            guiding = true;
            guidePoint = NextGuidePoint();
            first.target = guidePoint;
            if (bloom != null) bloom.active = true;                 // the flower road: from here, where he walks the flowers open
            Lulu.Footstep += PianoStep;

            // ---- the flower road to the crest ----
            yield return new WaitUntil(() => crest.Entered || LuluS(out _) >= tune.crestS + 5f);
            StartCoroutine(CrestShot());

            // ---- on to the cliff tip: the jump (Roma 2026-11-21) ----
            float endS = Route != null ? Route.Length - tune.endBefore : float.MaxValue;
            // (Eva 2026-11-23) the player decides: by the big flower a small white dot shows; a left click and he pulls it and jumps
            yield return WaitForFlowerClick();
            yield return Leap();
        }

        IEnumerator OpeningWalk()
        {
            float s = tune.startS;
            while (openingWalk && s < tune.openingWalkTo)
            {
                s = Mathf.Min(s + tune.openingStep, tune.openingWalkTo);
                Lulu.WalkTo(GroundAt(s, 0f), Lulu.walkSpeed * 0.9f);
                while (openingWalk && Lulu.mode == MoveMode.Scripted && !Lulu.ScriptedArrived) yield return null;
            }
        }

        CamPose OpeningPose(ref float t, float len, Vector3 p0, Vector3 grass, Vector3 fwd, Vector3 right)
        {
            float u = Mathf.Clamp01(t / len);
            Vector3 head = Lulu.transform.position + Vector3.up * 1.9f + Lulu.transform.forward * 0.4f;
            Vector3 tail = Swarm.QueueTail + Vector3.up * 0.4f;
            // the stray drifts into frame, then rises and flies forward through the queue
            if (stray != null)
            {
                if (u < 0.18f) stray.target = Vector3.Lerp(p0 + fwd * 0.9f + right * 0.6f + Vector3.up * 0.25f, p0 + fwd * 1.2f + Vector3.up * 0.45f, u / 0.18f);
                else
                {
                    float v = (u - 0.18f) / 0.82f;
                    Vector3 a = p0 + fwd * 1.2f + Vector3.up * 0.45f;
                    Vector3 mid = Vector3.Lerp(tail, head, 0.5f) + Vector3.up * 0.5f;
                    Vector3 q = Bezier(a, tail, mid, head, v * v * (3f - 2f * v));
                    stray.target = q;
                }
                stray.mode = OrangeMode.Perch;
            }
            if (u < 0.18f)
                return CamPose.LookAt(p0, Vector3.Lerp(grass, p0 + fwd * 1.2f + Vector3.up * 0.3f, u / 0.18f * 0.6f), 50f);
            Vector3 s = stray != null ? stray.pos : head;
            float w = (u - 0.18f) / 0.82f;
            Vector3 from = s - fwd * 0.8f + Vector3.up * 0.1f;
            var follow = CamPose.LookAt(from, s + fwd * 2f, 52f);
            float land = Mathf.Clamp01((w - 0.85f) / 0.15f);
            return CamPose.Lerp(follow, Cam.BasePose, land);
        }

        static Vector3 Bezier(Vector3 a, Vector3 b, Vector3 c, Vector3 d, float t)
        {
            float u = 1 - t;
            return u * u * u * a + 3 * u * u * t * b + 3 * u * t * t * c + t * t * t * d;
        }

        // a point `side` m to the right of the route at s, kept inside the walkable width (never off the cliff)
        float ClampSide(float s, float side)
        {
            float h = Route != null ? Mathf.Max(0f, Route.HalfWidthAt(s) - tune.fluffMargin) : 30f;
            return Mathf.Clamp(side, -h, h);
        }

        IEnumerator SendFluff()
        {
            float sL = LuluS(out float side);
            tumbleMover.gameObject.SetActive(true);
            if (fluff != null) fluff.SetFade(1f);
            tumbleMover.points.Clear();
            // it rolls across in front of him from the left, then wanders back and forth ahead (loops until held);
            // x = metres to the right, y = metres ahead, along the route
            Vector3 a = Vector3.zero;
            for (int i = 0; i < Ch1Params.FluffPath.Length; i++)
            {
                var o = Ch1Params.FluffPath[i];
                float s = sL + o.y;
                var p = GroundAt(s, ClampSide(s, side + o.x));
                if (i == 0) a = p;
                tumbleMover.points.Add(p);
            }
            tumbleMover.loop = true;
            tumbleMover.speed = Tuning.I.tumbleweedSpeed;            // ≈3 m/s: walking can't keep up, jog can
            tumbleMover.Restart(a + Vector3.up * tumbleMover.rollRadius);
            tumbleweed.available = true;
            yield return null;
        }

        IEnumerator RollAway()
        {
            float side = 0f, s0 = 0f;
            if (Route != null) s0 = Route.Project(tumbleMover.transform.position, out side);
            tumbleMover.points.Clear();
            for (float k = 10f; k <= tune.fluffRollAway + 0.1f; k += 10f)
                tumbleMover.points.Add(GroundAt(s0 + k, ClampSide(s0 + k, side)));
            tumbleMover.index = 0; tumbleMover.running = true; tumbleMover.loop = false;
            yield return new WaitUntil(() => tumbleMover.Finished);
            if (fluff != null) yield return Tween(tune.fluffFade, u => fluff.SetFade(1f - u));
            tumbleMover.gameObject.SetActive(false);
        }

        Vector3 NextGuidePoint()
        {
            float sL = LuluS(out float side);
            float s = sL + Tuning.I.orangeGuideAhead;
            return GroundAt(s, ClampSide(s, side * tune.guideSideK), 1.1f);
        }

        void PianoStep(int n)
        {
            if (n % Mathf.Max(1, Tuning.I.pianoEverySteps) != 0) return;
            Music.engine.PlayNow(Inst.Piano, Theme.Note(pianoIndex++), 0.32f, 1f, Random.Range(-0.2f, 0.2f));
        }

        IEnumerator CrestShot()
        {
            // the camera lifts and pulls back for ~3 s, so the cliff, the cloud sea, the snow peaks and the tower are in
            // the frame and he is small (STYLE §1); LULU in the sky; control is never taken (G02)
            float d0 = Cam.extraDistance, h0 = Cam.extraHeight;
            if (GameFlow.TitleAtStart) G.GetComponent<GameUI>().ShowTitle("LULU", 1.5f, 4f, 1.5f);     // (Roma 2026-11-26: only at the end now)
            float back = tune.crestBack, up = tune.crestUp;
            yield return Tween(tune.crestIn, u => { float e = u * u * (3f - 2f * u); Cam.extraDistance = Mathf.Lerp(d0, back, e); Cam.extraHeight = Mathf.Lerp(h0, up, e); });
            yield return Wait(tune.crestHold);
            yield return Tween(tune.crestOut, u => { float e = u * u * (3f - 2f * u); Cam.extraDistance = Mathf.Lerp(back, d0, e); Cam.extraHeight = Mathf.Lerp(up, h0, e); });
        }

        // ------------------------------------------------------------------ the end: the cliff tip, the jump, the clouds

        /// <summary>Where the end is (for the autopilot's shots): approach, grab, step, descend, clouds.</summary>
        public string EndBeat { get; private set; } = "";

        /// <summary>
        /// The end (Roma 2026-11-21, the colleague's descent animation as reference, Logs/previews/descent_ref): at the
        /// cliff tip a big flower stands alone; he walks to it, looks up at it, pulls it out of the ground, holds its
        /// stem in both hands and steps off the edge; the flower opens over him like a parachute and he drifts slowly
        /// down (≈2.2 m/s, ≈1 m/s on, a slow sway) into the cloud sea, which covers the screen; then OnEnteredClouds.
        /// Uninterruptible, no cut.
        /// Three plug-in points for the coming animation (Docs/ALPINE_UNITY.md 接入第一章): the Animator states
        /// Parasol_Grab / Parasol_Descend (played when Lulu's Animator has them, else his standing pose); the grip
        /// (`ParasolGrip`, an empty under Lulu's root at tune.grip*: later his hand bone); DescentHandoff.
        /// </summary>
        IEnumerator Leap()
        {
            Jumping = true;
            guiding = false;
            Lulu.Footstep -= PianoStep;
            LuluInput.Blocked = true;                              // from here it cannot be stopped, and there is no cut
            Cal.allowSessions = false;
            G.soundBookAllowed = false;
            if (director != null) director.fallNet = false;
            if (walls != null) walls.SetActive(false);              // (the glide goes out over the drop, through where the wall stood)
            float L = Route != null ? Route.Length : 0f;
            Vector3 tan = Route != null ? Route.TangentAt(L) : Vector3.forward;
            Vector3 side = new Vector3(tan.z, 0f, -tan.x);
            float edgeS = FindEdge();
            Vector3 lip = GroundAt(edgeS, 0f);
            Debug.Log($"[Lulu] chapter 1: the edge at s {edgeS:0.0} (route ends at {L:0.0})");

            // ---- (Eva 2026-11-23) no walk, no look, no grab: the player clicked the flower by his side. He settles onto the
            // take-off spot facing the drop (0.35 s) and has it in his hands at once (the jump clip starts holding it) ----
            EndBeat = "grab";
            Vector3 flowerAt = parasol != null ? parasol.position : GroundAt(edgeS - 2f, 0f);
            Vector3 fwd0 = Flat(tan).normalized;
            Vector3 standAt = flowerAt - fwd0 * tune.parasolStand;
            if (Physics.Raycast(standAt + Vector3.up * 3f, Vector3.down, out var standHit, 8f, 1 << 8, QueryTriggerInteraction.Ignore)) standAt.y = standHit.point.y;
            Lulu.mode = MoveMode.Locked;
            {
                Vector3 s0 = Lulu.transform.position; Quaternion q0 = Lulu.transform.rotation, q1 = Quaternion.LookRotation(fwd0);
                for (float t = 0f; t < 0.35f; t += Time.deltaTime)
                {
                    float e = Mathf.SmoothStep(0f, 1f, t / 0.35f);
                    Lulu.Place(Vector3.Lerp(s0, standAt, e), Quaternion.Slerp(q0, q1, e));
                    yield return null;
                }
                Lulu.Place(standAt, q1);
            }

            // ---- the jump (Eva's flower glide, 01_source/Flower glide HANDOFF.md §7): he holds the flower; crouch, jump, it opens,
            // he drifts down under it. No walk to the edge, no scripted sway (Glide_Loop has its own swing and wind) ----
            EndBeat = "jump";
            Body.pose = HandPose.Down;            // hand IK off: the clip holds the stem
            Body.crouch = 0f;                     // foot pinning off
            if (parasol != null) parasol.gameObject.SetActive(false);   // the big flower gives way to the glide FBX's (the same flower)
            var luluAnim = Lulu.GetComponentInChildren<Animator>();
            glideFlower = GlideFlower.Attach(Body.root != null ? Body.root : Lulu.transform, luluAnim);
            Quaternion face = Quaternion.LookRotation(Flat(tan).normalized);   // the clip jumps along +Z
            Vector3 j0 = Lulu.transform.position;
            Lulu.mode = MoveMode.Locked;
            Lulu.Place(j0, face);
            PlayAnim("Glide_Jump");
            if (glideFlower != null) glideFlower.Play("Glide_Jump", 0.3f);
            float openSide = OpenSide(lip, side);
            Vector3 outward = side * openSide;
            // (Eva 2026-11-23, third try) close behind him at about his height, tilted a little up (him and the flower against the
            // far peaks and the sky); it goes out over the drop with him, and after the take-off swings slowly round to his left.
            // Never into the ground: a sphere cast from him to it pulls it in.
            Vector3 camFwd = Flat(tan).normalized;
            Vector3 camDir = -camFwd;                                 // (from him to the camera, at the start)
            Vector3 camFollow = Lulu.transform.position;
            descentT = -1f;
            // (fourth try) one slow, steady swing for the whole glide: from behind, round his left, to his face just as the clouds
            // close (the time down to them, at the glide's speed). Coming round to his front the camera sinks a little under him and
            // looks up: behind him then is mostly sky, the clouds rising round him and a soft bank of them in front of the cliff
            float swingEnd = Mathf.Max(tune.glideCamSwingFrom + 6f, GlideTakeoff + (Lulu.transform.position.y - (tune.cloudTop + tune.veilAbove)) / Mathf.Max(tune.descentSpeed, 0.1f) - GlideTakeoff);
            Cam.SetOverride(() =>
            {
                Vector3 lp = Lulu.transform.position;
                camFollow = Vector3.Lerp(camFollow, lp, 1f - Mathf.Exp(-Time.deltaTime * tune.glideCamFollow));
                float u = Mathf.Clamp01((descentT - tune.glideCamSwingFrom) / Mathf.Max(swingEnd - tune.glideCamSwingFrom, 0.1f));
                float swing = Mathf.Lerp(u, u * u * (3f - 2f * u), 0.3f);   // (fifth try) nearly even: its fastest is only ~1.15x its average
                Vector3 dir = Quaternion.Euler(0f, tune.glideCamSwing * swing, 0f) * (-camFwd);   // + yaw from behind = towards his left
                float front = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.45f, 1f, swing));
                Vector3 pivot = camFollow + Vector3.up * Mathf.Lerp(tune.glideCamUp, tune.glideCamUpFront, front);
                float dist = Mathf.Lerp(tune.glideCamDist, tune.glideCamDistOut, swing);   // pulling out as it goes round: more of him, smaller
                if (Physics.SphereCast(pivot, 0.3f, dir, out var ch, dist, 1 << 8, QueryTriggerInteraction.Ignore)) dist = Mathf.Max(0.8f, ch.distance - 0.1f);
                Vector3 from = pivot + dir * dist;
                Vector3 at = camFollow + Vector3.up * Mathf.Lerp(tune.glideCamLookUp, tune.glideCamLookUpFront, front) - dir * 1.5f;
                return CamPose.LookAt(from, at, tune.glideCamFov);
            }, 0.8f);
            if (veil == null) { veil = new GameObject("CloudVeil").AddComponent<CloudVeil>(); Persist.Keep(veil.gameObject); }
            veil.Setup(director);
            veil.Backdrop(Lulu.transform, camFwd);    // soft clouds between him and the cliff (out of sight until the camera comes round to his face)
            var jump = GlidePath.Load("Glide_Jump_root_path");
            float tJ = jump.Duration;                                 // 4.767 s; take-off at GlideTakeoff
            Vector3 vEnd = new Vector3(0f, -1.0f, 1.2f);              // the speed the jump ends on (m/s, his space)
            Vector3 vWant = new Vector3(0f, -tune.descentSpeed, tune.descentForward);
            Vector3 drift = Vector3.zero;
            Vector3 p = j0;
            if (veil == null) { veil = new GameObject("CloudVeil").AddComponent<CloudVeil>(); Persist.Keep(veil.gameObject); }   // (in the Boot: the stream clears it after the meadow has gone)
            veil.Setup(director);
            veil.Pass(Lulu.transform, face * new Vector3(0f, -tune.descentSpeed, tune.descentForward), tune.cloudTop, camDir);   // (Eva 2026-11-23) real cloud to fall into
            bool covering = false;
            descentVelocity = Vector3.zero;
            for (float t = 0f; t < tJ + tune.fallMax; t += Time.deltaTime)
            {
                descentT = t - GlideTakeoff;                          // the camera's beats count from the take-off
                if (t < tJ) p = j0 + face * jump.At(t);
                else
                {
                    if (EndBeat != "descend") EndBeat = "descend";
                    float e = Mathf.SmoothStep(0f, 1f, (t - tJ) / Mathf.Max(tune.descentEase, 0.01f));
                    Vector3 v = Vector3.Lerp(vEnd, vWant, e);
                    drift += v * Time.deltaTime;
                    p = j0 + face * (jump.End + drift);
                    descentVelocity = face * v;
                }
                Lulu.Place(p, face);
                if (!covering && p.y < tune.cloudTop + tune.veilAbove) { covering = true; veil.Cover(tune.veilIn); }
                if (covering && veil.Covered) break;
                yield return null;
            }
            if (!covering) { veil.Cover(tune.veilIn); yield return new WaitUntil(() => veil.Covered); }
            EndBeat = "clouds";
            // plug-in point c): what the next scene takes over (the flower is not destroyed: it is under Lulu, in the Boot)
            DescentHandoff = new DescentState { lulu = Lulu.transform, parasol = glideFlower != null ? glideFlower.transform : parasol, flower = glideFlower, velocity = descentVelocity, veil = veil };
            EnteredClouds();
        }

        Vector3 descentVelocity;
        float descentT;
        GlideFlower glideFlower;
        const float GlideTakeoff = 2.0f;           // Glide_Jump leaves the ground at 2.0 s (HANDOFF §9)

        /// <summary>Where the drop is along the route (s): the route ends on the tip's mound, whose top is still some metres short of it.</summary>
        float FindEdge()
        {
            float L = Route != null ? Route.Length : 0f;
            Vector3 tan = Route != null ? Route.TangentAt(L) : Vector3.forward;
            float prevY = GroundAt(L, 0f).y;
            float edgeS = L;
            for (float s = L + 0.5f; s < L + tune.edgeSearch; s += 0.5f)
            {
                var q = Route != null ? Route.PointAt(s) : start + tan * s;
                if (!Physics.Raycast(q + Vector3.up * 150f, Vector3.down, out var eh, 400f, 1 << 8, QueryTriggerInteraction.Ignore) || eh.point.y < prevY - 1.5f) break;
                prevY = eh.point.y; edgeS = s;
            }
            return edgeS;
        }

        /// <summary>(2026-11-22, HANDOFF §7) Glide_Jump lands back at its take-off height 2.03 m ahead: his feet may be at most ~1.8 m from
        /// the drop when he has the flower, or he lands back on the mound. The scene has the flower parasolBefore (2 m) short of the drop
        /// (built so: SceneBuilder.BuildWasteland, not rebuilt here, another session works on the meadow); at the chapter's start, before it
        /// can be seen, it is moved to unity.ch1.parasolRuntimeBefore (1.0 m) short of it. 0 = left where the scene has it.</summary>
        void AdjustParasol()
        {
            if (parasol == null || tune.parasolRuntimeBefore <= 0f || Route == null) return;
            float edgeS = FindEdge();
            Vector3 at = GroundAt(edgeS - tune.parasolRuntimeBefore, 0f) - Vector3.up * 0.03f;   // (edgeS: also the mound's meadow below)
            Debug.Log($"[Lulu] chapter 1: the big flower moved from {parasol.position} to {at} ({tune.parasolRuntimeBefore} m short of the drop at s {edgeS:0.0})");
            parasol.position = at;
            // (Eva 2026-11-23) the meadow grows round it too (the masks left the tip's mound bare): a big flower among the small ones
            if (director != null && director.flora != null)
            {
                var fl = director.flora;
                fl.plantings.Add(new AlpineFlora.Planting { xz = new Vector2(at.x, at.z), radius = tune.flowerMeadowR, soft = 0.35f, flowers = 0.35f, minY = at.y - tune.tipMeadowDown });
                // and the whole mound the route ends on, back along the route (its slopes were bare too)
                for (float back = 8f; back <= tune.tipMeadowBack; back += 8f)
                {
                    Vector3 q = GroundAt(edgeS - back, 0f);
                    fl.plantings.Add(new AlpineFlora.Planting { xz = new Vector2(q.x, q.z), radius = tune.tipMeadowR, soft = 0.35f, flowers = 0.3f, minY = q.y - tune.tipMeadowDown });
                }
                TipFloor();
                fl.Rebuild();
            }
        }

        /// <summary>(Eva 2026-11-23) The tip is an overhang: its floor collider has holes (he fell through one beside the big flower)
        /// and the height map gives the cliff's foot there. Its real, drawn ground (baked by Lulu/Art/Bake Cliff Tip Floor) goes under
        /// him as a second floor, on the floor layer: the grass, placed by rays onto that layer, grows on it too.</summary>
        void TipFloor()
        {
            var mesh = Resources.Load<Mesh>("Alpine/tip_floor");
            if (mesh == null) { Debug.LogWarning("[Lulu] chapter 1: no Resources/Alpine/tip_floor (Lulu/Art/Bake Cliff Tip Floor)"); return; }
            var go = new GameObject("TipFloor (baked)") { layer = 8 };
            go.transform.SetParent(transform, true);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            if (go.transform.lossyScale != Vector3.one) { go.transform.SetParent(null, true); go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity); go.transform.localScale = Vector3.one; }
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            Debug.Log($"[Lulu] chapter 1: the tip's floor, {mesh.triangles.Length / 3} triangles");
        }

        // ------------------------------------------------------------------ the invisible wall (Roma 2026-12-01)
        GameObject walls;
        readonly System.Collections.Generic.List<Vector3> wallLeft = new System.Collections.Generic.List<Vector3>(), wallRight = new System.Collections.Generic.List<Vector3>();
        readonly System.Collections.Generic.List<float> wallS = new System.Collections.Generic.List<float>();
        float wallA, wallB;

        /// <summary>(test) -ch1-walltest "abs dir": instead of the chapter, he is put 3 m inside the wall at a dozen places round
        /// the meadow and jogs straight (and slanting) out at it for 3 s; where he ends up is written to dir/walltest.txt with a
        /// screenshot each; then the game quits.</summary>
        static string WallTestDir
        {
            get
            {
                var a = System.Environment.GetCommandLineArgs();
                for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-ch1-walltest") return a[i + 1];
                return null;
            }
        }

        /// <summary>Whether a point (flat) is inside the ring of the walls' inner lines.</summary>
        bool InsideWalls(Vector3 p)
        {
            var ring = new System.Collections.Generic.List<Vector3>(wallLeft);
            for (int i = wallRight.Count - 1; i >= 0; i--) ring.Add(wallRight[i]);
            bool inside = false;
            for (int i = 0, k = ring.Count - 1; i < ring.Count; k = i++)
            {
                Vector3 a = ring[i], b = ring[k];
                if ((a.z > p.z) != (b.z > p.z) && p.x < (b.x - a.x) * (p.z - a.z) / (b.z - a.z) + a.x) inside = !inside;
            }
            return inside;
        }

        IEnumerator WallTest(string dir)
        {
            System.IO.Directory.CreateDirectory(dir);
            PostFX.I.FadeFromBlack(0.3f);
            if (director != null) director.nearFadeOff = false;
            Cal.allowSessions = false;
            LuluInput.Blocked = false;
            Wind.Strength = 1f;
            var drv = gameObject.AddComponent<WallTestDriver>();
            var sb = new System.Text.StringBuilder();
            int bad = 0, n = 0;
            yield return new WaitForSeconds(2f);
            IEnumerator One(string name, Vector3 wallPt, Vector3 outDir, Vector3 runDir)
            {
                outDir.y = 0f; outDir.Normalize(); runDir.y = 0f; runDir.Normalize();
                Vector3 st = wallPt - outDir * 3f;
                if (Physics.Raycast(st + Vector3.up * 50f, Vector3.down, out var h, 200f, 1 << 8, QueryTriggerInteraction.Ignore)) st = h.point;
                Lulu.Teleport(st + Vector3.up * 0.05f, Quaternion.LookRotation(runDir).eulerAngles.y);
                Lulu.mode = MoveMode.Walk;
                Cam.yaw = Quaternion.LookRotation(runDir).eulerAngles.y;
                Cam.SnapBehind();
                yield return new WaitForSeconds(0.5f);
                drv.dir = runDir; drv.jog = true;
                float y0 = Lulu.transform.position.y, minY = y0;
                for (float t = 0f; t < 3f; t += Time.deltaTime) { minY = Mathf.Min(minY, Lulu.transform.position.y); yield return null; }
                drv.dir = Vector3.zero;
                Vector3 p = Lulu.transform.position;
                float beyond = Vector3.Dot(p - wallPt, outDir);
                // inside the ring the walls' inner faces make (left line, the tip, the right line back, the back), and not fallen
                bool inside = InsideWalls(p);
                bool ok = inside && minY > y0 - 8f;
                if (!ok) bad++;
                n++;
                string line = $"{name}: start {st}, wall point {wallPt}, ended {p} ({beyond:0.00} m along the push past that point, slid {Vector3.Distance(Flat(p), Flat(st)):0.0} m), {(inside ? "inside" : "OUTSIDE")} the ring, lowest {minY - y0:0.0} m -> {(ok ? "held" : "THROUGH")}";
                sb.AppendLine(line); Debug.Log("[Lulu] walltest " + line);
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
                yield return null;
            }
            // (175, 225: 2026-12-01 night, the floor's skirt: where the wall moves out most, on the bend's outside)
            foreach (float s in new[] { 20f, 60f, 100f, 150f, 175f, 200f, 225f, 250f, 290f, 320f, 350f, 380f })
            {
                if (wallS.Count == 0) break;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    // the side's wall point nearest this s (by its own place along the route)
                    var pts = sg < 0 ? wallLeft : wallRight;
                    int k = 0; float bd = float.MaxValue, ks = 0f;
                    for (int i = 0; i < pts.Count; i++) { float ps = Route.Project(pts[i], out _); float d = Mathf.Abs(ps - s); if (d < bd) { bd = d; k = i; ks = ps; } }
                    Vector3 c = Route.PointAt(ks), tan = Route.TangentAt(ks);
                    Vector3 w = pts[k];
                    Vector3 o = w - c; o.y = 0f;
                    string side = sg < 0 ? "left" : "right";
                    yield return One($"s{s:000}_{side}_straight", w, o, o);
                    if (s == 60f || s == 200f || s == 320f) yield return One($"s{s:000}_{side}_slant", w, o, o.normalized + tan);
                }
            }
            if (wallS.Count > 0)
            {
                // the two ends: back, and the tip past the big flower
                Vector3 tb = Route.TangentAt(wallA);
                Vector3 back = Vector3.Lerp(wallLeft[0], wallRight[0], 0.5f);
                yield return One("end_back", back, -tb, -tb);
                Vector3 te = Route.TangentAt(wallB);
                Vector3 tip = Vector3.Lerp(wallLeft[wallLeft.Count - 1], wallRight[wallRight.Count - 1], 0.5f);
                yield return One("end_tip", tip, te, te);
                yield return One("end_tip_slant", tip, te, te + Route.RightAt(wallB) * 0.7f);
            }
            // (2026-12-01 evening) the other half: the grass he can walk on is not behind the wall. From 2 m inside where the
            // wall USED to stand (the route's half width less wallMargin) he jogs straight out for 3 s: he must get on as far as
            // the wall now allows (70 % of the way there, or of 8 m), not stop where the old wall was.
            int grassBad = 0, grassN = 0;
            if (wallS.Count > 0 && tune.wallOut > 0f)
                foreach (float s in new[] { 20f, 60f, 100f, 150f, 175f, 200f, 225f, 250f, 290f, 320f, 350f })
                    for (int sg = -1; sg <= 1; sg += 2)
                    {
                        var pts = sg < 0 ? wallLeft : wallRight;
                        int k = 0; float bd = float.MaxValue, ks = 0f;
                        for (int i = 0; i < pts.Count; i++) { float ps = Route.Project(pts[i], out _); float d = Mathf.Abs(ps - s); if (d < bd) { bd = d; k = i; ks = ps; } }
                        Vector3 c = Route.PointAt(ks), o = pts[k] - c; o.y = 0f;
                        float wallD = o.magnitude;
                        float oldD = Mathf.Max(Route.HalfWidthAt(ks) - tune.wallMargin, tune.wallMinHalf);
                        float startD = Mathf.Min(oldD, wallD) - 2f;
                        float room = wallD - startD - 0.6f;
                        string name = $"grass_s{s:000}_{(sg < 0 ? "left" : "right")}";
                        Vector3 outDir = o.normalized;
                        Vector3 st = c + outDir * startD;
                        if (Physics.Raycast(st + Vector3.up * 50f, Vector3.down, out var gh, 200f, 1 << 8, QueryTriggerInteraction.Ignore)) st = gh.point;
                        Lulu.Teleport(st + Vector3.up * 0.05f, Quaternion.LookRotation(outDir).eulerAngles.y);
                        Lulu.mode = MoveMode.Walk;
                        Cam.yaw = Quaternion.LookRotation(outDir).eulerAngles.y; Cam.SnapBehind();
                        yield return new WaitForSeconds(0.5f);
                        drv.dir = outDir; drv.jog = true;
                        float y0 = Lulu.transform.position.y, minY = y0;
                        for (float t = 0f; t < 3f; t += Time.deltaTime) { minY = Mathf.Min(minY, Lulu.transform.position.y); yield return null; }
                        drv.dir = Vector3.zero;
                        float went = Vector3.Dot(Lulu.transform.position - st, outDir);
                        float need = 0.7f * Mathf.Min(room, 8f);
                        bool fell = minY < y0 - 8f || !InsideWalls(Lulu.transform.position);
                        bool ok = !fell && went >= need;
                        grassN++; if (!ok) grassBad++;
                        string line = $"{name}: the wall {wallD:0.0} m from the axis (the old line {oldD:0.0} m), he went {went:0.0} m out of {room:0.0} m of room -> {(fell ? "FELL OR OUT" : ok ? "free" : "BLOCKED")}";
                        sb.AppendLine(line); Debug.Log("[Lulu] walltest " + line);
                        yield return new WaitForEndOfFrame();
                        ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(dir, name + ".png"));
                        yield return null;
                    }
            sb.Insert(0, $"grasstest: {grassN} runs, {grassBad} blocked or fallen\n" + (wallWhy != "" ? "walls " + wallWhy + "\n" : "")
                         + (tune.floorSkirt >= 0.5f ? "floor skirt: " + (skirtWhy != "" ? skirtWhy : "none") + "\n" : ""));
            sb.Insert(0, $"walltest: {n} runs, {bad} through\n");
            System.IO.File.WriteAllText(System.IO.Path.Combine(dir, "walltest.txt"), sb.ToString());
            Debug.Log($"[Lulu] walltest done: {n} runs, {bad} through");
            yield return new WaitForSeconds(0.5f);
            Application.Quit();
        }

        /// <summary>
        /// (Roma 2026-12-01: "先做一个空气墙") A closed ring of invisible walls round the whole meadow, so that nowhere in
        /// chapter 1 can he walk out or fall off: along both sides of the route at its half width less unity.ch1.wallMargin,
        /// pulled further in wherever there is no floor under that line (floor_collider / tip_floor, a ray down: ground no
        /// more than wallDropTol below the route there) and wherever it would stand more than wallMeadowOut metres beyond
        /// the meadow's soft edge (AlpineFlora.EdgeAt: so the plants still go on past it); one across behind the start
        /// (s = route start + wallBackS) and one across the cliff tip, wallEndBack short of the drop (the big flower stays
        /// in reach). As the gorge's (SceneBuilder.Gorge Wall): BoxColliders on layer 2 (Ignore Raycast: the camera, the
        /// plants' rays onto layer 8, the story's ground rays all pass), each segment overlapping its neighbours, the
        /// inner face on the line. Made at the chapter's start, off when the leap starts, gone when the chapter hands over.
        /// unity.ch1.wallDebug 1 draws them (faint additive faces) to check where they stand in a screenshot.
        /// </summary>
        void BuildWalls()
        {
            DestroyWalls();
            if (tune.wallOn < 0.5f || Route == null) return;
            float t0 = Time.realtimeSinceStartup;
            Physics.SyncTransforms();                               // (the tip's floor was added this frame)
            var fl = director != null ? director.flora : null;
            walls = new GameObject("Chapter1Walls");
            walls.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (gameObject.scene.IsValid()) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(walls, gameObject.scene);
            Material dbg = null;
            if (tune.wallDebug > 0.5f && !CleanView.On) { dbg = new Material(Mats.AdditiveBase) { name = "WallDebug" }; dbg.color = new Color(0.9f, 0.15f, 0.1f, 1f); if (dbg.HasProperty("_Intensity")) dbg.SetFloat("_Intensity", 0.35f); }

            float sA = Route.s[0] + tune.wallBackS;
            float sB = FindEdge() - tune.wallEndBack;
            // (2026-12-01, night) floor under the grass past the floor collider's edge, so the walls' rays below reach it
            BuildFloorSkirt(sA, sB, fl);
            float step = Mathf.Max(tune.wallStep, 0.5f);
            var left = wallLeft; var right = wallRight;
            left.Clear(); right.Clear(); wallS.Clear(); wallA = sA; wallB = sB;
            int pulled = 0, meadowPulled = 0;
            for (float s = sA; ; s += step)
            {
                if (s > sB) s = sB;
                wallS.Add(s);
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    Vector3 p = WallPoint(s, sg, fl, ref pulled, ref meadowPulled);
                    (sg < 0 ? left : right).Add(p);
                }
                if (s >= sB) break;
            }
            // (Roma 2026-12-01, the same evening: "走在草地上都会撞到空气墙") the line above stands in the meadow, at the route's
            // half width; from there each point is walked outward to the foot of the rock (WallReach), so the grass he can
            // walk on is inside the wall. unity.ch1.wallOut 0 keeps the line above.
            wallWhy = "";
            if (tune.wallOut > 0f)
            {
                int[] why = new int[5];
                float gain = 0f, gainMax = 0f; int grassIn = 0;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    var pts = sg < 0 ? left : right;
                    var reach = new float[pts.Count];
                    for (int i = 0; i < pts.Count; i++)
                    {
                        float d0 = Vector3.Dot(pts[i] - Route.PointAt(wallS[i]), Route.RightAt(wallS[i])) * sg;
                        reach[i] = WallReach(wallS[i], sg, d0, fl, out int w);
                        why[w]++;
                    }
                    // a neighbour's shorter reach holds its neighbours back too (no teeth in the line, no pocket to walk into)
                    int win = Mathf.Max(0, Mathf.RoundToInt(tune.wallOutSmooth / step));
                    for (int i = 0; i < pts.Count; i++)
                    {
                        float d0 = Vector3.Dot(pts[i] - Route.PointAt(wallS[i]), Route.RightAt(wallS[i])) * sg;
                        float m = reach[i];
                        for (int k = Mathf.Max(0, i - win); k <= Mathf.Min(pts.Count - 1, i + win); k++)
                        {
                            float dk = Vector3.Dot(pts[k] - Route.PointAt(wallS[k]), Route.RightAt(wallS[k])) * sg;
                            m = Mathf.Min(m, d0 + Mathf.Max(0f, reach[k] - dk));       // (as much further out as the neighbour got)
                        }
                        if (m > d0 + 0.25f) pts[i] = GroundAt(wallS[i], sg * m);
                        gain += m - d0; gainMax = Mathf.Max(gainMax, m - d0);
                        if (fl != null) { float e = fl.EdgeAt(pts[i].x, pts[i].z); if (!float.IsInfinity(e) && e > tune.wallGrassIn) grassIn++; }
                    }
                }
                int nPts = left.Count + right.Count;
                wallWhy = $"moved out {gain / Mathf.Max(1, nPts):0.0} m on average (most {gainMax:0.0} m); stopped by: reach {why[0]}, no floor {why[1]}, slope {why[2]}, a drop {why[3]}, past the meadow's band {why[4]}; "
                          + $"grass check: {grassIn} of {nPts} wall points still stand more than {tune.wallGrassIn:0.#} m inside the meadow's soft edge";
            }
            // on the inside of the route's bends the offset line (60-90 m out) folds back over itself: stray segments and pockets
            // inside the meadow (run_20261201_ch1look1/wall). Keep only points whose own place along the route moves on.
            int folded = Unfold(left) + Unfold(right);
            // (2026-12-01 night, walltest s250_left: 2 m further out he got past the wall and fell 10 m) the floor is checked
            // under each point only; between two kept points the line may cross a hole or a lip. Every metre of every segment
            // must have floor under it and 0.7 m inside it, near the segment's own height; where not, its two ends step back
            // towards the route (1 m at a time) until it has.
            int guarded = 0;
            if (tune.wallOut > 0f && tune.wallGuard > 0.5f)
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    var pts = sg < 0 ? left : right;
                    for (int pass = 0; pass < 30; pass++)
                    {
                        bool moved = false;
                        for (int i = 0; i < pts.Count - 1; i++)
                        {
                            if (WallSegOk(pts[i], pts[i + 1])) continue;
                            for (int k = i; k <= i + 1; k++)
                            {
                                float ps = Route.Project(pts[k], out float side);
                                if (Mathf.Abs(side) <= tune.wallMinHalf + 1f) continue;
                                pts[k] = GroundAt(ps, side - Mathf.Sign(side) * 1f);
                                moved = true; guarded++;
                            }
                        }
                        if (!moved) break;
                    }
                }
            if (guarded > 0) wallWhy += $"; guard: {guarded} steps back where a segment had no floor under it";
            float th = Mathf.Max(tune.wallThick, 0.3f);
            int made = 0;
            // the sides: the inner face on the line (the box pushed out by half its thickness)
            for (int sg = -1; sg <= 1; sg += 2)
            {
                var pts = sg < 0 ? left : right;
                for (int i = 0; i < pts.Count - 1; i++)
                {
                    Vector3 a = pts[i], b = pts[i + 1];
                    Vector3 d = b - a; d.y = 0f;
                    if (d.sqrMagnitude < 1e-4f) continue;
                    Vector3 outN = new Vector3(d.z, 0f, -d.x).normalized * sg;     // (to the right of a->b, x the side: away from the route)
                    WallBox("side" + (sg < 0 ? "L" : "R") + i, a + outN * th * 0.5f, b + outN * th * 0.5f, th, dbg);
                    made++;
                }
            }
            // the two ends: across, from the left line's end to the right's (overlapping them)
            if (left.Count > 0 && right.Count > 0)
            {
                Vector3 fb = Route.TangentAt(sA), fe = Route.TangentAt(sB);
                WallBox("end_back", left[0] - fb * th * 0.5f, right[0] - fb * th * 0.5f, th, dbg);
                WallBox("end_tip", left[left.Count - 1] + fe * th * 0.5f, right[right.Count - 1] + fe * th * 0.5f, th, dbg);
                made += 2;
            }
            Debug.Log($"[Lulu] chapter 1: {made} invisible walls from s {sA:0.0} to {sB:0.0} (route {Route.Length:0.0}), {folded} points dropped where the line folded back, {pulled} points pulled in for want of floor, {meadowPulled} to keep near the meadow ({(fl != null && !float.IsInfinity(fl.EdgeAt(start.x, start.z)) ? "soft edge known" : "no meadow edge")}), {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");
            if (wallWhy != "") Debug.Log("[Lulu] chapter 1: walls " + wallWhy);
        }

        string wallWhy = "";

        // floor under every metre of a wall segment and 0.7 m inside it (towards the route), within 3 m of the segment's height
        bool WallSegOk(Vector3 a, Vector3 b)
        {
            Vector3 d = b - a; d.y = 0f;
            float len = d.magnitude;
            if (len < 0.01f) return true;
            int n = Mathf.Max(1, Mathf.CeilToInt(len));
            for (int j = 0; j <= n; j++)
            {
                Vector3 p = Vector3.Lerp(a, b, j / (float)n);
                Route.Project(p, out float side);
                Vector3 inw = Route.PointAt(Route.Project(p, out _)) - p; inw.y = 0f;
                Vector3 q = p + (inw.sqrMagnitude > 1e-4f ? inw.normalized * 0.7f : Vector3.zero);
                foreach (var x in new[] { p, q })
                {
                    if (!Physics.Raycast(new Vector3(x.x, p.y + 60f, x.z), Vector3.down, out var hit, 200f, 1 << 8, QueryTriggerInteraction.Ignore)) return false;
                    if (Mathf.Abs(hit.point.y - p.y) > 3f) return false;
                }
            }
            return true;
        }

        // ------------------------------------------------------------------ the floor's skirt (Roma 2026-12-01, night)
        GameObject skirt;
        Mesh skirtMesh;
        string skirtWhy = "";
        float skirtSEnd = float.NegativeInfinity;

        /// <summary>
        /// (Roma 2026-12-01: "走在草地上都会撞到空气墙") The floor collider (floor_collider.fbx) ends short of where the meadow
        /// is drawn: past it the grass and the band are placed on the height map (AlpineFlora.GroundHeight; DECISIONS_LOG 87),
        /// so he saw grass he could not walk on, and the wall (WallReach) stopped at the collider's edge. This lays a collider
        /// on that same height map under that grass: the floor layer (8), no renderer. A world grid of unity.ch1.floorSkirtGrid
        /// m over both sides of the route, from floorSkirtFrom m inside its half width out to half width + wallOut +
        /// floorSkirtPad, from the back wall to floorSkirtEndBack m short of the tip's wall (the tip and its cliff keep their
        /// own floors and the wall stays there). A cell is laid where the old floor (a ray down on layer 8, before) does not
        /// cover all four of its corners, plus floorSkirtSeam cells over the old floor along the seam; a corner on the old floor
        /// takes the old floor's height (the two meet without a step), the others the height map's. Not laid: ground lower than
        /// the route at that s by more than wallDropTol (the cliff's side), triangles steeper than floorSkirtMaxSlope (the
        /// rock; the band's plants stop at the same slope), off the height map. A single cell left out with floor on its four
        /// sides is filled (no pit to fall into). Made once, at the chapter's start, before the walls; the plants, placed by
        /// rays onto layer 8, then stand on it, at the height map's height as before. unity.ch1.floorSkirt 0: none (as before).
        /// </summary>
        void BuildFloorSkirt(float sA, float sB, AlpineFlora fl)
        {
            if (skirt != null || tune.floorSkirt < 0.5f || Route == null) return;
            skirtWhy = "";
            if (fl == null || !fl.EnsureHeight()) { skirtWhy = "none (no meadow height map)"; Debug.LogWarning("[Lulu] chapter 1: no floor skirt (no meadow height map)"); return; }
            float t0 = Time.realtimeSinceStartup;
            float g = Mathf.Clamp(tune.floorSkirtGrid, 0.5f, 8f);
            float outTo = Mathf.Max(0f, tune.wallOut) + Mathf.Max(0f, tune.floorSkirtPad);
            float inFrom = Mathf.Max(0f, tune.floorSkirtFrom);
            float sEnd = sB - Mathf.Max(0f, tune.floorSkirtEndBack);
            if (sEnd <= sA) { skirtWhy = "none (no route left before the tip)"; return; }

            // the box round the band (each band point lies between At(s, -w) and At(s, w)), inside the height map
            float x0 = float.MaxValue, x1 = float.MinValue, z0 = float.MaxValue, z1 = float.MinValue;
            for (float s = sA - g; ; s += 1f)
            {
                if (s > sEnd) s = sEnd;
                float w = Route.HalfWidthAt(s) + outTo + 2f * g;
                for (int sg = -1; sg <= 1; sg += 2)
                {
                    Vector3 q = Route.At(s, sg * w);
                    x0 = Mathf.Min(x0, q.x); x1 = Mathf.Max(x1, q.x); z0 = Mathf.Min(z0, q.z); z1 = Mathf.Max(z1, q.z);
                }
                if (s >= sEnd) break;
            }
            Vector4 mb = fl.maskBounds;
            x0 = Mathf.Max(x0, mb.x); x1 = Mathf.Min(x1, mb.y); z0 = Mathf.Max(z0, mb.z); z1 = Mathf.Min(z1, mb.w);
            if (x1 - x0 < 2f * g || z1 - z0 < 2f * g) { skirtWhy = "none (the band is off the height map)"; return; }
            x0 = Mathf.Ceil(x0 / g) * g; z0 = Mathf.Ceil(z0 / g) * g;          // (vertices on the grid's multiples, inside the map)
            int nx = Mathf.FloorToInt((x1 - x0) / g) + 1, nz = Mathf.FloorToInt((z1 - z0) / g) + 1;
            if ((long)nx * nz > 3000000L) { skirtWhy = $"none (grid {nx}x{nz} too big: raise floorSkirtGrid)"; Debug.LogWarning("[Lulu] chapter 1: floor skirt " + skirtWhy); return; }
            int cx = nx - 1, cz = nz - 1, C = cx * cz;
            Vector3 Pos(int vi, float vyAt) => new Vector3(x0 + (vi % nx) * g, vyAt, z0 + (vi / nx) * g);

            // 1) the band, swept in the route's own terms: s from the back wall to sEnd, d (each side) from half width -
            //    floorSkirtFrom to half width + wallOut + floorSkirtPad, points under half a cell apart; each world cell it
            //    passes is in, with the s (and the route's height there) of the sweep nearest the axis that reached it.
            //    (Projecting every cell of the box instead cost a full search of the route's 200 segments per cell.)
            var routeY = new float[C];
            var cellS = new float[C];
            var cellD = new float[C];
            var band = new bool[C];
            for (int c = 0; c < C; c++) cellD[c] = float.MaxValue;
            float sweep = g * 0.45f;
            int nBand = 0;
            for (int sg = -1; sg <= 1; sg += 2)
                for (float s = sA - g; ; )
                {
                    float half = Route.HalfWidthAt(s);
                    float dA = Mathf.Max(0f, half - inFrom), dB = half + outTo;
                    Vector3 o = Route.PointAt(s), r = Route.RightAt(s) * sg;
                    for (float d = dA; d <= dB + 1e-3f; d += sweep)
                    {
                        int ix = Mathf.FloorToInt((o.x + r.x * d - x0) / g), iz = Mathf.FloorToInt((o.z + r.z * d - z0) / g);
                        if (ix < 0 || iz < 0 || ix >= cx || iz >= cz) continue;
                        int c = iz * cx + ix;
                        if (!band[c]) { band[c] = true; nBand++; }
                        if (d < cellD[c]) { cellD[c] = d; cellS[c] = s; routeY[c] = o.y; }
                    }
                    if (s >= sEnd) break;
                    // the next s: the outer edge moves on no more than `sweep` (on a bend's outside it runs faster than s)
                    Vector3 e0 = o + r * dB, e1 = Route.At(s + sweep, sg * dB);
                    float run = Mathf.Sqrt((e1.x - e0.x) * (e1.x - e0.x) + (e1.z - e0.z) * (e1.z - e0.z));
                    float ds = run > sweep ? sweep * sweep / run : sweep;
                    s = Mathf.Min(s + Mathf.Max(ds, 0.02f), sEnd);
                }
            // (a cell the sweep slipped past, with band on its four sides, is in too)
            {
                var add = new System.Collections.Generic.List<int>();
                for (int c = 0; c < C; c++)
                {
                    if (band[c]) continue;
                    int ix = c % cx, iz = c / cx;
                    if (ix == 0 || iz == 0 || ix == cx - 1 || iz == cz - 1) continue;
                    if (band[c - 1] && band[c + 1] && band[c - cx] && band[c + cx]) add.Add(c);
                }
                foreach (int c in add) { band[c] = true; nBand++; cellS[c] = cellS[c - 1]; routeY[c] = routeY[c - 1]; }
            }
            if (nBand == 0) { skirtWhy = "none (no cell in the band)"; return; }
            var vNeed = new bool[nx * nz];
            for (int c = 0; c < C; c++)
            {
                if (!band[c]) continue;
                int v00 = (c / cx) * nx + (c % cx);
                vNeed[v00] = vNeed[v00 + 1] = vNeed[v00 + nx] = vNeed[v00 + nx + 1] = true;
            }

            // 2) the corners: the old floor's height where a ray down on layer 8 finds one (before the skirt exists), else the
            //    height map's (the very function the plants used there)
            var vList = new System.Collections.Generic.List<int>(nBand + nx + nz);
            for (int v = 0; v < vNeed.Length; v++) if (vNeed[v]) vList.Add(v);
            int nv = vList.Count;
            var vy = new float[nx * nz];
            var vFlag = new byte[nx * nz];                                   // 0 no ground, 1 the height map, 2 the old floor
            var cmds = new Unity.Collections.NativeArray<RaycastCommand>(nv, Unity.Collections.Allocator.TempJob);
            var hits = new Unity.Collections.NativeArray<RaycastHit>(nv, Unity.Collections.Allocator.TempJob);
            try
            {
                var qp = new QueryParameters(1 << 8, false, QueryTriggerInteraction.Ignore, false);
                for (int i = 0; i < nv; i++) cmds[i] = new RaycastCommand(Pos(vList[i], 1500f), Vector3.down, qp, 3000f);
                RaycastCommand.ScheduleBatch(cmds, hits, 256, 1).Complete();
                for (int i = 0; i < nv; i++)
                {
                    int v = vList[i];
                    var h = hits[i];
                    if (h.collider != null) { vy[v] = h.point.y; vFlag[v] = 2; }
                    else
                    {
                        Vector3 q = Pos(v, 0f);
                        if (fl.GroundHeight(q.x, q.z, out float y)) { vy[v] = y; vFlag[v] = 1; }
                    }
                }
            }
            finally { cmds.Dispose(); hits.Dispose(); }

            // 3) which cells: off the old floor (not all four corners on it), not below the route, not too steep
            var allH = new bool[C]; var old = new bool[C]; var shapeOk = new bool[C]; var lay = new bool[C];
            float minNy = Mathf.Cos(Mathf.Clamp(tune.floorSkirtMaxSlope, 5f, 89f) * Mathf.Deg2Rad);
            int nLay = 0, nDrop = 0, nSteep = 0, nNoGround = 0, nOld = 0;
            for (int c = 0; c < C; c++)
            {
                if (!band[c]) continue;
                int v00 = (c / cx) * nx + (c % cx), v10 = v00 + 1, v01 = v00 + nx, v11 = v01 + 1;
                old[c] = vFlag[v00] == 2 && vFlag[v10] == 2 && vFlag[v01] == 2 && vFlag[v11] == 2;
                if (old[c]) nOld++;
                if (vFlag[v00] == 0 || vFlag[v10] == 0 || vFlag[v01] == 0 || vFlag[v11] == 0) { if (!old[c]) nNoGround++; continue; }
                allH[c] = true;
                Vector3 a = Pos(v00, vy[v00]), b = Pos(v01, vy[v01]), cc = Pos(v11, vy[v11]), d = Pos(v10, vy[v10]);
                bool dropOk = Mathf.Min(Mathf.Min(a.y, b.y), Mathf.Min(cc.y, d.y)) >= routeY[c] - tune.wallDropTol;
                // (a, b, cc) and (a, cc, d): wound so their normals face up
                bool slopeOk = Vector3.Cross(b - a, cc - a).normalized.y >= minNy && Vector3.Cross(cc - a, d - a).normalized.y >= minNy;
                shapeOk[c] = dropOk && slopeOk;
                if (old[c]) continue;
                if (!dropOk) nDrop++;
                else if (!slopeOk) nSteep++;
                else { lay[c] = true; nLay++; }
            }
            // 4) a single cell left out (steep, low) with floor on all four sides: filled, so there is no pit in the floor
            var fill = new System.Collections.Generic.List<int>();
            for (int c = 0; c < C; c++)
            {
                if (!band[c] || !allH[c] || lay[c] || old[c]) continue;
                int ix = c % cx, iz = c / cx;
                if (ix == 0 || iz == 0 || ix == cx - 1 || iz == cz - 1) continue;
                int l = c - 1, r = c + 1, dn = c - cx, up = c + cx;
                if ((lay[l] || old[l]) && (lay[r] || old[r]) && (lay[dn] || old[dn]) && (lay[up] || old[up])) fill.Add(c);
            }
            foreach (int c in fill) lay[c] = true;
            // 5) the seam: floorSkirtSeam cells over the old floor next to a laid cell (no gap where the old floor's ragged
            //    edge runs between two rays); their corners are on the old floor, so the two coincide there
            int seamR = Mathf.Clamp(Mathf.RoundToInt(tune.floorSkirtSeam), 0, 4);
            var seam = new System.Collections.Generic.List<int>();
            if (seamR > 0)
                for (int c = 0; c < C; c++)
                {
                    if (!band[c] || !old[c] || !shapeOk[c]) continue;
                    int ix = c % cx, iz = c / cx;
                    bool near = false;
                    for (int dz = -seamR; dz <= seamR && !near; dz++)
                        for (int dx = -seamR; dx <= seamR; dx++)
                        {
                            int jx = ix + dx, jz = iz + dz;
                            if (jx < 0 || jz < 0 || jx >= cx || jz >= cz) continue;
                            int k = jz * cx + jx;
                            if (lay[k] && !old[k]) { near = true; break; }
                        }
                    if (near) seam.Add(c);
                }
            foreach (int c in seam) lay[c] = true;

            // 6) the mesh: two triangles a laid cell, corners shared
            var vIdx = new int[nx * nz];
            for (int i = 0; i < vIdx.Length; i++) vIdx[i] = -1;
            var verts = new System.Collections.Generic.List<Vector3>();
            var tris = new System.Collections.Generic.List<int>();
            int Vert(int vi) { if (vIdx[vi] < 0) { vIdx[vi] = verts.Count; verts.Add(Pos(vi, vy[vi])); } return vIdx[vi]; }
            float sLo = float.MaxValue, sHi = float.MinValue;
            for (int c = 0; c < C; c++)
            {
                if (!lay[c]) continue;
                int v00 = (c / cx) * nx + (c % cx);
                int a = Vert(v00), b = Vert(v00 + nx), cc = Vert(v00 + nx + 1), d = Vert(v00 + 1);
                tris.Add(a); tris.Add(b); tris.Add(cc);
                tris.Add(a); tris.Add(cc); tris.Add(d);
                if (!old[c]) { sLo = Mathf.Min(sLo, cellS[c]); sHi = Mathf.Max(sHi, cellS[c]); }
            }
            skirtSEnd = sEnd;
            string counts = $"{nLay} cells beside the old floor, {seam.Count} over its edge, {fill.Count} holes filled; not laid: {nDrop} more than {tune.wallDropTol:0.#} m below the route, {nSteep} steeper than {tune.floorSkirtMaxSlope:0.#} deg, {nNoGround} off the height map; {nOld} band cells on the old floor";
            if (tris.Count == 0)
            {
                skirtWhy = "none laid (" + counts + ")";
                Debug.Log("[Lulu] chapter 1: floor skirt " + skirtWhy);
                return;
            }
            skirtMesh = new Mesh { name = "floor_skirt", indexFormat = verts.Count > 65000 ? UnityEngine.Rendering.IndexFormat.UInt32 : UnityEngine.Rendering.IndexFormat.UInt16 };
            skirtMesh.SetVertices(verts);
            skirtMesh.SetTriangles(tris, 0);
            skirtMesh.RecalculateBounds();
            skirt = new GameObject("FloorSkirt (height map)") { layer = 8 };
            skirt.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            if (gameObject.scene.IsValid()) UnityEngine.SceneManagement.SceneManager.MoveGameObjectToScene(skirt, gameObject.scene);
            skirt.AddComponent<MeshCollider>().sharedMesh = skirtMesh;
            Physics.SyncTransforms();
            skirtWhy = $"{tris.Count / 3} triangles, s {sLo:0} to {sHi:0} (asked {sA:0} to {sEnd:0}), grid {g:0.##} m: {counts}";
            Debug.Log($"[Lulu] chapter 1: the floor's skirt, {skirtWhy}; {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");
        }

        void DestroyFloorSkirt()
        {
            if (skirt != null) Destroy(skirt);
            if (skirtMesh != null) Destroy(skirtMesh);
            skirt = null; skirtMesh = null;
        }

        // (with the skirt) why there is no floor at p: off the height map or past the skirt's end 1 (no floor), lower than the
        // route there by more than wallDropTol 3 (a drop), else 2 (too steep for the skirt: the rock). Without it always 1.
        int NoFloorWhy(Vector3 p, float s, float routeY, AlpineFlora fl)
        {
            if (skirt == null || fl == null || s > skirtSEnd) return 1;
            if (!fl.GroundHeight(p.x, p.z, out float y)) return 1;
            return y < routeY - tune.wallDropTol ? 3 : 2;
        }

        // floor under a point: ground (layer 8) not more than wallDropTol under the route's height at that s
        bool WallFloor(Vector3 p, float routeY, out RaycastHit hit) =>
            Physics.Raycast(p + Vector3.up * 150f, Vector3.down, out hit, 400f, 1 << 8, QueryTriggerInteraction.Ignore) && hit.point.y >= routeY - tune.wallDropTol;

        /// <summary>How far from the route's axis (m, on side sg) the wall may stand at s, walking outward from d0 (where the old
        /// rule put it) half a metre at a time, at most to half width + wallOut. It stops before the first step where: there is
        /// no floor (or none wallFloorSafe further out: the collider's edge is a hole), the ground is steeper than wallMaxSlope
        /// over the last 1.5 m (the foot of the rock, or the lip of a drop), or it is more than wallMeadowOut beyond the meadow's
        /// soft edge (the end of the plants' band). why: 0 the full reach, 1 no floor, 2 slope, 3 a drop, 4 past the band.</summary>
        float WallReach(float s, int sg, float d0, AlpineFlora fl, out int why)
        {
            why = 0;
            float routeY = Route.PointAt(s).y;
            float max = Route.HalfWidthAt(s) + tune.wallOut;
            float tan = Mathf.Tan(Mathf.Clamp(tune.wallMaxSlope, 5f, 80f) * Mathf.Deg2Rad);
            float good = d0;
            if (!WallFloor(Route.At(s, sg * d0), routeY, out var h0)) { why = 1; return d0; }
            var ys = new System.Collections.Generic.List<float> { h0.point.y };
            for (float d = d0 + 0.5f; d <= max; d += 0.5f)
            {
                Vector3 p = Route.At(s, sg * d);
                if (!Physics.Raycast(p + Vector3.up * 150f, Vector3.down, out var hit, 400f, 1 << 8, QueryTriggerInteraction.Ignore)) { why = NoFloorWhy(p, s, routeY, fl); break; }
                if (hit.point.y < routeY - tune.wallDropTol) { why = 3; break; }
                Vector3 pSafe = Route.At(s, sg * (d + tune.wallFloorSafe));
                if (!WallFloor(pSafe, routeY - 1000f, out _)) { why = NoFloorWhy(pSafe, s, routeY, fl); break; }
                ys.Add(hit.point.y);
                float back = ys[Mathf.Max(0, ys.Count - 4)];                    // (the ground 1.5 m nearer the route)
                float run = 0.5f * Mathf.Min(3, ys.Count - 1);
                if (Mathf.Abs(hit.point.y - back) > tan * run || hit.normal.y < Mathf.Cos((tune.wallMaxSlope + 15f) * Mathf.Deg2Rad)) { why = hit.point.y < back ? 3 : 2; break; }
                if (fl != null && tune.wallMeadowOut < 999f && fl.EdgeAt(p.x, p.z) < -tune.wallMeadowOut) { why = 4; break; }
                good = d;
            }
            return Mathf.Max(d0, good - tune.wallOutBack);
        }

        // drops the points of one side's line that go back along the route (projected s not past the last kept one's), and those
        // whose segment would cross the kept line's last segment; the first and last stay. Returns how many were dropped.
        int Unfold(System.Collections.Generic.List<Vector3> pts)
        {
            if (pts.Count < 3) return 0;
            var keep = new System.Collections.Generic.List<Vector3> { pts[0] };
            int hint = -1;
            float lastS = Route.Project(pts[0], out _, ref hint);
            for (int i = 1; i < pts.Count - 1; i++)
            {
                float s = Route.Project(pts[i], out _, ref hint);
                if (s <= lastS + 0.05f) continue;
                if (keep.Count >= 2 && Crosses(keep[keep.Count - 2], keep[keep.Count - 1], keep[keep.Count - 1], pts[i])) continue;
                keep.Add(pts[i]); lastS = s;
            }
            keep.Add(pts[pts.Count - 1]);
            int dropped = pts.Count - keep.Count;
            pts.Clear(); pts.AddRange(keep);
            return dropped;
        }

        // whether segment c-d turns back sharply over a-b (more than ~150 deg between them)
        static bool Crosses(Vector3 a, Vector3 b, Vector3 c, Vector3 d)
        {
            Vector3 u = b - a, v = d - c; u.y = 0f; v.y = 0f;
            if (u.sqrMagnitude < 1e-4f || v.sqrMagnitude < 1e-4f) return false;
            return Vector3.Dot(u.normalized, v.normalized) < -0.85f;
        }

        // where the wall stands at s on side sg: half width - margin, pulled in (0.5 m at a time, not under wallMinHalf) while
        // there is no floor there or it is too far beyond the meadow; on the floor's height
        Vector3 WallPoint(float s, int sg, AlpineFlora fl, ref int pulled, ref int meadowPulled)
        {
            float d = Mathf.Max(Route.HalfWidthAt(s) - tune.wallMargin, tune.wallMinHalf);
            float routeY = Route.PointAt(s).y;
            bool wasPulled = false, wasMeadow = false;
            Vector3 best = Route.At(s, sg * d);
            for (; d >= tune.wallMinHalf; d -= 0.5f)
            {
                Vector3 p = Route.At(s, sg * d);
                bool floor = Physics.Raycast(p + Vector3.up * 150f, Vector3.down, out var hit, 400f, 1 << 8, QueryTriggerInteraction.Ignore)
                             && hit.point.y >= routeY - tune.wallDropTol && hit.normal.y >= 0.3f;
                if (!floor) { wasPulled = true; continue; }
                if (fl != null && tune.wallMeadowOut < 999f && fl.EdgeAt(p.x, p.z) < -tune.wallMeadowOut) { wasMeadow = true; best = hit.point; continue; }
                best = hit.point;
                break;
            }
            if (d < tune.wallMinHalf) best = GroundAt(s, sg * tune.wallMinHalf);
            if (wasPulled) pulled++;
            if (wasMeadow) meadowPulled++;
            return best;
        }

        void WallBox(string name, Vector3 a, Vector3 b, float thick, Material dbg)
        {
            var go = new GameObject(name) { layer = 2 };
            go.transform.SetParent(walls.transform, false);
            Vector3 d = b - a; d.y = 0f;
            float baseY = Mathf.Min(a.y, b.y) - tune.wallBelow;
            float h = Mathf.Max(tune.wallHeight, Mathf.Abs(a.y - b.y) + tune.wallBelow + 4f);
            go.transform.position = new Vector3((a.x + b.x) * 0.5f, baseY + h * 0.5f, (a.z + b.z) * 0.5f);
            go.transform.rotation = d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d) : Quaternion.identity;
            var size = new Vector3(thick, h, d.magnitude + tune.wallOverlap);
            go.AddComponent<BoxCollider>().size = size;
            if (dbg != null)
            {
                var vis = GameObject.CreatePrimitive(PrimitiveType.Cube);
                DestroyImmediate(vis.GetComponent<Collider>());
                vis.name = "debug"; vis.layer = 2;
                vis.transform.SetParent(go.transform, false);
                vis.transform.localScale = new Vector3(thick, Mathf.Min(h, tune.wallDebugHeight * 2f), size.z);
                vis.transform.localPosition = new Vector3(0f, -h * 0.5f + tune.wallBelow, 0f);      // centred on the ground line: the face where he stops
                var r = vis.GetComponent<Renderer>();
                r.sharedMaterial = dbg; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false;
            }
        }

        void DestroyWalls()
        {
            if (walls != null) Destroy(walls);
            walls = null;
        }

        void OnDestroy() { DestroyWalls(); DestroyFloorSkirt(); }

        /// <summary>(Roma 2026-11-25: the game shows which keys) The moment control is his: the four keys over Lulu, pressing
        /// one after the other, until he has walked for a moment. Once.</summary>
        IEnumerator MoveHint()
        {
            var hint = ClickPrompt.Create(Lulu.transform, Vector3.up * tune.moveHintUp);
            hint.label = "WASD";
            yield return Wait(tune.moveHintAfter);
            hint.show = true;
            float moved = 0f;
            while (moved < tune.moveHintWalk)
            {
                if (LuluInput.Move.sqrMagnitude > 0.1f) moved += Time.deltaTime;
                yield return null;
            }
            hint.show = false;
            Destroy(hint.gameObject, 1f);
        }

        /// <summary>(Eva 2026-11-23) Waits by the big flower: within reach, a small white dot on it; a left click starts the leap.</summary>
        IEnumerator WaitForFlowerClick()
        {
            if (parasol == null)
            {
                float endS = Route != null ? Route.Length - tune.endBefore : float.MaxValue;
                yield return new WaitUntil(() => LuluS(out _) >= endS && !Cal.Busy);
                yield break;
            }
            Vector3 head = Vector3.up * 1.2f;
            var rends = parasol.GetComponentsInChildren<Renderer>();
            if (rends.Length > 0) { var b = rends[0].bounds; foreach (var r in rends) b.Encapsulate(r.bounds); head = new Vector3(0f, b.max.y - parasol.position.y - b.extents.y * 0.25f, 0f); }
            var prompt = ClickPrompt.Create(parasol, head);
            prompt.label = "LMB · Pick the Flower";
            prompt.maxAlpha = 0.8f;
            prompt.lockText = "Collect every sound here to fly on";      // (all the UI in English: Eva 2026-11-30)
            float shown = 0f;
            float autoS = Route != null ? Route.Length - tune.endBefore - 6f : float.MaxValue;
            while (true)
            {
                Vector3 d = parasol.position - Lulu.transform.position; d.y = 0f;
                bool near = d.magnitude < tune.clickReach && !Cal.Busy && LuluInput.Live;
                // (Eva 2026-11-30) the meadow's sounds first: until all of them are collected the key is faint and still, with a
                // line and a dot for each (filled = collected); then the key as before, and a click jumps
                var garden = SoundGarden.I;
                int have = 0, need = 0;
                if (garden != null) have = garden.CollectedIn("s1", out need);
                bool open = need == 0 || have >= need;
                prompt.locked = !open; prompt.have = have; prompt.need = need;
                // (2026-11-24) the autopilot cannot click (as at the boat): in the end zone, or by the flower, is enough for it
                if (Autopilot.I != null && !Cal.Busy && (near || LuluS(out _) >= autoS)) break;
                prompt.show = near;
                shown = near ? shown + Time.deltaTime : 0f;
                if (shown < 0.4f) { yield return null; continue; }      // (a click only once the dot has been seen: not the one that started Play)
                // (the left button straight from the mouse as well: LuluInput's frame can miss a quick click)
                var mouse = UnityEngine.InputSystem.Mouse.current;
                if (near && open && (LuluInput.LmbDown || (mouse != null && mouse.leftButton.wasPressedThisFrame))) break;
                yield return null;
            }
            prompt.show = false;
            Destroy(prompt.gameObject, 1f);
        }

        /// <summary>(test: -ch1-end) The meadow is skipped: he stands at the end of the route, the chapter's state as at its end, the leap.</summary>
        IEnumerator EndTest()
        {
            PostFX.I.FadeFromBlack(0.5f);
            if (director != null) director.nearFadeOff = false;
            float L = Route != null ? Route.Length : 0f;
            Vector3 at = GroundAt(L - tune.endBefore - 1f, 0f, 0.05f);
            Vector3 tan = Route != null ? Route.TangentAt(L) : Vector3.forward;
            // (Eva 2026-11-23) right by the big flower (2 m short of it, facing it): the click is the first thing to try
            if (parasol != null)
            {
                Vector3 f = Flat(tan).normalized, sd = new Vector3(f.z, 0f, -f.x);
                Vector3 near = parasol.position - f * 1.3f + sd * 0.8f;     // beside it, a step short: the flower in view next to him
                if (Physics.Raycast(near + Vector3.up * 3f, Vector3.down, out var nh, 8f, 1 << 8, QueryTriggerInteraction.Ignore)) { near.y = nh.point.y + 0.05f; at = near; }
            }
            Lulu.Teleport(at, Quaternion.LookRotation(Flat(tan)).eulerAngles.y);
            Cam.SnapBehind();
            Cam.pitch = 28f;                      // looking down onto him, the flower and the drop beyond (the grass is tall)
            Lulu.mode = MoveMode.Walk;
            LuluInput.Blocked = false;
            hum.collected = true;
            if (Swarm.First == null) Swarm.AddOrange(at + Vector3.up, OrangeMode.Trail, true);
            Debug.Log("[Lulu] chapter 1: -ch1-end, at the end of the route " + at);
            yield return WaitForFlowerClick();
            yield return Leap();
        }

        // +1 or -1: which side of the way off the tip is open air (fewer floor hits below it), for the camera
        static float OpenSide(Vector3 lip, Vector3 side)
        {
            int Hits(float sgn)
            {
                int n = 0;
                for (int k = 1; k <= 4; k++)
                    if (Physics.Raycast(lip + side * sgn * (k * 2.5f) + Vector3.up * 5f, Vector3.down, 60f, 1 << 8, QueryTriggerInteraction.Ignore)) n++;
                return n;
            }
            return Hits(-1f) < Hits(1f) ? -1f : 1f;
        }

        /// <summary>Plays a state of Lulu's Animator if it has it (the coming descent animation), else nothing.</summary>
        void PlayAnim(string state)
        {
            var anim = Lulu.GetComponentInChildren<Animator>();
            int h = Animator.StringToHash(state);
            if (anim != null && anim.runtimeAnimatorController != null && anim.HasState(0, h)) { anim.CrossFade(h, 0.3f); Debug.Log("[Lulu] chapter 1: animator " + state); }
            else Debug.Log("[Lulu] chapter 1: no animator state " + state + " yet (placeholder pose)");
        }

        /// <summary>What chapter 1 hands to the next scene when the clouds cover the screen: Lulu, the flower he holds
        /// (kept, not destroyed: the next scene lets them land in the stream, the flower sinking with him), and how
        /// fast they were coming down. Set just before OnEnteredClouds.</summary>
        public class DescentState { public Transform lulu; public Transform parasol; public GlideFlower flower; public Vector3 velocity; public CloudVeil veil; }
        public static DescentState DescentHandoff;
        /// <summary>The clouds cover the screen (see OnEnteredClouds).</summary>
        protected virtual void EnteredClouds()
        {
            Debug.Log("[Lulu] chapter 1: entered the clouds");
            OnEnteredClouds?.Invoke();
            if (UseTemporaryHandover) StartCoroutine(TemporaryLanding());
            else StartCoroutine(ToStream());
        }

        /// <summary>
        /// (2026-11-22, Roma: the meadow leads straight to the stream; Docs/RIVER_PORT_PLAN.md §11.16) While the clouds cover the screen:
        /// the stream's space is loaded, the meadow gives the world back and is hidden, and the stream takes over: it puts him (the same
        /// Lulu, the same glide flower in his hand, Glide_Loop still playing) over the drop stretch, clears the clouds and lets him down
        /// into the water (Chapter3River.BeginFromClouds, its Fall()). It unloads this space itself when it starts.
        /// </summary>
        IEnumerator ToStream()
        {
            Done = true;
            DestroyWalls();
            if (CalibrationManager.FocusPoseOverride == (System.Func<CamPose?>)FocusPose) CalibrationManager.FocusPoseOverride = null;
            var next = FindAnyObjectByType<Chapter3River>();
            while (next == null) { G.streamer.Load(SpaceStreamer.River); yield return null; next = FindAnyObjectByType<Chapter3River>(); }
            yield return null; yield return null;                    // (its RiverLife / RiverLight Start)
            if (bloom != null) bloom.active = false;
            if (director != null) director.Release(true);           // the meadow hidden, TimeOfDay and the globals back
            if (windDir != null) LuluAudio.SetVolume(windDir, 0.2f);
            Jumping = false;
            Debug.Log("[Lulu] chapter 1: behind the clouds, the stream takes over");
            next.BeginFromClouds(DescentHandoff);
        }

        /// <summary>
        /// TEMPORARY (Roma 2026-11-21, until the landing is made): while the clouds cover the screen, chapter 2 is
        /// loaded, Lulu is put at its entrance, the meadow is hidden (the library stands where the cliff is: z 354-476,
        /// y 8), the old TimeOfDay, the globals and the Boot tower come back, and the clouds clear over ~1.5 s.
        /// This is a relocation hidden in the clouds, against CLAUDE.md §4 "no teleport"; Roma knows and accepts it
        /// for now. Remove it (UseTemporaryHandover = false) when the landing plugs into OnEnteredClouds.
        /// </summary>
        IEnumerator TemporaryLanding()
        {
            Done = true;
            DestroyWalls();
            Jumping = false;
            if (CalibrationManager.FocusPoseOverride == (System.Func<CamPose?>)FocusPose) CalibrationManager.FocusPoseOverride = null;
            var next = FindAnyObjectByType<Chapter2Library>();
            while (next == null) { G.streamer.Load(SpaceStreamer.Library); yield return null; next = FindAnyObjectByType<Chapter2Library>(); }
            if (bloom != null) bloom.active = false;
            if (director != null) director.Release(true);           // the meadow hidden, TimeOfDay and the globals back
            G.timeOfDay.SetGoal(tune.handoverTime, true);
            // the flower is put away (hidden, kept: DescentHandoff still points at it), his hands down
            if (parasol != null) parasol.gameObject.SetActive(false);
            Body.pose = HandPose.Down;
            Vector3 from = Lulu.transform.position;
            if (glideFlower != null) glideFlower.Hide();           // (HANDOFF §7: out of the glide)
            var la = Lulu.GetComponentInChildren<Animator>();
            if (la != null) la.CrossFade("Stand", 0.2f);
            Lulu.Teleport(next.entrance, next.JumpInYaw);
            Vector3 delta = next.entrance - from;
            // the queue comes with him (they were falling after him)
            foreach (var c in Swarm.columns) for (int i = 0; i < c.pos.Count; i++) c.pos[i] += delta;
            foreach (var o in Swarm.oranges) { o.pos += delta; o.target += delta; }
            if (Swarm.First != null) Swarm.First.mode = OrangeMode.Trail;
            Lulu.mode = MoveMode.Walk;
            Cam.ClearOverride(0f);
            Cam.SnapBehind();
            if (windDir != null) LuluAudio.SetVolume(windDir, 0.2f);
            yield return Wait(tune.veilHold);
            LuluInput.Blocked = false;
            Cal.allowSessions = true;
            G.soundBookAllowed = true;
            next.Begin();
            if (veil != null) veil.Clear(tune.veilOut);
        }

        void Update()
        {
            if (!Running || Done) return;
            // (the time of day: AlpineDirector, by how far down the route he has come; it never goes back)
            var first = Swarm.First;
            if (guiding && first != null)
            {
                // fly ~4 m ahead along the route, blink, wait for him, then on; in the gully it just waits
                bool inGully = gully != null && gully.Inside;
                if (!inGully && Vector3.Distance(Flat(Lulu.transform.position), Flat(guidePoint)) < 2.5f)
                {
                    guidePoint = NextGuidePoint();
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

    /// <summary>(test, -ch1-walltest) Holds the keys for him: a world direction turned into camera-relative WASD, after
    /// LuluInput's poll (-1000) and before his controller reads it.</summary>
    [DefaultExecutionOrder(-900)]
    public class WallTestDriver : MonoBehaviour
    {
        public Vector3 dir;
        public bool jog;
        void Update()
        {
            if (dir.sqrMagnitude < 1e-4f) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 f = cam.transform.forward; f.y = 0f; f.Normalize();
            Vector3 r = cam.transform.right; r.y = 0f; r.Normalize();
            var m = new Vector2(Vector3.Dot(dir, r), Vector3.Dot(dir, f));
            LuluInput.Move = m.sqrMagnitude > 1e-4f ? m.normalized : Vector2.zero;
            LuluInput.Jog = jog;
        }
    }

    /// <summary>
    /// Chapter 1's numbers in one table (Docs/ALPINE_UNITY.md, 接入第一章). Every field can be overridden as
    /// unity.ch1.&lt;field name&gt; (alpine_scene.json or -alpine-tune). Places (s, side) are read when the scene is
    /// built (SceneBuilder.BuildWasteland); the rest when chapter 1 starts.
    /// </summary>
    [System.Serializable]
    public class Ch1Params
    {
        [Header("Places (s = m along the route, side = m to its right)")]
        public float startS = 12f;
        public float grassBack = 15f;          // the opening's first look: the grass this far behind the start
        public float openingBack = 16f;        // the opening's lens: this far behind the start, low in the grass
        public float openingSide = 0.3f;
        public float humS = 45f, humSide = 1.5f;
        public float orangeS = 46f, orangeSide = 6.5f;
        public float gullyS = 30f, gullySide = -28f, gullyLength = 30f, gullyWidth = 20f, gullyHeight = 30f;
        public float shrubS = 30f, shrubSide = -30f;
        public float stoneS = 20f, stoneSide = -22f;
        public float crestS = 300f;
        [Header("The meadow round the places")]
        public float humClearR = 3f, humClearGrass = 0.35f;     // no flowers, short grass round the crack
        public float gullyFlowerKeep = 0.3f;                    // fewer flowers in the gully
        [Header("The opening")]
        public float openingShot = 17f, openingAfter = 4f, openingWalkTo = 40f, openingStep = 4f;
        [Header("The wind and the fluff ball")]
        public float windRise = 3f, sandWind = 0f;
        public float fluffLost = 14f, fluffMargin = 4f, fluffRollAway = 60f, fluffFade = 2f;
        [Header("The calibration close-up")]
        public float focusDist = 2.4f, focusUp = 0.55f, focusAim = 0.6f, focusFov = 42f;   // m from the line palm-sound, up; where between them it looks; fov
        [Header("The guide")]
        public float guideSideK = 0.5f;
        [Header("The crest")]
        public float crestBack = 9f, crestUp = 3.5f, crestIn = 2.5f, crestHold = 4f, crestOut = 3f;
        [Header("The end: the big flower and the slow descent")]
        public float edgeSearch = 30f;         // how far past the route's end to look for the drop (m)
        public float endBefore = 4f;           // the end zone: s >= the route's length - this
        public float parasolBefore = 2f;       // the big flower stands this far short of the edge, on the route's line
        public float parasolClearR = 3f;       // no other flowers round it
        public float parasolStem = 1.7f, parasolHead = 1.05f;  // its stem's length, its head's width (m; built into the prefab)
        public float parasolFaceTilt = 15f;    // the head tipped from straight up toward the back-right (deg; built into the prefab)
        public float parasolStand = 0.55f;     // he stops this far from it
        public float parasolBeat = 0.8f, parasolLook = 0.9f;   // a beat; looking up at it (s)
        public float grabTime = 0.6f;          // from the ground into his hands (s)
        public float gripX = 0f, gripY = 0.85f, gripZ = 0.2f;  // the grip (ParasolGrip) under Lulu's root (m)
        public float gripAlongStem = 0.55f;    // where on the stem he holds it (m above its foot: its lower third)
        public float holdTilt = 18f;           // the stem leans forward this much (deg): he hangs under it, the flower up ahead
        public float descentSpeed = 2.2f, descentForward = 1f, descentEase = 1.2f;   // m/s down, m/s on; s to settle
        public float swayPeriod = 3f, swayAmp = 0.4f, swayLean = 8f;                // s, m, deg
        public float descentCamBack = 4.5f, descentCamUp = 6f, descentCamFollow = 1.6f;      // behind him as he steps off: m back, m up (over the mound's top); how fast it follows
        public float stepCamDist = 5f, stepCamUp = 1.8f, stepCamHold = 1.2f;   // stepping off: out beyond the edge at his front side, m away, m over the edge's ground; s after he has left it
        public float topCamBlend = 2f, topCamBack = 2.5f, topCamUp = 4.5f, topCamPitch = 50f, topCamTurn = 6f;   // then above and behind him: s to get there, m back, m up, deg down, deg/s round him
        public float descentCamOut = 8f, descentCamOutUp = 2f;                              // then beside him on the open side: m out, m up
        public float descentCamSwingFrom = 1f, descentCamSwing = 2.5f, descentCamRound = 8f; // after s of the descent, over s out; then over s round to his front side
        public float fallMax = 40f;
        public float flowerMeadowR = 14f;       // (Eva 2026-11-23) the meadow grows this far round the big flower
        public float clickReach = 3.5f;
        // (2026-11-25) the WASD keys when control is first his: how high over Lulu's feet (m), how long after control (s),
        // and how long he has to have walked before they go (s)
        public float moveHintUp = 1.35f, moveHintAfter = 0.8f, moveHintWalk = 1.2f;
        public float tipMeadowR = 16f, tipMeadowBack = 40f;   // the meadow over the whole mound: discs this big, back along the route this far
        public float tipMeadowDown = 2.5f;     // planted grass not more than this below the mound's top there (not down the cliff)        // the white dot shows (and a left click works) within this of the flower (m)
        public float glideCamDist = 3.4f, glideCamUp = 0.6f, glideCamLookUp = 1.25f, glideCamAhead = 3f, glideCamYaw = 35f, glideCamFov = 48f, glideCamFollow = 10f;
        public float glideCamSwing = 150f, glideCamSwingFrom = 1.0f, glideCamSwingTime = 5f, glideCamDistOut = 6.5f;   // after the take-off: round by his left to his face by this (deg), starting s after; it ends as the clouds close
        public float glideCamUpFront = -0.3f, glideCamLookUpFront = 1.7f;   // at his front: a little under him, looking up   // the jump's camera
        public float parasolRuntimeBefore = 1.0f;   // (2026-11-22) at the chapter's start the big flower is moved this far short of the drop (0 = as built)
        public float cloudTop = -85f, veilAbove = 6f, veilIn = 1.5f, veilHold = 0.6f, veilOut = 1.5f;
        [Header("The invisible wall round the meadow (Roma 2026-12-01)")]
        public float wallOn = 1f;              // 0 = no wall
        public float wallMargin = 1.5f;        // in from the route's walkable half width (m)
        public float wallMinHalf = 3f;         // never nearer the route's axis than this (m)
        public float wallDropTol = 10f;         // "floor" under the line: ground (layer 8) at most this far below the route there (m)
        public float wallMeadowOut = 10f;      // at most this far beyond the meadow's soft edge (m; 999 = no such limit)
        public float wallStep = 2f;            // one segment per this much of the route (m)
        public float wallHeight = 40f, wallBelow = 6f, wallThick = 1.2f, wallOverlap = 1f;   // m: tall, reaching under the ground, thick, longer than its gap
        public float wallBackS = 0f;           // the back wall across the route at its first point + this (m along it)
        public float wallEndBack = 0.3f;       // the tip's wall this far short of the drop (FindEdge; the big flower is parasolRuntimeBefore short of it)
        // (Roma 2026-12-01, evening: the wall stood in the grass) from that line each point is walked outward to the rock's foot
        public float wallOut = 30f;            // at most this far beyond the route's half width (m); 0 = the old line, in the meadow
        public float wallMaxSlope = 33f;       // the wall stops where the ground gets steeper than this over 1.5 m (deg): the rock's foot, a lip
        public float wallFloorSafe = 2.5f;     // ... and where there is no floor this much further out (m): the collider's edge is a hole
        public float wallOutBack = 1.5f;       // ... and stands this far short of where it stopped (m)
        public float wallOutSmooth = 4f;       // a point is held back by a neighbour within this far along the route that got less far (m)
        public float wallGuard = 1f;           // 1: a segment with a hole or a lip under it steps back towards the route until it has floor
        public float wallGrassIn = 1f;        // (the log's grass check) a wall point this far inside the meadow's soft edge counts as "in the grass" (m)
        public float wallDebug = 0f;           // 1: drawn, faint red, wallDebugHeight m up and down from the ground line
        public float wallDebugHeight = 1.5f;
        [Header("The floor's skirt: walkable ground under the grass past floor_collider (2026-12-01, night)")]
        public float floorSkirt = 1f;          // 1: laid at the chapter's start (before the walls); 0: none, exactly as before
        public float floorSkirtGrid = 2f;      // its grid's cell (m). Smaller = closer to the height map, more triangles and ms
        public float floorSkirtFrom = 25f;     // it starts this far inside the route's half width (m): nearer the axis the old floor is left alone
        public float floorSkirtPad = 4f;       // ... and reaches out to half width + wallOut + this (m; > wallFloorSafe, the wall's look-ahead)
        public float floorSkirtMaxSlope = 40f; // no skirt on triangles steeper than this (deg): the rock (keep <= unity.flora.edge_slope_max, 40)
        public float floorSkirtSeam = 1f;      // cells of skirt laid over the old floor along the seam (0..4; their corners take its height)
        public float floorSkirtEndBack = 20f;  // none in the last this many metres of the route before the tip's wall (the tip, its cliff)
        [Header("TEMPORARY hand-over")]
        public float handoverTime = 0.22f;     // the old TimeOfDay's hour at chapter 2's door

        /// <summary>The fluff ball's way (x m right, y m ahead of him along the route): across from the front left,
        /// then back and forth ahead.</summary>
        public static readonly Vector2[] FluffPath = { new Vector2(-12, 9), new Vector2(6, 15), new Vector2(15, 26), new Vector2(2, 36), new Vector2(-14, 30), new Vector2(-6, 16) };

        /// <summary>unity.ch1.&lt;field&gt; from the alpine parameters, where given.</summary>
        public void Load(AlpineParams P)
        {
            if (P == null) return;
            foreach (var f in typeof(Ch1Params).GetFields(BindingFlags.Public | BindingFlags.Instance))
            {
                string key = "unity.ch1." + f.Name;
                if (f.FieldType == typeof(float) && P.Has(key)) f.SetValue(this, P.F(key, (float)f.GetValue(this)));
            }
        }
    }
}
