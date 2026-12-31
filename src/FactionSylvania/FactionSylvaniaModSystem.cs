using Vintagestory.API.Common;
using WarhammerCore;
using WarhammerCore.Domain.Factions;

namespace FactionSylvania;

public sealed class FactionSylvaniaModSystem : ModSystem
{
    public override void Start(ICoreAPI api)
        => api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Factions
            .Register(new FactionDefinition("vampire_sylvania", "whsylvania:faction-vampire-sylvania", DefaultReputation: -40));
}
