using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Початок координат деталі: зсув і поворот чвертями.</summary>
public readonly record struct Frame(int X, int Y, int Z, int Dir)
{
    public (int X, int Y, int Z) Map(int x, int y, int z) => (Dir & 3) switch
    {
        0 => (X + x, Y + y, Z + z),
        1 => (X - z, Y + y, Z + x),
        2 => (X - x, Y + y, Z - z),
        _ => (X + z, Y + y, Z - x)
    };

    public Frame Move(int x, int y, int z, int dir)
    {
        (int nx, int ny, int nz) = Map(x, y, z);
        return new Frame(nx, ny, nz, (Dir + dir) & 3);
    }
}

/// <summary>Малює деталі пам'яток на полотні. Усі форми рахуються від координат, без випадковості системи.</summary>
public sealed class PartPainter(BlockCanvas canvas, MaterialSet materials, SettlementCatalog catalog, Func<int, int, int> ground, int seed, int tier)
{
    /// <summary>Глибше за це фундамент не копають.</summary>
    private const int MaxFoundation = 60;

    /// <summary>Висота моря у світі. Креслення рахують від неї.</summary>
    public const int SeaLevel = 110;

    public List<SettlementAnchor> Anchors { get; } = [];

    public BlockCanvas Canvas => canvas;

    public MaterialSet Materials => materials;

    public int Ground(int x, int z) => ground(x, z);

    public void Paint(IReadOnlyList<Part> parts, Frame frame)
    {
        for (int index = 0; index < parts.Count; index++)
        {
            Part part = parts[index];
            if (part.Tier > tier) continue;
            for (int i = 0; i < part.N; i++)
            {
                int[] at = part.At ?? [0, 0, 0];
                int x = at[0], y = at[1], z = at[2], dir = part.Dir;
                if (part.Around > 0)
                {
                    double angle = 2 * Math.PI * i / part.N;
                    (x, z) = (x + (int)Math.Round(Math.Sin(angle) * part.Around), z - (int)Math.Round(Math.Cos(angle) * part.Around));
                    dir += (int)Math.Round(4.0 * i / part.N);
                }
                else if (part.Step is { } step) (x, y, z) = (x + step[0] * i, y + step[1] * i, z + step[2] * i);

                if (part.Chance < 1 && Noise.Unit(index * 31 + i, frame.X * 7 + frame.Z, seed) > part.Chance) continue;
                Draw(part, frame.Move(x, y, z, dir), index * 101 + i);
            }
        }
    }

    public void Put(Frame f, int x, int y, int z, string role, int side = 0)
    {
        (int wx, int wy, int wz) = f.Map(x, y, z);
        canvas.Set(wx, wy, wz, materials.Resolve(role, side + f.Dir));
    }

    /// <summary>Опускає стіну до землі, щоб будівля на схилі не висіла.</summary>
    public void Support(int x, int y, int z, string role)
    {
        int floor = Math.Max(ground(x, z), y - MaxFoundation);
        for (int below = y - 1; below >= floor; below--)
        {
            if (canvas.IsSolid(x, below, z)) return;
            canvas.Set(x, below, z, materials.Resolve(role));
        }
    }

    private void Foot(Frame f, int x, int z, string role)
    {
        (int wx, int wy, int wz) = f.Map(x, 0, z);
        Support(wx, wy, wz, role);
    }

