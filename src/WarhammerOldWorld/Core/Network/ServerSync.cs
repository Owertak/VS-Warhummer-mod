using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Network;

/// <summary>Надсилає гравцям зміни серверного стану.</summary>
public sealed class ServerSync
{
    private readonly IServerNetworkChannel channel;

    public ServerSync(ICoreServerAPI api, CorruptionSystem corruption, ReputationSystem reputation)
    {
        channel = api.Network.GetChannel(WarhammerChannel.Name);
        api.Event.PlayerNowPlaying += player => SendReputation(player, null);
        corruption.TierChanged += (player, tier) => channel.SendPacket(new CorruptionTierPacket { Tier = tier }, player);
        reputation.Changed += OnReputationChanged;
    }

    private void OnReputationChanged(IServerPlayer player, ReputationChange change)
        => SendReputation(player, change.StandingChanged ? change.FactionId : null);

    private void SendReputation(IServerPlayer player, string? standingChangedFactionId)
        => channel.SendPacket(
            new ReputationPacket
            {
                Values = new Dictionary<string, int>(ReputationSystem.GetLedger(player).Values),
                StandingChangedFactionId = standingChangedFactionId
            },
            player);
}
