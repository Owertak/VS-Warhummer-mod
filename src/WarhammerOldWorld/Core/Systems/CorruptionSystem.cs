using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Items;

namespace WarhammerOldWorld.Core.Systems;

/// <summary>
/// Серверна Порча гравців. Стан лежить у WatchedAttributes сутності гравця,
/// тому гра сама зберігає його й синхронізує з клієнтами.
/// </summary>
public sealed class CorruptionSystem
{
    /// <summary>Стат сутності з опором: кожні +0.1 понад базову 1 зменшують накопичення на 10%.</summary>
    public const string ResistanceStat = "whCorruptionResistance";

    private const string ValueAttribute = "wholdworld:corruption_value";
    private const string TypeAttribute = "wholdworld:corruption_type";
    private const int TickIntervalMs = 5000;

    private readonly ICoreServerAPI api;
    private readonly OldWorldMapSystem map;
    private readonly CorruptionCalculator calculator;

    public CorruptionSystem(ICoreServerAPI api, OldWorldMapSystem map, CorruptionCalculator calculator)
    {
        this.api = api;
        this.map = map;
        this.calculator = calculator;
        api.Event.RegisterGameTickListener(OnTick, TickIntervalMs);
    }

    /// <summary>Гравець перейшов на інший рівень Порчі.</summary>
    public event Action<IServerPlayer, CorruptionTier>? TierChanged;

    /// <summary>Поточна Порча. Працює і на сервері, і на клієнті.</summary>
    public static CorruptionState Get(Entity entity)
    {
        ITreeAttribute attributes = entity.WatchedAttributes;
        return new CorruptionState(attributes.GetFloat(ValueAttribute), (CorruptionType)attributes.GetInt(TypeAttribute));
    }

    public void Set(IServerPlayer player, CorruptionState state)
    {
        CorruptionState old = Get(player.Entity);
        if (old == state) return;

        player.Entity.WatchedAttributes.SetFloat(ValueAttribute, state.Value);
        player.Entity.WatchedAttributes.SetInt(TypeAttribute, (int)state.Type);
        if (old.Tier != state.Tier) TierChanged?.Invoke(player, state.Tier);
    }

    public CorruptionState Cleanse(IServerPlayer player, CleanseMethod method, float amount)
    {
        Set(player, CorruptionCalculator.Cleanse(Get(player.Entity), method, amount));
        return Get(player.Entity);
    }

    private void OnTick(float elapsedSeconds)
    {
        if (!map.IsReady) return;

        foreach (IPlayer online in api.World.AllOnlinePlayers)
        {
            if (online is not IServerPlayer { ConnectionState: EnumClientState.Playing, Entity.Alive: true } player) continue;

            ProvinceDefinition province = map.GetProvinceAt(player.Entity.Pos);
            var exposure = new CorruptionExposure(
                province.BaseCorruptionType,
                map.GetCorruptionRateAt(player.Entity.Pos),
                province.IsClean,
                player.Entity.Stats.GetBlended(ResistanceStat) - 1,
                elapsedSeconds).WithCarriedSource(CorruptionType.Vampiric, CarriedRate(player));
            Set(player, calculator.Advance(Get(player.Entity), exposure));
        }
    }

    /// <summary>Найсильніший проклятий предмет на поясі або в руках; кілька клинків не складаються.</summary>
    private static float CarriedRate(IServerPlayer player)
        => player.InventoryManager.GetHotbarInventory()
            .Select(slot => (slot.Itemstack?.Item as ItemStateWeapon)?.Spec.CorruptionPerMinute ?? 0)
            .DefaultIfEmpty(0)
            .Max();
}
