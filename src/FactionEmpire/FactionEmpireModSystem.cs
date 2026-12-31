using Vintagestory.API.Common;
using WarhammerCore;
using WarhammerCore.Domain.Factions;

namespace FactionEmpire;

public sealed class FactionEmpireModSystem : ModSystem
{
    public override void Start(ICoreAPI api)
        => api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Factions
            .Register(new FactionDefinition("empire_reikland", "whempire:faction-empire-reikland", DefaultReputation: 0));
}
