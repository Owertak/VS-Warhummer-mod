namespace WarhammerOldWorld.Core.Audio.Domain;

/// <summary>Місце, звідки лине звук. Координати світу.</summary>
public readonly record struct SoundSource(SoundKind Kind, double X, double Y, double Z);

/// <summary>Обставини довкола гравця, кожна 0..1.</summary>
/// <param name="Snow">Заметіль: холод і вітер.</param>
/// <param name="Swamp">Болото.</param>
/// <param name="Gloom">Похмурий край: Сільванія, Мусільйон.</param>
/// <param name="Wild">Глушина, далеко від людей.</param>
/// <param name="Outdoors">0 глибоко під землею чи за товстими стінами.</param>
public readonly record struct Surroundings(double Snow, double Swamp, double Gloom, double Wild, double Outdoors)
{
    private static readonly HashSet<string> Northern = ["norsca_chaos", "kislev"];
    private static readonly HashSet<string> Haunted = ["sylvania_von_carstein", "mousillon"];

    /// <summary>Глибше за стільки блоків без неба над головою вже справжнє підземелля, а не льох.</summary>
    private const double CaveDepth = 12;

    /// <param name="degrees">Температура повітря.</param>
    /// <param name="swamp">Вологість землі з карти, 0..1.</param>
    /// <param name="settled">У поселенні або поруч.</param>
    /// <param name="skylight">Скільки неба видно, 0..1.</param>
    public static Surroundings Of(string culture, double degrees, double swamp, double corruption, bool settled, double skylight)
    {
        double cold = Math.Clamp((-2 - degrees) / 12, 0, 1);
        double gloom = Math.Max(Haunted.Contains(culture) ? 0.8 : 0, Math.Clamp(corruption / 1.5, 0, 1));
        // Крізь стіну буря глуха, але чутна; у глибині неба нема зовсім.
        return new Surroundings(Northern.Contains(culture) ? cold : cold * 0.4, Math.Clamp((swamp - 0.12) / 0.4, 0, 1), gloom, settled ? 0 : 1, Math.Clamp(skylight, 0, 1));
    }

    public static bool IsUnderground(double depth, double skylight) => depth > CaveDepth && skylight < 0.1;
}

/// <param name="Source">null: звучить звідусіль.</param>
public sealed record ActiveLoop(SoundLoop Loop, SoundSource? Source, double Volume);

public sealed record ActiveCall(SoundCall Call, string File, SoundSource? Source, int Repeat);

/// <summary>
/// Звуковий ландшафт: за годиною, місцем і погодою вирішує, що зараз чутно. Джерело кожного виду звучить лише найближче,
/// тому навіть посеред Альтдорфа грає не більше десятка голосів.
/// </summary>
public sealed class LivingSoundscapeEngine(SoundscapeConfig config, int seed = 1)
{
    public const int MaxLoops = 8;

    /// <summary>Година, за яку ринок розходиться, а цвіркуни прокидаються.</summary>
    private const double Dusk = 1;

    private const double Silence = 0.02;
    private readonly Random random = new(seed);
    private int lastHour = -1;

    /// <summary>Гучність за годиною доби 0..1. Проміжок може переходити через північ.</summary>
    public static double HourGain(double hour, double from, double to)
    {
        if (to - from >= 24) return 1;
        double length = (to - from + 24) % 24, at = (hour - from + 24) % 24;
        if (at > length) return 0;
        return Math.Min(1, Math.Min(at, length - at) / Dusk);
    }

    public IReadOnlyList<ActiveLoop> Loops(IReadOnlyList<SoundSource> sources, (double X, double Y, double Z) ear, double hour, Surroundings around)
    {
        List<ActiveLoop> heard = [];
        foreach (SoundLoop loop in config.Loops)
        {
            double volume = loop.Volume * HourGain(hour, loop.From, loop.To);
            SoundSource? source = null;
            if (loop.Range > 0)
            {
                source = Nearest(sources, loop.Kind, ear, loop.Range);
                if (source is null) continue;
            }
            else
            {
                volume *= Share(loop.Kind, around);
            }

            if (volume >= Silence) heard.Add(new ActiveLoop(loop, source, volume));
        }

        return heard.Count <= MaxLoops ? heard : [.. heard.OrderByDescending(h => h.Volume).Take(MaxLoops)];
    }

    /// <summary>Поодинокі звуки за минулий проміжок часу.</summary>
    /// <param name="seconds">Скільки справжніх секунд минуло.</param>
    public IReadOnlyList<ActiveCall> Calls(IReadOnlyList<SoundSource> sources, (double X, double Y, double Z) ear, double hour, double seconds, Surroundings around)
    {
        int whole = (int)hour % 24;
        bool struck = lastHour >= 0 && whole != lastHour;
        lastHour = whole;
        List<ActiveCall> now = [];
        foreach (SoundCall call in config.Calls)
        {
            SoundSource? source = call.Range > 0 ? Nearest(sources, call.Kind, ear, call.Range) : null;
            if (call.Range > 0 && source is null) continue;
            double share = call.Range > 0 ? 1 : Share(call.Kind, around);
            if (share < Silence) continue;
            if (call.Hours.Count > 0)
            {
                // Дзвін б'є стільки разів, котра година, але не більше дванадцяти.
                if (struck && call.Hours.Contains(whole)) now.Add(new ActiveCall(call, Pick(call.Files), source, whole % 12 == 0 ? 12 : whole % 12));
                continue;
            }

            double chance = seconds / Math.Max(1, call.EverySeconds) * share * HourGain(hour, call.From, call.To);
            if (random.NextDouble() < chance) now.Add(new ActiveCall(call, Pick(call.Files), source, 1));
        }

        return now;
    }

    private static double Share(SoundKind kind, Surroundings around) => around.Outdoors * kind switch
    {
        SoundKind.Blizzard => around.Snow,
        SoundKind.Swamp => around.Swamp,
        SoundKind.Gloom => around.Gloom,
        SoundKind.NightField => (1 - around.Snow) * (1 - around.Swamp * 0.6),
        SoundKind.Wolves => around.Wild,
        _ => 0
    };

    private static SoundSource? Nearest(IReadOnlyList<SoundSource> sources, SoundKind kind, (double X, double Y, double Z) ear, double range)
    {
        SoundSource? best = null;
        double least = range * range;
        foreach (SoundSource source in sources)
        {
            if (source.Kind != kind) continue;
            double dx = source.X - ear.X, dy = source.Y - ear.Y, dz = source.Z - ear.Z, square = dx * dx + dy * dy + dz * dz;
            if (square >= least) continue;
            (best, least) = (source, square);
        }

        return best;
    }

    private string Pick(IReadOnlyList<string> files) => files[random.Next(files.Count)];
}
