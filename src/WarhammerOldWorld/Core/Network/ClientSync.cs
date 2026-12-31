using Vintagestory.API.Client;
using Vintagestory.API.Config;
using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Core.Network;

/// <summary>Приймає серверний стан на клієнті та показує гравцеві переходи між рівнями.</summary>
public sealed class ClientSync
{
    private readonly ICoreClientAPI api;
    private readonly FactionRegistry factions;

    public ClientSync(ICoreClientAPI api, FactionRegistry factions)
    {
        this.api = api;
        this.factions = factions;
        api.Network.GetChannel(WarhammerChannel.Name)
            .SetMessageHandler<CorruptionTierPacket>(OnCorruptionTier)
            .SetMessageHandler<ReputationPacket>(OnReputation);
    }

    /// <summary>Остання відома репутація локального гравця, основа для майбутнього інтерфейсу.</summary>
    public ReputationLedger Reputation { get; private set; } = new();

    private void OnCorruptionTier(CorruptionTierPacket packet)
        => api.ShowChatMessage(Lang.Get("wholdworld:notify-corruption-tier", Lang.Get(LangKeys.Of(packet.Tier))));

    private void OnReputation(ReputationPacket packet)
    {
        Reputation = new ReputationLedger(packet.Values);
        if (packet.StandingChangedFactionId is null) return;
        if (!factions.TryGet(packet.StandingChangedFactionId, out FactionDefinition? faction)) return;

        FactionStanding standing = ReputationRules.GetStanding(Reputation.Get(faction));
        api.ShowChatMessage(Lang.Get("wholdworld:notify-standing", Lang.Get(faction.NameKey), Lang.Get(LangKeys.Of(standing))));
    }
}
