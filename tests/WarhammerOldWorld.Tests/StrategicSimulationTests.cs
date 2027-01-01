using Newtonsoft.Json;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Simulation.Domain;

namespace WarhammerOldWorld.Tests;

public class StrategicSimulationTests
{
    private static readonly Lazy<SimulationMap> Shared = new(() => SimulationMap.From(OldWorld.World.Home));

    private static SimulationMap Map => Shared.Value;

    [Fact]
    public void Every_event_of_the_brief_is_in_the_table_and_there_are_at_least_fifteen()
    {
        Assert.Equal(Enum.GetValues<WorldEventType>().Order(), StrategicSimulationEngine.Events.Select(e => e.Type).Order());
        Assert.True(StrategicSimulationEngine.Events.Count >= 15);
        Assert.Equal(Enum.GetValues<TravellerKind>().Order(), StrategicSimulationEngine.Travellers.Select(t => t.Kind).Order());
    }

    [Fact]
    public void Event_and_traveller_regions_exist_in_the_atlas()
    {
        HashSet<string> regions = [.. OldWorld.Atlas.Regions.Select(r => r.Id)];
        Assert.All(StrategicSimulationEngine.Events.SelectMany(e => e.Regions).Concat(StrategicSimulationEngine.Travellers.SelectMany(t => t.Regions)), r => Assert.Contains(r, regions));
        Assert.All(StrategicSimulationEngine.Travellers.SelectMany(t => t.Goals), goal => Assert.NotNull(Map.Find(goal)));
    }

    [Fact]
    public void Every_kind_of_event_can_be_triggered()
    {
        StrategicSimulationEngine engine = Started();
        engine.AddBattlefield(0, 0, 50);
        foreach (WorldEventType type in Enum.GetValues<WorldEventType>())
        {
            WorldEvent? started = engine.Trigger(type);
            Assert.NotNull(started);
            Assert.Contains(engine.State.Chronicle, c => c.Key == engine.DefinitionOf(started).StartKey);
        }
    }

    [Fact]
    public void Event_can_be_sent_to_a_chosen_city()
    {
        WorldEvent started = Started().Trigger(WorldEventType.GreatWaaagh, "averheim")!;
        SimulationPlace city = Map.Find("averheim")!;
        Assert.Equal(("averheim", city.X, city.Z), (started.Place, started.X, started.Z));
        Assert.Null(Started().Trigger(WorldEventType.GreatWaaagh, "no_such_city"));
    }

    [Fact]
    public void Monument_needs_a_battlefield_and_stays_forever()
    {
        StrategicSimulationEngine engine = Started();
        engine.State.Battlefields.Clear();
        Assert.Null(engine.Trigger(WorldEventType.HistoricBattleMonument));
        engine.AddBattlefield(100, 200, 10);
        Battlefield greatest = engine.AddBattlefield(-3000, 500, 90);
        WorldEvent monument = engine.Trigger(WorldEventType.HistoricBattleMonument)!;
        Assert.Equal((greatest.X, greatest.Z, true), (monument.X, monument.Z, monument.Permanent));
        Assert.DoesNotContain(greatest, engine.State.Battlefields);
        engine.AdvanceTo(engine.State.LastHours + 24 * 13);
        Assert.Contains(engine.State.Events, e => e.Id == monument.Id);
    }

    [Fact]
    public void Roads_are_busy_from_the_first_days()
    {
        StrategicSimulationEngine engine = Started();
        Assert.True(engine.State.Travellers.Count(t => t.Kind == TravellerKind.Caravan) >= 15);
        Assert.Contains(engine.State.Travellers, t => t.Kind == TravellerKind.GoldTrain);
        Assert.All(engine.State.Travellers.Where(t => t.Kind == TravellerKind.GoldTrain), t => Assert.Equal("karaz_ankor", Map.Find(t.Origin)!.Region));
    }

