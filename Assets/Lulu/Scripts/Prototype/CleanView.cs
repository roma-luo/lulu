using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// (2026-12-01, test only: the itch page's stills and the trailer) -clean: nothing on screen but the picture. The
    /// prompts (key caps, the click prompt, the collecting tutorial and the element names, "Hold RMB", the move hint, the
    /// big flower's line and dots), the menus and the sound book, the start page (as -no-start-menu), the lab readouts and
    /// the title / credits text (unless -clean-keep-title) are not drawn; the autopilot does not open the menus for its
    /// pictures; Eva's big test orbs are off for this run (SoundGarden.TestOrbs, so the sounds' own light shows instead).
    /// The black fades and the cloud veil (PostFX, CloudVeil) stay: they are the picture. Nothing changes without -clean.
    /// See Docs/FILM_TOOLS.md.
    /// </summary>
    public static class CleanView
    {
        /// <summary>-clean is on the command line.</summary>
        public static bool On;
        /// <summary>-clean-keep-title: with -clean, the title "LULU" (and the credits) are still drawn.</summary>
        public static bool KeepTitle;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void Init()
        {
            var a = System.Environment.GetCommandLineArgs();
            On = System.Array.IndexOf(a, "-clean") >= 0;
            KeepTitle = System.Array.IndexOf(a, "-clean-keep-title") >= 0;
            // (this run only: the default in SoundGarden stays true)
            if (On) SoundGarden.TestOrbs = false;
        }
    }
}
