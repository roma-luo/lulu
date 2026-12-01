using System.Collections;
using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// A diagnostic for the boat's marks on the water (BoatWater): launch a build with
    ///   -boatshots "C:/absolute/folder"  [-autopilot "C:/absolute/run"] [-chapter 3 | -chapter 4] [-boatfx "C:/…/boatfx.json"]
    /// Once Lulu rows (Boat state Rowing, under way) it waits shots.settle game seconds, then shoots, each a run of
    /// shots.frames pictures shots.every game seconds apart (the game steps every / sub seconds per rendered frame while
    /// shooting, whatever -autopilot-speed is):
    ///   a_*  from behind and above the boat (the whole boat, both oars, the water round them);
    ///   b_*  close by one oar's blade (shots.bSide);
    ///   c_*  the game's own camera;
    ///   d_*  it steers the boat across into the nearer bank and shoots from behind and higher, from shots.bumpStartDist
    ///        before the bank until shots.bumpAfter after the bump (Boat.Bumped; without that event, when the boat meets the
    ///        lane's edge, a bump of 0.6 is made by hand: logged "synthetic").
    /// Then it quits (-boatshots-stay: it does not, and the autopilot carries on). boatshots.log in the folder lists every
    /// shot (game time, the boat, each blade's depth) and every mark BoatWater made, so the cause can be checked against
    /// the picture. The cameras are LuluCamera's override (the game's one camera), only while this runs. ~150 pictures.
    /// The input: rowing is kept on (W) while shooting so it also works without -autopilot; the autopilot's steering stays.
    /// </summary>
    [DefaultExecutionOrder(-980)]      // after Autopilot (-990) has written LuluInput, before Boat (0) reads it
    public class BoatShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string f = Arg("-boatshots");
            if (string.IsNullOrEmpty(f) || FindAnyObjectByType<BoatShots>() != null) return;
            var go = new GameObject("BoatShots");
            DontDestroyOnLoad(go);
            go.AddComponent<BoatShots>().folder = f;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        string folder;
        StreamWriter log;
        float started;
        bool shooting, steering;
        int steerSide = 1, keepSide = 1;
        System.Func<CamPose> pose;
        Boat boat;
        Game G => Game.I;
        BoatShotParams S => BoatWater.I != null ? BoatWater.I.p.shots : new BoatShotParams();

        void Log(string s) { log?.WriteLine($"{Time.realtimeSinceStartup - started,7:F1}s  game {Time.time,8:F2}  {s}"); }

        void OnDestroy()
        {
            BoatWater.Emitted -= OnMark;
            log?.Dispose();
        }

        void OnMark(string kind, int side, Vector3 at)
        {
            if (shooting || steering) Log($"mark {kind} side {side} at ({at.x:F2}, {at.y:F3}, {at.z:F2})");
        }

        IEnumerator Start()
        {
            started = Time.realtimeSinceStartup;
            // an absolute folder, or ScreenCapture writes nothing (it puts a relative one under Lulu_Data)
            folder = Path.GetFullPath(folder);
            Directory.CreateDirectory(folder);
            log = new StreamWriter(Path.Combine(folder, "boatshots.log"), false) { AutoFlush = true };
            Log($"boatshots start, output {folder}");
            BoatWater.Emitted += OnMark;
            Application.logMessageReceived += (c, st, t) => { if (c.StartsWith("[Lulu] BoatWater")) Log(c); };

            // wait for her to row
            float nextNote = 0f;
            while (true)
            {
                boat = BoatWater.I != null ? BoatWater.I.Boat : null;
                bool rowing = G != null && G.lulu != null && boat != null && boat.state == Boat.State.Rowing && G.lulu.mode == MoveMode.Boat && boat.Speed > 0.4f;
                if (rowing) break;
                if (Time.unscaledTime > nextNote)
                {
                    nextNote = Time.unscaledTime + 10f;
                    Log($"waiting for rowing: boat {(boat != null ? boat.state + $" speed {boat.Speed:F2}" : "none")}, lulu {(G != null && G.lulu != null ? G.lulu.mode.ToString() : "-")}");
                }
                yield return null;
            }
            Log($"rowing at {boat.transform.position} ({(boat.lane != null ? boat.Lane.Name : "river")}), settling {S.settle} s");
            float t0 = Time.time;
            while (Time.time - t0 < S.settle) yield return null;

            var bw = BoatWater.I;
            Log($"hull: half beam {bw.HalfBeam:F2}; water y {bw.WaterY:F3}; finish {(bw.Space < 0.5f ? "river" : "gorge")} ({bw.Space:F2}); Boat.Bumped {(bw.HasBumpEvent ? "found" : "MISSING (bumps faked)")}");

            yield return Run("a", () => Pose(S.aPos, S.aLook, S.aFov, 1));
            keepSide = S.bSide >= 0 ? 1 : -1;
            yield return Run("b", () => Pose(S.bPos, S.bLook, S.bFov, keepSide));
            yield return Run("c", null);
            yield return Bump();

            Log("counts: " + string.Join(", ", System.Linq.Enumerable.Select(bw.counts, kv => kv.Key + " " + kv.Value)));
            Log("boatshots done");
            Debug.Log("[BoatShots] done");
            if (System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-boatshots-stay") < 0) Application.Quit();
        }

        // a pose in the boat's flat frame: x right (x side), y up from the water, z forward
        CamPose Pose(Vector3 from, Vector3 at, float fov, int side)
        {
            if (boat == null) return G.cam.FinalPose;
            Vector3 f = boat.transform.forward; f.y = 0f; f = f.sqrMagnitude > 1e-6f ? f.normalized : Vector3.forward;
            Vector3 r = new Vector3(f.z, 0f, -f.x);
            Vector3 o = boat.transform.position; o.y = BoatWater.I != null ? BoatWater.I.WaterY : o.y;
            Vector3 P(Vector3 v) => o + r * (v.x * side) + Vector3.up * v.y + f * v.z;
            return CamPose.LookAt(P(from), P(at), fov);
        }

        IEnumerator Run(string name, System.Func<CamPose> fn)
        {
            var s = S;
            pose = fn;
            if (fn == null) G.cam.ClearOverride(0f);
            shooting = true;
            Log($"--- {name}: {s.frames} shots every {s.every} s");
            for (int k = 0; k < Mathf.Max(1, s.frames); k++)
            {
                yield return Shoot(name, k);
                if (boat == null || boat.state != Boat.State.Rowing) { Log($"{name}: the boat stopped rowing ({(boat != null ? boat.state.ToString() : "gone")}), ending this run"); break; }
            }
            shooting = false;
            pose = null;
            G.cam.ClearOverride(0f);
        }

        // (2026-12-01) -boatshots-field or shots.fieldDebug: each shot is followed one frame later by the same view with the
        // ripple field drawn as grey on the water (WaterRipples), <run>dbg_<n>.png
        bool FieldPairs => S.fieldDebug || System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-boatshots-field") >= 0;

        IEnumerator Shoot(string name, int k)
        {
            var s = S;
            // one shot this frame (taken at its end), then sub frames of every / sub game seconds each
            ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{name}_{k:000}.png"));
            Log($"shot {name}_{k:000}  boat {boat.state} speed {boat.Speed:F2} at ({boat.transform.position.x:F2}, {boat.transform.position.z:F2})  {Blades()}  marks {BoatWater.I.Count}");
            if (k % 12 == 0 && WaterRipples.I != null) Log(WaterRipples.I.Probe());
            int sub = Mathf.Max(1, s.sub);
            int i = 0;
            if (FieldPairs && sub >= 2)
            {
                // the normal shot is taken at the end of this frame; the next frame draws the field and is taken too
                yield return null; i++;
                bool was = WaterRipples.ForceDebug;
                WaterRipples.ForceDebug = true;
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{name}dbg_{k:000}.png"));
                yield return null; i++;
                WaterRipples.ForceDebug = was;
            }
            for (; i < sub; i++) yield return null;
        }

        string Blades()
        {
            var w = BoatWater.I;
            if (boat == null || w == null) return "";
            string B(int side) => $"{w.BladeDepth(side) * 100f:+0;-0}cm{(w.BladeIn(side) ? " in" : "")}";
            return $"blade tip under the surface: L {B(-1)}, R {B(1)}";
        }

        IEnumerator Bump()
        {
            var s = S;
            if (boat == null || boat.state != Boat.State.Rowing) { Log("bump: not rowing, skipped"); yield break; }
            var L = boat.Lane;
            float across = L.Across(boat.transform.position);
            float sAlong = L.Along(boat.transform.position);
            // towards the nearer bank
            float roomL = L.SideWidth(sAlong, -1) + across, roomR = L.SideWidth(sAlong, 1) - across;
            steerSide = roomR <= roomL ? 1 : -1;
            Log($"--- d: steering {(steerSide > 0 ? "right" : "left")} into the bank (room left {roomL:F1} m, right {roomR:F1} m)");
            steering = true;
            float t0 = Time.time, bumpAt = -1f;
            float lastBump = BoatWater.I.LastBumpTime;
            int k = 0;
            bool on = false;
            while (true)
            {
                float a = L.Across(boat.transform.position), sa = L.Along(boat.transform.position);
                float room = L.SideWidth(sa, steerSide) - 0.9f;       // as Boat: it slides along the bank this far in
                float left = room - a * steerSide;
                if (bumpAt < 0f && BoatWater.I.LastBumpTime > lastBump) { bumpAt = Time.time; Log("bump (Boat.Bumped)"); }
                if (bumpAt < 0f && !BoatWater.I.HasBumpEvent && left < 0.03f)
                {
                    Vector3 r = boat.Lane.Right(sa);
                    Vector3 at = boat.transform.position + r * steerSide * BoatWater.I.HalfBeam;
                    BoatWater.I.Bump(at, -r * steerSide, 0.6f);
                    bumpAt = Time.time; Log($"bump (synthetic, no Boat.Bumped) at {at}");
                }
                if (!on && (left < s.bumpStartDist || bumpAt >= 0f))
                {
                    on = true; shooting = true;
                    pose = () => Pose(s.bumpPos, s.bumpLook, s.bumpFov, steerSide);
                    Log($"d: shooting from {left:F2} m off the bank");
                }
                if (on)
                {
                    if (k >= s.bumpFrames || (bumpAt >= 0f && Time.time - bumpAt > s.bumpAfter)) break;
                    yield return Shoot("d", k++);
                }
                else yield return null;
                if (Time.time - t0 > s.bumpTimeout && bumpAt < 0f && !on) { Log("d: never reached the bank, giving up"); break; }
                if (boat == null || boat.state != Boat.State.Rowing) { Log("d: the boat stopped rowing"); break; }
            }
            steering = false; shooting = false; pose = null;
            G.cam.ClearOverride(0f);
            if (bumpAt < 0f) Log("d: no bump happened");
        }

        bool stepping;

        void Update()
        {
            // shooting: game time steps of every / sub per frame, whatever the autopilot's speed (it sets the time scale
            // at -990; this comes after it)
            if (shooting)
            {
                Time.timeScale = Game.Paused ? 0f : 1f;
                Time.captureDeltaTime = S.every / Mathf.Max(1, S.sub);
                stepping = true;
            }
            else if (stepping) { Time.captureDeltaTime = 0f; stepping = false; }
            if (!shooting && !steering) return;
            if (Game.Paused || LuluInput.Blocked || boat == null || boat.state != Boat.State.Rowing) return;
            var m = LuluInput.Move;
            if (steering) m = new Vector2(steerSide, 1f);
            else m.y = 1f;                   // keep her rowing
            LuluInput.Move = m;
            LuluInput.ForwardHeld = true;
        }

        void LateUpdate()
        {
            // the pose every frame, before LuluCamera (100) evaluates it: anything else's override this frame gives way
            if (pose != null && G != null && G.cam != null) G.cam.SetOverride(pose, 0f);
        }
    }
}
