using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using WarhammerOldWorld.Core.Audio.Domain;
using WarhammerOldWorld.Core.Audio.Network;
using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Simulation.Systems;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Audio.Systems;

/// <summary>
/// Серверний бік звуку: знає карту, міста й події, тож каже клієнтові, на чиїй він землі та що довкола звучить.
/// Мелодії та гучність обирає клієнт. Бої та боси наступних спринтів повідомляють про себе через SetBattle і SetBoss.
/// </summary>
public sealed class SoundscapeSystem
{
    private const int TickMs = 2000, HearRange = 260, MaxSources = 48;

    /// <summary>Битву чути біля самої облоги, а не по всій провінції.</summary>
    private const double SiegeShare = 0.3;

    private readonly ICoreServerAPI api;
    private readonly OldWorldMapSystem map;
    private readonly StrategicSystem strategy;
    private readonly IServerNetworkChannel channel;
    private readonly Dictionary<string, Listener> listeners = [];
    private readonly Dictionary<string, Task<IReadOnlyList<SoundSource>>> plans = [];

    public SoundscapeSystem(ICoreServerAPI api, OldWorldMapSystem map, StrategicSystem strategy)
    {
        (this.api, this.map, this.strategy) = (api, map, strategy);
        channel = api.Network.GetChannel(AudioChannel.Name);
        // Теку music гра вантажить лише клієнтові, тому сервер бере копію з DLL.
        Config = GameData.LoadObject<SoundscapeConfig>("soundscapes.json");
        api.Event.RegisterGameTickListener(_ => Tick(), TickMs);
        api.Event.PlayerDisconnect += player => listeners.Remove(player.PlayerUID);
        // Після смерті й тим паче після повернення в гру бос уже не женеться за гравцем.
        api.Event.PlayerDeath += (player, _) => Of(player).BossPhase = 0;
    }

    public SoundscapeConfig Config { get; }

    /// <summary>Велика битва довкола гравця: грає епічна тема з хором.</summary>
    public void SetBattle(IServerPlayer player, bool battle) => Of(player).Battle = battle;

    /// <param name="phase">0 бій скінчено, 1 перша фаза, 2 друга.</param>
    public void SetBoss(IServerPlayer player, int phase) => Of(player).BossPhase = Math.Clamp(phase, 0, 2);

    /// <summary>Гарматний постріл чи вибух. Чутно за сотні блоків, далі лише гуркіт.</summary>
    public void CannonShot(Vec3d at, double power)
    {
        var packet = new CannonShotPacket { X = at.X, Y = at.Y, Z = at.Z, Power = power };
        IServerPlayer[] near = [.. api.World.AllOnlinePlayers.OfType<IServerPlayer>().Where(p => p.Entity is not null && !CannonAcoustics.Mix(p.Entity.Pos.DistanceTo(at), power).IsSilent)];
        if (near.Length > 0) channel.SendPacket(packet, near);
    }

    /// <summary>Сигнал наказу F1–F4 голосом держави. Його чують усі довкола.</summary>
    public bool Signal(Vec3d at, string culture, int order)
    {
        if (Config.Signal(culture, order) is not { } file) return false;
        api.World.PlaySoundAt(new AssetLocation("wholdworld", file), at.X, at.Y, at.Z, null, false, 160);
        return true;
    }

    private Listener Of(IServerPlayer player)
    {
        if (!listeners.TryGetValue(player.PlayerUID, out Listener? listener)) listeners[player.PlayerUID] = listener = new Listener();
        return listener;
    }

    private void Tick()
    {
        if (map.World?.Home is not { } realm) return;
        foreach (IServerPlayer player in api.World.AllOnlinePlayers.OfType<IServerPlayer>())
        {
            if (player.Entity is null || player.ConnectionState != EnumClientState.Playing) continue;
            Listener listener = Of(player);
            SoundscapePacket packet = Describe(realm.Settlements, player.Entity.Pos, listener.Battle, listener.BossPhase);
            string print = Print(packet);
            if (print == listener.Sent) continue;
            listener.Sent = print;
            channel.SendPacket(packet, player);
        }
    }

