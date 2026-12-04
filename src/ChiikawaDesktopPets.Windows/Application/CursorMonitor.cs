using System.Diagnostics;
using ChiikawaDesktopPets.Core.Behavior;
using ChiikawaDesktopPets.Windows.Native;

namespace ChiikawaDesktopPets.Windows.Application;

internal sealed class CursorMonitor(Func<double> time, Func<Win32.POINT?> read)
{
    private const double Interval = .15;
    private readonly record struct Sample(Win32.POINT Point, double Time);
    private Sample? _cached, _previous;
    private double _nextSample;

    public CursorMonitor(Stopwatch clock) : this(() => clock.Elapsed.TotalSeconds, ReadNative) { }

    public Win32.POINT? ReadForInput()
    {
        if (read() is not { } point) return null;
        _cached = new(point, time());
        return point;
    }

    private static Win32.POINT? ReadNative() => Win32.GetCursorPos(out var point) ? point : null;

    public CursorMotion? Observe(double now)
    {
        if (now < _nextSample) return null;
        _nextSample = now + Interval;
        if ((_cached is not { } latest || now - latest.Time > .016) && ReadForInput() is null)
        {
            _previous = null;
            return null;
        }
        var current = _cached!.Value;
        var previous = _previous;
        _previous = current;
        if (previous is not { } old) return null;
        return new(old.Point.X, old.Point.Y, current.Point.X, current.Point.Y, current.Time - old.Time, current.Time);
    }

    public void Reset()
    {
        _previous = null;
        _nextSample = 0;
    }
}
