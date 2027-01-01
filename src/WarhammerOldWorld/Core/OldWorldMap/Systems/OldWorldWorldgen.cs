using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using Vintagestory.ServerMods.NoObf;
using WarhammerOldWorld.Core.OldWorldMap.Domain;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Settlements.Systems;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.OldWorldMap.Systems;

/// <summary>
/// Підміняє у стандартній генерації гри рельєф і породи на карту Старого Світу. Печери, ґрунт, руди,
/// рослини й тварини лишаються ванільні: вони самі підлаштовуються під наш рельєф, клімат і породи.
/// </summary>
public sealed class OldWorldWorldgen
{
    private const string WorldType = "standard";
    private const int Chunk = 32;

    /// <summary>Наскільки далі за забудову не пускати ванільні руїни, ставки й печери.</summary>
    private const double SettlementMargin = 24;

    /// <summary>У скільки разів Крайсвітні гори багатші на залізо й золото.</summary>
    private const double DwarfOreFactor = 1.9;

    private const string DwarfRegion = "karaz_ankor";

    /// <summary>Генератори, яким нема чого робити посеред міста.</summary>
    private static readonly HashSet<string> OutsideSettlements =
    [
        "GenCaves", "GenStructures", "GenPonds", "GenHotSprings", "GenDungeons", "GenVegetationAndPatches", "GenRivulets", "GenStoryStructures"
    ];

    private readonly ICoreServerAPI api;
    private readonly OldWorldMapSystem map;
    private readonly SettlementWorldgen settlements;
    private readonly Dictionary<string, int> rocks = [];
    private GlobalConfig blocks = null!;
    private int gravel, sand;

    private OldWorldWorldgen(ICoreServerAPI api, OldWorldMapSystem map)
    {
        (this.api, this.map) = (api, map);
        settlements = new SettlementWorldgen(api, map);
    }

    private WarhammerWorld World => map.World!;

    private static int SeaLevel => TerraGenConfig.seaLevel;

    public static void Start(ICoreServerAPI api, OldWorldMapSystem map)
    {
        var worldgen = new OldWorldWorldgen(api, map);
        api.Event.InitWorldGenerator(worldgen.Install, WorldType);
    }

    // На цю мить усі моди вже зареєстрували свої кроки, а гра читає списки заново для кожного чанка.
    private void Install()
    {
        if (map.World is null) return;
        blocks = GlobalConfig.GetInstance(api);
        foreach (string rock in World.Realms.SelectMany(r => r.Strata.Rocks).Distinct())
        {
            rocks[rock] = api.World.GetBlock(new AssetLocation("game", "rock-" + rock))?.Id ?? blocks.defaultRockId;
        }

        gravel = api.World.GetBlock(new AssetLocation("game", "gravel-granite"))?.Id ?? blocks.defaultRockId;
        sand = api.World.GetBlock(new AssetLocation("game", "sand-sandstone"))?.Id ?? gravel;

        IWorldGenHandler handlers = api.Event.GetRegisteredWorldGenHandlers(WorldType);
        List<ChunkColumnGenerationDelegate> terrain = handlers.OnChunkColumnGen[(int)EnumWorldGenPass.Terrain];
        terrain.RemoveAll(h => NameOf(h) is "GenTerra" or "GenRockStrataNew");
        terrain.Insert(0, GenerateTerrain);
        terrain.Add(RestoreWater);
        foreach (List<ChunkColumnGenerationDelegate>? pass in handlers.OnChunkColumnGen)
        {
            for (int i = 0; i < (pass?.Count ?? 0); i++)
            {
                ChunkColumnGenerationDelegate original = pass![i];
                if (OutsideSettlements.Contains(NameOf(original))) pass[i] = request => { if (!IsSettled(request)) original(request); };
            }
        }

        List<ChunkColumnGenerationDelegate> vegetation = handlers.OnChunkColumnGen[(int)EnumWorldGenPass.Vegetation];
        int light = vegetation.FindIndex(h => NameOf(h) == "GenLightSurvival");
        vegetation.Insert(light < 0 ? vegetation.Count : light, settlements.Generate);
        handlers.OnMapRegionGen.Add(ShapeRegion);
    }

