using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-11-23) Lulu's standing and walking (Lulu_Idle, Lulu_Walk from Assets/Art/Locomotion) put straight onto
    /// her bones, after the Animator, the way LuluBoatPose plays the boat clips.
    ///
    /// Why: char_lulu_v03 and the locomotion FBX are the same rig (same bind pose, same bones, same axes), but played as
    /// Humanoid, Unity re-expresses the clips in muscle space and moves the twist along her arms: standing, her arms
    /// stood out and the forearms were wrung; walking, they flipped back and forth from frame to frame. Sampled as
    /// Generic clips on her own skeleton, nothing is re-expressed. (The run keeps going through the Animator: its arms
    /// swing with no twist, and it looks right as Humanoid.)
    ///
    /// The Animator still decides everything (states, transitions, WalkRate): this component only reads how much of
    /// Stand / Walk it is playing and at what time, and replaces those clips' Humanoid pose by the Generic one.
    /// Arms give way to the story's hand IK (CharacterModel.handWeight), legs to the crouch's foot pinning (footWeight).
    /// Soles: the idle stands on the ground the game measured her on (within 0.04 cm), the walk dips at most 0.4 cm, so
    /// the walk no longer needs CharacterModel.walkDrop (LuluBody sets it to 0 when this component is on).
    /// </summary>
    [DefaultExecutionOrder(-60)]     // after the Animator; before LuluBoatPose (-50), which takes over in the boat
    public class LuluLocoPose : MonoBehaviour
    {
        public AnimationClip idle, walk;
        public CharacterModel model;
        [Tooltip("Off: the Animator's Humanoid idle / walk as before (for comparing)")] public bool active = true;

        static readonly int StandHash = Animator.StringToHash("Stand"), WalkHash = Animator.StringToHash("Walk");

        GameObject proxyRoot;
        Transform[] bones, proxy;
        byte[] group;                 // 0 body, 1 arm (hand IK), 2 leg (foot pinning)
        Vector3[] pA, pB; Quaternion[] qA, qB;

        public static LuluLocoPose Attach(CharacterModel model, AnimationClip idle, AnimationClip walk)
        {
            if (model == null || model.animator == null || idle == null || walk == null) return null;
            var p = model.GetComponent<LuluLocoPose>() ?? model.gameObject.AddComponent<LuluLocoPose>();
            p.model = model; p.idle = idle; p.walk = walk;
            return p;
        }

        void Collect()
        {
            if (bones != null && proxyRoot != null) return;
            // sampled onto a bare copy of her skeleton (no Animator), then copied bone by bone (as LuluBoatPose)
            var list = new System.Collections.Generic.List<Transform>();
            var plist = new System.Collections.Generic.List<Transform>();
            proxyRoot = new GameObject(name + " (loco pose)") { hideFlags = HideFlags.HideAndDontSave };
            proxyRoot.AddComponent<Animator>();        // (2026-11-24) a built player will not sample a clip without one, see LuluBoatPose
            void Copy(Transform src, Transform dstParent)
            {
                foreach (Transform c in src)
                {
                    var d = new GameObject(c.name) { hideFlags = HideFlags.HideAndDontSave }.transform;
                    d.SetParent(dstParent, false);
                    c.GetLocalPositionAndRotation(out var lp, out var lr);
                    d.SetLocalPositionAndRotation(lp, lr); d.localScale = c.localScale;
                    if (c.name.StartsWith("mixamorig:")) { list.Add(c); plist.Add(d); }
                    Copy(c, d);
                }
            }
            Copy(transform, proxyRoot.transform);
            bones = list.ToArray(); proxy = plist.ToArray();
            int n = bones.Length;
            group = new byte[n];
            for (int i = 0; i < n; i++)
            {
                string b = bones[i].name;
                if (b.Contains("Shoulder") || b.Contains("Arm") || b.Contains("Hand")) group[i] = 1;
                else if (b.Contains("UpLeg") || b.Contains("Leg") || b.Contains("Foot") || b.Contains("Toe")) group[i] = 2;
            }
            pA = new Vector3[n]; pB = new Vector3[n]; qA = new Quaternion[n]; qB = new Quaternion[n];
        }

        void OnDestroy() { if (proxyRoot != null) Destroy(proxyRoot); }

        // how much of the idle / walk the Animator is playing now, and where in each
        static void Weigh(AnimatorStateInfo s, float w, ref float wIdle, ref float tIdle, ref float wWalk, ref float tWalk, float idleLen, float walkLen)
        {
            if (w <= 0f) return;
            if (s.shortNameHash == StandHash) { wIdle += w; tIdle = Mathf.Repeat(s.normalizedTime, 1f) * idleLen; }
            else if (s.shortNameHash == WalkHash) { wWalk += w; tWalk = Mathf.Repeat(s.normalizedTime, 1f) * walkLen; }
        }

        void LateUpdate()
        {
            if (!active || model == null || idle == null || walk == null) return;
            var anim = model.animator;
            if (anim == null || !anim.isActiveAndEnabled || anim.runtimeAnimatorController == null) return;

            float wIdle = 0f, wWalk = 0f, tIdle = 0f, tWalk = 0f;
            var cur = anim.GetCurrentAnimatorStateInfo(0);
            if (anim.IsInTransition(0))
            {
                float u = Mathf.Clamp01(anim.GetAnimatorTransitionInfo(0).normalizedTime);
                Weigh(cur, 1f - u, ref wIdle, ref tIdle, ref wWalk, ref tWalk, idle.length, walk.length);
                Weigh(anim.GetNextAnimatorStateInfo(0), u, ref wIdle, ref tIdle, ref wWalk, ref tWalk, idle.length, walk.length);
            }
            else Weigh(cur, 1f, ref wIdle, ref tIdle, ref wWalk, ref tWalk, idle.length, walk.length);
            float total = Mathf.Clamp01(wIdle + wWalk);
            if (total <= 0f) return;

            Collect();
            int n = bones.Length;
            for (int i = 0; i < n; i++) bones[i].GetLocalPositionAndRotation(out pA[i], out qA[i]);     // the Animator's pose

            // the Generic pose: idle, walk, or the two mixed as the Animator mixes them
            if (wIdle > 0f) { idle.SampleAnimation(proxyRoot, tIdle); for (int i = 0; i < n; i++) proxy[i].GetLocalPositionAndRotation(out pB[i], out qB[i]); }
            if (wWalk > 0f)
            {
                walk.SampleAnimation(proxyRoot, tWalk);
                float k = wIdle > 0f ? wWalk / (wIdle + wWalk) : 1f;
                for (int i = 0; i < n; i++)
                {
                    proxy[i].GetLocalPositionAndRotation(out var p, out var q);
                    if (k >= 1f) { pB[i] = p; qB[i] = q; }
                    else { pB[i] = Vector3.Lerp(pB[i], p, k); qB[i] = Quaternion.Slerp(qB[i], q, k); }
                }
            }

            float armW = total * (1f - Mathf.Clamp01(model.handWeight));
            float legW = total * (1f - Mathf.Clamp01(model.footWeight));
            for (int i = 0; i < n; i++)
            {
                float w = group[i] == 1 ? armW : group[i] == 2 ? legW : total;
                if (w <= 0f) continue;
                if (w >= 1f) bones[i].SetLocalPositionAndRotation(pB[i], qB[i]);
                else bones[i].SetLocalPositionAndRotation(Vector3.Lerp(pA[i], pB[i], w), Quaternion.Slerp(qA[i], qB[i], w));
            }
        }
    }
}
