using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Tests;

public class OldWorldAtlasTests
{
    private static readonly OldWorldAtlas Atlas = OldWorld.Atlas;
    private static readonly OldWorldTerrainEngine Terrain = OldWorld.Natural;

    [Fact]
    public void Atlas_has_twelve_regions_and_enough_settlements()
    {
        Assert.Equal(12, Atlas.Regions.Count);
        Assert.Equal(Enum.GetValues<ProvinceId>().Order(), Atlas.Regions.Select(r => r.Province).Order());
        Assert.True(Atlas.Cities.Count >= 25);
        Assert.True(Atlas.Villages.Count >= 50);
        Assert.Equal(16, Atlas.Cities.Count(c => c.Flagship));
    }

    [Fact]
    public void Broken_reference_is_reported_by_name()
    {
        OldWorldAtlas broken = Atlas with { Roads = [new AtlasRoad("altdorf", "atlantis")] };
        Assert.Contains(broken.FindErrors(), e => e.Contains("atlantis"));
        Assert.Empty(Atlas.FindErrors());
    }

    [Theory]
    [InlineData(MapSize.Compact, 12000)]
    [InlineData(MapSize.Campaign, 24000)]
    [InlineData(MapSize.Grand, 40000)]
    public void Map_sizes_match_the_design(MapSize size, int blocks) => Assert.Equal(blocks, MapProjection.For(Atlas, size).Size);

    [Fact]
    public void Projection_goes_there_and_back()
    {
        MapProjection projection = MapProjection.For(Atlas, MapSize.Campaign);
        (double u, double v) = projection.ToMap(1234, -5678);
        (double x, double z) = projection.ToBlocks(u, v);
        Assert.Equal(1234, x, 6);
        Assert.Equal(-5678, z, 6);
        Assert.True(projection.Contains(0, 0));
        Assert.False(projection.Contains(30000, 0));
    }

    [Theory]
    [InlineData(MapSize.Compact)]
    [InlineData(MapSize.Campaign)]
    [InlineData(MapSize.Grand)]
    public void Settlements_never_overlap(MapSize size)
    {
        MapProjection projection = MapProjection.For(Atlas, size);
        List<(string Id, int X, int Z, double Radius)> all =
        [
            .. Atlas.Cities.Select(c => (c.Id, projection.CenterOf(c).X, projection.CenterOf(c).Z, c.Flagship ? 190.0 : 140)),
            .. Atlas.Villages.Select(v => (v.Id, projection.CenterOf(v, Atlas.FindCity(v.Parent)!).X, projection.CenterOf(v, Atlas.FindCity(v.Parent)!).Z, 45.0))
        ];
        for (int i = 0; i < all.Count; i++)
        {
            for (int j = i + 1; j < all.Count; j++)
            {
                double distance = Math.Sqrt(Math.Pow(all[i].X - all[j].X, 2) + Math.Pow(all[i].Z - all[j].Z, 2));
                Assert.True(distance >= all[i].Radius + all[j].Radius, $"{all[i].Id} and {all[j].Id} are {distance:0} apart");
            }
        }
    }

    [Fact]
    public void Every_city_has_two_to_four_villages_at_walking_distance()
        => Assert.All(Atlas.Cities, c =>
        {
            Assert.InRange(Atlas.VillagesOf(c.Id).Count(), 2, 4);
            Assert.All(Atlas.VillagesOf(c.Id), v => Assert.InRange(v.Distance, 250, 700));
        });

    [Fact]
    public void Sylvania_lies_east_of_Reikland_and_the_Wastes_lie_north()
    {
        Assert.True(OldWorld.Center("drakenhof").X > OldWorld.Center("altdorf").X + 2000);
        Assert.True(OldWorld.Center("brass_keep").Z < OldWorld.Center("kislev").Z);
        Assert.All(Atlas.Cities.Where(c => c.Id is not ("brass_keep" or "inevitable_city")),
            c => Assert.True(c.At[1] > Atlas.FindCity("inevitable_city")!.At[1]));
        Assert.True(OldWorld.Center("black_crag").Z > OldWorld.Center("karaz_a_karak").Z);
    }

    [Fact]
    public void South_and_west_are_laid_out_as_on_the_canon_map()
    {
        (double athelX, double athelZ) = OldWorld.Center("kings_glade");
        Assert.True(OldWorld.Center("carcassonne").X < athelX && athelX < OldWorld.Center("karak_norn").X);
        (int X, int Z) skaven = OldWorld.Center("skavenblight");
        Assert.True(OldWorld.Center("magritta").X < skaven.X && skaven.X < OldWorld.Center("miragliano").X);
        Assert.Equal("vaults", Atlas.FindCity("karak_izor")!.Province);
        Assert.InRange(OldWorld.Center("karak_izor").Z, athelZ, skaven.Z);
        Assert.True(OldWorld.Center("kraka_drak").Z < OldWorld.Center("bay_of_blades").Z);
    }

