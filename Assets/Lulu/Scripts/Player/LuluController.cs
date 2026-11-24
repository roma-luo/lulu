using System;
using UnityEngine;

namespace Lulu
{
    public enum MoveMode { Walk, Scripted, Boat, Climb, Locked }

    /// <summary>
    /// Lulu's movement: slow, steady walk; jog while Shift is held (C03); camera-relative WASD.
    /// Chapters switch the mode: the boat carries him, the climb is one step per W press,
    /// scripted beats move him on their own.
    /// </summary>
    [RequireComponent(typeof(CharacterController))]
    public class LuluController : MonoBehaviour
    {
        public float walkSpeed = 1.6f;
        public float jogSpeed = 3.8f;
        [Tooltip("Chapter 4 slows him from 100% to about 60%.")]
        public float speedScale = 1f;
        public bool canJog = true;
        public MoveMode mode = MoveMode.Walk;
        public LuluBody body;
        public float turnSpeed = 540f;

        /// <summary>While calibrating a static sound he stays put; a moving one he can follow.</summary>
        public bool holdStill;
        public float stride = 0.55f;

        public Vector3 Velocity { get; private set; }
        public bool IsJogging { get; private set; }
        public float DistanceWalked { get; private set; }
        public int Steps { get; private set; }
        public event Action<int> Footstep;

        CharacterController cc;
        float vy;
        float strideAcc;
        Vector3 scriptedTarget; float scriptedSpeed; bool scriptedMoving;
        Transform cam;

        public CharacterController CC => cc;

        void Awake()
        {
            cc = GetComponent<CharacterController>();
            cc.stepOffset = 0.32f; cc.slopeLimit = 50f; cc.skinWidth = 0.03f;
            // (Docs/art/LOCOMOTION.md) the capsule rests skinWidth over the ground: its bottom is put that much over his feet, so the
            // feet (the transform, where the model's soles are) stand on the ground instead of 3 cm over it
            cc.height = LuluBody.Height; cc.radius = 0.22f; cc.center = new Vector3(0, LuluBody.Height * 0.5f + cc.skinWidth, 0);
            if (body == null) body = GetComponent<LuluBody>();
            if (body == null) body = gameObject.AddComponent<LuluBody>();
            walkSpeed = Tuning.I.walkSpeed; jogSpeed = Tuning.I.jogSpeed;
        }

        void Start() { if (Camera.main != null) cam = Camera.main.transform; }

        public void Teleport(Vector3 pos, float yaw)
        {
            cc.enabled = false;
            transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
            cc.enabled = true;
            vy = 0;
            // (Eva 2026-11-23) a teleport is a new place: the safety net starts over here (it put him back at the Boot's spawn,
            // 49 m higher, the moment the cliff-tip test put him there)
            lastGround = pos; groundTimer = 0f; hasGround = true;
        }

        /// <summary>Walk on his own to a point (opening, scripted beats). Mode becomes Scripted until arrival.</summary>
        public void WalkTo(Vector3 target, float speed)
        {
            scriptedTarget = target; scriptedSpeed = speed; scriptedMoving = true;
            mode = MoveMode.Scripted;
        }

        public bool ScriptedArrived => !scriptedMoving;

        public void FaceTowards(Vector3 p, float t = 1f)
        {
            Vector3 d = p - transform.position; d.y = 0;
            if (d.sqrMagnitude < 0.0001f) return;
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(d), t);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) return;
            Vector3 move = Vector3.zero;
            IsJogging = false;

            switch (mode)
            {
                case MoveMode.Walk:
                    if (LuluInput.Live && !holdStill)
                    {
                        Vector2 m = LuluInput.Move;
                        if (cam == null && Camera.main != null) cam = Camera.main.transform;
                        Vector3 f = cam != null ? cam.forward : transform.forward; f.y = 0; f.Normalize();
                        Vector3 r = cam != null ? cam.right : transform.right; r.y = 0; r.Normalize();
                        Vector3 dir = f * m.y + r * m.x;
                        if (dir.sqrMagnitude > 1f) dir.Normalize();
                        IsJogging = canJog && LuluInput.Jog && dir.sqrMagnitude > 0.01f;
                        float speed = (IsJogging ? jogSpeed : walkSpeed) * speedScale;
                        move = dir * speed;
                        if (dir.sqrMagnitude > 0.01f)
                            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(dir), turnSpeed * dt);
                    }
                    break;
                case MoveMode.Scripted:
                    if (scriptedMoving)
                    {
                        Vector3 d = scriptedTarget - transform.position; d.y = 0;
                        if (d.magnitude < 0.15f) { scriptedMoving = false; }
                        else
                        {
                            move = d.normalized * scriptedSpeed;
                            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(d), turnSpeed * 0.5f * dt);
                        }
                    }
                    break;
                default:
                    break; // Boat / Climb / Locked: other systems place him
            }

            if (mode == MoveMode.Walk || mode == MoveMode.Scripted)
            {
                if (cc.isGrounded && vy < 0) vy = -1f;
                vy += Physics.gravity.y * dt;
                Vector3 total = move + Vector3.up * vy;
                cc.Move(total * dt);
                Velocity = move;
                float d = move.magnitude * dt;
                DistanceWalked += d;
                strideAcc += d;
                float s = IsJogging ? stride * 1.6f : stride;
                if (strideAcc >= s) { strideAcc -= s; Steps++; Footstep?.Invoke(Steps); }
            }
            else Velocity = Vector3.zero;
        }

        /// <summary>Ride on something (the boat seat, the lift). Null detaches and walks again.</summary>
        public Transform attachedTo;

        public void Attach(Transform t, MoveMode m)
        {
            attachedTo = t; mode = m;
            cc.enabled = t == null;
        }

        public void Detach(MoveMode m = MoveMode.Walk)
        {
            attachedTo = null; cc.enabled = true; mode = m; vy = 0f;
        }

        // safety net: nobody falls out of the world, whatever gap a level has
        Vector3 lastGround; float groundTimer; bool hasGround;

        void CheckFall(float dt)
        {
            if (cc.enabled && cc.isGrounded)
            {
                groundTimer += dt;
                if (groundTimer > 1f) { groundTimer = 0f; lastGround = transform.position; hasGround = true; }
            }
            if (hasGround && mode == MoveMode.Walk && transform.position.y < lastGround.y - 25f)
            {
                Debug.Log($"[Lulu] fell out of the world near {lastGround}; put back");
                Teleport(lastGround + Vector3.up * 0.5f, transform.eulerAngles.y);
            }
        }

        void LateUpdate()
        {
            CheckFall(Time.deltaTime);
            if (attachedTo != null) transform.SetPositionAndRotation(attachedTo.position, attachedTo.rotation);
        }

        /// <summary>Place him directly (the climb tweens him from step to step).</summary>
        public void Place(Vector3 pos, Quaternion rot)
        {
            bool e = cc.enabled; cc.enabled = false;
            transform.SetPositionAndRotation(pos, rot);
            cc.enabled = e;
        }

        /// <summary>One step from outside (the climb), so footstep listeners still hear it.</summary>
        public void ExternalStep() { Steps++; Footstep?.Invoke(Steps); }
    }
}
