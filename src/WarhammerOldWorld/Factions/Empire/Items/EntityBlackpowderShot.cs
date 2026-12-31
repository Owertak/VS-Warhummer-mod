using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Factions.Empire.Items;

/// <summary>
/// Куля, картеч або арбалетний болт: летить за правилами снарядів гри й зникає після влучання.
/// Тип шкоди задає <c>attributes.damageType</c> істоти.
/// </summary>
public sealed class EntityBlackpowderShot : EntityProjectile, IProjectile
{
    public const string EntityCode = "wholdworld:blackpowder_shot";
    public const string BoltCode = "wholdworld:crossbow_bolt";

    private const float HitMargin = 0.1f;

    private Vec3d? previous;

    private WarhammerDamageType DamageKind
        => Enum.TryParse(Properties.Attributes?["damageType"].AsString(), out WarhammerDamageType type) ? type : WarhammerDamageType.Blackpowder;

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

        Entity? target = ProjectileSweep.Targets(World, from, to, HitMargin, CanHitTarget).Select(hit => hit.Target).FirstOrDefault();
        if (target is null) return false;
        ImpactOnEntity(target);
        Die();
        return true;
    }

    protected override void ApplyModifiers(ref float damage, Entity target)
    {
        base.ApplyModifiers(ref damage, target);
        damage = CreatureProfile.ApplyDefense(damage, DamageKind, target);
    }

    protected override void IsColliding(EntityPos pos, double impactSpeed)
    {
        base.IsColliding(pos, impactSpeed);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        if (DamageKind == WarhammerDamageType.Blackpowder) BlackpowderEffects.Impact(World, pos.XYZ);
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
    private static readonly AssetLocation DrawSound = new("game:sounds/bow-draw");
    private static readonly AssetLocation ReleaseSound = new("game:sounds/bow-release");

    public static void Draw(Entity shooter, IPlayer? dualCallBy) => shooter.World.PlaySoundAt(DrawSound, shooter, dualCallBy, false, 8);

    public static void Release(Entity shooter) => shooter.World.PlaySoundAt(ReleaseSound, shooter, null, false, 12);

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
