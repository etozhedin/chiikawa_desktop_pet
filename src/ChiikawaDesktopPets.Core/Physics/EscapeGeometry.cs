using ChiikawaDesktopPets.Core.Characters;

namespace ChiikawaDesktopPets.Core.Physics;

public readonly record struct EscapeGeometry(IReadOnlyList<WorldRect> Windows, IReadOnlyList<WorldRect> Screens)
{
    internal bool CanMove(Character pet, double x0, double y0, double x1, double y1)
    {
        if (x0 == x1 && y0 == y1) return true;
        // Test the swept body with an expanded obstacle and a moving foot anchor.
        var halfWidth = pet.Width * WallCollision.HalfWidthRatio;
        var bodyHeight = pet.Height * WallCollision.BodyHeightRatio;
        for (int i = 0; i < Windows.Count; i++)
        {
            var window = Windows[i];
            var left = window.Left - halfWidth + .01;
            var right = window.Right + halfWidth - .01;
            var top = window.Top + .01;
            var bottom = window.Bottom + bodyHeight - .01;
            // An overlay may already overlap a background window or a window just moved underneath it.
            if (x0 > left && x0 < right && y0 > top && y0 < bottom) continue;
            double start = 0, end = 1;
            if (Overlap(x0, x1, left, right, ref start, ref end) && Overlap(y0, y1, top, bottom, ref start, ref end)) return false;
        }
        return true;
    }

    internal bool IsOnScreen(Character pet, double x, double y)
    {
        if (Screens.Count == 0) return true;
        for (int i = 0; i < Screens.Count; i++)
        {
            var screen = Screens[i];
            if (screen.Contains(x, y) && y >= screen.Top + Math.Min(pet.Height, screen.Height)) return true;
        }
        return false;
    }

    private static bool Overlap(double from, double to, double min, double max, ref double start, ref double end)
    {
        var delta = to - from;
        if (Math.Abs(delta) < 1e-6) return from > min && from < max;
        var a = (min - from) / delta;
        var b = (max - from) / delta;
        start = Math.Max(start, Math.Min(a, b));
        end = Math.Min(end, Math.Max(a, b));
        return start < end;
    }
}
