using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Contracts.Domain;
using WarhammerOldWorld.Contracts.Network;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.VisualIdentity;

namespace WarhammerOldWorld.Contracts.Client;

/// <summary>Вікно дошки: список контрактів і кнопки, що надсилають запит серверу.</summary>
public sealed class GuiDialogContractBoard : GuiDialogBlockEntity
{
    private const double TextWidth = 470;
    private const double ButtonWidth = 150;
    private const double RowHeight = 92;
    private const double Gap = 14;

    public GuiDialogContractBoard(
        ICoreClientAPI capi, BlockPos pos, ContractBoardPacket board, Action<ContractBoardPacket, string, ContractAction> send)
        : base(Lang.Get("wholdworld:contract-board-title"), pos, capi)
    {
        ElementBounds background = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
        background.BothSizing = ElementSizing.FitToChildren;

        string owner = StateVisualRegistry.TryGet(board.StateId, out StateVisualProfile? state) ? Lang.Get(state.NameKey) : board.StateId;
        GuiComposer composer = capi.Gui
            .CreateCompo("wholdworld-contractboard-" + pos, ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle))
            .AddShadedDialogBG(background)
            .AddDialogTitleBar(DialogTitle, () => TryClose())
            .BeginChildElements(background)
            .AddStaticText(Lang.Get("wholdworld:contract-board-owner", owner), CairoFont.WhiteSmallText(),
                ElementBounds.Fixed(0, 26, TextWidth + Gap + ButtonWidth, 24));

        double y = 58;
        foreach (ContractEntryPacket entry in board.Entries)
        {
            if (ContractRegistry.Find(entry.TemplateId) is not { } template) continue;
            AddRow(composer, y, entry, template, action => send(board, entry.OfferId, action));
            y += RowHeight + Gap;
        }

        SingleComposer = composer.EndChildElements().Compose();
    }

    private static void AddRow(GuiComposer composer, double y, ContractEntryPacket entry, ContractTemplate template, Action<ContractAction> press)
    {
        string status = Lang.Get("wholdworld:contract-status-line", Lang.Get(LangKeys.Of(entry.Status)), entry.Progress, template.Amount);
        string description = Lang.Get(template.DescriptionKey, template.Amount);
        if (entry.TargetDistance > 0)
        {
            description += " " + Lang.Get("wholdworld:contract-target", entry.TargetDistance, Lang.Get(LangKeys.Of(entry.TargetDirection)));
        }

        composer
            .AddInset(ElementBounds.Fixed(0, y, TextWidth + Gap + ButtonWidth, RowHeight), 2)
            .AddStaticText(Lang.Get(template.TitleKey), CairoFont.WhiteSmallishText(), ElementBounds.Fixed(10, y + 5, TextWidth - 20, 24))
            .AddStaticText(description, CairoFont.WhiteDetailText(), ElementBounds.Fixed(10, y + 30, TextWidth - 20, 40))
            .AddStaticText(ContractText.Reward(template.Reward), CairoFont.WhiteDetailText().WithColor(GuiStyle.ActiveButtonTextColor),
                ElementBounds.Fixed(10, y + 70, TextWidth - 20, 20))
            .AddStaticText(status, CairoFont.WhiteDetailText(), ElementBounds.Fixed(TextWidth, y + 6, ButtonWidth, 34));

        (string Key, ContractAction Action)[] buttons = entry.Status switch
        {
            ContractStatus.Available => [("wholdworld:contract-button-take", ContractAction.Take)],
            ContractStatus.Active => [("wholdworld:contract-button-abandon", ContractAction.Abandon)],
            ContractStatus.ReadyToTurnIn => [("wholdworld:contract-button-turnin", ContractAction.TurnIn)],
            _ => []
        };
        foreach ((string key, ContractAction action) in buttons)
        {
            composer.AddSmallButton(
                Lang.Get(key),
                () =>
                {
                    press(action);
                    return true;
                },
                ElementBounds.Fixed(TextWidth, y + 48, ButtonWidth, 28));
        }
    }
}
