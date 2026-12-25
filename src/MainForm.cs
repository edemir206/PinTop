using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Security.Principal;
using System.Windows.Forms;

namespace PinTop
{
    internal sealed class MainForm : Form
    {
        private const int HotkeyToggleForeground = 1001;
        private const int HotkeyToggleEnabled = 1002;
        private const uint VkP = 0x50;

        private readonly uint _showPanelMessage;
        private readonly uint _taskbarCreatedMessage;
        private readonly AppSettings _settings;
        private readonly OverlayManager _overlayManager;
        private readonly NotifyIcon _trayIcon;

        private ToolStripMenuItem _menuToggleEnabled;
        private ToolStripMenuItem _menuShowPinIcons;
        private ToolStripMenuItem _menuTitleBarMenu;
        private ToolStripMenuItem _menuActiveOnly;
        private ToolStripMenuItem _menuPauseFullscreen;
        private ToolStripMenuItem _menuHotkeys;
        private ToolStripMenuItem _menuUnpinAll;
        private ToolStripMenuItem _menuAppRules;
        private ToolStripMenuItem _menuOpenPanel;
        private ToolStripMenuItem _menuLanguage;
        private ToolStripMenuItem _menuLangAuto;
        private ToolStripMenuItem _menuLangEn;
        private ToolStripMenuItem _menuLangPt;
        private ToolStripMenuItem _menuLangEs;
        private ToolStripMenuItem _menuLangZhCn;
        private ToolStripMenuItem _menuStartWithWindows;
        private ToolStripMenuItem _menuRunAsAdmin;
        private ToolStripMenuItem _menuExit;

        private Label _lblSubtitle;
        private Label _lblStatusBadge;
        private Button _btnToggleEnabled;
        private CheckBox _chkShowPinIcons;
        private CheckBox _chkTitleBarMenu;
        private CheckBox _chkActiveWindowOnly;
        private CheckBox _chkPauseFullscreen;
        private CheckBox _chkHotkeys;
        private Label _lblHotkey;
        private TextBox _txtPinHotkey;
        private Button _btnChangeHotkey;
        private Button _btnResetHotkey;
        private CheckBox _chkStartWithWindows;
        private Label _lblLanguage;
        private ComboBox _cmbLanguage;
        private Label _lblTip;
        private Label _lblPinned;
        private ListBox _lstPinnedWindows;
        private Button _btnUnpinSelected;
        private Button _btnUnpinAll;
        private Button _btnAppRules;
        private Button _btnMinimizeTray;
        private Button _btnRunAsAdmin;
        private Button _btnExit;

        private Icon _iconActive;
        private Icon _iconDisabled;
        private bool _allowShow;
        private bool _isExiting;
        private bool _suppressUiEvents;
        private bool _isRecordingHotkey;

        public MainForm(uint showPanelMessage)
        {
            _showPanelMessage = showPanelMessage;
            _taskbarCreatedMessage = NativeMethods.RegisterWindowMessage("TaskbarCreated");
            _settings = AppSettings.Load();

            _iconActive = LoadAppIcon() ?? CreateTrayIcon(true);
            _iconDisabled = CreateTrayIcon(false);

            InitializeWindowProperties();
            InitializeControls();

            _trayIcon = new NotifyIcon();
            _trayIcon.ContextMenuStrip = BuildContextMenu();
            _trayIcon.MouseClick += OnTrayMouseClick;
            _trayIcon.DoubleClick += OnTrayDoubleClick;
            _trayIcon.Visible = true;

            IntPtr h = Handle;

            _overlayManager = new OverlayManager(this, _settings);
            _overlayManager.ElevationRequiredNotification += OnElevationRequired;
            _overlayManager.StateChanged += OnOverlayStateChanged;

            ApplyHotkeys();
            SyncUiState();

            if (_settings.ShowFirstRunBalloon)
            {
                _settings.ShowFirstRunBalloon = false;
                _settings.Save();
                _trayIcon.ShowBalloonTip(
                    4500,
                    Strings.FirstRunTitle,
                    string.Format(Strings.FirstRunBody, _settings.FormatPinHotkey()),
                    ToolTipIcon.Info);
            }
        }

        protected override void SetVisibleCore(bool value)
        {
            if (!_allowShow)
            {
                value = false;
                if (!IsHandleCreated) CreateHandle();
            }
            base.SetVisibleCore(value);
        }

        private void InitializeWindowProperties()
        {
            Text = Strings.WindowTitle;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = true;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(472, 578);
            Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            BackColor = Color.FromArgb(245, 247, 250);
            ForeColor = Color.FromArgb(30, 34, 40);
            ShowInTaskbar = true;
            Icon = _iconActive;
        }

