using System.Runtime.InteropServices;
using System.Text;
using ChiikawaDesktopPets.Windows.Native;

namespace ChiikawaDesktopPets.Windows.WindowTracking;

internal static class FullscreenDetector
{
    private static readonly StringBuilder ClassName = new(256);
    public static bool IsFullscreen()
    {
        var hwnd = Win32.GetForegroundWindow();
        if (hwnd == 0 || Win32.IsIconic(hwnd) || !Win32.IsWindowVisible(hwnd)) return false;
        Win32.GetWindowThreadProcessId(hwnd, out uint pid);
        if (pid == Environment.ProcessId) return false;
        ClassName.Clear(); Win32.GetClassName(hwnd, ClassName, 256);
        if (WindowTracker.IsShellClass(ClassName.ToString())) return false;
        if (Win32.SHQueryUserNotificationState(out var state) == 0 && state is 3 or 4) return true;
        var monitor = Win32.MonitorFromWindow(hwnd, 2);
        var info = new Win32.MONITORINFO { Size = (uint)Marshal.SizeOf<Win32.MONITORINFO>() };
        if (!Win32.GetMonitorInfo(monitor, ref info) || !Win32.GetClientRect(hwnd, out var client)) return false;
        var origin = new Win32.POINT(0, 0); Win32.ClientToScreen(hwnd, ref origin);
        // Client bounds distinguish borderless/F11 from an ordinary maximized window with a caption.
        var r = info.Monitor;
        return origin.X <= r.Left + 2 && origin.Y <= r.Top + 2 &&
               origin.X + client.Right >= r.Right - 2 && origin.Y + client.Bottom >= r.Bottom - 2;
    }
}
