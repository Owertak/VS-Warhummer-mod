using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Wilderness.Domain;
using Xunit;

namespace WarhammerOldWorld.Tests;

/// <summary>GC рахує пам'ять усього процесу, тому цей замір не може йти поруч з іншими тестами: він ловив би їхні карти.</summary>
[CollectionDefinition(nameof(WildernessBudgetTests), DisableParallelization = true)]
public sealed class AloneCollection;

[Collection(nameof(WildernessBudgetTests))]
public sealed class WildernessBudgetTests
{
    private static readonly SettlementEngine Engine = OldWorld.World.Home.Settlements;
    private static readonly WildernessAndCorridorPopulator Wild = Engine.Wilderness;

    [Fact]
    public void Sowing_a_village_is_fast_and_memory_stays_bounded()
    {
        WaysideSpot[] some = [.. Wild.Corridor.Take(300)];
        long before = GC.GetTotalMemory(true);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        foreach (WaysideSpot spot in some) Engine.SiteOf(spot);
        Assert.True(clock.ElapsedMilliseconds < 2000, $"{clock.ElapsedMilliseconds} ms");
        Assert.True(GC.GetTotalMemory(true) - before < 40_000_000);
        for (int i = 0; i < 20000; i++) Wild.WildAt(i % 200 - 150, i / 200 - 90);
        Assert.True(GC.GetTotalMemory(true) - before < 60_000_000);
    }
}
