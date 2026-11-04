using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Xiaohe's theme as MIDI note numbers (narrative 0.8 point 3). Every single note in the game
    /// (the wasteland piano, the orange clarinet tap, the "da") takes its pitch from here.
    ///
    /// PLACEHOLDER until the theme is locked (plan: 8 Nov). When it is, transcribe it and put the
    /// notes in Assets/Lulu/Resources/Theme/theme_notes.txt as whitespace-separated MIDI numbers.
    /// </summary>
    public static class Theme
    {
        static int[] notes;
        static readonly int[] placeholder = { 62, 66, 69, 71, 69, 66, 64, 62, 64, 66, 69, 74, 71, 69 }; // D major, gentle

        public static int[] Notes
        {
            get
            {
                if (notes != null) return notes;
                var txt = Resources.Load<TextAsset>("Theme/theme_notes");
                if (txt != null)
                {
                    var parts = txt.text.Split(new[] { ' ', '\n', '\r', '\t', ',' }, System.StringSplitOptions.RemoveEmptyEntries);
                    var list = new System.Collections.Generic.List<int>();
                    foreach (var p in parts) if (int.TryParse(p, out int n)) list.Add(n);
                    if (list.Count > 0) notes = list.ToArray();
                }
                if (notes == null) notes = placeholder;
                return notes;
            }
        }

        public static int Note(int i) => Notes[((i % Notes.Length) + Notes.Length) % Notes.Length];
    }
}
