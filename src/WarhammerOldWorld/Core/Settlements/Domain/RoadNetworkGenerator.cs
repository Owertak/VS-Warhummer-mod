using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Один прокладений тракт між двома поселеннями.</summary>
public sealed record Road(string From, string To, int Width, string StyleCity, PathProfile Path);

/// <summary>
/// Прокладає тракти: найдешевший шлях сіткою в обхід моря й круч, далі плавна крива та мости через річки.
/// Готова мережа знає, який шматок дороги лежить у кожному чанку.
/// </summary>
public sealed class RoadNetwork : IRoadGround
{
    private const int Chunk = 32, HighwayWidth = 6, TrackWidth = 4;
    private const double Shoulder = 9, Clearance = 9, MaxSlope = 0.34;
    private const int Smoothing = 16;

    /// <summary>Довший шматок моря дорога не перетинає.</summary>
    private const int MaxSea = 60;

    private readonly Dictionary<(int, int), List<(int Road, int Sample)>> index = [];

    private RoadNetwork(IReadOnlyList<Road> roads, IReadOnlyList<string> cutOff)
    {
        (Roads, CutOff) = (roads, cutOff);
        double reach = HighwayWidth / 2.0 + Shoulder;
        for (int r = 0; r < roads.Count; r++)
        {
            for (int i = 0; i < roads[r].Path.Points.Count; i++)
            {
                (double x, double z) = roads[r].Path.Points[i];
                for (int cx = ChunkOf(x - reach); cx <= ChunkOf(x + reach); cx++)
                {
                    for (int cz = ChunkOf(z - reach); cz <= ChunkOf(z + reach); cz++)
                    {
                        if (!index.TryGetValue((cx, cz), out List<(int, int)>? list)) index[(cx, cz)] = list = [];
                        list.Add((r, i));
                    }
                }
            }
        }
    }

    public IReadOnlyList<Road> Roads { get; }

    /// <summary>Поселення за морем, куди тракту немає.</summary>
    public IReadOnlyList<string> CutOff { get; }

    public static RoadNetwork Create(OldWorldTerrainEngine terrain, IReadOnlyList<SettlementSite> sites)
    {
        Dictionary<string, SettlementSite> byId = sites.ToDictionary(s => s.Id);
        var finder = new PathFinder(terrain, sites);
        List<Road> roads = [];
        List<string> cutOff = [];
        foreach (AtlasRoad link in terrain.Atlas.Roads.Where(r => byId.ContainsKey(r.From) && byId.ContainsKey(r.To))) Add(byId[link.From], byId[link.To], HighwayWidth, terrain.Projection.Size / 400);
        foreach (AtlasVillage village in terrain.Atlas.Villages.Where(v => byId.ContainsKey(v.Id) && byId.ContainsKey(v.Parent)))
        {
            if (!Add(byId[village.Parent], byId[village.Id], TrackWidth, 16)) cutOff.Add(village.Id);
        }

        return new RoadNetwork(roads, cutOff);

        bool Add(SettlementSite from, SettlementSite to, int width, double cell)
        {
            double[] start = from.RoadPointTowards(to), end = to.RoadPointTowards(from);
            IReadOnlyList<double[]>? line = finder.Find(start, end, cell);
            if (line is null) return false;
            var path = new PathProfile(line, terrain.HeightAt, Clearance, MaxSlope, Smoothing);
            int sea = 0, longest = 0;
            for (int i = 0; i < path.Bridge.Length; i++)
            {
                bool open = path.Bridge[i] && !terrain.Hydrology.IsRiver(path.Points[i].X, path.Points[i].Z);
                sea = open ? sea + 1 : 0;
                longest = Math.Max(longest, sea);
            }

            if (longest > MaxSea) return false;
            roads.Add(new Road(from.Id, to.Id, width, from.MaterialCity, path));
            return true;
        }
    }

    public (double Deck, double Weight)? DeckNear(double x, double z)
    {
        if (!index.TryGetValue((ChunkOf(x), ChunkOf(z)), out List<(int, int)>? near)) return null;
        double best = double.MaxValue;
        (int Road, int Sample) hit = default;
        foreach ((int road, int sample) in near)
        {
            (double px, double pz) = Roads[road].Path.Points[sample];
            double distance = (px - x) * (px - x) + (pz - z) * (pz - z);
            if (distance < best) (best, hit) = (distance, (road, sample));
        }

        Road found = Roads[hit.Road];
        double edge = Math.Sqrt(best) - found.Width / 2.0;
        if (edge >= Shoulder || found.Path.Bridge[hit.Sample]) return null;
        // Перед мостом земля не лізе вгору за насипом: там уже кам'яна рампа.
        return (found.Path.Deck[hit.Sample], 1 - Noise.Smooth(0.8, Shoulder, edge));
    }

    /// <summary>Малює всі тракти одного чанка.</summary>
    /// <param name="put">Дорога, координати й роль матеріалу.</param>
    public void Paint(int chunkX, int chunkZ, Func<int, int, int> ground, Action<Road, int, int, int, string> put)
    {
        if (!index.TryGetValue((chunkX, chunkZ), out List<(int Road, int Sample)>? near)) return;
        foreach (IGrouping<int, (int Road, int Sample)> group in near.GroupBy(n => n.Road).OrderBy(g => g.Key))
        {
            Road road = Roads[group.Key];
            PathPainter.Paint(road.Path, road.Width, ground, Put, "road", null, group.Select(g => g.Sample));
            foreach ((_, int sample) in group.Where(g => g.Sample % 120 == 60 && !road.Path.Bridge[g.Sample] && g.Sample + 1 < road.Path.Points.Count))
            {
                ((double x, double z), (double nx, double nz)) = (road.Path.Points[sample], road.Path.Points[sample + 1]);
                (int mx, int mz) = ((int)Math.Round(x - (nz - z) * (road.Width / 2.0 + 1.5)), (int)Math.Round(z + (nx - x) * (road.Width / 2.0 + 1.5)));
                Put(mx, ground(mx, mz) + 1, mz, "milestone");
            }

            void Put(int x, int y, int z, string role)
            {
                if (x >> 5 == chunkX && z >> 5 == chunkZ) put(road, x, y, z, role);
            }
        }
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
                if (cost.Count > 60000) return null;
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
                // Кожна третя точка: крива виходить плавна, без сходинок сітки.
                if (step++ % 3 == 1 && Far(at, start) && Far(at, end)) line.Add((at.X * cell, at.Z * cell));
            }

            line.Add((start[0], start[1]));
            line.Reverse();
            return [.. OldWorldHydrologyEngine.Smooth(line).Select(p => new[] { p.X, p.Z })];

            bool Far((int X, int Z) at, double[] point) => Math.Abs(at.X * cell - point[0]) + Math.Abs(at.Z * cell - point[1]) > cell * 1.4;
        }

        private (double Height, double Toll) Look(double cell, int x, int z)
        {
            if (known.TryGetValue((cell, x, z), out (double, double) value)) return value;
            (double bx, double bz) = (x * cell, z * cell);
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