    private static string NameOf(Delegate handler) => handler.Target?.GetType().Name ?? handler.Method.DeclaringType?.Name ?? "";

    private bool IsSettled(IChunkColumnGenerateRequest request)
    {
        (double x, double z) = map.ToMapCoordinates(request.ChunkX * Chunk + Chunk / 2, request.ChunkZ * Chunk + Chunk / 2);
        return World.SettlementAt(x, z, SettlementMargin) is not null;
    }

    private void GenerateTerrain(IChunkColumnGenerateRequest request)
    {
        IServerChunk[] chunks = request.Chunks;
        foreach (IServerChunk chunk in chunks) chunk.Data.ClearBlocksAndPrepare();
        IMapChunk mapChunk = chunks[0].MapChunk;
        chunks[0].Data.SetBlockBulk(0, Chunk, Chunk, blocks.mantleBlockId);
        (double mapX, double mapZ) = map.ToMapCoordinates(request.ChunkX * Chunk, request.ChunkZ * Chunk);
        double[] cold = ChunkTemperatures(mapX, mapZ);
        int highest = 0;
        for (int z = 0; z < Chunk; z++)
        {
            for (int x = 0; x < Chunk; x++)
            {
                int column = z * Chunk + x, top = TopOf(mapX + x, mapZ + z, chunks.Length * Chunk);
                int y = top;
                foreach (RockLayer layer in World.NearestRealm(mapX + x, mapZ + z).Strata.LayersAt(mapX + x, mapZ + z))
                {
                    int rock = rocks[layer.Rock];
                    for (int bottom = Math.Max(1, y - layer.Thickness + 1); y >= bottom; y--) ChunkWrite.Block(chunks[y / Chunk].Data, y % Chunk * Chunk * Chunk + column, rock);
                    if (y < 1) break;
                }

                FillWater(chunks, column, top, mapX + x, mapZ + z, Lerp(cold, x, z));
                mapChunk.WorldGenTerrainHeightMap[column] = (ushort)top;
                mapChunk.RainHeightMap[column] = (ushort)Math.Max(top, SeaLevel - 1);
                highest = Math.Max(highest, Math.Max(top, SeaLevel - 1));
            }
        }

        mapChunk.YMax = (ushort)highest;
    }

    // У сухих краях ваніль засипає мілку воду ґрунтом. Наші річки й гавані мають лишитися водою.
    private void RestoreWater(IChunkColumnGenerateRequest request)
    {
        IServerChunk[] chunks = request.Chunks;
        IMapChunk mapChunk = chunks[0].MapChunk;
        (double mapX, double mapZ) = map.ToMapCoordinates(request.ChunkX * Chunk, request.ChunkZ * Chunk);
        double[]? cold = null;
        for (int column = 0; column < Chunk * Chunk; column++)
        {
            if (mapChunk.WorldGenTerrainHeightMap[column] >= SeaLevel + 1) continue;
            int x = column % Chunk, z = column / Chunk, top = TopOf(mapX + x, mapZ + z, chunks.Length * Chunk);
            int above = top + 1;
            if (above >= SeaLevel || chunks[above / Chunk].Data.GetBlockIdUnsafe(above % Chunk * Chunk * Chunk + column) == 0) continue;
            for (int y = above; y < SeaLevel; y++) ChunkWrite.Block(chunks[y / Chunk].Data, y % Chunk * Chunk * Chunk + column, 0);
            ChunkWrite.Block(chunks[top / Chunk].Data, top % Chunk * Chunk * Chunk + column, SeaLevel - top < 5 ? sand : gravel);
            cold ??= ChunkTemperatures(mapX, mapZ);
            FillWater(chunks, column, top, mapX + x, mapZ + z, Lerp(cold, x, z));
            mapChunk.WorldGenTerrainHeightMap[column] = (ushort)top;
            mapChunk.RainHeightMap[column] = (ushort)(SeaLevel - 1);
        }
    }

