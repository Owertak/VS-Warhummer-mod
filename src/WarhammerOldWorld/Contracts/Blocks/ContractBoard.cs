using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Contracts.Domain;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.VisualIdentity;

namespace WarhammerOldWorld.Contracts.Blocks;

/// <summary>Дошка контрактів. Права кнопка показує список; вікно відкриває відповідь сервера.</summary>
public sealed class BlockContractBoard : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (world.BlockAccessor.GetBlockEntity(blockSel.Position) is not BEContractBoard board)
        {
            return base.OnBlockInteractStart(world, byPlayer, blockSel);
        }

        if (byPlayer is IServerPlayer player)
        {
            world.Api.ModLoader.GetModSystem<ContractModSystem>().Contracts!.ShowBoard(player, blockSel.Position, board.StateId, open: true);
        }

        return true;
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        =>
        [
            new WorldInteraction { ActionLangCode = "wholdworld:blockhelp-contract-board", MouseButton = EnumMouseButton.Right },
            .. base.GetPlacedBlockInteractionHelp(world, selection, forPlayer)
        ];
}

/// <summary>Пам'ятає, якій державі належить дошка.</summary>
public sealed class BEContractBoard : BlockEntity
{
    private const string StateAttribute = "stateId";
    private const string DefaultStateId = "empire_reikland";

    public string StateId { get; private set; } = DefaultStateId;

    public override void OnBlockPlaced(ItemStack? byItemStack = null)
    {
        base.OnBlockPlaced(byItemStack);
        // Дошка гравця належить державі, на чиїй землі вона стоїть.
        if (Api.Side == EnumAppSide.Server && Api.ModLoader.GetModSystem<WarhammerCoreModSystem>().Map is { IsReady: true } map)
        {
            SetState(map.GetSurfaceProvinceAt(Pos.X, Pos.Z).OwnerFactionId);
        }
    }

    /// <summary>Прив'язує дошку до держави. Держава без контрактів лишає дошку Рейкланду.</summary>
    public void SetState(string stateId)
    {
        StateId = ContractRegistry.All.Any(c => c.IssuerStateIds.Contains(stateId)) ? stateId : DefaultStateId;
        MarkDirty();
    }

    public override void GetBlockInfo(IPlayer forPlayer, StringBuilder dsc)
    {
        base.GetBlockInfo(forPlayer, dsc);
        if (StateVisualRegistry.TryGet(StateId, out StateVisualProfile? state))
        {
            dsc.AppendLine(Lang.Get("wholdworld:contract-board-owner", Lang.Get(state.NameKey)));
        }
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
