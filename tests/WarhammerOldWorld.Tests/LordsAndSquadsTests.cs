using WarhammerOldWorld.LordsAndSquads.Domain;

namespace WarhammerOldWorld.Tests;

public class LordsAndSquadsTests
{
    private const string Reikland = "empire_reikland";
    private const string Nuln = "empire_nuln";

    [Theory]
    [InlineData(0, 0, CareerRank.Wanderer)]
    [InlineData(50, 9, CareerRank.Wanderer)]
    [InlineData(49, 10, CareerRank.Wanderer)]
    [InlineData(50, 10, CareerRank.Mercenary)]
    [InlineData(200, 50, CareerRank.SwornBlade)]
    [InlineData(600, 150, CareerRank.KnightCaptain)]
    [InlineData(1500, 350, CareerRank.Baron)]
    [InlineData(3500, 700, CareerRank.Marshal)]
    [InlineData(10000, 0, CareerRank.Wanderer)]
    public void Rank_needs_both_fame_and_favour(int fame, int favour, CareerRank expected)
    {
        var state = new PlayerRenownState(fame, new Dictionary<string, int> { [Reikland] = favour });

        Assert.Equal(expected, CareerProgressionCalculator.GetRank(state, Reikland));
    }

    [Fact]
    public void Favour_of_one_state_does_not_raise_the_rank_in_another()
    {
        var state = new PlayerRenownState();
        state.AddFame(600);
        state.AddFavour(Reikland, 150);

        Assert.Equal(CareerRank.KnightCaptain, CareerProgressionCalculator.GetRank(state, Reikland));
        Assert.Equal(CareerRank.Wanderer, CareerProgressionCalculator.GetRank(state, Nuln));
        Assert.Equal(CareerRank.KnightCaptain, CareerProgressionCalculator.GetHighestRank(state));
    }

    [Fact]
    public void Next_promotion_reports_what_is_missing()
    {
        var state = new PlayerRenownState(120, new Dictionary<string, int> { [Reikland] = 60 });

        CareerPromotion? next = CareerProgressionCalculator.GetNextPromotion(state, Reikland);

        Assert.Equal(new CareerPromotion(CareerRank.SwornBlade, MissingFame: 80, MissingFavour: 0), next);
    }

    [Fact]
    public void Marshal_has_no_next_promotion()
    {
        var state = new PlayerRenownState(3500, new Dictionary<string, int> { [Reikland] = 700 });

        Assert.Null(CareerProgressionCalculator.GetNextPromotion(state, Reikland));
    }

    [Fact]
    public void Renown_stays_within_its_limits()
    {
        var state = new PlayerRenownState();
        state.AddFame(-5);
        state.AddFavour(Reikland, int.MaxValue);
        state.AddFavour(Reikland, int.MaxValue);

        Assert.Equal(0, state.Fame);
        Assert.Equal(PlayerRenownState.MaxFavour, state.GetFavour(Reikland));
        Assert.Equal(0, state.GetFavour(Nuln));
    }

    [Fact]
    public void Seven_named_companions_have_distinct_archetypes()
    {
        IReadOnlyList<CompanionDefinition> companions = CompanionRegistry.All;

        Assert.Equal(7, companions.Count);
        Assert.Equal(7, companions.Select(c => c.Id).Distinct().Count());
        Assert.Equal(7, companions.Select(c => c.Archetype).Distinct().Count());
        Assert.Equal(7, companions.Select(c => c.NameKey).Distinct().Count());
    }

    [Fact]
    public void Companion_joins_only_at_the_required_rank_of_the_home_state()
    {
        CompanionDefinition companion = CompanionRegistry.All.First(c => c.RequiredRank == CareerRank.SwornBlade);
        var tooLow = new PlayerRenownState(200, new Dictionary<string, int> { [companion.HomeStateId] = 49 });
        var enough = new PlayerRenownState(200, new Dictionary<string, int> { [companion.HomeStateId] = 50 });

        Assert.False(companion.CanRecruit(tooLow));
        Assert.True(companion.CanRecruit(enough));
    }
}
