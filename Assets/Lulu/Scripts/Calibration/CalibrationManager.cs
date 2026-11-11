using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Runs the shared calibration flow (0.4): near a sound (≈3 m) it glows and Lulu's hands lift; the first
    /// time only, "Hold RMB · Listen" appears beside him. Holding RMB closes his hands, pushes the camera in,
    /// ducks the world by 70% and hands the frame to the chosen method. Success: ding-dong, the shape shrinks
    /// into a firefly and flies into a new column. Failure: a snapped string and the sound flies home.
    /// </summary>
    public class CalibrationManager : MonoBehaviour
    {
        public static CalibrationManager I { get; private set; }
        static readonly List<SoundSource> sources = new List<SoundSource>();
        public static void Register(SoundSource s) { if (!sources.Contains(s)) sources.Add(s); }
        public static void Unregister(SoundSource s) { sources.Remove(s); }

        public static CalMethod Method = CalMethod.A_Pulse;
        public static bool HintShown;
        /// <summary>
        /// Greybox only, until the method is chosen: one line on what to do while holding, and where the book is.
        /// The narrative allows only "Hold RMB · Listen" on screen, so this goes off for good when the method is
        /// locked. The lab starts with it off, because "does it read without text" is what the lab tests.
        /// </summary>
        public static bool GreyboxHints = true;
        float bookHintUntil;
        /// <summary>Only for the automated run-through.</summary>
        public static bool AutoSolve;

        public LuluController lulu;
        public LuluCamera cam;
        public ToneVoice voice;
        public PalmDraw draw;
        public FireflySwarm swarm;
        [Tooltip("When false nothing can be held (concert hall, climb, scripted beats).")]
        public bool allowSessions = true;
        public bool showLabReadout;

        public SoundSource Near { get; private set; }
        public SoundSource Active { get; private set; }
        public CalContext Ctx { get; private set; }
        public CalibrationMethod Current { get; private set; }
        public bool Busy => Active != null;
        float sessionStart;
        bool hintVisible;

        /// <summary>source, result, seconds held</summary>
        public event Action<SoundSource, CalResult, float> SessionEnded;
        public event Action<SoundSource> SessionStarted;
        /// <summary>Lets a chapter replace what happens on success (e.g. join → river column).</summary>
        public Func<SoundSource, bool> overrideSuccess;

        readonly System.Random rng = new System.Random();

        void Awake()
        {
            I = this;
            Method = (CalMethod)PlayerPrefs.GetInt("lulu.method", 0);
        }

        public static void SetMethod(CalMethod m) { Method = m; PlayerPrefs.SetInt("lulu.method", (int)m); }

        void Update()
        {
            if (lulu == null) return;
            if (Active == null) UpdateIdle();
            else UpdateSession(Time.deltaTime);
        }

        void UpdateIdle()
        {
            SoundSource best = null; float bestD = float.MaxValue;
            foreach (var s in sources)
            {
                if (s == null || !s.available || s.collected) continue;
                float d = s.FlatDistance(lulu.transform.position);
                bool inRange = d <= s.radius && Mathf.Abs(s.transform.position.y - lulu.transform.position.y) < 4f;
                s.Highlight(inRange && allowSessions);
                if (inRange && d < bestD) { best = s; bestD = d; }
            }
            Near = allowSessions ? best : null;
            if (lulu.mode == MoveMode.Walk || lulu.mode == MoveMode.Boat)
                lulu.body.pose = Near != null ? HandPose.Raised : (lulu.body.pose == HandPose.Raised ? HandPose.Down : lulu.body.pose);
            hintVisible = Near != null && !HintShown;

            if (Near != null && LuluInput.Live && LuluInput.RmbDown && Near.CanStart(lulu.transform.position)
                && (lulu.mode == MoveMode.Walk || lulu.mode == MoveMode.Boat))
                Begin(Near);
        }

        /// <summary>Start holding a sound. Chapters can call this for scripted holds.</summary>
        public void Begin(SoundSource s, CalSpecial? forceSpecial = null)
        {
            if (Active != null) return;
            HintShown = true; hintVisible = false;
            Active = s;
            Debug.Log($"[Lulu] hold {s.displayName} ({forceSpecial ?? s.special}) with {Method}");
            Current = CalibrationMethod.Create(Method);
            Ctx = new CalContext
            {
                source = s, special = forceSpecial ?? s.special, overlap = s.overlap, moving = s.moving,
                holdSeconds = s.holdSeconds, roughness = s.roughness, pulseRate = s.pulseRate, waveLength = s.waveLength,
                draw = draw, voice = voice, rng = rng, Laugh = PlayLaugh,
                allSounds = swarm != null ? swarm.columns : null
            };
            Current.Begin(Ctx);
            sessionStart = Time.time;

            bool ground = s.transform.position.y < lulu.transform.position.y + 0.45f;
            if (!s.moving) { lulu.holdStill = true; lulu.FaceTowards(s.transform.position); }
            lulu.body.crouch = (!s.moving && ground) ? 1f : 0f;
            lulu.body.pose = HandPose.Closed;
            if (cam != null) cam.SetFocus(FocusPose, 0.45f);
            if (PostFX.I != null) PostFX.I.focus = 1f;
            LuluAudio.WorldDuckTarget = 0.3f;
            s.SetRawVolume(s.rawVolume * 0.5f);
            if (voice != null) { voice.level = 1f; voice.hz = s.toneHz; voice.error = 1f; voice.humLevel = 0f; voice.hoarse = 0f; }
            SessionStarted?.Invoke(s);
        }

        CamPose FocusPose()
        {
            var b = lulu.body;
            Vector3 palm = b.PalmPoint;
            Transform t = lulu.transform;
            // from his right side, level with the palms: his big head stays out of the way and his face stays in frame
            Vector3 from = palm - t.forward * 0.25f + Vector3.up * 0.3f + t.right * 1.15f;
            return CamPose.LookAt(from, palm + Vector3.up * 0.08f + t.forward * 0.12f, 42f);
        }

        void UpdateSession(float dt)
        {
            var s = Active;
            if (s == null) { EndSession(CalResult.Cancel); return; }
            if (s.moving)
            {
                float d = s.FlatDistance(lulu.transform.position);
                if (d > s.slipRadius) { EndSession(CalResult.Fail); return; } // slipped through his fingers
            }
            Ctx.mouse = LuluInput.Live ? LuluInput.RawMouseDelta : Vector2.zero;
            Ctx.lmbHeld = LuluInput.LmbHeld; Ctx.lmbDown = LuluInput.LmbDown;
            if (draw != null && cam != null) draw.Place(lulu.body.PalmPoint + Vector3.up * 0.13f, cam.Cam);
            draw.Begin();
            CalResult r = CalResult.Running;
            if (!s.paused && !Game.Paused)
            {
                Ctx.time += dt;
                r = Current.Tick(Ctx, dt);
            }
            else Current.Tick(Ctx, 0f);
            draw.End();
            // the first sound is where you learn: it never breaks in your hands
            if (r == CalResult.Fail && s.kind == SoundKind.Hum) r = CalResult.Running;
            // automated run-through (Autopilot): treat normal sounds as calibrated once held long enough
            if (AutoSolve && r == CalResult.Running && Ctx.time > Mathf.Min(Ctx.holdSeconds, 2.5f))
            {
                if (Ctx.special == CalSpecial.Normal) r = CalResult.Success;
                else if (Ctx.special == CalSpecial.Join && Ctx.time > 4.6f) r = CalResult.Success;
                else if (Ctx.special == CalSpecial.Wind && !Ctx.laughed) { Ctx.laughed = true; Ctx.Laugh?.Invoke(); }
            }
            if (r == CalResult.Running && (!LuluInput.RmbHeld || LuluInput.RmbUp) && Ctx.special != CalSpecial.Summit && !Game.Paused)
                r = Current.Release(Ctx);
            if (r != CalResult.Running) EndSession(r);
        }

        /// <summary>For scripted endings (summit, the wind auto-release by the chapter).</summary>
        public void ForceEnd(CalResult r) { if (Active != null) EndSession(r); }

        void EndSession(CalResult r)
        {
            var s = Active;
            float held = Time.time - sessionStart;
            Debug.Log($"[Lulu] {(s != null ? s.displayName : "?")} -> {r} after {held:F1}s");
            Vector3 palm = lulu.body.PalmPoint;
            Active = null;
            draw.Clear();
            lulu.holdStill = false;
            lulu.body.crouch = 0f;
            lulu.body.pose = HandPose.Down;
            if (cam != null) cam.ClearFocus(0.5f);
            if (PostFX.I != null) PostFX.I.focus = 0f;
            LuluAudio.WorldDuckTarget = 1f;
            if (voice != null) { voice.level = 0f; voice.humLevel = 0f; }

            if (s != null)
            {
                switch (r)
                {
                    case CalResult.Success:
                        if (overrideSuccess == null || !overrideSuccess(s))
                        {
                            LuluAudio.Play(Synth.DingDong, null, 0.8f, Bus.Sfx);
                            if (swarm != null)
                            {
                                var col = swarm.Find(s.kind);
                                if (col != null && !col.absorbed) swarm.AddToColumn(col, palm);
                                else swarm.AddColumn(s.displayName, s.kind, s.fireflyColor, 1, palm);
                            }
                        }
                        s.MarkCalibrated();
                        if (GreyboxHints && !bookHintShown) { bookHintShown = true; bookHintUntil = Time.time + 6f; }
                        break;
                    case CalResult.Fail:
                        LuluAudio.Play(Synth.StringBreak, palm, 0.8f, Bus.Sfx);
                        StartCoroutine(FlyHome(palm, s.transform.position + Vector3.up * 0.3f, s.fireflyColor));
                        s.MarkFailed();
                        break;
                    case CalResult.Cancel:
                        s.SetRawVolume(s.rawVolume);
                        break;
                }
                if (s.special == CalSpecial.Normal || r == CalResult.Success || r == CalResult.Fail)
                    PrototypeLog.Record(Method, s, r, held, Ctx);
            }
            SessionEnded?.Invoke(s, r, held);
        }

        IEnumerator FlyHome(Vector3 from, Vector3 to, Color c)
        {
            var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            Destroy(go.GetComponent<Collider>());
            go.transform.localScale = Vector3.one * 0.08f;
            var m = new Material(Mats.AdditiveBase) { mainTexture = Mats.Glow, color = c };
            go.GetComponent<Renderer>().sharedMaterial = m;
            float t = 0;
            while (t < 1f)
            {
                t += Time.deltaTime * 1.4f;
                go.transform.position = Vector3.Lerp(from, to, t) + Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.6f;
                yield return null;
            }
            Destroy(go); Destroy(m);
        }

        void PlayLaugh() { LuluAudio.Play(Synth.Laugh, null, 0.9f, Bus.Voice); }

        static bool bookHintShown;

        void GreyboxHint(string text)
        {
            float S = UiStyle.Scale, w = 1240 * S, h = 44 * S;
            var r = new Rect((Screen.width - w) * 0.5f, Screen.height - 96 * S, w, h);
            var c = GUI.color;
            GUI.color = new Color(0, 0, 0, 0.55f);
            GUI.DrawTexture(r, Texture2D.whiteTexture);
            GUI.color = c;
            GUI.Label(r, text, UiStyle.PageSmall);
        }

        void OnGUI()
        {
            if (Game.Paused) return;
            if (GreyboxHints && Active != null && Current != null && Ctx != null && Ctx.special != CalSpecial.Summit) GreyboxHint(Current.Hint);
            else if (GreyboxHints && Time.time < bookHintUntil) GreyboxHint("Tab · Sound Book");
            if (hintVisible && cam != null && lulu != null)
            {
                Vector3 p = cam.Cam.WorldToScreenPoint(lulu.transform.position + Vector3.up * 1.0f + cam.transform.right * 0.45f);
                if (p.z > 0)
                {
                    var st = UiStyle.Hint;
                    GUI.Label(new Rect(p.x, Screen.height - p.y - 14, 260, 28), "Hold RMB · Listen", st);
                }
            }
            if (showLabReadout && Active != null)
            {
                var st = UiStyle.Small;
                GUI.Label(new Rect(20, Screen.height - 110, 600, 22), $"{Current.Name}   {Active.displayName}   special: {Ctx.special}", st);
                GUI.Label(new Rect(20, Screen.height - 88, 600, 22), $"progress {Ctx.progress:P0}   purity {Ctx.purity:P0}   fail {Ctx.failMeter:P0}   held {Ctx.time:F1}s", st);
            }
        }
    }
}
