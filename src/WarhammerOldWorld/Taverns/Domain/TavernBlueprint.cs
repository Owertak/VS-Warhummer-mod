namespace WarhammerOldWorld.Taverns.Domain;

/// <summary>Один блок таверни відносно порога: X вправо, Y вгору, рівень підлоги 0.</summary>
public readonly record struct TavernCell(int X, int Y, int Z, TavernRole Role, TavernSide Side);

/// <summary>
/// Детермінований план невеликої каркасної таверни. Однакові стиль і напрям завжди дають однаковий план.
/// План будується фасадом на північ, а потім обертається.
/// </summary>
public sealed class TavernBlueprint
{
    public const int Width = 11;
    public const int Depth = 9;
    private const int WallTop = 4;
    private const int DoorX = 5;
    private const int HearthZ = 4;
    private static readonly int[] PostsX = [0, 3, 7, 10];
    private static readonly int[] PostsZ = [0, 4, 8];

    private readonly Dictionary<(int X, int Y, int Z), TavernCell> cells = [];

    private TavernBlueprint(TavernStyle style)
    {
        Style = style;
        Foundation();
        Walls();
        Roof();
        Hearth(Width - 1);
        if (style.Chimneys > 1) Hearth(0);
        Furniture();
        Facade();
    }

    public TavernStyle Style { get; }

    public IReadOnlyCollection<TavernCell> Cells { get; private set; } = [];

    /// <summary>Найвищий рівень будівлі разом із димарем.</summary>
    public int Height => Cells.Max(c => c.Y);

    /// <param name="front">Куди дивиться фасад із дверима.</param>
    public static TavernBlueprint Create(TavernStyle style, TavernSide front = TavernSide.North)
    {
        var blueprint = new TavernBlueprint(style);
        blueprint.Cells = [.. blueprint.cells.Values
            .Select(c => Rotate(c with { X = c.X - DoorX }, (int)front))
            .OrderBy(c => c.Y).ThenBy(c => c.X).ThenBy(c => c.Z)];
        return blueprint;
    }

    private static TavernCell Rotate(TavernCell cell, int quarterTurns)
    {
        for (int i = 0; i < quarterTurns; i++)
        {
            cell = cell with { X = -cell.Z, Z = cell.X, Side = (TavernSide)(((int)cell.Side + 1) % 4) };
        }

        return cell;
    }

    private void Foundation()
    {
        for (int x = 0; x < Width; x++)
        {
            for (int z = -2; z < Depth; z++)
            {
                bool inside = x is > 0 and < Width - 1 && z is > 0 and < Depth - 1;
                Put(x, 0, z, inside ? TavernRole.Floor : TavernRole.Foundation, TavernSide.East);
            }
        }
    }

    private void Walls()
    {
        for (int y = 1; y <= WallTop; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                Wall(x, y, 0, PostsX.Contains(x), TavernSide.East);
                Wall(x, y, Depth - 1, PostsX.Contains(x), TavernSide.East);
            }

            for (int z = 1; z < Depth - 1; z++)
            {
                Wall(0, y, z, PostsZ.Contains(z), TavernSide.South);
                Wall(Width - 1, y, z, PostsZ.Contains(z), TavernSide.South);
            }
        }

        foreach (int x in new[] { 1, 2, 8, 9 })
        {
            Put(x, 3, 0, TavernRole.Window, TavernSide.North);
            Put(x, 3, Depth - 1, TavernRole.Window, TavernSide.South);
        }

        Put(DoorX, 1, 0, TavernRole.Door, TavernSide.North);
        cells.Remove((DoorX, 2, 0)); // друга половина дверей
        foreach (int x in new[] { DoorX - 1, DoorX + 1 })
        {
            Put(x, 1, 0, TavernRole.FramePost, TavernSide.North);
            Put(x, 2, 0, TavernRole.FramePost, TavernSide.North);
        }

