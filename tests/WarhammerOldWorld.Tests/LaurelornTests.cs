using System.Text.Json;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Tests;

/// <summary>Еонір: ліс Лаурелорн між Нордландом, Мідденландом і Пустками та його столиця Тор Літанель.</summary>
public sealed class LaurelornTests
{
    private const string Capital = "tor_lithanel", Factory = "korini_factory", Forest = "laurelorn";

    private static ContinentRealm Home => OldWorld.World.Home;

    private static SettlementEngine Engine => Home.Settlements;

    private static SettlementPlan Plan => Engine.Catalog.Cities[Capital];

    private static string ProvinceAt(double x, double z) => Home.Terrain.ProvinceAt(x, z).Id;

    [Fact]
    public void Capital_stands_inside_the_forest_and_the_factory_on_its_edge()
    {
        (int x, int z) = OldWorld.Center(Capital);
        foreach ((int dx, int dz) in new[] { (0, 0), (600, 0), (-600, 0), (0, 600), (0, -600) }) Assert.Equal(Forest, ProvinceAt(x + dx, z + dz));

        SettlementSite factory = Engine.Find(Factory)!;
        Assert.Equal(Forest, ProvinceAt(factory.X, factory.Z));
        // Ще кілька сотень кроків від столиці, і ліс уже закінчився.
        Assert.NotEqual(Forest, ProvinceAt(factory.X + (factory.X - x), factory.Z + (factory.Z - z)));
    }

    [Theory]
    [InlineData("marienburg")]
    [InlineData("middenheim")]
    [InlineData("salzenmund")]
    [InlineData("carroburg")]
    public void Forest_does_not_reach_the_neighbouring_capitals(string id)
    {
        (int x, int z) = OldWorld.Center(id);
        for (int angle = 0; angle < 360; angle += 15)
        {
            Assert.NotEqual(Forest, ProvinceAt(x + 5000 * Math.Cos(angle * Math.PI / 180), z + 5000 * Math.Sin(angle * Math.PI / 180)));
        }
    }

    [Theory]
    [InlineData(MapSize.Compact)]
    [InlineData(MapSize.GrandOldWorld)]
    public void Capital_overlaps_no_other_settlement(MapSize size)
    {
        SettlementEngine engine = OldWorld.At(size).Home.Settlements;
        SettlementSite capital = engine.Find(Capital)!;
        Assert.All(engine.Sites.Where(s => s != capital), other =>
        {
            double distance = Math.Sqrt(Math.Pow(capital.X - other.X, 2) + Math.Pow(capital.Z - other.Z, 2));
            Assert.True(distance >= capital.Plan.Radius + other.Plan.Radius, $"{other.Id} is {distance:0} away");
        });
    }

    [Fact]
    public void Capital_is_no_copy_of_Athel_Loren()
    {
        string[] groves = ["oak_of_ages", "kings_glade", "waterfall_palace", "vauls_anvil_athel"];
        Assert.DoesNotContain(Engine.Catalog.Cities.Values, c => c.Id != Capital && (c.LayoutSignature == Plan.LayoutSignature || c.LayoutType == Plan.LayoutType));
        HashSet<string> theirs = [.. groves.SelectMany(g => Engine.Catalog.Cities[g].UniqueLandmarks.Select(l => l.Id))];
        Assert.Empty(Plan.UniqueLandmarks.Select(l => l.Id).Intersect(theirs));
        Assert.NotEqual(OldWorld.Atlas.FindCity("oak_of_ages")!.StyleId, OldWorld.Atlas.FindCity(Capital)!.StyleId);
    }

