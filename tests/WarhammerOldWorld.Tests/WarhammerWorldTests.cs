using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Tests;

/// <summary>Готовий світ цілком: тракти, вода, Порча та провінції на різних розмірах карти.</summary>
public sealed class WarhammerWorldTests
{
    [Theory]
    [InlineData(MapSize.Compact)]
    [InlineData(MapSize.GrandOldWorld)]
    public void Every_village_is_joined_to_its_city_by_road(MapSize size)
    {
        RoadNetwork roads = OldWorld.At(size).Home.Settlements.Roads;
        Assert.Empty(roads.CutOff);
        Assert.All(OldWorld.Atlas.Villages, v => Assert.Contains(roads.Roads, r => r.From == v.Parent && r.To == v.Id));
    }

    [Fact]
    public void Every_city_but_those_across_the_sea_is_on_one_road_network()
    {
        RoadNetwork roads = OldWorld.World.Home.Settlements.Roads;
        HashSet<string> reached = ["altdorf"];
        while (roads.Roads.Where(r => reached.Contains(r.From) != reached.Contains(r.To)).SelectMany(r => new[] { r.From, r.To }).Count(reached.Add) > 0)
        {
        }

        string[] lost = [.. OldWorld.Atlas.Cities.Select(c => c.Id).Except(reached).Order()];
        Assert.Equal(["inevitable_city", "sartosa"], lost);
    }

    [Fact]
    public void Road_can_be_walked_without_jumping()
    {
        Assert.All(OldWorld.World.Home.Settlements.Roads.Roads, road =>
        {
            for (int i = 1; i < road.Path.Deck.Length; i++) Assert.InRange(Math.Abs(road.Path.Deck[i] - road.Path.Deck[i - 1]), 0, 0.75);
        });
    }

    [Fact]
    public void Road_crosses_a_navigable_river_by_a_bridge_ships_can_pass_under()
    {
        ContinentRealm home = OldWorld.World.Home;
        int crossings = 0;
        foreach (VectorRoadSpline road in home.Settlements.Roads.Roads.Where(r => r.Width > 4))
        {
            double[] over = [.. Enumerable.Range(0, road.Path.Points.Count)
                .Where(i => home.Terrain.Hydrology.NearestBank(road.Path.Points[i].X, road.Path.Points[i].Z) is { Distance: < 0, Course.River.Navigable: true })
                .Select(i => road.Path.Deck[i])];
            if (over.Length < 20) continue;
            crossings++;
            Assert.True(over.Max() >= 7, $"{road.From}-{road.To}: {over.Max():0.0}");
        }

        Assert.True(crossings > 0);
    }

    [Fact]
    public void Middenheim_stands_on_the_Fauschlag_high_above_the_Drakwald()
    {
        OldWorldTerrainEngine terrain = OldWorld.World.Home.Terrain;
        SettlementSite site = OldWorld.World.Home.Settlements.Find("middenheim")!;
        double around = Enumerable.Range(0, 16).Average(i => terrain.HeightAt(site.X + Math.Cos(i * Math.PI / 8) * 330, site.Z + Math.Sin(i * Math.PI / 8) * 330));
        Assert.InRange(terrain.HeightAt(site.X, site.Z) - around, 60, 95);
    }

    [Fact]
    public void Chaos_corruption_grows_towards_the_northern_gates()
    {
        double north = Rate("altar_of_crimson_harvest"), south = Rate("bay_of_blades");
        Assert.True(north > south, $"{north} > {south}");
        Assert.Equal(CorruptionType.Chaos, Climate("longship_graveyard").CorruptionType);
        Assert.True(Rate("inevitable_city") > Rate("altdorf"));
    }

    [Theory]
    [InlineData("bay_of_blades")]
    [InlineData("longship_graveyard")]
    [InlineData("altar_of_crimson_harvest")]
    [InlineData("tower_of_khrakk")]
    public void Norscan_fortress_is_frozen(string id) => Assert.True(Climate(id).Temperature < -5);

    [Fact]
    public void Sea_is_salt_and_the_upper_Reik_is_fresh()
    {
        WarhammerWorld world = OldWorld.World;
        (double x, double z) = world.Home.Terrain.Projection.ToBlocks(0.02, 0.6);
        Assert.True(world.IsSaltWater(x, z));
        Assert.False(world.CanFreeze(x, z));
        SettlementSite nuln = world.Home.Settlements.Find("nuln")!;
        SettlementAnchor yard = world.Home.Settlements.ShipyardsOf(nuln)[0];
        Assert.False(world.IsSaltWater(nuln.X + yard.X, nuln.Z + yard.Z));
        Assert.False(world.CanFreeze(nuln.X + yard.X, nuln.Z + yard.Z));
    }

    [Fact]
    public void Settlement_is_found_by_position()
    {
        SettlementSite kislev = OldWorld.World.Home.Settlements.Find("kislev")!;
        Assert.Equal("kislev", OldWorld.World.SettlementAt(kislev.X + 20, kislev.Z - 15)?.Id);
        Assert.Null(OldWorld.World.SettlementAt(kislev.X + kislev.Plan.Radius + 1, kislev.Z));
        Assert.NotNull(OldWorld.World.SettlementAt(kislev.X + kislev.Plan.Radius + 1, kislev.Z, margin: 5));
    }

    [Fact]
    public void Province_registry_follows_the_drawn_borders()
    {
        OldWorldProvinceRegistry registry = OldWorld.World.CreateRegistry();
        Assert.Equal(ProvinceId.Sylvania, registry.GetProvinceAt(At("drakenhof").X, 120, At("drakenhof").Z).Id);
        Assert.Equal(ProvinceId.Reikland, registry.GetProvinceAt(At("altdorf").X, 120, At("altdorf").Z).Id);
    }

    [Fact]
    public void Only_the_Old_World_is_enabled_and_other_continents_have_a_place()
    {
        Assert.Single(OldWorld.World.Realms);
        Assert.True(OldWorld.World.Slots.Count > 1);
        (_, WorldBounds bounds) = OldWorld.World.Slots.First(s => !s.Manifest.IsEnabled);
        double x = (bounds.MinX + bounds.MaxX) / 2, z = (bounds.MinZ + bounds.MaxZ) / 2;
        Assert.Null(OldWorld.World.RealmAt(x, z));
        Assert.True(OldWorld.World.HeightAt(x, z) < 0);
        Assert.Same(OldWorld.World.Home, OldWorld.World.NearestRealm(x, z));
    }

    private static SettlementSite At(string id) => OldWorld.World.Home.Settlements.Find(id)!;

    private static ClimateSample Climate(string id) => OldWorld.World.Home.Climate.At(At(id).X, At(id).Z);

    private static float Rate(string id) => Climate(id).CorruptionRate;
}
