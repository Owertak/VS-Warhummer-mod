using WarhammerOldWorld.Naval.Domain;

namespace WarhammerOldWorld.Tests;

public class NavalTests
{
    [Theory]
    [InlineData("empire", 4)]
    [InlineData("dwarfs", 4)]
    [InlineData("vampires", 4)]
    [InlineData("skaven", 3)]
    [InlineData("chaos", 3)]
    [InlineData("greenskins", 3)]
    public void Each_faction_has_its_canonical_fleet(string factionId, int expected)
        => Assert.Equal(expected, NavalVesselRegistry.OfFaction(factionId).Count());

    [Fact]
    public void Every_vessel_is_complete_and_unique()
    {
        IReadOnlyCollection<VesselSpec> all = NavalVesselRegistry.All;

        Assert.Equal(21, all.Count);
        Assert.Equal(21, all.Select(v => v.Id).Distinct().Count());
        Assert.Equal(21, all.Select(v => v.NameKey).Distinct().Count());
        Assert.All(all, v =>
        {
            Assert.True(v.DecelerationRate > 0, v.Id);
            Assert.True(v.DeckBounds.Width > 0 && v.DeckBounds.Length > v.DeckBounds.Width, v.Id);
            Assert.InRange(v.EmittedCorruption, 0, 5);
        });
    }

    [Fact]
    public void Only_corrupting_factions_emit_corruption()
    {
        string[] clean = ["empire", "dwarfs", "greenskins"];

        Assert.All(NavalVesselRegistry.All, v => Assert.Equal(!clean.Contains(v.FactionId), v.EmittedCorruption > 0));
    }

    [Fact]
    public void Bigger_ships_of_a_faction_carry_more_guns_and_brake_slower()
    {
        VesselSpec barge = NavalVesselRegistry.Get("empire_reik_river_barge");
        VesselSpec greatship = NavalVesselRegistry.Get("empire_imperial_greatship");

        Assert.True(greatship.Tier > barge.Tier);
        Assert.True(greatship.HardpointSlots.Total > barge.HardpointSlots.Total);
        Assert.True(greatship.DecelerationRate < barge.DecelerationRate);
    }

    [Fact]
    public void Submersible_deck_cannot_be_walked_while_moving()
        => Assert.False(NavalVesselRegistry.Get("dwarfs_nautilus").AllowDeckWalkWhileMoving);

    [Fact]
    public void Braking_does_not_depend_on_tick_rate()
    {
        double once = DeckTransformMath.Decelerate(8, 0.5, 1);
        double many = 8;
        for (int i = 0; i < 20; i++) many = DeckTransformMath.Decelerate(many, 0.5, 0.05);

        Assert.InRange(once, 0.01, 7.99);
        Assert.Equal(once, many, 6);
    }

    [Fact]
    public void Slow_ship_comes_to_a_full_stop_and_never_reverses()
    {
        Assert.Equal(0, DeckTransformMath.Decelerate(DeckTransformMath.StopSpeed / 2, 0.5, 0.05));
        Assert.Equal(-DeckTransformMath.Decelerate(4, 0.5, 1), DeckTransformMath.Decelerate(-4, 0.5, 1), 9);
    }

    [Fact]
    public void Stopping_distance_matches_the_simulated_run()
    {
        double speed = 6, travelled = 0;
        while (speed > 0)
        {
            travelled += speed * 0.001;
            speed = DeckTransformMath.Decelerate(speed, 0.5, 0.001);
        }

        Assert.Equal(travelled, DeckTransformMath.StoppingDistance(6, 0.5), 1);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1.1)]
    [InlineData(-2.5)]
    public void Deck_and_world_coordinates_round_trip(double yaw)
    {
        var pose = new DeckPose(100, 60, -40, yaw);
        var local = new DeckPoint(2, 1, -5);

        DeckPoint back = DeckTransformMath.WorldToDeck(pose, DeckTransformMath.DeckToWorld(pose, local));

        Assert.Equal(local.X, back.X, 9);
        Assert.Equal(local.Y, back.Y, 9);
        Assert.Equal(local.Z, back.Z, 9);
    }

    [Fact]
    public void Passenger_is_carried_and_turned_with_the_deck()
    {
        var before = new DeckPose(0, 60, 0, 0);
        var after = new DeckPose(10, 60, 0, Math.PI / 2);
        var passenger = new DeckPoint(0, 61, 5);

        DeckPoint carried = DeckTransformMath.CarryWithDeck(before, after, passenger);

        // Поворот не змінює відстані до центру палуби.
        Assert.Equal(5, Math.Sqrt(Math.Pow(carried.X - 10, 2) + Math.Pow(carried.Z, 2)), 9);
        Assert.Equal(0, carried.Z, 9);
        Assert.Equal(61, carried.Y, 9);
    }

    [Theory]
    [InlineData(0, 0.2, 0, true)]
    [InlineData(3.1, 0.2, 0, false)]
    [InlineData(0, 0.2, 10.1, false)]
    [InlineData(0, 9, 0, false)]
    public void Deck_bounds_decide_who_stands_on_it(double x, double y, double z, bool expected)
        => Assert.Equal(expected, new DeckBounds(Width: 6, Length: 20, Height: 3).Contains(new DeckPoint(x, y, z)));
}
