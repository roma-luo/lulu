using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;

namespace Lulu.EditorTools
{
    /// <summary>
    /// The alpine meadow lab (91_AlpineLab; Docs/ALPINE_UNITY.md). Brings in the Blender export
    /// (../blender_desert/unity_export: FORMAT.md), makes the materials and the scene. Safe to run again: the files are
    /// copied again when they changed (the bakes of step two overwrite the placeholder textures under the same names).
    /// Batch: -executeMethod Lulu.EditorTools.SceneBuilder.BuildAlpine [-alpineSrc "abs dir"]
    /// </summary>
    public static partial class SceneBuilder
    {
        public const string AlpineArt = "Assets/Art/Alpine";
        public const string AlpineRes = "Assets/Lulu/Resources/Alpine";
        public const string AlpineMat = "Assets/Lulu/Resources/Materials/Alpine";
        public const int AlpineFloorLayer = 8;

        static bool AlpineDisplaced => System.Array.IndexOf(System.Environment.GetCommandLineArgs(), "-alpineDisplaced") >= 0;

        static string AlpineSource()
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == "-alpineSrc") return a[i + 1];
            return Path.GetFullPath(Path.Combine(Application.dataPath, "..", "..", "blender_desert", "unity_export"));
        }

        [MenuItem("Lulu/Build/91 Alpine Lab")]
        public static void BuildAlpine()
        {
            if (!AlpineImport(true, out var p)) return;
            var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
            Vector3 luluPos = p.V3("shots.cams.start.lulu.position", new Vector3(2.35f, -0.58f, 11.77f));
            float yaw = p.F("shots.cams.start.lulu.yaw", -3.3f);
            var core = BuildCore(luluPos + Vector3.up * 0.05f, yaw);
            // the old white tower of the game stands 1.7 km off on the old map: the alpine export has its own
            if (core.tower != null) core.tower.gameObject.SetActive(false);
            var cam = core.cam.GetComponent<Camera>();
            cam.farClipPlane = 40000f; cam.nearClipPlane = 0.1f;
            var w = BuildAlpineWorld(p, false);
            // chapter 1's fluff ball, hidden, for -alpine-only fluff (its look in the meadow's light)
            var fs = (GameObject)PrefabUtility.InstantiatePrefab(FluffPrefab());
            fs.SetActive(false);
            w.director.fluffSample = fs;
            GB.Save(scene, AlpineDirector.SceneName);
            AssetDatabase.SaveAssets();
            Debug.Log("[Lulu] alpine scene built");
        }

        /// <summary>Brings the export in (copies what changed, imports) and reads its JSON. requireSource: fail when the
        /// export folder is missing (the lab); otherwise go on with what was imported before (chapter 1).</summary>
        static bool AlpineImport(bool requireSource, out AlpineParams p)
        {
            p = new AlpineParams();
            string src = AlpineSource();
            GB.Dirs();
            GB.Dir(AlpineArt); GB.Dir(AlpineArt + "/tex"); GB.Dir(AlpineRes); GB.Dir(AlpineMat);
            if (Directory.Exists(src))
            {
                texSrc = Path.Combine(src, "tex");
                int copied = AlpineCopy(src);
                Debug.Log($"[Alpine] {copied} files copied from {src}");
                AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
            }
            else if (requireSource) { Debug.LogError("[Alpine] export folder not found: " + src); if (Application.isBatchMode) EditorApplication.Exit(1); return false; }
            else Debug.LogWarning("[Alpine] export folder not found (using what was imported before): " + src);
            var json = AssetDatabase.LoadAssetAtPath<TextAsset>(AlpineRes + "/alpine_scene.json");
            if (json != null) p.LoadJson(json.text, false); else Debug.LogWarning("[Alpine] no alpine_scene.json");
            return true;
        }

        /// <summary>What the alpine world is made of in a scene (BuildAlpineWorld).</summary>
        public struct AlpineWorld
        {
            public AlpineDirector director;
            public AlpineFlora flora;
            public Transform statics, collider;
            public Material sky;
        }

        /// <summary>The alpine meadow into the open scene: the static export, the floor collider (layer 8), the sky, and
        /// the director with its flora. No core rig (the lab adds BuildCore; chapter 1's core is 00_Boot's).
        /// chapter: the director is chapter 1's environment (AlpineDirector.chapterMode) with the flower road.</summary>
        public static AlpineWorld BuildAlpineWorld(AlpineParams p, bool chapter)
        {
            var w = new AlpineWorld();
            var set = AlpinePlants(p);
            w.sky = AlpineSkyMaterial();
            w.statics = AlpineStatic(p);
            w.collider = AlpineCollider();
            RenderSettings.skybox = w.sky;
            RenderSettings.fog = false;
            var dirGo = new GameObject("AlpineDirector");
            var flora = dirGo.AddComponent<AlpineFlora>();
            flora.set = set;
            flora.masks = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineRes + "/floor_masks.png");
            flora.heightMap = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineRes + "/floor_height.png");
            flora.floorLayer = AlpineFloorLayer;
            var dir = dirGo.AddComponent<AlpineDirector>();
            dir.flora = flora; dir.skyMaterial = w.sky; dir.staticRoot = w.statics;
            dir.chapterMode = chapter;
            if (chapter)
            {
                var b = dirGo.AddComponent<AlpineBloom>();
                b.stampMaterial = AlpineMaterial("bloom_stamp", "Hidden/Lulu/AlpineBloomStamp");
                b.chapterMode = true;
                dir.bloom = b;
            }
            w.director = dir; w.flora = flora;
            return w;
        }

        // ------------------------------------------------------------------ files

        static int AlpineCopy(string src)
        {
            int n = 0;
            foreach (var f in new[] { "alpine_static.fbx", "floor_collider.fbx", "plants.fbx", "sky_plate.png" })
                n += CopyIfChanged(Path.Combine(src, f), AlpineArt + "/" + f);
            if (AlpineDisplaced && File.Exists(Path.Combine(src, "alpine_near_displaced.fbx")))
                n += CopyIfChanged(Path.Combine(src, "alpine_near_displaced.fbx"), AlpineArt + "/alpine_near_displaced.fbx");
            foreach (var f in new[] { "alpine_scene.json", "floor_masks.png", "floor_height.png" })
                n += CopyIfChanged(Path.Combine(src, f), AlpineRes + "/" + f);
            string tex = Path.Combine(src, "tex");
            if (Directory.Exists(tex))
                foreach (var f in Directory.GetFiles(tex))
                {
                    string ext = Path.GetExtension(f).ToLowerInvariant();
                    if (ext != ".png" && ext != ".jpg") continue;
                    n += CopyIfChanged(f, AlpineArt + "/tex/" + Path.GetFileName(f));
                }
            return n;
        }

        static int CopyIfChanged(string from, string to)
        {
            if (!File.Exists(from)) { Debug.LogWarning("[Alpine] missing in the export: " + from); return 0; }
            var a = new FileInfo(from);
            var b = new FileInfo(to);
            if (b.Exists && b.Length == a.Length && b.LastWriteTimeUtc == a.LastWriteTimeUtc) return 0;
            File.Copy(from, to, true);
            File.SetLastWriteTimeUtc(to, a.LastWriteTimeUtc);
            return 1;
        }

        // ------------------------------------------------------------------ materials

        static Material AlpineMaterial(string name, string shader)
        {
            string path = AlpineMat + "/" + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            var sh = Shader.Find(shader);
            if (sh == null) { Debug.LogError("[Alpine] shader not found: " + shader); sh = Shader.Find("Universal Render Pipeline/Unlit"); }
            if (m == null) { m = new Material(sh) { name = name }; AssetDatabase.CreateAsset(m, path); }
            else if (m.shader != sh) m.shader = sh;
            m.enableInstancing = true;
            EditorUtility.SetDirty(m);
            return m;
        }

        static Material AlpineSkyMaterial()
        {
            var m = AlpineMaterial("AlpineSky", "Lulu/AlpineSky");
            m.SetTexture("_Plate", AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineArt + "/sky_plate.png"));
            return m;
        }

        static string texSrc;     // the export's tex folder: which of .png / .jpg is current there

        /// <summary>A piece's texture: .png before .jpg, but only one the export still has (a copy left over from an
        /// earlier export under the other extension is not used).</summary>
        static Texture2D Tex(string piece, string suffix)
        {
            foreach (var ext in new[] { ".png", ".jpg" })
            {
                string f = piece + "_" + suffix + ext;
                if (texSrc != null && Directory.Exists(texSrc) && !File.Exists(Path.Combine(texSrc, f))) continue;
                var t = AssetDatabase.LoadAssetAtPath<Texture2D>(AlpineArt + "/tex/" + f);
                if (t != null) return t;
            }
            return null;
        }

        static Transform AlpineStatic(AlpineParams p)
        {
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(AlpineArt + "/alpine_static.fbx");
            var root = GB.Group("AlpineStatic");
            if (model == null) { Debug.LogError("[Alpine] alpine_static.fbx not imported"); return root; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            go.transform.localScale = Vector3.one;
            // which pieces are baked rock (FORMAT §2): JSON pieces[i].rock
            var rock = new HashSet<string>();
            int np = (int)p.F("pieces.count", 0f);
            for (int i = 0; i < np; i++) if (p.F("pieces." + i + ".rock", 0f) > 0.5f) rock.Add(p.S("pieces." + i + ".name", ""));
            int nr = (int)p.F("wall.rock_pieces.count", 0f);
            int made = 0;
            foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true))
            {
                string name = r.gameObject.name;
                var mf = r.GetComponent<MeshFilter>();
                if (mf != null && mf.sharedMesh != null && r.transform.localToWorldMatrix != Matrix4x4.identity && made == 0)
                    Debug.Log($"[Alpine] note: piece {name} has a transform {r.transform.position} {r.transform.eulerAngles} {r.transform.lossyScale}");
                var m = AlpineMaterial("static_" + name, "Lulu/AlpineStatic");
                // back faces culled, except the thin hanging pieces seen from both sides (the cliff's curtain)
                m.SetFloat("_Cull", name.Contains("curtain") || name.StartsWith("cliff_tip") ? (float)CullMode.Off : (float)CullMode.Back);
                m.SetFloat("_SrcBlend", (float)BlendMode.One); m.SetFloat("_DstBlend", (float)BlendMode.Zero); m.SetFloat("_ZWrite", 1f);
                m.renderQueue = -1;
                var day = Tex(name, "day");
                var dawnT = Tex(name, "dawn");
                var paint = Tex(name, "dawnpaint");
                var cov = Tex(name, "dawncov");
                m.SetTexture("_DayTex", day);
                m.SetTexture("_DawnTex", dawnT);
                m.SetTexture("_DawnPaint", paint);
                m.SetTexture("_DawnCov", cov);
                m.SetFloat("_HasDawnTex", dawnT != null ? 1f : 0f);
                m.SetFloat("_HasDawnPaint", paint != null && cov != null ? 1f : 0f);
                m.SetFloat("_Haze", 0f);
                m.SetFloat("_FarAmt", 0f);
                m.SetFloat("_GrassLayer", 0f);
                m.SetFloat("_SeaLayer", name.StartsWith("sea_") ? 1f : 0f);
                // baked rock: listed so in the JSON, or (pieces renamed / split later, e.g. wall_L_near) a piece of a
                // listed one, or simply one that has a baked dawn texture
                bool isRock = rock.Contains(name) || dawnT != null;
                foreach (var rn in rock) if (name.StartsWith(rn + "_")) isRock = true;
                bool cast;
                if (name == "tower")
                {
                    m.SetFloat("_Kind", 2f);
                    m.SetColor("_TowerLit", SrgbOf(p, "tower.colour_lit", new Color(0.99f, 0.99f, 1f)));
                    m.SetColor("_TowerShade", SrgbOf(p, "tower.colour_shade", new Color(0.8f, 0.84f, 0.95f)));
                    m.SetFloat("_AirK", p.F("tower.air_k", 0.35f));
                    cast = false;
                }
                else if (name == "floor")
                {
                    m.SetFloat("_Kind", 1f);
                    m.SetFloat("_AirK", 1f);
                    m.SetFloat("_Haze", 1f);
                    m.SetFloat("_GrassLayer", 1f);
                    cast = true;
                }
                else if (isRock)
                {
                    m.SetFloat("_Kind", 1f);
                    m.SetFloat("_AirK", p.F("wall.params.air", 1f));
                    m.SetFloat("_GrassLayer", 2f);      // the green, gentle slopes at the walls' feet
                    cast = true;
                }
                else
                {
                    m.SetFloat("_Kind", 0f);
                    m.SetFloat("_AirK", 0f);
                    cast = name.StartsWith("side_") || name.StartsWith("spur_");
                }
                if (day == null && name != "tower") Debug.LogWarning("[Alpine] no day texture for " + name);
                EditorUtility.SetDirty(m);
                r.sharedMaterial = m;
                r.shadowCastingMode = cast ? ShadowCastingMode.On : ShadowCastingMode.Off;
                r.receiveShadows = false;
                r.lightProbeUsage = LightProbeUsage.Off;
                r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                made++;
            }
            Debug.Log($"[Alpine] {made} static pieces, {rock.Count} baked rock (wall.rock_pieces {nr})");

            // the near walls with their rock form displaced (alpine_near_displaced.fbx): shown in place of the plain
            // pieces of the same name, with the same material. Off unless -alpineDisplaced is given (not hooked up yet).
            var disp = AlpineDisplaced ? AssetDatabase.LoadAssetAtPath<GameObject>(AlpineArt + "/alpine_near_displaced.fbx") : null;
            bool useDisp = disp != null;
            if (useDisp)
            {
                var plain = new Dictionary<string, MeshRenderer>();
                foreach (var r in go.GetComponentsInChildren<MeshRenderer>(true)) plain[r.gameObject.name] = r;
                var dgo = (GameObject)PrefabUtility.InstantiatePrefab(disp, root);
                dgo.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
                int nd = 0;
                foreach (var r in dgo.GetComponentsInChildren<MeshRenderer>(true))
                {
                    string dn = r.gameObject.name;
                    MeshRenderer match = null;
                    foreach (var kv in plain)
                        if (dn == kv.Key || dn.StartsWith(kv.Key + "_") || dn.StartsWith(kv.Key + ".")) { if (match == null || kv.Key.Length > match.gameObject.name.Length) match = kv.Value; }
                    if (match == null) { Debug.LogWarning("[Alpine] displaced piece with no plain piece: " + dn); r.enabled = false; continue; }
                    r.sharedMaterial = match.sharedMaterial;
                    r.shadowCastingMode = match.shadowCastingMode;
                    r.receiveShadows = false;
                    r.lightProbeUsage = LightProbeUsage.Off;
                    r.reflectionProbeUsage = ReflectionProbeUsage.Off;
                    match.enabled = false;
                    nd++;
                    Debug.Log($"[Alpine] displaced {dn} replaces {match.gameObject.name}");
                }
                Debug.Log($"[Alpine] {nd} displaced near pieces");
            }
            return root;
        }

        static Color SrgbOf(AlpineParams p, string key, Color def)
        {
            if (p.Has(key + ".srgb")) return p.Col(key + ".srgb", def);
            return def;
        }

        static Transform AlpineCollider()
        {
            var root = GB.Group("AlpineFloorCollider");
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(AlpineArt + "/floor_collider.fbx");
            if (model == null) { Debug.LogError("[Alpine] floor_collider.fbx not imported"); return root; }
            var go = (GameObject)PrefabUtility.InstantiatePrefab(model, root);
            go.transform.SetPositionAndRotation(Vector3.zero, Quaternion.identity);
            foreach (var mf in go.GetComponentsInChildren<MeshFilter>(true))
            {
                var mc = mf.gameObject.AddComponent<MeshCollider>();
                mc.sharedMesh = mf.sharedMesh;
                mf.gameObject.layer = AlpineFloorLayer;
                var r = mf.GetComponent<MeshRenderer>();
                if (r != null) r.enabled = false;
            }
            go.layer = AlpineFloorLayer;
            return root;
        }

        static AlpineFloraSet AlpinePlants(AlpineParams p)
        {
            var mats = new Dictionary<string, Material>
            {
                { "bl_petal", AlpineMaterial("petal_pink", "Lulu/AlpinePetal") },
                { "bl_petal_white", AlpineMaterial("petal_white", "Lulu/AlpinePetal") },
                { "bl_petal_yellow", AlpineMaterial("petal_yellow", "Lulu/AlpinePetal") },
                { "bl_calyx", AlpineMaterial("calyx", "Lulu/AlpineBlade") },
                { "bl_stem", AlpineMaterial("stem", "Lulu/AlpineBlade") },
                { "bl_blade", AlpineMaterial("blade", "Lulu/AlpineBlade") },
            };
            mats["bl_calyx"].SetFloat("_Kind", 2f); mats["bl_stem"].SetFloat("_Kind", 1f); mats["bl_blade"].SetFloat("_Kind", 0f);
            // the boulders and stones: unlit warm grey cooling toward the shade tint where they turn down (BL_BOULDER)
            var rockMat = AlpineMaterial("boulder", "Lulu/AlpineRock");
            rockMat.SetColor("_Col", p.Col("scatter.BL_BOULDER.col", new Color(0.74f, 0.62f, 0.52f)));
            rockMat.SetColor("_Col2", p.Col("scatter.BL_BOULDER.col2", new Color(0.70f, 0.66f, 0.64f)));
            rockMat.SetColor("_ShadeTint", p.Col("scatter.BL_BOULDER.shade_tint", new Color(0.55f, 0.60f, 0.95f)));

            string setPath = AlpineRes + "/AlpineFloraSet.asset";
            var set = AssetDatabase.LoadAssetAtPath<AlpineFloraSet>(setPath);
            if (set == null) { set = ScriptableObject.CreateInstance<AlpineFloraSet>(); AssetDatabase.CreateAsset(set, setPath); }
            var model = AssetDatabase.LoadAssetAtPath<GameObject>(AlpineArt + "/plants.fbx");
            var list = new List<AlpineFloraSet.Proto>();
            if (model == null) Debug.LogError("[Alpine] plants.fbx not imported");
            else
            {
                // the materials of each prototype in submesh order: the FBX's own names, else the JSON plants list
                var jsonMats = new Dictionary<string, List<string>>();
                int npl = (int)p.F("plants.count", 0f);
                for (int i = 0; i < npl; i++)
                {
                    string nm = p.S("plants." + i + ".name", "");
                    var l = new List<string>();
                    int nmats = (int)p.F("plants." + i + ".materials.count", 0f);
                    for (int k = 0; k < nmats; k++) l.Add(p.S("plants." + i + ".materials." + k, ""));
                    if (nm.Length > 0) jsonMats[nm] = l;
                }
                foreach (var mf in model.GetComponentsInChildren<MeshFilter>(true))
                {
                    var mr = mf.GetComponent<MeshRenderer>();
                    var mesh = mf.sharedMesh;
                    if (mesh == null) continue;
                    string name = mf.gameObject.name;
                    var arr = new Material[mesh.subMeshCount];
                    var names = new string[mesh.subMeshCount];
                    for (int s = 0; s < mesh.subMeshCount; s++)
                    {
                        string mn = mr != null && mr.sharedMaterials.Length > s && mr.sharedMaterials[s] != null ? mr.sharedMaterials[s].name : "";
                        if (!mats.ContainsKey(mn) && jsonMats.TryGetValue(name, out var jl) && s < jl.Count) mn = jl[s];
                        names[s] = mn;
                        arr[s] = mats.TryGetValue(mn, out var m) ? m : rockMat;
                    }
                    // the head's centre: the middle of the petal submesh's bounds (the layer steps of AlpinePetal)
                    Vector3 head = mesh.bounds.center;
                    for (int s = 0; s < mesh.subMeshCount; s++)
                        if (arr[s] != null && arr[s].shader != null && arr[s].shader.name == "Lulu/AlpinePetal") { head = mesh.GetSubMesh(s).bounds.center; break; }
                    list.Add(new AlpineFloraSet.Proto { name = name, mesh = mesh, materials = arr, headCenter = head });
                    Debug.Log($"[Alpine] plant {name}: {mesh.subMeshCount} submeshes [{string.Join(", ", names)}], {mesh.vertexCount} verts, colours {(mesh.HasVertexAttribute(VertexAttribute.Color) ? "yes" : "NO")}, bounds {mesh.bounds}");
                }
            }
            set.protos = list.ToArray();
            EditorUtility.SetDirty(set);
            AssetDatabase.SaveAssets();
            return set;
        }
    }

    /// <summary>Import rules for the alpine export (Assets/Art/Alpine, Assets/Lulu/Resources/Alpine): FORMAT.md §0, §6.</summary>
    public class AlpineImport : AssetPostprocessor
    {
        public override uint GetVersion() => 1;

        void OnPreprocessModel()
        {
            if (!assetPath.StartsWith(SceneBuilder.AlpineArt)) return;
            var mi = (ModelImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            mi.globalScale = 1f; mi.useFileScale = true; mi.bakeAxisConversion = false;
            mi.importCameras = false; mi.importLights = false; mi.importVisibility = false;
            mi.importAnimation = false; mi.animationType = ModelImporterAnimationType.None;
            mi.importBlendShapes = false;
            // the plants keep their material names (which submesh is the petal): the materials themselves are not used
            mi.materialImportMode = n == "plants" ? ModelImporterMaterialImportMode.ImportViaMaterialDescription : ModelImporterMaterialImportMode.None;
            mi.importNormals = ModelImporterNormals.Import;
            mi.importTangents = ModelImporterTangents.None;
            mi.meshCompression = ModelImporterMeshCompression.Off;
            mi.indexFormat = ModelImporterIndexFormat.UInt32;
            mi.isReadable = n == "floor_collider";
            mi.addCollider = false;
            mi.optimizeMeshPolygons = true; mi.optimizeMeshVertices = true;
        }

        void OnPreprocessTexture()
        {
            bool art = assetPath.StartsWith(SceneBuilder.AlpineArt), res = assetPath.StartsWith(SceneBuilder.AlpineRes);
            if (!art && !res) return;
            var ti = (TextureImporter)assetImporter;
            string n = Path.GetFileNameWithoutExtension(assetPath).ToLowerInvariant();
            ti.textureType = TextureImporterType.Default;
            ti.npotScale = TextureImporterNPOTScale.None;
            ti.maxTextureSize = 8192;
            if (res)
            {
                // the masks and the height: data, 16 bit, read on the CPU (AlpineFlora)
                ti.sRGBTexture = false;
                ti.isReadable = true;
                ti.mipmapEnabled = false;
                ti.filterMode = FilterMode.Point;
                ti.wrapMode = TextureWrapMode.Clamp;
                ti.alphaSource = TextureImporterAlphaSource.FromInput;
                ti.alphaIsTransparency = false;
                ti.textureCompression = TextureImporterCompression.Uncompressed;
                var ps = ti.GetPlatformTextureSettings("Standalone");
                ps.overridden = true;
                ps.maxTextureSize = 8192;
                ps.format = n.Contains("height") ? TextureImporterFormat.R16 : TextureImporterFormat.RGBA64;
                ti.SetPlatformTextureSettings(ps);
                return;
            }
            bool data = n.EndsWith("_dawncov");
            ti.sRGBTexture = !data;
            ti.mipmapEnabled = true;
            ti.filterMode = FilterMode.Trilinear;
            ti.anisoLevel = 4;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaSource = n == "sky_plate" ? TextureImporterAlphaSource.FromInput : TextureImporterAlphaSource.None;
            ti.alphaIsTransparency = false;
            ti.textureCompression = TextureImporterCompression.CompressedHQ;    // BC7: the painted look survives
            ti.crunchedCompression = false;
        }
    }
}
