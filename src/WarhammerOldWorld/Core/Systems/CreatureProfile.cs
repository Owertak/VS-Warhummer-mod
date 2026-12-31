using Vintagestory.API.Common.Entities;
using Vintagestory.API.Datastructures;
using WarhammerOldWorld.Core.Domain.Combat;

namespace WarhammerOldWorld.Core.Systems;

/// <summary>
/// Бойові риси істоти з її JSON: <c>attributes.wholdworld { traits, armor, hostile }</c>.
/// Істотам гри їх додає assets/wholdworld/patches/creature_profiles.json.
/// </summary>
public static class CreatureProfile
{
    private const string Section = "wholdworld";

    public static CreatureTraits TraitsOf(Entity entity)
    {
        CreatureTraits traits = CreatureTraits.None;
        foreach (string? name in SectionOf(entity)?["traits"].AsArray<string>([]) ?? [])
        {
            if (Enum.TryParse(name, true, out CreatureTraits trait)) traits |= trait;
        }

        return traits;
    }

    /// <summary>Ворог гравців: чує постріли, і його зачіпає розмах меча.</summary>
    public static bool IsHostile(Entity entity) => SectionOf(entity)?["hostile"].AsBool() ?? false;

    /// <summary>Шкода після рис і броні істоти. Обладунки гравців рахує сама гра.</summary>
    public static float ApplyDefense(float damage, WarhammerDamageType type, Entity target)
        => DamageModifierCalculator.Compute(damage, type, TraitsOf(target), SectionOf(target)?["armor"].AsFloat() ?? 0);

    private static JsonObject? SectionOf(Entity entity)
        => entity.Properties.Attributes?[Section] is { Exists: true } section ? section : null;
}
