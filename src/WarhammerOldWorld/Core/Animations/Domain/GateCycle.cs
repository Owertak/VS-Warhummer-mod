namespace WarhammerOldWorld.Core.Animations.Domain;

public enum GatePose
{
    Open,
    Lowering,
    Lowered,
    Raising
}

/// <summary>Розпорядок міської брами: вдень відчинено, вночі решітку опущено, варта впускає того, хто постукав.</summary>
public static class GateCycle
{
    public const double OpensAt = 5;
    public const double ClosesAt = 21;
    public const double MoveSeconds = 3;

    /// <summary>На скільки ігрових годин варта підіймає решітку для перехожого.</summary>
    public const double GuardHours = 0.5;

    public static bool ShouldBeOpen(double hourOfDay, double totalHours, double openUntil)
        => hourOfDay is >= OpensAt and < ClosesAt || totalHours < openUntil;

    /// <param name="clear">Чи вільний прохід. Решітка не падає на голову тому, хто стоїть під нею.</param>
    public static GatePose Next(GatePose pose, bool shouldBeOpen, double secondsInPose, bool clear) => pose switch
    {
        GatePose.Open when !shouldBeOpen && clear => GatePose.Lowering,
        GatePose.Lowered when shouldBeOpen => GatePose.Raising,
        GatePose.Lowering when secondsInPose >= MoveSeconds => clear ? GatePose.Lowered : GatePose.Raising,
        GatePose.Raising when secondsInPose >= MoveSeconds => GatePose.Open,
        _ => pose
    };
}
