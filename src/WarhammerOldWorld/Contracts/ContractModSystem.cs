using Vintagestory.API.Client;
using Vintagestory.API.Common;
using Vintagestory.API.Server;
using WarhammerOldWorld.Contracts.Blocks;
using WarhammerOldWorld.Contracts.Client;
using WarhammerOldWorld.Contracts.Network;
using WarhammerOldWorld.Contracts.Systems;
using WarhammerOldWorld.Core;

namespace WarhammerOldWorld.Contracts;

/// <summary>Дошки контрактів. Модуль підземель вмикає свій контракт через <see cref="ContractSystem.EnableFeature"/>.</summary>
public sealed class ContractModSystem : ModSystem
{
    /// <summary>Лише на сервері.</summary>
    public ContractSystem? Contracts { get; private set; }

    public override void Start(ICoreAPI api)
    {
        api.RegisterBlockClass(nameof(BlockContractBoard), typeof(BlockContractBoard));
        api.RegisterBlockEntityClass(nameof(BEContractBoard), typeof(BEContractBoard));
        api.Network.RegisterChannel(ContractChannel.Name)
            .RegisterMessageType<ContractActionPacket>()
            .RegisterMessageType<ContractBoardPacket>()
            .RegisterMessageType<ContractNoticePacket>();
    }

    public override void StartServerSide(ICoreServerAPI api)
        => Contracts = new ContractSystem(api, api.ModLoader.GetModSystem<WarhammerCoreModSystem>());

    public override void StartClientSide(ICoreClientAPI api) => _ = new ContractClient(api);
}
