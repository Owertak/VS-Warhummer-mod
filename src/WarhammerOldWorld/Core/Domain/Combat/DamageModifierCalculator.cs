namespace WarhammerOldWorld.Core.Domain.Combat;

public enum WarhammerDamageType
{
    Physical,
    Silver,
    Fire,
    Warp,
    Runic,
    Unholy,
    Blackpowder
}

[Flags]
public enum CreatureTraits
{
    None = 0,
    Undead = 1,
    Vampire = 2,
    Troll = 4,
    Daemon = 8
}

/// <summary>Матриця шкоди Warhammer: тип атаки проти рис істоти та броні.</summary>
public static class DamageModifierCalculator
{
    private static readonly (WarhammerDamageType Type, CreatureTraits Trait, float Multiplier)[] Matrix =
    [
        (WarhammerDamageType.Silver, CreatureTraits.Vampire, 2f),
        (WarhammerDamageType.Silver, CreatureTraits.Undead, 1.5f),
        (WarhammerDamageType.Fire, CreatureTraits.Troll, 1.75f),
        (WarhammerDamageType.Fire, CreatureTraits.Undead, 1.25f),
        (WarhammerDamageType.Runic, CreatureTraits.Daemon, 1.5f),
        (WarhammerDamageType.Unholy, CreatureTraits.Undead, 0.5f)
    ];

    /// <summary>Множники не перемножуються: діє найсильніший збіг, тому вампір-нежить отримує від срібла x2, а не x3.</summary>
    public static float GetMultiplier(WarhammerDamageType type, CreatureTraits traits)
        => Matrix.Where(m => m.Type == type && traits.HasFlag(m.Trait))
            .Select(m => m.Multiplier)
            .DefaultIfEmpty(1f)
            .MaxBy(m => Math.Abs(m - 1));

    /// <summary>Частка броні, яку атака ігнорує.</summary>
    public static float GetArmorPierce(WarhammerDamageType type) => type == WarhammerDamageType.Blackpowder ? 0.6f : 0f;

    /// <param name="armor">Частка шкоди, яку поглинає броня, від 0 до 1.</param>
    public static float Compute(float damage, WarhammerDamageType type, CreatureTraits traits, float armor)
    {
        float effectiveArmor = Math.Clamp(armor, 0, 1) * (1 - GetArmorPierce(type));
        return Math.Max(0, damage) * GetMultiplier(type, traits) * (1 - effectiveArmor);
    }
}
