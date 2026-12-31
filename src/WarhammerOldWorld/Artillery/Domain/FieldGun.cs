using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Artillery.Domain;

/// <summary>Гармата, яку гравець ставить на землю, рядок таблиці <c>data/field_guns.json</c>.</summary>
/// <param name="Code">Код предмета й істоти в домені wholdworld.</param>
/// <param name="AmmoCode">Код снаряда в домені wholdworld.</param>
/// <param name="Spread">Розкид у радіанах.</param>
/// <param name="BlastRadius">Радіус вибуху; 0 для суцільного ядра.</param>
/// <param name="Pierce">Скільки цілей поспіль пробиває один снаряд.</param>
/// <param name="ShotInterval">Секунди між пострілами одного залпу.</param>
/// <param name="PivotHeight">Висота цапф над землею, блоки.</param>
/// <param name="BarrelLength">Відстань від цапф до дула, блоки.</param>
public sealed record FieldGunSpec(
    string Code,
    string StateId,
    ArtilleryPieceKind Kind,
    string AmmoCode,
    string AmmoNameKey,
    int AmmoPerLoad,
    int PowderPerLoad,
    float Spread,
    float BlastRadius,
    int Pierce,
    float ShotInterval,
    float PivotHeight,
    float BarrelLength,
    float NoiseRadius)
{
    public ArtilleryPieceSpec Piece => ArtilleryPieceRegistry.Get(Kind);
}

public static class FieldGunRegistry
{
    private static readonly Dictionary<string, FieldGunSpec> ByCode = GameData.Load<FieldGunSpec>("field_guns.json").ToDictionary(g => g.Code);

    public static IReadOnlyCollection<FieldGunSpec> All => ByCode.Values;

    public static FieldGunSpec Get(string code) => ByCode[code];
}

/// <summary>Числа зберігаються у світі, тому їх не можна переставляти.</summary>
public enum GunLoadStage
{
    Empty = 0,
    Powder = 1,
    Ready = 2
}

public sealed record GunStep(GunLoadStage To, string ItemCode, string NameKey, int Quantity, double Seconds);

/// <summary>Робота обслуги: порох, снаряд, постріл.</summary>
public static class GunCrew
{
    public const string PowderCode = "blackpowder";
    private const string PowderNameKey = "wholdworld:item-blackpowder";
    private const double PowderShare = 0.4;
    private const double SlowdownPerMissingGunner = 0.35;

    /// <returns>Наступна дія або null, якщо гармата готова стріляти.</returns>
    /// <param name="crew">Скільки гравців стоїть біля гармати; повна обслуга працює за табличний час.</param>
    public static GunStep? NextStep(GunLoadStage stage, FieldGunSpec gun, int crew = int.MaxValue)
    {
        int missing = gun.Piece.Crew - Math.Clamp(crew, 1, gun.Piece.Crew);
        double seconds = gun.Piece.ReloadSeconds * (1 + SlowdownPerMissingGunner * missing);
        return stage switch
        {
            GunLoadStage.Empty => new GunStep(GunLoadStage.Powder, PowderCode, PowderNameKey, gun.PowderPerLoad, seconds * PowderShare),
            GunLoadStage.Powder => new GunStep(GunLoadStage.Ready, gun.AmmoCode, gun.AmmoNameKey, gun.AmmoPerLoad, seconds * (1 - PowderShare)),
            _ => null
        };
    }

    public static GunLoadStage Restore(int saved) => Enum.IsDefined((GunLoadStage)saved) ? (GunLoadStage)saved : GunLoadStage.Empty;
}

/// <param name="Elevation">Кут піднесення в градусах, завжди в межах гармати.</param>
/// <param name="InRange">false, якщо снаряд до цілі не долетить або вона надто близько.</param>
public readonly record struct GunSolution(double Elevation, bool InRange);

/// <summary>Наведення гармати. Кути в градусах.</summary>
public static class GunLaying
{
    /// <summary>Повертає гармату коротшим боком, але не більше ніж на <paramref name="limit"/> за раз.</summary>
    public static double Turn(double current, double wanted, double limit)
    {
        double difference = Normalize(wanted - current + 180) - 180;
        return Normalize(current + Math.Clamp(difference, -limit, limit));
    }

    /// <summary>Кут повороту в радіанах, за якого ствол дивиться вздовж (<paramref name="x"/>, <paramref name="z"/>).</summary>
    public static float YawToward(double x, double z) => (float)Math.Atan2(x, z);

    public static GunSolution Lay(ArtilleryPieceSpec piece, double distance, double height)
    {
        if (BallisticArcCalculator.Aim(piece, distance, height) is { } angle) return new GunSolution(angle, true);

        // Задалеко: кут найбільшої дальності. Заблизько: найближчий до потрібного, який дозволяє лафет.
        double farthest = piece.FiresHighArc ? piece.MinElevation : piece.MaxElevation;
        double wanted = BallisticArcCalculator.WantedAngle(piece, distance, height) ?? farthest;
        return new GunSolution(Math.Clamp(wanted, piece.MinElevation, piece.MaxElevation), false);
    }

    private static double Normalize(double degrees) => (degrees % 360 + 360) % 360;
}
