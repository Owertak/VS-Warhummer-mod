using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Core.Domain.Combat;

/// <summary>Особливості холодної зброї, рядок таблиці <c>data/state_weapons.json</c>.</summary>
/// <param name="Code">Код предмета в домені wholdworld.</param>
/// <param name="StaggerBonus">Сила, з якою удар збиває стійку й щит, від 0 до 1.</param>
/// <param name="SweepRadius">Радіус дуги, що зачіпає сусідні цілі; 0 вимикає розмах.</param>
/// <param name="SweepDamageShare">Частка шкоди для сусідніх цілей.</param>
/// <param name="CorruptionPerMinute">Вампірська Порча власника за хвилину носіння на поясі.</param>
/// <param name="MountedMultiplier">У скільки разів сильніший удар із сідла; 1 означає без різниці.</param>
public sealed record StateWeaponSpec(
    string Code,
    string StateId,
    WarhammerDamageType DamageType,
    float StaggerBonus,
    float SweepRadius,
    float SweepDamageShare,
    float CorruptionPerMinute,
    float MountedMultiplier = 1);

public static class StateWeaponRegistry
{
    private static readonly Dictionary<string, StateWeaponSpec> ByCode =
        GameData.Load<StateWeaponSpec>("state_weapons.json").ToDictionary(w => w.Code);

    public static IReadOnlyCollection<StateWeaponSpec> All => ByCode.Values;

    public static StateWeaponSpec Get(string code) => ByCode[code];
}
