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
            // the rising spheres are light, not solid balls: small soft blue-violet orbs you can see through (the
            // reference scene's are translucent bubbles; ours were flat saturated discs, the loudest thing in frame)
            if (sphereMat == null)
            {
                sphereMat = new Material(Mats.AdditiveBase) { mainTexture = Texture2D.whiteTexture, enableInstancing = true };
                Mats.SetColor(sphereMat, new Color(0.30f, 0.30f, 0.80f, 0.55f));
            }
            fishMat = Mat(fishMat, new Color(0.2f, 0.36f, 0.36f));
            leafMat = Mat(leafMat, new Color(0.56f, 0.74f, 0.3f));               // yellow-green, lit from above
            leafDarkMat = Mat(leafDarkMat, new Color(0.24f, 0.46f, 0.3f));       // blue-green, in shade
            // the Blender models, by asset ID (Docs/art/ASSETS.md). Any that is missing keeps its greybox shape.
            foreach (var id in new[] { "plant_lotus_leaf", "plant_lotus_leaf_b", "plant_lotus_leaf_c", "plant_lotus_leaf_d", "plant_lotus_leaf_e" })
                if (AssetLibrary.Mesh(id, out var m, out var mat, out var toRoot)) leafModels.Add((m, mat, toRoot));
            hasFlower = AssetLibrary.Mesh("plant_lotus_flower", out flowerMesh, out flowerMat, out flowerRoot);
            hasBud = AssetLibrary.Mesh("plant_lotus_bud", out budMesh, out budMat, out budRoot);
            // The flowers are the light accents of the frame (LOOK_STUDY rule 7): in the reference they stay pale
            // peach even under the roof, where ours went a dull brown with every other shaded thing. Their own
            // copy of the material: the shade on them is lifted, and it keeps their hue without deepening it.
            if (hasFlower) flowerMat = Pale(flowerMat);
            if (hasBud) budMat = Pale(budMat);
            Generate();
        }

        // models (LeafModelHeight: where the leaf sits on its stem in the model; LeafModelRadius: its radius)
        const float LeafModelHeight = 4.9f, LeafModelRadius = 2.5f, FlowerModelHeight = 2.7f, BudModelHeight = 2.42f;
        readonly List<(Mesh mesh, Material mat, Matrix4x4 toRoot)> leafModels = new List<(Mesh, Material, Matrix4x4)>();
        readonly List<Matrix4x4>[] leafLists = { new List<Matrix4x4>(2048), new List<Matrix4x4>(2048), new List<Matrix4x4>(2048), new List<Matrix4x4>(2048), new List<Matrix4x4>(2048) };

        // lily pads on the water, and the shafts of sun that come down through the gaps in the roof
        readonly Mesh[] padMesh = new Mesh[2];
        readonly Matrix4x4[] padRoot = new Matrix4x4[2];
        Material padMat; bool hasPad;
        readonly List<Matrix4x4>[] padLists = { new List<Matrix4x4>(2048), new List<Matrix4x4>(2048) };
        Mesh shaftMesh; Matrix4x4 shaftRoot; Material shaftMat; bool hasShaft;
        readonly List<Vector4> shaftFeet = new List<Vector4>();          // xyz = where it lands on the water, w = its width
        Mesh flowerMesh, budMesh; Material flowerMat, budMat; Matrix4x4 flowerRoot, budRoot; bool hasFlower, hasBud;

        readonly Mesh[] stoneMesh = new Mesh[3];
        readonly Matrix4x4[] stoneRoot = new Matrix4x4[3];
        Material stoneMat; bool hasStone;
        readonly List<Matrix4x4>[] stoneLists = { new List<Matrix4x4>(2048), new List<Matrix4x4>(2048), new List<Matrix4x4>(2048) };

        // under the water (Roma, 2026-11-11: "能看到下面的鱼群和下面这些石子和一些隐隐约约的海草"): weed that leans with the
        // current, patches of moss on the bed, fish in schools
        struct Weed { public Vector3 pos; public float yaw; public Vector3 scale; public int v; }
        readonly List<Weed> weeds = new List<Weed>();
        readonly Mesh[] weedMesh = new Mesh[3];
        readonly Matrix4x4[] weedRoot = new Matrix4x4[3];
        readonly List<Matrix4x4>[] weedLists = { new List<Matrix4x4>(512), new List<Matrix4x4>(512), new List<Matrix4x4>(512) };
        Material weedMat; bool hasWeed;
        readonly Mesh[] bedMossMesh = new Mesh[2];
        readonly Matrix4x4[] bedMossRoot = new Matrix4x4[2];
        readonly List<Matrix4x4>[] bedMossLists = { new List<Matrix4x4>(2048), new List<Matrix4x4>(2048) };
        Material bedMossMat; bool hasBedMoss;

        struct School { public float z, across, speed, phase; public int first, count; }
        struct Swimmer { public Vector3 off; public float size, depth; public bool pale; }
        School[] schools; Swimmer[] swimmers;
        Mesh fishMesh; Matrix4x4 fishRoot; Material fishDarkMat, fishPaleMat; bool hasFish;
        Boat boat;
        readonly Mesh[] mossMesh = new Mesh[2], grassMesh = new Mesh[2];
        readonly Matrix4x4[] mossRoot = new Matrix4x4[2], grassRoot = new Matrix4x4[2];
        Material mossMat, grassMat; bool hasMoss, hasGrass;
        readonly List<Matrix4x4>[] mossLists = { new List<Matrix4x4>(1024), new List<Matrix4x4>(1024) };
        readonly List<Matrix4x4>[] grassLists = { new List<Matrix4x4>(2048), new List<Matrix4x4>(2048) };

        static Mesh Prim(PrimitiveType t) { var g = GameObject.CreatePrimitive(t); var m = g.GetComponent<MeshFilter>().sharedMesh; Destroy(g); return m; }

        static Material Pale(Material source)
        {
            var m = new Material(source) { enableInstancing = true };
            if (m.HasProperty("_ShadeTint")) m.SetColor("_ShadeTint", new Color(2.6f, 2.3f, 2.2f));
            if (m.HasProperty("_ShadeDeepen")) m.SetFloat("_ShadeDeepen", 0.15f);
            if (m.HasProperty("_Patch")) m.SetFloat("_Patch", 0.12f);
            return m;
        }

        /// <summary>A copy of a model's material for things that live under the roof's shade and under water:
        /// the shade on them is lifted so they stay readable against the pale bed.</summary>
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

        void Generate()
        {
            var rnd = new System.Random(11);
            float R(float lo, float hi) => lo + (float)rnd.NextDouble() * (hi - lo);

            // ---- the lotus roof, and the standing leaves that wall the banks ----
            // (spaced for leaves 6–9 m across: at the old spacing the bigger leaves brought a thicket of stems)
            for (float z = z0; z < RiverCourse.PoolZ + 20f; z += 3.6f)
            {
                float cover = RiverCourse.Canopy(z);
                Vector3 t = RiverCourse.Tangent(z), right = new Vector3(t.z, 0f, -t.x);
                float hw = RiverCourse.HalfWidth(z);
                float reach = hw + 13f;
                for (float across = -reach; across <= reach && cover > 0.01f; across += 4.6f)
                {
                    // one in seven is missing even at full cover: the gaps the light falls through
                    if (rnd.NextDouble() > cover * 0.86f) continue;
                    float ac = across + R(-1f, 1f);
                    // Over the middle of the stream two leaves in three are missing: a ribbon of sunlight runs down
                    // the water, the boat rides in it, and the banks on either side stand in the roof's shade.
                    // That is the reference scene's picture: dark at the edges, light where he is going.
                    if (Mathf.Abs(ac) < 2.6f && rnd.NextDouble() < 0.66) continue;
                    float over = Mathf.Clamp01(1f - Mathf.Abs(ac) / reach);               // higher over the middle: an arch
                    float zl = z + R(-1f, 1f);
                    Vector3 p = RiverCourse.Center(zl) + right * ac;
                    // well above his head and the camera's: the roof is a ceiling, not a curtain (STYLE §1: the
                    // water and the air under the leaves are the quiet area)
                    // Three storeys, not a scatter of heights (Roma, 2026-11-11: "我想要非常有层次感的那种场景"; the targets'
                    // leaves stand in clear tiers, each seen through the gaps of the one below). The low storey is
                    // the smallest leaves, just over his head; the middle is the roof proper; the high one is the
                    // biggest, far up, lit from behind, the bright ceiling the others are dark against.
                    double pick = rnd.NextDouble();
                    int storey = pick < 0.34 ? 0 : pick < 0.74 ? 1 : 2;
                    float[] storeyY = { 4.5f, 6.9f, 9.8f };
                    p.y = RiverCourse.WaterY + storeyY[storey] + R(-0.45f, 0.45f) + over * 1.4f;
                    float storeyRadius = storey == 0 ? R(2.6f, 3.4f) : storey == 1 ? R(3.4f, 4.6f) : R(4.6f, 6.2f);
                    int side = ac < 0f ? -1 : 1;
                    // every leaf stands on its own stem, straight up out of the water or the bank (LULU-river.jpg:
                    // slender uprights all around the boat). Only the lane the boat takes down the middle is kept
                    // clear: a leaf over it leans in a little from a stem at the lane's edge.
                    // 2.8 m either side, less the jitter: at 1.9 a stem now and then stood right at the bow, and one
                    // crossed a quarter of the frame close to the camera (flow sheet c3)
                    float footAc = side * Mathf.Max(Mathf.Abs(ac), 3.5f) + R(-0.3f, 0.3f);      // 3.5: the new stems curve and stand up to a metre off their mark
                    Vector3 foot = RiverCourse.Center(zl) + right * footAc + new Vector3(0f, 0f, R(-0.4f, 0.4f));
                    // down to the bed: the water is clear now, a stem that stopped just under the surface would show
                    foot.y = RiverCourse.GroundHeight(foot.x, foot.z) - 0.1f;
                    // 6 to 9 m across, as in the reference scene (they were 4 to 6): big enough to overlap their
                    // neighbours and close the sky, tipped more so that some show their lit tops and some their
                    // glowing undersides
                    leaves.Add(new Leaf { pos = p, stemBase = foot, radius = storeyRadius, tilt = R(-14f, 14f), yaw = R(0f, 360f), dark = rnd.NextDouble() < 0.45 });
                }
                // the bank walls: big leaves standing nearly upright just behind each bank, low enough to close the
                // gap under the roof (without them the foot of the tower shows between the roof and the ground)
                for (int side = -1; side <= 1; side += 2)
                    for (int row = 0; row < 6; row++)
                    {
                        // (past the roof, in the garden, they stand on in ones and twos: Roma, 2026-11-11, the banks
                        // must not be the same all along)
                        if (rnd.NextDouble() > Mathf.Max(cover, 0.22f + 0.2f * Mathf.PerlinNoise(z * 0.05f, side * 9f + 3f))) continue;
                        // set back from the water, low, tipped this way and that: a bank of leaves that frames the
                        // stream and closes the view under the roof, without hanging into the water. The last two
                        // rows stand far back and tall: with the air between, they are the pale wall that shuts
                        // out the sky and the valley's edge (run look2b: sky and a bare hill showed at the sides).
                        float setBack = row < 4 ? 1.8f + row * 2.6f : 13f + (row - 4) * 6.5f;
                        Vector3 p = RiverCourse.Edge(z + R(-1f, 1f), side, -(setBack + R(0f, 1.2f)));
                        Vector3 foot = new Vector3(p.x, RiverCourse.GroundHeight(p.x, p.z) - 0.1f, p.z);      // the banks roll now
                        p.y = foot.y + 0.1f + R(1.4f, 2.6f) + row * 1.6f;
                        float tip = row == 0 ? -R(25f, 45f) * side : R(-50f, 50f);      // the front row leans away from the water
                        // a wall of big leaves at four depths behind each bank (the reference scene's "outer_wall" is
                        // three hundred of them): the further rows are larger, so the wall rises as it goes back
                        leaves.Add(new Leaf { pos = p, stemBase = foot, radius = R(1.6f, 2.6f) * (0.6f + row * 0.28f), tilt = Mathf.Abs(tip) < 31f ? 31f * Mathf.Sign(tip + 0.01f) : tip, yaw = RiverCourse.Yaw(z) + R(-40f, 40f), dark = row >= 1 || rnd.NextDouble() < 0.5 });
                    }
            }

            // ---- lotus flowers along both banks, the whole length ----
            // ---- low leaves reaching out over the stream from either bank ----
            // The reference scene's foreground is a few very large dark leaves across the top and sides of the
            // frame, close to the eye. These hang just above the camera's height (it rides about 1.9 m over the
            // water), a little way in from each bank, so the boat passes under them one after another and each
            // crosses the upper frame as a big shape seen from below: dark if it is in the roof's shade, glowing
            // if the sun is on it.
            for (float z = z0 + 8f; z < RiverCourse.RowEndZ + 40f; z += 3.6f)
            {
                if (RiverCourse.Canopy(z) < 0.5f) break;
                for (int side = -1; side <= 1; side += 2)
                {
                    if (rnd.NextDouble() > 0.16) continue;         // one every twenty metres or so a side: an accent, not a tunnel
                    Vector3 t = RiverCourse.Tangent(z), right = new Vector3(t.z, 0f, -t.x);
                    // (further out and higher than before, and smaller: the camera rides higher now that it looks
                    // down into the water, and one of these filled the left half of the frame in run river6)
                    Vector3 p = RiverCourse.Center(z) + right * (side * R(3.8f, 5.4f));
                    p.y = RiverCourse.WaterY + R(4.0f, 4.9f);
                    Vector3 foot = RiverCourse.Edge(z + R(-1f, 1f), side, -R(0.2f, 1.2f));
                    foot.y = RiverCourse.GroundHeight(foot.x, foot.z) - 0.1f;
                    leaves.Add(new Leaf { pos = p, stemBase = foot, radius = R(2.0f, 2.9f), tilt = R(-18f, 18f), yaw = R(0f, 360f), dark = true });
                }
            }

            // Fewer than before and much bigger: a lotus here is as wide as he is tall and stands over his head (in
            // the reference scene the flowers are the largest warm shapes in the frame). Some stand right at the
            // water's edge, where the boat passes under them.
            for (float z = z0; z < z1; z += 2.4f)
                for (int side = -1; side <= 1; side += 2)
                {
                    bool atEdge = rnd.NextDouble() < 0.35;
                    Vector3 p = RiverCourse.Edge(z + R(0f, 2.4f), side, atEdge ? R(-0.3f, 0.5f) : -R(0.6f, 6f));
                    p.y = RiverCourse.GroundHeight(p.x, p.z) - 0.05f;
                    flowerBase.Add(p);
                    flowerH.Add(atEdge ? R(2.6f, 4.4f) : R(2.2f, 5.2f));
                }

            // ---- the banks themselves: mounds of moss and tufts of grass, so that no bare ground shows ----
            // (the reference scene has no flat bank anywhere; ours was one plain green slope, the emptiest thing
            // in the frame). They never move, so their matrices are made once.
            hasMoss = AssetLibrary.Mesh("plant_moss_mound", out mossMesh[0], out mossMat, out mossRoot[0]) & AssetLibrary.Mesh("plant_moss_mound_b", out mossMesh[1], out _, out mossRoot[1]);
            hasGrass = AssetLibrary.Mesh("plant_grass", out grassMesh[0], out grassMat, out grassRoot[0]) & AssetLibrary.Mesh("plant_grass_b", out grassMesh[1], out _, out grassRoot[1]);
            for (float z = z0; z < z1; z += 1.5f)
            {
                float thick = Mathf.Lerp(0.35f, 1f, RiverCourse.Canopy(z));              // thinner along the open river
                for (int side = -1; side <= 1; side += 2)
                {
                    // (in runs along the bank, with gaps: where a slow noise says so. They were everywhere, at even
                    // spacing, and hid what the bank is made of.)
                    if (hasMoss && rnd.NextDouble() < 0.85 * thick * Mathf.SmoothStep(0.35f, 0.65f, Mathf.PerlinNoise(z * 0.06f + 3f, side * 21f + 50f)))
                    {
                        Vector3 p = RiverCourse.Edge(z + R(0f, 1.5f), side, -R(-0.2f, 7f));
                        p.y = Mathf.Max(RiverCourse.GroundHeight(p.x, p.z), RiverCourse.WaterY - 0.25f) - 0.12f;
                        float s = R(1.1f, 3.4f);
                        int v = rnd.Next(2);
                        mossLists[v].Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, R(0f, 360f), 0f), new Vector3(s, s * R(0.7f, 1.3f), s)) * mossRoot[v]);
                    }
                    for (int k = 0; k < 2; k++)
                    {
                        if (!hasGrass || rnd.NextDouble() > thick) continue;
                        // from out in the shallows to well up the bank: grass in the water is what takes the line
                        // out of the shore (target_river_5_bank.png)
                        Vector3 p = RiverCourse.Edge(z + R(0f, 1.5f), side, R(-6f, 1.3f));
                        p.y = RiverCourse.GroundHeight(p.x, p.z) - 0.03f;
                        if (p.y < RiverCourse.WaterY - 0.5f) continue;
                        float s = R(0.9f, 2.2f);
                        int v = rnd.Next(2);
                        grassLists[v].Add(Matrix4x4.TRS(p, Quaternion.Euler(R(-8f, 8f), R(0f, 360f), 0f), Vector3.one * s) * grassRoot[v]);
                    }
                }
            }

            // ---- lily pads: the layer at the water itself ----
            // Small round leaves lying on the surface, in drifts along both banks and now and then out in the
            // stream. Each throws its shadow on the bed through the clear water: that pair, pad and shadow, is what
            // shows how deep the water is (target_river_4_clear_water.png).
            hasPad = AssetLibrary.Mesh("plant_lily_pad", out padMesh[0], out padMat, out padRoot[0]) & AssetLibrary.Mesh("plant_lily_pad_b", out padMesh[1], out _, out padRoot[1]);
            if (hasPad)
            {
                // Spread over the whole water, bank to bank and into the coves, not in clumps (Roma, 2026-11-11:
                // "要有 populated 一点，而不是让它团聚在一起"; the target's pads are small and everywhere, a little
                // thicker here, a little thinner there). Mostly small; thinner down the boat's own line.
                var rp = new System.Random(61);
                float P(float lo, float hi) => lo + (float)rp.NextDouble() * (hi - lo);
                int count = 0;
                for (float z = z0 + 4f; z < z1; z += 0.45f)
                    for (int k = 0; k < 4; k++)
                    {
                        float u = P(-1f, 1f);
                        Vector3 p = RiverCourse.At(z + P(0f, 0.45f), u);
                        float thick = Mathf.Lerp(0.3f, 1f, Mathf.PerlinNoise(p.x * 0.09f + 13f, p.z * 0.09f));
                        if (Mathf.Abs(RiverCourse.Across(p)) < 1.5f) thick *= 0.4f;
                        if (rp.NextDouble() > thick) continue;
                        if (RiverCourse.GroundHeight(p.x, p.z) > RiverCourse.WaterY - 0.06f) continue;      // on the water, not the bank
                        p.y = RiverCourse.WaterY + 0.058f + (count++ % 16) * 0.0004f;
                        float s = rp.NextDouble() < 0.12 ? P(0.7f, 1.05f) : P(0.22f, 0.6f);
                        int v = rp.Next(2);
                        padLists[v].Add(Matrix4x4.TRS(p, Quaternion.Euler(0f, P(0f, 360f), 0f), new Vector3(s, 1f, s)) * padRoot[v]);
                    }
            }

            // ---- shafts of sun through the gaps ----
            // Where the roof is open over the middle of the stream the light comes down in a shaft you can see
            // (the first target's slanting rays): one every ten metres or so, landing on the water in the sun's ribbon.
            hasShaft = AssetLibrary.Mesh("fx_light_shaft", out shaftMesh, out _, out shaftRoot);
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

            // ---- stones on the bed ----
            // The water is clear (Roma, 2026-11-11): what lies under it is half the picture. Pebbles scattered over
            // the pale sand, thicker towards the banks, with here and there a few bigger stones together. They are
            // the things the eye measures the water's depth by.
            // (env_river_stone: pale flat-topped stones of a few planes, made to be seen from above through the
            // water. The wasteland's env_rock, tinted dark, was a scatter of dark blobs.)
            hasStone = AssetLibrary.Mesh("env_river_stone", out stoneMesh[0], out var stoneShared, out stoneRoot[0]) & AssetLibrary.Mesh("env_river_stone_b", out stoneMesh[1], out _, out stoneRoot[1]) & AssetLibrary.Mesh("env_river_stone_c", out stoneMesh[2], out _, out stoneRoot[2]);
            if (hasStone)
            {
                // their own copy of the material: under the roof's shade they stay readable
                stoneMat = new Material(stoneShared) { enableInstancing = true };
                if (stoneMat.HasProperty("_ShadeTint")) stoneMat.SetColor("_ShadeTint", new Color(1.5f, 1.5f, 1.35f));
                if (stoneMat.HasProperty("_ShadeDeepen")) stoneMat.SetFloat("_ShadeDeepen", 0.1f);
                if (stoneMat.HasProperty("_AirMax")) stoneMat.SetFloat("_AirMax", 0.5f);
                // (The pebbles and the flat stones are painted on the bed now, Lulu/RiverGround. Models only for the
                // stones big enough to stand up off it: one every couple of metres, anywhere across the stream.)
                for (float z = z0; z < z1; z += 1.5f)
                {
                    Vector3 q = RiverCourse.At(z + R(0f, 1.5f), R(-1f, 1f));
                    float s = R(0.4f, 1.0f);
                    q.y = RiverCourse.GroundHeight(q.x, q.z) - 0.05f * s;
                    if (q.y > RiverCourse.WaterY - 0.1f) continue;                  // only under water
                    int v = rnd.Next(3);
                    stoneLists[v].Add(Matrix4x4.TRS(q, Quaternion.Euler(R(-12f, 12f), R(0f, 360f), R(-12f, 12f)), new Vector3(s, s * R(0.6f, 1.0f), s)) * stoneRoot[v]);
                }
                // now and then a few boulders at the water's edge, standing out of it: the stones of the target
                // picture that the lily pads gather round. Never in the channel.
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

            // ---- weed and moss on the bed ----
            // Faint, in patches, never a lawn: where a slow noise says so, clumps of ribbon weed stand on the bed
            // and lean with the current, their tips well under the surface; elsewhere flat patches of moss break
            // the sand's one colour. The same green family as everything else here.
            {
                var rw = new System.Random(31);
                float W(float lo, float hi) => lo + (float)rw.NextDouble() * (hi - lo);
                hasWeed = AssetLibrary.Mesh("plant_water_weed", out weedMesh[0], out weedMat, out weedRoot[0]) & AssetLibrary.Mesh("plant_water_weed_b", out weedMesh[1], out _, out weedRoot[1]) & AssetLibrary.Mesh("plant_water_weed_c", out weedMesh[2], out _, out weedRoot[2]);
                hasBedMoss = AssetLibrary.Mesh("plant_bed_moss", out bedMossMesh[0], out bedMossMat, out bedMossRoot[0]) & AssetLibrary.Mesh("plant_bed_moss_b", out bedMossMesh[1], out _, out bedMossRoot[1]);
                if (hasWeed) weedMat = UnderWater(weedMat);
                if (hasBedMoss) bedMossMat = UnderWater(bedMossMat);
                hasBedMoss = false;        // the moss on the bed is painted now (Lulu/RiverGround); the model is kept, unused
                for (float z = z0 + 2f; z < z1; z += 0.8f)
                {
                    for (int k = 0; k < 2; k++)
                    {
                        Vector3 p = RiverCourse.At(z + W(0f, 0.8f), W(-1f, 1f));
                        float depth = RiverCourse.WaterY - RiverCourse.GroundHeight(p.x, p.z);
                        if (depth < 0.3f) continue;
                        // everywhere, thinner here and thicker there; not in separate clumps
                        float patch = Mathf.Lerp(0.12f, 0.6f, Mathf.PerlinNoise(p.x * 0.11f + 40f, p.z * 0.11f));
                        float mossPatch = Mathf.PerlinNoise(p.x * 0.07f + 90f, p.z * 0.07f + 17f);
                        if (hasWeed && depth > 0.6f && rw.NextDouble() < patch)
                        {
                            float tall = Mathf.Min(W(0.6f, 1.6f), depth - 0.3f);
                            float wide = W(0.8f, 1.5f);
                            weeds.Add(new Weed { pos = new Vector3(p.x, RiverCourse.WaterY - depth - 0.03f, p.z), yaw = RiverCourse.Yaw(z) + W(-30f, 30f), scale = new Vector3(wide, tall, wide), v = rw.Next(3) });
                        }
                        else if (hasBedMoss && mossPatch > 0.5f && rw.NextDouble() < 0.6)
                        {
                            float s = W(0.5f, 2.2f);
                            // lying on the bed's own slope
                            float e = 0.4f;
                            var n = new Vector3(RiverCourse.GroundHeight(p.x - e, p.z) - RiverCourse.GroundHeight(p.x + e, p.z), 2f * e, RiverCourse.GroundHeight(p.x, p.z - e) - RiverCourse.GroundHeight(p.x, p.z + e)).normalized;
                            int v = rw.Next(2);
                            bedMossLists[v].Add(Matrix4x4.TRS(new Vector3(p.x, RiverCourse.WaterY - depth + 0.07f, p.z)      /* the bed's sand skin lies 4 cm over the ground */, Quaternion.FromToRotation(Vector3.up, n) * Quaternion.Euler(0f, W(0f, 360f), 0f), new Vector3(s, 1f, s * W(0.7f, 1.3f))) * bedMossRoot[v]);
                        }
                    }
                }
            }

            // ---- fish, in schools ----
            // A school keeps together and goes the way the river goes, towards the tower, wandering from side to
            // side; each fish weaves a little in its place. Mostly dark backs over the pale bed, each with its
            // shadow under it; one in nine is pale. A few big slow ones go alone in the deep of the channel.
            hasFish = AssetLibrary.Mesh("prop_fish", out fishMesh, out var fishShared, out fishRoot);
            if (hasFish)
            {
                fishDarkMat = UnderWater(fishShared);
                fishDarkMat.SetColor("_BaseColor", new Color(0.30f, 0.44f, 0.46f));
                fishPaleMat = Pale(fishShared);
                fishPaleMat.SetColor("_BaseColor", new Color(1f, 0.86f, 0.74f));
                var rf = new System.Random(47);
                float F(float lo, float hi) => lo + (float)rf.NextDouble() * (hi - lo);
                var sc = new List<School>(); var sw = new List<Swimmer>();
                // (Roma, 2026-11-11: spread out, not bunched. They were 110 tight schools of 7 to 18. Now 560 loose
                // groups of one to four, each fish metres from the next, so there are fish everywhere he looks.)
                for (int i = 0; i < 560; i++)
                {
                    bool big = i % 14 == 13;
                    int n = big ? 1 : rf.Next(1, 5);
                    sc.Add(new School { z = Mathf.Lerp(z0, z1, (i + F(0f, 1f)) / 560f), across = big ? F(-0.25f, 0.25f) : F(-0.85f, 0.85f), speed = big ? F(0.4f, 0.7f) : F(0.6f, 1.5f), phase = F(0f, 6.28f), first = sw.Count, count = n });
                    float spread = 1.6f;
                    for (int k = 0; k < n; k++)
                        sw.Add(new Swimmer
                        {
                            off = big ? Vector3.zero : new Vector3(F(-1f, 1f) * spread, 0f, F(-1f, 1f) * spread * 1.8f),
                            size = big ? F(2.4f, 3.2f) : F(0.85f, 1.5f),
                            depth = big ? F(0.2f, 0.4f) : F(0.25f, 0.8f),
                            pale = !big && rf.Next(9) == 0,
                        });
                }
                schools = sc.ToArray(); swimmers = sw.ToArray();
            }

            spheres = new Vector3[300]; sphereSpeed = new float[300];
            for (int i = 0; i < spheres.Length; i++)
            {
                float z = Mathf.Lerp(z0, z1, (float)rnd.NextDouble());
                spheres[i] = new Vector3(RiverCourse.CenterX(z) + R(-1f, 1f) * (RiverCourse.HalfWidth(z) + 10f), RiverCourse.BankY + R(0f, 30f), z);
                sphereSpeed[i] = R(0.2f, 0.6f);
            }
            fish = new Vector3[hasFish ? 0 : 260];          // the greybox capsules, only if the model is missing
            for (int i = 0; i < fish.Length; i++)
                fish[i] = new Vector3(R(-1f, 1f), RiverCourse.WaterY - R(0.3f, 0.9f), Mathf.Lerp(z0, z1, (float)rnd.NextDouble()));
        }

        void Update()
        {
            float t = Time.time, dt = Time.deltaTime;
            var cam = Camera.main; float cz = cam != null ? cam.transform.position.z : 0f;

            // leaves: a disc and a stem each; the roof sways a little, all one way (STYLE §5)
            a.Clear(); b.Clear(); c.Clear();
            foreach (var list in leafLists) list.Clear();
            for (int i = 0; i < leaves.Count; i++)
            {
                var l = leaves[i];
                if (Mathf.Abs(l.pos.z - cz) > 220f) continue;
                float sway = Mathf.Sin(t * 0.6f + l.pos.z * 0.11f + l.pos.x * 0.07f) * 2.5f + windBend * 14f;
                if (leafModels.Count > 0)
                {
                    // the model is a leaf on its stem, foot at the origin: stand it on the leaf's foot, lean it so
                    // the leaf ends where the layout wants it, and scale it to the leaf's size
                    Vector3 reach = l.pos - l.stemBase;
                    bool standing = Mathf.Abs(l.tilt) > 30f;                    // the bank walls: tipped right over
                    Quaternion lean = standing ? Quaternion.Euler(0f, l.yaw, l.tilt) : Quaternion.FromToRotation(Vector3.up, reach.normalized) * Quaternion.Euler(sway, l.yaw, 0f);
                    float wide = l.radius / LeafModelRadius;
                    float tall = standing ? wide : reach.magnitude / LeafModelHeight;
                    int v = i % leafModels.Count;
                    leafLists[v].Add(Matrix4x4.TRS(l.stemBase, lean, new Vector3(wide, tall, wide)) * leafModels[v].toRoot);
                    continue;
                }
                Quaternion rot = Quaternion.Euler(sway, l.yaw, l.tilt);
                var m = Matrix4x4.TRS(l.pos, rot, new Vector3(l.radius * 2f, 0.03f, l.radius * 2f));
                (l.dark ? b : a).Add(m);
                Vector3 span = l.pos - l.stemBase;
                c.Add(Matrix4x4.TRS(l.stemBase + span * 0.5f, Quaternion.LookRotation(span.normalized), new Vector3(0.12f, 0.12f, span.magnitude)));
            }
            // The roof casts its shadow. Without it everything under the leaves stood in full sun and the stream had
            // no shade, so no depth: this one switch is most of the difference from the reference scene.
            Draw(disc, leafMat, a, true);
            Draw(disc, leafDarkMat, b, true);
            Draw(cube, stemMat, c, true);
            for (int v = 0; v < leafModels.Count; v++) Draw(leafModels[v].mesh, leafModels[v].mat, leafLists[v], true);

            for (int v = 0; v < 2; v++)
            {
                if (hasMoss) DrawNear(mossMesh[v], mossMat, mossLists[v], cz, 170f);
                if (hasGrass) DrawNear(grassMesh[v], grassMat, grassLists[v], cz, 110f);
                if (hasPad) DrawNear(padMesh[v], padMat, padLists[v], cz, 100f, true);
                if (hasBedMoss) DrawNear(bedMossMesh[v], bedMossMat, bedMossLists[v], cz, 70f);
            }
            if (hasStone) for (int v = 0; v < 3; v++) DrawNear(stoneMesh[v], stoneMat, stoneLists[v], cz, 80f, true);

            // weed: every clump rocks slowly on its root, a wave of it passing down the stream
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
                a.Clear(); b.Clear();
                for (int s = 0; s < schools.Length; s++)
                {
                    schools[s].z += schools[s].speed * dt;
                    if (schools[s].z > z1) schools[s].z = z0;
                    var sch = schools[s];
                    if (Mathf.Abs(sch.z - cz) > 70f) continue;
                    Vector3 tan = RiverCourse.Tangent(sch.z), right = new Vector3(tan.z, 0f, -tan.x);
                    float wander = Mathf.Clamp(sch.across + Mathf.Sin(t * 0.17f + sch.phase) * 0.35f, -0.9f, 0.9f);
                    Vector3 centre = RiverCourse.Center(sch.z) + right * (wander * (RiverCourse.HalfWidth(sch.z) - 1f));
                    float turn = Mathf.Cos(t * 0.17f + sch.phase) * 14f;               // the school turns as it wanders
                    for (int k = sch.first; k < sch.first + sch.count; k++)
                    {
                        var f = swimmers[k];
                        Vector3 p = centre + right * (f.off.x + Mathf.Sin(t * 0.7f + k * 1.9f) * 0.12f) + tan * (f.off.z + Mathf.Sin(t * 0.5f + k * 1.3f) * 0.22f);
                        // they keep clear of the boat: the school parts round it and closes again behind
                        Vector2 away = new Vector2(p.x - bp.x, p.z - bp.z);
                        float dist = away.magnitude;
                        if (dist < 2.4f) { away = dist > 0.01f ? away / dist : Vector2.right; p += new Vector3(away.x, 0f, away.y) * (2.4f - dist) * 0.8f; }
                        float bed = RiverCourse.GroundHeight(p.x, p.z);
                        float room = RiverCourse.WaterY - bed;
                        if (room < 0.4f) continue;
                        p.y = Mathf.Lerp(bed + 0.14f, RiverCourse.WaterY - 0.2f, f.depth);
                        float wag = Mathf.Sin(t * (9f / f.size + 2f) + k * 2.3f) * 9f;
                        (f.pale ? b : a).Add(Matrix4x4.TRS(p, Quaternion.LookRotation(tan) * Quaternion.Euler(0f, turn + wag, 0f), Vector3.one * f.size) * fishRoot);
                    }
                }
                Draw(fishMesh, fishDarkMat, a, true);
                Draw(fishMesh, fishPaleMat, b, true);
            }
            if (hasShaft && Game.I != null && Game.I.timeOfDay != null && Game.I.timeOfDay.sun != null)
            {
                // they lean the way the sun stands, so they follow it through the chapter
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

            // tell the sky how much roof is overhead: the air under it is close and green-gold (TimeOfDay)
            if (Game.I != null && Game.I.timeOfDay != null)
            {
                float under = RiverCourse.Canopy(cz) * Mathf.InverseLerp(464f, 486f, cz);
                Game.I.timeOfDay.underCanopy = Mathf.MoveTowards(Game.I.timeOfDay.underCanopy, under, dt * 0.5f);
            }

            // flowers: stem and head; they bow together in the wind and ripple as the fireflies pass
            c.Clear(); d.Clear(); a.Clear(); b.Clear();
            for (int i = 0; i < flowerBase.Count; i++)
            {
                Vector3 p = flowerBase[i];
                if (Mathf.Abs(p.z - cz) > 220f) continue;
                float h = flowerH[i];
                float sway = Mathf.Sin(t * 0.9f + p.z * 0.2f) * 4f;
                float bendDeg = windBend * 55f + Mathf.Sin(t * 6f + i) * windBend * 6f;
                float ripple = Mathf.Exp(-Mathf.Abs(p.z - rippleZ) * 0.08f) * 20f * Mathf.Sin(t * 4f - p.z * 0.4f);
                Quaternion rot = Quaternion.Euler(-(bendDeg + ripple * 0.3f), 0, sway * Mathf.Sign(p.x - RiverCourse.CenterX(p.z)));
                // one in three is still a bud; each turned its own way
                bool bud = i % 3 == 0;
                if (bud ? hasBud : hasFlower)
                {
                    Quaternion turned = rot * Quaternion.Euler(0f, i * 73f, 0f);
                    if (bud) b.Add(Matrix4x4.TRS(p, turned, Vector3.one * (h / BudModelHeight)) * budRoot);
                    else a.Add(Matrix4x4.TRS(p, turned, Vector3.one * (h / FlowerModelHeight)) * flowerRoot);
                    continue;
                }
                c.Add(Matrix4x4.TRS(p + rot * Vector3.up * h * 0.5f, rot, new Vector3(0.06f, h, 0.06f)));
                d.Add(Matrix4x4.TRS(p + rot * Vector3.up * h, rot, Vector3.one * (0.42f + Mathf.Abs(ripple) * 0.01f)));
            }
            Draw(cube, stemMat, c);
            Draw(sphere, headMat, d);
            if (hasFlower) Draw(flowerMesh, flowerMat, a, true);
            if (hasBud) Draw(budMesh, budMat, b, true);

            a.Clear();
            for (int i = 0; i < spheres.Length; i++)
            {
                spheres[i].y += sphereSpeed[i] * dt;
                if (spheres[i].y > RiverCourse.BankY + 40f) spheres[i].y = RiverCourse.WaterY + 0.3f;
                // under the roof they stay below the leaves: they are part of what the light falls on
                float ceiling = Mathf.Lerp(RiverCourse.BankY + 40f, RiverCourse.WaterY + 4.2f, RiverCourse.Canopy(spheres[i].z));
                if (spheres[i].y > ceiling) spheres[i].y = RiverCourse.WaterY + 0.3f;
                if (Mathf.Abs(spheres[i].z - cz) < 260f) a.Add(Matrix4x4.TRS(spheres[i], Quaternion.identity, Vector3.one * (0.22f + (i % 5) * 0.07f)));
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

        /// <summary>Draws the part of a fixed list that lies within `range` metres of the camera along the river.</summary>
        void DrawNear(Mesh mesh, Material mat, List<Matrix4x4> all, float cz, float range, bool shadows = false)
        {
            d.Clear();
            for (int i = 0; i < all.Count; i++)
                if (Mathf.Abs(all[i].m23 - cz) < range) d.Add(all[i]);
            Draw(mesh, mat, d, shadows);
        }

        void OnDisable()
        {
            if (Game.I != null && Game.I.timeOfDay != null) Game.I.timeOfDay.underCanopy = 0f;      // the river is unloaded: open air again
        }

        void Draw(Mesh mesh, Material mat, List<Matrix4x4> m, bool shadows = false)
        {
            if (m.Count == 0 || mesh == null || mat == null) return;
            var rp = new RenderParams(mat) { shadowCastingMode = shadows ? UnityEngine.Rendering.ShadowCastingMode.On : UnityEngine.Rendering.ShadowCastingMode.Off, receiveShadows = true, worldBounds = new Bounds(new Vector3(0, 10, (z0 + z1) * 0.5f), new Vector3(240, 120, z1 - z0 + 100)) };
            for (int s = 0; s < m.Count; s += 1023)
            {
                int n = Mathf.Min(1023, m.Count - s);
                m.CopyTo(s, buf, 0, n);
                Graphics.RenderMeshInstanced(rp, mesh, 0, buf, n);
            }
        }
    }
}
