using System.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 二 · 溪流 · 落水 (Docs/source/Lulu_Final_Narrative.md 〔S01〕–〔S05〕; Docs/RIVER_PORT_PLAN.md §11.13): the greybox of the
    /// fall into the stream, playable, every number in the -river-tune file (fall.*). For now only behind the test switch
    /// -river-fall (without it the chapter starts on the dock exactly as before).
    ///   S01 he hangs under the glide flower (Glide_Loop + GlideFlower) and drifts down into the gap over the drop stretch;
    ///   S02 his feet touch the water: he lets go, the flower stays floating, he goes under (the camera follows him under);
    ///   S03 he sinks 2–3 m and hangs; the flower soaks, sinks past his face to the bed; the camera is drawn to it;
    ///   S04 hook only: FlowerBelow (the orange fireflies come out of the flower later);
    ///   E02–E04 hook only: UnderBoat (the first memory under the boat later);
    ///   S05 he swims (WASD, camera-relative, LuluInput) up to the boat; within fall.board_dist of its side he is put into
    ///   it (a tween) and sits: then the river chapter goes on as before.
    /// The animations are placeholders; the colleague's moves plug in by state name (PlayRiverAnim), see AnimHooks.
    /// </summary>
    public partial class Chapter3River
    {
        /// <summary>The colleague's animator states, by beat; until they exist the fallback plays (Animator.HasState).</summary>
        public static class AnimHooks
        {
            public const string Drift = "Glide_Loop";      // S01 hanging under the flower (Eva's, there now)
            public const string Enter = "Water_Enter";      // S02 feet in, letting go of the flower
            public const string Hang = "Water_Hang";        // S03 sinking, then hanging in the water, head turning after the flower
            public const string Swim = "Water_Swim";        // S05 swimming (any direction)
            public const string Board = "Boat_Climb";       // S05 reaching for the gunwale, climbing in, sitting
        }

        public static bool FallMode => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-river-fall") >= 0;
        /// <summary>The fall is under way (until he sits in the boat). The autopilot leaves the driving to AutoSwim().</summary>
        public bool FallActive { get; private set; }
        public string FallBeat { get; private set; } = "";
        public static event System.Action<Vector3> FlowerBelow, UnderBoat;

        static float FS(string n) => RiverLight.Static(n)[0];
        static Vector3 Face => RiverCourse.Tangent(RiverCourse.DropAt);
        float fallHeight => FS("fall.height");

        /// <summary>Where he starts: over the drop point by fall.height, back along the stream so that he comes down on it.</summary>
        Vector3 FallStart() => FallStartAt(FS("fall.height"));
        Vector3 FallStartAt(float h)
        {
            float t = h / Mathf.Max(FS("fall.descent"), 0.05f);
            return RiverCourse.DropPoint + Vector3.up * (RiverCourse.WaterTop - RiverCourse.WaterY + h) - Face * (t * FS("fall.forward"));
        }

        /// <summary>(§11.16) What chapter 1 handed over behind the clouds (the same Lulu, his glide flower, how fast, the clouds); null =
        /// a test start (-river-fall) or the dock.</summary>
        public static Chapter1Wasteland.DescentState FromClouds;

        /// <summary>(§11.16, the game's way: the meadow straight to the stream) Called by chapter 1 while the clouds cover the screen:
        /// he is put over the drop stretch at fall.height_from_clouds (the queue and the oranges with him), and the chapter begins with
        /// the fall. The flower in his hand and Glide_Loop go on as they were; Fall() clears the clouds.</summary>
        public void BeginFromClouds(Chapter1Wasteland.DescentState d)
        {
            FromClouds = d ?? new Chapter1Wasteland.DescentState();
            Vector3 from = Lulu.transform.position;
            Vector3 to = FallStartAt(FS("fall.height_from_clouds"));
            Lulu.Attach(null, MoveMode.Locked);
            Lulu.Place(to, Quaternion.LookRotation(Face));
            Vector3 delta = to - from;
            foreach (var c in Swarm.columns) for (int i = 0; i < c.pos.Count; i++) c.pos[i] += delta;
            foreach (var o in Swarm.oranges) { o.pos += delta; o.target += delta; }
            G.timeOfDay.SetGoal(0.32f, true);
            // chapter 1 blocked everything for its leap (the library hand-over gave it back at the door): given back here
            LuluInput.Blocked = false; Cal.allowSessions = true; G.soundBookAllowed = true;
            Debug.Log($"[Lulu] river fall: from the clouds, put at {to} (was {from}, coming down at {FromClouds.velocity})");
            Begin();
        }

        void PlayRiverAnim(string state, string fallback, float fade = 0.3f)
        {
            var anim = Lulu.GetComponentInChildren<Animator>();
            if (anim == null || anim.runtimeAnimatorController == null) return;
            int h = Animator.StringToHash(state);
            if (anim.HasState(0, h)) { anim.CrossFade(h, fade); Debug.Log("[Lulu] river fall: animator " + state); return; }
            Debug.Log($"[Lulu] river fall: no animator state {state} yet ({fallback} instead)");
            if (fallback != null && anim.HasState(0, Animator.StringToHash(fallback))) anim.CrossFade(fallback, fade);
        }

        void Beat(string name)
        {
            FallBeat = name;
            Debug.Log("[Lulu] river fall: " + name);
            if (Autopilot.I != null) Autopilot.I.BeatShot("fall_" + name);
        }
        /// <summary>A screenshot for the autopilot without changing FallBeat (for things running beside the main beat).</summary>
        void BeatShotOnly(string name)
        {
            Debug.Log("[Lulu] river fall: " + name);
            if (Autopilot.I != null) Autopilot.I.BeatShot("fall_" + name);
        }
        bool swimming;

        Vector3 swimVel; Vector3? autoTarget; bool underBoatHit;

        /// <summary>The autopilot's swim (-river-fall runs): towards the boat's side, rising to it; it steers the camera too.</summary>
        public Vector2? AutoSwim()
        {
            if (!FallActive || !swimming) return null;
            // (§11.14) the autopilot waits for the oranges to gather under the boat: they show the way
            if (!firefliesGathered && gatherAt < 0f) return Vector2.zero;
            if (!firefliesGathered && Time.time < gatherAt + 1.5f) return Vector2.zero;
            // under the boat first (the memory's hook), then up to its side
            autoTarget = underBoatHit ? BoardPoint() : boat.transform.position + Vector3.down * 1.8f;
            Vector3 d = autoTarget.Value - Lulu.transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) Cam.yaw = Mathf.LerpAngle(Cam.yaw, Quaternion.LookRotation(d).eulerAngles.y, Time.deltaTime * 3f);
            return new Vector2(0f, 1f);
        }

        IEnumerator ClearClouds(CloudVeil veil)
        {
            yield return new WaitForSeconds(FS("fall.cloud_hold"));
            veil.Clear(FS("fall.cloud_clear"));
            Debug.Log("[Lulu] river fall: the clouds part");
        }

        Vector3 BoardPoint() => boat.transform.position + boat.transform.right * (0.65f + FS("fall.board_dist") * 0.6f) + Vector3.down * 1.0f;

        IEnumerator Fall()
        {
            FallActive = true;
            float top = RiverCourse.WaterTop;
            var clouds = FromClouds;
            // (test entry only) the one "Hold RMB · Listen" is not this beat's: counted as shown. In the game it has been shown in the
            // meadow (the first sound) before he gets here
            if (clouds == null) CalibrationManager.HintShown = true;
            int uwFrames = 0; float uwTime = 0f;
            firefliesGathered = false; gatherAt = -1f; swimming = false;
            HideOranges();                       // (§11.14) they come out of the flower
            // the boat waits on the drop stretch, ahead of where he comes down
            float bz = RiverCourse.DropAt + FS("fall.boat_ahead");
            // (§11.17) fall.boat_side / boat_turn: where it lies in the look-up picture (the Blender frame: swung 40 degrees, to the right)
            Vector3 btan = RiverCourse.Tangent(bz), bright = new Vector3(btan.z, 0f, -btan.x);
            boat.transform.SetPositionAndRotation(new Vector3(RiverCourse.CenterX(bz), boat.transform.position.y, bz) + bright * FS("fall.boat_side"),
                Quaternion.LookRotation(btan) * Quaternion.Euler(0f, FS("fall.boat_turn"), 0f));
            if (Dog != null) Dog.mode = DogMode.Ride;
            // the water's sheet has a collider (walkable from the dock): the camera would bump on it going under
            var waterCol = waterSheet != null ? waterSheet.GetComponent<Collider>() : null;
            if (waterCol != null) waterCol.enabled = false;

            // ---- S01: hanging under the flower, drifting down into the gap
            Lulu.Attach(null, MoveMode.Locked);
            Body.pose = HandPose.Down; Body.crouch = 0f; Body.sitting = false;
            Quaternion face = Quaternion.LookRotation(Face);
            GlideFlower flower;
            Vector3 p;
            if (clouds != null && clouds.flower != null)
            {
                // the same flower, Glide_Loop still playing: nothing is started again
                flower = clouds.flower;
                p = Lulu.transform.position;
            }
            else
            {
                flower = GlideFlower.Attach(Body.root != null ? Body.root : Lulu.transform, Lulu.GetComponentInChildren<Animator>());
                PlayRiverAnim(AnimHooks.Drift, "Stand");
                if (flower != null) flower.Play(AnimHooks.Drift, 0.3f);
                p = clouds != null ? Lulu.transform.position : FallStart();
                Lulu.Place(p, face);
            }
            if (clouds != null) Cam.ClearOverride(0f);            // (chapter 1's descent camera; the clouds still cover the screen)
            Cam.SetProfile(new CamProfile { distance = FS("fall.cam_dist"), shoulder = 0f, pivotHeight = 1.2f, pitch = FS("fall.cam_pitch"), fov = 50f, minPitch = -60f, maxPitch = 75f }, 0f);
            Cam.SnapBehind();
            float descent = FS("fall.descent"), fwd = FS("fall.forward");
            Vector3 vWant = face * Vector3.forward * fwd + Vector3.down * descent;
            Vector3 v0 = clouds != null && clouds.velocity.sqrMagnitude > 0.0001f ? clouds.velocity : vWant;
            float blend = Mathf.Max(FS("fall.from_clouds_blend"), 0.01f);
            // the clouds part (chapter 1's veil, kept in the Boot)
            float clearAt = -1f; bool outShot = false;
            if (clouds != null && clouds.veil != null) StartCoroutine(ClearClouds(clouds.veil));
            bool shot = false;
            for (float t = 0f; p.y > top; t += Time.deltaTime)
            {
                Vector3 v = clouds != null ? Vector3.Lerp(v0, vWant, Mathf.SmoothStep(0f, 1f, t / blend)) : vWant;
                // (§11.22) he comes down on the drop point whatever speed he was handed: coming out of the clouds faster than
                // fall.descent he touched the water short of it, and the look-up camera (placed from where he goes in) sat among
                // the pool's stems: thick dark stems across the picture. The way along is set by the time left to the water.
                {
                    float tLeft = (p.y - top) / Mathf.Max(-v.y, 0.05f);
                    Vector3 need = RiverCourse.DropPoint - p; need.y = 0f;
                    Vector3 hv = Vector3.ClampMagnitude(need / Mathf.Max(tLeft, 0.25f), 3f);
                    v = new Vector3(hv.x, v.y, hv.z);
                }
                p += v * Time.deltaTime;
                Lulu.Place(new Vector3(p.x, Mathf.Max(p.y, top), p.z), face);
                if (clouds != null && clouds.veil != null)
                {
                    if (clearAt < 0f && clouds.veil.Amount < 0.999f) clearAt = Time.time;
                    if (!outShot && clouds.veil.Amount < 0.35f) { outShot = true; BeatShotOnly("out_of_clouds"); }
                }
                if (!shot && t > 1.5f + (clouds != null ? FS("fall.cloud_hold") + FS("fall.cloud_clear") : 0f)) { shot = true; Beat("fall"); }
                yield return null;
            }
            if (clouds != null) Debug.Log($"[Lulu] river fall: out of the clouds to the water {(clearAt > 0f ? Time.time - clearAt : -1f):0.0} s (game time)");

            // ---- S02: feet in; he lets go; the flower stays on the water
            Beat("enter");
            PlayRiverAnim(AnimHooks.Enter, "Stand");
            Transform loose = flower != null ? flower.Release() : null;
            Vector3 flowerAt = loose != null ? loose.position : p + Vector3.up * 1.5f;
            Quaternion flowerRot = loose != null ? loose.rotation : Quaternion.identity;
            heartAt = loose;
            if (loose != null) StartCoroutine(HeartGlow());       // (§11.23) the heart, until he is aboard
            if (loose != null) { var ft = RiverLight.Static("fall.flower_tint"); flower.Underwater(FS("fall.flower_through"), new Color(ft[0], ft[1], ft[2]).linear); if (flower.Heart != null) heartAt = flower.Heart; }
            float bloomDeg = FS("fall.flower_bloom"), bloomT = Mathf.Max(FS("fall.flower_bloom_time"), 0.1f);
            Cam.SetProfile(new CamProfile { distance = FS("fall.swim_cam_dist"), shoulder = 0.2f, pivotHeight = 0.3f, pitch = FS("fall.swim_cam_pitch"), fov = 48f, minPitch = -70f, maxPitch = 60f }, 1.5f);

            // ---- S03: he sinks 2–3 m and hangs; the flower floats, soaks, sinks past him to the bed
            float sink = FS("fall.sink"), sinkT = Mathf.Max(FS("fall.sink_time"), 0.1f);
            Vector3 p0 = new Vector3(p.x, top, p.z);
            // (§11.17, Roma 2026-11-22: 到水中的时候摄像头自动进入参考图那样的视角) from down by the bed, up at the bright opening,
            // the boat's bottom and the stems against it; he sinks into the frame. Held until he starts to swim.
            bool upCam = FS("fall.up_k") > 0.5f;
            if (upCam)
            {
                Vector3 fw = face * Vector3.forward, rt = face * Vector3.right;
                Vector3 hang = p0 + Vector3.down * sink;
                Vector3 camAt = hang + Vector3.down * FS("fall.up_down") - fw * FS("fall.up_back") + rt * FS("fall.up_side");
                camAt.y = Mathf.Max(camAt.y, RiverCourse.GroundHeight(camAt.x, camAt.z) + 0.45f);
                // fall.up_pitch > 0: aimed by angles like the Blender frame's camera (scene_underwater.py UNDER_PITCH / UNDER_YAW);
                // 0: looking at the point fall.up_ahead in front of where he went in, on the water's top
                Vector3 lookAt = p0 + fw * FS("fall.up_ahead");
                float upPitch = FS("fall.up_pitch");
                if (upPitch > 0f) lookAt = camAt + face * Quaternion.Euler(-upPitch, FS("fall.up_yaw"), 0f) * Vector3.forward * 10f;
                float upFov = FS("fall.up_fov");
                Cam.SetOverride(() => CamPose.LookAt(camAt, lookAt, upFov), FS("fall.up_in"));
            }
            PlayRiverAnim(AnimHooks.Hang, "Stand");
            float floatT = FS("fall.flower_float"), fSink = FS("fall.flower_sink");
            float flowerBed = RiverCourse.GroundHeight(flowerAt.x, flowerAt.z) + 0.3f;
            bool sank = false, below = false, swimStarted = false;
            float t3 = 0f;
            Vector3 lp = p0;
            while (!swimStarted)
            {
                float dt = Time.deltaTime; t3 += dt;
                if (Camera.main != null && Camera.main.transform.position.y < top - 0.1f) { uwFrames++; uwTime += Time.unscaledDeltaTime; }
                float u = Mathf.Clamp01(t3 / sinkT);
                lp = p0 + Vector3.down * (sink * (1f - (1f - u) * (1f - u)));
                lp.y += Mathf.Sin(t3 * 1.3f) * 0.04f * u;
                Lulu.Place(lp, face * Quaternion.Euler(Mathf.Sin(t3 * 0.7f) * 4f * u, 0f, 0f));
                if (!sank && u >= 1f) { sank = true; Beat("sink"); if (Autopilot.I != null && RiverLife.Current != null) RiverLife.Current.LogHanging(Camera.main); }   // (§11.24, test runs: anything left hanging in view)
                // the flower: on the water a while, then sinking, a little drift and tilt, past his face
                if (loose != null)
                {
                    if (t3 > floatT) flowerAt.y = Mathf.Max(flowerBed, flowerAt.y - fSink * dt);
                    // it opens as it soaks and sinks (S03)
                    flower.Bloom(bloomDeg * Mathf.SmoothStep(0f, 1f, (t3 - floatT * 0.5f) / bloomT));
                    flowerAt += (lp + face * Vector3.forward * 0.6f - flowerAt).WithY(0f) * (0.25f * dt);
                    loose.SetPositionAndRotation(flowerAt, flowerRot * Quaternion.Euler(Mathf.Min(t3, 8f) * 6f, t3 * 8f, 0f));
                    flower.PetalLight(FS("fall.flower_petal_len"));
                    // the camera is drawn to it as it passes (S03)
                    Vector3 toF = flowerAt - lp; toF.y = 0f;
                    if (toF.sqrMagnitude > 0.01f && Mathf.Abs(flowerAt.y - (lp.y + 0.8f)) < 2.5f)
                        Cam.yaw = Mathf.LerpAngle(Cam.yaw, Quaternion.LookRotation(toF).eulerAngles.y, dt * FS("fall.flower_pull"));
                    if (!below && flowerAt.y < lp.y) { below = true; Beat("flower"); FlowerBelow?.Invoke(flowerAt); StartCoroutine(FireflyBirth(flowerAt)); Debug.Log("[Lulu] river fall: hook S04 (orange fireflies out of the flower) at " + flowerAt); }
                }
                else if (!below && t3 > sinkT + 2f) { below = true; Beat("flower"); FlowerBelow?.Invoke(lp); StartCoroutine(FireflyBirth(lp + Vector3.down * 0.6f)); }
                // he can swim from when he has stopped (and the flower has passed, or a while after)
                bool input = LuluInput.Live && LuluInput.Move.sqrMagnitude > 0.04f;
                // (§11.23: the autopilot waits for the fireflies to leave for the boat, so the look-up camera sees them come out)
                if (sank && ((below && (input || (Autopilot.I != null && gatherAt > 0f))) || (input && t3 > sinkT + 6f) || t3 > sinkT + 40f)) swimStarted = true;
                yield return null;
            }

            // ---- S05 (first half): swimming to the boat
            if (upCam) Cam.ClearOverride(FS("fall.up_out"));
            Beat("swim");
            swimming = true;
            PlayRiverAnim(AnimHooks.Swim, "Stand");
            swimVel = Vector3.zero;
            bool underBoat = false; underBoatHit = false; float underT = 0f;
            float speed = FS("fall.swim_speed"), accel = FS("fall.swim_accel"), buoy = FS("fall.buoyancy"), boardD = FS("fall.board_dist");
            Quaternion bodyRot = face;
            float ts = 0f;
            while (true)
            {
                float dt = Time.deltaTime; ts += dt;
                if (Camera.main != null && Camera.main.transform.position.y < top - 0.1f) { uwFrames++; uwTime += Time.unscaledDeltaTime; }
                // (§11.23) the flower sinks on to the bed while he swims
                if (loose != null && flowerAt.y > flowerBed) { flowerAt.y = Mathf.Max(flowerBed, flowerAt.y - fSink * dt); loose.position = flowerAt; flower.PetalLight(FS("fall.flower_petal_len")); }
                Vector3 want = Vector3.zero;
                Vector2 m = LuluInput.Live ? LuluInput.Move : Vector2.zero;
                var ct = Camera.main != null ? Camera.main.transform : Cam.transform;
                want = (ct.forward * m.y + ct.right * m.x);
                if (want.sqrMagnitude > 1f) want.Normalize();
                want *= speed;
                if (autoTarget.HasValue && Autopilot.I != null)
                {
                    // the autopilot also rises and sinks to its target (the player does it with the camera's pitch)
                    Vector3 d = autoTarget.Value - lp;
                    want = d.normalized * speed;
                }
                want.y += buoy * (1f - Mathf.Clamp01(want.magnitude / Mathf.Max(speed, 0.01f)));
                swimVel = Vector3.Lerp(swimVel, want, 1f - Mathf.Exp(-accel * dt));
                lp += swimVel * dt;
                // soft bounds: not into the bed, head under the top unless boarding, not far off the drop stretch, not into the banks
                float bed = RiverCourse.GroundHeight(lp.x, lp.z) + 0.35f;
                if (lp.y < bed) { lp.y = Mathf.Lerp(lp.y, bed, 1f - Mathf.Exp(-8f * dt)); swimVel.y = Mathf.Max(swimVel.y, 0f); }
                float ceil = top - 1.0f;
                if (lp.y > ceil) { lp.y = Mathf.Lerp(lp.y, ceil, 1f - Mathf.Exp(-6f * dt)); swimVel.y = Mathf.Min(swimVel.y, 0f); }
                float z0 = RiverCourse.DropZ0 - 6f, z1 = RiverCourse.DropZ1 + 10f;
                if (lp.z < z0) lp.z = Mathf.Lerp(lp.z, z0, 1f - Mathf.Exp(-3f * dt));
                if (lp.z > z1) lp.z = Mathf.Lerp(lp.z, z1, 1f - Mathf.Exp(-3f * dt));
                float acr = RiverCourse.Across(lp), room = RiverCourse.SideWidth(lp.z, acr < 0f ? -1 : 1) - 0.4f;
                if (Mathf.Abs(acr) > room)
                {
                    Vector3 tan = RiverCourse.Tangent(lp.z), right = new Vector3(tan.z, 0f, -tan.x);
                    lp -= right * ((acr - Mathf.Sign(acr) * room) * (1f - Mathf.Exp(-3f * dt)));
                }
                Vector3 flat = swimVel; flat.y = 0f;
                if (flat.sqrMagnitude > 0.01f) bodyRot = Quaternion.Slerp(bodyRot, Quaternion.LookRotation(flat), 1f - Mathf.Exp(-3f * dt));
                float lean = Mathf.Clamp(swimVel.magnitude / Mathf.Max(speed, 0.01f), 0f, 1f) * FS("fall.swim_lean");
                Lulu.Place(lp + Vector3.up * Mathf.Sin(ts * 1.1f) * 0.04f, bodyRot * Quaternion.Euler(lean, 0f, 0f));
                Vector2 toBoat = new Vector2(boat.transform.position.x - lp.x, boat.transform.position.z - lp.z);
                if (!underBoat && toBoat.magnitude < 1.5f && lp.y < top - 0.5f)
                {
                    underBoat = true; underBoatHit = true; Beat("under_boat"); UnderBoat?.Invoke(lp);
                    // (§11.14) E02–E04: the memory on the boat's bottom, then on to its side
                    swimming = false;
                    yield return UnderBoatMemory(v => lp = v, lp);
                    swimVel = Vector3.zero; swimming = true; FallBeat = "under_boat"; underT = ts;
                    Debug.Log("[Lulu] river fall: hook E02-E04 (the memory under the boat) at " + lp);
                }
                if (toBoat.magnitude < 0.65f + boardD && lp.y > top - 2.0f && (Autopilot.I == null || (underBoatHit && ts > underT + 1.5f))) break;
                yield return null;
            }

            // ---- S05: into the boat (a tween until the climb animation comes), sitting
            Debug.Log($"[Lulu] river fall: under-water fps {(uwTime > 0f ? uwFrames / uwTime : 0f):F0} ({uwFrames} frames, {uwTime:F1} s real time)");
            Beat("board");
            PlayRiverAnim(AnimHooks.Board, "Sit");
            Vector3 from = lp; Quaternion fromR = Lulu.transform.rotation;
            float bt = Mathf.Max(FS("fall.board_time"), 0.1f);
            for (float t = 0f; t < bt; t += Time.deltaTime)
            {
                float u = Mathf.SmoothStep(0f, 1f, t / bt);
                Vector3 to = boat.seat.position;
                Vector3 q = Vector3.Lerp(from, to, u) + Vector3.up * Mathf.Sin(u * Mathf.PI) * 0.5f;
                Lulu.Place(q, Quaternion.Slerp(fromR, boat.transform.rotation, u));
                yield return null;
            }
            if (waterCol != null) waterCol.enabled = true;
            FromClouds = null;
            FallLightsOff();
            OrangesRoundHim();                   // (I05) round him, into the boat with him
            swimming = false;
            FallActive = false;
            autoTarget = null;
            Debug.Log("[Lulu] river fall: aboard");
        }
    }

    static class FallVecExt
    {
        public static Vector3 WithY(this Vector3 v, float y) { v.y = y; return v; }
    }
}
