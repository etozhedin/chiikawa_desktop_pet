using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Characters;

namespace ChiikawaDesktopPets.Core.Physics;

public readonly record struct WindowEdge(long WindowId, bool LeftSide, double X, double Top, double Bottom, double WindowTop);
public readonly record struct SurfaceAttachment(WindowEdge Edge, double Elapsed = 0, double PullStartX = 0, double PullStartY = 0,
    bool EnteringDescent = false, double ClimbTravel = 0);

public static class ClimbingSystem
{
    public const double HandHeight = .55;

    public static bool Attach(Character pet, WindowEdge edge, bool down = false)
    {
        if (pet.IsGrabbed || pet.IsWallBonking || pet.HasDizzyReaction || pet.Attachment is not null || pet.ClimbCooldown > 0 || edge.Bottom - edge.Top < 20) return false;
        var hand = pet.Y - pet.Height * HandHeight;
        if (!down && (hand < edge.Top - 8 * pet.Scale || hand > edge.Bottom)) return false;
        if (!down) pet.Y = Math.Max(hand, edge.Top) + pet.Height * HandHeight;
        pet.Attachment = new(edge, PullStartX: pet.X, EnteringDescent: down);
        pet.Support = null;
        pet.Grounded = false;
        pet.AirTargetX = pet.PlannedVelocityX = null;
        pet.Vx = pet.Vy = 0;
        pet.FacingLeft = !edge.LeftSide;
        pet.SetState(down ? PetState.ClimbDown : PetState.ClimbUp);
        if (!down) PositionX(pet, edge);
        return true;
    }
    private static void PositionX(Character p, WindowEdge edge) => p.X = edge.X + (edge.LeftSide ? -1 : 1) * p.Width * .24;

    public static void Detach(Character p)
    {
        p.Attachment = null;
        p.Support = null;
        p.Grounded = false;
        p.Vx = p.Vy = 0;
        p.ClimbCooldown = 3;
        p.SetState(PetState.DropDown);
    }

    public static bool Step(Character pet, IReadOnlyList<WindowEdge> edges, IReadOnlyList<Platform> platforms, double dt, double reverseChance = 0)
    {
        if (pet.Attachment is not { } a) return false;
        WindowEdge? found = null;
        var enteringDescent = a.EnteringDescent && a.Elapsed < .35;
        var atCorner = enteringDescent || pet.State is PetState.HangOnLedge or PetState.PullUp;
        for (int i = 0; i < edges.Count; i++)
        {
            var e = edges[i];
            if (e.WindowId != a.Edge.WindowId || e.LeftSide != a.Edge.LeftSide) continue;
            var hand = atCorner ? e.WindowTop : pet.Y - pet.Height * HandHeight + e.WindowTop - a.Edge.WindowTop;
            if (hand >= e.Top - 3 && hand <= e.Bottom + 3) { found = e; break; }
        }
        if (found is not { } edge || Math.Abs(edge.X - a.Edge.X) > 300 || Math.Abs(edge.WindowTop - a.Edge.WindowTop) > 200)
        {
            Detach(pet);
            return false;
        }
        var dx = edge.X - a.Edge.X;
        var dy = edge.WindowTop - a.Edge.WindowTop;
        pet.X += dx;
        pet.Y += dy;
        a = a with { Edge = edge, PullStartX = a.PullStartX + dx, PullStartY = a.PullStartY + dy, Elapsed = a.Elapsed + dt };
        if (pet.State == PetState.ClimbUp)
        {
            if (a.Elapsed >= 1.1 && a.Elapsed - dt < 1.1 && pet.Random.NextDouble() < reverseChance)
            {
                pet.SetState(PetState.ClimbDown);
                pet.Attachment = a with { Elapsed = 0, ClimbTravel = 0 };
                return true;
            }
            PositionX(pet, edge);
            var oldY = pet.Y;
            pet.Y -= pet.ClimbSpeed * pet.Scale * dt;
            if (pet.Y - pet.Height * HandHeight <= edge.Top)
            {
                pet.Y = edge.Top + pet.Height * HandHeight;
                if (Math.Abs(edge.Top - edge.WindowTop) > 3 || CornerSupport(pet, edge, platforms) is null)
                { Detach(pet); return false; }
                pet.SetState(PetState.HangOnLedge);
                a = a with { Elapsed = 0 };
            }
            a = a with { ClimbTravel = a.ClimbTravel + Math.Max(0, oldY - pet.Y) / pet.Scale };
        }
        else if (pet.State == PetState.ClimbDown)
        {
            if (enteringDescent)
            {
                var t = Smooth(a.Elapsed / .35);
                var outside = edge.X + (edge.LeftSide ? -1 : 1) * pet.Width * .24;
                pet.X = a.PullStartX + (outside - a.PullStartX) * t;
                pet.Y = edge.WindowTop + pet.Height * HandHeight * t;
            }
            else
            {
                pet.Y += pet.ClimbSpeed * pet.Scale * dt;
                a = a with { ClimbTravel = a.ClimbTravel + pet.ClimbSpeed * dt };
            }
            if (pet.Y - pet.Height * HandHeight >= edge.Bottom - 2 || a.Elapsed > 3) { Detach(pet); return false; }
        }
        else if (pet.State == PetState.HangOnLedge)
        {
            if (CornerSupport(pet, edge, platforms) is null) { Detach(pet); return false; }
            if (a.Elapsed >= .5)
            {
                pet.SetState(PetState.PullUp);
                a = a with { Elapsed = 0, PullStartX = pet.X, PullStartY = pet.Y };
            }
        }
        else if (pet.State == PetState.PullUp)
        {
            if (CornerSupport(pet, edge, platforms) is not { } platform) { Detach(pet); return false; }
            var x = InsideCornerX(pet, edge);
            var t = Smooth(a.Elapsed / .6);
            pet.X = a.PullStartX + (x - a.PullStartX) * t;
            pet.Y = a.PullStartY + (platform.Top - a.PullStartY) * t;
            if (t >= 1)
            {
                PhysicsEngine.Land(pet, platform);
                pet.ClimbCooldown = 4;
                return true;
            }
        }
        pet.Attachment = a;
        return true;
    }

    private static double InsideCornerX(Character pet, WindowEdge edge) => edge.X + (edge.LeftSide ? 1 : -1) * pet.Width * .35;

    private static Platform? CornerSupport(Character pet, WindowEdge edge, IReadOnlyList<Platform> platforms)
    {
        var x = InsideCornerX(pet, edge);
        for (int i = 0; i < platforms.Count; i++)
        {
            var platform = platforms[i];
            if (platform.Id == edge.WindowId && Math.Abs(platform.Top - edge.WindowTop) < 3 && platform.Supports(x)) return platform;
        }
        return null;
    }

    private static double Smooth(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return t * t * (3 - 2 * t);
    }
}
