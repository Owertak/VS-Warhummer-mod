namespace WarhammerOldWorld.Core.Audio.Domain;

/// <summary>Усе, за чим режисер обирає настрій.</summary>
/// <param name="Culture">Стиль держави, на чиїй землі стоїть гравець.</param>
/// <param name="InCity">У межах міста, а не села.</param>
/// <param name="Corruption">Порча місця, відсотків за хвилину.</param>
/// <param name="Underground">Під землею або в особливому місці темних сил.</param>
/// <param name="Fighting">Щойно обмінялися ударами.</param>
/// <param name="Siege">Довкола велика битва чи облога.</param>
/// <param name="BossPhase">0 боса немає, 1 перша фаза, 2 друга.</param>
public readonly record struct MusicContext(string Culture, bool InCity, double Corruption, bool Underground, bool Fighting, bool Siege, int BossPhase);

/// <param name="Track">Мелодія або null: замовкнути.</param>
/// <param name="Fade">Секунд переходу.</param>
public sealed record MusicCommand(MusicState State, string? Track, double Fade, double Volume);

/// <summary>
/// Машина музичних станів. Небезпека перемикає одразу, спокій повертається лише після витримки, тож бій не блимає.
/// Про рушій не знає: отримує час і обставини, повертає наказ, що грати.
/// </summary>
public sealed class AdaptiveMusicDirector(SoundscapeConfig config, int seed = 1)
{
    /// <summary>Від цієї Порчі музика темніє: це вже глибока Норска чи околиця Мордгайма.</summary>
    public const double DarkCorruption = 0.45;

    /// <summary>Гравець, що біжить краєм міста, не повинен смикати тему туди й сюди.</summary>
    private const double CultureHold = 4;

    private readonly Random random = new(seed);
    private readonly Dictionary<string, string> lastOf = [];
    private double calmSince = double.NaN, strangeSince = double.NaN, silentUntil;
    private bool started;

    public MusicState State { get; private set; } = MusicState.FieldAndVillage;

    public string Culture { get; private set; } = MusicStateProfile.DefaultTheme;

    /// <summary>Мелодія, що грає зараз, або null у паузі.</summary>
    public string? Track { get; private set; }

    public static MusicState Wanted(MusicContext context) => context switch
    {
        { BossPhase: >= 2 } => MusicState.BossPhase2,
        { BossPhase: 1 } => MusicState.BossPhase1,
        { Siege: true } => MusicState.EpicBattleAndSiege,
        { Fighting: true } => MusicState.Skirmish,
        { Underground: true } or { Corruption: >= DarkCorruption } => MusicState.DungeonAndCorruption,
        { InCity: true } => MusicState.FactionCapital,
        _ => MusicState.FieldAndVillage
    };

    /// <param name="now">Секунди, що лише зростають.</param>
    /// <returns>null, якщо нічого не міняти.</returns>
    public MusicCommand? Update(MusicContext context, double now)
    {
        MusicState wanted = Wanted(context);
        if (!started)
        {
            started = true;
            (State, Culture) = (wanted, context.Culture);
            return Play(now);
        }

        if (wanted > State)
        {
            calmSince = double.NaN;
            return Switch(wanted, context.Culture, now);
        }

        if (wanted < State)
        {
            if (double.IsNaN(calmSince)) calmSince = now;
            if (now - calmSince < config.Of(State).Hold) return null;
            calmSince = double.NaN;
            return Switch(wanted, context.Culture, now);
        }

        calmSince = double.NaN;
        if (context.Culture != Culture)
        {
            if (double.IsNaN(strangeSince)) strangeSince = now;
            if (now - strangeSince >= CultureHold)
            {
                bool sameTheme = config.Of(State).TracksOf(context.Culture).SequenceEqual(config.Of(State).TracksOf(Culture));
                strangeSince = double.NaN;
                Culture = context.Culture;
                // Нова держава зі спільною музикою: мелодію не уриваємо.
                if (!sameTheme) return Play(now);
            }
        }
        else
        {
            strangeSince = double.NaN;
        }

        return Track is null && now >= silentUntil ? Play(now) : null;
    }

    /// <summary>Мелодія догралася до кінця. Далі пауза, довжину якої задає таблиця.</summary>
    public void TrackEnded(double now)
    {
        MusicStateProfile profile = config.Of(State);
        Track = null;
        silentUntil = now + profile.PauseMin + random.NextDouble() * (profile.PauseMax - profile.PauseMin);
    }

    private MusicCommand Switch(MusicState state, string culture, double now)
    {
        (State, Culture, strangeSince) = (state, culture, double.NaN);
        return Play(now);
    }

    private MusicCommand Play(double now)
    {
        MusicStateProfile profile = config.Of(State);
        IReadOnlyList<string> tracks = profile.TracksOf(Culture);
        Track = Choose(tracks);
        // Порожній список: цей настрій віддано музиці самої гри, питаємо знову лише згодом.
        if (Track is null) silentUntil = now + 30;
        return new MusicCommand(State, Track, profile.Crossfade, profile.Volume);
    }

    private string? Choose(IReadOnlyList<string> tracks)
    {
        if (tracks.Count == 0) return null;
        string list = string.Join('|', tracks);
        // Та сама мелодія двічі поспіль звучить як заїжджена платівка.
        string[] fresh = [.. tracks.Where(t => t != lastOf.GetValueOrDefault(list))];
        string chosen = fresh.Length == 0 ? tracks[0] : fresh[random.Next(fresh.Length)];
        return lastOf[list] = chosen;
    }
}
