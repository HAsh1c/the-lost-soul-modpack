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

        public static bool Run(Application app, string[] a)
        {
            if (a.Length < 2 || a[0] != "--test") return false; Work.Base = a[1]; app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            app.Startup += async (s, e) => { try { await All(); } catch (Exception x) { Ok("run", false, x.ToString()); } _out.AppendLine(_bad == 0 ? "ALL OK" : "FAILED: " + _bad); File.WriteAllText(Path.Combine(Work.Base, "result.txt"), _out.ToString(), Encoding.UTF8); app.Shutdown(); }; app.Run(); return true;
        }

        private static Setup Open(bool remove) { var s = new Setup(remove); var root = (Border)s.W.Content; s.W.Content = null; var c = new Canvas(); c.Children.Add(root); s.W.Content = c; root.Width = 1000; root.Height = 620; s.W.Show(); return s; }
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

            // over an old one, found by its shortcut, with a download mark and the settings
            Registry.CurrentUser.DeleteSubKeyTree(Work.RegKey, false); File.WriteAllText(target, "old"); Mark(target); string cfg = Path.Combine(dir, Work.Cfg); File.WriteAllText(cfg, "nick=Tester\r\ndir=" + game + "\r\nlicense_key=TLS-TEST-0000-0000\r\n"); File.Copy(cfg, Path.Combine(game, Work.Cfg)); File.WriteAllText(Path.Combine(dir, "my.txt"), "mine"); Ok("the test mark works", Marked(target));
            s = Open(false); Ok("old launcher is found by the shortcut", s.Dir == dir, s.Dir); await Shot(s, "5_update"); s.Show(2); using (File.Open(target, FileMode.Open, FileAccess.Read, FileShare.None)) { await s.Do(); Ok("busy file: message, old one is whole", s.Err.Length > 0 && File.Exists(target), s.Err); }
            await s.Do(); Ok("updated, mark is gone, settings are kept", Same(target, exe) && !Marked(target) && File.ReadAllText(cfg).Contains("Tester"), s.Err); await Shot(s, "6_updated"); s.W.Close();

            // removal: only own files
            s = Open(true); await Shot(s, "7_remove"); await s.Do(); Ok("removed", s.Err == "" && !File.Exists(target) && !File.Exists(Work.DeskLnk) && !Directory.Exists(Path.GetDirectoryName(Work.MenuLnk)) && Reg("Publisher") == null, s.Err); Ok("game, worlds, settings and other files stay", File.Exists(Path.Combine(game, "saves", "Тайга", "level.dat")) && File.Exists(cfg) && File.Exists(Path.Combine(dir, "my.txt"))); await Shot(s, "8_removed"); s.W.Close(); Work.Last(dir); Ok("folder with someone's file is not deleted", Directory.Exists(dir) && !File.Exists(un));
            File.Delete(Path.Combine(dir, "my.txt")); Work.Install(dir, true, false); s = Open(true); s.Get<CheckBox>("Forget").IsChecked = true; await s.Do(); s.W.Close(); Work.Last(dir); Ok("settings are deleted when asked, empty folder too", !File.Exists(Path.Combine(game, Work.Cfg)) && !Directory.Exists(dir) && File.Exists(Path.Combine(game, "saves", "Тайга", "level.dat")), s.Err);
        }
    }
}
#endif
