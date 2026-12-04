namespace ChiikawaDesktopPets.Core.Configuration;

public sealed class WallCollisionSettings
{
    public bool Enabled { get; set; } = true;
    public double MinimumImpactSpeed { get; set; } = 135;
    public double StrongImpactSpeed { get; set; } = 260;
    public double ReboundMultiplier { get; set; } = .20;
    public double MaximumReboundSpeed { get; set; } = 120;
    public double CooldownSeconds { get; set; } = 1;
    public double StunDurationSeconds { get; set; } = .55;
    public double TumbleEndHoldSeconds { get; set; }
    public bool StrongImpactTriggersDizzy { get; set; } = true;
    public bool DizzyAfterBonk { get; set; }
    public double DizzyDurationSeconds { get; set; } = 1.5;

    public void Validate()
    {
        MinimumImpactSpeed = PetSettings.Safe(MinimumImpactSpeed, 10, 1000, 135);
        StrongImpactSpeed = PetSettings.Safe(StrongImpactSpeed, MinimumImpactSpeed, 2000, Math.Max(260, MinimumImpactSpeed));
        ReboundMultiplier = PetSettings.Safe(ReboundMultiplier, 0, .5, .20);
        MaximumReboundSpeed = PetSettings.Safe(MaximumReboundSpeed, 0, 240, 120);
        CooldownSeconds = PetSettings.Safe(CooldownSeconds, 0, 30, 1);
        StunDurationSeconds = PetSettings.Safe(StunDurationSeconds, .1, 3, .55);
        TumbleEndHoldSeconds = PetSettings.Safe(TumbleEndHoldSeconds, 0, 2, 0);
        DizzyDurationSeconds = PetSettings.Safe(DizzyDurationSeconds, .25, 4, 1.5);
    }
}
