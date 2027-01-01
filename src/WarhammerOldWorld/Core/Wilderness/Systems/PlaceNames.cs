using Vintagestory.API.Config;
using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Core.Wilderness.Systems;

/// <summary>Складені назви місць мовою гравця.</summary>
public static class PlaceNames
{
    public static string Of(string name, string language) => PlaceName.Resolve(name, (key, args) => Lang.GetL(language, key, args));

    /// <summary>Мовою самого клієнта.</summary>
    public static string Of(string name) => PlaceName.Resolve(name, (key, args) => Lang.Get(key, args));
}
