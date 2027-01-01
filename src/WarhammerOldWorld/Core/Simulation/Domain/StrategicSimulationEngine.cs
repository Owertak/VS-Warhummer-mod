using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Core.Simulation.Domain;

/// <summary>
/// Стратегічний шар: каравани, загони, мегаподії й Хроніка. Рахує числа на мапі трактів і жодного чанка не вантажить,
/// тому світ живе й там, де нікого немає. Час бере з календаря гри, випадковість зі збереження: той самий стан дає те саме майбутнє.
/// </summary>
public sealed class StrategicSimulationEngine
{
    public const int ChronicleSize = 100, MaxEvents = 5, MaxBattlefields = 24, MaxMonuments = 12;
    public const double BattlefieldHours = 24 * 7;

    /// <summary>Довший стрибок часу (сон, команда /time) рахуємо частинами, щоб загони не пролетіли один повз одного.</summary>
    private const double StepHours = 1, MaxCatchUpHours = 24 * 14;

    /// <summary>Про однакові прибуття Хроніка пише не частіше.</summary>
    private const double RepeatHours = 24;

    private const double EventEveryHours = 30, MeetingDistance = 260, WildsNear = 1800, WildsFar = 5200;

    /// <summary>Скільки каравани можуть доганяти свою чисельність за один крок.</summary>
    private const int SpawnsPerStep = 4;

    private static readonly IReadOnlyList<WorldEventDefinition> BuiltInEvents = GameData.Load<WorldEventDefinition>("world_events.json");
    private static readonly IReadOnlyList<TravellerProfile> BuiltInTravellers = GameData.Load<TravellerProfile>("travellers.json");

    private readonly Dictionary<WorldEventType, WorldEventDefinition> definitions;
    private readonly Dictionary<TravellerKind, TravellerProfile> profiles;
    private readonly Func<double, double, bool> isLand;

    /// <param name="isLand">Чи суходіл у точці: метеорит не падає в море.</param>
    public StrategicSimulationEngine(SimulationMap map, StrategicState state, Func<double, double, bool>? isLand = null)
    {
        (Map, State, this.isLand) = (map, state.Normalize(), isLand ?? ((_, _) => true));
        definitions = Events.ToDictionary(e => e.Type);
        profiles = Travellers.ToDictionary(t => t.Kind);
        // Після зміни карти частина трактів могла зникнути разом із тими, хто ними йшов.
        State.Travellers.RemoveAll(t => t.Leg >= t.Route.Count || t.Route.Any(leg => map.Road(leg) is null) || !profiles.ContainsKey(t.Kind));
        State.Events.RemoveAll(e => !definitions.ContainsKey(e.Type));
    }

    public static IReadOnlyList<WorldEventDefinition> Events => BuiltInEvents;

    public static IReadOnlyList<TravellerProfile> Travellers => BuiltInTravellers;

    public SimulationMap Map { get; }

    public StrategicState State { get; }

    public WorldEventDefinition DefinitionOf(WorldEvent worldEvent) => definitions[worldEvent.Type];

    public TravellerProfile ProfileOf(Traveller traveller) => profiles[traveller.Kind];

    /// <summary>Тип події з команди: регістр, дефіси й підкреслення не важать.</summary>
    public static WorldEventType? FindType(string word)
    {
        string plain = word.Replace("_", "").Replace("-", "");
        return Events.FirstOrDefault(e => string.Equals(e.Type.ToString(), plain, StringComparison.OrdinalIgnoreCase))?.Type;
    }

    /// <summary>Рухає світ до цієї години календаря.</summary>
    public void AdvanceTo(double hours)
    {
        if (State.LastHours < 0 || hours < State.LastHours)
        {
            // Новий світ або хтось перевів календар назад: просто починаємо звідси.
            State.LastHours = hours;
            if (State.NextEventAt < 0) State.NextEventAt = hours + EventEveryHours / 3;
        }

        double from = Math.Max(State.LastHours, hours - MaxCatchUpHours);
        State.LastHours = from;
        while (State.LastHours < hours)
        {
            double step = Math.Min(StepHours, hours - State.LastHours);
            State.LastHours += step;
            Step(step);
        }
    }

