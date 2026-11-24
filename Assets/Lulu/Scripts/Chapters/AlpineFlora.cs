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
        AlpineFloraSet.Proto[] protos;     // grass first, then flowers
        int nGrass, nFlower;
        float[] flowerCum;
        Matrix4x4[][] drawBuf;
        int[] drawCount;
        readonly Plane[] planes = new Plane[6];
        int totalInstances;
        public int Pending { get; private set; } = 1;
        public int TotalInstances => totalInstances;
        public int VisibleInstances { get; private set; }
        public int Version { get; private set; }
        bool dirtyAll;

        NativeArray<ushort> maskData, heightData;
        int maskW, maskH, maskCh, hW, hH, hCh;
        bool maskOk, heightOk;

        void Start()
        {
            Prepare();
        }

        public void Prepare()
        {
            if (set == null) { Debug.LogWarning("[Alpine] flora: no AlpineFloraSet"); return; }
            var g = new List<AlpineFloraSet.Proto>();
            foreach (var n in grassNames) { var p = set.Find(n); if (p != null && p.mesh != null) g.Add(p); }
            nGrass = g.Count;
            var f = new List<AlpineFloraSet.Proto>();
            var w = new List<float>();
            for (int i = 0; i < flowerNames.Length; i++)
            {
                var p = set.Find(flowerNames[i]);
                if (p != null && p.mesh != null) { f.Add(p); w.Add(i < flowerWeights.Length ? flowerWeights[i] : 1f); }
            }
            nFlower = f.Count;
            g.AddRange(f);
            protos = g.ToArray();
            props = null;
            flowerCum = new float[nFlower];
            float sum = 0f; foreach (var x in w) sum += x;
            float acc = 0f;
            for (int i = 0; i < nFlower; i++) { acc += w[i]; flowerCum[i] = sum > 0 ? acc / sum : (i + 1f) / nFlower; }
            drawBuf = new Matrix4x4[protos.Length][];
            drawCount = new int[protos.Length];
            for (int i = 0; i < protos.Length; i++) drawBuf[i] = new Matrix4x4[1024];
            ReadMaps();
            Debug.Log($"[Alpine] flora: {nGrass} grass and {nFlower} flower prototypes; masks {(maskOk ? maskW + "x" + maskH + "x" + maskCh : "none")}, height {(heightOk ? hW + "x" + hH : "none")}");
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

        // the masks: R flower, G thin patches, B tall stands, A can grow (0..1)
        Vector4 Mask(float x, float z) => Mask(x, z, out _);
        // minY: the lowest a plant may stand here (only set where a planting, not the masks, let it grow)
        Vector4 Mask(float x, float z, out float minY)
        {
            minY = float.NegativeInfinity;
            float u = (x - maskBounds.x) / (maskBounds.y - maskBounds.x), v = (z - maskBounds.z) / (maskBounds.w - maskBounds.z);
            Vector4 m;
            if (!maskOk || u < 0f || u > 1f || v < 0f || v > 1f) m = Vector4.zero;
            else if (maskCh < 0) { var c = masks.GetPixelBilinear(u, v); m = new Vector4(c.r, c.g, c.b, c.a); }
            else
            {
                int px = Mathf.Clamp((int)(u * maskW), 0, maskW - 1), py = Mathf.Clamp((int)(v * maskH), 0, maskH - 1);
                int i = (py * maskW + px) * maskCh;
                const float k = 1f / 65535f;
                m = maskCh >= 4 ? new Vector4(maskData[i] * k, maskData[i + 1] * k, maskData[i + 2] * k, maskData[i + 3] * k)
                                : new Vector4(maskData[i] * k, 0.5f, 0.5f, 1f);
            }
            bool masksAllow = m.w >= 0.5f;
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
        }
        FillJob job;
        [Tooltip("Candidate points per slice of a cell's filling")] public int slice = 600;

        FillJob StartFill(int ix, int iz, int tier, Vector3 cam)
        {
            var j = new FillJob { cell = new Cell { ix = ix, iz = iz, tier = tier, m = new Matrix4x4[protos.Length][] }, lists = new List<Matrix4x4>[protos.Length], cam = cam };
            for (int i = 0; i < protos.Length; i++) j.lists[i] = new List<Matrix4x4>();
            j.bmin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue); j.bmax = -j.bmin;
            return j;
        }

        /// <summary>One slice of a cell's filling: up to `budget` candidate points; done when both kinds are through.</summary>
        void StepFill(FillJob j, int budget)
        {
            var cell = j.cell;
            int ix = cell.ix, iz = cell.iz, tier = cell.tier;
            Vector3 cam = j.cam;
            var lists = j.lists;
            float x0 = ix * cellSize, z0 = iz * cellSize, area = cellSize * cellSize;
            float rRef = TierR[tier];
            float rNext = tier + 1 < TierR.Length ? TierR[tier + 1] : maxDist + cellSize * 1.5f;
            // candidates: grass (kind 0) and flowers (kind 1)
            var px = new List<float>(); var pz = new List<float>(); var kindL = new List<int>(); var idx = new List<int>(); var rr = new List<float>();
            var mk = new List<Vector4>();
            var lowest = new List<float>();
            int examined = 0;
            for (int kind = j.kind; kind < 2 && examined < budget; kind++)
            {
                bool skip = (kind == 0 && (nGrass == 0 || !drawGrass)) || (kind == 1 && (nFlower == 0 || !drawFlowers));
                float dMax = kind == 0 ? GrassDens(rRef) : FlowerDens(rRef);
                int n = skip ? 0 : Mathf.CeilToInt(dMax * area);
                int i0 = kind == j.kind ? j.next : 0;
                int i1 = Mathf.Min(n, i0 + (budget - examined));
                examined += i1 - i0;
                if (i1 < n) { j.kind = kind; j.next = i1; }
                else { j.kind = kind + 1; j.next = 0; }
                for (int i = i0; i < i1; i++)
                {
                    float x = x0 + H(ix, iz, i, kind * 16 + 0) * cellSize, z = z0 + H(ix, iz, i, kind * 16 + 1) * cellSize;
                    float dx = x - cam.x, dz = z - cam.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > maxDist) continue;
                    // (the density and the near / far rule go by the CELL's band, not by this point's distance at the
                    // time of filling: a cell filled while the camera was 20 m off stays as it is when the camera comes
                    // closer within the same band, and per-point rules left bare, grassless squares round Lulu, run fly1)
                    // the density still falls off inside a far band, but only within the band's own range
                    float dBand = Mathf.Clamp(d, rRef, rNext);
                    float dens = kind == 0 ? GrassDens(dBand) : FlowerDens(dBand);
                    if (H(ix, iz, i, kind * 16 + 2) * dMax > dens) continue;
                    var m = Mask(x, z, out float minY);
                    if (m.w < 0.5f) continue;
                    float pfl = Mathf.Clamp01(flowerBase + m.x * maskGain);
                    if (kind == 0)
                    {
                        if (H(ix, iz, i, 3) > patchKeep + (1f - patchKeep) * m.y) continue;
                        if (rRef > nearR && H(ix, iz, i, 4) < pfl) continue;      // far: a point is grass or a flower
                    }
                    else if (H(ix, iz, i, 16 + 3) >= Mathf.Clamp01(pfl * flowerProbK)) continue;
                    m.w = 1f;   // (from here on: the grass's height factor; the mask's A is used up)
                    if (clearings.Count > 0)
                    {
                        float ck = ClearingAt(x, z, out int cw);
                        if (ck > 0f)
                        {
                            float keep = kind == 0 ? clearings[cw].grassKeep : clearings[cw].flowerKeep;
                            if (H(ix, iz, i, kind * 16 + 11) >= Mathf.Lerp(1f, Mathf.Clamp01(keep), ck)) continue;
                            if (kind == 0) m.w = Mathf.Lerp(1f, Mathf.Max(clearings[cw].grassScale, 0.05f), ck);
                        }
                    }
                    px.Add(x); pz.Add(z); kindL.Add(kind); idx.Add(i); rr.Add(d); mk.Add(m); lowest.Add(minY);
                }
            }
            int n2 = px.Count;
            if (n2 > 0)
            {
                // the height: one ray each, down onto the floor collider
                var cmds = new NativeArray<RaycastCommand>(n2, Allocator.TempJob);
                var hits = new NativeArray<RaycastHit>(n2, Allocator.TempJob);
                var qp = new QueryParameters(1 << floorLayer, false, QueryTriggerInteraction.Ignore, false);
                for (int i = 0; i < n2; i++) cmds[i] = new RaycastCommand(new Vector3(px[i], 1500f, pz[i]), Vector3.down, qp, 3000f);
                RaycastCommand.ScheduleBatch(cmds, hits, 64, 1).Complete();
                Vector3 bmin = j.bmin, bmax = j.bmax;
                for (int i = 0; i < n2; i++)
                {
                    float y;
                    if (hits[i].collider != null) y = hits[i].point.y;
                    else if (heightFallbackFrom >= 0f && rr[i] > heightFallbackFrom && Height(px[i], pz[i], out y)) { }
                    else continue;
                    if (y < lowest[i]) continue;          // (a planting's plant on the cliff under the tip: no)
                    int kind = kindL[i], k = idx[i], s = kind * 16;
                    float grow = Grow(rr[i]) * ThinSize(rr[i]);
                    Matrix4x4 mat;
                    int proto;
                    if (kind == 0)
                    {
                        proto = Mathf.Min((int)(H(ix, iz, k, 5) * nGrass), nGrass - 1);
                        float sc = Mathf.Lerp(grassScale.x, grassScale.y, H(ix, iz, k, 6)) * grow;
                        float tall = Mathf.Lerp(grassTall.x, grassTall.y, mk[i].z);
                        float sy = sc * Mathf.Lerp(grassStretch.x, grassStretch.y, H(ix, iz, k, 7)) * tall * mk[i].w;
                        var rot = Quaternion.Euler((H(ix, iz, k, 9) - 0.5f) * 2f * grassTiltRad * Mathf.Rad2Deg, H(ix, iz, k, 8) * 360f,
                                                   (H(ix, iz, k, 10) - 0.5f) * 2f * grassTiltRad * Mathf.Rad2Deg);
                        mat = Matrix4x4.TRS(new Vector3(px[i], y - sink, pz[i]), rot, new Vector3(sc, sy, sc));
                    }
                    else
                    {
                        float hk = H(ix, iz, k, s + 5);
                        int f = 0;
                        while (f < nFlower - 1 && hk > flowerCum[f]) f++;
                        proto = nGrass + f;
                        float u = Mathf.Pow(H(ix, iz, k, s + 6), flowerPow);
                        float sc = Mathf.Lerp(flowerScale.x, flowerScale.y, u) * grow * (rr[i] > nearR ? flowerFarScale : 1f);
                        float yaw = sunYaw + (H(ix, iz, k, s + 7) - 0.5f) * 2f * yawJitter;
                        var rot = Quaternion.Euler((H(ix, iz, k, s + 9) - 0.5f) * 2f * flowerTiltRad * Mathf.Rad2Deg, yaw,
                                                   (H(ix, iz, k, s + 10) - 0.5f) * 2f * flowerTiltRad * Mathf.Rad2Deg);
                        mat = Matrix4x4.TRS(new Vector3(px[i], y - sink, pz[i]), rot, new Vector3(sc * headK, sc, sc * headK));
                    }
                    lists[proto].Add(mat);
                    var p = new Vector3(px[i], y, pz[i]);
                    bmin = Vector3.Min(bmin, p); bmax = Vector3.Max(bmax, p);
                    cell.count++;
                }
                cmds.Dispose(); hits.Dispose();
                j.bmin = bmin; j.bmax = bmax;
            }
            if (j.kind < 2) return;
            // through: the cell's arrays and bounds
            if (cell.count > 0)
            {
                cell.any = true;
                Vector3 lo = j.bmin - new Vector3(1f, 1f, 1f), hi = j.bmax + new Vector3(1f, 2.5f, 1f);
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
                    Append(far && p >= nGrass ? np + p : p, a);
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
                var pr = protos[farSlot ? slot - np : slot];
                int subs = Mathf.Min(pr.mesh.subMeshCount, pr.materials != null ? pr.materials.Length : 0);
                for (int s = 0; s < subs; s++)
                {
                    var mat = pr.materials[s];
                    if (mat == null) continue;
                    if (farSlot && mat.shader != null && mat.shader.name != "Lulu/AlpinePetal") continue;
                    var rp = new RenderParams(mat) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = receiveShadows, worldBounds = bounds, layer = gameObject.layer, matProps = Props(farSlot ? slot - np : slot) };
                    for (int st = 0; st < n; st += 1023)
                        Graphics.RenderMeshInstanced(rp, pr.mesh, s, drawBuf[slot], Mathf.Min(1023, n - st), st);
                }
            }
        }
    }
}
