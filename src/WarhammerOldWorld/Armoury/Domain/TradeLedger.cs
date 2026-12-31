using WarhammerOldWorld.Core.Domain.Factions;

namespace WarhammerOldWorld.Armoury.Domain;

/// <summary>Числа передаються мережею, тому їх не можна переставляти.</summary>
public enum TradeResult
{
    Ok = 0,
    NotSold = 1,
    OutOfStock = 2,
    StandingTooLow = 3,
    NotEnoughMoney = 4,
    NothingToSell = 5,
    PurseEmpty = 6
}

/// <summary>
/// Що гравець уже купив і продав, поки зброяр не отримав новий завіз. Завіз приходить кожні три дні,
/// у кожній державі свій. Обмежує і скуповування всього підряд, і заробіток на масовому куванні.
/// </summary>
public sealed class TradeLedger
{
    public const int PeriodDays = 3;

    /// <summary>Скільки шилінгів зброяр однієї держави витратить на товар гравця за один завіз.</summary>
    public const int Purse = 150;

    private const string PurseKey = "purse";
    private readonly Dictionary<string, int> used;

    public TradeLedger(int period = 0, IReadOnlyDictionary<string, int>? saved = null)
    {
        Period = period;
        used = saved is null ? [] : new Dictionary<string, int>(saved);
    }

    public int Period { get; private set; }

    public IReadOnlyDictionary<string, int> Used => used;

    public static int PeriodAt(double totalDays) => (int)Math.Floor(Math.Max(0, totalDays) / PeriodDays);

    /// <summary>Новий завіз поновлює запас і гаманець зброяра.</summary>
    public void Advance(double totalDays)
    {
        int now = PeriodAt(totalDays);
        if (now == Period) return;
        Period = now;
        used.Clear();
    }

    public int StockLeft(GoodsSpec goods, string stateId) => Math.Max(0, goods.Stock - used.GetValueOrDefault(Key(stateId, goods.Code)));

    public int PurseLeft(string stateId) => Math.Max(0, Purse - used.GetValueOrDefault(Key(stateId, PurseKey)));

    public TradeResult CanBuy(GoodsSpec goods, string stateId, FactionStanding standing, int money)
        => !goods.StateIds.Contains(stateId) ? TradeResult.NotSold
            : standing < goods.Standing ? TradeResult.StandingTooLow
            : StockLeft(goods, stateId) <= 0 ? TradeResult.OutOfStock
            : money < Pricing.BuyPrice(goods, standing) ? TradeResult.NotEnoughMoney
            : TradeResult.Ok;

    /// <param name="price">Ціна викупу з урахуванням зношеності.</param>
    public TradeResult CanSell(GoodsSpec goods, string stateId, int carried, int price)
        => !goods.StateIds.Contains(stateId) ? TradeResult.NotSold
            : carried < goods.Lot || price <= 0 ? TradeResult.NothingToSell
            : PurseLeft(stateId) < price ? TradeResult.PurseEmpty
            : TradeResult.Ok;

    public void RecordPurchase(GoodsSpec goods, string stateId) => Add(Key(stateId, goods.Code), 1);

    public void RecordSale(string stateId, int price) => Add(Key(stateId, PurseKey), price);

    private static string Key(string stateId, string code) => stateId + "|" + code;

    private void Add(string key, int amount) => used[key] = used.GetValueOrDefault(key) + amount;
}
