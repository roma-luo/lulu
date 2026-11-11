using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>Greybox building blocks for the scene builder. Materials and meshes are saved as assets.</summary>
    public static class GB
    {
        const string MatDir = "Assets/Lulu/Greybox/Materials";
        const string MeshDir = "Assets/Lulu/Greybox/Meshes";
        static readonly Dictionary<string, Material> mats = new Dictionary<string, Material>();

        public static readonly Color Dust = new Color(0.64f, 0.56f, 0.47f);      // grey-ochre dust (STYLE §4, chapter 1)

        /// <summary>Gives a ground its glint: grains that sparkle towards the light (sand, shallow water; STYLE §2).</summary>
        public static void Glint(GameObject go, float strength, float grain = 40f, float brush = 0.08f)
        {
            var m = go.GetComponent<Renderer>().sharedMaterial;
            if (m == null || !m.HasProperty("_Glint")) return;
            m.SetFloat("_Glint", strength); m.SetFloat("_GlintScale", grain); m.SetFloat("_BrushStrength", brush);
            EditorUtility.SetDirty(m);
        }
        public static readonly Color White = new Color(0.92f, 0.92f, 0.9f);
        public static readonly Color Shelf = new Color(0.86f, 0.85f, 0.82f);
        public static readonly Color Wood = new Color(0.45f, 0.32f, 0.22f);
        public static readonly Color Vine = new Color(0.35f, 0.55f, 0.3f);
        public static readonly Color Dark = new Color(0.12f, 0.12f, 0.12f);
        public static readonly Color Water = new Color(0.25f, 0.45f, 0.55f);
        public static readonly Color Robot = new Color(0.95f, 0.95f, 0.95f);

        public static void Dirs()
        {
            Dir(MatDir); Dir(MeshDir);
        }

        public static void Dir(string p)
        {
            if (AssetDatabase.IsValidFolder(p)) return;
            string parent = Path.GetDirectoryName(p).Replace('\\', '/');
            Dir(parent);
            AssetDatabase.CreateFolder(parent, Path.GetFileName(p));
        }

        public static Material M(Color c, float smooth = 0.15f, Color? emission = null, bool transparent = false)
        {
            string key = ColorUtility.ToHtmlStringRGBA(c) + "_" + Mathf.RoundToInt(smooth * 100) + (emission.HasValue ? "_e" + ColorUtility.ToHtmlStringRGB(emission.Value) : "") + (transparent ? "_t" : "");
            if (mats.TryGetValue(key, out var m) && m != null) return m;
            string path = MatDir + "/gb_" + key + ".mat";
            m = AssetDatabase.LoadAssetAtPath<Material>(path);
            // opaque surfaces are the toon shader (STYLE §2); see-through ones (water, cloud) stay on URP Lit for now
            var toon = Shader.Find("Lulu/Toon");
            if (m != null && !transparent && toon != null && m.shader != toon)
            {
                m.shader = toon;
                m.SetColor("_BaseColor", c);
                if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); }
                EditorUtility.SetDirty(m);
            }
            if (m == null)
            {
                m = new Material(!transparent && toon != null ? toon : Shader.Find("Universal Render Pipeline/Lit"));
                m.SetColor("_BaseColor", c);
                m.SetFloat("_Smoothness", smooth);
                if (emission.HasValue) { m.EnableKeyword("_EMISSION"); m.SetColor("_EmissionColor", emission.Value); m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None; }
                if (transparent)
                {
                    m.SetFloat("_Surface", 1); m.SetFloat("_Blend", 0);
                    m.SetOverrideTag("RenderType", "Transparent");
                    m.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                    m.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                    m.SetInt("_ZWrite", 0);
                    m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                    m.renderQueue = 3000;
                }
                AssetDatabase.CreateAsset(m, path);
            }
            mats[key] = m;
            return m;
        }

        public static GameObject Prim(PrimitiveType t, Transform parent, string name, Vector3 pos, Vector3 scale, Color c, Quaternion? rot = null, bool collider = true, Material mat = null)
        {
            var go = GameObject.CreatePrimitive(t);
            go.name = name;
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            go.transform.rotation = rot ?? Quaternion.identity;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = mat != null ? mat : M(c);
            if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
            else if (t == PrimitiveType.Cylinder)
            {
                // a primitive cylinder's collider is a capsule: a flat disc becomes a huge sphere. Use the mesh.
                UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
                go.AddComponent<MeshCollider>().sharedMesh = go.GetComponent<MeshFilter>().sharedMesh;
            }
            return go;
        }

        public static GameObject Box(Transform p, string n, Vector3 pos, Vector3 size, Color c, Quaternion? rot = null, bool col = true) => Prim(PrimitiveType.Cube, p, n, pos, size, c, rot, col);
        public static GameObject Cyl(Transform p, string n, Vector3 pos, float radius, float height, Color c, bool col = true) => Prim(PrimitiveType.Cylinder, p, n, pos + Vector3.up * height * 0.5f, new Vector3(radius * 2, height * 0.5f, radius * 2), c, null, col);
        public static GameObject Ball(Transform p, string n, Vector3 pos, float radius, Color c, bool col = false) => Prim(PrimitiveType.Sphere, p, n, pos, Vector3.one * radius * 2, c, null, col);

        public static Transform Group(string name, Transform parent = null)
        {
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            return go.transform;
        }

        /// <summary>A height-field ground mesh with a mesh collider, saved as an asset.</summary>
        public static GameObject Ground(Transform parent, string name, Func<float, float, float> height, float x0, float x1, float z0, float z1, float cell, Color c)
        {
            int nx = Mathf.CeilToInt((x1 - x0) / cell) + 1, nz = Mathf.CeilToInt((z1 - z0) / cell) + 1;
            var verts = new Vector3[nx * nz];
            var uvs = new Vector2[nx * nz];
            for (int j = 0; j < nz; j++)
                for (int i = 0; i < nx; i++)
                {
                    float x = Mathf.Lerp(x0, x1, i / (float)(nx - 1)), z = Mathf.Lerp(z0, z1, j / (float)(nz - 1));
                    verts[j * nx + i] = new Vector3(x, height(x, z), z);
                    uvs[j * nx + i] = new Vector2(x / 10f, z / 10f);
                }
            var tris = new int[(nx - 1) * (nz - 1) * 6];
            int k = 0;
            for (int j = 0; j < nz - 1; j++)
                for (int i = 0; i < nx - 1; i++)
                {
                    int a = j * nx + i, b = a + 1, cc = a + nx, d = cc + 1;
                    tris[k++] = a; tris[k++] = cc; tris[k++] = b;
                    tris[k++] = b; tris[k++] = cc; tris[k++] = d;
                }
            var mesh = new Mesh { name = name, indexFormat = UnityEngine.Rendering.IndexFormat.UInt32 };
            mesh.vertices = verts; mesh.uv = uvs; mesh.triangles = tris;
            mesh.RecalculateNormals(); mesh.RecalculateBounds();
            string path = MeshDir + "/" + name + ".asset";
            var old = AssetDatabase.LoadAssetAtPath<Mesh>(path);
            if (old != null) AssetDatabase.DeleteAsset(path);
            AssetDatabase.CreateAsset(mesh, path);
            var go = new GameObject(name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            go.AddComponent<MeshRenderer>().sharedMaterial = M(c, 0.05f);
            go.AddComponent<MeshCollider>().sharedMesh = mesh;
            go.isStatic = true;
            return go;
        }

        /// <summary>A wall between two ground points (x, z). Invisible ones go on Ignore Raycast so they never bump the camera.</summary>
        public static GameObject Ridge(Transform parent, string name, Vector2 a, Vector2 b, float baseY, float height, Color c, bool visible = true, float thick = 2f)
        {
            Vector3 pa = new Vector3(a.x, baseY + height * 0.5f, a.y), pb = new Vector3(b.x, baseY + height * 0.5f, b.y);
            var go = Box(parent, name, (pa + pb) * 0.5f, new Vector3(thick, height, Vector3.Distance(pa, pb)), c, Quaternion.LookRotation(pb - pa));
            if (!visible)
            {
                UnityEngine.Object.DestroyImmediate(go.GetComponent<MeshRenderer>());
                go.layer = 2;
            }
            return go;
        }

        /// <summary>A camera only the editor sees, so a space opened on its own shows a picture in the Game view.</summary>
        public static void PreviewCamera(Vector3 from, Vector3 at)
        {
            var go = new GameObject("ScenePreviewCamera");
            go.transform.SetPositionAndRotation(from, Quaternion.LookRotation(at - from));
            var cam = go.AddComponent<Camera>();
            cam.farClipPlane = 6000f;
            go.AddComponent<ScenePreviewCamera>();
        }

        public static Zone Zone(Transform parent, string id, Vector3 pos, Vector3 size, string load = null, string unload = null, string flag = null)
        {
            var go = new GameObject("Zone_" + id);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var z = go.AddComponent<Zone>();
            z.size = size; z.id = id; z.loadOnEnter = load; z.unloadOnEnter = unload; z.flagOnEnter = flag;
            return z;
        }

        public static SoundSource Source(Transform parent, string name, Vector3 pos, SoundKind kind, Color col, float hold, float rough, float len, float hz)
        {
            var go = new GameObject("Sound_" + name);
            if (parent != null) go.transform.SetParent(parent, false);
            go.transform.position = pos;
            var s = go.AddComponent<SoundSource>();
            s.displayName = name; s.kind = kind; s.fireflyColor = col; s.holdSeconds = hold; s.roughness = rough; s.waveLength = len; s.toneHz = hz;
            return s;
        }

        public static void Save(UnityEngine.SceneManagement.Scene scene, string name)
        {
            Dir("Assets/Lulu/Scenes");
            UnityEditor.SceneManagement.EditorSceneManager.SaveScene(scene, "Assets/Lulu/Scenes/" + name + ".unity");
        }
    }
}
