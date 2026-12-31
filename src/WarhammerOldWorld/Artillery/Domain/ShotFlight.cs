namespace WarhammerOldWorld.Artillery.Domain;

/// <summary>
/// Політ ядра. Формула точна, а не покрокове наближення: снаряд летить тією самою дугою, яку порахував
/// <see cref="BallisticArcCalculator"/>, хоч би як часто працював сервер.
/// </summary>
/// <param name="Velocity">Блоків за секунду.</param>
public readonly record struct ShotFlight((double X, double Y, double Z) Position, (double X, double Y, double Z) Velocity)
{
    public ShotFlight Advance(double seconds) => new(
        (Position.X + Velocity.X * seconds,
            Position.Y + Velocity.Y * seconds - BallisticArcCalculator.Gravity * seconds * seconds / 2,
            Position.Z + Velocity.Z * seconds),
        (Velocity.X, Velocity.Y - BallisticArcCalculator.Gravity * seconds, Velocity.Z));
}

public static class BlastDamage
{
    /// <summary>Шкода спадає від центру до краю рівномірно.</summary>
    public static float At(float damage, float radius, double distance)
        => radius <= 0 || distance >= radius ? 0 : (float)(damage * (1 - Math.Max(0, distance) / radius));
}
