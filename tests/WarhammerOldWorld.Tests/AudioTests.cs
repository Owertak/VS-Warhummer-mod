using WarhammerOldWorld.Core.Audio.Domain;
using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.Settlements.Domain;
using Xunit;

namespace WarhammerOldWorld.Tests;

public sealed class AudioTests
{
    private const string Empire = "empire_reikland";
    private static readonly SoundscapeConfig Config = GameData.LoadObject<SoundscapeConfig>("soundscapes.json");
    private static readonly MusicContext Calm = new(Empire, false, 0, false, false, false, 0);
    private static readonly Surroundings Open = new(0, 0, 0, 1, 1);

    private static string[] Styles => [.. OldWorld.World.Home.Settlements.Sites.Select(s => s.StyleId).Distinct()];

    private static AdaptiveMusicDirector Started(MusicContext? context = null)
    {
        var director = new AdaptiveMusicDirector(Config, 3);
        director.Update(context ?? Calm, 0);
        return director;
    }

    // ---------- таблиця ----------

    [Fact]
    public void Every_state_has_a_profile_with_a_default_theme()
        => Assert.All(Enum.GetValues<MusicState>(), s => Assert.NotEmpty(Config.Of(s).TracksOf("nobody")));

    [Fact]
    public void Every_change_is_a_smooth_crossfade_of_three_to_six_seconds() => Assert.All(Config.States, s => Assert.InRange(s.Crossfade, 3, 6));

    [Fact]
    public void Every_nation_has_its_own_capital_theme()
    {
        string[] cultures = Styles;
        Assert.True(cultures.Length >= 15);
        Assert.Equal(cultures.Length, cultures.Select(c => Config.Of(MusicState.FactionCapital).TracksOf(c)[0]).Distinct().Count());
    }

    [Fact]
    public void Every_nation_gives_four_different_order_signals_in_its_own_voice()
    {
        string?[] files = [.. Styles.SelectMany(c => Enumerable.Range(1, 4).Select(o => Config.Signal(c, o)))];
        Assert.All(files, Assert.NotNull);
        Assert.Equal(files.Length, files.Distinct().Count());
    }

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void There_is_no_order_outside_f1_to_f4(int order) => Assert.Null(Config.Signal(Empire, order));

    // ---------- режисер музики ----------

    public static TheoryData<MusicContext, MusicState> Moods => new()
    {
        { Calm, MusicState.FieldAndVillage },
        { Calm with { InCity = true }, MusicState.FactionCapital },
        { Calm with { InCity = true, Corruption = 1 }, MusicState.DungeonAndCorruption },
        { Calm with { Underground = true }, MusicState.DungeonAndCorruption },
        { Calm with { Underground = true, Fighting = true }, MusicState.Skirmish },
        { Calm with { Fighting = true, Siege = true }, MusicState.EpicBattleAndSiege },
        { Calm with { Siege = true, BossPhase = 1 }, MusicState.BossPhase1 },
        { Calm with { BossPhase = 2 }, MusicState.BossPhase2 }
    };

    [Theory]
    [MemberData(nameof(Moods))]
    public void Strongest_circumstance_wins(MusicContext context, MusicState expected) => Assert.Equal(expected, AdaptiveMusicDirector.Wanted(context));

    [Fact]
    public void Danger_changes_the_music_at_once()
    {
        AdaptiveMusicDirector director = Started();
        MusicCommand command = Assert.IsType<MusicCommand>(director.Update(Calm with { Fighting = true }, 1));
        Assert.Equal((MusicState.Skirmish, 3), (command.State, command.Fade));
        Assert.StartsWith("music/wh_skirmish", command.Track);
    }

    [Fact]
    public void Battle_music_outlives_a_short_lull()
    {
        AdaptiveMusicDirector director = Started(Calm with { Fighting = true });
        double hold = Config.Of(MusicState.Skirmish).Hold;
        Assert.Null(director.Update(Calm, 1));
        Assert.Null(director.Update(Calm, hold));
        Assert.Null(director.Update(Calm with { Fighting = true }, hold + 0.5));
        // Лічильник спокою почався заново.
        Assert.Null(director.Update(Calm, hold + 2));
        Assert.Equal(MusicState.Skirmish, director.State);
        Assert.Equal(MusicState.FieldAndVillage, director.Update(Calm, hold * 2 + 3)?.State);
    }

