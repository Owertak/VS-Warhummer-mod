namespace WarhammerOldWorld.Core.Audio.Domain;

/// <summary>Як чути постріл гармати на відстані.</summary>
/// <param name="Crack">Гучність різкого удару.</param>
/// <param name="Rumble">Гучність далекого гуркоту.</param>
/// <param name="Delay">Секунд, поки звук долетить.</param>
/// <param name="LowPass">1 повний звук, менше: глухіший.</param>
public readonly record struct CannonMix(double Crack, double Rumble, double Delay, double LowPass)
{
    public bool IsSilent => Crack < 0.02 && Rumble < 0.02;
}

/// <summary>Поблизу гармата б'є по вухах, за пагорбом лише гуркоче, а спалах видно раніше, ніж чути.</summary>
public static class CannonAcoustics
{
    public const double CrackRange = 120, FarRange = 400, SpeedOfSound = 343;

    /// <param name="power">1 польова гармата, більше: мортира чи вибух.</param>
    public static CannonMix Mix(double distance, double power = 1)
    {
        double reach = Math.Clamp(power, 0.5, 1.5), d = Math.Max(0, distance) / reach;
        double crack = Math.Pow(Math.Clamp(1 - d / CrackRange, 0, 1), 1.4);
        double rumble = Smooth(30, 130, d) * (1 - Smooth(250, FarRange, d) * 0.85) * (d < FarRange ? 1 : 0);
        return new CannonMix(crack, rumble, Math.Max(0, distance) / SpeedOfSound, Math.Clamp(1 - d / FarRange * 0.9, 0.1, 1));
    }

    private static double Smooth(double from, double to, double value)
    {
        double t = Math.Clamp((value - from) / (to - from), 0, 1);
        return t * t * (3 - 2 * t);
    }
}