    [Fact]
    public void White_stone_of_Ulthuan_meets_living_trees_joined_by_bridges()
    {
        Part[] parts = [.. Plan.Landmarks.SelectMany(l => l.Parts)];
        Assert.True(parts.Count(p => p.Kind == PartKind.Tree && p.H >= 60) >= 6);
        Assert.True(parts.Where(p => p.Block == "column").Sum(p => p.N) >= 60);
        Assert.Contains(parts, p => p.Kind == PartKind.Arch);

        // Міст має починатися й закінчуватися над платформою дерева або балконом палацу.
        Part[] crown = [.. Plan.Landmarks.Single(l => l.Id == "canopy_bridges").Parts];
        Part[] decks = [.. crown.Where(p => p.Kind == PartKind.Tower && p.H == 0)], bridges = [.. crown.Where(p => p.Kind == PartKind.Line)];
        int[] palace = Plan.Landmarks.Single(l => l.Id == "marissith_palace").At;
        Assert.True(bridges.Length >= 6);
        Assert.All(bridges, b =>
        {
            Assert.True(OnDeck(b.At![0], b.At[2]), $"start {b.At[0]} {b.At[2]}");
            Assert.True(OnDeck(b.At[0] + b.To![0], b.At[2] + b.To[2]), $"end {b.At[0] + b.To[0]} {b.At[2] + b.To[2]}");
            Assert.Contains(decks, d => d.At![1] == b.At[1]);
        });

        bool OnDeck(int x, int z) => decks.Any(d => Away(d.At![0], d.At[2], x, z) <= d.R) || Away(palace[0], palace[1], x, z) <= 13.5;

        static double Away(int ax, int az, int x, int z) => Math.Sqrt((ax - x) * (ax - x) + (az - z) * (az - z));
    }

    [Fact]
    public void Capital_has_every_anchor_and_the_coaches_stop_outside_the_wall()
    {
        SettlementAnchor[] anchors = [.. Engine.Blueprint(Engine.Find(Capital)!).Anchors];
        Assert.Empty(new[] { "RitualAltarAnchor", "WarehouseAnchor", "StagecoachStationAnchor", "ContractBoard", "PamphletBoard", "TradePostAnchor", "FoundryMultiblockAnchor", "UnderwayEntranceAnchor" }
            .Except(anchors.Select(a => a.Type)));
        WallPlan wall = Plan.Walls!.MaxBy(w => w.Points?.Max(p => Math.Abs(p[0])) ?? w.Radius)!;
        double south = wall.Points!.Max(p => p[1]);
        Assert.All(anchors.Where(a => a.Type is "StagecoachStationAnchor" or "TradePostAnchor"), a => Assert.True(a.Z > south, $"{a}"));
        string[] codes = [.. Engine.Blueprint(Engine.Find(Capital)!).Canvas.Palette];
        Assert.Contains(codes, c => c.StartsWith("wholdworld:arms_stall-"));
        Assert.Contains(codes, c => c.StartsWith("wholdworld:contract_board-"));
    }

    [Fact]
    public void Edge_factory_serves_imperial_merchants()
    {
        SettlementAnchor[] anchors = [.. Engine.Blueprint(Engine.Find(Factory)!).Anchors];
        Assert.Empty(new[] { "StagecoachStationAnchor", "WarehouseAnchor", "ContractBoard", "TradePostAnchor" }.Except(anchors.Select(a => a.Type)));
    }

    [Fact]
    public void Highway_of_the_Empire_ends_at_the_edge_and_only_a_path_enters_the_forest()
    {
        VectorRoadSpline[] roads = [.. Engine.Roads.Roads.Where(r => r.From == Capital || r.To == Capital)];
        Assert.NotEmpty(roads);
        Assert.All(roads, r => Assert.False(r.IsHighway));
        Assert.All(roads, r => Assert.InRange(r.Length, 1, 1200));

        VectorRoadSpline highway = Engine.Roads.Roads.Single(r => r.IsHighway && (r.From == Factory || r.To == Factory));
        double inForest = highway.Path.Points.Count(p => ProvinceAt(p.X, p.Z) == Forest);
        Assert.True(inForest < 1500, $"{inForest} blocks of highway under the trees");
    }

    [Fact]
    public void Caravans_find_their_way_through_the_factory()
    {
        SimulationMap map = SimulationMap.From(Home);
        Assert.Equal("marienburg", map.NeighbourOf(Capital, new Random(1))!.Id);
        Assert.Equal([Factory, Capital], map.Route("marienburg", Capital)!.Select(l => l.Reverse ? l.From : l.To));
        Assert.Contains(Enumerable.Range(0, 60).Select(i => map.NeighbourOf("marienburg", new Random(i))!.Id), id => id == Capital);
    }

