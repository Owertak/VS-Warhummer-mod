using WarhammerOldWorld.Artillery.Domain;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.Factions.Empire.Domain;

namespace WarhammerOldWorld.Tests;

public class ArsenalTests
{
    private static readonly FirearmSpec Crossbow = FirearmRegistry.Get("reikland_crossbow");
    private static readonly FirearmSpec Repeater = FirearmRegistry.Get("nuln_repeater_handgun");
    private static readonly FirearmSpec Launcher = FirearmRegistry.Get("nuln_grenade_launcher");

    [Fact]
    public void Crossbow_is_drawn_and_then_takes_a_bolt()
    {
        LoadStep? draw = BlackpowderLoadCycle.NextStep(BlackpowderLoadState.Empty, Crossbow, _ => false);
        Assert.Equal(BlackpowderLoadState.PowderLoaded, draw?.To);
        Assert.Null(draw?.Consumes);

        Assert.Null(BlackpowderLoadCycle.NextStep(BlackpowderLoadState.PowderLoaded, Crossbow, m => m == LoadingMaterial.LeadShot));
        LoadStep? bolt = BlackpowderLoadCycle.NextStep(BlackpowderLoadState.PowderLoaded, Crossbow, m => m == LoadingMaterial.CrossbowBolt);
        Assert.Equal(BlackpowderLoadState.Ready, bolt?.To);
        Assert.Equal(LoadingMaterial.CrossbowBolt, bolt?.Consumes);
    }

    [Fact]
    public void Crossbow_ignores_rain_and_cartridges()
    {
        Assert.Equal(0, BlackpowderMisfireCalculator.GetChance(Crossbow, new FiringConditions(1, false)));
        Assert.Null(BlackpowderLoadCycle.NextStep(BlackpowderLoadState.Empty, Crossbow, m => m == LoadingMaterial.PaperCartridge)?.Consumes);
    }

    [Fact]
    public void Repeater_loads_every_barrel_at_once()
    {
        LoadStep? powder = BlackpowderLoadCycle.NextStep(BlackpowderLoadState.Empty, Repeater, m => m == LoadingMaterial.Blackpowder);
        Assert.Equal(Repeater.Capacity, powder?.Quantity);
        Assert.True(Repeater.Capacity > 1);
    }

    [Fact]
    public void Repeater_stays_ready_until_the_last_barrel_is_fired()
    {
        Assert.Equal((BlackpowderLoadState.Ready, 2), BlackpowderLoadCycle.AfterTrigger(misfired: false, shots: 3));
        Assert.Equal((BlackpowderLoadState.Empty, 0), BlackpowderLoadCycle.AfterTrigger(misfired: false, shots: 1));
    }

    [Fact]
    public void Misfire_keeps_the_remaining_shots()
        => Assert.Equal((BlackpowderLoadState.BallLoaded, 3), BlackpowderLoadCycle.AfterTrigger(misfired: true, shots: 3));

    [Fact]
    public void Grenade_launcher_needs_a_grenade_instead_of_a_ball()
    {
        Assert.Equal(LoadingMaterial.Grenade, BlackpowderLoadCycle.RequiredMaterial(BlackpowderLoadState.PowderLoaded, Launcher));
        Assert.Null(BlackpowderLoadCycle.NextStep(BlackpowderLoadState.Empty, Launcher, m => m == LoadingMaterial.PaperCartridge));
        Assert.True(Launcher.BlastRadius > 0);
    }

    [Fact]
    public void Lance_strikes_harder_from_the_saddle_only()
    {
        StateWeaponSpec lance = StateWeaponRegistry.Get("reikland_lance");
        Assert.Equal(0, MountedCharge.Bonus(4, lance.MountedMultiplier, mounted: false));
        Assert.True(MountedCharge.Bonus(4, lance.MountedMultiplier, mounted: true) >= 4);
        Assert.Equal(0, MountedCharge.Bonus(4, StateWeaponRegistry.Get("reikland_spear").MountedMultiplier, mounted: true));
    }

    [Fact]
    public void Every_weapon_belongs_to_a_known_state()
    {
        Assert.All(StateWeaponRegistry.All, w => Assert.NotNull(StateVisualRegistry.Get(w.StateId)));
        Assert.All(FieldGunRegistry.All, g => Assert.NotNull(StateVisualRegistry.Get(g.StateId)));
    }

    [Fact]
    public void Empire_fields_all_four_batteries()
        => Assert.Equal(
            [ArtilleryPieceKind.Cannon, ArtilleryPieceKind.Mortar, ArtilleryPieceKind.OrganGun, ArtilleryPieceKind.RocketBattery],
            FieldGunRegistry.All.Select(g => g.Kind).Order());

