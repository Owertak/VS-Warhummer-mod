using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.Factions.Empire.Domain;

namespace WarhammerOldWorld.Tests;

public class BlackpowderTests
{
    private static readonly FirearmSpec Handgun = FirearmRegistry.Get("nuln_handgun");
    private static readonly FirearmSpec Pistol = FirearmRegistry.Get("reikland_flintlock_pistol");
    private static readonly LoadingMaterial[] Loose = [LoadingMaterial.Blackpowder, LoadingMaterial.LeadShot];

    [Fact]
    public void Loose_powder_and_ball_take_three_steps()
    {
        List<LoadStep> steps = LoadFully(Handgun, Loose);

        Assert.Equal(
            [BlackpowderLoadState.PowderLoaded, BlackpowderLoadState.BallLoaded, BlackpowderLoadState.Ready],
            steps.Select(s => s.To));
        Assert.Equal([LoadingMaterial.Blackpowder, LoadingMaterial.LeadShot, null], steps.Select(s => s.Consumes));
    }

    [Fact]
    public void Cartridge_loads_in_one_step_and_is_preferred()
    {
        LoadStep step = Assert.Single(LoadFully(Handgun, [.. Loose, LoadingMaterial.PaperCartridge]));

        Assert.Equal(BlackpowderLoadState.Ready, step.To);
        Assert.Equal(LoadingMaterial.PaperCartridge, step.Consumes);
    }

    [Theory]
    [InlineData("nuln_handgun")]
    [InlineData("reikland_flintlock_pistol")]
    public void Cartridge_is_faster_than_loose_loading(string code)
    {
        FirearmSpec spec = FirearmRegistry.Get(code);
        Assert.True(spec.CartridgeSeconds < LoadFully(spec, Loose).Sum(s => s.Seconds) * 0.75f);
    }

    [Fact]
    public void Cartridge_does_not_help_a_half_loaded_gun()
        => Assert.Null(BlackpowderLoadCycle.NextStep(BlackpowderLoadState.PowderLoaded, Handgun, m => m == LoadingMaterial.PaperCartridge));

    [Theory]
    [InlineData(BlackpowderLoadState.Empty, LoadingMaterial.Blackpowder)]
    [InlineData(BlackpowderLoadState.PowderLoaded, LoadingMaterial.LeadShot)]
    public void Missing_material_stops_loading(BlackpowderLoadState state, LoadingMaterial missing)
    {
        Assert.Null(BlackpowderLoadCycle.NextStep(state, Handgun, _ => false));
        Assert.Equal(missing, BlackpowderLoadCycle.RequiredMaterial(state));
    }

    [Fact]
    public void Priming_needs_no_material()
    {
        LoadStep? step = BlackpowderLoadCycle.NextStep(BlackpowderLoadState.BallLoaded, Handgun, _ => false);

        Assert.Equal(BlackpowderLoadState.Ready, step?.To);
        Assert.Null(BlackpowderLoadCycle.RequiredMaterial(BlackpowderLoadState.BallLoaded));
    }

    [Fact]
    public void Ready_gun_has_nothing_to_load()
        => Assert.Null(BlackpowderLoadCycle.NextStep(BlackpowderLoadState.Ready, Handgun, _ => true));

    [Fact]
    public void Shot_empties_the_barrel_and_misfire_only_burns_the_priming()
    {
        Assert.Equal(BlackpowderLoadState.Empty, BlackpowderLoadCycle.AfterTrigger(misfired: false));
        Assert.Equal(BlackpowderLoadState.BallLoaded, BlackpowderLoadCycle.AfterTrigger(misfired: true));
    }

    [Theory]
    [InlineData(99, BlackpowderLoadState.Empty)]
    [InlineData(-1, BlackpowderLoadState.Empty)]
    [InlineData(3, BlackpowderLoadState.Ready)]
    public void Unknown_saved_state_is_an_empty_gun(int saved, BlackpowderLoadState expected)
        => Assert.Equal(expected, BlackpowderLoadCycle.Restore(saved));

