using Vintagestory.API.Config;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Wilderness.Systems;

namespace WarhammerOldWorld.Core.Simulation.Client;

/// <summary>Складає рядки Хроніки мовою гравця.</summary>
internal static class ChronicleText
{
    private const double HoursPerDay = 24;

    public static string Of(ChronicleEntry entry) => Lang.Get(entry.Key, [.. entry.Arguments.Select(a => (object)PlaceNames.Of(a))]);

    public static string Date(ChronicleEntry entry) => Lang.Get("wholdworld:chronicle-day", Math.Floor(entry.Hours / HoursPerDay) + 1);
}
