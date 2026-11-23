using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Every art asset of the game by ID (CLAUDE.md §5): one kind of thing = one FBX + one prefab, and everything
    /// that places or scatters it asks for it here by ID. Replacing an asset means changing what its prefab points
    /// at (menu Lulu/Art/Replace Asset…); nothing that uses it has to change.
    /// Lives at Resources/AssetLibrary.asset, filled by Lulu/Art/Sync Generated Assets. An ID that is not in the
    /// library returns null, and the caller keeps its greybox shape.
    /// </summary>
    [CreateAssetMenu(menuName = "Lulu/Asset Library")]
    public class AssetLibrary : ScriptableObject
    {
        [System.Serializable]
        public class Entry
        {
            public string id;            // category_name, e.g. plant_lotus_leaf
            public GameObject prefab;    // Assets/Lulu/Prefabs/<category>/<id>.prefab
        }

        public List<Entry> entries = new List<Entry>();

        static AssetLibrary cached;
        static bool looked;

        public static AssetLibrary I
        {
            get
            {
                if (!looked) { cached = Resources.Load<AssetLibrary>("AssetLibrary"); looked = true; }
                return cached;
            }
        }

        public static GameObject Prefab(string id)
        {
            var lib = I;
            if (lib == null) return null;
            foreach (var e in lib.entries) if (e.id == id) return e.prefab;
            return null;
        }

        /// <summary>An instance of the asset under a parent, or null if there is no such asset yet.</summary>
        public static GameObject Spawn(string id, Transform parent, Vector3 position, Quaternion rotation)
        {
            var p = Prefab(id);
            if (p == null) return null;
            var go = Instantiate(p, position, rotation, parent);
            go.name = id;
            return go;
        }

        /// <summary>
        /// The asset's mesh and material, for things drawn in their hundreds with GPU instancing (leaves, flowers,
        /// robots). `toRoot` is the mesh's own placement inside the prefab, to multiply in after the instance matrix.
        /// </summary>
        public static bool Mesh(string id, out Mesh mesh, out Material material, out Matrix4x4 toRoot)
        {
            mesh = null; material = null; toRoot = Matrix4x4.identity;
            var p = Prefab(id);
            if (p == null) return false;
            var mf = p.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return false;
            var r = mf.GetComponent<Renderer>();
            mesh = mf.sharedMesh;
            material = r != null ? r.sharedMaterial : null;
            toRoot = p.transform.worldToLocalMatrix * mf.transform.localToWorldMatrix;
            return material != null;
        }
    }
}
