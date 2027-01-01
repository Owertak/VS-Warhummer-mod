using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Core.Audio.Domain;
using WarhammerOldWorld.Core.Audio.Network;

namespace WarhammerOldWorld.Core.Audio.Client;

/// <summary>
/// Клієнтський бік звуку. Збирає обставини, питає <see cref="AdaptiveMusicDirector"/> і <see cref="LivingSoundscapeEngine"/>,
/// вмикає файли через рушій гри. У світі без карти Старого Світу мовчить, там лишається музика самої гри.
/// </summary>
public sealed class WarhammerAudioDirector
{
    /// <summary>Вище за мелодії гри (вони мають близько 1), щоб ті не перебивали.</summary>
    private const float Priority = 5;

    private const int TickMs = 1000;
    private const double FightSeconds = 8, FightRange = 14, StrikeSeconds = 2.4;
    private const float LoopFade = 2.5f, FallOff = 12;

    private static readonly string[] SignalKeys = ["wholdworld:signal-1", "wholdworld:signal-2", "wholdworld:signal-3", "wholdworld:signal-4"];

    private static readonly IReadOnlyDictionary<MusicState, string> StateKeys = new Dictionary<MusicState, string>
    {
        [MusicState.FieldAndVillage] = "wholdworld:music-state-fieldandvillage",
        [MusicState.FactionCapital] = "wholdworld:music-state-factioncapital",
        [MusicState.DungeonAndCorruption] = "wholdworld:music-state-dungeonandcorruption",
        [MusicState.Skirmish] = "wholdworld:music-state-skirmish",
        [MusicState.EpicBattleAndSiege] = "wholdworld:music-state-epicbattleandsiege",
        [MusicState.BossPhase1] = "wholdworld:music-state-bossphase1",
        [MusicState.BossPhase2] = "wholdworld:music-state-bossphase2"
    };

    private readonly ICoreClientAPI api;
    private readonly SoundscapeConfig config;
    private readonly AdaptiveMusicDirector music;
    private readonly LivingSoundscapeEngine scape;
    private readonly Dictionary<SoundLoop, Playing> loops = [];
    private readonly Dictionary<long, int> hurts = [];
    private SoundscapePacket? place;
    private SoundSource[] sources = [];
    private WarhammerTrack? track;
    private double foughtAt = double.NegativeInfinity;
    private MusicState? forced;

    public WarhammerAudioDirector(ICoreClientAPI api)
    {
        this.api = api;
        config = SoundscapeConfig.Parse(api.Assets.Get(new AssetLocation("wholdworld", SoundscapeConfig.FileName)).Data);
        int seed = Environment.TickCount;
        (music, scape) = (new AdaptiveMusicDirector(config, seed), new LivingSoundscapeEngine(config, seed));
        api.Network.GetChannel(AudioChannel.Name).SetMessageHandler<SoundscapePacket>(OnPlace).SetMessageHandler<CannonShotPacket>(OnShot);
        api.Event.RegisterGameTickListener(_ => Tick(), TickMs);
        api.Event.LeaveWorld += Silence;
        RegisterCommands();
    }

    private double Now => api.InWorldEllapsedMilliseconds / 1000.0;

    private void OnPlace(SoundscapePacket packet)
    {
        place = packet;
        sources = [.. packet.Sources.Select(s => new SoundSource(s.Kind, s.X, s.Y, s.Z))];
    }

    private void Tick()
    {
        if (place is null || api.World.Player?.Entity is not { } player || api.IsGamePaused) return;
        BlockPos pos = player.Pos.AsBlockPos;
        double skylight = api.World.BlockAccessor.GetLightLevel(pos, EnumLightLevelType.OnlySunLight) / (double)Math.Max(1, api.World.SunBrightness);
        double depth = api.World.BlockAccessor.GetRainMapHeightAt(pos) - player.Pos.Y;
        WatchFights(player);
        PlayMusic(Surroundings.IsUnderground(depth, skylight));

        ClimateCondition? climate = api.World.BlockAccessor.GetClimateAt(pos, EnumGetClimateMode.NowValues);
        Surroundings around = Surroundings.Of(place.Culture, climate?.Temperature ?? 10, place.Swamp, place.Corruption, place.Settled, skylight);
        (double, double, double) ear = (player.Pos.X, player.Pos.Y, player.Pos.Z);
        double hour = api.World.Calendar.HourOfDay / api.World.Calendar.HoursPerDay * 24;
        PlayLoops(scape.Loops(sources, ear, hour, around));
        foreach (ActiveCall call in scape.Calls(sources, ear, hour, TickMs / 1000.0, around)) Ring(call);
    }

