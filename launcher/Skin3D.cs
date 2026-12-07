using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Text;
using System.Windows.Forms;

namespace TheLostSoulLauncher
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

                string mcmeta = "{\n  \"pack\": {\n    \"pack_format\": 34,\n    \"description\": \"The Lost Soul Custom Skin\"\n  }\n}\n";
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

    internal class Skin3DControl : Control
    {
        private struct Vec3
        {
            public float X, Y, Z;
            public Vec3(float x, float y, float z) { X = x; Y = y; Z = z; }
        }

        private class Face
        {
            public Vec3[] V = new Vec3[4];
            public float Depth;
            public float Shade;
            public Color[,] Pixels;
            public int Pw, Ph;
            public bool IsOverlay;
        }

        private Bitmap _skin;
        private bool _slim;
        private float _yaw = -28f;
        private float _pitch = 10f;
        private float _animPhase = 0f;
        private bool _dragging;
        private Point _lastMouse;
        private bool _autoRotate = true;
        private readonly Timer _timer;

        public bool SlimModel
        {
            get { return _slim; }
            set { _slim = value; Invalidate(); }
        }

        public bool AutoRotate
        {
            get { return _autoRotate; }
            set { _autoRotate = value; }
        }

        public Skin3DControl()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            Cursor = Cursors.SizeWE;
            _skin = SkinManager.CreateDefaultSteveSkin();

            _timer = new Timer { Interval = 33 };
            _timer.Tick += (s, e) =>
            {
                if (!Visible) return;
                _animPhase += 0.055f;
                if (_autoRotate && !_dragging)
                    _yaw = (_yaw + 0.65f) % 360f;
                Invalidate();
            };
            _timer.Start();
        }

        public void SetSkin(Bitmap bmp, bool slim)
        {
            var old = _skin;
            _skin = bmp != null ? SkinManager.NormalizeSkinTo64x64(bmp) : SkinManager.CreateDefaultSteveSkin();
            _slim = slim;
            if (old != null && old != _skin) { try { old.Dispose(); } catch { } }
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                _lastMouse = e.Location;
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                _yaw += (e.X - _lastMouse.X) * 0.9f;
                _pitch = Math.Max(-40f, Math.Min(40f, _pitch + (e.Y - _lastMouse.Y) * 0.6f));
                _lastMouse = e.Location;
                Invalidate();
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            _dragging = false;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _timer.Stop();
                _timer.Dispose();
                if (_skin != null) { _skin.Dispose(); _skin = null; }
            }
            base.Dispose(disposing);
        }

        private Vec3 RotatePoint(Vec3 p, float yawRad, float pitchRad)
        {
            float cy = (float)Math.Cos(yawRad), sy = (float)Math.Sin(yawRad);
            float x1 = p.X * cy - p.Z * sy;
            float z1 = p.X * sy + p.Z * cy;
            float cp = (float)Math.Cos(pitchRad), sp = (float)Math.Sin(pitchRad);
            float y2 = p.Y * cp - z1 * sp;
            float z2 = p.Y * sp + z1 * cp;
            return new Vec3(x1, y2, z2);
        }

        private Vec3 RotX(Vec3 p, float cx, float cy, float cz, float angleRad)
        {
            float dy = p.Y - cy, dz = p.Z - cz;
            float c = (float)Math.Cos(angleRad), s = (float)Math.Sin(angleRad);
            return new Vec3(p.X, cy + dy * c - dz * s, cz + dy * s + dz * c);
        }

        private Color[,] SampleRect(int u, int v, int w, int h)
        {
            var res = new Color[w, h];
            if (_skin == null) return res;
            float sx = _skin.Width / 64f;
            float sy = _skin.Height / 64f;
            for (int ix = 0; ix < w; ix++)
            {
                int px = Math.Max(0, Math.Min(_skin.Width - 1, (int)((u + ix + 0.5f) * sx)));
                for (int iy = 0; iy < h; iy++)
                {
                    int py = Math.Max(0, Math.Min(_skin.Height - 1, (int)((v + iy + 0.5f) * sy)));
                    res[ix, iy] = _skin.GetPixel(px, py);
                }
            }
            return res;
        }

        private void AddBox(List<Face> faces, float cx, float cy, float cz, float w, float h, float d,
            int u, int v, int tw, int th, int td, float inflate, float swingX, float pivotY, float yawRad, float pitchRad, bool isOverlay)
        {
            float hw = w * 0.5f + inflate;
            float hh = h * 0.5f + inflate;
            float hd = d * 0.5f + inflate;

            // 8 corners in model space (Y up: top = +hh, bottom = -hh; +Z is front)
            Vec3[] raw = new Vec3[8];
            raw[0] = new Vec3(cx - hw, cy + hh, cz + hd); // Front-Top-Left
            raw[1] = new Vec3(cx + hw, cy + hh, cz + hd); // Front-Top-Right
            raw[2] = new Vec3(cx + hw, cy - hh, cz + hd); // Front-Bot-Right
            raw[3] = new Vec3(cx - hw, cy - hh, cz + hd); // Front-Bot-Left
            raw[4] = new Vec3(cx - hw, cy + hh, cz - hd); // Back-Top-Left
            raw[5] = new Vec3(cx + hw, cy + hh, cz - hd); // Back-Top-Right
            raw[6] = new Vec3(cx + hw, cy - hh, cz - hd); // Back-Bot-Right
            raw[7] = new Vec3(cx - hw, cy - hh, cz - hd); // Back-Bot-Left

            Vec3[] pts = new Vec3[8];
            for (int i = 0; i < 8; i++)
            {
                Vec3 p = swingX != 0f ? RotX(raw[i], cx, pivotY, cz, swingX) : raw[i];
                pts[i] = RotatePoint(p, yawRad, pitchRad);
            }

            // Standard Minecraft UV layout for box (u, v, tw, th, td):
            // Front:  (u + td,          v + td, tw, th)
            // Back:   (u + td*2 + tw,   v + td, tw, th)
            // Right:  (u,               v + td, td, th)  (-X side, character's right)
            // Left:   (u + td + tw,     v + td, td, th)  (+X side, character's left)
            // Top:    (u + td,          v,      tw, td)
            // Bottom: (u + td + tw,     v,      tw, td)
            AddQuad(faces, pts[0], pts[1], pts[2], pts[3], u + td, v + td, tw, th, isOverlay);          // Front (+Z)
            AddQuad(faces, pts[5], pts[4], pts[7], pts[6], u + td * 2 + tw, v + td, tw, th, isOverlay); // Back (-Z)
            AddQuad(faces, pts[4], pts[0], pts[3], pts[7], u, v + td, td, th, isOverlay);               // Right (-X)
            AddQuad(faces, pts[1], pts[5], pts[6], pts[2], u + td + tw, v + td, td, th, isOverlay);     // Left (+X)
            AddQuad(faces, pts[4], pts[5], pts[1], pts[0], u + td, v, tw, td, isOverlay);               // Top (+Y)
            AddQuad(faces, pts[3], pts[2], pts[6], pts[7], u + td + tw, v, tw, td, isOverlay);          // Bottom (-Y)
        }

        private void AddQuad(List<Face> faces, Vec3 tl, Vec3 tr, Vec3 br, Vec3 bl, int u, int v, int pw, int ph, bool isOverlay)
        {
            // Outward normal via cross product (bl - tl) x (tr - tl) in right-handed Y-up, +Z-front space
            float ax = tr.X - tl.X, ay = tr.Y - tl.Y, az = tr.Z - tl.Z;
            float bx = bl.X - tl.X, by = bl.Y - tl.Y, bz = bl.Z - tl.Z;
            float nx = by * az - bz * ay;
            float ny = bz * ax - bx * az;
            float nz = bx * ay - by * ax;

            // Backface culling (camera sits at +Z looking toward -Z; front-facing quads have nz > 0)
            if (nz <= 0.0001f) return;

            float len = (float)Math.Sqrt(nx * nx + ny * ny + nz * nz);
            if (len < 0.0001f) return;
            nx /= len; ny /= len; nz /= len;

            // Soft directional lighting (bright enough for dark skins)
            float light = Math.Max(0f, nx * 0.25f + ny * 0.45f + nz * 0.85f);
            float shade = 0.78f + 0.22f * light;

            var pixels = SampleRect(u, v, pw, ph);
            if (isOverlay)
            {
                bool anyVisible = false;
                for (int x = 0; x < pw && !anyVisible; x++)
                    for (int y = 0; y < ph; y++)
                        if (pixels[x, y].A > 20) { anyVisible = true; break; }
                if (!anyVisible) return;
            }

            faces.Add(new Face
            {
                V = new[] { tl, tr, br, bl },
                Depth = (tl.Z + tr.Z + br.Z + bl.Z) * 0.25f + (isOverlay ? 0.12f : 0f),
                Shade = shade,
                Pixels = pixels,
                Pw = pw,
                Ph = ph,
                IsOverlay = isOverlay
            });
        }

        private PointF Project(Vec3 p, float cx, float cy, float scale)
        {
            float persp = 95f / (95f - p.Z);
            return new PointF(cx + p.X * scale * persp, cy - p.Y * scale * persp);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;

            // Background gradient card
            using (var bg = new LinearGradientBrush(ClientRectangle, Color.FromArgb(16, 22, 33), Color.FromArgb(10, 14, 22), 90f))
                g.FillRectangle(bg, ClientRectangle);

            float cx = Width * 0.5f;
            float cy = Height * 0.50f;
            float scale = Math.Min(Width / 22f, Height / 36f);

            // Subtle floor shadow
            using (var shBr = new SolidBrush(Color.FromArgb(65, 0, 0, 0)))
                g.FillEllipse(shBr, cx - scale * 6.5f, cy + scale * 13.8f, scale * 13f, scale * 3.0f);

            float yawRad = _yaw * (float)Math.PI / 180f;
            float pitchRad = _pitch * (float)Math.PI / 180f;
            float swing = (float)Math.Sin(_animPhase) * 0.14f;

            int armW = _slim ? 3 : 4;
            float armOffset = _slim ? 5.5f : 6.0f;

            var faces = new List<Face>(96);
            // Model centered vertically around Y = 0 (total height 32: legs -16..-4, torso -4..8, head 8..16)
            // Head + Hat
            AddBox(faces, 0, 12, 0, 8, 8, 8, 0, 0, 8, 8, 8, 0f, 0f, 8f, yawRad, pitchRad, false);
            AddBox(faces, 0, 12, 0, 8, 8, 8, 32, 0, 8, 8, 8, 0.45f, 0f, 8f, yawRad, pitchRad, true);
            // Body + Jacket
            AddBox(faces, 0, 2, 0, 8, 12, 4, 16, 16, 8, 12, 4, 0f, 0f, 0f, yawRad, pitchRad, false);
            AddBox(faces, 0, 2, 0, 8, 12, 4, 16, 32, 8, 12, 4, 0.25f, 0f, 0f, yawRad, pitchRad, true);
            // Right Arm (-X) + Sleeve
            AddBox(faces, -armOffset, 2, 0, armW, 12, 4, 40, 16, armW, 12, 4, 0f, swing, 7f, yawRad, pitchRad, false);
            AddBox(faces, -armOffset, 2, 0, armW, 12, 4, 40, 32, armW, 12, 4, 0.25f, swing, 7f, yawRad, pitchRad, true);
            // Left Arm (+X) + Sleeve
            AddBox(faces, armOffset, 2, 0, armW, 12, 4, 32, 48, armW, 12, 4, 0f, -swing, 7f, yawRad, pitchRad, false);
            AddBox(faces, armOffset, 2, 0, armW, 12, 4, 48, 48, armW, 12, 4, 0.25f, -swing, 7f, yawRad, pitchRad, true);
            // Right Leg (-X) + Pants
            AddBox(faces, -2, -10, 0, 4, 12, 4, 0, 16, 4, 12, 4, 0f, -swing * 0.7f, -4f, yawRad, pitchRad, false);
            AddBox(faces, -2, -10, 0, 4, 12, 4, 0, 32, 4, 12, 4, 0.25f, -swing * 0.7f, -4f, yawRad, pitchRad, true);
            // Left Leg (+X) + Pants
            AddBox(faces, 2, -10, 0, 4, 12, 4, 16, 48, 4, 12, 4, 0f, swing * 0.7f, -4f, yawRad, pitchRad, false);
            AddBox(faces, 2, -10, 0, 4, 12, 4, 0, 48, 4, 12, 4, 0.25f, swing * 0.7f, -4f, yawRad, pitchRad, true);

            // Painter's algorithm: far -> near
            faces.Sort((a, b) => a.Depth.CompareTo(b.Depth));

            g.SmoothingMode = SmoothingMode.None;
            var quad = new PointF[4];
            foreach (var f in faces)
            {
                PointF p0 = Project(f.V[0], cx, cy, scale);
                PointF p1 = Project(f.V[1], cx, cy, scale);
                PointF p2 = Project(f.V[2], cx, cy, scale);
                PointF p3 = Project(f.V[3], cx, cy, scale);

                float invW = 1f / f.Pw;
                float invH = 1f / f.Ph;

                for (int iy = 0; iy < f.Ph; iy++)
                {
                    float v0 = iy * invH;
                    float v1 = (iy + 1) * invH;
                    PointF l0 = Lerp(p0, p3, v0), r0 = Lerp(p1, p2, v0);
                    PointF l1 = Lerp(p0, p3, v1), r1 = Lerp(p1, p2, v1);

                    for (int ix = 0; ix < f.Pw; ix++)
                    {
                        Color col = f.Pixels[ix, iy];
                        if (col.A < 20) continue;

                        int r = Math.Min(255, (int)(col.R * f.Shade));
                        int gr = Math.Min(255, (int)(col.G * f.Shade));
                        int b = Math.Min(255, (int)(col.B * f.Shade));

                        float u0 = ix * invW;
                        float u1 = (ix + 1) * invW;
                        quad[0] = Lerp(l0, r0, u0);
                        quad[1] = Lerp(l0, r0, u1);
                        quad[2] = Lerp(l1, r1, u1);
                        quad[3] = Lerp(l1, r1, u0);

                        using (var br = new SolidBrush(Color.FromArgb(col.A, r, gr, b)))
                            g.FillPolygon(br, quad);
                    }
                }
            }

            // Hint overlay at bottom
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (var fHint = new Font("Segoe UI", 8f))
            using (var br = new SolidBrush(Color.FromArgb(130, 168, 186, 206)))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center })
                g.DrawString("Зажмите ЛКМ, чтобы вращать 3D-модель", fHint, br, new RectangleF(0, Height - 24, Width, 18), sf);
        }

        private static PointF Lerp(PointF a, PointF b, float t)
        {
            return new PointF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }
    }
}
