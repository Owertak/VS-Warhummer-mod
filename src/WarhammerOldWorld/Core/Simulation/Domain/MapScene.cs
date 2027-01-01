namespace WarhammerOldWorld.Core.Simulation.Domain;

/// <summary>Знак на екрані: що намалювати, де саме і що сказати, коли на нього наведуть курсор.</summary>
/// <param name="Id">Порожній у нерухомих місць.</param>
/// <param name="ScreenX">Середина знака у вікні карти.</param>
public sealed record MapIcon(string Id, MarkerKind? Kind, string Icon, double X, double Z, double ScreenX, double ScreenY, double Size, string Name, string Detail, double Radius)
{
    /// <summary>Мегаподія пульсує, щоб її помітили з першого погляду.</summary>
    public bool Pulses => Kind == MarkerKind.Event;
}

/// <summary>
/// Усе, що знає клієнт про карту: незмінний атлас і рухомі знаки, складені з повного знімка й дельт.
/// Не залежить від рушія, тому правила показу перевіряють тести.
/// </summary>
public sealed class MapScene(StrategicAtlas atlas)
{
    private readonly Dictionary<string, MapMarker> markers = [];
    private readonly List<ChronicleEntry> chronicle = [];

    public StrategicAtlas Atlas { get; } = atlas;

    public IReadOnlyCollection<MapMarker> Markers => markers.Values;

    /// <summary>Найновіші записи першими.</summary>
    public IReadOnlyList<ChronicleEntry> Chronicle => chronicle;

    /// <summary>Порча від подій, що тривають зараз.</summary>
    public IReadOnlyList<CorruptionZone> LiveCorruption { get; private set; } = [];

    /// <summary>Зростає з кожною зміною: вікно перемальовується лише тоді.</summary>
    public int Revision { get; private set; }

    public MapMarker? Waypoint => markers.GetValueOrDefault("w");

    /// <param name="full">Забути все, що було: сервер надіслав повний знімок.</param>
    public void Apply(bool full, IEnumerable<MapMarker> changed, IEnumerable<string> removed, IEnumerable<ChronicleEntry> news, IReadOnlyList<CorruptionZone>? corruption)
    {
        if (full)
        {
            markers.Clear();
            chronicle.Clear();
        }

        foreach (string id in removed) markers.Remove(id);
        foreach (MapMarker marker in changed) markers[marker.Id] = marker;
        foreach (ChronicleEntry entry in news.OrderBy(n => n.Sequence))
        {
            if (chronicle.Count == 0 || entry.Sequence > chronicle[0].Sequence) chronicle.Insert(0, entry);
        }

        if (chronicle.Count > StrategicSimulationEngine.ChronicleSize) chronicle.RemoveRange(StrategicSimulationEngine.ChronicleSize, chronicle.Count - StrategicSimulationEngine.ChronicleSize);
        if (corruption is not null) LiveCorruption = [.. corruption.Where(c => c.Radius > 0)];
        Revision++;
    }

    /// <summary>Видимі знаки знизу догори: пізніший лежить поверх.</summary>
    /// <param name="scale">Масштаб інтерфейсу гри.</param>
    public List<MapIcon> Icons(StrategicMapView view, double scale = 1)
    {
        List<MapIcon> icons = [];
        foreach (MapPlace place in Atlas.Places.OrderBy(p => p.Tier))
        {
            if (place.Detail > view.Detail || view.Zoom < MinZoomOf(place)) continue;
            Add("", null, place.Icon, place.X, place.Z, SizeOf(place, view.Detail), place.Name, "", 0);
        }

        foreach (MapMarker marker in markers.Values.OrderBy(m => Layer(m.Kind)))
        {
            if (DetailOf(marker.Kind) > view.Detail) continue;
            Add(marker.Id, marker.Kind, marker.Icon, marker.X, marker.Z, SizeOf(marker.Kind), marker.Name, marker.Detail, marker.Radius);
        }

        return icons;

        void Add(string id, MarkerKind? kind, string icon, double x, double z, double size, string name, string detail, double radius)
        {
            (double screenX, double screenY) = view.WorldToScreen(x, z);
            double reach = size * scale / 2;
            if (screenX < -reach || screenY < -reach || screenX > view.Width + reach || screenY > view.Height + reach) return;
            // Прапорець мітки стоїть держаком на точці, щоб не закривати герб міста.
            if (kind == MarkerKind.Waypoint) (screenX, screenY) = (screenX + reach * 0.55, screenY - reach * 0.9);
            icons.Add(new MapIcon(id, kind, icon, x, z, screenX, screenY, size * scale, name, detail, radius));
        }
    }

    /// <summary>Знак під курсором: верхній із тих, у які влучили.</summary>
    public static MapIcon? HitTest(IReadOnlyList<MapIcon> icons, double screenX, double screenY)
        => icons.LastOrDefault(i => Math.Abs(i.ScreenX - screenX) <= i.Size / 2 && Math.Abs(i.ScreenY - screenY) <= i.Size / 2);

    /// <summary>З якого наближення видно рухомий знак.</summary>
    public static MapDetail DetailOf(MarkerKind kind) => kind switch
    {
        MarkerKind.Traveller or MarkerKind.Monument or MarkerKind.Army or MarkerKind.Ship => MapDetail.Roads,
        MarkerKind.Battlefield => MapDetail.Wayside,
        MarkerKind.WildPlace => MapDetail.Wilds,
        _ => MapDetail.Realm
    };

    /// <summary>Менші міста й форти видно вже на огляді, села лише зблизька.</summary>
    public static double MinZoomOf(MapPlace place) => place switch
    {
        { Tier: StrategicAtlas.TownTier } => TownZoom,
        { Icon: "village" } => VillageZoom,
        _ => 0
    };

    public const double TownZoom = 0.18, VillageZoom = 0.75;

    private static double SizeOf(MapPlace place, MapDetail detail) => place.Tier switch
    {
        >= 3 => detail == MapDetail.Realm ? 32 : 44,
        2 => detail == MapDetail.Realm ? 24 : 36,
        1 => 28,
        _ => detail == MapDetail.Roads ? 15 : 24
    };

    private static double SizeOf(MarkerKind kind) => kind switch
    {
        MarkerKind.Event => 40,
        MarkerKind.SpecialSite => 36,
        MarkerKind.Rumour => 24,
        MarkerKind.Waypoint or MarkerKind.Player => 30,
        _ => 26
    };

    private static int Layer(MarkerKind kind) => kind switch
    {
        MarkerKind.WildPlace => 0,
        MarkerKind.Battlefield or MarkerKind.Monument => 1,
        MarkerKind.Rumour or MarkerKind.SpecialSite => 2,
        MarkerKind.Traveller or MarkerKind.Army or MarkerKind.Ship => 3,
        MarkerKind.Event => 4,
        MarkerKind.Waypoint => 5,
        _ => 6
    };
}
