using System.Text;
using ChiikawaDesktopPets.Core.Physics;
using ChiikawaDesktopPets.Windows.Native;

namespace ChiikawaDesktopPets.Windows.WindowTracking;

internal sealed class WindowTracker : IDisposable
{
    private readonly Win32.WinEventProc _callback;
    private readonly Win32.EnumWindowsProc _enumerate;
    private readonly List<nint> _hooks = new();
    private readonly List<(nint Id, WorldRect Rect)> _windows = new(100);
    private readonly List<(double Left, double Right)> _segments = new(32);
    private readonly StringBuilder _class = new(256);
    private readonly uint _ownProcess = (uint)Environment.ProcessId;
    private double _lastScan = -10;
    private volatile bool _dirty = true;
    public List<Platform> Platforms { get; } = new(128);
    public List<WindowEdge> Edges { get; } = new(128);
    public List<WorldRect> WorkAreas { get; } = new(8);
    public List<WorldRect> WindowBounds { get; } = new(100);
    public int ScanCount { get; private set; }
    public bool OwnWindowsOnlyForTest { get; set; }
    public HashSet<nint> Excluded { get; } = new();

    public WindowTracker()
    {
        _enumerate = Enumerate;
        _callback = (_, evt, hwnd, obj, child, _, _) =>
        {
            if (hwnd != 0 && obj == 0 && child == 0)
            {
                Win32.GetWindowThreadProcessId(hwnd, out var pid);
                if (pid != _ownProcess) _dirty = true;
            }
            if (evt is 3 or 0x16 or 0x17) _dirty = true;
        };
        AddHook(3, 3); AddHook(0xa, 0xb); AddHook(0x16, 0x17);
        AddHook(0x8000, 0x8004); AddHook(0x800b, 0x800b);
    }
    private void AddHook(uint min, uint max)
    {
        var hook = Win32.SetWinEventHook(min, max, 0, _callback, 0, 0, 2); // out of context, skip own process
        if (hook != 0) _hooks.Add(hook);
    }
    public void Invalidate() => _dirty = true;
    public void Refresh(double now, bool enableWindows, bool force = false)
    {
        if (!force && now - _lastScan < 2 && (!_dirty || now - _lastScan < .05)) return;
        _dirty = false; _lastScan = now; ScanCount++;
        Platforms.Clear(); Edges.Clear(); WorkAreas.Clear(); WindowBounds.Clear(); _windows.Clear();
        Win32.EnumDisplayMonitors(0, 0, (nint monitor, nint dc, ref Win32.RECT rect, nint data) =>
        {
            var info = new Win32.MONITORINFO { Size = (uint)System.Runtime.InteropServices.Marshal.SizeOf<Win32.MONITORINFO>() };
            if (Win32.GetMonitorInfo(monitor, ref info))
            {
                var r = info.Work;
                if (r.Right > r.Left && r.Bottom > r.Top)
                {
                    WorkAreas.Add(new(r.Left, r.Top, r.Right, r.Bottom));
                    Platforms.Add(new(-Math.Abs(monitor.ToInt64()), 0, r.Left, r.Right, r.Bottom, r.Left, r.Bottom, true));
                }
            }
            return true;
        }, 0);
        if (!enableWindows) return;
        Win32.EnumWindows(_enumerate, 0); // top to bottom Z order
        for (int i = 0; i < _windows.Count; i++)
        {
            var window = _windows[i];
            WindowBounds.Add(window.Rect);
            AddEdges(i,window.Id,window.Rect);
            foreach (var screen in WorkAreas)
            {
                if (window.Rect.Top < screen.Top || window.Rect.Top >= screen.Bottom) continue;
                var left = Math.Max(window.Rect.Left, screen.Left);
                var right = Math.Min(window.Rect.Right, screen.Right);
                if (right <= left) continue;
                _segments.Clear(); _segments.Add((left, right));
                for (int j = 0; j < i && _segments.Count > 0; j++)
                {
                    var cover = _windows[j].Rect;
                    if (cover.Top > window.Rect.Top || cover.Bottom <= window.Rect.Top) continue;
                    for (int k = _segments.Count - 1; k >= 0; k--)
                    {
                        var segment = _segments[k];
                        if (cover.Right <= segment.Left || cover.Left >= segment.Right) continue;
                        _segments.RemoveAt(k);
                        if (cover.Left > segment.Left) _segments.Add((segment.Left, cover.Left));
                        if (cover.Right < segment.Right) _segments.Add((cover.Right, segment.Right));
                    }
                }
                for (int k = 0; k < _segments.Count; k++)
                {
                    var segment = _segments[k];
                    if (segment.Right - segment.Left >= 20)
                        Platforms.Add(new(window.Id.ToInt64(), k, segment.Left, segment.Right, window.Rect.Top, window.Rect.Left, window.Rect.Top));
                }
            }
        }
    }
    private bool Enumerate(nint hwnd, nint data)
    {
        if (Excluded.Contains(hwnd) || !Win32.IsWindowVisible(hwnd) || Win32.IsIconic(hwnd)) return true;
        Win32.GetWindowThreadProcessId(hwnd, out uint pid);
        if (OwnWindowsOnlyForTest ? pid != _ownProcess : pid == _ownProcess) return true;
        if ((Win32.GetWindowLongPtr(hwnd, -20).ToInt64() & (Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE)) != 0) return true;
        if (Win32.DwmGetIntAttribute(hwnd, 14, out int cloaked, 4) == 0 && cloaked != 0) return true;
        _class.Clear(); Win32.GetClassName(hwnd, _class, 256);
        if (IsShellClass(_class.ToString())) return true;
        if (Win32.DwmGetWindowAttribute(hwnd, 9, out var rect, 16) != 0 && !Win32.GetWindowRect(hwnd, out rect)) return true;
        if (rect.Right - rect.Left < 80 || rect.Bottom - rect.Top < 50) return true;
        _windows.Add((hwnd, new(rect.Left, rect.Top, rect.Right, rect.Bottom)));
        return true;
    }
    private void AddEdges(int index,nint id,WorldRect window)
    {
        foreach(var screen in WorkAreas) for(int side=0;side<2;side++)
        {
            var x=side==0?window.Left:window.Right;
            if(x<screen.Left || x>screen.Right) continue;
            var top=Math.Max(window.Top,screen.Top);var bottom=Math.Min(window.Bottom,screen.Bottom);
            if(bottom<=top) continue;
            _segments.Clear();_segments.Add((top,bottom));
            for(int j=0;j<index;j++)
            {
                var cover=_windows[j].Rect;
                if(x<cover.Left || x>cover.Right) continue;
                for(int k=_segments.Count-1;k>=0;k--)
                {
                    var s=_segments[k];if(cover.Bottom<=s.Left || cover.Top>=s.Right)continue;
                    _segments.RemoveAt(k);
                    if(cover.Top>s.Left)_segments.Add((s.Left,cover.Top));
                    if(cover.Bottom<s.Right)_segments.Add((cover.Bottom,s.Right));
                }
            }
            foreach(var s in _segments) if(s.Right-s.Left>=20) Edges.Add(new(id.ToInt64(),side==0,x,s.Left,s.Right,window.Top));
        }
    }
    internal static bool IsShellClass(string name) => name is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd" or "#32768" or "MultitaskingViewFrame";
    public void Dispose() { foreach (var hook in _hooks) Win32.UnhookWinEvent(hook); _hooks.Clear(); }
}
