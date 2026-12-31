using System.Collections.Concurrent;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Перекладає ролі матеріалів на коди блоків: спершу стиль культури, потім підстановка міста й сторони.</summary>
public sealed class MaterialSet(SettlementStyle style, string cityId)
{
    private static readonly string[] Sides = ["north", "east", "south", "west"];
    private readonly ConcurrentDictionary<(string, int), string> cache = [];

    public string CityId => cityId;

    public SettlementStyle Style => style;

    /// <param name="side">Чверть: 0 північ, 1 схід, 2 південь, 3 захід. Для осі парні це ns, непарні we.</param>
    public string Resolve(string role, int side = 0)
    {
        side &= 3;
        if (cache.TryGetValue((role, side), out string? code)) return code;
        code = role is "" or "air" || role.Contains(':') ? role
            : style.Blocks.TryGetValue(role, out string? block) ? block
            : role.EndsWith("_slope", StringComparison.Ordinal) && style.Blocks.TryGetValue(role[..^6], out block) ? block
            : throw new KeyNotFoundException($"Style '{style.Id}' has no block for role '{role}'.");
        return cache[(role, side)] = code.Replace("{city}", cityId).Replace("{side}", Sides[side])
            .Replace("{opposite}", Sides[(side + 2) & 3]).Replace("{axis}", side % 2 == 0 ? "ns" : "we");
    }

    /// <summary>Усі коди стилю для перевірки, що вони є у грі.</summary>
    public IEnumerable<string> AllCodes() => style.Blocks.Keys.SelectMany(role => Enumerable.Range(0, 4).Select(side => Resolve(role, side))).Distinct();
}
