using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Вісь одного тракту з roads_splines.json. Точки в блоках від центру карти, крива крізь них та сама, що в річок.</summary>
public sealed record RoadSplineData(string From, string To, int Width, IReadOnlyList<double[]> Points);

/// <param name="Size">Сторона карти, для якої прокладено тракти. На іншій карті вони рахуються заново.</param>
public sealed record RoadSplines(int Version, double Size, IReadOnlyList<RoadSplineData> Roads)
{
    public const string FileName = "roads_splines.json";
}

/// <summary>
/// Один прокладений тракт. Вісь легка й лежить у пам'яті завжди, а профіль через блок рахується,
/// коли хтось підійшов до дороги, і зникає, коли пам'ять потрібна для іншого.
/// </summary>
public sealed class VectorRoadSpline
{
    private readonly Func<IReadOnlyList<double[]>, PathProfile> survey;
    private readonly WeakReference<PathProfile?> profile = new(null);

    public VectorRoadSpline(string from, string to, int width, string styleCity, IReadOnlyList<double[]> controls, Func<IReadOnlyList<double[]>, PathProfile> survey)
    {
        (From, To, Width, StyleCity, Controls, this.survey) = (from, to, width, styleCity, controls, survey);
        Line = [.. VectorHydrologySpline.Smooth([.. controls.Select(p => (p[0], p[1]))]).Select(p => new[] { p.X, p.Z })];
        Starts = new int[Line.Count];
        for (int i = 1; i < Line.Count; i++)
        {
            double dx = Line[i][0] - Line[i - 1][0], dz = Line[i][1] - Line[i - 1][1], length = Math.Sqrt(dx * dx + dz * dz);
            Length += length;
            // Стільки ж точок на відрізок ставить PathProfile.
            Starts[i] = Starts[i - 1] + Math.Max(1, (int)Math.Ceiling(length));
        }
    }

    public string From { get; }

    public string To { get; }

    public int Width { get; }

    public string StyleCity { get; }

    /// <summary>Опорні точки, які зберігаються у файлі.</summary>
    public IReadOnlyList<double[]> Controls { get; }

    public IReadOnlyList<double[]> Line { get; }

    /// <summary>Номер точки профілю на початку кожного відрізка осі.</summary>
    public int[] Starts { get; }

    public double Length { get; }

    public int SampleCount => Starts[^1] + 1;

    public bool IsHighway => Width >= RoadNetwork.HighwayWidth;

    public PathProfile Path
    {
        get
        {
            if (profile.TryGetTarget(out PathProfile? ready)) return ready;
            lock (profile)
            {
                if (profile.TryGetTarget(out ready)) return ready;
                ready = survey(Line);
                profile.SetTarget(ready);
                return ready;
            }
        }
    }

    /// <summary>Точка осі за номером точки профілю, без самого профілю.</summary>
    public (double X, double Z) At(int sample)
    {
        int i = Array.BinarySearch(Starts, Math.Clamp(sample, 0, Starts[^1]));
        if (i < 0) i = ~i - 1;
        if (i >= Line.Count - 1) return (Line[^1][0], Line[^1][1]);
        double t = (double)(sample - Starts[i]) / (Starts[i + 1] - Starts[i]);
        return (Line[i][0] + (Line[i + 1][0] - Line[i][0]) * t, Line[i][1] + (Line[i + 1][1] - Line[i][1]) * t);
    }
}

/// <summary>
/// Мережа трактів. Великі тракти прокладено заздалегідь (roads_splines.json), а чого там немає або що застаріло,
/// знаходить найдешевший шлях сіткою в обхід моря й круч. Кожен чанк знає лише відрізки поруч із собою.
/// </summary>
public sealed class RoadNetwork : IRoadGround
{
    public const int HighwayWidth = 6, TrackWidth = 4;

    /// <summary>Висота полотна над водою посеред мосту. Арка тонша за два блоки, тож кораблям лишається щонайменше вісім.</summary>
    public const double Clearance = 11;

    private const int Chunk = 32, MilestoneStep = 480, KeptProfiles = 12;
    private const double Shoulder = 12, MaxSlope = 0.34;

    /// <summary>Довший шматок моря дорога не перетинає: великий тракт долає затоку віадуком, сільська стежка ні.</summary>
    private const int MaxSea = 60, MaxHighwaySea = 340;

    private readonly Dictionary<(int, int), List<(int Road, int Segment)>> index = [];
    private readonly Queue<PathProfile> recent = new();

