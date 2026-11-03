using System.Collections;
using System.Diagnostics;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Smooth, frame-exact footage for the trailer (plan: trailer from in-game footage). Launch a build with
    ///   -capture "D:/out/run.mp4" [-capture-fps 30] [-capture-ffmpeg "C:/path/ffmpeg.exe"] [-capture-seconds 120]
    /// usually together with -autopilot and -chapter. Game time is locked to the frame rate
    /// (Time.captureFramerate), so heavy frames never drop; every frame is piped into ffmpeg as H.264.
    /// Video only: game audio cannot follow a locked clock. For the full playthrough with sound, record
    /// a human run with Xbox Game Bar (Win+Alt+R) or OBS instead.
    /// </summary>
    public class FrameCapture : MonoBehaviour
    {
        string output, ffmpegPath;
        int fps = 30;
        float seconds = -1f;
        Process ff;
        Texture2D tex;
        int frames;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Init()
        {
            string o = Arg("-capture");
            if (string.IsNullOrEmpty(o) || FindAnyObjectByType<FrameCapture>() != null) return;
            var go = new GameObject("FrameCapture");
            DontDestroyOnLoad(go);
            var c = go.AddComponent<FrameCapture>();
            c.output = o;
            c.ffmpegPath = Arg("-capture-ffmpeg") ?? "ffmpeg";
            if (int.TryParse(Arg("-capture-fps") ?? "", out int f)) c.fps = f;
            if (float.TryParse(Arg("-capture-seconds") ?? "", out float s)) c.seconds = s;
        }

        static string Arg(string name)
        {
            var a = System.Environment.GetCommandLineArgs();
            for (int i = 0; i < a.Length - 1; i++) if (a[i] == name) return a[i + 1];
            return null;
        }

        IEnumerator Start()
        {
            Time.captureFramerate = fps;
            int w = Screen.width & ~1, h = Screen.height & ~1;
            tex = new Texture2D(w, h, TextureFormat.RGB24, false);
            var psi = new ProcessStartInfo
            {
                FileName = ffmpegPath,
                Arguments = $"-y -f rawvideo -pix_fmt rgb24 -s {w}x{h} -r {fps} -i - -vf vflip -c:v libx264 -preset medium -crf 18 -pix_fmt yuv420p \"{output}\"",
                UseShellExecute = false, RedirectStandardInput = true, CreateNoWindow = true
            };
            try { ff = Process.Start(psi); }
            catch (System.Exception e) { UnityEngine.Debug.LogError("[Lulu] capture: cannot start ffmpeg: " + e.Message); yield break; }
            UnityEngine.Debug.Log($"[Lulu] capturing {w}x{h}@{fps} to {output}");
            var wait = new WaitForEndOfFrame();
            while (ff != null && !ff.HasExited)
            {
                yield return wait;
                tex.ReadPixels(new Rect(0, 0, w, h), 0, 0, false);
                var bytes = tex.GetRawTextureData();
                ff.StandardInput.BaseStream.Write(bytes, 0, bytes.Length);
                frames++;
                if (seconds > 0 && frames >= seconds * fps) { Stop(); Application.Quit(); }
            }
        }

        void Stop()
        {
            if (ff == null) return;
            try { ff.StandardInput.Close(); ff.WaitForExit(60000); } catch { }
            UnityEngine.Debug.Log($"[Lulu] capture finished: {frames} frames");
            ff = null;
        }

        void OnApplicationQuit() { Stop(); }
    }
}
