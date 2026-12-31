using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.GameContent;
using WarhammerOldWorld.Armoury.Blocks;
using WarhammerOldWorld.Contracts.Blocks;
using WarhammerOldWorld.Taverns.Domain;

namespace WarhammerOldWorld.Taverns.Systems;

/// <summary>Ставить план таверни у світ: готує ділянку, кладе стіни, потім меблі та все, що на стінах тримається.</summary>
public sealed class TavernSchematicBuilder(IWorldAccessor world)
{
    private const int MaxFoundationDepth = 8;

    // Мають власні дані або кріпляться до сусідів, тому потрібні вже готові стіни.
    private static readonly HashSet<TavernRole> SecondPass =
    [
        TavernRole.Door, TavernRole.Hearth, TavernRole.Barrel, TavernRole.HangingLantern, TavernRole.WallLantern,
        TavernRole.Sign, TavernRole.Banner, TavernRole.ContractBoard, TavernRole.ArmsStall
    ];

    /// <summary>Коди блоків стилю, яких немає у грі. Порожньо, якщо таверну можна будувати.</summary>
    public static IReadOnlyList<string> FindMissingBlocks(IWorldAccessor world, TavernStyle style)
        => [.. TavernBlueprint.Create(style).Cells
            .Select(c => style.BlockCode(c.Role, c.Side))
            .Distinct()
            .Where(code => world.GetBlock(new AssetLocation(code)) is null or { Id: 0 })];

    /// <param name="doorstep">Блок на рівні підлоги під дверима.</param>
    /// <returns>Скільки блоків поставлено.</returns>
    public int Build(TavernBlueprint blueprint, BlockPos doorstep)
    {
        IBulkBlockAccessor bulk = world.BulkBlockAccessor;
        ClearSite(blueprint, doorstep, bulk);
        FillFoundation(blueprint, doorstep, bulk);
        foreach (TavernCell cell in blueprint.Cells.Where(c => !SecondPass.Contains(c.Role)))
        {
            bulk.SetBlock(BlockFor(blueprint.Style, cell).Id, At(doorstep, cell));
        }

        bulk.Commit();

        foreach (TavernCell cell in blueprint.Cells.Where(c => SecondPass.Contains(c.Role))) PlaceSpecial(blueprint.Style, cell, At(doorstep, cell));
        return blueprint.Cells.Count;
    }

    private static BlockPos At(BlockPos doorstep, TavernCell cell) => doorstep.AddCopy(cell.X, cell.Y, cell.Z);

    private static void ClearSite(TavernBlueprint blueprint, BlockPos doorstep, IBlockAccessor accessor)
    {
        int minX = blueprint.Cells.Min(c => c.X), maxX = blueprint.Cells.Max(c => c.X);
        int minZ = blueprint.Cells.Min(c => c.Z), maxZ = blueprint.Cells.Max(c => c.Z);
        for (int x = minX; x <= maxX; x++)
        {
            for (int z = minZ; z <= maxZ; z++)
            {
                for (int y = 1; y <= blueprint.Height + 1; y++)
                {
                    BlockPos pos = doorstep.AddCopy(x, y, z);
                    accessor.SetBlock(0, pos);
                    accessor.SetBlock(0, pos, BlockLayersAccess.Fluid);
                }
            }
        }
    }

    // На схилі будівля не повинна висіти: фундамент спускається до ґрунту.
    private void FillFoundation(TavernBlueprint blueprint, BlockPos doorstep, IBlockAccessor accessor)
    {
        int foundation = Resolve(blueprint.Style.Blocks[TavernRole.Foundation]).Id;
        foreach (TavernCell cell in blueprint.Cells.Where(c => c.Y == 0))
        {
            for (int depth = 1; depth <= MaxFoundationDepth; depth++)
            {
                BlockPos below = doorstep.AddCopy(cell.X, -depth, cell.Z);
                if (world.BlockAccessor.GetBlock(below, BlockLayersAccess.Solid).SideSolid[BlockFacing.UP.Index]) break;
                accessor.SetBlock(foundation, below);
            }
        }
    }

    private Block BlockFor(TavernStyle style, TavernCell cell) => Resolve(style.BlockCode(cell.Role, cell.Side));

    private Block Resolve(string code)
        => world.GetBlock(new AssetLocation(code)) ?? throw new InvalidOperationException($"Tavern block '{code}' does not exist.");

    private void PlaceSpecial(TavernStyle style, TavernCell cell, BlockPos pos)
    {
        Block block = BlockFor(style, cell);
        world.BlockAccessor.SetBlock(block.Id, pos);
        switch (cell.Role)
        {
            case TavernRole.Door:
                OrientDoor(block, pos, cell.Side);
                break;
            case TavernRole.ContractBoard:
                (world.BlockAccessor.GetBlockEntity(pos) as BEContractBoard)?.SetState(style.StateId);
                break;
            case TavernRole.ArmsStall:
                (world.BlockAccessor.GetBlockEntity(pos) as BEArmsStall)?.SetState(style.StateId);
                break;
        }
    }

    // Двері гри зберігають поворот у блоковій сутності, а не в коді блока.
    private void OrientDoor(Block block, BlockPos pos, TavernSide side)
    {
        if (world.BlockAccessor.GetBlockEntity(pos) is not { } entity) return;
        var tree = new TreeAttribute();
        entity.ToTreeAttributes(tree);
        tree.SetFloat("rotateYRad", side switch
        {
            TavernSide.North => MathF.PI,
            TavernSide.East => MathF.PI / 2,
            TavernSide.South => 0,
            _ => -MathF.PI / 2
        });
        entity.FromTreeAttributes(tree, world);
        // Повторна ініціалізація перераховує хітбокси сервера під новий поворот.
        if (entity.GetBehavior<BEBehaviorDoor>() is { } door) door.Initialize(world.Api, door.properties);
        block.GetBehavior<BlockBehaviorDoor>()?.placeMultiblockParts(world, pos);
        entity.MarkDirty(true);
    }
}
