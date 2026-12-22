using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using Microsoft.Win32;

namespace DeadlineWidget.Services
{
    public static class Win32Service
    {
        private const int GWL_EXSTYLE = -20;
        private const int WS_EX_TOOLWINDOW = 0x00000080;
        private const int WS_EX_NOACTIVATE = 0x08000000;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);
        private static readonly IntPtr HWND_TOP = new IntPtr(0);
        private static readonly IntPtr HWND_NOTOPMOST = new IntPtr(-2);
        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;
        private const uint SWP_NOZORDER = 0x0004;
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;
        private const int SW_SHOW = 5;
        private const int SW_RESTORE = 9;

        [StructLayout(LayoutKind.Sequential)]
        public struct WinPoint
        {
            public int X;
            public int Y;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct WinRect
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        [DllImport("user32.dll")]
        public static extern bool GetCursorPos(out WinPoint lpPoint);

        [DllImport("user32.dll")]
        public static extern bool GetWindowRect(IntPtr hWnd, out WinRect lpRect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int X, int Y, int cx, int cy, uint uFlags);

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        [DllImport("user32.dll")]
        private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();

        [DllImport("user32.dll")]
        private static extern bool AttachThreadInput(uint idAttach, uint idAttachTo, bool fAttach);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        private static extern IntPtr SetProcessDpiAwarenessContext(IntPtr value);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern bool DestroyIcon(IntPtr hIcon);

        [DllImport("psapi.dll")]
        private static extern bool EmptyWorkingSet(IntPtr hProcess);

        // Non-blocking background GC + gentle working-set trim ONLY called during idle
        public static void CompactIdleMemory()
        {
            try
            {
                GC.Collect(2, GCCollectionMode.Optimized, false);
                EmptyWorkingSet(System.Diagnostics.Process.GetCurrentProcess().Handle);
            }
            catch { }
        }

        public static void EnableDpiAwareness()
        {
            try { SetProcessDpiAwarenessContext(new IntPtr(-4)); }
            catch
            {
                try { SetProcessDPIAware(); } catch { }
            }
        }

        // Zero-latency hardware-level window move in exact physical screen pixels (1:1 glued to cursor, zero DPI drift)
        public static void MoveWindowPixelDirect(IntPtr hwnd, int xPx, int yPx)
        {
            if (hwnd != IntPtr.Zero)
                SetWindowPos(hwnd, IntPtr.Zero, xPx, yPx, 0, 0, SWP_NOSIZE | SWP_NOZORDER | SWP_NOACTIVATE);
        }

        private static void GetDpiScale(Window refWin, out double scaleX, out double scaleY)
        {
            scaleX = 1.0;
            scaleY = 1.0;
            try
            {
                PresentationSource src = refWin != null ? PresentationSource.FromVisual(refWin) : null;
                if (src != null && src.CompositionTarget != null)
                {
                    scaleX = src.CompositionTarget.TransformToDevice.M11;
                    scaleY = src.CompositionTarget.TransformToDevice.M22;
                    return;
                }
                using (var g = System.Drawing.Graphics.FromHwnd(IntPtr.Zero))
                {
                    if (g.DpiX > 0) scaleX = g.DpiX / 96.0;
                    if (g.DpiY > 0) scaleY = g.DpiY / 96.0;
                }
            }
            catch { }
        }

        // Syncs WPF Window.Left / Top DIPs back from actual Win32 physical rect after direct pixel drag
        public static void SyncWpfPositionFromWin32(Window win)
        {
            if (win == null) return;
            try
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd == IntPtr.Zero) return;
                WinRect r;
                if (!GetWindowRect(hwnd, out r)) return;

