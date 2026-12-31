using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using WarhammerOldWorld.Armoury.Blocks;
using WarhammerOldWorld.Armoury.Client;
using WarhammerOldWorld.Armoury.Domain;
using WarhammerOldWorld.Armoury.Network;
using WarhammerOldWorld.Armoury.Systems;
using WarhammerOldWorld.Core;

namespace WarhammerOldWorld.Armoury;

/// <summary>Верстак зброяра, прилавок зброяра та економіка навколо них.</summary>
public sealed class ArmouryModSystem : ModSystem
{
    /// <summary>Лише на сервері.</summary>
    public ArmouryServer? Server { get; private set; }

    /// <summary>Лише на клієнті.</summary>
    public ArmouryClient? Client { get; private set; }

    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockClass(nameof(BlockArmourersBench), typeof(BlockArmourersBench));
        api.RegisterBlockClass(nameof(BlockArmsStall), typeof(BlockArmsStall));
        api.RegisterBlockEntityClass(nameof(BEArmsStall), typeof(BEArmsStall));
        api.Network.RegisterChannel(ArmouryChannel.Name)
            .RegisterMessageType<ArmouryActionPacket>()
            .RegisterMessageType<StallPacket>();
        api.ModLoader.GetModSystem<WarhammerCoreModSystem>().SelfTests.Add(("armoury", () => CheckCodes(api)));
    }

    public override void StartServerSide(ICoreServerAPI api)
        => Server = new ArmouryServer(api, api.ModLoader.GetModSystem<WarhammerCoreModSystem>());

    public override void StartClientSide(ICoreClientAPI api) => Client = new ArmouryClient(api);

    /// <summary>Кожен код із таблиць складання й товарів має існувати у грі.</summary>
    private static (bool Ok, string Detail) CheckCodes(ICoreAPI api)
    {
        string[] codes =
        [
            .. AssemblyRegistry.All.SelectMany(a => a.Parts.Select(p => p.Code).Append(a.Output))
                .Concat(GoodsRegistry.All.Select(g => g.Code)).Distinct()
        ];
        string[] missing = [.. codes.Where(code => api.World.GetItem(new AssetLocation(code)) is null or { Id: 0 })];
        return missing.Length > 0 ? (false, "missing: " + string.Join(',', missing)) : (true, $"items={codes.Length} assemblies={AssemblyRegistry.All.Count}");
    }
}