    /// <summary>Запускає подію негайно. Без міста обирає його сама.</summary>
    /// <returns>null, якщо місця для неї немає: скажімо, пам'ятник ще нема де ставити.</returns>
    public WorldEvent? Trigger(WorldEventType type, string? cityId = null)
    {
        Random random = NextRandom();
        WorldEventDefinition definition = definitions[type];
        SimulationPlace? city = cityId is null ? ChooseCity(definition, random) : Map.Find(cityId);
        if (city is null) return null;

        Battlefield? field = null;
        if (definition.Place == EventPlace.Battlefield)
        {
            field = State.Battlefields.Where(b => cityId is null || b.Place == cityId).MaxBy(b => b.Strength);
            if (field is null) return null;
            State.Battlefields.Remove(field);
            city = Map.Find(field.Place) ?? city;
        }

        (double x, double z) = field is null ? Locate(definition, city, random) : (field.X, field.Z);
        bool permanent = definition.MaxDays <= 0;
        var worldEvent = new WorldEvent
        {
            Id = State.NextId++, Type = type, Place = city.Id, X = x, Z = z, StartedAt = State.LastHours, Permanent = permanent,
            EndsAt = permanent ? double.MaxValue : State.LastHours + 24 * (definition.MinDays + random.NextDouble() * (definition.MaxDays - definition.MinDays))
        };
        State.Events.Add(worldEvent);
        State.Cooldowns[type] = State.LastHours + definition.CooldownDays * 24;
        while (State.Events.Count(e => e.Permanent) > MaxMonuments) State.Events.Remove(State.Events.First(e => e.Permanent));
        Write(definition.StartKey, definition.Icon, x, z, city.NameKey);
        for (int i = 0; i < definition.Raiders; i++) SendFrom(city, TravellerKind.Raiders, random, worldEvent.Id);
        for (int i = 0; i < definition.Refugees; i++) SendFrom(city, TravellerKind.Refugees, random, worldEvent.Id);
        return worldEvent;
    }

    /// <summary>Порча від подій у точці, відсотків за хвилину. До краю радіуса сходить нанівець.</summary>
    public double CorruptionAt(double x, double z)
    {
        double total = 0;
        foreach (WorldEvent worldEvent in State.Events)
        {
            WorldEventDefinition definition = definitions[worldEvent.Type];
            if (definition.Corruption <= 0) continue;
            double distance = Distance(worldEvent.X, worldEvent.Z, x, z);
            total += definition.Corruption * Math.Max(0, 1 - distance / definition.Radius);
        }

        return total;
    }

    /// <summary>Дописує Хроніку. Сюди ж пишуть інші модулі: облоги, смерть ватажка, подвиг гравця.</summary>
    public ChronicleEntry Write(string key, string icon, double x, double z, params string[] arguments)
    {
        var entry = new ChronicleEntry { Sequence = State.NextSequence++, Hours = State.LastHours, Key = key, Icon = icon, X = Math.Round(x), Z = Math.Round(z), Arguments = [.. arguments] };
        State.Chronicle.Add(entry);
        if (State.Chronicle.Count > ChronicleSize) State.Chronicle.RemoveRange(0, State.Chronicle.Count - ChronicleSize);
        return entry;
    }

    /// <summary>Новини для дошки: свіже важить стільки ж, скільки близьке. Сто блоків шляху старять звістку на годину.</summary>
    public IReadOnlyList<ChronicleEntry> NewsNear(double x, double z, int count)
        => [.. State.Chronicle.OrderBy(c => State.LastHours - c.Hours + Distance(c.X, c.Z, x, z) / 100).ThenByDescending(c => c.Sequence).Take(count)];

    /// <summary>Запам'ятовує свіже поле битви. Його покаже карта, а згодом там може стати пам'ятник.</summary>
    public Battlefield AddBattlefield(double x, double z, int strength)
    {
        var field = new Battlefield { Id = State.NextId++, X = Math.Round(x), Z = Math.Round(z), Hours = State.LastHours, Strength = strength, Place = Map.NearestCity(x, z).Id };
        State.Battlefields.Add(field);
        if (State.Battlefields.Count > MaxBattlefields) State.Battlefields.RemoveAt(0);
        return field;
    }