    [Fact]
    public void Traveller_keeps_to_the_road_and_to_its_speed()
    {
        StrategicSimulationEngine engine = Started();
        Dictionary<int, (double X, double Z)> before = engine.State.Travellers.ToDictionary(t => t.Id, t => (t.X, t.Z));
        engine.AdvanceTo(engine.State.LastHours + 0.5);
        foreach (Traveller traveller in engine.State.Travellers.Where(t => before.ContainsKey(t.Id)))
        {
            (double x, double z) = before[traveller.Id];
            double moved = Math.Sqrt((x - traveller.X) * (x - traveller.X) + (z - traveller.Z) * (z - traveller.Z));
            Assert.InRange(moved, 0, engine.ProfileOf(traveller).Speed * 0.5 + 3);
            Assert.InRange(Map.Places.Count > 0 ? OldWorld.World.Home.Settlements.Roads.Nearest(traveller.X, traveller.Z)?.Distance ?? 99 : 99, 0, 4);
        }
    }

    [Fact]
    public void Route_joins_neighbouring_roads_end_to_end()
    {
        List<RouteLeg> route = Map.Route("altdorf", "karaz_a_karak")!;
        string at = "altdorf";
        foreach (RouteLeg leg in route)
        {
            Assert.Equal(at, leg.Reverse ? leg.To : leg.From);
            at = leg.Reverse ? leg.From : leg.To;
        }

        Assert.Equal("karaz_a_karak", at);
    }

    [Fact]
    public void There_is_no_road_to_nowhere()
    {
        Assert.Null(Map.Route("altdorf", "altdorf"));
        Assert.Null(Map.Route("altdorf", "no_such_city"));
    }

    [Fact]
    public void Two_servers_with_the_same_save_see_the_same_future()
    {
        StrategicSimulationEngine first = Started();
        StrategicSimulationEngine second = new(Map, Copy(first.State));
        first.AdvanceTo(first.State.LastHours + 150);
        second.AdvanceTo(second.State.LastHours + 150);
        Assert.Equal(JsonConvert.SerializeObject(first.State), JsonConvert.SerializeObject(second.State));
    }

    [Fact]
    public void A_season_of_war_stays_within_its_limits()
    {
        StrategicSimulationEngine engine = Started();
        int fought = 0;
        HashSet<WorldEventType> seen = [];
        for (int day = 0; day < 90; day++)
        {
            engine.AdvanceTo(engine.State.LastHours + 24);
            fought = Math.Max(fought, engine.State.Battlefields.Count);
            seen.UnionWith(engine.State.Events.Select(e => e.Type));
            Assert.True(engine.State.Chronicle.Count <= StrategicSimulationEngine.ChronicleSize);
            Assert.True(engine.State.Events.Count(e => !e.Permanent) <= StrategicSimulationEngine.MaxEvents);
            Assert.True(engine.State.Battlefields.Count <= StrategicSimulationEngine.MaxBattlefields);
            Assert.True(engine.State.Travellers.Count < 140);
        }

        Assert.True(fought > 0, "жодної битви за дев'яносто днів");
        Assert.True(seen.Count >= 8, $"лише {seen.Count} видів подій");
    }

    [Fact]
    public void Newcomer_does_not_meet_the_end_of_the_world()
    {
        StrategicSimulationEngine engine = Started();
        while (engine.State.LastHours < 24 * 14)
        {
            engine.AdvanceTo(engine.State.LastHours + 6);
            Assert.All(engine.State.Events, e => Assert.True(engine.DefinitionOf(e).FromDay <= engine.State.LastHours / 24, e.Type.ToString()));
        }
    }

    [Fact]
    public void Chronicle_keeps_the_newest_hundred()
    {
        StrategicSimulationEngine engine = Started();
        for (int i = 0; i < 250; i++) engine.Write("wholdworld:event-festival-start", "mug", i, 0, "wholdworld:settlement-altdorf");
        Assert.Equal(StrategicSimulationEngine.ChronicleSize, engine.State.Chronicle.Count);
        Assert.Equal(249, engine.State.Chronicle[^1].X);
        Assert.Equal(engine.State.Chronicle.Select(c => c.Sequence).Order(), engine.State.Chronicle.Select(c => c.Sequence));
    }

