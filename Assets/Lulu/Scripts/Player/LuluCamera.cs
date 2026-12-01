using System;
using UnityEngine;

namespace Lulu
{
    public struct CamPose
    {
        public Vector3 pos; public Quaternion rot; public float fov;
        public CamPose(Vector3 p, Quaternion r, float f) { pos = p; rot = r; fov = f; }
        public static CamPose Lerp(CamPose a, CamPose b, float t) =>
            new CamPose(Vector3.Lerp(a.pos, b.pos, t), Quaternion.Slerp(a.rot, b.rot, t), Mathf.Lerp(a.fov, b.fov, t));
        public static CamPose LookAt(Vector3 from, Vector3 at, float fov) =>
            new CamPose(from, Quaternion.LookRotation((at - from).sqrMagnitude > 1e-6f ? at - from : Vector3.forward), fov);
    }

    [Serializable]
    public struct CamProfile
    {
        public float distance, shoulder, pivotHeight, pitch, fov, minPitch, maxPitch;
        /// <summary>The default third-person view (0.3). The numbers are in the tuning asset.</summary>
        public static CamProfile Default
        {
            get
            {
                var t = Tuning.I;
                return new CamProfile { distance = t.camDistance, shoulder = t.camShoulder, pivotHeight = t.camPivotHeight, pitch = t.camPitch, fov = t.camFov, minPitch = -35f, maxPitch = 70f };
            }
        }
        public static CamProfile Lerp(CamProfile a, CamProfile b, float t) => new CamProfile
        {
            distance = Mathf.Lerp(a.distance, b.distance, t), shoulder = Mathf.Lerp(a.shoulder, b.shoulder, t),
            pivotHeight = Mathf.Lerp(a.pivotHeight, b.pivotHeight, t), pitch = Mathf.Lerp(a.pitch, b.pitch, t),
            fov = Mathf.Lerp(a.fov, b.fov, t), minPitch = Mathf.Lerp(a.minPitch, b.minPitch, t), maxPitch = Mathf.Lerp(a.maxPitch, b.maxPitch, t)
        };
    }

    /// <summary>
    /// The one camera of the game (0.3). Third person behind Lulu: 2.4 m back, 1.5 m up, 0.4 m right,
    /// slight down-look, FOV 55; the mouse orbits a full circle. Profiles blend for the boat and the climb;
    /// every scripted shot is an override pose blended in and out, so the game never cuts.
    /// </summary>
    [DefaultExecutionOrder(100)]
    public class LuluCamera : MonoBehaviour
    {
        public Transform target;
        public CamProfile profile;
        CamProfile goalProfile;
        float profileBlendSpeed = 1f;

        public float yaw, pitch = 8f;
        public float orbitSpeed = 2.2f;
        public bool orbitEnabled = true;
        public float collisionRadius = 0.18f;
        public LayerMask collisionMask = ~(1 << 2);   // Ignore Raycast = invisible story gates, which must not bump the camera

        [Tooltip("Extra pull back / up, e.g. the crest of the slope.")]
        public float extraDistance, extraHeight;

        /// <summary>
        /// A space may replace the default third-person pose with its own (chapter 1's alpine meadow, AlpineDirector:
        /// the low camera of the approved Blender shots, which follows the ground). It is evaluated every frame in place
        /// of the orbit pose, before the focus and the override are blended over it, so SetOverride / SetFocus /
        /// extraDistance / extraHeight / yaw / pitch all still work on top of it. Null everywhere else: then nothing in
        /// this camera's behaviour changes (the original code path below runs exactly as before).
        /// </summary>
        [System.NonSerialized] public Func<CamPose> basePoseOverride;
        public float shake;

