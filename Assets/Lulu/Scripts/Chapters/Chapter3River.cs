using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 三 · 河 · 中午 (about 8 min). Row the boat and join sounds without straightening them (no standard, no
    /// failure, a phrase instead of the ding-dong); orange fireflies multiply into a ribbon that drives the
    /// boat; the reflection memory; the wind he holds and does not calibrate; the rush to the tower.
    /// (2026-11-25, 〔J11〕: the chapter ends at the end of the rowing stretch, slowEndZ = RiverCourse.RowEndZ 970, where
    /// Chapter4Gorge takes the boat over. The ride, the memory on the water, the wind and the rush are out of the flow:
    /// OldRideAndRush. windZ and endZ are that old river's; endZ still sets the day's ramp over the river, Update.)
    /// </summary>
    public partial class Chapter3River : ChapterScript
    {
        public override Chapter Id => Chapter.River;

        public Boat boat;
        public Zone boatZone;
        public List<SoundSource> sources = new List<SoundSource>();
        public SoundSource wind;
        public RiverLife life;
        public Transform waterSheet;     // the river's water, which drains when it meets the white disc (J06)
        public float slowEndZ = 970f, windZ = 1330f, endZ = 1670.5f;
        public Vector3 dock = new Vector3(0, 6, 468);
        [Tooltip("How far the rowing camera looks down, degrees (was 12).")]
        public float rowPitch = 5f;

        int joined;
        bool riding, windDone, memoryDone;
        static readonly string[] layers = { "ch3_marimba", "ch3_harp", "ch3_flute", "ch3_perc" };
        AudioSource water, windLoop;
        float lookDown;

        // (jumping in for a test starts at the library's back door, not on the dock: the way down through the tall
        // plants is part of this chapter's picture)
        public override Vector3 JumpInPosition => FallMode ? FallStart() : new Vector3(0f, dock.y + 2.2f, 461.7f);
        public override float JumpInYaw => FallMode ? Quaternion.LookRotation(RiverCourse.Tangent(RiverCourse.DropAt)).eulerAngles.y : 0f;

        public override void PrepareJumpIn()
        {
            Persist.AfterLibrary(Swarm, dock);
            Persist.EnsureDog(dock + Vector3.right);
            G.timeOfDay.SetGoal(0.32f, true);
        }

        protected override IEnumerator Run()
        {
            // strings and guitar open up at the threshold
            Music.Set("ch2_harp", 0f, 3f); Music.Set("ch2_flute", 0f, 3f); Music.Set("theme", 0f, 3f);
            Music.Set("ch2_pages", 0f, 4f); Music.Set("ch2_steps", 0f, 4f); Music.Set("ch2_talk", 0f, 4f);
            Music.Set("ch3_strings", 1f, 2f); Music.Set("ch3_guitar", 0.8f, 3f);
            G.timeOfDay.goal = 0.45f;
            G.streamer.Unload(SpaceStreamer.Wasteland);
            // (Eva 2026-11-30) the lotus river's water is the Sound Garden's real recording now (Resources/Music/garden_amb_s2,
            // SoundGarden turns it on): the synth water under the boat (brown noise, almost all below 100 Hz) was a steady
            // low hum once the scene starts from its ambience alone. Kept for when that recording is not there.
            if (Resources.Load<AudioClip>("Music/garden_amb_s2") == null)
                water = LuluAudio.Loop(Synth.WaterLoop, boat.transform, 0.4f, Bus.World, true, 2f, 30f);
            // (Eva 2026-11-30) and the library's sounds left behind fall silent as the river begins: their synth loops (the
            // conversation by the back door, a steady buzzing "deng" 10 m from where the river starts) were heard over the
            // river's ambience. Collected ones are silent already; the library unloads 150 m on anyway.
            foreach (var ls in FindObjectsByType<SoundSource>(FindObjectsSortMode.None))
                if (ls.gameObject.scene.name == SpaceStreamer.Library) { ls.rawVolume = 0f; ls.SetRawVolume(0f); }
            foreach (var s in sources) s.special = CalSpecial.Join;
            boat.rowSpeed = Tuning.I.rowSpeed; boat.bonusPerSound = Tuning.I.rowBonusPerSound; boat.rideSpeed = Tuning.I.rideSpeed;
            Cal.overrideSuccess = OnJoined;
            if (Dog != null) { Dog.mode = DogMode.Guide; Dog.route.Clear(); Dog.route.Add(boat.bow.position); Dog.routeIndex = 0; }

            // (§11.13, test only for now: -river-fall) he comes down out of the sky into the drop stretch, sinks, swims up to the boat
            if (FallMode || FromClouds != null)
            {
                yield return Fall();
                // (Eva 2026-11-23, leaf boat v4) out of the water: straight to her seat, hands on the oars (Lulu_RowIdle);
                // Boat_Climb (from the water up over the leaf's edge) replaces the placeholder arc in Fall()
                yield return SitFromWater();
            }
            else
            {
                // at the jetty, the player clicks the boat: she gets in
                yield return new WaitUntil(() => boatZone.Inside && (ClickedBoat() || Autopilot.I != null));   // (the autopilot cannot click)
                // aboard: he jumps in from the jetty, sits on the thwart and takes the oars (Lulu_Board); the dog hops onto the bow
                yield return Board();
            }
            if (Dog != null) { Dog.mode = DogMode.Ride; }
            // The rowing camera is the reference scene's (lotus_river.blend: 5.5 m behind the boat, 2.2 m above the
            // water, looking almost level through a 28 mm lens, which is a 40-degree field of view). Low and level,
            // so the leaves and flowers on the banks cross the frame at every depth instead of lying under it; and
            // narrow, so those depths stack up. It was 3.4 m back, looking down 12 degrees through 58: a wide
            // view of flat water.
            // (pitch 12, was 5: the water is clear now and is half of what there is to look at; from 5 degrees the
            // surface was seen edge-on and nothing under it showed. The roof still fills the top of the frame.)
            // (2026-11-14: pitch 12 -> rowPitch 5, nearer the Blender river's level boat camera; the leaves are the
            // picture now, not the water. Docs/RIVER_PORT_PLAN.md)
            // (test only: -perf-pitch N, to measure what the lower camera costs)
            var pa = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < pa.Length - 1; i++) if (pa[i] == "-perf-pitch" && float.TryParse(pa[i + 1], out float pp)) rowPitch = pp;
            Cam.SetProfile(RowingCam(rowPitch), 1.5f);
            boat.state = Boat.State.Rowing;
            Swarm.cloudTarget = (i, t) => boat.transform.position + Quaternion.Euler(0, t * 30f + i * 13f, 0) * new Vector3(0, 1f + (i % 9) * 0.25f, 1.5f + (i % 7) * 0.6f);
            bool libraryUnloaded = false;

            // rowing to the end of the rowing stretch (J01). (2026-11-25, J11: all the way, whatever has been joined; it was
            // "the 500 m mark or six sounds, whichever first", and six sounds started the ride early. Joined sounds now only
            // add rowing speed: Boat.bonusPerSound.)
            while (boat.transform.position.z < slowEndZ)
            {
                if (!libraryUnloaded && boat.transform.position.z > dock.z + 150f) { libraryUnloaded = true; G.streamer.Unload(SpaceStreamer.Library); }
                if (boat.transform.position.z > slowEndZ - GorgePreloadBefore) G.streamer.Load(SpaceStreamer.Gorge);   // (skipped, with a warning, while 40_Gorge is not built)
                yield return null;
            }
            if (!libraryUnloaded) G.streamer.Unload(SpaceStreamer.Library);

            // 〔J11〕 out from under the leaves: the boat does not speed up, the oars and A/D go on working, no cut, no stop.
            // The gorge (chapter 4) takes the boat over here: the still water between the rock walls is its first station.
            // (The ride, the reflection memory, the wind, the rush and the white disc, J01's ribbon to J06, are out of the
            // flow: OldRideAndRush below, kept as it was.)
            Cal.overrideSuccess = null;
            if (Autopilot.I != null) Autopilot.I.BeatShot("river_handoff");
            yield return G.streamer.WaitLoaded(SpaceStreamer.Gorge);          // at once if the scene is not built yet
            var gorge = Chapter4Gorge.FindOrMake();
            gorge.boat = boat;
            Done = true;
            gorge.Begin();
        }

        /// <summary>Metres before the end of the rowing stretch at which 40_Gorge starts streaming in.</summary>
        const float GorgePreloadBefore = 150f;

        /// <summary>The rowing camera (see Run), shared with chapter 4 while she is still in the boat.</summary>
        // (Eva 2026-11-30) minPitch -20 -> 6: looking up from the boat (river into the gorge) the water left the picture entirely
        public static CamProfile RowingCam(float pitch) => new CamProfile { distance = 5.4f, shoulder = 0.25f, pivotHeight = 1.35f, pitch = pitch, fov = 44f, minPitch = 6f, maxPitch = 70f };

        /// <summary>
        /// (Out of the flow since 2026-11-25, J11 and DECISIONS_LOG 80/81: nothing calls it.) The river's back half as it was:
        /// the ribbon ride (J01), the reflection memory (J04), the wind (J05), the rush and the white disc (J06), then the old
        /// chapter 4 (Chapter4Hall in 40_HallTower). Kept whole so it can come back; it needs RiverCourse.EndZ back at 1672.
        /// </summary>
        IEnumerator OldRideAndRush()
        {
            // the ribbon: oranges push the boat, it rides by itself; only A/D and the camera
            riding = true;
            // riding: a sound is held like any other (Eva 2026-11-25): its rhythm is played and tapped back, and the
            // boat stops for it (boat.hold). Was: holding RMB past a sound joined it by itself
            Cal.allowSessions = true;
            boat.state = Boat.State.Riding;
            boat.targetRide = Tuning.I.rideSpeed;
            Swarm.SetCloudCount(Swarm.cloudCount + 250);
            Swarm.cloudTarget = Ribbon;
            Music.Set("ch3_perc", 1f, 3f);

            // the reflection memory: look down at the water for 1.5 s, or at 70 % of the way it comes by itself
            float autoZ = slowEndZ + (windZ - slowEndZ) * 0.7f;
            while (!memoryDone)
            {
                if (Cam.pitch > 32f) lookDown += Time.deltaTime; else lookDown = 0f;
                if (lookDown > Tuning.I.lookDownSeconds || boat.transform.position.z > autoZ) yield return ReflectionMemory();
                if (boat.transform.position.z > SpaceStreamerHallPreloadZ) G.streamer.Load(SpaceStreamer.HallTower);
                yield return null;
            }
            G.streamer.Load(SpaceStreamer.HallTower);

            yield return new WaitUntil(() => boat.transform.position.z >= windZ);
            yield return Wind();

            // the rush: brighter than every white light behind him put together
            boat.state = Boat.State.Riding;
            boat.targetRide = Tuning.I.rushSpeed;
            boat.steerable = false;                   // from here only the camera is the player's
            Cam.SetProfile(new CamProfile { distance = 3.8f, shoulder = 0.2f, pivotHeight = 1.5f, pitch = 4f, fov = 62f, minPitch = -20f, maxPitch = 60f }, 2f);
            Music.Set("ch3_climax", 1f, 2f);
            Swarm.cloudBrightness = 1.6f;
            Swarm.orangeBrightness = 1.6f;
            G.timeOfDay.goal = 0.55f;
            yield return new WaitUntil(() => boat.transform.position.z >= endZ - 0.5f);

            // the river hits the white disc and is gone; the music stops dead; no cut (J06)
            boat.state = Boat.State.Aground;
            // The river is gone at once (J06): its current stops dead and the water drops away under the boat, which
            // is left aground on the white stone. It drops a hand's breadth, not to the bed: what is left is the
            // still, shallow water of the lotus pond that DECISIONS asks for at the tower's foot (LULU-tower.jpg).
            // Drained to the bed, the first sight of the disc had a bare green trench across the bottom of it.
            if (waterSheet != null) StartCoroutine(Tween(0.6f, u => waterSheet.position = new Vector3(waterSheet.position.x, Mathf.Lerp(RiverCourse.WaterY, RiverCourse.WaterY - Tuning.I.riverDrop, u * u), waterSheet.position.z)));
            Music.SilenceAll(0f);
            if (water != null) LuluAudio.SetVolume(water, 0f);
            if (windLoop != null) LuluAudio.SetVolume(windLoop, 0f);
            Cam.shake = 0.6f;
            yield return Wait(0.3f);
            Cam.shake = 0f;
            Cal.overrideSuccess = null;
            Cal.allowSessions = true;
            Swarm.cloudBrightness = 1f; Swarm.orangeBrightness = 1f;
            Body.rowing = false;                      // she stays seated with the oars; chapter 4 takes her off the boat
            Done = true;
            var next = FindAnyObjectByType<Chapter4Hall>();
            while (next == null) { G.streamer.Load(SpaceStreamer.HallTower); yield return null; next = FindAnyObjectByType<Chapter4Hall>(); }
            next.boat = boat;
            next.Begin();
        }

        const float SpaceStreamerHallPreloadZ = 1180f; // 60 % of the river

        // ---- boarding (Lulu_Boat.fbx, played by LuluBoatPose: Lulu_Board 3.3 s: jump, land on her feet, sit down, take the oars; then Lulu_RowIdle / Lulu_Row; Docs/LULU_BOAT.md)
        const float BoardGripAt = 2.76f;     // her fists close on the resting oars here
        const float BoardSwitchAt = 3.18f;   // 3.15..3.30 the clip holds the first frame of Lulu_RowIdle (same pose)
        const float BoardTakeOff = 0.62f, BoardLand = 1.30f;   // the camera follows the jump between these

        /// <summary>A left click on the leaf boat (the screen centre while the cursor is locked, else the mouse).</summary>
        bool ClickedBoat()
        {
            if (!LuluInput.Live || !LuluInput.LmbDown || boat == null) return false;
            var cam = Camera.main;
            if (cam == null) return true;
            var mouse = UnityEngine.InputSystem.Mouse.current;
            Ray r = Cursor.lockState == CursorLockMode.Locked || mouse == null
                ? cam.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f))
                : cam.ScreenPointToRay(mouse.position.ReadValue());
            Vector3 c = boat.transform.TransformPoint(new Vector3(0f, 0.25f, -0.05f));     // middle of the leaf
            float along = Vector3.Dot(c - r.origin, r.direction);
            return along > 0f && Vector3.Distance(r.origin + r.direction * along, c) < 1.4f;
        }

        IEnumerator Board()
        {
            var model = Body.Model;
            var pose = Body.BoatPose;
            var spot = boat.boardSpot;
            bool animated = model != null && model.animator != null && pose != null && spot != null;
            if (animated)
            {
                // on foot to the jetty edge, then settle exactly onto the spot, facing the boat
                Lulu.WalkTo(spot.position, 1.2f);
                yield return WaitUntilOr(() => Lulu.ScriptedArrived, 6f);
                Lulu.mode = MoveMode.Locked;
                Vector3 p0 = Lulu.transform.position; Quaternion r0 = Lulu.transform.rotation;
                yield return Tween(0.35f, u => { float e = u * u * (3f - 2f * u); Lulu.Place(Vector3.Lerp(p0, spot.position, e), Quaternion.Slerp(r0, spot.rotation, e)); });
                // the clip is authored in the spot's frame: the body jumps from here into the boat
                Lulu.Attach(spot, MoveMode.Boat);
                boat.AttachGrips(model.animator, Lulu);
                boat.grip = 0f; boat.slide = 0f;
                pose.Board(0.2f);
                // the camera follows a point that travels with the jump and ends on the seat, so it does not lurch
                // when her GameObject moves from the spot to the seat
                var follow = new GameObject("BoardCamFollow").transform;
                var camTarget = Cam.target;
                follow.SetPositionAndRotation(spot.position, Lulu.transform.rotation);
                Cam.target = follow;
                while (pose.BoardTime < BoardSwitchAt)
                {
                    float t = pose.BoardTime;
                    if (t >= BoardGripAt) boat.grip = 1f;
                    float w = Mathf.InverseLerp(BoardTakeOff, BoardLand, t); w = w * w * (3f - 2f * w);
                    // (the leaf sits boat.sink lower than the clip was made for: the jump starts on the jetty and comes down that much more onto the leaf)
                    spot.localPosition = boat.boardSpotLocal + Vector3.up * (boat.sink * (1f - w));
                    follow.SetPositionAndRotation(Vector3.Lerp(spot.position, boat.seat.position, w), Quaternion.Slerp(spot.rotation, boat.seat.rotation, w));
                    yield return null;
                }
                follow.SetPositionAndRotation(boat.seat.position, boat.seat.rotation);
                boardCamRestore = () => { Cam.target = camTarget; Destroy(follow.gameObject); };
            }
            // same pose, other frame: from the spot to the seat, and from Lulu_Board's last frame to Lulu_RowIdle
            // (all in this one step, before this frame's LateUpdates: nothing moves on screen)
            boat.SeatAboard(Lulu);
            boardCamRestore?.Invoke(); boardCamRestore = null;
        }
        System.Action boardCamRestore;

        /// <summary>(Eva 2026-11-23, leaf boat v4) The end of the fall: she has come up out of the water onto the leaf
        /// (Fall(), S05). The second half of Board(): on her seat, hands on the oars (Lulu_RowIdle), fading in from
        /// whatever the climb ended on.</summary>
        bool seatedFromWater;
        IEnumerator SitFromWater()
        {
            // (Eva 2026-11-24) the fall seats her itself, in the frame its camera comes out of the water: nothing to do again here
            if (seatedFromWater) { seatedFromWater = false; yield break; }
            SeatFromWater();
            yield return null;
        }

        /// <summary>(Eva 2026-11-24) At once: on the seat, the oars in her hands, Lulu_RowIdle from its first frame (no fade: the
        /// camera has just come up out of the water and sees her).</summary>
        void SeatFromWater() => boat.SeatAboard(Lulu);

        Vector3 Ribbon(int i, float t)
        {
            // a long, flowing band of light around and behind the boat
            Vector3 b = boat.transform.position;
            float along = (i % 200) / 200f;
            float ang = t * 2.2f + along * 12f + (i / 200) * 0.7f;
            float r = 1.6f + (i % 5) * 0.3f;
            return b + new Vector3(Mathf.Cos(ang) * r, 1.2f + Mathf.Sin(ang) * r * 0.6f, -along * 18f + 2f);
        }

        bool OnJoined(SoundSource s)
        {
            if (s.special != CalSpecial.Join) return false;
            Join(s, Body.PalmPoint);
            return true;
        }

        void Join(SoundSource s, Vector3 from)
        {
            // it joins on to the one before; the tune gets longer (J02)
            var col = Swarm.columns.Find(c => c.river);
            if (col == null) col = Swarm.AddColumn("River", SoundKind.RiverPetal, Color.white, 0, from, true);
            Swarm.AddToColumn(col, from);
            LuluAudio.Play(Synth.JoinPhrase(joined), null, 0.8f, Bus.Sfx);
            if (joined < layers.Length) Music.Set(layers[joined], 1f, 2f);
            joined++;
            boat.collected = joined;
            // dozens of orange fireflies out of the flowers and the water at once
            Vector3 at = s.transform.position;
            int before = Swarm.cloudCount;
            Swarm.cloudSpawn = i => at + Random.insideUnitSphere * 2.5f;
            Swarm.SetCloudCount(before + 45);
            Swarm.RespawnCloud(before, before + 45);
            if (life != null) life.rippleZ = at.z;
            s.MarkCalibrated();
        }

        IEnumerator ReflectionMemory()
        {
            memoryDone = true;
            var l = Lulu.transform;
            var warm = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow, color = new Color(1f, 0.55f, 0.2f, 0.6f) };
            var mem = new GameObject("Memory_River").transform;
            System.Func<Vector3> anchor = () => boat.transform.position + boat.transform.right * 2.6f + Vector3.up * 0.06f + boat.transform.forward * 2f;
            mem.position = anchor();
            // the girl (about 8) and her mechanical dog at the pond: pounce, miss, splash, laugh late
            var girl = MakeFigure(mem, warm, 0.5f, out var girlHead);
            var pup = MakeFigure(mem, warm, 0.18f, out _);
            PostFX.I.memory = 1f;
            Cam.SetOverride(() => CamPose.LookAt(l.position + Vector3.up * 1.6f - boat.transform.forward * 0.6f + boat.transform.right * 0.8f, mem.position, 50f), 2f);
            if (Dog != null) Dog.Bark();
            float t = 0f; bool reaching = false; float reachT = 0f; bool laughed = false;
            while (true)
            {
                float dt = Time.deltaTime; t += dt;
                mem.position = anchor();
                float jump = Mathf.Abs(Mathf.Sin(t * 1.6f));
                girl.localPosition = new Vector3(Mathf.Sin(t * 0.8f) * 0.4f, -jump * 0.15f, 0);
                girl.localRotation = Quaternion.Euler(180f + jump * 25f, 0, 0);          // upside down: it is a reflection
                pup.localPosition = new Vector3(0.6f + Mathf.Sin(t * 3.2f) * 0.3f, -Mathf.Abs(Mathf.Sin(t * 4f)) * 0.12f, 0.3f);
                pup.localRotation = Quaternion.Euler(180f, t * 90f, 0);
                if (!laughed && t > 6f) { laughed = true; LuluAudio.Play(Synth.Laugh, mem.position, 0.6f, Bus.Voice); if (Dog != null) Dog.Bark(); }
                // the picture needs its time first (pounce, miss, splash, the late laugh); then RMB reaches,
                // or he reaches by himself about 8 s later (J04). About 30 s in all for someone who only watches.
                const float shown = 18f;
                if (!reaching && ((t > 8f && LuluInput.RmbHeld) || t > shown + Tuning.I.reflectionReachAfter)) { reaching = true; Body.pose = HandPose.Reach; }
                if (reaching)
                {
                    reachT += dt;
                    Body.reachTarget = mem.position;
                    if (reachT > 1.4f) break;   // his hand touches the water
                }
                yield return null;
            }
            // the reflection breaks into a riverful of starlight
            int before = Swarm.cloudCount;
            Vector3 at = mem.position;
            Swarm.cloudSpawn = i => at + new Vector3(Random.Range(-3f, 3f), 0.05f, Random.Range(-3f, 6f));
            Swarm.SetCloudCount(before + 300);
            Swarm.RespawnCloud(before, before + 300);
            LuluAudio.Play(Synth.JoinPhrase(99), at, 0.6f, Bus.Sfx);
            Destroy(mem.gameObject);
            PostFX.I.memory = 0f;
            Body.pose = HandPose.Down;
            Cam.ClearOverride(1.5f);
        }

        Transform MakeFigure(Transform parent, Material m, float h, out Transform head)
        {
            var root = new GameObject("fig").transform; root.SetParent(parent, false);
            var b = GameObject.CreatePrimitive(PrimitiveType.Capsule); Destroy(b.GetComponent<Collider>());
            b.transform.SetParent(root, false); b.transform.localScale = new Vector3(h * 0.5f, h * 0.5f, h * 0.5f); b.transform.localPosition = Vector3.up * h * 0.5f;
            b.GetComponent<Renderer>().sharedMaterial = m;
            var hd = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(hd.GetComponent<Collider>());
            hd.transform.SetParent(root, false); hd.transform.localScale = Vector3.one * h * 0.4f; hd.transform.localPosition = Vector3.up * h * 1.15f;
            hd.GetComponent<Renderer>().sharedMaterial = m;
            head = hd.transform;
            return root;
        }

        IEnumerator Wind()
        {
            // a great wind head-on; for the first time every flower bows at once (J05)
            boat.state = Boat.State.Held;
            windLoop = LuluAudio.Loop(Synth.WindLoop(true), null, 0.9f, Bus.World, false);
            Cam.shake = 0.25f;
            yield return Tween(1.5f, u => { if (life != null) life.windBend = u; });
            wind.available = true;
            wind.special = CalSpecial.Wind;
            Cal.allowSessions = true;
            Cal.overrideSuccess = null;
            while (!windDone)
            {
                wind.transform.position = boat.bow.position + boat.transform.forward * 0.8f + Vector3.up * 0.6f;
                yield return null;
            }
            // the wind becomes orange fireflies; his oranges flare up
            Cal.allowSessions = false;
            Cam.shake = 0f;
            int before = Swarm.cloudCount;
            Vector3 at = Body.PalmPoint;
            Swarm.cloudSpawn = i => at + Random.insideUnitSphere * 0.5f;
            Swarm.SetCloudCount(before + 1200);
            Swarm.RespawnCloud(before, before + 1200);
            Swarm.cloudTarget = Ribbon;
            if (windLoop != null) LuluAudio.SetVolume(windLoop, 0.25f);
            StartCoroutine(Tween(4f, u => { if (life != null) life.windBend = 1f - u; }));
        }

        void OnEnable() { if (Game.I != null) Game.I.calibration.SessionEnded += OnSession; }
        void Start() { if (Game.I != null) { Game.I.calibration.SessionEnded -= OnSession; Game.I.calibration.SessionEnded += OnSession; } }
        void OnDisable() { if (Game.I != null && Game.I.calibration != null) Game.I.calibration.SessionEnded -= OnSession; }

        void OnSession(SoundSource s, CalResult r, float held)
        {
            if (s == wind && r == CalResult.Done) { windDone = true; wind.collected = true; wind.available = false; }
        }

        void Update()
        {
            if (!Running || Done || boat == null) return;
            // in the boat: any of W/A/S/D rows (Lulu_Row, over and over while held), otherwise she sits holding the oars (Lulu_RowIdle). Her hands leave the
            // oars whenever the story needs them (cupped for a sound, reaching to the water): LuluBoatPose opens her
            // fists, the oars slide out to their pegs and stay there, then her arms go; and back.
            boat.SyncRower(Lulu);
            // the dog rides on the bow and barks at the nearest sound
            if (Dog != null && Dog.mode == DogMode.Ride)
            {
                Dog.transform.SetPositionAndRotation(boat.bow.position, boat.transform.rotation);
                var near = NearestUncollected(boat.transform.position, 10f);
                Dog.listening = near != null;
                if (near != null) { Dog.listenTarget = near.transform.position; if (Random.value < Time.deltaTime * 0.3f) Dog.Bark(); }
            }
            // slow down beside a sound so it can be held (J01)
            var s = NearestUncollected(boat.transform.position, 3.5f);
            boat.slowNear = s != null && s.special == CalSpecial.Join ? 1f : 0f;
            // holding a sound, rowing or riding: the boat stops until it is done (Eva 2026-11-25; the old riding join,
            // RMB held past a sound joined it by itself with no rhythm, is gone: CalibrationManager holds it instead)
            boat.hold = Cal.Busy && (riding || boat.state == Boat.State.Rowing);
            G.timeOfDay.goal = Mathf.Max(G.timeOfDay.goal, Mathf.Lerp(0.42f, 0.5f, Mathf.InverseLerp(470f, endZ, boat.transform.position.z)));
        }
    }
}
