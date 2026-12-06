using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("The Lost Soul Launcher")]
[assembly: AssemblyDescription("Official Launcher for The Lost Soul Minecraft 1.21.1 NeoForge Modpack")]
[assembly: AssemblyCompany("SoulBlock Studio")]
[assembly: AssemblyProduct("The Lost Soul")]
[assembly: AssemblyVersion("2.4.0.0")]
[assembly: AssemblyFileVersion("2.4.0.0")]

namespace TheLostSoulLauncher
{
    internal static class NativeMethods
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetShortPathNameW(string lpszLongPath, StringBuilder lpszShortPath, int cchBuffer);

        [DllImport("user32.dll")]
        public static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        public static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX lpBuffer);

        public static int GetTotalRamGb()
        {
            try
            {
                var st = new MEMORYSTATUSEX();
                st.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
                if (GlobalMemoryStatusEx(ref st) && st.ullTotalPhys > 0)
                {
                    int gb = (int)Math.Round(st.ullTotalPhys / (1024.0 * 1024.0 * 1024.0));
                    return Math.Max(4, gb);
                }
            }
            catch { }
            return 16;
        }

        public static string TryGetShortPath(string path)
        {
            if (string.IsNullOrEmpty(path)) return path;
            try
            {
                StringBuilder sb = new StringBuilder(1024);
                int len = GetShortPathNameW(path, sb, sb.Capacity);
                if (len > 0 && len < sb.Capacity)
                    return sb.ToString();
            }
            catch { }
            return path;
        }

        public static bool IsPureAscii(string s)
        {
            if (string.IsNullOrEmpty(s)) return true;
            foreach (char c in s)
                if (c > 127) return false;
            return true;
        }

        public static string GetSafeAsciiRuntimeDir(string gameDir)
        {
            // If gameDir is pure ASCII, we can keep runtime right inside it.
            if (IsPureAscii(gameDir))
            {
                string local = Path.Combine(gameDir, ".tls_runtime");
                Directory.CreateDirectory(local);
                return local;
            }

            // Try 8.3 short path of gameDir first
            string shortDir = TryGetShortPath(gameDir);
            if (IsPureAscii(shortDir))
            {
                string local = Path.Combine(shortDir, ".tls_runtime");
                try
                {
                    Directory.CreateDirectory(local);
                    return local;
                }
                catch { }
            }

            // Fallback 1: root of the same drive (e.g. D:\TLS_Runtime)
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(gameDir));
                if (!string.IsNullOrEmpty(root) && IsPureAscii(root))
                {
                    string driveRuntime = Path.Combine(root, "TLS_Runtime");
                    Directory.CreateDirectory(driveRuntime);
                    // Verify writable
                    string probe = Path.Combine(driveRuntime, ".write_test");
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                    return driveRuntime;
                }
            }
            catch { }

            // Fallback 2: C:\ProgramData\TheLostSoul_Runtime (always pure ASCII on Windows)
            string progData = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            if (!IsPureAscii(progData)) progData = @"C:\ProgramData";
            string fallback = Path.Combine(progData, "TheLostSoul_Runtime");
            Directory.CreateDirectory(fallback);
            return fallback;
        }
    }

    internal class LauncherConfig
    {
        public string Nick = "Stalker";
        public int RamGb = 8;
        public string Dir = "";
        public string AuthType = "offline"; // "offline" or "ely"
        public string AuthToken = "";
        public string AuthUuid = "";
        public string LicenseKey = "";
        public bool CloseOnLaunch = false;
        public bool DownloadWorld = true;
        public string ModpackUrl = "https://github.com/HAsh1c/the-lost-soul-modpack/releases/latest/download/TheLostSoul_Modpack.zip";

        public static string GetDefaultDir()
        {
            string appDataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TheLostSoul");
            if (Directory.Exists(appDataDir) && Directory.Exists(Path.Combine(appDataDir, "mods")))
                return appDataDir;
            return @"C:\TheLostSoul";
        }

        public static string GetExeConfigPath()
        {
            return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tls_launcher.cfg");
        }

        public static LauncherConfig Load()
        {
            var cfg = new LauncherConfig();
            cfg.Dir = GetDefaultDir();

            string exeCfg = GetExeConfigPath();
            string appDataCfg = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TheLostSoul", "tls_launcher.cfg");

            string chosen = File.Exists(exeCfg) ? exeCfg : (File.Exists(appDataCfg) ? appDataCfg : null);
            if (chosen != null)
            {
                cfg.LoadFromFile(chosen);
                // If dir has its own newer cfg, merge non-empty values
                if (!string.IsNullOrEmpty(cfg.Dir))
                {
                    string dirCfg = Path.Combine(cfg.Dir, "tls_launcher.cfg");
                    if (!string.Equals(dirCfg, chosen, StringComparison.OrdinalIgnoreCase) && File.Exists(dirCfg))
                        cfg.LoadFromFile(dirCfg);
                }
            }

            if (string.IsNullOrWhiteSpace(cfg.Dir))
                cfg.Dir = GetDefaultDir();
            int pcRam = NativeMethods.GetTotalRamGb();
            int maxAlloc = Math.Max(4, pcRam - 2);
            if (cfg.RamGb < 2) cfg.RamGb = Math.Min(8, maxAlloc);
            if (cfg.RamGb > maxAlloc) cfg.RamGb = maxAlloc;
            if (string.IsNullOrWhiteSpace(cfg.Nick)) cfg.Nick = "Stalker";
            return cfg;
        }

        private void LoadFromFile(string path)
        {
            try
            {
                foreach (string rawLine in File.ReadAllLines(path, Encoding.UTF8))
                {
                    string line = rawLine.Trim();
                    if (line.Length == 0 || line.StartsWith("#")) continue;
                    int eq = line.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = line.Substring(0, eq).Trim();
                    string v = line.Substring(eq + 1).Trim();
                    switch (k)
                    {
                        case "nick": if (!string.IsNullOrEmpty(v)) Nick = v; break;
                        case "ram": int r; if (int.TryParse(v, out r)) RamGb = r; break;
                        case "dir": if (!string.IsNullOrEmpty(v)) Dir = v; break;
                        case "auth_type": if (!string.IsNullOrEmpty(v)) AuthType = v; break;
                        case "auth_token": AuthToken = v; break;
                        case "auth_uuid": AuthUuid = v; break;
                        case "license_key": LicenseKey = v; break;
                        case "url": if (!string.IsNullOrEmpty(v)) ModpackUrl = v; break;
                        case "close": CloseOnLaunch = v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                        case "download_world": DownloadWorld = v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                    }
                }
            }
            catch { }
        }

        public void Save()
        {
            var sb = new StringBuilder();
            sb.AppendLine("nick=" + Nick);
            sb.AppendLine("ram=" + RamGb);
            sb.AppendLine("url=" + ModpackUrl);
            sb.AppendLine("dir=" + Dir);
            sb.AppendLine("auth_type=" + AuthType);
            sb.AppendLine("auth_token=" + AuthToken);
            sb.AppendLine("auth_uuid=" + AuthUuid);
            sb.AppendLine("license_key=" + LicenseKey);
            sb.AppendLine("close=" + (CloseOnLaunch ? "true" : "false"));
            sb.AppendLine("download_world=" + (DownloadWorld ? "true" : "false"));

            string content = sb.ToString();
            try
            {
                File.WriteAllText(GetExeConfigPath(), content, new UTF8Encoding(false));
            }
            catch { }
            try
            {
                if (!string.IsNullOrWhiteSpace(Dir))
                {
                    Directory.CreateDirectory(Dir);
                    File.WriteAllText(Path.Combine(Dir, "tls_launcher.cfg"), content, new UTF8Encoding(false));
                }
            }
            catch { }
        }
    }

    internal class ReleaseAsset
    {
        public string Name;
        public long Size;
        public string UpdatedAt;
        public string DownloadUrl;
    }

    internal class ReleaseInfo
    {
        public string Tag;
        public List<ReleaseAsset> Assets = new List<ReleaseAsset>();
    }

    internal static class ModpackEngine
    {
        public const string GithubLatestApi = "https://api.github.com/repos/HAsh1c/the-lost-soul-modpack/releases/latest";

        public static string FindNeoForgeJson(string gameDir)
        {
            string versionsDir = Path.Combine(gameDir, "versions");
            if (!Directory.Exists(versionsDir)) return null;
            foreach (string sub in Directory.GetDirectories(versionsDir, "neoforge-*"))
            {
                string id = Path.GetFileName(sub);
                string json = Path.Combine(sub, id + ".json");
                if (File.Exists(json)) return json;
            }
            return null;
        }

        public static string FindVanillaJson(string gameDir, string vanillaId)
        {
            string p = Path.Combine(gameDir, "versions", vanillaId, vanillaId + ".json");
            return File.Exists(p) ? p : null;
        }

        public static string FindBundledJavaExe(string gameDir)
        {
            string jreDir = Path.Combine(gameDir, "jre");
            if (Directory.Exists(jreDir))
            {
                string direct = Path.Combine(jreDir, "bin", "javaw.exe");
                if (File.Exists(direct)) return direct;
                foreach (string sub in Directory.GetDirectories(jreDir))
                {
                    string candidate = Path.Combine(sub, "bin", "javaw.exe");
                    if (File.Exists(candidate)) return candidate;
                    candidate = Path.Combine(sub, "bin", "java.exe");
                    if (File.Exists(candidate)) return candidate;
                }
            }
            return null;
        }

        public static string FindJavaExe(string gameDir)
        {
            string bundled = FindBundledJavaExe(gameDir);
            if (bundled != null) return bundled;

            string javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(javaHome))
            {
                string sys = Path.Combine(javaHome, "bin", "javaw.exe");
                if (File.Exists(sys)) return sys;
            }
            return "javaw.exe";
        }

        public static void EnsureJava21(string gameDir, Action<string> log, Action<string, int> setStatus, CancellationToken ct)
        {
            if (FindBundledJavaExe(gameDir) != null)
            {
                log("Java 21 найдена в папке сборки.");
                return;
            }

            // Multiple reliable mirrors (Adoptium + Microsoft OpenJDK 21 CDN)
            string[] mirrors = new[]
            {
                "https://api.adoptium.net/v3/binary/latest/21/ga/windows/x64/jre/hotspot/normal/eclipse?project=jdk",
                "https://aka.ms/download-jdk/microsoft-jdk-21-windows-x64.zip"
            };

            string dlDir = Path.Combine(gameDir, "downloads");
            Directory.CreateDirectory(dlDir);
            string jreZip = Path.Combine(dlDir, "java21_jre.zip");
            string jreDir = Path.Combine(gameDir, "jre");
            Directory.CreateDirectory(jreDir);

            Exception lastErr = null;
            for (int m = 0; m < mirrors.Length; m++)
            {
                try
                {
                    log("Скачивание Java 21 (зеркало " + (m + 1) + "/" + mirrors.Length + ")...");
                    DownloadFileWithProgress(mirrors[m], jreZip, (rec, tot) =>
                    {
                        int pct = tot > 0 ? (int)(rec * 100 / tot) : 25;
                        setStatus(string.Format("Скачивание Java 21: {0} / {1} МБ", rec / 1048576, tot > 0 ? (tot / 1048576).ToString() : "?"), Math.Min(99, pct));
                    }, ct);

                    log("Распаковка Java 21...");
                    setStatus("Распаковка Java 21...", 95);
                    ExtractZipSmart(jreZip, jreDir, null, ct);
                    try { File.Delete(jreZip); } catch { }

                    if (FindBundledJavaExe(gameDir) != null)
                    {
                        log("Java 21 успешно установлена!");
                        return;
                    }
                    throw new Exception("В скачанном архиве не найден bin/javaw.exe");
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex)
                {
                    lastErr = ex;
                    log("Зеркало " + (m + 1) + " недоступно: " + ex.Message);
                    try { if (File.Exists(jreZip)) File.Delete(jreZip); } catch { }
                }
            }
            throw new Exception("Не удалось скачать Java 21 ни с одного зеркала: " + (lastErr != null ? lastErr.Message : "неизвестная ошибка"));
        }

        public static bool IsModpackInstalled(string gameDir, out string reason)
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir))
            {
                reason = "Папка не существует";
                return false;
            }
            string modsDir = Path.Combine(gameDir, "mods");
            if (!Directory.Exists(modsDir) || Directory.GetFiles(modsDir, "*.jar").Length == 0)
            {
                reason = "Нет модов (mods/*.jar)";
                return false;
            }
            string nfJson = FindNeoForgeJson(gameDir);
            if (nfJson == null)
            {
                reason = "Не найден профиль NeoForge (versions/neoforge-*)";
                return false;
            }
            if (FindVanillaJson(gameDir, "1.21.1") == null)
            {
                reason = "Не найден профиль Minecraft 1.21.1";
                return false;
            }
            if (!Directory.Exists(Path.Combine(gameDir, "libraries")))
            {
                reason = "Нет папки libraries";
                return false;
            }
            reason = "Готово к запуску";
            return true;
        }

        public static ReleaseInfo FetchLatestRelease()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(GithubLatestApi);
                req.UserAgent = "TheLostSoul-Launcher/2.1";
                req.Timeout = 15000;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                {
                    string raw = sr.ReadToEnd();
                    var ser = new JavaScriptSerializer();
                    ser.MaxJsonLength = int.MaxValue;
                    var obj = ser.Deserialize<Dictionary<string, object>>(raw);
                    var info = new ReleaseInfo();
                    info.Tag = obj.ContainsKey("tag_name") ? Convert.ToString(obj["tag_name"]) : "latest";
                    if (obj.ContainsKey("assets") && obj["assets"] is ArrayList)
                    {
                        foreach (Dictionary<string, object> a in (ArrayList)obj["assets"])
                        {
                            info.Assets.Add(new ReleaseAsset
                            {
                                Name = Convert.ToString(a["name"]),
                                Size = Convert.ToInt64(a["size"]),
                                UpdatedAt = Convert.ToString(a["updated_at"]),
                                DownloadUrl = Convert.ToString(a["browser_download_url"])
                            });
                        }
                    }
                    return info;
                }
            }
            catch
            {
                // Fallback when api.github.com hits 403 rate limit (60 req/hr per IP):
                // Direct github.com/releases/latest/download URLs have NO API rate limit!
                string baseDl = "https://github.com/HAsh1c/the-lost-soul-modpack/releases/latest/download/";
                var fallback = new ReleaseInfo { Tag = "latest" };
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_Modpack.zip", DownloadUrl = baseDl + "TheLostSoul_Modpack.zip", UpdatedAt = "direct" });
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_World_part1.zip", DownloadUrl = baseDl + "TheLostSoul_World_part1.zip", UpdatedAt = "direct" });
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_World_part2.zip", DownloadUrl = baseDl + "TheLostSoul_World_part2.zip", UpdatedAt = "direct" });
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_World_part3.zip", DownloadUrl = baseDl + "TheLostSoul_World_part3.zip", UpdatedAt = "direct" });
                return fallback;
            }
        }

        public static void DownloadFileWithProgress(string url, string destPath, Action<long, long> onProgress, CancellationToken ct)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            string dir = Path.GetDirectoryName(destPath);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            string partPath = destPath + ".part";

            var req = (HttpWebRequest)WebRequest.Create(url);
            req.UserAgent = "TheLostSoul-Launcher/2.1";
            req.AllowAutoRedirect = true;
            req.Timeout = 30000;
            req.ReadWriteTimeout = 30000;

            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var stream = resp.GetResponseStream())
            using (var fs = new FileStream(partPath, FileMode.Create, FileAccess.Write, FileShare.None, 131072))
            {
                long total = resp.ContentLength;
                long received = 0;
                byte[] buf = new byte[131072];
                int read;
                while ((read = stream.Read(buf, 0, buf.Length)) > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    fs.Write(buf, 0, read);
                    received += read;
                    if (onProgress != null) onProgress(received, total);
                }
            }
            if (File.Exists(destPath)) File.Delete(destPath);
            File.Move(partPath, destPath);
        }

        public static void ExtractZipSmart(string zipPath, string targetDir, Action<int, int> onProgress, CancellationToken ct)
        {
            Directory.CreateDirectory(targetDir);
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                int total = archive.Entries.Count;
                // Detect if zip wraps everything in a single top-level folder like "TheLostSoul/"
                string stripPrefix = DetectSingleWrapperFolder(archive);
                int idx = 0;
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    ct.ThrowIfCancellationRequested();
                    idx++;
                    string rel = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    if (!string.IsNullOrEmpty(stripPrefix) && rel.StartsWith(stripPrefix, StringComparison.OrdinalIgnoreCase))
                        rel = rel.Substring(stripPrefix.Length);

                    if (string.IsNullOrEmpty(rel)) continue;
                    string dest = Path.GetFullPath(Path.Combine(targetDir, rel));
                    string fullTarget = Path.GetFullPath(targetDir);
                    if (!dest.StartsWith(fullTarget, StringComparison.OrdinalIgnoreCase)) continue;

                    if (rel.EndsWith(Path.DirectorySeparatorChar.ToString()))
                    {
                        Directory.CreateDirectory(dest);
                    }
                    else
                    {
                        string parent = Path.GetDirectoryName(dest);
                        if (!string.IsNullOrEmpty(parent)) Directory.CreateDirectory(parent);
                        entry.ExtractToFile(dest, true);
                    }
                    if (onProgress != null && (idx % 15 == 0 || idx == total))
                        onProgress(idx, total);
                }
            }
        }

        private static string DetectSingleWrapperFolder(ZipArchive archive)
        {
            // If archive has a single top-level folder containing "mods/" or "versions/", strip it
            string firstTop = null;
            bool hasKnownChild = false;
            foreach (var e in archive.Entries)
            {
                string norm = e.FullName.Replace('\\', '/').TrimStart('/');
                int slash = norm.IndexOf('/');
                if (slash <= 0) return null; // root file exists -> no wrapper
                string top = norm.Substring(0, slash + 1);
                if (firstTop == null) firstTop = top;
                else if (!string.Equals(firstTop, top, StringComparison.OrdinalIgnoreCase)) return null;

                string rest = norm.Substring(slash + 1);
                if (rest.StartsWith("mods/", StringComparison.OrdinalIgnoreCase) ||
                    rest.StartsWith("versions/", StringComparison.OrdinalIgnoreCase) ||
                    rest.StartsWith("libraries/", StringComparison.OrdinalIgnoreCase))
                {
                    hasKnownChild = true;
                }
            }
            return hasKnownChild ? firstTop.Replace('/', Path.DirectorySeparatorChar) : null;
        }

        public static string OfflineUuid(string nick)
        {
            using (var md5 = MD5.Create())
            {
                byte[] hash = md5.ComputeHash(Encoding.UTF8.GetBytes("OfflinePlayer:" + nick));
                hash[6] = (byte)((hash[6] & 0x0f) | 0x30);
                hash[8] = (byte)((hash[8] & 0x3f) | 0x80);
                var sb = new StringBuilder(32);
                foreach (byte b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }

        private static bool CheckRules(Dictionary<string, object> libOrArg)
        {
            if (!libOrArg.ContainsKey("rules") || !(libOrArg["rules"] is ArrayList))
                return true;

            bool allowed = false;
            foreach (Dictionary<string, object> rule in (ArrayList)libOrArg["rules"])
            {
                string action = Convert.ToString(rule["action"]);
                bool matches = true;
                if (rule.ContainsKey("os") && rule["os"] is Dictionary<string, object>)
                {
                    var os = (Dictionary<string, object>)rule["os"];
                    if (os.ContainsKey("name") && !string.Equals(Convert.ToString(os["name"]), "windows", StringComparison.OrdinalIgnoreCase))
                        matches = false;
                    if (os.ContainsKey("arch") && string.Equals(Convert.ToString(os["arch"]), "x86", StringComparison.OrdinalIgnoreCase))
                        matches = false;
                }
                if (rule.ContainsKey("features"))
                    matches = false; // skip demo/quickplay/custom_resolution optional args

                if (matches)
                    allowed = string.Equals(action, "allow", StringComparison.OrdinalIgnoreCase);
            }
            return allowed;
        }

        private static string MavenToRelPath(string coord)
        {
            // group:artifact:version[:classifier][@ext]
            string ext = "jar";
            int at = coord.IndexOf('@');
            if (at > 0)
            {
                ext = coord.Substring(at + 1);
                coord = coord.Substring(0, at);
            }
            string[] parts = coord.Split(':');
            if (parts.Length < 3) return null;
            string group = parts[0].Replace('.', '/');
            string artifact = parts[1];
            string version = parts[2];
            string classifier = parts.Length >= 4 ? "-" + parts[3] : "";
            return string.Format("{0}/{1}/{2}/{1}-{2}{3}.{4}", group, artifact, version, classifier, ext);
        }

        private static void CollectLibraries(Dictionary<string, object> versionJson, string libDir, List<string> classpath, HashSet<string> seen)
        {
            if (!versionJson.ContainsKey("libraries") || !(versionJson["libraries"] is ArrayList)) return;
            foreach (Dictionary<string, object> lib in (ArrayList)versionJson["libraries"])
            {
                if (!CheckRules(lib)) continue;
                string relPath = null;
                if (lib.ContainsKey("downloads") && lib["downloads"] is Dictionary<string, object>)
                {
                    var dl = (Dictionary<string, object>)lib["downloads"];
                    if (dl.ContainsKey("artifact") && dl["artifact"] is Dictionary<string, object>)
                    {
                        var art = (Dictionary<string, object>)dl["artifact"];
                        if (art.ContainsKey("path")) relPath = Convert.ToString(art["path"]);
                    }
                }
                if (string.IsNullOrEmpty(relPath) && lib.ContainsKey("name"))
                    relPath = MavenToRelPath(Convert.ToString(lib["name"]));

                if (string.IsNullOrEmpty(relPath)) continue;
                string full = Path.Combine(libDir, relPath.Replace('/', Path.DirectorySeparatorChar));
                if (File.Exists(full) && seen.Add(full.ToLowerInvariant()))
                    classpath.Add(full);
            }
        }

        private static void CollectArgs(Dictionary<string, object> versionJson, string section, List<string> dest)
        {
            if (!versionJson.ContainsKey("arguments") || !(versionJson["arguments"] is Dictionary<string, object>)) return;
            var args = (Dictionary<string, object>)versionJson["arguments"];
            if (!args.ContainsKey(section) || !(args[section] is ArrayList)) return;

            foreach (object item in (ArrayList)args[section])
            {
                if (item is string)
                {
                    dest.Add((string)item);
                }
                else if (item is Dictionary<string, object>)
                {
                    var obj = (Dictionary<string, object>)item;
                    if (!CheckRules(obj)) continue;
                    if (!obj.ContainsKey("value")) continue;
                    object val = obj["value"];
                    if (val is string) dest.Add((string)val);
                    else if (val is ArrayList)
                    {
                        foreach (object sub in (ArrayList)val)
                            dest.Add(Convert.ToString(sub));
                    }
                }
            }
        }

        private static string QuoteArgFileToken(string s)
        {
            if (s == null) return "\"\"";
            // Always quote tokens containing whitespace, quotes, backslashes, or non-ASCII
            var sb = new StringBuilder();
            sb.Append('"');
            foreach (char c in s)
            {
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else sb.Append(c);
            }
            sb.Append('"');
            return sb.ToString();
        }

        public static Process LaunchMinecraft(LauncherConfig cfg, Action<string> log)
        {
            string gameDir = Path.GetFullPath(cfg.Dir);
            string nfJsonPath = FindNeoForgeJson(gameDir);
            if (nfJsonPath == null) throw new Exception("Не найден профиль NeoForge в " + gameDir);

            var ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            var nfJson = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(nfJsonPath, Encoding.UTF8));
            string versionName = Convert.ToString(nfJson["id"]);
            string inheritsFrom = nfJson.ContainsKey("inheritsFrom") ? Convert.ToString(nfJson["inheritsFrom"]) : "1.21.1";
            string mainClass = Convert.ToString(nfJson["mainClass"]);

            string vanillaJsonPath = FindVanillaJson(gameDir, inheritsFrom);
            if (vanillaJsonPath == null) throw new Exception("Не найден профиль Minecraft " + inheritsFrom);
            var vanillaJson = ser.Deserialize<Dictionary<string, object>>(File.ReadAllText(vanillaJsonPath, Encoding.UTF8));

            string assetsIndex = vanillaJson.ContainsKey("assets") ? Convert.ToString(vanillaJson["assets"]) : "17";
            string javaExe = FindJavaExe(gameDir);

            // Safe pure-ASCII runtime dir (prevents LWJGL, JNA, Voxy, authlib-injector Cyrillic crashes!)
            string safeRuntime = NativeMethods.GetSafeAsciiRuntimeDir(gameDir);
            string nativesDir = Path.Combine(safeRuntime, "natives");
            string tmpDir = Path.Combine(safeRuntime, "tmp");
            Directory.CreateDirectory(nativesDir);
            Directory.CreateDirectory(tmpDir);

            if (!NativeMethods.IsPureAscii(gameDir))
                log("Обнаружена кириллица в пути — включён безопасный ASCII runtime: " + safeRuntime);

            string libDir = Path.Combine(gameDir, "libraries");
            string assetsDir = Path.Combine(gameDir, "assets");
            string vanillaJar = Path.Combine(gameDir, "versions", inheritsFrom, inheritsFrom + ".jar");

            var classpath = new List<string>();
            var seen = new HashSet<string>();
            CollectLibraries(nfJson, libDir, classpath, seen);
            CollectLibraries(vanillaJson, libDir, classpath, seen);
            if (File.Exists(vanillaJar) && seen.Add(vanillaJar.ToLowerInvariant()))
                classpath.Add(vanillaJar);

            string cpJoined = string.Join(";", classpath);

            string uuid = (!string.IsNullOrWhiteSpace(cfg.AuthUuid) && cfg.AuthType == "ely")
                ? cfg.AuthUuid
                : OfflineUuid(cfg.Nick);
            string token = (!string.IsNullOrWhiteSpace(cfg.AuthToken) && cfg.AuthType == "ely")
                ? cfg.AuthToken
                : "0";

            var tokens = new Dictionary<string, string>
            {
                { "${auth_player_name}", cfg.Nick },
                { "${version_name}", versionName },
                { "${game_directory}", gameDir },
                { "${assets_root}", assetsDir },
                { "${assets_index_name}", assetsIndex },
                { "${auth_uuid}", uuid },
                { "${auth_access_token}", token },
                { "${user_type}", cfg.AuthType == "ely" ? "mojang" : "legacy" },
                { "${version_type}", "release" },
                { "${natives_directory}", nativesDir },
                { "${library_directory}", libDir },
                { "${classpath_separator}", ";" },
                { "${classpath}", cpJoined },
                { "${launcher_name}", "TheLostSoul" },
                { "${launcher_version}", "2.1" }
            };

            Func<string, string> expand = (s) =>
            {
                string r = s;
                foreach (var kv in tokens)
                    r = r.Replace(kv.Key, kv.Value);
                return r;
            };

            var jvmArgs = new List<string>();
            jvmArgs.Add("-Xms2G");
            jvmArgs.Add("-Xmx" + cfg.RamGb + "G");
            jvmArgs.Add("-XX:+UseG1GC");
            jvmArgs.Add("-XX:+UnlockExperimentalVMOptions");
            jvmArgs.Add("-XX:G1NewSizePercent=20");
            jvmArgs.Add("-XX:G1ReservePercent=20");
            jvmArgs.Add("-XX:MaxGCPauseMillis=50");
            jvmArgs.Add("-XX:G1HeapRegionSize=32M");
            jvmArgs.Add("-Dfile.encoding=UTF-8");
            jvmArgs.Add("-Dsun.stdout.encoding=UTF-8");
            jvmArgs.Add("-Dsun.stderr.encoding=UTF-8");
            jvmArgs.Add("-Djava.io.tmpdir=" + tmpDir);

            // Ely.by authlib-injector support (always from safe ASCII path!)
            string authlibSrc = Path.Combine(gameDir, "authlib-injector.jar");
            if (cfg.AuthType == "ely" && File.Exists(authlibSrc))
            {
                string safeAuthlib = authlibSrc;
                if (!NativeMethods.IsPureAscii(authlibSrc))
                {
                    safeAuthlib = Path.Combine(safeRuntime, "authlib-injector.jar");
                    File.Copy(authlibSrc, safeAuthlib, true);
                }
                jvmArgs.Add("-javaagent:" + safeAuthlib + "=ely.by");
            }

            CollectArgs(vanillaJson, "jvm", jvmArgs);
            CollectArgs(nfJson, "jvm", jvmArgs);

            var gameArgs = new List<string>();
            CollectArgs(vanillaJson, "game", gameArgs);
            CollectArgs(nfJson, "game", gameArgs);

            // Build JDK 21 UTF-8 @argfile inside safe ASCII runtime dir
            var allArgs = new List<string>();
            foreach (string a in jvmArgs) allArgs.Add(expand(a));
            allArgs.Add(mainClass);
            foreach (string a in gameArgs) allArgs.Add(expand(a));

            string argFilePath = Path.Combine(safeRuntime, "launch.args");
            var argSb = new StringBuilder();
            foreach (string a in allArgs)
                argSb.AppendLine(QuoteArgFileToken(a));
            File.WriteAllText(argFilePath, argSb.ToString(), new UTF8Encoding(false));

            log("Java: " + javaExe);
            log("Профиль: " + versionName + " | ОЗУ: " + cfg.RamGb + " ГБ | Папка: " + gameDir);

            var psi = new ProcessStartInfo
            {
                FileName = javaExe,
                Arguments = "@" + QuoteArgFileToken(argFilePath),
                WorkingDirectory = gameDir,
                UseShellExecute = false,
                CreateNoWindow = true
            };
            // Ensure child process TMP/TEMP also point to pure ASCII dir
            psi.EnvironmentVariables["TMP"] = tmpDir;
            psi.EnvironmentVariables["TEMP"] = tmpDir;

            return Process.Start(psi);
        }
    }

    internal class LicenseResult
    {
        public bool Ok;
        public bool Valid;
        public string Error;
        public string ExpiresInfo;
    }

    internal class ElyLoginResult
    {
        public bool Ok;
        public string Error;
        public string Username;
        public string AccessToken;
        public string Uuid;
    }

    internal static class AuthService
    {
        public const string ApiBase = "https://tls-auth.thelostsoul-auth.workers.dev";
        private static string _cachedHwid;

        public static string GetHwid()
        {
            if (!string.IsNullOrEmpty(_cachedHwid)) return _cachedHwid;
            string guid = "";
            try
            {
                using (var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                {
                    if (key != null)
                        guid = Convert.ToString(key.GetValue("MachineGuid")) ?? "";
                }
            }
            catch { }
            if (string.IsNullOrEmpty(guid)) guid = Environment.MachineName;
            string raw = guid.Trim() + "|" + Environment.MachineName;
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                var sb = new StringBuilder(32);
                for (int i = 0; i < 16; i++) sb.Append(hash[i].ToString("X2"));
                _cachedHwid = sb.ToString();
            }
            return _cachedHwid;
        }

        private static Dictionary<string, object> PostJson(string url, Dictionary<string, object> payload, out int statusCode)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
            var ser = new JavaScriptSerializer();
            byte[] bodyBytes = Encoding.UTF8.GetBytes(ser.Serialize(payload));
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "POST";
            req.ContentType = "application/json; charset=utf-8";
            req.UserAgent = "TheLostSoul-Launcher/2.4";
            req.Timeout = 15000;
            req.ContentLength = bodyBytes.Length;
            using (var s = req.GetRequestStream()) s.Write(bodyBytes, 0, bodyBytes.Length);

            string respText = "";
            statusCode = 0;
            try
            {
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    statusCode = (int)resp.StatusCode;
                    using (var sr = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
                        respText = sr.ReadToEnd();
                }
            }
            catch (WebException wex)
            {
                if (wex.Response != null)
                {
                    var hr = (HttpWebResponse)wex.Response;
                    statusCode = (int)hr.StatusCode;
                    using (var sr = new StreamReader(hr.GetResponseStream(), Encoding.UTF8))
                        respText = sr.ReadToEnd();
                }
                else
                {
                    throw new Exception("Нет связи с сервером авторизации: " + wex.Message);
                }
            }

            if (string.IsNullOrWhiteSpace(respText)) return new Dictionary<string, object>();
            return ser.Deserialize<Dictionary<string, object>>(respText) ?? new Dictionary<string, object>();
        }

        private static string GetStr(Dictionary<string, object> d, params string[] keys)
        {
            foreach (var k in keys)
                if (d.ContainsKey(k) && d[k] != null) return Convert.ToString(d[k]);
            return "";
        }

        private static bool GetBool(Dictionary<string, object> d, string k)
        {
            return d.ContainsKey(k) && d[k] != null && Convert.ToBoolean(d[k]);
        }

        public static LicenseResult CheckLicense(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return new LicenseResult { Ok = false, Valid = false, Error = "Ключ не введён" };
            try
            {
                int code;
                var d = PostJson(ApiBase + "/api/license/check", new Dictionary<string, object>
                {
                    { "key", key.Trim() },
                    { "hwid", GetHwid() }
                }, out code);
                bool ok = GetBool(d, "ok");
                bool valid = d.ContainsKey("valid") ? GetBool(d, "valid") : ok;
                string exp = GetStr(d, "expiresAt", "expires_at", "expires");
                return new LicenseResult
                {
                    Ok = ok,
                    Valid = ok && valid,
                    Error = GetStr(d, "error", "message"),
                    ExpiresInfo = string.IsNullOrEmpty(exp) ? "Активен" : exp
                };
            }
            catch (Exception ex)
            {
                return new LicenseResult { Ok = false, Valid = false, Error = ex.Message };
            }
        }

        public static LicenseResult ActivateLicense(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
                return new LicenseResult { Ok = false, Valid = false, Error = "Введите лицензионный ключ" };
            try
            {
                int code;
                var d = PostJson(ApiBase + "/api/license/activate", new Dictionary<string, object>
                {
                    { "key", key.Trim() },
                    { "hwid", GetHwid() }
                }, out code);
                bool ok = GetBool(d, "ok");
                if (ok)
                {
                    string exp = GetStr(d, "expiresAt", "expires_at", "expires");
                    return new LicenseResult { Ok = true, Valid = true, ExpiresInfo = string.IsNullOrEmpty(exp) ? "Активирован" : exp };
                }
                // Fallback: if already activated on this exact HWID, check it
                var chk = CheckLicense(key);
                if (chk.Valid) return chk;
                string err = GetStr(d, "error", "message");
                return new LicenseResult { Ok = false, Valid = false, Error = string.IsNullOrEmpty(err) ? chk.Error : err };
            }
            catch (Exception ex)
            {
                return new LicenseResult { Ok = false, Valid = false, Error = ex.Message };
            }
        }

        public static ElyLoginResult LoginElyBy(string login, string password)
        {
            if (string.IsNullOrWhiteSpace(login) || string.IsNullOrWhiteSpace(password))
                return new ElyLoginResult { Ok = false, Error = "Введите логин (ник или email) и пароль" };
            try
            {
                int code;
                var d = PostJson(ApiBase + "/api/auth/login", new Dictionary<string, object>
                {
                    { "login", login.Trim() },
                    { "username", login.Trim() },
                    { "password", password }
                }, out code);

                bool ok = GetBool(d, "ok");
                if (!ok)
                {
                    string err = GetStr(d, "error", "message");
                    return new ElyLoginResult { Ok = false, Error = string.IsNullOrEmpty(err) ? ("Ошибка входа (HTTP " + code + ")") : err };
                }

                string token = GetStr(d, "accessToken", "token", "auth_token");
                string uuid = GetStr(d, "uuid", "id", "auth_uuid");
                string user = GetStr(d, "username", "nick", "name");

                if (d.ContainsKey("selectedProfile") && d["selectedProfile"] is Dictionary<string, object>)
                {
                    var prof = (Dictionary<string, object>)d["selectedProfile"];
                    if (string.IsNullOrEmpty(user)) user = GetStr(prof, "name", "username");
                    if (string.IsNullOrEmpty(uuid)) uuid = GetStr(prof, "id", "uuid");
                }
                if (d.ContainsKey("profile") && d["profile"] is Dictionary<string, object>)
                {
                    var prof = (Dictionary<string, object>)d["profile"];
                    if (string.IsNullOrEmpty(user)) user = GetStr(prof, "name", "username");
                    if (string.IsNullOrEmpty(uuid)) uuid = GetStr(prof, "id", "uuid");
                }

                if (string.IsNullOrEmpty(token))
                    return new ElyLoginResult { Ok = false, Error = "Сервер не вернул токен доступа Ely.by" };

                return new ElyLoginResult
                {
                    Ok = true,
                    Username = string.IsNullOrEmpty(user) ? login.Trim() : user,
                    AccessToken = token,
                    Uuid = uuid.Replace("-", "")
                };
            }
            catch (Exception ex)
            {
                return new ElyLoginResult { Ok = false, Error = ex.Message };
            }
        }
    }

    internal class LicenseDialog : Form
    {
        private TextBox _txtKey;
        private Label _lblMsg;
        private TlsButton _btnActivate;
        public string ActivatedKey { get; private set; }
        public bool IsActivated { get; private set; }

        public LicenseDialog(string currentKey, string initialError)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(460, 290);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(12, 16, 23);
            ForeColor = Color.FromArgb(230, 236, 242);
            Font = new Font("Segoe UI", 9.5f);

            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { NativeMethods.ReleaseCapture(); NativeMethods.SendMessage(Handle, 0xA1, 0x2, 0); } };

            var btnClose = new TlsButton { Text = "✕", Location = new Point(416, 10), Size = new Size(32, 26), ButtonStyle = TlsButtonStyle.HeaderClose, CornerRadius = 6 };
            btnClose.Click += (s, e) => { DialogResult = DialogResult.Cancel; Close(); };
            Controls.Add(btnClose);

            Controls.Add(new Label { Text = "АКТИВАЦИЯ КЛЮЧА THE LOST SOUL", Location = new Point(22, 16), AutoSize = true, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), ForeColor = Color.FromArgb(234, 174, 102), BackColor = Color.Transparent });
            Controls.Add(new Label { Text = "Для установки и запуска сборки требуется действующий ключ доступа.", Location = new Point(22, 46), Size = new Size(416, 22), ForeColor = Color.FromArgb(164, 180, 196), Font = new Font("Segoe UI", 8.8f), BackColor = Color.Transparent });

            Controls.Add(new Label { Text = "ЛИЦЕНЗИОННЫЙ КЛЮЧ", Location = new Point(22, 78), AutoSize = true, ForeColor = Color.FromArgb(132, 148, 166), Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), BackColor = Color.Transparent });

            _txtKey = new TextBox
            {
                Text = currentKey ?? "",
                Location = new Point(30, 103),
                Width = 400,
                BackColor = Color.FromArgb(20, 26, 36),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.None,
                Font = new Font("Consolas", 11f)
            };
            Controls.Add(_txtKey);

            string hwid = AuthService.GetHwid();
            Controls.Add(new Label { Text = "HWID этого ПК: " + hwid, Location = new Point(22, 138), Size = new Size(310, 20), ForeColor = Color.FromArgb(118, 134, 152), Font = new Font("Consolas", 8f), BackColor = Color.Transparent });

            var btnCopyHwid = new TlsButton { Text = "Копировать", Location = new Point(342, 133), Size = new Size(96, 24), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 6, Font = new Font("Segoe UI", 8f) };
            btnCopyHwid.Click += (s, e) => { try { Clipboard.SetText(hwid); _lblMsg.Text = "HWID скопирован в буфер обмена"; _lblMsg.ForeColor = Color.FromArgb(132, 224, 162); } catch { } };
            Controls.Add(btnCopyHwid);

            _lblMsg = new Label
            {
                Text = string.IsNullOrEmpty(initialError) ? "Введите ключ и нажмите «Активировать»" : initialError,
                Location = new Point(22, 168),
                Size = new Size(416, 38),
                ForeColor = string.IsNullOrEmpty(initialError) ? Color.FromArgb(158, 174, 192) : Color.FromArgb(242, 128, 128),
                Font = new Font("Segoe UI", 8.8f),
                BackColor = Color.Transparent
            };
            Controls.Add(_lblMsg);

            _btnActivate = new TlsButton { Text = "АКТИВИРОВАТЬ КЛЮЧ", Location = new Point(22, 220), Size = new Size(276, 44), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 9, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            _btnActivate.Click += OnActivateClick;
            Controls.Add(_btnActivate);

            var btnGet = new TlsButton { Text = "Получить ключ", Location = new Point(308, 220), Size = new Size(130, 44), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 9, Font = new Font("Segoe UI", 9f) };
            btnGet.Click += (s, e) => { try { Process.Start(new ProcessStartInfo { FileName = "https://t.me/HAsh1c", UseShellExecute = true }); } catch { } };
            Controls.Add(btnGet);
        }

        private async void OnActivateClick(object sender, EventArgs e)
        {
            string key = _txtKey.Text.Trim();
            if (string.IsNullOrEmpty(key))
            {
                _lblMsg.Text = "Введите лицензионный ключ.";
                _lblMsg.ForeColor = Color.FromArgb(242, 128, 128);
                return;
            }
            _btnActivate.Enabled = false;
            _lblMsg.Text = "Проверка ключа на сервере...";
            _lblMsg.ForeColor = Color.FromArgb(234, 174, 102);

            var res = await Task.Run(() => AuthService.ActivateLicense(key));
            _btnActivate.Enabled = true;

            if (res.Valid)
            {
                ActivatedKey = key;
                IsActivated = true;
                DialogResult = DialogResult.OK;
                Close();
            }
            else
            {
                _lblMsg.Text = string.IsNullOrEmpty(res.Error) ? "Ключ недействителен" : res.Error;
                _lblMsg.ForeColor = Color.FromArgb(242, 128, 128);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(72, 212, 146, 76), 1f))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            var r = new Rectangle(_txtKey.Left - 8, _txtKey.Top - 5, _txtKey.Width + 16, _txtKey.Height + 10);
            using (var p = UiDraw.RoundedRect(r, 7))
            {
                using (var br = new SolidBrush(Color.FromArgb(20, 26, 36))) g.FillPath(br, p);
                using (var pen = new Pen(Color.FromArgb(55, 188, 206, 226), 1f)) g.DrawPath(pen, p);
            }
        }
    }

    internal class AccountDialog : Form
    {
        private LauncherConfig _cfg;
        private TextBox _txtElyLogin;
        private TextBox _txtElyPass;
        private TextBox _txtOfflineNick;
        private Label _lblStatus;
        private TlsButton _btnElyLogin;

        public AccountDialog(LauncherConfig cfg)
        {
            _cfg = cfg;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(460, 392);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(12, 16, 23);
            ForeColor = Color.FromArgb(230, 236, 242);
            Font = new Font("Segoe UI", 9.5f);

            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { NativeMethods.ReleaseCapture(); NativeMethods.SendMessage(Handle, 0xA1, 0x2, 0); } };

            var btnClose = new TlsButton { Text = "✕", Location = new Point(416, 10), Size = new Size(32, 26), ButtonStyle = TlsButtonStyle.HeaderClose, CornerRadius = 6 };
            btnClose.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnClose);

            Controls.Add(new Label { Text = "НАСТРОЙКИ АККАУНТА", Location = new Point(22, 16), AutoSize = true, Font = new Font("Segoe UI", 10.5f, FontStyle.Bold), ForeColor = Color.FromArgb(234, 174, 102), BackColor = Color.Transparent });

            string curMode = (_cfg.AuthType == "ely" && !string.IsNullOrWhiteSpace(_cfg.AuthToken))
                ? ("Текущий аккаунт: Ely.by • " + _cfg.Nick)
                : ("Текущий аккаунт: Оффлайн • " + _cfg.Nick);
            _lblStatus = new Label { Text = curMode, Location = new Point(22, 44), Size = new Size(416, 24), ForeColor = Color.FromArgb(132, 224, 162), Font = new Font("Segoe UI", 9f, FontStyle.Bold), BackColor = Color.Transparent };
            Controls.Add(_lblStatus);

            // Section 1: Ely.by
            Controls.Add(new Label { Text = "ВХОД ЧЕРЕЗ ELY.BY (СКИНЫ И АВТОРИЗАЦИЯ)", Location = new Point(22, 78), AutoSize = true, ForeColor = Color.FromArgb(132, 148, 166), Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), BackColor = Color.Transparent });
            Controls.Add(new Label { Text = "Логин или Email:", Location = new Point(22, 102), AutoSize = true, ForeColor = Color.FromArgb(176, 190, 204), Font = new Font("Segoe UI", 8.5f), BackColor = Color.Transparent });
            _txtElyLogin = new TextBox { Text = _cfg.AuthType == "ely" ? _cfg.Nick : "", Location = new Point(30, 126), Width = 400, BackColor = Color.FromArgb(20, 26, 36), ForeColor = Color.White, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.8f) };
            Controls.Add(_txtElyLogin);

            Controls.Add(new Label { Text = "Пароль Ely.by:", Location = new Point(22, 158), AutoSize = true, ForeColor = Color.FromArgb(176, 190, 204), Font = new Font("Segoe UI", 8.5f), BackColor = Color.Transparent });
            _txtElyPass = new TextBox { Location = new Point(30, 182), Width = 400, BackColor = Color.FromArgb(20, 26, 36), ForeColor = Color.White, BorderStyle = BorderStyle.None, UseSystemPasswordChar = true, Font = new Font("Segoe UI", 9.8f) };
            Controls.Add(_txtElyPass);

            _btnElyLogin = new TlsButton { Text = "Войти через Ely.by", Location = new Point(22, 218), Size = new Size(276, 38), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 8, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            _btnElyLogin.Click += OnElyLoginClick;
            Controls.Add(_btnElyLogin);

            var btnLogout = new TlsButton { Text = "Выйти из Ely.by", Location = new Point(308, 218), Size = new Size(130, 38), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 8, Font = new Font("Segoe UI", 8.8f) };
            btnLogout.Click += (s, e) =>
            {
                _cfg.AuthType = "offline";
                _cfg.AuthToken = "";
                _cfg.AuthUuid = "";
                _cfg.Save();
                _lblStatus.Text = "Переключено на Оффлайн • " + _cfg.Nick;
                _lblStatus.ForeColor = Color.FromArgb(234, 174, 102);
            };
            Controls.Add(btnLogout);

            // Section 2: Offline nick
            Controls.Add(new Label { Text = "ИЛИ ОФФЛАЙН-АККАУНТ (БЕЗ ПАРОЛЯ)", Location = new Point(22, 276), AutoSize = true, ForeColor = Color.FromArgb(132, 148, 166), Font = new Font("Segoe UI", 7.8f, FontStyle.Bold), BackColor = Color.Transparent });
            _txtOfflineNick = new TextBox { Text = _cfg.Nick, Location = new Point(30, 304), Width = 260, BackColor = Color.FromArgb(20, 26, 36), ForeColor = Color.White, BorderStyle = BorderStyle.None, Font = new Font("Segoe UI", 9.8f) };
            Controls.Add(_txtOfflineNick);

            var btnSaveOffline = new TlsButton { Text = "Использовать ник", Location = new Point(308, 297), Size = new Size(130, 36), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 8, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold) };
            btnSaveOffline.Click += (s, e) =>
            {
                string nick = _txtOfflineNick.Text.Trim();
                if (string.IsNullOrEmpty(nick)) nick = "Stalker";
                _cfg.Nick = nick;
                _cfg.AuthType = "offline";
                _cfg.AuthToken = "";
                _cfg.AuthUuid = "";
                _cfg.Save();
                DialogResult = DialogResult.OK;
                Close();
            };
            Controls.Add(btnSaveOffline);

            var btnDone = new TlsButton { Text = "Готово", Location = new Point(22, 346), Size = new Size(416, 32), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 7, Font = new Font("Segoe UI", 9f) };
            btnDone.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
            Controls.Add(btnDone);
        }

        private async void OnElyLoginClick(object sender, EventArgs e)
        {
            string login = _txtElyLogin.Text.Trim();
            string pass = _txtElyPass.Text;
            _btnElyLogin.Enabled = false;
            _lblStatus.Text = "Авторизация в Ely.by...";
            _lblStatus.ForeColor = Color.FromArgb(234, 174, 102);

            var res = await Task.Run(() => AuthService.LoginElyBy(login, pass));
            _btnElyLogin.Enabled = true;

            if (res.Ok)
            {
                _cfg.Nick = res.Username;
                _cfg.AuthType = "ely";
                _cfg.AuthToken = res.AccessToken;
                _cfg.AuthUuid = res.Uuid;
                _cfg.Save();
                _lblStatus.Text = "Успешный вход: Ely.by • " + res.Username;
                _lblStatus.ForeColor = Color.FromArgb(132, 224, 162);
                _txtOfflineNick.Text = res.Username;
                _txtElyPass.Text = "";
            }
            else
            {
                _lblStatus.Text = res.Error;
                _lblStatus.ForeColor = Color.FromArgb(242, 128, 128);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var pen = new Pen(Color.FromArgb(72, 212, 146, 76), 1f))
                g.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
            foreach (var tb in new[] { _txtElyLogin, _txtElyPass, _txtOfflineNick })
            {
                var r = new Rectangle(tb.Left - 8, tb.Top - 5, tb.Width + 16, tb.Height + 10);
                using (var p = UiDraw.RoundedRect(r, 7))
                {
                    using (var br = new SolidBrush(Color.FromArgb(20, 26, 36))) g.FillPath(br, p);
                    using (var pen = new Pen(Color.FromArgb(50, 188, 206, 226), 1f)) g.DrawPath(pen, p);
                }
            }
        }
    }

    internal static class UiDraw
    {
        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            var path = new GraphicsPath();
            int d = radius * 2;
            if (d <= 0)
            {
                path.AddRectangle(r);
                return path;
            }
            path.AddArc(r.X, r.Y, d, d, 180, 90);
            path.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            path.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            path.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Image LoadEmbeddedImage(string resName)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName))
                {
                    if (s == null) return null;
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        ms.Position = 0;
                        return Image.FromStream(ms);
                    }
                }
            }
            catch { return null; }
        }
    }

    internal enum TlsButtonStyle { Amber, Emerald, Danger, Ghost, HeaderGhost, HeaderClose }

    internal class TlsButton : Control
    {
        public TlsButtonStyle ButtonStyle { get; set; }
        public int CornerRadius { get; set; }
        private bool _hover;
        private bool _down;

        public TlsButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            CornerRadius = 9;
            ButtonStyle = TlsButtonStyle.Ghost;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var path = UiDraw.RoundedRect(r, CornerRadius))
            {
                Color cTop, cBot, border, fg;
                if (!Enabled)
                {
                    cTop = Color.FromArgb(140, 26, 32, 42);
                    cBot = Color.FromArgb(140, 20, 25, 34);
                    border = Color.FromArgb(40, 180, 198, 220);
                    fg = Color.FromArgb(110, 125, 142);
                }
                else if (ButtonStyle == TlsButtonStyle.Amber)
                {
                    cTop = _down ? Color.FromArgb(196, 126, 52) : (_hover ? Color.FromArgb(236, 170, 96) : Color.FromArgb(222, 154, 82));
                    cBot = _down ? Color.FromArgb(164, 100, 38) : (_hover ? Color.FromArgb(204, 134, 62) : Color.FromArgb(186, 118, 48));
                    border = Color.FromArgb(160, 255, 222, 180);
                    fg = Color.FromArgb(14, 16, 20);
                }
                else if (ButtonStyle == TlsButtonStyle.Emerald)
                {
                    cTop = _down ? Color.FromArgb(46, 132, 86) : (_hover ? Color.FromArgb(66, 174, 114) : Color.FromArgb(52, 152, 98));
                    cBot = _down ? Color.FromArgb(34, 104, 66) : (_hover ? Color.FromArgb(46, 144, 92) : Color.FromArgb(36, 122, 76));
                    border = Color.FromArgb(120, 150, 240, 190);
                    fg = Color.FromArgb(245, 252, 248);
                }
                else if (ButtonStyle == TlsButtonStyle.Danger)
                {
                    cTop = _hover ? Color.FromArgb(196, 68, 68) : Color.FromArgb(172, 54, 54);
                    cBot = _hover ? Color.FromArgb(158, 44, 44) : Color.FromArgb(136, 38, 38);
                    border = Color.FromArgb(110, 255, 170, 170);
                    fg = Color.White;
                }
                else if (ButtonStyle == TlsButtonStyle.HeaderClose)
                {
                    cTop = _hover ? Color.FromArgb(200, 190, 52, 52) : Color.FromArgb(0, 0, 0, 0);
                    cBot = cTop;
                    border = Color.Transparent;
                    fg = _hover ? Color.White : Color.FromArgb(175, 188, 202);
                }
                else if (ButtonStyle == TlsButtonStyle.HeaderGhost)
                {
                    cTop = _hover ? Color.FromArgb(170, 32, 42, 56) : Color.FromArgb(90, 18, 24, 34);
                    cBot = cTop;
                    border = _hover ? Color.FromArgb(130, 212, 146, 76) : Color.FromArgb(38, 188, 206, 226);
                    fg = _hover ? Color.FromArgb(236, 202, 156) : Color.FromArgb(182, 194, 208);
                }
                else
                {
                    cTop = _down ? Color.FromArgb(230, 22, 28, 38) : (_hover ? Color.FromArgb(235, 34, 43, 56) : Color.FromArgb(215, 22, 29, 39));
                    cBot = _down ? Color.FromArgb(230, 18, 23, 32) : (_hover ? Color.FromArgb(235, 26, 34, 46) : Color.FromArgb(215, 17, 23, 32));
                    border = _hover ? Color.FromArgb(145, 212, 146, 76) : Color.FromArgb(46, 188, 206, 226);
                    fg = _hover ? Color.White : Color.FromArgb(218, 226, 235);
                }

                if (cTop.A > 0)
                {
                    using (var br = new LinearGradientBrush(r, cTop, cBot, LinearGradientMode.Vertical))
                        g.FillPath(br, path);
                }
                if (border.A > 0)
                {
                    using (var pen = new Pen(border, 1f))
                        g.DrawPath(pen, path);
                }

                TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), fg,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            }
        }
    }

    internal class TlsProgressBar : Control
    {
        private int _value;
        public int Value
        {
            get { return _value; }
            set { int v = Math.Max(0, Math.Min(100, value)); if (_value != v) { _value = v; Invalidate(); } }
        }

        public TlsProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            int rad = Math.Max(2, Height / 2);

            using (var track = UiDraw.RoundedRect(r, rad))
            {
                using (var bg = new SolidBrush(Color.FromArgb(210, 18, 24, 34)))
                    g.FillPath(bg, track);
                using (var pen = new Pen(Color.FromArgb(40, 188, 206, 226), 1f))
                    g.DrawPath(pen, track);
            }

            if (_value > 0)
            {
                int fw = Math.Max(Height, (int)((Width - 1) * (_value / 100.0)));
                var fr = new Rectangle(0, 0, Math.Min(Width - 1, fw), Height - 1);
                using (var fillPath = UiDraw.RoundedRect(fr, rad))
                using (var br = new LinearGradientBrush(fr, Color.FromArgb(196, 124, 52), Color.FromArgb(242, 182, 108), LinearGradientMode.Horizontal))
                {
                    g.FillPath(br, fillPath);
                }
            }
        }
    }

    internal class TlsRamSlider : Control
    {
        public int Minimum { get; set; }
        public int Maximum { get; set; }
        private int _value = 8;
        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(Minimum, Math.Min(Maximum, value));
                if (_value != v)
                {
                    _value = v;
                    Invalidate();
                    if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
                }
            }
        }
        public event EventHandler ValueChanged;
        private bool _dragging;

        public TlsRamSlider()
        {
            Minimum = 4;
            Maximum = 24;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        private void UpdateFromX(int x)
        {
            int pad = 9;
            int usable = Math.Max(1, Width - pad * 2);
            double ratio = Math.Max(0.0, Math.Min(1.0, (x - pad) / (double)usable));
            Value = Minimum + (int)Math.Round(ratio * (Maximum - Minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _dragging = true; UpdateFromX(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_dragging) UpdateFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _dragging = false; base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = 9;
            int cy = Height / 2;
            int trackH = 6;
            var trackRect = new Rectangle(pad, cy - trackH / 2, Width - pad * 2, trackH);

            using (var p = UiDraw.RoundedRect(trackRect, 3))
            using (var br = new SolidBrush(Color.FromArgb(220, 26, 33, 44)))
                g.FillPath(br, p);

            double ratio = (Maximum > Minimum) ? (_value - Minimum) / (double)(Maximum - Minimum) : 0;
            int thumbX = pad + (int)Math.Round(ratio * (Width - pad * 2));

            if (thumbX > pad + 2)
            {
                var fillRect = new Rectangle(pad, cy - trackH / 2, thumbX - pad, trackH);
                using (var p = UiDraw.RoundedRect(fillRect, 3))
                using (var br = new LinearGradientBrush(fillRect, Color.FromArgb(186, 118, 48), Color.FromArgb(236, 174, 98), LinearGradientMode.Horizontal))
                    g.FillPath(br, p);
            }

            var thumbRect = new Rectangle(thumbX - 7, cy - 7, 14, 14);
            using (var br = new SolidBrush(Color.FromArgb(242, 186, 118)))
                g.FillEllipse(br, thumbRect);
            using (var pen = new Pen(Color.FromArgb(18, 22, 30), 2f))
                g.DrawEllipse(pen, thumbRect);
        }
    }

    internal class MainForm : Form
    {
        private const int BaseHeight = 560;
        private const int ExpandedHeight = 704;

        private LauncherConfig _cfg;
        private Image _bgImage;
        private Image _logoImage;
        private Image _iconImage;

        private TextBox _txtDir;
        private Label _lblAccountVal;
        private TlsButton _btnAccount;
        private TlsButton _btnKey;
        private TlsRamSlider _trkRam;
        private Label _lblRamVal;
        private CheckBox _chkWorld;
        private CheckBox _chkClose;
        private TlsButton _btnBrowse;
        private TlsButton _btnOpenDir;
        private TlsButton _btnMain;
        private TlsButton _btnReinstall;
        private TlsButton _btnLogs;
        private Label _lblHeroBadge;
        private Label _lblStatus;
        private TlsProgressBar _progress;
        private TextBox _txtLog;

        private int _totalRamGb = 16;
        private bool _isBusy = false;
        private bool _isInstalled = false;
        private bool _licenseValid = false;
        private string _licenseMessage = "Проверка ключа...";
        private bool _logsVisible = false;
        private CancellationTokenSource _cts;

        public MainForm()
        {
            _totalRamGb = NativeMethods.GetTotalRamGb();
            _cfg = LauncherConfig.Load();
            _bgImage = UiDraw.LoadEmbeddedImage("TLS.bg.jpg");
            _logoImage = UiDraw.LoadEmbeddedImage("TLS.logo.png");
            _iconImage = UiDraw.LoadEmbeddedImage("TLS.icon.png");
            InitUi();
            RefreshInstallState();
            Shown += async (s, e) => await VerifyLicenseStartupAsync();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_bgImage != null) _bgImage.Dispose();
                if (_logoImage != null) _logoImage.Dispose();
                if (_iconImage != null) _iconImage.Dispose();
            }
            base.Dispose(disposing);
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, 0xA1, 0x2, 0);
            }
        }

        private void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
            catch (Exception ex) { Log("Не удалось открыть ссылку: " + ex.Message); }
        }

        private void InitUi()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Text = "The Lost Soul — SoulBlock Studio";
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(920, BaseHeight);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(8, 11, 16);
            ForeColor = Color.FromArgb(230, 236, 242);
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            MouseDown += DragWindow;

            // Top bar quick links + window controls
            int rx = 920 - 12;
            var btnClose = new TlsButton { Text = "✕", Size = new Size(34, 28), Location = new Point(rx - 34, 8), ButtonStyle = TlsButtonStyle.HeaderClose, CornerRadius = 6, Font = new Font("Segoe UI", 9.5f) };
            btnClose.Click += (s, e) => Close();
            Controls.Add(btnClose);
            rx -= 38;

            var btnMin = new TlsButton { Text = "—", Size = new Size(34, 28), Location = new Point(rx - 34, 8), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 6, Font = new Font("Segoe UI", 9f) };
            btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
            Controls.Add(btnMin);
            rx -= 44;

            _btnLogs = new TlsButton { Text = "Логи", Size = new Size(64, 28), Location = new Point(rx - 64, 8), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 6, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            _btnLogs.Click += (s, e) =>
            {
                _logsVisible = !_logsVisible;
                Height = _logsVisible ? ExpandedHeight : BaseHeight;
                _txtLog.Visible = _logsVisible;
                _btnLogs.Text = _logsVisible ? "Скрыть" : "Логи";
                Invalidate();
            };
            Controls.Add(_btnLogs);
            rx -= 72;

            var btnDiscord = new TlsButton { Text = "Discord", Size = new Size(72, 28), Location = new Point(rx - 72, 8), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 6, Font = new Font("Segoe UI", 8.5f) };
            btnDiscord.Click += (s, e) => OpenUrl("https://discord.gg/2VVnWUjtnh");
            Controls.Add(btnDiscord);
            rx -= 78;

            var btnTg = new TlsButton { Text = "ТГК", Size = new Size(56, 28), Location = new Point(rx - 56, 8), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 6, Font = new Font("Segoe UI", 8.5f) };
            btnTg.Click += (s, e) => OpenUrl("https://t.me/The_Lost_Sou1");
            Controls.Add(btnTg);
            rx -= 62;

            var btnSite = new TlsButton { Text = "Сайт", Size = new Size(56, 28), Location = new Point(rx - 56, 8), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 6, Font = new Font("Segoe UI", 8.5f) };
            btnSite.Click += (s, e) => OpenUrl("https://hash1c.github.io/the-lost-soul-modpack/");
            Controls.Add(btnSite);
            rx -= 62;

            _btnKey = new TlsButton { Text = "Ключ", Size = new Size(64, 28), Location = new Point(rx - 64, 8), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 6, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            _btnKey.Click += (s, e) => OpenLicenseDialog();
            Controls.Add(_btnKey);

            // Hero status badge under logo
            _lblHeroBadge = new Label
            {
                Text = "Проверка ключа и состояния сборки...",
                Location = new Point(160, 186),
                Size = new Size(600, 24),
                TextAlign = ContentAlignment.MiddleCenter,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(200, 214, 228),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            _lblHeroBadge.MouseDown += DragWindow;
            Controls.Add(_lblHeroBadge);

            // Control Deck coordinates (deck box painted at x=28, y=224, w=864, h=312)
            int x0 = 52;
            int y = 244;

            // Row 1: Install directory
            Controls.Add(MakeLabel("ПАПКА СБОРКИ (ЛЮБОЙ ДИСК И КИРИЛЛИЦА)", x0, y));
            y += 22;
            _txtDir = MakeTextBox(_cfg.Dir, x0, y + 3, 622);
            _txtDir.TextChanged += (s, e) => { _cfg.Dir = _txtDir.Text.Trim(); RefreshInstallState(); };
            Controls.Add(_txtDir);

            _btnBrowse = new TlsButton { Text = "Обзор...", Location = new Point(x0 + 634, y), Size = new Size(92, 30), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 9f) };
            _btnBrowse.Click += OnBrowseClick;
            Controls.Add(_btnBrowse);

            _btnOpenDir = new TlsButton { Text = "Папка", Location = new Point(x0 + 734, y), Size = new Size(82, 30), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 9f) };
            _btnOpenDir.Click += (s, e) =>
            {
                try
                {
                    if (!Directory.Exists(_cfg.Dir)) Directory.CreateDirectory(_cfg.Dir);
                    Process.Start("explorer.exe", _cfg.Dir);
                }
                catch (Exception ex) { Log("Не удалось открыть папку: " + ex.Message); }
            };
            Controls.Add(_btnOpenDir);

            y += 44;

            // Row 2: Account settings + Real PC RAM slider
            Controls.Add(MakeLabel("АККАУНТ (ELY.BY / ОФФЛАЙН)", x0, y));
            Controls.Add(MakeLabel("ОПЕРАТИВНАЯ ПАМЯТЬ (ПК: " + _totalRamGb + " ГБ)", x0 + 444, y));

            int minRam = _totalRamGb <= 4 ? 2 : 4;
            int maxRam = Math.Max(minRam, _totalRamGb - 2);
            int curRam = Math.Max(minRam, Math.Min(maxRam, _cfg.RamGb));
            _cfg.RamGb = curRam;

            _lblRamVal = new Label
            {
                Text = curRam + " ГБ / " + _totalRamGb + " ГБ",
                Location = new Point(x0 + 686, y - 1),
                Size = new Size(130, 20),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(234, 174, 102),
                Font = new Font("Segoe UI", 9.2f, FontStyle.Bold)
            };
            Controls.Add(_lblRamVal);

            y += 22;
            _lblAccountVal = new Label
            {
                Location = new Point(x0 + 10, y + 4),
                Size = new Size(256, 22),
                BackColor = Color.FromArgb(18, 24, 34),
                ForeColor = Color.FromArgb(234, 240, 246),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                TextAlign = ContentAlignment.MiddleLeft
            };
            Controls.Add(_lblAccountVal);

            _btnAccount = new TlsButton
            {
                Text = "Настроить аккаунт",
                Location = new Point(x0 + 278, y),
                Size = new Size(146, 30),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 7,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            _btnAccount.Click += (s, e) => OpenAccountDialog();
            Controls.Add(_btnAccount);

            _trkRam = new TlsRamSlider
            {
                Location = new Point(x0 + 444, y + 2),
                Size = new Size(372, 26),
                Minimum = minRam,
                Maximum = maxRam,
                Value = curRam
            };
            _trkRam.ValueChanged += (s, e) => { _lblRamVal.Text = _trkRam.Value + " ГБ / " + _totalRamGb + " ГБ"; };
            Controls.Add(_trkRam);

            RefreshAccountLabel();

            y += 42;

            // Row 3: Options
            _chkWorld = new CheckBox
            {
                Text = "Скачать авторскую карту (World part 1–3, ~4 ГБ) при установке",
                Checked = _cfg.DownloadWorld,
                Location = new Point(x0, y),
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(174, 188, 202),
                Font = new Font("Segoe UI", 9f)
            };
            Controls.Add(_chkWorld);

            _chkClose = new CheckBox
            {
                Text = "Закрывать лаунчер после запуска",
                Checked = _cfg.CloseOnLaunch,
                Location = new Point(x0 + 558, y),
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(174, 188, 202),
                Font = new Font("Segoe UI", 9f)
            };
            Controls.Add(_chkClose);

            y += 34;

            // Row 4: Status + Custom Progress
            _lblStatus = new Label
            {
                Text = "Готов к работе",
                Location = new Point(x0, y),
                Size = new Size(816, 20),
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(164, 180, 196),
                Font = new Font("Segoe UI", 8.8f)
            };
            Controls.Add(_lblStatus);

            y += 24;
            _progress = new TlsProgressBar
            {
                Location = new Point(x0, y),
                Size = new Size(816, 9),
                Value = 0
            };
            Controls.Add(_progress);

            y += 22;

            // Row 5: Main Action Buttons
            _btnMain = new TlsButton
            {
                Text = "ИГРАТЬ",
                Location = new Point(x0, y),
                Size = new Size(588, 48),
                ButtonStyle = TlsButtonStyle.Amber,
                CornerRadius = 10,
                Font = new Font("Segoe UI", 12f, FontStyle.Bold)
            };
            _btnMain.Click += OnMainButtonClick;
            Controls.Add(_btnMain);

            _btnReinstall = new TlsButton
            {
                Text = "Обновить сборку",
                Location = new Point(x0 + 602, y),
                Size = new Size(214, 48),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 10,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold)
            };
            _btnReinstall.Click += OnReinstallClick;
            Controls.Add(_btnReinstall);

            // Hidden Collapsible Log Box (revealed via "Логи" button)
            _txtLog = new TextBox
            {
                Location = new Point(28, 554),
                Size = new Size(864, 132),
                Multiline = true,
                ReadOnly = true,
                Visible = false,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(10, 14, 20),
                ForeColor = Color.FromArgb(168, 184, 200),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f)
            };
            Controls.Add(_txtLog);

            Log("The Lost Soul Launcher v2.3 (SoulBlock Studio) готов к работе.");
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // 1. Background artwork
            if (_bgImage != null)
            {
                g.DrawImage(_bgImage, new Rectangle(0, 0, Width, BaseHeight));
            }
            if (Height > BaseHeight)
            {
                using (var br = new SolidBrush(Color.FromArgb(8, 11, 16)))
                    g.FillRectangle(br, 0, BaseHeight, Width, Height - BaseHeight);
            }

            // 2. Smooth atmospheric gradient fade over hero -> obsidian bottom
            using (var grad = new LinearGradientBrush(new Rectangle(0, 0, Width, BaseHeight),
                Color.FromArgb(120, 7, 10, 15), Color.FromArgb(245, 8, 11, 16), LinearGradientMode.Vertical))
            {
                var blend = new ColorBlend(4)
                {
                    Colors = new[] { Color.FromArgb(135, 7, 10, 15), Color.FromArgb(55, 7, 10, 15), Color.FromArgb(205, 8, 11, 16), Color.FromArgb(250, 8, 11, 16) },
                    Positions = new[] { 0f, 0.28f, 0.62f, 1f }
                };
                grad.InterpolationColors = blend;
                g.FillRectangle(grad, 0, 0, Width, BaseHeight);
            }

            // 3. Top bar strip
            using (var topBr = new SolidBrush(Color.FromArgb(165, 8, 11, 16)))
                g.FillRectangle(topBr, 0, 0, Width, 44);
            using (var linePen = new Pen(Color.FromArgb(30, 188, 206, 226), 1f))
                g.DrawLine(linePen, 0, 44, Width, 44);

            // Top-left icon & brand
            if (_iconImage != null)
                g.DrawImage(_iconImage, new Rectangle(16, 10, 24, 24));
            using (var fBrand = new Font("Segoe UI", 9.5f, FontStyle.Bold))
            using (var fVer = new Font("Segoe UI", 8.5f))
            {
                g.DrawString("THE LOST SOUL", fBrand, Brushes.WhiteSmoke, 48, 13);
                using (var dimBr = new SolidBrush(Color.FromArgb(140, 158, 176)))
                    g.DrawString("•  SoulBlock Studio  •  v2.4", fVer, dimBr, 158, 14);
            }

            // 4. Centered official logo in Hero
            if (_logoImage != null)
            {
                int lx = (Width - _logoImage.Width) / 2;
                int ly = 64;
                g.DrawImage(_logoImage, lx, ly, _logoImage.Width, _logoImage.Height);
            }

            // 5. Frosted obsidian Control Deck card
            var deckRect = new Rectangle(28, 224, Width - 56, 314);
            using (var deckPath = UiDraw.RoundedRect(deckRect, 14))
            {
                using (var deckBr = new SolidBrush(Color.FromArgb(228, 12, 16, 23)))
                    g.FillPath(deckBr, deckPath);
                using (var deckPen = new Pen(Color.FromArgb(38, 188, 206, 226), 1f))
                    g.DrawPath(deckPen, deckPath);
            }

            // Subtle input frames around TextBox & Account box
            DrawControlFrame(g, _txtDir);
            DrawControlFrame(g, _lblAccountVal);

            // Outer 1px window border
            using (var borderPen = new Pen(Color.FromArgb(52, 188, 206, 226), 1f))
                g.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
        }

        private void DrawControlFrame(Graphics g, Control ctrl)
        {
            if (ctrl == null) return;
            var r = new Rectangle(ctrl.Left - 8, ctrl.Top - 5, ctrl.Width + 16, ctrl.Height + 10);
            using (var path = UiDraw.RoundedRect(r, 7))
            {
                using (var br = new SolidBrush(Color.FromArgb(235, 18, 24, 34)))
                    g.FillPath(br, path);
                using (var pen = new Pen(Color.FromArgb(46, 188, 206, 226), 1f))
                    g.DrawPath(pen, path);
            }
        }

        private Label MakeLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(132, 148, 166),
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold)
            };
        }

        private TextBox MakeTextBox(string text, int x, int y, int width)
        {
            return new TextBox
            {
                Text = text,
                Location = new Point(x + 8, y),
                Width = width - 16,
                BackColor = Color.FromArgb(18, 24, 34),
                ForeColor = Color.FromArgb(236, 242, 248),
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.8f)
            };
        }

        private void Log(string msg)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string>(Log), msg);
                return;
            }
            _txtLog.AppendText("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg + Environment.NewLine);
        }

        private void SetStatus(string text, int pct)
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action<string, int>(SetStatus), text, pct);
                return;
            }
            _lblStatus.Text = text;
            if (pct >= 0 && pct <= 100) _progress.Value = pct;
        }

        private void RefreshAccountLabel()
        {
            if (_lblAccountVal == null) return;
            bool isEly = _cfg.AuthType == "ely" && !string.IsNullOrWhiteSpace(_cfg.AuthToken);
            _lblAccountVal.Text = (isEly ? "Ely.by  •  " : "Оффлайн  •  ") + _cfg.Nick;
            _lblAccountVal.ForeColor = isEly ? Color.FromArgb(132, 224, 162) : Color.FromArgb(228, 234, 242);
        }

        private void OpenAccountDialog()
        {
            using (var dlg = new AccountDialog(_cfg))
            {
                dlg.ShowDialog(this);
            }
            RefreshAccountLabel();
            Log("Аккаунт: " + _lblAccountVal.Text);
        }

        private bool OpenLicenseDialog()
        {
            using (var dlg = new LicenseDialog(_cfg.LicenseKey, _licenseValid ? "" : _licenseMessage))
            {
                if (dlg.ShowDialog(this) == DialogResult.OK && dlg.IsActivated)
                {
                    _cfg.LicenseKey = dlg.ActivatedKey;
                    _cfg.Save();
                    _licenseValid = true;
                    _licenseMessage = "Ключ активен";
                    Log("Лицензионный ключ успешно активирован!");
                    RefreshInstallState();
                    return true;
                }
            }
            return _licenseValid;
        }

        private async Task VerifyLicenseStartupAsync()
        {
            Log("Обнаружено ОЗУ ПК: " + _totalRamGb + " ГБ (выделено: " + _cfg.RamGb + " ГБ)");
            Log("HWID: " + AuthService.GetHwid());
            if (string.IsNullOrWhiteSpace(_cfg.LicenseKey))
            {
                _licenseValid = false;
                _licenseMessage = "Ключ не активирован";
                RefreshInstallState();
                return;
            }
            Log("Проверка лицензионного ключа на сервере...");
            var res = await Task.Run(() => AuthService.CheckLicense(_cfg.LicenseKey));
            _licenseValid = res.Valid;
            _licenseMessage = res.Valid ? "Ключ активен" : (string.IsNullOrEmpty(res.Error) ? "Ключ недействителен" : res.Error);
            Log("Статус ключа: " + _licenseMessage);
            RefreshInstallState();
        }

        private async Task<bool> EnsureLicenseValidAsync()
        {
            if (_licenseValid && !string.IsNullOrWhiteSpace(_cfg.LicenseKey))
            {
                // Live re-check before launching/installing
                SetStatus("Проверка лицензионного ключа...", 5);
                var res = await Task.Run(() => AuthService.CheckLicense(_cfg.LicenseKey));
                if (res.Valid)
                {
                    _licenseValid = true;
                    _licenseMessage = "Ключ активен";
                    return true;
                }
                _licenseValid = false;
                _licenseMessage = string.IsNullOrEmpty(res.Error) ? "Ключ недействителен" : res.Error;
                RefreshInstallState();
            }
            return OpenLicenseDialog();
        }

        private void SyncConfigFromUi()
        {
            _cfg.Dir = _txtDir.Text.Trim();
            _cfg.RamGb = _trkRam.Value;
            _cfg.DownloadWorld = _chkWorld.Checked;
            _cfg.CloseOnLaunch = _chkClose.Checked;
            _cfg.Save();
        }

        private void RefreshInstallState()
        {
            if (InvokeRequired)
            {
                BeginInvoke(new Action(RefreshInstallState));
                return;
            }
            if (_isBusy) return;

            string reason;
            _isInstalled = ModpackEngine.IsModpackInstalled(_cfg.Dir, out reason);

            if (!_licenseValid)
            {
                _btnMain.Text = "АКТИВИРОВАТЬ КЛЮЧ";
                _btnMain.ButtonStyle = TlsButtonStyle.Amber;
                _lblHeroBadge.Text = "●  Требуется ключ доступа (" + _licenseMessage + ")";
                _lblHeroBadge.ForeColor = Color.FromArgb(242, 134, 126);
                _lblStatus.Text = "Для запуска и установки введите действующий ключ (кнопка «Ключ»)";
                _lblStatus.ForeColor = Color.FromArgb(238, 174, 108);
                _btnReinstall.Enabled = false;
            }
            else if (_isInstalled)
            {
                _btnMain.Text = "ИГРАТЬ";
                _btnMain.ButtonStyle = TlsButtonStyle.Amber;
                _lblHeroBadge.Text = "●  Ключ активен  •  Сборка готова к запуску";
                _lblHeroBadge.ForeColor = Color.FromArgb(132, 224, 162);
                _lblStatus.Text = "Готово к запуску • Minecraft 1.21.1 NeoForge • ОЗУ ПК: " + _totalRamGb + " ГБ";
                _lblStatus.ForeColor = Color.FromArgb(152, 174, 194);
                _btnReinstall.Enabled = true;
            }
            else
            {
                _btnMain.Text = "УСТАНОВИТЬ СБОРКУ";
                _btnMain.ButtonStyle = TlsButtonStyle.Amber;
                _lblHeroBadge.Text = "●  Ключ активен  •  Требуется установка сборки";
                _lblHeroBadge.ForeColor = Color.FromArgb(238, 178, 102);
                _lblStatus.Text = "Не установлено: " + reason;
                _lblStatus.ForeColor = Color.FromArgb(228, 174, 104);
                _btnReinstall.Enabled = false;
            }
            _btnMain.Enabled = true;
            _btnBrowse.Enabled = true;
            _txtDir.Enabled = true;
            _btnMain.Invalidate();
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Выберите папку для установки The Lost Soul (поддерживается любой диск C/D/E/F и кириллица)";
                if (Directory.Exists(_txtDir.Text.Trim()))
                    dlg.SelectedPath = _txtDir.Text.Trim();
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    _txtDir.Text = dlg.SelectedPath;
                    SyncConfigFromUi();
                    RefreshInstallState();
                    Log("Выбрана папка: " + _cfg.Dir);
                }
            }
        }

        private async void OnMainButtonClick(object sender, EventArgs e)
        {
            if (_isBusy)
            {
                if (_cts != null) _cts.Cancel();
                return;
            }
            SyncConfigFromUi();

            if (!await EnsureLicenseValidAsync())
                return;

            string reason;
            _isInstalled = ModpackEngine.IsModpackInstalled(_cfg.Dir, out reason);
            if (_isInstalled)
            {
                LaunchGame();
            }
            else
            {
                await RunInstallAsync();
            }
        }

        private async void OnReinstallClick(object sender, EventArgs e)
        {
            if (_isBusy) return;
            SyncConfigFromUi();
            if (!await EnsureLicenseValidAsync())
                return;
            var res = MessageBox.Show(
                "Скачать и установить последнюю версию сборки с GitHub в папку:\n" + _cfg.Dir + "?",
                "Обновление сборки", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res == DialogResult.Yes)
                await RunInstallAsync();
        }

        private async void LaunchGame()
        {
            try
            {
                _btnMain.Enabled = false;
                if (ModpackEngine.FindBundledJavaExe(_cfg.Dir) == null)
                {
                    _isBusy = true;
                    _cts = new CancellationTokenSource();
                    var ct = _cts.Token;
                    try
                    {
                        await Task.Run(() => ModpackEngine.EnsureJava21(_cfg.Dir, Log, SetStatus, ct), ct);
                    }
                    finally
                    {
                        _isBusy = false;
                        if (_cts != null) { _cts.Dispose(); _cts = null; }
                    }
                }
                SetStatus("Запуск Minecraft 1.21.1 NeoForge...", 100);
                Log("Запуск игры...");
                Process proc = ModpackEngine.LaunchMinecraft(_cfg, Log);
                if (proc != null)
                {
                    Log("Игра запущена (PID " + proc.Id + ").");
                    SetStatus("Игра запущена (PID " + proc.Id + ")", 100);
                    if (_cfg.CloseOnLaunch)
                    {
                        Close();
                        return;
                    }
                }
            }
            catch (Exception ex)
            {
                Log("ОШИБКА ЗАПУСКА: " + ex.Message);
                MessageBox.Show("Не удалось запустить игру:\n" + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                RefreshInstallState();
            }
        }

        private async Task RunInstallAsync()
        {
            _isBusy = true;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _btnMain.Text = "ОТМЕНИТЬ";
            _btnMain.ButtonStyle = TlsButtonStyle.Danger;
            _btnMain.Invalidate();
            _btnReinstall.Enabled = false;
            _btnBrowse.Enabled = false;
            _txtDir.Enabled = false;

            string dir = _cfg.Dir;
            bool dlWorld = _cfg.DownloadWorld;

            try
            {
                await Task.Run(() =>
                {
                    Directory.CreateDirectory(dir);
                    string dlDir = Path.Combine(dir, "downloads");
                    Directory.CreateDirectory(dlDir);

                    SetStatus("Получение информации о релизе с GitHub...", 2);
                    Log("Запрос последнего релиза HAsh1c/the-lost-soul-modpack...");
                    ReleaseInfo rel = ModpackEngine.FetchLatestRelease();
                    Log("Найден релиз: " + rel.Tag + " (файлов: " + rel.Assets.Count + ")");

                    ReleaseAsset modpack = null;
                    var worldParts = new List<ReleaseAsset>();
                    foreach (var a in rel.Assets)
                    {
                        if (a.Name.Equals("TheLostSoul_Modpack.zip", StringComparison.OrdinalIgnoreCase))
                            modpack = a;
                        else if (a.Name.StartsWith("TheLostSoul_World_part", StringComparison.OrdinalIgnoreCase) && a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase))
                            worldParts.Add(a);
                    }
                    worldParts.Sort((x, y) => string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));

                    if (modpack == null)
                        throw new Exception("В релизе не найден TheLostSoul_Modpack.zip");

                    string mpZip = Path.Combine(dlDir, modpack.Name);
                    Log("Скачивание " + modpack.Name + " (" + (modpack.Size / 1048576) + " МБ)...");
                    ModpackEngine.DownloadFileWithProgress(modpack.DownloadUrl, mpZip, (rec, tot) =>
                    {
                        int pct = tot > 0 ? (int)(rec * 60 / tot) : 10;
                        SetStatus(string.Format("Скачивание сборки: {0} / {1} МБ", rec / 1048576, tot / 1048576), pct);
                    }, ct);

                    Log("Распаковка " + modpack.Name + " в " + dir + "...");
                    ModpackEngine.ExtractZipSmart(mpZip, dir, (cur, tot) =>
                    {
                        int pct = 60 + (tot > 0 ? (int)(cur * 25 / tot) : 0);
                        SetStatus(string.Format("Распаковка сборки: {0} / {1} файлов", cur, tot), pct);
                    }, ct);

                    try { File.Delete(mpZip); } catch { }

                    ModpackEngine.EnsureJava21(dir, Log, SetStatus, ct);

                    var worldSigs = new List<string>();
                    if (dlWorld && worldParts.Count > 0)
                    {
                        string templateDir = Path.Combine(dir, "template");
                        Directory.CreateDirectory(templateDir);
                        for (int i = 0; i < worldParts.Count; i++)
                        {
                            var wp = worldParts[i];
                            string wpZip = Path.Combine(dlDir, wp.Name);
                            Log("Скачивание " + wp.Name + "...");
                            ModpackEngine.DownloadFileWithProgress(wp.DownloadUrl, wpZip, (rec, tot) =>
                            {
                                int pct = 85 + (int)((i * 100 + (tot > 0 ? rec * 100 / tot : 0)) * 10 / (worldParts.Count * 100));
                                SetStatus(string.Format("Скачивание мира ({0}/{1}): {2} МБ", i + 1, worldParts.Count, rec / 1048576), Math.Min(95, pct));
                            }, ct);
                            Log("Распаковка " + wp.Name + "...");
                            ModpackEngine.ExtractZipSmart(wpZip, templateDir, null, ct);
                            try { File.Delete(wpZip); } catch { }
                            worldSigs.Add(wp.Name + ":" + wp.UpdatedAt + "|" + wp.Size);
                        }
                    }

                    File.WriteAllText(Path.Combine(dir, "tls_installed.txt"), "installed=" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"), new UTF8Encoding(false));
                    var verSb = new StringBuilder();
                    verSb.AppendLine("modpack_sig=" + modpack.UpdatedAt + "|" + modpack.Size);
                    verSb.AppendLine("release_tag=" + rel.Tag);
                    if (worldSigs.Count > 0)
                        verSb.AppendLine("world_sig=" + string.Join(";", worldSigs));
                    File.WriteAllText(Path.Combine(dir, "tls_versions.txt"), verSb.ToString(), new UTF8Encoding(false));

                    SetStatus("Установка завершена!", 100);
                    Log("Сборка успешно установлена в " + dir);
                }, ct);
            }
            catch (OperationCanceledException)
            {
                Log("Установка отменена пользователем.");
                SetStatus("Установка отменена", 0);
            }
            catch (Exception ex)
            {
                Log("ОШИБКА УСТАНОВКИ: " + ex.Message);
                SetStatus("Ошибка установки!", 0);
                MessageBox.Show("Ошибка при установке сборки:\n" + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                _isBusy = false;
                if (_cts != null) { _cts.Dispose(); _cts = null; }
                RefreshInstallState();
            }
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            // Support --test-args <dir> for automated verification without GUI
            if (args.Length >= 2 && args[0] == "--test-check")
            {
                string reason;
                bool ok = ModpackEngine.IsModpackInstalled(args[1], out reason);
                string safe = NativeMethods.GetSafeAsciiRuntimeDir(args[1]);
                Console.WriteLine("Installed=" + ok + " | Reason=" + reason + " | SafeRuntime=" + safe);
                return;
            }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new MainForm());
        }
    }
}
