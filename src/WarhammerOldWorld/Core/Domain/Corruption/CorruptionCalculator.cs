namespace WarhammerOldWorld.Core.Domain.Corruption;

/// <summary>Чисті правила Порчі без залежності від рушія.</summary>
public sealed class CorruptionCalculator(CorruptionSettings settings)
{
    public const float MaxValue = 100;
    public const float TaintThreshold = 26;
    public const float DamnationThreshold = 66;

    /// <summary>Дробові значення між рівнями належать нижчому рівню: 25.9% це ще «Тінь».</summary>
    public static CorruptionTier GetTier(float value) => value switch
    {
        >= DamnationThreshold => CorruptionTier.Damnation,
        >= TaintThreshold => CorruptionTier.Taint,
        > 0 => CorruptionTier.Shadow,
        _ => CorruptionTier.Pure
    };

    public static bool IsSuspiciousToNpcs(float value) => GetTier(value) >= CorruptionTier.Taint;

    public static bool IsHostileToWitchHunters(float value) => GetTier(value) >= CorruptionTier.Damnation;

    /// <summary>Новий стан після впливу середовища: накопичення поза чистою зоною або спад «Тіні» в ній.</summary>
    public CorruptionState Advance(CorruptionState state, CorruptionExposure exposure)
    {
        float minutes = Math.Max(0, exposure.ElapsedSeconds) / 60;

        if (exposure.IsCleanZone)
        {
            return state.Tier == CorruptionTier.Shadow
                ? new CorruptionState(state.Value - settings.ShadowDecayPerMinute * minutes, state.Type)
                : state;
        }

        float gain = Math.Max(0, exposure.RatePerMinute) * minutes * (1 - Math.Clamp(exposure.Resistance, 0, 1));
        return gain > 0 ? new CorruptionState(state.Value + gain, exposure.Type) : state;
    }

    /// <summary>Активне очищення. Якщо спосіб заслабкий для поточного рівня, стан не змінюється.</summary>
    public static CorruptionState Cleanse(CorruptionState state, CleanseMethod method, float amount)
    {
        bool strong = method is CleanseMethod.SigmarRitual or CleanseMethod.MasterAlchemy;
        if (state.Tier == CorruptionTier.Damnation && !strong) return state;
        return new CorruptionState(state.Value - Math.Max(0, amount), state.Type);
    }
}
