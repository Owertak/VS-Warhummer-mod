using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Artillery.Domain;
using WarhammerOldWorld.Contracts.Domain;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.Factions.Empire.Domain;

namespace WarhammerOldWorld.Tests;

public class ArmouryTests
{
    private const string Reikland = "empire_reikland";
    private static readonly GoodsSpec Pistol = GoodsRegistry.Find("wholdworld:reikland_flintlock_pistol")!;

    public static TheoryData<string> Outputs => [.. AssemblyRegistry.All.Select(a => a.Output)];

    [Fact]
    public void Every_imperial_weapon_is_assembled_from_several_parts()
    {
        IEnumerable<string> weapons = StateWeaponRegistry.All.Where(w => w.StateId.StartsWith("empire_", StringComparison.Ordinal)).Select(w => w.Code)
            .Concat(FirearmRegistry.All.Select(f => f.Code)).Concat(FieldGunRegistry.All.Select(g => g.Code));

        Assert.All(weapons, code => Assert.True(AssemblyRegistry.Find("wholdworld:" + code)?.Parts.Count >= 2, code));
    }

    [Fact]
    public void Assembly_needs_every_part_in_full()
    {
        AssemblySpec cannon = AssemblyRegistry.Find("wholdworld:great_cannon")!;
        Assert.True(cannon.CanAssemble(code => cannon.Parts.Single(p => p.Code == code).Quantity));
        Assert.All(cannon.Parts, missing => Assert.False(cannon.CanAssemble(code => code == missing.Code ? missing.Quantity - 1 : 99)));
    }

    [Theory]
    [MemberData(nameof(Outputs))]
    public void Buying_parts_is_cheaper_than_the_finished_weapon_but_reselling_never_pays(string output)
    {
        GoodsSpec finished = GoodsRegistry.Find(output)!;
        double parts = AssemblyRegistry.Find(output)!.Parts.Sum(p => Pricing.ValueOf(p.Code) * p.Quantity);

        Assert.True(Pricing.ValueOf(output) > parts);
        // Найдешевша можлива закупівля проти найдорожчого викупу.
        Assert.True(Pricing.SellPrice(finished) < parts * finished.Lot * 1.5 * 0.8);
        Assert.True(Pricing.SellPrice(finished) < Pricing.BuyPrice(finished, FactionStanding.Sworn) / 2);
    }

    [Fact]
    public void No_goods_can_be_resold_at_a_profit()
        => Assert.All(GoodsRegistry.All, g => Assert.True(Pricing.SellPrice(g) < Pricing.BuyPrice(g, FactionStanding.Sworn), g.Code));

    [Fact]
    public void Supply_contracts_pay_less_than_the_goods_cost()
        => Assert.All(ContractRegistry.All.Where(c => c.ItemCode is not null), contract =>
        {
            GoodsSpec goods = GoodsRegistry.Find(contract.ItemCode!)!;
            double cost = Pricing.BuyPrice(goods, FactionStanding.Sworn) * (double)contract.Amount / goods.Lot;
            Assert.True(cost > contract.Reward.Crowns * Pricing.ShillingsPerCrown + contract.Reward.Shillings, contract.Id);
        });

    [Fact]
    public void A_pistol_takes_a_few_contracts_and_a_cannon_takes_many()
    {
        double contract = ContractRegistry.All.Where(c => c.ItemCode is not null)
            .Average(c => c.Reward.Crowns * Pricing.ShillingsPerCrown + c.Reward.Shillings);

        Assert.InRange(Pricing.BuyPrice(Pistol, FactionStanding.Neutral) / contract, 1.5, 5);
        Assert.InRange(Pricing.BuyPrice(GoodsRegistry.Find("wholdworld:great_cannon")!, FactionStanding.Allied) / contract, 10, 40);
    }

    [Fact]
    public void Goods_are_sold_in_known_states_and_every_state_has_parts_and_weapons()
    {
        Assert.All(GoodsRegistry.All.SelectMany(g => g.StateIds), id => Assert.NotNull(StateVisualRegistry.Get(id)));
        Assert.All(new[] { Reikland, "empire_nuln", "empire_middenland" }, id
            => Assert.Equal(Enum.GetValues<GoodsCategory>(), GoodsRegistry.SoldIn(id).Select(g => g.Category).Distinct().Order()));
    }

    [Fact]
    public void Better_standing_lowers_the_price()
    {
        int[] prices = [.. new[] { FactionStanding.Unfriendly, FactionStanding.Neutral, FactionStanding.Friendly, FactionStanding.Allied, FactionStanding.Sworn }
            .Select(s => Pricing.BuyPrice(Pistol, s))];
        Assert.Equal(prices.OrderDescending(), prices);
        Assert.True(prices[0] > prices[^1]);
    }

    [Theory]
    [InlineData(0, 30, 25, 0, 25, 0)]
    [InlineData(2, 5, 25, 1, 5, 0)]
    [InlineData(3, 0, 25, 2, 0, 15)]
    public void Payment_uses_small_coins_first_and_gives_exact_change(int crowns, int shillings, int price, int paidCrowns, int paidShillings, int change)
        => Assert.Equal(new Payment(paidCrowns, paidShillings, change), Wallet.Pay(crowns, shillings, price));

    [Fact]
    public void Payment_fails_without_enough_money() => Assert.Null(Wallet.Pay(1, 4, 25));

    [Fact]
    public void Stock_runs_out_and_returns_with_the_next_delivery()
    {
        var ledger = new TradeLedger();
        for (int i = 0; i < Pistol.Stock; i++) ledger.RecordPurchase(Pistol, Reikland);

        Assert.Equal(TradeResult.OutOfStock, ledger.CanBuy(Pistol, Reikland, FactionStanding.Neutral, 9999));
        ledger.Advance(TradeLedger.PeriodDays - 0.1);
        Assert.Equal(0, ledger.StockLeft(Pistol, Reikland));
        ledger.Advance(TradeLedger.PeriodDays);
        Assert.Equal(TradeResult.Ok, ledger.CanBuy(Pistol, Reikland, FactionStanding.Neutral, 9999));
    }

    [Fact]
    public void Smith_buys_only_until_the_purse_is_empty()
    {
        var ledger = new TradeLedger();
        ledger.RecordSale(Reikland, TradeLedger.Purse - 5);

        Assert.Equal(TradeResult.PurseEmpty, ledger.CanSell(Pistol, Reikland, 1, 6));
        Assert.Equal(TradeResult.Ok, ledger.CanSell(Pistol, Reikland, 1, 5));
        Assert.Equal(TradeLedger.Purse, ledger.PurseLeft("empire_nuln"));
    }

    [Fact]
    public void Trade_refuses_strangers_poor_buyers_and_empty_hands()
    {
        var ledger = new TradeLedger();
        GoodsSpec cannon = GoodsRegistry.Find("wholdworld:great_cannon")!;

        Assert.Equal(TradeResult.StandingTooLow, ledger.CanBuy(cannon, "empire_nuln", FactionStanding.Neutral, 99999));
        Assert.Equal(TradeResult.NotSold, ledger.CanBuy(cannon, "empire_middenland", FactionStanding.Sworn, 99999));
        Assert.Equal(TradeResult.NotEnoughMoney, ledger.CanBuy(Pistol, Reikland, FactionStanding.Neutral, 1));
        Assert.Equal(TradeResult.NothingToSell, ledger.CanSell(Pistol, Reikland, 0, 10));
    }

    [Fact]
    public void Worn_weapons_sell_for_less()
        => Assert.True(Pricing.SellPrice(Pistol, 0.5) < Pricing.SellPrice(Pistol));
}
