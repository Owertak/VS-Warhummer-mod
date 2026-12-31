using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Contracts.Domain;
using WarhammerOldWorld.Contracts.Network;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.VisualIdentity;

namespace WarhammerOldWorld.Contracts.Client;

/// <summary>Показує вікно дошки й повідомлення про контракти. Нічого не вирішує сам.</summary>
public sealed class ContractClient
{
    private readonly ICoreClientAPI api;
    private readonly IClientNetworkChannel channel;
    private GuiDialogContractBoard? dialog;

    public ContractClient(ICoreClientAPI api)
    {
        this.api = api;
        channel = api.Network.GetChannel(ContractChannel.Name)
            .SetMessageHandler<ContractBoardPacket>(OnBoard)
            .SetMessageHandler<ContractNoticePacket>(OnNotice);
    }

    private void OnBoard(ContractBoardPacket packet)
    {
        bool wasOpen = dialog?.IsOpened() == true;
        if (!packet.Open && !wasOpen) return;

        dialog?.TryClose();
        dialog = new GuiDialogContractBoard(api, new BlockPos(packet.X, packet.Y, packet.Z, api.World.Player.Entity.Pos.Dimension), packet, Send);
        dialog.TryOpen();
    }

    private void Send(ContractBoardPacket board, string offerId, ContractAction action)
        => channel.SendPacket(new ContractActionPacket { X = board.X, Y = board.Y, Z = board.Z, OfferId = offerId, Action = action });

    private void OnNotice(ContractNoticePacket packet)
    {
        if (ContractRegistry.Find(packet.TemplateId) is not { } template) return;
        string title = Lang.Get(template.TitleKey);
        switch (packet.Notice)
        {
            case ContractNotice.Refused:
                api.TriggerIngameError(this, "wholdworld-contract", Lang.Get(LangKeys.Of(packet.Result)));
                break;
            case ContractNotice.Taken:
                api.ShowChatMessage(Lang.Get("wholdworld:contract-notice-taken", title));
                break;
            case ContractNotice.Abandoned:
                api.ShowChatMessage(Lang.Get("wholdworld:contract-notice-abandoned", title));
                break;
            case ContractNotice.Progress:
                api.ShowChatMessage(Lang.Get("wholdworld:contract-notice-progress", title, packet.Progress, template.Amount));
                break;
            case ContractNotice.ReadyToTurnIn:
                api.ShowChatMessage(Lang.Get("wholdworld:contract-notice-ready", title));
                break;
            case ContractNotice.Paid:
                api.ShowChatMessage(Lang.Get("wholdworld:contract-notice-paid", title, ContractText.Reward(template.Reward),
                    StateVisualRegistry.TryGet(packet.StateId, out StateVisualProfile? state) ? Lang.Get(state.NameKey) : packet.StateId));
                break;
        }
    }
}

internal static class ContractText
{
    public static string Reward(ContractReward reward)
        => Lang.Get("wholdworld:contract-reward", reward.Crowns, reward.Shillings, reward.Favour, reward.Fame);
}
