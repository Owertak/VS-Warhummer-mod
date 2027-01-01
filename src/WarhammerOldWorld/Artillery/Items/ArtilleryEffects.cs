using Vintagestory.API.Common;
using Vintagestory.API.MathTools;

namespace WarhammerOldWorld.Artillery.Items;

/// <summary>Частинки та звуки артилерії. Викликаються на сервері, тому їх бачать усі поруч.</summary>
internal static class ArtilleryEffects
{
    private static readonly AssetLocation SmallBlast = new("game:sounds/effect/smallexplosion");
    private static readonly AssetLocation MediumBlast = new("game:sounds/effect/mediumexplosion");
    private static readonly AssetLocation WorkSound = new("game:sounds/effect/latch");
    private static readonly AssetLocation FuseSound = new("game:sounds/torch-ignite");

    public static void Muzzle(IWorldAccessor world, Vec3d muzzle, Vec3d direction, bool big)
    {
        world.PlaySoundAt(big ? MediumBlast : SmallBlast, muzzle.X, muzzle.Y, muzzle.Z, null, big ? 0.9f : 1.3f, 128, 1);
        Boom(world, muzzle, big ? 1 : 0.6);
        Vec3f push = direction.ToVec3f();
        world.SpawnParticles(Fire(muzzle, push.Clone().Mul(6), 1.2f, big ? 40 : 14));
        world.SpawnParticles(Smoke(muzzle, push.Clone().Mul(4), 0.8f, big ? 60 : 18, 4));
    }

    public static void Explosion(IWorldAccessor world, Vec3d at, float radius)
    {
        world.PlaySoundAt(radius >= 4 ? MediumBlast : SmallBlast, at.X, at.Y, at.Z, null, true, 128);
        Boom(world, at, Math.Min(1.3, 0.5 + radius * 0.12));
        world.SpawnParticles(Fire(at, new Vec3f(0, 1, 0), radius * 1.6f, (int)(radius * 16)));
        world.SpawnParticles(Smoke(at, new Vec3f(0, 1, 0), radius * 0.5f, (int)(radius * 12), 3));
    }

    public static void Trail(IWorldAccessor world, Vec3d at, bool burning)
        => world.SpawnParticles(Smoke(at, new Vec3f(), 0.1f, burning ? 3 : 1, burning ? 1.6f : 0.5f));

    public static void Dust(IWorldAccessor world, Vec3d at) => world.SpawnParticles(Smoke(at, new Vec3f(0, 1.2f, 0), 0.8f, 14, 1.5f));

    public static void Work(IWorldAccessor world, Vec3d at) => world.PlaySoundAt(WorkSound, at.X, at.Y, at.Z, null, true, 16);

    public static void Fuse(IWorldAccessor world, Vec3d at) => world.PlaySoundAt(FuseSound, at.X, at.Y, at.Z, null, true, 24);

    // Звук гри обривається на 128 блоках. Далекий гуркіт окремо, бо за пагорбом постріл глухий і запізнюється.
    private static void Boom(IWorldAccessor world, Vec3d at, double power)
        => world.Api.ModLoader.GetModSystem<Core.WarhammerCoreModSystem>()?.Soundscape?.CannonShot(at, power);

    private static SimpleParticleProperties Fire(Vec3d at, Vec3f push, float spread, int quantity) => new(
        quantity, quantity * 1.3f, ColorUtil.ToRgba(255, 255, 180, 90),
        at.AddCopy(-0.1, -0.1, -0.1), at.AddCopy(0.1, 0.1, 0.1),
        push.Clone().Add(-spread, -spread, -spread), push.Clone().Add(spread, spread, spread),
        0.25f, 0, 0.4f, 1.1f, EnumParticleModel.Quad)
    {
        VertexFlags = 255
    };

    private static SimpleParticleProperties Smoke(Vec3d at, Vec3f push, float spread, int quantity, float seconds) => new(
        quantity, quantity * 1.3f, ColorUtil.ToRgba(130, 200, 197, 190),
        at.AddCopy(-0.15, -0.1, -0.15), at.AddCopy(0.15, 0.2, 0.15),
        push.Clone().Mul(0.2f).Add(-spread, -0.1f, -spread), push.Clone().Add(spread, spread, spread),
        seconds, -0.02f, 0.7f, 2f, EnumParticleModel.Quad)
    {
        OpacityEvolve = EvolvingNatFloat.create(EnumTransformFunction.QUADRATIC, -14),
        SizeEvolve = EvolvingNatFloat.create(EnumTransformFunction.LINEAR, 2f),
        WindAffected = true,
        WindAffectednes = 0.6f
    };
}
