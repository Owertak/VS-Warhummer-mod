using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;

namespace WarhammerOldWorld.Core.Simulation.Blocks;

/// <summary>Дошка листівок на міській площі: правий клік читає Хроніку, найближчі новини першими.</summary>
public sealed class BlockPamphletBoard : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (byPlayer is IServerPlayer player) world.Api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Strategy?.ShowPamphlets(player, blockSel.Position);
        return true;
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        =>
        [
            new WorldInteraction { ActionLangCode = "wholdworld:blockhelp-pamphlet-board", MouseButton = EnumMouseButton.Right },
            .. base.GetPlacedBlockInteractionHelp(world, selection, forPlayer)
        ];
}
