using System.Collections;
using System.Collections.Generic;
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
            // (Eva 2026-11-23) not from far off to one side: the long slant (12 m across for 10 down) took him, and the camera
            // behind him, through the tall leaves round the roof's gap. At most fall.clouds_back (4 m) back from over the drop point
            {
                Vector3 off = to - RiverCourse.DropPoint; float y = off.y; off.y = 0f;
                float maxBack = FS("fall.clouds_back");
                to = RiverCourse.DropPoint + Vector3.ClampMagnitude(off, maxBack) + Vector3.up * y;
            }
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
        bool orbitHeld;    // (§11.27) the look-up camera's turn is still on screen (till he starts to swim)

        /// <summary>(§11.27, test shots) The look-up camera's turn round to his left (fall.orbit_time): a shot at each fifth of it,
        /// fall_orbit_1..4, while it is still on screen (the autopilot without -autopilot-human starts to swim before it is done).</summary>
        IEnumerator OrbitShots()
        {
            orbitHeld = true;
            float delay = FS("fall.orbit_delay"), T = Mathf.Max(FS("fall.orbit_time"), 0.1f);
            float t0 = Time.time;
            for (int k = 1; k <= 4; k++)
            {
                while (Time.time < t0 + delay + T * k / 5f) { if (!orbitHeld) { Debug.Log($"[Lulu] river fall: orbit shots stopped at {k - 1} of 4 (he swims)"); yield break; } yield return null; }
                if (!orbitHeld) { Debug.Log($"[Lulu] river fall: orbit shots stopped at {k - 1} of 4 (he swims)"); yield break; }
                BeatShotOnly("orbit_" + k);
                if (k == 2 || k == 4) DiagFrame("orbit_" + k, new Vector2(0.71f, 0.35f), new Vector2(0.52f, 0.39f), new Vector2(0.1f, 0.5f), new Vector2(0.2f, 0.5f));
            }
        }

        static IEnumerator HintOff(ClickPrompt p, float after)
        {
            yield return new WaitForSeconds(after);
            if (p != null) p.gameObject.SetActive(false);
        }

        /// <summary>(§11.28, test runs) What is in the picture now: the camera, her head, every renderer near the camera or her (its
        /// shader, colour, where on the screen), what covers each of `pts` (screen 0..1 from the bottom left), the fireflies near her
        /// head, and RiverLife's instances near her and the camera.</summary>
        void DiagFrame(string tag, params Vector2[] pts)
        {
            var cam = Camera.main;
            if (Autopilot.I == null || cam == null) return;
            Vector3 eye = cam.transform.position, lp = Lulu.transform.position;
            Debug.Log($"[Lulu] diag {tag}: camera {eye} fwd {cam.transform.forward} fov {cam.fieldOfView:0}; Lulu {lp} fwd {Lulu.transform.forward}; water top {RiverCourse.WaterTop:0.00}");
            var an = Body.Model != null ? Body.Model.animator : null;
            Transform head = an != null && an.isHuman ? an.GetBoneTransform(HumanBodyBones.Head) : null;
            if (head != null)
            {
                Vector3 toCam = (eye - head.position).normalized;
                Debug.Log($"[Lulu] diag {tag}: head {head.position} fwd {head.forward} up {head.up}; to the camera {toCam}: angle to her face {Vector3.Angle(Lulu.transform.forward, toCam):0} deg (0 = seen from the front), screen {cam.WorldToViewportPoint(head.position)}");
                foreach (var o in Swarm.oranges)
                {
                    if (!o.alive || o.brightness <= 0.01f) continue;
                    float dh = Vector3.Distance(o.pos, head.position);
                    if (dh > 1.2f) continue;
                    float dc = Vector3.Distance(o.pos, eye), dhc = Vector3.Distance(head.position, eye);
                    Debug.Log($"[Lulu] diag {tag}: firefly {o.pos} {dh:0.00} m from her head, {dc:0.00} m from the camera (head {dhc:0.00}); {(dc < dhc ? "in front of" : "behind")} her head; size {o.size:0.0} halo {o.halo:0.0}; screen {cam.WorldToViewportPoint(o.pos)}");
                }
            }
            var all = FindObjectsByType<Renderer>(FindObjectsSortMode.None);
            var rects = new List<(Renderer r, Rect rc, float d)>();
            foreach (var r in all)
            {
                if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                var b = r.bounds;
                float d = Mathf.Sqrt(b.SqrDistance(eye));
                if (d > 12f) continue;
                float x0 = 9f, y0 = 9f, x1 = -9f, y1 = -9f; bool any = false;
                for (int k = 0; k < 8; k++)
                {
                    Vector3 c = new Vector3((k & 1) == 0 ? b.min.x : b.max.x, (k & 2) == 0 ? b.min.y : b.max.y, (k & 4) == 0 ? b.min.z : b.max.z);
                    Vector3 sp = cam.WorldToViewportPoint(c);
                    if (sp.z <= 0.01f) { x0 = Mathf.Min(x0, -1f); x1 = Mathf.Max(x1, 2f); y0 = Mathf.Min(y0, -1f); y1 = Mathf.Max(y1, 2f); any = true; continue; }
                    x0 = Mathf.Min(x0, sp.x); x1 = Mathf.Max(x1, sp.x); y0 = Mathf.Min(y0, sp.y); y1 = Mathf.Max(y1, sp.y); any = true;
                }
                if (!any || x1 < 0f || x0 > 1f || y1 < 0f || y0 > 1f) continue;
                rects.Add((r, new Rect(x0, y0, x1 - x0, y1 - y0), d));
            }
            string Desc(Renderer r)
            {
                var m = r.sharedMaterial; string col = "-";
                if (m != null && m.HasProperty("_BaseColor")) col = m.GetColor("_BaseColor").ToString("F2"); else if (m != null && m.HasProperty("_Color")) col = m.GetColor("_Color").ToString("F2");
                string path = r.name; for (var t = r.transform.parent; t != null && path.Length < 90; t = t.parent) path = t.name + "/" + path;
                return $"{path} [{r.GetType().Name}] shader {(m != null ? m.shader.name : "-")} mat {(m != null ? m.name : "-")} col {col} layer {r.gameObject.layer}";
            }
            int n = 0;
            foreach (var (r, rc, d) in rects)
            {
                bool nearHer = Vector3.Distance(r.bounds.center, lp) < 2.5f;
                if ((d < 6f || nearHer) && n++ < 60)
                    Debug.Log($"[Lulu] diag {tag}: renderer {Desc(r)}: {d:0.00} m from the camera, bounds {r.bounds.center} size {r.bounds.size}, screen ({rc.xMin:0.00},{rc.yMin:0.00})..({rc.xMax:0.00},{rc.yMax:0.00}){(nearHer ? " NEAR HER" : "")}");
            }
            foreach (var p in pts)
            {
                var hits = rects.FindAll(h => h.rc.Contains(p));
                hits.Sort((a, b) => a.d.CompareTo(b.d));
                var sb = new System.Text.StringBuilder();
                for (int k = 0; k < Mathf.Min(6, hits.Count); k++) sb.Append($" | {hits[k].d:0.0} m {Desc(hits[k].r)}");
                Debug.Log($"[Lulu] diag {tag}: at screen ({p.x:0.00},{p.y:0.00}):{sb}");
            }
            // (§11.28) the yellow "C": triangulated from orbit_2 and orbit_4 of join48 to this point (11.5 m off, 0.2 m under the top)
            {
                Vector3 cp = new Vector3(9.03f, 4.78f, 495.28f);
                foreach (var r in all)
                {
                    if (!r.enabled || !r.gameObject.activeInHierarchy) continue;
                    if (r.bounds.SqrDistance(cp) < 0.6f * 0.6f && r.bounds.size.magnitude < 40f)
                        Debug.Log($"[Lulu] diag {tag}: by the C: {Desc(r)}, bounds {r.bounds.center} size {r.bounds.size}, screen {cam.WorldToViewportPoint(cp)}");
                }
                foreach (var fl in FindObjectsByType<FishLeap>(FindObjectsSortMode.None))
                    Debug.Log($"[Lulu] diag {tag}: a leaping fish at {fl.transform.position}, {Vector3.Distance(fl.transform.position, cp):0.00} m from the C");
                if (RiverLife.Current != null) RiverLife.Current.LogInstancesNear(cam, cp, 1.2f, tag + " by the C");
                if (RiverLife.Current != null && tag == "orbit_2") RiverLife.Current.LogLayoutNear(cam, cp, 0.8f, tag + " by the C");
            }
            if (RiverLife.Current != null)
            {
                RiverLife.Current.LogInstancesNear(cam, lp + Vector3.up * 0.5f, 2.5f, tag + " near her");
                RiverLife.Current.LogInstancesNear(cam, eye, 2.0f, tag + " near the camera");
                RiverLife.Current.LogDrawnStems(cam);
            }
        }

        /// <summary>(§11.27, test shots) The drift in to under the planks when the memory takes him (Chapter3River.Memory UnderBoatMemory:
        /// the same length, worked out the same way): fall_drift_a at a third of it, fall_drift_b at two thirds.</summary>
        IEnumerator DriftShots(Vector3 from)
        {
            Transform bt = boat.transform;
            Vector3 memAt = BoatBottom() + Vector3.down * FS("memory.below") + bt.right * FS("memory.side");
            Vector3 to = memAt + Vector3.down * FS("memory.reach") - bt.right * 0.12f;
            float driftT = Mathf.Max(1.2f, Vector3.Distance(from, to) / Mathf.Max(FS("memory.drift_speed"), 0.1f));
            Debug.Log($"[Lulu] river fall: the drift in {driftT:0.00} s ({Vector3.Distance(from, to):0.00} m)");
            yield return new WaitForSeconds(driftT / 3f);
            BeatShotOnly("drift_a");
            yield return new WaitForSeconds(driftT / 3f);
            BeatShotOnly("drift_b");
            DiagFrame("drift_b", new Vector2(0.54f, 0.44f), new Vector2(0.56f, 0.40f));
        }

        /// <summary>(§11.26) -autopilot-human: the autopilot plays the fall the player's way (WASD, the camera's pitch, a real LMB
        /// click to board), through the same code the player goes through. Without it the autopilot drives (AutoDrives).</summary>
        static readonly bool humanArg = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-autopilot-human") >= 0;
        static bool AutoDrives => Autopilot.I != null && !humanArg;
        static readonly float swimSide = ArgF("-river-swim-side");
        static float ArgF(string n) { var a = System.Environment.GetCommandLineArgs(); int i = System.Array.IndexOf(a, n); return i >= 0 && i + 1 < a.Length && float.TryParse(a[i + 1], System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float v) ? v : 0f; }
        bool swimReady, boardPromptUp, memoryOnF;
        static readonly bool memoryLeaveArg = System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-river-memory-leave") >= 0;
        /// <summary>(§11.26) the memory under the boat is playing (and for how long): the autopilot's test of swimming off out of it</summary>
        bool memoryLive; float memoryClock;
        /// <summary>(§11.26) -autopilot-human: the autopilot clicks LMB (a device event) while this is set.</summary>
        public bool FallWantsLmb { get; private set; }

        Vector3 swimVel; Vector3? autoTarget; bool underBoatHit;

        /// <summary>The autopilot's swim (-river-fall runs): towards the boat's side, rising to it; it steers the camera too.</summary>
        public Vector2? AutoSwim()
        {
            FallWantsLmb = false;
            if (!FallActive) return null;
            // (§11.26) the player's way: a key once he may swim; then on to the boat; a click when "LMB · Board" is up
            if (!swimming)
            {
                // (§11.26 test: -river-memory-leave) the player swims off out of the memory, a while into it
                if (humanArg && memoryLive) return memoryLeaveArg && memoryClock > 8f ? new Vector2(0f, 1f) : Vector2.zero;
                return humanArg && swimReady ? new Vector2(0f, 1f) : (Vector2?)null;
            }
            if (humanArg && boardPromptUp) { FallWantsLmb = Time.frameCount % 30 < 4; return Vector2.zero; }
            // (§11.14) the autopilot waits for the oranges to gather under the boat: they show the way
            if (!firefliesGathered && gatherAt < 0f) return Vector2.zero;
            if (!firefliesGathered && Time.time < gatherAt + 1.5f) return Vector2.zero;
            // under the boat first (the memory's hook), then up to its side
            autoTarget = underBoatHit || !memoryOnF ? BoardPoint() : boat.transform.position + Vector3.down * 1.8f;
            // (§11.26 test: -river-swim-side <m>) the player's likely way: straight to the boat's side at that distance, about 1.2 m down
            if (humanArg && swimSide > 0f) autoTarget = boat.transform.position + boat.transform.right * swimSide + Vector3.down * 1.2f;
            Vector3 d = autoTarget.Value - Lulu.transform.position; d.y = 0f;
            if (d.sqrMagnitude > 0.01f) Cam.yaw = Mathf.LerpAngle(Cam.yaw, Quaternion.LookRotation(d).eulerAngles.y, Time.deltaTime * 3f);
            if (humanArg)
            {
                // (the player rises and sinks with the camera's pitch: the mouse's job, done here)
                Vector3 d3 = autoTarget.Value - Lulu.transform.position;
                Cam.pitch = Mathf.Lerp(Cam.pitch, Mathf.Clamp(-Mathf.Atan2(d3.y, Mathf.Max(d.magnitude, 0.3f)) * Mathf.Rad2Deg, -60f, 55f), Time.deltaTime * 3f);
            }
            return new Vector2(0f, 1f);
        }

        IEnumerator ClearClouds(CloudVeil veil)
        {
            yield return new WaitForSeconds(FS("fall.cloud_hold"));
            veil.Clear(FS("fall.cloud_clear"));
            Debug.Log("[Lulu] river fall: the clouds part");
        }

        bool orangesFading;
        /// <summary>(Eva 2026-11-24) The fall's fireflies near the boat: out, over `secs` (and the light they made under it).</summary>
        IEnumerator FadeFallOranges(float secs)
        {
            orangesFading = true;
            var b0 = new float[fallOranges.Count];
            for (int i = 0; i < b0.Length; i++) b0[i] = fallOranges[i].brightness;
            secs = Mathf.Max(secs, 0.05f);
            for (float t = 0f; t < secs; t += Time.deltaTime)
            {
                float k = 1f - Mathf.SmoothStep(0f, 1f, t / secs);
                for (int i = 0; i < b0.Length && i < fallOranges.Count; i++) fallOranges[i].brightness = b0[i] * k;
                SpotAFade(k);
                yield return null;
            }
            for (int i = 0; i < b0.Length && i < fallOranges.Count; i++) fallOranges[i].brightness = 0f;
            SpotAFade(0f);
        }

        void SpotAFade(float k) => SpotA(BoatBottom() + Vector3.down * FS("fire.light_down"), k);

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
            // (Eva 2026-11-24) what the river draws is laid out round a fixed point for the whole fall, not round the moving camera:
            // coming down, the leaves' near-fade copies and their shadows (RiverLife's 8 m buckets) switched on in steps (a flash,
            // then the far banks darkening). Set while the clouds still cover the screen; given back when he is aboard
            RiverLife.DrawPinZ = RiverCourse.DropPoint.z - FS("fall.draw_pin_back");
            // (Eva 2026-11-24) the flower in the river's own light (Lulu/Toon, as it is in the water) from here on, not from when he
            // touches the water: it was near black coming down, then turned bright red in one frame
            if (flower != null) { var ft0 = RiverLight.Static("fall.flower_tint"); flower.RiverMaterials(FS("fall.flower_through"), new Color(ft0[0], ft0[1], ft0[2]).linear); }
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
            // (Eva 2026-11-23) in the water: a made pose (curled while he sinks, a robot's stroke when he swims) and bubbles,
            // until the colleague's Water_Hang / Water_Swim are in the Animator (then theirs play and these stay off)
            var wAnim = Body.Model != null ? Body.Model.animator : null;
            var wPose = LuluWaterPose.Attach(wAnim);
            bool madeHang = wPose != null && !(wAnim.HasState(0, Animator.StringToHash(AnimHooks.Hang)));
            bool madeSwim = wPose != null && !(wAnim.HasState(0, Animator.StringToHash(AnimHooks.Swim)));
            var bubbles = Lulu.GetComponent<LuluBubbles>() ?? Lulu.gameObject.AddComponent<LuluBubbles>();
            bubbles.head = wAnim != null && wAnim.isHuman ? wAnim.GetBoneTransform(HumanBodyBones.Head) : Lulu.transform;
            bubbles.waterTop = top;
            bubbles.on = true;
            if (madeHang) { wPose.mode = LuluWaterPose.Mode.Curl; wPose.curl = 0f; }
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
            float upCamY = float.NegativeInfinity;   // (Eva) he sinks on, but not down into the look-up camera
            Vector3 lp = p0;                           // (declared here: the look-up camera follows it)
            float orbitAt = -1f;                       // (Eva 2026-11-24) Time.time the look-up camera starts its slow turn round to his left
            if (upCam)
            {
                Vector3 fw = face * Vector3.forward, rt = face * Vector3.right;
                Vector3 hang = p0 + Vector3.down * sink;
                Vector3 camAt = hang + Vector3.down * FS("fall.up_down") - fw * FS("fall.up_back") + rt * FS("fall.up_side");
                camAt.y = Mathf.Max(camAt.y, RiverCourse.GroundHeight(camAt.x, camAt.z) + 0.45f);
                upCamY = camAt.y;
                // fall.up_pitch > 0: aimed by angles like the Blender frame's camera (scene_underwater.py UNDER_PITCH / UNDER_YAW);
                // 0: looking at the point fall.up_ahead in front of where he went in, on the water's top
                Vector3 lookAt = p0 + fw * FS("fall.up_ahead");
                float upPitch = FS("fall.up_pitch");
                if (upPitch > 0f) lookAt = camAt + face * Quaternion.Euler(-upPitch, FS("fall.up_yaw"), 0f) * Vector3.forward * 10f;
                float upFov = FS("fall.up_fov");
                // (Eva 2026-11-24) from when the fireflies come out of the flower's heart the camera goes slowly round him to his left
                // side (fall.orbit_deg over fall.orbit_time), still from below, turning from Roma's framing to one on him and the boat
                Vector3 off0 = camAt - hang; off0.y = 0f;
                Vector3 dir0 = (lookAt - camAt).normalized;
                Cam.SetOverride(() =>
                {
                    float s = orbitAt < 0f ? 0f : Mathf.SmoothStep(0f, 1f, (Time.time - orbitAt) / Mathf.Max(FS("fall.orbit_time"), 0.1f));
                    if (s <= 0f) return CamPose.LookAt(camAt, lookAt, upFov);
                    Quaternion turn = Quaternion.AngleAxis(FS("fall.orbit_deg") * s, Vector3.up);
                    float r = Mathf.Lerp(off0.magnitude, FS("fall.orbit_r") > 0f ? FS("fall.orbit_r") : off0.magnitude, s);
                    Vector3 c = hang + (turn * off0).normalized * r; c.y = camAt.y;
                    c.y = Mathf.Max(c.y, RiverCourse.GroundHeight(c.x, c.z) + 0.45f);
                    Vector3 focus = Vector3.Lerp(lp + Vector3.up * 0.5f, boat.transform.position, FS("fall.orbit_focus"));
                    Vector3 d = Vector3.Slerp(turn * dir0, (focus - c).normalized, s);
                    return CamPose.LookAt(c, c + d * 10f, upFov);
                }, FS("fall.up_in"));
            }
            PlayRiverAnim(AnimHooks.Hang, "Stand");
            float floatT = FS("fall.flower_float"), fSink = FS("fall.flower_sink");
            float flowerBed = RiverCourse.GroundHeight(flowerAt.x, flowerAt.z) + 0.3f;
            bool sank = false, below = false, swimStarted = false;
            // (Eva 2026-11-23/24) what to do: by him, like the meadow's "Hold RMB · Listen". Shown from when he may swim; he stays
            // lying back in the water until the player moves (no timeout), then until he has been swum a little
            var swimHint = ClickPrompt.Create(Lulu.transform, Vector3.up * 1.3f);
            swimHint.label = "WASD · Swim";
            swimHint.maxAlpha = 0.8f;
            swimHint.show = false;
            float t3 = 0f;
            while (!swimStarted)
            {
                float dt = Time.deltaTime; t3 += dt;
                if (Camera.main != null && Camera.main.transform.position.y < top - 0.1f) { uwFrames++; uwTime += Time.unscaledDeltaTime; }
                // (§11.27, test runs) where the camera goes while he sinks (the look-up camera blends in over fall.up_in)
                if (Autopilot.I != null && Camera.main != null && t3 < sinkT + 1.5f && Mathf.FloorToInt(t3 / 0.25f) != Mathf.FloorToInt((t3 - dt) / 0.25f))
                    Debug.Log($"[Lulu] river fall: camera at {t3:0.00} s: {Camera.main.transform.position}");
                float u = Mathf.Clamp01(t3 / sinkT);
                lp = p0 + Vector3.down * (sink * (1f - (1f - u) * (1f - u)));
                // (Eva 2026-11-23) and on down, slowly, after it (not hanging still), to a little over the bed
                // (fused with Roma's §11.23/24: at most fall.sink_more_max, the depth RiverLife clears stems to; and kept over his look-up camera)
                float more = Mathf.Min(Mathf.Max(0f, t3 - sinkT) * FS("fall.sink_more"), FS("fall.sink_more_max"));
                float floor = Mathf.Max(RiverCourse.GroundHeight(lp.x, lp.z) + FS("fall.sink_floor"), upCamY + FS("fall.up_clear"));
                lp.y = Mathf.Max(lp.y - more, Mathf.Min(floor, lp.y));
                lp.y += Mathf.Sin(t3 * 1.3f) * 0.04f * u;
                // lying back as he goes down (about the hips, so his feet swing up rather than his head swinging down) and curling up
                float lie = Mathf.SmoothStep(0f, 1f, (t3 - 0.6f) / Mathf.Max(FS("fall.lie_time"), 0.1f));
                Quaternion lieRot = face * Quaternion.Euler(-FS("fall.lie_deg") * lie + Mathf.Sin(t3 * 0.7f) * 4f * u, Mathf.Sin(t3 * 0.31f) * 6f * lie, Mathf.Sin(t3 * 0.43f) * 5f * lie);
                Vector3 hipUp = Vector3.up * 0.5f;
                Lulu.Place(lp + hipUp - lieRot * hipUp, lieRot);
                if (madeHang) wPose.curl = Mathf.SmoothStep(0f, 1f, (t3 - 0.8f) / 6f);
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
                if (below && orbitAt < 0f)
                {
                    orbitAt = Time.time + FS("fall.orbit_delay");
                    if (Autopilot.I != null && upCam) StartCoroutine(OrbitShots());    // (§11.27) test shots along the turn
                }
                // (Eva 2026-11-24) the player's: not before the look-up camera has gone round to his side (the shot plays out first)
                bool orbitDone = !upCam || (orbitAt > 0f && Time.time > orbitAt + FS("fall.orbit_time") + FS("fall.swim_hint_after"));
                bool canSwim = sank && (below || t3 > sinkT + 6f) && (AutoDrives || orbitDone);
                swimHint.show = canSwim && !AutoDrives;
                swimReady = canSwim && (!humanArg || (below && gatherAt > 0f));
                // (§11.23: the autopilot waits for the fireflies to leave for the boat, so the look-up camera sees them come out)
                // (Eva 2026-11-24: the player's Lulu is not stood up by a timeout: she waits, lying back, for the first key)
                if (canSwim && (input || (AutoDrives && ((below && gatherAt > 0f) || t3 > sinkT + 40f)))) swimStarted = true;
                yield return null;
            }

            // ---- S05 (first half): swimming to the boat
            orbitHeld = false;
            if (upCam)
            {
                // (Eva 2026-11-24) the swim camera takes over from where the look-up camera is (at his left, from below), coming in
                // slowly; it used to swing round to his right
                var cmT = Camera.main != null ? Camera.main.transform : Cam.transform;
                Vector3 toHim = Lulu.transform.position + Vector3.up * 0.3f - cmT.position;
                Vector3 toHimFlat = toHim; toHimFlat.y = 0f;
                if (toHimFlat.sqrMagnitude > 0.01f) Cam.yaw = Quaternion.LookRotation(toHimFlat).eulerAngles.y;
                Cam.pitch = Mathf.Clamp(-Mathf.Atan2(toHim.y, Mathf.Max(toHimFlat.magnitude, 0.01f)) * Mathf.Rad2Deg, -70f, 60f);
                Cam.ClearOverride(FS("fall.swim_cam_in"));
            }
            Beat("swim");
            swimming = true; swimReady = false;
            PlayRiverAnim(AnimHooks.Swim, "Stand");
            if (wPose != null) wPose.mode = madeSwim ? LuluWaterPose.Mode.Swim : LuluWaterPose.Mode.Off;
            float swumFor = 0f;
            // (Eva 2026-11-24) out of lying back into the stroke over fall.swim_rise (about the hips, as he lay back), not at once
            Quaternion lieRot0 = Lulu.transform.rotation;
            float riseT = Mathf.Max(FS("fall.swim_rise"), 0.05f);
            Vector3 hipUpS = Vector3.up * 0.5f;
            // (Eva 2026-11-24) near the boat: "LMB · Board" on the leaf, and a click puts him in (the player's; under the leaf he
            // could not find the spot where he was taken in by himself). The autopilot still boards by reaching its side
            var boardHint = ClickPrompt.Create(boat.transform, Vector3.up * 0.6f);
            boardHint.label = "LMB · Board";
            boardHint.maxAlpha = 0.9f;
            boardHint.show = false;
            float boardShown = 0f;
            orangesFading = false;
            swimVel = Vector3.zero;
            bool underBoat = false; underBoatHit = false; float underT = 0f;
            // (§11.26) one way for the player and the autopilot: the memory when fall.under_boat_memory is 1 (the default)
            memoryOnF = FS("fall.under_boat_memory") > 0.5f;
            float promptR = FS("fall.board_prompt_r"), promptDeep = FS("fall.board_prompt_deep");
            float speed = FS("fall.swim_speed"), accel = FS("fall.swim_accel"), buoy = FS("fall.buoyancy"), boardD = FS("fall.board_dist");
            Quaternion bodyRot = face;
            float ts = 0f, diagT = 0f;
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
                if (autoTarget.HasValue && AutoDrives)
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
                if (wPose != null) wPose.effort = Mathf.Clamp01(swimVel.magnitude / Mathf.Max(speed, 0.01f));
                if (m.sqrMagnitude > 0.04f) swumFor += dt;
                swimHint.show = swumFor < 1.5f && swimming && !AutoDrives;
                float rise = Mathf.SmoothStep(0f, 1f, ts / riseT);
                Quaternion swimRot = Quaternion.Slerp(lieRot0, bodyRot * Quaternion.Euler(lean, 0f, 0f), rise);
                Lulu.Place(lp + (hipUpS - swimRot * hipUpS) * (1f - rise) + Vector3.up * Mathf.Sin(ts * 1.1f) * 0.04f * rise, swimRot);
                Vector2 toBoat = new Vector2(boat.transform.position.x - lp.x, boat.transform.position.z - lp.z);
                // (Eva 2026-11-24) the water clearer as he comes up (RiverLight.ClearK: the under-water fog lighter, seeing further)
                RiverLight.ClearK = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(top - FS("fall.clear_from"), top - FS("fall.clear_to"), lp.y));
                // (Roma's E02–E04, the memory on the boat's bottom: it took him and held him under the leaf. Eva 2026-11-24: the
                // player swims freely to the boat; fall.under_boat_memory 1 brings it back. The autopilot still plays it)
                // (§11.26) Eva found it held him under the boat: it only took him within 1.5 m of the boat's middle (under the leaf,
                // where the player cannot see), and until it had, "LMB · Board" never showed: swimming up to the boat's side (2-3 m off)
                // nothing happened, ever. Now it takes him wherever the prompt would have shown (or under the leaf, as before)
                bool memoryOn = memoryOnF;
                bool inReach = toBoat.magnitude < promptR && lp.y > top - promptDeep;
                if (memoryOn && !underBoat && (inReach || (toBoat.magnitude < 1.5f && lp.y < top - 0.5f)))
                {
                    underBoat = true; underBoatHit = true; Beat("under_boat"); UnderBoat?.Invoke(lp);
                    if (Autopilot.I != null) StartCoroutine(DriftShots(lp));     // (§11.27) test shots along the drift in
                    // (§11.28, Roma 2026-11-24) she is being taken, the keys do nothing: "WASD · Swim" fades out now and does not come back
                    // (ClickPrompt fades in real time, 0.4 s: off once the drift is a third of a second in, in game time)
                    swimHint.show = false; swumFor = Mathf.Max(swumFor, 99f);
                    StartCoroutine(HintOff(swimHint, 0.35f));
                    // (§11.14) E02–E04: the memory on the boat's bottom, then on to its side
                    swimming = false;
                    yield return UnderBoatMemory(v => lp = v, lp);
                    swimVel = Vector3.zero; swimming = true; FallBeat = "under_boat"; underT = ts;
                    Debug.Log("[Lulu] river fall: hook E02-E04 (the memory under the boat) at " + lp);
                }
                if (Autopilot.I != null && (diagT += dt) > 1f)
                {
                    diagT = 0f;
                    Debug.Log($"[Lulu] swim: {ts:0.0} s at {lp} ({top - lp.y:0.00} m under), {toBoat.magnitude:0.00} m from the boat, swimming {swimming}, memory {(memoryOn ? (underBoatHit ? "done" : "waiting") : "off")}, prompt {boardHint.show} ({boardShown:0.0} s), move {m}, blocked {LuluInput.Blocked}, lmb {LuluInput.LmbDown}/{LuluInput.LmbHeld}, mode {Lulu.mode}");
                }
                // (§11.26) the player's way for the autopilot too: the prompt, then a click (the autopilot's click: the prompt up 0.4 s)
                {
                    bool near = swimming && (underBoatHit ? ts > underT + 1.5f : !memoryOn) && inReach;
                    // near the boat the fireflies have shown the way: they fade out
                    if (near && !orangesFading) StartCoroutine(FadeFallOranges(FS("fall.oranges_fade")));
                    boardHint.show = near; boardPromptUp = near;
                    boardShown = near ? boardShown + dt : 0f;
                    // a click on the leaf; or anywhere, while the prompt is up (from under the water the leaf is hard to aim at)
                    if (near && boardShown > 0.4f && (ClickedBoat() || (LuluInput.Live && LuluInput.LmbDown) || AutoDrives)) break;
                }
                yield return null;
            }

            // ---- S05: into the boat (a tween until the climb animation comes), sitting
            Debug.Log($"[Lulu] river fall: under-water fps {(uwTime > 0f ? uwFrames / uwTime : 0f):F0} ({uwFrames} frames, {uwTime:F1} s real time)");
            Beat("board");
            PlayRiverAnim(AnimHooks.Board, "Sit");
            swimHint.show = false; Destroy(swimHint.gameObject, 1f);
            boardHint.show = false; Destroy(boardHint.gameObject, 1f);
            bubbles.on = false;
            if (wPose != null) wPose.mode = LuluWaterPose.Mode.Off;   // (the made swim pose lets go: the boat's pose sits her)
            // (Eva 2026-11-24) no tween through the leaf: he stays where he is, the camera goes quickly up out of the water to the
            // boat, and by the time it is out he is sitting in it (put there in the frame the camera breaks the surface)
            {
                var cmT = Camera.main != null ? Camera.main.transform : Cam.transform;
                Vector3 c0 = cmT.position; Quaternion r0 = cmT.rotation;
                float fov0 = Camera.main != null ? Camera.main.fieldOfView : 48f;
                Vector3 bf = boat.transform.forward; bf.y = 0f; bf = bf.sqrMagnitude > 1e-4f ? bf.normalized : Vector3.forward;
                Vector3 seatAt = boat.seat.position;
                Vector3 c1 = seatAt - bf * FS("fall.board_cam_back") + Vector3.up * FS("fall.board_cam_up");
                Quaternion r1 = Quaternion.LookRotation(seatAt + Vector3.up * 0.4f - c1);
                Vector3 ctrl = new Vector3(c0.x, c1.y, c0.z);          // straight up first, then across to behind the boat
                float bt = Mathf.Max(FS("fall.board_rise"), 0.1f), bt0 = Time.time;
                bool seated = false;
                Cam.SetOverride(() =>
                {
                    float u = Mathf.SmoothStep(0f, 1f, (Time.time - bt0) / bt);
                    Vector3 a = Vector3.Lerp(c0, ctrl, u), b = Vector3.Lerp(ctrl, c1, u);
                    return new CamPose(Vector3.Lerp(a, b, u), Quaternion.Slerp(r0, r1, u), Mathf.Lerp(fov0, 44f, u));
                }, 0f);
                for (float t = 0f; t < bt; t += Time.deltaTime)
                {
                    if (!seated && Camera.main != null && Camera.main.transform.position.y > top + 0.02f)
                    {
                        seated = true;
                        if (wPose != null) wPose.Kill();
                        SeatFromWater(); seatedFromWater = true;      // sitting, oars in hand (Run's SitFromWater then does nothing)
                    }
                    yield return null;
                }
                if (!seated) { if (wPose != null) wPose.Kill(); SeatFromWater(); seatedFromWater = true; }
                // the follow camera behind the boat, then the override let go into it (Run sets the rowing camera next)
                Cam.yaw = Quaternion.LookRotation(bf).eulerAngles.y; Cam.pitch = 5f;
                Cam.ClearOverride(1.5f);
            }
            RiverLight.ClearK = 0f;
            RiverLife.DrawPinZ = float.NaN;
            if (waterCol != null) waterCol.enabled = true;
            FromClouds = null;
            FallLightsOff();
            OrangesRoundHim();                   // (I05) round him, into the boat with him
            swimming = false;
            FallActive = false;
            autoTarget = null; boardPromptUp = false; FallWantsLmb = false;
            Debug.Log("[Lulu] river fall: aboard");
        }
    }

    static class FallVecExt
    {
        public static Vector3 WithY(this Vector3 v, float y) { v.y = y; return v; }
    }
}
