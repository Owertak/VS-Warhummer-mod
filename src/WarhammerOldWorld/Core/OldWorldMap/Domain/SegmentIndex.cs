namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Відрізок ламаної та положення вздовж неї в блоках.</summary>
public readonly record struct Segment<T>(double X0, double Z0, double X1, double Z1, double Start, double Length, T Owner);

/// <summary>Найближчий відрізок: відстань, зсув уздовж ламаної та власник.</summary>
public readonly record struct SegmentHit<T>(double Distance, double Along, T Owner);

/// <summary>Сітка відрізків: колонка чанка питає лише про сусідні річки й дороги, а не про всі на карті.</summary>
public sealed class SegmentIndex<T>(double reach)
{
    private const int Cell = 64;
    private readonly Dictionary<(int, int), List<Segment<T>>> cells = [];

    /// <summary>Далі за цю відстань відрізки не шукаються.</summary>
    public double Reach => reach;

    public void AddLine(IReadOnlyList<(double X, double Z)> line, T owner)
    {
        double along = 0;
        for (int i = 1; i < line.Count; i++)
        {
            (double x0, double z0) = line[i - 1];
            (double x1, double z1) = line[i];
            double length = Math.Sqrt((x1 - x0) * (x1 - x0) + (z1 - z0) * (z1 - z0));
            if (length <= 0) continue;
            Add(new Segment<T>(x0, z0, x1, z1, along, length, owner));
            along += length;
        }
    }

    /// <summary>Чи є поблизу точки хоч один відрізок.</summary>
    public bool HasNear(double x, double z) => cells.ContainsKey(CellOf(x, z));

    /// <param name="offset">Поправка до відстані, наприклад мінус половина ширини річки.</param>
    public SegmentHit<T>? Nearest(double x, double z, Func<T, double>? offset = null)
    {
        if (!cells.TryGetValue(CellOf(x, z), out List<Segment<T>>? near)) return null;
        SegmentHit<T>? best = null;
        double bestScore = double.MaxValue;
        foreach (Segment<T> s in near)
        {
            double dx = s.X1 - s.X0, dz = s.Z1 - s.Z0;
            double t = Math.Clamp(((x - s.X0) * dx + (z - s.Z0) * dz) / (s.Length * s.Length), 0, 1);
            double ex = x - s.X0 - dx * t, ez = z - s.Z0 - dz * t, distance = Math.Sqrt(ex * ex + ez * ez);
            double score = distance + (offset?.Invoke(s.Owner) ?? 0);
            if (distance > reach || score >= bestScore) continue;
            (bestScore, best) = (score, new SegmentHit<T>(distance, s.Start + s.Length * t, s.Owner));
        }

        return best;
    }

    private static (int, int) CellOf(double x, double z) => ((int)Math.Floor(x / Cell), (int)Math.Floor(z / Cell));

    private void Add(Segment<T> s)
    {
        (int minX, int minZ) = CellOf(Math.Min(s.X0, s.X1) - reach, Math.Min(s.Z0, s.Z1) - reach);
        (int maxX, int maxZ) = CellOf(Math.Max(s.X0, s.X1) + reach, Math.Max(s.Z0, s.Z1) + reach);
        for (int cx = minX; cx <= maxX; cx++)
        {
            for (int cz = minZ; cz <= maxZ; cz++)
            {
                if (!cells.TryGetValue((cx, cz), out List<Segment<T>>? list)) cells[(cx, cz)] = list = [];
                list.Add(s);
            }
        }
    }
}
