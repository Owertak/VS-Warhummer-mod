using Vintagestory.API.Common;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Factions.Sylvania;

public sealed class SylvaniaModSystem : ModSystem
{
    public override void Start(ICoreAPI api)
        => api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Factions
            .Register(new FactionDefinition("sylvania_von_carstein", "wholdworld:faction-sylvania-von-carstein", DefaultReputation: -40));
}
