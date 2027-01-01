using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Core.Simulation.Domain;

/// <summary>Міста й тракти як граф. Чанків не чіпає: вісь кожного тракту й так лежить у пам'яті.</summary>
public sealed class SimulationMap
{
    private readonly Dictionary<string, SimulationPlace> byId;
    private readonly Dictionary<(string, string), VectorRoadSpline> roads = [];
    private readonly Dictionary<string, List<VectorRoadSpline>> byEnd = [];

    public SimulationMap(IReadOnlyList<SimulationPlace> places, IReadOnlyList<VectorRoadSpline> roads)
    {
        Places = places;
        byId = places.ToDictionary(p => p.Id);
        foreach (VectorRoadSpline road in roads.Where(r => byId.ContainsKey(r.From) && byId.ContainsKey(r.To)))
        {
            if (!this.roads.TryAdd((road.From, road.To), road)) continue;
            Ends(road.From).Add(road);
            Ends(road.To).Add(road);
        }

        Cities = [.. places.Where(p => p.IsCity)];
        Connected = [.. Cities.Where(c => byEnd.ContainsKey(c.Id))];

        List<VectorRoadSpline> Ends(string id) => byEnd.TryGetValue(id, out List<VectorRoadSpline>? list) ? list : byEnd[id] = [];
    }

    public static SimulationMap From(ContinentRealm realm) => new(
        [.. realm.Settlements.Sites.Where(s => s.Kind is SiteKind.City or SiteKind.Village)
            .Select(s => new SimulationPlace(s.Id, s.NameKey, s.X, s.Z, s.Tier, s.IsCity, RegionOf(realm.Atlas, s)))],
        realm.Settlements.Roads.Roads);

    public IReadOnlyList<SimulationPlace> Places { get; }

    public IReadOnlyList<SimulationPlace> Cities { get; }

    /// <summary>Міста, до яких є тракт.</summary>
    public IReadOnlyList<SimulationPlace> Connected { get; }

    public SimulationPlace? Find(string id) => byId.GetValueOrDefault(id);

    public VectorRoadSpline? Road(RouteLeg leg) => roads.GetValueOrDefault((leg.From, leg.To));

    public IEnumerable<VectorRoadSpline> RoadsOf(string id) => byEnd.GetValueOrDefault(id) ?? [];

    public SimulationPlace NearestCity(double x, double z) => Cities.MinBy(c => Square(c, x, z))!;

    public SimulationPlace? NeighbourOf(string id, Random random)
    {
        // Тракт із-за кордону може кінчатися у факторії на узліссі: тоді сусіди міста ті, хто за нею.
        string[] near = [.. EndsOf(id).SelectMany(n => byId[n].IsCity ? [n] : EndsOf(n).Where(beyond => beyond != id && byId[beyond].IsCity))];
        return near.Length == 0 ? null : byId[near[random.Next(near.Length)]];

        IEnumerable<string> EndsOf(string place) => RoadsOf(place).Select(r => r.From == place ? r.To : r.From);
    }

    /// <summary>Найкоротша дорога трактами або null, якщо місця розділяє море.</summary>
    public List<RouteLeg>? Route(string from, string to)
    {
        var queue = new PriorityQueue<string, double>();
        Dictionary<string, double> cost = new() { [from] = 0 };
        Dictionary<string, VectorRoadSpline> by = [];
        HashSet<string> done = [];
        queue.Enqueue(from, 0);
        while (queue.TryDequeue(out string? at, out _))
        {
            if (at == to) break;
            if (!done.Add(at)) continue;
            foreach (VectorRoadSpline road in RoadsOf(at))
            {
                string next = road.From == at ? road.To : road.From;
                double total = cost[at] + road.Length;
                if (cost.TryGetValue(next, out double known) && known <= total) continue;
                cost[next] = total;
                by[next] = road;
                queue.Enqueue(next, total);
            }
        }

        if (from == to || !by.ContainsKey(to)) return null;
        List<RouteLeg> legs = [];
        for (string at = to; at != from;)
        {
            VectorRoadSpline road = by[at];
            bool reverse = road.From == at;
            legs.Add(new RouteLeg { From = road.From, To = road.To, Reverse = reverse });
            at = reverse ? road.To : road.From;
        }

        legs.Reverse();
        return legs;
    }

    /// <summary>Точка тракту за пройденою відстанню.</summary>
    public static (double X, double Z) PointOn(VectorRoadSpline road, double along, bool reverse)
    {
        double share = road.Length <= 0 ? 0 : Math.Clamp(along / road.Length, 0, 1);
        return road.At((int)Math.Round((reverse ? 1 - share : share) * (road.SampleCount - 1)));
    }

    private static double Square(SimulationPlace place, double x, double z) => (place.X - x) * (place.X - x) + (place.Z - z) * (place.Z - z);

    private static string RegionOf(OldWorldAtlas atlas, SettlementSite site)
    {
        string city = site.IsCity ? site.Id : site.MaterialCity;
        return atlas.Province(atlas.FindCity(city)!.Province).Region;
    }
}
