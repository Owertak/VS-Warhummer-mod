namespace WarhammerOldWorld.Core.Domain.Factions;

/// <summary>Репутація одного гравця. Значення фракцій, чий модуль тимчасово вимкнено, зберігаються.</summary>
public sealed class ReputationLedger
{
    private readonly Dictionary<string, int> values;

    public ReputationLedger(IReadOnlyDictionary<string, int>? saved = null)
        => values = saved is null ? [] : new Dictionary<string, int>(saved);

    public IReadOnlyDictionary<string, int> Values => values;

    public int Get(FactionDefinition faction)
        => Math.Clamp(values.GetValueOrDefault(faction.Id, faction.DefaultReputation), ReputationRules.Min, ReputationRules.Max);

    public ReputationChange Add(FactionDefinition faction, int amount)
    {
        int old = Get(faction);
        int updated = (int)Math.Clamp((long)old + amount, ReputationRules.Min, ReputationRules.Max);
        values[faction.Id] = updated;
        return new ReputationChange(faction.Id, old, updated);
    }
}