        private void InitializeControls()
        {
            Panel headerPanel = new Panel();
            headerPanel.Dock = DockStyle.Top;
            headerPanel.Height = 64;
            headerPanel.BackColor = Color.FromArgb(24, 30, 42);
            headerPanel.Padding = new Padding(16, 12, 16, 12);

            Label lblTitle = new Label();
            lblTitle.Text = "PinTop";
            lblTitle.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            lblTitle.ForeColor = Color.White;
            lblTitle.AutoSize = true;
            lblTitle.Location = new Point(16, 10);

            _lblSubtitle = new Label();
            _lblSubtitle.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _lblSubtitle.ForeColor = Color.FromArgb(180, 192, 210);
            _lblSubtitle.AutoSize = true;
            _lblSubtitle.UseMnemonic = false;
            _lblSubtitle.Location = new Point(18, 36);

            _lblStatusBadge = new Label();
            _lblStatusBadge.AutoSize = false;
            _lblStatusBadge.Size = new Size(106, 26);
            _lblStatusBadge.Location = new Point(348, 19);
            _lblStatusBadge.TextAlign = ContentAlignment.MiddleCenter;
            _lblStatusBadge.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
            _lblStatusBadge.ForeColor = Color.White;

            headerPanel.Controls.Add(lblTitle);
            headerPanel.Controls.Add(_lblSubtitle);
            headerPanel.Controls.Add(_lblStatusBadge);

            _btnToggleEnabled = new Button();
            _btnToggleEnabled.Location = new Point(16, 78);
            _btnToggleEnabled.Size = new Size(440, 38);
            _btnToggleEnabled.FlatStyle = FlatStyle.Flat;
            _btnToggleEnabled.FlatAppearance.BorderSize = 0;
            _btnToggleEnabled.Font = new Font("Segoe UI", 10f, FontStyle.Bold);
            _btnToggleEnabled.ForeColor = Color.White;
            _btnToggleEnabled.Cursor = Cursors.Hand;
            _btnToggleEnabled.Click += delegate { ToggleEnabled(); };

            _chkShowPinIcons = new CheckBox();
            _chkShowPinIcons.Location = new Point(18, 124);
            _chkShowPinIcons.Size = new Size(436, 24);
            _chkShowPinIcons.CheckedChanged += OnShowPinIconsCheckedChanged;

            _chkActiveWindowOnly = new CheckBox();
            _chkActiveWindowOnly.Location = new Point(36, 148);
            _chkActiveWindowOnly.Size = new Size(418, 24);
            _chkActiveWindowOnly.CheckedChanged += OnActiveOnlyCheckedChanged;

            _chkTitleBarMenu = new CheckBox();
            _chkTitleBarMenu.Location = new Point(18, 174);
            _chkTitleBarMenu.Size = new Size(436, 24);
            _chkTitleBarMenu.CheckedChanged += OnTitleBarMenuCheckedChanged;

            _chkPauseFullscreen = new CheckBox();
            _chkPauseFullscreen.Location = new Point(18, 200);
            _chkPauseFullscreen.Size = new Size(436, 24);
            _chkPauseFullscreen.CheckedChanged += OnPauseFullscreenCheckedChanged;

            _chkHotkeys = new CheckBox();
            _chkHotkeys.Location = new Point(18, 226);
            _chkHotkeys.Size = new Size(436, 24);
            _chkHotkeys.CheckedChanged += OnHotkeysCheckedChanged;

            _lblHotkey = new Label();
            _lblHotkey.Location = new Point(36, 256);
            _lblHotkey.AutoSize = true;

            _txtPinHotkey = new TextBox();
            _txtPinHotkey.Location = new Point(176, 252);
            _txtPinHotkey.Size = new Size(128, 24);
            _txtPinHotkey.ReadOnly = true;
            _txtPinHotkey.TextAlign = HorizontalAlignment.Center;
            _txtPinHotkey.BackColor = Color.White;
            _txtPinHotkey.Cursor = Cursors.Hand;
            _txtPinHotkey.Click += delegate { StartRecordingHotkey(); };
            _txtPinHotkey.KeyDown += OnHotkeyTextKeyDown;
            _txtPinHotkey.LostFocus += delegate { StopRecordingHotkey(false); };

            _btnChangeHotkey = new Button();
            _btnChangeHotkey.Location = new Point(310, 251);
            _btnChangeHotkey.Size = new Size(70, 26);
            _btnChangeHotkey.FlatStyle = FlatStyle.System;
            _btnChangeHotkey.Click += delegate { StartRecordingHotkey(); };

            _btnResetHotkey = new Button();
            _btnResetHotkey.Location = new Point(386, 251);
            _btnResetHotkey.Size = new Size(70, 26);
            _btnResetHotkey.FlatStyle = FlatStyle.System;
            _btnResetHotkey.Click += delegate { ResetPinHotkey(); };

            _chkStartWithWindows = new CheckBox();
            _chkStartWithWindows.Location = new Point(18, 286);
            _chkStartWithWindows.Size = new Size(240, 24);
            _chkStartWithWindows.CheckedChanged += OnStartWithWindowsCheckedChanged;

            _lblLanguage = new Label();
            _lblLanguage.Location = new Point(268, 289);
            _lblLanguage.AutoSize = true;

            _cmbLanguage = new ComboBox();
            _cmbLanguage.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbLanguage.Location = new Point(338, 285);
            _cmbLanguage.Size = new Size(118, 24);
            _cmbLanguage.Items.Add(new LanguageOption("auto", Strings.MenuLangAuto));
            _cmbLanguage.Items.Add(new LanguageOption("en", "English"));
            _cmbLanguage.Items.Add(new LanguageOption("pt", "Português"));
            _cmbLanguage.Items.Add(new LanguageOption("es", "Español"));
            _cmbLanguage.Items.Add(new LanguageOption("zh-cn", "简体中文"));
            _cmbLanguage.SelectedIndexChanged += OnLanguageComboChanged;

            _lblTip = new Label();
            _lblTip.Font = new Font("Segoe UI", 8.1f, FontStyle.Italic);
            _lblTip.ForeColor = Color.FromArgb(90, 100, 115);
            _lblTip.Location = new Point(18, 318);
            _lblTip.Size = new Size(438, 18);

            _lblPinned = new Label();
            _lblPinned.Font = new Font("Segoe UI", 9f, FontStyle.Bold);
            _lblPinned.Location = new Point(16, 344);
            _lblPinned.AutoSize = true;

            _lstPinnedWindows = new ListBox();
            _lstPinnedWindows.Location = new Point(16, 366);
            _lstPinnedWindows.Size = new Size(440, 98);
            _lstPinnedWindows.BorderStyle = BorderStyle.FixedSingle;

            _btnUnpinSelected = new Button();
            _btnUnpinSelected.Location = new Point(16, 474);
            _btnUnpinSelected.Size = new Size(150, 30);
            _btnUnpinSelected.FlatStyle = FlatStyle.System;
            _btnUnpinSelected.Click += OnUnpinSelectedClick;

            _btnUnpinAll = new Button();
            _btnUnpinAll.Location = new Point(172, 474);
            _btnUnpinAll.Size = new Size(134, 30);
            _btnUnpinAll.FlatStyle = FlatStyle.System;
            _btnUnpinAll.Click += delegate { _overlayManager.UnpinAllWindows(); };

            _btnAppRules = new Button();
            _btnAppRules.Location = new Point(312, 474);
            _btnAppRules.Size = new Size(144, 30);
            _btnAppRules.FlatStyle = FlatStyle.System;
            _btnAppRules.Click += OnOpenAppRulesClick;

            _btnMinimizeTray = new Button();
            _btnMinimizeTray.Location = new Point(16, 522);
            _btnMinimizeTray.Size = new Size(172, 30);
            _btnMinimizeTray.FlatStyle = FlatStyle.System;
            _btnMinimizeTray.Click += delegate { HideToTray(); };

            _btnRunAsAdmin = new Button();
            _btnRunAsAdmin.Location = new Point(196, 522);
            _btnRunAsAdmin.Size = new Size(156, 30);
            _btnRunAsAdmin.FlatStyle = FlatStyle.System;
            _btnRunAsAdmin.Visible = !IsRunningAsAdmin();
            _btnRunAsAdmin.Click += delegate { RelaunchAsAdmin(); };

            _btnExit = new Button();
            _btnExit.Location = new Point(360, 522);
            _btnExit.Size = new Size(96, 30);
            _btnExit.FlatStyle = FlatStyle.System;
            _btnExit.Click += delegate { ExitApplication(); };

            Controls.Add(headerPanel);
            Controls.Add(_btnToggleEnabled);
            Controls.Add(_chkShowPinIcons);
            Controls.Add(_chkActiveWindowOnly);
            Controls.Add(_chkTitleBarMenu);
            Controls.Add(_chkPauseFullscreen);
            Controls.Add(_chkHotkeys);
            Controls.Add(_lblHotkey);
            Controls.Add(_txtPinHotkey);
            Controls.Add(_btnChangeHotkey);
            Controls.Add(_btnResetHotkey);
            Controls.Add(_chkStartWithWindows);
            Controls.Add(_lblLanguage);
            Controls.Add(_cmbLanguage);
            Controls.Add(_lblTip);
            Controls.Add(_lblPinned);
            Controls.Add(_lstPinnedWindows);
            Controls.Add(_btnUnpinSelected);
            Controls.Add(_btnUnpinAll);
            Controls.Add(_btnAppRules);
            Controls.Add(_btnMinimizeTray);
            Controls.Add(_btnRunAsAdmin);
            Controls.Add(_btnExit);
        }

