using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// (Eva 2026-11-23) The cliff tip's real ground as a collider. The tip is an overhang: the drawn ground (alpine_static) goes on
    /// over the drop, but the floor collider has holes there (Lulu fell through beside the big flower) and the height map gives the
    /// cliff's foot. This bakes the drawn ground's triangles within `Radius` of the tip (world space, facing up) into
    /// Assets/Lulu/Resources/Alpine/tip_floor.asset; chapter 1 puts it under him as a second floor (layer 8), and the meadow's
    /// grass, which is placed by rays onto layer 8, then grows on the real tip.
    /// alpine_static is not readable: it is made readable for the bake and set back after.
    /// Menu: Lulu/Art/Bake Cliff Tip Floor (with 10_Wasteland open or not: it opens it).
    /// </summary>
    public static class TipFloorBake
    {
        const string ModelPath = "Assets/Art/Alpine/alpine_static.fbx";
        const string OutPath = "Assets/Lulu/Resources/Alpine/tip_floor.asset";
        static readonly Vector2 Tip = new Vector2(2.4f, 369f);     // the big flower (chapter 1 moves it there at its start)
        const float Radius = 45f;
        const float MinUp = 0.25f;                                  // triangles facing up at least this much (not the cliff walls)

        [MenuItem("Lulu/Art/Bake Cliff Tip Floor")]
        public static void Bake()
        {
            var imp = AssetImporter.GetAtPath(ModelPath) as ModelImporter;
            if (imp == null) { Debug.LogError("[Lulu] no " + ModelPath); return; }
            if (EditorApplication.isPlaying) { Debug.LogError("[Lulu] stop Play first"); return; }
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            bool wasReadable = imp.isReadable;
            try
            {
                if (!wasReadable) { imp.isReadable = true; imp.SaveAndReimport(); }
                var scene = EditorSceneManager.OpenScene("Assets/Lulu/Scenes/10_Wasteland.unity", OpenSceneMode.Single);
                var model = AssetDatabase.LoadAssetAtPath<GameObject>(ModelPath);
                var verts = new List<Vector3>(); var tris = new List<int>();
                int used = 0;
                foreach (var root in scene.GetRootGameObjects())
                    foreach (var mf in root.GetComponentsInChildren<MeshFilter>(true))
                    {
                        var m = mf.sharedMesh;
                        if (m == null || AssetDatabase.GetAssetPath(m) != ModelPath) continue;
                        used++;
                        var v = m.vertices; var w = new Vector3[v.Length];
                        var M = mf.transform.localToWorldMatrix;
                        for (int i = 0; i < v.Length; i++) w[i] = M.MultiplyPoint3x4(v[i]);
                        var remap = new Dictionary<int, int>();
                        for (int s = 0; s < m.subMeshCount; s++)
                        {
                            var t = m.GetTriangles(s);
                            for (int k = 0; k < t.Length; k += 3)
                            {
                                Vector3 a = w[t[k]], b = w[t[k + 1]], c = w[t[k + 2]];
                                Vector3 cen = (a + b + c) / 3f;
                                if (Vector2.Distance(new Vector2(cen.x, cen.z), Tip) > Radius) continue;
                                Vector3 n = Vector3.Cross(b - a, c - a);
                                if (n.sqrMagnitude < 1e-12f) continue;
                                n.Normalize();
                                // either winding: the drawn ground may face up either way round
                                if (Mathf.Abs(n.y) < MinUp) continue;
                                foreach (int idx in new[] { t[k], t[k + 1], t[k + 2] })
                                {
                                    if (!remap.TryGetValue(idx, out int ni)) { ni = verts.Count; verts.Add(w[idx]); remap[idx] = ni; }
                                    tris.Add(ni);
                                }
                            }
                        }
                    }
                if (tris.Count == 0) { Debug.LogError($"[Lulu] tip floor: no triangles near {Tip} ({used} meshes of {ModelPath} in the scene)"); return; }
                var mesh = new Mesh { name = "tip_floor", indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
                mesh.SetVertices(verts); mesh.SetTriangles(tris, 0); mesh.RecalculateBounds(); mesh.RecalculateNormals();
                System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(OutPath));
                var old = AssetDatabase.LoadAssetAtPath<Mesh>(OutPath);
                if (old != null) { EditorUtility.CopySerialized(mesh, old); EditorUtility.SetDirty(old); }
                else AssetDatabase.CreateAsset(mesh, OutPath);
                AssetDatabase.SaveAssets();
                Debug.Log($"[Lulu] tip floor baked: {tris.Count / 3} triangles, {verts.Count} vertices, bounds {mesh.bounds} -> {OutPath}");
            }
            finally
            {
                if (!wasReadable) { imp.isReadable = false; imp.SaveAndReimport(); }
            }
        }
    }
}
