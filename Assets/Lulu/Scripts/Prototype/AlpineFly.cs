using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The alpine lab walked by a program instead of a person (-alpinefly "abs dir" [-alpine-speed 2]): the real Lulu
    /// controller and LuluCamera, fed movement input (as the Autopilot does) to jog along the route from the start to
    /// 3 m before the cliff tip. Every 20 m a screenshot fly_<m>.png; at s = 100, 200, 300 a stop and the camera turned
    /// round her in four steps (fly_<m>_yaw<deg>.png). Every frame's time is kept: done.txt has the mean, the worst 1 %,
    /// the longest frame and the frames over 25 ms (the hitches of the grass filling in), and whether she got stuck,
    /// fell or went through the ground. Added by AlpineDirector.
    /// </summary>
    [DefaultExecutionOrder(-985)]        // after LuluInput.Poll (-1000), before LuluController (0)
    public class AlpineFly : MonoBehaviour
    {
        public string dir;
        public AlpineDirector director;
        public float speed = 1f;

        Vector3[] pts; Vector3[] tans; float[] ss;
        int idx;
        Vector2 move;
        bool driving;
        float lookYaw;
        bool turnHold;
        readonly List<float> walkFrames = new List<float>();
        readonly StringBuilder log = new StringBuilder();
        int stuckCount, fellCount, throughCount;

        void Start()
        {
            var P = director.P;
            int n = (int)P.F("route.points.count", 0f);
            pts = new Vector3[n]; tans = new Vector3[n]; ss = new float[n];
            for (int i = 0; i < n; i++)
            {
                pts[i] = P.V3("route.points." + i + ".p", Vector3.zero);
                tans[i] = P.V3("route.points." + i + ".tangent", Vector3.forward);
                ss[i] = P.F("route.points." + i + ".s", i * 2f);
            }
            StartCoroutine(Run());
        }

        /// <summary>Lulu's progress along the route (m): the nearest route point, searched near the last one.</summary>
        float Progress(Vector3 p)
        {
            int best = idx; float bd = float.MaxValue;
            for (int i = Mathf.Max(0, idx - 15); i < Mathf.Min(pts.Length, idx + 30); i++)
            {
                float d = (new Vector2(pts[i].x - p.x, pts[i].z - p.z)).sqrMagnitude;
                if (d < bd) { bd = d; best = i; }
            }
            idx = best;
            return ss[best];
        }

        Vector3 PointAt(float s)
        {
            int i = 0;
            while (i < ss.Length - 2 && ss[i + 1] < s) i++;
            float t = Mathf.Clamp01((s - ss[i]) / Mathf.Max(ss[i + 1] - ss[i], 1e-3f));
            return Vector3.Lerp(pts[i], pts[i + 1], t);
        }

        void Update()
        {
            if (!driving) return;
            // our input wins over the real keyboard and mouse: nothing on this machine steers the run
            LuluInput.Move = move;
            LuluInput.Jog = true;
            LuluInput.Look = Vector2.zero; LuluInput.RawMouseDelta = Vector2.zero;
        }

        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(dir, name));
            yield return null;
            skipFrames = 3;
        }
        int skipFrames;
        readonly List<string> longOnes = new List<string>();

        IEnumerator Run()
        {
            Directory.CreateDirectory(dir);
            while (Game.I == null || Game.I.lulu == null || Game.I.cam == null) yield return null;
            var g = Game.I;
            var lulu = g.lulu;
            var cam = g.cam;
            // warm up before the clock starts: every material has drawn, the cells round her are filled, and a GC
            yield return new WaitForSecondsRealtime(2f);
            float tw = Time.realtimeSinceStartup;
            while (director.flora != null && director.flora.Pending > 0 && Time.realtimeSinceStartup - tw < 30f) yield return null;
            for (int f = 0; f < 60; f++) yield return null;
            // look all the way round once, so every static piece (and its textures) has been drawn before the clock runs
            float yawStart = cam.yaw;
            for (int k = 1; k <= 8; k++) { cam.yaw = yawStart + 45f * k; for (int f = 0; f < 4; f++) yield return null; }
            cam.yaw = yawStart;
            for (int f = 0; f < 20; f++) yield return null;
            System.GC.Collect();
            yield return null; yield return null;
            Time.timeScale = speed;
            float length = director.P.F("route.length", 399f);
            float endS = length - 3f;
            float minY = float.MaxValue; foreach (var p in pts) minY = Mathf.Min(minY, p.y);
            float nextShot = 0f;
            var stops = new List<float> { 100f, 200f, 300f };
            float t0 = Time.realtimeSinceStartup, lastCheck = t0, lastS = 0f;
            driving = true;
            log.Append($"speed x{speed}, route {length:0.0} m, end at s = {endS:0.0}\n");
            while (true)
            {
                Vector3 lp = lulu.transform.position;
                float s = Progress(lp);
                if (s >= endS) break;
                if (Time.realtimeSinceStartup - t0 > 600f) { log.Append($"TIMEOUT at s = {s:0.0}\n"); break; }
                // aim 5 m ahead along the route; the camera swings round behind, movement relative to it
                Vector3 target = PointAt(s + 5f);
                Vector3 d = target - lp; d.y = 0f;
                float want = Quaternion.LookRotation(d.sqrMagnitude > 1e-4f ? d : lulu.transform.forward).eulerAngles.y;
                cam.yaw = Mathf.LerpAngle(cam.yaw, want, Time.unscaledDeltaTime * 3f);
                float ang = Mathf.DeltaAngle(cam.transform.eulerAngles.y, want) * Mathf.Deg2Rad;
                move = new Vector2(Mathf.Sin(ang), Mathf.Cos(ang));
                // (the frames that wrote a screenshot are not the game's: encoding a PNG takes 20-40 ms)
                if (skipFrames > 0) skipFrames--;
                else
                {
                    walkFrames.Add(Time.unscaledDeltaTime);
                    if (Time.unscaledDeltaTime > 0.02f && longOnes.Count < 20) longOnes.Add($"{Time.unscaledDeltaTime * 1000f:0.0} ms at s = {s:0.0}");
                }
                // stuck: less than 0.5 m of progress in 4 real seconds
                if (Time.realtimeSinceStartup - lastCheck > 4f)
                {
                    if (s - lastS < 0.5f)
                    {
                        stuckCount++;
                        log.Append($"STUCK at s = {s:0.0} ({lp.x:0.0}, {lp.y:0.0}, {lp.z:0.0}); nudged 2 m on\n");
                        lulu.Teleport(PointAt(s + 2f) + Vector3.up * 0.5f, want);
                    }
                    lastS = s; lastCheck = Time.realtimeSinceStartup;
                }
                if (lp.y < minY - 25f) { fellCount++; log.Append($"FELL at s = {s:0.0}: y {lp.y:0.0}\n"); }
                if (Physics.Raycast(new Vector3(lp.x, lp.y + 30f, lp.z), Vector3.down, out var hit, 60f, 1 << 8) && lp.y < hit.point.y - 0.5f)
                {
                    throughCount++;
                    if (throughCount < 5) log.Append($"THROUGH THE GROUND at s = {s:0.0}: y {lp.y:0.00}, ground {hit.point.y:0.00}\n");
                }
                if (s >= nextShot)
                {
                    yield return Shot($"fly_{Mathf.RoundToInt(nextShot):000}.png");
                    nextShot += 20f;
                    continue;
                }
                if (stops.Count > 0 && s >= stops[0])
                {
                    float at = stops[0]; stops.RemoveAt(0);
                    move = Vector2.zero;
                    float yaw0 = cam.yaw;
                    for (int k = 0; k < 4; k++)
                    {
                        cam.yaw = yaw0 + 90f * k;
                        for (int f = 0; f < 40; f++) { cam.yaw = yaw0 + 90f * k; yield return null; }
                        yield return Shot($"fly_{Mathf.RoundToInt(at):000}_yaw{90 * k:000}.png");
                    }
                    cam.yaw = yaw0;
                    lastCheck = Time.realtimeSinceStartup; lastS = Progress(lulu.transform.position);
                    continue;
                }
                yield return null;
            }
            driving = false;
            move = Vector2.zero;
            LuluInput.Move = Vector2.zero;
            Time.timeScale = 1f;
            yield return new WaitForSecondsRealtime(1f);
            yield return Shot("fly_end.png");

            // the frame times while walking (the stops and the shot frames themselves left out)
            var ft = new List<float>(walkFrames);
            ft.Sort();
            float mean = 0f; foreach (var x in ft) mean += x; mean /= Mathf.Max(ft.Count, 1);
            int worstN = Mathf.Max(1, ft.Count / 100);
            float worst = 0f; for (int i = ft.Count - worstN; i < ft.Count; i++) worst += ft[i]; worst /= worstN;
            int over25 = 0; foreach (var x in ft) if (x > 0.025f) over25++;
            float longest = ft.Count > 0 ? ft[ft.Count - 1] : 0f;
            log.Append($"frames {ft.Count}: mean {mean * 1000f:0.0} ms ({1f / Mathf.Max(mean, 1e-4f):0} fps), worst 1 % {worst * 1000f:0.0} ms, longest {longest * 1000f:0.0} ms, over 25 ms: {over25}\n");
            log.Append($"stuck {stuckCount}, fell {fellCount}, through the ground {throughCount} (frames)\n");
            if (longOnes.Count > 0) log.Append("frames over 20 ms (first 20): ").Append(string.Join("; ", longOnes)).Append('\n');
            log.Append($"real time {Time.realtimeSinceStartup - t0:0.0} s at {Screen.width}x{Screen.height}\n");
            if (director.flora != null) log.Append($"flora: built {director.flora.TotalInstances}, cap {director.flora.maxInstances}, build_ms {director.flora.buildMs}\n");
            File.WriteAllText(Path.Combine(dir, "done.txt"), log.ToString());
            Debug.Log("[Alpine] fly done\n" + log);
            yield return new WaitForSecondsRealtime(0.5f);
            Application.Quit();
        }
    }
}
