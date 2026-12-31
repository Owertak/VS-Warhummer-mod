using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Tests;

/// <summary>Креслення кожного міста. Будувати їх довго, тому всі перевірки одного міста йдуть за один раз.</summary>
public abstract class CityBlueprintTests
{
    /// <summary>Лігва ворогів: таверни там немає, тож і дошки контрактів теж.</summary>
    private static readonly string[] EnemyLairs =
        ["altar_of_crimson_harvest", "black_crag", "brass_keep", "hell_pit", "inevitable_city", "skavenblight", "tower_of_khrakk"];

    /// <summary>Лісові ельфи не торгують імперською зброєю, а Карак-Вісім-Піків лежить у руїнах.</summary>
    private static readonly string[] NoImperialTrade =
        ["karak_eight_peaks", "kings_glade", "oak_of_ages", "vauls_anvil_athel", "waterfall_palace"];

    private static SettlementEngine Engine => OldWorld.World.Home.Settlements;

    /// <summary>Частини списку міст рахуються паралельно.</summary>
    protected static TheoryData<string> Part(int part, int of) => [.. OldWorld.Atlas.Cities.Where((_, i) => i % of == part).Select(c => c.Id)];

    protected static void Check(string id)
    {
        AtlasCity city = OldWorld.Atlas.FindCity(id)!;
        SettlementSite site = Engine.Find(id)!;
        SettlementBlueprint blueprint = Engine.Blueprint(site);
        Assert.True(blueprint.Canvas.Count > 3000, $"{id} has only {blueprint.Canvas.Count} blocks");
        Assert.Equal(!EnemyLairs.Contains(id), blueprint.Anchors.Any(a => a.Type == "ContractBoard"));
        string[] codes = [.. blueprint.Canvas.Cells().Select(c => c.Block).Distinct().Select(n => blueprint.Canvas.Palette[n])];
        if (!NoImperialTrade.Contains(id) && !EnemyLairs.Contains(id))
        {
            Assert.Contains(codes, c => c.StartsWith("wholdworld:arms_stall-"));
            Assert.Contains(codes, c => c.StartsWith("wholdworld:armourers_bench-"));
        }

        if (city.PortSide is null) return;

        SettlementAnchor[] shipyards = Engine.ShipyardsOf(site);
        Assert.NotEmpty(shipyards);
        Assert.All(shipyards, a => Assert.True(Engine.IsAfloat(site, a), $"{id}: {a}"));
    }
}

public sealed class CityBlueprintFirstPart : CityBlueprintTests
{
    public static TheoryData<string> Cities => Part(0, 3);

    [Theory]
    [MemberData(nameof(Cities))]
    public void City_has_a_tavern_an_arms_stall_a_bench_and_its_port_floats(string id) => Check(id);
}

public sealed class CityBlueprintSecondPart : CityBlueprintTests
{
    public static TheoryData<string> Cities => Part(1, 3);

    [Theory]
    [MemberData(nameof(Cities))]
    public void City_has_a_tavern_an_arms_stall_a_bench_and_its_port_floats(string id) => Check(id);
}

public sealed class CityBlueprintThirdPart : CityBlueprintTests
{
    public static TheoryData<string> Cities => Part(2, 3);

    [Theory]
    [MemberData(nameof(Cities))]
    public void City_has_a_tavern_an_arms_stall_a_bench_and_its_port_floats(string id) => Check(id);
}