    [Fact]
    public void Sartosa_is_an_island_in_the_Tilean_Sea()
    {
        (int x, int z) = OldWorld.Center("sartosa");
        Assert.True(Terrain.HeightAt(x, z) > 1);
        for (int degrees = 0; degrees < 360; degrees += 10)
        {
            double angle = degrees * Math.PI / 180;
            Assert.True(Enumerable.Range(20, 45).Any(d => Terrain.HeightAt(x + Math.Cos(angle) * d * 16, z + Math.Sin(angle) * d * 16) < -5), $"land bridge at {degrees}");
        }
    }

    [Theory]
    [InlineData("skavenblight")]
    [InlineData("miragliano")]
    [InlineData("magritta")]
    [InlineData("sartosa")]
    [InlineData("myrmidens")]
    [InlineData("bay_of_blades")]
    public void Southern_and_Norscan_harbours_open_to_the_sea(string cityId)
    {
        RiverCourse fairway = Terrain.Hydrology.Courses.First(c => c.River.Points.Any(p => p.City == cityId));
        (double u, double v) = Terrain.Projection.ToMap(fairway.Line[^1].X, fairway.Line[^1].Z);
        Assert.True(fairway.River.Navigable && Terrain.Rasters.IsOpenSea(u, v));
    }

    [Fact]
    public void Skaven_tunnels_run_under_the_south_in_the_Under_Empire_layer()
    {
        Assert.All(Atlas.Tunnels, t => Assert.InRange(t.Y, 15, 55));
        Assert.Superset(new HashSet<string> { "miragliano", "magritta", "karak_izor", "altdorf", "nuln" }, Atlas.Tunnels.SelectMany(t => t.Points).ToHashSet());
    }

    [Fact]
    public void Raster_and_atlas_agree_on_the_province_of_every_city()
        => Assert.All(Atlas.Cities, c =>
        {
            (int x, int z) = OldWorld.Center(c.Id);
            Assert.Equal(c.Province, Terrain.ProvinceAt(x, z).Id);
        });

    [Theory]
    [InlineData("reikland", 5, 14, CorruptionType.None)]
    [InlineData("wissenland", 5, 15, CorruptionType.None)]
    [InlineData("middenland", 0, 9, CorruptionType.None)]
    [InlineData("sylvania", 0, 7, CorruptionType.Vampiric)]
    [InlineData("karaz_ankor", -16, 16, CorruptionType.None)]
    [InlineData("under_empire", -12, 18, CorruptionType.Warp)]
    [InlineData("kislev", -14, 2, CorruptionType.None)]
    [InlineData("bretonnia", 7, 16, CorruptionType.None)]
    [InlineData("athel_loren", 7, 14, CorruptionType.None)]
    [InlineData("southern_realms", 12, 20, CorruptionType.None)]
    [InlineData("norsca_chaos", -25, -2, CorruptionType.Chaos)]
    [InlineData("badlands", 18, 35, CorruptionType.None)]
    public void Region_has_its_own_climate_and_corruption(string regionId, double coldest, double warmest, CorruptionType corruption)
    {
        var climate = new OldWorldClimateProvider(Terrain);
        AtlasCity[] cities = [.. Atlas.Cities.Where(c => Atlas.RegionOf(c).Id == regionId)];
        Assert.NotEmpty(cities);
        Assert.All(cities, c =>
        {
            (int x, int z) = OldWorld.Center(c.Id);
            ClimateSample sample = climate.At(x, z);
            Assert.InRange(sample.Temperature, coldest, warmest);
            Assert.InRange(sample.Rainfall, 0.05, 1);
            Assert.Equal(corruption, sample.CorruptionType);
            Assert.Equal(corruption != CorruptionType.None, sample.CorruptionRate > 0);
        });
    }

    [Fact]
    public void Badlands_are_dry_and_the_Drakwald_is_wooded()
    {
        var climate = new OldWorldClimateProvider(Terrain);
        ClimateSample desert = Sample("black_crag"), forest = Sample("middenheim");
        Assert.True(desert.Rainfall < 0.3 && forest.Rainfall > 0.5);
        Assert.True(desert.Forest < 0.2 && forest.Forest > 0.4);

        ClimateSample Sample(string city)
        {
            (int x, int z) = OldWorld.Center(city);
            return climate.At(x, z);
        }
    }

    [Theory]
    [InlineData("altdorf", "limestone")]
    [InlineData("couronne", "limestone")]
    [InlineData("karaz_a_karak", "granite")]
    [InlineData("drakenhof", "basalt")]
    [InlineData("inevitable_city", "basalt")]
    [InlineData("karak_hirn", "andesite")]
    public void Region_stands_on_its_own_rock(string city, string rock)
    {
        var strata = new OldWorldStrataMapper(Terrain);
        (int x, int z) = OldWorld.Center(city);
        IReadOnlyList<RockLayer> layers = strata.LayersAt(x, z);
        Assert.Equal(rock, layers[0].Rock);
        Assert.True(layers.Sum(l => l.Thickness) >= 256);
        Assert.Equal(layers, strata.LayersAt(x, z));
    }

    [Fact]
    public void Badlands_hide_sandstone_and_bauxite()
        => Assert.Superset(new HashSet<string> { "sandstone", "bauxite" }, Atlas.Province("badlands").Strata.Select(s => s.Rock).ToHashSet());
}
