using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Configuration;
using ChiikawaDesktopPets.Core.Physics;
using ChiikawaDesktopPets.Core.Behavior;

namespace ChiikawaDesktopPets.Core.Characters;

public sealed class Character(string id, string name, int seed)
{
    public Character(string name, int seed) : this(name, name, seed) { }
    private static readonly string[] StateNames = Enum.GetNames<PetState>();
    public string Id { get; } = id;
    public string Name { get; } = name;
    public CharacterPhysics Physics { get; init; } = new();
    public CharacterBehavior Behavior { get; init; } = new();
    public BehaviorProfile Movement { get; set; } = new();
    public MouseAvoidanceSettings MouseAvoidance { get; set; } = new();
    public ShakeReactionSettings ShakeReaction { get; set; } = new();
    public WallCollisionSettings WallCollision { get; set; } = new();
    internal CursorEscape Escape;
    internal DizzyEpisode Dizzy;
    internal WallImpact Wall;
    public bool IsFleeing => Escape.Active;
    public bool HasDizzyReaction => Dizzy.Active;
    public bool IsWallBonking => State == PetState.WallBonk;
    public double LastWallImpactSpeed => Wall.Speed;
    public double WallBonkTime => Wall.Elapsed;
    public bool HasWallTumbleAnimation { get; set; }
    public double WallGetUpDuration { get; set; }
    public double WallFallDuration { get; set; }
    public double WallBackLandDuration { get; set; }
    public string? ProtectedAnimationId { get; set; }
    internal Random Random { get; } = new(seed);
    public double X { get; set; }
    public double Y { get; set; } // foot position in physical screen pixels
    public double Vx { get; set; }
    public double Vy { get; set; }
    public double Scale { get; set; } = 1;
    public double Width { get; set; } = 88;
    public double Height { get; set; } = 100;
    public bool FacingLeft { get; set; }
    public bool Visible { get; set; } = true;
    public bool Grounded { get; set; }
    public Platform? Support { get; set; }
    public PetState State { get; private set; } = PetState.Fall;
    public double StateTime { get; private set; }
    public double DecisionTime { get; set; }
    public double JumpCooldown { get; set; }
    public int ConsecutiveJumps { get; set; }
    public double? AirTargetX { get; set; }
    public double? PlannedVelocityX { get; set; }
    public SurfaceAttachment? Attachment { get; set; }
    public double ClimbCooldown { get; set; }
    public double ClimbSpeed { get; set; } = 55;
    public bool IsGrabbed => State is PetState.Grabbed or PetState.Dragged;
    public string? AnimationOverride { get; set; }
    public InteractionSession? Interaction { get; set; }
    public Character? InteractionTarget { get; set; }
    public int InteractionMotion { get; set; }
    public string? PointerTrigger { get; set; }
    public string StateId { get; private set; } = "Fall";
    public string AnimationId => IsGrabbed ? "Grabbed" : AnimationOverride ?? StateId;
    public void SetState(PetState state, string? id = null)
    {
        id ??= StateNames[(int)state];
        if (state == State && StateId == id) return;
        State = state;
        StateId = id;
        StateTime = 0;
    }
    public void TickTimers(double dt)
    {
        StateTime += dt;
        ClimbCooldown = Math.Max(0, ClimbCooldown-dt);
        DecisionTime = Math.Max(0, DecisionTime - dt);
        JumpCooldown = Math.Max(0, JumpCooldown - dt);
    }
    public void ClearInteraction()
    {
        Interaction = null;
        InteractionTarget = null;
        AnimationOverride = null;
        if (InteractionMotion != 0) { Vx = 0; InteractionMotion = 0; }
    }
    public void BeginDrag()
    {
        Escape.Cancel();
        Wall.SettleAfterLanding = false;
        Wall.GetUpPending = false;
        Wall.FallPending = false;
        Wall.BackLandPending = false;
        Dizzy.ShakenWhileGrabbed = false;
        if (Interaction is { } session) session.Cancelled = true;
        ClearInteraction();
        Attachment = null; Support = null; AirTargetX = PlannedVelocityX = null; Grounded = false;
        Vx = Vy = 0;
        SetState(PetState.Grabbed);
    }
    public void EndDrag() { Vx = Vy = 0; AirTargetX = PlannedVelocityX = null; DecisionTime = .5; SetState(PetState.Fall); }
}
