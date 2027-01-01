using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Wilderness.Domain;

namespace WarhammerOldWorld.Core.Simulation.Domain;

/// <summary>Нерухоме місце карти. Координати від центру карти.</summary>
public sealed record MapPlace(string Name, string Icon, int X, int Z, MapDetail Detail, int Tier = 0);

public sealed record MapLine(IReadOnlyList<(int X, int Z)> Points, int Width);

/// <summary>Назва моря чи хребта, що лежить на карті без знака.</summary>
public sealed record MapCaption(string Name, int X, int Z, bool Sea);

/// <param name="Strength">0..1.</param>
public sealed record CorruptionZone(double X, double Z, double Radius, double Strength);

/// <summary>Усе на карті, що не рухається: міста, заїзди, мости, тракти, річки, осередки Порчі.</summary>
public sealed record StrategicAtlas(IReadOnlyList<MapPlace> Places, IReadOnlyList<MapLine> Roads, IReadOnlyList<MapLine> Rivers, IReadOnlyList<CorruptionZone> Corruption)
{
    /// <summary>Гірські перевали.</summary>
    public IReadOnlyList<MapLine> Passes { get; init; } = [];

    public IReadOnlyList<MapCaption> Captions { get; init; } = [];

    /// <summary>Рівні знаків міст: столиці видно завжди, менші міста й форти трохи ближче.</summary>
    public const int CapitalTier = 3, TownTier = 2;

    /// <summary>Хребти, що мають підпис. Решта надто дрібні для всієї карти.</summary>
    private static readonly string[] NamedRanges = ["grey_mountains", "black_mountains", "worlds_edge"];

    /// <summary>На стільки блоків лінія може відступити від справжньої: на найбільшому наближенні це п'ять пікселів.</summary>
    private const double RoadTolerance = 10, RiverTolerance = 12;

    /// <summary>Великий ліс зі своїм ім'ям. Підпис видно на будь-якому наближенні, як у міст.</summary>
    public const string WoodIcon = "wood";

    /// <summary>Знаки, яких немає в таблицях подій, загонів і особливих місць.</summary>
    public static readonly IReadOnlyList<string> FixedIcons =
        ["village", "castle", "ruin", "camp", "inn", "tower", "shrine", "hatch", "bridge", "wild", WoodIcon, "skull", "sword", "unknown", "player", "waypoint", "scroll"];

    private const double WorstCorruption = 1.5;

    public static StrategicAtlas Build(ContinentRealm realm)
    {
        SettlementEngine engine = realm.Settlements;
        List<MapPlace> places = [];
        foreach (SettlementSite site in engine.Sites.Where(s => s.Kind is SiteKind.City or SiteKind.Village))
        {
            places.Add(site.IsCity
                ? new MapPlace(site.NameKey, "crest-" + site.Id, site.X, site.Z, MapDetail.Realm, realm.Atlas.FindCity(site.Id)!.Flagship ? CapitalTier : TownTier)
                : new MapPlace(site.NameKey, "village", site.X, site.Z, MapDetail.Roads));
        }

        foreach (AtlasWood wood in realm.Atlas.Woods)
        {
            (double x, double z) = realm.Terrain.Projection.ToBlocks(wood.At[0], wood.At[1]);
            places.Add(new MapPlace(wood.NameKey, WoodIcon, (int)x, (int)z, MapDetail.Realm));
        }

        // Дикі місця (нори, печери, кургани) сюди не потрапляють: їх карта показує лише тому, хто там був.
        places.AddRange(engine.Wilderness.Corridor.Concat(engine.Wilderness.Inland).Where(spot => spot.Poi is null)
            .Select(spot => new MapPlace(spot.Name, IconOf(spot), spot.X, spot.Z, spot.Genome is null ? MapDetail.Wayside : MapDetail.Roads)));
        foreach (VectorRoadSpline road in engine.Roads.Roads) places.AddRange(Bridges(road, realm.Terrain.Hydrology));

        return new StrategicAtlas(
            places,
            [.. engine.Roads.Roads.Select(r => new MapLine(Simplify([.. r.Line.Select(p => (p[0], p[1]))], RoadTolerance), r.Width))],
            [.. realm.Terrain.Hydrology.Courses.Select(c => new MapLine(Simplify(c.Line, RiverTolerance), (int)c.River.Width))],
            [.. CorruptionOf(realm)])
        {
            Passes = [.. realm.Atlas.Passes.Select(p => new MapLine([.. p.Line.Select(Blocks).Select(q => ((int)q.X, (int)q.Z))], (int)p.Width))],
            Captions =
            [
                .. realm.Atlas.Seas.Select(s => Caption(s.NameKey, s.At, true)),
                .. realm.Atlas.Mountains.Where(m => NamedRanges.Contains(m.Id)).Select(m => Caption(m.NameKey, m.Line[m.Line.Count / 2], false))
            ]
        };

        (double X, double Z) Blocks(double[] at) => realm.Terrain.Projection.ToBlocks(at[0], at[1]);

        MapCaption Caption(string name, double[] at, bool sea)
        {
            (double x, double z) = Blocks(at);
            return new MapCaption(name, (int)x, (int)z, sea);
        }
    }

