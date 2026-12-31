namespace WarhammerOldWorld.Core.Domain.Map;

public static class Compass
{
    /// <summary>Напрям за зміщенням до цілі. Ближче одного блока вважається «тут».</summary>
    public static CompassDirection FromOffset(double dx, double dz)
    {
        if (dx * dx + dz * dz < 1) return CompassDirection.Here;

        // Кут за годинниковою стрілкою від півночі (-Z), поділений на 8 секторів по 45°.
        double degrees = Math.Atan2(dx, -dz) * 180 / Math.PI;
        int sector = ((int)Math.Round(degrees / 45) + 8) % 8;
        return CompassDirection.North + sector;
    }
}
