namespace WarhammerOldWorld.Core.Simulation.Domain;

/// <summary>Один відрізок маршруту. Тракт записано кінцями, а не номером: номер зміниться, щойно на карті додасться дорога.</summary>
public sealed class RouteLeg
{
    public string From { get; set; } = "";

    public string To { get; set; } = "";

    /// <summary>Чи йдуть від кінця тракту до початку.</summary>
    public bool Reverse { get; set; }
}

public sealed class Traveller
{
    public int Id { get; set; }

    public TravellerKind Kind { get; set; }

    public string Origin { get; set; } = "";

    public string Destination { get; set; } = "";

    public List<RouteLeg> Route { get; set; } = [];

    public int Leg { get; set; }

    /// <summary>Скільки блоків пройдено на теперішньому відрізку.</summary>
    public double Along { get; set; }

    /// <summary>Подія, що послала загін. Нуль: звичайна торгівля.</summary>
    public int EventId { get; set; }

    public double X { get; set; }

    public double Z { get; set; }
}

public sealed class WorldEvent
{
    public int Id { get; set; }

    public WorldEventType Type { get; set; }

    /// <summary>Місто, біля якого це сталося.</summary>
    public string Place { get; set; } = "";

    public double X { get; set; }

    public double Z { get; set; }

    public double StartedAt { get; set; }

    public double EndsAt { get; set; }

    /// <summary>Пам'ятник стоїть вічно й не рахується серед живих подій.</summary>
    public bool Permanent { get; set; }
}

public sealed class Battlefield
{
    public int Id { get; set; }

    public double X { get; set; }

    public double Z { get; set; }

    public double Hours { get; set; }

    /// <summary>Найближче місто.</summary>
    public string Place { get; set; } = "";

    /// <summary>Скільки бійців зійшлося. Найбільша битва дістане пам'ятник.</summary>
    public int Strength { get; set; }
}

/// <summary>Рядок Хроніки. Текст складає клієнт своєю мовою: тут лише ключ і підстановки, які теж можуть бути ключами.</summary>
public sealed class ChronicleEntry
{
    public int Sequence { get; set; }

    public double Hours { get; set; }

    public string Key { get; set; } = "";

    public List<string> Arguments { get; set; } = [];

    public string Icon { get; set; } = "scroll";

    public double X { get; set; }

    public double Z { get; set; }
}

/// <summary>Увесь стан стратегічного шару. Лежить у збереженні світу як JSON.</summary>
public sealed class StrategicState
{
    public const int CurrentVersion = 1;

    public int Version { get; set; } = CurrentVersion;

    public int Seed { get; set; } = 1;

    public int NextId { get; set; } = 1;

    public int NextSequence { get; set; } = 1;

    /// <summary>Година календаря останнього кроку. Від'ємна: світ щойно створено.</summary>
    public double LastHours { get; set; } = -1;

    public double NextEventAt { get; set; } = -1;

    public List<Traveller> Travellers { get; set; } = [];

    public List<WorldEvent> Events { get; set; } = [];

    public List<Battlefield> Battlefields { get; set; } = [];

    public List<ChronicleEntry> Chronicle { get; set; } = [];

    /// <summary>До якої години подія цього типу ще не повториться.</summary>
    public Dictionary<WorldEventType, double> Cooldowns { get; set; } = [];

    /// <summary>Лагодить старе або зіпсоване збереження: явний null у файлі не повинен валити сервер.</summary>
    public StrategicState Normalize()
    {
        Travellers = [.. (Travellers ?? []).Where(t => t is not null)];
        Events = [.. (Events ?? []).Where(e => e is not null)];
        Battlefields = [.. (Battlefields ?? []).Where(b => b is not null)];
        Chronicle = [.. (Chronicle ?? []).Where(c => c is not null)];
        Cooldowns ??= [];
        foreach (Traveller traveller in Travellers) traveller.Route ??= [];
        foreach (ChronicleEntry entry in Chronicle) entry.Arguments ??= [];
        IEnumerable<int> ids = Travellers.Select(t => t.Id).Concat(Events.Select(e => e.Id)).Concat(Battlefields.Select(b => b.Id));
        NextId = Math.Max(NextId, ids.DefaultIfEmpty().Max() + 1);
        NextSequence = Math.Max(NextSequence, Chronicle.Select(c => c.Sequence).DefaultIfEmpty().Max() + 1);
        Version = CurrentVersion;
        return this;
    }
}

/// <summary>Що гравець уже знає про світ. Зберігається разом із гравцем.</summary>
public sealed class PlayerMapKnowledge
{
    /// <summary>Більше диких місць за одне життя не обходить ніхто, а пакет лишається малим.</summary>
    public const int MaxPlaces = 2000;

    public int Version { get; set; } = 1;

    public List<string> Discovered { get; set; } = [];

    public bool HasWaypoint { get; set; }

    public double WaypointX { get; set; }

    public double WaypointZ { get; set; }

    /// <returns>true, якщо місце нове.</returns>
    public bool Discover(string id)
    {
        Discovered ??= [];
        if (Discovered.Contains(id)) return false;
        if (Discovered.Count >= MaxPlaces) Discovered.RemoveAt(0);
        Discovered.Add(id);
        return true;
    }
}
