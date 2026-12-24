// ZenWrite Quick Assist — Native Windows Global Quick-Typing AI Assistant
// Works inside Antigravity's typing field, WhatsApp Desktop, Outlook, Slack, Word, Chrome & everywhere on Windows.
// Targets built-in .NET Framework 4.8 (C# 5.0 syntax, zero external dependencies).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows;
using UIA = System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Microsoft.Win32;
using WinForms = System.Windows.Forms;

[assembly: System.Reflection.AssemblyVersion("2.8.12.0")]
[assembly: System.Reflection.AssemblyFileVersion("2.8.12.0")]
[assembly: System.Reflection.AssemblyProduct("ZenWrite Quick Assist")]

namespace ZenWriteQuickAssist
{
    // =========================================================================
    // 1. WIN32 NATIVE INTEROP (Global Hotkey, Window Detection, SendInput, DPI)
    // =========================================================================
    internal static class Native
    {
        public const int WM_HOTKEY = 0x0312;
        public const uint MOD_ALT = 0x0001;
        public const uint MOD_CONTROL = 0x0002;
        public const uint MOD_SHIFT = 0x0004;
        public const uint MOD_NOREPEAT = 0x4000;

        public const ushort VK_LBUTTON = 0x01;
        public const ushort VK_CONTROL = 0x11;
        public const ushort VK_LCONTROL = 0xA2;
        public const ushort VK_RCONTROL = 0xA3;
        public const ushort VK_MENU = 0x12;
        public const ushort VK_LMENU = 0xA4;
        public const ushort VK_RMENU = 0xA5;
        public const ushort VK_SHIFT = 0x10;
        public const ushort VK_LSHIFT = 0xA0;
        public const ushort VK_RSHIFT = 0xA1;
        public const ushort VK_RIGHT = 0x27;
        public const ushort VK_A = 0x41;
        public const ushort VK_C = 0x43;
        public const ushort VK_V = 0x56;

        public const uint INPUT_KEYBOARD = 1;
        public const uint KEYEVENTF_KEYUP = 0x0002;
        public const uint WM_GETOBJECT = 0x003D;
        public const int OBJID_CLIENT = -4;
        public const int UiaRootObjectId = -25;
        public const uint SMTO_ABORTIFHUNG = 0x0002;
        public const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        public const uint PW_RENDERFULLCONTENT = 2;
        public static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = new IntPtr(-4);
        public static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        public const uint SWP_NOSIZE = 0x0001;
        public const uint SWP_NOACTIVATE = 0x0010;
        public const uint MONITOR_DEFAULTTONEAREST = 2;

        [StructLayout(LayoutKind.Sequential)]
        public struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct POINT
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT
        {
            public uint type;
            public InputUnion u;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct InputUnion
        {
            [FieldOffset(0)] public MOUSEINPUT mi;
            [FieldOffset(0)] public KEYBDINPUT ki;
            [FieldOffset(0)] public HARDWAREINPUT hi;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT
        {
            public ushort wVk;
            public ushort wScan;
            public uint dwFlags;
            public uint time;
            public IntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct HARDWAREINPUT
        {
            public uint uMsg;
            public ushort wParamL;
            public ushort wParamH;
        }

        public const int SW_SHOWNOACTIVATE = 4;
        public const int SW_SHOW = 5;
        public const int ASFW_ANY = -1;
        public const int GWL_EXSTYLE = -20;
        public const int WS_EX_TOOLWINDOW = 0x00000080;
        public const int WS_EX_NOACTIVATE = 0x08000000;
        public const int WM_MOUSEACTIVATE = 0x0021;
        public const int MA_NOACTIVATE = 3;
        public const int WM_KEYDOWN = 0x0100;
        public const int WM_KEYUP = 0x0101;
        public const int WM_SYSKEYDOWN = 0x0104;
        public const int WM_SYSKEYUP = 0x0105;
        public const int WM_SYSCOMMAND = 0x0112;
        public const int WM_ENTERMENULOOP = 0x0211;
        public const int SC_KEYMENU = 0xF100;

        [DllImport("user32.dll")]
        public static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("oleacc.dll")]
        public static extern int AccessibleObjectFromWindow(IntPtr hwnd, uint dwId, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object ppvObject);

        private static readonly Guid IID_IAccessible = new Guid("618736E0-3C3D-11CF-810C-00AA00389B71");

        public static void WakeAccessibilityObject(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return;
            try
            {
                Guid iid = IID_IAccessible;
                object acc;
                int hr = AccessibleObjectFromWindow(hwnd, 0xFFFFFFFCu, ref iid, out acc);
                if (hr == 0 && acc != null && Marshal.IsComObject(acc))
                {
                    try { Marshal.ReleaseComObject(acc); } catch { }
                }
            }
            catch { }
        }

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr SetFocus(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        public static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool AllowSetForegroundWindow(int dwProcessId);

        [DllImport("kernel32.dll")]
        public static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        public static extern bool EndMenu();

        // Pure filter: true when a window message would push the popup into Win32 system-menu mode
        // (lone Alt release -> SC_KEYMENU), which silently swallows arrow keys.
        public static bool IsMenuModeTrigger(int msg, long wParam)
        {
            if (msg == WM_SYSCOMMAND && (wParam & 0xFFF0) == SC_KEYMENU) return true;
            if ((msg == WM_SYSKEYDOWN || msg == WM_SYSKEYUP) && (wParam == 0x12 || wParam == 0xA4 || wParam == 0xA5)) return true;
            return false;
        }

        public static bool ForceForegroundWindow(IntPtr targetHwnd, IntPtr preferredFgHwnd, Action onAttached)
        {
            if (targetHwnd == IntPtr.Zero) return false;
            IntPtr curFg = GetForegroundWindow();
            if (curFg == targetHwnd)
            {
                SetFocus(targetHwnd);
                if (onAttached != null) onAttached();
                return true;
            }

            IntPtr attachTarget = curFg != IntPtr.Zero ? curFg : preferredFgHwnd;
            uint curThread = GetCurrentThreadId();
            uint fgPid = 0;
            uint fgThread = attachTarget != IntPtr.Zero ? GetWindowThreadProcessId(attachTarget, out fgPid) : 0;

            AllowSetForegroundWindow(ASFW_ANY);

            bool attached = false;
            try
            {
                if (fgThread != 0 && fgThread != curThread)
                {
                    attached = AttachThreadInput(curThread, fgThread, true);
                }
                ShowWindow(targetHwnd, SW_SHOW);
                BringWindowToTop(targetHwnd);
                SetForegroundWindow(targetHwnd);
                SetFocus(targetHwnd);
                if (onAttached != null) onAttached();
            }
            finally
            {
                if (attached)
                {
                    AttachThreadInput(curThread, fgThread, false);
                }
            }

            if (GetForegroundWindow() == targetHwnd) return true;

            try
            {
                SwitchToThisWindow(targetHwnd, true);
                BringWindowToTop(targetHwnd);
                SetForegroundWindow(targetHwnd);
                SetFocus(targetHwnd);
                if (onAttached != null) onAttached();
            }
            catch { }

            return GetForegroundWindow() == targetHwnd;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        public static extern bool PrintWindow(IntPtr hwnd, IntPtr hdcBlt, uint nFlags);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetProcessDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("shcore.dll")]
        public static extern int SetProcessDpiAwareness(int awareness);

        [DllImport("user32.dll")]
        public static extern IntPtr MonitorFromPoint(POINT pt, uint dwFlags);

        [DllImport("shcore.dll")]
        public static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        public static void EnablePerMonitorDpiAwareness()
        {
            try
            {
                if (SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2)) return;
            }
            catch { }
            try
            {
                if (SetProcessDpiAwareness(2) == 0) return;
            }
            catch { }
            try
            {
                SetProcessDPIAware();
            }
            catch { }
        }

        public static double GetDpiScaleForPoint(int xPx, int yPx)
        {
            try
            {
                POINT pt = new POINT { X = xPx, Y = yPx };
                IntPtr hmon = MonitorFromPoint(pt, MONITOR_DEFAULTTONEAREST);
                if (hmon != IntPtr.Zero)
                {
                    uint dpiX = 0;
                    uint dpiY = 0;
                    if (GetDpiForMonitor(hmon, 0, out dpiX, out dpiY) == 0 && dpiX >= 72 && dpiX <= 480)
                    {
                        return dpiX / 96.0;
                    }
                }
            }
            catch { }
            try
            {
                using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX > 0) return g.DpiX / 96.0;
                }
            }
            catch { }
            return 1.0;
        }

        public static RECT SelectConsistentWindowRect(RECT dwmRect, bool hasDwm, RECT winRect)
        {
            bool validDwm = hasDwm && (dwmRect.Right - dwmRect.Left) > 0 && (dwmRect.Bottom - dwmRect.Top) > 0;
            bool validWin = (winRect.Right - winRect.Left) > 0 && (winRect.Bottom - winRect.Top) > 0;
            if (!validDwm) return winRect;
            if (validWin)
            {
                // Reject DWM rect when DPI virtualization causes a >36px divergence between GetWindowRect and DWM
                if (Math.Abs(dwmRect.Left - winRect.Left) > 36 ||
                    Math.Abs(dwmRect.Top - winRect.Top) > 36 ||
                    Math.Abs(dwmRect.Right - winRect.Right) > 36 ||
                    Math.Abs(dwmRect.Bottom - winRect.Bottom) > 36)
                {
                    return winRect;
                }
            }
            return dwmRect;
        }

        public static bool GetAccurateWindowRect(IntPtr hwnd, out RECT rect)
        {
            rect = new RECT();
            if (hwnd == IntPtr.Zero) return false;
            RECT winRc = new RECT();
            bool hasWin = false;
            try { hasWin = GetWindowRect(hwnd, out winRc); } catch { }

            RECT dwmRc = new RECT();
            bool hasDwm = false;
            try
            {
                hasDwm = (DwmGetWindowAttribute(hwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out dwmRc, Marshal.SizeOf(typeof(RECT))) == 0);
            }
            catch { }

            rect = SelectConsistentWindowRect(dwmRc, hasDwm, winRc);
            return (hasWin || hasDwm) && (rect.Right - rect.Left) > 0 && (rect.Bottom - rect.Top) > 0;
        }

