using System.Text.Json;
using System.Text.Json.Serialization;

namespace ChiikawaDesktopPets.Core.Configuration;

public enum PerformanceMode { Eco, Balanced, Active }

public sealed class BehaviorProfile
{
    public double WalkSpeed { get; set; } = 110;
    public double RunSpeed { get; set; } = 160;
    public double JumpImpulse { get; set; } = 490;
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
    public double? JumpStrength { get => null; set { if (value is { } strength) JumpImpulse = strength; } }
    public double JumpChance { get; set; } = .28;
    public double RepeatJumpChance { get; set; } = .25;
    public double RunChance { get; set; } = .45;
    public double IdleMin { get; set; } = 1;
    public double IdleMax { get; set; } = 4;
    public double JumpCooldown { get; set; } = 2;
    public double ApproachChance { get; set; } = .18;
    public double ClimbSpeed { get; set; } = 55;
    public double ClimbDownChance { get; set; } = .16;
    public double ClimbReverseChance { get; set; } = .07;
    public double DropDownChance { get; set; } = .20;
    public List<RestState> RestStates { get; set; } =
        [new() { Id = "Sleep", Weight = .065 }, new() { Id = "Sit", Weight = .105 }, new() { Id = "Idle", Weight = .17 }];

    public void Validate(BehaviorProfile fallback)
    {
        WalkSpeed = PetSettings.Safe(WalkSpeed, 10, 400, fallback.WalkSpeed);
        RunSpeed = PetSettings.Safe(RunSpeed, WalkSpeed, 600, Math.Max(WalkSpeed, fallback.RunSpeed));
        JumpImpulse = PetSettings.Safe(JumpImpulse, 100, 900, fallback.JumpImpulse);
        JumpChance = PetSettings.Safe(JumpChance, 0, 1, fallback.JumpChance);
        RepeatJumpChance = PetSettings.Safe(RepeatJumpChance, 0, 1, fallback.RepeatJumpChance);
        RunChance = PetSettings.Safe(RunChance, 0, 1, fallback.RunChance);
        IdleMin = PetSettings.Safe(IdleMin, .2, 120, fallback.IdleMin);
        IdleMax = PetSettings.Safe(IdleMax, IdleMin, 300, Math.Max(IdleMin, fallback.IdleMax));
        JumpCooldown = PetSettings.Safe(JumpCooldown, .3, 60, fallback.JumpCooldown);
        ApproachChance = PetSettings.Safe(ApproachChance, 0, 1, fallback.ApproachChance);
        ClimbSpeed = PetSettings.Safe(ClimbSpeed, 10, 250, fallback.ClimbSpeed);
        ClimbDownChance = PetSettings.Safe(ClimbDownChance, 0, 1, fallback.ClimbDownChance);
        ClimbReverseChance = PetSettings.Safe(ClimbReverseChance, 0, 1, fallback.ClimbReverseChance);
        DropDownChance = PetSettings.Safe(DropDownChance, 0, 1, fallback.DropDownChance);
        RestStates ??= fallback.RestStates;
        RestStates.RemoveAll(x => x is null || string.IsNullOrWhiteSpace(x.Id) || x.Id.Length > 80 || !double.IsFinite(x.Weight) || x.Weight <= 0);
        if (RestStates.Count > 32) RestStates.RemoveRange(32, RestStates.Count - 32);
        foreach (var state in RestStates) state.Weight = Math.Min(state.Weight, 100);
    }
}

public sealed class RestState
{
    public string Id { get; set; } = "Idle";
    public double Weight { get; set; } = 1;
}

