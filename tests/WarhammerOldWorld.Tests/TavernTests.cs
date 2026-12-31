using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.Taverns.Domain;

namespace WarhammerOldWorld.Tests;

public class TavernTests
{
    public static TheoryData<string> States => [.. TavernStyleRegistry.All.Select(s => s.StateId)];

    [Theory]
    [MemberData(nameof(States))]
    public void Style_defines_a_block_for_every_role(string stateId)
    {
        TavernStyle style = TavernStyleRegistry.Get(stateId);

        Assert.NotNull(StateVisualRegistry.Get(stateId));
        Assert.Equal(Enum.GetValues<TavernRole>(), style.Blocks.Keys.Order());
        Assert.All(style.Blocks.Values, code => Assert.Contains(':', code));
    }

    [Theory]
    [MemberData(nameof(States))]
    public void Every_tavern_works_as_a_tavern(string stateId)
    {
        TavernBlueprint tavern = TavernBlueprint.Create(TavernStyleRegistry.Get(stateId));
        ILookup<TavernRole, TavernCell> byRole = tavern.Cells.ToLookup(c => c.Role);

        Assert.All(Enum.GetValues<TavernRole>().Except([TavernRole.Plinth]), role => Assert.NotEmpty(byRole[role]));
        Assert.Single(byRole[TavernRole.Door]);
        Assert.Single(byRole[TavernRole.ContractBoard]);
        Assert.Single(byRole[TavernRole.Sign]);
        Assert.True(byRole[TavernRole.Banner].Count() >= 3);
    }

    [Theory]
    [MemberData(nameof(States))]
    public void Player_can_walk_from_the_door_to_the_hearth(string stateId)
    {
        TavernBlueprint tavern = TavernBlueprint.Create(TavernStyleRegistry.Get(stateId));
        HashSet<(int, int, int)> solid = [.. tavern.Cells.Where(c => !Passable(c.Role)).Select(c => (c.X, c.Y, c.Z))];
        bool Free(int x, int z) => !solid.Contains((x, 1, z)) && !solid.Contains((x, 2, z));

        var queue = new Queue<(int X, int Z)>([(0, -2)]);
        HashSet<(int X, int Z)> reached = [(0, -2)];
        while (queue.TryDequeue(out (int X, int Z) at))
        {
            foreach ((int X, int Z) next in new[] { (at.X + 1, at.Z), (at.X - 1, at.Z), (at.X, at.Z + 1), (at.X, at.Z - 1) })
            {
                if (next is { X: >= -5 and <= 5, Z: >= -2 and <= 8 } && Free(next.X, next.Z) && reached.Add(next)) queue.Enqueue(next);
            }
        }

        TavernCell hearth = tavern.Cells.First(c => c.Role == TavernRole.Hearth && c.X > 0);
        TavernCell barrel = tavern.Cells.First(c => c.Role == TavernRole.Barrel);
        TavernCell board = tavern.Cells.Single(c => c.Role == TavernRole.ContractBoard);
        Assert.Contains((hearth.X - 1, hearth.Z), reached);
        Assert.Contains((barrel.X, barrel.Z - 1), reached);
        Assert.Contains((board.X - 1, board.Z), reached);
    }

    [Theory]
    [MemberData(nameof(States))]
    public void Walls_and_roof_keep_the_rain_out(string stateId)
    {
        TavernBlueprint tavern = TavernBlueprint.Create(TavernStyleRegistry.Get(stateId));
        HashSet<(int X, int Z)> covered = [.. tavern.Cells.Where(c => c.Y >= 4 && c.Role is TavernRole.RoofSlope or TavernRole.RoofFill
            or TavernRole.FrameBeam or TavernRole.Chimney).Select(c => (c.X, c.Z))];

        for (int x = -5; x <= 5; x++)
        {
            for (int z = 0; z < TavernBlueprint.Depth; z++) Assert.Contains((x, z), covered);
        }
    }

    [Fact]
    public void States_build_differently_not_just_in_other_colours()
    {
        var shapes = TavernStyleRegistry.All.Select(s => string.Join(';', TavernBlueprint.Create(s).Cells.Select(c => (c.X, c.Y, c.Z, c.Role))));

        Assert.Equal(TavernStyleRegistry.All.Count, shapes.Distinct().Count());
    }

    [Fact]
    public void Blueprint_is_deterministic_and_has_one_block_per_cell()
    {
        TavernStyle style = TavernStyleRegistry.Get("empire_reikland");
        TavernBlueprint tavern = TavernBlueprint.Create(style, TavernSide.West);

        Assert.Equal(tavern.Cells, TavernBlueprint.Create(style, TavernSide.West).Cells);
        Assert.Equal(tavern.Cells.Count, tavern.Cells.Select(c => (c.X, c.Y, c.Z)).Distinct().Count());
    }

    [Theory]
    [InlineData(TavernSide.North, 0, -1)]
    [InlineData(TavernSide.East, 1, 0)]
    [InlineData(TavernSide.South, 0, 1)]
    [InlineData(TavernSide.West, -1, 0)]
    public void Facade_faces_the_requested_side(TavernSide front, int outX, int outZ)
    {
        TavernBlueprint tavern = TavernBlueprint.Create(TavernStyleRegistry.Get("empire_reikland"), front);
        TavernCell door = tavern.Cells.Single(c => c.Role == TavernRole.Door);
        TavernCell board = tavern.Cells.Single(c => c.Role == TavernRole.ContractBoard);

        Assert.Equal((0, 0), (door.X, door.Z));
        Assert.Equal(front, door.Side);
        Assert.True(board.X * outX + board.Z * outZ > 0);
        Assert.Equal(((int)front + 2) % 4, (int)board.Side);
    }

    [Theory]
    [InlineData("reikland", "empire_reikland")]
    [InlineData("NULN", "empire_nuln")]
    [InlineData("middenland", "empire_middenland")]
    public void Command_names(string name, string stateId)
        => Assert.Equal(stateId, TavernStyleRegistry.FindByCommandName(name)?.StateId);

    [Theory]
    [InlineData(1)]
    [InlineData(0.25)]
    public void Wayside_taverns_stand_in_reikland_and_apart(double scale)
    {
        var map = new OldWorldProvinceRegistry(scale);
        for (int seed = 0; seed < 25; seed++)
        {
            IReadOnlyList<TavernSite> sites = TavernSitePlanner.Plan(map, seed);

            Assert.InRange(sites.Count, 3, 12);
            Assert.Equal(sites, TavernSitePlanner.Plan(map, seed));
            Assert.All(sites, s => Assert.Equal(ProvinceId.Reikland, map.GetProvinceAt(s.X, 100, s.Z).Id));
            Assert.All(sites, a => Assert.All(sites.Where(b => b != a), b =>
                Assert.True(Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z)) >= TavernSitePlanner.MinDistance * scale - 2)));
        }
    }

    [Fact]
    public void Tavern_needs_dry_and_fairly_flat_ground()
    {
        Assert.Equal(111, TavernGround.ChooseFloor([110, 111, 111, 112, 114], hasWater: false));
        Assert.Null(TavernGround.ChooseFloor([110, 116], hasWater: false));
        Assert.Null(TavernGround.ChooseFloor([110, 110], hasWater: true));
        Assert.Null(TavernGround.ChooseFloor([], hasWater: false));
    }

    private static bool Passable(TavernRole role)
        => role is TavernRole.Door or TavernRole.Banner or TavernRole.WallLantern or TavernRole.HangingLantern or TavernRole.Sign;
}
