using WarhammerCore.Domain.Combat;
using WarhammerCore.Domain.Corruption;

namespace WarhammerCore;

/// <summary>Налаштування сервера, файл <c>ModConfig/warhammercore.json</c>.</summary>
public sealed class WarhammerCoreConfig
{
    public const string FileName = "warhammercore.json";

    /// <summary>1.0 дає радіус Старого Світу близько 8000 блоків. Зміна зсуває провінції в уже створеному світі.</summary>
    public double WorldScale { get; set; } = 1.0;

    public CorruptionSettings Corruption { get; set; } = new();

    public CombatStaminaSettings CombatStamina { get; set; } = new();
}
