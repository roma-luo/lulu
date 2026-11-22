using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The glide FBX's flower (Eva, 2026-11-22) held by Lulu's own model: the glide FBX sits beside the model with its
    /// own Lulu mesh hidden, plays the same Animator states, and every frame its Flower_Root is put on Lulu's right hand.
    /// (Eva's code, HANDOFF §5; put into the project 2026-11-22 by the river session: null checks added, the logic unchanged.
    /// Nothing calls it yet: chapter 1's Leap() and the lily pond landing will.)
    /// </summary>
    [DefaultExecutionOrder(1000)]       // after the Animator and LuluBody.LateUpdate
    public class GlideFlower : MonoBehaviour
    {
        Animator lulu, glide;
        Transform fRoot, gRH, oRH, gHips, gHead, oHips, oHead;
        Vector3 baseScale;
        float k = -1f;                  // game Lulu / glide FBX size (measured 0.969: Fit gives v03 about 1.066 m)

        public static GlideFlower Attach(Transform parent, Animator luluAnimator)
        {
            var slots = ArtSlots.Get();
            if (slots == null || slots.luluGlide == null || luluAnimator == null) return null;
            var go = Instantiate(slots.luluGlide, parent, false);
            go.name = "GlideFlower";
            go.transform.localPosition = Vector3.zero; go.transform.localRotation = Quaternion.identity;
            foreach (var c in go.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (var r in go.GetComponentsInChildren<Renderer>(true)) if (r.name.StartsWith("Lulu")) r.enabled = false;
            var gf = go.AddComponent<GlideFlower>();
            gf.lulu = luluAnimator;
            gf.glide = go.GetComponent<Animator>();
            gf.glide.runtimeAnimatorController = slots.luluAnimator;   // the same states as Lulu
            gf.glide.applyRootMotion = false;
            gf.glide.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            gf.fRoot = FindDeep(go.transform, "Flower_Root");
            if (gf.glide == null || gf.fRoot == null) { Debug.LogWarning("[Lulu] GlideFlower: the glide FBX has no Animator or no Flower_Root"); Destroy(go); return null; }
            gf.baseScale = gf.fRoot.localScale;
            gf.gRH = luluAnimator.GetBoneTransform(HumanBodyBones.RightHand);
            gf.gHips = luluAnimator.GetBoneTransform(HumanBodyBones.Hips);
            gf.gHead = luluAnimator.GetBoneTransform(HumanBodyBones.Head);
            gf.oRH = gf.glide.GetBoneTransform(HumanBodyBones.RightHand);
            gf.oHips = gf.glide.GetBoneTransform(HumanBodyBones.Hips);
            gf.oHead = gf.glide.GetBoneTransform(HumanBodyBones.Head);
            go.SetActive(false);
            return gf;
        }

        /// <summary>Call on the same frame, with the same fade, as Lulu's own CrossFade.</summary>
        public void Play(string state, float fade)
        {
            gameObject.SetActive(true);
            glide.CrossFade(state, fade);
        }

        public void Hide() => gameObject.SetActive(false);

        void LateUpdate()
        {
            if (lulu == null || fRoot == null || gRH == null || oRH == null || gHips == null || gHead == null || oHips == null || oHead == null) return;
            if (k < 0f) k = Vector3.Distance(gHead.position, gHips.position) / Mathf.Max(Vector3.Distance(oHead.position, oHips.position), 1e-4f);
            fRoot.localScale = baseScale;
            Quaternion dq = gRH.rotation * Quaternion.Inverse(oRH.rotation);   // same bone axes in both files
            Vector3 off = fRoot.position - oRH.position;
            fRoot.SetPositionAndRotation(gRH.position + dq * off * k, dq * fRoot.rotation);
            fRoot.localScale = baseScale * k;
        }

        static Transform FindDeep(Transform t, string n)
        {
            if (t.name == n) return t;
            foreach (Transform c in t) { var r = FindDeep(c, n); if (r != null) return r; }
            return null;
        }
    }
}