    private void FillWater(IServerChunk[] chunks, int column, int top, double x, double z, double temperature)
    {
        if (top >= SeaLevel - 1) return;
        int water = World.IsSaltWater(x, z) ? blocks.saltWaterBlockId : blocks.waterBlockId;
        for (int y = top + 1; y < SeaLevel; y++) chunks[y / Chunk].Data.SetFluid(y % Chunk * Chunk * Chunk + column, water);
        if (temperature + Noise.Fbm(x / 20, z / 20, 9301, 2) * 2 < TerraGenConfig.WaterFreezingTempOnGen && World.CanFreeze(x, z))
        {
            int surface = SeaLevel - 1;
            chunks[surface / Chunk].Data.SetFluid(surface % Chunk * Chunk * Chunk + column, blocks.lakeIceBlockId);
        }
    }

    private int TopOf(double x, double z, int worldHeight)
        => Math.Clamp(SeaLevel - 1 + (int)Math.Round(World.HeightAt(x, z)), 1, worldHeight - 2);

    private double[] ChunkTemperatures(double x, double z)
        => [TemperatureAt(x, z), TemperatureAt(x + Chunk, z), TemperatureAt(x, z + Chunk), TemperatureAt(x + Chunk, z + Chunk)];

    private double TemperatureAt(double x, double z) => World.NearestRealm(x, z).Climate.At(x, z).Temperature;

    private static double Lerp(double[] corners, int x, int z)
        => Noise.Lerp(Noise.Lerp(corners[0], corners[1], x / (double)Chunk), Noise.Lerp(corners[2], corners[3], x / (double)Chunk), z / (double)Chunk);

    /// <summary>Клімат, ліси, моря й руди регіону. Їх читають усі ванільні генератори й сама погода.</summary>
    private void ShapeRegion(IMapRegion region, int regionX, int regionZ, ITreeAttribute? chunkGenParams)
    {
        int size = api.WorldManager.RegionSize;
        (double mapX, double mapZ) = map.ToMapCoordinates((double)regionX * size, (double)regionZ * size);
        Fill(region.ClimateMap, (x, z, old) =>
        {
            ClimateSample c = World.NearestRealm(x, z).Climate.At(x, z);
            int temperature = Math.Clamp((int)Math.Round((c.Temperature + 20) * 4.25), 0, 255), rain = Math.Clamp((int)Math.Round(c.Rainfall * 255), 0, 255);
            return (old & 0xFF) | (temperature << 16) | (rain << 8);
        });
        Fill(region.ForestMap, (x, z, _) => World.IsRoad(x, z) || World.SettlementAt(x, z) is not null ? 0 : ToByte(World.NearestRealm(x, z).Climate.At(x, z).Forest));
        Fill(region.ShrubMap, (x, z, _) => World.IsRoad(x, z) ? 0 : ToByte(World.NearestRealm(x, z).Climate.At(x, z).Shrubs));
        Fill(region.OceanMap, (x, z, _) => World.IsSaltWater(x, z) ? 255 : 0);
        foreach ((string ore, IntDataMap2D ores) in region.OreMaps)
        {
            if (ore is "limonite" or "hematite" or "magnetite" || ore.Contains("gold", StringComparison.Ordinal))
            {
                Fill(ores, (x, z, old) => IsDwarfLand(x, z) ? Math.Min(255, (int)(old * DwarfOreFactor)) : old);
            }
        }

        void Fill(IntDataMap2D target, System.Func<double, double, int, int> value)
        {
            if (target.InnerSize <= 0) return;
            double step = size / (double)target.InnerSize;
            for (int z = 0; z < target.Size; z++)
            {
                for (int x = 0; x < target.Size; x++)
                {
                    int i = z * target.Size + x;
                    target.Data[i] = value(mapX + (x - target.TopLeftPadding) * step, mapZ + (z - target.TopLeftPadding) * step, target.Data[i]);
                }
            }
        }
    }

    private bool IsDwarfLand(double x, double z)
        => World.RealmAt(x, z) is { } realm && realm.Terrain.ProvinceAt(x, z).Region == DwarfRegion;

    private static int ToByte(double part) => Math.Clamp((int)Math.Round(part * 255), 0, 255);
}
