using UnityEditor;

namespace Lulu.EditorTools
{
    /// <summary>(2026-11-25, GORGE_UNITY §8b) The gorge's six generated props (Assets/Art/Generated/*/*_gorge_*): normals
    /// worked out by Unity from the angle, not the FBX's. Their FBX carries the decimated Tripo surface's own normals (1.4M
    /// faces cut to 8-12k: neighbouring triangles 16-37 degrees apart on average and 4-53 % of the corners on a hard seam,
    /// Logs/gorge_prop_diag.txt), which lit them as crumpled facets. Runs after AssetTool's own preprocessing (which sets
    /// Import for every generated asset) and only for these six; the other chapters' assets are untouched.
    /// The angle per asset: the river rock fully smooth; the rest so that the two faces of a thin leaf, pad or blade are
    /// never averaged together.
    /// (v2, 2026-11-25: the round-2 models are no longer closed balls of foliage but separate thick leaves (both shrubs)
    /// and thin flat leaf pads (tree), generated at ~24k faces with no decimation; 180 would round every leaf edge into
    /// the next face, so the two shrubs and the tree go to 100. The reeds stay at 80. The dead bush is still v1.)</summary>
    public class GorgePropImport : AssetPostprocessor
    {
        public override uint GetVersion() => 2;
        public override int GetPostprocessOrder() => 50;

        static float Angle(string file)
        {
            if (file.Contains("river_rock")) return 180f;
            if (file.Contains("shrub_low") || file.Contains("shrub_round") || file.Contains("cliff_tree")) return 100f;
            return 80f;     // reeds, dead_bush
        }

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(AssetTool.Generated)) return;
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (!file.Contains("_gorge_")) return;
            var mi = (ModelImporter)assetImporter;
            mi.importNormals = ModelImporterNormals.Calculate;
            mi.normalSmoothingSource = ModelImporterNormalSmoothingSource.FromAngle;
            mi.normalSmoothingAngle = Angle(file);
            mi.normalCalculationMode = ModelImporterNormalCalculationMode.AreaAndAngleWeighted;
        }
    }
}
