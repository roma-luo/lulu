using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The asset pipeline of CLAUDE.md §5. One kind of thing = one FBX under Assets/Art/Generated/&lt;category&gt;/ named
    /// &lt;category&gt;_&lt;name&gt;_vN.fbx, plus one prefab Assets/Lulu/Prefabs/&lt;category&gt;/&lt;category&gt;_&lt;name&gt;.prefab (no version).
    ///   · Lulu/Art/Sync Generated Assets: makes or updates the prefab of every generated FBX (highest version
    ///     wins), fills Resources/AssetLibrary.asset, rewrites the generated part of Docs/art/ASSETS.md.
    ///     Batch: -executeMethod Lulu.EditorTools.AssetTool.Sync
    ///   · Lulu/Art/Replace Asset…: point an asset's prefab at another FBX. Every instance in every scene, and
    ///     everything scattered by ID, changes with it. Writes Logs/replace_&lt;id&gt;.log with the scenes that use it.
    ///     Batch: -executeMethod Lulu.EditorTools.AssetTool.ReplaceFromArgs -assetId &lt;id&gt; -fbx &lt;path&gt;
    /// Models carry their colours as vertex colour; every one gets the same toon material.
    /// </summary>
    public class AssetTool : AssetPostprocessor
    {
        public const string Generated = "Assets/Art/Generated";
        public const string Prefabs = "Assets/Lulu/Prefabs";
        const string LibraryPath = "Assets/Lulu/Resources/AssetLibrary.asset";
        const string MatDir = "Assets/Lulu/Art/Materials";
        const string Table = "Docs/art/ASSETS.md";
        static readonly Regex NameRx = new Regex(@"^(?<id>[a-z]+_[a-z0-9_]+?)_v(?<v>\d+)$");

        public override uint GetVersion() => 2;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(Generated)) return;
            var mi = (ModelImporter)assetImporter;
            mi.globalScale = 1f; mi.useFileScale = true;
            mi.importCameras = false; mi.importLights = false;
            mi.materialImportMode = ModelImporterMaterialImportMode.None;       // colour is vertex colour; the prefab sets the one toon material
            mi.importNormals = ModelImporterNormals.Import;
            mi.animationType = Path.GetFileName(assetPath).StartsWith("char_") ? ModelImporterAnimationType.Generic : ModelImporterAnimationType.None;
            mi.isReadable = false;
        }

        // ------------------------------------------------------------------ sync

        [MenuItem("Lulu/Art/Sync Generated Assets")]
        public static void Sync()
        {
            var newest = Newest();
            var lib = Library();
            foreach (var kv in newest) MakePrefab(kv.Key, kv.Value.path);
            lib.entries = newest.Keys.OrderBy(k => k).Select(id => new AssetLibrary.Entry { id = id, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(id)) }).ToList();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            WriteTable(newest);
            Debug.Log($"[Lulu] assets synced: {newest.Count} ({string.Join(", ", newest.Keys.OrderBy(k => k))})");
        }

        /// <summary>
        /// (2026-11-25) As Sync, but only for the assets that have no Prefab yet: the existing Prefabs and the shared toon
        /// materials are not touched (Sync rewrites every Prefab, and that broke prop_fluffball.prefab). The library and the
        /// automatic table in Docs/art/ASSETS.md are rewritten as Sync does.
        /// Batch: -executeMethod Lulu.EditorTools.AssetTool.SyncNew
        /// </summary>
        [MenuItem("Lulu/Art/Sync New Generated Assets Only")]
        public static void SyncNew()
        {
            var newest = Newest();
            var made = new List<string>();
            foreach (var kv in newest)
            {
                if (File.Exists(PrefabPath(kv.Key))) continue;
                MakePrefab(kv.Key, kv.Value.path, false);
                made.Add(kv.Key);
            }
            var lib = Library();
            lib.entries = newest.Keys.OrderBy(k => k).Select(id => new AssetLibrary.Entry { id = id, prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(id)) }).ToList();
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();
            WriteTable(newest);
            Debug.Log($"[Lulu] new assets synced: {made.Count} new prefabs ({string.Join(", ", made)}); {newest.Count - made.Count} existing left as they were");
        }

        /// <summary>id → the highest-version FBX under Assets/Art/Generated.</summary>
        static Dictionary<string, (string path, int version)> Newest()
        {
            var found = new Dictionary<string, (string, int)>();
            if (!AssetDatabase.IsValidFolder(Generated)) return found;
            foreach (var guid in AssetDatabase.FindAssets("t:Model", new[] { Generated }))
            {
                string path = AssetDatabase.GUIDToAssetPath(guid);
                var m = NameRx.Match(Path.GetFileNameWithoutExtension(path));
                if (!m.Success) { Debug.LogWarning("[Lulu] asset name is not category_name_vN: " + path); continue; }
                string id = m.Groups["id"].Value; int v = int.Parse(m.Groups["v"].Value);
                if (!found.TryGetValue(id, out var have) || v > have.Item2) found[id] = (path, v);
            }
            return found;
        }

        static AssetLibrary Library()
        {
            var lib = AssetDatabase.LoadAssetAtPath<AssetLibrary>(LibraryPath);
            if (lib == null)
            {
                lib = ScriptableObject.CreateInstance<AssetLibrary>();
                AssetDatabase.CreateAsset(lib, LibraryPath);
            }
            return lib;
        }

        static string Category(string id) => id.Substring(0, id.IndexOf('_'));
        public static string PrefabPath(string id) => $"{Prefabs}/{Category(id)}/{id}.prefab";

        /// <summary>The one toon material for generated models: white, so the vertex colour is the colour. Plants are seen from both sides.</summary>
        static Material ModelMaterial(bool twoSided)
        {
            GB.Dir(MatDir);
            string path = $"{MatDir}/{(twoSided ? "toon_model_twosided" : "toon_model")}.mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var toon = Shader.Find("Lulu/Toon");
            if (m == null) { m = new Material(toon); AssetDatabase.CreateAsset(m, path); }
            m.shader = toon;
            m.SetColor("_BaseColor", Color.white);
            m.SetFloat("_Cull", twoSided ? 0f : 2f);
            m.SetFloat("_BrushStrength", 0.05f);
            // Plants (Docs/art/LOOK_STUDY.md): their shadows go deep and saturated, the edge between light and
            // shade is crisp, and a leaf with the sun behind it glows. Everything else deepens a little less.
            m.SetFloat("_ShadeDeepen", twoSided ? 0.8f : 0.45f);
            m.SetFloat("_BandSoftness", twoSided ? 0.03f : 0.06f);
            m.SetFloat("_Translucency", twoSided ? 1.0f : 0f);
            m.SetColor("_TransTint", new Color(1.0f, 0.97f, 0.55f));
            m.SetFloat("_Patch", twoSided ? 0.55f : 0f);     // 0.34 could hardly be seen (run look3a)          // painted blotches on leaves, moss and grass
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        /// <summary>The prefab: an empty root named after the asset, with the FBX under it as "Model". Replacing = swapping that child.</summary>
        static void MakePrefab(string id, string fbxPath) => MakePrefab(id, fbxPath, true);

        /// <summary>touchMaterial false: the toon material is only loaded as it is (SyncNew), not rewritten.</summary>
        static void MakePrefab(string id, string fbxPath, bool touchMaterial)
        {
            GB.Dir($"{Prefabs}/{Category(id)}");
            var fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
            if (fbx == null) { Debug.LogError("[Lulu] no model at " + fbxPath); return; }
            string path = PrefabPath(id);
            bool existed = File.Exists(path);
            GameObject root = existed ? PrefabUtility.LoadPrefabContents(path) : new GameObject(id);
            root.name = id;
            var old = root.transform.Find("Model");
            if (old != null) Object.DestroyImmediate(old.gameObject);
            var model = (GameObject)PrefabUtility.InstantiatePrefab(fbx, root.transform);
            model.name = "Model";
            model.transform.localPosition = Vector3.zero;
            bool two = Category(id) == "plant";
            var mat = touchMaterial ? ModelMaterial(two) : AssetDatabase.LoadAssetAtPath<Material>($"{MatDir}/{(two ? "toon_model_twosided" : "toon_model")}.mat");
            if (mat == null) mat = ModelMaterial(two);
            foreach (var r in model.GetComponentsInChildren<Renderer>())
            {
                var mats = r.sharedMaterials;
                for (int i = 0; i < mats.Length; i++) mats[i] = mat;
                r.sharedMaterials = mats;
            }
            PrefabUtility.SaveAsPrefabAsset(root, path);
            if (existed) PrefabUtility.UnloadPrefabContents(root); else Object.DestroyImmediate(root);
        }

        // ------------------------------------------------------------------ replace

        public static void ReplaceFromArgs()
        {
            var a = System.Environment.GetCommandLineArgs();
            string id = null, fbx = null;
            for (int i = 0; i < a.Length - 1; i++) { if (a[i] == "-assetId") id = a[i + 1]; if (a[i] == "-fbx") fbx = a[i + 1]; }
            if (id == null || fbx == null) { Debug.LogError("[Lulu] usage: -assetId <id> -fbx <Assets/...fbx>"); EditorApplication.Exit(1); return; }
            if (!Replace(id, fbx)) EditorApplication.Exit(1);
        }

        public static bool Replace(string id, string fbxPath)
        {
            fbxPath = fbxPath.Replace('\\', '/');
            if (AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath) == null) { Debug.LogError("[Lulu] no model at " + fbxPath); return false; }
            MakePrefab(id, fbxPath);
            var lib = Library();
            var entry = lib.entries.Find(e => e.id == id);
            var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath(id));
            if (entry == null) lib.entries.Add(new AssetLibrary.Entry { id = id, prefab = prefab }); else entry.prefab = prefab;
            EditorUtility.SetDirty(lib);
            AssetDatabase.SaveAssets();

            // which scenes hold instances of it (things scattered by ID use it through the library, in every scene)
            var sb = new StringBuilder();
            sb.AppendLine($"{System.DateTime.Now:yyyy-MM-dd HH:mm}  {id} -> {fbxPath}");
            sb.AppendLine($"prefab: {PrefabPath(id)}");
            sb.AppendLine("scenes with instances of the prefab:");
            int n = 0;
            foreach (var guid in AssetDatabase.FindAssets("t:Scene", new[] { "Assets/Lulu/Scenes" }))
            {
                string scene = AssetDatabase.GUIDToAssetPath(guid);
                if (AssetDatabase.GetDependencies(scene, true).Contains(PrefabPath(id))) { sb.AppendLine("  " + scene); n++; }
            }
            if (n == 0) sb.AppendLine("  (none: it is placed by ID at run time, through Resources/AssetLibrary)");
            Directory.CreateDirectory("Logs");
            File.WriteAllText($"Logs/replace_{id}.log", sb.ToString());
            var all = Newest();
            var m = NameRx.Match(Path.GetFileNameWithoutExtension(fbxPath));
            all[id] = (fbxPath, m.Success ? int.Parse(m.Groups["v"].Value) : 0);
            WriteTable(all);
            Debug.Log($"[Lulu] replaced {id} with {fbxPath}; {n} scene(s) hold instances; see Logs/replace_{id}.log");
            return true;
        }

        // ------------------------------------------------------------------ the table in Docs/art/ASSETS.md

        const string Begin = "<!-- generated: begin (Lulu/Art/Sync Generated Assets rewrites this block) -->";
        const string End = "<!-- generated: end -->";

        static void WriteTable(Dictionary<string, (string path, int version)> assets)
        {
            if (!File.Exists(Table)) return;
            string text = File.ReadAllText(Table);
            int a = text.IndexOf(Begin), b = text.IndexOf(End);
            if (a < 0 || b < 0) return;
            var scripts = Scripts();
            var sb = new StringBuilder();
            sb.AppendLine(Begin);
            sb.AppendLine();
            sb.AppendLine("| 资产 ID | 类别 | Prefab | FBX | 版本 | 生成脚本 | 三角形 |");
            sb.AppendLine("| --- | --- | --- | --- | --- | --- | --- |");
            foreach (var id in assets.Keys.OrderBy(k => k))
            {
                var (path, v) = assets[id];
                var go = AssetDatabase.LoadAssetAtPath<GameObject>(path);
                int tris = 0;
                if (go != null)
                    foreach (var f in go.GetComponentsInChildren<MeshFilter>())
                        if (f.sharedMesh != null)
                            for (int s = 0; s < f.sharedMesh.subMeshCount; s++) tris += (int)f.sharedMesh.GetIndexCount(s) / 3;
                scripts.TryGetValue(id, out string script);
                sb.AppendLine($"| {id} | {Category(id)} | `{PrefabPath(id)}` | `{path}` | v{v} | {(script != null ? "`Tools/blender/" + script + "`" : "—")} | {tris} |");
            }
            sb.AppendLine();
            File.WriteAllText(Table, text.Substring(0, a) + sb + text.Substring(b));
        }

        /// <summary>id → generator script, read from Tools/blender/assets.json (a small file; no JSON library needed).</summary>
        static Dictionary<string, string> Scripts()
        {
            var map = new Dictionary<string, string>();
            const string p = "Tools/blender/assets.json";
            if (!File.Exists(p)) return map;
            foreach (Match m in Regex.Matches(File.ReadAllText(p), "\"id\"\\s*:\\s*\"([^\"]+)\"\\s*,\\s*\"script\"\\s*:\\s*\"([^\"]+)\""))
                map[m.Groups[1].Value] = m.Groups[2].Value;
            return map;
        }
    }

    /// <summary>The window behind Lulu/Art/Replace Asset…: pick an asset ID and an FBX.</summary>
    public class ReplaceAssetWindow : EditorWindow
    {
        int index;
        GameObject model;

        [MenuItem("Lulu/Art/Replace Asset…")]
        static void Open() => GetWindow<ReplaceAssetWindow>(true, "Replace Asset").minSize = new Vector2(420, 130);

        void OnGUI()
        {
            var lib = AssetLibrary.I != null ? AssetLibrary.I : AssetDatabase.LoadAssetAtPath<AssetLibrary>("Assets/Lulu/Resources/AssetLibrary.asset");
            if (lib == null || lib.entries.Count == 0) { EditorGUILayout.HelpBox("No assets yet. Run Lulu/Art/Sync Generated Assets first.", MessageType.Info); return; }
            var ids = lib.entries.Select(e => e.id).ToArray();
            index = EditorGUILayout.Popup("Asset", Mathf.Clamp(index, 0, ids.Length - 1), ids);
            model = (GameObject)EditorGUILayout.ObjectField("New model (FBX)", model, typeof(GameObject), false);
            EditorGUILayout.HelpBox("Same rules for every model: 1 unit = 1 m, pivot at the bottom centre, front towards +Z.", MessageType.None);
            using (new EditorGUI.DisabledScope(model == null))
                if (GUILayout.Button("Replace")) { AssetTool.Replace(ids[index], AssetDatabase.GetAssetPath(model)); Close(); }
        }
    }
}
