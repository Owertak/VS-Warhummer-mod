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
    bool LongGun);

public static class FirearmRegistry
{
    private static readonly Dictionary<string, FirearmSpec> ByCode = GameData.Load<FirearmSpec>("firearms.json").ToDictionary(f => f.Code);

    public static IReadOnlyCollection<FirearmSpec> All => ByCode.Values;

    public static FirearmSpec Get(string code) => ByCode[code];
}
