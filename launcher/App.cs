using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

[assembly: AssemblyTitle("Silent Bearing Launcher")]
[assembly: AssemblyDescription("Лаунчер сборки Silent Bearing, Minecraft 1.21.1 NeoForge")]
[assembly: AssemblyCompany("HAsh1c")]
[assembly: AssemblyProduct("Silent Bearing")]
[assembly: AssemblyCopyright("© 2026 HAsh1c")]
[assembly: AssemblyVersion("6.1.1.0")]
[assembly: AssemblyFileVersion("6.1.1.0")]

namespace SilentBearing
{
    internal class LogLine { public string Text; public Brush Ink; public override string ToString() { return Text; } }
    internal class ModFile { public string Name, Path; public bool On; public long Size; }
    internal class WorldDir { public string Name, Path; public DateTime When; public long Size; }

    internal partial class Launcher
    {
        private readonly Window W; private readonly LauncherConfig _cfg; private readonly Air _air = new Air(); private readonly SkinView _skin = new SkinView();
        private readonly int _pcRam = NativeMethods.GetTotalRamGb(); private readonly Stopwatch _clock = Stopwatch.StartNew(); private double _last;
        private int _page; private bool _busy, _installed, _key; private string _keyText = "Проверяю ключ"; private byte[] _beta; private CancellationTokenSource _stop, _ely; private ReleaseInfo _rel; private string _news = ""; private ReleaseAsset _setup; private Version _setupVer, _later; private Action _next; private bool _loading = true;
        private readonly List<LogLine> _log = new List<LogLine>(); private readonly ObservableCollection<LogLine> _shown = new ObservableCollection<LogLine>(); private string _kind = "all";
        private readonly List<ModFile> _mods = new List<ModFile>(); private readonly List<WorldDir> _worlds = new List<WorldDir>(); private readonly List<string> _typed = new List<string>(); private int _typedAt; private string _tailPath = ""; private long _tailAt; private Process _game;

        // ---- controls from Ui.xaml
        private T F<T>(string n) where T : class { var x = W.FindName(n) as T; if (x == null) throw new Exception("Нет элемента " + n); return x; }
        private Button Bt(string n, Action a) { var b = F<Button>(n); b.Click += (s, e) => a(); return b; }
        private TextBlock Tx(string n) { return F<TextBlock>(n); }
        private Brush Ink(string k) { return (Brush)W.FindResource(k); }
        private static Stream Res(string n) { return Assembly.GetExecutingAssembly().GetManifestResourceStream(n); }
        private static BitmapImage Pic(Stream s) { using (s) { var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze(); return b; } }

        public Launcher(LauncherConfig cfg)
        {
            _cfg = cfg; using (Stream s = Res("Ui.xaml")) W = (Window)XamlReader.Load(s);
            W.Icon = Pic(Res("icon.png")); F<Image>("Logo").Source = Pic(Res("logo.png")); F<Image>("BgLow").Source = Pic(Res("camp_low.jpg")); F<Image>("BgHigh").Source = Pic(Res("camp_high.jpg"));
            F<Border>("Air").Child = _air; F<Border>("SkinBox").Child = _skin; F<ListBox>("LogList").ItemsSource = _shown;
            Shell(); Home(); Settings(); Account(); Mods(); Journal(); _loading = false; Background(); Profile(); Refresh();
            Log("Silent Bearing, лаунчер " + SelfUpdate.Mine.ToString(3) + ". Память компьютера: " + _pcRam + " ГБ, игре: " + _cfg.RamGb + " ГБ.");
        }

        private void Shell()
        {
            for (int i = 0; i < 5; i++) { int n = i; F<RadioButton>("Nav" + i).Checked += (s, e) => Go(n); }
            Bt("WClose", W.Close); Bt("WMin", () => W.WindowState = WindowState.Minimized); Bt("WMax", Max); Bt("Me", () => Go(2));
            W.StateChanged += (s, e) => { F<Border>("Root").Padding = W.WindowState == WindowState.Maximized ? new Thickness(7) : new Thickness(0); };
            W.PreviewKeyDown += (s, e) => { if (e.Key == Key.F11) Max(); else if (e.Key == Key.Escape) { if (_answer != null) Answer(false); else if (_page != 0) Go(0); } };
            W.Closing += (s, e) => { if (!_busy) return; e.Cancel = true; Closing(); };
            W.Closed += (s, e) => { if (_stop != null) _stop.Cancel(); if (_ely != null) _ely.Cancel(); };
            CompositionTarget.Rendering += (s, e) =>
            {
                double t = _clock.Elapsed.TotalSeconds; if (t - _last < 1 / 32.0) return; double dt = Math.Min(.1, t - _last); _last = t;
                if (W.WindowState == WindowState.Minimized || !W.IsVisible) return;
                if (_page == 2) { _skin.Step(dt); return; } if (_page != 0) return;
                _air.Time += dt; _air.InvalidateVisual(); double a = _air.Time; F<Image>("BgHigh").Opacity = Math.Max(.1, Math.Min(1, .52 + .2 * Math.Sin(a * 5.3) + .14 * Math.Sin(a * 11.7 + 1) + .1 * Math.Sin(a * 2.1)));
            };
        }

