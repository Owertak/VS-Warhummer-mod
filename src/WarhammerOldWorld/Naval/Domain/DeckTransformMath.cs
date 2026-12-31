namespace WarhammerOldWorld.Naval.Domain;

public readonly record struct DeckPoint(double X, double Y, double Z);

/// <summary>Положення палуби у світі. <paramref name="Yaw"/> у радіанах навколо вертикалі.</summary>
public readonly record struct DeckPose(double X, double Y, double Z, double Yaw);

/// <summary>Плавне гальмування корабля та перенесення пасажирів разом із палубою.</summary>
public static class DeckTransformMath
{
    /// <summary>Повільніше за це корабель вважається нерухомим, блоків за секунду.</summary>
    public const double StopSpeed = 0.02;

    /// <summary>Швидкість спадає експоненційно, тому результат не залежить від частоти тіків.</summary>
    public static double Decelerate(double speed, double decelerationRate, double seconds)
    {
        double next = speed * Math.Exp(-Math.Max(0, decelerationRate) * Math.Max(0, seconds));
        return Math.Abs(next) < StopSpeed ? 0 : next;
    }

    /// <summary>Скільки блоків корабель пройде за інерцією до повної зупинки.</summary>
    public static double StoppingDistance(double speed, double decelerationRate)
        => Math.Max(0, Math.Abs(speed) - StopSpeed) / decelerationRate;

    public static DeckPoint DeckToWorld(DeckPose pose, DeckPoint local)
    {
        (double sin, double cos) = Math.SinCos(pose.Yaw);
        return new DeckPoint(
            pose.X + local.X * cos + local.Z * sin,
            pose.Y + local.Y,
            pose.Z - local.X * sin + local.Z * cos);
    }

    public static DeckPoint WorldToDeck(DeckPose pose, DeckPoint world)
    {
        (double sin, double cos) = Math.SinCos(pose.Yaw);
        double dx = world.X - pose.X, dz = world.Z - pose.Z;
        return new DeckPoint(dx * cos - dz * sin, world.Y - pose.Y, dx * sin + dz * cos);
    }

    /// <summary>Нова світова позиція пасажира, який не сходив з місця, поки палуба рухалася.</summary>
    public static DeckPoint CarryWithDeck(DeckPose before, DeckPose after, DeckPoint passenger)
        => DeckToWorld(after, WorldToDeck(before, passenger));
}