    [Fact]
    public void Corruption_of_an_event_fades_towards_its_edge()
    {
        StrategicSimulationEngine engine = Started();
        engine.State.Events.Clear();
        WorldEvent invasion = engine.Trigger(WorldEventType.ChaosInvasion, "praag")!;
        double radius = engine.DefinitionOf(invasion).Radius;
        Assert.True(engine.CorruptionAt(invasion.X, invasion.Z) > engine.CorruptionAt(invasion.X + radius / 2, invasion.Z));
        Assert.Equal(0, engine.CorruptionAt(invasion.X + radius + 1, invasion.Z));
    }

    [Fact]
    public void Meteorite_never_falls_into_the_sea()
    {
        var engine = new StrategicSimulationEngine(Map, new StrategicState(), (x, z) => OldWorld.World.HeightAt(x, z) > 0);
        engine.AdvanceTo(24);
        for (int i = 0; i < 20; i++)
        {
            WorldEvent star = engine.Trigger(WorldEventType.WarpstoneMeteoriteFall)!;
            Assert.True(OldWorld.World.HeightAt(star.X, star.Z) > 0 || Map.Find(star.Place)!.X == star.X);
        }
    }

    [Fact]
    public void Calendar_set_back_does_not_break_the_world()
    {
        StrategicSimulationEngine engine = Started();
        engine.AdvanceTo(5);
        Assert.Equal(5, engine.State.LastHours);
        engine.AdvanceTo(30);
        Assert.Equal(30, engine.State.LastHours);
    }

    [Fact]
    public void Year_of_sleep_is_cut_to_two_weeks()
    {
        StrategicSimulationEngine engine = Started();
        engine.AdvanceTo(engine.State.LastHours + 24 * 365);
        Assert.InRange(engine.State.Chronicle.Count, 1, StrategicSimulationEngine.ChronicleSize);
    }

    // ---------- Збереження ----------

    [Fact]
    public void Empty_save_gives_working_defaults()
    {
        StrategicState state = JsonConvert.DeserializeObject<StrategicState>("{}")!.Normalize();
        Assert.Equal((StrategicState.CurrentVersion, 1, 1, -1.0), (state.Version, state.NextId, state.NextSequence, state.LastHours));
        Assert.Empty(state.Travellers);
        Assert.Empty(state.Events);
        Assert.Empty(state.Chronicle);
        Assert.Empty(state.Battlefields);
        Assert.Empty(state.Cooldowns);
    }

    [Fact]
    public void Save_with_nulls_is_repaired()
    {
        const string broken = """{"Travellers":[null,{"Id":7,"Route":null}],"Events":null,"Chronicle":[{"Sequence":9,"Arguments":null}],"Battlefields":null,"Cooldowns":null}""";
        StrategicState state = JsonConvert.DeserializeObject<StrategicState>(broken)!.Normalize();
        Assert.Equal((8, 10), (state.NextId, state.NextSequence));
        Assert.Empty(Assert.Single(state.Travellers).Route);
        Assert.Empty(Assert.Single(state.Chronicle).Arguments);
        _ = new StrategicSimulationEngine(Map, state);
        Assert.Empty(state.Travellers);
    }

    [Fact]
    public void Save_survives_a_round_trip()
    {
        StrategicSimulationEngine engine = Started();
        engine.Trigger(WorldEventType.Vermintide, "nuln");
        engine.AdvanceTo(engine.State.LastHours + 60);
        string json = JsonConvert.SerializeObject(engine.State);
        Assert.Equal(json, JsonConvert.SerializeObject(JsonConvert.DeserializeObject<StrategicState>(json)!.Normalize()));
    }

