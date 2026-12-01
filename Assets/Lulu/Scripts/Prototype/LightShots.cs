using System.Collections;
using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (2026-12-01) Frames of the sounds' lights and the fireflies, for looking at them (SoundLightFx). Launch a build with
    ///   Lulu.exe -lightshots "C:/absolute/folder" -chapter 1 [-ch1-end] [-lightfx "C:/abs/lightfx.json"] [-light-legacy]
    /// (or -chapter 3, ...). Once the chapter is up (settleSeconds after Lulu and the camera exist) it finds the nearest
    /// uncollected Sound Garden sound (any uncollected sound if none) and records, the game stepping 1/30 s per frame
    /// (Time.captureDeltaTime), 960x540, with the camera fixed by LuluCamera.SetOverride:
    ///   near_NNNN.png   6 m from its light, level with it, looking at it
    ///   far_NNNN.png    25 m from it
    ///   close_NNNN.png  2 m from it
    ///   flies_NNNN.png  the firefly queue from 3 m to Lulu's side and behind (a queue of 24 added if there is none)
    /// "Its light" is where it shows from where Lulu stands: the test orb (SoundGarden.orbHeight up) when the test orbs are
    /// on, else its own light's centre. The near glow shows only with Lulu within the sound's radius and the beacon only
    /// 3.5 m .. 40 m from Lulu (Lulu is not moved), so what is seen is what the player sees from where Lulu is.
    /// lightshots.log: what was found, each segment's camera, legacy on or off. Quits when done.
    /// </summary>
    [DefaultExecutionOrder(50)]      // its LateUpdate before LuluCamera's (100): the override is in place when the camera reads it
    public class LightShots : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string f = Arg("-lightshots");
            if (string.IsNullOrEmpty(f) || FindAnyObjectByType<LightShots>() != null) return;
            var go = new GameObject("LightShots");
            DontDestroyOnLoad(go);
            go.AddComponent<LightShots>().folder = f;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        [Tooltip("Seconds (real) after Lulu and the camera exist before anything is looked for")] public float settleSeconds = 8f;
        [Tooltip("Give up looking for a sound after this many seconds (real)")] public float findTimeout = 90f;
        [Tooltip("Seconds of game time per segment")] public float segmentSeconds = 5f;
        [Tooltip("Frames per second of game time")] public int fps = 30;
        [Tooltip("Frames to let a fixed camera settle before recording")] public int settleFrames = 20;

        string folder;
        StreamWriter log;
        float started;
        bool hold;
        CamPose pose;

        void Log(string s) { log?.WriteLine($"{Time.realtimeSinceStartup - started,7:F1}s  game {Time.time,8:F2}  {s}"); }

        void Start()
        {
            started = Time.realtimeSinceStartup;
            folder = Path.GetFullPath(folder);       // an absolute folder, or ScreenCapture writes nothing
            Directory.CreateDirectory(folder);
            log = new StreamWriter(Path.Combine(folder, "lightshots.log"), false) { AutoFlush = true };
            Screen.SetResolution(960, 540, FullScreenMode.Windowed);
            Log($"lightshots start, output {folder}, legacy {SoundLightFx.Legacy}, test orbs {SoundGarden.TestOrbs}, overTestOrbs {SoundLightFx.Fx.overTestOrbs}");
            StartCoroutine(Run());
        }

        void OnDestroy()
        {
            Time.captureDeltaTime = 0f;
            log?.Dispose();
        }

        void LateUpdate()
        {
            var g = Game.I;
            if (hold && g != null && g.cam != null) { var p = pose; g.cam.SetOverride(() => p, 0f); }
        }

        IEnumerator Run()
        {
            // the chapter up
            float t0 = Time.realtimeSinceStartup;
            while (Game.I == null || Game.I.lulu == null || Game.I.cam == null)
            {
                if (Time.realtimeSinceStartup - t0 > findTimeout) { Log("no Lulu / camera: giving up"); yield return Quit(); yield break; }
                yield return null;
            }
            yield return new WaitForSecondsRealtime(settleSeconds);

            // the nearest uncollected sound
            SoundSource src = null;
            t0 = Time.realtimeSinceStartup;
            while (src == null && Time.realtimeSinceStartup - t0 < findTimeout)
            {
                src = Nearest(true);
                if (src == null && Time.realtimeSinceStartup - t0 > findTimeout * 0.5f) src = Nearest(false);
                if (src == null) yield return new WaitForSecondsRealtime(0.5f);
            }

            var G = Game.I;
            if (src == null) Log("no uncollected sound found: no light segments");
            else
            {
                var e = RhythmBook.For(src);
                Vector3 light = LightPoint(src);
                Vector3 lp = G.lulu.transform.position;
                Log($"sound {(e != null ? e.id : src.displayName)} at {src.transform.position}, its light at {light}, {src.FlatDistance(lp):F1} m from Lulu");
                Vector3 dir = Flat(lp - light);
                if (dir.sqrMagnitude < 0.01f) dir = Flat(-(G.cam.FinalPose.rot * Vector3.forward));
                if (dir.sqrMagnitude < 0.01f) dir = Vector3.back;
                dir.Normalize();
                // from Lulu's side of it, a little off to the side so she is not straight in the way
                Vector3 side = Quaternion.Euler(0f, 25f, 0f) * dir;
                yield return Segment("near", Place(light + side * 6f, light, 0.3f), light);
                yield return Segment("far", Place(light + side * 25f + Vector3.up * 2f, light, 1.5f), light);
                yield return Segment("close", Place(light + side * 2f, light, 0.3f), light);
            }

            // the fireflies
            var sw = FireflySwarm.I;
            if (sw != null)
            {
                int live = 0;
                foreach (var c in sw.columns) if (!c.absorbed) live += c.Count;
                if (live == 0)
                {
                    sw.AddColumn("lightshots", SoundKind.None, FireflySwarm.White, 24);
                    Log("the queue was empty: 24 added");
                    yield return new WaitForSecondsRealtime(2f);      // they find their places
                }
                if (sw.oranges.Count == 0) { sw.AddOrange(sw.QueueTail, OrangeMode.Trail); Log("no orange: one added at the queue's tail"); }
                // 3 m from Lulu, to her right and a little behind, looking at the queue over her shoulder
                System.Func<CamPose> flies = () =>
                {
                    var lt = G.lulu.transform;
                    return CamPose.LookAt(lt.position - lt.forward * 1.2f + lt.right * 2.7f + Vector3.up * 1.6f,
                                          lt.position + Vector3.up * 1.7f - lt.forward * 1.6f, 50f);
                };
                hold = true;
                pose = flies();
                Log($"--- flies: camera {pose.pos}, {sw.EntityCount} fireflies");
                yield return Record("flies", flies);
            }
            else Log("no FireflySwarm: no fireflies segment");

            yield return Quit();
        }

        IEnumerator Quit()
        {
            hold = false;
            Time.captureDeltaTime = 0f;
            Log("done");
            Debug.Log("[LightShots] done");
            yield return new WaitForSecondsRealtime(1f);
            log?.Flush();
            Application.Quit();
        }

        static Vector3 Flat(Vector3 v) => new Vector3(v.x, 0f, v.z);

        /// <summary>The nearest uncollected sound to Lulu (garden sounds only, or any).</summary>
        static SoundSource Nearest(bool garden)
        {
            var g = Game.I;
            if (g == null || g.lulu == null) return null;
            Vector3 p = g.lulu.transform.position;
            SoundSource best = null; float bd = float.MaxValue;
            foreach (var s in CalibrationManager.Sources)
            {
                if (s == null || s.collected || !s.isActiveAndEnabled || (garden && !s.available)) continue;
                var e = RhythmBook.For(s);
                if (garden && e == null) continue;
                if (e != null && SoundGarden.I != null && SoundGarden.I.Collected(e)) continue;
                float d = s.FlatDistance(p);
                if (d < bd) { bd = d; best = s; }
            }
            return best;
        }

        /// <summary>Where the sound's light shows: the test orb when it is the one drawn, else its own light.</summary>
        static Vector3 LightPoint(SoundSource s)
        {
            if (SoundGarden.TestOrbs && SoundGarden.I != null) return s.transform.position + Vector3.up * SoundGarden.I.orbHeight;
            return s.transform.position + Vector3.up * SoundLightFx.Fx.glow.height;
        }

        /// <summary>A camera pose at `pos` looking at `at`, kept `clear` m over the ground under it.</summary>
        static CamPose Place(Vector3 pos, Vector3 at, float clear)
        {
            if (Physics.Raycast(pos + Vector3.up * 200f, Vector3.down, out var hit, 400f, ~(1 << 2), QueryTriggerInteraction.Ignore))
                if (pos.y < hit.point.y + clear) pos.y = hit.point.y + clear;
            return CamPose.LookAt(pos, at, 50f);
        }

        IEnumerator Segment(string name, CamPose p, Vector3 light)
        {
            hold = true;
            pose = p;
            Log($"--- {name}: camera {p.pos}, {Vector3.Distance(p.pos, light):F1} m from the light");
            yield return Record(name, null);
        }

        IEnumerator Record(string name, System.Func<CamPose> follow)
        {
            Time.timeScale = 1f;
            Time.captureDeltaTime = 1f / Mathf.Max(1, fps);
            for (int i = 0; i < settleFrames; i++) { if (follow != null) pose = follow(); yield return null; }
            int frames = Mathf.RoundToInt(segmentSeconds * fps);
            for (int k = 0; k < frames; k++)
            {
                if (follow != null) pose = follow();
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot(Path.Combine(folder, $"{name}_{k:0000}.png"));
                yield return null;
            }
            Time.captureDeltaTime = 0f;
            Log($"{name}: {frames} frames");
        }
    }
}
