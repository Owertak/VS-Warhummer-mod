using ProtoBuf;
using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Armoury.Blocks;
using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Armoury.Network;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Armoury.Systems;

/// <summary>Складання на верстаку й торгівля на прилавку. Гроші, запас і частини рахує лише сервер.</summary>
public sealed class ArmouryServer
{
    private const double MaxDistance = 8;
    private const string ModDataKey = "wholdworld:trade_ledger";

    private static readonly AssetLocation CrownCode = new("wholdworld:gold_crown");
    private static readonly AssetLocation ShillingCode = new("wholdworld:silver_shilling");
    private static readonly AssetLocation HammerSound = new("game:sounds/effect/anvilhit");
    private static readonly AssetLocation CoinSound = new("game:sounds/effect/cashregister");

    private readonly ICoreServerAPI api;
    private readonly WarhammerCoreModSystem core;
    private readonly IServerNetworkChannel channel;

    public ArmouryServer(ICoreServerAPI api, WarhammerCoreModSystem core)
    {
        this.api = api;
        this.core = core;
        channel = api.Network.GetChannel(ArmouryChannel.Name).SetMessageHandler<ArmouryActionPacket>(HandleAction);
    }

    public void HandleAction(IServerPlayer player, ArmouryActionPacket packet)
    {
        // Дані прийшли від клієнта: блок має існувати, а гравець стояти поруч.
        var pos = new BlockPos(packet.X, packet.Y, packet.Z, player.Entity.Pos.Dimension);
        if (!player.Entity.Alive || player.Entity.Pos.DistanceTo(pos.ToVec3d().Add(0.5, 0.5, 0.5)) > MaxDistance) return;

        if (packet.Action == ArmouryAction.Assemble) Assemble(player, pos, packet.Code ?? "");
        else if (api.World.BlockAccessor.GetBlockEntity(pos) is BEArmsStall stall && GoodsRegistry.Find(packet.Code ?? "") is { } goods)
        {
            TradeResult result = packet.Action == ArmouryAction.Buy ? Buy(player, stall.StateId, goods) : Sell(player, stall.StateId, goods);
            if (result == TradeResult.Ok) api.World.PlaySoundAt(CoinSound, pos.X + 0.5, pos.Y + 1, pos.Z + 0.5, null, true, 12);
            ShowStall(player, pos, result, open: false);
        }
    }

    public void ShowStall(IServerPlayer player, BlockPos pos, TradeResult result, bool open)
    {
        if (api.World.BlockAccessor.GetBlockEntity(pos) is not BEArmsStall stall) return;
        TradeLedger ledger = Load(player);
        channel.SendPacket(
            new StallPacket
            {
                X = pos.X,
                Y = pos.Y,
                Z = pos.Z,
                StateId = stall.StateId,
                Standing = StandingOf(player, stall.StateId),
                Purse = ledger.PurseLeft(stall.StateId),
                Stock = GoodsRegistry.SoldIn(stall.StateId).ToDictionary(g => g.Code, g => ledger.StockLeft(g, stall.StateId)),
                Open = open,
                Result = result
            },
            player);
    }

    private void Assemble(IServerPlayer player, BlockPos pos, string output)
    {
        if (api.World.BlockAccessor.GetBlock(pos) is not BlockArmourersBench) return;
        if (!api.World.Claims.TryAccess(player, pos, EnumBlockAccessFlags.Use)) return;
        if (AssemblyRegistry.Find(output) is not { } assembly || !assembly.CanAssemble(code => PlayerItems.Count(player, new AssetLocation(code)))) return;

        foreach (AssemblyPart part in assembly.Parts) PlayerItems.TryRemove(player, new AssetLocation(part.Code), part.Quantity);
        PlayerItems.Give(player, new AssetLocation(assembly.Output), 1);
        api.World.PlaySoundAt(HammerSound, pos.X + 0.5, pos.Y + 1, pos.Z + 0.5, null, true, 16);
    }

    private TradeResult Buy(IServerPlayer player, string stateId, GoodsSpec goods)
    {
        TradeLedger ledger = Load(player);
        FactionStanding standing = StandingOf(player, stateId);
        int crowns = PlayerItems.Count(player, CrownCode), shillings = PlayerItems.Count(player, ShillingCode);
        TradeResult result = ledger.CanBuy(goods, stateId, standing, crowns * Pricing.ShillingsPerCrown + shillings);
        if (result != TradeResult.Ok) return result;

        Payment payment = Wallet.Pay(crowns, shillings, Pricing.BuyPrice(goods, standing))!.Value;
        PlayerItems.TryRemove(player, CrownCode, payment.Crowns);
        PlayerItems.TryRemove(player, ShillingCode, payment.Shillings);
        PlayerItems.Give(player, ShillingCode, payment.Change);
        PlayerItems.Give(player, new AssetLocation(goods.Code), goods.Lot);
        ledger.RecordPurchase(goods, stateId);
        Save(player, ledger);
        return result;
    }

    private TradeResult Sell(IServerPlayer player, string stateId, GoodsSpec goods)
    {
        TradeLedger ledger = Load(player);
        var code = new AssetLocation(goods.Code);
        // Найзношеніший предмет іде першим, щоб випадково не продати новий.
        ItemSlot? slot = PlayerItems.Slots(player, code).MinBy(Condition);
        int price = slot is null ? 0 : Pricing.SellPrice(goods, goods.Lot == 1 ? Condition(slot) : 1);
        TradeResult result = ledger.CanSell(goods, stateId, PlayerItems.Count(player, code), price);
        if (result != TradeResult.Ok) return result;

        if (goods.Lot == 1)
        {
            slot!.TakeOut(1);
            slot.MarkDirty();
        }
        else
        {
            PlayerItems.TryRemove(player, code, goods.Lot);
        }

        (int crowns, int shillings) = Wallet.Split(price);
        PlayerItems.Give(player, CrownCode, crowns);
        PlayerItems.Give(player, ShillingCode, shillings);
        ledger.RecordSale(stateId, price);
        Save(player, ledger);
        return result;
    }

    private static double Condition(ItemSlot slot)
    {
        CollectibleObject item = slot.Itemstack!.Collectible;
        int max = item.GetMaxDurability(slot.Itemstack);
        return max > 1 ? (double)item.GetRemainingDurability(slot.Itemstack) / max : 1;
    }

    private FactionStanding StandingOf(IServerPlayer player, string stateId)
        => core.Factions.TryGet(stateId, out FactionDefinition? state)
            ? ReputationRules.GetStanding(ReputationSystem.GetLedger(player).Get(state))
            : FactionStanding.Neutral;

    private TradeLedger Load(IServerPlayer player)
    {
        SavedTrade? saved = player.GetModData<SavedTrade?>(ModDataKey);
        var ledger = new TradeLedger(saved?.Period ?? 0, saved?.Used);
        ledger.Advance(api.World.Calendar.TotalDays);
        return ledger;
    }

    private static void Save(IServerPlayer player, TradeLedger ledger)
        => player.SetModData(ModDataKey, new SavedTrade { Period = ledger.Period, Used = new Dictionary<string, int>(ledger.Used) });

    [ProtoContract]
    private sealed class SavedTrade
    {
        [ProtoMember(1)]
        public int Period { get; set; }

        [ProtoMember(2)]
        public Dictionary<string, int> Used { get; set; } = [];
    }
}
