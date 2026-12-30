// Only in the test build (/define:TEST): pictures of every page and checks on made-up data. Never talks to the key server.
#if TEST
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SilentBearing
{
    internal partial class Launcher
    {
        internal void Fake(bool key) { _key = key; _keyText = key ? "Ключ активен" : "Ключ не введён"; Refresh(); }
        internal void FakeWork() { Begin(true); Say("Сборка: 412 МБ из 1.6 ГБ, 14.2 МБ/с", 26); }
        internal void FakeEnd() { End(); }
        internal void FakeNews() { Tell("pack", "Вышла сборка v0.4.5", "Сейчас стоит v0.4.4. Скачаются только изменённые файлы. Миры и твои настройки останутся."); }
        internal void Tick() { _air.Time += 2.7; _air.InvalidateVisual(); _skin.Step(.4); LoadSkin(); }
        internal async Task<string> Act(string cmd) { int n = _log.Count; Run(cmd); await Task.Delay(700); return string.Join("\n", _log.Skip(n).Select(l => l.Text)); }
        internal LauncherConfig Cfg { get { return _cfg; } }
        internal string StateText { get { return Tx("State").Text + " | " + Tx("StateSub").Text + " | " + F<Button>("Play").Content; } }
        internal T Get<T>(string n) where T : class { return F<T>(n); }
        internal async Task<string> Pack(string mode) { await ReadFiles(); return string.Join(",", _mods.Select(m => (m.On ? "+" : "-") + m.Name)); }
    }

    internal static class Test
    {
        private static int _bad; private static StringBuilder _out = new StringBuilder();
        private static void Ok(string n, bool v, string more = "") { if (!v) _bad++; _out.AppendLine((v ? "OK    " : "FAIL  ") + n + (v || more.Length == 0 ? "" : "  -> " + more)); }

        public static bool Run(Application app, string[] a)
        {
            if (a.Length < 2) return false; string dir = a[1];
            if (a[0] == "--sync") { try { Sync(dir); } catch (Exception e) { Ok("sync", false, e.ToString()); } End(dir, "sync.txt"); return true; }
            if (a[0] == "--list") { var w = System.Diagnostics.Stopwatch.StartNew(); foreach (ReleaseAsset r in ModpackEngine.FetchLatestRelease().Assets.Where(x => x.Name.EndsWith(".zip"))) try { var z = new RemoteZip(r.DownloadUrl.Replace("https://", "http://127.0.0.1:18474/"), CancellationToken.None); Ok(r.Name + " files " + z.Items.Count + ", packed " + Installer.Mb(z.Items.Sum(i => i.Packed)) + ", first " + z.Items[0].Rel, true); if (r.Name.Contains("Modpack")) { ZipItem s = z.Items.Where(i => i.Rel.StartsWith("config/") && i.Size > 200).OrderBy(i => i.Size).First(); string to = Path.Combine(dir, "one.tmp"); z.Fetch(new List<ZipItem> { s }, i => to, k => { }, CancellationToken.None); Ok("one real file " + s.Rel + " " + s.Size, new FileInfo(to).Length == s.Size && Crc.OfFile(to, CancellationToken.None) == s.Crc); } } catch (Exception e) { Ok(r.Name, false, e.Message); } _out.AppendLine(w.ElapsedMilliseconds + " ms"); End(dir, "list.txt"); return true; }
            if (a[0] != "--shots") return false;
            var l = new Launcher(LauncherConfig.Load()); app.MainWindow = l.Window; l.Window.Loaded += async (s, e) => { try { await Shots(l, dir); } catch (Exception x) { Ok("pages", false, x.ToString()); } End(dir, "pages.txt"); l.Window.Close(); }; app.Run(l.Window); return true;
        }
        private static void End(string dir, string f) { _out.AppendLine(_bad == 0 ? "ALL OK" : "FAILED: " + _bad); File.WriteAllText(Path.Combine(dir, f), _out.ToString(), Encoding.UTF8); }

        private static async Task Shot(Launcher l, string dir, string name)
        {
            l.Tick(); await Task.Delay(420); await l.Window.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); var r = (FrameworkElement)((Canvas)l.Window.Content).Children[0]; string hits = Hits.Look(r, name != "9_question"); Ok(name + ": buttons take clicks where they are", hits == "", hits);
            var b = new RenderTargetBitmap((int)r.ActualWidth, (int)r.ActualHeight, 96, 96, PixelFormats.Pbgra32); b.Render(r); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path.Combine(dir, name + ".png"))) p.Save(f);
        }

        private static async Task Shots(Launcher l, string dir)
        {
            LauncherConfig c = l.Cfg; var root = (Border)l.Window.Content; l.Window.Content = null; var cv = new Canvas(); cv.Children.Add(root); l.Window.Content = cv; root.Width = 1200; root.Height = 700; Ok("settings read", c.Nick == "Tester" && c.RamGb == 8 && c.PerfPreset == "balanced" && c.LiveBgEffect == "snow" && c.CloseOnLaunch && c.DownloadWorld && c.AuthType == "ely" && c.LicenseKey == "TLS-TEST-0000-0000", c.Nick + " " + c.RamGb);
            Ok("old address of the pack replaced", c.ModpackUrl.EndsWith("/SilentBearing_Modpack.zip"), c.ModpackUrl);
            l.Fake(false); Ok("no key: no play", l.StateText.EndsWith("Ввести ключ"), l.StateText); await Shot(l, dir, "0_key");
            l.Fake(true); Ok("installed pack is seen", l.StateText.StartsWith("Готово, сборка v0.4.4") && l.StateText.EndsWith("Играть"), l.StateText); await Shot(l, dir, "1_home");
            l.FakeNews(); await Shot(l, dir, "2_update"); l.FakeWork(); await Shot(l, dir, "3_download"); l.FakeEnd(); Ok("after work the button is back", l.StateText.EndsWith("Играть"), l.StateText);
            l.Go(1); await Shot(l, dir, "4_settings"); l.Get<ScrollViewer>("Page1").ScrollToEnd(); await Shot(l, dir, "5_settings_more"); l.Go(2); Ok("key is hidden", l.Get<TextBox>("Key").Text == "TLS-TEST-••••-••••", l.Get<TextBox>("Key").Text); await Shot(l, dir, "6_account"); l.Go(3); await Task.Delay(400); await Shot(l, dir, "7_mods");
            string opt = Path.Combine(c.Dir, "options.txt"); string m0 = await l.Pack(""); string r1 = await l.Act("mod off sodium"); Ok("mod off", !File.Exists(Path.Combine(c.Dir, "mods", "sodium-test.jar")) && File.Exists(Path.Combine(c.Dir, "mods_disabled", "sodium-test.jar")), r1); await l.Act("mod on sodium"); Ok("mod on", await l.Pack("") == m0);
            string r2 = await l.Act("mod off tls_guard"); Ok("guard stays on", File.Exists(Path.Combine(c.Dir, "mods", "tls_guard-test.jar")) && r2.Contains("не запустится"), r2);
            await l.Act("backup Тайга"); string zip = Directory.Exists(Path.Combine(c.Dir, "backups")) ? Directory.GetFiles(Path.Combine(c.Dir, "backups"), "*.zip").FirstOrDefault() : null; Ok("world copy", zip != null); if (zip != null) using (var z = ZipFile.OpenRead(zip)) Ok("world copy is complete", z.Entries.Count == 2 && z.Entries.Any(e => e.FullName == "Тайга/level.dat"), string.Join(",", z.Entries.Select(e => e.FullName)));
            l.Get<WrapPanel>("Presets").Children.OfType<RadioButton>().First().RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); string o = File.ReadAllText(opt); Ok("graphics applied, keys kept", o.Contains("renderDistance:5") && o.Contains("key_key.jump:key.keyboard.space") && c.PerfPreset == "potato", o);
            l.Get<Slider>("Ram").Value = 7; var again = LauncherConfig.Load(); Ok("settings saved and read again", again.RamGb == 7 && again.PerfPreset == "potato" && again.AuthToken == "test-token" && again.AuthUuid == "test-uuid" && File.ReadAllText(LauncherConfig.GetExeConfigPath()).Contains("future_option=keep"), again.RamGb + " " + again.PerfPreset);
            l.Go(4); string r3 = await l.Act("crash"); Ok("reason of a crash", r3.Contains("не хватило памяти") && r3.Contains("Ticking entity"), r3); await l.Act("status"); await Shot(l, dir, "8_journal"); var t = l.Ask("Прервать установку?", "Скачанные файлы останутся. В следующий раз загрузка продолжится с этого места.", "Прервать и выйти", "Продолжить установку"); l.Go(0); await Shot(l, dir, "9_question"); l.Get<Button>("AskNo").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Ok("answer no", await t == false);
            root.Width = 1020; root.Height = 620; await Task.Delay(200); await Shot(l, dir, "small_home"); l.Go(2); await Shot(l, dir, "small_account"); l.Go(3); await Shot(l, dir, "small_mods");
        }

        // ---- installer against a small server with an archive of our own
        private static byte[] _zip; private static bool _parts = true; private static int _break; private static long _sent;
        private static byte[] Zip(Dictionary<string, string> f, bool wrap) { using (var m = new MemoryStream()) { using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) foreach (var x in f) using (var s = z.CreateEntry((wrap ? "TheLostSoul/" : "") + x.Key, x.Value.Length > 100000 ? CompressionLevel.NoCompression : CompressionLevel.Optimal).Open()) { byte[] b = Encoding.UTF8.GetBytes(x.Value); s.Write(b, 0, b.Length); } return m.ToArray(); } }
        private static string Jar(string id, string more) { return "\u0001" + id + more; }
        private static void Serve(System.Net.Sockets.TcpListener h)
        {
            while (true)
            {
                System.Net.Sockets.TcpClient c; try { c = h.AcceptTcpClient(); } catch { return; }
                ThreadPool.QueueUserWorkItem(_ =>
                {
                    try
                    {
                        using (c) using (var s = c.GetStream())
                        {
                            string r = null, l; var rd = new StreamReader(s, Encoding.ASCII); while (!string.IsNullOrEmpty(l = rd.ReadLine())) if (l.StartsWith("Range: bytes=", StringComparison.OrdinalIgnoreCase)) r = l.Substring(13);
                            byte[] z = _zip; long a = 0, b = z.Length - 1; string top = "HTTP/1.1 200 OK\r\n"; if (r != null && _parts) { string[] p = r.Split('-'); a = long.Parse(p[0]); b = Math.Min(b, long.Parse(p[1])); top = "HTTP/1.1 206 Partial Content\r\nContent-Range: bytes " + a + "-" + b + "/" + z.Length + "\r\n"; }
                            int n = (int)(b - a + 1), give = n; byte[] hd = Encoding.ASCII.GetBytes(top + "Content-Length: " + n + "\r\nConnection: close\r\n\r\n"); s.Write(hd, 0, hd.Length); if (n > 100000 && Interlocked.Decrement(ref _break) >= 0) give = n / 2; Interlocked.Add(ref _sent, give); s.Write(z, (int)a, give); s.Flush();
                        }
                    }
                    catch { }
                });
            }
        }

        private static void Sync(string dir)
        {
            int port = 18473; var h = new System.Net.Sockets.TcpListener(IPAddress.Loopback, port); h.Start(); new Thread(() => Serve(h)) { IsBackground = true }.Start(); string g = Path.Combine(dir, "Игра тест"); if (Directory.Exists(g)) Directory.Delete(g, true); Directory.CreateDirectory(g);
            var rnd = new Random(5); Func<int, string> noise = n => { var s = new StringBuilder(n); for (int i = 0; i < n; i++) s.Append((char)('a' + rnd.Next(26))); return s.ToString(); }; var f = new Dictionary<string, string>(); f["options.txt"] = "fov:0"; f["config/a.toml"] = "a=1"; f["config/b.toml"] = "b=1"; f["mods/big.jar"] = noise(3000000); f["mods/old.jar"] = noise(500); f["mods/off.jar"] = noise(800); f["config/имя.txt"] = "кириллица"; for (int i = 0; i < 300; i++) f["assets/" + i + ".txt"] = noise(2000 + i * 7);
            Action<string> log = s => _out.AppendLine("      " + s); Progress say = (t, p) => { }; var url = "http://127.0.0.1:" + port + "/SilentBearing_Modpack.zip"; Func<string, string> read = r => File.ReadAllText(Path.Combine(g, r.Replace('/', '\\'))); Func<bool> same = () => f.All(x => File.Exists(Path.Combine(g, x.Key.Replace('/', '\\'))) && read(x.Key) == x.Value);
            Action<string> go = key => new Installer(g, log, say, CancellationToken.None).Parts(new RemoteZip(url, CancellationToken.None), key, "Сборка", g);

            _zip = Zip(f, true); _break = 2; go("pack"); Ok("first installation, connection broken twice", same()); long full = _sent; _sent = 0; go("pack"); Ok("second run downloads nothing but the list", _sent < 80000, _sent.ToString());
            File.WriteAllText(Path.Combine(g, "options.txt"), "fov:90"); File.WriteAllText(Path.Combine(g, "config\\a.toml"), "a=mine"); File.WriteAllText(Path.Combine(g, "config\\b.toml"), "b=mine"); File.WriteAllText(Path.Combine(g, "assets\\7.txt"), "broken"); File.WriteAllText(Path.Combine(g, "mods\\mine.jar"), "player's own mod"); Directory.CreateDirectory(Path.Combine(g, "mods_disabled")); File.Move(Path.Combine(g, "mods\\off.jar"), Path.Combine(g, "mods_disabled\\off.jar"));
            f["config/b.toml"] = "b=2"; f["mods/new.jar"] = noise(900); f["mods/off.jar"] = noise(850); f.Remove("mods/old.jar"); _zip = Zip(f, true); _sent = 0; go("pack");
            Ok("own options stay", read("options.txt") == "fov:90"); Ok("own setting of an unchanged file stays", read("config/a.toml") == "a=mine"); Ok("setting changed by the pack comes, old one is kept", read("config/b.toml") == "b=2" && Directory.GetFiles(Path.Combine(g, Installer.Home, "old_settings"), "b.toml", SearchOption.AllDirectories).Length == 1); Ok("damaged file repaired", read("assets/7.txt") == f["assets/7.txt"]); Ok("new mod came", read("mods/new.jar") == f["mods/new.jar"]); Ok("removed mod is put aside", !File.Exists(Path.Combine(g, "mods\\old.jar")) && File.Exists(Path.Combine(g, "mods_old\\old.jar"))); Ok("player's mod stays", File.Exists(Path.Combine(g, "mods\\mine.jar"))); Ok("switched off mod is updated and stays off", !File.Exists(Path.Combine(g, "mods\\off.jar")) && read("mods_disabled/off.jar") == f["mods/off.jar"]); Ok("only the difference is downloaded", _sent < full / 3, _sent + " of " + full); Ok("no temporary files", Directory.GetFiles(g, "*.sbtmp", SearchOption.AllDirectories).Length == 0);

            // two versions of one mod
            foreach (string n in new[] { "same-1.jar", "same-2.jar" }) using (var z = ZipFile.Open(Path.Combine(g, "mods", n), ZipArchiveMode.Create)) using (var w = new StreamWriter(z.CreateEntry("META-INF/neoforge.mods.toml").Open())) w.Write("[[mods]]\nmodId = \"same\"\n[[dependencies.same]]\nmodId=\"minecraft\"\n"); byte[] two = File.ReadAllBytes(Path.Combine(g, "mods\\same-2.jar")); File.Delete(Path.Combine(g, "mods\\same-2.jar"));
            using (var m = new MemoryStream()) { using (var z = new ZipArchive(m, ZipArchiveMode.Create, true)) { foreach (var x in f) using (var s = z.CreateEntry(x.Key).Open()) { byte[] b = Encoding.UTF8.GetBytes(x.Value); s.Write(b, 0, b.Length); } using (var s = z.CreateEntry("mods/same-2.jar").Open()) s.Write(two, 0, two.Length); } _zip = m.ToArray(); } go("pack"); Ok("older copy of a mod is put aside", !File.Exists(Path.Combine(g, "mods\\same-1.jar")) && File.Exists(Path.Combine(g, "mods_old\\same-1.jar")) && File.Exists(Path.Combine(g, "mods\\same-2.jar")));

            // a path that climbs out
            _zip = Zip(new Dictionary<string, string> { { "../evil.txt", "x" }, { "a.txt", "y" } }, false); bool stopped = false; try { go("evil"); } catch (Exception) { stopped = true; } Ok("path outside the folder is refused", stopped && !File.Exists(Path.Combine(dir, "evil.txt")));
            // stop in the middle, then continue
            string g1 = g; g = Path.Combine(dir, "stop"); if (Directory.Exists(g)) Directory.Delete(g, true); Directory.CreateDirectory(g); _zip = Zip(f, true); var cts = new CancellationTokenSource(); bool stop = false; try { new Installer(g, log, (t, p) => { if (p > 3 && t.Contains("МБ из")) cts.Cancel(); }, cts.Token).Parts(new RemoteZip(url, cts.Token), "pack", "Сборка", g); } catch (OperationCanceledException) { stop = true; } go("pack"); Ok("stopped and continued", same(), "stop " + stop);
            // server without parts, whole installation through the release list
            _parts = false; g = Path.Combine(dir, "whole"); if (Directory.Exists(g)) Directory.Delete(g, true); Directory.CreateDirectory(Path.Combine(g, "jre", "bin")); File.WriteAllText(Path.Combine(g, "jre", "bin", "javaw.exe"), ""); var rel = new ReleaseInfo { Tag = "v9" }; rel.Assets.Add(new ReleaseAsset { Name = "SilentBearing_Modpack.zip", DownloadUrl = url, UpdatedAt = "now", Size = _zip.Length }); Ok("update is seen", Installer.HasUpdate(rel, g, true)); new Installer(g, log, say, CancellationToken.None).Install(rel, true, false); Ok("server without parts: whole archive", same()); Ok("version is written", !Installer.HasUpdate(rel, g, true)); h.Stop();
        }
    }
}
#endif
