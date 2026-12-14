using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Management;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("Aegis Overlay")]
[assembly: AssemblyProduct("Aegis Overlay")]
[assembly: AssemblyDescription("Lightweight Performance Overlay, Clock & Input Locker")]
[assembly: AssemblyCompany("Nestor")]
[assembly: AssemblyCopyright("Copyright (c) 2026 Nestor")]
[assembly: AssemblyVersion("1.0.0.0")]
[assembly: AssemblyFileVersion("1.0.0.0")]

namespace AegisOverlay
{
    internal enum OverlayCorner
    {
        TopLeft,
        TopCenter,
        TopRight,
        BottomLeft,
        BottomCenter,
        BottomRight
    }

    internal sealed class Hotkey
    {
        public bool Ctrl;
        public bool Alt;
        public bool Shift;
        public bool Win;
        public int Vk;
        public string Text;

        public static Hotkey Parse(string s)
        {
            if (string.IsNullOrEmpty(s))
            {
                return null;
            }

            Hotkey h = new Hotkey();
            h.Text = s.Trim();
            string[] parts = s.Split('+');
            for (int i = 0; i < parts.Length; i++)
            {
                string raw = parts[i];
                string t = raw.Trim().ToLowerInvariant();
                if (t.Length == 0)
                {
                    continue;
                }

                if (t == "ctrl" || t == "control") h.Ctrl = true;
                else if (t == "alt") h.Alt = true;
                else if (t == "shift") h.Shift = true;
                else if (t == "win" || t == "windows") h.Win = true;
                else
                {
                    string name = raw.Trim();
                    if (name.Length == 1 && char.IsDigit(name[0]))
                    {
                        name = "D" + name;
                    }
                    try
                    {
                        Keys k = (Keys)Enum.Parse(typeof(Keys), name, true);
                        h.Vk = (int)k;
                    }
                    catch
                    {
                        return null;
                    }
                }
            }

            if (h.Vk == 0)
            {
                return null;
            }
            return h;
        }

        public bool Matches(int vk, bool ctrl, bool alt, bool shift, bool win)
        {
            return vk == Vk && ctrl == Ctrl && alt == Alt && shift == Shift && win == Win;
        }
    }

    internal sealed class AppSettings
    {
        public OverlayCorner Corner { get; set; }
        public bool UseCustomPosition { get; set; }
        public int CustomX { get; set; }
        public int CustomY { get; set; }
        public bool ShowFps { get; set; }
        public bool ShowGpuTemp { get; set; }
        public bool ShowCpuTemp { get; set; }
        public bool ShowTime { get; set; }
        public bool ShowTimeLabel { get; set; }
        public bool ShowBackground { get; set; }
        public bool Use24Hour { get; set; }
        public bool ShowSeconds { get; set; }
        public string FontName { get; set; }
        public float FontSize { get; set; }
        public int OpacityPercent { get; set; }
        public int Margin { get; set; }

        public Hotkey LockBoth { get; set; }
        public Hotkey LockKeyboard { get; set; }
        public Hotkey LockMouse { get; set; }
        public Hotkey Unlock { get; set; }
        public int AutoUnlockMinutes { get; set; }
        public bool FreezeMouseMovement { get; set; }
        public bool ShowLockBadge { get; set; }
        public List<string> Errors { get; private set; }

        public AppSettings()
        {
            Corner = OverlayCorner.TopCenter;
            UseCustomPosition = false;
            CustomX = 0;
            CustomY = 0;
            ShowFps = true;
            ShowGpuTemp = true;
            ShowCpuTemp = true;
            ShowTime = true;
            ShowTimeLabel = true;
            ShowBackground = false;
            Use24Hour = false;
            ShowSeconds = false;
            FontName = "Bahnschrift";
            FontSize = 10.5f;
            OpacityPercent = 100;
            Margin = 10;

            LockBoth = Hotkey.Parse("Ctrl+Alt+1");
            LockKeyboard = Hotkey.Parse("Ctrl+Alt+2");
            LockMouse = Hotkey.Parse("Ctrl+Alt+3");
            Unlock = Hotkey.Parse("Ctrl+Alt+U");
            AutoUnlockMinutes = 0;
            FreezeMouseMovement = true;
            ShowLockBadge = true;
            Errors = new List<string>();
        }

        public static string DefaultPath
        {
            get
            {
                return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini");
            }
        }

        public static AppSettings Load(string path)
        {
            AppSettings settings = new AppSettings();
            try
            {
                if (!File.Exists(path))
                {
                    return settings;
                }

                Dictionary<string, string> dict = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string[] lines = File.ReadAllLines(path);
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    if (string.IsNullOrWhiteSpace(line))
                    {
                        continue;
                    }

                    string trimmed = line.Trim();
                    if (trimmed.StartsWith("#") || trimmed.StartsWith(";"))
                    {
                        continue;
                    }

                    int eqIndex = trimmed.IndexOf('=');
                    if (eqIndex <= 0)
                    {
                        continue;
                    }

                    string key = trimmed.Substring(0, eqIndex).Trim();
                    string val = trimmed.Substring(eqIndex + 1).Trim();
                    dict[key] = val;
                }

                string raw;
                if (dict.TryGetValue("Corner", out raw))
                {
                    OverlayCorner parsedCorner;
                    if (Enum.TryParse<OverlayCorner>(raw, true, out parsedCorner)) settings.Corner = parsedCorner;
                }
                bool b;
                int n;
                float f;

                if (dict.TryGetValue("UseCustomPosition", out raw) && bool.TryParse(raw, out b)) settings.UseCustomPosition = b;
                if (dict.TryGetValue("CustomX", out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) settings.CustomX = n;
                if (dict.TryGetValue("CustomY", out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) settings.CustomY = n;
                if (dict.TryGetValue("ShowFps", out raw) && bool.TryParse(raw, out b)) settings.ShowFps = b;
                if (dict.TryGetValue("ShowGpuTemp", out raw) && bool.TryParse(raw, out b)) settings.ShowGpuTemp = b;
                if (dict.TryGetValue("ShowCpuTemp", out raw) && bool.TryParse(raw, out b)) settings.ShowCpuTemp = b;
                if (dict.TryGetValue("ShowTime", out raw) && bool.TryParse(raw, out b)) settings.ShowTime = b;
                if (dict.TryGetValue("ShowTimeLabel", out raw) && bool.TryParse(raw, out b)) settings.ShowTimeLabel = b;
                if (dict.TryGetValue("ShowBackground", out raw) && bool.TryParse(raw, out b)) settings.ShowBackground = b;
                if (dict.TryGetValue("Use24Hour", out raw) && bool.TryParse(raw, out b)) settings.Use24Hour = b;
                if (dict.TryGetValue("ShowSeconds", out raw) && bool.TryParse(raw, out b)) settings.ShowSeconds = b;
                if (dict.TryGetValue("FontName", out raw) && !string.IsNullOrWhiteSpace(raw)) settings.FontName = raw.Trim();
                if (dict.TryGetValue("FontSize", out raw) && float.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out f) && f >= 7f && f <= 48f) settings.FontSize = f;
                if (dict.TryGetValue("OpacityPercent", out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 20 && n <= 100) settings.OpacityPercent = n;
                if (dict.TryGetValue("Margin", out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 0 && n <= 200) settings.Margin = n;

                settings.LockBoth = ParseHotkey(dict, "LockBoth", "Ctrl+Alt+1", settings.Errors);
                settings.LockKeyboard = ParseHotkey(dict, "LockKeyboard", "Ctrl+Alt+2", settings.Errors);
                settings.LockMouse = ParseHotkey(dict, "LockMouse", "Ctrl+Alt+3", settings.Errors);
                settings.Unlock = ParseHotkey(dict, "Unlock", "Ctrl+Alt+U", settings.Errors);

                if (dict.TryGetValue("AutoUnlockMinutes", out raw) && int.TryParse(raw, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) && n >= 0) settings.AutoUnlockMinutes = n;
                if (dict.TryGetValue("FreezeMouseMovement", out raw) && bool.TryParse(raw, out b)) settings.FreezeMouseMovement = b;
                if (dict.TryGetValue("ShowLockBadge", out raw) && bool.TryParse(raw, out b)) settings.ShowLockBadge = b;
            }
            catch
            {
            }

            return settings;
        }

        private static Hotkey ParseHotkey(Dictionary<string, string> dict, string key, string fallback, List<string> errors)
        {
            string raw;
            if (!dict.TryGetValue(key, out raw) || raw.Length == 0)
            {
                raw = fallback;
            }

            Hotkey parsed = Hotkey.Parse(raw);
            if (parsed == null)
            {
                errors.Add(key + "=" + raw + " is invalid, using " + fallback);
                parsed = Hotkey.Parse(fallback);
            }
            return parsed;
        }

        public void Save(string path)
        {
            try
            {
                string[] lines = new string[]
                {
                    "; Aegis Overlay settings (Author: Nestor)",
                    "; Edit and save, then choose Tray Menu > Reload settings.",
                    "",
                    "; --- Performance & Clock HUD ---",
                    "Corner=" + Corner.ToString(),
                    "UseCustomPosition=" + UseCustomPosition.ToString(),
                    "CustomX=" + CustomX.ToString(CultureInfo.InvariantCulture),
                    "CustomY=" + CustomY.ToString(CultureInfo.InvariantCulture),
                    "ShowFps=" + ShowFps.ToString(),
                    "ShowGpuTemp=" + ShowGpuTemp.ToString(),
                    "ShowCpuTemp=" + ShowCpuTemp.ToString(),
                    "ShowTime=" + ShowTime.ToString(),
                    "ShowTimeLabel=" + ShowTimeLabel.ToString(),
                    "ShowBackground=" + ShowBackground.ToString(),
                    "Use24Hour=" + Use24Hour.ToString(),
                    "ShowSeconds=" + ShowSeconds.ToString(),
                    "FontName=" + (!string.IsNullOrWhiteSpace(FontName) ? FontName : "Bahnschrift"),
                    "FontSize=" + FontSize.ToString(CultureInfo.InvariantCulture),
                    "OpacityPercent=" + OpacityPercent.ToString(CultureInfo.InvariantCulture),
                    "Margin=" + Margin.ToString(CultureInfo.InvariantCulture),
                    "",
                    "; --- Input Locker ---",
                    "; Hotkey format: Ctrl+Alt+1, Ctrl+Shift+F12, Win+Alt+K, etc.",
                    "LockBoth=" + (LockBoth != null ? LockBoth.Text : "Ctrl+Alt+1"),
                    "LockKeyboard=" + (LockKeyboard != null ? LockKeyboard.Text : "Ctrl+Alt+2"),
                    "LockMouse=" + (LockMouse != null ? LockMouse.Text : "Ctrl+Alt+3"),
                    "Unlock=" + (Unlock != null ? Unlock.Text : "Ctrl+Alt+U"),
                    "; Failsafe: automatically unlock after N minutes (0 = never)",
                    "AutoUnlockMinutes=" + AutoUnlockMinutes.ToString(CultureInfo.InvariantCulture),
                    "FreezeMouseMovement=" + FreezeMouseMovement.ToString(),
                    "ShowLockBadge=" + ShowLockBadge.ToString()
                };
                File.WriteAllLines(path, lines);
            }
            catch
            {
            }
        }

        public string GetTimeFormat()
        {
            if (Use24Hour)
            {
                return ShowSeconds ? "HH:mm:ss" : "HH:mm";
            }
            return ShowSeconds ? "h:mm:ss tt" : "h:mm tt";
        }
    }

    internal static class NativeMethods
    {
        public const int GWL_EXSTYLE = -20;

        public const int WS_EX_TOPMOST = 0x00000008;
        public const int WS_EX_TRANSPARENT = 0x00000020;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_LAYERED = 0x00080000;
        public const int WS_EX_NOACTIVATE = 0x08000000;

        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int MA_NOACTIVATE = 3;
        public const int WM_DISPLAYCHANGE = 0x007E;

        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public const int WM_MOUSEMOVE = 0x0200;

        public const int VK_R = 0x52;
        public const int VK_SHIFT = 0x10;
        public const int VK_CONTROL = 0x11;
        public const int VK_MENU = 0x12;
        public const int VK_LWIN = 0x5B;
        public const int VK_RWIN = 0x5C;

        public const int WH_KEYBOARD_LL = 13;
        public const int WH_MOUSE_LL = 14;
        public const uint LLKHF_ALTDOWN = 0x20;

        public const byte AC_SRC_OVER = 0x00;
        public const byte AC_SRC_ALPHA = 0x01;
        public const int ULW_ALPHA = 0x00000002;

        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOMOVE = 0x0002;
        public const uint SWP_NOZORDER = 0x0004;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint SWP_FRAMECHANGED = 0x0020;
        public const uint SWP_NOOWNERZORDER = 0x0200;

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;

            public POINT(int x, int y)
            {
                X = x;
                Y = y;
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SIZE
        {
            public int Width;
            public int Height;

            public SIZE(int width, int height)
            {
                Width = width;
                Height = height;
            }
        }

        [StructLayout(LayoutKind.Sequential, Pack = 1)]
        public struct BLENDFUNCTION
        {
            public byte BlendOp;
            public byte BlendFlags;
            public byte SourceConstantAlpha;
            public byte AlphaFormat;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KBDLLHOOKSTRUCT
        {
            public uint vkCode;
            public uint scanCode;
            public uint flags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        public delegate IntPtr LowLevelHookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern uint GetDpiForWindow(IntPtr hwnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SetWindowsHookEx(int idHook, LowLevelHookProc lpfn, IntPtr hMod, uint dwThreadId);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnhookWindowsHookEx(IntPtr hhk);

        [DllImport("user32.dll")]
        public static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern IntPtr GetModuleHandle(string lpModuleName);

        [DllImport("user32.dll", ExactSpelling = true, SetLastError = true)]
        public static extern bool UpdateLayeredWindow(
            IntPtr hwnd,
            IntPtr hdcDst,
            ref POINT pptDst,
            ref SIZE psize,
            IntPtr hdcSrc,
            ref POINT pptSrc,
            int crKey,
            ref BLENDFUNCTION pblend,
            int dwFlags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(
            IntPtr hWnd,
            IntPtr hWndInsertAfter,
            int X,
            int Y,
            int cx,
            int cy,
            uint uFlags);

        [DllImport("user32.dll")]
        public static extern IntPtr GetDC(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern IntPtr CreateCompatibleDC(IntPtr hDC);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern bool DeleteDC(IntPtr hdc);

        [DllImport("gdi32.dll")]
        public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);

        [DllImport("gdi32.dll", SetLastError = true)]
        public static extern bool DeleteObject(IntPtr hObject);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);
    }

    internal sealed class NvmlGpuProvider : IDisposable
    {
        private readonly object _nvmlLock = new object();
        private bool _initialized;
        private IntPtr _device = IntPtr.Zero;

        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlInit_v2();

        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlShutdown();

        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlDeviceGetHandleByIndex_v2(uint index, out IntPtr device);

        [DllImport("nvml.dll", CallingConvention = CallingConvention.Cdecl)]
        private static extern int nvmlDeviceGetTemperature(IntPtr device, uint sensorType, out uint temp);

        public bool IsAvailable
        {
            get
            {
                lock (_nvmlLock)
                {
                    return _initialized && _device != IntPtr.Zero;
                }
            }
        }

        public NvmlGpuProvider()
        {
        }

        private void EnsureInitialized()
        {
            if (_initialized && _device != IntPtr.Zero)
            {
                return;
            }

            try
            {
                if (!_initialized && nvmlInit_v2() == 0)
                {
                    _initialized = true;
                }
                if (_initialized && _device == IntPtr.Zero)
                {
                    if (nvmlDeviceGetHandleByIndex_v2(0, out _device) != 0)
                    {
                        _device = IntPtr.Zero;
                    }
                }
            }
            catch
            {
                _initialized = false;
                _device = IntPtr.Zero;
            }
        }

        public int? ReadGpuTempC()
        {
            lock (_nvmlLock)
            {
                EnsureInitialized();
                if (!_initialized || _device == IntPtr.Zero)
                {
                    return null;
                }

                try
                {
                    uint temp;
                    if (nvmlDeviceGetTemperature(_device, 0, out temp) == 0)
                    {
                        if (temp >= 5 && temp <= 125)
                        {
                            return (int)temp;
                        }
                    }
                }
                catch
                {
                }

                return null;
            }
        }

        public void Release()
        {
            lock (_nvmlLock)
            {
                if (_initialized)
                {
                    try
                    {
                        nvmlShutdown();
                    }
                    catch
                    {
                    }
                    _initialized = false;
                    _device = IntPtr.Zero;
                }
            }
        }

        public void Dispose()
        {
            Release();
        }
    }

    internal sealed class CpuTempProvider : IDisposable
    {
        private enum SourceKind
        {
            Unknown,
            AcerGamingWmi,
            AcpiThermalZone,
            PerfThermalZone,
            LibreHardwareMonitor,
            OpenHardwareMonitor,
            None
        }

        private SourceKind _cachedSource = SourceKind.Unknown;
        private uint _acerWorkingInput = 0x0101u;
        private ManagementScope _wmiScope;
        private ManagementScope _cimScope;

        public string ActiveSourceName
        {
            get { return _cachedSource.ToString(); }
        }

        private ManagementScope GetOrConnectWmiScope()
        {
            if (_wmiScope == null || !_wmiScope.IsConnected)
            {
                _wmiScope = new ManagementScope(@"\\.\root\wmi");
                _wmiScope.Connect();
            }
            return _wmiScope;
        }

        private ManagementScope GetOrConnectCimScope()
        {
            if (_cimScope == null || !_cimScope.IsConnected)
            {
                _cimScope = new ManagementScope(@"\\.\root\cimv2");
                _cimScope.Connect();
            }
            return _cimScope;
        }

        public int? ReadCpuTempC()
        {
            if (_cachedSource == SourceKind.None)
            {
                return null;
            }

            if (_cachedSource != SourceKind.Unknown)
            {
                int? cached = ReadFromSource(_cachedSource);
                if (cached.HasValue)
                {
                    return cached;
                }
            }

            SourceKind[] order = new SourceKind[]
            {
                SourceKind.AcerGamingWmi,
                SourceKind.AcpiThermalZone,
                SourceKind.PerfThermalZone,
                SourceKind.LibreHardwareMonitor,
                SourceKind.OpenHardwareMonitor
            };

            for (int i = 0; i < order.Length; i++)
            {
                int? val = ReadFromSource(order[i]);
                if (val.HasValue)
                {
                    _cachedSource = order[i];
                    return val;
                }
            }

            _cachedSource = SourceKind.None;
            return null;
        }

        private int? ReadFromSource(SourceKind kind)
        {
            switch (kind)
            {
                case SourceKind.AcerGamingWmi:
                    return TryReadAcerGamingWmi();
                case SourceKind.AcpiThermalZone:
                    return TryReadAcpiThermalZone();
                case SourceKind.PerfThermalZone:
                    return TryReadPerfThermalZone();
                case SourceKind.LibreHardwareMonitor:
                    return TryReadHardwareMonitorNamespace(@"\\.\root\LibreHardwareMonitor");
                case SourceKind.OpenHardwareMonitor:
                    return TryReadHardwareMonitorNamespace(@"\\.\root\OpenHardwareMonitor");
                default:
                    return null;
            }
        }

        private int? TryReadAcerGamingWmi()
        {
            try
            {
                ManagementScope scope = GetOrConnectWmiScope();

                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT * FROM AcerGamingFunction")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject instance in results)
                    {
                        using (instance)
                        {
                            uint[] candidateInputs = new uint[] { _acerWorkingInput, 0x0101u, 0x01u };
                            for (int i = 0; i < candidateInputs.Length; i++)
                            {
                                if (i > 0 && candidateInputs[i] == candidateInputs[0])
                                {
                                    continue;
                                }

                                using (ManagementBaseObject inParams = instance.GetMethodParameters("GetGamingSysInfo"))
                                {
                                    inParams["gmInput"] = candidateInputs[i];
                                    using (ManagementBaseObject outParams = instance.InvokeMethod("GetGamingSysInfo", inParams, null))
                                    {
                                        if (outParams != null && outParams["gmOutput"] != null)
                                        {
                                            ulong raw = Convert.ToUInt64(outParams["gmOutput"], CultureInfo.InvariantCulture);
                                            if ((raw & 0xFFUL) == 0UL)
                                            {
                                                int temp = (int)((raw >> 8) & 0xFFUL);
                                                if (temp >= 15 && temp <= 115)
                                                {
                                                    _acerWorkingInput = candidateInputs[i];
                                                    return temp;
                                                }
                                            }
                                        }
                                    }
                                }
                            }
                            break;
                        }
                    }
                }
            }
            catch
            {
                _wmiScope = null;
            }

            return null;
        }

        private int? TryReadAcpiThermalZone()
        {
            try
            {
                ManagementScope scope = GetOrConnectWmiScope();

                int? best = null;
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object rawObj = obj["CurrentTemperature"];
                            if (rawObj == null)
                            {
                                continue;
                            }

                            double tenthsKelvin = Convert.ToDouble(rawObj, CultureInfo.InvariantCulture);
                            int c = (int)Math.Round((tenthsKelvin / 10.0) - 273.15);
                            if (c >= 15 && c <= 115)
                            {
                                if (!best.HasValue || c > best.Value)
                                {
                                    best = c;
                                }
                            }
                        }
                    }
                }
                return best;
            }
            catch
            {
                _wmiScope = null;
                return null;
            }
        }

        private int? TryReadPerfThermalZone()
        {
            try
            {
                ManagementScope scope = GetOrConnectCimScope();

                int? best = null;
                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope,
                    new ObjectQuery("SELECT Temperature, HighPrecisionTemperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            int? candidate = null;
                            object hpObj = obj["HighPrecisionTemperature"];
                            if (hpObj != null)
                            {
                                double hp = Convert.ToDouble(hpObj, CultureInfo.InvariantCulture);
                                if (hp > 2000.0)
                                {
                                    int c = (int)Math.Round((hp / 10.0) - 273.15);
                                    if (c >= 15 && c <= 115)
                                    {
                                        candidate = c;
                                    }
                                }
                            }

                            if (!candidate.HasValue)
                            {
                                object tObj = obj["Temperature"];
                                if (tObj != null)
                                {
                                    double k = Convert.ToDouble(tObj, CultureInfo.InvariantCulture);
                                    int c = (int)Math.Round(k - 273.15);
                                    if (c >= 15 && c <= 115)
                                    {
                                        candidate = c;
                                    }
                                }
                            }

                            if (candidate.HasValue && (!best.HasValue || candidate.Value > best.Value))
                            {
                                best = candidate.Value;
                            }
                        }
                    }
                }
                return best;
            }
            catch
            {
                _cimScope = null;
                return null;
            }
        }

