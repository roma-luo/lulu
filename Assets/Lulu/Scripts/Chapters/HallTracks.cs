using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The music box made visible (chapter 4): straight white geometric light tracks radiating from the centre
    /// of the hall, interlocking, pressing towards the camera. One of them bends a little when Lulu's light dust
    /// falls into it (K05), and in chapter 5 that bent track lets go and the white columns rise out of it.
    /// </summary>
    public class HallTracks : MonoBehaviour
    {
        public Vector3 center;
        public int count = 48;
        public float length = 46f;
        [Range(0, 1)] public float intensity;
        public float pulseSpeed = 6f;
        [Range(0, 1)] public float fill;      // how far the absorption has gone: more tracks, thicker, reaching further
        public int bent = -1;
        public float bend;
        readonly List<float> baseWidth = new List<float>();

        readonly List<LineRenderer> lines = new List<LineRenderer>();
        readonly List<Vector3> dirs = new List<Vector3>();
        readonly List<float> heights = new List<float>();
        Material mat;

        void Awake()
        {
            mat = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture };
            if (mat.HasProperty("_NearFade")) mat.SetFloat("_NearFade", 0.3f);
            var rnd = new System.Random(3);
            for (int i = 0; i < count; i++)
            {
                var go = new GameObject("track" + i);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = mat; lr.useWorldSpace = true; lr.positionCount = 8;
                lr.widthMultiplier = 0.06f + (float)rnd.NextDouble() * 0.06f;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                float a = (i / (float)count) * Mathf.PI * 2f + (float)rnd.NextDouble() * 0.05f;
                dirs.Add(new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)));
                heights.Add(1f + (float)rnd.NextDouble() * 14f);
                baseWidth.Add(lr.widthMultiplier);
                lines.Add(lr);
            }
        }

        public int NearestTrack(Vector3 p)
        {
            Vector3 d = p - center; d.y = 0; d.Normalize();
            int best = 0; float bd = -2f;
            for (int i = 0; i < dirs.Count; i++) { float dot = Vector3.Dot(dirs[i], d); if (dot > bd) { bd = dot; best = i; } }
            return best;
        }

        /// <summary>A point on track i at distance s from the centre (for dust falling in).</summary>
        public Vector3 PointOn(int i, float s) => center + dirs[i] * s + Vector3.up * heights[i] * Mathf.Clamp01(s / length);

        void Update()
        {
            bend = Mathf.MoveTowards(bend, 0f, Time.deltaTime * 0.05f);
            for (int i = 0; i < lines.Count; i++)
            {
                var lr = lines[i];
                // more and more of them as the queue is taken: a third at first, all of them by the end (4-05)
                int rank = (i * 29) % count;                                   // so they fill in all round, not in a sweep
                lr.enabled = intensity > 0.01f && rank < Mathf.Lerp(count * 0.3f, count, fill);
                if (!lr.enabled) continue;
                lr.widthMultiplier = baseWidth[i] * (1f + fill * 1.6f);
                // and they press outwards over his head, past the rim, towards the eye
                float reach = length * (1f + fill * 0.45f);
                for (int k = 0; k < 8; k++)
                {
                    float s = k / 7f * reach;
                    Vector3 p = PointOn(i, s);
                    if (i == bent) p += Vector3.Cross(dirs[i], Vector3.up) * Mathf.Sin(k / 7f * Mathf.PI) * bend * 1.5f;
                    lr.SetPosition(k, p);
                }
                // perfect, even pulses along every track: 0 and 1
                float pulse = (Mathf.Repeat(Time.time * pulseSpeed / length + (i % 2) * 0.5f, 1f) < 0.5f) ? 1f : 0.55f;
                Color c = new Color(0.9f, 0.95f, 1f) * intensity * pulse;
                lr.startColor = c * 0.4f; lr.endColor = c;
            }
        }
    }
}
