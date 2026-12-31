namespace WarhammerOldWorld.Factions.Empire.Domain;

/// <param name="Rain">Сила дощу над стрільцем від 0 до 1; під дахом це 0.</param>
public readonly record struct FiringConditions(float Rain, bool Submerged);

/// <summary>Осічки кремінного замка.</summary>
public static class BlackpowderMisfireCalculator
{
    /// <summary>Від цієї сили дощу полиця промокає так само, як у зливу.</summary>
    public const float SoakingRain = 0.1f;

    public static float GetChance(FirearmSpec spec, FiringConditions conditions)
    {
        if (spec.Mechanism == WeaponMechanism.Crossbow) return 0;
        if (conditions.Submerged) return 1;
        float wetness = Math.Clamp(conditions.Rain / SoakingRain, 0, 1);
        return spec.DryMisfireChance + (spec.RainMisfireChance - spec.DryMisfireChance) * wetness;
    }

    /// <param name="roll">Випадкове число від 0 до 1.</param>
    public static bool Misfires(FirearmSpec spec, FiringConditions conditions, double roll) => roll < GetChance(spec, conditions);
}

public static class BlackpowderAccuracy
{
    /// <summary>Найбільше відхилення пострілу в радіанах.</summary>
    public static float GetSpread(FirearmSpec spec, float aimedSeconds, bool moving)
    {
        float aim = Math.Clamp(aimedSeconds / spec.AimSeconds, 0, 1);
        return spec.HipSpread + (spec.Spread - spec.HipSpread) * aim + (moving ? spec.MovingSpread : 0);
    }
}
