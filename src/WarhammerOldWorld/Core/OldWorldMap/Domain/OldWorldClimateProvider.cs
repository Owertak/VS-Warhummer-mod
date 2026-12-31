using WarhammerOldWorld.Core.Domain.Corruption;

namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <param name="Temperature">Середньорічна температура на рівні моря, °C.</param>
/// <param name="CorruptionRate">Приріст Порчі у відсоткових пунктах за реальну хвилину.</param>
public readonly record struct ClimateSample(
    double Temperature, double Rainfall, double Forest, double Shrubs, double Fog, CorruptionType CorruptionType, float CorruptionRate);

/// <summary>Клімат, рослинність і Порча в точці. Межі провінцій розмито, тому сніг не обривається по лінії.</summary>
public sealed class OldWorldClimateProvider(OldWorldTerrainEngine terrain)
{
    private const double Blur = 130;
    private static readonly (double X, double Z)[] Kernel = [(0, 0), (Blur, 0), (-Blur, 0), (0, Blur), (0, -Blur)];

    private readonly AtlasClimate[] climates = [.. terrain.Atlas.Provinces.Select(p => Resolve(terrain.Atlas.RegionOf(p).Climate, p.Climate))];

    public ClimateSample At(double x, double z)
    {
        double temperature = 0, rainfall = 0, forest = 0, shrubs = 0, fog = 0;
        foreach ((double dx, double dz) in Kernel)
        {
            AtlasClimate c = climates[IndexAt(x + dx, z + dz)];
            temperature += c.Temperature;
            rainfall += c.Rainfall;
            forest += c.Forest;
            shrubs += c.Shrubs;
            fog += c.Fog;
        }

        AtlasRegion region = terrain.Atlas.RegionOf(terrain.Atlas.Provinces[IndexAt(x, z)]);
        (double u, double v) = terrain.Projection.ToMap(x, z);
        int n = Kernel.Length;
        // Растр лісу вже має галявини й узлісся, тому провінція дає лише загальний тон.
        return new ClimateSample(temperature / n, rainfall / n, Math.Clamp(terrain.Rasters.Forest(u, v) * 0.8 + forest / n * 0.2, 0, 1),
            shrubs / n, Math.Max(fog / n, terrain.Rasters.Gloom(u, v)), region.CorruptionType, region.CorruptionRate);
    }

    private static AtlasClimate Resolve(AtlasClimate region, AtlasClimateOverride province) => new(
        province.Temperature ?? region.Temperature, province.Rainfall ?? region.Rainfall, province.Forest ?? region.Forest,
        province.Shrubs ?? region.Shrubs, province.Fog ?? region.Fog);

    private int IndexAt(double x, double z)
    {
        (double u, double v) = terrain.Projection.ToMap(x, z);
        return Math.Min(terrain.Rasters.ProvinceIndex(u, v), climates.Length - 1);
    }
}
