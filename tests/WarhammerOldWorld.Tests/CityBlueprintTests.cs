using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Tests;

/// <summary>Креслення кожного міста. Будувати їх довго, тому всі перевірки одного міста йдуть за один раз.</summary>
public abstract class CityBlueprintTests
{
    /// <summary>Точки, на які спираються контракти, Хроніка й механіки наступних спринтів. Вони потрібні кожному місту.</summary>
    private static readonly string[] Required =
        ["ContractBoard", "PamphletBoard", "FoundryMultiblockAnchor", "RitualAltarAnchor", "WarehouseAnchor", "StagecoachStationAnchor", "SewerRatCatcherPostAnchor", "UnderwayEntranceAnchor"];

    private static SettlementEngine Engine => OldWorld.World.Home.Settlements;

    /// <summary>Частини списку міст рахуються паралельно.</summary>
    protected static TheoryData<string> Part(int part, int of) => [.. OldWorld.Atlas.Cities.Where((_, i) => i % of == part).Select(c => c.Id)];

    protected static void Check(string id)
    {
        AtlasCity city = OldWorld.Atlas.FindCity(id)!;
        SettlementSite site = Engine.Find(id)!;
        SettlementBlueprint blueprint = Engine.Blueprint(site);
        Assert.True(blueprint.Canvas.Count > 3000, $"{id} has only {blueprint.Canvas.Count} blocks");
        Assert.Empty(Required.Except(blueprint.Anchors.Select(a => a.Type)));
        string[] codes = [.. blueprint.Canvas.Cells().Select(c => c.Block).Distinct().Select(n => blueprint.Canvas.Palette[n])];
        Assert.Contains(codes, c => c.StartsWith("wholdworld:arms_stall-"));
        Assert.Contains(codes, c => c.StartsWith("wholdworld:armourers_bench-"));
        Assert.Contains(codes, c => c.StartsWith("wholdworld:garrison_gun-") || c.Contains("cannon-"));
        Assert.All(blueprint.Anchors.Where(a => a.Type == "UnderwayEntranceAnchor"), a => Assert.InRange(a.Y + 110, 15, 55));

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
    public void City_has_every_working_place_and_its_port_floats(string id) => Check(id);
}

public sealed class CityBlueprintSecondPart : CityBlueprintTests
{
    public static TheoryData<string> Cities => Part(1, 3);

    [Theory]
    [MemberData(nameof(Cities))]
    public void City_has_every_working_place_and_its_port_floats(string id) => Check(id);
}

public sealed class CityBlueprintThirdPart : CityBlueprintTests
{
    public static TheoryData<string> Cities => Part(2, 3);

    [Theory]
    [MemberData(nameof(Cities))]
    public void City_has_every_working_place_and_its_port_floats(string id) => Check(id);
}
