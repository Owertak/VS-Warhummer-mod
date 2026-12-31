using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Naval.Domain;

/// <summary>
/// Канонічні кораблі Warhammer Fantasy з <c>data/vessels.json</c>.
/// Звичайних історичних суден тут немає свідомо.
/// </summary>
public static class NavalVesselRegistry
{
    private static readonly Dictionary<string, VesselSpec> ById = GameData.Load<VesselSpec>("vessels.json").ToDictionary(v => v.Id);

    public static IReadOnlyCollection<VesselSpec> All => ById.Values;

    public static VesselSpec Get(string id) => ById[id];

    public static bool Contains(string id) => ById.ContainsKey(id);

    public static IEnumerable<VesselSpec> OfFaction(string factionId) => All.Where(v => v.FactionId == factionId);
}
