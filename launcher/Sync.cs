// Installs and updates the pack straight from the release archives: only new and changed files are downloaded.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace SilentBearing
{
    internal static class Crc
    {
        private static readonly uint[] T = Make();
        private static uint[] Make()
        {
            var t = new uint[256];
            for (uint i = 0; i < 256; i++) { uint c = i; for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1; t[i] = c; }
            return t;
        }
        public static uint Add(uint c, byte[] b, int n) { for (int i = 0; i < n; i++) c = T[(c ^ b[i]) & 255] ^ (c >> 8); return c; }
        public static uint OfFile(string path, CancellationToken ct)
        {
            uint c = 0xFFFFFFFF; var b = new byte[131072]; int n;
            using (var f = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite, 4096, FileOptions.SequentialScan))
                while ((n = f.Read(b, 0, b.Length)) > 0) { ct.ThrowIfCancellationRequested(); c = Add(c, b, n); }
            return c ^ 0xFFFFFFFF;
        }
    }

    /// <summary>The server or the archive cannot be read by parts; the whole archive has to be downloaded.</summary>
    internal class NoPartsException : Exception { public NoPartsException(string m) : base(m) { } }

    internal class ZipItem
    {
        public string Name, Rel;
        public long Packed, Size, Offset, End;
        public uint Crc;
        public int Method, Flags;
    }

    /// <summary>Reads exactly the packed bytes of one file.</summary>
    internal class PartStream : Stream
    {
        private readonly Stream _in; private long _left; private readonly Action<int> _got;
        public PartStream(Stream s, long left, Action<int> got) { _in = s; _left = left; _got = got; }
        public override int Read(byte[] b, int o, int n)
        {
            if (_left <= 0) return 0;
            int r = _in.Read(b, o, (int)Math.Min(n, _left));
            if (r <= 0) throw new IOException("Соединение оборвалось");
            _left -= r; _got(r); return r;
        }
        public void Drain() { var b = new byte[8192]; while (_left > 0) Read(b, 0, b.Length); }
        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return false; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { throw new NotSupportedException(); } }
        public override long Position { get { throw new NotSupportedException(); } set { throw new NotSupportedException(); } }
        public override void Flush() { }
        public override long Seek(long a, SeekOrigin b) { throw new NotSupportedException(); }
        public override void SetLength(long a) { throw new NotSupportedException(); }
        public override void Write(byte[] a, int b, int c) { throw new NotSupportedException(); }
    }

    /// <summary>AES-256 in counter mode: any part of the archive can be read without the rest.</summary>
    internal class Cipher : IDisposable
    {
        public const int Head = 32; private readonly AesCryptoServiceProvider _aes; private readonly byte[] _iv;
        public Cipher(byte[] key, byte[] iv) { _aes = new AesCryptoServiceProvider { Mode = CipherMode.ECB, Padding = PaddingMode.None, KeySize = 256, Key = key }; _iv = iv; }
        public Stream Wrap(Stream s, long at) { return new Un(s, _aes.CreateEncryptor(), _iv, at); }
        public void Dispose() { _aes.Dispose(); }

        /// <summary>Head of the file: "SBBETA1" and zero, 16 bytes of the counter, 8 bytes to recognise the key.</summary>
        public static Cipher Open(byte[] key, byte[] h)
        {
            if (Encoding.ASCII.GetString(h, 0, 7) != "SBBETA1") throw new Exception("Архив беты повреждён"); byte[] iv = h.Skip(8).Take(16).ToArray();
            if (key == null || key.Length != 32 || !Mark(key, iv).SequenceEqual(h.Skip(24))) throw new Exception("Нет доступа к бете. Проверь ключ на странице «Аккаунт»"); return new Cipher(key, iv);
        }
        internal static byte[] Mark(byte[] key, byte[] iv) { using (var m = new HMACSHA256(key)) return m.ComputeHash(iv).Take(8).ToArray(); }

        private class Un : Stream
        {
            private readonly Stream _in; private readonly ICryptoTransform _t; private readonly byte[] _iv, _c = new byte[4096], _k = new byte[4096]; private long _at; private long _have = -1;
            public Un(Stream s, ICryptoTransform t, byte[] iv, long at) { _in = s; _t = t; _iv = iv; _at = at; }
            private void Fill(long page)
            {
                for (int i = 0; i < 256; i++) { ulong add = (ulong)(page * 256 + i); int carry = 0; for (int j = 15; j >= 0; j--) { int v = _iv[j] + (int)(add & 255) + carry; _c[i * 16 + j] = (byte)v; carry = v >> 8; add >>= 8; } }
                _t.TransformBlock(_c, 0, 4096, _k, 0); _have = page;
            }
            public override int Read(byte[] b, int o, int n) { int r = _in.Read(b, o, n); for (int i = 0; i < r; i++, _at++) { long p = _at >> 12; if (p != _have) Fill(p); b[o + i] ^= _k[_at & 4095]; } return r; }
            protected override void Dispose(bool d) { if (d) { _t.Dispose(); _in.Dispose(); } base.Dispose(d); }
            public override bool CanRead { get { return true; } } public override bool CanSeek { get { return false; } } public override bool CanWrite { get { return false; } }
            public override long Length { get { throw new NotSupportedException(); } } public override long Position { get { return _at; } set { throw new NotSupportedException(); } }
            public override void Flush() { } public override long Seek(long a, SeekOrigin b) { throw new NotSupportedException(); } public override void SetLength(long a) { throw new NotSupportedException(); } public override void Write(byte[] a, int b, int c) { throw new NotSupportedException(); }
        }
    }

    internal class RemoteZip
    {
        private readonly Cipher _cipher; private readonly long _shift;
        private Stream Body(HttpWebResponse r, long from) { Stream s = r.GetResponseStream(); return _cipher == null ? s : _cipher.Wrap(s, from); }
        public readonly List<ZipItem> Items = new List<ZipItem>();
        private readonly string _url;
        private volatile string _direct;
        private long _length;

        public RemoteZip(string url, CancellationToken ct, byte[] key = null)
        {
            _url = url;
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
            if (ServicePointManager.DefaultConnectionLimit < 8) ServicePointManager.DefaultConnectionLimit = 8;
            using (var r = Open(0, 0, ct))
            {
                string cr = r.Headers["Content-Range"] ?? "";
                int s = cr.LastIndexOf('/');
                if (s < 0 || !long.TryParse(cr.Substring(s + 1), out _length)) throw new NoPartsException("Неизвестен размер архива");
            }
            if (key != null) { byte[] h = Bytes(0, Cipher.Head, ct); _cipher = Cipher.Open(key, h); _shift = Cipher.Head; _length -= Cipher.Head; }
            ReadList(ct);
        }

        private HttpWebResponse Open(long from, long to, CancellationToken ct)
        {
            for (int k = 0; ; k++)
            {
                ct.ThrowIfCancellationRequested();
                string u = _direct;
                var q = (HttpWebRequest)WebRequest.Create(u ?? _url);
                q.UserAgent = "SilentBearing-Launcher/6"; q.Timeout = 30000; q.ReadWriteTimeout = 30000; q.AllowAutoRedirect = true;
                q.AddRange(from + _shift, to + _shift);
                HttpWebResponse r;
                try { r = (HttpWebResponse)q.GetResponse(); }
                catch (WebException e)
                {
                    var h = e.Response as HttpWebResponse; int code = h != null ? (int)h.StatusCode : 0; if (h != null) h.Close();
                    // the direct link of GitHub lives for a limited time: ask for a new one
                    if (u != null && k == 0 && code >= 400 && code < 500) { _direct = null; continue; }
                    throw;
                }
                if (r.StatusCode != HttpStatusCode.PartialContent) { q.Abort(); r.Close(); throw new NoPartsException("Сервер отдаёт архив только целиком"); }
                _direct = r.ResponseUri.AbsoluteUri;
                return r;
            }
        }

        private byte[] Bytes(long from, int count, CancellationToken ct)
        {
            for (int k = 1; ; k++)
            {
                try
                {
                    using (var r = Open(from, from + count - 1, ct)) using (var s = Body(r, from)) { var b = new byte[count]; Full(s, b, count); return b; }
                }
                catch (OperationCanceledException) { throw; }
                catch (NoPartsException) { throw; }
                catch (Exception) { if (k >= 4) throw; ct.WaitHandle.WaitOne(700 * k); }
            }
        }

        private static void Full(Stream s, byte[] b, int n) { int o = 0; while (o < n) { int r = s.Read(b, o, n - o); if (r <= 0) throw new IOException("Соединение оборвалось"); o += r; } }

        private void ReadList(CancellationToken ct)
        {
            int tail = (int)Math.Min(_length, 66000); byte[] b = Bytes(_length - tail, tail, ct); int e = -1;
            for (int i = tail - 22; i >= 0; i--) if (BitConverter.ToUInt32(b, i) == 0x06054b50) { e = i; break; }
            if (e < 0) throw new NoPartsException("Не найдено оглавление архива");
            long count = BitConverter.ToUInt16(b, e + 10), size = BitConverter.ToUInt32(b, e + 12), off = BitConverter.ToUInt32(b, e + 16);
            if (count == 0xFFFF || size == 0xFFFFFFFF || off == 0xFFFFFFFF)
            {
                if (e < 20 || BitConverter.ToUInt32(b, e - 20) != 0x07064b50) throw new NoPartsException("Не прочитано оглавление большого архива");
                byte[] z = Bytes(BitConverter.ToInt64(b, e - 20 + 8), 56, ct);
                if (BitConverter.ToUInt32(z, 0) != 0x06064b50) throw new NoPartsException("Не прочитано оглавление большого архива");
                count = BitConverter.ToInt64(z, 32); size = BitConverter.ToInt64(z, 40); off = BitConverter.ToInt64(z, 48);
            }
            if (size <= 0 || size > 200000000 || off < 0 || off + size > _length) throw new NoPartsException("Оглавление архива повреждено");
            byte[] c = off >= _length - tail ? b.Skip((int)(off - (_length - tail))).Take((int)size).ToArray() : Bytes(off, (int)size, ct);
            int p = 0; var list = new List<ZipItem>(); var strict = new UTF8Encoding(false, true);
            for (long i = 0; i < count; i++)
            {
                if (p + 46 > c.Length || BitConverter.ToUInt32(c, p) != 0x02014b50) throw new NoPartsException("Оглавление архива повреждено");
                int nl = BitConverter.ToUInt16(c, p + 28), xl = BitConverter.ToUInt16(c, p + 30), cl = BitConverter.ToUInt16(c, p + 32);
                var it = new ZipItem { Flags = BitConverter.ToUInt16(c, p + 8), Method = BitConverter.ToUInt16(c, p + 10), Crc = BitConverter.ToUInt32(c, p + 16), Packed = BitConverter.ToUInt32(c, p + 20), Size = BitConverter.ToUInt32(c, p + 24), Offset = BitConverter.ToUInt32(c, p + 42) };
                if ((it.Flags & 0x800) != 0) it.Name = Encoding.UTF8.GetString(c, p + 46, nl);
                else { try { it.Name = strict.GetString(c, p + 46, nl); } catch (ArgumentException) { it.Name = Encoding.GetEncoding(866).GetString(c, p + 46, nl); } }
                for (int x = p + 46 + nl, xe = x + xl; x + 4 <= xe; )
                {
                    int id = BitConverter.ToUInt16(c, x), len = BitConverter.ToUInt16(c, x + 2), q = x + 4;
                    if (id == 1) { if (it.Size == 0xFFFFFFFF) { it.Size = BitConverter.ToInt64(c, q); q += 8; } if (it.Packed == 0xFFFFFFFF) { it.Packed = BitConverter.ToInt64(c, q); q += 8; } if (it.Offset == 0xFFFFFFFF) it.Offset = BitConverter.ToInt64(c, q); }
                    x += 4 + len;
                }
                it.Name = it.Name.Replace('\\', '/').TrimStart('/'); list.Add(it); p += 46 + nl + xl + cl;
            }
            list.Sort((x, y) => x.Offset.CompareTo(y.Offset));
            for (int i = 0; i < list.Count; i++) list[i].End = i + 1 < list.Count ? list[i + 1].Offset : off;
            string wrap = Wrapper(list);
            foreach (ZipItem it in list) { if (it.Name.EndsWith("/") || it.Name.Length == 0) continue; it.Rel = it.Name.Substring(wrap.Length); Items.Add(it); }
        }

        /// <summary>"TheLostSoul/" when everything lies in one folder that holds mods, versions or libraries.</summary>
        private static string Wrapper(List<ZipItem> l)
        {
            string top = null; bool known = false;
            foreach (ZipItem i in l)
            {
                int s = i.Name.IndexOf('/'); if (s <= 0) return "";
                string t = i.Name.Substring(0, s + 1), r = i.Name.Substring(s + 1);
                if (top == null) top = t; else if (!top.Equals(t, StringComparison.OrdinalIgnoreCase)) return "";
                if (r.StartsWith("mods/", StringComparison.OrdinalIgnoreCase) || r.StartsWith("versions/", StringComparison.OrdinalIgnoreCase) || r.StartsWith("libraries/", StringComparison.OrdinalIgnoreCase)) known = true;
            }
            return known ? top : "";
        }

        /// <summary>Downloads the given files, four connections at once. A broken connection continues from the file it stopped at.</summary>
        public void Fetch(List<ZipItem> need, Func<ZipItem, string> dest, Action<int> got, CancellationToken ct)
        {
            foreach (ZipItem i in need) if ((i.Method != 0 && i.Method != 8) || (i.Flags & 1) != 0) throw new NoPartsException("Неизвестное сжатие в архиве");
            var sets = new List<List<ZipItem>>(); List<ZipItem> cur = null;
            foreach (ZipItem i in need.OrderBy(x => x.Offset))
            {
                if (cur == null || i.Offset - cur[cur.Count - 1].End > 262144 || i.End - cur[0].Offset > 33554432) { cur = new List<ZipItem>(); sets.Add(cur); }
                cur.Add(i);
            }
            try { Parallel.ForEach(sets, new ParallelOptions { MaxDegreeOfParallelism = 4, CancellationToken = ct }, s => Set(s, dest, got, ct)); }
            catch (AggregateException e)
            {
                ct.ThrowIfCancellationRequested();
                Exception x = e.Flatten().InnerExceptions[0]; throw x is NoPartsException ? x : new Exception(x.Message, x);
            }
        }

        private void Set(List<ZipItem> s, Func<ZipItem, string> dest, Action<int> got, CancellationToken ct)
        {
            int i = 0, fails = 0;
            while (i < s.Count)
            {
                int part = 0;
                try
                {
                    using (var r = Open(s[i].Offset, s[s.Count - 1].End - 1, ct))
                    using (ct.Register(() => { try { r.Close(); } catch { } }))
                    using (var n = new BufferedStream(Body(r, s[i].Offset), 65536))
                    {
                        long pos = s[i].Offset; var h = new byte[30]; var junk = new byte[8192];
                        while (i < s.Count)
                        {
                            ZipItem it = s[i];
                            for (long k = it.Offset - pos; k > 0; ) { int m = (int)Math.Min(k, junk.Length); Full(n, junk, m); k -= m; }
                            Full(n, h, 30); if (BitConverter.ToUInt32(h, 0) != 0x04034b50) throw new InvalidDataException("Архив повреждён: " + it.Rel);
                            int skip = BitConverter.ToUInt16(h, 26) + BitConverter.ToUInt16(h, 28); for (int k = skip; k > 0; ) { int m = Math.Min(k, junk.Length); Full(n, junk, m); k -= m; }
                            part = 0; var ps = new PartStream(n, it.Packed, k => { part += k; got(k); });
                            Unpack(ps, it, dest(it), ct); ps.Drain(); part = 0;
                            pos = it.Offset + 30 + skip + it.Packed; i++; fails = 0;
                        }
                    }
                }
                catch (NoPartsException) { throw; }
                catch (Exception)
                {
                    ct.ThrowIfCancellationRequested();
                    if (part > 0) got(-part);
                    if (++fails > 5) throw;
                    ct.WaitHandle.WaitOne(1000 * fails); ct.ThrowIfCancellationRequested();
                }
            }
        }

        private static void Unpack(Stream packed, ZipItem it, string path, CancellationToken ct)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(path)); string tmp = path + ".sbtmp"; uint c = 0xFFFFFFFF; long len = 0;
            try
            {
                using (Stream z = it.Method == 8 ? new DeflateStream(packed, CompressionMode.Decompress, true) : packed)
                using (var o = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None, 65536))
                {
                    var b = new byte[65536]; int n;
                    while ((n = z.Read(b, 0, b.Length)) > 0) { ct.ThrowIfCancellationRequested(); o.Write(b, 0, n); c = Crc_Add(c, b, n); len += n; }
                }
                if ((c ^ 0xFFFFFFFF) != it.Crc || len != it.Size) throw new InvalidDataException("Файл скачался с ошибкой: " + it.Rel);
                if (File.Exists(path)) { File.SetAttributes(path, FileAttributes.Normal); File.Delete(path); }
                File.Move(tmp, path);
            }
            finally { try { if (File.Exists(tmp)) File.Delete(tmp); } catch { } }
        }
        private static uint Crc_Add(uint c, byte[] b, int n) { return SilentBearing.Crc.Add(c, b, n); }
    }

    /// <summary>What the installer tells the window: text and 0..100, or -1 when the length of the step is unknown.</summary>
    internal delegate void Progress(string text, double percent);

    internal class Installer
    {
        public const string Home = ".silent_bearing";
        private readonly string _dir; private readonly Action<string> _log; private readonly Progress _say; private readonly CancellationToken _ct;
        public Installer(string dir, Action<string> log, Progress say, CancellationToken ct) { _dir = Path.GetFullPath(dir); _log = log; _say = say; _ct = ct; }

        public static Dictionary<string, string> Versions(string dir)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try { string p = Path.Combine(dir, "tls_versions.txt"); if (File.Exists(p)) foreach (string l in File.ReadAllLines(p, Encoding.UTF8)) { int e = l.IndexOf('='); if (e > 0) d[l.Substring(0, e).Trim()] = l.Substring(e + 1).Trim(); } }
            catch { }
            return d;
        }
        /// <summary>Which version of the pack lies in the folder: normal, beta or mixed when switching was interrupted.</summary>
        public static string Channel(string dir) { string c = Get(Versions(dir), "channel"); return c.Length > 0 ? c : "normal"; }
        public static string Get(Dictionary<string, string> d, string k) { string v; return d.TryGetValue(k, out v) ? v : ""; }

        public static ReleaseAsset Core(ReleaseInfo r) { return r.Assets.FirstOrDefault(a => a.Name.Equals("TheLostSoul_Core.zip", StringComparison.OrdinalIgnoreCase) || a.Name.Equals("SilentBearing_Core.zip", StringComparison.OrdinalIgnoreCase)); }
        public static ReleaseAsset Pack(ReleaseInfo r) { return r.Assets.FirstOrDefault(a => a.Name.Equals("SilentBearing_Modpack.zip", StringComparison.OrdinalIgnoreCase)) ?? r.Assets.FirstOrDefault(a => a.Name.Equals("TheLostSoul_Modpack.zip", StringComparison.OrdinalIgnoreCase)); }
        public static List<ReleaseAsset> World(ReleaseInfo r) { return r.Assets.Where(a => Regex.IsMatch(a.Name, @"^(TheLostSoul|SilentBearing)_World_part\d+\.zip$", RegexOptions.IgnoreCase)).OrderBy(a => a.Name, StringComparer.OrdinalIgnoreCase).ToList(); }
        public static string WorldSig(ReleaseInfo r) { return string.Join(";", World(r).Select(w => w.Name + ":" + w.Sig)); }

        public static bool HasUpdate(ReleaseInfo r, string dir, bool world)
        {
            var v = Versions(dir); ReleaseAsset p = Pack(r); string w = WorldSig(r);
            if (r.Tag == "latest") return false; // GitHub did not answer, the version is unknown
            if (Channel(dir) != r.Channel) return true;
            return !Get(v, "release_tag").Equals(r.Tag, StringComparison.OrdinalIgnoreCase) || (p != null && Get(v, "modpack_sig") != p.Sig) || (world && w.Length > 0 && Get(v, "world_sig") != w);
        }

        public void Install(ReleaseInfo rel, bool world, bool check)
        {
            Directory.CreateDirectory(_dir); ReleaseAsset core = Core(rel), pack = Pack(rel); List<ReleaseAsset> maps = World(rel);
            if (pack == null) throw new Exception("В релизе " + rel.Tag + " нет архива сборки (SilentBearing_Modpack.zip)");
            var v = Versions(_dir); string ws = WorldSig(rel), wl = Get(v, "world_sig"), cl = Get(v, "core_sig");
            _log("Релиз " + rel.Tag + ", файлов: " + rel.Assets.Count);
            bool coreNow = core != null && (check || !ModpackEngine.IsCoreInstalled(_dir) || (core.UpdatedAt != "direct" && cl != core.Sig));
            if (coreNow) { One(core, "core", "Minecraft и NeoForge", _dir); v["core_sig"] = core.Sig; Save(v); }
            string had = Channel(_dir); if (had != rel.Channel) { v["channel"] = "mixed"; Save(v); }
            One(pack, "pack", "Сборка", _dir); Worlds(v, rel.Channel); v["channel"] = rel.Channel; Save(v);
            ModpackEngine.EnsureJava21(_dir, _log, (t, p) => _say(t, p), _ct);
            bool mapNow = world && maps.Count > 0 && (check || !Directory.Exists(Path.Combine(_dir, "template")) || wl.Length == 0 || (wl != ws && !ws.Contains(":direct|")));
            v["modpack_sig"] = pack.Sig; v["release_tag"] = rel.Tag; Save(v);
            if (mapNow) { for (int i = 0; i < maps.Count; i++) One(maps[i], "map" + (i + 1), "Карта, часть " + (i + 1) + " из " + maps.Count, null); v["world_sig"] = ws; Save(v); }
            File.WriteAllText(Path.Combine(_dir, "tls_installed.txt"), "installed=" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"), new UTF8Encoding(false));
        }

        /// <summary>Each version has its own worlds: a world of the beta opened in the normal version would lose its new blocks for good.</summary>
        private void Worlds(Dictionary<string, string> v, string to)
        {
            string at = Get(v, "worlds"); if (at.Length == 0) at = "normal"; if (at == to) return;
            string now = Path.Combine(_dir, "saves"), aside = Path.Combine(_dir, "saves_" + at), back = Path.Combine(_dir, "saves_" + to);
            if (Directory.Exists(now)) { if (Directory.Exists(aside)) Directory.Move(aside, aside + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss")); Directory.Move(now, aside); }
            v["worlds"] = to; Save(v); if (Directory.Exists(back)) Directory.Move(back, now); else Directory.CreateDirectory(now);
            _log("Миры прежней версии сборки лежат в папке saves_" + at + " и вернутся вместе с ней");
        }

        private void Save(Dictionary<string, string> v) { File.WriteAllLines(Path.Combine(_dir, "tls_versions.txt"), v.Select(x => x.Key + "=" + x.Value).ToArray(), new UTF8Encoding(false)); }

        /// <summary>target null: the folder of the map, taken from the archive.</summary>
        private void One(ReleaseAsset a, string key, string title, string target)
        {
            _say(title + ": читаю список файлов", -1);
            try { Parts(new RemoteZip(a.DownloadUrl, _ct, a.Key), key, title, target); }
            catch (NoPartsException e) { if (a.Key != null) throw new Exception("Бета не скачалась: " + e.Message); _log("[WARN] " + e.Message + ", качаю архив целиком: " + a.Name); Whole(a, title, target); }
        }

        internal void Parts(RemoteZip z, string key, string title, string target)
        {
            if (target == null) target = z.Items.Count > 0 && z.Items[0].Rel.StartsWith("template/", StringComparison.OrdinalIgnoreCase) ? _dir : Path.Combine(_dir, "template");
            string root = Path.GetFullPath(target).TrimEnd('\\') + "\\"; var was = List(key); var dest = new Dictionary<ZipItem, string>();
            foreach (ZipItem i in z.Items)
            {
                string p = Path.GetFullPath(Path.Combine(root, i.Rel.Replace('/', '\\'))); if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Exception("Недопустимый путь в архиве: " + i.Rel);
                if (i.Rel.StartsWith("mods/", StringComparison.OrdinalIgnoreCase) && !File.Exists(p)) { string off = Path.Combine(root, "mods_disabled", i.Rel.Substring(5).Replace('/', '\\')); if (File.Exists(off)) p = off; } // switched off by the player
                dest[i] = p;
            }
            int n = 0, all = z.Items.Count; var need = new List<ZipItem>(); int kept = 0; string stamp = DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss");
            try
            {
                Parallel.ForEach(z.Items, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(2, Environment.ProcessorCount / 2), CancellationToken = _ct }, i =>
                {
                    string p = dest[i]; int c = Interlocked.Increment(ref n); if (c % 50 == 0) _say(title + ": проверяю файлы, " + c + " из " + all, c * 100.0 / all);
                    var f = new FileInfo(p); if (f.Exists)
                    {
                        if (Own(i.Rel)) return;
                        uint mine = Crc.OfFile(p, _ct); if (f.Length == i.Size && mine == i.Crc) return;
                        uint then; bool same = was.TryGetValue(i.Rel, out then) && then == i.Crc;
                        if (Setting(i.Rel)) { if (same) { Interlocked.Increment(ref kept); return; } string b = Path.Combine(_dir, Home, "old_settings", stamp, i.Rel.Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(b)); File.Copy(p, b, true); }
                    }
                    lock (need) need.Add(i);
                });
            }
            catch (AggregateException e) { _ct.ThrowIfCancellationRequested(); throw new Exception(e.Flatten().InnerExceptions[0].Message); }
            long bytes = need.Sum(i => i.Packed), room = need.Sum(i => i.Size), free = new DriveInfo(Path.GetPathRoot(root)).AvailableFreeSpace;
            if (room + 300L * 1048576 > free) throw new Exception("На диске не хватает места: нужно " + Gb(room + 300L * 1048576) + ", свободно " + Gb(free));
            _log(title + ": файлов " + all + ", скачать " + need.Count + " (" + Mb(bytes) + ")" + (kept > 0 ? ", твоих настроек не трогаю: " + kept : ""));
            if (need.Count > 0)
            {
                long done = 0; var w = Stopwatch.StartNew(); long shown = -1000;
                z.Fetch(need, i => dest[i], k =>
                {
                    long d = Interlocked.Add(ref done, k), t = w.ElapsedMilliseconds; if (t - Interlocked.Read(ref shown) < 120) return; Interlocked.Exchange(ref shown, t);
                    _say(title + ": " + Mb(d) + " из " + Mb(bytes) + (t > 1500 ? ", " + (d / 1048576.0 / (t / 1000.0)).ToString("0.0") + " МБ/с" : ""), bytes > 0 ? d * 100.0 / bytes : 100);
                }, _ct);
            }
            if (key == "pack") { OldMods(z, was, root); Leftovers(z, was, root); }
            string dir = Path.Combine(_dir, Home); if (!Directory.Exists(dir)) Directory.CreateDirectory(dir).Attributes |= FileAttributes.Hidden;
            File.WriteAllLines(Path.Combine(dir, key + ".txt"), z.Items.Select(i => i.Crc.ToString("x8") + "\t" + i.Rel).ToArray(), new UTF8Encoding(false));
        }

        private Dictionary<string, uint> List(string key)
        {
            var d = new Dictionary<string, uint>(StringComparer.OrdinalIgnoreCase); string p = Path.Combine(_dir, Home, key + ".txt");
            if (File.Exists(p)) foreach (string l in File.ReadAllLines(p, Encoding.UTF8)) { uint c; if (l.Length > 9 && uint.TryParse(l.Substring(0, 8), System.Globalization.NumberStyles.HexNumber, null, out c)) d[l.Substring(9)] = c; }
            return d;
        }

        /// <summary>Files that belong to the player: never replaced when they exist.</summary>
        private static bool Own(string r) { r = r.ToLowerInvariant(); return r == "options.txt" || r == "servers.dat" || r == "tls_launcher.cfg" || r.StartsWith("saves/") || r.StartsWith("screenshots/"); }
        /// <summary>Settings of mods: replaced only when the pack itself brings a new version, the old file is kept aside.</summary>
        private static bool Setting(string r) { r = r.ToLowerInvariant(); return r.StartsWith("config/") || (r.StartsWith("shaderpacks/") && r.EndsWith(".txt")); }

        /// <summary>Mods that left the pack, and other versions of mods from the pack, go to mods_old: two versions of one mod stop the game.</summary>
        private void OldMods(RemoteZip z, Dictionary<string, uint> was, string root)
        {
            string mods = Path.Combine(root, "mods"); if (!Directory.Exists(mods)) return;
            var now = new HashSet<string>(z.Items.Select(i => i.Rel), StringComparer.OrdinalIgnoreCase); var strange = Directory.GetFiles(mods, "*.jar").Where(f => !now.Contains("mods/" + Path.GetFileName(f))).ToList(); if (strange.Count == 0) return;
            var ids = new HashSet<string>(); foreach (string f in Directory.GetFiles(mods, "*.jar")) if (now.Contains("mods/" + Path.GetFileName(f))) foreach (string id in Ids(f)) ids.Add(id);
            foreach (string f in strange)
            {
                bool gone = was.ContainsKey("mods/" + Path.GetFileName(f)); if (!gone && !Ids(f).Any(ids.Contains)) continue;
                string to = Path.Combine(root, "mods_old"); Directory.CreateDirectory(to); to = Path.Combine(to, Path.GetFileName(f)); if (File.Exists(to)) File.Delete(to); File.Move(f, to);
                _log((gone ? "Мода больше нет в сборке: " : "В сборке другая версия мода: ") + Path.GetFileName(f) + " (убран в mods_old)");
            }
        }

        /// <summary>Other files that left the pack are put aside if the player has not changed them, otherwise they would go on working.</summary>
        private void Leftovers(RemoteZip z, Dictionary<string, uint> was, string root)
        {
            var now = new HashSet<string>(z.Items.Select(i => i.Rel), StringComparer.OrdinalIgnoreCase); int n = 0; string aside = Path.Combine(_dir, Home, "old_files");
            foreach (var x in was)
            {
                string r = x.Key; if (now.Contains(r) || r.StartsWith("mods/", StringComparison.OrdinalIgnoreCase) || Own(r)) continue;
                string p = Path.GetFullPath(Path.Combine(root, r.Replace('/', '\\'))); if (!p.StartsWith(root, StringComparison.OrdinalIgnoreCase) || !File.Exists(p) || Crc.OfFile(p, _ct) != x.Value) continue;
                string to = Path.Combine(aside, r.Replace('/', '\\')); Directory.CreateDirectory(Path.GetDirectoryName(to)); if (File.Exists(to)) File.Delete(to); File.Move(p, to); n++;
            }
            if (n > 0) _log("Файлов больше нет в сборке: " + n + " (убраны в " + Home + "\\old_files)");
        }

        internal static List<string> Ids(string jar)
        {
            var l = new List<string>();
            try
            {
                using (ZipArchive z = ZipFile.OpenRead(jar))
                {
                    ZipArchiveEntry e = z.GetEntry("META-INF/neoforge.mods.toml") ?? z.GetEntry("META-INF/mods.toml"); if (e == null) return l;
                    using (var r = new StreamReader(e.Open(), Encoding.UTF8)) { bool on = false; string s; while ((s = r.ReadLine()) != null) { s = s.Trim(); if (s.StartsWith("[")) on = s.Replace(" ", "").StartsWith("[[mods]]"); Match m = Regex.Match(s, "^modId\\s*=\\s*[\"']([^\"']+)"); if (on && m.Success) l.Add(m.Groups[1].Value); } }
                }
            }
            catch { }
            return l;
        }

        private void Whole(ReleaseAsset a, string title, string target)
        {
            string zip = Path.Combine(_dir, "downloads", a.Name);
            try
            {
                ModpackEngine.DownloadFileWithProgress(a.DownloadUrl, zip, (r, t) => _say(title + ": " + Mb(r) + (t > 0 ? " из " + Mb(t) : ""), t > 0 ? r * 100.0 / t : -1), _ct);
                if (target == null) target = ModpackEngine.ZipStartsWithFolder(zip, "template") ? _dir : Path.Combine(_dir, "template");
                ModpackEngine.ExtractZipSmart(zip, target, (c, t) => _say(title + ": распаковка, " + c + " из " + t, c * 100.0 / Math.Max(1, t)), _ct);
            }
            finally { try { if (File.Exists(zip)) File.Delete(zip); if (File.Exists(zip + ".part")) File.Delete(zip + ".part"); } catch { } }
        }

        public static string Mb(long b) { return b >= 1073741824 ? Gb(b) : (b / 1048576.0).ToString(b < 10485760 ? "0.0" : "0") + " МБ"; }
        public static string Gb(long b) { return (b / 1073741824.0).ToString("0.0") + " ГБ"; }
    }

    /// <summary>Newer launcher from the release. Nothing older than the running one is ever installed.</summary>
    /// <summary>A new launcher comes as its installer from the release launcher-vX.Y.Z. Nothing is downloaded before the player agrees.</summary>
    internal static class SelfUpdate
    {
        private const string Api = "https://api.github.com/repos/HAsh1c/the-lost-soul-modpack/releases?per_page=100", Files = "https://github.com/HAsh1c/the-lost-soul-modpack/releases/download/", Setup = "SilentBearing_Setup.exe";
        private static string Me { get { return System.Reflection.Assembly.GetExecutingAssembly().Location; } }
        public static Version Mine { get { Version v = System.Reflection.Assembly.GetExecutingAssembly().GetName().Version; return new Version(v.Major, v.Minor, v.Build); } }
        private static string Temp { get { return Path.Combine(Path.GetTempPath(), "SilentBearing_update"); } }

        /// <summary>Removes what is left of an update that has already ended.</summary>
        public static void Clean() { foreach (string f in new[] { Me + ".old", Path.Combine(Path.GetDirectoryName(Me), "SilentBearing.new.exe"), Path.Combine(Temp, Setup), Path.Combine(Temp, Setup + ".part") }) try { if (File.Exists(f)) File.Delete(f); } catch { } }

        public static ReleaseAsset Look(out Version v)
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12; var q = (HttpWebRequest)WebRequest.Create(Api); q.UserAgent = "SilentBearing-Launcher"; q.Timeout = 15000;
            using (var r = q.GetResponse()) using (var s = new StreamReader(r.GetResponseStream(), Encoding.UTF8)) return Newest(s.ReadToEnd(), Mine, Files, out v);
        }

        /// <summary>The newest installer that is newer than this launcher, or null.</summary>
        internal static ReleaseAsset Newest(string json, Version mine, string from, out Version best)
        {
            best = null; ReleaseAsset found = null; var j = new System.Web.Script.Serialization.JavaScriptSerializer { MaxJsonLength = int.MaxValue };
            foreach (Dictionary<string, object> r in j.Deserialize<List<Dictionary<string, object>>>(json))
            {
                if (true.Equals(r["draft"]) || true.Equals(r["prerelease"])) continue; var m = System.Text.RegularExpressions.Regex.Match(Convert.ToString(r["tag_name"]), @"^launcher-v(\d{1,5}\.\d{1,5}\.\d{1,5})$"); if (!m.Success) continue;
                var v = new Version(m.Groups[1].Value); if (v <= mine || best != null && v <= best) continue;
                foreach (Dictionary<string, object> a in ((System.Collections.IEnumerable)r["assets"]).Cast<Dictionary<string, object>>())
                {
                    string url = Convert.ToString(a["browser_download_url"]), sum = a.ContainsKey("digest") ? Convert.ToString(a["digest"]) : ""; if (Convert.ToString(a["name"]) != Setup || !sum.StartsWith("sha256:") || !url.StartsWith(from, StringComparison.Ordinal)) continue;
                    best = v; found = new ReleaseAsset { Name = Setup, Size = Convert.ToInt64(a["size"]), DownloadUrl = url, Digest = sum, UpdatedAt = "" };
                }
            }
            return found;
        }

        /// <summary>Downloads the installer and makes sure it is the very file from the release.</summary>
        public static string Fetch(ReleaseAsset a, Version v, Action<long, long> progress, CancellationToken ct)
        {
            string f = Path.Combine(Temp, Setup); ModpackEngine.DownloadFileWithProgress(a.DownloadUrl, f, progress, ct); string sum; using (var s = SHA256.Create()) using (var i = File.OpenRead(f)) sum = BitConverter.ToString(s.ComputeHash(i)).Replace("-", "");
            FileVersionInfo n = FileVersionInfo.GetVersionInfo(f); bool good = sum.Equals(a.Digest.Substring(7), StringComparison.OrdinalIgnoreCase) && n.ProductName == "Silent Bearing Setup" && new Version(n.FileMajorPart, n.FileMinorPart, n.FileBuildPart) >= v;
            if (!good) { File.Delete(f); throw new Exception("Установщик скачался с ошибкой. Попробуй ещё раз."); } return f;
        }

        public static void Run(string setup, string game)
        {
            game = (game ?? "").TrimEnd('\\'); string args = "/update \"/old=" + Me + "\"" + (game.Length > 3 ? " \"/game=" + game + "\"" : "");
            Process.Start(new ProcessStartInfo { FileName = setup, Arguments = args, UseShellExecute = false, WorkingDirectory = Path.GetTempPath() });
        }
    }
}