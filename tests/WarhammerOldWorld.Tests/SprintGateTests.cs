using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Wilderness.Domain;
using Xunit;

namespace WarhammerOldWorld.Tests;

/// <summary>Числа із завдання спринту 1, які мають лишатися правдою після будь-якої правки карти.</summary>
public sealed class SprintGateTests
{
    private const int WorldWidth = 1_600_000, WorldLength = 1_200_000;

    /// <summary>Чотири двори Атель-Лорену стоять в одному лісі, тому їхні відстані менші.</summary>
    private static readonly HashSet<string> OneForest = ["oak_of_ages", "kings_glade", "waterfall_palace", "vauls_anvil_athel"];

    private static ContinentRealm Home => OldWorld.World.Home;

    [Fact]
    public void Old_World_fits_the_grand_world()
    {
        MapProjection projection = MapProjection.For(OldWorld.Atlas, MapSize.GrandOldWorld);
        Assert.Equal(280_000, projection.Size);
        foreach ((double u, double v) in new[] { (0.0, 0.0), (1, 1) })
        {
            (double x, double z) = projection.ToBlocks(u, v);
            Assert.True(Math.Abs(x) < WorldWidth / 2 && Math.Abs(z) < WorldLength / 2, $"{x} {z}");
        }
    }

    // Замки, форти й порти 0.3.2 стоять між великими містами навмисне: «півгодини верхи» це міра між колишніми містами.
    private static string[] Open => [.. OldWorld.Atlas.Cities.Select(c => c.Id).Where(id => !OneForest.Contains(id) && !Towns032.Ids.Contains(id))];

    public static TheoryData<string> OpenCities => [.. Open];

    [Theory]
    [MemberData(nameof(OpenCities))]
    public void Next_city_is_a_half_hour_ride_away(string id)
    {
        (int x, int z) = OldWorld.Center(id);
        double nearest = Open.Where(other => other != id).Min(other =>
        {
            (int ox, int oz) = OldWorld.Center(other);
            return Math.Sqrt(Math.Pow(x - ox, 2) + Math.Pow(z - oz, 2));
        });
        Assert.InRange(nearest, 19_000, 27_000);
    }

    [Theory]
    [InlineData(MapSize.Compact)]
    [InlineData(MapSize.GrandOldWorld)]
    public void Special_sites_stand_apart_from_cities_and_villages(MapSize size)
    {
        SettlementEngine engine = OldWorld.At(size).Home.Settlements;
        foreach (SettlementSite special in engine.Sites.Where(s => s.Kind == SiteKind.Special))
        {
            foreach (SettlementSite other in engine.Sites.Where(s => s != special))
            {
                double distance = Math.Sqrt(Math.Pow(special.X - other.X, 2) + Math.Pow(special.Z - other.Z, 2));
                Assert.True(distance >= special.Plan.Radius + other.Plan.Radius, $"{special.Id} and {other.Id} are {distance:0} apart");
            }
        }
    }

    [Fact]
    public void Every_bridge_over_a_navigable_river_leaves_eight_blocks_for_a_ship()
    {
        List<string> low = [];
        int bridges = 0;
        foreach (VectorRoadSpline road in Home.Settlements.Roads.Roads.Where(r => r.Width > 4))
        {
            double[] over = [.. Enumerable.Range(0, road.Path.Points.Count)
                .Where(i => road.Path.Bridge[i] && Home.Terrain.Hydrology.NearestBank(road.Path.Points[i].X, road.Path.Points[i].Z) is { Distance: < 0, Course.River.Navigable: true })
                .Select(i => road.Path.Deck[i])];
            if (over.Length < 20) continue;
            bridges++;
            // Настил має товщину в один блок, вода стоїть на нулі.
            if (over.Max() - 1 < 8) low.Add($"{road.From}-{road.To} {over.Max():0.0}");
        }

        Assert.True(bridges > 10, $"{bridges}");
        Assert.True(low.Count == 0, string.Join(", ", low));
    }

    [Theory]
    [InlineData("reik")]
    [InlineData("talabec")]
    [InlineData("stir")]
    [InlineData("aver")]
    [InlineData("soll")]
    [InlineData("lynsk")]
    [InlineData("brienne")]
    public void Great_rivers_are_wide_and_deep_enough_for_ships(string id)
    {
        AtlasRiver river = OldWorld.Atlas.Rivers.First(r => r.Id == id);
        Assert.InRange(river.Width, 32, 64);
        Assert.InRange(river.Depth, 6, 10);
    }

    [Fact]
    public void All_places_of_power_from_the_design_exist()
    {
        string[] expected = ["mordheim", "drachenfels", "blood_keep", "black_fire_pass", "brass_keep", "mount_gunbad", "bugmans_brewery", "hel_fenn", "ladys_lake", "ursuns_altar", "black_pit", "galleon_reefs", "ogham_megaliths", "dark_citadel", "drychas_grove"];
        HashSet<string> ids = [.. Home.Settlements.Catalog.SpecialSites.Select(s => s.Id)];
        Assert.Superset(new HashSet<string>(expected), ids);
    }
}
