using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Characters;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Core.Physics;

namespace ChiikawaDesktopPets.Core.Behavior;

public static class BehaviorEngine
{
    public static void Step(Character pet, Character? other, IReadOnlyList<Platform> platforms, PetSettings settings, double dt, EscapeGeometry? geometry = null)
    {
        if (!pet.Visible || pet.IsGrabbed) return;
        pet.TickTimers(dt);
        if (pet.IsWallBonking || DizzyReaction.Advance(pet, dt)) return;
        var profile = pet.Movement;
        var activity = settings.Activity * pet.Behavior.Activity;
        if (pet.Attachment is not null) return;
        if (FleeFromCursor.Advance(pet, platforms, settings.Gravity, dt, geometry)) return;
        if (pet.Interaction is { Cancelled: false })
        {
            if (pet.Grounded && pet.InteractionTarget is { } target && pet.InteractionMotion != 0)
            {
                var vx = Math.Sign(target.X - pet.X) * pet.InteractionMotion * profile.RunSpeed * pet.Scale;
                pet.Vx = pet.Support is { } runway && runway.Supports(pet.X + vx * dt, 3 * pet.Scale) ? vx : 0;
                if (pet.Vx != 0) pet.FacingLeft = pet.Vx < 0;
            }
            return;
        }
        var random = pet.Random;
        if (!pet.Grounded)
        {
            if (pet.AirTargetX is { } target)
            {
                if (pet.PlannedVelocityX is { } planned)
                {
                    pet.Vx = JumpPlanner.SteerToTarget(pet.X, target, planned, dt);
                    return;
                }
                var desired = Math.Clamp((target - pet.X) * 3, -profile.RunSpeed * pet.Scale, profile.RunSpeed * pet.Scale);
                var acceleration = 240 * pet.Scale * dt;
                pet.Vx += Math.Clamp(desired - pet.Vx, -acceleration, acceleration);
                if (Math.Abs(pet.Vx) > 1) pet.FacingLeft = pet.Vx < 0;
            }
            return;
        }
        if (pet.State == PetState.Land && pet.StateTime < .24) { pet.Vx = 0; return; }
        if (pet.State == PetState.Land && pet.Wall.SettleAfterLanding)
        {
            pet.Wall.SettleAfterLanding = false;
            pet.SetState(PetState.Idle);
            pet.DecisionTime = .30;
            return;
        }
        if (pet.Support is { } support && Math.Abs(pet.Vx) > .1)
        {
            var projected = pet.X + pet.Vx * .25;
            if (!support.Supports(projected, 7 * pet.Scale))
            {
                if (pet.JumpCooldown <= 0 && !support.IsFloor && random.NextDouble() < profile.DropDownChance &&
                    PhysicsEngine.TryDropDown(pet, profile.RunSpeed, settings.Gravity))
                {
                    pet.JumpCooldown = profile.JumpCooldown;
                    return;
                }
                if (pet.JumpCooldown <= 0 && random.NextDouble() < profile.JumpChance * activity)
                { TryAimForPlatform(pet, platforms, settings); DoJump(pet, settings); return; }
                // Usually turn; occasionally explore an edge by falling.
                if (random.NextDouble() < .88)
                { pet.Vx = -pet.Vx; pet.FacingLeft = pet.Vx < 0; pet.DecisionTime = .6; }
            }
        }
        if (pet.DecisionTime > 0) return;
        if (pet.JumpCooldown <= 0 && random.NextDouble() < profile.JumpChance * activity)
        {
            TryAimForPlatform(pet, platforms, settings);
            DoJump(pet, settings); return;
        }
        var choice = random.NextDouble();
        if (choice < .34 / activity)
        {
            var state = ChooseRest(profile, random);
            var movementState = state switch { "Sleep" => PetState.Sleep, "Sit" => PetState.Sit, _ => PetState.Idle };
            pet.SetState(movementState, state);
            pet.Vx = 0;
            pet.DecisionTime = (profile.IdleMin + random.NextDouble() * (profile.IdleMax - profile.IdleMin)) / activity;
        }
        else
        {
            var run = random.NextDouble() < profile.RunChance * activity;
            var direction = random.Next(2) == 0 ? -1 : 1;
            if (settings.EnableInteractions && pet.Behavior.AllowInteractions && other is { Visible: true } && other.Behavior.AllowInteractions &&
                random.NextDouble() < profile.ApproachChance * pet.Behavior.Social)
                direction = other.X < pet.X ? -1 : 1;
            pet.Vx = direction * (run ? profile.RunSpeed : profile.WalkSpeed) * pet.Scale;
            pet.FacingLeft = direction < 0;
            pet.SetState(pet.Support is { IsFloor: false }
                ? (run ? PetState.RunOnPlatform : PetState.WalkOnPlatform)
                : (run ? PetState.Run : PetState.Walk));
            pet.DecisionTime = 1.2 + random.NextDouble() * 3;
        }
    }
    private static string ChooseRest(BehaviorProfile profile, Random random)
    {
        double total = 0;
        foreach (var state in profile.RestStates) total += state.Weight;
        var roll = random.NextDouble() * total;
        foreach (var state in profile.RestStates)
        {
            roll -= state.Weight;
            if (roll < 0) return state.Id;
        }
        return "Idle";
    }
    private static void DoJump(Character pet, PetSettings settings)
    {
        var p = pet.Movement;
        if (pet.PlannedVelocityX is null && Math.Abs(pet.Vx) < 1) pet.Vx = (pet.FacingLeft ? -1 : 1) * p.WalkSpeed * pet.Scale;
        PhysicsEngine.Jump(pet, p.JumpImpulse);
        var repeat = p.RepeatJumpChance > 0 && pet.ConsecutiveJumps == 0 && pet.Random.NextDouble() < p.RepeatJumpChance;
        pet.JumpCooldown = repeat ? .55 : p.JumpCooldown / (settings.Activity * pet.Behavior.Activity);
        pet.ConsecutiveJumps = repeat ? 1 : 0;
        pet.DecisionTime = .3;
    }
    private static void TryAimForPlatform(Character pet, IReadOnlyList<Platform> platforms, PetSettings settings)
    {
        pet.AirTargetX = null;
        pet.PlannedVelocityX = null;
        if (pet.Behavior.Curiosity <= 0 || pet.Behavior.Curiosity < 1 && pet.Random.NextDouble() > pet.Behavior.Curiosity ||
            JumpPlanner.Find(pet, platforms, pet.Movement, settings.Gravity) is not { } plan) return;
        JumpPlanner.Aim(pet, plan);
    }
}


