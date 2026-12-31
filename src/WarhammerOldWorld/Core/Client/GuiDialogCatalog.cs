using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;

namespace WarhammerOldWorld.Core.Client;

/// <param name="Enabled">false показує кнопку сірою.</param>
public sealed record CatalogButton(string Label, bool Enabled, Action Press);

public sealed record CatalogRow(ItemStack Icon, string Title, string Details, IReadOnlyList<CatalogButton> Buttons);

/// <summary>Вікно зі списком предметів: розділи вгорі, рядок з іконкою та кнопками, сторінки внизу.</summary>
public abstract class GuiDialogCatalog : GuiDialogBlockEntity
{
    private const int RowsPerPage = 6;
    private const double IconSize = 48;
    private const double TextWidth = 430;
    private const double ButtonWidth = 150;
    private const double RowHeight = 64;
    private const double Gap = 8;
    private const double TotalWidth = IconSize + TextWidth + ButtonWidth + Gap * 4;

    private readonly string composerKey;
    private readonly List<IInventory> watched = [];
    private int section;
    private int page;

    protected GuiDialogCatalog(string title, string composerKey, BlockPos pos, ICoreClientAPI capi)
        : base(title, pos, capi) => this.composerKey = composerKey;

    /// <summary>Рядок під заголовком.</summary>
    protected abstract string Header { get; }

    protected abstract IReadOnlyList<string> Sections { get; }

    protected abstract IReadOnlyList<CatalogRow> Rows(int section);

    public override void OnGuiOpened()
    {
        base.OnGuiOpened();
        foreach (string name in new[] { GlobalConstants.hotBarInvClassName, GlobalConstants.backpackInvClassName })
        {
            if (capi.World.Player.InventoryManager.GetOwnInventory(name) is not { } inventory) continue;
            inventory.SlotModified += OnSlotModified;
            watched.Add(inventory);
        }

        Rebuild();
    }

    public override void OnGuiClosed()
    {
        base.OnGuiClosed();
        foreach (IInventory inventory in watched) inventory.SlotModified -= OnSlotModified;
        watched.Clear();
    }

    protected void Rebuild()
    {
        IReadOnlyList<string> sections = Sections;
        section = Math.Clamp(section, 0, sections.Count - 1);
        IReadOnlyList<CatalogRow> rows = Rows(section);
        int pages = Math.Max(1, (rows.Count + RowsPerPage - 1) / RowsPerPage);
        page = Math.Clamp(page, 0, pages - 1);

        ElementBounds background = ElementBounds.Fill.WithFixedPadding(GuiStyle.ElementToDialogPadding);
        background.BothSizing = ElementSizing.FitToChildren;
        GuiComposer composer = capi.Gui
            .CreateCompo(composerKey, ElementStdBounds.AutosizedMainDialog.WithAlignment(EnumDialogArea.CenterMiddle))
            .AddShadedDialogBG(background)
            .AddDialogTitleBar(DialogTitle, () => TryClose())
            .BeginChildElements(background)
            .AddStaticText(Header, CairoFont.WhiteSmallText(), ElementBounds.Fixed(0, 26, TotalWidth, 24));

        double tabWidth = (TotalWidth - Gap * (sections.Count - 1)) / sections.Count;
        for (int i = 0; i < sections.Count; i++)
        {
            int target = i;
            Button(composer, sections[i], target != section, ElementBounds.Fixed(i * (tabWidth + Gap), 54, tabWidth, 28), () => Show(target, 0));
        }

        double y = 94;
        foreach (CatalogRow row in rows.Skip(page * RowsPerPage).Take(RowsPerPage))
        {
            AddRow(composer, y, row);
            y += RowHeight + Gap;
        }

        y = 94 + RowsPerPage * (RowHeight + Gap);
        Button(composer, Lang.Get("wholdworld:catalog-previous"), page > 0, ElementBounds.Fixed(0, y, 120, 28), () => Show(section, page - 1));
        composer.AddStaticText(Lang.Get("wholdworld:catalog-page", page + 1, pages), CairoFont.WhiteSmallText(), EnumTextOrientation.Center,
            ElementBounds.Fixed(130, y + 4, TotalWidth - 260, 24));
        Button(composer, Lang.Get("wholdworld:catalog-next"), page < pages - 1, ElementBounds.Fixed(TotalWidth - 120, y, 120, 28), () => Show(section, page + 1));

        SingleComposer?.Dispose();
        SingleComposer = composer.EndChildElements().Compose();
    }

    private void AddRow(GuiComposer composer, double y, CatalogRow row)
    {
        double text = IconSize + Gap * 2;
        composer
            .AddInset(ElementBounds.Fixed(0, y, TotalWidth, RowHeight), 2)
            .AddRichtext([new ItemstackTextComponent(capi, row.Icon, IconSize)], ElementBounds.Fixed(Gap, y + (RowHeight - IconSize) / 2, IconSize, IconSize))
            .AddStaticText(row.Title, CairoFont.WhiteSmallText(), ElementBounds.Fixed(text, y + 4, TextWidth, 22))
            .AddStaticText(row.Details, CairoFont.WhiteDetailText(), ElementBounds.Fixed(text, y + 25, TextWidth, 38));

        double height = (RowHeight - 6) / Math.Max(1, row.Buttons.Count);
        for (int i = 0; i < row.Buttons.Count; i++)
        {
            CatalogButton button = row.Buttons[i];
            Button(composer, button.Label, button.Enabled,
                ElementBounds.Fixed(TotalWidth - ButtonWidth - 4, y + 4 + i * height, ButtonWidth, Math.Min(28, height - 4)), button.Press);
        }
    }

    private static void Button(GuiComposer composer, string label, bool enabled, ElementBounds bounds, Action press)
    {
        string key = $"button-{bounds.fixedX}-{bounds.fixedY}";
        composer.AddSmallButton(label, () =>
        {
            press();
            return true;
        }, bounds, EnumButtonStyle.Small, key);
        composer.GetButton(key).Enabled = enabled;
    }

    private void Show(int newSection, int newPage)
    {
        (section, page) = (newSection, newPage);
        Refresh();
    }

    // Кнопка ще обробляє натискання, тому вікно перебудовуємо після неї.
    private void Refresh() => capi.Event.EnqueueMainThreadTask(RebuildIfOpen, "wholdworld-catalog");

    private void OnSlotModified(int slot) => Refresh();

    private void RebuildIfOpen()
    {
        if (IsOpened()) Rebuild();
    }
}
