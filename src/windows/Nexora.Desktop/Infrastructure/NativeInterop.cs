using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;

namespace Nexora.Desktop.Infrastructure;

public static partial class NativeInterop
{
    private const int GwlExStyle = -20;
    private const int WsExToolWindow = 0x00000080;
    private const int WsExNoActivate = 0x08000000;

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int GetWindowLong(IntPtr hWnd, int nIndex);

    [DllImport("user32.dll", SetLastError = true)]
    private static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);

    [DllImport("user32.dll")]
    private static extern IntPtr GetForegroundWindow();

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool SetForegroundWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool IsWindow(IntPtr hWnd);

    [DllImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool GetWindowRect(IntPtr hWnd, out RECT lpRect);

    [DllImport("shell32.dll")]
    private static extern int SHQueryUserNotificationState(out int pquns);

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern IntPtr OpenProcess(uint dwDesiredAccess, [MarshalAs(UnmanagedType.Bool)] bool bInheritHandle, uint dwProcessId);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool QueryFullProcessImageName(IntPtr hProcess, int dwFlags, StringBuilder lpExeName, ref int lpdwSize);

    [DllImport("kernel32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool CloseHandle(IntPtr hObject);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

    private static readonly HashSet<string> BrowserProcessNames = new(StringComparer.OrdinalIgnoreCase)
    {
        "chrome", "msedge", "brave", "firefox", "opera", "vivaldi",
        "arc", "chromium", "thorium", "waterfox", "floorp", "zen"
    };

    [StructLayout(LayoutKind.Sequential)]
    public struct RECT
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    public static void ConfigureNonActivatingToolWindow(Window window)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        var style = GetWindowLong(hwnd, GwlExStyle);
        SetWindowLong(hwnd, GwlExStyle, style | WsExToolWindow | WsExNoActivate);
    }

    public static void SetNoActivate(Window window, bool noActivate)
    {
        var hwnd = new WindowInteropHelper(window).Handle;
        if (hwnd == IntPtr.Zero) return;
        var style = GetWindowLong(hwnd, GwlExStyle);
        if (noActivate)
            SetWindowLong(hwnd, GwlExStyle, style | WsExNoActivate);
        else
            SetWindowLong(hwnd, GwlExStyle, style & ~WsExNoActivate);
    }

    public static IntPtr CaptureForegroundWindow() => GetForegroundWindow();

    public static void RestoreForegroundWindow(IntPtr hwnd)
    {
        if (hwnd != IntPtr.Zero && IsWindow(hwnd))
        {
            SetForegroundWindow(hwnd);
        }
    }

    public static bool IsFullscreenBusyOnCurrentDisplay(IntPtr ownHwnd, Rect displayPxBounds)
    {
        try
        {
            if (SHQueryUserNotificationState(out var state) == 0)
            {
                // QUNS_BUSY = 2, QUNS_RUNNING_D3D_FULL_SCREEN = 3, QUNS_PRESENTATION_MODE = 4
                if (state is 2 or 3 or 4) return true;
            }

            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == ownHwnd) return false;
            var cls = new StringBuilder(64);
            if (GetClassName(fg, cls, cls.Capacity) > 0)
            {
                var className = cls.ToString();
                // Desktop wallpaper/shell windows cover the full screen bounds and are never fullscreen apps
                if (className is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                    return false;
            }
            if (GetWindowRect(fg, out var r))
            {
                return r.Left <= displayPxBounds.Left + 2 &&
                       r.Top <= displayPxBounds.Top + 2 &&
                       r.Right >= displayPxBounds.Right - 2 &&
                       r.Bottom >= displayPxBounds.Bottom - 2;
            }
        }
        catch { /* conservative fallback */ }
        return false;
    }

    public static bool IsBrowserForegroundActive(IntPtr ownHwnd)
    {
        try
        {
            var fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == ownHwnd) return false;
            _ = GetWindowThreadProcessId(fg, out var pid);
            if (pid == 0 || pid == (uint)Environment.ProcessId) return false;

            const uint ProcessQueryLimitedInformation = 0x1000;
            var hProc = OpenProcess(ProcessQueryLimitedInformation, false, pid);
            if (hProc == IntPtr.Zero) return false;
            try
            {
                var sb = new StringBuilder(512);
                var len = sb.Capacity;
                if (QueryFullProcessImageName(hProc, 0, sb, ref len))
                {
                    var name = Path.GetFileNameWithoutExtension(sb.ToString(0, len));
                    return BrowserProcessNames.Contains(name);
                }
            }
            finally
            {
                CloseHandle(hProc);
            }
        }
        catch { /* conservative fallback */ }
        return false;
    }
}
