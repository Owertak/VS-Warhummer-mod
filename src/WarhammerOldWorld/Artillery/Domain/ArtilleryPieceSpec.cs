namespace WarhammerOldWorld.Artillery.Domain;

public enum ArtilleryPieceKind
{
    Cannon,
    Mortar,
    OrganGun,
    WarpLightning,
    Trebuchet,
    BatteringRam,
    RocketBattery
}

/// <param name="MuzzleVelocity">Початкова швидкість, блоків за секунду. Нуль означає зброю без пострілу.</param>
/// <param name="MinElevation">Найменший кут піднесення, градуси.</param>
/// <param name="MaxElevation">Найбільший кут піднесення, градуси.</param>
/// <param name="StructureMultiplier">Множник шкоди по стінах і корпусах.</param>
public sealed record ArtilleryPieceSpec(
    ArtilleryPieceKind Kind,
    double MuzzleVelocity,
    double MinElevation,
    double MaxElevation,
    double ReloadSeconds,
    int Crew,
    int ShotsPerSalvo,
    float DamagePerShot,
    float StructureMultiplier)
{
    public bool IsRanged => MuzzleVelocity > 0;

    /// <summary>Навісний вогонь: із двох можливих траєкторій береться крутіша.</summary>
    public bool FiresHighArc => MinElevation >= 45;
}

public static class ArtilleryPieceRegistry
{
    public static IReadOnlyList<ArtilleryPieceSpec> All { get; } =
    [
        new(ArtilleryPieceKind.Cannon, 55, -5, 20, 12, 3, 1, 40, 3),
        new(ArtilleryPieceKind.Mortar, 32, 45, 80, 14, 2, 1, 30, 2),
        new(ArtilleryPieceKind.OrganGun, 50, -5, 15, 18, 3, 9, 9, 0.5f),
        new(ArtilleryPieceKind.WarpLightning, 80, -10, 15, 16, 2, 1, 45, 1.5f),
        new(ArtilleryPieceKind.Trebuchet, 38, 45, 60, 30, 5, 1, 60, 4),
        new(ArtilleryPieceKind.BatteringRam, 0, 0, 0, 4, 6, 1, 25, 6),
        new(ArtilleryPieceKind.RocketBattery, 42, 10, 45, 20, 2, 6, 14, 1)
    ];

    public static ArtilleryPieceSpec Get(ArtilleryPieceKind kind) => All.First(p => p.Kind == kind);
}
