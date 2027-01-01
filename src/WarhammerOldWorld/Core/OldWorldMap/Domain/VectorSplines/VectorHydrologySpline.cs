using WarhammerOldWorld.Core.Domain.Map;

namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Русло в блоках: згладжена вісь від витоку до гирла.</summary>
public sealed record RiverCourse(AtlasRiver River, IReadOnlyList<(double X, double Z)> Line)
{
    /// <summary>Найближча до точки вершина осі.</summary>
    public (double X, double Z) NearestTo((double X, double Z) point)
        => Line.MinBy(p => (p.X - point.X) * (p.X - point.X) + (p.Z - point.Z) * (p.Z - point.Z));
}

/// <summary>
/// Річки, фіорди й фарватери як плавні криві. Растр карти дає лише долину, а саме русло рахується
/// у векторі, тому береги рівні й річка всюди судноплавна.
/// </summary>
public sealed class VectorHydrologySpline
{
    /// <summary>Скільки блоків в обидва боки від причалу русло пряме.</summary>
    public const double FlagshipQuay = 290, Quay = 210;

    private const int StepsPerSpan = 14;
    private const double Reach = 170;
    private const double MeanderAmplitude = 14;
    private readonly SegmentIndex<RiverCourse> index = new(Reach);
    private readonly (double X, double Z)[] ports;

    public VectorHydrologySpline(OldWorldAtlas atlas, MapProjection projection)
    {
        Dictionary<string, RiverCourse> courses = [];
        foreach (AtlasRiver river in atlas.Rivers) Trace(river);
        Courses = [.. atlas.Rivers.Select(r => courses[r.Id])];

        RiverCourse Trace(AtlasRiver river)
        {
            if (courses.TryGetValue(river.Id, out RiverCourse? known)) return known;
            // На малій карті набережна довша за крок точок русла: зайві точки біля причалу зав'язали б його вузлом.
            AtlasCity[] visited = [.. river.Points.Where(p => p.City is not null).Select(p => atlas.FindCity(p.City!)!)];
            List<(double X, double Z)> points = [.. river.Points.Where(p => p.City is not null || visited.All(c => IsPastQuay(p, c)))
                .SelectMany(p => Resolve(p, atlas, projection))];
            if (river.Into is { } into)
            {
                // Притока впадає рівно в русло, а рукав дельти рівно з нього виходить, хоч би як змістився причал.
                int end = river.Kind == WaterwayKind.Delta ? 0 : points.Count - 1;
                points[end] = Trace(atlas.Rivers.First(r => r.Id == into)).NearestTo(points[end]);
            }

            return courses[river.Id] = new RiverCourse(river, Smooth(points));
        }

        bool IsPastQuay(AtlasPoint point, AtlasCity city)
        {
            (double px, double pz) = projection.ToBlocks(point.U, point.V);
            (double cx, double cz) = PortOf(city, projection);
            return Math.Sqrt((px - cx) * (px - cx) + (pz - cz) * (pz - cz)) > QuayOf(city) * 1.6;
        }

        foreach (RiverCourse course in Courses) index.AddLine(course.Line, course);
        ports = [.. atlas.Cities.Where(c => c.PortSide is not null).Select(c => PortOf(c, projection))];
    }

    public IReadOnlyList<RiverCourse> Courses { get; }

    /// <summary>Точка на осі річки навпроти причалу міста.</summary>
    public static (double X, double Z) PortOf(AtlasCity city, MapProjection projection)
    {
        (int x, int z) = projection.CenterOf(city);
        (int dx, int dz) = Direction(city.PortSide ?? CompassDirection.Here);
        return (x + dx * city.PortOffset, z + dz * city.PortOffset);
    }

    public static (int X, int Z) Direction(CompassDirection side) => side switch
    {
        CompassDirection.North => (0, -1),
        CompassDirection.South => (0, 1),
        CompassDirection.East => (1, 0),
        CompassDirection.West => (-1, 0),
        _ => (0, 0)
    };

    /// <summary>Найближче русло. Distance від'ємна у воді й дорівнює нулю на урізі.</summary>
    public (double Distance, RiverCourse Course)? NearestBank(double x, double z)
    {
        // Клітинки індексу ширші за берег і закрути разом, тому далека точка відпадає без зайвої роботи.
        if (!index.HasNear(x, z)) return null;

        // Легкі закрути: зсуваємо точку запиту, а не криву. Біля причалів русло лишається рівним.
        double port = ports.Length == 0 ? double.MaxValue : ports.Min(p => (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z));
        double bend = MeanderAmplitude * Noise.Smooth(260, 420, Math.Sqrt(port));
        double wx = bend * Noise.Perlin(x / 170, z / 170, 7001), wz = bend * Noise.Perlin(x / 170, z / 170, 7002);
        return index.Nearest(x + wx, z + wz, c => -c.River.Width / 2) is { } hit ? (hit.Distance - hit.Owner.River.Width / 2, hit.Owner) : null;
    }

