using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Behavior;
using ChiikawaDesktopPets.Core.Characters;

namespace ChiikawaDesktopPets.Core.Physics;

internal struct WallImpact
{
    public double Speed, Elapsed, Cooldown;
    public WindowEdge? Contact;
    public bool TriggersDizzy, WasAirborne, SettleAfterLanding, TumbleNext, GetUpPending, FallPending, BackLandPending;
}

internal static class WallCollision
{
    internal const double HalfWidthRatio = .23;
    internal const double BodyHeightRatio = .72;

    internal static bool IsFastImpact(Character pet, double speed) => pet.WallCollision.Enabled &&
        speed >= pet.WallCollision.MinimumImpactSpeed * pet.Scale;

    internal static bool IsIntentionalLedgeMove(Character pet) => pet.Attachment is not null ||
        pet.State is PetState.ClimbUp or PetState.ClimbDown or PetState.HangOnLedge or PetState.PullUp ||
        pet.State == PetState.DropDown && pet.StateTime < .4;

    internal static double Constrain(Character pet, double targetX, double targetY, IReadOnlyList<WindowEdge>? edges)
    {
        var deltaX = targetX - pet.X;
        var last = pet.Wall.Contact;
        if (edges is null || edges.Count == 0)
        {
            pet.Wall.Contact = null;
            return targetX;
        }
        if (deltaX == 0 && last is null) return targetX;

        var halfWidth = pet.Width * HalfWidthRatio;
        var bodyHeight = pet.Height * BodyHeightRatio;
        var stillNearLast = false;
        var bestDistance = double.PositiveInfinity;
        var boundary = targetX;
        WindowEdge? hit = null;
        for (int i = 0; i < edges.Count; i++)
        {
            var edge = edges[i];
            var inward = edge.LeftSide ? 1 : -1;
            var gap = (edge.X - pet.X) * inward;
            if (last is { } previous && previous.WindowId == edge.WindowId && previous.LeftSide == edge.LeftSide &&
                gap <= halfWidth + 4 * pet.Scale && OverlapsSide(pet.Y, bodyHeight, edge)) stillNearLast = true;

            if (deltaX * inward <= 0 || gap < 0) continue;
            var distance = gap - halfWidth;
            var travel = deltaX * inward;
            if (distance > travel || distance >= bestDistance) continue;
            var time = Math.Max(0, distance / travel);
            var footY = pet.Y + (targetY - pet.Y) * time;
            if (!OverlapsSide(footY, bodyHeight, edge))
            {
                // An airborne pet can clear the outside corner with its body but still run into the face at its center.
                if (gap > travel || !OverlapsSide(pet.Y + (targetY - pet.Y) * (gap / travel), bodyHeight, edge)) continue;
            }
            hit = edge;
            bestDistance = distance;
            boundary = edge.X - inward * halfWidth;
        }

        if (!stillNearLast) pet.Wall.Contact = null;
        if (hit is { } wall) Respond(pet, wall);
        return boundary;
    }

    private static bool OverlapsSide(double footY, double bodyHeight, WindowEdge edge) =>
        footY > edge.Top + .01 && footY - bodyHeight < edge.Bottom - .01;

    private static void Respond(Character pet, WindowEdge edge)
    {
        // The sweep has already established that the horizontal velocity points into this face.
        var speed = Math.Abs(pet.Vx);
        pet.Vx = 0;
        pet.AirTargetX = pet.PlannedVelocityX = null;
        if (pet.IsGrabbed || pet.IsWallBonking || IsIntentionalLedgeMove(pet)) return;

        ref var impact = ref pet.Wall;
        var settings = pet.WallCollision;
        var sameWall = impact.Contact is { } last && last.WindowId == edge.WindowId && last.LeftSide == edge.LeftSide;
        if (!IsFastImpact(pet, speed) || impact.Cooldown > 0 || sameWall)
        {
            if (pet.Grounded && !pet.HasDizzyReaction && pet.Interaction is null &&
                pet.State is PetState.Walk or PetState.Run or PetState.WalkOnPlatform or PetState.RunOnPlatform)
            {
                pet.SetState(PetState.Idle);
                pet.DecisionTime = .35;
            }
            return;
        }

        impact.Speed = speed;
        impact.Elapsed = 0;
        impact.Contact = edge;
        impact.Cooldown = settings.CooldownSeconds;
        impact.WasAirborne = !pet.Grounded;
        impact.SettleAfterLanding = false;
        pet.Escape.Cancel();
        if (pet.Interaction is { } session) session.Cancelled = true;
        pet.ClearInteraction();
        pet.FacingLeft = !edge.LeftSide;
        var rebound = Math.Min(speed * settings.ReboundMultiplier, settings.MaximumReboundSpeed * pet.Scale);
        pet.Vx = edge.LeftSide ? -rebound : rebound;
        var tumble = pet.HasWallTumbleAnimation && impact.TumbleNext;
        impact.TumbleNext = pet.HasWallTumbleAnimation && !tumble;
        impact.GetUpPending = tumble && pet.WallGetUpDuration > 0;
        impact.FallPending = !tumble && pet.WallFallDuration > 0;
        impact.BackLandPending = impact.FallPending && pet.WallBackLandDuration > 0;
        impact.TriggersDizzy = (!tumble && settings.DizzyAfterBonk) ||
            (settings.StrongImpactTriggersDizzy && speed >= settings.StrongImpactSpeed * pet.Scale);
        pet.SetState(PetState.WallBonk, tumble ? "wall_tumble" : "wall_bonk");
    }

