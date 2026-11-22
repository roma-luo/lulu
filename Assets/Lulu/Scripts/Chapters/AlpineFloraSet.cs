using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// The alpine meadow's plant prototypes (plants.fbx, FORMAT.md §5) with the material for each submesh. Built by
    /// SceneBuilder.BuildAlpine into Resources/Alpine/AlpineFloraSet.asset; drawn by AlpineFlora.
    /// </summary>
    public class AlpineFloraSet : ScriptableObject
    {
        [System.Serializable]
        public class Proto
        {
            public string name;            // flower_coral, grass_tuft_1, ...
            public Mesh mesh;
            public Material[] materials;   // one per submesh
            public Vector3 headCenter;     // the petals' centre (object space): AlpinePetal's layer steps
        }

        public Proto[] protos = new Proto[0];

        public Proto Find(string n)
        {
            foreach (var p in protos) if (p != null && p.name == n) return p;
            return null;
        }
    }
}