        private static int? TryReadHardwareMonitorNamespace(string wmiPath)
        {
            try
            {
                ManagementScope scope = new ManagementScope(wmiPath);
                scope.Connect();

                using (ManagementObjectSearcher searcher = new ManagementObjectSearcher(
                    scope,
                    new ObjectQuery("SELECT Name, Value FROM Sensor WHERE SensorType='Temperature' AND Name LIKE '%CPU%'")))
                using (ManagementObjectCollection results = searcher.Get())
                {
                    int? best = null;
                    foreach (ManagementObject obj in results)
                    {
                        using (obj)
                        {
                            object valObj = obj["Value"];
                            if (valObj == null)
                            {
                                continue;
                            }
                            int c = (int)Math.Round(Convert.ToDouble(valObj, CultureInfo.InvariantCulture));
                            if (c >= 15 && c <= 115)
                            {
                                string name = obj["Name"] != null ? obj["Name"].ToString() : string.Empty;
                                if (name.IndexOf("Package", StringComparison.OrdinalIgnoreCase) >= 0
                                    || name.IndexOf("Tctl", StringComparison.OrdinalIgnoreCase) >= 0)
                                {
                                    return c;
                                }
                                if (!best.HasValue || c > best.Value)
                                {
                                    best = c;
                                }
                            }
                        }
                    }
                    return best;
                }
            }
            catch
            {
                return null;
            }
        }

        public void Dispose()
        {
        }
    }

    internal static class EtwNative
    {
        public const uint WNODE_FLAG_TRACED_GUID = 0x00020000;
        public const uint EVENT_TRACE_REAL_TIME_MODE = 0x00000100;
        public const uint EVENT_TRACE_CONTROL_STOP = 1;
        public const uint EVENT_CONTROL_CODE_ENABLE_PROVIDER = 1;
        public const byte TRACE_LEVEL_VERBOSE = 5;
        public const uint PROCESS_TRACE_MODE_REAL_TIME = 0x00000100;
        public const uint PROCESS_TRACE_MODE_EVENT_RECORD = 0x10000000;
        public const ulong INVALID_PROCESSTRACE_HANDLE = 0xFFFFFFFFFFFFFFFFUL;

        public static readonly Guid DxgiProviderGuid = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        public static readonly Guid D3d9ProviderGuid = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");

        public const ushort EventIdDxgiPresentStart = 42;
        public const ushort EventIdDxgiPresentMpoStart = 55;
        public const ushort EventIdD3d9PresentStart = 1;

        [UnmanagedFunctionPointer(CallingConvention.Winapi)]
        public delegate void EventRecordCallback(ref EVENT_RECORD eventRecord);

