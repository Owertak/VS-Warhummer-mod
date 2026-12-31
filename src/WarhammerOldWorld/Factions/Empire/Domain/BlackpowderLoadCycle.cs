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
    PaperCartridge,
    CrossbowBolt,
    Grenade
}

/// <summary>Одна дія заряджання.</summary>
/// <param name="Consumes">Витрачений матеріал або null.</param>
/// <param name="Quantity">Скільки матеріалу йде на всі стволи одразу.</param>
public sealed record LoadStep(BlackpowderLoadState From, BlackpowderLoadState To, LoadingMaterial? Consumes, float Seconds, int Quantity = 1);

/// <summary>
/// Порядок заряджання: порох, куля, потім шомпол і полиця. Паперовий набій замінює всі три дії однією,
/// але лише для порожнього ствола.
/// </summary>
public static class BlackpowderLoadCycle
{
    /// <summary>Наступна дія або null, якщо зброя готова чи бракує матеріалу.</summary>
    /// <param name="has">Чи вистачає матеріалу на <see cref="FirearmSpec.Capacity"/> пострілів.</param>
    public static LoadStep? NextStep(BlackpowderLoadState state, FirearmSpec spec, Func<LoadingMaterial, bool> has)
        => spec.Mechanism == WeaponMechanism.Crossbow ? NextCrossbowStep(state, spec, has) : NextFlintlockStep(state, spec, has);

    private static LoadStep? NextCrossbowStep(BlackpowderLoadState state, FirearmSpec spec, Func<LoadingMaterial, bool> has) => state switch
    {
        BlackpowderLoadState.Empty
            => new LoadStep(state, BlackpowderLoadState.PowderLoaded, null, spec.PowderSeconds),
        BlackpowderLoadState.PowderLoaded when has(spec.Ammo)
            => new LoadStep(state, BlackpowderLoadState.Ready, spec.Ammo, spec.BallSeconds, spec.Capacity),
        _ => null
    };

    private static LoadStep? NextFlintlockStep(BlackpowderLoadState state, FirearmSpec spec, Func<LoadingMaterial, bool> has) => state switch
    {
        BlackpowderLoadState.Empty when spec.Ammo == LoadingMaterial.LeadShot && has(LoadingMaterial.PaperCartridge)
            => new LoadStep(state, BlackpowderLoadState.Ready, LoadingMaterial.PaperCartridge, spec.CartridgeSeconds, spec.Capacity),
        BlackpowderLoadState.Empty when has(LoadingMaterial.Blackpowder)
            => new LoadStep(state, BlackpowderLoadState.PowderLoaded, LoadingMaterial.Blackpowder, spec.PowderSeconds, spec.Capacity),
        BlackpowderLoadState.PowderLoaded when has(spec.Ammo)
            => new LoadStep(state, BlackpowderLoadState.BallLoaded, spec.Ammo, spec.BallSeconds, spec.Capacity),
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

    /// <inheritdoc cref="RequiredMaterial(BlackpowderLoadState)"/>
    public static LoadingMaterial? RequiredMaterial(BlackpowderLoadState state, FirearmSpec spec) => RequiredMaterial(state) switch
    {
        LoadingMaterial.LeadShot => spec.Ammo,
        LoadingMaterial.Blackpowder when spec.Mechanism == WeaponMechanism.Crossbow => null,
        var material => material
    };

    /// <param name="shots">Скільки зарядів було в зброї до спуску.</param>
    public static (BlackpowderLoadState State, int Shots) AfterTrigger(bool misfired, int shots)
    {
        if (misfired) return (AfterTrigger(true), shots);
        return shots > 1 ? (BlackpowderLoadState.Ready, shots - 1) : (AfterTrigger(false), 0);
    }

    /// <summary>Після осічки згорів лише порох на полиці: досить підсипати його знову.</summary>
    public static BlackpowderLoadState AfterTrigger(bool misfired)
        => misfired ? BlackpowderLoadState.BallLoaded : BlackpowderLoadState.Empty;

    public static BlackpowderLoadState Restore(int saved)
        => Enum.IsDefined((BlackpowderLoadState)saved) ? (BlackpowderLoadState)saved : BlackpowderLoadState.Empty;
}
