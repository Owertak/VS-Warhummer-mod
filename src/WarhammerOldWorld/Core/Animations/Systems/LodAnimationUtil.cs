using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.GameContent;
using WarhammerOldWorld.Core.Animations.Domain;

namespace WarhammerOldWorld.Core.Animations.Systems;

/// <summary>
/// Анімація блока з рівнями деталізації. Рушій кличе рендерер через <see cref="IRenderer"/>,
/// тож повторна реалізація інтерфейсу ставить перед розрахунком пози наш годинник.
/// </summary>
public sealed class LodAnimationUtil(ICoreClientAPI client, BlockEntity owner) : BlockEntityAnimationUtil(client, owner), IRenderer
{
    private readonly AnimationClock clock = new();

    void IRenderer.OnRenderFrame(float deltaTime, EnumRenderStage stage)
    {
        if (animator is null || capi.IsGamePaused) return;
        float step = clock.Advance(deltaTime, capi.World.Player.Entity.Pos.DistanceTo(position));
        if (step > 0) OnRenderFrame(step, stage);
    }
}
