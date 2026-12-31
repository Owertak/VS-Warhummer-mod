using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Artillery.Domain;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Artillery.Items;

/// <summary>
/// Гармата на позиції. Права кнопка: порох або снаряд заряджає, факел стріляє, порожня рука наводить,
/// а порожня рука з присіданням забирає розряджену гармату. Усе вирішує сервер.
/// </summary>
public sealed class EntityFieldGun : Entity
{
    private const string StageAttribute = "wholdworld:load_stage";
    private const string ElevationAttribute = "wholdworld:barrel_elevation";
    private const string BusyErrorCode = "wholdworld-gun";
    private const float CrewRadius = 5;
    private const double TurnPerPush = 45;
    private const double FuseSeconds = 0.6;
    private const string BarrelElement = "barrel";

    // Зайнятість і залп живуть секунди, тому у світі їх не зберігаємо.
    private double busySeconds;
    private double nextShotSeconds;
    private int shotsLeft;
    private Entity? gunner;

    public FieldGunSpec Spec { get; private set; } = null!;

    public GunLoadStage Stage
    {
        get => GunCrew.Restore(WatchedAttributes.GetInt(StageAttribute));
        private set => WatchedAttributes.SetInt(StageAttribute, (int)value);
    }

    /// <summary>Кут піднесення ствола в градусах.</summary>
    public double Elevation
    {
        get => WatchedAttributes.GetDouble(ElevationAttribute, Spec.Piece.FiresHighArc ? 60 : 5);
        private set => WatchedAttributes.SetDouble(ElevationAttribute, Math.Clamp(value, Spec.Piece.MinElevation, Spec.Piece.MaxElevation));
    }

    public bool IsBusy => busySeconds > 0 || shotsLeft > 0;

    public override void Initialize(EntityProperties properties, ICoreAPI api, long chunkIndex3d)
    {
        Spec = FieldGunRegistry.Get(properties.Code.Path);
        base.Initialize(properties, api, chunkIndex3d);
        if (api.Side == EnumAppSide.Client) WatchedAttributes.RegisterModifiedListener(ElevationAttribute, MarkShapeModified);
    }

    // Гармату не можна розбити: її забирають у руки.
    public override bool ShouldReceiveDamage(DamageSource damageSource, float damage) => false;

    public override void OnGameTick(float dt)
    {
        base.OnGameTick(dt);
        if (World.Side != EnumAppSide.Server) return;
        busySeconds = Math.Max(0, busySeconds - dt);
        if (shotsLeft <= 0) return;

        nextShotSeconds -= dt;
        while (shotsLeft > 0 && nextShotSeconds <= 0)
        {
            Shoot(first: shotsLeft == Spec.Piece.ShotsPerSalvo);
            shotsLeft--;
            nextShotSeconds += Spec.ShotInterval;
        }
    }

    public override void OnInteract(EntityAgent byEntity, ItemSlot itemslot, Vec3d hitPosition, EnumInteractMode mode)
    {
        if (!Alive || mode != EnumInteractMode.Interact || World.Side != EnumAppSide.Server
            || byEntity is not EntityPlayer { Player: IServerPlayer player }) return;
        if (!World.Claims.TryAccess(player, Pos.AsBlockPos, EnumBlockAccessFlags.Use)) return;

        if (IsBusy) Tell(player, Lang.GetL(player.LanguageCode, "wholdworld:artillery-busy", Math.Ceiling(busySeconds)));
        else if (itemslot.Empty && byEntity.Controls.Sneak) PickUp(player);
        else if (itemslot.Empty) LayAlong(byEntity);
        else if (IsFire(itemslot.Itemstack!)) Fire(player);
        else Load(player, itemslot.Itemstack!.Collectible.Code);
    }

