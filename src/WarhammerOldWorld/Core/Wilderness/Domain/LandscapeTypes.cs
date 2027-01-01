using WarhammerOldWorld.Core.OldWorldMap.Domain;

namespace WarhammerOldWorld.Core.Wilderness.Domain;

/// <summary>Що зараз відбувається з місцем. Від стану залежать мури, будинки й дрібниці на подвір'ї.</summary>
public enum SiteConditionState
{
    Prosperous,
    WarFooted,
    Impoverished,
    Sacked,

    /// <summary>Зовні звичайне село, а під головною будівлею капище.</summary>
    HiddenCult
}

public enum PerimeterKind
{
    None,
    Hedge,
    Palisade,
    Stone,
    Earthwork,
    Moat
}

/// <summary>Рельєф, до якого прилаштовується огорожа: на пагорбі є насип, біля кручі й річки мур розімкнений.</summary>
public enum SiteTerrain
{
    Plain,
    Hill,
    Cliff,
    River
}

/// <summary>Де може стояти дике місце.</summary>
public enum SiteBiome
{
    Any,
    Open,
    Forest,
    Wet,
    High,
    Coast
}

/// <summary>Одна збірка з prefabs.json у складі поселення.</summary>
/// <param name="Keep">Радіус, у якому нічого іншого не ставимо.</param>
/// <param name="At">Відступ від центру: перше число до дороги, друге вздовж неї. Без нього місце обирає граматика.</param>
/// <param name="Water">Стоїть лише біля води.</param>
public sealed record SiteModule(string Id, string Prefab, int Keep, string? NameKey = null, bool Water = false, int[]? At = null);

/// <summary>Вузька справа села: винний маєток, порохова слобода, село-приманка.</summary>
/// <param name="Anchor">Тип якоря, за яким спеціалізацію знайдуть наступні спринти.</param>
public sealed record SiteSpecialization(string Id, string NameKey, IReadOnlyList<SiteModule> Modules, string Anchor);

/// <summary>Назви одного народу: перша частина на другу. Самі частини лежать у файлах мов.</summary>
public sealed record ToponymPool(string Id, IReadOnlyList<string> PrefixKeys, IReadOnlyList<string> SuffixKeys);

/// <param name="Wall">none, low, stone або stakes.</param>
public sealed record WaysidePost(string Id, string NameKey, int Radius, IReadOnlyList<SiteModule> Modules, string Wall);

/// <summary>Обличчя краю: що стоїть у його селах, чим вони захищені й які страхіття живуть поміж ними.</summary>
/// <param name="Cores">Головні будівлі. Сусідні поселення завжди мають різні.</param>
/// <param name="Conditions">Ваги станів.</param>
/// <param name="Inn">Великий заїзд, кожна третя зупинка тракту.</param>
/// <param name="Wild">Ваги диких місць за кодом із wilderness_pois.json.</param>
/// <param name="Inland">Частка клітинок 5000×5000 поза трактами, в яких є поселення.</param>
/// <param name="Lawful">Чи стоять тут дошки контрактів.</param>
public sealed record RegionLandscapeProfile(
    string Id, IReadOnlyList<string> Provinces, string StyleId, string Toponyms, IReadOnlyList<string> Cores, IReadOnlyList<PerimeterKind> Perimeters,
    IReadOnlyList<string> Outskirts, IReadOnlyList<string> Specializations, IReadOnlyDictionary<SiteConditionState, double> Conditions,
    string Inn, IReadOnlyList<string> Posts, IReadOnlyDictionary<string, double> Wild, double Inland, IReadOnlyList<string> Crests,
    string? House = null, bool Lawful = true);

/// <summary>Вміст region_landscapes.json.</summary>
/// <param name="InnAdjectiveKeys">Вивіска заїзду це прикметник та іменник: «Сонний Грифон».</param>
public sealed record RegionLandscapes(
    int Version, IReadOnlyList<string> InnAdjectiveKeys, IReadOnlyList<string> InnNounKeys, IReadOnlyList<ToponymPool> Toponyms, IReadOnlyList<SiteModule> Cores, IReadOnlyList<SiteModule> Outskirts,
    IReadOnlyList<SiteSpecialization> Specializations, IReadOnlyList<WaysidePost> Posts, IReadOnlyList<RegionLandscapeProfile> Profiles)
{
    public const string FileName = "region_landscapes.json";
}

/// <param name="N">Скільки таких збірок розкидати довкола.</param>
public sealed record PoiExtra(string Prefab, int N);

/// <summary>Тип дикого місця: збірка, дрібниці довкола й хто там чатує.</summary>
/// <param name="Encounter">Група ворогів для наступних спринтів, none якщо місце мирне.</param>
public sealed record WildernessPoi(
    string Id, string NameKey, string Prefab, int Keep, int Radius, SiteBiome Biome, int Danger, string Encounter, IReadOnlyList<PoiExtra> Extras,
    IReadOnlyList<GroundOp>? Ground = null);

/// <summary>Вміст wilderness_pois.json.</summary>
public sealed record WildernessPois(int Version, IReadOnlyList<WildernessPoi> Pois)
{
    public const string FileName = "wilderness_pois.json";
}

/// <summary>Герб місця: два кольори щита, поділ і фігура. Кольори це полотна з набору блоків.</summary>
/// <param name="Division">0 навпіл, 1 поясом, 2 скосом, 3 четвертями.</param>
public sealed record SiteHeraldry(string Field, string Second, int Division, string Crest);

/// <summary>Назва, складена з частин: «ключ|ключ|ключ». Перший ключ це шаблон, решта його підстановки.</summary>
public static class PlaceName
{
    private const char Separator = '|';

    public static string Compose(params string[] keys) => string.Join(Separator, keys);

    /// <summary>Усі ключі локалізації, з яких складено назву.</summary>
    public static string[] Keys(string name) => name.Split(Separator);

    /// <param name="translate">Повертає текст ключа з підстановками.</param>
    public static string Resolve(string name, Func<string, object[], string> translate)
    {
        string[] keys = Keys(name);
        return translate(keys[0], [.. keys.Skip(1).Select(k => (object)translate(k, []))]);
    }
}
