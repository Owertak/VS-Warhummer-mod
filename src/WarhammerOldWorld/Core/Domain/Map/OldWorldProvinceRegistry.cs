using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Domain.Map;

/// <summary>
/// Детермінована макро-карта Старого Світу. Усі координати відносні до центру (спавну світу).
/// Місця й межі походять з атласу, цей клас лише відповідає на питання «чия це земля» і «що поруч».
/// </summary>
public sealed class OldWorldProvinceRegistry
{
    /// <summary>Радіус Старого Світу в блоках при масштабі 1.0.</summary>
    public const double BaseRadius = 8000;

    /// <summary>Нижче цієї висоти починається Підімперія.</summary>
    public const int UnderEmpireCeilingY = 60;

    private readonly Dictionary<ProvinceId, ProvinceDefinition> provinces;
    private readonly Dictionary<LandmarkId, LandmarkAnchor> landmarks;
    private readonly (double X, double Z, ProvinceId Province)[] seeds;
    private readonly Func<double, double, ProvinceId?>? preciseProvince;
    private readonly double scale;

    /// <param name="atlas">Атлас карти, типово вбудований з Альтдорфом у центрі.</param>
    /// <param name="preciseProvince">Точна межа з растру карти. Без неї землю ділять найближчі точки провінцій.</param>
    public OldWorldProvinceRegistry(double worldScale, OldWorldAtlas? atlas = null, Func<double, double, ProvinceId?>? preciseProvince = null)
    {
        if (!double.IsFinite(worldScale) || worldScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(worldScale), worldScale, "World scale must be a positive number.");
        }

        scale = worldScale;
        this.preciseProvince = preciseProvince;
        atlas ??= OldWorldAtlas.BuiltIn.AroundSpawn();
        var projection = new MapProjection(atlas, atlas.UnitsAtScaleOne * scale);
        landmarks = atlas.Cities.Where(c => c.Landmark is not null)
            .Select(c => (City: c, At: projection.ToBlocks(c.At[0], c.At[1])))
            .Select(c => new LandmarkAnchor(c.City.Landmark!.Value, atlas.RegionOf(c.City).Province, c.At.X, c.At.Z))
            .Concat(atlas.Places.Select(p => (p, At: projection.ToBlocks(p.At[0], p.At[1]))).Select(p => new LandmarkAnchor(p.p.Landmark, p.p.Province, p.At.X, p.At.Z)))
            .ToDictionary(l => l.Id);
        provinces = atlas.Regions.ToDictionary(r => r.Province, r => new ProvinceDefinition(
            r.Province, r.OwnerFactionId, r.CorruptionType, r.CorruptionRate, r.DangerTier,
            [.. landmarks.Values.Where(l => l.Province == r.Province).Select(l => l.Id)]));
        Zones = [.. atlas.Zones.Select(z =>
        {
            (double x, double zz) = projection.ToBlocks(z.At[0], z.At[1]);
            return new ExplorationZone(z.Id, z.Province, x, zz, z.Radius * projection.Size, z.DangerTier);
        })];
        seeds = [.. atlas.Provinces.SelectMany(p => p.Seeds.Select(seed =>
        {
            (double x, double z) = projection.ToBlocks(seed[0], seed[1]);
            return (x, z, atlas.RegionOf(p).Province);
        }))];
    }

    public double WorldRadius => BaseRadius * scale;

    public IReadOnlyCollection<ProvinceDefinition> Provinces => provinces.Values;

    public IReadOnlyCollection<LandmarkAnchor> Landmarks => landmarks.Values;

    public IReadOnlyList<ExplorationZone> Zones { get; }

    public ProvinceDefinition GetProvince(ProvinceId id) => provinces[id];

    public LandmarkAnchor GetLandmark(LandmarkId id) => landmarks[id];

    /// <summary>Провінція в точці. <paramref name="y"/> це абсолютна висота, x і z відносні до центру світу.</summary>
    public ProvinceDefinition GetProvinceAt(double x, double y, double z)
        => provinces[y < UnderEmpireCeilingY ? ProvinceId.UnderEmpire : GetSurfaceProvinceId(x, z)];

    /// <summary>Найближчий канонічний орієнтир по горизонталі.</summary>
    public LandmarkBearing FindNearestLandmark(double x, double z)
    {
        LandmarkAnchor nearest = Nearest(landmarks.Values, x, z);
        double dx = nearest.X - x, dz = nearest.Z - z;
        return new LandmarkBearing(nearest, Math.Sqrt(dx * dx + dz * dz), Compass.FromOffset(dx, dz));
    }

    /// <summary>Зона дослідження в точці або null.</summary>
    public ExplorationZone? FindZoneAt(double x, double z)
        => Zones.FirstOrDefault(zone => (zone.X - x) * (zone.X - x) + (zone.Z - z) * (zone.Z - z) <= zone.Radius * zone.Radius);

    private ProvinceId GetSurfaceProvinceId(double x, double z)
        => preciseProvince?.Invoke(x, z) ?? seeds.MinBy(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z)).Province;

    private static LandmarkAnchor Nearest(IEnumerable<LandmarkAnchor> anchors, double x, double z)
        => anchors.MinBy(a => (a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z))!;
}