        /// <summary>
        /// (2026-11-25, the night desert) A space may give the height of its ground at a world point (world y). While it is
        /// set, the final pose (after the focus and the overrides) is kept groundMargin m over the ground, and so is the line
        /// from Lulu's pivot to the camera (four points along it, the margin growing from 0 at the pivot): when the ground
        /// would swallow the camera (down a dune's slip face the slope behind her is higher than the camera) the camera is
        /// lifted, smoothly (groundLiftUp / groundLiftDown per second), and turned to keep looking at the same point, so she
        /// stays in frame and the view looks down past her. Null everywhere else: then nothing in this camera changes.
        /// </summary>
        [System.NonSerialized] public Func<Vector3, float> groundHeight;
        /// <summary>(with groundHeight) colliders under this transform do not pull the camera in: the ground they stand for is
        /// kept under the camera by groundHeight instead, smoothly (the sphere cast against a coarse dune collider snapped the
        /// camera in by half a metre in a frame over a crest). Null everywhere else.</summary>
        [System.NonSerialized] public Transform collisionIgnore;
        public float groundMargin = 0.8f, groundMaxLift = 10f, groundLiftUp = 10f, groundLiftDown = 2.5f, groundMaxBelow = 12f;
        float groundLift;

        Func<CamPose> overrideFn;
        CamPose lastOverride, xPrev;
        float xT = 1f, xSpeed = 1f;
        float overrideW, overrideTarget, overrideSpeed = 1f;
        Func<CamPose> focusFn;
        float focusW, focusTarget, focusSpeed = 2.5f;

        Camera cam;
        Vector3 pivotSmoothed;
        float collidedDist;
        bool init;

        // (2026-12-01, CamFeel) yaw / pitch above are the AIM: the mouse and every script write them. The view is drawn
        // from viewYaw / viewPitch, which follow the aim smoothly. Writes from scripts (SnapBehind, LookAlong, the chapters'
        // own turns, the autopilot) are passed straight on to the view, so they behave exactly as before; only the mouse's
        // share is eased (lastYaw / lastPitch: the aim as this camera left it last frame).
        float viewYaw, viewPitch, lastYaw, lastPitch, yawVel, pitchVel;
        Vector2 coastVel;           // deg/s the aim drifts on with after the mouse stops (inertia)
        float coastLeft;            // deg the inertia may still add
        bool lookInit;
        CamPose focusSm; bool focusSmInit;
        float shakeClock;

        public Camera Cam => cam;
        /// <summary>The yaw the view is drawn with this frame (the aim, smoothed; = yaw with CamFeel.legacy).</summary>
        public float ViewYaw => lookInit ? viewYaw : yaw;
        /// <summary>The pitch the view is drawn with this frame (the aim, smoothed; = pitch with CamFeel.legacy).</summary>
        public float ViewPitch => lookInit ? viewPitch : pitch;
        /// <summary>The time step this camera used this frame (0 while paused; Time.captureDeltaTime while recording frames).
        /// For poses evaluated inside it (basePoseOverride).</summary>
        public float FrameDt { get; private set; }
        /// <summary>The pose without overrides, for scripts that want to blend from "where the player is".</summary>
        public CamPose BasePose { get; private set; }
        public CamPose FinalPose { get; private set; }
        public float OverrideWeight => overrideW;
        public float FocusWeight => focusW;

        void Awake()
        {
            cam = GetComponent<Camera>();
            if (cam == null) cam = gameObject.AddComponent<Camera>();
            // always the tuning asset's view at the start, whatever was saved into the scene
            profile = goalProfile = CamProfile.Default;
            pitch = profile.pitch;
        }

        public void SnapBehind()
        {
            if (target == null) return;
            yaw = target.eulerAngles.y;
            pitch = profile.pitch;
            pivotSmoothed = target.position + Vector3.up * profile.pivotHeight;
            collidedDist = profile.distance;
            init = true;
            SnapView();
        }

        /// <summary>The view jumps to the aim (no easing, no inertia left).</summary>
        public void SnapView()
        {
            viewYaw = lastYaw = yaw; viewPitch = lastPitch = pitch;
            yawVel = pitchVel = 0f; coastVel = Vector2.zero; coastLeft = 0f;
            lookInit = true;
        }

        /// <summary>(Roma 2026-11-26: the camera moves into a shot too briskly; it should drift in, slowly) Every blend into
        /// and out of a shot, and between profiles, takes this many times the seconds its caller asked for; the close-up on
        /// the hands (0.4 s in, 0.5 s out as asked) its own factor. A blend of 0 is still a snap. 1 = as before.</summary>
        public static float BlendSlow = 1.8f, FocusSlow = 2.4f;

