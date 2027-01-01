using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;

namespace WarhammerOldWorld.Core.Wilderness.Domain;

/// <summary>
/// Легкий запис про місце без креслення. Таких у пам'яті тисячі, тому тут лише числа й посилання на таблиці,
/// а план і блоки рахуються, коли хтось підійде.
/// </summary>
/// <param name="Name">Назва з частин, див. <see cref="PlaceName"/>.</param>
/// <param name="Seed">Числа для граматики.</param>
/// <param name="Danger">0 мирне місце, 5 смертельне.</param>
/// <param name="Genome">Лише в сіл і замків.</param>
public sealed record WaysideSpot(
    string Id, string Name, SiteKind Kind, RegionLandscapeProfile Region, string MaterialCity, SettlementGround Ground, SiteSeed Seed, SiteHeraldry Heraldry,
    int Danger = 0, SiteGenome? Genome = null, WaysidePost? Post = null, WildernessPoi? Poi = null)
{
    public int X => Ground.X;

    public int Z => Ground.Z;

    public int Radius => (int)Ground.Radius;
}

/// <summary>
/// Засіває світ поміж містами. Уздовж трактів села й замки стоять через 4500–5500 блоків, заїзди й пости через 1500–2000,
/// а глушину вкривають дикі місця через 700–1000. Усе виводиться з координат, на диск нічого не пишеться.
/// </summary>
public sealed class WildernessAndCorridorPopulator : ISiteGround
{
    public const int VillageStep = 4900, PostStep = 1320, InnEvery = 3, InlandCell = 5000, WildCell = 850;

    private const int SlotCell = 512, KeptWild = 4096, MaxShift = 480, ShiftStep = 120;

    /// <summary>Біля міської брами стоїть передмістя й села з атласу, тому перша зупинка далі.</summary>
    private const double CityQuiet = 1000;

    private const double VillageGap = 2600, PostGap = 800, PostFromVillage = 420, InlandGap = 1500;
    private const int InlandMargin = 160, WildMargin = 62;

    private readonly OldWorldTerrainEngine land;
    private readonly IReadOnlyList<SettlementSite> settled;
    private readonly RoadNetwork roads;
    private readonly WildernessPois pois;
    private readonly RegionLandscapeProfile[] byProvince;
    private readonly Dictionary<string, SettlementSite[]> materialCities;
    private readonly SettlementSite[] anyCity;
    private readonly List<Slot> slots = [];
    private readonly Dictionary<(int, int), List<Slot>> slotCells = [];
    private readonly Lazy<WaysideSpot?>[] inland;
    private readonly WildEntry?[] wild = new WildEntry?[KeptWild];
    private readonly int inlandSide, inlandFirst;

    /// <param name="land">Рельєф із містами й річками, але без доріг: інакше пошук місця рахував би профіль кожного тракту.</param>
    public WildernessAndCorridorPopulator(OldWorldTerrainEngine land, IReadOnlyList<SettlementSite> settled, RoadNetwork roads, RegionLandscapes landscapes, WildernessPois pois)
    {
        (this.land, this.settled, this.roads, this.pois) = (land, settled, roads, pois);
        Grammar = new ModularSiteGrammar(landscapes);
        byProvince = [.. land.Atlas.Provinces.Select(p => landscapes.Profiles.FirstOrDefault(l => l.Provinces.Contains(p.Id))
            ?? throw new InvalidDataException($"Province '{p.Id}' has no landscape in {RegionLandscapes.FileName}."))];
        materialCities = settled.Where(s => s.IsCity).GroupBy(s => s.StyleId).ToDictionary(g => g.Key, g => g.ToArray());
        // Альбіон не має власних міст, тож бере текстури найближчих.
        anyCity = [.. settled.Where(s => s.IsCity)];
        LaySlots();

        double half = land.Projection.Size;
        inlandFirst = (int)Math.Floor(-half / InlandCell);
        inlandSide = -2 * inlandFirst + 1;
        inland = [.. Enumerable.Range(0, inlandSide * inlandSide).Select(i => new Lazy<WaysideSpot?>(() => FindInland(i % inlandSide + inlandFirst, i / inlandSide + inlandFirst)))];
    }

    public ModularSiteGrammar Grammar { get; }