        [StructLayout(LayoutKind.Sequential)]
        public struct WNODE_HEADER
        {
            public uint BufferSize;
            public uint ProviderId;
            public ulong HistoricalContext;
            public long TimeStamp;
            public Guid Guid;
            public uint ClientContext;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct EVENT_TRACE_PROPERTIES
        {
            public WNODE_HEADER Wnode;
            public uint BufferSize;
            public uint MinimumBuffers;
            public uint MaximumBuffers;
            public uint MaximumFileSize;
            public uint LogFileMode;
            public uint FlushTimer;
            public uint EnableFlags;
            public int AgeLimit;
            public uint NumberOfBuffers;
            public uint FreeBuffers;
            public uint EventsLost;
            public uint BuffersWritten;
            public uint LogBuffersLost;
            public uint RealTimeBuffersLost;
            public IntPtr LoggerThreadId;
            public uint LogFileNameOffset;
            public uint LoggerNameOffset;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct SYSTEMTIME
        {
            public ushort wYear;
            public ushort wMonth;
            public ushort wDayOfWeek;
            public ushort wDay;
            public ushort wHour;
            public ushort wMinute;
            public ushort wSecond;
            public ushort wMilliseconds;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TIME_ZONE_INFORMATION
        {
            public int Bias;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public ushort[] StandardName;
            public SYSTEMTIME StandardDate;
            public int StandardBias;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 32)]
            public ushort[] DaylightName;
            public SYSTEMTIME DaylightDate;
            public int DaylightBias;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct TRACE_LOGFILE_HEADER
        {
            public uint BufferSize;
            public uint Version;
            public uint ProviderVersion;
            public uint NumberOfProcessors;
            public long EndTime;
            public uint TimerResolution;
            public uint MaximumFileSize;
            public uint LogFileMode;
            public uint BuffersWritten;
            public uint StartBuffers;
            public uint PointerSize;
            public uint EventsLost;
            public uint CpuSpeedInMHz;
            public IntPtr LoggerName;
            public IntPtr LogFileName;
            public TIME_ZONE_INFORMATION TimeZone;
            public long BootTime;
            public long PerfFreq;
            public long StartTime;
            public uint ReservedFlags;
            public uint BuffersLost;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct EVENT_TRACE_HEADER
        {
            public ushort Size;
            public ushort HeaderType;
            public uint Version;
            public uint ThreadId;
            public uint ProcessId;
            public long TimeStamp;
            public Guid Guid;
            public uint ClientContext;
            public uint Flags;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct EVENT_TRACE
        {
            public EVENT_TRACE_HEADER Header;
            public uint InstanceId;
            public uint ParentInstanceId;
            public Guid ParentGuid;
            public IntPtr MofData;
            public uint MofLength;
            public uint ClientContext;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        public struct EVENT_TRACE_LOGFILEW
        {
            public IntPtr LogFileName;
            public IntPtr LoggerName;
            public long CurrentTime;
            public uint BuffersRead;
            public uint ProcessTraceMode;
            public EVENT_TRACE CurrentEvent;
            public TRACE_LOGFILE_HEADER LogfileHeader;
            public IntPtr BufferCallback;
            public uint BufferSize;
            public uint Filled;
            public uint EventsLost;
            public IntPtr EventRecordCallback;
            public uint IsKernelTrace;
            public IntPtr Context;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct EVENT_DESCRIPTOR
        {
            public ushort Id;
            public byte Version;
            public byte Channel;
            public byte Level;
            public byte Opcode;
            public ushort Task;
            public ulong Keyword;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct EVENT_HEADER
        {
            public ushort Size;
            public ushort HeaderType;
            public ushort Flags;
            public ushort EventProperty;
            public uint ThreadId;
            public uint ProcessId;
            public long TimeStamp;
            public Guid ProviderId;
            public EVENT_DESCRIPTOR EventDescriptor;
            public uint KernelTime;
            public uint UserTime;
            public Guid ActivityId;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct ETW_BUFFER_CONTEXT
        {
            public byte ProcessorNumber;
            public byte Alignment;
            public ushort LoggerId;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct EVENT_RECORD
        {
            public EVENT_HEADER EventHeader;
            public ETW_BUFFER_CONTEXT BufferContext;
            public ushort ExtendedDataCount;
            public ushort UserDataLength;
            public IntPtr ExtendedData;
            public IntPtr UserData;
            public IntPtr UserContext;
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        public static extern uint StartTraceW(
            out ulong traceHandle,
            string instanceName,
            IntPtr properties);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)]
        public static extern uint ControlTraceW(
            ulong traceHandle,
            string instanceName,
            IntPtr properties,
            uint controlCode);

        [DllImport("advapi32.dll")]
        public static extern uint EnableTraceEx2(
            ulong traceHandle,
            ref Guid providerId,
            uint controlCode,
            byte level,
            ulong matchAnyKeyword,
            ulong matchAllKeyword,
            uint timeout,
            IntPtr enableParameters);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        public static extern ulong OpenTraceW(ref EVENT_TRACE_LOGFILEW logfile);

        [DllImport("advapi32.dll")]
        public static extern uint ProcessTrace(
            ulong[] handleArray,
            uint handleCount,
            IntPtr startTime,
            IntPtr endTime);

        [DllImport("advapi32.dll")]
        public static extern uint CloseTrace(ulong traceHandle);

        public static bool VerifyStructSizes()
        {
            return Marshal.SizeOf(typeof(EVENT_TRACE_PROPERTIES)) == 120
                && Marshal.SizeOf(typeof(EVENT_TRACE_LOGFILEW)) == 448
                && Marshal.SizeOf(typeof(EVENT_HEADER)) == 80
                && Marshal.SizeOf(typeof(EVENT_RECORD)) == 112;
        }
    }

    internal sealed class EtwFpsProvider : IDisposable
    {
        private const string SessionName = "AegisOverlay_EtwFps";

        private readonly object _frameLock = new object();
        private readonly Dictionary<uint, Queue<long>> _pidFrameTicks = new Dictionary<uint, Queue<long>>();
        private readonly Dictionary<uint, string> _pidNameCache = new Dictionary<uint, string>();

        private ulong _sessionHandle;
        private ulong _openTraceHandle = EtwNative.INVALID_PROCESSTRACE_HANDLE;
        private IntPtr _loggerNamePtr = IntPtr.Zero;
        private EtwNative.EventRecordCallback _callbackDelegate;
        private Thread _traceThread;
        private volatile bool _disposed;
        private volatile bool _isActive;

        public bool IsActive
        {
            get { return _isActive; }
        }

        public EtwFpsProvider()
        {
            StartSession();
        }

        private static IntPtr AllocTraceProperties(out int totalSize)
        {
            int structSize = Marshal.SizeOf(typeof(EtwNative.EVENT_TRACE_PROPERTIES));
            int extraBytes = (SessionName.Length + 1) * 2 + 512;
            totalSize = structSize + extraBytes;

            IntPtr ptr = Marshal.AllocHGlobal(totalSize);
            byte[] zeros = new byte[totalSize];
            Marshal.Copy(zeros, 0, ptr, totalSize);

            EtwNative.EVENT_TRACE_PROPERTIES props = new EtwNative.EVENT_TRACE_PROPERTIES();
            props.Wnode.BufferSize = (uint)totalSize;
            props.Wnode.Flags = EtwNative.WNODE_FLAG_TRACED_GUID;
            props.Wnode.ClientContext = 1;
            props.Wnode.Guid = Guid.NewGuid();
            props.BufferSize = 64;
            props.MinimumBuffers = 4;
            props.MaximumBuffers = 16;
            props.LogFileMode = EtwNative.EVENT_TRACE_REAL_TIME_MODE;
            props.FlushTimer = 1;
            props.LoggerNameOffset = (uint)structSize;
            props.LogFileNameOffset = 0;

            Marshal.StructureToPtr(props, ptr, false);
            return ptr;
        }

        private void StartSession()
        {
            if (!IsElevated())
            {
                return;
            }

            IntPtr stopProps = IntPtr.Zero;
            IntPtr startProps = IntPtr.Zero;
            try
            {
                int stopSize;
                stopProps = AllocTraceProperties(out stopSize);
                EtwNative.ControlTraceW(0UL, SessionName, stopProps, EtwNative.EVENT_TRACE_CONTROL_STOP);

                int startSize;
                startProps = AllocTraceProperties(out startSize);
                uint startResult = EtwNative.StartTraceW(out _sessionHandle, SessionName, startProps);
                if (startResult != 0)
                {
                    _sessionHandle = 0;
                    return;
                }

                Guid dxgi = EtwNative.DxgiProviderGuid;
                Guid d3d9 = EtwNative.D3d9ProviderGuid;
                EtwNative.EnableTraceEx2(_sessionHandle, ref dxgi, EtwNative.EVENT_CONTROL_CODE_ENABLE_PROVIDER, EtwNative.TRACE_LEVEL_VERBOSE, 0xFFFFFFFFFFFFFFFFUL, 0UL, 0, IntPtr.Zero);
                EtwNative.EnableTraceEx2(_sessionHandle, ref d3d9, EtwNative.EVENT_CONTROL_CODE_ENABLE_PROVIDER, EtwNative.TRACE_LEVEL_VERBOSE, 0xFFFFFFFFFFFFFFFFUL, 0UL, 0, IntPtr.Zero);

                _callbackDelegate = new EtwNative.EventRecordCallback(OnEventRecord);
                _loggerNamePtr = Marshal.StringToHGlobalUni(SessionName);

                EtwNative.EVENT_TRACE_LOGFILEW logfile = new EtwNative.EVENT_TRACE_LOGFILEW();
                logfile.LoggerName = _loggerNamePtr;
                logfile.ProcessTraceMode = EtwNative.PROCESS_TRACE_MODE_REAL_TIME | EtwNative.PROCESS_TRACE_MODE_EVENT_RECORD;
                logfile.EventRecordCallback = Marshal.GetFunctionPointerForDelegate(_callbackDelegate);

                _openTraceHandle = EtwNative.OpenTraceW(ref logfile);
                if (_openTraceHandle == EtwNative.INVALID_PROCESSTRACE_HANDLE)
                {
                    StopTraceSession();
                    return;
                }

                _isActive = true;
                _traceThread = new Thread(ProcessTraceLoop);
                _traceThread.IsBackground = true;
                _traceThread.Name = "AegisOverlay_EtwLoop";
                _traceThread.Start();
            }
            catch
            {
                _isActive = false;
            }
            finally
            {
                if (stopProps != IntPtr.Zero) Marshal.FreeHGlobal(stopProps);
                if (startProps != IntPtr.Zero) Marshal.FreeHGlobal(startProps);
            }
        }

        private void ProcessTraceLoop()
        {
            try
            {
                ulong[] handles = new ulong[] { _openTraceHandle };
                EtwNative.ProcessTrace(handles, 1, IntPtr.Zero, IntPtr.Zero);
            }
            catch
            {
            }
            finally
            {
                _isActive = false;
            }
        }

        private void OnEventRecord(ref EtwNative.EVENT_RECORD record)
        {
            if (_disposed)
            {
                return;
            }

            Guid provider = record.EventHeader.ProviderId;
            ushort id = record.EventHeader.EventDescriptor.Id;
            bool isPresent = (provider == EtwNative.DxgiProviderGuid
                    && (id == EtwNative.EventIdDxgiPresentStart || id == EtwNative.EventIdDxgiPresentMpoStart))
                || (provider == EtwNative.D3d9ProviderGuid && id == EtwNative.EventIdD3d9PresentStart);

            if (!isPresent)
            {
                return;
            }

            uint pid = record.EventHeader.ProcessId;
            if (pid == 0)
            {
                return;
            }

            long now = Stopwatch.GetTimestamp();
            long window = Stopwatch.Frequency;

            lock (_frameLock)
            {
                Queue<long> q;
                if (!_pidFrameTicks.TryGetValue(pid, out q))
                {
                    q = new Queue<long>(128);
                    _pidFrameTicks[pid] = q;
                }

                q.Enqueue(now);
                while (q.Count > 0 && (now - q.Peek()) > window)
                {
                    q.Dequeue();
                }
            }
        }

        public int? GetForegroundFps()
        {
            if (!_isActive)
            {
                return null;
            }

            IntPtr hwnd = NativeMethods.GetForegroundWindow();
            if (hwnd == IntPtr.Zero)
            {
                return null;
            }

            uint pid;
            NativeMethods.GetWindowThreadProcessId(hwnd, out pid);
            if (pid == 0)
            {
                return null;
            }

            if (IsShellProcess(pid))
            {
                return null;
            }

            long now = Stopwatch.GetTimestamp();
            long window = Stopwatch.Frequency;

            lock (_frameLock)
            {
                Queue<long> q;
                if (!_pidFrameTicks.TryGetValue(pid, out q))
                {
                    return null;
                }

                while (q.Count > 0 && (now - q.Peek()) > window)
                {
                    q.Dequeue();
                }

                return q.Count > 0 ? (int?)q.Count : null;
            }
        }

        private bool IsShellProcess(uint pid)
        {
            string procName;
            lock (_frameLock)
            {
                if (!_pidNameCache.TryGetValue(pid, out procName))
                {
                    procName = string.Empty;
                    try
                    {
                        using (Process p = Process.GetProcessById((int)pid))
                        {
                            procName = p.ProcessName ?? string.Empty;
                        }
                    }
                    catch
                    {
                    }

                    if (_pidNameCache.Count > 128)
                    {
                        _pidNameCache.Clear();
                    }
                    _pidNameCache[pid] = procName;
                }
            }

            return string.Equals(procName, "explorer", StringComparison.OrdinalIgnoreCase)
                || string.Equals(procName, "ShellExperienceHost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(procName, "StartMenuExperienceHost", StringComparison.OrdinalIgnoreCase)
                || string.Equals(procName, "SearchHost", StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsElevated()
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

        private void StopTraceSession()
        {
            if (_sessionHandle != 0)
            {
                int size;
                IntPtr stopProps = AllocTraceProperties(out size);
                try
                {
                    EtwNative.ControlTraceW(0UL, SessionName, stopProps, EtwNative.EVENT_TRACE_CONTROL_STOP);
                }
                catch
                {
                }
                finally
                {
                    Marshal.FreeHGlobal(stopProps);
                }
                _sessionHandle = 0;
            }
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;
            _isActive = false;

            StopTraceSession();

            if (_openTraceHandle != EtwNative.INVALID_PROCESSTRACE_HANDLE)
            {
                try
                {
                    EtwNative.CloseTrace(_openTraceHandle);
                }
                catch
                {
                }
                _openTraceHandle = EtwNative.INVALID_PROCESSTRACE_HANDLE;
            }

            if (_traceThread != null && _traceThread.IsAlive)
            {
                _traceThread.Join(500);
            }

            if (_loggerNamePtr != IntPtr.Zero)
            {
                Marshal.FreeHGlobal(_loggerNamePtr);
                _loggerNamePtr = IntPtr.Zero;
            }
        }
    }

    internal sealed class LockBadgeForm : Form
    {
        public LockBadgeForm()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            BackColor = Color.FromArgb(200, 35, 35);
            Opacity = 0.88;
            DoubleBuffered = true;
            Size = new Size(34, 34);
            using (GraphicsPath gp = new GraphicsPath())
            {
                gp.AddEllipse(0, 0, 34, 34);
                Region = new Region(gp);
            }
        }

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                    | NativeMethods.WS_EX_TRANSPARENT
                    | NativeMethods.WS_EX_TOOLWINDOW
                    | NativeMethods.WS_EX_NOACTIVATE
                    | NativeMethods.WS_EX_TOPMOST;
                return cp;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            using (Pen p = new Pen(Color.White, 2.5f))
            {
                g.DrawArc(p, 12, 7, 10, 11, 180, 180);
            }
            using (SolidBrush w = new SolidBrush(Color.White))
            {
                g.FillRectangle(w, 9, 14, 16, 12);
            }
            using (SolidBrush r = new SolidBrush(BackColor))
            {
                g.FillEllipse(r, 15, 17, 4, 4);
            }
        }

        public void ShowBadge()
        {
            Rectangle wa = Screen.PrimaryScreen.WorkingArea;
            Location = new Point(wa.Right - Width - 12, wa.Top + 12);
            if (!Visible)
            {
                Show();
            }
            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOOWNERZORDER);
        }
    }

    internal sealed class InputLockController : IDisposable
    {
        private AppSettings _settings;
        private readonly SynchronizationContext _uiContext;
        private readonly Action _toggleHudAction;
        private readonly Action _toggleMoveAction;
        private readonly System.Windows.Forms.Timer _autoUnlockTimer;
        private readonly HashSet<int> _swallowedDown = new HashSet<int>();

        private NativeMethods.LowLevelHookProc _kbProc;
        private NativeMethods.LowLevelHookProc _msProc;
        private IntPtr _kbHook = IntPtr.Zero;
        private IntPtr _msHook = IntPtr.Zero;

        private bool _kbLocked;
        private bool _msLocked;
        private bool _altRPressed;
        private bool _disposed;

        private bool _lCtrl;
        private bool _rCtrl;
        private bool _lAlt;
        private bool _rAlt;
        private bool _lShift;
        private bool _rShift;
        private bool _lWin;
        private bool _rWin;

        public event EventHandler LockStateChanged;

        public bool IsKeyboardLocked
        {
            get { return _kbLocked; }
        }

        public bool IsMouseLocked
        {
            get { return _msLocked; }
        }

        public bool IsAnyLocked
        {
            get { return _kbLocked || _msLocked; }
        }

        public bool HasKeyboardHook
        {
            get { return _kbHook != IntPtr.Zero; }
        }

        public InputLockController(
            AppSettings settings,
            SynchronizationContext uiContext,
            Action toggleHudAction,
            Action toggleMoveAction,
            bool installHooks)
        {
            _settings = settings;
            _uiContext = uiContext;
            _toggleHudAction = toggleHudAction;
            _toggleMoveAction = toggleMoveAction;

            _autoUnlockTimer = new System.Windows.Forms.Timer();
            _autoUnlockTimer.Tick += delegate { SetLock(false, false); };

            if (installHooks)
            {
                _kbProc = new NativeMethods.LowLevelHookProc(KeyboardHookCallback);
                _msProc = new NativeMethods.LowLevelHookProc(MouseHookCallback);
                _kbHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_KEYBOARD_LL, _kbProc, NativeMethods.GetModuleHandle(null), 0);

                SystemEvents.SessionSwitch += OnSessionSwitch;
            }
        }

        public void UpdateSettings(AppSettings settings)
        {
            _settings = settings;
            RefreshAutoUnlockTimer();
        }

        public void SetLock(bool kb, bool ms)
        {
            _kbLocked = kb;

            if (ms && _msHook == IntPtr.Zero && _msProc != null)
            {
                _msHook = NativeMethods.SetWindowsHookEx(NativeMethods.WH_MOUSE_LL, _msProc, NativeMethods.GetModuleHandle(null), 0);
            }
            else if (!ms && _msHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_msHook);
                _msHook = IntPtr.Zero;
            }
            _msLocked = ms && _msHook != IntPtr.Zero;

            RefreshAutoUnlockTimer();

            EventHandler handler = LockStateChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        public void ToggleLock(bool kb, bool ms)
        {
            if (_kbLocked == kb && _msLocked == ms)
            {
                SetLock(false, false);
            }
            else
            {
                SetLock(kb, ms);
            }
        }

        private void RefreshAutoUnlockTimer()
        {
            _autoUnlockTimer.Stop();
            if ((_kbLocked || _msLocked) && _settings != null && _settings.AutoUnlockMinutes > 0)
            {
                _autoUnlockTimer.Interval = _settings.AutoUnlockMinutes * 60000;
                _autoUnlockTimer.Start();
            }
        }

        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason == SessionSwitchReason.SessionLock
                || e.Reason == SessionSwitchReason.ConsoleDisconnect
                || e.Reason == SessionSwitchReason.RemoteDisconnect)
            {
                ClearModifierTracking();
                _swallowedDown.Clear();
                DispatchUi(delegate { SetLock(false, false); });
            }
        }

        private void DispatchUi(Action action)
        {
            if (action == null)
            {
                return;
            }
            if (_uiContext != null)
            {
                _uiContext.Post(delegate { action(); }, null);
            }
            else
            {
                action();
            }
        }

        private static bool IsKeyDownNow(int vk)
        {
            return (NativeMethods.GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        private void ClearModifierTracking()
        {
            _lCtrl = false;
            _rCtrl = false;
            _lAlt = false;
            _rAlt = false;
            _lShift = false;
            _rShift = false;
            _lWin = false;
            _rWin = false;
        }

        private void UpdateModifierKey(int vk, bool down)
        {
            switch (vk)
            {
                case 0xA2:
                    _lCtrl = down;
                    break;
                case 0xA3:
                    _rCtrl = down;
                    break;
                case 0x11:
                    _lCtrl = down;
                    if (!down) _rCtrl = false;
                    break;
                case 0xA4:
                    _lAlt = down;
                    break;
                case 0xA5:
                    _rAlt = down;
                    break;
                case 0x12:
                    _lAlt = down;
                    if (!down) _rAlt = false;
                    break;
                case 0xA0:
                    _lShift = down;
                    break;
                case 0xA1:
                    _rShift = down;
                    break;
                case 0x10:
                    _lShift = down;
                    if (!down) _rShift = false;
                    break;
                case 0x5B:
                    _lWin = down;
                    break;
                case 0x5C:
                    _rWin = down;
                    break;
            }
        }

        internal bool HandleKeyboardEvent(int vk, uint flags, bool down, bool up)
        {
            if (down)
            {
                UpdateModifierKey(vk, true);
            }
            else if (up)
            {
                UpdateModifierKey(vk, false);
            }

            bool ctrl = _lCtrl || _rCtrl || (!_kbLocked && IsKeyDownNow(NativeMethods.VK_CONTROL));
            bool alt = _lAlt || _rAlt || ((flags & NativeMethods.LLKHF_ALTDOWN) != 0) || (!_kbLocked && IsKeyDownNow(NativeMethods.VK_MENU));
            bool shift = _lShift || _rShift || (!_kbLocked && IsKeyDownNow(NativeMethods.VK_SHIFT));
            bool win = _lWin || _rWin || (!_kbLocked && (IsKeyDownNow(NativeMethods.VK_LWIN) || IsKeyDownNow(NativeMethods.VK_RWIN)));

            if (down)
            {
                Action lockAction = null;
                if (_settings.Unlock != null && _settings.Unlock.Matches(vk, ctrl, alt, shift, win))
                {
                    lockAction = delegate { SetLock(false, false); };
                }
                else if (_settings.LockBoth != null && _settings.LockBoth.Matches(vk, ctrl, alt, shift, win))
                {
                    lockAction = delegate { ToggleLock(true, true); };
                }
                else if (_settings.LockKeyboard != null && _settings.LockKeyboard.Matches(vk, ctrl, alt, shift, win))
                {
                    lockAction = delegate { ToggleLock(true, false); };
                }
                else if (_settings.LockMouse != null && _settings.LockMouse.Matches(vk, ctrl, alt, shift, win))
                {
                    lockAction = delegate { ToggleLock(false, true); };
                }

                if (lockAction != null)
                {
                    if (!_swallowedDown.Contains(vk))
                    {
                        _swallowedDown.Add(vk);
                        DispatchUi(lockAction);
                    }
                    return true;
                }

                if (_kbLocked)
                {
                    _swallowedDown.Add(vk);
                    return true;
                }

                if (vk == NativeMethods.VK_R && alt && !ctrl && !win && !_altRPressed)
                {
                    _altRPressed = true;
                    DispatchUi(shift ? _toggleMoveAction : _toggleHudAction);
                }
            }
            else if (up)
            {
                if (vk == NativeMethods.VK_R)
                {
                    _altRPressed = false;
                }
                if (_swallowedDown.Remove(vk))
                {
                    return true;
                }
            }

            return false;
        }

        private IntPtr KeyboardHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && !_disposed)
            {
                int msg = wParam.ToInt32();
                NativeMethods.KBDLLHOOKSTRUCT info = (NativeMethods.KBDLLHOOKSTRUCT)Marshal.PtrToStructure(
                    lParam, typeof(NativeMethods.KBDLLHOOKSTRUCT));
                int vk = (int)info.vkCode;
                bool down = (msg == NativeMethods.WM_KEYDOWN || msg == NativeMethods.WM_SYSKEYDOWN);
                bool up = (msg == NativeMethods.WM_KEYUP || msg == NativeMethods.WM_SYSKEYUP);

                if (HandleKeyboardEvent(vk, info.flags, down, up))
                {
                    return new IntPtr(1);
                }
            }

            return NativeMethods.CallNextHookEx(_kbHook, nCode, wParam, lParam);
        }

        private IntPtr MouseHookCallback(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0 && _msLocked && !_disposed)
            {
                if (wParam.ToInt32() != NativeMethods.WM_MOUSEMOVE || (_settings != null && _settings.FreezeMouseMovement))
                {
                    return new IntPtr(1);
                }
            }
            return NativeMethods.CallNextHookEx(_msHook, nCode, wParam, lParam);
        }

        public void Dispose()
        {
            if (_disposed)
            {
                return;
            }
            _disposed = true;

            try
            {
                SystemEvents.SessionSwitch -= OnSessionSwitch;
            }
            catch
            {
            }

            _kbLocked = false;
            _msLocked = false;
            ClearModifierTracking();
            _swallowedDown.Clear();

            if (_msHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_msHook);
                _msHook = IntPtr.Zero;
            }
            if (_kbHook != IntPtr.Zero)
            {
                NativeMethods.UnhookWindowsHookEx(_kbHook);
                _kbHook = IntPtr.Zero;
            }
            if (_autoUnlockTimer != null)
            {
                _autoUnlockTimer.Stop();
                _autoUnlockTimer.Dispose();
            }
        }
    }

    internal sealed class HudSegment
    {
        public string Label;
        public string Value;

        public HudSegment(string label, string value)
        {
            Label = label;
            Value = value;
        }
    }

    internal sealed class OverlayForm : Form
    {
        private AppSettings _settings;
        private readonly NvmlGpuProvider _gpuProvider;
        private readonly CpuTempProvider _cpuProvider;
        private readonly EtwFpsProvider _fpsProvider;
        private readonly System.Windows.Forms.Timer _uiTimer;
        private readonly System.Threading.Timer _pollTimer;

        private string _lastRenderedKey;
        private int _topMostTickCounter;

        private int _currentX;
        private int _currentY;
        private bool _isPositionUnlocked;
        private bool _isDragging;
        private Point _dragOffset;

        private int _pollBusy;
        private volatile bool _isHudVisible;
        private int _tempPollDivider;
        private int _cachedFps = -1;
        private int _cachedGpuTemp = -1;
        private int _cachedCpuTemp = -1;

        public event EventHandler PositionChanged;
        public event EventHandler UnlockStateChanged;

        public OverlayForm(
            AppSettings settings,
            NvmlGpuProvider gpuProvider,
            CpuTempProvider cpuProvider,
            EtwFpsProvider fpsProvider,
            bool enablePolling)
        {
            _settings = settings;
            _gpuProvider = gpuProvider;
            _cpuProvider = cpuProvider;
            _fpsProvider = fpsProvider;

            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            TopMost = true;
            StartPosition = FormStartPosition.Manual;
            Size = new Size(1, 1);

            if (enablePolling)
            {
                _pollTimer = new System.Threading.Timer(PollTelemetry, null, 1000, 1000);
            }

            _uiTimer = new System.Windows.Forms.Timer();
            _uiTimer.Interval = 250;
            _uiTimer.Tick += OnUiTimerTick;
        }

        public bool IsPositionUnlocked
        {
            get { return _isPositionUnlocked; }
        }

        protected override bool ShowWithoutActivation
        {
            get { return !_isPositionUnlocked; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_LAYERED
                    | NativeMethods.WS_EX_TOPMOST
                    | NativeMethods.WS_EX_TOOLWINDOW;

                if (!_isPositionUnlocked)
                {
                    cp.ExStyle |= NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_NOACTIVATE;
                }
                return cp;
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                _isHudVisible = false;
                if (_pollTimer != null)
                {
                    _pollTimer.Dispose();
                }
                if (_uiTimer != null)
                {
                    _uiTimer.Stop();
                    _uiTimer.Dispose();
                }
            }
            base.Dispose(disposing);
        }

        public void UpdateSettings(AppSettings settings)
        {
            _settings = settings;
            RefreshAppearance();
        }

        private void PollTelemetry(object state)
        {
            if (!_isHudVisible)
            {
                return;
            }

            if (Interlocked.Exchange(ref _pollBusy, 1) == 1)
            {
                return;
            }

            try
            {
                if (_settings.ShowFps)
                {
                    int? fps = _fpsProvider != null ? _fpsProvider.GetForegroundFps() : null;
                    Volatile.Write(ref _cachedFps, fps.HasValue ? fps.Value : -1);
                }
                else
                {
                    Volatile.Write(ref _cachedFps, -1);
                }

                bool pollTemps = (_tempPollDivider == 0);
                _tempPollDivider = (_tempPollDivider + 1) % 2;

                if (pollTemps)
                {
                    if (_settings.ShowGpuTemp)
                    {
                        int? gpu = _gpuProvider != null ? _gpuProvider.ReadGpuTempC() : null;
                        Volatile.Write(ref _cachedGpuTemp, gpu.HasValue ? gpu.Value : -1);
                    }
                    else
                    {
                        Volatile.Write(ref _cachedGpuTemp, -1);
                    }

                    if (_settings.ShowCpuTemp)
                    {
                        int? cpu = _cpuProvider != null ? _cpuProvider.ReadCpuTempC() : null;
                        Volatile.Write(ref _cachedCpuTemp, cpu.HasValue ? cpu.Value : -1);
                    }
                    else
                    {
                        Volatile.Write(ref _cachedCpuTemp, -1);
                    }
                }
                else
                {
                    if (!_settings.ShowGpuTemp)
                    {
                        Volatile.Write(ref _cachedGpuTemp, -1);
                    }
                    if (!_settings.ShowCpuTemp)
                    {
                        Volatile.Write(ref _cachedCpuTemp, -1);
                    }
                }
            }
            catch
            {
            }
            finally
            {
                Volatile.Write(ref _pollBusy, 0);
            }
        }

        public void ToggleOverlay()
        {
            if (Visible)
            {
                if (_isPositionUnlocked)
                {
                    SetPositionUnlocked(false);
                }
                _isHudVisible = false;
                _uiTimer.Stop();
                Hide();
                if (_gpuProvider != null)
                {
                    ThreadPool.QueueUserWorkItem(delegate { _gpuProvider.Release(); });
                }
            }
            else
            {
                ShowOverlay();
            }
        }

        public void TogglePositionUnlocked()
        {
            SetPositionUnlocked(!_isPositionUnlocked);
        }

        public void ShowOverlay()
        {
            _isHudVisible = true;
            _tempPollDivider = 0;
            if (!_uiTimer.Enabled)
            {
                _uiTimer.Start();
            }
            RenderOverlay(true);
            if (!Visible)
            {
                Show();
            }
            EnsureTopMost();
            if (_pollTimer != null)
            {
                ThreadPool.QueueUserWorkItem(PollTelemetry);
            }
        }

        public void RefreshAppearance()
        {
            if (!_settings.ShowGpuTemp && _gpuProvider != null)
            {
                ThreadPool.QueueUserWorkItem(delegate { _gpuProvider.Release(); });
            }
            if (_isHudVisible && _pollTimer != null)
            {
                _tempPollDivider = 0;
                ThreadPool.QueueUserWorkItem(PollTelemetry);
            }
            RenderOverlay(true);
            if (Visible)
            {
                EnsureTopMost();
            }
        }

        public void SetPositionUnlocked(bool unlocked)
        {
            if (_isPositionUnlocked == unlocked)
            {
                return;
            }

            _isPositionUnlocked = unlocked;
            _isDragging = false;

            if (unlocked && !Visible)
            {
                ShowOverlay();
            }

            if (IsHandleCreated)
            {
                int exStyle = NativeMethods.GetWindowLong(Handle, NativeMethods.GWL_EXSTYLE);
                if (unlocked)
                {
                    exStyle &= ~(NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_NOACTIVATE);
                }
                else
                {
                    exStyle |= NativeMethods.WS_EX_TRANSPARENT | NativeMethods.WS_EX_NOACTIVATE;
                }

                NativeMethods.SetWindowLong(Handle, NativeMethods.GWL_EXSTYLE, exStyle);

                uint flags = NativeMethods.SWP_FRAMECHANGED | NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER;
                if (!unlocked)
                {
                    flags |= NativeMethods.SWP_NOACTIVATE;
                }
                NativeMethods.SetWindowPos(Handle, IntPtr.Zero, 0, 0, 0, 0, flags);
            }

            Cursor = unlocked ? Cursors.SizeAll : Cursors.Default;
            RenderOverlay(true);

            if (unlocked && Visible)
            {
                EnsureTopMost();
                Activate();
            }

            EventHandler handler = UnlockStateChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        private void OnUiTimerTick(object sender, EventArgs e)
        {
            if (!Visible)
            {
                return;
            }

            RenderOverlay(false);

            _topMostTickCounter++;
            if (_topMostTickCounter >= 4)
            {
                _topMostTickCounter = 0;
                EnsureTopMost();
            }
        }

        private void EnsureTopMost()
        {
            if (!IsHandleCreated)
            {
                return;
            }

            NativeMethods.SetWindowPos(
                Handle,
                NativeMethods.HWND_TOPMOST,
                0, 0, 0, 0,
                NativeMethods.SWP_NOMOVE | NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOACTIVATE | NativeMethods.SWP_NOOWNERZORDER);
        }

        private void MoveWindowTo(int x, int y)
        {
            _currentX = x;
            _currentY = y;

            if (IsHandleCreated)
            {
                NativeMethods.SetWindowPos(
                    Handle,
                    NativeMethods.HWND_TOPMOST,
                    _currentX,
                    _currentY,
                    0,
                    0,
                    NativeMethods.SWP_NOSIZE | NativeMethods.SWP_NOZORDER | NativeMethods.SWP_NOACTIVATE);
            }
        }

        private void SaveCurrentCustomPosition()
        {
            _settings.CustomX = _currentX;
            _settings.CustomY = _currentY;
            _settings.UseCustomPosition = true;

            EventHandler handler = PositionChanged;
            if (handler != null)
            {
                handler(this, EventArgs.Empty);
            }
        }

        protected override bool IsInputKey(Keys keyData)
        {
            if (_isPositionUnlocked)
            {
                Keys key = keyData & Keys.KeyCode;
                if (key == Keys.Left || key == Keys.Right || key == Keys.Up || key == Keys.Down)
                {
                    return true;
                }
            }
            return base.IsInputKey(keyData);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (_isPositionUnlocked && e.Button == MouseButtons.Left)
            {
                _isDragging = true;
                Point cursor = Cursor.Position;
                _dragOffset = new Point(cursor.X - _currentX, cursor.Y - _currentY);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_isPositionUnlocked && _isDragging)
            {
                Point cursor = Cursor.Position;
                MoveWindowTo(cursor.X - _dragOffset.X, cursor.Y - _dragOffset.Y);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_isPositionUnlocked && _isDragging && e.Button == MouseButtons.Left)
            {
                _isDragging = false;
                SaveCurrentCustomPosition();
            }
        }

        protected override void OnMouseDoubleClick(MouseEventArgs e)
        {
            base.OnMouseDoubleClick(e);
            if (_isPositionUnlocked && e.Button == MouseButtons.Left)
            {
                SetPositionUnlocked(false);
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!_isPositionUnlocked)
            {
                return;
            }

            int step = e.Shift ? 10 : 1;
            if (e.KeyCode == Keys.Left)
            {
                MoveWindowTo(_currentX - step, _currentY);
                SaveCurrentCustomPosition();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Right)
            {
                MoveWindowTo(_currentX + step, _currentY);
                SaveCurrentCustomPosition();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Up)
            {
                MoveWindowTo(_currentX, _currentY - step);
                SaveCurrentCustomPosition();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Down)
            {
                MoveWindowTo(_currentX, _currentY + step);
                SaveCurrentCustomPosition();
                e.Handled = true;
            }
            else if (e.KeyCode == Keys.Enter || e.KeyCode == Keys.Escape)
            {
                SetPositionUnlocked(false);
                e.Handled = true;
            }
        }

        private List<HudSegment> BuildSegments(out string renderKey)
        {
            List<HudSegment> segments = new List<HudSegment>(4);
            int fps = Volatile.Read(ref _cachedFps);
            int gpu = Volatile.Read(ref _cachedGpuTemp);
            int cpu = Volatile.Read(ref _cachedCpuTemp);

            if (_settings.ShowFps)
            {
                segments.Add(new HudSegment("FPS", fps > 0 ? fps.ToString(CultureInfo.InvariantCulture) : "N/A"));
            }
            if (_settings.ShowGpuTemp)
            {
                segments.Add(new HudSegment("GPU", gpu >= 0 ? (gpu.ToString(CultureInfo.InvariantCulture) + " \u00B0C") : "N/A"));
            }
            if (_settings.ShowCpuTemp)
            {
                segments.Add(new HudSegment("CPU", cpu >= 0 ? (cpu.ToString(CultureInfo.InvariantCulture) + " \u00B0C") : "N/A"));
            }
            if (_settings.ShowTime)
            {
                string timeText = DateTime.Now.ToString(_settings.GetTimeFormat(), CultureInfo.CurrentCulture);
                segments.Add(new HudSegment(_settings.ShowTimeLabel ? "TIME" : null, timeText));
            }

            if (segments.Count == 0)
            {
                segments.Add(new HudSegment("TIME", DateTime.Now.ToString(_settings.GetTimeFormat(), CultureInfo.CurrentCulture)));
            }

            string[] keyParts = new string[segments.Count];
            for (int i = 0; i < segments.Count; i++)
            {
                keyParts[i] = (segments[i].Label ?? string.Empty) + ":" + segments[i].Value;
            }
            renderKey = string.Join("|", keyParts);
            return segments;
        }

        public void RenderOverlay(bool force)
        {
            if (!IsHandleCreated)
            {
                CreateHandle();
            }

            string renderKey;
            List<HudSegment> segments = BuildSegments(out renderKey);
            if (!force && string.Equals(renderKey, _lastRenderedKey, StringComparison.Ordinal))
            {
                return;
            }
            _lastRenderedKey = renderKey;

            float dpiScale = GetDpiScale();
            float fontPx = _settings.FontSize * (96f / 72f) * dpiScale;
            int padX = (int)Math.Round(10f * dpiScale);
            int padY = (int)Math.Round(5f * dpiScale);
            int radius = (int)Math.Round(5f * dpiScale);
            int margin = (int)Math.Round(_settings.Margin * dpiScale);
            int pipeWidth = Math.Max(1, (int)Math.Round(1f * dpiScale));
            int pipeHeight = Math.Max(8, (int)Math.Round(fontPx * 0.86f));
            int pipeGap = (int)Math.Round(12f * dpiScale);
            int labelGap = (int)Math.Round(7f * dpiScale);
            float shadowOffset = Math.Max(1f, (float)Math.Round(1f * dpiScale));

            double opacityFactor = _settings.OpacityPercent / 100.0;
            int pipeAlpha = (int)Math.Round(215.0 * opacityFactor);
            int labelAlpha = (int)Math.Round(235.0 * opacityFactor);
            int valueAlpha = (int)Math.Round(255.0 * opacityFactor);
            int shadowAlpha = (int)Math.Round(115.0 * opacityFactor);
            int bgAlpha = (int)Math.Round(205.0 * opacityFactor);
            int borderAlpha = (int)Math.Round(42.0 * opacityFactor);

            using (Font regularFont = CreateHudFont(_settings.FontName, fontPx, FontStyle.Regular))
            using (Font boldFont = CreateHudFont(_settings.FontName, fontPx, FontStyle.Bold))
            using (StringFormat sf = new StringFormat(StringFormat.GenericTypographic))
            {
                sf.FormatFlags |= StringFormatFlags.MeasureTrailingSpaces;

                SizeF[] labelSizes = new SizeF[segments.Count];
                SizeF[] valueSizes = new SizeF[segments.Count];
                float totalContentWidth = 0f;
                float maxContentHeight = (float)pipeHeight;

                using (Bitmap measureBmp = new Bitmap(1, 1, PixelFormat.Format32bppPArgb))
                using (Graphics mg = Graphics.FromImage(measureBmp))
                {
                    mg.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                    for (int i = 0; i < segments.Count; i++)
                    {
                        if (i > 0)
                        {
                            totalContentWidth += pipeGap + pipeWidth + pipeGap;
                        }

                        if (!string.IsNullOrEmpty(segments[i].Label))
                        {
                            labelSizes[i] = mg.MeasureString(segments[i].Label, regularFont, new PointF(0f, 0f), sf);
                            totalContentWidth += labelSizes[i].Width + labelGap;
                            if (labelSizes[i].Height > maxContentHeight) maxContentHeight = labelSizes[i].Height;
                        }

                        valueSizes[i] = mg.MeasureString(segments[i].Value, boldFont, new PointF(0f, 0f), sf);
                        totalContentWidth += valueSizes[i].Width;
                        if (valueSizes[i].Height > maxContentHeight) maxContentHeight = valueSizes[i].Height;
                    }
                }

                int width = Math.Max(48, (int)Math.Ceiling(totalContentWidth) + padX * 2);
                int height = Math.Max(22, (int)Math.Ceiling(maxContentHeight) + padY * 2);

                using (Bitmap bmp = new Bitmap(width, height, PixelFormat.Format32bppPArgb))
                {
                    using (Graphics g = Graphics.FromImage(bmp))
                    {
                        g.SmoothingMode = SmoothingMode.AntiAlias;
                        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
                        g.Clear(Color.Transparent);

                        if (_isPositionUnlocked)
                        {
                            RectangleF dragRect = new RectangleF(0.5f, 0.5f, width - 1f, height - 1f);
                            using (GraphicsPath path = CreateRoundedRectPath(dragRect, radius))
                            using (SolidBrush dragBg = new SolidBrush(Color.FromArgb(140, 20, 20, 22)))
                            using (Pen dragPen = new Pen(Color.FromArgb(235, 118, 185, 0), 1f))
                            {
                                g.FillPath(dragBg, path);
                                g.DrawPath(dragPen, path);
                            }
                        }
                        else if (_settings.ShowBackground)
                        {
                            RectangleF pillRect = new RectangleF(0.5f, 0.5f, width - 1f, height - 1f);
                            using (GraphicsPath path = CreateRoundedRectPath(pillRect, radius))
                            using (SolidBrush bgBrush = new SolidBrush(Color.FromArgb(bgAlpha, 18, 18, 20)))
                            using (Pen borderPen = new Pen(Color.FromArgb(borderAlpha, 255, 255, 255), 1f))
                            {
                                g.FillPath(bgBrush, path);
                                g.DrawPath(borderPen, path);
                            }
                        }

                        float curX = padX;
                        using (SolidBrush shadowBrush = new SolidBrush(Color.FromArgb(shadowAlpha, 0, 0, 0)))
                        using (SolidBrush pipeBrush = new SolidBrush(Color.FromArgb(pipeAlpha, 212, 212, 212)))
                        using (SolidBrush labelBrush = new SolidBrush(Color.FromArgb(labelAlpha, 224, 224, 224)))
                        using (SolidBrush valueBrush = new SolidBrush(Color.FromArgb(valueAlpha, 255, 255, 255)))
                        {
                            bool drawShadow = !_settings.ShowBackground || _isPositionUnlocked;
                            float ascRatio = boldFont.FontFamily.GetCellAscent(FontStyle.Bold) / (float)boldFont.FontFamily.GetEmHeight(FontStyle.Bold);
                            float capTopOffset = Math.Max(0f, fontPx * (ascRatio - 0.71f));

                            for (int i = 0; i < segments.Count; i++)
                            {
                                float valueY = (height - valueSizes[i].Height) * 0.5f;

                                if (i > 0)
                                {
                                    curX += pipeGap;
                                    float pipeY = (float)Math.Round(valueY + capTopOffset);
                                    if (drawShadow)
                                    {
                                        g.FillRectangle(shadowBrush, curX + shadowOffset, pipeY + shadowOffset, pipeWidth, pipeHeight);
                                    }
                                    g.FillRectangle(pipeBrush, curX, pipeY, pipeWidth, pipeHeight);
                                    curX += pipeWidth + pipeGap;
                                }

                                if (!string.IsNullOrEmpty(segments[i].Label))
                                {
                                    float labelY = (height - labelSizes[i].Height) * 0.5f;
                                    if (drawShadow)
                                    {
                                        g.DrawString(segments[i].Label, regularFont, shadowBrush, curX + shadowOffset, labelY + shadowOffset, sf);
                                    }
                                    g.DrawString(segments[i].Label, regularFont, labelBrush, curX, labelY, sf);
                                    curX += labelSizes[i].Width + labelGap;
                                }

                                if (drawShadow)
                                {
                                    g.DrawString(segments[i].Value, boldFont, shadowBrush, curX + shadowOffset, valueY + shadowOffset, sf);
                                }
                                g.DrawString(segments[i].Value, boldFont, valueBrush, curX, valueY, sf);
                                curX += valueSizes[i].Width;
                            }
                        }
                    }

                    if (_settings.UseCustomPosition)
                    {
                        _currentX = _settings.CustomX;
                        _currentY = _settings.CustomY;
                    }
                    else
                    {
                        Rectangle bounds = Screen.PrimaryScreen.Bounds;
                        switch (_settings.Corner)
                        {
                            case OverlayCorner.TopLeft:
                                _currentX = bounds.Left + margin;
                                _currentY = bounds.Top + margin;
                                break;
                            case OverlayCorner.TopCenter:
                                _currentX = bounds.Left + (bounds.Width - width) / 2;
                                _currentY = bounds.Top + margin;
                                break;
                            case OverlayCorner.TopRight:
                                _currentX = bounds.Right - width - margin;
                                _currentY = bounds.Top + margin;
                                break;
                            case OverlayCorner.BottomLeft:
                                _currentX = bounds.Left + margin;
                                _currentY = bounds.Bottom - height - margin;
                                break;
                            case OverlayCorner.BottomCenter:
                                _currentX = bounds.Left + (bounds.Width - width) / 2;
                                _currentY = bounds.Bottom - height - margin;
                                break;
                            case OverlayCorner.BottomRight:
                            default:
                                _currentX = bounds.Right - width - margin;
                                _currentY = bounds.Bottom - height - margin;
                                break;
                        }
                    }

                    ApplyLayeredBitmap(bmp, _currentX, _currentY);
                }
            }
        }

        private static Font CreateHudFont(string familyName, float sizePx, FontStyle style)
        {
            if (!string.IsNullOrWhiteSpace(familyName))
            {
                try
                {
                    Font f = new Font(familyName, sizePx, style, GraphicsUnit.Pixel);
                    if (string.Equals(f.FontFamily.Name, familyName, StringComparison.OrdinalIgnoreCase))
                    {
                        return f;
                    }
                    f.Dispose();
                }
                catch
                {
                }
            }
            return new Font("Segoe UI", sizePx, style, GraphicsUnit.Pixel);
        }

        private float GetDpiScale()
        {
            try
            {
                if (IsHandleCreated)
                {
                    uint dpi = NativeMethods.GetDpiForWindow(Handle);
                    if (dpi >= 96)
                    {
                        return dpi / 96f;
                    }
                }
            }
            catch
            {
            }

            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
            {
                return g.DpiX / 96f;
            }
        }

        private static GraphicsPath CreateRoundedRectPath(RectangleF rect, float radius)
        {
            GraphicsPath path = new GraphicsPath();
            float d = radius * 2f;
            if (d <= 0f)
            {
                path.AddRectangle(rect);
                return path;
            }
            if (d > rect.Width) d = rect.Width;
            if (d > rect.Height) d = rect.Height;

            path.AddArc(rect.X, rect.Y, d, d, 180f, 90f);
            path.AddArc(rect.Right - d, rect.Y, d, d, 270f, 90f);
            path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0f, 90f);
            path.AddArc(rect.X, rect.Bottom - d, d, d, 90f, 90f);
            path.CloseFigure();
            return path;
        }

        private void ApplyLayeredBitmap(Bitmap bitmap, int x, int y)
        {
            IntPtr screenDc = IntPtr.Zero;
            IntPtr memDc = IntPtr.Zero;
            IntPtr hBitmap = IntPtr.Zero;
            IntPtr oldBitmap = IntPtr.Zero;

            try
            {
                screenDc = NativeMethods.GetDC(IntPtr.Zero);
                memDc = NativeMethods.CreateCompatibleDC(screenDc);
                hBitmap = bitmap.GetHbitmap(Color.FromArgb(0));
                oldBitmap = NativeMethods.SelectObject(memDc, hBitmap);

                NativeMethods.POINT ptDst = new NativeMethods.POINT(x, y);
                NativeMethods.SIZE size = new NativeMethods.SIZE(bitmap.Width, bitmap.Height);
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
                if (memDc != IntPtr.Zero && oldBitmap != IntPtr.Zero)
                {
                    NativeMethods.SelectObject(memDc, oldBitmap);
                }
                if (hBitmap != IntPtr.Zero)
                {
                    NativeMethods.DeleteObject(hBitmap);
                }
                if (memDc != IntPtr.Zero)
                {
                    NativeMethods.DeleteDC(memDc);
                }
                if (screenDc != IntPtr.Zero)
                {
                    NativeMethods.ReleaseDC(IntPtr.Zero, screenDc);
                }
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == NativeMethods.WM_MOUSEACTIVATE && !_isPositionUnlocked)
            {
                m.Result = new IntPtr(NativeMethods.MA_NOACTIVATE);
                return;
            }

            if (m.Msg == NativeMethods.WM_DISPLAYCHANGE)
            {
                RenderOverlay(true);
            }

            base.WndProc(ref m);
        }
    }

    internal sealed class AegisApplicationContext : ApplicationContext
    {
        private const string StartupTaskName = "AegisOverlay";

        private AppSettings _settings;
        private readonly NvmlGpuProvider _gpuProvider;
        private readonly CpuTempProvider _cpuProvider;
        private readonly EtwFpsProvider _fpsProvider;
        private readonly OverlayForm _overlay;
        private readonly LockBadgeForm _lockBadge;
        private readonly InputLockController _lockController;
        private readonly NotifyIcon _trayIcon;

        private Icon _iconUnlocked;
        private Icon _iconLocked;

        private ToolStripMenuItem _movePositionItem;
        private ToolStripMenuItem _lockBothItem;
        private ToolStripMenuItem _lockKbItem;
        private ToolStripMenuItem _lockMsItem;
        private ToolStripMenuItem _unlockItem;
        private ToolStripMenuItem _freezeMouseItem;
        private ToolStripMenuItem _showLockBadgeItem;

        private ToolStripMenuItem _showFpsItem;
        private ToolStripMenuItem _showGpuItem;
        private ToolStripMenuItem _showCpuItem;
        private ToolStripMenuItem _showTimeItem;
        private ToolStripMenuItem _showTimeLabelItem;

        private ToolStripMenuItem _topLeftItem;
        private ToolStripMenuItem _topCenterItem;
        private ToolStripMenuItem _topRightItem;
        private ToolStripMenuItem _bottomLeftItem;
        private ToolStripMenuItem _bottomCenterItem;
        private ToolStripMenuItem _bottomRightItem;
        private ToolStripMenuItem _customPositionItem;

        private ToolStripMenuItem _showBackgroundItem;
        private ToolStripMenuItem _use24HourItem;
        private ToolStripMenuItem _showSecondsItem;

        private ToolStripMenuItem _fontBahnschriftItem;
        private ToolStripMenuItem _fontBahnschriftSemiCondItem;
        private ToolStripMenuItem _fontSegoeVarItem;
        private ToolStripMenuItem _fontSegoeUiItem;
        private ToolStripMenuItem _fontConsolasItem;

        private ToolStripMenuItem _size9Item;
        private ToolStripMenuItem _size10Item;
        private ToolStripMenuItem _size105Item;
        private ToolStripMenuItem _size11Item;
        private ToolStripMenuItem _size12Item;
        private ToolStripMenuItem _size14Item;

        private ToolStripMenuItem _opacity60Item;
        private ToolStripMenuItem _opacity75Item;
        private ToolStripMenuItem _opacity85Item;
        private ToolStripMenuItem _opacity100Item;

        private ToolStripMenuItem _startupItem;

        public AegisApplicationContext()
        {
            _settings = AppSettings.Load(AppSettings.DefaultPath);
            if (!File.Exists(AppSettings.DefaultPath))
            {
                _settings.Save(AppSettings.DefaultPath);
            }

            _gpuProvider = new NvmlGpuProvider();
            _cpuProvider = new CpuTempProvider();
            _fpsProvider = new EtwFpsProvider();

            _overlay = new OverlayForm(_settings, _gpuProvider, _cpuProvider, _fpsProvider, true);
            _lockBadge = new LockBadgeForm();

            SynchronizationContext uiContext = SynchronizationContext.Current;
            _lockController = new InputLockController(
                _settings,
                uiContext,
                delegate { _overlay.ToggleOverlay(); },
                delegate { _overlay.TogglePositionUnlocked(); },
                true);

            _overlay.PositionChanged += delegate
            {
                _settings.Save(AppSettings.DefaultPath);
                SyncMenuChecks();
            };
            _overlay.UnlockStateChanged += delegate
            {
                SyncMenuChecks();
            };
            _lockController.LockStateChanged += delegate
            {
                UpdateLockUi();
            };

            _iconUnlocked = CreateHudTrayIcon();
            _iconLocked = CreateLockedTrayIcon();

            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "Aegis Overlay (Alt+R)";
            _trayIcon.Icon = _iconUnlocked;
            _trayIcon.ContextMenuStrip = BuildContextMenu();
            _trayIcon.DoubleClick += delegate { _overlay.ToggleOverlay(); };
            _trayIcon.Visible = true;

            AppDomain.CurrentDomain.UnhandledException += delegate
            {
                try { _lockController.Dispose(); } catch { }
            };
            Application.ApplicationExit += delegate
            {
                try { _lockController.Dispose(); } catch { }
            };

            UpdateLockUi();
            _overlay.ShowOverlay();

            if (!_lockController.HasKeyboardHook)
            {
                MessageBox.Show("Could not install keyboard hook. Hotkeys will not work.", "Aegis Overlay", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            if (_settings.Errors.Count > 0)
            {
                MessageBox.Show(string.Join("\n", _settings.Errors.ToArray()), "Aegis Overlay settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
        }

        public static Icon CreateHudTrayIcon()
        {
            IntPtr hIcon = IntPtr.Zero;
            using (Bitmap bmp = new Bitmap(16, 16, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    using (SolidBrush bg = new SolidBrush(Color.FromArgb(245, 20, 22, 26)))
                    using (Pen ring = new Pen(Color.FromArgb(255, 118, 185, 0), 1.5f))
                    using (Pen hand = new Pen(Color.White, 1.4f))
                    {
                        g.FillEllipse(bg, 1f, 1f, 14f, 14f);
                        g.DrawEllipse(ring, 1f, 1f, 14f, 14f);
                        hand.StartCap = LineCap.Round;
                        hand.EndCap = LineCap.Round;
                        g.DrawLine(hand, 8f, 8f, 8f, 4f);
                        g.DrawLine(hand, 8f, 8f, 11f, 9f);
                    }
                }

                hIcon = bmp.GetHicon();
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

        public static Icon CreateLockedTrayIcon()
        {
            IntPtr hIcon = IntPtr.Zero;
            using (Bitmap bmp = new Bitmap(16, 16, PixelFormat.Format32bppArgb))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    Color red = Color.FromArgb(255, 210, 40, 40);
                    using (Pen shackle = new Pen(red, 2f))
                    using (SolidBrush body = new SolidBrush(red))
                    using (SolidBrush hole = new SolidBrush(Color.White))
                    {
                        g.DrawArc(shackle, 4f, 1f, 8f, 9f, 180f, 180f);
                        g.FillRectangle(body, 2f, 7f, 12f, 8f);
                        g.FillEllipse(hole, 6.5f, 9.5f, 3f, 3f);
                    }
                }

                hIcon = bmp.GetHicon();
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

        private ContextMenuStrip BuildContextMenu()
        {
            ContextMenuStrip menu = new ContextMenuStrip();

            ToolStripMenuItem toggleItem = new ToolStripMenuItem("Show / Hide Overlay (Alt+R)");
            toggleItem.Click += delegate { _overlay.ToggleOverlay(); };
            menu.Items.Add(toggleItem);

            _movePositionItem = new ToolStripMenuItem("Move / Drag Overlay (Alt+Shift+R)");
            _movePositionItem.Click += delegate
            {
                _overlay.SetPositionUnlocked(!_overlay.IsPositionUnlocked);
            };
            menu.Items.Add(_movePositionItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem lockMenu = new ToolStripMenuItem("Input Lock");
            _lockBothItem = new ToolStripMenuItem("Lock Keyboard + Mouse");
            _lockBothItem.Click += delegate { _lockController.SetLock(true, true); };
            _lockKbItem = new ToolStripMenuItem("Lock Keyboard Only");
            _lockKbItem.Click += delegate { _lockController.SetLock(true, false); };
            _lockMsItem = new ToolStripMenuItem("Lock Mouse Only");
            _lockMsItem.Click += delegate { _lockController.SetLock(false, true); };
            _unlockItem = new ToolStripMenuItem("Unlock");
            _unlockItem.Click += delegate { _lockController.SetLock(false, false); };

            _freezeMouseItem = new ToolStripMenuItem("Freeze Mouse Movement");
            _freezeMouseItem.Click += delegate
            {
                _settings.FreezeMouseMovement = !_settings.FreezeMouseMovement;
                SaveAndRefresh();
            };
            _showLockBadgeItem = new ToolStripMenuItem("Show Lock Badge");
            _showLockBadgeItem.Click += delegate
            {
                _settings.ShowLockBadge = !_settings.ShowLockBadge;
                SaveAndRefresh();
                UpdateLockUi();
            };
            lockMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _lockBothItem, _lockKbItem, _lockMsItem, _unlockItem,
                new ToolStripSeparator(),
                _freezeMouseItem, _showLockBadgeItem
            });
            menu.Items.Add(lockMenu);

            ToolStripMenuItem metricsMenu = new ToolStripMenuItem("Metrics");
            _showFpsItem = new ToolStripMenuItem("Show FPS");
            _showFpsItem.Click += delegate { _settings.ShowFps = !_settings.ShowFps; SaveAndRefresh(); };
            _showGpuItem = new ToolStripMenuItem("Show GPU Temp");
            _showGpuItem.Click += delegate { _settings.ShowGpuTemp = !_settings.ShowGpuTemp; SaveAndRefresh(); };
            _showCpuItem = new ToolStripMenuItem("Show CPU Temp");
            _showCpuItem.Click += delegate { _settings.ShowCpuTemp = !_settings.ShowCpuTemp; SaveAndRefresh(); };
            _showTimeItem = new ToolStripMenuItem("Show Time");
            _showTimeItem.Click += delegate { _settings.ShowTime = !_settings.ShowTime; SaveAndRefresh(); };
            _showTimeLabelItem = new ToolStripMenuItem("Show \"TIME\" Label");
            _showTimeLabelItem.Click += delegate { _settings.ShowTimeLabel = !_settings.ShowTimeLabel; SaveAndRefresh(); };
            metricsMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _showFpsItem, _showGpuItem, _showCpuItem, _showTimeItem, new ToolStripSeparator(), _showTimeLabelItem
            });
            menu.Items.Add(metricsMenu);

            ToolStripMenuItem posMenu = new ToolStripMenuItem("Position");
            _topLeftItem = CreatePositionItem("Top-Left", OverlayCorner.TopLeft);
            _topCenterItem = CreatePositionItem("Top-Center", OverlayCorner.TopCenter);
            _topRightItem = CreatePositionItem("Top-Right", OverlayCorner.TopRight);
            _bottomLeftItem = CreatePositionItem("Bottom-Left", OverlayCorner.BottomLeft);
            _bottomCenterItem = CreatePositionItem("Bottom-Center", OverlayCorner.BottomCenter);
            _bottomRightItem = CreatePositionItem("Bottom-Right", OverlayCorner.BottomRight);
            _customPositionItem = new ToolStripMenuItem("Custom (Dragged)");
            _customPositionItem.Enabled = false;
            posMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _topLeftItem, _topCenterItem, _topRightItem,
                _bottomLeftItem, _bottomCenterItem, _bottomRightItem,
                new ToolStripSeparator(),
                _customPositionItem
            });
            menu.Items.Add(posMenu);

            ToolStripMenuItem styleMenu = new ToolStripMenuItem("Style");
            _showBackgroundItem = new ToolStripMenuItem("Dark Background Box");
            _showBackgroundItem.Click += delegate { _settings.ShowBackground = !_settings.ShowBackground; SaveAndRefresh(); };
            _use24HourItem = new ToolStripMenuItem("24-Hour Clock");
            _use24HourItem.Click += delegate { _settings.Use24Hour = !_settings.Use24Hour; SaveAndRefresh(); };
            _showSecondsItem = new ToolStripMenuItem("Show Seconds");
            _showSecondsItem.Click += delegate { _settings.ShowSeconds = !_settings.ShowSeconds; SaveAndRefresh(); };
            styleMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _showBackgroundItem, new ToolStripSeparator(), _use24HourItem, _showSecondsItem
            });
            menu.Items.Add(styleMenu);

            ToolStripMenuItem fontMenu = new ToolStripMenuItem("Font");
            _fontBahnschriftItem = CreateFontItem("Bahnschrift (NVIDIA DIN Match)", "Bahnschrift");
            _fontBahnschriftSemiCondItem = CreateFontItem("Bahnschrift SemiCondensed", "Bahnschrift SemiCondensed");
            _fontSegoeVarItem = CreateFontItem("Segoe UI Variable Display", "Segoe UI Variable Display");
            _fontSegoeUiItem = CreateFontItem("Segoe UI", "Segoe UI");
            _fontConsolasItem = CreateFontItem("Consolas", "Consolas");
            fontMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _fontBahnschriftItem, _fontBahnschriftSemiCondItem, _fontSegoeVarItem, _fontSegoeUiItem, _fontConsolasItem
            });
            menu.Items.Add(fontMenu);

