// Mods, worlds, folders and the journal with commands.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace SilentBearing
{
    internal partial class Launcher
    {
        public Window Window { get { return W; } }

        private void Mods()
        {
            F<TextBox>("ModFind").TextChanged += (s, e) => ShowMods(); Bt("Backup", OnBackup); Bt("Backups", () => OpenDir("backups")); Bt("Clean", OnClean); Bt("Verify", async () => { if (_busy) return; if (await KeyOk()) { Go(0); await Install(true); } });
            string[,] f = { { "Моды", "mods" }, { "Шейдеры", "shaderpacks" }, { "Ресурспаки", "resourcepacks" }, { "Скриншоты", "screenshots" }, { "Настройки", "config" }, { "Вылеты", "crash-reports" } };
            for (int i = 0; i < f.GetLength(0); i++) { string sub = f[i, 1]; var b = new Button { Content = f[i, 0], Style = (Style)W.FindResource("Link") }; b.Click += (s, e) => OpenDir(sub); F<WrapPanel>("Folders").Children.Add(b); }
            Tool("Галочка включает и выключает мод. Выключенные лежат в папке mods_disabled.");
        }
        private void Tool(string t) { Tx("ToolText").Text = t; }

        private static bool Locked(string name) { string n = name.ToLowerInvariant(); return n.StartsWith("tls_guard") || n.StartsWith("neoforge-"); }

        private async void LoadFiles() { await ReadFiles(); }
        private async Task ReadFiles()
        {
            string dir = _cfg.Dir; var mods = new List<ModFile>(); var worlds = new List<WorldDir>();
            await Task.Run(() =>
            {
                foreach (bool on in new[] { true, false }) try { var d = new DirectoryInfo(Path.Combine(dir, on ? "mods" : "mods_disabled")); if (d.Exists) foreach (FileInfo i in d.GetFiles("*.jar")) mods.Add(new ModFile { Name = i.Name, Path = i.FullName, On = on, Size = i.Length }); } catch { }
                try { var d = new DirectoryInfo(Path.Combine(dir, "saves")); if (d.Exists) foreach (DirectoryInfo w in d.GetDirectories()) { long z = 0; try { z = w.EnumerateFiles("*", SearchOption.AllDirectories).Sum(x => x.Length); } catch { } worlds.Add(new WorldDir { Name = w.Name, Path = w.FullName, When = w.LastWriteTime, Size = z }); } } catch { }
            });
            _mods.Clear(); _mods.AddRange(mods.OrderBy(m => m.Name, StringComparer.OrdinalIgnoreCase)); _worlds.Clear(); _worlds.AddRange(worlds.OrderByDescending(w => w.When)); ShowMods();
            var l = F<ListBox>("Worlds"); l.Items.Clear(); foreach (WorldDir w in _worlds) { var p = new StackPanel { Margin = new Thickness(0, 5, 0, 5) }; p.Children.Add(new TextBlock { Text = w.Name }); p.Children.Add(new TextBlock { Text = w.When.ToString("dd.MM.yyyy HH:mm") + ", " + Installer.Mb(w.Size), Foreground = Ink("Soft"), FontSize = 12.5 }); l.Items.Add(new ListBoxItem { Content = p, Tag = w }); }
            if (_worlds.Count > 0) l.SelectedIndex = 0; else l.Items.Add(new ListBoxItem { Content = new TextBlock { Text = "Миров пока нет", Foreground = Ink("Soft"), Margin = new Thickness(0, 6, 0, 6) }, IsEnabled = false });
        }

        private void ShowMods()
        {
            string q = F<TextBox>("ModFind").Text.Trim(); var l = F<ListBox>("Mods"); l.Items.Clear();
            foreach (ModFile m in _mods)
            {
                if (q.Length > 0 && m.Name.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0) continue; ModFile f = m;
                var c = new CheckBox { IsChecked = m.On, IsEnabled = !(m.On && Locked(m.Name)), Margin = new Thickness(0, 4, 0, 4), Content = new TextBlock { Text = m.Name, TextWrapping = TextWrapping.NoWrap, TextTrimming = TextTrimming.CharacterEllipsis, Foreground = Ink(m.On ? "Text" : "Soft"), ToolTip = m.Name + ", " + Installer.Mb(m.Size) } };
                c.Click += (s, e) => { string bad = Switch(f, c.IsChecked == true); if (bad != null) { c.IsChecked = f.On; Tool(bad); } else { ((TextBlock)c.Content).Foreground = Ink(f.On ? "Text" : "Soft"); Tool((f.On ? "Включён: " : "Выключен: ") + f.Name); Count(); } }; l.Items.Add(c);
            }
            if (_mods.Count == 0) l.Items.Add(new TextBlock { Text = "Моды появятся после установки сборки", Foreground = Ink("Soft"), Margin = new Thickness(0, 6, 0, 6) }); Count();
        }
        private void Count() { int on = _mods.Count(m => m.On); Tx("ModCount").Text = on + " включено" + (on < _mods.Count ? ", " + (_mods.Count - on) + " выключено" : ""); }

        /// <summary>Moves the mod between the folders; returns the reason when it cannot be done.</summary>
        private string Switch(ModFile m, bool on)
        {
            if (m.On == on) return null; if (!on && Locked(m.Name)) return "Без этого мода сборка не запустится: " + m.Name;
            try { string d = Path.Combine(_cfg.Dir, on ? "mods" : "mods_disabled"); Directory.CreateDirectory(d); string to = Path.Combine(d, m.Name); if (File.Exists(to)) return "Такой файл уже есть: " + to; File.Move(m.Path, to); m.Path = to; m.On = on; Log("Мод " + (on ? "включён: " : "выключен: ") + m.Name); return null; }
            catch (Exception e) { return "Не получилось. Если игра запущена, закрой её. " + e.Message; }
        }

        private async void OnBackup() { var i = F<ListBox>("Worlds").SelectedItem as ListBoxItem; var w = i != null ? i.Tag as WorldDir : null; if (w == null) { Tool("Сначала выбери мир."); return; } await SaveWorld(w); }
        private async Task SaveWorld(WorldDir w)
        {
            var b = F<Button>("Backup"); b.IsEnabled = false; Tool("Сохраняю копию мира «" + w.Name + "»"); string text; string dir = _cfg.Dir;
            try
            {
                text = await Task.Run(() =>
                {
                    string d = Path.Combine(dir, "backups"); Directory.CreateDirectory(d); string zip = Path.Combine(d, w.Name.Replace(" ", "_") + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".zip"); int locked = 0;
                    using (var z = ZipFile.Open(zip, ZipArchiveMode.Create)) foreach (string f in Directory.GetFiles(w.Path, "*", SearchOption.AllDirectories))
                    {
                        if (Path.GetFileName(f) == "session.lock") continue; // always busy while the game runs
                        try { using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite)) using (Stream o = z.CreateEntry(w.Name + "/" + f.Substring(w.Path.Length + 1).Replace('\\', '/'), CompressionLevel.Fastest).Open()) s.CopyTo(o); } catch (IOException) { locked++; }
                    }
                    if (locked > 0) { File.Delete(zip); throw new Exception("мир сейчас открыт в игре, выйди из него и повтори"); } return "Копия готова: " + Path.GetFileName(zip) + ", " + Installer.Mb(new FileInfo(zip).Length);
                }); Log("[OK] " + text);
            }
            catch (Exception e) { text = "Копия не сделана: " + e.Message; Log("[ERROR] " + text); }
            Tool(text); b.IsEnabled = true;
        }

        private async void OnClean()
        {
            Tool("Очищаю кэш"); string dir = _cfg.Dir; long size = 0; int n = 0;
            await Task.Run(() =>
            {
                var files = new List<string>(); foreach (string c in new[] { ".cache", "dynamic-data-pack-cache", "dynamic-resource-pack-cache" }) try { string p = Path.Combine(dir, c); if (Directory.Exists(p)) files.AddRange(Directory.GetFiles(p, "*", SearchOption.AllDirectories)); } catch { }
                try { string p = Path.Combine(dir, "logs"); if (Directory.Exists(p)) files.AddRange(Directory.GetFiles(p, "*.gz")); } catch { }
                foreach (string f in files) try { long z = new FileInfo(f).Length; File.Delete(f); size += z; n++; } catch { }
            });
            string t = n == 0 ? "Кэш уже пуст." : "Удалено файлов: " + n + ", освободилось " + Installer.Mb(size) + "."; Tool(t); Log("[OK] " + t);
        }

        // ---- journal
        private static readonly Brush Red = Paint(0xF2, 0x8C, 0x7C), Yellow = Paint(0xEF, 0xC0, 0x70), Green = Paint(0x93, 0xCF, 0x9C), Blue = Paint(0x9C, 0xC4, 0xEA), Grey = Paint(0xC2, 0xCA, 0xD5);
        private static Brush Paint(byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromRgb(r, g, b)); x.Freeze(); return x; }
        private static bool Has(string s, string w) { return s.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0; }
        private static bool IsBad(string s) { return Has(s, "ERROR") || Has(s, "FATAL") || Has(s, "Exception") || Has(s, "Caused by") || Has(s, "ЗАБЛОКИРОВАН"); }

        private void Journal()
        {
            var k = F<WrapPanel>("LogKinds"); Chip(k, "log", "Всё", true, () => Kind("all")); Chip(k, "log", "Ошибки", false, () => Kind("bad")); Chip(k, "log", "Предупреждения", false, () => Kind("warn")); F<TextBox>("LogFind").TextChanged += (s, e) => Kind(_kind);
            var t = new FrameworkElementFactory(typeof(TextBlock)); t.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding { Converter = new Pick(false) }); t.SetBinding(TextBlock.ForegroundProperty, new System.Windows.Data.Binding { Converter = new Pick(true) }); t.SetValue(TextBlock.TextWrappingProperty, TextWrapping.Wrap); F<ListBox>("LogList").ItemTemplate = new DataTemplate { VisualTree = t };
            Bt("Why", Why); Bt("LogClear", () => { _log.Clear(); _shown.Clear(); }); Bt("LogDir", () => OpenDir("logs")); Bt("Kill", OnKill); Bt("CmdGo", () => Run(F<TextBox>("Cmd").Text));
            Bt("LogCopy", () => { var l = F<ListBox>("LogList"); var x = l.SelectedItems.Count > 0 ? _shown.Where(i => l.SelectedItems.Contains(i)) : _shown; string s = string.Join("\r\n", x.Select(i => i.Text)); if (s.Length > 0) try { Clipboard.SetText(s); } catch { } });
            var c = F<TextBox>("Cmd"); c.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { Run(c.Text); e.Handled = true; }
                else if ((e.Key == Key.Up || e.Key == Key.Down) && _typed.Count > 0) { _typedAt = Math.Max(0, Math.Min(_typed.Count, _typedAt + (e.Key == Key.Up ? -1 : 1))); c.Text = _typedAt < _typed.Count ? _typed[_typedAt] : ""; c.CaretIndex = c.Text.Length; e.Handled = true; }
            };
            var tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) }; tick.Tick += (s, e) => { if (_page == 4) Tail(); }; tick.Start();
        }
        private class Pick : System.Windows.Data.IValueConverter { private readonly bool _ink; public Pick(bool i) { _ink = i; } public object Convert(object v, Type t, object p, System.Globalization.CultureInfo c) { var l = v as LogLine; return l == null ? null : _ink ? (object)l.Ink : l.Text; } public object ConvertBack(object v, Type t, object p, System.Globalization.CultureInfo c) { return null; } }

        private void Log(string s)
        {
            if (!W.Dispatcher.CheckAccess()) { W.Dispatcher.BeginInvoke(new Action<string>(Log), s); return; }
            Put(DateTime.Now.ToString("HH:mm:ss") + "  " + s);
        }
        private void Put(string s)
        {
            var l = new LogLine { Text = s, Ink = IsBad(s) ? Red : Has(s, "WARN") ? Yellow : Has(s, "[OK]") ? Green : s.StartsWith("> ") ? Blue : Grey }; _log.Add(l); if (_log.Count > 4000) _log.RemoveRange(0, 1000); if (!Fits(l)) return;
            _shown.Add(l); if (_shown.Count > 4000) _shown.RemoveAt(0); if (_page == 4) F<ListBox>("LogList").ScrollIntoView(l);
        }
        private bool Fits(LogLine l) { string q = F<TextBox>("LogFind").Text.Trim(); return (_kind == "all" || (_kind == "bad" && IsBad(l.Text)) || (_kind == "warn" && Has(l.Text, "WARN"))) && (q.Length == 0 || Has(l.Text, q)); }
        private void Kind(string k) { _kind = k; _shown.Clear(); foreach (LogLine l in _log.Where(Fits)) _shown.Add(l); if (_shown.Count > 0) F<ListBox>("LogList").ScrollIntoView(_shown[_shown.Count - 1]); }

        private void Tail()
        {
            Process g = Game(); string t = "Игра не запущена"; if (g != null) try { t = "Игра запущена, занимает " + Installer.Gb(g.WorkingSet64); } catch { } Tx("Live").Text = t;
            try
            {
                string p = Path.Combine(_cfg.Dir, "logs", "latest.log"); var i = new FileInfo(p); if (!i.Exists) return; if (p != _tailPath || i.Length < _tailAt) { _tailPath = p; _tailAt = Math.Max(0, i.Length - 6000); } if (i.Length == _tailAt) return;
                using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    f.Seek(_tailAt, SeekOrigin.Begin); var b = new byte[Math.Min(262144, f.Length - _tailAt)]; int n = f.Read(b, 0, b.Length), end = Array.LastIndexOf(b, (byte)10, Math.Max(0, n - 1)) + 1; if (end <= 0) return; // the last line is not finished yet
                    _tailAt += end; foreach (string l in Encoding.UTF8.GetString(b, 0, end).Split('\n')) if (l.Trim().Length > 0) Put(l.TrimEnd());
                }
            }
            catch { }
        }

        /// <summary>The game of this folder only: other Java programs are left alone.</summary>
        private Process Game()
        {
            try { if (_game != null && !_game.HasExited) return _game; } catch { }
            string dir; try { dir = Path.GetFullPath(_cfg.Dir).TrimEnd('\\') + "\\"; } catch { return null; }
            foreach (string n in new[] { "javaw", "java" }) foreach (Process p in Process.GetProcessesByName(n)) try { if (p.MainModule.FileName.StartsWith(dir, StringComparison.OrdinalIgnoreCase)) return p; } catch { }
            return null;
        }
        private async void OnKill()
        {
            Process g = Game(); if (g == null) { Log("Игра не запущена"); return; }
            if (!await Ask("Закрыть игру принудительно?", "Всё, что произошло после последнего сохранения мира, пропадёт.", "Закрыть игру", "Отмена")) return; try { g.Kill(); Log("[OK] Игра закрыта"); } catch (Exception e) { Log("[ERROR] " + e.Message); }
        }

        private static List<string> Lines(string p) { var l = new List<string>(); using (var f = new FileStream(p, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f, Encoding.UTF8)) { string s; while ((s = r.ReadLine()) != null) l.Add(s); } return l; }

        private void Why()
        {
            Log("Ищу причину вылета"); bool found = false; string p = Path.Combine(_cfg.Dir, "logs", "latest.log");
            if (File.Exists(p)) try
            {
                List<string> l = Lines(p); string end = string.Join("\n", l.Skip(Math.Max(0, l.Count - 200)));
                if (end.Contains("TLS Guard") && end.Contains("ЗАБЛОКИРОВАН")) { string r = Warm.Reason(p); Log("[ERROR] Защита сборки не пустила игру. " + (r.Contains("истёк") ? "Игра грузилась дольше минуты. Нажми «Играть» ещё раз, второй запуск быстрее." : r.Contains("HWID") ? "Ключ запуска выдан для другого компьютера. Нажми «Играть» здесь ещё раз." : (r.Length > 0 ? r + " " : "") + "Нажми «Играть» здесь ещё раз.")); found = true; }
                if (end.Contains("OutOfMemoryError")) { Log("[ERROR] Игре не хватило памяти. Добавь память в настройках, сейчас " + _cfg.RamGb + " ГБ."); found = true; }
                if (end.Contains("MixinApplyError") || end.Contains("MixinTransformerError")) { Log("[ERROR] Два мода мешают друг другу. Если недавно ставил новый мод, выключи его."); found = true; }
                if (end.Contains("DuplicateModsFoundException") || end.Contains("Duplicate mods")) { Log("[ERROR] Один мод лежит в двух версиях. Нажми «Проверить файлы» на странице «Моды и миры»."); found = true; }
                if (end.Contains("GLFW error 65542") || end.Contains("does not appear to support OpenGL")) { Log("[ERROR] Видеокарта не ответила. Обнови драйвер видеокарты."); found = true; }
                List<string> bad = l.Where(s => s.Contains("/ERROR]") || s.Contains("/FATAL]") || s.StartsWith("Caused by:")).ToList(); if (bad.Count > 0) { Put("Ошибок в логе: " + bad.Count + ". Последние:"); foreach (string s in bad.Skip(Math.Max(0, bad.Count - 6))) Put("  " + s.Trim()); }
            }
            catch (Exception e) { Log("[ERROR] Лог не прочитан: " + e.Message); }
            string c = Path.Combine(_cfg.Dir, "crash-reports"); FileInfo n = Directory.Exists(c) ? new DirectoryInfo(c).GetFiles("*.txt").OrderByDescending(f => f.LastWriteTime).FirstOrDefault() : null;
            if (n != null && File.Exists(p) && n.LastWriteTime < File.GetLastWriteTime(p).AddMinutes(-10)) Put("Последний отчёт о вылете старый (" + n.LastWriteTime.ToString("dd.MM.yyyy HH:mm") + "), к этому запуску не относится"); else if (n != null) try { Put("Последний отчёт: " + n.Name + ", " + n.LastWriteTime.ToString("dd.MM.yyyy HH:mm")); foreach (string s in Lines(n.FullName).Where(s => s.StartsWith("Description:") || s.StartsWith("Caused by:") || s.StartsWith("java.") || s.StartsWith("net.") || s.StartsWith("com.")).Take(6)) { Put("  [ERROR] " + s.Trim()); found = true; } } catch { }
            if (!found) Log("[OK] Явной причины в логах нет");
        }

        private async void Run(string raw)
        {
            string s = (raw ?? "").Trim(); F<TextBox>("Cmd").Text = ""; if (s.Length == 0) return; _typed.Add(s); _typedAt = _typed.Count; Put("> " + s);
            int sp = s.IndexOf(' '); string op = (sp < 0 ? s : s.Substring(0, sp)).ToLowerInvariant(), arg = sp < 0 ? "" : s.Substring(sp + 1).Trim();
            switch (op)
            {
                case "help": case "?":
                    foreach (string h in new[] { "status              компьютер, память, Java, моды", "crash               почему вылетело", "mods [слово]        список модов", "mod on|off <имя>    включить или выключить мод", "saves               список миров", "backup <мир>        сохранить копию мира", "shaders, packs      шейдеры и ресурспаки", "tail [строк]        конец лога игры", "clean               очистить кэш", "open <папка>        открыть папку: dir, mods, logs, saves, config, shaders, crash", "kill                закрыть зависшую игру", "play                запустить игру", "clear               очистить журнал" }) Put("  " + h); break;
                case "clear": case "cls": _log.Clear(); _shown.Clear(); break;
                case "crash": Why(); break;
                case "clean": OnClean(); break;
                case "kill": OnKill(); break;
                case "play": case "launch": if (_busy) Put("[WARN] Лаунчер сейчас занят"); else OnPlay(); break;
                case "status":
                    await ReadFiles(); string j = ModpackEngine.FindBundledJavaExe(_cfg.Dir); Put("  Память: " + _pcRam + " ГБ, игре " + _cfg.RamGb + " ГБ"); Put("  Папка: " + _cfg.Dir); Put("  Java: " + (j ?? "скачается при запуске")); Put("  Модов: " + _mods.Count(m => m.On) + ", выключено " + _mods.Count(m => !m.On) + ", миров " + _worlds.Count); Put("  Игрок: " + _cfg.Nick + (IsEly ? " (Ely.by)" : "") + ", " + (_key ? "ключ активен" : _keyText)); break;
                case "mods": await ReadFiles(); foreach (ModFile m in _mods.Where(m => Has(m.Name, arg))) Put((m.On ? "  +  " : "  -  ") + m.Name); break;
                case "mod":
                    bool on = arg.StartsWith("on ", StringComparison.OrdinalIgnoreCase), off = arg.StartsWith("off ", StringComparison.OrdinalIgnoreCase); if (!on && !off) { Put("[WARN] Напиши так: mod off имя"); break; } string q = arg.Substring(on ? 3 : 4).Trim(); await ReadFiles(); List<ModFile> hit = _mods.Where(m => m.On != on && Has(m.Name, q)).ToList();
                    if (hit.Count != 1) { Put(hit.Count == 0 ? "[WARN] Не найден: " + q : "[WARN] Подходит несколько, уточни имя:"); foreach (ModFile m in hit) Put("  " + m.Name); break; } string bad = Switch(hit[0], on); if (bad != null) Put("[ERROR] " + bad); break;
                case "saves": await ReadFiles(); foreach (WorldDir w in _worlds) Put("  " + w.Name + ", " + Installer.Mb(w.Size)); if (_worlds.Count == 0) Put("  Миров пока нет"); break;
                case "backup": await ReadFiles(); WorldDir b = arg.Length == 0 ? null : _worlds.FirstOrDefault(w => Has(w.Name, arg)); if (b == null) Put("[WARN] Мир не найден: " + arg); else await SaveWorld(b); break;
                case "shaders": case "packs": string d = Path.Combine(_cfg.Dir, op == "shaders" ? "shaderpacks" : "resourcepacks"); if (Directory.Exists(d)) foreach (string e in Directory.GetFileSystemEntries(d)) Put("  " + Path.GetFileName(e)); break;
                case "tail": int k; if (!int.TryParse(arg, out k)) k = 30; string p = Path.Combine(_cfg.Dir, "logs", "latest.log"); if (!File.Exists(p)) { Put("[WARN] Лога ещё нет"); break; } List<string> all = Lines(p); foreach (string l in all.Skip(Math.Max(0, all.Count - Math.Max(1, Math.Min(500, k))))) Put(l); break;
                case "open": string o = arg.ToLowerInvariant(); o = o == "dir" ? "" : o == "shaders" ? "shaderpacks" : o == "crash" ? "crash-reports" : o; if (o.Length > 0 && !new[] { "mods", "logs", "saves", "config", "shaderpacks", "crash-reports", "resourcepacks", "screenshots", "backups" }.Contains(o)) Put("[WARN] Нет такой папки: " + arg); else OpenDir(o); break;
                default: Put("[WARN] Не знаю такой команды: " + op + ". Список: help"); break;
            }
        }
    }
}
