// Only in the test build (/define:TEST): installs into a made-up folder, updates, removes and takes pictures of the pages.
#if TEST
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SilentBearing
{
    internal partial class Setup
    {
        internal T Get<T>(string n) where T : class { return F<T>(n); }
        internal void Tick() { _air.Time += 2.7; Glow(); }
        internal string Err { get { return F<TextBlock>("Error").Text; } }
    }

    internal static class Test
    {
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)] private static extern IntPtr CreateFileW(string n, uint a, uint s, IntPtr p, uint c, uint f, IntPtr t);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll")] private static extern bool WriteFile(IntPtr h, byte[] b, int n, out int w, IntPtr o);
        private static bool Marked(string f) { IntPtr h = CreateFileW(f + ":Zone.Identifier", 0x80000000, 3, IntPtr.Zero, 3, 0, IntPtr.Zero); if (h == new IntPtr(-1)) return false; CloseHandle(h); return true; }
        private static void Mark(string f) { IntPtr h = CreateFileW(f + ":Zone.Identifier", 0x40000000, 0, IntPtr.Zero, 2, 0, IntPtr.Zero); int w; byte[] b = Encoding.ASCII.GetBytes("[ZoneTransfer]\r\nZoneId=3\r\n"); WriteFile(h, b, b.Length, out w, IntPtr.Zero); CloseHandle(h); }

        private static int _bad; private static readonly StringBuilder _out = new StringBuilder();
        private static void Ok(string n, bool v, string more = "") { if (!v) _bad++; _out.AppendLine((v ? "OK    " : "FAIL  ") + n + (v || more.Length == 0 ? "" : "  -> " + more)); }
        private static string Reg(string n) { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(Work.RegKey)) return k == null ? null : Convert.ToString(k.GetValue(n)); }

        /// <summary>Started by the test launcher with the real command line: goes the way of the player and reports.</summary>
        private static bool Chain(Application app, string[] a)
        {
            string b = Environment.GetEnvironmentVariable("SB_CHAIN"); if (string.IsNullOrEmpty(b) || !a.Contains("/update")) return false; Work.Base = b; app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Startup += async (s, e) =>
            {
                try
                {
                    string old = Program.Arg(a, "/old="), game = Program.Arg(a, "/game="); var w = Open(false, old, game); Ok("old launcher is still running", Work.Running(old), old); Ok("opens on the agreement, not accepted yet", !w.Get<Button>("Go").IsEnabled && w.Get<Button>("Go").Content.ToString() == "Обновить"); await Shot(w, "u1_agreement");
                    w.Get<CheckBox>("Agree").IsChecked = true; await w.Do(); string exe = Path.Combine(game, Work.Exe); await Shot(w, "u2_done"); Ok("nothing to complain about", w.Err == "" && !w.Get<TextBlock>("DoneText").Text.Contains("не вышло"), w.Err + w.Get<TextBlock>("DoneText").Text); Ok("new launcher is in the folder of the pack", Same(exe, Work.Bytes("launcher.exe")), exe); Ok("running old one was waited for and deleted", !File.Exists(old) && !Directory.Exists(Path.GetDirectoryName(old)));
                    Ok("shortcut on the desktop", Shortcut.Target(Work.DeskLnk) == exe, Shortcut.Target(Work.DeskLnk)); string c = File.ReadAllText(Path.Combine(game, Work.Cfg)); Ok("settings came along", c.Contains("license_key=TLS-TEST-0000-0000") && c.Contains("nick=Tester") && c.Contains("dir=" + game), c); Ok("old launcher is not opened again", w.Again == ""); w.W.Close();
                }
                catch (Exception x) { Ok("chain", false, x.ToString()); } _out.AppendLine(_bad == 0 ? "ALL OK" : "FAILED: " + _bad); File.WriteAllText(Path.Combine(b, "chain.txt"), _out.ToString(), Encoding.UTF8); app.Shutdown();
            }; app.Run(); return true;
        }

        public static bool Run(Application app, string[] a)
        {
            if (Chain(app, a)) return true;
            if (a.Length < 2 || a[0] != "--test") return false; Work.Base = a[1]; app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Startup += async (s, e) => { try { await All(); } catch (Exception x) { Ok("run", false, x.ToString()); } _out.AppendLine(_bad == 0 ? "ALL OK" : "FAILED: " + _bad); File.WriteAllText(Path.Combine(Work.Base, "result.txt"), _out.ToString(), Encoding.UTF8); app.Shutdown(); }; app.Run(); return true;
        }

        private static Setup Open(bool remove, string old = "", string game = "") { var s = new Setup(remove, old, game); var root = (Border)s.W.Content; s.W.Content = null; var c = new Canvas(); c.Children.Add(root); s.W.Content = c; root.Width = 1000; root.Height = 620; s.W.Show(); return s; }
        private static async Task Shot(Setup s, string name)
        {
            s.Tick(); await Task.Delay(420); await s.W.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle); var r = (FrameworkElement)((Canvas)s.W.Content).Children[0]; string hits = Hits.Look(r, true); Ok(name + ": buttons take clicks where they are", hits == "", hits);
            var b = new RenderTargetBitmap(1000, 620, 96, 96, PixelFormats.Pbgra32); b.Render(r); var p = new PngBitmapEncoder(); p.Frames.Add(BitmapFrame.Create(b)); using (var f = File.Create(Path.Combine(Work.Base, name + ".png"))) p.Save(f);
        }
        private static bool Same(string f, byte[] b) { return File.Exists(f) && File.ReadAllBytes(f).SequenceEqual(b); }

        private static async Task All()
        {
            byte[] exe = Work.Bytes("launcher.exe"); string dir = Path.Combine(Work.Base, "Игры & моды", "Silent Bearing"), game = Path.Combine(Work.Base, "game"), target = Path.Combine(dir, Work.Exe), un = Path.Combine(dir, Work.Un);
            Directory.CreateDirectory(Path.Combine(game, "saves", "Тайга")); File.WriteAllText(Path.Combine(game, "saves", "Тайга", "level.dat"), "world"); Registry.CurrentUser.DeleteSubKeyTree(Work.RegKey, false);

            // first installation
            Setup s = Open(false); Ok("nothing is found on a clean computer", s.Dir == ""); await Shot(s, "1_start"); s.Show(1); Ok("no way on without the agreement", !s.Get<Button>("Go").IsEnabled); s.Get<CheckBox>("Agree").IsChecked = true; s.Show(1); Ok("the agreement opens the way", s.Get<Button>("Go").IsEnabled); await Shot(s, "2_agreement");
            s.Get<ScrollViewer>("Scroll").ScrollToEnd(); await Shot(s, "2_agreement_end"); s.Show(2); await Shot(s, "3_folder");
            foreach (string bad in new[] { "", "C:\\", "games", "C:\\a|b?", "C:games" }) { s.Get<TextBox>("Dir").Text = bad; await s.Do(); Ok("bad folder «" + bad + "» is refused", s.Err.Length > 0); }
            s.Get<TextBox>("Dir").Text = "C:\\Windows\\SilentBearingTest"; await s.Do(); Ok("closed folder: clear message", s.Err.StartsWith("Windows не даёт"), s.Err); await Shot(s, "3_folder_error");
            s.Get<TextBox>("Dir").Text = dir; await s.Do(); Ok("installed", s.Err == "" && Same(target, exe), s.Err); Ok("uninstaller and agreement are in place", File.Exists(un) && File.Exists(Path.Combine(dir, Work.Rules))); Ok("no download mark", !Marked(target) && !Marked(un)); await Shot(s, "4_done"); s.W.Close();
            Ok("shortcuts lead to the launcher", Shortcut.Target(Work.DeskLnk) == target && Shortcut.Target(Work.MenuLnk) == target, Shortcut.Target(Work.DeskLnk)); Ok("publisher in the list of programs", Reg("Publisher") == "HAsh1c" && Reg("DisplayName") == "Silent Bearing" && Reg("UninstallString") == "\"" + un + "\" /uninstall", Reg("Publisher"));
            FileVersionInfo v = FileVersionInfo.GetVersionInfo(target); Ok("publisher in the file", v.CompanyName == "HAsh1c" && v.ProductName == "Silent Bearing", v.CompanyName); Ok("versions agree", v.FileVersion == Work.Version + ".0", v.FileVersion + " " + Work.Version);

            string cfg = Path.Combine(dir, Work.Cfg); Ok("launcher will use the chosen folder for the game", File.ReadAllText(cfg) == "dir=" + dir + "\r\n", File.ReadAllText(cfg));

            // over an old one in the same place, found by its shortcut, with a download mark and the settings
            Registry.CurrentUser.DeleteSubKeyTree(Work.RegKey, false); File.WriteAllText(target, "old"); Mark(target); File.WriteAllText(cfg, "nick=Tester\r\ndir=" + dir + "\r\nlicense_key=TLS-TEST-0000-0000\r\nfuture=keep\r\n"); File.WriteAllText(Path.Combine(dir, "my.txt"), "mine"); Ok("the test mark works", Marked(target));
            s = Open(false); Ok("old launcher is found by the shortcut", s.Dir == dir, s.Dir); await Shot(s, "5_update"); s.Show(2); Ok("folder of the pack is not changed here", !s.Get<TextBox>("Dir").IsEnabled && s.Get<TextBox>("Dir").Text == dir); using (File.Open(target, FileMode.Open, FileAccess.Read, FileShare.None)) { await s.Do(); Ok("busy file: message, old one is whole", s.Err.Length > 0 && File.Exists(target), s.Err); }
            await s.Do(); Ok("updated, mark is gone, settings are kept", Same(target, exe) && !Marked(target) && File.ReadAllText(cfg).Contains("nick=Tester") && File.ReadAllText(cfg).Contains("future=keep"), s.Err); await Shot(s, "6_updated"); s.W.Close();

            // the launcher is in one place and the game in another: it moves to the game
            File.WriteAllText(cfg, "nick=Tester\r\ndir=" + game + "\r\nlicense_key=TLS-TEST-0000-0000\r\n"); File.WriteAllText(Path.Combine(game, Work.Cfg), "nick=Newer\r\ndir=" + game + "\r\nlicense_key=\r\n"); string pin = Path.Combine(Work.Roaming, "Microsoft", "Internet Explorer", "Quick Launch", "User Pinned", "TaskBar", "SB.lnk"), own = Path.Combine(Work.Desk, "Моя игра.lnk"), other = Path.Combine(Work.Desk, "Другое.lnk"), note = Path.Combine(Work.Base, "other.exe"); File.WriteAllText(note, "x"); Shortcut.Make(pin, target, "t"); Shortcut.Make(own, target, "t"); Shortcut.Make(other, note, "t");
            string moved = Path.Combine(game, Work.Exe); s = Open(false); s.Show(2); Ok("goes to the folder of the pack", s.Get<TextBox>("Dir").Text == game && !s.Get<TextBox>("Dir").IsEnabled); await Shot(s, "9_move"); await s.Do(); s.W.Close(); Ok("moved, old one is deleted", Same(moved, exe) && !File.Exists(target) && !File.Exists(un) && !File.Exists(cfg), s.Err); Ok("someone's file and its folder stay", File.Exists(Path.Combine(dir, "my.txt")));
            string got = File.ReadAllText(Path.Combine(game, Work.Cfg)); Ok("settings joined, those of the game are newer", got.Contains("nick=Newer") && got.Contains("license_key=TLS-TEST-0000-0000"), got); Ok("one shortcut on the desktop, pinned one leads to the new place, others are untouched", Shortcut.Target(Work.DeskLnk) == moved && !File.Exists(own) && Shortcut.Target(pin) == moved && Shortcut.Target(other) == note, Shortcut.Target(pin));

            // a launcher with another name on the desktop; the player changes their mind, then agrees while the file is busy
            string loose = Path.Combine(Work.Desk, "SilentBearing (1).exe"), alien = Path.Combine(Work.Desk, Work.Un); File.WriteAllBytes(loose, exe); File.WriteAllText(alien, "someone's uninstaller"); s = Open(false, loose, game); s.W.Close(); Ok("refused: the old launcher opens again", s.Again == loose && File.Exists(loose));
            s = Open(false, loose, game); var hold = File.Open(loose, FileMode.Open, FileAccess.Read, FileShare.Read); var free = Task.Delay(1200).ContinueWith(_ => hold.Dispose()); await s.Do(); await free; Ok("desktop: file is replaced by the shortcut", s.Err == "" && !File.Exists(loose) && Shortcut.Target(Work.DeskLnk) == moved && s.Again == "", s.Err); Ok("other files on the desktop stay", File.Exists(alien) && File.Exists(other)); s.W.Close();
            File.WriteAllBytes(loose, exe); s = Open(false, loose, "C:\\Windows\\SilentBearingTest"); await s.Do(); Ok("closed folder of the pack: updated where it was", s.Err == "" && File.Exists(Path.Combine(Work.Desk, Work.Exe)) && !File.Exists(loose), s.Err); s.W.Close(); Work.Remove(Work.Desk, false); File.Delete(alien); Work.Install(game, true, true);

            // removal: only own files
            cfg = Path.Combine(game, Work.Cfg); un = Path.Combine(game, Work.Un); File.WriteAllText(Path.Combine(game, "my.txt"), "mine"); s = Open(true); await Shot(s, "7_remove"); await s.Do(); Ok("removed", s.Err == "" && !File.Exists(moved) && !File.Exists(Work.DeskLnk) && !Directory.Exists(Path.GetDirectoryName(Work.MenuLnk)) && Reg("Publisher") == null, s.Err); Ok("game, worlds, settings and other files stay", File.Exists(Path.Combine(game, "saves", "Тайга", "level.dat")) && File.Exists(cfg) && File.Exists(Path.Combine(game, "my.txt"))); await Shot(s, "8_removed"); s.W.Close(); Work.Last(game); Ok("folder with the game is not deleted", Directory.Exists(game) && !File.Exists(un));
            File.Delete(Path.Combine(dir, "my.txt")); Work.Install(dir, true, false); s = Open(true); s.Get<CheckBox>("Forget").IsChecked = true; await s.Do(); s.W.Close(); Work.Last(dir); Ok("settings are deleted when asked, empty folder too", !Directory.Exists(dir) && File.Exists(Path.Combine(game, "saves", "Тайга", "level.dat")), s.Err);
        }
    }
}
#endif