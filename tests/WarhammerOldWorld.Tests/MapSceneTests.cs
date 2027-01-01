using WarhammerOldWorld.Core.Simulation.Domain;
using Xunit;

namespace WarhammerOldWorld.Tests;

public sealed class MapSceneTests
{
    private static readonly StrategicAtlas Atlas = new(
        [new MapPlace("city", "crest-altdorf", 0, 0, MapDetail.Realm, 3), new MapPlace("town", "village", 400, 0, MapDetail.Roads), new MapPlace("inn", "inn", 900, 0, MapDetail.Wayside)], [], [], []);

    private static StrategicMapView View(double zoom)
    {
        var view = new StrategicMapView(280000, 0.5, 0.660714, 1200, 800);
        view.LookAt(0, 0, zoom);
        return view;
    }

    private static MapMarker Marker(string id, MarkerKind kind, double x = 0, double z = 0) => new(id, kind, x, z, "icon", "name");

    [Theory]
    [InlineData(0.2, 1)]
    [InlineData(1, 2)]
    [InlineData(4, 3)]
    public void ZoomingInRevealsLesserPlaces(double zoom, int expected) => Assert.Equal(expected, new MapScene(Atlas).Icons(View(zoom)).Count);

    [Theory]
    [InlineData(MarkerKind.Event, MapDetail.Realm)]
    [InlineData(MarkerKind.SpecialSite, MapDetail.Realm)]
    [InlineData(MarkerKind.Rumour, MapDetail.Realm)]
    [InlineData(MarkerKind.Traveller, MapDetail.Roads)]
    [InlineData(MarkerKind.Battlefield, MapDetail.Wayside)]
    [InlineData(MarkerKind.WildPlace, MapDetail.Wilds)]
    public void EveryMarkerKindHasItsZoomLevel(MarkerKind kind, MapDetail expected) => Assert.Equal(expected, MapScene.DetailOf(kind));

    [Fact]
    public void DeltasAddMoveAndRemoveMarkers()
    {
        var scene = new MapScene(Atlas);
        scene.Apply(true, [Marker("t1", MarkerKind.Traveller), Marker("t2", MarkerKind.Traveller)], [], [], null);
        scene.Apply(false, [Marker("t1", MarkerKind.Traveller, 70, 5)], ["t2"], [], null);
        MapMarker left = Assert.Single(scene.Markers);
        Assert.Equal((70, 5), (left.X, left.Z));
        Assert.Equal(2, scene.Revision);
    }

    [Fact]
    public void FullSnapshotForgetsEverythingBefore()
    {
        var scene = new MapScene(Atlas);
        scene.Apply(true, [Marker("old", MarkerKind.Event)], [], [new ChronicleEntry { Sequence = 9 }], [new CorruptionZone(0, 0, 50, 1)]);
        scene.Apply(true, [Marker("new", MarkerKind.Event)], [], [new ChronicleEntry { Sequence = 2 }], []);
        Assert.Equal("new", Assert.Single(scene.Markers).Id);
        Assert.Equal(2, Assert.Single(scene.Chronicle).Sequence);
        Assert.Empty(scene.LiveCorruption);
    }

    [Fact]
    public void ChronicleShowsNewestFirstWithoutRepeats()
    {
        var scene = new MapScene(Atlas);
        scene.Apply(true, [], [], [new ChronicleEntry { Sequence = 1 }, new ChronicleEntry { Sequence = 2 }], null);
        scene.Apply(false, [], [], [new ChronicleEntry { Sequence = 3 }, new ChronicleEntry { Sequence = 2 }], null);
        Assert.Equal([3, 2, 1], scene.Chronicle.Select(c => c.Sequence));
    }

    [Fact]
    public void MissingCorruptionKeepsTheLastOne()
    {
        var scene = new MapScene(Atlas);
        scene.Apply(true, [], [], [], [new CorruptionZone(5, 5, 900, 1), new CorruptionZone(0, 0, 0, 0)]);
        scene.Apply(false, [], [], [], null);
        Assert.Equal(900, Assert.Single(scene.LiveCorruption).Radius);
    }

    [Fact]
    public void CursorPicksTheTopmostIcon()
    {
        var scene = new MapScene(Atlas);
        scene.Apply(true, [Marker("e1", MarkerKind.Event)], [], [], null);
        StrategicMapView view = View(1);
        List<MapIcon> icons = scene.Icons(view);
        Assert.Equal("e1", MapScene.HitTest(icons, view.Width / 2, view.Height / 2)!.Id);
        Assert.Null(MapScene.HitTest(icons, 3, 3));
    }

