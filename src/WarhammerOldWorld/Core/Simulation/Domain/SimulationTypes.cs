namespace WarhammerOldWorld.Core.Simulation.Domain;

public enum TravellerKind
{
    Caravan,
    Stagecoach,
    Pilgrims,
    GoldTrain,
    Refugees,
    Raiders
}

public enum WorldEventType
{
    ChaosInvasion,
    GreatWaaagh,
    Vermintide,
    VampireWars,
    MallobaudeCivilWar,
    NurglePlague,
    WildHunt,
    WarpstoneMeteoriteFall,
    RefugeeColumn,
    HistoricBattleMonument,
    OgreMercenaryCampSpawn,
    BeastmenUprising,
    NorscanRaid,
    WitchHunt,
    ImperialFestival,
    DwarfGrudge,
    PirateBlockade
}

/// <summary>Де спалахує подія.</summary>
public enum EventPlace
{
    City,

    /// <summary>Посеред тракту між містами.</summary>
    Road,

    /// <summary>У глушині неподалік міста.</summary>
    Wilds,

    /// <summary>На полі недавньої битви.</summary>
    Battlefield
}

/// <summary>Рядок таблиці travellers.json: хто ходить трактами.</summary>
/// <param name="Speed">Блоків за ігрову годину.</param>
/// <param name="Count">Скільки їх водночас у дорозі. Нуль: з'являються лише через події.</param>
/// <param name="Regions">Звідки вирушають. Порожньо: з будь-якого міста.</param>
/// <param name="Goals">Куди йдуть. Порожньо: у сусіднє місто.</param>
/// <param name="Strength">Сила охорони або нападників, коли вони зустрінуться.</param>
public sealed record TravellerProfile(
    TravellerKind Kind, string NameKey, string Icon, double Speed, int Count, IReadOnlyList<string> Regions, IReadOnlyList<string> Goals, int Strength);

/// <summary>Рядок таблиці world_events.json.</summary>
/// <param name="StartKey">Заголовок Хроніки. {0} це місце.</param>
/// <param name="Regions">Краї, де подія може спалахнути. Порожньо: будь-де.</param>
/// <param name="Weight">Як часто її обирають серед інших.</param>
/// <param name="FromDay">Раніше цього дня світу сама не почнеться: новачок не зустріне Архаона першого ранку.</param>
/// <param name="Corruption">Порча на відсоток за хвилину в епіцентрі.</param>
/// <param name="Battle">Чи лишає по собі поле битви.</param>
public sealed record WorldEventDefinition(
    WorldEventType Type, string NameKey, string StartKey, string EndKey, string Icon, EventPlace Place, IReadOnlyList<string> Regions,
    double Radius, double MinDays, double MaxDays, int Weight, double FromDay, double CooldownDays, double Corruption, int Raiders, int Refugees, bool Battle);

/// <summary>Місто очима симуляції.</summary>
public sealed record SimulationPlace(string Id, string NameKey, double X, double Z, int Tier, bool IsCity, string Region);
