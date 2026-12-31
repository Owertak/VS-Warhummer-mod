using ProtoBuf;
using Vintagestory.API.Server;
using WarhammerOldWorld.Contracts.Domain;

namespace WarhammerOldWorld.Contracts.Systems;

/// <summary>Журнали контрактів гравців у мережі. Зберігаються в даних гравця у світі.</summary>
public sealed class ContractStore
{
    private const string ModDataKey = "wholdworld:player_contracts";

    private readonly Dictionary<string, PlayerContractLog> loaded = [];

    public PlayerContractLog Get(IServerPlayer player)
    {
        if (loaded.TryGetValue(player.PlayerUID, out PlayerContractLog? log)) return log;

        SavedContracts saved = player.GetModData<SavedContracts?>(ModDataKey) ?? new SavedContracts();
        List<ActiveContract> active = [];
        foreach (SavedContract contract in saved.Active)
        {
            if (ContractOffer.TryParse(contract.OfferId, out ContractOffer offer)) active.Add(new ActiveContract(offer, contract.Progress));
        }

        return loaded[player.PlayerUID] = new PlayerContractLog(active, saved.Completed);
    }

    public void Save(IServerPlayer player)
    {
        PlayerContractLog log = Get(player);
        player.SetModData(ModDataKey, new SavedContracts
        {
            Active = [.. log.Active.Select(c => new SavedContract { OfferId = c.Offer.Id, Progress = c.Progress })],
            Completed = [.. log.Completed]
        });
    }

    public void Forget(IServerPlayer player) => loaded.Remove(player.PlayerUID);

    [ProtoContract]
    private sealed class SavedContracts
    {
        [ProtoMember(1)]
        public List<SavedContract> Active { get; set; } = [];

        [ProtoMember(2)]
        public List<string> Completed { get; set; } = [];
    }

    [ProtoContract]
    private sealed class SavedContract
    {
        [ProtoMember(1)]
        public string OfferId { get; set; } = "";

        [ProtoMember(2)]
        public int Progress { get; set; }
    }
}
