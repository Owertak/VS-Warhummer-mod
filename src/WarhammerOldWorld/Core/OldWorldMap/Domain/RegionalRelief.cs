namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Числа одного характеру рельєфу. Висоти в блоках.</summary>
/// <param name="Hills">Розмах пагорбів завширшки кілька сотень блоків.</param>
/// <param name="Crags">Розмах відрогів і ущелин там, де карта каже «гори».</param>
/// <param name="Mesa">Висота однієї тераси столових гір.</param>
/// <param name="Canyon">Глибина сухих каньйонів.</param>
public readonly record struct ReliefProfile(double Hills, double Crags, double Mesa, double Canyon)
{
    public static ReliefProfile Of(ReliefKind kind) => kind switch
    {
        ReliefKind.Hills => new(8, 34, 0, 0),
        ReliefKind.ForestHills => new(12, 38, 0, 0),
        ReliefKind.Basin => new(5, 26, 0, 0),
        ReliefKind.Alpine => new(13, 50, 0, 0),
        ReliefKind.Swamp => new(0.8, 10, 0, 0),
        ReliefKind.Steppe => new(4, 30, 0, 0),
        ReliefKind.Mesa => new(4, 24, 13, 24),
        _ => new(10, 46, 0, 9)
    };

    public static ReliefProfile operator *(ReliefProfile p, double k) => new(p.Hills * k, p.Crags * k, p.Mesa * k, p.Canyon * k);

    public static ReliefProfile operator +(ReliefProfile a, ReliefProfile b) => new(a.Hills + b.Hills, a.Crags + b.Crags, a.Mesa + b.Mesa, a.Canyon + b.Canyon);
}

/// <summary>
/// Середній рельєф, якого растр великої карти не вміщує: один його піксель це 68 блоків. Пагорби, відроги, тераси й
/// каньйони рахуються шумом, а їхній характер береться з краю й плавно міняється на межах провінцій.
/// </summary>
public sealed class RegionalRelief(OldWorldAtlas atlas, OldWorldRasters rasters, double mapSize)
{
    private readonly ReliefProfile[] profiles = [.. atlas.Provinces.Select(p => ReliefProfile.Of(atlas.RegionOf(p).Relief))];

    /// <summary>На малій карті піксель дрібний і середні форми вже є в растрі, тож додавати нічого.</summary>
    private readonly double strength = Noise.Smooth(15, 55, mapSize / rasters.Size);

    public double At(double x, double z, double u, double v, double height, double rugged, double swamp)
    {
        if (strength <= 0 || height <= 0.5) return 0;
        ReliefProfile p = ProfileAt(u, v) * strength;
        double inland = Noise.Smooth(0.5, 9, height) * (1 - swamp);
        double total = p.Hills * (Noise.Fbm(x / 540, z / 540, 6301, 3) + 0.15) * inland * (1 - 0.5 * rugged);
        if (rugged > 0.04)
        {
            double crest = Noise.Ridged(x / 820, z / 820, 6311, 4) - 0.42;
            total += p.Crags * crest * rugged * Noise.Smooth(6, 40, height);
        }

        if (p.Mesa > 0.5)
        {
            double plateau = Noise.Fbm(x / 760, z / 760, 6321, 4);
            total += p.Mesa * inland * (Noise.Smooth(0.02, 0.05, plateau) + Noise.Smooth(0.22, 0.25, plateau) + Noise.Smooth(0.40, 0.43, plateau));
        }

        if (p.Canyon > 0.5)
        {
            double rift = Math.Abs(Noise.Fbm(x / 1300, z / 1300, 6331, 4));
            total -= Math.Min(p.Canyon, Math.Max(0, height - 3)) * Noise.Smooth(0.045, 0.02, rift) * inland;
        }

        return total;
    }

    // Середнє чотирьох сусідніх пікселів, інакше на межі провінцій виросла б сходинка.
    private ReliefProfile ProfileAt(double u, double v)
    {
        double x = u * rasters.Size - 0.5, y = v * rasters.Size - 0.5;
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        double fx = x - x0, fy = y - y0;
        int a = rasters.ProvinceAtPixel(x0, y0), b = rasters.ProvinceAtPixel(x0 + 1, y0), c = rasters.ProvinceAtPixel(x0, y0 + 1), d = rasters.ProvinceAtPixel(x0 + 1, y0 + 1);
        if (a == b && b == c && c == d) return profiles[Math.Min(a, profiles.Length - 1)];
        return Of(a) * ((1 - fx) * (1 - fy)) + Of(b) * (fx * (1 - fy)) + Of(c) * ((1 - fx) * fy) + Of(d) * (fx * fy);

        ReliefProfile Of(int index) => profiles[Math.Min(index, profiles.Length - 1)];
    }
}
