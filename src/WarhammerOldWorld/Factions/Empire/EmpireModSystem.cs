using Vintagestory.API.Common;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Factions.Empire;

public sealed class EmpireModSystem : ModSystem
{
    public override void Start(ICoreAPI api)
        => api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Factions
            .Register(new FactionDefinition("empire_reikland", "wholdworld:faction-empire-reikland", DefaultReputation: 0));
}
