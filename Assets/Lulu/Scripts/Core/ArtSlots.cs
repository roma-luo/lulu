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
            if (m.animator != null && controller != null && m.animator.runtimeAnimatorController == null) m.animator.runtimeAnimatorController = controller;
            m.renderers = go.GetComponentsInChildren<Renderer>();
            m.block = new MaterialPropertyBlock();
            return m;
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

        public void SetAnim(float speed, float crouch, bool sit)
        {
            if (animator == null || animator.runtimeAnimatorController == null) return;
            animator.SetFloat("Speed", speed);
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
        }
    }
}
