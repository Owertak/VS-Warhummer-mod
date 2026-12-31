using System.Text;
using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using Vintagestory.API.Util;
using Vintagestory.GameContent;
using WarhammerOldWorld.Artillery.Items;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Factions.Empire.Domain;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Factions.Empire.Items;

/// <summary>
/// Крем'яна зброя та арбалети. Права кнопка: заряджена зброя цілиться й стріляє, коли кнопку відпущено; незаряджена
/// заряджається, поки кнопку тримають. Стан ствола змінює лише сервер, клієнт показує анімацію та підказки.
/// </summary>
public sealed class ItemBlackpowderWeapon : Item
{
    private const string LoadStateAttribute = "wholdworld:load_state";
    private const string ShotsAttribute = "wholdworld:loaded_shots";
    private const string ModeAttribute = "wholdworld:firearm_mode";
    private const string LoadAnimation = "holdbothhandslarge";
    private const string LongGunAim = "wholdworld-aimlonggun";
    private const string MisfireErrorCode = "wholdworld-misfire";
    private const string PistolAim = "wholdworld-aimpistol";

    // Сервер отримує завершення на мить раніше чи пізніше за клієнт.
    private const float TimingTolerance = 0.15f;

    // Одиниця руху в грі це 60 блоків за секунду.
    private const float MotionPerSecond = 60;

    private enum Mode
    {
        None,
        Aiming,
        Loading
    }

    public FirearmSpec Spec { get; private set; } = null!;

    private bool IsCrossbow => Spec.Mechanism == WeaponMechanism.Crossbow;

    private string AimAnimation => Spec.LongGun ? LongGunAim : PistolAim;

    public override void OnLoaded(ICoreAPI api)
    {
        base.OnLoaded(api);
        Spec = FirearmRegistry.Get(Code.Path);
    }

    public static BlackpowderLoadState GetLoadState(ItemStack stack)
        => BlackpowderLoadCycle.Restore(stack.Attributes.GetInt(LoadStateAttribute));

    public static void SetLoadState(ItemStack stack, BlackpowderLoadState state)
        => stack.Attributes.SetInt(LoadStateAttribute, (int)state);

    /// <summary>Скільки пострілів лишилося в стволах.</summary>
    public static int GetShots(ItemStack stack) => stack.Attributes.GetInt(ShotsAttribute, 1);

    // Анімаціями керує сама зброя, бо в неї дві різні дії на одній кнопці.
    public override string? GetHeldTpUseAnimation(ItemSlot activeHotbarSlot, Entity forEntity) => null;

    public override void OnHeldInteractStart(ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel,
        bool firstEvent, ref EnumHandHandling handling)
    {
        if (slot.Itemstack is not { } stack) return;

        handling = EnumHandHandling.PreventDefault;
        if (GetLoadState(stack) == BlackpowderLoadState.Ready)
        {
            // Повторна подія без нового натискання: гравець ще тримає кнопку після заряджання.
            if (!firstEvent) return;
            SetMode(byEntity, Mode.Aiming);
            byEntity.Attributes.SetInt("aiming", 1);
            byEntity.AnimManager.StartAnimation(AimAnimation);
            return;
        }

        if (NextStep(slot, byEntity) is null)
        {
            handling = EnumHandHandling.NotHandled;
            if (firstEvent && api is ICoreClientAPI client) ShowMissingMaterial(client, stack);
            return;
        }

        SetMode(byEntity, Mode.Loading);
        byEntity.AnimManager.StartAnimation(LoadAnimation);
        IPlayer? player = (byEntity as EntityPlayer)?.Player;
        if (IsCrossbow && GetLoadState(stack) == BlackpowderLoadState.Empty) BlackpowderEffects.Draw(byEntity, player);
        else BlackpowderEffects.Lock(byEntity, player);
    }

