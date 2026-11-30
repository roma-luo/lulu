using System.Text;
using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>
    /// (Eva 2026-11-30, finding a steady "deng" at the start of the river) What is sounding in Play mode: every
    /// AudioSource that is playing (clip, volume, 2D/3D, distance to the listener), the music layers that are up
    /// (stem or synth notes) and the synth voices. Logged by itself 10 s and 25 s after Play starts, or from
    /// Lulu/Sound Garden/What is playing (log). Turn the automatic log off with the menu's toggle.
    /// </summary>
    [InitializeOnLoad]
    public static class SoundGardenDiag
    {
        const string Pref = "Lulu.SoundDiag.Auto";
        static double start = -1;
        static int stage;

        static SoundGardenDiag()
        {
            EditorApplication.playModeStateChanged += s =>
            {
                if (s == PlayModeStateChange.EnteredPlayMode) { start = EditorApplication.timeSinceStartup; stage = 0; }
                if (s == PlayModeStateChange.ExitingPlayMode) start = -1;
            };
            EditorApplication.update += Tick;
        }

        static void Tick()
        {
            if (!EditorApplication.isPlaying || start < 0 || !EditorPrefs.GetBool(Pref, true)) return;
            double t = EditorApplication.timeSinceStartup - start;
            if (stage == 0 && t > 10) { stage = 1; Log("10 s into Play"); }
            else if (stage == 1 && t > 25) { stage = 2; Log("25 s into Play"); }
        }

        [MenuItem("Lulu/Sound Garden/What is playing (log)")]
        static void Now() { if (EditorApplication.isPlaying) Log("now"); else Debug.Log("[Lulu] sound diag: only in Play mode"); }

        [MenuItem("Lulu/Sound Garden/Log what is playing automatically")]
        static void Toggle() => EditorPrefs.SetBool(Pref, !EditorPrefs.GetBool(Pref, true));

        [MenuItem("Lulu/Sound Garden/Log what is playing automatically", true)]
        static bool ToggleCheck() { Menu.SetChecked("Lulu/Sound Garden/Log what is playing automatically", EditorPrefs.GetBool(Pref, true)); return true; }

        static void Log(string when)
        {
            var sb = new StringBuilder($"[Lulu] sound diag ({when})\n");
            var listener = Object.FindFirstObjectByType<AudioListener>();
            Vector3 lp = listener != null ? listener.transform.position : Vector3.zero;
            sb.Append($"listener at {lp}\n");
            foreach (var a in Object.FindObjectsByType<AudioSource>(FindObjectsSortMode.None))
            {
                if (!a.isPlaying) continue;
                bool filter = a.GetComponent<SynthEngine>() != null || a.GetComponent<QueueHarmony>() != null;
                if (a.volume < 0.001f && !filter) continue;
                float d = Vector3.Distance(a.transform.position, lp);
                string where = a.spatialBlend > 0.5f ? $"3D, {d:F1} m away (max {a.maxDistance:F0})" : "2D";
                sb.Append($"  {Path(a.transform)}: clip {(a.clip != null ? a.clip.name : "(generated)")}, vol {a.volume:F3}, {where}{(a.loop ? ", loop" : "")}{(filter ? ", synth/harmony output" : "")}\n");
            }
            var g = Game.I;
            if (g != null && g.music != null)
            {
                sb.Append(g.music.Report());
                if (g.music.engine != null) sb.Append("  " + g.music.engine.ActiveVoices() + "\n");
            }
            if (g != null && g.harmony != null)
                sb.Append($"queue chord (QueueHarmony): garden mute {g.harmony.gardenMute:F2}, distance fade {g.harmony.distanceFade:F2}, base {g.harmony.baseLevel:F3}\n");
            foreach (var s in Object.FindObjectsByType<SoundSource>(FindObjectsSortMode.None))
                if (!string.IsNullOrEmpty(s.gardenId))
                {
                    Vector3 p = s.transform.position;
                    sb.Append($"garden sound {s.gardenId} at {p} ({(s.collected ? "collected" : "not collected")}, {(s.isActiveAndEnabled ? "active" : "OFF")}, available {s.available}, special {s.special}, radius {s.radius}), " +
                              $"{RiverCourse.Across(p):F1} m across from the stream's middle (left bank {RiverCourse.SideWidth(p.z, -1):F1} m, right {RiverCourse.SideWidth(p.z, 1):F1} m)\n");
                    var near = new System.Collections.Generic.List<string>();
                    foreach (var col in Physics.OverlapSphere(p, 2.5f)) if (near.Count < 8) near.Add(col.name);
                    sb.Append($"   colliders within 2.5 m: {(near.Count == 0 ? "none" : string.Join(", ", near))}\n");
                    var rs = new System.Collections.Generic.List<string>();
                    foreach (var r in Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None))
                        if (r.enabled && r.bounds.SqrDistance(p) < 1.0f && rs.Count < 10 && !r.transform.IsChildOf(s.transform)) rs.Add(r.name);
                    sb.Append($"   things drawn within 1 m of it: {(rs.Count == 0 ? "none" : string.Join(", ", rs))}\n");
                }
            Debug.Log(sb.ToString());
        }

        static string Path(Transform t)
        {
            string p = t.name;
            for (int i = 0; i < 3 && t.parent != null; i++) { t = t.parent; p = t.name + "/" + p; }
            return p;
        }
    }
}