            ToolStripMenuItem sizeMenu = new ToolStripMenuItem("Size");
            _size9Item = CreateSizeItem("9 pt", 9f);
            _size10Item = CreateSizeItem("10 pt", 10f);
            _size105Item = CreateSizeItem("10.5 pt (Default)", 10.5f);
            _size11Item = CreateSizeItem("11 pt", 11f);
            _size12Item = CreateSizeItem("12 pt", 12f);
            _size14Item = CreateSizeItem("14 pt", 14f);
            sizeMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _size9Item, _size10Item, _size105Item, _size11Item, _size12Item, _size14Item
            });
            menu.Items.Add(sizeMenu);

            ToolStripMenuItem opacityMenu = new ToolStripMenuItem("Opacity");
            _opacity60Item = CreateOpacityItem("60%", 60);
            _opacity75Item = CreateOpacityItem("75%", 75);
            _opacity85Item = CreateOpacityItem("85%", 85);
            _opacity100Item = CreateOpacityItem("100%", 100);
            opacityMenu.DropDownItems.AddRange(new ToolStripItem[]
            {
                _opacity60Item, _opacity75Item, _opacity85Item, _opacity100Item
            });
            menu.Items.Add(opacityMenu);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem editIniItem = new ToolStripMenuItem("Edit settings.ini...");
            editIniItem.Click += delegate
            {
                if (!File.Exists(AppSettings.DefaultPath))
                {
                    _settings.Save(AppSettings.DefaultPath);
                }
                Process.Start("notepad.exe", "\"" + AppSettings.DefaultPath + "\"");
            };
            menu.Items.Add(editIniItem);

