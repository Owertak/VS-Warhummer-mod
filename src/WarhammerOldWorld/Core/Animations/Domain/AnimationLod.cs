namespace WarhammerOldWorld.Core.Animations.Domain;

public enum AnimationDetail
{
    Full,
    Reduced,
    Paused
}

/// <summary>Як докладно рухати модель залежно від відстані до гравця.</summary>
public static class AnimationLod
{
    public const double FullRange = 56;
    public const double ReducedRange = 110;

    /// <summary>Смуга навколо межі, де рівень не змінюється: інакше гравець на самій межі бачив би смикання.</summary>
    public const double Hysteresis = 3;

    /// <summary>Крок зниженої частоти. 15 кадрів на секунду здалеку не відрізнити від повної плавності.</summary>
    public const float ReducedStep = 1f / 15f;

    public static AnimationDetail For(double distance)
        => distance <= FullRange ? AnimationDetail.Full : distance <= ReducedRange ? AnimationDetail.Reduced : AnimationDetail.Paused;

    public static AnimationDetail Next(AnimationDetail current, double distance)
    {
        AnimationDetail target = For(distance);
        if (target == current) return current;
        double border = target > current ? distance - Hysteresis : distance + Hysteresis;
        // Межу перетнуто впевнено, коли й зсунута на смугу відстань веде в той самий бік.
        AnimationDetail confirmed = For(border);
        return target > current ? (confirmed > current ? confirmed : current) : confirmed < current ? confirmed : current;
    }
}

/// <summary>Годинник однієї моделі: перетворює кадри гри на кроки анімації потрібної частоти.</summary>
public sealed class AnimationClock
{
    /// <summary>Довга пауза гри не повинна прокрутити модель уперед ривком.</summary>
    private const float MaxStep = 0.25f;

    private float pending;
    private bool started;

    public AnimationDetail Detail { get; private set; } = AnimationDetail.Paused;

    /// <returns>На скільки секунд просунути анімацію. Нуль: у цьому кадрі нічого не рахувати.</returns>
    public float Advance(float seconds, double distance)
    {
        if (!started)
        {
            // Перша поза потрібна завжди, навіть далекій моделі: без неї матриці порожні.
            started = true;
            Detail = AnimationLod.For(distance);
            return AnimationLod.ReducedStep;
        }

        Detail = AnimationLod.Next(Detail, distance);
        if (Detail == AnimationDetail.Paused)
        {
            pending = 0;
            return 0;
        }

        pending = Math.Min(pending + Math.Max(0, seconds), MaxStep);
        if (Detail == AnimationDetail.Reduced && pending < AnimationLod.ReducedStep) return 0;
        float step = pending;
        pending = 0;
        return step;
    }
}
