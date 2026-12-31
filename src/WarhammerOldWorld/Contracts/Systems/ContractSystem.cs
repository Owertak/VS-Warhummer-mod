using Vintagestory.API.Common;
using Vintagestory.API.Common.Entities;
using Vintagestory.API.MathTools;
using Vintagestory.API.Server;
using WarhammerOldWorld.Contracts.Blocks;
using WarhammerOldWorld.Contracts.Domain;
using WarhammerOldWorld.Contracts.Network;
using WarhammerOldWorld.Core;
using WarhammerOldWorld.Core.Domain.Combat;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Systems;
using WarhammerOldWorld.LordsAndSquads.Systems;

namespace WarhammerOldWorld.Contracts.Systems;

/// <summary>Серверні контракти: приймає запити клієнтів, рахує прогрес кожного гравця окремо й видає нагороди.</summary>
public sealed class ContractSystem
{
    /// <summary>Вбивство зараховують усім гравцям із таким контрактом у цьому радіусі.</summary>
    private const double SharedKillRadius = 32;
    private const double MaxBoardDistance = 8;
    private const int ScoutIntervalMs = 2000;

    private static readonly AssetLocation CrownCode = new("wholdworld:gold_crown");
    private static readonly AssetLocation ShillingCode = new("wholdworld:silver_shilling");

    private readonly ICoreServerAPI api;
    private readonly WarhammerCoreModSystem core;
    private readonly OldWorldMapSystem map;
    private readonly IServerNetworkChannel channel;
    private readonly ContractStore store = new();
    private readonly HashSet<string> features = [];
    private readonly Dictionary<string, ScoutTarget> scoutTargets = [];

    public ContractSystem(ICoreServerAPI api, WarhammerCoreModSystem core)
    {
        this.api = api;
        this.core = core;
        map = core.Map ?? throw new InvalidOperationException("The core must start before the contracts.");
        channel = api.Network.GetChannel(ContractChannel.Name).SetMessageHandler<ContractActionPacket>(HandleAction);
        api.Event.OnEntityDeath += OnEntityDeath;
        api.Event.PlayerDisconnect += store.Forget;
        api.Event.RegisterGameTickListener(_ => CheckScouts(), ScoutIntervalMs);
    }

    private double Today => api.World.Calendar.TotalDays;

    /// <summary>Вмикає контракти, що потребують можливості іншого модуля, наприклад підземелля.</summary>
    public void EnableFeature(string feature) => features.Add(feature);

    public PlayerContractLog GetLog(IServerPlayer player) => store.Get(player);

    /// <summary>Надсилає гравцеві стан дошки.</summary>
    public void ShowBoard(IServerPlayer player, BlockPos pos, string stateId, bool open)
    {
        IReadOnlyList<ContractBoardEntry> entries = ContractBoardState.Build(
            store.Get(player), stateId, Today, features.Contains, code => PlayerItems.Count(player, new AssetLocation(code)));
        channel.SendPacket(
            new ContractBoardPacket
            {
                X = pos.X,
                Y = pos.Y,
                Z = pos.Z,
                StateId = stateId,
                Open = open,
                Entries = [.. entries.Select(entry => ToPacket(entry, pos))]
            },
            player);
    }

    public void HandleAction(IServerPlayer player, ContractActionPacket packet)
    {
        // Дані прийшли від клієнта: дошка має існувати, а гравець стояти поруч.
        var pos = new BlockPos(packet.X, packet.Y, packet.Z, player.Entity.Pos.Dimension);
        if (player.Entity.Pos.DistanceTo(pos.ToVec3d().Add(0.5, 0.5, 0.5)) > MaxBoardDistance) return;
        if (api.World.BlockAccessor.GetBlockEntity(pos) is not BEContractBoard board) return;
        if (!ContractOffer.TryParse(packet.OfferId ?? "", out ContractOffer offer)) return;

        PlayerContractLog log = store.Get(player);
        (ContractResult result, ContractNotice notice) = packet.Action switch
        {
            ContractAction.Take => (log.Take(offer, board.StateId, Today, features.Contains), ContractNotice.Taken),
            ContractAction.Abandon => (log.Abandon(offer.Id), ContractNotice.Abandoned),
            ContractAction.TurnIn => (TurnIn(player, log, offer, board.StateId), ContractNotice.Paid),
            _ => (ContractResult.NotOffered, ContractNotice.Refused)
        };

        if (result == ContractResult.Ok) store.Save(player);
        Notify(player, result == ContractResult.Ok ? notice : ContractNotice.Refused, offer, 0, result);
        ShowBoard(player, pos, board.StateId, open: false);
    }

