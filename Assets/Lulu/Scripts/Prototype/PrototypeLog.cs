using System.IO;
using UnityEngine;

namespace Lulu
{
    /// <summary>
    /// Playtest log for the prototype table (appendix B): every calibration attempt is one CSV row,
    /// so C05 (how long), C07 (how many failures per sound) and C04 (which method) can be read off.
    /// In a build the logs go to a playtest_logs folder next to the .exe, so testers can zip and send them;
    /// in the editor, to the persistent data path.
    /// </summary>
    public static class PrototypeLog
    {
        public static string Tester = "tester";
        public static string Folder
        {
            get
            {
                string f = Application.isEditor ? Application.persistentDataPath : System.IO.Path.Combine(System.IO.Path.GetDirectoryName(Application.dataPath), "playtest_logs");
                try { Directory.CreateDirectory(f); } catch { f = Application.persistentDataPath; }
                return f;
            }
        }
        public static string PathCsv => System.IO.Path.Combine(Folder, "calibration_log.csv");
        static readonly string session = System.DateTime.Now.ToString("yyyyMMdd_HHmmss");

        /// <summary>Human timing pass (plan: every chapter against the 38-minute target): one line per chapter.</summary>
        public static void LogChapter(Chapter finished, float minutes)
        {
            try
            {
                string p = System.IO.Path.Combine(Folder, "chapter_times.csv");
                bool fresh = !File.Exists(p);
                using (var w = new StreamWriter(p, true))
                {
                    if (fresh) w.WriteLine("session,tester,chapter,minutes,method");
                    w.WriteLine($"{session},{Tester},{finished},{minutes:F2},{CalibrationManager.Method}");
                }
            }
            catch (System.Exception e) { Debug.LogWarning("[Lulu] log failed: " + e.Message); }
        }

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