    /// <summary>Скільки місць заплановано вздовж трактів. Кілька з них можуть випасти через море чи кручі.</summary>
    public int SlotCount => slots.Count;

    /// <summary>Села й пости вздовж трактів.</summary>
    public IEnumerable<WaysideSpot> Corridor => slots.Select(s => s.Spot.Value).OfType<WaysideSpot>();

    /// <summary>Села далеко від доріг.</summary>
    public IEnumerable<WaysideSpot> Inland => inland.Select(c => c.Value).OfType<WaysideSpot>();

    /// <summary>Села й заїзди, про які знають місцеві: дорожній камінь і карта показують їх, а диких місць ні.</summary>
    public IEnumerable<WaysideSpot> KnownNear(double x, double z, double distance)
    {
        IEnumerable<WaysideSpot?> near = slots.Where(s => Closer((s.X, s.Z), x, z, distance + MaxShift)).Select(s => s.Spot.Value);
        for (int cx = CellOf(x - distance, InlandCell); cx <= CellOf(x + distance, InlandCell); cx++)
        {
            for (int cz = CellOf(z - distance, InlandCell); cz <= CellOf(z + distance, InlandCell); cz++) near = near.Append(InlandAt(cx, cz));
        }

        return near.OfType<WaysideSpot>().Where(s => (s.Genome is not null || s.Radius > 24) && Closer((s.X, s.Z), x, z, distance));
    }

    public RegionLandscapeProfile LandscapeAt(double x, double z)
    {
        (double u, double v) = land.Projection.ToMap(x, z);
        return byProvince[Math.Min(land.Rasters.ProvinceIndex(u, v), byProvince.Length - 1)];
    }

    public SettlementGround? GroundAt(double x, double z) => SpotAt(x, z)?.Ground;

    /// <summary>Місце, чий майданчик накриває точку.</summary>
    /// <param name="margin">Скільки додати до майданчика. Для диких місць не більше за запас до краю їхньої клітинки.</param>
    public WaysideSpot? SpotAt(double x, double z, double margin = 0)
    {
        if (slotCells.TryGetValue((CellOf(x, SlotCell), CellOf(z, SlotCell)), out List<Slot>? near))
        {
            foreach (Slot slot in near)
            {
                if (slot.Spot.Value is { } spot && Covers(spot, x, z, margin)) return spot;
            }
        }

        if (InlandAt(CellOf(x, InlandCell), CellOf(z, InlandCell)) is { } hamlet && Covers(hamlet, x, z, margin)) return hamlet;
        return WildAt(CellOf(x, WildCell), CellOf(z, WildCell)) is { } place && Covers(place, x, z, margin) ? place : null;
    }

    /// <summary>Місця, чия забудова може зачепити квадрат.</summary>
    public IReadOnlyList<WaysideSpot> Near(int x0, int z0, int size)
    {
        List<WaysideSpot> found = [];
        void Try(WaysideSpot? spot)
        {
            if (spot is null) return;
            int reach = spot.Radius + 24;
            if (spot.X + reach >= x0 && spot.X - reach < x0 + size && spot.Z + reach >= z0 && spot.Z - reach < z0 + size && !found.Contains(spot)) found.Add(spot);
        }

        foreach ((int cx, int cz) in Cells(SlotCell)) if (slotCells.TryGetValue((cx, cz), out List<Slot>? near)) foreach (Slot slot in near) Try(slot.Spot.Value);
        foreach ((int cx, int cz) in Cells(InlandCell)) Try(InlandAt(cx, cz));
        foreach ((int cx, int cz) in Cells(WildCell)) Try(WildAt(cx, cz));
        return found;

        IEnumerable<(int, int)> Cells(int cell)
        {
            for (int cx = CellOf(x0, cell); cx <= CellOf(x0 + size - 1, cell); cx++) for (int cz = CellOf(z0, cell); cz <= CellOf(z0 + size - 1, cell); cz++) yield return (cx, cz);
        }
    }

    /// <summary>Дике місце клітинки 850×850 або null, якщо тут просто ліс.</summary>
    public WaysideSpot? WildAt(int cx, int cz)
    {
        ref WildEntry? place = ref wild[ModularSiteGrammar.Mod(cx * 73 + cz * 7919, KeptWild)];
        WildEntry? entry = Volatile.Read(ref place);
        if (entry is not null && entry.X == cx && entry.Z == cz) return entry.Spot;
        entry = new WildEntry(cx, cz, FindWild(cx, cz));
        Volatile.Write(ref place, entry);
        return entry.Spot;
    }

