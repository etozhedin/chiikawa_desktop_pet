namespace ChiikawaDesktopPets.Core.Physics;

public readonly record struct WorldRect(double Left, double Top, double Right, double Bottom)
{
    public double Width => Right - Left;
    public double Height => Bottom - Top;
    public bool Contains(double x, double y) => x >= Left && x < Right && y >= Top && y <= Bottom;
}

// Id is a stable HWND for windows, a negative monitor handle for work-area floors.
// Segment identifies exposed portions of an occluded window top; origin remains the full window origin.
public readonly record struct Platform(long Id, int Segment, double Left, double Right, double Top, double OriginX, double OriginY, bool IsFloor = false)
{
    public bool Supports(double x, double margin = 0) => x >= Left + margin && x <= Right - margin;
}

public sealed class FixedStepClock
{
    public const double Step = 1.0 / 60;
    private double _accumulator;
    public double DroppedSeconds { get; private set; }
    public void Reset() => _accumulator = 0;
    public int Advance(double delta)
    {
        if (!double.IsFinite(delta) || delta < 0) return 0;
        if (delta > .25) { DroppedSeconds += delta; _accumulator = 0; return 0; }
        _accumulator += delta;
        var wanted = (int)(_accumulator / Step);
        var steps = Math.Min(wanted, 8);
        _accumulator -= wanted * Step;
        DroppedSeconds += (wanted - steps) * Step;
        return steps;
    }
}
