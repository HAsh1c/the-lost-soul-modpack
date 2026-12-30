using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;

namespace SilentBearing
{
    internal static class SkinManager
    {
        public static Bitmap LoadSkinBitmap(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                byte[] bytes = File.ReadAllBytes(path);
                using (var ms = new MemoryStream(bytes))
                using (var raw = new Bitmap(ms))
                {
                    var bmp = new Bitmap(raw.Width, raw.Height, PixelFormat.Format32bppArgb);
                    using (var g = Graphics.FromImage(bmp))
                    {
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        g.DrawImage(raw, 0, 0, raw.Width, raw.Height);
                    }
                    return bmp;
                }
            }
            catch { return null; }
        }

        public static Bitmap CreateDefaultSteveSkin()
        {
            // Clean procedural 64x64 fallback skin if no skin is downloaded/selected yet
            var bmp = new Bitmap(64, 64, PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                g.Clear(Color.Transparent);
                // Head (skin tone + hair + eyes)
                using (var brSkin = new SolidBrush(Color.FromArgb(204, 158, 126)))
                using (var brHair = new SolidBrush(Color.FromArgb(62, 42, 28)))
                using (var brShirt = new SolidBrush(Color.FromArgb(52, 74, 64)))
                using (var brPants = new SolidBrush(Color.FromArgb(44, 52, 64)))
                using (var brBoots = new SolidBrush(Color.FromArgb(36, 32, 30)))
                {
                    // Head box (0,0)-(32,16)
                    g.FillRectangle(brSkin, 0, 8, 32, 8);
                    g.FillRectangle(brHair, 8, 0, 8, 8);
                    g.FillRectangle(brHair, 0, 8, 8, 3);
                    g.FillRectangle(brHair, 8, 8, 8, 2);
                    g.FillRectangle(brHair, 16, 8, 8, 3);
                    g.FillRectangle(brHair, 24, 8, 8, 6);
                    // Eyes & mouth on front face (8,8)-(16,16)
                    bmp.SetPixel(9, 12, Color.White); bmp.SetPixel(10, 12, Color.FromArgb(56, 86, 128));
                    bmp.SetPixel(13, 12, Color.FromArgb(56, 86, 128)); bmp.SetPixel(14, 12, Color.White);
                    g.FillRectangle(new SolidBrush(Color.FromArgb(148, 98, 76)), 10, 14, 4, 1);

                    // Body (16,16)-(40,32)
                    g.FillRectangle(brShirt, 16, 16, 24, 16);
                    // Right arm (40,16)-(56,32) & Left arm (32,48)-(48,64)
                    g.FillRectangle(brShirt, 40, 16, 16, 10);
                    g.FillRectangle(brSkin, 40, 26, 16, 6);
                    g.FillRectangle(brShirt, 32, 48, 16, 10);
                    g.FillRectangle(brSkin, 32, 58, 16, 6);
                    // Right leg (0,16)-(16,32) & Left leg (16,48)-(32,64)
                    g.FillRectangle(brPants, 0, 16, 16, 13);
                    g.FillRectangle(brBoots, 0, 29, 16, 3);
                    g.FillRectangle(brPants, 16, 48, 16, 13);
                    g.FillRectangle(brBoots, 16, 61, 16, 3);
                }
            }
            return bmp;
        }

