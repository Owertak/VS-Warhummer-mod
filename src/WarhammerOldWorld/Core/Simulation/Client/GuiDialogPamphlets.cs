using Vintagestory.API.Client;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Core.Simulation.Domain;

namespace WarhammerOldWorld.Core.Simulation.Client;

/// <summary>Листівки на дошці: новини краю, чутки й кнопка, що показує місце на карті.</summary>
public sealed class GuiDialogPamphlets : GuiDialogBlockEntity
{
    private const double TextWidth = 430, ButtonWidth = 130, Gap = 12;

    public GuiDialogPamphlets(ICoreClientAPI capi, BlockPos pos, IReadOnlyList<ChronicleEntry> news, IReadOnlyList<string> rumours, Action<ChronicleEntry> show)
        : base(Lang.Get("wholdworld:pamphlets-title"), pos, capi)
    {
        ElementBounds background = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
        background.BothSizing = ElementSizing.FitToChildren;
        GuiComposer composer = capi.Gui
            .CreateCompo("wholdworld-pamphlets-" + pos, ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle))
            .AddShadedDialogBG(background)
            .AddDialogTitleBar(DialogTitle, () => TryClose())
            .BeginChildElements(background);

        double y = 30;
        if (news.Count == 0) y = AddText(composer, Lang.Get("wholdworld:chronicle-empty"), y, TextWidth + Gap + ButtonWidth);
        foreach (ChronicleEntry entry in news)
        {
            composer.AddSmallButton(Lang.Get("wholdworld:pamphlets-show"), () =>
            {
                TryClose();
                show(entry);
                return true;
            }, ElementBounds.Fixed(TextWidth + Gap, y, ButtonWidth, 26));
            y = AddText(composer, Lang.Get("wholdworld:pamphlets-news", ChronicleText.Date(entry), ChronicleText.Of(entry)), y, TextWidth);
        }

        foreach (string rumour in rumours) y = AddText(composer, Lang.Get("wholdworld:pamphlets-rumour", Lang.Get(rumour)), y, TextWidth + Gap + ButtonWidth);
        SingleComposer = composer.EndChildElements().Compose();
    }

    private double AddText(GuiComposer composer, string text, double y, double width)
    {
        CairoFont font = CairoFont.WhiteSmallText();
        double height = Math.Max(30, capi.Gui.Text.GetMultilineTextHeight(font, text, width * RuntimeEnv.GUIScale) / RuntimeEnv.GUIScale + 4);
        composer.AddStaticText(text, font, ElementBounds.Fixed(0, y, width, height));
        return y + height + Gap;
    }
}
