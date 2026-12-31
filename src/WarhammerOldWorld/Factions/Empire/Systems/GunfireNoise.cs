using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.GameContent;
using WarhammerOldWorld.Core.Systems;

namespace WarhammerOldWorld.Factions.Empire.Systems;

/// <summary>Гучна подія пострілу: ворожі істоти поблизу чують його і йдуть на стрільця.</summary>
public static class GunfireNoise
{
    private const string AggressiveState = "aggressiveondamage";

    /// <returns>Скільки істот почули постріл.</returns>
    public static int Alert(Entity shooter, float radius)
    {
        Entity[] listeners = shooter.World.GetEntitiesAround(
            shooter.Pos.XYZ, radius, radius / 2, e => e is EntityAgent { Alive: true } and not EntityPlayer && CreatureProfile.IsHostile(e));

        // Нульова шкода: завдання ШІ запам'ятовують кривдника так само, як після справжнього влучання.
        var source = new DamageSource
        {
            Source = shooter is EntityPlayer ? EnumDamageSource.Player : EnumDamageSource.Entity,
            SourceEntity = shooter,
            Type = EnumDamageType.PiercingAttack
        };
        foreach (Entity listener in listeners)
        {
            listener.GetBehavior<EntityBehaviorEmotionStates>()?.TryTriggerState(AggressiveState, 0, shooter.EntityId);
            listener.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.OnEntityHurt(source, 0);
        }

        return listeners.Length;
    }
}
