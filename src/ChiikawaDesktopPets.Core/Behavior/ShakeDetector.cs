using ChiikawaDesktopPets.Core.Configuration;

namespace ChiikawaDesktopPets.Core.Behavior;

public sealed class ShakeDetector
{
    private const double VisualShakeWindowSeconds = .35;
    private readonly record struct AxisSample(double Position, double Time);
    private readonly record struct ReversalSample(double Time, bool Horizontal);

    private struct Stroke
    {
        public AxisSample Start;
        public AxisSample Extreme;
        public int Direction;

        public bool Add(AxisSample sample, ShakeReactionSettings settings)
        {
            if (Direction == 0)
            {
                var distance = sample.Position - Start.Position;
                if (Math.Abs(distance) < settings.MinimumMovementPixels) return false;
                Direction = Math.Sign(distance);
                Extreme = sample;
                return false;
            }

            var progress = (sample.Position - Extreme.Position) * Direction;
            if (progress > 0) { Extreme = sample; return false; }
            if (-progress < settings.MinimumMovementPixels) return false;

            var fast = IsFast(Start, Extreme, settings) && IsFast(Extreme, sample, settings);
            Start = Extreme;
            Extreme = sample;
            Direction = -Direction;
            return fast;
        }

        private static bool IsFast(AxisSample from, AxisSample to, ShakeReactionSettings settings)
        {
            var length = Math.Abs(to.Position - from.Position);
            var elapsed = to.Time - from.Time;
            return elapsed > 0 && length >= settings.MinimumMovementPixels && length / elapsed >= settings.MinimumSpeedPixelsPerSecond;
        }
    }

    // Keep more than two axes' worth of the maximum required reversals. Ordinary mouse events allocate nothing.
    private readonly ReversalSample[] _samples = new ReversalSample[64];
    private Stroke _horizontal, _vertical;
    private int _next, _count;
    private double _lastTime;
    private double _visualUntil;
    private bool _detected;

    public void Reset(double x, double y, double time)
    {
        ResetSamples(x, y, time);
        _detected = false;
    }

    private void ResetSamples(double x, double y, double time)
    {
        _horizontal = new() { Start = new(x, time), Extreme = new(x, time) };
        _vertical = new() { Start = new(y, time), Extreme = new(y, time) };
        _lastTime = time;
        _next = _count = 0;
        _visualUntil = double.NegativeInfinity;
    }

    public bool IsShaking(double time) => time < _visualUntil;

    public bool Observe(double x, double y, double time, ShakeReactionSettings settings)
    {
        if (!settings.Enabled || !double.IsFinite(x) || !double.IsFinite(y) || !double.IsFinite(time) || time <= _lastTime) return false;
        if (time - _lastTime > settings.DetectionWindowSeconds)
        {
            ResetSamples(x, y, time);
            return false;
        }
        _lastTime = time;

        var horizontal = _horizontal.Add(new(x, time), settings);
        var vertical = _vertical.Add(new(y, time), settings);
        if (horizontal) Record(time, true);
        if (vertical) Record(time, false);
        if (!horizontal && !vertical) return false;

        var visualCutoff = time - VisualShakeWindowSeconds;
        var dizzyCutoff = time - settings.DetectionWindowSeconds;
        var cutoff = Math.Min(dizzyCutoff, visualCutoff);
        int horizontalCount = 0, verticalCount = 0, recentHorizontal = 0, recentVertical = 0;
        for (int i = 0; i < _count; i++)
        {
            var sample = _samples[(_next + _samples.Length - 1 - i) % _samples.Length];
            if (sample.Time < cutoff) break;
            if (sample.Horizontal)
            {
                if (sample.Time >= dizzyCutoff) horizontalCount++;
                if (sample.Time >= visualCutoff) recentHorizontal++;
            }
            else
            {
                if (sample.Time >= dizzyCutoff) verticalCount++;
                if (sample.Time >= visualCutoff) recentVertical++;
            }
        }
        if (Math.Max(recentHorizontal, recentVertical) >= 2) _visualUntil = time + VisualShakeWindowSeconds;
        if (_detected || Math.Max(horizontalCount, verticalCount) < settings.DirectionChangesRequired) return false;
        _detected = true;
        return true;
    }

    private void Record(double time, bool horizontal)
    {
        _samples[_next] = new(time, horizontal);
        _next = (_next + 1) % _samples.Length;
        _count = Math.Min(_count + 1, _samples.Length);
    }
}