    /// <summary>Що чути в цій точці. null у світі без карти Старого Світу.</summary>
    public SoundscapePacket? DescribeAt(EntityPos pos) => map.World?.Home is { } realm ? Describe(realm.Settlements, pos, false, 0) : null;

    private SoundscapePacket Describe(SettlementEngine engine, EntityPos pos, bool battle, int bossPhase)
    {
        (double x, double z) = map.ToMapCoordinates(pos);
        SettlementSite? here = engine.SiteAt(x, z, 40);
        (double u, double v) = map.Projection.ToMap(x, z);
        double corruption = map.GetCorruptionRateAt(pos);
        return new SoundscapePacket
        {
            Culture = here is { Kind: not SiteKind.Special } ? here.StyleId : engine.Wilderness.LandscapeAt(x, z).StyleId,
            InCity = here?.IsCity == true,
            Settled = here is not null,
            Dark = here?.Kind == SiteKind.Special && corruption > 0.1,
            Corruption = Math.Round(corruption, 1),
            Swamp = Math.Round(engine.Terrain.Rasters.Swamp(u, v), 1),
            Siege = battle || UnderSiege(x, z),
            BossPhase = bossPhase,
            Sources = [.. SourcesNear(engine, x, z)]
        };
    }

    private bool UnderSiege(double x, double z) => strategy.Engine is { } simulation && simulation.State.Events.Any(e =>
    {
        var definition = simulation.DefinitionOf(e);
        double reach = definition.Radius * SiegeShare;
        return definition.Battle && (e.X - x) * (e.X - x) + (e.Z - z) * (e.Z - z) < reach * reach;
    });

    private IEnumerable<SoundSourcePacket> SourcesNear(SettlementEngine engine, double x, double z)
    {
        int corner = HearRange, side = HearRange * 2;
        IEnumerable<SoundSource> all = engine.SitesNear((int)x - corner, (int)z - corner, side).SelectMany(site => PlanOf(engine, site));
        return all.Select(s => (Source: s, Square: (s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z)))
            .Where(s => s.Square < HearRange * HearRange).OrderBy(s => s.Square).Take(MaxSources)
            .Select(s =>
            {
                (double worldX, double worldZ) = map.ToWorldCoordinates(s.Source.X, s.Source.Z);
                return new SoundSourcePacket { Kind = s.Source.Kind, X = worldX, Y = s.Source.Y + TerraGenConfig.seaLevel, Z = worldZ };
            });
    }

    // Розкладка столиці рахується сотні мілісекунд: не на головному потоці. До готовності місто мовчить.
    private IReadOnlyList<SoundSource> PlanOf(SettlementEngine engine, SettlementSite site)
    {
        if (!plans.TryGetValue(site.Id, out Task<IReadOnlyList<SoundSource>>? task))
        {
            plans[site.Id] = task = Task.Run(() => SoundscapeMap.SourcesOf(site, engine.Plan(site).Anchors, (x, z) => Math.Max(0, engine.Terrain.HeightAt(x, z))));
            task.ContinueWith(t => api.Logger.Error("[wholdworld] sounds of {0}: {1}", site.Id, t.Exception!.GetBaseException()), CancellationToken.None, TaskContinuationOptions.OnlyOnFaulted, TaskScheduler.Default);
        }

        return task.IsCompletedSuccessfully ? task.Result : [];
    }

    // Найближче джерело міняється щокроку, тож порядок до відбитка не входить: інакше пакет летів би щоразу.
    private static string Print(SoundscapePacket p) => string.Join('|', p.Culture, p.InCity, p.Settled, p.Dark, p.Corruption, p.Swamp, p.Siege, p.BossPhase,
        string.Join(',', p.Sources.Select(s => $"{s.Kind}{s.X:0}:{s.Z:0}").Order(StringComparer.Ordinal)));

    private sealed class Listener
    {
        public string Sent { get; set; } = "";

        public bool Battle { get; set; }

        public int BossPhase { get; set; }
    }
}
