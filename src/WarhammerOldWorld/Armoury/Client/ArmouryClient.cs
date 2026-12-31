using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Armoury.Network;
using WarhammerOldWorld.Core;

namespace WarhammerOldWorld.Armoury.Client;

/// <summary>Вікна верстака й прилавка. Нічого не вирішує сам, лише надсилає запити.</summary>
public sealed class ArmouryClient
{
    private readonly ICoreClientAPI api;
    private readonly IClientNetworkChannel channel;
    private GuiDialogArmsStall? stall;

    public ArmouryClient(ICoreClientAPI api)
    {
        this.api = api;
        channel = api.Network.GetChannel(ArmouryChannel.Name).SetMessageHandler<StallPacket>(OnStall);
    }

    public void OpenBench(BlockPos pos)
        => new GuiDialogArmourersBench(api, pos, code => Send(pos, ArmouryAction.Assemble, code)).TryOpen();

    private void OnStall(StallPacket packet)
    {
        if (packet.Result != TradeResult.Ok) api.TriggerIngameError(this, "wholdworld-trade", Lang.Get(LangKeys.Of(packet.Result)));
        if (stall?.IsOpened() == true && !packet.Open)
        {
            stall.Update(packet);
            return;
        }

        if (!packet.Open) return;
        stall?.TryClose();
        var pos = new BlockPos(packet.X, packet.Y, packet.Z, api.World.Player.Entity.Pos.Dimension);
        stall = new GuiDialogArmsStall(api, pos, packet, (action, code) => Send(pos, action, code));
        stall.TryOpen();
    }

    private void Send(BlockPos pos, ArmouryAction action, string code)
        => channel.SendPacket(new ArmouryActionPacket { X = pos.X, Y = pos.Y, Z = pos.Z, Action = action, Code = code });
}

internal static class ArmouryText
{
    public static string Money(int shillings)
    {
        (int crowns, int rest) = Wallet.Split(shillings);
        return crowns == 0 ? Lang.Get("wholdworld:money-shillings", rest)
            : rest == 0 ? Lang.Get("wholdworld:money-crowns", crowns)
            : Lang.Get("wholdworld:money-both", crowns, rest);
    }

    public static ItemStack? Stack(IWorldAccessor world, string code, int quantity = 1)
        => world.GetItem(new AssetLocation(code)) is { Id: > 0 } item ? new ItemStack(item, quantity) : null;
}
