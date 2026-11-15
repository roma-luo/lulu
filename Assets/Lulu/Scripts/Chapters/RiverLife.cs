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

        struct Leaf { public Vector3 pos; public Quaternion rot; public float radius, phase; public int mesh, mat; }
        struct Stem { public Vector3 foot, top; public float width; public int mat; }
        readonly List<Leaf> leaves = new List<Leaf>();
        readonly List<Stem> stems = new List<Stem>();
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
        struct School { public float z, across, along, wide, speed, ratio, phase; public int first, count, tone; }
        struct Swimmer { public Vector3 off; public float size, depth; }
        School[] schools; Swimmer[] swimmers;
        Mesh fishMesh; Matrix4x4 fishRoot; bool hasFish; Material[] fishMats;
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
            for (int k = 0; k < MatCount; k++) leafMatsNear[k] = NearCopy(leafMats[k]);
            for (int k = 0; k < 3; k++) { stemMatsNear[k] = NearCopy(stemMats[k]); headMatsNear[k] = NearCopy(headMats[k]); }
            rippleMat = River("ripple"); wakeMat = River("wake"); quad = MakeQuad();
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
            Generate();
            if (painted) BuildBuckets();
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
                                leaves.Add(new Leaf { pos = p, rot = Quaternion.Euler(0f, spin, 0f), radius = r, mesh = 4, mat = MPad, phase = R(0f, 6.28f) });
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
            if (hasFish)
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
        static float Ground(Vector3 p) => Mathf.Max(RiverCourse.GroundHeight(p.x, p.z), RiverCourse.WaterY - 0.6f);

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
            if (rnd.NextDouble() < L.old)
            {
                // an old leaf: gone ochre, shut, hanging from its navel
                leaves.Add(new Leaf { pos = top, rot = Tipped(face, R(0.1f, 0.5f), R(0f, 360f)), radius = radius * R(0.5f, 0.8f), mesh = 5, mat = MOld, phase = R(0f, 6.28f) });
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
            leaves.Add(new Leaf { pos = at, rot = Tipped(face, tilt, spin), radius = radius, mesh = mesh, mat = mat, phase = (float)rnd.NextDouble() * 6.28f });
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
            float zLo = cz - drawBehind, zHi = cz + drawAhead;

            Shader.SetGlobalFloat(LeafSwayId, painted && !perfOld ? 1f : 0f);
            Shader.SetGlobalFloat(WindBendId, windBend);
            Shader.SetGlobalFloat(LuluTimeId, t);
            Shader.SetGlobalFloat(CheapFromId, perfOld ? 0f : perfCheapFrom);
            UpdateHeroes();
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
                for (int s = 0; s < schools.Length; s++)
                {
                    var sch = schools[s];
                    if (Mathf.Abs(sch.z - cz) > 75f) continue;
                    Vector3 tan = RiverCourse.Tangent(sch.z), right = new Vector3(tan.z, 0f, -tan.x);
                    float room = Mathf.Max(RiverCourse.HalfWidth(sch.z) - 0.8f, 1f);
                    Vector3 home = RiverCourse.Center(sch.z) + right * (sch.across * room);
                    for (int k = sch.first; k < sch.first + sch.count; k++)
                    {
                        var f = swimmers[k];
                        float ph = sch.phase + (t - f.off.z) * sch.speed * 4f / Mathf.Max(sch.along, 1f);
                        float ca = Mathf.Cos(ph), sa = Mathf.Sin(ph), cb = Mathf.Cos(ph * sch.ratio + 1.3f), sb = Mathf.Sin(ph * sch.ratio + 1.3f);
                        Vector3 p = home + tan * (sa * sch.along) + right * (sb * sch.wide * room);
                        Vector3 heading = tan * (ca * sch.along) + right * (cb * sch.ratio * sch.wide * room);
                        if (sch.speed < 0f) heading = -heading;
                        if (heading.sqrMagnitude < 1e-4f) heading = tan;
                        heading.Normalize();
                        Vector3 side = new Vector3(heading.z, 0f, -heading.x);
                        p += side * (f.off.x + Mathf.Sin(t * 0.7f + k * 1.9f) * 0.06f);
                        Vector2 away = new Vector2(p.x - bp.x, p.z - bp.z);
                        float dist = away.magnitude;
                        if (dist < 2.2f) { away = dist > 0.01f ? away / dist : Vector2.right; p += new Vector3(away.x, 0f, away.y) * (2.2f - dist) * 0.8f; }
                        float bed = RiverCourse.GroundHeight(p.x, p.z);
                        if (RiverCourse.WaterY - bed < 0.3f) continue;
                        // just under the surface: they are drawn over the painted water (fish_* materials, queue 3001)
                        p.y = RiverCourse.WaterY - 0.03f - f.depth * 0.08f;
                        float wag = Mathf.Sin(t * (7f / f.size + 2f) + k * 2.3f) * 10f;
                        fishLists[sch.tone].Add(Matrix4x4.TRS(p, Quaternion.LookRotation(heading) * Quaternion.Euler(0f, wag, 0f), Vector3.one * f.size) * fishRoot);
                    }
                }
                // (on the Water layer: they lie on the surface and are not in its reflection)
                for (int k = 0; k < fishLists.Length; k++) Draw(fishMesh, fishMats[k], fishLists[k], false, RiverReflection.HiddenLayer);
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
        Material[] leafMatsNear = new Material[MatCount], stemMatsNear = new Material[3], headMatsNear = new Material[3];
        Material rippleMat, wakeMat; Mesh quad;
        readonly List<Matrix4x4> oarRings = new List<Matrix4x4>(16);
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
            foreach (var bk in buckets)
            {
                if (!bk.any || bk.z1 < zLo || bk.z0 > zHi) continue;
                bool near = perfClipAll || (bk.z1 > cz - nearBehind && bk.z0 < cz + nearAhead);
                bool shadowsHere = perfShadows == "all" || (perfShadows == "near" && bk.z1 > cz - shadowRange && bk.z0 < cz + shadowRange);
                Bounds bounds = perfNoBuckets ? big : bk.bounds;
                for (int s = 0; s < 6 * MatCount; s++)
                {
                    if (bk.leaf[s] == null) continue;
                    int mesh = s / MatCount, mat = s % MatCount;
                    Mesh m = mesh < 4 ? discMesh[mesh] : mesh == 4 ? padMesh : oldMesh;
                    DrawArray(m, near ? leafMatsNear[mat] : leafMats[mat], bk.leaf[s], bounds, leafShadows && shadowsHere && (mat == MMid || mat == MTall));
                }
                for (int s = 0; s < 3; s++) DrawArray(stemMesh, near ? stemMatsNear[s] : stemMats[s], bk.stem[s], bounds, false);
                if (bk.z0 < cz + rippleAhead && bk.z1 > cz - 15f && rippleMat != null)
                    DrawArray(quad, rippleMat, bk.ripples, new Bounds(bounds.center, bounds.size + Vector3.one * 4f), false);
            }

            // the flowers, buds and seed heads and their stems: per frame (they bow in the wind, J05)
            foreach (var list in stemLists) list.Clear();
            foreach (var list in headLists) list.Clear();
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
                Quaternion rot = bend * Quaternion.FromToRotation(Vector3.up, hd.up) * Quaternion.Euler(0f, hd.turn, 0f);
                headLists[hd.kind].Add(Matrix4x4.TRS(top, rot, Vector3.one * hd.scale) * headRoot[hd.kind]);
                Vector3 span = top - st.foot;
                float len = span.magnitude;
                if (len > 0.05f) stemLists[st.mat].Add(Matrix4x4.TRS(st.foot, Quaternion.FromToRotation(Vector3.up, span / len), new Vector3(st.width, len, st.width)) * stemRoot);
            }
            bool nearAll = perfClipAll;
            for (int k = 0; k < 3; k++) Draw(stemMesh, nearAll ? stemMatsNear[k] : stemMats[k], stemLists[k]);
            for (int k = 0; k < 3; k++) Draw(headMesh[k], headMatsNear[k], headLists[k]);

            // the boat: a ring where an oar's blade meets the water, and the faint V it trails
            if (boat == null) boat = FindFirstObjectByType<Boat>();
            if (boat != null && rippleMat != null)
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
                if (wakeMat != null && boat.Speed > 0.2f)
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
            float target = Game.I != null && Game.I.chapter == Chapter.River ? heroFlat : 0f;
            heroNow = Mathf.MoveTowards(heroNow, target, Time.unscaledDeltaTime * 1.5f);
            Shader.SetGlobalVector(HeroId, new Vector4(heroNow, heroShade, 0f, 0f));
            if (heroNow <= 0f || Time.unscaledTime < heroRetag) return;
            heroRetag = Time.unscaledTime + 2f;         // look again now and then: the models can be swapped (ArtSlots)
            heroBlock ??= new MaterialPropertyBlock();
            if (boat == null) boat = FindFirstObjectByType<Boat>();
            TagHero(boat != null ? boat.gameObject : null);
            TagHero(Game.I != null && Game.I.lulu != null ? Game.I.lulu.gameObject : null);
            var dog = FindFirstObjectByType<MechDog>();
            TagHero(dog != null ? dog.gameObject : null);
        }

        void TagHero(GameObject go)
        {
            if (go == null) return;
            foreach (var r in go.GetComponentsInChildren<Renderer>(true))
            {
                if (r is ParticleSystemRenderer) continue;
                r.GetPropertyBlock(heroBlock);             // keep what ArtSlots / MechDog put there (tint, glow)
                if (heroBlock.GetFloat(HeroPropId) < 0.5f) { heroBlock.SetFloat(HeroPropId, 1f); r.SetPropertyBlock(heroBlock); }
            }
        }

        void OnDisable()
        {
            Shader.SetGlobalVector(HeroId, Vector4.zero);
            heroNow = 0f;
            if (Game.I != null && Game.I.timeOfDay != null) Game.I.timeOfDay.underCanopy = 0f;      // the river is unloaded: open air again
            if (PostFX.I != null) PostFX.I.riverPaint = 0f;
            if (refl != null) { Destroy(refl.gameObject); refl = null; }
        }

        void OnEnable()
        {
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
