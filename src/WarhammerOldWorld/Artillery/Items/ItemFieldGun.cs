using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Util;
using WarhammerOldWorld.Artillery.Domain;

namespace WarhammerOldWorld.Artillery.Items;

/// <summary>Гармата в руках: права кнопка по землі ставить її на позицію.</summary>
public sealed class ItemFieldGun : Item
{
    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel,
        bool firstEvent, ref EnumHandHandling handling)
    {
        if (!firstEvent || blockSel is null || blockSel.Face != BlockFacing.UP || byEntity is not EntityPlayer { Player: { } player }) return;
        handling = EnumHandHandling.PreventDefaultAction;
        IWorldAccessor world = byEntity.World;
        if (world.Side != EnumAppSide.Server || !world.Claims.TryAccess(player, blockSel.Position, EnumBlockAccessFlags.BuildOrBreak)) return;

        Entity gun = world.ClassRegistry.CreateEntity(world.GetEntityType(Code));
        gun.Pos.SetPosWithDimension(blockSel.FullPosition);
        gun.Pos.Yaw = byEntity.Pos.Yaw;
        gun.PositionBeforeFalling.Set(gun.Pos.XYZ);
        world.SpawnEntity(gun);
        if (player.WorldData.CurrentGameMode == EnumGameMode.Creative) return;
        slot.TakeOut(1);
        slot.MarkDirty();
    }

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
        FieldGunSpec spec = FieldGunRegistry.Get(Code.Path);
        dsc.AppendLine(Lang.Get("wholdworld:artillery-damage", spec.Piece.ShotsPerSalvo, spec.Piece.DamagePerShot));
        if (spec.BlastRadius > 0) dsc.AppendLine(Lang.Get("wholdworld:weapon-blast", spec.BlastRadius));
        dsc.AppendLine(Lang.Get("wholdworld:artillery-crew", spec.Piece.Crew, spec.Piece.ReloadSeconds));
    }

    public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
        => new[] { new WorldInteraction { ActionLangCode = "wholdworld:artillery-help-place", MouseButton = EnumMouseButton.Right } }
            .Append(base.GetHeldInteractionHelp(inSlot));
}
