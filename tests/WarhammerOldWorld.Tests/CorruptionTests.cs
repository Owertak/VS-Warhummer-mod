using WarhammerOldWorld.Core.Domain.Corruption;

namespace WarhammerOldWorld.Tests;

public class CorruptionTests
{
    private readonly CorruptionCalculator calculator = new(new CorruptionSettings { ShadowDecayPerMinute = 2 });

    private static CorruptionExposure Exposure(float seconds = 60, float rate = 0, bool clean = false, float resistance = 0,
        CorruptionType type = CorruptionType.Vampiric)
        => new(type, rate, clean, resistance, seconds);

    [Theory]
    [InlineData(0, CorruptionTier.Pure)]
    [InlineData(1, CorruptionTier.Shadow)]
    [InlineData(25, CorruptionTier.Shadow)]
    [InlineData(26, CorruptionTier.Taint)]
    [InlineData(65, CorruptionTier.Taint)]
    [InlineData(66, CorruptionTier.Damnation)]
    [InlineData(100, CorruptionTier.Damnation)]
    public void Tier_borders_match_the_design_contract(float value, CorruptionTier expected)
        => Assert.Equal(expected, CorruptionCalculator.GetTier(value));

    [Fact]
    public void Exposure_escalates_through_all_tiers()
    {
        var state = CorruptionState.Clean;
        var seen = new List<CorruptionTier> { state.Tier };
        for (int minute = 0; minute < 100; minute++)
        {
            state = calculator.Advance(state, Exposure(rate: 1));
            if (seen[^1] != state.Tier) seen.Add(state.Tier);
        }

        Assert.Equal([CorruptionTier.Pure, CorruptionTier.Shadow, CorruptionTier.Taint, CorruptionTier.Damnation], seen);
    }

    [Fact]
    public void Accumulation_scales_with_rate_time_and_resistance()
    {
        CorruptionState state = calculator.Advance(CorruptionState.Clean, Exposure(seconds: 30, rate: 4, resistance: 0.25f));

        Assert.Equal(1.5f, state.Value, 4);
        Assert.Equal(CorruptionType.Vampiric, state.Type);
    }

    [Fact]
    public void Full_resistance_stops_accumulation()
        => Assert.Equal(10, calculator.Advance(new(10, CorruptionType.Chaos), Exposure(rate: 5, resistance: 1)).Value);

    [Fact]
    public void Corruption_is_capped_at_100()
        => Assert.Equal(100, calculator.Advance(new(99, CorruptionType.Chaos), Exposure(rate: 50)).Value);

    [Fact]
    public void Newest_source_defines_the_type()
        => Assert.Equal(CorruptionType.Warp,
            calculator.Advance(new(10, CorruptionType.Chaos), Exposure(rate: 1, type: CorruptionType.Warp)).Type);

    [Fact]
    public void Shadow_fades_in_a_clean_zone()
    {
        CorruptionState state = calculator.Advance(new(20, CorruptionType.Chaos), Exposure(clean: true));

        Assert.Equal(18, state.Value, 4);
        Assert.Equal(CorruptionType.Chaos, state.Type);
    }

    [Fact]
    public void Shadow_that_fades_completely_becomes_pure_without_a_type()
        => Assert.Equal(CorruptionState.Clean, calculator.Advance(new(1, CorruptionType.Chaos), Exposure(clean: true)));

    [Theory]
    [InlineData(26)]
    [InlineData(65)]
    [InlineData(66)]
    [InlineData(100)]
    public void Taint_and_Damnation_never_fade_on_their_own(float value)
        => Assert.Equal(value, calculator.Advance(new(value, CorruptionType.Chaos), Exposure(clean: true)).Value);

    [Fact]
    public void Clean_zone_blocks_accumulation()
        => Assert.Equal(CorruptionState.Clean, calculator.Advance(CorruptionState.Clean, Exposure(rate: 10, clean: true)));

    [Theory]
    [InlineData(20, CleanseMethod.Herbs, true)]
    [InlineData(40, CleanseMethod.Herbs, true)]
    [InlineData(40, CleanseMethod.SanctuaryRest, true)]
    [InlineData(80, CleanseMethod.Herbs, false)]
    [InlineData(80, CleanseMethod.SanctuaryRest, false)]
    [InlineData(80, CleanseMethod.SigmarRitual, true)]
    [InlineData(80, CleanseMethod.MasterAlchemy, true)]
    public void Damnation_only_yields_to_ritual_or_master_alchemy(float value, CleanseMethod method, bool works)
    {
        CorruptionState state = CorruptionCalculator.Cleanse(new(value, CorruptionType.Chaos), method, 10);

        Assert.Equal(works ? value - 10 : value, state.Value);
    }

    [Theory]
    [InlineData(0, false, false)]
    [InlineData(25, false, false)]
    [InlineData(26, true, false)]
    [InlineData(65, true, false)]
    [InlineData(66, true, true)]
    [InlineData(100, true, true)]
    public void Npc_reaction_follows_the_tier(float value, bool suspicious, bool hostile)
    {
        Assert.Equal(suspicious, CorruptionCalculator.IsSuspiciousToNpcs(value));
        Assert.Equal(hostile, CorruptionCalculator.IsHostileToWitchHunters(value));
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(150, 100)]
    [InlineData(float.NaN, 0)]
    public void State_clamps_invalid_values(float raw, float expected)
        => Assert.Equal(expected, new CorruptionState(raw, CorruptionType.Chaos).Value);
}
