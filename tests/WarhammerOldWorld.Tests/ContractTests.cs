using WarhammerOldWorld.Contracts.Domain;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.LordsAndSquads.Domain;

namespace WarhammerOldWorld.Tests;

public class ContractTests
{
    private const string Reikland = "empire_reikland";
    private const string Nuln = "empire_nuln";
    private const double Today = 10;
    private static readonly OldWorldProvinceRegistry Map = new(1);

    [Fact]
    public void All_four_archetypes_are_offered_in_reikland()
        => Assert.Equal(
            Enum.GetValues<ContractKind>(),
            ContractOffer.For(Reikland, Today).Select(o => ContractRegistry.Find(o.TemplateId)!.Kind).Distinct().Order());

    [Fact]
    public void Templates_are_consistent() => Assert.All(ContractRegistry.All, template =>
    {
        Assert.All(template.IssuerStateIds, id => Assert.NotNull(StateVisualRegistry.Get(id)));
        Assert.True(template.Amount > 0);
        Assert.Equal(template.Kind == ContractKind.Supply, template.ItemCode is not null);
        Assert.True(template.Reward is { Favour: > 0, Fame: > 0 } && template.Reward.Crowns + template.Reward.Shillings > 0);
    });

    [Fact]
    public void Offers_are_the_same_within_a_period_and_new_after_it()
    {
        Assert.Equal(ContractOffer.For(Nuln, 9), ContractOffer.For(Nuln, 11.9));
        Assert.Empty(ContractOffer.For(Nuln, 9).Intersect(ContractOffer.For(Nuln, 12)));
    }

    [Theory]
    [InlineData("empire_reikland/hunt_undead/3", true)]
    [InlineData("empire_reikland/hunt_undead/-3", false)]
    [InlineData("empire_reikland/hunt_undead", false)]
    [InlineData("", false)]
    public void Offer_ids_round_trip_and_reject_garbage(string id, bool valid)
    {
        Assert.Equal(valid, ContractOffer.TryParse(id, out ContractOffer offer));
        if (valid) Assert.Equal(id, offer.Id);
    }

    [Fact]
    public void Contract_can_be_taken_once()
    {
        var log = new PlayerContractLog();
        ContractOffer hunt = Offer("hunt_undead");

        Assert.Equal(ContractResult.Ok, Take(log, hunt));
        Assert.Equal(ContractResult.AlreadyActive, Take(log, hunt));
        Assert.Single(log.Active);
    }

    [Fact]
    public void Client_cannot_take_what_the_board_does_not_offer()
    {
        var log = new PlayerContractLog();

        Assert.Equal(ContractResult.NotOffered, Take(log, Offer("hunt_undead") with { Period = 99 }));
        Assert.Equal(ContractResult.NotOffered, Take(log, Offer("dragon_hunt")));
        Assert.Equal(ContractResult.NotOffered, log.Take(Offer("hunt_undead"), Nuln, Today, _ => true));
    }

    [Fact]
    public void No_more_than_three_active_contracts()
    {
        var log = new PlayerContractLog();
        Assert.All(new[] { "hunt_undead", "scout_border", "supply_silver" }, id => Assert.Equal(ContractResult.Ok, Take(log, Offer(id))));

        Assert.Equal(ContractResult.TooManyActive, Take(log, Offer("supply_blackpowder")));
        Assert.Equal(ContractResult.Ok, log.Abandon(Offer("scout_border").Id));
        Assert.Equal(ContractResult.Ok, Take(log, Offer("supply_blackpowder")));
    }

    [Fact]
    public void Crypt_contract_waits_for_the_dungeon_module()
    {
        var log = new PlayerContractLog();
        ContractOffer crypt = Offer("cleanse_crypt");

        Assert.Equal(ContractResult.Locked, log.Take(crypt, Reikland, Today, _ => false));
        Assert.Equal(ContractResult.Ok, log.Take(crypt, Reikland, Today, feature => feature == "sylvania_crypt"));
        Assert.Single(log.Report(ContractKind.Cleanse));
        Assert.Equal(ContractResult.Ok, log.TurnIn(crypt.Id, Reikland, 0, Today));
    }

