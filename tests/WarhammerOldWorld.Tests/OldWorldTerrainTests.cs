using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Tests;

public class OldWorldTerrainTests
{
    private static readonly OldWorldAtlas Atlas = OldWorld.Atlas;
    private static readonly OldWorldTerrainEngine Terrain = OldWorld.Natural;

    [Fact]
    public void Same_point_always_has_the_same_height()
    {
        OldWorldTerrainEngine again = OldWorld.CreateTerrain(MapSize.GrandOldWorld);
        for (int i = 0; i < 400; i++)
        {
            double x = (Noise.Unit(i, 1, 5) - 0.5) * 250000, z = (Noise.Unit(i, 2, 5) - 0.66) * 250000;
            Assert.Equal(Terrain.HeightAt(x, z), again.HeightAt(x, z));
        }
    }

    [Fact]
    public void Worlds_Edge_and_Grey_Mountains_tower_over_Reikland()
    {
        double plain = AverageAlong([[0.37, 0.44], [0.42, 0.47], [0.41, 0.5]], 300);
        double worldsEdge = AverageAlong(Atlas.Mountains.First(m => m.Id == "worlds_edge").Line, 60);
        double grey = AverageAlong(Atlas.Mountains.First(m => m.Id == "grey_mountains").Line, 60);
        Assert.InRange(plain, 1, 25);
        Assert.True(worldsEdge > plain + 45, $"World's Edge {worldsEdge:0}, plain {plain:0}");
        Assert.True(grey > plain + 30, $"Grey Mountains {grey:0}, plain {plain:0}");
    }

    [Theory]
    [InlineData("black_fire")]
    [InlineData("axe_bite")]
    [InlineData("high_pass")]
    [InlineData("peak_pass")]
    public void Mountain_pass_is_a_low_way_between_high_walls(string passId)
    {
        AtlasPass pass = Atlas.Passes.First(p => p.Id == passId);
        (double, double)[] line = [.. VectorHydrologySpline.Smooth([.. pass.Line.Select(p => Terrain.Projection.ToBlocks(p[0], p[1]))])];
        double highestStep = line.Max(p => Terrain.HeightAt(p.Item1, p.Item2));
        double peak = line.Max(p => Around(p.Item1, p.Item2, 420).Max());
        Assert.True(highestStep < pass.Floor + 22, $"floor reaches {highestStep:0}");
        Assert.True(peak > highestStep + 30, $"peak {peak:0} over floor {highestStep:0}");
    }

    [Theory]
    [InlineData("altdorf")]
    [InlineData("marienburg")]
    [InlineData("nuln")]
    [InlineData("kislev")]
    [InlineData("averheim")]
    [InlineData("barak_varr")]
    public void River_at_the_port_is_deep_enough_for_ships(string cityId)
    {
        (double x, double z) = VectorHydrologySpline.PortOf(Atlas.FindCity(cityId)!, Terrain.Projection);
        Assert.True(Terrain.HeightAt(x, z) <= -5, $"depth {-Terrain.HeightAt(x, z):0.0}");
    }

    [Fact]
    public void Reik_flows_from_Nuln_past_Altdorf_and_Marienburg_into_the_sea()
    {
        RiverCourse reik = Terrain.Hydrology.Courses.First(c => c.River.Id == "reik");
        int nuln = Nearest("nuln"), altdorf = Nearest("altdorf"), marienburg = Nearest("marienburg");
        Assert.True(nuln < altdorf && altdorf < marienburg);
        (double u, double v) = Terrain.Projection.ToMap(reik.Line[^1].X, reik.Line[^1].Z);
        Assert.True(Terrain.Rasters.IsOpenSea(u, v));

        int Nearest(string city)
        {
            (double x, double z) = VectorHydrologySpline.PortOf(Atlas.FindCity(city)!, Terrain.Projection);
            int best = Enumerable.Range(0, reik.Line.Count).MinBy(i => Math.Pow(reik.Line[i].X - x, 2) + Math.Pow(reik.Line[i].Z - z, 2));
            Assert.True(Math.Sqrt(Math.Pow(reik.Line[best].X - x, 2) + Math.Pow(reik.Line[best].Z - z, 2)) < 5);
            return best;
        }
    }

    [Theory]
    [InlineData(MapSize.Compact)]
    [InlineData(MapSize.GrandOldWorld)]
    public void Every_navigable_river_is_navigable_from_end_to_end(MapSize size)
    {
        OldWorldTerrainEngine terrain = OldWorld.CreateTerrain(size);
        Assert.All(terrain.Hydrology.Courses.Where(c => c.River.Navigable), course =>
        {
            Assert.InRange(course.River.Width, 32, 64);
            // Вісь зміщено закрутами щонайбільше на кілька блоків, тому дивимось на найглибше місце поруч.
            Assert.All(course.Line, p => Assert.True(Around(p.X, p.Z, 14, terrain).Min() <= -5, $"{course.River.Id} is shallow at {p}"));
        });
    }

