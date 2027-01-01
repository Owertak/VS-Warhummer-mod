namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Прямокутник на мапі, обидві межі включно.</summary>
public readonly record struct Bounds(int MinX, int MinZ, int MaxX, int MaxZ)
{
    public Bounds Grow(int by) => new(MinX - by, MinZ - by, MaxX + by, MaxZ + by);

    public bool Contains(int x, int z) => x >= MinX && x <= MaxX && z >= MinZ && z <= MaxZ;

    public Bounds With(int x, int z) => new(Math.Min(MinX, x), Math.Min(MinZ, z), Math.Max(MaxX, x), Math.Max(MaxZ, z));
}

/// <summary>
/// Розріджений куб блоків поселення. Координати x, z від центру поселення, y над рівнем моря
/// (нуль це земля врівень із водою). Кожна клітинка пам'ятає номер коду в палітрі.
/// </summary>
public sealed class BlockCanvas
{
    /// <summary>Клітинку не чіпали: там лишається те, що створила природа.</summary>
    public const ushort Untouched = 0;

    public const ushort Air = 1;
    private const int Shift = 4, Side = 1 << Shift, Mask = Side - 1;
    private readonly Dictionary<(int, int, int), ushort[]> cubes = [];
    private readonly List<string> palette = ["", "air"];
    private readonly Dictionary<string, ushort> numbers = new() { [""] = Untouched, ["air"] = Air };
    private readonly Bounds? clip;
    private bool measuring;
    private (int, int, int) lastKey = (int.MinValue, 0, 0);
    private ushort[]? lastCube;

    /// <param name="clip">Поза цим прямокутником блоки мовчки пропускаються.</param>
    public BlockCanvas(Bounds? clip = null) => this.clip = clip;

    /// <summary>Полотно-лінійка: блоків не зберігає, лише пам'ятає, куди їх хотіли поставити.</summary>
    public static BlockCanvas Ruler() => new() { measuring = true };

    /// <summary>Межі поставленого або null, якщо полотно порожнє.</summary>
    public Bounds? Extent { get; private set; }

    /// <summary>Коди блоків. Номер у списку це значення клітинки.</summary>
    public IReadOnlyList<string> Palette => palette;

    public int MinY { get; private set; } = int.MaxValue;

    public int MaxY { get; private set; } = int.MinValue;

    public int Count { get; private set; }

    public ushort this[int x, int y, int z]
    {
        get => cubes.TryGetValue((x >> Shift, y >> Shift, z >> Shift), out ushort[]? cube) ? cube[Index(x, y, z)] : Untouched;
        set
        {
            if (clip is { } area && !area.Contains(x, z)) return;
            if (measuring)
            {
                Extent = Extent?.With(x, z) ?? new Bounds(x, z, x, z);
                return;
            }

            ushort[] cube = CubeFor((x >> Shift, y >> Shift, z >> Shift));
            ref ushort cell = ref cube[Index(x, y, z)];
            if (cell == Untouched) Count++;
            cell = value;
            MinY = Math.Min(MinY, y);
            MaxY = Math.Max(MaxY, y);
        }
    }

    public ushort NumberOf(string code)
    {
        if (numbers.TryGetValue(code, out ushort number)) return number;
        number = checked((ushort)palette.Count);
        palette.Add(code);
        return numbers[code] = number;
    }

    public void Set(int x, int y, int z, string code) => this[x, y, z] = NumberOf(code);

    public string CodeAt(int x, int y, int z) => palette[this[x, y, z]];

    public bool IsSolid(int x, int y, int z) => this[x, y, z] > Air;

    /// <summary>Усі зайняті клітинки в стабільному порядку.</summary>
    public IEnumerable<(int X, int Y, int Z, ushort Block)> Cells()
    {
        foreach (((int cx, int cy, int cz) key, ushort[] cube) in cubes.OrderBy(c => c.Key))
        {
            for (int i = 0; i < cube.Length; i++)
            {
                if (cube[i] == Untouched) continue;
                yield return ((key.cx << Shift) + (i & Mask), (key.cy << Shift) + (i >> (2 * Shift)), (key.cz << Shift) + ((i >> Shift) & Mask), cube[i]);
            }
        }
    }

    /// <summary>Зайняті клітинки одного квадрата, наприклад чанка.</summary>
    public IEnumerable<(int X, int Y, int Z, ushort Block)> CellsIn(int x0, int z0, int size)
    {
        if (Count == 0) yield break;
        for (int cy = MinY >> Shift; cy <= MaxY >> Shift; cy++)
        {
            for (int cx = x0 >> Shift; cx <= (x0 + size - 1) >> Shift; cx++)
            {
                for (int cz = z0 >> Shift; cz <= (z0 + size - 1) >> Shift; cz++)
                {
                    if (!cubes.TryGetValue((cx, cy, cz), out ushort[]? cube)) continue;
                    for (int i = 0; i < cube.Length; i++)
                    {
                        if (cube[i] == Untouched) continue;
                        int x = (cx << Shift) + (i & Mask), z = (cz << Shift) + ((i >> Shift) & Mask);
                        if (x >= x0 && x < x0 + size && z >= z0 && z < z0 + size) yield return (x, (cy << Shift) + (i >> (2 * Shift)), z, cube[i]);
                    }
                }
            }
        }
    }

    private static int Index(int x, int y, int z) => ((y & Mask) << (2 * Shift)) | ((z & Mask) << Shift) | (x & Mask);

    private ushort[] CubeFor((int, int, int) key)
    {
        if (key == lastKey && lastCube is not null) return lastCube;
        if (!cubes.TryGetValue(key, out ushort[]? cube)) cubes[key] = cube = new ushort[Side * Side * Side];
        (lastKey, lastCube) = (key, cube);
        return cube;
    }
}
