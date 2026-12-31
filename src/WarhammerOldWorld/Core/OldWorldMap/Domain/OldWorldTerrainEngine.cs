namespace WarhammerOldWorld.Core.OldWorldMap.Domain;

/// <summary>
/// Висота землі в будь-якій точці Старого Світу, у блоках над рівнем моря. Нуль лежить урівень із водою.
/// Лише формули від координат: чанки можна рахувати в будь-якому порядку й потоці, стики завжди сходяться.
/// </summary>
public sealed class OldWorldTerrainEngine
{
    /// <summary>Найвища дозволена земля: над нею ще мають уміститися вежі, бо світ заввишки 256.</summary>
    public const double MaxHeight = 122;

    private readonly bool[] broken, settledSteppe;
    private readonly IReadOnlyList<SettlementGround> settlements;
    private readonly IRoadGround? roads;
    private readonly Dictionary<(int, int), List<SettlementGround>> settlementCells = [];
    private const int SettlementCell = 256;

    public OldWorldTerrainEngine(OldWorldAtlas atlas, OldWorldRasters rasters, MapProjection projection, OldWorldHydrologyEngine hydrology)
        : this(atlas, rasters, projection, hydrology, [])
    {
    }

    private OldWorldTerrainEngine(OldWorldAtlas atlas, OldWorldRasters rasters, MapProjection projection, OldWorldHydrologyEngine hydrology,
        IReadOnlyList<SettlementGround> settlements, IRoadGround? roads = null)
    {
        (Atlas, Rasters, Projection, Hydrology, this.settlements, this.roads) = (atlas, rasters, projection, hydrology, settlements, roads);
        broken = [.. atlas.Provinces.Select(p => atlas.RegionOf(p).Relief == ReliefKind.Broken)];
        settledSteppe = [.. atlas.Provinces.Select(p => atlas.RegionOf(p).Relief is ReliefKind.Steppe or ReliefKind.Swamp)];
        foreach (SettlementGround ground in settlements)
        {
            for (int cx = CellOf(ground.X - ground.Reach); cx <= CellOf(ground.X + ground.Reach); cx++)
            {
                for (int cz = CellOf(ground.Z - ground.Reach); cz <= CellOf(ground.Z + ground.Reach); cz++)
                {
                    if (!settlementCells.TryGetValue((cx, cz), out List<SettlementGround>? list)) settlementCells[(cx, cz)] = list = [];
                    list.Add(ground);
                }
            }
        }
    }

    public OldWorldAtlas Atlas { get; }

    public OldWorldRasters Rasters { get; }

    public MapProjection Projection { get; }

    public OldWorldHydrologyEngine Hydrology { get; }

    public IReadOnlyList<SettlementGround> Settlements => settlements;

    /// <summary>Той самий рельєф, але з підготовленими майданчиками поселень.</summary>
    public OldWorldTerrainEngine WithSettlements(IReadOnlyList<SettlementGround> grounds) => new(Atlas, Rasters, Projection, Hydrology, grounds);

    /// <summary>Той самий рельєф із насипами й виїмками під трактами.</summary>
    public OldWorldTerrainEngine WithRoads(IRoadGround field) => new(Atlas, Rasters, Projection, Hydrology, settlements, field);

    public AtlasProvince ProvinceAt(double x, double z)
    {
        (double u, double v) = Projection.ToMap(x, z);
        return Atlas.Provinces[Math.Min(Rasters.ProvinceIndex(u, v), Atlas.Provinces.Count - 1)];
    }

    /// <summary>Остаточна висота землі: природа, майданчики поселень, річки й зміни ґрунту в містах.</summary>
    public double HeightAt(double x, double z)
    {
        double height = Natural(x, z);
        SettlementGround? site = SettlementAt(x, z);
        double weight = site?.WeightAt(x, z) ?? 0;
        if (weight > 0) height = Noise.Lerp(height, site!.BaseHeight, weight);
        height = Hydrology.Carve(x, z, height);
        if (weight > 0 && site!.Ops.Count > 0)
        {
            double shaped = height;
            foreach (GroundOp op in site.Ops) shaped = op.Apply(x - site.X, z - site.Z, shaped, site.BaseHeight);
            height = Noise.Lerp(height, shaped, weight);
        }

        if (roads?.DeckNear(x, z) is { } road && road.Weight > 0) height = Noise.Lerp(height, road.Deck, road.Weight * (1 - weight));
        return Math.Min(height, MaxHeight);
    }

    /// <summary>Поселення, чий майданчик накриває точку.</summary>
    public SettlementGround? SettlementAt(double x, double z)
    {
        if (!settlementCells.TryGetValue((CellOf(x), CellOf(z)), out List<SettlementGround>? near)) return null;
        SettlementGround? best = null;
        double bestWeight = 0;
        foreach (SettlementGround ground in near)
        {
            double weight = ground.WeightAt(x, z);
            if (weight > bestWeight) (best, bestWeight) = (ground, weight);
        }

        return best;
    }

    /// <summary>Рельєф без поселень і річок.</summary>
    public double Natural(double x, double z)
    {
        (double u, double v) = Projection.ToMap(x, z);
        double height = Rasters.Height(u, v), rugged = Rasters.Ruggedness(u, v), swamp = Rasters.Swamp(u, v);
        int province = Math.Min(Rasters.ProvinceIndex(u, v), broken.Length - 1);

        // Дрібний рельєф, якого не видно на карті: складки лугів і відроги гір. На березі він згасає.
        double shore = Noise.Smooth(0, 8, Math.Abs(height));
        double meadow = Noise.Fbm(x / 48, z / 48, 6001, 3) * (settledSteppe[province] ? 0.8 : 1.5) * (1 - swamp * 0.6);
        height += meadow * shore;
        if (rugged > 0.05 && height > 0)
        {
            double crest = Noise.Ridged(x / 74, z / 74, 6101, 4) - 0.45;
            height += crest * 26 * rugged * Noise.Smooth(3, 26, height);
        }

        if (broken[province] && height > 4) height += Spires(x, z) * Noise.Smooth(4, 12, height);
        return Math.Min(height, MaxHeight);
    }

    /// <summary>Базальтові й обсидіанові шпилі Пусток: по одному на клітинку, і то не в кожній.</summary>
    private static double Spires(double x, double z)
    {
        const int cell = 84;
        int cx = (int)Math.Floor(x / cell), cz = (int)Math.Floor(z / cell);
        if (Noise.Unit(cx, cz, 6201) > 0.3) return 0;
        double px = (cx + 0.3 + 0.4 * Noise.Unit(cx, cz, 6202)) * cell, pz = (cz + 0.3 + 0.4 * Noise.Unit(cx, cz, 6203)) * cell;
        double radius = 5 + 8 * Noise.Unit(cx, cz, 6204), tall = 14 + 30 * Noise.Unit(cx, cz, 6205);
        double distance = Math.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz)) + Noise.Perlin(x / 6, z / 6, 6206) * 1.5;
        return distance >= radius ? 0 : tall * Math.Pow(1 - distance / radius, 0.8);
    }

    private static int CellOf(double value) => (int)Math.Floor(value / SettlementCell);
}
