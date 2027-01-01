using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Animations.Systems;
using WarhammerOldWorld.Core.Audio.Client;
using WarhammerOldWorld.Core.Audio.Network;
using WarhammerOldWorld.Core.Audio.Systems;
using WarhammerOldWorld.Core.Commands;
using WarhammerOldWorld.Core.Diagnostics;
using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Items;
using WarhammerOldWorld.Core.Network;
using WarhammerOldWorld.Core.OldWorldMap.Systems;
using WarhammerOldWorld.Core.Settlements.Systems;
using WarhammerOldWorld.Core.Simulation.Blocks;
using WarhammerOldWorld.Core.Simulation.Client;
using WarhammerOldWorld.Core.Simulation.Network;
using WarhammerOldWorld.Core.Simulation.Systems;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core;

/// <summary>
/// Точка входу ядра. Модулі фракцій отримують її через
/// <c>api.ModLoader.GetModSystem&lt;WarhammerCoreModSystem&gt;()</c> і реєструють свій вміст у методі Start.
/// </summary>
public sealed class WarhammerCoreModSystem : ModSystem
{
    /// <summary>Реєстр фракцій цієї сторони (клієнт і сервер мають окремі екземпляри).</summary>
    public FactionRegistry Factions { get; } = new();

    /// <summary>Макро-карта. Лише на сервері.</summary>
    public OldWorldMapSystem? Map { get; private set; }

    /// <summary>Порча. Лише на сервері.</summary>
    public CorruptionSystem? Corruption { get; private set; }

    /// <summary>Репутація. Лише на сервері.</summary>
    public ReputationSystem? Reputation { get; private set; }

    /// <summary>Стратегічний шар: каравани, події, Хроніка. Лише на сервері.</summary>
    public StrategicSystem? Strategy { get; private set; }

    /// <summary>Музика й звуки місцевості. Лише на сервері.</summary>
    public SoundscapeSystem? Soundscape { get; private set; }

    /// <summary>Режисер музики. Лише на клієнті.</summary>
    public WarhammerAudioDirector? Audio { get; private set; }

    /// <summary>Карта на K. Лише на клієнті.</summary>
    public StrategicMapClient? StrategicMap { get; private set; }

    /// <summary>Налаштування сервера. Лише на сервері.</summary>
    public WarhammerCoreConfig Config { get; private set; } = new();

    /// <summary>Перевірки модулів для /wh_selftest. Модуль додає їх у StartServerSide.</summary>
    public List<(string Name, Func<(bool Ok, string Detail)> Check)> SelfTests { get; } = [];

    /// <summary>Стан, отриманий від сервера. Лише на клієнті.</summary>
    public ClientSync? Client { get; private set; }

    // Раніше за стандартні 0.1, щоб ядро було готове до Start модулів фракцій.
    public override double ExecuteOrder() => 0.05;

    public override void Start(ICoreAPI api)
    {
        api.RegisterItemClass(nameof(ItemStateWeapon), typeof(ItemStateWeapon));
        api.RegisterBlockClass(nameof(BlockWaySign), typeof(BlockWaySign));
        api.RegisterBlockClass(nameof(BlockPortcullis), typeof(BlockPortcullis));
        api.RegisterBlockEntityClass(nameof(BEPortcullis), typeof(BEPortcullis));
        api.RegisterBlockEntityClass(nameof(BEAnimatedDecor), typeof(BEAnimatedDecor));
        api.RegisterBlockClass(nameof(BlockPamphletBoard), typeof(BlockPamphletBoard));
        api.Network.RegisterChannel(StrategicChannel.Name)
            .RegisterMessageType<MapRequestPacket>()
            .RegisterMessageType<WaypointPacket>()
            .RegisterMessageType<MapAtlasPacket>()
            .RegisterMessageType<MapStatePacket>()
            .RegisterMessageType<PamphletPacket>();
        api.Network.RegisterChannel(AudioChannel.Name)
            .RegisterMessageType<SoundscapePacket>()
            .RegisterMessageType<CannonShotPacket>();
        api.Network.RegisterChannel(WarhammerChannel.Name)
            .RegisterMessageType<CorruptionTierPacket>()
            .RegisterMessageType<ReputationPacket>();
    }

    public override void StartServerSide(ICoreServerAPI api)
    {
        Config = LoadConfig(api);

        Map = new OldWorldMapSystem(api, new OldWorldProvinceRegistry(Config.WorldScale));
        Corruption = new CorruptionSystem(api, Map, new CorruptionCalculator(Config.Corruption));
        Reputation = new ReputationSystem();
        _ = new ServerSync(api, Corruption, Reputation);

        OldWorldWorldgen.Start(api, Map);
        Strategy = new StrategicSystem(api, Map);
        Soundscape = new SoundscapeSystem(api, Map, Strategy);
        SelfTests.AddRange(new AtlasSelfTest(api, Map).Checks);
        SelfTests.AddRange(new StrategicSelfTest(api, Map, Strategy).Checks);
        SelfTests.Add(("soundscape", () => AudioSelfTest.Check(api, Map, Soundscape.Config)));

        var selfTest = new SelfTest(api, Mod.Logger, Map, Factions, Config, SelfTests);
        new AtlasCommands(api, Map, new SettlementSpawner(api, Map)).Register();
        new StrategicCommands(Map, Strategy).Register(api);
        new WarhammerCommands(Map, Corruption, Reputation, Factions, selfTest).Register(api);
    }

    public override void StartClientSide(ICoreClientAPI api)
    {
        Client = new ClientSync(api, Factions);
        StrategicMap = new StrategicMapClient(api);
        Audio = new WarhammerAudioDirector(api);
    }

    private WarhammerCoreConfig LoadConfig(ICoreServerAPI api)
    {
        try
        {
            var config = api.LoadModConfig<WarhammerCoreConfig>(WarhammerCoreConfig.FileName);
            if (config is not null) return config;
        }
        catch (Exception e)
        {
            // Зіпсований файл не перезаписуємо, щоб адміністратор міг його виправити.
            Mod.Logger.Error("Cannot read {0}, using defaults: {1}", WarhammerCoreConfig.FileName, e.Message);
            return new WarhammerCoreConfig();
        }

        var defaults = new WarhammerCoreConfig();
        api.StoreModConfig(defaults, WarhammerCoreConfig.FileName);
        return defaults;
    }
}