public sealed class PetSettings
{
    public PerformanceMode PerformanceMode { get; set; } = PerformanceMode.Balanced;
    public int RenderFps { get; set; } = 30;
    public double CharacterScale { get; set; } = 1;
    public double UsagiScale { get; set; } = 1;
    public double MomongaScale { get; set; } = 1;
    public bool ShowUsagi { get; set; } = true;
    public bool ShowMomonga { get; set; } = true;
    public bool ShowPets { get; set; } = true;
    public bool EnableInteractions { get; set; } = true;
    public bool EnableWindowPlatforms { get; set; } = true;
    public bool PauseOnFullscreen { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool SoundEnabled { get; set; }
    public double Gravity { get; set; } = 1100;
    public string? AssetDirectory { get; set; }
    public bool EnableClimbing { get; set; } = true;
    public int MaxActiveCharacters { get; set; } = 16;
    public Dictionary<string, bool> CharacterEnabled { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, MouseAvoidanceSettings> MouseAvoidance { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, ShakeReactionSettings> ShakeReaction { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public Dictionary<string, WallCollisionSettings> WallCollision { get; set; } = new(StringComparer.OrdinalIgnoreCase);
    public List<Behavior.InteractionDefinition> Interactions { get; set; } =
    [
        new(),
        new() { Id = "click", Trigger = "mouse", Participants = 1, Probability = 1, Duration = .5, Cooldown = .5, Priority = 20 },
        new() { Id = "release", Trigger = "release", Animation = "Release", Participants = 1, Probability = 1, Duration = .4, Cooldown = .5, Priority = 20 }
    ];
    public List<CharacterDefinition> AdditionalCharacters { get; set; } = new();
    public BehaviorProfile Usagi { get; set; } = new();
    public BehaviorProfile Momonga { get; set; } = MomongaDefaults();

    public static BehaviorProfile MomongaDefaults() => new()
    {
        WalkSpeed = 65, RunSpeed = 105, JumpImpulse = 440, JumpChance = .12,
        RunChance = .15, IdleMin = 3, IdleMax = 8, JumpCooldown = 5, ApproachChance = .12, RepeatJumpChance = 0
    };
    [JsonIgnore] public int EffectiveFps => Math.Min(RenderFps, ModeFps(PerformanceMode));
    [JsonIgnore] public double Activity => PerformanceMode switch { PerformanceMode.Eco => .55, PerformanceMode.Active => 1.3, _ => 1 };
    public static int ModeFps(PerformanceMode mode) => mode switch { PerformanceMode.Eco => 15, PerformanceMode.Active => 60, _ => 30 };
    public void SetMode(PerformanceMode mode) { PerformanceMode = mode; RenderFps = ModeFps(mode); }
    public void Validate()
    {
        if (!Enum.IsDefined(PerformanceMode)) PerformanceMode = PerformanceMode.Balanced;
        RenderFps = Math.Clamp(RenderFps, 5, ModeFps(PerformanceMode));
        CharacterScale = Safe(CharacterScale, .5, 2.5, 1);
        UsagiScale = Safe(UsagiScale, .5, 2, 1);
        MomongaScale = Safe(MomongaScale, .5, 2, 1);
        Gravity = Safe(Gravity, 200, 3000, 1100);
        MaxActiveCharacters = Math.Clamp(MaxActiveCharacters, 0, 64);
        var enabled = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
        foreach (var pair in CharacterEnabled ?? new()) if (CharacterDefinition.ValidId(pair.Key)) enabled[pair.Key] = pair.Value;
        if (enabled.Remove("usagi", out var showUsagi)) ShowUsagi = showUsagi;
        if (enabled.Remove("momonga", out var showMomonga)) ShowMomonga = showMomonga;
        CharacterEnabled = enabled;
        var avoidance = new Dictionary<string, MouseAvoidanceSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, config) in MouseAvoidance ?? new())
        {
            if (!CharacterDefinition.ValidId(id) || config is null) continue;
            config.Validate();
            avoidance[id] = config;
        }
        MouseAvoidance = avoidance;
        var shake = new Dictionary<string, ShakeReactionSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, config) in ShakeReaction ?? new())
        {
            if (!CharacterDefinition.ValidId(id) || config is null) continue;
            config.Validate();
            shake[id] = config;
        }
        ShakeReaction = shake;
        var wallCollision = new Dictionary<string, WallCollisionSettings>(StringComparer.OrdinalIgnoreCase);
        foreach (var (id, config) in WallCollision ?? new())
        {
            if (!CharacterDefinition.ValidId(id) || config is null) continue;
            config.Validate();
            wallCollision[id] = config;
        }
        WallCollision = wallCollision;
        Interactions ??= new(); AdditionalCharacters ??= new();
        Interactions.RemoveAll(x=>x is null); AdditionalCharacters.RemoveAll(x=>x is null);
        if(Interactions.Count>128) Interactions.RemoveRange(128,Interactions.Count-128);
        Interactions.Sort((a, b) => b.Priority.CompareTo(a.Priority));
        Usagi ??= new(); Momonga ??= MomongaDefaults();
        Usagi.Validate(new()); Momonga.Validate(MomongaDefaults());
        SoundEnabled = false; // No bundled audio, no background audio subsystem.
    }
    public static double Safe(double value, double min, double max, double fallback) => double.IsFinite(value) ? Math.Clamp(value, min, max) : fallback;
}

public static class SettingsStore
{
    public static PetSettings Load(string path)
    {
        try
        {
            if (new FileInfo(path).Length > 4 * 1024 * 1024) return new();
            var settings = JsonSerializer.Deserialize(File.ReadAllText(path), SettingsJsonContext.Default.PetSettings) ?? new();
            settings.Validate(); return settings;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or NotSupportedException) { return new(); }
    }
    public static void Save(string path, PetSettings settings)
    {
        settings.Validate();
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, JsonSerializer.Serialize(settings, SettingsJsonContext.Default.PetSettings));
        File.Move(temporary, path, true);
    }
}
