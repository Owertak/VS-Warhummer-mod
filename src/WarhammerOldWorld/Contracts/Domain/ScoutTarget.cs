using WarhammerOldWorld.Core.Domain.Map;

namespace WarhammerOldWorld.Contracts.Domain;

/// <summary>Точка розвідки на кордоні Сільванії, у координатах карти.</summary>
public readonly record struct ScoutTarget(double X, double Z, double Radius)
{
    private const double BaseRadius = 150;

    /// <summary>Місце, де пряма дорога зі столиці держави до Дракенгофа перетинає кордон Сільванії.</summary>
    public static ScoutTarget For(OldWorldProvinceRegistry map, string stateId)
    {
        LandmarkAnchor from = map.GetLandmark(map.Provinces.First(p => p.OwnerFactionId == stateId).CanonicalLandmarks[0]);
        LandmarkAnchor to = map.GetLandmark(LandmarkId.CastleDrakenhof);

        // Ділимо відрізок навпіл: на початку чужа земля, у кінці Сільванія.
        double outside = 0, inside = 1;
        for (int i = 0; i < 24; i++)
        {
            double middle = (outside + inside) / 2;
            if (IsSylvania(map, Lerp(from.X, to.X, middle), Lerp(from.Z, to.Z, middle))) inside = middle;
            else outside = middle;
        }

        return new ScoutTarget(
            Lerp(from.X, to.X, inside), Lerp(from.Z, to.Z, inside), BaseRadius * map.WorldRadius / OldWorldProvinceRegistry.BaseRadius);
    }

    /// <summary>Розвідку виконано біля точки або будь-де в самій Сільванії на поверхні.</summary>
    public bool IsReached(OldWorldProvinceRegistry map, double x, double y, double z)
        => (X - x) * (X - x) + (Z - z) * (Z - z) <= Radius * Radius || map.GetProvinceAt(x, y, z).Id == ProvinceId.Sylvania;

    private static bool IsSylvania(OldWorldProvinceRegistry map, double x, double z)
        => map.GetProvinceAt(x, OldWorldProvinceRegistry.UnderEmpireCeilingY, z).Id == ProvinceId.Sylvania;

    private static double Lerp(double a, double b, double share) => a + (b - a) * share;
}