    public bool IsRiver(double x, double z) => NearestBank(x, z) is { Distance: < 0 };

    /// <summary>Врізає русло в рельєф: рівне дно, стрімкий підводний край і пологий берег.</summary>
    public double Carve(double x, double z, double height)
    {
        if (NearestBank(x, z) is not { } bank) return height;
        if (bank.Distance >= 0)
        {
            double shore = Math.Min(height, 1 + 0.35 * bank.Distance + 0.012 * bank.Distance * bank.Distance);
            return bank.Course.River.Kind == WaterwayKind.Fjord ? Math.Max(shore, FjordCliff(x, z, bank.Distance, height)) : shore;
        }

        double fromAxis = 1 + bank.Distance / (bank.Course.River.Width / 2);
        double bed = -bank.Course.River.Depth * (1 - Math.Pow(fromAxis, 4));
        return Math.Min(height, Math.Min(bed, -1));
    }

    /// <summary>
    /// Стіна фіорду. Піксель растру великої карти ширший за весь фіорд, тож урвища над вузькою водою домальовує вектор.
    /// Біля портів і відкритого моря берег лишається низьким.
    /// </summary>
    private double FjordCliff(double x, double z, double distance, double height)
    {
        double port = ports.Length == 0 ? double.MaxValue : Math.Sqrt(ports.Min(p => (p.X - x) * (p.X - x) + (p.Z - z) * (p.Z - z)));
        double wall = Noise.Smooth(5, 30, distance + Noise.Perlin(x / 9, z / 9, 7012) * 5) * Noise.Smooth(142, 90, distance);
        return (40 + 10 * Noise.Perlin(x / 60, z / 60, 7011)) * wall * Noise.Smooth(900, 1300, port) * Noise.Smooth(0.2, 3, height);
    }

    /// <summary>Крива Катмулла-Рома. Та сама формула, що catmull_rom у tools/generate_oldworld_maps.py.</summary>
    public static IReadOnlyList<(double X, double Z)> Smooth(IReadOnlyList<(double X, double Z)> points)
    {
        List<(double, double)> line = [];
        for (int i = 0; i < points.Count - 1; i++)
        {
            (double X, double Z) a = points[Math.Max(i - 1, 0)], b = points[i], c = points[i + 1], d = points[Math.Min(i + 2, points.Count - 1)];
            for (int s = 0; s < StepsPerSpan; s++)
            {
                double t = (double)s / StepsPerSpan;
                line.Add((Spline(a.X, b.X, c.X, d.X, t), Spline(a.Z, b.Z, c.Z, d.Z, t)));
            }
        }

        line.Add(points[^1]);
        return line;
    }

    private static double Spline(double a, double b, double c, double d, double t)
        => 0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);

    private static double QuayOf(AtlasCity city) => city.Flagship ? FlagshipQuay : Quay;

    // Повз причал русло йде трьома точками на одній прямій, щоб набережна була рівною.
    private static IEnumerable<(double X, double Z)> Resolve(AtlasPoint point, OldWorldAtlas atlas, MapProjection projection)
    {
        if (point.City is null) return [projection.ToBlocks(point.U, point.V)];
        AtlasCity city = atlas.FindCity(point.City)!;
        AtlasRiver river = atlas.Rivers.First(r => r.Points.Contains(point));
        (double x, double z) = PortOf(city, projection);
        int at = river.Points.ToList().IndexOf(point);
        AtlasPoint from = river.Points[Math.Max(at - 1, 0)], to = river.Points[Math.Min(at + 1, river.Points.Count - 1)];
        ((double fromX, double fromZ), (double toX, double toZ)) = (Anchor(from), Anchor(to));
        (int dx, int dz) = Direction(city.PortSide!.Value);
        // Уздовж причалу: напрям, перпендикулярний до сторони порту, у бік течії.
        double sign = (toX - fromX) * -dz + (toZ - fromZ) * dx < 0 ? -1 : 1;
        double run = QuayOf(city);
        (double ax, double az) = (-dz * sign * run, dx * sign * run);
        (double, double)[] line = [(x - ax, z - az), (x, z), (x + ax, z + az)];
        return at == 0 ? line[1..] : at == river.Points.Count - 1 ? line[..2] : line;

        (double, double) Anchor(AtlasPoint p)
            => p.City is null ? projection.ToBlocks(p.U, p.V) : PortOf(atlas.FindCity(p.City)!, projection);
    }
}
