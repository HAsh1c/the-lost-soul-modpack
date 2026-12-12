using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TheLostSoulLauncher
{
    internal static class UiDraw
    {
        public static GraphicsPath RoundedRect(Rectangle r, int radius)
        {
            return ChamferRect(r, Math.Min(radius, 8));
        }

        public static GraphicsPath ChamferRect(Rectangle r, int cut)
        {
            var path = new GraphicsPath();
            int c = Math.Max(0, Math.Min(cut, Math.Min(r.Width / 3, r.Height / 3)));
            if (c <= 0) { path.AddRectangle(r); return path; }
            path.AddPolygon(new[]
            {
                new Point(r.X + c, r.Y),
                new Point(r.Right - c, r.Y),
                new Point(r.Right, r.Y + c),
                new Point(r.Right, r.Bottom - c),
                new Point(r.Right - c, r.Bottom),
                new Point(r.X + c, r.Bottom),
                new Point(r.X, r.Bottom - c),
                new Point(r.X, r.Y + c)
            });
            path.CloseFigure();
            return path;
        }

        public static void DrawCornerBrackets(Graphics g, Rectangle r, int len, Color color)
        {
            using (var pen = new Pen(color, 1.4f))
            {
                // Top-left
                g.DrawLine(pen, r.X, r.Y + len, r.X, r.Y);
                g.DrawLine(pen, r.X, r.Y, r.X + len, r.Y);
                // Top-right
                g.DrawLine(pen, r.Right - len, r.Y, r.Right, r.Y);
                g.DrawLine(pen, r.Right, r.Y, r.Right, r.Y + len);
                // Bottom-left
                g.DrawLine(pen, r.X, r.Bottom - len, r.X, r.Bottom);
                g.DrawLine(pen, r.X, r.Bottom, r.X + len, r.Bottom);
                // Bottom-right
                g.DrawLine(pen, r.Right - len, r.Bottom, r.Right, r.Bottom);
                g.DrawLine(pen, r.Right, r.Bottom - len, r.Right, r.Bottom);
            }
        }

        public static Image LoadEmbeddedImage(string resName)
        {
            try
            {
                using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(resName))
                {
                    if (s == null) return null;
                    using (var ms = new MemoryStream())
                    {
                        s.CopyTo(ms);
                        ms.Position = 0;
                        return Image.FromStream(ms);
                    }
                }
            }
            catch { return null; }
        }
    }

    internal enum TlsButtonStyle { Amber, Danger, Ghost, NavItem, NavActive, HeaderGhost, HeaderClose }

    internal class TlsButton : Control
    {
        public TlsButtonStyle ButtonStyle { get; set; }
        public int CornerRadius { get; set; }
        public ContentAlignment TextAlign { get; set; }
        public string SubText { get; set; }
        private bool _hover;
        private bool _down;

        public TlsButton()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
            CornerRadius = 9;
            ButtonStyle = TlsButtonStyle.Ghost;
            TextAlign = ContentAlignment.MiddleCenter;
            Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        }

        protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _down = true; Invalidate(); } base.OnMouseDown(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            int cut = (ButtonStyle == TlsButtonStyle.NavActive || ButtonStyle == TlsButtonStyle.NavItem) ? 4 : Math.Min(CornerRadius, 8);
            using (var path = UiDraw.ChamferRect(r, cut))
            {
                Color cTop, cBot, border, fg;
                if (!Enabled)
                {
                    cTop = Color.FromArgb(140, 20, 22, 26);
                    cBot = Color.FromArgb(140, 15, 17, 20);
                    border = Color.FromArgb(30, 180, 188, 196);
                    fg = Color.FromArgb(92, 98, 108);
                }
                else if (ButtonStyle == TlsButtonStyle.Amber)
                {
                    cTop = _down ? Color.FromArgb(196, 120, 38) : (_hover ? Color.FromArgb(255, 188, 92) : Color.FromArgb(236, 160, 66));
                    cBot = _down ? Color.FromArgb(158, 92, 26) : (_hover ? Color.FromArgb(218, 138, 46) : Color.FromArgb(196, 118, 38));
                    border = _hover ? Color.FromArgb(210, 255, 232, 185) : Color.FromArgb(145, 255, 212, 146);
                    fg = Color.FromArgb(14, 15, 18);
                }
                else if (ButtonStyle == TlsButtonStyle.Danger)
                {
                    cTop = _hover ? Color.FromArgb(214, 64, 64) : Color.FromArgb(178, 48, 48);
                    cBot = _hover ? Color.FromArgb(168, 40, 40) : Color.FromArgb(138, 32, 32);
                    border = Color.FromArgb(125, 255, 162, 162);
                    fg = Color.White;
                }
                else if (ButtonStyle == TlsButtonStyle.NavActive)
                {
                    cTop = Color.FromArgb(34, 236, 160, 66);
                    cBot = Color.FromArgb(18, 236, 160, 66);
                    border = Color.FromArgb(72, 236, 160, 66);
                    fg = Color.FromArgb(255, 204, 126);
                }
                else if (ButtonStyle == TlsButtonStyle.NavItem)
                {
                    cTop = _hover ? Color.FromArgb(24, 210, 218, 226) : Color.Transparent;
                    cBot = cTop;
                    border = _hover ? Color.FromArgb(36, 210, 218, 226) : Color.Transparent;
                    fg = _hover ? Color.FromArgb(242, 246, 250) : Color.FromArgb(148, 156, 168);
                }
                else if (ButtonStyle == TlsButtonStyle.HeaderClose)
                {
                    cTop = _hover ? Color.FromArgb(215, 198, 46, 46) : Color.FromArgb(65, 20, 22, 26);
                    cBot = cTop;
                    border = _hover ? Color.FromArgb(160, 255, 130, 130) : Color.FromArgb(32, 190, 200, 210);
                    fg = _hover ? Color.White : Color.FromArgb(168, 176, 186);
                }
                else if (ButtonStyle == TlsButtonStyle.HeaderGhost)
                {
                    cTop = _hover ? Color.FromArgb(185, 34, 38, 44) : Color.FromArgb(95, 18, 21, 26);
                    cBot = cTop;
                    border = _hover ? Color.FromArgb(150, 236, 160, 66) : Color.FromArgb(38, 190, 200, 210);
                    fg = _hover ? Color.FromArgb(252, 204, 132) : Color.FromArgb(182, 190, 200);
                }
                else
                {
                    cTop = _down ? Color.FromArgb(235, 18, 21, 26) : (_hover ? Color.FromArgb(238, 32, 37, 44) : Color.FromArgb(215, 20, 24, 29));
                    cBot = _down ? Color.FromArgb(235, 14, 16, 20) : (_hover ? Color.FromArgb(238, 24, 28, 34) : Color.FromArgb(215, 14, 17, 21));
                    border = _hover ? Color.FromArgb(170, 236, 160, 66) : Color.FromArgb(46, 190, 200, 210);
                    fg = _hover ? Color.White : Color.FromArgb(216, 222, 230);
                }

                if (cTop.A > 0)
                {
                    using (var br = new LinearGradientBrush(r, cTop, cBot, LinearGradientMode.Vertical))
                        g.FillPath(br, path);
                }
                if (border.A > 0)
                {
                    using (var pen = new Pen(border, 1f))
                        g.DrawPath(pen, path);
                }
                if (ButtonStyle == TlsButtonStyle.NavActive)
                {
                    using (var brBar = new SolidBrush(Color.FromArgb(242, 168, 72)))
                        g.FillRectangle(brBar, 8, Height - 3, Width - 16, 2);
                }
                else if (ButtonStyle == TlsButtonStyle.Amber && Enabled)
                {
                    using (var penTop = new Pen(Color.FromArgb(95, 255, 242, 210), 1f))
                        g.DrawLine(penTop, cut + 2, 1, Width - cut - 3, 1);
                }

                if (!string.IsNullOrEmpty(SubText))
                {
                    var topR = new Rectangle(6, 6, Width - 12, (Height / 2) - 4);
                    var subR = new Rectangle(6, (Height / 2) + 1, Width - 12, (Height / 2) - 6);
                    Color subFg = (ButtonStyle == TlsButtonStyle.Amber)
                        ? Color.FromArgb(46, 34, 20)
                        : (_hover ? Color.FromArgb(204, 214, 226) : Color.FromArgb(136, 152, 170));
                    TextRenderer.DrawText(g, Text, Font, topR, fg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                    using (var subFont = new Font("Segoe UI", 7.4f, FontStyle.Regular))
                        TextRenderer.DrawText(g, SubText, subFont, subR, subFg, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
                }
                else
                {
                    TextFormatFlags flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis;
                    Rectangle tr = new Rectangle(0, 0, Width, Height);
                    if (TextAlign == ContentAlignment.MiddleLeft)
                    {
                        flags |= TextFormatFlags.Left;
                        tr = new Rectangle(16, 0, Width - 24, Height);
                    }
                    else
                    {
                        flags |= TextFormatFlags.HorizontalCenter;
                    }
                    TextRenderer.DrawText(g, Text, Font, tr, fg, flags);
                }
            }
        }
    }

    internal class TlsProgressBar : Control
    {
        private int _value;
        public int Value
        {
            get { return _value; }
            set { int v = Math.Max(0, Math.Min(100, value)); if (_value != v) { _value = v; Invalidate(); } }
        }

        public TlsProgressBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new Rectangle(0, 0, Width - 1, Height - 1);
            using (var bg = new SolidBrush(Color.FromArgb(225, 16, 19, 24))) g.FillRectangle(bg, r);
            using (var pen = new Pen(Color.FromArgb(44, 196, 206, 218), 1f)) g.DrawRectangle(pen, r);

            if (_value > 0)
            {
                int fw = Math.Max(4, (int)((Width - 2) * (_value / 100.0)));
                var fr = new Rectangle(1, 1, Math.Min(Width - 2, fw), Math.Max(1, Height - 2));
                using (var br = new LinearGradientBrush(fr, Color.FromArgb(196, 118, 38), Color.FromArgb(255, 198, 102), LinearGradientMode.Horizontal))
                    g.FillRectangle(br, fr);
                // Subtle tactical segment ticks
                using (var tickPen = new Pen(Color.FromArgb(75, 12, 14, 18), 1f))
                {
                    for (int tx = 18; tx < fr.Right; tx += 18)
                        g.DrawLine(tickPen, tx, 1, tx, Height - 2);
                }
            }
        }
    }

    internal class TlsRamSlider : Control
    {
        public int Minimum { get; set; }
        public int Maximum { get; set; }
        private int _value = 8;
        public int Value
        {
            get { return _value; }
            set
            {
                int v = Math.Max(Minimum, Math.Min(Maximum, value));
                if (_value != v) { _value = v; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
            }
        }
        public event EventHandler ValueChanged;
        private bool _dragging;

        public TlsRamSlider()
        {
            Minimum = 4; Maximum = 16;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }

        private void UpdateFromX(int x)
        {
            int pad = 9;
            int usable = Math.Max(1, Width - pad * 2);
            double ratio = Math.Max(0.0, Math.Min(1.0, (x - pad) / (double)usable));
            Value = Minimum + (int)Math.Round(ratio * (Maximum - Minimum));
        }

        protected override void OnMouseDown(MouseEventArgs e) { if (e.Button == MouseButtons.Left) { _dragging = true; UpdateFromX(e.X); } base.OnMouseDown(e); }
        protected override void OnMouseMove(MouseEventArgs e) { if (_dragging) UpdateFromX(e.X); base.OnMouseMove(e); }
        protected override void OnMouseUp(MouseEventArgs e) { _dragging = false; base.OnMouseUp(e); }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int pad = 9, cy = Height / 2, trackH = 6;
            var trackRect = new Rectangle(pad, cy - trackH / 2, Width - pad * 2, trackH);
            using (var p = UiDraw.RoundedRect(trackRect, 3))
            using (var br = new SolidBrush(Color.FromArgb(225, 24, 31, 42)))
                g.FillPath(br, p);

            double ratio = (Maximum > Minimum) ? (_value - Minimum) / (double)(Maximum - Minimum) : 0;
            int thumbX = pad + (int)Math.Round(ratio * (Width - pad * 2));
            if (thumbX > pad + 2)
            {
                var fillRect = new Rectangle(pad, cy - trackH / 2, thumbX - pad, trackH);
                using (var p = UiDraw.RoundedRect(fillRect, 3))
                using (var br = new LinearGradientBrush(fillRect, Color.FromArgb(186, 118, 48), Color.FromArgb(238, 178, 102), LinearGradientMode.Horizontal))
                    g.FillPath(br, p);
            }

            var thumbRect = new Rectangle(thumbX - 7, cy - 7, 14, 14);
            using (var br = new SolidBrush(Color.FromArgb(244, 188, 120))) g.FillEllipse(br, thumbRect);
            using (var pen = new Pen(Color.FromArgb(14, 18, 26), 2f)) g.DrawEllipse(pen, thumbRect);
        }
    }

    internal class TlsDialog : Form
    {
        public static DialogResult Show(IWin32Window owner, string title, string message, bool yesNo = false, string yesText = "Да", string noText = "Отмена")
        {
            using (var d = new TlsDialog(title, message, yesNo, yesText, noText))
                return d.ShowDialog(owner);
        }

        private TlsDialog(string title, string message, bool yesNo, string yesText, string noText)
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(440, 210);
            StartPosition = FormStartPosition.CenterParent;
            BackColor = Color.FromArgb(13, 18, 26);
            ForeColor = Color.FromArgb(232, 238, 244);
            Font = new Font("Segoe UI", 9.5f);

            MouseDown += (s, e) => { if (e.Button == MouseButtons.Left) { NativeMethods.ReleaseCapture(); NativeMethods.SendMessage(Handle, 0xA1, 0x2, 0); } };

            var btnClose = new TlsButton { Text = "✕", Location = new Point(398, 10), Size = new Size(30, 26), ButtonStyle = TlsButtonStyle.HeaderClose, CornerRadius = 6 };
            btnClose.Click += (s, e) => { DialogResult = DialogResult.No; Close(); };
            Controls.Add(btnClose);

            Controls.Add(new Label
            {
                Text = title.ToUpperInvariant(),
                Location = new Point(22, 16),
                Size = new Size(368, 24),
                Font = new Font("Segoe UI", 9.5f, FontStyle.Bold),
                ForeColor = Color.FromArgb(236, 176, 104),
                BackColor = Color.Transparent
            });

            Controls.Add(new Label
            {
                Text = message,
                Location = new Point(22, 52),
                Size = new Size(396, 86),
                ForeColor = Color.FromArgb(204, 214, 226),
                Font = new Font("Segoe UI", 9.4f),
                BackColor = Color.Transparent
            });

            if (yesNo)
            {
                var btnYes = new TlsButton { Text = yesText, Location = new Point(22, 152), Size = new Size(192, 38), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 8, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
                btnYes.Click += (s, e) => { DialogResult = DialogResult.Yes; Close(); };
                Controls.Add(btnYes);

                var btnNo = new TlsButton { Text = noText, Location = new Point(226, 152), Size = new Size(192, 38), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 8, Font = new Font("Segoe UI", 9.5f) };
                btnNo.Click += (s, e) => { DialogResult = DialogResult.No; Close(); };
                Controls.Add(btnNo);
            }
            else
            {
                var btnOk = new TlsButton { Text = "Понятно", Location = new Point(22, 152), Size = new Size(396, 38), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 8, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
                btnOk.Click += (s, e) => { DialogResult = DialogResult.OK; Close(); };
                Controls.Add(btnOk);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var pen = new Pen(Color.FromArgb(80, 212, 146, 76), 1f))
                e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        }
    }

    internal class DoubleBufferedPanel : Panel
    {
        public DoubleBufferedPanel()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            UpdateStyles();
        }
    }

    internal partial class MainForm : Form
    {
        private const int TopBarH = 56;
        private const int FormW = 1120;
        private const int FormH = 668;

        private LauncherConfig _cfg;
        private Image _bgImage;
        private Image _logoImage;
        private Image _iconImage;

        private TlsButton[] _navBtns;
        private Panel[] _pages;
        private int _activePage = 0;

        // Sidebar profile & window chrome
        private Label _lblSideUser;
        private Label _lblSideLicense;
        private TlsButton _btnSite;
        private TlsButton _btnTg;
        private TlsButton _btnDc;
        private TlsButton _btnClose;
        private TlsButton _btnMax;
        private TlsButton _btnMin;
        private TlsButton _btnWallpaper;
        private bool _isFullscreen = false;
        private Rectangle _normalBounds;

        // Page 0: Home
        private DoubleBufferedPanel _pageHome;
        private Label _lblHeroBadge;
        private Label _lblChipAcc;
        private Label _lblChipRam;
        private Label _lblChipState;
        private Label _lblStatus;
        private TlsProgressBar _progress;
        private TlsButton _btnMain;
        private TlsButton _btnUpdates;
        private TlsButton _btnOpenDirHome;

        // Page 1: Settings
        private TextBox _txtDir;
        private TlsButton _btnBrowse;
        private TlsRamSlider _trkRam;
        private Label _lblRamVal;
        private TlsButton[] _presetBtns;
        private Label _lblPresetSpec;
        private Label _lblPresetDesc;
        private Label _lblPresetStatus;
        private CheckBox _chkWorld;
        private CheckBox _chkClose;

        // Page 2: Account & Skins
        private Label _lblAccStatus;
        private TlsButton _btnElyLogin;
        private TextBox _txtOfflineNick;
        private Label _lblSkinStatus;
        private TlsButton _btnSkinModel;
        private Skin3DControl _skin3d;
        private CancellationTokenSource _elyAuthCts;

        // Page 3: License
        private Label _lblLicStatus;
        private TextBox _txtLicKey;
        private TlsButton _btnActivateKey;
        private Label _lblLicMsg;

        // Page 4 & 5: Tools & Interactive Terminal (defined in LauncherTerminalAndTools.cs)

        private int _totalRamGb = 16;
        private bool _isBusy = false;
        private bool _isInstalled = false;
        private bool _licenseValid = false;
        private string _licenseMessage = "Проверка ключа...";
        private string _localTag = "";
        private CancellationTokenSource _cts;

        public MainForm()
        {
            _totalRamGb = NativeMethods.GetTotalRamGb();
            _cfg = LauncherConfig.Load();
            _bgImage = UiDraw.LoadEmbeddedImage("TLS.bg.jpg");
            _logoImage = UiDraw.LoadEmbeddedImage("TLS.logo.png");
            _iconImage = UiDraw.LoadEmbeddedImage("TLS.icon.png");
            InitUi();
            RefreshInstallState();
            Shown += async (s, e) =>
            {
                await RefreshSkinPreviewAsync();
                await VerifyLicenseStartupAsync();
            };
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_bgImage != null) _bgImage.Dispose();
                if (_logoImage != null) _logoImage.Dispose();
                if (_iconImage != null) _iconImage.Dispose();
            }
            base.Dispose(disposing);
        }

        private void DragWindow(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (e.Clicks == 2)
                {
                    ToggleFullscreen();
                    return;
                }
                if (_isFullscreen) return;
                NativeMethods.ReleaseCapture();
                NativeMethods.SendMessage(Handle, 0xA1, 0x2, 0);
            }
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            if (keyData == Keys.F11)
            {
                ToggleFullscreen();
                return true;
            }
            if (keyData == Keys.Escape && _isFullscreen)
            {
                ToggleFullscreen();
                return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        private void ToggleFullscreen()
        {
            SuspendLayout();
            if (!_isFullscreen)
            {
                _normalBounds = Bounds;
                _isFullscreen = true;
                var scr = Screen.FromControl(this).Bounds;
                Bounds = scr;
                if (_btnMax != null) _btnMax.Text = "❐";
            }
            else
            {
                _isFullscreen = false;
                if (_normalBounds.Width >= FormW && _normalBounds.Height >= FormH)
                    Bounds = _normalBounds;
                else
                {
                    Size = new Size(FormW, FormH);
                    CenterToScreen();
                }
                if (_btnMax != null) _btnMax.Text = "□";
            }
            UpdateResponsiveLayout();
            ResumeLayout(true);
            Invalidate(true);
        }

        private void UpdateResponsiveLayout()
        {
            int w = ClientSize.Width;
            int h = ClientSize.Height;
            int bodyH = Math.Max(520, h - TopBarH);

            // Top-right window controls & profile pill
            if (_btnClose != null) _btnClose.Location = new Point(w - 42, 14);
            if (_btnMax != null) _btnMax.Location = new Point(w - 78, 14);
            if (_btnMin != null) _btnMin.Location = new Point(w - 114, 14);
            if (_btnWallpaper != null) _btnWallpaper.Location = new Point(w - 186, 14);

            int pillX = w - 318;
            if (_lblSideUser != null) _lblSideUser.Location = new Point(pillX + 10, 11);
            if (_lblSideLicense != null) _lblSideLicense.Location = new Point(pillX + 10, 29);

            // Page 0 (Home): full-bleed animated viewport under top bar
            if (_pageHome != null)
            {
                _pageHome.Location = new Point(0, TopBarH);
                _pageHome.Size = new Size(w, bodyH);

                int deckW = Math.Min(w - 56, 1220);
                int deckX = (w - deckW) / 2;
                int deckH = 138;
                int deckY = bodyH - deckH - 20;
                int innerX = deckX + 18;
                int innerW = deckW - 36;

                int logoH = (_logoImage != null) ? Math.Min(_logoImage.Height, 130) : 110;
                if (_lblHeroBadge != null)
                {
                    _lblHeroBadge.Location = new Point(deckX + 6, 30 + logoH + 10);
                    _lblHeroBadge.Size = new Size(Math.Min(560, deckW - 20), 26);
                }

                // Community links top-right of floating command deck
                if (_btnDc != null) _btnDc.Location = new Point(deckX + deckW - 18 - 64, deckY + 10);
                if (_btnTg != null) _btnTg.Location = new Point(deckX + deckW - 18 - 64 - 6 - 50, deckY + 10);
                if (_btnSite != null) _btnSite.Location = new Point(deckX + deckW - 18 - 64 - 6 - 50 - 6 - 54, deckY + 10);

                if (_lblStatus != null)
                {
                    _lblStatus.Location = new Point(innerX, deckY + 12);
                    _lblStatus.Size = new Size(Math.Max(200, innerW - 196), 20);
                }
                if (_progress != null)
                {
                    _progress.Location = new Point(innerX, deckY + 38);
                    _progress.Size = new Size(innerW, 6);
                }

                // Bottom row inside command deck: 3 telemetry tiles left + Launch cluster right
                int rowY = deckY + 56;
                int rightClusterW = 246 + 10 + 132 + 10 + 78;
                int tileAreaW = Math.Max(360, innerW - rightClusterW - 18);
                int tileW = (tileAreaW - 20) / 3;

                if (_lblChipAcc != null) { _lblChipAcc.Location = new Point(innerX + 12, rowY + 26); _lblChipAcc.Size = new Size(tileW - 20, 22); }
                if (_lblChipRam != null) { _lblChipRam.Location = new Point(innerX + (tileW + 10) + 12, rowY + 26); _lblChipRam.Size = new Size(tileW - 20, 22); }
                if (_lblChipState != null) { _lblChipState.Location = new Point(innerX + 2 * (tileW + 10) + 12, rowY + 26); _lblChipState.Size = new Size(tileW - 20, 22); }

                int launchX = innerX + innerW - rightClusterW;
                if (_btnMain != null) { _btnMain.Location = new Point(launchX, rowY); _btnMain.Size = new Size(246, 62); }
                if (_btnUpdates != null) { _btnUpdates.Location = new Point(launchX + 256, rowY); _btnUpdates.Size = new Size(132, 62); }
                if (_btnOpenDirHome != null) { _btnOpenDirHome.Location = new Point(launchX + 398, rowY); _btnOpenDirHome.Size = new Size(78, 62); }

                _pageHome.Invalidate();
            }

            // Pages 1..5: centered 800x604 content area below top bar
            if (_pages != null)
            {
                int px = Math.Max(0, (w - 800) / 2);
                int py = TopBarH + Math.Max(0, (bodyH - 604) / 2);
                for (int i = 1; i < _pages.Length; i++)
                {
                    if (_pages[i] != null)
                    {
                        _pages[i].Location = new Point(px, py);
                        _pages[i].Size = new Size(800, 604);
                    }
                }
            }

            if (_btnClose != null) _btnClose.BringToFront();
            if (_btnMax != null) _btnMax.BringToFront();
            if (_btnMin != null) _btnMin.BringToFront();
            if (_btnWallpaper != null) _btnWallpaper.BringToFront();
            if (_lblSideUser != null) _lblSideUser.BringToFront();
            if (_lblSideLicense != null) _lblSideLicense.BringToFront();
        }

        private void OpenUrl(string url)
        {
            try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
            catch (Exception ex) { Log("Не удалось открыть ссылку: " + ex.Message); }
        }

        private void InitUi()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
            Text = "The Lost Soul — SoulBlock Studio";
            FormBorderStyle = FormBorderStyle.None;
            Size = new Size(FormW, FormH);
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(10, 12, 15);
            ForeColor = Color.FromArgb(232, 238, 244);
            Font = new Font("Segoe UI", 9.5f);
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            MouseDown += DragWindow;

            // Top horizontal tactical navigation bar
            string[] navLabels = { "ГЛАВНАЯ", "НАСТРОЙКИ", "АККАУНТ", "ЛИЦЕНЗИЯ", "ИНСТРУМЕНТЫ", "ТЕРМИНАЛ" };
            int[] navWidths = { 82, 94, 80, 86, 114, 88 };
            _navBtns = new TlsButton[navLabels.Length];
            int nx = 216;
            for (int i = 0; i < navLabels.Length; i++)
            {
                int idx = i;
                var b = new TlsButton
                {
                    Text = navLabels[i],
                    Location = new Point(nx, 11),
                    Size = new Size(navWidths[i], 34),
                    ButtonStyle = i == 0 ? TlsButtonStyle.NavActive : TlsButtonStyle.NavItem,
                    TextAlign = ContentAlignment.MiddleCenter,
                    CornerRadius = 4,
                    Font = new Font("Segoe UI", 8.2f, FontStyle.Bold)
                };
                b.Click += (s, e) => SwitchPage(idx);
                Controls.Add(b);
                _navBtns[i] = b;
                nx += navWidths[i] + 5;
            }

            // Top-right compact profile pill labels
            _lblSideUser = new Label
            {
                Location = new Point(FormW - 308, 11),
                Size = new Size(108, 18),
                BackColor = Color.FromArgb(18, 21, 26),
                ForeColor = Color.FromArgb(236, 240, 245),
                Font = new Font("Segoe UI", 8.2f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _lblSideUser.Click += (s, e) => SwitchPage(2);
            Controls.Add(_lblSideUser);

            _lblSideLicense = new Label
            {
                Text = "● Проверка...",
                Location = new Point(FormW - 308, 29),
                Size = new Size(108, 15),
                BackColor = Color.FromArgb(18, 21, 26),
                ForeColor = Color.FromArgb(156, 168, 182),
                Font = new Font("Segoe UI", 7.3f),
                Cursor = Cursors.Hand
            };
            _lblSideLicense.Click += (s, e) => SwitchPage(3);
            Controls.Add(_lblSideLicense);

            // Window controls (top right, always on top)
            _btnClose = new TlsButton { Text = "✕", Location = new Point(FormW - 42, 14), Size = new Size(32, 28), ButtonStyle = TlsButtonStyle.HeaderClose, CornerRadius = 4, Font = new Font("Segoe UI", 9.2f) };
            _btnClose.Click += (s, e) => Close();
            Controls.Add(_btnClose);

            _btnMax = new TlsButton { Text = "□", Location = new Point(FormW - 78, 14), Size = new Size(32, 28), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 4, Font = new Font("Segoe UI", 9.2f) };
            _btnMax.Click += (s, e) => ToggleFullscreen();
            Controls.Add(_btnMax);

            _btnMin = new TlsButton { Text = "—", Location = new Point(FormW - 114, 14), Size = new Size(32, 28), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 4, Font = new Font("Segoe UI", 8.8f) };
            _btnMin.Click += (s, e) => WindowState = FormWindowState.Minimized;
            Controls.Add(_btnMin);

            _btnWallpaper = new TlsButton { Text = "Обои", Location = new Point(FormW - 186, 14), Size = new Size(64, 28), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 4, Font = new Font("Segoe UI", 8.2f, FontStyle.Bold) };
            _btnWallpaper.Click += (s, e) => OpenWallpaperDialog();
            Controls.Add(_btnWallpaper);

            // Build 6 pages below top bar
            _pages = new Panel[6];
            _pages[0] = BuildHomePage();
            _pages[1] = BuildSettingsPage();
            _pages[2] = BuildAccountPage();
            _pages[3] = BuildLicensePage();
            _pages[4] = BuildToolsPage();
            _pages[5] = BuildConsolePage();

            foreach (var p in _pages)
            {
                p.Location = new Point(0, TopBarH);
                p.Size = new Size(FormW, FormH - TopBarH);
                p.Visible = false;
                Controls.Add(p);
            }
            _pages[0].Visible = true;
            UpdateResponsiveLayout();

            RefreshAccountLabels();
            Log("The Lost Soul Launcher v4.0 (TLS Command OS) запущен. F11 — полноэкранный режим.");
        }

        private Panel BuildHomePage()
        {
            _pageHome = new DoubleBufferedPanel { BackColor = Color.FromArgb(10, 12, 15) };
            _pageHome.MouseDown += DragWindow;
            InitHomeBgAnimation();
            _pageHome.Paint += (s, e) =>
            {
                var g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;

                int pw = _pageHome.Width;
                int ph = _pageHome.Height;
                PaintAnimatedHomeBackdrop(g, pw, ph);

                // Subtle cinematic framing vignette (preserves campfire & cooling tower clarity)
                using (var grad = new LinearGradientBrush(new Rectangle(0, 0, pw, ph),
                    Color.FromArgb(95, 8, 10, 13), Color.FromArgb(225, 8, 10, 13), LinearGradientMode.Vertical))
                {
                    var blend = new ColorBlend(4)
                    {
                        Colors = new[] { Color.FromArgb(105, 8, 10, 13), Color.FromArgb(12, 8, 10, 13), Color.FromArgb(75, 8, 10, 13), Color.FromArgb(225, 8, 10, 13) },
                        Positions = new[] { 0f, 0.25f, 0.72f, 1f }
                    };
                    grad.InterpolationColors = blend;
                    g.FillRectangle(grad, 0, 0, pw, ph);
                }

                // Subtle HUD corner brackets & sector coordinates
                UiDraw.DrawCornerBrackets(g, new Rectangle(16, 14, pw - 32, ph - 28), 14, Color.FromArgb(65, 236, 160, 66));
                using (var fHud = new Font("Consolas", 7.8f))
                using (var brHud = new SolidBrush(Color.FromArgb(135, 210, 218, 226)))
                    g.DrawString("SECTOR 04 // 51.389° N  30.099° E  //  TLS-OS v4.0", fHud, brHud, pw - 326, 20);

                int deckW = Math.Min(pw - 56, 1220);
                int deckX = (pw - deckW) / 2;
                int deckH = 138;
                int deckY = ph - deckH - 20;
                int innerX = deckX + 18;
                int innerW = deckW - 36;

                // Official logo top-left (leaves valley, cooling tower, and campfire unobstructed)
                if (_logoImage != null)
                {
                    int targetH = Math.Min(_logoImage.Height, 130);
                    int targetW = (int)(_logoImage.Width * (targetH / (float)_logoImage.Height));
                    g.DrawImage(_logoImage, deckX + 4, 28, targetW, targetH);
                }

                // Status badge backing strip under logo
                if (_lblHeroBadge != null)
                {
                    var brRect = new Rectangle(_lblHeroBadge.Left - 8, _lblHeroBadge.Top - 2, Math.Min(420, _lblHeroBadge.Width), _lblHeroBadge.Height + 4);
                    using (var bp = UiDraw.ChamferRect(brRect, 5))
                    {
                        using (var br = new SolidBrush(Color.FromArgb(155, 11, 14, 18))) g.FillPath(br, bp);
                        using (var pen = new Pen(Color.FromArgb(55, 236, 160, 66), 1f)) g.DrawPath(pen, bp);
                    }
                    using (var accent = new SolidBrush(Color.FromArgb(236, 160, 66)))
                        g.FillRectangle(accent, brRect.X, brRect.Y + 4, 3, brRect.Height - 8);
                }

                // Floating Chamfered Command Deck
                var deckRect = new Rectangle(deckX, deckY, deckW, deckH);
                using (var dp = UiDraw.ChamferRect(deckRect, 12))
                {
                    using (var br = new SolidBrush(Color.FromArgb(218, 12, 15, 19))) g.FillPath(br, dp);
                    using (var pen = new Pen(Color.FromArgb(62, 196, 206, 218), 1f)) g.DrawPath(pen, dp);
                }
                // Top amber accent strip on command deck
                using (var penTop = new Pen(Color.FromArgb(185, 236, 160, 66), 2f))
                    g.DrawLine(penTop, deckX + 14, deckY + 1, deckX + 140, deckY + 1);

                // 3 Tactical Telemetry Tiles on left half of Command Deck
                int rowY = deckY + 56;
                int rightClusterW = 246 + 10 + 132 + 10 + 78;
                int tileAreaW = Math.Max(360, innerW - rightClusterW - 18);
                int tileW = (tileAreaW - 20) / 3;
                string[] tileTitles = { "ПРОФИЛЬ", "ПАМЯТЬ / ПРЕСЕТ", "СБОРКА" };
                for (int i = 0; i < 3; i++)
                {
                    var tr = new Rectangle(innerX + i * (tileW + 10), rowY, tileW, 62);
                    using (var tp = UiDraw.ChamferRect(tr, 6))
                    {
                        using (var br = new SolidBrush(Color.FromArgb(205, 18, 22, 28))) g.FillPath(br, tp);
                        using (var pen = new Pen(Color.FromArgb(42, 196, 206, 218), 1f)) g.DrawPath(pen, tp);
                    }
                    using (var bar = new SolidBrush(Color.FromArgb(190, 236, 160, 66)))
                        g.FillRectangle(bar, tr.X, tr.Y + 8, 2, tr.Height - 16);
                    using (var f = new Font("Consolas", 7.3f, FontStyle.Bold))
                    using (var br = new SolidBrush(Color.FromArgb(136, 146, 160)))
                        g.DrawString(tileTitles[i], f, br, tr.X + 11, tr.Y + 9);
                }
            };

            _lblHeroBadge = new Label
            {
                Text = "Проверка ключа и состояния сборки...",
                Location = new Point(36, 166),
                Size = new Size(460, 26),
                TextAlign = ContentAlignment.MiddleLeft,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(216, 224, 234),
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            _lblHeroBadge.MouseDown += DragWindow;
            _pageHome.Controls.Add(_lblHeroBadge);

            // Community quick links inside Command Deck header
            _btnSite = new TlsButton { Text = "Сайт", Location = new Point(880, 466), Size = new Size(54, 22), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 4, Font = new Font("Segoe UI", 7.8f) };
            _btnSite.Click += (s, e) => OpenUrl("https://hash1c.github.io/the-lost-soul-modpack/");
            _pageHome.Controls.Add(_btnSite);

            _btnTg = new TlsButton { Text = "ТГК", Location = new Point(940, 466), Size = new Size(50, 22), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 4, Font = new Font("Segoe UI", 7.8f) };
            _btnTg.Click += (s, e) => OpenUrl("https://t.me/The_Lost_Sou1");
            _pageHome.Controls.Add(_btnTg);

            _btnDc = new TlsButton { Text = "Discord", Location = new Point(996, 466), Size = new Size(64, 22), ButtonStyle = TlsButtonStyle.HeaderGhost, CornerRadius = 4, Font = new Font("Segoe UI", 7.8f) };
            _btnDc.Click += (s, e) => OpenUrl("https://discord.gg/2VVnWUjtnh");
            _pageHome.Controls.Add(_btnDc);

            // Telemetry tile value labels
            _lblChipAcc = MakeChipVal(58, 536, 156);
            _lblChipAcc.Cursor = Cursors.Hand;
            _lblChipAcc.Click += (s, e) => SwitchPage(2);
            _pageHome.Controls.Add(_lblChipAcc);

            _lblChipRam = MakeChipVal(240, 536, 156);
            _lblChipRam.Cursor = Cursors.Hand;
            _lblChipRam.Click += (s, e) => SwitchPage(1);
            _pageHome.Controls.Add(_lblChipRam);

            _lblChipState = MakeChipVal(422, 536, 156);
            _pageHome.Controls.Add(_lblChipState);

            // Command deck controls
            _lblStatus = new Label
            {
                Text = "Готово к запуску",
                Location = new Point(46, 468),
                Size = new Size(760, 20),
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(166, 178, 192),
                Font = new Font("Consolas", 8.5f)
            };
            _pageHome.Controls.Add(_lblStatus);

            _progress = new TlsProgressBar { Location = new Point(46, 494), Size = new Size(1028, 6), Value = 0 };
            _pageHome.Controls.Add(_progress);

            _btnMain = new TlsButton
            {
                Text = "ИГРАТЬ",
                Location = new Point(600, 512),
                Size = new Size(246, 62),
                ButtonStyle = TlsButtonStyle.Amber,
                CornerRadius = 7,
                Font = new Font("Segoe UI", 12.5f, FontStyle.Bold)
            };
            _btnMain.Click += OnMainButtonClick;
            _pageHome.Controls.Add(_btnMain);

            _btnUpdates = new TlsButton
            {
                Text = "Обновления",
                Location = new Point(856, 512),
                Size = new Size(132, 62),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 7,
                Font = new Font("Segoe UI", 9.0f, FontStyle.Bold)
            };
            _btnUpdates.Click += OnCheckUpdatesClick;
            _pageHome.Controls.Add(_btnUpdates);

            _btnOpenDirHome = new TlsButton
            {
                Text = "Папка",
                Location = new Point(998, 512),
                Size = new Size(78, 62),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 7,
                Font = new Font("Segoe UI", 9.0f)
            };
            _btnOpenDirHome.Click += OnOpenDirClick;
            _pageHome.Controls.Add(_btnOpenDirHome);

            return _pageHome;
        }

        private Panel BuildSettingsPage()
        {
            var p = new DoubleBufferedPanel { BackColor = Color.FromArgb(10, 12, 15) };
            p.MouseDown += DragWindow;
            p.Paint += (s, e) =>
            {
                DrawPageHeader(e.Graphics, "НАСТРОЙКИ ЗАПУСКА", "Папка установки, ОЗУ, шаблоны оптимизации под ваше железо и параметры запуска");
                DrawSectionCard(e.Graphics, new Rectangle(36, 88, 728, 84));
                DrawSectionCard(e.Graphics, new Rectangle(36, 182, 728, 96));
                DrawSectionCard(e.Graphics, new Rectangle(36, 288, 728, 198));
                DrawSectionCard(e.Graphics, new Rectangle(36, 496, 728, 92));
                DrawControlFrame(e.Graphics, _txtDir);

                // Subtle inner box for preset description & hardware/FPS specs
                var descBox = new Rectangle(58, 384, 686, 66);
                using (var dp = UiDraw.RoundedRect(descBox, 8))
                {
                    using (var br = new SolidBrush(Color.FromArgb(19, 26, 37))) e.Graphics.FillPath(br, dp);
                    using (var pen = new Pen(Color.FromArgb(44, 212, 146, 76), 1f)) e.Graphics.DrawPath(pen, dp);
                }
            };

            p.Controls.Add(MakeFieldLabel("ПАПКА СБОРКИ (ПОДДЕРЖИВАЕТСЯ ЛЮБОЙ ДИСК И КИРИЛЛИЦА)", 58, 100));
            _txtDir = MakeInput(_cfg.Dir, 58, 130, 502);
            _txtDir.TextChanged += (s, e) => { _cfg.Dir = _txtDir.Text.Trim(); RefreshInstallState(); };
            p.Controls.Add(_txtDir);

            _btnBrowse = new TlsButton { Text = "Обзор...", Location = new Point(572, 124), Size = new Size(88, 32), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 9f) };
            _btnBrowse.Click += OnBrowseClick;
            p.Controls.Add(_btnBrowse);

            var btnOpen = new TlsButton { Text = "Открыть", Location = new Point(668, 124), Size = new Size(76, 32), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 9f) };
            btnOpen.Click += OnOpenDirClick;
            p.Controls.Add(btnOpen);

            p.Controls.Add(MakeFieldLabel("ОПЕРАТИВНАЯ ПАМЯТЬ (НА ПК ОБНАРУЖЕНО " + _totalRamGb + " ГБ)", 58, 194));
            int minRam = _totalRamGb <= 4 ? 2 : 4;
            int maxRam = Math.Max(minRam, _totalRamGb - 2);
            int curRam = Math.Max(minRam, Math.Min(maxRam, _cfg.RamGb));
            _cfg.RamGb = curRam;

            _lblRamVal = new Label
            {
                Text = curRam + " ГБ / " + _totalRamGb + " ГБ",
                Location = new Point(584, 191),
                Size = new Size(160, 22),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(238, 178, 104),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            p.Controls.Add(_lblRamVal);

            _trkRam = new TlsRamSlider { Location = new Point(58, 220), Size = new Size(686, 26), Minimum = minRam, Maximum = maxRam, Value = curRam };
            _trkRam.ValueChanged += (s, e) =>
            {
                _lblRamVal.Text = _trkRam.Value + " ГБ / " + _totalRamGb + " ГБ";
                _cfg.RamGb = _trkRam.Value;
                _cfg.Save();
                RefreshAccountLabels();
            };
            p.Controls.Add(_trkRam);

            p.Controls.Add(new Label
            {
                Text = "Рекомендуется выделять 4–6 ГБ для слабых ПК и 6–10 ГБ для средних/мощных, оставляя минимум 2 ГБ системе.",
                Location = new Point(58, 250),
                Size = new Size(686, 18),
                ForeColor = Color.FromArgb(134, 148, 166),
                Font = new Font("Segoe UI", 8.3f),
                BackColor = Color.Transparent
            });

            // Card 3: Performance Presets with hardware/FPS & hover descriptions
            p.Controls.Add(MakeFieldLabel("ШАБЛОН ГРАФИКИ И ОПТИМИЗАЦИИ (НАВЕДИТЕ ДЛЯ ОПИСАНИЯ, НАЖМИТЕ ДЛЯ ПРИМЕНЕНИЯ)", 58, 300));
            _lblPresetStatus = new Label
            {
                Text = "Текущий: " + PerformancePresets.GetShortLabel(_cfg.PerfPreset),
                Location = new Point(540, 298),
                Size = new Size(204, 18),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(132, 224, 162),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold)
            };
            p.Controls.Add(_lblPresetStatus);

            var presets = PerformancePresets.All;
            _presetBtns = new TlsButton[presets.Length];
            int btnW = 164, btnGap = 10;
            for (int i = 0; i < presets.Length; i++)
            {
                var info = presets[i];
                bool isSel = string.Equals(_cfg.PerfPreset, info.Id, StringComparison.OrdinalIgnoreCase);
                var btn = new TlsButton
                {
                    Text = info.Title,
                    SubText = info.Subtitle,
                    Location = new Point(58 + i * (btnW + btnGap), 324),
                    Size = new Size(btnW, 50),
                    ButtonStyle = isSel ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost,
                    CornerRadius = 8,
                    Font = new Font("Segoe UI", 9.2f, FontStyle.Bold),
                    Tag = info.Id
                };
                string capturedId = info.Id;
                btn.Click += (s, e) => OnSelectPresetClick(capturedId);
                btn.MouseEnter += (s, e) => ShowPresetPreview(capturedId);
                btn.MouseLeave += (s, e) => ShowPresetPreview(_cfg.PerfPreset);
                _presetBtns[i] = btn;
                p.Controls.Add(btn);
            }

            _lblPresetSpec = new Label
            {
                Location = new Point(70, 390),
                Size = new Size(662, 18),
                ForeColor = Color.FromArgb(240, 184, 112),
                Font = new Font("Segoe UI", 8.5f, FontStyle.Bold),
                BackColor = Color.FromArgb(19, 26, 37)
            };
            p.Controls.Add(_lblPresetSpec);

            _lblPresetDesc = new Label
            {
                Location = new Point(70, 410),
                Size = new Size(662, 36),
                ForeColor = Color.FromArgb(196, 208, 224),
                Font = new Font("Segoe UI", 8.4f),
                BackColor = Color.FromArgb(19, 26, 37)
            };
            p.Controls.Add(_lblPresetDesc);
            ShowPresetPreview(_cfg.PerfPreset);

            p.Controls.Add(new Label
            {
                Text = "Управление, громкость, язык, сервер и скин не сбрасываются. Полноэкранный режим лаунчера: кнопка □ или F11.",
                Location = new Point(58, 458),
                Size = new Size(686, 18),
                ForeColor = Color.FromArgb(134, 148, 166),
                Font = new Font("Segoe UI", 8.1f),
                BackColor = Color.Transparent
            });

            // Card 4: Extra options
            p.Controls.Add(MakeFieldLabel("ДОПОЛНИТЕЛЬНЫЕ ПАРАМЕТРЫ", 58, 506));
            _chkWorld = new CheckBox
            {
                Text = "Скачивать авторскую карту мира (World part 1–3, ~4 ГБ) при установке и обновлении",
                Checked = _cfg.DownloadWorld,
                Location = new Point(58, 530),
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(204, 214, 226),
                Font = new Font("Segoe UI", 9.1f)
            };
            _chkWorld.CheckedChanged += (s, e) => { _cfg.DownloadWorld = _chkWorld.Checked; _cfg.Save(); };
            p.Controls.Add(_chkWorld);

            _chkClose = new CheckBox
            {
                Text = "Автоматически закрывать лаунчер после запуска Minecraft",
                Checked = _cfg.CloseOnLaunch,
                Location = new Point(58, 556),
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(204, 214, 226),
                Font = new Font("Segoe UI", 9.1f)
            };
            _chkClose.CheckedChanged += (s, e) => { _cfg.CloseOnLaunch = _chkClose.Checked; _cfg.Save(); };
            p.Controls.Add(_chkClose);

            return p;
        }

        private void ShowPresetPreview(string presetId)
        {
            if (_lblPresetSpec == null || _lblPresetDesc == null) return;
            if (string.IsNullOrEmpty(presetId) || string.Equals(presetId, "custom", StringComparison.OrdinalIgnoreCase))
            {
                _lblPresetSpec.Text = "Режим «Свой» — используются ваши текущие настройки игры";
                _lblPresetDesc.Text = "Наведите на любой шаблон выше, чтобы увидеть рекомендуемое железо, ожидаемый FPS и список изменений. Нажмите, чтобы применить.";
                return;
            }
            var info = PerformancePresets.GetById(presetId);
            _lblPresetSpec.Text = info.Title + "  •  " + info.ExpectedFps + "  •  Железо: " + info.Hardware;
            _lblPresetDesc.Text = info.Description;
        }

        private void OnSelectPresetClick(string presetId)
        {
            var info = PerformancePresets.GetById(presetId);
            _cfg.PerfPreset = info.Id;

            int minRam = _trkRam.Minimum;
            int maxRam = _trkRam.Maximum;
            int recRam = Math.Max(minRam, Math.Min(maxRam, info.RecommendedRamGb));
            if (info.Id == "potato" && _cfg.RamGb > 6)
                _trkRam.Value = recRam;
            else if (_cfg.RamGb < recRam)
                _trkRam.Value = recRam;

            _cfg.Save();

            if (_presetBtns != null)
            {
                foreach (var b in _presetBtns)
                {
                    bool active = string.Equals(Convert.ToString(b.Tag), info.Id, StringComparison.OrdinalIgnoreCase);
                    b.ButtonStyle = active ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost;
                    b.Invalidate();
                }
            }
            ShowPresetPreview(info.Id);

            try
            {
                string msg = PerformancePresets.ApplyPreset(_cfg.Dir, info.Id, Log);
                if (_lblPresetStatus != null)
                {
                    _lblPresetStatus.Text = "✓ " + info.Title + " применён";
                    _lblPresetStatus.ForeColor = Color.FromArgb(132, 224, 162);
                }
                _lblStatus.Text = msg;
            }
            catch (Exception ex)
            {
                Log("Ошибка применения шаблона: " + ex.Message);
                if (_lblPresetStatus != null)
                {
                    _lblPresetStatus.Text = "Ошибка применения";
                    _lblPresetStatus.ForeColor = Color.FromArgb(242, 134, 126);
                }
            }
            RefreshAccountLabels();
        }

        private Panel BuildAccountPage()
        {
            var p = new DoubleBufferedPanel { BackColor = Color.FromArgb(10, 12, 15) };
            p.MouseDown += DragWindow;
            p.Paint += (s, e) =>
            {
                DrawPageHeader(e.Graphics, "АККАУНТ И СКИН", "Вход через Ely.by, оффлайн-профиль и 3D-просмотр любого скина");
                DrawSectionCard(e.Graphics, new Rectangle(36, 108, 442, 182));
                DrawSectionCard(e.Graphics, new Rectangle(36, 304, 442, 102));
                DrawSectionCard(e.Graphics, new Rectangle(36, 420, 442, 162));
                DrawSectionCard(e.Graphics, new Rectangle(492, 108, 272, 474));
                DrawControlFrame(e.Graphics, _txtOfflineNick);
            };

            // Card 1: Ely.by Browser Auth
            _lblAccStatus = new Label
            {
                Location = new Point(56, 124),
                Size = new Size(402, 22),
                ForeColor = Color.FromArgb(132, 224, 162),
                Font = new Font("Segoe UI", 9.6f, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            p.Controls.Add(_lblAccStatus);

            p.Controls.Add(new Label
            {
                Text = "Откроется страница входа / регистрации Ely.by в браузере.\nПосле входа лаунчер автоматически подхватит ваш профиль.",
                Location = new Point(56, 150),
                Size = new Size(402, 34),
                ForeColor = Color.FromArgb(148, 164, 182),
                Font = new Font("Segoe UI", 8.5f),
                BackColor = Color.Transparent
            });

            _btnElyLogin = new TlsButton
            {
                Text = "Войти / Регистрация через Ely.by",
                Location = new Point(56, 192),
                Size = new Size(402, 42),
                ButtonStyle = TlsButtonStyle.Amber,
                CornerRadius = 9,
                Font = new Font("Segoe UI", 9.6f, FontStyle.Bold)
            };
            _btnElyLogin.Click += OnElyLoginClick;
            p.Controls.Add(_btnElyLogin);

            var btnRegEly = new TlsButton
            {
                Text = "Регистрация на Ely.by",
                Location = new Point(56, 244),
                Size = new Size(216, 32),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 8,
                Font = new Font("Segoe UI", 8.6f)
            };
            btnRegEly.Click += (s, e) => OpenUrl("https://account.ely.by/register");
            p.Controls.Add(btnRegEly);

            var btnLogout = new TlsButton
            {
                Text = "Выйти из Ely.by",
                Location = new Point(284, 244),
                Size = new Size(174, 32),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 8,
                Font = new Font("Segoe UI", 8.6f)
            };
            btnLogout.Click += async (s, e) =>
            {
                if (_elyAuthCts != null) { try { _elyAuthCts.Cancel(); } catch { } }
                _cfg.AuthType = "offline";
                _cfg.AuthToken = "";
                _cfg.AuthUuid = "";
                _cfg.Save();
                RefreshAccountLabels();
                Log("Выполнен выход из Ely.by, активен оффлайн-режим.");
                await RefreshSkinPreviewAsync();
            };
            p.Controls.Add(btnLogout);

            // Card 2: Offline Nick
            p.Controls.Add(MakeFieldLabel("ОФФЛАЙН-АККАУНТ (БЕЗ ПАРОЛЯ)", 56, 320));
            _txtOfflineNick = MakeInput(_cfg.Nick, 56, 354, 260);
            p.Controls.Add(_txtOfflineNick);

            var btnSaveNick = new TlsButton
            {
                Text = "Сохранить ник",
                Location = new Point(328, 348),
                Size = new Size(130, 36),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 8,
                Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
            };
            btnSaveNick.Click += async (s, e) =>
            {
                string nick = _txtOfflineNick.Text.Trim();
                if (string.IsNullOrEmpty(nick)) nick = "Stalker";
                _cfg.Nick = nick;
                _cfg.AuthType = "offline";
                _cfg.AuthToken = "";
                _cfg.AuthUuid = "";
                _cfg.Save();
                RefreshAccountLabels();
                Log("Сохранён оффлайн-ник: " + nick);
                if (_licenseValid && !string.IsNullOrWhiteSpace(_cfg.LicenseKey))
                    await Task.Run(() => AuthService.ActivateLicense(_cfg.LicenseKey, _cfg.Nick));
                await RefreshSkinPreviewAsync();
            };
            p.Controls.Add(btnSaveNick);

            // Card 3: Custom Skins (any PNG + Classic/Slim + Ely.by)
            p.Controls.Add(MakeFieldLabel("СКИН ПЕРСОНАЖА (ЛЮБОЙ .PNG — 64×64, 64×32, HD)", 56, 436));
            _lblSkinStatus = new Label
            {
                Text = "Загрузка скина...",
                Location = new Point(56, 458),
                Size = new Size(402, 20),
                ForeColor = Color.FromArgb(164, 182, 202),
                Font = new Font("Segoe UI", 8.6f),
                BackColor = Color.Transparent
            };
            p.Controls.Add(_lblSkinStatus);

            var btnPickSkin = new TlsButton
            {
                Text = "Выбрать любой скин (.png)",
                Location = new Point(56, 486),
                Size = new Size(402, 40),
                ButtonStyle = TlsButtonStyle.Amber,
                CornerRadius = 9,
                Font = new Font("Segoe UI", 9.4f, FontStyle.Bold)
            };
            btnPickSkin.Click += OnPickCustomSkinClick;
            p.Controls.Add(btnPickSkin);

            _btnSkinModel = new TlsButton
            {
                Text = _cfg.SkinSlim ? "Руки: Slim (Alex)" : "Руки: Classic (Steve)",
                Location = new Point(56, 534),
                Size = new Size(158, 34),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 8,
                Font = new Font("Segoe UI", 8.4f)
            };
            _btnSkinModel.Click += (s, e) =>
            {
                _cfg.SkinSlim = !_cfg.SkinSlim;
                _cfg.Save();
                _btnSkinModel.Text = _cfg.SkinSlim ? "Руки: Slim (Alex)" : "Руки: Classic (Steve)";
                if (_skin3d != null) _skin3d.SlimModel = _cfg.SkinSlim;
            };
            p.Controls.Add(_btnSkinModel);

            var btnUseElySkin = new TlsButton
            {
                Text = "Скин с Ely.by",
                Location = new Point(222, 534),
                Size = new Size(116, 34),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 8,
                Font = new Font("Segoe UI", 8.4f)
            };
            btnUseElySkin.Click += async (s, e) =>
            {
                _cfg.UseCustomSkin = false;
                _cfg.Save();
                Log("Включён скин с Ely.by.");
                await RefreshSkinPreviewAsync();
            };
            p.Controls.Add(btnUseElySkin);

            var btnElySkinsSite = new TlsButton
            {
                Text = "Скины Ely.by",
                Location = new Point(346, 534),
                Size = new Size(112, 34),
                ButtonStyle = TlsButtonStyle.Ghost,
                CornerRadius = 8,
                Font = new Font("Segoe UI", 8.4f)
            };
            btnElySkinsSite.Click += (s, e) => OpenUrl("https://ely.by/skins");
            p.Controls.Add(btnElySkinsSite);

            // Right Card: Interactive 3D Skin Viewer
            _skin3d = new Skin3DControl
            {
                Location = new Point(500, 116),
                Size = new Size(256, 458),
                SlimModel = _cfg.SkinSlim
            };
            p.Controls.Add(_skin3d);

            return p;
        }

        private Panel BuildLicensePage()
        {
            var p = new DoubleBufferedPanel { BackColor = Color.FromArgb(10, 12, 15) };
            p.MouseDown += DragWindow;
            p.Paint += (s, e) =>
            {
                DrawPageHeader(e.Graphics, "ЛИЦЕНЗИОННЫЙ КЛЮЧ", "Активация доступа к сборке The Lost Soul и привязка к устройству");
                DrawSectionCard(e.Graphics, new Rectangle(36, 108, 728, 250));
                DrawSectionCard(e.Graphics, new Rectangle(36, 376, 728, 118));
                DrawControlFrame(e.Graphics, _txtLicKey);
            };

            _lblLicStatus = new Label
            {
                Text = "● Проверка ключа...",
                Location = new Point(58, 128),
                Size = new Size(684, 24),
                ForeColor = Color.FromArgb(236, 176, 104),
                Font = new Font("Segoe UI", 10f, FontStyle.Bold),
                BackColor = Color.Transparent
            };
            p.Controls.Add(_lblLicStatus);

            p.Controls.Add(MakeFieldLabel("КЛЮЧ ДОСТУПА (TLS-XXXX-XXXX-XXXX)", 58, 166));
            _txtLicKey = MakeInput(_cfg.LicenseKey, 58, 194, 684);
            _txtLicKey.Font = new Font("Consolas", 11f);
            p.Controls.Add(_txtLicKey);

            _lblLicMsg = new Label
            {
                Text = "Введите ключ и нажмите «Активировать ключ».",
                Location = new Point(58, 234),
                Size = new Size(684, 34),
                ForeColor = Color.FromArgb(158, 174, 192),
                Font = new Font("Segoe UI", 9f),
                BackColor = Color.Transparent
            };
            p.Controls.Add(_lblLicMsg);

            _btnActivateKey = new TlsButton { Text = "Активировать ключ", Location = new Point(58, 286), Size = new Size(240, 44), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 9, Font = new Font("Segoe UI", 10f, FontStyle.Bold) };
            _btnActivateKey.Click += OnActivateKeyClick;
            p.Controls.Add(_btnActivateKey);

            var btnGetKey = new TlsButton { Text = "Получить ключ", Location = new Point(312, 286), Size = new Size(180, 44), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 9, Font = new Font("Segoe UI", 9.5f, FontStyle.Bold) };
            btnGetKey.Click += (s, e) => OpenUrl("https://t.me/HAsh1c");
            p.Controls.Add(btnGetKey);

            string hwid = AuthService.GetHwid();
            p.Controls.Add(MakeFieldLabel("ИДЕНТИФИКАТОР УСТРОЙСТВА (HWID)", 58, 396));
            p.Controls.Add(new Label
            {
                Text = hwid,
                Location = new Point(58, 428),
                Size = new Size(510, 26),
                ForeColor = Color.FromArgb(204, 214, 226),
                Font = new Font("Consolas", 11f),
                BackColor = Color.Transparent
            });

            var btnCopyHwid = new TlsButton { Text = "Копировать HWID", Location = new Point(582, 422), Size = new Size(160, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 8, Font = new Font("Segoe UI", 8.8f) };
            btnCopyHwid.Click += (s, e) =>
            {
                try { Clipboard.SetText(hwid); _lblLicMsg.Text = "HWID скопирован в буфер обмена."; _lblLicMsg.ForeColor = Color.FromArgb(132, 224, 162); } catch { }
            };
            p.Controls.Add(btnCopyHwid);

            return p;
        }

        private void SwitchPage(int idx)
        {
            _activePage = idx;
            for (int i = 0; i < _pages.Length; i++)
            {
                _pages[i].Visible = (i == idx);
                _navBtns[i].ButtonStyle = (i == idx) ? TlsButtonStyle.NavActive : TlsButtonStyle.NavItem;
                _navBtns[i].Invalidate();
            }
            if (idx == 4) RefreshToolsData();
            if (idx == 5) OnTerminalTimerTick();
            Invalidate();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // Main obsidian canvas with subtle tactical grid dots for subpages
            using (var bg = new SolidBrush(Color.FromArgb(10, 12, 15)))
                g.FillRectangle(bg, 0, 0, Width, Height);

            if (_activePage != 0)
            {
                using (var dotBr = new SolidBrush(Color.FromArgb(20, 196, 206, 218)))
                {
                    for (int gx = 24; gx < Width; gx += 32)
                        for (int gy = TopBarH + 20; gy < Height; gy += 32)
                            g.FillRectangle(dotBr, gx, gy, 1, 1);
                }
            }

            // Top Tactical Command Bar (y = 0..TopBarH)
            using (var topGrad = new LinearGradientBrush(new Rectangle(0, 0, Width, TopBarH),
                Color.FromArgb(17, 20, 25), Color.FromArgb(11, 13, 17), LinearGradientMode.Vertical))
                g.FillRectangle(topGrad, 0, 0, Width, TopBarH);

            // Top bar bottom hairline + glowing amber accent under brand
            using (var penLine = new Pen(Color.FromArgb(38, 196, 206, 218), 1f))
                g.DrawLine(penLine, 0, TopBarH - 1, Width, TopBarH - 1);
            using (var penBrand = new Pen(Color.FromArgb(220, 236, 160, 66), 2f))
                g.DrawLine(penBrand, 0, TopBarH - 2, 204, TopBarH - 2);

            // Top-left brand emblem
            if (_iconImage != null)
                g.DrawImage(_iconImage, new Rectangle(16, 14, 28, 28));
            using (var fBrand = new Font("Segoe UI", 9.8f, FontStyle.Bold))
            using (var fSub = new Font("Consolas", 7.2f, FontStyle.Bold))
            {
                g.DrawString("THE LOST SOUL", fBrand, Brushes.WhiteSmoke, 50, 11);
                using (var br = new SolidBrush(Color.FromArgb(228, 164, 78)))
                    g.DrawString("SOULBLOCK STUDIO • v4.0", fSub, br, 51, 31);
            }

            // Vertical divider between brand and nav tabs
            using (var divPen = new Pen(Color.FromArgb(36, 196, 206, 218), 1f))
                g.DrawLine(divPen, 204, 12, 204, TopBarH - 12);

            // Top-right compact profile pill
            var profRect = new Rectangle(Width - 318, 9, 124, 38);
            using (var p = UiDraw.ChamferRect(profRect, 5))
            {
                using (var br = new SolidBrush(Color.FromArgb(18, 21, 26))) g.FillPath(br, p);
                using (var pen = new Pen(Color.FromArgb(46, 196, 206, 218), 1f)) g.DrawPath(pen, p);
            }
            using (var acc = new SolidBrush(Color.FromArgb(236, 160, 66)))
                g.FillRectangle(acc, profRect.X, profRect.Y + 7, 2, profRect.Height - 14);

            // Outer 1px tactical frame
            using (var border = new Pen(Color.FromArgb(52, 196, 206, 218), 1f))
                g.DrawRectangle(border, 0, 0, Width - 1, Height - 1);
        }

        private void DrawPageHeader(Graphics g, string title, string subtitle)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            using (var accent = new SolidBrush(Color.FromArgb(236, 160, 66)))
                g.FillRectangle(accent, 36, 26, 4, 46);
            using (var f1 = new Font("Segoe UI", 14.5f, FontStyle.Bold))
            using (var f2 = new Font("Segoe UI", 8.8f))
            {
                g.DrawString(title, f1, Brushes.WhiteSmoke, 48, 22);
                using (var br = new SolidBrush(Color.FromArgb(142, 154, 168)))
                    g.DrawString(subtitle, f2, br, 49, 52);
            }
            using (var line = new Pen(Color.FromArgb(34, 196, 206, 218), 1f))
                g.DrawLine(line, 36, 78, 764, 78);
        }

        private void DrawSectionCard(Graphics g, Rectangle r)
        {
            using (var p = UiDraw.ChamferRect(r, 9))
            {
                using (var br = new SolidBrush(Color.FromArgb(16, 19, 24))) g.FillPath(br, p);
                using (var pen = new Pen(Color.FromArgb(40, 196, 206, 218), 1f)) g.DrawPath(pen, p);
            }
            using (var tick = new Pen(Color.FromArgb(150, 236, 160, 66), 1.5f))
            {
                g.DrawLine(tick, r.X + 10, r.Y, r.X + 34, r.Y);
            }
        }

        private void DrawControlFrame(Graphics g, Control ctrl)
        {
            if (ctrl == null) return;
            var r = new Rectangle(ctrl.Left - 8, ctrl.Top - 6, ctrl.Width + 16, ctrl.Height + 12);
            using (var p = UiDraw.ChamferRect(r, 5))
            {
                using (var br = new SolidBrush(Color.FromArgb(22, 26, 32))) g.FillPath(br, p);
                using (var pen = new Pen(Color.FromArgb(56, 196, 206, 218), 1f)) g.DrawPath(pen, p);
            }
        }

        private Label MakeChipVal(int x, int y, int w)
        {
            return new Label
            {
                Location = new Point(x, y),
                Size = new Size(w, 22),
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(234, 240, 246),
                Font = new Font("Segoe UI", 9.6f, FontStyle.Bold)
            };
        }

        private Label MakeFieldLabel(string text, int x, int y)
        {
            return new Label
            {
                Text = text,
                Location = new Point(x, y),
                AutoSize = true,
                BackColor = Color.Transparent,
                ForeColor = Color.FromArgb(132, 148, 166),
                Font = new Font("Segoe UI", 7.8f, FontStyle.Bold)
            };
        }

        private TextBox MakeInput(string text, int x, int y, int width)
        {
            return new TextBox
            {
                Text = text,
                Location = new Point(x + 8, y),
                Width = width - 16,
                BackColor = Color.FromArgb(22, 26, 32),
                ForeColor = Color.FromArgb(238, 242, 248),
                BorderStyle = BorderStyle.None,
                Font = new Font("Segoe UI", 9.8f)
            };
        }

        private void Log(string msg)
        {
            AppendTerminalLine("[" + DateTime.Now.ToString("HH:mm:ss") + "] " + msg, false);
        }

        private void SetStatus(string text, int pct)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string, int>(SetStatus), text, pct); return; }
            _lblStatus.Text = text;
            if (pct >= 0 && pct <= 100) _progress.Value = pct;
        }

        private void RefreshAccountLabels()
        {
            bool isEly = _cfg.AuthType == "ely" && !string.IsNullOrWhiteSpace(_cfg.AuthToken);
            string tag = (isEly ? "Ely.by • " : "Оффлайн • ") + _cfg.Nick;
            _lblSideUser.Text = _cfg.Nick + (isEly ? " (Ely.by)" : "");
            _lblChipAcc.Text = tag;
            _lblChipAcc.ForeColor = isEly ? Color.FromArgb(132, 224, 162) : Color.FromArgb(232, 238, 244);
            string presetTag = PerformancePresets.GetShortLabel(_cfg.PerfPreset);
            _lblChipRam.Text = _cfg.RamGb + " ГБ • " + presetTag;
            if (_lblAccStatus != null)
            {
                _lblAccStatus.Text = "Активный профиль: " + tag;
                _lblAccStatus.ForeColor = isEly ? Color.FromArgb(132, 224, 162) : Color.FromArgb(236, 176, 104);
            }
        }

        private void SyncConfigFromUi()
        {
            _cfg.Dir = _txtDir.Text.Trim();
            _cfg.RamGb = _trkRam.Value;
            _cfg.DownloadWorld = _chkWorld.Checked;
            _cfg.CloseOnLaunch = _chkClose.Checked;
            _cfg.Save();
            RefreshAccountLabels();
        }

        private void RefreshInstallState()
        {
            if (InvokeRequired) { BeginInvoke(new Action(RefreshInstallState)); return; }
            if (_isBusy) return;

            var local = ReadLocalVersionFile(_cfg.Dir);
            _localTag = local.ContainsKey("release_tag") ? local["release_tag"] : "";

            string reason;
            _isInstalled = ModpackEngine.IsModpackInstalled(_cfg.Dir, out reason);

            _lblSideLicense.Text = _licenseValid ? "● Ключ активен" : "● Нет ключа";
            _lblSideLicense.ForeColor = _licenseValid ? Color.FromArgb(132, 224, 162) : Color.FromArgb(242, 134, 126);

            if (_lblLicStatus != null)
            {
                _lblLicStatus.Text = _licenseValid ? "● Ключ активен" : ("● " + _licenseMessage);
                _lblLicStatus.ForeColor = _licenseValid ? Color.FromArgb(132, 224, 162) : Color.FromArgb(242, 134, 126);
            }

            if (!_licenseValid)
            {
                _btnMain.Text = "АКТИВИРОВАТЬ КЛЮЧ";
                _btnMain.ButtonStyle = TlsButtonStyle.Amber;
                _lblHeroBadge.Text = "●  Требуется ключ доступа (" + _licenseMessage + ")";
                _lblHeroBadge.ForeColor = Color.FromArgb(242, 134, 126);
                _lblChipState.Text = "Требуется ключ";
                _lblChipState.ForeColor = Color.FromArgb(242, 134, 126);
                _lblStatus.Text = "Перейдите во вкладку «Лицензия» и активируйте ключ";
            }
            else if (_isInstalled)
            {
                _btnMain.Text = "ИГРАТЬ";
                _btnMain.ButtonStyle = TlsButtonStyle.Amber;
                string ver = string.IsNullOrEmpty(_localTag) ? "1.21.1 NeoForge" : (_localTag + " • 1.21.1 NeoForge");
                _lblHeroBadge.Text = "●  Ключ активен  •  " + ver;
                _lblHeroBadge.ForeColor = Color.FromArgb(132, 224, 162);
                _lblChipState.Text = string.IsNullOrEmpty(_localTag) ? "Установлена" : ("Установлена (" + _localTag + ")");
                _lblChipState.ForeColor = Color.FromArgb(132, 224, 162);
                _lblStatus.Text = "Готово к запуску • " + _cfg.Dir;
            }
            else
            {
                _btnMain.Text = "УСТАНОВИТЬ СБОРКУ";
                _btnMain.ButtonStyle = TlsButtonStyle.Amber;
                _lblHeroBadge.Text = "●  Ключ активен  •  Сборка не установлена";
                _lblHeroBadge.ForeColor = Color.FromArgb(238, 178, 102);
                _lblChipState.Text = "Не установлена";
                _lblChipState.ForeColor = Color.FromArgb(238, 178, 102);
                _lblStatus.Text = "Нажмите «УСТАНОВИТЬ СБОРКУ» (" + reason + ")";
            }

            _btnMain.Enabled = true;
            _btnUpdates.Enabled = true;
            _btnBrowse.Enabled = true;
            _txtDir.Enabled = true;
            _btnMain.Invalidate();
            RefreshAccountLabels();
        }

        private async Task VerifyLicenseStartupAsync()
        {
            Log("ОЗУ ПК: " + _totalRamGb + " ГБ (выделено: " + _cfg.RamGb + " ГБ) | HWID: " + AuthService.GetHwid());
            if (string.IsNullOrWhiteSpace(_cfg.LicenseKey))
            {
                _licenseValid = false;
                _licenseMessage = "Ключ не введён";
                RefreshInstallState();
                return;
            }
            Log("Проверка ключа на сервере...");
            var res = await Task.Run(() => AuthService.CheckLicense(_cfg.LicenseKey, _cfg.Nick));
            _licenseValid = res.Valid;
            _licenseMessage = res.Valid ? "Ключ активен" : (string.IsNullOrEmpty(res.Error) ? "Ключ недействителен" : res.Error);
            Log("Статус ключа: " + _licenseMessage);
            RefreshInstallState();
        }

        private async Task<bool> EnsureLicenseValidAsync()
        {
            if (_licenseValid && !string.IsNullOrWhiteSpace(_cfg.LicenseKey))
            {
                SetStatus("Проверка лицензионного ключа...", 5);
                var res = await Task.Run(() => AuthService.CheckLicense(_cfg.LicenseKey, _cfg.Nick));
                if (res.Valid) return true;
                _licenseValid = false;
                _licenseMessage = string.IsNullOrEmpty(res.Error) ? "Ключ недействителен" : res.Error;
                RefreshInstallState();
            }
            SwitchPage(3);
            _lblLicMsg.Text = "Для запуска или установки активируйте ключ доступа.";
            _lblLicMsg.ForeColor = Color.FromArgb(242, 134, 126);
            return false;
        }

        private async void OnActivateKeyClick(object sender, EventArgs e)
        {
            string key = _txtLicKey.Text.Trim();
            if (string.IsNullOrEmpty(key))
            {
                _lblLicMsg.Text = "Введите лицензионный ключ.";
                _lblLicMsg.ForeColor = Color.FromArgb(242, 134, 126);
                return;
            }
            _btnActivateKey.Enabled = false;
            _lblLicMsg.Text = "Проверка и активация ключа на сервере...";
            _lblLicMsg.ForeColor = Color.FromArgb(236, 176, 104);

            var res = await Task.Run(() => AuthService.ActivateLicense(key, _cfg.Nick));
            _btnActivateKey.Enabled = true;

            if (res.Valid)
            {
                _cfg.LicenseKey = key;
                _cfg.Save();
                _licenseValid = true;
                _licenseMessage = "Ключ активен";
                _lblLicMsg.Text = "Ключ успешно активирован! Можно возвращаться на «Главную» и играть.";
                _lblLicMsg.ForeColor = Color.FromArgb(132, 224, 162);
                Log("Ключ успешно активирован.");
                RefreshInstallState();
            }
            else
            {
                _licenseValid = false;
                _licenseMessage = string.IsNullOrEmpty(res.Error) ? "Ключ недействителен" : res.Error;
                _lblLicMsg.Text = _licenseMessage;
                _lblLicMsg.ForeColor = Color.FromArgb(242, 134, 126);
                RefreshInstallState();
            }
        }

        private async void OnElyLoginClick(object sender, EventArgs e)
        {
            if (_elyAuthCts != null)
            {
                try { _elyAuthCts.Cancel(); } catch { }
                _elyAuthCts = null;
                _btnElyLogin.Text = "Войти / Регистрация через Ely.by";
                RefreshAccountLabels();
                return;
            }

            _elyAuthCts = new CancellationTokenSource();
            _btnElyLogin.Text = "Ожидание входа в браузере... (Отмена)";
            _lblAccStatus.Text = "Откройте браузер и войдите в аккаунт Ely.by...";
            _lblAccStatus.ForeColor = Color.FromArgb(236, 176, 104);

            var res = await AuthService.LoginElyViaBrowserAsync(_elyAuthCts.Token);
            _elyAuthCts = null;
            _btnElyLogin.Text = "Войти / Регистрация через Ely.by";

            if (res.Ok)
            {
                _cfg.Nick = res.Username;
                _cfg.AuthType = "ely";
                _cfg.AuthToken = res.AccessToken;
                _cfg.AuthUuid = res.Uuid;
                _cfg.Save();
                _txtOfflineNick.Text = res.Username;
                RefreshAccountLabels();
                Log("Успешный вход через Ely.by: " + res.Username);
                if (_licenseValid && !string.IsNullOrWhiteSpace(_cfg.LicenseKey))
                    await Task.Run(() => AuthService.ActivateLicense(_cfg.LicenseKey, _cfg.Nick));
                await RefreshSkinPreviewAsync();
            }
            else
            {
                _lblAccStatus.Text = res.Error;
                _lblAccStatus.ForeColor = Color.FromArgb(242, 134, 126);
            }
        }

        private async void OnPickCustomSkinClick(object sender, EventArgs e)
        {
            using (var dlg = new OpenFileDialog())
            {
                dlg.Title = "Выберите файл скина Minecraft (.png)";
                dlg.Filter = "Скины Minecraft (*.png)|*.png|Все файлы (*.*)|*.*";
                if (dlg.ShowDialog() != DialogResult.OK) return;

                try
                {
                    using (var testBmp = SkinManager.LoadSkinBitmap(dlg.FileName))
                    {
                        if (testBmp == null || testBmp.Width < 32 || testBmp.Height < 32)
                        {
                            MessageBox.Show("Некорректное PNG-изображение скина.", "Ошибка скина", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                            return;
                        }
                        Directory.CreateDirectory(_cfg.Dir);
                        string dest = Path.Combine(_cfg.Dir, "tls_custom_skin.png");
                        File.Copy(dlg.FileName, dest, true);

                        _cfg.CustomSkinPath = dest;
                        _cfg.UseCustomSkin = true;
                        _cfg.SkinSlim = SkinManager.DetectSlimModel(testBmp);
                        _cfg.Save();

                        if (_btnSkinModel != null)
                            _btnSkinModel.Text = _cfg.SkinSlim ? "Руки: Slim (Alex)" : "Руки: Classic (Steve)";

                        Log("Установлен кастомный скин (" + testBmp.Width + "x" + testBmp.Height + ", " + (_cfg.SkinSlim ? "Slim" : "Classic") + "): " + Path.GetFileName(dlg.FileName));
                    }
                    await RefreshSkinPreviewAsync();
                }
                catch (Exception ex)
                {
                    MessageBox.Show("Не удалось загрузить скин: " + ex.Message, "Ошибка", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }

        private async Task RefreshSkinPreviewAsync()
        {
            if (_skin3d == null) return;
            try
            {
                if (_cfg.UseCustomSkin && !string.IsNullOrWhiteSpace(_cfg.CustomSkinPath) && File.Exists(_cfg.CustomSkinPath))
                {
                    var bmp = SkinManager.LoadSkinBitmap(_cfg.CustomSkinPath);
                    _skin3d.SetSkin(bmp, _cfg.SkinSlim);
                    if (_lblSkinStatus != null)
                    {
                        _lblSkinStatus.Text = "● Активен свой скин (" + (bmp != null ? (bmp.Width + "×" + bmp.Height) : "PNG") + ")";
                        _lblSkinStatus.ForeColor = Color.FromArgb(132, 224, 162);
                    }
                    return;
                }

                if (_cfg.AuthType == "ely" && !string.IsNullOrWhiteSpace(_cfg.Nick))
                {
                    if (_lblSkinStatus != null)
                    {
                        _lblSkinStatus.Text = "Загрузка скина с Ely.by (" + _cfg.Nick + ")...";
                        _lblSkinStatus.ForeColor = Color.FromArgb(236, 176, 104);
                    }
                    string elyPath = await Task.Run(() => SkinManager.TryDownloadElySkin(_cfg.Nick, _cfg.Dir));
                    if (!string.IsNullOrEmpty(elyPath) && File.Exists(elyPath))
                    {
                        var bmp = SkinManager.LoadSkinBitmap(elyPath);
                        bool slim = SkinManager.DetectSlimModel(bmp);
                        _cfg.SkinSlim = slim;
                        if (_btnSkinModel != null)
                            _btnSkinModel.Text = slim ? "Руки: Slim (Alex)" : "Руки: Classic (Steve)";
                        _skin3d.SetSkin(bmp, slim);
                        if (_lblSkinStatus != null)
                        {
                            _lblSkinStatus.Text = "● Скин Ely.by: " + _cfg.Nick;
                            _lblSkinStatus.ForeColor = Color.FromArgb(132, 224, 162);
                        }
                        return;
                    }
                }

                // Fallback: existing tls_custom_skin.png if present, else default Steve
                string fallbackPng = Path.Combine(_cfg.Dir ?? "", "tls_custom_skin.png");
                if (File.Exists(fallbackPng) && _cfg.UseCustomSkin)
                {
                    var bmp = SkinManager.LoadSkinBitmap(fallbackPng);
                    _skin3d.SetSkin(bmp, _cfg.SkinSlim);
                }
                else
                {
                    _skin3d.SetSkin(null, _cfg.SkinSlim);
                    if (_lblSkinStatus != null)
                    {
                        _lblSkinStatus.Text = "Стандартный скин (можно загрузить любой .png)";
                        _lblSkinStatus.ForeColor = Color.FromArgb(164, 182, 202);
                    }
                }
            }
            catch { }
        }

        private void OnOpenDirClick(object sender, EventArgs e)
        {
            try
            {
                if (!Directory.Exists(_cfg.Dir)) Directory.CreateDirectory(_cfg.Dir);
                Process.Start("explorer.exe", _cfg.Dir);
            }
            catch (Exception ex) { Log("Не удалось открыть папку: " + ex.Message); }
        }

        private void OnBrowseClick(object sender, EventArgs e)
        {
            using (var dlg = new FolderBrowserDialog())
            {
                dlg.Description = "Выберите папку для установки The Lost Soul (любой диск C/D/E/F и кириллица)";
                if (Directory.Exists(_txtDir.Text.Trim())) dlg.SelectedPath = _txtDir.Text.Trim();
                if (dlg.ShowDialog() == DialogResult.OK)
                {
                    _txtDir.Text = dlg.SelectedPath;
                    SyncConfigFromUi();
                    RefreshInstallState();
                    Log("Выбрана папка: " + _cfg.Dir);
                }
            }
        }

        private async void OnMainButtonClick(object sender, EventArgs e)
        {
            if (_isBusy) { if (_cts != null) _cts.Cancel(); return; }
            SyncConfigFromUi();
            if (!await EnsureLicenseValidAsync()) return;

            string reason;
            _isInstalled = ModpackEngine.IsModpackInstalled(_cfg.Dir, out reason);
            if (_isInstalled) LaunchGame();
            else await RunInstallAsync();
        }

        private static Dictionary<string, string> ReadLocalVersionFile(string dir)
        {
            var dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                string p = Path.Combine(dir, "tls_versions.txt");
                if (File.Exists(p))
                {
                    foreach (string raw in File.ReadAllLines(p, Encoding.UTF8))
                    {
                        int eq = raw.IndexOf('=');
                        if (eq > 0) dict[raw.Substring(0, eq).Trim()] = raw.Substring(eq + 1).Trim();
                    }
                }
            }
            catch { }
            return dict;
        }

        private async void OnCheckUpdatesClick(object sender, EventArgs e)
        {
            if (_isBusy) return;
            SyncConfigFromUi();
            _btnUpdates.Enabled = false;
            _btnMain.Enabled = false;
            SetStatus("Проверка обновлений на GitHub...", 20);
            Log("Проверка обновлений HAsh1c/the-lost-soul-modpack...");

            try
            {
                ReleaseInfo rel = await Task.Run(() => ModpackEngine.FetchLatestRelease());
                var local = ReadLocalVersionFile(_cfg.Dir);
                string localTag = local.ContainsKey("release_tag") ? local["release_tag"] : "";
                string localMpSig = local.ContainsKey("modpack_sig") ? local["modpack_sig"] : "";
                string localWorldSig = local.ContainsKey("world_sig") ? local["world_sig"] : "";

                ReleaseAsset mp = null;
                var wParts = new List<ReleaseAsset>();
                foreach (var a in rel.Assets)
                {
                    if (a.Name.Equals("TheLostSoul_Modpack.zip", StringComparison.OrdinalIgnoreCase)) mp = a;
                    else if (a.Name.StartsWith("TheLostSoul_World_part", StringComparison.OrdinalIgnoreCase) && a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) wParts.Add(a);
                }
                wParts.Sort((x, y) => string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));

                string remoteMpSig = mp != null ? (mp.UpdatedAt + "|" + mp.Size) : "";
                var ws = new List<string>();
                foreach (var wp in wParts) ws.Add(wp.Name + ":" + wp.UpdatedAt + "|" + wp.Size);
                string remoteWorldSig = string.Join(";", ws);

                bool hasUpdate = !_isInstalled
                    || string.IsNullOrEmpty(localTag)
                    || !string.Equals(localTag, rel.Tag, StringComparison.OrdinalIgnoreCase)
                    || (!string.IsNullOrEmpty(remoteMpSig) && !remoteMpSig.StartsWith("direct|") && localMpSig != remoteMpSig)
                    || (_cfg.DownloadWorld && !string.IsNullOrEmpty(remoteWorldSig) && !remoteWorldSig.Contains(":direct|") && localWorldSig != remoteWorldSig);

                SetStatus("Последний релиз на GitHub: " + rel.Tag, 100);
                Log("Локальная версия: " + (string.IsNullOrEmpty(localTag) ? "неизвестна" : localTag) + " | GitHub: " + rel.Tag);

                if (hasUpdate)
                {
                    string msg = string.Format("Доступно обновление сборки: {0}\nУстановленная версия: {1}\n\nСкачать и установить обновление сейчас?",
                        rel.Tag, string.IsNullOrEmpty(localTag) ? "не установлена / старая" : localTag);
                    if (TlsDialog.Show(this, "Найдено обновление", msg, true, "Обновить", "Позже") == DialogResult.Yes)
                    {
                        if (await EnsureLicenseValidAsync())
                            await RunInstallAsync();
                    }
                }
                else
                {
                    string msg = string.Format("У вас установлена актуальная версия сборки ({0}).\n\nХотите переустановить файлы сборки заново?", rel.Tag);
                    if (TlsDialog.Show(this, "Обновлений нет", msg, true, "Переустановить", "Закрыть") == DialogResult.Yes)
                    {
                        if (await EnsureLicenseValidAsync())
                            await RunInstallAsync();
                    }
                }
            }
            catch (Exception ex)
            {
                Log("Ошибка проверки обновлений: " + ex.Message);
                TlsDialog.Show(this, "Ошибка проверки", "Не удалось проверить обновления:\n" + ex.Message);
            }
            finally
            {
                _progress.Value = 0;
                RefreshInstallState();
            }
        }

        private async void LaunchGame()
        {
            try
            {
                _btnMain.Enabled = false;
                if (ModpackEngine.FindBundledJavaExe(_cfg.Dir) == null)
                {
                    _isBusy = true;
                    _cts = new CancellationTokenSource();
                    var ct = _cts.Token;
                    try { await Task.Run(() => ModpackEngine.EnsureJava21(_cfg.Dir, Log, SetStatus, ct), ct); }
                    finally { _isBusy = false; if (_cts != null) { _cts.Dispose(); _cts = null; } }
                }
                SetStatus("Запуск Minecraft 1.21.1 NeoForge...", 100);
                Log("Запуск игры...");
                Process proc = ModpackEngine.LaunchMinecraft(_cfg, Log);
                if (proc != null)
                {
                    Log("Игра запущена (PID " + proc.Id + ").");
                    SetStatus("Игра запущена (PID " + proc.Id + ")", 100);
                    if (_cfg.CloseOnLaunch) { Close(); return; }
                }
            }
            catch (Exception ex)
            {
                Log("ОШИБКА ЗАПУСКА: " + ex.Message);
                TlsDialog.Show(this, "Ошибка запуска", "Не удалось запустить игру:\n" + ex.Message);
            }
            finally
            {
                RefreshInstallState();
            }
        }

        private async Task RunInstallAsync()
        {
            _isBusy = true;
            _cts = new CancellationTokenSource();
            var ct = _cts.Token;
            _btnMain.Text = "ОТМЕНИТЬ";
            _btnMain.ButtonStyle = TlsButtonStyle.Danger;
            _btnMain.Invalidate();
            _btnUpdates.Enabled = false;
            _btnBrowse.Enabled = false;
            _txtDir.Enabled = false;

            string dir = _cfg.Dir;
            bool dlWorld = _cfg.DownloadWorld;

            try
            {
                await Task.Run(() =>
                {
                    Directory.CreateDirectory(dir);
                    string dlDir = Path.Combine(dir, "downloads");
                    Directory.CreateDirectory(dlDir);

                    SetStatus("Получение информации о релизе с GitHub...", 2);
                    ReleaseInfo rel = ModpackEngine.FetchLatestRelease();
                    Log("Найден релиз: " + rel.Tag + " (файлов: " + rel.Assets.Count + ")");

                    ReleaseAsset core = null;
                    ReleaseAsset modpack = null;
                    var worldParts = new List<ReleaseAsset>();
                    foreach (var a in rel.Assets)
                    {
                        if (a.Name.Equals("TheLostSoul_Core.zip", StringComparison.OrdinalIgnoreCase)) core = a;
                        else if (a.Name.Equals("TheLostSoul_Modpack.zip", StringComparison.OrdinalIgnoreCase)) modpack = a;
                        else if (a.Name.StartsWith("TheLostSoul_World_part", StringComparison.OrdinalIgnoreCase) && a.Name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase)) worldParts.Add(a);
                    }
                    worldParts.Sort((x, y) => string.Compare(x.Name, y.Name, StringComparison.OrdinalIgnoreCase));
                    if (modpack == null) throw new Exception("В релизе не найден TheLostSoul_Modpack.zip");

                    var localVer = ReadLocalVersionFile(dir);
                    string localCoreSig = localVer.ContainsKey("core_sig") ? localVer["core_sig"] : "";
                    string remoteCoreSig = core != null ? (core.UpdatedAt + "|" + core.Size) : "";
                    bool needCore = core != null && (!ModpackEngine.IsCoreInstalled(dir) || (!string.IsNullOrEmpty(remoteCoreSig) && !remoteCoreSig.StartsWith("direct|") && localCoreSig != remoteCoreSig));

                    if (needCore)
                    {
                        Log("Скачивание ядра Minecraft 1.21.1 + NeoForge (TheLostSoul_Core.zip)...");
                        string coreZip = Path.Combine(dlDir, core.Name);
                        ModpackEngine.DownloadFileWithProgress(core.DownloadUrl, coreZip, (rec, tot) =>
                        {
                            int pct = tot > 0 ? (int)(rec * 25 / tot) : 5;
                            SetStatus(string.Format("Скачивание ядра игры: {0} / {1} МБ", rec / 1048576, tot / 1048576), pct);
                        }, ct);
                        ModpackEngine.ExtractZipSmart(coreZip, dir, (cur, tot) =>
                        {
                            int pct = 25 + (tot > 0 ? (int)(cur * 10 / tot) : 0);
                            SetStatus(string.Format("Распаковка ядра игры: {0} / {1} файлов", cur, tot), pct);
                        }, ct);
                        try { File.Delete(coreZip); } catch { }
                    }

                    string mpZip = Path.Combine(dlDir, modpack.Name);
                    ModpackEngine.DownloadFileWithProgress(modpack.DownloadUrl, mpZip, (rec, tot) =>
                    {
                        int pct = 35 + (tot > 0 ? (int)(rec * 30 / tot) : 5);
                        SetStatus(string.Format("Скачивание сборки: {0} / {1} МБ", rec / 1048576, tot / 1048576), pct);
                    }, ct);

                    ModpackEngine.ExtractZipSmart(mpZip, dir, (cur, tot) =>
                    {
                        int pct = 65 + (tot > 0 ? (int)(cur * 15 / tot) : 0);
                        SetStatus(string.Format("Распаковка сборки: {0} / {1} файлов", cur, tot), pct);
                    }, ct);
                    try { File.Delete(mpZip); } catch { }

                    ModpackEngine.EnsureJava21(dir, Log, SetStatus, ct);

                    var worldSigs = new List<string>();
                    foreach (var wp in worldParts) worldSigs.Add(wp.Name + ":" + wp.UpdatedAt + "|" + wp.Size);
                    string remoteWorldSig = string.Join(";", worldSigs);
                    string localWorldSig = localVer.ContainsKey("world_sig") ? localVer["world_sig"] : "";
                    bool worldAlreadyOk = Directory.Exists(Path.Combine(dir, "template"))
                        && !string.IsNullOrEmpty(localWorldSig)
                        && (localWorldSig == remoteWorldSig || remoteWorldSig.Contains(":direct|"));

                    if (dlWorld && worldParts.Count > 0 && !worldAlreadyOk)
                    {
                        string templateDir = Path.Combine(dir, "template");
                        Directory.CreateDirectory(templateDir);
                        for (int i = 0; i < worldParts.Count; i++)
                        {
                            var wp = worldParts[i];
                            string wpZip = Path.Combine(dlDir, wp.Name);
                            ModpackEngine.DownloadFileWithProgress(wp.DownloadUrl, wpZip, (rec, tot) =>
                            {
                                int pct = 82 + (int)((i * 100 + (tot > 0 ? rec * 100 / tot : 0)) * 15 / (worldParts.Count * 100));
                                SetStatus(string.Format("Скачивание карты ({0}/{1}): {2} МБ", i + 1, worldParts.Count, rec / 1048576), Math.Min(97, pct));
                            }, ct);
                            // If archive already contains top-level "template/", extract to game dir so we don't create template/template/
                            string extractTarget = ModpackEngine.ZipStartsWithFolder(wpZip, "template") ? dir : templateDir;
                            ModpackEngine.ExtractZipSmart(wpZip, extractTarget, null, ct);
                            try { File.Delete(wpZip); } catch { }
                        }
                    }

                    File.WriteAllText(Path.Combine(dir, "tls_installed.txt"), "installed=" + DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss"), new UTF8Encoding(false));
                    var verSb = new StringBuilder();
                    verSb.AppendLine("modpack_sig=" + modpack.UpdatedAt + "|" + modpack.Size);
                    if (core != null) verSb.AppendLine("core_sig=" + core.UpdatedAt + "|" + core.Size);
                    verSb.AppendLine("release_tag=" + rel.Tag);
                    if (worldSigs.Count > 0 && dlWorld) verSb.AppendLine("world_sig=" + remoteWorldSig);
                    File.WriteAllText(Path.Combine(dir, "tls_versions.txt"), verSb.ToString(), new UTF8Encoding(false));

                    SetStatus("Установка завершена!", 100);
                    Log("Сборка успешно установлена в " + dir);
                }, ct);
            }
            catch (OperationCanceledException)
            {
                Log("Установка отменена.");
                SetStatus("Установка отменена", 0);
            }
            catch (Exception ex)
            {
                Log("ОШИБКА УСТАНОВКИ: " + ex.Message);
                SetStatus("Ошибка установки!", 0);
                TlsDialog.Show(this, "Ошибка установки", "Ошибка при установке сборки:\n" + ex.Message);
            }
            finally
            {
                _isBusy = false;
                if (_cts != null) { _cts.Dispose(); _cts = null; }
                RefreshInstallState();
            }
        }
    }
}
