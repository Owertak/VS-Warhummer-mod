using System.Diagnostics;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Settlements.Systems;
using WarhammerOldWorld.Core.Simulation.Domain;
using WarhammerOldWorld.Core.Simulation.Systems;
using WarhammerOldWorld.Core.Systems;
using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Core.Diagnostics;

/// <summary>Перевірки стратегічного шару, особливих місць і картинок карти на живому сервері.</summary>
public sealed class StrategicSelfTest(ICoreAPI api, OldWorldMapSystem map, StrategicSystem strategy)
{
    private const int SimulatedDays = 30;
    private const string MapTexture = "textures/gui/oldworld_strategic_map.png";

    public IEnumerable<(string Name, Func<(bool Ok, string Detail)> Check)> Checks =>
        [("strategic-simulation", CheckSimulation), ("special-sites", CheckSites), ("strategic-map", CheckMapAssets)];

    // Місяць окремого світу: справжній стан сервера перевірка не чіпає.
    private (bool, string) CheckSimulation()
    {
        var engine = new StrategicSimulationEngine(SimulationMap.From(map.Reference.Home), new StrategicState { Seed = 7 });
        var clock = Stopwatch.StartNew();
        for (int hour = 0; hour <= SimulatedDays * 24; hour += 6) engine.AdvanceTo(hour);
        string[] broken = [.. Enum.GetValues<WorldEventType>().Where(t => t != WorldEventType.HistoricBattleMonument && engine.Trigger(t) is null).Select(t => t.ToString())];
        string[] nameless = [.. StrategicSimulationEngine.Events.SelectMany(e => new[] { e.NameKey, e.StartKey, e.EndKey })
            .Concat(StrategicSimulationEngine.Travellers.Select(t => t.NameKey)).Where(k => !Lang.HasTranslation(k, false, false))];
        string[] errors = [.. broken.Select(b => "no place for " + b), .. nameless.Select(n => "no name " + n)];
        bool live = map.World is null || strategy.Engine is not null;
        return errors.Length > 0 || !live || engine.State.Travellers.Count == 0
            ? (false, $"live={live} " + string.Join(',', errors))
            : (true, $"travellers={engine.State.Travellers.Count} events={engine.State.Events.Count} chronicle={engine.State.Chronicle.Count} month={clock.ElapsedMilliseconds}ms");
    }

    private (bool, string) CheckSites()
    {
        SettlementEngine engine = map.Reference.Home.Settlements;
        var resolver = new BlockResolver(api.World);
        List<string> errors = [];
        foreach (SpecialWorldSite site in engine.Catalog.SpecialSites)
        {
            if (engine.Find(site.Id) is not { } built) errors.Add("not placed " + site.Id);
            else errors.AddRange(engine.Blueprint(built).Canvas.Palette.Where(p => p.Length > 0 && resolver.Resolve(p) is null).Select(p => $"{site.Id}: {p}"));
            if (!Lang.HasTranslation(site.LoreKey, false, false)) errors.Add("no lore " + site.Id);
        }

        return errors.Count > 0 ? (false, string.Join(',', errors.Take(8))) : (true, $"sites={engine.Catalog.SpecialSites.Count}");
    }

    private (bool, string) CheckMapAssets()
    {
        string[] icons = [.. StrategicSimulationEngine.Events.Select(e => e.Icon).Concat(StrategicSimulationEngine.Travellers.Select(t => t.Icon))
            .Concat(map.Reference.Home.Settlements.Catalog.SpecialSites.Select(s => "site-" + s.Icon))
            .Concat(map.Reference.Home.Atlas.Cities.Select(c => "crest-" + c.Id)).Concat(StrategicAtlas.FixedIcons).Distinct()];
        HashSet<string> files = TextureFiles();
        string[] missing = [.. icons.Select(i => $"textures/gui/map/{i}.png").Append(MapTexture).Where(path => !files.Contains(path))];
        return missing.Length > 0 ? (false, "missing: " + string.Join(',', missing.Take(8))) : (true, $"icons={icons.Length}");
    }

    // Виділений сервер картинок не вантажить, але файл у моді мусить бути.
    private HashSet<string> TextureFiles() => [.. api.Assets.Origins.SelectMany(o => o.GetAssets(AssetCategory.textures, false)).Select(a => a.Location)
        .Where(l => l.Domain == "wholdworld").Select(l => l.Path)];
}