        private async void Closing()
        {
            if (!await Ask("Прервать установку?", "Скачанные файлы останутся. В следующий раз загрузка продолжится с этого места.", "Прервать и выйти", "Продолжить установку")) return;
            _busy = false; if (_stop != null) _stop.Cancel(); W.Close();
        }
        private void Max() { W.WindowState = W.WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized; }

        public void Go(int n)
        {
            _page = n; F<RadioButton>("Nav" + n).IsChecked = true; var p = F<Border>("Panel"); bool open = p.Visibility == Visibility.Visible;
            p.Visibility = n == 0 ? Visibility.Collapsed : Visibility.Visible; F<Grid>("HomePage").Visibility = n == 0 ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 1; i < 5; i++) F<FrameworkElement>("Page" + i).Visibility = i == n ? Visibility.Visible : Visibility.Collapsed;
            if (n == 3) LoadFiles(); if (n == 4) Tail();
            if (n == 0 || !SystemParameters.ClientAreaAnimation) return;
            if (!open) { var m = new TranslateTransform(); p.RenderTransform = m; m.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(60, 0, TimeSpan.FromMilliseconds(190)) { EasingFunction = new QuadraticEase() }); p.BeginAnimation(UIElement.OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150))); }
        }

        private TaskCompletionSource<bool> _answer;
        public Task<bool> Ask(string title, string text, string yes, string no)
        {
            if (_answer != null) _answer.TrySetResult(false); var t = _answer = new TaskCompletionSource<bool>();
            Tx("AskTitle").Text = title; Tx("AskText").Text = text; F<Button>("AskYes").Content = yes; var b = F<Button>("AskNo"); b.Content = no; b.Visibility = no == null ? Visibility.Collapsed : Visibility.Visible;
            F<Grid>("Modal").Visibility = Visibility.Visible; F<Button>("AskYes").Focus(); return t.Task;
        }
        private void Answer(bool v) { F<Grid>("Modal").Visibility = Visibility.Collapsed; var a = _answer; _answer = null; if (a != null) a.TrySetResult(v); }

        private void Open(string url) { try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); } catch (Exception e) { Log("[ERROR] Не открылось: " + e.Message); } }
        private void OpenDir(string sub) { try { string p = Path.Combine(_cfg.Dir, sub); Directory.CreateDirectory(p); Process.Start("explorer.exe", "\"" + p + "\""); } catch (Exception e) { Log("[ERROR] Папка не открылась: " + e.Message); } }

        // ---- main page
        private void Home()
        {
            Bt("Play", OnPlay); Bt("Check", () => OnCheck(false)); Bt("Folder", () => OpenDir("")); Bt("AskYes", () => Answer(true)); Bt("AskNo", () => Answer(false));
            Bt("Site", () => Open("https://hash1c.github.io/the-lost-soul-modpack/")); Bt("Tg", () => Open("https://t.me/Of_SilentBearing")); Bt("Dc", () => Open("https://discord.gg/2VVnWUjtnh"));
            Bt("NewsNo", OnLater); Bt("NewsYes", OnNews);
        }

        private void Say(string text, double pct)
        {
            if (!W.Dispatcher.CheckAccess()) { W.Dispatcher.BeginInvoke(new Action(() => { if (_busy) Say(text, pct); })); return; }
            int c = text.IndexOf(": ", StringComparison.Ordinal); Tx("State").Text = c > 0 ? text.Substring(0, c) : text; Tx("StateSub").Text = c > 0 ? char.ToUpper(text[c + 2]) + text.Substring(c + 3) : " ";
            var b = F<ProgressBar>("Bar"); b.Visibility = Visibility.Visible; b.Value = Math.Max(0, pct);
        }

        private void Refresh()
        {
            if (_busy) return; string why; _installed = ModpackEngine.IsModpackInstalled(_cfg.Dir, out why); string tag = Installer.Get(Installer.Versions(_cfg.Dir), "release_tag"); bool other = _installed && Installer.Channel(_cfg.Dir) != _cfg.Channel; Channels();
            F<ProgressBar>("Bar").Visibility = Visibility.Collapsed; var play = F<Button>("Play"); play.IsEnabled = true; play.Background = Ink("Fire"); F<Button>("Check").IsEnabled = true;
            string set = _cfg.RamGb + " ГБ памяти, графика «" + PerformancePresets.GetShortLabel(_cfg.PerfPreset) + "»";
            if (!_key) { play.Content = "Ввести ключ"; Tx("State").Text = "Нужен ключ доступа"; Tx("StateSub").Text = _keyText; }
            else if (other) { play.Content = "Установить"; Tx("State").Text = _cfg.Channel == "beta" ? "Выбрана бета" : "Выбрана обычная сборка"; Tx("StateSub").Text = "Скачаются только файлы, которые отличаются"; }
            else if (_installed) { play.Content = "Играть"; Tx("State").Text = tag.Length > 0 && tag != "latest" ? "Готово, сборка " + tag : "Готово к запуску"; Tx("StateSub").Text = set; }
            else { play.Content = "Установить"; Tx("State").Text = "Сборка не установлена"; Tx("StateSub").Text = _cfg.Dir; }
            var k = Tx("KeyState"); k.Text = _keyText; k.Foreground = Ink(_key ? "Good" : "Bad"); Profile();
        }

        private async Task CheckKey()
        {
            if (string.IsNullOrWhiteSpace(_cfg.LicenseKey)) { _key = false; _beta = null; _keyText = "Ключ не введён"; Refresh(); return; }
            var r = await Task.Run(() => AuthService.CheckLicense(_cfg.LicenseKey, _cfg.Nick)); KeyIs(r);
        }

        private void KeyIs(LicenseResult r)
        {
            _key = r.Valid; _keyText = r.Valid ? "Ключ активен" + Until(r.ExpiresInfo) : string.IsNullOrEmpty(r.Error) ? "Ключ недействителен" : r.Error; _beta = r.Valid ? r.BetaKey : null; Log("Ключ: " + _keyText);
            // access to the beta has ended: back to the normal version
            if (r.Valid && _beta == null && _cfg.Channel == "beta") { _cfg.Channel = "normal"; _cfg.Save(); Log("[WARN] Доступ к бете закончился, выбрана обычная сборка"); }
            Refresh();
        }
        internal static string Until(string s)
        {
            DateTime t; long n; if (string.IsNullOrEmpty(s)) return "";
            if (long.TryParse(s, out n) && n > 1000000000) t = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(n > 100000000000 ? n / 1000 : n).ToLocalTime();
            else if (s.Length < 10 || !char.IsDigit(s[0]) || !DateTime.TryParse(s, System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.AdjustToUniversal | System.Globalization.DateTimeStyles.AssumeUniversal, out t)) return ""; else t = t.ToLocalTime();
            return t.Year > 2090 ? "" : " до " + t.ToString("dd.MM.yyyy HH:mm");
        }

        // ---- normal version or beta: the choice is visible only to those who were given access
        private void Channels()
        {
            F<StackPanel>("ChannelBox").Visibility = _beta != null ? Visibility.Visible : Visibility.Collapsed; bool b = _cfg.Channel == "beta";
            var p = F<WrapPanel>("Channels"); if (p.Children.Count == 0) { Chip(p, "channel", "Обычная", !b, () => Switch("normal")); Chip(p, "channel", "Бета", b, () => Switch("beta")); }
            ((RadioButton)p.Children[0]).IsChecked = !b; ((RadioButton)p.Children[1]).IsChecked = b; p.IsEnabled = !_busy;
            Tx("ChannelText").Text = b ? "Тестовая сборка: новое появляется сразу, бывают ошибки. Миры у беты свои." : "Проверенная сборка, такая же, как у всех игроков.";
        }
        private async void Switch(string c)
        {
            if (_busy || c == _cfg.Channel) { Channels(); return; } if (c == "beta" && _beta == null) { Channels(); return; }
            bool yes = await Ask(c == "beta" ? "Перейти на бету?" : "Вернуться на обычную?", "Скачаются только файлы, которые отличаются. Миры у каждой версии свои: нынешние никуда не денутся и вернутся, когда вернёшься на эту версию.", "Перейти", "Отмена");
            if (!yes || _busy) { Channels(); return; } _cfg.Channel = c; _cfg.Save(); Log("Версия сборки: " + (c == "beta" ? "бета" : "обычная")); Refresh(); Go(0); if (_installed && await KeyOk() && _cfg.Channel == c) await Install(false);
        }

        /// <summary>The key is checked again before every start and every installation.</summary>
        private async Task<bool> KeyOk()
        {
            if (_key && !string.IsNullOrWhiteSpace(_cfg.LicenseKey)) { Tx("State").Text = "Проверяю ключ"; await CheckKey(); if (_key) return true; }
            Go(2); F<TextBox>("Key").Focus(); return false;
        }

        private async void OnPlay()
        {
            if (_busy) { if (_stop != null) _stop.Cancel(); return; }
            _cfg.Save(); F<Button>("Play").IsEnabled = false; bool ok = await KeyOk(); F<Button>("Play").IsEnabled = true; if (!ok) return;
            string why; if (ModpackEngine.IsModpackInstalled(_cfg.Dir, out why) && Installer.Channel(_cfg.Dir) == _cfg.Channel) await Start(); else await Install(false);
        }

        private async Task Start(bool again = false)
        {
            if (Game() != null && !await Ask("Игра уже запущена", "Запустить ещё одну? Памяти понадобится вдвое больше.", "Запустить", "Не надо")) { Refresh(); return; }
            string bad = null; Begin(false);
            try
            {
                var ct = _stop.Token; await Task.Run(() => ModpackEngine.EnsureJava21(_cfg.Dir, Log, (t, p) => Say(t, p), ct));
                await Task.Run(() => Warm.Files(_cfg.Dir, (t, p) => Say(t, p), ct)); Say("Запускаю игру: первые секунды окна может не быть", 100); Process g = await Task.Run(() => ModpackEngine.LaunchMinecraft(_cfg, Log)); _game = g;
                if (g != null) { Log("[OK] Игра запущена, процесс " + g.Id); End(); W.WindowState = WindowState.Minimized; if (_cfg.CloseOnLaunch && !await Task.Run(() => { try { return g.WaitForExit(150000); } catch { return false; } })) { W.Close(); return; } Watch(g, again); return; }
            }
            catch (OperationCanceledException) { }
            catch (Exception e) { bad = e.Message; Log("[ERROR] Запуск: " + bad); }
            End(); if (bad != null) await Ask("Игра не запустилась", bad, "Понятно", null);
        }

        private async void Watch(Process g, bool again)
        {
            int code = 0; await Task.Run(() => { try { g.WaitForExit(); code = g.ExitCode; } catch { } }); _game = null; Log("Игра закрыта, код " + code); if (code == 0) { if (_cfg.CloseOnLaunch) W.Close(); return; }
            if (code == Warm.GuardCode && !again && Warm.Late(_cfg.Dir)) { Log("Игра грузилась дольше минуты, и защита сборки её не пустила. Запускаю ещё раз, теперь будет быстрее"); await Start(true); return; }
            W.WindowState = WindowState.Normal; W.Activate(); if (await Ask("Игра закрылась с ошибкой", "Могу посмотреть логи и найти причину.", "Показать причину", "Закрыть")) { Go(4); Why(); }
        }

        private void Begin(bool install)
        {
            _busy = true; _stop = new CancellationTokenSource(); F<Button>("Check").IsEnabled = false; F<Border>("News").Visibility = Visibility.Collapsed; foreach (string n in new[] { "Browse", "Dir", "Verify", "World" }) F<Control>(n).IsEnabled = false;
            var p = F<Button>("Play"); p.Content = "Отменить"; p.Background = new SolidColorBrush(Color.FromRgb(0xC9, 0xCF, 0xD8)); if (!install) p.IsEnabled = false;
        }
        private void End() { _busy = false; var s = _stop; _stop = null; if (s != null) s.Dispose(); foreach (string n in new[] { "Browse", "Dir", "Verify", "World" }) F<Control>(n).IsEnabled = true; Refresh(); }

        private async Task Install(bool check)
        {
            if (Game() != null) { await Ask("Сначала закрой игру", "Пока игра запущена, её файлы заняты, обновить их нельзя.", "Понятно", null); return; }
            Begin(true); string bad = null; bool done = false; var ct = _stop.Token; string dir = _cfg.Dir; bool world = _cfg.DownloadWorld; string ch = _cfg.Channel; byte[] bk = _beta;
            try
            {
                Say("Смотрю последний релиз", 0);
                await Task.Run(() => { ReleaseInfo r = ModpackEngine.FetchRelease(ch, bk); _rel = r; ct.ThrowIfCancellationRequested(); new Installer(dir, Log, Say, ct).Install(r, world, check); }); done = true; Log("[OK] Сборка готова: " + dir);
            }
            catch (OperationCanceledException) { Log("Остановлено. Скачанное сохранено, загрузка продолжится с этого места."); }
            catch (Exception e) { if (ct.IsCancellationRequested) Log("Остановлено. Скачанное сохранено."); else { bad = e.Message; Log("[ERROR] Установка: " + bad); } }
            End(); if (bad != null) await Ask("Установка не закончена", bad + "\n\nСкачанные файлы сохранены. Нажми «Установить» или «Проверить обновления», загрузка продолжится.", "Понятно", null);
            else if (done && check) await Ask("Файлы проверены", "Все файлы сборки на месте.", "Хорошо", null);
        }

        private async void OnCheck(bool quiet)
        {
            if (_busy) return; F<Button>("Check").IsEnabled = false; if (!quiet) Tx("State").Text = "Смотрю последний релиз"; string ch = _cfg.Channel; byte[] bk = _beta; ReleaseInfo r = await Task.Run(() => { try { return ModpackEngine.FetchRelease(ch, bk); } catch (Exception e) { Log("[WARN] " + e.Message); return new ReleaseInfo { Tag = "latest" }; } }); _rel = r; if (_busy) return; F<Button>("Check").IsEnabled = true; Refresh();
            if (r.Tag == "latest") { Log("[WARN] GitHub не ответил, версию узнать не удалось"); if (!quiet) await Ask("Не удалось проверить", "GitHub сейчас не отвечает. Попробуй позже.", "Понятно", null); return; }
            string tag = Installer.Get(Installer.Versions(_cfg.Dir), "release_tag"); bool upd = _installed && Installer.HasUpdate(r, _cfg.Dir, _cfg.DownloadWorld); Log("Сборка на диске: " + (tag.Length > 0 ? tag : "неизвестно") + ", на GitHub: " + r.Tag);
            Action pack = () => Tell("pack", tag == r.Tag ? "Файлы сборки " + tag + " обновились" : "Вышла сборка " + r.Tag, (tag.Length > 0 && tag != r.Tag ? "Сейчас стоит " + tag + ". " : "") + "Скачаются только изменённые файлы. Миры и твои настройки останутся.", "Обновить");
            // the launcher goes first: a new pack may need it
            Version v = null; ReleaseAsset s = null; try { s = await Task.Run(() => { Version q; ReleaseAsset a = SelfUpdate.Look(out q); v = q; return a; }); } catch (Exception e) { Log("[WARN] Новый лаунчер: " + e.Message); } if (_busy) return;
            if (s != null && !(quiet && v == _later)) { NewLauncher(s, v, upd ? pack : null); return; }
            if (upd) pack();
            else if (!quiet && _installed) { if (await Ask("Обновлений нет", "Стоит последняя сборка, " + r.Tag + ". Если игра ведёт себя странно, можно проверить файлы и докачать повреждённые.", "Проверить файлы", "Закрыть") && await KeyOk()) await Install(true); }
            else if (!quiet) await Ask("Сборка ещё не установлена", "Последняя версия: " + r.Tag + ". Нажми «Установить» слева.", "Понятно", null);
        }

        private void NewLauncher(ReleaseAsset s, Version v, Action next)
        {
            _setup = s; _setupVer = v; _next = next; Log("Новый лаунчер: " + v + ", стоит " + SelfUpdate.Mine);
            Tell("self", "Вышел лаунчер " + v, "Сейчас стоит " + SelfUpdate.Mine + ". Скачается установщик, " + Installer.Mb(s.Size) + ", и откроется сам. Ник, ключ и настройки сохранятся.", "Скачать");
        }
        private void Tell(string kind, string title, string text, string yes) { _news = kind; Tx("NewsTitle").Text = title; Tx("NewsText").Text = text; F<Button>("NewsYes").Content = yes; F<Border>("News").Visibility = Visibility.Visible; }
        private void OnLater() { F<Border>("News").Visibility = Visibility.Collapsed; if (_news != "self") return; _later = _setupVer; Action n = _next; _next = null; if (n != null) n(); }
        private async void OnNews()
        {
            F<Border>("News").Visibility = Visibility.Collapsed; if (_busy) return;
            if (_news == "pack") { if (await KeyOk()) await Install(false); return; }
            string bad = null; bool go = false; Begin(true); Say("Скачиваю установщик", 0); var ct = _stop.Token; ReleaseAsset a = _setup; Version v = _setupVer;
            try { string f = await Task.Run(() => SelfUpdate.Fetch(a, v, (n, all) => Say("Скачиваю установщик: " + Installer.Mb(n) + " из " + Installer.Mb(a.Size), a.Size > 0 ? n * 100.0 / a.Size : 0), ct)); ct.ThrowIfCancellationRequested(); _cfg.Save(); SelfUpdate.Run(f, _cfg.Dir); go = true; }
            catch (OperationCanceledException) { Log("Обновление лаунчера отменено"); } catch (Exception e) { bad = e.Message; Log("[ERROR] Обновление лаунчера: " + bad); }
            End(); if (go) W.Close(); else if (bad != null) await Ask("Лаунчер не обновился", bad, "Понятно", null);
        }
        // ---- settings
        private RadioButton Chip(Panel p, string group, string text, bool on, Action pick) { var r = new RadioButton { Style = (Style)W.FindResource("Chip"), GroupName = group, Content = text, IsChecked = on }; r.Click += (s, e) => pick(); p.Children.Add(r); return r; }

        private void Settings()
        {
            var dir = F<TextBox>("Dir"); dir.Text = _cfg.Dir; Action apply = () => { string d = dir.Text.Trim().Trim('"'); if (d.Length == 0 || d == _cfg.Dir) { dir.Text = _cfg.Dir; return; } try { d = Path.GetFullPath(d); } catch { dir.Text = _cfg.Dir; return; } _cfg.Dir = d; dir.Text = d; _cfg.Save(); Log("Папка игры: " + d); Refresh(); };
            dir.LostKeyboardFocus += (s, e) => apply(); dir.KeyDown += (s, e) => { if (e.Key == Key.Enter) apply(); };
            Bt("Browse", () => { using (var d = new System.Windows.Forms.FolderBrowserDialog { Description = "Папка для Silent Bearing", SelectedPath = Directory.Exists(_cfg.Dir) ? _cfg.Dir : "" }) if (d.ShowDialog() == System.Windows.Forms.DialogResult.OK) { dir.Text = d.SelectedPath; apply(); } });
            var ram = F<Slider>("Ram"); ram.Minimum = _pcRam <= 4 ? 2 : 4; ram.Maximum = Math.Max(ram.Minimum, _pcRam - 2); ram.Value = Math.Max(ram.Minimum, Math.Min(ram.Maximum, _cfg.RamGb)); _cfg.RamGb = (int)ram.Value; RamText();
            ram.ValueChanged += (s, e) => { if (_loading) return; _cfg.RamGb = (int)ram.Value; _cfg.Save(); RamText(); Refresh(); };
            var box = F<WrapPanel>("Presets"); foreach (PerformancePresetInfo i in PerformancePresets.All) { PerformancePresetInfo p = i; RadioButton r = Chip(box, "preset", p.Title, p.Id == _cfg.PerfPreset, () => Preset(p.Id)); r.MouseEnter += (s, e) => Describe(p.Id); r.MouseLeave += (s, e) => Describe(_cfg.PerfPreset); } Describe(_cfg.PerfPreset);
            var eff = F<WrapPanel>("Effects"); string[,] all = { { "snow", "Снег" }, { "rain", "Дождь" }, { "blowout", "Искры" }, { "fireflies", "Светлячки" }, { "none", "Ничего" } }; for (int i = 0; i < 5; i++) { string id = all[i, 0]; Chip(eff, "effect", all[i, 1], id == _cfg.LiveBgEffect, () => { _cfg.LiveBgEffect = id; _cfg.Save(); Background(); }); }
            Bt("BgPick", () => { var d = new Microsoft.Win32.OpenFileDialog { Title = "Картинка для фона", Filter = "Картинки|*.jpg;*.jpeg;*.png;*.bmp;*.gif" }; if (d.ShowDialog(W) == true) { _cfg.CustomBgPath = d.FileName; _cfg.Save(); Background(); } }); Bt("Rules", () => Open("https://hash1c.github.io/the-lost-soul-modpack/agreement.html")); Bt("BgReset", () => { _cfg.CustomBgPath = ""; _cfg.Save(); Background(); });
            Tick("World", _cfg.DownloadWorld, v => _cfg.DownloadWorld = v); Tick("CloseIt", _cfg.CloseOnLaunch, v => _cfg.CloseOnLaunch = v);
        }
        private void Tick(string n, bool on, Action<bool> set) { var c = F<CheckBox>(n); c.IsChecked = on; c.Click += (s, e) => { set(c.IsChecked == true); _cfg.Save(); }; }
        private void RamText() { Tx("RamText").Text = _cfg.RamGb + " ГБ из " + _pcRam; Tx("RamNote").Text = _cfg.RamGb < 6 ? "Сборке будет тесно. Если компьютер позволяет, дай 6 или больше." : _cfg.RamGb > 12 ? "Больше 12 ГБ сборке не нужно, лишняя память только тормозит игру." : "Для этой сборки хватает 6–10 ГБ."; }
        private void Describe(string id)
        {
            if (string.IsNullOrEmpty(id) || id == "custom") { Tx("PresetFor").Text = "Сейчас твои настройки"; Tx("PresetText").Text = "Выбери вариант, и лаунчер настроит игру под компьютер. Управление, звук и язык не изменятся."; return; }
            PerformancePresetInfo p = PerformancePresets.GetById(id); Tx("PresetFor").Text = "Для " + p.Hardware; Tx("PresetText").Text = p.Description;
        }
        private void Preset(string id)
        {
            PerformancePresetInfo p = PerformancePresets.GetById(id); _cfg.PerfPreset = p.Id; var ram = F<Slider>("Ram"); if ((p.Id == "potato" && _cfg.RamGb > 6) || _cfg.RamGb < p.RecommendedRamGb) ram.Value = Math.Max(ram.Minimum, Math.Min(ram.Maximum, p.RecommendedRamGb)); _cfg.Save();
            try { Log(PerformancePresets.ApplyPreset(_cfg.Dir, p.Id, null)); } catch (Exception e) { Log("[ERROR] Графика: " + e.Message); Tx("PresetFor").Text = "Не применилось: " + e.Message; return; } Describe(p.Id); Refresh();
        }
        private void Background()
        {
            var own = F<Image>("BgOwn"); own.Visibility = Visibility.Collapsed; own.Source = null; bool mine = false; string p = _cfg.CustomBgPath;
            if (!string.IsNullOrWhiteSpace(p) && File.Exists(p)) try { own.Source = Pic(new MemoryStream(File.ReadAllBytes(p))); own.Visibility = Visibility.Visible; mine = true; } catch (Exception e) { Log("[WARN] Картинка не открылась: " + e.Message); }
            _air.Camp = !mine; _air.Kind = _cfg.LiveBgEffect; _air.InvalidateVisual(); Tx("BgName").Text = mine ? Path.GetFileName(p) : "";
        }

        // ---- account
        private void Account()
        {
            Bt("Ely", OnEly); Bt("ElyOut", OnElyOut); Bt("ElyReg", () => Open("https://account.ely.by/register")); Bt("NickSave", OnNick); Bt("KeyGo", OnKey); Bt("KeyGet", () => Open("https://t.me/HAsh1c"));
            Bt("Hwid", () => { try { Clipboard.SetText(AuthService.GetHwid()); Tx("KeyState").Text = "Код устройства скопирован"; } catch { } }); Bt("SkinPick", OnSkin); Bt("SkinSite", () => Open("https://ely.by/skins")); Bt("SkinEly", () => { _cfg.UseCustomSkin = false; _cfg.Save(); LoadSkin(); });
            Bt("SkinArms", () => { _cfg.SkinSlim = !_cfg.SkinSlim; _cfg.Save(); _skin.Slim = _cfg.SkinSlim; Arms(); }); Arms(); _skin.Set(null, _cfg.SkinSlim); F<TextBox>("Nick").Text = _cfg.Nick; F<TextBox>("Nick").KeyDown += (s, e) => { if (e.Key == Key.Enter) OnNick(); };
            var k = F<TextBox>("Key"); k.Text = Hide(_cfg.LicenseKey); k.GotKeyboardFocus += (s, e) => { if (k.Text == Hide(_cfg.LicenseKey)) k.Text = _cfg.LicenseKey; }; k.LostKeyboardFocus += (s, e) => { if (k.Text == _cfg.LicenseKey) k.Text = Hide(_cfg.LicenseKey); }; k.KeyDown += (s, e) => { if (e.Key == Key.Enter) OnKey(); };
        }
        /// <summary>The key is not shown in full, so that it does not get into screenshots.</summary>
        private static string Hide(string k) { if (string.IsNullOrEmpty(k)) return ""; string[] p = k.Split('-'); for (int i = Math.Min(2, p.Length - 1); i < p.Length; i++) p[i] = new string('•', p[i].Length); return string.Join("-", p); }
        private void Arms() { F<Button>("SkinArms").Content = _cfg.SkinSlim ? "Руки: тонкие" : "Руки: обычные"; }
        private bool IsEly { get { return _cfg.AuthType == "ely" && !string.IsNullOrWhiteSpace(_cfg.AuthToken); } }
        private void Profile()
        {
            Tx("Who").Text = _cfg.Nick; Tx("WhoSub").Text = IsEly ? "Вход через Ely.by" : "Без аккаунта, скин виден только тебе"; F<Button>("ElyOut").Visibility = IsEly ? Visibility.Visible : Visibility.Collapsed; if (_ely == null) F<Button>("Ely").Content = IsEly ? "Сменить аккаунт" : "Войти через Ely.by";
            F<Button>("ElyReg").Visibility = IsEly ? Visibility.Collapsed : Visibility.Visible; F<Button>("Me").Content = _cfg.Nick;
        }

        private async void OnEly()
        {
            if (_ely != null) { _ely.Cancel(); return; }
            var c = _ely = new CancellationTokenSource(); F<Button>("Ely").Content = "Отменить вход"; Tx("WhoSub").Text = "Войди в Ely.by на открывшейся странице браузера"; ElyLoginResult r; try { r = await AuthService.LoginElyViaBrowserAsync(c.Token); } catch (OperationCanceledException) { r = new ElyLoginResult { Error = "Вход отменён" }; } _ely = null; Profile();
            if (!r.Ok) { Tx("WhoSub").Text = r.Error; return; }
            _cfg.Nick = r.Username; _cfg.AuthType = "ely"; _cfg.AuthToken = r.AccessToken; _cfg.AuthUuid = r.Uuid; _cfg.Save(); F<TextBox>("Nick").Text = r.Username; Profile(); Log("[OK] Вход через Ely.by: " + r.Username); await Rebind(); LoadSkin();
        }
        private async Task Rebind() { if (_key && !string.IsNullOrWhiteSpace(_cfg.LicenseKey)) await Task.Run(() => AuthService.ActivateLicense(_cfg.LicenseKey, _cfg.Nick)); }
        private void Leave() { if (_ely != null) _ely.Cancel(); _cfg.AuthType = "offline"; _cfg.AuthToken = ""; _cfg.AuthUuid = ""; _cfg.Save(); Profile(); }
        private void OnElyOut() { Leave(); Log("Выход из Ely.by"); LoadSkin(); }
        private async void OnNick()
        {
            string n = F<TextBox>("Nick").Text.Trim(); if (n == _cfg.Nick && !IsEly) return;
            if (!System.Text.RegularExpressions.Regex.IsMatch(n, "^[A-Za-z0-9_]{3,16}$")) { Tx("WhoSub").Text = "Ник: от 3 до 16 латинских букв, цифр или _"; return; }
            if (IsEly && !await Ask("Играть без аккаунта?", "Ты выйдешь из Ely.by, скин и вход на серверы по аккаунту перестанут работать.", "Выйти и сохранить ник", "Оставить как есть")) { F<TextBox>("Nick").Text = _cfg.Nick; return; }
            _cfg.Nick = n; Leave(); Log("Ник: " + n); await Rebind(); LoadSkin();
        }
        private async void OnKey()
        {
            string k = F<TextBox>("Key").Text.Trim(); if (k == Hide(_cfg.LicenseKey)) k = _cfg.LicenseKey; var s = Tx("KeyState"); if (k.Length == 0) { s.Text = "Введи ключ"; s.Foreground = Ink("Bad"); return; }
            var b = F<Button>("KeyGo"); b.IsEnabled = false; s.Text = "Проверяю ключ"; s.Foreground = Ink("Soft"); LicenseResult r = await Task.Run(() => AuthService.ActivateLicense(k, _cfg.Nick)); b.IsEnabled = true;
            if (r.Valid) { _cfg.LicenseKey = k; _cfg.Save(); F<TextBox>("Key").Text = Hide(k); } KeyIs(r);
        }
        private async void OnSkin()
        {
            var d = new Microsoft.Win32.OpenFileDialog { Title = "Скин Minecraft", Filter = "Скин|*.png" }; if (d.ShowDialog(W) != true) return; string bad = null;
            try
            {
                using (var b = SkinManager.LoadSkinBitmap(d.FileName))
                {
                    if (b == null || b.Width < 64 || (b.Height != b.Width && b.Height * 2 != b.Width)) bad = "Это не похоже на скин. Нужен PNG 64×64 или 64×32.";
                    else { Directory.CreateDirectory(_cfg.Dir); string to = Path.Combine(_cfg.Dir, "tls_custom_skin.png"); if (!string.Equals(Path.GetFullPath(d.FileName), Path.GetFullPath(to), StringComparison.OrdinalIgnoreCase)) File.Copy(d.FileName, to, true); _cfg.CustomSkinPath = to; _cfg.UseCustomSkin = true; _cfg.SkinSlim = SkinManager.DetectSlimModel(b); _cfg.Save(); }
                }
            }
            catch (Exception e) { bad = e.Message; }
            if (bad != null) await Ask("Скин не подошёл", bad, "Понятно", null); else LoadSkin();
        }
        private async void LoadSkin()
        {
            var t = Tx("SkinState");
            if (_cfg.UseCustomSkin && File.Exists(_cfg.CustomSkinPath)) { using (var b = SkinManager.LoadSkinBitmap(_cfg.CustomSkinPath)) _skin.Set(b, _cfg.SkinSlim); t.Text = "Свой скин"; Arms(); return; }
            if (IsEly)
            {
                t.Text = "Загружаю скин"; string n = _cfg.Nick, p = await Task.Run(() => SkinManager.TryDownloadElySkin(n, _cfg.Dir)); string old = Path.Combine(_cfg.Dir, "tls_ely_skin.png"); if (p == null && File.Exists(old)) p = old;
                if (p != null) using (var b = SkinManager.LoadSkinBitmap(p)) if (b != null) { _cfg.SkinSlim = SkinManager.DetectSlimModel(b); _skin.Set(b, _cfg.SkinSlim); t.Text = "Скин с Ely.by"; Arms(); return; }
            }
            _skin.Set(null, _cfg.SkinSlim); t.Text = "Обычный скин"; Arms();
        }

        public async void Awake() { LoadSkin(); SelfUpdate.Clean(); await CheckKey(); OnCheck(true); }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            AppDomain.CurrentDomain.UnhandledException += (s, e) => Fail(e.ExceptionObject as Exception);
            var app = new Application { ShutdownMode = ShutdownMode.OnMainWindowClose }; app.DispatcherUnhandledException += (s, e) => { Fail(e.Exception); e.Handled = app.MainWindow != null && app.MainWindow.IsVisible; };
#if TEST
            if (Test.Run(app, args)) return;
#endif
            var l = new Launcher(LauncherConfig.Load()); app.MainWindow = l.Window; l.Window.Loaded += (s, e) => l.Awake(); app.Run(l.Window);
        }
        private static void Fail(Exception e) { try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "launcher_error.log"), DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + e + "\r\n\r\n", Encoding.UTF8); } catch { } }
    }
}