    /// <summary>Місце за кодом: карта й команди пам'ятають лише код.</summary>
    public WaysideSpot? Find(string id)
    {
        string[] parts = id.Split('~');
        if (parts.Length == 3 && int.TryParse(parts[1], out int cx) && int.TryParse(parts[2], out int cz))
        {
            return parts[0] switch { "wild" => WildAt(cx, cz), "inland" => InlandAt(cx, cz), _ => null };
        }

        return slots.FirstOrDefault(s => s.Id == id)?.Spot.Value;
    }

    public SettlementPlan PlanOf(WaysideSpot spot) => spot switch
    {
        { Genome: { } genome } => Grammar.Compose(spot.Id, genome),
        { Post: { } post } => Grammar.Compose(spot.Id, post, spot.Seed, spot.Heraldry),
        _ => ModularSiteGrammar.Compose(spot.Id, spot.Poi!, spot.Seed.Seed)
    };

    private WaysideSpot? InlandAt(int cx, int cz)
    {
        (int ix, int iz) = (cx - inlandFirst, cz - inlandFirst);
        return ix < 0 || iz < 0 || ix >= inlandSide || iz >= inlandSide ? null : inland[iz * inlandSide + ix].Value;
    }

    private static bool Covers(WaysideSpot spot, double x, double z, double margin)
    {
        double reach = spot.Ground.Reach + margin;
        return (spot.X - x) * (spot.X - x) + (spot.Z - z) * (spot.Z - z) < reach * reach;
    }

    // ---------- уздовж трактів ----------

    private void LaySlots()
    {
        List<(double X, double Z)> villages = [], posts = [];
        for (int r = 0; r < roads.Roads.Count; r++)
        {
            VectorRoadSpline road = roads.Roads[r];
            if (!road.IsHighway) continue;
            int row = r;
            List<int> own = [];
            int count = (int)Math.Round(road.Length / VillageStep);
            for (int k = 1; k < count; k++) Add(k, road.SampleCount * k / count, true);
            count = (int)Math.Round(road.Length / PostStep);
            for (int k = 1; k < count; k++)
            {
                int sample = road.SampleCount * k / count;
                // Заїзд не стоїть дах у дах із селом: відсуваємо його далі трактом.
                int close = own.FirstOrDefault(v => Math.Abs(v - sample) < PostFromVillage, -1);
                if (close >= 0) sample = close + (sample >= close ? 1 : -1) * (int)PostFromVillage;
                Add(k, sample, false);
            }

            void Add(int k, int sample, bool village)
            {
                (double x, double z) = road.At(sample);
                if (sample < CityQuiet || sample > road.SampleCount - CityQuiet) return;
                // Сусідні тракти часто виходять з однієї брами поруч: одного села там досить.
                if ((village ? villages : posts).Any(p => Closer(p, x, z, village ? VillageGap : PostGap))) return;
                if (!village && villages.Any(p => Closer(p, x, z, PostFromVillage - 60))) return;
                (village ? villages : posts).Add((x, z));
                if (village) own.Add(sample);
                var slot = new Slot($"{road.From}~{road.To}~{(village ? "v" : "p")}{k}", x, z);
                slot.Order = slots.Count;
                slot.Spot = new Lazy<WaysideSpot?>(() => FindRoadside(slot, road, row, k, sample, village));
                slots.Add(slot);
                const double reach = MaxShift + 2 * 90 + 50;
                for (int cx = CellOf(x - reach, SlotCell); cx <= CellOf(x + reach, SlotCell); cx++)
                {
                    for (int cz = CellOf(z - reach, SlotCell); cz <= CellOf(z + reach, SlotCell); cz++)
                    {
                        if (!slotCells.TryGetValue((cx, cz), out List<Slot>? list)) slotCells[(cx, cz)] = list = new(2);
                        list.Add(slot);
                    }
                }
            }
        }
    }

