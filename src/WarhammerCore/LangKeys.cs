using WarhammerCore.Domain.Corruption;
using WarhammerCore.Domain.Factions;
using WarhammerCore.Domain.Map;

namespace WarhammerCore;

/// <summary>
/// Ключі локалізації для значень доменних переліків. Ключі записані повністю, без склеювання рядків,
/// щоб tools/validate_assets.py міг знайти кожен із них.
/// </summary>
public static class LangKeys
{
    public static IEnumerable<string> All =>
    [
        .. Enum.GetValues<ProvinceId>().Select(Of),
        .. Enum.GetValues<LandmarkId>().Select(Of),
        .. Enum.GetValues<CompassDirection>().Select(Of),
        .. Enum.GetValues<CorruptionTier>().Select(Of),
        .. Enum.GetValues<CorruptionType>().Select(Of),
        .. Enum.GetValues<FactionStanding>().Select(Of)
    ];

    public static string Of(ProvinceId id) => id switch
    {
        ProvinceId.Reikland => "whcore:province-reikland",
        ProvinceId.Middenland => "whcore:province-middenland",
        ProvinceId.WissenlandNuln => "whcore:province-wissenland-nuln",
        ProvinceId.Sylvania => "whcore:province-sylvania",
        ProvinceId.WorldsEdgeMountains => "whcore:province-worlds-edge-mountains",
        ProvinceId.ChaosWastes => "whcore:province-chaos-wastes",
        ProvinceId.Badlands => "whcore:province-badlands",
        ProvinceId.UnderEmpire => "whcore:province-under-empire",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null)
    };

    public static string Of(LandmarkId id) => id switch
    {
        LandmarkId.Altdorf => "whcore:landmark-altdorf",
        LandmarkId.Nuln => "whcore:landmark-nuln",
        LandmarkId.Middenheim => "whcore:landmark-middenheim",
        LandmarkId.CastleDrakenhof => "whcore:landmark-castle-drakenhof",
        LandmarkId.KarazAKarak => "whcore:landmark-karaz-a-karak",
        LandmarkId.Skavenblight => "whcore:landmark-skavenblight",
        LandmarkId.BlackCrag => "whcore:landmark-black-crag",
        LandmarkId.BrassKeep => "whcore:landmark-brass-keep",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null)
    };

    public static string Of(CompassDirection direction) => direction switch
    {
        CompassDirection.Here => "whcore:direction-here",
        CompassDirection.North => "whcore:direction-north",
        CompassDirection.NorthEast => "whcore:direction-northeast",
        CompassDirection.East => "whcore:direction-east",
        CompassDirection.SouthEast => "whcore:direction-southeast",
        CompassDirection.South => "whcore:direction-south",
        CompassDirection.SouthWest => "whcore:direction-southwest",
        CompassDirection.West => "whcore:direction-west",
        CompassDirection.NorthWest => "whcore:direction-northwest",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
    };

    public static string Of(CorruptionTier tier) => tier switch
    {
        CorruptionTier.Pure => "whcore:corruption-tier-pure",
        CorruptionTier.Shadow => "whcore:corruption-tier-shadow",
        CorruptionTier.Taint => "whcore:corruption-tier-taint",
        CorruptionTier.Damnation => "whcore:corruption-tier-damnation",
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, null)
    };

    public static string Of(CorruptionType type) => type switch
    {
        CorruptionType.None => "whcore:corruption-type-none",
        CorruptionType.Chaos => "whcore:corruption-type-chaos",
        CorruptionType.Vampiric => "whcore:corruption-type-vampiric",
        CorruptionType.Warp => "whcore:corruption-type-warp",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public static string Of(FactionStanding standing) => standing switch
    {
        FactionStanding.Nemesis => "whcore:standing-nemesis",
        FactionStanding.Hostile => "whcore:standing-hostile",
        FactionStanding.Unfriendly => "whcore:standing-unfriendly",
        FactionStanding.Neutral => "whcore:standing-neutral",
        FactionStanding.Friendly => "whcore:standing-friendly",
        FactionStanding.Allied => "whcore:standing-allied",
        FactionStanding.Sworn => "whcore:standing-sworn",
        _ => throw new ArgumentOutOfRangeException(nameof(standing), standing, null)
    };
}
