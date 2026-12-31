namespace WarhammerOldWorld.Core.Domain.Combat;

public sealed record CombatStaminaSettings
{
    public float Max { get; init; } = 100;

    public float RegenPerSecond { get; init; } = 20;

    /// <summary>Пауза перед відновленням після останньої витрати.</summary>
    public float RegenDelaySeconds { get; init; } = 1;

    public float DodgeCost { get; init; } = 25;

    public float BlockCost { get; init; } = 10;

    public float ParryCost { get; init; } = 15;

    /// <summary>Вікно невразливості (i-frames) після ухиляння.</summary>
    public float DodgeInvulnerabilitySeconds { get; init; } = 0.35f;
}

/// <summary>
/// Бойова стаміна одного бійця. Її витрачають лише ухиляння, блок і парирування;
/// крафт, рубка й полювання її не торкаються. Час рухає тільки <see cref="Tick"/>.
/// </summary>
public sealed class CombatStaminaState(CombatStaminaSettings settings)
{
    private float regenDelayLeft;
    private float invulnerabilityLeft;

    public float Current { get; private set; } = settings.Max;

    public bool IsInvulnerable => invulnerabilityLeft > 0;

    public bool TryDodge()
    {
        if (IsInvulnerable || !TrySpend(settings.DodgeCost)) return false;
        invulnerabilityLeft = settings.DodgeInvulnerabilitySeconds;
        return true;
    }

    public bool TryBlock() => TrySpend(settings.BlockCost);

    public bool TryParry() => TrySpend(settings.ParryCost);

    public void Tick(float seconds)
    {
        if (seconds <= 0) return;

        invulnerabilityLeft = Math.Max(0, invulnerabilityLeft - seconds);

        // Залишок тіка після паузи одразу йде у відновлення, тому результат не залежить від частоти тіків.
        float regenSeconds = Math.Max(0, seconds - regenDelayLeft);
        regenDelayLeft = Math.Max(0, regenDelayLeft - seconds);
        Current = Math.Min(settings.Max, Current + settings.RegenPerSecond * regenSeconds);
    }

    private bool TrySpend(float cost)
    {
        if (Current < cost) return false;
        Current -= cost;
        regenDelayLeft = settings.RegenDelaySeconds;
        return true;
    }
}
