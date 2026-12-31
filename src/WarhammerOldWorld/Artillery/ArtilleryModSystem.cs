using Vintagestory.API.Common;
using Vintagestory.API.MathTools;
using WarhammerOldWorld.Artillery.Blocks;
using WarhammerOldWorld.Artillery.Domain;
using WarhammerOldWorld.Artillery.Items;
using WarhammerOldWorld.Core;

namespace WarhammerOldWorld.Artillery;

/// <summary>Польові гармати, їхні снаряди та приладдя.</summary>
public sealed class ArtilleryModSystem : ModSystem
{
    private static readonly string[] Projectiles = ["flying_cannonball", "flying_bomb", "flying_rocket", "flying_ball", "flying_grenade"];

    public override void Start(ICoreAPI api)
    {
        api.RegisterItemClass(nameof(ItemFieldGun), typeof(ItemFieldGun));
        api.RegisterItemClass(nameof(ItemGunnersQuadrant), typeof(ItemGunnersQuadrant));
        api.RegisterBlockClass(nameof(BlockGarrisonGun), typeof(BlockGarrisonGun));
        api.RegisterEntity(nameof(EntityFieldGun), typeof(EntityFieldGun));
        api.RegisterEntity(nameof(EntityArtilleryShot), typeof(EntityArtilleryShot));
        api.ModLoader.GetModSystem<WarhammerCoreModSystem>().SelfTests.Add(("artillery", () => CheckGuns(api)));
    }

    private static (bool Ok, string Detail) CheckGuns(ICoreAPI api)
    {
        string[] codes = [.. FieldGunRegistry.All.Select(g => g.Code)];
        string[] missing =
        [
            .. codes.Append("gunners_quadrant").Concat(FieldGunRegistry.All.Select(g => g.AmmoCode))
                .Where(code => api.World.GetItem(new AssetLocation("wholdworld", code)) is null or { Id: 0 }),
            .. codes.Select(code => $"garrison_gun-{code}-north").Where(code => api.World.GetBlock(new AssetLocation("wholdworld", code)) is null),
            .. codes.Where(code => api.World.GetBlock(new AssetLocation("wholdworld", $"garrison_gun-{code}-north"))?.OnPickBlock(api.World, new BlockPos(0))?.Item?.Code.Path != code)
                .Select(code => $"garrison_gun-{code} drop"),
            .. codes.Concat(Projectiles).Where(code => api.World.GetEntityType(new AssetLocation("wholdworld", code)) is null)
        ];
        return missing.Length > 0 ? (false, "missing: " + string.Join(',', missing)) : (true, $"guns={codes.Length}");
    }
}
