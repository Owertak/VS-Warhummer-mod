using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Factions.Empire.Items;

/// <summary>Свинцева куля: летить за правилами снарядів гри, б'є як порох і зникає після влучання.</summary>
public sealed class EntityBlackpowderShot : EntityProjectile, IProjectile
{
    public const string EntityCode = "wholdworld:blackpowder_shot";

    private const float HitMargin = 0.1f;
    private const double TargetSearchMargin = 3;

    private Vec3d? previous;

    void IProjectile.PreInitialize()
    {
        previous = Pos.XYZ;
        Collectible = false;
        SetInitialRotation();
    }

    /// <summary>Перевіряє весь шлях за такт, а не лише околицю кінцевої точки: куля швидша за стрілу.</summary>
    protected override bool TryAttackEntity(double impactSpeed)
    {
        if (World.Side != EnumAppSide.Server || !Alive) return false;
        Vec3d to = Pos.XYZ, from = previous ?? to;
        previous = to;

        Vec3d middle = (from + to) * 0.5;
        float radius = (float)(from.DistanceTo(to) / 2 + TargetSearchMargin);
        Entity? target = null;
        double nearest = double.MaxValue;
        foreach (Entity entity in World.GetEntitiesAround(middle, radius, radius, CanHitTarget))
        {
            Cuboidd box = entity.CollisionBox.ToDouble().Translate(entity.Pos.X, entity.Pos.Y, entity.Pos.Z).GrowBy(HitMargin, HitMargin, HitMargin);
            if (SegmentHit.Fraction((from.X, from.Y, from.Z), (to.X, to.Y, to.Z), (box.X1, box.Y1, box.Z1), (box.X2, box.Y2, box.Z2)) is { } fraction
                && fraction < nearest)
            {
                (target, nearest) = (entity, fraction);
            }
        }

        if (target is null) return false;
        ImpactOnEntity(target);
        Die();
        return true;
    }

    protected override void ApplyModifiers(ref float damage, Entity target)
    {
        base.ApplyModifiers(ref damage, target);
        damage = CreatureProfile.ApplyDefense(damage, WarhammerDamageType.Blackpowder, target);
    }

    protected override void IsColliding(EntityPos pos, double impactSpeed)
    {
        base.IsColliding(pos, impactSpeed);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        BlackpowderEffects.Impact(World, pos.XYZ);
        Die();
    }
}

/// <summary>Частинки та звуки пострілу. Викликаються на сервері, тому їх бачать усі поруч.</summary>
internal static class BlackpowderEffects
{
    // Звуки гри: близький грім на високому тоні звучить як постріл.
    private static readonly AssetLocation ShotSound = new("game:sounds/weather/lightning-verynear");
    private static readonly AssetLocation PanSound = new("game:sounds/torch-ignite");
    private static readonly AssetLocation LockSound = new("game:sounds/effect/latch");

    public static void Shot(Entity shooter, Vec3d muzzle, Vec3d direction, bool longGun)
    {
        IWorldAccessor world = shooter.World;
        world.PlaySoundAt(ShotSound, muzzle.X, muzzle.Y, muzzle.Z, null, longGun ? 1.5f : 1.9f, 96, longGun ? 1f : 0.7f);

        Vec3f push = direction.ToVec3f();
        world.SpawnParticles(Flash(muzzle, push, longGun ? 26 : 16));
        world.SpawnParticles(Smoke(muzzle, push.Clone().Mul(2.6f), longGun ? 34 : 20, 2.6f));
    }

    public static void Misfire(Entity shooter, Vec3d pan)
    {
        shooter.World.PlaySoundAt(PanSound, pan.X, pan.Y, pan.Z, null, true, 16);
        shooter.World.SpawnParticles(Smoke(pan, new Vec3f(0, 0.4f, 0), 6, 1.2f));
    }

    public static void Lock(Entity shooter, IPlayer? dualCallBy)
        => shooter.World.PlaySoundAt(LockSound, shooter, dualCallBy, true, 12, 0.6f);

    public static void Impact(IWorldAccessor world, Vec3d at) => world.SpawnParticles(Smoke(at, new Vec3f(0, 0.5f, 0), 5, 0.6f));

    private static SimpleParticleProperties Flash(Vec3d at, Vec3f push, int quantity) => new(
        quantity, quantity * 1.4f, ColorUtil.ToRgba(255, 255, 196, 110),
        at.AddCopy(-0.05, -0.05, -0.05), at.AddCopy(0.05, 0.05, 0.05),
        push.Clone().Mul(3).Add(-0.8f, -0.8f, -0.8f), push.Clone().Mul(7).Add(0.8f, 0.8f, 0.8f),
        0.12f, 0, 0.2f, 0.55f, EnumParticleModel.Quad)
    {
        VertexFlags = 255
    };

    private static SimpleParticleProperties Smoke(Vec3d at, Vec3f push, int quantity, float seconds) => new(
        quantity, quantity * 1.3f, ColorUtil.ToRgba(120, 205, 202, 196),
        at.AddCopy(-0.1, -0.08, -0.1), at.AddCopy(0.1, 0.12, 0.1),
        push.Clone().Mul(0.3f).Add(-0.35f, -0.1f, -0.35f), push.Clone().Add(0.35f, 0.35f, 0.35f),
        seconds, -0.02f, 0.5f, 1.4f, EnumParticleModel.Quad)
    {
        OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, -14),
        SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, 1.6f),
        WindAffected = true,
        WindAffectednes = 0.6f,
        SelfPropelled = false
    };
}