    private RoadNetwork(IReadOnlyList<VectorRoadSpline> roads, IReadOnlyList<string> cutOff)
    {
        (Roads, CutOff) = (roads, cutOff);
        const double reach = HighwayWidth / 2.0 + Shoulder;
        for (int r = 0; r < roads.Count; r++)
        {
            IReadOnlyList<double[]> line = roads[r].Line;
            for (int i = 0; i + 1 < line.Count; i++)
            {
                double[] a = line[i], b = line[i + 1];
                for (int cx = ChunkOf(Math.Min(a[0], b[0]) - reach); cx <= ChunkOf(Math.Max(a[0], b[0]) + reach); cx++)
                {
                    for (int cz = ChunkOf(Math.Min(a[1], b[1]) - reach); cz <= ChunkOf(Math.Max(a[1], b[1]) + reach); cz++)
                    {
                        if (Project(a, b, cx * Chunk + 16, cz * Chunk + 16).Distance > reach + 23) continue;
                        if (!index.TryGetValue((cx, cz), out List<(int, int)>? list)) index[(cx, cz)] = list = new(2);
                        list.Add((r, i));
                    }
                }
            }
        }
    }

    public IReadOnlyList<VectorRoadSpline> Roads { get; }

    /// <summary>Поселення за морем, куди тракту немає.</summary>
    public IReadOnlyList<string> CutOff { get; }

    /// <summary>Скільки доріг довелося прокладати під час завантаження, бо файл їх не має.</summary>
    public int Traced { get; private init; }

    public static RoadNetwork Create(OldWorldTerrainEngine terrain, IReadOnlyList<SettlementSite> sites, RoadSplines? stored = null)
    {
        Dictionary<string, SettlementSite> byId = sites.ToDictionary(s => s.Id);
        double size = terrain.Projection.Size;
        Dictionary<(string, string), RoadSplineData> known = stored is not null && Math.Abs(stored.Size - size) < 1
            ? stored.Roads.ToDictionary(r => (r.From, r.To)) : [];
        bool grand = size > 100000;
        int smoothing = grand ? 40 : 16, traced = 0;
        PathFinder? finder = null;
        RoadNetwork? network = null;
        List<VectorRoadSpline> roads = [];
        List<string> cutOff = [];
        foreach (AtlasRoad link in terrain.Atlas.Roads.Where(r => byId.ContainsKey(r.From) && byId.ContainsKey(r.To)))
        {
            Add(byId[link.From], byId[link.To], HighwayWidth, grand ? 220 : size / 400);
        }

        foreach (AtlasVillage village in terrain.Atlas.Villages.Where(v => byId.ContainsKey(v.Id) && byId.ContainsKey(v.Parent)))
        {
            if (!Add(byId[village.Parent], byId[village.Id], TrackWidth, 16)) cutOff.Add(village.Id);
        }

        network = new RoadNetwork(roads, cutOff) { Traced = traced };
        return network;

        PathProfile Survey(IReadOnlyList<double[]> line)
        {
            var path = new PathProfile(line, terrain.HeightAt, Clearance, MaxSlope, smoothing);
            network?.Keep(path);
            return path;
        }

        bool Add(SettlementSite from, SettlementSite to, int width, double cell)
        {
            double[] start = from.RoadPointTowards(to), end = to.RoadPointTowards(from);
            if (known.TryGetValue((from.Id, to.Id), out RoadSplineData? data) && data.Width == width && Close(data.Points[0], start) && Close(data.Points[^1], end))
            {
                roads.Add(new VectorRoadSpline(from.Id, to.Id, width, from.MaterialCity, data.Points, Survey));
                return true;
            }

            traced++;
            finder ??= new PathFinder(terrain, sites);
            if (finder.Find(start, end, cell) is not { } controls) return false;
            var road = new VectorRoadSpline(from.Id, to.Id, width, from.MaterialCity, controls, Survey);
            PathProfile path = road.Path;
            int sea = 0, longest = 0;
            for (int i = 0; i < path.Bridge.Length; i++)
            {
                bool open = path.Bridge[i] && !terrain.Hydrology.IsRiver(path.Points[i].X, path.Points[i].Z);
                sea = open ? sea + 1 : 0;
                longest = Math.Max(longest, sea);
            }

            if (longest > (width == HighwayWidth ? MaxHighwaySea : MaxSea)) return false;
            roads.Add(road);
            return true;
        }

        static bool Close(double[] a, double[] b) => Math.Abs(a[0] - b[0]) < 1.5 && Math.Abs(a[1] - b[1]) < 1.5;
    }