    [Fact]
    public void OnlyEventsPulse()
    {
        var scene = new MapScene(Atlas);
        scene.Apply(true, [Marker("e1", MarkerKind.Event), Marker("s-x", MarkerKind.SpecialSite)], [], [], null);
        Assert.Equal("e1", Assert.Single(scene.Icons(View(1)), i => i.Pulses).Id);
    }

    [Fact]
    public void StraightRoadSimplifiesToItsEnds()
    {
        (double, double)[] line = [.. Enumerable.Range(0, 200).Select(i => (i * 10.0, i * 3.0))];
        Assert.Equal([(0, 0), (1990, 597)], StrategicAtlas.Simplify(line, 5));
    }

    [Fact]
    public void SimplifiedCurveStaysWithinTolerance()
    {
        (double X, double Z)[] line = [.. Enumerable.Range(0, 400).Select(i => (i * 20.0, 300 * Math.Sin(i / 30.0)))];
        IReadOnlyList<(int X, int Z)> simple = StrategicAtlas.Simplify(line, 10);
        Assert.InRange(simple.Count, 8, 80);
        Assert.All(line, p => Assert.InRange(Away(simple, p), 0, 11));
    }

    [Fact]
    public void PamphletsPreferFreshAndNearbyNews()
    {
        var engine = new StrategicSimulationEngine(new SimulationMap([new SimulationPlace("a", "a", 0, 0, 3, true, "r")], []), new StrategicState { LastHours = 0 });
        engine.Write("far", "scroll", 90000, 0);
        engine.Write("near", "scroll", 100, 0);
        Assert.Equal(["near", "far"], engine.NewsNear(0, 0, 5).Select(n => n.Key));
        Assert.Single(engine.NewsNear(0, 0, 1));
    }

    [Fact]
    public void AtlasKeepsSecretsOfTheWorld()
    {
        StrategicAtlas atlas = StrategicAtlas.Build(OldWorld.World.Home);
        string[] secret = [.. OldWorld.World.Home.Settlements.Catalog.SpecialSites.Select(s => s.NameKey)];
        Assert.DoesNotContain(atlas.Places, p => secret.Contains(p.Name));
        Assert.DoesNotContain(atlas.Places, p => p.Icon is "hatch" or "wild" && p.Name.Contains("poi", StringComparison.Ordinal));
        Assert.Equal(OldWorld.World.Home.Atlas.Cities.Count, atlas.Places.Count(p => p.Icon.StartsWith("crest-", StringComparison.Ordinal)));
        Assert.Contains(atlas.Places, p => p.Icon == "bridge");
        Assert.Contains(atlas.Places, p => p.Icon == "inn");
        // Пакет летить через мережу, тому лінії мусять лишатися легкими.
        Assert.InRange(atlas.Roads.Sum(r => r.Points.Count) + atlas.Rivers.Sum(r => r.Points.Count), 1000, 20000);
    }

    [Theory]
    [InlineData("vermintide", WorldEventType.Vermintide)]
    [InlineData("chaos_invasion", WorldEventType.ChaosInvasion)]
    [InlineData("Great-Waaagh", WorldEventType.GreatWaaagh)]
    public void EventTypeIsFoundInAnySpelling(string word, WorldEventType expected) => Assert.Equal(expected, StrategicSimulationEngine.FindType(word));

    [Fact]
    public void UnknownEventTypeIsNotGuessed() => Assert.Null(StrategicSimulationEngine.FindType("3"));

    private static double Away(IReadOnlyList<(int X, int Z)> line, (double X, double Z) p) => Enumerable.Range(1, line.Count - 1).Min(i =>
    {
        (double ax, double az) = line[i - 1];
        (double bx, double bz) = line[i];
        double t = Math.Clamp(((p.X - ax) * (bx - ax) + (p.Z - az) * (bz - az)) / ((bx - ax) * (bx - ax) + (bz - az) * (bz - az)), 0, 1);
        return Math.Sqrt(Math.Pow(ax + (bx - ax) * t - p.X, 2) + Math.Pow(az + (bz - az) * t - p.Z, 2));
    });
}
