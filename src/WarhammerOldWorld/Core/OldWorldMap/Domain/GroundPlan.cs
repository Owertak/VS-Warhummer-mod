namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

public enum GroundShape
{
    Disc,
    Ring,
    Rect,
    Line,
    Polygon,

    /// <summary>Усе ліворуч від променя з першої точки в другу.</summary>
    Beyond
}

public enum GroundMode
{
    Set,
    Raise,
    Lower
}

/// <summary>
/// Одна зміна ґрунту під поселенням: скеля, кратер, тераса, канал, острів. Координати в блоках від центру поселення.
/// </summary>
/// <param name="Height">Висота над рівнем міста, а з <paramref name="Sea"/> над рівнем моря.</param>
/// <param name="Slope">На скільки блоків розтягнуто схил за межею фігури. Нуль дає прямовисну стіну.</param>
/// <param name="Rough">Наскільки нерівний край, у блоках.</param>
public sealed record GroundOp(
    GroundShape Shape, GroundMode Mode, double Height, double Slope = 0, double[]? At = null, double Radius = 0, double[]? Half = null,
    IReadOnlyList<double[]>? Points = null, double Width = 0, double Rough = 0, bool Sea = false)
{
    public double Apply(double x, double z, double height, double baseHeight)
    {
        double outside = DistanceOutside(x, z);
        if (Rough > 0) outside += Noise.Fbm(x / 14, z / 14, 8101, 3) * Rough * 1.6;
        double weight = outside <= 0 ? 1 : Slope > 0 ? 1 - Noise.Smooth(0, Slope, outside) : 0;
        if (weight <= 0) return height;

        double target = Noise.Lerp(height, Sea ? Height : baseHeight + Height, weight);
        return Mode switch
        {
            GroundMode.Raise => Math.Max(height, target),
            GroundMode.Lower => Math.Min(height, target),
            _ => target
        };
    }

    /// <summary>Відстань за межу фігури. Усередині нуль або менше.</summary>
    public double DistanceOutside(double x, double z)
    {
        double cx = At?[0] ?? 0, cz = At?[1] ?? 0;
        switch (Shape)
        {
            case GroundShape.Disc:
                return Length(x - cx, z - cz) - Radius;
            case GroundShape.Ring:
                return Math.Abs(Length(x - cx, z - cz) - Radius) - Width / 2;
            case GroundShape.Rect:
                double ox = Math.Abs(x - cx) - Half![0], oz = Math.Abs(z - cz) - Half[1];
                return Math.Min(Math.Max(ox, oz), 0) + Length(Math.Max(ox, 0), Math.Max(oz, 0));
            case GroundShape.Line:
                return Geometry.DistanceToLine(Points!, x, z) - Width / 2;
            case GroundShape.Polygon:
                double edge = Geometry.DistanceToLine([.. Points!, Points![0]], x, z);
                return Geometry.Contains(Points, x, z) ? -edge : edge;
            default:
                double[] a = Points![0], b = Points[1];
                double dx = b[0] - a[0], dz = b[1] - a[1];
                return -((z - a[1]) * -dx + (x - a[0]) * dz) / Length(dx, dz);
        }
    }

    private static double Length(double x, double z) => Math.Sqrt(x * x + z * z);
}

/// <summary>Ґрунт поселення: рівний майданчик, що плавно сходить у природний рельєф, і зміни поверх нього.</summary>
/// <param name="BaseHeight">Висота майданчика над рівнем моря.</param>
/// <param name="Skirt">Ширина плавного переходу за межею радіуса.</param>
public sealed record SettlementGround(string Id, int X, int Z, double Radius, double BaseHeight, double Skirt, IReadOnlyList<GroundOp> Ops)
{
    public double Reach => Radius + Skirt;

    /// <summary>Частка міського ґрунту в точці: 1 у місті, 0 за околицею.</summary>
    public double WeightAt(double x, double z)
        => 1 - Noise.Smooth(Radius, Reach, Math.Sqrt((x - X) * (x - X) + (z - Z) * (z - Z)));

    /// <summary>Перший крок: природний рельєф вирівняно під майданчик.</summary>
    public double Level(double x, double z, double height) => Noise.Lerp(height, BaseHeight, WeightAt(x, z));

    /// <summary>Другий крок, після річок: скелі, тераси, канали й рови самого міста.</summary>
    public double Shape(double x, double z, double height)
    {
        double weight = WeightAt(x, z);
        if (weight <= 0 || Ops.Count == 0) return height;
        double shaped = height;
        foreach (GroundOp op in Ops) shaped = op.Apply(x - X, z - Z, shaped, BaseHeight);
        return Noise.Lerp(height, shaped, weight);
    }
}

/// <summary>Дрібна плоска геометрія для міст і доріг.</summary>
public static class Geometry
{
    public static double DistanceToLine(IReadOnlyList<double[]> points, double x, double z)
    {
        double best = double.MaxValue;
        for (int i = 1; i < points.Count; i++)
        {
            double dx = points[i][0] - points[i - 1][0], dz = points[i][1] - points[i - 1][1];
            double lengthSquared = dx * dx + dz * dz;
            double t = lengthSquared <= 0 ? 0 : Math.Clamp(((x - points[i - 1][0]) * dx + (z - points[i - 1][1]) * dz) / lengthSquared, 0, 1);
            double ex = x - points[i - 1][0] - dx * t, ez = z - points[i - 1][1] - dz * t;
            best = Math.Min(best, ex * ex + ez * ez);
        }

        return Math.Sqrt(best);
    }

    public static bool Contains(IReadOnlyList<double[]> polygon, double x, double z)
    {
        bool inside = false;
        for (int i = 0, j = polygon.Count - 1; i < polygon.Count; j = i++)
        {
            double[] a = polygon[i], b = polygon[j];
            if (a[1] > z != b[1] > z && x < (b[0] - a[0]) * (z - a[1]) / (b[1] - a[1]) + a[0]) inside = !inside;
        }

        return inside;
    }
}
