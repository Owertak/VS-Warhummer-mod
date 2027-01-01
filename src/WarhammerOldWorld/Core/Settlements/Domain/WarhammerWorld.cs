using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Один увімкнений континент із усім, що на ньому стоїть.</summary>
public sealed record ContinentRealm(
    ContinentLayer Layer, OldWorldAtlas Atlas, SettlementEngine Settlements, ChunkBlueprintStamper Stamper, OldWorldClimateProvider Climate, OldWorldStrataMapper Strata)
{
    public OldWorldTerrainEngine Terrain => Settlements.Terrain;
}

/// <summary>
/// Увесь світ мода для одного розміру карти: рельєф, клімат, породи, поселення. Рушія гри не знає,
/// тому той самий об'єкт працює в генерації світу, у тестах і в програмі прев'ю.
/// </summary>
public sealed class WarhammerWorld
{
    /// <summary>Тека з реєстром континентів відносно worldgen/. Теки самих карт записано в реєстрі.</summary>
    public const string ContinentsFolder = "continents/";

    private readonly ContinentComposer composer;

    private WarhammerWorld(WarhammerWorldAtlas atlas, MapSize size, double mapSize, IReadOnlyList<ContinentRealm> realms)
    {
        (Size, MapBlocks, Realms) = (size, mapSize, realms);
        composer = new ContinentComposer(atlas, mapSize, [.. realms.Select(r => r.Layer)]);
    }

    public MapSize Size { get; }

    /// <summary>Сторона карти Старого Світу в блоках.</summary>
    public double MapBlocks { get; }

    public IReadOnlyList<ContinentRealm> Realms { get; }

    /// <summary>Старий Світ із Норскою. Від нього рахуються розміри всіх інших земель.</summary>
    public ContinentRealm Home => Realms[0];

    public IReadOnlyList<(ContinentManifest Manifest, WorldBounds Bounds)> Slots => composer.Slots;

    public IEnumerable<SettlementSite> Sites => Realms.SelectMany(r => r.Settlements.Sites);

    /// <param name="read">Читає файл за шляхом відносно worldgen/.</param>
    /// <param name="list">Перелічує файли теки відносно worldgen/.</param>
    public static WarhammerWorld Load(Func<string, byte[]> read, Func<string, IEnumerable<string>> list, MapSize size)
    {
        var registry = GameData.ParseObject<WarhammerWorldAtlas>(read(ContinentsFolder + WarhammerWorldAtlas.RegistryFile));
        List<ContinentRealm> realms = [];
        double mapSize = 0;
        foreach (ContinentManifest manifest in registry.Continents.Where(c => c.IsEnabled))
        {
            string folder = manifest.Folder + "/";
            OldWorldAtlas atlas = OldWorldAtlas.Parse(read(folder + manifest.Atlas), read(folder + OldWorldAtlas.RiversFile));
            MapProjection projection = MapProjection.For(atlas, size);
            var natural = new OldWorldTerrainEngine(atlas, OldWorldRasters.Load(name => read(folder + name)), projection, new VectorHydrologySpline(atlas, projection));
            var settlements = new SettlementEngine(natural, new SettlementCatalog(read, list, folder), GameData.ParseObject<RoadSplines>(read(folder + RoadSplines.FileName)));
            if (realms.Count == 0) mapSize = projection.Size;
            var layer = new ContinentLayer(manifest, manifest.WorldBounds.Scaled(mapSize / registry.ReferenceSize), settlements.Terrain);
            realms.Add(new ContinentRealm(layer, atlas, settlements, new ChunkBlueprintStamper(settlements),
                new OldWorldClimateProvider(settlements.Terrain), new OldWorldStrataMapper(settlements.Terrain)));
        }

        return realms.Count > 0 ? new WarhammerWorld(registry, size, mapSize, realms) : throw new InvalidDataException("No continent is enabled.");
    }

    /// <summary>Висота землі над рівнем моря, у блоках. Нуль лежить урівень із водою.</summary>
    public double HeightAt(double x, double z) => composer.HeightAt(x, z);

    /// <summary>Континент у точці або null посеред океану.</summary>
    public ContinentRealm? RealmAt(double x, double z)
    {
        ContinentLayer? layer = composer.Resolve(x, z);
        return layer is null ? null : Realms.First(r => r.Layer == layer);
    }

    /// <summary>Найближчий континент: його клімат і породи тривають і на дні океану.</summary>
    public ContinentRealm NearestRealm(double x, double z) => RealmAt(x, z) ?? Realms.MinBy(r => r.Layer.Bounds.DistanceTo(x, z))!;

    /// <summary>Чи солона вода в точці. Річки й озера прісні, море й фіорди солоні.</summary>
    public bool IsSaltWater(double x, double z)
    {
        if (RealmAt(x, z) is not { } realm) return true;
        (double u, double v) = realm.Terrain.Projection.ToMap(x, z);
        return realm.Terrain.Rasters.IsOpenSea(u, v)
               || realm.Terrain.Hydrology.NearestBank(x, z) is { Distance: < 0 } bank && bank.Course.River.Kind is WaterwayKind.Fjord or WaterwayKind.Fairway;
    }

    /// <summary>Чи може вода в точці замерзнути: море й судноплавні річки лишаються відкритими для кораблів.</summary>
    public bool CanFreeze(double x, double z)
        => !IsSaltWater(x, z) && RealmAt(x, z)?.Terrain.Hydrology.NearestBank(x, z) is not { Distance: < 0, Course.River.Navigable: true };

    /// <summary>Чи стоїть у точці поселення або його передмістя.</summary>
    /// <param name="margin">Скільки блоків додати до радіуса забудови.</param>
    public SettlementSite? SettlementAt(double x, double z, double margin = 0)
        => Sites.FirstOrDefault(s => (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z) <= (s.Plan.Radius + margin) * (s.Plan.Radius + margin));

    /// <summary>Чи проходить крізь точку тракт або його насип.</summary>
    public bool IsRoad(double x, double z) => RealmAt(x, z)?.Settlements.Roads.DeckNear(x, z) is { Weight: > 0 };

    /// <summary>Реєстр провінцій із точними межами з карти.</summary>
    public OldWorldProvinceRegistry CreateRegistry()
        => new(MapBlocks / Home.Atlas.UnitsAtScaleOne, Home.Atlas, (x, z) => Home.Atlas.RegionOf(Home.Terrain.ProvinceAt(x, z)).Province);
}
