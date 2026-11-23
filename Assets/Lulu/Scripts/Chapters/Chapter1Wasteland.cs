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
            // (test: -ch1-end) straight to the cliff tip, in front of the big flower
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-ch1-end") >= 0) { yield return EndTest(); yield break; }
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

            // ---- the first wind of the game; the fluff ball ----
            if (windStill != null) LuluAudio.SetVolume(windStill, 0.15f);
            windDir = LuluAudio.Loop(Synth.WindLoop(true), null, 0.55f, Bus.World, false);
            // (the old wasteland's gust of sand: off by default here; unity.ch1.sandWind 1 brings it back if a
            // SandWind is in the scene)
            if (tune.sandWind > 0.5f && SandWind.I != null) SandWind.I.Blow();
            StartCoroutine(Tween(tune.windRise, u => Wind.Strength = u));     // the grass and the flowers move for the first time
            yield return SendFluff();
            float lostTimer = 0f;
            while (!tumbleweed.collected)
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
            yield return new WaitUntil(() => crest.Entered);
            StartCoroutine(CrestShot());

            // ---- on to the cliff tip: the jump (Roma 2026-11-21) ----
            float endS = Route != null ? Route.Length - tune.endBefore : float.MaxValue;
            yield return new WaitUntil(() => LuluS(out _) >= endS && !Cal.Busy);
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
            G.GetComponent<GameUI>().ShowTitle("LULU", 1.5f, 4f, 1.5f);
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
            float L = Route != null ? Route.Length : 0f;
            Vector3 tan = Route != null ? Route.TangentAt(L) : Vector3.forward;
            Vector3 side = new Vector3(tan.z, 0f, -tan.x);
            float edgeS = FindEdge();
            Vector3 lip = GroundAt(edgeS, 0f);
            Debug.Log($"[Lulu] chapter 1: the edge at s {edgeS:0.0} (route ends at {L:0.0})");

            // ---- to the flower ----
            EndBeat = "approach";
            Vector3 flowerAt = parasol != null ? parasol.position : GroundAt(edgeS - 2f, 0f);
            Vector3 toFlower = Flat(flowerAt - Lulu.transform.position);
            Vector3 dir = toFlower.sqrMagnitude > 0.01f ? toFlower.normalized : tan;
            Lulu.WalkTo(flowerAt - dir * tune.parasolStand, Lulu.walkSpeed);
            yield return WaitUntilOr(() => Lulu.ScriptedArrived, 15f);
            Lulu.mode = MoveMode.Locked;
            // a beat; he looks up at it (no head-look on the body yet: he turns to it and his hands come up a little)
            for (float t = 0f; t < tune.parasolBeat; t += Time.deltaTime) { Lulu.FaceTowards(flowerAt, Time.deltaTime * 5f); yield return null; }
            Body.pose = HandPose.Raised;
            yield return Wait(tune.parasolLook);

            // ---- he pulls it out of the ground; it goes into his hands, held a little over his head ----
            EndBeat = "grab";
            PlayAnim("Parasol_Grab");
            var grip = new GameObject("ParasolGrip").transform;      // plug-in point b): later his hand bone
            grip.SetParent(Lulu.transform, false);
            grip.localPosition = new Vector3(tune.gripX, tune.gripY, tune.gripZ);
            grip.localRotation = Quaternion.Euler(tune.holdTilt, 0f, 0f);
            if (parasol != null)
            {
                Body.pose = HandPose.Reach;
                Vector3 p0 = parasol.position; Quaternion r0 = parasol.rotation;
                for (float t = 0f; t < tune.grabTime; t += Time.deltaTime)
                {
                    float e = Mathf.SmoothStep(0f, 1f, t / tune.grabTime);
                    Vector3 p1 = grip.TransformPoint(new Vector3(0f, -tune.gripAlongStem, 0f));
                    parasol.SetPositionAndRotation(Vector3.Lerp(p0, p1, e), Quaternion.Slerp(r0, grip.rotation, e));
                    Body.reachTarget = grip.position;
                    yield return null;
                }
                parasol.SetParent(grip, true);
                parasol.localPosition = new Vector3(0f, -tune.gripAlongStem, 0f);
                parasol.localRotation = Quaternion.identity;
            }
            Body.pose = HandPose.Raised;
            yield return Wait(0.3f);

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
            // three beats (2026-11-21, third round): behind him to the flower (the follow camera); then out beyond the
            // edge, at his front side, looking back at him stepping off the grass's edge with the flower; ~1 s after he
            // has left it, over 2 s to above and a little behind him, looking ahead and down ~50 degrees: the open
            // flower seen from above in the middle, him under it, the cloud sea all round, the peaks at the top; it
            // goes down with him, turning round him very slowly
            Vector3 stepCam = lip + (tan + outward).normalized * tune.stepCamDist + Vector3.up * tune.stepCamUp;
            Vector3 camPos = Cam.FinalPose.pos;
            Vector3 clearOut = Vector3.zero; bool cleared = false;
            descentT = -1f;
            Cam.SetOverride(() =>
            {
                Vector3 lp = Lulu.transform.position;
                var stepPose = CamPose.LookAt(stepCam, lp + Vector3.up * 0.7f, Cam.FinalPose.fov);
                float k = Mathf.SmoothStep(0f, 1f, (descentT - tune.stepCamHold) / Mathf.Max(tune.topCamBlend, 0.1f));
                if (k <= 0f) { camPos = stepCam; return stepPose; }
                float turn = Mathf.Max(0f, descentT - tune.stepCamHold) * tune.topCamTurn;
                Vector3 dir = Quaternion.Euler(0f, turn * openSide, 0f) * tan;
                Vector3 want = lp - dir * tune.topCamBack + Vector3.up * tune.topCamUp;
                // never into the cliff he has left: if the way from him to the camera hits rock, go out to the open side
                if (!cleared)
                {
                    cleared = true;
                    for (int i = 0; i < 4 && Physics.Linecast(lp + Vector3.up, want + clearOut, 1 << 8, QueryTriggerInteraction.Ignore); i++) clearOut += outward * 2f;
                }
                want += clearOut;
                camPos = Vector3.Lerp(camPos, want, 1f - Mathf.Exp(-Time.deltaTime * tune.descentCamFollow * 2f));
                Vector3 r = Vector3.Cross(Vector3.up, dir).normalized;
                Vector3 fwd = Quaternion.AngleAxis(tune.topCamPitch, r) * dir;
                var top = new CamPose(camPos, Quaternion.LookRotation(fwd), Cam.FinalPose.fov);
                return CamPose.Lerp(stepPose, top, k);
            }, 1.0f);
            var jump = GlidePath.Load("Glide_Jump_root_path");
            float tJ = jump.Duration;                                 // 4.767 s; take-off at GlideTakeoff
            Vector3 vEnd = new Vector3(0f, -1.0f, 1.2f);              // the speed the jump ends on (m/s, his space)
            Vector3 vWant = new Vector3(0f, -tune.descentSpeed, tune.descentForward);
            Vector3 drift = Vector3.zero;
            Vector3 p = j0;
            if (veil == null) { veil = new GameObject("CloudVeil").AddComponent<CloudVeil>(); Persist.Keep(veil.gameObject); }   // (in the Boot: the stream clears it after the meadow has gone)
            veil.Setup(director);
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
            Vector3 at = GroundAt(edgeS - tune.parasolRuntimeBefore, 0f) - Vector3.up * 0.03f;
            Debug.Log($"[Lulu] chapter 1: the big flower moved from {parasol.position} to {at} ({tune.parasolRuntimeBefore} m short of the drop at s {edgeS:0.0})");
            parasol.position = at;
        }

        /// <summary>(test: -ch1-end) The meadow is skipped: he stands at the end of the route, the chapter's state as at its end, the leap.</summary>
        IEnumerator EndTest()
        {
            PostFX.I.FadeFromBlack(0.5f);
            if (director != null) director.nearFadeOff = false;
            float L = Route != null ? Route.Length : 0f;
            Vector3 at = GroundAt(L - tune.endBefore - 1f, 0f, 0.05f);
            Vector3 tan = Route != null ? Route.TangentAt(L) : Vector3.forward;
            Lulu.Teleport(at, Quaternion.LookRotation(Flat(tan)).eulerAngles.y);
            Cam.SnapBehind();
            Lulu.mode = MoveMode.Walk;
            LuluInput.Blocked = false;
            hum.collected = true;
            if (Swarm.First == null) Swarm.AddOrange(at + Vector3.up, OrangeMode.Trail, true);
            Debug.Log("[Lulu] chapter 1: -ch1-end, at the end of the route " + at);
            yield return Wait(1.5f);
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
        public float parasolRuntimeBefore = 1.0f;   // (2026-11-22) at the chapter's start the big flower is moved this far short of the drop (0 = as built)
        public float cloudTop = -85f, veilAbove = 6f, veilIn = 1.5f, veilHold = 0.6f, veilOut = 1.5f;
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