    /// <summary>Дані для roads_splines.json.</summary>
    public RoadSplines ToSplines(double size) => new(1, size, [.. Roads.Select(r => new RoadSplineData(r.From, r.To, r.Width,
        [.. r.Controls.Select(p => new[] { Math.Round(p[0], 1), Math.Round(p[1], 1) })]))]);

    public (double Deck, double Weight)? DeckNear(double x, double z)
    {
        if (Nearest(x, z) is not { } hit) return null;
        double edge = hit.Distance - hit.Road.Width / 2.0;
        if (edge >= Shoulder) return null;
        PathProfile path = hit.Road.Path;
        // Перед мостом земля не лізе вгору за насипом: там уже кам'яна рампа.
        return path.Bridge[hit.Sample] ? null : (path.Deck[hit.Sample], 1 - Noise.Smooth(0.8, Shoulder, edge));
    }

    /// <summary>Найближчий тракт у межах узбіччя. Профілю не чіпає, тому дешево.</summary>
    public (VectorRoadSpline Road, int Sample, double Distance)? Nearest(double x, double z)
    {
        if (!index.TryGetValue((ChunkOf(x), ChunkOf(z)), out List<(int, int)>? near)) return null;
        double best = double.MaxValue, bestAlong = 0;
        (int Road, int Segment) hit = default;
        foreach ((int road, int segment) in near)
        {
            (double distance, double along) = Project(Roads[road].Line[segment], Roads[road].Line[segment + 1], x, z);
            if (distance < best) (best, bestAlong, hit) = (distance, along, (road, segment));
        }

        VectorRoadSpline found = Roads[hit.Road];
        return (found, found.Starts[hit.Segment] + (int)Math.Round(bestAlong * (found.Starts[hit.Segment + 1] - found.Starts[hit.Segment])), best);
    }

    /// <summary>Малює всі тракти одного чанка.</summary>
    /// <param name="put">Дорога, координати й роль матеріалу.</param>
    public void Paint(int chunkX, int chunkZ, Func<int, int, int> ground, Action<VectorRoadSpline, int, int, int, string> put)
    {
        if (!index.TryGetValue((chunkX, chunkZ), out List<(int Road, int Segment)>? near)) return;
        foreach (IGrouping<int, (int Road, int Segment)> group in near.GroupBy(n => n.Road).OrderBy(g => g.Key))
        {
            VectorRoadSpline road = Roads[group.Key];
            double reach = road.Width / 2.0 + 2;
            int[] samples = [.. group.SelectMany(g => Enumerable.Range(road.Starts[g.Segment], road.Starts[g.Segment + 1] - road.Starts[g.Segment] + 1)).Distinct().Where(Inside).Order()];
            if (samples.Length == 0) continue;
            PathProfile path = road.Path;
            PathPainter.Paint(path, road.Width, ground, Put, "road", null, samples);
            foreach (int sample in samples.Where(s => s % MilestoneStep == 60 && !path.Bridge[s] && s + 1 < path.Points.Count))
            {
                ((double x, double z), (double nx, double nz)) = (path.Points[sample], path.Points[sample + 1]);
                (int mx, int mz) = ((int)Math.Round(x - (nz - z) * (road.Width / 2.0 + 1.5)), (int)Math.Round(z + (nx - x) * (road.Width / 2.0 + 1.5)));
                Put(mx, ground(mx, mz) + 1, mz, "milestone");
            }

            bool Inside(int sample)
            {
                (double x, double z) = road.At(sample);
                return x >= chunkX * Chunk - reach && x < (chunkX + 1) * Chunk + reach && z >= chunkZ * Chunk - reach && z < (chunkZ + 1) * Chunk + reach;
            }

            void Put(int x, int y, int z, string role)
            {
                if (x >> 5 == chunkX && z >> 5 == chunkZ) put(road, x, y, z, role);
            }
        }
    }

    // Останні профілі тримаємо міцно, інакше збирач сміття змусив би рахувати ту саму дорогу щокілька чанків.
    private void Keep(PathProfile path)
    {
        lock (recent)
        {
            recent.Enqueue(path);
            if (recent.Count > KeptProfiles) recent.Dequeue();
        }
    }

