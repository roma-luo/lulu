using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Chapter 1's wind-blown ball of dry grass (prop_fluffball; it replaced the tumbleweed, Roma 2026-11-21): a little
    /// hop as it rolls (by how fast its root moves), and a fade (the ball rolls away down the meadow and is gone).
    /// Sits between the moving root (PathMover, SoundSource) and the ball that rolls (PathMover.visual).
    /// </summary>
    public class FluffBall : MonoBehaviour
    {
        [Tooltip("Height of a hop (m)")] public float hop = 0.08f;
        [Tooltip("Hops per metre rolled")] public float hopsPerMetre = 0.9f;
        [Tooltip("A small sway across as it goes (m)")] public float sway = 0.03f;
        [Tooltip("Wisps of straw pulled off behind it (a few, short-lived), per second at full roll")] public ParticleSystem wisps;
        public float wispRate = 4f;

        Vector3 last; bool hasLast;
        float phase, speedSm;
        MaterialPropertyBlock mpb;
        Renderer[] rends;
        static readonly int FadeId = Shader.PropertyToID("_Fade");

        void OnEnable() { hasLast = false; }

        void LateUpdate()
        {
            var root = transform.parent != null ? transform.parent : transform;
            Vector3 p = root.position;
            float v = 0f;
            if (hasLast && Time.deltaTime > 0f) v = new Vector2(p.x - last.x, p.z - last.z).magnitude / Time.deltaTime;
            last = p; hasLast = true;
            speedSm = Mathf.Lerp(speedSm, Mathf.Min(v, 8f), 1f - Mathf.Exp(-Time.deltaTime * 6f));
            phase += speedSm * Time.deltaTime * hopsPerMetre;
            float k = Mathf.Clamp01(speedSm / 2f);
            float h = Mathf.Abs(Mathf.Sin(phase * Mathf.PI)) * hop * k;
            float s = Mathf.Sin(phase * Mathf.PI * 0.5f) * sway * k;
            transform.localPosition = new Vector3(s, h, 0f);
            if (wisps != null)
            {
                var em = wisps.emission;
                em.rateOverTime = wispRate * k;
                if (k > 0.1f && !wisps.isPlaying) wisps.Play();
            }
        }

        /// <summary>1 whole, 0 gone (dithered away).</summary>
        public void SetFade(float f)
        {
            if (rends == null) rends = GetComponentsInChildren<Renderer>(true);
            if (mpb == null) mpb = new MaterialPropertyBlock();
            foreach (var r in rends)
            {
                if (r == null) continue;
                r.GetPropertyBlock(mpb);
                mpb.SetFloat(FadeId, Mathf.Clamp01(f));
                r.SetPropertyBlock(mpb);
            }
        }
    }
}
