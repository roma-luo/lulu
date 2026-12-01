using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Where Eva's final models plug in (plan 04, handoff rules). Lives at Resources/ArtSlots.asset and is filled
    /// by Lulu/Art/Refresh Slots from Assets/Art/Incoming by file name (category_name_vN, highest N wins).
    /// Every slot left empty keeps the greybox.
    /// </summary>
    [CreateAssetMenu(menuName = "Lulu/Art Slots")]
    public class ArtSlots : ScriptableObject
    {
        [Tooltip("char_lulu_vN: humanoid rig, 1.1 m tall, feet at the origin, facing +Z")]
        public GameObject lulu;
        [Tooltip("char_dog_vN: generic rig; parts named Ear_L, Ear_R, Tail, Eye_L, Eye_R are animated by code")]
        public GameObject dog;
        [Tooltip("char_robot_vN: the one white faceless body; its first mesh is drawn instanced in the hall")]
        public GameObject robot;
        [Tooltip("char_xiaohe_vN: for the three memories (scaled to 6, 8, 10 years old)")]
        public GameObject xiaohe;
        public RuntimeAnimatorController luluAnimator;
        [Tooltip("Lulu in the leaf boat (Assets/Art/Boat/Lulu_Boat.fbx, Generic): played on her bones by LuluBoatPose, not by the Animator")]
        public AnimationClip luluBoard, luluRowIdle, luluRow;
        [Tooltip("Lulu_Idle / Lulu_Walk as Generic clips (Assets/Art/Locomotion/Generic): played on her bones by LuluLocoPose over the Animator's Humanoid ones")]
        public AnimationClip luluIdleGeneric, luluWalkGeneric;
        [Tooltip("Eva's flower glide (Assets/Art/Glide/Lulu_FlowerGlide.fbx): Lulu + a flower on her right hand, Glide_Jump/Loop/Land; its flower is held by the game Lulu through GlideFlower")]
        public GameObject luluGlide;
        [Tooltip("The robot Lulu (v03 on) is rigid metal: no bending the spine, thigh forward ≤ 28°, knee ≤ 40°, " +
                 "so it cannot crouch or sit (its maker's notes). The body then stands where it would crouch or sit.")]
        public bool luluRigid;
        [Tooltip("Ground speed (m/s at 1.1 m tall) at which Lulu's walk clip plays at rate 1 without the feet sliding")]
        public float luluWalkSpeed = 1.2f;
        [Tooltip("Ground speed (m/s at 1.1 m tall) at which Lulu's run clip plays at rate 1; 0 = no run clip, the walk speeds up")]
        public float luluRunSpeed;
        [Tooltip("(Docs/art/LOCOMOTION.md) metres the model is let down at the walk / run speed so the soles' lowest point is on the ground (measured by LuluLocoCheck)")]
        public float luluWalkDrop, luluRunDrop;

        static ArtSlots cached;
        static bool looked;
        public static ArtSlots Get()
        {
            if (!looked) { cached = Resources.Load<ArtSlots>("ArtSlots"); looked = true; }
            return cached;
        }
    }

    /// <summary>
    /// A final character model placed inside a greybox character. The greybox parts stay as invisible
    /// targets (hands, palm, ears) so all story code keeps working unchanged; the model follows them:
    /// humanoid hands by IK, named parts by copying rotation. Surface states tint every renderer.
    /// </summary>
    public class CharacterModel : MonoBehaviour
    {
        public Animator animator;
        public Transform ikLeft, ikRight;
        [Range(0, 1)] public float handWeight;
        Renderer[] renderers;
        MaterialPropertyBlock block;

        public static CharacterModel Attach(GameObject prefab, Transform parent, RuntimeAnimatorController controller)
        {
            var go = Instantiate(prefab, parent, false);
            go.name = prefab.name;
            go.transform.localPosition = Vector3.zero;
            go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            var m = go.AddComponent<CharacterModel>();
            m.animator = go.GetComponentInChildren<Animator>();
            if (m.animator != null) m.animator.applyRootMotion = false;   // the controllers move the characters
            if (m.animator != null && controller != null && m.animator.runtimeAnimatorController == null) m.animator.runtimeAnimatorController = controller;
            m.renderers = go.GetComponentsInChildren<Renderer>();
            m.block = new MaterialPropertyBlock();
            if (ToonCharacters) Repaint(m.renderers);
            return m;
        }

        /// <summary>
        /// The incoming character models come with physically-based materials; everything round them is painted
        /// with Lulu/Toon (STYLE §2). Off, they are drawn as delivered.
        /// </summary>
        public static bool ToonCharacters = true;
        static readonly System.Collections.Generic.Dictionary<Material, Material> painted = new System.Collections.Generic.Dictionary<Material, Material>();

        /// <summary>
        /// Gives each opaque material of an instantiated model a Lulu/Toon twin with the same colour map and colour,
        /// so the character sits in the same light, shadow colour, mist and fog as the world. Only the instance in
        /// the scene is touched, at run time: the model's own files and materials are left exactly as delivered.
        /// </summary>
        static void Repaint(Renderer[] renderers)
        {
            var toon = Shader.Find("Lulu/Toon");
            if (toon == null) return;
            foreach (var r in renderers)
            {
                if (r == null || r is ParticleSystemRenderer) continue;
                var mats = r.sharedMaterials;
                bool changed = false;
                for (int i = 0; i < mats.Length; i++)
                {
                    var src = mats[i];
                    if (src == null || src.shader == toon || src.renderQueue >= 2450) continue;      // leave cut-out and transparent parts alone
                    if (!painted.TryGetValue(src, out var twin) || twin == null)
                    {
                        twin = new Material(toon) { name = src.name + " (toon)" };
                        Texture map = src.HasProperty("_BaseMap") ? src.GetTexture("_BaseMap") : src.HasProperty("_MainTex") ? src.GetTexture("_MainTex") : null;
                        if (map != null) twin.SetTexture("_BaseMap", map);
                        Color c = src.HasProperty("_BaseColor") ? src.GetColor("_BaseColor") : src.HasProperty("_Color") ? src.GetColor("_Color") : Color.white;
                        twin.SetColor("_BaseColor", c);
                        twin.SetFloat("_BrushStrength", 0.02f);       // a face is not a wall: almost no brush noise
                        twin.SetFloat("_Rim", 0.3f);                  // the sky on their edges keeps them off the background
                        twin.SetFloat("_Cull", src.HasProperty("_Cull") ? src.GetFloat("_Cull") : 2f);
                        twin.EnableKeyword("_EMISSION");              // LuluBody and MechDog glow through the property block
                        twin.SetColor("_EmissionColor", Color.black);
                        painted[src] = twin;
                    }
                    mats[i] = twin;
                    changed = true;
                }
                if (changed) r.sharedMaterials = mats;
            }
        }

        /// <summary>
        /// Scale to a height and stand the feet on the parent's origin, whatever the file's size and pivot.
        /// Measures the mesh itself: a skinned renderer's bounds are padded for animation.
        /// </summary>
        public void Fit(float height)
        {
            if (renderers == null || renderers.Length == 0) return;
            var parent = transform.parent;
            float lo = float.MaxValue, hi = float.MinValue;
            foreach (var r in renderers) MeasureY(r, parent, ref lo, ref hi);
            float h = hi - lo;
            if (h <= 0.0001f) return;
            float k = height / h;
            transform.localScale *= k;
            var p = transform.localPosition;
            p.y -= lo * k;
            transform.localPosition = p;
            restY = p.y;
        }

        static void MeasureY(Renderer r, Transform space, ref float lo, ref float hi)
        {
            Mesh mesh = null, baked = null;
            if (r is SkinnedMeshRenderer sk && sk.sharedMesh != null && sk.sharedMesh.isReadable) { baked = new Mesh(); sk.BakeMesh(baked, true); mesh = baked; }
            else if (r.TryGetComponent<MeshFilter>(out var mf) && mf.sharedMesh != null && mf.sharedMesh.isReadable) mesh = mf.sharedMesh;
            if (mesh != null)
            {
                foreach (var v in mesh.vertices) Include(r.transform.TransformPoint(v), space, ref lo, ref hi);
                if (baked != null) Destroy(baked);
                return;
            }
            // no readable mesh: the renderer's bounds, padded for animation but the right size
            Include(r.bounds.min, space, ref lo, ref hi);
            Include(r.bounds.max, space, ref lo, ref hi);
        }

        static void Include(Vector3 world, Transform space, ref float lo, ref float hi)
        {
            float y = space != null ? space.InverseTransformPoint(world).y : world.y;
            lo = Mathf.Min(lo, y); hi = Mathf.Max(hi, y);
        }

        float restY;
        /// <summary>Raise the model inside its parent, over the height Fit gave it.</summary>
        public void SetLift(float lift)
        {
            var p = transform.localPosition;
            p.y = restY + lift - moveDrop;
            transform.localPosition = p;
        }

        Transform feetSpace;
        Vector3 footL, footR;
        [Range(0, 1)] public float footWeight;
        /// <summary>Remember where the feet stand, so a crouch can bend the knees and leave them there.</summary>
        public void PinFeet(Transform space)
        {
            if (animator == null || !animator.isHuman) return;
            feetSpace = space;
            footL = space.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.LeftFoot).position);
            footR = space.InverseTransformPoint(animator.GetBoneTransform(HumanBodyBones.RightFoot).position);
        }

        public Transform Find(string part)
        {
            foreach (var t in GetComponentsInChildren<Transform>())
                if (t.name.Replace("_", "").ToLowerInvariant().Contains(part.Replace("_", "").ToLowerInvariant())) return t;
            return null;
        }

        /// <summary>Tint (grey) and glow for the surface states (B03, K04).</summary>
        public void SetSurface(Color tint, Color emission)
        {
            if (renderers == null) return;
            foreach (var r in renderers)
            {
                if (r == null) continue;
                r.GetPropertyBlock(block);
                block.SetColor("_BaseColor", tint);
                block.SetColor("_EmissionColor", emission);
                r.SetPropertyBlock(block);
            }
        }

        /// <summary>The speeds at which the walk and run clips play at rate 1 (ArtSlots); the rate follows the real speed so the feet don't slide.</summary>
        public float walkClipSpeed = 1.2f, runClipSpeed;

        /// <summary>(Docs/art/LOCOMOTION.md) How far the model is let down while it walks / runs (m). The v3 walk and run, played on
        /// char_lulu_v03 through Humanoid, keep the soles 1.6–3.2 cm (walk) and at least 2.1 cm (run) over the ground the rest pose
        /// stands on (LuluLocoCheck; the idle stays on it): the lowest point of each cycle is put back on the ground. 0 = off.</summary>
        public float walkDrop, runDrop;
        float moveDrop;

        public void SetAnim(float speed, float crouch, bool sit)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            float w = Mathf.Max(0.1f, walkClipSpeed);
            float want = sit ? 0f : speed <= w ? walkDrop * Mathf.Clamp01(speed / w) : Mathf.Lerp(walkDrop, runClipSpeed > w ? runDrop : walkDrop, Mathf.Clamp01((speed - w) / Mathf.Max(0.1f, runClipSpeed - w)));
            moveDrop = Mathf.MoveTowards(moveDrop, want, Time.deltaTime * 0.2f);
            animator.SetFloat("Speed", speed);
            animator.SetFloat("WalkRate", Mathf.Clamp(speed / Mathf.Max(0.1f, walkClipSpeed), 0.5f, 2.5f));
            if (runClipSpeed > 0f) animator.SetFloat("RunRate", Mathf.Clamp(speed / runClipSpeed, 0.5f, 2f));
            animator.SetFloat("Crouch", crouch);
            animator.SetBool("Sit", sit);
        }

        void OnAnimatorIK(int layer)
        {
            if (animator == null || !animator.isHuman) return;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftHand, handWeight);
            animator.SetIKPositionWeight(AvatarIKGoal.RightHand, handWeight);
            if (ikLeft != null) animator.SetIKPosition(AvatarIKGoal.LeftHand, ikLeft.position);
            if (ikRight != null) animator.SetIKPosition(AvatarIKGoal.RightHand, ikRight.position);
            if (feetSpace == null) return;
            animator.SetIKPositionWeight(AvatarIKGoal.LeftFoot, footWeight);
            animator.SetIKPositionWeight(AvatarIKGoal.RightFoot, footWeight);
            animator.SetIKPosition(AvatarIKGoal.LeftFoot, feetSpace.TransformPoint(footL));
            animator.SetIKPosition(AvatarIKGoal.RightFoot, feetSpace.TransformPoint(footR));
        }
    }
}