    private static (double Distance, double Along) Project(double[] a, double[] b, double x, double z)
    {
        double dx = b[0] - a[0], dz = b[1] - a[1], square = dx * dx + dz * dz;
        double t = square <= 0 ? 0 : Math.Clamp(((x - a[0]) * dx + (z - a[1]) * dz) / square, 0, 1), ex = x - a[0] - dx * t, ez = z - a[1] - dz * t;
        return (Math.Sqrt(ex * ex + ez * ez), t);
    }

    private static int ChunkOf(double value) => (int)Math.Floor(value / Chunk);

    /// <summary>A* сіткою. Дорого коштують море, круті схили, річки й чужі міста.</summary>
    private sealed class PathFinder(OldWorldTerrainEngine terrain, IReadOnlyList<SettlementSite> sites)
    {
        private readonly Dictionary<(double, int, int), (double Height, double Toll)> known = [];

        public IReadOnlyList<double[]>? Find(double[] start, double[] end, double cell)
        {
            (int X, int Z) from = ((int)Math.Round(start[0] / cell), (int)Math.Round(start[1] / cell)), to = ((int)Math.Round(end[0] / cell), (int)Math.Round(end[1] / cell));
            var queue = new PriorityQueue<(int X, int Z), double>();
            Dictionary<(int, int), double> cost = new() { [from] = 0 };
            Dictionary<(int, int), (int X, int Z)> back = [];
            queue.Enqueue(from, 0);
            while (queue.TryDequeue(out (int X, int Z) at, out _))
            {
                if (at == to) break;
                if (cost.Count > 600000) return null;
                (double height, _) = Look(cell, at.X, at.Z);
                for (int dx = -1; dx <= 1; dx++)
                {
                    for (int dz = -1; dz <= 1; dz++)
                    {
                        if (dx == 0 && dz == 0) continue;
                        (int X, int Z) next = (at.X + dx, at.Z + dz);
                        (double nextHeight, double toll) = Look(cell, next.X, next.Z);
                        double length = dx != 0 && dz != 0 ? 1.414 : 1, slope = Math.Abs(nextHeight - height) / (cell * length);
                        double total = cost[at] + length * (1 + slope * 9 + toll);
                        if (cost.TryGetValue(next, out double before) && before <= total) continue;
                        cost[next] = total;
                        back[next] = at;
                        double left = Math.Sqrt((next.X - to.X) * (next.X - to.X) + (next.Z - to.Z) * (next.Z - to.Z));
                        queue.Enqueue(next, total + left);
                    }
                }
            }

            if (from != to && !back.ContainsKey(to)) return null;
            List<(double, double)> line = [(end[0], end[1])];
            int step = 0;
            for ((int X, int Z) at = to; at != from; at = back[at])
            {
                // Кожна друга точка: крива виходить плавна, без сходинок сітки.
                if (step++ % 2 != 1 || !Far(at, start) || !Far(at, end)) continue;
                line.Add(terrain.Passes.SnapToAxis(at.X * cell, at.Z * cell, cell * 0.9) ?? (at.X * cell, at.Z * cell));
            }

            line.Add((start[0], start[1]));
            line.Reverse();
            return [.. line.Select(p => new[] { p.Item1, p.Item2 })];

            bool Far((int X, int Z) at, double[] point) => Math.Abs(at.X * cell - point[0]) + Math.Abs(at.Z * cell - point[1]) > cell * 1.4;
        }

        private (double Height, double Toll) Look(double cell, int x, int z)
        {
            if (known.TryGetValue((cell, x, z), out (double, double) value)) return value;
            (double bx, double bz) = (x * cell, z * cell);
            // Ущелина вужча за клітинку сітки, тож без підказки тракт поліз би через хребет.
            if (terrain.Passes.FloorNear(bx, bz, cell * 0.75) is { } floor) return known[(cell, x, z)] = (floor, 0);
            double height = terrain.HeightAt(bx, bz), toll = Noise.Smooth(20, 70, height) * 2;
            if (terrain.Hydrology.NearestBank(bx, bz) is { } bank && bank.Distance < cell * 0.5) toll += 5;
            else if (height < 1) toll += 60;
            foreach (SettlementSite site in sites)
            {
                double d = (site.X - bx) * (site.X - bx) + (site.Z - bz) * (site.Z - bz), near = site.Plan.Radius;
                if (d < near * near) toll += 12;
            }

            return known[(cell, x, z)] = (Math.Max(height, 0), toll);
        }
    }
}
