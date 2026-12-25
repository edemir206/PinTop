<p align="center">
  <img src="assets/PinTop.png" alt="PinTop Icon" width="96" />
</p>

<h1 align="center">PinTop</h1>

<p align="center">
  <strong>A lightweight Windows utility that adds a toggleable Always-on-Top pin button right next to the Minimize button on every window.</strong>
</p>

---

## Screenshots & Demo

<p align="center">
  <img src="docs/demo-workflow.gif" alt="PinTop Animated Workflow Demo" width="760" />
</p>

### Pinning Notepad & Adjusting Opacity
Hover or click the adaptive pin button beside **Minimize** (`_`), or scroll the mouse wheel directly over the pin to set window transparency (`30%`–`100%`).

<p align="center">
  <img src="docs/demo-notepad-pinned.png" alt="Pinned Notepad with Blue Pin Icon and Tooltip" width="720" />
</p>

### Control Panel & System Tray Menu
Left-click the tray icon to enable/disable PinTop globally, or right-click to toggle title-bar icons, switch languages, open per-app rules, or customize hotkeys.

<p align="center">
  <img src="docs/demo-tray-and-panel.png" alt="PinTop Control Panel and System Tray Context Menu" width="720" />
</p>

### Iconless Mode (Title-Bar Right-Click)
Prefer zero extra title-bar icons? Turn off **Show pin icon on windows** in the tray menu and right-click any window's title bar to pin/unpin with the floating **Always on Top** bar and shortcut hint (`Shift + Right-Click` for the full menu).

<p align="center">
  <img src="docs/demo-titlebar-rightclick.png" alt="Always on Top Title-Bar Right-Click Menu" width="720" />
</p>

## Features

- **Multi-Language UI (`EN` / `PT` / `ES` / `ZH-CN`):** Automatically detects your Windows display language on first launch (English, Português, Español, 简体中文 — defaulting to English for other locales), with instant switching from the Control Panel or tray menu.

- **Native-looking Title Bar Pin Button:** Automatically places an adaptive light/dark pushpin button directly to the left of the **Minimize** button across standard Win32, UWP, WinUI, and custom-chrome apps (Chrome, Edge, VS Code, Electron, etc.).
- **Instant Enable / Disable & Iconless Mode:**
  - **Left-click** the system tray icon to toggle PinTop on or off globally.
  - Toggle **Show Pin Icon on Windows** in the tray menu if you prefer a clean title bar and want to use only the keyboard shortcut and title-bar right-click menu.
  - Customize your **Always-on-Top global hotkey** (default `Ctrl + Alt + T`) right from the Control Panel — the configured shortcut is displayed in the pin tooltip, quick bar, and menus.
- **Title-Bar Right-Click Action:**
  - **Right-click** any window's title bar to display a compact **Always on Top** floating action bar right beside the window's native menu (showing your shortcut).
  - **`Shift + Right-Click`** any window's title bar to open the full PinTop menu (pin, opacity presets, auto-pin, offset, hide).
- **Scroll-Wheel Window Opacity:** Hover over any pin button and scroll the mouse wheel to adjust that window's transparency (`30%`–`100%`). Opacity automatically resets to `100%` when unpinned.
- **Right-Click Pin Context Menu:** Right-click any pin button on a window to:
  - Pin / unpin the window
  - Choose an opacity preset (`100%`, `85%`, `70%`, `55%`, `40%`)
  - Auto-pin that application whenever it opens
  - Adjust horizontal button offset (`px`) per application
  - Hide PinTop for that application (`process.exe`)
- **Fullscreen Auto-Pause & Multi-Monitor Friendly:** Automatically pauses overlays on monitors running borderless fullscreen games or videos while keeping other monitors active.
- **Control Panel & Per-App Rules:** View all currently pinned windows, unpin individually or all at once, manage hidden/auto-pin rules, enable *Start with Windows*, or relaunch elevated for Administrator windows.
- **Zero External Dependencies:** Compiles cleanly using Windows' built-in `.NET Framework 4.x` C# compiler (`csc.exe`) into a single ~250 KB standalone executable.

## Usage

1. Download `PinTop.exe` from [Releases](../../releases) (or build from source).
2. Run `PinTop.exe` — it starts quietly in the Windows system tray.
3. Click the **pin icon** next to **Minimize** on any window:
   - **Tilted outline pin:** Normal window (click to pin Always on Top).
   - **Solid blue upright pin:** Pinned Always on Top (click to unpin).
4. **Scroll** on the pin icon to change window opacity, or **right-click** it for per-app rules.

## Keyboard Shortcuts

| Shortcut | Action |
| --- | --- |
| `Ctrl + Alt + T` | Toggle Always on Top for the active window |
| `Ctrl + Alt + P` | Enable / Disable PinTop globally |

## Building from Source

No Visual Studio or extra SDK installation is required on Windows 10/11:

```powershell
.\build.ps1
```

Or double-click `build.bat`. This produces `PinTop.exe` in the repository root.

## Project Structure

```text
PinTop/
├── assets/
│   ├── PinTop.ico           # Embedded multi-size application icon
│   └── PinTop.png           # Application icon preview
├── src/
│   ├── Program.cs           # Entry point, single-instance mutex, Per-Monitor DPI v2
│   ├── MainForm.cs          # System tray icon, control panel, hotkeys & language switcher
│   ├── AppRulesForm.cs      # Per-app exclusions, auto-pin, and offset manager
│   ├── OverlayManager.cs    # WinEvent hooks, Z-order tracking, opacity & context menus
│   ├── PinOverlayWindow.cs  # Layered non-activating pin overlay button
│   ├── TitleBarQuickBar.cs  # Floating Always-on-Top bar beside native title-bar menu
│   ├── WindowPositioner.cs  # Caption button detection (DWM, TitleBarInfo, bounded UIA)
│   ├── AppSettings.cs       # INI persistence & Windows startup integration
│   ├── Strings.cs           # Auto-detected EN / PT / ES / ZH-CN localization strings
│   └── NativeMethods.cs     # Win32 / DWM / GDI+ P/Invoke definitions
├── docs/
│   ├── demo-workflow.gif
│   ├── demo-notepad-pinned.png
│   ├── demo-tray-and-panel.png
│   └── demo-titlebar-rightclick.png
├── .github/workflows/
│   └── release.yml          # Automated GitHub Actions build & release workflow
├── build.ps1
├── build.bat
├── .gitignore
└── LICENSE
```

## License

[MIT](LICENSE)
