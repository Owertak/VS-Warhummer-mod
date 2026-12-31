using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Settlements.Systems;

/// <summary>
/// Будує поселення за командою адміністратора просто у світі, що вже існує. Креслення рахується у фоні,
/// а блоки лягають по одному чанку за такт, тому сервер не завмирає.
/// </summary>
public sealed class SettlementSpawner(ICoreServerAPI api, OldWorldMapSystem map)
{
    private const int Chunk = 32, TickMs = 50, HeadRoom = 12;
    private readonly BlockResolver blocks = new(api.World);
    private Block? water, soil, grass;

    /// <summary>Поки одне місто будується, друге не починаємо.</summary>
    public bool IsBusy { get; private set; }

    /// <param name="center">Де стоятиме головна площа.</param>
    /// <param name="done">Скільки блоків поставлено, або null, якщо не вдалося.</param>
    public void Spawn(SettlementSite site, int tier, BlockPos center, Action<int?> done)
    {
        IsBusy = true;
        water ??= blocks.Resolve("game:water-still-7");
        soil ??= blocks.Resolve("game:soil-medium-none");
        grass ??= blocks.Resolve("game:soil-medium-normal");
        int reach = (int)site.Ground.Reach + 8;
        api.WorldManager.LoadChunkColumnPriority((center.X - reach) / Chunk, (center.Z - reach) / Chunk, (center.X + reach) / Chunk, (center.Z + reach) / Chunk,
            new ChunkLoadOptions { OnLoaded = () => Plan(site, tier, center, reach, done) });
    }

    private void Plan(SettlementSite site, int tier, BlockPos center, int reach, Action<int?> done)
    {
        int side = 2 * reach + 1;
        var surface = new int[side * side];
        for (int z = 0; z < side; z++)
        {
            for (int x = 0; x < side; x++) surface[z * side + x] = api.World.BlockAccessor.GetTerrainMapheightAt(new BlockPos(center.X + x - reach, 0, center.Z + z - reach, 0));
        }

        // Нуль креслення: на стільки нижче площі гравця, на скільки місто стоїть над своєю водою.
        int zero = Math.Max(surface[reach * side + reach] - (int)site.Ground.BaseHeight, HeadRoom);
        SettlementEngine engine = map.Reference.Realms.First(r => r.Settlements.Find(site.Id) == site).Settlements;
        System.Func<int, int, double> ground = engine.TransplantedGround(site, (x, z) => surface[Math.Clamp(z + reach, 0, side - 1) * side + Math.Clamp(x + reach, 0, side - 1)] - zero);
        Task.Run(() =>
        {
            try
            {
                SettlementBlueprint blueprint = engine.BuildOn(site, tier, ground);
                api.Event.EnqueueMainThreadTask(() => Place(new Job(blueprint.Canvas, ground, surface, reach, center, zero), done), "wholdworld-settlement");
            }
            catch (Exception e)
            {
                api.Logger.Error("[wholdworld] settlement {0} failed: {1}", site.Id, e);
                api.Event.EnqueueMainThreadTask(() => Finish(null), "wholdworld-settlement");
            }
        });

        void Finish(int? count)
        {
            IsBusy = false;
            done(count);
        }
    }

    private void Place(Job job, Action<int?> done)
    {
        Queue<(int X, int Z)> chunks = new(
            from cx in Enumerable.Range((job.Center.X - job.Reach) / Chunk, 2 * job.Reach / Chunk + 2)
            from cz in Enumerable.Range((job.Center.Z - job.Reach) / Chunk, 2 * job.Reach / Chunk + 2)
            select (cx, cz));
        int placed = 0;
        long listener = 0;
        listener = api.Event.RegisterGameTickListener(_ =>
        {
            if (chunks.TryDequeue(out (int X, int Z) chunk))
            {
                placed += PlaceChunk(job, chunk.X * Chunk - job.Center.X, chunk.Z * Chunk - job.Center.Z);
                return;
            }

            api.Event.UnregisterGameTickListener(listener);
            IsBusy = false;
            done(placed);
        }, TickMs);
    }

    private int PlaceChunk(Job job, int x0, int z0)
    {
        IBulkBlockAccessor bulk = api.World.BulkBlockAccessor;
        bulk.ReadFromStagedByDefault = false;
        int height = api.WorldManager.MapSizeY, count = 0;
        var pos = new BlockPos(0);
        for (int x = Math.Max(x0, -job.Reach); x < Math.Min(x0 + Chunk, job.Reach + 1); x++)
        {
            for (int z = Math.Max(z0, -job.Reach); z < Math.Min(z0 + Chunk, job.Reach + 1); z++) ShapeColumn(x, z);
        }

        foreach ((int x, int y, int z, ushort number) in job.Canvas.CellsIn(x0, z0, Chunk))
        {
            if (job.Zero + y < 1 || job.Zero + y >= height || blocks.Resolve(job.Canvas.Palette[number]) is not { } block) continue;
            pos.Set(job.Center.X + x, job.Zero + y, job.Center.Z + z);
            if (block.ForFluidsLayer)
            {
                bulk.SetBlock(0, pos);
                bulk.SetBlock(block.Id, pos, BlockLayersAccess.Fluid);
            }
            else
            {
                bulk.SetBlock(block.Id, pos);
                if (block.Id == 0 || block.SideSolid.All) bulk.SetBlock(0, pos, BlockLayersAccess.Fluid);
            }

            count++;
        }

        bulk.Commit();
        return count;

        // Зрізає пагорб або підсипає землю, щоб місто стояло на своєму ґрунті, а не висіло.
        void ShapeColumn(int x, int z)
        {
            int old = job.Surface[(z + job.Reach) * (2 * job.Reach + 1) + x + job.Reach], target = job.Zero + (int)Math.Round(job.Ground(x, z));
            target = Math.Clamp(target, 1, height - 2);
            double blend = job.Ground(x, z) - (old - job.Zero);
            if (Math.Abs(blend) < 0.5 && job.Canvas.Count > 0 && target >= job.Zero) return;
            for (int y = Math.Max(old, target) + HeadRoom; y > target; y--)
            {
                if (y >= height) continue;
                pos.Set(job.Center.X + x, y, job.Center.Z + z);
                bulk.SetBlock(0, pos);
                bulk.SetBlock(y <= job.Zero ? water!.Id : 0, pos, BlockLayersAccess.Fluid);
            }

            for (int y = Math.Min(old, target); y <= target; y++)
            {
                pos.Set(job.Center.X + x, y, job.Center.Z + z);
                bulk.SetBlock((y == target && y >= job.Zero ? grass! : soil!).Id, pos);
                bulk.SetBlock(0, pos, BlockLayersAccess.Fluid);
            }
        }
    }

    private sealed record Job(BlockCanvas Canvas, System.Func<int, int, double> Ground, int[] Surface, int Reach, BlockPos Center, int Zero);
}
