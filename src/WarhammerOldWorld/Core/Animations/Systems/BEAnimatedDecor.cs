using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Datastructures;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Core.Animations.Domain;

namespace WarhammerOldWorld.Core.Animations.Systems;

/// <summary>
/// Блок, що завжди рухається: вітряк, водяне колесо, кран, прапор. Що саме грати, каже блок:
/// <c>attributes.animation { code, speed, wind }</c>. Сервер про рух нічого не знає.
/// </summary>
public sealed class BEAnimatedDecor : BlockEntity
{
    private const int WindCheckMs = 3000;

    private LodAnimationUtil? util;
    private AnimationMetaData? meta;

    public override void Initialize(ICoreAPI api)
    {
        base.Initialize(api);
        if (api is not ICoreClientAPI capi) return;

        JsonObject settings = Block.Attributes["animation"];
        string code = settings["code"].AsString("idle");
        float speed = settings["speed"].AsFloat(1);
        // Два вітряки поряд не повинні махати в такт.
        speed *= 0.9f + GameMath.MurmurHash3Mod(Pos.X, Pos.Y, Pos.Z, 100) / 500f;

        util = new LodAnimationUtil(capi, this);
        util.InitializeAnimator($"{Block.Code.Domain}-{Block.Shape.Base.Path}", null, null, new Vec3f(0, Block.Shape.rotateY, 0));
        meta = new AnimationMetaData { Code = code, Animation = code, AnimationSpeed = speed, EaseInSpeed = 30 }.Init();
        util.StartAnimation(meta);

        float wind = settings["wind"].AsFloat();
        if (wind > 0)
        {
            RegisterGameTickListener(_ => FollowWind(speed, wind), WindCheckMs);
            FollowWind(speed, wind);
        }
    }

    public override bool OnTesselation(ITerrainMeshPool mesher, ITesselatorAPI tessThreadTesselator) => util?.animator is not null;

    public override void OnBlockRemoved()
    {
        base.OnBlockRemoved();
        util?.Dispose();
    }

    public override void OnBlockUnloaded()
    {
        base.OnBlockUnloaded();
        util?.Dispose();
    }

    private void FollowWind(float speed, float share)
    {
        double wind = Api.World.BlockAccessor.GetWindSpeedAt(Pos.ToVec3d()).Length();
        meta!.AnimationSpeed = speed * (float)(1 - share + share * Math.Clamp(wind * 1.6, 0.1, 2));
    }
}
