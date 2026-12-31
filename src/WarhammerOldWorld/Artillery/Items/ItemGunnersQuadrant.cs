using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Artillery.Items;

/// <summary>Гарматний квадрант: наводить найближчу гармату туди, куди дивиться навідник.</summary>
public sealed class ItemGunnersQuadrant : Item
{
    private const float GunRadius = 6;
    private const double SightRange = 200;
    private const string ErrorCode = "wholdworld-quadrant";

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel,
        bool firstEvent, ref EnumHandHandling handling)
    {
        handling = EnumHandHandling.PreventDefaultAction;
        if (!firstEvent || byEntity is not EntityPlayer { Player: IServerPlayer player }) return;

        IWorldAccessor world = byEntity.World;
        var gun = world.GetNearestEntity(byEntity.Pos.XYZ, GunRadius, GunRadius, e => e is EntityFieldGun) as EntityFieldGun;
        if (gun is null)
        {
            Tell(player, "wholdworld:artillery-no-gun");
            return;
        }

        if (gun.IsBusy || !world.Claims.TryAccess(player, gun.Pos.AsBlockPos, EnumBlockAccessFlags.Use)) return;
        if (FindTarget(byEntity) is not { } target)
        {
            Tell(player, "wholdworld:artillery-no-target");
            return;
        }

        (double distance, bool inRange) = gun.LayOn(target);
        player.SendMessage(GlobalConstants.InfoLogChatGroup, Lang.GetL(player.LanguageCode,
            inRange ? "wholdworld:artillery-laid" : "wholdworld:artillery-out-of-range", Math.Round(distance), Math.Round(gun.Elevation)),
            EnumChatType.Notification);
    }

    public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
        => new[] { new WorldInteraction { ActionLangCode = "wholdworld:artillery-help-aim", MouseButton = EnumMouseButton.Right } }
            .Append(base.GetHeldInteractionHelp(inSlot));

    /// <summary>Перший ворог або блок на лінії погляду. Самі гармати й дрібні предмети погляд не зупиняють.</summary>
    private static Vec3d? FindTarget(EntityAgent byEntity)
    {
        Vec3d eyes = byEntity.Pos.XYZ.Add(0, byEntity.LocalEyePos.Y, 0);
        Vec3d end = eyes.AheadCopy(SightRange, byEntity.Pos.Pitch, byEntity.Pos.Yaw);
        BlockSelection? block = null;
        EntitySelection? entity = null;
        byEntity.World.RayTraceForSelection(eyes, end, ref block, ref entity, null, e => e.EntityId != byEntity.EntityId && CreatureProfile.IsHostile(e));
        if (entity?.Entity is { } enemy) return enemy.Pos.XYZ.Add(0, enemy.CollisionBox.Y2 / 2, 0);
        return block?.FullPosition;
    }

    private static void Tell(IServerPlayer player, string key) => player.SendIngameError(ErrorCode, Lang.GetL(player.LanguageCode, key));
}
