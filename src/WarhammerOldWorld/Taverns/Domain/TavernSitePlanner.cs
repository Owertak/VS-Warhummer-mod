using WarhammerOldWorld.Core.Domain.Map;

namespace WarhammerOldWorld.Taverns.Domain;

/// <summary>Місце для таверни в координатах карти. Номер не змінюється, поки не змінився список доріг.</summary>
public readonly record struct TavernSite(int Index, double X, double Z);

/// <summary>
/// Розставляє таверни вздовж головних доріг Рейкланду. Список фіксований для світу, тому таверн завжди
/// скінченна кількість і вони не стоять впритул.
/// </summary>
public static class TavernSitePlanner
{
    public const string StateId = "empire_reikland";

    /// <summary>Найменша відстань між тавернами при масштабі 1.0.</summary>
    public const double MinDistance = 450;

    private const double Step = 550;
    private const double MaxOffset = 60;

    private static readonly (LandmarkId From, LandmarkId To)[] Roads =
    [
        (LandmarkId.Altdorf, LandmarkId.Ubersreik),
        (LandmarkId.Ubersreik, LandmarkId.Helmgart),
        (LandmarkId.Altdorf, LandmarkId.Nuln),
        (LandmarkId.Altdorf, LandmarkId.Carroburg)
    ];

    public static IReadOnlyList<TavernSite> Plan(OldWorldProvinceRegistry map, int worldSeed)
    {
        double scale = map.WorldRadius / OldWorldProvinceRegistry.BaseRadius;
        List<TavernSite> sites = [];
        var random = new Random(worldSeed);
        foreach ((LandmarkId fromId, LandmarkId toId) in Roads)
        {
            LandmarkAnchor from = map.GetLandmark(fromId), to = map.GetLandmark(toId);
            double dx = to.X - from.X, dz = to.Z - from.Z, length = Math.Sqrt(dx * dx + dz * dz);
            for (double along = 120 * scale; along < length; along += Step * scale)
            {
                // Числа беремо завжди, щоб відкинуте місце не зсувало решту.
                double side = (random.NextDouble() * 2 - 1) * MaxOffset * scale;
                double x = from.X + dx / length * along - dz / length * side;
                double z = from.Z + dz / length * along + dx / length * side;

                if (map.GetProvinceAt(x, OldWorldProvinceRegistry.UnderEmpireCeilingY, z).OwnerFactionId != StateId) continue;
                if (sites.Any(s => Distance(s.X - x, s.Z - z) < MinDistance * scale)) continue;
                sites.Add(new TavernSite(sites.Count, Math.Round(x), Math.Round(z)));
            }
        }

        return sites;
    }

    private static double Distance(double dx, double dz) => Math.Sqrt(dx * dx + dz * dz);
}

/// <summary>Чи можна ставити таверну на цій ділянці.</summary>
public static class TavernGround
{
    public const int MaxHeightDifference = 5;

    /// <returns>Висота підлоги або null, якщо ділянка надто крута чи затоплена.</returns>
    public static int? ChooseFloor(IReadOnlyCollection<int> surfaceHeights, bool hasWater)
    {
        if (hasWater || surfaceHeights.Count == 0) return null;
        if (surfaceHeights.Max() - surfaceHeights.Min() > MaxHeightDifference) return null;

        // Медіана: частину ґрунту зрізаємо, частину підсипаємо фундаментом.
        return surfaceHeights.Order().ElementAt(surfaceHeights.Count / 2);
    }
}
