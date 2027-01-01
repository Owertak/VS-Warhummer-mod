using System.Diagnostics.CodeAnalysis;
using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.LordsAndSquads.Domain;

namespace WarhammerOldWorld.Core.Domain.VisualIdentity;

public enum WeaponMotif
{
    TwinTailedComet,
    BrassCogworks,
    UlricWolf,
    VampiricBatGothic,
    DwarfGeometricRune,
    WarpPipes,
    ChaosSpikes,
    OrcScrapBolts,
    KislevBear,
    FleurDeLis,
    WoodElfSpiral,
    MyrmidianSun,
    OghamSpiral,
    LeafAndSpear
}

public enum WallStyle
{
    TimberFrame,
    SootedBrick,
    HeavyLogOnStone,
    GothicStone,
    CarvedBedrock,
    SeaCutStone,
    ForgeIron,
    PatchedScrap,
    HideAndTusk,
    RoughPalisade,
    OverhangingLogs,
    CreamAshlar,
    LivingTrunk,
    SunlitSandstone,
    DryStone,
    WhiteMarbleColonnade
}

public enum RoofStyle
{
    SteepRedTile,
    SlateWithChimneys,
    DarkShingle,
    SpiredBlackSlate,
    FlatStoneVault,
    CopperBarrelVault,
    IronPlate,
    RustedSheet,
    TurfLonghouse,
    HideCanopy,
    OnionDomes,
    BlueSlateCones,
    LeafCanopy,
    Terracotta,
    HeatherThatch,
    SeaGreenSlate
}

public enum DecorStyle
{
    CometBanners,
    CogsAndPipes,
    WolfPelts,
    BatGargoyles,
    AncestorFaces,
    AnchorRunes,
    WaterWheels,
    WarpLamps,
    SkullTotems,
    TuskGlyphs,
    BearStatues,
    LilyBanners,
    SpiralMenhirs,
    MarbleColumns,
    OghamStones,
    WaystoneArches
}

public enum DockStyle
{
    RiverTimberPier,
    FoundryDryDock,
    LogSlipway,
    CryptQuay,
    HiddenGrotto,
    SeaGateDryDock,
    LakeLockBasin,
    SewerBerth,
    FjordBeach,
    ScrapRamp,
    IceBreakerPier,
    CurvedStoneQuay,
    RootLanding,
    MarbleArsenal,
    PebbleCove,
    WillowQuay
}

public enum CraneStyle
{
    TreadwheelCrane,
    SteamGantry,
    LogTripod,
    ChainGallows,
    CounterweightArm,
    HydraulicCrane,
    WaterPoweredHoist,
    WarpWinch,
    ThrallCapstan,
    TrollHoist,
    BearCapstan,
    CastleWindlass,
    VineHoist,
    ArsenalGantry,
    HideWinch,
    SwanNeckHoist
}

public enum LightingStyle
{
    IronLanterns,
    FurnaceGlow,
    Braziers,
    CorpseCandles,
    RuneLamps,
    LighthouseMirrors,
    ForgeVents,
    WarpstoneLamps,
    FirePits,
    GreaseTorches,
    FrostLanterns,
    ChapelLamps,
    SpiritLanterns,
    SunLanterns,
    PeatFires,
    MoonglassLamps
}

/// <summary>Типи стін, дахів і декору держави. Це різна геометрія та матеріали, а не перефарбована модель.</summary>
public sealed record ArchitectureStyle(WallStyle Walls, RoofStyle Roof, DecorStyle Decor);

/// <param name="SupportedVesselIds">Кораблі з <c>NavalVesselRegistry</c>, які можна закласти на цій верфі.</param>
public sealed record ShipyardDesignSpec(
    DockStyle Dock,
    CraneStyle Crane,
    LightingStyle Lighting,
    IReadOnlyList<string> SupportedVesselIds,
    CareerRank RequiredRank)
{
    public bool IsOpenTo(CareerRank rank) => rank >= RequiredRank;
}

/// <summary>
/// Візуальна ДНК однієї держави. Кольори записано як <c>#RRGGBB</c>; з них же
/// tools/generate_textures.py фарбує всі текстури держави.
/// </summary>
public sealed record StateVisualProfile(
    string StateId,
    string NameKey,
    string ParentFactionId,
    string PrimaryHex,
    string SecondaryHex,
    string MetalAccentHex,
    string WoodToneHex,
    WeaponMotif WeaponMotif,
    ArchitectureStyle Architecture,
    ShipyardDesignSpec Shipyard);

/// <summary>Реєстр профілів із <c>data/state_profiles.json</c>.</summary>
public static class StateVisualRegistry
{
    private static readonly Dictionary<string, StateVisualProfile> ById =
        GameData.Load<StateVisualProfile>("state_profiles.json").ToDictionary(s => s.StateId);

    public static IReadOnlyCollection<StateVisualProfile> All => ById.Values;

    public static StateVisualProfile Get(string stateId) => ById[stateId];

    public static bool TryGet(string stateId, [NotNullWhen(true)] out StateVisualProfile? profile)
        => ById.TryGetValue(stateId, out profile);
}
