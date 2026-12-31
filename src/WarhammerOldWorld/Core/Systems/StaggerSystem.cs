using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.Server;
using Vintagestory.GameContent;

namespace WarhammerOldWorld.Core.Systems;

/// <summary>Утримує збитих зі стійки істот: вони повільні, а їхні атаки перериваються.</summary>
public sealed class StaggerSystem : ModSystem
{
    private const string SpeedStat = "walkspeed";
    private const string SourceCode = "wholdworldStagger";
    private const float SpeedPenalty = -0.7f;
    private const int TickIntervalMs = 100;

    private readonly Dictionary<long, long> staggeredUntilMs = [];
    private ICoreServerAPI api = null!;

    public override bool ShouldLoad(EnumAppSide forSide) => forSide == EnumAppSide.Server;

    public override void StartServerSide(ICoreServerAPI api)
    {
        this.api = api;
        api.Event.RegisterGameTickListener(OnTick, TickIntervalMs);
    }

    public void Stagger(Entity target, float seconds)
    {
        if (seconds <= 0 || !target.Alive) return;
        long until = api.World.ElapsedMilliseconds + (long)(seconds * 1000);
        staggeredUntilMs[target.EntityId] = Math.Max(until, staggeredUntilMs.GetValueOrDefault(target.EntityId));
        target.Stats.Set(SpeedStat, SourceCode, SpeedPenalty);
        Interrupt(target);
    }

    private void OnTick(float elapsedSeconds)
    {
        foreach ((long entityId, long until) in staggeredUntilMs.ToArray())
        {
            Entity? entity = api.World.GetEntityById(entityId);
            if (entity is { Alive: true } && api.World.ElapsedMilliseconds < until)
            {
                Interrupt(entity);
                continue;
            }

            entity?.Stats.Remove(SpeedStat, SourceCode);
            staggeredUntilMs.Remove(entityId);
        }
    }

    private static void Interrupt(Entity entity) => entity.GetBehavior<EntityBehaviorTaskAI>()?.TaskManager.StopTasks();
}
