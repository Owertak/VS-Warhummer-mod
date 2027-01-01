using ProtoBuf;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Core.Systems;

/// <summary>
/// Прив'язує карту до координат конкретного світу. У світі зі сценарію «Старий Світ» карта ще й створює землю;
/// у звичайному світі гри вона, як і раніше, лише ділить готову землю на провінції.
/// </summary>
public sealed class OldWorldMapSystem
{
    /// <summary>Налаштування світу: compact, grandoldworld або off.</summary>
    public const string SizeAttribute = "wholdworldMapSize";

    private const string CenterKey = "wholdworld:map_center";
    private const string SizeKey = "wholdworld:map_size";
    private const string NoMap = "off";

    /// <summary>Так мала карта звалась у збереженнях версій 0.2.</summary>
    private const string OldCompactName = "campaign";

    /// <summary>Брама, під якою починають нові гравці.</summary>
    private const string SpawnCity = "altdorf";
    private const string WorldgenPath = "worldgen/";
    private const int ChunkSize = 32;

    private readonly ICoreServerAPI api;
    private MapCenter? center;
    private WarhammerWorld? reference;

    public OldWorldMapSystem(ICoreServerAPI api, OldWorldProvinceRegistry registry)
    {
        this.api = api;
        Registry = registry;
        // Карта має бути готова до першого чанка, а той може з'явитися ще до RunGame.
        api.Event.SaveGameLoaded += LoadWorld;
        api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, ResolveCenter);
    }

    public OldWorldProvinceRegistry Registry { get; private set; }

    /// <summary>Земля, міста й тракти або null, якщо світ створено без карти Старого Світу.</summary>
    public WarhammerWorld? World { get; private set; }

    /// <summary>Довідкова карта для команд: справжня або, якщо світ її не має, карта кампанії.</summary>
    public WarhammerWorld Reference => World ?? (reference ??= LoadAtlas(api, MapSize.Compact));

    /// <summary>Де міста лежать у цьому світі. Без карти їхні місця задає масштаб із налаштувань сервера.</summary>
    public MapProjection Projection => World?.Home.Terrain.Projection
                                       ?? new MapProjection(OldWorldAtlas.BuiltIn.AroundSpawn(), OldWorldAtlas.BuiltIn.UnitsAtScaleOne * Registry.WorldRadius / OldWorldProvinceRegistry.BaseRadius);

    /// <summary>Додаткова Порча в точці карти: її приносять живі події. Задає стратегічна симуляція.</summary>
    public System.Func<double, double, double>? EventCorruption { get; set; }

    public bool IsReady => center is not null;

    private MapCenter Center => center ?? throw new InvalidOperationException("The Old World map is not ready before the RunGame phase.");

    /// <summary>Виконує дію, щойно карту прив'язано до світу.</summary>
    public void WhenReady(Action action) => api.Event.ServerRunPhase(EnumServerRunPhase.RunGame, action);

    /// <summary>Читає карту з assets мода. Окремо від світу, щоб команди й самоперевірка мали її завжди.</summary>
    public static WarhammerWorld LoadAtlas(ICoreAPI api, MapSize size)
        => WarhammerWorld.Load(
            path => api.Assets.Get(new AssetLocation("wholdworld", WorldgenPath + path)).Data,
            folder => api.Assets.GetLocations(WorldgenPath + folder + "/", "wholdworld").Select(l => l.Path[WorldgenPath.Length..]).Order(),
            size);

    /// <summary>Провінція на поверхні, незалежно від висоти.</summary>
    public ProvinceDefinition GetSurfaceProvinceAt(double worldX, double worldZ)
    {
        (double x, double z) = ToMapCoordinates(worldX, worldZ);
        return Registry.GetProvinceAt(x, OldWorldProvinceRegistry.UnderEmpireCeilingY, z);
    }

    public ProvinceDefinition GetProvinceAt(EntityPos pos)
    {
        (double x, double z) = ToMapCoordinates(pos);
        return Registry.GetProvinceAt(x, pos.Y, z);
    }

    /// <summary>Приріст Порчі за хвилину. На карті Старого Світу він росте вглиб Норски й Пусток.</summary>
    public float GetCorruptionRateAt(EntityPos pos)
    {
        ProvinceDefinition province = GetProvinceAt(pos);
        if (World is null || province.Id == ProvinceId.UnderEmpire) return province.BaseCorruptionRate;
        (double x, double z) = ToMapCoordinates(pos);
        return (World.RealmAt(x, z)?.Climate.At(x, z).CorruptionRate ?? 0) + (float)(EventCorruption?.Invoke(x, z) ?? 0);
    }

    public LandmarkBearing FindNearestLandmark(EntityPos pos)
    {
        (double x, double z) = ToMapCoordinates(pos);
        return Registry.FindNearestLandmark(x, z);
    }

    public ExplorationZone? FindZoneAt(EntityPos pos)
    {
        (double x, double z) = ToMapCoordinates(pos);
        return Registry.FindZoneAt(x, z);
    }

    /// <summary>Координати світу в координати карти, де нуль це центр Старого Світу.</summary>
    public (double X, double Z) ToMapCoordinates(double worldX, double worldZ) => (worldX - Center.X, worldZ - Center.Z);

    public (double X, double Z) ToWorldCoordinates(double mapX, double mapZ) => (mapX + Center.X, mapZ + Center.Z);

    public (double X, double Z) ToMapCoordinates(EntityPos pos) => ToMapCoordinates(pos.X, pos.Z);

    private void LoadWorld()
    {
        ISaveGame save = api.WorldManager.SaveGame;
        string? choice = save.GetData<string?>(SizeKey);
        if (choice is null)
        {
            // Старі збереження лишаються зі своєю землею, навіть якщо хтось допише налаштування в їхній конфіг.
            choice = save.IsNew ? save.WorldConfiguration.GetString(SizeAttribute, NoMap) : NoMap;
            save.StoreData(SizeKey, choice);
        }

        if (choice == OldCompactName) choice = nameof(MapSize.Compact);
        if (!Enum.TryParse(choice, ignoreCase: true, out MapSize size) || !Enum.IsDefined(size)) return;

        World = LoadAtlas(api, size);
        Registry = World.CreateRegistry();
        center = save.GetData<MapCenter?>(CenterKey);
        if (center is null)
        {
            // Міста вирізаються чанками карти, тому центр мусить лежати на межі чанків.
            center = new MapCenter { X = MiddleOf(api.WorldManager.MapSizeX), Z = MiddleOf(api.WorldManager.MapSizeZ) };
            save.StoreData(CenterKey, center);
            if (save.IsNew) MoveSpawn(save);
        }

        api.Logger.Notification("[wholdworld] old world map size={0} blocks={1:0} settlements={2} roads={3}",
            size, World.MapBlocks, World.Sites.Count(), World.Realms.Sum(r => r.Settlements.Roads.Roads.Count));
    }

    // Посеред карти може бути глухий ліс, а гра обіцяє початок біля Альтдорфа.
    private void MoveSpawn(ISaveGame save)
    {
        if (World!.Sites.FirstOrDefault(s => s.Id == SpawnCity) is not { } city) return;
        int[] end = (city.Plan.Gates ?? []).Where(g => g.Side == CompassDirection.East).Select(g => g.Road ?? g.At).FirstOrDefault() ?? [city.Plan.Radius, 0];
        (double x, double z) = (city.X + end[0] + 14, city.Z + end[1] + 6);
        (double worldX, double worldZ) = ToWorldCoordinates(x, z);
        int y = api.World.SeaLevel + (int)Math.Round(World.HeightAt(x, z)) + 1;
        save.DefaultSpawn = new PlayerSpawnPos((int)worldX, y, (int)worldZ);
        // Гра вже вирішила тримати завантаженою середину світу. Нове місце спавну просимо самі, інакше перший гравець чекав би на землю.
        (int chunkX, int chunkZ) = ((int)worldX / ChunkSize, (int)worldZ / ChunkSize);
        WhenReady(() => api.WorldManager.LoadChunkColumnPriority(chunkX - 1, chunkZ - 1, chunkX + 1, chunkZ + 1, new ChunkLoadOptions { KeepLoaded = true }));
    }

    // Центр запам'ятовується у збереженні: якщо адміністратор перенесе спавн, провінції залишаться на місці.
    private void ResolveCenter()
    {
        if (center is not null) return;
        ISaveGame save = api.WorldManager.SaveGame;
        center = save.GetData<MapCenter?>(CenterKey);
        if (center is not null) return;

        EntityPos spawn = api.World.DefaultSpawnPosition;
        center = new MapCenter { X = spawn.X, Z = spawn.Z };
        save.StoreData(CenterKey, center);
    }

    private static int MiddleOf(int mapSize) => mapSize / 2 / ChunkSize * ChunkSize;

    [ProtoContract]
    private sealed class MapCenter
    {
        [ProtoMember(1)]
        public double X { get; set; }

        [ProtoMember(2)]
        public double Z { get; set; }
    }
}
