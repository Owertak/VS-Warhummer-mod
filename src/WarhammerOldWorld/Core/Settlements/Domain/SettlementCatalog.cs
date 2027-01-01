using WarhammerOldWorld.Core.Domain.Data;
using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Core.Settlements.Domain;

/// <summary>Усі креслення континенту з JSON: стилі, збірки, фігури, типи будинків, плани міст і сіл.</summary>
public sealed class SettlementCatalog
{
    public const string SharedFolder = "settlements/";
    private const string CommonStyle = "common";
    private readonly Dictionary<string, SettlementStyle> styles;
    private readonly Dictionary<string, Prefab> prefabs;
    private readonly Dictionary<string, Figure> figures;
    private readonly Dictionary<string, HouseType> houses;

    /// <param name="read">Читає файл за шляхом відносно worldgen/.</param>
    /// <param name="list">Перелічує файли теки відносно worldgen/.</param>
    /// <param name="continentFolder">Тека континенту зі скісною рискою в кінці.</param>
    public SettlementCatalog(Func<string, byte[]> read, Func<string, IEnumerable<string>> list, string continentFolder)
    {
        SettlementStyle[] all = [.. Table<SettlementStyle>("styles.json")];
        SettlementStyle common = all.First(s => s.Id == CommonStyle);
        styles = all.ToDictionary(s => s.Id, s => s with { Blocks = Merge(common.Blocks, s.Blocks) });
        prefabs = Table<Prefab>("prefabs.json").ToDictionary(p => p.Id);
        figures = Table<Figure>("figures.json").ToDictionary(f => f.Id);
        houses = Table<HouseType>("houses.json").ToDictionary(h => h.Id);
        Cities = Plans(continentFolder + "cities");
        Villages = Plans(SharedFolder + "villages");
        SpecialPlans = Plans(continentFolder + SpecialWorldSites.PlansFolder);
        Landscapes = GameData.ParseObject<RegionLandscapes>(read(continentFolder + RegionLandscapes.FileName));
        Pois = GameData.ParseObject<WildernessPois>(read(continentFolder + WildernessPois.FileName));
        SpecialSites = GameData.ParseObject<SpecialWorldSites>(read(continentFolder + SpecialWorldSites.FileName)).Sites;

        IReadOnlyList<T> Table<T>(string file) => GameData.Parse<T>(new MemoryStream(read(SharedFolder + file)));

        Dictionary<string, SettlementPlan> Plans(string folder) => list(folder).Where(f => f.EndsWith(".json", StringComparison.Ordinal))
            .Select(f => GameData.ParseObject<SettlementPlan>(read(f))).ToDictionary(p => p.Id);
    }

    public IReadOnlyDictionary<string, SettlementPlan> Cities { get; }

    /// <summary>Типи сіл за кодом архетипу з атласу.</summary>
    public IReadOnlyDictionary<string, SettlementPlan> Villages { get; }

    /// <summary>Креслення особливих місць за кодом файла.</summary>
    public IReadOnlyDictionary<string, SettlementPlan> SpecialPlans { get; }

    public IReadOnlyList<SpecialWorldSite> SpecialSites { get; }

    /// <summary>З чого складаються села кожного краю.</summary>
    public RegionLandscapes Landscapes { get; }

    public WildernessPois Pois { get; }

    public IEnumerable<SettlementStyle> Styles => styles.Values.Where(s => s.Id != CommonStyle);

    public SettlementStyle Style(string id) => Find(styles, id, "style");

    public Prefab Prefab(string id) => Find(prefabs, id, "prefab");

    public Figure Figure(string id) => Find(figures, id, "figure");

    public HouseType House(string id) => Find(houses, id, "house type");

    private static T Find<T>(Dictionary<string, T> items, string id, string kind)
        => items.TryGetValue(id, out T? item) ? item : throw new KeyNotFoundException($"There is no {kind} '{id}'.");

    private static Dictionary<string, string> Merge(IReadOnlyDictionary<string, string> common, IReadOnlyDictionary<string, string> own)
    {
        var blocks = new Dictionary<string, string>(common);
        foreach ((string role, string code) in own) blocks[role] = code;
        return blocks;
    }
}
