using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Artillery.Domain;
using WarhammerOldWorld.Artillery.Items;

namespace WarhammerOldWorld.Artillery.Blocks;

/// <summary>
/// Гармата на мурах міста. Поки її не чіпають, це звичайний блок: сотні гармат-істот гальмували б сервер,
/// а повторна побудова міста подвоювала б їх. Права кнопка викочує справжню гармату.
/// </summary>
public sealed class BlockGarrisonGun : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        BlockPos pos = blockSel.Position;
        if (!world.Claims.TryAccess(byPlayer, pos, EnumBlockAccessFlags.BuildOrBreak)) return false;
        if (world.Side != EnumAppSide.Server) return true;

        Vec3i side = BlockFacing.FromCode(Variant["side"]).Normali;
        world.BlockAccessor.SetBlock(0, pos);
        EntityFieldGun.Spawn(world, new AssetLocation(Code.Domain, Variant["kind"]), pos.ToVec3d().Add(0.5, 0, 0.5),
            GunLaying.YawToward(side.X, side.Z));
        return true;
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        =>
        [
            new WorldInteraction { ActionLangCode = "wholdworld:artillery-help-garrison", MouseButton = EnumMouseButton.Right },
            .. base.GetPlacedBlockInteractionHelp(world, selection, forPlayer)
        ];
}
