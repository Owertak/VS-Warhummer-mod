using WarhammerOldWorld.Core.Domain.Corruption;

namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <param name="Temperature">Середньорічна температура на рівні моря, °C.</param>
/// <param name="CorruptionRate">Приріст Порчі у відсоткових пунктах за реальну хвилину.</param>
public readonly record struct ClimateSample(
    double Temperature, double Rainfall, double Forest, double Shrubs, double Fog, CorruptionType CorruptionType, float CorruptionRate);

/// <summary>Клімат, рослинність і Порча в точці. Межі провінцій розмито, тому сніг не обривається по лінії.</summary>
public sealed class OldWorldClimateProvider(OldWorldTerrainEngine terrain)
{
    /// <summary>На великій карті межа ширша, інакше з помірного лісу в сніг був би один крок.</summary>
    private static double BlurOf(double size) => Math.Max(130, size / 700);

    /// <summary>Частка карти з півночі, за якою північна Порча вже найслабша.</summary>
    private const double ChaosReach = 0.32;
    private readonly (double X, double Z)[] kernel = KernelOf(BlurOf(terrain.Projection.Size));

    private readonly AtlasClimate[] climates = [.. terrain.Atlas.Provinces.Select(p => Resolve(terrain.Atlas.RegionOf(p).Climate, p.Climate))];

    public ClimateSample At(double x, double z)
    {
        double temperature = 0, rainfall = 0, forest = 0, shrubs = 0, fog = 0;
        foreach ((double dx, double dz) in kernel)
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
        int n = kernel.Length;
        // Растр лісу вже має галявини й узлісся, тому провінція дає лише загальний тон.
        return new ClimateSample(temperature / n, rainfall / n, Math.Clamp(terrain.Rasters.Forest(u, v) * 0.8 + forest / n * 0.2, 0, 1),
            shrubs / n, Math.Max(fog / n, terrain.Rasters.Gloom(u, v)), region.CorruptionType, region.CorruptionRate * DepthOfChaos(region, v));
    }

    /// <summary>
    /// Порча Хаосу йде від північних Врат: на півдні Норски вона слабша за середню, а далі на північ дедалі густіша.
    /// </summary>
    private static float DepthOfChaos(AtlasRegion region, double v)
        => region.CorruptionType != CorruptionType.Chaos ? 1 : (float)Noise.Lerp(1.6, 0.5, Noise.Smooth(0, ChaosReach, v));

    private static (double, double)[] KernelOf(double blur) => [(0, 0), (blur, 0), (-blur, 0), (0, blur), (0, -blur), (blur / 2, blur / 2), (-blur / 2, blur / 2), (blur / 2, -blur / 2), (-blur / 2, -blur / 2)];

    private static AtlasClimate Resolve(AtlasClimate region, AtlasClimateOverride province) => new(
        province.Temperature ?? region.Temperature, province.Rainfall ?? region.Rainfall, province.Forest ?? region.Forest,
        province.Shrubs ?? region.Shrubs, province.Fog ?? region.Fog);

    private int IndexAt(double x, double z)
    {
        (double u, double v) = terrain.Projection.ToMap(x, z);
        return Math.Min(terrain.Rasters.ProvinceIndex(u, v), climates.Length - 1);
    }
}
