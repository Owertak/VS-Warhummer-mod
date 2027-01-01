using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Core.Simulation.Domain;

public enum MarkerKind
{
    Traveller,
    Event,
    Battlefield,
    Monument,
    SpecialSite,

    /// <summary>Особливе місце, про яке гравець лише чув: знак питання і приблизна точка.</summary>
    Rumour,
    WildPlace,
    Player,
    Waypoint,

    /// <summary>Війська Спринту 3 і кораблі Спринту 4.</summary>
    Army,
    Ship
}

/// <summary>Рухомий знак карти. Координати в блоках від центру карти.</summary>
/// <param name="Name">Назва з частин для PlaceName або ім'я гравця.</param>
/// <param name="Radius">Радіус дії події, 0 якщо його немає.</param>
public sealed record MapMarker(string Id, MarkerKind Kind, double X, double Z, string Icon, string Name, string Detail = "", double Radius = 0);

/// <summary>
/// Джерело знаків для карти на K. Модуль армій чи кораблів додає власне джерело,
/// а карта, пакети й туман війни вже готові й від нього не залежать.
/// </summary>
public interface IMapMarkerProvider
{
    /// <param name="viewer">UID гравця, який дивиться: чужих таємниць карта не видає.</param>
    IEnumerable<MapMarker> Markers(string viewer);
}

/// <summary>Знаки самої симуляції: загони, події, поля битв.</summary>
public sealed class SimulationMarkers(StrategicSimulationEngine engine) : IMapMarkerProvider
{
    public IEnumerable<MapMarker> Markers(string viewer)
    {
        foreach (Traveller traveller in engine.State.Travellers)
        {
            TravellerProfile profile = engine.ProfileOf(traveller);
            yield return new MapMarker($"t{traveller.Id}", MarkerKind.Traveller, traveller.X, traveller.Z, profile.Icon, profile.NameKey, engine.Map.Find(traveller.Destination)?.NameKey ?? "");
        }

        foreach (WorldEvent worldEvent in engine.State.Events)
        {
            WorldEventDefinition definition = engine.DefinitionOf(worldEvent);
            yield return new MapMarker($"e{worldEvent.Id}", worldEvent.Permanent ? MarkerKind.Monument : MarkerKind.Event, worldEvent.X, worldEvent.Z, definition.Icon, definition.NameKey,
                engine.Map.Find(worldEvent.Place)?.NameKey ?? "", worldEvent.Permanent ? 0 : definition.Radius);
        }

        foreach (Battlefield field in engine.State.Battlefields)
        {
            yield return new MapMarker($"b{field.Id}", MarkerKind.Battlefield, field.X, field.Z, "sword", "wholdworld:marker-battlefield", engine.Map.Find(field.Place)?.NameKey ?? "");
        }
    }
}

/// <summary>Особливі місця: відкриті показує точно, про решту лише ходять чутки.</summary>
public sealed class SpecialSiteMarkers(IReadOnlyList<(string Id, string NameKey, string Icon, double X, double Z)> sites, Func<string, PlayerMapKnowledge> knowledge) : IMapMarkerProvider
{
    /// <summary>Чутка збрехала не більше ніж на стільки блоків.</summary>
    public const int RumourError = 1500;

    public IEnumerable<MapMarker> Markers(string viewer)
    {
        PlayerMapKnowledge known = knowledge(viewer);
        foreach ((string id, string nameKey, string icon, double x, double z) in sites)
        {
            if (known.Discovered.Contains(id))
            {
                yield return new MapMarker("s-" + id, MarkerKind.SpecialSite, x, z, icon, nameKey);
                continue;
            }

            // Похибка стала для місця: інакше, відкривши карту десять разів, можна було б вирахувати середину.
            uint hash = id.Aggregate(2166136261u, (h, c) => (h ^ c) * 16777619u);
            double angle = hash % 360 * Math.PI / 180, distance = RumourError * (0.4 + (hash >> 10) % 60 / 100.0);
            yield return new MapMarker("s-" + id, MarkerKind.Rumour, Math.Round(x + Math.Sin(angle) * distance), Math.Round(z + Math.Cos(angle) * distance), "unknown", "wholdworld:marker-rumour", "", RumourError);
        }
    }
}

/// <summary>Нори, кургани й печери, на які гравець уже натрапив сам.</summary>
public sealed class WildPlaceMarkers(WildernessAndCorridorPopulator wilderness, Func<string, PlayerMapKnowledge> knowledge) : IMapMarkerProvider
{
    /// <summary>Пошук місця за кодом рахує його заново, а карту питають щосекунди.</summary>
    private readonly Dictionary<string, MapMarker?> known = [];

    public IEnumerable<MapMarker> Markers(string viewer) => knowledge(viewer).Discovered.ToArray().Select(MarkerOf).OfType<MapMarker>();

    private MapMarker? MarkerOf(string id)
    {
        if (known.TryGetValue(id, out MapMarker? marker)) return marker;
        return known[id] = wilderness.Find(id) is { } spot ? new MapMarker("v-" + spot.Id, MarkerKind.WildPlace, spot.X, spot.Z, StrategicAtlas.IconOf(spot), spot.Name) : null;
    }
}

public sealed record MarkerDelta(IReadOnlyList<MapMarker> Changed, IReadOnlyList<string> Removed)
{
    public bool IsEmpty => Changed.Count == 0 && Removed.Count == 0;
}

/// <summary>Пам'ятає, що вже бачить один гравець, і видає лише різницю.</summary>
public sealed class MarkerTracker
{
    private Dictionary<string, MapMarker> sent = [];

    public MarkerDelta Update(IEnumerable<MapMarker> now)
    {
        Dictionary<string, MapMarker> next = [];
        List<MapMarker> changed = [];
        foreach (MapMarker marker in now)
        {
            if (!next.TryAdd(marker.Id, marker)) continue;
            if (!sent.TryGetValue(marker.Id, out MapMarker? old) || old != marker) changed.Add(marker);
        }

        string[] removed = [.. sent.Keys.Where(id => !next.ContainsKey(id))];
        sent = next;
        return new MarkerDelta(changed, removed);
    }
}
