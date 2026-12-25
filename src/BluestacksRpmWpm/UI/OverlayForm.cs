using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace BluestacksRpmWpm;

public sealed class OverlayForm : Form
{
    private const int WsExTransparent = 0x20;
    private const int WsExLayered = 0x80000;
    private const int WsExToolWindow = 0x80;
    private const byte AcSrcOver = 0x00;
    private const byte AcSrcAlpha = 0x01;
    private const int UlwAlpha = 0x02;

    [StructLayout(LayoutKind.Sequential)]
    private struct Rect { public int Left, Top, Right, Bottom; }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointApi { public int X, Y; }

    [StructLayout(LayoutKind.Sequential)]
    private struct SizeApi { public int Width, Height; }

    [StructLayout(LayoutKind.Sequential, Pack = 1)]
    private struct BlendFunction
    {
        public byte BlendOp;
        public byte BlendFlags;
        public byte SourceConstantAlpha;
        public byte AlphaFormat;
    }

    private delegate bool EnumWinProc(IntPtr hWnd, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumWindows(EnumWinProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern bool EnumChildWindows(IntPtr hWndParent, EnumWinProc lpEnumFunc, IntPtr lParam);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern bool GetWindowRect(IntPtr hWnd, out Rect lpRect);

    [DllImport("user32.dll")]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool UpdateLayeredWindow(
        IntPtr hwnd, IntPtr hdcDst, ref PointApi pptDst, ref SizeApi psize,
        IntPtr hdcSrc, ref PointApi pptSrc, int crKey, ref BlendFunction pblend, int dwFlags);

    [DllImport("user32.dll")]
    private static extern IntPtr GetDC(IntPtr hWnd);

    [DllImport("user32.dll")]
    private static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateCompatibleDC(IntPtr hDC);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteDC(IntPtr hdc);

    [DllImport("gdi32.dll")]
    private static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

    [StructLayout(LayoutKind.Sequential)]
    private struct BitmapInfoHeader
    {
        public int biSize;
        public int biWidth;
        public int biHeight;
        public short biPlanes;
        public short biBitCount;
        public int biCompression;
        public int biSizeImage;
        public int biXPelsPerMeter;
        public int biYPelsPerMeter;
        public int biClrUsed;
        public int biClrImportant;
    }

    [DllImport("gdi32.dll")]
    private static extern IntPtr CreateDIBSection(IntPtr hdc, ref BitmapInfoHeader pbmi, uint iUsage, out IntPtr ppvBits, IntPtr hSection, uint dwOffset);

    [DllImport("kernel32.dll")]
    private static extern void RtlZeroMemory(IntPtr dst, UIntPtr length);

    [DllImport("gdi32.dll")]
    private static extern bool DeleteObject(IntPtr hObject);

    [DllImport("user32.dll")]
    private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

    private static readonly IntPtr HwndTopMost = new(-1);
    private const uint SwpNoSize = 0x0001;
    private const uint SwpNoMove = 0x0002;
    private const uint SwpNoActivate = 0x0010;
    private const uint SwpShowWindow = 0x0040;
    private const uint SwpAsyncWindowPos = 0x4000;

    private readonly EspConfig _cfg;
    private IntPtr _hwnd = IntPtr.Zero;
    private IntPtr _targetHwnd = IntPtr.Zero;
    private IntPtr _memDc = IntPtr.Zero;
    private IntPtr _dib = IntPtr.Zero;
    private IntPtr _oldDib = IntPtr.Zero;
    private IntPtr _dibBits = IntPtr.Zero;
    private int _bmpW, _bmpH;
    private readonly Font _font = new("Segoe UI", 9f, FontStyle.Bold);
    private readonly Font _smallFont = new("Segoe UI", 8f, FontStyle.Bold);
    private readonly Pen _penWhite = new(Color.White, 1.2f);
    private readonly Pen _penRed = new(Color.Red, 1.2f);
    private readonly Pen _penBlue = new(Color.DeepSkyBlue, 1.0f);
    private readonly Pen _penLineWhite = new(Color.White, 1.0f);
    private readonly SolidBrush _hpGreen = new(Color.LimeGreen);
    private readonly SolidBrush _hpGold = new(Color.Gold);
    private readonly SolidBrush _hpRed = new(Color.Red);

    public OverlayForm(EspConfig cfg)
    {
        _cfg = cfg;
        FormBorderStyle = FormBorderStyle.None;
        TopMost = true;
        ShowInTaskbar = false;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        _hwnd = Handle;
    }

    protected override CreateParams CreateParams
    {
        get
        {
            CreateParams cp = base.CreateParams;
            cp.ExStyle |= WsExLayered | WsExTransparent | WsExToolWindow;
            return cp;
        }
    }

    private static IntPtr FindEmulatorWindow()
    {
        var procs = System.Diagnostics.Process.GetProcessesByName("HD-Player");
        if (procs.Length == 0) procs = System.Diagnostics.Process.GetProcessesByName("MEmu");
        if (procs.Length == 0) procs = System.Diagnostics.Process.GetProcessesByName("dnplayer");
        if (procs.Length == 0) return IntPtr.Zero;

        uint targetPid = (uint)procs[0].Id;
        IntPtr bestTop = IntPtr.Zero;
        IntPtr bestChild = IntPtr.Zero;
        long bestTopArea = 0;
        long bestChildArea = 0;

        EnumWindows((hwnd, _) =>
        {
            GetWindowThreadProcessId(hwnd, out uint pid);
            if (pid == targetPid && IsWindowVisible(hwnd) && GetWindowRect(hwnd, out Rect r))
            {
                long area = (long)(r.Right - r.Left) * (r.Bottom - r.Top);
                if (area > bestTopArea) { bestTopArea = area; bestTop = hwnd; }

                EnumChildWindows(hwnd, (child, _) =>
                {
                    if (IsWindowVisible(child) && GetWindowRect(child, out Rect cr))
                    {
                        long carea = (long)(cr.Right - cr.Left) * (cr.Bottom - cr.Top);
                        if (carea > bestChildArea && carea > 50000) { bestChildArea = carea; bestChild = child; }
                    }
                    return true;
                }, IntPtr.Zero);
            }
            return true;
        }, IntPtr.Zero);

        return bestChild != IntPtr.Zero ? bestChild : bestTop;
    }

    public void SyncToEmulator()
    {
        if (_targetHwnd == IntPtr.Zero || !IsWindow(_targetHwnd) || !IsWindowVisible(_targetHwnd))
            _targetHwnd = FindEmulatorWindow();

        if (_hwnd == IntPtr.Zero || _targetHwnd == IntPtr.Zero || !GetWindowRect(_targetHwnd, out Rect r))
            return;

        int w = Math.Max(1, r.Right - r.Left);
        int h = Math.Max(1, r.Bottom - r.Top);
        if (_bmpW != w || _bmpH != h)
        {
            if (InvokeRequired)
                BeginInvoke(new Action(() => SetBounds(r.Left, r.Top, w, h)));
            else
                SetBounds(r.Left, r.Top, w, h);
        }
        SetWindowPos(_hwnd, HwndTopMost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate | SwpShowWindow | SwpAsyncWindowPos);

        if (_dib == IntPtr.Zero || _bmpW != w || _bmpH != h)
        {
            ReleaseDib();
            IntPtr sdc = GetDC(IntPtr.Zero);
            _memDc = CreateCompatibleDC(sdc);
            var bih = new BitmapInfoHeader
            {
                biSize = Marshal.SizeOf<BitmapInfoHeader>(),
                biWidth = w,
                biHeight = -h,
                biPlanes = 1,
                biBitCount = 32,
                biCompression = 0
            };
            _dib = CreateDIBSection(_memDc, ref bih, 0, out _dibBits, IntPtr.Zero, 0);
            _oldDib = SelectObject(_memDc, _dib);
            ReleaseDC(IntPtr.Zero, sdc);
            _bmpW = w;
            _bmpH = h;
        }

        if (_dibBits != IntPtr.Zero)
            RtlZeroMemory(_dibBits, (UIntPtr)(w * h * 4));

        if (_cfg.MasterEsp && EspData.InMatch && !EspData.LocalIsDead && _memDc != IntPtr.Zero)
        {
            try
            {
                using var g = Graphics.FromHdc(_memDc);
                g.SmoothingMode = SmoothingMode.None;
                g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
                DrawEsp(g, w, h);
            }
            catch
            {
            }
        }

        IntPtr screenDc = GetDC(IntPtr.Zero);
        try
        {
            var size = new SizeApi { Width = w, Height = h };
            var srcPt = new PointApi { X = 0, Y = 0 };
            var dstPt = new PointApi { X = r.Left, Y = r.Top };
            var blend = new BlendFunction
            {
                BlendOp = AcSrcOver,
                BlendFlags = 0,
                SourceConstantAlpha = 255,
                AlphaFormat = AcSrcAlpha
            };
            UpdateLayeredWindow(_hwnd, screenDc, ref dstPt, ref size, _memDc, ref srcPt, 0, ref blend, UlwAlpha);
        }
        finally
        {
            ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    private void ReleaseDib()
    {
        if (_memDc != IntPtr.Zero)
        {
            if (_oldDib != IntPtr.Zero) SelectObject(_memDc, _oldDib);
            if (_dib != IntPtr.Zero) DeleteObject(_dib);
            DeleteDC(_memDc);
        }
        _memDc = IntPtr.Zero;
        _dib = IntPtr.Zero;
        _oldDib = IntPtr.Zero;
        _dibBits = IntPtr.Zero;
    }

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        ReleaseDib();
        base.OnFormClosed(e);
    }

    private int _cachedAlive, _cachedKnocked, _cachedReal, _cachedBots, _cachedFemales;
    private int _lastStatsTick;
    private static readonly StringFormat TypoFormat = new(StringFormat.GenericTypographic)
    {
        FormatFlags = StringFormatFlags.MeasureTrailingSpaces | StringFormatFlags.NoWrap
    };

    private static Color HSVtoRGB(float h, float s, float v, int alpha = 255)
    {
        h -= (float)Math.Floor(h);
        int i = (int)(h * 6f);
        float f = h * 6f - i;
        float p = v * (1f - s);
        float q = v * (1f - f * s);
        float t = v * (1f - (1f - f) * s);
        float r, g, b;
        switch (i % 6)
        {
            case 0: r = v; g = t; b = p; break;
            case 1: r = q; g = v; b = p; break;
            case 2: r = p; g = v; b = t; break;
            case 3: r = p; g = q; b = v; break;
            case 4: r = t; g = p; b = v; break;
            default: r = v; g = p; b = q; break;
        }
        return Color.FromArgb(alpha, (int)(r * 255), (int)(g * 255), (int)(b * 255));
    }

    private static Color LerpColor(Color a, Color b, float t)
    {
        t = Math.Max(0f, Math.Min(1f, t));
        return Color.FromArgb(
            (int)(a.A + (b.A - a.A) * t),
            (int)(a.R + (b.R - a.R) * t),
            (int)(a.G + (b.G - a.G) * t),
            (int)(a.B + (b.B - a.B) * t));
    }

    private static Color HealthGradientColor(float pct, bool forceRed)
    {
        if (forceRed) return Color.Red;
        return pct > 0.5f
            ? LerpColor(Color.Lime, Color.Yellow, (1f - pct) * 2f)
            : LerpColor(Color.Yellow, Color.Red, (0.5f - pct) * 2f);
    }

    private static Color HealthTextColor(float pct, bool forceRed, int alpha = 220)
    {
        if (forceRed) return Color.FromArgb(255, 255, 60, 60);
        if (pct <= 0.25f) return Color.FromArgb(alpha, 255, 60, 60);
        if (pct <= 0.5f) return Color.FromArgb(alpha, 255, 215, 0);
        return Color.FromArgb(alpha, 255, 255, 255);
    }

    private static void DrawTextOutlined(Graphics g, Font font, PointF pos, Color color, string text)
    {
        float x = (float)Math.Round(pos.X);
        float y = (float)Math.Round(pos.Y);
        using var outline = new SolidBrush(Color.FromArgb(180, 0, 0, 0));
        using var main = new SolidBrush(color);
        g.DrawString(text, font, outline, x - 1f, y, TypoFormat);
        g.DrawString(text, font, outline, x + 1f, y, TypoFormat);
        g.DrawString(text, font, outline, x, y - 1f, TypoFormat);
        g.DrawString(text, font, outline, x, y + 1f, TypoFormat);
        g.DrawString(text, font, main, x, y, TypoFormat);
    }

    private static void DrawTextOutlined8Way(Graphics g, Font font, PointF pos, Color color, string text, int outlineAlpha = 255)
    {
        float x = (float)Math.Round(pos.X);
        float y = (float)Math.Round(pos.Y);
        using var outline = new SolidBrush(Color.FromArgb(outlineAlpha, 0, 0, 0));
        using var main = new SolidBrush(color);
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dy = -1; dy <= 1; dy++)
            {
                if (dx != 0 || dy != 0)
                    g.DrawString(text, font, outline, x + dx, y + dy, TypoFormat);
            }
        }
        g.DrawString(text, font, main, x, y, TypoFormat);
    }

    private static Color GetLevelColor(uint level)
    {
        if (level <= 10) return Color.FromArgb(15, 200, 210);
        if (level <= 20) return Color.FromArgb(100, 200, 50);
        if (level <= 30) return Color.FromArgb(240, 180, 20);
        if (level <= 40) return Color.FromArgb(230, 140, 20);
        if (level <= 50) return Color.FromArgb(230, 90, 20);
        if (level <= 60) return Color.FromArgb(210, 70, 30);
        if (level <= 70) return Color.FromArgb(220, 30, 30);
        if (level <= 80) return Color.FromArgb(180, 20, 20);
        if (level <= 90) return Color.FromArgb(140, 10, 10);
        return Color.FromArgb(100, 0, 0);
    }

    private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
    {
        var path = new GraphicsPath();
        float d = radius * 2f;
        path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
        path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
        path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
        path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
        path.CloseFigure();
        return path;
    }

    private static void DrawGlowLine(Graphics g, PointF start, PointF end, Color color, float thickness, float glowRadius, float feather)
    {
        int glowLayers = feather > 0.1f ? (int)(glowRadius / feather) : 0;
        if (glowLayers > 4) glowLayers = 4;

        for (int i = glowLayers; i > 0; i--)
        {
            float scale = (float)i / glowLayers;
            int alpha = Math.Max(1, Math.Min(255, (int)(color.A * scale * 0.15f)));
            using var gp = new Pen(Color.FromArgb(alpha, color.R, color.G, color.B), thickness + i * feather);
            g.DrawLine(gp, start, end);
        }

        using var mp = new Pen(color, thickness);
        g.DrawLine(mp, start, end);
    }

    private static void DrawGlowLineGradient(Graphics g, PointF start, PointF end, float thickness, float glowRadius, float feather, float timeSec)
    {
        const int segments = 24;
        float dx = (end.X - start.X) / segments;
        float dy = (end.Y - start.Y) / segments;
        const float speed = 0.3f;

        int glowLayers = feather > 0.1f ? (int)(glowRadius / feather) : 0;
        if (glowLayers > 3) glowLayers = 3;

        for (int i = 0; i < segments; i++)
        {
            var segStart = new PointF(start.X + dx * i, start.Y + dy * i);
            var segEnd = new PointF(start.X + dx * (i + 1), start.Y + dy * (i + 1));
            float t = (float)i / segments;
            Color c = HSVtoRGB(t + timeSec * speed, 1f, 1f);

            for (int gl = glowLayers; gl > 0; gl--)
            {
                int alpha = Math.Max(1, Math.Min(255, (int)((float)gl / glowLayers * 0.12f * 255f)));
                using var gp = new Pen(Color.FromArgb(alpha, c.R, c.G, c.B), thickness + gl);
                g.DrawLine(gp, segStart, segEnd);
            }

            using var mp = new Pen(c, thickness);
            g.DrawLine(mp, segStart, segEnd);
        }
    }

    private void DrawEsp(Graphics g, int w, int h)
    {
        float[] vm = new float[16];
        lock (EspData.MatrixLock)
        {
            Array.Copy(EspData.ViewMatrix, vm, 16);
        }

        float timeSec = Environment.TickCount / 1000f;
        if (_cfg.ShowNearEnemyCount)
            DrawEnemyStats(g, w, h);

        foreach (var p in EspData.Entities.Values)
        {
            if (!p.IsKnown || p.IsTeam == Bool3.True || p.IsDead) continue;
            if (!_cfg.Wukong && !p.IsVisible) continue;
            if (!_cfg.ShowBots && p.IsBot) continue;
            if (_cfg.IgnoreKnocked && p.IsKnocked) continue;
            if (p.Distance > _cfg.MaxDistance) continue;
            if (p.Head.IsZero || p.Root.IsZero) continue;

            PointF head = EspData.WorldToScreen(vm, p.Head, w, h);
            PointF root = EspData.WorldToScreen(vm, p.Root, w, h);
            if (head.X < 1 || head.Y < 1 || root.X < 1 || root.Y < 1) continue;
            if (head.X > w + 80 || head.Y > h + 80) continue;

            float boxH = Math.Abs(head.Y - root.Y);
            float boxW = boxH * 0.65f;
            float newW = boxW * 0.95f;
            float newH = boxH * 1.15f;
            float boxX = head.X - boxW * 0.5f;
            float newX = boxX + (boxW - newW) * 0.5f;
            float newY = head.Y - (newH - boxH);

            if (_cfg.Snaplines && _cfg.LineOrigin > 0)
            {
                Color lineCol = _cfg.LinesColor;
                if (_cfg.RainbowLines)
                    lineCol = HSVtoRGB(timeSec * 0.30f, 1f, 1f);
                else if (_cfg.Wukong && !p.IsVisible)
                    lineCol = Color.FromArgb(153, 0, 255);
                else if (p.IsBot)
                    lineCol = Color.FromArgb(77, 179, 255);
                else if (p.IsFemale)
                    lineCol = Color.FromArgb(255, 77, 179);

                if (p.IsKnocked)
                {
                    float pulse = ((float)Math.Sin(timeSec * 5.0) + 1f) * 0.5f;
                    lineCol = Color.FromArgb((int)((0.5f + pulse * 0.5f) * 255), 255, 0, 0);
                }

                var attachPoint = new PointF(newX + newW * 0.5f, newY);
                if (_cfg.ShowName) attachPoint.Y -= 57f;
                var lineEnd = _cfg.LineOrigin == 1 ? new PointF(w * 0.5f, 0f) : new PointF(w * 0.5f, h);

                if (_cfg.GlowLines)
                {
                    if (p.IsKnocked)
                        DrawGlowLine(g, attachPoint, lineEnd, lineCol, _cfg.LineThickness, _cfg.GlowRadius, _cfg.GlowFeather);
                    else if (_cfg.RainbowLines)
                        DrawGlowLineGradient(g, attachPoint, lineEnd, _cfg.LineThickness, _cfg.GlowRadius, _cfg.GlowFeather, timeSec);
                    else
                        DrawGlowLine(g, attachPoint, lineEnd, lineCol, _cfg.LineThickness, _cfg.GlowRadius, _cfg.GlowFeather);
                }
                else
                {
                    using var lp = new Pen(lineCol, _cfg.LineThickness);
                    g.DrawLine(lp, attachPoint, lineEnd);
                }
            }

            if (_cfg.Skeleton)
                DrawSkeleton(g, vm, p, w, h);

            if (_cfg.FilledBox)
            {
                Color fc = p.IsKnocked ? Color.FromArgb(_cfg.FillColor.A, 255, 0, 0) : _cfg.FillColor;
                using var fbr = new SolidBrush(fc);
                g.FillRectangle(fbr, boxX + 1f, head.Y + 1f, Math.Max(1f, boxW - 2f), Math.Max(1f, boxH - 2f));
            }

            if (_cfg.BoxEnabled && _cfg.BoxStyle > 0)
            {
                Color boxCol = p.IsKnocked ? Color.Red : (p.IsVisible ? _cfg.BoxColor : Color.FromArgb(153, 0, 255));
                if (_cfg.BoxStyle == 1)
                {
                    using var bp = new Pen(boxCol, 1.0f);
                    g.DrawRectangle(bp, newX, newY, newW, newH);
                }
                else
                {
                    using var bp = new Pen(boxCol, 1.0f);
                    float w6 = boxW / 6f;
                    float h6 = newH / 6f;
                    g.DrawLine(bp, boxX, newY, boxX + w6, newY);
                    g.DrawLine(bp, boxX, newY, boxX, newY + h6);
                    g.DrawLine(bp, boxX + boxW, newY, boxX + boxW - w6, newY);
                    g.DrawLine(bp, boxX + boxW, newY, boxX + boxW, newY + h6);
                    g.DrawLine(bp, boxX, newY + newH, boxX + w6, newY + newH);
                    g.DrawLine(bp, boxX, newY + newH, boxX, newY + newH - h6);
                    g.DrawLine(bp, boxX + boxW, newY + newH, boxX + boxW - w6, newY + newH);
                    g.DrawLine(bp, boxX + boxW, newY + newH, boxX + boxW, newY + newH - h6);
                }
            }

            if (_cfg.HealthBar && _cfg.HealthStyle > 0)
                DrawPlayerHealthBar(g, p.Health, 200, head, boxW, boxH, _cfg.HealthStyle, p.IsKnocked);

            if (_cfg.ShowName || _cfg.ShowDistance || _cfg.ShowLevel || _cfg.ShowId || _cfg.MocoTriangle)
            {
                Color nameCol = p.IsKnocked ? Color.Red : (_cfg.RGB ? HSVtoRGB(timeSec * 2f, 1f, 1f) : _cfg.NameColor);
                Color distCol = p.IsKnocked ? Color.Red : (_cfg.RGB ? HSVtoRGB(timeSec * 2f + 0.33f, 1f, 1f) : _cfg.DistColor);
                Color idCol = p.IsKnocked ? Color.Red : (_cfg.RGB ? HSVtoRGB(timeSec * 2f + 0.66f, 1f, 1f) : Color.White);

                string pname = string.IsNullOrEmpty(p.Name) ? "BOT" : p.Name;
                SizeF nsz = g.MeasureString(pname, _font, 300, TypoFormat);
                var tpos = new PointF(head.X - nsz.Width * 0.5f, head.Y - 50.0f);

                if (_cfg.ShowName)
                    DrawTextOutlined(g, _font, tpos, nameCol, pname);

                PointF mocoBase;
                if (_cfg.ShowDistance)
                {
                    string dText = $"{Math.Round(p.Distance):F0}m";
                    SizeF dsz = g.MeasureString(dText, _smallFont, 200, TypoFormat);
                    var dpos = new PointF(tpos.X + (nsz.Width - dsz.Width) * 0.5f, tpos.Y + nsz.Height + 1.0f);
                    DrawTextOutlined(g, _smallFont, dpos, distCol, dText);
                    mocoBase = new PointF(dpos.X + dsz.Width * 0.5f, dpos.Y + dsz.Height);
                }
                else
                {
                    mocoBase = new PointF(tpos.X + nsz.Width * 0.5f, tpos.Y + nsz.Height + 5.0f);
                }

                if (_cfg.MocoTriangle)
                {
                    float cy = mocoBase.Y + 8.0f;
                    PointF[] tri =
                    {
                        new(mocoBase.X - 5f, cy),
                        new(mocoBase.X + 5f, cy),
                        new(mocoBase.X, cy + 6f)
                    };
                    using var mbr = new SolidBrush(p.IsKnocked ? Color.Red : Color.FromArgb(15, 252, 3));
                    g.FillPolygon(mbr, tri);
                }

                if (_cfg.ShowLevel && p.Level > 0)
                {
                    string lvlText = p.Level.ToString();
                    SizeF lsz = g.MeasureString(lvlText, _smallFont, 100, TypoFormat);
                    float boxW2 = lsz.Width + 12f;
                    float boxH2 = lsz.Height + 4f;
                    var lrect = new RectangleF(tpos.X - boxW2 - 8f, tpos.Y - 2f, boxW2, boxH2);
                    using GraphicsPath lp = RoundedRect(lrect, 2.5f);
                    using var lbr = new SolidBrush(GetLevelColor(p.Level));
                    g.FillPath(lbr, lp);
                    g.DrawString(lvlText, _smallFont, Brushes.White, lrect.X + 6f, lrect.Y + 2f, TypoFormat);
                }

                if (_cfg.ShowId && p.ID > 0)
                {
                    string idText = "ID: " + p.ID;
                    SizeF idsz = g.MeasureString(idText, _smallFont, 200, TypoFormat);
                    DrawTextOutlined(g, _smallFont, new PointF(tpos.X + (nsz.Width - idsz.Width) * 0.5f, tpos.Y - idsz.Height - 5.0f), idCol, idText);
                }
            }

            if (_cfg.ShowWeapon)
            {
                string gunName = !string.IsNullOrEmpty(p.WeaponName) ? p.WeaponName : Namegun.GetGunName(p.GunID);
                if (!string.IsNullOrEmpty(gunName))
                {
                    Color wCol = p.IsKnocked ? Color.Red : _cfg.NameColor;
                    SizeF wsz = g.MeasureString(gunName, _smallFont, 200, TypoFormat);
                    DrawTextOutlined8Way(g, _smallFont, new PointF(root.X - wsz.Width * 0.5f, root.Y + 32f), wCol, gunName, 180);
                }
            }

            if (_cfg.HeadDot)
            {
                Color hCol = p.IsKnocked ? Color.Red : _cfg.HeadDotColor;
                float hr = _cfg.HeadDotSize;
                using var hbr = new SolidBrush(hCol);
                g.FillEllipse(hbr, head.X - hr, head.Y - hr, hr * 2f, hr * 2f);
            }
        }
    }

    private void DrawPlayerHealthBar(Graphics g, short hp, short maxHp, PointF headPos, float boxW, float boxH, int style, bool knocked)
    {
        if (maxHp <= 0 || style == 0) return;

        float pct = Math.Max(0f, Math.Min(1f, (float)hp / maxHp));
        float scaledH = boxH * 1.15f;
        float boxTopY = headPos.Y - 1f - (scaledH - boxH);
        float boxLeftX = headPos.X - boxW * 0.5f;
        Color barCol = HealthGradientColor(pct, knocked);

        if (style is 1 or 2)
        {
            float bx = style == 1 ? boxLeftX - 5f : boxLeftX + boxW + 5f;
            float filledH = scaledH * pct;
            using var bg = new SolidBrush(Color.FromArgb(120, 0, 0, 0));
            using var fg = new SolidBrush(barCol);
            g.FillRectangle(bg, bx, boxTopY, 2.5f, scaledH);
            g.FillRectangle(fg, bx, boxTopY + (scaledH - filledH), 2.5f, filledH);
            float tx = style == 1 ? boxLeftX - 0.5f : boxLeftX + boxW + 9.5f;
            DrawTextOutlined(g, _smallFont, new PointF(tx, boxTopY + scaledH + 1f), HealthTextColor(pct, knocked, 220), hp.ToString());
        }
        else if (style == 3)
        {
            float by = headPos.Y + boxH + 5f;
            using var bg = new SolidBrush(Color.FromArgb(128, 0, 0, 0));
            using var fg = new SolidBrush(barCol);
            g.FillRectangle(bg, boxLeftX, by, boxW, 2.5f);
            g.FillRectangle(fg, boxLeftX, by, boxW * pct, 2.5f);
            string txt = $"{hp} HP";
            SizeF sz = g.MeasureString(txt, _smallFont, 200, TypoFormat);
            DrawTextOutlined(g, _smallFont, new PointF(boxLeftX + (boxW - sz.Width) * 0.5f, by + 4.5f), HealthTextColor(pct, knocked, 230), txt);
        }
        else if (style == 4)
        {
            Color mainCol = knocked
                ? Color.FromArgb(255, 255, 60, 60)
                : (pct <= 0.25f ? Color.FromArgb(250, 255, 60, 60)
                    : (pct <= 0.5f ? Color.FromArgb(250, 255, 215, 0) : Color.FromArgb(250, 3, 252, 32)));
            DrawTextOutlined(g, _smallFont, new PointF(boxLeftX + boxW + 7f, boxTopY + scaledH + 1f), mainCol, $"{hp} HP");
        }
    }

    private void DrawEnemyStats(Graphics g, int w, int h)
    {
        int now = Environment.TickCount;
        if (unchecked(now - _lastStatsTick) > 1000)
        {
            int alive = 0, knocked = 0, realP = 0, bots = 0, females = 0;
            foreach (var e in EspData.Entities.Values)
            {
                if (!e.IsKnown || e.IsDead || e.IsTeam == Bool3.True) continue;
                if (e.IsKnocked) knocked++; else alive++;
                if (e.IsBot) bots++; else realP++;
                if (e.IsFemale) females++;
            }
            _cachedAlive = alive;
            _cachedKnocked = knocked;
            _cachedReal = realP;
            _cachedBots = bots;
            _cachedFemales = females;
            _lastStatsTick = now;
        }

        const string titleText = "External";
        string statsText = $"Alive: {_cachedAlive} | Knocked: {_cachedKnocked}\nPlayers: {_cachedReal} | Bots: {_cachedBots} | Females: {_cachedFemales}";
        float centerX = w * 0.5f;
        float baseY = h * 0.10f;
        SizeF titleSz = g.MeasureString(titleText, _font, 300, TypoFormat);
        SizeF statsSz = g.MeasureString(statsText, _font, 600, TypoFormat);
        DrawTextOutlined(g, _font, new PointF(centerX - titleSz.Width * 0.5f, baseY), Color.White, titleText);
        DrawTextOutlined(g, _font, new PointF(centerX - statsSz.Width * 0.5f, baseY + titleSz.Height + 5f), Color.White, statsText);
    }

    private void DrawBoneConnection(Graphics g, float[] vm, Vec3 boneA, Vec3 boneB, int w, int h, Pen pen)
    {
        if (boneA.IsZero || boneB.IsZero) return;
        PointF posA = EspData.WorldToScreen(vm, boneA, w, h);
        PointF posB = EspData.WorldToScreen(vm, boneB, w, h);
        if (posA.X <= 1f || posA.Y <= 1f || posB.X <= 1f || posB.Y <= 1f) return;
        if (posA.X >= w || posA.Y >= h || posB.X >= w || posB.Y >= h) return;
        g.DrawLine(pen, posA, posB);
    }

    private void DrawSkeleton(Graphics g, float[] vm, PlayerEntity entity, int w, int h)
    {
        Pen linePen = entity.IsKnocked ? _penRed : _penWhite;
        Vec3 neckOrSpine = !entity.Neck.IsZero ? entity.Neck : (!entity.Spine.IsZero ? entity.Spine : entity.Head);

        DrawBoneConnection(g, vm, entity.Head, neckOrSpine, w, h, linePen);
        DrawBoneConnection(g, vm, neckOrSpine, entity.LeftShoulder, w, h, linePen);
        DrawBoneConnection(g, vm, neckOrSpine, entity.RightShoulder, w, h, linePen);
        DrawBoneConnection(g, vm, entity.LeftShoulder, entity.LeftElbow, w, h, linePen);
        DrawBoneConnection(g, vm, entity.LeftElbow, !entity.LeftWrist.IsZero ? entity.LeftWrist : entity.LeftWristJoint, w, h, linePen);
        DrawBoneConnection(g, vm, entity.RightShoulder, entity.RightElbow, w, h, linePen);
        DrawBoneConnection(g, vm, entity.RightElbow, !entity.RightWrist.IsZero ? entity.RightWrist : entity.RightWristJoint, w, h, linePen);

        Vec3 hipOrRoot = !entity.Hip.IsZero ? entity.Hip : entity.Root;
        DrawBoneConnection(g, vm, neckOrSpine, hipOrRoot, w, h, linePen);

        Vec3 leftAnkle = !entity.LeftAnkle.IsZero ? entity.LeftAnkle : entity.LeftCalf;
        Vec3 rightAnkle = !entity.RightAnkle.IsZero ? entity.RightAnkle : entity.RightCalf;

        if (!leftAnkle.IsZero && !rightAnkle.IsZero)
        {
            Vec3 ankleDir = Vec3.Normalize(leftAnkle - rightAnkle);
            float ankleDist = leftAnkle.DistanceTo(rightAnkle);
            float baseHipWidth = ankleDist * 0.45f;

            Vec3 vertLeft = Vec3.Lerp(leftAnkle, hipOrRoot, 0.35f);
            Vec3 vertRight = Vec3.Lerp(rightAnkle, hipOrRoot, 0.35f);

            Vec3 leftHip = vertLeft + (ankleDir * (baseHipWidth * 0.65f));
            Vec3 rightHip = vertRight + (ankleDir * (-baseHipWidth * 0.65f));

            DrawBoneConnection(g, vm, hipOrRoot, leftHip, w, h, linePen);
            DrawBoneConnection(g, vm, leftHip, entity.LeftCalf, w, h, linePen);
            DrawBoneConnection(g, vm, entity.LeftCalf, entity.LeftFoot, w, h, linePen);

            DrawBoneConnection(g, vm, hipOrRoot, rightHip, w, h, linePen);
            DrawBoneConnection(g, vm, rightHip, entity.RightCalf, w, h, linePen);
            DrawBoneConnection(g, vm, entity.RightCalf, entity.RightFoot, w, h, linePen);
        }
        else
        {
            DrawBoneConnection(g, vm, hipOrRoot, entity.LeftCalf, w, h, linePen);
            DrawBoneConnection(g, vm, entity.LeftCalf, entity.LeftFoot, w, h, linePen);
            DrawBoneConnection(g, vm, hipOrRoot, entity.RightCalf, w, h, linePen);
            DrawBoneConnection(g, vm, entity.RightCalf, entity.RightFoot, w, h, linePen);
        }

        if (!entity.Head.IsZero)
        {
            PointF headPos = EspData.WorldToScreen(vm, entity.Head, w, h);
            if (headPos.X > 1f && headPos.Y > 1f && headPos.X < w && headPos.Y < h)
            {
                float dist = Math.Max(1f, entity.Distance);
                float r = Math.Max(1f, Math.Min(15f, 100f / dist));
                g.DrawEllipse(_penWhite, headPos.X - r, headPos.Y - r, r * 2f, r * 2f);
            }
        }
    }
}