    internal static bool BeforeMotion(Character pet, double dt)
    {
        pet.Wall.Cooldown = Math.Max(0, pet.Wall.Cooldown - dt);
        if (!pet.IsWallBonking) return false;
        pet.Vx *= Math.Max(0, 1 - 7 * dt);
        return true;
    }

    internal static void AfterMotion(Character pet, double dt)
    {
        ref var impact = ref pet.Wall;
        var gettingUp = pet.StateId == "wall_get_up";
        var backLanding = pet.StateId == "wall_back_land";
        if (backLanding && !pet.Grounded)
        {
            // The supporting window vanished during landing: keep falling until another real contact.
            impact.Elapsed = pet.WallFallDuration;
            pet.SetState(PetState.WallBonk, "wall_fall");
            return;
        }
        if (gettingUp && !pet.Grounded)
        {
            pet.SetState(PetState.Fall);
            return;
        }
        impact.Elapsed += dt;
        var duration = gettingUp ? pet.WallGetUpDuration : backLanding ? pet.WallBackLandDuration :
            pet.StateId == "wall_fall" ? pet.WallFallDuration : pet.WallCollision.StunDurationSeconds;
        if (pet.StateId == "wall_tumble") duration += pet.WallCollision.TumbleEndHoldSeconds;
        if (impact.Elapsed + 1e-8 < duration) return;

        if (impact.FallPending)
        {
            impact.FallPending = false;
            impact.Elapsed = 0;
            pet.SetState(PetState.WallBonk, "wall_fall");
            return;
        }

        pet.Vx = 0;
        if (gettingUp) impact.GetUpPending = false;
        if (backLanding)
        {
            impact.BackLandPending = false;
            impact.GetUpPending = pet.WallGetUpDuration > 0;
        }
        if (impact.BackLandPending)
        {
            // Hold the last backward-fall pose in the air, then play landing only on real support.
            TryStartBackLand(pet);
            return;
        }
        if (impact.GetUpPending)
        {
            if (!TryStartGetUp(pet)) pet.SetState(pet.Vy < 0 ? PetState.Jump : PetState.Fall);
            return;
        }
        if (impact.TriggersDizzy) DizzyReaction.Queue(pet, pet.WallCollision.DizzyDurationSeconds);
        impact.SettleAfterLanding = !pet.HasDizzyReaction && (impact.WasAirborne || !pet.Grounded);
        if (!pet.Grounded)
        {
            pet.SetState(pet.Vy < 0 ? PetState.Jump : PetState.Fall);
            return;
        }
        if (pet.HasDizzyReaction) DizzyReaction.OnLanding(pet);
        else
        {
            var landing = impact.WasAirborne && !gettingUp && !backLanding;
            pet.SetState(landing ? PetState.Land : PetState.Idle);
            pet.DecisionTime = landing ? .24 : .30;
        }
    }

    internal static bool TryStartGetUp(Character pet)
    {
        if (!pet.Wall.GetUpPending || !pet.Grounded || pet.Support is null) return false;
        pet.Wall.Elapsed = 0;
        pet.Vx = 0;
        pet.SetState(PetState.WallBonk, "wall_get_up");
        return true;
    }

    internal static bool TryStartBackLand(Character pet)
    {
        if (!pet.Wall.BackLandPending || !pet.Grounded || pet.Support is null) return false;
        pet.Wall.Elapsed = 0;
        pet.Vx = 0;
        pet.SetState(PetState.WallBonk, "wall_back_land");
        return true;
    }
}