    private void Draw(Part p, Frame f, int salt)
    {
        switch (p.Kind)
        {
            case PartKind.Box: Box(p, f); break;
            case PartKind.Tower: Tower(p, f); break;
            case PartKind.Cone: Round(p, f, (h, y) => p.R * (1 - (y + 0.5) / h)); break;
            case PartKind.Dome: Round(p, f, (h, y) => p.R * Math.Sqrt(Math.Max(0, 1 - Math.Pow((double)y / h, 2)))); break;
            case PartKind.Onion: Round(p, f, OnionRadius(p.R)); break;
            case PartKind.Pyramid: Pyramid(p, f); break;
            case PartKind.Gable: Gable(f, p.Size![0], p.Size[1], p.Pitch, p.Block, p.Trim); break;
            case PartKind.Arch: Arch(p, f); break;
            case PartKind.Stairs: Stairs(p, f); break;
            case PartKind.Line: Line(p, f); break;
            case PartKind.Ring: Ring(p, f); break;
            case PartKind.Figure: Figure(p, f); break;
            case PartKind.Viaduct: Viaduct(p, f); break;
            case PartKind.Tree: Tree(p, f, salt); break;
            case PartKind.Ribs: Ribs(p, f); break;
            case PartKind.Scatter: Scatter(p, f, salt); break;
            case PartKind.Prefab:
                string id = materials.Style.Prefabs?.GetValueOrDefault(p.Id!) ?? p.Id!;
                Paint(catalog.Prefab(id).Parts, p.Foot && p.Sides ? OnGround(f) : f);
                break;
            case PartKind.House:
                HouseBuilder.Build(this, catalog.House(p.Id ?? materials.Style.House), f, p.Size![0], p.Size[1], Math.Max(1, p.Floors), seed + salt);
                break;
            case PartKind.Shaft: Shaft(p, f); break;
            case PartKind.Anchor:
                (int ax, int ay, int az) = f.Map(0, 0, 0);
                Anchors.Add(new SettlementAnchor(p.Id!, ax, ay, az, null, p.H));
                break;
        }
    }

    private Frame OnGround(Frame f) => f with { Y = ground(f.X, f.Z) + 1 };

    // Коробка від кута At. Порожниста має стіни в один блок, поверхи й вікна.
    private void Box(Part p, Frame f)
    {
        (int w, int h, int d) = (p.Size![0], p.Size[1], p.Size[2]);
        int storey = p.Floors > 0 ? Math.Max(3, h / p.Floors) : h;
        for (int x = 0; x < w; x++)
        {
            for (int z = 0; z < d; z++)
            {
                bool edgeX = x == 0 || x == w - 1, edgeZ = z == 0 || z == d - 1, wall = edgeX || edgeZ, corner = edgeX && edgeZ;
                for (int y = 0; y < h; y++)
                {
                    if (p.Hollow && !wall)
                    {
                        Put(f, x, y, z, p.Floors > 0 && y % storey == 0 && y / storey < p.Floors ? "floor" : "air");
                        continue;
                    }

                    bool window = p.Windows is not null && wall && !corner && y % storey == storey / 2 && (edgeX ? z : x) % p.Every == p.Every / 2 && h > 3;
                    Put(f, x, y, z, window ? p.Windows! : corner && p.Trim is not null ? p.Trim : p.Block, edgeX && w > 1 ? 1 : 0);
                }

                if (p.Hollow && p.Floors > 0) Put(f, x, h, z, p.Trim ?? p.Block);
                if (p.Crenel && wall && (x + z) % 2 == 0) Put(f, x, h + (p.Hollow && p.Floors > 0 ? 1 : 0), z, "merlon");
                if (p.Foot && f.Dir >= 0 && p.Block != "air" && (wall || !p.Hollow)) Foot(f, x, z, p.Block);
            }
        }

        if (p.Door is not null)
        {
            for (int y = 1; y <= 3; y++) Put(f, w / 2, y, d - 1, "air");
            if (w % 2 == 0) for (int y = 1; y <= 3; y++) Put(f, w / 2 - 1, y, d - 1, "air");
        }
    }

