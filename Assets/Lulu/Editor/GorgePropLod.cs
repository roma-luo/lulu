using System.Collections.Generic;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lulu.EditorTools
{
    /// <summary>(2026-11-25, the pool's frame time; GORGE_UNITY §8e) LODs for the gorge's five v2 props. In view at the pool:
    /// ~1750 props, 31 million triangles (each v2 ~24 000), drawn in the main camera, four shadow cascades and the mirror.
    /// Each prefab gets a LODGroup: LOD0 the v2 as it was, LOD1 &lt;id&gt;_v2_lod1.fbx (~3 500 triangles), LOD2 &lt;id&gt;_v2_lod2.fbx
    /// (~700; casts no shadow), culled below the last height. The lower copies are made in Blender
    /// (Tools/blender/gorge/make_prop_lods.py: the v2 FBX welded and collapsed, its vertex colour kept). Prefab names and
    /// the v2 FBX are unchanged. Run by SceneBuilder.BuildGorge before the props are placed (idempotent: the LOD children
    /// it made before are replaced). Batch alone: -executeMethod Lulu.EditorTools.GorgePropLod.Apply</summary>
    public static class GorgePropLod
    {
        public static readonly (string id, string cat)[] Assets =
        {
            ("plant_gorge_shrub_low", "plant"), ("plant_gorge_shrub_round", "plant"), ("plant_gorge_cliff_tree", "plant"),
            ("plant_gorge_reeds", "plant"), ("env_gorge_river_rock", "env"),
        };
        /// <summary>Screen-relative heights (share of the screen's height) under which LOD0 → LOD1, LOD1 → LOD2, LOD2 → none.
        /// A 2 m bush at the pool camera's 42° is ~0.09 of the screen at 30 m, ~0.03 at 100 m, ~0.006 at 450 m.</summary>
        public static readonly Vector3 Heights = new Vector3(0.10f, 0.03f, 0.004f);
        /// <summary>LOD2 casts a shadow (true) or not (false): the far props' shadows are a pixel or less.</summary>
        public const bool FarShadows = false;
        const string LodTag = "_lodmesh_";

        [MenuItem("Lulu/Art/Gorge prop LODs")]
        public static void Apply()
        {
            int made = 0;
            foreach (var (id, cat) in Assets)
            {
                string prefabPath = AssetTool.PrefabPath(id);
                var m1 = LoadMesh($"Assets/Art/Generated/{cat}/{id}_v2_lod1.fbx");
                var m2 = LoadMesh($"Assets/Art/Generated/{cat}/{id}_v2_lod2.fbx");
                if (m1 == null || m2 == null) { Debug.LogWarning($"[Gorge] LOD: no lower meshes for {id} (run make_prop_lods.py)"); continue; }
                var root = PrefabUtility.LoadPrefabContents(prefabPath);
                try
                {
                    // the old LOD children and group out
                    var old = new List<GameObject>();
                    foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) if (t.name.Contains(LodTag)) old.Add(t.gameObject);
                    foreach (var g in old) Object.DestroyImmediate(g);
                    var lg = root.GetComponent<LODGroup>();
                    if (lg != null) Object.DestroyImmediate(lg);
                    var r0 = new List<Renderer>(root.GetComponentsInChildren<MeshRenderer>(true));
                    if (r0.Count == 0) { Debug.LogWarning($"[Gorge] LOD: {id} has no renderer"); continue; }
                    var r1 = new List<Renderer>(); var r2 = new List<Renderer>();
                    foreach (var r in r0)
                    {
                        r1.Add(Copy(r, m1, "1", true));
                        r2.Add(Copy(r, m2, "2", FarShadows));
                    }
                    lg = root.AddComponent<LODGroup>();
                    lg.fadeMode = LODFadeMode.None;
                    lg.SetLODs(new[]
                    {
                        new LOD(Heights.x, r0.ToArray()),
                        new LOD(Heights.y, r1.ToArray()),
                        new LOD(Heights.z, r2.ToArray()),
                    });
                    lg.RecalculateBounds();
                    PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
                    made++;
                    Debug.Log($"[Gorge] LOD: {id}: LOD0 {Tris(r0)} / LOD1 {m1.triangles.Length / 3} / LOD2 {m2.triangles.Length / 3} triangles, at {Heights}");
                }
                finally { PrefabUtility.UnloadPrefabContents(root); }
            }
            AssetDatabase.SaveAssets();
            Debug.Log($"[Gorge] LOD: {made} prefabs given LODs");
        }

        static int Tris(List<Renderer> rs)
        {
            int n = 0;
            foreach (var r in rs) { var mf = r.GetComponent<MeshFilter>(); if (mf != null && mf.sharedMesh != null) n += mf.sharedMesh.triangles.Length / 3; }
            return n;
        }

        static Mesh LoadMesh(string path)
        {
            foreach (var o in AssetDatabase.LoadAllAssetsAtPath(path)) if (o is Mesh m) return m;
            return null;
        }

        /// <summary>A sibling of r with the lower mesh, the same pose and materials.</summary>
        static Renderer Copy(Renderer r, Mesh mesh, string lod, bool shadows)
        {
            var go = new GameObject(r.name + LodTag + lod);
            go.transform.SetParent(r.transform.parent, false);
            go.transform.localPosition = r.transform.localPosition;
            go.transform.localRotation = r.transform.localRotation;
            go.transform.localScale = r.transform.localScale;
            go.layer = r.gameObject.layer;
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterials = r.sharedMaterials;
            mr.shadowCastingMode = shadows ? ShadowCastingMode.On : ShadowCastingMode.Off;
            mr.receiveShadows = true;
            mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return mr;
        }
    }
}
