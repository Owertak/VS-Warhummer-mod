using System.Collections.Concurrent;
using Vintagestory.API.Common;

namespace WarhammerOldWorld.Core.Settlements.Systems;

/// <summary>Перекладає коди з креслень у блоки гри. Невідомий код пишеться в журнал один раз і нічого не ставить.</summary>
public sealed class BlockResolver(IWorldAccessor world)
{
    private const string Air = "air";
    private readonly ConcurrentDictionary<string, Block?> known = new();

    public Block? Resolve(string code) => known.GetOrAdd(code, Find);

    private Block? Find(string code)
    {
        if (code == Air) return world.GetBlock(0);
        Block? block = world.GetBlock(new AssetLocation(code));
        if (block is null) world.Logger.Warning("[wholdworld] settlement block {0} does not exist", code);
        return block;
    }
}
