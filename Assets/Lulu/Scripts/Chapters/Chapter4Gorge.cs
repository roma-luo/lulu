using System.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// 四 · 峡谷 (2026-11-25; Docs/source/Lulu_Final_Narrative.md 「四 · 峡谷」, TECH_PLAN §3 "Changed 2026-11-25"). The boat comes
    /// out from under the leaves into still water between rock walls (〔J11〕, handed over by Chapter3River at the end of the
    /// rowing stretch), drifts and is rowed on, runs aground on a sandbar (〔Q01〕), Lulu gets out by herself (〔Q02〕) and walks
    /// up the narrowing gorge (〔Q03〕) to its mouth, where the night desert opens (〔Q05〕, chapter 5). No sounds, no
    /// calibration, no memory: only rowing, walking and the camera. The music does not stop.
    ///
    /// Where the boat and Lulu go comes from `laneData` (BoatLaneData: the water's middle line and widths, where it runs aground,
    /// the way on foot), which the gorge's export will fill (SceneBuilder, from the Blender scene's JSON; not written yet).
    /// Until then it is TempGorgeLane: a straight placeholder past the river's end with an invisible floor (TempFloor).
    /// This component belongs in 40_Gorge; while that scene does not exist, FindOrMake makes one in the persistent scene.
    /// Every number is in Tuning ("Chapter 4 · the gorge").
    /// </summary>
    public class Chapter4Gorge : ChapterScript
    {
        public override Chapter Id => Chapter.Gorge;

        public Boat boat;
        [Tooltip("The gorge's lane and walk, from the export. Empty = the temporary straight lane (TempGorgeLane).")]
        public BoatLaneData laneData;

        PolylineLane lane;
        Polyline walk;
        bool jumpedIn;
        float startTime;
        GameObject tempFloor;

        /// <summary>For the autopilot and the logs: which beat is running.</summary>
        public string Beat { get; private set; } = "";
        public bool Walking => Beat == "walk";
        public PolylineLane Lane => lane;

        // ---------------------------------------------------------------- finding it, jumping in

        /// <summary>The chapter 4 script: the one in 40_Gorge, or (while that scene is not built) a new one in the persistent scene.</summary>
        public static Chapter4Gorge FindOrMake()
        {
            var c = FindAnyObjectByType<Chapter4Gorge>();
            if (c != null) return c;
            Debug.Log("[Lulu] gorge: no Chapter4Gorge loaded (40_Gorge is not built yet): making one, on the temporary lane");
            var go = new GameObject("Chapter4Gorge (no 40_Gorge yet)");
            c = go.AddComponent<Chapter4Gorge>();
            Persist.Keep(go);
            return c;
        }

        Vector3 JumpInAt => new Vector3(RiverCourse.CenterX(Tuning.I.gorgeJumpInZ), RiverCourse.WaterTop, Tuning.I.gorgeJumpInZ);
        public override Vector3 JumpInPosition => boat != null ? boat.seat.position : JumpInAt;
        public override float JumpInYaw => RiverCourse.Yaw(Tuning.I.gorgeJumpInZ);

        /// <summary>-chapter 4: the boat on the river just past the end of the rowing stretch, Lulu in it (seated in Run).
        /// (2026-11-25: no dog, DECISIONS_LOG 71; the time of day is GorgeDirector's, not TimeOfDay's.)</summary>
        public override void PrepareJumpIn()
        {
            if (boat == null) { var c3 = FindAnyObjectByType<Chapter3River>(); if (c3 != null) boat = c3.boat; }
            Vector3 at = JumpInAt;
            Persist.AfterLibrary(Swarm, at);
            HideDog();
            if (boat != null)
            {
                boat.transform.SetPositionAndRotation(new Vector3(at.x, boat.transform.position.y, at.z), Quaternion.Euler(0f, JumpInYaw, 0f));
                boat.rowSpeed = Tuning.I.rowSpeed; boat.bonusPerSound = Tuning.I.rowBonusPerSound;
            }
            else Debug.LogWarning("[Lulu] gorge: jump-in found no boat (30_River not loaded?)");
            jumpedIn = true;
        }

        // ---------------------------------------------------------------- the chapter

        protected override IEnumerator Run()
        {
            startTime = Time.time;
            if (boat == null) { var c3 = FindAnyObjectByType<Chapter3River>(); if (c3 != null) boat = c3.boat; }
            UseLane(laneData != null && laneData.IsValid ? laneData : TempGorgeLane.Make());
            if (jumpedIn && boat != null)
            {
                boat.SeatAboard(Lulu);
                boat.state = Boat.State.Rowing;
                Cam.SetProfile(Chapter3River.RowingCam(5f), 0f);
                Cam.SnapBehind();
                Swarm.cloudTarget = (i, t) => boat.transform.position + Quaternion.Euler(0, t * 30f + i * 13f, 0) * new Vector3(0, 1f + (i % 9) * 0.25f, 1.5f + (i % 7) * 0.6f);
            }
            HideDog();
            Mark($"begin, lane: {lane.Name}, {lane.Length:0} m, aground at s {lane.data.groundAtS:0}, walk {walk.Length:0} m");
            if (Autopilot.I != null) Autopilot.I.BeatShot("gorge_begin");
            // 〔Q04〕 the sky from the still water's evening to the night at the mouth goes by distance walked: GorgeDirector
            // (in 40_Gorge) takes the light over when the chapter becomes the gorge (Game.chapter) and turns how far Lulu
            // has come along the gorge's line into t (PAINTERLY_RECIPE 10.2)
            if (GorgeDirector.Current != null) GorgeDirector.Current.Activate();

            yield return DriftIn();
            yield return RunAground();
            yield return StepOff();
            yield return WalkUp();
            ReachMouth();
        }

        void UseLane(BoatLaneData d)
        {
            laneData = d;
            lane = new PolylineLane(d);
            walk = new Polyline(d.walk);
            if (boat != null) { boat.lane = lane; boat.obstacles.Clear(); }
            if (d.source == TempGorgeLane.Source) TempFloor();
            else StartCoroutine(ScanWater());
        }

        // ---------------------------------------------------------------- the real water's edge and the rocks in it (2026-11-25)

        /// <summary>The gorge's floor collider (SceneBuilder.GorgeFloorLayer).</summary>
        const int FloorLayer = 8;

        /// <summary>
        /// (2026-11-25, Roma: 「撞到一些陆地，撞到一些石头，也没有任何的反应」) The lane's half widths come from the export's
        /// half_width (at most 26 m), which is not always where the water ends: the boat could be rowed up onto the sand. Once the
        /// gorge is loaded, from the middle of each lane point out to each side, the floor collider is read downwards (every
        /// half metre, then halved four times) for the first ground higher than the water's top less the leaf's draft
        /// (Tuning.boatShoreDraft); the half width there is narrowed to it (never widened, never below boatShoreMinHalf; where
        /// there is no collider, s 0–140, it is kept). Past the sandbar (groundAtS, Q01) nothing is touched. Then the river rocks
        /// (every gorge prop named env_*: env_gorge_river_rock, env_alpine_stones, env_alpine_boulder_b) that stand in the
        /// lane's water at the leaf's height become the boat's obstacles. A few points a frame, so nothing hitches.
        /// </summary>
        IEnumerator ScanWater()
        {
            var tune = Tuning.I;
            var d = laneData;
            float t0 = Time.realtimeSinceStartup;
            while (GorgeDirector.Current == null && Time.realtimeSinceStartup - t0 < 30f) yield return null;
            yield return null;
            if (lane == null || laneData != d) yield break;
            Physics.SyncTransforms();
            int mask = 1 << FloorLayer;
            // its own copies (laneData may be the scene's serialized one)
            d.halfLeft = (float[])d.halfLeft.Clone();
            d.halfRight = (float[])d.halfRight.Clone();
            int n = d.centre.Length, tightened = 0, dryMiddle = 0, noFloor = 0, scanned = 0;
            float most = 0f, minHalf = float.MaxValue;
            float along = 0f;
            for (int i = 0; i < n; i++)
            {
                if (i > 0) along += new Vector2(d.centre[i].x - d.centre[i - 1].x, d.centre[i].z - d.centre[i - 1].z).magnitude;
                if (along > d.groundAtS) break;
                scanned++;
                Vector3 c = d.centre[i];
                float water = c.y - tune.boatShoreDraft;
                Vector3 r = lane.Right(along), t = lane.Tangent(along);
                if (Dry(c, water, mask, out bool hitAny)) { dryMiddle++; continue; }
                if (!hitAny) { noFloor++; continue; }
                for (int side = -1; side <= 1; side += 2)
                {
                    float[] hw = side < 0 ? d.halfLeft : d.halfRight;
                    float edge = hw[i];
                    // half a step before and after the point too: the half width is drawn straight between points
                    for (int k = -1; k <= 1; k++)
                        edge = Mathf.Min(edge, Edge(c + t * k, r * side, hw[i], water, mask));
                    edge = Mathf.Max(edge, tune.boatShoreMinHalf);
                    if (edge < hw[i] - 0.05f) { tightened++; most = Mathf.Max(most, hw[i] - edge); hw[i] = edge; }
                    minHalf = Mathf.Min(minHalf, hw[i]);
                }
                if (i % 6 == 5) yield return null;
            }
            Debug.Log($"[Lulu] boat shore: {lane.Name}, {scanned} points to the sandbar (s {d.groundAtS:0}): {tightened} sides narrowed to the real water (by up to {most:0.0} m), " +
                      $"min half width {(minHalf < float.MaxValue ? minHalf : 0f):0.0} m; middle on dry ground at {dryMiddle}, no floor collider under {noFloor}");
            Rocks();
        }

        /// <summary>Is the ground at p (XZ) higher than `water`? hitAny: there is a floor under it at all.</summary>
        static bool Dry(Vector3 p, float water, int mask, out bool hitAny)
        {
            hitAny = Physics.Raycast(new Vector3(p.x, water + 40f, p.z), Vector3.down, out var hit, 90f, mask);
            return hitAny && hit.point.y > water;
        }

        /// <summary>Metres from p along dir to the first dry ground, looking no further than `max` (max if none).</summary>
        static float Edge(Vector3 p, Vector3 dir, float max, float water, int mask)
        {
            const float step = 0.5f;
            float wet = 0f;
            for (float x = step; x <= max + 1e-3f; x += step)
            {
                if (!Dry(p + dir * x, water, mask, out _)) { wet = x; continue; }
                float a = wet, b = x;
                for (int k = 0; k < 4; k++) { float m = (a + b) * 0.5f; if (Dry(p + dir * m, water, mask, out _)) b = m; else a = m; }
                return a;
            }
            return max;
        }

        /// <summary>The rocks standing in the lane's water at the leaf's height, as circles (their slice at the leaf's height).</summary>
        void Rocks()
        {
            if (boat == null) return;
            var tune = Tuning.I;
            int seen = 0;
            float rMin = float.MaxValue, rMax = 0f;
            boat.obstacles.Clear();
            foreach (var prop in FindObjectsByType<GorgePropTint>(FindObjectsSortMode.None))
            {
                if (!prop.gameObject.activeInHierarchy || !prop.name.StartsWith("env_")) continue;
                seen++;
                var rs = prop.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds;
                for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
                float s = lane.Along(b.center);
                if (s < -5f || s > lane.data.groundAtS + 2f) continue;
                float water = lane.WaterY(s);
                float lo = water - tune.boatShoreDraft, hi = water + 0.3f;      // the leaf from its bottom to its rim
                if (b.max.y < lo || b.min.y > water) continue;                  // under the leaf, or on dry land
                // its slice at the leaf's height, as if it were an ellipsoid
                float r = 0.5f * (b.extents.x + b.extents.z) * tune.boatRockRadiusScale;
                float ey = Mathf.Max(b.extents.y, 1e-3f), cy = b.center.y;
                float at = Mathf.Clamp(cy, lo, hi), u = (at - cy) / ey;
                r *= Mathf.Sqrt(Mathf.Max(0f, 1f - u * u));
                if (r < tune.boatRockMinRadius) continue;
                float across = lane.Across(b.center);
                if (Mathf.Abs(across) - r > lane.SideWidth(s, across < 0f ? -1 : 1)) continue;   // on the shore, out of reach
                boat.obstacles.Add(new BoatObstacle(b.center, r, prop.name));
                rMin = Mathf.Min(rMin, r); rMax = Mathf.Max(rMax, r);
            }
            Debug.Log($"[Lulu] boat rocks: {boat.obstacles.Count} in the gorge's water (of {seen} stones), radius {(boat.obstacles.Count > 0 ? rMin : 0f):0.00}–{rMax:0.00} m");
        }

        void Mark(string what) => Debug.Log($"[Lulu] gorge: {what} (t {Time.time - startTime:0.0} s into chapter 4, boat s {(boat != null ? boat.Along : 0f):0.0})");

        /// <summary>〔J11〕 The still water: the boat drifts on (Tuning.gorgeDrift) and W and A/D still row and steer, until the
        /// sand comes up under it.</summary>
        IEnumerator DriftIn()
        {
            Beat = "drift";
            if (boat == null) yield break;
            boat.state = Boat.State.Rowing;
            boat.slowNear = 0f;
            boat.drift = Tuning.I.gorgeDrift;
            // the sand starts to drag when, at this speed, slowing over gorgeGroundSlowSeconds stops the boat at groundAtS
            while (lane.data.groundAtS - boat.Along > boat.Speed * Tuning.I.gorgeGroundSlowSeconds * 0.5f + 0.3f) yield return null;
            Mark("the sand drags");
        }

        /// <summary>〔Q01〕 Its bottom drags on the sand: it slows by itself and stops, and leans a little. No knock; the music goes on.</summary>
        IEnumerator RunAground()
        {
            Beat = "aground";
            if (boat == null) yield break;
            var tune = Tuning.I;
            float v0 = Mathf.Max(boat.Speed, 0.3f);
            for (float t = 0f; t < tune.gorgeGroundSlowSeconds; t += Time.deltaTime)
            {
                float u = t / tune.gorgeGroundSlowSeconds;
                boat.speedLimit = v0 * (1f - u * u * (3f - 2f * u));
                yield return null;
            }
            boat.speedLimit = 0f;
            boat.state = Boat.State.Aground;
            boat.drift = 0f;
            Mark("aground");
            yield return Tween(tune.gorgeGroundTiltSeconds, u => { float e = u * u * (3f - 2f * u); boat.tilt = tune.gorgeGroundTilt * e; });
            if (Autopilot.I != null) Autopilot.I.BeatShot("gorge_aground");
            yield return Wait(tune.gorgeSettleSeconds);
        }

        /// <summary>〔Q02〕 She gets out by herself, into water over her feet (about 2–3 s), and the walk is hers. No cut.</summary>
        IEnumerator StepOff()
        {
            Beat = "step off";
            var tune = Tuning.I;
            if (boat != null)
            {
                Vector3 to = boat.transform.position + boat.transform.right * tune.gorgeStepOffTo.x + boat.transform.forward * tune.gorgeStepOffTo.y;
                Vector3 d = to - boat.seat.position; d.y = 0f;
                float yaw = d.sqrMagnitude > 1e-4f ? Quaternion.LookRotation(d).eulerAngles.y : boat.transform.eulerAngles.y;
                // (on the real floor: her feet go onto the sand under the water, not into it)
                to = Ground(to);
                StepOffBoat(boat, boat.seat.position, yaw, to, tune.gorgeStepOffSpeed);
                yield return WaitUntilOr(() => Lulu.ScriptedArrived, tune.gorgeStepOffTimeout);
            }
            Lulu.mode = MoveMode.Walk;
            Cam.SetProfile(CamProfile.Default, 1.5f);
            Swarm.cloudTarget = (i, t) => Lulu.transform.position + Quaternion.Euler(0, t * 25f + i * 11f, 0) * new Vector3(0, 0.8f + (i % 9) * 0.2f, 1.2f + (i % 7) * 0.5f);
            Mark($"stepped off, at {Lulu.transform.position}");
            if (Autopilot.I != null) Autopilot.I.BeatShot("gorge_stepped_off");
        }

        /// <summary>〔Q03〕 On foot up the narrowing water line to the gorge mouth. (The ripples in the shallows and the footprints on
        /// the sand are not made yet.) 〔Q04〕 the sky goes by distance walked: GorgeDirector.
        /// Once he is past gorge.unload_river_s along the gorge's line (out of sight of the river), the boat is moved into the
        /// persistent scene (it stays on the sandbar, he can turn and see it) and 30_River is unloaded.</summary>
        IEnumerator WalkUp()
        {
            Beat = "walk";
            bool half = false, riverOut = false;
            float end = walk.Length - Tuning.I.gorgeMouthRadius;
            while (WalkProgress(Lulu.transform.position) < end)
            {
                if (!half && WalkProgress(Lulu.transform.position) > walk.Length * 0.5f)
                {
                    half = true;
                    Mark("half way up the walk");
                    if (Autopilot.I != null) Autopilot.I.BeatShot("gorge_walk_half");
                }
                var gd = GorgeDirector.Current;
                if (!riverOut && gd != null && gd.MaxS > gd.F("gorge.unload_river_s"))
                {
                    riverOut = true;
                    if (boat != null) Persist.Keep(boat.gameObject);
                    G.streamer.Unload(SpaceStreamer.River);
                    Mark($"river unloaded (gorge s {gd.MaxS:0}); the boat kept on the sandbar");
                }
                yield return null;
            }
        }

        /// <summary>(2026-11-25, DECISIONS_LOG 71: the dog is cut from the whole game) Hidden here; RiverLife is not touched.</summary>
        static void HideDog()
        {
            if (Persist.Dog != null && Persist.Dog.gameObject.activeSelf) Persist.Dog.gameObject.SetActive(false);
        }

        /// <summary>The station frames for the autopilot's contact sheet: one each as Lulu passes the station cameras' s.</summary>
        static readonly (string name, float s)[] StationShots = { ("gorge_st_pool", -12f), ("gorge_st_shallows", 184f), ("gorge_st_dry", 328f), ("gorge_st_sink", 425f), ("gorge_st_mouth", 574f) };
        int stationShot;

        /// <summary>〔Q05〕 Out through the gate of rock: the night desert opens. That is chapter 5, not built yet.</summary>
        void ReachMouth()
        {
            Beat = "mouth";
            Mark("at the gorge mouth");
            if (Autopilot.I != null) Autopilot.I.BeatShot("gorge_mouth");
            Done = true;
            // TODO 〔R01〕 chapter 5 (NightDesert, 50_NightDesert): stream it in before the mouth, then
            //   FindAnyObjectByType<Chapter5NightDesert>().Begin(). Until it exists the route ends here.
            Debug.Log("[Lulu] gorge: chapter 5 (NightDesert) is not built yet: the route ends at the gorge mouth");
            if (Autopilot.I != null) Autopilot.I.RouteComplete("gorge mouth, chapter 5 not built yet");
        }

        // ---------------------------------------------------------------- the way on foot

        /// <summary>Metres along the way on foot (0 = beside the grounded boat, walk length = the gorge mouth).</summary>
        public float WalkProgress(Vector3 p) => walk != null ? walk.Project(p) : 0f;
        public float WalkLength => walk != null ? walk.Length : 0f;
        /// <summary>A point on the way on foot `ahead` metres past where p is (for the autopilot).</summary>
        public Vector3 WalkAhead(Vector3 p, float ahead) => walk.At(Mathf.Min(WalkProgress(p) + ahead, walk.Length + 2f));

        /// <summary>
        /// TEMPORARY (no 40_Gorge yet): an invisible floor ankle-deep under the water's top round the grounding place and
        /// along the walk, so she has something to stand on past the river's end. Goes with the temporary lane.
        /// </summary>
        void TempFloor()
        {
            if (tempFloor != null) return;
            tempFloor = new GameObject("TEMP_GorgeFloor (until 40_Gorge exists)");
            Persist.Keep(tempFloor);
            float top = RiverCourse.WaterTop - Tuning.I.gorgeTempFloorDepth, thick = 0.4f;
            Vector3 g = lane.Center(lane.data.groundAtS);
            Box("pad", new Vector3(g.x, top - thick * 0.5f, g.z), Quaternion.LookRotation(lane.Tangent(lane.data.groundAtS)), new Vector3(18f, thick, 18f));
            var w = laneData.walk;
            for (int i = 0; i < w.Length - 1; i++)
            {
                Vector3 a = w[i], b = w[i + 1], d = b - a; d.y = 0f;
                if (d.sqrMagnitude < 1e-4f) continue;
                Vector3 m = (a + b) * 0.5f; m.y = top - thick * 0.5f;
                Box("walk" + i, m, Quaternion.LookRotation(d), new Vector3(10f, thick, d.magnitude + 2f));
            }
            Debug.Log($"[Lulu] gorge: TEMP floor laid at y {top:0.00} ({w.Length} walk points)");
        }

        void Box(string name, Vector3 at, Quaternion rot, Vector3 size)
        {
            var go = new GameObject(name);
            go.transform.SetParent(tempFloor.transform, false);
            go.transform.SetPositionAndRotation(at, rot);
            go.AddComponent<BoxCollider>().size = size;
        }

        void Update()
        {
            if (!Running || Done) return;
            var gd = GorgeDirector.Current;
            if (gd != null && stationShot < StationShots.Length && gd.CurrentS >= StationShots[stationShot].s)
            {
                if (Autopilot.I != null) Autopilot.I.BeatShot(StationShots[stationShot].name);
                Mark($"station {StationShots[stationShot].name} (gorge s {gd.CurrentS:0}, t {gd.T:0.00})");
                stationShot++;
            }
            if (boat == null) return;
            boat.SyncRower(Lulu);
        }

        /// <summary>True for the moment GameFlow lets the chapter be the river before a jump into chapter 4 or -gorgeshot, so
        /// RiverLight sets its globals once (the gorge's lotus use the river's materials); the autopilot keeps still meanwhile.</summary>
        public static bool Priming;

        void OnDestroy() { if (tempFloor != null) Destroy(tempFloor); }
    }
}