    [Fact]
    public void Dry_weather_rarely_misfires()
        => Assert.InRange(BlackpowderMisfireCalculator.GetChance(Pistol, new FiringConditions(Rain: 0, Submerged: false)), 0, 0.05f);

    [Fact]
    public void Rain_misfires_match_the_design()
    {
        var rain = new FiringConditions(Rain: 0.4f, Submerged: false);

        Assert.Equal(0.30f, BlackpowderMisfireCalculator.GetChance(Pistol, rain), 3);
        Assert.Equal(0.12f, BlackpowderMisfireCalculator.GetChance(Handgun, rain), 3);
    }

    [Fact]
    public void Drizzle_is_better_than_a_downpour()
    {
        float drizzle = BlackpowderMisfireCalculator.GetChance(Pistol, new FiringConditions(0.05f, false));

        Assert.InRange(drizzle, Pistol.DryMisfireChance + 0.01f, Pistol.RainMisfireChance - 0.01f);
    }

    [Theory]
    [InlineData("nuln_handgun")]
    [InlineData("reikland_flintlock_pistol")]
    public void Nothing_fires_under_water(string code)
    {
        var water = new FiringConditions(Rain: 0, Submerged: true);

        Assert.Equal(1, BlackpowderMisfireCalculator.GetChance(FirearmRegistry.Get(code), water));
        Assert.True(BlackpowderMisfireCalculator.Misfires(FirearmRegistry.Get(code), water, roll: 0.9999));
    }

    [Fact]
    public void Misfire_roll_is_compared_with_the_chance()
    {
        var rain = new FiringConditions(1, false);

        Assert.True(BlackpowderMisfireCalculator.Misfires(Handgun, rain, roll: 0.119));
        Assert.False(BlackpowderMisfireCalculator.Misfires(Handgun, rain, roll: 0.121));
    }

    [Fact]
    public void Pistol_reloads_faster_and_suffers_less_from_movement()
    {
        Assert.True(LoadFully(Pistol, Loose).Sum(s => s.Seconds) < LoadFully(Handgun, Loose).Sum(s => s.Seconds));
        Assert.True(Pistol.CartridgeSeconds < Handgun.CartridgeSeconds);
        Assert.True(MovingPenalty(Pistol) < MovingPenalty(Handgun));
    }

    [Fact]
    public void Handgun_is_more_accurate_and_hits_harder()
    {
        Assert.True(BlackpowderAccuracy.GetSpread(Handgun, Handgun.AimSeconds, false) < BlackpowderAccuracy.GetSpread(Pistol, Pistol.AimSeconds, false));
        Assert.True(Handgun.Damage > Pistol.Damage);
    }

    [Fact]
    public void Aiming_longer_narrows_the_spread_down_to_a_floor()
    {
        float hip = BlackpowderAccuracy.GetSpread(Handgun, 0, false);
        float half = BlackpowderAccuracy.GetSpread(Handgun, Handgun.AimSeconds / 2, false);
        float full = BlackpowderAccuracy.GetSpread(Handgun, Handgun.AimSeconds, false);

        Assert.True(hip > half && half > full);
        Assert.Equal(full, BlackpowderAccuracy.GetSpread(Handgun, 60, false));
        Assert.Equal(Handgun.Spread, full, 5);
    }

    [Fact]
    public void Firearms_belong_to_known_states()
        => Assert.All(FirearmRegistry.All, f => Assert.NotNull(StateVisualRegistry.Get(f.StateId)));

    private static float MovingPenalty(FirearmSpec spec)
        => BlackpowderAccuracy.GetSpread(spec, spec.AimSeconds, true) - BlackpowderAccuracy.GetSpread(spec, spec.AimSeconds, false);

    private static List<LoadStep> LoadFully(FirearmSpec spec, LoadingMaterial[] carried)
    {
        List<LoadStep> steps = [];
        BlackpowderLoadState state = BlackpowderLoadState.Empty;
        while (BlackpowderLoadCycle.NextStep(state, spec, m => carried.Contains(m)) is { } step)
        {
            Assert.Equal(state, step.From);
            steps.Add(step);
            state = step.To;
        }

        Assert.Equal(BlackpowderLoadState.Ready, state);
        return steps;
    }
}
