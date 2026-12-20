using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using UnityEngine;

namespace EscapeFromDWM
{
    internal static class WinApi
    {
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const uint GA_ROOT = 2;

        private const uint WM_MOUSEMOVE = 0x0200;
        private const uint WM_LBUTTONDOWN = 0x0201;
        private const uint WM_LBUTTONUP = 0x0202;
        private const uint WM_LBUTTONDBLCLK = 0x0203;
        private const uint WM_RBUTTONDOWN = 0x0204;
        private const uint WM_RBUTTONUP = 0x0205;
        private const uint WM_MBUTTONDOWN = 0x0207;
        private const uint WM_MBUTTONUP = 0x0208;
        private const uint WM_MOUSEWHEEL = 0x020A;
        private const uint WM_XBUTTONDOWN = 0x020B;
        private const uint WM_XBUTTONUP = 0x020C;

        private const uint WM_ACTIVATE = 0x0006;
        private const uint WM_NCHITTEST = 0x0084;
        private const uint WM_NCACTIVATE = 0x0086;
        private const uint WM_NCLBUTTONDOWN = 0x00A1;
        private const uint WM_NCLBUTTONDBLCLK = 0x00A3;
        private const uint WM_SYSCOMMAND = 0x0112;

        private const uint SMTO_BLOCK = 0x0001;
        private const uint SMTO_ABORTIFHUNG = 0x0002;
        private static readonly IntPtr DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2 = (IntPtr)(-4);

        private const int GWL_STYLE = -16;
        private const uint WS_POPUP = 0x80000000;
        private const uint WS_CAPTION = 0x00C00000;

        private const uint INPUT_MOUSE = 0;
        private const uint MOUSEEVENTF_LEFTDOWN = 0x0002;
        private const uint MOUSEEVENTF_LEFTUP = 0x0004;

        public const int MK_LBUTTON = 0x0001;
        public const int MK_RBUTTON = 0x0002;
        public const int MK_MBUTTON = 0x0010;
        private const int MK_XBUTTON1 = 0x0020;
        private const int MK_XBUTTON2 = 0x0040;
        private const int XBUTTON1 = 0x0001;
        private const int XBUTTON2 = 0x0002;

        private const int HTCAPTION = 2;
        private const int HTMINBUTTON = 8;
        private const int HTMAXBUTTON = 9;
        private const int HTCLOSE = 20;

        private static readonly IntPtr SC_MINIMIZE = (IntPtr)0xF020;
        private static readonly IntPtr SC_MAXIMIZE = (IntPtr)0xF030;
        private static readonly IntPtr SC_CLOSE = (IntPtr)0xF060;
        private static readonly IntPtr SC_RESTORE = (IntPtr)0xF120;

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint GW_HWNDPREV = 3;

        public const int VK_F7 = 0x76;

        private const uint MOD_NOREPEAT = 0x4000;
        private const int HOTKEY_ID = 0x5350;
        private const int WM_HOTKEY = 0x0312;
        private const uint PM_REMOVE = 0x0001;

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
        private struct MSG
        {
            public IntPtr hwnd;
            public uint message;
            public UIntPtr wParam;
            public IntPtr lParam;
            public uint time;
            public POINT pt;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct INPUT
        {
            public uint type;
            public InputUnion U;
        }

