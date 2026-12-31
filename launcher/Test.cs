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
        internal void FakeKey(LicenseResult r) { KeyIs(r); }
        internal void FakeWork() { Begin(true); Say("Сборка: 412 МБ из 1.6 ГБ, 14.2 МБ/с", 26); }
        internal void FakeEnd() { End(); }
        internal void FakeNews() { Tell("pack", "Вышла сборка v0.4.5", "Сейчас стоит v0.4.4. Скачаются только изменённые файлы. Миры и твои настройки останутся.", "Обновить"); }
        internal void FakeSelf() { NewLauncher(new ReleaseAsset { Size = 2261000 }, new Version(6, 2, 0), FakeNews); }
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
            if (a[0] == "--update") { try { Update(dir, a[2]); } catch (Exception e) { Ok("update", false, e.ToString()); } End(dir, "update.txt"); return true; }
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
            l.FakeSelf(); await Shot(l, dir, "2_launcher"); l.Get<Button>("NewsNo").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Ok("launcher put off: the pack is offered next", l.Get<TextBlock>("NewsTitle").Text == "Вышла сборка v0.4.5" && l.Get<Button>("NewsYes").Content.ToString() == "Обновить"); await Shot(l, dir, "2_update"); l.FakeWork(); await Shot(l, dir, "3_download"); l.FakeEnd(); Ok("after work the button is back", l.StateText.EndsWith("Играть"), l.StateText);
            byte[] bk = Enumerable.Range(1, 32).Select(i => (byte)i).ToArray(); var box = l.Get<StackPanel>("ChannelBox"); l.FakeKey(new LicenseResult { Ok = true, Valid = true, ExpiresInfo = "2027-01-09T16:30:00Z" }); Ok("no access: beta is not shown", box.Visibility == Visibility.Collapsed && l.Get<TextBlock>("KeyState").Text.StartsWith("Ключ активен до "), l.Get<TextBlock>("KeyState").Text);
            Ok("until in every form", Launcher.Until("1798560000000") == Launcher.Until("1798560000") && Launcher.Until("1798560000").Length > 5 && Launcher.Until("Активен") == "" && Launcher.Until("2099-01-01T00:00:00Z") == "" && Launcher.Until("-1") == "", Launcher.Until("1798560000000"));
            l.FakeKey(new LicenseResult { Ok = true, Valid = true, ExpiresInfo = "2027-01-09T16:30:00Z", BetaKey = bk }); l.Go(1); Ok("access given: beta is shown", box.Visibility == Visibility.Visible); await Shot(l, dir, "4_settings_beta");
            c.Channel = "beta"; l.Fake(true); Ok("beta chosen, not installed yet", l.StateText.StartsWith("Выбрана бета") && l.StateText.EndsWith("Установить"), l.StateText); c.Save(); Ok("choice is saved", LauncherConfig.Load().Channel == "beta"); l.Go(0); await Shot(l, dir, "4_beta_home");
            l.FakeKey(new LicenseResult { Ok = true, Valid = true }); Ok("access taken away: back to normal", c.Channel == "normal" && LauncherConfig.Load().Channel == "normal" && box.Visibility == Visibility.Collapsed && l.StateText.EndsWith("Играть"), l.StateText);
            l.Go(1); await Shot(l, dir, "4_settings"); l.Get<ScrollViewer>("Page1").ScrollToEnd(); await Shot(l, dir, "5_settings_more"); l.Go(2); Ok("key is hidden", l.Get<TextBox>("Key").Text == "TLS-TEST-••••-••••", l.Get<TextBox>("Key").Text); await Shot(l, dir, "6_account"); l.Go(3); await Task.Delay(400); await Shot(l, dir, "7_mods");
            string opt = Path.Combine(c.Dir, "options.txt"); string m0 = await l.Pack(""); string r1 = await l.Act("mod off sodium"); Ok("mod off", !File.Exists(Path.Combine(c.Dir, "mods", "sodium-test.jar")) && File.Exists(Path.Combine(c.Dir, "mods_disabled", "sodium-test.jar")), r1); await l.Act("mod on sodium"); Ok("mod on", await l.Pack("") == m0);
            string r2 = await l.Act("mod off tls_guard"); Ok("guard stays on", File.Exists(Path.Combine(c.Dir, "mods", "tls_guard-test.jar")) && r2.Contains("не запустится"), r2);
            await l.Act("backup Тайга"); string zip = Directory.Exists(Path.Combine(c.Dir, "backups")) ? Directory.GetFiles(Path.Combine(c.Dir, "backups"), "*.zip").FirstOrDefault() : null; Ok("world copy", zip != null); if (zip != null) using (var z = ZipFile.OpenRead(zip)) Ok("world copy is complete", z.Entries.Count == 2 && z.Entries.Any(e => e.FullName == "Тайга/level.dat"), string.Join(",", z.Entries.Select(e => e.FullName)));
            l.Get<WrapPanel>("Presets").Children.OfType<RadioButton>().First().RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); string o = File.ReadAllText(opt); Ok("graphics applied, keys kept", o.Contains("renderDistance:5") && o.Contains("key_key.jump:key.keyboard.space") && c.PerfPreset == "potato", o);
            l.Get<Slider>("Ram").Value = 7; var again = LauncherConfig.Load(); Ok("settings saved and read again", again.RamGb == 7 && again.PerfPreset == "potato" && again.AuthToken == "test-token" && again.AuthUuid == "test-uuid" && File.ReadAllText(LauncherConfig.GetExeConfigPath()).Contains("future_option=keep"), again.RamGb + " " + again.PerfPreset);
            l.Go(4); string r3 = await l.Act("crash"); Ok("reason of a crash", r3.Contains("не хватило памяти") && r3.Contains("Ticking entity"), r3); await l.Act("status"); await Shot(l, dir, "8_journal");
            // the guard refused: late ticket, another computer, an old crash report next to it
            string lg = Path.Combine(c.Dir, "logs", "latest.log"), keepLog = File.ReadAllText(lg), cr = Directory.GetFiles(Path.Combine(c.Dir, "crash-reports"))[0]; string head = "[09:40:01] [main/INFO] [STDERR/]: [TLS Guard] ЗАПУСК ЗАБЛОКИРОВАН (LEVEL 2 PROTECTION)\n[09:40:01] [main/INFO] [STDERR/]: [TLS Guard] Причина: ";
            File.WriteAllText(lg, head + "Срок действия токена запуска истёк. Запустите игру через лаунчер.\n"); File.SetLastWriteTime(cr, DateTime.Now.AddDays(-5)); Ok("late start is seen", Warm.Late(c.Dir)); string r4 = await l.Act("crash"); string tail4 = r4.Substring(Math.Max(0, r4.Length - 500)); Ok("late start explained, old report set apart", tail4.Contains("дольше минуты") && tail4.Contains("к этому запуску не относится"), tail4);
            File.WriteAllText(lg, head + "Токен запуска не соответствует этому ПК (HWID mismatch).\n"); Ok("another reason: no second start", !Warm.Late(c.Dir) && Warm.Reason(lg).Contains("HWID")); File.WriteAllText(lg, keepLog); Ok("ordinary log: no second start", !Warm.Late(c.Dir)); File.SetLastWriteTime(cr, DateTime.Now);
            int top = -1; int read = Warm.Files(c.Dir, (s, p) => top = p, CancellationToken.None); Ok("files are read before the start", read == Directory.GetFiles(Path.Combine(c.Dir, "mods"), "*.jar").Length && top == 100, read + " " + top); bool cut = false; try { Warm.Files(c.Dir, (s, p) => { }, new CancellationToken(true)); } catch (OperationCanceledException) { cut = true; } Ok("reading can be stopped", cut); var t = l.Ask("Прервать установку?", "Скачанные файлы останутся. В следующий раз загрузка продолжится с этого места.", "Прервать и выйти", "Продолжить установку"); l.Go(0); await Shot(l, dir, "9_question"); l.Get<Button>("AskNo").RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); Ok("answer no", await t == false);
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

        /// <summary>The whole way: list of releases, download, check of the file, start of the installer. The launcher then ends and the installer replaces it.</summary>
        private static void Update(string dir, string setup)
        {
            var h = new System.Net.Sockets.TcpListener(IPAddress.Loopback, 18475); h.Start(); new Thread(() => Serve(h)) { IsBackground = true }.Start(); _zip = File.ReadAllBytes(setup); string sum; using (var s = System.Security.Cryptography.SHA256.Create()) sum = BitConverter.ToString(s.ComputeHash(_zip)).Replace("-", "").ToLowerInvariant();
            const string at = "http://127.0.0.1:18475/"; Func<string, string, string, string, string> one = (tag, more, name, d) => "{\"tag_name\":\"" + tag + "\",\"draft\":" + (more == "draft" ? "true" : "false") + ",\"prerelease\":" + (more == "pre" ? "true" : "false") + ",\"assets\":[{\"name\":\"" + name + "\",\"size\":" + _zip.Length + ",\"digest\":" + d + ",\"browser_download_url\":\"" + (more == "far" ? "http://127.0.0.2/" : at) + name + "\"}]}"; string good = "\"sha256:" + sum + "\"", exe = "SilentBearing_Setup.exe"; Version v, old = new Version(6, 0, 2);
            string json = "[" + string.Join(",", one("v0.4.4", "", exe, good), one("launcher-v9.0.0", "draft", exe, good), one("launcher-v8.0.0", "pre", exe, good), one("launcher-v7.0.0", "", exe, "null"), one("launcher-v6.9.0", "far", exe, good), one("launcher-v6.8.0", "", "other.exe", good), one("launcher-v6.0.10", "", exe, good), one("launcher-v6.1.0", "", exe, good), one("launcher-v6.0.2", "", exe, good)) + "]";
            ReleaseAsset a = SelfUpdate.Newest(json, old, at, out v); Ok("the right installer is chosen", a != null && v == new Version(6, 1, 0), v + ""); Version w; Ok("nothing newer: silence", SelfUpdate.Newest(json, new Version(6, 1, 0), at, out w) == null && w == null);
            string why = ""; try { SelfUpdate.Fetch(new ReleaseAsset { DownloadUrl = a.DownloadUrl, Size = a.Size, Digest = "sha256:" + new string((char)48, 64) }, v, null, CancellationToken.None); } catch (Exception e) { why = e.Message; } Ok("spoiled file is not started", why.Contains("с ошибкой"), why);
            _break = 1; why = ""; try { SelfUpdate.Fetch(a, v, null, CancellationToken.None); } catch (Exception e) { why = e.Message; } Ok("broken connection: message", why.Length > 0); _break = 0; var c = new CancellationTokenSource(); bool stop = false; try { SelfUpdate.Fetch(a, v, (n, all) => c.Cancel(), c.Token); } catch (OperationCanceledException) { stop = true; } Ok("download can be stopped", stop);
            LauncherConfig g = LauncherConfig.Load(); g.Save(); string f = SelfUpdate.Fetch(a, v, null, CancellationToken.None); Ok("downloaded", File.Exists(f)); SelfUpdate.Run(f, g.Dir); Thread.Sleep(2500); h.Stop();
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
            // normal version, then the beta, then back
            g = Path.Combine(dir, "channels"); if (Directory.Exists(g)) Directory.Delete(g, true); Directory.CreateDirectory(Path.Combine(g, "jre", "bin")); File.WriteAllText(Path.Combine(g, "jre", "bin", "javaw.exe"), ""); byte[] pass = Enumerable.Range(7, 32).Select(i => (byte)i).ToArray(), iv = Enumerable.Range(0, 16).Select(i => (byte)(i < 8 ? i : 255)).ToArray(); byte[] plain = _zip;
            Func<string, ReleaseInfo> list = tag => { var q = new ReleaseInfo { Tag = tag, Title = tag }; q.Assets.Add(new ReleaseAsset { Name = tag == "v1" ? "SilentBearing_Modpack.zip" : ModpackEngine.BetaAsset, DownloadUrl = url, UpdatedAt = tag, Size = 1 }); return q; }; Action<ReleaseInfo> put = q => new Installer(g, log, say, CancellationToken.None).Install(q, false, false);
            put(list("v1")); Ok("normal version installed", same() && Installer.Channel(g) == "normal"); Directory.CreateDirectory(Path.Combine(g, "saves", "Мой мир")); File.WriteAllText(Path.Combine(g, "saves", "Мой мир", "level.dat"), "w"); var nf = f; f = new Dictionary<string, string>(nf); f["mods/beta.jar"] = noise(700); f["tacz/beta_pack.zip"] = noise(600); f["tacz/changed.zip"] = noise(300); f["assets/3.txt"] = "beta text"; f["mods/beta_big.jar"] = noise(2500000); byte[] bz = Zip(f, true); File.WriteAllBytes(Path.Combine(dir, "beta_plain.zip"), bz);
            using (var ms = new MemoryStream()) { ms.Write(Encoding.ASCII.GetBytes("SBBETA1\0"), 0, 8); ms.Write(iv, 0, 16); ms.Write(Cipher.Mark(pass, iv), 0, 8); using (var cp = new Cipher(pass, iv)) using (Stream w = cp.Wrap(new MemoryStream(bz), 0)) w.CopyTo(ms); _zip = ms.ToArray(); } File.WriteAllBytes(Path.Combine(dir, "beta_cs.bin"), _zip);
            ReleaseInfo v1 = list("v1"), b1 = ModpackEngine.WithBeta(v1, list("Бета 1"), pass); Ok("beta is offered instead of the normal one", Installer.HasUpdate(b1, g, false) && b1.Tag == "Бета 1" && b1.Assets.Count == 1); string why = ""; try { put(ModpackEngine.WithBeta(v1, list("Бета 1"), null)); } catch (Exception e) { why = e.Message; } Ok("without access the beta cannot be read", why.Contains("Нет доступа"), why); why = ""; try { put(ModpackEngine.WithBeta(v1, list("Бета 1"), iv.Concat(iv).ToArray())); } catch (Exception e) { why = e.Message; } Ok("wrong key is refused", why.Contains("Нет доступа"), why); Ok("interrupted switch cannot be played", Installer.Channel(g) == "mixed" && Directory.Exists(Path.Combine(g, "saves", "Мой мир")));
            _break = 2; put(b1); Ok("connection was broken twice", _break <= 0); _break = 0; Ok("beta installed", same() && Installer.Channel(g) == "beta"); Ok("worlds of the normal version are put aside", !Directory.Exists(Path.Combine(g, "saves", "Мой мир")) && File.Exists(Path.Combine(g, "saves_normal", "Мой мир", "level.dat"))); Ok("beta has no update", !Installer.HasUpdate(b1, g, false)); Directory.CreateDirectory(Path.Combine(g, "saves", "Бета мир"));
            put(b1); Ok("beta again: worlds stay", Directory.Exists(Path.Combine(g, "saves", "Бета мир"))); File.WriteAllText(Path.Combine(g, "tacz", "changed.zip"), "changed by the player"); _zip = plain; f = nf; put(v1); Ok("back to normal: files", same() && !File.Exists(Path.Combine(g, "mods", "beta.jar")) && !File.Exists(Path.Combine(g, "tacz", "beta_pack.zip")) && File.Exists(Path.Combine(g, "tacz", "changed.zip"))); Ok("back to normal: worlds", File.Exists(Path.Combine(g, "saves", "Мой мир", "level.dat")) && Directory.Exists(Path.Combine(g, "saves_beta", "Бета мир")) && Installer.Channel(g) == "normal" && !Installer.HasUpdate(v1, g, false));

            // server without parts, whole installation through the release list
            _parts = false; g = Path.Combine(dir, "whole"); if (Directory.Exists(g)) Directory.Delete(g, true); Directory.CreateDirectory(Path.Combine(g, "jre", "bin")); File.WriteAllText(Path.Combine(g, "jre", "bin", "javaw.exe"), ""); var rel = new ReleaseInfo { Tag = "v9" }; rel.Assets.Add(new ReleaseAsset { Name = "SilentBearing_Modpack.zip", DownloadUrl = url, UpdatedAt = "now", Size = _zip.Length }); Ok("update is seen", Installer.HasUpdate(rel, g, true)); new Installer(g, log, say, CancellationToken.None).Install(rel, true, false); Ok("server without parts: whole archive", same()); Ok("version is written", !Installer.HasUpdate(rel, g, true)); h.Stop();
        }
    }
}
#endif
