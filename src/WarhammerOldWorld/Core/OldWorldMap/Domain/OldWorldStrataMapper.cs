namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Які породи лежать під землею провінції. Шари хвилясті, а межі провінцій зубчасті, як справжні розломи.</summary>
public sealed class OldWorldStrataMapper(OldWorldTerrainEngine terrain)
{
    private const double FaultWidth = 24;

    /// <summary>Усі коди порід атласу без повторів.</summary>
    public IReadOnlyList<string> Rocks { get; } = [.. terrain.Atlas.Provinces.SelectMany(p => p.Strata).Select(s => s.Rock).Distinct().Order()];

    /// <summary>Породи колонки згори вниз. Товщина останньої достатня до дна світу.</summary>
    public IReadOnlyList<RockLayer> LayersAt(double x, double z)
    {
        double shiftX = Noise.Fbm(x / 40, z / 40, 9101, 3) * FaultWidth, shiftZ = Noise.Fbm(x / 40, z / 40, 9102, 3) * FaultWidth;
        IReadOnlyList<RockLayer> strata = terrain.ProvinceAt(x + shiftX, z + shiftZ).Strata;
        var layers = new RockLayer[strata.Count];
        for (int i = 0; i < layers.Length; i++)
        {
            double wave = 1 + 0.35 * Noise.Fbm(x / 160, z / 160, 9200 + i, 2);
            layers[i] = i == layers.Length - 1 ? strata[i] with { Thickness = 512 }
                : strata[i] with { Thickness = Math.Max(1, (int)Math.Round(strata[i].Thickness * wave)) };
        }

        return layers;
    }
}
