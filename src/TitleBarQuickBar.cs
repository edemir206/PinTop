using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PinTop
{
    internal sealed class TitleBarQuickBar : NativeWindow, IDisposable
    {
        private readonly Action<IntPtr> _onTogglePin;
        private readonly Action<IntPtr, Point> _onMoreOptions;
        private readonly Timer _autoHideTimer;

        private IntPtr _targetHwnd;
        private bool _isPinned;
        private string _shortcutText = "Ctrl+Alt+T";
        private bool _isDark = true;
        private bool _isHovered;
        private bool _isPressed;
        private Rectangle _bounds;
        private bool _isVisible;
        private bool _disposed;

        public bool IsBarVisible
        {
            get { return _isVisible; }
        }

        public Rectangle ScreenBounds
        {
            get { return _bounds; }
        }

        public TitleBarQuickBar(Action<IntPtr> onTogglePin, Action<IntPtr, Point> onMoreOptions)
        {
            _onTogglePin = onTogglePin;
            _onMoreOptions = onMoreOptions;

            _autoHideTimer = new Timer();
            _autoHideTimer.Interval = 6000;
            _autoHideTimer.Tick += delegate { HideBar(); };

            CreateParams cp = new CreateParams();
            cp.Caption = "PinTopQuickBar";
            cp.X = 0;
            cp.Y = 0;
            cp.Width = 240;
            cp.Height = 34;
            cp.Style = unchecked((int)NativeMethods.WS_POPUP);
            cp.ExStyle = unchecked((int)(
                NativeMethods.WS_EX_LAYERED |
                NativeMethods.WS_EX_TOOLWINDOW |
                NativeMethods.WS_EX_NOACTIVATE |
                NativeMethods.WS_EX_TOPMOST));

            CreateHandle(cp);
        }

        public void ShowNearCursor(IntPtr targetHwnd, Point cursorScreen, bool isPinned, string shortcutText, bool isDark)
        {
            if (_disposed || Handle == IntPtr.Zero) return;

            _targetHwnd = targetHwnd;
            _isPinned = isPinned;
            _shortcutText = (string.IsNullOrEmpty(shortcutText) || shortcutText == Strings.Disabled) ? string.Empty : shortcutText;
            _isDark = isDark;
            _isHovered = false;
            _isPressed = false;

            Size size = MeasureBarSize();
            Screen scr = Screen.FromPoint(cursorScreen);
            Rectangle wa = scr.WorkingArea;

            // Default: place cleanly ABOVE the cursor so it never overlaps the downward system menu
            int x = cursorScreen.X;
            int y = cursorScreen.Y - size.Height - 8;

            // If cursor is near top of screen (e.g. maximized window), place to the right of the system menu
            if (y < wa.Top + 4)
            {
                x = cursorScreen.X + 204;
                y = Math.Max(wa.Top + 4, cursorScreen.Y);
                if (x + size.Width > wa.Right - 4)
                {
                    x = Math.Max(wa.Left + 4, cursorScreen.X - size.Width - 12);
                }
            }

            if (x + size.Width > wa.Right - 4) x = wa.Right - size.Width - 4;
            if (x < wa.Left + 4) x = wa.Left + 4;
            if (y + size.Height > wa.Bottom - 4) y = wa.Bottom - size.Height - 4;

            _bounds = new Rectangle(x, y, size.Width, size.Height);
            RenderBitmap();

            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                _bounds.X,
                _bounds.Y,
                _bounds.Width,
                _bounds.Height,
                NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_SHOWWINDOW | NativeMethods.SWP_NOOWNERZORDER);

            _isVisible = true;
            _autoHideTimer.Stop();
            _autoHideTimer.Start();
        }

        public void HideBar()
        {
            if (_disposed || Handle == IntPtr.Zero || !_isVisible) return;
            _autoHideTimer.Stop();
            _isHovered = false;
            _isPressed = false;
            _isVisible = false;

            NativeMethods.SetWindowPos(
                Handle,
                IntPtr.Zero,
                0, 0, 0, 0,
                NativeMethods.SWP_HIDEWINDOW |
                NativeMethods.SWP_NOMOVE |
                NativeMethods.SWP_NOSIZE |
                NativeMethods.SWP_NOZORDER |
                NativeMethods.SWP_NOACTIVATE);
        }

        private Size MeasureBarSize()
        {
            string label = _isPinned ? Strings.QuickBarPinned : Strings.QuickBarUnpinned;
            using (Bitmap tmp = new Bitmap(1, 1))
            using (Graphics g = Graphics.FromImage(tmp))
            using (Font mainFont = new Font("Segoe UI", 9.2f, FontStyle.Regular))
            using (Font keyFont = new Font("Segoe UI", 8.3f, FontStyle.Regular))
            {
                SizeF mainSz = g.MeasureString(label, mainFont);
                float shortcutW = 0f;
                if (!string.IsNullOrEmpty(_shortcutText))
                {
                    shortcutW = g.MeasureString(_shortcutText, keyFont).Width + 16f;
                }
                int width = (int)Math.Ceiling(36 + mainSz.Width + shortcutW + 14);
                if (width < 170) width = 170;
                return new Size(width, 34);
            }
        }

        private void RenderBitmap()
        {
            if (_bounds.Width <= 0 || _bounds.Height <= 0 || Handle == IntPtr.Zero) return;

            using (Bitmap bmp = new Bitmap(_bounds.Width, _bounds.Height, System.Drawing.Imaging.PixelFormat.Format32bppPArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
                    g.Clear(Color.Transparent);

                    RectangleF card = new RectangleF(1f, 1f, _bounds.Width - 2f, _bounds.Height - 2f);
                    Color bg;
                    Color border;
                    Color textColor;
                    Color shortcutColor;

                    if (_isDark)
                    {
                        bg = _isPressed
                            ? Color.FromArgb(245, 58, 62, 72)
                            : (_isHovered ? Color.FromArgb(245, 48, 52, 60) : Color.FromArgb(242, 34, 37, 43));
                        border = Color.FromArgb(180, 78, 84, 96);
                        textColor = Color.FromArgb(245, 245, 248);
                        shortcutColor = Color.FromArgb(165, 174, 188);
                    }
                    else
                    {
                        bg = _isPressed
                            ? Color.FromArgb(248, 224, 229, 236)
                            : (_isHovered ? Color.FromArgb(248, 236, 240, 246) : Color.FromArgb(246, 250, 251, 253));
                        border = Color.FromArgb(180, 195, 202, 214);
                        textColor = Color.FromArgb(24, 28, 34);
                        shortcutColor = Color.FromArgb(105, 114, 128);
                    }

                    using (GraphicsPath path = CreateRoundedRectPath(card, 7f))
                    using (Brush bgBrush = new SolidBrush(bg))
                    using (Pen borderPen = new Pen(border, 1f))
                    {
                        g.FillPath(bgBrush, path);
                        g.DrawPath(borderPen, path);
                    }

                    // Pin badge/icon on left
                    Color pinColor = _isPinned ? Color.FromArgb(0, 120, 212) : textColor;
                    if (_isPinned)
                    {
                        using (GraphicsPath pill = CreateRoundedRectPath(new RectangleF(6f, 6f, 22f, 22f), 5f))
                        using (Brush accent = new SolidBrush(Color.FromArgb(230, 0, 120, 212)))
                        {
                            g.FillPath(accent, pill);
                        }
                        pinColor = Color.White;
                    }
                    DrawSmallPin(g, 17f, 17f, _isPinned, pinColor);

                    string label = _isPinned ? Strings.QuickBarPinned : Strings.QuickBarUnpinned;
                    using (Font mainFont = new Font("Segoe UI", 9.2f, _isPinned ? FontStyle.Bold : FontStyle.Regular))
                    using (Brush textBrush = new SolidBrush(textColor))
                    {
                        float textY = (_bounds.Height - g.MeasureString(label, mainFont).Height) / 2f;
                        g.DrawString(label, mainFont, textBrush, 33f, textY);
                    }

                    if (!string.IsNullOrEmpty(_shortcutText))
                    {
                        using (Font keyFont = new Font("Segoe UI", 8.3f, FontStyle.Regular))
                        using (Brush keyBrush = new SolidBrush(shortcutColor))
                        {
                            SizeF ksz = g.MeasureString(_shortcutText, keyFont);
                            float kx = _bounds.Width - ksz.Width - 10f;
                            float ky = (_bounds.Height - ksz.Height) / 2f;
                            g.DrawString(_shortcutText, keyFont, keyBrush, kx, ky);
                        }
                    }
                }

                PushBitmap(bmp);
            }
        }

        private static void DrawSmallPin(Graphics g, float cx, float cy, bool pinned, Color color)
        {
            GraphicsState state = g.Save();
            try
            {
                g.TranslateTransform(cx, cy);
                if (!pinned) g.RotateTransform(38f);
                g.ScaleTransform(0.75f, 0.75f);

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
                    using (Brush b = new SolidBrush(color)) g.FillPolygon(b, body);
                    using (Pen p = new Pen(color, 1.8f))
                    {
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawLine(p, 0f, 1.5f, 0f, 6.4f);
                    }
                }
                else
                {
                    using (Pen p = new Pen(color, 1.45f))
                    {
                        p.LineJoin = LineJoin.Round;
                        p.StartCap = LineCap.Round;
                        p.EndCap = LineCap.Round;
                        g.DrawPolygon(p, body);
                        g.DrawLine(p, 0f, 1.5f, 0f, 6.2f);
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
            float d = radius * 2f;
            path.AddArc(rect.X, rect.Y, d, d, 180, 90);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        private void PushBitmap(Bitmap bmp)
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
                        RenderBitmap();
                    }
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_MOUSELEAVE:
                    _isHovered = false;
                    _isPressed = false;
                    RenderBitmap();
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_LBUTTONDOWN:
                    _isPressed = true;
                    RenderBitmap();
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_LBUTTONUP:
                    bool clicked = _isPressed;
                    _isPressed = false;
                    IntPtr target = _targetHwnd;
                    HideBar();
                    if (clicked && _onTogglePin != null && target != IntPtr.Zero)
                    {
                        _onTogglePin(target);
                    }
                    m.Result = IntPtr.Zero;
                    return;

                case NativeMethods.WM_RBUTTONUP:
                    IntPtr rTarget = _targetHwnd;
                    NativeMethods.POINT pt;
                    if (!NativeMethods.GetCursorPos(out pt))
                    {
                        pt = new NativeMethods.POINT(_bounds.X, _bounds.Bottom);
                    }
                    HideBar();
                    if (_onMoreOptions != null && rTarget != IntPtr.Zero)
                    {
                        _onMoreOptions(rTarget, new Point(pt.X, pt.Y));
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
            _autoHideTimer.Stop();
            _autoHideTimer.Dispose();
            if (Handle != IntPtr.Zero)
            {
                DestroyHandle();
            }
        }
    }
}