    [Fact]
    public void Second_boss_phase_takes_over_without_waiting()
    {
        AdaptiveMusicDirector director = Started(Calm with { BossPhase = 1 });
        Assert.Equal("music/wh_boss_2", director.Update(Calm with { BossPhase = 2 }, 1)?.Track);
    }

    [Fact]
    public void Crossing_a_border_for_a_moment_does_not_restart_the_theme()
    {
        AdaptiveMusicDirector director = Started(Calm with { InCity = true });
        MusicContext kislev = Calm with { InCity = true, Culture = "kislev" };
        Assert.Null(director.Update(kislev, 1));
        Assert.Null(director.Update(Calm with { InCity = true }, 2));
        Assert.Null(director.Update(kislev, 3));
        Assert.Equal("music/wh_capital_kislev", director.Update(kislev, 8)?.Track);
    }

    [Fact]
    public void Nations_with_common_music_do_not_cut_the_tune()
    {
        AdaptiveMusicDirector director = Started();
        for (int second = 1; second < 20; second++) Assert.Null(director.Update(Calm with { Culture = "empire_nuln" }, second));
        Assert.Equal("empire_nuln", director.Culture);
    }

    [Fact]
    public void Silence_follows_a_finished_tune_and_then_another_one_plays()
    {
        AdaptiveMusicDirector director = Started();
        string? first = director.Track;
        director.TrackEnded(60);
        MusicStateProfile profile = Config.Of(MusicState.FieldAndVillage);
        Assert.Null(director.Track);
        Assert.Null(director.Update(Calm, 60 + profile.PauseMin - 1));
        MusicCommand? next = director.Update(Calm, 61 + profile.PauseMax);
        Assert.NotNull(next?.Track);
        Assert.NotEqual(first, next.Track);
    }

    [Fact]
    public void Same_seed_gives_the_same_evening() => Assert.Equal(Evening(), Evening());

    private static string Evening()
    {
        AdaptiveMusicDirector director = Started();
        List<string?> tracks = [];
        for (int i = 1; i < 30; i++)
        {
            director.TrackEnded(i * 1000);
            tracks.Add(director.Update(Calm, i * 1000 + 500)?.Track);
        }

        return string.Join(',', tracks);
    }

    // ---------- звуки місцевості ----------

    [Theory]
    [InlineData(12, 7, 19, 1)]
    [InlineData(3, 7, 19, 0)]
    [InlineData(0, 20, 5, 1)]
    [InlineData(12, 20, 5, 0)]
    [InlineData(20.5, 20, 5, 0.5)]
    [InlineData(4, 0, 24, 1)]
    public void Hours_rise_and_fade_even_across_midnight(double hour, double from, double to, double expected)
        => Assert.Equal(expected, LivingSoundscapeEngine.HourGain(hour, from, to), 3);

    [Fact]
    public void Market_is_loud_by_day_and_crickets_by_night()
    {
        SoundSource[] square = [new(SoundKind.Market, 20, 0, 0), new(SoundKind.Market, 50, 0, 0)];
        SoundKind[] day = Heard(square, 12), night = Heard(square, 0);
        Assert.Contains(SoundKind.Market, day);
        Assert.DoesNotContain(SoundKind.NightField, day);
        Assert.Contains(SoundKind.NightField, night);
        Assert.DoesNotContain(SoundKind.Market, night);
    }

    [Fact]
    public void Only_the_nearest_source_of_a_kind_sounds()
    {
        SoundSource near = new(SoundKind.Forge, 30, 0, 0);
        ActiveLoop loop = Assert.Single(Engine().Loops([new(SoundKind.Forge, -60, 0, 0), near, new(SoundKind.Market, 900, 0, 0)], default, 12, Open));
        Assert.Equal(near, loop.Source);
    }

    [Fact]
    public void Even_a_noisy_capital_plays_a_few_voices()
    {
        SoundSource[] all = [.. Enum.GetValues<SoundKind>().Select(k => new SoundSource(k, 5, 0, 0))];
        Assert.Equal(LivingSoundscapeEngine.MaxLoops, Engine().Loops(all, default, 18.5, new Surroundings(1, 1, 1, 1, 1)).Count);
    }

    [Fact]
    public void Nothing_of_the_open_sky_is_heard_deep_underground()
        => Assert.Empty(Engine().Loops([], default, 0, new Surroundings(1, 1, 1, 1, 0)));

