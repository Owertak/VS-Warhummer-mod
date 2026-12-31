using System.Diagnostics.CodeAnalysis;

namespace WarhammerOldWorld.Core.Domain.Factions;

/// <summary>Реєстр фракцій. Наповнюють його модулі фракцій, ядро не знає жодної наперед.</summary>
public sealed class FactionRegistry
{
    private readonly Dictionary<string, FactionDefinition> factions = [];

    public IReadOnlyCollection<FactionDefinition> All => factions.Values;

    public void Register(FactionDefinition faction)
    {
        if (!factions.TryAdd(faction.Id, faction))
        {
            throw new InvalidOperationException($"Faction '{faction.Id}' is already registered.");
        }
    }

    public bool TryGet(string id, [NotNullWhen(true)] out FactionDefinition? faction) => factions.TryGetValue(id, out faction);
}
