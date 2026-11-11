using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The river's living things, drawn instanced along RiverCourse (DECISIONS 2026-11-11, LULU-river.jpg):
    ///   · a roof of great lotus leaves (4–6 m across) over the winding rowing stretch, thinning out as the river
    ///     opens, with standing leaves along the banks so the tower cannot be seen until the roof ends;
    ///   · lotus flowers on tall stems along both banks, which bow together when the wind comes (J05) and ripple
    ///     when fireflies sweep past;
    ///   · blue-violet spheres slowly rising; fish all swimming one way, towards the tower.
    /// Greybox shapes (discs, sticks, balls) until the Blender models replace them in M3; the layout stays.
    /// </summary>
    public class RiverLife : MonoBehaviour
    {
        public float z0 = 480f, z1 = 1670f;
        [Range(0, 1)] public float windBend;
        public float rippleZ = -1000f;   // a wave of colour moving with the boat
        public Material stemMat, headMat, sphereMat, fishMat, leafMat, leafDarkMat;

        Mesh cube, sphere, capsule, disc;

        struct Leaf { public Vector3 pos, stemBase; public float radius, tilt, yaw; public bool dark; }
        readonly List<Leaf> leaves = new List<Leaf>();
        readonly List<Vector3> flowerBase = new List<Vector3>();
        readonly List<float> flowerH = new List<float>();
        Vector3[] spheres; float[] sphereSpeed;
        Vector3[] fish;                                  // x = offset across the stream (−1..1), z = along it
        readonly List<Matrix4x4> a = new List<Matrix4x4>(4096), b = new List<Matrix4x4>(4096), c = new List<Matrix4x4>(4096), d = new List<Matrix4x4>(4096);
        readonly Matrix4x4[] buf = new Matrix4x4[1023];

        public int LeafCount => leaves.Count;

        void Awake()
        {
            cube = Prim(PrimitiveType.Cube); sphere = Prim(PrimitiveType.Sphere); capsule = Prim(PrimitiveType.Capsule); disc = Prim(PrimitiveType.Cylinder);
            stemMat = Mat(stemMat, new Color(0.3f, 0.5f, 0.28f));
            headMat = Mat(headMat, new Color(0.98f, 0.9f, 0.78f));              // cream lotus flowers (STYLE §4)
            sphereMat = Mat(sphereMat, new Color(0.45f, 0.45f, 0.95f)); Mats.SetEmission(sphereMat, new Color(0.15f, 0.12f, 0.4f));
            fishMat = Mat(fishMat, new Color(0.2f, 0.36f, 0.36f));
            leafMat = Mat(leafMat, new Color(0.56f, 0.74f, 0.3f));               // yellow-green, lit from above
            leafDarkMat = Mat(leafDarkMat, new Color(0.24f, 0.46f, 0.3f));       // blue-green, in shade
            Generate();
        }

        static Mesh Prim(PrimitiveType t) { var g = GameObject.CreatePrimitive(t); var m = g.GetComponent<MeshFilter>().sharedMesh; Destroy(g); return m; }

        static Material Mat(Material m, Color col)
        {
            if (m == null) m = new Material(Mats.LitBase);
            Mats.SetColor(m, col);
            m.enableInstancing = true;
            return m;
        }

        void Generate()
        {
            var rnd = new System.Random(11);
            float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);

            // ---- the lotus roof, and the standing leaves that wall the banks ----
            for (float z = z0; z < RiverCourse.OpenEndZ + 80f; z += 2.6f)
            {
                float cover = RiverCourse.Canopy(z);
                if (cover <= 0.01f) break;
                Vector3 t = RiverCourse.Tangent(z), right = new Vector3(t.z, 0f, -t.x);
                float hw = RiverCourse.HalfWidth(z);
                float reach = hw + 13f;
                for (float across = -reach; across <= reach; across += 3.1f)
                {
                    // one in ten is missing even at full cover: the gaps the light falls through
                    if (rnd.NextDouble() > cover * 0.9f) continue;
                    float ac = across + R(-1f, 1f);
                    float over = Mathf.Clamp01(1f - Mathf.Abs(ac) / reach);               // higher over the middle: an arch
                    Vector3 p = RiverCourse.Center(z + R(-1f, 1f)) + right * ac;
                    p.y = RiverCourse.WaterY + R(4.6f, 6.2f) + over * 2.4f;
                    int side = ac < 0f ? -1 : 1;
                    // leaves over the water grow from the bank and lean in; the ones over land stand on their own stem
                    Vector3 foot = Mathf.Abs(ac) < hw + 0.5f
                        ? RiverCourse.Edge(z, side, -R(0.6f, 1.6f))
                        : new Vector3(p.x + R(-0.4f, 0.4f), 0f, p.z + R(-0.4f, 0.4f));
                    foot.y = RiverCourse.BankY - 0.1f;
                    leaves.Add(new Leaf { pos = p, stemBase = foot, radius = R(2f, 3f), tilt = R(-12f, 12f), yaw = R(0f, 360f), dark = rnd.NextDouble() < 0.45 });
                }
                // the bank walls: big leaves standing nearly upright just behind each bank, low enough to close the
                // gap under the roof (without them the foot of the tower shows between the roof and the ground)
                for (int side = -1; side <= 1; side += 2)
                    for (int row = 0; row < 2; row++)
                    {
                        if (rnd.NextDouble() > cover) continue;
                        Vector3 p = RiverCourse.Edge(z + R(-1f, 1f), side, -(1.5f + row * 3.2f + R(0f, 1.2f)));
                        Vector3 foot = new Vector3(p.x, RiverCourse.BankY - 0.1f, p.z);
                        p.y = RiverCourse.BankY + R(1.4f, 2.6f) + row * 1.6f;
                        leaves.Add(new Leaf { pos = p, stemBase = foot, radius = R(1.6f, 2.4f), tilt = R(55f, 80f) * side, yaw = RiverCourse.Yaw(z) + R(-25f, 25f), dark = row == 1 || rnd.NextDouble() < 0.5 });
                    }
            }

            // ---- lotus flowers along both banks, the whole length ----
            for (float z = z0; z < z1; z += 1.6f)
                for (int side = -1; side <= 1; side += 2)
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 p = RiverCourse.Edge(z + R(0f, 1.6f), side, -R(0.4f, 5f));
                        p.y = RiverCourse.BankY;
                        flowerBase.Add(p);
                        flowerH.Add(R(1.6f, 2.8f));
                    }

            spheres = new Vector3[300]; sphereSpeed = new float[300];
            for (int i = 0; i < spheres.Length; i++)
            {
                float z = Mathf.Lerp(z0, z1, (float)rnd.NextDouble());
                spheres[i] = new Vector3(RiverCourse.CenterX(z) + R(-1f, 1f) * (RiverCourse.HalfWidth(z) + 10f), RiverCourse.BankY + R(0f, 30f), z);
                sphereSpeed[i] = R(0.2f, 0.6f);
            }
            fish = new Vector3[260];
            for (int i = 0; i < fish.Length; i++)
                fish[i] = new Vector3(R(-1f, 1f), RiverCourse.WaterY - R(0.3f, 0.9f), Mathf.Lerp(z0, z1, (float)rnd.NextDouble()));
        }

        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            var cam = Camera.main; float cz = cam != null ? cam.transform.position.z : 0f;

            // leaves: a disc and a stem each; the roof sways a little, all one way (STYLE §5)
            a.Clear(); b.Clear(); c.Clear();
            for (int i = 0; i < leaves.Count; i++)
            {
                var l = leaves[i];
                if (Mathf.Abs(l.pos.z - cz) > 220f) continue;
                float sway = Mathf.Sin(t * 0.6f + l.pos.z * 0.11f + l.pos.x * 0.07f) * 2.5f + windBend * 14f;
                Quaternion rot = Quaternion.Euler(sway, l.yaw, l.tilt);
                var m = Matrix4x4.TRS(l.pos, rot, new Vector3(l.radius * 2f, 0.03f, l.radius * 2f));
                (l.dark ? b : a).Add(m);
                Vector3 span = l.pos - l.stemBase;
                c.Add(Matrix4x4.TRS(l.stemBase + span * 0.5f, Quaternion.LookRotation(span.normalized), new Vector3(0.12f, 0.12f, span.magnitude)));
            }
            Draw(disc, leafMat, a);
            Draw(disc, leafDarkMat, b);
            Draw(cube, stemMat, c);

            // flowers: stem and head; they bow together in the wind and ripple as the fireflies pass
            c.Clear(); d.Clear();
            for (int i = 0; i < flowerBase.Count; i++)
            {
                Vector3 p = flowerBase[i];
                if (Mathf.Abs(p.z - cz) > 220f) continue;
                float h = flowerH[i];
                float sway = Mathf.Sin(t * 0.9f + p.z * 0.2f) * 4f;
                float bendDeg = windBend * 55f + Mathf.Sin(t * 6f + i) * windBend * 6f;
                float ripple = Mathf.Exp(-Mathf.Abs(p.z - rippleZ) * 0.08f) * 20f * Mathf.Sin(t * 4f - p.z * 0.4f);
                Quaternion rot = Quaternion.Euler(-(bendDeg + ripple * 0.3f), 0, sway * Mathf.Sign(p.x - RiverCourse.CenterX(p.z)));
                c.Add(Matrix4x4.TRS(p + rot * Vector3.up * h * 0.5f, rot, new Vector3(0.06f, h, 0.06f)));
                d.Add(Matrix4x4.TRS(p + rot * Vector3.up * h, rot, Vector3.one * (0.42f + Mathf.Abs(ripple) * 0.01f)));
            }
            Draw(cube, stemMat, c);
            Draw(sphere, headMat, d);

            a.Clear();
            for (int i = 0; i < spheres.Length; i++)
            {
                spheres[i].y += sphereSpeed[i] * dt;
                if (spheres[i].y > RiverCourse.BankY + 40f) spheres[i].y = RiverCourse.WaterY + 0.3f;
                // under the roof they stay below the leaves: they are part of what the light falls on
                float ceiling = Mathf.Lerp(RiverCourse.BankY + 40f, RiverCourse.WaterY + 4.2f, RiverCourse.Canopy(spheres[i].z));
                if (spheres[i].y > ceiling) spheres[i].y = RiverCourse.WaterY + 0.3f;
                if (Mathf.Abs(spheres[i].z - cz) < 260f) a.Add(Matrix4x4.TRS(spheres[i], Quaternion.identity, Vector3.one * (0.35f + (i % 5) * 0.12f)));
            }
            Draw(sphere, sphereMat, a);

            a.Clear();
            for (int i = 0; i < fish.Length; i++)
            {
                fish[i].z += (1.2f + (i % 7) * 0.2f) * dt;          // all towards the tower
                if (fish[i].z > z1) fish[i].z = z0;
                float z = fish[i].z;
                if (Mathf.Abs(z - cz) > 150f) continue;
                Vector3 tan = RiverCourse.Tangent(z), right = new Vector3(tan.z, 0f, -tan.x);
                Vector3 p = RiverCourse.Center(z) + right * (fish[i].x * (RiverCourse.HalfWidth(z) - 0.8f) + Mathf.Sin(t * 3f + i) * 0.1f);
                p.y = fish[i].y;
                a.Add(Matrix4x4.TRS(p, Quaternion.LookRotation(tan) * Quaternion.Euler(90, 0, 0), new Vector3(0.12f, 0.25f, 0.08f)));
            }
            Draw(capsule, fishMat, a);
        }

        void Draw(Mesh mesh, Material mat, List<Matrix4x4> m)
        {
            if (m.Count == 0) return;
            var rp = new RenderParams(mat) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, worldBounds = new Bounds(new Vector3(0, 10, (z0 + z1) * 0.5f), new Vector3(240, 120, z1 - z0 + 100)) };
            for (int s = 0; s < m.Count; s += 1023)
            {
                int n = Mathf.Min(1023, m.Count - s);
                m.CopyTo(s, buf, 0, n);
                Graphics.RenderMeshInstanced(rp, mesh, 0, buf, n);
            }
        }
    }
}
