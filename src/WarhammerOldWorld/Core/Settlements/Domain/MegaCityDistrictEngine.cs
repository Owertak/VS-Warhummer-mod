namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>
/// Будує мегаміста на ходу: тримає розкладки кількох останніх міст і блоки кількох останніх кварталів 64×64.
/// Чанк бере з кварталу лише свій шматок, тому місто на 600 блоків не гальмує генерацію й не росте в пам'яті.
/// </summary>
public sealed class MegaCityDistrictEngine(Func<SettlementSite, int, MegaCityPlan> design)
{
    /// <summary>Міста рідко стоять поруч, зате диких місць на один екран припадає з десяток.</summary>
    public const int KeptPlans = 24;

    public const int KeptQuarters = 96;

    private readonly RecentCache<(string, int), MegaCityPlan> plans = new(KeptPlans);
    private readonly RecentCache<(string, int, int, int), BlockCanvas> quarters = new(KeptQuarters);

    public MegaCityPlan Plan(SettlementSite site, int tier) => plans.Get((site.Id, tier), () => design(site, tier));

    /// <summary>Квартал, у якому лежить точка. Координати від центру міста.</summary>
    public BlockCanvas QuarterAt(SettlementSite site, int x, int z) => Quarter(site, x >> MegaCityPlan.QuarterShift, z >> MegaCityPlan.QuarterShift);

    /// <summary>Ставить блоки одного чанка. Координати від центру міста.</summary>
    public void Stamp(SettlementSite site, int x0, int z0, int size, Action<int, int, int, string> put)
    {
        int reach = site.Plan.Radius + 24;
        for (int qx = x0 >> MegaCityPlan.QuarterShift; qx <= (x0 + size - 1) >> MegaCityPlan.QuarterShift; qx++)
        {
            for (int qz = z0 >> MegaCityPlan.QuarterShift; qz <= (z0 + size - 1) >> MegaCityPlan.QuarterShift; qz++)
            {
                (int left, int top) = (qx << MegaCityPlan.QuarterShift, qz << MegaCityPlan.QuarterShift);
                int fromX = Math.Max(Math.Max(x0, left), -reach), toX = Math.Min(Math.Min(x0 + size, left + MegaCityPlan.QuarterSize), reach + 1);
                int fromZ = Math.Max(Math.Max(z0, top), -reach), toZ = Math.Min(Math.Min(z0 + size, top + MegaCityPlan.QuarterSize), reach + 1);
                if (fromX >= toX || fromZ >= toZ) continue;
                BlockCanvas canvas = Quarter(site, qx, qz);
                foreach ((int x, int y, int z, ushort block) in canvas.CellsIn(fromX, fromZ, size))
                {
                    if (x < toX && z < toZ) put(x, y, z, canvas.Palette[block]);
                }
            }
        }
    }

    private BlockCanvas Quarter(SettlementSite site, int qx, int qz)
        => quarters.Get((site.Id, site.Tier, qx, qz), () => Plan(site, site.Tier).PaintQuarter(qx, qz));
}

/// <summary>Пам'ять на кілька останніх відповідей. Одне й те саме одночасно рахує лише один потік, решта чекає.</summary>
public sealed class RecentCache<TKey, TValue>(int capacity) where TKey : notnull
{
    private readonly Dictionary<TKey, LinkedListNode<(TKey Key, Lazy<TValue> Value)>> nodes = [];
    private readonly LinkedList<(TKey Key, Lazy<TValue> Value)> order = [];

    public int Count
    {
        get
        {
            lock (order) return order.Count;
        }
    }

    public TValue Get(TKey key, Func<TValue> create)
    {
        Lazy<TValue> value;
        lock (order)
        {
            if (nodes.TryGetValue(key, out LinkedListNode<(TKey Key, Lazy<TValue> Value)>? node)) order.Remove(node);
            else nodes[key] = node = new((key, new Lazy<TValue>(create)));
            order.AddFirst(node);
            if (order.Count > capacity)
            {
                nodes.Remove(order.Last!.Value.Key);
                order.RemoveLast();
            }

            value = node.Value.Value;
        }

        return value.Value;
    }
}
