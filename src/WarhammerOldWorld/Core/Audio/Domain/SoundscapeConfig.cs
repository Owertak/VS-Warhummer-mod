using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Core.Audio.Domain;

/// <summary>Настрій музики. Порядок важить: більше число перебиває менше.</summary>
public enum MusicState
{
    FieldAndVillage,
    FactionCapital,
    DungeonAndCorruption,
    Skirmish,
    EpicBattleAndSiege,
    BossPhase1,
    BossPhase2
}

/// <summary>Що звучить довкола гравця.</summary>
public enum SoundKind
{
    // Мають точку у світі.
    Market,
    Forge,
    Harbour,
    Tavern,
    Bells,
    Patrol,
    Chant,
    Village,
    Mill,
    Warp,
    Spirits,

    // Звучать звідусіль, залежать від краю й погоди.
    Blizzard,
    Swamp,
    NightField,
    Wolves,
    Gloom
}

/// <param name="Crossfade">Секунд, за які нова тема змінює стару.</param>
/// <param name="Hold">Скільки секунд настрій тримається, коли причина зникла: бій не обривається між двома ударами.</param>
/// <param name="PauseMin">Найкоротша тиша між мелодіями. У тиші може заграти музика самої гри.</param>
/// <param name="Themes">Мелодії за стилем держави. "default" підхоплює решту.</param>
public sealed record MusicStateProfile(
    MusicState State, double Crossfade, double Hold, double PauseMin, double PauseMax, double Volume, IReadOnlyDictionary<string, IReadOnlyList<string>> Themes)
{
    public const string DefaultTheme = "default";

    public IReadOnlyList<string> TracksOf(string culture)
        => Themes.TryGetValue(culture, out IReadOnlyList<string>? own) && own.Count > 0 ? own : Themes.GetValueOrDefault(DefaultTheme) ?? [];
}

/// <summary>Безперервний шум. Гучний від From до To, решту доби мовчить.</summary>
/// <param name="Range">Скільки блоків його чутно. Нуль: звучить звідусіль.</param>
public sealed record SoundLoop(SoundKind Kind, string File, double Volume, double Range, double From = 0, double To = 24);

/// <summary>Поодинокий звук: дзвін о певній годині або виття серед ночі.</summary>
/// <param name="Hours">Години, коли звучить. Порожньо: випадково між From і To.</param>
/// <param name="EverySeconds">Середня пауза випадкових звуків.</param>
public sealed record SoundCall(
    SoundKind Kind, IReadOnlyList<string> Files, double Volume, double Range, IReadOnlyList<int> Hours, double From = 0, double To = 24, double EverySeconds = 0);

/// <summary>Вміст assets/wholdworld/music/soundscapes.json. Імпортер приватної музики переписує лише поле themes.</summary>
/// <param name="Signals">Сигнали наказів F1–F4 за стилем держави.</param>
public sealed record SoundscapeConfig(
    int Version, IReadOnlyList<MusicStateProfile> States, IReadOnlyList<SoundLoop> Loops, IReadOnlyList<SoundCall> Calls, IReadOnlyDictionary<string, IReadOnlyList<string>> Signals)
{
    public const string FileName = "music/soundscapes.json";

    /// <summary>Наказів стільки ж, скільки клавіш: стояти, вперед, стріляти, назад.</summary>
    public const int Orders = 4;

    public static SoundscapeConfig Parse(ReadOnlySpan<byte> json) => GameData.ParseObject<SoundscapeConfig>(json);

    public MusicStateProfile Of(MusicState state) => States.First(s => s.State == state);

    /// <summary>Усі файли, на які посилається таблиця, без розширення.</summary>
    public IEnumerable<string> Files => States.SelectMany(s => s.Themes.Values).SelectMany(t => t).Concat(Loops.Select(l => l.File)).Concat(Calls.SelectMany(c => c.Files)).Concat(Signals.Values.SelectMany(s => s));

    /// <param name="order">1..4.</param>
    public string? Signal(string culture, int order)
    {
        if (order is < 1 or > Orders) return null;
        IReadOnlyList<string>? own = Signals.GetValueOrDefault(culture) ?? Signals.GetValueOrDefault(MusicStateProfile.DefaultTheme);
        return own is not null && own.Count >= order ? own[order - 1] : null;
    }
}
