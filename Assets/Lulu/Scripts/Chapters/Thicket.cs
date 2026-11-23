using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The way into the river (Roma's brief for scene 3, 2026-11-12: "Lulu 进入这个场景的时候，应当是将高耸的草/植被一点点
    /// 拨开"; target: Docs/art/reference/target_river2_5_tall_leaves.jpg).
    ///
    /// From the library's back door down to the dock he walks through plants that stand well over his head: tall
    /// grass, cattails, and lotus leaves on their stems at every height. They hide the river. Each plant leans away
    /// from him, from the dog and from the line between the camera and him as they come near, and stands up again
    /// slowly behind them, so a way opens a little at a time and the river shows only as the last of them part.
    ///
    /// The layers are by height, in the target's colours: the tallest are the lit yellow-green, the middle ones a
    /// full green, the low ones a deep blue-green.
    /// Drawn instanced from the existing plant assets (Docs/art/ASSETS.md); nothing here can be bumped into.
    /// </summary>
    public class Thicket : MonoBehaviour
    {
        [Tooltip("The stretch it fills, along the way (z) and to either side of it (x).")]
        public float z0 = 461.3f, z1 = 473.2f, halfWidth = 10f;
        [Tooltip("Ground at z0 and at the far end of the slope (the library's back steps go down between them).")]
        public float topY = 8f, bottomY = 6f, slopeEndZ = 470f;
        [Tooltip("Plants per square metre on the path itself; it thins a little to the sides.")]
        public float density = 3.4f;
        [Tooltip("How near he has to come before a plant starts to lean (metres), and how far it leans (degrees).")]
        public float reach = 1.5f, maxLean = 62f;
        [Tooltip("How fast a plant gives way, and how slowly it stands up again (per second).")]
        public float giveRate = 7f, returnRate = 0.9f;

        // (a flower is a head on a stem since 2026-11-14: plant_lotus_flower_v2 / _bud_v2 are heads only. `tall` is its
        // stem's length and `scale` the head's; 0 for everything else)
        struct Plant { public Vector3 root; public float yaw, phase, tall; public Vector3 scale; public int kind; public Vector2 lean; }
        Plant[] plants;

        struct Kind { public Mesh mesh; public Material mat; public Matrix4x4 toRoot; }
        readonly List<Kind> kinds = new List<Kind>();
        List<Matrix4x4>[] lists;
        readonly Matrix4x4[] buf = new Matrix4x4[1023];

        // three tones per plant: 0 low and deep, 1 middle, 2 tall and lit
        static readonly Color[] Tones =
        {
            new Color(0.34f, 0.72f, 0.98f),     // deep blue-green
            new Color(0.82f, 1.05f, 0.72f),     // full green
            new Color(1.22f, 1.22f, 0.62f),     // yellow-green, the sun in it
        };

        int grass0, cattail0, leaf0, leafCount, flower0, flowerCount;
        Mesh stemMesh; Matrix4x4 stemRoot; Material stemMat; bool hasStem;
        readonly List<Matrix4x4> stemList = new List<Matrix4x4>(256);

        void Awake()
        {
            grass0 = kinds.Count; Add("plant_grass"); Add("plant_grass_b");
            cattail0 = kinds.Count; Add("plant_cattail"); Add("plant_cattail_b");
            leaf0 = kinds.Count;
            foreach (var id in new[] { "plant_lotus_leaf", "plant_lotus_leaf_b", "plant_lotus_leaf_c", "plant_lotus_leaf_d", "plant_lotus_leaf_e" }) Add(id);
            leafCount = kinds.Count - leaf0;
            flower0 = kinds.Count; Add("plant_lotus_flower", true); Add("plant_lotus_bud", true);
            flowerCount = kinds.Count - flower0;
            // the flowers' stems: the river's stem (Lulu/Flat bends it), in its dark green
            hasStem = AssetLibrary.Mesh("plant_lotus_stem", out stemMesh, out _, out stemRoot);
            stemMat = Resources.Load<Material>("Materials/River/stem_dark");
            if (stemMat == null) hasStem = false;
            if (!hasStem) flowerCount = 0;
            if (kinds.Count == 0) { enabled = false; return; }
            lists = new List<Matrix4x4>[kinds.Count];
            for (int i = 0; i < lists.Length; i++) lists[i] = new List<Matrix4x4>(256);
            Generate();
        }

        // The flowers among them (Roma's colour reference, 2026-11-12: red and pink flowers seen from below with the
        // light coming through the petals, dark buds in front): the low ones a deep crimson, the middle ones rose,
        // the tall ones a pale pink full of light.
        static readonly Color[] FlowerTones =
        {
            // (the model's own colour is peach: the blue is needed or they come out orange and scarlet, run riv4)
            new Color(0.60f, 0.12f, 0.36f),
            new Color(1.00f, 0.40f, 0.80f),
            new Color(1.05f, 0.70f, 1.02f),
        };

        // every asset comes in three tones: kinds are stored tone by tone, three in a row
        void Add(string id, bool flower = false)
        {
            if (!AssetLibrary.Mesh(id, out var mesh, out var mat, out var toRoot)) return;
            Color baseCol = mat.HasProperty("_BaseColor") ? mat.GetColor("_BaseColor") : Color.white;
            // the heads in the river's flat paint (Resources/Materials/River, RiverLook): the same cream to coral as on the
            // river, one material for all three heights
            var river = flower ? Resources.Load<Material>("Materials/River/" + (id == "plant_lotus_bud" ? "bud" : "flower")) : null;
            for (int t = 0; t < 3; t++)
            {
                if (river != null) { kinds.Add(new Kind { mesh = mesh, mat = river, toRoot = toRoot }); continue; }
                // (2026-11-14) the grass, cattails and old leaves in the river's flat paint too: the low, middle and tall
                // tones are the river's LOW, MID and TALL leaf tones (RiverLook, thicket_*); the shapes are unchanged
                var flat = Resources.Load<Material>("Materials/River/" + (id.StartsWith("plant_cattail") ? "thicket_cattail" : "thicket_" + t));
                if (flat != null) { kinds.Add(new Kind { mesh = mesh, mat = flat, toRoot = toRoot }); continue; }
                var m = new Material(mat) { enableInstancing = true };
                Color tone = flower ? FlowerTones[t] : Tones[t];
                if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", new Color(baseCol.r * tone.r, baseCol.g * tone.g, baseCol.b * tone.b, baseCol.a));
                if (flower)
                {
                    if (m.HasProperty("_Translucency")) m.SetFloat("_Translucency", t == 0 ? 0.3f : 1.4f);
                    if (m.HasProperty("_TransTint")) m.SetColor("_TransTint", new Color(1f, 0.55f, 0.78f));
                    if (m.HasProperty("_ShadeTint")) m.SetColor("_ShadeTint", t == 0 ? new Color(1.0f, 0.9f, 1.0f) : new Color(1.6f, 1.4f, 1.6f));
                    kinds.Add(new Kind { mesh = mesh, mat = m, toRoot = toRoot });
                    continue;
                }
                // the tall ones glow with the sun behind them; the low ones stay deep
                if (m.HasProperty("_Translucency")) m.SetFloat("_Translucency", t == 2 ? 1.2f : t == 1 ? 0.4f : 0f);
                if (m.HasProperty("_Patch")) m.SetFloat("_Patch", 0.3f);
                kinds.Add(new Kind { mesh = mesh, mat = m, toRoot = toRoot });
            }
        }

        float Ground(float x, float z)
        {
            if (z >= 468.5f && z <= 473.5f && Mathf.Abs(x) < 2f) return bottomY;                              // the dock
            if (z >= 468f) return Mathf.Min(RiverCourse.GroundHeight(x, z), bottomY);                        // the bank, the shallows
            if (Mathf.Abs(x) < 1.5f && z >= 461.45f)
                return Mathf.Max(topY - Mathf.Floor((z - 461.45f) / 0.7f) * 0.3f, bottomY);                    // the steps
            return Mathf.Lerp(topY, bottomY, Mathf.InverseLerp(z0 - 0.3f, slopeEndZ, z));
        }

        void Generate()
        {
            var rnd = new System.Random(77);
            float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            var list = new List<Plant>();
            bool hasGrass = cattail0 > grass0, hasCattail = leaf0 > cattail0, hasLeaf = leafCount > 0;
            float area = (z1 - z0) * halfWidth * 2f;
            int n = Mathf.RoundToInt(area * density);
            for (int i = 0; i < n; i++)
            {
                float x = R(-halfWidth, halfWidth), z = R(z0, z1);
                // thick where he walks, a little thinner far to the sides; it thins out over the last metres of the
                // dock so the river comes into view by degrees, not all at once
                float keep = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(3f, halfWidth, Mathf.Abs(x)));
                keep *= 1f - 0.8f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(469.5f, z1, z));
                if (rnd.NextDouble() > keep) continue;
                float y = Ground(x, z);
                if (y < RiverCourse.WaterY - 0.9f) continue;                  // not out in the deep
                double pick = rnd.NextDouble();
                var p = new Plant { root = new Vector3(x, y - 0.06f, z), yaw = R(0f, 360f), phase = R(0f, 6.28f) };
                int tone;
                if (flowerCount > 0 && pick > 0.80)
                {
                    // flowers on stems two to four times his height: he looks up at them from underneath
                    float tall = R(1.4f, 4.6f);
                    tone = tall > 3.3f ? 2 : tall > 2.2f ? 1 : 0;
                    int which = rnd.Next(flowerCount / 3);
                    // a head about as wide as he is tall on top of the stem (the head assets are 1 m across, the bud 0.85)
                    p.tall = tall;
                    p.scale = Vector3.one * R(0.45f, 0.8f);
                    p.kind = flower0 + which * 3 + tone;
                }
                else if (hasLeaf && pick < 0.24)
                {
                    // a lotus leaf on its stem: the model is 4.9 m tall with a leaf 2.5 m in radius
                    float tall = R(1.5f, 4.2f), wide = R(0.5f, 1.15f);
                    tone = tall > 3.2f ? 2 : tall > 2.3f ? 1 : 0;
                    p.scale = new Vector3(wide / 2.5f, tall / 4.9f, wide / 2.5f);
                    p.kind = leaf0 + rnd.Next(leafCount / 3) * 3 + tone;
                }
                else if (hasCattail && pick < 0.42)
                {
                    float tall = R(2.3f, 3.6f);
                    tone = tall > 3.1f ? 2 : 1;
                    var k = kinds[cattail0]; float h = Mathf.Max(k.mesh.bounds.size.y, 0.1f);
                    p.scale = Vector3.one * (tall / h);
                    p.kind = cattail0 + rnd.Next(2) * 3 + tone;
                }
                else if (hasGrass)
                {
                    // grass taller than he is: the tuft is drawn up to two or three times his height
                    float tall = R(1.6f, 3.9f), wide = R(0.9f, 1.7f);
                    tone = tall > 3.1f ? 2 : tall > 2.2f ? 1 : 0;
                    var k = kinds[grass0]; var b = k.mesh.bounds.size;
                    float mh = Mathf.Max(b.y, 0.1f), mw = Mathf.Max(Mathf.Max(b.x, b.z), 0.1f);
                    p.scale = new Vector3(wide / mw, tall / mh, wide / mw);
                    p.kind = grass0 + rnd.Next(2) * 3 + tone;
                }
                else continue;
                list.Add(p);
            }
            plants = list.ToArray();
        }

        // how hard something at `from` pushes a plant at `root`, as a lean in the ground plane
        static Vector2 Push(Vector3 root, Vector3 from, float reach)
        {
            Vector2 d = new Vector2(root.x - from.x, root.z - from.z);
            float dist = d.magnitude;
            if (dist >= reach) return Vector2.zero;
            float k = 1f - dist / reach; k = k * k * (3f - 2f * k);
            // right on top of it there is no "away": it goes over to one side
            return (dist > 0.05f ? d / dist : new Vector2(1f, 0f)) * k;
        }

        void Update()
        {
            if (plants == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = cam.transform.position;
            if (c.z < z0 - 60f || c.z > z1 + 80f) return;
            float t = Time.time, dt = Time.deltaTime;
            bool hasLulu = Game.I != null && Game.I.lulu != null;
            Vector3 lulu = hasLulu ? Game.I.lulu.transform.position : c;
            var dog = Persist.Dog;
            bool hasDog = dog != null;
            Vector3 dogPos = hasDog ? dog.transform.position : Vector3.zero;
            // the line from the camera to him: what stands on it parts, or he could not be seen
            Vector2 a = new Vector2(c.x, c.z), b = new Vector2(lulu.x, lulu.z), ab = b - a;
            float abLen2 = Mathf.Max(ab.sqrMagnitude, 1e-4f);

            foreach (var l in lists) l.Clear();
            stemList.Clear();
            for (int i = 0; i < plants.Length; i++)
            {
                var p = plants[i];
                Vector2 want = Vector2.zero;
                if (hasLulu) want += Push(p.root, lulu, reach);
                if (hasDog) want += Push(p.root, dogPos, reach * 0.7f) * 0.7f;
                want += Push(p.root, c, reach * 0.9f);
                {
                    Vector2 q = new Vector2(p.root.x, p.root.z);
                    float u = Mathf.Clamp01(Vector2.Dot(q - a, ab) / abLen2);
                    Vector2 on = a + ab * u;
                    want += Push(p.root, new Vector3(on.x, 0f, on.y), reach * 0.75f) * 0.8f;
                }
                if (want.sqrMagnitude > 1f) want.Normalize();
                float rate = want.sqrMagnitude > p.lean.sqrMagnitude ? giveRate : returnRate;
                p.lean = Vector2.Lerp(p.lean, want, 1f - Mathf.Exp(-rate * dt));
                plants[i] = p;

                // always moving a little, all one way (STYLE §5), and a shiver while it is held aside
                float sway = Mathf.Sin(t * 0.7f + p.phase + p.root.z * 0.3f) * 2.2f;
                float held = p.lean.magnitude;
                float shiver = Mathf.Sin(t * 9f + p.phase * 3f) * 2.5f * held;
                Vector3 dir = held > 0.001f ? new Vector3(p.lean.x, 0f, p.lean.y) / held : Vector3.forward;
                Vector3 axis = Vector3.Cross(Vector3.up, dir);
                Quaternion rot = Quaternion.AngleAxis(held * maxLean + shiver, axis) * Quaternion.Euler(sway, p.yaw, sway * 0.6f);
                if (p.tall > 0f)
                {
                    // a flower: the stem from the root, the head on top of it (both lean together)
                    stemList.Add(Matrix4x4.TRS(p.root, rot, new Vector3(0.04f, p.tall, 0.04f)) * stemRoot);
                    lists[p.kind].Add(Matrix4x4.TRS(p.root + rot * Vector3.up * p.tall, rot, p.scale) * kinds[p.kind].toRoot);
                }
                else lists[p.kind].Add(Matrix4x4.TRS(p.root, rot, p.scale) * kinds[p.kind].toRoot);
            }
            var bounds = new Bounds(new Vector3(0f, (topY + bottomY) * 0.5f + 2f, (z0 + z1) * 0.5f), new Vector3(halfWidth * 2f + 12f, 16f, z1 - z0 + 12f));
            if (hasStem && stemList.Count > 0)
            {
                var sp = new RenderParams(stemMat) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true, worldBounds = bounds };
                for (int s = 0; s < stemList.Count; s += 1023)
                {
                    int cnt = Mathf.Min(1023, stemList.Count - s);
                    stemList.CopyTo(s, buf, 0, cnt);
                    Graphics.RenderMeshInstanced(sp, stemMesh, 0, buf, cnt);
                }
            }
            for (int k = 0; k < kinds.Count; k++)
            {
                var m = lists[k];
                if (m.Count == 0) continue;
                var rp = new RenderParams(kinds[k].mat) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On, receiveShadows = true, worldBounds = bounds };
                for (int s = 0; s < m.Count; s += 1023)
                {
                    int cnt = Mathf.Min(1023, m.Count - s);
                    m.CopyTo(s, buf, 0, cnt);
                    Graphics.RenderMeshInstanced(rp, kinds[k].mesh, 0, buf, cnt);
                }
            }
        }
    }
}