    /// <summary>Прогрес від інших модулів, наприклад зачистка крипти.</summary>
    public void ReportProgress(IServerPlayer player, ContractKind kind, int amount = 1)
    {
        IReadOnlyList<ActiveContract> changed = store.Get(player).Report(kind, amount);
        if (changed.Count == 0) return;

        store.Save(player);
        foreach (ActiveContract contract in changed)
        {
            bool ready = contract.Progress >= contract.Template!.Amount;
            Notify(player, ready ? ContractNotice.ReadyToTurnIn : ContractNotice.Progress, contract.Offer, contract.Progress);
        }
    }

    private ContractResult TurnIn(IServerPlayer player, PlayerContractLog log, ContractOffer offer, string boardStateId)
    {
        if (log.Find(offer.Id)?.Template is not { } template) return log.CanTurnIn(offer.Id, boardStateId, 0);

        AssetLocation? supply = template.ItemCode is { } code ? new AssetLocation(code) : null;
        int carried = supply is null ? 0 : PlayerItems.Count(player, supply);
        ContractResult result = log.TurnIn(offer.Id, boardStateId, carried, Today);
        if (result != ContractResult.Ok) return result;

        if (supply is not null) PlayerItems.TryRemove(player, supply, template.Amount);
        PlayerItems.Give(player, CrownCode, template.Reward.Crowns);
        PlayerItems.Give(player, ShillingCode, template.Reward.Shillings);
        RenownSystem.Add(player, offer.StateId, template.Reward.Favour, template.Reward.Fame);
        if (core.Factions.TryGet(offer.StateId, out FactionDefinition? state)) core.Reputation!.Add(player, state, template.Reward.Favour);
        return result;
    }

    private void OnEntityDeath(Entity entity, DamageSource? damageSource)
    {
        if (damageSource?.GetCauseEntity() is not EntityPlayer killer) return;
        if (!CreatureProfile.TraitsOf(entity).HasFlag(CreatureTraits.Undead)) return;

        foreach (IPlayer online in api.World.AllOnlinePlayers)
        {
            if (online is IServerPlayer { ConnectionState: EnumClientState.Playing } player
                && (player.Entity.EntityId == killer.EntityId || IsNear(player.Entity, killer)))
            {
                ReportProgress(player, ContractKind.Hunt);
            }
        }
    }

    private static bool IsNear(Entity a, Entity b)
        => a.Pos.Dimension == b.Pos.Dimension && a.Pos.DistanceTo(b.Pos) <= SharedKillRadius;

    private void CheckScouts()
    {
        if (!map.IsReady) return;
        foreach (IPlayer online in api.World.AllOnlinePlayers)
        {
            if (online is IServerPlayer { ConnectionState: EnumClientState.Playing, Entity.Alive: true } player) CheckScout(player);
        }
    }

    private void CheckScout(IServerPlayer player)
    {
        // Кожна держава має свою точку, тому прогрес додаємо лише тоді, коли досягнуто саме її.
        bool reached = store.Get(player).Active.Any(contract =>
        {
            if (contract.Template!.Kind != ContractKind.Scout || contract.Progress >= contract.Template.Amount) return false;
            (double x, double z) = map.ToMapCoordinates(player.Entity.Pos.X, player.Entity.Pos.Z);
            return TargetOf(contract.Offer.StateId).IsReached(map.Registry, x, player.Entity.Pos.Y, z);
        });
        if (reached) ReportProgress(player, ContractKind.Scout);
    }

    private ScoutTarget TargetOf(string stateId)
    {
        if (!scoutTargets.TryGetValue(stateId, out ScoutTarget target))
        {
            scoutTargets[stateId] = target = ScoutTarget.For(map.Registry, stateId);
        }

        return target;
    }

    private ContractEntryPacket ToPacket(ContractBoardEntry entry, BlockPos board)
    {
        var packet = new ContractEntryPacket
        {
            OfferId = entry.Offer.Id,
            TemplateId = entry.Template.Id,
            Status = entry.Status,
            Progress = entry.Progress
        };
        if (entry.Template.Kind == ContractKind.Scout && map.IsReady)
        {
            ScoutTarget target = TargetOf(entry.Offer.StateId);
            (double x, double z) = map.ToMapCoordinates(board.X, board.Z);
            packet.TargetDistance = (int)Math.Sqrt((target.X - x) * (target.X - x) + (target.Z - z) * (target.Z - z));
            packet.TargetDirection = Compass.FromOffset(target.X - x, target.Z - z);
        }

        return packet;
    }

    private void Notify(IServerPlayer player, ContractNotice notice, ContractOffer offer, int progress, ContractResult result = ContractResult.Ok)
        => channel.SendPacket(
            new ContractNoticePacket { Notice = notice, Result = result, TemplateId = offer.TemplateId, StateId = offer.StateId, Progress = progress },
            player);
}