                double scaleX, scaleY;
                GetDpiScale(win, out scaleX, out scaleY);
                win.Left = r.Left / scaleX;
                win.Top = r.Top / scaleY;
            }
            catch { }
        }

        public static void SetToolWindowStyle(Window win, bool hideFromAltTab)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd == IntPtr.Zero) return;
                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                if (hideFromAltTab)
                    SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW);
                else
                    SetWindowLong(hwnd, GWL_EXSTYLE, ex & ~WS_EX_TOOLWINDOW);
            }
            catch { }
        }

        public static void MakeNoActivatePopup(Window win)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd == IntPtr.Zero) return;
                int ex = GetWindowLong(hwnd, GWL_EXSTYLE);
                SetWindowLong(hwnd, GWL_EXSTYLE, ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE);
            }
            catch { }
        }

        // Reliably brings a WPF window to the very front, even when invoked from System Tray or another process
        public static void ForceBringToFront(Window win, bool keepTopmost)
        {
            if (win == null) return;
            try
            {
                if (win.WindowState == WindowState.Minimized)
                    win.WindowState = WindowState.Normal;

                if (!win.IsVisible)
                    win.Show();

                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd != IntPtr.Zero)
                {
                    ShowWindow(hwnd, SW_SHOW);
                    ShowWindow(hwnd, SW_RESTORE);

                    // Attach thread input briefly to bypass Windows foreground lock timeout cleanly
                    IntPtr fg = GetForegroundWindow();
                    uint fgPid;
                    uint fgThread = fg != IntPtr.Zero ? GetWindowThreadProcessId(fg, out fgPid) : 0;
                    uint curThread = GetCurrentThreadId();
                    bool attached = false;
                    if (fgThread != 0 && fgThread != curThread)
                        attached = AttachThreadInput(curThread, fgThread, true);

                    try
                    {
                        bool prevTop = win.Topmost;
                        win.Topmost = true;
                        SetWindowPos(hwnd, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_SHOWWINDOW);
                        SetForegroundWindow(hwnd);
                        win.Activate();
                        win.Topmost = keepTopmost;
                        if (!keepTopmost && prevTop)
                            SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
                    }
                    finally
                    {
                        if (attached)
                            AttachThreadInput(curThread, fgThread, false);
                    }
                }
                else
                {
                    win.Topmost = true;
                    win.Activate();
                    win.Topmost = keepTopmost;
                }
            }
            catch { }
        }

        public static void SendToBottom(Window win)
        {
            try
            {
                IntPtr hwnd = new WindowInteropHelper(win).Handle;
                if (hwnd != IntPtr.Zero)
                    SetWindowPos(hwnd, HWND_BOTTOM, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
            }
            catch { }
        }

        public static void ApplyPinMode(Window win, string mode)
        {
            if (win == null) return;
            if (mode == "topmost")
            {
                win.ShowInTaskbar = true;
                SetToolWindowStyle(win, false);
                win.Topmost = true;
            }
            else if (mode == "desktop")
            {
                win.ShowInTaskbar = false;
                SetToolWindowStyle(win, true);
                win.Topmost = false;
                SendToBottom(win);
            }
            else
            {
                win.ShowInTaskbar = true;
                SetToolWindowStyle(win, false);
                win.Topmost = false;
                try
                {
                    IntPtr hwnd = new WindowInteropHelper(win).Handle;
                    if (hwnd != IntPtr.Zero)
                        SetWindowPos(hwnd, HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
                }
                catch { }
            }
        }

        public static Rect GetWorkAreaForPoint(double dipX, double dipY, Window refWin)
        {
            try
            {
                double scaleX, scaleY;
                GetDpiScale(refWin, out scaleX, out scaleY);
                var pt = new System.Drawing.Point((int)(dipX * scaleX), (int)(dipY * scaleY));
                var scr = System.Windows.Forms.Screen.FromPoint(pt);
                var waPx = scr.WorkingArea;
                return new Rect(waPx.Left / scaleX, waPx.Top / scaleY, waPx.Width / scaleX, waPx.Height / scaleY);
            }
            catch
            {
                return SystemParameters.WorkArea;
            }
        }

        public static Rect GetWorkAreaForWindow(Window win)
        {
            try
            {
                double w = (win != null && win.ActualWidth > 10) ? win.ActualWidth : 412;
                double h = (win != null && win.ActualHeight > 10) ? win.ActualHeight : 420;
                double cx = (win != null && !double.IsNaN(win.Left)) ? (win.Left + w / 2.0) : 200;
                double cy = (win != null && !double.IsNaN(win.Top)) ? (win.Top + h / 2.0) : 200;
                return GetWorkAreaForPoint(cx, cy, win);
            }
            catch
            {
                return SystemParameters.WorkArea;
            }
        }

        public static void ClampAndSnapWindow(Window win, bool snapToEdge, double margin)
        {
            if (win == null) return;
            Rect wa = GetWorkAreaForWindow(win);
            double w = win.ActualWidth > 10 ? win.ActualWidth : win.Width;
            double h = win.ActualHeight > 10 ? win.ActualHeight : win.Height;
            if (double.IsNaN(w) || w <= 0) w = 412;
            if (double.IsNaN(h) || h <= 0) h = 420;

            double left = double.IsNaN(win.Left) ? wa.Right - w - margin : win.Left;
            double top = double.IsNaN(win.Top) ? wa.Top + margin : win.Top;

            if (snapToEdge)
            {
                double snapThreshold = 18;
                if (Math.Abs(left - (wa.Left + margin)) <= snapThreshold) left = wa.Left + margin;
                if (Math.Abs((left + w) - (wa.Right - margin)) <= snapThreshold) left = wa.Right - w - margin;
                if (Math.Abs(top - (wa.Top + margin)) <= snapThreshold) top = wa.Top + margin;
                if (Math.Abs((top + h) - (wa.Bottom - margin)) <= snapThreshold) top = wa.Bottom - h - margin;
            }

            // Strictly keep ENTIRE window inside usable monitor work area (never overflows off-screen!)
            double maxLeft = Math.Max(wa.Left + margin, wa.Right - w - margin);
            double maxTop = Math.Max(wa.Top + margin, wa.Bottom - h - margin);

            if (left < wa.Left + margin) left = wa.Left + margin;
            if (left > maxLeft) left = maxLeft;
            if (top < wa.Top + margin) top = wa.Top + margin;
            if (top > maxTop) top = maxTop;

            win.Left = Math.Round(left);
            win.Top = Math.Round(top);
        }

        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRegName = "DeadlineWidget";

        public static bool IsAutoStartEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    if (key == null) return false;
                    object val = key.GetValue(AppRegName);
                    return val != null && !string.IsNullOrWhiteSpace(val.ToString());
                }
            }
            catch { return false; }
        }

        public static bool SetAutoStart(bool enable, string exePath)
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return false;
                    if (enable)
                        key.SetValue(AppRegName, "\"" + exePath + "\"");
                    else
                        key.DeleteValue(AppRegName, false);
                    return true;
                }
            }
            catch { return false; }
        }
    }
}
