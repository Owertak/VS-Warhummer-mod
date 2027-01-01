using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Wilderness.Domain;

/// <summary>Підбір місць для особливих пам'яток і лік засіяної глушини.</summary>
internal static class SiteProbe
{
    public static void Find(SettlementEngine engine, string id, double u, double v, int radius, string kind, string province)
    {
        OldWorldTerrainEngine land = engine.Terrain;
        (double x0, double z0) = land.Projection.ToBlocks(u, v);
        double best = double.MaxValue;
        string text = "";
        for (int ring = 0; ring <= 28; ring++)
        {
            for (int i = 0; i < Math.Max(1, ring * 6); i++)
            {
                double angle = 2 * Math.PI * i / Math.Max(1, ring * 6), x = Math.Round(x0 + Math.Cos(angle) * ring * 130), z = Math.Round(z0 + Math.Sin(angle) * ring * 130);
                double reach = radius + 50, nearest = 999;
                int turn = 0;
                if (!land.ProvinceAt(x, z).Id.StartsWith(province, StringComparison.Ordinal)) continue;
                if (engine.Sites.Any(s => s.Id != id && Math.Sqrt((s.X - x) * (s.X - x) + (s.Z - z) * (s.Z - z)) < s.Plan.Radius + s.Ground.Skirt + reach + 120)) continue;
                double[] heights = [.. Enumerable.Range(0, 24).Select(k => (A: k * Math.PI / 4, R: reach * (1 + k / 8) / 3)).Select(p => Look(x + Math.Cos(p.A) * p.R, z + Math.Sin(p.A) * p.R)).Append(Look(x, z))];
                double low = heights.Min(), high = heights.Max(), mean = heights.Average(), score = ring * 1.2;
                bool road = nearest < radius + 16;
                if (road) continue;
                switch (kind)
                {
                    case "sea": if (high > -4) continue; score += Math.Abs(mean + 12); break;
                    case "high": if (low < 20) continue; score += Math.Abs(mean - 72) * 1.5 + (high - low) * 0.3; break;
                    case "wet": if (low < 1) continue; score += (high - low) * 2 + mean - 40 * land.Rasters.Swamp(land.Projection.ToMap(x, z).U, land.Projection.ToMap(x, z).V); break;
                    case "road": if (low < 2 || Beside(x, z, radius) is not { } gap) continue; turn = gap.Turn; score += (high - low) + gap.Gap * 3; break;
                    default: if (low < 3) continue; score += (high - low) * 1.5; break;
                }

                if (score >= best) continue;
                best = score;
                (double bu, double bv) = land.Projection.ToMap(x, z);
                text = FormattableString.Invariant($"\"{id}\": [{bu:0.000000}, {bv:0.000000}, {turn}]") + $" // score={score:0} mean={mean:0} spread={high - low:0} shift={ring * 130} {land.ProvinceAt(x, z).Id}";

                double Look(double px, double pz)
                {
                    if (engine.Roads.Nearest(px, pz) is { } hit) nearest = Math.Min(nearest, Math.Sqrt((px - x) * (px - x) + (pz - z) * (pz - z)));
                    return land.Hydrology.Carve(px, pz, land.Natural(px, pz));
                }
            }
        }

        if (kind == "road") text += $" deck={Deck()}";
        Console.WriteLine(text.Length > 0 ? text : id + " NOT FOUND");

        double Deck()
        {
            (double X, double Z) at = land.Projection.ToBlocks(u, v);
            return Enumerable.Range(-60, 120).SelectMany(i => Enumerable.Range(-60, 120).Select(j => engine.Roads.DeckNear(at.X + i * 24, at.Z + j * 24))).Where(d => d is { Weight: > 0.9 }).Min(d => d!.Value.Deck);
        }

        // Відстань від краю майданчика на півдні до тракту: колоси мають дивитися просто на перевал.
        (double Gap, int Turn)? Beside(double x, double z, int r)
        {
            for (int d = r + 20; d < r + 60; d += 2)
            {
                for (int t = 0; t < 4; t++)
                {
                    (int dx, int dz) = t switch { 0 => (0, 1), 1 => (-1, 0), 2 => (0, -1), _ => (1, 0) };
                    if (engine.Roads.Nearest(x + dx * d, z + dz * d) is { Distance: < 3 }) return (Math.Abs(d - r - 24) / 8.0, t);
                }
            }

            return null;
        }
    }

    public static void Count(SettlementEngine engine)
    {
        var clock = System.Diagnostics.Stopwatch.StartNew();
        WaysideSpot[] corridor = [.. engine.Wilderness.Corridor];
        Console.WriteLine($"slots {engine.Wilderness.SlotCount} -> {corridor.Length} in {clock.ElapsedMilliseconds} ms: {string.Join(' ', corridor.GroupBy(s => s.Kind).Select(g => $"{g.Key}={g.Count()}"))}");
        foreach (VectorRoadSpline road in engine.Roads.Roads.Where(r => r.IsHighway && r.Length is > 19000 and < 27000))
        {
            string prefix = $"{road.From}~{road.To}~";
            (int v, int p) = (corridor.Count(s => s.Id.StartsWith(prefix + "v")), corridor.Count(s => s.Id.StartsWith(prefix + "p")));
            Console.Write($"{road.From}-{road.To} {road.Length / 1000:0.0}k {v}/{p}{(v < 4 || p < 12 ? " !" : "")}; ");
        }

        Console.WriteLine();
        clock.Restart();
        WaysideSpot[] inland = [.. engine.Wilderness.Inland];
        Console.WriteLine($"inland {inland.Length} in {clock.ElapsedMilliseconds} ms");
        clock.Restart();
        WaysideSpot?[] wild = [.. Enumerable.Range(-60, 120).SelectMany(x => Enumerable.Range(-60, 120).Select(z => engine.Wilderness.WildAt(x, z)))];
        Console.WriteLine($"wild {wild.Count(w => w is not null)} of {wild.Length} in {clock.ElapsedMilliseconds} ms");
        foreach (IGrouping<string, WaysideSpot> group in corridor.Concat(inland).Where(s => s.Genome is not null).GroupBy(s => s.Region.Id))
        {
            Console.WriteLine($"  {group.Key}: {group.Count()} unique={group.Select(s => s.Genome!.Signature).Distinct().Count()} terrain={string.Join(',', group.GroupBy(s => s.Seed.Terrain).Select(g => $"{g.Key}{g.Count()}"))} {group.First().Id}");
        }

        foreach (IGrouping<string, WaysideSpot?> group in wild.Where(w => w is not null).GroupBy(w => w!.Poi!.Id).OrderByDescending(g => g.Count())) Console.Write($"{group.Key}={group.Count()} ({group.First()!.Id}) ");
        Console.WriteLine();
    }
}
