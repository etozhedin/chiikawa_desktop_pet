using ChiikawaDesktopPets.Core.Characters;
using System.Text.Json.Serialization;

namespace ChiikawaDesktopPets.Core.Behavior;

public sealed class InteractionDefinition
{
    public string Id { get; set; } = "greet";
    public string Trigger { get; set; } = "proximity";
    public string State { get; set; } = "Idle";
    public string Animation { get; set; } = "React";
    public string? PartnerAnimation { get; set; }
    public string? Character { get; set; }
    public string? Partner { get; set; }
    public string Movement { get; set; } = "hold";
    public int Participants { get; set; } = 2;
    public double Radius { get; set; } = 80;
    public double Probability { get; set; } = .2;
    public double Duration { get; set; } = 1.2;
    public double Cooldown { get; set; } = 15;
    public int Priority { get; set; } = 10;
    public bool Interruptible { get; set; } = true;
    [JsonIgnore] public string? OwnerId { get; internal set; }
}

public sealed record InteractionSession(double Start, double End, int Priority, bool Interruptible, bool RequiresGround)
{
    public bool Cancelled { get; set; }
}

public sealed class InteractionSystem
{
    private readonly Dictionary<(string? Owner, string Rule), double> _cooldowns = new();
    private readonly List<Character> _participants = new(16);
    private double _nextCheck;
    public double Time { get; private set; }
    public void Step(IReadOnlyList<Character> pets, IReadOnlyList<InteractionDefinition> rules, double dt, bool enabled)
    {
        Time += dt;
        for (int i = 0; i < pets.Count; i++)
        {
            var pet = pets[i];
            if (pet.Interaction is { } session &&
                (session.End <= Time || !enabled || !pet.Visible || pet.IsGrabbed || pet.Attachment is not null || session.RequiresGround && !pet.Grounded))
                session.Cancelled = true;
        }
        for (int i = 0; i < pets.Count; i++)
            if (pets[i].Interaction is { Cancelled: true }) pets[i].ClearInteraction();
        if (!enabled || Time < _nextCheck) return;
        _nextCheck = Time + .5;
        foreach (var rule in rules)
        {
            if (string.IsNullOrWhiteSpace(rule.Id) || string.IsNullOrWhiteSpace(rule.Animation) || rule.Participants < 1 || rule.Participants > 16 ||
                !double.IsFinite(rule.Duration) || rule.Duration <= 0 || rule.Duration > 60 ||
                !double.IsFinite(rule.Radius) || rule.Radius < 0 || rule.Radius > 1000 ||
                !double.IsFinite(rule.Probability) || rule.Probability <= 0 ||
                !double.IsFinite(rule.Cooldown) || rule.Cooldown < .5) continue;
            var key = (rule.OwnerId, rule.Id);
            if (_cooldowns.TryGetValue(key, out var until) && until > Time) continue;
            for (int i = 0; i < pets.Count; i++)
            {
                var leader = pets[i];
                if (rule.OwnerId is not null && !string.Equals(leader.Id, rule.OwnerId, StringComparison.OrdinalIgnoreCase)) continue;
                if (!Eligible(leader, rule) || !Matches(leader, rule.Character)) continue;
                if (rule.Trigger == "mouse" && leader.PointerTrigger != "mouse") continue;
                if (rule.Trigger == "release" && leader.PointerTrigger != "release") continue;
                if (rule.Trigger == "state" && !string.Equals(leader.StateId, rule.State, StringComparison.OrdinalIgnoreCase)) continue;
                if (rule.Trigger is not ("mouse" or "release" or "state" or "random" or "proximity")) continue;
                var probability = rule.Participants == 1 ? rule.Probability : rule.Probability * leader.Behavior.Social;
                if (leader.Random.NextDouble() > probability) continue;
                _participants.Clear(); _participants.Add(leader);
                for (int j = 0; j < pets.Count && _participants.Count < rule.Participants; j++)
                {
                    var other = pets[j];
                    if (j != i && Eligible(other, rule) && Matches(other, rule.Partner) && Math.Abs(other.X-leader.X) <= rule.Radius && Math.Abs(other.Y-leader.Y) < 35)
                        _participants.Add(other);
                }
                if (_participants.Count != rule.Participants) continue;
                var session = new InteractionSession(Time, Time + rule.Duration, rule.Priority, rule.Interruptible, RequiresGround(rule));
                for (int j = 0; j < _participants.Count; j++)
                {
                    var p = _participants[j];
                    if (p.Interaction is { } previous) previous.Cancelled = true;
                    p.Vx = 0;
                    p.PointerTrigger = null;
                    p.AnimationOverride = j == 0 ? rule.Animation : rule.PartnerAnimation ?? rule.Animation;
                    p.Interaction = session;
                    p.InteractionTarget = _participants.Count < 2 ? null : _participants[j == 0 ? 1 : 0];
                    p.InteractionMotion = rule.Movement == "chase" ? (j == 0 ? 1 : -1) : 0;
                    if (p.InteractionTarget is { } target) p.FacingLeft = target.X < p.X;
                }
                _cooldowns[key] = Time + Math.Min(rule.Cooldown, 3600); break;
            }
        }
        for (int i = 0; i < pets.Count; i++)
        {
            pets[i].PointerTrigger = null;
            if (pets[i].Interaction is { Cancelled: true }) pets[i].ClearInteraction();
        }
    }
    public void Forget(string ownerId)
    {
        foreach (var key in _cooldowns.Keys.Where(key => key.Owner == ownerId).ToArray()) _cooldowns.Remove(key);
    }

    private static bool Matches(Character pet, string? name) => name is null || string.Equals(pet.Id, name, StringComparison.OrdinalIgnoreCase) ||
        string.Equals(pet.Name, name, StringComparison.OrdinalIgnoreCase);
    private static bool RequiresGround(InteractionDefinition rule) => rule.Participants > 1 || rule.Trigger is "proximity" or "random";
    private static bool Eligible(Character p, InteractionDefinition rule) => p.Visible && !p.IsGrabbed && !p.IsWallBonking && !p.HasDizzyReaction && p.Attachment is null &&
        (!p.IsFleeing || rule.Trigger is "mouse" or "release") &&
        p.Behavior.AllowInteractions && (rule.Participants == 1 || p.Behavior.Social > 0) &&
        (!RequiresGround(rule) || p.Grounded) &&
        (p.Interaction is null || p.Interaction.Cancelled || p.Interaction.Interruptible && rule.Priority > p.Interaction.Priority);
}
