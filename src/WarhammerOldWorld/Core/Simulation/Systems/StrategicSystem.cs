using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Simulation.Network;
using WarhammerOldWorld.Core.Systems;
using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Core.Simulation.Systems;

/// <summary>
/// Зв'язує стратегічний шар із сервером: годинник, збереження, відкриття гравців і пакети карти.
/// У світі без карти Старого Світу мовчить. Модулі наступних спринтів додають свої знаки через <see cref="AddProvider"/>.
/// </summary>
public sealed class StrategicSystem
{
    private const string SaveKey = "wholdworld:strategic_state", KnowledgeKey = "wholdworld:map_knowledge";
    private const int TickMs = 2000, DeltaMs = 1000;

    /// <summary>З якої відстані гравець «знайшов» місце.</summary>
    private const int SiteSight = 120, WildSight = 24;

    private const int PamphletNews = 6;
    private const double RumourDistance = 32000;

    private readonly ICoreServerAPI api;
    private readonly OldWorldMapSystem map;
    private readonly IServerNetworkChannel channel;
    private readonly List<IMapMarkerProvider> providers = [];
    private readonly Dictionary<string, PlayerMapKnowledge> knowledge = [];
    private readonly Dictionary<string, Viewer> viewers = [];
    private Task<MapAtlasPacket>? atlas;

    public StrategicSystem(ICoreServerAPI api, OldWorldMapSystem map)
    {
        (this.api, this.map) = (api, map);
        channel = api.Network.GetChannel(StrategicChannel.Name)
            .SetMessageHandler<MapRequestPacket>(OnMapRequest)
            .SetMessageHandler<WaypointPacket>(OnWaypoint);
        map.WhenReady(Start);
        api.Event.PlayerDisconnect += player =>
        {
            viewers.Remove(player.PlayerUID);
            knowledge.Remove(player.PlayerUID);
        };
    }

    /// <summary>null, якщо світ створено без карти Старого Світу.</summary>
    public StrategicSimulationEngine? Engine { get; private set; }

    public IReadOnlyList<SpecialWorldSite> SpecialSites => Realm?.Settlements.Catalog.SpecialSites ?? [];

    private ContinentRealm? Realm => map.World?.Home;

    /// <summary>Додає на карту нове джерело знаків: війська, кораблі.</summary>
    public void AddProvider(IMapMarkerProvider provider) => providers.Add(provider);

    /// <summary>Що знає гравець. Зберігається разом із ним.</summary>
    public PlayerMapKnowledge KnowledgeOf(IServerPlayer player)
    {
        if (knowledge.TryGetValue(player.PlayerUID, out PlayerMapKnowledge? known)) return known;
        known = Read<PlayerMapKnowledge>(player.GetModdata(KnowledgeKey)) ?? new PlayerMapKnowledge();
        known.Discovered ??= [];
        return knowledge[player.PlayerUID] = known;
    }

    /// <summary>Листівки: що сталося нещодавно поблизу цієї дошки.</summary>
    public void ShowPamphlets(IServerPlayer player, BlockPos pos)
    {
        var packet = new PamphletPacket { X = pos.X, Y = pos.Y, Z = pos.Z };
        if (Engine is not null)
        {
            (double x, double z) = map.ToMapCoordinates(pos.X, pos.Z);
            packet.News = [.. Engine.NewsNear(x, z, PamphletNews).Select(ChroniclePacket.From)];
            packet.Rumours = [.. SpecialSites.Select(s => (Site: s, At: PlaceOf(s))).Where(s => Distance(s.At, (x, z)) < RumourDistance)
                .OrderBy(s => Distance(s.At, (x, z))).Take(2).Select(s => s.Site.LoreKey)];
        }

        channel.SendPacket(packet, player);
    }

    /// <summary>Точка особливого місця від центру карти.</summary>
    public (double X, double Z) PlaceOf(SpecialWorldSite site)
        => Realm?.Settlements.Find(site.Id) is { } built ? (built.X, built.Z) : map.Projection.ToBlocks(site.At[0], site.At[1]);