    [Fact]
    public void New_models_have_sane_defaults()
    {
        Traveller traveller = JsonConvert.DeserializeObject<Traveller>("{}")!;
        Assert.Equal(("", "", 0, 0.0), (traveller.Origin, traveller.Destination, traveller.Leg, traveller.Along));
        Assert.Empty(traveller.Route);
        Assert.False(JsonConvert.DeserializeObject<WorldEvent>("{}")!.Permanent);
        Assert.Equal("scroll", JsonConvert.DeserializeObject<ChronicleEntry>("{}")!.Icon);
        Assert.Equal("", JsonConvert.DeserializeObject<Battlefield>("{}")!.Place);
        PlayerMapKnowledge knowledge = JsonConvert.DeserializeObject<PlayerMapKnowledge>("{}")!;
        Assert.Equal((1, false), (knowledge.Version, knowledge.HasWaypoint));
        Assert.Empty(knowledge.Discovered);
    }

    [Fact]
    public void Traveller_on_a_vanished_road_is_forgotten()
    {
        StrategicState state = Started().State;
        int before = state.Travellers.Count;
        state.Travellers[0].Route[0].To = "city_of_the_past";
        Assert.Equal(before - 1, new StrategicSimulationEngine(Map, state).State.Travellers.Count);
    }

    [Fact]
    public void Player_learns_a_place_once()
    {
        PlayerMapKnowledge knowledge = new();
        Assert.True(knowledge.Discover("mordheim"));
        Assert.False(knowledge.Discover("mordheim"));
        for (int i = 0; i < PlayerMapKnowledge.MaxPlaces + 5; i++) knowledge.Discover("wild" + i);
        Assert.Equal(PlayerMapKnowledge.MaxPlaces, knowledge.Discovered.Count);
    }

    // ---------- Знаки карти ----------

    [Fact]
    public void Undiscovered_site_is_only_a_rumour()
    {
        PlayerMapKnowledge knowledge = new();
        var markers = new SpecialSiteMarkers([("mordheim", "wholdworld:special-mordheim", "comet", 1000, 2000)], _ => knowledge);
        MapMarker rumour = Assert.Single(markers.Markers("anna"));
        Assert.Equal(MarkerKind.Rumour, rumour.Kind);
        Assert.DoesNotContain("mordheim", rumour.Name);
        double error = Math.Sqrt((rumour.X - 1000) * (rumour.X - 1000) + (rumour.Z - 2000) * (rumour.Z - 2000));
        Assert.InRange(error, SpecialSiteMarkers.RumourError * 0.3, SpecialSiteMarkers.RumourError);
        Assert.Equal(rumour, Assert.Single(markers.Markers("anna")));

        knowledge.Discover("mordheim");
        Assert.Equal((MarkerKind.SpecialSite, 1000.0, 2000.0), Assert.Single(markers.Markers("anna")) is var found ? (found.Kind, found.X, found.Z) : default);
    }

    [Fact]
    public void Delta_sends_only_what_changed()
    {
        var tracker = new MarkerTracker();
        MapMarker a = new("a", MarkerKind.Traveller, 0, 0, "coach", ""), b = a with { Id = "b" };
        Assert.Equal(2, tracker.Update([a, b]).Changed.Count);
        Assert.True(tracker.Update([a, b]).IsEmpty);
        MarkerDelta delta = tracker.Update([a with { X = 5 }]);
        Assert.Equal("a", Assert.Single(delta.Changed).Id);
        Assert.Equal("b", Assert.Single(delta.Removed));
    }

    [Fact]
    public void Simulation_shows_all_its_markers_with_unique_ids()
    {
        StrategicSimulationEngine engine = Started();
        engine.Trigger(WorldEventType.NurglePlague);
        engine.AddBattlefield(1, 1, 5);
        MapMarker[] markers = [.. new SimulationMarkers(engine).Markers("anna")];
        Assert.Equal(engine.State.Travellers.Count + engine.State.Events.Count + engine.State.Battlefields.Count, markers.Length);
        Assert.Equal(markers.Length, markers.Select(m => m.Id).Distinct().Count());
    }

    private static StrategicSimulationEngine Started()
    {
        var engine = new StrategicSimulationEngine(Map, new StrategicState());
        engine.AdvanceTo(12);
        engine.AdvanceTo(48);
        return engine;
    }

