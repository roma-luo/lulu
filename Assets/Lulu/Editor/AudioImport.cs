using UnityEditor;
using UnityEngine;

namespace Lulu.EditorTools
{
    /// <summary>Long music files stream from disk instead of being decompressed into memory.</summary>
    public class AudioImport : AssetPostprocessor
    {
        void OnPreprocessAudio()
        {
            if (!assetPath.Contains("/Resources/Music/")) return;
            var ai = (AudioImporter)assetImporter;
            var s = ai.defaultSampleSettings;
            // Sound Garden stems (garden_full_s2, garden_amb_s2, s2_fish ...): several play together and must stay sample-locked,
            // so they are kept compressed in memory and fully loaded before MusicDirector schedules them.
            string file = System.IO.Path.GetFileNameWithoutExtension(assetPath);
            if (file.StartsWith("garden_") || System.Text.RegularExpressions.Regex.IsMatch(file, "^s[1-4]_"))
            {
                s.loadType = AudioClipLoadType.CompressedInMemory;
                s.compressionFormat = AudioCompressionFormat.Vorbis;
                s.quality = 0.8f;
                s.preloadAudioData = true;
                ai.defaultSampleSettings = s;
                ai.loadInBackground = false;
                return;
            }
            s.loadType = AudioClipLoadType.Streaming;
            s.compressionFormat = AudioCompressionFormat.Vorbis;
            s.quality = 0.7f;
            ai.defaultSampleSettings = s;
            ai.loadInBackground = true;
        }
    }
}
