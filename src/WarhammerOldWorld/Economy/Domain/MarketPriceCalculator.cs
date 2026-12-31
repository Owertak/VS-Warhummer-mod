namespace WarhammerOldWorld.Economy.Domain;

public enum GoodsCategory
{
    Food,
    RawMaterial,
    WarMaterial,
    Luxury,
    Holy
}

/// <summary>Стан міського ринку. Одиниця для попиту й пропозиції означає звичайний рівень.</summary>
public sealed record MarketConditions
{
    public double Supply { get; init; } = 1;

    public double Demand { get; init; } = 1;

    /// <summary>Каравани, що дісталися міста з останнього ярмарку.</summary>
    public int CaravansArrived { get; init; }

    public bool IsAtWar { get; init; }

    /// <summary>Порча околиць, 0–100.</summary>
    public float Corruption { get; init; }
}

public static class MarketPriceCalculator
{
    public const double MinFactor = 0.25;
    public const double MaxFactor = 4;

    private const double SupplyPerCaravan = 0.25;
    private const double BuybackShare = 0.6;

    /// <summary>Ціна, за якою місто продає товар, у шилінгах.</summary>
    public static int GetPrice(int basePrice, GoodsCategory category, MarketConditions conditions)
    {
        double supply = Math.Max(0, conditions.Supply) + Math.Max(0, conditions.CaravansArrived) * SupplyPerCaravan;
        // Корінь згладжує стрибки: удвічі менше товару дорожчає в 1.4 раза, а не вдвічі.
        double market = Math.Sqrt(Math.Max(0, conditions.Demand) / Math.Max(supply, 0.01));
        double factor = market * GetWarFactor(category, conditions.IsAtWar) * GetCorruptionFactor(category, conditions.Corruption);
        return Math.Max(1, (int)Math.Round(basePrice * Math.Clamp(factor, MinFactor, MaxFactor)));
    }

    /// <summary>Ціна, за якою місто купує товар у гравця. Вона нижча, тому перепродаж на місці збитковий.</summary>
    public static int GetBuybackPrice(int basePrice, GoodsCategory category, MarketConditions conditions)
        => (int)(GetPrice(basePrice, category, conditions) * BuybackShare);

    private static double GetWarFactor(GoodsCategory category, bool isAtWar) => (isAtWar, category) switch
    {
        (false, _) => 1,
        (_, GoodsCategory.WarMaterial) => 1.8,
        (_, GoodsCategory.Food) => 1.4,
        (_, GoodsCategory.Luxury) => 0.7,
        _ => 1.1
    };

    private static double GetCorruptionFactor(GoodsCategory category, float corruption)
    {
        double share = Math.Clamp(corruption, 0, 100) / 100;
        return category switch
        {
            GoodsCategory.Holy => 1 + 1.5 * share,
            GoodsCategory.Food => 1 + 0.6 * share,
            _ => 1 + 0.2 * share
        };
    }
}