        public delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumChildWindows(IntPtr hWndParent, EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        public static List<IntPtr> FindWebViewChildHwnds(IntPtr parentHwnd)
        {
            List<IntPtr> renderHosts = new List<IntPtr>();
            List<IntPtr> otherHosts = new List<IntPtr>();
            if (parentHwnd == IntPtr.Zero) return renderHosts;
            try
            {
                EnumChildWindows(parentHwnd, delegate(IntPtr child, IntPtr lParam)
                {
                    StringBuilder sb = new StringBuilder(128);
                    GetClassName(child, sb, sb.Capacity);
                    string cls = sb.ToString();
                    if (cls.IndexOf("Chrome_RenderWidgetHostHWND", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        renderHosts.Add(child);
                    }
                    else if (cls.IndexOf("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             cls.IndexOf("WebView", StringComparison.OrdinalIgnoreCase) >= 0 ||
                             cls.IndexOf("Intermediate D3D Window", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        otherHosts.Add(child);
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            renderHosts.AddRange(otherHosts);
            return renderHosts;
        }

        public static bool IsRectMatchingHost(RECT candidateRc, RECT hostRc)
        {
            int cw = candidateRc.Right - candidateRc.Left;
            int ch = candidateRc.Bottom - candidateRc.Top;
            int hw = hostRc.Right - hostRc.Left;
            int hh = hostRc.Bottom - hostRc.Top;
            if (cw < 100 || ch < 80 || hw < 100 || hh < 80) return false;

            int ixLeft = Math.Max(candidateRc.Left, hostRc.Left);
            int ixTop = Math.Max(candidateRc.Top, hostRc.Top);
            int ixRight = Math.Min(candidateRc.Right, hostRc.Right);
            int ixBottom = Math.Min(candidateRc.Bottom, hostRc.Bottom);
            int iw = ixRight - ixLeft;
            int ih = ixBottom - ixTop;
            if (iw <= 0 || ih <= 0) return false;

            double interArea = (double)iw * ih;
            double candArea = (double)cw * ch;
            return interArea >= (candArea * 0.50);
        }

        public static bool HasChildWindowClass(IntPtr parentHwnd, string classSubstring)
        {
            if (parentHwnd == IntPtr.Zero || string.IsNullOrEmpty(classSubstring)) return false;
            bool found = false;
            try
            {
                EnumChildWindows(parentHwnd, delegate(IntPtr child, IntPtr lParam)
                {
                    StringBuilder sb = new StringBuilder(128);
                    GetClassName(child, sb, sb.Capacity);
                    if (sb.ToString().IndexOf(classSubstring, StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        found = true;
                        return false;
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }
            return found;
        }

        public static List<IntPtr> FindHostedWebViewRenderHwnds(IntPtr fgHwnd, RECT fgRect)
        {
            List<IntPtr> results = new List<IntPtr>();
            HashSet<IntPtr> seen = new HashSet<IntPtr>();
            if (fgHwnd == IntPtr.Zero) return results;

            // 1. Direct Chrome_RenderWidgetHostHWND children under fgHwnd
            try
            {
                EnumChildWindows(fgHwnd, delegate(IntPtr child, IntPtr lParam)
                {
                    StringBuilder sb = new StringBuilder(128);
                    GetClassName(child, sb, sb.Capacity);
                    if (sb.ToString().IndexOf("Chrome_RenderWidgetHostHWND", StringComparison.OrdinalIgnoreCase) >= 0)
                    {
                        RECT rc;
                        if (GetWindowRect(child, out rc) && (rc.Right - rc.Left) >= 100 && (rc.Bottom - rc.Top) >= 80)
                        {
                            if (seen.Add(child)) results.Add(child);
                        }
                    }
                    return true;
                }, IntPtr.Zero);
            }
            catch { }

            if (results.Count > 0) return results;

            // 2. Sibling top-level msedgewebview2 windows (WinUI 3 Visual-Hosted WebView2: WhatsApp Desktop, New Outlook, Teams)
            try
            {
                EnumWindows(delegate(IntPtr h, IntPtr lParam)
                {
                    if (h == fgHwnd) return true;
                    RECT rc;
                    if (!GetWindowRect(h, out rc) || !IsRectMatchingHost(rc, fgRect)) return true;

                    string proc = GetProcessName(h);
                    if (!string.Equals(proc, "msedgewebview2", StringComparison.OrdinalIgnoreCase)) return true;

                    EnumChildWindows(h, delegate(IntPtr child, IntPtr cl)
                    {
                        StringBuilder sb = new StringBuilder(128);
                        GetClassName(child, sb, sb.Capacity);
                        if (sb.ToString().IndexOf("Chrome_RenderWidgetHostHWND", StringComparison.OrdinalIgnoreCase) >= 0)
                        {
                            RECT crc;
                            if (GetWindowRect(child, out crc) && (crc.Right - crc.Left) >= 100 && (crc.Bottom - crc.Top) >= 80)
                            {
                                if (seen.Add(child)) results.Add(child);
                            }
                        }
                        return true;
                    }, IntPtr.Zero);
                    return true;
                }, IntPtr.Zero);
            }
            catch { }

            return results;
        }

        public static bool IsKeyDown(int vk)
        {
            return (GetAsyncKeyState(vk) & 0x8000) != 0;
        }

        public static void WaitForModifiersRelease(int maxMs)
        {
            int waited = 0;
            while (waited < maxMs && (IsKeyDown(VK_MENU) || IsKeyDown(VK_SHIFT) || IsKeyDown(VK_CONTROL)))
            {
                Thread.Sleep(15);
                waited += 15;
            }
            // Explicitly ensure modifier keys are logically up before sending synthetic chords
            ReleaseAllModifiers();
        }

        public static void ReleaseAllModifiers()
        {
            ushort[] mods = new ushort[] { VK_MENU, VK_LMENU, VK_RMENU, VK_SHIFT, VK_LSHIFT, VK_RSHIFT, VK_CONTROL, VK_LCONTROL, VK_RCONTROL };
            List<INPUT> inputs = new List<INPUT>();
            for (int i = 0; i < mods.Length; i++)
            {
                if (IsKeyDown(mods[i]))
                {
                    inputs.Add(MakeKeyInput(mods[i], true));
                }
            }
            if (inputs.Count > 0)
            {
                SendInput((uint)inputs.Count, inputs.ToArray(), Marshal.SizeOf(typeof(INPUT)));
                Thread.Sleep(15);
            }
        }

        public static void SendCtrlKey(ushort vk)
        {
            INPUT[] inputs = new INPUT[]
            {
                MakeKeyInput(VK_CONTROL, false),
                MakeKeyInput(vk, false),
                MakeKeyInput(vk, true),
                MakeKeyInput(VK_CONTROL, true)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        public static void SendSingleKey(ushort vk)
        {
            INPUT[] inputs = new INPUT[]
            {
                MakeKeyInput(vk, false),
                MakeKeyInput(vk, true)
            };
            SendInput((uint)inputs.Length, inputs, Marshal.SizeOf(typeof(INPUT)));
        }

        private static INPUT MakeKeyInput(ushort vk, bool keyUp)
        {
            INPUT inp = new INPUT();
            inp.type = INPUT_KEYBOARD;
            inp.u.ki.wVk = vk;
            inp.u.ki.wScan = 0;
            inp.u.ki.dwFlags = keyUp ? KEYEVENTF_KEYUP : 0;
            inp.u.ki.time = 0;
            inp.u.ki.dwExtraInfo = IntPtr.Zero;
            return inp;
        }

        public static string GetWindowTitle(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return "";
            StringBuilder sb = new StringBuilder(512);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string GetProcessName(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return "";
            try
            {
                uint pid = 0;
                GetWindowThreadProcessId(hWnd, out pid);
                if (pid == 0) return "";
                using (Process p = Process.GetProcessById((int)pid))
                {
                    return p.ProcessName ?? "";
                }
            }
            catch
            {
                return "";
            }
        }
    }

    // =========================================================================
    // 2. SETTINGS & APP-CONTEXT MODELS
    // =========================================================================
    public class SavedCommand
    {
        public string Label { get; set; }
        public string Prompt { get; set; }

        public SavedCommand()
        {
            Label = "";
            Prompt = "";
        }
    }

    public class AppSettings
    {
        public string ApiKey { get; set; }
        public string AiModel { get; set; }
        public string HotkeyPreset { get; set; }
        public bool InstantReplace { get; set; }
        public bool StartWithWindows { get; set; }
        public bool ShowFloatingWand { get; set; }
        public List<SavedCommand> CustomCommands { get; set; }
        public bool CustomCommandsInitialized { get; set; }

        public AppSettings()
        {
            ApiKey = "";
            AiModel = "auto";
            HotkeyPreset = "Alt+Q";
            InstantReplace = false;
            StartWithWindows = false;
            ShowFloatingWand = true;
            CustomCommands = new List<SavedCommand>();
            CustomCommandsInitialized = false;
        }
    }

    internal class TargetAppContext
    {
        public IntPtr Hwnd;
        public string ProcessName;
        public string WindowTitle;
        public string AppName;
        public string Channel; // "antigravity", "whatsapp", "email", "chat", "general"
        public string AccentHex;
        public string CapturedText;
        public string ThreadContext;
        public string ThreadSummary;
        public string ThreadSource; // "window", "vision", "clipboard", or ""
        public string WindowImageBase64;
        public string WindowImageMime;
        public int WindowImageBytes;
        public bool WasWholeBox;
        public string SavedClipboardText;
        public bool HadClipboardText;
        public Native.POINT CursorPos;
    }

    internal class TextFragment
    {
        public string Text;
        public double Left;
        public double Top;
        public double Right;
        public double Bottom;
    }

    internal class ChatMessage
    {
        public string Speaker; // "Other", "You", or ""
        public string Text;
    }

    internal static class ThreadContextReader
    {
        private static readonly Regex TimeOnlyRx = new Regex(@"^(?:\d{1,2}:\d{2}(?:\s?[AP]M)?|\d{1,2}/\d{1,2}/\d{2,4})$", RegexOptions.IgnoreCase);
        private static readonly Regex TrailingLineTimeRx = new Regex(@"(?:\r?\n\s*\d{1,2}:\d{2}(?:\s?[AP]M)?)+$", RegexOptions.IgnoreCase);
        private static readonly HashSet<string> NoiseLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "type a message", "write a message", "message", "search", "search or start new chat",
            "chats", "status", "channels", "communities", "calls", "archived",
            "voice message", "attach", "emoji", "send", "online", "typing...",
            "end-to-end encrypted", "click here for contact info", "unread", "all",
            "favorites", "groups", "new chat", "menu", "settings", "profile",
            "video call", "voice call", "audio call", "gif", "stickers", "reply",
            "today", "yesterday", "just now", "delivered", "read", "seen", "open",
            "double-tap to react", "react", "forwarded", "edited"
        };

        public static string CleanText(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "";
            string s = Regex.Replace(raw, @"[\u200B-\u200F\u202A-\u202E\uFEFF]", "");
            s = TrailingLineTimeRx.Replace(s.TrimEnd(), "");
            s = Regex.Replace(s, @"\s+", " ").Trim();
            return s;
        }

        public static bool IsNoiseText(string text)
        {
            string s = CleanText(text);
            if (string.IsNullOrEmpty(s) || s.Length <= 1) return true;
            if (TimeOnlyRx.IsMatch(s)) return true;
            if (NoiseLabels.Contains(s)) return true;
            if (s.StartsWith("Search ", StringComparison.OrdinalIgnoreCase) && s.Length < 36) return true;
            return false;
        }

        public static string SummarizeLatest(string text)
        {
            string clean = CleanText(text);
            if (clean.Length <= 68) return clean;
            return clean.Substring(0, 65).TrimEnd() + "...";
        }

        public static bool BuildConversationFromFragments(
            List<TextFragment> rawFragments,
            double chatLeft,
            double chatRight,
            string capturedDraft,
            out string threadContext,
            out string threadSummary)
        {
            threadContext = "";
            threadSummary = "";
            if (rawFragments == null || rawFragments.Count == 0) return false;

            string capClean = CleanText(capturedDraft);
            List<TextFragment> valid = new List<TextFragment>();
            for (int i = 0; i < rawFragments.Count; i++)
            {
                TextFragment f = rawFragments[i];
                if (f == null) continue;
                string txt = CleanText(f.Text);
                if (IsNoiseText(txt)) continue;
                if (!string.IsNullOrEmpty(capClean) && string.Equals(txt, capClean, StringComparison.OrdinalIgnoreCase)) continue;
                valid.Add(new TextFragment
                {
                    Text = txt,
                    Left = f.Left,
                    Top = f.Top,
                    Right = f.Right,
                    Bottom = f.Bottom
                });
            }
            if (valid.Count == 0) return false;

            valid.Sort((a, b) =>
            {
                int rowA = (int)Math.Round(a.Top / 6.0);
                int rowB = (int)Math.Round(b.Top / 6.0);
                if (rowA != rowB) return rowA.CompareTo(rowB);
                return a.Left.CompareTo(b.Left);
            });

            double chatWidth = Math.Max(200.0, chatRight - chatLeft);
            double chatMid = chatLeft + (chatWidth * 0.5);
            double rightEdgePad = Math.Max(130.0, chatWidth * 0.22);
            double leftEdgePad = Math.Max(90.0, chatWidth * 0.14);

            List<ChatMessage> bubbles = new List<ChatMessage>();
            double prevBottom = double.MinValue;
            for (int i = 0; i < valid.Count; i++)
            {
                TextFragment f = valid[i];
                string speaker = "";
                if (f.Left > chatLeft + (chatWidth * 0.22) && f.Right > chatRight - rightEdgePad)
                {
                    speaker = "You";
                }
                else if (f.Left < chatMid - 10.0 && f.Right < chatRight - leftEdgePad)
                {
                    speaker = "Other";
                }

                if (bubbles.Count > 0 && string.Equals(bubbles[bubbles.Count - 1].Text, f.Text, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                // Skip embedded duplicate substring (e.g., Text child inside a ListItem that already includes it)
                if (bubbles.Count > 0 &&
                    bubbles[bubbles.Count - 1].Text.IndexOf(f.Text, StringComparison.OrdinalIgnoreCase) >= 0 &&
                    Math.Abs(f.Top - prevBottom) < 35.0)
                {
                    continue;
                }

                if (bubbles.Count > 0 &&
                    bubbles[bubbles.Count - 1].Speaker == speaker &&
                    speaker != "" &&
                    (f.Top - prevBottom) <= 26.0)
                {
                    bubbles[bubbles.Count - 1].Text += " " + f.Text;
                }
                else
                {
                    bubbles.Add(new ChatMessage { Speaker = speaker, Text = f.Text });
                }
                prevBottom = Math.Max(prevBottom, f.Bottom);
            }

            if (bubbles.Count == 0) return false;

            int startIdx = Math.Max(0, bubbles.Count - 10);
            List<ChatMessage> recent = bubbles.GetRange(startIdx, bubbles.Count - startIdx);

            // Identify trailing incoming messages ("Other") to reply to
            List<ChatMessage> unansweredIncoming = new List<ChatMessage>();
            for (int i = recent.Count - 1; i >= 0; i--)
            {
                if (recent[i].Speaker == "You")
                {
                    if (unansweredIncoming.Count > 0) break;
                    continue;
                }
                unansweredIncoming.Insert(0, recent[i]);
                if (recent[i].Speaker == "" && unansweredIncoming.Count >= 2) break;
            }
            if (unansweredIncoming.Count == 0)
            {
                unansweredIncoming.Add(recent[recent.Count - 1]);
            }

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("LATEST UNANSWERED INCOMING MESSAGE(S) TO REPLY TO:");
            int totalChars = 0;
            for (int i = 0; i < unansweredIncoming.Count; i++)
            {
                string line = unansweredIncoming[i].Text;
                if (line.Length > 420) line = line.Substring(0, 417) + "...";
                sb.Append("- ").AppendLine(line);
                totalChars += line.Length;
            }

            if (recent.Count > unansweredIncoming.Count)
            {
                sb.AppendLine();
                sb.AppendLine("Recent conversation (oldest to newest):");
                for (int i = 0; i < recent.Count; i++)
                {
                    string who = string.IsNullOrEmpty(recent[i].Speaker) ? "Msg" : recent[i].Speaker;
                    string item = recent[i].Text;
                    if (item.Length > 260) item = item.Substring(0, 257) + "...";
                    if (totalChars + item.Length > 2200) break;
                    sb.Append("- ").Append(who).Append(": ").AppendLine(item);
                    totalChars += item.Length;
                }
            }

            threadContext = sb.ToString().Trim();
            threadSummary = SummarizeLatest(unansweredIncoming[unansweredIncoming.Count - 1].Text);
            return !string.IsNullOrEmpty(threadContext);
        }

        public static bool ParsePlainThreadLines(
            string rawText,
            string capturedDraft,
            out string threadContext,
            out string threadSummary)
        {
            threadContext = "";
            threadSummary = "";
            if (string.IsNullOrWhiteSpace(rawText)) return false;

            string capClean = CleanText(capturedDraft);
            string[] rawLines = rawText.Split(new char[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            List<string> kept = new List<string>();
            for (int i = 0; i < rawLines.Length; i++)
            {
                string cleaned = CleanText(rawLines[i]);
                if (IsNoiseText(cleaned)) continue;
                if (!string.IsNullOrEmpty(capClean) && string.Equals(cleaned, capClean, StringComparison.OrdinalIgnoreCase)) continue;
                if (kept.Count > 0 && string.Equals(kept[kept.Count - 1], cleaned, StringComparison.OrdinalIgnoreCase)) continue;
                kept.Add(cleaned);
            }
            if (kept.Count == 0) return false;

            int startIdx = Math.Max(0, kept.Count - 12);
            List<string> recent = kept.GetRange(startIdx, kept.Count - startIdx);
            string latest = recent[recent.Count - 1];
            if (latest.Length > 420) latest = latest.Substring(0, 417) + "...";

            StringBuilder sb = new StringBuilder();
            sb.AppendLine("LATEST UNANSWERED INCOMING MESSAGE(S) TO REPLY TO:");
            sb.Append("- ").AppendLine(latest);

            if (recent.Count > 1)
            {
                sb.AppendLine();
                sb.AppendLine("Recent conversation (oldest to newest):");
                int totalChars = latest.Length;
                for (int i = 0; i < recent.Count; i++)
                {
                    string item = recent[i];
                    if (item.Length > 260) item = item.Substring(0, 257) + "...";
                    if (totalChars + item.Length > 2200) break;
                    sb.Append("- Msg: ").AppendLine(item);
                    totalChars += item.Length;
                }
            }

            threadContext = sb.ToString().Trim();
            threadSummary = SummarizeLatest(recent[recent.Count - 1]);
            return !string.IsNullOrEmpty(threadContext);
        }

        private static bool ScanElementWithCache(
            UIA.AutomationElement scopeEl,
            UIA.CacheRequest cacheReq,
            UIA.Condition cond,
            Rect winRect,
            bool wideSplit,
            double chatLeft,
            double chatRight,
            string capturedDraft,
            bool reverseOrder,
            int maxKeep,
            Stopwatch sw,
            int timeoutMs,
            out string builtCtx,
            out string builtSummary,
            out int totalFound,
            out int onscreenKept,
            out int relaxedKept)
        {
            builtCtx = "";
            builtSummary = "";
            totalFound = 0;
            onscreenKept = 0;
            relaxedKept = 0;
            if (scopeEl == null || sw.ElapsedMilliseconds >= timeoutMs) return false;

            UIA.AutomationElementCollection found = null;
            using (cacheReq.Activate())
            {
                found = scopeEl.FindAll(UIA.TreeScope.Descendants, cond);
            }
            if (found == null || found.Count == 0) return false;
            totalFound = found.Count;

            List<TextFragment> strictFrags = new List<TextFragment>();
            List<TextFragment> relaxedFrags = new List<TextFragment>();
            int start = reverseOrder ? (found.Count - 1) : 0;
            int step = reverseOrder ? -1 : 1;

            for (int i = start; reverseOrder ? (i >= 0) : (i < found.Count); i += step)
            {
                if (sw.ElapsedMilliseconds >= timeoutMs) break;
                if (strictFrags.Count >= maxKeep) break;

                try
                {
                    UIA.AutomationElement el = found[i];
                    if (el.Cached.IsKeyboardFocusable && el.Cached.ControlType == UIA.ControlType.Edit) continue;

                    Rect rect = el.Cached.BoundingRectangle;
                    if (rect.IsEmpty || rect.Width <= 1 || rect.Height <= 1) continue;

                    if (!winRect.IsEmpty)
                    {
                        if (rect.Top < winRect.Top + 60) continue;
                        if (rect.Bottom > winRect.Bottom - 56) continue;
                        if (wideSplit && rect.Left < chatLeft && rect.Width < winRect.Width * 0.45) continue;
                    }

                    string name = el.Cached.Name;
                    if (string.IsNullOrWhiteSpace(name)) continue;

                    TextFragment frag = new TextFragment
                    {
                        Text = name,
                        Left = rect.Left,
                        Top = rect.Top,
                        Right = rect.Right,
                        Bottom = rect.Bottom
                    };

                    if (!el.Cached.IsOffscreen)
                    {
                        strictFrags.Add(frag);
                    }
                    else if (relaxedFrags.Count < maxKeep)
                    {
                        relaxedFrags.Add(frag);
                    }
                }
                catch { }
            }

            onscreenKept = strictFrags.Count;
            relaxedKept = relaxedFrags.Count;

            if (strictFrags.Count > 0 &&
                BuildConversationFromFragments(strictFrags, chatLeft, chatRight, capturedDraft, out builtCtx, out builtSummary))
            {
                return true;
            }
            if (strictFrags.Count == 0 && relaxedFrags.Count > 0 &&
                BuildConversationFromFragments(relaxedFrags, chatLeft, chatRight, capturedDraft, out builtCtx, out builtSummary))
            {
                return true;
            }
            return false;
        }

        private static string TryReadTextPattern(UIA.AutomationElement el)
        {
            if (el == null) return "";
            try
            {
                object patObj;
                if (el.TryGetCurrentPattern(UIA.TextPattern.Pattern, out patObj))
                {
                    UIA.TextPattern tp = patObj as UIA.TextPattern;
                    if (tp != null && tp.DocumentRange != null)
                    {
                        return tp.DocumentRange.GetText(16000) ?? "";
                    }
                }
            }
            catch { }
            return "";
        }

        private static bool HasVisualContent(System.Drawing.Bitmap bmp)
        {
            if (bmp == null || bmp.Width < 16 || bmp.Height < 16) return false;
            System.Drawing.Color first = bmp.GetPixel(bmp.Width / 5, bmp.Height / 5);
            for (int r = 1; r <= 4; r++)
            {
                for (int c = 1; c <= 4; c++)
                {
                    int x = Math.Min(bmp.Width - 1, (bmp.Width * c) / 5);
                    int y = Math.Min(bmp.Height - 1, (bmp.Height * r) / 5);
                    System.Drawing.Color px = bmp.GetPixel(x, y);
                    if (Math.Abs(px.R - first.R) > 3 ||
                        Math.Abs(px.G - first.G) > 3 ||
                        Math.Abs(px.B - first.B) > 3)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        public static string EncodeBitmapToJpegBase64(System.Drawing.Bitmap src, int maxDim, long quality, out int byteLen)
        {
            byteLen = 0;
            if (src == null || src.Width <= 0 || src.Height <= 0) return null;

            int targetW = src.Width;
            int targetH = src.Height;
            if (targetW > maxDim || targetH > maxDim)
            {
                double scale = Math.Min((double)maxDim / targetW, (double)maxDim / targetH);
                targetW = Math.Max(1, (int)Math.Round(targetW * scale));
                targetH = Math.Max(1, (int)Math.Round(targetH * scale));
            }

            System.Drawing.Bitmap resized = null;
            try
            {
                System.Drawing.Bitmap encodeTarget = src;
                if (targetW != src.Width || targetH != src.Height)
                {
                    resized = new System.Drawing.Bitmap(targetW, targetH, System.Drawing.Imaging.PixelFormat.Format24bppRgb);
                    using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(resized))
                    {
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        g.DrawImage(src, 0, 0, targetW, targetH);
                    }
                    encodeTarget = resized;
                }

                System.Drawing.Imaging.ImageCodecInfo jpgCodec = null;
                System.Drawing.Imaging.ImageCodecInfo[] codecs = System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders();
                for (int i = 0; i < codecs.Length; i++)
                {
                    if (string.Equals(codecs[i].MimeType, "image/jpeg", StringComparison.OrdinalIgnoreCase))
                    {
                        jpgCodec = codecs[i];
                        break;
                    }
                }

                using (MemoryStream ms = new MemoryStream())
                {
                    if (jpgCodec != null)
                    {
                        using (System.Drawing.Imaging.EncoderParameters ep = new System.Drawing.Imaging.EncoderParameters(1))
                        {
                            ep.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, quality);
                            encodeTarget.Save(ms, jpgCodec, ep);
                        }
                    }
                    else
                    {
                        encodeTarget.Save(ms, System.Drawing.Imaging.ImageFormat.Jpeg);
                    }

                    byte[] bytes = ms.ToArray();
                    byteLen = bytes.Length;
                    return Convert.ToBase64String(bytes);
                }
            }
            finally
            {
                if (resized != null) resized.Dispose();
            }
        }

        public static bool CaptureWindowSnapshot(TargetAppContext ctx, IntPtr hwnd)
        {
            if (ctx == null || hwnd == IntPtr.Zero) return false;
            if (ctx.Channel != "whatsapp" && ctx.Channel != "email" && ctx.Channel != "chat") return false;

            try
            {
                Native.RECT rc;
                if (!Native.GetAccurateWindowRect(hwnd, out rc)) return false;

                System.Drawing.Rectangle winRect = new System.Drawing.Rectangle(
                    rc.Left,
                    rc.Top,
                    rc.Right - rc.Left,
                    rc.Bottom - rc.Top);
                System.Drawing.Rectangle vs = WinForms.SystemInformation.VirtualScreen;
                System.Drawing.Rectangle crop = System.Drawing.Rectangle.Intersect(winRect, vs);
                if (crop.Width < 120 || crop.Height < 120) return false;

                using (System.Drawing.Bitmap bmp = new System.Drawing.Bitmap(crop.Width, crop.Height, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                {
                    using (System.Drawing.Graphics g = System.Drawing.Graphics.FromImage(bmp))
                    {
                        g.CopyFromScreen(crop.Left, crop.Top, 0, 0, new System.Drawing.Size(crop.Width, crop.Height), System.Drawing.CopyPixelOperation.SourceCopy);

                        if (!HasVisualContent(bmp))
                        {
                            IntPtr hdc = g.GetHdc();
                            try
                            {
                                Native.PrintWindow(hwnd, hdc, Native.PW_RENDERFULLCONTENT);
                            }
                            finally
                            {
                                g.ReleaseHdc(hdc);
                            }
                        }
                    }

                    if (!HasVisualContent(bmp)) return false;

                    int byteLen;
                    string b64 = EncodeBitmapToJpegBase64(bmp, 1280, 80L, out byteLen);
                    if (string.IsNullOrEmpty(b64) || byteLen <= 0) return false;

                    ctx.WindowImageBase64 = b64;
                    ctx.WindowImageMime = "image/jpeg";
                    ctx.WindowImageBytes = byteLen;
                    return true;
                }
            }
            catch
            {
                return false;
            }
        }

        internal static void AppendCappedLog(string logPath, string entry, long maxBytes)
        {
            try
            {
                if (File.Exists(logPath))
                {
                    FileInfo info = new FileInfo(logPath);
                    if (info.Length >= maxBytes)
                    {
                        const int keepBytes = 65536;
                        byte[] tail;
                        using (FileStream fs = new FileStream(logPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite))
                        {
                            long start = Math.Max(0, fs.Length - keepBytes);
                            fs.Seek(start, SeekOrigin.Begin);
                            int len = (int)(fs.Length - start);
                            tail = new byte[len];
                            int read = 0;
                            while (read < len)
                            {
                                int n = fs.Read(tail, read, len - read);
                                if (n <= 0) break;
                                read += n;
                            }
                        }
                        string tailText = Encoding.UTF8.GetString(tail);
                        int nl = tailText.IndexOf('\n');
                        if (nl >= 0 && nl + 1 < tailText.Length)
                        {
                            tailText = tailText.Substring(nl + 1);
                        }
                        File.WriteAllText(logPath, tailText, Encoding.UTF8);
                    }
                }
                File.AppendAllText(logPath, entry, Encoding.UTF8);
            }
            catch { }
        }

        private static void WriteDiagLog(
            TargetAppContext ctx,
            string strategy,
            int totalFound,
            int onscreenKept,
            int relaxedKept,
            int textPatternLen,
            long elapsedMs,
            string err)
        {
            try
            {
                string logPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zenwrite-quickassist-reply.log");
                string line = string.Format(
                    "{0} | proc={1} | ch={2} | strat={3} | found={4} | on={5} | rel={6} | tpLen={7} | imgB={8} | src={9} | ms={10} | err={11}",
                    DateTime.UtcNow.ToString("o"),
                    ctx != null ? (ctx.ProcessName ?? "") : "",
                    ctx != null ? (ctx.Channel ?? "") : "",
                    strategy ?? "none",
                    totalFound,
                    onscreenKept,
                    relaxedKept,
                    textPatternLen,
                    ctx != null ? ctx.WindowImageBytes : 0,
                    ctx != null ? (ctx.ThreadSource ?? "") : "",
                    elapsedMs,
                    err ?? "");
                AppendCappedLog(logPath, line + Environment.NewLine, 262144);
            }
            catch { }
        }

        public static void CaptureIntoContext(TargetAppContext ctx, IntPtr hwnd, string savedClipboard, int timeoutMs)
        {
            if (ctx == null) return;
            Stopwatch sw = Stopwatch.StartNew();
            string diagStrategy = "none";
            int diagFound = 0;
            int diagOn = 0;
            int diagRel = 0;
            int diagTpLen = 0;
            string diagErr = "";

            try
            {
                if (hwnd != IntPtr.Zero)
                {
                    UIA.AutomationElement root = UIA.AutomationElement.FromHandle(hwnd);
                    Rect winRect = Rect.Empty;
                    if (root != null)
                    {
                        try { winRect = root.Current.BoundingRectangle; } catch { }
                    }

                    bool wideSplit = !winRect.IsEmpty && winRect.Width >= 680 &&
                        (ctx.Channel == "whatsapp" || ctx.Channel == "chat" || ctx.Channel == "email");
                    double chatLeft = wideSplit ? winRect.Left + (winRect.Width * 0.27) : (winRect.IsEmpty ? 0 : winRect.Left);
                    double chatRight = winRect.IsEmpty ? 1200 : winRect.Right;

                    UIA.CacheRequest cacheReq = new UIA.CacheRequest();
                    cacheReq.TreeScope = UIA.TreeScope.Element;
                    cacheReq.AutomationElementMode = UIA.AutomationElementMode.None;
                    cacheReq.Add(UIA.AutomationElement.NameProperty);
                    cacheReq.Add(UIA.AutomationElement.ControlTypeProperty);
                    cacheReq.Add(UIA.AutomationElement.BoundingRectangleProperty);
                    cacheReq.Add(UIA.AutomationElement.IsOffscreenProperty);
                    cacheReq.Add(UIA.AutomationElement.IsKeyboardFocusableProperty);

                    UIA.Condition cond = new UIA.OrCondition(
                        new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty, UIA.ControlType.Text),
                        new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty, UIA.ControlType.ListItem));

                    string builtCtx, builtSummary;
                    int f, on, rel;
                    bool resolved = false;

                    // Strategy 1: Focused composer ancestor pane (isolates active right-hand chat column)
                    UIA.AutomationElement focusedEl = null;
                    try
                    {
                        focusedEl = UIA.AutomationElement.FocusedElement;
                        if (focusedEl != null)
                        {
                            Rect focusRect = Rect.Empty;
                            try { focusRect = focusedEl.Current.BoundingRectangle; } catch { }
                            UIA.AutomationElement cur = focusedEl;
                            UIA.AutomationElement chatPane = null;
                            for (int hop = 0; hop < 14 && cur != null; hop++)
                            {
                                cur = UIA.TreeWalker.ControlViewWalker.GetParent(cur);
                                if (cur == null) break;
                                Rect r = Rect.Empty;
                                try { r = cur.Current.BoundingRectangle; } catch { }
                                if (r.IsEmpty) continue;
                                double minH = winRect.IsEmpty ? 320 : winRect.Height * 0.55;
                                double minW = Math.Max(300, focusRect.IsEmpty ? 300 : focusRect.Width * 0.85);
                                bool rightSized = r.Height >= minH && r.Width >= minW;
                                bool notWholeWideWin = winRect.IsEmpty || winRect.Width < 680 || r.Width <= winRect.Width * 0.85;
                                if (rightSized && notWholeWideWin)
                                {
                                    chatPane = cur;
                                    break;
                                }
                            }

                            if (chatPane != null)
                            {
                                Rect paneRect = Rect.Empty;
                                try { paneRect = chatPane.Current.BoundingRectangle; } catch { }
                                double pLeft = paneRect.IsEmpty ? chatLeft : paneRect.Left;
                                double pRight = paneRect.IsEmpty ? chatRight : paneRect.Right;
                                if (ScanElementWithCache(
                                    chatPane, cacheReq, cond, winRect, false, pLeft, pRight,
                                    ctx.CapturedText, true, 200, sw, timeoutMs,
                                    out builtCtx, out builtSummary, out f, out on, out rel))
                                {
                                    ctx.ThreadContext = builtCtx;
                                    ctx.ThreadSummary = builtSummary;
                                    ctx.ThreadSource = "window";
                                    diagStrategy = "focused-pane";
                                    diagFound = f; diagOn = on; diagRel = rel;
                                    resolved = true;
                                }
                                else
                                {
                                    diagFound = Math.Max(diagFound, f);
                                    diagOn = Math.Max(diagOn, on);
                                    diagRel = Math.Max(diagRel, rel);
                                }
                            }
                        }
                    }
                    catch (Exception ex1) { diagErr = "s1:" + ex1.GetType().Name; }

                    // Strategy 2: WebView2 child HWNDs (Chrome_RenderWidgetHostHWND) -> largest Document -> root (reverse cached scan)
                    List<UIA.AutomationElement> candidates = new List<UIA.AutomationElement>();
                    List<string> candidateNames = new List<string>();
                    List<UIA.AutomationElement> docList = new List<UIA.AutomationElement>();
                    if (!resolved)
                    {
                        try
                        {
                            List<IntPtr> webChildren = Native.FindWebViewChildHwnds(hwnd);
                            for (int i = 0; i < webChildren.Count; i++)
                            {
                                try
                                {
                                    IntPtr unused;
                                    Native.SendMessageTimeout(
                                        webChildren[i],
                                        Native.WM_GETOBJECT,
                                        IntPtr.Zero,
                                        (IntPtr)Native.OBJID_CLIENT,
                                        Native.SMTO_ABORTIFHUNG,
                                        120,
                                        out unused);
                                    UIA.AutomationElement childEl = UIA.AutomationElement.FromHandle(webChildren[i]);
                                    if (childEl != null)
                                    {
                                        candidates.Add(childEl);
                                        candidateNames.Add("webview-hwnd");
                                    }
                                }
                                catch { }
                            }
                        }
                        catch { }

                        if (root != null && sw.ElapsedMilliseconds < timeoutMs)
                        {
                            try
                            {
                                UIA.AutomationElementCollection docs = root.FindAll(
                                    UIA.TreeScope.Descendants,
                                    new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty, UIA.ControlType.Document));
                                if (docs != null && docs.Count > 0)
                                {
                                    for (int i = 0; i < docs.Count; i++) docList.Add(docs[i]);
                                    docList.Sort(delegate(UIA.AutomationElement a, UIA.AutomationElement b)
                                    {
                                        double areaA = 0, areaB = 0;
                                        try { Rect ra = a.Current.BoundingRectangle; if (!ra.IsEmpty) areaA = ra.Width * ra.Height; } catch { }
                                        try { Rect rb = b.Current.BoundingRectangle; if (!rb.IsEmpty) areaB = rb.Width * rb.Height; } catch { }
                                        return areaB.CompareTo(areaA);
                                    });
                                    for (int i = 0; i < docList.Count; i++)
                                    {
                                        candidates.Add(docList[i]);
                                        candidateNames.Add("document");
                                    }
                                }
                            }
                            catch { }
                            candidates.Add(root);
                            candidateNames.Add("root-reverse");
                        }

                        for (int c = 0; c < candidates.Count && !resolved && sw.ElapsedMilliseconds < timeoutMs; c++)
                        {
                            try
                            {
                                if (ScanElementWithCache(
                                    candidates[c], cacheReq, cond, winRect, wideSplit, chatLeft, chatRight,
                                    ctx.CapturedText, true, 150, sw, timeoutMs,
                                    out builtCtx, out builtSummary, out f, out on, out rel))
                                {
                                    ctx.ThreadContext = builtCtx;
                                    ctx.ThreadSummary = builtSummary;
                                    ctx.ThreadSource = "window";
                                    diagStrategy = candidateNames[c];
                                    diagFound = f; diagOn = on; diagRel = rel;
                                    resolved = true;
                                }
                                else
                                {
                                    diagFound = Math.Max(diagFound, f);
                                    diagOn = Math.Max(diagOn, on);
                                    diagRel = Math.Max(diagRel, rel);
                                }
                            }
                            catch (Exception ex2) { diagErr = "s2:" + ex2.GetType().Name; }
                        }
                    }

                    // Strategy 3: UIA TextPattern direct document text extraction
                    if (!resolved && sw.ElapsedMilliseconds < timeoutMs)
                    {
                        List<UIA.AutomationElement> tpTargets = new List<UIA.AutomationElement>();
                        tpTargets.AddRange(docList);
                        tpTargets.AddRange(candidates);
                        if (focusedEl != null) tpTargets.Add(focusedEl);
                        for (int t = 0; t < tpTargets.Count && sw.ElapsedMilliseconds < timeoutMs; t++)
                        {
                            string rawText = TryReadTextPattern(tpTargets[t]);
                            if (rawText.Length > diagTpLen) diagTpLen = rawText.Length;
                            if (ParsePlainThreadLines(rawText, ctx.CapturedText, out builtCtx, out builtSummary))
                            {
                                ctx.ThreadContext = builtCtx;
                                ctx.ThreadSummary = builtSummary;
                                ctx.ThreadSource = "window";
                                diagStrategy = "text-pattern";
                                resolved = true;
                                break;
                            }
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                diagErr = "outer:" + ex.GetType().Name;
            }

            // Vision fallback when UI Automation cannot read the chat tree (never silently use stale clipboard text)
            if (string.IsNullOrEmpty(ctx.ThreadContext) && !string.IsNullOrEmpty(ctx.WindowImageBase64))
            {
                ctx.ThreadSource = "vision";
                ctx.ThreadSummary = "Active " + (string.IsNullOrWhiteSpace(ctx.AppName) ? "Chat" : ctx.AppName) + " chat";
                diagStrategy = "vision-snapshot";
            }

            WriteDiagLog(ctx, diagStrategy, diagFound, diagOn, diagRel, diagTpLen, sw.ElapsedMilliseconds, diagErr);
        }
    }

    internal static class TextCaseConverter
    {
        private static readonly Regex TitleWordRx = new Regex(@"[\p{L}][\p{L}\p{Mn}'\u2019]*");
        private static readonly Regex LineSplitRx = new Regex(@"(\r?\n)");
        private static readonly Regex PronounIRx = new Regex(@"(?<![\p{L}\p{N}_])i(?=(?:['\u2019](?:m|ve|ll|d))?(?![\p{L}\p{N}_]))");
        private static readonly HashSet<string> MinorTitleWords = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "a", "an", "and", "as", "at", "but", "by", "for", "from",
            "in", "into", "nor", "of", "on", "onto", "or", "per",
            "the", "to", "via", "with"
        };

        public static string Convert(string input, string mode)
        {
            if (string.IsNullOrEmpty(input)) return input ?? "";
            System.Globalization.CultureInfo culture = System.Globalization.CultureInfo.CurrentCulture;
            switch ((mode ?? "").Trim().ToLowerInvariant())
            {
                case "lower":
                    return input.ToLower(culture);
                case "upper":
                    return input.ToUpper(culture);
                case "title":
                    return ConvertTitleCase(input, culture);
                case "sentence":
                    return ConvertSentenceCase(input, culture);
                default:
                    return input;
            }
        }

        private static string ConvertTitleCase(string input, System.Globalization.CultureInfo culture)
        {
            string[] segments = LineSplitRx.Split(input);
            StringBuilder sb = new StringBuilder(input.Length);
            for (int s = 0; s < segments.Length; s++)
            {
                string seg = segments[s];
                if (seg.Length == 0 || seg == "\n" || seg == "\r\n")
                {
                    sb.Append(seg);
                    continue;
                }

                MatchCollection matches = TitleWordRx.Matches(seg);
                if (matches.Count == 0)
                {
                    sb.Append(seg);
                    continue;
                }

                int cursor = 0;
                for (int i = 0; i < matches.Count; i++)
                {
                    Match m = matches[i];
                    if (m.Index > cursor)
                    {
                        sb.Append(seg, cursor, m.Index - cursor);
                    }

                    string lower = m.Value.ToLower(culture);
                    bool isFirst = (i == 0);
                    bool isLast = (i == matches.Count - 1);
                    bool afterBreak = false;

                    for (int p = m.Index - 1; p >= 0; p--)
                    {
                        char ch = seg[p];
                        if (char.IsWhiteSpace(ch) || ch == '"' || ch == '\'' || ch == '\u201C' || ch == '\u2018' || ch == '(' || ch == '[')
                        {
                            continue;
                        }
                        if (ch == ':' || ch == '.' || ch == '!' || ch == '?' || ch == '\u2014' || ch == '\u2013')
                        {
                            afterBreak = true;
                        }
                        break;
                    }

                    if (!isFirst && !isLast && !afterBreak && MinorTitleWords.Contains(lower))
                    {
                        sb.Append(lower);
                    }
                    else
                    {
                        sb.Append(char.ToUpper(lower[0], culture));
                        if (lower.Length > 1) sb.Append(lower, 1, lower.Length - 1);
                    }
                    cursor = m.Index + m.Length;
                }
                if (cursor < seg.Length)
                {
                    sb.Append(seg, cursor, seg.Length - cursor);
                }
            }
            return sb.ToString();
        }

        private static string ConvertSentenceCase(string input, System.Globalization.CultureInfo culture)
        {
            char[] chars = input.ToLower(culture).ToCharArray();
            bool capNext = true;
            for (int i = 0; i < chars.Length; i++)
            {
                char ch = chars[i];
                if (char.IsLetter(ch))
                {
                    if (capNext)
                    {
                        chars[i] = char.ToUpper(ch, culture);
                        capNext = false;
                    }
                }
                else if (ch == '.' || ch == '!' || ch == '?' || ch == '\n' || ch == '\r')
                {
                    capNext = true;
                }
                else if (char.IsDigit(ch))
                {
                    capNext = false;
                }
            }
            return PronounIRx.Replace(new string(chars), "I");
        }
    }

    public class AiResult
    {
        public bool Ok;
        public string Text;
        public string Model;
        public string Error;
        public string Code;
    }

    internal static class SettingsStore
    {
        private const string StartupRegKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string StartupValueName = "ZenWriteQuickAssist";

        public static string GetSettingsPath()
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            string dir = System.IO.Path.Combine(appData, "ZenWrite");
            if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
            return System.IO.Path.Combine(dir, "quick-assist.json");
        }

        public const int MaxCustomCommands = 8;

        public static List<SavedCommand> GetDefaultCustomCommands()
        {
            return new List<SavedCommand>
            {
                new SavedCommand
                {
                    Label = "WhatsApp Short",
                    Prompt = "Rewrite as a short, friendly 1-2 line WhatsApp message. Keep it natural."
                },
                new SavedCommand
                {
                    Label = "Bullet Summary",
                    Prompt = "Summarize the key points into crisp, scannable bullet points."
                },
                new SavedCommand
                {
                    Label = "Polite Follow-Up",
                    Prompt = "Turn this into a polite, professional follow-up message with a clear next step."
                }
            };
        }

        public static string MakeAutoCommandLabel(string prompt)
        {
            if (string.IsNullOrWhiteSpace(prompt)) return "Custom";
            string[] words = prompt.Trim().Split(new char[] { ' ', '\t', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);
            int take = Math.Min(3, words.Length);
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < take; i++)
            {
                if (i > 0) sb.Append(" ");
                sb.Append(words[i]);
            }
            string raw = sb.ToString();
            if (raw.Length > 24) raw = raw.Substring(0, 24).Trim();
            return raw.Length == 0 ? "Custom" : raw;
        }

        public static AppSettings Load()
        {
            AppSettings defaults = new AppSettings();
            defaults.CustomCommands = GetDefaultCustomCommands();
            defaults.CustomCommandsInitialized = true;
            try
            {
                string path = GetSettingsPath();
                if (!File.Exists(path)) return defaults;
                string json = File.ReadAllText(path, Encoding.UTF8);
                JavaScriptSerializer ser = new JavaScriptSerializer();
                AppSettings loaded = ser.Deserialize<AppSettings>(json);
                if (loaded == null) return defaults;
                if (string.IsNullOrWhiteSpace(loaded.AiModel)) loaded.AiModel = "auto";
                if (string.IsNullOrWhiteSpace(loaded.HotkeyPreset)) loaded.HotkeyPreset = "Alt+Q";
                if (loaded.ApiKey == null) loaded.ApiKey = "";
                if (loaded.CustomCommands == null) loaded.CustomCommands = new List<SavedCommand>();
                if (!loaded.CustomCommandsInitialized && loaded.CustomCommands.Count == 0)
                {
                    loaded.CustomCommands = GetDefaultCustomCommands();
                    loaded.CustomCommandsInitialized = true;
                }
                return loaded;
            }
            catch
            {
                return defaults;
            }
        }

        public static void Save(AppSettings settings)
        {
            string path = GetSettingsPath();
            JavaScriptSerializer ser = new JavaScriptSerializer();
            string json = ser.Serialize(settings);
            File.WriteAllText(path, json, Encoding.UTF8);
            ApplyWindowsStartup(settings.StartWithWindows);
        }

        public static void ApplyWindowsStartup(bool enable)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(StartupRegKey, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        string exePath = Process.GetCurrentProcess().MainModule.FileName;
                        key.SetValue(StartupValueName, "\"" + exePath + "\"");
                    }
                    else
                    {
                        if (key.GetValue(StartupValueName) != null)
                        {
                            key.DeleteValue(StartupValueName, false);
                        }
                    }
                }
            }
            catch { }
        }

        public static void ParseHotkeyPreset(string preset, out uint modifiers, out uint vk)
        {
            string p = (preset ?? "Alt+Q").Trim();
            if (string.Equals(p, "Ctrl+Alt+Space", StringComparison.OrdinalIgnoreCase))
            {
                modifiers = Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT;
                vk = 0x20; // Space
            }
            else if (string.Equals(p, "Alt+W", StringComparison.OrdinalIgnoreCase))
            {
                modifiers = Native.MOD_ALT | Native.MOD_NOREPEAT;
                vk = 0x57; // W
            }
            else if (string.Equals(p, "Ctrl+Alt+W", StringComparison.OrdinalIgnoreCase))
            {
                modifiers = Native.MOD_CONTROL | Native.MOD_ALT | Native.MOD_NOREPEAT;
                vk = 0x57; // W
            }
            else if (string.Equals(p, "Ctrl+Shift+Space", StringComparison.OrdinalIgnoreCase))
            {
                modifiers = Native.MOD_CONTROL | Native.MOD_SHIFT | Native.MOD_NOREPEAT;
                vk = 0x20; // Space
            }
            else
            {
                // Default: Alt+Q
                modifiers = Native.MOD_ALT | Native.MOD_NOREPEAT;
                vk = 0x51; // Q
            }
        }
    }

    // =========================================================================
    // 3. APP CONTEXT CLASSIFIER & MULTI-KEY GEMINI ENGINE
    // =========================================================================
    internal static class GeminiEngine
    {
        private static readonly HttpClient SharedHttp = CreateHttpClient();

        private static HttpClient CreateHttpClient()
        {
            HttpClient c = new HttpClient();
            c.Timeout = TimeSpan.FromSeconds(28);
            return c;
        }

        public static TargetAppContext ClassifyWindow(IntPtr hwnd, string procName, string title)
        {
            TargetAppContext ctx = new TargetAppContext();
            ctx.Hwnd = hwnd;
            ctx.ProcessName = procName ?? "";
            ctx.WindowTitle = title ?? "";

            string p = ctx.ProcessName.ToLowerInvariant();
            string t = ctx.WindowTitle.ToLowerInvariant();

            if (p.Contains("antigravity") || t.Contains("antigravity"))
            {
                ctx.AppName = "Antigravity";
                ctx.Channel = "antigravity";
                ctx.AccentHex = "#8B5CF6";
            }
            else if (p.Contains("whatsapp") || t.Contains("whatsapp"))
            {
                ctx.AppName = "WhatsApp";
                ctx.Channel = "whatsapp";
                ctx.AccentHex = "#00A884";
            }
            else if (p.Contains("outlook") || p.Contains("thunderbird") || t.Contains("gmail") || t.Contains("outlook") || t.Contains("yahoo mail") || t.Contains("proton mail"))
            {
                ctx.AppName = t.Contains("gmail") ? "Gmail" : "Email";
                ctx.Channel = "email";
                ctx.AccentHex = "#1A73E8";
            }
            else if (p.Contains("slack") || t.Contains("slack") || p.Contains("teams") || t.Contains("microsoft teams") || p.Contains("telegram") || t.Contains("telegram") || p.Contains("discord") || t.Contains("discord") || t.Contains("linkedin"))
            {
                if (p.Contains("slack") || t.Contains("slack")) ctx.AppName = "Slack";
                else if (p.Contains("teams") || t.Contains("teams")) ctx.AppName = "Teams";
                else if (p.Contains("telegram") || t.Contains("telegram")) ctx.AppName = "Telegram";
                else if (p.Contains("discord") || t.Contains("discord")) ctx.AppName = "Discord";
                else ctx.AppName = "LinkedIn";
                ctx.Channel = "chat";
                ctx.AccentHex = "#3390EC";
            }
            else if (p == "code" || p.Contains("cursor") || p.Contains("windowsterminal") || p.Contains("powershell"))
            {
                ctx.AppName = p.Contains("cursor") ? "Cursor" : (p == "code" ? "VS Code" : "Terminal");
                ctx.Channel = "antigravity";
                ctx.AccentHex = "#8B5CF6";
            }
            else
            {
                ctx.AppName = string.IsNullOrWhiteSpace(ctx.ProcessName) ? "Desktop" : ctx.ProcessName;
                ctx.Channel = "general";
                ctx.AccentHex = "#00A884";
            }

            return ctx;
        }

        public static List<string> ParseApiKeys(string raw)
        {
            List<string> keys = new List<string>();
            if (string.IsNullOrWhiteSpace(raw)) return keys;
            string[] parts = Regex.Split(raw, @"[\s,;]+");
            HashSet<string> seen = new HashSet<string>();
            for (int i = 0; i < parts.Length; i++)
            {
                string k = parts[i].Trim().Trim('"', '\'');
                if (k.Length > 10 && seen.Add(k))
                {
                    keys.Add(k);
                }
            }
            return keys;
        }

        public static List<string> GetModelLadder(string selectedModel)
        {
            string[] defaults = new string[]
            {
                "gemini-3.5-flash-lite",
                "gemini-3.8-flash",
                "gemini-3.6-flash",
                "gemini-3.5-flash",
                "gemini-2.5-flash",
                "gemini-2.5-flash-lite"
            };
            List<string> list = new List<string>();
            string m = (selectedModel ?? "auto").Trim();
            if (!string.IsNullOrEmpty(m) && m != "auto" && m != "gemini-1.5-flash" && m != "gemini-pro")
            {
                list.Add(m);
            }
            for (int i = 0; i < defaults.Length; i++)
            {
                if (!list.Contains(defaults[i])) list.Add(defaults[i]);
            }
            return list;
        }

        public static string BuildPrompt(string action, string draftText, TargetAppContext ctx, string customInstruction, string targetLanguage)
        {
            string channel = ctx != null ? ctx.Channel : "general";
            string appName = ctx != null ? ctx.AppName : "Desktop";
            string safeDraft = (draftText ?? "").Trim();
            string safeCustom = (customInstruction ?? "").Trim();

            StringBuilder rules = new StringBuilder();
            if (channel == "whatsapp")
            {
                rules.AppendLine("Target platform: WhatsApp messaging.");
                rules.AppendLine("- Use WhatsApp-native formatting ONLY when helpful (*bold*, _italic_, '- ' bullets).");
                rules.AppendLine("- STRICTLY FORBIDDEN: Never output Markdown headings (#), double asterisks (**bold**), Markdown links ([text](url)), or tables.");
                rules.AppendLine("- Preserve the user's original language unless translation was requested.");
                rules.AppendLine("- Return ONLY the final ready-to-send message. No preamble, no surrounding quotes, no commentary.");
            }
            else if (channel == "email")
            {
                rules.AppendLine("Target platform: Email (" + appName + ").");
                rules.AppendLine("- Write clean plain email prose with natural spacing; no raw Markdown (** or #).");
                rules.AppendLine("- Preserve the user's original language unless translation was requested.");
                rules.AppendLine("- Return ONLY the final text ready to paste. No preamble, no quotes, no commentary.");
            }
            else if (channel == "antigravity")
            {
                if (action == "clear-prompt")
                {
                    rules.AppendLine("Target platform: AI Coding & Agent Assistant prompt input (" + appName + ").");
                    rules.AppendLine("- Output crystal-clear, concise, actionable, unambiguous instructions that an AI agent can execute immediately without guessing.");
                    rules.AppendLine("- Always fix obvious everyday English spelling/phonetic typos first. Only preserve literal technical tokens that use clear code syntax (paths with '/' or '\\', file extensions, camelCase, snake_case, --flags, URLs, or `backticks`).");
                    rules.AppendLine("- Never turn a misspelled everyday English word into a fake software/project name or invent unrelated nouns.");
                    rules.AppendLine("- Return ONLY the ready-to-send prompt text. No wrapper quotes, no 'Here is your prompt:' preamble.");
                }
                else
                {
                    rules.AppendLine("Target platform: Chat message to an AI assistant (" + appName + ").");
                    rules.AppendLine("- Always fix obvious everyday English spelling, phonetic, and fat-finger typos first (e.g., 'openio' -> 'opinion').");
                    rules.AppendLine("- Only preserve literal code identifiers when they clearly use code syntax (paths with '/' or '\\', file extensions, camelCase, snake_case, --flags, or `backticks`). Never misinterpret a misspelled English word as a software project or library name, and never invent new subjects or commands.");
                    rules.AppendLine("- Return ONLY the final ready-to-send text. No wrapper quotes, no preamble, no explanations.");
                }
            }
            else
            {
                rules.AppendLine("Target platform: " + appName + ".");
                rules.AppendLine("- Preserve the original language and intent unless asked to change them.");
                rules.AppendLine("- Return ONLY the final text ready to paste directly into the typing box. No preamble, no quotes, no explanations.");
            }

            string threadCtx = ctx != null ? (ctx.ThreadContext ?? "").Trim() : "";
            bool hasVision = (action == "write-reply" && threadCtx.Length == 0 && ctx != null && !string.IsNullOrWhiteSpace(ctx.WindowImageBase64));

            string task;
            switch (action)
            {
                case "write-reply":
                    if (hasVision)
                    {
                        StringBuilder vis = new StringBuilder();
                        vis.Append("Task: Carefully examine the attached screenshot of the user's active ").Append(appName).AppendLine(" window and write You's ready-to-send reply.");
                        vis.AppendLine("- If a left-hand chat-list sidebar is visible, completely ignore it and focus ONLY on the currently open active chat pane.");
                        vis.AppendLine("- Distinguish speakers visually: right-aligned colored/accent message bubbles are sent by You (the user); left-aligned grey/dark/white message bubbles are sent by the Other person.");
                        vis.AppendLine("- Read any quoted reply blocks and any readable text inside shared images/screenshots inside the active chat.");
                        vis.AppendLine("- Focus on the bottom-most recent messages at the end of the conversation.");
                        if (safeDraft.Length > 0 && safeCustom.Length > 0)
                            vis.Append("- Incorporate the user's rough draft and specific direction: \"").Append(safeCustom).AppendLine("\".");
                        else if (safeCustom.Length > 0)
                            vis.Append("- Follow this specific instruction from the user: \"").Append(safeCustom).AppendLine("\".");
                        else if (safeDraft.Length > 0)
                            vis.AppendLine("- Incorporate and polish the user's rough draft below into this reply.");
                        else
                            vis.AppendLine("- Address every question, detail, or context at the end of the chat. If Other's latest message is a brief acknowledgment (such as 'ok', 'ok sir', or 'noted'), write a brief, polite, context-appropriate acknowledgment or follow-up matching the ongoing conversation.");
                        vis.AppendLine("- Match the exact language, script, and tone of the chat (e.g., English, Hinglish, Hindi).");
                        vis.Append("- Strictly output ONLY the ready-to-send reply text. Never describe the screenshot, never summarize the thread, and never invent unrelated topics.");
                        task = vis.ToString();
                    }
                    else if (threadCtx.Length > 0 && safeDraft.Length > 0 && safeCustom.Length > 0)
                        task = "Task: Write You's direct, smart, context-aware reply to Other's latest incoming message(s) below, incorporating the user's rough draft and specific direction: \"" + safeCustom + "\". Match the language, tone, and conciseness of the chat. Address every concrete question or detail raised; never output generic filler.";
                    else if (threadCtx.Length > 0 && safeCustom.Length > 0)
                        task = "Task: Write You's direct, smart, context-aware reply to Other's latest incoming message(s) below following the user's instruction: \"" + safeCustom + "\". Match the chat's language and tone, address every point directly, and never output generic filler.";
                    else if (threadCtx.Length > 0 && safeDraft.Length > 0)
                        task = "Task: Turn the user's rough draft into You's clear, natural, ready-to-send reply directly answering Other's latest incoming message(s) below, preserving the chat's language and tone.";
                    else if (threadCtx.Length > 0)
                        task = "Task: Write You's natural, smart, context-aware reply that directly addresses EVERY concrete question, detail, or request in Other's LATEST UNANSWERED INCOMING MESSAGE(S) below. Match the exact language/script/tone of the chat (e.g. English or Hinglish), acknowledge specific points accurately without inventing unavailable facts or URLs, and never reply with generic filler like 'How can I help you today?'.";
                    else if (safeDraft.Length > 0 && safeCustom.Length > 0)
                        task = "Task: Expand and polish the user's draft into a clear, ready-to-send reply following this instruction: \"" + safeCustom + "\".";
                    else if (safeDraft.Length > 0)
                        task = "Task: Turn this rough note/draft into a clear, natural, ready-to-send reply.";
                    else if (safeCustom.Length > 0)
                        task = "Task: Write a ready-to-send reply following this exact instruction: \"" + safeCustom + "\".";
                    else
                        task = "Task: Write a short, polite, versatile check-in reply ready to customize.";
                    break;
                case "improve":
                    task = "Task: Fix all spelling, phonetic typos, and grammar errors first, then lightly polish this text so it reads clearly and naturally while strictly preserving the user's exact meaning and intent. Do NOT invent new topics, software names, or words the user did not ask for.";
                    break;
                case "grammar":
                    task = "Task: Fix all spelling mistakes, phonetic/typing typos, grammar, and punctuation errors while keeping the exact intended meaning, words, and tone intact. Do NOT rewrite unnecessarily or invent new concepts.";
                    break;
                case "rephrase":
                    task = "Task: Rephrase this text with fresh, polished wording while keeping the exact same meaning and key details.";
                    break;
                case "shorter":
                    task = "Task: Make this text noticeably shorter, tighter, and more direct while keeping the essential meaning intact.";
                    break;
                case "longer":
                    task = "Task: Expand this text thoughtfully with helpful clarity and detail without becoming wordy or repetitive.";
                    break;
                case "friendlier":
                    task = "Task: Rewrite this text to sound warmer, friendlier, and more approachable while keeping the original intent.";
                    break;
                case "formal":
                    task = "Task: Rewrite this text to sound more formal, polite, and professional while keeping the original meaning.";
                    break;
                case "clear-prompt":
                    task = "Task: Transform this rough note/idea into a crisp, high-precision, unambiguous prompt ready to paste directly into an AI coding assistant (like Antigravity). Clearly state the goal, key requirements/constraints, and expected outcome without unnecessary fluff.";
                    break;
                case "translate":
                    task = "Task: Translate this text naturally into " + (string.IsNullOrWhiteSpace(targetLanguage) ? "English" : targetLanguage) + ", preserving tone and formatting.";
                    break;
                case "custom":
                    if (safeDraft.Length > 0)
                        task = "Task: Modify the user's text following this exact instruction: \"" + safeCustom + "\".";
                    else
                        task = "Task: Draft clean, ready-to-send text following this exact instruction: \"" + safeCustom + "\".";
                    break;
                default:
                    task = "Task: Polish and improve this text while preserving its intent.";
                    break;
            }

            StringBuilder full = new StringBuilder();
            full.AppendLine("You are ZenWrite AI, a fast inline typing assistant.");
            full.AppendLine();
            full.AppendLine(task);
            if (action == "write-reply" && threadCtx.Length > 0)
            {
                full.AppendLine();
                full.AppendLine("CONVERSATION / INCOMING MESSAGE CONTEXT (focus especially on the last item):");
                full.AppendLine("\"\"\"");
                full.AppendLine(threadCtx);
                full.AppendLine("\"\"\"");
            }
            if (safeDraft.Length > 0)
            {
                full.AppendLine();
                full.AppendLine(action == "write-reply" ? "User's rough reply draft:" : "User's text:");
                full.AppendLine("\"\"\"");
                full.AppendLine(safeDraft);
                full.AppendLine("\"\"\"");
            }
            full.AppendLine();
            full.Append(rules.ToString());
            return full.ToString();
        }

        public static Task<AiResult> GenerateAsync(AppSettings settings, string prompt, bool isGrammar, bool regenerate)
        {
            return GenerateAsync(settings, prompt, isGrammar, regenerate, null, null);
        }

        public static async Task<AiResult> GenerateAsync(AppSettings settings, string prompt, bool isGrammar, bool regenerate, string imageBase64, string imageMime)
        {
            List<string> keys = ParseApiKeys(settings != null ? settings.ApiKey : "");
            if (keys.Count == 0)
            {
                return new AiResult
                {
                    Ok = false,
                    Code = "API_KEY_MISSING",
                    Error = "Please add your Gemini API Key in ZenWrite Quick Assist Settings first."
                };
            }

            List<string> models = GetModelLadder(settings.AiModel);
            double temp = isGrammar ? 0.15 : (regenerate ? 0.55 : 0.32);
            JavaScriptSerializer ser = new JavaScriptSerializer();
            ser.MaxJsonLength = 8 * 1024 * 1024;
            string lastError = "Could not reach Gemini API. Check your internet connection and API key.";

            for (int kIdx = 0; kIdx < keys.Count; kIdx++)
            {
                string apiKey = keys[kIdx];
                bool invalidKey = false;

                for (int mIdx = 0; mIdx < models.Count; mIdx++)
                {
                    if (invalidKey) break;
                    string model = models[mIdx];
                    string[] apiVers = new string[] { "v1beta", "v1" };

                    for (int vIdx = 0; vIdx < apiVers.Length; vIdx++)
                    {
                        string url = "https://generativelanguage.googleapis.com/" + apiVers[vIdx] + "/models/" + model + ":generateContent?key=" + Uri.EscapeDataString(apiKey);

                        Dictionary<string, object> payloadObj = new Dictionary<string, object>();
                        Dictionary<string, object> partObj = new Dictionary<string, object>();
                        partObj["text"] = prompt;
                        Dictionary<string, object> contentObj = new Dictionary<string, object>();
                        if (!string.IsNullOrEmpty(imageBase64))
                        {
                            Dictionary<string, object> inlineData = new Dictionary<string, object>();
                            inlineData["mimeType"] = string.IsNullOrEmpty(imageMime) ? "image/jpeg" : imageMime;
                            inlineData["data"] = imageBase64;
                            Dictionary<string, object> imgPartObj = new Dictionary<string, object>();
                            imgPartObj["inlineData"] = inlineData;
                            contentObj["parts"] = new object[] { partObj, imgPartObj };
                        }
                        else
                        {
                            contentObj["parts"] = new object[] { partObj };
                        }
                        payloadObj["contents"] = new object[] { contentObj };

                        Dictionary<string, object> genCfg = new Dictionary<string, object>();
                        genCfg["temperature"] = temp;
                        genCfg["maxOutputTokens"] = 1536;
                        payloadObj["generationConfig"] = genCfg;

                        string bodyJson = ser.Serialize(payloadObj);

                        try
                        {
                            using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Post, url))
                            {
                                req.Headers.Add("x-goog-api-key", apiKey);
                                req.Content = new StringContent(bodyJson, Encoding.UTF8, "application/json");

                                using (HttpResponseMessage resp = await SharedHttp.SendAsync(req).ConfigureAwait(false))
                                {
                                    string respBody = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                                    if (!resp.IsSuccessStatusCode)
                                    {
                                        string errMsg = ExtractErrorMessage(ser, respBody, "HTTP " + (int)resp.StatusCode + ": " + resp.ReasonPhrase);
                                        string lower = errMsg.ToLowerInvariant();
                                        lastError = errMsg;

                                        if ((int)resp.StatusCode == 401 || (int)resp.StatusCode == 403 ||
                                            ((int)resp.StatusCode == 400 && (lower.Contains("api key") || lower.Contains("api_key_invalid"))))
                                        {
                                            invalidKey = true;
                                            break;
                                        }
                                        // 404 / 429 / 503 -> fail over to next API version / model / key
                                        break;
                                    }

                                    string text = ExtractCandidateText(ser, respBody);
                                    if (!string.IsNullOrWhiteSpace(text))
                                    {
                                        return new AiResult { Ok = true, Text = text.Trim(), Model = model };
                                    }
                                    lastError = "Empty response from Gemini model.";
                                }
                            }
                        }
                        catch (Exception ex)
                        {
                            lastError = ex.Message;
                        }
                    }
                }
            }

            return new AiResult { Ok = false, Code = "GENERATION_FAILED", Error = lastError };
        }

        private static string ExtractErrorMessage(JavaScriptSerializer ser, string json, string fallback)
        {
            try
            {
                Dictionary<string, object> obj = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (obj != null && obj.ContainsKey("error"))
                {
                    Dictionary<string, object> errObj = obj["error"] as Dictionary<string, object>;
                    if (errObj != null && errObj.ContainsKey("message") && errObj["message"] != null)
                    {
                        return errObj["message"].ToString();
                    }
                }
            }
            catch { }
            return fallback;
        }

        private static string ExtractCandidateText(JavaScriptSerializer ser, string json)
        {
            try
            {
                Dictionary<string, object> obj = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (obj == null || !obj.ContainsKey("candidates")) return null;
                object[] candidates = obj["candidates"] as object[];
                if (candidates == null || candidates.Length == 0) return null;
                Dictionary<string, object> first = candidates[0] as Dictionary<string, object>;
                if (first == null || !first.ContainsKey("content")) return null;
                Dictionary<string, object> content = first["content"] as Dictionary<string, object>;
                if (content == null || !content.ContainsKey("parts")) return null;
                object[] parts = content["parts"] as object[];
                if (parts == null || parts.Length == 0) return null;
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < parts.Length; i++)
                {
                    Dictionary<string, object> part = parts[i] as Dictionary<string, object>;
                    if (part != null && part.ContainsKey("text") && part["text"] != null)
                    {
                        sb.Append(part["text"].ToString());
                    }
                }
                return sb.ToString();
            }
            catch
            {
                return null;
            }
        }
    }

    // =========================================================================
    // 3B. AUTO-UPDATE ENGINE (GitHub Manifest + SHA256-Verified Self-Swap)
    // =========================================================================
    public class UpdateInfo
    {
        public string Version { get; set; }
        public string ReleasedAt { get; set; }
        public string Notes { get; set; }
        public string ExeUrl { get; set; }
        public string ZipUrl { get; set; }
        public string Sha256 { get; set; }
        public bool IsUpdateAvailable { get; set; }
        public string Error { get; set; }

        public UpdateInfo()
        {
            Version = "";
            ReleasedAt = "";
            Notes = "";
            ExeUrl = "";
            ZipUrl = "";
            Sha256 = "";
            IsUpdateAvailable = false;
            Error = "";
        }
    }

    internal static class UpdateEngine
    {
        public const string CurrentVersion = "2.8.12";
        public const string ManifestUrl = "https://raw.githubusercontent.com/khalifa-branding/ZenWrite/main/desktop-assistant/version.json";
        private static readonly HttpClient UpdateHttp = new HttpClient { Timeout = TimeSpan.FromSeconds(12) };

        static UpdateEngine()
        {
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
        }

        public static bool IsNewerVersion(string remoteVersion, string currentVersion)
        {
            try
            {
                string r = (remoteVersion ?? "").Trim().TrimStart('v', 'V');
                string c = (currentVersion ?? "").Trim().TrimStart('v', 'V');
                if (string.IsNullOrEmpty(r) || string.IsNullOrEmpty(c)) return false;

                Version rv;
                Version cv;
                if (!Version.TryParse(r, out rv) || !Version.TryParse(c, out cv)) return false;
                return rv.CompareTo(cv) > 0;
            }
            catch
            {
                return false;
            }
        }

        public static bool IsTrustedDownloadUrl(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return false;
            string u = url.Trim();
            return u.StartsWith("https://raw.githubusercontent.com/khalifa-branding/ZenWrite/", StringComparison.OrdinalIgnoreCase)
                || u.StartsWith("https://github.com/khalifa-branding/ZenWrite/", StringComparison.OrdinalIgnoreCase);
        }

        public static UpdateInfo ParseUpdateManifest(string json)
        {
            UpdateInfo info = new UpdateInfo();
            try
            {
                if (string.IsNullOrWhiteSpace(json))
                {
                    info.Error = "Empty update manifest.";
                    return info;
                }

                JavaScriptSerializer ser = new JavaScriptSerializer();
                Dictionary<string, object> dict = ser.Deserialize<Dictionary<string, object>>(json);
                if (dict == null)
                {
                    info.Error = "Invalid update manifest format.";
                    return info;
                }

                if (dict.ContainsKey("version") && dict["version"] != null) info.Version = dict["version"].ToString().Trim();
                if (dict.ContainsKey("releasedAt") && dict["releasedAt"] != null) info.ReleasedAt = dict["releasedAt"].ToString().Trim();
                if (dict.ContainsKey("notes") && dict["notes"] != null) info.Notes = dict["notes"].ToString().Trim();
                if (dict.ContainsKey("exeUrl") && dict["exeUrl"] != null) info.ExeUrl = dict["exeUrl"].ToString().Trim();
                if (dict.ContainsKey("zipUrl") && dict["zipUrl"] != null) info.ZipUrl = dict["zipUrl"].ToString().Trim();
                if (dict.ContainsKey("sha256") && dict["sha256"] != null) info.Sha256 = dict["sha256"].ToString().Trim().ToLowerInvariant();

                info.IsUpdateAvailable = IsNewerVersion(info.Version, CurrentVersion);
                return info;
            }
            catch (Exception ex)
            {
                info.Error = ex.Message;
                return info;
            }
        }

        public static async Task<UpdateInfo> CheckForUpdateAsync()
        {
            try
            {
                string cacheBusterUrl = ManifestUrl + "?t=" + DateTime.UtcNow.Ticks;
                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, cacheBusterUrl))
                {
                    req.Headers.Add("Cache-Control", "no-cache");
                    req.Headers.Add("User-Agent", "ZenWriteQuickAssist/" + CurrentVersion);

                    using (HttpResponseMessage resp = await UpdateHttp.SendAsync(req).ConfigureAwait(false))
                    {
                        string body = await resp.Content.ReadAsStringAsync().ConfigureAwait(false);
                        if (!resp.IsSuccessStatusCode)
                        {
                            return new UpdateInfo { Error = "HTTP " + (int)resp.StatusCode + ": " + resp.ReasonPhrase };
                        }
                        return ParseUpdateManifest(body);
                    }
                }
            }
            catch (Exception ex)
            {
                return new UpdateInfo { Error = ex.Message };
            }
        }

        private static string ComputeSha256Hex(string filePath)
        {
            using (FileStream fs = File.OpenRead(filePath))
            using (System.Security.Cryptography.SHA256 sha = System.Security.Cryptography.SHA256.Create())
            {
                byte[] hash = sha.ComputeHash(fs);
                StringBuilder sb = new StringBuilder(hash.Length * 2);
                for (int i = 0; i < hash.Length; i++)
                {
                    sb.Append(hash[i].ToString("x2"));
                }
                return sb.ToString();
            }
        }

        public static async Task<string> DownloadAndLaunchUpdaterAsync(UpdateInfo info, Action<string> onProgress)
        {
            try
            {
                if (info == null || !info.IsUpdateAvailable)
                    return "No newer version is available.";

                if (!IsTrustedDownloadUrl(info.ExeUrl))
                    return "Untrusted download URL blocked by security policy.";

                string currentExe = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(currentExe) || !File.Exists(currentExe))
                    return "Could not locate current executable path.";

                string targetDir = System.IO.Path.GetDirectoryName(currentExe);
                try
                {
                    string probe = System.IO.Path.Combine(targetDir, ".zw_write_probe_" + Guid.NewGuid().ToString("N"));
                    File.WriteAllText(probe, "ok");
                    File.Delete(probe);
                }
                catch
                {
                    return "Folder is read-only (" + targetDir + "). Download manually from GitHub.";
                }

                if (onProgress != null) onProgress("Downloading v" + info.Version + "...");

                string safeVer = Regex.Replace(info.Version ?? "new", @"[^0-9A-Za-z._-]", "");
                string stagedExe = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "ZenWriteQuickAssist_update_" + safeVer + ".exe");
                if (File.Exists(stagedExe))
                {
                    try { File.Delete(stagedExe); } catch { }
                }

                string downloadUrl = info.ExeUrl + "?t=" + DateTime.UtcNow.Ticks;
                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, downloadUrl))
                {
                    req.Headers.Add("Cache-Control", "no-cache");
                    req.Headers.Add("User-Agent", "ZenWriteQuickAssist/" + CurrentVersion);

                    using (HttpResponseMessage resp = await UpdateHttp.SendAsync(req).ConfigureAwait(false))
                    {
                        if (!resp.IsSuccessStatusCode)
                            return "Download failed: HTTP " + (int)resp.StatusCode;

                        byte[] bytes = await resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                        if (bytes == null || bytes.Length < 40960)
                            return "Downloaded file is incomplete or invalid.";

                        // Verify MZ PE header
                        if (bytes[0] != 0x4D || bytes[1] != 0x5A)
                            return "Downloaded file is not a valid Windows executable.";

                        File.WriteAllBytes(stagedExe, bytes);
                    }
                }

                if (onProgress != null) onProgress("Verifying SHA256 integrity...");
                if (!string.IsNullOrEmpty(info.Sha256))
                {
                    string actualHash = ComputeSha256Hex(stagedExe);
                    if (!string.Equals(actualHash, info.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        try { File.Delete(stagedExe); } catch { }
                        return "SHA256 verification failed. Update aborted for safety.";
                    }
                }

                if (onProgress != null) onProgress("Installing v" + info.Version + " & restarting...");

                int pid = Process.GetCurrentProcess().Id;
                string cmdPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zenwrite_apply_update.cmd");
                string[] scriptLines = new string[]
                {
                    "@echo off",
                    "setlocal",
                    "set \"PID=" + pid + "\"",
                    "set \"SRC=" + stagedExe + "\"",
                    "set \"DST=" + currentExe + "\"",
                    ":waitloop",
                    "tasklist /FI \"PID eq %PID%\" 2>nul | find /I \"%PID%\" >nul",
                    "if not errorlevel 1 (",
                    "  ping 127.0.0.1 -n 2 >nul",
                    "  goto waitloop",
                    ")",
                    "set /a TRIES=0",
                    ":copyloop",
                    "copy /Y \"%SRC%\" \"%DST%\" >nul 2>&1",
                    "if errorlevel 1 (",
                    "  set /a TRIES+=1",
                    "  if %TRIES% LSS 10 (",
                    "    ping 127.0.0.1 -n 2 >nul",
                    "    goto copyloop",
                    "  )",
                    "  goto cleanup",
                    ")",
                    "start \"\" \"%DST%\"",
                    ":cleanup",
                    "del /Q \"%SRC%\" >nul 2>&1",
                    "del /Q \"%~f0\" >nul 2>&1"
                };
                File.WriteAllLines(cmdPath, scriptLines, Encoding.ASCII);

                ProcessStartInfo psi = new ProcessStartInfo
                {
                    FileName = "cmd.exe",
                    Arguments = "/C \"" + cmdPath + "\"",
                    WindowStyle = ProcessWindowStyle.Hidden,
                    CreateNoWindow = true,
                    UseShellExecute = false
                };
                Process.Start(psi);
                return null;
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }
    }

    // =========================================================================
    // 4. SAFE CLIPBOARD HELPER (STA Retry Guard)
    // =========================================================================
    internal static class SafeClipboard
    {
        public static bool TryGetText(out string text)
        {
            text = "";
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    if (System.Windows.Clipboard.ContainsText())
                    {
                        text = System.Windows.Clipboard.GetText() ?? "";
                        return true;
                    }
                    return false;
                }
                catch
                {
                    Thread.Sleep(18);
                }
            }
            return false;
        }

        public static bool TrySetText(string text)
        {
            for (int i = 0; i < 6; i++)
            {
                try
                {
                    System.Windows.Clipboard.SetText(text ?? "");
                    return true;
                }
                catch
                {
                    Thread.Sleep(18);
                }
            }
            return false;
        }

        public static void RestoreIfSaved(TargetAppContext ctx)
        {
            if (ctx != null && ctx.HadClipboardText)
            {
                TrySetText(ctx.SavedClipboardText);
            }
        }
    }

    // =========================================================================
    // 5. FLOATING QUICK-ASSIST POPOVER WINDOW (Dark Matte Rounded WPF)
    // =========================================================================
    internal class QuickMenuWindow : Window
    {
        private readonly QuickAssistHost _host;
        private TargetAppContext _ctx;
        private Border _cardBorder;
        private StackPanel _rootPanel;
        private bool _showCase;
        private bool _showTranslate;
        private bool _showSaved;
        private bool _showCustom;
        private bool _caseFocusActive;
        private bool _langFocusActive;
        private bool _savedFocusActive;
        private string _currentMode; // "menu", "loading", "result"
        private string _activeAction;
        private string _activeActionLabel;
        private string _activeResult;
        private string _lastSteer;
        private string _lastTargetLang;
        private int _requestSeq;
        private bool _applying;
        private DateTime _openGuardUntilUtc;

        // Keyboard navigation state
        private int _selectedMenuIndex;
        private int _selectedCaseIndex;
        private int _selectedLangIndex;
        private int _selectedSavedIndex;
        private int _selectedResultBtn;
        private bool _isErrorResult;

        internal int SelectedMenuIndex { get { return _selectedMenuIndex; } }
        internal int SelectedCaseIndex { get { return _selectedCaseIndex; } }
        internal int SelectedLangIndex { get { return _selectedLangIndex; } }
        internal int SelectedSavedIndex { get { return _selectedSavedIndex; } }
        internal bool IsCaseExpanded { get { return _showCase; } }
        internal bool IsCaseFocusActive { get { return _caseFocusActive; } }
        internal bool IsTranslateExpanded { get { return _showTranslate; } }
        internal bool IsLangFocusActive { get { return _langFocusActive; } }
        internal bool IsSavedExpanded { get { return _showSaved; } }
        internal bool IsSavedFocusActive { get { return _savedFocusActive; } }
        internal int MenuEntryCount { get { return _menuEntries.Count; } }

        private List<SavedCommand> _testSavedCommands;
        internal void LoadSavedCommandsForTest(List<SavedCommand> cmds)
        {
            _testSavedCommands = cmds;
        }

        private List<SavedCommand> GetSavedCommands()
        {
            if (_testSavedCommands != null) return _testSavedCommands;
            if (_host != null && _host.CurrentSettings != null && _host.CurrentSettings.CustomCommands != null)
            {
                return _host.CurrentSettings.CustomCommands;
            }
            return new List<SavedCommand>();
        }

        private class MenuNavEntry
        {
            public string Id;
            public string Label;
            public bool Enabled;
            public System.Windows.Controls.Button Button;
            public Border AccentBar;
            public TextBlock LabelText;
            public TextBlock KeyHintText;
            public Action Invoke;
        }

        private readonly List<MenuNavEntry> _menuEntries = new List<MenuNavEntry>();
        private readonly List<System.Windows.Controls.Button> _caseChipButtons = new List<System.Windows.Controls.Button>();
        private readonly List<System.Windows.Controls.Button> _langChipButtons = new List<System.Windows.Controls.Button>();
        private readonly List<System.Windows.Controls.Button> _savedChipButtons = new List<System.Windows.Controls.Button>();
        private readonly List<System.Windows.Controls.Button> _resultActionButtons = new List<System.Windows.Controls.Button>();
        private readonly List<Action> _resultActionInvokers = new List<Action>();
        private ScrollViewer _previewScrollViewer;
        private System.Windows.Controls.TextBox _refineInputBox;
        private System.Windows.Controls.Button _copyResultBtn;

        private static readonly string[] CaseOptionLabels = new string[]
        {
            "lowercase", "UPPERCASE", "Title Case", "Sentence case"
        };

        private static readonly string[] CaseOptionIds = new string[]
        {
            "lower", "upper", "title", "sentence"
        };

        private static readonly string[] TranslateLanguages = new string[]
        {
            "English", "Spanish", "French", "German", "Arabic", "Hindi", "Japanese", "Chinese"
        };

        private class MenuItemDef
        {
            public string KeyHint;
            public string Id;
            public string Label;
            public bool RequiresText;
        }

        private static readonly MenuItemDef[] CoreItems = new MenuItemDef[]
        {
            new MenuItemDef { KeyHint = "1", Id = "improve", Label = "Improve my message", RequiresText = true },
            new MenuItemDef { KeyHint = "2", Id = "grammar", Label = "Fix spelling and grammar", RequiresText = true },
            new MenuItemDef { KeyHint = "3", Id = "rephrase", Label = "Rephrase", RequiresText = true },
            new MenuItemDef { KeyHint = "4", Id = "shorter", Label = "Make it shorter", RequiresText = true },
            new MenuItemDef { KeyHint = "5", Id = "longer", Label = "Make it longer", RequiresText = true },
            new MenuItemDef { KeyHint = "6", Id = "friendlier", Label = "Make it friendlier", RequiresText = true },
            new MenuItemDef { KeyHint = "7", Id = "formal", Label = "Make it more formal", RequiresText = true },
            new MenuItemDef { KeyHint = "8", Id = "clear-prompt", Label = "Turn into AI prompt", RequiresText = true }
        };

        // Pure helpers exposed for unit testing keyboard wrap & disabled-skip logic
        public static int StepEnabledIndex(bool[] enabledFlags, int currentIndex, int delta)
        {
            if (enabledFlags == null || enabledFlags.Length == 0) return -1;
            int count = enabledFlags.Length;
            int idx = currentIndex;
            if (idx < 0 || idx >= count)
            {
                idx = delta >= 0 ? -1 : 0;
            }
            for (int step = 0; step < count; step++)
            {
                idx = (idx + delta + count) % count;
                if (enabledFlags[idx]) return idx;
            }
            return -1;
        }

        public static int FirstEnabledIndex(bool[] enabledFlags)
        {
            if (enabledFlags == null) return -1;
            for (int i = 0; i < enabledFlags.Length; i++)
            {
                if (enabledFlags[i]) return i;
            }
            return -1;
        }

        public static int LastEnabledIndex(bool[] enabledFlags)
        {
            if (enabledFlags == null) return -1;
            for (int i = enabledFlags.Length - 1; i >= 0; i--)
            {
                if (enabledFlags[i]) return i;
            }
            return -1;
        }

        public QuickMenuWindow(QuickAssistHost host)
        {
            _host = host;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = true;
            Topmost = true;
            SizeToContent = SizeToContent.WidthAndHeight;
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI");
            Focusable = true;

            _rootPanel = new StackPanel();
            _cardBorder = new Border
            {
                CornerRadius = new CornerRadius(12),
                Background = BrushFromHex("#1F2326"),
                BorderBrush = BrushFromHex("#333940"),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(14),
                MinWidth = 286,
                MaxWidth = 380,
                Child = _rootPanel,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 24,
                    ShadowDepth = 6,
                    Opacity = 0.55
                }
            };

            Content = _cardBorder;
            Deactivated += OnWindowDeactivated;
            PreviewKeyDown += OnPreviewKeyDown;
            SourceInitialized += OnMenuSourceInitialized;
        }

        private void OnMenuSourceInitialized(object sender, EventArgs e)
        {
            HwndSource src = HwndSource.FromHwnd(new WindowInteropHelper(this).Handle);
            if (src != null) src.AddHook(MenuWndProc);
        }

        // Block Win32 system-menu mode (triggered by a lone Alt release) so arrows reach WPF
        private IntPtr MenuWndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            long wp = wParam.ToInt64();
            if (Native.IsMenuModeTrigger(msg, wp))
            {
                handled = true;
                return IntPtr.Zero;
            }
            if (msg == Native.WM_ENTERMENULOOP)
            {
                Native.EndMenu();
            }
            return IntPtr.Zero;
        }

        private static bool SupportsWriteReply(TargetAppContext ctx)
        {
            return ctx == null || ctx.Channel != "antigravity";
        }

        private void ClearSensitiveSnapshot()
        {
            if (_ctx != null)
            {
                _ctx.WindowImageBase64 = null;
                _ctx.WindowImageBytes = 0;
            }
        }

        public void ShowForContext(TargetAppContext ctx)
        {
            _ctx = ctx;
            _showCase = false;
            _showTranslate = false;
            _showSaved = false;
            bool hasText = ctx != null && !string.IsNullOrWhiteSpace(ctx.CapturedText);
            bool hasThread = ctx != null && (!string.IsNullOrWhiteSpace(ctx.ThreadContext) || !string.IsNullOrWhiteSpace(ctx.WindowImageBase64));
            _showCustom = !hasText && !hasThread;
            _caseFocusActive = false;
            _langFocusActive = false;
            _savedFocusActive = false;
            _selectedMenuIndex = 0;
            _selectedCaseIndex = 0;
            _selectedLangIndex = 0;
            _selectedSavedIndex = 0;
            _selectedResultBtn = 2;
            _isErrorResult = false;
            _activeAction = null;
            _activeActionLabel = null;
            _activeResult = null;
            _lastSteer = "";
            _lastTargetLang = "";
            _applying = false;
            _requestSeq++;
            _openGuardUntilUtc = DateTime.UtcNow.AddMilliseconds(280);

            RenderMenu();
            if (_showCustom && !SupportsWriteReply(ctx) && _menuEntries.Count > 0)
            {
                _selectedMenuIndex = _menuEntries.Count - 1;
                UpdateMenuVisualSelection();
            }

            Show();
            PositionNearCursor(ctx.CursorPos);

            IntPtr sourceHwnd = ctx != null ? ctx.Hwnd : IntPtr.Zero;
            EnsureForegroundAndFocus(sourceHwnd, _showCustom);

            // Re-verify Win32 + WPF keyboard focus once WPF finishes layout & activation
            Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!IsVisible) return;
                EnsureForegroundAndFocus(sourceHwnd, _showCustom);
            }), System.Windows.Threading.DispatcherPriority.Input);
        }

        internal void LoadContextForTest(TargetAppContext ctx)
        {
            _ctx = ctx;
            _showCase = false;
            _showTranslate = false;
            _showSaved = false;
            bool hasText = ctx != null && !string.IsNullOrWhiteSpace(ctx.CapturedText);
            bool hasThread = ctx != null && (!string.IsNullOrWhiteSpace(ctx.ThreadContext) || !string.IsNullOrWhiteSpace(ctx.WindowImageBase64));
            _showCustom = !hasText && !hasThread;
            _caseFocusActive = false;
            _langFocusActive = false;
            _savedFocusActive = false;
            _selectedMenuIndex = 0;
            _selectedCaseIndex = 0;
            _selectedLangIndex = 0;
            _selectedSavedIndex = 0;
            _selectedResultBtn = 2;
            _isErrorResult = false;
            RenderMenu();
        }

        private void EnsureForegroundAndFocus(IntPtr sourceHwnd, bool focusCustom)
        {
            IntPtr myHwnd = new WindowInteropHelper(this).Handle;
            Native.ForceForegroundWindow(myHwnd, sourceHwnd, () =>
            {
                Activate();
                if (focusCustom) FocusCustomInput();
                else FocusWindowRoot();
            });
            if (focusCustom) FocusCustomInput();
            else FocusWindowRoot();
        }

        private void PositionNearCursor(Native.POINT pt)
        {
            UpdateLayout();
            double monScale = Native.GetDpiScaleForPoint(pt.X, pt.Y);
            if (monScale < 0.75 || monScale > 4.0) monScale = 1.0;

            WinForms.Screen scr = WinForms.Screen.FromPoint(new System.Drawing.Point(pt.X, pt.Y));
            int workLeft = scr.WorkingArea.Left;
            int workTop = scr.WorkingArea.Top;
            int workRight = scr.WorkingArea.Right;
            int workBottom = scr.WorkingArea.Bottom;

            int wPx = (int)Math.Round((ActualWidth > 0 ? ActualWidth : 310) * monScale);
            int hPx = (int)Math.Round((ActualHeight > 0 ? ActualHeight : 380) * monScale);

            int leftPx = pt.X - (int)Math.Round(36.0 * monScale);
            int topPx = pt.Y - hPx + (int)Math.Round(10.0 * monScale);
            int padPx = (int)Math.Round(6.0 * monScale);

            if (topPx < workTop + padPx) topPx = pt.Y + (int)Math.Round(14.0 * monScale);
            if (topPx + hPx > workBottom - padPx) topPx = Math.Max(workTop + padPx, workBottom - hPx - padPx);
            if (leftPx + wPx > workRight - padPx) leftPx = workRight - wPx - padPx;
            if (leftPx < workLeft + padPx) leftPx = workLeft + padPx;

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero && IsVisible)
            {
                Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, leftPx, topPx, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
            else
            {
                Left = Math.Round(leftPx / monScale);
                Top = Math.Round(topPx / monScale);
            }
        }

        private void OnWindowDeactivated(object sender, EventArgs e)
        {
            if (!_applying && IsVisible && DateTime.UtcNow >= _openGuardUntilUtc)
            {
                CancelAndHide(false);
            }
        }

        internal void CancelAndHide(bool restoreFocusToTarget)
        {
            _requestSeq++;
            Hide();
            ClearSensitiveSnapshot();
            if (_ctx != null)
            {
                SafeClipboard.RestoreIfSaved(_ctx);
                if (restoreFocusToTarget && _ctx.Hwnd != IntPtr.Zero)
                {
                    IntPtr target = _ctx.Hwnd;
                    bool deselect = _ctx.WasWholeBox && !string.IsNullOrEmpty(_ctx.CapturedText);
                    Task.Run(() =>
                    {
                        Native.ForceForegroundWindow(target, IntPtr.Zero, null);
                        if (deselect)
                        {
                            Thread.Sleep(50);
                            Native.SendSingleKey(Native.VK_RIGHT);
                        }
                    });
                }
            }
        }

        private bool[] GetMenuEnabledFlags()
        {
            bool[] flags = new bool[_menuEntries.Count];
            for (int i = 0; i < _menuEntries.Count; i++) flags[i] = _menuEntries[i].Enabled;
            return flags;
        }

        private int FindMenuIndexById(string id)
        {
            for (int i = 0; i < _menuEntries.Count; i++)
            {
                if (_menuEntries[i].Id == id) return i;
            }
            return -1;
        }

        private void UpdateMenuVisualSelection()
        {
            string accentHex = _ctx != null ? _ctx.AccentHex : "#00A884";
            SolidColorBrush accentBrush = BrushFromHex(accentHex);
            SolidColorBrush selBg = BrushFromHex("#2E353D");
            SolidColorBrush normalLabel = BrushFromHex("#E6EDF3");
            SolidColorBrush disabledLabel = BrushFromHex("#5D6670");
            SolidColorBrush normalHint = BrushFromHex("#6E7781");
            SolidColorBrush disabledHint = BrushFromHex("#444B52");
            SolidColorBrush activeHint = BrushFromHex("#FFFFFF");

            for (int i = 0; i < _menuEntries.Count; i++)
            {
                MenuNavEntry entry = _menuEntries[i];
                bool isSel = !_langFocusActive && entry.Enabled && i == _selectedMenuIndex;
                entry.Button.Background = isSel ? selBg : System.Windows.Media.Brushes.Transparent;
                if (entry.AccentBar != null)
                {
                    entry.AccentBar.Background = isSel ? accentBrush : System.Windows.Media.Brushes.Transparent;
                }
                if (entry.LabelText != null)
                {
                    entry.LabelText.Foreground = isSel ? System.Windows.Media.Brushes.White : (entry.Enabled ? normalLabel : disabledLabel);
                }
                if (entry.KeyHintText != null)
                {
                    entry.KeyHintText.Foreground = isSel ? activeHint : (entry.Enabled ? normalHint : disabledHint);
                }
            }
        }

        private void UpdateCaseChipSelection()
        {
            UpdateChipListSelection(_caseChipButtons, _caseFocusActive, _selectedCaseIndex);
        }

        private void UpdateLangChipSelection()
        {
            UpdateChipListSelection(_langChipButtons, _langFocusActive, _selectedLangIndex);
        }

        private void UpdateSavedChipSelection()
        {
            UpdateChipListSelection(_savedChipButtons, _savedFocusActive, _selectedSavedIndex);
        }

        private void UpdateChipListSelection(List<System.Windows.Controls.Button> chips, bool focusActive, int selectedIndex)
        {
            string accentHex = _ctx != null ? _ctx.AccentHex : "#00A884";
            SolidColorBrush accentBrush = BrushFromHex(accentHex);
            SolidColorBrush normalBorder = BrushFromHex("#333940");
            SolidColorBrush normalBg = BrushFromHex("#16191B");
            SolidColorBrush selBg = BrushFromHex("#2B323A");

            for (int i = 0; i < chips.Count; i++)
            {
                bool isSel = focusActive && i == selectedIndex;
                chips[i].BorderBrush = isSel ? accentBrush : normalBorder;
                chips[i].Background = isSel ? selBg : normalBg;
            }
        }

        private void UpdateResultButtonSelection()
        {
            string accentHex = _ctx != null ? _ctx.AccentHex : "#00A884";
            SolidColorBrush accentBrush = BrushFromHex(accentHex);
            SolidColorBrush normalBorder = BrushFromHex("#333940");
            SolidColorBrush normalBg = BrushFromHex("#16191B");
            SolidColorBrush selBg = BrushFromHex("#2B323A");
            bool inRefine = _refineInputBox != null && _refineInputBox.IsKeyboardFocusWithin;

            for (int i = 0; i < _resultActionButtons.Count; i++)
            {
                System.Windows.Controls.Button btn = _resultActionButtons[i];
                bool isPrimary = i == _resultActionButtons.Count - 1;
                bool isSel = !inRefine && i == _selectedResultBtn;

                if (isPrimary)
                {
                    btn.BorderThickness = new Thickness(isSel ? 1.5 : 0);
                    btn.BorderBrush = isSel ? System.Windows.Media.Brushes.White : System.Windows.Media.Brushes.Transparent;
                }
                else
                {
                    btn.BorderThickness = new Thickness(1);
                    btn.BorderBrush = isSel ? accentBrush : normalBorder;
                    btn.Background = isSel ? selBg : normalBg;
                }
            }
        }

        private int FindVerticalCaseChip(int currentIndex, int direction)
        {
            return FindVerticalChip(_caseChipButtons, currentIndex, direction, 2);
        }

        private int FindVerticalLangChip(int currentIndex, int direction)
        {
            return FindVerticalChip(_langChipButtons, currentIndex, direction, 3);
        }

        private int FindVerticalSavedChip(int currentIndex, int direction)
        {
            return FindVerticalChip(_savedChipButtons, currentIndex, direction, 2);
        }

        private int FindVerticalChip(List<System.Windows.Controls.Button> chips, int currentIndex, int direction, int approxCols)
        {
            if (chips.Count == 0 || currentIndex < 0 || currentIndex >= chips.Count) return -1;
            try
            {
                System.Windows.Controls.Button curBtn = chips[currentIndex];
                System.Windows.Point curPt = curBtn.TranslatePoint(new System.Windows.Point(curBtn.ActualWidth / 2.0, curBtn.ActualHeight / 2.0), _rootPanel);

                int bestIdx = -1;
                double bestRowDist = double.MaxValue;
                double bestColDist = double.MaxValue;

                for (int i = 0; i < chips.Count; i++)
                {
                    if (i == currentIndex) continue;
                    System.Windows.Controls.Button b = chips[i];
                    System.Windows.Point p = b.TranslatePoint(new System.Windows.Point(b.ActualWidth / 2.0, b.ActualHeight / 2.0), _rootPanel);
                    double dy = p.Y - curPt.Y;
                    if (direction > 0 && dy <= 6.0) continue;
                    if (direction < 0 && dy >= -6.0) continue;

                    double rowDist = Math.Abs(dy);
                    double colDist = Math.Abs(p.X - curPt.X);
                    if (rowDist < bestRowDist - 6.0 || (Math.Abs(rowDist - bestRowDist) <= 6.0 && colDist < bestColDist))
                    {
                        bestRowDist = rowDist;
                        bestColDist = colDist;
                        bestIdx = i;
                    }
                }
                return bestIdx;
            }
            catch
            {
                int fallback = currentIndex + (direction > 0 ? approxCols : -approxCols);
                return (fallback >= 0 && fallback < chips.Count) ? fallback : -1;
            }
        }

        private void MoveMenuSelection(int delta)
        {
            bool[] flags = GetMenuEnabledFlags();
            int next = StepEnabledIndex(flags, _selectedMenuIndex, delta);
            if (next >= 0)
            {
                _selectedMenuIndex = next;
                UpdateMenuVisualSelection();
            }
        }

        private void FocusWindowRoot()
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                Native.SetFocus(hwnd);
            }
            Focus();
            Keyboard.Focus(this);
        }

