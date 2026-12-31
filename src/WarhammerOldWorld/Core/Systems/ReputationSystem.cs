using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Core.Systems;

/// <summary>Серверна репутація гравців у фракцій. Зберігається в даних гравця у світі.</summary>
public sealed class ReputationSystem
{
    private const string ModDataKey = "wholdworld:reputation_values";

    /// <summary>Репутація гравця змінилася.</summary>
    public event Action<IServerPlayer, ReputationChange>? Changed;

    public static ReputationLedger GetLedger(IServerPlayer player)
        => new(player.GetModData<Dictionary<string, int>?>(ModDataKey));

    public ReputationChange Add(IServerPlayer player, FactionDefinition faction, int amount)
    {
        ReputationLedger ledger = GetLedger(player);
        ReputationChange change = ledger.Add(faction, amount);
        if (change.OldValue == change.NewValue) return change;

        player.SetModData(ModDataKey, new Dictionary<string, int>(ledger.Values));
        Changed?.Invoke(player, change);
        return change;
    }
}