        public static string TryDownloadElySkin(string nick, string gameDir)
        {
            if (string.IsNullOrWhiteSpace(nick)) return null;
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | SecurityProtocolType.Tls12;
                string url = "http://skinsystem.ely.by/skins/" + Uri.EscapeDataString(nick.Trim()) + ".png";
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "TheLostSoul-Launcher/3.1";
                req.Timeout = 8000;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var ms = new MemoryStream())
                {
                    resp.GetResponseStream().CopyTo(ms);
                    byte[] data = ms.ToArray();
                    if (data.Length > 100 && data[0] == 0x89 && data[1] == 0x50)
                    {
                        Directory.CreateDirectory(gameDir);
                        string outPath = Path.Combine(gameDir, "tls_ely_skin.png");
                        File.WriteAllBytes(outPath, data);
                        return outPath;
                    }
                }
            }
            catch { }
            return null;
        }

        public static bool DetectSlimModel(Bitmap bmp)
        {
            if (bmp == null || bmp.Height < bmp.Width) return false;
            // In 64x64 (or scaled HD) slim skins, pixels at (54,20) and (55,20) are transparent
            int sx = bmp.Width / 64;
            if (sx < 1) return false;
            try
            {
                Color c1 = bmp.GetPixel(Math.Min(bmp.Width - 1, 54 * sx), Math.Min(bmp.Height - 1, 20 * sx));
                Color c2 = bmp.GetPixel(Math.Min(bmp.Width - 1, 55 * sx), Math.Min(bmp.Height - 1, 20 * sx));
                return c1.A < 10 && c2.A < 10;
            }
            catch { return false; }
        }

        public static Bitmap NormalizeSkinTo64x64(Bitmap src)
        {
            if (src == null) return null;
            // If already square (64x64, 128x128, 256x256, etc.), clone as 32bppArgb
            if (src.Width == src.Height)
            {
                var sq = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppArgb);
                using (var g = Graphics.FromImage(sq))
                {
                    g.InterpolationMode = InterpolationMode.NearestNeighbor;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    g.DrawImage(src, 0, 0, src.Width, src.Height);
                }
                return sq;
            }
            // Legacy 2:1 skin (e.g. 64x32 -> 64x64)
            int size = src.Width;
            var dst = new Bitmap(size, size, PixelFormat.Format32bppArgb);
            int s = Math.Max(1, size / 64);
            using (var g = Graphics.FromImage(dst))
            {
                g.Clear(Color.Transparent);
                g.InterpolationMode = InterpolationMode.NearestNeighbor;
                g.PixelOffsetMode = PixelOffsetMode.Half;
                g.DrawImage(src, 0, 0, src.Width, src.Height);
                // Copy right leg (0,16,16,16) -> left leg (16,48,16,16)
                g.DrawImage(src, new Rectangle(16 * s, 48 * s, 16 * s, 16 * s), new Rectangle(0, 16 * s, 16 * s, 16 * s), GraphicsUnit.Pixel);
                // Copy right arm (40,16,16,16) -> left arm (32,48,16,16)
                g.DrawImage(src, new Rectangle(32 * s, 48 * s, 16 * s, 16 * s), new Rectangle(40 * s, 16 * s, 16 * s, 16 * s), GraphicsUnit.Pixel);
            }
            return dst;
        }

        public static void ApplyCustomSkinResourcePack(string gameDir, string skinPngPath, bool enabled)
        {
            if (string.IsNullOrWhiteSpace(gameDir) || !Directory.Exists(gameDir)) return;
            string rpDir = Path.Combine(gameDir, "resourcepacks", "TLS_Custom_Skin");
            string optPath = Path.Combine(gameDir, "options.txt");

            if (!enabled || string.IsNullOrWhiteSpace(skinPngPath) || !File.Exists(skinPngPath))
            {
                // Disable in options.txt if present
                UpdateOptionsResourcePack(optPath, "file/TLS_Custom_Skin", false);
                return;
            }

            using (var raw = LoadSkinBitmap(skinPngPath))
            using (var norm = NormalizeSkinTo64x64(raw))
            {
                if (norm == null) return;

                string wideDir = Path.Combine(rpDir, "assets", "minecraft", "textures", "entity", "player", "wide");
                string slimDir = Path.Combine(rpDir, "assets", "minecraft", "textures", "entity", "player", "slim");
                Directory.CreateDirectory(wideDir);
                Directory.CreateDirectory(slimDir);

                string mcmeta = "{\n  \"pack\": {\n    \"pack_format\": 34,\n    \"description\": \"Silent Bearing: свой скин\"\n  }\n}\n";
                File.WriteAllText(Path.Combine(rpDir, "pack.mcmeta"), mcmeta, new UTF8Encoding(false));

                string[] names = { "steve.png", "alex.png", "ari.png", "efe.png", "kai.png", "makena.png", "noor.png", "sunny.png", "zuri.png" };
                using (var ms = new MemoryStream())
                {
                    norm.Save(ms, ImageFormat.Png);
                    byte[] pngBytes = ms.ToArray();
                    foreach (string n in names)
                    {
                        File.WriteAllBytes(Path.Combine(wideDir, n), pngBytes);
                        File.WriteAllBytes(Path.Combine(slimDir, n), pngBytes);
                    }
                }
            }

            UpdateOptionsResourcePack(optPath, "file/TLS_Custom_Skin", true);
        }

        private static void UpdateOptionsResourcePack(string optPath, string packEntry, bool enable)
        {
            if (!File.Exists(optPath)) return;
            try
            {
                string[] lines = File.ReadAllLines(optPath, Encoding.UTF8);
                bool changed = false;
                string quoted = "\"" + packEntry + "\"";
                for (int i = 0; i < lines.Length; i++)
                {
                    if (!lines[i].StartsWith("resourcePacks:", StringComparison.Ordinal)) continue;
                    string val = lines[i].Substring("resourcePacks:".Length).Trim();
                    if (!val.StartsWith("[") || !val.EndsWith("]")) break;
                    string inner = val.Substring(1, val.Length - 2);
                    var items = new List<string>();
                    foreach (string part in inner.Split(','))
                    {
                        string t = part.Trim();
                        if (t.Length > 0 && !string.Equals(t, quoted, StringComparison.OrdinalIgnoreCase))
                            items.Add(t);
                    }
                    if (enable) items.Add(quoted);
                    lines[i] = "resourcePacks:[" + string.Join(",", items.ToArray()) + "]";
                    changed = true;
                    break;
                }
                if (changed) File.WriteAllLines(optPath, lines, new UTF8Encoding(false));
            }
            catch { }
        }
    }
}
