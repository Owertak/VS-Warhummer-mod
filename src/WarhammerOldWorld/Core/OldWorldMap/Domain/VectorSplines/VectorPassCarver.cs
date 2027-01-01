namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>
/// Прорізає гірські перевали як справжні ущелини: рівне дно за шириною з атласу, стрімкі стіни й скелі над ними.
/// Растр карти дає лише сідловину, бо ущелина вужча за один його піксель.
/// </summary>
public sealed class VectorPassCarver
{
    private const double Reach = 300, WallSlope = 1.7, CragWidth = 260, CragHeight = 20;
    private readonly SegmentIndex<AtlasPass> index = new(Reach);

    public VectorPassCarver(OldWorldAtlas atlas, MapProjection projection)
    {
        foreach (AtlasPass pass in atlas.Passes)
        {
            IReadOnlyList<(double X, double Z)> line = VectorHydrologySpline.Smooth([.. pass.Line.Select(p => projection.ToBlocks(p[0], p[1]))]);
            Lines[pass.Id] = line;
            index.AddLine(line, pass);
        }
    }

    /// <summary>Осі всіх перевалів у блоках.</summary>
    public Dictionary<string, IReadOnlyList<(double X, double Z)>> Lines { get; } = [];

    public double Carve(double x, double z, double height)
    {
        if (!index.HasNear(x, z)) return height;
        // Стіни звиваються, а дно лишається прохідним: шум зменшує відстань не більше ніж на третину ширини.
        double bend = 9 * Noise.Perlin(x / 60, z / 60, 7201);
        if (index.Nearest(x, z) is not { } hit) return height;
        double outside = Math.Max(0, hit.Distance + bend - hit.Owner.Width / 2), floor = hit.Owner.Floor + Noise.Fbm(x / 40, z / 40, 7202, 2) * 1.5;
        // Скелі над ущелиною ростуть лише там, де навколо вже гори.
        double crag = CragHeight * Noise.Smooth(20, 90, outside) * Noise.Smooth(CragWidth, 110, outside) * Noise.Smooth(floor + 4, floor + 26, height);
        return Math.Min(height + crag, floor + outside * WallSlope);
    }

    /// <summary>Найближчий перевал, чия вісь ближча за <paramref name="within"/>, та його дно.</summary>
    public double? FloorNear(double x, double z, double within)
        => index.Nearest(x, z) is { } hit && hit.Distance <= Math.Min(within, Reach) ? hit.Owner.Floor : null;

    /// <summary>Найближча точка осі перевалу, щоб тракт ішов точно дном.</summary>
    public (double X, double Z)? SnapToAxis(double x, double z, double within)
    {
        if (index.Nearest(x, z) is not { } hit || hit.Distance > Math.Min(within, Reach)) return null;
        IReadOnlyList<(double X, double Z)> line = Lines[hit.Owner.Id];
        double along = hit.Along;
        for (int i = 1; i < line.Count; i++)
        {
            double dx = line[i].X - line[i - 1].X, dz = line[i].Z - line[i - 1].Z, length = Math.Sqrt(dx * dx + dz * dz);
            if (along <= length) return (line[i - 1].X + dx * along / length, line[i - 1].Z + dz * along / length);
            along -= length;
        }

        return line[^1];
    }
}
