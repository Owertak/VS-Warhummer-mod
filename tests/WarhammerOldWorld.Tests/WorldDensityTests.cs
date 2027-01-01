using System.Text;
using System.Text.Json;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Simulation.Domain;
using Xunit;

namespace WarhammerOldWorld.Tests;

/// <summary>Версія 0.3.2: густіший світ, нові міста, підписи карти без наїздів.</summary>
public sealed class WorldDensityTests
{
    private static SettlementEngine Engine => OldWorld.World.Home.Settlements;

    private static readonly Lazy<StrategicAtlas> LazyMap = new(() => StrategicAtlas.Build(OldWorld.World.Home));

    public static TheoryData<string> NewTowns => [.. Towns032.Ids];

    [Fact]
    public void The_old_world_has_at_least_seventy_eight_named_places()
        => Assert.True(OldWorld.Atlas.Cities.Count >= 78, $"{OldWorld.Atlas.Cities.Count}");

    [Theory]
    [MemberData(nameof(NewTowns))]
    public void New_town_has_room_to_live_and_a_way_in(string id)
    {
        SettlementSite town = Engine.Find(id)!;
        double nearest = Engine.Sites.Where(s => s.IsCity && s != town).Min(s => Math.Sqrt(Math.Pow(s.X - town.X, 2) + Math.Pow(s.Z - town.Z, 2)));
        Assert.True(nearest >= 10000, $"{id}: {nearest:0}");
        Assert.Contains(Engine.Roads.Roads, r => r.From == id || r.To == id);
        Assert.True(OldWorld.Atlas.Villages.Count(v => v.Parent == id) >= 2, id);
    }

    [Fact]
    public void No_two_settlements_overlap()
    {
        SettlementSite[] sites = [.. Engine.Sites];
        List<string> close = [];
        for (int i = 0; i < sites.Length; i++)
        {
            for (int j = i + 1; j < sites.Length; j++)
            {
                double dx = sites[i].X - sites[j].X, dz = sites[i].Z - sites[j].Z, reach = sites[i].Plan.Radius + sites[j].Plan.Radius;
                if (dx * dx + dz * dz < reach * reach) close.Add($"{sites[i].Id}+{sites[j].Id}");
            }
        }

        Assert.Empty(close);
    }

    [Fact]
    public void Wild_lands_are_thick_with_places_of_every_sort()
    {
        var wild = Engine.Wilderness;
        var spots = wild.Corridor.Concat(wild.Inland).ToArray();
        Assert.True(spots.Count(s => s.Genome is not null) >= 200);
        Assert.True(spots.Count(s => s.Post is not null) >= 200);
    }

    [Theory]
    [InlineData("settlement-eldertholl", "Ельдерхолл")]
    [InlineData("special-brass-keep", "Латунна фортеця")]
    [InlineData("special-ladys-lake", "Озеро Пані")]
    [InlineData("special-bugmans-brewery", "Броварня Багмана")]
    public void Renamed_places_keep_their_new_names(string key, string name) => Assert.Equal(name, Lang("uk")[key]);

    [Theory]
    [InlineData("Гай Драйчі")]
    [InlineData("Хель-Фенн")]
    public void Renamed_groves_are_in_the_language_file(string name) => Assert.Contains(Lang("uk").Values, v => v.Contains(name, StringComparison.Ordinal));

    [Theory]
    [InlineData("Ельдертолл")]
    [InlineData("Мідна фортеця")]
    [InlineData("Гай Дрихи")]
    [InlineData("Гел Фенн")]
    [InlineData("Озеро Леді")]
    [InlineData("Руїни броварні")]
    public void Old_names_are_gone(string name) => Assert.DoesNotContain(Lang("uk").Values, v => v.Contains(name, StringComparison.OrdinalIgnoreCase));

    [Fact]
    public void Map_names_five_seas_three_ranges_and_the_passes()
    {
        MapCaption[] captions = [.. LazyMap.Value.Captions];
        Assert.True(captions.Count(c => c.Sea) >= 5);
        Assert.Equal(3, captions.Count(c => !c.Sea));
        Assert.All(captions, c => Assert.True(Lang("uk").ContainsKey(c.Name.Split(':')[^1]), c.Name));
        Assert.True(LazyMap.Value.Passes.Count >= 5);
    }

