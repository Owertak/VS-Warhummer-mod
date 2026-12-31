using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Artillery.Domain;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Items;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Artillery.Items;

/// <summary>
/// Ядро, бомба, ракета або граната. Політ рахує <see cref="ShotFlight"/>, бо фізика гри гальмує снаряди
/// і приціл за таблицею не збігався б із влучанням. Блоків не руйнує: чужі будинки мають вціліти.
/// </summary>
public sealed class EntityArtilleryShot : Entity
{
    private const float HitMargin = 0.2f;
    private const float MaxSeconds = 12;
    private const int DamageTier = 5;

    private readonly HashSet<long> alreadyHit = [];
    private ShotFlight flight;
    private float age;
    private bool launched;

    public Entity? FiredBy { get; private set; }
    public float Damage { get; private set; }
    public float BlastRadius { get; private set; }
    public int Pierce { get; private set; } = 1;

    public override bool IsInteractable => false;
    public override bool ApplyGravity => false;

    // Після перезапуску сервера снаряд не знав би ні швидкості, ні стрільця.
    public override bool StoreWithChunk => false;

    /// <param name="velocity">Блоків за секунду.</param>
    public static void Launch(string code, Entity? firedBy, Vec3d from, Vec3d velocity, IWorldAccessor world, float damage, float blastRadius, int pierce = 1)
    {
        var shot = (EntityArtilleryShot)world.ClassRegistry.CreateEntity(world.GetEntityType(new AssetLocation("wholdworld", code)));
        shot.FiredBy = firedBy;
        shot.Damage = damage;
        shot.BlastRadius = blastRadius;
        shot.Pierce = pierce;
        shot.flight = new ShotFlight((from.X, from.Y, from.Z), (velocity.X, velocity.Y, velocity.Z));
        shot.launched = true;
        shot.Pos.SetPosWithDimension(from);
        shot.FaceVelocity();
        shot.World = world;
        world.SpawnPriorityEntity(shot);
    }

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server || !Alive) return;
        age += dt;
        if (!launched || age > MaxSeconds)
        {
            Die(EnumDespawnReason.Expire);
            return;
        }

        Vec3d from = Pos.XYZ;
        flight = flight.Advance(dt);
        var to = new Vec3d(flight.Position.X, flight.Position.Y, flight.Position.Z);
        double wall = WallFraction(from, to);

        foreach ((Entity target, double fraction) in ProjectileSweep.Targets(World, from, to, HitMargin, CanHit))
        {
            if (fraction > wall) break;
            alreadyHit.Add(target.EntityId);
            Hurt(target, Damage);
            if (BlastRadius <= 0 && alreadyHit.Count < Pierce) continue;
            Finish(from + (to - from) * fraction);
            return;
        }

        if (wall <= 1)
        {
            // Трохи не доходимо до стіни, щоб вибух не опинився всередині блока.
            Finish(from + (to - from) * Math.Max(0, wall - 0.02));
            return;
        }

        Pos.SetPos(to);
        FaceVelocity();
        ArtilleryEffects.Trail(World, to, BlastRadius > 0);
    }

    private void FaceVelocity()
    {
        (double x, double y, double z) = flight.Velocity;
        Pos.Yaw = (float)Math.Atan2(x, z);
        Pos.Roll = (float)Math.Atan2(y, Math.Sqrt(x * x + z * z));
    }

    private bool CanHit(Entity target)
        => target.EntityId != EntityId && target.EntityId != FiredBy?.EntityId && !alreadyHit.Contains(target.EntityId) && MayHurt(target);

    private bool MayHurt(Entity target) => FiredBy is null ? target is EntityAgent { Alive: true } : MeleeTargets.MayAttack(FiredBy, target);

    /// <returns>Частка шляху до блока або число, більше за 1, якщо шлях вільний.</returns>
    private double WallFraction(Vec3d from, Vec3d to)
    {
        BlockSelection? block = null;
        EntitySelection? entity = null;
        World.RayTraceForSelection(from, to, ref block, ref entity, null, _ => false);
        double length = from.DistanceTo(to);
        return block is null || length <= 0 ? double.MaxValue : Math.Min(1, from.DistanceTo(block.FullPosition) / length);
    }

    private void Finish(Vec3d at)
    {
        if (BlastRadius > 0) Explode(at);
        else ArtilleryEffects.Dust(World, at);
        Die();
    }

    private void Explode(Vec3d at)
    {
        foreach (Entity target in World.GetEntitiesAround(at, BlastRadius + 1, BlastRadius + 1, e => !alreadyHit.Contains(e.EntityId) && MayHurt(e)))
        {
            Vec3d body = target.Pos.XYZ.Add(0, target.CollisionBox.Y2 / 2, 0);
            float damage = BlastDamage.At(Damage, BlastRadius, at.DistanceTo(body));
            if (damage > 0 && WallFraction(at, body) > 1) Hurt(target, damage);
        }

        ArtilleryEffects.Explosion(World, at, BlastRadius);
    }

    private void Hurt(Entity target, float damage)
        => target.ReceiveDamage(
            new DamageSource
            {
                Source = FiredBy is EntityPlayer ? EnumDamageSource.Player : EnumDamageSource.Entity,
                SourceEntity = this,
                CauseEntity = FiredBy,
                Type = BlastRadius > 0 ? EnumDamageType.PiercingAttack : EnumDamageType.BluntAttack,
                DamageTier = DamageTier,
                IgnoreInvFrames = true // залп і картеч влучають майже одночасно
            },
            CreatureProfile.ApplyDefense(damage, WarhammerDamageType.Blackpowder, target));
}
