using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace SilentBearing
{
    /// <summary>The guard of the pack lets the game in only during the first minute. After an update Windows checks every new file and
    /// the minute is not enough, so the files are read once before the launch ticket is made.</summary>
    internal static class Warm
    {
        public const int GuardCode = 77; // the exit code of tls_guard

        public static int Files(string root, Action<string, int> say, CancellationToken ct)
        {
            var all = new List<FileInfo>();
            foreach (string d in new[] { "mods", "libraries", "versions" }) { string p = Path.Combine(root, d); if (Directory.Exists(p)) try { all.AddRange(new DirectoryInfo(p).GetFiles("*.jar", SearchOption.AllDirectories)); } catch { } }
            string jre = Path.Combine(root, "jre"); if (Directory.Exists(jre)) try { all.AddRange(new DirectoryInfo(jre).GetFiles("*", SearchOption.AllDirectories)); } catch { }
            long sum = Math.Max(1, all.Sum(f => f.Length)), done = 0; int n = 0, shown = -1; var b = new byte[1 << 20]; DateTime until = DateTime.UtcNow.AddMinutes(4);
            foreach (FileInfo f in all)
            {
                ct.ThrowIfCancellationRequested(); if (DateTime.UtcNow > until) break;
                try { using (var s = new FileStream(f.FullName, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.SequentialScan)) { int k; while ((k = s.Read(b, 0, b.Length)) > 0) { ct.ThrowIfCancellationRequested(); done += k; } } n++; }
                catch (IOException) { } catch (UnauthorizedAccessException) { }
                int now = (int)Math.Min(100, done * 100 / sum); if (now != shown) { shown = now; say("Готовлю файлы к запуску: " + now + "%", now); }
            }
            return n;
        }

        /// <summary>What the guard wrote into the log, without its prefix.</summary>
        public static string Reason(string log)
        {
            try
            {
                string last = ""; using (var f = new FileStream(log, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f, Encoding.UTF8)) { string s; while ((s = r.ReadLine()) != null) { int i = s.IndexOf("[TLS Guard] Причина:", StringComparison.Ordinal); if (i >= 0) last = s.Substring(i + 20).Trim(); } }
                return last;
            }
            catch { return ""; }
        }

        public static bool Late(string root) { return Reason(Path.Combine(root, "logs", "latest.log")).Contains("истёк"); }
    }
}