    [Fact]
    public void Map_ranks_capitals_above_towns_and_hides_small_places_until_close()
    {
        MapPlace[] places = [.. LazyMap.Value.Places];
        MapPlace capital = places.Single(p => p.Icon == "crest-altdorf"), town = places.Single(p => p.Icon == "crest-lyonesse");
        MapPlace village = places.First(p => p.Icon == "village");
        Assert.Equal((StrategicAtlas.CapitalTier, StrategicAtlas.TownTier), (capital.Tier, town.Tier));
        Assert.Equal(0, MapScene.MinZoomOf(capital));
        Assert.Equal(MapScene.TownZoom, MapScene.MinZoomOf(town));
        Assert.Equal(MapScene.VillageZoom, MapScene.MinZoomOf(village));
    }

    [Fact]
    public void Labels_never_overlap_each_other_or_the_icons()
    {
        var random = new Random(32);
        LabelRequest[] requests = [.. Enumerable.Range(0, 300).Select(i => new LabelRequest($"n{i}", random.Next(1000), random.Next(800), 8, 60, 14, i % 3))];
        LabelBox[] icons = [.. requests.Select(r => new LabelBox(r.X - r.Half, r.Y - r.Half, r.X + r.Half, r.Y + r.Half))];
        List<PlacedLabel> placed = LabelLayout.Place(requests, icons, 1000, 800);
        Assert.NotEmpty(placed);
        for (int i = 0; i < placed.Count; i++)
        {
            Assert.DoesNotContain(icons, placed[i].Box.Overlaps);
            for (int j = i + 1; j < placed.Count; j++) Assert.False(placed[i].Box.Overlaps(placed[j].Box));
        }
    }

    [Fact]
    public void Layout_is_the_same_every_time_and_the_important_label_wins()
    {
        LabelRequest[] requests = [new("b", 100, 100, 8, 60, 14, 1), new("a", 100, 100, 8, 60, 14, 5)];
        List<PlacedLabel> first = LabelLayout.Place(requests, [], 400, 300);
        Assert.Equal(first, LabelLayout.Place(requests, [], 400, 300));
        Assert.Equal(1, first[0].Index);
        Assert.False(first[0].Leader);
    }

    [Fact]
    public void A_label_pushed_far_from_its_icon_gets_a_leader_line()
    {
        // Все, що ближче дев'яти пікселів від знака, зайняте.
        var wall = new LabelBox(85, 85, 115, 115);
        PlacedLabel only = Assert.Single(LabelLayout.Place([new("a", 100, 100, 8, 40, 10, 1)], [wall], 400, 300));
        Assert.True(only.Leader);
        Assert.False(only.Box.Overlaps(wall));
    }

    [Fact]
    public void Every_capital_gets_its_name_on_the_whole_continent_view()
    {
        var view = new StrategicMapView(OldWorld.World.Home.Terrain.Projection.Size, OldWorld.Atlas.Origin[0], OldWorld.Atlas.Origin[1], 4096, 4096);
        view.LookAt(0, 0, 1);
        MapPlace[] capitals = [.. LazyMap.Value.Places.Where(p => p.Tier == StrategicAtlas.CapitalTier)];
        LabelRequest[] requests = [.. capitals.Select(p =>
        {
            (double x, double y) = view.WorldToScreen(p.X, p.Z);
            return new LabelRequest(p.Name, x, y, 32, 150, 24, 3);
        }).Where(r => r.X >= 0 && r.Y >= 0 && r.X <= 4096 && r.Y <= 4096)];
        Assert.True(requests.Length >= 20);
        string[] named = [.. LabelLayout.Place(requests, [], 4096, 4096).Select(p => requests[p.Index].Text)];
        string lost = string.Join("; ", requests.Where(r => !named.Contains(r.Text)).Select(r => $"{r.Text.Split('-', 2)[1]} {r.X:0} {r.Y:0}"));
        Assert.True(lost.Length == 0, lost);
    }

    private static Dictionary<string, string> Lang(string code)
        => JsonSerializer.Deserialize<Dictionary<string, string>>(Encoding.UTF8.GetString(OldWorld.Read($"lang/{code}.json")).TrimStart('\uFEFF'))!;
}