    [Fact]
    public void Kills_advance_only_hunts_and_stop_at_the_goal()
    {
        var log = new PlayerContractLog();
        Take(log, Offer("hunt_undead"));
        Take(log, Offer("scout_border"));

        ActiveContract changed = Assert.Single(log.Report(ContractKind.Hunt, 2));
        Assert.Equal(2, changed.Progress);
        Assert.Equal(6, Assert.Single(log.Report(ContractKind.Hunt, int.MaxValue)).Progress);
        Assert.Empty(log.Report(ContractKind.Hunt));
        Assert.Equal(0, log.Find(Offer("scout_border").Id)!.Value.Progress);
    }

    [Fact]
    public void Unfinished_contract_is_not_paid()
    {
        var log = new PlayerContractLog();
        Take(log, Offer("hunt_undead"));
        log.Report(ContractKind.Hunt, 5);

        Assert.Equal(ContractResult.NotFinished, log.TurnIn(Offer("hunt_undead").Id, Reikland, 0, Today));
        Assert.Single(log.Active);
    }

    [Fact]
    public void Contract_is_paid_only_once()
    {
        var log = new PlayerContractLog();
        ContractOffer hunt = Offer("hunt_undead");
        Take(log, hunt);
        log.Report(ContractKind.Hunt, 6);

        Assert.Equal(ContractResult.Ok, log.TurnIn(hunt.Id, Reikland, 0, Today));
        Assert.Equal(ContractResult.AlreadyCompleted, log.TurnIn(hunt.Id, Reikland, 0, Today));
        Assert.Equal(ContractResult.AlreadyCompleted, Take(log, hunt));
    }

    [Fact]
    public void Contract_is_paid_by_the_state_that_gave_it()
    {
        var log = new PlayerContractLog();
        Take(log, Offer("hunt_undead"));
        log.Report(ContractKind.Hunt, 6);

        Assert.Equal(ContractResult.WrongState, log.TurnIn(Offer("hunt_undead").Id, Nuln, 0, Today));
    }

    [Theory]
    [InlineData(23, ContractResult.NotFinished)]
    [InlineData(24, ContractResult.Ok)]
    [InlineData(64, ContractResult.Ok)]
    public void Supply_counts_carried_items(int carried, ContractResult expected)
    {
        var log = new PlayerContractLog();
        Take(log, Offer("supply_blackpowder"));

        Assert.Empty(log.Report(ContractKind.Supply, 100));
        Assert.Equal(expected, log.TurnIn(Offer("supply_blackpowder").Id, Reikland, carried, Today));
    }

    [Fact]
    public void Old_active_contract_can_still_be_finished()
    {
        var log = new PlayerContractLog();
        ContractOffer hunt = Offer("hunt_undead");
        Take(log, hunt);
        log.Report(ContractKind.Hunt, 6);

        Assert.Contains(Board(log, Today + 30), e => e.Offer == hunt && e.Status == ContractStatus.ReadyToTurnIn);
        Assert.Equal(ContractResult.Ok, log.TurnIn(hunt.Id, Reikland, 0, Today + 30));
        Assert.Equal(ContractResult.AlreadyCompleted, log.TurnIn(hunt.Id, Reikland, 0, Today + 30));
    }

    [Fact]
    public void Completed_list_does_not_grow_forever()
    {
        var log = new PlayerContractLog();
        for (double day = 0; day < 300; day += ContractOffer.PeriodDays)
        {
            ContractOffer hunt = ContractOffer.For(Reikland, day).First(o => o.TemplateId == "hunt_undead");
            log.Take(hunt, Reikland, day, _ => false);
            log.Report(ContractKind.Hunt, 6);
            Assert.Equal(ContractResult.Ok, log.TurnIn(hunt.Id, Reikland, 0, day));
        }

        Assert.InRange(log.Completed.Count, 1, 5);
    }

