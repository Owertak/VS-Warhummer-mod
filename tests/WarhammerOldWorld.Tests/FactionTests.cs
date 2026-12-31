using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Tests;

public class FactionTests
{
    private static FactionDefinition Empire(int start = 0) => new("empire_reikland", "wholdworld:faction-empire-reikland", start);

    [Theory]
    [InlineData(-100, FactionStanding.Nemesis)]
    [InlineData(-75, FactionStanding.Nemesis)]
    [InlineData(-74, FactionStanding.Hostile)]
    [InlineData(-40, FactionStanding.Hostile)]
    [InlineData(-39, FactionStanding.Unfriendly)]
    [InlineData(-10, FactionStanding.Unfriendly)]
    [InlineData(-9, FactionStanding.Neutral)]
    [InlineData(0, FactionStanding.Neutral)]
    [InlineData(24, FactionStanding.Neutral)]
    [InlineData(25, FactionStanding.Friendly)]
    [InlineData(60, FactionStanding.Allied)]
    [InlineData(89, FactionStanding.Allied)]
    [InlineData(90, FactionStanding.Sworn)]
    [InlineData(100, FactionStanding.Sworn)]
    public void Standing_thresholds(int reputation, FactionStanding expected)
        => Assert.Equal(expected, ReputationRules.GetStanding(reputation));

    [Fact]
    public void Registry_returns_registered_faction()
    {
        var registry = new FactionRegistry();
        FactionDefinition empire = Empire();
        registry.Register(empire);

        Assert.True(registry.TryGet("empire_reikland", out FactionDefinition? found));
        Assert.Same(empire, found);
        Assert.False(registry.TryGet("skaven", out _));
    }

    [Fact]
    public void Registry_rejects_duplicates()
    {
        var registry = new FactionRegistry();
        registry.Register(Empire());

        Assert.Throws<InvalidOperationException>(() => registry.Register(Empire()));
    }

    [Fact]
    public void New_player_starts_with_faction_default()
        => Assert.Equal(-50, new ReputationLedger().Get(Empire(start: -50)));

    [Fact]
    public void Change_is_clamped_and_reports_standing_transition()
    {
        var ledger = new ReputationLedger();

        ReputationChange change = ledger.Add(Empire(), 500);

        Assert.Equal(0, change.OldValue);
        Assert.Equal(100, change.NewValue);
        Assert.True(change.StandingChanged);
        Assert.Equal(FactionStanding.Sworn, change.NewStanding);
        Assert.Equal(100, ledger.Get(Empire()));
    }

    [Fact]
    public void Extreme_negative_change_does_not_overflow()
    {
        var ledger = new ReputationLedger(new Dictionary<string, int> { ["empire_reikland"] = -50 });

        Assert.Equal(-100, ledger.Add(Empire(), int.MinValue).NewValue);
    }

    [Fact]
    public void Ledger_survives_a_save_and_load()
    {
        var ledger = new ReputationLedger();
        ledger.Add(Empire(), 30);

        Assert.Equal(30, new ReputationLedger(ledger.Values).Get(Empire()));
    }
}
