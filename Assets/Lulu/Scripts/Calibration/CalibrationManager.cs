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
        /// <summary>Every source in the loaded scenes (read only; the Sound Garden looks for its scene's sounds).</summary>
        public static IReadOnlyList<SoundSource> Sources => sources;

        /// <summary>
        /// R · Rhythm, the Sound Garden's tapping (Eva 2026-11-23, Docs/SOUND_GARDEN.md). It replaces F + A, which DECISIONS
        /// chose on 2026-11-11 as provisional: Roma has to agree before this reaches main. F + A and the others stay in the lab.
        /// </summary>
        public const CalMethod DefaultMethod = CalMethod.R_Rhythm;
        public static CalMethod Method = DefaultMethod;
        public static bool HintShown;
        /// <summary>
        /// Lab only: one line on what to do while holding, and where the book is. The narrative allows only
        /// "Hold RMB · Listen" on screen (0.9), so the game never turns this on.
        /// </summary>
        public static bool GreyboxHints = false;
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

        /// <summary>
        /// (Eva 2026-11-30) Lulu's hands stay at his sides near a sound and while holding it: no raising, cupping or closing
        /// (the arms bent out of shape and went through the body). False brings the old gestures back.
        /// </summary>
        public static bool HandsStayDown = true;
        float sessionStart;
        bool hintVisible;
        float hintAlpha;

        /// <summary>source, result, seconds held</summary>
        public event Action<SoundSource, CalResult, float> SessionEnded;
        public event Action<SoundSource> SessionStarted;
        /// <summary>Lets a chapter replace what happens on success (e.g. join → river column).</summary>
        public Func<SoundSource, bool> overrideSuccess;

        readonly System.Random rng = new System.Random();

        void Awake()
        {
            I = this;
            Method = DefaultMethod;      // the game always starts with the chosen method, whatever the lab last used
            HintShown = false;           // a new game shows the one prompt again
        }

        /// <summary>The lab switches methods; nothing is remembered between runs.</summary>
        public static void SetMethod(CalMethod m) { Method = m; }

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
            if (HandsStayDown) { if (lulu.body.pose == HandPose.Raised || lulu.body.pose == HandPose.Cupped || lulu.body.pose == HandPose.Closed) lulu.body.pose = HandPose.Down; }
            else if (lulu.mode == MoveMode.Walk || lulu.mode == MoveMode.Boat)
                lulu.body.pose = Near != null ? HandPose.Raised : (lulu.body.pose == HandPose.Raised ? HandPose.Down : lulu.body.pose);
            hintVisible = Near != null && !HintShown;

            if (Near != null && !resolving && LuluInput.Live && LuluInput.RmbDown && Near.CanStart(lulu.transform.position)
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
            // difficulty comes from the one table in Tuning (0.4), by kind; the source only says what it is
            var d = Tuning.I.For(s.kind);
            Ctx = new CalContext
            {
                source = s, special = forceSpecial ?? s.special, overlap = s.overlap, moving = s.moving,
                holdSeconds = d.holdSeconds, roughness = d.roughness, pulseRate = s.pulseRate, waveLength = d.waveLength,
                closeSeconds = d.closeSeconds, cannotFail = s.kind == SoundKind.Hum,
                draw = draw, voice = voice, rng = rng, Laugh = PlayLaugh,
                allSounds = swarm != null ? swarm.columns : null
            };
            Current.Begin(Ctx);
            sessionStart = Time.time;

            bool ground = s.transform.position.y < lulu.transform.position.y + 0.45f;
            if (!s.moving)
            {
                lulu.holdStill = true;
                // (2026-12-01, CamFeel.faceTurnTime) he turns to it over a moment (UpdateSession), not in one frame: the
                // close-up is framed off his facing, so a snap jolted the push-in
                var feel = CamFeel.Live;
                if (feel.legacy || feel.faceTurnTime <= 1e-3f) { lulu.FaceTowards(s.transform.position); faceTurning = false; }
                else { faceTurning = true; facePoint = s.transform.position; }
            }
            else faceTurning = false;
            lulu.body.crouch = (!s.moving && ground) ? 1f : 0f;
            lulu.body.pose = HandsStayDown ? HandPose.Down : HandPose.Closed;
            if (cam != null) cam.SetFocus(FocusPose, Tuning.I.focusBlendIn);
            if (PostFX.I != null) PostFX.I.focus = 1f;
            LuluAudio.WorldDuckTarget = Tuning.I.worldDuck;
            s.SetRawVolume(s.rawVolume * 0.5f);
            if (voice != null) { voice.level = 1f; voice.hz = s.toneHz; voice.error = 1f; voice.humLevel = 0f; voice.hoarse = 0f; }
            SessionStarted?.Invoke(s);
        }

        /// <summary>A chapter's own framing of the close-up (chapter 1, the alpine meadow, sets it; null = the usual one).</summary>
        public static System.Func<CamPose?> FocusPoseOverride;

        CamPose FocusPose()
        {
            if (FocusPoseOverride != null) { var o = FocusPoseOverride(); if (o.HasValue) return o.Value; }
            var b = lulu.body;
            Vector3 palm = b.PalmPoint;
            Transform t = lulu.transform;
            // from his right side, level with the palms: his big head stays out of the way and his face stays in frame
            Vector3 from = palm - t.forward * 0.25f + Vector3.up * 0.3f + t.right * 1.15f;
            return CamPose.LookAt(from, palm + Vector3.up * 0.08f + t.forward * 0.12f, 42f);
        }

        bool faceTurning;
        Vector3 facePoint;

        void UpdateSession(float dt)
        {
            var s = Active;
            if (s == null) { EndSession(CalResult.Cancel); return; }
            if (faceTurning && dt > 0f)
            {
                float tt = CamFeel.Live.faceTurnTime;
                lulu.FaceTowards(facePoint, tt > 1e-3f ? 1f - Mathf.Exp(-dt / tt) : 1f);
                Vector3 to = facePoint - lulu.transform.position; to.y = 0f;
                if (to.sqrMagnitude < 1e-4f || Vector3.Angle(lulu.transform.forward, to) < 0.5f) faceTurning = false;
            }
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
            faceTurning = false;
            draw.Clear();
            LuluAudio.WorldDuckTarget = 1f;
            if (voice != null) { voice.level = 0f; voice.humLevel = 0f; }
            // success: the shape shrinks into one firefly in his palms before the camera lets go (0.4 step 5).
            // the orange: the close-up stays a moment, so it is seen slipping out between his fingers.
            bool orangeSlip = r == CalResult.Done && Ctx != null && Ctx.special == CalSpecial.Impossible;
            float linger = r == CalResult.Success ? 0.55f : orangeSlip ? 0.9f : 0f;
            if (linger > 0f && isActiveAndEnabled) StartCoroutine(Resolve(linger, r == CalResult.Success ? (s != null ? s.fireflyColor : Color.white) : (Color?)null));
            else LetGo();

            if (s != null)
            {
                switch (r)
                {
                    case CalResult.Success:
                        if (overrideSuccess == null || !overrideSuccess(s))
                        {
                            LuluAudio.Play(Synth.DingDong, null, 0.8f, Bus.Sfx);
                            if (swarm != null) StartCoroutine(IntoQueue(s, linger));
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

        bool resolving;

        void LetGo()
        {
            resolving = false;
            draw.Clear();
            lulu.holdStill = false;
            lulu.body.crouch = 0f;
            if (lulu.body.pose == HandPose.Closed) lulu.body.pose = HandPose.Down;
            if (cam != null) cam.ClearFocus(Tuning.I.focusBlendOut);
            if (PostFX.I != null) PostFX.I.focus = 0f;
        }

        /// <summary>The moment after a hold ends well: the shape draws in to a single point of light, then the camera lets go.</summary>
        IEnumerator Resolve(float seconds, Color? shrink)
        {
            resolving = true;
            for (float t = 0f; t < seconds && Active == null; t += Time.deltaTime)
            {
                if (shrink.HasValue && cam != null)
                {
                    float u = Mathf.Clamp01(t / (seconds * 0.8f));
                    draw.Place(lulu.body.PalmPoint + Vector3.up * 0.13f, cam.Cam);
                    draw.Begin();
                    draw.Ring(Vector2.zero, Mathf.Lerp(0.4f, 0.02f, u * u), Mathf.Lerp(0.04f, 0.09f, u), shrink.Value * (0.8f + 0.8f * u));
                    draw.End();
                }
                yield return null;
            }
            if (Active == null) LetGo();
            resolving = false;
        }

        /// <summary>The new firefly leaves his palms for the queue once the shape has drawn in.</summary>
        IEnumerator IntoQueue(SoundSource s, float delay)
        {
            if (delay > 0f) yield return new WaitForSeconds(delay * 0.8f);
            Vector3 palm = lulu.body.PalmPoint;
            // garden sounds share SoundKind.None, so each finds its own column by name
            var col = string.IsNullOrEmpty(s.gardenId) ? swarm.Find(s.kind) : swarm.columns.Find(k => k.name == s.displayName);
            if (col != null && !col.absorbed) swarm.AddToColumn(col, palm);
            else swarm.AddColumn(s.displayName, s.kind, s.fireflyColor, 1, palm);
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
            if (Game.Paused || CleanView.On) return;        // (-clean: no "Hold RMB", no hints, no readout)
            if (GreyboxHints && Active != null && Current != null && Ctx != null && Ctx.special != CalSpecial.Summit) GreyboxHint(Current.Hint);
            else if (GreyboxHints && Time.time < bookHintUntil) GreyboxHint("Tab · Sound Book");
            // (Roma 2026-11-25) the one prompt is the key itself (the mouse, its right button filled, held), no words; it
            // fades in and out
            if (Event.current.type == EventType.Repaint) hintAlpha = Mathf.MoveTowards(hintAlpha, hintVisible ? 1f : 0f, Time.unscaledDeltaTime * 2f);
            if (hintAlpha > 0.001f && cam != null && lulu != null)
            {
                Vector3 p = cam.Cam.WorldToScreenPoint(lulu.transform.position + Vector3.up * 1.15f + cam.transform.right * 0.6f);
                if (p.z > 0) KeyCaps.Draw(new Vector2(p.x, Screen.height - p.y), "Hold RMB", hintAlpha);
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