    private static StrategicState Copy(StrategicState state) => JsonConvert.DeserializeObject<StrategicState>(JsonConvert.SerializeObject(state))!;
}

public class StrategicMapViewTests
{
    private static StrategicMapView View() => new(280000, 0.5, 0.660714, 1200, 800);

    [Theory]
    [InlineData(0, 0)]
    [InlineData(-140000, -185000)]
    [InlineData(139999, 94999)]
    [InlineData(-24521, -68973)]
    public void World_and_map_coordinates_are_inverse(double x, double z)
    {
        StrategicMapView view = View();
        (double mapX, double mapY) = view.WorldToMap(x, z);
        (double backX, double backZ) = view.MapToWorld(mapX, mapY);
        Assert.Equal(x, backX, 4);
        Assert.Equal(z, backZ, 4);
        view.ZoomAt(3, 100, 700);
        (double screenX, double screenY) = view.WorldToScreen(x, z);
        (backX, backZ) = view.ScreenToWorld(screenX, screenY);
        Assert.Equal(x, backX, 4);
        Assert.Equal(z, backZ, 4);
    }

    [Fact]
    public void Map_centre_and_corners_land_on_the_picture()
    {
        (double x, double y) = View().WorldToMap(0, 0);
        Assert.Equal(2048, x, 3);
        Assert.Equal(0.660714 * 4096, y, 3);
        (x, y) = View().WorldToMap(-140000, -0.660714 * 280000);
        Assert.Equal(0, x, 3);
        Assert.Equal(0, y, 3);
    }

    [Fact]
    public void Wheel_keeps_the_point_under_the_cursor()
    {
        StrategicMapView view = View();
        (double x, double z) = view.ScreenToWorld(900, 200);
        view.ZoomAt(1.7, 900, 200);
        (double screenX, double screenY) = view.WorldToScreen(x, z);
        Assert.Equal(900, screenX, 6);
        Assert.Equal(200, screenY, 6);
    }

    [Fact]
    public void Zoom_stays_between_its_limits()
    {
        StrategicMapView view = View();
        for (int i = 0; i < 50; i++) view.ZoomAt(1.5, 0, 0);
        Assert.Equal(StrategicMapView.MaxZoom, view.Zoom);
        for (int i = 0; i < 90; i++) view.ZoomAt(0.7, 0, 0);
        Assert.Equal(StrategicMapView.MinZoom, view.Zoom);
    }

    [Theory]
    [InlineData(0.12, MapDetail.Realm)]
    [InlineData(1, MapDetail.Roads)]
    [InlineData(4, MapDetail.Wayside)]
    [InlineData(32, MapDetail.Wilds)]
    public void Closer_look_shows_smaller_places(double zoom, MapDetail expected) => Assert.Equal(expected, StrategicMapView.DetailAt(zoom));

    [Fact]
    public void Dragging_never_loses_the_map()
    {
        StrategicMapView view = View();
        view.Pan(1e7, -1e7);
        Assert.InRange(view.CenterX, 0, StrategicMapView.TextureSize);
        Assert.InRange(view.CenterY, 0, StrategicMapView.TextureSize);
    }

    [Fact]
    public void Chronicle_click_centres_the_place()
    {
        StrategicMapView view = View();
        view.LookAt(-24521, -68973, 4);
        (double x, double y) = view.WorldToScreen(-24521, -68973);
        Assert.Equal(600, x, 6);
        Assert.Equal(400, y, 6);
        Assert.True(view.Sees(-24521, -68973));
        Assert.False(view.Sees(100000, 0));
    }

    [Fact]
    public void Ride_between_capitals_takes_about_half_an_hour()
    {
        Assert.InRange(TravelTime.Minutes(23000, TravelTime.Riding), 30, 42);
        Assert.True(TravelTime.Minutes(23000, TravelTime.Walking) > TravelTime.Minutes(23000, TravelTime.Barge));
        Assert.Equal(1, TravelTime.Minutes(3, TravelTime.Walking));
    }
}
