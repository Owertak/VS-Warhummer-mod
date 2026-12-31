using System.Text;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Items;

/// <summary>Холодна зброя держав. Особливості бере з <c>data/state_weapons.json</c> за кодом предмета.</summary>
public sealed class ItemStateWeapon : Item
{
    public StateWeaponSpec Spec { get; private set; } = null!;

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);
        Spec = StateWeaponRegistry.Get(Code.Path);
    }

    public override float GetDamageToEntity(float baseDamage, Entity entity, ItemStack itemStack, ref bool isCriticalHit)
        => CreatureProfile.ApplyDefense(base.GetDamageToEntity(baseDamage, entity, itemStack, ref isCriticalHit), Spec.DamageType, entity);

    public override void OnAttackingWith(IWorldAccessor world, Entity byEntity, Entity attackedEntity, ItemSlot itemslot)
    {
        // База може зламати предмет, тому силу удару беремо заздалегідь.
        float power = itemslot.Itemstack is { } stack ? GetAttackPower(stack) : 0;
        base.OnAttackingWith(world, byEntity, attackedEntity, itemslot);
        if (world.Side != EnumAppSide.Server || attackedEntity is null || power <= 0) return;

        if (MeleeTargets.MayAttack(byEntity, attackedEntity)) Stagger(world, attackedEntity, power);
        if (byEntity is EntityAgent { MountedOn: not null } && MeleeTargets.MayAttack(byEntity, attackedEntity)) Charge(byEntity, attackedEntity, power);
        if (Spec.SweepRadius > 0) Sweep(world, byEntity, attackedEntity, power * Spec.SweepDamageShare);
    }

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
        dsc.AppendLine(Lang.Get("wholdworld:weapon-damage-type", Lang.Get(LangKeys.Of(Spec.DamageType))));
        if (Spec.SweepRadius > 0) dsc.AppendLine(Lang.Get("wholdworld:weapon-sweep", Spec.SweepRadius, Percent(Spec.SweepDamageShare)));
        if (Spec.StaggerBonus > 0) dsc.AppendLine(Lang.Get("wholdworld:weapon-stagger", Percent(Spec.StaggerBonus)));
        if (Spec.MountedMultiplier > 1) dsc.AppendLine(Lang.Get("wholdworld:weapon-mounted", Spec.MountedMultiplier));
        if (Spec.CorruptionPerMinute > 0) dsc.AppendLine(Lang.Get("wholdworld:weapon-corrupting"));
    }

    private static int Percent(float share) => (int)MathF.Round(share * 100);

    private void Stagger(IWorldAccessor world, Entity target, float power)
    {
        ItemSlot? shield = MeleeTargets.RaisedShield(target);
        StaggerResult result = StaggerCalculator.Compute(power, Spec.StaggerBonus, shield is not null);
        if (result.ShieldDamage > 0) shield?.Itemstack?.Collectible.DamageItem(world, target, shield, result.ShieldDamage);
        world.Api.ModLoader.GetModSystem<StaggerSystem>().Stagger(target, result.Seconds);
    }

    private void Charge(Entity byEntity, Entity target, float power)
    {
        float bonus = MountedCharge.Bonus(power, Spec.MountedMultiplier, mounted: true) * byEntity.Stats.GetBlended("meleeWeaponsDamage");
        if (bonus <= 0) return;
        DamageSource source = MeleeSource(byEntity, EnumDamageType.PiercingAttack);
        source.IgnoreInvFrames = true; // звичайний удар щойно влучив у ту саму ціль
        target.ReceiveDamage(source, CreatureProfile.ApplyDefense(bonus, Spec.DamageType, target));
    }

    private DamageSource MeleeSource(Entity byEntity, EnumDamageType type) => new()
    {
        Source = byEntity is EntityPlayer ? EnumDamageSource.Player : EnumDamageSource.Entity,
        SourceEntity = byEntity,
        Type = type,
        DamageTier = ToolTier
    };

    private void Sweep(IWorldAccessor world, Entity byEntity, Entity mainTarget, float power)
    {
        Vec3d center = byEntity.Pos.XYZ;
        (double facingX, double facingZ) = SweepArc.Facing(byEntity.Pos.Yaw);
        Entity[] neighbours = world.GetEntitiesAround(center, Spec.SweepRadius, 2, e =>
            e.EntityId != byEntity.EntityId && e.EntityId != mainTarget.EntityId
            && SweepArc.Contains(facingX, facingZ, e.Pos.X - center.X, e.Pos.Z - center.Z, Spec.SweepRadius)
            && MeleeTargets.MaySweep(byEntity, e));

        foreach (Entity neighbour in neighbours)
        {
            float damage = power * byEntity.Stats.GetBlended("meleeWeaponsDamage");
            neighbour.ReceiveDamage(MeleeSource(byEntity, EnumDamageType.SlashingAttack), CreatureProfile.ApplyDefense(damage, Spec.DamageType, neighbour));
        }
    }
}

/// <summary>Кого дозволено зачепити: ті самі правила PvP і привілеї, що й для звичайного удару гри.</summary>
internal static class MeleeTargets
{
    public static bool MayAttack(Entity attacker, Entity target)
    {
        if (!target.Alive || target is not EntityAgent) return false;
        if (attacker is not EntityPlayer { Player: IServerPlayer player } || attacker.Api is not ICoreServerAPI api) return true;
        return target is EntityPlayer
            ? api.Server.Config.AllowPvP && player.HasPrivilege(Privilege.attackplayers)
            : player.HasPrivilege(Privilege.attackcreatures);
    }

    /// <summary>Розмах не чіпає приручених тварин і мирних жителів: удар по них має бути свідомим.</summary>
    public static bool MaySweep(Entity attacker, Entity target)
        => MayAttack(attacker, target) && (target is EntityPlayer || CreatureProfile.IsHostile(target));

    public static ItemSlot? RaisedShield(Entity target)
        => target is EntityPlayer { Controls.Sneak: true } player
            ? new[] { player.LeftHandItemSlot, player.RightHandItemSlot }
                .FirstOrDefault(slot => slot?.Itemstack?.ItemAttributes?["shield"].Exists == true)
            : null;
}
