using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Wilderness.Domain;

/// <summary>Звідки граматика бере числа: місце в сітці краю, рельєф і бік дороги.</summary>
/// <param name="Column">Сусідні поселення відрізняються на одиницю в одному з двох чисел.</param>
/// <param name="Facing">Кут до дороги, радіани від сходу на південь.</param>
/// <param name="Edge">Кут до води чи кручі.</param>
public sealed record SiteSeed(int Column, int Row, int Seed, SiteTerrain Terrain, double Facing, double Edge);

/// <summary>Спадковість одного поселення: усе, що визначає його вигляд. Легка, тому живе довше за креслення.</summary>
public sealed record SiteGenome(
    RegionLandscapeProfile Region, SiteSeed Seed, string Core, PerimeterKind Perimeter, IReadOnlyList<string> Outskirts, SiteHeraldry Heraldry,
    SiteConditionState Condition, IReadOnlyList<string> Specializations, int Radius)
{
    /// <summary>Відбиток для перевірки, що поруч немає двох однакових.</summary>
    public string Signature => string.Join('/', Region.Id, Core, Perimeter, Seed.Terrain, string.Join('+', Outskirts.Order(StringComparer.Ordinal)),
        $"{Heraldry.Field}-{Heraldry.Second}-{Heraldry.Division}-{Heraldry.Crest}", Condition, string.Join('+', Specializations));
}

/// <summary>Складає поселення з деталей краю. Ті самі координати завжди дають те саме місце.</summary>
public sealed partial class ModularSiteGrammar
{
    public static readonly string[] Cloths = ["cloth_red", "cloth_blue", "cloth_white", "cloth_yellow", "cloth_green", "cloth_purple"];

    private const int MinRadius = 72, MaxRadius = 86;
    private readonly Dictionary<string, SiteModule> cores, outskirts;
    private readonly Dictionary<string, SiteSpecialization> specializations;
    private readonly Dictionary<string, WaysidePost> posts;
    private readonly Dictionary<string, ToponymPool> toponyms;
    private readonly IReadOnlyList<string> innAdjectives, innNouns;

    public ModularSiteGrammar(RegionLandscapes data)
    {
        cores = data.Cores.ToDictionary(c => c.Id);
        outskirts = data.Outskirts.ToDictionary(o => o.Id);
        specializations = data.Specializations.ToDictionary(s => s.Id);
        posts = data.Posts.ToDictionary(p => p.Id);
        toponyms = data.Toponyms.ToDictionary(t => t.Id);
        (innAdjectives, innNouns) = (data.InnAdjectiveKeys, data.InnNounKeys);
    }

    public SiteModule Core(string id) => cores[id];

    public SiteSpecialization Specialization(string id) => specializations[id];

    public WaysidePost Post(string id) => posts[id];

    public SiteGenome GenomeOf(RegionLandscapeProfile region, SiteSeed seed)
    {
        double Roll(int salt) => Noise.Unit(seed.Column, seed.Row, seed.Seed + salt);
        int Turn(int count) => count == 0 ? 0 : Mod(seed.Column + 3 * seed.Row + Noise.Seed(region.Id), count);

        // Сусіди по рядку й по стовпцю зсуваються на різну кількість кроків, тому головна будівля поруч ніколи не повторюється.
        string core = region.Cores[Turn(region.Cores.Count)];
        SiteConditionState condition = Weighted(region.Conditions, Roll(1));
        PerimeterKind perimeter = region.Perimeters[(int)(Roll(2) * region.Perimeters.Count)];
        if (condition == SiteConditionState.WarFooted && perimeter is PerimeterKind.None or PerimeterKind.Hedge) perimeter = PerimeterKind.Palisade;

        int count = condition is SiteConditionState.Impoverished or SiteConditionState.Sacked ? 3 : 4 + (int)(Roll(3) * 3);
        bool river = seed.Terrain == SiteTerrain.River;
        List<string> around = [.. region.Outskirts.Where(o => river || !outskirts[o].Water)
            .Select((o, i) => (Id: o, Key: Roll(20 + i))).OrderBy(o => o.Key).Take(count).Select(o => o.Id)];
        if (river && region.Outskirts.FirstOrDefault(o => outskirts[o].Water) is { } mill && !around.Contains(mill)) around[0] = mill;

        int first = (int)(Roll(4) * Cloths.Length), second = (first + 1 + (int)(Roll(5) * (Cloths.Length - 1))) % Cloths.Length;
        var heraldry = new SiteHeraldry(Cloths[first], Cloths[second], (int)(Roll(6) * 4), region.Crests[(int)(Roll(7) * region.Crests.Count)]);

        List<string> trades = [];
        if (region.Specializations.Count > 0 && condition != SiteConditionState.Sacked && Roll(8) < 0.7)
        {
            int trade = (int)(Roll(9) * region.Specializations.Count);
            trades.Add(region.Specializations[trade]);
            if (region.Specializations.Count > 2 && Roll(10) < 0.25) trades.Add(region.Specializations[(trade + 1) % region.Specializations.Count]);
        }

        return new SiteGenome(region, seed, core, perimeter, around, heraldry, condition, trades, MinRadius + (int)(Roll(11) * (MaxRadius - MinRadius + 1)));
    }

    /// <summary>Назва села з двох частин.</summary>
    public string SettlementName(RegionLandscapeProfile region, int seed)
    {
        ToponymPool pool = toponyms[region.Toponyms];
        return PlaceName.Compose("wholdworld:wayname-settlement", pool.PrefixKeys[Mod(seed, pool.PrefixKeys.Count)], pool.SuffixKeys[Mod(seed / pool.PrefixKeys.Count, pool.SuffixKeys.Count)]);
    }

    public string InnName(int seed)
        => PlaceName.Compose("wholdworld:wayname-inn", innAdjectives[Mod(seed, innAdjectives.Count)], innNouns[Mod(seed / innAdjectives.Count, innNouns.Count)]);

    internal static int Mod(int value, int count) => (int)((uint)value % (uint)count);

    internal static T Weighted<T>(IEnumerable<KeyValuePair<T, double>> weights, double roll) where T : notnull
    {
        double left = roll * weights.Sum(w => w.Value);
        T last = default!;
        foreach ((T key, double weight) in weights)
        {
            if (weight <= 0) continue;
            last = key;
            left -= weight;
            if (left < 0) break;
        }

        return last;
    }
}
