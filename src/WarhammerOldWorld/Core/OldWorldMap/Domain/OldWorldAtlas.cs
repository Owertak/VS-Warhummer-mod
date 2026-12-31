using System.Reflection;
using System.Text.Json;
using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>
/// Атлас Старого Світу з <c>worldgen/oldworld/atlas.json</c>: землі, міста, села, води, гори й дороги.
/// Координати в ньому задано частками карти, тому один файл годиться для всіх розмірів.
/// </summary>
/// <param name="Origin">Частки карти, де лежить точка (0, 0), тобто спавн світу.</param>
/// <param name="UnitsAtScaleOne">Сторона карти в блоках при масштабі 1.0.</param>
public sealed record OldWorldAtlas(
    int Version, double[] Origin, double UnitsAtScaleOne, IReadOnlyDictionary<MapSize, int> Sizes,
    IReadOnlyList<AtlasRegion> Regions, IReadOnlyList<AtlasProvince> Provinces, IReadOnlyList<AtlasCity> Cities,
    IReadOnlyList<AtlasVillage> Villages, IReadOnlyList<AtlasRiver> Rivers, IReadOnlyList<AtlasRange> Mountains,
    IReadOnlyList<AtlasPass> Passes, IReadOnlyList<AtlasWetland> Wetlands, IReadOnlyList<AtlasLake> Lakes, IReadOnlyList<AtlasSea> Seas,
    IReadOnlyList<AtlasRoad> Roads, IReadOnlyList<AtlasTunnel> Tunnels, IReadOnlyList<AtlasZone> Zones)
{
    private const string BuiltInResource = "continents/old_world_and_norsca/atlas.json";

    private static readonly Lazy<OldWorldAtlas> LazyBuiltIn = new(LoadBuiltIn);

    /// <summary>Атлас, вбудований у збірку: той самий файл, що й в assets.</summary>
    public static OldWorldAtlas BuiltIn => LazyBuiltIn.Value;

    public static OldWorldAtlas Parse(ReadOnlySpan<byte> json)
    {
        OldWorldAtlas atlas = GameData.ParseObject<OldWorldAtlas>(json);
        string[] errors = [.. atlas.FindErrors()];
        return errors.Length == 0 ? atlas : throw new JsonException("The atlas is broken: " + string.Join("; ", errors));
    }

    public AtlasRegion Region(string id) => Regions.First(r => r.Id == id);

    public AtlasProvince Province(string id) => Provinces.First(p => p.Id == id);

    public AtlasRegion RegionOf(AtlasProvince province) => Region(province.Region);

    public AtlasRegion RegionOf(AtlasCity city) => RegionOf(Province(city.Province));

    public AtlasCity? FindCity(string id) => Cities.FirstOrDefault(c => c.Id == id);

    public IEnumerable<AtlasVillage> VillagesOf(string cityId) => Villages.Where(v => v.Parent == cityId);

    /// <summary>Усі ключі локалізації атласу.</summary>
    public IEnumerable<string> NameKeys =>
    [
        .. Regions.Select(r => r.NameKey), .. Provinces.Select(p => p.NameKey), .. Cities.Select(c => c.NameKey),
        .. Villages.Select(v => v.NameKey), .. Rivers.Select(r => r.NameKey), .. Mountains.Select(m => m.NameKey),
        .. Passes.Select(p => p.NameKey), .. Wetlands.Select(w => w.NameKey), .. Lakes.Select(l => l.NameKey), .. Seas.Select(s => s.NameKey)
    ];

    /// <summary>Зламані посилання й дублікати. Порожньо, якщо атлас цілий.</summary>
    public IEnumerable<string> FindErrors()
    {
        HashSet<string> regions = [.. Regions.Select(r => r.Id)], provinces = [.. Provinces.Select(p => p.Id)], cities = [.. Cities.Select(c => c.Id)];
        foreach (IGrouping<string, string> twin in Cities.Select(c => c.Id).Concat(Villages.Select(v => v.Id)).GroupBy(id => id).Where(g => g.Count() > 1))
        {
            yield return $"settlement '{twin.Key}' is listed twice";
        }

        foreach (AtlasProvince p in Provinces.Where(p => !regions.Contains(p.Region))) yield return $"province '{p.Id}' has unknown region '{p.Region}'";
        foreach (AtlasProvince p in Provinces.Where(p => p.Seeds.Count == 0 || p.Strata.Count == 0)) yield return $"province '{p.Id}' has no seeds or strata";
        foreach (AtlasCity c in Cities.Where(c => !provinces.Contains(c.Province))) yield return $"city '{c.Id}' has unknown province '{c.Province}'";
        foreach (AtlasVillage v in Villages.Where(v => !cities.Contains(v.Parent))) yield return $"village '{v.Id}' has unknown parent '{v.Parent}'";
        foreach (AtlasRoad r in Roads.Where(r => !cities.Contains(r.From) || !cities.Contains(r.To))) yield return $"road {r.From}-{r.To} leads nowhere";
        foreach (string point in Tunnels.SelectMany(t => t.Points).Where(p => !cities.Contains(p))) yield return $"tunnel point '{point}' is unknown";
        foreach (AtlasRiver river in Rivers)
        {
            foreach (AtlasPoint point in river.Points.Where(p => p.City is not null))
            {
                if (FindCity(point.City!)?.PortSide is null) yield return $"river '{river.Id}' visits '{point.City}', which is not a port";
            }

            if (river.Into is { } into && Rivers.All(r => r.Id != into)) yield return $"river '{river.Id}' flows into unknown '{into}'";
        }
    }

    private static OldWorldAtlas LoadBuiltIn()
    {
        using Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(BuiltInResource)
                              ?? throw new InvalidOperationException($"Embedded {BuiltInResource} is missing.");
        using var memory = new MemoryStream();
        stream.CopyTo(memory);
        return Parse(memory.ToArray());
    }
}
