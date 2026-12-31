using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Domain.Corruption;

namespace WarhammerOldWorld.Core;

/// <summary>Налаштування сервера, файл <c>ModConfig/warhammercore.json</c>.</summary>
public sealed class WarhammerCoreConfig
{
    public const string FileName = "warhammercore.json";

    /// <summary>1.0 дає радіус Старого Світу близько 8000 блоків. Зміна зсуває провінції в уже створеному світі.</summary>
    public double WorldScale { get; set; } = 1.0;

    /// <summary>Чи ставити таверни вздовж доріг Рейкланду в нових чанках.</summary>
    public bool WaysideTaverns { get; set; } = true;

    public CorruptionSettings Corruption { get; set; } = new();

    public CombatStaminaSettings CombatStamina { get; set; } = new();
}
