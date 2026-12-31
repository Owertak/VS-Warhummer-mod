using Vintagestory.API.Common;
using Vintagestory.API.Config;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Core.Diagnostics;

/// <summary>
/// Перевірка живого сервера для /wh_selftest. Рядки з маркерами читає tools/colab_smoke_test.py,
/// тому їхній формат не локалізується.
/// </summary>
public sealed class SelfTest(ILogger logger, OldWorldMapSystem map, FactionRegistry factions, WarhammerCoreConfig config)
{
    public const string PassMarker = "[WH_SELFTEST_PASS]";
    public const string FailMarker = "[WH_SELFTEST_FAIL]";

    private const double SurfaceY = 110;
    private static readonly string[] RequiredLanguages = ["uk", "en"];

    public (int Passed, int Total) Run()
    {
        (string Name, Func<(bool Ok, string Detail)> Check)[] checks =
        [
            ("map", CheckMap),
            ("factions", CheckFactions),
            ("localization", CheckLocalization),
            ("corruption", CheckCorruption),
            ("combat", CheckCombat)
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
}
