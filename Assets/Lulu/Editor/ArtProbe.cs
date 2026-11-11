using System.Linq;
using System.Text;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>Reports what arrived in Art/Incoming: size, facing, bones, avatar. Menu or batch.</summary>
    public static class ArtProbe
    {
        [MenuItem("Lulu/Art/Report Incoming Models")]
        public static void Run()
        {
            // textures embedded in an FBX have to be pulled out once to reach its materials
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Art/Incoming" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                if (!path.ToLowerInvariant().EndsWith(".fbx")) continue;
                string folder = path.Substring(0, path.Length - 4) + ".fbm";
                if (AssetDatabase.IsValidFolder(folder)) continue;
                var mi = AssetImporter.GetAtPath(path) as ModelImporter;
                if (mi == null) continue;
                GB.Dir(folder);
                bool ok = mi.ExtractTextures(folder);
                Debug.Log($"[ArtProbe] extract textures {path}: {ok}");
                AssetDatabase.Refresh();
                AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
            }
            ArtPipeline.RefreshSlots();
            var sb = new StringBuilder("[ArtProbe]\n");
            foreach (var guid in AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Art/Incoming" }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                var go = Object.Instantiate(prefab);
                var rs = go.GetComponentsInChildren<Renderer>();
                var b = rs.Length > 0 ? rs[0].bounds : new Bounds();
                foreach (var r in rs) b.Encapsulate(r.bounds);
                var skinned = go.GetComponentsInChildren<SkinnedMeshRenderer>();
                var anim = go.GetComponentInChildren<Animator>();
                int tris = 0;
                foreach (var s in skinned) if (s.sharedMesh != null) tris += s.sharedMesh.triangles.Length / 3;
                foreach (var f in go.GetComponentsInChildren<MeshFilter>()) if (f.sharedMesh != null) tris += f.sharedMesh.triangles.Length / 3;
                sb.AppendLine($"{path}: size {b.size} centre {b.center} min {b.min}; renderers {rs.Length}, skinned {skinned.Length}, tris {tris}");
                sb.AppendLine($"  animator {(anim != null)}, avatar {(anim != null && anim.avatar != null ? anim.avatar.name + " valid=" + anim.avatar.isValid + " human=" + anim.avatar.isHuman : "none")}");
                var imp = AssetImporter.GetAtPath(path) as ModelImporter;
                if (imp != null) sb.AppendLine($"  importer: animationType {imp.animationType}, globalScale {imp.globalScale}, fileScale {imp.fileScale}, clips {imp.clipAnimations.Length}/{imp.defaultClipAnimations.Length}");
                var bones = skinned.SelectMany(s => s.bones).Where(t => t != null).Distinct().Select(t => t.name).ToArray();
                sb.AppendLine($"  bones {bones.Length}: {string.Join(", ", bones.Take(60))}");
                var clips = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>().Where(c => !c.name.StartsWith("__preview")).ToArray();
                sb.AppendLine($"  clips: {string.Join(", ", clips.Select(c => c.name + " " + c.length.ToString("F2") + "s"))}");
                foreach (var bone in skinned.SelectMany(x => x.bones).Where(t => t != null).Distinct())
                    if (!bone.name.StartsWith("mixamorig")) sb.AppendLine($"    {bone.name} parent {(bone.parent != null ? bone.parent.name : "-")} at {bone.position.x:F2},{bone.position.y:F2},{bone.position.z:F2}");
                if (anim != null && anim.isHuman)
                    foreach (var hb in new[] { HumanBodyBones.Head, HumanBodyBones.LeftHand, HumanBodyBones.RightHand, HumanBodyBones.LeftFoot, HumanBodyBones.LeftUpperArm })
                    { var t = anim.GetBoneTransform(hb); if (t != null) sb.AppendLine($"    {hb} at {t.position.x:F2},{t.position.y:F2},{t.position.z:F2}"); }
                foreach (var r in rs.Take(4))
                    sb.AppendLine($"  material on {r.name}: {string.Join(", ", r.sharedMaterials.Select(m => m == null ? "null" : m.name + " [" + m.shader.name + "] tex=" + (m.HasProperty("_BaseMap") && m.GetTexture("_BaseMap") != null ? m.GetTexture("_BaseMap").name : (m.mainTexture != null ? m.mainTexture.name : "none"))))}");
                Object.DestroyImmediate(go);
            }
            Debug.Log(sb.ToString());
        }
    }
}
