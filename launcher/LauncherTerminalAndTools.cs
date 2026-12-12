using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace TheLostSoulLauncher
{
    internal partial class MainForm
    {
        // ============================================================
        //  PAGE 4: TOOLS (Mods Manager, Worlds & Backups, Quick Actions)
        // ============================================================
        private TextBox _txtModSearch;
        private ListBox _lstMods;
        private Label _lblModsCount;
        private ListBox _lstWorlds;
        private Label _lblToolsStatus;
        private List<ModEntry> _allMods = new List<ModEntry>();
        private List<WorldEntry> _allWorlds = new List<WorldEntry>();

        private class ModEntry
        {
            public string FileName;
            public string FullPath;
            public bool Enabled;
            public long SizeBytes;
            public override string ToString()
            {
                string tag = Enabled ? "[ON]  " : "[OFF] ";
                string kb = (SizeBytes >= 1024 * 1024)
                    ? string.Format("{0:0.0} МБ", SizeBytes / (1024.0 * 1024.0))
                    : string.Format("{0} КБ", Math.Max(1, SizeBytes / 1024));
                return tag + FileName + "  (" + kb + ")";
            }
        }

        private class WorldEntry
        {
            public string Name;
            public string FullPath;
            public DateTime LastModified;
            public long SizeBytes;
            public override string ToString()
            {
                string mb = string.Format("{0:0.0} МБ", SizeBytes / (1024.0 * 1024.0));
                return Name + "  (" + mb + " • " + LastModified.ToString("dd.MM HH:mm") + ")";
            }
        }

        // ============================================================
        //  PAGE 5: INTERACTIVE TERMINAL (Live logs, filters, CLI, Crash Analyzer)
        // ============================================================
        private RichTextBox _rtbTerm;
        private TextBox _txtTermInput;
        private TextBox _txtTermSearch;
        private Label _lblTermRam;
        private Label _lblTermGame;
        private Label _lblTermPack;
        private TlsButton _btnFilterAll;
        private TlsButton _btnFilterErr;
        private TlsButton _btnFilterWarn;
        private TlsButton _btnFilterInfo;
        private TlsButton _btnLiveLog;

        private string _termFilter = "ALL";
        private bool _liveLogEnabled = true;
        private long _liveLogOffset = 0;
        private string _liveLogPath = "";
        private readonly List<string> _termBuffer = new List<string>();
        private readonly List<string> _cmdHistory = new List<string>();
        private int _cmdHistoryIdx = -1;
        private Timer _termTimer;

        // ============================================================
        //  PERSONAL LIVE WALLPAPERS (Custom JPG/PNG/GIF + 5 Live Effects)
        // ============================================================
        [DllImport("winmm.dll")]
        private static extern uint timeBeginPeriod(uint uPeriod);
        [DllImport("winmm.dll")]
        private static extern uint timeEndPeriod(uint uPeriod);

        private Timer _homeAnimTimer;
        private Stopwatch _homeAnimClock;
        private double _homeAnimLastSec = 0.0;
        private float _homeAnimPhase = 0f;
        private Image _customBgImg;
        private MemoryStream _customBgStream;
        private bool _customBgAnimated = false;
        private Bitmap _bgCachedBmp;
        private Image _bgCachedSrc;
        private int _bgCachedW = 0;
        private int _bgCachedH = 0;
        private float[] _rainX;
        private float[] _rainY;
        private float[] _rainSpd;
        private float[] _rainLen;
        private float[] _moteX;
        private float[] _moteY;
        private float[] _moteSpd;
        private float[] _motePh;
        private float[] _emberLife;
        private float[] _emberSpd;
        private float[] _emberDrift;
        private float[] _emberSize;
        private float[] _emberSeed;

        private void ReloadCustomWallpaper()
        {
            try
            {
                if (_customBgImg != null)
                {
                    if (_customBgAnimated) ImageAnimator.StopAnimate(_customBgImg, OnGifFrameChanged);
                    _customBgImg.Dispose();
                    _customBgImg = null;
                }
                if (_customBgStream != null) { _customBgStream.Dispose(); _customBgStream = null; }
                if (_bgCachedBmp != null) { _bgCachedBmp.Dispose(); _bgCachedBmp = null; _bgCachedSrc = null; }
                _customBgAnimated = false;

                if (_cfg != null && !string.IsNullOrWhiteSpace(_cfg.CustomBgPath) && File.Exists(_cfg.CustomBgPath))
                {
                    byte[] bytes = File.ReadAllBytes(_cfg.CustomBgPath);
                    _customBgStream = new MemoryStream(bytes);
                    _customBgImg = Image.FromStream(_customBgStream);
                    if (ImageAnimator.CanAnimate(_customBgImg))
                    {
                        _customBgAnimated = true;
                        ImageAnimator.Animate(_customBgImg, OnGifFrameChanged);
                    }
                }
            }
            catch (Exception ex)
            {
                Log("[WARN] Не удалось загрузить фон: " + ex.Message);
            }
            if (_pageHome != null) _pageHome.Invalidate();
        }

        private void OnGifFrameChanged(object sender, EventArgs e)
        {
            if (_activePage == 0 && _pageHome != null && !_pageHome.IsDisposed)
            {
                try { _pageHome.BeginInvoke(new Action(() => _pageHome.Invalidate())); } catch { }
            }
        }

        private void InitHomeBgAnimation()
        {
            if (_homeAnimTimer != null) return;
            ReloadCustomWallpaper();
            var rng = new Random(2026);
            int nRain = 64;
            _rainX = new float[nRain];
            _rainY = new float[nRain];
            _rainSpd = new float[nRain];
            _rainLen = new float[nRain];
            for (int i = 0; i < nRain; i++)
            {
                _rainX[i] = (float)rng.NextDouble();
                _rainY[i] = (float)rng.NextDouble();
                _rainSpd[i] = 0.011f + (float)rng.NextDouble() * 0.014f;
                _rainLen[i] = 10f + (float)rng.NextDouble() * 16f;
            }
            int nMotes = 30;
            _moteX = new float[nMotes];
            _moteY = new float[nMotes];
            _moteSpd = new float[nMotes];
            _motePh = new float[nMotes];
            for (int i = 0; i < nMotes; i++)
            {
                _moteX[i] = (float)rng.NextDouble();
                _moteY[i] = 0.14f + (float)rng.NextDouble() * 0.68f;
                _moteSpd[i] = 0.0005f + (float)rng.NextDouble() * 0.0011f;
                _motePh[i] = (float)(rng.NextDouble() * Math.PI * 2.0);
            }
            int nEmbers = 28;
            _emberLife = new float[nEmbers];
            _emberSpd = new float[nEmbers];
            _emberDrift = new float[nEmbers];
            _emberSize = new float[nEmbers];
            _emberSeed = new float[nEmbers];
            for (int i = 0; i < nEmbers; i++)
            {
                _emberLife[i] = (float)rng.NextDouble();
                _emberSpd[i] = 0.0045f + (float)rng.NextDouble() * 0.0055f;
                _emberDrift[i] = ((float)rng.NextDouble() - 0.48f) * 0.032f;
                _emberSize[i] = 1.6f + (float)rng.NextDouble() * 2.2f;
                _emberSeed[i] = (float)(rng.NextDouble() * Math.PI * 2.0);
            }
            _homeAnimClock = Stopwatch.StartNew();
            _homeAnimLastSec = 0.0;
            try { timeBeginPeriod(1); } catch { }
            FormClosed += (s, e) =>
            {
                try { timeEndPeriod(1); } catch { }
                if (_bgCachedBmp != null) { _bgCachedBmp.Dispose(); _bgCachedBmp = null; }
            };

            _homeAnimTimer = new Timer { Interval = 16 };
            _homeAnimTimer.Tick += (s, e) =>
            {
                if (_activePage != 0 || WindowState == FormWindowState.Minimized || _pageHome == null) return;
                string eff = (_cfg != null && !string.IsNullOrEmpty(_cfg.LiveBgEffect)) ? _cfg.LiveBgEffect : "rain";
                bool isDefaultScene = (_customBgImg == null);
                if (eff == "none" && !_customBgAnimated && !isDefaultScene) return;

                double nowSec = _homeAnimClock.Elapsed.TotalSeconds;
                float dt = (float)(nowSec - _homeAnimLastSec);
                _homeAnimLastSec = nowSec;
                if (dt <= 0f || dt > 0.05f) dt = 0.0166f;

                _homeAnimPhase += dt * 0.90f;
                if (_homeAnimPhase > (float)(Math.PI * 200.0)) _homeAnimPhase = 0f;

                float stepScale = dt * 30.0f;
                if (_emberLife != null)
                {
                    for (int i = 0; i < _emberLife.Length; i++)
                    {
                        _emberLife[i] += _emberSpd[i] * stepScale * 0.65f;
                        if (_emberLife[i] > 1.0f) _emberLife[i] -= 1.0f;
                    }
                }
                float speedScale = eff == "snow" ? 0.42f : (eff == "blowout" ? -0.32f : 0.92f);
                for (int i = 0; i < _rainX.Length; i++)
                {
                    _rainY[i] += _rainSpd[i] * speedScale * stepScale;
                    _rainX[i] += _rainSpd[i] * (eff == "snow" ? 0.35f : 0.18f) * stepScale;
                    if (_rainY[i] > 1.04f) { _rainY[i] = -0.05f; _rainX[i] = (_rainX[i] + 0.37f) % 1.0f; }
                    if (_rainY[i] < -0.06f) { _rainY[i] = 1.02f; _rainX[i] = (_rainX[i] + 0.29f) % 1.0f; }
                    if (_rainX[i] > 1.05f) _rainX[i] -= 1.05f;
                }
                for (int i = 0; i < _moteX.Length; i++)
                {
                    _moteX[i] += _moteSpd[i] * stepScale;
                    if (_moteX[i] > 1.04f) _moteX[i] = -0.04f;
                }
                _pageHome.Invalidate();
            };
            _homeAnimTimer.Start();
        }

        private Bitmap GetFastCachedBg(Image src, int targetW, int targetH)
        {
            if (src == null || targetW <= 0 || targetH <= 0) return null;
            if (_bgCachedBmp != null && _bgCachedSrc == src && _bgCachedW == targetW && _bgCachedH == targetH)
                return _bgCachedBmp;

            if (_bgCachedBmp != null) { _bgCachedBmp.Dispose(); _bgCachedBmp = null; }
            var bmp = new Bitmap(targetW, targetH, System.Drawing.Imaging.PixelFormat.Format32bppPArgb);
            using (var gb = Graphics.FromImage(bmp))
            {
                gb.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                gb.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.HighQuality;
                gb.DrawImage(src, 0, 0, targetW, targetH);
            }
            _bgCachedBmp = bmp;
            _bgCachedSrc = src;
            _bgCachedW = targetW;
            _bgCachedH = targetH;
            return _bgCachedBmp;
        }

        private void DrawBunkerSceneAnimation(Graphics g, float drawX, float drawY, float drawW, float drawH)
        {
            g.SmoothingMode = System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
            float t = _homeAnimPhase;
            float flick = 0.78f
                + 0.12f * (float)Math.Sin(t * 2.9f)
                + 0.07f * (float)Math.Sin(t * 5.1f + 1.4f)
                + 0.04f * (float)Math.Cos(t * 7.8f + 0.5f);
            if (flick < 0.58f) flick = 0.58f;
            if (flick > 1.08f) flick = 1.08f;

            // 1. Subtle horizon twilight breath behind the cooling tower
            float horX = drawX + 0.745f * drawW;
            float horY = drawY + 0.405f * drawH;
            float horBreath = 0.5f + 0.5f * (float)Math.Sin(t * 0.7f);
            using (var hp = new System.Drawing.Drawing2D.GraphicsPath())
            {
                float hrw = drawW * 0.22f;
                float hrh = drawH * 0.12f;
                hp.AddEllipse(horX - hrw * 0.5f, horY - hrh * 0.5f, hrw, hrh);
                using (var pgb = new System.Drawing.Drawing2D.PathGradientBrush(hp))
                {
                    pgb.CenterColor = Color.FromArgb((int)(14 + 14 * horBreath), 255, 178, 96);
                    pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 160, 80) };
                    g.FillPath(pgb, hp);
                }
            }

            // 2. Billowing steam rising from the cooling tower rim (0.808, 0.368)
            for (int i = 0; i < 10; i++)
            {
                float age = ((t * 0.11f) + i * 0.10f) % 1.0f;
                float fade = (float)Math.Sin(age * Math.PI);
                float sx = drawX + (0.808f + age * 0.055f + (float)Math.Sin(t * 0.9f + i * 1.3f) * 0.008f) * drawW;
                float sy = drawY + (0.368f - age * 0.175f) * drawH;
                float rw = drawW * (0.026f + age * 0.078f);
                float rh = drawH * (0.022f + age * 0.052f);
                int alpha = (int)(fade * 42f);
                if (alpha > 2)
                {
                    using (var sp = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        sp.AddEllipse(sx - rw * 0.5f, sy - rh * 0.5f, rw, rh);
                        using (var pgb = new System.Drawing.Drawing2D.PathGradientBrush(sp))
                        {
                            pgb.CenterColor = Color.FromArgb(alpha, 198, 212, 224);
                            pgb.SurroundColors = new[] { Color.FromArgb(0, 175, 192, 208) };
                            g.FillPath(pgb, sp);
                        }
                    }
                }
            }

            // 3. Red aviation warning beacon on the tall smokestack (0.858, 0.400)
            float bx = drawX + 0.858f * drawW;
            float by = drawY + 0.400f * drawH;
            double bWave = Math.Max(0.0, Math.Sin(t * 2.4));
            float bPulse = (float)Math.Pow(bWave, 4.0);
            if (bPulse > 0.05f)
            {
                float haloR = 8f + bPulse * 12f;
                using (var bp = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    bp.AddEllipse(bx - haloR, by - haloR, haloR * 2f, haloR * 2f);
                    using (var pgb = new System.Drawing.Drawing2D.PathGradientBrush(bp))
                    {
                        pgb.CenterColor = Color.FromArgb((int)(140 * bPulse), 255, 52, 42);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 32, 32) };
                        g.FillPath(pgb, bp);
                    }
                }
                using (var coreBr = new SolidBrush(Color.FromArgb((int)(220 * bPulse), 255, 190, 175)))
                    g.FillEllipse(coreBr, bx - 1.8f, by - 1.8f, 3.6f, 3.6f);
            }

            // 4. River valley water shimmer glints (x=0.60..0.71, y=0.55..0.75)
            for (int r = 0; r < 9; r++)
            {
                float frac = r / 8.0f;
                float rx = drawX + (0.642f + (float)Math.Sin(frac * 3.8f) * 0.032f + (float)Math.Sin(t * 1.1f + r) * 0.004f) * drawW;
                float ry = drawY + (0.545f + frac * 0.195f) * drawH;
                float glint = 0.5f + 0.5f * (float)Math.Sin(t * 2.2f + r * 1.7f);
                float rw = (10f + frac * 18f) * (0.7f + 0.3f * glint);
                int ra = (int)(12 + 26 * glint);
                using (var pen = new Pen(Color.FromArgb(ra, 184, 212, 230), 1.2f))
                    g.DrawLine(pen, rx - rw * 0.5f, ry, rx + rw * 0.5f, ry);
            }

            // 5. Dynamic warm campfire light illuminating bunker walls, doorway & wet ground
            float fx = drawX + 0.2055f * drawW;
            float fy = drawY + 0.742f * drawH;

            // Wide ambient fire glow
            float glowW = drawW * (0.28f + 0.025f * flick);
            float glowH = drawH * (0.38f + 0.030f * flick);
            using (var gp = new System.Drawing.Drawing2D.GraphicsPath())
            {
                gp.AddEllipse(fx - glowW * 0.48f, fy - glowH * 0.56f, glowW, glowH);
                using (var pgb = new System.Drawing.Drawing2D.PathGradientBrush(gp))
                {
                    int ga = (int)(40 * flick);
                    pgb.CenterColor = Color.FromArgb(Math.Min(75, ga), 255, 138, 42);
                    pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 96, 20) };
                    g.FillPath(pgb, gp);
                }
            }

            // Warm bounce glow inside dark bunker doorway
            float doorX = drawX + 0.215f * drawW;
            float doorY = drawY + 0.615f * drawH;
            float doorW = drawW * 0.11f;
            float doorH = drawH * 0.18f;
            using (var dp = new System.Drawing.Drawing2D.GraphicsPath())
            {
                dp.AddEllipse(doorX - doorW * 0.5f, doorY - doorH * 0.5f, doorW, doorH);
                using (var pgb = new System.Drawing.Drawing2D.PathGradientBrush(dp))
                {
                    int da = (int)(26 * flick);
                    pgb.CenterColor = Color.FromArgb(Math.Min(54, da), 255, 128, 38);
                    pgb.SurroundColors = new[] { Color.FromArgb(0, 220, 88, 22) };
                    g.FillPath(pgb, dp);
                }
            }

            // 6. Rising campfire smoke wisps curling into the bunker shadow
            for (int s = 0; s < 6; s++)
            {
                float age = ((t * 0.22f) + s / 6.0f) % 1.0f;
                float fade = (float)Math.Sin(age * Math.PI);
                float smx = fx + (float)Math.Sin(t * 1.8f + s * 1.4f + age * 3.0f) * (drawW * 0.008f);
                float smy = fy - drawH * (0.045f + age * 0.185f);
                float smr = drawW * (0.012f + age * 0.028f);
                int sma = (int)(fade * 34f);
                if (sma > 2)
                {
                    using (var smp = new System.Drawing.Drawing2D.GraphicsPath())
                    {
                        smp.AddEllipse(smx - smr, smy - smr * 0.75f, smr * 2f, smr * 1.5f);
                        using (var pgb = new System.Drawing.Drawing2D.PathGradientBrush(smp))
                        {
                            pgb.CenterColor = Color.FromArgb(sma, 170, 152, 138);
                            pgb.SurroundColors = new[] { Color.FromArgb(0, 110, 102, 98) };
                            g.FillPath(pgb, smp);
                        }
                    }
                }
            }

            // 7. Animated flickering campfire flame tongues (silky smooth 60 FPS sway)
            float flameBaseW = drawW * 0.019f;
            float flameBaseH = drawH * (0.044f * (0.86f + 0.18f * flick));
            for (int k = 0; k < 4; k++)
            {
                float sway = (float)Math.Sin(t * (3.1f + k * 0.85f) + k * 1.7f) * (drawW * 0.0028f);
                float offX = (k - 1.5f) * (drawW * 0.0042f) + sway;
                float hScale = (k == 1 || k == 2) ? 1.05f : 0.76f;
                float fw = flameBaseW * (k == 1 ? 0.85f : 0.65f);
                float fh = flameBaseH * hScale * (0.90f + 0.14f * (float)Math.Sin(t * 4.4f + k * 2.1f));
                using (var fp = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    fp.AddEllipse(fx + offX - fw * 0.5f, fy - fh * 0.88f, fw, fh);
                    using (var pgb = new System.Drawing.Drawing2D.PathGradientBrush(fp))
                    {
                        pgb.CenterColor = Color.FromArgb((int)(145 * Math.Min(1.0f, flick)), 255, 224, 120);
                        pgb.SurroundColors = new[] { Color.FromArgb(0, 255, 92, 18) };
                        g.FillPath(pgb, fp);
                    }
                }
            }

            // 8. Shimmering wet puddle reflection below the campfire (y=0.780..0.842)
            for (int p = 0; p < 7; p++)
            {
                float pf = p / 6.0f;
                float py = drawY + (0.782f + pf * 0.058f) * drawH;
                float wave = (float)Math.Sin(t * 2.4f + p * 1.6f);
                float px = fx + wave * (drawW * 0.0040f);
                float pw = drawW * (0.022f - pf * 0.008f) * (0.80f + 0.20f * flick);
                int pa = (int)((58 - pf * 30) * flick * (0.72f + 0.28f * Math.Abs(wave)));
                if (pa > 3)
                {
                    using (var pen = new Pen(Color.FromArgb(Math.Min(110, pa), 255, 178, 76), 2.0f))
                        g.DrawLine(pen, px - pw * 0.5f, py, px + pw * 0.5f, py);
                }
            }

            // 9. Rising glowing campfire embers/sparks
            if (_emberLife != null)
            {
                for (int i = 0; i < _emberLife.Length; i++)
                {
                    float life = _emberLife[i];
                    float fade = (life < 0.15f) ? (life / 0.15f) : (1.0f - (life - 0.15f) / 0.85f);
                    if (fade <= 0.02f) continue;
                    float ex = fx + (_emberDrift[i] * life + (float)Math.Sin(t * 1.9f + _emberSeed[i] + life * 4.0f) * 0.0065f) * drawW;
                    float ey = fy - (0.015f + life * 0.25f) * drawH;
                    float sz = _emberSize[i] * (0.55f + 0.45f * fade);
                    int r = 255;
                    int gr = (int)(225 - life * 130);
                    int b = (int)(110 - life * 90);
                    if (gr < 60) gr = 60;
                    if (b < 16) b = 16;
                    int ea = (int)(220 * fade);
                    using (var halo = new SolidBrush(Color.FromArgb((int)(ea * 0.28f), 255, 130, 36)))
                        g.FillEllipse(halo, ex - sz * 1.4f, ey - sz * 1.4f, sz * 2.8f, sz * 2.8f);
                    using (var core = new SolidBrush(Color.FromArgb(ea, r, gr, b)))
                        g.FillEllipse(core, ex - sz * 0.5f, ey - sz * 0.5f, sz, sz);
                }
            }
        }

        private void PaintAnimatedHomeBackdrop(Graphics g, int w, int h)
        {
            string eff = (_cfg != null && !string.IsNullOrEmpty(_cfg.LiveBgEffect)) ? _cfg.LiveBgEffect : "rain";
            Image activeBg = _customBgImg != null ? _customBgImg : _bgImage;
            bool isDefaultScene = (_customBgImg == null && _bgImage != null);
            float drawX = 0f, drawY = 0f, drawW = w, drawH = h;

            if (activeBg != null)
            {
                if (_customBgAnimated && activeBg == _customBgImg)
                {
                    try { ImageAnimator.UpdateFrames(_customBgImg); } catch { }
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Bilinear;
                    g.DrawImage(activeBg, 0, 0, w, h);
                }
                else if (eff == "none" && !isDefaultScene)
                {
                    var cached = GetFastCachedBg(activeBg, w, h);
                    if (cached != null) g.DrawImageUnscaled(cached, 0, 0);
                    else g.DrawImage(activeBg, 0, 0, w, h);
                }
                else
                {
                    float zoom = 1.0f + 0.010f * (1.0f - (float)Math.Cos(_homeAnimPhase * 0.35f));
                    float dx = (float)Math.Sin(_homeAnimPhase * 0.35f) * 4.5f;
                    float dy = (float)Math.Cos(_homeAnimPhase * 0.24f) * 2.2f;
                    drawW = w * zoom;
                    drawH = h * zoom;
                    drawX = (w - drawW) * 0.5f + dx;
                    drawY = (h - drawH) * 0.5f + dy;
                    int cw = (int)Math.Ceiling(w * 1.022f);
                    int ch = (int)Math.Ceiling(h * 1.022f);
                    var cached = GetFastCachedBg(activeBg, cw, ch);
                    g.CompositingQuality = System.Drawing.Drawing2D.CompositingQuality.HighSpeed;
                    g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.Low;
                    g.DrawImage(cached != null ? (Image)cached : activeBg, drawX, drawY, drawW, drawH);
                }
            }

            if (isDefaultScene)
            {
                DrawBunkerSceneAnimation(g, drawX, drawY, drawW, drawH);
            }

            if (eff == "none") return;

            // Theme atmosphere color wash
            if (eff == "snow")
            {
                using (var br = new SolidBrush(Color.FromArgb(32, 130, 180, 235))) g.FillRectangle(br, 0, 0, w, h);
            }
            else if (eff == "fireflies")
            {
                using (var br = new SolidBrush(Color.FromArgb(46, 12, 20, 42))) g.FillRectangle(br, 0, 0, w, h);
            }
            else if (eff == "blowout")
            {
                double flash = Math.Pow(Math.Max(0.0, Math.Sin(_homeAnimPhase * 0.75)), 14.0);
                int aWash = 36 + (int)(flash * 48);
                using (var br = new SolidBrush(Color.FromArgb(aWash, 155, 58, 28))) g.FillRectangle(br, 0, 0, w, h);
            }

            // Drifting mist clouds
            Color mistColor = eff == "snow" ? Color.FromArgb(26, 205, 228, 250)
                : (eff == "blowout" ? Color.FromArgb(24, 215, 118, 72) : Color.FromArgb(22, 162, 186, 208));
            for (int m = 0; m < 3; m++)
            {
                float drift = ((_homeAnimPhase * (14f + m * 7f) + m * 290f) % (w + 460f)) - 230f;
                float my = h * (0.18f + m * 0.17f);
                int mw = 420 + m * 90;
                int mh = 150 + m * 35;
                using (var path = new System.Drawing.Drawing2D.GraphicsPath())
                {
                    path.AddEllipse(drift, my, mw, mh);
                    using (var pgb = new System.Drawing.Drawing2D.PathGradientBrush(path))
                    {
                        pgb.CenterColor = mistColor;
                        pgb.SurroundColors = new[] { Color.FromArgb(0, mistColor.R, mistColor.G, mistColor.B) };
                        g.FillPath(pgb, path);
                    }
                }
            }

            // Rain / Snow / Rising Embers
            if (_rainX != null)
            {
                if (eff == "rain")
                {
                    using (var pen = new Pen(Color.FromArgb(36, 188, 214, 238), 1.0f))
                    {
                        for (int i = 0; i < _rainX.Length; i++)
                        {
                            float rx = _rainX[i] * w;
                            float ry = _rainY[i] * (h - 120);
                            float len = _rainLen[i];
                            g.DrawLine(pen, rx, ry, rx + len * 0.22f, ry + len);
                        }
                    }
                }
                else if (eff == "snow")
                {
                    for (int i = 0; i < _rainX.Length; i++)
                    {
                        float sx = _rainX[i] * w + (float)Math.Sin(_homeAnimPhase * 2f + i) * 6f;
                        float sy = _rainY[i] * (h - 120);
                        float sz = 2.0f + (i % 3) * 1.1f;
                        using (var br = new SolidBrush(Color.FromArgb(135, 228, 240, 255)))
                            g.FillEllipse(br, sx, sy, sz, sz);
                    }
                }
                else if (eff == "blowout")
                {
                    for (int i = 0; i < _rainX.Length; i++)
                    {
                        float ex = _rainX[i] * w + (float)Math.Sin(_homeAnimPhase * 2.5f + i) * 8f;
                        float ey = _rainY[i] * (h - 120);
                        float sz = 1.8f + (i % 3) * 0.9f;
                        using (var br = new SolidBrush(Color.FromArgb(145, 255, 138, 56)))
                            g.FillEllipse(br, ex, ey, sz, sz);
                    }
                }
            }

            // Glowing fireflies / ambient motes
            if (_moteX != null)
            {
                for (int i = 0; i < _moteX.Length; i++)
                {
                    float mx = _moteX[i] * w;
                    float my = (_moteY[i] + (float)Math.Sin(_homeAnimPhase * 1.2f + _motePh[i]) * 0.03f) * (h - 140);
                    float pulse = (float)(0.5 + 0.5 * Math.Sin(_homeAnimPhase * 1.8f + _motePh[i]));
                    if (eff == "fireflies")
                    {
                        int aHalo = (int)(20 + 48 * pulse);
                        int aCore = (int)(90 + 150 * pulse);
                        using (var bh = new SolidBrush(Color.FromArgb(aHalo, 255, 200, 96))) g.FillEllipse(bh, mx - 5, my - 5, 12, 12);
                        using (var bc = new SolidBrush(Color.FromArgb(aCore, 255, 238, 168))) g.FillEllipse(bc, mx - 1, my - 1, 3.6f, 3.6f);
                    }
                    else
                    {
                        int alpha = (int)(26 + 44 * pulse);
                        Color c = (i % 4 == 0) ? Color.FromArgb(alpha, 236, 186, 114) : Color.FromArgb(alpha, 194, 216, 236);
                        using (var br = new SolidBrush(c)) g.FillEllipse(br, mx, my, 2.6f, 2.6f);
                    }
                }
            }
        }

        private void OpenWallpaperDialog()
        {
            using (var dlg = new Form())
            {
                dlg.Text = "Персональные живые обои";
                dlg.FormBorderStyle = FormBorderStyle.FixedDialog;
                dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.MaximizeBox = false;
                dlg.MinimizeBox = false;
                dlg.ClientSize = new Size(420, 316);
                dlg.BackColor = Color.FromArgb(12, 16, 23);
                dlg.ForeColor = Color.FromArgb(232, 238, 244);
                dlg.Font = new Font("Segoe UI", 9.2f);

                var lblTitle = new Label
                {
                    Text = "ПЕРСОНАЛЬНЫЕ ЖИВЫЕ ОБОИ",
                    Location = new Point(20, 16),
                    Size = new Size(380, 20),
                    ForeColor = Color.FromArgb(228, 174, 104),
                    Font = new Font("Segoe UI", 10f, FontStyle.Bold)
                };
                dlg.Controls.Add(lblTitle);

                var lblFile = new Label
                {
                    Text = string.IsNullOrWhiteSpace(_cfg.CustomBgPath)
                        ? "Фон: Стандартный (Бункер)"
                        : ("Фон: " + Path.GetFileName(_cfg.CustomBgPath)),
                    Location = new Point(20, 42),
                    Size = new Size(380, 18),
                    ForeColor = Color.FromArgb(164, 178, 194),
                    Font = new Font("Segoe UI", 8.4f)
                };
                dlg.Controls.Add(lblFile);

                var btnPick = new TlsButton
                {
                    Text = "Выбрать свой файл (.jpg / .png / .gif)...",
                    Location = new Point(20, 68),
                    Size = new Size(258, 34),
                    ButtonStyle = TlsButtonStyle.Amber,
                    CornerRadius = 7,
                    Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
                };
                btnPick.Click += (s, e) =>
                {
                    using (var ofd = new OpenFileDialog())
                    {
                        ofd.Title = "Выберите картинку или анимированный GIF для фона лаунчера";
                        ofd.Filter = "Обои (*.jpg;*.jpeg;*.png;*.gif;*.bmp)|*.jpg;*.jpeg;*.png;*.gif;*.bmp|Все файлы (*.*)|*.*";
                        if (ofd.ShowDialog(dlg) == DialogResult.OK)
                        {
                            _cfg.CustomBgPath = ofd.FileName;
                            _cfg.Save();
                            ReloadCustomWallpaper();
                            lblFile.Text = "Фон: " + Path.GetFileName(ofd.FileName);
                            Log("[OK] Установлены персональные обои: " + Path.GetFileName(ofd.FileName));
                        }
                    }
                };
                dlg.Controls.Add(btnPick);

                var btnReset = new TlsButton
                {
                    Text = "Сбросить",
                    Location = new Point(286, 68),
                    Size = new Size(114, 34),
                    ButtonStyle = TlsButtonStyle.Ghost,
                    CornerRadius = 7,
                    Font = new Font("Segoe UI", 8.6f)
                };
                btnReset.Click += (s, e) =>
                {
                    _cfg.CustomBgPath = "";
                    _cfg.Save();
                    ReloadCustomWallpaper();
                    lblFile.Text = "Фон: Стандартный (Бункер)";
                };
                dlg.Controls.Add(btnReset);

                var lblEff = new Label
                {
                    Text = "Живой эффект поверх обоев:",
                    Location = new Point(20, 116),
                    Size = new Size(380, 18),
                    ForeColor = Color.FromArgb(200, 212, 224),
                    Font = new Font("Segoe UI", 8.8f, FontStyle.Bold)
                };
                dlg.Controls.Add(lblEff);

                string[,] effects = {
                    { "rain", "Дождь и туман" },
                    { "snow", "Зимняя метель" },
                    { "fireflies", "Ночные светлячки" },
                    { "blowout", "Выброс / Искры" },
                    { "none", "Без эффектов (только фон / GIF)" }
                };
                var effBtns = new List<TlsButton>();
                for (int i = 0; i < 5; i++)
                {
                    string key = effects[i, 0];
                    string name = effects[i, 1];
                    int col = i % 2;
                    int row = i / 2;
                    int bw = (i == 4) ? 380 : 186;
                    var b = new TlsButton
                    {
                        Text = name,
                        Location = new Point(20 + col * 194, 142 + row * 40),
                        Size = new Size(bw, 32),
                        ButtonStyle = (_cfg.LiveBgEffect == key) ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost,
                        CornerRadius = 7,
                        Font = new Font("Segoe UI", 8.6f, FontStyle.Bold)
                    };
                    b.Tag = key;
                    b.Click += (s, e) =>
                    {
                        _cfg.LiveBgEffect = key;
                        _cfg.Save();
                        foreach (var eb in effBtns)
                        {
                            eb.ButtonStyle = ((string)eb.Tag == key) ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost;
                            eb.Invalidate();
                        }
                        if (_pageHome != null) _pageHome.Invalidate();
                    };
                    effBtns.Add(b);
                    dlg.Controls.Add(b);
                }

                var btnDone = new TlsButton
                {
                    Text = "Готово",
                    Location = new Point(290, 268),
                    Size = new Size(110, 34),
                    ButtonStyle = TlsButtonStyle.Amber,
                    CornerRadius = 7,
                    Font = new Font("Segoe UI", 9f, FontStyle.Bold)
                };
                btnDone.Click += (s, e) => dlg.Close();
                dlg.Controls.Add(btnDone);

                dlg.ShowDialog(this);
            }
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        private struct MEMORYSTATUSEX_TERM
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX_TERM lpBuffer);

        private Panel BuildToolsPage()
        {
            var p = new DoubleBufferedPanel { BackColor = Color.FromArgb(10, 12, 15) };
            p.MouseDown += DragWindow;
            p.Paint += (s, e) =>
            {
                DrawPageHeader(e.Graphics, "ИНСТРУМЕНТЫ СБОРКИ", "Менеджер модов, бэкапы миров, очистка кэша и быстрый доступ к папкам");
                DrawSectionCard(e.Graphics, new Rectangle(36, 100, 386, 476));
                DrawSectionCard(e.Graphics, new Rectangle(436, 100, 328, 250));
                DrawSectionCard(e.Graphics, new Rectangle(436, 364, 328, 212));
                DrawControlFrame(e.Graphics, _txtModSearch);
            };

            // Left Card: Mod Manager
            var lblModHead = new Label
            {
                Text = "МЕНЕДЖЕР МОДОВ",
                Location = new Point(52, 114),
                Size = new Size(180, 18),
                BackColor = Color.FromArgb(16, 22, 32),
                ForeColor = Color.FromArgb(228, 174, 104),
                Font = new Font("Segoe UI", 8.6f, FontStyle.Bold)
            };
            p.Controls.Add(lblModHead);

            _lblModsCount = new Label
            {
                Text = "Активно: 0 • Откл: 0",
                Location = new Point(226, 114),
                Size = new Size(180, 18),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.FromArgb(16, 22, 32),
                ForeColor = Color.FromArgb(148, 164, 182),
                Font = new Font("Segoe UI", 8.0f)
            };
            p.Controls.Add(_lblModsCount);

            _txtModSearch = MakeInput("", 52, 142, 354);
            _txtModSearch.TextChanged += (s, e) => FilterModsList();
            p.Controls.Add(_txtModSearch);

            _lstMods = new ListBox
            {
                Location = new Point(52, 182),
                Size = new Size(354, 336),
                BackColor = Color.FromArgb(12, 16, 24),
                ForeColor = Color.FromArgb(210, 222, 234),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.4f),
                DrawMode = DrawMode.OwnerDrawFixed,
                ItemHeight = 20
            };
            _lstMods.DrawItem += OnDrawModItem;
            _lstMods.DoubleClick += (s, e) => ToggleSelectedMod();
            p.Controls.Add(_lstMods);

            var btnToggleMod = new TlsButton { Text = "Вкл / Выкл мод", Location = new Point(52, 528), Size = new Size(148, 34), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 7, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold) };
            btnToggleMod.Click += (s, e) => ToggleSelectedMod();
            p.Controls.Add(btnToggleMod);

            var btnRefreshTools = new TlsButton { Text = "Обновить", Location = new Point(210, 528), Size = new Size(94, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.6f) };
            btnRefreshTools.Click += (s, e) => RefreshToolsData();
            p.Controls.Add(btnRefreshTools);

            var btnOpenMods = new TlsButton { Text = "Папка", Location = new Point(312, 528), Size = new Size(94, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.6f) };
            btnOpenMods.Click += (s, e) => OpenSubFolder("mods");
            p.Controls.Add(btnOpenMods);

            // Top-Right Card: Worlds & Backups
            var lblWorldsHead = new Label
            {
                Text = "МИРЫ И БЭКАПЫ (.ZIP)",
                Location = new Point(452, 114),
                Size = new Size(296, 18),
                BackColor = Color.FromArgb(16, 22, 32),
                ForeColor = Color.FromArgb(228, 174, 104),
                Font = new Font("Segoe UI", 8.6f, FontStyle.Bold)
            };
            p.Controls.Add(lblWorldsHead);

            _lstWorlds = new ListBox
            {
                Location = new Point(452, 140),
                Size = new Size(296, 152),
                BackColor = Color.FromArgb(12, 16, 24),
                ForeColor = Color.FromArgb(210, 222, 234),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.5f),
                ItemHeight = 20
            };
            p.Controls.Add(_lstWorlds);

            var btnBackupWorld = new TlsButton { Text = "Сделать бэкап (.zip)", Location = new Point(452, 302), Size = new Size(174, 34), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 7, Font = new Font("Segoe UI", 8.8f, FontStyle.Bold) };
            btnBackupWorld.Click += (s, e) => BackupSelectedWorld();
            p.Controls.Add(btnBackupWorld);

            var btnOpenBackups = new TlsButton { Text = "Папка бэкапов", Location = new Point(634, 302), Size = new Size(114, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.2f) };
            btnOpenBackups.Click += (s, e) => OpenSubFolder("backups");
            p.Controls.Add(btnOpenBackups);

            // Bottom-Right Card: Quick Folders & Maintenance
            var lblQuickHead = new Label
            {
                Text = "БЫСТРЫЙ ДОСТУП И ОБСЛУЖИВАНИЕ",
                Location = new Point(452, 378),
                Size = new Size(296, 18),
                BackColor = Color.FromArgb(16, 22, 32),
                ForeColor = Color.FromArgb(228, 174, 104),
                Font = new Font("Segoe UI", 8.6f, FontStyle.Bold)
            };
            p.Controls.Add(lblQuickHead);

            string[,] quickDirs = {
                { "Шейдеры", "shaderpacks" },
                { "Ресурспаки", "resourcepacks" },
                { "Скриншоты", "screenshots" },
                { "Конфиги", "config" },
                { "Логи", "logs" },
                { "Краши", "crash-reports" }
            };
            for (int i = 0; i < 6; i++)
            {
                string label = quickDirs[i, 0];
                string folder = quickDirs[i, 1];
                int col = i % 3;
                int row = i / 3;
                var b = new TlsButton
                {
                    Text = label,
                    Location = new Point(452 + col * 100, 406 + row * 38),
                    Size = new Size(94, 32),
                    ButtonStyle = TlsButtonStyle.Ghost,
                    CornerRadius = 7,
                    Font = new Font("Segoe UI", 8.3f)
                };
                b.Click += (s, e) => OpenSubFolder(folder);
                p.Controls.Add(b);
            }

            var btnCleanCache = new TlsButton { Text = "Очистить кэш", Location = new Point(452, 488), Size = new Size(144, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.6f) };
            btnCleanCache.Click += (s, e) => CleanCachesAsync();
            p.Controls.Add(btnCleanCache);

            var btnAnalyzeFromTools = new TlsButton { Text = "Анализ краша", Location = new Point(604, 488), Size = new Size(144, 34), ButtonStyle = TlsButtonStyle.Danger, CornerRadius = 7, Font = new Font("Segoe UI", 8.6f, FontStyle.Bold) };
            btnAnalyzeFromTools.Click += (s, e) =>
            {
                SwitchPage(5);
                RunCrashAnalyzer();
            };
            p.Controls.Add(btnAnalyzeFromTools);

            _lblToolsStatus = new Label
            {
                Text = "Готово • двойной клик по моду переключает Вкл/Выкл",
                Location = new Point(452, 534),
                Size = new Size(296, 34),
                BackColor = Color.FromArgb(16, 22, 32),
                ForeColor = Color.FromArgb(148, 164, 182),
                Font = new Font("Segoe UI", 8.0f)
            };
            p.Controls.Add(_lblToolsStatus);

            return p;
        }

        private void OnDrawModItem(object sender, DrawItemEventArgs e)
        {
            if (e.Index < 0 || e.Index >= _lstMods.Items.Count) return;
            var m = _lstMods.Items[e.Index] as ModEntry;
            bool selected = (e.State & DrawItemState.Selected) == DrawItemState.Selected;
            Color bg = selected ? Color.FromArgb(34, 48, 68) : Color.FromArgb(12, 16, 24);
            using (var br = new SolidBrush(bg)) e.Graphics.FillRectangle(br, e.Bounds);

            if (m != null)
            {
                Color tagCol = m.Enabled ? Color.FromArgb(122, 224, 152) : Color.FromArgb(140, 148, 160);
                Color nameCol = m.Enabled ? Color.FromArgb(224, 232, 242) : Color.FromArgb(128, 138, 150);
                using (var brTag = new SolidBrush(tagCol))
                using (var brName = new SolidBrush(nameCol))
                {
                    e.Graphics.DrawString(m.Enabled ? "[ON]" : "[OFF]", e.Font, brTag, e.Bounds.X + 4, e.Bounds.Y + 2);
                    e.Graphics.DrawString(m.FileName, e.Font, brName, e.Bounds.X + 46, e.Bounds.Y + 2);
                }
            }
        }

        private void RefreshToolsData()
        {
            if (_lstMods == null || _lstWorlds == null) return;
            _allMods.Clear();
            try
            {
                string modsDir = Path.Combine(_cfg.Dir, "mods");
                string disDir = Path.Combine(_cfg.Dir, "mods_disabled");
                if (Directory.Exists(modsDir))
                {
                    foreach (string f in Directory.GetFiles(modsDir, "*.jar"))
                    {
                        var fi = new FileInfo(f);
                        _allMods.Add(new ModEntry { FileName = fi.Name, FullPath = fi.FullName, Enabled = true, SizeBytes = fi.Length });
                    }
                }
                if (Directory.Exists(disDir))
                {
                    foreach (string f in Directory.GetFiles(disDir, "*.jar"))
                    {
                        var fi = new FileInfo(f);
                        _allMods.Add(new ModEntry { FileName = fi.Name, FullPath = fi.FullName, Enabled = false, SizeBytes = fi.Length });
                    }
                }
                _allMods.Sort((a, b) => string.Compare(a.FileName, b.FileName, StringComparison.OrdinalIgnoreCase));
            }
            catch { }

            FilterModsList();

            _allWorlds.Clear();
            _lstWorlds.Items.Clear();
            try
            {
                string savesDir = Path.Combine(_cfg.Dir, "saves");
                if (Directory.Exists(savesDir))
                {
                    foreach (string d in Directory.GetDirectories(savesDir))
                    {
                        var di = new DirectoryInfo(d);
                        long sz = 0;
                        try
                        {
                            foreach (string f in Directory.GetFiles(d, "*", SearchOption.AllDirectories))
                                sz += new FileInfo(f).Length;
                        }
                        catch { }
                        var we = new WorldEntry { Name = di.Name, FullPath = di.FullName, LastModified = di.LastWriteTime, SizeBytes = sz };
                        _allWorlds.Add(we);
                        _lstWorlds.Items.Add(we);
                    }
                }
            }
            catch { }
        }

        private void FilterModsList()
        {
            if (_lstMods == null) return;
            string q = (_txtModSearch != null ? _txtModSearch.Text.Trim() : "").ToLowerInvariant();
            _lstMods.BeginUpdate();
            _lstMods.Items.Clear();
            int onCnt = 0, offCnt = 0;
            foreach (var m in _allMods)
            {
                if (m.Enabled) onCnt++; else offCnt++;
                if (string.IsNullOrEmpty(q) || m.FileName.ToLowerInvariant().Contains(q))
                    _lstMods.Items.Add(m);
            }
            _lstMods.EndUpdate();
            if (_lblModsCount != null)
                _lblModsCount.Text = "Активно: " + onCnt + " • Откл: " + offCnt;
        }

        private void ToggleSelectedMod()
        {
            if (_lstMods == null || _lstMods.SelectedItem == null) return;
            var m = _lstMods.SelectedItem as ModEntry;
            if (m == null) return;
            string low = m.FileName.ToLowerInvariant();
            if (m.Enabled && (low.Contains("tls_guard") || low.Contains("neoforge")))
            {
                SetToolsStatus("Системный мод " + m.FileName + " нельзя отключать.");
                return;
            }
            try
            {
                string targetDir = Path.Combine(_cfg.Dir, m.Enabled ? "mods_disabled" : "mods");
                Directory.CreateDirectory(targetDir);
                string dst = Path.Combine(targetDir, m.FileName);
                if (File.Exists(dst)) File.Delete(dst);
                File.Move(m.FullPath, dst);
                string msg = (m.Enabled ? "Отключён мод: " : "Включён мод: ") + m.FileName;
                SetToolsStatus(msg);
                Log("[MODS] " + msg);
                RefreshToolsData();
            }
            catch (Exception ex)
            {
                SetToolsStatus("Ошибка (игра запущена?): " + ex.Message);
            }
        }

        private void BackupSelectedWorld()
        {
            if (_lstWorlds == null || _lstWorlds.SelectedItem == null)
            {
                SetToolsStatus("Выбери мир в списке справа.");
                return;
            }
            var we = _lstWorlds.SelectedItem as WorldEntry;
            if (we == null) return;
            SetToolsStatus("Создание бэкапа «" + we.Name + "»...");
            Task.Run(() =>
            {
                try
                {
                    string backupDir = Path.Combine(_cfg.Dir, "backups");
                    Directory.CreateDirectory(backupDir);
                    string safeName = we.Name.Replace(" ", "_");
                    string zipPath = Path.Combine(backupDir, safeName + "_" + DateTime.Now.ToString("yyyy-MM-dd_HH-mm-ss") + ".zip");
                    ZipFile.CreateFromDirectory(we.FullPath, zipPath, CompressionLevel.Fastest, true);
                    double mb = new FileInfo(zipPath).Length / (1024.0 * 1024.0);
                    string okMsg = string.Format("Бэкап готов: {0} ({1:0.0} МБ)", Path.GetFileName(zipPath), mb);
                    BeginInvoke(new Action(() =>
                    {
                        SetToolsStatus(okMsg);
                        Log("[OK] " + okMsg);
                    }));
                }
                catch (Exception ex)
                {
                    BeginInvoke(new Action(() => SetToolsStatus("Ошибка бэкапа: " + ex.Message)));
                }
            });
        }

        private void CleanCachesAsync()
        {
            SetToolsStatus("Очистка кэша и старых логов...");
            Task.Run(() =>
            {
                long freed = 0;
                int files = 0;
                string[] cacheDirs = { ".cache", "dynamic-data-pack-cache", "dynamic-resource-pack-cache" };
                foreach (string rel in cacheDirs)
                {
                    string full = Path.Combine(_cfg.Dir, rel);
                    if (!Directory.Exists(full)) continue;
                    try
                    {
                        foreach (string f in Directory.GetFiles(full, "*", SearchOption.AllDirectories))
                        {
                            try { freed += new FileInfo(f).Length; File.Delete(f); files++; } catch { }
                        }
                    }
                    catch { }
                }
                string logsDir = Path.Combine(_cfg.Dir, "logs");
                if (Directory.Exists(logsDir))
                {
                    foreach (string f in Directory.GetFiles(logsDir, "*.gz"))
                    {
                        try { freed += new FileInfo(f).Length; File.Delete(f); files++; } catch { }
                    }
                }
                string msg = string.Format("Очищено: {0} файлов ({1:0.0} МБ)", files, freed / (1024.0 * 1024.0));
                BeginInvoke(new Action(() =>
                {
                    SetToolsStatus(msg);
                    Log("[OK] " + msg);
                }));
            });
        }

        private void SetToolsStatus(string msg)
        {
            if (_lblToolsStatus != null) _lblToolsStatus.Text = msg;
        }

        private void OpenSubFolder(string rel)
        {
            try
            {
                string full = string.IsNullOrEmpty(rel) ? _cfg.Dir : Path.Combine(_cfg.Dir, rel);
                Directory.CreateDirectory(full);
                Process.Start("explorer.exe", full);
            }
            catch (Exception ex) { Log("[ERROR] Не удалось открыть папку: " + ex.Message); }
        }

        // ============================================================
        //  PAGE 5: INTERACTIVE TERMINAL
        // ============================================================
        private Panel BuildConsolePage()
        {
            var p = new DoubleBufferedPanel { BackColor = Color.FromArgb(10, 12, 15) };
            p.MouseDown += DragWindow;
            p.Paint += (s, e) =>
            {
                DrawPageHeader(e.Graphics, "ТЕРМИНАЛ ЛАУНЧЕРА", "Live-логи игры, фильтры, диагностика ПК, авто-анализ крашей и команды");
                DrawSectionCard(e.Graphics, new Rectangle(36, 94, 728, 42));
                DrawControlFrame(e.Graphics, _txtTermSearch);
                DrawControlFrame(e.Graphics, _txtTermInput);
            };

            // Telemetry bar (RAM / Game PID / Pack stats)
            _lblTermRam = new Label
            {
                Text = "RAM: расчёт...",
                Location = new Point(50, 106),
                Size = new Size(210, 18),
                BackColor = Color.FromArgb(16, 22, 32),
                ForeColor = Color.FromArgb(132, 224, 162),
                Font = new Font("Consolas", 8.6f, FontStyle.Bold)
            };
            p.Controls.Add(_lblTermRam);

            _lblTermGame = new Label
            {
                Text = "○ Игра не запущена",
                Location = new Point(268, 106),
                Size = new Size(256, 18),
                BackColor = Color.FromArgb(16, 22, 32),
                ForeColor = Color.FromArgb(164, 178, 194),
                Font = new Font("Consolas", 8.6f, FontStyle.Bold)
            };
            p.Controls.Add(_lblTermGame);

            _lblTermPack = new Label
            {
                Text = "Моды: — • Миры: —",
                Location = new Point(532, 106),
                Size = new Size(220, 18),
                TextAlign = ContentAlignment.MiddleRight,
                BackColor = Color.FromArgb(16, 22, 32),
                ForeColor = Color.FromArgb(228, 174, 104),
                Font = new Font("Consolas", 8.4f)
            };
            p.Controls.Add(_lblTermPack);

            // Filter bar + Search
            _btnFilterAll = new TlsButton { Text = "ВСЕ", Location = new Point(36, 146), Size = new Size(64, 28), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 6, Font = new Font("Segoe UI", 8.0f, FontStyle.Bold) };
            _btnFilterAll.Click += (s, e) => SetTermFilter("ALL");
            p.Controls.Add(_btnFilterAll);

            _btnFilterErr = new TlsButton { Text = "ERROR", Location = new Point(106, 146), Size = new Size(68, 28), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 6, Font = new Font("Segoe UI", 8.0f, FontStyle.Bold) };
            _btnFilterErr.Click += (s, e) => SetTermFilter("ERROR");
            p.Controls.Add(_btnFilterErr);

            _btnFilterWarn = new TlsButton { Text = "WARN", Location = new Point(180, 146), Size = new Size(64, 28), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 6, Font = new Font("Segoe UI", 8.0f, FontStyle.Bold) };
            _btnFilterWarn.Click += (s, e) => SetTermFilter("WARN");
            p.Controls.Add(_btnFilterWarn);

            _btnFilterInfo = new TlsButton { Text = "INFO", Location = new Point(250, 146), Size = new Size(60, 28), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 6, Font = new Font("Segoe UI", 8.0f, FontStyle.Bold) };
            _btnFilterInfo.Click += (s, e) => SetTermFilter("INFO");
            p.Controls.Add(_btnFilterInfo);

            _btnLiveLog = new TlsButton { Text = "● LIVE лог", Location = new Point(318, 146), Size = new Size(94, 28), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 6, Font = new Font("Segoe UI", 8.0f, FontStyle.Bold) };
            _btnLiveLog.Click += (s, e) =>
            {
                _liveLogEnabled = !_liveLogEnabled;
                _btnLiveLog.Text = _liveLogEnabled ? "● LIVE лог" : "○ LIVE выкл";
                _btnLiveLog.ButtonStyle = _liveLogEnabled ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost;
                _btnLiveLog.Invalidate();
            };
            p.Controls.Add(_btnLiveLog);

            _txtTermSearch = MakeInput("", 424, 150, 340);
            _txtTermSearch.TextChanged += (s, e) => RebuildTerminalView();
            p.Controls.Add(_txtTermSearch);

            // Color-coded RichTextBox terminal output
            _rtbTerm = new RichTextBox
            {
                Location = new Point(36, 184),
                Size = new Size(728, 326),
                ReadOnly = true,
                ScrollBars = RichTextBoxScrollBars.Vertical,
                BackColor = Color.FromArgb(11, 15, 22),
                ForeColor = Color.FromArgb(182, 196, 212),
                BorderStyle = BorderStyle.FixedSingle,
                Font = new Font("Consolas", 8.7f),
                WordWrap = true,
                DetectUrls = false
            };
            p.Controls.Add(_rtbTerm);

            // Command prompt input
            var lblPrompt = new Label
            {
                Text = "TLS>",
                Location = new Point(36, 523),
                Size = new Size(40, 20),
                BackColor = Color.FromArgb(10, 12, 15),
                ForeColor = Color.FromArgb(228, 174, 104),
                Font = new Font("Consolas", 9.6f, FontStyle.Bold)
            };
            p.Controls.Add(lblPrompt);

            _txtTermInput = MakeInput("", 80, 523, 588);
            _txtTermInput.Font = new Font("Consolas", 9.2f);
            _txtTermInput.KeyDown += OnTermInputKeyDown;
            p.Controls.Add(_txtTermInput);

            var btnExec = new TlsButton { Text = "Выполнить", Location = new Point(676, 517), Size = new Size(88, 30), ButtonStyle = TlsButtonStyle.Amber, CornerRadius = 7, Font = new Font("Segoe UI", 8.4f, FontStyle.Bold) };
            btnExec.Click += (s, e) => ExecuteTerminalCommand(_txtTermInput.Text);
            p.Controls.Add(btnExec);

            // Bottom quick action buttons
            var btnCrash = new TlsButton { Text = "Анализ краша", Location = new Point(36, 558), Size = new Size(124, 34), ButtonStyle = TlsButtonStyle.Danger, CornerRadius = 7, Font = new Font("Segoe UI", 8.5f, FontStyle.Bold) };
            btnCrash.Click += (s, e) => RunCrashAnalyzer();
            p.Controls.Add(btnCrash);

            var btnSysStatus = new TlsButton { Text = "Статус ПК", Location = new Point(168, 558), Size = new Size(96, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.5f) };
            btnSysStatus.Click += (s, e) => ExecuteTerminalCommand("status");
            p.Controls.Add(btnSysStatus);

            var btnKill = new TlsButton { Text = "Убить игру", Location = new Point(272, 558), Size = new Size(100, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.5f) };
            btnKill.Click += (s, e) => ExecuteTerminalCommand("kill");
            p.Controls.Add(btnKill);

            var btnOpenLogs = new TlsButton { Text = "Логи", Location = new Point(380, 558), Size = new Size(76, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.5f) };
            btnOpenLogs.Click += (s, e) => OpenSubFolder("logs");
            p.Controls.Add(btnOpenLogs);

            var btnHelp = new TlsButton { Text = "Команды", Location = new Point(464, 558), Size = new Size(88, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.5f) };
            btnHelp.Click += (s, e) => ExecuteTerminalCommand("help");
            p.Controls.Add(btnHelp);

            var btnCopy = new TlsButton { Text = "Копировать", Location = new Point(560, 558), Size = new Size(100, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.5f) };
            btnCopy.Click += (s, e) => { try { if (!string.IsNullOrEmpty(_rtbTerm.Text)) Clipboard.SetText(_rtbTerm.Text); } catch { } };
            p.Controls.Add(btnCopy);

            var btnClear = new TlsButton { Text = "Очистить", Location = new Point(668, 558), Size = new Size(96, 34), ButtonStyle = TlsButtonStyle.Ghost, CornerRadius = 7, Font = new Font("Segoe UI", 8.5f) };
            btnClear.Click += (s, e) => { _termBuffer.Clear(); _rtbTerm.Clear(); };
            p.Controls.Add(btnClear);

            // Start live telemetry & latest.log tail timer
            _termTimer = new Timer { Interval = 1000 };
            _termTimer.Tick += (s, e) => OnTerminalTimerTick();
            _termTimer.Start();

            AppendTerminalLine("[TLS] Терминал готов. Введите 'help' для списка команд или 'crash' для анализа вылетов.", false);
            return p;
        }

        private void OnTermInputKeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                ExecuteTerminalCommand(_txtTermInput.Text);
            }
            else if (e.KeyCode == Keys.Up && _cmdHistory.Count > 0)
            {
                e.SuppressKeyPress = true;
                if (_cmdHistoryIdx < 0) _cmdHistoryIdx = _cmdHistory.Count - 1;
                else if (_cmdHistoryIdx > 0) _cmdHistoryIdx--;
                _txtTermInput.Text = _cmdHistory[_cmdHistoryIdx];
                _txtTermInput.SelectionStart = _txtTermInput.Text.Length;
            }
            else if (e.KeyCode == Keys.Down && _cmdHistory.Count > 0)
            {
                e.SuppressKeyPress = true;
                if (_cmdHistoryIdx >= 0 && _cmdHistoryIdx < _cmdHistory.Count - 1)
                {
                    _cmdHistoryIdx++;
                    _txtTermInput.Text = _cmdHistory[_cmdHistoryIdx];
                }
                else
                {
                    _cmdHistoryIdx = -1;
                    _txtTermInput.Text = "";
                }
                _txtTermInput.SelectionStart = _txtTermInput.Text.Length;
            }
        }

        private void SetTermFilter(string mode)
        {
            _termFilter = mode;
            _btnFilterAll.ButtonStyle = mode == "ALL" ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost;
            _btnFilterErr.ButtonStyle = mode == "ERROR" ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost;
            _btnFilterWarn.ButtonStyle = mode == "WARN" ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost;
            _btnFilterInfo.ButtonStyle = mode == "INFO" ? TlsButtonStyle.Amber : TlsButtonStyle.Ghost;
            _btnFilterAll.Invalidate();
            _btnFilterErr.Invalidate();
            _btnFilterWarn.Invalidate();
            _btnFilterInfo.Invalidate();
            RebuildTerminalView();
        }

        private bool MatchesTermFilter(string line)
        {
            if (string.IsNullOrEmpty(line)) return false;
            string q = (_txtTermSearch != null ? _txtTermSearch.Text.Trim() : "");
            if (!string.IsNullOrEmpty(q) && line.IndexOf(q, StringComparison.OrdinalIgnoreCase) < 0)
                return false;

            if (_termFilter == "ALL") return true;
            if (_termFilter == "ERROR")
                return line.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0
                    || line.IndexOf("FATAL", StringComparison.OrdinalIgnoreCase) >= 0
                    || line.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0
                    || line.IndexOf("Caused by", StringComparison.OrdinalIgnoreCase) >= 0
                    || line.IndexOf("ЗАБЛОКИРОВАН", StringComparison.OrdinalIgnoreCase) >= 0;
            if (_termFilter == "WARN")
                return line.IndexOf("WARN", StringComparison.OrdinalIgnoreCase) >= 0;
            if (_termFilter == "INFO")
                return line.IndexOf("INFO", StringComparison.OrdinalIgnoreCase) >= 0
                    || line.StartsWith("[TLS]")
                    || line.StartsWith("[OK]")
                    || line.StartsWith("> ");
            return true;
        }

        private Color GetTerminalLineColor(string line)
        {
            if (line.IndexOf("ERROR", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("FATAL", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("Exception", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("Caused by", StringComparison.OrdinalIgnoreCase) >= 0
                || line.IndexOf("ЗАБЛОКИРОВАН", StringComparison.OrdinalIgnoreCase) >= 0)
                return Color.FromArgb(245, 118, 112);
            if (line.IndexOf("WARN", StringComparison.OrdinalIgnoreCase) >= 0)
                return Color.FromArgb(240, 186, 98);
            if (line.StartsWith("> ") || line.StartsWith("[TLS]") || line.StartsWith("[CMD]"))
                return Color.FromArgb(118, 208, 245);
            if (line.StartsWith("[OK]") || line.IndexOf("[OK]", StringComparison.Ordinal) >= 0)
                return Color.FromArgb(128, 226, 156);
            return Color.FromArgb(182, 196, 212);
        }

        private void AppendTerminalLine(string line, bool fromLiveLog)
        {
            if (InvokeRequired) { BeginInvoke(new Action<string, bool>(AppendTerminalLine), line, fromLiveLog); return; }
            _termBuffer.Add(line);
            if (_termBuffer.Count > 1500)
                _termBuffer.RemoveRange(0, _termBuffer.Count - 1200);

            if (_rtbTerm == null || !MatchesTermFilter(line)) return;
            _rtbTerm.SelectionStart = _rtbTerm.TextLength;
            _rtbTerm.SelectionLength = 0;
            _rtbTerm.SelectionColor = GetTerminalLineColor(line);
            _rtbTerm.AppendText(line + Environment.NewLine);
            _rtbTerm.SelectionColor = _rtbTerm.ForeColor;
            _rtbTerm.ScrollToCaret();
        }

        private void RebuildTerminalView()
        {
            if (_rtbTerm == null) return;
            _rtbTerm.Clear();
            int start = Math.Max(0, _termBuffer.Count - 400);
            for (int i = start; i < _termBuffer.Count; i++)
            {
                string line = _termBuffer[i];
                if (!MatchesTermFilter(line)) continue;
                _rtbTerm.SelectionStart = _rtbTerm.TextLength;
                _rtbTerm.SelectionLength = 0;
                _rtbTerm.SelectionColor = GetTerminalLineColor(line);
                _rtbTerm.AppendText(line + Environment.NewLine);
            }
            _rtbTerm.ScrollToCaret();
        }

        private void OnTerminalTimerTick()
        {
            // 1. Update telemetry if Terminal page is active
            if (_activePage == 5)
            {
                try
                {
                    var mem = new MEMORYSTATUSEX_TERM { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX_TERM)) };
                    if (GlobalMemoryStatusEx(ref mem))
                    {
                        double totalGb = mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0);
                        double availGb = mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0);
                        _lblTermRam.Text = string.Format("RAM: {0}% ({1:0.1}/{2:0.0} ГБ своб.)", mem.dwMemoryLoad, availGb, totalGb);
                        _lblTermRam.ForeColor = mem.dwMemoryLoad > 85 ? Color.FromArgb(245, 118, 112) : Color.FromArgb(132, 224, 162);
                    }
                }
                catch { }

                try
                {
                    Process mc = FindMinecraftProcess();
                    if (mc != null)
                    {
                        double mb = mc.WorkingSet64 / (1024.0 * 1024.0);
                        _lblTermGame.Text = string.Format("● Игра работает (PID {0}, {1:0.0} ГБ)", mc.Id, mb / 1024.0);
                        _lblTermGame.ForeColor = Color.FromArgb(132, 224, 162);
                    }
                    else
                    {
                        _lblTermGame.Text = "○ Игра не запущена";
                        _lblTermGame.ForeColor = Color.FromArgb(148, 164, 182);
                    }
                }
                catch { }

                try
                {
                    string modsDir = Path.Combine(_cfg.Dir, "mods");
                    string savesDir = Path.Combine(_cfg.Dir, "saves");
                    int mods = Directory.Exists(modsDir) ? Directory.GetFiles(modsDir, "*.jar").Length : 0;
                    int saves = Directory.Exists(savesDir) ? Directory.GetDirectories(savesDir).Length : 0;
                    _lblTermPack.Text = "Модов: " + mods + " • Миров: " + saves;
                }
                catch { }
            }

            // 2. Live tail logs/latest.log
            if (_liveLogEnabled)
            {
                PollLiveLatestLog();
            }
        }

        private void PollLiveLatestLog()
        {
            try
            {
                string logPath = Path.Combine(_cfg.Dir, "logs", "latest.log");
                if (!File.Exists(logPath)) return;
                var fi = new FileInfo(logPath);
                if (_liveLogPath != logPath || fi.Length < _liveLogOffset)
                {
                    _liveLogPath = logPath;
                    // Start from last 4 KB on first attach so we don't freeze UI with huge logs
                    _liveLogOffset = Math.Max(0, fi.Length - 4096);
                }
                if (fi.Length == _liveLogOffset) return;

                using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                {
                    fs.Seek(_liveLogOffset, SeekOrigin.Begin);
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        int count = 0;
                        string line;
                        while ((line = sr.ReadLine()) != null && count < 60)
                        {
                            AppendTerminalLine(line, true);
                            count++;
                        }
                        _liveLogOffset = fs.Position;
                    }
                }
            }
            catch { }
        }

        private Process FindMinecraftProcess()
        {
            try
            {
                foreach (var name in new[] { "javaw", "java" })
                {
                    foreach (var proc in Process.GetProcessesByName(name))
                    {
                        try
                        {
                            if (proc.WorkingSet64 > 250L * 1024 * 1024)
                                return proc;
                        }
                        catch { }
                    }
                }
            }
            catch { }
            return null;
        }

        private void ExecuteTerminalCommand(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return;
            string cmd = raw.Trim();
            _txtTermInput.Clear();
            _cmdHistory.Add(cmd);
            _cmdHistoryIdx = -1;
            AppendTerminalLine("> " + cmd, false);

            string[] parts = cmd.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            string op = parts[0].ToLowerInvariant();
            string arg = parts.Length > 1 ? cmd.Substring(parts[0].Length).Trim() : "";

            switch (op)
            {
                case "help":
                case "?":
                    AppendTerminalLine("[TLS] Доступные команды терминала:", false);
                    AppendTerminalLine("  status              — состояние ПК, RAM, Java 21, модов и миров", false);
                    AppendTerminalLine("  crash               — авто-анализ последнего краша и latest.log", false);
                    AppendTerminalLine("  mods [поиск]        — список активных/отключённых модов", false);
                    AppendTerminalLine("  mod on/off <имя>    — включить или отключить мод", false);
                    AppendTerminalLine("  saves               — список миров и их размер", false);
                    AppendTerminalLine("  backup <мир>        — создать .zip бэкап мира", false);
                    AppendTerminalLine("  shaders / packs     — список шейдерпаков и ресурспаков", false);
                    AppendTerminalLine("  tail [N]            — показать последние N строк latest.log", false);
                    AppendTerminalLine("  clean               — очистить кэш и старые архивы логов", false);
                    AppendTerminalLine("  open <папка>        — открыть dir/mods/logs/saves/shaders/config/crash", false);
                    AppendTerminalLine("  kill                — принудительно закрыть процесс игры", false);
                    AppendTerminalLine("  play / launch       — запустить игру", false);
                    AppendTerminalLine("  clear / cls         — очистить экран терминала", false);
                    break;

                case "clear":
                case "cls":
                    _termBuffer.Clear();
                    _rtbTerm.Clear();
                    break;

                case "status":
                    PrintSystemStatus();
                    break;

                case "crash":
                    RunCrashAnalyzer();
                    break;

                case "mods":
                    RefreshToolsData();
                    int shown = 0;
                    foreach (var m in _allMods)
                    {
                        if (!string.IsNullOrEmpty(arg) && m.FileName.IndexOf(arg, StringComparison.OrdinalIgnoreCase) < 0) continue;
                        AppendTerminalLine("  " + m.ToString(), false);
                        shown++;
                        if (shown >= 40) { AppendTerminalLine("  ... (уточните фильтр: mods <текст>)", false); break; }
                    }
                    AppendTerminalLine("[OK] Всего найдено модов: " + _allMods.Count, false);
                    break;

                case "mod":
                    if (parts.Length < 3)
                    {
                        AppendTerminalLine("[WARN] Использование: mod on <часть_имени> или mod off <часть_имени>", false);
                        break;
                    }
                    bool wantOn = parts[1].Equals("on", StringComparison.OrdinalIgnoreCase) || parts[1].Equals("enable", StringComparison.OrdinalIgnoreCase);
                    string query = cmd.Substring(cmd.IndexOf(parts[2], StringComparison.OrdinalIgnoreCase)).Trim();
                    RefreshToolsData();
                    var target = _allMods.FirstOrDefault(x => x.FileName.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0 && x.Enabled != wantOn);
                    if (target == null)
                    {
                        AppendTerminalLine("[WARN] Подходящий мод не найден: " + query, false);
                    }
                    else
                    {
                        try
                        {
                            string dstDir = Path.Combine(_cfg.Dir, wantOn ? "mods" : "mods_disabled");
                            Directory.CreateDirectory(dstDir);
                            string dst = Path.Combine(dstDir, target.FileName);
                            if (File.Exists(dst)) File.Delete(dst);
                            File.Move(target.FullPath, dst);
                            AppendTerminalLine("[OK] " + (wantOn ? "Включён: " : "Отключён: ") + target.FileName, false);
                            RefreshToolsData();
                        }
                        catch (Exception ex) { AppendTerminalLine("[ERROR] " + ex.Message, false); }
                    }
                    break;

                case "saves":
                    RefreshToolsData();
                    if (_allWorlds.Count == 0) AppendTerminalLine("[WARN] Миров в saves/ не найдено.", false);
                    foreach (var w in _allWorlds) AppendTerminalLine("  " + w.ToString(), false);
                    break;

                case "backup":
                    RefreshToolsData();
                    var bw = _allWorlds.FirstOrDefault(w => w.Name.IndexOf(arg, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (bw == null) { AppendTerminalLine("[WARN] Мир не найден: " + arg + " (см. saves)", false); break; }
                    _lstWorlds.SelectedItem = bw;
                    BackupSelectedWorld();
                    AppendTerminalLine("[TLS] Запущен фоновый бэкап мира: " + bw.Name, false);
                    break;

                case "shaders":
                    ListDirectoryEntries("shaderpacks", "Шейдерпаки");
                    break;

                case "packs":
                    ListDirectoryEntries("resourcepacks", "Ресурспаки");
                    break;

                case "tail":
                    int n = 30;
                    if (parts.Length > 1) int.TryParse(parts[1], out n);
                    n = Math.Max(5, Math.Min(200, n));
                    PrintLatestLogTail(n);
                    break;

                case "clean":
                    CleanCachesAsync();
                    AppendTerminalLine("[TLS] Очистка кэша запущена...", false);
                    break;

                case "open":
                    string map = arg.ToLowerInvariant();
                    if (map == "dir" || map == "") OpenSubFolder("");
                    else if (map == "shaders") OpenSubFolder("shaderpacks");
                    else if (map == "crash") OpenSubFolder("crash-reports");
                    else OpenSubFolder(map);
                    AppendTerminalLine("[OK] Открыта папка: " + (string.IsNullOrEmpty(map) ? _cfg.Dir : map), false);
                    break;

                case "kill":
                    var mc = FindMinecraftProcess();
                    if (mc == null) AppendTerminalLine("[WARN] Запущенный процесс игры не найден.", false);
                    else
                    {
                        try { mc.Kill(); AppendTerminalLine("[OK] Процесс игры (PID " + mc.Id + ") принудительно завершён.", false); }
                        catch (Exception ex) { AppendTerminalLine("[ERROR] Не удалось завершить: " + ex.Message, false); }
                    }
                    break;

                case "play":
                case "launch":
                    AppendTerminalLine("[TLS] Запуск игры...", false);
                    if (_btnMain != null && _btnMain.Enabled) OnMainButtonClick(this, EventArgs.Empty);
                    break;

                default:
                    AppendTerminalLine("[WARN] Неизвестная команда: '" + op + "'. Введите 'help' для справки.", false);
                    break;
            }
        }

        private void PrintSystemStatus()
        {
            AppendTerminalLine("[TLS] ===== СВОДКА СИСТЕМЫ И СБОРКИ =====", false);
            try
            {
                var mem = new MEMORYSTATUSEX_TERM { dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX_TERM)) };
                if (GlobalMemoryStatusEx(ref mem))
                {
                    AppendTerminalLine(string.Format("  ОЗУ ПК: {0:0.1} ГБ всего | {1:0.1} ГБ свободно ({2}% занято)",
                        mem.ullTotalPhys / (1024.0 * 1024.0 * 1024.0),
                        mem.ullAvailPhys / (1024.0 * 1024.0 * 1024.0),
                        mem.dwMemoryLoad), false);
                }
            }
            catch { }
            AppendTerminalLine("  Выделено игре: " + _cfg.RamGb + " ГБ | Пресет: " + PerformancePresets.GetShortLabel(_cfg.PerfPreset), false);
            AppendTerminalLine("  Папка сборки: " + _cfg.Dir, false);
            string javaPath = ModpackEngine.FindBundledJavaExe(_cfg.Dir);
            AppendTerminalLine("  Java 21: " + (string.IsNullOrEmpty(javaPath) ? "НЕ НАЙДЕНА" : javaPath), false);
            RefreshToolsData();
            int enabledMods = _allMods.Count(m => m.Enabled);
            int disabledMods = _allMods.Count - enabledMods;
            AppendTerminalLine(string.Format("  Моды: {0} активных / {1} отключённых | Миров: {2}", enabledMods, disabledMods, _allWorlds.Count), false);
            AppendTerminalLine("  Профиль: " + _cfg.Nick + " (" + _cfg.AuthType + ") | Лицензия: " + (_licenseValid ? "Активна" : _licenseMessage), false);
        }

        private void ListDirectoryEntries(string rel, string title)
        {
            string full = Path.Combine(_cfg.Dir, rel);
            if (!Directory.Exists(full)) { AppendTerminalLine("[WARN] Папка не найдена: " + rel, false); return; }
            var entries = Directory.GetFileSystemEntries(full);
            AppendTerminalLine("[TLS] " + title + " (" + entries.Length + "):", false);
            foreach (var e in entries.Take(30))
                AppendTerminalLine("  • " + Path.GetFileName(e), false);
        }

        private void PrintLatestLogTail(int count)
        {
            string logPath = Path.Combine(_cfg.Dir, "logs", "latest.log");
            if (!File.Exists(logPath)) { AppendTerminalLine("[WARN] logs/latest.log не найден.", false); return; }
            try
            {
                var lines = new List<string>();
                using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                using (var sr = new StreamReader(fs, Encoding.UTF8))
                {
                    string l;
                    while ((l = sr.ReadLine()) != null) lines.Add(l);
                }
                int start = Math.Max(0, lines.Count - count);
                for (int i = start; i < lines.Count; i++) AppendTerminalLine(lines[i], true);
            }
            catch (Exception ex) { AppendTerminalLine("[ERROR] Не удалось прочитать latest.log: " + ex.Message, false); }
        }

        private void RunCrashAnalyzer()
        {
            AppendTerminalLine("[TLS] ===== АВТО-АНАЛИЗ КРАШЕЙ И ОШИБОК =====", false);
            bool foundIssue = false;

            // 1. Check latest.log tail for TLS Guard / fatal errors
            string logPath = Path.Combine(_cfg.Dir, "logs", "latest.log");
            if (File.Exists(logPath))
            {
                try
                {
                    var lines = new List<string>();
                    using (var fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                    using (var sr = new StreamReader(fs, Encoding.UTF8))
                    {
                        string l;
                        while ((l = sr.ReadLine()) != null) lines.Add(l);
                    }
                    string tailText = string.Join("\n", lines.Skip(Math.Max(0, lines.Count - 120)));
                    if (tailText.Contains("TLS Guard") && tailText.Contains("ЗАБЛОКИРОВАН"))
                    {
                        AppendTerminalLine("[ERROR] Причина в latest.log: TLS Guard заблокировал запуск (истёк токен запуска).", false);
                        AppendTerminalLine("[OK] Совет: запускайте игру через кнопку «ИГРАТЬ» в этом лаунчере.", false);
                        foundIssue = true;
                    }
                    if (tailText.Contains("OutOfMemoryError"))
                    {
                        AppendTerminalLine("[ERROR] Причина: OutOfMemoryError — игре не хватило оперативной памяти!", false);
                        AppendTerminalLine("[OK] Совет: увеличьте выделение ОЗУ во вкладке «Настройки» (рекомендуется 6–10 ГБ).", false);
                        foundIssue = true;
                    }
                    if (tailText.Contains("MixinApplyError") || tailText.Contains("MixinTransformerError"))
                    {
                        AppendTerminalLine("[ERROR] Причина: конфликт Mixin между модами!", false);
                        foundIssue = true;
                    }
                    var errLines = lines.Where(l => l.Contains("/ERROR]") || l.Contains("Caused by:") || l.Contains("Exception:")).ToList();
                    if (errLines.Count > 0)
                    {
                        AppendTerminalLine("[WARN] Последние ошибки из latest.log (" + errLines.Count + " всего):", false);
                        foreach (var el in errLines.Skip(Math.Max(0, errLines.Count - 6)))
                            AppendTerminalLine("  " + el, false);
                    }
                }
                catch { }
            }

            // 2. Check newest crash report
            string crashDir = Path.Combine(_cfg.Dir, "crash-reports");
            if (Directory.Exists(crashDir))
            {
                var newest = Directory.GetFiles(crashDir, "*.txt")
                    .Select(f => new FileInfo(f))
                    .OrderByDescending(fi => fi.LastWriteTime)
                    .FirstOrDefault();
                if (newest != null)
                {
                    AppendTerminalLine("[TLS] Последний краш-репорт: " + newest.Name + " (" + newest.LastWriteTime.ToString("dd.MM.yyyy HH:mm") + ")", false);
                    try
                    {
                        string[] clines = File.ReadAllLines(newest.FullName);
                        foreach (var l in clines)
                        {
                            if (l.StartsWith("Description:") || l.Contains("Exception") || l.Contains("Caused by:") || l.StartsWith("\tat com.") || l.StartsWith("\tat net."))
                            {
                                AppendTerminalLine("  " + l.Trim(), false);
                                foundIssue = true;
                                if (l.StartsWith("\tat ")) break;
                            }
                        }
                    }
                    catch { }
                }
            }

            if (!foundIssue)
                AppendTerminalLine("[OK] Критических крашей в latest.log и crash-reports не обнаружено.", false);
        }
    }
}
