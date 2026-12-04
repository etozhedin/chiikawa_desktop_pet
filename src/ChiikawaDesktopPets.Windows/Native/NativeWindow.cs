using System.ComponentModel;
using System.Runtime.InteropServices;

namespace ChiikawaDesktopPets.Windows.Native;

internal abstract class NativeWindow : IDisposable
{
    private static readonly Dictionary<nint, NativeWindow> Windows = new();
    private static readonly Win32.WindowProc Proc = Dispatch;
    private static bool _registered;
    public nint Handle { get; private set; }
    protected void Create(string title, uint ex, uint style, int x = 0, int y = 0, int width = 1, int height = 1, nint owner = default)
    {
        if (!_registered)
        {
            var cls = new Win32.WNDCLASSEX { Size = (uint)Marshal.SizeOf<Win32.WNDCLASSEX>(), Proc = Proc,
                Instance = Win32.GetModuleHandle(null), ClassName = "ChiikawaDesktopPets.Native", Cursor = Win32.LoadCursor(0, 32512), Background = 16 };
            if (Win32.RegisterClassEx(ref cls) == 0) throw new Win32Exception();
            _registered = true;
        }
        Handle = Win32.CreateWindowEx(ex, "ChiikawaDesktopPets.Native", title, style, x, y, width, height, owner, 0, Win32.GetModuleHandle(null), 0);
        if (Handle == 0) throw new Win32Exception();
        Windows.Add(Handle, this);
    }
    private static nint Dispatch(nint hwnd, uint msg, nuint wparam, nint lparam)
    {
        // Exceptions must never escape a reverse P/Invoke window procedure.
        try
        {
            if (Windows.TryGetValue(hwnd, out var window)) return window.OnMessage(msg, wparam, lparam);
        }
        catch (Exception ex) { Application.AppLog.Write(ex); }
        return Win32.DefWindowProc(hwnd, msg, wparam, lparam);
    }
    protected virtual nint OnMessage(uint msg, nuint wparam, nint lparam) => Win32.DefWindowProc(Handle, msg, wparam, lparam);
    public virtual void Dispose()
    {
        if (Handle != 0) { Windows.Remove(Handle); Win32.DestroyWindow(Handle); Handle = 0; }
        GC.SuppressFinalize(this);
    }
}