    /// <summary>Наводить на точку за балістичною таблицею.</summary>
    /// <returns>Відстань до цілі та чи дістане до неї снаряд.</returns>
    public (double Distance, bool InRange) LayOn(Vec3d target)
    {
        double dx = target.X - Pos.X, dz = target.Z - Pos.Z, distance = Math.Sqrt(dx * dx + dz * dz);
        GunSolution solution = GunLaying.Lay(Spec.Piece, distance, target.Y - (Pos.Y + Spec.PivotHeight));
        TurnTo(Math.Atan2(dx, dz) * GameMath.RAD2DEG, limit: 180);
        Elevation = solution.Elevation;
        ArtilleryEffects.Work(World, Pos.XYZ);
        return (distance, solution.InRange);
    }

    public override string GetInfoText()
    {
        var text = new StringBuilder();
        text.AppendLine(Lang.Get(LangKeys.Of(Stage)));
        text.AppendLine(Lang.Get("wholdworld:artillery-elevation", Math.Round(Elevation)));
        if (GunCrew.NextStep(Stage, Spec) is { } step) text.AppendLine(NeedText(step, Lang.CurrentLocale));
        return text.ToString();
    }

    public override WorldInteraction[] GetInteractionHelp(IClientWorldAccessor world, EntitySelection es, IClientPlayer player)
    {
        ItemStack[] stacks = GunCrew.NextStep(Stage, Spec) is { } step
            ? [new ItemStack(world.GetItem(new AssetLocation("wholdworld", step.ItemCode)), step.Quantity)]
            : [new ItemStack(world.GetBlock(new AssetLocation("game:torch-basic-lit-up")))];
        List<WorldInteraction> help =
        [
            new()
            {
                ActionLangCode = Stage == GunLoadStage.Ready ? "wholdworld:artillery-help-fire" : "wholdworld:artillery-help-load",
                MouseButton = EnumMouseButton.Right,
                Itemstacks = stacks
            },
            new() { ActionLangCode = "wholdworld:artillery-help-turn", MouseButton = EnumMouseButton.Right, RequireFreeHand = true }
        ];
        if (Stage == GunLoadStage.Empty)
        {
            help.Add(new WorldInteraction
            {
                ActionLangCode = "wholdworld:artillery-help-pickup",
                MouseButton = EnumMouseButton.Right,
                HotKeyCode = "sneak",
                RequireFreeHand = true
            });
        }

        return [.. help];
    }

    protected override void OnTesselation(ref Shape entityShape, string shapePathForLogging, ref bool shapeIsCloned)
    {
        base.OnTesselation(ref entityShape, shapePathForLogging, ref shapeIsCloned);
        if (!shapeIsCloned)
        {
            entityShape = entityShape.Clone();
            shapeIsCloned = true;
        }

        if (entityShape.GetElementByName(BarrelElement) is { } barrel) barrel.RotationZ = Elevation;
    }

    private static bool IsFire(ItemStack stack)
        => stack.Collectible.Code.Path is var path && path.StartsWith("torch-", StringComparison.Ordinal) && path.Contains("-lit", StringComparison.Ordinal);

    private static void Tell(IServerPlayer player, string text) => player.SendIngameError(BusyErrorCode, text);

    private static string NeedText(GunStep step, string language)
        => Lang.GetL(language, "wholdworld:artillery-need", step.Quantity, Lang.GetL(language, step.NameKey));

    /// <summary>Гравець штовхає лафет туди, куди дивиться сам.</summary>
    private void LayAlong(EntityAgent byEntity)
    {
        TurnTo(byEntity.Pos.Yaw * GameMath.RAD2DEG, TurnPerPush);
        ArtilleryEffects.Work(World, Pos.XYZ);
    }

    private void TurnTo(double yawDegrees, double limit)
        => Pos.Yaw = (float)(GunLaying.Turn(Pos.Yaw * GameMath.RAD2DEG, yawDegrees, limit) * GameMath.DEG2RAD);