        private ContextMenuStrip BuildContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            _menuToggleEnabled = new ToolStripMenuItem();
            _menuToggleEnabled.CheckOnClick = false;
            _menuToggleEnabled.Font = new Font(menu.Font, FontStyle.Bold);
            _menuToggleEnabled.Click += delegate { ToggleEnabled(); };

            _menuShowPinIcons = new ToolStripMenuItem();
            _menuShowPinIcons.Click += delegate { ToggleShowPinIcons(); };

            _menuTitleBarMenu = new ToolStripMenuItem();
            _menuTitleBarMenu.Click += delegate { ToggleTitleBarMenu(); };

            _menuActiveOnly = new ToolStripMenuItem();
            _menuActiveOnly.Click += delegate { ToggleActiveWindowOnly(); };

            _menuPauseFullscreen = new ToolStripMenuItem();
            _menuPauseFullscreen.Click += delegate { TogglePauseFullscreen(); };

            _menuHotkeys = new ToolStripMenuItem();
            _menuHotkeys.Click += delegate { ToggleHotkeys(); };

            _menuUnpinAll = new ToolStripMenuItem();
            _menuUnpinAll.Click += delegate { _overlayManager.UnpinAllWindows(); };

            _menuAppRules = new ToolStripMenuItem();
            _menuAppRules.Click += OnOpenAppRulesClick;

