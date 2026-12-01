using UnityEngine;
using UnityEngine.SceneManagement;

namespace Lulu
{
    /// <summary>
    /// The seam with the gorge (plan §3.3, §3.4), from the desert's side: while 50_NightDesert is loaded, the gorge's floor
    /// rows past the seam (they lie where the desert's ground now is), its far night ridges and the wall across its mouth
    /// (Bounds/end_front) are switched off; while the chapter is the night desert, the gorge's cloud cards too (the desert
    /// has its own clouds). All put back when this scene unloads. The gorge's files are not changed.
    /// </summary>
    public class NightDesertSeam : MonoBehaviour
    {
        public string[] hidePrefixes = { "floor_07", "floor_08", "floor_09", "floor_10", "floor_11", "floor_12", "floor_13", "night_ridge_" };
        readonly System.Collections.Generic.List<Renderer> hidden = new System.Collections.Generic.List<Renderer>();
        Collider wall;
        GameObject cards;
        GorgeDirector done;

        void OnEnable() { SceneManager.sceneLoaded += Loaded; }
        void OnDisable() { SceneManager.sceneLoaded -= Loaded; }
        void Loaded(Scene s, LoadSceneMode m) { done = null; floors = null; }

        void Update()
        {
            var gd = GorgeDirector.Current;
            if (gd != null && gd != done && gd.root != null)
            {
                done = gd;
                foreach (var r in gd.root.GetComponentsInChildren<Renderer>(true))
                {
                    string n = r.gameObject.name;
                    foreach (var pre in hidePrefixes)
                        if (n.StartsWith(pre)) { if (r.enabled) { r.enabled = false; hidden.Add(r); } break; }
                }
                var b = gd.root.Find("Bounds/end_front");
                if (b != null) { wall = b.GetComponent<Collider>(); if (wall != null) wall.enabled = false; }
                Debug.Log($"[NightDesert] seam: {hidden.Count} of the gorge's floor rows and far ridges hidden, its mouth's wall {(wall != null ? "off" : "not found")}");
            }
            var g = Game.I;
            bool desert = g != null && g.chapter == Chapter.NightDesert;
            if (gd != null && gd.cardRoot != null)
            {
                bool want = !desert;
                if (gd.cardRoot.gameObject.activeSelf != want) { gd.cardRoot.gameObject.SetActive(want); cards = gd.cardRoot.gameObject; }
            }
            // the gorge's floor collider (decimated: a 1 m spike on the line at its s 664, past where chapter 4 ever walked):
            // off while the chapter is the night desert; the desert's collider carries the gorge's floor from s 600 on
            if (gd != null && gd.root != null && floors == null)
            {
                floors = new System.Collections.Generic.List<Collider>();
                foreach (var c in gd.root.GetComponentsInChildren<MeshCollider>(true)) if (c.gameObject.layer == 8) floors.Add(c);
            }
            if (floors != null)
                foreach (var c in floors) if (c != null && c.enabled == desert) c.enabled = !desert;
        }

        System.Collections.Generic.List<Collider> floors;

        void OnDestroy()
        {
            foreach (var r in hidden) if (r != null) r.enabled = true;
            if (wall != null) wall.enabled = true;
            if (cards != null) cards.SetActive(true);
            if (floors != null) foreach (var c in floors) if (c != null) c.enabled = true;
        }
    }
}
