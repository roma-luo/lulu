using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-11-23) Lulu in the water, until the colleague's Water_Hang / Water_Swim clips come: a pose made in muscle space
    /// (HumanPoseHandler), after the Animator and LuluLocoPose, so it works whatever the Animator plays and stays inside the
    /// joint ranges that do not cut through his shell (no spine or neck turn; thighs at most ~30 degrees forward; arms kept out
    /// from the chest).
    ///   Curl: sinking — knees drawn up, arms folding in, head down. (Lying back is the body's rotation: Chapter3River.Fall.)
    ///   Swim: a small robot's stroke — arms paddling in turn, kicks; it moves in clipped, held steps (a machine, not a swimmer).
    ///         The right arm swings less (the memory under the boat reaches with it by IK).
    /// Off fades it out (0.5 s); the boat's pose (LuluBoatPose) takes over in the boat.
    /// </summary>
    [DefaultExecutionOrder(-40)]     // after LuluLocoPose (-60) and LuluBoatPose (-50)
    public class LuluWaterPose : MonoBehaviour
    {
        public enum Mode { Off, Curl, Swim }
        public Mode mode = Mode.Off;
        [Range(0, 1)] public float curl;           // how far into the curl (Curl)
        [Range(0, 1)] public float effort;         // how hard he swims (Swim): 0 treading, 1 full speed
        public float strokeHz = 0.75f;

        Animator anim;
        HumanPoseHandler handler;
        HumanPose pose;
        float w, phase;
        int[] m;                                   // muscle indices, see Ids

        static readonly string[] Ids =
        {
            "Left Upper Leg Front-Back", "Right Upper Leg Front-Back", "Left Upper Leg In-Out", "Right Upper Leg In-Out",
            "Left Lower Leg Stretch", "Right Lower Leg Stretch", "Left Foot Up-Down", "Right Foot Up-Down",
            "Left Arm Down-Up", "Right Arm Down-Up", "Left Arm Front-Back", "Right Arm Front-Back",
            "Left Forearm Stretch", "Right Forearm Stretch", "Left Hand Down-Up", "Right Hand Down-Up",
            "Head Nod Down-Up", "Left Arm Twist In-Out", "Right Arm Twist In-Out", "Left Forearm Twist In-Out", "Right Forearm Twist In-Out",
        };
        const int ULegL = 0, ULegR = 1, ULegInL = 2, ULegInR = 3, LLegL = 4, LLegR = 5, FootL = 6, FootR = 7,
                  ArmUpL = 8, ArmUpR = 9, ArmFwdL = 10, ArmFwdR = 11, ForeL = 12, ForeR = 13, HandL = 14, HandR = 15,
                  Head = 16, ArmTwL = 17, ArmTwR = 18, ForeTwL = 19, ForeTwR = 20;
        float[] target, last, from;
        Mode lastMode = Mode.Off;
        float sw = 1f;                             // (Eva 2026-11-24) 0..1 through a change of pose (curl -> swim), not a snap
        public float switchTime = 0.9f;

        /// <summary>(Eva 2026-11-24) Off at once, no fade: nothing of the water pose is left over the boat's (LuluBoatPose).</summary>
        public void Kill() { mode = Mode.Off; w = 0f; sw = 1f; lastMode = Mode.Off; }

        public static LuluWaterPose Attach(Animator a)
        {
            if (a == null || a.avatar == null || !a.avatar.isHuman) return null;
            var p = a.GetComponent<LuluWaterPose>() ?? a.gameObject.AddComponent<LuluWaterPose>();
            p.anim = a;
            return p;
        }

        bool Init()
        {
            if (handler != null) return true;
            if (anim == null) anim = GetComponent<Animator>();
            if (anim == null || anim.avatar == null || !anim.avatar.isHuman) return false;
            handler = new HumanPoseHandler(anim.avatar, anim.transform);
            m = new int[Ids.Length];
            var names = HumanTrait.MuscleName;
            for (int i = 0; i < Ids.Length; i++) m[i] = System.Array.IndexOf(names, Ids[i]);
            target = new float[Ids.Length]; last = new float[Ids.Length]; from = new float[Ids.Length];
            return true;
        }

        void OnDestroy() { handler?.Dispose(); }

        // a machine's motion: holds at each end, then moves quickly through the middle
        static float Mech(float x) => Mathf.SmoothStep(-1f, 1f, Mathf.InverseLerp(-0.55f, 0.55f, Mathf.Sin(x)));

        void LateUpdate()
        {
            w = Mathf.MoveTowards(w, mode == Mode.Off ? 0f : 1f, Time.deltaTime / 0.5f);
            if (w <= 0f || !Init() || !anim.isActiveAndEnabled) return;
            handler.GetHumanPose(ref pose);
            if (pose.muscles == null || pose.muscles.Length == 0) return;
            for (int i = 0; i < Ids.Length; i++) target[i] = m[i] >= 0 ? pose.muscles[m[i]] : 0f;

            if (mode == Mode.Curl)
            {
                float c = Mathf.Clamp01(curl);
                target[ULegL] = target[ULegR] = 0.55f * c;               // thighs up (~30 deg)
                target[ULegInL] = target[ULegInR] = 0.1f * c;            // a little together
                target[LLegL] = target[LLegR] = Mathf.Lerp(0.9f, -0.15f, c);   // knees bent
                target[FootL] = target[FootR] = 0.3f * c;
                target[ArmUpL] = target[ArmUpR] = Mathf.Lerp(-0.2f, 0.05f, c); // arms a little away from the body
                target[ArmFwdL] = target[ArmFwdR] = 0.55f * c;           // forward, hugging (not into the chest)
                target[ForeL] = target[ForeR] = Mathf.Lerp(0.9f, 0.05f, c);   // elbows bent
                target[HandL] = target[HandR] = 0.2f * c;
                target[Head] = -0.35f * c;                               // looking down at his knees (the head, not the neck)
                target[ArmTwL] = target[ArmTwR] = target[ForeTwL] = target[ForeTwR] = 0f;
            }
            else if (mode == Mode.Swim)
            {
                float e = Mathf.Clamp01(effort);
                phase += Time.deltaTime * Mathf.PI * 2f * strokeHz * Mathf.Lerp(0.45f, 1f, e);
                float a = Mathf.Lerp(0.35f, 1f, e);
                float sL = Mech(phase), sR = Mech(phase + Mathf.PI);
                // arms: forward and out, then pulled back along the side; the elbow folds on the way forward
                target[ArmUpL] = 0.25f + 0.2f * a * (0.5f + 0.5f * sL);
                target[ArmUpR] = 0.25f + 0.12f * a * (0.5f + 0.5f * sR);
                target[ArmFwdL] = 0.1f + 0.6f * a * sL;
                target[ArmFwdR] = 0.1f + 0.3f * a * sR;                 // (less: the IK reach under the boat)
                target[ForeL] = Mathf.Lerp(0.85f, 0.35f, 0.5f + 0.5f * sL);
                target[ForeR] = Mathf.Lerp(0.85f, 0.55f, 0.5f + 0.5f * sR);
                target[HandL] = target[HandR] = 0f;
                // legs: small alternating kicks, knees soft
                float k = Mech(phase * 2f);
                target[ULegL] = 0.12f + 0.18f * a * k;
                target[ULegR] = 0.12f - 0.18f * a * k;
                target[ULegInL] = target[ULegInR] = 0f;
                target[LLegL] = 0.55f - 0.25f * a * Mathf.Max(0f, k);
                target[LLegR] = 0.55f - 0.25f * a * Mathf.Max(0f, -k);
                target[FootL] = target[FootR] = -0.3f;                   // toes pointed
                target[Head] = 0.15f;                                    // looking a little ahead
                target[ArmTwL] = target[ArmTwR] = target[ForeTwL] = target[ForeTwR] = 0f;
            }
            if (mode != lastMode)
            {
                if (lastMode != Mode.Off && mode != Mode.Off) { System.Array.Copy(last, from, last.Length); sw = 0f; }
                lastMode = mode;
            }
            if (sw < 1f)
            {
                sw = Mathf.Min(1f, sw + Time.deltaTime / Mathf.Max(switchTime, 0.01f));
                float k = Mathf.SmoothStep(0f, 1f, sw);
                for (int i = 0; i < Ids.Length; i++) target[i] = Mathf.Lerp(from[i], target[i], k);
            }
            System.Array.Copy(target, last, last.Length);
            for (int i = 0; i < Ids.Length; i++)
                if (m[i] >= 0) pose.muscles[m[i]] = Mathf.Lerp(pose.muscles[m[i]], Mathf.Clamp(target[i], -1f, 1f), w);
            handler.SetHumanPose(ref pose);
        }
    }

    /// <summary>(Eva 2026-11-23) A few bubbles now and then from his head while he is under; they wobble up and go at the top.</summary>
    public class LuluBubbles : MonoBehaviour
    {
        public Transform head;
        public float waterTop = float.MaxValue;
        public bool on;
        public Vector2 every = new Vector2(1.4f, 3.2f);
        float next;
        static Sprite sprite;
        readonly System.Collections.Generic.List<(Transform t, SpriteRenderer r, float vy, float ph, float age)> live =
            new System.Collections.Generic.List<(Transform, SpriteRenderer, float, float, float)>();

        static Sprite Ring()
        {
            if (sprite != null) return sprite;
            const int n = 32;
            var tx = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.DontSave };
            var px = new Color32[n * n];
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n * 0.5f, n * 0.5f)) / (n * 0.5f);
                    float rim = Mathf.SmoothStep(0.55f, 0.85f, d) * (1f - Mathf.SmoothStep(0.85f, 1f, d));
                    float fill = (1f - Mathf.SmoothStep(0f, 0.85f, d)) * 0.18f;
                    float hi = Vector2.Distance(new Vector2(x, y), new Vector2(n * 0.35f, n * 0.68f)) < n * 0.1f ? 0.9f : 0f;
                    px[y * n + x] = new Color32(235, 250, 255, (byte)(Mathf.Clamp01(Mathf.Max(rim, fill, hi)) * 255));
                }
            tx.SetPixels32(px); tx.Apply();
            sprite = Sprite.Create(tx, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f), n);
            return sprite;
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (on && head != null && Time.time >= next)
            {
                next = Time.time + Random.Range(every.x, every.y);
                int k = Random.Range(2, 6);
                for (int i = 0; i < k; i++)
                {
                    var go = new GameObject("bubble") { hideFlags = HideFlags.DontSave };
                    go.transform.position = head.position + head.forward * 0.12f + Random.insideUnitSphere * 0.05f + Vector3.down * (i * 0.06f);
                    go.transform.localScale = Vector3.one * Random.Range(0.025f, 0.07f);
                    var sr = go.AddComponent<SpriteRenderer>(); sr.sprite = Ring(); sr.color = new Color(1f, 1f, 1f, 0.85f);
                    live.Add((go.transform, sr, Random.Range(0.45f, 0.8f), Random.Range(0f, 6f), -i * 0.12f));
                }
            }
            var cam = Camera.main;
            for (int i = live.Count - 1; i >= 0; i--)
            {
                var b = live[i];
                b.age += dt;
                if (b.age > 0f)
                {
                    b.t.position += new Vector3(Mathf.Sin(b.age * 7f + b.ph) * 0.12f, b.vy, Mathf.Cos(b.age * 6f + b.ph) * 0.1f) * dt;
                    b.t.localScale *= 1f + dt * 0.08f;                   // a little bigger as they rise
                }
                if (cam != null) b.t.rotation = cam.transform.rotation;
                if (b.t.position.y > waterTop - 0.03f || b.age > 6f) { Destroy(b.t.gameObject); live.RemoveAt(i); continue; }
                live[i] = b;
            }
        }

        void OnDisable() { foreach (var b in live) if (b.t != null) Destroy(b.t.gameObject); live.Clear(); }
    }
}