    private void Start()
    {
        if (Realm is not { } realm) return;
        StrategicState state = Read<StrategicState>(api.WorldManager.SaveGame.GetData(SaveKey)) ?? new StrategicState { Seed = api.World.Seed };
        Engine = new StrategicSimulationEngine(SimulationMap.From(realm), state, (x, z) => map.World!.HeightAt(x, z) > 0);
        map.EventCorruption = Engine.CorruptionAt;
        providers.Insert(0, new SimulationMarkers(Engine));
        providers.Insert(1, new SpecialSiteMarkers([.. SpecialSites.Select(s => (s.Id, s.NameKey, "site-" + s.Icon, PlaceOf(s).X, PlaceOf(s).Z))], Known));
        providers.Insert(2, new WildPlaceMarkers(realm.Settlements.Wilderness, Known));
        providers.Insert(3, new PlayerMarkers(api, map, this));

        // Зупинки всього континенту рахуються кілька секунд: не на головному потоці.
        atlas = Task.Run(() => BuildAtlas(realm));
        api.Event.GameWorldSave += () => api.WorldManager.SaveGame.StoreData(SaveKey, JsonUtil.ToBytes(Engine.State));
        api.Event.RegisterGameTickListener(_ => Tick(realm), TickMs);
        api.Event.RegisterGameTickListener(_ => SendDeltas(), DeltaMs);
    }

    private void Tick(ContinentRealm realm)
    {
        Engine!.AdvanceTo(api.World.Calendar.TotalHours);
        foreach (IServerPlayer player in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (player.Entity is null || player.ConnectionState != EnumClientState.Playing) continue;
            (double x, double z) = map.ToMapCoordinates(player.Entity.Pos);
            PlayerMapKnowledge known = KnowledgeOf(player);
            bool found = false;
            foreach (SpecialWorldSite site in SpecialSites)
            {
                double reach = SiteSight + (realm.Settlements.Find(site.Id)?.Plan.Radius ?? 0);
                if (Distance(PlaceOf(site), (x, z)) > reach || !known.Discover(site.Id)) continue;
                found = true;
                Notify(player, site.NameKey);
            }

            if (realm.Settlements.Wilderness.SpotAt(x, z, WildSight) is { Poi: not null } spot) found |= known.Discover(spot.Id);
            if (found) SaveKnowledge(player, known);
        }
    }

    private static void Notify(IServerPlayer player, string nameKey)
        => player.SendLocalisedMessage(Vintagestory.API.Config.GlobalConstants.GeneralChatGroup, "wholdworld:map-discovered", Vintagestory.API.Config.Lang.GetL(player.LanguageCode, nameKey));

    private PlayerMapKnowledge Known(string uid) => api.World.PlayerByUid(uid) is IServerPlayer player ? KnowledgeOf(player) : new PlayerMapKnowledge();

    private static void SaveKnowledge(IServerPlayer player, PlayerMapKnowledge known) => player.SetModdata(KnowledgeKey, JsonUtil.ToBytes(known));

    private void OnMapRequest(IServerPlayer player, MapRequestPacket packet)
    {
        if (!packet.Open)
        {
            viewers.Remove(player.PlayerUID);
            return;
        }

        if (atlas is null)
        {
            // Розмір нуль: клієнт пояснить, що цей світ карти не має.
            channel.SendPacket(new MapAtlasPacket(), player);
            return;
        }

        if (packet.NeedAtlas) SendAtlas(player);
        viewers[player.PlayerUID] = new Viewer();
        SendState(player, viewers[player.PlayerUID]);
    }

    private void SendAtlas(IServerPlayer player)
    {
        if (atlas!.IsCompletedSuccessfully)
        {
            channel.SendPacket(atlas.Result, player);
            return;
        }

        atlas.ContinueWith(task => api.Event.EnqueueMainThreadTask(() =>
        {
            if (task.Exception is { } error) api.Logger.Error("[wholdworld] strategic atlas failed: {0}", error.GetBaseException());
            else if (player.ConnectionState == EnumClientState.Playing) channel.SendPacket(task.Result, player);
        }, "wholdworld-atlas"), TaskScheduler.Default);
    }

    private void OnWaypoint(IServerPlayer player, WaypointPacket packet)
    {
        if (Realm is not { } realm) return;
        PlayerMapKnowledge known = KnowledgeOf(player);
        double limit = realm.Terrain.Projection.Size;
        // NaN не проходить жодного порівняння, тому умова записана через «усередині».
        bool inside = Math.Abs(packet.X) <= limit && Math.Abs(packet.Z) <= limit;
        if (packet.Set && !inside) return;
        known.HasWaypoint = packet.Set;
        (known.WaypointX, known.WaypointZ) = packet.Set ? (Math.Round(packet.X), Math.Round(packet.Z)) : (0, 0);
        SaveKnowledge(player, known);
        if (viewers.TryGetValue(player.PlayerUID, out Viewer? viewer)) SendState(player, viewer);
    }

    private void SendDeltas()
    {
        foreach ((string uid, Viewer viewer) in viewers)
        {
            if (api.World.PlayerByUid(uid) is IServerPlayer player) SendState(player, viewer);
        }
    }

