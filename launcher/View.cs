// Things drawn by hand: snow and sparks over the camp, and the turning player model.
using System;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace SilentBearing
{
    /// <summary>Square flakes and sparks, the same as in the main menu of the game.</summary>
    internal class Air : FrameworkElement
    {
        private struct P { public double X, Y, S, V, F; }
        private readonly P[] _flakes = new P[90], _sparks = new P[34];
        public string Kind = "snow"; public bool Camp = true; public double Time;
        private static Brush B(byte a, byte r, byte g, byte b) { var x = new SolidColorBrush(Color.FromArgb(a, r, g, b)); x.Freeze(); return x; }
        private static readonly Brush[] Snow = { B(90, 226, 236, 248), B(150, 232, 240, 250), B(215, 240, 246, 252) }, Fire = { B(235, 255, 226, 130), B(225, 255, 176, 62), B(190, 240, 112, 36), B(110, 170, 66, 30) }, Fly = { B(60, 200, 230, 120), B(130, 214, 240, 130), B(220, 236, 250, 170) };
        private static readonly Pen Rain = Line();
        private static Pen Line() { var p = new Pen(B(70, 190, 210, 230), 1.2); p.Freeze(); return p; }

        public Air()
        {
            IsHitTestVisible = false; var r = new Random(14);
            for (int i = 0; i < _flakes.Length; i++) _flakes[i] = new P { X = r.NextDouble(), Y = r.NextDouble(), S = r.NextDouble(), V = .6 + r.NextDouble() * .8, F = r.NextDouble() * 6.28 };
            for (int i = 0; i < _sparks.Length; i++) _sparks[i] = new P { X = r.NextDouble() - .5, Y = r.NextDouble(), S = r.NextDouble(), V = .5 + r.NextDouble() * .7, F = r.NextDouble() * 6.28 };
        }

        protected override void OnRender(DrawingContext d)
        {
            double w = ActualWidth, h = ActualHeight, t = Time; if (w < 1 || h < 1) return;
            if (Camp)
            {
                double k = Math.Max(w / 1920, h / 1080), fx = w / 2 + (.6715 - .5) * 1920 * k, fy = h / 2 + (.846 - .5) * 1080 * k;
                for (int i = 0; i < 26; i++)
                { // tongues of the flame
                    double a = (t * (1.1 + i % 5 * .13) + i * .137) % 1, s = (15 - a * 10) * k * (1 + (i % 3) * .25), x = fx + (Math.Sin(i * 2.4) * 34 * (1 - a * .75) + Math.Sin(t * 4 + i) * 5 * a) * k, y = fy - a * (62 + i % 4 * 12) * k;
                    d.DrawRectangle(Fire[Math.Min(3, (int)(a * 3.6))], null, new Rect(x - s / 2, y - s / 2, s, s));
                }
                foreach (P p in _sparks)
                {
                    double a = (t * .16 * p.V + p.Y) % 1, s = (2.5 + p.S * 4) * k * (1 - a * .5), x = fx + (p.X * 60 + Math.Sin(t * 1.6 + p.F) * 26 * a + a * 50 * p.X) * k, y = fy - (30 + a * 430) * k;
                    d.PushOpacity(1 - a); d.DrawRectangle(Fire[a < .35 ? 0 : a < .7 ? 1 : 2], null, new Rect(x, y, s, s)); d.Pop();
                }
            }
            if (Kind == "none") return;
            for (int i = 0; i < _flakes.Length; i++)
            {
                P p = _flakes[i]; int z = i % 3;
                if (Kind == "rain") { double y = (p.Y + t * p.V * 1.5) % 1.1 * h - 20, x = (p.X + t * .05) % 1 * w; d.DrawLine(Rain, new Point(x, y), new Point(x - 3, y + 14 + 10 * p.S)); }
                else if (Kind == "fireflies") { if (i > 40) break; double g = Math.Sin(t * 1.4 * p.V + p.F); if (g < 0) continue; double x = p.X * w + Math.Sin(t * .5 + p.F) * 40, y = h * (.35 + p.Y * .6) + Math.Cos(t * .7 + p.F) * 20; d.DrawRectangle(Fly[Math.Min(2, (int)(g * 3))], null, new Rect(x, y, 3 + p.S * 2, 3 + p.S * 2)); }
                else if (Kind == "blowout") { double y = h - (p.Y + t * p.V * .09) % 1.05 * h, x = p.X * w + Math.Sin(t * .8 + p.F) * 30, s = 2 + p.S * 3; d.DrawRectangle(Fire[1 + z], null, new Rect(x, y, s, s)); }
                else { double y = (p.Y + t * p.V * (.035 + z * .02)) % 1.05 * h - 10, x = ((p.X + t * .008 * (1 + z)) % 1.02) * w + Math.Sin(t * .9 + p.F) * 12, s = 2 + z * 1.6 + p.S * 1.6; d.DrawRectangle(Snow[z], null, new Rect(x, y, s, s)); }
            }
        }
    }

    /// <summary>The player with the chosen skin; turns by itself and follows the mouse when dragged. Drawn without the video card, so it works everywhere.</summary>
    internal class SkinView : FrameworkElement
    {
        private class Face { public double[][] P; public BitmapSource Pic; public int Limb; public double Pivot, Lift; }
        private readonly System.Collections.Generic.List<Face> _faces = new System.Collections.Generic.List<Face>();
        private double _yaw = -28, _x, _time; private bool _drag, _slim; private System.Drawing.Bitmap _skin;

        public SkinView()
        {
            Cursor = Cursors.SizeWE; ClipToBounds = true; RenderOptions.SetBitmapScalingMode(this, BitmapScalingMode.NearestNeighbor); RenderOptions.SetEdgeMode(this, EdgeMode.Aliased);
            MouseLeftButtonDown += (s, e) => { _drag = true; _x = e.GetPosition(this).X; CaptureMouse(); };
            MouseMove += (s, e) => { if (!_drag) return; double x = e.GetPosition(this).X; _yaw += (x - _x) * .8; _x = x; InvalidateVisual(); };
            MouseLeftButtonUp += (s, e) => { _drag = false; ReleaseMouseCapture(); };
        }
        public void Step(double dt) { _time += dt; if (!_drag) _yaw += dt * 16; InvalidateVisual(); }
        public bool Slim { set { _slim = value; if (_skin != null) Build(); } }
        public void Set(System.Drawing.Bitmap skin, bool slim)
        {
            System.Drawing.Bitmap n = skin != null ? SkinManager.NormalizeSkinTo64x64(skin) : SkinManager.CreateDefaultSteveSkin(); if (_skin != null) _skin.Dispose(); _skin = n; _slim = slim; Build();
        }

        private void Build()
        {
            _faces.Clear(); int w = _slim ? 3 : 4; double ax = _slim ? 5.5 : 6;
            for (int o = 0; o < 2; o++)
            {
                double e = o == 0 ? 0 : .3; bool b = o == 0;
                Box(0, 12, 8, 8, 8, b ? 0 : 32, 0, b ? 0 : .5, 0, 0); Box(0, 2, 8, 12, 4, 16, b ? 16 : 32, e, 0, 0);
                Box(-ax, 2, w, 12, 4, 40, b ? 16 : 32, e, 1, 7); Box(ax, 2, w, 12, 4, b ? 32 : 48, 48, e, 2, 7);
                Box(-2, -10, 4, 12, 4, 0, b ? 16 : 32, e, 3, -4); Box(2, -10, 4, 12, 4, b ? 16 : 0, 48, e, 4, -4);
            }
            InvalidateVisual();
        }

        private void Box(double cx, double cy, int w, int h, int d, int u, int v, double e, int limb, double pivot)
        {
            double x0 = cx - w / 2.0 - e, x1 = cx + w / 2.0 + e, y0 = cy - h / 2.0 - e, y1 = cy + h / 2.0 + e, z1 = d / 2.0 + e, z0 = -z1;
            Add(limb, pivot, e, .96, u + d, v + d, w, h, x0, y1, z1, x1, y1, z1, x0, y0, z1); Add(limb, pivot, e, .8, u + d * 2 + w, v + d, w, h, x1, y1, z0, x0, y1, z0, x1, y0, z0);
            Add(limb, pivot, e, .74, u, v + d, d, h, x0, y1, z0, x0, y1, z1, x0, y0, z0); Add(limb, pivot, e, .84, u + d + w, v + d, d, h, x1, y1, z1, x1, y1, z0, x1, y0, z1);
            Add(limb, pivot, e, 1, u + d, v, w, d, x0, y1, z0, x1, y1, z0, x0, y1, z1); Add(limb, pivot, e, .6, u + d + w, v, w, d, x0, y0, z1, x1, y0, z1, x0, y0, z0);
        }

        /// <summary>A face by three corners: upper left, upper right, lower left; its light is put into the picture at once.</summary>
        private void Add(int limb, double pivot, double lift, double shade, int u, int v, int w, int h, params double[] p)
        {
            int k = Math.Max(1, _skin.Width / 64), pw = w * k, ph = h * k; var b = new byte[pw * ph * 4]; bool any = false;
            for (int y = 0; y < ph; y++) for (int x = 0; x < pw; x++) { System.Drawing.Color c = _skin.GetPixel(u * k + x, v * k + y); if (c.A < 20) continue; any = true; int i = (y * pw + x) * 4; b[i] = (byte)(c.B * shade); b[i + 1] = (byte)(c.G * shade); b[i + 2] = (byte)(c.R * shade); b[i + 3] = c.A; }
            if (!any) return; BitmapSource s = BitmapSource.Create(pw, ph, 96, 96, PixelFormats.Bgra32, null, b, pw * 4); s.Freeze(); _faces.Add(new Face { P = new[] { new[] { p[0], p[1], p[2] }, new[] { p[3], p[4], p[5] }, new[] { p[6], p[7], p[8] } }, Pic = s, Limb = limb, Pivot = pivot, Lift = lift });
        }

        protected override void OnRender(DrawingContext g)
        {
            double W = ActualWidth, H = ActualHeight; g.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, W, H)); if (_faces.Count == 0 || W < 1) return;
            double k = Math.Min(W / 22, H / 38), a = _yaw * Math.PI / 180, ca = Math.Cos(a), sa = Math.Sin(a), cp = Math.Cos(.17), sp = Math.Sin(.17), sw = Math.Sin(_time * 1.7) * .12; var list = new System.Collections.Generic.List<Tuple<double, Face, double[]>>();
            foreach (Face f in _faces)
            {
                double r = f.Limb == 0 ? 0 : f.Limb == 1 || f.Limb == 4 ? sw : -sw, cr = Math.Cos(r), sr = Math.Sin(r); var q = new double[9];
                for (int i = 0; i < 3; i++) { double[] p = f.P[i]; double y = f.Pivot + (p[1] - f.Pivot) * cr - p[2] * sr, z = (p[1] - f.Pivot) * sr + p[2] * cr, x = p[0] * ca + z * sa; z = z * ca - p[0] * sa; q[i * 3] = W / 2 + x * k; q[i * 3 + 1] = H / 2 - (y * cp - z * sp) * k; q[i * 3 + 2] = y * sp + z * cp; }
                if ((q[3] - q[0]) * (q[7] - q[1]) - (q[6] - q[0]) * (q[4] - q[1]) <= 0) continue; // looks away
                list.Add(Tuple.Create((q[5] + q[8]) / 2 + f.Lift * .5, f, q));
            }
            list.Sort((x, y) => x.Item1.CompareTo(y.Item1));
            foreach (var t in list) { double[] q = t.Item3; g.PushTransform(new MatrixTransform(q[3] - q[0], q[4] - q[1], q[6] - q[0], q[7] - q[1], q[0], q[1])); g.DrawImage(t.Item2.Pic, new Rect(0, 0, 1, 1)); g.Pop(); }
        }
    }

