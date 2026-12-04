namespace ChiikawaDesktopPets.Core.Configuration;

public sealed class MouseAvoidanceSettings
{
    public bool Enabled { get; set; } = true;
    public double DetectionRadius { get; set; } = 130;
    public double BaseFleeProbability { get; set; } = .18;
    public double FleeDurationMin { get; set; } = 1;
    public double FleeDurationMax { get; set; } = 2.5;
    public double CooldownSeconds { get; set; } = 12;
    public bool ReactToFastCursor { get; set; } = true;
    public bool WakeFromSleep { get; set; }
    public double ReactionSeconds { get; set; } = .18;
    public bool AllowEscapeJump { get; set; } = true;

    public void Validate()
    {
        DetectionRadius = PetSettings.Safe(DetectionRadius, 12, 600, 130);
        BaseFleeProbability = PetSettings.Safe(BaseFleeProbability, 0, 1, .18);
        FleeDurationMin = PetSettings.Safe(FleeDurationMin, .1, 10, 1);
        FleeDurationMax = PetSettings.Safe(FleeDurationMax, FleeDurationMin, 10, Math.Max(2.5, FleeDurationMin));
        CooldownSeconds = PetSettings.Safe(CooldownSeconds, 1, 300, 12);
        ReactionSeconds = PetSettings.Safe(ReactionSeconds, 0, 1, .18);
    }
}
