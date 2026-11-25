using UnityEditor;

namespace Lulu.EditorTools
{
    /// <summary>(2026-11-25, GORGE_UNITY §8b) The gorge's six generated props (Assets/Art/Generated/*/*_gorge_*): normals
    /// worked out by Unity from the angle, not the FBX's. Their FBX carries the decimated Tripo surface's own normals (1.4M
    /// faces cut to 8-12k: neighbouring triangles 16-37 degrees apart on average and 4-53 % of the corners on a hard seam,
    /// Logs/gorge_prop_diag.txt), which lit them as crumpled facets. Runs after AssetTool's own preprocessing (which sets
    /// Import for every generated asset) and only for these six; the other chapters' assets are untouched.
    /// The angle per asset: the bushes and the river rock fully smooth, the tree its trunk kept, the thin reeds and twigs a
    /// little (their two faces must not be averaged together).</summary>
    public class GorgePropImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;
        public override int GetPostprocessOrder() => 50;

        static float Angle(string file)
        {
            if (file.Contains("shrub_low") || file.Contains("shrub_round") || file.Contains("river_rock")) return 180f;
            if (file.Contains("cliff_tree")) return 120f;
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