            _menuOpenPanel = new ToolStripMenuItem();
            _menuOpenPanel.Click += delegate { ShowControlPanel(); };

            _menuLanguage = new ToolStripMenuItem();
            _menuLangAuto = new ToolStripMenuItem();
            _menuLangAuto.Click += delegate { SetLanguage("auto"); };
            _menuLangEn = new ToolStripMenuItem("English");
            _menuLangEn.Click += delegate { SetLanguage("en"); };
            _menuLangPt = new ToolStripMenuItem("Português");
            _menuLangPt.Click += delegate { SetLanguage("pt"); };
            _menuLangEs = new ToolStripMenuItem("Español");
            _menuLangEs.Click += delegate { SetLanguage("es"); };
            _menuLangZhCn = new ToolStripMenuItem("简体中文");
            _menuLangZhCn.Click += delegate { SetLanguage("zh-cn"); };

            _menuLanguage.DropDownItems.Add(_menuLangAuto);
            _menuLanguage.DropDownItems.Add(_menuLangEn);
            _menuLanguage.DropDownItems.Add(_menuLangPt);
            _menuLanguage.DropDownItems.Add(_menuLangEs);
            _menuLanguage.DropDownItems.Add(_menuLangZhCn);

            _menuStartWithWindows = new ToolStripMenuItem();
            _menuStartWithWindows.Click += delegate { ToggleStartWithWindows(); };

            _menuRunAsAdmin = new ToolStripMenuItem();
            _menuRunAsAdmin.Visible = !IsRunningAsAdmin();
            _menuRunAsAdmin.Click += delegate { RelaunchAsAdmin(); };

            _menuExit = new ToolStripMenuItem();
            _menuExit.Click += delegate { ExitApplication(); };

