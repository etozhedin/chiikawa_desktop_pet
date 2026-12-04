using ChiikawaDesktopPets.Core.Animation;
using ChiikawaDesktopPets.Core.Characters;

namespace ChiikawaDesktopPets.Core.Behavior;

internal struct DizzyEpisode
{
    public bool ShakenWhileGrabbed;
    public bool Active;
    public bool Recovering;
    public double Remaining;
    public double CooldownUntil;
}

public static class DizzyReaction
{
    public static bool CanTrackGrab(Character pet, double time) => pet.IsGrabbed && pet.ShakeReaction.Enabled &&
        !pet.Dizzy.Active && !pet.Dizzy.ShakenWhileGrabbed && double.IsFinite(time) && time >= pet.Dizzy.CooldownUntil;

    public static void MarkShaken(Character pet, double time)
    {
        if (CanTrackGrab(pet, time)) pet.Dizzy.ShakenWhileGrabbed = true;
    }

    internal static void PrepareRelease(Character pet, double? pointerUpTime)
    {
        ref var episode = ref pet.Dizzy;
        if (pet.IsGrabbed && episode.ShakenWhileGrabbed && !episode.Active && pet.ShakeReaction.Enabled &&
            pointerUpTime is { } time && double.IsFinite(time) && time >= episode.CooldownUntil)
        {
            Queue(pet, pet.ShakeReaction.DizzyDurationSeconds);
            episode.CooldownUntil = time + pet.ShakeReaction.CooldownSeconds;
        }
        episode.ShakenWhileGrabbed = false;
    }

    internal static void Queue(Character pet, double duration)
    {
        ref var episode = ref pet.Dizzy;
        if (episode.Active) return;
        episode.Active = true;
        episode.Recovering = false;
        episode.Remaining = duration;
        pet.PointerTrigger = null;
    }

    internal static void OnLanding(Character pet)
    {
        if (!pet.Dizzy.Active) return;
        pet.Vx = 0;
        if (pet.Dizzy.Recovering) pet.SetState(PetState.DizzyRecovery, "dizzy_recovery");
        else pet.SetState(PetState.Dizzy);
    }

    internal static bool Advance(Character pet, double dt)
    {
        ref var episode = ref pet.Dizzy;
        if (!episode.Active) return false;
        if (!pet.Grounded || pet.Support is null) return true;

        OnLanding(pet);
        episode.Remaining -= dt;
        if (episode.Remaining > 1e-8) return true;
        if (!episode.Recovering && pet.ShakeReaction.RecoverySeconds > 0)
        {
            episode.Recovering = true;
            episode.Remaining += pet.ShakeReaction.RecoverySeconds;
            pet.SetState(PetState.DizzyRecovery, "dizzy_recovery");
            return true;
        }
        episode.Active = false;
        pet.SetState(PetState.Idle);
        pet.DecisionTime = .20;
        return true;
    }
}
