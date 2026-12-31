using System.Collections.Concurrent;
using ProtoBuf;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Systems;
using WarhammerOldWorld.Taverns.Domain;

namespace WarhammerOldWorld.Taverns.Systems;

/// <summary>
/// Ставить придорожні таверни у щойно згенерованих землях Рейкланду. Місць скінченна кількість, кожне
/// обробляється один раз, а чанки, що існували до мода, не чіпаються: там уже може жити гравець.
/// </summary>
public sealed class TavernWorldgen
{
    private const string SaveKey = "wholdworld:tavern_sites";
    private const int CheckIntervalMs = 3000;
    private const double SettlementMargin = 40;

    // Де ще спробувати, якщо в самій точці вода або схил. Усі зміщення лишаються в сусідніх чанках.
    private static readonly (int X, int Z)[] Offsets = [(0, 0), (14, 0), (-14, 0), (0, 14), (0, -14), (14, 14), (-14, -14), (14, -14), (-14, 14)];

    private readonly ICoreServerAPI api;
    private readonly OldWorldMapSystem map;
    private readonly ConcurrentQueue<Vec2i> generated = new();
    private Dictionary<Vec2i, TavernSite> sitesByChunk = [];
    private SavedSites saved = new();

    private TavernWorldgen(ICoreServerAPI api, OldWorldMapSystem map)
    {
        this.api = api;
        this.map = map;
    }

    public IReadOnlyCollection<TavernSite> Sites => sitesByChunk.Values;

    public static TavernWorldgen Start(ICoreServerAPI api, OldWorldMapSystem map)
    {
        var worldgen = new TavernWorldgen(api, map);
        // Працює в потоці генерації, тому лише запам'ятовує чанк.
        api.Event.ChunkColumnGeneration(
            request => worldgen.generated.Enqueue(new Vec2i(request.ChunkX, request.ChunkZ)), EnumWorldGenPass.PreDone, "standard");
        map.WhenReady(worldgen.PlanSites);
        api.Event.RegisterGameTickListener(_ => worldgen.Tick(), CheckIntervalMs);
        api.Event.GameWorldSave += worldgen.Save;
        return worldgen;
    }

    private void PlanSites()
    {
        saved = api.WorldManager.SaveGame.GetData<SavedSites?>(SaveKey) ?? new SavedSites();
        foreach (TavernSite site in TavernSitePlanner.Plan(map.Registry, api.World.Seed))
        {
            // Міста на карті вже мають власні таверни, а посеред тракту будівлі не місце.
            if (map.World is { } world && (world.SettlementAt(site.X, site.Z, SettlementMargin) is not null || world.IsRoad(site.X, site.Z))) continue;
            (double x, double z) = map.ToWorldCoordinates(site.X, site.Z);
            sitesByChunk[ChunkOf((int)x, (int)z)] = site;
        }
    }

    private void Save() => api.WorldManager.SaveGame.StoreData(SaveKey, saved);

    private void Tick()
    {
        if (!map.IsReady) return;
        while (generated.TryDequeue(out Vec2i? chunk))
        {
            if (sitesByChunk.TryGetValue(chunk, out TavernSite site) && !saved.Finished.Contains(site.Index)) saved.Waiting.Add(site.Index);
        }

        foreach ((Vec2i chunk, TavernSite site) in sitesByChunk)
        {
            if (!saved.Waiting.Contains(site.Index) || !IsAreaLoaded(chunk)) continue;
            saved.Waiting.Remove(site.Index);
            saved.Finished.Add(site.Index);
            TryBuild(site);
            return; // не більше однієї таверни за раз, щоб не гальмувати сервер
        }
    }

    private void TryBuild(TavernSite site)
    {
        (double x, double z) = map.ToWorldCoordinates(site.X, site.Z);
        TavernBlueprint blueprint = TavernBlueprint.Create(TavernStyleRegistry.Get(TavernSitePlanner.StateId), (TavernSide)(site.Index % 4));
        foreach ((int offsetX, int offsetZ) in Offsets)
        {
            var doorstep = new BlockPos((int)x + offsetX, 0, (int)z + offsetZ, 0);
            if (FindFloor(blueprint, doorstep) is not { } floor) continue;

            doorstep.Y = floor;
            new TavernSchematicBuilder(api.World).Build(blueprint, doorstep);
            api.Logger.Notification("[wholdworld] tavern site={0} built at {1}", site.Index, doorstep);
            return;
        }

        api.Logger.Notification("[wholdworld] tavern site={0} skipped, no suitable ground", site.Index);
    }

    private int? FindFloor(TavernBlueprint blueprint, BlockPos doorstep)
    {
        IBlockAccessor accessor = api.World.BlockAccessor;
        List<int> heights = [];
        bool water = false;
        foreach (TavernCell cell in blueprint.Cells.Where(c => c.Y == 0))
        {
            BlockPos pos = doorstep.AddCopy(cell.X, 0, cell.Z);
            pos.Y = accessor.GetTerrainMapheightAt(pos);
            heights.Add(pos.Y);
            water |= accessor.GetBlock(pos.UpCopy(), BlockLayersAccess.Fluid).IsLiquid();
        }

        return TavernGround.ChooseFloor(heights, water);
    }

    private bool IsAreaLoaded(Vec2i chunk)
    {
        for (int dx = -1; dx <= 1; dx++)
        {
            for (int dz = -1; dz <= 1; dz++)
            {
                if (api.WorldManager.GetChunk(chunk.X + dx, 0, chunk.Y + dz) is null) return false;
            }
        }

        return true;
    }

    private static Vec2i ChunkOf(int x, int z) => new(x / GlobalConstants.ChunkSize, z / GlobalConstants.ChunkSize);

    [ProtoContract]
    private sealed class SavedSites
    {
        /// <summary>Чанк згенеровано з модом, таверна чекає, поки завантажаться сусіди.</summary>
        [ProtoMember(1)]
        public HashSet<int> Waiting { get; set; } = [];

        [ProtoMember(2)]
        public HashSet<int> Finished { get; set; } = [];
    }
}
