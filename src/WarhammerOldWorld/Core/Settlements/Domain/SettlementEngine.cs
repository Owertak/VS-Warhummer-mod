using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Звідки взялося поселення й наскільки воно важливе для карти.</summary>
public enum SiteKind
{
    City,

    /// <summary>Село з атласу біля свого міста.</summary>
    Village,

    /// <summary>Особливе місце з special_world_sites.json.</summary>
    Special,

    /// <summary>Село, замок або форт, складений граматикою.</summary>
    Wayside,

    /// <summary>Заїзд, вежа варти чи капличка при тракті.</summary>
    Post,
    Wild
}

/// <summary>Поселення на своєму місці: план, рівень, матеріали й підготовлений ґрунт.</summary>
/// <param name="MaterialCity">Місто, чиї текстури носить поселення. Для села це місто-господар.</param>
public sealed record SettlementSite(
    string Id, string NameKey, int X, int Z, int Tier, bool IsCity, string StyleId, string MaterialCity, SettlementPlan Plan, SettlementGround Ground,
    SiteKind Kind = SiteKind.City)
{
    /// <summary>Кінець тракту біля брами, найближчої до сусіда.</summary>
    public double[] RoadPointTowards(SettlementSite other)
    {
        double dx = other.X - X, dz = other.Z - Z;
        IEnumerable<double[]> ends = (Plan.Gates ?? []).Where(g => !g.Inner).Select(g => g.Road ?? g.At).Select(p => new double[] { p[0], p[1] });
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
    public const string ShipyardAnchor = "ShipyardAnchor";

    private const double PortHeight = 4, MinHeight = 3, MaxBase = 62;
    private const int KeptWayside = 48;
    private readonly Dictionary<string, SettlementSite> byId;
    private readonly RecentCache<string, SettlementSite> wayside = new(KeptWayside);

    public SettlementEngine(OldWorldTerrainEngine natural, SettlementCatalog catalog, RoadSplines? roads = null)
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
            sites.Add(new SettlementSite(village.Id, village.NameKey, x, z, village.Tier, false, village.StyleId, village.Parent, plan, GroundOf(natural, village.Id, x, z, plan, false), SiteKind.Village));
        }

        foreach (SpecialWorldSite special in catalog.SpecialSites)
        {
            SettlementPlan plan = catalog.SpecialPlans[special.Plan].Rotate(special.Turn);
            (int x, int z) = natural.Projection.CenterOf(special.At);
            sites.Add(new SettlementSite(special.Id, special.NameKey, x, z, 3, false, special.StyleId, special.MaterialCity, plan, GroundOf(natural, special.Id, x, z, plan, false), SiteKind.Special));
        }

        Sites = sites;
        byId = sites.ToDictionary(s => s.Id);
        OldWorldTerrainEngine settled = natural.WithSettlements([.. sites.Select(s => s.Ground)]);
        Roads = RoadNetwork.Create(settled, sites, roads);
        Wilderness = new WildernessAndCorridorPopulator(settled, sites, Roads, catalog.Landscapes, catalog.Pois);
        Terrain = settled.WithRoads(Roads).WithWayside(Wilderness);
        Tunnels = new WarpTunnels(Terrain, this);
        Cities = new MegaCityDistrictEngine((site, tier) => PlanOn(site, tier, (x, z) => Terrain.HeightAt(site.X + x, site.Z + z)));
    }

    public SettlementCatalog Catalog { get; }

    /// <summary>Міста, села біля них і особливі місця. Усе, що засіяно поміж ними, знає <see cref="Wilderness"/>.</summary>
    public IReadOnlyList<SettlementSite> Sites { get; }

    public WildernessAndCorridorPopulator Wilderness { get; }

    public RoadNetwork Roads { get; }

    public WarpTunnels Tunnels { get; }

    /// <summary>Потокове будування міст частинами.</summary>
    public MegaCityDistrictEngine Cities { get; }

    /// <summary>Рельєф із майданчиками поселень і трактами.</summary>
    public OldWorldTerrainEngine Terrain { get; }

    public SettlementSite? Find(string id) => byId.GetValueOrDefault(id) ?? (Wilderness.Find(id) is { } spot ? SiteOf(spot) : null);

    /// <summary>Місце з глушини як звичайне поселення. Плани кількох останніх лежать у пам'яті.</summary>
    public SettlementSite SiteOf(WaysideSpot spot) => wayside.Get(spot.Id, () => new SettlementSite(
        spot.Id, spot.Name, spot.X, spot.Z, 3, false, spot.Region.StyleId, spot.MaterialCity, Wilderness.PlanOf(spot), spot.Ground, spot.Kind));

    /// <summary>Поселення, чия забудова може зачепити квадрат.</summary>
    public IEnumerable<SettlementSite> SitesNear(int x0, int z0, int size) => Sites.Where(s =>
    {
        int reach = s.Plan.Radius + 24;
        return s.X + reach >= x0 && s.X - reach < x0 + size && s.Z + reach >= z0 && s.Z - reach < z0 + size;
    }).Concat(Wilderness.Near(x0, z0, size).Select(SiteOf));

    /// <summary>Поселення в точці разом із заїздами й дикими місцями.</summary>
    public SettlementSite? SiteAt(double x, double z, double margin = 0)
        => Sites.FirstOrDefault(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) <= (s.Plan.Radius + margin) * (s.Plan.Radius + margin))
           ?? (Wilderness.SpotAt(x, z) is { } spot && (spot.X - x) * (spot.X - x) + (spot.Z - z) * (spot.Z - z) <= (spot.Radius + margin) * (spot.Radius + margin) ? SiteOf(spot) : null);

    /// <summary>Розкладка поселення. Кілька потоків можуть питати одночасно, рахує лише перший.</summary>
    public MegaCityPlan Plan(SettlementSite site, int? tier = null) => Cities.Plan(site, Math.Clamp(tier ?? site.Tier, 1, 3));

    /// <summary>Усі блоки поселення одразу. Генерація світу бере їх частинами через <see cref="Cities"/>.</summary>
    public SettlementBlueprint Blueprint(SettlementSite site, int? tier = null) => Whole(site, Plan(site, tier));

    /// <summary>Місця для верфі в поселенні. Їх використає корабельний етап.</summary>
    public SettlementAnchor[] ShipyardsOf(SettlementSite site) => [.. Plan(site).Anchors.Where(a => a.Type == ShipyardAnchor)];

    /// <summary>Чи стоїть точка на воді. Гавань Барак-Варра лежить під скелею, тому дивимось і на блоки креслення.</summary>
    public bool IsAfloat(SettlementSite site, SettlementAnchor anchor)
        => Terrain.HeightAt(site.X + anchor.X, site.Z + anchor.Z) < 0
           || Enumerable.Range(-2, 3).Any(y => Cities.QuarterAt(site, anchor.X, anchor.Z).CodeAt(anchor.X, y, anchor.Z).Contains("water-", StringComparison.Ordinal));

    public MaterialSet MaterialsOf(SettlementSite site) => new(Catalog.Style(site.StyleId), site.MaterialCity);

    /// <summary>
    /// Ґрунт поселення, перенесеного в чужий край: у місті справжні скелі, рови й річка, а за околицею місцева земля.
    /// </summary>
    /// <param name="local">Висота місцевої землі, відлік той самий, що в кресленні.</param>
    public Func<int, int, double> TransplantedGround(SettlementSite site, Func<int, int, double> local) => (x, z) =>
    {
        int realX = site.X + x, realZ = site.Z + z;
        double native = local(x, z), weight = site.Ground.WeightAt(realX, realZ);
        if (weight <= 0) return native;
        double river = Terrain.Hydrology.Carve(realX, realZ, site.Ground.BaseHeight);
        return Noise.Lerp(native, site.Ground.Shape(realX, realZ, river), weight);
    };

    /// <summary>Креслення на довільному ґрунті, повз пам'ять рушія: для команди адміністратора.</summary>
    public SettlementBlueprint BuildOn(SettlementSite site, int tier, Func<int, int, double> ground) => Whole(site, PlanOn(site, Math.Clamp(tier, 1, 3), ground));

    private MegaCityPlan PlanOn(SettlementSite site, int tier, Func<int, int, double> ground)
        => SettlementBuilder.Plan(site.Id, site.Plan, Catalog, MaterialsOf(site), ground, site.Ground.BaseHeight, tier);

    private static SettlementBlueprint Whole(SettlementSite site, MegaCityPlan plan) => new(site.Id, site.X, site.Z, plan.Reach, plan.PaintAll(), plan.Anchors);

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
