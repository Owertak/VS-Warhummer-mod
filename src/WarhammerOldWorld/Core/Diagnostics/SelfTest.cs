using Vintagestory.API.Common;
using Vintagestory.API.Config;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Domain.VisualIdentity;
using WarhammerOldWorld.Core.Systems;
using WarhammerOldWorld.Factions.Empire.Domain;

namespace WarhammerOldWorld.Core.Diagnostics;

/// <summary>
/// Перевірка живого сервера для /wh_selftest. Рядки з маркерами читає tools/colab_smoke_test.py,
/// тому їхній формат не локалізується.
/// </summary>
public sealed class SelfTest(
    ICoreAPI api, ILogger logger, OldWorldMapSystem map, FactionRegistry factions, WarhammerCoreConfig config,
    IReadOnlyList<(string Name, Func<(bool Ok, string Detail)> Check)> moduleChecks)
{
    public const string PassMarker = "[WH_SELFTEST_PASS]";
    public const string FailMarker = "[WH_SELFTEST_FAIL]";

    private const string Domain = "wholdworld";
    private const double SurfaceY = 110;
    private const int MinimumCultureVariants = 600;
    private static readonly string[] RequiredLanguages = ["uk", "en"];
    private static readonly string[] RequiredItems =
    [
        .. FirearmRegistry.All.Select(f => f.Code), .. StateWeaponRegistry.All.Select(w => w.Code),
        "blackpowder", "lead_shot", "paper_cartridge", "silvered_ingot", "gold_crown", "silver_shilling"
    ];
    private static readonly string[] RequiredBlocks =
    [
        "contract_board-north", "tavern_sign_reikland-north", "imperial_lantern-up",
        "heraldic_banner-reikland-wall-north", "heraldic_banner-nuln-wall-north",
        "heraldic_banner-middenland-standing-north", "heraldic_banner-sylvania-standing-north"
    ];

    public (int Passed, int Total) Run()
    {
        (string Name, Func<(bool Ok, string Detail)> Check)[] checks =
        [
            ("map", CheckMap),
            ("factions", CheckFactions),
            ("localization", CheckLocalization),
            ("corruption", CheckCorruption),
            ("combat", CheckCombat),
            ("visual-identity", CheckVisualIdentity),
            ("content", CheckContent),
            ("creative-tab", CheckCreativeTab),
            ("culture-pack", CheckCulturePack),
            .. moduleChecks
        ];

        int passed = 0;
        foreach ((string name, Func<(bool Ok, string Detail)> check) in checks)
        {
            (bool ok, string detail) = Execute(check);
            if (ok) passed++;
            logger.Notification("[WH_SELFTEST] check={0} status={1} detail={2}", name, ok ? "pass" : "fail", detail);
        }

        string marker = passed == checks.Length ? PassMarker : FailMarker;
        logger.Notification("{0} passed={1} total={2}", marker, passed, checks.Length);
        return (passed, checks.Length);
    }

    private static (bool Ok, string Detail) Execute(Func<(bool Ok, string Detail)> check)
    {
        try
        {
            return check();
        }
        catch (Exception e)
        {
            return (false, e.GetType().Name + ": " + e.Message);
        }
    }

    private (bool, string) CheckMap()
    {
        if (!map.IsReady) return (false, "map center is not resolved");

        OldWorldProvinceRegistry registry = map.Registry;
        LandmarkId[] misplaced = [.. registry.Landmarks
            .Where(l => registry.GetProvinceAt(l.X, l.Province == ProvinceId.UnderEmpire ? 0 : SurfaceY, l.Z).Id != l.Province)
            .Select(l => l.Id)];
        return misplaced.Length > 0
            ? (false, "misplaced landmarks: " + string.Join(',', misplaced))
            : (true, $"provinces={registry.Provinces.Count} landmarks={registry.Landmarks.Count} radius={registry.WorldRadius:0}");
    }

    private (bool, string) CheckFactions()
    {
        // Незареєстрований власник провінції це норма: його модуль ще не встановлено.
        string[] homeless = [.. factions.All.Select(f => f.Id).Except(map.Registry.Provinces.Select(p => p.OwnerFactionId))];
        return homeless.Length > 0
            ? (false, "factions without a province: " + string.Join(',', homeless))
            : (true, "registered=" + string.Join(',', factions.All.Select(f => f.Id)));
    }

    private (bool, string) CheckLocalization()
    {
        string[] keys = [.. LangKeys.All, .. factions.All.Select(f => f.NameKey)];
        string[] missing = [.. RequiredLanguages.SelectMany(language => keys
            .Where(key => !Lang.AvailableLanguages.TryGetValue(language, out ITranslationService? service)
                          || !service.HasTranslation(key, false, false))
            .Select(key => language + "/" + key))];
        return missing.Length > 0 ? (false, "missing: " + string.Join(',', missing)) : (true, $"keys={keys.Length}");
    }

    private (bool, string) CheckCorruption()
    {
        var calculator = new CorruptionCalculator(config.Corruption);
        var exposure = new CorruptionExposure(CorruptionType.Chaos, 100, false, 0, 60);
        CorruptionState damned = calculator.Advance(CorruptionState.Clean, exposure);
        CorruptionState cleansed = CorruptionCalculator.Cleanse(damned, CleanseMethod.SigmarRitual, CorruptionCalculator.MaxValue);
        return (damned.Tier == CorruptionTier.Damnation && cleansed == CorruptionState.Clean, "escalate and cleanse");
    }

    private (bool, string) CheckCombat()
    {
        var stamina = new CombatStaminaState(config.CombatStamina);
        return (stamina.TryDodge() && stamina.IsInvulnerable, $"stamina={stamina.Current:0}/{config.CombatStamina.Max:0}");
    }

    private (bool, string) CheckVisualIdentity()
    {
        string[] missing = [.. factions.All.Select(f => f.Id).Where(id => !StateVisualRegistry.TryGet(id, out _))];
        return missing.Length > 0
            ? (false, "factions without a profile: " + string.Join(',', missing))
            : (true, $"profiles={StateVisualRegistry.All.Count}");
    }

    private (bool, string) CheckContent()
    {
        string[] missing =
        [
            .. RequiredItems.Where(code => api.World.GetItem(new AssetLocation(Domain, code)) is null or { Id: 0 }),
            .. RequiredBlocks.Where(code => api.World.GetBlock(new AssetLocation(Domain, code)) is null or { Id: 0 })
        ];
        bool shot = api.World.GetEntityType(new AssetLocation(Domain, "blackpowder_shot")) is not null;
        return missing.Length > 0 || !shot
            ? (false, "missing: " + string.Join(',', missing) + (shot ? "" : " blackpowder_shot"))
            : (true, $"items={RequiredItems.Length} blocks={RequiredBlocks.Length}");
    }

    /// <summary>
    /// Культурний пак завантажився цілком: жоден варіант не загубився, а скрині, двері й ліжка дістали
    /// саме ті класи й поведінки гри, без яких вони лишаться нерухомими декораціями.
    /// </summary>
    private (bool, string) CheckCulturePack()
    {
        Block[] pack = [.. api.World.Blocks.Where(b => b.Code?.Domain == Domain && b.Code.Path.StartsWith("cu_", StringComparison.Ordinal))];
        int variants = pack.Select(b => b.FirstCodePart() + "/" + (b.Variant["culture"] ?? b.Variant["kind"])).Distinct().Count();
        string[] broken = [.. pack.Where(b => b.FirstCodePart() switch
        {
            "cu_chest" or "cu_cabinet" or "cu_cask" or "cu_loot" => b.GetType().Name != "BlockGenericTypedContainer" || b.EntityClass is null,
            "cu_bed" or "cu_cot" => b.GetType().Name != "BlockBed",
            "cu_door" or "cu_gate" => !b.BlockEntityBehaviors.Any(e => e.Name == "Door"),
            _ => b.Id == 0
        }).Select(b => b.Code.Path)];
        return broken.Length > 0 || variants < MinimumCultureVariants
            ? (false, $"variants={variants} broken={string.Join(',', broken.Take(8))}")
            : (true, $"variants={variants} blocks={pack.Length}");
    }

    /// <summary>Кожна родина предметів і блоків мода має хоч один варіант у власній вкладці творчого інвентаря.</summary>
    private (bool, string) CheckCreativeTab()
    {
        CollectibleObject[] own = [.. api.World.Collectibles.Where(c => c.Code?.Domain == Domain)];
        // Контейнери стоять у вкладці стосиками з типом, решта кодами варіантів.
        CollectibleObject[] shown = [.. own.Where(c => c.CreativeInventoryTabs?.Contains(Domain) == true
                                                     || c.CreativeInventoryStacks?.Any(s => s.Tabs.Contains(Domain)) == true)];
        string[] hidden = [.. own.Select(Family).Except(shown.Select(Family))];
        bool ordered = api.Assets.Get(new AssetLocation("game", "config/creativetabs.json")).ToText().Contains($"\"{Domain}\"");
        return hidden.Length > 0 || !ordered
            ? (false, "hidden: " + string.Join(',', hidden) + (ordered ? "" : " creativetabs.json"))
            : (true, $"families={shown.Select(Family).Distinct().Count()} stacks={shown.Length}");

        static string Family(CollectibleObject c) => $"{c.ItemClass}:{c.FirstCodePart()}";
    }
}
