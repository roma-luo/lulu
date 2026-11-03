using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Playtest log for the prototype table (appendix B): every calibration attempt is one CSV row,
    /// so C05 (how long), C07 (how many failures per sound) and C04 (which method) can be read off.
    /// File: %USERPROFILE%/AppData/LocalLow/&lt;company&gt;/Lulu/calibration_log.csv
    /// </summary>
    public static class PrototypeLog
    {
        public static string Tester = "tester";
        public static string PathCsv => System.IO.Path.Combine(Application.persistentDataPath, "calibration_log.csv");

        public static void Record(CalMethod m, SoundSource s, CalResult r, float seconds, CalContext c)
        {
            try
            {
                bool fresh = !File.Exists(PathCsv);
                using (var w = new StreamWriter(PathCsv, true))
                {
                    if (fresh) w.WriteLine("time,tester,scene,method,sound,special,result,seconds,fails_so_far,purity");
                    w.WriteLine($"{System.DateTime.Now:yyyy-MM-dd HH:mm:ss},{Tester},{UnityEngine.SceneManagement.SceneManager.GetActiveScene().name},{m},{s.displayName},{(c != null ? c.special.ToString() : "")},{r},{seconds:F2},{s.failCount},{(c != null ? c.purity : 0f):F2}");
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[Lulu] log failed: " + e.Message); }
        }

        public static void Note(string text)
        {
            try { File.AppendAllText(PathCsv, $"{System.DateTime.Now:yyyy-MM-dd HH:mm:ss},{Tester},note,,,,{text.Replace(',', ';')},,,\n"); }
            catch { }
        }
    }
}