    /// <summary>Ставить гармату на землю. Кут у радіанах, як у <c>EntityPos.Yaw</c>.</summary>
    public static void Spawn(IWorldAccessor world, AssetLocation code, Vec3d at, float yaw)
    {
        Entity gun = world.ClassRegistry.CreateEntity(world.GetEntityType(code));
        gun.Pos.SetPosWithDimension(at);
        gun.Pos.Yaw = yaw;
        gun.PositionBeforeFalling.Set(gun.Pos.XYZ);
        world.SpawnEntity(gun);
    }

    private void PickUp(IServerPlayer player)
    {
        if (Stage != GunLoadStage.Empty)
        {
            Tell(player, Lang.GetL(player.LanguageCode, "wholdworld:artillery-loaded"));
            return;
        }

        if (!World.Claims.TryAccess(player, Pos.AsBlockPos, EnumBlockAccessFlags.BuildOrBreak)) return;
        PlayerItems.Give(player, Code, 1);
        Die(EnumDespawnReason.PickedUp);
    }

    private void Load(IServerPlayer player, AssetLocation held)
    {
        int crew = World.GetPlayersAround(Pos.XYZ, CrewRadius, CrewRadius, p => p.Entity.Alive).Length;
        if (GunCrew.NextStep(Stage, Spec, crew) is not { } step)
        {
            Tell(player, Lang.GetL(player.LanguageCode, "wholdworld:artillery-need-torch"));
            return;
        }

        var needed = new AssetLocation("wholdworld", step.ItemCode);
        bool free = player.WorldData.CurrentGameMode == EnumGameMode.Creative;
        if (held != needed || (!free && !PlayerItems.TryRemove(player, needed, step.Quantity)))
        {
            Tell(player, NeedText(step, player.LanguageCode));
            return;
        }

        Stage = step.To;
        busySeconds = free ? 0 : step.Seconds;
        ArtilleryEffects.Work(World, Pos.XYZ);
    }

    private void Fire(IServerPlayer player)
    {
        if (Stage != GunLoadStage.Ready)
        {
            Tell(player, NeedText(GunCrew.NextStep(Stage, Spec)!, player.LanguageCode));
            return;
        }

        if (Swimming)
        {
            Tell(player, Lang.GetL(player.LanguageCode, "wholdworld:firearm-misfire-water"));
            return;
        }

        Stage = GunLoadStage.Empty;
        gunner = player.Entity;
        shotsLeft = Spec.Piece.ShotsPerSalvo;
        nextShotSeconds = FuseSeconds;
        ArtilleryEffects.Fuse(World, Pos.XYZ);
    }

    private void Shoot(bool first)
    {
        double angle = World.Rand.NextDouble() * Math.PI * 2, offset = Math.Sqrt(World.Rand.NextDouble()) * Spec.Spread;
        double pitch = Elevation * GameMath.DEG2RAD + Math.Sin(angle) * offset, yaw = Pos.Yaw + Math.Cos(angle) * offset;
        var direction = new Vec3d(Math.Sin(yaw) * Math.Cos(pitch), Math.Sin(pitch), Math.Cos(yaw) * Math.Cos(pitch));
        Vec3d muzzle = Pos.XYZ.Add(0, Spec.PivotHeight, 0) + direction * Spec.BarrelLength;

        EntityArtilleryShot.Launch(ProjectileCode(), gunner, muzzle, direction * Spec.Piece.MuzzleVelocity, World,
            Spec.Piece.DamagePerShot, Spec.BlastRadius, Spec.Pierce);
        ArtilleryEffects.Muzzle(World, muzzle, direction, big: Spec.Piece.ShotsPerSalvo == 1);
        if (first && gunner is not null) GunfireNoise.Alert(gunner, Spec.NoiseRadius);
    }

    private string ProjectileCode() => Spec.Kind switch
    {
        ArtilleryPieceKind.Mortar => "flying_bomb",
        ArtilleryPieceKind.RocketBattery => "flying_rocket",
        ArtilleryPieceKind.OrganGun => "flying_ball",
        _ => "flying_cannonball"
    };
}