    public override bool OnHeldInteractStep(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
        => GetMode(byEntity) switch
        {
            Mode.Aiming => true,
            Mode.Loading => NextStep(slot, byEntity) is { } step && secondsUsed < step.Seconds,
            _ => false
        };

    public override bool OnHeldInteractCancel(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel,
        EntitySelection entitySel, EnumItemUseCancelReason cancelReason)
    {
        // Відпущена кнопка під час прицілювання це постріл, його завершить OnHeldInteractStop.
        if (cancelReason != EnumItemUseCancelReason.ReleasedMouse) EndUse(byEntity);
        return true;
    }

    public override void OnHeldInteractStop(float secondsUsed, ItemSlot slot, EntityAgent byEntity, BlockSelection blockSel, EntitySelection entitySel)
    {
        Mode mode = GetMode(byEntity);
        EndUse(byEntity); // подія може прийти двічі, друга вже нічого не зробить
        if (byEntity.World.Side != EnumAppSide.Server || slot.Itemstack is null) return;

        if (mode == Mode.Aiming && GetLoadState(slot.Itemstack) == BlackpowderLoadState.Ready)
        {
            PullTrigger(secondsUsed, slot, byEntity);
        }
        else if (mode == Mode.Loading && NextStep(slot, byEntity) is { } step && secondsUsed >= step.Seconds - TimingTolerance)
        {
            FinishStep(step, slot, byEntity);
        }
    }

    public override string GetHeldItemName(ItemStack itemStack)
    {
        BlackpowderLoadState state = GetLoadState(itemStack);
        string status = Lang.Get(LangKeys.Of(state, Spec.Mechanism));
        if (Spec.Capacity > 1 && state == BlackpowderLoadState.Ready) status = Lang.Get("wholdworld:firearm-shots", GetShots(itemStack), Spec.Capacity);
        return Lang.Get("wholdworld:firearm-name", base.GetHeldItemName(itemStack), status);
    }

    public override void GetHeldItemInfo(ItemSlot inSlot, StringBuilder dsc, IWorldAccessor world, bool withDebugInfo)
    {
        base.GetHeldItemInfo(inSlot, dsc, world, withDebugInfo);
        dsc.AppendLine(Spec.Pellets > 1
            ? Lang.Get("wholdworld:firearm-damage-pellets", Spec.Damage, Spec.Pellets)
            : Lang.Get("wholdworld:firearm-damage", Spec.Damage));
        if (Spec.BlastRadius > 0) dsc.AppendLine(Lang.Get("wholdworld:weapon-blast", Spec.BlastRadius));
        if (Spec.Capacity > 1) dsc.AppendLine(Lang.Get("wholdworld:firearm-capacity", Spec.Capacity));

        double loose = Math.Round(Spec.PowderSeconds + Spec.BallSeconds + Spec.PrimeSeconds, 1);
        dsc.AppendLine(Spec.CartridgeSeconds > 0
            ? Lang.Get("wholdworld:firearm-reload", loose, Spec.CartridgeSeconds)
            : Lang.Get("wholdworld:firearm-reload-only", loose));
        if (IsCrossbow) return;
        dsc.AppendLine(Lang.Get("wholdworld:firearm-misfire",
            (int)MathF.Round(Spec.DryMisfireChance * 100), (int)MathF.Round(Spec.RainMisfireChance * 100)));
    }

    public override WorldInteraction[] GetHeldInteractionHelp(ItemSlot inSlot)
    {
        BlackpowderLoadState state = inSlot.Itemstack is { } stack ? GetLoadState(stack) : BlackpowderLoadState.Empty;
        List<ItemStack> materials = [];
        if (state == BlackpowderLoadState.Empty && Spec.CartridgeSeconds > 0) materials.Add(StackOf(LoadingMaterial.PaperCartridge));
        if (BlackpowderLoadCycle.RequiredMaterial(state, Spec) is { } required) materials.Add(StackOf(required));

        var action = new WorldInteraction
        {
            ActionLangCode = state switch
            {
                BlackpowderLoadState.Ready => "wholdworld:heldhelp-aim",
                BlackpowderLoadState.PowderLoaded when IsCrossbow => "wholdworld:heldhelp-load-bolt",
                _ when IsCrossbow => "wholdworld:heldhelp-draw",
                BlackpowderLoadState.PowderLoaded when Spec.Ammo == LoadingMaterial.Grenade => "wholdworld:heldhelp-load-grenade",
                BlackpowderLoadState.PowderLoaded => "wholdworld:heldhelp-load-ball",
                BlackpowderLoadState.BallLoaded => "wholdworld:heldhelp-prime",
                _ => "wholdworld:heldhelp-load-powder"
            },
            MouseButton = EnumMouseButton.Right,
            Itemstacks = materials.Count > 0 ? [.. materials] : null
        };
        return new[] { action }.Append(base.GetHeldInteractionHelp(inSlot));
    }

    private static Mode GetMode(EntityAgent entity) => (Mode)entity.Attributes.GetInt(ModeAttribute);

    private static void SetMode(EntityAgent entity, Mode mode) => entity.Attributes.SetInt(ModeAttribute, (int)mode);

    private void EndUse(EntityAgent byEntity)
    {
        SetMode(byEntity, Mode.None);
        byEntity.Attributes.SetInt("aiming", 0);
        byEntity.AnimManager.StopAnimation(AimAnimation);
        byEntity.AnimManager.StopAnimation(LoadAnimation);
    }

    private LoadStep? NextStep(ItemSlot slot, EntityAgent byEntity)
        => slot.Itemstack is { } stack
            ? BlackpowderLoadCycle.NextStep(GetLoadState(stack), Spec, material => IsCreative(byEntity)
                ? material != LoadingMaterial.PaperCartridge
                : CountMaterial(byEntity, material) >= Spec.Capacity)
            : null;

    private void FinishStep(LoadStep step, ItemSlot slot, EntityAgent byEntity)
    {
        if (step.Consumes is { } material && !IsCreative(byEntity))
        {
            TakeMaterial(byEntity, material, step.Quantity);
        }

        // Повторне підсипання полиці після осічки зарядів не додає.
        if (step.Consumes == Spec.Ammo || step.Consumes == LoadingMaterial.PaperCartridge)
        {
            slot.Itemstack!.Attributes.SetInt(ShotsAttribute, Spec.Capacity);
        }

        SetLoadState(slot.Itemstack!, step.To);
        slot.MarkDirty();
        BlackpowderEffects.Lock(byEntity, null);
    }

    private void PullTrigger(float aimedSeconds, ItemSlot slot, EntityAgent byEntity)
    {
        IWorldAccessor world = byEntity.World;
        Vec3d eyes = byEntity.Pos.XYZ.Add(0, byEntity.LocalEyePos.Y, 0);
        var conditions = new FiringConditions(RainOn(byEntity, eyes), byEntity.IsEyesSubmerged());
        bool misfired = BlackpowderMisfireCalculator.Misfires(Spec, conditions, world.Rand.NextDouble());

        (BlackpowderLoadState state, int shots) = BlackpowderLoadCycle.AfterTrigger(misfired, GetShots(slot.Itemstack!));
        SetLoadState(slot.Itemstack!, state);
        slot.Itemstack!.Attributes.SetInt(ShotsAttribute, shots);
        slot.MarkDirty();

        if (misfired)
        {
            BlackpowderEffects.Misfire(byEntity, eyes.AheadCopy(0.6, byEntity.Pos.Pitch, byEntity.Pos.Yaw));
            NotifyMisfire(byEntity, conditions);
            return;
        }

        float spread = BlackpowderAccuracy.GetSpread(Spec, aimedSeconds, byEntity.Controls.TriesToMove);
        Vec3d direction = eyes.AheadCopy(1, byEntity.Pos.Pitch, byEntity.Pos.Yaw).Sub(eyes);
        for (int pellet = 0; pellet < Spec.Pellets; pellet++)
        {
            double angle = world.Rand.NextDouble() * Math.PI * 2, offset = Math.Sqrt(world.Rand.NextDouble()) * spread;
            direction = eyes.AheadCopy(1, byEntity.Pos.Pitch + Math.Sin(angle) * offset, byEntity.Pos.Yaw + Math.Cos(angle) * offset).Sub(eyes);
            SpawnShot(byEntity, slot, eyes, direction);
        }

        if (IsCrossbow) BlackpowderEffects.Release(byEntity);
        else BlackpowderEffects.Shot(byEntity, eyes + direction * (Spec.LongGun ? 1.6 : 1.0) + new Vec3d(0, -0.12, 0), direction, Spec.LongGun);
        GunfireNoise.Alert(byEntity, Spec.NoiseRadius);
        DamageItem(world, byEntity, slot);
    }

    private void SpawnShot(EntityAgent byEntity, ItemSlot slot, Vec3d from, Vec3d direction)
    {
        IWorldAccessor world = byEntity.World;
        if (Spec.BlastRadius > 0)
        {
            EntityArtilleryShot.Launch("flying_grenade", byEntity, from, direction * (Spec.MuzzleSpeed * MotionPerSecond), world, Spec.Damage, Spec.BlastRadius);
            return;
        }

        string code = IsCrossbow ? EntityBlackpowderShot.BoltCode : EntityBlackpowderShot.EntityCode;
        Entity shot = world.ClassRegistry.CreateEntity(world.GetEntityType(new AssetLocation(code)));
        var projectile = (IProjectile)shot;
        projectile.FiredBy = byEntity;
        projectile.Damage = Spec.Damage;
        projectile.DamageTier = Spec.DamageTier;
        projectile.WeaponStack = slot.Itemstack;
        projectile.DropOnImpactChance = 0;
        projectile.IgnoreInvFrames = Spec.Pellets > 1 || Spec.Capacity > 1;

        shot.Pos.SetPosWithDimension(from);
        shot.Pos.Motion.Set(direction * Spec.MuzzleSpeed);
        shot.World = world;
        projectile.PreInitialize();
        world.SpawnPriorityEntity(shot);
    }

    private static float RainOn(EntityAgent entity, Vec3d at)
        => entity.World.BlockAccessor.GetRainMapHeightAt((int)at.X, (int)at.Z) > at.Y
            ? 0
            : entity.Api.ModLoader.GetModSystem<WeatherSystemBase>().GetPrecipitation(at);

    private static void NotifyMisfire(EntityAgent byEntity, FiringConditions conditions)
    {
        if (byEntity is not EntityPlayer { Player: IServerPlayer player }) return;
        string key = conditions.Submerged ? "wholdworld:firearm-misfire-water"
            : conditions.Rain > 0 ? "wholdworld:firearm-misfire-rain"
            : "wholdworld:firearm-misfire-dry";
        player.SendIngameError(MisfireErrorCode, Lang.GetL(player.LanguageCode, key));
    }

    private void ShowMissingMaterial(ICoreClientAPI client, ItemStack stack)
        => client.TriggerIngameError(client, "wholdworld-nomaterial", Lang.Get(
            BlackpowderLoadCycle.RequiredMaterial(GetLoadState(stack), Spec) switch
            {
                LoadingMaterial.LeadShot => "wholdworld:firearm-need-ball",
                LoadingMaterial.CrossbowBolt => "wholdworld:firearm-need-bolt",
                LoadingMaterial.Grenade => "wholdworld:firearm-need-grenade",
                _ when Spec.CartridgeSeconds <= 0 => "wholdworld:firearm-need-powder-only",
                _ => "wholdworld:firearm-need-powder"
            }, Spec.Capacity));

    private static bool IsCreative(EntityAgent entity)
        => entity is EntityPlayer { Player.WorldData.CurrentGameMode: EnumGameMode.Creative };

    private static int CountMaterial(EntityAgent entity, LoadingMaterial material) => MaterialSlots(entity, material).Sum(slot => slot.StackSize);

    private static void TakeMaterial(EntityAgent entity, LoadingMaterial material, int quantity)
    {
        foreach (ItemSlot slot in MaterialSlots(entity, material))
        {
            if (quantity <= 0) return;
            quantity -= slot.TakeOut(Math.Min(quantity, slot.StackSize))?.StackSize ?? 0;
            slot.MarkDirty();
        }
    }

    private static List<ItemSlot> MaterialSlots(EntityAgent entity, LoadingMaterial material)
    {
        AssetLocation code = CodeOf(material);
        List<ItemSlot> found = [];
        entity.WalkInventory(slot =>
        {
            if (slot is not ItemSlotCreative && slot.Itemstack?.Collectible.Code == code) found.Add(slot);
            return true;
        });
        return found;
    }

    private ItemStack StackOf(LoadingMaterial material) => new(api.World.GetItem(CodeOf(material)));

    private static AssetLocation CodeOf(LoadingMaterial material) => material switch
    {
        LoadingMaterial.Blackpowder => new AssetLocation("wholdworld", "blackpowder"),
        LoadingMaterial.LeadShot => new AssetLocation("wholdworld:lead_shot"),
        LoadingMaterial.PaperCartridge => new AssetLocation("wholdworld:paper_cartridge"),
        LoadingMaterial.CrossbowBolt => new AssetLocation("wholdworld:crossbow_bolt"),
        LoadingMaterial.Grenade => new AssetLocation("wholdworld:blackpowder_grenade"),
        _ => throw new ArgumentOutOfRangeException(nameof(material), material, null)
    };
}
