namespace WarhammerOldWorld.Core.Domain.Combat;

/// <summary>Де відрізок польоту вперше торкається прямокутного хітбокса.</summary>
/// <remarks>
/// Куля за один такт сервера пролітає кілька блоків, а стандартна перевірка гри дивиться лише навколо
/// кінцевої точки. Через це куля проходила б крізь ціль, що стоїть між двома точками.
/// </remarks>
public static class SegmentHit
{
    /// <returns>Частка шляху від 0 до 1 або null, якщо відрізок проходить повз.</returns>
    public static double? Fraction(
        (double X, double Y, double Z) from, (double X, double Y, double Z) to,
        (double X, double Y, double Z) min, (double X, double Y, double Z) max)
    {
        double enter = 0, leave = 1;
        return Clip(from.X, to.X - from.X, min.X, max.X, ref enter, ref leave)
            && Clip(from.Y, to.Y - from.Y, min.Y, max.Y, ref enter, ref leave)
            && Clip(from.Z, to.Z - from.Z, min.Z, max.Z, ref enter, ref leave)
            ? enter
            : null;
    }

    private static bool Clip(double start, double delta, double min, double max, ref double enter, ref double leave)
    {
        if (Math.Abs(delta) < 1e-9) return start >= min && start <= max;
        double a = (min - start) / delta, b = (max - start) / delta;
        enter = Math.Max(enter, Math.Min(a, b));
        leave = Math.Min(leave, Math.Max(a, b));
        return enter <= leave;
    }
}
