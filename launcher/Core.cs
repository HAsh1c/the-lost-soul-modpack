// Settings, start of the game, key and Ely.by: moved from the 4.0 launcher.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace SilentBearing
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
        public string Nick = "Survivor";
        public int RamGb = 8;
        public string Dir = "";
        public string AuthType = "offline"; // "offline" or "ely"
        public string AuthToken = "";
        public string AuthUuid = "";
        public string LicenseKey = "";
        public string CustomSkinPath = "";
        public bool SkinSlim = false;
        public bool UseCustomSkin = false;
        public bool CloseOnLaunch = false;
        public bool DownloadWorld = true;
        public string PerfPreset = "custom";
        public string CustomBgPath = "";
        public string LiveBgEffect = "snow";
        public string LauncherSig = "";
        public string Channel = "normal"; // "normal" or "beta"
        private readonly List<string> _other = new List<string>();
        public string ModpackUrl = "https://github.com/HAsh1c/the-lost-soul-modpack/releases/latest/download/SilentBearing_Modpack.zip";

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
                if (cfg.ModpackUrl.EndsWith("/TheLostSoul_Modpack.zip", StringComparison.OrdinalIgnoreCase)) cfg.ModpackUrl = new LauncherConfig().ModpackUrl;
                {
                }
            }

            if (string.IsNullOrWhiteSpace(cfg.Dir))
                cfg.Dir = GetDefaultDir();
            int pcRam = NativeMethods.GetTotalRamGb();
            int maxAlloc = Math.Max(4, pcRam - 2);
            if (cfg.RamGb < 2) cfg.RamGb = Math.Min(8, maxAlloc);
            if (cfg.RamGb > maxAlloc) cfg.RamGb = maxAlloc;
            if (string.IsNullOrWhiteSpace(cfg.Nick)) cfg.Nick = "Survivor";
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
                        case "custom_skin": CustomSkinPath = v; break;
                        case "skin_slim": SkinSlim = v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                        case "use_custom_skin": UseCustomSkin = v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                        case "url": if (!string.IsNullOrEmpty(v)) ModpackUrl = v; break;
                        case "close": CloseOnLaunch = v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                        case "download_world": DownloadWorld = v.Equals("true", StringComparison.OrdinalIgnoreCase); break;
                        case "perf_preset": if (!string.IsNullOrEmpty(v)) PerfPreset = v; break;
                        case "custom_bg": CustomBgPath = v; break;
                        case "live_bg_effect": if (!string.IsNullOrEmpty(v)) LiveBgEffect = v; break;
                        case "launcher_sig": LauncherSig = v; break;
                        case "channel": Channel = v == "beta" ? "beta" : "normal"; break;
                        default: _other.RemoveAll(o => o.StartsWith(k + "=", StringComparison.Ordinal)); _other.Add(k + "=" + v); break;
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
            sb.AppendLine("custom_skin=" + CustomSkinPath);
            sb.AppendLine("skin_slim=" + (SkinSlim ? "true" : "false"));
            sb.AppendLine("use_custom_skin=" + (UseCustomSkin ? "true" : "false"));
            sb.AppendLine("close=" + (CloseOnLaunch ? "true" : "false"));
            sb.AppendLine("download_world=" + (DownloadWorld ? "true" : "false"));
            sb.AppendLine("perf_preset=" + (string.IsNullOrWhiteSpace(PerfPreset) ? "custom" : PerfPreset));
            sb.AppendLine("custom_bg=" + (CustomBgPath ?? ""));
            sb.AppendLine("live_bg_effect=" + (string.IsNullOrWhiteSpace(LiveBgEffect) ? "snow" : LiveBgEffect));
            if (!string.IsNullOrEmpty(LauncherSig)) sb.AppendLine("launcher_sig=" + LauncherSig);
            if (Channel == "beta") sb.AppendLine("channel=beta");
            foreach (string o in _other) sb.AppendLine(o);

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
        public string Digest = "";
        public byte[] Key; // the archive of the beta is encrypted
        public string Sig { get { return UpdatedAt + "|" + Size; } }
    }

    internal class ReleaseInfo
    {
        public string Tag, Title = "", Channel = "normal";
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

        public static bool IsCoreInstalled(string gameDir)
        {
            return FindNeoForgeJson(gameDir) != null
                && FindVanillaJson(gameDir, "1.21.1") != null
                && Directory.Exists(Path.Combine(gameDir, "libraries"))
                && Directory.Exists(Path.Combine(gameDir, "assets"));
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

        public const string GithubBetaApi = "https://api.github.com/repos/HAsh1c/the-lost-soul-modpack/releases/tags/beta";
        public const string BetaAsset = "SilentBearing_Beta.bin";

        /// <summary>The beta differs from the normal version only by the archive of the pack: Minecraft and the map are shared.</summary>
        public static ReleaseInfo FetchRelease(string channel, byte[] betaKey)
        {
            ReleaseInfo r = FetchLatestRelease();
            return channel == "beta" ? WithBeta(r, FetchFrom(GithubBetaApi), betaKey) : r;
        }

        internal static ReleaseInfo WithBeta(ReleaseInfo r, ReleaseInfo b, byte[] betaKey)
        {
            ReleaseAsset a = b.Assets.Find(x => x.Name == BetaAsset);
            if (b.Tag != "latest" && a == null) throw new Exception("Бета сейчас обновляется, попробуй через пару минут");
            if (a == null) a = new ReleaseAsset { DownloadUrl = "https://github.com/HAsh1c/the-lost-soul-modpack/releases/download/beta/" + BetaAsset, UpdatedAt = "direct" };
            var o = new ReleaseInfo { Channel = "beta", Tag = r.Tag == "latest" || b.Tag == "latest" ? "latest" : b.Title.Length > 0 ? b.Title : "beta" };
            foreach (ReleaseAsset x in r.Assets) if (!x.Name.EndsWith("_Modpack.zip", StringComparison.OrdinalIgnoreCase)) o.Assets.Add(x);
            o.Assets.Add(new ReleaseAsset { Name = "SilentBearing_Modpack.zip", Size = a.Size, UpdatedAt = a.UpdatedAt, DownloadUrl = a.DownloadUrl, Digest = a.Digest, Key = betaKey ?? new byte[0] });
            return o;
        }

        public static ReleaseInfo FetchLatestRelease() { return FetchFrom(GithubLatestApi); }

        private static ReleaseInfo FetchFrom(string api)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)3072;
            try
            {
                var req = (HttpWebRequest)WebRequest.Create(api);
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
                    info.Title = obj.ContainsKey("name") ? Convert.ToString(obj["name"]) ?? "" : "";
                    if (obj.ContainsKey("assets") && obj["assets"] is ArrayList)
                    {
                        foreach (Dictionary<string, object> a in (ArrayList)obj["assets"])
                        {
                            info.Assets.Add(new ReleaseAsset
                            {
                                Name = Convert.ToString(a["name"]),
                                Size = Convert.ToInt64(a["size"]),
                                UpdatedAt = Convert.ToString(a["updated_at"]),
                                DownloadUrl = Convert.ToString(a["browser_download_url"]),
                                Digest = a.ContainsKey("digest") ? Convert.ToString(a["digest"]) : ""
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
                var fallback = new ReleaseInfo { Tag = "latest" }; if (api != GithubLatestApi) return fallback;
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_Core.zip", DownloadUrl = baseDl + "TheLostSoul_Core.zip", UpdatedAt = "direct" });
                fallback.Assets.Add(new ReleaseAsset { Name = "SilentBearing_Modpack.zip", DownloadUrl = baseDl + "SilentBearing_Modpack.zip", UpdatedAt = "direct" });
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_World_part1.zip", DownloadUrl = baseDl + "TheLostSoul_World_part1.zip", UpdatedAt = "direct" });
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_World_part2.zip", DownloadUrl = baseDl + "TheLostSoul_World_part2.zip", UpdatedAt = "direct" });
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_World_part3.zip", DownloadUrl = baseDl + "TheLostSoul_World_part3.zip", UpdatedAt = "direct" });
                fallback.Assets.Add(new ReleaseAsset { Name = "TheLostSoul_World_part4.zip", DownloadUrl = baseDl + "TheLostSoul_World_part4.zip", UpdatedAt = "direct" });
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

        public static bool ZipStartsWithFolder(string zipPath, string folderName)
        {
            try
            {
                string prefix = folderName.Trim('/') + "/";
                using (ZipArchive archive = ZipFile.OpenRead(zipPath))
                {
                    foreach (var e in archive.Entries)
                    {
                        string norm = e.FullName.Replace('\\', '/').TrimStart('/');
                        if (norm.Length == 0) continue;
                        return norm.StartsWith(prefix, StringComparison.OrdinalIgnoreCase);
                    }
                }
            }
            catch { }
            return false;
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
            // NeoForge 1.21.1 (BootstrapLauncher) loads Minecraft as JPMS module "minecraft" from libraries;
            // adding versions/1.21.1/1.21.1.jar causes module resolution conflict (_1._21._1 vs minecraft).
            bool isBootstrapLauncher = !string.IsNullOrEmpty(mainClass) && mainClass.IndexOf("bootstraplauncher", StringComparison.OrdinalIgnoreCase) >= 0;
            if (!isBootstrapLauncher && File.Exists(vanillaJar) && seen.Add(vanillaJar.ToLowerInvariant()))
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
            int xmsGb = Math.Max(1, Math.Min(cfg.RamGb, cfg.RamGb <= 6 ? 2 : 4));
            string g1Region = cfg.RamGb > 12 ? "32M" : "16M";
            jvmArgs.Add("-Xms" + xmsGb + "G");
            jvmArgs.Add("-Xmx" + cfg.RamGb + "G");
            jvmArgs.Add("-XX:+UseG1GC");
            jvmArgs.Add("-XX:+ParallelRefProcEnabled");
            jvmArgs.Add("-XX:MaxGCPauseMillis=30");
            jvmArgs.Add("-XX:+UseStringDeduplication");
            jvmArgs.Add("-XX:+OptimizeStringConcat");
            jvmArgs.Add("-Dorg.lwjgl.util.NoChecks=true");
            jvmArgs.Add("-XX:+UnlockExperimentalVMOptions");
            jvmArgs.Add("-XX:+DisableExplicitGC");
            jvmArgs.Add("-XX:+PerfDisableSharedMem");
            jvmArgs.Add("-XX:G1NewSizePercent=30");
            jvmArgs.Add("-XX:G1MaxNewSizePercent=40");
            jvmArgs.Add("-XX:G1HeapRegionSize=" + g1Region);
            jvmArgs.Add("-XX:G1ReservePercent=20");
            jvmArgs.Add("-XX:G1HeapWastePercent=5");
            jvmArgs.Add("-XX:G1MixedGCCountTarget=4");
            jvmArgs.Add("-XX:InitiatingHeapOccupancyPercent=15");
            jvmArgs.Add("-XX:G1MixedGCLiveThresholdPercent=90");
            jvmArgs.Add("-XX:G1RSetUpdatingPauseTimePercent=5");
            jvmArgs.Add("-XX:SurvivorRatio=32");
            jvmArgs.Add("-XX:MaxTenuringThreshold=1");
            jvmArgs.Add("-Dfile.encoding=UTF-8");
            jvmArgs.Add("-Dsun.stdout.encoding=UTF-8");
            jvmArgs.Add("-Dsun.stderr.encoding=UTF-8");
            jvmArgs.Add("-Djava.io.tmpdir=" + tmpDir);
            if (!string.IsNullOrWhiteSpace(cfg.LicenseKey))
                jvmArgs.Add("-Dtls.ticket=" + AuthService.CreateLaunchTicket(cfg.LicenseKey));

            // Apply or disable custom skin resourcepack before launch
            try
            {
                bool customActive = cfg.UseCustomSkin && !string.IsNullOrWhiteSpace(cfg.CustomSkinPath) && File.Exists(cfg.CustomSkinPath);
                SkinManager.ApplyCustomSkinResourcePack(gameDir, cfg.CustomSkinPath, customActive);
                if (customActive)
                    log("Применён кастомный скин: " + Path.GetFileName(cfg.CustomSkinPath));
            }
            catch (Exception ex) { log("Предупреждение скина: " + ex.Message); }

            // Ely.by authlib-injector support (always from safe ASCII path! Skipped if user explicitly overrides with local custom PNG skin)
            string authlibSrc = Path.Combine(gameDir, "authlib-injector.jar");
            if (cfg.AuthType == "ely" && !cfg.UseCustomSkin && File.Exists(authlibSrc))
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
        public byte[] BetaKey; // comes only for the keys that were given access to the beta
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
        public const string ProxyHost = "tls-auth-proxy.vercel.app";
        public const string PrimaryIpBase = "https://64.29.17.131";
        public const string ApiBase = "https://tls-auth-proxy.vercel.app";
        public const string FallbackApiBase = "https://tls-auth.thelostsoul-auth.workers.dev";
        private static string _cachedHwid;
        private static readonly byte[] EncGuardSecret = new byte[] { 14, 22, 9, 5, 22, 104, 5, 99, 60, 98, 59, 110, 57, 104, 63, 109, 56, 107, 62, 108, 106, 63, 105, 59, 111, 57, 98, 60, 104, 99, 107, 110, 62, 109, 63, 108, 56, 105, 59, 98, 57, 107, 60, 110, 106, 63, 104, 99, 62, 109, 56, 111, 59, 105, 57, 108, 63, 98, 60, 107, 59, 104, 56, 110, 57, 99, 62 };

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
            if (string.IsNullOrEmpty(guid)) guid = "FALLBACK-GUID";
            string comp = Environment.GetEnvironmentVariable("COMPUTERNAME");
            if (string.IsNullOrEmpty(comp)) comp = Environment.MachineName;
            if (string.IsNullOrEmpty(comp)) comp = "UNKNOWN";
            string raw = (guid.Trim() + "|" + comp).Trim().ToUpperInvariant();
            using (var sha = SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(Encoding.UTF8.GetBytes(raw));
                var sb = new StringBuilder(32);
                for (int i = 0; i < 16; i++) sb.Append(hash[i].ToString("X2"));
                _cachedHwid = sb.ToString();
            }
            return _cachedHwid;
        }

        public static string CreateLaunchTicket(string licenseKey)
        {
            string hwid = GetHwid();
            long ts = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds;
            string payload = "v1|" + (licenseKey ?? "").Trim() + "|" + hwid + "|" + ts;
            byte[] secBytes = new byte[EncGuardSecret.Length];
            for (int i = 0; i < EncGuardSecret.Length; i++)
                secBytes[i] = (byte)(EncGuardSecret[i] ^ 90);
            using (var hmac = new HMACSHA256(secBytes))
            {
                byte[] mac = hmac.ComputeHash(Encoding.UTF8.GetBytes(payload));
                var sb = new StringBuilder(mac.Length * 2);
                foreach (byte b in mac) sb.Append(b.ToString("x2"));
                return payload + "|" + sb.ToString();
            }
        }

        private static Dictionary<string, object> PostJson(string url, Dictionary<string, object> payload, out int statusCode)
        {
            if (url.StartsWith(ApiBase, StringComparison.OrdinalIgnoreCase))
            {
                string path = url.Substring(ApiBase.Length);
                var targets = new[]
                {
                    new[] { PrimaryIpBase + path, ProxyHost },
                    new[] { ApiBase + path, "" },
                    new[] { FallbackApiBase + path, "" }
                };
                Exception lastErr = null;
                foreach (var t in targets)
                {
                    try
                    {
                        return PostJsonOnce(t[0], t[1], payload, out statusCode);
                    }
                    catch (Exception ex)
                    {
                        lastErr = ex;
                    }
                }
                throw lastErr ?? new Exception("Нет связи с сервером авторизации");
            }
            return PostJsonOnce(url, "", payload, out statusCode);
        }

        private static Dictionary<string, object> PostJsonOnce(string url, string hostHeader, Dictionary<string, object> payload, out int statusCode)
        {
            ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
            var ser = new JavaScriptSerializer();
            byte[] bodyBytes = Encoding.UTF8.GetBytes(ser.Serialize(payload));
            var req = (HttpWebRequest)WebRequest.Create(url);
            if (!string.IsNullOrEmpty(hostHeader)) req.Host = hostHeader;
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

        private static byte[] BetaOf(Dictionary<string, object> d)
        {
            string h = GetStr(d, "betaKey"); if (!GetBool(d, "beta") || h.Length != 64) return null;
            try { var b = new byte[32]; for (int i = 0; i < 32; i++) b[i] = Convert.ToByte(h.Substring(i * 2, 2), 16); return b; } catch (FormatException) { return null; }
        }

        private static bool GetBool(Dictionary<string, object> d, string k)
        {
            return d.ContainsKey(k) && d[k] != null && Convert.ToBoolean(d[k]);
        }

        public static LicenseResult CheckLicense(string key, string username = "")
        {
            if (string.IsNullOrWhiteSpace(key))
                return new LicenseResult { Ok = false, Valid = false, Error = "Ключ не введён" };
            try
            {
                int code;
                var d = PostJson(ApiBase + "/api/license/check", new Dictionary<string, object>
                {
                    { "key", key.Trim() },
                    { "hwid", GetHwid() },
                    { "username", username ?? "" }
                }, out code);
                bool ok = GetBool(d, "ok");
                bool valid = d.ContainsKey("valid") ? GetBool(d, "valid") : ok;
                string exp = GetStr(d, "expiresAt", "expires_at", "expires");
                return new LicenseResult
                {
                    Ok = ok,
                    Valid = ok && valid,
                    Error = GetStr(d, "error", "message"),
                    ExpiresInfo = string.IsNullOrEmpty(exp) ? "Активен" : exp,
                    BetaKey = ok && valid ? BetaOf(d) : null
                };
            }
            catch (Exception ex)
            {
                return new LicenseResult { Ok = false, Valid = false, Error = ex.Message };
            }
        }

        public static LicenseResult ActivateLicense(string key, string username = "")
        {
            if (string.IsNullOrWhiteSpace(key))
                return new LicenseResult { Ok = false, Valid = false, Error = "Введите лицензионный ключ" };
            try
            {
                int code;
                var d = PostJson(ApiBase + "/api/license/activate", new Dictionary<string, object>
                {
                    { "key", key.Trim() },
                    { "hwid", GetHwid() },
                    { "username", username ?? "" }
                }, out code);
                bool ok = GetBool(d, "ok");
                if (ok)
                {
                    string exp = GetStr(d, "expiresAt", "expires_at", "expires");
                    return new LicenseResult { Ok = true, Valid = true, ExpiresInfo = string.IsNullOrEmpty(exp) ? "Активирован" : exp, BetaKey = BetaOf(d) };
                }
                // Fallback: if already activated on this exact HWID, check it
                var chk = CheckLicense(key, username);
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

            // 1) Try direct Ely.by Yggdrasil authserver (works directly in Russia!)
            try
            {
                int directCode;
                var directPayload = new Dictionary<string, object>
                {
                    { "username", login.Trim() },
                    { "password", password },
                    { "clientToken", "the-lost-soul-launcher" },
                    { "requestUser", true }
                };
                var d0 = PostJsonOnce("https://authserver.ely.by/auth/authenticate", "", directPayload, out directCode);
                string tok0 = GetStr(d0, "accessToken");
                if (!string.IsNullOrEmpty(tok0))
                {
                    string u0 = login.Trim();
                    string id0 = "";
                    if (d0.ContainsKey("selectedProfile") && d0["selectedProfile"] is Dictionary<string, object>)
                    {
                        var prof = (Dictionary<string, object>)d0["selectedProfile"];
                        if (!string.IsNullOrEmpty(GetStr(prof, "name"))) u0 = GetStr(prof, "name");
                        id0 = GetStr(prof, "id");
                    }
                    return new ElyLoginResult { Ok = true, Username = u0, AccessToken = tok0, Uuid = id0.Replace("-", "") };
                }
                string directErr = GetStr(d0, "errorMessage", "error");
                if (!string.IsNullOrEmpty(directErr) && directCode >= 400 && directCode < 500)
                    return new ElyLoginResult { Ok = false, Error = directErr };
            }
            catch { }

            // 2) Fallback via TLS auth proxy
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

        private static int FindFreeLocalPort()
        {
            var l = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 0);
            l.Start();
            int port = ((IPEndPoint)l.LocalEndpoint).Port;
            l.Stop();
            return port;
        }

        public static Task<ElyLoginResult> LoginElyViaBrowserAsync(CancellationToken ct)
        {
            return Task.Run(() =>
            {
                int port = FindFreeLocalPort();
                string prefix = "http://127.0.0.1:" + port + "/";
                using (var listener = new HttpListener())
                {
                    listener.Prefixes.Add(prefix);
                    listener.Start();
                    try
                    {
                        Process.Start(new ProcessStartInfo { FileName = prefix + "auth", UseShellExecute = true });
                    }
                    catch { }

                    using (ct.Register(() => { try { listener.Stop(); } catch { } }))
                    {
                        var ser = new JavaScriptSerializer();
                        while (listener.IsListening && !ct.IsCancellationRequested)
                        {
                            HttpListenerContext ctx;
                            try { ctx = listener.GetContext(); }
                            catch { break; }

                            try
                            {
                                string p = ctx.Request.Url.AbsolutePath.ToLowerInvariant();
                                if (p == "/auth" || p == "/")
                                {
                                    byte[] html = Encoding.UTF8.GetBytes(BuildElyBrowserAuthHtml());
                                    ctx.Response.ContentType = "text/html; charset=utf-8";
                                    ctx.Response.ContentLength64 = html.Length;
                                    ctx.Response.OutputStream.Write(html, 0, html.Length);
                                    ctx.Response.Close();
                                }
                                else if (p == "/do-login" && ctx.Request.HttpMethod == "POST")
                                {
                                    string body;
                                    using (var sr = new StreamReader(ctx.Request.InputStream, Encoding.UTF8))
                                        body = sr.ReadToEnd();
                                    var reqObj = ser.Deserialize<Dictionary<string, object>>(body) ?? new Dictionary<string, object>();
                                    string login = GetStr(reqObj, "login", "username");
                                    string pass = GetStr(reqObj, "password");

                                    var res = LoginElyBy(login, pass);
                                    string jsonResp = ser.Serialize(new Dictionary<string, object>
                                    {
                                        { "ok", res.Ok },
                                        { "username", res.Username ?? "" },
                                        { "error", res.Error ?? "" }
                                    });
                                    byte[] respBytes = Encoding.UTF8.GetBytes(jsonResp);
                                    ctx.Response.ContentType = "application/json; charset=utf-8";
                                    ctx.Response.ContentLength64 = respBytes.Length;
                                    ctx.Response.OutputStream.Write(respBytes, 0, respBytes.Length);
                                    ctx.Response.Close();

                                    if (res.Ok) return res;
                                }
                                else
                                {
                                    ctx.Response.StatusCode = 404;
                                    ctx.Response.Close();
                                }
                            }
                            catch
                            {
                                try { ctx.Response.Close(); } catch { }
                            }
                        }
                    }
                }
                return new ElyLoginResult { Ok = false, Error = "Авторизация отменена" };
            }, ct);
        }

        private static string BuildElyBrowserAuthHtml()
        {
            return @"<!DOCTYPE html><html lang=""ru""><head><meta charset=""utf-8""><title>Вход через Ely.by — Silent Bearing</title>
<style>
*{box-sizing:border-box;font-family:'Segoe UI',system-ui,sans-serif}
body{margin:0;min-height:100vh;display:flex;align-items:center;justify-content:center;background:radial-gradient(circle at 20% 20%,#1b2434,#090c12 70%);color:#e6edf5}
.card{width:420px;background:#101520;border:1px solid rgba(188,206,226,.16);border-radius:16px;padding:30px 28px;box-shadow:0 24px 60px rgba(0,0,0,.55)}
.badge{display:inline-block;font-size:11px;letter-spacing:.12em;color:#e6a354;background:rgba(230,163,84,.12);border:1px solid rgba(230,163,84,.28);padding:4px 10px;border-radius:999px;margin-bottom:12px}
h1{margin:0 0 6px;font-size:22px}
.sub{margin:0 0 22px;color:#8fa0b5;font-size:13.5px;line-height:1.45}
label{display:block;font-size:11.5px;letter-spacing:.06em;color:#9eb0c4;margin:14px 0 6px}
input{width:100%;padding:11px 13px;border-radius:9px;border:1px solid rgba(188,206,226,.2);background:#161e2c;color:#fff;font-size:14px;outline:none}
input:focus{border-color:#e6a354}
.btn{width:100%;margin-top:18px;padding:12px;border:none;border-radius:10px;font-size:14.5px;font-weight:700;cursor:pointer;background:linear-gradient(135deg,#e6a354,#c97f32);color:#11151d}
.btn:disabled{opacity:.6;cursor:wait}
.links{display:flex;gap:10px;margin-top:14px}
.ghost{flex:1;text-align:center;text-decoration:none;padding:10px;border-radius:9px;border:1px solid rgba(188,206,226,.2);color:#d0dce8;font-size:13px;background:#151c29}
.ghost:hover{border-color:#e6a354;color:#fff}
.err{margin-top:14px;padding:10px 12px;border-radius:8px;background:rgba(232,96,96,.14);border:1px solid rgba(232,96,96,.35);color:#ff9e9e;font-size:13px;display:none}
.ok{margin-top:14px;padding:16px;border-radius:10px;background:rgba(82,196,122,.14);border:1px solid rgba(82,196,122,.35);color:#9bf0b8;font-size:14px;text-align:center;display:none}
</style></head><body><div class=""card"">
<div class=""badge"">SOULBLOCK STUDIO • SILENT BEARING</div>
<h1>Вход через Ely.by</h1>
<p class=""sub"">Войдите в свой аккаунт Ely.by — лаунчер автоматически подхватит профиль и скин. Нет аккаунта? Зарегистрируйтесь на официальном сайте.</p>
<form id=""f"">
<label>ЛОГИН ИЛИ EMAIL ELY.BY</label>
<input id=""login"" autocomplete=""username"" placeholder=""Ваш ник или email"" required>
<label>ПАРОЛЬ ELY.BY</label>
<input id=""pass"" type=""password"" autocomplete=""current-password"" placeholder=""Пароль от Ely.by"" required>
<button class=""btn"" id=""btn"" type=""submit"">Войти в Silent Bearing</button>
</form>
<div class=""links"">
<a class=""ghost"" href=""https://account.ely.by/register"" target=""_blank"">Регистрация на Ely.by →</a>
<a class=""ghost"" href=""https://ely.by/skins"" target=""_blank"">Каталог скинов →</a>
</div>
<div class=""err"" id=""err""></div>
<div class=""ok"" id=""ok""></div>
</div><script>
const f=document.getElementById('f'),btn=document.getElementById('btn'),err=document.getElementById('err'),ok=document.getElementById('ok');
f.addEventListener('submit',async e=>{
 e.preventDefault(); err.style.display='none'; btn.disabled=true; btn.textContent='Входим...';
 try{
  const r=await fetch('/do-login',{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify({login:document.getElementById('login').value,password:document.getElementById('pass').value})});
  const d=await r.json();
  if(d.ok){ f.style.display='none'; ok.style.display='block'; ok.innerHTML='<b>Готово!</b> Вы вошли как <b>'+d.username+'</b>.<br>Можете закрыть эту вкладку и вернуться в лаунчер.'; }
  else{ err.style.display='block'; err.textContent=d.error||'Неверный логин или пароль'; btn.disabled=false; btn.textContent='Войти в Silent Bearing'; }
 }catch(ex){ err.style.display='block'; err.textContent='Ошибка соединения с лаунчером'; btn.disabled=false; btn.textContent='Войти в Silent Bearing'; }
});
</script></body></html>";
        }
    }
}
