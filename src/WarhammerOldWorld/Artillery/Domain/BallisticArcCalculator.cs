namespace WarhammerOldWorld.Artillery.Domain;

/// <summary>Два кути піднесення в градусах, що влучають у ту саму точку: настильний і навісний.</summary>
public sealed record FiringSolution(double LowAngle, double HighAngle);

/// <summary>Балістика без опору повітря. Відстані в блоках, кути в градусах.</summary>
public static class BallisticArcCalculator
{
    public const double Gravity = 9.81;

    /// <summary>Дальність на рівній землі.</summary>
    public static double Range(double velocity, double angle)
        => velocity * velocity * Math.Sin(2 * ToRadians(angle)) / Gravity;

    /// <summary>Висота ядра відносно гармати на заданій горизонтальній відстані.</summary>
    public static double HeightAt(double velocity, double angle, double distance)
    {
        double radians = ToRadians(angle);
        double time = distance / (velocity * Math.Cos(radians));
        return velocity * Math.Sin(radians) * time - Gravity * time * time / 2;
    }

    /// <summary>null, якщо швидкості не вистачає, щоб дістати до цілі.</summary>
    public static FiringSolution? Solve(double velocity, double distance, double height)
    {
        if (velocity <= 0 || distance <= 0) return null;

        double v2 = velocity * velocity;
        double discriminant = v2 * v2 - Gravity * (Gravity * distance * distance + 2 * height * v2);
        if (discriminant < 0) return null;

        double root = Math.Sqrt(discriminant);
        return new FiringSolution(
            ToDegrees(Math.Atan2(v2 - root, Gravity * distance)),
            ToDegrees(Math.Atan2(v2 + root, Gravity * distance)));
    }

    /// <summary>Кут наведення конкретної гармати або null, якщо ціль поза її можливостями.</summary>
    public static double? Aim(ArtilleryPieceSpec piece, double distance, double height)
    {
        return WantedAngle(piece, distance, height) is { } angle && angle >= piece.MinElevation && angle <= piece.MaxElevation ? angle : null;
    }

    /// <summary>Кут, що влучив би в ціль, навіть якщо лафет стільки не піднімає. null, якщо не вистачає швидкості.</summary>
    public static double? WantedAngle(ArtilleryPieceSpec piece, double distance, double height)
        => Solve(piece.MuzzleVelocity, distance, height) is { } solution
            ? piece.FiresHighArc ? solution.HighAngle : solution.LowAngle
            : null;

    private static double ToRadians(double degrees) => degrees * Math.PI / 180;

    private static double ToDegrees(double radians) => radians * 180 / Math.PI;
}
