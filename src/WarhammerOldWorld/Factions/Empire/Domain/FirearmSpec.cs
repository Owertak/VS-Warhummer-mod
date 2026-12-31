using WarhammerOldWorld.Core.Domain.Data;

namespace WarhammerOldWorld.Factions.Empire.Domain;

/// <summary>Характеристики порохової зброї, рядок таблиці <c>data/firearms.json</c>.</summary>
/// <param name="Code">Код предмета в домені wholdworld.</param>
/// <param name="AimSeconds">Скільки цілитися до найменшого розкиду.</param>
/// <param name="Spread">Розкид у радіанах після повного прицілювання.</param>
/// <param name="HipSpread">Розкид пострілу навскидку.</param>
/// <param name="MovingSpread">Додатковий розкид на ходу.</param>
/// <param name="NoiseRadius">Радіус у блоках, у якому постріл привертає ворогів.</param>
/// <param name="LongGun">true для рушниць, що спираються на плече.</param>
/// <param name="Ammo">Чим заряджають ствол після пороху; для арбалета це болт після натягування.</param>
/// <param name="Pellets">Скільки снарядів вилітає за один постріл, шкода вказана за кожен.</param>
/// <param name="Capacity">Скільки пострілів дає одне заряджання; стільки ж матеріалів воно забирає.</param>
/// <param name="BlastRadius">Радіус вибуху гранати в блоках; 0 для звичайних куль.</param>
public sealed record FirearmSpec(
    string Code,
    string StateId,
    float Damage,
    int DamageTier,
    float MuzzleSpeed,
    float PowderSeconds,
    float BallSeconds,
    float PrimeSeconds,
    float CartridgeSeconds,
    float AimSeconds,
    float Spread,
    float HipSpread,
    float MovingSpread,
    float DryMisfireChance,
    float RainMisfireChance,
    float NoiseRadius,
    bool LongGun,
    WeaponMechanism Mechanism = WeaponMechanism.Flintlock,
    LoadingMaterial Ammo = LoadingMaterial.LeadShot,
    int Pellets = 1,
    int Capacity = 1,
    float BlastRadius = 0);

public enum WeaponMechanism
{
    Flintlock,

    /// <summary>Без пороху: спершу натягують тятиву, тоді кладуть болт. Дощу не боїться.</summary>
    Crossbow
}

public static class FirearmRegistry
{
    private static readonly Dictionary<string, FirearmSpec> ByCode = GameData.Load<FirearmSpec>("firearms.json").ToDictionary(f => f.Code);

    public static IReadOnlyCollection<FirearmSpec> All => ByCode.Values;

    public static FirearmSpec Get(string code) => ByCode[code];
}
