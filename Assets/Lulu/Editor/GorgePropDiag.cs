using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>(2026-11-25, a read-only check) Why the gorge's generated props read as low-poly lumps: for each of the
    /// gorge's and the alpine assets' FBX meshes, how the normals came in (hard / split / smooth), how coarse the surface
    /// is (the angle between neighbouring triangles), how big the triangles are against the object, and how much detail
    /// the vertex colour (Tripo's texture baked per corner) still carries. Writes Logs/gorge_prop_diag.txt.
    /// Batch: -executeMethod Lulu.EditorTools.GorgePropDiag.Run</summary>
    public static class GorgePropDiag
    {
        static readonly string[] Ids =
        {
            "plant/plant_gorge_shrub_low_v1", "plant/plant_gorge_shrub_round_v1", "plant/plant_gorge_cliff_tree_v1",
            "plant/plant_gorge_reeds_v1", "plant/plant_gorge_dead_bush_v1", "env/env_gorge_river_rock_v1",
            "plant/plant_alpine_grass_tuft_v1", "plant/plant_alpine_broadleaf_v1", "plant/plant_alpine_shrub_v1",
            "env/env_alpine_stones_v1", "env/env_alpine_boulder_b_v1",
        };

        public static void Run()
        {
            var sb = new StringBuilder();
            sb.Append("# gorge prop diag ").Append(System.DateTime.Now.ToString("s")).Append('\n');
            sb.Append("columns: verts tris | unique positions, verts per position | positions on a hard seam (normals differ > 10 deg) | corner normal vs its face: mean / p90 deg | neighbouring faces: mean / p90 / p99 dihedral deg | size (m) | median edge (m), edges per object height | colour: luma sd, mean |luma step| across an edge, share of edges whose luma step > 0.08 | importer normals\n");
            foreach (var id in Ids)
            {
                string path = "Assets/Art/Generated/" + id + ".fbx";
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                var meshes = new List<Mesh>();
                foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Mesh m) meshes.Add(m);
                if (meshes.Count == 0) { sb.Append(id).Append(": no mesh\n"); continue; }
                foreach (var m in meshes) sb.Append(Describe(id, m, mi)).Append('\n');
            }
            Directory.CreateDirectory("Logs");
            File.WriteAllText("Logs/gorge_prop_diag.txt", sb.ToString());
            Debug.Log("[GorgePropDiag]\n" + sb);
        }

        static string Describe(string id, Mesh m, ModelImporter mi)
        {
            var v = m.vertices; var n = m.normals; var c = m.colors; var tri = m.triangles;
            int V = v.Length, T = tri.Length / 3;
            // unique positions
            var pid = new int[V];
            var map = new Dictionary<Vector3Int, int>();
            for (int i = 0; i < V; i++)
            {
                var k = new Vector3Int(Mathf.RoundToInt(v[i].x * 1e5f), Mathf.RoundToInt(v[i].y * 1e5f), Mathf.RoundToInt(v[i].z * 1e5f));
                if (!map.TryGetValue(k, out int id2)) { id2 = map.Count; map[k] = id2; }
                pid[i] = id2;
            }
            int U = map.Count;
            // hard seams: positions whose vertices' normals differ
            var first = new Dictionary<int, Vector3>();
            var hard = new HashSet<int>();
            for (int i = 0; i < V; i++)
            {
                if (n.Length != V) break;
                if (!first.TryGetValue(pid[i], out var f)) first[pid[i]] = n[i];
                else if (Vector3.Angle(f, n[i]) > 10f) hard.Add(pid[i]);
            }
            // corner normal vs face normal; dihedrals via shared position edges
            var cornerAng = new List<float>();
            var faceN = new Vector3[T];
            for (int t = 0; t < T; t++)
            {
                Vector3 a = v[tri[3 * t]], b = v[tri[3 * t + 1]], cc = v[tri[3 * t + 2]];
                faceN[t] = Vector3.Cross(b - a, cc - a).normalized;
                if (n.Length == V) for (int j = 0; j < 3; j++) cornerAng.Add(Vector3.Angle(faceN[t], n[tri[3 * t + j]]));
            }
            var edgeFaces = new Dictionary<long, int>();
            var dihedral = new List<float>();
            var edgeLen = new List<float>();
            var lumStep = new List<float>();
            float Luma(Color col) => 0.2126f * col.r + 0.7152f * col.g + 0.0722f * col.b;
            for (int t = 0; t < T; t++)
                for (int j = 0; j < 3; j++)
                {
                    int i0 = tri[3 * t + j], i1 = tri[3 * t + (j + 1) % 3];
                    int a = pid[i0], b = pid[i1];
                    long key = a < b ? ((long)a << 32) | (uint)b : ((long)b << 32) | (uint)a;
                    if (edgeFaces.TryGetValue(key, out int other))
                    {
                        dihedral.Add(Vector3.Angle(faceN[t], faceN[other]));
                    }
                    else
                    {
                        edgeFaces[key] = t;
                        edgeLen.Add(Vector3.Distance(v[i0], v[i1]));
                        if (c.Length == V) lumStep.Add(Mathf.Abs(Luma(c[i0]) - Luma(c[i1])));
                    }
                }
            float lumMean = 0, lumSd = 0;
            if (c.Length == V)
            {
                foreach (var col in c) lumMean += Luma(col);
                lumMean /= V;
                foreach (var col in c) lumSd += (Luma(col) - lumMean) * (Luma(col) - lumMean);
                lumSd = Mathf.Sqrt(lumSd / V);
            }
            var size = m.bounds.size;
            float medEdge = Pct(edgeLen, 0.5f);
            int bigStep = 0; foreach (var s in lumStep) if (s > 0.08f) bigStep++;
            return string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "{0} [{1}]: {2} verts {3} tris | {4} pos, {5:0.00} v/pos | hard {6:0.0}% | corner-face {7:0.0} / {8:0.0} | dihedral {9:0.0} / {10:0.0} / {11:0.0} | size {12:0.00} x {13:0.00} x {14:0.00} | edge {15:0.000} m, {16:0} per height | luma sd {17:0.000}, step {18:0.000}, >0.08 {19:0.0}% | normals {20}, smooth {21}",
                id, m.name, V, T, U, V / (float)Mathf.Max(U, 1), 100f * hard.Count / Mathf.Max(U, 1),
                Avg(cornerAng), Pct(cornerAng, 0.9f), Avg(dihedral), Pct(dihedral, 0.9f), Pct(dihedral, 0.99f),
                size.x, size.y, size.z, medEdge, size.y / Mathf.Max(medEdge, 1e-5f),
                lumSd, Avg(lumStep), 100f * bigStep / Mathf.Max(lumStep.Count, 1),
                mi != null ? mi.importNormals.ToString() : "?", mi != null ? mi.normalSmoothingAngle.ToString(System.Globalization.CultureInfo.InvariantCulture) : "?");
        }

        static float Avg(List<float> l) { if (l.Count == 0) return 0f; double s = 0; foreach (var x in l) s += x; return (float)(s / l.Count); }
        static float Pct(List<float> l, float q) { if (l.Count == 0) return 0f; var a = l.ToArray(); System.Array.Sort(a); return a[Mathf.Clamp((int)(q * (a.Length - 1)), 0, a.Length - 1)]; }
    }
}