    private void PlayMusic(bool underground)
    {
        if (track is not null && music.Track is not null && (track.Ended || api.CurrentMusicTrack != track))
        {
            track = null;
            music.TrackEnded(Now);
        }

        var context = forced is { } state
            ? Example(state, place!.Culture)
            : new MusicContext(place!.Culture, place.InCity, place.Corruption, underground || place.Dark, Now - foughtAt < FightSeconds, place.Siege, place.BossPhase);
        if (music.Update(context, Now) is { } command) Play(command);
    }

    private void Play(MusicCommand command)
    {
        float fade = (float)command.Fade;
        if (track is not null) track.FadeSeconds = fade;
        if (command.Track is null)
        {
            track?.FadeOut(fade);
            track = null;
            return;
        }

        var next = new WarhammerTrack { Location = new AssetLocation("wholdworld", command.Track), Priority = Priority, FadeSeconds = fade };
        track = next;
        api.StartTrack(next, EnumSoundType.Music, sound =>
        {
            // null: файл зник. Мелодію вже могли змінити, поки ця вантажилась.
            if (sound is null || track != next) return;
            sound.SetVolume(0);
            sound.Start();
            sound.FadeTo(command.Volume, fade, null);
        });
    }

    /// <summary>Бій це коли кривдять гравця або хтось поруч із ним дістав удару.</summary>
    private void WatchFights(EntityPlayer player)
    {
        Entity[] near = api.World.GetEntitiesAround(player.Pos.XYZ, (float)FightRange, 8, e => e is EntityAgent);
        foreach (Entity entity in near)
        {
            int count = entity.WatchedAttributes.GetInt("onHurtCounter");
            // Падіння з драбини чи голод теж «удар», тому поруч має бути ще хтось.
            if (hurts.TryGetValue(entity.EntityId, out int before) && before != count && near.Length > 1) foughtAt = Now;
            hurts[entity.EntityId] = count;
        }

        if (hurts.Count > 256) hurts.Clear();
    }

    private void PlayLoops(IReadOnlyList<ActiveLoop> wanted)
    {
        foreach ((SoundLoop loop, Playing playing) in loops.Where(l => wanted.All(w => w.Loop != l.Key)).ToArray())
        {
            playing.Sound.FadeOutAndStop(LoopFade);
            loops.Remove(loop);
        }

        foreach (ActiveLoop active in wanted)
        {
            if (loops.TryGetValue(active.Loop, out Playing? playing) && playing.Source == active.Source)
            {
                if (Math.Abs(playing.Volume - active.Volume) < 0.03) continue;
                playing.Sound.FadeTo(active.Volume, LoopFade, null);
                playing.Volume = active.Volume;
                continue;
            }

            playing?.Sound.FadeOutAndStop(LoopFade);
            loops.Remove(active.Loop);
            if (Load(active.Loop.File, active.Source, (float)active.Loop.Range, EnumSoundType.Ambient, true) is not { } sound) continue;
            sound.SetVolume(0);
            sound.Start();
            sound.FadeTo(active.Volume, LoopFade, null);
            loops[active.Loop] = new Playing(sound, active.Source) { Volume = active.Volume };
        }
    }

    private void Ring(ActiveCall call)
    {
        for (int i = 0; i < call.Repeat; i++) Later(i * StrikeSeconds, () => Once(call.File, call.Source, call.Call.Volume, call.Call.Range));
    }

    private void Once(string file, SoundSource? source, double volume, double range, double lowPass = 1)
    {
        if (Load(file, source, (float)range, EnumSoundType.Ambient, false) is not { } sound) return;
        sound.SetVolume((float)volume);
        if (lowPass < 1) sound.SetLowPassfiltering((float)lowPass);
        sound.Start();
    }