    [Fact]
    public void Forest_has_its_own_landscape_with_groves_waystones_posts_and_quarrels_over_timber()
    {
        RegionLandscapeProfile profile = Engine.Catalog.Landscapes.Profiles.Single(p => p.Provinces.Contains(Forest));
        Assert.Equal("laurelorn_eonir", profile.Id);
        Assert.Equal("eonir_laurelorn", profile.StyleId);
        Assert.Empty(new[] { "ancient_grove", "waystone_ring", "logging_feud", "eonir_outpost" }.Except(profile.Wild.Keys));
        Assert.Equal("eonir_trade_post", profile.Inn);
        Assert.Contains("eonir_watch_post", profile.Posts);
        Assert.Contains("logging_fort", profile.Specializations);
        Assert.DoesNotContain(Engine.Catalog.Landscapes.Profiles, p => p.Id != profile.Id && p.Cores.SequenceEqual(profile.Cores));
        Assert.Contains(Engine.Wilderness.Inland, s => s.Region.Id == profile.Id && s.Genome is not null);
    }

    [Fact]
    public void Eonir_is_a_state_of_its_own()
    {
        AtlasRegion region = OldWorld.Atlas.Regions.Single(r => r.Province == ProvinceId.Laurelorn);
        StateVisualProfile state = StateVisualRegistry.Get(region.OwnerFactionId);
        Assert.NotEqual(StateVisualRegistry.Get("wood_elves_athel_loren").Architecture, state.Architecture);
        Assert.Equal(WeaponMotif.LeafAndSpear, state.WeaponMotif);
        Assert.Equal(LandmarkId.TorLithanel, OldWorld.Atlas.FindCity(Capital)!.Landmark);
    }

    [Fact]
    public void Map_shows_the_forest_by_name_and_the_capital_by_its_crest()
    {
        StrategicAtlas map = StrategicAtlas.Build(OldWorld.World.Home);
        MapPlace wood = Assert.Single(map.Places, p => p.Icon == StrategicAtlas.WoodIcon && p.Name == "wholdworld:region-laurelorn");
        MapPlace capital = Assert.Single(map.Places, p => p.Icon == "crest-" + Capital);
        Assert.Equal(MapDetail.Realm, wood.Detail);
        Assert.Equal(MapDetail.Realm, capital.Detail);
        Assert.Equal(Forest, OldWorld.World.Home.Terrain.ProvinceAt(wood.X, wood.Z).Id);
    }

    [Theory]
    [InlineData("uk")]
    [InlineData("en")]
    public void Every_new_name_is_translated(string language)
    {
        using JsonDocument lang = JsonDocument.Parse(OldWorld.Read($"lang/{language}.json"));
        RegionLandscapeProfile profile = Engine.Catalog.Landscapes.Profiles.Single(p => p.Id == "laurelorn_eonir");
        string[] keys =
        [
            OldWorld.Atlas.FindCity(Capital)!.NameKey, "wholdworld:province-laurelorn", "wholdworld:landmark-tor-lithanel", StateVisualRegistry.Get("eonir_tor_lithanel").NameKey,
            .. OldWorld.Atlas.Regions.Where(r => r.Id == Forest).Select(r => r.NameKey), .. OldWorld.Atlas.Provinces.Where(p => p.Id == Forest).Select(p => p.NameKey),
            .. OldWorld.Atlas.VillagesOf(Capital).Select(v => v.NameKey), .. Plan.UniqueLandmarks.Select(l => l.NameKey!),
            .. Engine.Catalog.Pois.Pois.Where(p => profile.Wild.ContainsKey(p.Id)).Select(p => p.NameKey)
        ];
        Assert.All(keys, k => Assert.False(string.IsNullOrWhiteSpace(lang.RootElement.GetProperty(k["wholdworld:".Length..]).GetString()), k));
    }
}