    [Fact]
    public void Bells_strike_the_hour_once()
    {
        LivingSoundscapeEngine engine = Engine();
        SoundSource[] cathedral = [new(SoundKind.Bells, 50, 0, 0)];
        Assert.DoesNotContain(engine.Calls(cathedral, default, 17.9, 1, Open), c => c.Call.Kind == SoundKind.Bells);
        Assert.Equal(6, Assert.Single(engine.Calls(cathedral, default, 18.01, 1, Open), c => c.Call.Kind == SoundKind.Bells).Repeat);
        Assert.DoesNotContain(engine.Calls(cathedral, default, 18.05, 1, Open), c => c.Call.Kind == SoundKind.Bells);
    }

    [Theory]
    [InlineData(0, 1, true)]
    [InlineData(12, 1, false)]
    [InlineData(0, 0, false)]
    public void Wolves_howl_only_in_the_wild_at_night(double hour, double wild, bool expected)
    {
        LivingSoundscapeEngine engine = Engine();
        Surroundings around = Open with { Wild = wild };
        Assert.Equal(expected, Enumerable.Range(0, 2000).Any(_ => engine.Calls([], default, hour, 1, around).Any(c => c.Call.Kind == SoundKind.Wolves)));
    }

    [Fact]
    public void Norsca_freezes_in_a_blizzard_and_hel_fenn_bubbles()
    {
        Surroundings norsca = Surroundings.Of("norsca_chaos", -18, 0, 0.3, false, 1), fen = Surroundings.Of("sylvania_von_carstein", 8, 0.6, 0.4, false, 1);
        Assert.Contains(SoundKind.Blizzard, Heard([], 12, norsca));
        Assert.DoesNotContain(SoundKind.Swamp, Heard([], 12, norsca));
        SoundKind[] marsh = Heard([], 12, fen);
        Assert.Contains(SoundKind.Swamp, marsh);
        Assert.Contains(SoundKind.Gloom, marsh);
    }

    [Theory]
    [InlineData(4, 0, false)]
    [InlineData(40, 0, true)]
    [InlineData(40, 0.5, false)]
    public void A_cellar_is_not_yet_a_dungeon(double depth, double skylight, bool expected) => Assert.Equal(expected, Surroundings.IsUnderground(depth, skylight));

    [Theory]
    [InlineData("altdorf", SoundKind.Market, SoundKind.Bells, SoundKind.Patrol, SoundKind.Tavern)]
    [InlineData("nuln", SoundKind.Forge, SoundKind.Market, SoundKind.Patrol, SoundKind.Tavern)]
    [InlineData("marienburg", SoundKind.Harbour, SoundKind.Market, SoundKind.Tavern)]
    public void City_quarters_sound_like_what_they_are(string city, params SoundKind[] expected)
    {
        SettlementEngine engine = OldWorld.World.Home.Settlements;
        SettlementSite site = engine.Find(city)!;
        IReadOnlyList<SoundSource> sources = SoundscapeMap.SourcesOf(site, engine.Plan(site).Anchors, (_, _) => 5);
        Assert.All(expected, kind => Assert.Contains(sources, s => s.Kind == kind));
        Assert.All(sources, s => Assert.True(Math.Abs(s.X - site.X) <= site.Plan.Radius + 60 && Math.Abs(s.Z - site.Z) <= site.Plan.Radius + 60, $"{s} outside {city}"));
    }

    // ---------- гармати ----------

    [Fact]
    public void Near_cannon_cracks_and_far_cannon_only_rumbles()
    {
        CannonMix near = CannonAcoustics.Mix(10), far = CannonAcoustics.Mix(300);
        Assert.True(near.Crack > 0.8 && near.Rumble < 0.05);
        Assert.True(far.Crack == 0 && far.Rumble > 0.3 && far.LowPass < near.LowPass);
    }

    [Fact]
    public void Sound_arrives_later_than_the_flash() => Assert.Equal(1, CannonAcoustics.Mix(343).Delay, 3);

    [Fact]
    public void Nothing_is_heard_beyond_the_horizon_but_a_mortar_carries_further()
    {
        Assert.True(CannonAcoustics.Mix(405).IsSilent);
        Assert.False(CannonAcoustics.Mix(405, 1.3).IsSilent);
        Assert.False(CannonAcoustics.Mix(395).IsSilent);
    }

    private static LivingSoundscapeEngine Engine() => new(Config, 5);

    private static SoundKind[] Heard(SoundSource[] sources, double hour, Surroundings? around = null) => [.. Engine().Loops(sources, default, hour, around ?? Open).Select(l => l.Loop.Kind)];
}
