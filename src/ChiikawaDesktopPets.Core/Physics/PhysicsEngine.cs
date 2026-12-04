using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Behavior;
using ChiikawaDesktopPets.Core.Characters;

namespace ChiikawaDesktopPets.Core.Physics;

public static class PhysicsEngine
{
    public static void Release(Character pet, IReadOnlyList<Platform> platforms, double? pointerUpTime = null)
    {
        DizzyReaction.PrepareRelease(pet, pointerUpTime);
        pet.EndDrag();
        Platform? nearest = null;
        var distance = 4 * pet.Scale;
        for (int i = 0; i < platforms.Count; i++)
        {
            var p = platforms[i];
            var gap = Math.Abs(pet.Y - p.Top);
            if (!p.Supports(pet.X) || gap > distance) continue;
            nearest = p;
            distance = gap;
        }
        if (nearest is { } support) Land(pet, support);
    }

    public static void Land(Character pet, Platform platform)
    {
        pet.Attachment = null;
        pet.Escape.JumpInProgress = false;
        pet.Y = platform.Top;
        pet.Vy = 0;
        pet.Grounded = true;
        pet.Support = platform;
        pet.AirTargetX = null;
        pet.PlannedVelocityX = null;
        if (pet.IsWallBonking) { pet.Wall.WasAirborne = true; return; }
        if (WallCollision.TryStartBackLand(pet)) return;
        if (WallCollision.TryStartGetUp(pet)) return;
        pet.SetState(PetState.Land);
        pet.DecisionTime = .24;
        DizzyReaction.OnLanding(pet);
    }
    public static void Jump(Character pet, double impulse)
    {
        if (!pet.Grounded || pet.IsGrabbed || pet.IsWallBonking || pet.HasDizzyReaction) return;
        pet.Grounded = false; pet.Support = null; pet.Vy = -impulse * pet.Scale; pet.SetState(PetState.Jump);
    }

    // Size the outward hop to clear the current top before returning to takeoff height.
    public static bool TryDropDown(Character pet, double speed, double gravity)
    {
        if (!pet.Grounded || pet.IsGrabbed || pet.IsWallBonking || pet.HasDizzyReaction || pet.Support is not { IsFloor: false } support || Math.Abs(pet.Vx) < 1) return false;
        var direction = Math.Sign(pet.Vx);
        var remaining = direction > 0 ? support.Right - pet.X : pet.X - support.Left;
        if (remaining < 0 || remaining > 48 * pet.Scale) return false;
        var outwardSpeed = Math.Max(Math.Abs(pet.Vx), speed * pet.Scale);
        var clearanceSeconds = (remaining + 4 * pet.Scale) / outwardSpeed + 2 * FixedStepClock.Step;
        var impulse = Math.Max(120, gravity * pet.Physics.GravityScale * clearanceSeconds / 2);
        if (impulse > 270) return false;
        Jump(pet, impulse);
        pet.AirTargetX = pet.PlannedVelocityX = null;
        pet.Vx = direction * outwardSpeed;
        pet.FacingLeft = direction < 0;
        pet.ClimbCooldown = 1.25;
        pet.SetState(PetState.DropDown, "WindowDrop");
        return true;
    }

    public static void Step(Character pet, IReadOnlyList<Platform> platforms, double gravity, double dt, IReadOnlyList<WindowEdge>? edges = null)
    {
        if (pet.Attachment is not null || pet.IsGrabbed || !pet.Visible || !double.IsFinite(dt) || dt <= 0) return;
        RefreshSupport(pet, platforms);
        AdvanceMotion(pet, platforms, gravity, Math.Min(dt, .05), edges: edges);
    }

    internal static void RefreshSupport(Character pet, IReadOnlyList<Platform> platforms)
    {
        if (pet.Support is { } old)
        {
            Platform? current = null;
            for (var i = 0; i < platforms.Count; i++)
            {
                var p = platforms[i];
                if (p.Id == old.Id && p.Supports(pet.X + p.OriginX - old.OriginX)) { current = p; break; }
            }
            if (current is { } support && Math.Abs(support.OriginX - old.OriginX) < 300 && Math.Abs(support.OriginY - old.OriginY) < 200)
            {
                pet.X += support.OriginX - old.OriginX;
                pet.Y = support.Top; pet.Support = support; pet.Grounded = true;
            }
            else
            {
                pet.Support = null; pet.Grounded = false;
                if (!pet.IsWallBonking) pet.SetState(PetState.Fall);
            }
        }
    }