    private void Step(double hours)
    {
        Random random = NextRandom();
        foreach (Traveller traveller in State.Travellers.ToArray()) Move(traveller, hours);
        Meetings(random);
        EndEvents();
        State.Battlefields.RemoveAll(b => State.LastHours - b.Hours > BattlefieldHours);
        KeepRoadsBusy(random);
        if (State.LastHours < State.NextEventAt) return;
        State.NextEventAt = State.LastHours + EventEveryHours * (0.6 + random.NextDouble() * 0.8);
        if (State.Events.Count(e => !e.Permanent) < MaxEvents) StartSomething(random);
    }

    private void Move(Traveller traveller, double hours)
    {
        double left = profiles[traveller.Kind].Speed * hours;
        while (left > 0)
        {
            VectorRoadSpline road = Map.Road(traveller.Route[traveller.Leg])!;
            double rest = road.Length - traveller.Along;
            if (left < rest)
            {
                traveller.Along += left;
                break;
            }

            left -= rest;
            traveller.Along = 0;
            if (++traveller.Leg < traveller.Route.Count) continue;
            State.Travellers.Remove(traveller);
            Arrive(traveller);
            return;
        }

        Place(traveller);
    }

    private void Arrive(Traveller traveller)
    {
        if (Map.Find(traveller.Destination) is not { } goal || Map.Find(traveller.Origin) is not { } origin) return;
        string? key = traveller.Kind switch
        {
            TravellerKind.GoldTrain => "wholdworld:chronicle-gold-arrived",
            TravellerKind.Refugees => "wholdworld:chronicle-refugees-arrived",
            TravellerKind.Raiders => "wholdworld:chronicle-raid-reached",
            _ => null
        };
        // Звичайні каравани приходять щогодини, а десяток однакових наїздів за добу витіснив би з Хроніки важливе.
        if (key is not null && !State.Chronicle.Any(c => c.Key == key && State.LastHours - c.Hours < RepeatHours)) Write(key, profiles[traveller.Kind].Icon, goal.X, goal.Z, goal.NameKey, origin.NameKey);
    }

    private void Meetings(Random random)
    {
        foreach (Traveller raiders in State.Travellers.Where(t => t.Kind == TravellerKind.Raiders).ToArray())
        {
            Traveller? prey = State.Travellers.FirstOrDefault(t => t.Kind != TravellerKind.Raiders && t.Kind != TravellerKind.Pilgrims && Distance(t.X, t.Z, raiders.X, raiders.Z) < MeetingDistance);
            if (prey is null) continue;
            int attack = profiles[TravellerKind.Raiders].Strength, defence = profiles[prey.Kind].Strength;
            bool robbed = random.Next(attack + defence) < attack;
            State.Travellers.Remove(robbed ? prey : raiders);
            Battlefield field = AddBattlefield(raiders.X, raiders.Z, attack + defence);
            Write(robbed ? "wholdworld:chronicle-caravan-lost" : "wholdworld:chronicle-raid-beaten", robbed ? "skull" : "sword", field.X, field.Z,
                profiles[prey.Kind].NameKey, Map.Find(field.Place)!.NameKey);
        }
    }

    private void EndEvents()
    {
        foreach (WorldEvent worldEvent in State.Events.Where(e => !e.Permanent && e.EndsAt <= State.LastHours).ToArray())
        {
            WorldEventDefinition definition = definitions[worldEvent.Type];
            State.Events.Remove(worldEvent);
            if (definition.Battle) AddBattlefield(worldEvent.X, worldEvent.Z, 100 + (int)definition.Radius / 40);
            Write(definition.EndKey, definition.Icon, worldEvent.X, worldEvent.Z, Map.Find(worldEvent.Place)?.NameKey ?? definition.NameKey);
        }
    }

    private void KeepRoadsBusy(Random random)
    {
        int spawned = 0;
        foreach (TravellerProfile profile in Travellers)
        {
            for (int missing = profile.Count - State.Travellers.Count(t => t.Kind == profile.Kind && t.EventId == 0); missing > 0 && spawned < SpawnsPerStep; missing--)
            {
                SimulationPlace[] starts = [.. Map.Connected.Where(c => Allowed(profile.Regions, c.Region))];
                if (starts.Length == 0) break;
                if (SendFrom(starts[random.Next(starts.Length)], profile.Kind, random)) spawned++;
            }
        }
    }

