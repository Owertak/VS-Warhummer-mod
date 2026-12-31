using Vintagestory.API.Common;
using Vintagestory.API.Config;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Settlements.Systems;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Diagnostics;

/// <summary>Перевірки карти й поселень на живому сервері: ті, що потребують справжніх блоків гри.</summary>
public sealed class AtlasSelfTest(ICoreAPI api, OldWorldMapSystem map)
{
    private const int LeastBlocks = 35;

    /// <summary>Міста різних народів. Решту креслень перевіряють тести: тут важить час відповіді сервера.</summary>
    private static readonly string[] KeyCities =
        ["altdorf", "karaz_a_karak", "drakenhof", "skavenblight", "kislev", "couronne", "bay_of_blades", "oak_of_ages", "miragliano", "black_crag"];

    public IEnumerable<(string Name, Func<(bool Ok, string Detail)> Check)> Checks =>
        [("old-world-atlas", CheckAtlas), ("old-world-blocks", CheckBlocks), ("old-world-ports", CheckPorts), ("old-world-blueprints", CheckBlueprints)];

    private (bool, string) CheckAtlas()
    {
        WarhammerWorld world = map.Reference;
        SettlementSite[] sites = [.. world.Sites];
        string[] overlaps = [.. from a in sites from b in sites
            where string.CompareOrdinal(a.Id, b.Id) < 0 && Distance(a, b) < a.Plan.Radius + b.Plan.Radius select $"{a.Id}+{b.Id}"];
        string[] nameless = [.. world.Realms.SelectMany(r => r.Atlas.NameKeys).Concat(sites.SelectMany(s => s.Plan.UniqueLandmarks.Select(l => l.NameKey!)))
            .Distinct().Where(key => !Lang.HasTranslation(key, false, false))];
        string[] errors = [.. overlaps.Select(o => "overlap " + o), .. nameless.Select(n => "no name " + n), .. world.Realms.SelectMany(r => r.Settlements.Roads.CutOff).Select(c => "no road to " + c)];
        return errors.Length > 0
            ? (false, string.Join(',', errors.Take(8)))
            : (true, $"cities={sites.Count(s => s.IsCity)} villages={sites.Count(s => !s.IsCity)} terrain={(map.World is null ? "vanilla" : map.World.Size.ToString())}");
    }

    private (bool, string) CheckBlocks()
    {
        Block[] own = [.. api.World.Blocks.Where(b => b.Code?.Domain == "wholdworld" && b.Id != 0)];
        int families = own.Select(b => b.FirstCodePart()).Distinct().Count();
        string[] missing = [.. map.Reference.Realms.SelectMany(r => r.Settlements.Sites.Select(s => r.Settlements.MaterialsOf(s))).SelectMany(m => m.AllCodes())
            .Distinct().Where(code => code != "air" && api.World.GetBlock(new AssetLocation(code)) is null)];
        return missing.Length > 0 || families < LeastBlocks
            ? (false, $"families={families} missing: " + string.Join(',', missing.Take(8)))
            : (true, $"families={families} variants={own.Length}");
    }

    private (bool, string) CheckPorts()
    {
        List<string> errors = [];
        int ports = 0;
        foreach (ContinentRealm realm in map.Reference.Realms)
        {
            foreach (AtlasCity city in realm.Atlas.Cities.Where(c => c.PortSide is not null))
            {
                ports++;
                SettlementSite site = realm.Settlements.Find(city.Id)!;
                SettlementAnchor[] anchors = realm.Settlements.ShipyardsOf(site);
                if (anchors.Length == 0) errors.Add($"{city.Id} has no shipyard");
                if (anchors.Any(a => !realm.Settlements.IsAfloat(site, a))) errors.Add($"{city.Id} has a shipyard on dry land");
            }
        }

        return errors.Count > 0 ? (false, string.Join(',', errors)) : (true, $"ports={ports}");
    }

    private (bool, string) CheckBlueprints()
    {
        SettlementEngine engine = map.Reference.Home.Settlements;
        var resolver = new BlockResolver(api.World);
        string[] unknown = [.. KeyCities.SelectMany(id => engine.Blueprint(engine.Find(id)!).Canvas.Palette)
            .Distinct().Where(code => code.Length > 0 && resolver.Resolve(code) is null)];
        return unknown.Length > 0 ? (false, "unknown blocks: " + string.Join(',', unknown.Take(8))) : (true, $"cities={KeyCities.Length}");
    }

    private static double Distance(SettlementSite a, SettlementSite b)
        => Math.Sqrt((double)(a.X - b.X) * (a.X - b.X) + (double)(a.Z - b.Z) * (a.Z - b.Z));
}
