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

        if (_cfg.MasterEsp && EspData.InMatch && _memDc != IntPtr.Zero)
        {
            using var g = Graphics.FromHdc(_memDc);
            g.SmoothingMode = SmoothingMode.None;
            g.TextRenderingHint = TextRenderingHint.SingleBitPerPixelGridFit;
            DrawEsp(g, w, h);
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

    private void DrawEsp(Graphics g, int w, int h)
    {
        float[] vm = new float[16];
        lock (EspData.MatrixLock)
        {
            Array.Copy(EspData.ViewMatrix, vm, 16);
        }

        foreach (var p in EspData.Entities.Values)
        {
            if (!p.IsKnown || p.IsTeam == Bool3.True || p.IsDead) continue;
            if (!p.IsVisible) continue;
            if (!_cfg.ShowBots && p.IsBot) continue;
            if (p.Distance > _cfg.MaxDistance) continue;
            if (p.Head.IsZero || p.Root.IsZero) continue;

            PointF head = EspData.WorldToScreen(vm, p.Head, w, h);
            PointF root = EspData.WorldToScreen(vm, p.Root, w, h);
            if (head.X < 1 || head.Y < 1 || root.X < 1 || root.Y < 1) continue;
            if (head.X > w + 80 || head.Y > h + 80) continue;

            if (_cfg.Skeleton)
                DrawSkeleton(g, vm, p, w, h);

            float boxH = Math.Abs(head.Y - root.Y);
            float boxW = boxH * 0.65f;
            float newW = boxW * 0.95f;
            float newH = boxH * 1.15f;
            float boxX = (head.X - boxW * 0.5f) + (boxW - newW) * 0.5f;
            float boxY = head.Y - (newH - boxH);

            if (_cfg.Snaplines)
            {
                Pen linePen = p.IsKnocked ? _penRed : (p.IsBot ? _penBlue : _penLineWhite);
                float endY = _cfg.LineOrigin == 1 ? 0f : h;
                g.DrawLine(linePen, boxX + newW * 0.5f, boxY, w * 0.5f, endY);
            }

            if (_cfg.BoxEnabled)
            {
                Pen boxPen = p.IsKnocked ? _penRed : _penWhite;
                if (_cfg.BoxStyle == 1)
                {
                    g.DrawRectangle(boxPen, boxX, boxY, newW, newH);
                }
                else
                {
                    float lw = newW / 3f, lh = newH / 3f;
                    g.DrawLine(boxPen, boxX, boxY, boxX + lw, boxY);
                    g.DrawLine(boxPen, boxX, boxY, boxX, boxY + lh);
                    g.DrawLine(boxPen, boxX + newW - lw, boxY, boxX + newW, boxY);
                    g.DrawLine(boxPen, boxX + newW, boxY, boxX + newW, boxY + lh);
                    g.DrawLine(boxPen, boxX, boxY + newH, boxX + lw, boxY + newH);
                    g.DrawLine(boxPen, boxX, boxY + newH - lh, boxX, boxY + newH);
                    g.DrawLine(boxPen, boxX + newW - lw, boxY + newH, boxX + newW, boxY + newH);
                    g.DrawLine(boxPen, boxX + newW, boxY + newH - lh, boxX + newW, boxY + newH);
                }
            }

            if (_cfg.HealthBar)
            {
                float hpPct = Math.Max(0f, Math.Min(1f, p.Health / 200f));
                float barX = boxX + newW + 4f;
                float fillH = newH * hpPct;
                g.FillRectangle(Brushes.Black, barX, boxY, 3f, newH);
                SolidBrush hpBrush = hpPct > 0.5f ? _hpGreen : (hpPct > 0.25f ? _hpGold : _hpRed);
                g.FillRectangle(hpBrush, barX, boxY + (newH - fillH), 3f, fillH);
                g.DrawString(p.Health.ToString(), _smallFont, Brushes.White, barX + 5f, boxY + newH - 12f);
            }

            if (_cfg.ShowName || _cfg.ShowDistance)
            {
                string label = _cfg.ShowName ? p.Name : "";
                if (_cfg.ShowDistance) label += (label.Length > 0 ? " " : "") + $"[{p.Distance:F0}m]";
                SizeF sz = g.MeasureString(label, _font);
                float tx = head.X - sz.Width * 0.5f;
                float ty = boxY - sz.Height - 2f;
                g.DrawString(label, _font, Brushes.Black, tx + 1, ty + 1);
                g.DrawString(label, _font, Brushes.White, tx, ty);
            }

            if (_cfg.HeadDot)
            {
                g.FillEllipse(_hpRed, head.X - 2.5f, head.Y - 2.5f, 5f, 5f);
            }
        }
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