    private bool SendFrom(SimulationPlace origin, TravellerKind kind, Random random, int eventId = 0)
    {
        TravellerProfile profile = profiles[kind];
        string[] goals = [.. profile.Goals.Where(g => g != origin.Id && Map.Find(g) is not null)];
        string? goal = goals.Length > 0 ? goals[random.Next(goals.Length)] : Map.NeighbourOf(origin.Id, random)?.Id;
        if (goal is null || Map.Route(origin.Id, goal) is not { } route) return false;
        var traveller = new Traveller { Id = State.NextId++, Kind = kind, Origin = origin.Id, Destination = goal, Route = route, EventId = eventId };
        // Новий світ не повинен починатися з юрби караванів біля кожної брами.
        if (eventId == 0) traveller.Along = random.NextDouble() * Map.Road(route[0])!.Length;
        Place(traveller);
        State.Travellers.Add(traveller);
        return true;
    }

    private void Place(Traveller traveller)
    {
        RouteLeg leg = traveller.Route[traveller.Leg];
        (double x, double z) = SimulationMap.PointOn(Map.Road(leg)!, traveller.Along, leg.Reverse);
        (traveller.X, traveller.Z) = (Math.Round(x, 1), Math.Round(z, 1));
    }

    private void StartSomething(Random random)
    {
        double day = State.LastHours / 24;
        WorldEventDefinition[] ready = [.. Events.Where(e => e.Weight > 0 && day >= e.FromDay
            && State.Cooldowns.GetValueOrDefault(e.Type, double.MinValue) <= State.LastHours && (e.Place != EventPlace.Battlefield || State.Battlefields.Count > 0))];
        int roll = random.Next(Math.Max(1, ready.Sum(e => e.Weight)));
        foreach (WorldEventDefinition definition in ready)
        {
            roll -= definition.Weight;
            if (roll >= 0) continue;
            Trigger(definition.Type);
            return;
        }
    }

    private SimulationPlace? ChooseCity(WorldEventDefinition definition, Random random)
    {
        HashSet<string> busy = [.. State.Events.Where(e => !e.Permanent).Select(e => e.Place)];
        IReadOnlyList<SimulationPlace> pool = definition.Place == EventPlace.Road ? Map.Connected : Map.Cities;
        SimulationPlace[] cities = [.. pool.Where(c => Allowed(definition.Regions, c.Region))];
        SimulationPlace[] quiet = [.. cities.Where(c => !busy.Contains(c.Id))];
        if (quiet.Length > 0) cities = quiet;
        return cities.Length == 0 ? null : cities[random.Next(cities.Length)];
    }

    private (double X, double Z) Locate(WorldEventDefinition definition, SimulationPlace city, Random random)
    {
        if (definition.Place == EventPlace.City) return (city.X, city.Z);
        if (definition.Place == EventPlace.Road)
        {
            VectorRoadSpline[] roads = [.. Map.RoadsOf(city.Id)];
            if (roads.Length > 0)
            {
                VectorRoadSpline road = roads[random.Next(roads.Length)];
                return SimulationMap.PointOn(road, road.Length * (0.3 + random.NextDouble() * 0.4), false);
            }
        }

        for (int attempt = 0; attempt < 24; attempt++)
        {
            double angle = random.NextDouble() * Math.Tau, distance = WildsNear + random.NextDouble() * (WildsFar - WildsNear);
            (double x, double z) = (Math.Round(city.X + Math.Sin(angle) * distance), Math.Round(city.Z + Math.Cos(angle) * distance));
            if (isLand(x, z)) return (x, z);
        }

        return (city.X, city.Z);
    }

    /// <summary>Випадковість залежить лише від збереженого стану, тож перезапуск сервера нічого не змінює.</summary>
    private Random NextRandom()
    {
        State.Seed = unchecked(State.Seed * 1103515245 + 12345);
        return new Random(State.Seed);
    }

    private static bool Allowed(IReadOnlyList<string> regions, string region) => regions.Count == 0 || regions.Contains(region);

    private static double Distance(double ax, double az, double bx, double bz) => Math.Sqrt((ax - bx) * (ax - bx) + (az - bz) * (az - bz));
}
