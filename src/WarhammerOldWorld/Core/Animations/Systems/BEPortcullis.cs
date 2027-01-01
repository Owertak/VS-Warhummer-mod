using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Core.Animations.Domain;

namespace WarhammerOldWorld.Core.Animations.Systems;

/// <summary>Решітка міської брами. Права кнопка вночі кличе варту, і та ненадовго її підіймає.</summary>
public sealed class BlockPortcullis : Block
{
    public override bool OnBlockInteractStart(IWorldAccessor world, IPlayer byPlayer, BlockSelection blockSel)
    {
        if (Head(world.BlockAccessor, blockSel.Position) is not { } head) return base.OnBlockInteractStart(world, byPlayer, blockSel);
        if (world.Side == EnumAppSide.Server)
        {
            foreach (BEPortcullis gate in Row(world.BlockAccessor, head)) gate.CallGuard();
        }

        return true;
    }

    public override WorldInteraction[] GetPlacedBlockInteractionHelp(IWorldAccessor world, BlockSelection selection, IPlayer forPlayer)
        =>
        [
            new WorldInteraction { ActionLangCode = "wholdworld:blockhelp-portcullis", MouseButton = EnumMouseButton.Right },
            .. base.GetPlacedBlockInteractionHelp(world, selection, forPlayer)
        ];

    private static BEPortcullis? Head(IBlockAccessor blocks, BlockPos from)
    {
        BlockPos pos = from.Copy();
        for (int i = 0; i <= BEPortcullis.MaxDrop + 1; i++, pos.Up())
        {
            if (blocks.GetBlock(pos) is not BlockPortcullis) return null;
            if (blocks.GetBlockEntity(pos) is BEPortcullis gate) return gate;
        }

        return null;
    }

    /// <summary>Усі решітки цієї брами: вони стоять в один ряд поперек проходу.</summary>
    private static IEnumerable<BEPortcullis> Row(IBlockAccessor blocks, BEPortcullis head)
    {
        yield return head;
        BlockFacing along = head.Block.Variant["axis"] == "ns" ? BlockFacing.EAST : BlockFacing.SOUTH;
        foreach (BlockFacing way in (BlockFacing[])[along, along.Opposite])
        {
            BlockPos pos = head.Pos.AddCopy(way);
            while (blocks.GetBlockEntity(pos) is BEPortcullis next)
            {
                yield return next;
                pos.Add(way);
            }
        }
    }
}

/// <summary>
/// Верхня ланка решітки. Сервер вирішує, коли її опустити, і ставить у проході справжні блоки прутів,
/// тому зіткнення чесні. Клієнт лише показує спуск і підйом.
/// </summary>
public sealed class BEPortcullis : BlockEntity
{
    /// <summary>Найвищий прохід, який решітка може перекрити.</summary>
    public const int MaxDrop = 12;

    private const int CheckMs = 1000;

    private GatePose pose;
    private double openUntil;
    private int drop;
    private double secondsInPose;
    private LodAnimationUtil? moving;

