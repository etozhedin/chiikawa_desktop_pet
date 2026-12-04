using ChiikawaDesktopPets.Core.Configuration;

namespace ChiikawaDesktopPets.Core.Behavior;

public sealed class InteractionRegistry
{
    private readonly List<InteractionDefinition> _rules = [];
    public IReadOnlyList<InteractionDefinition> Rules => _rules;

    public void Update(IEnumerable<InteractionDefinition> shared, IEnumerable<CharacterDefinition> activeCharacters)
    {
        _rules.Clear();
        _rules.AddRange(shared);
        foreach (var character in activeCharacters)
        {
            foreach (var rule in character.Interactions)
            {
                rule.OwnerId = character.Id;
                _rules.Add(rule);
            }
        }
        _rules.Sort((left, right) => right.Priority.CompareTo(left.Priority));
    }
}