    private WaysideSpot? FindRoadside(Slot slot, VectorRoadSpline road, int row, int k, int sample, bool village, bool cramped = false)
    {
        string id = slot.Id;
        int seed = Noise.Seed(id);
        (double mx, double mz) = road.At(sample);
        RegionLandscapeProfile region = LandscapeAt(mx, mz);
        WaysidePost? post = village ? null : cramped ? region.Posts.Select(Grammar.Post).MinBy(p => p.Radius) : Grammar.Post(k % InnEvery == 2 ? region.Inn : region.Posts[ModularSiteGrammar.Mod(seed, region.Posts.Count)]);
        var draft = new SiteSeed(k, row, seed, SiteTerrain.Plain, 0, 0);
        int radius = post?.Radius ?? Grammar.GenomeOf(region, draft).Radius;
        int favourite = (seed & 1) == 0 ? 1 : -1;
        (double Score, int X, int Z, double Facing, int Sample)? best = null;
        for (int step = 0; step <= (village ? 8 : 5) && best is not { Score: < 7 }; step++)
        {
            int at = sample + (step + 1) / 2 * (step % 2 == 0 ? 1 : -1) * ShiftStep;
            (double x, double z) = road.At(at);
            (double ax, double az) = road.At(at - 8);
            (double bx, double bz) = road.At(at + 8);
            double length = Math.Max(0.01, Math.Sqrt((bx - ax) * (bx - ax) + (bz - az) * (bz - az))), nx = -(bz - az) / length, nz = (bx - ax) / length;
            foreach (int side in (int[])[favourite, -favourite])
            {
                double far = radius + road.Width / 2.0 + 5;
                (int cx, int cz) = ((int)Math.Round(x + nx * side * far), (int)Math.Round(z + nz * side * far));
                if (Survey(cx, cz, radius, village ? 52 : cramped ? 120 : 75) is not { } score || best is { } known && score >= known.Score || Crowded(slot, cx, cz, radius)) continue;
                best = (score, cx, cz, Math.Atan2(z - cz, x - cx), at);
            }
        }

        if (best is not { } place)
        {
            // У тісній ущелині заїзд чи вежа не вмістяться, а стовп стане.
            return village || cramped ? null : FindRoadside(slot, road, row, k, sample, false, true);
        }

        PathProfile path = road.Path;
        double? deck = path.Bridge[place.Sample] ? null : path.Deck[place.Sample];
        SiteSeed own = Read(draft with { Facing = place.Facing }, place.X, place.Z, radius);
        if (village) return Village(id, region, own, place.X, place.Z, deck);

        SiteHeraldry arms = Grammar.GenomeOf(region, own).Heraldry;
        bool inn = post!.Id == region.Inn;
        return new WaysideSpot(id, inn && region.Lawful ? Grammar.InnName(seed) : post.NameKey, SiteKind.Post, region, MaterialCity(region, place.X, place.Z),
            new SettlementGround(id, place.X, place.Z, radius, Base(place.X, place.Z, radius, deck), radius > 24 ? 30 : 18, []), own, arms, Post: post);
    }

    // Дивимося лише на зупинки з меншим номером: так дві сусідні ніколи не чекають одна на одну.
    private bool Crowded(Slot slot, int x, int z, int radius)
        => slotCells.TryGetValue((CellOf(x, SlotCell), CellOf(z, SlotCell)), out List<Slot>? near)
           && near.Any(s => s.Order < slot.Order && s.Spot.Value is { } other && Closer((other.X, other.Z), x, z, other.Radius + radius + 60));

    private WaysideSpot Village(string id, RegionLandscapeProfile region, SiteSeed seed, int x, int z, double? deck)
    {
        SiteGenome genome = Grammar.GenomeOf(region, seed);
        int danger = genome.Condition switch { SiteConditionState.Sacked => 3, SiteConditionState.HiddenCult => 2, _ => 0 } + (region.Lawful ? 0 : 2);
        return new WaysideSpot(id, Grammar.SettlementName(region, ModularSiteGrammar.Mod(seed.Seed / 7, 1 << 20)), SiteKind.Wayside, region, MaterialCity(region, x, z),
            new SettlementGround(id, x, z, genome.Radius, Base(x, z, genome.Radius, deck), 42, Grammar.GroundOf(genome)), seed, genome.Heraldry, danger, genome);
    }

    // ---------- глушина ----------