        private void OnPreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) == ModifierKeys.Shift;
            bool alt = (Keyboard.Modifiers & ModifierKeys.Alt) == ModifierKeys.Alt;
            if (HandleKey(e.Key, e.SystemKey, shift, alt))
            {
                e.Handled = true;
            }
        }

        internal bool HandleKey(Key rawKey, Key systemKey, bool shift, bool alt)
        {
            Key key = (rawKey == Key.System) ? systemKey : rawKey;
            if (alt && key == Key.F4) return false;

            bool inTextBox = Keyboard.FocusedElement is System.Windows.Controls.TextBox;

            // Handle Escape cleanly across every view & text input
            if (key == Key.Escape)
            {
                if (inTextBox)
                {
                    if (_currentMode == "menu")
                    {
                        bool hasTextNow = _ctx != null && !string.IsNullOrWhiteSpace(_ctx.CapturedText);
                        bool hasAnyOther = hasTextNow || SupportsWriteReply(_ctx);
                        if (hasAnyOther && _showCustom)
                        {
                            _showCustom = false;
                            RenderMenu();
                            if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                            FocusWindowRoot();
                            return true;
                        }
                    }
                    else if (_currentMode == "result")
                    {
                        FocusWindowRoot();
                        UpdateResultButtonSelection();
                        return true;
                    }
                }
                if (_currentMode == "menu" && (_caseFocusActive || _langFocusActive || _savedFocusActive))
                {
                    _caseFocusActive = false;
                    _showCase = false;
                    _langFocusActive = false;
                    _showTranslate = false;
                    _savedFocusActive = false;
                    _showSaved = false;
                    RenderMenu();
                    if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                    return true;
                }
                CancelAndHide(true);
                return true;
            }

            // Allow arrow-key escape out of TextBoxes cleanly without hijacking normal typing
            if (inTextBox)
            {
                if (key == Key.Up)
                {
                    if (_currentMode == "menu")
                    {
                        bool hasTextNow = _ctx != null && !string.IsNullOrWhiteSpace(_ctx.CapturedText);
                        if (hasTextNow || SupportsWriteReply(_ctx))
                        {
                            FocusWindowRoot();
                            UpdateMenuVisualSelection();
                            return true;
                        }
                    }
                    else if (_currentMode == "result")
                    {
                        FocusWindowRoot();
                        UpdateResultButtonSelection();
                        return true;
                    }
                }
                else if (key == Key.Down)
                {
                    if (_currentMode == "menu")
                    {
                        bool hasTextNow = _ctx != null && !string.IsNullOrWhiteSpace(_ctx.CapturedText);
                        if (hasTextNow || SupportsWriteReply(_ctx))
                        {
                            FocusWindowRoot();
                            MoveMenuSelection(1);
                            return true;
                        }
                    }
                    else if (_currentMode == "result")
                    {
                        FocusWindowRoot();
                        UpdateResultButtonSelection();
                        return true;
                    }
                }
                else if (key == Key.Tab && _currentMode == "result")
                {
                    FocusWindowRoot();
                    if (_resultActionButtons.Count > 0)
                    {
                        _selectedResultBtn = shift ? 0 : (_resultActionButtons.Count - 1);
                        UpdateResultButtonSelection();
                    }
                    return true;
                }
                return false;
            }

            // -----------------------------------------------------------------
            // MODE 1: MAIN MENU + TRANSLATE CHIPS NAVIGATION
            // -----------------------------------------------------------------
            if (_currentMode == "menu")
            {
                bool hasText = _ctx != null && !string.IsNullOrWhiteSpace(_ctx.CapturedText);

                // Sub-mode: Navigating Change case chips with arrows
                if (_showCase && _caseFocusActive && _caseChipButtons.Count > 0)
                {
                    int n = _caseChipButtons.Count;
                    if (key == Key.Right || (key == Key.Tab && !shift))
                    {
                        _selectedCaseIndex = (_selectedCaseIndex + 1) % n;
                        UpdateCaseChipSelection();
                        return true;
                    }
                    if (key == Key.Left || (key == Key.Tab && shift))
                    {
                        _selectedCaseIndex = (_selectedCaseIndex - 1 + n) % n;
                        UpdateCaseChipSelection();
                        return true;
                    }
                    if (key == Key.Down)
                    {
                        int below = FindVerticalCaseChip(_selectedCaseIndex, 1);
                        if (below >= 0)
                        {
                            _selectedCaseIndex = below;
                            UpdateCaseChipSelection();
                        }
                        else
                        {
                            // Step down out of case grid to Translate / Custom row
                            _caseFocusActive = false;
                            MoveMenuSelection(1);
                            UpdateCaseChipSelection();
                        }
                        return true;
                    }
                    if (key == Key.Up)
                    {
                        int above = FindVerticalCaseChip(_selectedCaseIndex, -1);
                        if (above >= 0)
                        {
                            _selectedCaseIndex = above;
                            UpdateCaseChipSelection();
                        }
                        else
                        {
                            // Step back up to Change case row
                            _caseFocusActive = false;
                            UpdateMenuVisualSelection();
                            UpdateCaseChipSelection();
                        }
                        return true;
                    }
                    if (key == Key.Back)
                    {
                        _caseFocusActive = false;
                        _showCase = false;
                        RenderMenu();
                        if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                        return true;
                    }
                    if (key == Key.Enter || key == Key.Space)
                    {
                        ApplyCaseChange(CaseOptionIds[_selectedCaseIndex]);
                        return true;
                    }
                }

                // Sub-mode: Navigating Translate language chips with arrows
                if (_showTranslate && _langFocusActive && _langChipButtons.Count > 0)
                {
                    int n = _langChipButtons.Count;
                    if (key == Key.Right || (key == Key.Tab && !shift))
                    {
                        _selectedLangIndex = (_selectedLangIndex + 1) % n;
                        UpdateLangChipSelection();
                        return true;
                    }
                    if (key == Key.Left || (key == Key.Tab && shift))
                    {
                        _selectedLangIndex = (_selectedLangIndex - 1 + n) % n;
                        UpdateLangChipSelection();
                        return true;
                    }
                    if (key == Key.Down)
                    {
                        int below = FindVerticalLangChip(_selectedLangIndex, 1);
                        if (below >= 0)
                        {
                            _selectedLangIndex = below;
                            UpdateLangChipSelection();
                        }
                        else
                        {
                            // Step down out of language grid to Custom instruction row
                            _langFocusActive = false;
                            MoveMenuSelection(1);
                            UpdateLangChipSelection();
                        }
                        return true;
                    }
                    if (key == Key.Up)
                    {
                        int above = FindVerticalLangChip(_selectedLangIndex, -1);
                        if (above >= 0)
                        {
                            _selectedLangIndex = above;
                            UpdateLangChipSelection();
                        }
                        else
                        {
                            // Step back up to Translate row
                            _langFocusActive = false;
                            UpdateMenuVisualSelection();
                            UpdateLangChipSelection();
                        }
                        return true;
                    }
                    if (key == Key.Back)
                    {
                        _langFocusActive = false;
                        _showTranslate = false;
                        RenderMenu();
                        if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                        return true;
                    }
                    if (key == Key.Enter || key == Key.Space)
                    {
                        string lang = TranslateLanguages[_selectedLangIndex];
                        RunAction("translate", "Translate to " + lang, "", lang, false);
                        return true;
                    }
                }

                // Sub-mode: Navigating Saved Custom Commands chips with arrows
                List<SavedCommand> activeSavedCmds = GetSavedCommands();
                if (_showSaved && _savedFocusActive && _savedChipButtons.Count > 0 && activeSavedCmds.Count > 0)
                {
                    int n = _savedChipButtons.Count;
                    if (key == Key.Right || (key == Key.Tab && !shift))
                    {
                        _selectedSavedIndex = (_selectedSavedIndex + 1) % n;
                        UpdateSavedChipSelection();
                        return true;
                    }
                    if (key == Key.Left || (key == Key.Tab && shift))
                    {
                        _selectedSavedIndex = (_selectedSavedIndex - 1 + n) % n;
                        UpdateSavedChipSelection();
                        return true;
                    }
                    if (key == Key.Down)
                    {
                        int below = FindVerticalSavedChip(_selectedSavedIndex, 1);
                        if (below >= 0)
                        {
                            _selectedSavedIndex = below;
                            UpdateSavedChipSelection();
                        }
                        else
                        {
                            _savedFocusActive = false;
                            MoveMenuSelection(1);
                            UpdateSavedChipSelection();
                        }
                        return true;
                    }
                    if (key == Key.Up)
                    {
                        int above = FindVerticalSavedChip(_selectedSavedIndex, -1);
                        if (above >= 0)
                        {
                            _selectedSavedIndex = above;
                            UpdateSavedChipSelection();
                        }
                        else
                        {
                            _savedFocusActive = false;
                            UpdateMenuVisualSelection();
                            UpdateSavedChipSelection();
                        }
                        return true;
                    }
                    if (key == Key.Back)
                    {
                        _savedFocusActive = false;
                        _showSaved = false;
                        RenderMenu();
                        if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                        return true;
                    }
                    if (key == Key.Enter || key == Key.Space)
                    {
                        int cmdIdx = Math.Max(0, Math.Min(_selectedSavedIndex, activeSavedCmds.Count - 1));
                        SavedCommand cmd = activeSavedCmds[cmdIdx];
                        RunAction("custom", cmd.Label, cmd.Prompt, "", false);
                        return true;
                    }
                }

                // Vertical arrow / Tab / Home / End navigation in main menu
                if (key == Key.Down || (key == Key.Tab && !shift))
                {
                    if (_showCase && _selectedMenuIndex >= 0 && _selectedMenuIndex < _menuEntries.Count && _menuEntries[_selectedMenuIndex].Id == "change-case" && _caseChipButtons.Count > 0)
                    {
                        _caseFocusActive = true;
                        _selectedCaseIndex = 0;
                        UpdateMenuVisualSelection();
                        UpdateCaseChipSelection();
                        return true;
                    }
                    if (_showTranslate && _selectedMenuIndex >= 0 && _selectedMenuIndex < _menuEntries.Count && _menuEntries[_selectedMenuIndex].Id == "translate" && _langChipButtons.Count > 0)
                    {
                        _langFocusActive = true;
                        _selectedLangIndex = 0;
                        UpdateMenuVisualSelection();
                        UpdateLangChipSelection();
                        return true;
                    }
                    if (_showSaved && _selectedMenuIndex >= 0 && _selectedMenuIndex < _menuEntries.Count && _menuEntries[_selectedMenuIndex].Id == "saved-commands" && _savedChipButtons.Count > 0)
                    {
                        _savedFocusActive = true;
                        _selectedSavedIndex = 0;
                        UpdateMenuVisualSelection();
                        UpdateSavedChipSelection();
                        return true;
                    }
                    if (_showCustom && _customInputBox != null && _selectedMenuIndex >= 0 && _selectedMenuIndex < _menuEntries.Count && _menuEntries[_selectedMenuIndex].Id == "custom")
                    {
                        FocusCustomInput();
                        return true;
                    }
                    MoveMenuSelection(1);
                    return true;
                }
                if (key == Key.Up || (key == Key.Tab && shift))
                {
                    MoveMenuSelection(-1);
                    return true;
                }
                if (key == Key.Home)
                {
                    int first = FirstEnabledIndex(GetMenuEnabledFlags());
                    if (first >= 0) { _selectedMenuIndex = first; UpdateMenuVisualSelection(); }
                    return true;
                }
                if (key == Key.End)
                {
                    int last = LastEnabledIndex(GetMenuEnabledFlags());
                    if (last >= 0) { _selectedMenuIndex = last; UpdateMenuVisualSelection(); }
                    return true;
                }
                if (key == Key.Right)
                {
                    if (_selectedMenuIndex >= 0 && _selectedMenuIndex < _menuEntries.Count)
                    {
                        MenuNavEntry cur = _menuEntries[_selectedMenuIndex];
                        if (cur.Id == "change-case" && hasText)
                        {
                            _showCase = true;
                            _showTranslate = false;
                            _showSaved = false;
                            _showCustom = false;
                            _langFocusActive = false;
                            _savedFocusActive = false;
                            _caseFocusActive = true;
                            _selectedCaseIndex = 0;
                            RenderMenu();
                            if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                            return true;
                        }
                        if (cur.Id == "translate" && hasText)
                        {
                            _showTranslate = true;
                            _showCase = false;
                            _showSaved = false;
                            _showCustom = false;
                            _caseFocusActive = false;
                            _savedFocusActive = false;
                            _langFocusActive = true;
                            _selectedLangIndex = 0;
                            RenderMenu();
                            if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                            return true;
                        }
                        if (cur.Id == "saved-commands" && activeSavedCmds.Count > 0)
                        {
                            _showSaved = true;
                            _showCase = false;
                            _showTranslate = false;
                            _showCustom = false;
                            _caseFocusActive = false;
                            _langFocusActive = false;
                            _savedFocusActive = true;
                            _selectedSavedIndex = 0;
                            RenderMenu();
                            if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                            return true;
                        }
                        if (cur.Id == "custom")
                        {
                            _showCustom = true;
                            _showCase = false;
                            _showTranslate = false;
                            _showSaved = false;
                            _caseFocusActive = false;
                            _langFocusActive = false;
                            _savedFocusActive = false;
                            RenderMenu();
                            if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                            FocusCustomInput();
                            return true;
                        }
                    }
                }
                if (key == Key.Left)
                {
                    if (_showCase || _showTranslate || _showSaved || _showCustom)
                    {
                        _showCase = false;
                        _showTranslate = false;
                        _showSaved = false;
                        _showCustom = false;
                        _caseFocusActive = false;
                        _langFocusActive = false;
                        _savedFocusActive = false;
                        RenderMenu();
                        if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                        return true;
                    }
                }
                if (key == Key.Enter || key == Key.Space)
                {
                    if (_selectedMenuIndex >= 0 && _selectedMenuIndex < _menuEntries.Count && _menuEntries[_selectedMenuIndex].Enabled)
                    {
                        _menuEntries[_selectedMenuIndex].Invoke();
                        return true;
                    }
                }

                // Direct 'S' shortcut for Saved Custom Commands
                if (key == Key.S && activeSavedCmds.Count > 0)
                {
                    _showSaved = !_showSaved;
                    _showCase = false;
                    _showTranslate = false;
                    _showCustom = false;
                    _caseFocusActive = false;
                    _langFocusActive = false;
                    _savedFocusActive = _showSaved;
                    int sIdx = FindMenuIndexById("saved-commands");
                    if (sIdx >= 0) _selectedMenuIndex = sIdx;
                    _selectedSavedIndex = 0;
                    RenderMenu();
                    if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                    return true;
                }

                // Direct 'C' shortcut for Change case (instant offline transform)
                if (key == Key.C && hasText)
                {
                    _showCase = !_showCase;
                    _showTranslate = false;
                    _showSaved = false;
                    _showCustom = false;
                    _langFocusActive = false;
                    _savedFocusActive = false;
                    _caseFocusActive = _showCase;
                    int cIdx = FindMenuIndexById("change-case");
                    if (cIdx >= 0) _selectedMenuIndex = cIdx;
                    _selectedCaseIndex = 0;
                    RenderMenu();
                    if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                    return true;
                }

                // Direct 'R' shortcut for Write a reply (WhatsApp / Email / Chat apps)
                if (key == Key.R && SupportsWriteReply(_ctx))
                {
                    int replyIdx = FindMenuIndexById("write-reply");
                    if (replyIdx >= 0) _selectedMenuIndex = replyIdx;
                    RunAction("write-reply", "Write a reply", "", "", false);
                    return true;
                }

                // Direct digit shortcuts (1-8 actions, 9 Translate, 0 Custom)
                string digit = KeyToDigit(key);
                if (digit != null)
                {
                    if (digit == "0")
                    {
                        _showCustom = !_showCustom;
                        _showCase = false;
                        _showTranslate = false;
                        _showSaved = false;
                        _caseFocusActive = false;
                        _langFocusActive = false;
                        _savedFocusActive = false;
                        int customIdx = FindMenuIndexById("custom");
                        if (customIdx >= 0) _selectedMenuIndex = customIdx;
                        RenderMenu();
                        if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                        if (_showCustom) FocusCustomInput();
                        return true;
                    }
                    if (digit == "9" && hasText)
                    {
                        _showTranslate = !_showTranslate;
                        _showCase = false;
                        _showSaved = false;
                        _showCustom = false;
                        _caseFocusActive = false;
                        _savedFocusActive = false;
                        _langFocusActive = _showTranslate;
                        int trIdx = FindMenuIndexById("translate");
                        if (trIdx >= 0) _selectedMenuIndex = trIdx;
                        _selectedLangIndex = 0;
                        RenderMenu();
                        if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                        return true;
                    }
                    for (int i = 0; i < CoreItems.Length; i++)
                    {
                        if (CoreItems[i].KeyHint == digit)
                        {
                            if (!CoreItems[i].RequiresText || hasText)
                            {
                                int idx = FindMenuIndexById(CoreItems[i].Id);
                                if (idx >= 0) _selectedMenuIndex = idx;
                                RunAction(CoreItems[i].Id, CoreItems[i].Label, "", "", false);
                                return true;
                            }
                            return false;
                        }
                    }
                }
                return false;
            }

            // -----------------------------------------------------------------
            // MODE 2: LOADING (Allow Backspace / Left to cancel back to menu)
            // -----------------------------------------------------------------
            if (_currentMode == "loading")
            {
                if (key == Key.Back || key == Key.Left)
                {
                    _requestSeq++;
                    RenderMenu();
                    if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                    return true;
                }
                return false;
            }

            // -----------------------------------------------------------------
            // MODE 3: RESULT / ERROR PREVIEW NAVIGATION
            // -----------------------------------------------------------------
            if (_currentMode == "result")
            {
                if (key == Key.Back)
                {
                    _requestSeq++;
                    RenderMenu();
                    if (IsVisible) PositionNearCursor(_ctx.CursorPos);
                    return true;
                }

                // Horizontal arrows & Tab cycle action buttons
                if (_resultActionButtons.Count > 0)
                {
                    if (key == Key.Left || (key == Key.Tab && shift))
                    {
                        _selectedResultBtn = (_selectedResultBtn - 1 + _resultActionButtons.Count) % _resultActionButtons.Count;
                        UpdateResultButtonSelection();
                        return true;
                    }
                    if (key == Key.Right || (key == Key.Tab && !shift))
                    {
                        _selectedResultBtn = (_selectedResultBtn + 1) % _resultActionButtons.Count;
                        UpdateResultButtonSelection();
                        return true;
                    }
                    if (key == Key.Enter || key == Key.Space)
                    {
                        if (_selectedResultBtn >= 0 && _selectedResultBtn < _resultActionInvokers.Count)
                        {
                            _resultActionInvokers[_selectedResultBtn]();
                        }
                        return true;
                    }
                }

                // Up / Down / PageUp / PageDown scroll preview text (or jump into Refine box)
                if (_previewScrollViewer != null)
                {
                    if (key == Key.Up)
                    {
                        _previewScrollViewer.ScrollToVerticalOffset(Math.Max(0, _previewScrollViewer.VerticalOffset - 28));
                        return true;
                    }
                    if (key == Key.Down)
                    {
                        bool atBottom = _previewScrollViewer.ScrollableHeight <= 1 || _previewScrollViewer.VerticalOffset >= _previewScrollViewer.ScrollableHeight - 2;
                        if (atBottom && _refineInputBox != null)
                        {
                            _refineInputBox.Focus();
                            Keyboard.Focus(_refineInputBox);
                        }
                        else
                        {
                            _previewScrollViewer.ScrollToVerticalOffset(_previewScrollViewer.VerticalOffset + 28);
                        }
                        return true;
                    }
                    if (key == Key.PageUp)
                    {
                        _previewScrollViewer.PageUp();
                        return true;
                    }
                    if (key == Key.PageDown)
                    {
                        _previewScrollViewer.PageDown();
                        return true;
                    }
                }

                // '/' focuses Refine box directly
                if ((key == Key.OemQuestion || key == Key.Divide) && _refineInputBox != null)
                {
                    _refineInputBox.Focus();
                    Keyboard.Focus(_refineInputBox);
                    return true;
                }

                if (!_isErrorResult && !string.IsNullOrEmpty(_activeResult))
                {
                    if (key == Key.R)
                    {
                        RunAction(_activeAction, _activeActionLabel, _lastSteer, _lastTargetLang, true);
                        return true;
                    }
                    else if (key == Key.C)
                    {
                        SafeClipboard.TrySetText(_activeResult);
                        if (_copyResultBtn != null) _copyResultBtn.Content = "Copied!";
                        return true;
                    }
                }
            }
            return false;
        }

        private static string KeyToDigit(Key key)
        {
            if (key >= Key.D0 && key <= Key.D9) return ((int)(key - Key.D0)).ToString();
            if (key >= Key.NumPad0 && key <= Key.NumPad9) return ((int)(key - Key.NumPad0)).ToString();
            return null;
        }

        private System.Windows.Controls.TextBox _customInputBox;

        private void FocusCustomInput()
        {
            if (_customInputBox != null)
            {
                _customInputBox.Focus();
                Keyboard.Focus(_customInputBox);
            }
        }

        private void ApplyCaseChange(string mode)
        {
            string source = (_ctx != null ? _ctx.CapturedText : "") ?? "";
            if (string.IsNullOrEmpty(source)) return;
            string converted = TextCaseConverter.Convert(source, mode);
            ApplyResultToTarget(converted);
        }

        private void RenderMenu()
        {
            _currentMode = "menu";
            _rootPanel.Children.Clear();
            _menuEntries.Clear();
            _caseChipButtons.Clear();
            _langChipButtons.Clear();
            _savedChipButtons.Clear();
            _resultActionButtons.Clear();
            _resultActionInvokers.Clear();
            _previewScrollViewer = null;
            _refineInputBox = null;
            _copyResultBtn = null;
            _customInputBox = null;

            bool hasText = _ctx != null && !string.IsNullOrWhiteSpace(_ctx.CapturedText);
            string accentHex = _ctx != null ? _ctx.AccentHex : "#00A884";
            SolidColorBrush accentBrush = BrushFromHex(accentHex);

            // Compact top header bar
            DockPanel header = new DockPanel { Margin = new Thickness(14, 10, 10, 6) };
            StackPanel rightControls = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            DockPanel.SetDock(rightControls, Dock.Right);

            Border badge = new Border
            {
                Background = BrushFromHex("#16191B"),
                BorderBrush = BrushFromHex("#323840"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(7, 2, 7, 2),
                Margin = new Thickness(0, 0, 6, 0),
                VerticalAlignment = VerticalAlignment.Center,
                Child = new TextBlock
                {
                    Text = _ctx != null ? _ctx.AppName : "Desktop",
                    FontSize = 10.5,
                    Foreground = BrushFromHex("#A8B2BC")
                }
            };
            rightControls.Children.Add(badge);

            System.Windows.Controls.Button gearBtn = MakeIconButton("\u2699", "Settings");
            gearBtn.Click += (s, e) =>
            {
                _applying = true;
                Hide();
                ClearSensitiveSnapshot();
                _host.OpenSettingsWindow();
            };
            rightControls.Children.Add(gearBtn);

            System.Windows.Controls.Button closeBtn = MakeIconButton("\u00D7", "Close (Esc)");
            closeBtn.Click += (s, e) => CancelAndHide(true);
            rightControls.Children.Add(closeBtn);
            header.Children.Add(rightControls);

            StackPanel titleRow = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            titleRow.Children.Add(new TextBlock
            {
                Text = "\u2728 ZenWrite",
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = accentBrush,
                VerticalAlignment = VerticalAlignment.Center
            });
            header.Children.Add(titleRow);
            _rootPanel.Children.Add(header);

            bool hasThread = _ctx != null && (!string.IsNullOrWhiteSpace(_ctx.ThreadContext) || !string.IsNullOrWhiteSpace(_ctx.WindowImageBase64));
            if (SupportsWriteReply(_ctx))
            {
                MenuNavEntry replyEntry = AddMenuRow(
                    "write-reply",
                    "Write a reply",
                    "R",
                    true,
                    hasThread || !hasText,
                    () => RunAction("write-reply", "Write a reply", "", "", false));
                _rootPanel.Children.Add(replyEntry.Button);
            }

            // Core 8 Quick Actions
            for (int i = 0; i < CoreItems.Length; i++)
            {
                MenuItemDef item = CoreItems[i];
                bool enabled = !item.RequiresText || hasText;
                MenuItemDef captured = item;
                Action invoke = () => RunAction(captured.Id, captured.Label, "", "", false);
                MenuNavEntry entry = AddMenuRow(item.Id, item.Label, item.KeyHint, enabled, item.Id == "clear-prompt" && hasText && _ctx.Channel == "antigravity", invoke);
                _rootPanel.Children.Add(entry.Button);
            }

            // Divider
            _rootPanel.Children.Add(new Border
            {
                Height = 1,
                Background = BrushFromHex("#2E343A"),
                Margin = new Thickness(14, 5, 14, 5)
            });

            // Change case toggle row (instant offline transform)
            Action toggleCase = () =>
            {
                _showCase = !_showCase;
                _showTranslate = false;
                _showSaved = false;
                _showCustom = false;
                _langFocusActive = false;
                _savedFocusActive = false;
                _caseFocusActive = _showCase;
                _selectedCaseIndex = 0;
                int caseIdx = FindMenuIndexById("change-case");
                if (caseIdx >= 0) _selectedMenuIndex = caseIdx;
                RenderMenu();
                PositionNearCursor(_ctx.CursorPos);
            };
            MenuNavEntry caseEntry = AddMenuRow("change-case", "Change case  " + (_showCase ? "\u25BE" : "\u25B8"), "C", hasText, false, toggleCase);
            _rootPanel.Children.Add(caseEntry.Button);

            if (_showCase && hasText)
            {
                WrapPanel caseWrap = new WrapPanel { Margin = new Thickness(14, 4, 14, 6), MaxWidth = 286 };
                for (int i = 0; i < CaseOptionLabels.Length; i++)
                {
                    int chipIdx = i;
                    string label = CaseOptionLabels[i];
                    string modeId = CaseOptionIds[i];
                    System.Windows.Controls.Button chip = MakeChipButton(label);
                    chip.MouseEnter += (s, e) =>
                    {
                        _caseFocusActive = true;
                        _selectedCaseIndex = chipIdx;
                        UpdateMenuVisualSelection();
                        UpdateCaseChipSelection();
                    };
                    chip.Click += (s, e) => ApplyCaseChange(modeId);
                    _caseChipButtons.Add(chip);
                    caseWrap.Children.Add(chip);
                }
                _rootPanel.Children.Add(caseWrap);
            }

            // Translate toggle row
            Action toggleTranslate = () =>
            {
                _showTranslate = !_showTranslate;
                _showCase = false;
                _showSaved = false;
                _showCustom = false;
                _caseFocusActive = false;
                _savedFocusActive = false;
                _langFocusActive = _showTranslate;
                _selectedLangIndex = 0;
                int trIdx = FindMenuIndexById("translate");
                if (trIdx >= 0) _selectedMenuIndex = trIdx;
                RenderMenu();
                PositionNearCursor(_ctx.CursorPos);
            };
            MenuNavEntry trEntry = AddMenuRow("translate", "Translate  " + (_showTranslate ? "\u25BE" : "\u25B8"), "9", hasText, false, toggleTranslate);
            _rootPanel.Children.Add(trEntry.Button);

            if (_showTranslate && hasText)
            {
                WrapPanel langWrap = new WrapPanel { Margin = new Thickness(14, 4, 14, 6), MaxWidth = 286 };
                for (int i = 0; i < TranslateLanguages.Length; i++)
                {
                    int chipIdx = i;
                    string lang = TranslateLanguages[i];
                    System.Windows.Controls.Button chip = MakeChipButton(lang);
                    chip.MouseEnter += (s, e) =>
                    {
                        _langFocusActive = true;
                        _selectedLangIndex = chipIdx;
                        UpdateMenuVisualSelection();
                        UpdateLangChipSelection();
                    };
                    chip.Click += (s, e) => RunAction("translate", "Translate to " + lang, "", lang, false);
                    _langChipButtons.Add(chip);
                    langWrap.Children.Add(chip);
                }
                _rootPanel.Children.Add(langWrap);
            }

            // My Saved Commands row (always enabled when commands exist)
            List<SavedCommand> savedCmds = GetSavedCommands();
            if (savedCmds.Count > 0)
            {
                Action toggleSaved = () =>
                {
                    _showSaved = !_showSaved;
                    _showCase = false;
                    _showTranslate = false;
                    _showCustom = false;
                    _caseFocusActive = false;
                    _langFocusActive = false;
                    _savedFocusActive = _showSaved;
                    _selectedSavedIndex = 0;
                    int sIdx = FindMenuIndexById("saved-commands");
                    if (sIdx >= 0) _selectedMenuIndex = sIdx;
                    RenderMenu();
                    PositionNearCursor(_ctx.CursorPos);
                };
                MenuNavEntry savedEntry = AddMenuRow("saved-commands", "My commands  " + (_showSaved ? "\u25BE" : "\u25B8"), "S", true, false, toggleSaved);
                _rootPanel.Children.Add(savedEntry.Button);

                if (_showSaved)
                {
                    WrapPanel savedWrap = new WrapPanel { Margin = new Thickness(14, 4, 14, 6), MaxWidth = 286 };
                    for (int i = 0; i < savedCmds.Count; i++)
                    {
                        int chipIdx = i;
                        SavedCommand cmd = savedCmds[i];
                        System.Windows.Controls.Button chip = MakeChipButton(cmd.Label);
                        chip.ToolTip = cmd.Prompt;
                        chip.MouseEnter += (s, e) =>
                        {
                            _savedFocusActive = true;
                            _selectedSavedIndex = chipIdx;
                            UpdateMenuVisualSelection();
                            UpdateSavedChipSelection();
                        };
                        chip.Click += (s, e) => RunAction("custom", cmd.Label, cmd.Prompt, "", false);
                        _savedChipButtons.Add(chip);
                        savedWrap.Children.Add(chip);
                    }
                    _rootPanel.Children.Add(savedWrap);
                }
            }

            // Quick Draft / Custom Instruction row (ALWAYS enabled!)
            string customLabel = hasText ? "Custom instruction..." : "Quick draft (empty box)...";
            Action toggleCustom = () =>
            {
                _showCustom = !_showCustom;
                _showCase = false;
                _showTranslate = false;
                _showSaved = false;
                _caseFocusActive = false;
                _langFocusActive = false;
                _savedFocusActive = false;
                int cIdx = FindMenuIndexById("custom");
                if (cIdx >= 0) _selectedMenuIndex = cIdx;
                RenderMenu();
                PositionNearCursor(_ctx.CursorPos);
                if (_showCustom) FocusCustomInput();
            };
            MenuNavEntry customEntry = AddMenuRow("custom", customLabel, "0", true, !hasText, toggleCustom);
            _rootPanel.Children.Add(customEntry.Button);

            if (_showCustom)
            {
                DockPanel inputRow = new DockPanel { Margin = new Thickness(14, 6, 14, 8) };
                System.Windows.Controls.Button goBtn = MakePrimaryButton("Go", accentHex);
                goBtn.Padding = new Thickness(11, 5, 11, 5);
                goBtn.Margin = new Thickness(5, 0, 0, 0);
                DockPanel.SetDock(goBtn, Dock.Right);

                System.Windows.Controls.Button saveCmdBtn = MakeChipButton("\u2605");
                saveCmdBtn.Margin = new Thickness(5, 0, 0, 0);
                saveCmdBtn.Padding = new Thickness(8, 5, 8, 5);
                saveCmdBtn.ToolTip = "Save as reusable command (shortcut S)";
                DockPanel.SetDock(saveCmdBtn, Dock.Right);

                _customInputBox = new System.Windows.Controls.TextBox
                {
                    Background = BrushFromHex("#15181A"),
                    Foreground = BrushFromHex("#F2F4F5"),
                    CaretBrush = BrushFromHex("#F2F4F5"),
                    BorderBrush = BrushFromHex("#3A4149"),
                    BorderThickness = new Thickness(1),
                    Padding = new Thickness(8, 6, 8, 6),
                    FontSize = 13,
                    Width = 194
                };

                Action submitCustom = () =>
                {
                    string instr = (_customInputBox.Text ?? "").Trim();
                    if (instr.Length == 0) return;
                    RunAction("custom", hasText ? "Custom instruction" : "Quick draft", instr, "", false);
                };

                saveCmdBtn.Click += (s, e) =>
                {
                    string instr = (_customInputBox.Text ?? "").Trim();
                    if (instr.Length == 0 || _host == null) return;
                    if (_host.SaveCustomCommand("", instr))
                    {
                        _showCustom = false;
                        _showSaved = true;
                        _savedFocusActive = true;
                        _selectedSavedIndex = Math.Max(0, GetSavedCommands().Count - 1);
                        RenderMenu();
                        PositionNearCursor(_ctx.CursorPos);
                    }
                };
                goBtn.Click += (s, e) => submitCustom();
                _customInputBox.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter)
                    {
                        e.Handled = true;
                        submitCustom();
                    }
                };

                inputRow.Children.Add(goBtn);
                inputRow.Children.Add(saveCmdBtn);
                inputRow.Children.Add(_customInputBox);
                _rootPanel.Children.Add(inputRow);
            }

            // Ensure _selectedMenuIndex points to an enabled row
            bool[] flags = GetMenuEnabledFlags();
            if (_selectedMenuIndex < 0 || _selectedMenuIndex >= _menuEntries.Count || !flags[_selectedMenuIndex])
            {
                _selectedMenuIndex = FirstEnabledIndex(flags);
            }
            UpdateMenuVisualSelection();
            UpdateCaseChipSelection();
            UpdateLangChipSelection();
            UpdateSavedChipSelection();

            // Footer hint
            string footerText;
            if (_showCase && _caseFocusActive)
            {
                footerText = "\u2190\u2192\u2191\u2193 Pick case  \u00B7  Enter Apply instantly  \u00B7  Backspace Back";
            }
            else if (_showTranslate && _langFocusActive)
            {
                footerText = "\u2190\u2192\u2191\u2193 Pick language  \u00B7  Enter Translate  \u00B7  Esc Back";
            }
            else if (_showSaved && _savedFocusActive)
            {
                footerText = "\u2190\u2192\u2191\u2193 Pick command  \u00B7  Enter Run  \u00B7  Backspace Back";
            }
            else if (_ctx != null && _ctx.ThreadSource == "vision" && !string.IsNullOrWhiteSpace(_ctx.WindowImageBase64))
            {
                string appLabel = string.IsNullOrWhiteSpace(_ctx.AppName) ? "Chat" : _ctx.AppName;
                footerText = "\u2191\u2193 Navigate  \u00B7  R Reply  \u00B7  Active " + appLabel + " chat ready";
            }
            else if (!string.IsNullOrWhiteSpace(_ctx != null ? _ctx.ThreadSummary : ""))
            {
                string srcTag = (_ctx.ThreadSource == "clipboard") ? "Clipboard" : "Chat";
                footerText = "\u2191\u2193 / R Reply  \u00B7  " + srcTag + ": " + _ctx.ThreadSummary;
            }
            else if (hasText)
            {
                footerText = "\u2191\u2193 Navigate  \u00B7  Enter Run  \u00B7  1-9 Quick  \u00B7  " + (_ctx.WasWholeBox ? "Full box" : "Selection");
            }
            else
            {
                footerText = SupportsWriteReply(_ctx)
                    ? "\u2191\u2193 Navigate  \u00B7  R Reply  \u00B7  Type quick draft + Enter"
                    : "Type draft + Enter  \u00B7  Esc Close";
            }
            TextBlock footerHint = new TextBlock
            {
                Text = footerText,
                FontSize = 10.5,
                Foreground = BrushFromHex("#6E7781"),
                Margin = new Thickness(16, 4, 16, 10),
                MaxWidth = 295,
                TextTrimming = TextTrimming.CharacterEllipsis
            };
            _rootPanel.Children.Add(footerHint);

            if (!_showCustom && IsVisible)
            {
                FocusWindowRoot();
            }
        }

        private MenuNavEntry AddMenuRow(string id, string label, string keyHint, bool enabled, bool highlight, Action invoke)
        {
            int idx = _menuEntries.Count;
            Border accentBar = new Border
            {
                Width = 3,
                CornerRadius = new CornerRadius(2),
                Background = System.Windows.Media.Brushes.Transparent,
                Margin = new Thickness(0, 1, 10, 1)
            };

            DockPanel content = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(accentBar, Dock.Left);
            content.Children.Add(accentBar);

            TextBlock hint = new TextBlock
            {
                Text = keyHint,
                FontSize = 11,
                Foreground = BrushFromHex(enabled ? "#6E7781" : "#444B52"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(16, 0, 0, 0)
            };
            DockPanel.SetDock(hint, Dock.Right);
            content.Children.Add(hint);

            TextBlock txt = new TextBlock
            {
                Text = label,
                FontSize = 14,
                FontWeight = highlight ? FontWeights.SemiBold : FontWeights.Normal,
                Foreground = BrushFromHex(enabled ? "#E6EDF3" : "#5D6670"),
                VerticalAlignment = VerticalAlignment.Center
            };
            content.Children.Add(txt);

            System.Windows.Controls.Button btn = new System.Windows.Controls.Button
            {
                Content = content,
                IsEnabled = enabled,
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Padding = new Thickness(8, 8, 16, 8),
                HorizontalContentAlignment = System.Windows.HorizontalAlignment.Stretch,
                Cursor = enabled ? System.Windows.Input.Cursors.Hand : System.Windows.Input.Cursors.Arrow,
                Focusable = false,
                Template = BuildFlatButtonTemplate("Transparent", 0)
            };

            if (enabled)
            {
                btn.MouseEnter += (s, e) =>
                {
                    _langFocusActive = false;
                    _selectedMenuIndex = idx;
                    UpdateMenuVisualSelection();
                    UpdateLangChipSelection();
                };
                btn.Click += (s, e) => invoke();
            }

            MenuNavEntry entry = new MenuNavEntry
            {
                Id = id,
                Label = label,
                Enabled = enabled,
                Button = btn,
                AccentBar = accentBar,
                LabelText = txt,
                KeyHintText = hint,
                Invoke = invoke
            };
            _menuEntries.Add(entry);
            return entry;
        }

        private void RenderLoading(string actionLabel)
        {
            _currentMode = "loading";
            _rootPanel.Children.Clear();
            _menuEntries.Clear();
            _langChipButtons.Clear();
            _resultActionButtons.Clear();
            _resultActionInvokers.Clear();
            _previewScrollViewer = null;
            _refineInputBox = null;
            _copyResultBtn = null;
            string accentHex = _ctx != null ? _ctx.AccentHex : "#00A884";

            _rootPanel.Children.Add(BuildSubHeader(actionLabel));

            StackPanel body = new StackPanel { Margin = new Thickness(16, 8, 16, 16), Width = 310 };
            body.Children.Add(new Border { Height = 9, CornerRadius = new CornerRadius(4), Background = BrushFromHex("#2A3036"), Margin = new Thickness(0, 0, 0, 8) });
            body.Children.Add(new Border { Height = 9, Width = 250, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, CornerRadius = new CornerRadius(4), Background = BrushFromHex("#2A3036"), Margin = new Thickness(0, 0, 0, 8) });
            body.Children.Add(new Border { Height = 9, Width = 180, HorizontalAlignment = System.Windows.HorizontalAlignment.Left, CornerRadius = new CornerRadius(4), Background = BrushFromHex("#2A3036"), Margin = new Thickness(0, 0, 0, 12) });
            body.Children.Add(new TextBlock
            {
                Text = "\u2728 Crafting for " + (_ctx != null ? _ctx.AppName : "Desktop") + "...  (Backspace to cancel)",
                FontSize = 12,
                Foreground = BrushFromHex(accentHex)
            });

            _rootPanel.Children.Add(body);
            PositionNearCursor(_ctx.CursorPos);
            FocusWindowRoot();
        }

        private void RenderResult(AiResult res)
        {
            _currentMode = "result";
            _rootPanel.Children.Clear();
            _menuEntries.Clear();
            _langChipButtons.Clear();
            _resultActionButtons.Clear();
            _resultActionInvokers.Clear();
            _previewScrollViewer = null;
            _refineInputBox = null;
            _copyResultBtn = null;
            _isErrorResult = !res.Ok;

            string accentHex = _ctx != null ? _ctx.AccentHex : "#00A884";
            bool hasDraft = _ctx != null && !string.IsNullOrWhiteSpace(_ctx.CapturedText);

            _rootPanel.Children.Add(BuildSubHeader(_activeActionLabel ?? "ZenWrite AI"));

            StackPanel body = new StackPanel { Margin = new Thickness(14, 4, 14, 12), Width = 336 };

            if (!res.Ok)
            {
                Border errBox = new Border
                {
                    Background = BrushFromHex("#2D1A1C"),
                    BorderBrush = BrushFromHex("#7F1D1D"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(10),
                    Margin = new Thickness(0, 4, 0, 10),
                    Child = new TextBlock
                    {
                        Text = res.Error ?? "Something went wrong.",
                        Foreground = BrushFromHex("#FCA5A5"),
                        FontSize = 12.5,
                        TextWrapping = TextWrapping.Wrap
                    }
                };
                body.Children.Add(errBox);

                DockPanel actions = new DockPanel();
                System.Windows.Controls.Button backBtn = MakeSecondaryButton("Back");
                Action goBack = () => { RenderMenu(); PositionNearCursor(_ctx.CursorPos); };
                backBtn.HorizontalAlignment = System.Windows.HorizontalAlignment.Left;
                backBtn.Click += (s, e) => goBack();

                System.Windows.Controls.Button useClipBtn = null;
                Action useClipAct = null;

                System.Windows.Controls.Button primaryErrBtn;
                Action primaryErrAct;
                if (res.Code == "API_KEY_MISSING")
                {
                    primaryErrBtn = MakePrimaryButton("Open Settings", accentHex);
                    primaryErrAct = () =>
                    {
                        _applying = true;
                        Hide();
                        ClearSensitiveSnapshot();
                        _host.OpenSettingsWindow();
                    };
                }
                else
                {
                    primaryErrBtn = MakePrimaryButton("Try again", accentHex);
                    primaryErrAct = () => RunAction(_activeAction, _activeActionLabel, _lastSteer, _lastTargetLang, true);

                    if (res.Code == "NO_CHAT_CONTEXT" && _ctx != null)
                    {
                        string clipClean = ThreadContextReader.CleanText(_ctx.SavedClipboardText);
                        if (!string.IsNullOrEmpty(clipClean) && clipClean.Length <= 1500 && !ThreadContextReader.IsNoiseText(clipClean))
                        {
                            useClipBtn = MakeSecondaryButton("Use clipboard");
                            useClipBtn.Margin = new Thickness(0, 0, 6, 0);
                            DockPanel.SetDock(useClipBtn, Dock.Right);
                            useClipAct = () =>
                            {
                                _ctx.ThreadContext = "LATEST UNANSWERED INCOMING MESSAGE(S) TO REPLY TO:\n- " + clipClean;
                                _ctx.ThreadSummary = ThreadContextReader.SummarizeLatest(clipClean);
                                _ctx.ThreadSource = "clipboard";
                                RunAction("write-reply", "Write a reply", _lastSteer, "", false);
                            };
                            useClipBtn.Click += (s, e) => useClipAct();
                        }
                    }
                }
                DockPanel.SetDock(primaryErrBtn, Dock.Right);
                primaryErrBtn.Click += (s, e) => primaryErrAct();

                // Register keyboard-navigable buttons left-to-right (Back [, Use clipboard], Primary)
                _resultActionButtons.Add(backBtn);
                _resultActionInvokers.Add(goBack);
                if (useClipBtn != null && useClipAct != null)
                {
                    _resultActionButtons.Add(useClipBtn);
                    _resultActionInvokers.Add(useClipAct);
                }
                _resultActionButtons.Add(primaryErrBtn);
                _resultActionInvokers.Add(primaryErrAct);
                _selectedResultBtn = _resultActionButtons.Count - 1;

                for (int i = 0; i < _resultActionButtons.Count; i++)
                {
                    int bIdx = i;
                    _resultActionButtons[i].MouseEnter += (s, e) => { _selectedResultBtn = bIdx; UpdateResultButtonSelection(); };
                }

                actions.Children.Add(primaryErrBtn);
                if (useClipBtn != null) actions.Children.Add(useClipBtn);
                actions.Children.Add(backBtn);

                body.Children.Add(actions);
                _rootPanel.Children.Add(body);
                UpdateResultButtonSelection();
                PositionNearCursor(_ctx.CursorPos);
                FocusWindowRoot();
                return;
            }

            _activeResult = res.Text;

            if (_activeAction == "write-reply" && _ctx != null)
            {
                if (_ctx.ThreadSource == "vision" && !string.IsNullOrWhiteSpace(_ctx.WindowImageBase64))
                {
                    string appLabel = string.IsNullOrWhiteSpace(_ctx.AppName) ? "Chat" : _ctx.AppName;
                    body.Children.Add(new TextBlock
                    {
                        Text = "Read from active " + appLabel + " chat",
                        FontSize = 11,
                        Foreground = BrushFromHex("#8B949E"),
                        Margin = new Thickness(2, 0, 2, 6),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
                else if (!string.IsNullOrWhiteSpace(_ctx.ThreadSummary))
                {
                    body.Children.Add(new TextBlock
                    {
                        Text = "Replying to: " + _ctx.ThreadSummary,
                        FontSize = 11,
                        Foreground = BrushFromHex("#8B949E"),
                        Margin = new Thickness(2, 0, 2, 6),
                        TextTrimming = TextTrimming.CharacterEllipsis
                    });
                }
            }

            // Scrollable preview box
            _previewScrollViewer = new ScrollViewer
            {
                MaxHeight = 220,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled
            };
            TextBlock previewTxt = new TextBlock
            {
                Text = res.Text,
                Foreground = BrushFromHex("#F2F4F5"),
                FontSize = 13.5,
                LineHeight = 20,
                TextWrapping = TextWrapping.Wrap
            };
            _previewScrollViewer.Content = previewTxt;

            Border previewBorder = new Border
            {
                Background = BrushFromHex("#15181A"),
                BorderBrush = BrushFromHex("#2F353C"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(11, 9, 11, 9),
                Margin = new Thickness(0, 2, 0, 8),
                Child = _previewScrollViewer
            };
            body.Children.Add(previewBorder);

            // Quick refine input
            _refineInputBox = new System.Windows.Controls.TextBox
            {
                Background = BrushFromHex("#15181A"),
                Foreground = BrushFromHex("#F2F4F5"),
                CaretBrush = BrushFromHex("#F2F4F5"),
                BorderBrush = BrushFromHex("#2F353C"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                FontSize = 12,
                Margin = new Thickness(0, 0, 0, 10),
                ToolTip = "Press / or click to refine (e.g. shorter, friendlier) + Enter"
            };
            string refinePlaceholder = (_activeAction == "write-reply")
                ? "Press / to add note (e.g. say yes, send by 5pm) + Enter..."
                : "Press / to refine (e.g. shorter, more direct) + Enter...";
            _refineInputBox.Text = refinePlaceholder;
            _refineInputBox.Foreground = BrushFromHex("#6E7781");
            _refineInputBox.GotFocus += (s, e) =>
            {
                if (_refineInputBox.Text == refinePlaceholder)
                {
                    _refineInputBox.Text = "";
                    _refineInputBox.Foreground = BrushFromHex("#F2F4F5");
                }
                UpdateResultButtonSelection();
            };
            _refineInputBox.LostFocus += (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_refineInputBox.Text))
                {
                    _refineInputBox.Text = refinePlaceholder;
                    _refineInputBox.Foreground = BrushFromHex("#6E7781");
                }
                UpdateResultButtonSelection();
            };
            _refineInputBox.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter)
                {
                    e.Handled = true;
                    string note = (_refineInputBox.Text ?? "").Trim();
                    if (note.Length == 0 || note == refinePlaceholder) return;
                    if (_activeAction == "write-reply")
                    {
                        RunAction("write-reply", "Write a reply", note, "", true);
                    }
                    else
                    {
                        RunAction("custom", "Refined", note, "", true, _activeResult);
                    }
                }
            };
            body.Children.Add(_refineInputBox);

            // Action footer (0=Retry, 1=Copy, 2=Apply)
            DockPanel footer = new DockPanel();
            Action applyAct = () => ApplyResultToTarget(_activeResult);
            System.Windows.Controls.Button applyBtn = MakePrimaryButton((hasDraft ? "Replace" : "Insert") + "  \u21B5", accentHex);
            DockPanel.SetDock(applyBtn, Dock.Right);
            applyBtn.Click += (s, e) => applyAct();

            StackPanel leftBtns = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal };
            Action retryAct = () => RunAction(_activeAction, _activeActionLabel, _lastSteer, _lastTargetLang, true);
            System.Windows.Controls.Button retry = MakeSecondaryButton("\u21BB Retry");
            retry.Margin = new Thickness(0, 0, 6, 0);
            retry.Click += (s, e) => retryAct();
            leftBtns.Children.Add(retry);

            _copyResultBtn = MakeSecondaryButton("Copy");
            Action copyAct = () =>
            {
                SafeClipboard.TrySetText(_activeResult);
                if (_copyResultBtn != null) _copyResultBtn.Content = "Copied!";
            };
            _copyResultBtn.Click += (s, e) => copyAct();
            leftBtns.Children.Add(_copyResultBtn);

            _resultActionButtons.Add(retry);
            _resultActionInvokers.Add(retryAct);
            _resultActionButtons.Add(_copyResultBtn);
            _resultActionInvokers.Add(copyAct);
            _resultActionButtons.Add(applyBtn);
            _resultActionInvokers.Add(applyAct);
            _selectedResultBtn = 2; // Default focus on Replace / Insert

            retry.MouseEnter += (s, e) => { _selectedResultBtn = 0; UpdateResultButtonSelection(); };
            _copyResultBtn.MouseEnter += (s, e) => { _selectedResultBtn = 1; UpdateResultButtonSelection(); };
            applyBtn.MouseEnter += (s, e) => { _selectedResultBtn = 2; UpdateResultButtonSelection(); };

            footer.Children.Add(applyBtn);
            footer.Children.Add(leftBtns);
            body.Children.Add(footer);

            body.Children.Add(new TextBlock
            {
                Text = "\u2190\u2192 Actions  \u00B7  Enter Apply  \u00B7  \u2191\u2193 Scroll  \u00B7  Backspace Menu",
                FontSize = 10,
                Foreground = BrushFromHex("#6E7781"),
                Margin = new Thickness(2, 8, 2, 0)
            });

            _rootPanel.Children.Add(body);
            UpdateResultButtonSelection();
            PositionNearCursor(_ctx.CursorPos);
            FocusWindowRoot();
        }

        private async void RunAction(string actionId, string label, string customInstr, string targetLang, bool regenerate, string overrideDraft = null)
        {
            _activeAction = actionId;
            _activeActionLabel = label;
            _lastSteer = customInstr ?? "";
            _lastTargetLang = targetLang ?? "";
            int mySeq = ++_requestSeq;

            AppSettings cfg = _host.CurrentSettings;
            string draft = overrideDraft != null ? overrideDraft : (_ctx != null ? _ctx.CapturedText : "");
            string prompt = GeminiEngine.BuildPrompt(actionId, draft, _ctx, customInstr, targetLang);

            RenderLoading(label);

            if (actionId == "write-reply" && _ctx != null &&
                string.IsNullOrWhiteSpace(_ctx.ThreadContext) &&
                string.IsNullOrWhiteSpace(_ctx.WindowImageBase64) &&
                _ctx.Hwnd != IntPtr.Zero)
            {
                await Task.Run(() => ThreadContextReader.CaptureIntoContext(_ctx, _ctx.Hwnd, _ctx.SavedClipboardText, 1200));
                if (mySeq != _requestSeq || !IsVisible) return;
                prompt = GeminiEngine.BuildPrompt(actionId, draft, _ctx, customInstr, targetLang);
            }

            bool hasChatContext = _ctx != null &&
                (!string.IsNullOrWhiteSpace(_ctx.ThreadContext) || !string.IsNullOrWhiteSpace(_ctx.WindowImageBase64));

            if (actionId == "write-reply" &&
                !hasChatContext &&
                string.IsNullOrWhiteSpace(draft) &&
                string.IsNullOrWhiteSpace(customInstr))
            {
                RenderResult(new AiResult
                {
                    Ok = false,
                    Code = "NO_CHAT_CONTEXT",
                    Error = "Couldn't read chat messages automatically from this window. Copy the incoming message (Ctrl+C) and click Use clipboard, or click Back to type a quick draft."
                });
                return;
            }

            string imgB64 = (actionId == "write-reply" && _ctx != null && string.IsNullOrWhiteSpace(_ctx.ThreadContext))
                ? _ctx.WindowImageBase64
                : null;
            string imgMime = imgB64 != null ? _ctx.WindowImageMime : null;
            AiResult res = await GeminiEngine.GenerateAsync(cfg, prompt, actionId == "grammar", regenerate, imgB64, imgMime);
            if (mySeq != _requestSeq || !IsVisible) return;

            if (res.Ok && cfg.InstantReplace && !regenerate)
            {
                ApplyResultToTarget(res.Text);
                return;
            }

            RenderResult(res);
        }

        private void ApplyResultToTarget(string text)
        {
            if (string.IsNullOrEmpty(text)) return;
            _applying = true;
            _requestSeq++;
            Hide();
            ClearSensitiveSnapshot();

            TargetAppContext snap = _ctx;
            Task.Run(() =>
            {
                try
                {
                    if (snap != null && snap.Hwnd != IntPtr.Zero)
                    {
                        Native.ForceForegroundWindow(snap.Hwnd, IntPtr.Zero, null);
                        Thread.Sleep(75);
                    }

                    // Set polished text on STA dispatcher thread
                    Dispatcher.Invoke(() => SafeClipboard.TrySetText(text));
                    Thread.Sleep(30);

                    if (snap != null && snap.WasWholeBox && !string.IsNullOrEmpty(snap.CapturedText))
                    {
                        Native.SendCtrlKey(Native.VK_A);
                        Thread.Sleep(45);
                    }

                    Native.SendCtrlKey(Native.VK_V);
                    Thread.Sleep(150);

                    // Restore original clipboard cleanly
                    Dispatcher.Invoke(() => SafeClipboard.RestoreIfSaved(snap));
                }
                catch { }
            });
        }

        private DockPanel BuildSubHeader(string title)
        {
            DockPanel header = new DockPanel { Margin = new Thickness(10, 10, 10, 6) };
            System.Windows.Controls.Button closeBtn = MakeIconButton("\u00D7", "Close");
            DockPanel.SetDock(closeBtn, Dock.Right);
            closeBtn.Click += (s, e) => CancelAndHide(true);
            header.Children.Add(closeBtn);

            StackPanel left = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            System.Windows.Controls.Button back = MakeIconButton("\u2190", "Back");
            back.Click += (s, e) => { _requestSeq++; RenderMenu(); PositionNearCursor(_ctx.CursorPos); };
            left.Children.Add(back);

            left.Children.Add(new TextBlock
            {
                Text = title,
                FontSize = 13,
                FontWeight = FontWeights.SemiBold,
                Foreground = BrushFromHex("#F2F4F5"),
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(4, 0, 8, 0)
            });

            if (_ctx != null)
            {
                left.Children.Add(new Border
                {
                    Background = BrushFromHex("#16191B"),
                    BorderBrush = BrushFromHex("#323840"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(7, 1, 7, 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new TextBlock { Text = _ctx.AppName, FontSize = 10.5, Foreground = BrushFromHex("#A8B2BC") }
                });
            }

            header.Children.Add(left);
            return header;
        }

        private static System.Windows.Controls.Button MakeChipButton(string text)
        {
            return new System.Windows.Controls.Button
            {
                Content = text,
                Foreground = BrushFromHex("#E6EDF3"),
                Background = BrushFromHex("#16191B"),
                BorderBrush = BrushFromHex("#333940"),
                BorderThickness = new Thickness(1),
                FontSize = 12,
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 5, 5),
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = false,
                Template = BuildRoundedButtonTemplate("#2B3036", 12)
            };
        }

        private static System.Windows.Controls.Button MakeIconButton(string symbol, string tooltip)
        {
            return new System.Windows.Controls.Button
            {
                Content = symbol,
                ToolTip = tooltip,
                Width = 24,
                Height = 24,
                FontSize = 14,
                Foreground = BrushFromHex("#9BA3AB"),
                Background = System.Windows.Media.Brushes.Transparent,
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = false,
                Template = BuildRoundedButtonTemplate("#2B3036", 12)
            };
        }

        private static System.Windows.Controls.Button MakePrimaryButton(string text, string accentHex)
        {
            return new System.Windows.Controls.Button
            {
                Content = text,
                Foreground = System.Windows.Media.Brushes.White,
                Background = BrushFromHex(accentHex),
                BorderThickness = new Thickness(0),
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(13, 6, 13, 6),
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = false,
                Template = BuildRoundedButtonTemplate(accentHex, 8)
            };
        }

        private static System.Windows.Controls.Button MakeSecondaryButton(string text)
        {
            return new System.Windows.Controls.Button
            {
                Content = text,
                Foreground = BrushFromHex("#E6EDF3"),
                Background = BrushFromHex("#16191B"),
                BorderBrush = BrushFromHex("#333940"),
                BorderThickness = new Thickness(1),
                FontSize = 12.5,
                Padding = new Thickness(10, 6, 10, 6),
                Cursor = System.Windows.Input.Cursors.Hand,
                Focusable = false,
                Template = BuildRoundedButtonTemplate("#2B3036", 8)
            };
        }

        private static ControlTemplate BuildFlatButtonTemplate(string hoverHex, double radius)
        {
            return BuildRoundedButtonTemplate(hoverHex, radius);
        }

        private static ControlTemplate BuildRoundedButtonTemplate(string hoverHex, double radius)
        {
            ControlTemplate tpl = new ControlTemplate(typeof(System.Windows.Controls.Button));
            FrameworkElementFactory border = new FrameworkElementFactory(typeof(Border));
            border.Name = "bd";
            border.SetValue(Border.CornerRadiusProperty, new CornerRadius(radius));
            border.SetValue(Border.BackgroundProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BackgroundProperty));
            border.SetValue(Border.BorderBrushProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BorderBrushProperty));
            border.SetValue(Border.BorderThicknessProperty, new TemplateBindingExtension(System.Windows.Controls.Button.BorderThicknessProperty));
            border.SetValue(Border.PaddingProperty, new TemplateBindingExtension(System.Windows.Controls.Button.PaddingProperty));

            FrameworkElementFactory presenter = new FrameworkElementFactory(typeof(ContentPresenter));
            presenter.SetValue(ContentPresenter.HorizontalAlignmentProperty, new TemplateBindingExtension(System.Windows.Controls.Button.HorizontalContentAlignmentProperty));
            presenter.SetValue(ContentPresenter.VerticalAlignmentProperty, VerticalAlignment.Center);
            border.AppendChild(presenter);

            tpl.VisualTree = border;

            if (hoverHex != "Transparent")
            {
                Trigger hover = new Trigger { Property = UIElement.IsMouseOverProperty, Value = true };
                hover.Setters.Add(new Setter(Border.BackgroundProperty, BrushFromHex(hoverHex), "bd"));
                tpl.Triggers.Add(hover);
            }

            return tpl;
        }

        public static SolidColorBrush BrushFromHex(string hex)
        {
            SolidColorBrush b = (SolidColorBrush)(new BrushConverter().ConvertFrom(hex));
            b.Freeze();
            return b;
        }
    }

    // =========================================================================
    // 5B. FLOATING WAND OVERLAY & UIA FOCUS TRACKER (All Desktop Apps)
    // =========================================================================
    internal static class FloatingWandPositioner
    {
        private static readonly HashSet<string> BrowserProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "chrome", "msedge", "brave", "firefox", "opera", "vivaldi", "arc", "waterfox", "zen", "comet", "iexplore"
        };

        private static readonly HashSet<string> SystemShellProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "zenwritequickassist", "explorer", "lockapp", "logonui", "searchhost", "searchapp",
            "startmenuexperiencehost", "shellexperiencehost", "taskmgr", "snippingtool",
            "screenclippinghost", "textinputhost", "dwm", "consent", "credentialuibroker"
        };

        public static bool IsSupportedDesktopProcess(string procName, string windowTitle)
        {
            string p = (procName ?? "").Trim();
            if (p.Length == 0) return false;
            if (p.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                p = p.Substring(0, p.Length - 4);
            }
            if (SystemShellProcesses.Contains(p)) return false;
            if (BrowserProcesses.Contains(p)) return false;

            // UWP / MSIX apps (e.g. Microsoft Store WhatsApp) may surface under ApplicationFrameHost
            if (string.Equals(p, "applicationframehost", StringComparison.OrdinalIgnoreCase))
            {
                string t = (windowTitle ?? "").ToLowerInvariant();
                return t.Contains("whatsapp") || t.Contains("teams") || t.Contains("outlook") ||
                       t.Contains("mail") || t.Contains("telegram") || t.Contains("slack") ||
                       t.Contains("discord") || t.Contains("onenote") || t.Contains("word") ||
                       t.Contains("notepad") || t.Contains("sticky notes");
            }
            return true;
        }

        public static bool IsEditableTypingField(
            UIA.ControlType controlType,
            string name,
            string automationId,
            string className,
            bool isPassword,
            bool isEnabled,
            bool isOffscreen,
            bool isReadOnly,
            bool supportsValueOrText,
            bool supportsTextPattern,
            string channel,
            Rect fieldRect,
            Rect winRect)
        {
            if (isPassword || !isEnabled || isOffscreen || isReadOnly) return false;
            if (controlType == null) return false;

            string combined = ((name ?? "") + " " + (automationId ?? "") + " " + (className ?? "")).ToLowerInvariant();

            // Never show on sensitive credential inputs
            if (combined.Contains("password") || combined.Contains("passcode") ||
                combined.Contains("pin code") || combined.Contains("one-time") ||
                combined.Contains("otp") || combined.Contains("api key") || combined.Contains("secret"))
            {
                return false;
            }

            // Always exclude search/filter/address/rename boxes (even "Search or start a new chat" / "Search messages")
            if (combined.Contains("search") || combined.Contains("filter") ||
                combined.Contains("find ") || combined.Contains("address") ||
                combined.Contains("url") || combined.Contains("quick open") ||
                combined.Contains("command palette") || combined.Contains("go to file") ||
                combined.Contains("file name") || combined.Contains("rename"))
            {
                return false;
            }

            bool explicitlyCompose = combined.Contains("message") || combined.Contains("reply") ||
                                     combined.Contains("chat") || combined.Contains("prompt") ||
                                     combined.Contains("compose") || combined.Contains("ask") ||
                                     combined.Contains("write") || combined.Contains("comment");

            bool isEdit = (controlType == UIA.ControlType.Edit);
            bool isEditableDoc = (controlType == UIA.ControlType.Document && supportsValueOrText);
            // Modern ARIA chat composers with @mention / slash-command popups (e.g. Antigravity, Slack, Teams)
            // expose role="combobox" (ControlType.ComboBox) with editable ValuePattern/TextPattern & cursor-text.
            bool isRichComposerCombo = (controlType == UIA.ControlType.ComboBox) &&
                                       (supportsTextPattern || combined.Contains("cursor-text") || explicitlyCompose) &&
                                       (fieldRect.IsEmpty || fieldRect.Width >= 200);
            if (!isEdit && !isEditableDoc && !isRichComposerCombo) return false;

            // In Antigravity / VS Code / Cursor, avoid floating over large Monaco source-code editors
            if (channel == "antigravity" && !explicitlyCompose)
            {
                bool looksLikeCodeEditor = combined.Contains("monaco") ||
                    combined.Contains("editor content") ||
                    combined.Contains("terminal") ||
                    Regex.IsMatch(combined, @"\.(cs|js|ts|tsx|jsx|py|html|css|json|md|ps1|go|rs|java|cpp|h)\b");
                if (looksLikeCodeEditor) return false;

                if (!winRect.IsEmpty && !fieldRect.IsEmpty &&
                    fieldRect.Height > (winRect.Height * 0.52) &&
                    fieldRect.Width > (winRect.Width * 0.45))
                {
                    return false;
                }
            }

            return true;
        }

        // Option 1: Right side inside the active typing box, immediately next to Mic / Send
        public static bool ComputeButtonRectPx(Rect fieldRect, Rect winRect, string channel, double dpiScale, out Rect btnRectPx)
        {
            btnRectPx = Rect.Empty;
            if (fieldRect.IsEmpty || winRect.IsEmpty) return false;
            if (double.IsNaN(fieldRect.Left) || double.IsNaN(fieldRect.Top) ||
                double.IsInfinity(fieldRect.Width) || double.IsInfinity(fieldRect.Height))
            {
                return false;
            }

            double scale = (dpiScale >= 0.75 && dpiScale <= 4.0) ? dpiScale : 1.0;

            double visLeft = Math.Max(fieldRect.Left, winRect.Left + Math.Round(4.0 * scale));
            double visTop = Math.Max(fieldRect.Top, winRect.Top + Math.Round(4.0 * scale));
            double visRight = Math.Min(fieldRect.Right, winRect.Right - Math.Round(4.0 * scale));
            double visBottom = Math.Min(fieldRect.Bottom, winRect.Bottom - Math.Round(4.0 * scale));

            double visWidth = visRight - visLeft;
            double visHeight = visBottom - visTop;

            double minW = Math.Round(130.0 * scale);
            double minH = Math.Round(22.0 * scale);
            if (visWidth < minW || visHeight < minH) return false;

            double btnPx = Math.Round(28.0 * scale);
            double rightInset = Math.Round(8.0 * scale);

            // If a WhatsApp / chat compose box spans all the way to the window's right edge,
            // reserve clearance so the wand sits cleanly to the LEFT of the Mic / Send button.
            bool isMessagingBar = (channel == "whatsapp" || channel == "chat");
            if (isMessagingBar && (winRect.Right - visRight) < Math.Round(44.0 * scale))
            {
                rightInset = Math.Round(46.0 * scale);
            }
            else if (visHeight > Math.Round(120.0 * scale))
            {
                // Clear vertical scrollbars on tall multi-line boxes (Outlook body, Word, Notepad, expanded prompt)
                rightInset = Math.Round(22.0 * scale);
            }

            double left = visRight - btnPx - rightInset;
            if (left < visLeft + Math.Round(36.0 * scale))
            {
                left = visRight - btnPx - Math.Round(6.0 * scale);
                if (left < visLeft + Math.Round(20.0 * scale)) return false;
            }

            double top;
            if (visHeight <= Math.Round(62.0 * scale))
            {
                // Single-line / compact chat bar: center vertically inside the compose pill
                top = visTop + ((visHeight - btnPx) / 2.0);
            }
            else
            {
                // Multi-line compose box: tuck cleanly in the bottom-right corner next to Send / Mic
                top = visBottom - btnPx - Math.Round(8.0 * scale);
            }

            double minTop = winRect.Top + Math.Round(4.0 * scale);
            double maxTop = winRect.Bottom - btnPx - Math.Round(4.0 * scale);
            if (maxTop < minTop) return false;
            if (top < minTop) top = minTop;
            if (top > maxTop) top = maxTop;

            btnRectPx = new Rect(Math.Round(left), Math.Round(top), btnPx, btnPx);
            return true;
        }
    }

    internal class FloatingWandWindow : Window
    {
        private const double CanvasSize = 36.0;
        private const double BadgeSize = 28.0;
        private readonly Action<IntPtr, Native.POINT> _onWandClick;
        private readonly Border _badge;
        private readonly System.Windows.Shapes.Path _sparklePath;
        private IntPtr _targetHwnd = IntPtr.Zero;
        private string _accentHex = "#00A884";
        private volatile bool _isHovered;
        private volatile bool _isWandVisible;
        private bool _pressed;
        private Rect _lastRectPx = Rect.Empty;

        public bool IsHovered { get { return _isHovered; } }
        public bool IsWandVisible { get { return _isWandVisible; } }

        public FloatingWandWindow(Action<IntPtr, Native.POINT> onWandClick)
        {
            _onWandClick = onWandClick;
            Width = CanvasSize;
            Height = CanvasSize;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = System.Windows.Media.Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Focusable = false;
            Cursor = System.Windows.Input.Cursors.Hand;

            Grid root = new Grid
            {
                Width = CanvasSize,
                Height = CanvasSize,
                Background = System.Windows.Media.Brushes.Transparent
            };

            // Crisp vector magic wand + 3 sparkles matching ZenWrite's brand icon
            Canvas iconCanvas = new Canvas { Width = 16, Height = 16 };
            System.Windows.Shapes.Path wandShaft = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 3.2,12.8 L 11.2,4.8"),
                Stroke = System.Windows.Media.Brushes.White,
                StrokeThickness = 1.9,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round
            };
            _sparklePath = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M 5.6,2.3 L 6.2,3.8 L 7.7,4.4 L 6.2,5.0 L 5.6,6.5 L 5.0,5.0 L 3.5,4.4 L 5.0,3.8 Z M 12.6,7.9 L 13.0,9.0 L 14.1,9.4 L 13.0,9.8 L 12.6,10.9 L 12.2,9.8 L 11.1,9.4 L 12.2,9.0 Z M 11.9,2.1 L 12.2,2.9 L 13.0,3.2 L 12.2,3.5 L 11.9,4.3 L 11.6,3.5 L 10.8,3.2 L 11.6,2.9 Z"),
                Fill = QuickMenuWindow.BrushFromHex("#34D399")
            };
            iconCanvas.Children.Add(wandShaft);
            iconCanvas.Children.Add(_sparklePath);

            _badge = new Border
            {
                Width = BadgeSize,
                Height = BadgeSize,
                CornerRadius = new CornerRadius(BadgeSize / 2.0),
                Background = QuickMenuWindow.BrushFromHex("#EB1E2226"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#00A884"),
                BorderThickness = new Thickness(1.2),
                Opacity = 0.88,
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                ToolTip = "ZenWrite AI",
                Child = iconCanvas,
                Effect = new DropShadowEffect
                {
                    Color = Colors.Black,
                    BlurRadius = 8,
                    ShadowDepth = 1.5,
                    Opacity = 0.45
                }
            };

            root.Children.Add(_badge);
            Content = root;

            SourceInitialized += OnSourceInitialized;
            IsVisibleChanged += (s, e) => { _isWandVisible = IsVisible; };
            MouseEnter += (s, e) => { _isHovered = true; ApplyVisualState(); };
            MouseLeave += (s, e) => { _isHovered = false; _pressed = false; ApplyVisualState(); };
            MouseLeftButtonDown += (s, e) =>
            {
                _pressed = true;
                ApplyVisualState();
                e.Handled = true;
            };
            MouseLeftButtonUp += (s, e) =>
            {
                bool wasPressed = _pressed;
                _pressed = false;
                ApplyVisualState();
                e.Handled = true;
                if (wasPressed && _onWandClick != null && _targetHwnd != IntPtr.Zero)
                {
                    IntPtr target = _targetHwnd;
                    Native.POINT anchor = GetAnchorPointPx();
                    HideWand();
                    _onWandClick(target, anchor);
                }
            };
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero) return;
            int exStyle = Native.GetWindowLong(hwnd, Native.GWL_EXSTYLE);
            Native.SetWindowLong(hwnd, Native.GWL_EXSTYLE, exStyle | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE);
            HwndSource src = HwndSource.FromHwnd(hwnd);
            if (src != null) src.AddHook(WndProc);
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(Native.MA_NOACTIVATE);
            }
            return IntPtr.Zero;
        }

        private void ApplyVisualState()
        {
            SolidColorBrush accent = QuickMenuWindow.BrushFromHex(_accentHex);
            _badge.BorderBrush = accent;
            _sparklePath.Fill = accent;
            if (_pressed)
            {
                _badge.Opacity = 1.0;
                _badge.Background = QuickMenuWindow.BrushFromHex("#2E353D");
                _badge.BorderThickness = new Thickness(1.6);
            }
            else if (_isHovered)
            {
                _badge.Opacity = 1.0;
                _badge.Background = QuickMenuWindow.BrushFromHex("#F5272C32");
                _badge.BorderThickness = new Thickness(1.5);
            }
            else
            {
                _badge.Opacity = 0.88;
                _badge.Background = QuickMenuWindow.BrushFromHex("#EB1E2226");
                _badge.BorderThickness = new Thickness(1.2);
            }
        }

        private Native.POINT GetAnchorPointPx()
        {
            if (!_lastRectPx.IsEmpty)
            {
                return new Native.POINT
                {
                    X = (int)Math.Round(_lastRectPx.Left + (_lastRectPx.Width / 2.0)),
                    Y = (int)Math.Round(_lastRectPx.Top - 6.0)
                };
            }
            Native.POINT pt;
            Native.GetCursorPos(out pt);
            return pt;
        }

        public void ShowAtRectPx(IntPtr targetHwnd, Rect btnRectPx, string accentHex, string appName, string hotkeyPreset)
        {
            _targetHwnd = targetHwnd;
            _lastRectPx = btnRectPx;
            string nextAccent = string.IsNullOrWhiteSpace(accentHex) ? "#00A884" : accentHex;
            if (!string.Equals(_accentHex, nextAccent, StringComparison.OrdinalIgnoreCase))
            {
                _accentHex = nextAccent;
                ApplyVisualState();
            }
            _badge.ToolTip = "ZenWrite AI (" + (string.IsNullOrWhiteSpace(appName) ? "Desktop" : appName) + " \u00B7 " + (hotkeyPreset ?? "Alt+Q") + ")";

            double monScale = Native.GetDpiScaleForPoint((int)Math.Round(btnRectPx.Left), (int)Math.Round(btnRectPx.Top));
            if (monScale < 0.75 || monScale > 4.0) monScale = 1.0;

            int padPx = (int)Math.Round(((CanvasSize - BadgeSize) / 2.0) * monScale);
            int targetLeftPx = (int)Math.Round(btnRectPx.Left) - padPx;
            int targetTopPx = (int)Math.Round(btnRectPx.Top) - padPx;

            if (!IsVisible)
            {
                Left = Math.Round(targetLeftPx / monScale);
                Top = Math.Round(targetTopPx / monScale);
                Show();
                _isWandVisible = true;
            }

            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero)
            {
                // Snap directly in physical pixels so mixed-DPI monitors (e.g. 125% + 100%) stay pixel-exact and Topmost
                Native.SetWindowPos(hwnd, Native.HWND_TOPMOST, targetLeftPx, targetTopPx, 0, 0, Native.SWP_NOSIZE | Native.SWP_NOACTIVATE);
            }
            else
            {
                double targetLeftDip = Math.Round(targetLeftPx / monScale);
                double targetTopDip = Math.Round(targetTopPx / monScale);
                if (double.IsNaN(Left) || Math.Abs(Left - targetLeftDip) >= 1.0) Left = targetLeftDip;
                if (double.IsNaN(Top) || Math.Abs(Top - targetTopDip) >= 1.0) Top = targetTopDip;
            }
        }

        public void HideWand()
        {
            _isHovered = false;
            _pressed = false;
            _isWandVisible = false;
            if (IsVisible)
            {
                Hide();
            }
        }
    }

    internal class FloatingWandTracker : IDisposable
    {
        private readonly QuickAssistHost _host;
        private readonly System.Windows.Application _app;
        private readonly FloatingWandWindow _wandWindow;
        private readonly Thread _workerThread;
        private readonly ManualResetEventSlim _stopEvent = new ManualResetEventSlim(false);
        private class CachedRenderHost
        {
            public IntPtr RenderHwnd;
            public DateTime ResolvedUtc;
        }

        private readonly Dictionary<IntPtr, DateTime> _webViewWakeTimes = new Dictionary<IntPtr, DateTime>();
        private readonly Dictionary<IntPtr, CachedRenderHost> _hostedRenderCache = new Dictionary<IntPtr, CachedRenderHost>();
        private volatile bool _disposed;
        private IntPtr _lastShownHwnd = IntPtr.Zero;
        private Rect _lastShownRectPx = Rect.Empty;
        private string _lastShownAccent = "";
        private int _consecutiveMisses;
        private string _lastDiagKey = "";

        private void WriteWandDiag(string key, string line)
        {
            if (string.Equals(_lastDiagKey, key, StringComparison.Ordinal)) return;
            _lastDiagKey = key;
            try
            {
                string logPath = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zenwrite-quickassist-wand.log");
                ThreadContextReader.AppendCappedLog(logPath, DateTime.UtcNow.ToString("o") + " | " + line + Environment.NewLine, 262144);
            }
            catch { }
        }

        public FloatingWandTracker(QuickAssistHost host, System.Windows.Application app, FloatingWandWindow wandWindow)
        {
            _host = host;
            _app = app;
            _wandWindow = wandWindow;
            _workerThread = new Thread(RunLoop);
            _workerThread.IsBackground = true;
            _workerThread.SetApartmentState(ApartmentState.MTA);
            _workerThread.Start();
        }

        private void RunLoop()
        {
            while (!_disposed && !_stopEvent.IsSet)
            {
                int sleepMs = 220;
                try
                {
                    sleepMs = PollOnce();
                }
                catch { }
                _stopEvent.Wait(sleepMs);
            }
        }

        private int PollOnce()
        {
            if (!_host.IsFloatingWandAllowed())
            {
                DispatchHide();
                return 320;
            }

            // Hide during mouse drags (window moving/resizing) unless user is pressing the wand itself
            if (Native.IsKeyDown(Native.VK_LBUTTON) && !_wandWindow.IsHovered)
            {
                DispatchHide();
                return 160;
            }

            IntPtr fgHwnd = Native.GetForegroundWindow();
            if (fgHwnd == IntPtr.Zero || Native.IsIconic(fgHwnd) || !Native.IsWindowVisible(fgHwnd))
            {
                DispatchHide();
                return 300;
            }

            string procName = Native.GetProcessName(fgHwnd);
            string title = Native.GetWindowTitle(fgHwnd);
            if (!FloatingWandPositioner.IsSupportedDesktopProcess(procName, title))
            {
                DispatchHide();
                return 300;
            }

            Native.RECT winRc;
            if (!Native.GetAccurateWindowRect(fgHwnd, out winRc))
            {
                DispatchHide();
                return 240;
            }
            Rect winRect = new Rect(winRc.Left, winRc.Top, Math.Max(0, winRc.Right - winRc.Left), Math.Max(0, winRc.Bottom - winRc.Top));
            if (winRect.Width < 200 || winRect.Height < 100)
            {
                DispatchHide();
                return 260;
            }

            TargetAppContext ctx = GeminiEngine.ClassifyWindow(fgHwnd, procName, title);

            // Gently wake Electron / Chromium / WebView2 accessibility trees (Antigravity, WhatsApp Desktop,
            // Microsoft Teams, Slack, Discord, New Outlook) so UIA exposes the focused composer.
            WakeChromiumIfNeeded(fgHwnd, winRc, ctx.Channel);

            uint fgPid = 0;
            Native.GetWindowThreadProcessId(fgHwnd, out fgPid);

            Rect btnRectPx = Rect.Empty;
            bool found = false;
            string lastCt = "";
            Rect lastFld = Rect.Empty;

            // Step A: Direct focused element (fast path for Antigravity, Slack, Word, Notepad, classic WebView2)
            UIA.AutomationElement focused = null;
            try { focused = UIA.AutomationElement.FocusedElement; } catch { }
            if (focused != null)
            {
                found = TryMatchFocusedElement(focused, fgPid, winRect, ctx, procName, "uia-focus", out btnRectPx, out lastCt, out lastFld);
            }

            // Step B: WinUI 3 Visual-Hosted WebView2 sibling fallback (WhatsApp Desktop, New Outlook, New Teams)
            if (!found)
            {
                IntPtr renderHwnd = GetOrResolveHostedRenderHwnd(fgHwnd, winRc, ctx.Channel);
                if (renderHwnd != IntPtr.Zero)
                {
                    try
                    {
                        UIA.AutomationElement renderEl = UIA.AutomationElement.FromHandle(renderHwnd);
                        if (renderEl != null)
                        {
                            UIA.Condition editTypes = new UIA.OrCondition(
                                new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty, UIA.ControlType.Edit),
                                new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty, UIA.ControlType.ComboBox),
                                new UIA.PropertyCondition(UIA.AutomationElement.ControlTypeProperty, UIA.ControlType.Document));
                            UIA.Condition focusedEditCond = new UIA.AndCondition(
                                new UIA.PropertyCondition(UIA.AutomationElement.HasKeyboardFocusProperty, true),
                                editTypes);

                            UIA.AutomationElement webFocused = null;
                            try { webFocused = renderEl.FindFirst(UIA.TreeScope.Descendants, focusedEditCond); } catch { }
                            if (webFocused == null)
                            {
                                try
                                {
                                    webFocused = renderEl.FindFirst(
                                        UIA.TreeScope.Descendants,
                                        new UIA.PropertyCondition(UIA.AutomationElement.HasKeyboardFocusProperty, true));
                                }
                                catch { }
                            }

                            if (webFocused != null)
                            {
                                string webCt;
                                Rect webFld;
                                found = TryMatchFocusedElement(webFocused, fgPid, winRect, ctx, procName, "webview-sibling", out btnRectPx, out webCt, out webFld);
                                if (!string.IsNullOrEmpty(webCt)) lastCt = webCt;
                                if (!webFld.IsEmpty) lastFld = webFld;
                            }
                        }
                    }
                    catch { }
                }
            }

            if (!found && (focused != null || !string.IsNullOrEmpty(lastCt)))
            {
                string missKey = "miss|" + procName + "|" + ctx.Channel + "|" + lastCt;
                WriteWandDiag(missKey, string.Format(
                    "proc={0} | ch={1} | status=no-match | ct={2} | win=({3},{4},{5}x{6}) | fld=({7},{8},{9}x{10})",
                    procName, ctx.Channel, lastCt,
                    (int)winRect.Left, (int)winRect.Top, (int)winRect.Width, (int)winRect.Height,
                    lastFld.IsEmpty ? 0 : (int)lastFld.Left,
                    lastFld.IsEmpty ? 0 : (int)lastFld.Top,
                    lastFld.IsEmpty ? 0 : (int)lastFld.Width,
                    lastFld.IsEmpty ? 0 : (int)lastFld.Height));
            }

            if (found)
            {
                _consecutiveMisses = 0;
                DispatchShow(fgHwnd, btnRectPx, ctx.AccentHex, ctx.AppName);
                return 150;
            }

            if (_wandWindow.IsHovered)
            {
                return 150;
            }

            _consecutiveMisses++;
            if (_consecutiveMisses >= 2)
            {
                DispatchHide();
            }
            return 190;
        }

        private bool TryMatchFocusedElement(
            UIA.AutomationElement startEl,
            uint fgPid,
            Rect winRect,
            TargetAppContext ctx,
            string procName,
            string sourceTag,
            out Rect btnRectPx,
            out string lastCt,
            out Rect lastFld)
        {
            btnRectPx = Rect.Empty;
            lastCt = "";
            lastFld = Rect.Empty;
            if (startEl == null) return false;

            bool found = false;
            UIA.AutomationElement candidate = startEl;
            // Walk focused element + up to 5 parent hops so Chromium/Electron/WebView2
            // contenteditable child nodes (WhatsApp Desktop, Antigravity, Teams) resolve cleanly.
            for (int hop = 0; hop < 6 && candidate != null && !found; hop++)
            {
                try
                {
                    Rect fieldRect = candidate.Current.BoundingRectangle;
                    if (!fieldRect.IsEmpty && fieldRect.Width >= 100 && fieldRect.Height >= 18)
                    {
                        int candPid = candidate.Current.ProcessId;
                        bool insideWin = fieldRect.Right > winRect.Left && fieldRect.Left < winRect.Right &&
                                         fieldRect.Bottom > winRect.Top && fieldRect.Top < winRect.Bottom;

                        if (candPid == (int)fgPid || insideWin)
                        {
                            UIA.ControlType ct = candidate.Current.ControlType;
                            lastCt = ct != null ? ct.ProgrammaticName : "";
                            lastFld = fieldRect;
                            string elName = "";
                            string elAutoId = "";
                            string elClass = "";
                            string elLocalized = "";
                            bool isPwd = false;
                            bool isEn = true;
                            bool isOff = false;
                            try { elName = candidate.Current.Name ?? ""; } catch { }
                            try { elAutoId = candidate.Current.AutomationId ?? ""; } catch { }
                            try { elClass = candidate.Current.ClassName ?? ""; } catch { }
                            try { elLocalized = (candidate.Current.LocalizedControlType ?? "").ToLowerInvariant(); } catch { }
                            try { isPwd = candidate.Current.IsPassword; } catch { }
                            try { isEn = candidate.Current.IsEnabled; } catch { }
                            try { isOff = candidate.Current.IsOffscreen; } catch { }

                            bool isReadOnly = false;
                            bool supportsTextPattern = false;
                            bool supportsValueOrText = (ct == UIA.ControlType.Edit) ||
                                elLocalized.Contains("edit") || elLocalized.Contains("text box") || elLocalized.Contains("textbox");
                            object patObj;
                            if (candidate.TryGetCurrentPattern(UIA.ValuePattern.Pattern, out patObj))
                            {
                                supportsValueOrText = true;
                                UIA.ValuePattern vp = patObj as UIA.ValuePattern;
                                if (vp != null)
                                {
                                    try { isReadOnly = vp.Current.IsReadOnly; } catch { }
                                }
                            }
                            if (candidate.TryGetCurrentPattern(UIA.TextPattern.Pattern, out patObj))
                            {
                                supportsTextPattern = true;
                                supportsValueOrText = true;
                            }

                            // Promote localized textbox/edit containers (e.g. WebView2/Electron ARIA textbox) to Edit semantics
                            UIA.ControlType effectiveCt = ct;
                            if (ct != UIA.ControlType.Edit && ct != UIA.ControlType.Document && ct != UIA.ControlType.ComboBox &&
                                (elLocalized.Contains("edit") || elLocalized.Contains("text box") || elLocalized.Contains("textbox")))
                            {
                                effectiveCt = UIA.ControlType.Edit;
                            }

                            if (FloatingWandPositioner.IsEditableTypingField(
                                effectiveCt, elName, elAutoId, elClass, isPwd, isEn, isOff, isReadOnly,
                                supportsValueOrText, supportsTextPattern, ctx.Channel, fieldRect, winRect))
                            {
                                double dpiScale = GetDpiScaleForPoint(fieldRect.Right, fieldRect.Top);
                                found = FloatingWandPositioner.ComputeButtonRectPx(fieldRect, winRect, ctx.Channel, dpiScale, out btnRectPx);
                                if (found)
                                {
                                    string showKey = "show|" + procName + "|" + ctx.Channel + "|" + sourceTag + "|" + lastCt + "|" + (int)Math.Round(dpiScale * 100);
                                    WriteWandDiag(showKey, string.Format(
                                        "proc={0} | ch={1} | status=show | via={2} | ct={3} | dpi={4:0.00} | win=({5},{6},{7}x{8}) | fld=({9},{10},{11}x{12}) | btn=({13},{14},{15}x{16})",
                                        procName, ctx.Channel, sourceTag, lastCt, dpiScale,
                                        (int)winRect.Left, (int)winRect.Top, (int)winRect.Width, (int)winRect.Height,
                                        (int)fieldRect.Left, (int)fieldRect.Top, (int)fieldRect.Width, (int)fieldRect.Height,
                                        (int)btnRectPx.Left, (int)btnRectPx.Top, (int)btnRectPx.Width, (int)btnRectPx.Height));
                                }
                                else
                                {
                                    string missRectKey = "miss-rect|" + procName + "|" + ctx.Channel + "|" + sourceTag + "|" + lastCt;
                                    WriteWandDiag(missRectKey, string.Format(
                                        "proc={0} | ch={1} | status=rect-reject | via={2} | ct={3} | dpi={4:0.00} | win=({5},{6},{7}x{8}) | fld=({9},{10},{11}x{12})",
                                        procName, ctx.Channel, sourceTag, lastCt, dpiScale,
                                        (int)winRect.Left, (int)winRect.Top, (int)winRect.Width, (int)winRect.Height,
                                        (int)fieldRect.Left, (int)fieldRect.Top, (int)fieldRect.Width, (int)fieldRect.Height));
                                }
                            }
                        }
                    }
                }
                catch { }

                if (!found)
                {
                    try { candidate = UIA.TreeWalker.ControlViewWalker.GetParent(candidate); }
                    catch { candidate = null; }
                }
            }
            return found;
        }

        private IntPtr GetOrResolveHostedRenderHwnd(IntPtr fgHwnd, Native.RECT winRc, string channel)
        {
            bool eligible = (channel == "whatsapp" || channel == "chat" || channel == "email");
            if (!eligible)
            {
                eligible = Native.HasChildWindowClass(fgHwnd, "DesktopChildSiteBridge");
            }
            if (!eligible) return IntPtr.Zero;

            DateTime now = DateTime.UtcNow;
            CachedRenderHost cached;
            if (_hostedRenderCache.TryGetValue(fgHwnd, out cached) &&
                (now - cached.ResolvedUtc).TotalSeconds < 3.0)
            {
                if (cached.RenderHwnd == IntPtr.Zero || Native.IsWindow(cached.RenderHwnd))
                {
                    return cached.RenderHwnd;
                }
            }

            IntPtr resolved = IntPtr.Zero;
            List<IntPtr> renderHosts = Native.FindHostedWebViewRenderHwnds(fgHwnd, winRc);
            if (renderHosts.Count > 0)
            {
                resolved = renderHosts[0];
                try
                {
                    Native.WakeAccessibilityObject(resolved);
                    IntPtr unused;
                    Native.SendMessageTimeout(resolved, Native.WM_GETOBJECT, IntPtr.Zero, (IntPtr)Native.OBJID_CLIENT, Native.SMTO_ABORTIFHUNG, 100, out unused);
                    Native.SendMessageTimeout(resolved, Native.WM_GETOBJECT, IntPtr.Zero, (IntPtr)Native.UiaRootObjectId, Native.SMTO_ABORTIFHUNG, 100, out unused);
                }
                catch { }
            }

            if (_hostedRenderCache.Count > 24) _hostedRenderCache.Clear();
            _hostedRenderCache[fgHwnd] = new CachedRenderHost { RenderHwnd = resolved, ResolvedUtc = now };
            return resolved;
        }

        private void WakeChromiumIfNeeded(IntPtr fgHwnd, Native.RECT winRc, string channel)
        {
            DateTime now = DateTime.UtcNow;
            DateTime lastWake;
            if (_webViewWakeTimes.TryGetValue(fgHwnd, out lastWake) && (now - lastWake).TotalSeconds < 6.0)
            {
                return;
            }

            bool shouldWake = (channel == "antigravity" || channel == "whatsapp" || channel == "chat" || channel == "email");
            if (!shouldWake)
            {
                try
                {
                    StringBuilder sb = new StringBuilder(128);
                    Native.GetClassName(fgHwnd, sb, sb.Capacity);
                    string cls = sb.ToString();
                    shouldWake = cls.IndexOf("Chrome_WidgetWin", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                 cls.IndexOf("WebView", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                catch { }
            }
            if (!shouldWake) return;

            _webViewWakeTimes[fgHwnd] = now;
            if (_webViewWakeTimes.Count > 24)
            {
                _webViewWakeTimes.Clear();
                _webViewWakeTimes[fgHwnd] = now;
            }
            try
            {
                // oleacc AccessibleObjectFromWindow reliably activates Chromium/Electron/WebView2 UIA trees
                Native.WakeAccessibilityObject(fgHwnd);
                List<IntPtr> children = Native.FindWebViewChildHwnds(fgHwnd);
                int limit = Math.Min(children.Count, 2);
                for (int i = 0; i < limit; i++)
                {
                    Native.WakeAccessibilityObject(children[i]);
                    IntPtr unused;
                    Native.SendMessageTimeout(children[i], Native.WM_GETOBJECT, IntPtr.Zero, (IntPtr)Native.OBJID_CLIENT, Native.SMTO_ABORTIFHUNG, 60, out unused);
                }

                // Also wake sibling Visual-Hosted WebView2 renderer (WhatsApp Desktop, New Outlook, New Teams)
                IntPtr renderHwnd = GetOrResolveHostedRenderHwnd(fgHwnd, winRc, channel);
                if (renderHwnd != IntPtr.Zero)
                {
                    Native.WakeAccessibilityObject(renderHwnd);
                    IntPtr unused;
                    Native.SendMessageTimeout(renderHwnd, Native.WM_GETOBJECT, IntPtr.Zero, (IntPtr)Native.OBJID_CLIENT, Native.SMTO_ABORTIFHUNG, 100, out unused);
                    Native.SendMessageTimeout(renderHwnd, Native.WM_GETOBJECT, IntPtr.Zero, (IntPtr)Native.UiaRootObjectId, Native.SMTO_ABORTIFHUNG, 100, out unused);
                }
            }
            catch { }
        }

        private static double GetDpiScaleForPoint(double xPx, double yPx)
        {
            return Native.GetDpiScaleForPoint((int)Math.Round(xPx), (int)Math.Round(yPx));
        }

        private void DispatchShow(IntPtr targetHwnd, Rect btnRectPx, string accentHex, string appName)
        {
            bool changed = (targetHwnd != _lastShownHwnd) ||
                           !string.Equals(_lastShownAccent, accentHex ?? "", StringComparison.OrdinalIgnoreCase) ||
                           _lastShownRectPx.IsEmpty ||
                           Math.Abs(_lastShownRectPx.Left - btnRectPx.Left) >= 2.0 ||
                           Math.Abs(_lastShownRectPx.Top - btnRectPx.Top) >= 2.0;

            if (!changed && _wandWindow.IsWandVisible) return;

            _lastShownHwnd = targetHwnd;
            _lastShownRectPx = btnRectPx;
            _lastShownAccent = accentHex ?? "#00A884";
            string hotkey = _host.CurrentSettings != null ? _host.CurrentSettings.HotkeyPreset : "Alt+Q";

            try
            {
                _app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_disposed || !_host.IsFloatingWandAllowed())
                    {
                        _wandWindow.HideWand();
                        return;
                    }
                    _wandWindow.ShowAtRectPx(targetHwnd, btnRectPx, accentHex, appName, hotkey);
                }));
            }
            catch { }
        }

        private void DispatchHide()
        {
            if (_lastShownHwnd == IntPtr.Zero && _lastShownRectPx.IsEmpty) return;
            _lastShownHwnd = IntPtr.Zero;
            _lastShownRectPx = Rect.Empty;
            _lastShownAccent = "";
            try
            {
                _app.Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (_wandWindow != null) _wandWindow.HideWand();
                }));
            }
            catch { }
        }

        public void ForceHideNow()
        {
            _lastShownHwnd = IntPtr.Zero;
            _lastShownRectPx = Rect.Empty;
            _lastShownAccent = "";
            if (_wandWindow != null) _wandWindow.HideWand();
        }

        public void Dispose()
        {
            _disposed = true;
            _stopEvent.Set();
            try
            {
                if (_workerThread != null && _workerThread.IsAlive)
                {
                    _workerThread.Join(300);
                }
            }
            catch { }
            try
            {
                if (_wandWindow != null) _wandWindow.Close();
            }
            catch { }
            _stopEvent.Dispose();
        }
    }

    // =========================================================================
    // 6. SETTINGS DIALOG WINDOW
    // =========================================================================
    internal class SettingsWindow : Window
    {
        private readonly QuickAssistHost _host;
        private System.Windows.Controls.PasswordBox _keyPassBox;
        private System.Windows.Controls.TextBox _keyPlainBox;
        private bool _keyVisible;
        private System.Windows.Controls.ComboBox _modelCombo;
        private System.Windows.Controls.ComboBox _hotkeyCombo;
        private System.Windows.Controls.CheckBox _instantCheck;
        private System.Windows.Controls.CheckBox _floatingWandCheck;
        private System.Windows.Controls.CheckBox _startupCheck;
        private List<SavedCommand> _savedCommands;
        private StackPanel _savedCmdListPanel;
        private System.Windows.Controls.TextBox _newCmdLabelBox;
        private System.Windows.Controls.TextBox _newCmdPromptBox;
        private TextBlock _savedCmdHeaderText;
        private TextBlock _statusText;
        private Border _updateBanner;
        private TextBlock _updateBannerTitle;
        private TextBlock _updateBannerNotes;
        private System.Windows.Controls.Button _updateNowBtn;
        private System.Windows.Controls.Button _checkUpdateBtn;

        public SettingsWindow(QuickAssistHost host)
        {
            _host = host;
            Title = "ZenWrite Quick Assist — Settings";
            Width = 420;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            Background = QuickMenuWindow.BrushFromHex("#121518");
            Foreground = QuickMenuWindow.BrushFromHex("#F2F4F5");
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI");

            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                using (System.Drawing.Icon appIcon = System.Drawing.Icon.ExtractAssociatedIcon(exePath))
                {
                    if (appIcon != null)
                    {
                        Icon = Imaging.CreateBitmapSourceFromHIcon(
                            appIcon.Handle,
                            Int32Rect.Empty,
                            System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
                    }
                }
            }
            catch { }

            AppSettings cfg = _host.CurrentSettings;
            _savedCommands = new List<SavedCommand>();
            if (cfg.CustomCommands != null)
            {
                for (int i = 0; i < cfg.CustomCommands.Count; i++)
                {
                    SavedCommand c = cfg.CustomCommands[i];
                    if (c != null && !string.IsNullOrWhiteSpace(c.Prompt))
                    {
                        _savedCommands.Add(new SavedCommand { Label = c.Label ?? "", Prompt = c.Prompt });
                    }
                }
            }

            StackPanel root = new StackPanel { Margin = new Thickness(20) };

            root.Children.Add(new TextBlock
            {
                Text = "\u2728 ZenWrite Quick Assist  v" + UpdateEngine.CurrentVersion,
                FontSize = 18,
                FontWeight = FontWeights.Bold,
                Foreground = QuickMenuWindow.BrushFromHex("#F2F4F5"),
                Margin = new Thickness(0, 0, 0, 4)
            });
            root.Children.Add(new TextBlock
            {
                Text = "Press your global hotkey inside Antigravity's typing box or any Windows app.",
                FontSize = 12,
                Foreground = QuickMenuWindow.BrushFromHex("#9BA3AB"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 16)
            });

            // API Keys
            root.Children.Add(MakeFieldLabel("Gemini API Key(s)  (comma-separated for auto-failover)"));
            DockPanel keyRow = new DockPanel { Margin = new Thickness(0, 4, 0, 4) };
            System.Windows.Controls.Button eyeBtn = new System.Windows.Controls.Button
            {
                Content = "Show",
                Width = 54,
                Margin = new Thickness(6, 0, 0, 0),
                Background = QuickMenuWindow.BrushFromHex("#22272D"),
                Foreground = QuickMenuWindow.BrushFromHex("#E6EDF3"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#333940")
            };
            DockPanel.SetDock(eyeBtn, Dock.Right);

            Grid keyContainer = new Grid();
            _keyPassBox = new System.Windows.Controls.PasswordBox
            {
                Password = cfg.ApiKey ?? "",
                Background = QuickMenuWindow.BrushFromHex("#1A1E22"),
                Foreground = QuickMenuWindow.BrushFromHex("#F2F4F5"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#333940"),
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 13
            };
            _keyPlainBox = new System.Windows.Controls.TextBox
            {
                Text = cfg.ApiKey ?? "",
                Background = QuickMenuWindow.BrushFromHex("#1A1E22"),
                Foreground = QuickMenuWindow.BrushFromHex("#F2F4F5"),
                CaretBrush = QuickMenuWindow.BrushFromHex("#F2F4F5"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#333940"),
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 13,
                Visibility = Visibility.Collapsed
            };
            keyContainer.Children.Add(_keyPassBox);
            keyContainer.Children.Add(_keyPlainBox);

            eyeBtn.Click += (s, e) =>
            {
                _keyVisible = !_keyVisible;
                if (_keyVisible)
                {
                    _keyPlainBox.Text = _keyPassBox.Password;
                    _keyPassBox.Visibility = Visibility.Collapsed;
                    _keyPlainBox.Visibility = Visibility.Visible;
                    eyeBtn.Content = "Hide";
                }
                else
                {
                    _keyPassBox.Password = _keyPlainBox.Text;
                    _keyPlainBox.Visibility = Visibility.Collapsed;
                    _keyPassBox.Visibility = Visibility.Visible;
                    eyeBtn.Content = "Show";
                }
            };
            keyRow.Children.Add(eyeBtn);
            keyRow.Children.Add(keyContainer);
            root.Children.Add(keyRow);

            root.Children.Add(new TextBlock
            {
                Text = "Stored locally in %APPDATA%\\ZenWrite\\quick-assist.json (never committed to Git).",
                FontSize = 11,
                Foreground = QuickMenuWindow.BrushFromHex("#7D8590"),
                Margin = new Thickness(0, 0, 0, 14)
            });

            // Model selector
            root.Children.Add(MakeFieldLabel("AI Model"));
            _modelCombo = new System.Windows.Controls.ComboBox
            {
                Margin = new Thickness(0, 4, 0, 12),
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 13,
                Foreground = QuickMenuWindow.BrushFromHex("#111827")
            };
            string[] modelOptions = new string[]
            {
                "auto",
                "gemini-3.5-flash-lite",
                "gemini-3.8-flash",
                "gemini-3.6-flash",
                "gemini-3.5-flash",
                "gemini-2.5-flash",
                "gemini-2.5-flash-lite"
            };
            for (int i = 0; i < modelOptions.Length; i++) _modelCombo.Items.Add(modelOptions[i]);
            _modelCombo.SelectedItem = modelOptions.Contains(cfg.AiModel) ? cfg.AiModel : "auto";
            root.Children.Add(_modelCombo);

            // Global Hotkey selector
            root.Children.Add(MakeFieldLabel("Global Quick-Typing Hotkey"));
            _hotkeyCombo = new System.Windows.Controls.ComboBox
            {
                Margin = new Thickness(0, 4, 0, 14),
                Padding = new Thickness(8, 6, 8, 6),
                FontSize = 13,
                Foreground = QuickMenuWindow.BrushFromHex("#111827")
            };
            string[] hotkeyOptions = new string[]
            {
                "Alt+Q",
                "Ctrl+Alt+Space",
                "Alt+W",
                "Ctrl+Alt+W",
                "Ctrl+Shift+Space"
            };
            for (int i = 0; i < hotkeyOptions.Length; i++) _hotkeyCombo.Items.Add(hotkeyOptions[i]);
            _hotkeyCombo.SelectedItem = hotkeyOptions.Contains(cfg.HotkeyPreset) ? cfg.HotkeyPreset : "Alt+Q";
            root.Children.Add(_hotkeyCombo);

            // Toggles
            _instantCheck = new System.Windows.Controls.CheckBox
            {
                Content = "Instant Replace Mode (skip preview card and paste immediately)",
                IsChecked = cfg.InstantReplace,
                Foreground = QuickMenuWindow.BrushFromHex("#E6EDF3"),
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 10)
            };
            root.Children.Add(_instantCheck);

            _floatingWandCheck = new System.Windows.Controls.CheckBox
            {
                Content = "Show floating ZenWrite wand button inside desktop apps",
                IsChecked = cfg.ShowFloatingWand,
                Foreground = QuickMenuWindow.BrushFromHex("#E6EDF3"),
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 10)
            };
            root.Children.Add(_floatingWandCheck);

            _startupCheck = new System.Windows.Controls.CheckBox
            {
                Content = "Start ZenWrite Quick Assist automatically with Windows",
                IsChecked = cfg.StartWithWindows,
                Foreground = QuickMenuWindow.BrushFromHex("#E6EDF3"),
                FontSize = 12.5,
                Margin = new Thickness(0, 0, 0, 12)
            };
            root.Children.Add(_startupCheck);

            // My Saved Commands manager (Shortcut: S)
            root.Children.Add(new Border
            {
                Height = 1,
                Background = QuickMenuWindow.BrushFromHex("#2E343A"),
                Margin = new Thickness(0, 2, 0, 10)
            });
            _savedCmdHeaderText = MakeFieldLabel("My Saved Commands (Shortcut: S)  \u00B7  " + _savedCommands.Count + "/" + SettingsStore.MaxCustomCommands);
            root.Children.Add(_savedCmdHeaderText);
            _savedCmdListPanel = new StackPanel { Margin = new Thickness(0, 6, 0, 8) };
            root.Children.Add(_savedCmdListPanel);

            _newCmdLabelBox = new System.Windows.Controls.TextBox
            {
                Background = QuickMenuWindow.BrushFromHex("#1A1F24"),
                Foreground = QuickMenuWindow.BrushFromHex("#F2F4F5"),
                CaretBrush = QuickMenuWindow.BrushFromHex("#F2F4F5"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#3A4149"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                FontSize = 12.5,
                MaxLength = 28,
                Margin = new Thickness(0, 0, 0, 5),
                ToolTip = "Short label (optional — e.g. Client Reply)"
            };
            root.Children.Add(MakeFieldLabel("New Command Name (optional)"));
            root.Children.Add(_newCmdLabelBox);

            DockPanel addCmdRow = new DockPanel { Margin = new Thickness(0, 4, 0, 12) };
            System.Windows.Controls.Button addCmdBtn = new System.Windows.Controls.Button
            {
                Content = "+ Add",
                Background = QuickMenuWindow.BrushFromHex("#22272E"),
                Foreground = QuickMenuWindow.BrushFromHex("#34D399"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#00A884"),
                BorderThickness = new Thickness(1),
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(6, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            DockPanel.SetDock(addCmdBtn, Dock.Right);
            _newCmdPromptBox = new System.Windows.Controls.TextBox
            {
                Background = QuickMenuWindow.BrushFromHex("#1A1F24"),
                Foreground = QuickMenuWindow.BrushFromHex("#F2F4F5"),
                CaretBrush = QuickMenuWindow.BrushFromHex("#F2F4F5"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#3A4149"),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                FontSize = 12.5,
                MaxLength = 280,
                ToolTip = "AI instruction (e.g. Reply politely in 2 short lines)"
            };
            Action addCmdAction = () =>
            {
                string promptVal = (_newCmdPromptBox.Text ?? "").Trim();
                if (promptVal.Length == 0)
                {
                    _statusText.Foreground = QuickMenuWindow.BrushFromHex("#FCA5A5");
                    _statusText.Text = "Enter an instruction to add a saved command.";
                    return;
                }
                if (_savedCommands.Count >= SettingsStore.MaxCustomCommands)
                {
                    _statusText.Foreground = QuickMenuWindow.BrushFromHex("#FCA5A5");
                    _statusText.Text = "Maximum " + SettingsStore.MaxCustomCommands + " saved commands reached.";
                    return;
                }
                string labelVal = (_newCmdLabelBox.Text ?? "").Trim();
                if (labelVal.Length == 0) labelVal = SettingsStore.MakeAutoCommandLabel(promptVal);
                _savedCommands.Add(new SavedCommand { Label = labelVal, Prompt = promptVal });
                _newCmdLabelBox.Text = "";
                _newCmdPromptBox.Text = "";
                RenderSavedCommandsList();
                _statusText.Foreground = QuickMenuWindow.BrushFromHex("#34D399");
                _statusText.Text = "Added \"" + labelVal + "\" — click Save Settings to keep it.";
            };
            addCmdBtn.Click += (s, e) => addCmdAction();
            addCmdRow.Children.Add(addCmdBtn);
            addCmdRow.Children.Add(_newCmdPromptBox);
            root.Children.Add(MakeFieldLabel("Instruction"));
            root.Children.Add(addCmdRow);
            RenderSavedCommandsList();

            // Auto-Update Banner (visible when an update is found)
            _updateBanner = new Border
            {
                Background = QuickMenuWindow.BrushFromHex("#1A2E28"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#00A884"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(10),
                Margin = new Thickness(0, 0, 0, 12),
                Visibility = Visibility.Collapsed
            };
            StackPanel bannerStack = new StackPanel();
            _updateBannerTitle = new TextBlock
            {
                FontSize = 12.5,
                FontWeight = FontWeights.Bold,
                Foreground = QuickMenuWindow.BrushFromHex("#34D399")
            };
            _updateBannerNotes = new TextBlock
            {
                FontSize = 11.5,
                Foreground = QuickMenuWindow.BrushFromHex("#D0D7DE"),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 3, 0, 8)
            };
            _updateNowBtn = new System.Windows.Controls.Button
            {
                Content = "\u2B07 Update & Restart Now",
                Background = QuickMenuWindow.BrushFromHex("#00A884"),
                Foreground = System.Windows.Media.Brushes.White,
                FontWeight = FontWeights.SemiBold,
                FontSize = 12.5,
                Padding = new Thickness(10, 6, 10, 6),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            _updateNowBtn.Click += async (s, e) => await RunOneClickUpdateAsync();
            bannerStack.Children.Add(_updateBannerTitle);
            bannerStack.Children.Add(_updateBannerNotes);
            bannerStack.Children.Add(_updateNowBtn);
            _updateBanner.Child = bannerStack;
            root.Children.Add(_updateBanner);

            // Save + Check for Updates buttons
            DockPanel btnRow = new DockPanel();
            _checkUpdateBtn = new System.Windows.Controls.Button
            {
                Content = "Check for Updates",
                Background = QuickMenuWindow.BrushFromHex("#22272E"),
                Foreground = QuickMenuWindow.BrushFromHex("#D0D7DE"),
                BorderBrush = QuickMenuWindow.BrushFromHex("#333B44"),
                BorderThickness = new Thickness(1),
                FontSize = 12.5,
                Padding = new Thickness(12, 9, 12, 9),
                Margin = new Thickness(8, 0, 0, 0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            DockPanel.SetDock(_checkUpdateBtn, Dock.Right);
            _checkUpdateBtn.Click += async (s, e) => await CheckUpdateInDialogAsync();
            btnRow.Children.Add(_checkUpdateBtn);

            System.Windows.Controls.Button saveBtn = new System.Windows.Controls.Button
            {
                Content = "Save Settings",
                Background = QuickMenuWindow.BrushFromHex("#00A884"),
                Foreground = System.Windows.Media.Brushes.White,
                FontWeight = FontWeights.SemiBold,
                FontSize = 13.5,
                Padding = new Thickness(12, 9, 12, 9),
                BorderThickness = new Thickness(0),
                Cursor = System.Windows.Input.Cursors.Hand
            };
            saveBtn.Click += (s, e) => SaveAndClose();
            btnRow.Children.Add(saveBtn);
            root.Children.Add(btnRow);

            _statusText = new TextBlock
            {
                FontSize = 12,
                Foreground = QuickMenuWindow.BrushFromHex("#34D399"),
                HorizontalAlignment = System.Windows.HorizontalAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 8, 0, 0)
            };
            root.Children.Add(_statusText);

            ScrollViewer scroller = new ScrollViewer
            {
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                MaxHeight = 620,
                Content = root
            };
            Content = scroller;

            if (_host != null && _host.AvailableUpdate != null && _host.AvailableUpdate.IsUpdateAvailable)
            {
                ShowUpdateBanner(_host.AvailableUpdate);
            }

            PreviewKeyDown += (s, e) =>
            {
                bool comboOpen = (_modelCombo != null && _modelCombo.IsDropDownOpen) || (_hotkeyCombo != null && _hotkeyCombo.IsDropDownOpen);
                if (e.Key == Key.Escape)
                {
                    if (comboOpen) return;
                    e.Handled = true;
                    Close();
                }
                else if (e.Key == Key.Enter)
                {
                    if (comboOpen) return;
                    IInputElement focused = Keyboard.FocusedElement;
                    if (focused == _newCmdLabelBox || focused == _newCmdPromptBox)
                    {
                        return;
                    }
                    if (focused is System.Windows.Controls.ComboBox || focused is System.Windows.Controls.ComboBoxItem || focused is System.Windows.Controls.Button)
                    {
                        return;
                    }
                    e.Handled = true;
                    SaveAndClose();
                }
            };
        }

        private void RenderSavedCommandsList()
        {
            if (_savedCmdListPanel == null) return;
            _savedCmdListPanel.Children.Clear();
            if (_savedCmdHeaderText != null)
            {
                _savedCmdHeaderText.Text = "My Saved Commands (Shortcut: S)  \u00B7  " + _savedCommands.Count + "/" + SettingsStore.MaxCustomCommands;
            }
            if (_savedCommands.Count == 0)
            {
                _savedCmdListPanel.Children.Add(new TextBlock
                {
                    Text = "No saved commands yet. Add one below.",
                    FontSize = 11.5,
                    Foreground = QuickMenuWindow.BrushFromHex("#8B949E"),
                    Margin = new Thickness(0, 2, 0, 2)
                });
                return;
            }
            for (int i = 0; i < _savedCommands.Count; i++)
            {
                int removeIdx = i;
                SavedCommand cmd = _savedCommands[i];
                Border rowBorder = new Border
                {
                    Background = QuickMenuWindow.BrushFromHex("#1A1F24"),
                    BorderBrush = QuickMenuWindow.BrushFromHex("#2E343A"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(5),
                    Padding = new Thickness(8, 5, 6, 5),
                    Margin = new Thickness(0, 0, 0, 4)
                };
                DockPanel dp = new DockPanel();
                System.Windows.Controls.Button delBtn = new System.Windows.Controls.Button
                {
                    Content = "\u2715",
                    Background = System.Windows.Media.Brushes.Transparent,
                    Foreground = QuickMenuWindow.BrushFromHex("#8B949E"),
                    BorderThickness = new Thickness(0),
                    FontSize = 11.5,
                    Padding = new Thickness(6, 2, 6, 2),
                    Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = "Delete command"
                };
                DockPanel.SetDock(delBtn, Dock.Right);
                delBtn.Click += (s, e) =>
                {
                    if (removeIdx >= 0 && removeIdx < _savedCommands.Count)
                    {
                        _savedCommands.RemoveAt(removeIdx);
                        RenderSavedCommandsList();
                    }
                };
                StackPanel meta = new StackPanel();
                meta.Children.Add(new TextBlock
                {
                    Text = cmd.Label,
                    FontSize = 12,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = QuickMenuWindow.BrushFromHex("#E6EDF3"),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                meta.Children.Add(new TextBlock
                {
                    Text = cmd.Prompt,
                    FontSize = 11,
                    Foreground = QuickMenuWindow.BrushFromHex("#8B949E"),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
                dp.Children.Add(delBtn);
                dp.Children.Add(meta);
                rowBorder.Child = dp;
                _savedCmdListPanel.Children.Add(rowBorder);
            }
        }

        private void ShowUpdateBanner(UpdateInfo info)
        {
            if (info == null || !info.IsUpdateAvailable) return;
            _updateBannerTitle.Text = "New Version Available: v" + info.Version + " (Current: v" + UpdateEngine.CurrentVersion + ")";
            _updateBannerNotes.Text = string.IsNullOrEmpty(info.Notes) ? "Click below to download and apply this update automatically." : info.Notes;
            _updateBanner.Visibility = Visibility.Visible;
        }

        private async Task CheckUpdateInDialogAsync()
        {
            if (_host == null) return;
            _checkUpdateBtn.IsEnabled = false;
            _statusText.Foreground = QuickMenuWindow.BrushFromHex("#A8B2BC");
            _statusText.Text = "Checking for updates...";
            try
            {
                UpdateInfo info = await _host.CheckForUpdatesAsync(false);
                if (!string.IsNullOrEmpty(info.Error))
                {
                    _statusText.Foreground = QuickMenuWindow.BrushFromHex("#FCA5A5");
                    _statusText.Text = "Update check failed: " + info.Error;
                }
                else if (info.IsUpdateAvailable)
                {
                    ShowUpdateBanner(info);
                    _statusText.Foreground = QuickMenuWindow.BrushFromHex("#34D399");
                    _statusText.Text = "Update v" + info.Version + " found!";
                }
                else
                {
                    _updateBanner.Visibility = Visibility.Collapsed;
                    _statusText.Foreground = QuickMenuWindow.BrushFromHex("#34D399");
                    _statusText.Text = "You're up to date (v" + UpdateEngine.CurrentVersion + ").";
                }
            }
            finally
            {
                _checkUpdateBtn.IsEnabled = true;
            }
        }

        private async Task RunOneClickUpdateAsync()
        {
            if (_host == null) return;
            _updateNowBtn.IsEnabled = false;
            _checkUpdateBtn.IsEnabled = false;
            string err = await _host.InstallAvailableUpdateAsync(msg =>
            {
                Dispatcher.Invoke(() =>
                {
                    _statusText.Foreground = QuickMenuWindow.BrushFromHex("#34D399");
                    _statusText.Text = msg;
                });
            });
            if (!string.IsNullOrEmpty(err))
            {
                _statusText.Foreground = QuickMenuWindow.BrushFromHex("#FCA5A5");
                _statusText.Text = err;
                _updateNowBtn.IsEnabled = true;
                _checkUpdateBtn.IsEnabled = true;
            }
        }

        private static TextBlock MakeFieldLabel(string text)
        {
            return new TextBlock
            {
                Text = text,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = QuickMenuWindow.BrushFromHex("#A8B2BC")
            };
        }

        private void SaveAndClose()
        {
            string rawKey = _keyVisible ? _keyPlainBox.Text : _keyPassBox.Password;
            AppSettings updated = new AppSettings
            {
                ApiKey = (rawKey ?? "").Trim(),
                AiModel = _modelCombo.SelectedItem != null ? _modelCombo.SelectedItem.ToString() : "auto",
                HotkeyPreset = _hotkeyCombo.SelectedItem != null ? _hotkeyCombo.SelectedItem.ToString() : "Alt+Q",
                InstantReplace = _instantCheck.IsChecked == true,
                ShowFloatingWand = _floatingWandCheck.IsChecked == true,
                StartWithWindows = _startupCheck.IsChecked == true,
                CustomCommands = new List<SavedCommand>(_savedCommands),
                CustomCommandsInitialized = true
            };

            string hotkeyMsg = _host.UpdateSettings(updated);
            if (!string.IsNullOrEmpty(hotkeyMsg))
            {
                _statusText.Foreground = QuickMenuWindow.BrushFromHex("#FCA5A5");
                _statusText.Text = hotkeyMsg;
                return;
            }

            _statusText.Foreground = QuickMenuWindow.BrushFromHex("#34D399");
            _statusText.Text = "Saved! Press " + updated.HotkeyPreset + " anywhere to use ZenWrite.";
            Close();
        }
    }

    // =========================================================================
    // 7. HIDDEN HOTKEY LISTENER + SYSTEM TRAY HOST
    // =========================================================================
    internal class QuickAssistHost : IDisposable
    {
        private const int HOTKEY_ID = 0x5A57; // 'ZW'
        private readonly System.Windows.Application _app;
        private readonly Window _hotkeyHostWindow;
        private HwndSource _hwndSource;
        private QuickMenuWindow _menuWindow;
        private FloatingWandWindow _floatingWandWindow;
        private FloatingWandTracker _floatingWandTracker;
        private SettingsWindow _settingsWindow;
        private WinForms.NotifyIcon _trayIcon;
        private WinForms.ToolStripMenuItem _pauseMenuItem;
        private WinForms.ToolStripMenuItem _instantMenuItem;
        private WinForms.ToolStripMenuItem _floatingWandMenuItem;
        private WinForms.ToolStripMenuItem _updateMenuItem;
        private volatile bool _paused;
        private volatile bool _capturing;
        private volatile bool _menuVisible;
        private volatile bool _settingsVisible;
        private bool _updateBalloonActive;
        private Icon _generatedIcon;

        public AppSettings CurrentSettings { get; private set; }
        public UpdateInfo AvailableUpdate { get; private set; }

        public QuickAssistHost(System.Windows.Application app)
        {
            _app = app;
            CurrentSettings = SettingsStore.Load();

            // Invisible message-only style host window for WM_HOTKEY
            _hotkeyHostWindow = new Window
            {
                Width = 0,
                Height = 0,
                WindowStyle = WindowStyle.None,
                ShowInTaskbar = false,
                ShowActivated = false,
                Visibility = Visibility.Hidden
            };
            WindowInteropHelper helper = new WindowInteropHelper(_hotkeyHostWindow);
            helper.EnsureHandle();
            _hwndSource = HwndSource.FromHwnd(helper.Handle);
            _hwndSource.AddHook(WndProc);

            _menuWindow = new QuickMenuWindow(this);
            _menuWindow.IsVisibleChanged += (s, e) => { _menuVisible = _menuWindow.IsVisible; };
            _floatingWandWindow = new FloatingWandWindow(OnFloatingWandClicked);
            _floatingWandTracker = new FloatingWandTracker(this, _app, _floatingWandWindow);
            SetupTrayIcon();
            RegisterConfiguredHotkey();

            // Show helpful tray notification on startup
            if (GeminiEngine.ParseApiKeys(CurrentSettings.ApiKey).Count == 0)
            {
                _trayIcon.ShowBalloonTip(4000, "ZenWrite Quick Assist Ready", "Add your Gemini API key in Settings, then press " + CurrentSettings.HotkeyPreset + " in Antigravity or any app.", WinForms.ToolTipIcon.Info);
                OpenSettingsWindow();
            }
            else
            {
                _trayIcon.ShowBalloonTip(3000, "ZenWrite Quick Assist Active", "Press " + CurrentSettings.HotkeyPreset + " inside Antigravity's typing box or any app.", WinForms.ToolTipIcon.Info);
            }

            // Silent background update check shortly after startup
            Task.Run(async () =>
            {
                await Task.Delay(3000).ConfigureAwait(false);
                await CheckForUpdatesAsync(true).ConfigureAwait(false);
            });
        }

        private void SetupTrayIcon()
        {
            _generatedIcon = ExtractAppIconOrFallback();
            _trayIcon = new WinForms.NotifyIcon
            {
                Icon = _generatedIcon,
                Text = "ZenWrite Quick Assist (" + CurrentSettings.HotkeyPreset + ")",
                Visible = true
            };

            WinForms.ContextMenuStrip menu = new WinForms.ContextMenuStrip();
            menu.Items.Add("Settings...", null, (s, e) => OpenSettingsWindow());

            _updateMenuItem = new WinForms.ToolStripMenuItem("Check for Updates...");
            _updateMenuItem.Click += async (s, e) => await CheckForUpdatesInteractiveAsync();
            menu.Items.Add(_updateMenuItem);

            _instantMenuItem = new WinForms.ToolStripMenuItem("Instant Replace Mode")
            {
                CheckOnClick = true,
                Checked = CurrentSettings.InstantReplace
            };
            _instantMenuItem.Click += (s, e) =>
            {
                CurrentSettings.InstantReplace = _instantMenuItem.Checked;
                SettingsStore.Save(CurrentSettings);
            };
            menu.Items.Add(_instantMenuItem);

            _floatingWandMenuItem = new WinForms.ToolStripMenuItem("Show Floating Wand Button")
            {
                CheckOnClick = true,
                Checked = CurrentSettings.ShowFloatingWand
            };
            _floatingWandMenuItem.Click += (s, e) =>
            {
                CurrentSettings.ShowFloatingWand = _floatingWandMenuItem.Checked;
                SettingsStore.Save(CurrentSettings);
                if (!CurrentSettings.ShowFloatingWand && _floatingWandTracker != null)
                {
                    _floatingWandTracker.ForceHideNow();
                }
            };
            menu.Items.Add(_floatingWandMenuItem);

            _pauseMenuItem = new WinForms.ToolStripMenuItem("Pause Global Hotkey")
            {
                CheckOnClick = true,
                Checked = false
            };
            _pauseMenuItem.Click += (s, e) =>
            {
                _paused = _pauseMenuItem.Checked;
                if (_paused)
                {
                    UnregisterCurrentHotkey();
                    if (_floatingWandTracker != null) _floatingWandTracker.ForceHideNow();
                }
                else
                {
                    RegisterConfiguredHotkey();
                }
            };
            menu.Items.Add(_pauseMenuItem);

            menu.Items.Add(new WinForms.ToolStripSeparator());
            menu.Items.Add("Quit ZenWrite Quick Assist", null, (s, e) =>
            {
                Dispose();
                _app.Shutdown();
            });

            _trayIcon.ContextMenuStrip = menu;
            _trayIcon.DoubleClick += (s, e) => OpenSettingsWindow();
            _trayIcon.BalloonTipClicked += (s, e) =>
            {
                if (_updateBalloonActive)
                {
                    _updateBalloonActive = false;
                    OpenSettingsWindow();
                }
            };
        }

        public async Task<UpdateInfo> CheckForUpdatesAsync(bool notifyIfAvailable)
        {
            UpdateInfo info = await UpdateEngine.CheckForUpdateAsync().ConfigureAwait(false);
            if (info != null && info.IsUpdateAvailable)
            {
                AvailableUpdate = info;
                _app.Dispatcher.Invoke(() =>
                {
                    if (_updateMenuItem != null)
                    {
                        _updateMenuItem.Text = "Update Available (v" + info.Version + ")...";
                    }
                    if (notifyIfAvailable && _trayIcon != null)
                    {
                        _updateBalloonActive = true;
                        _trayIcon.ShowBalloonTip(
                            6000,
                            "ZenWrite Quick Assist v" + info.Version + " Available",
                            "Click here or open Settings to install in 1 click.",
                            WinForms.ToolTipIcon.Info);
                    }
                });
            }
            return info;
        }

        private async Task CheckForUpdatesInteractiveAsync()
        {
            UpdateInfo info = await CheckForUpdatesAsync(false);
            _app.Dispatcher.Invoke(() =>
            {
                if (!string.IsNullOrEmpty(info.Error))
                {
                    if (_trayIcon != null)
                    {
                        _updateBalloonActive = false;
                        _trayIcon.ShowBalloonTip(3500, "ZenWrite Update Check", "Could not reach update server: " + info.Error, WinForms.ToolTipIcon.Warning);
                    }
                }
                else if (info.IsUpdateAvailable)
                {
                    OpenSettingsWindow();
                }
                else
                {
                    if (_trayIcon != null)
                    {
                        _updateBalloonActive = false;
                        _trayIcon.ShowBalloonTip(3000, "ZenWrite Quick Assist", "You are running the latest version (v" + UpdateEngine.CurrentVersion + ").", WinForms.ToolTipIcon.Info);
                    }
                }
            });
        }

        public async Task<string> InstallAvailableUpdateAsync(Action<string> onProgress)
        {
            string err = await UpdateEngine.DownloadAndLaunchUpdaterAsync(AvailableUpdate, onProgress);
            if (string.IsNullOrEmpty(err))
            {
                _app.Dispatcher.Invoke(() =>
                {
                    Dispose();
                    _app.Shutdown();
                });
            }
            return err;
        }

        private static Icon ExtractAppIconOrFallback()
        {
            try
            {
                string exePath = System.Reflection.Assembly.GetExecutingAssembly().Location;
                if (!string.IsNullOrEmpty(exePath) && File.Exists(exePath))
                {
                    Icon extracted = Icon.ExtractAssociatedIcon(exePath);
                    if (extracted != null)
                    {
                        return extracted;
                    }
                }
            }
            catch { }
            return CreateWandTrayIcon();
        }

        private static Icon CreateWandTrayIcon()
        {
            using (Bitmap bmp = new Bitmap(32, 32))
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(System.Drawing.Color.Transparent);

                // Dark rounded circle badge with emerald ring
                using (SolidBrush bg = new SolidBrush(System.Drawing.Color.FromArgb(255, 24, 28, 32)))
                    g.FillEllipse(bg, 1, 1, 30, 30);
                using (System.Drawing.Pen ring = new System.Drawing.Pen(System.Drawing.Color.FromArgb(255, 0, 168, 132), 2.2f))
                    g.DrawEllipse(ring, 2, 2, 28, 28);

                // Diagonal magic wand
                using (System.Drawing.Pen wand = new System.Drawing.Pen(System.Drawing.Color.White, 3.0f))
                {
                    wand.StartCap = LineCap.Round;
                    wand.EndCap = LineCap.Round;
                    g.DrawLine(wand, 9, 23, 21, 11);
                }

                // Sparkles
                using (SolidBrush sp = new SolidBrush(System.Drawing.Color.FromArgb(255, 52, 211, 153)))
                {
                    g.FillEllipse(sp, 11, 7, 4, 4);
                    g.FillEllipse(sp, 22, 16, 4, 4);
                    g.FillEllipse(sp, 21, 6, 3, 3);
                }

                IntPtr hIcon = bmp.GetHicon();
                Icon clone = (Icon)Icon.FromHandle(hIcon).Clone();
                Native.DestroyIcon(hIcon);
                return clone;
            }
        }

        private bool RegisterConfiguredHotkey()
        {
            UnregisterCurrentHotkey();
            uint mods, vk;
            SettingsStore.ParseHotkeyPreset(CurrentSettings.HotkeyPreset, out mods, out vk);
            bool ok = Native.RegisterHotKey(_hwndSource.Handle, HOTKEY_ID, mods, vk);
            if (_trayIcon != null)
            {
                _trayIcon.Text = "ZenWrite Quick Assist (" + CurrentSettings.HotkeyPreset + ")";
            }
            return ok;
        }

        private void UnregisterCurrentHotkey()
        {
            if (_hwndSource != null && _hwndSource.Handle != IntPtr.Zero)
            {
                Native.UnregisterHotKey(_hwndSource.Handle, HOTKEY_ID);
            }
        }

        public bool IsFloatingWandAllowed()
        {
            AppSettings cfg = CurrentSettings;
            if (cfg == null || !cfg.ShowFloatingWand) return false;
            if (_paused || _capturing || _menuVisible || _settingsVisible) return false;
            return true;
        }

        private void OnFloatingWandClicked(IntPtr targetHwnd, Native.POINT anchorPt)
        {
            if (_paused || _capturing) return;
            if (_menuWindow != null && _menuWindow.IsVisible)
            {
                _menuWindow.CancelAndHide(true);
                return;
            }
            TriggerQuickAssist(true, targetHwnd, anchorPt);
        }

        public bool SaveCustomCommand(string label, string prompt)
        {
            string cleanPrompt = (prompt ?? "").Trim();
            if (cleanPrompt.Length == 0) return false;
            if (cleanPrompt.Length > 280) cleanPrompt = cleanPrompt.Substring(0, 280);
            if (CurrentSettings.CustomCommands == null) CurrentSettings.CustomCommands = new List<SavedCommand>();
            if (CurrentSettings.CustomCommands.Count >= SettingsStore.MaxCustomCommands) return false;
            string cleanLabel = (label ?? "").Trim();
            if (cleanLabel.Length == 0) cleanLabel = SettingsStore.MakeAutoCommandLabel(cleanPrompt);
            if (cleanLabel.Length > 28) cleanLabel = cleanLabel.Substring(0, 28);
            CurrentSettings.CustomCommands.Add(new SavedCommand { Label = cleanLabel, Prompt = cleanPrompt });
            CurrentSettings.CustomCommandsInitialized = true;
            SettingsStore.Save(CurrentSettings);
            return true;
        }

        public string UpdateSettings(AppSettings updated)
        {
            CurrentSettings = updated;
            SettingsStore.Save(updated);
            if (_instantMenuItem != null) _instantMenuItem.Checked = updated.InstantReplace;
            if (_floatingWandMenuItem != null) _floatingWandMenuItem.Checked = updated.ShowFloatingWand;
            if (!updated.ShowFloatingWand && _floatingWandTracker != null)
            {
                _floatingWandTracker.ForceHideNow();
            }
            if (!_paused)
            {
                bool ok = RegisterConfiguredHotkey();
                if (!ok)
                {
                    return "Hotkey " + updated.HotkeyPreset + " is used by another app — try a different preset.";
                }
            }
            return "";
        }

        public void OpenSettingsWindow()
        {
            if (_settingsWindow != null && _settingsWindow.IsLoaded)
            {
                _settingsVisible = true;
                _settingsWindow.Activate();
                return;
            }
            _settingsWindow = new SettingsWindow(this);
            _settingsWindow.IsVisibleChanged += (s, e) => { _settingsVisible = _settingsWindow != null && _settingsWindow.IsVisible; };
            _settingsWindow.Closed += (s, e) => { _settingsVisible = false; };
            _settingsVisible = true;
            if (_floatingWandTracker != null) _floatingWandTracker.ForceHideNow();
            _settingsWindow.Show();
            _settingsWindow.Activate();
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == Native.WM_HOTKEY && wParam.ToInt32() == HOTKEY_ID)
            {
                handled = true;
                Native.AllowSetForegroundWindow(Native.ASFW_ANY);
                if (_menuWindow != null && _menuWindow.IsVisible)
                {
                    _menuWindow.CancelAndHide(true);
                    return IntPtr.Zero;
                }
                if (!_paused && !_capturing)
                {
                    TriggerQuickAssist();
                }
            }
            return IntPtr.Zero;
        }

        private void TriggerQuickAssist()
        {
            TriggerQuickAssist(false, IntPtr.Zero, null);
        }

        private void TriggerQuickAssist(bool fromWand, IntPtr overrideHwnd, Native.POINT? overrideAnchor)
        {
            _capturing = true;
            if (_floatingWandTracker != null) _floatingWandTracker.ForceHideNow();

            IntPtr fgHwnd = overrideHwnd != IntPtr.Zero ? overrideHwnd : Native.GetForegroundWindow();
            string proc = Native.GetProcessName(fgHwnd);
            string title = Native.GetWindowTitle(fgHwnd);
            Native.POINT curPt;
            if (overrideAnchor.HasValue)
            {
                curPt = overrideAnchor.Value;
            }
            else
            {
                Native.GetCursorPos(out curPt);
            }

            TargetAppContext ctx = GeminiEngine.ClassifyWindow(fgHwnd, proc, title);
            ctx.CursorPos = curPt;

            // Backup original clipboard on STA UI thread before background SendInput capture
            string savedClip;
            ctx.HadClipboardText = SafeClipboard.TryGetText(out savedClip);
            ctx.SavedClipboardText = savedClip;

            string sentinel = "__ZW_SENTINEL_" + Guid.NewGuid().ToString("N");
            SafeClipboard.TrySetText(sentinel);

            bool shouldReadThread = (ctx.Channel == "whatsapp" || ctx.Channel == "email" || ctx.Channel == "chat");
            if (shouldReadThread)
            {
                // Capture unobscured RAM-only chat snapshot synchronously while fgHwnd is foreground (~15-40ms)
                ThreadContextReader.CaptureWindowSnapshot(ctx, fgHwnd);
            }
            Task threadReadTask = shouldReadThread
                ? Task.Run(() => ThreadContextReader.CaptureIntoContext(ctx, fgHwnd, savedClip, 900))
                : null;

            Task.Run(() =>
            {
                try
                {
                    if (fromWand)
                    {
                        if (fgHwnd != IntPtr.Zero && Native.GetForegroundWindow() != fgHwnd)
                        {
                            Native.ForceForegroundWindow(fgHwnd, IntPtr.Zero, null);
                            Thread.Sleep(45);
                        }
                        Native.ReleaseAllModifiers();
                    }
                    else
                    {
                        // Wait until user releases Alt/Ctrl/Shift from the hotkey chord
                        Native.WaitForModifiersRelease(340);
                    }

                    // Step 1: Try copying current highlighted selection
                    Native.SendCtrlKey(Native.VK_C);
                    Thread.Sleep(95);

                    string afterCopy = "";
                    _app.Dispatcher.Invoke(() => SafeClipboard.TryGetText(out afterCopy));

                    if (!string.IsNullOrEmpty(afterCopy) && afterCopy != sentinel)
                    {
                        ctx.CapturedText = afterCopy;
                        ctx.WasWholeBox = false;
                    }
                    else
                    {
                        // Step 2: Nothing selected — select entire typing box & copy
                        Native.SendCtrlKey(Native.VK_A);
                        Thread.Sleep(55);
                        Native.SendCtrlKey(Native.VK_C);
                        Thread.Sleep(95);

                        string afterAll = "";
                        _app.Dispatcher.Invoke(() => SafeClipboard.TryGetText(out afterAll));

                        if (!string.IsNullOrEmpty(afterAll) && afterAll != sentinel)
                        {
                            ctx.CapturedText = afterAll;
                            ctx.WasWholeBox = true;
                        }
                        else
                        {
                            ctx.CapturedText = "";
                            ctx.WasWholeBox = false;
                        }
                    }

                    if (threadReadTask != null)
                    {
                        try { threadReadTask.Wait(450); } catch { }
                    }

                    // Restore original clipboard immediately so user never loses copied items
                    _app.Dispatcher.Invoke(() =>
                    {
                        SafeClipboard.RestoreIfSaved(ctx);
                        _capturing = false;
                        _menuWindow.ShowForContext(ctx);
                    });
                }
                catch
                {
                    _app.Dispatcher.Invoke(() =>
                    {
                        SafeClipboard.RestoreIfSaved(ctx);
                        _capturing = false;
                    });
                }
            });
        }

        public void Dispose()
        {
            UnregisterCurrentHotkey();
            if (_floatingWandTracker != null)
            {
                _floatingWandTracker.Dispose();
                _floatingWandTracker = null;
            }
            if (_trayIcon != null)
            {
                _trayIcon.Visible = false;
                _trayIcon.Dispose();
                _trayIcon = null;
            }
            if (_generatedIcon != null)
            {
                _generatedIcon.Dispose();
                _generatedIcon = null;
            }
            if (_hwndSource != null)
            {
                _hwndSource.Dispose();
                _hwndSource = null;
            }
        }
    }

    // =========================================================================
    // 8. ENTRY POINT + BUILT-IN SELF-TEST RUNNER (--self-test)
    // =========================================================================
    public static class Program
    {
        [STAThread]
        public static int Main(string[] args)
        {
            // Enforce TLS 1.2 + TLS 1.3 on .NET Framework 4.8 for Google Gemini HTTPS API
            ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12 | (SecurityProtocolType)12288;
            Native.EnablePerMonitorDpiAwareness();

            if (args != null && args.Length > 0 && string.Equals(args[0], "--self-test", StringComparison.OrdinalIgnoreCase))
            {
                return RunSelfTests();
            }

            bool createdNew;
            using (Mutex singleInstance = new Mutex(true, "Local\\ZenWriteQuickAssist_SingleInstance_v1", out createdNew))
            {
                if (!createdNew)
                {
                    WinForms.MessageBox.Show(
                        "ZenWrite Quick Assist is already running in your Windows System Tray (bottom-right).\n\nRight-click its icon to open Settings.",
                        "ZenWrite Quick Assist",
                        WinForms.MessageBoxButtons.OK,
                        WinForms.MessageBoxIcon.Information);
                    return 0;
                }

                System.Windows.Application app = new System.Windows.Application();
                app.ShutdownMode = ShutdownMode.OnExplicitShutdown;
                using (QuickAssistHost host = new QuickAssistHost(app))
                {
                    app.Run();
                }
            }
            return 0;
        }

        private static int RunSelfTests()
        {
            List<string> results = new List<string>();
            try
            {
                // 1. Multi-key parsing
                List<string> keys = GeminiEngine.ParseApiKeys("AIzaFakeKeyOne111111, AIzaFakeKeyTwo222222\nAIzaFakeKeyOne111111");
                if (keys.Count != 2) throw new Exception("Expected 2 deduplicated keys, got " + keys.Count);
                results.Add("PASS: ParseApiKeys deduplicated 2 keys");

                // 2. Model ladder (aligned with v2.6.8 Gemini 3.5 / 3.8 failover ladder)
                List<string> ladder = GeminiEngine.GetModelLadder("auto");
                if (ladder.Count != 6 || ladder[0] != "gemini-3.5-flash-lite" || ladder[1] != "gemini-3.8-flash")
                    throw new Exception("Unexpected default model ladder");
                results.Add("PASS: GetModelLadder synced with v2.6.8 (" + string.Join(", ", ladder.ToArray()) + ")");

                // 3. App classification (Antigravity, WhatsApp, Gmail, Slack)
                TargetAppContext agy = GeminiEngine.ClassifyWindow(IntPtr.Zero, "Antigravity", "ZenWrite - Antigravity");
                if (agy.Channel != "antigravity" || agy.AppName != "Antigravity") throw new Exception("Antigravity classify failed");

                TargetAppContext wa = GeminiEngine.ClassifyWindow(IntPtr.Zero, "WhatsApp", "WhatsApp");
                if (wa.Channel != "whatsapp" || wa.AccentHex != "#00A884") throw new Exception("WhatsApp classify failed");

                TargetAppContext gm = GeminiEngine.ClassifyWindow(IntPtr.Zero, "chrome", "Inbox - Gmail - Google Chrome");
                if (gm.Channel != "email" || gm.AppName != "Gmail") throw new Exception("Gmail classify failed");
                results.Add("PASS: Window classifier (Antigravity, WhatsApp, Gmail)");

                // 4. Channel-specific prompts
                string agyPrompt = GeminiEngine.BuildPrompt("clear-prompt", "fix login bug add dark mode", agy, "", "");
                if (!agyPrompt.Contains("AI Coding & Agent Assistant") || !agyPrompt.Contains("fix login bug add dark mode"))
                    throw new Exception("Antigravity prompt check failed");

                string agyImprovePrompt = GeminiEngine.BuildPrompt("improve", "expert openio and proceed", agy, "", "");
                if (!agyImprovePrompt.Contains("everyday English spelling") || agyImprovePrompt.Contains("execute immediately"))
                    throw new Exception("Antigravity improve prompt typo-first guardrail failed");

                string waPrompt = GeminiEngine.BuildPrompt("improve", "hey send files pls", wa, "", "");
                if (!waPrompt.Contains("WhatsApp-native formatting") || !waPrompt.Contains("double asterisks (**bold**)"))
                    throw new Exception("WhatsApp prompt check failed");
                results.Add("PASS: Channel-aware prompt builder (Antigravity + WhatsApp)");

                // 5. Missing API key returns structured API_KEY_MISSING without network call
                AiResult missing = GeminiEngine.GenerateAsync(new AppSettings { ApiKey = "" }, "test", false, false).GetAwaiter().GetResult();
                if (missing.Ok || missing.Code != "API_KEY_MISSING") throw new Exception("Missing key test failed");
                results.Add("PASS: Missing API key returns API_KEY_MISSING cleanly");

                // 6. Hotkey parser (default Alt+Q + Ctrl+Alt+Space)
                uint mods, vk;
                SettingsStore.ParseHotkeyPreset("Alt+Q", out mods, out vk);
                if (vk != 0x51 || (mods & Native.MOD_ALT) == 0)
                    throw new Exception("Default Alt+Q hotkey preset parsing failed");
                SettingsStore.ParseHotkeyPreset("Ctrl+Alt+Space", out mods, out vk);
                if (vk != 0x20 || (mods & Native.MOD_CONTROL) == 0 || (mods & Native.MOD_ALT) == 0)
                    throw new Exception("Ctrl+Alt+Space hotkey preset parsing failed");
                results.Add("PASS: Hotkey preset parser OK (Alt+Q default + Ctrl+Alt+Space)");

                // 7. WPF Window construction + live keyboard navigation tests (Antigravity & WhatsApp)
                System.Windows.Application smokeApp = new System.Windows.Application();
                QuickMenuWindow w = new QuickMenuWindow(null);
                if (w.AllowsTransparency != true || w.Topmost != true || w.ShowActivated != true) throw new Exception("WPF window properties mismatch");

                bool[] fullFlags = new bool[] { true, true, true, true, true, true, true, true, true, true };
                if (QuickMenuWindow.StepEnabledIndex(fullFlags, 0, -1) != 9) throw new Exception("Wrap-up from 0 failed");
                if (QuickMenuWindow.StepEnabledIndex(fullFlags, 9, 1) != 0) throw new Exception("Wrap-down from 9 failed");

                bool[] emptyBoxFlags = new bool[] { false, false, false, false, false, false, false, false, false, true };
                if (QuickMenuWindow.FirstEnabledIndex(emptyBoxFlags) != 9) throw new Exception("Empty-box first enabled failed");
                if (QuickMenuWindow.StepEnabledIndex(emptyBoxFlags, 9, 1) != 9) throw new Exception("Empty-box skip-disabled failed");

                bool[] mixedFlags = new bool[] { true, false, true, false };
                if (QuickMenuWindow.StepEnabledIndex(mixedFlags, 0, 1) != 2) throw new Exception("Skip disabled forward failed");
                if (QuickMenuWindow.StepEnabledIndex(mixedFlags, 2, -1) != 0) throw new Exception("Skip disabled backward failed");
                if (QuickMenuWindow.LastEnabledIndex(mixedFlags) != 2) throw new Exception("LastEnabledIndex failed");

                // Exercise live Antigravity menu (11 rows: Core 1-8 + Change case + Translate + Custom)
                agy.CapturedText = "test draft text";
                w.LoadContextForTest(agy);
                if (w.MenuEntryCount != 11 || w.SelectedMenuIndex != 0) throw new Exception("Antigravity initial menu mismatch");
                if (!w.HandleKey(Key.Down, Key.None, false, false) || w.SelectedMenuIndex != 1) throw new Exception("Down arrow failed");
                if (!w.HandleKey(Key.Up, Key.None, false, false) || w.SelectedMenuIndex != 0) throw new Exception("Up arrow failed");
                if (!w.HandleKey(Key.Up, Key.None, false, false) || w.SelectedMenuIndex != 10) throw new Exception("Wrap-up arrow failed");
                if (!w.HandleKey(Key.System, Key.Down, false, true) || w.SelectedMenuIndex != 0) throw new Exception("Key.System Down arrow failed");
                if (!w.HandleKey(Key.End, Key.None, false, false) || w.SelectedMenuIndex != 10) throw new Exception("End key failed");
                if (!w.HandleKey(Key.Up, Key.None, false, false) || w.SelectedMenuIndex != 9) throw new Exception("Step to Translate failed");
                if (!w.HandleKey(Key.Right, Key.None, false, false) || !w.IsTranslateExpanded || !w.IsLangFocusActive || w.SelectedLangIndex != 0) throw new Exception("Right expand Translate failed");
                if (!w.HandleKey(Key.Right, Key.None, false, false) || w.SelectedLangIndex != 1) throw new Exception("Translate Right chip failed");
                if (!w.HandleKey(Key.Left, Key.None, false, false) || w.SelectedLangIndex != 0) throw new Exception("Translate Left chip failed");
                if (!w.HandleKey(Key.Back, Key.None, false, false) || w.IsTranslateExpanded || w.IsLangFocusActive) throw new Exception("Translate Back collapse failed");

                // Exercise live WhatsApp menu (12 rows: Write a reply + Core 1-8 + Change case + Translate + Custom)
                wa.CapturedText = "";
                w.LoadContextForTest(wa);
                if (w.MenuEntryCount != 12 || w.SelectedMenuIndex != 0) throw new Exception("WhatsApp menu Write-a-reply initial row mismatch");
                if (!w.HandleKey(Key.Down, Key.None, false, false) || w.SelectedMenuIndex != 11) throw new Exception("WhatsApp empty-box skip-disabled to Custom failed");
                if (!w.HandleKey(Key.Up, Key.None, false, false) || w.SelectedMenuIndex != 0) throw new Exception("WhatsApp empty-box skip-disabled back to Write-a-reply failed");
                results.Add("PASS: WPF QuickMenuWindow + live arrow/Key.System/Translate-grid/Write-a-reply navigation verified");

                // 8. Auto-update version comparison, trusted URL check & manifest parser
                if (!UpdateEngine.IsNewerVersion("2.7.1", "2.7.0") ||
                    !UpdateEngine.IsNewerVersion("2.10.0", "2.7.0") ||
                    UpdateEngine.IsNewerVersion("2.7.0", "2.7.0") ||
                    UpdateEngine.IsNewerVersion("2.6.9", "2.7.0"))
                {
                    throw new Exception("UpdateEngine.IsNewerVersion comparison failed");
                }
                if (!UpdateEngine.IsTrustedDownloadUrl("https://raw.githubusercontent.com/khalifa-branding/ZenWrite/main/desktop-assistant/ZenWriteQuickAssist.exe") ||
                    UpdateEngine.IsTrustedDownloadUrl("https://evil.example.com/ZenWriteQuickAssist.exe") ||
                    UpdateEngine.IsTrustedDownloadUrl("http://raw.githubusercontent.com/khalifa-branding/ZenWrite/main/desktop-assistant/ZenWriteQuickAssist.exe"))
                {
                    throw new Exception("UpdateEngine.IsTrustedDownloadUrl security policy check failed");
                }
                string sampleManifest = "{\"version\":\"2.9.0\",\"releasedAt\":\"2026-12-05\",\"notes\":\"Bug fixes\",\"exeUrl\":\"https://raw.githubusercontent.com/khalifa-branding/ZenWrite/main/desktop-assistant/ZenWriteQuickAssist.exe\",\"sha256\":\"abc123\"}";
                UpdateInfo parsed = UpdateEngine.ParseUpdateManifest(sampleManifest);
                if (!parsed.IsUpdateAvailable || parsed.Version != "2.9.0" || parsed.Sha256 != "abc123")
                {
                    throw new Exception("UpdateEngine.ParseUpdateManifest failed");
                }
                results.Add("PASS: UpdateEngine version check, URL security guard & manifest parser OK");

                // 9. Auto-reply context reader & prompt builder
                if (!ThreadContextReader.IsNoiseText("10:42 AM") ||
                    !ThreadContextReader.IsNoiseText("Type a message") ||
                    ThreadContextReader.IsNoiseText("Can you share the PDF by 5pm?"))
                {
                    throw new Exception("ThreadContextReader.IsNoiseText filter failed");
                }
                List<TextFragment> sampleFrags = new List<TextFragment>
                {
                    new TextFragment { Text = "Hey are we still meeting at 4pm?", Left = 350, Top = 180, Right = 540, Bottom = 210 },
                    new TextFragment { Text = "Yes, let's make it 4:30pm", Left = 760, Top = 230, Right = 980, Bottom = 260 },
                    new TextFragment { Text = "Can you share the PDF by 5pm?", Left = 350, Top = 285, Right = 560, Bottom = 315 }
                };
                string builtCtx, builtSummary;
                if (!ThreadContextReader.BuildConversationFromFragments(sampleFrags, 280, 1000, "", out builtCtx, out builtSummary))
                {
                    throw new Exception("BuildConversationFromFragments failed");
                }
                if (!builtCtx.Contains("Other: Hey are we still meeting") ||
                    !builtCtx.Contains("You: Yes, let's make it 4:30pm") ||
                    builtSummary != "Can you share the PDF by 5pm?")
                {
                    throw new Exception("Unexpected conversation attribution: " + builtCtx);
                }
                wa.ThreadContext = builtCtx;
                wa.ThreadSummary = builtSummary;
                string waReplyPrompt = GeminiEngine.BuildPrompt("write-reply", "", wa, "", "");
                if (!waReplyPrompt.Contains("Can you share the PDF by 5pm?") || !waReplyPrompt.Contains("WhatsApp-native formatting"))
                {
                    throw new Exception("WhatsApp write-reply prompt builder failed");
                }
                string plainCtx, plainSummary;
                if (!ThreadContextReader.ParsePlainThreadLines("Type a message\nHey can we reschedule?\n4:15 PM\nWorks for 6pm instead?", "", out plainCtx, out plainSummary) ||
                    plainSummary != "Works for 6pm instead?" ||
                    !plainCtx.Contains("Hey can we reschedule?"))
                {
                    throw new Exception("ParsePlainThreadLines failed");
                }
                results.Add("PASS: ThreadContextReader spatial bubble + plain-line parser & Write-a-reply prompt OK");

                // 10. Visual JPEG encoder, non-hijack clipboard rule, and multimodal vision prompt
                using (System.Drawing.Bitmap testBmp = new System.Drawing.Bitmap(1600, 900, System.Drawing.Imaging.PixelFormat.Format24bppRgb))
                {
                    using (System.Drawing.Graphics tg = System.Drawing.Graphics.FromImage(testBmp))
                    {
                        tg.Clear(System.Drawing.Color.FromArgb(18, 22, 24));
                        using (System.Drawing.SolidBrush bubbleOut = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(0, 92, 75)))
                            tg.FillRectangle(bubbleOut, 980, 140, 480, 120);
                        using (System.Drawing.SolidBrush bubbleIn = new System.Drawing.SolidBrush(System.Drawing.Color.FromArgb(32, 44, 51)))
                            tg.FillRectangle(bubbleIn, 320, 320, 420, 90);
                    }
                    int jpgBytes;
                    string jpgB64 = ThreadContextReader.EncodeBitmapToJpegBase64(testBmp, 1280, 80L, out jpgBytes);
                    if (string.IsNullOrEmpty(jpgB64) || jpgBytes <= 500)
                        throw new Exception("EncodeBitmapToJpegBase64 produced empty or tiny JPEG");
                    byte[] decoded = Convert.FromBase64String(jpgB64);
                    if (decoded.Length < 4 || decoded[0] != 0xFF || decoded[1] != 0xD8)
                        throw new Exception("EncodeBitmapToJpegBase64 output does not start with JPEG SOI header");
                }

                TargetAppContext noHijackCtx = GeminiEngine.ClassifyWindow(IntPtr.Zero, "WhatsApp.Root", "WhatsApp");
                ThreadContextReader.CaptureIntoContext(noHijackCtx, IntPtr.Zero, "Paddle-only", 100);
                if (!string.IsNullOrEmpty(noHijackCtx.ThreadContext) || noHijackCtx.ThreadSource == "clipboard")
                {
                    throw new Exception("Stale clipboard hijack still triggered automatically");
                }

                TargetAppContext visCtx = GeminiEngine.ClassifyWindow(IntPtr.Zero, "WhatsApp.Root", "WhatsApp");
                visCtx.WindowImageBase64 = "ZmFrZQ==";
                visCtx.WindowImageMime = "image/jpeg";
                string visPrompt = GeminiEngine.BuildPrompt("write-reply", "", visCtx, "", "");
                if (!visPrompt.Contains("attached screenshot") || !visPrompt.Contains("sidebar"))
                {
                    throw new Exception("Multimodal vision write-reply prompt missing key instructions");
                }
                results.Add("PASS: Visual JPEG encoder, zero clipboard hijack & multimodal prompt OK");

                // 11. Win32 system-menu-mode filter (lone Alt release must not swallow arrows)
                if (!Native.IsMenuModeTrigger(Native.WM_SYSCOMMAND, 0xF100)) throw new Exception("SC_KEYMENU not blocked");
                if (!Native.IsMenuModeTrigger(Native.WM_SYSCOMMAND, 0xF100 | 0x0D)) throw new Exception("SC_KEYMENU low-bits not blocked");
                if (!Native.IsMenuModeTrigger(Native.WM_SYSKEYUP, 0x12)) throw new Exception("Alt SYSKEYUP not blocked");
                if (Native.IsMenuModeTrigger(Native.WM_SYSCOMMAND, 0xF060)) throw new Exception("SC_CLOSE wrongly blocked");
                if (Native.IsMenuModeTrigger(Native.WM_KEYDOWN, 0x28)) throw new Exception("Down arrow wrongly blocked");
                if (Native.IsMenuModeTrigger(Native.WM_SYSKEYDOWN, 0x73)) throw new Exception("Alt+F4 wrongly blocked");
                results.Add("PASS: Win32 menu-mode (SC_KEYMENU / lone Alt) filter blocks Alt only, passes arrows & Alt+F4");

                // 12. Offline Change Case converter & QuickMenuWindow Change case keyboard flow
                if (TextCaseConverter.Convert("Hello World", "lower") != "hello world")
                    throw new Exception("TextCaseConverter lower failed");
                if (TextCaseConverter.Convert("Hello World", "upper") != "HELLO WORLD")
                    throw new Exception("TextCaseConverter upper failed");
                if (TextCaseConverter.Convert("HELLO WORLD", "title") != "Hello World")
                    throw new Exception("TextCaseConverter ALL CAPS -> Title Case failed");
                if (TextCaseConverter.Convert("the lord of the rings", "title") != "The Lord of the Rings")
                    throw new Exception("TextCaseConverter minor words Title Case failed");
                if (TextCaseConverter.Convert("a guide: the art of war", "title") != "A Guide: The Art of War")
                    throw new Exception("TextCaseConverter colon Title Case failed");
                if (TextCaseConverter.Convert("HELLO WORLD. i'm here! HOW ARE YOU?", "sentence") != "Hello world. I'm here! How are you?")
                    throw new Exception("TextCaseConverter Sentence case failed");

                agy.CapturedText = "hello world";
                w.LoadContextForTest(agy);
                if (!w.HandleKey(Key.C, Key.None, false, false) || !w.IsCaseExpanded || !w.IsCaseFocusActive || w.SelectedCaseIndex != 0)
                    throw new Exception("Change case 'C' shortcut failed");
                if (!w.HandleKey(Key.Right, Key.None, false, false) || w.SelectedCaseIndex != 1)
                    throw new Exception("Change case Right chip navigation failed");
                if (!w.HandleKey(Key.Left, Key.None, false, false) || w.SelectedCaseIndex != 0)
                    throw new Exception("Change case Left chip navigation failed");
                if (!w.HandleKey(Key.Back, Key.None, false, false) || w.IsCaseExpanded || w.IsCaseFocusActive)
                    throw new Exception("Change case Back collapse failed");
                results.Add("PASS: Offline Change Case converter & QuickMenuWindow C-key/arrow chip navigation OK");

                // 13. Floating ZenWrite Wand Overlay: process filter, editable filter, Option 1 right-side math & legacy settings default
                JavaScriptSerializer cfgSer = new JavaScriptSerializer();
                AppSettings legacyCfg = cfgSer.Deserialize<AppSettings>("{\"ApiKey\":\"\",\"AiModel\":\"auto\",\"HotkeyPreset\":\"Alt+Q\",\"InstantReplace\":false,\"StartWithWindows\":true}");
                if (!legacyCfg.ShowFloatingWand) throw new Exception("Legacy config should default ShowFloatingWand to true");
                AppSettings disabledWandCfg = cfgSer.Deserialize<AppSettings>("{\"ShowFloatingWand\":false}");
                if (disabledWandCfg.ShowFloatingWand) throw new Exception("Explicit ShowFloatingWand=false not respected");

                if (!FloatingWandPositioner.IsSupportedDesktopProcess("WhatsApp.Root", "WhatsApp") ||
                    !FloatingWandPositioner.IsSupportedDesktopProcess("Antigravity", "ZenWrite - Antigravity") ||
                    !FloatingWandPositioner.IsSupportedDesktopProcess("ms-teams", "Microsoft Teams") ||
                    !FloatingWandPositioner.IsSupportedDesktopProcess("slack", "Slack") ||
                    !FloatingWandPositioner.IsSupportedDesktopProcess("olk", "Outlook") ||
                    !FloatingWandPositioner.IsSupportedDesktopProcess("ApplicationFrameHost", "WhatsApp") ||
                    FloatingWandPositioner.IsSupportedDesktopProcess("chrome", "WhatsApp - Google Chrome") ||
                    FloatingWandPositioner.IsSupportedDesktopProcess("msedge", "Gmail - Edge") ||
                    FloatingWandPositioner.IsSupportedDesktopProcess("LockApp", "Windows Default Lock Screen") ||
                    FloatingWandPositioner.IsSupportedDesktopProcess("ZenWriteQuickAssist", ""))
                {
                    throw new Exception("FloatingWandPositioner.IsSupportedDesktopProcess mismatch");
                }

                Rect waWin = new Rect(100, 80, 1200, 820);
                Rect waInput = new Rect(450, 836, 770, 44); // Stops before right-side Mic/Send
                Rect btnRect;
                if (!FloatingWandPositioner.ComputeButtonRectPx(waInput, waWin, "whatsapp", 1.0, out btnRect))
                    throw new Exception("WhatsApp compose bar wand positioning failed");
                if (btnRect.Width != 28 || btnRect.Left != (waInput.Right - 28 - 8) || btnRect.Top != (waInput.Top + 8))
                    throw new Exception("Unexpected WhatsApp Option 1 right-side coords: " + btnRect);

                Rect waWideInput = new Rect(450, 836, 840, 44); // Extends close to window right edge -> must clear Mic/Send
                if (!FloatingWandPositioner.ComputeButtonRectPx(waWideInput, waWin, "whatsapp", 1.0, out btnRect))
                    throw new Exception("WhatsApp wide bar wand positioning failed");
                if ((waWin.Right - btnRect.Right) < 46)
                    throw new Exception("WhatsApp Mic/Send right-edge clearance not applied: " + btnRect);

                Rect agyInput = new Rect(140, 700, 620, 92); // Multi-line Antigravity prompt box
                if (!FloatingWandPositioner.ComputeButtonRectPx(agyInput, waWin, "antigravity", 1.0, out btnRect))
                    throw new Exception("Antigravity prompt wand positioning failed");
                if (btnRect.Top != (agyInput.Bottom - 28 - 8))
                    throw new Exception("Antigravity multi-line bottom-right alignment mismatch: " + btnRect);

                Rect tinySearch = new Rect(150, 100, 90, 26);
                if (FloatingWandPositioner.ComputeButtonRectPx(tinySearch, waWin, "whatsapp", 1.0, out btnRect))
                    throw new Exception("Tiny search box should be rejected");

                if (!FloatingWandPositioner.IsEditableTypingField(UIA.ControlType.Edit, "Type a message", "", "", false, true, false, false, true, true, "whatsapp", waInput, waWin) ||
                    !FloatingWandPositioner.IsEditableTypingField(UIA.ControlType.ComboBox, "Message input", "", "max-h-[300px] cursor-text", false, true, false, false, true, true, "antigravity", agyInput, waWin) ||
                    FloatingWandPositioner.IsEditableTypingField(UIA.ControlType.ComboBox, "AI Model", "", "", false, true, false, false, true, false, "general", new Rect(100, 100, 180, 28), waWin) ||
                    FloatingWandPositioner.IsEditableTypingField(UIA.ControlType.Edit, "Search or start a new chat", "", "", false, true, false, false, true, true, "whatsapp", waInput, waWin) ||
                    FloatingWandPositioner.IsEditableTypingField(UIA.ControlType.Edit, "Search messages and people", "", "", false, true, false, false, true, true, "chat", waInput, waWin) ||
                    FloatingWandPositioner.IsEditableTypingField(UIA.ControlType.Edit, "Password", "", "", true, true, false, false, true, false, "general", waInput, waWin))
                {
                    throw new Exception("FloatingWandPositioner.IsEditableTypingField filter mismatch");
                }

                FloatingWandWindow fw = new FloatingWandWindow(null);
                if (fw.ShowActivated != false || fw.Topmost != true || fw.AllowsTransparency != true || fw.Focusable != false)
                    throw new Exception("FloatingWandWindow non-activating properties mismatch");

                // Prove MTA background thread can read IsHovered & IsWandVisible without throwing WPF cross-thread exception
                Exception mtaErr = null;
                Thread mtaCheck = new Thread(() =>
                {
                    try
                    {
                        bool h = fw.IsHovered;
                        bool v = fw.IsWandVisible;
                        if (h || v) throw new Exception("Expected hidden/unhovered initial wand state");
                    }
                    catch (Exception ex)
                    {
                        mtaErr = ex;
                    }
                });
                mtaCheck.SetApartmentState(ApartmentState.MTA);
                mtaCheck.Start();
                mtaCheck.Join(2000);
                if (mtaErr != null) throw new Exception("MTA thread access to FloatingWandWindow failed: " + mtaErr.Message);

                // Verify mixed-DPI guard rejects virtualized DWM mismatch and keeps consistent DWM bounds
                Native.RECT badDwm = new Native.RECT { Left = 1920, Top = 0, Right = 3840, Bottom = 1040 };
                Native.RECT scaledWin = new Native.RECT { Left = 2389, Top = -11, Right = 4812, Bottom = 1312 };
                Native.RECT chosenBad = Native.SelectConsistentWindowRect(badDwm, true, scaledWin);
                if (chosenBad.Left != 2389 || chosenBad.Bottom != 1312)
                    throw new Exception("SelectConsistentWindowRect failed to reject mixed-DPI DWM mismatch");

                Native.RECT goodWin = new Native.RECT { Left = 1911, Top = -9, Right = 3849, Bottom = 1049 };
                Native.RECT chosenGood = Native.SelectConsistentWindowRect(badDwm, true, goodWin);
                if (chosenGood.Left != 1920 || chosenGood.Bottom != 1040)
                    throw new Exception("SelectConsistentWindowRect rejected consistent DWM bounds");

                // Verify live Monitor 2 Antigravity Message input positioning at 100% DPI
                Rect m2BtnRect;
                bool m2Ok = FloatingWandPositioner.ComputeButtonRectPx(
                    new Rect(2560, 918, 1246, 49),
                    new Rect(1920, 0, 1920, 1040),
                    "antigravity",
                    1.0,
                    out m2BtnRect);
                if (!m2Ok || m2BtnRect.Left < 3750 || m2BtnRect.Left > 3790 || m2BtnRect.Top < 920 || m2BtnRect.Top > 940)
                    throw new Exception("Monitor 2 Antigravity wand rect mismatch: " + m2BtnRect.ToString());

                // Verify WinUI 3 Visual-Hosted WebView2 sibling rect matcher & live WhatsApp composer vs search box
                Native.RECT waHostRc = new Native.RECT { Left = 1910, Top = -10, Right = 3850, Bottom = 1050 };
                Native.RECT waWebRc = new Native.RECT { Left = 1920, Top = 1, Right = 3840, Bottom = 1040 };
                Native.RECT waInsetRc = new Native.RECT { Left = 2300, Top = 120, Right = 3820, Bottom = 1020 };
                Native.RECT otherMonRc = new Native.RECT { Left = 0, Top = 0, Right = 1920, Bottom = 1040 };
                if (!Native.IsRectMatchingHost(waWebRc, waHostRc) ||
                    !Native.IsRectMatchingHost(waInsetRc, waHostRc) ||
                    Native.IsRectMatchingHost(otherMonRc, waWebRc))
                {
                    throw new Exception("IsRectMatchingHost failed for Visual-Hosted WebView2 geometry");
                }

                Rect waWinRect = new Rect(2390, -10, 2420, 1320);
                Rect waMsgRect = new Rect(3085, 1238, 1636, 30);
                Rect waSearchRect = new Rect(2566, 144, 364, 26);
                if (!FloatingWandPositioner.IsEditableTypingField(
                        UIA.ControlType.Edit, "Type a message to Contact", "", "x1hx0egp", false, true, false, false, true, true, "whatsapp", waMsgRect, waWinRect) ||
                    FloatingWandPositioner.IsEditableTypingField(
                        UIA.ControlType.Edit, "Search or start a new chat", "", "html-input", false, true, false, false, true, true, "whatsapp", waSearchRect, waWinRect))
                {
                    throw new Exception("WhatsApp Desktop composer/search classification failed");
                }
                Rect waBtnRect;
                if (!FloatingWandPositioner.ComputeButtonRectPx(waMsgRect, waWinRect, "whatsapp", 1.25, out waBtnRect))
                    throw new Exception("WhatsApp Desktop ComputeButtonRectPx failed");

                results.Add("PASS: Floating ZenWrite Wand (Antigravity, WinUI 3 WebView2 sibling WhatsApp Desktop & mixed-DPI) OK");

                // 14. Saved Custom Commands defaults, JSON round-trip & QuickMenuWindow 'S' shortcut navigation
                List<SavedCommand> defCmds = SettingsStore.GetDefaultCustomCommands();
                if (defCmds == null || defCmds.Count != 3 || string.IsNullOrWhiteSpace(defCmds[0].Label) || string.IsNullOrWhiteSpace(defCmds[0].Prompt))
                    throw new Exception("GetDefaultCustomCommands must return 3 valid commands");
                if (SettingsStore.MakeAutoCommandLabel("Reply politely in two short sentences") != "Reply politely in")
                    throw new Exception("MakeAutoCommandLabel unexpected result");
                AppSettings cmdCfg = new AppSettings { CustomCommands = defCmds, CustomCommandsInitialized = true };
                string cmdJson = cfgSer.Serialize(cmdCfg);
                AppSettings cmdRoundTrip = cfgSer.Deserialize<AppSettings>(cmdJson);
                if (cmdRoundTrip == null || !cmdRoundTrip.CustomCommandsInitialized || cmdRoundTrip.CustomCommands == null || cmdRoundTrip.CustomCommands.Count != 3)
                    throw new Exception("SavedCommand JSON round-trip failed");
                w.LoadSavedCommandsForTest(defCmds);
                w.LoadContextForTest(agy);
                if (w.MenuEntryCount != 12) throw new Exception("Expected 12 menu rows with Saved Commands, got " + w.MenuEntryCount);
                if (!w.HandleKey(Key.S, Key.None, false, false) || !w.IsSavedExpanded || !w.IsSavedFocusActive || w.SelectedSavedIndex != 0)
                    throw new Exception("Key.S expand Saved Commands failed");
                if (!w.HandleKey(Key.Right, Key.None, false, false) || w.SelectedSavedIndex != 1)
                    throw new Exception("Saved Commands Right chip nav failed");
                if (!w.HandleKey(Key.Left, Key.None, false, false) || w.SelectedSavedIndex != 0)
                    throw new Exception("Saved Commands Left chip nav failed");
                if (!w.HandleKey(Key.Back, Key.None, false, false) || w.IsSavedExpanded || w.IsSavedFocusActive)
                    throw new Exception("Saved Commands Back collapse failed");
                w.LoadSavedCommandsForTest(null);
                results.Add("PASS: Saved Custom Commands defaults, JSON round-trip & 'S' chip navigation OK");

                File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zenwrite-quickassist-selftest.log"), results.ToArray());
                return 0;
            }
            catch (Exception ex)
            {
                results.Add("FAIL: " + ex.ToString());
                File.WriteAllLines(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "zenwrite-quickassist-selftest.log"), results.ToArray());
                return 1;
            }
        }
    }
}
