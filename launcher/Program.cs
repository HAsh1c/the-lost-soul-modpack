using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace TheLostSoulLauncher
{
    internal static class NativeMethods
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetShortPathNameW(string lpszLongPath, StringBuilder lpszShortPath, int cchBuffer);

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
            if (cfg.RamGb < 4) cfg.RamGb = 4;
            if (cfg.RamGb > 32) cfg.RamGb = 32;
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

        public static string FindJavaExe(string gameDir)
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
            // Fallback to system Java
            string javaHome = Environment.GetEnvironmentVariable("JAVA_HOME");
            if (!string.IsNullOrEmpty(javaHome))
            {
                string sys = Path.Combine(javaHome, "bin", "javaw.exe");
                if (File.Exists(sys)) return sys;
            }
            return "javaw.exe";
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

    internal class MainForm : Form
    {
        private LauncherConfig _cfg;
        private TextBox _txtNick;
        private TextBox _txtDir;
        private ComboBox _cmbAuth;
        private TrackBar _trkRam;
        private Label _lblRamVal;
        private CheckBox _chkWorld;
        private CheckBox _chkClose;
        private Button _btnBrowse;
        private Button _btnOpenDir;
        private Button _btnMain;
        private Button _btnReinstall;
        private Label _lblStatus;
        private ProgressBar _progress;
        private TextBox _txtLog;

        private bool _isBusy = false;
        private bool _isInstalled = false;
        private CancellationTokenSource _cts;

        public MainForm()
        {
            _cfg = LauncherConfig.Load();
            InitUi();
            RefreshInstallState();
        }

        private void InitUi()
        {
            Text = "The Lost Soul — Лаунчер v2.1 (Любой диск + Кириллица)";
            Size = new Size(720, 560);
            MinimumSize = new Size(720, 560);
            MaximumSize = new Size(720, 560);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(20, 23, 26);
            ForeColor = Color.FromArgb(228, 232, 236);
            Font = new Font("Segoe UI", 9.5f);

            var pnlHeader = new Panel { Dock = DockStyle.Top, Height = 64, BackColor = Color.FromArgb(26, 30, 35) };
            var lblTitle = new Label
            {
                Text = "THE LOST SOUL",
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = Color.FromArgb(232, 152, 54),
                Location = new Point(18, 10),
                AutoSize = true
            };
            var lblSub = new Label
            {
                Text = "Minecraft 1.21.1 NeoForge  •  Поддержка дисков C/D/E/F и путей с кириллицей",
                Font = new Font("Segoe UI", 8.5f),
                ForeColor = Color.FromArgb(145, 154, 164),
                Location = new Point(20, 39),
                AutoSize = true
            };
            pnlHeader.Controls.Add(lblTitle);
            pnlHeader.Controls.Add(lblSub);
            Controls.Add(pnlHeader);

            int y = 80;

            // Directory row
            Controls.Add(MakeLabel("Папка сборки (любой диск):", 20, y));
            y += 22;
            _txtDir = MakeTextBox(_cfg.Dir, 20, y, 470);
            _txtDir.TextChanged += (s, e) => { _cfg.Dir = _txtDir.Text.Trim(); RefreshInstallState(); };
            Controls.Add(_txtDir);

            _btnBrowse = MakeSecondaryButton("Обзор...", 498, y - 1, 90, 26);
            _btnBrowse.Click += OnBrowseClick;
            Controls.Add(_btnBrowse);

            _btnOpenDir = MakeSecondaryButton("Открыть", 594, y - 1, 90, 26);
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

            y += 38;

            // Nick & Auth row
            Controls.Add(MakeLabel("Никнейм:", 20, y));
            Controls.Add(MakeLabel("Авторизация:", 280, y));
            Controls.Add(MakeLabel("Память (ОЗУ):", 460, y));
            _lblRamVal = new Label
            {
                Text = _cfg.RamGb + " ГБ",
                Location = new Point(628, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(232, 152, 54),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold)
            };
            Controls.Add(_lblRamVal);

            y += 22;
            _txtNick = MakeTextBox(_cfg.Nick, 20, y, 244);
            Controls.Add(_txtNick);

            _cmbAuth = new ComboBox
            {
                Location = new Point(280, y),
                Width = 165,
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Color.FromArgb(32, 37, 43),
                ForeColor = Color.White,
                FlatStyle = FlatStyle.Flat
            };
            _cmbAuth.Items.Add("Оффлайн (ник)");
            _cmbAuth.Items.Add("Ely.by (из конфига)");
            _cmbAuth.SelectedIndex = (_cfg.AuthType == "ely" && !string.IsNullOrWhiteSpace(_cfg.AuthToken)) ? 1 : 0;
            Controls.Add(_cmbAuth);

            _trkRam = new TrackBar
            {
                Location = new Point(458, y - 4),
                Width = 228,
                Minimum = 4,
                Maximum = 24,
                TickFrequency = 2,
                Value = Math.Max(4, Math.Min(24, _cfg.RamGb)),
                BackColor = Color.FromArgb(20, 23, 26)
            };
            _trkRam.ValueChanged += (s, e) => { _lblRamVal.Text = _trkRam.Value + " ГБ"; };
            Controls.Add(_trkRam);

            y += 40;

            _chkWorld = new CheckBox
            {
                Text = "Скачать шаблон мира (World part 1-3, ~4 ГБ) при установке",
                Checked = _cfg.DownloadWorld,
                Location = new Point(20, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(190, 198, 206)
            };
            Controls.Add(_chkWorld);

            _chkClose = new CheckBox
            {
                Text = "Закрывать лаунчер после запуска",
                Checked = _cfg.CloseOnLaunch,
                Location = new Point(435, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(190, 198, 206)
            };
            Controls.Add(_chkClose);

            y += 34;

            // Status & Progress
            _lblStatus = new Label
            {
                Text = "Проверка состояния сборки...",
                Location = new Point(20, y),
                Size = new Size(664, 22),
                ForeColor = Color.FromArgb(170, 215, 175)
            };
            Controls.Add(_lblStatus);

            y += 24;
            _progress = new ProgressBar
            {
                Location = new Point(20, y),
                Size = new Size(664, 18),
                Style = ProgressBarStyle.Continuous
            };
            Controls.Add(_progress);

            y += 28;

            // Main Action Buttons
            _btnMain = new Button
            {
                Text = "ИГРАТЬ",
                Location = new Point(20, y),
                Size = new Size(444, 46),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(42, 138, 82),
                ForeColor = Color.White,
                Cursor = Cursors.Hand
            };
            _btnMain.FlatAppearance.BorderSize = 0;
            _btnMain.Click += OnMainButtonClick;
            Controls.Add(_btnMain);

            _btnReinstall = MakeSecondaryButton("Обновить / Скачать заново", 476, y, 208, 46);
            _btnReinstall.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _btnReinstall.Click += OnReinstallClick;
            Controls.Add(_btnReinstall);

            y += 58;

            // Log Box
            _txtLog = new TextBox
            {
                Location = new Point(20, y),
                Size = new Size(664, 155),
                Multiline = true,
                ReadOnly = true,
                ScrollBars = ScrollBars.Vertical,
                BackColor = Color.FromArgb(14, 16, 19),
                ForeColor = Color.FromArgb(176, 186, 196),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f)
            };
            Controls.Add(_txtLog);

            Log("Лаунчер готов. Выберите папку на любом диске (C:, D:, E:, F: ...) и нажмите кнопку действия.");
        }

        private Label MakeLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                ForeColor = Color.FromArgb(178, 186, 196)
            };
        }

        private TextBox MakeTextBox(string text, int x, int y, int width)
        {
            return new TextBox
            {
                Text = text,
                Location = new Point(x, y),
                Width = width,
                BackColor = Color.FromArgb(32, 37, 43),
                ForeColor = Color.White,
                BorderStyle = BorderStyle.FixedSingle
            };
        }

        private Button MakeSecondaryButton(string text, int x, int y, int w, int h)
        {
            var b = new Button
            {
                Text = text,
                Location = new Point(x, y),
                Size = new Size(w, h),
                FlatStyle = FlatStyle.Flat,
                BackColor = Color.FromArgb(44, 50, 58),
                ForeColor = Color.FromArgb(228, 232, 236),
                Cursor = Cursors.Hand
            };
            b.FlatAppearance.BorderColor = Color.FromArgb(68, 76, 86);
            return b;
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

        private void SyncConfigFromUi()
        {
            _cfg.Dir = _txtDir.Text.Trim();
            _cfg.Nick = string.IsNullOrWhiteSpace(_txtNick.Text) ? "Stalker" : _txtNick.Text.Trim();
            _cfg.RamGb = _trkRam.Value;
            _cfg.AuthType = _cmbAuth.SelectedIndex == 1 ? "ely" : "offline";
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
            if (_isInstalled)
            {
                _btnMain.Text = "ИГРАТЬ";
                _btnMain.BackColor = Color.FromArgb(42, 138, 82);
                _lblStatus.Text = "Сборка установлена (" + _cfg.Dir + ") — можно играть!";
                _lblStatus.ForeColor = Color.FromArgb(138, 224, 152);
                _btnReinstall.Enabled = true;
            }
            else
            {
                _btnMain.Text = "УСТАНОВИТЬ СБОРКУ";
                _btnMain.BackColor = Color.FromArgb(204, 118, 36);
                _lblStatus.Text = "Сборка не установлена: " + reason;
                _lblStatus.ForeColor = Color.FromArgb(236, 178, 92);
                _btnReinstall.Enabled = false;
            }
            _btnMain.Enabled = true;
            _btnBrowse.Enabled = true;
            _txtDir.Enabled = true;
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
            var res = MessageBox.Show(
                "Скачать и установить последнюю версию сборки с GitHub в папку:\n" + _cfg.Dir + "?",
                "Обновление сборки", MessageBoxButtons.YesNo, MessageBoxIcon.Question);
            if (res == DialogResult.Yes)
                await RunInstallAsync();
        }

        private void LaunchGame()
        {
            try
            {
                _btnMain.Enabled = false;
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
            _btnMain.BackColor = Color.FromArgb(168, 52, 52);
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

                    // Write markers directly into the selected directory!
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
                // ALWAYS re-check installation state on UI thread so Play button appears immediately!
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
