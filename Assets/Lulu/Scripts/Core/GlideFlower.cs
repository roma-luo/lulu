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

        bool released;
        /// <summary>(River, §11.13) He lets go: the flower stops following his hand and is handed back (taken out of the glide
        /// FBX's hierarchy, so its Animator no longer moves it; its skinned petals keep their last pose). The caller moves it.</summary>
        public Transform Release()
        {
            if (fRoot == null) return null;
            released = true;
            foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true)) smr.updateWhenOffscreen = true;
            if (glide != null) glide.enabled = false;     // (its Animator keeps the flower bones bound: left on, it went on writing their local pose under the new parent)
            fRoot.SetParent(null, true);
            return fRoot;
        }

        Transform[] petals; Quaternion[] petalRest; Vector3[] petalAxis;
        Transform petalHead; readonly System.Collections.Generic.List<Material> riverMats = new System.Collections.Generic.List<Material>();
        static readonly int PetalHeadId = Shader.PropertyToID("_PetalHead");

        /// <summary>(§11.14) Its heart for Lulu/Toon's under-water light: from the root of a petal (deeper, less light through) to its tip.</summary>
        /// <summary>The flower's heart (Flower_Head), once Underwater has found it.</summary>
        public Transform Heart => petalHead;

        public void PetalLight(float length)
        {
            if (petalHead == null || riverMats.Count == 0) return;
            Vector4 h = new Vector4(petalHead.position.x, petalHead.position.y, petalHead.position.z, length);
            foreach (var m in riverMats) if (m != null) m.SetVector(PetalHeadId, h);
        }

        /// <summary>(River, §11.13) After Release: its materials become Lulu/Toon (so the water lights it like Lulu and the boat), the
        /// petals letting light through (through = _Translucency, tint its colour); and its petals are found for Bloom.</summary>
        public void Underwater(float through, Color tint)
        {
            RiverMaterials(through, tint);
            FindPetals();
        }

        /// <summary>(Eva 2026-11-24) Only the materials (Lulu/Toon, as Underwater makes them): called as the river's fall begins, so the
        /// flower has one look from the clouds to the water. Again later only sets through / tint.</summary>
        public void RiverMaterials(float through, Color tint)
        {
            if (riverMats.Count > 0)
            {
                foreach (var n in riverMats) if (n != null) { n.SetFloat("_Translucency", through); n.SetColor("_TransTint", tint); }
                return;
            }
            var sh = Shader.Find("Lulu/Toon");
            if (sh != null)
                foreach (var smr in GetComponentsInChildren<SkinnedMeshRenderer>(true))
                {
                    if (smr.name.StartsWith("Lulu")) continue;
                    var src = smr.sharedMaterials; var mats = new Material[src.Length];
                    for (int m = 0; m < src.Length; m++)
                    {
                        var o = src[m]; var n = new Material(sh) { name = (o != null ? o.name : "flower") + "_river" };
                        if (o != null)
                        {
                            Texture tex = o.HasProperty("_BaseMap") ? o.GetTexture("_BaseMap") : o.HasProperty("_MainTex") ? o.GetTexture("_MainTex") : null;
                            if (tex != null) n.SetTexture("_BaseMap", tex);
                            Color c = o.HasProperty("_BaseColor") ? o.GetColor("_BaseColor") : o.HasProperty("_Color") ? o.GetColor("_Color") : Color.white;
                            n.SetColor("_BaseColor", c);
                        }
                        n.SetFloat("_Translucency", through); n.SetColor("_TransTint", tint);
                        mats[m] = n; riverMats.Add(n);
                    }
                    smr.sharedMaterials = mats;
                }
        }

        void FindPetals()
        {
            // the petals: the children of the flower bone with the most Flower_ children
            Transform head = null; int best = 0;
            foreach (var b in fRoot.GetComponentsInChildren<Transform>(true))
            {
                int c = 0; foreach (Transform ch in b) if (ch.name.StartsWith("Flower_")) c++;
                if (c > best) { best = c; head = b; }
            }
            if (head == null || best < 3) { Debug.Log("[Lulu] GlideFlower: no petals found"); return; }
            var list = new System.Collections.Generic.List<Transform>();
            foreach (Transform ch in head) if (ch.name.StartsWith("Flower_")) list.Add(ch);
            petalHead = head;
            petals = list.ToArray(); petalRest = new Quaternion[petals.Length]; petalAxis = new Vector3[petals.Length];
            Vector3 Tip(Transform t) => t.childCount > 0 ? t.GetChild(0).position : t.position + t.up * 0.05f;
            Vector3 upW = Vector3.zero; foreach (var t in petals) upW += Tip(t) - head.position;
            upW = upW.sqrMagnitude > 1e-8f ? upW.normalized : head.up;
            for (int k = 0; k < petals.Length; k++)
            {
                Vector3 outW = Vector3.ProjectOnPlane(Tip(petals[k]) - head.position, upW);
                if (outW.sqrMagnitude < 1e-8f) outW = Vector3.ProjectOnPlane(petals[k].position - head.position, upW);
                Vector3 ax = Vector3.Cross(upW, outW);
                petalAxis[k] = ax.sqrMagnitude > 1e-10f ? head.InverseTransformDirection(ax.normalized) : Vector3.zero;
                petalRest[k] = petals[k].localRotation;
            }
            Debug.Log($"[Lulu] GlideFlower: {petals.Length} petals on {head.name} ({petals[0].name} ...)");
        }

        /// <summary>Opens the petals by degrees (0 = as they were when it was let go).</summary>
        public void Bloom(float degrees)
        {
            if (petals == null) return;
            for (int k = 0; k < petals.Length; k++)
                if (petals[k] != null && petalAxis[k] != Vector3.zero) petals[k].localRotation = Quaternion.AngleAxis(degrees, petalAxis[k]) * petalRest[k];
        }

        void LateUpdate()
        {
            if (released || lulu == null || fRoot == null || gRH == null || oRH == null || gHips == null || gHead == null || oHips == null || oHead == null) return;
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
