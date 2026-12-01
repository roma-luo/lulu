using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The river's living things, drawn instanced along RiverCourse.
    ///
    /// Since 2026-11-14 the leaves, stems and flowers are the Blender river's (Roma: "非常不错", "搬"; the scene is
    /// Tools/blender/river/scene_layers.py, the plan Docs/RIVER_PORT_PLAN.md). The layout below is "the scene" part of
    /// that script, step for step: every 0.45–0.8 m along the stream, on each side, measured out from the shore line:
    ///   pads on the water → NEAR (the darks framing the picture) → LOW → MID → TALL (the light through them) → FAR
    ///   (the deep green wall), flowers in twos and threes by the water, seed heads, dark buds in front; and every five
    ///   metres or so a great leaf leaning out over the stream from one bank (the roof).
    /// Standing leaves turn their faces to the stream and to the way the boat comes from. Each leaf is one of the
    /// exported discs (plant_lotus_disc*, navel at the origin) on its own stem (plant_lotus_stem, bent into an S by
    /// Lulu/Flat), in its layer's flat-paint material (Resources/Materials/River, made by RiverLook.Setup). All of it
    /// thins out with RiverCourse.Canopy along the open river.
    /// Also here, from before: the rising blue-violet spheres (off since 2026-11-14: Roma "去掉"), the fish (now in the goldfish colours,
    /// drawn over the painted water), the grass on the banks; the flowers bow together when the wind comes (J05) and
    /// ripple when fireflies sweep past.
    /// </summary>
    public class RiverLife : MonoBehaviour
    {
        public float z0 = 480f, z1 = 1670f;
        [Range(0, 1)] public float windBend;
        public float rippleZ = -1000f;   // a wave of colour moving with the boat
        public Material stemMat, headMat, sphereMat, fishMat, leafMat, leafDarkMat;

        [Header("The Blender river (Docs/RIVER_PORT_PLAN.md)")]
        [Tooltip("Multiplies how often every layer of leaves is placed (1 = the Blender scene's).")]
        public float density = 1f;
        [Tooltip("Extra great leaves high over the stream (8.5–11 m), so the tower stays hidden under the roof (DECISIONS: the rowing stretch is the one place it cannot be seen). 0 = none: the Blender scene's sky.")]
        [Range(0, 1)] public float lid = 0.35f;
        [Tooltip("MID and TALL leaves (and the roof leaves made with the MID material) cast shadows (on Lulu, the dog and the boat: the river itself is unlit paint).")]
        public bool leafShadows = true;
        [Tooltip("How far each leaf sways, degrees (the Blender picture is still; STYLE §5 wants it breathing).")]
        public float swayDegrees = 1.5f;
        [Tooltip("Leaves and flowers are drawn this far behind the camera and ahead of it, metres along the river.")]
        public float drawBehind = 80f, drawAhead = 220f;
        [Tooltip("Moss mounds on the banks: the smooth round mounds Roma turned down (\"岸边都是圆形的\"). Off.")]
        public bool mossMounds = false;
        [Tooltip("Stones on the bed and boulders at the water: the Blender river has none (and the blue-violet ones were turned down).")]
        public bool stones = false;
        [Tooltip("Shafts of light: off in the Blender river.")]
        public bool shafts = false;
        [Tooltip("Weed under the water: hidden by the painted water anyway, so not drawn.")]
        public bool underwater = false;
        [Tooltip("The rising blue-violet spheres. Off: Roma, 2026-11-14, \"去掉\" (the narrative no longer has them).")]
        public bool risingSpheres = false;
        [Tooltip("No pad reaches nearer than this many metres to the middle of the stream (the boat goes over it).")]
        public float padLane = 0.6f;
        [Tooltip("The water's painted reflection (RiverReflection: a second camera mirrored in the water, rendering to a texture; Roma 2026-11-14, \"可以\").")]
        public bool reflection = true;
        RiverReflection refl;
        [Tooltip("Build the real light's rig (RiverLight, Docs/RIVER_PORT_PLAN.md §11). Whether it is on is RiverLight's realLight (-river-tune, -river-light flat|real).")]
        public bool realLightRig = true;
        RiverLight riverLight;

        Mesh sphere, capsule;
        readonly Matrix4x4[] buf = new Matrix4x4[1023];
        readonly List<Matrix4x4> a = new List<Matrix4x4>(4096), d = new List<Matrix4x4>(4096);

        // ---------------------------------------------------------------- the Blender layers
        // (chance per step and side, how many, metres out from the shore line, height above the water, radius,
        //  how far its face tips over in radians (x R(0.5, 1.2)), share of old hanging leaves, stem width, material)
        struct LayerDef { public float chance; public int count; public float offA, offB, hA, hB, rA, rB, tilt, old, stemW; public int mat; public float floor; }
        // material slots
        const int MNear = 0, MLow = 1, MMid = 2, MTall = 3, MFar = 4, MPad = 5, MOld = 6, MatCount = 7;
        static readonly string[] MatNames = { "leaf_near", "leaf_low", "leaf_mid", "leaf_tall", "leaf_far", "leaf_pad", "leaf_old" };
        static readonly LayerDef[] Layers =
        {
            // NEAR: the darks in front, at the water's edge
            new LayerDef { chance = 0.24f, count = 1, offA = -0.8f, offB = 1.0f, hA = 1.3f, hB = 2.9f, rA = 1.0f, rB = 2.0f, tilt = 0.5f, old = 0f, stemW = 0.05f, mat = MNear, floor = 0.35f },
            // LOW: a metre or so up, the deep teal skirt
            new LayerDef { chance = 0.65f, count = 1, offA = -0.6f, offB = 3.0f, hA = 0.5f, hB = 1.7f, rA = 0.7f, rB = 1.5f, tilt = 0.45f, old = 0.05f, stemW = 0.05f, mat = MLow, floor = 0.35f },
            // MID: the middle
            new LayerDef { chance = 0.70f, count = 1, offA = 1.0f, offB = 6.0f, hA = 2.0f, hB = 4.4f, rA = 1.4f, rB = 2.6f, tilt = 0.75f, old = 0.06f, stemW = 0.05f, mat = MMid, floor = 0.25f },
            // TALL: the light through them
            new LayerDef { chance = 0.60f, count = 1, offA = 3.5f, offB = 10.0f, hA = 4.6f, hB = 8.2f, rA = 2.2f, rB = 3.8f, tilt = 0.95f, old = 0f, stemW = 0.05f, mat = MTall, floor = 0.1f },
            // FAR: nearly upright, face on, big overlapping discs that shut out the sky
            new LayerDef { chance = 1.0f, count = 2, offA = 9.0f, offB = 22.0f, hA = 3.0f, hB = 15.0f, rA = 3.0f, rB = 5.5f, tilt = 1.25f, old = 0f, stemW = 0.09f, mat = MFar, floor = 0.08f },
        };

        struct Leaf { public Vector3 pos; public Quaternion rot; public float radius, phase; public int mesh, mat; public int stem; }
        struct Stem { public Vector3 foot, top; public float width; public int mat; }
        readonly List<Leaf> leaves = new List<Leaf>();
        readonly List<Stem> stems = new List<Stem>();
        int poolStemFrom = -1;                             // (§11.27) the first of PoolStems' stems (diagnosis)
        // flowers, buds, seed heads: a head on a stem (stem index), its up, its turn, its scale
        struct Head { public int kind, stem; public Vector3 up; public float turn, scale; }
        readonly List<Head> heads = new List<Head>();
        const int KFlower = 0, KBud = 1, KSeed = 2;

        Mesh[] discMesh = new Mesh[4]; Matrix4x4[] discRoot = new Matrix4x4[4]; int discCount;
        Mesh padMesh, oldMesh, stemMesh; Matrix4x4 padRoot, oldRoot, stemRoot;
        readonly Mesh[] headMesh = new Mesh[3]; readonly Matrix4x4[] headRoot = new Matrix4x4[3]; readonly float[] headHeight = new float[3];
        Material[] leafMats = new Material[MatCount];
        Material[] stemMats = new Material[3];            // stem (four tones), stem_dark (flowers), stem_old
        readonly Material[] headMats = new Material[3];   // flower, bud, seed
        List<Matrix4x4>[] leafLists;                       // [mesh slot * MatCount + mat]; mesh slots: discs 0..3, pad 4, old 5
        readonly List<Matrix4x4>[] stemLists = { new List<Matrix4x4>(4096), new List<Matrix4x4>(1024), new List<Matrix4x4>(512) };
        readonly List<Matrix4x4>[] headLists = { new List<Matrix4x4>(1024), new List<Matrix4x4>(1024), new List<Matrix4x4>(512) };
        bool painted;
        readonly List<Vector2> sourceSpots = new List<Vector2>();
        [Tooltip("No low leaf (under 3.4 m) or flower stands within this many metres of a sound of the stream.")]
        public float sourceClear = 2.8f;
        [Tooltip("How far the far wall's leaves turn from facing across the stream to facing back up it, towards the camera (Blender LEAF_FAR_FACE; 0 = across: seen edge on, a row of spires).")]
        [Range(0, 1)] public float farFace = 0.3f;
        [Tooltip("A standing leaf whose tipped disc comes lower than this over the water is kept out of the boat's lane (the camera rides about 2.2 m up).")]
        public float laneClearHeight = 3.2f;
        bool NearSource(Vector3 p)
        {
            return NearSourceR(p, 0f);
        }
        bool NearSourceR(Vector3 p, float extra)
        {
            float r = sourceClear + extra;
            foreach (var s in sourceSpots) if ((new Vector2(p.x, p.z) - s).sqrMagnitude < r * r) return true;
            return false;
        }
        Vector3[] bentTop; int[] bentFrame;               // this frame's top of each flower's stem (bowed by the wind)

        public int LeafCount => leaves.Count;

        // ---------------------------------------------------------------- kept from before
        Vector3[] spheres; float[] sphereSpeed; float[] sphereSize; Material[] sphereMats;
        readonly List<Matrix4x4>[] sphereLists = { new List<Matrix4x4>(256), new List<Matrix4x4>(256), new List<Matrix4x4>(256), new List<Matrix4x4>(256) };
        Vector3[] fish;                                  // the greybox capsules, only if the fish model is missing
        Mesh shaftMesh; Matrix4x4 shaftRoot; Material shaftMat; bool hasShaft;
        readonly List<Vector4> shaftFeet = new List<Vector4>();
        readonly Mesh[] stoneMesh = new Mesh[3]; readonly Matrix4x4[] stoneRoot = new Matrix4x4[3]; Material stoneMat; bool hasStone;
        readonly List<Matrix4x4>[] stoneLists = { new List<Matrix4x4>(2048), new List<Matrix4x4>(2048), new List<Matrix4x4>(2048) };
        struct Weed { public Vector3 pos; public float yaw; public Vector3 scale; public int v; }
        readonly List<Weed> weeds = new List<Weed>();
        readonly Mesh[] weedMesh = new Mesh[3]; readonly Matrix4x4[] weedRoot = new Matrix4x4[3];
        readonly List<Matrix4x4>[] weedLists = { new List<Matrix4x4>(512), new List<Matrix4x4>(512), new List<Matrix4x4>(512) };
        Material weedMat; bool hasWeed;
        struct School { public float z, across, along, wide, speed, ratio, phase; public int first, count, tone; public float depthLo, depthHi, pause; }
        struct Swimmer { public Vector3 off; public float size, depth; }
        School[] schools; Swimmer[] swimmers;
        Mesh fishMesh; Matrix4x4 fishRoot; bool hasFish; Material[] fishMats;
        // (§11.8, U3) the generated goldfish under the water: two kinds (a: red, orange and white; c: white with red patches), one
        // material (Lulu/RiverFish); a school is one kind and one size (School.tone 0/1 = kind when real)
        // (11.9) four kinds: goldfish a, goldfish c, yellow koi, white koi with black and orange (School.tone = kind); one
        // material each (fish3d with its own tail, _WagK)
        static readonly string[] FishKinds = { "river_goldfish_a", "river_goldfish_c", "river_koi_a", "river_koi_b" };
        bool realFish; readonly Mesh[] gfMesh = new Mesh[4]; readonly Matrix4x4[] gfRoot = new Matrix4x4[4]; Material gfMat; readonly Material[] gfMats = new Material[4];
        float fishAvoid = 2.2f; readonly float[] kindSpeed = { 1f, 1f, 1f, 1f }; float fishDepthJitter = 0.08f;
        readonly List<Matrix4x4>[] fishLists = { new List<Matrix4x4>(1024), new List<Matrix4x4>(1024), new List<Matrix4x4>(1024), new List<Matrix4x4>(1024) };
        Boat boat;
        readonly Mesh[] mossMesh = new Mesh[2], grassMesh = new Mesh[2];
        readonly Matrix4x4[] mossRoot = new Matrix4x4[2], grassRoot = new Matrix4x4[2];
        Material mossMat, grassMat; bool hasMoss, hasGrass;
        readonly List<Matrix4x4>[] mossLists = { new List<Matrix4x4>(1024), new List<Matrix4x4>(1024) };
        readonly List<Matrix4x4>[] grassLists = { new List<Matrix4x4>(2048), new List<Matrix4x4>(2048) };

        static Mesh Prim(PrimitiveType t) { var g = GameObject.CreatePrimitive(t); var m = g.GetComponent<MeshFilter>().sharedMesh; Destroy(g); return m; }

        static Material UnderWater(Material source)
        {
            var m = new Material(source) { enableInstancing = true };
            if (m.HasProperty("_ShadeTint")) m.SetColor("_ShadeTint", new Color(1.5f, 1.55f, 1.35f));
            if (m.HasProperty("_ShadeDeepen")) m.SetFloat("_ShadeDeepen", 0.1f);
            if (m.HasProperty("_AirMax")) m.SetFloat("_AirMax", 0.5f);
            return m;
        }

        static Material Mat(Material m, Color col)
        {
            if (m == null) m = new Material(Mats.LitBase);
            Mats.SetColor(m, col);
            m.enableInstancing = true;
            return m;
        }

        static Material River(string name) => Resources.Load<Material>("Materials/River/" + name);

        /// <summary>(Sound Garden, fluid) the lotus head's axis in its mesh's own space (the prefab's up, through headRoot) and
        /// its radius across that axis there (from the mesh's bounds): LuluFlat's GroovePetal (_LuluGroovePetalB).</summary>
        void SetPetalAxis()
        {
            Vector4 v = new Vector4(0f, 1f, 0f, 0.3f);
            for (int k = 2; k >= 0; k--)
            {
                if (headMesh[k] == null || (k != KFlower && k != KBud)) continue;
                Vector3 ax = headRoot[k].inverse.MultiplyVector(Vector3.up);
                if (ax.sqrMagnitude < 1e-8f) continue;
                ax.Normalize();
                var b = headMesh[k].bounds;
                float r = 0f;
                for (int c = 0; c < 8; c++)
                {
                    Vector3 p = new Vector3((c & 1) != 0 ? b.max.x : b.min.x, (c & 2) != 0 ? b.max.y : b.min.y, (c & 4) != 0 ? b.max.z : b.min.z);
                    r = Mathf.Max(r, (p - ax * Vector3.Dot(p, ax)).magnitude);
                }
                // (the corners overstate a round head by up to sqrt 2)
                r *= 0.75f;
                Debug.Log($"[Lulu] RiverLife: {(k == KFlower ? "flower" : "bud")} head axis {ax} radius {r:F3} (mesh units)");
                if (k == KFlower || v.w == 0.3f) v = new Vector4(ax.x, ax.y, ax.z, Mathf.Max(r, 0.01f));
            }
            Shader.SetGlobalVector("_LuluGroovePetalB", v);
        }

        void Awake()
        {
            sphere = Prim(PrimitiveType.Sphere); capsule = Prim(PrimitiveType.Capsule);
            stemMat = Mat(stemMat, new Color(0.3f, 0.5f, 0.28f));
            headMat = Mat(headMat, new Color(0.98f, 0.9f, 0.78f));
            fishMat = Mat(fishMat, new Color(0.2f, 0.36f, 0.36f));
            leafMat = Mat(leafMat, new Color(0.56f, 0.74f, 0.3f));
            leafDarkMat = Mat(leafDarkMat, new Color(0.24f, 0.46f, 0.3f));

            // the Blender river's assets and materials (Docs/RIVER_PORT_PLAN.md §2)
            foreach (var id in new[] { "plant_lotus_disc", "plant_lotus_disc_b", "plant_lotus_disc_c", "plant_lotus_disc_d" })
                if (AssetLibrary.Mesh(id, out var m, out _, out var root)) { discMesh[discCount] = m; discRoot[discCount] = root; discCount++; }
            bool hasPad = AssetLibrary.Mesh("plant_lotus_disc_pad", out padMesh, out _, out padRoot);
            bool hasOld = AssetLibrary.Mesh("plant_lotus_disc_old", out oldMesh, out _, out oldRoot);
            bool hasStem = AssetLibrary.Mesh("plant_lotus_stem", out stemMesh, out _, out stemRoot);
            string[] headIds = { "plant_lotus_flower", "plant_lotus_bud", "plant_lotus_seed_head" };
            for (int k = 0; k < 3; k++)
                if (AssetLibrary.Mesh(headIds[k], out headMesh[k], out _, out headRoot[k])) headHeight[k] = Mathf.Max(headMesh[k].bounds.max.y, 0.05f);
            for (int k = 0; k < MatCount; k++) leafMats[k] = River(MatNames[k]);
            stemMats[0] = River("stem"); stemMats[1] = River("stem_dark"); stemMats[2] = River("stem_old");
            headMats[KFlower] = River("flower"); headMats[KBud] = River("bud"); headMats[KSeed] = River("seed");
            RiverLight.SetMaterialKinds();      // (§11: before the near copies are made, so they carry it)
            for (int k = 0; k < MatCount; k++) leafMatsNear[k] = NearCopy(leafMats[k]);
            for (int k = 0; k < 3; k++) { stemMatsNear[k] = NearCopy(stemMats[k]); headMatsNear[k] = NearCopy(headMats[k]); }
            rippleMat = River("ripple"); wakeMat = River("wake"); quad = MakeQuad();
            SetPetalAxis();
            ReadPerfArgs();
            painted = discCount > 0 && hasPad && hasOld && hasStem && leafMats[MMid] != null && stemMats[0] != null;
            if (!painted) Debug.LogWarning("[Lulu] RiverLife: the Blender river's assets or materials are missing (run Lulu/Art/Sync Generated Assets and Lulu/Art/River Look); the river has no leaves");
            leafLists = new List<Matrix4x4>[6 * MatCount];
            for (int i = 0; i < leafLists.Length; i++) leafLists[i] = new List<Matrix4x4>(512);

            // The rising spheres (the narrative's "蓝紫色的圆球，慢慢往上升"; the Blender river has them off: Docs/RIVER_PORT_PLAN.md §4)
            var ballCols = new[] { new Color(0.38f, 0.50f, 0.88f), new Color(0.56f, 0.42f, 0.90f), new Color(0.28f, 0.66f, 0.82f), new Color(0.80f, 0.64f, 0.90f) };
            sphereMats = new Material[ballCols.Length];
            for (int i = 0; i < ballCols.Length; i++)
            {
                var bm = new Material(Mats.LitBase) { enableInstancing = true };
                Mats.SetColor(bm, ballCols[i]);
                if (bm.HasProperty("_BaseMap")) bm.SetTexture("_BaseMap", Texture2D.whiteTexture);
                if (bm.HasProperty("_ShadeTint")) bm.SetColor("_ShadeTint", new Color(1.15f, 1.15f, 1.7f));
                if (bm.HasProperty("_ShadeDeepen")) bm.SetFloat("_ShadeDeepen", 0.2f);
                if (bm.HasProperty("_Patch")) bm.SetFloat("_Patch", 0.08f);
                if (bm.HasProperty("_BandSoftness")) bm.SetFloat("_BandSoftness", 0.3f);
                if (bm.HasProperty("_Wrap")) bm.SetFloat("_Wrap", 0.6f);
                if (bm.HasProperty("_Rim")) bm.SetFloat("_Rim", 0.35f);
                sphereMats[i] = bm;
            }
            PaintCattails();
            RiverLight.ApplyGeometry();      // (§11.7) the banks' humps, before anything stands on them
            RollProps();
            Generate();
            CattailRoots();          // (§11.24) the bank cattails standing in the deep water reach the bed
            PoolStems();             // (§11.13) the pool's stems and pads, its own random sequence (nothing else moves)
            CutDropGap();            // (§11.11) the gap in the roof over the drop stretch, after the layout (no random number used)
            CutRiverEnd();           // (J11, 2026-11-25) the roof opens before the gorge and nothing stands past the river's end (no random number used)
            GoldfishLeap();
            // (untangled now from the cache, or later on a worker thread: FinishUntangle makes the buckets and the dark map again)
            bool ready = !(painted && untangle) || Untangle();
            if (painted) BuildBuckets();
            if (painted && ready) { BuildDarkMap(); DumpLayout(); }
        }

        // ---------------------------------------------------------------- layout
        void Generate()
        {
            var rnd = new System.Random(11);
            float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            // a second sequence decides which pads are kept (as the Blender scene's `aux`)
            var aux = new System.Random(5);

            // the sounds of the stream: no low leaf or flower stands right at one (what is there to be seen, the seed
            // head, the bud, the flower of the sound, must be seen; 2026-11-14 the seed head was inside a low leaf)
            sourceSpots.Clear();
            foreach (var s in FindObjectsByType<SoundSource>(FindObjectsSortMode.None))
                if (s.transform.position.z > z0 - 10f && s.transform.position.z < z1) sourceSpots.Add(new Vector2(s.transform.position.x, s.transform.position.z));
            if (painted)
            {
                float zStart = 476f, zEnd = RiverCourse.PoolZ + 20f;
                for (float z = zStart; z < zEnd; z += R(0.45f, 0.8f))
                {
                    float cover = RiverCourse.Canopy(z);
                    for (int side = -1; side <= 1; side += 2)
                    {
                        // ---- pads on the water, out from the shore
                        if (rnd.NextDouble() < 0.85 * density * Mathf.Max(cover, 0.4f))
                        {
                            Vector3 p = RiverCourse.Edge(z + R(-0.4f, 0.4f), side, R(-0.3f, 2.6f));
                            float r = rnd.NextDouble() < 0.8 ? R(0.35f, 1.0f) : R(1.1f, 1.8f);
                            float spin = R(0f, 360f), lift = R(0f, 0.02f);
                            if (RiverCourse.GroundHeight(p.x, p.z) < RiverCourse.WaterY - 0.05f && aux.NextDouble() < 0.5 && Mathf.Abs(RiverCourse.Across(p)) - r * 0.9f > padLane)
                            {
                                p.y = RiverCourse.WaterY + 0.045f + lift;
                                leaves.Add(new Leaf { pos = p, rot = Quaternion.Euler(0f, spin, 0f), radius = r, mesh = 4, mat = MPad, phase = R(0f, 6.28f), stem = -1 });
                            }
                        }
                        // ---- the standing layers
                        foreach (var L in Layers)
                        {
                            float k = Mathf.Max(cover, L.floor);
                            for (int c = 0; c < L.count; c++)
                                if (rnd.NextDouble() < L.chance * density * k) StandingLeaf(rnd, z, side, L);
                        }
                        // ---- dark buds in front, by the water
                        if (rnd.NextDouble() < 0.04 * density)
                            AddHead(rnd, KBud, RiverCourse.Edge(z, side, -R(-0.5f, 0.8f)), R(1.2f, 2.6f), R(0.5f, 0.75f));
                        // ---- flowers: by the water, where the boat passes them; in twos and threes, a bud beside an open one
                        if (rnd.NextDouble() < 0.11 * density)
                        {
                            Vector3 f = RiverCourse.Edge(z, side, -R(-0.6f, 3.5f));
                            int n = rnd.Next(1, 4);
                            for (int k2 = 0; k2 < n; k2++)
                            {
                                Vector3 at = f + new Vector3(R(-1f, 1f), 0f, R(-1f, 1f));
                                float size = R(0.55f, 1.0f) * (k2 == 0 ? 1f : 0.7f);
                                bool bud = k2 > 0 && rnd.NextDouble() < 0.6;
                                AddHead(rnd, bud ? KBud : KFlower, at, R(1.3f, 4.2f), size);
                            }
                        }
                        // ---- seed heads
                        if (rnd.NextDouble() < 0.05 * density)
                            AddHead(rnd, KSeed, RiverCourse.Edge(z + R(-0.5f, 0.5f), side, -R(-0.3f, 4.0f)), R(1.0f, 3.2f), R(0.13f, 0.22f));
                    }
                    // ---- the roof: a great leaf leaning out over the stream from one bank, every five metres or so
                    if (rnd.NextDouble() < 0.13 * density * cover && z > zStart + 4f)
                    {
                        int side = rnd.Next(2) * 2 - 1;
                        Vector3 t = RiverCourse.Tangent(z), right = new Vector3(t.z, 0f, -t.x);
                        Vector3 foot = RiverCourse.Edge(z, side, -R(0.3f, 2.0f));
                        foot.y = Ground(foot) - 0.3f;
                        Vector3 top = RiverCourse.Center(z) + right * (side * R(0.2f, 2.4f)) + t * R(-1f, 1f);
                        top.y = RiverCourse.WaterY + R(4.4f, 7.0f);
                        // its face turns towards the way the boat comes from (Blender: heading -90 degrees, +-0.5 rad)
                        Vector3 face = Quaternion.Euler(0f, R(-0.5f, 0.5f) * Mathf.Rad2Deg, 0f) * -t;
                        float rr = R(2.4f, 3.6f), tl = R(0.1f, 0.4f);
                        // (its tipped rim stays above the camera, which rides ~2.2 m up behind the boat)
                        top.y = Mathf.Max(top.y, RiverCourse.WaterY + laneClearHeight + rr * Mathf.Sin(tl));
                        AddLeaf(rnd, top, rr, face, tl, rnd.Next(2) == 0 ? MLow : MMid, true);
                        stems.Add(new Stem { foot = foot, top = top + Vector3.down * 0.04f, width = 0.11f, mat = 0 });
                    }
                    // ---- the lid: great leaves high over the stream, so the tower stays hidden under the roof
                    if (lid > 0f && rnd.NextDouble() < lid * 0.35 * cover)
                    {
                        int side = rnd.Next(2) * 2 - 1;
                        Vector3 t = RiverCourse.Tangent(z), right = new Vector3(t.z, 0f, -t.x);
                        Vector3 foot = RiverCourse.Edge(z, side, -R(1.0f, 4.0f));
                        foot.y = Ground(foot) - 0.3f;
                        Vector3 top = RiverCourse.Center(z) + right * (side * R(-1.5f, 3.0f)) + t * R(-1.5f, 1.5f);
                        top.y = RiverCourse.WaterY + R(8.5f, 11f);
                        AddLeaf(rnd, top, R(3.5f, 5.5f), -t, R(0.05f, 0.3f), MTall, true);
                        stems.Add(new Stem { foot = foot, top = top + Vector3.down * 0.04f, width = 0.12f, mat = 0 });
                    }
                }
            }

            // ---- the banks: tufts of grass on the land (the Blender river's tuft(); the moss mounds are off)
            hasMoss = mossMounds && AssetLibrary.Mesh("plant_moss_mound", out mossMesh[0], out mossMat, out mossRoot[0]) & AssetLibrary.Mesh("plant_moss_mound_b", out mossMesh[1], out _, out mossRoot[1]);
            hasGrass = AssetLibrary.Mesh("plant_grass", out grassMesh[0], out grassMat, out grassRoot[0]) & AssetLibrary.Mesh("plant_grass_b", out grassMesh[1], out _, out grassRoot[1]);
            var flatGrass = River("grass");
            if (flatGrass != null) grassMat = flatGrass;
            var rg = new System.Random(29);
            float G(float lo, float hi) => lo + (float)rg.NextDouble() * (hi - lo);
            for (float z = z0; z < z1; z += 1.5f)
            {
                float thick = Mathf.Lerp(0.35f, 1f, RiverCourse.Canopy(z));
                for (int side = -1; side <= 1; side += 2)
                {
                    if (hasMoss && rg.NextDouble() < 0.85 * thick * Mathf.SmoothStep(0.35f, 0.65f, Mathf.PerlinNoise(z * 0.06f + 3f, side * 21f + 50f)))
                    {
                        Vector3 p = RiverCourse.Edge(z + G(0f, 1.5f), side, -G(-0.2f, 7f));
                        p.y = Mathf.Max(RiverCourse.GroundHeight(p.x, p.z), RiverCourse.WaterY - 0.25f) - 0.12f;
                        float s = G(1.1f, 3.4f);
                        int v = rg.Next(2);
                        mossLists[v].Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, G(0f, 360f), 0f), new Vector3(s, s * G(0.7f, 1.3f), s)) * mossRoot[v]);
                    }
                    for (int k = 0; k < 2; k++)
                    {
                        if (!hasGrass || rg.NextDouble() > thick * 0.75) continue;
                        // on the land, half a metre to seven metres from the water, low (0.2–0.7 m in the Blender scene)
                        Vector3 p = RiverCourse.Edge(z + G(0f, 1.5f), side, -G(0.5f, 7f));
                        p.y = RiverCourse.GroundHeight(p.x, p.z) - 0.03f;
                        if (p.y < RiverCourse.WaterY - 0.1f) continue;
                        float s = G(0.4f, 1.1f);
                        int v = rg.Next(2);
                        grassLists[v].Add(Matrix4x4.TRS(p, Quaternion.Euler(G(-8f, 8f), G(0f, 360f), 0f), Vector3.one * s) * grassRoot[v]);
                    }
                }
            }

            // ---- shafts of sun (off in the Blender river)
            hasShaft = shafts && AssetLibrary.Mesh("fx_light_shaft", out shaftMesh, out _, out shaftRoot);
            if (hasShaft)
            {
                shaftMat = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture, enableInstancing = true };
                Mats.SetColor(shaftMat, new Color(1f, 0.97f, 0.70f, 0.12f));
                if (shaftMat.HasProperty("_NearFade")) shaftMat.SetFloat("_NearFade", 3f);
                for (float z = z0 + 10f; z < RiverCourse.RowEndZ + 60f; z += R(7f, 13f))
                {
                    if (RiverCourse.Canopy(z) < 0.45f) break;
                    Vector3 t = RiverCourse.Tangent(z), right = new Vector3(t.z, 0f, -t.x);
                    Vector3 p = RiverCourse.Center(z) + right * R(-2.2f, 2.2f);
                    p.y = RiverCourse.WaterY + 0.06f;
                    shaftFeet.Add(new Vector4(p.x, p.y, p.z, R(1.4f, 3.2f)));
                }
            }

            // ---- stones (off in the Blender river)
            Material stoneShared = null;
            hasStone = stones && AssetLibrary.Mesh("env_river_stone", out stoneMesh[0], out stoneShared, out stoneRoot[0]) & AssetLibrary.Mesh("env_river_stone_b", out stoneMesh[1], out _, out stoneRoot[1]) & AssetLibrary.Mesh("env_river_stone_c", out stoneMesh[2], out _, out stoneRoot[2]);
            if (hasStone)
            {
                stoneMat = UnderWater(stoneShared);
                var rs = new System.Random(23);
                float S(float lo, float hi) => lo + (float)rs.NextDouble() * (hi - lo);
                for (float z = z0 + 6f; z < z1; z += S(14f, 30f))
                {
                    int side = rs.Next(2) * 2 - 1;
                    int n = rs.Next(2, 5);
                    for (int k = 0; k < n; k++)
                    {
                        Vector3 q = RiverCourse.Edge(z + S(-2.2f, 2.2f), side, S(-0.6f, 0.9f));
                        float s = k == 0 ? S(1.7f, 2.6f) : S(0.7f, 1.5f);
                        q.y = RiverCourse.GroundHeight(q.x, q.z) - 0.08f * s;
                        int v = rs.Next(3);
                        stoneLists[v].Add(Matrix4x4.TRS(q, Quaternion.Euler(S(-8f, 8f), S(0f, 360f), S(-8f, 8f)), new Vector3(s, s * S(0.8f, 1.2f), s)) * stoneRoot[v]);
                    }
                }
            }

            // ---- weed under the water (hidden by the painted water: off)
            if (underwater)
            {
                var rw = new System.Random(31);
                float W(float lo, float hi) => lo + (float)rw.NextDouble() * (hi - lo);
                hasWeed = AssetLibrary.Mesh("plant_water_weed", out weedMesh[0], out weedMat, out weedRoot[0]) & AssetLibrary.Mesh("plant_water_weed_b", out weedMesh[1], out _, out weedRoot[1]) & AssetLibrary.Mesh("plant_water_weed_c", out weedMesh[2], out _, out weedRoot[2]);
                if (hasWeed) weedMat = UnderWater(weedMat);
                for (float z = z0 + 2f; z < z1 && hasWeed; z += 0.8f)
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 p = RiverCourse.At(z + W(0f, 0.8f), W(-1f, 1f));
                        float depth = RiverCourse.WaterY - RiverCourse.GroundHeight(p.x, p.z);
                        if (depth < 0.6f) continue;
                        float patch = Mathf.Lerp(0.12f, 0.6f, Mathf.PerlinNoise(p.x * 0.11f + 40f, p.z * 0.11f));
                        if (rw.NextDouble() >= patch) continue;
                        float tall = Mathf.Min(W(0.6f, 1.6f), depth - 0.3f), wide = W(0.8f, 1.5f);
                        weeds.Add(new Weed { pos = new Vector3(p.x, RiverCourse.WaterY - depth - 0.03f, p.z), yaw = RiverCourse.Yaw(z) + W(-30f, 30f), scale = new Vector3(wide, tall, wide), v = rw.Next(3) });
                    }
            }

            // ---- fish, in schools: each school its own loop (Roma, 2026-11-12: "不同方向流动的鱼群"); since 2026-11-14 in
            // the goldfish colours of the Blender river (GOLDFISH_COLOURS), drawn over the painted water. The flat
            // goldfish silhouettes themselves are stage 3 (Docs/RIVER_PORT_PLAN.md).
            hasFish = AssetLibrary.Mesh("prop_fish", out fishMesh, out var fishShared, out fishRoot);
            // (§11.8) the real goldfish, if they are there and asked for (fish.real; read as the river loads)
            gfMat = River("fish3d");
            realFish = RiverLight.Static("fish.real")[0] > 0.5f && gfMat != null
                       && AssetLibrary.Mesh(FishKinds[0], out gfMesh[0], out _, out gfRoot[0])
                       && AssetLibrary.Mesh(FishKinds[1], out gfMesh[1], out _, out gfRoot[1]);
            if (realFish)
            {
                // (11.9) the koi, if they are there (else their share goes to the goldfish)
                for (int k = 2; k < 4; k++) if (!AssetLibrary.Mesh(FishKinds[k], out gfMesh[k], out _, out gfRoot[k])) gfMesh[k] = null;
                float koiWag = RiverLight.Static("koi.wag")[0], koiFreq = RiverLight.Static("koi.wag_freq")[0], koiDeep = RiverLight.Static("koi.deep_k")[0];
                for (int k = 0; k < 4; k++)
                {
                    gfMats[k] = new Material(gfMat) { enableInstancing = true, name = "fish3d_" + FishKinds[k] };
                    gfMats[k].SetVector("_WagK", k < 2 ? new Vector4(1f, 1f, 1f, 0f) : new Vector4(koiWag, koiFreq, Mathf.Max(koiDeep, 0.01f), 0f));
                }
            }
            RiverLight.realFishOn = realFish;
            if (realFish)
            {
                hasFish = true;
                var rf = new System.Random(47);
                float F(float lo, float hi) => lo + (float)rf.NextDouble() * (hi - lo);
                float[] V(string n) => RiverLight.Static(n);
                Vector2 R2(string n) { var a = V(n); return new Vector2(a[0], a.Length > 1 ? a[1] : a[0]); }
                fishAvoid = V("fish.avoid")[0];
                fishDepthJitter = V("fish.depth_jitter")[0];
                kindSpeed[0] = kindSpeed[1] = V("fish.speed")[0];
                kindSpeed[2] = kindSpeed[3] = V("fish.speed")[0] * V("koi.speed")[0];
                // the depth layers: shallow (fish.depth), middle, deep; each kind group its own shares of them
                Vector2[] layer = { R2("fish.depth"), R2("fish.depth_mid"), R2("fish.depth_deep") };
                float[] gLayers = V("fish.layers"), kLayers = V("koi.layers"), mix = V("fish.mix");
                Vector2[] lenK = { R2("fish.length"), R2("fish.length"), R2("koi.length"), R2("koi.length") };
                Vector2[] cntK = { R2("fish.count"), R2("fish.count"), R2("koi.count"), R2("koi.count") };
                float[] share = new float[4];
                for (int k = 0; k < 4; k++) share[k] = (gfMesh[k] != null && k < mix.Length) ? Mathf.Max(0f, mix[k]) : 0f;
                float shareSum = Mathf.Max(1e-4f, share[0] + share[1] + share[2] + share[3]);
                int nSchools = Mathf.Max(1, Mathf.RoundToInt(V("fish.schools")[0]));
                float looseShare = V("fish.loose")[0]; Vector2 looseDist = R2("fish.loose_dist");
                var spr = V("fish.spread");
                float along = spr[0], across = spr.Length > 1 ? spr[1] : 0.55f;
                var sc = new List<School>(); var sw = new List<Swimmer>();
                int[] kindCount = new int[4]; int[] layerCount = new int[3];
                // (11.9) the hero schools: fish.hero at every sound of the stream (the close-ups look there, and the boat slows
                // there), the kinds in turn, in the shallow and the top of the middle layer, so they are seen and told apart
                int heroPer = Mathf.Max(0, Mathf.RoundToInt(V("fish.hero")[0]));
                var heroAt = new List<Vector2>(); var heroKinds = new List<int>();
                for (int si = 0; si < sourceSpots.Count; si++)
                    for (int h = 0; h < heroPer; h++)
                    {
                        // at every sound a goldfish school and a koi school (each kind in turn), then any more as they come
                        int hk = h == 0 ? (si & 1) : h == 1 ? 2 + (si & 1) : (si + h) & 3;
                        if (share[hk] <= 0f) hk = share[hk & 1] > 0f ? (hk & 1) : 0;
                        heroAt.Add(sourceSpots[si]); heroKinds.Add(hk);
                    }
                for (int i = 0; i < nSchools + heroAt.Count; i++)
                {
                    bool hero = i >= nSchools;
                    // which kind (by fish.mix), which depth layer (by the kind group's shares)
                    float pick = F(0f, shareSum); int kind = 0;
                    while (kind < 3 && pick > share[kind]) { pick -= share[kind]; kind++; }
                    if (hero) kind = heroKinds[i - nSchools];
                    var shares = kind < 2 ? gLayers : kLayers;
                    float lsum = 0f; for (int j = 0; j < 3 && j < shares.Length; j++) lsum += Mathf.Max(0f, shares[j]);
                    float lp = F(0f, Mathf.Max(lsum, 1e-4f)); int li = 0;
                    while (li < 2 && li < shares.Length - 1 && lp > shares[li]) { lp -= shares[li]; li++; }
                    // a school keeps to its own band of the layer
                    float dA = F(layer[li].x, layer[li].y), dB = Mathf.Min(layer[li].y, dA + (layer[li].y - layer[li].x) * 0.3f);
                    if (hero)
                    {
                        li = kind < 2 ? 0 : 1;
                        dA = kind < 2 ? F(layer[0].x, Mathf.Lerp(layer[0].x, layer[0].y, 0.5f)) : layer[1].x * F(0.6f, 0.9f);
                        dB = dA + 0.1f;
                    }
                    Vector2 c2 = cntK[kind]; Vector2 l2 = lenK[kind];
                    int n = rf.Next(Mathf.Max(1, Mathf.RoundToInt(c2.x)), Mathf.Max(1, Mathf.RoundToInt(c2.y)) + 1);
                    float size = F(l2.x, l2.y);
                    bool koi = kind >= 2;
                    sc.Add(new School
                    {
                        z = hero ? heroAt[i - nSchools].y + F(-3f, 3f) : Mathf.Lerp(z0 + 6f, z1 - 6f, (i + F(0f, 1f)) / nSchools), across = hero ? F(-0.3f, 0.3f) : F(-0.5f, 0.5f),
                        along = F(3f, 8f), wide = F(0.2f, 0.6f), speed = F(0.08f, 0.2f) * (koi ? 0.7f : 1f) * (rf.Next(2) * 2 - 1), ratio = F(0.5f, 1.6f),
                        phase = F(0f, 6.28f), first = sw.Count, count = n, tone = kind, depthLo = dA, depthHi = dB,
                    });
                    kindCount[kind]++; layerCount[li]++;
                    // a school is a loose formation that keeps its shape along its way (Blender's school: strung out along the
                    // line, FISH3D_SPREAD, fuller in the middle, narrower at the ends; no two fish closer than their size), each fish
                    // its own depth and its own size within 12 percent of the school's (the koi's formation scaled to their size)
                    float sk = koi ? Mathf.Max(1f, size / 0.4f) : 1f;
                    var got = new List<Vector2>();
                    for (int tries = 0; got.Count < n && tries < n * 20; tries++)
                    {
                        float u = (float)(rf.NextDouble() + rf.NextDouble() - 1.0);                  // -1..1, more in the middle
                        float v = Mathf.Clamp(((float)(rf.NextDouble() + rf.NextDouble()) - 1f) * 1.4f, -1f, 1f) * (1f - 0.6f * Mathf.Abs(u));
                        var o = new Vector2(v * across * sk, u * along * sk);
                        bool clash = false;
                        foreach (var g in got) if ((g - o).sqrMagnitude < size * size * 0.8f) { clash = true; break; }
                        if (clash) continue;
                        got.Add(o);
                        // (11.10) a few fall out of the formation a little: behind it and to one side (fish.loose, fish.loose_dist)
                        Vector2 lo = Vector2.zero;
                        if (rf.NextDouble() < looseShare)
                            lo = new Vector2((rf.Next(2) * 2 - 1) * F(0.5f, 1f) * looseDist.x, -F(0.4f, 1f) * looseDist.y) * sk;
                        sw.Add(new Swimmer { off = new Vector3(o.x + lo.x, 0f, o.y + lo.y), size = size * F(0.88f, 1.12f), depth = F(0f, 1f) });
                    }
                    var schl = sc[sc.Count - 1]; schl.count = got.Count; sc[sc.Count - 1] = schl;
                }
                // (11.10) strays: single fish and loose twos and threes between the schools, each along its own slow bend, its own
                // speed and way (some against the schools), stopping now and then; all four kinds (more koi: big fish swim alone),
                // all three depth layers
                int strayTotal = Mathf.Max(0, Mathf.RoundToInt(V("fish.strays")[0])), strayN = 0;
                Vector2 sg = R2("fish.stray_group");
                float strayKoi = V("fish.stray_koi")[0];
                Vector2 strayPause = R2("fish.stray_pause");
                while (strayN < strayTotal)
                {
                    bool koi = F(0f, 1f) < strayKoi;
                    int kind = koi ? (F(0f, share[2] + share[3]) < share[2] ? 2 : 3) : (F(0f, share[0] + share[1]) < share[0] ? 0 : 1);
                    if (share[kind] <= 0f) kind = share[0] > 0f ? 0 : 1;
                    koi = kind >= 2;
                    int n = Mathf.Min(strayTotal - strayN, rf.Next(Mathf.Max(1, Mathf.RoundToInt(sg.x)), Mathf.Max(1, Mathf.RoundToInt(sg.y)) + 1));
                    int li = rf.Next(3);
                    float dA = F(layer[li].x, layer[li].y), dB = Mathf.Min(layer[li].y, dA + 0.15f);
                    float size = F(lenK[kind].x, lenK[kind].y);
                    sc.Add(new School
                    {
                        z = F(z0 + 6f, z1 - 6f), across = F(-0.6f, 0.6f),
                        along = F(2f, 9f), wide = F(0.3f, 0.8f), speed = F(0.06f, 0.25f) * (koi ? 0.7f : 1f) * (rf.Next(2) * 2 - 1), ratio = F(0.4f, 2.0f),
                        phase = F(0f, 6.28f), first = sw.Count, count = n, tone = kind, depthLo = dA, depthHi = dB, pause = F(strayPause.x, strayPause.y),
                    });
                    for (int k = 0; k < n; k++)
                        sw.Add(new Swimmer { off = new Vector3(F(-0.6f, 0.6f) * size * 2f, 0f, -k * size * F(1.2f, 2.5f)), size = size * F(0.9f, 1.1f), depth = F(0f, 1f) });
                    kindCount[kind]++; layerCount[li]++;
                    strayN += n;
                }
                Debug.Log($"[Lulu] RiverLife: {strayN} stray fish");
                schools = sc.ToArray(); swimmers = sw.ToArray();
                Debug.Log($"[Lulu] RiverLife: {swimmers.Length} fish in {schools.Length} schools (kinds {kindCount[0]}/{kindCount[1]}/{kindCount[2]}/{kindCount[3]} schools; layers shallow {layerCount[0]}, middle {layerCount[1]}, deep {layerCount[2]})");
            }
            else if (hasFish)
            {
                fishMats = new Material[4];
                for (int k = 0; k < 4; k++) fishMats[k] = River("fish_" + k);
                if (fishMats[0] == null)
                {
                    for (int k = 0; k < 4; k++) { fishMats[k] = UnderWater(fishShared); fishMats[k].SetColor("_BaseColor", new Color(0.95f, 0.5f, 0.18f)); }
                }
                var rf = new System.Random(47);
                float F(float lo, float hi) => lo + (float)rf.NextDouble() * (hi - lo);
                var sc = new List<School>(); var sw = new List<Swimmer>();
                const int schoolCount = 200;
                for (int i = 0; i < schoolCount; i++)
                {
                    int n = rf.Next(5, 13);                      // GOLDFISH_COUNT 5..12
                    double pick = rf.NextDouble();
                    int tone = pick < 0.55 ? 0 : pick < 0.70 ? 1 : pick < 0.88 ? 2 : 3;
                    sc.Add(new School
                    {
                        z = Mathf.Lerp(z0 + 6f, z1 - 6f, (i + F(0f, 1f)) / schoolCount), across = F(-0.6f, 0.6f),
                        along = F(3f, 9f), wide = F(0.25f, 0.75f), speed = F(0.10f, 0.26f) * (rf.Next(2) * 2 - 1), ratio = F(0.5f, 2.1f),
                        phase = F(0f, 6.28f), first = sw.Count, count = n, tone = tone,
                    });
                    for (int k = 0; k < n; k++)
                        sw.Add(new Swimmer { off = new Vector3(F(-1f, 1f) * F(0.1f, 0.55f), 0f, F(0f, 1f) * Mathf.Lerp(1.5f, 4.5f, n / 12f)), size = F(0.42f, 0.8f), depth = F(0.3f, 0.85f) });
                }
                schools = sc.ToArray(); swimmers = sw.ToArray();
            }

            spheres = new Vector3[560]; sphereSpeed = new float[560]; sphereSize = new float[560];
            for (int i = 0; i < spheres.Length; i++)
            {
                float z = Mathf.Lerp(z0, z1, (float)rnd.NextDouble());
                float hw = RiverCourse.HalfWidth(z);
                bool big = rnd.NextDouble() < 0.45;
                float off = big ? (rnd.Next(2) * 2 - 1) * (hw + R(2.5f, 22f)) : R(-1f, 1f) * (hw + 6f);
                spheres[i] = new Vector3(RiverCourse.CenterX(z) + off, RiverCourse.WaterY + R(0.5f, 30f), z);
                sphereSize[i] = big ? R(0.9f, 3.0f) : R(0.22f, 0.7f);
                sphereSpeed[i] = R(0.12f, 0.5f) / Mathf.Sqrt(sphereSize[i] + 0.3f);
            }
            fish = new Vector3[hasFish ? 0 : 260];
            for (int i = 0; i < fish.Length; i++)
                fish[i] = new Vector3(R(-1f, 1f), RiverCourse.WaterY - R(0.3f, 0.9f), Mathf.Lerp(z0, z1, (float)rnd.NextDouble()));
            Debug.Log($"[Lulu] RiverLife: {leaves.Count} leaves, {stems.Count} stems, {heads.Count} heads");
        }

        /// <summary>The land's height, but never below the water by much (a stem starts under the surface; the painted
        /// water hides what is below it).</summary>
        // (§11.11: 1.5 m, was 0.6: in the dug, see-through stream a stem's foot 0.6 m down showed, hanging in the water)
        // (§11.13: in the drop stretch's pool all the way to the floor: under the water the stems standing up from the bed are what
        // says "under the leaves")
        // (§11.24, Roma 2026-11-23 「荷叶的根茎是断开的」) the drop stretch is dug deep over DropZ0 - DropRamp .. DropZ1 + DropRamp (DropAmount)
        // but the pool's width only over DropZ0 .. DropZ1 (DropWideAmount): in the ends between, and on the stream a little beyond (still in
        // view from under the water), a stem's foot was held 1.5 m under the top over a bed metres deeper, its end hanging in the water.
        // Now within under.stem_root_zone metres of the drop stretch every stem goes down to the bed (fading out over that distance)
        static float Ground(Vector3 p)
        {
            float w = RiverCourse.DropWideAmount(p.z);
            float zone = RiverLight.Static("under.stem_root_zone")[0];
            if (zone > 0f)
            {
                float d = Mathf.Max(0f, Mathf.Max(RiverCourse.DropZ0 - p.z, p.z - RiverCourse.DropZ1));
                w = Mathf.Max(w, 1f - Mathf.SmoothStep(0f, 1f, d / zone));
            }
            return Mathf.Max(RiverCourse.GroundHeight(p.x, p.z), RiverCourse.WaterY - Mathf.Lerp(1.5f, 30f, w));
        }

        /// <summary>(§11.11) The gap in the roof over the drop stretch (Blender scene_underwater.py GAP_*): every leaf and head
        /// higher than drop.gap_min_z over the water whose disc is inside a ragged circle round RiverCourse.DropPoint is taken
        /// out, and its stem with it (the stem is kept as a zero-length entry so no index moves). The pads stay.</summary>
        void PoolStems()
        {
            if (!painted || RiverCourse.DropWideHalf <= 0f) return;
            int n = Mathf.RoundToInt(RiverLight.Static("under.pool_stems")[0]);
            var rp = new System.Random(71);
            float R(float lo, float hi) => lo + (float)rp.NextDouble() * (hi - lo);
            int firstPoolStem = stems.Count;
            poolStemFrom = firstPoolStem;
            int made = 0, bare = 0;
            int bareMode = Mathf.RoundToInt(RiverLight.Static("under.pool_bare_top")[0]);
            for (int k = 0; k < n * 4 && made < n; k++)
            {
                float z = R(RiverCourse.DropZ0, RiverCourse.DropZ1);
                if (RiverCourse.DropWideAmount(z) < 0.4f) continue;
                Vector3 p = RiverCourse.At(z, R(-0.95f, 0.95f));
                float r = R(0.35f, 1.1f);
                bool lane = Mathf.Abs(RiverCourse.Across(p)) - r * 0.9f < padLane;
                float bed = RiverCourse.GroundHeight(p.x, p.z);
                if (bed > RiverCourse.WaterY - 0.8f) continue;
                Vector3 foot = new Vector3(p.x + R(-0.3f, 0.3f), bed - 0.2f, p.z + R(-0.3f, 0.3f));
                // (§11.24) the bed where the foot is, not where the pad is: on the pool's steep sides 0.3 m to one side is 0.4 m of height,
                // and the foot was left hanging that much over the wall (the broken stems in the look-up picture's corners)
                foot.y = RiverCourse.GroundHeight(foot.x, foot.z) - 0.2f;
                if (!lane && rp.NextDouble() < 0.75)
                {
                    // a pad on its own stem (the Blender under-water picture: bright discs overhead, each held up from the bed)
                    p.y = RiverCourse.WaterY + 0.045f;
                    leaves.Add(new Leaf { pos = p, rot = Quaternion.Euler(0f, R(0f, 360f), 0f), radius = r, mesh = 4, mat = MPad, phase = R(0f, 6.28f), stem = -1 });
                    stems.Add(new Stem { foot = foot, top = p + Vector3.down * 0.03f, width = 0.035f, mat = 0 });
                }
                else
                {
                    // a bare stem, its leaf somewhere overhead
                    Vector3 top = p; top.y = RiverCourse.WaterY + R(-0.6f, 0.4f);
                    // (§11.27, Roma 2026-11-23 「茎不能悬空断掉」) up to 0.6 m under the water it ended in the bright opening with nothing on
                    // it (the broken tip in the look-up picture, stem 10272). under.pool_bare_top: 0 as it was; 1 up to the water's top
                    // (from below it goes on into the bright surface; from above nothing shows); 2 a small pad on it (a pad stem then)
                    // (in the boat's lane no pad: there 2 is as 1)
                    if (bareMode == 1 || (bareMode == 2 && lane)) top.y = RiverCourse.WaterTop + 0.02f;
                    else if (bareMode == 2)
                    {
                        float pr = Mathf.Min(r, 0.45f);
                        Vector3 pp = p; pp.y = RiverCourse.WaterY + 0.045f;
                        leaves.Add(new Leaf { pos = pp, rot = Quaternion.Euler(0f, (pp.x * 37f + pp.z * 11f) % 360f, 0f), radius = pr, mesh = 4, mat = MPad, phase = (pp.x + pp.z) % 6.28f, stem = -1 });
                        top = pp + Vector3.down * 0.03f;
                    }
                    stems.Add(new Stem { foot = foot, top = top, width = 0.03f, mat = 0 });
                    bare++;
                }
                made++;
            }
            // (§11.20, Roma 2026-11-23) the reference's small round pads round the bright opening, each on its stem from the bed:
            // a sparse ring of small ones round the drop point (the pads the layout puts here are big and only at the sides,
            // the boat's lane is bare). Its own random sequence. Not in the lane downstream of the drop: the boat rows off there.
            int ring = Mathf.RoundToInt(RiverLight.Static("under.ring_pads")[0]);
            if (ring > 0)
            {
                var rr = new System.Random(193);
                float Q(float lo, float hi) => lo + (float)rr.NextDouble() * (hi - lo);
                Vector3 c = RiverCourse.DropPoint;
                float r0 = RiverLight.Static("under.ring_pads_r")[0], r1 = RiverLight.Static("under.ring_pads_r")[1];
                float s0 = RiverLight.Static("under.ring_pads_size")[0], s1 = RiverLight.Static("under.ring_pads_size")[1];
                int put = 0;
                for (int k = 0; k < ring * 6 && put < ring; k++)
                {
                    float a = Q(0f, 6.2832f), d = Q(r0, r1), r = Q(s0, s1);
                    Vector3 p = new Vector3(c.x + Mathf.Cos(a) * d, 0f, c.z + Mathf.Sin(a) * d);
                    if (p.z > RiverCourse.DropAt + 0.5f && Mathf.Abs(RiverCourse.Across(p)) - r < padLane) continue;
                    float bed = RiverCourse.GroundHeight(p.x, p.z);
                    if (bed > RiverCourse.WaterY - 0.8f) continue;
                    p.y = RiverCourse.WaterY + 0.045f;
                    Vector3 foot = new Vector3(p.x + Q(-0.6f, 0.6f), bed - 0.2f, p.z + Q(-0.6f, 0.6f));
                    foot.y = RiverCourse.GroundHeight(foot.x, foot.z) - 0.2f;     // (§11.24: the bed where the foot is)
                    leaves.Add(new Leaf { pos = p, rot = Quaternion.Euler(0f, Q(0f, 360f), 0f), radius = r, mesh = 4, mat = MPad, phase = Q(0f, 6.28f), stem = -1 });
                    stems.Add(new Stem { foot = foot, top = p + Vector3.down * 0.03f, width = 0.03f, mat = 0 });
                    put++;
                }
                Debug.Log($"[Lulu] RiverLife: the pool: {put} small pads round the drop point");
            }
            ClearUpCam(firstPoolStem);
            ClearLuluSight(firstPoolStem);
            // (§11.27) once more: what the sight of her moved and could not keep off the lens (it steps past it, but may run out of steps)
            ClearUpCam(firstPoolStem);
            CheckUpCam("after the clears");
            Debug.Log($"[Lulu] RiverLife: the sight of her after the clears: {SightCount(firstPoolStem)} pool stems in it");
            Debug.Log($"[Lulu] RiverLife: the pool: {made} stems ({bare} bare, under.pool_bare_top {bareMode})");
        }

