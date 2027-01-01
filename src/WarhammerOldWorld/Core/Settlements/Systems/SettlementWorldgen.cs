using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.ServerMods;
using WarhammerOldWorld.Core.OldWorldMap.Systems;
using WarhammerOldWorld.Core.Settlements.Domain;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Settlements.Systems;

/// <summary>Ставить у щойно створений чанк його шматок міст, трактів і підземель.</summary>
public sealed class SettlementWorldgen
{
    private const int Chunk = 32;
    private readonly OldWorldMapSystem map;
    private readonly BlockResolver blocks;
    private IWorldGenBlockAccessor? accessor;

    public SettlementWorldgen(ICoreServerAPI api, OldWorldMapSystem map)
    {
        this.map = map;
        blocks = new BlockResolver(api.World);
        api.Event.GetWorldgenBlockAccessor(provider => accessor = provider.GetBlockAccessor(false));
    }

    public void Generate(IChunkColumnGenerateRequest request)
    {
        IServerChunk[] chunks = request.Chunks;
        int height = chunks.Length * Chunk, sea = TerraGenConfig.seaLevel - 1, originX = request.ChunkX * Chunk, originZ = request.ChunkZ * Chunk;
        (double mapX, double mapZ) = map.ToMapCoordinates(originX, originZ);
        int chunkX = (int)mapX / Chunk, chunkZ = (int)mapZ / Chunk;
        bool[]? stamped = null;
        List<(Block Block, BlockPos Pos)> special = [];

        foreach (ContinentRealm realm in map.World!.Realms) realm.Stamper.Stamp(chunkX, chunkZ, Put);
        if (stamped is null) return;

        IWorldAccessor world = accessor!.WorldgenWorldAccessor;
        FixColumns(world, chunks, stamped, height);
        accessor!.BeginColumn();
        foreach ((Block block, BlockPos pos) in special)
        {
            // Пізніша деталь креслення могла замінити блок, тоді лампи чи дошки там уже немає.
            if (chunks[pos.Y / Chunk].Data.GetBlockIdUnsafe(IndexOf(pos.X - originX, pos.Y, pos.Z - originZ)) != block.Id) continue;
            if (block.LightHsv[2] > 0) accessor.ScheduleBlockLightUpdate(pos, 0, block.Id);
            if (block.EntityClass is not null) accessor.SpawnBlockEntity(block.EntityClass, pos);
        }

        void Put(int x, int y, int z, string code)
        {
            y += sea;
            if (y < 1 || y >= height || blocks.Resolve(code) is not { } block) return;
            (int localX, int localZ) = (x & (Chunk - 1), z & (Chunk - 1));
            int index = IndexOf(localX, y, localZ);
            IChunkBlocks data = chunks[y / Chunk].Data;
            if (block.ForFluidsLayer)
            {
                ChunkWrite.Block(data, index, 0);
                data.SetFluid(index, block.Id);
            }
            else
            {
                ChunkWrite.Block(data, index, block.Id);
                // Паля чи драбина стоять у воді, а мур і повітря воду витісняють.
                if (block.Id == 0 || block.SideSolid.All) data.SetFluid(index, 0);
            }

            (stamped ??= new bool[height * Chunk * Chunk])[y * Chunk * Chunk + localZ * Chunk + localX] = true;
            if (block.LightHsv[2] > 0 || block.EntityClass is not null) special.Add((block, new BlockPos(originX + localX, y, originZ + localZ, 0)));
        }
    }

    private static int IndexOf(int x, int y, int z) => (y % Chunk * Chunk + z) * Chunk + x;

    /// <summary>Прибирає траву, що лишилася висіти на бруківці, і перераховує висоти для дощу та сонця.</summary>
    private static void FixColumns(IWorldAccessor world, IServerChunk[] chunks, bool[] stamped, int height)
    {
        IMapChunk mapChunk = chunks[0].MapChunk;
        int highest = 0;
        for (int column = 0; column < Chunk * Chunk; column++)
        {
            int rain = -1;
            for (int y = height - 1; y > 0; y--)
            {
                IChunkBlocks data = chunks[y / Chunk].Data;
                int index = y % Chunk * Chunk * Chunk + column, id = data.GetBlockIdUnsafe(index);
                if (id != 0 && !stamped[y * Chunk * Chunk + column] && stamped[(y - 1) * Chunk * Chunk + column]
                    && world.Blocks[id].BlockMaterial is EnumBlockMaterial.Plant or EnumBlockMaterial.Snow)
                {
                    ChunkWrite.Block(data, index, 0);
                    id = 0;
                }

                if (rain >= 0) continue;
                if (id != 0) highest = Math.Max(highest, y);
                if ((id != 0 && !world.Blocks[id].RainPermeable) || data.GetFluid(index) != 0) rain = y;
            }

            mapChunk.RainHeightMap[column] = (ushort)Math.Max(rain, 0);
        }

        mapChunk.YMax = (ushort)Math.Max(highest, mapChunk.RainHeightMap.Max());
    }
}
