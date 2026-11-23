using System.Globalization;
using UnityEngine;

namespace Lulu
{
    /// <summary>Where Lulu's object is, frame by frame, while a glide clip plays (Resources/Glide/*.csv, 60 fps, m, +Z ahead).
    /// (Eva's code, HANDOFF §6; a missing file gives null.)</summary>
    public class GlidePath
    {
        readonly Vector3[] p;
        GlidePath(Vector3[] p) { this.p = p; }
        public float Duration => (p.Length - 1) / 60f;
        public Vector3 End => p[p.Length - 1];

        public static GlidePath Load(string name)
        {
            var ta = Resources.Load<TextAsset>("Glide/" + name);
            if (ta == null) { Debug.LogWarning("[Lulu] GlidePath: no Resources/Glide/" + name); return null; }
            var lines = ta.text.Split('\n');
            var pts = new System.Collections.Generic.List<Vector3>();
            for (int i = 1; i < lines.Length; i++)
            {
                var f = lines[i].Trim().Split(',');
                if (f.Length < 4) continue;
                pts.Add(new Vector3(float.Parse(f[1], CultureInfo.InvariantCulture), float.Parse(f[2], CultureInfo.InvariantCulture), float.Parse(f[3], CultureInfo.InvariantCulture)));
            }
            return new GlidePath(pts.ToArray());
        }

        public Vector3 At(float t)
        {
            float x = Mathf.Max(t, 0f) * 60f;
            int i = Mathf.Min((int)x, p.Length - 1), j = Mathf.Min(i + 1, p.Length - 1);
            return Vector3.Lerp(p[i], p[j], x - i);
        }
    }
}