    private void Tower(Part p, Frame f)
    {
        double rr = (p.R + 0.35) * (p.R + 0.35), inner = (p.R - p.Thick + 0.35) * (p.R - p.Thick + 0.35);
        int storey = p.Floors > 0 ? Math.Max(3, p.H / p.Floors) : 6;
        for (int x = -p.R - 1; x <= p.R + 1; x++)
        {
            for (int z = -p.R - 1; z <= p.R + 1; z++)
            {
                double d = x * x + z * z;
                if (d <= rr)
                {
                    bool wall = !p.Hollow || d > inner;
                    for (int y = 0; y < p.H; y++)
                    {
                        bool window = p.Windows is not null && wall && y % storey == storey / 2 && (Math.Abs(x) == p.R && z == 0 || Math.Abs(z) == p.R && x == 0);
                        Put(f, x, y, z, window ? p.Windows! : wall ? p.Block : y % storey == 0 ? "floor" : "air", x == 0 ? 0 : 1);
                    }

                    Put(f, x, p.H, z, p.Trim ?? p.Block);
                    if (p.Foot && wall) Foot(f, x, z, p.Block);
                }

                // Верх трохи ширший за стовбур, як на замкових вежах.
                double lip = (p.R + 1.35) * (p.R + 1.35);
                if (p.Crenel && d <= lip && d > (p.R + 0.35) * (p.R + 0.35))
                {
                    Put(f, x, p.H - 1, z, p.Trim ?? p.Block);
                    Put(f, x, p.H, z, p.Trim ?? p.Block);
                    if ((x + z) % 2 == 0) Put(f, x, p.H + 1, z, "merlon");
                }
            }
        }

        if (p.Hollow)
        {
            // Гвинтові сходи: по блоку на рівень уздовж стіни.
            for (int y = 1; y < p.H; y++)
            {
                double angle = y * 0.75, r = Math.Max(1, p.R - p.Thick);
                Put(f, (int)Math.Round(Math.Cos(angle) * r), y, (int)Math.Round(Math.Sin(angle) * r), "step");
            }

            for (int y = 1; y <= 2; y++) for (int t = 0; t < p.Thick + 1; t++) Put(f, 0, y, p.R - t, "air");
        }
    }

    private void Round(Part p, Frame f, Func<int, int, double> radius)
    {
        int h = Math.Max(1, p.H);
        for (int y = 0; y < h; y++)
        {
            double r = radius(h, y), next = y + 1 < h ? radius(h, y + 1) : -1;
            for (int x = -p.R - 2; x <= p.R + 2; x++)
            {
                for (int z = -p.R - 2; z <= p.R + 2; z++)
                {
                    double d = Math.Sqrt(x * x + z * z);
                    if (d > r + 0.3) continue;
                    bool shell = d > r - 1.4 || d > next - 1.1;
                    if (shell) Put(f, x, y, z, p.Block);
                    else if (p.Hollow) Put(f, x, y, z, "air");
                }
            }
        }

        if (p.Trim is not null) Put(f, 0, h, 0, p.Trim);
    }

    private static Func<int, int, double> OnionRadius(int r) => (h, y) =>
    {
        double t = (double)y / h;
        // Цибулина: ширша за барабан на чверті висоти, тоді стягується у вістря.
        return t < 0.45 ? r * (0.82 + 0.33 * Math.Sin(t / 0.45 * Math.PI)) : r * 0.82 * Math.Pow(Math.Max(0, 1 - (t - 0.45) / 0.55), 1.35);
    };

    private void Pyramid(Part p, Frame f)
    {
        (int w, int d) = (p.Size![0], p.Size[1]);
        int h = Math.Max(1, p.H);
        double half = Math.Min(w, d) / 2.0;
        for (int y = 0; y < h; y++)
        {
            int inset = (int)(y * half / h), nextInset = (int)((y + 1) * half / h);
            for (int x = inset; x < w - inset; x++)
            {
                for (int z = inset; z < d - inset; z++)
                {
                    bool shell = x <= nextInset || z <= nextInset || x >= w - 1 - nextInset || z >= d - 1 - nextInset || y == h - 1;
                    if (shell) Put(f, x, y, z, p.Block);
                    else if (p.Hollow) Put(f, x, y, z, "air");
                }
            }
        }

        if (p.Trim is not null) Put(f, w / 2, h, d / 2, p.Trim);
    }