        Put(DoorX, 3, 0, TavernRole.FrameBeam, TavernSide.East);
    }

    private void Wall(int x, int y, int z, bool post, TavernSide along)
    {
        TavernRole role = y == WallTop ? TavernRole.FrameBeam
            : post ? TavernRole.FramePost
            : y == 1 && !Style.LogWalls ? TavernRole.Plinth
            : TavernRole.Infill;
        Put(x, y, z, role, along);
    }

    private void Roof()
    {
        int half = Depth / 2;
        for (int step = 0; step <= half; step++)
        {
            int front = step - 1, back = Depth - step, y = WallTop + step * Style.RoofRise;
            for (int x = -1; x <= Width; x++)
            {
                for (int fill = 1; fill < Style.RoofRise && step > 0; fill++)
                {
                    Put(x, y - fill, front, TavernRole.RoofFill, TavernSide.South);
                    Put(x, y - fill, back, TavernRole.RoofFill, TavernSide.North);
                }

                if (step > 0 || x is < 0 or >= Width || !cells.ContainsKey((x, y, front)))
                {
                    Put(x, y, front, TavernRole.RoofSlope, TavernSide.South);
                    Put(x, y, back, TavernRole.RoofSlope, TavernSide.North);
                }
            }

            // Фронтони під схилами.
            for (int z = front + 1; z < back; z++)
            {
                for (int up = 0; up < Style.RoofRise && y + up > WallTop; up++)
                {
                    TavernRole role = z == half ? TavernRole.FramePost : TavernRole.Infill;
                    PutIfFree(0, y + up, z, role, TavernSide.South);
                    PutIfFree(Width - 1, y + up, z, role, TavernSide.South);
                }
            }
        }

        int ridge = WallTop + half * Style.RoofRise + 1;
        for (int x = -1; x <= Width; x++)
        {
            for (int y = ridge - Style.RoofRise; y < ridge; y++) PutIfFree(x, y, half, TavernRole.RoofFill, TavernSide.East);
            Put(x, ridge, half, TavernRole.FrameBeam, TavernSide.East);
        }

        // Відкриті сволоки, на яких висять ліхтарі.
        foreach (int x in new[] { 3, 7 })
        {
            for (int z = 1; z < Depth - 1; z++) Put(x, WallTop + 1, z, TavernRole.FrameBeam, TavernSide.South);
        }
    }

    private void Hearth(int wallX)
    {
        int inward = wallX == 0 ? 1 : -1;
        for (int z = HearthZ - 1; z <= HearthZ + 1; z++)
        {
            for (int y = 1; y <= WallTop; y++) Put(wallX, y, z, TavernRole.Chimney, TavernSide.South);
            Put(wallX + inward, 0, z, TavernRole.Foundation, TavernSide.South);
        }

        // Топка: ніша в стіні, задня стінка стоїть зовні.
        for (int y = 0; y <= 2; y++) Put(wallX - inward, y, HearthZ, TavernRole.Chimney, TavernSide.South);
        Put(wallX, 1, HearthZ, TavernRole.Hearth, TavernSide.South);
        cells.Remove((wallX, 2, HearthZ));

        int top = WallTop + Depth / 2 * Style.RoofRise + 3;
        for (int y = 3; y <= top; y++) Put(wallX, y, HearthZ, TavernRole.Chimney, TavernSide.South);
    }

    private void Furniture()
    {
        // Довгий стіл із лавами ліворуч від дверей.
        for (int z = 2; z <= 3; z++)
        {
            Put(3, 1, z, TavernRole.Table, TavernSide.South);
            Put(2, 1, z, TavernRole.Bench, TavernSide.South);
            Put(4, 1, z, TavernRole.Bench, TavernSide.South);
        }

        // Малий стіл зі стільцями праворуч.
        Put(8, 1, 2, TavernRole.Table, TavernSide.South);
        Put(7, 1, 2, TavernRole.Chair, TavernSide.East);
        Put(9, 1, 2, TavernRole.Chair, TavernSide.West);

        // Шинквас і бочки біля задньої стіни. Прохід лишається з боку комина.
        for (int x = 2; x <= 7; x++) Put(x, 1, Depth - 4, TavernRole.Counter, TavernSide.East);
        Put(4, 1, Depth - 4, TavernRole.ArmsStall, TavernSide.North);
        foreach (int x in new[] { 2, 3, 5, 6 }) Put(x, 1, Depth - 2, TavernRole.Barrel, TavernSide.North);
        Put(3, 2, Depth - 2, TavernRole.Barrel, TavernSide.North);
        Put(4, 3, Depth - 2, TavernRole.Banner, TavernSide.South);

        Put(3, WallTop, 3, TavernRole.HangingLantern, TavernSide.South);
        Put(7, WallTop, 4, TavernRole.HangingLantern, TavernSide.South);
    }

    // Усе на фасаді тримається стіни, що стоїть на південь від нього.
    private void Facade()
    {
        Put(DoorX - 1, 3, -1, TavernRole.WallLantern, TavernSide.North);
        Put(DoorX + 1, 3, -1, TavernRole.Sign, TavernSide.South);
        Put(2, 2, -1, TavernRole.Banner, TavernSide.South);
        Put(8, 2, -1, TavernRole.Banner, TavernSide.South);
        // Гравець, що читає дошку, дивиться на південь.
        Put(10, 1, -2, TavernRole.ContractBoard, TavernSide.South);
    }

    private void Put(int x, int y, int z, TavernRole role, TavernSide side) => cells[(x, y, z)] = new TavernCell(x, y, z, role, side);

    private void PutIfFree(int x, int y, int z, TavernRole role, TavernSide side) => cells.TryAdd((x, y, z), new TavernCell(x, y, z, role, side));
}