    private AssetLocation BarsCode => new(Block.Code.Domain, $"portcullis_bars-{Block.Variant["axis"]}");

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api.Side == EnumAppSide.Server) RegisterGameTickListener(Tick, CheckMs, Pos.X * 7 + Pos.Z * 13 & 511);
        else ShowPose();
    }

    public void CallGuard()
    {
        openUntil = Api.World.Calendar.TotalHours + GateCycle.GuardHours;
        MarkDirty();
    }

    public override void FromTreeAttributes(ITreeAttribute tree, IWorldAccessor worldAccessForResolve)
    {
        base.FromTreeAttributes(tree, worldAccessForResolve);
        pose = (GatePose)tree.GetInt("pose");
        drop = tree.GetInt("drop");
        openUntil = tree.GetDouble("openUntil");
        if (Api?.Side == EnumAppSide.Client) ShowPose();
    }

    public override void ToTreeAttributes(ITreeAttribute tree)
    {
        base.ToTreeAttributes(tree);
        tree.SetInt("pose", (int)pose);
        tree.SetInt("drop", drop);
        tree.SetDouble("openUntil", openUntil);
    }

    public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tessThreadTesselator) => moving is not null;

    public override void OnBlockBroken(IPlayer? byPlayer = null)
    {
        base.OnBlockBroken(byPlayer);
        if (Api.Side == EnumAppSide.Server) FillPassage(bars: false);
    }

    public override void OnBlockRemoved()
    {
        base.OnBlockRemoved();
        StopMoving();
    }

    public override void OnBlockUnloaded()
    {
        base.OnBlockUnloaded();
        StopMoving();
    }

    private void Tick(float seconds)
    {
        secondsInPose += seconds;
        IGameCalendar calendar = Api.World.Calendar;
        bool open = GateCycle.ShouldBeOpen(calendar.HourOfDay, calendar.TotalHours, openUntil);
        if (pose == GatePose.Open)
        {
            if (open) return;
            drop = MeasureDrop();
            if (drop == 0) return;
        }

        GatePose next = GateCycle.Next(pose, open, secondsInPose, pose is GatePose.Lowered or GatePose.Raising || IsClear());
        if (next == pose) return;
        if (next == GatePose.Lowered) FillPassage(bars: true);
        if (next == GatePose.Raising) FillPassage(bars: false);
        pose = next;
        secondsInPose = 0;
        MarkDirty(redrawOnClient: true);
    }

    /// <summary>Скільки блоків вільного проходу під решіткою. Рядок, під яким є ще решітка, сам не рухається.</summary>
    private int MeasureDrop()
    {
        int free = 0;
        BlockPos below = Pos.DownCopy();
        while (free < MaxDrop && Api.World.BlockAccessor.GetBlock(below).Id == 0)
        {
            free++;
            below.Down();
        }

        return free < MaxDrop ? free : 0;
    }

    private bool IsClear()
    {
        Cuboidf[] column = [new Cuboidf(0, -drop, 0, 1, 0, 1)];
        return Api.World.GetIntersectingEntities(Pos, column, (Entity e) => e is EntityAgent).Length == 0;
    }

    private void FillPassage(bool bars)
    {
        IBlockAccessor blocks = Api.World.BlockAccessor;
        if (blocks.GetBlock(BarsCode) is not { } block) return;
        BlockPos pos = Pos.Copy();
        for (int i = 0; i < drop; i++)
        {
            pos.Down();
            int now = blocks.GetBlock(pos).Id;
            if (bars ? now == 0 : now == block.Id) blocks.SetBlock(bars ? block.Id : 0, pos);
        }
    }

    private void ShowPose()
    {
        if (pose is GatePose.Open or GatePose.Lowered)
        {
            StopMoving();
            return;
        }

        StopMoving();
        string code = (pose == GatePose.Lowering ? "lower" : "raise") + drop;
        AssetLocation path = new(Block.Code.Domain, "shapes/block/settlement/portcullis_moving.json");
        if (Shape.TryGet(Api, path) is not { } shape) return;
        moving = new LodAnimationUtil((ICoreClientAPI)Api, this);
        moving.InitializeAnimator($"{Block.Code.Domain}-portcullis-moving", shape, null, new Vec3f(0, Block.Shape.rotateY, 0));
        moving.StartAnimation(new AnimationMetaData { Code = code, Animation = code, EaseInSpeed = 1000 }.Init());
        Api.World.PlaySoundAt(new AssetLocation(Block.Code.Domain, "sounds/gate_chain"), Pos.X + 0.5, Pos.Y, Pos.Z + 0.5, null, true, 32, 0.25f);
        Api.World.BlockAccessor.MarkBlockDirty(Pos);
    }

    private void StopMoving()
    {
        if (moving is null) return;
        moving.Dispose();
        moving = null;
        Api.World.BlockAccessor.MarkBlockDirty(Pos);
    }
}