        /// <summary>(Roma 2026-11-26: a wider view of the land) With Settings.View (0..1): the camera's own view (not the
        /// scripted shots) is this many degrees wider at 1, and the default third-person camera this much further back
        /// (a factor on its distance, at 1).</summary>
        public static float ViewFovGain = 18f, ViewDistGain = 0.5f;

        public void SetProfile(CamProfile p, float blendSeconds)
        {
            blendSeconds *= BlendSlow;
            goalProfile = p;
            profileBlendSpeed = blendSeconds <= 0 ? 1000f : 1f / blendSeconds;
            if (blendSeconds <= 0) profile = p;
        }

        /// <summary>Blend an absolute pose in over `blend` seconds. The function is evaluated every frame.</summary>
        public void SetOverride(Func<CamPose> fn, float blend)
        {
            blend *= BlendSlow;
            if (overrideFn == null) lastOverride = FinalPose;
            else if (overrideW > 0f && blend > 0f)
            {
                // one shot into the next without a cut: cross-blend from where the old shot was
                xPrev = lastOverride; xT = 0f; xSpeed = 1f / blend;
            }
            overrideFn = fn; overrideTarget = 1f; overrideSpeed = blend <= 0 ? 1000f : 1f / blend;
            if (blend <= 0) overrideW = 1f;
        }

        public void ClearOverride(float blend)
        {
            blend *= BlendSlow;
            // blend out from where the shot last was: the shot's subject may be destroyed right after this call
            var last = lastOverride;
            if (overrideFn != null) overrideFn = () => last;
            overrideTarget = 0f; overrideSpeed = blend <= 0 ? 1000f : 1f / blend;
            if (blend <= 0) { overrideW = 0f; overrideFn = null; }
        }

        /// <summary>The calibration close-up on the hands (pushes in; releases within 0.5 s).</summary>
        public void SetFocus(Func<CamPose> fn, float blendIn = 0.4f)
        {
            focusFn = fn; focusTarget = 1f; focusSpeed = 1f / Mathf.Max(0.01f, blendIn * FocusSlow);
        }

        public void ClearFocus(float blendOut = 0.5f) { focusTarget = 0f; focusSpeed = 1f / Mathf.Max(0.01f, blendOut * FocusSlow); }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.unscaledDeltaTime;
            if (Time.captureDeltaTime > 0f) dt = Time.captureDeltaTime;   // (autopilot frame-by-frame shots only: not the real time a save took)
            if (Game.Paused || Time.timeScale == 0f) dt = 0f;     // (time stopped otherwise only by the autopilot's three-sky shots)
            if (!init) SnapBehind();
            FrameDt = dt;
            var feel = CamFeel.Live;
            bool legacy = feel.legacy;

            profile = CamProfile.Lerp(profile, goalProfile, Mathf.Clamp01(dt * profileBlendSpeed * 3f));

            if (legacy)
            {
                if (orbitEnabled && LuluInput.Live && focusTarget <= 0f)
                {
                    yaw += LuluInput.Look.x * orbitSpeed;
                    pitch -= LuluInput.Look.y * orbitSpeed;
                }
                pitch = Mathf.Clamp(pitch, profile.minPitch, profile.maxPitch);
                SnapView();
            }
            else UpdateLook(feel, dt);

            Vector3 pivotGoal = target.position + Vector3.up * (profile.pivotHeight + extraHeight);
            if (legacy) pivotSmoothed = Vector3.Lerp(pivotSmoothed, pivotGoal, 1f - Mathf.Exp(-dt * 14f));
            else
            {
                // sideways and up/down eased apart: steps and her bob must not jolt the view (frame-rate independent)
                float kH = feel.pivotSmoothTime > 1e-4f ? 1f - Mathf.Exp(-dt / feel.pivotSmoothTime) : 1f;
                float kV = feel.pivotSmoothTimeY > 1e-4f ? 1f - Mathf.Exp(-dt / feel.pivotSmoothTimeY) : 1f;
                Vector3 d = pivotGoal - pivotSmoothed;
                pivotSmoothed += new Vector3(d.x * kH, d.y * kV, d.z * kH);
            }
            if ((pivotSmoothed - pivotGoal).sqrMagnitude > 25f) pivotSmoothed = pivotGoal;