    /// <summary>Двосхилий дах із гребенем уздовж z. Схили нависають на блок, фронтони закриті.</summary>
    public void Gable(Frame f, int w, int d, int pitch, string block, string? decor, string gableWall = "facade")
    {
        string slope = block + "_slope";
        int half = (w + 1) / 2;
        for (int step = 0; step <= half; step++)
        {
            int left = step - 1, right = w - step;
            if (left > right) break;
            for (int up = 0; up < pitch; up++)
            {
                int y = step * pitch + up;
                for (int z = -1; z <= d; z++)
                {
                    bool last = up == pitch - 1;
                    if (left == right) Put(f, left, y, z, block);
                    else
                    {
                        Put(f, left, y, z, last ? slope : block, 1);
                        Put(f, right, y, z, last ? slope : block, 3);
                    }
                }

                for (int x = left + 1; x < right; x++)
                {
                    for (int z = 0; z < d; z++) Put(f, x, y, z, z == 0 || z == d - 1 ? gableWall : "air");
                }
            }

            if (left >= right - 1 && decor is not null)
            {
                for (int z = 0; z <= d; z += 2) Put(f, left, (step + 1) * pitch, z, decor);
            }
        }
    }

    // Ствол 3×3 із драбиною на північній стіні. Рівень дна рахуємо від моря, щоб усі входи сходилися з підземним шаром.
    private void Shaft(Part p, Frame f)
    {
        int bottom = p.H - SeaLevel, depth = f.Y - bottom;
        if (depth < 8) return;
        int room = Math.Max(3, p.R);
        for (int x = -room - 1; x <= room + 1; x++)
        {
            for (int z = -room - 1; z <= room + 1; z++)
            {
                bool wall = Math.Abs(x) > room || Math.Abs(z) > room;
                for (int y = 0; y <= 6; y++) Put(f, x, y - depth, z, wall || y is 0 or 6 ? p.Block : "air");
            }
        }

        for (int y = 1; y <= depth; y++)
        {
            for (int x = -2; x <= 2; x++)
            {
                for (int z = -2; z <= 2; z++)
                {
                    bool wall = Math.Abs(x) == 2 || Math.Abs(z) == 2;
                    if (wall && y <= 6) continue;
                    if (wall && y == depth) continue;
                    Put(f, x, y - depth, z, wall ? p.Block : "air");
                }
            }

            Put(f, 0, y - depth, -2, p.Block);
            Put(f, 0, y - depth, -1, "ladder", 2);
            if (y % 12 == 0 && y < depth - 2) Put(f, 1, y - depth, 1, "lamp");
        }

        Put(f, 2, 5 - depth, 2, "lamp");
        (int ax, int ay, int az) = f.Map(0, 1 - depth, room - 1);
        Anchors.Add(new SettlementAnchor("UnderwayEntranceAnchor", ax, ay, az, null, p.H));
    }

    // Отвір із напівкруглим або стрілчастим верхом. At це середина низу, арка веде вздовж z.
    private void Arch(Part p, Frame f)
    {
        double half = p.Width / 2.0;
        int side = (p.Width + 1) / 2 + 1;
        for (int x = -side; x <= side; x++)
        {
            for (int y = 0; y <= p.H + 1; y++)
            {
                double spring = p.H - half * (p.Pitch == 2 ? 1.6 : 1), over = Math.Max(0, y - spring);
                double reach = over <= 0 ? half : p.Pitch == 2 ? half * (1 - over / (half * 1.6)) : Math.Sqrt(Math.Max(0, half * half - over * over));
                bool open = Math.Abs(x) < reach + 0.01 && y < p.H, frame = !open && Math.Abs(x) < reach + 1.2 && y <= p.H;
                for (int z = 0; z < Math.Max(1, p.Thick); z++)
                {
                    if (open) Put(f, x, y, z, "air");
                    else if (frame && p.Trim is not null) Put(f, x, y, z, p.Trim);
                }
            }
        }
    }

