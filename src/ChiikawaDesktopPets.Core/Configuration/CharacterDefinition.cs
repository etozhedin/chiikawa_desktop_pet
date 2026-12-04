using ChiikawaDesktopPets.Core.Behavior;

namespace ChiikawaDesktopPets.Core.Configuration;

public sealed class CharacterDefinition
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "Companion";
    public string Assets { get; set; } = "";
    public bool Enabled { get; set; } = true;
    public double Scale { get; set; } = 1;
    public BehaviorProfile? Movement { get; set; }
    public CharacterBehavior Behavior { get; set; } = new();
    public CharacterPhysics Physics { get; set; } = new();
    public MouseAvoidanceSettings MouseAvoidance { get; set; } = new();
    public ShakeReactionSettings ShakeReaction { get; set; } = new();
    public WallCollisionSettings WallCollision { get; set; } = new();
    public Dictionary<string, string> Animations { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public int FrameWidth { get; set; } = 128;
    public int FrameHeight { get; set; } = 128;
    public double? AnchorX { get; set; }
    public double? AnchorY { get; set; }
    public int DisplayHeight { get; set; } = 110;
    public List<InteractionDefinition> Interactions { get; set; } = [];

    // Older settings registered additional characters with these two fields.
    public bool Glide { get; set; }
    public BehaviorProfile? Profile { get; set; }

    public void Validate()
    {
        if (!ValidId(Id) || string.IsNullOrWhiteSpace(Name) || Name.Length > 100 || Name.Any(char.IsControl))
            throw new InvalidDataException("Character requires a valid id and display name.");
        Scale = PetSettings.Safe(Scale, .5, 2, 1);
        Movement ??= Profile ?? new();
        Movement.Validate(new());
        Behavior ??= new();
        Behavior.Activity = PetSettings.Safe(Behavior.Activity, .1, 1.5, 1);
        Behavior.Curiosity = PetSettings.Safe(Behavior.Curiosity, 0, 1, 1);
        Behavior.Social = PetSettings.Safe(Behavior.Social, 0, 1, 1);
        Physics ??= new();
        if (Glide) Physics.Glide = true;
        Physics.GravityScale = PetSettings.Safe(Physics.GravityScale, .2, 3, 1);
        Physics.TerminalFallSpeed = PetSettings.Safe(Physics.TerminalFallSpeed, 100, 2000, 1100);
        Physics.GlideGravityScale = PetSettings.Safe(Physics.GlideGravityScale, .1, 1, .42);
        Physics.GlideTerminalSpeed = PetSettings.Safe(Physics.GlideTerminalSpeed, 40, 800, 190);
        MouseAvoidance ??= new();
        MouseAvoidance.Validate();
        ShakeReaction ??= new();
        ShakeReaction.Validate();
        WallCollision ??= new();
        WallCollision.Validate();
        Animations ??= new();
        if (Animations.Count > 512) throw new InvalidDataException("Too many animation paths in one character definition.");
        if (FrameWidth is < 16 or > 1024 || FrameHeight is < 16 or > 1024 || DisplayHeight is < 24 or > 256 ||
            AnchorX is { } x && (!double.IsFinite(x) || x < 0 || x > FrameWidth) ||
            AnchorY is { } y && (!double.IsFinite(y) || y < 0 || y > FrameHeight))
            throw new InvalidDataException("Invalid character frame geometry.");
        Interactions ??= [];
        Interactions.RemoveAll(rule => rule is null);
        if (Interactions.Count > 32) Interactions.RemoveRange(32, Interactions.Count - 32);
    }

    public static bool ValidId(string? id) => id is { Length: > 0 and <= 64 } &&
        id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');
}

public sealed class CharacterBehavior
{
    public double Activity { get; set; } = 1;
    public double Curiosity { get; set; } = 1;
    public double Social { get; set; } = 1;
    public bool AllowInteractions { get; set; } = true;
}

public sealed class CharacterPhysics
{
    public double GravityScale { get; set; } = 1;
    public double TerminalFallSpeed { get; set; } = 1100;
    public bool Glide { get; set; }
    public double GlideGravityScale { get; set; } = .42;
    public double GlideTerminalSpeed { get; set; } = 190;
    public bool CanClimb { get; set; } = true;
}