#if TEST
    /// <summary>Every button must take the mouse exactly where it is drawn: not beside itself and not under something else.</summary>
    internal static class Hits
    {
        private static System.Windows.Controls.Primitives.ButtonBase Up(DependencyObject o) { while (o != null) { var b = o as System.Windows.Controls.Primitives.ButtonBase; if (b != null && !(b is System.Windows.Controls.Primitives.RepeatButton)) return b; o = o is Visual ? VisualTreeHelper.GetParent(o) : LogicalTreeHelper.GetParent(o); } return null; }
        private static string Name(System.Windows.Controls.Primitives.ButtonBase b) { return b == null ? "nothing" : b.Name.Length > 0 ? b.Name : Convert.ToString(b.Content); }
        private static void All(DependencyObject o, System.Collections.Generic.List<System.Windows.Controls.Primitives.ButtonBase> to) { var b = o as System.Windows.Controls.Primitives.ButtonBase; if (b != null && b.IsVisible && b.IsEnabled && !(b is System.Windows.Controls.Primitives.RepeatButton)) to.Add(b); for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) All(VisualTreeHelper.GetChild(o, i), to); }
        public static string Look(FrameworkElement root, bool centres)
        {
            var bad = new System.Collections.Generic.SortedSet<string>();
            for (double y = 3; y < root.ActualHeight; y += 5) for (double x = 3; x < root.ActualWidth; x += 5)
            {
                var b = Up(root.InputHitTest(new Point(x, y)) as DependencyObject); if (b == null) continue; Rect r = b.TransformToAncestor(root).TransformBounds(new Rect(b.RenderSize)); r.Inflate(1, 1); if (!r.Contains(new Point(x, y))) bad.Add(Name(b) + " takes clicks outside itself");
            }
            if (centres) { var l = new System.Collections.Generic.List<System.Windows.Controls.Primitives.ButtonBase>(); All(root, l); foreach (var b in l)
            {
                Point c = b.TransformToAncestor(root).Transform(new Point(b.ActualWidth / 2, b.ActualHeight / 2)); bool seen = c.X > 0 && c.Y > 0 && c.X < root.ActualWidth && c.Y < root.ActualHeight; for (DependencyObject p = VisualTreeHelper.GetParent(b); p != null && p != root; p = VisualTreeHelper.GetParent(p)) { var v = p as System.Windows.Controls.ScrollViewer; if (v != null && !v.TransformToAncestor(root).TransformBounds(new Rect(v.RenderSize)).Contains(c)) seen = false; }
                if (seen) { var h = Up(root.InputHitTest(c) as DependencyObject); if (h != b) bad.Add(Name(b) + " is covered by " + Name(h)); }
            } }
            return string.Join("; ", bad);
        }
    }
#endif
}
