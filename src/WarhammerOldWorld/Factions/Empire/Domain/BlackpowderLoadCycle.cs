namespace WarhammerOldWorld.Factions.Empire.Domain;

/// <summary>Стан ствола. Числа зберігаються в предметі, тому їх не можна переставляти.</summary>
public enum BlackpowderLoadState
{
    Empty = 0,
    PowderLoaded = 1,

    /// <summary>Порох і куля в стволі, полиця порожня.</summary>
    BallLoaded = 2,
    Ready = 3
}

public enum LoadingMaterial
{
    Blackpowder,
    LeadShot,
    PaperCartridge
}

/// <summary>Одна дія заряджання.</summary>
/// <param name="Consumes">Витрачений матеріал або null.</param>
public sealed record LoadStep(BlackpowderLoadState From, BlackpowderLoadState To, LoadingMaterial? Consumes, float Seconds);

/// <summary>
/// Порядок заряджання: порох, куля, потім шомпол і полиця. Паперовий набій замінює всі три дії однією,
/// але лише для порожнього ствола.
/// </summary>
public static class BlackpowderLoadCycle
{
    /// <summary>Наступна дія або null, якщо зброя готова чи бракує матеріалу.</summary>
    public static LoadStep? NextStep(BlackpowderLoadState state, FirearmSpec spec, Func<LoadingMaterial, bool> has) => state switch
    {
        BlackpowderLoadState.Empty when has(LoadingMaterial.PaperCartridge)
            => new LoadStep(state, BlackpowderLoadState.Ready, LoadingMaterial.PaperCartridge, spec.CartridgeSeconds),
        BlackpowderLoadState.Empty when has(LoadingMaterial.Blackpowder)
            => new LoadStep(state, BlackpowderLoadState.PowderLoaded, LoadingMaterial.Blackpowder, spec.PowderSeconds),
        BlackpowderLoadState.PowderLoaded when has(LoadingMaterial.LeadShot)
            => new LoadStep(state, BlackpowderLoadState.BallLoaded, LoadingMaterial.LeadShot, spec.BallSeconds),
        BlackpowderLoadState.BallLoaded
            => new LoadStep(state, BlackpowderLoadState.Ready, null, spec.PrimeSeconds),
        _ => null
    };

    /// <summary>Чого просить поточний стан; набій лише прискорює, тому тут його немає.</summary>
    public static LoadingMaterial? RequiredMaterial(BlackpowderLoadState state) => state switch
    {
        BlackpowderLoadState.Empty => LoadingMaterial.Blackpowder,
        BlackpowderLoadState.PowderLoaded => LoadingMaterial.LeadShot,
        _ => null
    };

    /// <summary>Після осічки згорів лише порох на полиці: досить підсипати його знову.</summary>
    public static BlackpowderLoadState AfterTrigger(bool misfired)
        => misfired ? BlackpowderLoadState.BallLoaded : BlackpowderLoadState.Empty;

    public static BlackpowderLoadState Restore(int saved)
        => Enum.IsDefined((BlackpowderLoadState)saved) ? (BlackpowderLoadState)saved : BlackpowderLoadState.Empty;
}
