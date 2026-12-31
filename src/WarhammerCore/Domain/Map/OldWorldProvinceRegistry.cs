using WarhammerCore.Domain.Corruption;

namespace WarhammerCore.Domain.Map;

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
        new(ProvinceId.Reikland, "empire_reikland", CorruptionType.None, 0, 1, [LandmarkId.Altdorf]),
        new(ProvinceId.Middenland, "empire_middenland", CorruptionType.None, 0, 2, [LandmarkId.Middenheim]),
        new(ProvinceId.WissenlandNuln, "empire_wissenland", CorruptionType.None, 0, 1, [LandmarkId.Nuln]),
        new(ProvinceId.Sylvania, "vampire_sylvania", CorruptionType.Vampiric, 0.5f, 3, [LandmarkId.CastleDrakenhof]),
        new(ProvinceId.WorldsEdgeMountains, "dwarfs_karaz_ankor", CorruptionType.None, 0, 3, [LandmarkId.KarazAKarak]),
        new(ProvinceId.ChaosWastes, "chaos_undivided", CorruptionType.Chaos, 2f, 5, [LandmarkId.BrassKeep]),
        new(ProvinceId.Badlands, "greenskins_badlands", CorruptionType.None, 0, 4, [LandmarkId.BlackCrag]),
        new(ProvinceId.UnderEmpire, "skaven_under_empire", CorruptionType.Warp, 0.25f, 4, [LandmarkId.Skavenblight])
    ];

    private static readonly LandmarkAnchor[] BaseLandmarks =
    [
        new(LandmarkId.Altdorf, ProvinceId.Reikland, 300, -200),
        new(LandmarkId.Nuln, ProvinceId.WissenlandNuln, 900, 2300),
        new(LandmarkId.Middenheim, ProvinceId.Middenland, 700, -2900),
        new(LandmarkId.CastleDrakenhof, ProvinceId.Sylvania, 3900, 900),
        new(LandmarkId.KarazAKarak, ProvinceId.WorldsEdgeMountains, 6300, 3000),
        new(LandmarkId.Skavenblight, ProvinceId.UnderEmpire, -2600, 3600),
        new(LandmarkId.BlackCrag, ProvinceId.Badlands, 4300, 5900),
        new(LandmarkId.BrassKeep, ProvinceId.ChaosWastes, 1700, -6400)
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
