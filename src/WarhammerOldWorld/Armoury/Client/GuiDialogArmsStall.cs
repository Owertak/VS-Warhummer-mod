using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Armoury.Network;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Client;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Armoury.Client;

/// <summary>Вікно прилавка: ціни, запас, кнопки купівлі та продажу.</summary>
public sealed class GuiDialogArmsStall(ICoreClientAPI capi, BlockPos pos, StallPacket packet, Action<ArmouryAction, string> send)
    : GuiDialogCatalog(Lang.Get("wholdworld:stall-title"), "wholdworld-stall", pos, capi)
{
    private static readonly GoodsCategory[] Categories = Enum.GetValues<GoodsCategory>();
    private StallPacket state = packet;

    protected override string Header
        => Lang.Get("wholdworld:stall-header", ArmouryText.Money(Count("wholdworld:gold_crown") * Pricing.ShillingsPerCrown + Count("wholdworld:silver_shilling")),
            Lang.Get(LangKeys.Of(state.Standing)), ArmouryText.Money(state.Purse));

    protected override IReadOnlyList<string> Sections => [.. Categories.Select(c => Lang.Get(LangKeys.Of(c)))];

    public void Update(StallPacket fresh)
    {
        state = fresh;
        Rebuild();
    }

    protected override IReadOnlyList<CatalogRow> Rows(int section)
    {
        List<CatalogRow> rows = [];
        foreach (GoodsSpec goods in GoodsRegistry.SoldIn(state.StateId).Where(g => g.Category == Categories[section]))
        {
            if (ArmouryText.Stack(capi.World, goods.Code, goods.Lot) is not { } icon) continue;
            int stock = state.Stock.GetValueOrDefault(goods.Code), carried = Count(goods.Code);
            bool trusted = state.Standing >= goods.Standing;
            string details = trusted
                ? Lang.Get("wholdworld:stall-stock", stock, carried)
                : Lang.Get("wholdworld:stall-needs-standing", Lang.Get(LangKeys.Of(goods.Standing)));
            string title = goods.Lot > 1 ? Lang.Get("wholdworld:stall-lot", icon.GetName(), goods.Lot) : icon.GetName();

            rows.Add(new CatalogRow(icon, title, details,
            [
                new CatalogButton(Lang.Get("wholdworld:stall-buy", ArmouryText.Money(Pricing.BuyPrice(goods, state.Standing))),
                    trusted && stock > 0, () => send(ArmouryAction.Buy, goods.Code)),
                new CatalogButton(Lang.Get("wholdworld:stall-sell", ArmouryText.Money(Pricing.SellPrice(goods))),
                    carried >= goods.Lot && Pricing.SellPrice(goods) > 0, () => send(ArmouryAction.Sell, goods.Code))
            ]));
        }

        return rows;
    }

    private int Count(string code) => PlayerItems.Count(capi.World.Player, new AssetLocation(code));
}
