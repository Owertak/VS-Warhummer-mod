using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Armoury.Domain;

public enum GoodsCategory
{
    Weapons,
    Parts,
    Supplies
}

/// <summary>Товар зброярів, рядок таблиці <c>data/goods.json</c>.</summary>
/// <param name="Code">Повний код предмета.</param>
/// <param name="Value">Собівартість одного предмета в шилінгах; 0 означає порахувати за частинами зі складання.</param>
/// <param name="StateIds">Де продається; порожній список означає сировину, яку не продають, а лише враховують у ціні.</param>
/// <param name="Lot">Скільки предметів в одній покупці.</param>
/// <param name="Stock">Скільки покупок доступно гравцеві, поки товар не завезуть знову.</param>
/// <param name="Standing">Найгірше ставлення держави, за якого цей товар ще продадуть.</param>
public sealed record GoodsSpec(
    string Code,
    GoodsCategory Category,
    double Value,
    IReadOnlyList<string> StateIds,
    int Lot = 1,
    int Stock = 1,
    FactionStanding Standing = FactionStanding.Neutral);

public static class GoodsRegistry
{
    private static readonly Dictionary<string, GoodsSpec> ByCode = GameData.Load<GoodsSpec>("goods.json").ToDictionary(g => g.Code);

    public static IReadOnlyCollection<GoodsSpec> All => ByCode.Values;

    public static GoodsSpec? Find(string code) => ByCode.GetValueOrDefault(code);

    public static IEnumerable<GoodsSpec> SoldIn(string stateId) => ByCode.Values.Where(g => g.StateIds.Contains(stateId));
}

/// <summary>
/// Ціни в шилінгах. Готова зброя дорожча за свої частини на вартість роботи, а скуповують її значно
/// дешевше, ніж продають, тож ні перепродаж, ні складання з куплених частин прибутку не дають.
/// </summary>
public static class Pricing
{
    public const int ShillingsPerCrown = 20;
    public const double LabourMarkup = 1.25;
    private const double SellMarkup = 1.5;
    private const double BuybackShare = 0.35;

    /// <summary>Собівартість предмета разом із роботою.</summary>
    public static double ValueOf(string code)
    {
        GoodsSpec goods = GoodsRegistry.Find(code) ?? throw new KeyNotFoundException($"'{code}' has no price.");
        if (goods.Value > 0) return goods.Value;
        AssemblySpec assembly = AssemblyRegistry.Find(code) ?? throw new KeyNotFoundException($"'{code}' has neither a value nor an assembly.");
        return assembly.Parts.Sum(part => ValueOf(part.Code) * part.Quantity) * LabourMarkup;
    }

    /// <summary>Скільки гравець платить за одну партію.</summary>
    public static int BuyPrice(GoodsSpec goods, FactionStanding standing)
        => Math.Max(1, (int)Math.Ceiling(ValueOf(goods.Code) * goods.Lot * SellMarkup * StandingFactor(standing)));

    /// <summary>Скільки гравець отримує за одну партію.</summary>
    /// <param name="condition">Частка міцності, що лишилася, від 0 до 1.</param>
    public static int SellPrice(GoodsSpec goods, double condition = 1)
        => (int)Math.Floor(ValueOf(goods.Code) * goods.Lot * BuybackShare * Math.Clamp(condition, 0, 1));

    private static double StandingFactor(FactionStanding standing) => standing switch
    {
        FactionStanding.Sworn => 0.8,
        FactionStanding.Allied => 0.88,
        FactionStanding.Friendly => 0.95,
        FactionStanding.Neutral => 1,
        _ => 1.3
    };
}

/// <param name="Crowns">Скільки крон забрати.</param>
/// <param name="Shillings">Скільки шилінгів забрати.</param>
/// <param name="Change">Скільки шилінгів віддати рештою.</param>
public readonly record struct Payment(int Crowns, int Shillings, int Change);

public static class Wallet
{
    /// <returns>null, якщо грошей не вистачає. Спершу йде дрібнота, крони розмінюються лише за потреби.</returns>
    public static Payment? Pay(int crowns, int shillings, int price)
    {
        if (price < 0 || (long)crowns * Pricing.ShillingsPerCrown + shillings < price) return null;
        int coins = Math.Min(shillings, price), rest = price - coins;
        int broken = (rest + Pricing.ShillingsPerCrown - 1) / Pricing.ShillingsPerCrown;
        return new Payment(broken, coins, broken * Pricing.ShillingsPerCrown - rest);
    }

    public static (int Crowns, int Shillings) Split(int amount) => (amount / Pricing.ShillingsPerCrown, amount % Pricing.ShillingsPerCrown);
}
