// Installer and uninstaller of the Silent Bearing launcher. No administrator rights, nothing is downloaded.
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using Microsoft.Win32;

[assembly: AssemblyTitle("Silent Bearing Setup")]
[assembly: AssemblyDescription("Установка лаунчера Silent Bearing")]
[assembly: AssemblyCompany("HAsh1c")]
[assembly: AssemblyProduct("Silent Bearing Setup")]
[assembly: AssemblyCopyright("© 2026 HAsh1c")]
[assembly: AssemblyVersion("6.0.1.0")]
[assembly: AssemblyFileVersion("6.0.1.0")]

namespace SilentBearing
{
    /// <summary>Shortcuts through the system interface, so that any letters in the path work.</summary>
    internal static class Shortcut
    {
        [ComImport, Guid("00021401-0000-0000-C000-000000000046")] private class ShellLink { }
        [ComImport, InterfaceType(ComInterfaceType.InterfaceIsIUnknown), Guid("000214F9-0000-0000-C000-000000000046")]
        private interface IShellLinkW
        {
            void GetPath([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder f, int max, IntPtr data, int flags);
            void GetIDList(out IntPtr id); void SetIDList(IntPtr id);
            void GetDescription([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder n, int max); void SetDescription([MarshalAs(UnmanagedType.LPWStr)] string n);
            void GetWorkingDirectory([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder d, int max); void SetWorkingDirectory([MarshalAs(UnmanagedType.LPWStr)] string d);
            void GetArguments([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder a, int max); void SetArguments([MarshalAs(UnmanagedType.LPWStr)] string a);
            void GetHotkey(out short k); void SetHotkey(short k); void GetShowCmd(out int c); void SetShowCmd(int c);
            void GetIconLocation([Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder p, int max, out int i); void SetIconLocation([MarshalAs(UnmanagedType.LPWStr)] string p, int i);
            void SetRelativePath([MarshalAs(UnmanagedType.LPWStr)] string p, int r); void Resolve(IntPtr h, int f); void SetPath([MarshalAs(UnmanagedType.LPWStr)] string f);
        }
        public static void Make(string lnk, string exe, string about)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(lnk)); var l = (IShellLinkW)new ShellLink(); l.SetPath(exe); l.SetWorkingDirectory(Path.GetDirectoryName(exe)); l.SetIconLocation(exe, 0); l.SetDescription(about);
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Save(lnk, true); Marshal.ReleaseComObject(l);
        }
        public static string Target(string lnk)
        {
            if (!File.Exists(lnk)) return "";
            try { var l = (IShellLinkW)new ShellLink(); ((System.Runtime.InteropServices.ComTypes.IPersistFile)l).Load(lnk, 0); var b = new StringBuilder(1024); l.GetPath(b, b.Capacity, IntPtr.Zero, 4); Marshal.ReleaseComObject(l); return b.ToString(); } catch { return ""; }
        }
    }

    /// <summary>What is put on the computer and what is taken away.</summary>
    internal static class Work
    {
        public const string Exe = "SilentBearing.exe", Un = "Uninstall.exe", Rules = "Соглашение.txt", Cfg = "tls_launcher.cfg";
#if TEST
        public static string Base = "", RegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SilentBearing_test";
        public static string Desk { get { return Path.Combine(Base, "desk"); } } public static string Menu { get { return Path.Combine(Base, "menu"); } } public static string Roaming { get { return Path.Combine(Base, "roaming"); } }
#else
        public const string RegKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\SilentBearing";
        public static string Desk { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } } public static string Menu { get { return Environment.GetFolderPath(Environment.SpecialFolder.Programs); } } public static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
#endif
        public static string DeskLnk { get { return Path.Combine(Desk, "Silent Bearing.lnk"); } }
        public static string MenuLnk { get { return Path.Combine(Menu, "Silent Bearing", "Silent Bearing.lnk"); } }
        public static string Me { get { return Assembly.GetExecutingAssembly().Location; } }
        public static Stream Res(string n) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(n); }
        public static byte[] Bytes(string n) { using (Stream s = Res(n)) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); } }

