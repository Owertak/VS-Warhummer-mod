using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Core.Audio.Domain;

/// <summary>Знаходить у кресленні поселення місця, що звучать: площі, причали, кузні, собори, брами, млини.</summary>
public static class SoundscapeMap
{
    /// <summary>Мешканці цих країв торгують і моляться інакше: замість дзвонів там співи й барабани.</summary>
    private static readonly HashSet<string> Chanting = ["norsca_chaos", "greenskins", "skaven_underempire", "sylvania_von_carstein", "dwarfs_karaz_ankor"];

    private static readonly HashSet<string> Elven = ["wood_elves", "eonir_laurelorn"];

    private static readonly HashSet<string> MarketLess = ["skaven_underempire", "norsca_chaos"];

    /// <param name="ground">Висота землі в точці карти, блоків над морем.</param>
    public static IReadOnlyList<SoundSource> SourcesOf(SettlementSite site, IReadOnlyList<SettlementAnchor> anchors, Func<double, double, double> ground)
    {
        List<SoundSource> sources = [];
        SettlementPlan plan = site.Plan;
        if (site.Kind == SiteKind.Special)
        {
            sources.Add(At(Elven.Contains(site.StyleId) ? SoundKind.Spirits : SoundKind.Warp, 0, 0));
            return sources;
        }

        foreach (SquarePlan square in plan.Squares ?? [])
        {
            if (!site.IsCity) continue;
            sources.Add(At(MarketLess.Contains(site.StyleId) ? SoundKind.Forge : SoundKind.Market, square.At[0], square.At[1]));
            // Корчми туляться до площі: щоб музика не лилася з середини фонтана, зсуваємо її до краю.
            sources.Add(At(SoundKind.Tavern, square.At[0] + square.Radius + 6, square.At[1]));
        }

        foreach (HarbourPlan harbour in plan.Harbours ?? [])
        {
            sources.Add(At(SoundKind.Harbour, (harbour.From[0] + harbour.To[0]) / 2.0, (harbour.From[1] + harbour.To[1]) / 2.0));
        }

        foreach (SettlementAnchor anchor in anchors)
        {
            SoundKind? kind = anchor.Type switch
            {
                "FoundryMultiblockAnchor" => SoundKind.Forge,
                "RitualAltarAnchor" => Chanting.Contains(site.StyleId) ? SoundKind.Chant : Elven.Contains(site.StyleId) ? SoundKind.Spirits : SoundKind.Bells,
                "StagecoachStationAnchor" when !site.IsCity => SoundKind.Tavern,
                _ => null
            };
            if (kind is { } found) sources.Add(new SoundSource(found, site.X + anchor.X, anchor.Y + 1, site.Z + anchor.Z));
        }

        foreach (GatePlan gate in site.IsCity ? plan.Gates ?? [] : []) sources.Add(At(SoundKind.Patrol, gate.At[0], gate.At[1]));
        foreach (Landmark mill in plan.Landmarks.Where(l => l.Parts.Any(p => p.Id is "windmill" or "water_mill") || l.Id.Contains("mill", StringComparison.Ordinal))) sources.Add(At(SoundKind.Mill, mill.At[0], mill.At[1]));
        if (!site.IsCity) sources.Add(At(SoundKind.Village, 0, 0));
        return sources;

        SoundSource At(SoundKind kind, double x, double z) => new(kind, site.X + x, ground(site.X + x, site.Z + z) + 2, site.Z + z);
    }
}
