using WarhammerOldWorld.Economy.Domain;

namespace WarhammerOldWorld.Tests;

public class EconomyTests
{
    private static readonly MarketConditions Calm = new();

    [Fact]
    public void Calm_market_keeps_the_base_price()
        => Assert.Equal(100, MarketPriceCalculator.GetPrice(100, GoodsCategory.Food, Calm));

    [Fact]
    public void Scarcity_raises_and_surplus_lowers_the_price()
    {
        Assert.True(MarketPriceCalculator.GetPrice(100, GoodsCategory.Food, Calm with { Supply = 0.5 }) > 100);
        Assert.True(MarketPriceCalculator.GetPrice(100, GoodsCategory.Food, Calm with { Supply = 2 }) < 100);
    }

    [Fact]
    public void Each_caravan_makes_imports_cheaper()
    {
        int none = MarketPriceCalculator.GetPrice(100, GoodsCategory.Luxury, Calm with { CaravansArrived = 0, Supply = 0.5 });
        int two = MarketPriceCalculator.GetPrice(100, GoodsCategory.Luxury, Calm with { CaravansArrived = 2, Supply = 0.5 });

        Assert.True(two < none);
    }

    [Fact]
    public void War_makes_powder_dearer_and_luxury_cheaper()
    {
        MarketConditions war = Calm with { IsAtWar = true };

        Assert.True(MarketPriceCalculator.GetPrice(100, GoodsCategory.WarMaterial, war) > 100);
        Assert.True(MarketPriceCalculator.GetPrice(100, GoodsCategory.Luxury, war) < 100);
    }

    [Fact]
    public void Corruption_makes_holy_goods_the_dearest()
    {
        MarketConditions corrupted = Calm with { Corruption = 80 };

        Assert.True(MarketPriceCalculator.GetPrice(100, GoodsCategory.Holy, corrupted)
                    > MarketPriceCalculator.GetPrice(100, GoodsCategory.Food, corrupted));
    }

    [Fact]
    public void Price_stays_within_sane_limits_and_never_reaches_zero()
    {
        MarketConditions famine = new() { Supply = 0, Demand = 100, IsAtWar = true, Corruption = 100 };

        Assert.Equal(400, MarketPriceCalculator.GetPrice(100, GoodsCategory.WarMaterial, famine));
        Assert.Equal(1, MarketPriceCalculator.GetPrice(1, GoodsCategory.Food, Calm with { Supply = 100, Demand = 0 }));
    }

    [Fact]
    public void Selling_pays_less_than_buying_costs()
        => Assert.All(Enum.GetValues<GoodsCategory>(), c => Assert.True(
            MarketPriceCalculator.GetBuybackPrice(100, c, Calm) < MarketPriceCalculator.GetPrice(100, c, Calm)));

    [Fact]
    public void Fairs_return_periodically_and_differ_between_cities()
    {
        int[] altdorf = [.. Enumerable.Range(0, 72).Where(d => WorldActivitySchedule.GetActivity("altdorf", d) == WorldActivity.Fair)];
        int[] nuln = [.. Enumerable.Range(0, 72).Where(d => WorldActivitySchedule.GetActivity("nuln", d) == WorldActivity.Fair)];

        Assert.NotEmpty(altdorf);
        Assert.NotEqual(altdorf, nuln);
        Assert.All(altdorf, d => Assert.Equal(
            WorldActivitySchedule.GetActivity("altdorf", d), WorldActivitySchedule.GetActivity("altdorf", d + WorldActivitySchedule.CycleDays)));
    }

    [Fact]
    public void Tournament_happens_once_per_cycle()
        => Assert.Equal(WorldActivitySchedule.TournamentDays, Enumerable.Range(0, WorldActivitySchedule.CycleDays)
            .Count(d => WorldActivitySchedule.GetActivity("altdorf", d) == WorldActivity.Tournament));

    [Theory]
    [InlineData(12, true, WorldActivity.None, MusicMood.TownDay)]
    [InlineData(20, true, WorldActivity.None, MusicMood.TavernEvening)]
    [InlineData(2, true, WorldActivity.None, MusicMood.TownNight)]
    [InlineData(12, true, WorldActivity.Fair, MusicMood.Festival)]
    [InlineData(2, true, WorldActivity.Fair, MusicMood.TownNight)]
    [InlineData(12, false, WorldActivity.Fair, MusicMood.WildernessDay)]
    [InlineData(23, false, WorldActivity.None, MusicMood.WildernessNight)]
    public void Music_follows_place_hour_and_event(double hour, bool inTown, WorldActivity activity, MusicMood expected)
        => Assert.Equal(expected, WorldActivitySchedule.GetMusic(hour, inTown, activity));
}
