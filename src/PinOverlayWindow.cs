using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PinTop
{
    internal sealed class PinOverlayWindow : NativeWindow, IDisposable
    {
        private readonly IntPtr _targetHwnd;
        private readonly Action<IntPtr> _onLeftClick;
        private readonly Action<IntPtr, Point> _onRightClick;
        private readonly Action<IntPtr, int> _onMouseWheel;
        private readonly ToolTip _toolTip;
        private readonly Timer _hoverTipTimer;

        private Rectangle _bounds;
        private bool _isPinned;
        private int _opacityPercent = 100;
        private string _shortcutHint = string.Empty;
        private bool _isDark;
        private bool _isHovered;
        private bool _isPressed;
        private bool _isShown;
        private bool _needsRedraw = true;
        private bool _disposed;

        public IntPtr TargetHwnd
        {
            get { return _targetHwnd; }
        }

        public bool IsShown
        {
            get { return _isShown; }
        }

        public PinOverlayWindow(
            IntPtr targetHwnd,
            Action<IntPtr> onLeftClick,
            Action<IntPtr, Point> onRightClick,
            Action<IntPtr, int> onMouseWheel)
        {
            _targetHwnd = targetHwnd;
            _onLeftClick = onLeftClick;
            _onRightClick = onRightClick;
            _onMouseWheel = onMouseWheel;

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 300;
            _toolTip.ShowAlways = true;

            _hoverTipTimer = new Timer();
            _hoverTipTimer.Interval = 420;
            _hoverTipTimer.Tick += OnHoverTipTick;

            CreateParams cp = new CreateParams();
            cp.Caption = "PinTopOverlay";
            cp.X = 0;
            cp.Y = 0;
            cp.Width = 34;
            cp.Height = 30;
            cp.Style = unchecked((int)NativeMethods.WS_POPUP);
            cp.ExStyle = unchecked((int)(
                NativeMethods.WS_EX_LAYERED |
                NativeMethods.WS_EX_TOOLWINDOW |
                NativeMethods.WS_EX_NOACTIVATE));

            CreateHandle(cp);
        }

        public void UpdateState(
            Rectangle bounds,
            bool isPinned,
            int opacityPercent,
            string shortcutHint,
            bool isDark,
            IntPtr[] allOverlayHandles)
        {
            if (_disposed || Handle == IntPtr.Zero) return;

            bool sizeChanged = _bounds.Width != bounds.Width || _bounds.Height != bounds.Height;
            bool visualChanged = sizeChanged ||
                                 _isPinned != isPinned ||
                                 _opacityPercent != opacityPercent ||
                                 _isDark != isDark ||
                                 _needsRedraw;

            _bounds = bounds;
            _isPinned = isPinned;
            _opacityPercent = opacityPercent;
            _shortcutHint = shortcutHint ?? string.Empty;
            _isDark = isDark;

            if (visualChanged)
            {
                RenderLayeredBitmap();
                _needsRedraw = false;
            }

            ApplyPositionAndZOrder(allOverlayHandles);
        }

        public void ShowTransientTooltip(string message)
        {
            if (_disposed || Handle == IntPtr.Zero) return;
            try
            {
                _hoverTipTimer.Stop();
                _toolTip.Show(message, this, 0, _bounds.Height + 6, 1600);
            }
            catch
            {
                // Ignore
            }
        }

        public void HideOverlay()
        {
            if (_disposed || Handle == IntPtr.Zero || !_isShown) return;
            _isHovered = false;
            _isPressed = false;
            _hoverTipTimer.Stop();
            try { _toolTip.Hide(this); } catch { }

            NativeMethods.SetWindowPos(
                Handle,
                IntPtr.Zero,
                0, 0, 0, 0,
                NativeMethods.SWP_HIDEWINDOW |
                NativeMethods.SWP_NOMOVE |
                NativeMethods.SWP_NOSIZE |
                NativeMethods.SWP_NOZORDER |
                NativeMethods.SWP_NOACTIVATE);

            _isShown = false;
        }

        private void ApplyPositionAndZOrder(IntPtr[] allOverlayHandles)
        {
            bool targetIsTopmost = NativeMethods.IsWindowTopmost(_targetHwnd);
            bool selfIsTopmost = NativeMethods.IsWindowTopmost(Handle);

            IntPtr insertAfter = FindInsertAfterHandle(targetIsTopmost, allOverlayHandles);

            if (targetIsTopmost && !selfIsTopmost)
            {
                NativeMethods.SetWindowPos(
                    Handle,
                    NativeMethods.HWND_TOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }
            else if (!targetIsTopmost && selfIsTopmost)
            {
                NativeMethods.SetWindowPos(
                    Handle,
                    NativeMethods.HWND_NOTOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);
            }

            uint flags = NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOOWNERZORDER;
            bool ok = NativeMethods.SetWindowPos(
                Handle,
                insertAfter,
                _bounds.X,
                _bounds.Y,
                _bounds.Width,
                _bounds.Height,
                flags);

            if (!ok)
            {
                IntPtr fg = NativeMethods.GetForegroundWindow();
                if (fg == _targetHwnd && !IsOccludedAtCenter())
                {
                    NativeMethods.SetWindowPos(
                        Handle,
                        targetIsTopmost ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_TOP,
                        _bounds.X,
                        _bounds.Y,
                        _bounds.Width,
                        _bounds.Height,
                        flags);
                    _isShown = true;
                }
                else
                {
                    HideOverlay();
                    return;
                }
            }
            else
            {
                _isShown = true;
            }
        }

        private IntPtr FindInsertAfterHandle(bool targetIsTopmost, IntPtr[] allOverlayHandles)
        {
            IntPtr prev = NativeMethods.GetWindow(_targetHwnd, NativeMethods.GW_HWNDPREV);
            int guard = 0;

            while (prev != IntPtr.Zero && guard < 200)
            {
                guard++;
                if (prev == Handle || IsOwnOverlayHandle(prev, allOverlayHandles))
                {
                    prev = NativeMethods.GetWindow(prev, NativeMethods.GW_HWNDPREV);
                    continue;
                }

                if (!targetIsTopmost && NativeMethods.IsWindowTopmost(prev))
                {
                    return NativeMethods.HWND_TOP;
                }

                return prev;
            }

            return targetIsTopmost ? NativeMethods.HWND_TOPMOST : NativeMethods.HWND_TOP;
        }

        private static bool IsOwnOverlayHandle(IntPtr hwnd, IntPtr[] allOverlayHandles)
        {
            if (allOverlayHandles == null) return false;
            for (int i = 0; i < allOverlayHandles.Length; i++)
            {
                if (allOverlayHandles[i] == hwnd) return true;
            }
            return false;
        }

        private bool IsOccludedAtCenter()
        {
            int cx = _bounds.X + (_bounds.Width / 2);
            int cy = _bounds.Y + (_bounds.Height / 2);
            IntPtr hit = NativeMethods.WindowFromPoint(new NativeMethods.POINT(cx, cy));
            if (hit == IntPtr.Zero) return false;
            if (hit == Handle) return false;
            IntPtr root = NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT);
            return root != _targetHwnd;
        }

        private void RenderLayeredBitmap()
        {
            if (_bounds.Width <= 0 || _bounds.Height <= 0 || Handle == IntPtr.Zero) return;

            using (Bitmap bmp = new Bitmap(_bounds.Width, _bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);

                    using (Brush hitBrush = new SolidBrush(Color.FromArgb(1, 0, 0, 0)))
                    {
                        g.FillRectangle(hitBrush, 0, 0, _bounds.Width, _bounds.Height);
                    }

                    int padX = Math.Max(2, (int)Math.Round(_bounds.Width * 0.12));
                    int padY = Math.Max(2, (int)Math.Round(_bounds.Height * 0.12));
                    RectangleF pillRect = new RectangleF(
                        padX,
                        padY,
                        Math.Max(10, _bounds.Width - (padX * 2)),
                        Math.Max(10, _bounds.Height - (padY * 2)));

                    Color bgColor = Color.Transparent;
                    Color iconColor;

                    if (_isPinned)
                    {
                        if (_isPressed)
                            bgColor = Color.FromArgb(245, 0, 95, 175);
                        else if (_isHovered)
                            bgColor = Color.FromArgb(240, 16, 130, 224);
                        else
                            bgColor = Color.FromArgb(215, 0, 120, 212);

                        iconColor = Color.White;
                    }
                    else
                    {
                        if (_isPressed)
                        {
                            bgColor = _isDark
                                ? Color.FromArgb(65, 255, 255, 255)
                                : Color.FromArgb(45, 0, 0, 0);
                        }
                        else if (_isHovered)
                        {
                            bgColor = _isDark
                                ? Color.FromArgb(36, 255, 255, 255)
                                : Color.FromArgb(24, 0, 0, 0);
                        }

                        if (_isDark)
                        {
                            iconColor = _isHovered
                                ? Color.FromArgb(255, 255, 255, 255)
                                : Color.FromArgb(205, 235, 235, 235);
                        }
                        else
                        {
                            iconColor = _isHovered
                                ? Color.FromArgb(255, 20, 20, 20)
                                : Color.FromArgb(190, 45, 45, 45);
                        }
                    }

                    if (bgColor.A > 0)
                    {
                        using (GraphicsPath path = CreateRoundedRectPath(pillRect, 4.5f))
                        using (Brush bgBrush = new SolidBrush(bgColor))
                        {
                            g.FillPath(bgBrush, path);
                        }
                    }

                    DrawPushpinIcon(g, _bounds.Width, _bounds.Height, _isPinned, iconColor);

                    // Subtle indicator dot if custom opacity (<100%) is active
                    if (_opacityPercent < 100)
                    {
                        float dotSize = Math.Max(4.5f, _bounds.Height * 0.17f);
                        float dotX = pillRect.Right - dotSize - 1.5f;
                        float dotY = pillRect.Bottom - dotSize - 1.5f;
                        using (Brush dotBrush = new SolidBrush(Color.FromArgb(245, 255, 200, 60)))
                        using (Pen dotBorder = new Pen(Color.FromArgb(180, 0, 60, 120), 0.9f))
                        {
                            g.FillEllipse(dotBrush, dotX, dotY, dotSize, dotSize);
                            g.DrawEllipse(dotBorder, dotX, dotY, dotSize, dotSize);
                        }
                    }
                }

                PushBitmapToLayeredWindow(bmp);
            }
        }

        private static void DrawPushpinIcon(Graphics g, int width, int height, bool pinned, Color color)
        {
            float cx = width / 2.0f;
            float cy = height / 2.0f;
            float s = Math.Min(width, height) * 0.56f;
            if (s < 10f) s = 10f;

            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(cx, cy);
                if (!pinned)
                {
                    g.RotateTransform(38.0f);
                }

                float scale = s / 16.0f;
                g.ScaleTransform(scale, scale);

                PointF[] body = new PointF[]
                {
                    new PointF(-3.4f, -6.0f),
                    new PointF(3.4f, -6.0f),
                    new PointF(2.7f, -4.4f),
                    new PointF(2.7f, -0.6f),
                    new PointF(4.8f, 1.5f),
                    new PointF(-4.8f, 1.5f),
                    new PointF(-2.7f, -0.6f),
                    new PointF(-2.7f, -4.4f)
                };

                if (pinned)
                {
                    using (Brush fill = new SolidBrush(color))
                    {
                        g.FillPolygon(fill, body);
                    }
                    using (Pen needlePen = new Pen(color, 1.7f))
                    {
                        needlePen.StartCap = LineCap.Round;
                        needlePen.EndCap = LineCap.Round;
                        g.DrawLine(needlePen, 0f, 1.5f, 0f, 6.4f);
                    }
                }
                else
                {
                    using (Pen outline = new Pen(color, 1.35f))
                    {
                        outline.LineJoin = LineJoin.Round;
                        outline.StartCap = LineCap.Round;
                        outline.EndCap = LineCap.Round;
                        g.DrawPolygon(outline, body);
                        g.DrawLine(outline, 0f, 1.5f, 0f, 6.2f);
                    }
                }
            }
            finally
            {
                g.Restore(state);
            }
        }

        private static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2.0f;
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;

            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void PushBitmapToLayeredWindow(Bitmap bmp)
        {
            IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
            if (screenDc == IntPtr.Zero) return;

            IntPtr memDc = NativeMethods.CreateCompatibleDC(screenDc);
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                hBitmap = bmp.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                NativeMethods.POINT ptDst = new NativeMethods.POINT(_bounds.X, _bounds.Y);
                NativeMethods.SIZE size = new NativeMethods.SIZE(_bounds.Width, _bounds.Height);
                NativeMethods.POINT ptSrc = new NativeMethods.POINT(0, 0);

                NativeMethods.BLENDFUNCTION blend = new NativeMethods.BLENDFUNCTION();
                blend.BlendOp = NativeMethods.AC_SRC_OVER;
                blend.BlendFlags = 0;
                blend.SourceConstantAlpha = 255;
                blend.AlphaFormat = NativeMethods.AC_SRC_ALPHA;

                NativeMethods.UpdateLayeredWindow(
                    Handle,
                    screenDc,
                    ref ptDst,
                    ref size,
                    memDc,
                    ref ptSrc,
                    0,
                    ref blend,
                    NativeMethods.ULW_ALPHA);
            }
            finally
            {
                if (oldBitmap != IntPtr.Zero) NativeMethods.SelectObject(memDc, oldBitmap);
                if (hBitmap != IntPtr.Zero) NativeMethods.DeleteObject(hBitmap);
                if (memDc != IntPtr.Zero) NativeMethods.DeleteDC(memDc);
                NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
            }
        }

        private void OnHoverTipTick(object sender, EventArgs e)
        {
            _hoverTipTimer.Stop();
            if (!_isHovered || _disposed || Handle == IntPtr.Zero) return;

            string keyPart = string.IsNullOrEmpty(_shortcutHint) || _shortcutHint == Strings.Disabled
                ? string.Empty
                : string.Format(" [{0}]", _shortcutHint);

            string fmt = _isPinned ? Strings.PinHoverTooltipPinned : Strings.PinHoverTooltipUnpinned;
            string text = string.Format(fmt, keyPart, _opacityPercent);

            try
            {
                _toolTip.Show(text, this, 0, _bounds.Height + 6, 3000);
            }
            catch
            {
                // Ignore
            }
        }

        protected override void WndProc(ref Message m)
        {
            switch (m.Msg)
            {
                case NativeMethods.WM_MOUSEACTIVATE:
                    m.Result = new IntPtr(NativeMethods.MA_NOACTIVATE);
                    return;

                case NativeMethods.WM_NCHITTEST:
                    m.Result = new IntPtr(NativeMethods.HTCLIENT);
                    return;

                case NativeMethods.WM_SETCURSOR:
                    NativeMethods.SetCursor(NativeMethods.LoadCursor(IntPtr.Zero, NativeMethods.IDC_HAND));
                    m.Result = new IntPtr(1);
                    return;

                case NativeMethods.WM_MOUSEMOVE:
                    if (!_isHovered)
                    {
                        _isHovered = true;
                        NativeMethods.TRACKMOUSEEVENT tme = new NativeMethods.TRACKMOUSEEVENT();
                        tme.cbSize = Marshal.SizeOf(typeof(NativeMethods.TRACKMOUSEEVENT));
                        tme.dwFlags = NativeMethods.TME_LEAVE;
                        tme.hwndTrack = Handle;
                        NativeMethods.TrackMouseEvent(ref tme);
                        RenderLayeredBitmap();
                        _hoverTipTimer.Stop();
                        _hoverTipTimer.Start();
                    }
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_MOUSELEAVE:
                    _isHovered = false;
                    _isPressed = false;
                    _hoverTipTimer.Stop();
                    try { _toolTip.Hide(this); } catch { }
                    RenderLayeredBitmap();
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_LBUTTONDOWN:
                    _isPressed = true;
                    _hoverTipTimer.Stop();
                    try { _toolTip.Hide(this); } catch { }
                    RenderLayeredBitmap();
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_LBUTTONUP:
                    bool wasPressed = _isPressed;
                    _isPressed = false;
                    RenderLayeredBitmap();
                    if (wasPressed && _onLeftClick != null)
                    {
                        _onLeftClick(_targetHwnd);
                    }
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_RBUTTONUP:
                    _hoverTipTimer.Stop();
                    try { _toolTip.Hide(this); } catch { }
                    if (_onRightClick != null)
                    {
                        NativeMethods.POINT pt;
                        if (!NativeMethods.GetCursorPos(out pt))
                        {
                            pt = new NativeMethods.POINT(_bounds.X, _bounds.Bottom);
                        }
                        _onRightClick(_targetHwnd, new Point(pt.X, pt.Y));
                    }
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_MOUSEWHEEL:
                    int delta = (short)((m.WParam.ToInt64() >> 16) & 0xFFFF);
                    if (delta != 0 && _onMouseWheel != null)
                    {
                        _onMouseWheel(_targetHwnd, delta);
                    }
                    m.Result = IntPtr.Zero;
                    return;
            }

            base.WndProc(ref m);
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _hoverTipTimer.Stop();
            _hoverTipTimer.Dispose();
            _toolTip.Dispose();
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }
    }
}