/// <summary>(§11.24) The bank cattails (SceneBuilder's BankCattails, placed with their foot at most 0.35 m under the water) that now
        /// stand in the dug pool: from under the water their stalks ended in the water, metres over the bed. Each gets
        /// under.cattail_roots stems from the bed up into its foot (the props themselves are not moved: over the water nothing changes).</summary>
        void CattailRoots()
        {
            int per = Mathf.RoundToInt(RiverLight.Static("under.cattail_roots")[0]);
            if (per <= 0 || transform.parent == null) return;
            var g = transform.parent.Find("BankCattails");
            if (g == null) return;
            var rc = new System.Random(97);
            float R(float a, float b) => a + (float)rc.NextDouble() * (b - a);
            int nProps = 0, nStems = 0;
            // (§11.28) under.cattail_clip: under the water the cattails' feet are not drawn (Lulu/Flat _ClipUnder; their sunlit ochre
            // curl was the yellow "C" by the bank in the look-up pictures), and their roots go on up to the water's top instead of
            // into the foot, so nothing ends in the water. One copy of each material (over the water nothing changes)
            bool clipFeet = RiverLight.Static("under.cattail_clip")[0] > 0.5f;
            if (clipFeet)
            {
                var copies = new Dictionary<Material, Material>();
                foreach (var r in g.GetComponentsInChildren<Renderer>(true))
                {
                    var sm = r.sharedMaterials; bool changed = false;
                    for (int k = 0; k < sm.Length; k++)
                    {
                        if (sm[k] == null || !sm[k].HasProperty("_ClipUnder")) continue;
                        if (!copies.TryGetValue(sm[k], out var c)) { c = new Material(sm[k]) { name = sm[k].name + " (clip under)" }; c.SetFloat("_ClipUnder", 1f); copies[sm[k]] = c; }
                        sm[k] = c; changed = true;
                    }
                    if (changed) r.sharedMaterials = sm;
                }
                Debug.Log($"[Lulu] RiverLife: the bank cattails' feet are not drawn under the water ({copies.Count} materials)");
            }
            foreach (Transform c in g)
            {
                var rs = c.GetComponentsInChildren<Renderer>();
                if (rs.Length == 0) continue;
                Bounds b = rs[0].bounds; foreach (var r in rs) b.Encapsulate(r.bounds);
                if (b.min.y > RiverCourse.WaterTop - 0.05f) continue;
                float bedC = RiverCourse.GroundHeight(b.center.x, b.center.z);
                if (b.min.y < bedC + 0.25f) continue;
                nProps++;
                for (int k = 0; k < per; k++)
                {
                    Vector3 top = new Vector3(b.center.x + R(-0.35f, 0.35f) * b.extents.x, b.min.y + 0.15f, b.center.z + R(-0.35f, 0.35f) * b.extents.z);
                    if (clipFeet) top.y = Mathf.Max(top.y, RiverCourse.WaterTop + 0.02f);
                    Vector3 foot = new Vector3(top.x + R(-0.15f, 0.15f), 0f, top.z + R(-0.15f, 0.15f));
                    foot.y = RiverCourse.GroundHeight(foot.x, foot.z) - 0.2f;
                    stems.Add(new Stem { foot = foot, top = top, width = R(0.025f, 0.04f), mat = 0 });
                    nStems++;
                }
            }
            Debug.Log($"[Lulu] RiverLife: {nProps} cattail clumps in the deep water given {nStems} roots");
        }

        /// <summary>(§11.24) Where the look-up camera stands (Chapter3River.Fall, fall.up_*), and the pool's stems moved off it: their feet now
        /// on the bed, one passed 0.8 m from the lens and filled a corner. Any from index `from` on whose line passes within
        /// under.stem_cam_clear of it has its foot moved away (on the bed there) until it clears; none is taken out.</summary>
        // (§11.27) Roma 2026-11-24: a long dark stem ran from the top of the look-up picture to its bottom right corner. It was pool stem
        // 10255, a bare one: it had stood straight up over the lens, and this used to move only its FOOT (by up to 5x the shortfall when the
        // near point was by the top), 5 m off, so it came to lean from beside her right up to a top 7 m straight over the lens, across the
        // whole picture (4.1 m from the lens at its nearest: outside the clear, so nothing looked at it again). Now the whole stem moves
        // (foot, top and its pad on the water, kept upright), measured as drawn (the shader's bow, Lulu/Flat BendStem), from where the
        // camera really stands (Chapter3River.Fall: held up over the bed by 0.45 m) and along the way it comes down into the water.

        /// <summary>(§11.27) Where the look-up camera stands and the way it comes down to it, each with the clearance a stem must keep
        /// from it: the resting place under.stem_cam_clear; the way in (the blend from the follow camera, from the water's top down to it,
        /// as measured in join42: 0.22 m back per metre up) under.stem_cam_path_clear.</summary>
        static List<(Vector3 p, float clear)> UpCamPoints()
        {
            var pts = new List<(Vector3, float)>();
            float clear = RiverLight.Static("under.stem_cam_clear")[0];
            if (clear <= 0f) return pts;
            Vector3 eye = UpCamEye();
            pts.Add((eye, clear));
            float pc = RiverLight.Static("under.stem_cam_path_clear")[0];
            if (pc > 0f)
            {
                Vector3 fw = RiverCourse.Tangent(RiverCourse.DropAt);
                for (float h = 0.5f; eye.y + h < RiverCourse.WaterTop; h += 0.5f)
                    pts.Add((eye + Vector3.up * h - fw * (0.22f * h), Mathf.Lerp(clear, pc, Mathf.Clamp01(h / 2f))));
            }
            // (§11.28, Roma 2026-11-24: a thick stem across the picture once the camera had gone round to her left) the way it goes round
            // (Chapter3River.Fall's orbit, the same arithmetic: round the line under where she hangs, fall.orbit_deg, its radius going to
            // fall.orbit_r, at the look-up camera's height, held over the bed) to where it stops, which is also where the swim starts
            float oc = RiverLight.Static("under.stem_orbit_clear")[0];
            if (oc > 0f && RiverLight.Static("fall.orbit_deg")[0] != 0f)
            {
                Vector3 hang = RiverCourse.DropPoint;
                Vector3 off0 = eye - hang; off0.y = 0f;
                float r0 = off0.magnitude, r1 = RiverLight.Static("fall.orbit_r")[0] > 0f ? RiverLight.Static("fall.orbit_r")[0] : r0;
                if (r0 > 0.01f)
                    for (int k = 1; k <= 16; k++)
                    {
                        float s = k / 16f;
                        Vector3 c = hang + (Quaternion.AngleAxis(RiverLight.Static("fall.orbit_deg")[0] * s, Vector3.up) * off0).normalized * Mathf.Lerp(r0, r1, s);
                        c.y = Mathf.Max(eye.y, RiverCourse.GroundHeight(c.x, c.z) + 0.45f);
                        pts.Add((c, oc));
                    }
            }
            return pts;
        }

        /// <summary>(§11.27) How far a stem is (as drawn) inside the look-up camera's clearances: &lt;= 0 clear.</summary>
        float UpCamShort(Stem st, List<(Vector3 p, float clear)> pts)
        {
            if ((st.top - st.foot).sqrMagnitude < 1e-4f) return 0f;
            float worst = 0f;
            foreach (var (p, c) in pts) worst = Mathf.Max(worst, c - DrawnStemGap(st, p));
            return worst;
        }

        int PadOf(Stem st)
        {
            for (int j = 0; j < leaves.Count; j++)
                if (leaves[j].mat == MPad && leaves[j].stem < 0 && (leaves[j].pos - (st.top + Vector3.up * 0.03f)).sqrMagnitude < 0.01f) return j;
            return -1;
        }

        void ClearUpCam(int from)
        {
            var pts = UpCamPoints();
            if (pts.Count == 0) return;
            Vector3 eye = pts[0].p;
            Vector3 fw = RiverCourse.Tangent(RiverCourse.DropAt), rt = new Vector3(fw.z, 0f, -fw.x);
            int moved = 0, stuck = 0;
            for (int i = from; i < stems.Count; i++)
            {
                var st = stems[i];
                float s0 = UpCamShort(st, pts);
                if (s0 <= 0f) continue;
                Stem st0 = st;
                int pad = PadOf(st);
                // away from the lens (the place on the camera's way it is worst at), level, the way from it to the middle of the stem
                // (straight over it: to the side it leans)
                Vector3 worstAt = eye; float worstS = float.MinValue;
                foreach (var (pp, cc) in pts) { float sh = cc - DrawnStemGap(st, pp); if (sh > worstS) { worstS = sh; worstAt = pp; } }
                Vector3 away = (st.foot + st.top) * 0.5f - worstAt; away.y = 0f;
                if (away.sqrMagnitude < 0.01f) { away = st.foot - st.top; away.y = 0f; }
                if (away.sqrMagnitude < 0.01f) away = rt;
                away.Normalize();
                Vector3 moveBy = Vector3.zero;
                float s = s0;
                for (int k = 0; k < 48 && s > 0f; k++)
                {
                    moveBy += away * 0.25f;
                    st.top = st0.top + moveBy; st.foot = st0.foot + moveBy;
                    st.foot.y = RiverCourse.GroundHeight(st.foot.x, st.foot.z) - 0.2f;
                    s = UpCamShort(st, pts);
                }
                if (pad >= 0) { var lf = leaves[pad]; lf.pos += moveBy; leaves[pad] = lf; }
                stems[i] = st;
                if (s > 0f) stuck++; else moved++;
                Debug.Log($"[Lulu] the look-up camera: stem {i} {(pad >= 0 ? "(with its pad)" : "(bare)")} {s0:0.00} m too near as drawn, moved {moveBy.magnitude:0.00} m: foot {st0.foot} -> {st.foot}, top {st0.top} -> {st.top}{(s > 0f ? $", still {s:0.00} m too near" : "")}");
            }
            if (moved + stuck > 0) Debug.Log($"[Lulu] RiverLife: {moved} pool stems moved off the look-up camera ({eye}), whole and upright; {stuck} would not go");
        }

        /// <summary>(§11.27) After both clears: every stem (not only the pool's) still inside the look-up camera's clearances, logged.</summary>
        void CheckUpCam(string when)
        {
            var pts = UpCamPoints();
            if (pts.Count == 0) return;
            int bad = 0; float nearest = float.MaxValue; int nearestI = -1;
            for (int i = 0; i < stems.Count; i++)
            {
                var st = stems[i];
                if ((st.top - st.foot).sqrMagnitude < 1e-4f || Mathf.Abs(st.foot.z - pts[0].p.z) > 30f) continue;
                float g = DrawnStemGap(st, pts[0].p);
                if (g < nearest) { nearest = g; nearestI = i; }
                float s = UpCamShort(st, pts);
                if (s > 0f && bad++ < 20) Debug.Log($"[Lulu] the look-up camera ({when}): stem {i}{(i >= poolStemFrom ? " (pool)" : "")} still {s:0.00} m too near: foot {st.foot} top {st.top}");
            }
            Debug.Log($"[Lulu] RiverLife: the look-up camera ({when}): {bad} stems inside its clearances; the nearest as drawn is stem {nearestI} at {nearest:0.00} m");
        }

        /// <summary>(§11.25) Lulu's way down at the drop: from her feet at the top to where she hangs (fall.sink), as points, each with her
        /// body over it (to 1.0 m up).</summary>
        static List<Vector3> LuluWay()
        {
            var pts = new List<Vector3>();
            Vector3 c = RiverCourse.DropPoint; float top = RiverCourse.WaterTop, sink = RiverLight.Static("fall.sink")[0] + RiverLight.Static("fall.sink_more_max")[0];   // (Eva: he sinks on after the first sink)
            for (int k = 0; k <= 6; k++)
                for (int h = 0; h <= 2; h++)
                    pts.Add(new Vector3(c.x, top - sink * k / 6f + h * 0.5f, c.z));
            return pts;
        }

        static float SegSeg(Vector3 p1, Vector3 q1, Vector3 p2, Vector3 q2)
        {
            Vector3 d1 = q1 - p1, d2 = q2 - p2, r = p1 - p2;
            float a = Vector3.Dot(d1, d1), e = Vector3.Dot(d2, d2), f = Vector3.Dot(d2, r), s, t;
            if (a < 1e-8f && e < 1e-8f) return r.magnitude;
            if (a < 1e-8f) { s = 0f; t = Mathf.Clamp01(f / e); }
            else
            {
                float c = Vector3.Dot(d1, r);
                if (e < 1e-8f) { t = 0f; s = Mathf.Clamp01(-c / a); }
                else
                {
                    float b = Vector3.Dot(d1, d2), den = a * e - b * b;
                    s = den > 1e-8f ? Mathf.Clamp01((b * f - c * e) / den) : 0f;
                    t = (b * s + f) / e;
                    if (t < 0f) { t = 0f; s = Mathf.Clamp01(-c / a); } else if (t > 1f) { t = 1f; s = Mathf.Clamp01((b - c) / a); }
                }
            }
            return ((p1 + d1 * s) - (p2 + d2 * t)).magnitude;
        }

        /// <summary>(§11.25) How near a stem's under-water part comes to the eye's sight of Lulu on her way down, in metres at her distance
        /// (so a stem behind her that the picture puts over her counts as much as one in front). `skipTop`: the share of the stem at its top
        /// that is not counted (a pad's stem: its top is held by the pad on the water, which must not move).</summary>
        static float SightGap(Vector3 eye, Vector3 foot, Vector3 top, float skipTop, List<Vector3> way)
        {
            float wt = RiverCourse.WaterTop;
            Vector3 b = top; if (b.y > wt) b = Vector3.Lerp(foot, top, (wt - foot.y) / Mathf.Max(top.y - foot.y, 1e-4f));
            float best = float.MaxValue;
            for (int k = 0; k <= 24; k++)
            {
                float u = k / 24f * (1f - skipTop);
                Vector3 q = Vector3.Lerp(foot, b, u), dq = q - eye;
                float lq = dq.magnitude; if (lq < 0.05f) return 0f;
                foreach (var w in way)
                {
                    Vector3 dw = w - eye; float lw = dw.magnitude;
                    if (lq < lw * 0.25f) continue;              // (right by the lens: ClearUpCam's)
                    float ang = Vector3.Angle(dq, dw) * Mathf.Deg2Rad;
                    best = Mathf.Min(best, Mathf.Tan(Mathf.Min(ang, 1.5f)) * lw);
                }
            }
            return best;
        }

        List<(int, float)> CorridorStems(Vector3 eye, float clear, int from = 0)
        {
            var outp = new List<(int, float)>();
            var way = LuluWay();
            for (int i = from; i < stems.Count; i++)
            {
                var st = stems[i];
                if ((st.top - st.foot).sqrMagnitude < 1e-4f || st.foot.y > RiverCourse.WaterTop) continue;
                float g = SightGap(eye, st.foot, st.top, 0.12f, way);
                if (g < clear) outp.Add((i, g));
            }
            return outp;
        }

        /// <summary>(§11.25, Roma 2026-11-23: a stem stood right in front of her) The pool's stems out of the sight of her: any whose
        /// under-water part (all but its top eighth, held by its pad) comes within under.stem_lulu_clear metres of the eye's sight of her
        /// on her way down has its foot moved sideways, away from that sight, on the bed there. None is taken out; over the water nothing moves.</summary>
        void ClearLuluSight(int from)
        {
            float clear = RiverLight.Static("under.stem_lulu_clear")[0];
            if (clear <= 0f) return;
            Vector3 eye = UpCamEye();
            var way = LuluWay();
            Vector3 mid = way[way.Count / 2];
            Vector3 sight = (mid - eye); sight.y = 0f; sight = sight.sqrMagnitude > 1e-6f ? sight.normalized : Vector3.forward;
            Vector3 side = new Vector3(sight.z, 0f, -sight.x);
            int inSight = 0, moved = 0, stuck = 0, padsMoved = 0;
            float skip = RiverLight.Static("under.stem_lulu_pads")[0] > 0.5f ? 0f : 0.12f;   // (with the pads: all of the stem counts)
            // the stem shader bows each stem sideways in its own direction by up to (_Bow + _Bow2) x its length (Lulu/Flat BendStem): a long
            // pool stem bows a metre, so its drawn line is anywhere within that of the straight one. Counted as that much nearer
            float bowK = 0f;
            if (stemMats[0] != null && stemMats[0].HasProperty("_Bow")) bowK = stemMats[0].GetFloat("_Bow") + (stemMats[0].HasProperty("_Bow2") ? stemMats[0].GetFloat("_Bow2") : 0f);
            float Gap(Stem q) => SightGap(eye, q.foot, q.top, skip, way) - bowK * (Mathf.Min(q.top.y, RiverCourse.WaterTop) - q.foot.y) * 0.8f;
            // (§11.27) a place inside the look-up camera's clearances is not a place to stop: it steps on past it
            var camPts = UpCamPoints();
            bool CamBad(Stem q) => camPts.Count > 0 && UpCamShort(q, camPts) > 0f;
            int camPassed = 0, bareWhole = 0;
            for (int i = from; i < stems.Count; i++)
            {
                var st = stems[i];
                if ((st.top - st.foot).sqrMagnitude < 1e-4f || st.foot.y > RiverCourse.WaterTop) continue;
                float g = Gap(st);
                if (g >= clear) continue;
                inSight++;
                Stem st0 = st; float g0 = g;
                float sgn = Mathf.Sign(Vector3.Dot(st.foot - mid, side)); if (sgn == 0f) sgn = 1f;
                // (§11.27) a bare stem (no pad holds its top) goes whole, upright: its foot alone moved left it leaning across the
                // picture (stem 10255 in join45: foot 1.5 m to the right, a long diagonal down the right side to beside the lens)
                bool whole = PadOf(st) < 0;
                if (whole) bareWhole++;
                for (int k = 0; k < 12 && (g < clear || CamBad(st)); k++)
                {
                    if (g >= clear) camPassed++;
                    if (whole) st.top += side * (sgn * 0.35f);
                    st.foot += side * (sgn * 0.35f);
                    st.foot.y = RiverCourse.GroundHeight(st.foot.x, st.foot.z) - 0.2f;
                    g = Gap(st);
                }
                if (g < clear)
                {
                    // (§11.26 diagnostic) why it would not go: the best the foot could do anywhere 0-6 m either side, the top's own gap, the bed
                    float best = float.MinValue, bestAt = 0f;
                    for (int k2 = -24; k2 <= 24; k2++)
                    {
                        Stem q = st0; q.foot += side * (k2 * 0.25f); q.foot.y = RiverCourse.GroundHeight(q.foot.x, q.foot.z) - 0.2f;
                        float gq = Gap(q); if (gq > best) { best = gq; bestAt = k2 * 0.25f; }
                    }
                    Vector3 tt = st0.top; if (tt.y > RiverCourse.WaterTop) tt.y = RiverCourse.WaterTop;
                    float topGap = SightGap(eye, tt - Vector3.up * 0.3f, tt, 0f, way);
                    Debug.Log($"[Lulu] the sight of her: stem {i} would not go: gap {g0:0.00} -> {g:0.00} m after 12 steps of 0.35 m to the {(sgn > 0 ? "right" : "left")} (bed {st0.foot.y + 0.2f:0.00} -> {st.foot.y + 0.2f:0.00}); best anywhere 6 m either side {best:0.00} m at {bestAt:+0.00;-0.00} m; its top part alone {topGap:0.00} m; top {st0.top} foot {st0.foot}, length {st0.top.y - st0.foot.y:0.0} m, bow allowance {bowK * (Mathf.Min(st0.top.y, RiverCourse.WaterTop) - st0.foot.y) * 0.8f:0.00} m");
                }
                // its top is held by a pad over the water and that end is what lies over her in the picture (the stem behind her, its
                // pad on the water beyond her): with under.stem_lulu_pads the pad is moved too, sideways on the water, with the stem
                if (g < clear && RiverLight.Static("under.stem_lulu_pads")[0] > 0.5f)
                {
                    int pad = -1;
                    for (int j = 0; j < leaves.Count; j++)
                        if (leaves[j].mat == MPad && (leaves[j].pos - (st.top + Vector3.up * 0.03f)).sqrMagnitude < 0.01f) { pad = j; break; }
                    for (int k = 0; k < 12 && (g < clear || CamBad(st)); k++)
                    {
                        if (g >= clear) camPassed++;
                        Vector3 step = side * (sgn * 0.35f);
                        st.top += step; st.foot += step;
                        st.foot.y = RiverCourse.GroundHeight(st.foot.x, st.foot.z) - 0.2f;
                        if (pad >= 0) { var lf = leaves[pad]; lf.pos += step; leaves[pad] = lf; }
                        g = Gap(st);
                    }
                    if (g >= clear) padsMoved++;
                }
                if (g < clear) stuck++; else moved++;
                stems[i] = st;
            }
            Debug.Log($"[Lulu] RiverLife: the sight of her: {inSight} pool stems in it, {moved} moved out ({padsMoved} with their pads), {stuck} still in; {bareWhole} bare ones moved whole; {camPassed} steps taken on past the look-up camera");
        }

        /// <summary>(§11.27) How many pool stems are in the sight of her now (the same measure as ClearLuluSight's).</summary>
        int SightCount(int from)
        {
            float clear = RiverLight.Static("under.stem_lulu_clear")[0];
            if (clear <= 0f) return 0;
            Vector3 eye = UpCamEye(); var way = LuluWay();
            float skip = RiverLight.Static("under.stem_lulu_pads")[0] > 0.5f ? 0f : 0.12f;
            float bowK = 0f;
            if (stemMats[0] != null && stemMats[0].HasProperty("_Bow")) bowK = stemMats[0].GetFloat("_Bow") + (stemMats[0].HasProperty("_Bow2") ? stemMats[0].GetFloat("_Bow2") : 0f);
            int n = 0;
            for (int i = from; i < stems.Count; i++)
            {
                var q = stems[i];
                if ((q.top - q.foot).sqrMagnitude < 1e-4f || q.foot.y > RiverCourse.WaterTop) continue;
                if (SightGap(eye, q.foot, q.top, skip, way) - bowK * (Mathf.Min(q.top.y, RiverCourse.WaterTop) - q.foot.y) * 0.8f < clear) n++;
            }
            return n;
        }

        static Vector3 UpCamEye()
        {
            Vector3 fw = RiverCourse.Tangent(RiverCourse.DropAt), rt = new Vector3(fw.z, 0f, -fw.x);
            Vector3 eye = RiverCourse.DropPoint; eye.y = RiverCourse.WaterTop - RiverLight.Static("fall.sink")[0] - RiverLight.Static("fall.up_down")[0];
            eye = eye - fw * RiverLight.Static("fall.up_back")[0] + rt * RiverLight.Static("fall.up_side")[0];
            eye.y = Mathf.Max(eye.y, RiverCourse.GroundHeight(eye.x, eye.z) + 0.45f);     // (§11.27: as Chapter3River.Fall holds it over the bed)
            return eye;
        }

                void CutDropGap()
        {
            if (RiverLight.Static("drop.gap")[0] < 0.5f) return;
            float gr = RiverLight.Static("drop.gap_r")[0], irr = RiverLight.Static("drop.gap_irreg")[0];
            float reach = RiverLight.Static("drop.gap_reach")[0], minZ = RiverLight.Static("drop.gap_min_z")[0];
            Vector3 c = RiverCourse.DropPoint;
            bool Inside(Vector3 p, float r)
            {
                if (p.y < RiverCourse.WaterY + minZ) return false;
                Vector2 d = new Vector2(p.x - c.x, p.z - c.z);
                float a = Mathf.Atan2(d.y, d.x);
                float edge = gr * (1f + irr * (Mathf.PerlinNoise(Mathf.Cos(a) * 1.3f + 5f, Mathf.Sin(a) * 1.3f + 5f) - 0.5f) * 2f);
                return d.magnitude + r * reach < edge;
            }
            void Collapse(int si) { if (si >= 0 && si < stems.Count) { var st = stems[si]; st.top = st.foot; stems[si] = st; } }
            int nl = 0, nh = 0;
            for (int i = leaves.Count - 1; i >= 0; i--)
                if (leaves[i].mat != MPad && Inside(leaves[i].pos, leaves[i].radius)) { Collapse(leaves[i].stem); leaves.RemoveAt(i); nl++; }
            for (int i = heads.Count - 1; i >= 0; i--)
            {
                var st = stems[heads[i].stem];
                if (Inside(st.top, 0.4f)) { Collapse(heads[i].stem); heads.RemoveAt(i); nh++; }
            }
            // (§11.17) the pads lying on the water right over where he hangs: from below they fill the bright opening with
            // lit-through green (the reference and the Blender frame: open bright water there, pads round its edge)
            float padR = RiverLight.Static("drop.gap_pad_r")[0];
            int np = 0, npStems = 0;
            if (padR > 0f)
                for (int i = leaves.Count - 1; i >= 0; i--)
                {
                    // the pads, and the low leaves the roof's cut leaves alone (under drop.gap_min_z)
                    if (leaves[i].mat != MPad && leaves[i].pos.y >= RiverCourse.WaterY + minZ) continue;
                    Vector2 d = new Vector2(leaves[i].pos.x - c.x, leaves[i].pos.z - c.z);
                    if (d.magnitude - leaves[i].radius * 0.5f < padR)
                    {
                        Collapse(leaves[i].stem);
                        // (§11.27) the pool's pads are not tied to their stems by index (stem -1): the stem under it goes too
                        if (leaves[i].stem < 0 && leaves[i].mat == MPad && poolStemFrom >= 0)
                            for (int s = poolStemFrom; s < stems.Count; s++)
                                if ((stems[s].top + Vector3.up * 0.03f - leaves[i].pos).sqrMagnitude < 0.01f) { Collapse(s); npStems++; }
                        leaves.RemoveAt(i); np++;
                    }
                }
            // (§11.18) the great high leaves (the lid, MTall, 8–11 m over the water, up to 5.5 m across): one whose middle is just outside the
            // ragged circle still spread over the opening, and from under the water, through the bright top, it was the big lit leaf in the
            // middle of the look-up picture. Every MTall leaf whose middle is within drop.gap_tall_r of the drop point goes, with its stem
            float tallR = RiverLight.Static("drop.gap_tall_r")[0];
            int nt = 0;
            if (tallR > 0f)
                for (int i = leaves.Count - 1; i >= 0; i--)
                {
                    if (leaves[i].mat != MTall) continue;
                    Vector2 d = new Vector2(leaves[i].pos.x - c.x, leaves[i].pos.z - c.z);
                    if (d.magnitude < tallR) { Collapse(leaves[i].stem); leaves.RemoveAt(i); nt++; }
                }
            Debug.Log($"[Lulu] RiverLife: the drop gap at {c} (r {gr} m): {nl} leaves, {nh} heads, {np} pads ({npStems} pool stems with them), {nt} great high leaves taken out");
        }

        // (J11) where the roof starts to open, where it is fully open; where the low growth starts to thin (the end is RiverCourse.EndZ)
        public float endRoofZ0 = 930f, endRoofZ1 = 990f, endLowZ0 = 974f;

        /// <summary>(J11, Roma 2026-11-25: the river ends at the rowing stretch and the gorge follows) The layout is still
        /// laid to the old pool, so that the random sequence, and with it every leaf of the rowing stretch, stays as it
        /// was; here, after it, the high leaves thin out from endRoofZ0 to endRoofZ1 (the gorge is seen from the boat
        /// before it gets there), the low ones from endLowZ0, and nothing is left past the river's end. Which leaf goes
        /// is a hash of its place: no random number is used.</summary>
        void CutRiverEnd()
        {
            float end = RiverCourse.EndZ - 2f;
            bool Goes(Vector3 p, bool high)
            {
                if (p.z >= end) return true;
                float k = high ? Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(endRoofZ0, endRoofZ1, p.z))
                               : Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(endLowZ0, end, p.z));
                if (k <= 0f) return false;
                float h = Mathf.Sin(p.x * 12.9898f + p.z * 78.233f) * 43758.5453f;
                return h - Mathf.Floor(h) < k;
            }
            void Collapse(int si) { if (si >= 0 && si < stems.Count) { var st = stems[si]; st.top = st.foot; stems[si] = st; } }
            int nl = 0, nh = 0, ns = 0;
            for (int i = leaves.Count - 1; i >= 0; i--)
                if (Goes(leaves[i].pos, leaves[i].pos.y > RiverCourse.WaterY + 3.4f)) { Collapse(leaves[i].stem); leaves.RemoveAt(i); nl++; }
            for (int i = heads.Count - 1; i >= 0; i--)
                if (Goes(stems[heads[i].stem].top, false)) { Collapse(heads[i].stem); heads.RemoveAt(i); nh++; }
            // stems nothing is tied to (the pool's, the cattails' roots) past the end
            for (int i = 0; i < stems.Count; i++)
                if (stems[i].foot.z >= end && stems[i].top != stems[i].foot) { Collapse(i); ns++; }
            bool Past(Matrix4x4 m) => m.m23 >= end;
            foreach (var l in mossLists) l.RemoveAll(Past);
            foreach (var l in grassLists) l.RemoveAll(Past);
            foreach (var l in stoneLists) l.RemoveAll(Past);
            weeds.RemoveAll(w => w.pos.z >= end);
            Debug.Log($"[Lulu] RiverLife: the river's end at {RiverCourse.EndZ}: {nl} leaves, {nh} heads, {ns} loose stems taken out");
        }

        /// <summary>scene_layers.standing_leaf(): a leaf at `height` over the water, `out` metres past the shore line,
        /// on a stem from the ground, its face turned to the stream and to the way the boat comes from.</summary>
        void StandingLeaf(System.Random rnd, float z, int side, LayerDef L)
        {
            float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            float height = R(L.hA, L.hB), radius = R(L.rA, L.rB);
            Vector3 t = RiverCourse.Tangent(z), right = new Vector3(t.z, 0f, -t.x);
            Vector3 foot = RiverCourse.Edge(z, side, -R(L.offA, L.offB));
            // the land under the far rows rises: the leaves rise with it (most of it)
            float landUp = Mathf.Max(0f, RiverCourse.GroundHeight(foot.x, foot.z) - RiverCourse.WaterY) * 0.7f;
            Vector3 off = new Vector3(R(-1f, 1f), 0f, R(-1f, 1f)) * 0.5f * height * 0.25f;
            Vector3 top = new Vector3(foot.x, RiverCourse.WaterY + height + landUp, foot.z) + off;
            float tiltA = L.tilt * R(0.5f, 1.2f);
            // the boat's lane stays open: a leaf below the roof's height does not hang into the middle of the stream.
            // (2026-11-14, the 5.5 m river: also a higher leaf whose tipped disc dips to the camera's height, ~2.2 m over
            // the water, 5 m behind the boat: those put the camera inside a leaf for whole seconds)
            float lowest = height + landUp - radius * Mathf.Sin(tiltA);
            if (height < 3.4f || lowest < laneClearHeight)
            {
                float acr = RiverCourse.Across(top);
                float need = height < 3.4f ? radius * 0.9f + 1.9f : radius * Mathf.Cos(tiltA) * 0.95f + 1.4f;
                if (Mathf.Abs(acr) < need)
                {
                    Vector3 push = right * ((need - Mathf.Abs(acr)) * Mathf.Sign(acr == 0f ? side : acr));
                    top += push; foot += push;
                }
            }
            foot.y = Ground(foot) - 0.3f;
            if (height < 3.6f && NearSourceR(top, radius)) return;
            // its face turns to the stream and back towards the boat (Blender: atan2(-6, centre_x - x) +- 0.7 rad)
            Vector3 toStream = new Vector3(RiverCourse.CenterX(top.z) - top.x, 0f, 0f);
            Vector3 face = (toStream + (-t) * 6f).normalized;
            face = Quaternion.Euler(0f, R(-0.7f, 0.7f) * Mathf.Rad2Deg, 0f) * face;
            // (§10) the far wall turned part of the way to face back up the stream, where the camera comes from (Blender
            // LEAF_FAR_FACE): facing straight across, an upright far leaf is seen edge on, a row of thin spires
            if (L.mat == MFar && farFace > 0f) face = Vector3.Slerp(face, -t, farFace);
            if (rnd.NextDouble() < L.old)
            {
                // an old leaf: gone ochre, shut, hanging from its navel
                leaves.Add(new Leaf { pos = top, rot = Tipped(face, R(0.1f, 0.5f), R(0f, 360f)), radius = radius * R(0.5f, 0.8f), mesh = 5, mat = MOld, phase = R(0f, 6.28f), stem = stems.Count });
                stems.Add(new Stem { foot = foot, top = top, width = L.stemW * 0.8f, mat = 2 });
                return;
            }
            AddLeaf(rnd, top, radius, face, tiltA, L.mat, L.mat == MMid || L.mat == MTall);
            stems.Add(new Stem { foot = foot, top = top + Vector3.down * 0.04f, width = L.stemW * (0.7f + radius * 0.25f), mat = 0 });
        }

        void AddLeaf(System.Random rnd, Vector3 at, float radius, Vector3 face, float tilt, int mat, bool shadow)
        {
            int mesh = rnd.Next(Mathf.Max(discCount, 1));
            float spin = (float)rnd.NextDouble() * 360f;
            // (every caller adds the leaf's stem right after it: that stem's index is the one the stem list has next)
            leaves.Add(new Leaf { pos = at, rot = Tipped(face, tilt, spin), radius = radius, mesh = mesh, mat = mat, phase = (float)rnd.NextDouble() * 6.28f, stem = stems.Count });
        }

        /// <summary>A leaf's turn: its upper face (+Y) tipped `tilt` radians towards the horizontal direction `face`,
        /// after a spin about its own axis.</summary>
        static Quaternion Tipped(Vector3 face, float tilt, float spinDeg)
        {
            face.y = 0f;
            if (face.sqrMagnitude < 1e-6f) face = Vector3.forward;
            face.Normalize();
            Vector3 up = Vector3.up * Mathf.Cos(tilt) + face * Mathf.Sin(tilt);
            return Quaternion.FromToRotation(Vector3.up, up) * Quaternion.Euler(0f, spinDeg, 0f);
        }

        /// <summary>A flower, bud or seed head on its own S-shaped stem (scene_layers.flower() / seed_head(), with the
        /// generated heads: FLOWER_SCALE 1.15, BUD_SCALE 1.2, SEED_SCALE 1.4).</summary>
        void AddHead(System.Random rnd, int kind, Vector3 at, float height, float size)
        {
            float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);
            if (headMesh[kind] == null) return;
            Vector3 foot = at; foot.y = Ground(at) - 0.3f;
            Vector3 top = new Vector3(at.x + R(-0.3f, 0.3f), RiverCourse.WaterY + height, at.z + R(-0.3f, 0.3f));
            // leaning a little, more or less up, a little towards the stream
            Vector3 toStream = new Vector3(RiverCourse.CenterX(top.z) - top.x, 0f, 0f).normalized;
            Vector3 up = (Vector3.up + new Vector3(R(-0.18f, 0.18f), 0f, R(-0.18f, 0.18f)) + toStream * 0.12f).normalized;
            float scale = kind == KFlower ? size * 1.5f * 1.15f                                  // width across the petals, metres
                        : kind == KBud ? size * 1.1f * 1.2f / headHeight[KBud]                   // its height
                        : size * 2f * 1.4f / 0.91f;                                              // the pod's top, metres (asset 0.91 across)
            if (kind == KSeed) up = Vector3.up;
            // the boat's lane (and the camera's, 5 m behind it) stays open: a head below the roof does not stand over
            // the middle of the narrow stream (2026-11-14: in the 5.5 m river a flower filled the camera's view)
            float half = (kind == KFlower ? size * 1.5f * 1.15f : 0.5f) * 0.5f;
            float acr = RiverCourse.Across(top);
            if (height < 3.4f && Mathf.Abs(acr) < half + 1.3f)
            {
                Vector3 tn = RiverCourse.Tangent(top.z), rt = new Vector3(tn.z, 0f, -tn.x);
                Vector3 push = rt * ((half + 1.3f - Mathf.Abs(acr)) * (acr < 0f ? -1f : 1f));
                top += push; foot += push;
            }
            if (NearSource(top)) return;
            stems.Add(new Stem { foot = foot, top = top, width = kind == KSeed ? 0.03f : 0.03f + size * 0.015f, mat = 1 });
            heads.Add(new Head { kind = kind, stem = stems.Count - 1, up = up, turn = R(0f, 360f), scale = scale });
        }

        // ---------------------------------------------------------------- every frame
        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            var cam = Camera.main; float cz = cam != null ? cam.transform.position.z : 0f;
            if (!float.IsNaN(DrawPinZ)) cz = DrawPinZ;         // (Eva 2026-11-24, the river fall: see DrawPinZ)
            float zLo = cz - drawBehind, zHi = cz + drawAhead;

            Shader.SetGlobalFloat(LeafSwayId, painted && !perfOld ? 1f : 0f);
            Shader.SetGlobalFloat(WindBendId, windBend);
            Shader.SetGlobalFloat(LuluTimeId, t);
            Shader.SetGlobalFloat(CheapFromId, perfOld ? 0f : perfCheapFrom);
            UpdateHeroes();
            HideDog();
            UpdateDarks();
            UpdateNear();
            if (painted && !perfOld) FastDraw(cz, t);
            if (painted && perfOld)
            {
                foreach (var list in leafLists) list.Clear();
                for (int i = 0; i < leaves.Count; i++)
                {
                    var l = leaves[i];
                    if (l.pos.z < zLo || l.pos.z > zHi) continue;
                    // the roof breathes a little, all one way (STYLE §5); bends with the wind (J05)
                    float sway = Mathf.Sin(t * 0.6f + l.pos.z * 0.11f + l.pos.x * 0.07f + l.phase * 0.3f) * swayDegrees + windBend * 10f;
                    Quaternion rot = l.mat == MPad ? l.rot : Quaternion.Euler(sway, 0f, sway * 0.4f) * l.rot;
                    Matrix4x4 root = l.mesh < 4 ? discRoot[l.mesh] : l.mesh == 4 ? padRoot : oldRoot;
                    leafLists[l.mesh * MatCount + l.mat].Add(Matrix4x4.TRS(l.pos, rot, Vector3.one * l.radius) * root);
                }
                for (int s = 0; s < MatCount * 6; s++)
                {
                    int mesh = s / MatCount, mat = s % MatCount;
                    Mesh m = mesh < 4 ? discMesh[mesh] : mesh == 4 ? padMesh : oldMesh;
                    Draw(m, leafMatsNear[mat], leafLists[s], leafShadows && (mat == MMid || mat == MTall));
                }

                // stems (and the flowers on theirs, which bow in the wind together, J05, and ripple as fireflies pass)
                foreach (var list in stemLists) list.Clear();
                foreach (var list in headLists) list.Clear();
                if (bentTop == null || bentTop.Length != stems.Count) { bentTop = new Vector3[stems.Count]; bentFrame = new int[stems.Count]; }
                int frame = Time.frameCount;
                for (int h = 0; h < heads.Count; h++)
                {
                    var hd = heads[h];
                    var st = stems[hd.stem];
                    if (st.foot.z < zLo || st.foot.z > zHi) continue;
                    float sway = Mathf.Sin(t * 0.9f + st.foot.z * 0.2f) * 4f;
                    float bendDeg = windBend * 55f + Mathf.Sin(t * 6f + h) * windBend * 6f;
                    float ripple = Mathf.Exp(-Mathf.Abs(st.foot.z - rippleZ) * 0.08f) * 20f * Mathf.Sin(t * 4f - st.foot.z * 0.4f);
                    Quaternion bend = Quaternion.Euler(-(bendDeg + ripple * 0.3f) * 0.6f, 0f, sway * 0.5f * Mathf.Sign(st.foot.x - RiverCourse.CenterX(st.foot.z)));
                    Vector3 top = st.foot + bend * (st.top - st.foot);
                    bentTop[hd.stem] = top; bentFrame[hd.stem] = frame;
                    Quaternion rot = bend * Quaternion.FromToRotation(Vector3.up, hd.up) * Quaternion.Euler(0f, hd.turn, 0f);
                    headLists[hd.kind].Add(Matrix4x4.TRS(top, rot, Vector3.one * hd.scale) * headRoot[hd.kind]);
                }
                for (int i = 0; i < stems.Count; i++)
                {
                    var st = stems[i];
                    if (st.foot.z < zLo || st.foot.z > zHi) continue;
                    Vector3 top = bentFrame[i] == frame ? bentTop[i] : st.top;
                    Vector3 span = top - st.foot;
                    float len = span.magnitude;
                    if (len < 0.05f) continue;
                    stemLists[st.mat].Add(Matrix4x4.TRS(st.foot, Quaternion.FromToRotation(Vector3.up, span / len), new Vector3(st.width, len, st.width)) * stemRoot);
                }
                for (int k = 0; k < 3; k++) Draw(stemMesh, stemMatsNear[k], stemLists[k]);
                for (int k = 0; k < 3; k++) Draw(headMesh[k], headMatsNear[k], headLists[k]);
            }

            for (int v = 0; v < 2; v++)
            {
                if (hasMoss) DrawNear(mossMesh[v], mossMat, mossLists[v], cz, 170f);
                if (hasGrass) DrawNear(grassMesh[v], grassMat, grassLists[v], cz, 110f);
            }
            if (hasStone) for (int v = 0; v < 3; v++) DrawNear(stoneMesh[v], stoneMat, stoneLists[v], cz, 80f, true);

            if (hasWeed)
            {
                foreach (var list in weedLists) list.Clear();
                for (int i = 0; i < weeds.Count; i++)
                {
                    var w = weeds[i];
                    if (Mathf.Abs(w.pos.z - cz) > 60f) continue;
                    float rock = Mathf.Sin(t * 0.8f - w.pos.z * 0.35f + w.pos.x * 0.2f);
                    Quaternion rot = Quaternion.Euler(4f + rock * 7f, w.yaw + rock * 5f, Mathf.Sin(t * 0.55f + i) * 4f);
                    weedLists[w.v].Add(Matrix4x4.TRS(w.pos, rot, w.scale) * weedRoot[w.v]);
                }
                for (int v = 0; v < 3; v++) Draw(weedMesh[v], weedMat, weedLists[v]);
            }

            if (hasFish)
            {
                if (boat == null) boat = FindFirstObjectByType<Boat>();
                Vector3 bp = boat != null ? boat.transform.position : new Vector3(0f, -999f, -9999f);
                foreach (var list in fishLists) list.Clear();
                var gfx = Groove.Fx;
                float fishAmp = GrooveFluid.Amp(gfx.fish.scene);
                var rlx = RiverLight.Current;
                float faceK = rlx != null ? rlx.F("fish.face") : 0f;
                float waterTop = RiverCourse.WaterY + 0.05f;
                for (int s = 0; s < schools.Length; s++)
                {
                    var sch = schools[s];
                    if (Mathf.Abs(sch.z - cz) > 75f) continue;
                    Vector3 tan = RiverCourse.Tangent(sch.z), right = new Vector3(tan.z, 0f, -tan.x);
                    float room = Mathf.Max(RiverCourse.HalfWidth(sch.z) - 0.8f, 1f);
                    Vector3 home = RiverCourse.Center(sch.z) + right * (sch.across * room);
                    // (Sound Garden, fluid: GrooveFx.fish) woken by the leaping fish, a school swims on the beat: a push, then a glide
                    float surgeT = 0f;
                    if (realFish && fishAmp > 0f)
                    {
                        float aw = GrooveFluid.AwakeSlot(gfx.fish.slot, home) * fishAmp;
                        if (aw > 0f)
                        {
                            float bps = Mathf.Max(0.25f, gfx.fish.beatsPerSurge);
                            double sp = Groove.Beats / bps + sch.phase * 0.159f;
                            float phi = (float)(sp - System.Math.Floor(sp));
                            float ease = 1f - (1f - phi) * (1f - phi) * (1f - phi);
                            surgeT = aw * gfx.fish.surge * bps * Groove.BeatSeconds * (ease - phi);
                        }
                    }
                    for (int k = sch.first; k < sch.first + sch.count; k++)
                    {
                        var f = swimmers[k];
                        // (11.10) a stray stops now and then: its time runs as t - pause sin(w t)/w (it stands still where pause is 1)
                        float tt = sch.pause > 0f ? t - sch.pause * Mathf.Sin(t * 0.35f + sch.phase) / 0.35f : t;
                        tt += surgeT;
                        float ph = realFish ? sch.phase + tt * kindSpeed[sch.tone & 3] * sch.speed * 4f / Mathf.Max(sch.along, 1f)
                                            : sch.phase + (t - f.off.z) * sch.speed * 4f / Mathf.Max(sch.along, 1f);
                        float ca = Mathf.Cos(ph), sa = Mathf.Sin(ph), cb = Mathf.Cos(ph * sch.ratio + 1.3f), sb = Mathf.Sin(ph * sch.ratio + 1.3f);
                        Vector3 p = home + tan * (sa * sch.along) + right * (sb * sch.wide * room);
                        Vector3 heading = tan * (ca * sch.along) + right * (cb * sch.ratio * sch.wide * room);
                        if (sch.speed < 0f) heading = -heading;
                        if (heading.sqrMagnitude < 1e-4f) heading = tan;
                        heading.Normalize();
                        Vector3 side = new Vector3(heading.z, 0f, -heading.x);
                        if (realFish)
                        {
                            // (§11.8) its place in the formation, and a little drift of its own in it
                            p += heading * (f.off.z + Mathf.Sin(t * 0.9f + k * 2.3f) * 0.08f) + side * (f.off.x + Mathf.Sin(t * 0.7f + k * 1.9f) * 0.06f);
                            heading = Quaternion.Euler(0f, Mathf.Sin(t * 0.8f + k * 1.3f) * 6f, 0f) * heading;
                        }
                        else p += side * (f.off.x + Mathf.Sin(t * 0.7f + k * 1.9f) * 0.06f);
                        Vector2 away = new Vector2(p.x - bp.x, p.z - bp.z);
                        float dist = away.magnitude;
                        float avoid = realFish ? fishAvoid : 2.2f;
                        if (dist < avoid) { away = dist > 0.01f ? away / dist : Vector2.right; p += new Vector3(away.x, 0f, away.y) * (avoid - dist) * 0.8f; }
                        float bed = RiverCourse.GroundHeight(p.x, p.z);
                        if (realFish)
                        {
                            // (§11.8) under the surface, each at its own depth, never in the bed; head along its way, a little nose up
                            // or down as it rises and sinks
                            // (11.9) its school's band of its depth layer, and a little of its own
                            float want = Mathf.Lerp(sch.depthLo, sch.depthHi, f.depth) + (f.depth - 0.5f) * 2f * fishDepthJitter + f.size * 0.2f;
                            float y = Mathf.Max(waterTop - want, bed + f.size * 0.3f);
                            if (y > waterTop - f.size * 0.12f) continue;           // too shallow for this fish here
                            p.y = y;
                            float pitch = Mathf.Sin(t * 0.4f + k * 1.7f) * 5f;
                            fishLists[sch.tone & 3].Add(Matrix4x4.TRS(p, Quaternion.LookRotation(heading) * Quaternion.Euler(pitch, faceK, 0f), Vector3.one * f.size) * gfRoot[sch.tone & 3]);
                            continue;
                        }
                        if (RiverCourse.WaterY - bed < 0.3f) continue;
                        // just under the surface: they are drawn over the painted water (fish_* materials, queue 3001)
                        p.y = RiverCourse.WaterY - 0.03f - f.depth * 0.08f;
                        float wag = Mathf.Sin(t * (7f / f.size + 2f) + k * 2.3f) * 10f;
                        fishLists[sch.tone].Add(Matrix4x4.TRS(p, Quaternion.LookRotation(heading) * Quaternion.Euler(0f, wag, 0f), Vector3.one * f.size) * fishRoot);
                    }
                }
                // (on the Water layer: they lie on the surface and are not in its reflection)
                if (realFish) { for (int k = 0; k < 4; k++) if (gfMesh[k] != null) Draw(gfMesh[k], gfMats[k], fishLists[k], false, RiverReflection.HiddenLayer); }
                else for (int k = 0; k < fishLists.Length; k++) Draw(fishMesh, fishMats[k], fishLists[k], false, RiverReflection.HiddenLayer);
            }
            if (hasShaft && Game.I != null && Game.I.timeOfDay != null && Game.I.timeOfDay.sun != null)
            {
                Quaternion lean = Quaternion.FromToRotation(Vector3.up, -Game.I.timeOfDay.sun.transform.forward);
                d.Clear();
                for (int i = 0; i < shaftFeet.Count; i++)
                {
                    Vector4 f = shaftFeet[i];
                    if (Mathf.Abs(f.z - cz) > 120f) continue;
                    d.Add(Matrix4x4.TRS(new Vector3(f.x, f.y, f.z), lean, new Vector3(f.w, 15f / 12f, f.w)) * shaftRoot);
                }
                Draw(shaftMesh, shaftMat, d);
            }

            // tell the sky how much roof is overhead (TimeOfDay: the air, the sky and the brush under the lotus)
            if (Game.I != null && Game.I.timeOfDay != null)
            {
                float under = RiverCourse.Canopy(cz) * Mathf.InverseLerp(464f, 486f, cz);
                Game.I.timeOfDay.underCanopy = Mathf.MoveTowards(Game.I.timeOfDay.underCanopy, under, dt * 0.5f);
            }
            // the river's paint undoes the tonemapper: no bloom on it (PostFX.riverPaint), from the dock to the pool
            if (PostFX.I != null) PostFX.I.riverPaint = painted ? Mathf.InverseLerp(462f, 478f, cz) * (1f - Mathf.InverseLerp(RiverCourse.EndZ - 4f, RiverCourse.EndZ + 6f, cz)) : 0f;

            foreach (var list in sphereLists) list.Clear();
            for (int i = 0; i < spheres.Length && risingSpheres; i++)
            {
                spheres[i].y += sphereSpeed[i] * dt;
                float ceiling = Mathf.Lerp(RiverCourse.BankY + 40f, RiverCourse.WaterY + 7.5f, RiverCourse.Canopy(spheres[i].z));
                if (spheres[i].y > ceiling) spheres[i].y = RiverCourse.WaterY + 0.2f;
                if (Mathf.Abs(spheres[i].z - cz) > 260f) continue;
                float life = Mathf.Min(Mathf.InverseLerp(RiverCourse.WaterY + 0.2f, RiverCourse.WaterY + 1.6f, spheres[i].y), Mathf.InverseLerp(ceiling, ceiling - 1.5f, spheres[i].y));
                float s = sphereSize[i] * Mathf.SmoothStep(0f, 1f, life);
                if (s < 0.02f) continue;
                Vector3 p = spheres[i] + new Vector3(Mathf.Sin(t * 0.3f + i) * 0.35f, 0f, Mathf.Cos(t * 0.23f + i * 1.7f) * 0.35f);
                sphereLists[i % sphereLists.Length].Add(Matrix4x4.TRS(p, Quaternion.identity, Vector3.one * s));
            }
            for (int k = 0; k < sphereLists.Length; k++) Draw(sphere, sphereMats[k], sphereLists[k]);

            a.Clear();
            for (int i = 0; i < fish.Length; i++)
            {
                fish[i].z += (1.2f + (i % 7) * 0.2f) * dt;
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

        // ---------------------------------------------------------------- the fast path (stage 3a: the frame rate)
        // Every leaf and every stem that does not move with a flower is fixed: its matrix is made once, into buckets of
        // BucketLength metres along the river, each with its own bounds (so whole buckets are culled off screen and out
        // of the shadow cascades). The breathing and the wind are in the leaf shader (LRSway). Only the buckets near the
        // camera use the near-fade copies of the materials (their clip() turns off early depth rejection); only buckets
        // within shadowRange cast shadows. The flowers, buds and seed heads (and their stems) stay on the per-frame path:
        // they bow in the wind (J05) and ripple when the fireflies pass.
        public const float BucketLength = 8f;
        /// <summary>(Eva 2026-11-24) While set (not NaN), the buckets' near-fade materials, shadows and draw range are chosen round
        /// this z instead of the camera's: Chapter3River's fall, so nothing switches on in steps as the camera comes down.</summary>
        public static float DrawPinZ = float.NaN;
        [Header("Fast path (stage 3a)")]
        [Tooltip("Buckets this near the camera (metres along the river, behind / ahead) use the near-fade materials.")]
        public float nearBehind = 7f, nearAhead = 12f;
        [Tooltip("Only buckets within this many metres of the camera cast shadows (MID and TALL leaves).")]
        public float shadowRange = 35f;
        [Tooltip("Metres from the eye beyond which a leaf takes its cheap path (no wash, no lumps; 0 = never).")]
        public float cheapFrom = 30f;      // (measured: 45 m gains nothing, 25 m +13 fps; Logs/previews/port/stage3a_fps.md)
        [Tooltip("Ripples where stems stand in the water (share of them), and lone ones on open water per bucket.")]
        // (Blender 0.8, but most of its stems stand on the mud; here nearly all stand in the water, so 0.8 crowded it)
        [Range(0, 1)] public float rippleStemShare = 0.45f;
        public int ripplesOpenPerBucket = 1;
        [Tooltip("Ripples are drawn this far ahead of the camera, metres along the river.")]
        public float rippleAhead = 60f;

        class Bucket
        {
            public float z0, z1; public Bounds bounds; public bool any;
            public Matrix4x4[][] leaf = new Matrix4x4[6 * MatCount][];
            public Matrix4x4[][] stem = new Matrix4x4[3][];
            public Matrix4x4[] ripples;
        }
        Bucket[] buckets;
        readonly bool[] realCast = new bool[MatCount];      // (§11) which leaf layers cast in the real light
        Material[] leafMatsNear = new Material[MatCount], stemMatsNear = new Material[3], headMatsNear = new Material[3];
        Material rippleMat, wakeMat; Mesh quad;
        readonly List<Matrix4x4> oarRings = new List<Matrix4x4>(16);
        float wakeBase = -1f;
        float nextOarRing;

        // test only (like -chapter): parts of the fast path switched off, to measure them (Logs/previews/port/stage3a_fps.md)
        public static bool perfOld;
        static bool perfClipAll, perfNoBuckets;
        static string perfShadows = "near";
        static float perfCheapFrom = -1f;
        static readonly int LeafSwayId = Shader.PropertyToID("_LuluLeafSway"), WindBendId = Shader.PropertyToID("_LuluWindBend"),
            LuluTimeId = Shader.PropertyToID("_LuluTime"), CheapFromId = Shader.PropertyToID("_LuluLeafCheapFrom");

        static string ArgOf(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        void ReadPerfArgs()
        {
            perfOld = ArgOf("-perf-path") == "old";
            perfClipAll = ArgOf("-perf-nearfade") == "all";
            perfShadows = ArgOf("-perf-shadows") ?? "near";
            perfNoBuckets = ArgOf("-perf-cull") == "off";
            perfCheapFrom = float.TryParse(ArgOf("-perf-cheapfrom") ?? "", System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out float cf) ? cf : cheapFrom;
            if (perfOld) perfShadows = ArgOf("-perf-shadows") ?? "all";
            if (ArgOf("-perf-untangle") == "off") untangle = false;      // (§9: the layout without the untangling, to compare)
        }

        static Material NearCopy(Material m)
        {
            if (m == null) return null;
            var c = new Material(m) { enableInstancing = true, name = m.name + "_near" };
            c.EnableKeyword("_NEARFADE_ON");
            return c;
        }

        static Mesh MakeQuad()
        {
            var m = new Mesh { name = "ripple_quad" };
            m.vertices = new[] { new Vector3(-0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, -0.5f), new Vector3(0.5f, 0f, 0.5f), new Vector3(-0.5f, 0f, 0.5f) };
            m.uv = new[] { new Vector2(-1f, -1f), new Vector2(1f, -1f), new Vector2(1f, 1f), new Vector2(-1f, 1f) };
            m.triangles = new[] { 0, 2, 1, 0, 3, 2 };
            m.RecalculateBounds();
            m.bounds = new Bounds(Vector3.zero, new Vector3(1f, 0.1f, 1f));
            return m;
        }

        void BuildBuckets()
        {
            int n = Mathf.CeilToInt((z1 + 30f - 460f) / BucketLength) + 1;
            buckets = new Bucket[n];
            var lists = new List<Matrix4x4>[n, 6 * MatCount];
            var stemL = new List<Matrix4x4>[n, 3];
            var ripL = new List<Matrix4x4>[n];
            var mins = new Vector3[n]; var maxs = new Vector3[n];
            for (int b = 0; b < n; b++) { mins[b] = Vector3.one * 1e9f; maxs[b] = Vector3.one * -1e9f; ripL[b] = new List<Matrix4x4>(); }
            int Index(float z) => Mathf.Clamp(Mathf.FloorToInt((z - 460f) / BucketLength), 0, n - 1);
            void Grow(int b, Vector3 p, float r) { mins[b] = Vector3.Min(mins[b], p - Vector3.one * r); maxs[b] = Vector3.Max(maxs[b], p + Vector3.one * r); }
            foreach (var l in leaves)
            {
                int b = Index(l.pos.z), s = l.mesh * MatCount + l.mat;
                (lists[b, s] ??= new List<Matrix4x4>()).Add(Matrix4x4.TRS(l.pos, l.rot, Vector3.one * l.radius) * (l.mesh < 4 ? discRoot[l.mesh] : l.mesh == 4 ? padRoot : oldRoot));
                Grow(b, l.pos, l.radius + 0.5f);
            }
            var headStem = new HashSet<int>();
            foreach (var h in heads) headStem.Add(h.stem);
            var rr = new System.Random(7331);
            for (int i = 0; i < stems.Count; i++)
            {
                var st = stems[i];
                // the ripple where it stands in the water (any stem, flowers' too: the foot does not move)
                if (st.foot.y < RiverCourse.WaterY && st.top.y > RiverCourse.WaterY && rr.NextDouble() < rippleStemShare)
                {
                    float k = (RiverCourse.WaterY - st.foot.y) / Mathf.Max(st.top.y - st.foot.y, 0.01f);
                    Vector3 at = Vector3.Lerp(st.foot, st.top, k);
                    if (RiverCourse.GroundHeight(at.x, at.z) < RiverCourse.WaterY - 0.03f)
                    {
                        float r0 = 0.09f + 2.5f * st.width;                       // RIPPLE_STEM_R
                        float diameter = 2f * r0 * (1f + 0.65f * 2f) * (1f + 1.3f) + 0.1f;
                        at.y = RiverCourse.WaterY + 0.012f;
                        ripL[Index(at.z)].Add(Matrix4x4.TRS(at, Quaternion.Euler(0f, (float)rr.NextDouble() * 360f, 0f), new Vector3(diameter, (float)rr.NextDouble() * 3.2f, diameter)));
                    }
                }
                if (headStem.Contains(i)) continue;
                Vector3 span = st.top - st.foot;
                float len = span.magnitude;
                if (len < 0.05f) continue;
                int b = Index(st.foot.z);
                (stemL[b, st.mat] ??= new List<Matrix4x4>()).Add(Matrix4x4.TRS(st.foot, Quaternion.FromToRotation(Vector3.up, span / len), new Vector3(st.width, len, st.width)) * stemRoot);
                Grow(b, st.foot, 0.3f); Grow(b, st.top, 0.3f + len * 0.1f);
            }
            // a few lone ripples on the open water (as if something just fell)
            for (int b = 0; b < n; b++)
                for (int k = 0; k < ripplesOpenPerBucket; k++)
                {
                    float z = 460f + (b + (float)rr.NextDouble()) * BucketLength;
                    if (z < 478f || z > RiverCourse.PoolZ) continue;
                    Vector3 at = RiverCourse.At(z, (float)rr.NextDouble() * 1.6f - 0.8f);
                    at.y = RiverCourse.WaterY + 0.012f;
                    float d = (0.2f + (float)rr.NextDouble() * 0.25f) * 2f * (1f + 0.65f * 2f) * (1f + 1.3f);
                    ripL[b].Add(Matrix4x4.TRS(at, Quaternion.Euler(0f, (float)rr.NextDouble() * 360f, 0f), new Vector3(d, (float)rr.NextDouble() * 3.2f, d)));
                }
            for (int b = 0; b < n; b++)
            {
                var bk = new Bucket { z0 = 460f + b * BucketLength, z1 = 460f + (b + 1) * BucketLength };
                for (int s = 0; s < 6 * MatCount; s++) if (lists[b, s] != null) { bk.leaf[s] = lists[b, s].ToArray(); bk.any = true; }
                for (int s = 0; s < 3; s++) if (stemL[b, s] != null) { bk.stem[s] = stemL[b, s].ToArray(); bk.any = true; }
                bk.ripples = ripL[b].ToArray();
                if (bk.any) bk.bounds = new Bounds((mins[b] + maxs[b]) * 0.5f, maxs[b] - mins[b]);
                buckets[b] = bk;
            }
        }

        void DrawArray(Mesh mesh, Material mat, Matrix4x4[] m, Bounds bounds, bool shadows)
        {
            if (m == null || m.Length == 0 || mesh == null || mat == null) return;
            var rp = new RenderParams(mat) { shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true, worldBounds = bounds };
            for (int s = 0; s < m.Length; s += 1023)
                Graphics.RenderMeshInstanced(rp, mesh, 0, m, Mathf.Min(1023, m.Length - s), s);
        }

        void FastDraw(float cz, float t)
        {
            float zLo = cz - drawBehind, zHi = cz + drawAhead;
            var big = new Bounds(new Vector3(0, 10, (z0 + z1) * 0.5f), new Vector3(240, 120, z1 - z0 + 100));
            // (§11) in the real light the leaves' shadows are the picture: which layers cast, and how far, are RiverLight's
            var rl = RiverLight.Lit > 0f ? RiverLight.Current : null;
            float range = rl != null ? rl.F("shadow.range") : shadowRange;
            if (rl != null)
            {
                realCast[MNear] = rl.F("shadow.near") > 0.5f; realCast[MLow] = rl.F("shadow.low") > 0.5f; realCast[MMid] = rl.F("shadow.mid") > 0.5f;
                realCast[MTall] = rl.F("shadow.tall") > 0.5f; realCast[MFar] = rl.F("shadow.far") > 0.5f; realCast[MPad] = rl.F("shadow.pad") > 0.5f;
                realCast[MOld] = rl.F("shadow.old") > 0.5f;
            }
            bool stemsCast = rl != null && rl.F("shadow.stems") > 0.5f;
            foreach (var bk in buckets)
            {
                if (!bk.any || bk.z1 < zLo || bk.z0 > zHi) continue;
                bool near = perfClipAll || (bk.z1 > cz - nearBehind && bk.z0 < cz + nearAhead);
                bool shadowsHere = perfShadows == "all" || (perfShadows == "near" && bk.z1 > cz - range && bk.z0 < cz + range);
                Bounds bounds = perfNoBuckets ? big : bk.bounds;
                for (int s = 0; s < 6 * MatCount; s++)
                {
                    if (bk.leaf[s] == null) continue;
                    int mesh = s / MatCount, mat = s % MatCount;
                    Mesh m = mesh < 4 ? discMesh[mesh] : mesh == 4 ? padMesh : oldMesh;
                    bool cast = rl != null ? realCast[mat] : (mat == MMid || mat == MTall);
                    DrawArray(m, near ? leafMatsNear[mat] : leafMats[mat], bk.leaf[s], bounds, leafShadows && shadowsHere && cast);
                }
                for (int s = 0; s < 3; s++) DrawArray(stemMesh, near ? stemMatsNear[s] : stemMats[s], bk.stem[s], bounds, stemsCast && shadowsHere);
                if (bk.z0 < cz + rippleAhead && bk.z1 > cz - 15f && rippleMat != null)
                    DrawArray(quad, rippleMat, bk.ripples, new Bounds(bounds.center, bounds.size + Vector3.one * 4f), false);
            }

            // the flowers, buds and seed heads and their stems: per frame (they bow in the wind, J05)
            foreach (var list in stemLists) list.Clear();
            foreach (var list in headLists) list.Clear();
            // (Sound Garden, fluid: GrooveFx.plants) woken by the frog, a flower's stem leans with the breath along the travelling
            // field and its head follows later (follow-through); the wind's own sway gives way as it wakes
            var gpl = Groove.Fx.plants;
            float plantAmp = GrooveFluid.Amp(gpl.scene);
            float yieldK = GrooveFluid.Fluid ? Mathf.Clamp01(Groove.Fx.general.windYield) : 0f;
            float fieldA = Groove.Fx.general.fieldDirDeg * Mathf.Deg2Rad;
            Vector3 fieldDir = new Vector3(Mathf.Sin(fieldA), 0f, Mathf.Cos(fieldA));
            for (int h = 0; h < heads.Count; h++)
            {
                var hd = heads[h];
                var st = stems[hd.stem];
                if (st.foot.z < zLo || st.foot.z > zHi) continue;
                float gAw = plantAmp > 0f ? GrooveFluid.AwakeSlot(gpl.slot, st.foot) : 0f;
                float windK = 1f - gAw * yieldK;
                float sway = Mathf.Sin(t * 0.9f + st.foot.z * 0.2f) * 4f;
                float bendDeg = windBend * 55f + Mathf.Sin(t * 6f + h) * windBend * 6f;
                if (gAw > 0f) { sway *= windK; bendDeg *= windK; }
                float ripple = Mathf.Exp(-Mathf.Abs(st.foot.z - rippleZ) * 0.08f) * 20f * Mathf.Sin(t * 4f - st.foot.z * 0.4f);
                Quaternion bend = Quaternion.Euler(-(bendDeg + ripple * 0.3f) * 0.6f, 0f, sway * 0.5f * Mathf.Sign(st.foot.x - RiverCourse.CenterX(st.foot.z)));
                Quaternion nod = Quaternion.identity;
                if (gAw > 0f)
                {
                    double gph = GrooveFluid.Petal.Value + GrooveFluid.FieldPhase(st.foot) - gpl.stemLag;
                    // each flower a little off the field's line (its own hash), leaning about the axis across it
                    Vector3 dir = Quaternion.Euler(0f, (Mathf.Repeat(st.foot.x * 12.9898f + st.foot.z * 78.233f, 1f) - 0.5f) * 50f, 0f) * fieldDir;
                    Vector3 axis = Vector3.Cross(Vector3.up, dir);
                    float lean = gpl.stemDeg * gAw * plantAmp;
                    bend = Quaternion.AngleAxis(lean * GrooveMath.Breath(gph), axis) * bend;
                    nod = Quaternion.AngleAxis(lean * gpl.headNod * GrooveMath.Breath(gph - gpl.headLag), axis);
                }
                Vector3 top = st.foot + bend * (st.top - st.foot);
                Quaternion rot = (gAw > 0f ? nod * bend : bend) * Quaternion.FromToRotation(Vector3.up, hd.up) * Quaternion.Euler(0f, hd.turn, 0f);
                headLists[hd.kind].Add(Matrix4x4.TRS(top, rot, Vector3.one * hd.scale) * headRoot[hd.kind]);
                Vector3 span = top - st.foot;
                float len = span.magnitude;
                if (len > 0.05f) stemLists[st.mat].Add(Matrix4x4.TRS(st.foot, Quaternion.FromToRotation(Vector3.up, span / len), new Vector3(st.width, len, st.width)) * stemRoot);
            }
            bool nearAll = perfClipAll;
            bool headsCast = rl != null && rl.F("shadow.heads") > 0.5f;
            for (int k = 0; k < 3; k++) Draw(stemMesh, nearAll ? stemMatsNear[k] : stemMats[k], stemLists[k], headsCast);
            for (int k = 0; k < 3; k++) Draw(headMesh[k], headMatsNear[k], headLists[k], headsCast);

            // the boat: a ring where an oar's blade meets the water, and the faint V it trails
            if (boat == null) boat = FindFirstObjectByType<Boat>();
            if (boat != null && rippleMat != null && !BoatMarksElsewhere)
            {
                oarRings.RemoveAll(m => t - (m.lossyScale.y - 1000f) > 3.4f);
                foreach (var oar in new[] { boat.oarLeft, boat.oarRight })
                {
                    if (oar == null) continue;
                    Vector3 blade = oar.position + oar.forward * 1.25f;          // the oar's local +z runs out to the blade
                    if (blade.y < RiverCourse.WaterY + 0.03f && t > nextOarRing && oarRings.Count < 12)
                    {
                        nextOarRing = t + 0.45f;
                        Vector3 at = new Vector3(blade.x, RiverCourse.WaterY + 0.013f, blade.z);
                        float d = 0.16f * 2f * (1f + 0.65f * 2f) * (1f + 1.3f);
                        oarRings.Add(Matrix4x4.TRS(at, Quaternion.identity, new Vector3(d, 1000f + t, d)));
                    }
                }
                if (oarRings.Count > 0)
                {
                    var arr = oarRings.ToArray();
                    DrawArray(quad, rippleMat, arr, new Bounds(boat.transform.position, Vector3.one * 12f), false);
                }
                // (§11.8, a) the wake's strength: RiverLight water.wake (x the material's own; 0 = none)
                float wakeK = RiverLight.Current != null ? RiverLight.Current.F("water.wake") : 1f;
                if (wakeMat != null && wakeBase < 0f) wakeBase = wakeMat.GetFloat("_WakeAlpha");
                if (wakeMat != null) wakeMat.SetFloat("_WakeAlpha", wakeBase * wakeK);
                if (wakeMat != null && boat.Speed > 0.2f && wakeK > 0f)
                {
                    Vector3 fwd = boat.transform.forward; fwd.y = 0f; fwd.Normalize();
                    // (Blender WAKE_LEN 5, seen from above; from the low camera behind the boat 5 m of V reached the bottom
                    // corners of the picture as long straight lines: 3 m)
                    const float len = 3f, width = 2.8f;
                    Vector3 c = boat.transform.position - fwd * (1.3f + len * 0.5f);
                    c.y = RiverCourse.WaterY + 0.011f;
                    var wm = Matrix4x4.TRS(c, Quaternion.LookRotation(-fwd), new Vector3(width, 1f, len));
                    var rp = new RenderParams(wakeMat) { shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off, worldBounds = new Bounds(c, new Vector3(8f, 1f, 8f)) };
                    Graphics.RenderMesh(rp, quad, 0, wm);
                }
            }
        }

        /// <summary>Draws the part of a fixed list that lies within `range` metres of the camera along the river.</summary>
        void DrawNear(Mesh mesh, Material mat, List<Matrix4x4> all, float cz, float range, bool shadows = false)
        {
            d.Clear();
            for (int i = 0; i < all.Count; i++)
                if (Mathf.Abs(all[i].m23 - cz) < range) d.Add(all[i]);
            Draw(mesh, mat, d, shadows);
        }

        // ---------------------------------------------------------------- leaves that do not cut through leaves (§9)
        // The Blender river clears every cut a camera sees by hand-checked moves (scene_layers.py LEAF_MOVE, made with
        // Tools/diag/leaf_fix.py). The game's layout is its own (another random sequence along RiverCourse), so here the same
        // idea runs once after the layout, with no random number: each standing leaf, in the order it was placed, is a
        // disc (navel, normal, radius x untangleRimK, a slab +- untangleBowl x radius thick); if it passes through a leaf
        // placed before it, the first of these that clears it of every earlier leaf is taken: lifted or lowered (up to
        // untangleMaxLift), turned towards the other leaf's plane (closer to parallel) with a small lift, made smaller (to
        // untangleMinScale), moved sideways (up to untangleMaxShift). Its stem's top goes with it. If none does, a leaf
        // smaller than untangleSkipBelow is left out; a bigger one stays as it is. The far wall against the far wall
        // is left alone (as in Blender: dark, far, overlapping by design).
        [Header("Leaves that do not cut through leaves (§9)")]
        [Tooltip("After the layout, move the leaves that pass through earlier ones (no random number: the layout stays).")]
        public bool untangle = true;
        [Tooltip("A cut shorter than this (metres) does not count.")]
        public float untangleMinCut = 0.08f;
        [Tooltip("Only this share of a leaf's radius counts (its rim is thin and waved).")]
        public float untangleRimK = 0.92f;
        [Tooltip("A leaf is a slab this share of its radius thick each side (its cup and waves).")]
        public float untangleBowl = 0.05f;
        [Tooltip("The most a leaf is lifted or lowered, metres.")]
        public float untangleMaxLift = 0.4f;
        [Tooltip("The most a leaf is moved sideways, metres.")]
        public float untangleMaxShift = 0.5f;
        [Tooltip("The smallest a leaf is made (share of its radius).")]
        public float untangleMinScale = 0.75f;
        [Tooltip("A leaf that cannot be cleared is left out if its radius is below this (metres); a bigger one stays.")]
        public float untangleSkipBelow = 1.2f;
        [Tooltip("Also the far wall against the far wall (off: as in Blender).")]
        public bool untangleFarWall = false;

        // the layout has no random number that changes between loads, so the untangled one is kept for the next time the
        // river is streamed in (the tower and the epilogue load it again: 0.8 s of arithmetic each time otherwise)
        static List<Leaf> untangledLeaves;
        static List<Stem> untangledStems;
        static int untangledKey;

        int LayoutKey()
        {
            unchecked
            {
                int h = leaves.Count * 7919 + stems.Count;
                for (int i = 0; i < leaves.Count; i += 97) h = h * 31 + leaves[i].pos.GetHashCode();
                return h;
            }
        }

        System.Threading.Tasks.Task<(List<Leaf>, List<Stem>)> untangleTask;
        int untangleKeyNow;

        /// <summary>The untangled layout from the cache (true), or the work started on a worker thread (false): the
        /// arithmetic is 0.7–1.1 s and the river is streamed in while the library ends (it stopped that frame for a
        /// second, run full1). Until it is done the river is drawn as laid out; then the buckets are made again.</summary>
        bool Untangle()
        {
            int key = LayoutKey();
            if (untangledLeaves != null && untangledKey == key)
            {
                leaves.Clear(); leaves.AddRange(untangledLeaves);
                stems.Clear(); stems.AddRange(untangledStems);
                Debug.Log("[Lulu] RiverLife: untangle: the layout as untangled at the first load");
                AfterUntangle();
                return true;
            }
            untangleKeyNow = key;
            var lv = new List<Leaf>(leaves); var st = new List<Stem>(stems);
            untangleTask = System.Threading.Tasks.Task.Run(() => { UntangleNow(lv, st); return (lv, st); });
            return false;
        }

        /// <summary>(§11.27) The untangle moves stems' feet (up to untangleStemFoot) after the pool's clears: the look-up camera's clear
        /// once more on the untangled layout (the same every load: the cache holds the layout before it).</summary>
        void AfterUntangle()
        {
            if (poolStemFrom < 0 || poolStemFrom > stems.Count) return;
            ClearUpCam(poolStemFrom);
            CheckUpCam("after the untangle");
        }

        /// <summary>When the worker is done: its layout in, the buckets made again, the dark map started.</summary>
        void FinishUntangle()
        {
            if (untangleTask == null || !untangleTask.IsCompleted) return;
            var task = untangleTask;
            untangleTask = null;
            if (task.IsFaulted) { Debug.LogError("[Lulu] RiverLife: untangle failed: " + task.Exception); BuildDarkMap(); return; }
            var (lv, st) = task.Result;
            leaves.Clear(); leaves.AddRange(lv);
            stems.Clear(); stems.AddRange(st);
            untangledLeaves = new List<Leaf>(lv); untangledStems = new List<Stem>(st); untangledKey = untangleKeyNow;
            AfterUntangle();
            bentTop = null;
            BuildBuckets();
            BuildDarkMap();
            DumpLayout();
        }

        /// <summary>(§10, test only) -river-dump &lt;file&gt;: the final layout (every leaf: navel, normal, radius, mesh, layer;
        /// every stem: foot, top, width) as text, for Tools/diag/game_seams.py.</summary>
        void DumpLayout()
        {
            string path = ArgOf("-river-dump");
            if (string.IsNullOrEmpty(path)) return;
            var ci = System.Globalization.CultureInfo.InvariantCulture;
            var sb = new System.Text.StringBuilder();
            for (int i = 0; i < leaves.Count; i++)
            {
                var l = leaves[i]; Vector3 n = l.rot * Vector3.up;
                sb.AppendFormat(ci, "L {0} {1} {2} {3} {4} {5} {6} {7} {8} {9} {10}\n", i, l.pos.x, l.pos.y, l.pos.z, n.x, n.y, n.z, l.radius, l.mesh, l.mat, l.stem);
            }
            for (int i = 0; i < stems.Count; i++)
            {
                var s = stems[i];
                sb.AppendFormat(ci, "S {0} {1} {2} {3} {4} {5} {6} {7}\n", i, s.foot.x, s.foot.y, s.foot.z, s.top.x, s.top.y, s.top.z, s.width);
            }
            System.IO.File.WriteAllText(path, sb.ToString());
            Debug.Log($"[Lulu] RiverLife: layout written to {path}");
        }

        // (its two lists are passed in, shadowing the fields: it runs on a worker thread on copies of them)
        void UntangleNow(List<Leaf> leaves, List<Stem> stems)
        {
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            const float Cell = 6f;
            var grid = new Dictionary<long, List<int>>();
            long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;
            var skip = new bool[leaves.Count];
            int moved = 0, skipped = 0, kept = 0, checkedN = 0;
            for (int i = 0; i < leaves.Count; i++)
            {
                var L = leaves[i];
                if (L.mesh == 4 || L.mesh == 5) continue;               // pads lie on the water; the old leaves hang shut
                checkedN++;
                int cx = Mathf.FloorToInt(L.pos.x / Cell), cz = Mathf.FloorToInt(L.pos.z / Cell);
                var near = new List<int>();
                for (int a = -2; a <= 2; a++)
                    for (int b = -2; b <= 2; b++)
                        if (grid.TryGetValue(Key(cx + a, cz + b), out var list))
                            foreach (int j in list)
                            {
                                if (!untangleFarWall && L.mat == MFar && leaves[j].mat == MFar) continue;
                                near.Add(j);
                            }
                Vector3 n0 = L.rot * Vector3.up;
                int first = FirstClash(L.pos, n0, L.radius, near, leaves);
                if (first >= 0)
                {
                    bool done = false;
                    float acr = Mathf.Abs(RiverCourse.Across(L.pos));
                    bool overLane = acr < L.radius + 1.5f;               // lowering it could put its rim in the camera's way
                    // the back rows (TALL, FAR: metres from the stream, seen small) may move twice as far
                    float reach = L.mat == MTall || L.mat == MFar ? 2f : 1f;
                    foreach (var c in UntangleCandidates(n0, leaves[first].rot * Vector3.up, reach))
                    {
                        if (c.dz < 0f && overLane) continue;
                        Vector3 p = L.pos + new Vector3(c.dx, c.dz, c.dzz);
                        Vector3 nn = c.n.sqrMagnitude > 0f ? c.n : n0;
                        float r = L.radius * c.scale;
                        // never towards the stream, never with its rim lower (a leaf nearer the camera's path fills the
                        // picture: measured, run river9/10, moving leaves freely cost ~10 fps)
                        if (Mathf.Abs(RiverCourse.Across(p)) < acr - 0.01f) continue;
                        float lowOld = L.pos.y - L.radius * Mathf.Sqrt(Mathf.Max(0f, 1f - n0.y * n0.y));
                        float lowNew = p.y - r * Mathf.Sqrt(Mathf.Max(0f, 1f - nn.y * nn.y));
                        if (overLane && lowNew < lowOld - 0.01f) continue;
                        if (FirstClash(p, nn, r, near, leaves) >= 0) continue;
                        Vector3 delta = p - L.pos;
                        L.rot = Quaternion.FromToRotation(n0, nn) * L.rot;
                        L.pos = p; L.radius = r;
                        if (L.stem >= 0 && L.stem < stems.Count) { var s = stems[L.stem]; s.top += delta; stems[L.stem] = s; }
                        leaves[i] = L;
                        moved++; done = true;
                        break;
                    }
                    if (!done)
                    {
                        if (L.radius < untangleSkipBelow) { skip[i] = true; skipped++; continue; }
                        kept++;
                    }
                }
                long k = Key(cx, cz);
                if (!grid.TryGetValue(k, out var own)) grid[k] = own = new List<int>();
                own.Add(i);
            }
            if (untangleSecond || untangleStems) UntangleMore(leaves, stems, skip);
            if (skipped > 0)
            {
                // a left-out leaf goes with its stem (its stem is kept as a zero-length one: indices stay valid)
                var keep = new List<Leaf>(leaves.Count);
                for (int i = 0; i < leaves.Count; i++)
                {
                    if (!skip[i]) { keep.Add(leaves[i]); continue; }
                    int s = leaves[i].stem;
                    if (s >= 0 && s < stems.Count) { var st = stems[s]; st.top = st.foot; stems[s] = st; }
                }
                leaves.Clear(); leaves.AddRange(keep);
            }
            Debug.Log($"[Lulu] RiverLife: untangle checked {checkedN} leaves: {moved} moved, {skipped} left out, {kept} still cut (too big to leave out), {t0.ElapsedMilliseconds} ms");
        }

        // (§10) The game's own id pass (Tools/diag/game_seams.py on run river15) still saw cuts: the leaves the first pass
        // kept because nothing single cleared them, and stems through leaves, which it did not look at. A second pass:
        // a leaf still cut tries the moves together (smaller to untangleMinScale AND turned up to parallel AND lifted),
        // then the leaf it cuts is moved instead. Then every stem against every leaf near it: one passing through a leaf
        // that is not its own has its foot moved (up to untangleStemFoot, never towards the stream), else the pierced
        // leaf is moved, else the stem's own leaf (its top) is. The same rules as the first pass (never towards the
        // stream, never a rim lower over the lane).
        [Tooltip("(§10) A second pass for the leaves still cut: smaller, turned parallel and lifted together; else the other leaf moved.")]
        public bool untangleSecond = true;
        [Tooltip("(§10) Stems through leaves that are not their own: the foot moved, else the pierced leaf, else the stem's own leaf.")]
        public bool untangleStems = true;
        [Tooltip("(§10) The most a stem's foot is moved, metres.")]
        public float untangleStemFoot = 1.0f;        [Tooltip("(§10) The second pass also takes the far wall against the far wall (the game's id pass saw those cuts at the start of the chapter, where the far wall is near).")]
        public bool untangleSecondFarWall = true;

        void UntangleMore(List<Leaf> leaves, List<Stem> stems, bool[] skip)
        {
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            const float Cell = 6f;
            long Key(int cx, int cz) => ((long)cx << 32) ^ (uint)cz;
            var stand = new Dictionary<long, List<int>>();        // standing leaves (as the first pass sees them)
            var drawn = new Dictionary<long, List<int>>();        // and the pads: what a stem can pass through
            var ownerOf = new int[stems.Count];
            for (int s = 0; s < ownerOf.Length; s++) ownerOf[s] = -1;
            for (int i = 0; i < leaves.Count; i++)
            {
                if (skip[i]) continue;
                var L = leaves[i];
                if (L.stem >= 0 && L.stem < stems.Count) ownerOf[L.stem] = i;
                if (L.mesh == 5) continue;
                long k = Key(Mathf.FloorToInt(L.pos.x / Cell), Mathf.FloorToInt(L.pos.z / Cell));
                if (!drawn.TryGetValue(k, out var dl)) drawn[k] = dl = new List<int>();
                dl.Add(i);
                if (L.mesh == 4) continue;
                if (!stand.TryGetValue(k, out var sl)) stand[k] = sl = new List<int>();
                sl.Add(i);
            }
            // every leaf's neighbours, once: the standing leaves whose discs could meet it (the radii and 1.5 m for the
            // moves; the leaves only ever move less than that, and only get smaller). The callers leave out the left-out
            // leaves and the far wall against the far wall. (Per cell instead it took 11-16 s, run river16/17.)
            var none = new List<int>();
            var nb = new List<int>[leaves.Count];
            for (int i = 0; i < leaves.Count; i++)
            {
                var L = leaves[i];
                if (skip[i] || L.mesh == 5) { nb[i] = none; continue; }
                var list = new List<int>();
                int cx = Mathf.FloorToInt(L.pos.x / Cell), cz = Mathf.FloorToInt(L.pos.z / Cell);
                for (int a = -2; a <= 2; a++)
                    for (int b = -2; b <= 2; b++)
                        if (stand.TryGetValue(Key(cx + a, cz + b), out var cell))
                            foreach (int j in cell)
                            {
                                if (j == i) continue;
                                float lim = L.radius + leaves[j].radius + 1.5f;
                                if ((leaves[j].pos - L.pos).sqrMagnitude < lim * lim) list.Add(j);
                            }
                nb[i] = list;
            }
            // and every stem's: the leaves and pads whose disc comes within its radius (and the foot's moves) of it
            var snb = new List<int>[stems.Count];
            for (int s = 0; s < stems.Count; s++)
            {
                var S = stems[s];
                if ((S.top - S.foot).sqrMagnitude < 0.0025f) { snb[s] = none; continue; }
                var list = new List<int>();
                Vector3 mid = (S.foot + S.top) * 0.5f, seg = S.top - S.foot;
                float len2 = seg.sqrMagnitude;
                int cx = Mathf.FloorToInt(mid.x / Cell), cz = Mathf.FloorToInt(mid.z / Cell);
                for (int a = -2; a <= 2; a++)
                    for (int b = -2; b <= 2; b++)
                        if (drawn.TryGetValue(Key(cx + a, cz + b), out var cell))
                            foreach (int j in cell)
                            {
                                Vector3 c = leaves[j].pos;
                                float t = Mathf.Clamp01(Vector3.Dot(c - S.foot, seg) / len2);
                                float lim = leaves[j].radius + untangleStemFoot + 0.5f;
                                if ((S.foot + seg * t - c).sqrMagnitude < lim * lim) list.Add(j);
                            }
                snb[s] = list;
            }
            // (flat copies, kept in step by TryMove: the list's struct copies and a quaternion per test were most of the time)
            int nL = leaves.Count;
            var P = new Vector3[nL]; var Nm = new Vector3[nL]; var Rd = new float[nL]; var Mt = new int[nL]; var Ms = new int[nL];
            for (int i = 0; i < nL; i++) { var L = leaves[i]; P[i] = L.pos; Nm[i] = L.rot * Vector3.up; Rd[i] = L.radius; Mt[i] = L.mat; Ms[i] = L.mesh; }
            bool Counts(int self, int j) => j != self && !skip[j] && Ms[j] != 4 && !(!untangleSecondFarWall && self >= 0 && Mt[self] == MFar && Mt[j] == MFar);
            bool Cuts(Vector3 c, Vector3 n, float r, int j)
            {
                float lim = (r + Rd[j]) * untangleRimK;
                if ((c - P[j]).sqrMagnitude > lim * lim) return false;
                return DiscCut(c, n, r, P[j], Nm[j], Rd[j], untangleMinCut) > untangleMinCut;
            }
            int Clash(Vector3 c, Vector3 n, float r, int self, List<int> near)
            {
                foreach (int j in near)
                    if (Counts(self, j) && Cuts(c, n, r, j)) return j;
                return -1;
            }
            // the first stem in `near` (not `own`) that passes through the disc (c, n, r), or -1; and the first leaf that
            // the stem (foot, top) passes through, not its own
            bool Pierces(Vector3 foot, Vector3 top, Vector3 c, Vector3 n, float r)
            {
                float s0 = Vector3.Dot(foot - c, n), s1 = Vector3.Dot(top - c, n);
                if ((s0 < 0f) == (s1 < 0f)) return false;
                Vector3 x = foot + (top - foot) * (s0 / (s0 - s1));
                return (x - c).magnitude < r * 0.9f && (x - top).magnitude > 0.08f;
            }
            int StemCut(Vector3 foot, Vector3 top, int own, List<int> near)
            {
                foreach (int k in near)
                    // (a far stem through the far wall is not looked at: there are thousands, deep in the dark wall)
                    if (k != own && !skip[k] && !(own >= 0 && Mt[own] == MFar && Mt[k] == MFar) && Pierces(foot, top, P[k], Nm[k], Rd[k])) return k;
                return -1;
            }
            List<int> Clashes(Vector3 c, Vector3 n, float r, int self, List<int> near)
            {
                var res = new List<int>();
                foreach (int j in near)
                    if (Counts(self, j) && Cuts(c, n, r, j)) res.Add(j);
                return res;
            }
            bool OnlyAllowed(Vector3 c, Vector3 n, float r, int self, List<int> near, List<int> allowed)
            {
                foreach (int j in near)
                    if (Counts(self, j) && !allowed.Contains(j) && Cuts(c, n, r, j)) return false;
                return true;
            }
            // one leaf moved by the first candidate that clears it of `near` (and passes `ok`), by the first pass's rules
            // (allowed: the cuts it may keep (those it had, but the one being cleared); null = it must come clear of all)
            bool TryMove(int i, List<int> near, IEnumerable<UntangleCand> cands, System.Func<Vector3, Vector3, float, Vector3, bool> ok, List<int> allowed = null)
            {
                var L = leaves[i];
                Vector3 n0 = L.rot * Vector3.up;
                float acr = Mathf.Abs(RiverCourse.Across(L.pos));
                bool overLane = acr < L.radius + 1.5f;
                float lowOld = L.pos.y - L.radius * Mathf.Sqrt(Mathf.Max(0f, 1f - n0.y * n0.y));
                foreach (var c in cands)
                {
                    if (c.dz < 0f && overLane) continue;
                    Vector3 p = L.pos + new Vector3(c.dx, c.dz, c.dzz);
                    Vector3 nn = c.n.sqrMagnitude > 0f ? c.n : n0;
                    float r = L.radius * c.scale;
                    if (Mathf.Abs(RiverCourse.Across(p)) < acr - 0.01f) continue;
                    float lowNew = p.y - r * Mathf.Sqrt(Mathf.Max(0f, 1f - nn.y * nn.y));
                    if (overLane && lowNew < lowOld - 0.01f) continue;
                    if (L.mesh != 4 && (allowed == null ? Clash(p, nn, r, i, near) >= 0 : !OnlyAllowed(p, nn, r, i, near, allowed))) continue;
                    Vector3 delta = p - L.pos;
                    if (ok != null && !ok(p, nn, r, delta)) continue;
                    L.rot = Quaternion.FromToRotation(n0, nn) * L.rot;
                    L.pos = p; L.radius = r;
                    if (L.stem >= 0 && L.stem < stems.Count) { var s = stems[L.stem]; s.top += delta; stems[L.stem] = s; }
                    leaves[i] = L;
                    P[i] = p; Nm[i] = nn; Rd[i] = r;
                    return true;
                }
                return false;
            }

            int second = 0, otherMoved = 0, still = 0;
            if (untangleSecond)
                for (int i = 0; i < leaves.Count; i++)
                {
                    var L = leaves[i];
                    if (skip[i] || L.mesh == 4 || L.mesh == 5) continue;
                    var near = nb[i];
                    Vector3 n0 = L.rot * Vector3.up;
                    var cuts = Clashes(L.pos, n0, L.radius, i, near);
                    if (cuts.Count == 0) continue;
                    float reach = L.mat == MTall || L.mat == MFar ? 2f : 1f;
                    // one cut at a time: a move is taken if it clears that one and makes no cut it did not have
                    // (all of them at once was asked first in run river16/17, and a leaf in a crowd seldom found one)
                    foreach (int j in cuts.ToArray())
                    {
                        L = leaves[i]; n0 = L.rot * Vector3.up;
                        var now = Clashes(L.pos, n0, L.radius, i, near);
                        if (!now.Contains(j)) continue;
                        now.Remove(j);
                        if (TryMove(i, near, StrongCandidates(n0, leaves[j].rot * Vector3.up, reach), null, now)) { second++; continue; }
                        // the other one instead, by the same rule
                        Vector3 nj = leaves[j].rot * Vector3.up;
                        float reachJ = leaves[j].mat == MTall || leaves[j].mat == MFar ? 2f : 1f;
                        var nowJ = Clashes(leaves[j].pos, nj, leaves[j].radius, j, nb[j]);
                        nowJ.Remove(i);
                        if (TryMove(j, nb[j], StrongCandidates(nj, n0, reachJ), null, nowJ)) { otherMoved++; continue; }
                        still++;
                    }
                }

            long leafMs = t0.ElapsedMilliseconds;
            int stemCuts = 0, feet = 0, pierced = 0, tops = 0, stemStill = 0;
            if (untangleStems)
                for (int s = 0; s < stems.Count; s++)
                {
                    var S = stems[s];
                    if ((S.top - S.foot).sqrMagnitude < 0.0025f) continue;
                    int own = ownerOf[s];
                    if (own >= 0 && skip[own]) continue;
                    var near = snb[s];
                    int k = StemCut(S.foot, S.top, own, near);
                    if (k < 0) continue;
                    stemCuts++;
                    // 1. the foot (the stem leans a little more; never towards the stream)
                    bool done = false;
                    float acrF = Mathf.Abs(RiverCourse.Across(S.foot));
                    for (float rr = untangleStemFoot * 0.25f; rr <= untangleStemFoot + 1e-4f && !done; rr += untangleStemFoot * 0.25f)
                        for (int d = 0; d < 8 && !done; d++)
                        {
                            float a = d / 8f * Mathf.PI * 2f;
                            Vector3 f2 = S.foot + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * rr;
                            if (Mathf.Abs(RiverCourse.Across(f2)) < acrF - 0.01f) continue;
                            if (StemCut(f2, S.top, own, near) >= 0) continue;
                            S.foot = f2; stems[s] = S; done = true; feet++;
                        }
                    if (done) continue;
                    // 2. the leaf it passes through
                    var S0 = S;
                    var nearK = nb[k];
                    float reachK = leaves[k].mat == MTall || leaves[k].mat == MFar ? 2f : 1f;
                    // (the seen ones go through the middle of the leaf, half its radius in (game_seams on run river19), so these
                    // nudges seldom clear them. Pushing the leaf straight off the stem, up to 1.2 m, was tried (run river20):
                    // 350 more stems cleared on paper, none fewer seen, and new cuts between leaves in the key frames. Not kept.)
                    if (TryMove(k, nearK, UntangleCandidates(Nm[k], Nm[k], reachK),
                                (p, nn, r, delta) => !Pierces(S0.foot, S0.top, p, nn, r), Clashes(P[k], Nm[k], Rd[k], k, nearK))
                        && StemCut(S0.foot, S0.top, own, near) < 0) { pierced++; continue; }
                    // 3. the stem's own leaf, and with it the stem's top
                    if (own >= 0 && leaves[own].mesh != 5)
                    {
                        var nearO = nb[own];
                        float reachO = leaves[own].mat == MTall || leaves[own].mat == MFar ? 2f : 1f;
                        if (TryMove(own, nearO, UntangleCandidates(leaves[own].rot * Vector3.up, leaves[own].rot * Vector3.up, reachO),
                                    (p, nn, r, delta) => StemCut(S0.foot, S0.top + delta, own, near) < 0, Clashes(P[own], Nm[own], Rd[own], own, nearO))) { tops++; continue; }
                    }
                    stemStill++;
                }
            Debug.Log($"[Lulu] RiverLife: untangle, second pass: {second} moved together, {otherMoved} by moving the other leaf, {still} still cut; " +
                      $"stems through leaves: {stemCuts} ({feet} feet moved, {pierced} leaves moved, {tops} tops moved, {stemStill} left), {t0.ElapsedMilliseconds} ms ({leafMs} ms the leaves)");
        }

        /// <summary>(§10) The second pass's changes: smaller, turned towards parallel and lifted, all together; then smaller and sideways.</summary>
        IEnumerable<UntangleCand> StrongCandidates(Vector3 n0, Vector3 nOther, float reach)
        {
            if (Vector3.Dot(n0, nOther) < 0f) nOther = -nOther;
            float lift = Mathf.Max(untangleMaxLift, 0.05f) * reach;
            foreach (float f in new[] { 0.5f, 1f })
            {
                Vector3 nn = Vector3.Slerp(n0, nOther, f).normalized;
                foreach (float s in new[] { 1f, 0.875f, untangleMinScale })
                    foreach (float dz in new[] { 0f, 0.15f, -0.15f, 0.3f })
                        if (Mathf.Abs(dz) <= lift + 1e-4f) yield return new UntangleCand { dz = dz, scale = s, n = nn };
            }
            float shift = Mathf.Max(untangleMaxShift, 0.05f) * reach;
            foreach (float s in new[] { 0.875f, untangleMinScale })
                foreach (float rr in new[] { shift * 0.5f, shift })
                    for (int k = 0; k < 8; k++)
                    {
                        float a = k / 8f * Mathf.PI * 2f;
                        yield return new UntangleCand { dx = Mathf.Cos(a) * rr, dzz = Mathf.Sin(a) * rr, scale = s };
                    }
        }

        struct UntangleCand { public float dx, dz, dzz, scale; public Vector3 n; }

        /// <summary>The changes tried, cheapest first: up / down, towards the other's plane (with a little lift), smaller, sideways.</summary>
        IEnumerable<UntangleCand> UntangleCandidates(Vector3 n0, Vector3 nOther, float reach)
        {
            float lift = Mathf.Max(untangleMaxLift, 0.05f) * reach;
            for (float dz = 0.1f; dz <= lift + 1e-4f; dz += 0.1f)
            {
                yield return new UntangleCand { dz = dz, scale = 1f };
                yield return new UntangleCand { dz = -dz, scale = 1f };
            }
            foreach (float f in new[] { 0.35f, 0.7f })
            {
                Vector3 nn = Vector3.Slerp(n0, nOther, f).normalized;
                foreach (float dz in new[] { 0f, 0.15f, -0.15f, 0.3f })
                    if (Mathf.Abs(dz) <= lift) yield return new UntangleCand { dz = dz, scale = 1f, n = nn };
            }
            for (float s = 0.9f; s >= untangleMinScale - 1e-4f; s -= 0.075f)
                foreach (float dz in new[] { 0f, 0.15f, -0.15f })
                    yield return new UntangleCand { dz = dz, scale = s };
            float shift = Mathf.Max(untangleMaxShift, 0.05f) * reach;
            foreach (float rr in new[] { shift * 0.5f, shift })
                for (int k = 0; k < 8; k++)
                {
                    float a = k / 8f * Mathf.PI * 2f;
                    yield return new UntangleCand { dx = Mathf.Cos(a) * rr, dzz = Mathf.Sin(a) * rr, scale = 1f };
                }
        }

        /// <summary>The first leaf in `near` that the disc (centre c, normal n, radius r) passes through, or -1.</summary>
        int FirstClash(Vector3 c, Vector3 n, float r, List<int> near, List<Leaf> leaves)
        {
            foreach (int j in near)
                if (DiscCut(c, n, r, leaves[j].pos, leaves[j].rot * Vector3.up, leaves[j].radius, untangleMinCut) > untangleMinCut) return j;
            return -1;
        }

        /// <summary>How long (metres) the line where two leaf discs' planes meet runs inside both (Tools/diag/
        /// leaf_untangle.py leaf_clash: the slabs +- untangleBowl x radius are tried; nearly parallel discs clash when
        /// their planes are within the slabs and they overlap).</summary>
        float DiscCut(Vector3 ca, Vector3 na, float raF, Vector3 cb, Vector3 nb, float rbF, float enough = float.MaxValue)
        {
            float ra = raF * untangleRimK, rb = rbF * untangleRimK;
            if ((ca - cb).sqrMagnitude > (ra + rb) * (ra + rb)) return 0f;
            Vector3 d = Vector3.Cross(na, nb);
            float dn = d.magnitude;
            if (dn < 0.08f)
            {
                float gap = Mathf.Abs(Vector3.Dot(cb - ca, na));
                if (gap < untangleBowl * (raF + rbF) * 0.5f)
                {
                    Vector3 lat = (cb - ca) - Vector3.Dot(cb - ca, na) * na;
                    return Mathf.Max(0f, ra + rb - lat.magnitude);
                }
                return 0f;
            }
            d /= dn;
            float best = 0f;
            // (the slabs' two faces and middle, the five pairs that matter: both middles, and each face against the other's
            // opposite and same face; nine pairs cost twice as much for nearly no more cuts found)
            for (int q = 0; q < 5; q++)
                {
                    int ia = q == 0 ? 0 : (q == 1 || q == 3 ? 1 : -1), ib = q == 0 ? 0 : (q == 1 || q == 4 ? 1 : -1);
                    Vector3 pa = ca + na * (ia * untangleBowl * raF), pb = cb + nb * (ib * untangleBowl * rbF);
                    float da = Vector3.Dot(na, pa), db = Vector3.Dot(nb, pb);
                    Vector3 p0 = (da * Vector3.Cross(nb, d) + db * Vector3.Cross(d, na)) / dn;
                    if (!Chord(pa, ra, p0, d, out float a0, out float a1) || !Chord(pb, rb, p0, d, out float b0, out float b1)) continue;
                    best = Mathf.Max(best, Mathf.Min(a1, b1) - Mathf.Max(a0, b0));
                    if (best > enough) return best;              // (the caller only asks whether it is longer than that)
                }
            return best;
        }

        static bool Chord(Vector3 c, float r, Vector3 p0, Vector3 d, out float t0, out float t1)
        {
            Vector3 w = c - p0;
            float t = Vector3.Dot(w, d), h2 = w.sqrMagnitude - t * t;
            t0 = t1 = 0f;
            if (h2 >= r * r) return false;
            float s = Mathf.Sqrt(r * r - h2);
            t0 = t - s; t1 = t + s;
            return true;
        }

        // ---------------------------------------------------------------- the darks under the leaves (§9)
        // The Blender river's build_dark_map(): every standing leaf (not the pads; not one standing on its edge) is a disc
        // on its own tipped plane, projected straight down; each texel keeps the height above the water of the highest
        // leaf plane over it (R), and the same for leaves whose navel is lower than lowCut (G); empty is -2 m; three box
        // blurs of edgeBlur. Drawn once, after the layout, on the CPU. The numbers: Resources/River/dark_look.asset
        // (RiverLook). The shaders (LuluRiver.hlsl LRDarkAmount / LRDark / LRDepth) read it as globals; the heroes (Lulu/
        // Toon) do not, so the boat, the oars, Lulu and the dog are never darkened.
        RiverDarkLook darkLook;
        Texture2D darkMap;
        float darkNow;
        /// <summary>Test only: -1 = as set; 0 = the darks and the depth off; 1 = on (the autopilot's -autopilot-compare dark).</summary>
        public static int darkCompare = -1;
        static bool perfDarkOff;
        static readonly int DarkMapId = Shader.PropertyToID("_LuluDarkMap"), DarkBoxId = Shader.PropertyToID("_LuluDarkBox"),
            DarkAId = Shader.PropertyToID("_LuluDarkA"), DarkBId = Shader.PropertyToID("_LuluDarkB"), DarkCId = Shader.PropertyToID("_LuluDarkC"),
            DarkDId = Shader.PropertyToID("_LuluDarkD"), DarkColId = Shader.PropertyToID("_LuluDarkColour"),
            DarkWaterColId = Shader.PropertyToID("_LuluDarkWaterColour"), DarkStemLitId = Shader.PropertyToID("_LuluDarkStemLit"),
            DepthId = Shader.PropertyToID("_LuluRiverDepth"), DepthColId = Shader.PropertyToID("_LuluRiverDepthColour");

        struct DarkDisc { public float x, y, z, nx, ny, nz, r; }
        class DarkJob { public int W, H, n; public float x0, z0, res; public ushort[] data; public long ms; }
        System.Threading.Tasks.Task<DarkJob> darkTask;

        /// <summary>Starts drawing the map on a worker thread (about 1.5 s of arithmetic: the river is streamed in while
        /// the library ends, and the frame must not stop); UpdateDarks uploads it when it is done.</summary>
        void BuildDarkMap()
        {
            darkLook = Resources.Load<RiverDarkLook>("River/dark_look");
            perfDarkOff = ArgOf("-perf-dark") == "off";
            if (darkLook == null) { Debug.LogWarning("[Lulu] RiverLife: no Resources/River/dark_look (run Lulu/Art/River Look): no darks under the leaves"); return; }
            float wy = RiverCourse.WaterY;
            var discs = new List<DarkDisc>(leaves.Count);
            foreach (var l in leaves)
            {
                if (l.mesh == 4) continue;                                  // the pads lie on the water
                Vector3 nrm = l.rot * Vector3.up;
                if (Mathf.Abs(nrm.y) < 0.12f) continue;                     // a leaf on its edge covers nothing
                // (an old leaf hangs shut: its disc is narrower, as in Blender: radius x (1 - 0.45 droop), droop 1)
                float rr = l.radius * (l.mesh == 5 ? 0.55f : 1f) * darkLook.occScale;
                discs.Add(new DarkDisc { x = l.pos.x, y = l.pos.y - wy, z = l.pos.z, nx = nrm.x, ny = nrm.y, nz = nrm.z, r = rr });
            }
            if (discs.Count == 0) return;
            float resWanted = darkLook.res, lowCut = darkLook.lowCut, blur = darkLook.edgeBlur;
            int maxTexels = Mathf.Max(darkLook.maxTexels, 1_000_000);
            darkTask = System.Threading.Tasks.Task.Run(() => DrawDarkMap(discs, resWanted, lowCut, blur, maxTexels));
        }

        static DarkJob DrawDarkMap(List<DarkDisc> discs, float resWanted, float lowCut, float blur, int maxTexels)
        {
            var t0 = System.Diagnostics.Stopwatch.StartNew();
            float x0 = 1e9f, x1 = -1e9f, zA = 1e9f, zB = -1e9f;
            foreach (var d in discs)
            {
                x0 = System.Math.Min(x0, d.x - d.r); x1 = System.Math.Max(x1, d.x + d.r);
                zA = System.Math.Min(zA, d.z - d.r); zB = System.Math.Max(zB, d.z + d.r);
            }
            x0 -= 1f; x1 += 1f; zA -= 1f; zB += 1f;
            float res = System.Math.Max(resWanted, 0.02f);
            while ((x1 - x0) / res * ((zB - zA) / res) > maxTexels) res *= 1.1f;
            int W = System.Math.Min(16384, (int)System.Math.Ceiling((x1 - x0) / res)), H = System.Math.Min(16384, (int)System.Math.Ceiling((zB - zA) / res));
            var top = new float[W * H]; var low = new float[W * H];
            for (int i = 0; i < top.Length; i++) { top[i] = -2f; low[i] = -2f; }
            foreach (var d in discs)
            {
                bool isLow = d.y < lowCut;
                int i0 = System.Math.Max(0, (int)((d.x - d.r - x0) / res)), i1 = System.Math.Min(W, (int)((d.x + d.r - x0) / res) + 2);
                int j0 = System.Math.Max(0, (int)((d.z - d.r - zA) / res)), j1 = System.Math.Min(H, (int)((d.z + d.r - zA) / res) + 2);
                float rr2 = d.r * d.r, invNy = 1f / d.ny;
                for (int j = j0; j < j1; j++)
                {
                    float Z = zA + (j + 0.5f) * res - d.z;
                    int row = j * W;
                    for (int i = i0; i < i1; i++)
                    {
                        float X = x0 + (i + 0.5f) * res - d.x;
                        float dy = -(d.nx * X + d.nz * Z) * invNy;
                        if (X * X + Z * Z + dy * dy > rr2) continue;
                        float h = d.y + dy;
                        if (h > top[row + i]) top[row + i] = h;
                        if (isLow && h > low[row + i]) low[row + i] = h;
                    }
                }
            }
            if (blur > 0f)
            {
                int rpx = System.Math.Max(1, (int)System.Math.Round(blur / res));
                BoxBlur(top, W, H, rpx); BoxBlur(low, W, H, rpx);
            }
            var data = new ushort[W * H * 2];
            for (int i = 0; i < top.Length; i++) { data[2 * i] = Half(top[i]); data[2 * i + 1] = Half(low[i]); }
            return new DarkJob { W = W, H = H, n = discs.Count, x0 = x0, z0 = zA, res = res, data = data, ms = t0.ElapsedMilliseconds };
        }

        /// <summary>A float as a 16-bit half (rounded to nearest; no denormals, no infinities: the map holds -2..30 m).
        /// Here, not Mathf.FloatToHalf, because it runs on the worker thread.</summary>
        static ushort Half(float f)
        {
            uint b = (uint)System.BitConverter.SingleToInt32Bits(f);
            uint sign = (b >> 16) & 0x8000u;
            int exp = (int)((b >> 23) & 0xFF) - 127 + 15;
            uint mant = b & 0x7FFFFFu;
            if (exp <= 0) return (ushort)sign;
            if (exp >= 31) return (ushort)(sign | 0x7BFFu);
            uint h = sign | ((uint)exp << 10) | (mant >> 13);
            if ((mant & 0x1000u) != 0) h++;                      // round half up (carries into the exponent correctly)
            return (ushort)h;
        }

        void FinishDarkMap()
        {
            if (darkTask == null || !darkTask.IsCompleted) return;
            var task = darkTask;
            darkTask = null;
            if (task.IsFaulted) { Debug.LogError("[Lulu] RiverLife: the dark map failed: " + task.Exception); return; }
            var j = task.Result;
            if (darkMap != null) Destroy(darkMap);
            darkMap = new Texture2D(j.W, j.H, TextureFormat.RGHalf, false, true) { name = "river_dark_map", wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            darkMap.SetPixelData(j.data, 0);
            darkMap.Apply(false, true);
            Shader.SetGlobalTexture(DarkMapId, darkMap);
            Shader.SetGlobalVector(DarkBoxId, new Vector4(j.x0, j.z0, 1f / (j.W * j.res), 1f / (j.H * j.res)));
            Debug.Log($"[Lulu] RiverLife: dark map {j.W}x{j.H} at {j.res:0.###} m from {j.n} leaves, {j.ms} ms (worker thread)");
        }

        /// <summary>Three box blurs along each axis (as scene_layers.build_dark_map's blur), radius r texels, in place.</summary>
        static void BoxBlur(float[] img, int W, int H, int r)
        {
            var tmp = new float[Mathf.Max(W, H)];
            int w = 2 * r + 1;
            for (int pass = 0; pass < 3; pass++)
            {
                for (int j = 0; j < H; j++)
                {
                    int row = j * W;
                    float sum = 0f;
                    for (int k = -r - 1; k < r; k++) sum += img[row + Mathf.Clamp(k, 0, W - 1)];
                    for (int i = 0; i < W; i++)
                    {
                        sum += img[row + Mathf.Min(i + r, W - 1)] - img[row + Mathf.Max(i - r - 1, 0)];
                        tmp[i] = sum / w;
                    }
                    System.Array.Copy(tmp, 0, img, row, W);
                }
                for (int i = 0; i < W; i++)
                {
                    float sum = 0f;
                    for (int k = -r - 1; k < r; k++) sum += img[Mathf.Clamp(k, 0, H - 1) * W + i];
                    for (int j = 0; j < H; j++)
                    {
                        sum += img[Mathf.Min(j + r, H - 1) * W + i] - img[Mathf.Max(j - r - 1, 0) * W + i];
                        tmp[j] = sum / w;
                    }
                    for (int j = 0; j < H; j++) img[j * W + i] = tmp[j];
                }
            }
        }

        // ---------------------------------------------------------------- the banks' humps (§11.7, U2)
        /// <summary>The props SceneBuilder stood on the flat banks (cattails, rocks, the garden's cypresses) are lifted onto the
        /// humps (RiverCourse.BankRoll; nothing moves when the humps are off). Once per load: they are the scene's own objects.</summary>
        void RollProps()
        {
            if (RiverCourse.RollAmp <= 0f || transform.parent == null) return;
            int n = 0;
            foreach (var group in new[] { "BankCattails", "BankRocks", "GardenTrees" })
            {
                var g = transform.parent.Find(group);
                if (g == null) continue;
                foreach (Transform c in g)
                {
                    var p = c.position;
                    float up = RiverCourse.BankRoll(p.x, p.z);
                    if (up == 0f) continue;
                    c.position = p + Vector3.up * up;
                    n++;
                }
            }
            Debug.Log($"[Lulu] RiverLife: banks' humps {RiverCourse.RollAmp} m; {n} props lifted onto them");
        }

        /// <summary>(§11.8) The leaping fish at the sound "Leaping Fish" (FishLeap, the old prop_fish model under Lulu/Toon) becomes
        /// a goldfish too: its mesh is swapped for river_goldfish_a (vertex colour: the toon material shows it), 0.4 m long.</summary>
        void GoldfishLeap()
        {
            if (!realFish || gfMesh[0] == null) return;
            int n = 0;
            foreach (var leap in FindObjectsByType<FishLeap>(FindObjectsSortMode.None))
                foreach (var mf in leap.GetComponentsInChildren<MeshFilter>(true))
                {
                    mf.sharedMesh = gfMesh[0];
                    var tr = mf.transform;
                    // the goldfish mesh is 1 m nose to tail along +Z about its middle: undo the old model's own turn and scale
                    tr.localRotation = Quaternion.identity;
                    Vector3 ls = leap.transform.lossyScale;
                    float k = 0.4f / Mathf.Max(ls.x, 1e-3f);
                    tr.localScale = Vector3.one * k;
                    tr.localPosition = Vector3.zero;
                    n++;
                }
            if (n > 0) Debug.Log($"[Lulu] RiverLife: {n} leaping fish are goldfish now");
        }

        // ---------------------------------------------------------------- the cattails (§10)
        [Tooltip("The river's cattails (the old low-poly model) in the flat paint (Resources/Materials/River/cattail: the approved picture's brown head and dark green stem, in the darks) instead of Lulu/Toon.")]
        public bool flatCattails = true;

        void PaintCattails()
        {
            if (!flatCattails) return;
            var mat = River("cattail");
            if (mat == null) return;
            int n = 0;
            foreach (var root in gameObject.scene.GetRootGameObjects())
                foreach (var r in root.GetComponentsInChildren<Renderer>(true))
                {
                    var p = r.transform.parent;
                    if (p != null && p.name == "Model") p = p.parent;
                    if (p == null || !p.name.StartsWith("plant_cattail")) continue;
                    var mats = r.sharedMaterials;
                    for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                    r.sharedMaterials = mats;
                    r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                    n++;
                }
            Debug.Log($"[Lulu] RiverLife: {n} cattails painted flat");
        }

        // ---------------------------------------------------------------- the leaves in front of the boat (§10)
        [Header("The leaves in front of the boat (§10)")]
        [Tooltip("In the middle of the picture (where the boat and Lulu are) a leaf dissolves from this far off (x, metres from the eye) to solid at y; at the edges only the material's own _NearFade (0.9..1.15 m), so a leaf there stays a frame. Tier 0 = off.")]
        public int nearTier = 2;
        [Tooltip("The tiers: (a, b) metres in the middle of the picture.")]
        public Vector2[] nearTiers = { Vector2.zero, new Vector2(1.5f, 2.3f), new Vector2(2.2f, 3.2f), new Vector2(3.0f, 4.2f) };
        [Tooltip("The middle of the picture: its centre (0..1 from the bottom left: the boat sits below the middle), half width and height, how soft its edge.")]
        public Vector2 nearCentre = new Vector2(0.5f, 0.42f);
        public Vector2 nearHalf = new Vector2(0.28f, 0.36f);
        [Range(0.05f, 1f)] public float nearSoft = 0.35f;
        [Tooltip("The dissolve: x its blobs, pixels across at 1440 rows (0 = single pixels, the old sand); y how much single-pixel grain stays; z how much the blobs waver the cut (0 = a clean curve where the distance crosses the middle of a..b; 1 = ragged blobs).")]
        public Vector3 nearGrain = new Vector3(24f, 0.05f, 0.8f);
        /// <summary>Test only: -1 = nearTier; else that tier (the autopilot's -autopilot-compare nearfade).</summary>
        public static int nearCompare = -1;
        static readonly int NearCentreId = Shader.PropertyToID("_LuluNearCentre"), NearShapeId = Shader.PropertyToID("_LuluNearShape"),
            NearGrainId = Shader.PropertyToID("_LuluNearGrain");

        /// <summary>The river now (null when not loaded). Test only (the autopilot's -autopilot-compare nearfade).</summary>
        public static RiverLife Current;

        /// <summary>(2026-11-25, Roma: only one set) True while BoatWater draws the oars' rings and the boat's waves: the old
        /// oar ring and the trailing V here (FastDraw) are then not drawn. False = as before.</summary>
        public static bool BoatMarksElsewhere;

        /// <summary>(2026-11-25, read only, for Boat: the stems it can knock) Each stem with its foot in z0..z1 that stands up through
        /// the water's top: where it crosses the water's top (world), and its width (m).</summary>
        public void StemsNear(float z0, float z1, List<Vector3> crossings, List<float> widths)
        {
            float w = RiverCourse.WaterTop;
            for (int i = 0; i < stems.Count; i++)
            {
                var st = stems[i];
                if (st.foot.z < z0 || st.foot.z > z1 || st.foot.y >= w || st.top.y <= w) continue;
                crossings.Add(Vector3.Lerp(st.foot, st.top, (w - st.foot.y) / (st.top.y - st.foot.y)));
                widths.Add(st.width);
            }
        }

        // (§11.27) the stem shader's per-instance hash (LuluRiver.hlsl LRpcg / LRhash3), on the CPU
        static uint Pcg(uint v)
        {
            unchecked
            {
                uint state = v * 747796405u + 2891336453u;
                uint word = ((state >> (int)((state >> 28) + 4u)) ^ state) * 277803737u;
                return (word >> 22) ^ word;
            }
        }
        static float Hash3(Vector3 p, uint salt)
        {
            unchecked
            {
                uint qx = (uint)Mathf.FloorToInt(p.x * 64f), qy = (uint)Mathf.FloorToInt(p.y * 64f), qz = (uint)Mathf.FloorToInt(p.z * 64f);
                uint h = Pcg(qx ^ Pcg(qy ^ Pcg(qz + salt)));
                return (h & 0x00FFFFFFu) / 16777215f;
            }
        }

        /// <summary>(§11.27) A point on a stem as it is drawn: the straight line foot..top (top: this frame's, bent by the wind for a flower's
        /// stem), bowed as the stem shader bows it (Lulu/Flat BendStem, from the instance's matrix). t 0 = foot .. 1 = top.</summary>
        Vector3 DrawnStemPoint(Vector3 foot, Vector3 top, float width, int mat, float t)
        {
            Vector3 span = top - foot; float len = span.magnitude;
            Vector3 p = foot + span * t;
            var sm = stemMats[Mathf.Clamp(mat, 0, 2)];
            if (len < 0.05f || sm == null || !sm.HasProperty("_Bow")) return p;
            float bow = sm.GetFloat("_Bow"), bow2 = sm.HasProperty("_Bow2") ? sm.GetFloat("_Bow2") : 0f;
            if (bow <= 0f && bow2 <= 0f) return p;
            Matrix4x4 M = Matrix4x4.TRS(foot, Quaternion.FromToRotation(Vector3.up, span / len), new Vector3(width, len, width)) * stemRoot;
            Vector3 ax = ((Vector3)M.GetColumn(0)).normalized, az = ((Vector3)M.GetColumn(2)).normalized;
            float L = ((Vector3)M.GetColumn(1)).magnitude;
            Vector3 o = M.MultiplyPoint3x4(Vector3.zero);
            float a1 = Hash3(o, 11u) * 6.2831853f, a2 = Hash3(o, 12u) * 6.2831853f;
            float k1 = (0.35f + 0.65f * Hash3(o, 13u)) * bow, k2 = (0.35f + 0.65f * Hash3(o, 14u)) * bow2;
            t = Mathf.Clamp01(t);
            return p + (ax * Mathf.Cos(a1) + az * Mathf.Sin(a1)) * (k1 * L * Mathf.Sin(Mathf.PI * t))
                     + (ax * Mathf.Cos(a2) + az * Mathf.Sin(a2)) * (k2 * L * Mathf.Sin(2f * Mathf.PI * t));
        }

        /// <summary>(§11.28, diagnosis) Everything RiverLife drew this frame (its instance lists) whose origin is within r of p: which list,
        /// where, its size, where on the screen.</summary>
        public void LogInstancesNear(Camera cam, Vector3 p, float r, string tag)
        {
            var groups = new List<(string, List<Matrix4x4>[])>
            {
                ("leaf", leafLists), ("stem", stemLists), ("head", headLists), ("sphere", sphereLists), ("stone", stoneLists),
                ("weed", weedLists), ("fish", fishLists), ("moss", mossLists), ("grass", grassLists),
            };
            int n = 0;
            foreach (var (name, lists) in groups)
            {
                if (lists == null) continue;
                for (int k = 0; k < lists.Length; k++)
                {
                    var list = lists[k]; if (list == null) continue;
                    foreach (var m in list)
                    {
                        Vector3 o = m.GetColumn(3);
                        if ((o - p).sqrMagnitude > r * r) continue;
                        Vector3 sp = cam.WorldToViewportPoint(o);
                        Vector3 sc = new Vector3(((Vector3)m.GetColumn(0)).magnitude, ((Vector3)m.GetColumn(1)).magnitude, ((Vector3)m.GetColumn(2)).magnitude);
                        if (n++ < 80) Debug.Log($"[Lulu] diag {tag}: {name}[{k}] at {o} scale {sc} screen ({sp.x:0.00},{sp.y:0.00},{sp.z:0.0}) {(o - p).magnitude:0.00} m");
                    }
                }
            }
            Debug.Log($"[Lulu] diag {tag}: {n} instances within {r} m of {p}");
        }

        /// <summary>(§11.28, diagnosis) The stems whose drawn line lies along the screen segment a..b (both of its ends within tol of
        /// the stem's line on the screen): what a straight line in the picture is.</summary>
        public void LogStemsAlong(Camera cam, Vector2 a, Vector2 b, float tol, string tag)
        {
            int n = 0;
            Vector3 eye = cam.transform.position;
            for (int i = 0; i < stems.Count; i++)
            {
                var st = stems[i];
                if ((st.top - st.foot).sqrMagnitude < 1e-4f || (st.foot - eye).sqrMagnitude > 900f) continue;
                float da = 9f, db = 9f; int inFront = 0;
                for (int k = 0; k <= 24; k++)
                {
                    Vector3 sp = cam.WorldToViewportPoint(DrawnStemPoint(st.foot, st.top, st.width, st.mat, k / 24f));
                    if (sp.z <= 0.05f) continue;
                    inFront++;
                    Vector2 s2 = new Vector2(sp.x, sp.y);
                    da = Mathf.Min(da, (s2 - a).magnitude); db = Mathf.Min(db, (s2 - b).magnitude);
                }
                if (inFront > 1 && da < tol && db < tol && n++ < 10)
                    Debug.Log($"[Lulu] diag {tag}: stem {i}{(i >= poolStemFrom && poolStemFrom >= 0 ? " (pool)" : "")} along the line: foot {st.foot} top {st.top} w {st.width:0.000} mat {st.mat}; {Vector3.Distance(eye, (st.foot + st.top) * 0.5f):0.0} m off; over the water from y {RiverCourse.WaterTop:0.00}");
            }
            Debug.Log($"[Lulu] diag {tag}: {n} stems along ({a.x:0.00},{a.y:0.00})..({b.x:0.00},{b.y:0.00})");
        }

        /// <summary>(§11.28, diagnosis) The layout's leaves (any kind: discs, pads, old leaves) whose disc comes within r of p, the stems
        /// that pass within r of it, the heads on stems there (what the buckets draw: not in the per-frame lists).</summary>
        public void LogLayoutNear(Camera cam, Vector3 p, float r, string tag)
        {
            int n = 0;
            for (int i = 0; i < leaves.Count; i++)
            {
                var l = leaves[i];
                float d = Vector3.Distance(l.pos, p) - l.radius;
                if (d > r) continue;
                if (n++ < 30) Debug.Log($"[Lulu] diag {tag}: leaf {i} mesh {l.mesh} mat {MatNames[Mathf.Clamp(l.mat, 0, MatCount - 1)]} at {l.pos} r {l.radius:0.00} normal {l.rot * Vector3.up} stem {l.stem}; its rim {d:0.00} m off; screen {cam.WorldToViewportPoint(l.pos)}");
            }
            for (int i = 0; i < stems.Count; i++)
            {
                var st = stems[i];
                Vector3 ab = st.top - st.foot; float L2 = ab.sqrMagnitude; if (L2 < 1e-4f) continue;
                float u = Mathf.Clamp01(Vector3.Dot(p - st.foot, ab) / L2);
                float d = Vector3.Distance(p, st.foot + ab * u);
                if (d > r) continue;
                if (n++ < 60) Debug.Log($"[Lulu] diag {tag}: stem {i}{(i >= poolStemFrom && poolStemFrom >= 0 ? " (pool)" : "")} {d:0.00} m off: foot {st.foot} top {st.top} w {st.width:0.000} mat {st.mat}");
            }
            for (int h = 0; h < heads.Count; h++)
            {
                var st = stems[heads[h].stem];
                if (Vector3.Distance(st.top, p) < r + 0.5f) Debug.Log($"[Lulu] diag {tag}: head {h} kind {heads[h].kind} on stem {heads[h].stem} at {st.top}");
            }
            Debug.Log($"[Lulu] diag {tag}: {n} leaves and stems within {r} m of {p}");
        }

        /// <summary>(§11.27) The nearest a stem comes to `eye` as drawn (bowed; straight top: the wind's bend of a flower's stem not counted).</summary>
        float DrawnStemGap(Stem st, Vector3 eye)
        {
            float best = float.MaxValue;
            for (int k = 0; k <= 32; k++) best = Mathf.Min(best, Vector3.Distance(eye, DrawnStemPoint(st.foot, st.top, st.width, st.mat, k / 32f)));
            return best;
        }

        /// <summary>(§11.27, diagnosis) Every stem as drawn now (bowed, wind-bent top) that comes near the lens or spans much of the
        /// picture, and every stem whose drawn top is in view under (or just over) the water with what holds it up.</summary>
        public void LogDrawnStems(Camera cam)
        {
            Vector3 eye = cam.transform.position;
            Debug.Log($"[Lulu] drawn stems: camera at {eye} (fwd {cam.transform.forward}, fov {cam.fieldOfView:0}); RiverLife's look-up eye {UpCamEye()}, {Vector3.Distance(eye, UpCamEye()):0.00} m apart; pool stems from {poolStemFrom}");
            int frame = Time.frameCount;
            var owner = new Dictionary<int, string>();
            for (int j = 0; j < leaves.Count; j++) if (leaves[j].stem >= 0) owner[leaves[j].stem] = $"leaf {j} mat {leaves[j].mat} r {leaves[j].radius:0.00} at {leaves[j].pos}";
            for (int h = 0; h < heads.Count; h++) owner[heads[h].stem] = $"head {h} kind {heads[h].kind}";
            int nNear = 0, nTop = 0;
            for (int i = 0; i < stems.Count; i++)
            {
                var st = stems[i];
                if ((st.top - st.foot).sqrMagnitude < 1e-4f) continue;
                if (Mathf.Abs(st.foot.z - eye.z) > 40f) continue;
                Vector3 top = bentTop != null && i < bentTop.Length && bentFrame[i] >= frame - 3 ? bentTop[i] : st.top;
                float dMin = float.MaxValue, dStraight = float.MaxValue, tMin = 0f;
                float x0 = 9f, x1 = -9f, y0 = 9f, y1 = -9f; int inView = 0;
                for (int k = 0; k <= 48; k++)
                {
                    float t = k / 48f;
                    Vector3 q = DrawnStemPoint(st.foot, top, st.width, st.mat, t);
                    float dq = Vector3.Distance(eye, q); if (dq < dMin) { dMin = dq; tMin = t; }
                    dStraight = Mathf.Min(dStraight, Vector3.Distance(eye, Vector3.Lerp(st.foot, top, t)));
                    Vector3 sp = cam.WorldToViewportPoint(q);
                    if (sp.z > 0.05f && sp.x > -0.05f && sp.x < 1.05f && sp.y > -0.05f && sp.y < 1.05f)
                    { inView++; x0 = Mathf.Min(x0, sp.x); x1 = Mathf.Max(x1, sp.x); y0 = Mathf.Min(y0, sp.y); y1 = Mathf.Max(y1, sp.y); }
                }
                float spanS = inView > 1 ? Mathf.Sqrt((x1 - x0) * (x1 - x0) + (y1 - y0) * (y1 - y0)) : 0f;
                string who = owner.TryGetValue(i, out var o) ? o : "none";
                bool pool = poolStemFrom >= 0 && i >= poolStemFrom;
                if (inView > 1 && (dMin < 4f || spanS > 0.6f))
                {
                    Vector3 a = cam.WorldToViewportPoint(DrawnStemPoint(st.foot, top, st.width, st.mat, 0f)), b = cam.WorldToViewportPoint(DrawnStemPoint(st.foot, top, st.width, st.mat, 1f));
                    if (nNear++ < 60) Debug.Log($"[Lulu] drawn near/long stem {i}{(pool ? " (pool)" : "")}: nearest {dMin:0.00} m drawn ({dStraight:0.00} straight) at t {tMin:0.00}; screen box ({x0:0.00},{y0:0.00})..({x1:0.00},{y1:0.00}) span {spanS:0.00}; foot {st.foot} screen ({a.x:0.00},{a.y:0.00},{a.z:0.0}) top {top} screen ({b.x:0.00},{b.y:0.00},{b.z:0.0}) w {st.width:0.000} mat {st.mat}; held by {who}");
                }
                // its top in view, under the water or just over it: what holds it
                Vector3 tp = cam.WorldToViewportPoint(DrawnStemPoint(st.foot, top, st.width, st.mat, 1f));
                if (tp.z > 0f && tp.x > 0f && tp.x < 1f && tp.y > 0f && tp.y < 1f && top.y < RiverCourse.WaterTop + 0.6f && tp.z < 25f)
                {
                    string padNear = "-";
                    for (int j = 0; j < leaves.Count; j++)
                        if (leaves[j].mat == MPad && (new Vector2(leaves[j].pos.x - top.x, leaves[j].pos.z - top.z)).magnitude < Mathf.Max(0.3f, leaves[j].radius * 0.6f) && Mathf.Abs(leaves[j].pos.y - top.y) < 0.3f) { padNear = $"pad {j} r {leaves[j].radius:0.00}"; break; }
                    if (nTop++ < 80) Debug.Log($"[Lulu] stem top in view {i}{(pool ? " (pool)" : "")}: top {top} ({top.y - RiverCourse.WaterTop:+0.00;-0.00} m to the top) screen ({tp.x:0.00},{tp.y:0.00}) {tp.z:0.0} m; foot {st.foot}; held by {who}; pad there {padNear}");
                }
            }
            Debug.Log($"[Lulu] drawn stems: {nNear} near or long, {nTop} tops in view");
        }

        /// <summary>(§11.24, diagnosis) Every stem and every prop under the water whose lower end is in view of cam and over the bed
        /// by more than 0.25 m: what it is, its foot, the bed under it, where on the screen.</summary>
        public void LogHanging(Camera cam)
        {
            if (cam == null) return;
            LogDrawnStems(cam);
            float top = RiverCourse.WaterTop;
            int n = 0;
            for (int i = 0; i < stems.Count; i++)
            {
                var st = stems[i];
                if ((st.top - st.foot).sqrMagnitude < 1e-4f || st.foot.y > top) continue;
                float bed = RiverCourse.GroundHeight(st.foot.x, st.foot.z);
                if (st.foot.y < bed + 0.25f) continue;
                Vector3 sp = cam.WorldToViewportPoint(st.foot);
                if (sp.z <= 0f || sp.x < 0f || sp.x > 1f || sp.y < 0f || sp.y > 1f) continue;
                if (n++ < 40) Debug.Log($"[Lulu] hanging stem {i} foot {st.foot} top {st.top} bed {bed:0.00} (+{st.foot.y - bed:0.00} m) screen ({sp.x:0.00},{sp.y:0.00}) dist {sp.z:0.0} w {st.width:0.000}");
            }
            // (§11.25) the stems in the sight corridor from the eye to Lulu (all her way down from the top to where she hangs)
            {
                var hits = CorridorStems(cam.transform.position, 0.5f);
                foreach (var (idx, d) in hits) Debug.Log($"[Lulu] corridor stem {idx} at {d:0.00} m: foot {stems[idx].foot} top {stems[idx].top} w {stems[idx].width:0.000}");
                Debug.Log($"[Lulu] corridor: {hits.Count} stems within 0.5 m of the sight of her");
                // (what is drawn over her in the picture: within 0.03 of her middle across, anywhere over her height)
                if (Game.I != null && Game.I.lulu != null)
                {
                    Vector3 lv0 = cam.WorldToViewportPoint(Game.I.lulu.transform.position), lv1 = cam.WorldToViewportPoint(Game.I.lulu.transform.position + Vector3.up * 1.1f);
                    Debug.Log($"[Lulu] she is at screen ({lv0.x:0.000},{lv0.y:0.000})..({lv1.x:0.000},{lv1.y:0.000}), {lv0.z:0.0} m");
                    for (int i = 0; i < stems.Count; i++)
                    {
                        var st = stems[i];
                        if ((st.top - st.foot).sqrMagnitude < 1e-4f) continue;
                        for (int k = 0; k <= 40; k++)
                        {
                            Vector3 sp = cam.WorldToViewportPoint(Vector3.Lerp(st.foot, st.top, k / 40f));
                            if (sp.z > 0f && Mathf.Abs(sp.x - lv0.x) < 0.045f && sp.y > Mathf.Min(lv0.y, lv1.y) - 0.01f && sp.y < Mathf.Max(lv0.y, lv1.y) + 0.01f)
                            { Debug.Log($"[Lulu] over her: stem {i} foot {st.foot} top {st.top} at screen ({sp.x:0.000},{sp.y:0.000}) {sp.z:0.0} m"); break; }
                        }
                    }
                }
            }
            // (§11.25) what is at the right edge of the picture
            foreach (var vp in new[] { new Vector2(0.92f, 0.3f), new Vector2(0.95f, 0.6f), new Vector2(0.97f, 0.9f), new Vector2(0.9f, 0.1f) })
            {
                if (Physics.Raycast(cam.ViewportPointToRay(new Vector3(vp.x, vp.y, 0f)), out var hit, 200f, ~0, QueryTriggerInteraction.Ignore))
                {
                    var mr = hit.collider.GetComponent<Renderer>();
                    Debug.Log($"[Lulu] at screen ({vp.x},{vp.y}): {hit.collider.name} ({(mr != null && mr.sharedMaterial != null ? mr.sharedMaterial.shader.name : "-")}) {hit.distance:0.00} m, point {hit.point}, top - y {RiverCourse.WaterTop - hit.point.y:0.00}");
                }
                else Debug.Log($"[Lulu] at screen ({vp.x},{vp.y}): nothing");
            }
            // and anything passing right by the lens (it fills a corner)
            Vector3 eye = cam.transform.position;
            for (int i = 0; i < stems.Count; i++)
            {
                var st = stems[i];
                Vector3 ab = st.top - st.foot; float L2 = ab.sqrMagnitude; if (L2 < 1e-4f) continue;
                float u = Mathf.Clamp01(Vector3.Dot(eye - st.foot, ab) / L2);
                float dd = Vector3.Distance(eye, st.foot + ab * u);
                if (dd < 1.0f) Debug.Log($"[Lulu] stem by the lens {i} at {dd:0.00} m: foot {st.foot} top {st.top} w {st.width:0.000}");
            }
            int np = 0;
            if (transform.parent != null)
                foreach (var r in transform.parent.GetComponentsInChildren<Renderer>())
                {
                    var b = r.bounds;
                    if (b.min.y > top || b.max.y < top - 0.1f && false) continue;
                    float bed = RiverCourse.GroundHeight(b.center.x, b.center.z);
                    if (b.min.y < bed + 0.25f || b.min.y > top - 0.05f) continue;
                    Vector3 sp = cam.WorldToViewportPoint(new Vector3(b.center.x, b.min.y, b.center.z));
                    if (sp.z <= 0f || sp.x < 0f || sp.x > 1f || sp.y < 0f || sp.y > 1f) continue;
                    if (np++ < 40) Debug.Log($"[Lulu] hanging prop {r.transform.parent?.name}/{r.name} bottom {b.min.y:0.00} bed {bed:0.00} (+{b.min.y - bed:0.00} m) screen ({sp.x:0.00},{sp.y:0.00}) dist {sp.z:0.0}");
                }
            Debug.Log($"[Lulu] hanging: {n} stems, {np} props in view");
        }
        /// <summary>Test only: is a leaf in the way between the eye and the target, between minD and maxD metres from the
        /// eye? (distance to the nearest one). Every leaf is looked at: only for the autopilot's compare shots.</summary>
        public bool LeafInTheWay(Vector3 eye, Vector3 target, float minD, float maxD, out float dist)
        {
            dist = 0f;
            Vector3 d = target - eye;
            float len = d.magnitude;
            if (len < 0.1f) return false;
            d /= len;
            float best = float.MaxValue;
            foreach (var L in leaves)
            {
                if (L.mesh == 4 || L.mesh == 5 || (L.pos - eye).sqrMagnitude > (maxD + L.radius) * (maxD + L.radius)) continue;
                Vector3 n = L.rot * Vector3.up;
                float den = Vector3.Dot(d, n);
                if (Mathf.Abs(den) < 1e-3f) continue;
                float t = Vector3.Dot(L.pos - eye, n) / den;
                if (t < minD || t > Mathf.Min(maxD, len - 0.5f)) continue;
                if ((eye + d * t - L.pos).magnitude > L.radius * 0.85f) continue;
                best = Mathf.Min(best, t);
            }
            if (best == float.MaxValue) return false;
            dist = best;
            return true;
        }

        void UpdateNear()
        {
            int tier = nearCompare >= 0 ? nearCompare : nearTier;
            bool on = tier > 0 && tier < nearTiers.Length && Game.I != null && Game.I.chapter == Chapter.River;
            Vector2 ab = on ? nearTiers[tier] : Vector2.zero;
            Shader.SetGlobalVector(NearCentreId, new Vector4(ab.x, ab.y, nearCentre.x, nearCentre.y));
            Shader.SetGlobalVector(NearShapeId, new Vector4(nearHalf.x, nearHalf.y, nearSoft, on ? 1f : 0f));
            // (scaled with the picture: 14 px at 1440 rows)
            Shader.SetGlobalVector(NearGrainId, new Vector4(nearGrain.x * Screen.height / 1440f, nearGrain.y, nearGrain.z, 0f));
        }

        /// <summary>The darks' globals, every frame: on only in the river chapter (faded in and out), off with -perf-dark off.</summary>
        void UpdateDarks()
        {
            FinishUntangle();
            FinishDarkMap();
            var d = darkLook;
            float target = d != null && darkMap != null && !perfDarkOff && Game.I != null && Game.I.chapter == Chapter.River ? 1f : 0f;
            darkNow = Mathf.MoveTowards(darkNow, target, Time.unscaledDeltaTime / Mathf.Max(d != null ? d.fade : 1.5f, 0.01f));
            float k = darkCompare >= 0 ? darkCompare * target : darkNow;
            if (d == null) { Shader.SetGlobalVector(DarkAId, Vector4.zero); Shader.SetGlobalVector(DepthId, Vector4.zero); return; }
            // (§11) in the real light the painted darks and the dark far colour give way to real shadows and the air
            // (RiverLight dark.keep, depth.keep); the map itself is still drawn: the sky's light under the leaves reads it
            float litK = RiverLight.Lit;
            var rl = RiverLight.Current;
            float darkKeep = rl != null ? Mathf.Lerp(1f, rl.F("dark.keep"), litK) : 1f;
            float depthKeep = rl != null ? Mathf.Lerp(1f, rl.F("depth.keep"), litK) : 1f;
            Shader.SetGlobalVector(DarkAId, new Vector4(d.strength * k * darkKeep, d.margin, d.soft, d.reach));
            Shader.SetGlobalVector(DarkBId, new Vector4(d.lowZ.x, d.lowZ.y, d.zFade.x, d.zFade.y));
            Shader.SetGlobalVector(DarkCId, new Vector4(d.high, d.keep, RiverCourse.WaterY, 0f));
            Shader.SetGlobalVector(DarkDId, new Vector4(d.ground, d.water, 0f, 0f));
            // (as on screen in the asset; the shaders work in linear, and a global colour is passed as it is: measured, run
            // river3, the depth went to the sRGB numbers read as linear, a pale teal)
            Shader.SetGlobalVector(DarkColId, (Vector4)d.colour.linear);
            Shader.SetGlobalVector(DarkWaterColId, (Vector4)d.waterColour.linear);
            Shader.SetGlobalVector(DarkStemLitId, (Vector4)d.stemLit.linear);
            Shader.SetGlobalVector(DepthId, new Vector4(d.depth * k * depthKeep, d.depthRange.x, d.depthRange.y, 0f));
            Shader.SetGlobalVector(DepthColId, (Vector4)d.depthColour.linear);
        }

        // ---------------------------------------------------------------- the heroes painted flat (stage 3b)
        [Header("Heroes (stage 3b)")]
        [Tooltip("On the river the boat, oars, Lulu and the dog are painted in their own colours, as the Blender river paints them, instead of lit and shaded by the leaves (Lulu/Toon _Hero). 0 = lit as everywhere else.")]
        [Range(0, 1)] public float heroFlat = 1f;
        [Tooltip("Their side away from the light, as a share of their own colour (a little form).")]
        [Range(0, 1)] public float heroShade = 0.8f;
        float heroNow, heroRetag;
        static readonly int HeroId = Shader.PropertyToID("_LuluHero"), HeroPropId = Shader.PropertyToID("_Hero");
        MaterialPropertyBlock heroBlock;

        void UpdateHeroes()
        {
            // only in the river chapter (the river scene is also loaded during the library's end)
            // (§11) in the real light they are lit (Lulu/Toon under the stream's sun, the leaves' shadows on them); each keeps
            // a share of its own colour unlit (_Hero per renderer: RiverLight boat.own 0.4 = Blender BOAT_OWN, lulu.own, dog.own)
            // and the global share is 1. In the flat paint: every one 1, the global heroFlat, as before.
            bool real = RiverLight.RealOn;
            float target = Game.I != null && Game.I.chapter == Chapter.River ? (real ? 1f : heroFlat) : 0f;
            heroNow = Mathf.MoveTowards(heroNow, target, Time.unscaledDeltaTime * 1.5f);
            Shader.SetGlobalVector(HeroId, new Vector4(heroNow, real ? 1f : heroShade, 0f, 0f));
            if (heroNow <= 0f || (Time.unscaledTime < heroRetag && real == heroReal)) return;
            heroRetag = Time.unscaledTime + 2f;         // look again now and then: the models can be swapped (ArtSlots)
            heroReal = real;
            heroBlock ??= new MaterialPropertyBlock();
            var rl = RiverLight.Current;
            if (boat == null) boat = FindFirstObjectByType<Boat>();
            // (the order matters: Lulu and the dog ride in the boat, as its children; theirs is written last)
            TagHero(boat != null ? boat.gameObject : null, real && rl != null ? rl.F("boat.own") : 1f);
            TagHero(Game.I != null && Game.I.lulu != null ? Game.I.lulu.gameObject : null, real && rl != null ? rl.F("lulu.own") : 1f);
            var dog = FindFirstObjectByType<MechDog>();
            TagHero(dog != null ? dog.gameObject : null, real && rl != null ? rl.F("dog.own") : 1f);
        }

        // (11.13) Roma 2026-11-22: the dog is cut from the whole game. In the river chapter it is hidden (river.dog 0): its
        // renderers off, the object and its logic left alone (chapter 4 still finds it); shown again outside the chapter.
        bool dogHidden; float dogLook;
        void HideDog()
        {
            if (Time.unscaledTime < dogLook) return;
            dogLook = Time.unscaledTime + 0.5f;
            bool hide = Game.I != null && Game.I.chapter == Chapter.River && RiverLight.Static("river.dog")[0] < 0.5f;
            if (hide == dogHidden && !hide) return;
            var dog = FindFirstObjectByType<MechDog>();
            if (dog == null) return;
            foreach (var r in dog.GetComponentsInChildren<Renderer>(true)) r.enabled = !hide;
            dogHidden = hide;
        }
        bool heroReal;

        void TagHero(GameObject go, float value)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                r.GetPropertyBlock(heroBlock);             // keep what ArtSlots / MechDog put there (tint, glow)
                if (Mathf.Abs(heroBlock.GetFloat(HeroPropId) - value) > 0.001f) { heroBlock.SetFloat(HeroPropId, value); r.SetPropertyBlock(heroBlock); }
            }
        }

        void OnDisable()
        {
            if (dogHidden) { var dg = FindFirstObjectByType<MechDog>(); if (dg != null) foreach (var r in dg.GetComponentsInChildren<Renderer>(true)) r.enabled = true; dogHidden = false; }
            Shader.SetGlobalVector(HeroId, Vector4.zero);
            heroNow = 0f;
            Shader.SetGlobalVector(NearShapeId, Vector4.zero);
            Shader.SetGlobalVector(DarkAId, Vector4.zero);         // the darks and the depth go with the river
            Shader.SetGlobalVector(DepthId, Vector4.zero);
            darkNow = 0f;
            if (Game.I != null && Game.I.timeOfDay != null) Game.I.timeOfDay.underCanopy = 0f;      // the river is unloaded: open air again
            if (PostFX.I != null) PostFX.I.riverPaint = 0f;
            if (refl != null) { Destroy(refl.gameObject); refl = null; }
            if (Current == this) Current = null;
        }

        void OnDestroy()
        {
            if (darkMap != null) Destroy(darkMap);
        }

        void OnEnable()
        {
            Current = this;
            // the real light (§11): its globals, the sun, the post; only while the river is loaded (it goes with it)
            if (realLightRig && riverLight == null && Application.isPlaying)
            {
                var lg = new GameObject("RiverLight");
                lg.transform.SetParent(transform, false);
                riverLight = lg.AddComponent<RiverLight>();
            }
            // the water's reflection: only while the river is loaded (its camera goes with it)
            if (reflection && refl == null && Application.isPlaying)
            {
                var go = new GameObject("RiverReflection");
                go.transform.SetParent(transform, false);
                refl = go.AddComponent<RiverReflection>();
            }
        }

        void Draw(Mesh mesh, Material mat, List<Matrix4x4> m, bool shadows = false, int layer = 0)
        {
            if (m.Count == 0 || mesh == null || mat == null) return;
            var rp = new RenderParams(mat) { layer = layer, shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(new Vector3(0, 10, (z0 + z1) * 0.5f), new Vector3(240, 120, z1 - z0 + 100)) };
            for (int s = 0; s < m.Count; s += 1023)
            {
                int n = Mathf.Min(1023, m.Count - s);
                m.CopyTo(s, buf, 0, n);
                Graphics.RenderMeshInstanced(rp, mesh, 0, buf, n);
            }
        }
    }
}
