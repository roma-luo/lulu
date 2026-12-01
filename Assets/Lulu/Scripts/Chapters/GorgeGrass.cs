using System.Collections.Generic;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lulu
{
    /// <summary>
    /// Real grass blades on the gorge's sandbar (Docs/GORGE_UNITY.md §8c), after chapter 1's AlpineFlora (only read, not
    /// changed): the ground round the camera is cut into square cells in the gorge's OWN coordinates (the root's local
    /// x, z), each filled once per distance band with tuft matrices drawn by Graphics.RenderMeshInstanced (material
    /// Lulu/GorgeBlade, no shadows cast). The tufts are chapter 1's grass_tuft_1..4 meshes (Resources/Alpine/AlpineFloraSet,
    /// referenced), made shorter.
    /// Where: the SAME cover as Lulu/GorgeGround's painted grass (its _Grass* properties read off the material each fill,
    /// the noise GZfbm / GZnoise of Gorge.hlsl ported below), so blades stand where the floor is painted green; near the
    /// painted edge they thin out by chance and get shorter (a ragged edge, not a cut). Height: a ray down on the floor
    /// collider (layer 8, s 140..700); steep foot slopes (normal y under minUp) are left bare.
    /// Every number is set by GorgeDirector from gorge.grass_* (tuning file); Rebuild() after a change.
    /// </summary>
    public class GorgeGrass : MonoBehaviour
    {
        public Transform root;              // the export's root (GorgeAnchor's pose): cells are in its local x, z
        public Material groundMaterial;     // Lulu/GorgeGround: the painted grass's cover (read)
        public Material bladeMaterial;      // Lulu/GorgeBlade
        public AlpineFloraSet set;          // chapter 1's tufts (read only)
        public string[] tuftNames = { "grass_tuft_1", "grass_tuft_2", "grass_tuft_3", "grass_tuft_4" };
        public int floorLayer = 8;

        [Header("Set by GorgeDirector (gorge.grass_*)")]
        public float cellSize = 8f;
        public float maxDist = 90f;
        public float nearR = 14f;
        public float nearDensity = 55f;     // tufts per m2 within nearR (chapter 1: 60)
        public float farK = 1f;             // density at nearR beyond, x this, falling with 1/r^2
        public float farThinFrom = 45f, farThin = 0.45f;
        public Vector2 height = new Vector2(0.22f, 0.42f);   // tuft height range (m)
        public float grow = 160f;           // farther tufts bigger: x (1 + r / grow)
        public float edgeSoft = 0.06f;      // the ragged edge: cover from (cut - this) none .. (cut + this) full
        public float edgeShort = 0.5f;      // tufts at the very edge are this share as tall
        public float minUp = 0.78f;         // floor normal y under this: no grass
        public float tilt = 0.12f;          // radians of lean
        public float buildMs = 4f;
        public int slice = 600;
        public int maxInstances = 400000;
        public bool on = true;
        public bool freeze;                 // a filled cell is kept whatever band the camera's distance puts it in now

        static readonly float[] TierR = { 0f, 12f, 16f, 22f, 32f, 45f, 64f, 90f, 128f };

        class Cell { public int ix, iz, tier, count; public Matrix4x4[][] m; public Bounds bounds; public bool any; }
        readonly Dictionary<long, Cell> cells = new Dictionary<long, Cell>();
        readonly List<(float d, int ix, int iz, int tier)> want = new List<(float, int, int, int)>();
        readonly HashSet<long> seen = new HashSet<long>();
        Mesh[] tufts; float[] tuftH;
        Matrix4x4[][] drawBuf; int[] drawCount;
        readonly Plane[] planes = new Plane[6];
        int total;
        bool dirty;
        Vector4 boundsLocal = new Vector4(-1e9f, 1e9f, -1e9f, 1e9f);   // x min, x max, z min, z max (local) where grass may be
        GorgeRoute route;
        float[] baseProf; float prof0 = -330f, profDs = 2f;
        float waterY;
        // the cover's numbers (from the ground material)
        Vector4 gS, gAbove, gRag; float gGone, gPatch, gSlope, gCut, gOn;

        public int Pending { get; private set; } = 1;
        public int Total => total;
        public int Visible { get; private set; }

        public void Setup(AlpineParams p, GorgeRoute r)
        {
            route = r;
            waterY = p.F("anchor.water_y", 0f);
            baseProf = p.Arr("profiles.base", null);
            prof0 = p.F("profiles.s0", -330f); profDs = Mathf.Max(p.F("profiles.ds", 2f), 0.1f);
            // where the sandbar's grass can be: the route between the grass's s range, +- 170 m across
            var gs = groundMaterial != null && groundMaterial.HasProperty("_GrassS") ? groundMaterial.GetVector("_GrassS") : new Vector4(150, 165, 268, 298);
            float gone = groundMaterial != null && groundMaterial.HasProperty("_GrassGone") ? groundMaterial.GetFloat("_GrassGone") : 322f;
            float x0 = 1e9f, x1 = -1e9f, z0 = 1e9f, z1 = -1e9f;
            if (route != null && route.Count > 1)
                for (float sv = gs.x - 5f; sv <= gone + 5f; sv += 4f)
                {
                    var a = route.At(sv);
                    x0 = Mathf.Min(x0, a.x - 170f); x1 = Mathf.Max(x1, a.x + 170f); z0 = Mathf.Min(z0, a.z - 170f); z1 = Mathf.Max(z1, a.z + 170f);
                }
            if (x0 < x1) boundsLocal = new Vector4(x0, x1, z0, z1);
            Rebuild();
        }

        public void Rebuild() { dirty = true; }

        void Prepare()
        {
            var l = new List<Mesh>(); var hs = new List<float>();
            if (set != null)
                foreach (var n in tuftNames) { var pr = set.Find(n); if (pr != null && pr.mesh != null) { l.Add(pr.mesh); hs.Add(Mathf.Max(pr.mesh.bounds.max.y, 0.05f)); } }
            tufts = l.ToArray(); tuftH = hs.ToArray();
            drawBuf = new Matrix4x4[tufts.Length][]; drawCount = new int[tufts.Length];
            for (int i = 0; i < tufts.Length; i++) drawBuf[i] = new Matrix4x4[1024];
            Debug.Log($"[Gorge] grass: {tufts.Length} tuft meshes (heights {string.Join(", ", hs)})");
        }

        void ReadCover()
        {
            var g = groundMaterial;
            bool ok = g != null && g.HasProperty("_GrassS");
            gS = ok ? g.GetVector("_GrassS") : new Vector4(150, 165, 268, 298);
            gGone = ok ? g.GetFloat("_GrassGone") : 322f;
            gAbove = ok ? g.GetVector("_GrassAbove") : new Vector4(0.18f, 0.5f, 0, 0);
            gPatch = ok ? g.GetFloat("_GrassPatch") : 26f;
            gSlope = ok ? g.GetFloat("_GrassSlope") : 0.15f;
            gRag = ok ? g.GetVector("_GrassRag") : new Vector4(0.3f, 1.6f, 0, 0);
            gCut = ok ? g.GetFloat("_GrassCut") : 0.54f;
            gOn = ok ? g.GetFloat("_Grass") : 1f;
        }

        // ---------------------------------------------------------------- Gorge.hlsl's noise (GZhash, GZnoise, GZfbm)
        static float Frac(float x) => x - Mathf.Floor(x);
        static float Hash3(float x, float y, float z)
        {
            x = Frac(x * 0.3183099f + 0.1f) * 17f; y = Frac(y * 0.3183099f + 0.1f) * 17f; z = Frac(z * 0.3183099f + 0.1f) * 17f;
            return Frac(x * y * z * (x + y + z));
        }
        public static float Noise(Vector3 p)
        {
            float ix = Mathf.Floor(p.x), iy = Mathf.Floor(p.y), iz = Mathf.Floor(p.z);
            float fx = p.x - ix, fy = p.y - iy, fz = p.z - iz;
            fx = fx * fx * (3f - 2f * fx); fy = fy * fy * (3f - 2f * fy); fz = fz * fz * (3f - 2f * fz);
            float a = Mathf.Lerp(Hash3(ix, iy, iz), Hash3(ix + 1, iy, iz), fx), b = Mathf.Lerp(Hash3(ix, iy + 1, iz), Hash3(ix + 1, iy + 1, iz), fx);
            float c = Mathf.Lerp(Hash3(ix, iy, iz + 1), Hash3(ix + 1, iy, iz + 1), fx), d = Mathf.Lerp(Hash3(ix, iy + 1, iz + 1), Hash3(ix + 1, iy + 1, iz + 1), fx);
            return Mathf.Lerp(Mathf.Lerp(a, b, fy), Mathf.Lerp(c, d, fy), fz);
        }
        public static float Fbm(Vector3 x, float detail)
        {
            float a = Noise(x), w = 1f, sum = a;
            if (detail >= 1f) { w = 0.5f; sum += Noise(x * 2.03f + new Vector3(11.7f, 11.7f, 11.7f)) * w; }
            if (detail >= 2f) { sum += Noise(x * 4.11f + new Vector3(3.1f, 3.1f, 3.1f)) * 0.25f; w += 0.25f; }
            return sum / (1f + w);
        }
        static float Ramp(float x, float a, float b) => Mathf.Clamp01((x - a) / (b - a));

        float BaseAt(float s)
        {
            if (baseProf == null || baseProf.Length == 0) return 0f;
            float f = (s - prof0) / profDs;
            int i = Mathf.Clamp(Mathf.FloorToInt(f), 0, baseProf.Length - 1), j = Mathf.Min(i + 1, baseProf.Length - 1);
            return Mathf.Lerp(baseProf[i], baseProf[j], Mathf.Clamp01(f - i));
        }

        /// <summary>The painted grass's cover at a local point (GorgeGround's `cov`, before the cut) and how much of it is
        /// allowed there (inn x above), as the shader works them out.</summary>
        float Cover(Vector3 lp, float s, out float allow)
        {
            float inn = Ramp(s, gS.x, gS.y) * Ramp(s, gGone, gS.w);
            float above = Mathf.Max(Ramp(lp.y - waterY, gAbove.x, gAbove.y), Ramp(s, 300f, 320f));
            allow = inn * above * gOn;
            if (allow <= 0f) return 0f;
            float hf = lp.y - BaseAt(s);
            float cov = Fbm(lp / Mathf.Max(gPatch, 1f), 2f) + Ramp(hf, 0.8f, 3.5f) * gSlope;
            cov += (Fbm(lp / Mathf.Max(gRag.y, 0.1f) + new Vector3(7.1f, 7.1f, 7.1f), 2f) - 0.5f) * gRag.x;
            cov += (Noise(lp / Mathf.Max(gRag.y * 0.3f, 0.05f) + new Vector3(2.9f, 2.9f, 2.9f)) - 0.5f) * gRag.x;
            return cov;
        }

        // ---------------------------------------------------------------- cells
        static long Key(int ix, int iz) => ((long)ix << 32) ^ (uint)iz;
        static uint Hash(uint a, uint b, uint c, uint d)
        {
            uint h = a * 0x9E3779B1u ^ (b + 0x7F4A7C15u) * 0x85EBCA77u ^ (c + 0x165667B1u) * 0xC2B2AE3Du ^ (d + 0x27D4EB2Fu) * 0x2545F491u;
            h ^= h >> 15; h *= 0x2C1B3C6Du; h ^= h >> 12; h *= 0x297A2D39u; h ^= h >> 15;
            return h;
        }
        static float H(int ix, int iz, int i, int k) => (Hash((uint)ix, (uint)iz, (uint)i, (uint)k) & 0xFFFFFF) / 16777216f;
        static int TierOf(float r) { int t = 0; while (t < TierR.Length - 1 && r >= TierR[t + 1]) t++; return t; }
        float Thin(float r) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(farThinFrom, farThinFrom + 25f, r));
        float Dens(float r) => nearDensity * (r <= nearR ? 1f : farK * nearR * nearR / (r * r)) * Mathf.Lerp(1f, farThin, Thin(r));
        float Size(float r) => (1f + r / Mathf.Max(grow, 1f)) * Mathf.Lerp(1f, 1f / Mathf.Sqrt(Mathf.Max(farThin, 0.05f)), Thin(r));

        void Update()
        {
            if (tufts == null) Prepare();
            if (tufts.Length == 0 || root == null || bladeMaterial == null) return;
            if (dirty) { cells.Clear(); total = 0; dirty = false; job = null; ReadCover(); }
            if (!on) { Pending = 0; Visible = 0; return; }
            var cam = Camera.main;
            if (cam == null) return;
            Vector3 c = root.InverseTransformPoint(cam.transform.position);
            int r = Mathf.CeilToInt(maxDist / cellSize) + 1;
            int cx = Mathf.FloorToInt(c.x / cellSize), cz = Mathf.FloorToInt(c.z / cellSize);
            want.Clear(); seen.Clear();
            for (int iz = cz - r; iz <= cz + r; iz++)
                for (int ix = cx - r; ix <= cx + r; ix++)
                {
                    float x0 = ix * cellSize, z0 = iz * cellSize;
                    if (x0 + cellSize < boundsLocal.x || x0 > boundsLocal.y || z0 + cellSize < boundsLocal.z || z0 > boundsLocal.w) continue;
                    float dx = Mathf.Max(0f, Mathf.Max(x0 - c.x, c.x - (x0 + cellSize))), dz = Mathf.Max(0f, Mathf.Max(z0 - c.z, c.z - (z0 + cellSize)));
                    float d = Mathf.Sqrt(dx * dx + dz * dz);
                    if (d > maxDist) continue;
                    long key = Key(ix, iz);
                    seen.Add(key);
                    int tier = TierOf(d);
                    if (cells.TryGetValue(key, out var have) && (have.tier == tier || freeze)) continue;
                    want.Add((d, ix, iz, tier));
                }
            if (cells.Count > seen.Count)
            {
                var drop = new List<long>();
                foreach (var kv in cells) if (!seen.Contains(kv.Key)) drop.Add(kv.Key);
                foreach (var k in drop) { total -= cells[k].count; cells.Remove(k); }
            }
            want.Sort((a, b) => a.d.CompareTo(b.d));
            Pending = want.Count;
            float t0 = Time.realtimeSinceStartup;
            int wi = 0;
            while (true)
            {
                if (buildMs > 0f && (Time.realtimeSinceStartup - t0) * 1000f > buildMs) break;
                if (job == null)
                {
                    while (wi < want.Count)
                    {
                        var w = want[wi++];
                        bool has = cells.TryGetValue(Key(w.ix, w.iz), out var oc);
                        if (has && oc.tier == w.tier) continue;
                        if (total > maxInstances && w.d > nearR) { Pending--; continue; }
                        job = new Job { cell = new Cell { ix = w.ix, iz = w.iz, tier = w.tier, m = new Matrix4x4[tufts.Length][] }, lists = new List<Matrix4x4>[tufts.Length] };
                        for (int i = 0; i < tufts.Length; i++) job.lists[i] = new List<Matrix4x4>();
                        job.bmin = new Vector3(1e9f, 1e9f, 1e9f); job.bmax = -job.bmin;
                        // s and its direction at the cell's middle (points in it: s + along the tangent)
                        Vector3 mid = new Vector3((w.ix + 0.5f) * cellSize, 0f, (w.iz + 0.5f) * cellSize);
                        job.s0 = route != null ? route.Project(mid, true) : 200f;
                        Vector3 a = route != null ? route.At(job.s0) : mid, b = route != null ? route.At(job.s0 + 2f) : mid + Vector3.forward;
                        Vector3 tg = b - a; tg.y = 0f; job.tan = tg.sqrMagnitude > 1e-6f ? tg.normalized : Vector3.forward;
                        job.mid = mid;
                        break;
                    }
                    if (job == null) break;
                }
                Step(job, Mathf.Max(slice, 64), c);
                if (job.done)
                {
                    long key = Key(job.cell.ix, job.cell.iz);
                    int old = cells.TryGetValue(key, out var oc) ? oc.count : 0;
                    total += job.cell.count - old;
                    cells[key] = job.cell;
                    job = null;
                    Pending--;
                }
            }
            Draw(cam);
        }

        class Job { public Cell cell; public List<Matrix4x4>[] lists; public Vector3 bmin, bmax, mid, tan; public float s0; public int next; public bool done; }
        Job job;

        void Step(Job j, int budget, Vector3 camL)
        {
            var cell = j.cell;
            int ix = cell.ix, iz = cell.iz;
            float x0 = ix * cellSize, z0 = iz * cellSize;
            float rRef = TierR[cell.tier];
            float rNext = cell.tier + 1 < TierR.Length ? TierR[cell.tier + 1] : maxDist + cellSize * 1.5f;
            float dMax = Dens(rRef);
            int n = Mathf.CeilToInt(dMax * cellSize * cellSize);
            int i0 = j.next, i1 = Mathf.Min(n, i0 + budget);
            j.next = i1;
            var px = new List<Vector3>(); var idx = new List<int>(); var rr = new List<float>(); var sv = new List<float>();
            for (int i = i0; i < i1; i++)
            {
                float x = x0 + H(ix, iz, i, 0) * cellSize, z = z0 + H(ix, iz, i, 1) * cellSize;
                float dx = x - camL.x, dz = z - camL.z, d = Mathf.Sqrt(dx * dx + dz * dz);
                if (d > maxDist) continue;
                if (H(ix, iz, i, 2) * dMax > Dens(Mathf.Clamp(d, rRef, rNext))) continue;
                px.Add(new Vector3(x, 0f, z)); idx.Add(i); rr.Add(d);
                sv.Add(j.s0 + Vector3.Dot(new Vector3(x, 0f, z) - j.mid, j.tan));
            }
            int n2 = px.Count;
            if (n2 > 0)
            {
                var cmds = new NativeArray<RaycastCommand>(n2, Allocator.TempJob);
                var hits = new NativeArray<RaycastHit>(n2, Allocator.TempJob);
                var qp = new QueryParameters(1 << floorLayer, false, QueryTriggerInteraction.Ignore, false);
                for (int i = 0; i < n2; i++) cmds[i] = new RaycastCommand(root.TransformPoint(px[i] + Vector3.up * 400f), -root.up, qp, 900f);
                RaycastCommand.ScheduleBatch(cmds, hits, 64, 1).Complete();
                for (int i = 0; i < n2; i++)
                {
                    if (hits[i].collider == null) continue;
                    Vector3 nl = root.InverseTransformDirection(hits[i].normal);
                    if (nl.y < minUp) continue;
                    Vector3 lp = root.InverseTransformPoint(hits[i].point);
                    float cov = Cover(lp, sv[i], out float allow);
                    if (allow <= 0.001f) continue;
                    int k = idx[i];
                    float keep = Ramp(cov, gCut - edgeSoft, gCut + edgeSoft) * allow;
                    if (H(ix, iz, k, 3) >= keep) continue;
                    int proto = Mathf.Min((int)(H(ix, iz, k, 4) * tufts.Length), tufts.Length - 1);
                    float hgt = Mathf.Lerp(height.x, height.y, H(ix, iz, k, 5)) * Mathf.Lerp(edgeShort, 1f, keep) * Size(rr[i]);
                    float sy = hgt / tuftH[proto];
                    float sxz = sy * Mathf.Lerp(1.0f, 1.35f, H(ix, iz, k, 6));       // (shorter than chapter 1's: kept as wide)
                    var rot = root.rotation * Quaternion.Euler((H(ix, iz, k, 8) - 0.5f) * 2f * tilt * Mathf.Rad2Deg, H(ix, iz, k, 7) * 360f, (H(ix, iz, k, 9) - 0.5f) * 2f * tilt * Mathf.Rad2Deg);
                    Vector3 wp = hits[i].point - root.up * 0.01f;
                    j.lists[proto].Add(Matrix4x4.TRS(wp, rot, new Vector3(sxz, sy, sxz)));
                    j.bmin = Vector3.Min(j.bmin, wp); j.bmax = Vector3.Max(j.bmax, wp);
                    cell.count++;
                }
                cmds.Dispose(); hits.Dispose();
            }
            if (j.next < n) return;
            if (cell.count > 0)
            {
                cell.any = true;
                Vector3 lo = j.bmin - Vector3.one, hi = j.bmax + new Vector3(1f, 2f, 1f);
                cell.bounds = new Bounds((lo + hi) * 0.5f, hi - lo);
            }
            for (int i = 0; i < tufts.Length; i++) cell.m[i] = j.lists[i].Count > 0 ? j.lists[i].ToArray() : null;
            j.done = true;
        }

        void Draw(Camera cam)
        {
            GeometryUtility.CalculateFrustumPlanes(cam, planes);
            for (int p = 0; p < drawCount.Length; p++) drawCount[p] = 0;
            int vis = 0;
            foreach (var cell in cells.Values)
            {
                if (!cell.any || !GeometryUtility.TestPlanesAABB(planes, cell.bounds)) continue;
                for (int p = 0; p < tufts.Length; p++)
                {
                    var a = cell.m[p];
                    if (a == null) continue;
                    int need = drawCount[p] + a.Length;
                    if (need > drawBuf[p].Length) System.Array.Resize(ref drawBuf[p], Mathf.Max(need, drawBuf[p].Length * 2));
                    System.Array.Copy(a, 0, drawBuf[p], drawCount[p], a.Length);
                    drawCount[p] = need; vis += a.Length;
                }
            }
            Visible = vis;
            var wb = new Bounds(cam.transform.position, Vector3.one * (maxDist * 2.5f + 50f));
            for (int p = 0; p < tufts.Length; p++)
            {
                int n = drawCount[p];
                if (n == 0) continue;
                var rp = new RenderParams(bladeMaterial) { shadowCastingMode = ShadowCastingMode.Off, receiveShadows = true, worldBounds = wb, layer = gameObject.layer };
                for (int sm = 0; sm < tufts[p].subMeshCount; sm++)
                    for (int st = 0; st < n; st += 1023)
                        Graphics.RenderMeshInstanced(rp, tufts[p], sm, drawBuf[p], Mathf.Min(1023, n - st), st);
            }
        }
    }
}