    private WaysideSpot? FindInland(int cx, int cz)
    {
        int seed = (int)Noise.Hash(cx, cz, 9601);
        for (int attempt = 0; attempt < 4; attempt++)
        {
            (int x, int z) = Scatter(cx, cz, InlandCell, InlandMargin, 9602 + 2 * attempt);
            if (!OnMap(x, z)) continue;
            RegionLandscapeProfile region = LandscapeAt(x, z);
            if (Noise.Unit(cx, cz, 9600) >= region.Inland) return null;
            if (settled.Any(s => Closer((s.X, s.Z), x, z, InlandGap + s.Plan.Radius)) || slots.Any(s => Closer((s.X, s.Z), x, z, InlandGap))) continue;
            var draft = new SiteSeed(cx, cz, seed, SiteTerrain.Plain, Noise.Unit(cx, cz, 9620) * 2 * Math.PI, 0);
            int radius = Grammar.GenomeOf(region, draft).Radius;
            if (Survey(x, z, radius, 34) is null) continue;
            return Village($"inland~{cx}~{cz}", region, Read(draft, x, z, radius), x, z, null);
        }

        return null;
    }

    private WaysideSpot? FindWild(int cx, int cz)
    {
        const double density = 0.9;
        if (Noise.Unit(cx, cz, 9700) >= density) return null;
        int seed = (int)Noise.Hash(cx, cz, 9701);
        for (int attempt = 0; attempt < 3; attempt++)
        {
            (int x, int z) = Scatter(cx, cz, WildCell, WildMargin, 9702 + 2 * attempt);
            if (!OnMap(x, z) || land.HeightAt(x, z) < 2) continue;
            if (settled.Any(s => Closer((s.X, s.Z), x, z, s.Plan.Radius + 90))) return null;
            RegionLandscapeProfile region = LandscapeAt(x, z);
            bool[] fits = Biomes(x, z);
            WildernessPoi[] choice = [.. pois.Pois.Where(p => region.Wild.ContainsKey(p.Id) && fits[(int)p.Biome])];
            if (choice.Length == 0) continue;
            WildernessPoi poi = ModularSiteGrammar.Weighted(choice.Select(p => KeyValuePair.Create(p, region.Wild[p.Id])), Noise.Unit(cx, cz, 9720 + attempt));
            if (Survey(x, z, poi.Radius, poi.Biome == SiteBiome.High ? 30 : 20) is null || Taken(x, z, poi.Radius)) continue;
            string id = $"wild~{cx}~{cz}";
            var genes = new SiteSeed(cx, cz, seed & 0xFFFFFF, SiteTerrain.Plain, 0, 0);
            return new WaysideSpot(id, poi.NameKey, SiteKind.Wild, region, MaterialCity(region, x, z),
                new SettlementGround(id, x, z, poi.Radius, Base(x, z, poi.Radius, null), 18, poi.Ground ?? []), genes, new SiteHeraldry("", "", 0, ""), poi.Danger, Poi: poi);
        }

        return null;
    }

    // Чи стоїть поруч село або заїзд. Дике місце поступається їм.
    private bool Taken(int x, int z, int radius)
    {
        bool Clash(WaysideSpot? spot) => spot is not null && Closer((spot.X, spot.Z), x, z, spot.Ground.Reach + radius + 30);
        return slotCells.TryGetValue((CellOf(x, SlotCell), CellOf(z, SlotCell)), out List<Slot>? near) && near.Any(s => Clash(s.Spot.Value))
               || Clash(InlandAt(CellOf(x, InlandCell), CellOf(z, InlandCell)));
    }

    private bool[] Biomes(int x, int z)
    {
        (double u, double v) = land.Projection.ToMap(x, z);
        double height = land.HeightAt(x, z), forest = land.Rasters.Forest(u, v);
        var fits = new bool[6];
        fits[(int)SiteBiome.Any] = true;
        fits[(int)SiteBiome.Open] = forest < 0.5;
        fits[(int)SiteBiome.Forest] = forest > 0.3;
        fits[(int)SiteBiome.Wet] = land.Rasters.Swamp(u, v) > 0.15 || height < 4;
        fits[(int)SiteBiome.High] = height > 22 || land.Rasters.Ruggedness(u, v) > 0.2;
        fits[(int)SiteBiome.Coast] = Ring(x, z, 70, 8).Any(p => land.HeightAt(p.X, p.Z) < 0);
        return fits;
    }

    // ---------- спільне ----------

