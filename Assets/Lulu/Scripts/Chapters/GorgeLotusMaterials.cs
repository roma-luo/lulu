using System.Collections.Generic;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-12-01: 「荷花池到岩壁衔接处，部分荷花荷叶材质掉了」) The gorge's lotus (the "Lotus" group under the gorge's root:
    /// leaves, pads, flowers, buds, reeds; SceneBuilder.GorgeLotus) are the river's prefabs given the river's materials when
    /// the scene was built (leaf_near/low/mid/tall/far by the leaf's layer, leaf_pad, flower, bud, cattail). In the scene as
    /// it is now some of them carry the generated models' plain white toon material instead (the prefab's model was swapped
    /// since, and the scene's per-instance material went with it): white leaves and white pads at the gorge's mouth.
    /// When the gorge loads, every lotus piece still on the white toon material gets its river material back, chosen the way
    /// the builder chose it: by its place in the gorge's own table (Resources/Gorge/gorge_scene: lotus.leaves / pads /
    /// flowers / reeds, each with its pos, and the leaf's layer), matched by position. The scene file is not changed.
    /// </summary>
    public class GorgeLotusMaterials : MonoBehaviour
    {
        static GorgeLotusMaterials inst;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot()
        {
            if (inst != null) return;
            var go = new GameObject("GorgeLotusMaterials");
            DontDestroyOnLoad(go);
            inst = go.AddComponent<GorgeLotusMaterials>();
        }

        GorgeDirector done;
        float nextLook;
        /// <summary>(tests) pieces mended in the last gorge, and those still white.</summary>
        public static int Mended { get; private set; }
        public static int StillWhite { get; private set; }

        void Update()
        {
            if (Time.unscaledTime < nextLook) return;
            nextLook = Time.unscaledTime + 1f;
            var gd = GorgeDirector.Current;
            if (gd == null || gd.root == null || gd.P == null) { done = null; return; }
            // the first time the whole group with the table; then every second only a quick look for any piece gone white
            // again (whatever turns them white, it is mended where it happens, and written down)
            if (gd != done) { done = gd; Mend(gd); return; }
            Watch(gd);
        }

        static Dictionary<long, Material> table;
        static readonly List<(Renderer r, Transform piece)> watched = new List<(Renderer, Transform)>();

        void Watch(GorgeDirector gd)
        {
            int n = 0;
            for (int i = 0; i < watched.Count; i++)
            {
                var (r, piece) = watched[i];
                if (r == null) continue;
                var arr = r.sharedMaterials;
                bool white = false;
                foreach (var m in arr) if (IsWhiteToon(m)) white = true;
                if (!white) continue;
                Material right = null;
                if (table == null || !table.TryGetValue(Key(piece.localPosition), out right) || right == null) right = ByName(piece.name);
                if (right == null) continue;
                for (int j = 0; j < arr.Length; j++) if (IsWhiteToon(arr[j])) arr[j] = right;
                r.sharedMaterials = arr;
                if (n++ < 5) Debug.Log($"[Lulu] gorge lotus: {piece.name} at {piece.position} had gone white (t {Time.time:0.0} s): {right.name} again");
            }
            if (n > 0) Mended += n;
        }

        static Material Mat(string n) => Resources.Load<Material>("Materials/River/" + n);

        static bool IsWhiteToon(Material m) => m == null || m.name.StartsWith("toon_model");

        static long Key(Vector3 p) => ((long)Mathf.RoundToInt(p.x * 20f) * 73856093L) ^ ((long)Mathf.RoundToInt(p.y * 20f) * 19349663L) ^ ((long)Mathf.RoundToInt(p.z * 20f) * 83492791L);

        public static void Mend(GorgeDirector gd)
        {
            var lotus = gd.root.Find("Lotus");
            if (lotus == null) { Debug.Log("[Lulu] gorge lotus: no Lotus group"); return; }
            var P = gd.P;
            // what each placed piece should wear, by where it was placed (the builder's own choice)
            var want = new Dictionary<long, Material>();
            var layer = new Dictionary<string, Material> { { "NEAR", Mat("leaf_near") }, { "LOW", Mat("leaf_low") }, { "MID", Mat("leaf_mid") }, { "TALL", Mat("leaf_tall") }, { "FAR", Mat("leaf_far") } };
            void Each(string list, System.Func<int, Material> mat)
            {
                int n = (int)P.F("lotus." + list + ".count", 0f);
                for (int i = 0; i < n; i++)
                {
                    var m = mat(i);
                    if (m != null) want[Key(P.V3("lotus." + list + "." + i + ".pos", Vector3.zero))] = m;
                }
            }
            Each("leaves", i => layer.TryGetValue(P.S("lotus.leaves." + i + ".layer", "MID"), out var lm) && lm != null ? lm : layer["MID"]);
            Each("pads", i => Mat("leaf_pad"));
            Each("flowers", i => P.S("lotus.flowers." + i + ".asset", "flower") == "bud" ? Mat("bud") : Mat("flower"));
            Each("reeds", i => Mat("cattail"));

            table = want;
            watched.Clear();
            int mended = 0, white = 0, unmatched = 0;
            for (int c = 0; c < lotus.childCount; c++)
            {
                var piece = lotus.GetChild(c);
                var rs = piece.GetComponentsInChildren<Renderer>(true);
                foreach (var r in rs) watched.Add((r, piece));
                bool any = false;
                foreach (var r in rs) foreach (var m in r.sharedMaterials) if (IsWhiteToon(m)) any = true;
                if (!any) continue;
                if (!want.TryGetValue(Key(piece.localPosition), out var right) || right == null)
                {
                    right = ByName(piece.name);
                    if (right == null) { unmatched++; white++; continue; }
                }
                foreach (var r in rs)
                {
                    var arr = r.sharedMaterials;
                    for (int j = 0; j < arr.Length; j++) if (IsWhiteToon(arr[j])) arr[j] = right;
                    r.sharedMaterials = arr;
                    r.lightProbeUsage = UnityEngine.Rendering.LightProbeUsage.Off;
                    r.reflectionProbeUsage = UnityEngine.Rendering.ReflectionProbeUsage.Off;
                }
                mended++;
            }
            Mended = mended; StillWhite = white;
            Debug.Log($"[Lulu] gorge lotus: {mended} pieces had lost their river material and have it back ({lotus.childCount} pieces, {white} left white, {unmatched} not found in the table)");
        }

        /// <summary>When a piece is not in the table (moved by hand): its material by its name, as the builder's lists go.</summary>
        static Material ByName(string n)
        {
            n = n.ToLowerInvariant();
            if (n.Contains("pad")) return Mat("leaf_pad");
            if (n.Contains("bud")) return Mat("bud");
            if (n.Contains("flower")) return Mat("flower");
            if (n.Contains("reed") || n.Contains("cattail")) return Mat("cattail");
            if (n.Contains("leaf") || n.Contains("disc")) return Mat("leaf_mid");
            return null;
        }
    }
}
