using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Immediate-mode drawing of a sound's "shape" in Lulu's palms (0.4 step 3).
    /// Shapes are given in palm units (-1..1), on a plane facing the camera just above the hands.
    /// Call Begin() each frame, draw, then End(). Pooled line renderers, additive light.
    /// </summary>
    public class PalmDraw : MonoBehaviour
    {
        public float unit = 0.16f;          // metres per palm unit
        public Vector3 center;               // world centre of the plane
        public Vector3 right = Vector3.right, up = Vector3.up;
        public float alpha = 1f;

        readonly List<LineRenderer> pool = new List<LineRenderer>();
        int used;
        Material mat;
        readonly List<Vector3> tmp = new List<Vector3>(256);

        void Awake()
        {
            mat = new Material(Mats.LineBase) { name = "PalmLine" };
            if (mat.HasProperty("_ZTest")) mat.SetFloat("_ZTest", 8f); // always on top of the hands
            if (mat.HasProperty("_NearFade")) mat.SetFloat("_NearFade", 0.02f);
            if (mat.HasProperty("_Intensity")) mat.SetFloat("_Intensity", 1.2f);
            mat.mainTexture = Texture2D.whiteTexture;
        }

        public void Place(Vector3 c, Camera cam)
        {
            center = c;
            if (cam != null) { right = cam.transform.right; up = cam.transform.up; }
        }

        public Vector3 W(Vector2 p) => center + (right * p.x + up * p.y) * unit;

        public void Begin() { used = 0; }

        public void End()
        {
            for (int i = used; i < pool.Count; i++) if (pool[i].enabled) pool[i].enabled = false;
        }

        public void Clear() { Begin(); End(); }

        LineRenderer Next()
        {
            if (used >= pool.Count)
            {
                var go = new GameObject("palm" + pool.Count);
                go.transform.SetParent(transform, false);
                var lr = go.AddComponent<LineRenderer>();
                lr.sharedMaterial = mat;
                lr.useWorldSpace = true;
                lr.numCapVertices = 3; lr.numCornerVertices = 2;
                lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                lr.receiveShadows = false;
                lr.alignment = LineAlignment.View;
                pool.Add(lr);
            }
            var l = pool[used++];
            l.enabled = true;
            return l;
        }

        public void Polyline(IList<Vector2> pts, float width, Color c, bool loop = false)
        {
            if (pts == null || pts.Count < 2) return;
            var lr = Next();
            tmp.Clear();
            for (int i = 0; i < pts.Count; i++) tmp.Add(W(pts[i]));
            lr.loop = loop;
            lr.positionCount = tmp.Count;
            lr.SetPositions(tmp.ToArray());
            lr.widthMultiplier = width * unit;
            lr.sharedMaterial = soft && softMat != null ? softMat : mat;      // (2026-12-01) SoftRing: a soft cross-section
            c.a *= alpha;
            lr.startColor = lr.endColor = c;
        }

        readonly List<Vector2> ring = new List<Vector2>(96);

        /// <summary>A ring. `fuzz` roughens it (off the standard), `phase` animates the fuzz.</summary>
        public void Ring(Vector2 c, float r, float width, Color col, float fuzz = 0f, float phase = 0f, int seg = 64)
        {
            ring.Clear();
            for (int i = 0; i < seg; i++)
            {
                float a = i / (float)seg * Mathf.PI * 2f;
                float rr = r + (fuzz > 0 ? (Mathf.PerlinNoise(Mathf.Cos(a) * 2f + phase, Mathf.Sin(a) * 2f + phase * 0.7f) - 0.5f) * fuzz : 0f);
                ring.Add(c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr);
            }
            Polyline(ring, width, col, true);
        }

        public void Dot(Vector2 c, float r, Color col) { Ring(c, r * 0.5f, r, col, 0, 0, 12); }

        // ---- (Roma 2026-12-01: the sounds' light less flat) a ring whose cross-section is soft: bright in the middle of
        // its width, fading to nothing at both edges (a glow, not a line). Only MethodRhythm's new drawing uses it.
        bool soft;
        Material softMat;
        static Texture2D softTex;

        /// <summary>A ring of light with soft inner and outer edges (`width` is the whole glow's width).</summary>
        public void SoftRing(Vector2 c, float r, float width, Color col, float fuzz = 0f, float phase = 0f, int seg = 64)
        {
            if (softMat == null && mat != null)      // (no Awake in the EditMode tests: then a plain ring)
            {
                if (softTex == null)
                {
                    const int h = 64;
                    softTex = new Texture2D(4, h, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, name = "palm_soft" };
                    var px = new Color[4 * h];
                    for (int y = 0; y < h; y++)
                    {
                        float v = (y + 0.5f) / h * 2f - 1f;                       // -1 .. 1 across the line
                        float a = Mathf.Exp(-v * v * 5f) * (1f - v * v);          // a gaussian, exactly 0 at the edges
                        for (int x = 0; x < 4; x++) px[y * 4 + x] = new Color(1f, 1f, 1f, a);
                    }
                    softTex.SetPixels(px); softTex.Apply();
                }
                softMat = new Material(mat) { name = "PalmLineSoft", mainTexture = softTex };
            }
            soft = true;
            Ring(c, r, width, col, fuzz, phase, seg);
            soft = false;
        }

        public void Segment(Vector2 a, Vector2 b, float width, Color col)
        {
            ring.Clear(); ring.Add(a); ring.Add(b);
            Polyline(ring, width, col);
        }
    }
}
