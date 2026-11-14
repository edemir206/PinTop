using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PinTop
{
    internal sealed class WindowPositioner : IDisposable
    {
        private sealed class UiaButtonCacheEntry
        {
            public int WindowWidth;
            public int WindowHeight;
            public int OffsetFromRight;
            public int OffsetFromTop;
            public int ButtonHeight;
            public bool Found;
            public DateTime UpdatedAtUtc;
        }

        private static readonly HashSet<string> ExcludedClassNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow",
            "Windows.UI.Core.CoreWindow",
            "ForegroundStaging",
            "MultitaskingViewFrame",
            "Xaml_WindowedPopupClass",
            "TaskListThumbnailWnd",
            "tooltips_class32",
            "EdgeUiInputTopWndClass",
            "DummyDWMListenerWindow",
            "SysShadow",
            "IME",
            "MSCTFIME UI",
            "TopLevelWindowForOverflowXamlIsland",
            "SearchPane",
            "LockScreenControllerProxyWindow"
        };

        private readonly uint _ownProcessId;
        private readonly AppSettings _settings;
        private readonly ConcurrentDictionary<IntPtr, UiaButtonCacheEntry> _uiaCache =
            new ConcurrentDictionary<IntPtr, UiaButtonCacheEntry>();
        private readonly ConcurrentDictionary<uint, string> _pidExeCache =
            new ConcurrentDictionary<uint, string>();
        private readonly ConcurrentQueue<IntPtr> _uiaQueue = new ConcurrentQueue<IntPtr>();
        private readonly ConcurrentDictionary<IntPtr, byte> _uiaPending = new ConcurrentDictionary<IntPtr, byte>();
        private readonly AutoResetEvent _uiaSignal = new AutoResetEvent(false);
        private readonly Thread _uiaThread;
        private volatile bool _disposed;

        public event Action<IntPtr> UiaMeasurementReady;

        public WindowPositioner(uint ownProcessId, AppSettings settings)
        {
            _ownProcessId = ownProcessId;
            _settings = settings;
            _uiaThread = new Thread(UiaWorkerLoop);
            _uiaThread.IsBackground = true;
            _uiaThread.SetApartmentState(ApartmentState.MTA);
            _uiaThread.Name = "PinTop-UIA-Worker";
            _uiaThread.Start();
        }

        public string GetProcessExeName(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return string.Empty;
            uint pid;
            NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0) return string.Empty;

            string cached;
            if (_pidExeCache.TryGetValue(pid, out cached))
            {
                return cached;
            }

            string exeName = string.Empty;
            IntPtr hProc = NativeMethods.OpenProcess(NativeMethods.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hProc != IntPtr.Zero)
            {
                try
                {
                    StringBuilder sb = new StringBuilder(512);
                    uint size = (uint)sb.Capacity;
                    if (NativeMethods.QueryFullProcessImageName(hProc, 0, sb, ref size))
                    {
                        exeName = Path.GetFileName(sb.ToString());
                    }
                }
                finally
                {
                    NativeMethods.CloseHandle(hProc);
                }
            }

            if (string.IsNullOrEmpty(exeName))
            {
                try
                {
                    using (Process p = Process.GetProcessById((int)pid))
                    {
                        exeName = p.ProcessName + ".exe";
                    }
                }
                catch
                {
                    exeName = string.Empty;
                }
            }

            if (!string.IsNullOrEmpty(exeName))
            {
                if (_pidExeCache.Count > 512)
                {
                    _pidExeCache.Clear();
                }
                _pidExeCache[pid] = exeName;
            }

            return exeName;
        }

        public string GetFullscreenMonitorDevice(IntPtr foregroundHwnd)
        {
            if (foregroundHwnd == IntPtr.Zero || !NativeMethods.IsWindow(foregroundHwnd)) return null;
            if (!NativeMethods.IsWindowVisible(foregroundHwnd) || NativeMethods.IsIconic(foregroundHwnd)) return null;

            uint pid;
            NativeMethods.GetWindowThreadProcessId(foregroundHwnd, out pid);
            if (pid == _ownProcessId) return null;

            string cls = NativeMethods.GetWindowClassName(foregroundHwnd);
            if (ExcludedClassNames.Contains(cls)) return null;

            long style = NativeMethods.GetWindowLongPtr(foregroundHwnd, NativeMethods.GWL_STYLE);
            bool hasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION;
            if (hasCaption) return null;

            NativeMethods.RECT extRect;
            if (!TryGetVisibleRect(foregroundHwnd, out extRect)) return null;

            Screen scr = Screen.FromHandle(foregroundHwnd);
            if (extRect.Left <= scr.Bounds.Left + 2 &&
                extRect.Top <= scr.Bounds.Top + 2 &&
                extRect.Right >= scr.Bounds.Right - 2 &&
                extRect.Bottom >= scr.Bounds.Bottom - 2)
            {
                return scr.DeviceName;
            }

            return null;
        }

        public bool IsEligibleWindow(
            IntPtr hwnd,
            bool activeWindowOnly,
            IntPtr foregroundHwnd,
            string fullscreenMonitorDevice)
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return false;
            if (!NativeMethods.IsWindowVisible(hwnd)) return false;
            if (NativeMethods.IsIconic(hwnd)) return false;

            if (activeWindowOnly && hwnd != foregroundHwnd && !NativeMethods.IsWindowTopmost(hwnd))
            {
                return false;
            }

            uint pid;
            NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == _ownProcessId) return false;

            int cloaked = 0;
            if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_CLOAKED, out cloaked, 4) == 0 && cloaked != 0)
            {
                return false;
            }

            long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE);
            long exStyle = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);

            if ((style & NativeMethods.WS_CHILD) != 0) return false;
            if ((exStyle & NativeMethods.WS_EX_TOOLWINDOW) != 0) return false;

            string className = NativeMethods.GetWindowClassName(hwnd);
            if (ExcludedClassNames.Contains(className)) return false;

            if (_settings != null && _settings.ExcludedApps.Count > 0)
            {
                string exe = GetProcessExeName(hwnd);
                if (_settings.IsExcluded(exe)) return false;
            }

            NativeMethods.RECT extRect;
            if (!TryGetVisibleRect(hwnd, out extRect)) return false;
            if (extRect.Width < 180 || extRect.Height < 60) return false;

            Screen scr = Screen.FromHandle(hwnd);
            if (!string.IsNullOrEmpty(fullscreenMonitorDevice) &&
                string.Equals(scr.DeviceName, fullscreenMonitorDevice, StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }

            // Skip borderless fullscreen windows (games, fullscreen video, F11 browsers)
            bool hasCaption = (style & NativeMethods.WS_CAPTION) == NativeMethods.WS_CAPTION;
            if (!hasCaption)
            {
                if (extRect.Left <= scr.Bounds.Left &&
                    extRect.Top <= scr.Bounds.Top &&
                    extRect.Right >= scr.Bounds.Right &&
                    extRect.Bottom >= scr.Bounds.Bottom)
                {
                    return false;
                }
            }

            if (hasCaption) return true;
            if ((style & NativeMethods.WS_MINIMIZEBOX) != 0) return true;
            if ((style & NativeMethods.WS_SYSMENU) != 0) return true;

            NativeMethods.RECT capRect;
            if (NativeMethods.DwmGetWindowAttribute(
                hwnd,
                NativeMethods.DWMWA_CAPTION_BUTTON_BOUNDS,
                out capRect,
                System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.RECT))) == 0)
            {
                if (capRect.Width > 0 && capRect.Height > 0) return true;
            }

            return false;
        }

        public bool IsPointOnWindowTitleBar(IntPtr hwnd, Point screenPt, out bool isDarkTitleBar)
        {
            isDarkTitleBar = !IsSystemLightTheme();
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return false;

            NativeMethods.RECT extRect;
            if (!TryGetVisibleRect(hwnd, out extRect)) return false;

            float dpiScale = GetDpiScale(hwnd);
            int maxBarHeight = (int)Math.Round(46.0 * dpiScale);

            if (screenPt.X < extRect.Left || screenPt.X > extRect.Right ||
                screenPt.Y < extRect.Top || screenPt.Y > extRect.Top + maxBarHeight)
            {
                return false;
            }

            IntPtr hitResult;
            IntPtr lParam = new IntPtr(((screenPt.Y & 0xFFFF) << 16) | (screenPt.X & 0xFFFF));
            IntPtr ok = NativeMethods.SendMessageTimeout(
                hwnd,
                (uint)NativeMethods.WM_NCHITTEST,
                IntPtr.Zero,
                lParam,
                NativeMethods.SMTO_ABORTIFHUNG,
                25,
                out hitResult);

            bool onTitleBar = false;
            if (ok != IntPtr.Zero)
            {
                int ht = hitResult.ToInt32();
                if (ht == NativeMethods.HTCAPTION)
                {
                    onTitleBar = true;
                }
                else if (ht == NativeMethods.HTCLIENT && screenPt.Y <= extRect.Top + (int)Math.Round(42.0 * dpiScale))
                {
                    onTitleBar = true;
                }
            }
            else
            {
                onTitleBar = screenPt.Y <= extRect.Top + (int)Math.Round(40.0 * dpiScale);
            }

            if (onTitleBar)
            {
                isDarkTitleBar = DetectDarkTitleBar(hwnd, Math.Max(extRect.Left + 20, screenPt.X), extRect.Top + 6, 28);
            }

            return onTitleBar;
        }

        public bool TryCalculatePinBounds(IntPtr hwnd, out Rectangle pinBounds, out bool isDarkTitleBar)
        {
            pinBounds = Rectangle.Empty;
            isDarkTitleBar = !IsSystemLightTheme();

            NativeMethods.RECT winRect;
            if (!NativeMethods.GetWindowRect(hwnd, out winRect)) return false;

            NativeMethods.RECT extRect;
            if (!TryGetVisibleRect(hwnd, out extRect))
            {
                extRect = winRect;
            }

            float dpiScale = GetDpiScale(hwnd);
            long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE);

            int minLeft = 0;
            int minTop = 0;
            int barHeight = 0;
            bool resolvedExact = false;

            // 1. DWMWA_CAPTION_BUTTON_BOUNDS
            NativeMethods.RECT capRect;
            int hrCap = NativeMethods.DwmGetWindowAttribute(
                hwnd,
                NativeMethods.DWMWA_CAPTION_BUTTON_BOUNDS,
                out capRect,
                System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.RECT)));

            if (hrCap == 0 &&
                capRect.Width >= (int)(20 * dpiScale) &&
                capRect.Height >= (int)(16 * dpiScale) &&
                capRect.Height <= (int)(84 * dpiScale))
            {
                int candidateLeft = winRect.Left + capRect.Left;
                int candidateTop = winRect.Top + capRect.Top;
                if (candidateLeft > extRect.Left + (int)(40 * dpiScale) &&
                    candidateLeft <= extRect.Right &&
                    candidateTop >= extRect.Top - 4 &&
                    candidateTop <= extRect.Top + (int)(40 * dpiScale))
                {
                    minLeft = candidateLeft;
                    minTop = candidateTop;
                    barHeight = capRect.Height;
                    resolvedExact = true;
                }
            }

            // 2. WM_GETTITLEBARINFOEX
            if (!resolvedExact)
            {
                if (TryGetTitleBarMinimizeRect(hwnd, out minLeft, out minTop, out barHeight))
                {
                    if (minLeft > extRect.Left + (int)(40 * dpiScale) &&
                        minLeft <= extRect.Right &&
                        barHeight >= 14 &&
                        barHeight <= (int)(84 * dpiScale))
                    {
                        resolvedExact = true;
                    }
                }
            }

            // 3. Cached UI Automation lookup
            if (!resolvedExact)
            {
                UiaButtonCacheEntry cached;
                if (_uiaCache.TryGetValue(hwnd, out cached))
                {
                    bool sizeMatches = Math.Abs(cached.WindowWidth - extRect.Width) <= 2 &&
                                       Math.Abs(cached.WindowHeight - extRect.Height) <= 2;
                    bool fresh = (DateTime.UtcNow - cached.UpdatedAtUtc).TotalSeconds < 20;
                    if (cached.Found && sizeMatches)
                    {
                        minLeft = extRect.Right - cached.OffsetFromRight;
                        minTop = extRect.Top + cached.OffsetFromTop;
                        barHeight = cached.ButtonHeight;
                        resolvedExact = true;
                    }
                    else if (!sizeMatches || !fresh)
                    {
                        EnqueueUiaLookup(hwnd);
                    }
                }
                else
                {
                    EnqueueUiaLookup(hwnd);
                }
            }

            // 4. Geometric fallback
            if (!resolvedExact)
            {
                int buttonCount = 1;
                if ((style & NativeMethods.WS_MINIMIZEBOX) != 0 && (style & NativeMethods.WS_MAXIMIZEBOX) != 0)
                {
                    buttonCount = 3;
                }
                else if ((style & NativeMethods.WS_MINIMIZEBOX) != 0 || (style & NativeMethods.WS_MAXIMIZEBOX) != 0)
                {
                    buttonCount = 2;
                }

                int singleButtonWidth = (int)Math.Round(46.0 * dpiScale);
                minLeft = extRect.Right - (buttonCount * singleButtonWidth);
                minTop = extRect.Top;
                barHeight = (int)Math.Round(32.0 * dpiScale);
            }

            int btnHeight = Math.Max((int)Math.Round(22.0 * dpiScale), Math.Min((int)Math.Round(40.0 * dpiScale), barHeight));
            int btnWidth = Math.Max((int)Math.Round(28.0 * dpiScale), Math.Min((int)Math.Round(40.0 * dpiScale), (int)Math.Round(34.0 * dpiScale)));
            int gap = Math.Max(1, (int)Math.Round(2.0 * dpiScale));

            int appOffset = 0;
            if (_settings != null && _settings.AppOffsets.Count > 0)
            {
                string exe = GetProcessExeName(hwnd);
                appOffset = (int)Math.Round(_settings.GetOffset(exe) * dpiScale);
            }

            int btnX = minLeft - btnWidth - gap + appOffset;
            int btnY = minTop + Math.Max(0, (barHeight - btnHeight) / 2);

            int minAllowedX = extRect.Left + (int)Math.Round(36.0 * dpiScale);
            int maxAllowedX = extRect.Right - btnWidth - 2;
            if (btnX < minAllowedX) btnX = minAllowedX;
            if (btnX > maxAllowedX) btnX = maxAllowedX;

            if (maxAllowedX < minAllowedX)
            {
                return false;
            }

            pinBounds = new Rectangle(btnX, btnY, btnWidth, btnHeight);
            isDarkTitleBar = DetectDarkTitleBar(hwnd, btnX, btnY, btnHeight);
            return true;
        }

        public void ForgetWindow(IntPtr hwnd)
        {
            UiaButtonCacheEntry ignored;
            _uiaCache.TryRemove(hwnd, out ignored);
            byte ignoredPending;
            _uiaPending.TryRemove(hwnd, out ignoredPending);
        }

        private static bool TryGetVisibleRect(IntPtr hwnd, out NativeMethods.RECT rect)
        {
            int hr = NativeMethods.DwmGetWindowAttribute(
                hwnd,
                NativeMethods.DWMWA_EXTENDED_FRAME_BOUNDS,
                out rect,
                System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.RECT)));

            if (hr == 0 && rect.Width > 0 && rect.Height > 0)
            {
                return true;
            }
            return NativeMethods.GetWindowRect(hwnd, out rect);
        }

        private static bool TryGetTitleBarMinimizeRect(IntPtr hwnd, out int left, out int top, out int height)
        {
            left = 0;
            top = 0;
            height = 0;

            NativeMethods.TITLEBARINFOEX info = new NativeMethods.TITLEBARINFOEX();
            info.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.TITLEBARINFOEX));
            info.rgstate = new int[6];
            info.rgrect = new NativeMethods.RECT[6];

            IntPtr result;
            IntPtr ok = NativeMethods.SendMessageTimeout(
                hwnd,
                NativeMethods.WM_GETTITLEBARINFOEX,
                IntPtr.Zero,
                ref info,
                NativeMethods.SMTO_ABORTIFHUNG,
                25,
                out result);

            if (ok == IntPtr.Zero) return false;

            int minState = info.rgstate[2];
            NativeMethods.RECT minRect = info.rgrect[2];
            if ((minState & (NativeMethods.STATE_SYSTEM_INVISIBLE | NativeMethods.STATE_SYSTEM_OFFSCREEN)) == 0 &&
                minRect.Width > 10 && minRect.Height > 10)
            {
                left = minRect.Left;
                top = minRect.Top;
                height = minRect.Height;
                return true;
            }

            int closeState = info.rgstate[5];
            NativeMethods.RECT closeRect = info.rgrect[5];
            if ((closeState & (NativeMethods.STATE_SYSTEM_INVISIBLE | NativeMethods.STATE_SYSTEM_OFFSCREEN)) == 0 &&
                closeRect.Width > 10 && closeRect.Height > 10)
            {
                left = closeRect.Left;
                top = closeRect.Top;
                height = closeRect.Height;
                return true;
            }

            return false;
        }

        private static float GetDpiScale(IntPtr hwnd)
        {
            try
            {
                uint dpi = NativeMethods.GetDpiForWindow(hwnd);
                if (dpi >= 96)
                {
                    return dpi / 96.0f;
                }
            }
            catch
            {
                // Fallback
            }
            return 1.0f;
        }

        private static bool DetectDarkTitleBar(IntPtr hwnd, int btnX, int btnY, int btnHeight)
        {
            int sampleX = btnX - 5;
            int sampleY = btnY + Math.Max(3, btnHeight / 3);
            IntPtr hit = NativeMethods.WindowFromPoint(new NativeMethods.POINT(sampleX, sampleY));
            if (hit != IntPtr.Zero && NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT) == hwnd)
            {
                IntPtr screenDc = NativeMethods.GetDC(IntPtr.Zero);
                if (screenDc != IntPtr.Zero)
                {
                    try
                    {
                        uint pixel = NativeMethods.GetPixel(screenDc, sampleX, sampleY);
                        if (pixel != 0xFFFFFFFF)
                        {
                            int r = (int)(pixel & 0xFF);
                            int g = (int)((pixel >> 8) & 0xFF);
                            int b = (int)((pixel >> 16) & 0xFF);
                            double luminance = 0.299 * r + 0.587 * g + 0.114 * b;
                            return luminance < 135.0;
                        }
                    }
                    finally
                    {
                        NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                    }
                }
            }

            int darkAttr = 0;
            if (NativeMethods.DwmGetWindowAttribute(hwnd, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, out darkAttr, 4) == 0)
            {
                if (darkAttr != 0) return true;
            }

            return !IsSystemLightTheme();
        }

        private static bool IsSystemLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(
                    @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val is int)
                        {
                            return ((int)val) != 0;
                        }
                    }
                }
            }
            catch
            {
                // Ignore
            }
            return true;
        }

        private void EnqueueUiaLookup(IntPtr hwnd)
        {
            if (_disposed) return;
            if (_uiaPending.TryAdd(hwnd, 1))
            {
                _uiaQueue.Enqueue(hwnd);
                _uiaSignal.Set();
            }
        }

        private void UiaWorkerLoop()
        {
            while (!_disposed)
            {
                IntPtr hwnd;
                if (_uiaQueue.TryDequeue(out hwnd))
                {
                    byte ignored;
                    _uiaPending.TryRemove(hwnd, out ignored);
                    if (_disposed) break;

                    try
                    {
                        MeasureWindowViaUia(hwnd);
                    }
                    catch
                    {
                        // Window closed or timed out
                    }
                }
                else
                {
                    _uiaSignal.WaitOne(500);
                }
            }
        }

        private void MeasureWindowViaUia(IntPtr hwnd)
        {
            if (!NativeMethods.IsWindow(hwnd) || !NativeMethods.IsWindowVisible(hwnd) || NativeMethods.IsIconic(hwnd))
            {
                return;
            }

            NativeMethods.RECT extRect;
            if (!TryGetVisibleRect(hwnd, out extRect)) return;

            AutomationElement root = AutomationElement.FromHandle(hwnd);
            if (root == null) return;

            System.Windows.Rect minRect = System.Windows.Rect.Empty;
            System.Windows.Rect closeRect = System.Windows.Rect.Empty;

            int visited = 0;
            FindCaptionButtonsBounded(root, extRect, 0, ref visited, ref minRect, ref closeRect);

            System.Windows.Rect chosen = System.Windows.Rect.Empty;
            if (!minRect.IsEmpty)
            {
                chosen = minRect;
            }
            else if (!closeRect.IsEmpty)
            {
                long style = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_STYLE);
                int extraButtons = 0;
                if ((style & NativeMethods.WS_MINIMIZEBOX) != 0) extraButtons++;
                if ((style & NativeMethods.WS_MAXIMIZEBOX) != 0) extraButtons++;
                double stepWidth = closeRect.Width > 20 ? closeRect.Width : 46.0;
                chosen = new System.Windows.Rect(
                    closeRect.Left - (extraButtons * stepWidth),
                    closeRect.Top,
                    closeRect.Width,
                    closeRect.Height);
            }

            UiaButtonCacheEntry entry = new UiaButtonCacheEntry();
            entry.WindowWidth = extRect.Width;
            entry.WindowHeight = extRect.Height;
            entry.UpdatedAtUtc = DateTime.UtcNow;

            if (!chosen.IsEmpty && chosen.Width >= 12 && chosen.Height >= 12)
            {
                entry.Found = true;
                entry.OffsetFromRight = extRect.Right - (int)Math.Round(chosen.Left);
                entry.OffsetFromTop = (int)Math.Round(chosen.Top) - extRect.Top;
                entry.ButtonHeight = (int)Math.Round(chosen.Height);
            }
            else
            {
                entry.Found = false;
            }

            _uiaCache[hwnd] = entry;

            if (entry.Found && UiaMeasurementReady != null)
            {
                UiaMeasurementReady(hwnd);
            }
        }

        private static void FindCaptionButtonsBounded(
            AutomationElement node,
            NativeMethods.RECT extRect,
            int depth,
            ref int visited,
            ref System.Windows.Rect minRect,
            ref System.Windows.Rect closeRect)
        {
            if (visited >= 60 || depth > 5 || !minRect.IsEmpty) return;

            TreeWalker walker = TreeWalker.ControlViewWalker;
            AutomationElement child = null;
            try
            {
                child = walker.GetFirstChild(node);
            }
            catch
            {
                return;
            }

            while (child != null && visited < 60 && minRect.IsEmpty)
            {
                visited++;
                try
                {
                    ControlType ct = child.Current.ControlType;
                    if (ct != ControlType.Document)
                    {
                        System.Windows.Rect br = child.Current.BoundingRectangle;
                        bool inTopStrip = !br.IsEmpty && br.Top <= extRect.Top + 90 && br.Bottom >= extRect.Top - 4;

                        if (ct == ControlType.Button && inTopStrip && br.Right > extRect.Right - 280 && br.Width >= 14 && br.Width <= 80)
                        {
                            string aid = (child.Current.AutomationId ?? string.Empty).ToLowerInvariant();
                            string name = (child.Current.Name ?? string.Empty).ToLowerInvariant();

                            if (aid.Contains("minimize") || name.Contains("minimize") || name.Contains("minimizar"))
                            {
                                minRect = br;
                                return;
                            }
                            if (closeRect.IsEmpty && (aid.Contains("close") || name.Contains("close") || name.Contains("fechar")))
                            {
                                closeRect = br;
                            }
                        }

                        if (depth < 5 && (inTopStrip || br.IsEmpty || br.Top <= extRect.Top + 120))
                        {
                            FindCaptionButtonsBounded(child, extRect, depth + 1, ref visited, ref minRect, ref closeRect);
                        }
                    }
                }
                catch
                {
                    // Skip inaccessible UIA nodes
                }

                try
                {
                    child = walker.GetNextSibling(child);
                }
                catch
                {
                    break;
                }
            }
        }

        public void Dispose()
        {
            _disposed = true;
            _uiaSignal.Set();
        }
    }
}