            Quaternion rot = Quaternion.Euler(viewPitch, viewYaw, 0);
            Vector3 shoulderPt = pivotSmoothed + rot * new Vector3(profile.shoulder, 0, 0);
            float view = Mathf.Clamp01(Settings.View);
            float wantDist = profile.distance * (1f + ViewDistGain * view) + extraDistance;
            float dist = wantDist;
            Vector3 back = rot * Vector3.back;
            var hits = Physics.SphereCastAll(pivotSmoothed, collisionRadius, (shoulderPt + back * wantDist - pivotSmoothed).normalized,
                (shoulderPt + back * wantDist - pivotSmoothed).magnitude, collisionMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(target) || h.distance <= 0f) continue;
                if (collisionIgnore != null && h.collider.transform.IsChildOf(collisionIgnore)) continue;
                if (h.distance < best) best = h.distance;
            }
            Vector3 camPos;
            float inRate = legacy ? 20f : feel.collideInRate, outRate = legacy ? 4f : feel.collideOutRate;
            if (best < float.MaxValue)
            {
                collidedDist = Mathf.Lerp(collidedDist, best, 1f - Mathf.Exp(-dt * inRate));
                Vector3 dir = (shoulderPt + back * wantDist - pivotSmoothed).normalized;
                camPos = pivotSmoothed + dir * Mathf.Max(0.3f, collidedDist);
            }
            else
            {
                collidedDist = Mathf.Lerp(collidedDist, (shoulderPt + back * wantDist - pivotSmoothed).magnitude, 1f - Mathf.Exp(-dt * outRate));
                Vector3 dir = (shoulderPt + back * wantDist - pivotSmoothed).normalized;
                camPos = pivotSmoothed + dir * collidedDist;
            }
            var pose = new CamPose(camPos, rot, profile.fov);
            if (basePoseOverride != null) pose = basePoseOverride();     // (chapter 1 only; see basePoseOverride)
            pose.fov = Mathf.Min(pose.fov + ViewFovGain * view, 95f);
            BasePose = pose;

            focusW = Mathf.MoveTowards(focusW, focusTarget, dt * focusSpeed);
            if (focusFn != null && focusW > 0f)
            {
                var fp = focusFn();
                if (!legacy && feel.focusPoseSmoothTime > 1e-4f)
                {
                    // the close-up is aimed at her palms, which move with her idle and her turn: low-passed, so the
                    // close lens does not shiver with them
                    if (!focusSmInit) { focusSm = fp; focusSmInit = true; }
                    else
                    {
                        float k = 1f - Mathf.Exp(-dt / feel.focusPoseSmoothTime);
                        focusSm = CamPose.Lerp(focusSm, fp, k);
                    }
                    fp = focusSm;
                }
                pose = CamPose.Lerp(pose, fp, legacy ? Smooth(focusW) : CamFeel.Ease(focusW, feel.focusSmoother));
            }
            else focusSmInit = false;
            if (focusW <= 0f && focusTarget <= 0f) focusFn = null;

            overrideW = Mathf.MoveTowards(overrideW, overrideTarget, dt * overrideSpeed);
            if (overrideFn != null && overrideW > 0f)
            {
                var o = overrideFn();
                if (xT < 1f) { xT = Mathf.Min(1f, xT + dt * xSpeed); o = CamPose.Lerp(xPrev, o, Smooth(xT)); }
                lastOverride = o;
                pose = CamPose.Lerp(pose, o, Smooth(overrideW));
            }
            if (overrideW <= 0f && overrideTarget <= 0f) overrideFn = null;

            if (groundHeight != null) pose = KeepOverGround(pose, dt);
            else { groundLift = 0f; LastGroundLift = 0f; }

