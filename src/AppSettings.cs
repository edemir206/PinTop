using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace PinTop
{
    internal sealed class AppSettings
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRunName = "PinTop";

        public bool Enabled { get; set; }
        public bool ShowPinIcons { get; set; }
        public bool ActiveWindowOnly { get; set; }
        public bool EnableHotkeys { get; set; }
        public bool TitleBarContextMenu { get; set; }
        public bool PauseOnFullscreen { get; set; }
        public bool ShowFirstRunBalloon { get; set; }
        public string Language { get; set; }

        public uint PinHotkeyModifiers { get; set; }
        public int PinHotkeyKey { get; set; }

        public HashSet<string> ExcludedApps { get; private set; }
        public HashSet<string> AutoPinApps { get; private set; }
        public Dictionary<string, int> AppOffsets { get; private set; }

        private static string SettingsDir
        {
            get
            {
                return Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
                    "PinTop");
            }
        }

        private static string SettingsFilePath
        {
            get { return Path.Combine(SettingsDir, "settings.ini"); }
        }

        public AppSettings()
        {
            Enabled = true;
            ShowPinIcons = true;
            ActiveWindowOnly = false;
            EnableHotkeys = true;
            TitleBarContextMenu = true;
            PauseOnFullscreen = true;
            ShowFirstRunBalloon = true;
            Language = "auto";
            PinHotkeyModifiers = NativeMethods.MOD_CONTROL | NativeMethods.MOD_ALT;
            PinHotkeyKey = (int)Keys.T;
            ExcludedApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AutoPinApps = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            AppOffsets = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        }

        public string FormatPinHotkey()
        {
            if (!EnableHotkeys || PinHotkeyKey <= 0)
            {
                return Strings.Disabled;
            }

            List<string> parts = new List<string>();
            if ((PinHotkeyModifiers & NativeMethods.MOD_CONTROL) != 0) parts.Add("Ctrl");
            if ((PinHotkeyModifiers & NativeMethods.MOD_ALT) != 0) parts.Add("Alt");
            if ((PinHotkeyModifiers & NativeMethods.MOD_SHIFT) != 0) parts.Add("Shift");

            Keys key = (Keys)PinHotkeyKey;
            parts.Add(FormatKeyName(key));
            return string.Join("+", parts.ToArray());
        }

        private static string FormatKeyName(Keys key)
        {
            if (key >= Keys.D0 && key <= Keys.D9)
            {
                return ((int)(key - Keys.D0)).ToString();
            }
            if (key >= Keys.NumPad0 && key <= Keys.NumPad9)
            {
                return "Num" + ((int)(key - Keys.NumPad0)).ToString();
            }
            if (key == Keys.Oemtilde) return "`";
            if (key == Keys.OemMinus) return "-";
            if (key == Keys.Oemplus) return "=";
            return key.ToString();
        }

        public bool IsExcluded(string exeName)
        {
            if (string.IsNullOrEmpty(exeName)) return false;
            return ExcludedApps.Contains(exeName);
        }

        public void SetExcluded(string exeName, bool excluded)
        {
            if (string.IsNullOrEmpty(exeName)) return;
            if (excluded)
            {
                ExcludedApps.Add(exeName);
                AutoPinApps.Remove(exeName);
            }
            else
            {
                ExcludedApps.Remove(exeName);
            }
            Save();
        }

        public bool IsAutoPin(string exeName)
        {
            if (string.IsNullOrEmpty(exeName)) return false;
            return AutoPinApps.Contains(exeName);
        }

        public void SetAutoPin(string exeName, bool autoPin)
        {
            if (string.IsNullOrEmpty(exeName)) return;
            if (autoPin)
            {
                AutoPinApps.Add(exeName);
                ExcludedApps.Remove(exeName);
            }
            else
            {
                AutoPinApps.Remove(exeName);
            }
            Save();
        }

        public int GetOffset(string exeName)
        {
            if (string.IsNullOrEmpty(exeName)) return 0;
            int val;
            return AppOffsets.TryGetValue(exeName, out val) ? val : 0;
        }

        public void AdjustOffset(string exeName, int delta)
        {
            if (string.IsNullOrEmpty(exeName)) return;
            int next = GetOffset(exeName) + delta;
            if (next < -400) next = -400;
            if (next > 200) next = 200;
            if (next == 0)
            {
                AppOffsets.Remove(exeName);
            }
            else
            {
                AppOffsets[exeName] = next;
            }
            Save();
        }

        public void ResetOffset(string exeName)
        {
            if (string.IsNullOrEmpty(exeName)) return;
            if (AppOffsets.Remove(exeName))
            {
                Save();
            }
        }

        public static AppSettings Load()
        {
            AppSettings settings = new AppSettings();
            try
            {
                string path = SettingsFilePath;
                if (!File.Exists(path))
                {
                    return settings;
                }

                string[] lines = File.ReadAllLines(path);
                foreach (string rawLine in lines)
                {
                    if (string.IsNullOrWhiteSpace(rawLine)) continue;
                    int eq = rawLine.IndexOf('=');
                    if (eq <= 0) continue;

                    string key = rawLine.Substring(0, eq).Trim();
                    string val = rawLine.Substring(eq + 1).Trim();
                    bool parsed;
                    uint parsedUInt;
                    int parsedInt;

                    if (key.Equals("Enabled", StringComparison.OrdinalIgnoreCase) && bool.TryParse(val, out parsed))
                    {
                        settings.Enabled = parsed;
                    }
                    else if (key.Equals("ShowPinIcons", StringComparison.OrdinalIgnoreCase) && bool.TryParse(val, out parsed))
                    {
                        settings.ShowPinIcons = parsed;
                    }
                    else if (key.Equals("ActiveWindowOnly", StringComparison.OrdinalIgnoreCase) && bool.TryParse(val, out parsed))
                    {
                        settings.ActiveWindowOnly = parsed;
                    }
                    else if (key.Equals("EnableHotkeys", StringComparison.OrdinalIgnoreCase) && bool.TryParse(val, out parsed))
                    {
                        settings.EnableHotkeys = parsed;
                    }
                    else if (key.Equals("TitleBarContextMenu", StringComparison.OrdinalIgnoreCase) && bool.TryParse(val, out parsed))
                    {
                        settings.TitleBarContextMenu = parsed;
                    }
                    else if (key.Equals("PauseOnFullscreen", StringComparison.OrdinalIgnoreCase) && bool.TryParse(val, out parsed))
                    {
                        settings.PauseOnFullscreen = parsed;
                    }
                    else if (key.Equals("ShowFirstRunBalloon", StringComparison.OrdinalIgnoreCase) && bool.TryParse(val, out parsed))
                    {
                        settings.ShowFirstRunBalloon = parsed;
                    }
                    else if (key.Equals("Language", StringComparison.OrdinalIgnoreCase))
                    {
                        settings.Language = string.IsNullOrEmpty(val) ? "auto" : val.ToLowerInvariant();
                    }
                    else if (key.Equals("PinHotkeyModifiers", StringComparison.OrdinalIgnoreCase) && uint.TryParse(val, out parsedUInt))
                    {
                        if (parsedUInt != 0) settings.PinHotkeyModifiers = parsedUInt;
                    }
                    else if (key.Equals("PinHotkeyKey", StringComparison.OrdinalIgnoreCase) && int.TryParse(val, out parsedInt))
                    {
                        if (parsedInt > 0) settings.PinHotkeyKey = parsedInt;
                    }
                    else if (key.Equals("ExcludedApps", StringComparison.OrdinalIgnoreCase))
                    {
                        ParseStringList(val, settings.ExcludedApps);
                    }
                    else if (key.Equals("AutoPinApps", StringComparison.OrdinalIgnoreCase))
                    {
                        ParseStringList(val, settings.AutoPinApps);
                    }
                    else if (key.Equals("AppOffsets", StringComparison.OrdinalIgnoreCase))
                    {
                        ParseOffsetMap(val, settings.AppOffsets);
                    }
                }
            }
            catch
            {
                // Ignore corrupt/unreadable config and use defaults
            }
            Strings.ApplyLanguage(settings.Language);
            return settings;
        }

        public void Save()
        {
            try
            {
                if (!Directory.Exists(SettingsDir))
                {
                    Directory.CreateDirectory(SettingsDir);
                }

                List<string> lines = new List<string>();
                lines.Add("Enabled=" + Enabled);
                lines.Add("ShowPinIcons=" + ShowPinIcons);
                lines.Add("ActiveWindowOnly=" + ActiveWindowOnly);
                lines.Add("EnableHotkeys=" + EnableHotkeys);
                lines.Add("TitleBarContextMenu=" + TitleBarContextMenu);
                lines.Add("PauseOnFullscreen=" + PauseOnFullscreen);
                lines.Add("ShowFirstRunBalloon=" + ShowFirstRunBalloon);
                lines.Add("Language=" + (Language ?? "auto"));
                lines.Add("PinHotkeyModifiers=" + PinHotkeyModifiers);
                lines.Add("PinHotkeyKey=" + PinHotkeyKey);
                lines.Add("ExcludedApps=" + string.Join("|", ExcludedApps));
                lines.Add("AutoPinApps=" + string.Join("|", AutoPinApps));

                List<string> offsetPairs = new List<string>();
                foreach (KeyValuePair<string, int> kv in AppOffsets)
                {
                    if (kv.Value != 0)
                    {
                        offsetPairs.Add(kv.Key + ":" + kv.Value);
                    }
                }
                lines.Add("AppOffsets=" + string.Join("|", offsetPairs));

                File.WriteAllLines(SettingsFilePath, lines.ToArray());
            }
            catch
            {
                // Non-fatal
            }
        }

        private static void ParseStringList(string raw, HashSet<string> target)
        {
            if (string.IsNullOrEmpty(raw)) return;
            string[] parts = raw.Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                string trimmed = part.Trim();
                if (trimmed.Length > 0) target.Add(trimmed);
            }
        }

        private static void ParseOffsetMap(string raw, Dictionary<string, int> target)
        {
            if (string.IsNullOrEmpty(raw)) return;
            string[] parts = raw.Split(new char[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
            foreach (string part in parts)
            {
                int colon = part.LastIndexOf(':');
                if (colon <= 0) continue;
                string exe = part.Substring(0, colon).Trim();
                string numStr = part.Substring(colon + 1).Trim();
                int offset;
                if (exe.Length > 0 && int.TryParse(numStr, out offset) && offset != 0)
                {
                    target[exe] = offset;
                }
            }
        }

        public static bool IsStartWithWindowsEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppRunName);
                    return val != null && !string.IsNullOrEmpty(val.ToString());
                }
            }
            catch
            {
                return false;
            }
        }

        public static void SetStartWithWindows(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(AppRunName, "\"" + Application.ExecutablePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(AppRunName) != null)
                        {
                            key.DeleteValue(AppRunName, false);
                        }
                    }
                }
            }
            catch
            {
                // Non-fatal
            }
        }
    }
}
