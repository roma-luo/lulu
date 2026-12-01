using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Frames of the Sound Garden's fluid groove, for looking at it (PAINTERLY_RECIPE §11): launch a build with
    ///   -grooveshots "C:/absolute/folder" -autopilot "C:/absolute/folder" -chapter 3 -autopilot-optional -autopilot-speed 1
    ///   [-groovefx "C:/…/groovefx.json"] [-groove-collect-all] [-grooveshots-hold] [-grooveshots-quit]
    /// (-autopilot-speed 1: without it the autopilot runs at 4x and the music's beat with it.)
    /// For each Sound Garden element of the chapter:
    ///   before  when the run comes within shots.beforeDist of its sound (or, with -groove-collect-all, just before it is
    ///           collected): shots.beforeFrames frames, shots.every apart;
    ///   wake    when its wake begins (its music's bar line after collecting): shots.wakeFrames frames, shots.wakeEvery apart;
    ///   after   shots.afterDelay game seconds after that: shots.afterFrames frames, shots.afterEvery apart.
    /// (wakeEvery / afterEvery 0 = every.) The game steps every / sub game seconds per rendered frame while shooting
    /// (Time.captureDeltaTime; the groove's clock follows game time then, its loudness is held at shots.envWhileCapturing).
    /// Frames are named &lt;id&gt;_&lt;before|wake|after&gt;_&lt;NNN&gt;.png.
    ///
    /// Without -grooveshots-hold: the game's own camera, the run goes on as ever (runs queue one after another).
    /// With -grooveshots-hold (a test tool's camera override; nothing changes without it): when the run comes within
    /// shots.beforeDist of a sound, the camera is fixed at the game camera's pose of that moment (moved shots.holdBack back
    /// along its view, shots.holdUp up, shots.holdFov; looking at the middle between the sound and Lulu if shots.holdLookAtSource);
    /// the run creeps up to shots.holdNear of it (in reach to collect it; the boat rowed at shots.holdRow) and then waits there
    /// (Autopilot.HoldStill: no rowing, no steering, no listening); once it has stopped (or after shots.holdSettle s) the before
    /// frames are taken, then it may listen (the listening close-up does not take the camera: the override wins),
    /// collects as ever, the wake and after frames are taken, and only then the run is let go. Given up after shots.holdTimeout
    /// game seconds of listening without collecting.
    /// shots.perElement: per element its own holdBack / holdUp / fov / look at the sound, a turn up or down (lookUp, degrees),
    /// and release ("wake" / "after": the hold ends before that run, whose frames then follow the game camera as the run goes on).
    ///
    /// grooveshots.log: per frame the game time, the groove's phases, the element's level, its front's radius, Lulu's distance
    /// from its origin. After all the chapter's elements it lets the game go on, or quits with -grooveshots-quit.
    /// Tools/groove_sheet.py lays each element's runs out as one sheet (--diff, --compare, --clip).
    /// </summary>
    [DefaultExecutionOrder(-980)]      // after Autopilot (-990), which sets the time scale
    public class GrooveShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string f = Arg("-grooveshots");
            if (string.IsNullOrEmpty(f) || FindAnyObjectByType<GrooveShots>() != null) return;
            var go = new GameObject("GrooveShots");
            DontDestroyOnLoad(go);
            go.AddComponent<GrooveShots>().folder = f;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        static bool Flag(string name) => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), name) >= 0;

        class Run { public GardenElement e; public string kind; public Vector3 origin; public float due; }

        string folder;
        StreamWriter log;
        float started;
        bool shooting, stepping;
        float stepEvery = 0.25f;
        readonly List<Run> queue = new List<Run>();
        readonly HashSet<string> asked = new HashSet<string>();      // "<id>_<kind>" queued or shot
        readonly HashSet<string> done = new HashSet<string>();
        readonly Dictionary<string, Vector3> origins = new Dictionary<string, Vector3>();
        bool quitWhenDone, holdMode;
        Game G => Game.I;
        GrooveFx.Shots S => Groove.Fx.shots;

        // the hold (-grooveshots-hold)
        GardenElement holdE;
        SoundSource holdSrc;
        CamPose holdPose;
        float listenSince = -1f;
        readonly HashSet<string> held = new HashSet<string>();

        void Log(string s) { log?.WriteLine($"{Time.realtimeSinceStartup - started,7:F1}s  game {Time.time,8:F2}  {s}"); }

        void Start()
        {
            started = Time.realtimeSinceStartup;
            folder = Path.GetFullPath(folder);       // an absolute folder, or ScreenCapture writes nothing
            Directory.CreateDirectory(folder);
            log = new StreamWriter(Path.Combine(folder, "grooveshots.log"), false) { AutoFlush = true };
            quitWhenDone = Flag("-grooveshots-quit");
            holdMode = Flag("-grooveshots-hold");
            Autopilot.HoldMode = holdMode;
            Log($"grooveshots start, output {folder}, fluid {Groove.Fx.general.fluid}, every {S.every} / wake {Every("wake")} / after {Every("after")} s x sub {S.sub}, afterDelay {S.afterDelay} s{(holdMode ? $", HOLD (back {S.holdBack}, up {S.holdUp}, fov {S.holdFov}, look at the sound {S.holdLookAtSource})" : "")}");
            SoundGarden.ElementCollected += OnCollected;
            GrooveFluid.WakeBegan += OnWake;
            Application.logMessageReceived += OnLog;
        }

        void OnDestroy()
        {
            SoundGarden.ElementCollected -= OnCollected;
            GrooveFluid.WakeBegan -= OnWake;
            Application.logMessageReceived -= OnLog;
            if (stepping) Time.captureDeltaTime = 0f;
            Autopilot.HoldStill = Autopilot.HoldListen = Autopilot.HoldMode = false; Autopilot.HoldSource = null;
            log?.Dispose();
        }

        float Every(string kind)
        {
            float e = kind == "wake" ? S.wakeEvery : kind == "after" ? S.afterEvery : 0f;
            return Mathf.Max(1f / 120f, e > 0f ? e : S.every);
        }

        void OnLog(string c, string st, LogType t) { if (c.StartsWith("[Lulu] garden") || c.StartsWith("[Lulu] groove")) Log(c); }

        void OnCollected(GardenElement e, Vector3 at)
        {
            origins[e.id] = at;
            Log($"collected {e.id} at {at}");
            if (holdE == e) { Autopilot.HoldListen = false; Log($"hold {e.id}: collected, listening stops"); }
            // a 'before' that never came (it was collected from further than beforeDist): none now, said so
            if (!asked.Contains(e.id + "_before")) Log($"{e.id}: no 'before' run (collected before the run came within reach)");
        }

        void OnWake(GardenElement e, Vector3 at)
        {
            origins[e.id] = at;
            Ask(e, "wake", at, Time.time);
            Ask(e, "after", at, Time.time + S.afterDelay);
        }

        void Ask(GardenElement e, string kind, Vector3 at, float due)
        {
            string key = e.id + "_" + kind;
            if (asked.Contains(key)) return;
            asked.Add(key);
            queue.Add(new Run { e = e, kind = kind, origin = at, due = due });
            Log($"queued {key} for game {due:F1}");
        }

        string ChapterScene()
        {
            if (G == null) return "";
            return SoundGarden.SceneOfChapter.TryGetValue(G.chapter, out var sc) ? sc : "";
        }

        void Update()
        {
            // shooting: game time steps of every / sub per frame (after the autopilot has set its time scale)
            if (shooting)
            {
                Time.timeScale = Game.Paused ? 0f : 1f;
                Time.captureDeltaTime = stepEvery / Mathf.Max(1, S.sub);
                stepping = true;
            }
            else if (stepping) { Time.captureDeltaTime = 0f; stepping = false; }
            if (G == null || G.lulu == null) return;

            string scene = ChapterScene();
            Vector3 l = G.lulu.transform.position;
            if (!string.IsNullOrEmpty(scene))
                foreach (var s in CalibrationManager.Sources)
                {
                    if (s == null) continue;
                    var e = RhythmBook.For(s);
                    if (e == null || e.scene != scene || asked.Contains(e.id + "_before")) continue;
                    if (SoundGarden.I != null && SoundGarden.I.Collected(e)) continue;
                    if (holdMode)
                    {
                        // one at a time, from beforeDist (the run then creeps up to it and stops: Autopilot.HoldStill)
                        if (holdE != null || held.Contains(e.id) || (G.calibration != null && G.calibration.Busy)) continue;
                        if (s.FlatDistance(l) <= S.beforeDist) BeginHold(e, s);
                        continue;
                    }
                    bool near = s.FlatDistance(l) <= S.beforeDist;
                    // -groove-collect-all: just before it is collected
                    var sg = SoundGarden.I;
                    bool soon = sg != null && sg.NextTestCollect == e && sg.NextTestCollectAt > 0f
                                && Time.time >= sg.NextTestCollectAt - (S.beforeFrames * S.every + 1.5f);
                    if (near || soon) Ask(e, "before", s.transform.position, Time.time);
                }

            if (holdE != null) HoldTick();

            if (!shooting)
            {
                Run next = null;
                foreach (var r in queue) if (r.due <= Time.time && (next == null || r.due < next.due)) next = r;
                if (next != null)
                {
                    queue.Remove(next);
                    // (shots.perElement release) this run follows the game camera as the run goes on (the footsteps: she walks)
                    if (holdE != null && next.e == holdE && next.kind == holdRelease)
                    {
                        var pe = PerElementOf(holdE.id);
                        bool keep = pe != null && pe.releaseKeepCamera > 0.5f;
                        Log($"hold {holdE.id}: released before its '{next.kind}' frames, the run goes on{(keep ? " (the camera stays where it was)" : "")}");
                        if (keep) { keptE = holdE; keptPose = holdPose; }
                        EndHold(keep);
                    }
                    StartCoroutine(Shoot(next));
                }
            }

            if (!quitting && !string.IsNullOrEmpty(scene) && AllDone(scene) && !shooting && queue.Count == 0 && holdE == null)
            {
                quitting = true;
                Log($"all of {scene} shot");
                Debug.Log("[GrooveShots] done");
                if (quitWhenDone) StartCoroutine(QuitSoon());
            }
        }

        void BeginHold(GardenElement e, SoundSource s)
        {
            holdE = e; holdSrc = s; listenSince = -1f;
            held.Add(e.id);
            var p = G.cam.FinalPose;
            Vector3 fwd = p.rot * Vector3.forward;
            // (shots.perElement) an element's own camera: what it moves has to be big in the picture (the sky, the lake, a field)
            var pe = PerElementOf(e.id);
            float back = pe != null ? pe.holdBack : S.holdBack, up = pe != null ? pe.holdUp : S.holdUp;
            float fovSet = pe != null && pe.holdFov > 0f ? pe.holdFov : S.holdFov;
            float lookAt = pe != null && pe.lookAtSource >= 0f ? pe.lookAtSource : S.holdLookAtSource;
            Vector3 pos = p.pos - fwd * back + Vector3.up * up;
            float fov = fovSet > 0f ? fovSet : p.fov;
            holdPose = lookAt > 0.5f
                ? CamPose.LookAt(pos, (s.transform.position + G.lulu.transform.position + Vector3.up * 0.6f) * 0.5f, fov)
                : new CamPose(pos, p.rot, fov);
            if (pe != null && Mathf.Abs(pe.lookUp) > 0.01f)
            {
                // turned up (or down) about the view's own horizontal axis, kept level
                Vector3 f = holdPose.rot * Vector3.forward;
                float pitch = Mathf.Asin(Mathf.Clamp(f.y, -1f, 1f)) * Mathf.Rad2Deg;
                float want = Mathf.Clamp(pitch + pe.lookUp, -80f, 80f);
                Vector3 flat = new Vector3(f.x, 0f, f.z);
                if (flat.sqrMagnitude < 1e-6f) flat = Vector3.forward;
                flat.Normalize();
                Vector3 nf = flat * Mathf.Cos(want * Mathf.Deg2Rad) + Vector3.up * Mathf.Sin(want * Mathf.Deg2Rad);
                holdPose = new CamPose(holdPose.pos, Quaternion.LookRotation(nf, Vector3.up), holdPose.fov);
            }
            holdRelease = pe != null ? pe.release ?? "" : "";
            Autopilot.HoldStill = true; Autopilot.HoldListen = false; Autopilot.HoldSource = s;
            holdSince = Time.time; lastHoldPos = G.lulu.transform.position;
            Log($"hold {e.id}: begins {s.FlatDistance(G.lulu.transform.position):F1} m from it (its radius {s.radius:F1}); camera fixed at {holdPose.pos} fov {fov:F0}");
        }

        float holdSince; Vector3 lastHoldPos;
        string holdRelease = "";

        static GrooveFx.PerElement PerElementOf(string id)
        {
            var list = Groove.Fx.shots.perElement;
            if (list == null || string.IsNullOrEmpty(id)) return null;
            foreach (var pe in list) if (pe != null && pe.id == id) return pe;
            return null;
        }

        void HoldTick()
        {
            // the before frames once the run has crept up to it and stopped (or after holdSettle s whatever)
            if (!asked.Contains(holdE.id + "_before"))
            {
                Vector3 lp = G.lulu.transform.position;
                float speed = Time.deltaTime > 0f ? (lp - lastHoldPos).magnitude / Time.deltaTime : 0f;
                lastHoldPos = lp;
                float d = holdSrc != null ? holdSrc.FlatDistance(lp) : 0f;
                bool settled = d <= S.holdNear + 0.3f && speed < 0.15f;
                if (settled || Time.time - holdSince > S.holdSettle)
                {
                    Log($"hold {holdE.id}: {(settled ? "stopped" : "not stopped yet, going on")} {d:F1} m from it (speed {speed:F2} m/s)");
                    Ask(holdE, "before", holdSrc != null ? holdSrc.transform.position : lp, Time.time);
                }
                return;
            }
            // listening is allowed once its before frames are taken
            if (!Autopilot.HoldListen && listenSince < 0f && done.Contains(holdE.id + "_before"))
            {
                Autopilot.HoldListen = true; listenSince = Time.time;
                Log($"hold {holdE.id}: before frames taken, listening");
            }
            bool collected = SoundGarden.I != null && SoundGarden.I.Collected(holdE);
            if (!collected && listenSince >= 0f && Time.time - listenSince > S.holdTimeout)
            {
                Log($"hold {holdE.id}: GIVEN UP, not collected {S.holdTimeout:F0} s after listening began");
                EndHold();
                return;
            }
            if (done.Contains(holdE.id + "_after")) { Log($"hold {holdE.id}: after frames taken, the run goes on"); EndHold(); }
        }

        void EndHold(bool keepCamera = false)
        {
            Autopilot.HoldStill = Autopilot.HoldListen = false; Autopilot.HoldSource = null;
            holdE = null; holdSrc = null; holdRelease = "";
            if (!keepCamera && G != null && G.cam != null) G.cam.ClearOverride(0f);
        }

        // (shots.perElement releaseKeepCamera) the camera kept where it was held after the run is let go, until that element's
        // 'after' frames are taken
        GardenElement keptE;
        CamPose keptPose;

        void LateUpdate()
        {
            if (keptE != null && done.Contains(keptE.id + "_after"))
            {
                Log($"hold {keptE.id}: after frames taken, the camera follows the game again");
                keptE = null;
                if (holdE == null && G != null && G.cam != null) G.cam.ClearOverride(0f);
            }
            // the fixed camera every frame, before LuluCamera (100) evaluates it: any other override (and the listening
            // close-up, which comes before overrides) gives way
            if (holdE != null && G != null && G.cam != null) { var p = holdPose; G.cam.SetOverride(() => p, 0f); }
            else if (keptE != null && G != null && G.cam != null) { var p = keptPose; G.cam.SetOverride(() => p, 0f); }
        }

        bool quitting;

        bool AllDone(string scene)
        {
            int n = 0;
            foreach (var e in RhythmBook.All)
                if (e.scene == scene) { n++; if (!done.Contains(e.id + "_wake") || !done.Contains(e.id + "_after")) return false; }
            return n > 0;
        }

        IEnumerator QuitSoon()
        {
            yield return new WaitForSecondsRealtime(1f);
            log?.Flush();
            Application.Quit();
        }

        IEnumerator Shoot(Run r)
        {
            int frames = r.kind == "before" ? S.beforeFrames : r.kind == "wake" ? S.wakeFrames : S.afterFrames;
            float late = Time.time - r.due;
            stepEvery = Every(r.kind);
            Log($"--- {r.e.id} {r.kind}: {frames} frames every {stepEvery:F4} s{(late > 0.5f ? $" (waited {late:F1} s for the run before)" : "")}");
            shooting = true;
            yield return null;          // the first stepped frame
            for (int k = 0; k < Mathf.Max(1, frames); k++)
            {
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{r.e.id}_{r.kind}_{k:000}.png"));
                var w = GrooveFluid.WakeOf(r.e.id);
                Vector3 o = origins.TryGetValue(r.e.id, out var oo) ? oo : r.origin;
                float dist = G != null && G.lulu != null ? new Vector2(G.lulu.transform.position.x - o.x, G.lulu.transform.position.z - o.z).magnitude : -1f;
                Log($"frame {r.e.id}_{r.kind}_{k:000}  beats {Groove.Beats:F3}  breath {GrooveFluid.Breath.Frac:F3}  leaf {GrooveFluid.Leaf.Frac:F3}  " +
                    $"level {(w != null ? w.level : 0f):F3}  radius {(w != null ? w.radius : 0f):F1}  crest {(w != null ? w.crest : 0f):F2}  " +
                    $"dist {dist:F1}  env {GrooveFluid.Envelope:F2}  gain {GrooveFluid.Gain:F0}  amp {GrooveFluid.Amp(r.e.scene):F2}  fluid {Groove.Fx.general.fluid:F0}  focus {(G != null && G.cam != null ? G.cam.FocusWeight : 0f):F2}");
                int sub = Mathf.Max(1, S.sub);
                for (int i = 0; i < sub; i++) yield return null;
            }
            shooting = false;
            done.Add(r.e.id + "_" + r.kind);
        }
    }
}
