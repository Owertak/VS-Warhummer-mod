using WarhammerOldWorld.Core.Domain.Corruption;

namespace WarhammerOldWorld.Core.Domain.Map;

/// <summary>
/// Детермінована макро-карта Старого Світу. Усі координати відносні до центру (спавну світу).
/// Рельєф, ліси, печери й села між якорями залишаються за процедурною генерацією гри.
/// </summary>
public sealed class OldWorldProvinceRegistry
{
    /// <summary>Радіус Старого Світу в блоках при масштабі 1.0.</summary>
    public const double BaseRadius = 8000;

    /// <summary>Нижче цієї висоти починається Підімперія.</summary>
    public const int UnderEmpireCeilingY = 60;

    // Межі зовнішніх земель при масштабі 1.0. Перевіряються в порядку: північ, південь, схід.
    private const double ChaosWastesMaxZ = -4800;
    private const double BadlandsMinZ = 4200;
    private const double WorldsEdgeMinX = 5200;

    private static readonly ProvinceDefinition[] AllProvinces =
    [
        new(ProvinceId.Reikland, "empire_reikland", CorruptionType.None, 0, 1, [LandmarkId.Altdorf, LandmarkId.Ubersreik, LandmarkId.Helmgart]),
        new(ProvinceId.Middenland, "empire_middenland", CorruptionType.None, 0, 2, [LandmarkId.Middenheim, LandmarkId.Carroburg]),
        new(ProvinceId.WissenlandNuln, "empire_nuln", CorruptionType.None, 0, 1, [LandmarkId.Nuln, LandmarkId.Wissenburg]),
        new(ProvinceId.Sylvania, "sylvania_von_carstein", CorruptionType.Vampiric, 0.5f, 3, [LandmarkId.CastleDrakenhof, LandmarkId.Waldenhof, LandmarkId.CastleTemplehof]),
        new(ProvinceId.WorldsEdgeMountains, "dwarfs_karaz_a_karak", CorruptionType.None, 0, 3, 
            [LandmarkId.KarazAKarak, LandmarkId.Zhufbar, LandmarkId.KarakKadrin, LandmarkId.BarakVarr]),
        new(ProvinceId.ChaosWastes, "chaos_norsca", CorruptionType.Chaos, 2f, 5, [LandmarkId.BrassKeep, LandmarkId.InevitableCity]),
        new(ProvinceId.Badlands, "greenskins_black_crag", CorruptionType.None, 0, 4, [LandmarkId.BlackCrag, LandmarkId.KarakEightPeaks]),
        new(ProvinceId.UnderEmpire, "skaven_skryre", CorruptionType.Warp, 0.25f, 4, [LandmarkId.Skavenblight, LandmarkId.HellPit])
    ];

    private static readonly LandmarkAnchor[] BaseLandmarks =
    [
        new(LandmarkId.Altdorf, ProvinceId.Reikland, 300, -200),
        new(LandmarkId.Ubersreik, ProvinceId.Reikland, -600, 800),
        new(LandmarkId.Helmgart, ProvinceId.Reikland, -1700, 500),
        new(LandmarkId.Nuln, ProvinceId.WissenlandNuln, 900, 2300),
        new(LandmarkId.Wissenburg, ProvinceId.WissenlandNuln, 500, 3100),
        new(LandmarkId.Middenheim, ProvinceId.Middenland, 700, -2900),
        new(LandmarkId.Carroburg, ProvinceId.Middenland, -200, -2000),
        new(LandmarkId.CastleDrakenhof, ProvinceId.Sylvania, 3900, 900),
        new(LandmarkId.Waldenhof, ProvinceId.Sylvania, 4300, -200),
        new(LandmarkId.CastleTemplehof, ProvinceId.Sylvania, 3300, 1600),
        new(LandmarkId.KarazAKarak, ProvinceId.WorldsEdgeMountains, 6300, 3000),
        new(LandmarkId.Zhufbar, ProvinceId.WorldsEdgeMountains, 5700, -300),
        new(LandmarkId.KarakKadrin, ProvinceId.WorldsEdgeMountains, 5900, -2600),
        new(LandmarkId.BarakVarr, ProvinceId.WorldsEdgeMountains, 5400, 3900),
        new(LandmarkId.Skavenblight, ProvinceId.UnderEmpire, -2600, 3600),
        new(LandmarkId.HellPit, ProvinceId.UnderEmpire, 2600, -5300),
        new(LandmarkId.BlackCrag, ProvinceId.Badlands, 4300, 5900),
        new(LandmarkId.KarakEightPeaks, ProvinceId.Badlands, 5600, 5200),
        new(LandmarkId.BrassKeep, ProvinceId.ChaosWastes, 1700, -6400),
        new(LandmarkId.InevitableCity, ProvinceId.ChaosWastes, -400, -7600)
    ];

    private static readonly ExplorationZone[] BaseZones =
    [
        new(ExplorationZoneId.Reikwald, ProvinceId.Reikland, -500, -700, 400, 2),
        new(ExplorationZoneId.GreyMountainsPass, ProvinceId.Reikland, -2400, 200, 500, 3),
        new(ExplorationZoneId.Drakwald, ProvinceId.Middenland, -400, -3100, 600, 3),
        new(ExplorationZoneId.HungerWood, ProvinceId.Sylvania, 3400, 300, 450, 4),
        new(ExplorationZoneId.HelFenn, ProvinceId.Sylvania, 3000, 1200, 350, 4),
        new(ExplorationZoneId.BlackFirePass, ProvinceId.WorldsEdgeMountains, 5600, 2000, 500, 4),
        new(ExplorationZoneId.BloodRiverValley, ProvinceId.Badlands, 3000, 5000, 700, 5),
        new(ExplorationZoneId.TrollCountry, ProvinceId.ChaosWastes, 2800, -5500, 600, 5)
    ];

    private readonly Dictionary<ProvinceId, ProvinceDefinition> provinces = AllProvinces.ToDictionary(p => p.Id);
    private readonly Dictionary<LandmarkId, LandmarkAnchor> landmarks;
    private readonly LandmarkAnchor[] heartlandAnchors;
    private readonly double scale;

    public OldWorldProvinceRegistry(double worldScale)
    {
        if (!double.IsFinite(worldScale) || worldScale <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(worldScale), worldScale, "World scale must be a positive number.");
        }

        scale = worldScale;
        landmarks = BaseLandmarks.ToDictionary(l => l.Id, l => l with { X = l.X * scale, Z = l.Z * scale });
        Zones = [.. BaseZones.Select(z => z with { X = z.X * scale, Z = z.Z * scale, Radius = z.Radius * scale })];
        heartlandAnchors =
        [
            GetLandmark(LandmarkId.Altdorf),
            GetLandmark(LandmarkId.Nuln),
            GetLandmark(LandmarkId.Middenheim),
            GetLandmark(LandmarkId.CastleDrakenhof)
        ];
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
    {
        if (z < ChaosWastesMaxZ * scale) return ProvinceId.ChaosWastes;
        if (z > BadlandsMinZ * scale) return ProvinceId.Badlands;
        if (x > WorldsEdgeMinX * scale) return ProvinceId.WorldsEdgeMountains;

        // Внутрішні землі ділить найближча столиця.
        return Nearest(heartlandAnchors, x, z).Province;
    }

    private static LandmarkAnchor Nearest(IEnumerable<LandmarkAnchor> anchors, double x, double z)
        => anchors.MinBy(a => (a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z))!;
}
