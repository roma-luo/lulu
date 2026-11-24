using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Lulu in the leaf boat (2026-11-23): plays Lulu_Boat.fbx's three clips (Lulu_Board, Lulu_RowIdle, Lulu_Row) onto
    /// her bones exactly as they were authored, after the Animator, in LateUpdate.
    ///
    /// Why not through the Animator: the clips are made for this one skeleton and checked against the boat to the
    /// millimetre (no part of her, the leaf, the stems or the oars passes through another). Played as
    /// Humanoid, Unity re-expresses them in muscle space: the joints stay where they were, but the twist along the
    /// arms and legs is redistributed and the fingers are re-curled along the humanoid axes. Measured in Unity, that
    /// moves her skin up to 1 cm into the leaf and opens her fists by ~5 cm around the oar handles.
    /// Sampled as Generic clips on the same skeleton (a hidden copy of it, then copied over), nothing is
    /// re-expressed: what is shown is what was checked.
    ///
    /// The clips are Generic (Lulu_Boat.fbx imports with Rig = Generic, no avatar: Lulu/Art/Set Up Boat Animations).
    /// Her Animator keeps running underneath (walk, idle, ...); this component fades over it and back.
    ///   Board(): the jump in from the jetty (her GameObject sits on Boat.boardSpot; the clip is authored there)
    ///   Sit():   from the last frame of Lulu_Board (same pose) into Lulu_RowIdle (her GameObject on Boat.seat)
    ///   rowing:  Lulu_RowIdle ⇄ Lulu_Row, faded like the Animator transitions were (0.45 s in, 0.6 s out)
    ///   Stop():  fade back to the Animator
    ///   handsFree: the oars slide out through her closed fists through their curls, the fists open, the arms go to the
    ///            story's hand targets (two-bone reach); the same backwards when the story gives the hands back
    /// </summary>
    [DefaultExecutionOrder(-50)]     // after the Animator, before Boat (its oars follow her fists) and the camera
    public class LuluBoatPose : MonoBehaviour
    {
        public AnimationClip board, rowIdle, row;
        [Tooltip("Lulu_RowIdle → Lulu_Row fade (s)")] public float rowFadeIn = 0.45f;
        [Tooltip("Lulu_Row → Lulu_RowIdle fade (s)")] public float rowFadeOut = 0.6f;
        [Tooltip("Pulling on the oars (Lulu_Row) rather than sitting with them (Lulu_RowIdle)")] public bool rowing;

        [Header("Hands off the oars (the story's gestures in the boat: cupping a sound, reaching to the water)")]
        [Tooltip("Where the hands go when they are free (LuluBody's hand targets)")] public Transform ikLeft, ikRight;
        [Tooltip("True while the story wants her hands (LuluBody: pose != Down)")] public bool handsFree;
        [Tooltip("Seconds to let go: the oars slide out through her closed fists through their curls (0-30 %), the fists open (30-45 %), the arms go (45-100 %); the same back")]
        public float releaseTime = 1.2f;
        [Tooltip("The story's hand targets are made for her standing; seated on the leaf her chest is this much lower (m)")]
        public float seatedTargetDrop = 0.14f;
        const float SlideEnd = 0.30f, OpenEnd = 0.45f;

        enum Mode { Off, Board, Seated }
        Mode mode = Mode.Off;
        float weight, weightTarget, weightSpeed;     // over the Animator
        float tBoard, tIdle, tRow, rowMix, free;
        Transform armL, foreL, handL, armR, foreR, handR;
        bool[] isFinger;
        Transform[] bones, proxy;
        GameObject proxyRoot;
        Vector3[] pA, pB, pC; Quaternion[] qA, qB, qC;

        /// <summary>Seconds into Lulu_Board (it holds its last frame at the end).</summary>
        public float BoardTime => tBoard;
        public bool IsBoarding => mode == Mode.Board;
        public bool IsSeated => mode == Mode.Seated;
        /// <summary>0 = only the Animator, 1 = only the boat clips.</summary>
        public float Weight => weight;
        /// <summary>1 while the oars should follow her fists (Boat.grip); 0 while her fists are open or away.</summary>
        public float OarGrip => mode == Mode.Seated ? (free < SlideEnd + 0.02f ? 1f : 0f) : 0f;
        /// <summary>0..1: how far the oars have slid out through her fists through their curls (Boat.slide).</summary>
        public float OarSlide => mode == Mode.Seated ? Smooth(free / SlideEnd) : 0f;
        /// <summary>0..1: how far the hands are on their way to the story's targets.</summary>
        public float HandsOut => mode == Mode.Seated ? Smooth((free - OpenEnd) / (1f - OpenEnd)) : 0f;
        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }

        public static LuluBoatPose Attach(GameObject model, AnimationClip board, AnimationClip rowIdle, AnimationClip row)
        {
            if (model == null || board == null || rowIdle == null || row == null) return null;
            var p = model.GetComponent<LuluBoatPose>() ?? model.AddComponent<LuluBoatPose>();
            p.board = board; p.rowIdle = rowIdle; p.row = row;
            return p;
        }

        void Collect()
        {
            if (bones != null && proxyRoot != null) return;
            // The clips are sampled onto a bare copy of her skeleton (no Animator), then copied bone by bone:
            // sampled straight onto a GameObject with a humanoid Animator, Unity treats the Hips specially.
            var list = new System.Collections.Generic.List<Transform>();
            var plist = new System.Collections.Generic.List<Transform>();
            proxyRoot = new GameObject(name + " (boat pose)") { hideFlags = HideFlags.HideAndDontSave };
            // (2026-11-24) In a built player SampleAnimation refuses a GameObject with no Animator ("Non-Legacy animations
            // cannot be sampled outside the Editor without an Animator"): a bare one, no avatar and no controller.
            proxyRoot.AddComponent<Animator>();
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
            isFinger = new bool[n];
            for (int i = 0; i < n; i++)
            {
                string b = bones[i].name;
                isFinger[i] = b.Contains("Thumb") || b.Contains("Index") || b.Contains("Middle") || b.Contains("Ring") || b.Contains("Pinky");
                if (b == "mixamorig:LeftArm") armL = bones[i]; else if (b == "mixamorig:LeftForeArm") foreL = bones[i]; else if (b == "mixamorig:LeftHand") handL = bones[i];
                else if (b == "mixamorig:RightArm") armR = bones[i]; else if (b == "mixamorig:RightForeArm") foreR = bones[i]; else if (b == "mixamorig:RightHand") handR = bones[i];
            }
            pA = new Vector3[n]; pB = new Vector3[n]; pC = new Vector3[n];
            qA = new Quaternion[n]; qB = new Quaternion[n]; qC = new Quaternion[n];
        }

        /// <summary>Removes the hidden skeleton copy (also done when this component is destroyed).</summary>
        public void Release()
        {
            if (proxyRoot != null) { if (Application.isPlaying) Destroy(proxyRoot); else DestroyImmediate(proxyRoot); }
            proxyRoot = null; bones = null; proxy = null;
        }

        void OnDestroy() => Release();

        /// <summary>The jump into the boat, from its first frame, faded in over the Animator.</summary>
        public void Board(float fadeIn = 0.2f)
        {
            mode = Mode.Board; tBoard = 0f; rowing = false; rowMix = 0f; free = 0f;
            Fade(1f, fadeIn);
        }

        /// <summary>Seated with the oars: Lulu_RowIdle from its first frame (= Lulu_Board's last frame). No fade from Board.</summary>
        public void Sit(float fadeIn = 0f)
        {
            mode = Mode.Seated; tIdle = 0f; tRow = 0f; rowMix = rowing ? 1f : 0f; free = 0f;
            Fade(1f, fadeIn);
        }

        /// <summary>Back to the Animator.</summary>
        public void Stop(float fadeOut = 0.3f) => Fade(0f, fadeOut);

        void Fade(float to, float seconds)
        {
            weightTarget = to;
            if (seconds <= 0f) { weight = to; weightSpeed = 0f; }
            else weightSpeed = Mathf.Abs(to - weight) / seconds;
        }

        void LateUpdate() => Tick(Time.deltaTime);

        /// <summary>Advances the clocks by dt and poses the bones (LateUpdate calls it; tests call it directly).</summary>
        public void Tick(float dt)
        {
            if (mode == Mode.Off || board == null || rowIdle == null || row == null) return;
            weight = weightSpeed > 0f ? Mathf.MoveTowards(weight, weightTarget, weightSpeed * dt) : weightTarget;
            if (weight <= 0f && weightTarget <= 0f) { mode = Mode.Off; return; }
            Collect();
            int n = bones.Length;

            // the Animator's pose (only needed while fading)
            bool fading = weight < 1f;
            if (mode == Mode.Seated)
            {
                bool wantFree = handsFree && (ikLeft != null || ikRight != null);
                // the oars are let go only while not pulling; a stroke waits for the hands to be back
                free = Mathf.MoveTowards(free, wantFree ? 1f : 0f, dt / Mathf.Max(0.05f, releaseTime));
            }
            float open = mode == Mode.Seated ? Smooth((free - SlideEnd) / (OpenEnd - SlideEnd)) : 0f;
            if (fading || open > 0f) ReadModel(pA, qA);

            if (mode == Mode.Board)
            {
                tBoard = Mathf.Min(tBoard + dt, board.length);
                board.SampleAnimation(proxyRoot, tBoard);
                Read(pB, qB);
            }
            else
            {
                float wasMix = rowMix;
                bool pull = rowing && free <= 0f;
                rowMix = pull ? Mathf.MoveTowards(rowMix, 1f, dt / Mathf.Max(0.01f, rowFadeIn))
                                : Mathf.MoveTowards(rowMix, 0f, dt / Mathf.Max(0.01f, rowFadeOut));
                if (wasMix <= 0f && rowMix > 0f) tRow = 0f;            // a new stroke starts at the catch
                tIdle = Mathf.Repeat(tIdle + dt, rowIdle.length);
                if (rowMix > 0f) tRow = Mathf.Repeat(tRow + dt, row.length);
                if (rowMix < 1f) { rowIdle.SampleAnimation(proxyRoot, tIdle); Read(pB, qB); }
                if (rowMix > 0f)
                {
                    row.SampleAnimation(proxyRoot, tRow);
                    if (rowMix >= 1f) Read(pB, qB);
                    else
                    {
                        Read(pC, qC);
                        for (int i = 0; i < n; i++) { pB[i] = Vector3.Lerp(pB[i], pC[i], rowMix); qB[i] = Quaternion.Slerp(qB[i], qC[i], rowMix); }
                    }
                }
            }

            if (open > 0f)      // open fists: the Animator's relaxed fingers
                for (int i = 0; i < n; i++) if (isFinger[i]) qB[i] = Quaternion.Slerp(qB[i], qA[i], open);
            if (fading)
                for (int i = 0; i < n; i++) { pB[i] = Vector3.Lerp(pA[i], pB[i], weight); qB[i] = Quaternion.Slerp(qA[i], qB[i], weight); }
            for (int i = 0; i < n; i++) bones[i].SetLocalPositionAndRotation(pB[i], qB[i]);

            float reach = HandsOut * weight;
            if (reach > 0f)
            {
                Vector3 drop = -transform.up * seatedTargetDrop;
                if (ikLeft != null) ArmIK(armL, foreL, handL, ikLeft.position + drop, reach);
                if (ikRight != null) ArmIK(armR, foreR, handR, ikRight.position + drop, reach);
            }
        }

        /// <summary>Two-bone reach: the hand towards the target by w, the elbow bending the way it already bends.</summary>
        static void ArmIK(Transform upper, Transform lower, Transform hand, Vector3 target, float w)
        {
            if (upper == null || lower == null || hand == null) return;
            Vector3 a = upper.position, b = lower.position, c = hand.position;
            float la = (b - a).magnitude, lb = (c - b).magnitude;
            Vector3 t = Vector3.Lerp(c, target, w);
            Vector3 at = t - a;
            float d = Mathf.Clamp(at.magnitude, Mathf.Abs(la - lb) + 1e-4f, la + lb - 1e-4f);
            Vector3 dir = at.normalized;
            Vector3 bend = (b - a) - Vector3.Dot(b - a, dir) * dir;
            if (bend.sqrMagnitude < 1e-8f) bend = Vector3.down;
            bend.Normalize();
            float x = (la * la - lb * lb + d * d) / (2f * d), h = Mathf.Sqrt(Mathf.Max(0f, la * la - x * x));
            Vector3 elbow = a + dir * x + bend * h;
            upper.rotation = Quaternion.FromToRotation(b - a, elbow - a) * upper.rotation;
            Vector3 tt = a + dir * d;
            lower.rotation = Quaternion.FromToRotation(hand.position - lower.position, tt - lower.position) * lower.rotation;
        }

        void Read(Vector3[] p, Quaternion[] q)          // the sampled skeleton
        {
            for (int i = 0; i < proxy.Length; i++) proxy[i].GetLocalPositionAndRotation(out p[i], out q[i]);
        }

        void ReadModel(Vector3[] p, Quaternion[] q)     // her own bones, as the Animator left them
        {
            for (int i = 0; i < bones.Length; i++) bones[i].GetLocalPositionAndRotation(out p[i], out q[i]);
        }
    }
}
