using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The river's living things, drawn instanced: tall flowers on both banks (2–3 m) that bow together when
    /// the wind comes (J05) and ripple when fireflies sweep past; blue-violet spheres slowly rising; fish all
    /// swimming one way, towards the tower.
    /// </summary>
    public class RiverLife : MonoBehaviour
    {
        public float z0 = 480f, z1 = 1670f;
        public float halfWidth = 12.5f;
        public float bankY = 6f, waterY = 5f;
        [Range(0, 1)] public float windBend;
        public float rippleZ = -1000f;   // a wave of colour moving with the boat
        public Material stemMat, headMat, sphereMat, fishMat;

        Mesh cube, sphere, capsule;
        readonly List<Matrix4x4> stems = new List<Matrix4x4>(), heads = new List<Matrix4x4>();
        readonly List<Vector3> flowerBase = new List<Vector3>();
        readonly List<float> flowerH = new List<float>();
        Vector3[] spheres; float[] sphereSpeed;
        Vector3[] fish;
        Matrix4x4[] buf = new Matrix4x4[1023];

        void Awake()
        {
            var t = GameObject.CreatePrimitive(PrimitiveType.Cube); cube = t.GetComponent<MeshFilter>().sharedMesh; Destroy(t);
            t = GameObject.CreatePrimitive(PrimitiveType.Sphere); sphere = t.GetComponent<MeshFilter>().sharedMesh; Destroy(t);
            t = GameObject.CreatePrimitive(PrimitiveType.Capsule); capsule = t.GetComponent<MeshFilter>().sharedMesh; Destroy(t);
            if (stemMat == null) stemMat = new Material(Mats.LitBase);
            if (headMat == null) headMat = new Material(Mats.LitBase);
            if (sphereMat == null) sphereMat = new Material(Mats.LitBase);
            if (fishMat == null) fishMat = new Material(Mats.LitBase);
            Mats.SetColor(stemMat, new Color(0.3f, 0.55f, 0.3f));
            Mats.SetColor(headMat, new Color(0.95f, 0.75f, 0.85f));
            Mats.SetColor(sphereMat, new Color(0.45f, 0.45f, 0.95f));
            Mats.SetEmission(sphereMat, new Color(0.15f, 0.12f, 0.4f));
            Mats.SetColor(fishMat, new Color(0.25f, 0.3f, 0.35f));
            foreach (var m in new[] { stemMat, headMat, sphereMat, fishMat }) m.enableInstancing = true;

            var rnd = new System.Random(11);
            for (float z = z0; z < z1; z += 1.6f)
                for (int side = -1; side <= 1; side += 2)
                    for (int k = 0; k < 2; k++)
                    {
                        float x = side * (halfWidth + 0.5f + (float)rnd.NextDouble() * 5f);
                        flowerBase.Add(new Vector3(x, bankY, z + (float)rnd.NextDouble() * 1.6f));
                        flowerH.Add(2f + (float)rnd.NextDouble());
                    }
            spheres = new Vector3[300]; sphereSpeed = new float[300];
            for (int i = 0; i < spheres.Length; i++)
            {
                spheres[i] = new Vector3(((float)rnd.NextDouble() * 2f - 1f) * 30f, bankY + (float)rnd.NextDouble() * 30f, Mathf.Lerp(z0, z1, (float)rnd.NextDouble()));
                sphereSpeed[i] = 0.2f + (float)rnd.NextDouble() * 0.4f;
            }
            fish = new Vector3[260];
            for (int i = 0; i < fish.Length; i++)
                fish[i] = new Vector3(((float)rnd.NextDouble() * 2f - 1f) * (halfWidth - 1f), waterY - 0.4f - (float)rnd.NextDouble() * 0.8f, Mathf.Lerp(z0, z1, (float)rnd.NextDouble()));
        }

        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            var cam = Camera.main; float cz = cam != null ? cam.transform.position.z : 0f;
            stems.Clear(); heads.Clear();
            for (int i = 0; i < flowerBase.Count; i++)
            {
                Vector3 b = flowerBase[i];
                if (Mathf.Abs(b.z - cz) > 260f) continue; // only what can be seen
                float h = flowerH[i];
                float sway = Mathf.Sin(t * 0.9f + b.z * 0.2f) * 4f;
                float bendDeg = windBend * 55f + Mathf.Sin(t * 6f + i) * windBend * 6f;
                float ripple = Mathf.Exp(-Mathf.Abs(b.z - rippleZ) * 0.08f) * 20f * Mathf.Sin(t * 4f - b.z * 0.4f);
                Quaternion rot = Quaternion.Euler(-(bendDeg + ripple * 0.3f), 0, sway * Mathf.Sign(b.x));
                stems.Add(Matrix4x4.TRS(b + rot * Vector3.up * h * 0.5f, rot, new Vector3(0.06f, h, 0.06f)));
                heads.Add(Matrix4x4.TRS(b + rot * Vector3.up * h, rot, Vector3.one * (0.35f + Mathf.Abs(ripple) * 0.01f)));
            }
            Draw(cube, stemMat, stems);
            Draw(sphere, headMat, heads);

            var list = new List<Matrix4x4>(spheres.Length);
            for (int i = 0; i < spheres.Length; i++)
            {
                spheres[i].y += sphereSpeed[i] * dt;
                if (spheres[i].y > bankY + 40f) spheres[i].y = bankY;
                if (Mathf.Abs(spheres[i].z - cz) < 300f) list.Add(Matrix4x4.TRS(spheres[i], Quaternion.identity, Vector3.one * (0.5f + (i % 5) * 0.15f)));
            }
            Draw(sphere, sphereMat, list);

            list.Clear();
            for (int i = 0; i < fish.Length; i++)
            {
                fish[i].z += (1.2f + (i % 7) * 0.2f) * dt;          // all towards the tower
                if (fish[i].z > z1) fish[i].z = z0;
                if (Mathf.Abs(fish[i].z - cz) < 150f)
                    list.Add(Matrix4x4.TRS(fish[i] + Vector3.right * Mathf.Sin(t * 3f + i) * 0.1f, Quaternion.Euler(90, 0, 0), new Vector3(0.12f, 0.25f, 0.08f)));
            }
            Draw(capsule, fishMat, list);
        }

        void Draw(Mesh mesh, Material mat, List<Matrix4x4> m)
        {
            var rp = new RenderParams(mat) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, worldBounds = new Bounds(new Vector3(0, 10, (z0 + z1) * 0.5f), new Vector3(200, 100, z1 - z0 + 100)) };
            for (int s = 0; s < m.Count; s += 1023)
            {
                int n = Mathf.Min(1023, m.Count - s);
                m.CopyTo(s, buf, 0, n);
                Graphics.RenderMeshInstanced(rp, mesh, 0, buf, n);
            }
        }
    }
}