    private ILoadedSound? Load(string file, SoundSource? source, float range, EnumSoundType type, bool loop) => api.World.LoadSound(new SoundParams
    {
        Location = new AssetLocation("wholdworld", file + ".ogg"),
        Position = source is { } at ? new Vec3f((float)at.X, (float)at.Y, (float)at.Z) : null,
        RelativePosition = source is null,
        ShouldLoop = loop,
        DisposeOnFinish = true,
        // У рушії звук стихає до сотої частки на відстані ReferenceDistance × Range, тож добуток і є нашою межею чутності.
        Range = range > 0 ? FallOff : 32,
        ReferenceDistance = range > 0 ? range / FallOff : 3,
        SoundType = type
    });

    private void OnShot(CannonShotPacket shot)
    {
        if (api.World.Player?.Entity is not { } player) return;
        CannonMix mix = CannonAcoustics.Mix(player.Pos.DistanceTo(new Vec3d(shot.X, shot.Y, shot.Z)), shot.Power);
        if (mix.IsSilent) return;
        // Гучність уже враховує відстань, тож звук лине «у вухах», а напрям видно за спалахом.
        Later(mix.Delay, () =>
        {
            if (mix.Crack > 0.02) Once("sounds/cannon_near", null, mix.Crack, 0);
            if (mix.Rumble > 0.02) Once("sounds/cannon_far", null, mix.Rumble, 0, mix.LowPass);
        });
    }

    private void Later(double seconds, Action action)
    {
        if (seconds <= 0) action();
        else api.Event.RegisterCallback(_ => action(), (int)(seconds * 1000));
    }

    private void Silence()
    {
        foreach (Playing playing in loops.Values) playing.Sound.Dispose();
        loops.Clear();
        track?.Stop();
        track = null;
    }

    private void RegisterCommands()
    {
        string[] states = [.. Enum.GetNames<MusicState>().Select(n => n.ToLowerInvariant())];
        api.ChatCommands.Create("wh_music").WithDescription(Lang.Get("wholdworld:command-music"))
            .WithArgs(api.ChatCommands.Parsers.OptionalWordRange("state", [.. states, "auto"]))
            .HandleWith(args =>
            {
                if (args[0] is string name) forced = name == "auto" ? null : Enum.Parse<MusicState>(name, true);
                string playing = music.Track ?? Lang.Get("wholdworld:music-silence");
                return TextCommandResult.Success(Lang.Get("wholdworld:music-now", Lang.Get(StateKeys[forced ?? music.State]), playing));
            });
        api.ChatCommands.Create("wh_signal").WithDescription(Lang.Get("wholdworld:command-signal"))
            .WithArgs(api.ChatCommands.Parsers.IntRange("order", 1, SoundscapeConfig.Orders), api.ChatCommands.Parsers.OptionalWordRange("culture", [.. config.Signals.Keys]))
            .HandleWith(args =>
            {
                int order = (int)args[0];
                if (config.Signal(args[1] as string ?? place?.Culture ?? MusicStateProfile.DefaultTheme, order) is not { } file) return TextCommandResult.Error(Lang.Get("wholdworld:music-silence"));
                Once(file, null, 1, 0);
                return TextCommandResult.Success(Lang.Get(SignalKeys[order - 1]));
            });
    }

    /// <summary>Обставини, за яких режисер сам обрав би цей настрій: команда показує справжню поведінку.</summary>
    private static MusicContext Example(MusicState state, string culture) => new(
        culture, state == MusicState.FactionCapital, 0, state == MusicState.DungeonAndCorruption, state == MusicState.Skirmish, state == MusicState.EpicBattleAndSiege,
        state switch { MusicState.BossPhase1 => 1, MusicState.BossPhase2 => 2, _ => 0 });

    private sealed class Playing(ILoadedSound sound, SoundSource? source)
    {
        public ILoadedSound Sound { get; } = sound;

        public SoundSource? Source { get; } = source;

        public double Volume { get; set; }
    }
}
