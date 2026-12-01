using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Lulu
{
    /// <summary>
    /// Walk the whole world with no story running: every space loaded at once, nothing gated, to test the layout,
    /// the connections between spaces and the sense of distance. The story and its chapters are untouched.
    /// Start with  -explore  or Game.startChapter = Explore.
    ///   WASD walk · Shift jog · Ctrl hurry (×6) · F fly (Q/E down/up) · 1–8 jump to a place · M hide the map
    /// The route walked is written to playtest_logs/explore_path.csv.
    /// </summary>
    public class ExploreDirector : MonoBehaviour
    {
        struct Place { public string name; public Vector3 pos; public Place(string n, Vector3 p) { name = n; pos = p; } }
        static readonly Place[] places =
        {
            // chapter 1, the alpine meadow (2026-11-21; route s 12, s 300, the cliff tip s 393; AlpineRoute)
            new Place("Meadow start", new Vector3(2.35f, 0.5f, 11.77f)),
            new Place("Crest", new Vector3(12.6f, -36f, 264.2f)),
            new Place("Cliff tip", new Vector3(3.4f, -47.6f, 355.5f)),
            new Place("Library door", new Vector3(0, 9, 400)),
            new Place("Library back door", new Vector3(0, 9, 458)),
            new Place("Dock", new Vector3(0, 7, 471)),
            new Place("End of the rowing stretch", new Vector3(0, 8, RiverCourse.RowEndZ)),
        };
        // for the strip map: where each space runs along the world's length (2026-11-25, TECH_PLAN §3)
        static readonly (string name, float z0, float z1, Color c)[] spaces =
        {
            ("Meadow", -30, 362, new Color(0.45f, 0.62f, 0.32f)),
            ("Library", 360, 468, new Color(0.85f, 0.82f, 0.72f)),
            ("River", 468, RiverCourse.EndZ, new Color(0.3f, 0.55f, 0.7f)),
            ("Gorge", RiverCourse.EndZ, 1570, new Color(0.78f, 0.6f, 0.42f)),
            ("Night desert", 1570, 2200, new Color(0.2f, 0.24f, 0.4f)),
        };

        Game G => Game.I;
        bool fly, map = true, ready;
        float walked; Vector3 last; float startTime, logTimer;
        StreamWriter log;

        IEnumerator Start()
        {
            G.SetChapter(Chapter.Explore);
            G.calibration.allowSessions = false;
            G.soundBookAllowed = false;
            PostFX.I.FadeFromBlack(0f);
            yield return G.streamer.WaitLoaded(SpaceStreamer.Wasteland);
            yield return G.streamer.WaitLoaded(SpaceStreamer.Library);
            yield return G.streamer.WaitLoaded(SpaceStreamer.River);
            // (2026-11-25: the gorge and the night desert in place of the hall and the tower; each is skipped while it is not built)
            yield return G.streamer.WaitLoaded(SpaceStreamer.Gorge);
            yield return G.streamer.WaitLoaded(SpaceStreamer.NightDesert);
            // every story gate opens: the world is one walk from end to end
            foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
                if (t.name.StartsWith("StoryGate")) t.gameObject.SetActive(false);
            foreach (var z in FindObjectsByType<Zone>(FindObjectsSortMode.None)) z.enabled = false;
            G.lulu.Teleport(places[0].pos, 0f);
            G.lulu.mode = MoveMode.Walk;
            G.cam.SnapBehind();
            G.timeOfDay.SetGoal(0.25f, true);
            LuluAudio.Loop(Synth.WindLoop(false), null, 0.4f, Bus.World, false);
            last = G.lulu.transform.position;
            startTime = Time.time;
            try
            {
                log = new StreamWriter(Path.Combine(PrototypeLog.Folder, "explore_path.csv"), true) { AutoFlush = true };
                log.WriteLine("seconds,x,y,z,space");
            }
            catch { }
            ready = true;
            Debug.Log("[Lulu] explore: all spaces loaded");
        }

        void Update()
        {
            if (!ready) return;
            var kb = Keyboard.current;
            var l = G.lulu;
            if (kb != null)
            {
                if (kb.mKey.wasPressedThisFrame) map = !map;
                if (kb.fKey.wasPressedThisFrame) SetFly(!fly);
                int n = LuluInput.NumberDown;
                if (n >= 1 && n <= places.Length && !LuluInput.Blocked) JumpTo(n - 1);
                l.speedScale = kb.leftCtrlKey.isPressed ? 6f : 1f;
            }
            if (fly) Fly(kb);
            var p = l.transform.position;
            walked += Vector3.Distance(new Vector3(p.x, 0, p.z), new Vector3(last.x, 0, last.z));
            last = p;
            logTimer -= Time.deltaTime;
            if (logTimer <= 0f) { logTimer = 2f; log?.WriteLine($"{Time.time - startTime:F0},{p.x:F1},{p.y:F1},{p.z:F1},{SpaceAt(p.z)}"); }
            // the sky moves along the walk, morning at the start to night at the tower
            G.timeOfDay.goal = Mathf.Lerp(0.05f, 0.9f, Mathf.InverseLerp(0f, World.TowerAxis.z, p.z));
            G.timeOfDay.easeSpeed = 0.2f;
        }

        public void JumpTo(int i)
        {
            G.lulu.Teleport(places[i].pos, 0f);
            G.cam.yaw = 0f;
            last = places[i].pos;
        }

        void SetFly(bool on)
        {
            fly = on;
            G.lulu.mode = on ? MoveMode.Locked : MoveMode.Walk;
        }

        void Fly(Keyboard kb)
        {
            if (kb == null) return;
            var l = G.lulu; var c = G.cam.transform;
            Vector2 m = LuluInput.Move;
            float up = (kb.eKey.isPressed ? 1 : 0) - (kb.qKey.isPressed ? 1 : 0);
            float speed = kb.leftCtrlKey.isPressed ? 120f : 25f;
            Vector3 v = (c.forward * m.y + c.right * m.x + Vector3.up * up) * speed;
            l.Place(l.transform.position + v * Time.deltaTime, Quaternion.Euler(0, G.cam.yaw, 0));
        }

        static string SpaceAt(float z)
        {
            foreach (var s in spaces) if (z < s.z1) return s.name;
            return "Night desert";
        }

        void OnDestroy() { log?.Dispose(); }

        void OnGUI()
        {
            if (!ready)
            {
                GUI.Label(new Rect(20, 20, 600, 26), "Loading the whole world…", UiStyle.Small);
                return;
            }
            var st = UiStyle.Small;
            var p = G.lulu.transform.position;
            GUI.Label(new Rect(20, 14, 1100, 24), "EXPLORE · no story running   WASD · Shift jog · Ctrl ×6 · F fly (Q/E) · M map · 1–8 jump", st);
            GUI.Label(new Rect(20, 38, 1100, 24), $"{SpaceAt(p.z)}   x {p.x:F0}  y {p.y:F0}  z {p.z:F0}   walked {walked:F0} m   at walking pace ≈ {walked / 1.6f / 60f:F1} min{(fly ? "   FLYING" : "")}", st);
            for (int i = 0; i < places.Length; i++) GUI.Label(new Rect(20, 66 + i * 22, 300, 22), $"{i + 1}  {places[i].name}", st);
            if (!map) return;
            // strip map: the world is long and thin, so its length runs up the right side of the screen
            float S = UiStyle.Scale;
            float top = 20 * S, h = Screen.height - 60 * S, w = 46 * S, x = Screen.width - w - 24 * S;
            float zMin = -70f, zMax = 2160f;
            System.Func<float, float> Y = z => top + h * (1f - Mathf.InverseLerp(zMin, zMax, z));
            var old = GUI.color;
            foreach (var s in spaces)
            {
                float y1 = Y(s.z1), y0 = Y(s.z0);
                GUI.color = s.c;
                GUI.DrawTexture(new Rect(x, y1, w, y0 - y1 - 1), Texture2D.whiteTexture);
                GUI.color = old;
                GUI.Label(new Rect(x - 100 * S, (y0 + y1) * 0.5f - 12, 96 * S, 24), s.name, st);
            }
            // x scale exaggerated so left/right wander shows up on the strip
            float dotX = x + w * 0.5f + Mathf.Clamp(p.x / 180f, -1f, 1f) * w * 0.5f;
            GUI.color = new Color(1f, 0.5f, 0.1f);
            GUI.DrawTexture(new Rect(dotX - 12 * S, Y(p.z) - 12 * S, 24 * S, 24 * S), Mats.Glow);
            GUI.color = old;
        }
    }
}
