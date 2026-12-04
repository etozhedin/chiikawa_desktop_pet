using ChiikawaDesktopPets.Core.Characters;
using ChiikawaDesktopPets.Core.Configuration;

namespace ChiikawaDesktopPets.Core.Physics;

public readonly record struct JumpPlan(Platform Platform, double TargetX, double VelocityX);

public static class JumpPlanner
{
    public static JumpPlan? Find(Character pet, IReadOnlyList<Platform> platforms, BehaviorProfile profile, double gravity, int direction = 0)
    {
        var impulse = profile.JumpImpulse * pet.Scale;
        var physics = pet.Physics;
        var g = gravity * pet.Scale * physics.GravityScale;
        var ascentTime = impulse / g;
        var height = impulse * ascentTime / 2;
        JumpPlan? best = null;
        var score = double.PositiveInfinity;
        for (int i = 0; i < platforms.Count; i++)
        {
            var target = platforms[i];
            if (target.IsFloor || target.Id == pet.Support?.Id) continue;
            var dy = target.Top - pet.Y;
            if (dy < -height + impulse * FixedStepClock.Step || dy > 140 * pet.Scale || target.Right - target.Left < 16 * pet.Scale) continue;
            var margin = Math.Min(15 * pet.Scale, (target.Right - target.Left) / 2);
            var x = Math.Clamp(pet.X, target.Left + margin, target.Right - margin);
            var dx = x - pet.X;
            if (direction != 0 && dx * direction < 9 * pet.Scale) continue;
            if (Math.Abs(dx) > 280 * pet.Scale) continue;
            // Use the same descent acceleration and terminal speed as PhysicsEngine.
            var descent = height + dy;
            var descentGravity = physics.Glide ? g * physics.GlideGravityScale : g;
            var terminal = (physics.Glide ? physics.GlideTerminalSpeed : physics.TerminalFallSpeed) * pet.Scale;
            var distanceToTerminal = terminal * terminal / (2 * descentGravity);
            var descentTime = descent < distanceToTerminal ? Math.Sqrt(2 * descent / descentGravity)
                : terminal / descentGravity + (descent - distanceToTerminal) / terminal;
            var vx = dx / (ascentTime + descentTime - FixedStepClock.Step);
            if (Math.Abs(vx) > profile.RunSpeed * pet.Scale) continue;
            var candidate = Math.Abs(dx) + Math.Abs(dy) * .75;
            if (candidate >= score) continue;
            score = candidate;
            best = new(target, x, vx);
        }
        return best;
    }

    internal static void Aim(Character pet, JumpPlan plan)
    {
        pet.Vx = plan.VelocityX;
        pet.AirTargetX = plan.TargetX;
        pet.PlannedVelocityX = plan.VelocityX;
        if (pet.Vx != 0) pet.FacingLeft = pet.Vx < 0;
    }

    internal static bool HasClearRoute(Character pet, JumpPlan plan, IReadOnlyList<Platform> platforms, EscapeGeometry world, double gravity)
    {
        // Verify just the selected escape jump with the same fixed-step gravity and landing rules.
        const double dt = FixedStepClock.Step;
        var x = pet.X;
        var y = pet.Y;
        var vy = -pet.Movement.JumpImpulse * pet.Scale;
        for (int i = 0; i < 120; i++)
        {
            var newX = x + SteerToTarget(x, plan.TargetX, plan.VelocityX, dt) * dt;
            vy = PhysicsEngine.NextVerticalVelocity(pet, vy, gravity, dt);
            var newY = y + vy * dt;
            var landing = PhysicsEngine.FindLanding(platforms, x, y, newX, newY);
            var endY = landing?.Top ?? newY;
            if (!world.IsOnScreen(pet, newX, endY) || !world.CanMove(pet, x, y, newX, endY)) return false;
            if (landing is { } hit) return hit == plan.Platform;
            x = newX;
            y = newY;
        }
        return false;
    }

    internal static double SteerToTarget(double x, double target, double velocity, double dt) =>
        Math.Clamp((target - x) / dt, Math.Min(velocity, 0), Math.Max(velocity, 0));
}