            ToolStripMenuItem reloadIniItem = new ToolStripMenuItem("Reload settings");
            reloadIniItem.Click += delegate { ReloadSettings(true); };
            menu.Items.Add(reloadIniItem);

            _startupItem = new ToolStripMenuItem("Start with Windows (No UAC Prompt)");
            _startupItem.Click += delegate
            {
                ToggleStartupTask();
                SyncMenuChecks();
            };
            menu.Items.Add(_startupItem);

            menu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem aboutItem = new ToolStripMenuItem("About Aegis Overlay");
            aboutItem.Click += delegate { ShowAboutDialog(); };
            menu.Items.Add(aboutItem);

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit");
            exitItem.Click += delegate { ExitThread(); };
            menu.Items.Add(exitItem);

            menu.Opening += delegate { SyncMenuChecks(); };
            SyncMenuChecks();
            return menu;
        }

        private void ShowAboutDialog()
        {
            string msg =
                "Aegis Overlay v1.0.0\n" +
                "Author: Nestor\n\n" +
                "Performance Overlay, Clock & Input Locker\n\n" +
                "Hotkeys:\n" +
                "  Alt + R                 Show / Hide Overlay\n" +
                "  Alt + Shift + R         Move / Drag Overlay\n" +
                "  " + (_settings.LockBoth != null ? _settings.LockBoth.Text : "Ctrl+Alt+1") + "         Lock Keyboard + Mouse\n" +
                "  " + (_settings.LockKeyboard != null ? _settings.LockKeyboard.Text : "Ctrl+Alt+2") + "         Lock Keyboard Only\n" +
                "  " + (_settings.LockMouse != null ? _settings.LockMouse.Text : "Ctrl+Alt+3") + "         Lock Mouse Only\n" +
                "  " + (_settings.Unlock != null ? _settings.Unlock.Text : "Ctrl+Alt+U") + "         Unlock All";

            MessageBox.Show(msg, "About Aegis Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private void ReloadSettings(bool notify)
        {
            _settings = AppSettings.Load(AppSettings.DefaultPath);
            _overlay.UpdateSettings(_settings);
            _lockController.UpdateSettings(_settings);
            UpdateLockUi();
            SyncMenuChecks();

            if (_settings.Errors.Count > 0)
            {
                MessageBox.Show(string.Join("\n", _settings.Errors.ToArray()), "Aegis Overlay settings", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            }
            else if (notify)
            {
                _trayIcon.ShowBalloonTip(2000, "Aegis Overlay", "Settings reloaded.", ToolTipIcon.Info);
            }
        }

        private void UpdateLockUi()
        {
            bool any = _lockController.IsAnyLocked;
            _trayIcon.Icon = any ? _iconLocked : _iconUnlocked;
            _trayIcon.Text = any ? "Aegis Overlay - Input Locked" : "Aegis Overlay (Alt+R)";

            if (any && _settings.ShowLockBadge)
            {
                _lockBadge.ShowBadge();
            }
            else if (_lockBadge.Visible)
            {
                _lockBadge.Hide();
            }

            SyncMenuChecks();
        }

        private ToolStripMenuItem CreatePositionItem(string label, OverlayCorner corner)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate
            {
                _settings.UseCustomPosition = false;
                _settings.Corner = corner;
                SaveAndRefresh();
            };
            return item;
        }

        private ToolStripMenuItem CreateFontItem(string label, string fontName)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate
            {
                _settings.FontName = fontName;
                SaveAndRefresh();
            };
            return item;
        }

        private ToolStripMenuItem CreateSizeItem(string label, float fontSize)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate
            {
                _settings.FontSize = fontSize;
                SaveAndRefresh();
            };
            return item;
        }

        private ToolStripMenuItem CreateOpacityItem(string label, int opacityPercent)
        {
            ToolStripMenuItem item = new ToolStripMenuItem(label);
            item.Click += delegate
            {
                _settings.OpacityPercent = opacityPercent;
                SaveAndRefresh();
            };
            return item;
        }

        private void SaveAndRefresh()
        {
            _settings.Save(AppSettings.DefaultPath);
            _overlay.RefreshAppearance();
            SyncMenuChecks();
        }

        private void SyncMenuChecks()
        {
            _movePositionItem.Checked = _overlay.IsPositionUnlocked;

            _lockBothItem.Text = "Lock Keyboard + Mouse (" + (_settings.LockBoth != null ? _settings.LockBoth.Text : "Ctrl+Alt+1") + ")";
            _lockKbItem.Text = "Lock Keyboard Only (" + (_settings.LockKeyboard != null ? _settings.LockKeyboard.Text : "Ctrl+Alt+2") + ")";
            _lockMsItem.Text = "Lock Mouse Only (" + (_settings.LockMouse != null ? _settings.LockMouse.Text : "Ctrl+Alt+3") + ")";
            _unlockItem.Text = "Unlock (" + (_settings.Unlock != null ? _settings.Unlock.Text : "Ctrl+Alt+U") + ")";

            _lockBothItem.Checked = _lockController.IsKeyboardLocked && _lockController.IsMouseLocked;
            _lockKbItem.Checked = _lockController.IsKeyboardLocked && !_lockController.IsMouseLocked;
            _lockMsItem.Checked = !_lockController.IsKeyboardLocked && _lockController.IsMouseLocked;
            _unlockItem.Enabled = _lockController.IsAnyLocked;
            _freezeMouseItem.Checked = _settings.FreezeMouseMovement;
            _showLockBadgeItem.Checked = _settings.ShowLockBadge;

            _showFpsItem.Checked = _settings.ShowFps;
            _showGpuItem.Checked = _settings.ShowGpuTemp;
            _showCpuItem.Checked = _settings.ShowCpuTemp;
            _showTimeItem.Checked = _settings.ShowTime;
            _showTimeLabelItem.Checked = _settings.ShowTimeLabel;

            bool custom = _settings.UseCustomPosition;
            _topLeftItem.Checked = !custom && _settings.Corner == OverlayCorner.TopLeft;
            _topCenterItem.Checked = !custom && _settings.Corner == OverlayCorner.TopCenter;
            _topRightItem.Checked = !custom && _settings.Corner == OverlayCorner.TopRight;
            _bottomLeftItem.Checked = !custom && _settings.Corner == OverlayCorner.BottomLeft;
            _bottomCenterItem.Checked = !custom && _settings.Corner == OverlayCorner.BottomCenter;
            _bottomRightItem.Checked = !custom && _settings.Corner == OverlayCorner.BottomRight;
            _customPositionItem.Checked = custom;

            _showBackgroundItem.Checked = _settings.ShowBackground;
            _use24HourItem.Checked = _settings.Use24Hour;
            _showSecondsItem.Checked = _settings.ShowSeconds;

            string activeFont = _settings.FontName ?? "Bahnschrift";
            _fontBahnschriftItem.Checked = string.Equals(activeFont, "Bahnschrift", StringComparison.OrdinalIgnoreCase);
            _fontBahnschriftSemiCondItem.Checked = string.Equals(activeFont, "Bahnschrift SemiCondensed", StringComparison.OrdinalIgnoreCase);
            _fontSegoeVarItem.Checked = string.Equals(activeFont, "Segoe UI Variable Display", StringComparison.OrdinalIgnoreCase);
            _fontSegoeUiItem.Checked = string.Equals(activeFont, "Segoe UI", StringComparison.OrdinalIgnoreCase);
            _fontConsolasItem.Checked = string.Equals(activeFont, "Consolas", StringComparison.OrdinalIgnoreCase);

            _size9Item.Checked = Math.Abs(_settings.FontSize - 9f) < 0.05f;
            _size10Item.Checked = Math.Abs(_settings.FontSize - 10f) < 0.05f;
            _size105Item.Checked = Math.Abs(_settings.FontSize - 10.5f) < 0.05f;
            _size11Item.Checked = Math.Abs(_settings.FontSize - 11f) < 0.05f;
            _size12Item.Checked = Math.Abs(_settings.FontSize - 12f) < 0.05f;
            _size14Item.Checked = Math.Abs(_settings.FontSize - 14f) < 0.05f;

            _opacity60Item.Checked = _settings.OpacityPercent == 60;
            _opacity75Item.Checked = _settings.OpacityPercent == 75;
            _opacity85Item.Checked = _settings.OpacityPercent == 85;
            _opacity100Item.Checked = _settings.OpacityPercent == 100;

            _startupItem.Checked = IsStartupTaskEnabled();
        }

        private static bool RunSchtasks(string arguments)
        {
            try
            {
                ProcessStartInfo psi = new ProcessStartInfo("schtasks.exe", arguments);
                psi.CreateNoWindow = true;
                psi.UseShellExecute = false;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (Process p = Process.Start(psi))
                {
                    p.WaitForExit(5000);
                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        private static bool IsStartupTaskEnabled()
        {
            return RunSchtasks("/query /tn \"" + StartupTaskName + "\"");
        }

        private static void ToggleStartupTask()
        {
            if (IsStartupTaskEnabled())
            {
                RunSchtasks("/delete /tn \"" + StartupTaskName + "\" /f");
            }
            else
            {
                string exeQuoted = "\\\"" + Application.ExecutablePath + "\\\"";
                RunSchtasks("/create /tn \"" + StartupTaskName + "\" /tr \"" + exeQuoted + "\" /sc onlogon /rl highest /f");
            }
        }

        protected override void ExitThreadCore()
        {
            if (_lockController != null)
            {
                _lockController.Dispose();
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
            }
            if (_iconUnlocked != null)
            {
                _iconUnlocked.Dispose();
                _iconUnlocked = null;
            }
            if (_iconLocked != null)
            {
                _iconLocked.Dispose();
                _iconLocked = null;
            }
            if (_lockBadge != null && !_lockBadge.IsDisposed)
            {
                _lockBadge.Close();
                _lockBadge.Dispose();
            }
            if (_overlay != null && !_overlay.IsDisposed)
            {
                _overlay.Close();
                _overlay.Dispose();
            }
            if (_fpsProvider != null)
            {
                _fpsProvider.Dispose();
            }
            if (_cpuProvider != null)
            {
                _cpuProvider.Dispose();
            }
            if (_gpuProvider != null)
            {
                _gpuProvider.Dispose();
            }
            base.ExitThreadCore();
        }
    }

    internal static class Program
    {
        [STAThread]
        private static int Main(string[] args)
        {
            EnablePerMonitorDpiAwareness();

            if (args != null && args.Length > 0)
            {
                if (string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
                {
                    return RunSelfTest();
                }
                if (string.Equals(args[0], "--probe-sensors", StringComparison.OrdinalIgnoreCase))
                {
                    return RunProbeSensors();
                }
            }

            bool createdNew;
            using (Mutex mutex = new Mutex(true, @"Local\AegisOverlay_SingleInstance", out createdNew))
            {
                if (!createdNew)
                {
                    MessageBox.Show("Aegis Overlay is already running (check the system tray).", "Aegis Overlay", MessageBoxButtons.OK, MessageBoxIcon.Information);
                    return 0;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                using (AegisApplicationContext context = new AegisApplicationContext())
                {
                    Application.Run(context);
                }
            }

            return 0;
        }

        private static void EnablePerMonitorDpiAwareness()
        {
            try
            {
                if (NativeMethods.SetProcessDpiAwarenessContext(new IntPtr(-4)))
                {
                    return;
                }
            }
            catch (EntryPointNotFoundException)
            {
            }
            catch (DllNotFoundException)
            {
            }

            try
            {
                NativeMethods.SetProcessDPIAware();
            }
            catch
            {
            }
        }

        private static int RunProbeSensors()
        {
            using (NvmlGpuProvider gpu = new NvmlGpuProvider())
            using (CpuTempProvider cpu = new CpuTempProvider())
            using (EtwFpsProvider fps = new EtwFpsProvider())
            {
                int? gpuVal = gpu.ReadGpuTempC();
                int? cpuVal = cpu.ReadCpuTempC();
                Console.WriteLine("Elevated=" + EtwFpsProvider.IsElevated());
                Console.WriteLine("GpuTemp=" + (gpuVal.HasValue ? gpuVal.Value.ToString(CultureInfo.InvariantCulture) : "N/A"));
                Console.WriteLine("CpuTemp=" + (cpuVal.HasValue ? cpuVal.Value.ToString(CultureInfo.InvariantCulture) : "N/A") + " Source=" + cpu.ActiveSourceName);
                Console.WriteLine("EtwActive=" + fps.IsActive);
            }
            return 0;
        }

        private static int RunSelfTest()
        {
            string tempSettingsPath = Path.Combine(
                Path.GetTempPath(),
                "AegisOverlay_selftest_" + Guid.NewGuid().ToString("N") + ".ini");

            try
            {
                if (!EtwNative.VerifyStructSizes())
                {
                    Console.Error.WriteLine(string.Format(
                        CultureInfo.InvariantCulture,
                        "ETW struct size mismatch: Props={0} Logfile={1} Header={2} Record={3}",
                        Marshal.SizeOf(typeof(EtwNative.EVENT_TRACE_PROPERTIES)),
                        Marshal.SizeOf(typeof(EtwNative.EVENT_TRACE_LOGFILEW)),
                        Marshal.SizeOf(typeof(EtwNative.EVENT_HEADER)),
                        Marshal.SizeOf(typeof(EtwNative.EVENT_RECORD))));
                    return 2;
                }

                Hotkey hk = Hotkey.Parse("Ctrl+Alt+1");
                if (hk == null || !hk.Matches((int)Keys.D1, true, true, false, false) || hk.Matches((int)Keys.D1, false, true, false, false))
                {
                    Console.Error.WriteLine("Hotkey test failed.");
                    return 3;
                }

                AppSettings original = new AppSettings();
                original.Corner = OverlayCorner.BottomRight;
                original.UseCustomPosition = true;
                original.CustomX = 500;
                original.CustomY = 20;
                original.ShowFps = false;
                original.ShowGpuTemp = true;
                original.ShowCpuTemp = false;
                original.ShowTime = true;
                original.ShowTimeLabel = false;
                original.ShowBackground = true;
                original.Use24Hour = true;
                original.ShowSeconds = true;
                original.FontName = "Bahnschrift SemiCondensed";
                original.FontSize = 11f;
                original.OpacityPercent = 85;
                original.Margin = 16;
                original.LockBoth = Hotkey.Parse("Ctrl+Alt+9");
                original.AutoUnlockMinutes = 5;
                original.FreezeMouseMovement = false;
                original.ShowLockBadge = false;
                original.Save(tempSettingsPath);

                AppSettings loaded = AppSettings.Load(tempSettingsPath);
                if (loaded.Corner != original.Corner
                    || loaded.UseCustomPosition != original.UseCustomPosition
                    || loaded.CustomX != original.CustomX
                    || loaded.CustomY != original.CustomY
                    || loaded.ShowFps != original.ShowFps
                    || loaded.ShowGpuTemp != original.ShowGpuTemp
                    || loaded.ShowCpuTemp != original.ShowCpuTemp
                    || loaded.ShowTime != original.ShowTime
                    || loaded.ShowTimeLabel != original.ShowTimeLabel
                    || loaded.ShowBackground != original.ShowBackground
                    || loaded.Use24Hour != original.Use24Hour
                    || loaded.ShowSeconds != original.ShowSeconds
                    || !string.Equals(loaded.FontName, original.FontName, StringComparison.Ordinal)
                    || Math.Abs(loaded.FontSize - original.FontSize) > 0.001f
                    || loaded.OpacityPercent != original.OpacityPercent
                    || loaded.Margin != original.Margin
                    || loaded.LockBoth == null || !loaded.LockBoth.Matches((int)Keys.D9, true, true, false, false)
                    || loaded.AutoUnlockMinutes != original.AutoUnlockMinutes
                    || loaded.FreezeMouseMovement != original.FreezeMouseMovement
                    || loaded.ShowLockBadge != original.ShowLockBadge)
                {
                    Console.Error.WriteLine("AppSettings round-trip failed.");
                    return 4;
                }

                using (NvmlGpuProvider gpu = new NvmlGpuProvider())
                using (CpuTempProvider cpu = new CpuTempProvider())
                using (EtwFpsProvider fps = new EtwFpsProvider())
                {
                    int? gpuTemp = gpu.ReadGpuTempC();
                    if (!gpuTemp.HasValue || gpuTemp.Value < 10 || gpuTemp.Value > 115)
                    {
                        Console.Error.WriteLine("NVML GPU temp check failed: " + (gpuTemp.HasValue ? gpuTemp.Value.ToString() : "null"));
                        return 5;
                    }

                    gpu.Release();
                    int? gpuTemp2 = gpu.ReadGpuTempC();
                    if (!gpuTemp2.HasValue || gpuTemp2.Value < 10 || gpuTemp2.Value > 115)
                    {
                        Console.Error.WriteLine("NVML GPU re-init check failed: " + (gpuTemp2.HasValue ? gpuTemp2.Value.ToString() : "null"));
                        return 6;
                    }

                    cpu.ReadCpuTempC();
                    fps.GetForegroundFps();

                    using (Icon unlockedIcon = AegisApplicationContext.CreateHudTrayIcon())
                    using (Icon lockedIcon = AegisApplicationContext.CreateLockedTrayIcon())
                    {
                        if (unlockedIcon == null || unlockedIcon.Width != 16 || lockedIcon == null || lockedIcon.Width != 16)
                        {
                            return 7;
                        }
                    }

                    using (InputLockController lockController = new InputLockController(new AppSettings(), null, null, null, false))
                    using (LockBadgeForm badge = new LockBadgeForm())
                    using (OverlayForm form = new OverlayForm(loaded, gpu, cpu, fps, false))
                    {
                        // Verify keyboard lock + Ctrl+Alt+U unlock + toggle unlock using simulated hook events
                        if (lockController.HandleKeyboardEvent(0xA2, 0, true, false)) return 8; // LCtrl down (not locked)
                        if (lockController.HandleKeyboardEvent(0xA4, 0, true, false)) return 8; // LAlt down (not locked)
                        if (!lockController.HandleKeyboardEvent((int)Keys.D1, 0, true, false)) return 8; // Ctrl+Alt+1 -> lock
                        if (!lockController.IsKeyboardLocked) return 8;
                        if (!lockController.HandleKeyboardEvent((int)Keys.D1, 0, false, true)) return 8; // D1 up swallowed
                        if (lockController.HandleKeyboardEvent(0xA4, 0, false, true)) return 8; // LAlt up
                        if (lockController.HandleKeyboardEvent(0xA2, 0, false, true)) return 8; // LCtrl up

                        if (!lockController.HandleKeyboardEvent((int)Keys.A, 0, true, false)) return 9; // 'A' swallowed while locked
                        if (!lockController.HandleKeyboardEvent((int)Keys.A, 0, false, true)) return 9;

                        if (!lockController.HandleKeyboardEvent(0xA2, 0, true, false)) return 10; // LCtrl down swallowed while locked
                        if (!lockController.HandleKeyboardEvent(0xA4, 0, true, false)) return 10; // LAlt down swallowed while locked
                        if (!lockController.HandleKeyboardEvent((int)Keys.U, 0, true, false)) return 10; // Ctrl+Alt+U -> unlock!
                        if (lockController.IsKeyboardLocked) return 10;
                        if (!lockController.HandleKeyboardEvent((int)Keys.U, 0, false, true)) return 10;
                        if (!lockController.HandleKeyboardEvent(0xA4, 0, false, true)) return 10;
                        if (!lockController.HandleKeyboardEvent(0xA2, 0, false, true)) return 10;

                        // Re-lock with Ctrl+Alt+2 and unlock by re-pressing Ctrl+Alt+2
                        lockController.HandleKeyboardEvent(0xA2, 0, true, false);
                        lockController.HandleKeyboardEvent(0xA4, 0, true, false);
                        lockController.HandleKeyboardEvent((int)Keys.D2, 0, true, false);
                        lockController.HandleKeyboardEvent((int)Keys.D2, 0, false, true);
                        lockController.HandleKeyboardEvent(0xA4, 0, false, true);
                        lockController.HandleKeyboardEvent(0xA2, 0, false, true);
                        if (!lockController.IsKeyboardLocked) return 11;

                        lockController.HandleKeyboardEvent(0xA2, 0, true, false);
                        lockController.HandleKeyboardEvent(0xA4, 0, true, false);
                        lockController.HandleKeyboardEvent((int)Keys.D2, 0, true, false);
                        lockController.HandleKeyboardEvent((int)Keys.D2, 0, false, true);
                        lockController.HandleKeyboardEvent(0xA4, 0, false, true);
                        lockController.HandleKeyboardEvent(0xA2, 0, false, true);
                        if (lockController.IsKeyboardLocked) return 11;

                        form.RenderOverlay(true);

                        loaded.UseCustomPosition = false;
                        loaded.Corner = OverlayCorner.TopCenter;
                        loaded.ShowFps = true;
                        loaded.ShowGpuTemp = true;
                        loaded.ShowCpuTemp = true;
                        loaded.ShowTime = true;
                        loaded.ShowTimeLabel = true;
                        loaded.ShowBackground = false;
                        loaded.FontName = "Bahnschrift";
                        loaded.FontSize = 10.5f;
                        loaded.Use24Hour = false;
                        loaded.ShowSeconds = false;
                        form.RenderOverlay(true);

                        form.SetPositionUnlocked(true);
                        form.SetPositionUnlocked(false);

                        badge.CreateControl();
                    }
                }

                Console.WriteLine("SELF_TEST_OK");
                return 0;
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex.ToString());
                return 1;
            }
            finally
            {
                try
                {
                    if (File.Exists(tempSettingsPath))
                    {
                        File.Delete(tempSettingsPath);
                    }
                }
                catch
                {
                }
            }
        }
    }
}
