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

        public Camera Cam => cam;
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
        }

        public void SetProfile(CamProfile p, float blendSeconds)
        {
            goalProfile = p;
            profileBlendSpeed = blendSeconds <= 0 ? 1000f : 1f / blendSeconds;
            if (blendSeconds <= 0) profile = p;
        }

        /// <summary>Blend an absolute pose in over `blend` seconds. The function is evaluated every frame.</summary>
        public void SetOverride(Func<CamPose> fn, float blend)
        {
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
            // blend out from where the shot last was: the shot's subject may be destroyed right after this call
            var last = lastOverride;
            if (overrideFn != null) overrideFn = () => last;
            overrideTarget = 0f; overrideSpeed = blend <= 0 ? 1000f : 1f / blend;
            if (blend <= 0) { overrideW = 0f; overrideFn = null; }
        }

        /// <summary>The calibration close-up on the hands (pushes in; releases within 0.5 s).</summary>
        public void SetFocus(Func<CamPose> fn, float blendIn = 0.4f)
        {
            focusFn = fn; focusTarget = 1f; focusSpeed = 1f / Mathf.Max(0.01f, blendIn);
        }

        public void ClearFocus(float blendOut = 0.5f) { focusTarget = 0f; focusSpeed = 1f / Mathf.Max(0.01f, blendOut); }

        void LateUpdate()
        {
            if (target == null) return;
            float dt = Time.unscaledDeltaTime;
            if (Time.captureDeltaTime > 0f) dt = Time.captureDeltaTime;   // (autopilot frame-by-frame shots only: not the real time a save took)
            if (Game.Paused || Time.timeScale == 0f) dt = 0f;     // (time stopped otherwise only by the autopilot's three-sky shots)
            if (!init) SnapBehind();

            profile = CamProfile.Lerp(profile, goalProfile, Mathf.Clamp01(dt * profileBlendSpeed * 3f));

            if (orbitEnabled && LuluInput.Live && focusTarget <= 0f)
            {
                yaw += LuluInput.Look.x * orbitSpeed;
                pitch -= LuluInput.Look.y * orbitSpeed;
            }
            pitch = Mathf.Clamp(pitch, profile.minPitch, profile.maxPitch);

            Vector3 pivotGoal = target.position + Vector3.up * (profile.pivotHeight + extraHeight);
            pivotSmoothed = Vector3.Lerp(pivotSmoothed, pivotGoal, 1f - Mathf.Exp(-dt * 14f));
            if ((pivotSmoothed - pivotGoal).sqrMagnitude > 25f) pivotSmoothed = pivotGoal;

            Quaternion rot = Quaternion.Euler(pitch, yaw, 0);
            Vector3 shoulderPt = pivotSmoothed + rot * new Vector3(profile.shoulder, 0, 0);
            float wantDist = profile.distance + extraDistance;
            float dist = wantDist;
            Vector3 back = rot * Vector3.back;
            var hits = Physics.SphereCastAll(pivotSmoothed, collisionRadius, (shoulderPt + back * wantDist - pivotSmoothed).normalized,
                (shoulderPt + back * wantDist - pivotSmoothed).magnitude, collisionMask, QueryTriggerInteraction.Ignore);
            float best = float.MaxValue;
            foreach (var h in hits)
            {
                if (h.collider.transform.IsChildOf(target) || h.distance <= 0f) continue;
                if (h.distance < best) best = h.distance;
            }
            Vector3 camPos;
            if (best < float.MaxValue)
            {
                collidedDist = Mathf.Lerp(collidedDist, best, 1f - Mathf.Exp(-dt * 20f));
                Vector3 dir = (shoulderPt + back * wantDist - pivotSmoothed).normalized;
                camPos = pivotSmoothed + dir * Mathf.Max(0.3f, collidedDist);
            }
            else
            {
                collidedDist = Mathf.Lerp(collidedDist, (shoulderPt + back * wantDist - pivotSmoothed).magnitude, 1f - Mathf.Exp(-dt * 4f));
                Vector3 dir = (shoulderPt + back * wantDist - pivotSmoothed).normalized;
                camPos = pivotSmoothed + dir * collidedDist;
            }
            var pose = new CamPose(camPos, rot, profile.fov);
            if (basePoseOverride != null) pose = basePoseOverride();     // (chapter 1 only; see basePoseOverride)
            BasePose = pose;

            focusW = Mathf.MoveTowards(focusW, focusTarget, dt * focusSpeed);
            if (focusFn != null && focusW > 0f) pose = CamPose.Lerp(pose, focusFn(), Smooth(focusW));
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

            if (shake > 0f)
            {
                float t = Time.unscaledTime * 18f;
                pose.pos += new Vector3(Mathf.PerlinNoise(t, 0) - 0.5f, Mathf.PerlinNoise(0, t) - 0.5f, 0) * shake * 0.1f;
            }

            transform.SetPositionAndRotation(pose.pos, pose.rot);
            cam.fieldOfView = pose.fov;
            FinalPose = pose;
        }

        static float Smooth(float t) => t * t * (3f - 2f * t);

        /// <summary>Yaw so that the camera looks along the given direction (e.g. back at the queue).</summary>
        public void LookAlong(Vector3 dir)
        {
            dir.y = 0; if (dir.sqrMagnitude < 1e-4f) return;
            yaw = Quaternion.LookRotation(dir).eulerAngles.y;
        }
    }
}