            shakeClock += dt;
            if (shake > 0f)
            {
                // (legacy: the real clock at 18; else this camera's own clock, so a recording steps it too)
                float t = legacy ? Time.unscaledTime * 18f : shakeClock * feel.shakeFrequency;
                pose.pos += new Vector3(Mathf.PerlinNoise(t, 0) - 0.5f, Mathf.PerlinNoise(0, t) - 0.5f, 0) * shake * 0.1f;
            }

            transform.SetPositionAndRotation(pose.pos, pose.rot);
            cam.fieldOfView = pose.fov;
            FinalPose = pose;
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        Vector2 lookVelAvg;
        float lookIdle;
        bool coasting;
        /// <summary>Frames with no mouse report shorter than this (s) are gaps between reports, not a stop.</summary>
        const float IdleGrace = 0.025f;

        /// <summary>(CamFeel, not legacy) The aim (yaw, pitch) takes scripts' writes and the mouse; inertia carries it on a
        /// little after the mouse stops; the view (viewYaw, viewPitch) follows it with a critically damped spring.
        /// PAINTERLY_RECIPE §12.</summary>
        void UpdateLook(CamFeel f, float dt)
        {
            if (!lookInit) SnapView();
            // 1. whatever scripts wrote since the last frame goes straight to the view: snaps and scripted turns as before
            viewYaw += Mathf.DeltaAngle(lastYaw, yaw);
            viewPitch += pitch - lastPitch;

            // 2. the mouse moves the aim (a mouse delta is already "this frame's" amount: never multiplied by dt)
            bool mouse = orbitEnabled && LuluInput.Live && focusTarget <= 0f && dt > 0f;
            Vector2 d = mouse ? new Vector2(LuluInput.Look.x * orbitSpeed, -LuluInput.Look.y * orbitSpeed) : Vector2.zero;
            yaw += d.x; pitch += d.y;

            // 3. inertia: the aim's speed is averaged over the frames (gaps between mouse reports count as 0, so a
            // 125 Hz mouse at 200 fps is not over-estimated); once the mouse has really stopped the aim drifts on with it,
            // fading by f.inertia, at most f.inertiaMaxDeg in all
            if (!mouse) { if (dt > 0f) { lookVelAvg = Vector2.zero; coasting = false; coastLeft = 0f; } }
            else
            {
                float a = f.inertiaSpeedAverage > 1e-4f ? 1f - Mathf.Exp(-dt / f.inertiaSpeedAverage) : 1f;
                if (d.sqrMagnitude > 1e-10f)
                {
                    Vector2 v = d / dt;
                    if (coasting || Vector2.Dot(v, lookVelAvg) < 0f) lookVelAvg = Vector2.zero;   // a turn back carries nothing of the old way
                    coasting = false; lookIdle = 0f;
                    lookVelAvg = Vector2.Lerp(lookVelAvg, v, a);
                    coastLeft = f.inertiaMaxDeg;
                }
                else
                {
                    lookIdle += dt;
                    if (!coasting)
                    {
                        lookVelAvg = Vector2.Lerp(lookVelAvg, Vector2.zero, a);
                        if (lookIdle >= IdleGrace) { coasting = true; coastVel = lookVelAvg; }
                    }
                    if (coasting && f.inertia > 1e-4f && coastLeft > 0f && coastVel.sqrMagnitude > 1e-4f)
                    {
                        float k = Mathf.Exp(-dt / f.inertia);
                        Vector2 step = coastVel * (f.inertia * (1f - k));
                        float m = step.magnitude;
                        if (m > coastLeft) { step *= coastLeft / m; m = coastLeft; }
                        coastLeft -= m;
                        yaw += step.x; pitch += step.y;
                        coastVel *= k;
                    }
                }
            }
            float clamped = Mathf.Clamp(pitch, profile.minPitch, profile.maxPitch);
            if (clamped != pitch) { coastVel.y = 0f; lookVelAvg.y = 0f; }
            pitch = clamped;

            // 4. the view follows the aim: critically damped (SmoothDamp), frame-rate independent, speed capped
            if (dt > 0f)
            {
                float maxSp = f.maxTurnSpeed > 0f ? f.maxTurnSpeed : Mathf.Infinity;
                float ty = viewYaw + Mathf.DeltaAngle(viewYaw, yaw);
                if (Mathf.Abs(ty - viewYaw) > f.snapAngle || f.lookSmoothTime <= 1e-4f) { viewYaw = ty; yawVel = 0f; }
                else viewYaw = Mathf.SmoothDamp(viewYaw, ty, ref yawVel, f.lookSmoothTime, maxSp, dt);
                if (Mathf.Abs(pitch - viewPitch) > f.snapAngle || f.pitchSmoothTime <= 1e-4f) { viewPitch = pitch; pitchVel = 0f; }
                else viewPitch = Mathf.SmoothDamp(viewPitch, pitch, ref pitchVel, f.pitchSmoothTime, maxSp, dt);
            }
            viewPitch = Mathf.Clamp(viewPitch, -89f, 89f);
            // keep the view's yaw on the same turn as the aim's (both are unbounded; only the difference matters)
            viewYaw = yaw - Mathf.DeltaAngle(viewYaw, yaw);
            lastYaw = yaw; lastPitch = pitch;
        }

