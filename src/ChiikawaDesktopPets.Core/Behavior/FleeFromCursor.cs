using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Characters;
using ChiikawaDesktopPets.Core.Physics;

namespace ChiikawaDesktopPets.Core.Behavior;

public readonly record struct CursorMotion(double PreviousX, double PreviousY, double X, double Y, double Elapsed, double Time);

internal struct CursorEscape
{
    public bool ApproachLatched, Active, TriedJump, Reversed, JumpInProgress;
    public double ClosestDistance, AvailableAfter, ReactionRemaining, RunRemaining;
    public int Direction;

    public void Cancel() => Active = JumpInProgress = false;
}

public static class FleeFromCursor
{
    private static readonly EscapeGeometry EmptyGeometry = new([], []);

    public static bool Observe(Character pet, CursorMotion motion)
    {
        var settings = pet.MouseAvoidance;
        if (!settings.Enabled || !double.IsFinite(motion.Elapsed) || motion.Elapsed is <= 0 or > .45 || !double.IsFinite(motion.Time)) return false;
        ref var escape = ref pet.Escape;
        var radius = settings.DetectionRadius * pet.Scale;
        var dx = pet.X - motion.X;
        var dy = pet.Y - pet.Height * .5 - motion.Y;
        var distanceSquared = dx * dx + dy * dy;
        if (!double.IsFinite(distanceSquared)) return false;
        if (distanceSquared >= radius * radius * 1.44)
        {
            escape.ApproachLatched = false;
            return false;
        }

        var moveX = motion.X - motion.PreviousX;
        var moveY = motion.Y - motion.PreviousY;
        var distance = Math.Sqrt(distanceSquared);
        var previousX = dx + moveX;
        var previousY = dy + moveY;
        var previous = Math.Sqrt(previousX * previousX + previousY * previousY);
        if (escape.ApproachLatched)
        {
            escape.ClosestDistance = Math.Min(escape.ClosestDistance, distance);
            if (distance > previous && distance - escape.ClosestDistance >= radius * .25)
                escape.ApproachLatched = false;
            return false;
        }
        if (distance > radius || previousX * moveX + previousY * moveY <= 0) return false;
        var approachSpeed = (previous - distance) / motion.Elapsed / pet.Scale;
        if (!double.IsFinite(approachSpeed) || approachSpeed < 45) return false;

        // Consume the approach even if the roll fails or a higher-priority action is active.
        escape.ApproachLatched = true;
        escape.ClosestDistance = distance;
        if (!CanStart(pet) || escape.Active || motion.Time < escape.AvailableAfter) return false;
        var probability = settings.BaseFleeProbability;
        if (settings.ReactToFastCursor)
            probability *= 1 + 1.4 * Math.Clamp((approachSpeed - 250) / 550, 0, 1);
        if (pet.Random.NextDouble() >= Math.Min(1, probability)) return false;

        escape.Active = true;
        escape.TriedJump = escape.Reversed = false;
        escape.Direction = dx < 0 ? -1 : dx > 0 ? 1 : moveX < 0 ? -1 : moveX > 0 ? 1 : pet.FacingLeft ? -1 : 1;
        escape.AvailableAfter = motion.Time + settings.CooldownSeconds;
        escape.ReactionRemaining = settings.ReactionSeconds;
        escape.RunRemaining = settings.FleeDurationMin + pet.Random.NextDouble() * (settings.FleeDurationMax - settings.FleeDurationMin);
        pet.Vx = 0;
        if (escape.ReactionRemaining > 0) pet.SetState(PetState.React, "Scared");
        return true;
    }

    private static bool CanStart(Character pet) => pet.Visible && pet.Grounded && pet.Support is not null &&
        pet.Attachment is null && !HasPriorityAction(pet) &&
        (pet.MouseAvoidance.WakeFromSleep || pet.State != PetState.Sleep && !pet.StateId.Equals("Sleep", StringComparison.OrdinalIgnoreCase)) &&
        (pet.State != PetState.Land || pet.StateTime >= .24) &&
        !string.Equals(pet.AnimationId, pet.ProtectedAnimationId, StringComparison.OrdinalIgnoreCase);

