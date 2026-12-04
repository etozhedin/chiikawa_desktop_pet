namespace ChiikawaDesktopPets.Core.Configuration;

public sealed class ShakeReactionSettings
{
    public bool Enabled { get; set; } = true;
    public int DirectionChangesRequired { get; set; } = 5;
    public double DetectionWindowSeconds { get; set; } = 1.5;
    public double MinimumMovementPixels { get; set; } = 25;
    public double MinimumSpeedPixelsPerSecond { get; set; } = 300;
    public double DizzyDurationSeconds { get; set; } = 3;
    public double RecoverySeconds { get; set; } = .4;
    public double CooldownSeconds { get; set; } = 5;

    public void Validate()
    {
        DirectionChangesRequired = Math.Clamp(DirectionChangesRequired, 2, 24);
        DetectionWindowSeconds = PetSettings.Safe(DetectionWindowSeconds, .25, 5, 1.5);
        MinimumMovementPixels = PetSettings.Safe(MinimumMovementPixels, 5, 300, 25);
        MinimumSpeedPixelsPerSecond = PetSettings.Safe(MinimumSpeedPixelsPerSecond, 50, 4000, 300);
        DizzyDurationSeconds = PetSettings.Safe(DizzyDurationSeconds, 2, 4, 3);
        RecoverySeconds = PetSettings.Safe(RecoverySeconds, 0, 2, .4);
        CooldownSeconds = PetSettings.Safe(CooldownSeconds, 1, 120, 5);
    }
}