    private void Stairs(Part p, Frame f)
    {
        for (int i = 0; i < p.H; i++)
        {
            for (int x = 0; x < p.Width; x++)
            {
                Put(f, x, i, -i, "step");
                for (int up = 1; up <= 3; up++) Put(f, x, i + up, -i, "air");
                if (p.Foot) Foot(f.Move(0, i, 0, 0), x, -i, p.Block);
            }
        }
    }

    private void Line(Part p, Frame f)
    {
        (int tx, int ty, int tz) = (p.To![0], p.To[1], p.To[2]);
        int steps = Math.Max(1, Math.Max(Math.Abs(tx), Math.Max(Math.Abs(ty), Math.Abs(tz))));
        bool alongX = Math.Abs(tx) >= Math.Abs(tz);
        for (int i = 0; i <= steps; i++)
        {
            double t = (double)i / steps;
            int x = (int)Math.Round(tx * t), z = (int)Math.Round(tz * t), y = (int)Math.Round(ty * t + p.Arc * 4 * t * (1 - t));
            for (int w = 0; w < p.Width; w++)
            {
                int offset = w - p.Width / 2, px = alongX ? x : x + offset, pz = alongX ? z + offset : z;
                for (int k = 0; k < p.Thick; k++) Put(f, px, y - k, pz, p.Block, alongX ? 1 : 0);
                if (p.Sides && (w == 0 || w == p.Width - 1)) Put(f, px, y + 1, pz, p.Trim ?? "rail", alongX ? 1 : 0);
                else if (p.Sides) for (int up = 1; up <= 3; up++) Put(f, px, y + up, pz, "air");
            }
        }
    }

    private void Ring(Part p, Frame f)
    {
        int outer = p.R + p.Width;
        for (int x = -outer; x <= outer; x++)
        {
            for (int z = -outer; z <= outer; z++)
            {
                double d = Math.Sqrt(x * x + z * z);
                if (d > p.R + 0.35 || d <= p.R - p.Width + 0.35) continue;
                for (int y = 0; y < Math.Max(1, p.H); y++) Put(f, x, y, z, p.Block);
                if (p.Crenel && (x + z) % 2 == 0) Put(f, x, Math.Max(1, p.H), z, "merlon");
                if (p.Foot && p.Block != "air") Foot(f, x, z, p.Block);
            }
        }
    }

    private void Figure(Part p, Frame f)
    {
        Figure figure = catalog.Figure(p.Id!);
        int d = figure.Layers[0].Length, w = figure.Layers[0][0].Length;
        for (int y = 0; y < figure.Layers.Count; y++)
        {
            for (int z = 0; z < d; z++)
            {
                for (int x = 0; x < w; x++)
                {
                    char mark = figure.Layers[y][z][x];
                    if (mark is '.' or ' ') continue;
                    string role = figure.Legend[mark.ToString()];
                    if (role == "body") role = p.Block;
                    else if (role == "trim") role = p.Trim ?? p.Block;
                    for (int i = 0; i < p.Scale * p.Scale * p.Scale; i++)
                    {
                        Put(f, (x * p.Scale) + (i % p.Scale) - (w * p.Scale / 2), y * p.Scale + i / p.Scale % p.Scale,
                            (z * p.Scale) + (i / p.Scale / p.Scale) - (d * p.Scale / 2), role);
                    }

                    if (y == 0 && p.Foot) Foot(f, x * p.Scale - w * p.Scale / 2, z * p.Scale - d * p.Scale / 2, role);
                }
            }
        }
    }

