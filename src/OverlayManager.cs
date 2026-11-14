using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace PinTop
{
    internal sealed class PinnedWindowInfo
    {
        public IntPtr Hwnd;
        public string Title;
        public string ExeName;
        public int OpacityPercent;

        public override string ToString()
        {
            string baseText = string.IsNullOrEmpty(ExeName) ? Title : string.Format("{0} ({1})", Title, ExeName);
            if (OpacityPercent < 100)
            {
                return string.Format("{0} [{1}%]", baseText, OpacityPercent);
            }
            return baseText;
        }
    }

    internal sealed class OverlayManager : IDisposable
    {
        private sealed class OpacityState
        {
            public int Percent;
            public bool AddedLayeredStyle;
        }

        private readonly Control _uiDispatcher;
        private readonly AppSettings _settings;
        private readonly WindowPositioner _positioner;
        private readonly Dictionary<IntPtr, PinOverlayWindow> _overlays = new Dictionary<IntPtr, PinOverlayWindow>();
        private readonly Dictionary<IntPtr, OpacityState> _opacityStates = new Dictionary<IntPtr, OpacityState>();
        private readonly HashSet<IntPtr> _pinnedByUs = new HashSet<IntPtr>();
        private readonly HashSet<IntPtr> _autoPinEvaluated = new HashSet<IntPtr>();
        private readonly Timer _debounceTimer;
        private readonly Timer _sweepTimer;

        private readonly NativeMethods.WinEventDelegate _winEventProc;
        private readonly NativeMethods.LowLevelMouseProc _mouseProc;
        private readonly TitleBarQuickBar _quickBar;
        private IntPtr _hookSystem;
        private IntPtr _hookObject;
        private IntPtr _hookCloak;
        private IntPtr _mouseHook;

        private ContextMenuStrip _activePinMenu;
        private bool _enabled = true;
        private bool _showPinIcons = true;
        private bool _activeWindowOnly;
        private bool _disposed;

        public event Action<string> ElevationRequiredNotification;
        public event Action StateChanged;

        public bool Enabled
        {
            get { return _enabled; }
            set
            {
                if (_enabled == value) return;
                _enabled = value;
                if (_enabled)
                {
                    RefreshAll();
                }
                else
                {
                    _quickBar.HideBar();
                    ClearAllOverlays();
                }
                NotifyStateChanged();
            }
        }

        public bool ShowPinIcons
        {
            get { return _showPinIcons; }
            set
            {
                if (_showPinIcons == value) return;
                _showPinIcons = value;
                if (!_showPinIcons)
                {
                    ClearAllOverlays();
                }
                else if (_enabled)
                {
                    RefreshAll();
                }
                NotifyStateChanged();
            }
        }

        public bool ActiveWindowOnly
        {
            get { return _activeWindowOnly; }
            set
            {
                if (_activeWindowOnly == value) return;
                _activeWindowOnly = value;
                if (_enabled)
                {
                    RefreshAll();
                }
                NotifyStateChanged();
            }
        }

        public OverlayManager(Control uiDispatcher, AppSettings settings)
        {
            _uiDispatcher = uiDispatcher;
            _settings = settings;
            _enabled = settings.Enabled;
            _showPinIcons = settings.ShowPinIcons;
            _activeWindowOnly = settings.ActiveWindowOnly;

            uint ownPid = (uint)Process.GetCurrentProcess().Id;
            _positioner = new WindowPositioner(ownPid, _settings);
            _positioner.UiaMeasurementReady += OnUiaMeasurementReady;

            _quickBar = new TitleBarQuickBar(OnPinOverlayLeftClicked, OnPinOverlayRightClicked);

            _debounceTimer = new Timer();
            _debounceTimer.Interval = 25;
            _debounceTimer.Tick += OnDebounceTick;

            _sweepTimer = new Timer();
            _sweepTimer.Interval = 750;
            _sweepTimer.Tick += OnSweepTick;
            _sweepTimer.Start();

            _winEventProc = new NativeMethods.WinEventDelegate(WinEventCallback);
            _mouseProc = new NativeMethods.LowLevelMouseProc(LowLevelMouseCallback);
            InstallHooks();

            if (_enabled)
            {
                RefreshAll();
            }
        }

        private void InstallHooks()
        {
            uint flags = NativeMethods.WINEVENT_OUTOFCONTEXT | NativeMethods.WINEVENT_SKIPOWNPROCESS;
            _hookSystem = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_SYSTEM_FOREGROUND,
                NativeMethods.EVENT_SYSTEM_MINIMIZEEND,
                IntPtr.Zero,
                _winEventProc,
                0,
                0,
                flags);

            _hookObject = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_OBJECT_CREATE,
                NativeMethods.EVENT_OBJECT_LOCATIONCHANGE,
                IntPtr.Zero,
                _winEventProc,
                0,
                0,
                flags);

            _hookCloak = NativeMethods.SetWinEventHook(
                NativeMethods.EVENT_OBJECT_CLOAKED,
                NativeMethods.EVENT_OBJECT_UNCLOAKED,
                IntPtr.Zero,
                _winEventProc,
                0,
                0,
                flags);

            try
            {
                using (Process curProc = Process.GetCurrentProcess())
                using (ProcessModule curMod = curProc.MainModule)
                {
                    IntPtr hMod = curMod != null ? NativeMethods.GetModuleHandle(curMod.ModuleName) : IntPtr.Zero;
                    _mouseHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _mouseProc, hMod, 0);
                }
            }
            catch
            {
                _mouseHook = IntPtr.Zero;
            }
        }

        private IntPtr LowLevelMouseCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_disposed && _enabled)
            {
                int msg = wParam.ToInt32();
                if (msg == NativeMethods.WM_LBUTTONDOWN || msg == NativeMethods.WM_RBUTTONDOWN)
                {
                    if (_quickBar != null && _quickBar.IsBarVisible)
                    {
                        NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)
                            Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                        Point clickPt = new Point(info.pt.X, info.pt.Y);
                        if (!_quickBar.ScreenBounds.Contains(clickPt))
                        {
                            DispatchUi(delegate { _quickBar.HideBar(); });
                        }
                    }
                }
                else if (msg == NativeMethods.WM_RBUTTONUP)
                {
                    NativeMethods.MSLLHOOKSTRUCT info = (NativeMethods.MSLLHOOKSTRUCT)
                        Marshal.PtrToStructure(lParam, typeof(NativeMethods.MSLLHOOKSTRUCT));
                    Point pt = new Point(info.pt.X, info.pt.Y);
                    bool shiftHeld = (NativeMethods.GetAsyncKeyState(NativeMethods.VK_SHIFT) & 0x8000) != 0;
                    DispatchUi(delegate { HandleTitleBarRightClick(pt, shiftHeld); });
                }
            }

            return NativeMethods.CallNextHookEx(_mouseHook, nCode, wParam, lParam);
        }

        private void DispatchUi(Action action)
        {
            if (_disposed || _uiDispatcher == null || _uiDispatcher.IsDisposed || !_uiDispatcher.IsHandleCreated) return;
            try
            {
                _uiDispatcher.BeginInvoke(action);
            }
            catch
            {
                // Ignore during shutdown
            }
        }

        private void HandleTitleBarRightClick(Point screenPt, bool shiftHeld)
        {
            if (_disposed || !_enabled) return;
            if (!shiftHeld && !_settings.TitleBarContextMenu) return;

            IntPtr hit = NativeMethods.WindowFromPoint(new NativeMethods.POINT(screenPt.X, screenPt.Y));
            if (hit == IntPtr.Zero) return;

            IntPtr root = NativeMethods.GetAncestor(hit, NativeMethods.GA_ROOT);
            if (root == IntPtr.Zero) return;
            if (_quickBar != null && root == _quickBar.Handle) return;
            if (_overlays.ContainsKey(root) && hit == _overlays[root].Handle) return;

            if (!_positioner.IsEligibleWindow(root, false, root, null)) return;

            bool isDark;
            if (!_positioner.IsPointOnWindowTitleBar(root, screenPt, out isDark)) return;

            if (shiftHeld)
            {
                if (_quickBar != null) _quickBar.HideBar();
                OnPinOverlayRightClicked(root, screenPt);
            }
            else if (_quickBar != null)
            {
                bool isPinned = NativeMethods.IsWindowTopmost(root);
                _quickBar.ShowNearCursor(root, screenPt, isPinned, _settings.FormatPinHotkey(), isDark);
            }
        }

        private void WinEventCallback(
            IntPtr hWinEventHook,
            uint eventType,
            IntPtr hwnd,
            int idObject,
            int idChild,
            uint dwEventThread,
            uint dwmsEventTime)
        {
            if (_disposed || !_enabled) return;
            if (hwnd == IntPtr.Zero) return;

            if (eventType == NativeMethods.EVENT_OBJECT_DESTROY && idObject == NativeMethods.OBJID_WINDOW)
            {
                RemoveOverlay(hwnd);
                _positioner.ForgetWindow(hwnd);
                _pinnedByUs.Remove(hwnd);
                _autoPinEvaluated.Remove(hwnd);
                _opacityStates.Remove(hwnd);
                return;
            }

            if (eventType == NativeMethods.EVENT_OBJECT_LOCATIONCHANGE)
            {
                if (idObject == NativeMethods.OBJID_WINDOW && idChild == NativeMethods.CHILDID_SELF)
                {
                    if (_overlays.ContainsKey(hwnd))
                    {
                        UpdateSingleOverlay(hwnd);
                    }
                    else
                    {
                        ScheduleRefresh();
                    }
                }
                return;
            }

            if (idObject == NativeMethods.OBJID_WINDOW ||
                eventType == NativeMethods.EVENT_SYSTEM_FOREGROUND ||
                eventType == NativeMethods.EVENT_SYSTEM_MINIMIZESTART ||
                eventType == NativeMethods.EVENT_SYSTEM_MINIMIZEEND ||
                eventType == NativeMethods.EVENT_SYSTEM_MOVESIZEEND)
            {
                ScheduleRefresh();
            }
        }

        private void OnUiaMeasurementReady(IntPtr hwnd)
        {
            if (_disposed || !_enabled) return;
            try
            {
                if (_uiDispatcher != null && !_uiDispatcher.IsDisposed && _uiDispatcher.IsHandleCreated)
                {
                    _uiDispatcher.BeginInvoke((Action)(delegate
                    {
                        if (!_disposed && _enabled)
                        {
                            UpdateSingleOverlay(hwnd);
                        }
                    }));
                }
            }
            catch
            {
                // Ignore during shutdown
            }
        }

        private void ScheduleRefresh()
        {
            if (_disposed || !_enabled) return;
            _debounceTimer.Stop();
            _debounceTimer.Start();
        }

        private void OnDebounceTick(object sender, EventArgs e)
        {
            _debounceTimer.Stop();
            if (!_disposed && _enabled)
            {
                RefreshAll();
            }
        }

        private void OnSweepTick(object sender, EventArgs e)
        {
            if (_disposed || !_enabled) return;
            RefreshAll();
        }

        public void RefreshAll()
        {
            if (_disposed || !_enabled) return;

            IntPtr foreground = NativeMethods.GetForegroundWindow();
            string fullscreenMonitor = _settings.PauseOnFullscreen
                ? _positioner.GetFullscreenMonitorDevice(foreground)
                : null;

            List<IntPtr> eligibleWindows = new List<IntPtr>();

            NativeMethods.EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (_positioner.IsEligibleWindow(hwnd, _activeWindowOnly, foreground, fullscreenMonitor))
                {
                    eligibleWindows.Add(hwnd);
                }
                return true;
            }, IntPtr.Zero);

            HashSet<IntPtr> eligibleSet = new HashSet<IntPtr>(eligibleWindows);

            List<IntPtr> toRemove = new List<IntPtr>();
            foreach (KeyValuePair<IntPtr, PinOverlayWindow> kv in _overlays)
            {
                if (!eligibleSet.Contains(kv.Key))
                {
                    toRemove.Add(kv.Key);
                }
            }
            foreach (IntPtr hwnd in toRemove)
            {
                RemoveOverlay(hwnd);
                if (!NativeMethods.IsWindow(hwnd))
                {
                    _positioner.ForgetWindow(hwnd);
                    _pinnedByUs.Remove(hwnd);
                    _autoPinEvaluated.Remove(hwnd);
                    _opacityStates.Remove(hwnd);
                }
            }

            IntPtr[] allOverlayHandles = CollectOverlayHandles();

            foreach (IntPtr hwnd in eligibleWindows)
            {
                EvaluateAutoPinIfNew(hwnd);
                if (_showPinIcons)
                {
                    UpdateOrCreateOverlay(hwnd, allOverlayHandles);
                }
            }
        }

        private void EvaluateAutoPinIfNew(IntPtr hwnd)
        {
            if (_autoPinEvaluated.Contains(hwnd)) return;
            _autoPinEvaluated.Add(hwnd);

            if (_settings.AutoPinApps.Count == 0) return;
            string exe = _positioner.GetProcessExeName(hwnd);
            if (_settings.IsAutoPin(exe) && !NativeMethods.IsWindowTopmost(hwnd))
            {
                ToggleAlwaysOnTop(hwnd);
            }
        }

        private void UpdateSingleOverlay(IntPtr hwnd)
        {
            if (_disposed || !_enabled || !_showPinIcons) return;
            IntPtr foreground = NativeMethods.GetForegroundWindow();
            string fullscreenMonitor = _settings.PauseOnFullscreen
                ? _positioner.GetFullscreenMonitorDevice(foreground)
                : null;

            if (!_positioner.IsEligibleWindow(hwnd, _activeWindowOnly, foreground, fullscreenMonitor))
            {
                RemoveOverlay(hwnd);
                return;
            }

            IntPtr[] allOverlayHandles = CollectOverlayHandles();
            UpdateOrCreateOverlay(hwnd, allOverlayHandles);
        }

        private void UpdateOrCreateOverlay(IntPtr hwnd, IntPtr[] allOverlayHandles)
        {
            if (!_showPinIcons) return;
            Rectangle pinBounds;
            bool isDark;
            if (!_positioner.TryCalculatePinBounds(hwnd, out pinBounds, out isDark))
            {
                RemoveOverlay(hwnd);
                return;
            }

            PinOverlayWindow overlay;
            if (!_overlays.TryGetValue(hwnd, out overlay))
            {
                overlay = new PinOverlayWindow(
                    hwnd,
                    OnPinOverlayLeftClicked,
                    OnPinOverlayRightClicked,
                    OnPinOverlayMouseWheel);
                _overlays[hwnd] = overlay;
                allOverlayHandles = CollectOverlayHandles();
            }

            bool isPinned = NativeMethods.IsWindowTopmost(hwnd);
            if (isPinned)
            {
                _pinnedByUs.Add(hwnd);
            }

            int opacityPercent = GetWindowOpacityPercent(hwnd);
            string shortcutHint = _settings.FormatPinHotkey();
            overlay.UpdateState(pinBounds, isPinned, opacityPercent, shortcutHint, isDark, allOverlayHandles);
        }

        private IntPtr[] CollectOverlayHandles()
        {
            IntPtr[] handles = new IntPtr[_overlays.Count];
            int idx = 0;
            foreach (PinOverlayWindow overlay in _overlays.Values)
            {
                handles[idx++] = overlay.Handle;
            }
            return handles;
        }

        private void RemoveOverlay(IntPtr hwnd)
        {
            PinOverlayWindow overlay;
            if (_overlays.TryGetValue(hwnd, out overlay))
            {
                _overlays.Remove(hwnd);
                overlay.HideOverlay();
                overlay.Dispose();
            }
        }

        private void ClearAllOverlays()
        {
            _debounceTimer.Stop();
            foreach (PinOverlayWindow overlay in _overlays.Values)
            {
                overlay.HideOverlay();
                overlay.Dispose();
            }
            _overlays.Clear();
        }

        private void OnPinOverlayLeftClicked(IntPtr hwnd)
        {
            ToggleAlwaysOnTop(hwnd);
        }

        private void OnPinOverlayMouseWheel(IntPtr hwnd, int wheelDelta)
        {
            int current = GetWindowOpacityPercent(hwnd);
            int step = wheelDelta > 0 ? 10 : -10;
            int next = Math.Max(30, Math.Min(100, current + step));

            if (next != current && SetWindowOpacity(hwnd, next))
            {
                PinOverlayWindow overlay;
                if (_overlays.TryGetValue(hwnd, out overlay))
                {
                    UpdateSingleOverlay(hwnd);
                    overlay.ShowTransientTooltip(string.Format(Strings.OpacityTooltip, next));
                }
                NotifyStateChanged();
            }
        }

        private void OnPinOverlayRightClicked(IntPtr hwnd, Point screenPoint)
        {
            if (_disposed || !NativeMethods.IsWindow(hwnd)) return;

            if (_activePinMenu != null)
            {
                _activePinMenu.Close();
                _activePinMenu.Dispose();
                _activePinMenu = null;
            }

            string exeName = _positioner.GetProcessExeName(hwnd);
            bool hasExe = !string.IsNullOrEmpty(exeName);
            bool isPinned = NativeMethods.IsWindowTopmost(hwnd);
            int currentOpacity = GetWindowOpacityPercent(hwnd);
            int currentOffset = hasExe ? _settings.GetOffset(exeName) : 0;
            bool isAutoPin = hasExe && _settings.IsAutoPin(exeName);

            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem itemPin = new ToolStripMenuItem(
                isPinned ? Strings.PinMenuUnpin : Strings.PinMenuPin);
            itemPin.Font = new Font(menu.Font, FontStyle.Bold);
            string shortcutText = _settings.FormatPinHotkey();
            if (!string.IsNullOrEmpty(shortcutText) && shortcutText != Strings.Disabled)
            {
                itemPin.ShortcutKeyDisplayString = shortcutText;
            }
            itemPin.Click += delegate { ToggleAlwaysOnTop(hwnd); };
            menu.Items.Add(itemPin);

            ToolStripMenuItem itemOpacity = new ToolStripMenuItem(
                string.Format(Strings.PinMenuOpacity, currentOpacity));
            int[] presets = new int[] { 100, 85, 70, 55, 40 };
            foreach (int pct in presets)
            {
                int targetPct = pct;
                ToolStripMenuItem opt = new ToolStripMenuItem(
                    targetPct == 100 ? Strings.PinMenuOpacityNormal : string.Format("{0}%", targetPct));
                opt.Checked = currentOpacity == targetPct;
                opt.Click += delegate
                {
                    if (SetWindowOpacity(hwnd, targetPct))
                    {
                        UpdateSingleOverlay(hwnd);
                        NotifyStateChanged();
                    }
                };
                itemOpacity.DropDownItems.Add(opt);
            }
            menu.Items.Add(itemOpacity);

            if (hasExe)
            {
                menu.Items.Add(new ToolStripSeparator());

                ToolStripMenuItem itemAutoPin = new ToolStripMenuItem(
                    string.Format(Strings.PinMenuAutoPin, exeName));
                itemAutoPin.Checked = isAutoPin;
                itemAutoPin.Click += delegate
                {
                    bool next = !isAutoPin;
                    _settings.SetAutoPin(exeName, next);
                    if (next && !NativeMethods.IsWindowTopmost(hwnd))
                    {
                        ToggleAlwaysOnTop(hwnd);
                    }
                    NotifyStateChanged();
                };
                menu.Items.Add(itemAutoPin);

                ToolStripMenuItem itemOffset = new ToolStripMenuItem(
                    currentOffset == 0
                        ? string.Format(Strings.PinMenuAdjustPos, exeName)
                        : string.Format(Strings.PinMenuAdjustPosVal, exeName, currentOffset));

                ToolStripMenuItem offLeftSmall = new ToolStripMenuItem(Strings.PinMenuMoveLeftSmall);
                offLeftSmall.Click += delegate
                {
                    _settings.AdjustOffset(exeName, -12);
                    RefreshAll();
                    NotifyStateChanged();
                };
                ToolStripMenuItem offLeftBig = new ToolStripMenuItem(Strings.PinMenuMoveLeftBig);
                offLeftBig.Click += delegate
                {
                    _settings.AdjustOffset(exeName, -32);
                    RefreshAll();
                    NotifyStateChanged();
                };
                ToolStripMenuItem offRightSmall = new ToolStripMenuItem(Strings.PinMenuMoveRightSmall);
                offRightSmall.Click += delegate
                {
                    _settings.AdjustOffset(exeName, 12);
                    RefreshAll();
                    NotifyStateChanged();
                };
                ToolStripMenuItem offReset = new ToolStripMenuItem(Strings.PinMenuResetPos);
                offReset.Enabled = currentOffset != 0;
                offReset.Click += delegate
                {
                    _settings.ResetOffset(exeName);
                    RefreshAll();
                    NotifyStateChanged();
                };

                itemOffset.DropDownItems.Add(offLeftSmall);
                itemOffset.DropDownItems.Add(offLeftBig);
                itemOffset.DropDownItems.Add(offRightSmall);
                itemOffset.DropDownItems.Add(new ToolStripSeparator());
                itemOffset.DropDownItems.Add(offReset);
                menu.Items.Add(itemOffset);

                ToolStripMenuItem itemExclude = new ToolStripMenuItem(
                    string.Format(Strings.PinMenuHideApp, exeName));
                itemExclude.Click += delegate
                {
                    _settings.SetExcluded(exeName, true);
                    RefreshAll();
                    NotifyStateChanged();
                };
                menu.Items.Add(itemExclude);
            }

            _activePinMenu = menu;
            if (_uiDispatcher != null && _uiDispatcher.IsHandleCreated)
            {
                NativeMethods.SetForegroundWindow(_uiDispatcher.Handle);
            }
            menu.Show(screenPoint);
        }

        public int GetWindowOpacityPercent(IntPtr hwnd)
        {
            OpacityState st;
            if (_opacityStates.TryGetValue(hwnd, out st))
            {
                return st.Percent;
            }
            return 100;
        }

        public bool SetWindowOpacity(IntPtr hwnd, int percent)
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return false;
            if (percent < 30) percent = 30;
            if (percent > 100) percent = 100;

            OpacityState state;
            if (!_opacityStates.TryGetValue(hwnd, out state))
            {
                state = new OpacityState();
                state.Percent = 100;
                state.AddedLayeredStyle = false;
            }

            if (percent == 100)
            {
                if (_opacityStates.ContainsKey(hwnd))
                {
                    NativeMethods.SetLayeredWindowAttributes(hwnd, 0, 255, NativeMethods.LWA_ALPHA);
                    if (state.AddedLayeredStyle)
                    {
                        long ex = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
                        NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, ex & ~((long)NativeMethods.WS_EX_LAYERED));
                    }
                    _opacityStates.Remove(hwnd);
                }
                return true;
            }

            long currentEx = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
            if ((currentEx & NativeMethods.WS_EX_LAYERED) == 0)
            {
                NativeMethods.SetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE, currentEx | NativeMethods.WS_EX_LAYERED);
                long checkEx = NativeMethods.GetWindowLongPtr(hwnd, NativeMethods.GWL_EXSTYLE);
                if ((checkEx & NativeMethods.WS_EX_LAYERED) == 0)
                {
                    int errStyle = Marshal.GetLastWin32Error();
                    if (errStyle == 5 && ElevationRequiredNotification != null)
                    {
                        ElevationRequiredNotification(NativeMethods.GetWindowTitle(hwnd));
                    }
                    return false;
                }
                state.AddedLayeredStyle = true;
            }

            byte alpha = (byte)Math.Round(percent * 255.0 / 100.0);
            bool ok = NativeMethods.SetLayeredWindowAttributes(hwnd, 0, alpha, NativeMethods.LWA_ALPHA);
            if (!ok)
            {
                int errAttr = Marshal.GetLastWin32Error();
                if (errAttr == 5 && ElevationRequiredNotification != null)
                {
                    ElevationRequiredNotification(NativeMethods.GetWindowTitle(hwnd));
                }
                return false;
            }

            state.Percent = percent;
            _opacityStates[hwnd] = state;
            return true;
        }

        public bool ToggleAlwaysOnTop(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !NativeMethods.IsWindow(hwnd)) return false;

            bool wasTopmost = NativeMethods.IsWindowTopmost(hwnd);
            IntPtr targetZ = wasTopmost ? NativeMethods.HWND_NOTOPMOST : NativeMethods.HWND_TOPMOST;

            bool ok = NativeMethods.SetWindowPos(
                hwnd,
                targetZ,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

            int err = Marshal.GetLastWin32Error();
            bool nowTopmost = NativeMethods.IsWindowTopmost(hwnd);

            if (!ok || nowTopmost == wasTopmost)
            {
                if (err == 5 && ElevationRequiredNotification != null)
                {
                    string title = NativeMethods.GetWindowTitle(hwnd);
                    ElevationRequiredNotification(title);
                }
                return false;
            }

            if (nowTopmost)
            {
                _pinnedByUs.Add(hwnd);
            }
            else
            {
                _pinnedByUs.Remove(hwnd);
                // Restore full opacity cleanly when unpinning
                if (_opacityStates.ContainsKey(hwnd))
                {
                    SetWindowOpacity(hwnd, 100);
                }
            }

            if (_enabled)
            {
                UpdateSingleOverlay(hwnd);
            }
            NotifyStateChanged();
            return true;
        }

        public void ToggleForegroundWindow()
        {
            IntPtr fg = NativeMethods.GetForegroundWindow();
            if (fg == IntPtr.Zero) return;
            if (!_positioner.IsEligibleWindow(fg, false, fg, null)) return;
            ToggleAlwaysOnTop(fg);
        }

        public int UnpinAllWindows()
        {
            int count = 0;
            List<PinnedWindowInfo> pinned = GetPinnedWindows();
            foreach (PinnedWindowInfo item in pinned)
            {
                bool ok = NativeMethods.SetWindowPos(
                    item.Hwnd,
                    NativeMethods.HWND_NOTOPMOST,
                    0, 0, 0, 0,
                    NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE);

                if (ok && !NativeMethods.IsWindowTopmost(item.Hwnd))
                {
                    _pinnedByUs.Remove(item.Hwnd);
                    SetWindowOpacity(item.Hwnd, 100);
                    count++;
                }
            }

            if (_enabled)
            {
                RefreshAll();
            }
            NotifyStateChanged();
            return count;
        }

        public List<PinnedWindowInfo> GetPinnedWindows()
        {
            List<PinnedWindowInfo> list = new List<PinnedWindowInfo>();
            IntPtr fg = NativeMethods.GetForegroundWindow();

            NativeMethods.EnumWindows(delegate(IntPtr hwnd, IntPtr lParam)
            {
                if (NativeMethods.IsWindowTopmost(hwnd) &&
                    (_pinnedByUs.Contains(hwnd) || _positioner.IsEligibleWindow(hwnd, false, fg, null)))
                {
                    if (_positioner.IsEligibleWindow(hwnd, false, fg, null))
                    {
                        string title = NativeMethods.GetWindowTitle(hwnd);
                        if (string.IsNullOrEmpty(title))
                        {
                            title = Strings.UntitledWindow;
                        }
                        PinnedWindowInfo info = new PinnedWindowInfo();
                        info.Hwnd = hwnd;
                        info.Title = title;
                        info.ExeName = _positioner.GetProcessExeName(hwnd);
                        info.OpacityPercent = GetWindowOpacityPercent(hwnd);
                        list.Add(info);
                    }
                }
                return true;
            }, IntPtr.Zero);

            return list;
        }

        private void RestoreAllOpacities()
        {
            List<IntPtr> keys = new List<IntPtr>(_opacityStates.Keys);
            foreach (IntPtr hwnd in keys)
            {
                if (NativeMethods.IsWindow(hwnd))
                {
                    SetWindowOpacity(hwnd, 100);
                }
            }
            _opacityStates.Clear();
        }

        private void NotifyStateChanged()
        {
            if (StateChanged != null)
            {
                StateChanged();
            }
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;

            _debounceTimer.Stop();
            _debounceTimer.Dispose();
            _sweepTimer.Stop();
            _sweepTimer.Dispose();

            if (_activePinMenu != null)
            {
                _activePinMenu.Dispose();
                _activePinMenu = null;
            }

            if (_hookSystem != IntPtr.Zero) NativeMethods.UnhookWinEvent(_hookSystem);
            if (_hookObject != IntPtr.Zero) NativeMethods.UnhookWinEvent(_hookObject);
            if (_hookCloak != IntPtr.Zero) NativeMethods.UnhookWinEvent(_hookCloak);
            if (_mouseHook != IntPtr.Zero) NativeMethods.UnhookWindowsHookEx(_mouseHook);

            if (_quickBar != null) _quickBar.Dispose();
            RestoreAllOpacities();
            ClearAllOverlays();
            _positioner.Dispose();
        }
    }
}
