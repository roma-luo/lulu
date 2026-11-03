using System.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Headless-ish verification: launch a build with  -autoshot "path/prefix" -autoshot-times "3,8,15"
    /// and it saves screenshots at those seconds, then quits after the last one. Also logs exceptions count.
    /// </summary>
    public class AutoShot : MonoBehaviour
    {
        static int errors;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string prefix = Arg("-autoshot");
            if (string.IsNullOrEmpty(prefix)) return;
            var go = new GameObject("AutoShot");
            DontDestroyOnLoad(go);
            var a = go.AddComponent<AutoShot>();
            a.prefix = prefix;
            string times = Arg("-autoshot-times") ?? "3,8";
            a.times = System.Array.ConvertAll(times.Split(','), float.Parse);
            Application.logMessageReceived += (c, s, t) => { if (t == LogType.Exception || t == LogType.Error) errors++; };
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        string prefix; float[] times;

        IEnumerator Start()
        {
            float t0 = Time.realtimeSinceStartup;
            foreach (var t in times)
            {
                while (Time.realtimeSinceStartup - t0 < t) yield return null;
                yield return new WaitForEndOfFrame();
                ScreenCapture.CaptureScreenshot($"{prefix}_{t:00}.png");
                Debug.Log($"[AutoShot] {prefix}_{t:00}.png errors so far: {errors}");
            }
            yield return new WaitForSeconds(1f);
            Debug.Log($"[AutoShot] done, errors: {errors}");
            Application.Quit();
        }
    }
}
