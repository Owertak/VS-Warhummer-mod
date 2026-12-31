using Vintagestory.API.Common;
using Vintagestory.API.Config;
using Vintagestory.API.Server;
using WarhammerOldWorld.Core.Diagnostics;
using WarhammerOldWorld.Core.Domain.Corruption;
using WarhammerOldWorld.Core.Domain.Factions;
using WarhammerOldWorld.Core.Domain.Map;
using WarhammerOldWorld.Core.Systems;
using WarhammerOldWorld.LordsAndSquads.Domain;
using WarhammerOldWorld.LordsAndSquads.Systems;

namespace WarhammerOldWorld.Core.Commands;

/// <summary>Серверні команди /wh_*. Перегляд доступний усім, зміна стану лише адміністраторам.</summary>
public sealed class WarhammerCommands(
    OldWorldMapSystem map, CorruptionSystem corruption, ReputationSystem reputation, FactionRegistry factions, SelfTest selfTest)
{
    private const string Get = "get";
    private const string Add = "add";
    private const string SetValue = "set";
    private const string Cleanse = "cleanse";
    private const string Fame = "fame";
    private const string Favour = "favour";

    public void Register(ICoreServerAPI api)
    {
        CommandArgumentParsers parsers = api.ChatCommands.Parsers;

        api.ChatCommands.Create("wh_where")
            .WithDescription(Lang.Get("wholdworld:command-where"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .HandleWith(OnWhere);

        api.ChatCommands.Create("wh_corruption")
            .WithDescription(Lang.Get("wholdworld:command-corruption"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .WithArgs(parsers.OptionalWordRange("action", Get, Add, SetValue, Cleanse), parsers.OptionalFloat("amount"))
            .HandleWith(OnCorruption);

        api.ChatCommands.Create("wh_rep")
            .WithDescription(Lang.Get("wholdworld:command-rep"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .WithArgs(parsers.OptionalWord("faction"), parsers.OptionalWordRange("action", Get, Add), parsers.OptionalInt("amount"))
            .HandleWith(OnReputation);

        api.ChatCommands.Create("wh_renown")
            .WithDescription(Lang.Get("wholdworld:command-renown"))
            .RequiresPrivilege(Privilege.chat)
            .RequiresPlayer()
            .WithArgs(parsers.OptionalWord("state"), parsers.OptionalWordRange("action", Fame, Favour), parsers.OptionalInt("amount"))
            .HandleWith(OnRenown);

        api.ChatCommands.Create("wh_selftest")
            .WithDescription(Lang.Get("wholdworld:command-selftest"))
            .RequiresPrivilege(Privilege.controlserver)
            .HandleWith(OnSelfTest);
    }

    private TextCommandResult OnWhere(TextCommandCallingArgs args)
    {
        if (!map.IsReady) return Error(args, "wholdworld:error-map-not-ready");

        IServerPlayer player = PlayerOf(args);
        ProvinceDefinition province = map.GetProvinceAt(player.Entity.Pos);
        LandmarkBearing bearing = map.FindNearestLandmark(player.Entity.Pos);
        string owner = factions.TryGet(province.OwnerFactionId, out FactionDefinition? faction)
            ? Text(args, faction.NameKey)
            : Text(args, "wholdworld:owner-not-installed", province.OwnerFactionId);

        List<string> lines =
        [
            Text(args, "wholdworld:where-province", Text(args, LangKeys.Of(province.Id))),
            Text(args, "wholdworld:where-owner", owner),
            Text(args, "wholdworld:where-danger", province.DangerTier),
            Text(args, "wholdworld:where-landmark",
                Text(args, LangKeys.Of(bearing.Landmark.Id)), Math.Round(bearing.Distance), Text(args, LangKeys.Of(bearing.Direction)))
        ];
        if (map.FindZoneAt(player.Entity.Pos) is { } zone)
        {
            lines.Add(Text(args, "wholdworld:where-zone", Text(args, LangKeys.Of(zone.Id)), zone.DangerTier));
        }

        return TextCommandResult.Success(string.Join('\n', lines));
    }

    private TextCommandResult OnCorruption(TextCommandCallingArgs args)
    {
        IServerPlayer player = PlayerOf(args);
        string action = args[0] as string ?? Get;
        bool hasAmount = !args.Parsers[1].IsMissing;
        float amount = hasAmount ? (float)args[1] : 0;

        if (action != Get)
        {
            if (!args.Caller.HasPrivilege(Privilege.controlserver)) return Error(args, "wholdworld:error-no-privilege");
            if (!hasAmount && action != Cleanse) return Error(args, "wholdworld:error-amount-required");

            CorruptionState current = CorruptionSystem.Get(player.Entity);
            // Тестова Порча без джерела вважається Порчею Хаосу.
            CorruptionType type = current.Type == CorruptionType.None ? CorruptionType.Chaos : current.Type;
            switch (action)
            {
                case Add:
                    corruption.Set(player, new CorruptionState(current.Value + amount, type));
                    break;
                case SetValue:
                    corruption.Set(player, new CorruptionState(amount, type));
                    break;
                case Cleanse:
                    corruption.Cleanse(player, CleanseMethod.SigmarRitual, hasAmount ? amount : CorruptionCalculator.MaxValue);
                    break;
            }
        }

        CorruptionState state = CorruptionSystem.Get(player.Entity);
        return TextCommandResult.Success(Text(args, "wholdworld:corruption-status",
            Math.Round(state.Value, 1), Text(args, LangKeys.Of(state.Tier)), Text(args, LangKeys.Of(state.Type))));
    }

    private TextCommandResult OnReputation(TextCommandCallingArgs args)
    {
        IServerPlayer player = PlayerOf(args);

        if (args[0] is not string factionId)
        {
            if (factions.All.Count == 0) return Error(args, "wholdworld:error-no-factions");
            return TextCommandResult.Success(string.Join('\n', factions.All.Select(f => Describe(args, player, f))));
        }

        if (!factions.TryGet(factionId, out FactionDefinition? faction))
        {
            return Error(args, "wholdworld:error-unknown-faction", factionId, string.Join(", ", factions.All.Select(f => f.Id)));
        }

        if (args[1] is Add)
        {
            if (!args.Caller.HasPrivilege(Privilege.controlserver)) return Error(args, "wholdworld:error-no-privilege");
            if (args.Parsers[2].IsMissing) return Error(args, "wholdworld:error-amount-required");
            reputation.Add(player, faction, (int)args[2]);
        }

        return TextCommandResult.Success(Describe(args, player, faction));
    }

    private TextCommandResult OnRenown(TextCommandCallingArgs args)
    {
        IServerPlayer player = PlayerOf(args);
        if (args[0] is not string stateId)
        {
            return TextCommandResult.Success(string.Join('\n', factions.All.Select(f => DescribeRenown(args, player, f))));
        }

        if (!factions.TryGet(stateId, out FactionDefinition? state))
        {
            return Error(args, "wholdworld:error-unknown-faction", stateId, string.Join(", ", factions.All.Select(f => f.Id)));
        }

        if (args[1] is string action)
        {
            if (!args.Caller.HasPrivilege(Privilege.controlserver)) return Error(args, "wholdworld:error-no-privilege");
            if (args.Parsers[2].IsMissing) return Error(args, "wholdworld:error-amount-required");
            int amount = (int)args[2];
            RenownSystem.Add(player, state.Id, favour: action == Favour ? amount : 0, fame: action == Fame ? amount : 0);
        }

        string text = DescribeRenown(args, player, state);
        if (CareerProgressionCalculator.GetNextPromotion(RenownSystem.Get(player), state.Id) is { } next)
        {
            text += "\n" + Text(args, "wholdworld:renown-next", Text(args, LangKeys.Of(next.Rank)), next.MissingFame, next.MissingFavour);
        }

        return TextCommandResult.Success(text);
    }

    private TextCommandResult OnSelfTest(TextCommandCallingArgs args)
    {
        (int passed, int total) = selfTest.Run();
        return passed == total
            ? TextCommandResult.Success(Text(args, "wholdworld:selftest-pass", passed, total))
            : Error(args, "wholdworld:selftest-fail", passed, total);
    }

    private static string DescribeRenown(TextCommandCallingArgs args, IServerPlayer player, FactionDefinition state)
    {
        PlayerRenownState renown = RenownSystem.Get(player);
        return Text(args, "wholdworld:renown-status",
            Text(args, state.NameKey), Text(args, LangKeys.Of(CareerProgressionCalculator.GetRank(renown, state.Id))),
            renown.GetFavour(state.Id), renown.Fame);
    }

    private static string Describe(TextCommandCallingArgs args, IServerPlayer player, FactionDefinition faction)
    {
        int value = ReputationSystem.GetLedger(player).Get(faction);
        return Text(args, "wholdworld:rep-status",
            Text(args, faction.NameKey), faction.Id, value, Text(args, LangKeys.Of(ReputationRules.GetStanding(value))));
    }

    private static IServerPlayer PlayerOf(TextCommandCallingArgs args) => (IServerPlayer)args.Caller.Player;

    private static TextCommandResult Error(TextCommandCallingArgs args, string key, params object[] values)
        => TextCommandResult.Error(Text(args, key, values));

    // У коопі кожен гравець бачить відповідь своєю мовою, тому Lang.GetL, а не Lang.Get з мовою сервера.
    private static string Text(TextCommandCallingArgs args, string key, params object[] values)
        => Lang.GetL(args.LanguageCode ?? Lang.CurrentLocale, key, values);
}