    private static bool HasPriorityAction(Character pet) => pet.IsGrabbed || pet.IsWallBonking || pet.HasDizzyReaction || pet.PointerTrigger is not null ||
        pet.Interaction is { Cancelled: false } || pet.StateId.Equals("Petting", StringComparison.OrdinalIgnoreCase);

    internal static bool Advance(Character pet, IReadOnlyList<Platform> platforms, double gravity, double dt, EscapeGeometry? geometry)
    {
        ref var escape = ref pet.Escape;
        if (!escape.Active) return false;
        if (HasPriorityAction(pet))
        {
            escape.Cancel();
            if (pet.Grounded) pet.Vx = 0;
            return false;
        }
        if (escape.ReactionRemaining > 0 && pet.Grounded)
        {
            escape.ReactionRemaining -= dt;
            if (escape.ReactionRemaining > 0) return true;
        }
        escape.RunRemaining -= dt;
        if (escape.RunRemaining <= 0 || !pet.Grounded && !escape.JumpInProgress)
        {
            escape.Active = false;
            pet.DecisionTime = 0;
            if (pet.Grounded) pet.Vx = 0;
            return false;
        }
        if (!pet.Grounded) return false; // Use the existing airborne steering during the jump.
        if (pet.State == PetState.Land && pet.StateTime < .24) { pet.Vx = 0; return true; }
        if (pet.Support is not { } platform) return true;

        pet.FacingLeft = escape.Direction < 0;
        var world = geometry ?? EmptyGeometry;
        var speed = pet.Movement.RunSpeed * pet.Scale;
        var distance = SafeDistance(pet, platform, escape.Direction);
        if (distance <= speed * .2 && !escape.TriedJump && pet.MouseAvoidance.AllowEscapeJump && pet.JumpCooldown <= 0)
        {
            escape.TriedJump = true;
            if (JumpPlanner.Find(pet, platforms, pet.Movement, gravity, escape.Direction) is { } plan &&
                JumpPlanner.HasClearRoute(pet, plan, platforms, world, gravity))
            {
                JumpPlanner.Aim(pet, plan);
                PhysicsEngine.Jump(pet, pet.Movement.JumpImpulse);
                escape.JumpInProgress = true;
                pet.JumpCooldown = pet.Movement.JumpCooldown;
                return true;
            }
        }
        if (TryRun(pet, platform, escape.Direction, distance, speed, dt, world)) return true;
        if (!escape.Reversed && SafeDistance(pet, platform, -escape.Direction) >= speed * .25 &&
            TryRun(pet, platform, -escape.Direction, SafeDistance(pet, platform, -escape.Direction), speed, dt, world))
        {
            escape.Direction = -escape.Direction;
            escape.Reversed = true;
            return true;
        }
        pet.Vx = 0;
        pet.SetState(PetState.Idle);
        return true;
    }

    private static double SafeDistance(Character pet, Platform platform, int direction)
    {
        var margin = Math.Min(7 * pet.Scale, (platform.Right - platform.Left) / 2);
        return direction > 0 ? platform.Right - margin - pet.X : pet.X - platform.Left - margin;
    }

    private static bool TryRun(Character pet, Platform platform, int direction, double distance, double speed, double dt, EscapeGeometry world)
    {
        if (distance <= .01) return false;
        var move = direction * Math.Min(distance, speed * dt);
        var x = pet.X + move;
        if (!world.IsOnScreen(pet, x, pet.Y) || !world.CanMove(pet, pet.X, pet.Y, x, pet.Y)) return false;
        pet.Vx = move / dt;
        pet.FacingLeft = direction < 0;
        pet.SetState(platform.IsFloor ? PetState.Run : PetState.RunOnPlatform);
        return true;
    }
}
