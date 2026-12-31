using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Core.Domain.Combat;

namespace WarhammerOldWorld.Core.Systems;

/// <summary>Шукає цілі на всьому шляху снаряда за такт, а не лише біля кінцевої точки.</summary>
public static class ProjectileSweep
{
    private const double SearchMargin = 3;

    /// <returns>Цілі від найближчої до найдальшої; Fraction це частка шляху від 0 до 1.</returns>
    public static IEnumerable<(Entity Target, double Fraction)> Targets(
        IWorldAccessor world, Vec3d from, Vec3d to, float hitMargin, ActionConsumable<Entity> matches)
    {
        Vec3d middle = (from + to) * 0.5;
        float radius = (float)(from.DistanceTo(to) / 2 + SearchMargin);
        var hits = new List<(Entity Target, double Fraction)>();
        foreach (Entity entity in world.GetEntitiesAround(middle, radius, radius, matches))
        {
            Cuboidd box = entity.CollisionBox.ToDouble().Translate(entity.Pos.X, entity.Pos.Y, entity.Pos.Z).GrowBy(hitMargin, hitMargin, hitMargin);
            if (SegmentHit.Fraction((from.X, from.Y, from.Z), (to.X, to.Y, to.Z), (box.X1, box.Y1, box.Z1), (box.X2, box.Y2, box.Z2)) is { } fraction)
            {
                hits.Add((entity, fraction));
            }
        }

        return hits.OrderBy(hit => hit.Fraction);
    }
}
