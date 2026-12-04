using ChiikawaDesktopPets.Core.Characters;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Core.Physics;
using ChiikawaDesktopPets.Core.Behavior;

namespace ChiikawaDesktopPets.Core;

public sealed class Simulation
{
    public FixedStepClock Clock { get; } = new();
    public List<Character> Characters { get; } = [];
    public InteractionSystem Interactions { get; } = new();
    public InteractionRegistry? Registry { get; set; }
    private CursorMotion? _pendingCursor;

    public void ResetCursorObservation() => _pendingCursor = null;

    public void Advance(double dt, IReadOnlyList<Platform> platforms, PetSettings settings, IReadOnlyList<WindowEdge>? edges = null,
        CursorMotion? cursor = null, EscapeGeometry? geometry = null)
    {
        if (cursor is not null) _pendingCursor = cursor;
        int count = Clock.Advance(dt);
        for (int i = 0; i < count; i++)
        {
            var cursorSample = _pendingCursor;
            _pendingCursor = null;
            Interactions.Step(Characters, Registry?.Rules ?? settings.Interactions, FixedStepClock.Step, settings.EnableInteractions);
            for (int j = 0; j < Characters.Count; j++)
            {
                var pet = Characters[j];
                if (!pet.Visible) continue;
                var profile = pet.Movement;
                PhysicsEngine.RefreshSupport(pet, platforms);
                if (cursorSample is { } motion) FleeFromCursor.Observe(pet, motion);
                if (pet.IsGrabbed) continue;
                if (edges is not null && settings.EnableClimbing && pet.Physics.CanClimb)
                {
                    pet.ClimbSpeed = profile.ClimbSpeed;
                    if (TryStartClimb(pet, edges, profile) || ClimbingSystem.Step(pet, edges, platforms, FixedStepClock.Step, profile.ClimbReverseChance))
                    {
                        pet.TickTimers(FixedStepClock.Step);
                        continue;
                    }
                }
                else if (pet.Attachment is not null) ClimbingSystem.Detach(pet);
                BehaviorEngine.Step(pet, Characters.Count > 1 ? Characters[(j + 1) % Characters.Count] : null, platforms, settings, FixedStepClock.Step, geometry);
                PhysicsEngine.AdvanceMotion(pet, platforms, settings.Gravity, FixedStepClock.Step, geometry, edges);
            }
        }
    }
    private static bool TryStartClimb(Character pet, IReadOnlyList<WindowEdge> edges, BehaviorProfile profile)
    {
        if (pet.Attachment is not null || pet.IsWallBonking || pet.HasDizzyReaction || pet.IsFleeing || pet.Escape.JumpInProgress || pet.ClimbCooldown > 0 ||
            pet.AnimationOverride is not null || Math.Abs(pet.Vx) < 1) return false;
        for (int i = 0; i < edges.Count; i++)
        {
            var edge = edges[i];
            var distance = (pet.X - edge.X) * (edge.LeftSide ? -1 : 1);
            var movingInward = edge.LeftSide ? pet.Vx > 0 : pet.Vx < 0;
            if (movingInward && distance >= 0 && distance < pet.Width * .28 &&
                !WallCollision.IsFastImpact(pet, Math.Abs(pet.Vx)) && ClimbingSystem.Attach(pet, edge)) return true;
            if (!movingInward && pet.Support?.Id == edge.WindowId && Math.Abs(edge.Top - edge.WindowTop) < 3 &&
                Math.Abs(distance) < pet.Width * .45)
            {
                if (pet.Random.NextDouble() < profile.ClimbDownChance && ClimbingSystem.Attach(pet, edge, true)) return true;
                pet.ClimbCooldown = 1;
                return false;
            }
        }
        return false;
    }
}