    // Настил рівний, а бики спускаються до землі або дна через кожні Every блоків.
    private void Viaduct(Part p, Frame f)
    {
        (int tx, int tz) = (p.To![0], p.To[2]);
        bool alongX = Math.Abs(tx) >= Math.Abs(tz);
        int length = Math.Max(Math.Abs(tx), Math.Abs(tz)), half = p.Width / 2, every = Math.Max(6, p.Every);
        for (int i = 0; i <= length; i++)
        {
            int along = i % every, toPier = Math.Min(along, every - along);
            int y = (int)Math.Round((double)p.To[1] * i / length), next = (int)Math.Round((double)p.To[1] * Math.Min(i + 1, length) / length), last = (int)Math.Round((double)p.To[1] * Math.Max(i - 1, 0) / length);
            for (int w = -half; w <= half; w++)
            {
                int x = alongX ? Math.Sign(tx) * i : (int)Math.Round((double)tx * i / length) + w;
                int z = alongX ? (int)Math.Round((double)tz * i / length) + w : Math.Sign(tz) * i;
                bool rail = Math.Abs(w) == half;
                Put(f, x, y, z, rail ? p.Block : p.Trim ?? "paving");
                for (int up = 1; up <= 4; up++) Put(f, x, y + up, z, rail && up == 1 ? p.Block : rail && up == 2 && i % 2 == 0 ? "merlon" : "air");
                if (!rail && Math.Max(next, last) > y) Put(f, x, y + 1, z, "slab");

                // Арка під настилом: товща біля бика й тонка посередині прогону.
                int drop = 1 + (int)Math.Max(0, every / 2 - Math.Sqrt(Math.Max(0, every * every / 4.0 - Math.Pow(every / 2.0 - toPier, 2))));
                for (int k = 1; k <= drop; k++) Put(f, x, y - k, z, p.Block);
                if (toPier <= 1)
                {
                    (int wx, int wy, int wz) = f.Map(x, y - drop, z);
                    int floor = ground(wx, wz);
                    for (int below = wy - 1; below >= floor - 1; below--) canvas.Set(wx, below, wz, materials.Resolve(p.Block));
                }
            }
        }
    }

    private void Tree(Part p, Frame f, int salt)
    {
        // Стовбур, що розширюється до коріння, гілки та кілька плескатих крон.
        for (int y = 0; y < p.H; y++)
        {
            double t = (double)y / p.H, r = p.R * (1 - 0.55 * t) + p.R * 0.9 * Math.Pow(Math.Max(0, 1 - t * 5), 2);
            int limit = (int)r + 1;
            for (int x = -limit; x <= limit; x++)
            {
                for (int z = -limit; z <= limit; z++)
                {
                    double angle = Math.Atan2(z, x), bark = r + 0.18 * p.R * Math.Sin(angle * 5 + y * 0.12);
                    double d = Math.Sqrt(x * x + z * z);
                    if (d > bark) continue;
                    if (p.Hollow && y > 0 && y < p.H * 0.6 && d < bark - Math.Max(2, p.R * 0.3)) Put(f, x, y, z, y % 6 == 0 ? "floor" : "air");
                    else Put(f, x, y, z, p.Block);
                    if (y == 0) Foot(f, x, z, p.Block);
                }
            }
        }

        int roots = Math.Max(4, p.R);
        for (int i = 0; i < roots; i++)
        {
            double angle = 2 * Math.PI * (i + Noise.Unit(i, salt, seed)) / roots, reach = p.R * (2.2 + Noise.Unit(i, salt + 1, seed));
            for (double s = p.R; s < reach; s += 0.5)
            {
                double t = (s - p.R) / (reach - p.R);
                int x = (int)Math.Round(Math.Cos(angle + t * 0.4) * s), z = (int)Math.Round(Math.Sin(angle + t * 0.4) * s);
                int y = (int)Math.Round(p.R * 0.9 * Math.Sin(Math.PI * Math.Min(1, 0.25 + t)) * (1 - t * 0.4));
                for (int k = 0; k < Math.Max(1, p.R / 4); k++)
                {
                    Put(f, x, y + k, z, p.Block);
                    Put(f, x + 1, y + k, z, p.Block);
                }
            }
        }

        string leaves = p.Trim ?? "leaves";
        int crown = p.Scale > 1 ? p.Scale : p.R * 3;
        Blob(f, 0, p.H, 0, crown, crown * 0.42, leaves, salt);
        for (int i = 0; i < 7; i++)
        {
            double angle = 2 * Math.PI * (i + 0.5 * Noise.Unit(i, salt + 2, seed)) / 7, reach = crown * (0.75 + 0.35 * Noise.Unit(i, salt + 3, seed));
            int level = (int)(p.H * (0.62 + 0.3 * Noise.Unit(i, salt + 4, seed)));
            for (double s = 0; s < reach; s += 0.7)
            {
                int bx = (int)Math.Round(Math.Cos(angle) * s), bz = (int)Math.Round(Math.Sin(angle) * s), by = level + (int)(s * 0.35);
                Put(f, bx, by, bz, p.Block);
                if (s < reach * 0.6) Put(f, bx, by + 1, bz, p.Block);
            }

            Blob(f, (int)(Math.Cos(angle) * reach), level + (int)(reach * 0.35), (int)(Math.Sin(angle) * reach), crown * 0.55, crown * 0.26, leaves, salt + i);
        }
    }

