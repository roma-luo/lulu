#if UNITY_EDITOR
using System.Collections;
using System.IO;
using Unity.Collections;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (Eva 2026-12-01: 「修好之后帮我录一个这个 ending 的视频」) Editor-only recorder for the ending, started by
    /// Lulu/Test/Record ending video (Play). Game time is locked to 30 fps (Time.captureFramerate) and the audio is rendered
    /// in step with it (AudioRenderer), so the footage is smooth and in sync however heavy a frame is. Writes, into
    /// &lt;project&gt;/Recordings: ending_&lt;time&gt;.mjpeg (every frame, as JPEG) and ending_&lt;time&gt;.wav (16-bit PCM),
    /// to be put together into an mp4 (ffmpeg -framerate 30 -i x.mjpeg -i x.wav ...). Stops by itself once the title is up.
    /// </summary>
    public class EndingRecorder : MonoBehaviour
    {
        public const int Fps = 30;
        [Tooltip("Seconds it goes on recording after the ending's last beat (the camera comes to rest, LULU fades in)")]
        public float afterEnd = 21f;
        [Tooltip("Longest recording (s), in case the ending never comes")] public float maxSeconds = 150f;

        public static string Folder => Path.GetFullPath(Path.Combine(Application.dataPath, "..", "Recordings"));
        public static EndingRecorder Current { get; private set; }

        FileStream video, wav;
        int channels, rate, frames;
        long audioBytes;
        float endAt = -1f;
        bool stopped;
        string stem;

        public static void Begin()
        {
            if (Current != null) return;
            var go = new GameObject("EndingRecorder");
            DontDestroyOnLoad(go);
            Current = go.AddComponent<EndingRecorder>();
        }

        static int Channels(AudioSpeakerMode m)
        {
            switch (m)
            {
                case AudioSpeakerMode.Mono: return 1;
                case AudioSpeakerMode.Quad: return 4;
                case AudioSpeakerMode.Surround: return 5;
                case AudioSpeakerMode.Mode5point1: return 6;
                case AudioSpeakerMode.Mode7point1: return 8;
                default: return 2;
            }
        }

        void Start()
        {
            Directory.CreateDirectory(Folder);
            stem = Path.Combine(Folder, "ending_" + System.DateTime.Now.ToString("yyyyMMdd_HHmmss"));
            video = File.Create(stem + ".mjpeg");
            wav = File.Create(stem + ".wav");
            channels = Channels(AudioSettings.GetConfiguration().speakerMode);
            rate = AudioSettings.outputSampleRate;
            WavHeader(0);
            Time.captureFramerate = Fps;
            AudioRenderer.Start();
            Debug.Log($"[Lulu] recording the ending ({Screen.width}x{Screen.height}, {Fps} fps, audio {rate} Hz x{channels}) to {stem}.mjpeg/.wav");
            StartCoroutine(Capture());
        }

        IEnumerator Capture()
        {
            var wait = new WaitForEndOfFrame();
            while (!stopped)
            {
                yield return wait;
                if (stopped) break;
                // the picture (with the title drawn over it)
                var tex = ScreenCapture.CaptureScreenshotAsTexture();
                if (tex != null)
                {
                    var jpg = tex.EncodeToJPG(72);
                    video.Write(jpg, 0, jpg.Length);
                    Destroy(tex);
                }
                // this frame's sound
                int n = AudioRenderer.GetSampleCountForCaptureFrame();
                if (n > 0)
                {
                    using (var buf = new NativeArray<float>(n * channels, Allocator.Temp))
                    {
                        AudioRenderer.Render(buf);
                        var pcm = new byte[buf.Length * 2];
                        for (int i = 0; i < buf.Length; i++)
                        {
                            short s = (short)Mathf.Clamp(Mathf.RoundToInt(buf[i] * 32767f), -32768, 32767);
                            pcm[i * 2] = (byte)(s & 0xff); pcm[i * 2 + 1] = (byte)((s >> 8) & 0xff);
                        }
                        wav.Write(pcm, 0, pcm.Length);
                        audioBytes += pcm.Length;
                    }
                }
                frames++;
                var f = LakeFinale.Current;
                if (endAt < 0f && f != null && f.Step == "end") endAt = Time.time;
                if ((endAt >= 0f && Time.time - endAt > afterEnd) || frames > maxSeconds * Fps) Stop();
            }
        }

        void WavHeader(long dataBytes)
        {
            using (var w = new BinaryWriter(new MemoryStream()))
            {
                w.Write(System.Text.Encoding.ASCII.GetBytes("RIFF")); w.Write((int)(36 + dataBytes));
                w.Write(System.Text.Encoding.ASCII.GetBytes("WAVEfmt ")); w.Write(16); w.Write((short)1); w.Write((short)channels);
                w.Write(rate); w.Write(rate * channels * 2); w.Write((short)(channels * 2)); w.Write((short)16);
                w.Write(System.Text.Encoding.ASCII.GetBytes("data")); w.Write((int)dataBytes);
                var bytes = ((MemoryStream)w.BaseStream).ToArray();
                wav.Seek(0, SeekOrigin.Begin); wav.Write(bytes, 0, bytes.Length); wav.Seek(0, SeekOrigin.End);
            }
        }

        void Stop()
        {
            if (stopped) return;
            stopped = true;
            try { AudioRenderer.Stop(); } catch { }
            Time.captureFramerate = 0;
            if (wav != null) { WavHeader(audioBytes); wav.Close(); wav = null; }
            if (video != null) { video.Close(); video = null; }
            Debug.Log($"[Lulu] ending recorded: {frames} frames ({frames / (float)Fps:0.0} s) in {stem}.mjpeg/.wav");
            if (Current == this) Current = null;
            Destroy(gameObject);
        }

        void OnDisable() => Stop();
        void OnApplicationQuit() => Stop();
    }
}
#endif
