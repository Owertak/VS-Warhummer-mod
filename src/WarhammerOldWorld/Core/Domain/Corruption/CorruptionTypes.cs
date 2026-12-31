namespace WarhammerOldWorld.Core.Domain.Corruption;

public enum CorruptionType
{
    None,
    Chaos,
    Vampiric,
    Warp
}

public enum CorruptionTier
{
    /// <summary>0%.</summary>
    Pure,

    /// <summary>До 25%: легкі дебафи, спадає сама в чистих землях.</summary>
    Shadow,

    /// <summary>26–65%: підозра NPC, спадає лише від трав або відпочинку у святилищі.</summary>
    Taint,

    /// <summary>66–100%: мутації та ворожість варти, знімається лише ритуалом або алхімією.</summary>
    Damnation
}

public enum CleanseMethod
{
    Herbs,
    SanctuaryRest,
    SigmarRitual,
    MasterAlchemy
}

public sealed record CorruptionSettings
{
    /// <summary>Спад рівня «Тінь» у чистій зоні, відсоткових пунктів за реальну хвилину.</summary>
    public float ShadowDecayPerMinute { get; init; } = 1f;
}

/// <summary>Вплив середовища на гравця за проміжок часу.</summary>
/// <param name="RatePerMinute">Приріст за реальну хвилину без опору.</param>
/// <param name="Resistance">Опір гравця від 0 до 1.</param>
public readonly record struct CorruptionExposure(
    CorruptionType Type, float RatePerMinute, bool IsCleanZone, float Resistance, float ElapsedSeconds)
{
    /// <summary>
    /// Додає проклятий предмет, який гравець носить із собою. Він діє й на чистій землі,
    /// тому легка Порча поряд із ним не спадає. Тип задає сильніше джерело.
    /// </summary>
    public CorruptionExposure WithCarriedSource(CorruptionType type, float ratePerMinute)
    {
        if (ratePerMinute <= 0) return this;
        float zoneRate = IsCleanZone ? 0 : Math.Max(0, RatePerMinute);
        return this with
        {
            IsCleanZone = false,
            RatePerMinute = zoneRate + ratePerMinute,
            Type = zoneRate > ratePerMinute ? Type : type
        };
    }
}

/// <summary>Порча гравця. Значення завжди в межах 0–100, а чистий стан не має типу.</summary>
public readonly record struct CorruptionState
{
    public static readonly CorruptionState Clean = default;

    public CorruptionState(float value, CorruptionType type)
    {
        Value = float.IsNaN(value) ? 0 : Math.Clamp(value, 0, CorruptionCalculator.MaxValue);
        Type = Value > 0 ? type : CorruptionType.None;
    }

    public float Value { get; }

    public CorruptionType Type { get; }

    public CorruptionTier Tier => CorruptionCalculator.GetTier(Value);
}