    [Theory]
    [InlineData("talabec", "reik")]
    [InlineData("stir", "reik")]
    [InlineData("aver", "upper_reik")]
    [InlineData("urskoy", "talabec")]
    public void Tributary_joins_its_river(string id, string into)
    {
        RiverCourse river = Terrain.Hydrology.Courses.First(c => c.River.Id == id), main = Terrain.Hydrology.Courses.First(c => c.River.Id == into);
        (double X, double Z) mouth = river.Line[^1];
        Assert.Equal(into, river.River.Into);
        double gap = Geometry.DistanceToLine([.. main.Line.Select(p => new[] { p.X, p.Z })], mouth.X, mouth.Z);
        Assert.True(gap < main.River.Width / 2 + 25, $"{gap:0} blocks short");
    }

    [Theory]
    [InlineData("barak_varr", "barak_varr_roads")]
    [InlineData("bordeleaux", "bordeleaux_roads")]
    [InlineData("winter_pyre", "winter_pyre_fjord")]
    public void Sea_port_has_a_fairway_to_open_water(string city, string fairway)
    {
        RiverCourse course = Terrain.Hydrology.Courses.First(c => c.River.Id == fairway);
        Assert.Contains(course.River.Points, p => p.City == city);
        (double u, double v) = Terrain.Projection.ToMap(course.Line[^1].X, course.Line[^1].Z);
        Assert.True(Terrain.Rasters.IsOpenSea(u, v));
    }

    [Fact]
    public void Plains_have_no_pixel_steps()
    {
        double steepest = 0;
        foreach ((double u, double v) in new[] { (0.41, 0.47), (0.45, 0.5), (0.5, 0.42), (0.21, 0.55), (0.62, 0.32) })
        {
            (double x0, double z0) = Terrain.Projection.ToBlocks(u, v);
            for (int i = 0; i < 200; i++) steepest = Math.Max(steepest, Math.Abs(Terrain.Natural(x0 + i, z0 + 7) - Terrain.Natural(x0 + i + 1, z0 + 7)));
        }

        Assert.True(steepest < 1.2, $"steepest step {steepest:0.00}");
    }

    [Fact]
    public void River_bank_is_a_slope_and_not_a_wall_of_water()
    {
        (double x, double z) = VectorHydrologySpline.PortOf(Atlas.FindCity("wurtbad")!, Terrain.Projection);
        bool reachedLand = false;
        for (int d = 0; d < 60; d++)
        {
            double here = Terrain.HeightAt(x, z + d), next = Terrain.HeightAt(x, z + d + 1);
            if (here >= 0) reachedLand = true;
            Assert.True(!reachedLand || Math.Abs(next - here) < 2.5, $"step at {d}");
        }

        Assert.True(reachedLand);
    }

    [Fact]
    public void Nothing_rises_above_the_height_limit()
        => Assert.All(Atlas.Mountains.SelectMany(m => m.Line), p =>
        {
            (double x, double z) = Terrain.Projection.ToBlocks(p[0], p[1]);
            Assert.InRange(Around(x, z, 200).Max(), 0, OldWorldTerrainEngine.MaxHeight);
        });

    [Fact]
    public void Norscan_fjord_has_cliffs_on_both_sides()
    {
        (double X, double Z) middle = Terrain.Hydrology.Courses.First(c => c.River.Id == "norscan_fjord_2").Line is var fjord ? fjord[fjord.Count / 2] : default;
        Assert.True(Terrain.HeightAt(middle.X, middle.Z) < -5);
        Assert.True(Terrain.HeightAt(middle.X - 90, middle.Z) > 25 && Terrain.HeightAt(middle.X + 90, middle.Z) > 25);
    }

    [Fact]
    public void Crag_operation_makes_a_flat_top_and_a_sheer_wall()
    {
        var crag = new GroundOp(GroundShape.Disc, GroundMode.Raise, 78, Radius: 100);
        Assert.Equal(98, crag.Apply(0, 0, 15, 20));
        Assert.Equal(98, crag.Apply(99, 0, 15, 20));
        Assert.Equal(15, crag.Apply(101, 0, 15, 20));
    }

    [Fact]
    public void Decoder_reads_every_png_filter_of_the_real_maps()
    {
        Assert.InRange(Terrain.Rasters.Height(0.5, 0.5), -50, 122);
        Assert.Throws<InvalidDataException>(() => PngImage.Decode([1, 2, 3]));
    }

    private static double AverageAlong(IReadOnlyList<double[]> line, double spread)
        => line.Average(p =>
        {
            (double x, double z) = Terrain.Projection.ToBlocks(p[0], p[1]);
            return Around(x, z, spread).Average();
        });

    private static IEnumerable<double> Around(double x, double z, double radius, OldWorldTerrainEngine? terrain = null)
    {
        for (int i = -4; i <= 4; i++)
        {
            for (int j = -4; j <= 4; j++) yield return (terrain ?? Terrain).HeightAt(x + i * radius / 4, z + j * radius / 4);
        }
    }
}
