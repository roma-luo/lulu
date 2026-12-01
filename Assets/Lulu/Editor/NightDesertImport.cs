using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// Import rules for the night desert's export (Assets/Art/NightDesert, Tools/blender/nightdesert/export_nightdesert.py).
    /// The FBX as the gorge's (GorgeImport: normals imported, no mesh compression, no lightmap UVs, no materials; read/write
    /// only for the collider). The two EXR are DATA (heights in metres, distances): linear, uncompressed RGBA half, no
    /// mipmaps, clamped, bilinear; a compressed or sRGB import would turn the cloud tops into garbage.
    /// </summary>
    public class NightDesertImport : AssetPostprocessor
    {
        public const string Art = "Assets/Art/NightDesert";
        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Art)) return;
            var mi = (ModelImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = false;
            mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.indexFormat = ModelImporterIndexFormat.Auto;
            mi.isReadable = n == "nightdesert_collider";
            mi.generateSecondaryUV = false;
            mi.keepQuads = false;
            mi.addCollider = false;
        }

        void OnPreprocessTexture()
        {
            if (!assetPath.StartsWith(Art)) return;
            var ti = (TextureImporter)assetImporter;
            ti.textureType = TextureImporterType.Default;
            ti.sRGBTexture = false;
            ti.mipmapEnabled = false;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.filterMode = FilterMode.Bilinear;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.alphaSource = TextureImporterAlphaSource.FromInput;
            ti.alphaIsTransparency = false;
            ti.textureCompression = TextureImporterCompression.Uncompressed;
            ti.maxTextureSize = 4096;
            // cloud_map's ground height is also read on the CPU (NightDesertDirector.GroundY: the camera kept over the sand)
            ti.isReadable = Path.GetFileName(assetPath).ToLowerInvariant() == "cloud_map.exr";
            var ps = ti.GetPlatformTextureSettings("Standalone");
            ps.overridden = true;
            ps.maxTextureSize = 4096;
            ps.format = TextureImporterFormat.RGBAHalf;
            ps.textureCompression = TextureImporterCompression.Uncompressed;
            ti.SetPlatformTextureSettings(ps);
        }
    }
}
