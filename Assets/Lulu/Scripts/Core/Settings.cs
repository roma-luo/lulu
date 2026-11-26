using UnityEngine;

namespace Lulu
{
    /// <summary>Settings menu values (narrative 0.3): three volumes, mouse sensitivity, invert Y.</summary>
    public static class Settings
    {
        public static float Music = 0.8f, Sfx = 0.9f, Voice = 1f;
        public static float MouseSensitivity = 1f;
        public static bool InvertY;
        /// <summary>(2026-11-26) How wide the view is, 0..1 (LuluCamera.ViewFovGain / ViewDistGain): 0 = as it was built.</summary>
        public static float View = 0.5f;

        public static void Load()
        {
            View = PlayerPrefs.GetFloat("lulu.view", 0.5f);
            Music = PlayerPrefs.GetFloat("lulu.music", 0.8f);
            Sfx = PlayerPrefs.GetFloat("lulu.sfx", 0.9f);
            Voice = PlayerPrefs.GetFloat("lulu.voice", 1f);
            MouseSensitivity = PlayerPrefs.GetFloat("lulu.sens", 1f);
            InvertY = PlayerPrefs.GetInt("lulu.invy", 0) == 1;
            Apply();
        }

        public static void Save()
        {
            PlayerPrefs.SetFloat("lulu.music", Music);
            PlayerPrefs.SetFloat("lulu.sfx", Sfx);
            PlayerPrefs.SetFloat("lulu.voice", Voice);
            PlayerPrefs.SetFloat("lulu.sens", MouseSensitivity);
            PlayerPrefs.SetInt("lulu.invy", InvertY ? 1 : 0);
            PlayerPrefs.SetFloat("lulu.view", View);
            PlayerPrefs.Save();
            Apply();
        }

        static void Apply()
        {
            LuluInput.Sensitivity = MouseSensitivity;
            LuluInput.InvertY = InvertY;
        }
    }
}