    /// <summary>Перепад висот під майданчиком або null, якщо тут вода, дорога, місто чи надто круто.</summary>
    private double? Survey(int x, int z, int radius, double steepest)
    {
        foreach (SettlementSite site in settled)
        {
            if (Closer((site.X, site.Z), x, z, site.Plan.Radius + site.Ground.Skirt + radius + 40)) return null;
        }

        if (roads.Nearest(x, z) is not null || Ring(x, z, radius * 0.6, 8).Any(p => roads.Nearest(p.X, p.Z) is { } hit && hit.Distance < 10)) return null;
        double low = land.HeightAt(x, z), high = low;
        foreach ((double px, double pz) in Ring(x, z, radius * 0.5, 6).Concat(Ring(x, z, radius * 0.95, 10)))
        {
            double height = land.HeightAt(px, pz);
            (low, high) = (Math.Min(low, height), Math.Max(high, height));
            if (low < 0.5 || high - low > steepest) return null;
        }

        return high > 112 ? null : high - low;
    }

    /// <summary>Читає рельєф довкола: де вода, де круча, чи це пагорб.</summary>
    private SiteSeed Read(SiteSeed seed, int x, int z, int radius)
    {
        (double X, double Z)[] ring = [.. Ring(x, z, radius + 30, 16)];
        double[] heights = [.. ring.Select(p => land.HeightAt(p.X, p.Z))];
        int lowest = Array.IndexOf(heights, heights.Min());
        double edge = 2 * Math.PI * lowest / ring.Length, spread = heights.Max() - heights.Min();
        // Угору не будуємо біля самої стелі світу.
        SiteTerrain terrain = heights[lowest] < 0 ? SiteTerrain.River : spread > 20 && heights.Max() < 90 ? SiteTerrain.Cliff : spread > 9 ? SiteTerrain.Hill : SiteTerrain.Plain;
        if (terrain == SiteTerrain.Plain && Noise.Unit(seed.Column, seed.Row, seed.Seed + 12) < 0.3) terrain = SiteTerrain.Hill;
        return seed with { Terrain = terrain, Edge = edge };
    }

    // За краєм карти провінція розтягується без кінця, там уже океан.
    private bool OnMap(double x, double z)
    {
        (double u, double v) = land.Projection.ToMap(x, z);
        return u is > 0.01 and < 0.99 && v is > 0.01 and < 0.99;
    }

    private double Base(int x, int z, int radius, double? deck)
    {
        double height = Ring(x, z, radius * 0.5, 8).Append((x, z)).Average(p => land.HeightAt(p.X, p.Z));
        if (deck is { } road) height = Math.Clamp(height, road - 4, road + 4);
        return Math.Round(Math.Clamp(height, 3, 92));
    }

    private string MaterialCity(RegionLandscapeProfile region, int x, int z)
        => (materialCities.GetValueOrDefault(region.StyleId) ?? anyCity).MinBy(c => (double)(c.X - x) * (c.X - x) + (double)(c.Z - z) * (c.Z - z))!.Id;

    private static (int X, int Z) Scatter(int cx, int cz, int cell, int margin, int salt)
        => (cx * cell + margin + (int)(Noise.Unit(cx, cz, salt) * (cell - 2 * margin)), cz * cell + margin + (int)(Noise.Unit(cx, cz, salt + 1) * (cell - 2 * margin)));

    private static IEnumerable<(double X, double Z)> Ring(double x, double z, double radius, int count)
    {
        for (int i = 0; i < count; i++) yield return (x + Math.Cos(2 * Math.PI * i / count) * radius, z + Math.Sin(2 * Math.PI * i / count) * radius);
    }

    private static bool Closer((double X, double Z) a, double x, double z, double distance) => (a.X - x) * (a.X - x) + (a.Z - z) * (a.Z - z) < distance * distance;

    private static int CellOf(double value, int cell) => (int)Math.Floor(value / cell);

    /// <summary>Запланована зупинка. Точне місце шукаємо, коли воно комусь знадобиться.</summary>
    private sealed class Slot(string id, double x, double z)
    {
        public string Id { get; } = id;

        public double X { get; } = x;

        public double Z { get; } = z;

        public int Order { get; set; }

        public Lazy<WaysideSpot?> Spot { get; set; } = null!;
    }

    private sealed record WildEntry(int X, int Z, WaysideSpot? Spot);
}
