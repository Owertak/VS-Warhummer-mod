using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Artillery.Domain;
using WarhammerOldWorld.Contracts.Domain;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.Factions.Empire.Domain;
using WarhammerOldWorld.LordsAndSquads.Domain;
using WarhammerOldWorld.Naval.Domain;

namespace WarhammerOldWorld.Core;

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
        .. Enum.GetValues<ExplorationZoneId>().Select(Of),
        .. Enum.GetValues<CareerRank>().Select(Of),
        .. StateVisualRegistry.All.Select(s => s.NameKey),
        .. NavalVesselRegistry.All.Select(v => v.NameKey),
        .. CompanionRegistry.All.Select(c => c.NameKey),
        .. Enum.GetValues<CompassDirection>().Select(Of),
        .. Enum.GetValues<CorruptionTier>().Select(Of),
        .. Enum.GetValues<CorruptionType>().Select(Of),
        .. Enum.GetValues<FactionStanding>().Select(Of),
        .. Enum.GetValues<WarhammerDamageType>().Select(Of),
        .. Enum.GetValues<BlackpowderLoadState>().Select(Of),
        .. Enum.GetValues<BlackpowderLoadState>().Select(state => Of(state, WeaponMechanism.Crossbow)),
        .. Enum.GetValues<GunLoadStage>().Select(Of),
        .. Enum.GetValues<AssemblyCategory>().Select(Of),
        .. Enum.GetValues<GoodsCategory>().Select(Of),
        .. Enum.GetValues<TradeResult>().Select(Of),
        .. Enum.GetValues<ContractStatus>().Select(Of),
        .. Enum.GetValues<ContractResult>().Select(Of),
        .. ContractRegistry.All.SelectMany(c => new[] { c.TitleKey, c.DescriptionKey })
    ];

    public static string Of(ProvinceId id) => id switch
    {
        ProvinceId.Reikland => "wholdworld:province-reikland",
        ProvinceId.Middenland => "wholdworld:province-middenland",
        ProvinceId.WissenlandNuln => "wholdworld:province-wissenland-nuln",
        ProvinceId.Sylvania => "wholdworld:province-sylvania",
        ProvinceId.WorldsEdgeMountains => "wholdworld:province-worlds-edge-mountains",
        ProvinceId.ChaosWastes => "wholdworld:province-chaos-wastes",
        ProvinceId.Badlands => "wholdworld:province-badlands",
        ProvinceId.Kislev => "wholdworld:province-kislev",
        ProvinceId.Bretonnia => "wholdworld:province-bretonnia",
        ProvinceId.AthelLoren => "wholdworld:province-athel-loren",
        ProvinceId.SouthernRealms => "wholdworld:province-southern-realms",
        ProvinceId.Albion => "wholdworld:province-albion",
        ProvinceId.UnderEmpire => "wholdworld:province-under-empire",
        ProvinceId.Laurelorn => "wholdworld:province-laurelorn",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null)
    };

    public static string Of(LandmarkId id) => id switch
    {
        LandmarkId.Altdorf => "wholdworld:landmark-altdorf",
        LandmarkId.Nuln => "wholdworld:landmark-nuln",
        LandmarkId.Middenheim => "wholdworld:landmark-middenheim",
        LandmarkId.CastleDrakenhof => "wholdworld:landmark-castle-drakenhof",
        LandmarkId.KarazAKarak => "wholdworld:landmark-karaz-a-karak",
        LandmarkId.Skavenblight => "wholdworld:landmark-skavenblight",
        LandmarkId.BlackCrag => "wholdworld:landmark-black-crag",
        LandmarkId.Ubersreik => "wholdworld:landmark-ubersreik",
        LandmarkId.Helmgart => "wholdworld:landmark-helmgart",
        LandmarkId.Wissenburg => "wholdworld:landmark-wissenburg",
        LandmarkId.Carroburg => "wholdworld:landmark-carroburg",
        LandmarkId.Waldenhof => "wholdworld:landmark-waldenhof",
        LandmarkId.CastleTemplehof => "wholdworld:landmark-castle-templehof",
        LandmarkId.Zhufbar => "wholdworld:landmark-zhufbar",
        LandmarkId.KarakKadrin => "wholdworld:landmark-karak-kadrin",
        LandmarkId.BarakVarr => "wholdworld:landmark-barak-varr",
        LandmarkId.KarakEightPeaks => "wholdworld:landmark-karak-eight-peaks",
        LandmarkId.InevitableCity => "wholdworld:landmark-inevitable-city",
        LandmarkId.HellPit => "wholdworld:landmark-hell-pit",
        LandmarkId.Kislev => "wholdworld:landmark-kislev",
        LandmarkId.Praag => "wholdworld:landmark-praag",
        LandmarkId.Erengrad => "wholdworld:landmark-erengrad",
        LandmarkId.Couronne => "wholdworld:landmark-couronne",
        LandmarkId.Bordeleaux => "wholdworld:landmark-bordeleaux",
        LandmarkId.Parravon => "wholdworld:landmark-parravon",
        LandmarkId.Carcassonne => "wholdworld:landmark-carcassonne",
        LandmarkId.OakOfAges => "wholdworld:landmark-oak-of-ages",
        LandmarkId.Miragliano => "wholdworld:landmark-miragliano",
        LandmarkId.Magritta => "wholdworld:landmark-magritta",
        LandmarkId.Sartosa => "wholdworld:landmark-sartosa",
        LandmarkId.KarakIzor => "wholdworld:landmark-karak-izor",
        LandmarkId.Mousillon => "wholdworld:landmark-mousillon",
        LandmarkId.OghamStones => "wholdworld:landmark-ogham-stones",
        LandmarkId.Eldertholl => "wholdworld:landmark-eldertholl",
        LandmarkId.TorLithanel => "wholdworld:landmark-tor-lithanel",
        LandmarkId.SilverPinnacle => "wholdworld:landmark-silver-pinnacle",
        LandmarkId.LaMaisontaal => "wholdworld:landmark-la-maisontaal",
        _ => throw new ArgumentOutOfRangeException(nameof(id), id, null)
    };

    public static string Of(CompassDirection direction) => direction switch
    {
        CompassDirection.Here => "wholdworld:direction-here",
        CompassDirection.North => "wholdworld:direction-north",
        CompassDirection.NorthEast => "wholdworld:direction-northeast",
        CompassDirection.East => "wholdworld:direction-east",
        CompassDirection.SouthEast => "wholdworld:direction-southeast",
        CompassDirection.South => "wholdworld:direction-south",
        CompassDirection.SouthWest => "wholdworld:direction-southwest",
        CompassDirection.West => "wholdworld:direction-west",
        CompassDirection.NorthWest => "wholdworld:direction-northwest",
        _ => throw new ArgumentOutOfRangeException(nameof(direction), direction, null)
    };

    public static string Of(CorruptionTier tier) => tier switch
    {
        CorruptionTier.Pure => "wholdworld:corruption-tier-pure",
        CorruptionTier.Shadow => "wholdworld:corruption-tier-shadow",
        CorruptionTier.Taint => "wholdworld:corruption-tier-taint",
        CorruptionTier.Damnation => "wholdworld:corruption-tier-damnation",
        _ => throw new ArgumentOutOfRangeException(nameof(tier), tier, null)
    };

    public static string Of(CorruptionType type) => type switch
    {
        CorruptionType.None => "wholdworld:corruption-type-none",
        CorruptionType.Chaos => "wholdworld:corruption-type-chaos",
        CorruptionType.Vampiric => "wholdworld:corruption-type-vampiric",
        CorruptionType.Warp => "wholdworld:corruption-type-warp",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public static string Of(FactionStanding standing) => standing switch
    {
        FactionStanding.Nemesis => "wholdworld:standing-nemesis",
        FactionStanding.Hostile => "wholdworld:standing-hostile",
        FactionStanding.Unfriendly => "wholdworld:standing-unfriendly",
        FactionStanding.Neutral => "wholdworld:standing-neutral",
        FactionStanding.Friendly => "wholdworld:standing-friendly",
        FactionStanding.Allied => "wholdworld:standing-allied",
        FactionStanding.Sworn => "wholdworld:standing-sworn",
        _ => throw new ArgumentOutOfRangeException(nameof(standing), standing, null)
    };

    public static string Of(ExplorationZoneId zone) => zone switch
    {
        ExplorationZoneId.Reikwald => "wholdworld:zone-reikwald",
        ExplorationZoneId.Drakwald => "wholdworld:zone-drakwald",
        ExplorationZoneId.GreyMountainsPass => "wholdworld:zone-grey-mountains-pass",
        ExplorationZoneId.HungerWood => "wholdworld:zone-hunger-wood",
        ExplorationZoneId.HelFenn => "wholdworld:zone-hel-fenn",
        ExplorationZoneId.BlackFirePass => "wholdworld:zone-black-fire-pass",
        ExplorationZoneId.BloodRiverValley => "wholdworld:zone-blood-river-valley",
        ExplorationZoneId.TrollCountry => "wholdworld:zone-troll-country",
        _ => throw new ArgumentOutOfRangeException(nameof(zone), zone, null)
    };

    public static string Of(CareerRank rank) => rank switch
    {
        CareerRank.Wanderer => "wholdworld:rank-wanderer",
        CareerRank.Mercenary => "wholdworld:rank-mercenary",
        CareerRank.SwornBlade => "wholdworld:rank-sworn-blade",
        CareerRank.KnightCaptain => "wholdworld:rank-knight-captain",
        CareerRank.Baron => "wholdworld:rank-baron",
        CareerRank.Marshal => "wholdworld:rank-marshal",
        _ => throw new ArgumentOutOfRangeException(nameof(rank), rank, null)
    };

    public static string Of(WarhammerDamageType type) => type switch
    {
        WarhammerDamageType.Physical => "wholdworld:damage-physical",
        WarhammerDamageType.Silver => "wholdworld:damage-silver",
        WarhammerDamageType.Fire => "wholdworld:damage-fire",
        WarhammerDamageType.Warp => "wholdworld:damage-warp",
        WarhammerDamageType.Runic => "wholdworld:damage-runic",
        WarhammerDamageType.Unholy => "wholdworld:damage-unholy",
        WarhammerDamageType.Blackpowder => "wholdworld:damage-blackpowder",
        _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
    };

    public static string Of(BlackpowderLoadState state) => state switch
    {
        BlackpowderLoadState.Empty => "wholdworld:loadstate-empty",
        BlackpowderLoadState.PowderLoaded => "wholdworld:loadstate-powder",
        BlackpowderLoadState.BallLoaded => "wholdworld:loadstate-ball",
        BlackpowderLoadState.Ready => "wholdworld:loadstate-ready",
        _ => throw new ArgumentOutOfRangeException(nameof(state), state, null)
    };

    public static string Of(BlackpowderLoadState state, WeaponMechanism mechanism) => (mechanism, state) switch
    {
        (WeaponMechanism.Crossbow, BlackpowderLoadState.Empty) => "wholdworld:loadstate-crossbow-empty",
        (WeaponMechanism.Crossbow, BlackpowderLoadState.PowderLoaded) => "wholdworld:loadstate-crossbow-drawn",
        _ => Of(state)
    };

    public static string Of(GunLoadStage stage) => stage switch
    {
        GunLoadStage.Empty => "wholdworld:artillery-stage-empty",
        GunLoadStage.Powder => "wholdworld:artillery-stage-powder",
        GunLoadStage.Ready => "wholdworld:artillery-stage-ready",
        _ => throw new ArgumentOutOfRangeException(nameof(stage), stage, null)
    };

    public static string Of(AssemblyCategory category) => category switch
    {
        AssemblyCategory.Melee => "wholdworld:bench-melee",
        AssemblyCategory.Ranged => "wholdworld:bench-ranged",
        AssemblyCategory.Artillery => "wholdworld:bench-artillery",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };

    public static string Of(GoodsCategory category) => category switch
    {
        GoodsCategory.Weapons => "wholdworld:stall-weapons",
        GoodsCategory.Parts => "wholdworld:stall-parts",
        GoodsCategory.Supplies => "wholdworld:stall-supplies",
        _ => throw new ArgumentOutOfRangeException(nameof(category), category, null)
    };

    public static string Of(TradeResult result) => result switch
    {
        TradeResult.Ok => "wholdworld:trade-ok",
        TradeResult.NotSold => "wholdworld:trade-not-sold",
        TradeResult.OutOfStock => "wholdworld:trade-out-of-stock",
        TradeResult.StandingTooLow => "wholdworld:trade-standing",
        TradeResult.NotEnoughMoney => "wholdworld:trade-no-money",
        TradeResult.NothingToSell => "wholdworld:trade-nothing",
        TradeResult.PurseEmpty => "wholdworld:trade-purse",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, null)
    };

    public static string Of(ContractStatus status) => status switch
    {
        ContractStatus.Available => "wholdworld:contract-status-available",
        ContractStatus.Active => "wholdworld:contract-status-active",
        ContractStatus.ReadyToTurnIn => "wholdworld:contract-status-ready",
        ContractStatus.Completed => "wholdworld:contract-status-completed",
        ContractStatus.Locked => "wholdworld:contract-status-locked",
        _ => throw new ArgumentOutOfRangeException(nameof(status), status, null)
    };

    public static string Of(ContractResult result) => result switch
    {
        ContractResult.Ok => "wholdworld:contract-result-ok",
        ContractResult.NotOffered => "wholdworld:contract-result-not-offered",
        ContractResult.AlreadyActive => "wholdworld:contract-result-already-active",
        ContractResult.AlreadyCompleted => "wholdworld:contract-result-already-completed",
        ContractResult.TooManyActive => "wholdworld:contract-result-too-many",
        ContractResult.Locked => "wholdworld:contract-result-locked",
        ContractResult.NotActive => "wholdworld:contract-result-not-active",
        ContractResult.NotFinished => "wholdworld:contract-result-not-finished",
        ContractResult.WrongState => "wholdworld:contract-result-wrong-state",
        _ => throw new ArgumentOutOfRangeException(nameof(result), result, null)
    };
}
