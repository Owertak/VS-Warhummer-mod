using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Tests;

/// <summary>Кожне місто має бути єдиним: свій план, свої пам'ятки, свої текстури.</summary>
public sealed class SettlementPlanTests
{
    private static readonly SettlementCatalog Catalog = new(OldWorld.Read, OldWorld.List, OldWorld.Folder);

    public static TheoryData<string> Flagships => [.. OldWorld.Atlas.Cities.Where(c => c.Flagship).Select(c => c.Id)];

    [Fact]
    public void Every_city_of_the_atlas_has_its_own_plan()
        => Assert.Equal(OldWorld.Atlas.Cities.Select(c => c.Id).Order(), Catalog.Cities.Keys.Order());

    [Fact]
    public void Every_village_archetype_has_a_plan()
        => Assert.Empty(OldWorld.Atlas.Villages.Select(v => v.Archetype).Except(Catalog.Villages.Keys));

    [Fact]
    public void No_two_cities_share_a_layout()
        => Assert.Empty(Catalog.Cities.Values.GroupBy(c => c.LayoutSignature).Where(g => g.Count() > 1).Select(g => string.Join('+', g.Select(c => c.Id))));

    [Fact]
    public void Renaming_a_copied_plan_does_not_make_it_unique()
    {
        SettlementPlan altdorf = Catalog.Cities["altdorf"];
        Assert.Equal(altdorf.LayoutSignature, (altdorf with { Id = "new_altdorf" }).LayoutSignature);
        Assert.NotEqual(altdorf.LayoutSignature, (altdorf with { Radius = altdorf.Radius + 1 }).LayoutSignature);
    }

    [Fact]
    public void There_are_twenty_three_flagships() => Assert.Equal(23, OldWorld.Atlas.Cities.Count(c => c.Flagship));

    [Theory]
    [MemberData(nameof(Flagships))]
    public void Flagship_has_unique_landmarks_and_its_own_look(string id)
    {
        SettlementPlan plan = Catalog.Cities[id];
        Assert.True(plan.UniqueLandmarks.Count() >= 2);
        Assert.NotNull(plan.Textures);
        string look = Look(plan);
        Assert.DoesNotContain(Catalog.Cities.Values, other => other.Id != id && other.Textures is not null && Look(other) == look);
    }

    [Fact]
    public void Named_landmark_belongs_to_one_city_only()
        => Assert.Empty(Catalog.Cities.Values.SelectMany(c => c.UniqueLandmarks.Select(l => l.NameKey!).Distinct()).GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key));

    [Fact]
    public void Village_turned_four_times_is_the_same_village()
    {
        foreach (SettlementPlan village in Catalog.Villages.Values) Assert.Equal(village.LayoutSignature, village.Rotate(1).Rotate(3).LayoutSignature);
    }

    [Fact]
    public void Turning_a_plan_turns_its_gate()
    {
        SettlementPlan plan = Catalog.Cities.Values.First(c => c.Gates is { Count: > 0 } g && g[0].Side == CompassDirection.North);
        GatePlan before = plan.Gates![0], after = plan.Rotate(1).Gates![0];
        Assert.Equal(CompassDirection.East, after.Side);
        Assert.Equal([-before.At[1], before.At[0]], after.At);
    }

    private static string Look(SettlementPlan plan) => System.Text.Json.JsonSerializer.Serialize(plan.Textures);
}
