namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>Переводить частки карти в блоки відносно спавну й назад.</summary>
public sealed class MapProjection
{
    private readonly double originU, originV;

    public MapProjection(OldWorldAtlas atlas, double sizeInBlocks)
    {
        if (!double.IsFinite(sizeInBlocks) || sizeInBlocks <= 0) throw new ArgumentOutOfRangeException(nameof(sizeInBlocks), sizeInBlocks, null);
        Size = sizeInBlocks;
        (originU, originV) = (atlas.Origin[0], atlas.Origin[1]);
    }

    public static MapProjection For(OldWorldAtlas atlas, MapSize size) => new(atlas, atlas.Sizes[size]);

    /// <summary>Сторона карти в блоках.</summary>
    public double Size { get; }

    public (double X, double Z) ToBlocks(double u, double v) => ((u - originU) * Size, (v - originV) * Size);

    public (double U, double V) ToMap(double x, double z) => (x / Size + originU, z / Size + originV);

    public bool Contains(double x, double z)
    {
        (double u, double v) = ToMap(x, z);
        return u is >= 0 and <= 1 && v is >= 0 and <= 1;
    }

    /// <summary>Центр міста на цілому блоці.</summary>
    public (int X, int Z) CenterOf(AtlasCity city) => CenterOf(city.At);

    public (int X, int Z) CenterOf(double[] at)
    {
        (double x, double z) = ToBlocks(at[0], at[1]);
        return ((int)Math.Round(x), (int)Math.Round(z));
    }

    public (int X, int Z) CenterOf(AtlasVillage village, AtlasCity parent)
    {
        (int x, int z) = CenterOf(parent);
        double angle = village.Bearing * Math.PI / 180;
        return ((int)Math.Round(x + Math.Sin(angle) * village.Distance), (int)Math.Round(z - Math.Cos(angle) * village.Distance));
    }
}