    private void SendState(IServerPlayer player, Viewer viewer)
    {
        StrategicState state = Engine!.State;
        MarkerDelta delta = viewer.Markers.Update(providers.SelectMany(p => p.Markers(player.PlayerUID)));
        ChronicleEntry[] news = [.. state.Chronicle.Where(c => c.Sequence > viewer.LastNews)];
        PlayerMapKnowledge known = KnowledgeOf(player);
        int events = state.Events.Aggregate(known.Discovered.Count, (hash, e) => unchecked(hash * 31 + e.Id));
        bool full = !viewer.Greeted, corruption = full || events != viewer.Events;
        if (!full && delta.IsEmpty && news.Length == 0 && !corruption) return;

        channel.SendPacket(new MapStatePacket
        {
            Full = full,
            Changed = [.. delta.Changed.Select(MarkerPacket.From)],
            Removed = [.. delta.Removed],
            Chronicle = [.. news.Select(ChroniclePacket.From)],
            Corruption = corruption ? LiveCorruption(known) : null
        }, player);
        (viewer.Greeted, viewer.Events) = (true, events);
        if (news.Length > 0) viewer.LastNews = news[^1].Sequence;
    }

    // Порожній масив protobuf не відрізняє від відсутнього, тому «подій немає» передає коло нульового радіуса.
    private CorruptionZonePacket[] LiveCorruption(PlayerMapKnowledge known)
    {
        double size = Realm!.Terrain.Projection.Size;
        IEnumerable<CorruptionZone> sites = SpecialSites.Where(s => known.Discovered.Contains(s.Id)).Select(s => StrategicAtlas.CorruptionOf(s, PlaceOf(s).X, PlaceOf(s).Z, size)).OfType<CorruptionZone>();
        CorruptionZonePacket[] zones = [.. sites.Select(c => new CorruptionZonePacket { X = c.X, Z = c.Z, Radius = c.Radius, Strength = c.Strength }), .. Engine!.State.Events.Select(e => (Event: e, Definition: Engine.DefinitionOf(e))).Where(e => e.Definition.Corruption > 0)
            .Select(e => new CorruptionZonePacket { X = e.Event.X, Z = e.Event.Z, Radius = e.Definition.Radius, Strength = Math.Clamp(e.Definition.Corruption, 0.3, 1) })];
        return zones.Length > 0 ? zones : [new CorruptionZonePacket()];
    }

    private MapAtlasPacket BuildAtlas(ContinentRealm realm)
    {
        StrategicAtlas built = StrategicAtlas.Build(realm);
        (double centerX, double centerZ) = map.ToWorldCoordinates(0, 0);
        double[] origin = realm.Atlas.Origin;
        api.Logger.Notification("[wholdworld] strategic atlas places={0} roads={1} rivers={2}", built.Places.Count, built.Roads.Count, built.Rivers.Count);
        return new MapAtlasPacket
        {
            Size = realm.Terrain.Projection.Size, OriginU = origin[0], OriginV = origin[1], CenterX = centerX, CenterZ = centerZ,
            Places = [.. built.Places.Select(p => new PlacePacket { Name = p.Name, Icon = p.Icon, X = p.X, Z = p.Z, Detail = p.Detail, Tier = p.Tier })],
            Roads = [.. built.Roads.Select(Line)],
            Rivers = [.. built.Rivers.Select(Line)],
            Passes = [.. built.Passes.Select(Line)],
            Captions = [.. built.Captions.Select(c => new CaptionPacket { Name = c.Name, X = c.X, Z = c.Z, Sea = c.Sea })],
            Corruption = [.. built.Corruption.Select(c => new CorruptionZonePacket { X = c.X, Z = c.Z, Radius = c.Radius, Strength = c.Strength })]
        };

        static LinePacket Line(MapLine line) => new() { Points = [.. line.Points.SelectMany(p => new[] { p.X, p.Z })], Width = line.Width };
    }

    /// <summary>Зіпсований запис не повинен валити сервер: світ просто почне Хроніку спочатку.</summary>
    private T? Read<T>(byte[]? data) where T : class
    {
        if (data is null || data.Length == 0) return null;
        try
        {
            return JsonUtil.FromBytes<T>(data);
        }
        catch (Newtonsoft.Json.JsonException e)
        {
            api.Logger.Error("[wholdworld] cannot read {0}: {1}", typeof(T).Name, e.Message);
            return null;
        }
    }

    private static double Distance((double X, double Z) a, (double X, double Z) b) => Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Z - b.Z) * (a.Z - b.Z));

    /// <summary>Що вже надіслано тому, хто тримає карту відкритою.</summary>
    private sealed class Viewer
    {
        public MarkerTracker Markers { get; } = new();

        public bool Greeted { get; set; }

        public int LastNews { get; set; }

        public int Events { get; set; }
    }
}
