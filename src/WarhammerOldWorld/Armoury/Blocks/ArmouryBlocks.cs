using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.Server;
using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.VisualIdentity;

namespace WarhammerOldWorld.Armoury.Blocks;

/// <summary>Верстак зброяра: права кнопка показує, що можна скласти з частин у сумках.</summary>
public sealed class BlockArmourersBench : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (!world.Claims.TryAccess(byPlayer, blockSel.Position, EnumBlockAccessFlags.Use)) return false;
        if (world.Api is ICoreClientAPI) world.Api.ModLoader.GetModSystem<ArmouryModSystem>().Client!.OpenBench(blockSel.Position);
        return true;
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        =>
        [
            new WorldInteraction { ActionLangCode = "wholdworld:blockhelp-bench", MouseButton = EnumMouseButton.Right },
            .. base.GetPlacedBlockInteractionHelp(world, selection, forPlayer)
        ];
}

/// <summary>Прилавок зброяра. Вікно відкриває відповідь сервера, бо запас у кожного гравця свій.</summary>
public sealed class BlockArmsStall : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (byPlayer is IServerPlayer player)
        {
            world.Api.ModLoader.GetModSystem<ArmouryModSystem>().Server!.ShowStall(player, blockSel.Position, TradeResult.Ok, open: true);
        }

        return true;
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        =>
        [
            new WorldInteraction { ActionLangCode = "wholdworld:blockhelp-stall", MouseButton = EnumMouseButton.Right },
            .. base.GetPlacedBlockInteractionHelp(world, selection, forPlayer)
        ];
}

/// <summary>Пам'ятає, якій державі належить прилавок: від цього залежать товари й ціни.</summary>
public sealed class BEArmsStall : BlockEntity
{
    private const string StateAttribute = "stateId";
    private const string DefaultStateId = "empire_reikland";

    public string StateId { get; private set; } = DefaultStateId;

    public override void OnBlockPlaced(ItemStack? byItemStack = null)
    {
        base.OnBlockPlaced(byItemStack);
        if (Api.Side == EnumAppSide.Server && Api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Map is { IsReady: true } map)
        {
            SetState(map.GetSurfaceProvinceAt(Pos.X, Pos.Z).OwnerFactionId);
        }
    }

    /// <summary>Прив'язує прилавок до держави. Держава без власних товарів торгує рейкландськими.</summary>
    public void SetState(string stateId)
    {
        StateId = GoodsRegistry.SoldIn(stateId).Any() ? stateId : DefaultStateId;
        MarkDirty();
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
    {
        base.GetBlockInfo(forPlayer, dsc);
        if (StateVisualRegistry.TryGet(StateId, out StateVisualProfile? state)) dsc.AppendLine(Lang.Get(state.NameKey));
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
    {
        base.FromTreeAttributes(tree, worldAccessForResolve);
        StateId = tree.GetString(StateAttribute, DefaultStateId);
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetString(StateAttribute, StateId);
    }
}