        [StructLayout(LayoutKind.Explicit)]
        private struct InputUnion
        {
            [FieldOffset(0)]
            public MOUSEINPUT mi;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MOUSEINPUT
        {
            public int dx;
            public int dy;
            public uint mouseData;
            public uint dwFlags;
            public uint time;
            public UIntPtr dwExtraInfo;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_MEMORY_COUNTERS_EX
        {
            public uint cb;
            public uint PageFaultCount;
            public UIntPtr PeakWorkingSetSize;
            public UIntPtr WorkingSetSize;
            public UIntPtr QuotaPeakPagedPoolUsage;
            public UIntPtr QuotaPagedPoolUsage;
            public UIntPtr QuotaPeakNonPagedPoolUsage;
            public UIntPtr QuotaNonPagedPoolUsage;
            public UIntPtr PagefileUsage;
            public UIntPtr PeakPagefileUsage;
            public UIntPtr PrivateUsage;
        }

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out RECT pvAttribute, int cbAttribute);

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool ScreenToClient(IntPtr hWnd, ref POINT lpPoint);

        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindowEx(IntPtr hwndParent, IntPtr hwndChildAfter, string lpszClass, string lpszWindow);

        [DllImport("user32.dll")]
        private static extern IntPtr RealChildWindowFromPoint(IntPtr hwndParent, POINT ptParentClientCoords);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentProcess();

        [DllImport("psapi.dll", SetLastError = true)]
        private static extern bool GetProcessMemoryInfo(IntPtr hProcess, out PROCESS_MEMORY_COUNTERS_EX counters, uint size);

        [DllImport("user32.dll")]
        private static extern IntPtr SetThreadDpiAwarenessContext(IntPtr dpiContext);

        [DllImport("user32.dll")]
        private static extern IntPtr WindowFromPoint(POINT Point);

        [DllImport("user32.dll")]
        private static extern IntPtr GetAncestor(IntPtr hwnd, uint gaFlags);

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SendMessageTimeout(
            IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam,
            uint fuFlags, uint uTimeout, out IntPtr lpdwResult);

        [DllImport("user32.dll")]
        private static extern bool IsZoomed(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        public static extern bool IsWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, System.Text.StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", EntryPoint = "GetWindowLong")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool BringWindowToTop(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern bool SetCursorPos(int X, int Y);

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out POINT lpPoint);

        [DllImport("user32.dll")]
        private static extern bool GetClipCursor(out RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool ClipCursor(IntPtr lpRect);

        [DllImport("user32.dll")]
        private static extern bool ClipCursor(ref RECT lpRect);

        [DllImport("user32.dll")]
        private static extern bool IsIconic(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);

        [DllImport("user32.dll")]
        public static extern short GetAsyncKeyState(int vKey);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("user32.dll")]
        private static extern bool PeekMessage(out MSG lpMsg, IntPtr hWnd, uint wMsgFilterMin, uint wMsgFilterMax, uint wRemoveMsg);

        [DllImport("user32.dll")]
        private static extern bool TranslateMessage(ref MSG lpMsg);

        [DllImport("user32.dll")]
        private static extern IntPtr DispatchMessage(ref MSG lpMsg);

        private static float _lastClickTime = -10f;
        private static int _lastClickX = 0;
        private static int _lastClickY = 0;
        private static IntPtr _lastClickHwnd = IntPtr.Zero;

        private static bool _dpiContextSupported = true;

        private static Thread _hotkeyThread;
        private static volatile bool _hotkeyThreadRunning = false;
        private static volatile int _hotkeyPendingPress = 0;

        public static bool IsHotkeyRegistered => _hotkeyThreadRunning;

        public static void InstallHotkey(int vk)
        {
            if (_hotkeyThread != null) return;
            _hotkeyPendingPress = 0;
            _hotkeyThreadRunning = true;
            _hotkeyThread = new Thread(() => HotkeyThreadProc(vk)) { IsBackground = true };
            _hotkeyThread.Start();
        }

        public static void UninstallHotkey()
        {
            _hotkeyThreadRunning = false;
            _hotkeyPendingPress = 0;
            _hotkeyThread = null;
        }

        public static bool ConsumeHotkeyPress()
        {
            return Interlocked.Exchange(ref _hotkeyPendingPress, 0) != 0;
        }