    internal static void AdvanceMotion(Character pet, IReadOnlyList<Platform> platforms, double gravity, double dt,
        EscapeGeometry? geometry = null, IReadOnlyList<WindowEdge>? edges = null)
    {
        var continuingBonk = WallCollision.BeforeMotion(pet, dt);
        double oldX = pet.X, oldY = pet.Y;
        var targetX = oldX + pet.Vx * dt;
        var predictedVy = pet.Grounded ? 0 : NextVerticalVelocity(pet, pet.Vy, gravity, dt);
        pet.X = WallCollision.Constrain(pet, targetX, oldY + predictedVy * dt, edges);
        if (pet.Grounded && pet.Support is { } standing && !standing.Supports(pet.X))
        {
            pet.Grounded = false; pet.Support = null;
            predictedVy = NextVerticalVelocity(pet, pet.Vy, gravity, dt);
        }
        pet.Vy = predictedVy;
        if (!pet.Grounded) AdvanceAirborne(pet, platforms, dt, geometry, oldX, oldY);
        if (continuingBonk) WallCollision.AfterMotion(pet, dt);
    }

    private static void AdvanceAirborne(Character pet, IReadOnlyList<Platform> platforms, double dt,
        EscapeGeometry? geometry, double oldX, double oldY)
    {
        pet.Y += pet.Vy * dt;
        var landing = FindLanding(platforms, oldX, oldY, pet.X, pet.Y);
        if (pet.Escape.JumpInProgress && geometry is { } world &&
            (!world.IsOnScreen(pet, pet.X, landing?.Top ?? pet.Y) || !world.CanMove(pet, oldX, oldY, pet.X, landing?.Top ?? pet.Y)))
        {
            pet.X = oldX;
            pet.Vx = 0;
            pet.AirTargetX = pet.PlannedVelocityX = null;
            landing = FindLanding(platforms, oldX, oldY, pet.X, pet.Y);
            if (pet.Vy < 0 && (!world.IsOnScreen(pet, pet.X, pet.Y) || !world.CanMove(pet, oldX, oldY, pet.X, pet.Y)))
            {
                pet.Y = oldY;
                pet.Vy = 0;
            }
        }
        if (!pet.IsWallBonking && !(pet.State == PetState.DropDown && pet.StateTime < .4))
            pet.SetState(pet.Vy < 0 ? PetState.Jump : PetState.Fall);
        if (pet.Vy >= 0 && landing is { } hit) Land(pet, hit);
    }

    internal static double NextVerticalVelocity(Character pet, double velocity, double gravity, double dt)
    {
        var physics = pet.Physics;
        var glide = physics.Glide && velocity > 0;
        return Math.Min(velocity + gravity * pet.Scale * physics.GravityScale * (glide ? physics.GlideGravityScale : 1) * dt,
            (glide ? physics.GlideTerminalSpeed : physics.TerminalFallSpeed) * pet.Scale);
    }

    internal static Platform? FindLanding(IReadOnlyList<Platform> platforms, double oldX, double oldY, double newX, double newY)
    {
        Platform? landing = null;
        double bestT = 2;
        var dy = newY - oldY;
        if (dy <= 0) return null;
        for (var i = 0; i < platforms.Count; i++)
        {
            var p = platforms[i];
            if (oldY > p.Top + .01 || newY < p.Top) continue;
            var t = Math.Clamp((p.Top - oldY) / dy, 0, 1);
            var xAtCrossing = oldX + (newX - oldX) * t;
            if (t < bestT && p.Supports(xAtCrossing) && p.Supports(newX)) { landing = p; bestT = t; }
        }
        return landing;
    }

    public static bool RecoverToScreens(Character pet, IReadOnlyList<WorldRect> screens)
    {
        if (screens.Count == 0) return false;
        for (var i = 0; i < screens.Count; i++)
        {
            var r = screens[i];
            if (r.Contains(pet.X, pet.Y) && pet.Y >= r.Top + Math.Min(pet.Height, r.Height)) return false;
        }
        var nearest = screens[0]; double best = double.MaxValue;
        for (var i = 0; i < screens.Count; i++)
        {
            var r = screens[i];
            double dx = pet.X - Math.Clamp(pet.X, r.Left, r.Right), dy = pet.Y - Math.Clamp(pet.Y, r.Top, r.Bottom);
            var d = dx * dx + dy * dy;
            if (d < best) { best = d; nearest = r; }
        }
        pet.X = Math.Clamp(pet.X, nearest.Left + Math.Min(pet.Width / 2, nearest.Width / 2), nearest.Right - Math.Min(pet.Width / 2, nearest.Width / 2));
        pet.Y = Math.Clamp(pet.Y, nearest.Top + Math.Min(pet.Height, nearest.Height), nearest.Bottom);
        pet.Attachment = null; pet.AirTargetX = pet.PlannedVelocityX = null;
        pet.Escape.Cancel();
        pet.Vx = pet.Vy = 0; pet.Support = null; pet.Grounded = false;
        if (!pet.IsGrabbed) pet.SetState(PetState.Fall);
        return true;
    }
}

