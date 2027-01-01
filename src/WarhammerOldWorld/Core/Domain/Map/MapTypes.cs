using WarhammerOldWorld.Core.Domain.Corruption;

namespace WarhammerOldWorld.Core.Domain.Map;

/// <summary>Канонічні провінції Старого Світу.</summary>
public enum ProvinceId
{
    Reikland,
    Middenland,
    WissenlandNuln,
    Sylvania,
    WorldsEdgeMountains,
    ChaosWastes,
    Badlands,
    Kislev,
    Bretonnia,
    AthelLoren,
    SouthernRealms,
    Albion,

    /// <summary>Підземний шар під усіма іншими провінціями.</summary>
    UnderEmpire,

    /// <summary>Ліс Еоніру всередині Імперії.</summary>
    Laurelorn
}

/// <summary>Канонічні столиці та замки, що служать якорями макро-карти.</summary>
public enum LandmarkId
{
    Altdorf,
    Ubersreik,
    Helmgart,
    Nuln,
    Wissenburg,
    Middenheim,
    Carroburg,
    CastleDrakenhof,
    Waldenhof,
    CastleTemplehof,
    KarazAKarak,
    Zhufbar,
    KarakKadrin,
    BarakVarr,
    BlackCrag,
    KarakEightPeaks,
    InevitableCity,
    Skavenblight,
    HellPit,
    Kislev,
    Praag,
    Erengrad,
    Couronne,
    Bordeleaux,
    Parravon,
    Carcassonne,
    OakOfAges,
    Miragliano,
    Magritta,
    Sartosa,
    KarakIzor,
    Mousillon,
    Eldertholl,
    SilverPinnacle,
    LaMaisontaal,
    OghamStones,
    TorLithanel
}

/// <summary>Зони дослідження: місця з власним іменем і небезпекою, вищою за небезпеку провінції.</summary>
public enum ExplorationZoneId
{
    Reikwald,
    Drakwald,
    GreyMountainsPass,
    HungerWood,
    HelFenn,
    BlackFirePass,
    BloodRiverValley,
    TrollCountry
}

/// <summary>Сторони світу в осях гри: північ це -Z, схід це +X.</summary>
public enum CompassDirection
{
    Here,
    North,
    NorthEast,
    East,
    SouthEast,
    South,
    SouthWest,
    West,
    NorthWest
}

/// <param name="X">Блоки від центру світу вздовж осі X, уже з урахуванням масштабу.</param>
/// <param name="Z">Блоки від центру світу вздовж осі Z, уже з урахуванням масштабу.</param>
public sealed record LandmarkAnchor(LandmarkId Id, ProvinceId Province, double X, double Z);

/// <param name="Radius">Радіус зони в блоках, уже з урахуванням масштабу.</param>
/// <param name="DangerTier">Небезпека від 1 до 5.</param>
public sealed record ExplorationZone(ExplorationZoneId Id, ProvinceId Province, double X, double Z, double Radius, int DangerTier);

/// <param name="OwnerFactionId">Код фракції. Саму фракцію реєструє її модуль, ядро знає лише код.</param>
/// <param name="BaseCorruptionRate">Приріст Порчі у відсоткових пунктах за реальну хвилину.</param>
/// <param name="DangerTier">Небезпека від 1 до 5.</param>
public sealed record ProvinceDefinition(
    ProvinceId Id,
    string OwnerFactionId,
    CorruptionType BaseCorruptionType,
    float BaseCorruptionRate,
    int DangerTier,
    IReadOnlyList<LandmarkId> CanonicalLandmarks)
{
    /// <summary>Чиста земля: сама не псує, і легка Порча в ній спадає.</summary>
    public bool IsClean => BaseCorruptionRate <= 0;
}

/// <summary>Орієнтир відносно спостерігача: горизонтальна відстань у блоках і напрям до нього.</summary>
public sealed record LandmarkBearing(LandmarkAnchor Landmark, double Distance, CompassDirection Direction);
