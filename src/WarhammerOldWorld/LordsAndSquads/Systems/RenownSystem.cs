using ProtoBuf;
using Vintagestory.API.Server;
using WarhammerOldWorld.LordsAndSquads.Domain;

namespace WarhammerOldWorld.LordsAndSquads.Systems;

/// <summary>Серверна слава та прихильність гравців. Зберігається в даних гравця у світі.</summary>
public sealed class RenownSystem
{
    private const string ModDataKey = "wholdworld:renown_state";

    public static PlayerRenownState Get(IServerPlayer player)
    {
        SavedRenown saved = player.GetModData<SavedRenown?>(ModDataKey) ?? new SavedRenown();
        return new PlayerRenownState(saved.Fame, saved.Favour);
    }

    public static PlayerRenownState Add(IServerPlayer player, string stateId, int favour, int fame)
    {
        PlayerRenownState renown = Get(player);
        renown.AddFame(fame);
        renown.AddFavour(stateId, favour);
        player.SetModData(ModDataKey, new SavedRenown { Fame = renown.Fame, Favour = new Dictionary<string, int>(renown.Favour) });
        return renown;
    }

    [ProtoContract]
    private sealed class SavedRenown
    {
        [ProtoMember(1)]
        public int Fame { get; set; }

        [ProtoMember(2)]
        public Dictionary<string, int> Favour { get; set; } = [];
    }
}