    [Fact]
    public void Players_do_not_share_progress()
    {
        var first = new PlayerContractLog();
        var second = new PlayerContractLog();
        Take(first, Offer("hunt_undead"));
        Take(second, Offer("hunt_undead"));

        first.Report(ContractKind.Hunt, 6);
        Assert.Equal(ContractResult.Ok, first.TurnIn(Offer("hunt_undead").Id, Reikland, 0, Today));

        Assert.Equal(0, Assert.Single(second.Active).Progress);
        Assert.Equal(ContractResult.NotFinished, second.TurnIn(Offer("hunt_undead").Id, Reikland, 0, Today));
    }

    [Fact]
    public void Log_survives_saving_and_drops_removed_templates()
    {
        var log = new PlayerContractLog();
        Take(log, Offer("hunt_undead"));
        log.Report(ContractKind.Hunt, 3);

        var restored = new PlayerContractLog([.. log.Active, new ActiveContract(Offer("removed_contract"), 1)], log.Completed);

        Assert.Equal(log.Active, restored.Active);
    }

    [Fact]
    public void Board_shows_every_status()
    {
        var log = new PlayerContractLog();
        foreach (string id in new[] { "hunt_undead", "supply_silver", "scout_border" }) Take(log, Offer(id));
        log.Report(ContractKind.Scout);
        log.TurnIn(Offer("scout_border").Id, Reikland, 0, Today);

        Dictionary<string, ContractBoardEntry> entries =
            Board(log, Today, code => code == "wholdworld:silvered_ingot" ? 9 : 0).ToDictionary(e => e.Template.Id);

        Assert.Equal(ContractStatus.Active, entries["hunt_undead"].Status);
        Assert.Equal(ContractStatus.ReadyToTurnIn, entries["supply_silver"].Status);
        Assert.Equal(4, entries["supply_silver"].Progress);
        Assert.Equal(ContractStatus.Completed, entries["scout_border"].Status);
        Assert.Equal(ContractStatus.Available, entries["supply_blackpowder"].Status);
        Assert.Equal(ContractStatus.Locked, entries["cleanse_crypt"].Status);
    }

    [Fact]
    public void Reward_moves_the_player_towards_the_next_rank()
    {
        ContractReward reward = ContractRegistry.Find("hunt_undead")!.Reward;
        var renown = new PlayerRenownState();
        for (int i = 0; i < 5; i++)
        {
            renown.AddFame(reward.Fame);
            renown.AddFavour(Reikland, reward.Favour);
        }

        Assert.Equal(CareerRank.Mercenary, CareerProgressionCalculator.GetRank(renown, Reikland));
        Assert.Equal(0, renown.GetFavour(Nuln));
    }

    [Theory]
    [InlineData(Reikland)]
    [InlineData(Nuln)]
    [InlineData("empire_middenland")]
    public void Scout_target_lies_on_the_sylvanian_border(string stateId)
    {
        ScoutTarget target = ScoutTarget.For(Map, stateId);
        LandmarkAnchor castle = Map.GetLandmark(LandmarkId.CastleDrakenhof);
        LandmarkAnchor home = Map.GetLandmark(Map.Provinces.First(p => p.OwnerFactionId == stateId).CanonicalLandmarks[0]);

        Assert.Equal(ProvinceId.Sylvania, Map.GetProvinceAt(target.X, 100, target.Z).Id);
        Assert.NotEqual(ProvinceId.Sylvania, Map.GetProvinceAt(target.X + (home.X - castle.X) * 0.01, 100, target.Z + (home.Z - castle.Z) * 0.01).Id);
        Assert.True(target.IsReached(Map, target.X - 100, 100, target.Z));
        Assert.True(target.IsReached(Map, castle.X, 100, castle.Z));
        Assert.False(target.IsReached(Map, home.X, 100, home.Z));
    }

    private static ContractOffer Offer(string templateId) => new(Reikland, templateId, ContractOffer.PeriodAt(Today));

    private static ContractResult Take(PlayerContractLog log, ContractOffer offer) => log.Take(offer, Reikland, Today, _ => false);

    private static IReadOnlyList<ContractBoardEntry> Board(PlayerContractLog log, double day, Func<string, int>? countItems = null)
        => ContractBoardState.Build(log, Reikland, day, _ => false, countItems ?? (_ => 0));
}