    /// <summary>Алгоритм Рамера-Дугласа-Пойкера: пряма дорога лишається двома точками.</summary>
    public static IReadOnlyList<(int X, int Z)> Simplify(IReadOnlyList<(double X, double Z)> line, double tolerance)
    {
        if (line.Count < 3) return [.. line.Select(Whole)];
        bool[] keep = new bool[line.Count];
        keep[0] = keep[^1] = true;
        var open = new Stack<(int From, int To)>([(0, line.Count - 1)]);
        while (open.TryPop(out (int From, int To) part))
        {
            (double ax, double az) = line[part.From];
            (double bx, double bz) = line[part.To];
            double length = Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az)), worst = tolerance;
            int at = -1;
            for (int i = part.From + 1; i < part.To; i++)
            {
                (double x, double z) = line[i];
                double away = length < 1e-6 ? Math.Sqrt((x - ax) * (x - ax) + (z - az) * (z - az)) : Math.Abs((bx - ax) * (az - z) - (ax - x) * (bz - az)) / length;
                if (away > worst) (worst, at) = (away, i);
            }

            if (at < 0) continue;
            keep[at] = true;
            open.Push((part.From, at));
            open.Push((at, part.To));
        }

        return [.. line.Where((_, i) => keep[i]).Select(Whole)];

        static (int, int) Whole((double X, double Z) p) => ((int)Math.Round(p.X), (int)Math.Round(p.Z));
    }

    /// <summary>Знак місця. Дикі місця користуються тим самим правилом.</summary>
    public static string IconOf(WaysideSpot spot)
    {
        if (spot.Genome is { } genome) return genome.Condition is SiteConditionState.Sacked ? "ruin" : spot.Danger >= 3 ? "camp" : genome.Core.Contains("keep", StringComparison.Ordinal) || genome.Core.Contains("donjon", StringComparison.Ordinal) || genome.Core.Contains("fort", StringComparison.Ordinal) ? "castle" : "village";
        if (spot.Post is { } post)
        {
            return post.Id switch
            {
                "coaching_inn" or "traveller_rest" or "dwarf_waystation" or "mead_hall" => "inn",
                "roadside_shrine" or "stone_cross" or "rune_stone_post" or "stone_ring_post" or "spirit_gate" or "elf_marker_post" or "grave_post" => "shrine",
                "orc_waaagh_camp" or "skull_post" or "scrap_post" => "camp",
                "burrow_post" => "hatch",
                "burnt_post" => "ruin",
                _ => "tower"
            };
        }

        return spot.Poi?.Id switch
        {
            "skaven_hatch" => "hatch",
            "ruined_tower" or "watch_ruin" or "abandoned_farm" or "broken_coach" or "sunken_boat" or "old_mine" => "ruin",
            "bandit_camp" or "beast_camp" or "ogre_camp" or "smugglers" or "goblin_cave" => "camp",
            "ladys_shrine" or "stone_circle" or "ghost_oak" => "shrine",
            "battlefield" => "sword",
            _ when spot.Danger >= 3 => "skull",
            _ => "wild"
        };
    }

    private static IEnumerable<MapPlace> Bridges(VectorRoadSpline road, VectorHydrologySpline rivers)
    {
        bool wet = false;
        for (int i = 0; i < road.SampleCount; i += 8)
        {
            (double x, double z) = road.At(i);
            bool now = rivers.IsRiver(x, z);
            if (now && !wet) yield return new MapPlace("wholdworld:marker-bridge", "bridge", (int)x, (int)z, MapDetail.Wayside);
            wet = now;
        }
    }

    /// <summary>Порча особливого місця. Лише для того, хто його відкрив: пляма на карті видала б точне місце чутки.</summary>
    public static CorruptionZone? CorruptionOf(SpecialWorldSite site, double x, double z, double mapSize)
        => site.Danger >= 4 ? new CorruptionZone(x, z, mapSize * 0.022, site.Danger / 5.0) : null;

    private static IEnumerable<CorruptionZone> CorruptionOf(ContinentRealm realm)
    {
        foreach (AtlasCity city in realm.Atlas.Cities)
        {
            AtlasRegion region = realm.Atlas.RegionOf(realm.Atlas.Province(city.Province));
            if (region.CorruptionRate <= 0) continue;
            (int x, int z) = realm.Terrain.Projection.CenterOf(city);
            yield return new CorruptionZone(x, z, realm.Terrain.Projection.Size * 0.05, Math.Clamp(region.CorruptionRate / WorstCorruption, 0.25, 1));
        }
    }
}
