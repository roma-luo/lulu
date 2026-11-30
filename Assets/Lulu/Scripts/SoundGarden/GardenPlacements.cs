using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// Where the Sound Garden's elements stand in the spaces that exist (2026-11-24). Placed at runtime when the space
    /// loads, so the scene files (SceneBuilder's) stay untouched: one table, numbers "to test", move them here.
    /// The river's fish and lapping water are the stream's own sounds already (RhythmBook.For maps them); a space's
    /// placement is skipped when a SoundSource with that gardenId is already in it (placed by hand with
    /// Lulu/Sound Garden/Place sound). 岩壁沙漠 (s3) and 环形湖 (s4) have no space yet.
    /// </summary>
    public static class GardenPlacements
    {
        public enum Frame { RiverBank, MeadowRoute, RiverLane }

        public struct Spot
        {
            public string scene, id;
            public Frame frame;
            public float along;      // river: z (m); meadow: route s (m)
            public float side;       // river: bank (-1 left, +1 right); meadow: metres right of the route (negative = left)
            public float inset;      // river bank: metres in from the water's edge; river lane: metres out from the middle
            public float up;         // metres above the ground
            public float radius;
        }

        public static readonly Spot[] All =
        {
            // 荷花河 (Eva 2026-11-30, second pass): lapping water first, near the dock (z 505, see Keeps); the leaping fish
            // where its goldfish leaps right after (z 576, Eva passed it at 37 s of her run); the frog well on (z 760).
            // The water and the frog sit 3 m off the boat's line so the boat slows beside them (it was 1.2 m from the
            // bank, several metres off the line: rowed past unseen).
            new Spot { scene = SpaceStreamer.River, id = "s2_frog", frame = Frame.RiverLane, along = 760f, side = -1f, inset = 3f, up = 0.45f, radius = 3f },
            // 云上红花山: along the way down the meadow, after the hum (s 45) and the fluff ball (s ~55), before the cliff tip
            new Spot { scene = SpaceStreamer.Wasteland, id = "s1_grass", frame = Frame.MeadowRoute, along = 85f, side = 4f, up = 0.4f, radius = 3f },
            new Spot { scene = SpaceStreamer.Wasteland, id = "s1_wind", frame = Frame.MeadowRoute, along = 150f, side = -5f, up = 1.2f, radius = 3f },
            new Spot { scene = SpaceStreamer.Wasteland, id = "s1_skylark", frame = Frame.MeadowRoute, along = 230f, side = 3f, up = 2.0f, radius = 3f },
        };

        /// <summary>A point on the water at z, `offset` metres from the middle toward a bank (kept 1.5 m off that bank).</summary>
        public static Vector3 Lane(float z, int side, float offset)
        {
            Vector3 t = RiverCourse.Tangent(z), right = new Vector3(t.z, 0f, -t.x);
            float o = Mathf.Min(offset, RiverCourse.SideWidth(z, side) - 1.5f);
            return RiverCourse.Center(z) + right * side * Mathf.Max(0f, o);
        }

        public static Vector3 Position(Spot p)
        {
            Vector3 at;
            if (p.frame == Frame.RiverBank)
                at = RiverCourse.Edge(p.along, p.side < 0f ? -1 : 1, p.inset);
            else if (p.frame == Frame.RiverLane)
                at = Lane(p.along, p.side < 0f ? -1 : 1, p.inset);
            else
            {
                var route = AlpineRoute.Main;
                if (route == null) return Vector3.positiveInfinity;
                at = route.At(p.along, p.side);
                // on the ground (the route's own height is the walkway's, not the slope's beside it)
                if (Physics.Raycast(at + Vector3.up * 40f, Vector3.down, out var hit, 120f, ~0, QueryTriggerInteraction.Ignore))
                    at = hit.point;
            }
            return at + Vector3.up * p.up;
        }

        /// <summary>
        /// 荷花河 (Eva 2026-11-30): only three sounds are collected on the river: one leaping fish, the frog (placed
        /// above) and one lapping water, spread along the rowing stretch so the music grows as the boat goes. The
        /// stream's own sound nearest each z becomes that element; every other sound of the stream is switched off.
        /// The scene file (Roma's) is untouched: this happens when the space loads.
        /// </summary>
        public struct Keep
        {
            public string scene, id; public SoundKind kind; public float z;
            public float moveZ; public int moveSide; public float moveOffset;   // moveZ > 0: moved to the boat's lane there
        }

        public static readonly Keep[] Keeps =
        {
            // the leaping fish where its goldfish leaps (SceneBuilder put one at each "Leaping Fish", z 576 and 804; Eva:
            // the first). The other goldfish stops leaping (KeepOnlyGarden), so the one that leaps is the one to collect.
            // (moved with its goldfish to 3 m off the boat's line at the same z: at the bank it was out of reach of a passing boat)
            new Keep { scene = SpaceStreamer.River, id = "s2_fish", kind = SoundKind.RiverFish, z = 576f, moveZ = 576f, moveSide = -1, moveOffset = 3f },
            // the lapping water near the start: the stream's own one (its stone stays at z 614), moved up to z 505
            new Keep { scene = SpaceStreamer.River, id = "s2_waves", kind = SoundKind.RiverWave, z = 614f, moveZ = 505f, moveSide = 1, moveOffset = 3f },
        };

        /// <summary>Spaces where only the Sound Garden's sounds are collected (the rest are switched off).</summary>
        public static readonly string[] OnlyGarden = { SpaceStreamer.River };

        static void KeepOnlyGarden(Scene scene)
        {
            var from = new Dictionary<string, Vector3>();
            if (System.Array.IndexOf(OnlyGarden, scene.name) < 0) return;
            var all = new List<SoundSource>();
            foreach (var root in scene.GetRootGameObjects()) all.AddRange(root.GetComponentsInChildren<SoundSource>(true));
            foreach (var k in Keeps)
            {
                if (k.scene != scene.name) continue;
                SoundSource best = null; float bestD = float.MaxValue;
                foreach (var s in all)
                {
                    if (s.kind != k.kind || !string.IsNullOrEmpty(s.gardenId)) continue;
                    float d = Mathf.Abs(s.transform.position.z - k.z);
                    if (d < bestD) { bestD = d; best = s; }
                }
                var e = RhythmBook.Get(k.id);
                if (best == null || e == null) { Debug.LogWarning($"[Lulu] garden: no {k.kind} near z {k.z} in {scene.name} for {k.id}"); continue; }
                best.gardenId = k.id;
                from[k.id] = best.transform.position;
                if (k.moveZ > 0f) best.transform.position = Lane(k.moveZ, k.moveSide, k.moveOffset) + Vector3.up * 0.45f;
                best.displayName = e.name;
                best.fireflyColor = e.color;
                // like the frog: no synth loop of its own before it is collected (the real recording comes only after;
                // until then it calls with the woodblock). Start may have run already when the space was open first.
                best.kind = SoundKind.None;
                best.rawVolume = 0f;
                best.SetRawVolume(0f);
                Debug.Log($"[Lulu] garden: {best.name} at z {best.transform.position.z:F0} is {k.id} ({e.name})");
            }
            // only the kept fish's goldfish leaps, and where the sound now is: its own goldfish (nearest where the sound
            // stood) is copied there (a fresh copy, so it leaps around its new place), every goldfish of the stream stops
            SoundSource fishSrc = null;
            foreach (var s in all) if (s.gardenId == "s2_fish") fishSrc = s;
            FishLeap own = null; float ownD = 6f;
            var leaps = new List<FishLeap>();
            foreach (var root in scene.GetRootGameObjects()) leaps.AddRange(root.GetComponentsInChildren<FishLeap>(true));
            if (fishSrc != null && from.TryGetValue("s2_fish", out var was))
                foreach (var leap in leaps)
                {
                    Vector3 d = leap.transform.position - was; d.y = 0f;
                    if (d.magnitude < ownD) { ownD = d.magnitude; own = leap; }
                }
            foreach (var leap in leaps) leap.gameObject.SetActive(false);
            if (own != null)
            {
                Vector3 at = fishSrc.transform.position; at.y = own.transform.position.y;
                var copy = Object.Instantiate(own.gameObject, at, own.transform.rotation, own.transform.parent);
                copy.name = own.gameObject.name + " (s2_fish)";
                copy.SetActive(true);
                Debug.Log($"[Lulu] garden: the leaping goldfish now leaps at the fish sound, {at}");
            }
            int off = 0;
            foreach (var s in all)
                if (string.IsNullOrEmpty(s.gardenId) && s.gameObject.activeSelf) { s.gameObject.SetActive(false); off++; }
            Debug.Log($"[Lulu] garden: {scene.name} keeps only the Sound Garden's sounds; {off} others switched off");
        }

        static readonly HashSet<int> done = new HashSet<int>();

        /// <summary>Places the elements of every loaded space that has not had them yet.</summary>
        public static void PlaceLoaded()
        {
            for (int i = 0; i < SceneManager.sceneCount; i++) Place(SceneManager.GetSceneAt(i));
        }

        public static void Place(Scene scene)
        {
            if (!scene.isLoaded || done.Contains(scene.handle)) return;
            bool any = false;
            foreach (var p in All) if (p.scene == scene.name) { any = true; break; }
            if (!any) return;
            done.Add(scene.handle);

            var have = new HashSet<string>();
            foreach (var root in scene.GetRootGameObjects())
                foreach (var s in root.GetComponentsInChildren<SoundSource>(true))
                    if (!string.IsNullOrEmpty(s.gardenId)) have.Add(s.gardenId);

            GameObject group = null;
            foreach (var p in All)
            {
                if (p.scene != scene.name || have.Contains(p.id)) continue;
                var e = RhythmBook.Get(p.id);
                Vector3 at = Position(p);
                if (e == null || float.IsInfinity(at.x)) continue;
                if (group == null)
                {
                    group = new GameObject("SoundGarden_Placed");
                    SceneManager.MoveGameObjectToScene(group, scene);
                }
                var go = new GameObject("garden_" + p.id);
                go.transform.SetParent(group.transform, false);
                go.transform.position = at;
                var src = go.AddComponent<SoundSource>();
                src.gardenId = p.id;
                src.displayName = e.name;
                src.kind = SoundKind.None;             // no synth placeholder: it calls with its recording, or the woodblock
                src.fireflyColor = e.color;
                src.radius = p.radius;
                src.optional = true;                   // never in the story's way (Autopilot, chapter gates)
                // on the river it is one of the stream's sounds like the fish and the water: the boat slows beside it
                // and it joins the river's column (Chapter3River.OnJoined)
                if (System.Array.IndexOf(OnlyGarden, scene.name) >= 0) src.special = CalSpecial.Join;
                // something to see where it is (Eva 2026-11-30): the frog on a lily pad on the water, facing the boat coming
                // downstream; its throat puffs on its rhythm (FrogMarker, primitives until there is a model)
                if (p.id == "s2_frog" && p.frame != Frame.MeadowRoute)
                {
                    Vector3 w = at; w.y = RiverCourse.WaterY;
                    FrogMarker.Build(group.transform, w, -RiverCourse.Tangent(p.along));
                }
                Debug.Log($"[Lulu] garden: placed {p.id} ({e.name}) in {scene.name} at {at}");
            }
            KeepOnlyGarden(scene);
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Reset() => done.Clear();
    }
}
