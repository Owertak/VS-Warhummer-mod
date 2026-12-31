using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Поселення на своєму місці: план, рівень, матеріали й підготовлений ґрунт.</summary>
/// <param name="MaterialCity">Місто, чиї текстури носить поселення. Для села це місто-господар.</param>
public sealed record SettlementSite(
    string Id, string NameKey, int X, int Z, int Tier, bool IsCity, string StyleId, string MaterialCity, SettlementPlan Plan, SettlementGround Ground)
{
    /// <summary>Кінець тракту біля брами, найближчої до сусіда.</summary>
    public double[] RoadPointTowards(SettlementSite other)
    {
        double dx = other.X - X, dz = other.Z - Z;
        IEnumerable<double[]> ends = (Plan.Gates ?? []).Select(g => g.Road ?? g.At).Select(p => new double[] { p[0], p[1] });
        double[] end = ends.DefaultIfEmpty([Math.Sign(dx) * Plan.Radius * 0.7, Math.Sign(dz) * Plan.Radius * 0.7])
            .MinBy(p => (p[0] - dx) * (p[0] - dx) + (p[1] - dz) * (p[1] - dz))!;
        return [X + end[0], Z + end[1]];
    }
}

/// <summary>
/// Усі поселення й тракти карти. Місця рахуються одразу, а блоки міста лише тоді,
/// коли хтось підійде до нього вперше.
/// </summary>
public sealed class SettlementEngine
{
    /// <summary>Скільки готових міст тримати в пам'яті.</summary>
    private const int CacheSize = 8;

    private const double PortHeight = 4, MinHeight = 3, MaxBase = 62;
    private readonly Dictionary<string, SettlementSite> byId;
    private readonly LinkedList<(string Key, Lazy<SettlementBlueprint> Blueprint)> cache = [];

    public SettlementEngine(OldWorldTerrainEngine natural, SettlementCatalog catalog)
    {
        Catalog = catalog;
        OldWorldAtlas atlas = natural.Atlas;
        List<SettlementSite> sites = [];
        foreach (AtlasCity city in atlas.Cities)
        {
            if (!catalog.Cities.TryGetValue(city.Id, out SettlementPlan? plan)) continue;
            (int x, int z) = natural.Projection.CenterOf(city);
            sites.Add(new SettlementSite(city.Id, city.NameKey, x, z, city.Tier, true, city.StyleId, city.Id, plan, GroundOf(natural, city.Id, x, z, plan, city.PortSide is not null)));
        }

        foreach (AtlasVillage village in atlas.Villages)
        {
            if (!catalog.Villages.TryGetValue(village.Archetype, out SettlementPlan? plan)) continue;
            AtlasCity parent = atlas.FindCity(village.Parent)!;
            (int x, int z) = natural.Projection.CenterOf(village, parent);
            (int px, int pz) = natural.Projection.CenterOf(parent);
            plan = plan.Rotate(TurnTowards(plan, px - x, pz - z));
            sites.Add(new SettlementSite(village.Id, village.NameKey, x, z, village.Tier, false, village.StyleId, village.Parent, plan, GroundOf(natural, village.Id, x, z, plan, false)));
        }

        Sites = sites;
        byId = sites.ToDictionary(s => s.Id);
        OldWorldTerrainEngine settled = natural.WithSettlements([.. sites.Select(s => s.Ground)]);
        Roads = RoadNetwork.Create(settled, sites);
        Terrain = settled.WithRoads(Roads);
        Tunnels = new WarpTunnels(Terrain, this);
    }

    public SettlementCatalog Catalog { get; }

    public IReadOnlyList<SettlementSite> Sites { get; }

    public RoadNetwork Roads { get; }

    public WarpTunnels Tunnels { get; }

    /// <summary>Рельєф із майданчиками поселень і трактами.</summary>
    public OldWorldTerrainEngine Terrain { get; }

    public SettlementSite? Find(string id) => byId.GetValueOrDefault(id);

    /// <summary>Поселення, чия забудова може зачепити квадрат.</summary>
    public IEnumerable<SettlementSite> SitesNear(int x0, int z0, int size) => Sites.Where(s =>
    {
        int reach = s.Plan.Radius + 24;
        return s.X + reach >= x0 && s.X - reach < x0 + size && s.Z + reach >= z0 && s.Z - reach < z0 + size;
    });

    /// <summary>Блоки поселення. Кілька потоків можуть питати одночасно, рахує лише перший.</summary>
    public SettlementBlueprint Blueprint(SettlementSite site, int? tier = null)
    {
        int level = Math.Clamp(tier ?? site.Tier, 1, 3);
        string key = $"{site.Id}@{level}";
        Lazy<SettlementBlueprint> blueprint;
        lock (cache)
        {
            LinkedListNode<(string Key, Lazy<SettlementBlueprint> Blueprint)>? node = cache.First;
            while (node is not null && node.Value.Key != key) node = node.Next;
            if (node is null) node = new((key, new Lazy<SettlementBlueprint>(() => Build(site, level))));
            else cache.Remove(node);
            cache.AddFirst(node);
            if (cache.Count > CacheSize) cache.RemoveLast();
            blueprint = node.Value.Blueprint;
        }

        return blueprint.Value;
    }

    public MaterialSet MaterialsOf(SettlementSite site) => new(Catalog.Style(site.StyleId), site.MaterialCity);

    private SettlementBlueprint Build(SettlementSite site, int tier)
        => SettlementBuilder.Build(site.Id, site.X, site.Z, site.Plan, Catalog, MaterialsOf(site),
            (x, z) => Terrain.HeightAt(site.X + x, site.Z + z), site.Ground.BaseHeight, tier);

    private static SettlementGround GroundOf(OldWorldTerrainEngine natural, string id, int x, int z, SettlementPlan plan, bool port)
    {
        double height = plan.BaseHeight ?? (port ? PortHeight : Math.Clamp(Average(), MinHeight, MaxBase));
        return new SettlementGround(id, x, z, plan.Radius, Math.Round(height), plan.Skirt, plan.Ground ?? []);

        double Average()
        {
            double total = 0;
            int count = 0;
            for (int dx = -2; dx <= 2; dx++)
            {
                for (int dz = -2; dz <= 2; dz++, count++) total += natural.Natural(x + dx * plan.Radius / 3.0, z + dz * plan.Radius / 3.0);
            }

            return total / count;
        }
    }

    // Головна брама села має дивитися на місто-господаря.
    private static int TurnTowards(SettlementPlan plan, int dx, int dz)
    {
        if (plan.Gates is not { Count: > 0 } gates) return 0;
        CompassDirection want = Math.Abs(dx) > Math.Abs(dz) ? dx > 0 ? CompassDirection.East : CompassDirection.West : dz > 0 ? CompassDirection.South : CompassDirection.North;
        return (Quarter(want) - Quarter(gates[0].Side) + 4) % 4;

        static int Quarter(CompassDirection side) => side switch { CompassDirection.East => 1, CompassDirection.South => 2, CompassDirection.West => 3, _ => 0 };
    }
}
