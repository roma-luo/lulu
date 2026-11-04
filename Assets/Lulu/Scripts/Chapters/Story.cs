using UnityEngine;

namespace Lulu
{
    /// <summary>Shared story rules used by several chapters and by the lab.</summary>
    public static class Story
    {
        /// <summary>D01: about 4 columns at the start, a dozen or more each. The lab can switch to 6 or 8.</summary>
        public static int StartColumns = 4;
        /// <summary>G01: the "error" is a harsh system beep by default; the alternative is nothing at all.</summary>
        public static bool ErrorSilent;

        static readonly (string name, SoundKind kind, Color col)[] old =
        {
            ("Wind", SoundKind.OldWind, new Color(0.8f, 0.88f, 1f)),
            ("Rain", SoundKind.OldRain, new Color(0.75f, 0.85f, 1f)),
            ("Ice Cracking", SoundKind.OldIce, new Color(0.85f, 0.95f, 1f)),
            ("Distant Thunder", SoundKind.OldThunder, new Color(0.78f, 0.82f, 0.95f)),
            ("Snow", SoundKind.OldWind, new Color(0.9f, 0.93f, 1f)),
            ("Sea", SoundKind.OldRain, new Color(0.72f, 0.86f, 0.98f)),
            ("Sand", SoundKind.OldThunder, new Color(0.88f, 0.88f, 0.92f)),
            ("Hail", SoundKind.OldIce, new Color(0.8f, 0.9f, 0.98f)),
        };

        /// <summary>A thousand years of calibrated sounds: long old columns.</summary>
        public static void StartingQueue(FireflySwarm swarm)
        {
            int n = Mathf.Clamp(StartColumns, 1, old.Length);
            for (int i = 0; i < n; i++)
            {
                int count = 12 + (i * 7) % 6; // "十几只"
                swarm.AddColumn(old[i].name, old[i].kind, old[i].col, count);
            }
        }

        public static void PlayError(Vector3? at = null)
        {
            if (ErrorSilent) return;
            LuluAudio.Play(Synth.ErrorBeep, at, 0.7f, Bus.Sfx);
        }

        public static readonly Color PagesColor = new Color(1f, 0.95f, 0.72f);   // pale yellow
        public static readonly Color TalkColor = new Color(1f, 0.93f, 0.85f);    // warm white
        public static readonly Color Orange = new Color(1f, 0.55f, 0.15f);
    }
}
