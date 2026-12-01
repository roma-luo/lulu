using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lulu
{
    /// <summary>
    /// The alpine meadow's grass and flowers (91_AlpineLab; Docs/ALPINE_UNITY.md; blender_desert/unity_export/FORMAT.md
    /// §5, §6). The ground round the camera is cut into square cells; each cell is filled once (and again only when the
    /// camera has come much nearer or gone much farther) with instance matrices drawn by Graphics.RenderMeshInstanced.
    /// Blender scatters per shot: a near disc (near_grass / near_flower per m2 out to `near` m) and a far fan whose
    /// density falls with the square of the distance out to `far` m, plants growing with distance (1 + r / grow). Here
    /// the same density law runs round the whole camera. Where: the masks' A (can grow), R (flowers), G (thin
    /// patches), B (tall stands); the height: a ray down on the floor collider (the height map where it misses).
    /// Every candidate point is hashed from its cell and index, so a denser refill keeps the plants a sparser one had.
    /// The numbers are set by AlpineDirector (JSON scatter + -alpine-tune unity.flora.*).
    /// (2026-12-01, Roma: the meadow's edge, the colours) Three things on top, each with its own switch (all off = the old
    /// meadow exactly, Tools/alpine/ch1_flora_legacy.json):
    ///   softEdge  the mask's A becomes a signed distance to the meadow's edge (metres, + inside), so the edge is pushed in
    ///             and out by a low noise and a per-point dither (tongues, not a pixel line); near the edge the plants thin
    ///             and shrink.
    ///   edgeOn    beyond the edge a band in three layers: (1) the meadow going on, mostly grass; (2) taller, darker tufts
    ///             (the grass tufts again with a darker material), few flowers; (3) sparse tufts and stones up to the rock.
    ///             Its width, density and slope limit are parameters; heights come from the floor collider or, where it
    ///             has none, from the height map.
    ///   paletteOn the flowers are chosen by palette (pink, white, yellow, lilac: the pink shapes are recoloured for the
    ///             others), each palette weighted by its own low noise field (patches and bands that run into each other)
    ///             and by a mix that changes along the route (the meadow s &lt; zoneS.x, the flower sea s &gt; zoneS.y).
    /// </summary>
    public class AlpineFlora : MonoBehaviour
    {
        public AlpineFloraSet set;
        public Texture2D masks, heightMap;
        public Vector4 maskBounds = new Vector4(-198.047f, 106f, -420f, 400f);   // x min, x max, z min, z max
        public Vector2 heightRange = new Vector2(-263.228f, 196.982f);
        public int floorLayer = 8;

        [Header("Where and how many")]
        public float cellSize = 8f;
        public float maxDist = 160f;
        public float nearR = 14f;
        public float nearGrass = 60f;
        public float nearFlower = 12f;
        [Tooltip("Far grass density at nearR, as a share of nearGrass (falls with 1/r^2 beyond)")] public float farGrassK = 1f;
        [Tooltip("Far flower candidates at nearR, as a share of nearFlower")] public float farFlowerK = 1.75f;
        public float density = 1f, grassDensity = 1f, flowerDensity = 1f;
        public float flowerBase = 0.12f, maskGain = 3.2f, flowerProbK = 1.5f;
        public float patchKeep = 0.85f;
        public Vector2 grassTall = new Vector2(0.8f, 1.45f);
        [Header("Size and pose")]
        public Vector2 grassScale = new Vector2(0.55f, 1f);
        public Vector2 grassStretch = new Vector2(0.8f, 1.2f);
        public Vector2 flowerScale = new Vector2(0.4f, 1.1f);
        public float flowerPow = 1.8f, headK = 1.45f, grow = 220f, flowerFarScale = 1f;
        public float yawJitter = 50f, grassTiltRad = 0.1f, flowerTiltRad = 0.08f;
        [Tooltip("Yaw (deg, from +z toward +x) the flowers' +z turns to: the sun's")] public float sunYaw = 35f;
        public float sink = 0.01f;
        public float[] flowerWeights = { 26, 24, 13, 22, 5, 3 };
        public string[] flowerNames = { "flower_coral", "flower_rose", "flower_crimson", "flower_coralrose", "flower_white", "flower_yellow" };
        public string[] grassNames = { "grass_tuft_1", "grass_tuft_2", "grass_tuft_3", "grass_tuft_4" };
        [Header("Budget")]
        public int maxInstances = 600000;
        [Tooltip("Milliseconds per frame spent filling cells (0 = no limit: everything in one frame)")] public float buildMs = 4f;
        [Tooltip("Where the ray misses the collider, use the height map beyond this distance (m); < 0 never")] public float heightFallbackFrom = 30f;
        public bool drawGrass = true, drawFlowers = true;
        [Tooltip("Flowers in cells farther than this (m) draw their petals only (0 = always every part)")] public float petalsOnlyFrom = 30f;
        [Tooltip("From here (m) the plants thin to farThin of the density and grow by 1/sqrt(farThin)")] public float farThinFrom = 140f;
        public float farThin = 0.4f;
        public bool receiveShadows = true;

        [Header("The meadow's edge (soft)")]
        [Tooltip("The mask's A as a distance to the edge, pushed by noise and dither (off = the old A < 0.5 cut)")] public bool softEdge = true;
        [Tooltip("How far (m) the low noise pushes the edge in and out")] public float edgeNoise = 7f;
        [Tooltip("The edge noise's size (m)")] public float edgeNoiseScale = 16f;
        [Tooltip("Per point, the edge moves up to this (m) at random: a ragged, not a drawn line")] public float edgeDither = 1.5f;
        [Tooltip("Inside the edge, over this many metres the plants come up to their full number and height")] public float edgeSoft = 4f;
        [Tooltip("At the edge itself: this share of the plants is kept")] public float edgeThin = 0.45f;
        [Tooltip("At the edge itself: the grass is this tall (x), the flowers this big (sqrt)")] public float edgeShrink = 0.55f;

        [Header("The band beyond the edge")]
        public bool edgeOn = true;
        [Tooltip("The meadow (and so the band) starts this many metres inside the masks' edge: the masks mostly end at the rock's foot, so a band beyond them stood under the rock")] public float edgeInset = 12f;
        [Tooltip("The inset only at the valley's sides: full from the route's walkable half width out, none this many metres inside it")] public float edgeInsetFade = 15f;
        [Tooltip("The three layers' widths (m): the meadow going on, the tall dark tufts, sparse tufts and stones")] public Vector3 edgeW = new Vector3(6f, 8f, 14f);
        [Tooltip("The widths vary by +- this share with a low noise")] public float edgeWidthNoise = 0.5f;
        [Tooltip("Clumps: the band's density x (1 - this .. 1) by a low noise")] public float edgeClump = 0.6f;
        public float edgeClumpScale = 9f;
        [Tooltip("Layer 1: kept share of x grass (at its outer side), y flowers (at its inner side)")] public Vector2 edgeL1 = new Vector2(0.75f, 0.55f);
        [Tooltip("Layer 2: kept share of x grass, y flowers")] public Vector2 edgeL2 = new Vector2(0.55f, 0.1f);
        [Tooltip("Layer 3: kept share of x grass (at its inner side, to 0 at its outer), y flowers")] public Vector2 edgeL3 = new Vector2(0.35f, 0.03f);
        [Tooltip("The chance a band flower candidate is a flower (the masks' R is not there)")] public float edgeFlowerP = 0.35f;
        [Tooltip("The share of the dark tufts in layer x 2, y 3")] public Vector2 edgeDark = new Vector2(0.7f, 1f);
        [Tooltip("The tufts' size x in layer x 2, y 3")] public Vector2 edgeScale = new Vector2(1.35f, 1.15f);
        [Tooltip("The tufts' height x in layer x 2, y 3 (on top of the size)")] public Vector2 edgeTall = new Vector2(1.35f, 1.1f);
        [Tooltip("No band plant on ground steeper than this (deg)")] public float edgeSlopeMax = 40f;
        [Tooltip("From this slope (deg) the band thins toward edgeSlopeMax")] public float edgeSlopeSoft = 28f;
        [Tooltip("Where the floor collider has no ground, the band takes the height map's (bilinear) at any distance")] public bool edgeHeightMap = true;
        [Tooltip("The meadow itself too (soft edge on): where the collider ends short of the masks' edge (the valley's sides)")] public bool meadowHeightMap = true;
        [Tooltip("The band made by the slope too (where the ground turns up toward the rock), not only beyond the masks' edge")] public bool edgeSlopeBand = true;
        [Tooltip("From this slope (deg) the meadow goes over into the band (its three layers up to edgeSlopeMax)")] public float edgeSlopeFrom = 16f;
        [Tooltip("+- this (deg) per plant on the slope, so the layers' borders are ragged")] public float edgeSlopeJitter = 5f;
        [Tooltip("Stones per m2 near (falls off like the grass), in layer 3 (and the outer part of layer 2)")] public float edgeRockDensity = 0.03f;
        [Tooltip("How much of the stones reach into layer 2 (at its outer side)")] public float edgeRockL2 = 0.25f;
        [Tooltip("The share of boulders (the rest: the small stones)")] public float edgeRockBig = 0.3f;
        [Tooltip("The stones' width (m), x small .. y big")] public Vector2 edgeRockSize = new Vector2(0.35f, 1.4f);
        [Tooltip("How much of a stone's height is under the ground")] public float edgeRockBury = 0.3f;
        public bool edgeRockShadows = true;

        [Header("Flower palettes")]
        public bool paletteOn = true;
        public static readonly string[] Palettes = { "pink", "white", "yellow", "lilac" };
        [Tooltip("Pink, white, yellow, lilac on the meadow (s < zoneS.x)")] public Vector4 zoneA = new Vector4(15f, 40f, 35f, 10f);
        [Tooltip("Pink, white, yellow, lilac in the flower sea (s > zoneS.y)")] public Vector4 zoneB = new Vector4(58f, 13f, 5f, 24f);
        [Tooltip("The route's s (m) over which the meadow's mix turns into the flower sea's")] public Vector2 zoneS = new Vector2(120f, 180f);
        [Tooltip("The palettes' patches: their size (m)")] public float patchScale = 24f;
        [Tooltip("How strongly a palette gathers in its patches (0 = mixed evenly, as before)")] public float patchContrast = 2.5f;
        [Tooltip("The patches' outlines bent by a noise (share of their size): no round blobs")] public float patchWarp = 0.5f;
        [Tooltip("Patches drawn out into bands by this much (1 = round)")] public float patchStretch = 1.8f;
        [Tooltip("White and yellow: this share of them is the pink shapes recoloured (the rest their own flower)")] public float recolorShare = 0.5f;
        [Tooltip("The pink shapes recoloured for white, yellow, lilac")] public string[] recolorFrom = { "flower_coral", "flower_rose", "flower_crimson", "flower_coralrose" };

        /// <summary>A place where the meadow is thinner (chapter 1: no flowers and short grass round the humming crack,
        /// fewer flowers in the gully). Inside `radius` (soft over its outer `soft` share) a flower is kept with
        /// `flowerKeep`, a grass tuft with `grassKeep`, and the kept grass is `grassScale` as tall.</summary>
        [System.Serializable]
        public struct Clearing
        {
            public Vector2 xz;
            public float radius, soft, flowerKeep, grassKeep, grassScale;
        }
        [Header("Clearings (chapter 1)")]
        public List<Clearing> clearings = new List<Clearing>();

        /// <summary>(Eva 2026-11-23) The opposite of a clearing: a place where the meadow grows although the masks say it
        /// cannot (the cliff tip's mound, round the big flower). Inside `radius` (soft over its outer `soft` share) the
        /// mask's A (can grow) is raised to 1 and R (flowers) to `flowers`. Set before the cells round it are filled.</summary>
        [System.Serializable]
        public struct Planting
        {
            public Vector2 xz;
            public float radius, soft, flowers;
            [Tooltip("Not below this height (the cliff under an overhang): only for points the masks did not already allow")] public float minY;
        }
        public List<Planting> plantings = new List<Planting>();

        // how much of a clearing reaches this point (0 none .. 1 its middle); which one is the strongest
        float ClearingAt(float x, float z, out int which)
        {
            which = -1; float best = 0f;
            for (int c = 0; c < clearings.Count; c++)
            {
                var cl = clearings[c];
                if (cl.radius <= 0f) continue;
                float d = Vector2.Distance(new Vector2(x, z), cl.xz);
                if (d >= cl.radius) continue;
                float inner = cl.radius * (1f - Mathf.Clamp01(cl.soft));
                float k = d <= inner ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (d - inner) / Mathf.Max(cl.radius - inner, 1e-3f));
                if (k > best) { best = k; which = c; }
            }
            return best;
        }

        // tiers: a cell is filled for the nearest distance of its band (and refilled when it changes band)
        static readonly float[] TierR = { 0f, 12f, 16f, 22f, 32f, 45f, 64f, 90f, 128f, 180f, 230f };

        class Cell
        {
            public int ix, iz, tier;
            public Matrix4x4[][] m;        // per proto
            public Bounds bounds;
            public bool any;
            public int count;
        }

        readonly Dictionary<long, Cell> cells = new Dictionary<long, Cell>();
        readonly List<(float d, int ix, int iz, int tier)> want = new List<(float, int, int, int)>();
        readonly HashSet<long> seen = new HashSet<long>();
        // protos: [0, nGrass) the grass tufts; [nGrass, fl0) their dark copies (the band); [fl0, rk0) the flowers (their own,
        // then the recoloured pink shapes); [rk0, protos.Length) the band's stones
        AlpineFloraSet.Proto[] protos;
        int nGrass, nGrassEdge, nFlower, nRock, fl0, rk0;
        float[] flowerCum;
        // palettes: each flower's palette, and per palette its members and their cumulative weights
        int[][] palMembers;
        float[][] palCum;
        float[] rockW, rockH;
        readonly List<AlpineFloraSet.Proto> extra = new List<AlpineFloraSet.Proto>();
        readonly List<Material> ownMats = new List<Material>();
        Matrix4x4[][] drawBuf;
        int[] drawCount;
        readonly Plane[] planes = new Plane[6];
        int totalInstances;
        public int Pending { get; private set; } = 1;
        public int TotalInstances => totalInstances;
        public int VisibleInstances { get; private set; }
        public int Version { get; private set; }
        /// <summary>The prototypes made here (recoloured flowers, dark tufts, stones), not in the set: AlpineDirector colours them.</summary>
        public IReadOnlyList<AlpineFloraSet.Proto> ExtraProtos => extra;
        bool dirtyAll;

        NativeArray<ushort> maskData, heightData;
        int maskW, maskH, maskCh, hW, hH, hCh;
        bool maskOk, heightOk;
        // the meadow's edge as a signed distance (m, + inside), on the masks' grid
        float[] sdf;
        Texture2D sdfFor;

        void Start()
        {
            Prepare();
        }

        static string PaletteOf(AlpineFloraSet.Proto p)
        {
            if (p.materials != null)
                foreach (var m in p.materials)
                {
                    if (m == null || m.shader == null || m.shader.name != "Lulu/AlpinePetal") continue;
                    if (m.name.Contains("white")) return "white";
                    if (m.name.Contains("yellow")) return "yellow";
                    return "pink";
                }
            return "pink";
        }

        Material Own(Material src, string tag, Dictionary<Material, Material> cache, bool instancing = false)
        {
            if (src == null) return null;
            if (cache.TryGetValue(src, out var c)) return c;
            c = new Material(src) { name = src.name + "~" + tag, hideFlags = HideFlags.DontSave };
            if (instancing) c.enableInstancing = true;
            cache[src] = c; ownMats.Add(c);
            return c;
        }

        void ClearOwn()
        {
            foreach (var m in ownMats) if (m != null) Destroy(m);
            ownMats.Clear(); extra.Clear();
        }

        void OnDestroy() { ClearOwn(); }

        public void Prepare()
        {
            if (set == null) { Debug.LogWarning("[Alpine] flora: no AlpineFloraSet"); return; }
            ClearOwn();
            var g = new List<AlpineFloraSet.Proto>();
            foreach (var n in grassNames) { var p = set.Find(n); if (p != null && p.mesh != null) g.Add(p); }
            nGrass = g.Count;
            // the band's dark tufts: the same tufts, their blade material copied (AlpineDirector darkens it)
            nGrassEdge = 0;
            if (edgeOn)
            {
                var cache = new Dictionary<Material, Material>();
                for (int i = 0; i < nGrass; i++)
                {
                    var src = g[i];
                    var mats = new Material[src.materials != null ? src.materials.Length : 0];
                    for (int k = 0; k < mats.Length; k++)
                    {
                        var m = src.materials[k];
                        mats[k] = m != null && m.shader != null && m.shader.name == "Lulu/AlpineBlade" && m.name.Contains("blade") ? Own(m, "edge", cache) : m;
                    }
                    var cp = new AlpineFloraSet.Proto { name = src.name + "~edge", mesh = src.mesh, materials = mats, headCenter = src.headCenter };
                    g.Add(cp); extra.Add(cp); nGrassEdge++;
                }
            }
            fl0 = g.Count;
            // the flowers: their own, then (palettes on) the pink shapes recoloured
            var f = new List<AlpineFloraSet.Proto>();
            var w = new List<float>();
            var pal = new List<int>();
            var native = new List<bool>();
            for (int i = 0; i < flowerNames.Length; i++)
            {
                var p = set.Find(flowerNames[i]);
                if (p != null && p.mesh != null) { f.Add(p); w.Add(i < flowerWeights.Length ? flowerWeights[i] : 1f); pal.Add(System.Array.IndexOf(Palettes, PaletteOf(p))); native.Add(true); }
            }
            int nNative = f.Count;
            if (paletteOn)
            {
                for (int pi = 1; pi < Palettes.Length; pi++)
                {
                    var cache = new Dictionary<Material, Material>();
                    foreach (var srcName in recolorFrom)
                    {
                        int ni = -1;
                        for (int k = 0; k < nNative; k++) if (f[k].name == srcName) { ni = k; break; }
                        if (ni < 0 || pal[ni] != 0) continue;            // (only pink ones are recoloured)
                        var src = f[ni];
                        var mats = new Material[src.materials != null ? src.materials.Length : 0];
                        for (int k = 0; k < mats.Length; k++)
                        {
                            var m = src.materials[k];
                            mats[k] = m != null && m.shader != null && m.shader.name == "Lulu/AlpinePetal" ? Own(m, Palettes[pi], cache) : m;
                        }
                        var cp = new AlpineFloraSet.Proto { name = src.name + "~" + Palettes[pi], mesh = src.mesh, materials = mats, headCenter = src.headCenter };
                        f.Add(cp); w.Add(w[ni]); pal.Add(pi); native.Add(false); extra.Add(cp);
                    }
                }
            }
            nFlower = f.Count;
            g.AddRange(f);
            rk0 = g.Count;
            // the band's stones (the boulder and the stones of plants.fbx), their materials copied for instancing
            nRock = 0;
            var rw = new List<float>(); var rh = new List<float>();
            if (edgeOn && edgeRockDensity > 0f)
            {
                var cache = new Dictionary<Material, Material>();
                foreach (var rn in new[] { "boulder", "stones" })
                {
                    var src = set.Find(rn);
                    if (src == null || src.mesh == null) continue;
                    var mats = new Material[src.materials != null ? src.materials.Length : 0];
                    for (int k = 0; k < mats.Length; k++) mats[k] = Own(src.materials[k], "inst", cache, true);
                    var cp = new AlpineFloraSet.Proto { name = src.name + "~band", mesh = src.mesh, materials = mats, headCenter = src.headCenter };
                    g.Add(cp); extra.Add(cp); nRock++;
                    var b = src.mesh.bounds;
                    rw.Add(Mathf.Max(Mathf.Max(b.size.x, b.size.z), 0.05f)); rh.Add(b.size.y);
                }
            }
            rockW = rw.ToArray(); rockH = rh.ToArray();
            protos = g.ToArray();
            props = null;
            // the old way: one weighted pick over the flowers (palettes off: only the flowers' own)
            flowerCum = new float[nFlower];
            float sum = 0f; for (int i = 0; i < nFlower; i++) sum += native[i] ? w[i] : 0f;
            float acc = 0f;
            for (int i = 0; i < nFlower; i++) { acc += native[i] ? w[i] : 0f; flowerCum[i] = sum > 0 ? acc / sum : (i + 1f) / nFlower; }
            // the palettes: members and weights (white / yellow: their own flower 1 - recolorShare, the recoloured ones recolorShare)
            palMembers = new int[Palettes.Length][]; palCum = new float[Palettes.Length][];
            for (int pi = 0; pi < Palettes.Length; pi++)
            {
                var mem = new List<int>(); float sn = 0f, sc = 0f;
                for (int i = 0; i < nFlower; i++) if (pal[i] == pi) { mem.Add(i); if (native[i]) sn += w[i]; else sc += w[i]; }
                float kn = sn > 0f ? (sc > 0f ? 1f - Mathf.Clamp01(recolorShare) : 1f) / sn : 0f;
                float kc = sc > 0f ? (sn > 0f ? Mathf.Clamp01(recolorShare) : 1f) / sc : 0f;
                var cum = new float[mem.Count]; float a = 0f, tot = 0f;
                foreach (int i in mem) tot += w[i] * (native[i] ? kn : kc);
                for (int k = 0; k < mem.Count; k++) { int i = mem[k]; a += w[i] * (native[i] ? kn : kc); cum[k] = tot > 0f ? a / tot : (k + 1f) / mem.Count; }
                palMembers[pi] = mem.ToArray(); palCum[pi] = cum;
            }
            drawBuf = new Matrix4x4[protos.Length][];
            drawCount = new int[protos.Length];
            for (int i = 0; i < protos.Length; i++) drawBuf[i] = new Matrix4x4[1024];
            ReadMaps();
            if (softEdge) BuildEdgeField(); else sdf = null;
            Debug.Log($"[Alpine] flora: {nGrass} grass (+{nGrassEdge} dark), {nFlower} flower ({nNative} own) and {nRock} stone prototypes; masks {(maskOk ? maskW + "x" + maskH + "x" + maskCh : "none")}, height {(heightOk ? hW + "x" + hH : "none")}, soft edge {(sdf != null ? "on" : "off")}, band {(edgeOn ? "on" : "off")}, palettes {(paletteOn ? "on" : "off")}");
        }

        void ReadMaps()
        {
            maskOk = Read(masks, ref maskData, out maskW, out maskH, out maskCh);
            heightOk = Read(heightMap, ref heightData, out hW, out hH, out hCh);
        }

        static bool Read(Texture2D t, ref NativeArray<ushort> data, out int w, out int h, out int ch)
        {
            w = h = ch = 0;
            if (t == null || !t.isReadable) return false;
            w = t.width; h = t.height;
            switch (t.format)
            {
                case TextureFormat.RGBA64: ch = 4; break;
                case TextureFormat.R16: ch = 1; break;
                case TextureFormat.RG32: ch = 2; break;
                case TextureFormat.RGB48: ch = 3; break;
                default:
                    Debug.LogWarning($"[Alpine] flora: {t.name} is {t.format}, sampled slowly with GetPixel");
                    ch = -1; return true;
            }
            data = t.GetPixelData<ushort>(0);
            return true;
        }

        // ---------------------------------------------------------------- the meadow's edge as a distance
        /// <summary>The masks' A (>= 0.5 inside) turned into a signed distance in metres (+ inside, - outside) by a
        /// two-pass chamfer transform on the masks' own (non-square) grid. Once per masks texture.</summary>
        void BuildEdgeField()
        {
            if (!maskOk || maskCh < 4) { sdf = null; return; }
            if (sdf != null && sdfFor == masks) return;
            float t0 = Time.realtimeSinceStartup;
            int W = maskW, Hh = maskH, N = W * Hh;
            float dx = (maskBounds.y - maskBounds.x) / W, dz = (maskBounds.w - maskBounds.z) / Hh, dd = Mathf.Sqrt(dx * dx + dz * dz);
            var inside = new bool[N];
            for (int i = 0; i < N; i++) inside[i] = maskData[i * 4 + 3] >= 32768;
            var din = new float[N]; var dout = new float[N];
            const float Big = 1e6f;
            for (int i = 0; i < N; i++) { din[i] = inside[i] ? Big : 0f; dout[i] = inside[i] ? 0f : Big; }
            Chamfer(din, W, Hh, dx, dz, dd);
            Chamfer(dout, W, Hh, dx, dz, dd);
            sdf = new float[N];
            float half = 0.5f * Mathf.Min(dx, dz);
            for (int i = 0; i < N; i++) sdf[i] = inside[i] ? Mathf.Min(din[i], 500f) - half : -(Mathf.Min(dout[i], 500f) - half);
            sdfFor = masks;
            Debug.Log($"[Alpine] flora: the meadow's edge field {W}x{Hh} ({dx:0.00} x {dz:0.00} m a pixel) in {(Time.realtimeSinceStartup - t0) * 1000f:0} ms");
        }

        static void Chamfer(float[] d, int W, int H, float dx, float dz, float dd)
        {
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x; float v = d[i];
                    if (v == 0f) continue;
                    if (x > 0) v = Mathf.Min(v, d[i - 1] + dx);
                    if (y > 0)
                    {
                        v = Mathf.Min(v, d[i - W] + dz);
                        if (x > 0) v = Mathf.Min(v, d[i - W - 1] + dd);
                        if (x < W - 1) v = Mathf.Min(v, d[i - W + 1] + dd);
                    }
                    d[i] = v;
                }
            for (int y = H - 1; y >= 0; y--)
                for (int x = W - 1; x >= 0; x--)
                {
                    int i = y * W + x; float v = d[i];
                    if (v == 0f) continue;
                    if (x < W - 1) v = Mathf.Min(v, d[i + 1] + dx);
                    if (y < H - 1)
                    {
                        v = Mathf.Min(v, d[i + W] + dz);
                        if (x < W - 1) v = Mathf.Min(v, d[i + W + 1] + dd);
                        if (x > 0) v = Mathf.Min(v, d[i + W - 1] + dd);
                    }
                    d[i] = v;
                }
        }

        // the edge distance at x, z (bilinear; far outside off the masks)
        float EdgeSd(float x, float z)
        {
            if (sdf == null) return -1e4f;
            float u = (x - maskBounds.x) / (maskBounds.y - maskBounds.x), v = (z - maskBounds.z) / (maskBounds.w - maskBounds.z);
            if (u < 0f || u > 1f || v < 0f || v > 1f) return -1e4f;
            float fx = u * maskW - 0.5f, fy = v * maskH - 0.5f;
            int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, maskW - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, maskH - 1);
            int x1 = Mathf.Min(x0 + 1, maskW - 1), y1 = Mathf.Min(y0 + 1, maskH - 1);
            float tx = Mathf.Clamp01(fx - x0), ty = Mathf.Clamp01(fy - y0);
            return Mathf.Lerp(Mathf.Lerp(sdf[y0 * maskW + x0], sdf[y0 * maskW + x1], tx), Mathf.Lerp(sdf[y1 * maskW + x0], sdf[y1 * maskW + x1], tx), ty);
        }

        // the edge's low push in and out (m)
        float EdgeNoise(float x, float z) => edgeNoise * (Fbm(x / Mathf.Max(edgeNoiseScale, 0.1f), z / Mathf.Max(edgeNoiseScale, 0.1f), 11u) - 0.5f) * 2f;

        /// <summary>How far (m) a point lies inside the meadow's soft edge (negative: outside), the noise included but not
        /// the per-point dither. +infinity when the soft edge is off (the chapter's walls then ignore it).</summary>
        public float EdgeAt(float x, float z)
        {
            if (!softEdge || sdf == null) return float.PositiveInfinity;
            return EdgeSd(x, z) + EdgeNoise(x, z);
        }

        // ---------------------------------------------------------------- noise (value noise, deterministic)
        static float VHash(int x, int z, uint seed) => (Hash((uint)x, (uint)z, seed, 0x51u) & 0xFFFFFF) / 16777216f;
        static float VNoise(float x, float z, uint seed)
        {
            int xi = Mathf.FloorToInt(x), zi = Mathf.FloorToInt(z);
            float fx = x - xi, fz = z - zi;
            fx = fx * fx * (3f - 2f * fx); fz = fz * fz * (3f - 2f * fz);
            float a = VHash(xi, zi, seed), b = VHash(xi + 1, zi, seed), c = VHash(xi, zi + 1, seed), d = VHash(xi + 1, zi + 1, seed);
            return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fz);
        }
        /// <summary>Three octaves, 0..1 (mean 0.5).</summary>
        static float Fbm(float x, float z, uint seed)
        {
            return VNoise(x, z, seed) * 0.55f + VNoise(x * 2.03f + 17.1f, z * 2.03f - 9.3f, seed + 7u) * 0.3f + VNoise(x * 4.11f - 5.7f, z * 4.11f + 3.1f, seed + 13u) * 0.15f;
        }

        // ---------------------------------------------------------------- palettes
        static readonly float[] PalScale = { 1f, 0.75f, 1.3f, 0.9f };
        static readonly float[] PalAngle = { 0.4f, 1.9f, -0.7f, 2.8f };

        float PalField(int p, float x, float z)
        {
            if (patchContrast <= 0f) return 1f;
            float sc = Mathf.Max(patchScale * PalScale[p], 0.5f);
            if (patchWarp > 0f)
            {
                float ws = sc * 0.7f;
                float wx = (Fbm(x / ws, z / ws, 901u + (uint)p) - 0.5f) * 2f * patchWarp * sc;
                float wz = (Fbm(x / ws + 31.7f, z / ws - 12.3f, 951u + (uint)p) - 0.5f) * 2f * patchWarp * sc;
                x += wx; z += wz;
            }
            float ca = Mathf.Cos(PalAngle[p]), sa = Mathf.Sin(PalAngle[p]);
            float u = (x * ca + z * sa) / (sc * Mathf.Max(patchStretch, 0.1f)), v = (-x * sa + z * ca) / sc;
            float n = Fbm(u, v, 100u + (uint)p * 31u);
            return Mathf.Exp(patchContrast * (n - 0.5f) * 6f);
        }

        // which flower (index among the flowers) for this point, by the palettes (zone mix x patches)
        int PickFlower(float x, float z, float zoneT, float h1, float h2)
        {
            float tot = 0f;
            float[] pw = pwBuf;
            for (int p = 0; p < Palettes.Length; p++)
            {
                float zw = Mathf.Lerp(zoneA[p], zoneB[p], zoneT);
                pw[p] = palMembers[p].Length > 0 && zw > 0f ? zw * PalField(p, x, z) : 0f;
                tot += pw[p];
            }
            int pick = 0;
            if (tot <= 0f) { for (int p = 0; p < Palettes.Length; p++) if (palMembers[p].Length > 0) { pick = p; break; } }
            else
            {
                float a = 0f, t = h1 * tot;
                for (pick = 0; pick < Palettes.Length - 1; pick++) { a += pw[pick]; if (t < a && pw[pick] > 0f) break; }
                while (pick > 0 && pw[pick] <= 0f) pick--;
            }
            var mem = palMembers[pick]; var cum = palCum[pick];
            if (mem.Length == 0) return 0;
            int k = 0;
            while (k < mem.Length - 1 && h2 > cum[k]) k++;
            return mem[k];
        }
        readonly float[] pwBuf = new float[4];

        // ---------------------------------------------------------------- the masks
        // the masks: R flower, G thin patches, B tall stands, A can grow (0..1)
        Vector4 Mask(float x, float z) => Mask(x, z, out _, out _);
        // minY: the lowest a plant may stand here (only set where a planting, not the masks, let it grow)
        // sd (soft edge on): the edge distance (m, + inside), and A is then only the plantings' (0 where there is none)
        Vector4 Mask(float x, float z, out float minY, out float sd)
        {
            minY = float.NegativeInfinity;
            sd = 0f;
            float u = (x - maskBounds.x) / (maskBounds.y - maskBounds.x), v = (z - maskBounds.z) / (maskBounds.w - maskBounds.z);
            bool soft = softEdge && sdf != null;
            Vector4 m;
            if (!maskOk || u < 0f || u > 1f || v < 0f || v > 1f) m = Vector4.zero;
            else if (maskCh < 0) { var c = masks.GetPixelBilinear(u, v); m = new Vector4(c.r, c.g, c.b, c.a); }
            else if (soft)
            {
                // bilinear (the edge is a distance now, the patches may as well be smooth)
                float fx = u * maskW - 0.5f, fy = v * maskH - 0.5f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, maskW - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, maskH - 1);
                int x1 = Mathf.Min(x0 + 1, maskW - 1), y1 = Mathf.Min(y0 + 1, maskH - 1);
                float tx = Mathf.Clamp01(fx - x0), ty = Mathf.Clamp01(fy - y0);
                m = Vector4.Lerp(Vector4.Lerp(Px(x0, y0), Px(x1, y0), tx), Vector4.Lerp(Px(x0, y1), Px(x1, y1), tx), ty);
            }
            else m = Px(Mathf.Clamp((int)(u * maskW), 0, maskW - 1), Mathf.Clamp((int)(v * maskH), 0, maskH - 1));
            bool masksAllow;
            if (soft) { sd = EdgeSd(x, z); masksAllow = sd >= 0f; m.w = 0f; }
            else masksAllow = m.w >= 0.5f;
            for (int p = 0; p < plantings.Count; p++)
            {
                var pl = plantings[p];
                if (pl.radius <= 0f) continue;
                float d = Vector2.Distance(new Vector2(x, z), pl.xz);
                if (d >= pl.radius) continue;
                float inner = pl.radius * (1f - Mathf.Clamp01(pl.soft));
                float w = d <= inner ? 1f : 1f - Mathf.SmoothStep(0f, 1f, (d - inner) / Mathf.Max(pl.radius - inner, 1e-3f));
                if (!masksAllow && w >= 0.5f) minY = minY == float.NegativeInfinity ? pl.minY : Mathf.Min(minY, pl.minY);
                m.w = Mathf.Max(m.w, w);
                m.x = Mathf.Max(m.x, w * pl.flowers);
                m.y = Mathf.Max(m.y, w);          // G: no thin patches (more grass kept)
            }
            return m;
        }

        Vector4 Px(int px, int py)
        {
            int i = (py * maskW + px) * maskCh;
            const float k = 1f / 65535f;
            return maskCh >= 4 ? new Vector4(maskData[i] * k, maskData[i + 1] * k, maskData[i + 2] * k, maskData[i + 3] * k)
                               : new Vector4(maskData[i] * k, 0.5f, 0.5f, 1f);
        }

        bool Height(float x, float z, out float y)
        {
            y = 0f;
            float u = (x - maskBounds.x) / (maskBounds.y - maskBounds.x), v = (z - maskBounds.z) / (maskBounds.w - maskBounds.z);
            if (!heightOk || u < 0f || u > 1f || v < 0f || v > 1f) return false;
            float val;
            if (hCh < 0) val = heightMap.GetPixelBilinear(u, v).r;
            else
            {
                int px = Mathf.Clamp((int)(u * hW), 0, hW - 1), py = Mathf.Clamp((int)(v * hH), 0, hH - 1);
                val = heightData[(py * hW + px) * hCh] / 65535f;
            }
            y = heightRange.x + val * (heightRange.y - heightRange.x);
            return true;
        }

        /// <summary>(Eva 2026-11-23) The height map's ground at x, z (bilinear), for places the floor collider misses.</summary>
        public bool GroundHeight(float x, float z, out float y)
        {
            y = 0f;
            float u = (x - maskBounds.x) / (maskBounds.y - maskBounds.x), v = (z - maskBounds.z) / (maskBounds.w - maskBounds.z);
            if (!heightOk || u < 0f || u > 1f || v < 0f || v > 1f) return false;
            float val;
            if (hCh < 0) val = heightMap.GetPixelBilinear(u, v).r;
            else
            {
                float fx = u * hW - 0.5f, fy = v * hH - 0.5f;
                int x0 = Mathf.Clamp(Mathf.FloorToInt(fx), 0, hW - 1), y0 = Mathf.Clamp(Mathf.FloorToInt(fy), 0, hH - 1);
                int x1 = Mathf.Min(x0 + 1, hW - 1), y1 = Mathf.Min(y0 + 1, hH - 1);
                float tx = Mathf.Clamp01(fx - x0), ty = Mathf.Clamp01(fy - y0);
                float S(int a, int b) => heightData[(b * hW + a) * hCh] / 65535f;
                val = Mathf.Lerp(Mathf.Lerp(S(x0, y0), S(x1, y0), tx), Mathf.Lerp(S(x0, y1), S(x1, y1), tx), ty);
            }
            y = heightRange.x + val * (heightRange.y - heightRange.x);
            return true;
        }
        public bool HeightReady => heightOk;

        /// <summary>(chapter 1's floor skirt) Reads the height map now if Prepare has not yet (it only reads the texture, as
        /// Prepare would); whether GroundHeight can answer.</summary>
        public bool EnsureHeight()
        {
            if (!heightOk) heightOk = Read(heightMap, ref heightData, out hW, out hH, out hCh);
            return heightOk;
        }

        // the height map's normal (central differences over `e` m)
        Vector3 HeightNormal(float x, float z, float e = 1f)
        {
            if (!GroundHeight(x - e, z, out float a) || !GroundHeight(x + e, z, out float b) || !GroundHeight(x, z - e, out float c) || !GroundHeight(x, z + e, out float d)) return Vector3.up;
            return new Vector3(a - b, 2f * e, c - d).normalized;
        }

        /// <summary>Throw away every cell (after a parameter change); they refill round the camera.</summary>
        public void Rebuild() { dirtyAll = true; }

        static long Key(int ix, int iz) => ((long)ix << 32) ^ (uint)iz;

        static uint Hash(uint a, uint b, uint c, uint d)
        {
            uint h = a * 0x9E3779B1u ^ (b + 0x7F4A7C15u) * 0x85EBCA77u ^ (c + 0x165667B1u) * 0xC2B2AE3Du ^ (d + 0x27D4EB2Fu) * 0x2545F491u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return h;
        }
        static float H(int ix, int iz, int i, int k) => (Hash((uint)ix, (uint)iz, (uint)i, (uint)k) & 0xFFFFFF) / 16777216f;

        // far off: fewer and bigger plants (the same cover): density x farThin, size x 1/sqrt(farThin), ramped in over 40 m
        float Thin(float r) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(farThinFrom, farThinFrom + 40f, r));
        float ThinDens(float r) => Mathf.Lerp(1f, farThin, Thin(r));
        float ThinSize(float r) => Mathf.Lerp(1f, 1f / Mathf.Sqrt(Mathf.Max(farThin, 0.05f)), Thin(r));
        float GrassDens(float r) => nearGrass * density * grassDensity * (r <= nearR ? 1f : farGrassK * (nearR * nearR) / (r * r)) * ThinDens(r);
        float FlowerDens(float r) => nearFlower * density * flowerDensity * (r <= nearR ? 1f : farFlowerK * (nearR * nearR) / (r * r)) * ThinDens(r);
        float RockDens(float r) => edgeRockDensity * density * (r <= nearR ? 1f : (nearR * nearR) / (r * r)) * ThinDens(r);
        float Dens(int kind, float r) => kind == 0 ? GrassDens(r) : kind == 1 ? FlowerDens(r) : RockDens(r);
        float Grow(float r) => 1f + r / Mathf.Max(grow, 1f);

        static int TierOf(float r)
        {
            int t = 0;
            while (t < TierR.Length - 1 && r >= TierR[t + 1]) t++;
            return t;
        }

        void Update()
        {
            if (protos == null) return;
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = cam.transform.position;
            if (dirtyAll)
            {
                cells.Clear(); totalInstances = 0; dirtyAll = false; Version++; job = null;
            }

            // which cells are wanted, at which tier
            int r = Mathf.CeilToInt(maxDist / cellSize) + 1;
            int cx = Mathf.FloorToInt(c.x / cellSize), cz = Mathf.FloorToInt(c.z / cellSize);
            want.Clear();
            seen.Clear();
            for (int iz = cz - r; iz <= cz + r; iz++)
                for (int ix = cx - r; ix <= cx + r; ix++)
                {
                    float x0 = ix * cellSize, z0 = iz * cellSize;
                    float dx = Mathf.Max(0f, Mathf.Max(x0 - c.x, c.x - (x0 + cellSize)));
                    float dz = Mathf.Max(0f, Mathf.Max(z0 - c.z, c.z - (z0 + cellSize)));
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > maxDist) continue;
                    // nothing to grow here at all (outside the masks): skip
                    if (x0 + cellSize < maskBounds.x || x0 > maskBounds.y || z0 + cellSize < maskBounds.z || z0 > maskBounds.w) continue;
                    long key = Key(ix, iz);
                    seen.Add(key);
                    int tier = TierOf(d);
                    if (cells.TryGetValue(key, out var have) && have.tier == tier) continue;
                    want.Add((d, ix, iz, tier));
                }
            // drop the cells now out of reach
            if (cells.Count > seen.Count)
            {
                var drop = new List<long>();
                foreach (var kv in cells) if (!seen.Contains(kv.Key)) drop.Add(kv.Key);
                foreach (var k in drop) { totalInstances -= cells[k].count; cells.Remove(k); }
            }
            want.Sort((a, b) => a.d.CompareTo(b.d));
            Pending = want.Count;
            // fill the cells nearest first, a slice of candidate points at a time, within buildMs a frame (a near cell
            // has some 4600 candidates: filled in one go it was a 25-30 ms frame, run alpine7fly)
            float t0 = Time.realtimeSinceStartup;
            int built = 0, wi = 0;
            while (true)
            {
                if (buildMs > 0f && (Time.realtimeSinceStartup - t0) * 1000f > buildMs) break;
                if (job == null)
                {
                    while (wi < want.Count)
                    {
                        var w = want[wi++];
                        long key = Key(w.ix, w.iz);
                        bool has = cells.TryGetValue(key, out var oc);
                        if (has && oc.tier == w.tier) continue;           // (just filled by the job that ended this frame)
                        int old = has ? oc.count : 0;
                        if (totalInstances - old > maxInstances && w.d > nearR) { Pending--; continue; }
                        job = StartFill(w.ix, w.iz, w.tier, c);
                        break;
                    }
                    if (job == null) break;
                }
                StepFill(job, Mathf.Max(slice, 64));
                if (job.done)
                {
                    long key = Key(job.cell.ix, job.cell.iz);
                    int old = cells.TryGetValue(key, out var oc) ? oc.count : 0;
                    totalInstances += job.cell.count - old;
                    cells[key] = job.cell;
                    job = null;
                    built++; Pending--;
                }
            }
            if (built > 0) Version++;
            Draw(cam);
        }

        class FillJob
        {
            public Cell cell;
            public List<Matrix4x4>[] lists;
            public Vector3 cam, bmin, bmax;
            public int kind, next;
            public bool done;
            public float zoneT;            // 0 the meadow's palette mix .. 1 the flower sea's (by the cell's route s)
            public bool hasRoute;          // the route nearest the cell: its point, its right, its walkable half width
            public Vector3 rc, rr;
            public float half;
        }
        FillJob job;
        [Tooltip("Candidate points per slice of a cell's filling")] public int slice = 600;
        int routeHint = -1;

        FillJob StartFill(int ix, int iz, int tier, Vector3 cam)
        {
            var j = new FillJob { cell = new Cell { ix = ix, iz = iz, tier = tier, m = new Matrix4x4[protos.Length][] }, lists = new List<Matrix4x4>[protos.Length], cam = cam };
            for (int i = 0; i < protos.Length; i++) j.lists[i] = new List<Matrix4x4>();
            j.bmin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue); j.bmax = -j.bmin;
            if (paletteOn || (edgeOn && edgeInset > 0f))
            {
                var route = AlpineRoute.Main;
                float s = 0f;
                if (route != null)
                {
                    s = route.Project(new Vector3((ix + 0.5f) * cellSize, 0f, (iz + 0.5f) * cellSize), out _, ref routeHint);
                    j.hasRoute = true; j.rc = route.PointAt(s); j.rr = route.RightAt(s); j.half = route.HalfWidthAt(s);
                }
                j.zoneT = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(zoneS.x, Mathf.Max(zoneS.y, zoneS.x + 0.01f), s));
            }
            return j;
        }

        // the band: the share of `kind` kept in `zone` (1..3) at u (0 its inner side .. 1 its outer)
        float BandKeep(int kind, int zone, float u)
        {
            if (kind == 0) return zone == 1 ? Mathf.Lerp(1f, edgeL1.x, u) : zone == 2 ? edgeL2.x : Mathf.Lerp(edgeL3.x, 0f, u);
            if (kind == 1) return zone == 1 ? Mathf.Lerp(edgeL1.y, edgeL1.y * 0.3f, u) : zone == 2 ? edgeL2.y : edgeL3.y * (1f - u);
            return zone == 1 ? 0f : zone == 2 ? edgeRockL2 * u : 1f;
        }

        // the candidate points of one slice (reused)
        readonly List<float> cPx = new List<float>(), cPz = new List<float>(), cR = new List<float>(), cLow = new List<float>(), cU = new List<float>();
        readonly List<int> cKind = new List<int>(), cIdx = new List<int>(), cZone = new List<int>();
        readonly List<Vector4> cMk = new List<Vector4>();

        /// <summary>One slice of a cell's filling: up to `budget` candidate points; done when all three kinds are through.</summary>
        void StepFill(FillJob j, int budget)
        {
            var cell = j.cell;
            int ix = cell.ix, iz = cell.iz, tier = cell.tier;
            Vector3 cam = j.cam;
            var lists = j.lists;
            float x0 = ix * cellSize, z0 = iz * cellSize, area = cellSize * cellSize;
            float rRef = TierR[tier];
            float rNext = tier + 1 < TierR.Length ? TierR[tier + 1] : maxDist + cellSize * 1.5f;
            bool soft = softEdge && sdf != null;
            bool band = soft && edgeOn;
            // candidates: grass (kind 0), flowers (kind 1), the band's stones (kind 2)
            cPx.Clear(); cPz.Clear(); cKind.Clear(); cIdx.Clear(); cR.Clear(); cMk.Clear(); cLow.Clear(); cZone.Clear(); cU.Clear();
            int examined = 0;
            for (int kind = j.kind; kind < 3 && examined < budget; kind++)
            {
                bool skip = (kind == 0 && (nGrass == 0 || !drawGrass)) || (kind == 1 && (nFlower == 0 || !drawFlowers)) || (kind == 2 && (nRock == 0 || !band));
                float dMax = Dens(kind, rRef);
                int n = skip ? 0 : Mathf.CeilToInt(dMax * area);
                int i0 = kind == j.kind ? j.next : 0;
                int i1 = Mathf.Min(n, i0 + (budget - examined));
                examined += i1 - i0;
                if (i1 < n) { j.kind = kind; j.next = i1; }
                else { j.kind = kind + 1; j.next = 0; }
                int s16 = kind * 16;
                for (int i = i0; i < i1; i++)
                {
                    float x = x0 + H(ix, iz, i, s16 + 0) * cellSize, z = z0 + H(ix, iz, i, s16 + 1) * cellSize;
                    float dx = x - cam.x, dz = z - cam.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > maxDist) continue;
                    // (the density and the near / far rule go by the CELL's band, not by this point's distance at the
                    // time of filling: a cell filled while the camera was 20 m off stays as it is when the camera comes
                    // closer within the same band, and per-point rules left bare, grassless squares round Lulu, run fly1)
                    // the density still falls off inside a far band, but only within the band's own range
                    float dBand = Mathf.Clamp(d, rRef, rNext);
                    float dens = Dens(kind, dBand);
                    if (H(ix, iz, i, s16 + 2) * dMax > dens) continue;
                    var m = Mask(x, z, out float minY, out float sd);
                    int zone = 0; float ik = 1f, bu = 0f;
                    if (!soft)
                    {
                        if (m.w < 0.5f || kind == 2) continue;
                    }
                    else
                    {
                        bool planted = m.w >= 0.5f;
                        // (the inset only out at the valley's sides: it fades out over edgeInsetFade m inside the walkable half width)
                        float inset = 0f;
                        if (band && edgeInset > 0f && j.hasRoute)
                        {
                            float side = Mathf.Abs((x - j.rc.x) * j.rr.x + (z - j.rc.z) * j.rr.z);
                            inset = edgeInset * Mathf.Clamp01((side - j.half + edgeInsetFade) / Mathf.Max(edgeInsetFade, 0.1f));
                        }
                        float eff = planted ? 1e3f : sd - inset + EdgeNoise(x, z) + edgeDither * (H(ix, iz, i, s16 + 12) - 0.5f) * 2f;
                        if (eff >= 0f)
                        {
                            // (stones inside the meadow only where it turns steep: decided once the ground's slope is known)
                            if (kind == 2) { if (!(band && edgeSlopeBand) || planted) continue; }
                            else
                            {
                                ik = planted ? 1f : Mathf.Clamp01(eff / Mathf.Max(edgeSoft, 0.01f));
                                if (ik < 1f && H(ix, iz, i, s16 + 13) > Mathf.Lerp(edgeThin, 1f, ik)) continue;
                            }
                        }
                        else
                        {
                            if (!band) continue;
                            float o = -eff;
                            float wn = 1f + edgeWidthNoise * (Fbm(x / 23f + 50f, z / 23f - 20f, 13u) - 0.5f) * 2f;
                            float w1 = edgeW.x * wn, w2 = edgeW.y * wn, w3 = edgeW.z * wn;
                            if (o < w1) { zone = 1; bu = o / Mathf.Max(w1, 0.01f); }
                            else if (o < w1 + w2) { zone = 2; bu = (o - w1) / Mathf.Max(w2, 0.01f); }
                            else if (o < w1 + w2 + w3) { zone = 3; bu = (o - w1 - w2) / Mathf.Max(w3, 0.01f); }
                            else continue;
                            float clump = Mathf.Lerp(1f - edgeClump, 1f, Mathf.Clamp01((Fbm(x / Mathf.Max(edgeClumpScale, 0.1f), z / Mathf.Max(edgeClumpScale, 0.1f), 17u) - 0.2f) / 0.6f));
                            if (H(ix, iz, i, s16 + 14) >= BandKeep(kind, zone, bu) * clump) continue;
                        }
                    }
                    if (kind < 2)
                    {
                        float pfl = zone == 0 ? Mathf.Clamp01(flowerBase + m.x * maskGain) : edgeFlowerP;
                        if (kind == 0)
                        {
                            float g = zone == 0 ? m.y : 0.5f;
                            if (H(ix, iz, i, 3) > patchKeep + (1f - patchKeep) * g) continue;
                            if (rRef > nearR && H(ix, iz, i, 4) < pfl) continue;      // far: a point is grass or a flower
                        }
                        else if (H(ix, iz, i, 16 + 3) >= Mathf.Clamp01(pfl * flowerProbK)) continue;
                    }
                    if (zone > 0) m.z = zone == 1 ? 0.5f : 1f;   // (B, tall stands: the band's tufts are the tall ones)
                    m.w = zone == 0 && ik < 1f ? Mathf.Lerp(edgeShrink, 1f, ik) : 1f;   // (from here on: the plant's height factor)
                    if (clearings.Count > 0 && kind < 2)
                    {
                        float ck = ClearingAt(x, z, out int cw);
                        if (ck > 0f)
                        {
                            float keep = kind == 0 ? clearings[cw].grassKeep : clearings[cw].flowerKeep;
                            if (H(ix, iz, i, s16 + 11) >= Mathf.Lerp(1f, Mathf.Clamp01(keep), ck)) continue;
                            if (kind == 0) m.w *= Mathf.Lerp(1f, Mathf.Max(clearings[cw].grassScale, 0.05f), ck);
                        }
                    }
                    cPx.Add(x); cPz.Add(z); cKind.Add(kind); cIdx.Add(i); cR.Add(d); cMk.Add(m); cLow.Add(minY); cZone.Add(zone); cU.Add(soft && zone == 0 && sd < 0f ? -1f : bu);
                }
            }
            int n2 = cPx.Count;
            if (n2 > 0)
            {
                // the height: one ray each, down onto the floor collider
                var cmds = new NativeArray<RaycastCommand>(n2, Allocator.TempJob);
                var hits = new NativeArray<RaycastHit>(n2, Allocator.TempJob);
                var qp = new QueryParameters(1 << floorLayer, false, QueryTriggerInteraction.Ignore, false);
                for (int i = 0; i < n2; i++) cmds[i] = new RaycastCommand(new Vector3(cPx[i], 1500f, cPz[i]), Vector3.down, qp, 3000f);
                RaycastCommand.ScheduleBatch(cmds, hits, 64, 1).Complete();
                Vector3 bmin = j.bmin, bmax = j.bmax;
                float slopeMaxY = Mathf.Cos(edgeSlopeMax * Mathf.Deg2Rad), slopeSoftY = Mathf.Cos(Mathf.Min(edgeSlopeSoft, edgeSlopeMax - 0.01f) * Mathf.Deg2Rad);
                for (int i = 0; i < n2; i++)
                {
                    float y;
                    int zone = cZone[i];
                    // beyond the masks' edge (the band, a tongue): the height map's ground where the collider has none
                    // (and, meadowHeightMap: the meadow itself where the floor collider ends short of the masks' edge, up the
                    // slopes at the valley's sides: the bare green band under the walls, run_20261130_full5)
                    bool beyond = zone > 0 || cU[i] < 0f;
                    Vector3 nrm = Vector3.up;
                    bool fromMap = false;
                    if (hits[i].collider != null) { y = hits[i].point.y; nrm = hits[i].normal; }
                    else if (edgeHeightMap && (beyond || (soft && meadowHeightMap)) && GroundHeight(cPx[i], cPz[i], out y)) { nrm = HeightNormal(cPx[i], cPz[i], 2f); fromMap = true; }
                    else if (heightFallbackFrom >= 0f && cR[i] > heightFallbackFrom && Height(cPx[i], cPz[i], out y)) { }
                    else continue;
                    if (y < cLow[i]) continue;          // (a planting's plant on the cliff under the tip: no)
                    int kind = cKind[i], k = cIdx[i], s = kind * 16;
                    if (zone > 0 || fromMap)
                    {
                        // the band only on ground that is not too steep, thinning toward the limit
                        if (nrm.y < slopeMaxY) continue;
                        if (zone > 0 && nrm.y < slopeSoftY && H(ix, iz, k, 40 + kind) > Mathf.InverseLerp(slopeMaxY, slopeSoftY, nrm.y)) continue;
                    }
                    var mk = cMk[i];
                    // (2026-12-01, round 2) the meadow's masks mostly end under the rock, so the band is also made by the
                    // slope: where the ground turns up toward the rock (edgeSlopeFrom .. edgeSlopeMax deg, +- a jitter) the
                    // meadow goes over into the band's three layers, the stones on its steepest part
                    if (band && edgeSlopeBand && zone == 0 && cLow[i] == float.NegativeInfinity)
                    {
                        float ang = Mathf.Acos(Mathf.Clamp(nrm.y, -1f, 1f)) * Mathf.Rad2Deg + edgeSlopeJitter * (H(ix, iz, k, 56 + kind) - 0.5f) * 2f;
                        float su = Mathf.InverseLerp(edgeSlopeFrom, edgeSlopeMax, ang);
                        if (su > 0f)
                        {
                            int zz = su < 1f / 3f ? 1 : su < 2f / 3f ? 2 : 3;
                            float uu = Mathf.Clamp01(su * 3f - (zz - 1));
                            if (H(ix, iz, k, 60 + kind) >= BandKeep(kind, zz, uu)) continue;
                            zone = zz;
                            if (zz >= 2) mk.z = 1f;
                        }
                        else if (kind == 2) continue;
                    }
                    else if (kind == 2 && zone == 0) continue;
                    float grow = Grow(cR[i]) * ThinSize(cR[i]);
                    Matrix4x4 mat;
                    int proto;
                    if (kind == 0)
                    {
                        int gi = Mathf.Min((int)(H(ix, iz, k, 5) * nGrass), nGrass - 1);
                        proto = gi;
                        float bandScale = 1f, bandTall = 1f;
                        if (zone >= 2)
                        {
                            bool z2 = zone == 2;
                            if (nGrassEdge > 0 && H(ix, iz, k, 15) < (z2 ? edgeDark.x : edgeDark.y)) proto = nGrass + gi;
                            bandScale = z2 ? edgeScale.x : edgeScale.y; bandTall = z2 ? edgeTall.x : edgeTall.y;
                        }
                        float sc = Mathf.Lerp(grassScale.x, grassScale.y, H(ix, iz, k, 6)) * grow * bandScale;
                        float tall = Mathf.Lerp(grassTall.x, grassTall.y, mk.z);
                        float sy = sc * Mathf.Lerp(grassStretch.x, grassStretch.y, H(ix, iz, k, 7)) * tall * mk.w * bandTall;
                        var rot = Quaternion.Euler((H(ix, iz, k, 9) - 0.5f) * 2f * grassTiltRad * Mathf.Rad2Deg, H(ix, iz, k, 8) * 360f,
                                                   (H(ix, iz, k, 10) - 0.5f) * 2f * grassTiltRad * Mathf.Rad2Deg);
                        mat = Matrix4x4.TRS(new Vector3(cPx[i], y - sink, cPz[i]), rot, new Vector3(sc, sy, sc));
                    }
                    else if (kind == 1)
                    {
                        float hk = H(ix, iz, k, s + 5);
                        int f = 0;
                        if (paletteOn && palMembers != null) f = PickFlower(cPx[i], cPz[i], j.zoneT, hk, H(ix, iz, k, s + 15));
                        else while (f < nFlower - 1 && hk > flowerCum[f]) f++;
                        proto = fl0 + f;
                        float u = Mathf.Pow(H(ix, iz, k, s + 6), flowerPow);
                        float sc = Mathf.Lerp(flowerScale.x, flowerScale.y, u) * grow * (cR[i] > nearR ? flowerFarScale : 1f) * (mk.w < 1f ? Mathf.Sqrt(mk.w) : 1f);
                        float yaw = sunYaw + (H(ix, iz, k, s + 7) - 0.5f) * 2f * yawJitter;
                        var rot = Quaternion.Euler((H(ix, iz, k, s + 9) - 0.5f) * 2f * flowerTiltRad * Mathf.Rad2Deg, yaw,
                                                   (H(ix, iz, k, s + 10) - 0.5f) * 2f * flowerTiltRad * Mathf.Rad2Deg);
                        mat = Matrix4x4.TRS(new Vector3(cPx[i], y - sink, cPz[i]), rot, new Vector3(sc * headK, sc, sc * headK));
                    }
                    else
                    {
                        // a stone of the band: a boulder now and then, else the small stones; sunk a little, tipped a little
                        int ri = nRock > 1 && H(ix, iz, k, 48) >= edgeRockBig ? 1 : 0;
                        proto = rk0 + ri;
                        float want = Mathf.Lerp(edgeRockSize.x, edgeRockSize.y, Mathf.Pow(H(ix, iz, k, 49), 1.6f)) * Mathf.Sqrt(grow);
                        float sc = want / rockW[ri];
                        float h = rockH[ri] * sc;
                        var rot = Quaternion.FromToRotation(Vector3.up, Vector3.Slerp(Vector3.up, nrm, 0.6f)) *
                                  Quaternion.Euler((H(ix, iz, k, 50) - 0.5f) * 12f, H(ix, iz, k, 51) * 360f, (H(ix, iz, k, 52) - 0.5f) * 12f);
                        mat = Matrix4x4.TRS(new Vector3(cPx[i], y - h * edgeRockBury, cPz[i]), rot, Vector3.one * sc);
                    }
                    lists[proto].Add(mat);
                    var p = new Vector3(cPx[i], y, cPz[i]);
                    bmin = Vector3.Min(bmin, p); bmax = Vector3.Max(bmax, p);
                    cell.count++;
                }
                cmds.Dispose(); hits.Dispose();
                j.bmin = bmin; j.bmax = bmax;
            }
            if (j.kind < 3) return;
            // through: the cell's arrays and bounds
            if (cell.count > 0)
            {
                cell.any = true;
                Vector3 lo = j.bmin - new Vector3(1.5f, 1f, 1.5f), hi = j.bmax + new Vector3(1.5f, 2.5f, 1.5f);
                cell.bounds = new Bounds((lo + hi) * 0.5f, hi - lo);
            }
            for (int i = 0; i < protos.Length; i++) cell.m[i] = lists[i].Count > 0 ? lists[i].ToArray() : null;
            j.done = true;
        }

        MaterialPropertyBlock[] props;
        static readonly int HeadCenterId = Shader.PropertyToID("_HeadCenter");

        MaterialPropertyBlock Props(int p)
        {
            if (props == null || props.Length != protos.Length) props = new MaterialPropertyBlock[protos.Length];
            if (props[p] == null)
            {
                props[p] = new MaterialPropertyBlock();
                props[p].SetVector(HeadCenterId, protos[p].headCenter);
            }
            return props[p];
        }

        void Append(int slot, Matrix4x4[] a)
        {
            int need = drawCount[slot] + a.Length;
            if (need > drawBuf[slot].Length) System.Array.Resize(ref drawBuf[slot], Mathf.Max(need, drawBuf[slot].Length * 2));
            System.Array.Copy(a, 0, drawBuf[slot], drawCount[slot], a.Length);
            drawCount[slot] = need;
        }

        bool IsFlower(int p) => p >= fl0 && p < fl0 + nFlower;

        void Draw(Camera cam)
        {
            // slots: [0, n) near (every part), [n, 2n) far flowers (petals only: the stems and calyxes vanish there)
            int np = protos.Length;
            if (drawBuf.Length < np * 2)
            {
                drawBuf = new Matrix4x4[np * 2][]; drawCount = new int[np * 2];
                for (int i = 0; i < drawBuf.Length; i++) drawBuf[i] = new Matrix4x4[1024];
            }
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            for (int p = 0; p < drawCount.Length; p++) drawCount[p] = 0;
            Vector3 eye = cam.transform.position;
            float partsSq = petalsOnlyFrom > 0f ? petalsOnlyFrom * petalsOnlyFrom : float.MaxValue;
            int vis = 0;
            foreach (var cell in cells.Values)
            {
                if (!cell.any || !GeometryUtility.TestPlanesAABB(planes, cell.bounds)) continue;
                bool far = cell.bounds.SqrDistance(eye) > partsSq;
                for (int p = 0; p < np; p++)
                {
                    var a = cell.m[p];
                    if (a == null) continue;
                    Append(far && IsFlower(p) ? np + p : p, a);
                    vis += a.Length;
                }
            }
            VisibleInstances = vis;
            var bounds = new Bounds(eye, Vector3.one * (maxDist * 2.5f + 50f));
            for (int slot = 0; slot < np * 2; slot++)
            {
                int n = drawCount[slot];
                if (n == 0) continue;
                bool farSlot = slot >= np;
                int pi = farSlot ? slot - np : slot;
                var pr = protos[pi];
                bool rock = pi >= rk0;
                int subs = Mathf.Min(pr.mesh.subMeshCount, pr.materials != null ? pr.materials.Length : 0);
                for (int s = 0; s < subs; s++)
                {
                    var mat = pr.materials[s];
                    if (mat == null) continue;
                    if (farSlot && mat.shader != null && mat.shader.name != "Lulu/AlpinePetal") continue;
                    var rp = new RenderParams(mat) { shadowCastingMode = rock && edgeRockShadows ? ShadowCastingMode.On : ShadowCastingMode.Off, receiveShadows = receiveShadows, worldBounds = bounds, layer = gameObject.layer, matProps = Props(pi) };
                    for (int st = 0; st < n; st += 1023)
                        Graphics.RenderMeshInstanced(rp, pr.mesh, s, drawBuf[slot], Mathf.Min(1023, n - st), st);
                }
            }
        }
    }
}
