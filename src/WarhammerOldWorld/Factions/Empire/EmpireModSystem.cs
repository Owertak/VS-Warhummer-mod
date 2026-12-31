using Vintagestory.API.Common;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Factions.Empire;

/// <summary>Держави Імперії та їхній вміст: порохова зброя, таверни, видавці контрактів.</summary>
public sealed class EmpireModSystem : ModSystem
{
    public override void Start(ICoreAPI api)
    {
        FactionRegistry factions = api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Factions;
        factions.Register(new FactionDefinition("empire_reikland", "wholdworld:state-empire-reikland"));
        factions.Register(new FactionDefinition("empire_nuln", "wholdworld:state-empire-nuln"));
        factions.Register(new FactionDefinition("empire_middenland", "wholdworld:state-empire-middenland"));
    }
}