    [Fact]
    public void Gun_takes_powder_then_shot_and_nothing_when_ready()
    {
        FieldGunSpec cannon = FieldGunRegistry.Get("great_cannon");
        Assert.Equal((GunLoadStage.Powder, "blackpowder", cannon.PowderPerLoad), Describe(GunCrew.NextStep(GunLoadStage.Empty, cannon)));
        Assert.Equal((GunLoadStage.Ready, cannon.AmmoCode, cannon.AmmoPerLoad), Describe(GunCrew.NextStep(GunLoadStage.Powder, cannon)));
        Assert.Null(GunCrew.NextStep(GunLoadStage.Ready, cannon));

        static (GunLoadStage, string, int) Describe(GunStep? step) => (step!.To, step.ItemCode, step.Quantity);
    }

    [Fact]
    public void Full_crew_matches_the_table_and_a_lone_gunner_is_slower()
    {
        FieldGunSpec cannon = FieldGunRegistry.Get("great_cannon");
        double Total(int crew) => GunCrew.NextStep(GunLoadStage.Empty, cannon, crew)!.Seconds + GunCrew.NextStep(GunLoadStage.Powder, cannon, crew)!.Seconds;

        Assert.Equal(cannon.Piece.ReloadSeconds, Total(cannon.Piece.Crew), 6);
        Assert.Equal(Total(cannon.Piece.Crew), Total(20), 6);
        Assert.InRange(Total(1), Total(2) + 0.1, cannon.Piece.ReloadSeconds * 2);
    }

    [Theory]
    [InlineData(0, 100, 30, 30)]
    [InlineData(350, 10, 30, 10)]
    [InlineData(10, 350, 15, 355)]
    public void Gun_turns_the_short_way_and_not_too_fast(double current, double wanted, double limit, double expected)
        => Assert.Equal(expected, GunLaying.Turn(current, wanted, limit), 6);

    [Fact]
    public void Laying_on_a_target_uses_the_ballistic_table()
    {
        ArtilleryPieceSpec cannon = ArtilleryPieceRegistry.Get(ArtilleryPieceKind.Cannon);
        GunSolution near = GunLaying.Lay(cannon, 60, 0), far = GunLaying.Lay(cannon, 5000, 0);

        Assert.True(near.InRange);
        Assert.Equal(BallisticArcCalculator.Aim(cannon, 60, 0)!.Value, near.Elevation, 6);
        Assert.False(far.InRange);
        Assert.Equal(cannon.MaxElevation, far.Elevation);
    }

    [Theory]
    [InlineData(ArtilleryPieceKind.Mortar, 22)]
    [InlineData(ArtilleryPieceKind.RocketBattery, 22)]
    [InlineData(ArtilleryPieceKind.Cannon, 10)]
    [InlineData(ArtilleryPieceKind.OrganGun, 10)]
    public void Gun_reaches_targets_close_enough_to_see(ArtilleryPieceKind kind, double distance)
        => Assert.True(GunLaying.Lay(ArtilleryPieceRegistry.Get(kind), distance, 0).InRange);

    [Theory]
    [InlineData(ArtilleryPieceKind.Mortar)]
    [InlineData(ArtilleryPieceKind.RocketBattery)]
    public void Gun_too_close_to_the_target_shoots_as_short_as_it_can(ArtilleryPieceKind kind)
    {
        ArtilleryPieceSpec piece = ArtilleryPieceRegistry.Get(kind);

        GunSolution solution = GunLaying.Lay(piece, 3, 0);

        Assert.False(solution.InRange);
        Assert.Equal(piece.FiresHighArc ? piece.MaxElevation : piece.MinElevation, solution.Elevation);
    }

    [Theory]
    [InlineData(12, 1.0 / 30)]
    [InlineData(60, 0.1)]
    public void Shot_in_flight_follows_the_same_arc_at_any_tick_rate(double angle, double tick)
    {
        const double speed = 40;
        double radians = angle * Math.PI / 180;
        var flight = new ShotFlight((0, 0, 0), (speed * Math.Cos(radians), speed * Math.Sin(radians), 0));
        for (int i = 0; i < 20; i++) flight = flight.Advance(tick);

        Assert.Equal(BallisticArcCalculator.HeightAt(speed, angle, flight.Position.X), flight.Position.Y, 6);
    }

    [Fact]
    public void Blast_fades_from_the_centre_to_nothing_at_the_edge()
    {
        Assert.Equal(20, BlastDamage.At(20, 4, 0));
        Assert.InRange(BlastDamage.At(20, 4, 2), 5, 19);
        Assert.Equal(0, BlastDamage.At(20, 4, 4));
        Assert.Equal(0, BlastDamage.At(20, 0, 0));
    }
}
