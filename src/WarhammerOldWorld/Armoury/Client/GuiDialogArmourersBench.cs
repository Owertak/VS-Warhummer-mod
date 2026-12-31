using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Client;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Armoury.Client;

/// <summary>Вікно верстака: які частини потрібні, скільки їх уже є, і кнопка складання.</summary>
public sealed class GuiDialogArmourersBench(ICoreClientAPI capi, BlockPos pos, Action<string> assemble)
    : GuiDialogCatalog(Lang.Get("wholdworld:bench-title"), "wholdworld-bench", pos, capi)
{
    private static readonly AssemblyCategory[] Categories = Enum.GetValues<AssemblyCategory>();

    protected override string Header => Lang.Get("wholdworld:bench-hint");

    protected override IReadOnlyList<string> Sections => [.. Categories.Select(c => Lang.Get(LangKeys.Of(c)))];

    protected override IReadOnlyList<CatalogRow> Rows(int section)
    {
        List<CatalogRow> rows = [];
        foreach (AssemblySpec assembly in AssemblyRegistry.All.Where(a => a.Category == Categories[section]))
        {
            if (ArmouryText.Stack(capi.World, assembly.Output) is not { } output) continue;
            rows.Add(new CatalogRow(output, output.GetName(), string.Join(", ", assembly.Parts.Select(Describe)),
                [new CatalogButton(Lang.Get("wholdworld:bench-assemble"), assembly.CanAssemble(Count), () => assemble(assembly.Output))]));
        }

        return rows;
    }

    private int Count(string code) => PlayerItems.Count(capi.World.Player, new AssetLocation(code));

    private string Describe(AssemblyPart part)
        => Lang.Get("wholdworld:bench-part", ArmouryText.Stack(capi.World, part.Code)?.GetName() ?? part.Code, Math.Min(Count(part.Code), part.Quantity), part.Quantity);
}