    private void Blob(Frame f, int cx, int cy, int cz, double r, double h, string role, int salt)
    {
        int limit = (int)r + 1, tall = (int)h + 1;
        for (int x = -limit; x <= limit; x++)
        {
            for (int z = -limit; z <= limit; z++)
            {
                for (int y = -tall / 2; y <= tall; y++)
                {
                    double d = (x * x + z * z) / (r * r) + y * y / (h * h) * (y < 0 ? 3 : 1);
                    // Лише оболонка: усередині листя не видно, а пам'ять і світло дорожчі.
                    if (d > 1 - 0.25 * Noise.Unit(x + salt, z * 31 + y, seed) || d < 0.45) continue;
                    (int wx, int wy, int wz) = f.Map(cx + x, cy + y, cz + z);
                    if (!canvas.IsSolid(wx, wy, wz)) canvas.Set(wx, wy, wz, materials.Resolve(role));
                }
            }
        }
    }

    // Ребра стоять поперек осі z і змикаються вгорі.
    private void Ribs(Part p, Frame f)
    {
        for (double angle = 0; angle <= Math.PI; angle += 0.6 / Math.Max(p.R, p.H))
        {
            int x = (int)Math.Round(Math.Cos(angle) * p.R), y = (int)Math.Round(Math.Pow(Math.Sin(angle), 0.8) * p.H);
            for (int w = 0; w < p.Width; w++)
            {
                Put(f, x, y, w, p.Block);
                if (p.Thick > 1) Put(f, x + (x > 0 ? 1 : -1), y, w, p.Block);
            }
        }

        if (p.Trim is not null) for (int w = 0; w < p.Width; w++) Put(f, 0, p.H + 1, w, p.Trim);
    }

    private void Scatter(Part p, Frame f, int salt)
    {
        for (int i = 0; i < p.H; i++)
        {
            double angle = 2 * Math.PI * Noise.Unit(i, salt, seed + 1), r = p.R * Math.Sqrt(Noise.Unit(i, salt, seed + 2));
            (int x, _, int z) = f.Map((int)(Math.Cos(angle) * r), 0, (int)(Math.Sin(angle) * r));
            int y = ground(x, z) + 1;
            if (y < 0 || canvas.IsSolid(x, y, z)) continue;
            int turn = (int)(Noise.Hash(i, salt, seed + 3) & 3);
            if (p.Id is not null) Paint(catalog.Prefab(p.Id).Parts, new Frame(x, y, z, turn));
            else canvas.Set(x, y, z, materials.Resolve(p.Block, turn));
        }
    }
}