        private static void HotkeyThreadProc(int vk)
        {
            if (!RegisterHotKey(IntPtr.Zero, HOTKEY_ID, MOD_NOREPEAT, (uint)vk))
            {
                Plugin.Log?.LogWarning($"[Hotkey] RegisterHotKey failed vk=0x{vk:X} err={Marshal.GetLastWin32Error()}, fallback to GetAsyncKeyState.");
                _hotkeyThreadRunning = false;
                return;
            }

            while (_hotkeyThreadRunning)
            {
                MSG msg;
                while (PeekMessage(out msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    if (msg.message == WM_HOTKEY && (int)msg.wParam.ToUInt64() == HOTKEY_ID)
                    {
                        Interlocked.Exchange(ref _hotkeyPendingPress, 1);
                    }
                    TranslateMessage(ref msg);
                    DispatchMessage(ref msg);
                }
                Thread.Sleep(20);
            }
            UnregisterHotKey(IntPtr.Zero, HOTKEY_ID);
        }

        private static IntPtr EnterPerMonitorDpi()
        {
            if (!_dpiContextSupported) return IntPtr.Zero;
            try
            {
                return SetThreadDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
            }
            catch
            {
                _dpiContextSupported = false;
                return IntPtr.Zero;
            }
        }

        private static void RestoreDpi(IntPtr prev)
        {
            if (prev != IntPtr.Zero && _dpiContextSupported)
            {
                SetThreadDpiAwarenessContext(prev);
            }
        }

        private static void WakeUpChromiumIfNeeded(IntPtr rootHwnd)
        {
            string cls = GetWindowClassName(rootHwnd);
            if (cls == "Chrome_WidgetWin_1" || cls == "Chrome_WidgetWin_0")
            {
                PostMessage(rootHwnd, WM_NCACTIVATE, (IntPtr)1, IntPtr.Zero);
                PostMessage(rootHwnd, WM_ACTIVATE, (IntPtr)1, IntPtr.Zero);
            }
        }

        public static bool TryGetProcessMemory(out long privateBytes, out long workingSetBytes)
        {
            privateBytes = 0;
            workingSetBytes = 0;
            try
            {
                var pmc = new PROCESS_MEMORY_COUNTERS_EX { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX>() };
                if (GetProcessMemoryInfo(GetCurrentProcess(), out pmc, pmc.cb))
                {
                    privateBytes = (long)pmc.PrivateUsage.ToUInt64();
                    workingSetBytes = (long)pmc.WorkingSetSize.ToUInt64();
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static IntPtr MakeLParam(int x, int y)
        {
            return (IntPtr)((y << 16) | (x & 0xFFFF));
        }

        public static bool TryGetMonitorRect(int monitorIndex, out RECT rect)
        {
            var monitors = new List<RECT>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr hdc, ref RECT r, IntPtr data) =>
            {
                monitors.Add(r);
                return true;
            }, IntPtr.Zero);

            if (monitorIndex >= 0 && monitorIndex < monitors.Count)
            {
                rect = monitors[monitorIndex];
                return true;
            }

            rect = default;
            return false;
        }

        public static bool TryGetVisibleWindowRect(IntPtr rootHwnd, out RECT rect)
        {
            rect = default;
            if (rootHwnd == IntPtr.Zero || !IsWindow(rootHwnd)) return false;

            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                if (DwmGetWindowAttribute(rootHwnd, DWMWA_EXTENDED_FRAME_BOUNDS, out rect, Marshal.SizeOf<RECT>()) != 0)
                {
                    if (!GetWindowRect(rootHwnd, out rect)) return false;
                }

                return (rect.Right - rect.Left) > 0 && (rect.Bottom - rect.Top) > 0;
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void EnsureWindowOutsideEftMonitor(IntPtr newHwnd, IntPtr eftHwnd, RECT fallbackTargetRect)
        {
            if (newHwnd == IntPtr.Zero || eftHwnd == IntPtr.Zero) return;
            if (!TryGetVisibleWindowRect(newHwnd, out RECT newRect)) return;
            if (!TryGetVisibleWindowRect(eftHwnd, out RECT eftRect)) return;

            int cx = (newRect.Left + newRect.Right) / 2;
            int cy = (newRect.Top + newRect.Bottom) / 2;

            bool isOverEft = cx >= eftRect.Left && cx < eftRect.Right && cy >= eftRect.Top && cy < eftRect.Bottom;
            if (isOverEft)
            {
                SetWindowPos(newHwnd, IntPtr.Zero, fallbackTargetRect.Left + 40, fallbackTargetRect.Top + 40, 0, 0,
                    SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
            }
        }

        public static bool TryGetPointInRect(RECT rect, Vector2 uv, out int screenX, out int screenY)
        {
            int width = rect.Right - rect.Left;
            int height = rect.Bottom - rect.Top;
            if (width <= 0 || height <= 0)
            {
                screenX = 0;
                screenY = 0;
                return false;
            }

            screenX = rect.Left + Mathf.RoundToInt(uv.x * width);
            screenY = rect.Top + Mathf.RoundToInt(uv.y * height);
            return true;
        }

        public static bool TryGetWindowScreenPoint(IntPtr rootHwnd, Vector2 uv, out int screenX, out int screenY)
        {
            screenX = 0;
            screenY = 0;
            if (!TryGetVisibleWindowRect(rootHwnd, out RECT rect)) return false;
            return TryGetPointInRect(rect, uv, out screenX, out screenY);
        }

        public static IntPtr GetRootWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return IntPtr.Zero;
            IntPtr root = GetAncestor(hwnd, GA_ROOT);
            return root != IntPtr.Zero ? root : hwnd;
        }

        public static IntPtr GetRootWindowAtPoint(int screenX, int screenY)
        {
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                IntPtr hwnd = WindowFromPoint(new POINT { X = screenX, Y = screenY });
                return GetRootWindow(hwnd);
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static IntPtr ResolveSameProcessWindowAtPoint(IntPtr baseRootHwnd, int screenX, int screenY)
        {
            if (baseRootHwnd == IntPtr.Zero) return IntPtr.Zero;

            IntPtr underCursor = GetRootWindowAtPoint(screenX, screenY);
            if (underCursor == IntPtr.Zero || underCursor == baseRootHwnd) return baseRootHwnd;

            GetWindowThreadProcessId(baseRootHwnd, out uint basePid);
            GetWindowThreadProcessId(underCursor, out uint cursorPid);

            return (basePid != 0 && basePid == cursorPid) ? underCursor : baseRootHwnd;
        }

        public static string GetWindowClassName(IntPtr hWnd)
        {
            if (hWnd == IntPtr.Zero) return string.Empty;
            var sb = new System.Text.StringBuilder(128);
            int len = GetClassName(hWnd, sb, sb.Capacity);
            return len > 0 ? sb.ToString(0, len) : string.Empty;
        }

        public static bool AreSameProcess(IntPtr hwndA, IntPtr hwndB)
        {
            if (hwndA == IntPtr.Zero || hwndB == IntPtr.Zero) return false;
            GetWindowThreadProcessId(hwndA, out uint pidA);
            GetWindowThreadProcessId(hwndB, out uint pidB);
            return pidA != 0 && pidA == pidB;
        }

        public static bool IsMicroClickTarget(IntPtr baseRootHwnd, IntPtr resolvedRootHwnd, int sx, int sy, out bool needsForceFocus, out string reason)
        {
            needsForceFocus = false;
            reason = string.Empty;
            if (resolvedRootHwnd == IntPtr.Zero) return false;

            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                string rootCls = GetWindowClassName(resolvedRootHwnd);
                if (rootCls == "#32768")
                {
                    reason = "Win32Menu";
                    return true;
                }

                uint style = unchecked((uint)GetWindowLong(resolvedRootHwnd, GWL_STYLE));
                bool isPopupNoCaption = (style & WS_POPUP) != 0 && (style & WS_CAPTION) == 0;
                if (isPopupNoCaption && rootCls.StartsWith("Chrome_WidgetWin_", StringComparison.Ordinal))
                {
                    reason = "ChromePopup";
                    return true;
                }

                IntPtr deepest = FindDeepestChildAt(resolvedRootHwnd, sx, sy);
                if (GetWindowClassName(deepest) == "SysTreeView32")
                {
                    needsForceFocus = true;
                    reason = "SysTreeView32";
                    return true;
                }

                return false;
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendRealLeftDown()
        {
            var inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dwFlags = MOUSEEVENTF_LEFTDOWN;
            SendInput(1, inputs, Marshal.SizeOf<INPUT>());
        }

        public static void SendRealLeftUp()
        {
            var inputs = new INPUT[1];
            inputs[0].type = INPUT_MOUSE;
            inputs[0].U.mi.dwFlags = MOUSEEVENTF_LEFTUP;
            SendInput(1, inputs, Marshal.SizeOf<INPUT>());
        }

        public static IntPtr GetWindowAbove(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return IntPtr.Zero;
            return GetWindow(hwnd, GW_HWNDPREV);
        }

        public static void RestoreZOrderBelow(IntPtr hwnd, IntPtr insertAfterHwnd)
        {
            if (hwnd == IntPtr.Zero || insertAfterHwnd == IntPtr.Zero || hwnd == insertAfterHwnd) return;
            if (!IsWindow(hwnd) || !IsWindow(insertAfterHwnd)) return;
            SetWindowPos(hwnd, insertAfterHwnd, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
        }

        public static void BringWindowBelowEft(IntPtr windowHwnd, IntPtr eftHwnd)
        {
            if (windowHwnd == IntPtr.Zero || eftHwnd == IntPtr.Zero || windowHwnd == eftHwnd) return;
            if (!IsWindow(windowHwnd) || !IsWindow(eftHwnd)) return;
            SetWindowPos(windowHwnd, eftHwnd, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
        }

        public static void ClearClipCursor()
        {
            ClipCursor(IntPtr.Zero);
        }

        public static bool EnsureCursorInsideGameRect(RECT eftRect)
        {
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                bool hasClip = GetClipCursor(out RECT clipRect);
                bool hasPos = GetCursorPos(out POINT pt);

                int cx = (eftRect.Left + eftRect.Right) / 2;
                int cy = (eftRect.Top + eftRect.Bottom) / 2;

                bool clipIsTightCenter = hasClip &&
                    clipRect.Left >= cx - 2 && clipRect.Right <= cx + 2 &&
                    clipRect.Top >= cy - 2 && clipRect.Bottom <= cy + 2;

                bool driftedFromCenter = hasPos && (
                    Mathf.Abs(pt.X - cx) > 4 || Mathf.Abs(pt.Y - cy) > 4);

                if (!clipIsTightCenter || driftedFromCenter)
                {
                    RECT lockRect = new RECT { Left = cx, Top = cy, Right = cx + 1, Bottom = cy + 1 };
                    ClipCursor(ref lockRect);
                    SetCursorPos(cx, cy);
                    return true;
                }

                return false;
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void ForceFocusWindow(IntPtr targetHwnd)
        {
            if (targetHwnd == IntPtr.Zero || !IsWindow(targetHwnd)) return;
            if (GetForegroundWindow() == targetHwnd) return;

            if (IsIconic(targetHwnd)) ShowWindow(targetHwnd, 9); // SW_RESTORE
            BringWindowToTop(targetHwnd);
            if (!SetForegroundWindow(targetHwnd) && GetForegroundWindow() != targetHwnd)
            {
                SwitchToThisWindow(targetHwnd, true);
            }
        }

        private static IntPtr FindDeepestChildAt(IntPtr rootHwnd, int screenX, int screenY)
        {
            IntPtr current = rootHwnd;
            for (int i = 0; i < 8; i++)
            {
                POINT pt = new POINT { X = screenX, Y = screenY };
                ScreenToClient(current, ref pt);
                IntPtr child = RealChildWindowFromPoint(current, pt);
                if (child == IntPtr.Zero || child == current) break;
                if (GetWindowClassName(child) == "Intermediate D3D Window")
                {
                    IntPtr renderHost = FindWindowEx(current, IntPtr.Zero, "Chrome_RenderWidgetHostHWND", null);
                    if (renderHost != IntPtr.Zero) current = renderHost;
                    break;
                }
                current = child;
            }
            return current;
        }

        public static void SendMouseMove(IntPtr rootHwnd, int sx, int sy, int mkFlags)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                PostMessage(target, WM_MOUSEMOVE, (IntPtr)mkFlags, MakeLParam(clientPt.X, clientPt.Y));
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendMouseDownAtPoint(IntPtr rootHwnd, int sx, int sy)
        {
            if (rootHwnd == IntPtr.Zero) return;

            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                int hit = 1;
                if (SendMessageTimeout(rootHwnd, WM_NCHITTEST, IntPtr.Zero, MakeLParam(sx, sy),
                    SMTO_BLOCK | SMTO_ABORTIFHUNG, 5, out IntPtr hitRes) != IntPtr.Zero)
                {
                    hit = hitRes.ToInt32();
                }
                if (hit == HTCLOSE) { PostMessage(rootHwnd, WM_SYSCOMMAND, SC_CLOSE, IntPtr.Zero); return; }
                if (hit == HTMINBUTTON) { PostMessage(rootHwnd, WM_SYSCOMMAND, SC_MINIMIZE, IntPtr.Zero); return; }
                if (hit == HTMAXBUTTON)
                {
                    PostMessage(rootHwnd, WM_SYSCOMMAND, IsZoomed(rootHwnd) ? SC_RESTORE : SC_MAXIMIZE, IntPtr.Zero);
                    return;
                }

                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                IntPtr lParam = MakeLParam(clientPt.X, clientPt.Y);

                bool isDblClick = (Time.unscaledTime - _lastClickTime) < 0.45f
                                  && target == _lastClickHwnd
                                  && Mathf.Abs(sx - _lastClickX) < 6
                                  && Mathf.Abs(sy - _lastClickY) < 6;

                _lastClickTime = Time.unscaledTime;
                _lastClickX = sx;
                _lastClickY = sy;
                _lastClickHwnd = target;

                if (hit == HTCAPTION)
                {
                    IntPtr ncLParam = MakeLParam(sx, sy);
                    PostMessage(rootHwnd, isDblClick ? WM_NCLBUTTONDBLCLK : WM_NCLBUTTONDOWN, (IntPtr)HTCAPTION, ncLParam);
                    return;
                }

                if (target == rootHwnd)
                {
                    WakeUpChromiumIfNeeded(rootHwnd);
                }

                PostMessage(target, WM_MOUSEMOVE, IntPtr.Zero, lParam);
                if (isDblClick)
                {
                    PostMessage(target, WM_LBUTTONDBLCLK, (IntPtr)MK_LBUTTON, lParam);
                }
                else
                {
                    PostMessage(target, WM_LBUTTONDOWN, (IntPtr)MK_LBUTTON, lParam);
                }
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendMouseUpAtPoint(IntPtr rootHwnd, int sx, int sy)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                PostMessage(target, WM_LBUTTONUP, IntPtr.Zero, MakeLParam(clientPt.X, clientPt.Y));
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendRightDownAtPoint(IntPtr rootHwnd, int sx, int sy)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                WakeUpChromiumIfNeeded(rootHwnd);
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                IntPtr lParam = MakeLParam(clientPt.X, clientPt.Y);
                PostMessage(target, WM_MOUSEMOVE, IntPtr.Zero, lParam);
                PostMessage(target, WM_RBUTTONDOWN, (IntPtr)MK_RBUTTON, lParam);
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendRightUpAtPoint(IntPtr rootHwnd, int sx, int sy)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                PostMessage(target, WM_RBUTTONUP, IntPtr.Zero, MakeLParam(clientPt.X, clientPt.Y));
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendMiddleDownAtPoint(IntPtr rootHwnd, int sx, int sy)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                WakeUpChromiumIfNeeded(rootHwnd);
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                IntPtr lParam = MakeLParam(clientPt.X, clientPt.Y);
                PostMessage(target, WM_MOUSEMOVE, IntPtr.Zero, lParam);
                PostMessage(target, WM_MBUTTONDOWN, (IntPtr)MK_MBUTTON, lParam);
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendMiddleUpAtPoint(IntPtr rootHwnd, int sx, int sy)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                PostMessage(target, WM_MBUTTONUP, IntPtr.Zero, MakeLParam(clientPt.X, clientPt.Y));
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendXButtonDownAtPoint(IntPtr rootHwnd, int sx, int sy, int buttonIndex)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                int xBtn = buttonIndex == 1 ? XBUTTON1 : XBUTTON2;
                int mk = buttonIndex == 1 ? MK_XBUTTON1 : MK_XBUTTON2;
                IntPtr wParam = (IntPtr)((xBtn << 16) | mk);
                PostMessage(target, WM_XBUTTONDOWN, wParam, MakeLParam(clientPt.X, clientPt.Y));
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendXButtonUpAtPoint(IntPtr rootHwnd, int sx, int sy, int buttonIndex)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                POINT clientPt = new POINT { X = sx, Y = sy };
                ScreenToClient(target, ref clientPt);
                int xBtn = buttonIndex == 1 ? XBUTTON1 : XBUTTON2;
                IntPtr wParam = (IntPtr)(xBtn << 16);
                PostMessage(target, WM_XBUTTONUP, wParam, MakeLParam(clientPt.X, clientPt.Y));
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static void SendMouseWheelAtPoint(IntPtr rootHwnd, int sx, int sy, int wheelDelta)
        {
            if (rootHwnd == IntPtr.Zero) return;
            IntPtr prevDpi = EnterPerMonitorDpi();
            try
            {
                IntPtr target = FindDeepestChildAt(rootHwnd, sx, sy);
                IntPtr lParam = MakeLParam(sx, sy);
                IntPtr wParam = (IntPtr)(((long)(short)wheelDelta) << 16);
                PostMessage(target, WM_MOUSEWHEEL, wParam, lParam);
            }
            finally
            {
                RestoreDpi(prevDpi);
            }
        }

        public static int KeyCodeToVirtualKey(KeyCode key)
        {
            if (key >= KeyCode.F1 && key <= KeyCode.F12)
                return 0x70 + (key - KeyCode.F1);
            if (key >= KeyCode.A && key <= KeyCode.Z)
                return 0x41 + (key - KeyCode.A);
            if (key >= KeyCode.Alpha0 && key <= KeyCode.Alpha9)
                return 0x30 + (key - KeyCode.Alpha0);

            return key switch
            {
                KeyCode.Mouse2 => 0x04,
                KeyCode.Mouse3 => 0x05,
                KeyCode.Mouse4 => 0x06,
                KeyCode.LeftAlt => 0xA4,
                KeyCode.RightAlt => 0xA5,
                KeyCode.BackQuote => 0xC0,
                KeyCode.CapsLock => 0x14,
                KeyCode.Insert => 0x2D,
                KeyCode.Delete => 0x2E,
                KeyCode.Home => 0x24,
                KeyCode.End => 0x23,
                KeyCode.PageUp => 0x21,
                KeyCode.PageDown => 0x22,
                _ => VK_F7
            };
        }
    }
}