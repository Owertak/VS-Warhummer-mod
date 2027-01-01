using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Tests;

/// <summary>Міста, збудовані на справжньому рельєфі кампанії.</summary>
public sealed class SettlementEngineTests
{
    private static SettlementEngine Engine => OldWorld.World.Home.Settlements;

    [Theory]
    [InlineData("miragliano")]
    [InlineData("magritta")]
    [InlineData("myrmidens")]
    [InlineData("sartosa")]
    [InlineData("skavenblight")]
    [InlineData("bay_of_blades")]
    [InlineData("barak_varr")]
    [InlineData("marienburg")]
    public void Canon_port_is_listed_as_a_port(string id) => Assert.NotNull(OldWorld.Atlas.FindCity(id)!.PortSide);

    [Theory]
    [InlineData("altdorf")]
    [InlineData("karaz_a_karak")]
    [InlineData("bay_of_blades")]
    public void City_grows_with_every_tier(string id)
    {
        SettlementSite site = Engine.Find(id)!;
        int[] blocks = [.. Enumerable.Range(1, 3).Select(tier => Engine.Blueprint(site, tier).Canvas.Cells().Count(c => c.Block > BlockCanvas.Air))];
        Assert.True(blocks[0] < blocks[1] && blocks[1] < blocks[2], string.Join(" < ", blocks));
    }

    [Fact]
    public void Same_city_is_built_the_same_twice()
    {
        SettlementSite site = Engine.Find("couronne")!;
        Func<int, int, double> ground = (x, z) => Engine.Terrain.HeightAt(site.X + x, site.Z + z);
        Assert.Equal(Text(Engine.BuildOn(site, 3, ground)), Text(Engine.BuildOn(site, 3, ground)));

        static IEnumerable<string> Text(SettlementBlueprint b) => b.Canvas.Cells().Select(c => $"{c.X},{c.Y},{c.Z},{b.Canvas.Palette[c.Block]}").Order();
    }

    [Fact]
    public void Chunks_do_not_depend_on_the_order_they_are_made()
    {
        SettlementSite site = Engine.Find("averheim")!;
        (int X, int Z)[] chunks = [.. from x in Enumerable.Range(-3, 7) from z in Enumerable.Range(-3, 7) select ((site.X >> 5) + x, (site.Z >> 5) + z)];
        // Другий світ щойно завантажено: його кеш порожній, тож спільного стану з першим немає.
        var fresh = new ChunkBlueprintStamper(WarhammerOldWorldFresh().Home.Settlements);
        var forward = chunks.ToDictionary(c => c, c => Stamp(OldWorld.World.Home.Stamper, c));
        var backward = chunks.Reverse().ToDictionary(c => c, c => Stamp(fresh, c));
        Assert.All(chunks, c => Assert.Equal(forward[c], backward[c]));

        static WarhammerWorld WarhammerOldWorldFresh() => WarhammerWorld.Load(OldWorld.Read, OldWorld.List, MapSize.GrandOldWorld);
    }

    [Fact]
    public void Stamped_chunks_hold_the_whole_city_and_nothing_outside_their_borders()
    {
        SettlementSite site = Engine.Find("averheim")!;
        BlockCanvas canvas = Engine.Blueprint(site).Canvas;
        int cut = 0;
        for (int x = -8; x <= 8; x++)
        {
            for (int z = -8; z <= 8; z++) cut += canvas.CellsIn(((site.X >> 5) + x) * 32 - site.X, ((site.Z >> 5) + z) * 32 - site.Z, 32).Count();
        }

        Assert.Equal(canvas.Cells().Count(), cut);
        foreach ((int x, int z) in new[] { (site.X >> 5, site.Z >> 5), ((site.X >> 5) - 2, (site.Z >> 5) + 1) })
        {
            Assert.All(Stamp(OldWorld.World.Home.Stamper, (x, z)).Keys, k => Assert.Equal((x, z), (k.X >> 5, k.Z >> 5)));
        }
    }

    [Fact]
    public void Transplanted_city_keeps_its_river_and_meets_the_local_ground()
    {
        SettlementSite site = Engine.Find("altdorf")!;
        Func<int, int, double> ground = Engine.TransplantedGround(site, (_, _) => 40);
        Assert.Equal(40, ground(site.Plan.Radius + site.Plan.Skirt + 5, 0));
        Assert.Contains(Enumerable.Range(-site.Plan.Radius, site.Plan.Radius * 2), z => ground(0, z) < 0 || ground(z, 0) < 0);
    }

    [Fact]
    public void Skaven_holes_open_on_dry_land()
    {
        Assert.NotEmpty(Engine.Tunnels.Nests);
        Assert.All(Engine.Tunnels.Nests, n => Assert.True(Engine.Terrain.HeightAt(n.X, n.Z) >= 0, $"{n}"));
    }

    [Theory]
    [InlineData("miragliano")]
    [InlineData("magritta")]
    [InlineData("karak_izor")]
    public void Skaven_dig_under_the_southern_city(string id)
    {
        (int x, int z) = WarpTunnels.HatchOf(Engine.Find(id)!);
        (int _, int y, int _) = Engine.Tunnels.Nests.Single(n => (n.X, n.Z) == (x, z));
        Assert.InRange(y + 109, 15, 55);
        HashSet<string> roles = [];
        Engine.Tunnels.Paint(x >> 5, z >> 5, (_, _, _, role) => roles.Add(role));
        Assert.Contains("air", roles);
    }

    private static Dictionary<(int X, int Y, int Z), string> Stamp(ChunkBlueprintStamper stamper, (int X, int Z) chunk)
    {
        Dictionary<(int X, int Y, int Z), string> blocks = [];
        stamper.Stamp(chunk.X, chunk.Z, (x, y, z, code) => blocks[(x, y, z)] = code);
        return blocks;
    }
}
