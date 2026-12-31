namespace WarhammerOldWorld.Core.Domain.Combat;

/// <param name="Seconds">Скільки ціль ледве переставляє ноги.</param>
/// <param name="ShieldDamage">Втрата міцності піднятого щита.</param>
public readonly record struct StaggerResult(float Seconds, int ShieldDamage)
{
    public static readonly StaggerResult None = default;
}

/// <summary>Збивання стійки важким ударом.</summary>
public static class StaggerCalculator
{
    public const float MaxSeconds = 2;
    private const float SecondsPerDamage = 0.4f;
    private const float ShieldDamagePerDamage = 5;

    public static StaggerResult Compute(float damage, float staggerBonus, bool targetBlocking)
    {
        if (damage <= 0 || staggerBonus <= 0) return StaggerResult.None;
        return new StaggerResult(
            Math.Min(MaxSeconds, damage * SecondsPerDamage * staggerBonus),
            targetBlocking ? (int)MathF.Ceiling(damage * ShieldDamagePerDamage * staggerBonus) : 0);
    }
}

/// <summary>Таранний удар вершника списом.</summary>
public static class MountedCharge
{
    /// <summary>Додаткова шкода понад звичайний удар.</summary>
    public static float Bonus(float damage, float multiplier, bool mounted)
        => mounted && multiplier > 1 ? Math.Max(0, damage) * (multiplier - 1) : 0;
}

/// <summary>Дуга 120 градусів перед бійцем, у яку потрапляє розмах дворучного меча.</summary>
public static class SweepArc
{
    private const double MinCosine = 0.5;

    /// <summary>Напрям погляду на площині: у грі поворот 0 дивиться на південь (+Z), а чверть оберту на схід (+X).</summary>
    public static (double X, double Z) Facing(double yaw) => (Math.Sin(yaw), Math.Cos(yaw));

    /// <param name="facingX">Напрям погляду по X; довжина вектора не важлива.</param>
    /// <param name="dx">Зміщення цілі від бійця по X.</param>
    public static bool Contains(double facingX, double facingZ, double dx, double dz, double radius)
    {
        double distance = Math.Sqrt(dx * dx + dz * dz), facing = Math.Sqrt(facingX * facingX + facingZ * facingZ);
        if (distance > radius || distance <= 0 || facing <= 0) return false;
        return (dx * facingX + dz * facingZ) / (distance * facing) >= MinCosine;
    }
}
