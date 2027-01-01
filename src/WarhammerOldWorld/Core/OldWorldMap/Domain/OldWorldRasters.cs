namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>
/// Три растри з tools/generate_oldworld_maps.py. Канали: elevation 16 біт висоти; hydrology болото й водойма;
/// biomes_strata провінція, ліс, скелястість і морок.
/// </summary>
public sealed class OldWorldRasters
{
    public const string ElevationFile = "elevation.png";
    public const string HydrologyFile = "hydrology.png";
    public const string BiomesFile = "biomes_strata.png";

    // Ті самі сталі, що HEIGHT_ZERO і HEIGHT_STEP у генераторі.
    private const double HeightZero = 12800, HeightStep = 128;
    private readonly PngImage elevation, hydrology, biomes;

    public OldWorldRasters(PngImage elevation, PngImage hydrology, PngImage biomes)
    {
        if (elevation.Width < 1024 || elevation.Width != hydrology.Width || elevation.Width != biomes.Width || biomes.Channels != 4)
        {
            throw new InvalidDataException("Old World maps must be square images of one size, at least 1024x1024.");
        }

        (this.elevation, this.hydrology, this.biomes) = (elevation, hydrology, biomes);
    }

    /// <param name="read">Читає файл карти за коротким ім'ям.</param>
    public static OldWorldRasters Load(Func<string, byte[]> read)
        => new(PngImage.Decode(read(ElevationFile)), PngImage.Decode(read(HydrologyFile)), PngImage.Decode(read(BiomesFile)));

    /// <summary>Висота над рівнем моря, бікубічно: піксель великої карти це 68 блоків, тож лінійна дала б помітні грані.</summary>
    public double Height(double u, double v)
    {
        double x = u * elevation.Width - 0.5, y = v * elevation.Height - 0.5;
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        double fx = x - x0, fy = y - y0;
        Span<double> rows = stackalloc double[4];
        for (int j = 0; j < 4; j++)
        {
            int yy = y0 + j - 1;
            rows[j] = Cubic(elevation[x0 - 1, yy], elevation[x0, yy], elevation[x0 + 1, yy], elevation[x0 + 2, yy], fx);
        }

        return (Cubic(rows[0], rows[1], rows[2], rows[3], fy) - HeightZero) / HeightStep;
    }

    /// <summary>Сторона карти в пікселях.</summary>
    public int Size => elevation.Width;

    public int ProvinceAtPixel(int x, int y) => biomes[x, y, 0];

    public double Swamp(double u, double v) => Linear(hydrology, u, v, 1);

    public bool IsOpenSea(double u, double v) => Nearest(hydrology, u, v, 2) == 255;

    public int ProvinceIndex(double u, double v) => Nearest(biomes, u, v, 0);

    public double Forest(double u, double v) => Linear(biomes, u, v, 1);

    public double Ruggedness(double u, double v) => Linear(biomes, u, v, 2);

    public double Gloom(double u, double v) => Linear(biomes, u, v, 3);

    private static int Nearest(PngImage image, double u, double v, int channel)
        => image[(int)Math.Floor(u * image.Width), (int)Math.Floor(v * image.Height), channel];

    private static double Linear(PngImage image, double u, double v, int channel)
    {
        double x = u * image.Width - 0.5, y = v * image.Height - 0.5;
        int x0 = (int)Math.Floor(x), y0 = (int)Math.Floor(y);
        double fx = x - x0, fy = y - y0;
        return Noise.Lerp(
            Noise.Lerp(image[x0, y0, channel], image[x0 + 1, y0, channel], fx),
            Noise.Lerp(image[x0, y0 + 1, channel], image[x0 + 1, y0 + 1, channel], fx), fy) / 255;
    }

    private static double Cubic(double a, double b, double c, double d, double t)
        => b + 0.5 * t * (c - a + t * (2 * a - 5 * b + 4 * c - d + t * (3 * (b - c) + d - a)));
}