        /// <summary>groundHeight's lift (see there). The lift needed: the most any of four points from the pivot to the camera
        /// is under the ground + its share of the margin, divided by its share (lifting the camera by L lifts the point at
        /// share f by f L). Smoothed; never under the ground + 0.3 m even while smoothing up.</summary>
        CamPose KeepOverGround(CamPose pose, float dt)
        {
            Vector3 pivot = target.position + Vector3.up * profile.pivotHeight;
            Vector3 cp = pose.pos;
            float need = 0f;
            for (int k = 1; k <= 4; k++)
            {
                float f = k / 4f;
                Vector3 q = Vector3.Lerp(pivot, cp, f);
                float g = groundHeight(q);
                need = Mathf.Max(need, (g + groundMargin * f - q.y) / f);
            }
            need = Mathf.Clamp(need, 0f, groundMaxLift);
            float rate = need > groundLift ? groundLiftUp : groundLiftDown;
            groundLift = dt > 0f ? Mathf.Lerp(groundLift, need, 1f - Mathf.Exp(-dt * rate)) : need;
            // the camera itself never under ground + margin, at once (the ground is smooth: no jolt; the smoothing above is
            // for the sightline's share, which can change quickly over a crest)
            float hard = groundHeight(cp) + groundMargin - cp.y;
            float lift = Mathf.Max(groundLift, hard);
            LastGroundLift = Mathf.Max(lift, 0f);
            if (lift <= 1e-4f) return pose;
            Vector3 np = cp + Vector3.up * lift;
            // the view keeps its own pitch (the lake ahead stays where it was in the frame) and tips down only as far as
            // keeps her pivot within groundMaxBelow deg under the frame's centre
            Quaternion rot = pose.rot;
            Vector3 fwd = rot * Vector3.forward, toP = pivot - np;
            if (toP.sqrMagnitude > 1e-4f)
            {
                float below = Mathf.Asin(Mathf.Clamp(fwd.y, -1f, 1f)) * Mathf.Rad2Deg - Mathf.Asin(Mathf.Clamp(toP.normalized.y, -1f, 1f)) * Mathf.Rad2Deg;
                float extra = below - groundMaxBelow;
                if (extra > 0f) rot = Quaternion.AngleAxis(extra, rot * Vector3.right) * rot;
            }
            return new CamPose(np, rot, pose.fov);
        }

        /// <summary>The lift KeepOverGround gave the last frame (m; for the shots' logs).</summary>
        public float LastGroundLift { get; private set; }

        /// <summary>Yaw so that the camera looks along the given direction (e.g. back at the queue).</summary>
        public void LookAlong(Vector3 dir)
        {
            dir.y = 0; if (dir.sqrMagnitude < 1e-4f) return;
            yaw = Quaternion.LookRotation(dir).eulerAngles.y;
        }
    }
}