            menu.Items.Add(_menuToggleEnabled);
            menu.Items.Add(_menuShowPinIcons);
            menu.Items.Add(_menuTitleBarMenu);
            menu.Items.Add(_menuActiveOnly);
            menu.Items.Add(_menuPauseFullscreen);
            menu.Items.Add(_menuHotkeys);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_menuUnpinAll);
            menu.Items.Add(_menuAppRules);
            menu.Items.Add(_menuOpenPanel);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_menuLanguage);
            menu.Items.Add(_menuStartWithWindows);
            menu.Items.Add(_menuRunAsAdmin);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_menuExit);

            menu.Opening += delegate { RefreshPinnedList(); };
            return menu;
        }

        private void SetLanguage(string code)
        {
            _settings.Language = code;
            Strings.ApplyLanguage(code);
            _settings.Save();
            SyncUiState();
            if (_settings.Enabled)
            {
                _overlayManager.RefreshAll();
            }
        }

        private void OnLanguageComboChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            LanguageOption opt = _cmbLanguage.SelectedItem as LanguageOption;
            if (opt != null)
            {
                SetLanguage(opt.Code);
            }
        }

        private void StartRecordingHotkey()
        {
            _isRecordingHotkey = true;
            NativeMethods.UnregisterHotKey(Handle, HotkeyToggleForeground);
            _txtPinHotkey.Text = Strings.HotkeyPressPrompt;
            _txtPinHotkey.BackColor = Color.FromArgb(255, 248, 220);
            _txtPinHotkey.Focus();
        }

        private void StopRecordingHotkey(bool saved)
        {
            if (!_isRecordingHotkey) return;
            _isRecordingHotkey = false;
            _txtPinHotkey.BackColor = Color.White;
            ApplyHotkeys();
            SyncUiState();
            if (saved && _settings.Enabled)
            {
                _overlayManager.RefreshAll();
            }
        }

        private void OnHotkeyTextKeyDown(object sender, KeyEventArgs e)
        {
            if (!_isRecordingHotkey) return;
            e.Handled = true;
            e.SuppressKeyPress = true;

            if (e.KeyCode == Keys.Escape)
            {
                StopRecordingHotkey(false);
                return;
            }

            Keys key = e.KeyCode;
            if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu ||
                key == Keys.LControlKey || key == Keys.RControlKey ||
                key == Keys.LShiftKey || key == Keys.RShiftKey ||
                key == Keys.LMenu || key == Keys.RMenu ||
                key == Keys.LWin || key == Keys.RWin)
            {
                return;
            }

            uint mods = 0;
            if (e.Control) mods |= NativeMethods.MOD_CONTROL;
            if (e.Alt) mods |= NativeMethods.MOD_ALT;
            if (e.Shift) mods |= NativeMethods.MOD_SHIFT;

            if (mods == 0)
            {
                _txtPinHotkey.Text = Strings.HotkeyNeedModifier;
                return;
            }

            _settings.PinHotkeyModifiers = mods;
            _settings.PinHotkeyKey = (int)key;
            _settings.EnableHotkeys = true;
            _settings.Save();
            StopRecordingHotkey(true);
        }

        private void ResetPinHotkey()
        {
            _settings.PinHotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
            _settings.PinHotkeyKey = (int)Keys.T;
            _settings.Save();
            ApplyHotkeys();
            if (_settings.Enabled)
            {
                _overlayManager.RefreshAll();
            }
            SyncUiState();
        }

        private void OnTrayMouseClick(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                ToggleEnabled();
            }
        }

        private void OnTrayDoubleClick(object sender, EventArgs e)
        {
            ShowControlPanel();
        }

        private void ShowControlPanel()
        {
            _allowShow = true;
            RefreshPinnedList();
            SyncUiState();
            Show();
            if (WindowState == FormWindowState.Minimized)
            {
                WindowState = FormWindowState.Normal;
            }
            Activate();
        }

        private void HideToTray()
        {
            Hide();
        }

        private void ToggleEnabled()
        {
            _settings.Enabled = !_settings.Enabled;
            _settings.Save();
            _overlayManager.Enabled = _settings.Enabled;
            SyncUiState();
        }

        private void ToggleShowPinIcons()
        {
            _settings.ShowPinIcons = !_settings.ShowPinIcons;
            _settings.Save();
            _overlayManager.ShowPinIcons = _settings.ShowPinIcons;
            SyncUiState();
        }

        private void ToggleTitleBarMenu()
        {
            _settings.TitleBarContextMenu = !_settings.TitleBarContextMenu;
            _settings.Save();
            SyncUiState();
        }

        private void ToggleActiveWindowOnly()
        {
            _settings.ActiveWindowOnly = !_settings.ActiveWindowOnly;
            _settings.Save();
            _overlayManager.ActiveWindowOnly = _settings.ActiveWindowOnly;
            SyncUiState();
        }

        private void TogglePauseFullscreen()
        {
            _settings.PauseOnFullscreen = !_settings.PauseOnFullscreen;
            _settings.Save();
            _overlayManager.RefreshAll();
            SyncUiState();
        }

        private void ToggleHotkeys()
        {
            _settings.EnableHotkeys = !_settings.EnableHotkeys;
            _settings.Save();
            ApplyHotkeys();
            if (_settings.Enabled)
            {
                _overlayManager.RefreshAll();
            }
            SyncUiState();
        }

        private void ToggleStartWithWindows()
        {
            bool next = !AppSettings.IsStartWithWindowsEnabled();
            AppSettings.SetStartWithWindows(next);
            SyncUiState();
        }

        private void OnShowPinIconsCheckedChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            _settings.ShowPinIcons = _chkShowPinIcons.Checked;
            _settings.Save();
            _overlayManager.ShowPinIcons = _settings.ShowPinIcons;
            SyncUiState();
        }

        private void OnTitleBarMenuCheckedChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            _settings.TitleBarContextMenu = _chkTitleBarMenu.Checked;
            _settings.Save();
            SyncUiState();
        }

        private void OnActiveOnlyCheckedChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            _settings.ActiveWindowOnly = _chkActiveWindowOnly.Checked;
            _settings.Save();
            _overlayManager.ActiveWindowOnly = _settings.ActiveWindowOnly;
            SyncUiState();
        }

        private void OnPauseFullscreenCheckedChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            _settings.PauseOnFullscreen = _chkPauseFullscreen.Checked;
            _settings.Save();
            _overlayManager.RefreshAll();
            SyncUiState();
        }

        private void OnHotkeysCheckedChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            _settings.EnableHotkeys = _chkHotkeys.Checked;
            _settings.Save();
            ApplyHotkeys();
            if (_settings.Enabled)
            {
                _overlayManager.RefreshAll();
            }
            SyncUiState();
        }

        private void OnStartWithWindowsCheckedChanged(object sender, EventArgs e)
        {
            if (_suppressUiEvents) return;
            AppSettings.SetStartWithWindows(_chkStartWithWindows.Checked);
            SyncUiState();
        }

        private void OnUnpinSelectedClick(object sender, EventArgs e)
        {
            PinnedWindowInfo info = _lstPinnedWindows.SelectedItem as PinnedWindowInfo;
            if (info != null)
            {
                _overlayManager.ToggleAlwaysOnTop(info.Hwnd);
                RefreshPinnedList();
            }
        }

        private void OnOpenAppRulesClick(object sender, EventArgs e)
        {
            using (AppRulesForm dlg = new AppRulesForm(_settings, delegate
            {
                _overlayManager.RefreshAll();
                SyncUiState();
            }, _iconActive))
            {
                if (Visible)
                {
                    dlg.ShowDialog(this);
                }
                else
                {
                    dlg.StartPosition = FormStartPosition.CenterScreen;
                    dlg.ShowDialog();
                }
            }
        }

        private void OnOverlayStateChanged()
        {
            if (InvokeRequired)
            {
                BeginInvoke((Action)SyncUiState);
                return;
            }
            SyncUiState();
        }

        private void OnElevationRequired(string windowTitle)
        {
            string name = string.IsNullOrEmpty(windowTitle)
                ? Strings.AdminNeededGenericWindow
                : ("\"" + windowTitle + "\"");
            _trayIcon.ShowBalloonTip(
                3500,
                Strings.AdminNeededTitle,
                string.Format(Strings.AdminNeededBody, name),
                ToolTipIcon.Warning);
        }

        private void SyncUiState()
        {
            _suppressUiEvents = true;
            try
            {
                bool enabled = _settings.Enabled;
                bool startWithWin = AppSettings.IsStartWithWindowsEnabled();
                string pinHotkey = _settings.FormatPinHotkey();
                string langCode = (_settings.Language ?? "auto").ToLowerInvariant();

                Text = Strings.WindowTitle;
                _lblSubtitle.Text = Strings.HeaderSubtitle;

                _trayIcon.Icon = enabled ? _iconActive : _iconDisabled;
                string rawTip = enabled
                    ? string.Format(Strings.TrayActiveTip, pinHotkey)
                    : Strings.TrayDisabledTip;
                _trayIcon.Text = rawTip.Length > 63 ? rawTip.Substring(0, 63) : rawTip;

                _menuToggleEnabled.Checked = enabled;
                _menuToggleEnabled.Text = enabled ? Strings.MenuEnabled : Strings.MenuDisabled;
                _menuShowPinIcons.Checked = _settings.ShowPinIcons;
                _menuShowPinIcons.Text = Strings.MenuShowPinIcons;
                _menuTitleBarMenu.Checked = _settings.TitleBarContextMenu;
                _menuTitleBarMenu.Text = Strings.MenuTitleBarRightClick;
                _menuActiveOnly.Checked = _settings.ActiveWindowOnly;
                _menuActiveOnly.Enabled = _settings.ShowPinIcons;
                _menuActiveOnly.Text = Strings.MenuActiveOnly;
                _menuPauseFullscreen.Checked = _settings.PauseOnFullscreen;
                _menuPauseFullscreen.Text = Strings.MenuPauseFullscreen;
                _menuHotkeys.Checked = _settings.EnableHotkeys;
                _menuHotkeys.Text = string.Format(Strings.MenuGlobalHotkeys, pinHotkey);
                _menuAppRules.Text = Strings.MenuAppRules;
                _menuOpenPanel.Text = Strings.MenuOpenPanel;
                _menuLanguage.Text = Strings.MenuLanguage;
                _menuLangAuto.Text = Strings.MenuLangAuto;
                _menuLangAuto.Checked = langCode == "auto";
                _menuLangEn.Checked = langCode == "en";
                _menuLangPt.Checked = langCode == "pt";
                _menuLangEs.Checked = langCode == "es";
                _menuLangZhCn.Checked = langCode == "zh-cn";
                _menuStartWithWindows.Checked = startWithWin;
                _menuStartWithWindows.Text = Strings.MenuStartWithWindows;
                _menuRunAsAdmin.Text = Strings.MenuRunAsAdmin;
                _menuExit.Text = Strings.MenuExit;

                _lblStatusBadge.Text = enabled ? Strings.BadgeActive : Strings.BadgeDisabled;
                _lblStatusBadge.BackColor = enabled
                    ? Color.FromArgb(0, 120, 212)
                    : Color.FromArgb(110, 118, 129);

                _btnToggleEnabled.Text = enabled ? Strings.BtnDisableApp : Strings.BtnEnableApp;
                _btnToggleEnabled.BackColor = enabled
                    ? Color.FromArgb(196, 43, 28)
                    : Color.FromArgb(0, 120, 212);

                _chkShowPinIcons.Text = Strings.ChkShowPinIcons;
                _chkShowPinIcons.Checked = _settings.ShowPinIcons;
                _chkActiveWindowOnly.Text = Strings.ChkActiveWindowOnly;
                _chkActiveWindowOnly.Checked = _settings.ActiveWindowOnly;
                _chkActiveWindowOnly.Enabled = _settings.ShowPinIcons;
                _chkTitleBarMenu.Text = Strings.ChkTitleBarMenu;
                _chkTitleBarMenu.Checked = _settings.TitleBarContextMenu;
                _chkPauseFullscreen.Text = Strings.ChkPauseFullscreen;
                _chkPauseFullscreen.Checked = _settings.PauseOnFullscreen;
                _chkHotkeys.Text = Strings.ChkHotkeys;
                _chkHotkeys.Checked = _settings.EnableHotkeys;
                _lblHotkey.Text = Strings.LblPinHotkey;
                _btnChangeHotkey.Text = Strings.BtnSetHotkey;
                _btnResetHotkey.Text = Strings.BtnResetHotkey;
                _chkStartWithWindows.Text = Strings.ChkStartWithWindows;
                _chkStartWithWindows.Checked = startWithWin;
                _lblLanguage.Text = Strings.LblLanguage;
                _lblTip.Text = Strings.LblTip;
                _lblPinned.Text = Strings.LblPinnedWindows;
                _btnUnpinSelected.Text = Strings.BtnUnpinSelected;
                _btnAppRules.Text = Strings.BtnAppRules;
                _btnMinimizeTray.Text = Strings.BtnMinimizeTray;
                _btnRunAsAdmin.Text = Strings.BtnRunAsAdmin;
                _btnExit.Text = Strings.BtnExit;

                // Update "Auto (System)" display text in language ComboBox
                if (_cmbLanguage.Items.Count > 0)
                {
                    LanguageOption first = _cmbLanguage.Items[0] as LanguageOption;
                    if (first != null)
                    {
                        first.Label = Strings.MenuLangAuto;
                        _cmbLanguage.Items[0] = first;
                    }
                    for (int i = 0; i < _cmbLanguage.Items.Count; i++)
                    {
                        LanguageOption opt = _cmbLanguage.Items[i] as LanguageOption;
                        if (opt != null && string.Equals(opt.Code, langCode, StringComparison.OrdinalIgnoreCase))
                        {
                            _cmbLanguage.SelectedIndex = i;
                            break;
                        }
                    }
                }

                if (!_isRecordingHotkey)
                {
                    _txtPinHotkey.Text = pinHotkey;
                }
                _txtPinHotkey.Enabled = _settings.EnableHotkeys;
                _btnChangeHotkey.Enabled = _settings.EnableHotkeys;
                _btnResetHotkey.Enabled = _settings.EnableHotkeys;

                RefreshPinnedList();
            }
            finally
            {
                _suppressUiEvents = false;
            }
        }

        private void RefreshPinnedList()
        {
            if (_overlayManager == null) return;
            List<PinnedWindowInfo> pinned = _overlayManager.GetPinnedWindows();
            _lstPinnedWindows.Items.Clear();
            foreach (PinnedWindowInfo item in pinned)
            {
                _lstPinnedWindows.Items.Add(item);
            }
            _btnUnpinSelected.Enabled = pinned.Count > 0;
            _btnUnpinAll.Enabled = pinned.Count > 0;
            _btnUnpinAll.Text = Strings.BtnUnpinAll;
            if (_menuUnpinAll != null)
            {
                _menuUnpinAll.Enabled = pinned.Count > 0;
                _menuUnpinAll.Text = pinned.Count > 0
                    ? string.Format(Strings.MenuUnpinAllCount, pinned.Count)
                    : Strings.MenuUnpinAll;
            }
        }

        private void ApplyHotkeys()
        {
            NativeMethods.UnregisterHotKey(Handle, HotkeyToggleForeground);
            NativeMethods.UnregisterHotKey(Handle, HotkeyToggleEnabled);

            if (_settings.EnableHotkeys)
            {
                uint pinMods = _settings.PinHotkeyModifiers | NativeMethods.MOD_NOREPEAT;
                if (_settings.PinHotkeyKey > 0)
                {
                    NativeMethods.RegisterHotKey(Handle, HotkeyToggleForeground, pinMods, (uint)_settings.PinHotkeyKey);
                }

                uint toggleMods = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT | NativeMethods.MOD_NOREPEAT;
                NativeMethods.RegisterHotKey(Handle, HotkeyToggleEnabled, toggleMods, VkP);
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == HotkeyToggleForeground && _settings.Enabled)
                {
                    _overlayManager.ToggleForegroundWindow();
                }
                else if (id == HotkeyToggleEnabled)
                {
                    ToggleEnabled();
                }
                return;
            }

            if (_showPanelMessage != 0 && m.Msg == (int)_showPanelMessage)
            {
                ShowControlPanel();
                return;
            }

            if (_taskbarCreatedMessage != 0 && m.Msg == (int)_taskbarCreatedMessage)
            {
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Visible = true;
                }
            }

            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_isExiting && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        private void ExitApplication()
        {
            _isExiting = true;
            Close();
            Application.Exit();
        }

        private static bool IsRunningAsAdmin()
        {
            try
            {
                using (WindowsIdentity id = WindowsIdentity.GetCurrent())
                {
                    WindowsPrincipal principal = new WindowsPrincipal(id);
                    return principal.IsInRole(WindowsBuiltInRole.Administrator);
                }
            }
            catch
            {
                return false;
            }
        }

        private void RelaunchAsAdmin()
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo();
                psi.FileName = Application.ExecutablePath;
                psi.Arguments = "--relaunch";
                psi.UseShellExecute = true;
                psi.Verb = "runas";
                Process.Start(psi);
                ExitApplication();
            }
            catch
            {
                // User cancelled UAC prompt
            }
        }

        private static Icon LoadAppIcon()
        {
            try
            {
                return Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            }
            catch
            {
                return null;
            }
        }

        private static Icon CreateTrayIcon(bool active)
        {
            using (Bitmap bmp = new Bitmap(32, 32, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    Color bg = active ? Color.FromArgb(0, 120, 212) : Color.FromArgb(105, 112, 122);
                    using (Brush bgBrush = new SolidBrush(bg))
                    {
                        g.FillEllipse(bgBrush, 1, 1, 30, 30);
                    }

                    g.TranslateTransform(16f, 16f);
                    if (!active)
                    {
                        g.RotateTransform(35f);
                    }

                    PointF[] body = new PointF[]
                    {
                        new PointF(-4.5f, -8.5f),
                        new PointF(4.5f, -8.5f),
                        new PointF(3.5f, -6.2f),
                        new PointF(3.5f, -1.0f),
                        new PointF(6.5f, 2.0f),
                        new PointF(-6.5f, 2.0f),
                        new PointF(-3.5f, -1.0f),
                        new PointF(-3.5f, -6.2f)
                    };

                    using (Brush pinBrush = new SolidBrush(active ? Color.White : Color.FromArgb(225, 225, 225)))
                    using (Pen pinPen = new Pen(active ? Color.White : Color.FromArgb(225, 225, 225), 2.4f))
                    {
                        pinPen.StartCap = LineCap.Round;
                        pinPen.EndCap = LineCap.Round;
                        g.FillPolygon(pinBrush, body);
                        g.DrawLine(pinPen, 0f, 2.0f, 0f, 9.2f);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (IsHandleCreated)
                {
                    NativeMethods.UnregisterHotKey(Handle, HotkeyToggleForeground);
                    NativeMethods.UnregisterHotKey(Handle, HotkeyToggleEnabled);
                }
                if (_overlayManager != null) _overlayManager.Dispose();
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_iconActive != null) _iconActive.Dispose();
                if (_iconDisabled != null) _iconDisabled.Dispose();
            }
            base.Dispose(disposing);
        }

        private sealed class LanguageOption
        {
            public readonly string Code;
            public string Label;

            public LanguageOption(string code, string label)
            {
                Code = code;
                Label = label;
            }

            public override string ToString()
            {
                return Label;
            }
        }
    }
}
