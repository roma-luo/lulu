using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The silencing field (L03): transparent rings pressing down from the top of the tower, about one every
    /// 8 s, closer together the higher Lulu climbs. Each one that passes him makes the screen distort a little.
    /// In the rise they crack: each broken ring is a transparent circle splitting open.
    /// </summary>
    public class SilenceRipples : MonoBehaviour
    {
        public Vector3 axis;          // tower axis point (x,z), y ignored
        public float topY = 320f;
        public float radius = 22f;
        public float speed = 18f;     // metres per second downwards
        public float interval = 8f;
        public bool running;
        public bool breaking;         // the star river is breaking them
        public System.Func<float> luluY;

        class Ring { public LineRenderer lr; public float y; public bool passed; public float crack; }
        readonly List<Ring> rings = new List<Ring>();
        float timer;
        Material mat;

        void Awake()
        {
            mat = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture };
        }

        void Spawn()
        {
            var go = new GameObject("ripple");
            go.transform.SetParent(transform, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat; lr.useWorldSpace = true; lr.loop = true; lr.positionCount = 64;
            lr.widthMultiplier = 0.25f;
            rings.Add(new Ring { lr = lr, y = topY });
        }

        void Update()
        {
            float dt = Time.deltaTime;
            if (running && !breaking)
            {
                timer -= dt;
                if (timer <= 0f) { Spawn(); timer = interval; }
            }
            float ly = luluY != null ? luluY() : 0f;
            for (int i = rings.Count - 1; i >= 0; i--)
            {
                var r = rings[i];
                if (breaking) r.crack += dt * 1.5f;
                else r.y -= speed * dt;
                if (!r.passed && r.y < ly + 1f && !breaking) { r.passed = true; if (PostFX.I != null) PostFX.I.Pulse(0.35f); }
                float alpha = breaking ? Mathf.Clamp01(1f - r.crack) : Mathf.Clamp01((topY - r.y) / 20f) * 0.35f;
                for (int k = 0; k < 64; k++)
                {
                    float a = k / 64f * Mathf.PI * 2f;
                    float rr = radius + (breaking ? r.crack * 12f * (k % 2 == 0 ? 1f : 0.4f) : 0f);
                    r.lr.SetPosition(k, new Vector3(axis.x + Mathf.Cos(a) * rr, r.y, axis.z + Mathf.Sin(a) * rr));
                }
                Color c = new Color(0.8f, 0.9f, 1f) * alpha;
                r.lr.startColor = r.lr.endColor = c;
                if (r.y < -20f || (breaking && r.crack >= 1f)) { Destroy(r.lr.gameObject); rings.RemoveAt(i); }
            }
        }

        public void BreakAll() { breaking = true; }
    }
}