        /// <summary>The folder of the launcher that is already installed, by this setup or by the old one.</summary>
        public static string Found()
        {
            string dir = ""; try { using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RegKey)) if (k != null) dir = Convert.ToString(k.GetValue("InstallLocation")); } catch { }
            if (Has(dir)) return dir;
            foreach (string l in new[] { DeskLnk, MenuLnk, Path.Combine(Menu, "Silent Bearing.lnk") }) { string t = Shortcut.Target(l); if (t.EndsWith("\\" + Exe, StringComparison.OrdinalIgnoreCase) && Has(Path.GetDirectoryName(t))) return Path.GetDirectoryName(t); }
            dir = Default(); return Has(dir) ? dir : "";
        }
        public static string Default() { return Path.Combine(Roaming, "Silent Bearing"); }
        private static bool Has(string dir) { try { return !string.IsNullOrEmpty(dir) && File.Exists(Path.Combine(dir, Exe)); } catch { return false; } }

        public static bool Running(string dir)
        {
            string exe = Path.Combine(dir, Exe);
            foreach (Process p in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(Exe))) using (p) try { if (string.Equals(p.MainModule.FileName, exe, StringComparison.OrdinalIgnoreCase)) return true; } catch { }
            return false;
        }

        /// <summary>Written next to the old file and then put in its place: a failure in the middle does not spoil the old one, and marks of the old file do not stay.</summary>
        private static void Put(string path, byte[] data)
        {
            string part = path + ".part"; File.WriteAllBytes(part, data); if (File.Exists(path)) { File.SetAttributes(path, FileAttributes.Normal); File.Delete(path); } File.Move(part, path);
        }

        public static string Clean(string typed)
        {
            string d = (typed ?? "").Trim().Trim('"'); if (d.Length == 0) throw new Exception("Укажи папку для лаунчера.");
            bool full = d.Length > 2 && (d[1] == ':' && d[2] == '\\' || d.StartsWith("\\\\")); try { d = Path.GetFullPath(d).TrimEnd('\\'); } catch { full = false; }
            if (!full) throw new Exception("Нужен полный путь к папке, например D:\\Games\\Silent Bearing."); if (d.Length <= 2) throw new Exception("Выбери папку на диске, а не весь диск."); return d;
        }

        public static void Install(string dir, bool desk, bool menu)
        {
            if (Running(dir)) throw new Exception("Лаунчер сейчас открыт. Закрой его и нажми «Установить» ещё раз.");
            try { Directory.CreateDirectory(dir); Put(Path.Combine(dir, Exe), Bytes("launcher.exe")); }
            catch (UnauthorizedAccessException) { throw new Exception("Windows не даёт записать в эту папку. Выбери другую, например ту, что была предложена сначала."); }
            string un = Path.Combine(dir, Un); if (!string.Equals(un, Me, StringComparison.OrdinalIgnoreCase)) Put(un, File.ReadAllBytes(Me));
            Put(Path.Combine(dir, Rules), new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(Text().Replace("\r", "").Replace("# ", "").Replace("\n", "\r\n"))).ToArray());
            string exe = Path.Combine(dir, Exe); const string about = "Silent Bearing, сборка для Minecraft 1.21.1";
            if (desk) Shortcut.Make(DeskLnk, exe, about); if (menu) Shortcut.Make(MenuLnk, exe, about);
            using (RegistryKey k = Registry.CurrentUser.CreateSubKey(RegKey))
            {
                k.SetValue("DisplayName", "Silent Bearing"); k.SetValue("DisplayVersion", Version); k.SetValue("Publisher", "HAsh1c"); k.SetValue("DisplayIcon", exe); k.SetValue("InstallLocation", dir); k.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
                k.SetValue("UninstallString", "\"" + un + "\" /uninstall"); k.SetValue("URLInfoAbout", "https://hash1c.github.io/the-lost-soul-modpack/"); k.SetValue("NoModify", 1); k.SetValue("NoRepair", 1);
                k.SetValue("EstimatedSize", (int)((new FileInfo(exe).Length + new FileInfo(un).Length) / 1024));
            }
        }
        public static string Version { get { return Assembly.GetExecutingAssembly().GetName().Version.ToString(3); } }
        public static string Text() { using (var r = new StreamReader(Res("agreement.txt"), Encoding.UTF8)) return r.ReadToEnd(); }

        public static string GameDir(string dir)
        {
            foreach (string f in new[] { Path.Combine(dir, Cfg), Path.Combine(Roaming, "TheLostSoul", Cfg) }) try { if (File.Exists(f)) foreach (string l in File.ReadAllLines(f, Encoding.UTF8)) if (l.StartsWith("dir=") && l.Length > 4) return l.Substring(4).Trim(); } catch { }
            return "";
        }

        /// <summary>Removes only the files that belong to the launcher, by name. Folders are removed only when they are empty.</summary>
        public static void Remove(string dir, bool forget)
        {
            if (Running(dir)) throw new Exception("Лаунчер сейчас открыт. Закрой его и нажми «Удалить» ещё раз.");
            string game = GameDir(dir); foreach (string n in new[] { Exe, Exe + ".part", "SilentBearing.new.exe", "SilentBearing.exe.old", Rules, "launcher_error.log" }) Del(Path.Combine(dir, n));
            if (forget) { Del(Path.Combine(dir, Cfg)); Del(Path.Combine(Roaming, "TheLostSoul", Cfg)); if (game.Length > 0) Del(Path.Combine(game, Cfg)); }
            foreach (string l in new[] { DeskLnk, MenuLnk, Path.Combine(Menu, "Silent Bearing.lnk") }) if (string.Equals(Shortcut.Target(l), Path.Combine(dir, Exe), StringComparison.OrdinalIgnoreCase)) Del(l);
            string m = Path.GetDirectoryName(MenuLnk); if (Directory.Exists(m) && !Directory.EnumerateFileSystemEntries(m).Any()) Directory.Delete(m);
            Registry.CurrentUser.DeleteSubKeyTree(RegKey, false);
        }
        private static void Del(string f) { if (!File.Exists(f)) return; File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); }

        /// <summary>A running program cannot delete its own file, so this is left to the command line after the window is closed.</summary>
        public static void Last(string dir)
        {
            string un = Path.Combine(dir, Un); if (!string.Equals(un, Me, StringComparison.OrdinalIgnoreCase)) { Del(un); if (Directory.Exists(dir) && !Directory.EnumerateFileSystemEntries(dir).Any()) Directory.Delete(dir); return; }
            Process.Start(new ProcessStartInfo("cmd.exe", "/d /c \"ping 127.0.0.1 -n 3 >nul & del /f /q \"" + un + "\" & rmdir \"" + dir + "\"\"") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Path.GetTempPath() });
        }
    }

    internal partial class Setup
    {
        public readonly Window W; private readonly Air _air = new Air(); private readonly Stopwatch _clock = Stopwatch.StartNew(); private double _last; private readonly bool _remove; private readonly string _found; private bool _gone;
        private int _page; private string _dir = "";
        private T F<T>(string n) where T : class { var x = W.FindName(n) as T; if (x == null) throw new Exception("Нет элемента " + n); return x; }
        private static BitmapImage Pic(string n) { using (Stream s = Work.Res(n)) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze(); return b; } }
        private static string Str(string n) { using (var r = new StreamReader(Work.Res(n), Encoding.UTF8)) return r.ReadToEnd(); }

        public Setup(bool remove)
        {
            // the styles are taken from the window of the launcher, so both always look the same
            string ui = Str("Ui.xaml"); int a = ui.IndexOf("<Window.Resources>") + 18, z = ui.IndexOf("</Window.Resources>"); W = (Window)XamlReader.Parse(Str("Setup.xaml").Replace("<!--LAUNCHER STYLES-->", ui.Substring(a, z - a)));
            _remove = remove; _found = remove && File.Exists(Path.Combine(Path.GetDirectoryName(Work.Me), Work.Exe)) ? Path.GetDirectoryName(Work.Me) : Work.Found();
            W.Icon = Pic("icon.png"); F<Image>("Logo").Source = Pic("logo.png"); F<Image>("BgLow").Source = Pic("camp_low.jpg"); F<Image>("BgHigh").Source = Pic("camp_high.jpg"); F<Border>("Air").Child = _air; F<TextBlock>("By").Text = "Лаунчер " + Work.Version + ", автор HAsh1c";
            F<Button>("WMin").Click += (s, e) => W.WindowState = WindowState.Minimized; F<Button>("WClose").Click += (s, e) => W.Close(); F<Button>("Begin").Click += (s, e) => Show(1); F<Button>("Back").Click += (s, e) => { if (_page == 4) W.Close(); else Show(_page - 1); }; F<Button>("Go").Click += (s, e) => Next();
            F<CheckBox>("Agree").Click += (s, e) => F<Button>("Go").IsEnabled = F<CheckBox>("Agree").IsChecked == true; F<Button>("Browse").Click += (s, e) => Browse(); W.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape && _page > 0 && _page < 3) Show(_page - 1); };
            F<TextBox>("Dir").Text = _found.Length > 0 ? _found : Work.Default(); F<TextBox>("Dir").TextChanged += (s, e) => Bad(null); F<Button>("OpenGame").Click += (s, e) => { try { Process.Start("explorer.exe", "\"" + Work.GameDir(_found) + "\""); } catch (Exception x) { Bad(x.Message); } };
            F<TextBlock>("DirNote").Text = _found.Length > 0 ? "Лаунчер здесь уже стоит, он обновится. Ник, ключ и настройки сохранятся." : "Лаунчер занимает несколько мегабайт. Папку для игры выберешь потом, в его настройках.";
            F<TextBlock>("StartTitle").Text = _found.Length > 0 ? "Обновление лаунчера" : "Установка лаунчера"; F<TextBlock>("StartText").Text = _found.Length > 0 ? "Старая версия заменится новой. Игра, миры и настройки останутся на месте." : "Это займёт пару секунд. Игру, моды и карту потом скачает сам лаунчер."; F<Button>("Begin").Content = _found.Length > 0 ? "Обновить" : "Начать";
            Fill(); CompositionTarget.Rendering += (s, e) => { double t = _clock.Elapsed.TotalSeconds; if (t - _last < 1 / 32.0 || W.WindowState == WindowState.Minimized) return; _air.Time += Math.Min(.1, t - _last); _last = t; Glow(); };
            if (remove) Show(4); else W.Loaded += (s, e) => { if (_page == 0) F<Button>("Begin").Focus(); };
        }
        private void Glow() { double a = _air.Time; _air.InvalidateVisual(); F<Image>("BgHigh").Opacity = Math.Max(.1, Math.Min(1, .52 + .2 * Math.Sin(a * 5.3) + .14 * Math.Sin(a * 11.7 + 1) + .1 * Math.Sin(a * 2.1))); }

        private void Fill()
        {
            var p = F<StackPanel>("Agreement"); foreach (string raw in Work.Text().Split('\n'))
            {
                string l = raw.Trim(); if (l.Length == 0) continue; bool h = l.StartsWith("# "); var t = new TextBlock { Text = h ? l.Substring(2) : l, LineHeight = h ? 24 : 21, Margin = new Thickness(0, h ? 16 : 0, 0, h ? 5 : 8) };
                if (h) { t.FontSize = 17; t.FontWeight = FontWeights.SemiBold; } else t.Foreground = new SolidColorBrush(Color.FromRgb(0xC6, 0xCD, 0xD7)); p.Children.Add(t);
            }
        }

        public void Show(int n)
        {
            bool open = _page == 0; _page = n; Bad(null); bool start = n == 0; var panel = F<Border>("Panel"); panel.Visibility = start ? Visibility.Collapsed : Visibility.Visible; F<StackPanel>("Start").Visibility = start ? Visibility.Visible : Visibility.Collapsed; F<TextBlock>("By").Visibility = start ? Visibility.Collapsed : Visibility.Visible;
            for (int i = 1; i < 5; i++) F<FrameworkElement>("P" + i).Visibility = i == n ? Visibility.Visible : Visibility.Collapsed;
            var st = F<StackPanel>("Steps"); st.Children.Clear(); st.Visibility = start || _remove ? Visibility.Collapsed : Visibility.Visible; string[] names = { "Соглашение", "Папка и ярлыки", "Готово" };
            for (int i = 0; i < 3; i++)
            {
                bool on = i + 1 == n; var g = new Grid { Height = 42 }; if (on) g.Children.Add(new System.Windows.Shapes.Rectangle { Width = 4, Height = 22, HorizontalAlignment = HorizontalAlignment.Left, Fill = (Brush)W.FindResource("Fire") });
                g.Children.Add(new TextBlock { Text = names[i], FontSize = 21, Margin = new Thickness(18, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Foreground = on ? (Brush)W.FindResource("Fire") : new SolidColorBrush(i + 1 < n ? Color.FromRgb(0xD3, 0xD7, 0xDE) : Color.FromRgb(0x8D, 0x98, 0xA8)) }); st.Children.Add(g);
            }
            var go = F<Button>("Go"); var back = F<Button>("Back"); go.IsEnabled = n != 1 || F<CheckBox>("Agree").IsChecked == true; go.Content = n == 1 ? "Дальше" : n == 2 ? (_found.Length > 0 ? "Обновить" : "Установить") : n == 3 ? (_gone ? "Закрыть" : "Открыть лаунчер") : "Удалить"; back.Content = n == 4 ? "Отмена" : "Назад"; back.Visibility = n == 3 ? Visibility.Collapsed : Visibility.Visible;
            if (n == 4)
            {
                string game = Work.GameDir(_found); bool has = game.Length > 0 && Directory.Exists(game); F<TextBlock>("GoneWhat").Text = _found.Length > 0 ? "Удалятся программа из папки " + _found + " и её ярлыки." : "Установленный лаунчер не найден. Удалится только запись в списке программ.";
                F<TextBlock>("GoneGame").Text = has ? "Они лежат в папке " + game + ". Если больше не нужны, удали эту папку вручную." : "Папку игры лаунчер не удаляет."; F<Button>("OpenGame").Visibility = has ? Visibility.Visible : Visibility.Collapsed; back.Focus();
            }
            if (n == 1) F<ScrollViewer>("Scroll").Focus(); if (n == 2 || n == 3) go.Focus();
            if (open && !start && W.IsVisible && SystemParameters.ClientAreaAnimation) { var m = new TranslateTransform(); panel.RenderTransform = m; m.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(60, 0, TimeSpan.FromMilliseconds(190)) { EasingFunction = new QuadraticEase() }); panel.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150))); }
        }
        private void Bad(string text) { var e = F<TextBlock>("Error"); e.Text = text ?? ""; e.Visibility = text == null ? Visibility.Collapsed : Visibility.Visible; }

        private void Browse()
        {
            using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Папка для лаунчера Silent Bearing" }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            { string p = d.SelectedPath; bool own = File.Exists(Path.Combine(p, Work.Exe)) || Path.GetFileName(p).Replace(" ", "").Equals("SilentBearing", StringComparison.OrdinalIgnoreCase); F<TextBox>("Dir").Text = own ? p : Path.Combine(p, "Silent Bearing"); }
        }

        public async void Next()
        {
            if (_page == 1) { Show(2); return; }
            if (_page == 3) { if (!_gone) try { Process.Start(new ProcessStartInfo(Path.Combine(_dir, Work.Exe)) { UseShellExecute = true, WorkingDirectory = _dir }); } catch (Exception e) { Bad("Лаунчер не открылся: " + e.Message); return; } W.Close(); return; }
            await Do();
        }
        internal async Task Do()
        {
            Bad(null); var go = F<Button>("Go"); go.IsEnabled = false; string bad = null; bool desk = F<CheckBox>("OnDesk").IsChecked == true, menu = F<CheckBox>("OnMenu").IsChecked == true, forget = F<CheckBox>("Forget").IsChecked == true; string typed = F<TextBox>("Dir").Text;
            var t = new TaskCompletionSource<bool>(); var th = new System.Threading.Thread(() => { try { if (_remove) { Work.Remove(_found, forget); } else { _dir = Work.Clean(typed); Work.Install(_dir, desk, menu); } } catch (Exception e) { bad = e.Message; } t.SetResult(true); }); th.SetApartmentState(System.Threading.ApartmentState.STA); th.Start(); await t.Task; go.IsEnabled = true; if (bad != null) { Bad(bad); return; }
            _gone = _remove; F<TextBlock>("DoneTitle").Text = _remove ? "Лаунчер удалён" : _found.Length > 0 ? "Лаунчер обновлён" : "Лаунчер установлен"; F<StackPanel>("Next").Visibility = _remove || _found.Length > 0 ? Visibility.Collapsed : Visibility.Visible;
            F<TextBlock>("DoneText").Text = _remove ? (forget ? "Настройки, ключ и вход Ely.by тоже удалены. " : "Настройки остались на случай, если поставишь лаунчер снова. ") + "Игра и миры на месте." : "Он лежит в папке " + _dir + (desk ? ", ярлык на рабочем столе." : menu ? ", ярлык в меню «Пуск»." : "."); Show(3);
        }
        internal bool Gone { get { return _gone; } } internal string Dir { get { return _found; } }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] a)
        {
            var app = new Application(); app.DispatcherUnhandledException += (s, e) => { MessageBox.Show(e.Exception.Message, "Silent Bearing", MessageBoxButton.OK, MessageBoxImage.Error); e.Handled = true; };
#if TEST
            if (Test.Run(app, a)) return;
#endif
            bool remove = a.Contains("/uninstall") || Path.GetFileName(Work.Me).Equals(Work.Un, StringComparison.OrdinalIgnoreCase); var w = new Setup(remove); app.Run(w.W);
            if (w.Gone && w.Dir.Length > 0) Work.Last(w.Dir);
        }
    }
}
